using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using IslandEditor.Formats.Archive;

namespace SoundAudit;

// Inventories the audio the game ships, byte for byte, through the editor's own index
// (maindata\file.db -> RdaFileSystem -> RdaFileSystemReader). Nothing is decoded: the report
// only names fields that the shipped bytes prove.
internal static class Program
{
	private const int WemPrefixBytes = 1024;

	private static int Main(string[] args)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		if (args.Length < 1)
		{
			Console.WriteLine("usage: SoundAudit <gameFolder> [--out report.md] [--probe] [--probe-limit N]");
			Console.WriteLine("       SoundAudit <gameFolder> --dump <index/path> <hexOffset> <length>");
			Console.WriteLine("       SoundAudit <gameFolder> --find <index/path> <ascii>");
			return 2;
		}
		string gameFolder = Path.GetFullPath(args[0]);
		string maindata;
		try
		{
			maindata = MaindataFolder(gameFolder);
		}
		catch (DirectoryNotFoundException ex)
		{
			Console.Error.WriteLine("error: " + ex.Message);
			return 2;
		}
		string? outPath = null;
		bool probe = false;
		int probeLimit = 3;
		string? dumpPath = null;
		long dumpOffset = 0;
		int dumpLength = 64;
		string? findPath = null;
		string? findText = null;
		for (int i = 1; i < args.Length; i++)
		{
			if (args[i] == "--out" && i + 1 < args.Length)
			{
				outPath = args[++i];
			}
			else if (args[i] == "--dump" && i + 3 < args.Length)
			{
				dumpPath = args[++i];
				dumpOffset = long.Parse(args[++i], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
				dumpLength = int.Parse(args[++i], CultureInfo.InvariantCulture);
			}
			else if (args[i] == "--probe")
			{
				probe = true;
			}
			else if (args[i] == "--find" && i + 2 < args.Length)
			{
				findPath = args[++i];
				findText = args[++i];
			}
			else if (args[i] == "--probe-limit" && i + 1 < args.Length)
			{
				probeLimit = int.Parse(args[++i], CultureInfo.InvariantCulture);
			}
		}

		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		Console.WriteLine($"file.db v{database.Version}: {database.Files.Count:N0} live files, {database.Archives.Count} archives");

		if (dumpPath != null)
		{
			if (!index.TryFind(dumpPath, out RdaFileSystemEntry target))
			{
				Console.WriteLine("not in the index: " + dumpPath);
				return 2;
			}
			using RdaFileSystemReader dumpReader = index.OpenReader();
			byte[] all = dumpReader.Read(target);
			Console.WriteLine($"{target.Path}: {all.Length:N0} bytes");
			long start = Math.Max(0, dumpOffset);
			long end = Math.Min(all.Length, start + dumpLength);
			for (long line = start; line < end; line += 16)
			{
				int count = (int)Math.Min(16, end - line);
				string hex = Convert.ToHexString(all.AsSpan((int)line, count));
				string ascii = new string(all.AsSpan((int)line, count).ToArray().Select(b => b >= 0x20 && b <= 0x7E ? (char)b : '.').ToArray());
				Console.WriteLine($"0x{line:X8}  {hex,-48}  {ascii}");
			}
			return 0;
		}

		if (findPath != null && findText != null)
		{
			if (!index.TryFind(findPath, out RdaFileSystemEntry target))
			{
				Console.WriteLine("not in the index: " + findPath);
				return 2;
			}
			using RdaFileSystemReader findReader = index.OpenReader();
			byte[] all = findReader.Read(target);
			byte[] needle = Encoding.ASCII.GetBytes(findText);
			Console.WriteLine($"{target.Path}: {all.Length:N0} bytes, searching '{findText}'");
			int hits = 0;
			for (int at = 0; at <= all.Length - needle.Length && hits < 8; at++)
			{
				if (all.AsSpan(at, needle.Length).SequenceEqual(needle))
				{
					hits++;
					int from = Math.Max(0, at - 16);
					int to = Math.Min(all.Length, at + needle.Length + 16);
					Console.WriteLine($"  0x{at:X8}  {Convert.ToHexString(all.AsSpan(from, to - from))}");
				}
			}
			Console.WriteLine($"hits: {hits}");
			return 0;
		}

		List<RdaFileSystemEntry> banks = new();
		List<RdaFileSystemEntry> wems = new();
		Dictionary<string, long> otherSoundExtensions = new(StringComparer.OrdinalIgnoreCase);
		Dictionary<string, long> otherSoundExtensionBytes = new(StringComparer.OrdinalIgnoreCase);
		long soundFiles = 0;
		long soundBytes = 0;
		foreach (RdaFileSystemEntry entry in index.Files)
		{
			string path = entry.Path;
			if (path.EndsWith(".bnk", StringComparison.OrdinalIgnoreCase))
			{
				banks.Add(entry);
			}
			else if (path.EndsWith(".wem", StringComparison.OrdinalIgnoreCase))
			{
				wems.Add(entry);
			}
			if (path.StartsWith("data/sound/", StringComparison.OrdinalIgnoreCase))
			{
				soundFiles++;
				soundBytes += entry.Entry.Size;
				string extension = Path.GetExtension(path).ToLowerInvariant();
				if (extension.Length == 0)
				{
					extension = "(none)";
				}
				otherSoundExtensions.TryGetValue(extension, out long count);
				otherSoundExtensions[extension] = count + 1;
				otherSoundExtensionBytes.TryGetValue(extension, out long bytes);
				otherSoundExtensionBytes[extension] = bytes + entry.Entry.Size;
			}
		}
		Console.WriteLine($".bnk: {banks.Count:N0}, .wem: {wems.Count:N0}, data/sound: {soundFiles:N0} files / {soundBytes:N0} bytes");

		// ---------------------------------------------------------------- banks
		List<BankInfo> bankInfos = new(banks.Count);
		using (RdaFileSystemReader reader = index.OpenReader())
		{
			int done = 0;
			foreach (RdaFileSystemEntry entry in banks)
			{
				BankInfo info = BankReader.Read(reader, entry);
				bankInfos.Add(info);
				done++;
				if (done % 10 == 0 || done == banks.Count)
				{
					Console.WriteLine($"  banks {done}/{banks.Count}");
				}
			}
		}

		// ---------------------------------------------------------------- wems
		List<WemInfo> wemInfos = new(wems.Count);
		using (RdaFileSystemReader reader = index.OpenReader())
		{
			int done = 0;
			byte[] prefix = new byte[WemPrefixBytes];
			foreach (RdaFileSystemEntry entry in wems)
			{
				wemInfos.Add(WemReader.Read(reader, entry, prefix));
				done++;
				if (done % 10000 == 0 || done == wems.Count)
				{
					Console.WriteLine($"  wems {done}/{wems.Count}");
				}
			}
		}

		// Per-codec totals for bank-embedded media come from each media stream's own fmt chunk.
		foreach (BankInfo bank in bankInfos)
		{
			foreach (DidxEntry media in bank.Media)
			{
				AddMedia(bank, media.CodecName ?? "(bank media without a readable fmt)", media.Size);
			}
		}

		if (probe)
		{
			Probe(bankInfos, wemInfos, probeLimit);
		}

		Console.WriteLine();
		Console.WriteLine($"banks: {bankInfos.Count}, media entries: {bankInfos.Sum(b => (long)b.Media.Count):N0}, media bytes: {bankInfos.Sum(b => b.MediaBytes):N0}");
		foreach (IGrouping<string, DidxEntry> group in bankInfos.SelectMany(b => b.Media).GroupBy(m => m.CodecName ?? "(unreadable)").OrderByDescending(g => g.Count()))
		{
			Console.WriteLine($"  bank media {group.Key,-34} {group.Count(),7:N0} entries  {group.Sum(m => (long)m.Size),14:N0} B");
		}
		foreach (IGrouping<string, WemInfo> group in wemInfos.GroupBy(w => w.CodecName ?? "(unreadable)").OrderByDescending(g => g.Count()))
		{
			Console.WriteLine($"  .wem       {group.Key,-34} {group.Count(),7:N0} files  {group.Sum(w => w.FileSize),14:N0} B");
		}

		if (outPath != null)
		{
			string full = Path.GetFullPath(outPath);
			string? directory = Path.GetDirectoryName(full);
			if (!string.IsNullOrEmpty(directory))
			{
				Directory.CreateDirectory(directory);
			}
			File.WriteAllText(full, Report.Build(gameFolder, database, index, bankInfos, wemInfos, otherSoundExtensions, otherSoundExtensionBytes, soundFiles, soundBytes), new UTF8Encoding(false));
			Console.WriteLine("written: " + full);
		}
		return 0;
	}

