using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using IslandEditor.Core.Common;
using IslandEditor.Core.Games;
using IslandEditor.Core.Localization;
using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence;

/// <summary>
/// Executes the engine's boot sequence against the installed game and records every step:
/// the user config, the index, its checksum, the archives, then the config documents in the
/// order the binary reads them.
///
/// Proven order (instruction order in <c>boot_load_filedb_and_config</c>, 0x1400e0db0 —
/// <c>corpus\named.c:9873..9899</c>):
/// file.db -> checksum.db -> assets.xml -> properties.xml -> templates.xml -> benchmark.rda.
/// The remaining config classes follow from their shipped path table.
/// </summary>
public sealed class GameBootSequence(GameArchiveFiles archives)
{
	// A document larger than this is hashed through a streaming sink instead of being kept in memory
	// (assets.xml is ~289 MB; the engine reads it, the editor only needs its record and digest here).
	private const int RetainLimit = 8 * 1024 * 1024;

	// The literal the engine formats at 0x1400e0f28 (UTF-16 string at 0x1450552e0). It is a path
	// relative to the install's archive folder (maindata), not a game-data path, and it is not one of
	// the archives listed in file.db's ArchiveFiles.
	private const string BenchmarkArchive = "benchmark.rda";

	public static GameBootData? LastRun { get; private set; }

