using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace RdaConsole;

// A console/explorer over the game's own RDA archives, using the same reader the editor uses
// (IslandEditor.Formats.Archive: RdaFileSystem / RdaArchive / RdaMemberReader).
// Every command opens the real files under <game>\maindata; nothing is copied to a cache first.
internal static class Program
{
	private static int Main(string[] args)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		if (args.Length == 0)
		{
			Usage();
			return 2;
		}
		try
		{
			return args[0].ToLowerInvariant() switch
			{
				"archives" => Archives(args),
				"info" => Info(args),
				"list" => List(args),
				"find" => Find(args),
				"read" => Read(args),
				"extract" => Extract(args),
				"verify" => Verify(args),
				"filedb" => FileDb(args),
				"filedb-roundtrip" => FileDbRoundTrip(args),
				"textcov" => FileDbRoundTrip(args),
				"gameindex" => GameIndex(args),
				"members" => FileInspector.MemberCensus(Open(args)),
				"inspect" => args.Length > 2 ? FileInspector.InspectCommand(Open(args), args[2]) : Unknown("inspect needs <game> <path>"),
				"survey" => FileInspector.SurveyCommand(
					Open(args),
					args.Length > 2 && !args[2].StartsWith("--", StringComparison.Ordinal) ? args[2] : null,
					Array.IndexOf(args, "--per") is int pi and >= 0 && pi + 1 < args.Length ? int.Parse(args[pi + 1], CultureInfo.InvariantCulture) : 0,
					Array.IndexOf(args, "--out") is int oi and >= 0 && oi + 1 < args.Length ? args[oi + 1] : Path.Combine(Path.GetTempPath(), "opencode", "file-survey")),
				_ => Unknown(args[0])
			};
		}
		catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException)
		{
			Console.Error.WriteLine("error: " + ex.Message);
			return 1;
		}
	}

	private static void Usage()
	{
		Console.WriteLine("RdaConsole <command> <gameFolder> [args]");
		Console.WriteLine("  archives <gameFolder>                     list the .rda files in maindata");
		Console.WriteLine("  info <gameFolder> [archive]               per-archive entry count, blocks and sizes");
		Console.WriteLine("  list <gameFolder> [filter] [--all]        list entry paths (default limit 500)");
		Console.WriteLine("  find <gameFolder> <wildcard>              filter paths, e.g. *water* or data/config/engine/*");
		Console.WriteLine("  read <gameFolder> <path> [outFile]        read one entry (text prints, binary writes)");
		Console.WriteLine("  extract <gameFolder> <path|prefix> <dir>  extract one entry or a whole prefix");
		Console.WriteLine("  verify <gameFolder> [prefix] [--all]      read every entry and report any failure");
		Console.WriteLine("  filedb <gameFolder> <path> [outDir]      decode an .a7m/.a7minfo/.tmc with the editor's FileDB reader");
		Console.WriteLine("  filedb-roundtrip <gameFolder> <path>     decode to XML, encode back, compare bytes (alias: textcov)");
		Console.WriteLine("  gameindex <gameFolder> [path...]          read maindata\\file.db, verify checksum.db, resolve and read paths");
	}

	private static int GameIndex(string[] args)
	{
		string gameFolder = GameFolder(args);
		string maindata = MaindataFolder(gameFolder);
		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		Console.WriteLine($"{Path.GetFileName(database.Path)} v{database.Version}  live={database.Files.Count:N0}  deleted={database.DeletedRecords:N0}  resident={database.ResidentRecords:N0}  buffers={database.ResidentBuffers.Count}  archives={database.Archives.Count}  parse={database.ParseMilliseconds} ms");
		Console.WriteLine($"LastArchiveFile={database.LastArchiveFile}");
		// A path listed twice among the LIVE records is the one case where a lookup could pick a
		// different copy than the engine (its map keeps one entry per path, 0x140080f30).
		var duplicates = database.Files
			.GroupBy(f => f.Path.Replace('\\', '/').ToLowerInvariant())
			.Where(g => g.Count() > 1)
			.ToList();
		Console.WriteLine($"live paths {database.Files.Count:N0}, distinct {database.Files.Select(f => f.Path.Replace('\\', '/').ToLowerInvariant()).Distinct().Count():N0}, duplicated {duplicates.Count:N0}");
		foreach (var g in duplicates.Take(5))
		{
			Console.WriteLine($"  dup {g.Key}: archives {string.Join(", ", g.Select(f => f.Archive))}");
		}
		// Block flag combinations (engine FUN_140077110: 1 compressed, 2 encrypted, 4 resident,
		// 8 deleted), with the largest packed size per combination and its path.
		foreach (var g in database.Files.GroupBy(f => f.Entry.Flags).OrderBy(g => (int)g.Key))
		{
			var largest = g.MaxBy(f => f.Entry.StoredSize);
			Console.WriteLine($"flags {g.Key,-40} {g.Count(),9:N0} file(s)  largest packed {largest.Entry.StoredSize,14:N0} B  {largest.Path}");
		}
		for (int i = 0; i < database.Archives.Count; i++)
		{
			if (i < 2 || i >= database.Archives.Count - 2)
			{
				Console.WriteLine($"  [{i,2}] {database.ArchiveNames[i]} -> {Path.GetFileName(database.Archives[i].Path)} ({database.Archives[i].Length:N0} bytes)");
			}
			else if (i == 2)
			{
				Console.WriteLine("  ...");
			}
		}

		string bin = Path.Combine(gameFolder, "Bin", "Win64");
		string? executable = Directory.Exists(bin)
			? Directory.GetFiles(bin, "Anno*.exe").OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase).FirstOrDefault()
			: null;
		GameChecksumResult check = GameFileChecksum.Verify(maindata, executable, database.Md5Hex);
		Console.WriteLine($"md5({Path.GetFileName(database.Path)}) {database.Md5Hex}");
		Console.WriteLine($"{Path.GetFileName(check.Detail ?? "checksum")} {check.Status}  salt={check.Salt ?? "-"}  expected={check.Expected ?? "-"}  computed={check.Actual ?? "-"}");

		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		string? outFile = null;
		List<string> wanted = new List<string>();
		foreach (string argument in args.Skip(2))
		{
			if (argument.StartsWith("--out=", StringComparison.OrdinalIgnoreCase))
			{
				outFile = argument.Substring("--out=".Length);
			}
			else
			{
				wanted.Add(argument);
			}
		}
		foreach (string path in wanted)
		{
			if (!index.TryFind(path, out RdaFileSystemEntry entry))
			{
				Console.WriteLine($"{path}: NOT FOUND");
				continue;
			}
			byte[] bytes = reader.Read(entry);
			if (outFile != null)
			{
				File.WriteAllBytes(outFile, bytes);
			}
			string sha = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes));
			Console.WriteLine($"{path}");
			Console.WriteLine($"  archive={entry.Archive} offset={entry.Entry.Offset:N0} stored={entry.Entry.StoredSize:N0} size={entry.Entry.Size:N0} flags={entry.Entry.Flags} resident={entry.Entry.ResidentBuffer} sha256={sha[..16]}");
			Console.WriteLine($"  head={Head(bytes)}");
		}
		return 0;
	}

	private static string Head(byte[] bytes)
	{
		int count = Math.Min(bytes.Length, 48);
		System.Text.StringBuilder builder = new System.Text.StringBuilder(count);
		for (int i = 0; i < count; i++)
		{
			byte value = bytes[i];
			builder.Append(value >= 32 && value < 127 ? (char)value : '.');
		}
		return builder.ToString();
	}

	private static int Unknown(string command)
	{
		Console.Error.WriteLine("unknown command: " + command);
		Usage();
		return 2;
	}

	private static string GameFolder(string[] args)
	{
		if (args.Length < 2 || string.IsNullOrWhiteSpace(args[1]))
		{
			throw new ArgumentException("the game folder is required");
		}
		return Path.GetFullPath(args[1]);
	}

	private static string[] ArchivePaths(string gameFolder)
	{
		string folder = MaindataFolder(gameFolder);
		return Directory.GetFiles(folder, "*.rda")
			.OrderBy(Order)
			.ThenBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
			.ToArray();
	}

	// Resolves <gameFolder>\maindata explicitly. The old code silently retried with the game folder
	// itself, so a mistyped path produced "no .rda file under maindata" or, worse, opened whatever
	// file.db happened to sit there. Both candidates are named in the error now, and the fallback is
	// printed instead of being taken quietly.
	private static string MaindataFolder(string gameFolder)
	{
		string maindata = Path.Combine(gameFolder, "maindata");
		if (File.Exists(Path.Combine(maindata, "file.db")) || Directory.Exists(maindata))
		{
			return maindata;
		}
		string flat = Path.Combine(gameFolder, "file.db");
		if (File.Exists(flat))
		{
			Console.Error.WriteLine($"note: no maindata subfolder under '{gameFolder}'; using the folder itself as maindata");
			return gameFolder;
		}
		throw new DirectoryNotFoundException($"no maindata under '{gameFolder}': neither '{maindata}' nor '{flat}' exists");
	}

	private static int Order(string path)
	{
		string name = Path.GetFileNameWithoutExtension(path);
		return (name.StartsWith("data", StringComparison.OrdinalIgnoreCase) && int.TryParse(name.AsSpan(4), out int order)) ? order : int.MaxValue;
	}

	private static RdaFileSystem Open(string[] args)
	{
		string[] archives = ArchivePaths(GameFolder(args));
		if (archives.Length == 0)
		{
			throw new FileNotFoundException("no .rda file under maindata");
		}
		return RdaFileSystem.Build(archives);
	}

	private static int Archives(string[] args)
	{
		string[] archives = ArchivePaths(GameFolder(args));
		long total = 0;
		foreach (string archive in archives)
		{
			long length = new FileInfo(archive).Length;
			total += length;
			Console.WriteLine($"{Path.GetFileName(archive),-14} {length,14:N0}  {archive}");
		}
		Console.WriteLine($"{archives.Length} archive(s), {total:N0} bytes");
		return 0;
	}

	private static int Info(string[] args)
	{
		string gameFolder = GameFolder(args);
		string? only = (args.Length > 2) ? args[2] : null;
		string[] archives = ArchivePaths(gameFolder);
		foreach (string path in archives)
		{
			if (only != null && !Path.GetFileName(path).Equals(only, StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			using RdaArchive archive = RdaArchive.Open(path);
			long stored = archive.Files.Sum(f => f.StoredSize);
			long plain = archive.Files.Sum(f => f.Size);
			Console.WriteLine($"{Path.GetFileName(path),-14} {archive.Files.Count,9:N0} entries  {stored,14:N0} stored  {plain,14:N0} plain");
		}
		return 0;
	}

	private static int List(string[] args)
	{
		string gameFolder = GameFolder(args);
		string? filter = (args.Length > 2 && !args[2].StartsWith("--", StringComparison.Ordinal)) ? args[2] : null;
		bool all = args.Contains("--all", StringComparer.OrdinalIgnoreCase);
		RdaFileSystem fileSystem = RdaFileSystem.Build(ArchivePaths(gameFolder));
		IEnumerable<RdaFileSystemEntry> entries = fileSystem.Files;
		if (!string.IsNullOrWhiteSpace(filter))
		{
			entries = entries.Where(f => f.Path.Contains(filter, StringComparison.OrdinalIgnoreCase));
		}
		int limit = all ? int.MaxValue : 500;
		int shown = 0;
		foreach (RdaFileSystemEntry entry in entries)
		{
			if (shown++ >= limit)
			{
				Console.WriteLine("... (use --all to print every match)");
				break;
			}
			Console.WriteLine($"{fileSystem.Archives[entry.Archive].Path,-60} | {entry.Entry.Size,12:N0} | {entry.Path}");
		}
		Console.WriteLine($"{shown} shown");
		return 0;
	}

	private static int Find(string[] args)
	{
		if (args.Length < 3)
		{
			throw new ArgumentException("find needs a wildcard");
		}
		string pattern = args[2];
		RdaFileSystem fileSystem = Open(args);
		string regex = "^" + System.Text.RegularExpressions.Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$";
		var matcher = new System.Text.RegularExpressions.Regex(regex, System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
		foreach (RdaFileSystemEntry entry in fileSystem.Files.Where(f => matcher.IsMatch(f.Path)))
		{
			Console.WriteLine($"{entry.Entry.Size,12:N0} | {entry.Path}");
		}
		return 0;
	}

	private static int Read(string[] args)
	{
		if (args.Length < 3)
		{
			throw new ArgumentException("read needs a path");
		}
		RdaFileSystem fileSystem = Open(args);
		if (!fileSystem.TryFind(args[2].Replace('\\', '/'), out RdaFileSystemEntry entry))
		{
			Console.Error.WriteLine("not found: " + args[2]);
			return 1;
		}
		using RdaFileSystemReader reader = fileSystem.OpenReader();
		byte[] bytes = reader.Read(entry);
		string extension = Path.GetExtension(entry.Path).ToLowerInvariant();
		bool text = extension is ".xml" or ".txt" or ".cfg" or ".prp" or ".bfg" or ".json" or ".py" or ".ini" or ".md";
		if (args.Length > 3)
		{
			File.WriteAllBytes(args[3], bytes);
			Console.WriteLine($"{bytes.Length:N0} bytes -> {args[3]}");
			return 0;
		}
		if (text)
		{
			Console.WriteLine(Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF'));
			return 0;
		}
		Console.WriteLine($"{entry.Path}: {bytes.Length:N0} bytes ({extension})");
		int shown = Math.Min(256, bytes.Length);
		for (int offset = 0; offset < shown; offset += 16)
		{
			Console.WriteLine($"{offset:X6}  {string.Join(' ', bytes.Skip(offset).Take(16).Select(b => b.ToString("X2")))}");
		}
		return 0;
	}

	private static int Extract(string[] args)
	{
		if (args.Length < 4)
		{
			throw new ArgumentException("extract needs a path or prefix and an output folder");
		}
		RdaFileSystem fileSystem = Open(args);
		string selector = args[2].Replace('\\', '/');
		string output = Path.GetFullPath(args[3]);
		List<RdaFileSystemEntry> entries = fileSystem.TryFind(selector, out RdaFileSystemEntry exact)
			? new List<RdaFileSystemEntry> { exact }
			: fileSystem.StartingWith(selector).ToList();
		if (entries.Count == 0)
		{
			Console.Error.WriteLine("no entry matches: " + selector);
			return 1;
		}
		using RdaFileSystemReader reader = fileSystem.OpenReader();
		long bytesWritten = 0;
		foreach (RdaFileSystemEntry entry in entries)
		{
			string relative = entry.Path.Replace('/', Path.DirectorySeparatorChar);
			string path = Path.Combine(output, relative);
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			using FileStream stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
			reader.CopyTo(entry, stream);
			bytesWritten += stream.Length;
		}
		Console.WriteLine($"{entries.Count:N0} file(s), {bytesWritten:N0} bytes -> {output}");
		return 0;
	}

	private static int FileDb(string[] args)
	{
		if (args.Length < 3)
		{
			throw new ArgumentException("filedb needs the path of an .a7m, .a7minfo, .tmc or .ctt entry");
		}
		RdaFileSystem fileSystem = Open(args);
		if (!fileSystem.TryFind(args[2].Replace('\\', '/'), out RdaFileSystemEntry entry))
		{
			Console.Error.WriteLine("not found: " + args[2]);
			return 1;
		}
		string output = (args.Length > 3) ? Path.GetFullPath(args[3]) : Path.Combine(Path.GetTempPath(), "filedb-" + Path.GetFileNameWithoutExtension(entry.Path));
		Directory.CreateDirectory(output);
		using RdaFileSystemReader reader = fileSystem.OpenReader();
		byte[] bytes = reader.Read(entry);
		FileDbIslandCodec codec = new FileDbIslandCodec(GameProfiles.Anno1800.FileDb);
		string extension = Path.GetExtension(entry.Path).ToLowerInvariant();
		int written = 0;
		if (extension == ".a7m")
		{
			using RdaArchive inner = RdaArchive.FromBytes(Path.GetFileName(entry.Path), bytes);
			foreach (RdaEntry member in inner.Files)
			{
				Console.WriteLine("  member: " + member.Path + " (" + member.Size.ToString("N0") + " bytes)");
				FileDbDocumentKind? kind = member.Path.Replace('\\', '/').ToLowerInvariant() switch
				{
					var p when p.EndsWith("rd3d.data", StringComparison.Ordinal) => FileDbDocumentKind.Rd3d,
					var p when p.EndsWith("gamedata.data", StringComparison.Ordinal) => FileDbDocumentKind.GameData,
					var p when p.EndsWith(".a7minfo", StringComparison.Ordinal) => FileDbDocumentKind.IslandInfo,
					_ => null
				};
				if (kind == null)
				{
					continue;
				}
				byte[] memberBytes = inner.Read(member);
				string xml = codec.Decode(memberBytes, kind.Value, member.Path);
				string target = Path.Combine(output, Path.GetFileName(member.Path) + ".xml");
				File.WriteAllText(target, xml);
				Console.WriteLine($"{member.Path}: {memberBytes.Length:N0} bytes -> {target} ({xml.Length:N0} chars)");
				written++;
			}
		}
		else
		{
			FileDbDocumentKind? kind = extension switch
			{
				".a7minfo" => FileDbDocumentKind.IslandInfo,
				".tmc" => FileDbDocumentKind.MeshPage,
				".ctt" => FileDbDocumentKind.HeightPage,
				_ => null
			};
			if (kind == null)
			{
				Console.Error.WriteLine("no FileDB interpreter for " + extension);
				return 1;
			}
			byte[] documentBytes = (extension == ".ctt") ? DecodeCtt(bytes) : bytes;
			string xml = codec.Decode(documentBytes, kind.Value, entry.Path);
			string target = Path.Combine(output, Path.GetFileName(entry.Path) + ".xml");
			File.WriteAllText(target, xml);
			Console.WriteLine($"{entry.Path}: {bytes.Length:N0} bytes ({documentBytes.Length:N0} after CTT) -> {target} ({xml.Length:N0} chars)");
			written++;
		}
		Console.WriteLine($"{written} FileDB document(s) decoded into {output}");
		return (written == 0) ? 1 : 0;
	}

	private static int FileDbRoundTrip(string[] args)
	{
		if (args.Length < 3)
		{
			throw new ArgumentException("filedb-roundtrip needs the path of an .a7m, .a7minfo, .tmc or .ctt entry");
		}
		RdaFileSystem fileSystem = Open(args);
		if (!fileSystem.TryFind(args[2].Replace('\\', '/'), out RdaFileSystemEntry entry))
		{
			Console.Error.WriteLine("not found: " + args[2]);
			return 1;
		}
		using RdaFileSystemReader reader = fileSystem.OpenReader();
		byte[] bytes = reader.Read(entry);
		FileDbIslandCodec codec = new FileDbIslandCodec(GameProfiles.Anno1800.FileDb);
		string extension = Path.GetExtension(entry.Path).ToLowerInvariant();
		int checkedDocuments = 0;
		int mismatches = 0;
		if (extension == ".a7m")
		{
			using RdaArchive inner = RdaArchive.FromBytes(Path.GetFileName(entry.Path), bytes);
			foreach (RdaEntry member in inner.Files)
			{
				FileDbDocumentKind? kind = member.Path.Replace('\\', '/').ToLowerInvariant() switch
				{
					var p when p.EndsWith("rd3d.data", StringComparison.Ordinal) => FileDbDocumentKind.Rd3d,
					var p when p.EndsWith("gamedata.data", StringComparison.Ordinal) => FileDbDocumentKind.GameData,
					var p when p.EndsWith(".a7minfo", StringComparison.Ordinal) => FileDbDocumentKind.IslandInfo,
					_ => null
				};
				if (kind == null)
				{
					continue;
				}
				byte[] memberBytes = inner.Read(member);
				checkedDocuments++;
				bool ok = RoundTrip(codec, memberBytes, kind.Value, member.Path, compressedCtt: false, out string result);
				Console.WriteLine((ok ? "OK   " : "FAIL ") + member.Path + ": " + result);
				if (!ok)
				{
					mismatches++;
				}
			}
		}
		else
		{
			FileDbDocumentKind? kind = extension switch
			{
				".a7minfo" => FileDbDocumentKind.IslandInfo,
				".tmc" => FileDbDocumentKind.MeshPage,
				".ctt" => FileDbDocumentKind.HeightPage,
				_ => null
			};
			if (kind == null)
			{
				Console.Error.WriteLine("no FileDB interpreter for " + extension);
				return 1;
			}
			checkedDocuments = 1;
			bool ok = RoundTrip(codec, bytes, kind.Value, entry.Path, extension == ".ctt", out string result);
			Console.WriteLine((ok ? "OK   " : "FAIL ") + entry.Path + ": " + result);
			if (!ok)
			{
				mismatches++;
			}
		}
		Console.WriteLine($"{checkedDocuments} document(s) decoded, encoded and compared; {mismatches} mismatch(es)");
		return (mismatches == 0 && checkedDocuments != 0) ? 0 : 1;
	}

	private static bool RoundTrip(FileDbIslandCodec codec, byte[] bytes, FileDbDocumentKind kind, string name, bool compressedCtt, out string result)
	{
		try
		{
			byte[] documentBytes = compressedCtt ? DecodeCtt(bytes) : bytes;
			FileDbDocument document = codec.Read(documentBytes, name);
			string xml = codec.Decode(documentBytes, kind, name);
			FileDbPatch patch = codec.Encode(xml, document, kind, name);
			byte[] encodedDocument = patch.Document.Write();
			bool contentIdentical = encodedDocument.AsSpan().SequenceEqual(documentBytes);
			byte[] encoded = compressedCtt ? EncodeCtt(encodedDocument) : encodedDocument;
			bool identical = encoded.AsSpan().SequenceEqual(bytes);
			result = $"{bytes.Length:N0} bytes ({(compressedCtt ? documentBytes.Length.ToString("N0") + " after CTT" : "plain")}), {xml.Length:N0} XML chars, {patch.Report.ChangedAttributes} changed attribute(s), {patch.Report.StructuralChanges} structural change(s), encoded {encoded.Length:N0} bytes, content-identical {contentIdentical}, byte-identical {identical}";
			return contentIdentical;
		}
		catch (Exception ex) when (ex is InvalidDataException || ex is FileDbFormatException || ex is ArgumentException)
		{
			result = ex.GetType().Name + ": " + ex.Message;
			return false;
		}
	}

	private static byte[] DecodeCtt(byte[] data)
	{
		if (data.Length < 10 || !data.AsSpan(0, 4).SequenceEqual("_CTT"u8))
		{
			throw new InvalidDataException("invalid CTT header");
		}
		using MemoryStream stream = new MemoryStream(data, 8, data.Length - 8);
		using ZLibStream zlib = new ZLibStream(stream, CompressionMode.Decompress);
		using MemoryStream output = new MemoryStream();
		zlib.CopyTo(output);
		byte[] bytes = output.ToArray();
		if (BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(4, 4)) != bytes.Length)
		{
			throw new InvalidDataException("CTT size does not match its header");
		}
		return bytes;
	}

	private static byte[] EncodeCtt(byte[] data)
	{
		using MemoryStream output = new MemoryStream();
		output.Write("_CTT"u8);
		Span<byte> size = stackalloc byte[4];
		BinaryPrimitives.WriteInt32LittleEndian(size, data.Length);
		output.Write(size);
		using (ZLibStream zlib = new ZLibStream(output, GameProfiles.Anno1800.IslandFormats.ArchiveMemberCompression, leaveOpen: true))
		{
			zlib.Write(data);
		}
		return output.ToArray();
	}

	private static int Verify(string[] args)
	{
		string gameFolder = GameFolder(args);
		string? prefix = (args.Length > 2 && !args[2].StartsWith("--", StringComparison.Ordinal)) ? args[2].Replace('\\', '/') : null;
		RdaFileSystem fileSystem = RdaFileSystem.Build(ArchivePaths(gameFolder));
		List<RdaFileSystemEntry> entries = (prefix == null ? fileSystem.Files : fileSystem.StartingWith(prefix)).ToList();
		Console.WriteLine($"verifying {entries.Count:N0} entries from {fileSystem.Archives.Count} archive(s){(prefix == null ? "" : " under " + prefix)}");
		Stopwatch stopwatch = Stopwatch.StartNew();
		using RdaFileSystemReader reader = fileSystem.OpenReader();
		long bytes = 0;
		int failures = 0;
		int done = 0;
		foreach (RdaFileSystemEntry entry in entries)
		{
			try
			{
				bytes += reader.Read(entry).Length;
			}
			catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException)
			{
				failures++;
				Console.Error.WriteLine($"FAIL {entry.Path}: {ex.Message}");
			}
			done++;
			if (done % 1000 == 0)
			{
				Console.WriteLine($"{done:N0}/{entries.Count:N0}  {bytes:N0} bytes  {stopwatch.Elapsed.TotalSeconds:F1} s");
			}
		}
		Console.WriteLine($"verified {done:N0} entries, {bytes:N0} bytes in {stopwatch.Elapsed.TotalSeconds:F1} s, {failures} failure(s)");
		return (failures == 0) ? 0 : 1;
	}
}