	// Resolves <gameFolder>\maindata explicitly. The old code silently retried with the game folder
	// itself, so a mistyped path opened whatever file.db happened to sit there, or none. Both
	// candidates are named in the error, and the fallback is printed instead of being taken quietly.
	private static string MaindataFolder(string gameFolder)
	{
		string maindata = Path.Combine(gameFolder, "maindata");
		if (Directory.Exists(maindata))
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

	private static string Join<T>(IEnumerable<T> values)
	{
		List<T> list = values.Distinct().OrderBy(v => v).ToList();
		return string.Join(",", list.Take(8)) + (list.Count > 8 ? $"(+{list.Count - 8})" : string.Empty);
	}

	private static string DescribeRange(IEnumerable<long> values)
	{
		List<long> list = values.Distinct().OrderBy(v => v).ToList();
		if (list.Count == 0)
		{
			return "none";
		}
		return list.Count == 1 ? $"{list[0]:N0}" : $"{list[0]:N0}..{list[^1]:N0}";
	}

	private static void AddMedia(BankInfo bank, string codec, uint size)
	{
		bank.MediaCodecCount.TryGetValue(codec, out long count);
		bank.MediaCodecCount[codec] = count + 1;
		bank.MediaCodecBytes.TryGetValue(codec, out long bytes);
		bank.MediaCodecBytes[codec] = bytes + size;
	}

	private static void Probe(List<BankInfo> banks, List<WemInfo> wems, int limit)
	{
		Console.WriteLine();
		Console.WriteLine("== probe: banks ==");
		foreach (BankInfo bank in banks.Take(limit))
		{
			Console.WriteLine($"{bank.Path}  {bank.FileSize:N0} B");
			Console.WriteLine($"  chunks: {string.Join(" ", bank.Chunks.Select(c => $"{c.Tag}@{c.Offset}+{c.Size}"))}");
			Console.WriteLine($"  BKHD  : {bank.BankHeaderHex}");
			Console.WriteLine($"  version=0x{bank.Version:X8} id={bank.BankId} lang={bank.LanguageId} media={bank.Media.Count} mediaBytes={bank.MediaBytes:N0} data={bank.DataSize:N0}");
			foreach (DidxEntry media in bank.Media.Take(3))
			{
				Console.WriteLine($"    media id={media.Id} off={media.Offset} size={media.Size} codec=0x{media.CodecTag:X4} {media.CodecName} ch={media.Channels} rate={media.SampleRate} err={media.Error}");
			}
			if (bank.Media.Count > 0)
			{
				Console.WriteLine($"    maxEnd={bank.Media.Max(m => (long)m.Offset + m.Size)} dataSize={bank.DataSize}");
			}
		}
		Console.WriteLine("== probe: wems ==");
		foreach (WemInfo wem in wems.Take(limit * 4))
		{
			Console.WriteLine($"{wem.Path}  {wem.FileSize:N0} B  codec=0x{wem.CodecTag:X4} {wem.CodecName} ch={wem.Channels} rate={wem.SampleRate} avg={wem.AverageBytesPerSecond} fmtSize={wem.FmtSize} cbSize={wem.CbSize}");
			Console.WriteLine($"  fmt   : {wem.FmtHex}");
			Console.WriteLine($"  chunks: {wem.ChunkList}");
		}
		Console.WriteLine("== probe: distinct fmt tails ==");
		foreach (IGrouping<ushort, WemInfo> group in wems.GroupBy(w => w.CodecTag).OrderByDescending(g => g.Count()))
		{
			Console.WriteLine($"codec 0x{group.Key:X4} {group.First().CodecName}  {group.Count():N0} files, fmtSizes={string.Join(",", group.Select(w => w.FmtSize).Distinct().OrderBy(s => s).Take(8))}");
			Console.WriteLine($"  bits={Join(group.Select(w => w.BitsPerSample))} blockAlign={Join(group.Select(w => w.BlockAlign))} ch={Join(group.Select(w => w.Channels))} rate={Join(group.Select(w => w.SampleRate))} avg={DescribeRange(group.Select(w => (long)w.AverageBytesPerSecond))} cbSize={Join(group.Select(w => w.CbSize))}");
			foreach (string hex in group.Select(w => w.FmtTailHex).Where(h => h.Length > 0).Distinct().Take(4))
			{
				Console.WriteLine("  tail " + hex);
			}
			foreach (WemInfo odd in group.Where(w => w.FmtSize < 18).Take(3))
			{
				Console.WriteLine($"  short fmt: {odd.Path} size={odd.FmtSize} bytes={odd.FmtHex} chunks={odd.ChunkList} error={odd.Error}");
			}
		}
	}
}

internal sealed class DidxEntry
{
	public uint Id;
	public uint Offset;
	public uint Size;
	public ushort CodecTag;
	public string? CodecName;
	public ushort Channels;
	public uint SampleRate;
	public uint AverageBytesPerSecond;
	public bool HasRiff;
	public string PrefixHex = string.Empty;
	public string? Error;
}

internal sealed class ChunkInfo
{
	public required string Tag;
	public long Offset;
	public long Size;
	public string SampleHex = string.Empty;
}

internal sealed class BankInfo
{
	public required string Path;
	public required string Language;
	public long FileSize;
	public uint Version;
	public uint BankId;
	public uint LanguageId;
	public string BankHeaderHex = string.Empty;
	public string BankHeaderTailHex = string.Empty;
	public List<ChunkInfo> Chunks = new();
	public List<DidxEntry> Media = new();
	public long MediaBytes;
	public long DataSize;
	public long DataPayloadOffset = -1;
	public long DidxPayloadSize;
	public int DidxRecordsOutsideData;
	public string? Error;
	public Dictionary<string, long> MediaCodecCount = new(StringComparer.Ordinal);
	public Dictionary<string, long> MediaCodecBytes = new(StringComparer.Ordinal);