	/// <summary>
	/// <c>--boot &lt;game folder&gt; [report.md]</c>: builds the index the engine's way, runs the boot
	/// sequence and prints every step in the engine's order. Fails on a read error or on a missing
	/// document the boot function requires; the optional benchmark archive and the user config do not
	/// fail the run, because the engine does not require them either.
	/// </summary>
	public static int Run(string gameFolder, string? outPath)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		GameInstall install = GameInstall.Detect(gameFolder);
		string indexFolder = install.ArchiveFolder;
		GameBootData data = new GameBootSequence(new GameArchiveFiles(indexFolder)).Run(install, null, CancellationToken.None);
		Console.WriteLine($"[boot] {install.Profile.DisplayName}  {install.ArchiveFolder}");
		foreach (GameBootStep step in data.Steps)
		{
			Console.WriteLine($"    {step.Describe()}");
		}
		Console.WriteLine($"    {data.Summary()}");
		if (outPath != null)
		{
			StringBuilder report = new();
			report.AppendLine("# Boot sequence");
			report.AppendLine();
			report.AppendLine($"`{install.ArchiveFolder}`");
			report.AppendLine();
			report.AppendLine("| step | kind | path | size | sha256 | ms | note |");
			report.AppendLine("|---|---|---|---:|---|---:|---|");
			foreach (GameBootStep step in data.Steps)
			{
				report.AppendLine($"| {(step.IsBootStep ? "boot" : "config")} | {step.Kind} | `{step.Path}` | {(step.Size > 0 ? step.Size.ToString("N0", CultureInfo.InvariantCulture) : "-")} | {step.Sha256 ?? "-"} | {step.ElapsedMilliseconds:N0} | {step.Note ?? ""} |");
			}
			File.WriteAllText(outPath, report.ToString());
			Console.WriteLine($"    report -> {outPath}");
		}
		int requiredMissing = data.Steps.Count(step => step.Note != null && step.Note.StartsWith("NOT FOUND", StringComparison.Ordinal) && step.Kind is GameBootStepKind.Index or GameBootStepKind.Assets or GameBootStepKind.Properties or GameBootStepKind.Templates);
		return data.Errors == 0 && requiredMissing == 0 ? 0 : 1;
	}

	public GameBootData Run(GameInstall install, IProgress<string>? progress, CancellationToken token)
	{
		GamePathTable paths = install.Profile.Paths;
		RdaFileSystem index = archives.Index(install, progress);
		List<GameBootStep> steps = new List<GameBootStep>(64);
		if (archives.LastBootSteps != null)
		{
			steps.AddRange(archives.LastBootSteps);
		}

		// The user config location is the engine's own documented path; EngineIni owns it
		// (%USERPROFILE%\Documents\Anno 1800\config\engine.ini), so it is not retyped here.
		string userConfig = EngineIni.DefaultPath;
		string? userConfigText = null;
		long userStart = Stopwatch.GetTimestamp();
		if (File.Exists(userConfig))
		{
			userConfigText = File.ReadAllText(userConfig);
		}
		steps.Add(new GameBootStep(GameBootStepKind.UserConfig, userConfig, -1, 0, 0, 0, null, Elapsed(userStart), userConfigText == null ? "NOT FOUND" : "read"));

		byte[]? assets = Read(index, paths.GamePath(paths.AssetsFile), GameBootStepKind.Assets, steps, token);
		byte[]? properties = Read(index, paths.GamePath(paths.AssetPropertiesFile), GameBootStepKind.Properties, steps, token);
		byte[]? templates = Read(index, paths.GamePath(paths.AssetTemplatesFile), GameBootStepKind.Templates, steps, token);
		// 0x1400e0f28: after the three documents the engine formats the literal
		// L"maindata/benchmark.rda" (0x1450552e0), splits it on '|' (0x1400e0f50..0x1400e0fd1) and
		// mounts the archive it names only when VFS_Exists is true (0x1400e0f29 -> 0x1400e1066 ->
		// CArchive_ReadDirectory 0x1400e10a6). It is an optional archive outside ArchiveFiles, so an
		// absent file is not an error — but the step has to appear for the order to be the engine's.
		ProbeBenchmark(install, steps);
		byte[]? engineSettings = Read(index, paths.GamePath(paths.EngineSettingsFile), GameBootStepKind.EngineSettings, steps, token);
		List<(string Path, byte[] Bytes)> ambients = ReadClass(index, paths.GamePath(paths.AmbientLocalFolder), GameBootStepKind.AmbientSettings, steps, token);
		if (paths.AmbientGlobalFolder != null)
		{
			ambients.AddRange(ReadClass(index, paths.GamePath(paths.AmbientGlobalFolder), GameBootStepKind.AmbientSettings, steps, token));
		}
		List<(string Path, byte[] Bytes)> materialSets = ReadClass(index, paths.GamePath(paths.MaterialSetsFolder), GameBootStepKind.MaterialSets, steps, token);
		byte[]? propSets = Read(index, paths.GamePath(paths.PropSetsFile), GameBootStepKind.PropSets, steps, token);
		byte[]? camera = Read(index, paths.GamePath(paths.CameraFile), GameBootStepKind.Camera, steps, token);

		GameBootData data = new GameBootData
		{
			Steps = steps,
			UserConfigPath = userConfig,
			UserConfigText = userConfigText,
			Assets = assets,
			Properties = properties,
			Templates = templates,
			EngineSettings = engineSettings,
			AmbientSettings = ambients,
			MaterialSets = materialSets,
			PropSets = propSets,
			Camera = camera,
		};
		LastRun = data;
		return data;
	}

	/// <summary>
	/// Probes the optional benchmark archive the engine mounts after <c>templates.xml</c>. Absent is
	/// the normal case (the engine's <c>VFS_Exists</c> gate is false and it skips the mount), so it is
	/// reported, never failed. Present is recorded with its entry count, which is what
	/// <c>CArchive_ReadDirectory</c> (0x1400e10a6) would produce.
	/// </summary>
	private static GameBootStep ProbeBenchmark(GameInstall install, List<GameBootStep> steps)
	{
		string path = Path.Combine(install.ArchiveFolder, BenchmarkArchive);
		long start = Stopwatch.GetTimestamp();
		GameBootStep step;
		if (!File.Exists(path))
		{
			step = new GameBootStep(GameBootStepKind.Benchmark, path, -1, 0, 0, 0, null, Elapsed(start), "NOT FOUND — optional archive: 0x1400e0f29 VFS_Exists is false, so 0x1400e10a6 CArchive_ReadDirectory is skipped");
			steps.Add(step);
			return step;
		}
		try
		{
			long length = new FileInfo(path).Length;
			int entries;
			using (RdaArchive archive = RdaArchive.Open(path))
			{
				entries = archive.Files.Count;
			}
			step = new GameBootStep(GameBootStepKind.Benchmark, path, -1, 0, length, length, null, Elapsed(start), $"optional: mounted, {entries:N0} entr{(entries == 1 ? "y" : "ies")}");
		}
		catch (Exception ex) when (IsReadFailure(ex))
		{
			step = new GameBootStep(GameBootStepKind.Benchmark, path, -1, 0, 0, 0, null, Elapsed(start), $"ERROR: {ex.GetType().Name}: {ex.Message}");
			DiagnosticsLog.WriteException(LogCategory.Files, $"boot benchmark '{path}'", ex, "GameBootSequence.cs", "ProbeBenchmark", 0);
		}
		steps.Add(step);
		return step;
	}

	private static byte[]? Read(RdaFileSystem index, string path, GameBootStepKind kind, List<GameBootStep> steps, CancellationToken token)
	{
		long start = Stopwatch.GetTimestamp();
		if (!index.TryFind(path, out RdaFileSystemEntry entry))
		{
			steps.Add(new GameBootStep(kind, path, -1, 0, 0, 0, null, Elapsed(start), "NOT FOUND"));
			return null;
		}
		token.ThrowIfCancellationRequested();
		if (entry.Entry.Size > RetainLimit)
		{
			// The engine loads assets.xml at boot and keeps it; the editor cannot hold 289 MB, so the
			// document is recorded here (archive, offset, size) and its content is read once by the
			// consumer that parses it. Reading it here only to hash it would double the 289 MB read.
			steps.Add(Record(kind, entry, entry.Entry.Size, string.Empty, Elapsed(start), "content read by its consumer, not duplicated here"));
			return null;
		}
		try
		{
			using RdaFileSystemReader reader = index.OpenReader();
			byte[] bytes = reader.Read(entry);
			steps.Add(Record(kind, entry, bytes.LongLength, Hash(bytes), Elapsed(start), null));
			return bytes;
		}
		catch (Exception ex) when (IsReadFailure(ex))
		{
			steps.Add(Failed(kind, entry, Elapsed(start), ex));
			DiagnosticsLog.WriteException(LogCategory.Files, $"boot {kind} '{path}'", ex, "GameBootSequence.cs", "Read", 0);
			return null;
		}
	}

	private static List<(string Path, byte[] Bytes)> ReadClass(RdaFileSystem index, string folder, GameBootStepKind kind, List<GameBootStep> steps, CancellationToken token)
	{
		List<(string, byte[])> documents = new List<(string, byte[])>();
		string prefix = folder.TrimEnd('/') + "/";
		using RdaFileSystemReader reader = index.OpenReader();
		foreach (RdaFileSystemEntry entry in index.StartingWith(prefix))
		{
			if (!entry.Path.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			token.ThrowIfCancellationRequested();
			long start = Stopwatch.GetTimestamp();
			try
			{
				if (entry.Entry.Size > RetainLimit)
				{
					using HashingSink sink = new HashingSink();
					reader.CopyTo(entry, sink);
					steps.Add(Record(kind, entry, entry.Entry.Size, sink.Hash(), Elapsed(start), "not retained"));
					continue;
				}
				byte[] bytes = reader.Read(entry);
				documents.Add((entry.Path, bytes));
				steps.Add(Record(kind, entry, bytes.LongLength, Hash(bytes), Elapsed(start), null));
			}
			catch (Exception ex) when (IsReadFailure(ex))
			{
				steps.Add(Failed(kind, entry, Elapsed(start), ex));
				DiagnosticsLog.WriteException(LogCategory.Files, $"boot {kind} '{entry.Path}'", ex, "GameBootSequence.cs", "ReadClass", 0);
			}
		}
		return documents;
	}

	private static bool IsReadFailure(Exception ex)
	{
		return ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException || ex is NotSupportedException || ex is ArgumentException;
	}

	private static GameBootStep Failed(GameBootStepKind kind, RdaFileSystemEntry entry, long elapsed, Exception ex)
	{
		return new GameBootStep(kind, entry.Path, entry.Archive, entry.Entry.Offset, entry.Entry.StoredSize, entry.Entry.Size, null, elapsed, $"ERROR: {ex.GetType().Name}: {ex.Message}");
	}

	private static GameBootStep Record(GameBootStepKind kind, RdaFileSystemEntry entry, long size, string? hash, long elapsed, string? note)
	{
		return new GameBootStep(kind, entry.Path, entry.Archive, entry.Entry.Offset, entry.Entry.StoredSize, size, hash, elapsed, note);
	}

	private static string Hash(byte[] bytes)
	{
		return Convert.ToHexStringLower(SHA256.HashData(bytes)).Substring(0, 16);
	}

	private static long Elapsed(long start)
	{
		return (long)Stopwatch.GetElapsedTime(start).TotalMilliseconds;
	}

	private sealed class HashingSink : Stream
	{
		private readonly IncrementalHash _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
		private long _length;

		public string Hash()
		{
			return Convert.ToHexStringLower(_hash.GetHashAndReset()).Substring(0, 16);
		}

		public override bool CanRead => false;
		public override bool CanSeek => false;
		public override bool CanWrite => true;
		public override long Length => _length;
		public override long Position { get => _length; set => throw new NotSupportedException(); }

		public override void Flush()
		{
		}

		public override int Read(byte[] buffer, int offset, int count)
		{
			throw new NotSupportedException();
		}

		public override long Seek(long offset, SeekOrigin origin)
		{
			throw new NotSupportedException();
		}

		public override void SetLength(long value)
		{
			throw new NotSupportedException();
		}

		public override void Write(byte[] buffer, int offset, int count)
		{
			_hash.AppendData(buffer, offset, count);
			_length += count;
		}

		public override void Write(ReadOnlySpan<byte> buffer)
		{
			_hash.AppendData(buffer);
			_length += buffer.Length;
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				_hash.Dispose();
			}
			base.Dispose(disposing);
		}
	}
}