	public string ChunkSummary => string.Join(" ", Chunks.Select(c => $"{c.Tag}:0x{c.Size:X}"));
}

internal sealed class WemInfo
{
	public required string Path;
	public long FileSize;
	public uint? MediaId;
	public ushort CodecTag;
	public string? CodecName;
	public ushort Channels;
	public uint SampleRate;
	public uint AverageBytesPerSecond;
	public ushort BlockAlign;
	public ushort BitsPerSample;
	public ushort CbSize;
	public uint FmtSize;
	public uint RiffSize;
	public long FmtOffset = -1;
	public long DataOffset = -1;
	public uint? DataSize;
	public string FmtHex = string.Empty;
	public string FmtTailHex = string.Empty;
	public string PrefixHex = string.Empty;
	public string ChunkList = string.Empty;
	public string? Error;
}

internal static class BankReader
{
	private const int MaxChunkLog = 32;

	public static BankInfo Read(RdaFileSystemReader reader, RdaFileSystemEntry entry)
	{
		BankInfo info = new()
		{
			Path = entry.Path,
			Language = Paths.LanguageOf(entry.Path),
			FileSize = entry.Entry.Size,
		};
		byte[] bytes;
		try
		{
			bytes = reader.Read(entry);
		}
		catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is NotSupportedException)
		{
			info.Error = $"{ex.GetType().Name}: {ex.Message}";
			return info;
		}

		ReadOnlySpan<byte> span = bytes;
		if (span.Length < 12)
		{
			info.Error = $"file shorter than 12 bytes ({span.Length})";
			return info;
		}

		int position = 0;
		if (span[0] == 'R' && span[1] == 'I' && span[2] == 'F' && span[3] == 'F')
		{
			position = 12;
		}

		while (position + 8 <= span.Length)
		{
			string tag = Ascii(span.Slice(position, 4));
			if (!IsChunkTag(span.Slice(position, 4)))
			{
				info.Error = $"unrecognised chunk tag at 0x{position:X} ({Hex(span.Slice(position, Math.Min(16, span.Length - position)))})";
				break;
			}
			uint size = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(position + 4, 4));
			long payload = position + 8;
			ChunkInfo chunk = new() { Tag = tag, Offset = payload, Size = size };
			info.Chunks.Add(chunk);
			if (payload + size > span.Length)
			{
				info.Error = $"chunk {tag} at 0x{position:X} claims {size:N0} bytes but only {span.Length - payload:N0} remain";
				break;
			}
			chunk.SampleHex = Hex(span.Slice((int)payload, (int)Math.Min(24, size)));
			if (tag == "BKHD")
			{
				ReadBankHeader(info, span.Slice((int)payload, (int)size));
			}
			else if (tag == "DIDX")
			{
				ReadDidx(info, span.Slice((int)payload, (int)size));
			}
			else if (tag == "DATA")
			{
				info.DataSize = size;
				info.DataPayloadOffset = payload;
			}
			long next = payload + size;
			position = (int)Math.Min(next, span.Length);
			if (info.Chunks.Count > MaxChunkLog)
			{
				break;
			}
		}

		if (info.Chunks.Count > 0 && info.Chunks[^1].Tag != "DATA" && position < span.Length)
		{
			long trailing = span.Length - position;
			if (trailing > 0 && info.Error is null)
			{
				info.Error = $"{trailing:N0} trailing bytes after last chunk (0x{position:X}: {Hex(span.Slice(position, (int)Math.Min(16, trailing)))})";
			}
		}

		info.MediaBytes = info.Media.Sum(m => (long)m.Size);
		info.DidxRecordsOutsideData = info.Media.Count(m => (long)m.Offset + m.Size > info.DataSize);

		// Embedded media is a complete RIFF/WAVE stream at DATA payload + DIDX offset. Reading its
		// fmt chunk identifies the codec without decoding a sample.
		if (info.DataPayloadOffset >= 0)
		{
			foreach (DidxEntry media in info.Media)
			{
				long start = info.DataPayloadOffset + media.Offset;
				if (start < 0 || start + media.Size > bytes.Length)
				{
					media.Error = "media range outside the bank bytes";
					continue;
				}
				WemInfo header = new() { Path = info.Path, FileSize = media.Size };
				WemReader.ParseHeader(span.Slice((int)start, (int)media.Size), header);
				media.HasRiff = header.Error == null;
				media.CodecTag = header.CodecTag;
				media.CodecName = header.CodecName;
				media.Channels = header.Channels;
				media.SampleRate = header.SampleRate;
				media.AverageBytesPerSecond = header.AverageBytesPerSecond;
				media.PrefixHex = header.PrefixHex;
				media.Error = header.Error;
			}
		}
		return info;
	}

	private static void ReadBankHeader(BankInfo info, ReadOnlySpan<byte> payload)
	{
		info.BankHeaderHex = Hex(payload.Slice(0, Math.Min(64, payload.Length)));
		if (payload.Length >= 4)
		{
			info.Version = BinaryPrimitives.ReadUInt32LittleEndian(payload.Slice(0, 4));
		}
		if (payload.Length >= 8)
		{
			info.BankId = BinaryPrimitives.ReadUInt32LittleEndian(payload.Slice(4, 4));
		}
		if (payload.Length >= 12)
		{
			info.LanguageId = BinaryPrimitives.ReadUInt32LittleEndian(payload.Slice(8, 4));
		}
		if (payload.Length > 12)
		{
			info.BankHeaderTailHex = Hex(payload.Slice(12, Math.Min(52, payload.Length - 12)));
		}
	}

	private static void ReadDidx(BankInfo info, ReadOnlySpan<byte> payload)
	{
		info.DidxPayloadSize = payload.Length;
		int count = payload.Length / 12;
		for (int i = 0; i < count; i++)
		{
			ReadOnlySpan<byte> record = payload.Slice(i * 12, 12);
			info.Media.Add(new DidxEntry
			{
				Id = BinaryPrimitives.ReadUInt32LittleEndian(record.Slice(0, 4)),
				Offset = BinaryPrimitives.ReadUInt32LittleEndian(record.Slice(4, 4)),
				Size = BinaryPrimitives.ReadUInt32LittleEndian(record.Slice(8, 4)),
			});
		}
	}

	private static bool IsChunkTag(ReadOnlySpan<byte> tag)
	{
		if (tag.Length < 4)
		{
			return false;
		}
		foreach (byte value in tag)
		{
			if (value < 0x20 || value > 0x7E)
			{
				return false;
			}
		}
		return !(tag[0] == 0 && tag[1] == 0 && tag[2] == 0 && tag[3] == 0);
	}

	internal static string Ascii(ReadOnlySpan<byte> bytes)
	{
		return Encoding.ASCII.GetString(bytes);
	}

	internal static string Hex(ReadOnlySpan<byte> bytes)
	{
		return Convert.ToHexString(bytes);
	}
}

internal static class WemReader
{
	public static WemInfo Read(RdaFileSystemReader reader, RdaFileSystemEntry entry, byte[] prefix)
	{
		WemInfo info = new()
		{
			Path = entry.Path,
			FileSize = entry.Entry.Size,
		};
		string stem = Path.GetFileNameWithoutExtension(entry.Path);
		if (uint.TryParse(stem, NumberStyles.None, CultureInfo.InvariantCulture, out uint id))
		{
			info.MediaId = id;
		}

		int read;
		try
		{
			read = reader.ReadPrefix(entry, prefix);
		}
		catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is NotSupportedException)
		{
			info.Error = $"{ex.GetType().Name}: {ex.Message}";
			return info;
		}
		ReadOnlySpan<byte> span = prefix.AsSpan(0, read);
		ParseHeader(span, info);
		return info;
	}

	/// <summary>
	/// Parses a RIFF/WAVE header from bytes already in memory: a shipped <c>.wem</c> prefix or a
	/// bank-embedded media slice. Only the container and <c>fmt </c> fields are read; no audio.
	/// </summary>
	public static void ParseHeader(ReadOnlySpan<byte> span, WemInfo info)
	{
		if (span.Length < 12)
		{
			info.Error = $"shorter than 12 bytes ({span.Length})";
			return;
		}
		info.PrefixHex = BankReader.Hex(span.Slice(0, Math.Min(32, span.Length)));
		if (!(span[0] == 'R' && span[1] == 'I' && span[2] == 'F' && span[3] == 'F' && span[8] == 'W' && span[9] == 'A' && span[10] == 'V' && span[11] == 'E'))
		{
			info.Error = $"not RIFF/WAVE (0x00: {BankReader.Hex(span.Slice(0, Math.Min(16, span.Length)))})";
			return;
		}
		info.RiffSize = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(4, 4));

		int position = 12;
		bool sawFmt = false;
		List<string> chunks = new();
		while (position + 8 <= span.Length)
		{
			if (!IsPrintableTag(span.Slice(position, 4)))
			{
				if (!sawFmt)
				{
					info.Error = $"unrecognised chunk tag at 0x{position:X} ({BankReader.Hex(span.Slice(position, Math.Min(16, span.Length - position)))})";
				}
				break;
			}
			string tag = BankReader.Ascii(span.Slice(position, 4));
			uint size = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(position + 4, 4));
			long payload = position + 8;
			chunks.Add($"{tag}:0x{size:X}");
			if (payload + size > span.Length)
			{
				// The prefix ended inside this chunk; keep what the header already proved.
				if (tag == "data")
				{
					info.DataOffset = payload;
					info.DataSize = size;
				}
				if (!sawFmt)
				{
					info.Error = $"chunk {tag} at 0x{position:X} size {size:N0} exceeds the {span.Length - payload:N0} prefix bytes";
				}
				break;
			}
			if (tag == "fmt ")
			{
				sawFmt = true;
				info.FmtOffset = payload;
				ReadFmt(info, span.Slice((int)payload, (int)size));
			}
			else if (tag == "data")
			{
				info.DataOffset = payload;
				info.DataSize = size;
			}
			long next = payload + size;
			if ((size & 1) != 0)
			{
				next++;
			}
			position = (int)Math.Min(next, span.Length);
		}
		info.ChunkList = string.Join(" ", chunks);
		if (!sawFmt && info.Error is null)
		{
			info.Error = "no fmt chunk in the first " + span.Length + " bytes";
		}
	}

	private static void ReadFmt(WemInfo info, ReadOnlySpan<byte> payload)
	{
		info.FmtSize = (uint)payload.Length;
		info.FmtHex = BankReader.Hex(payload.Slice(0, Math.Min(80, payload.Length)));
		if (payload.Length >= 16)
		{
			info.CodecTag = BinaryPrimitives.ReadUInt16LittleEndian(payload.Slice(0, 2));
			info.Channels = BinaryPrimitives.ReadUInt16LittleEndian(payload.Slice(2, 2));
			info.SampleRate = BinaryPrimitives.ReadUInt32LittleEndian(payload.Slice(4, 4));
			info.AverageBytesPerSecond = BinaryPrimitives.ReadUInt32LittleEndian(payload.Slice(8, 4));
			info.BlockAlign = BinaryPrimitives.ReadUInt16LittleEndian(payload.Slice(12, 2));
			info.BitsPerSample = BinaryPrimitives.ReadUInt16LittleEndian(payload.Slice(14, 2));
		}
		if (payload.Length >= 18)
		{
			info.CbSize = BinaryPrimitives.ReadUInt16LittleEndian(payload.Slice(16, 2));
		}
		info.CodecName = Codecs.NameOf(info.CodecTag);
		if (info.CodecTag == 0xFFFE && info.CodecName != null && info.BitsPerSample > 0 && info.Channels > 0 && info.SampleRate > 0)
		{
			long expected = (long)info.SampleRate * info.Channels * info.BitsPerSample / 8;
			if (info.AverageBytesPerSecond == expected)
			{
				// No sub-format GUID is present (cbSize = 6); the byte rate proves uncompressed PCM.
				info.CodecName = "PCM (WAVE_FORMAT_EXTENSIBLE)";
			}
		}
		if (payload.Length > 16)
		{
			info.FmtTailHex = BankReader.Hex(payload.Slice(16, Math.Min(64, payload.Length - 16)));
		}
	}

	private static bool IsPrintableTag(ReadOnlySpan<byte> tag)
	{
		if (tag.Length < 4)
		{
			return false;
		}
		foreach (byte value in tag)
		{
			if (value < 0x20 || value > 0x7E)
			{
				return false;
			}
		}
		return true;
	}
}

internal static class Codecs
{
	// WAVE format tags. 0xFFFF / 0x3041 / 0x3042 are Wwise's own codec ids, not Microsoft's.
	public static string? NameOf(ushort tag)
	{
		return tag switch
		{
			0x0001 => "PCM",
			0x0002 => "ADPCM (Microsoft)",
			0x0003 => "IEEE float",
			0x0011 => "ADPCM (IMA)",
			0x0055 => "MP3",
			0x0161 => "WMA v2",
			0x0162 => "WMA Pro",
			0xFFFE => "WAVE_FORMAT_EXTENSIBLE",
			0xFFFF => "Vorbis (Wwise)",
			0x3041 => "Opus (Wwise 0x3041)",
			0x3042 => "Opus (Wwise 0x3042)",
			_ => null,
		};
	}
}

internal static class Paths
{
	/// <summary>
	/// Language folder the path itself names: the segment after the last <c>windows</c> folder.
	/// No language list is baked in; the folder name is whatever the shipped path contains.
	/// </summary>
	public static string LanguageOf(string path)
	{
		int slash = path.LastIndexOf('/');
		string directory = slash < 0 ? string.Empty : path.Substring(0, slash);
		string[] parts = directory.Split('/');
		int windows = Array.FindLastIndex(parts, part => part.Equals("windows", StringComparison.OrdinalIgnoreCase));
		if (windows >= 0)
		{
			return windows + 1 < parts.Length ? parts[windows + 1] : "(windows root)";
		}
		return "(no windows folder)";
	}
}
