using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using IslandEditor.Core.Common;
using IslandEditor.Core.Games;
using IslandEditor.Core.Localization;
using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence;

public sealed class GameArchiveFiles(string indexFolder, bool persistIndex = false)
{
	private const string IndexExtension = ".rdaindex";

	private const int ProgressInterval = 500;

	private readonly Lock _gate = new Lock();

	private readonly Dictionary<string, RdaFileSystem> _indexes = new Dictionary<string, RdaFileSystem>(StringComparer.OrdinalIgnoreCase);

	/// <summary>Steps of the last index build, in the engine's order (file.db, checksum.db, archives).</summary>
	public IReadOnlyList<GameBootStep>? LastBootSteps { get; private set; }

	public static string IndexFolderIn(string workspaceFolder)
	{
		return Path.Combine(workspaceFolder, "archive-index");
	}

	public RdaFileSystem Index(GameInstall install, IProgress<string>? progress = null)
	{
		using (_gate.EnterScope())
		{
			if (_indexes.TryGetValue(install.ArchiveFolder, out RdaFileSystem? value) && value != null && StillCurrent(value))
			{
				return value;
			}
			RdaFileSystem rdaFileSystem = Build(install, progress);
			_indexes[install.ArchiveFolder] = rdaFileSystem;
			return rdaFileSystem;
		}
	}

	private static bool StillCurrent(RdaFileSystem index)
	{
		foreach (RdaArchiveStamp stamp in index.Archives)
		{
			if (RdaArchiveStamp.Of(stamp.Path) != stamp)
			{
				return false;
			}
		}
		return true;
	}

	/// <summary>
	/// Follows the engine: <c>maindata\file.db</c> first, then <c>checksum.db</c> to verify it,
	/// then the archives in the document's <c>ArchiveFiles</c> order. The old glob-and-merge path
	/// is kept only for an install that has no index.
	/// </summary>
	private RdaFileSystem Build(GameInstall install, IProgress<string>? progress)
	{
		if (GameFileDatabase.Exists(install.ArchiveFolder))
		{
			return BuildFromGameIndex(install, progress);
		}
		DiagnosticsLog.Write(LogCategory.Files, $"game index: {GameFileDatabase.DatabaseFileName} is absent from '{install.ArchiveFolder}'; falling back to the archive directory scan", LogLevel.Warning, "GameArchiveFiles.cs", "Build", 0);
		return LoadOrBuild(install, install.Archives().Select(RdaArchiveStamp.Of).ToArray(), progress);
	}

	private RdaFileSystem BuildFromGameIndex(GameInstall install, IProgress<string>? progress)
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		progress?.Report(TextCatalog.F($"Reading the game index: {GameFileDatabase.DatabaseFileName}"));
		using GameFileDatabase database = GameFileDatabase.Open(install.ArchiveFolder);
		GameChecksumResult checksum = GameFileChecksum.Verify(install.ArchiveFolder, install.Executable, database.Md5Hex);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		stopwatch.Stop();

		// The checksum is a short ASCII file next to the index (checksum.db / checksum_h.db); its
		// size is read, not typed (the former 32 was this install's value, not a format constant).
		string checksumPath = GameFileChecksum.PathOf(install.ArchiveFolder)
			?? Path.Combine(install.ArchiveFolder, "checksum.db");

		DiagnosticsLog.Write(LogCategory.Files, $"game index: {Path.GetFileName(database.Path)} v{database.Version}, {database.Files.Count} live files, {database.DeletedRecords} deleted, {database.ResidentRecords} memory-resident, {database.ResidentBuffers.Count} resident buffers, {database.Archives.Count} archives, {database.ParseMilliseconds} ms", LogLevel.Info, "GameArchiveFiles.cs", "BuildFromGameIndex", 0);
		DiagnosticsLog.Write(LogCategory.Files, $"game index: {Path.GetFileName(checksumPath)} {checksum.Status} (expected {checksum.Expected ?? "-"}, computed {checksum.Actual ?? "-"})", checksum.IsVerified ? LogLevel.Info : LogLevel.Warning, "GameArchiveFiles.cs", "BuildFromGameIndex", 0);
		DiagnosticsLog.ReportFact("Game index", $"{Path.GetFileName(database.Path)} v{database.Version}: {database.Files.Count} live files from {database.Archives.Count} archives in {stopwatch.ElapsedMilliseconds} ms; checksum {checksum.Status}");

		long checksumSize = File.Exists(checksumPath) ? new FileInfo(checksumPath).Length : 0;
		LastBootSteps = new GameBootStep[]
		{
			new GameBootStep(GameBootStepKind.Index, database.Path, -1, 0, new FileInfo(database.Path).Length, new FileInfo(database.Path).Length, null, database.ParseMilliseconds, $"v{database.Version}, {database.Files.Count} live, {database.DeletedRecords} deleted, {database.ResidentRecords} resident"),
			new GameBootStep(GameBootStepKind.Checksum, checksumPath, -1, 0, checksumSize, checksumSize, checksum.Actual, 0, checksum.Status.ToString()),
			new GameBootStep(GameBootStepKind.Archives, install.ArchiveFolder, -1, 0, 0, 0, null, 0, $"{database.Archives.Count} archives in ArchiveFiles order"),
		};

		if (!string.IsNullOrEmpty(database.LastArchiveFile) && database.ArchiveNames.Count > 0)
		{
			string last = database.ArchiveNames[^1];
			if (!string.Equals(last, database.LastArchiveFile, StringComparison.OrdinalIgnoreCase))
			{
				DiagnosticsLog.Write(LogCategory.Files, $"game index: LastArchiveFile is '{database.LastArchiveFile}' but the last ArchiveFiles entry is '{last}'", LogLevel.Warning, "GameArchiveFiles.cs", "BuildFromGameIndex", 0);
			}
		}
		return index;
	}

	private RdaFileSystem LoadOrBuild(GameInstall install, RdaArchiveStamp[] stamps, IProgress<string>? progress)
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		string text = IndexFile(install, stamps);
		// The index is read from, and written to, the archives only unless a caller explicitly opts
		// into a persisted cache; nothing outside maindata is required to load the game.
		RdaFileSystem? rdaFileSystem = persistIndex ? TryLoad(text, stamps) : null;
		if (rdaFileSystem != null)
		{
			DiagnosticsLog.Write(LogCategory.Files, $"archive index of {stamps.Length} archives loaded from '{text}' in {stopwatch.ElapsedMilliseconds} ms: {rdaFileSystem.Files.Count} files", LogLevel.Info);
			return rdaFileSystem;
		}
		progress?.Report(TextCatalog.F($"Lecture des archives du jeu : {stamps.Length} archives"));
		RdaFileSystem rdaFileSystem2 = RdaFileSystem.Build(stamps.Select((RdaArchiveStamp stamp) => stamp.Path).ToArray());
		DiagnosticsLog.Write(LogCategory.Files, $"archive index of {stamps.Length} archives built in {stopwatch.ElapsedMilliseconds} ms: {rdaFileSystem2.Files.Count} files", LogLevel.Info);
		DiagnosticsLog.ReportFact("Archive index", $"{rdaFileSystem2.Files.Count} files from {stamps.Length} archives in {stopwatch.ElapsedMilliseconds} ms");
		if (persistIndex)
		{
			Save(install, IndexFile(install, rdaFileSystem2.Archives), rdaFileSystem2);
		}
		return rdaFileSystem2;
	}

	private static RdaFileSystem? TryLoad(string file, IReadOnlyList<RdaArchiveStamp> stamps)
	{
		if (!File.Exists(file))
		{
			return null;
		}
		try
		{
			using FileStream stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 1048576, FileOptions.SequentialScan);
			return RdaFileSystemIndexFile.Read(stream, stamps);
		}
		catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException)
		{
			DiagnosticsLog.WriteException(LogCategory.Files, "archive index '" + file + "' is unreadable and is rebuilt", ex);
			return null;
		}
	}

	private void Save(GameInstall install, string file, RdaFileSystem index)
	{
		string text = file + ".partial-" + Guid.NewGuid().ToString("N");
		try
		{
			Directory.CreateDirectory(indexFolder);
			using (FileStream stream = new FileStream(text, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1048576))
			{
				RdaFileSystemIndexFile.Write(index, stream);
			}
			File.Move(text, file, overwrite: true);
			foreach (string item in from path in Directory.GetFiles(indexFolder, InstallKey(install) + "-*.rdaindex")
				where !path.Equals(file, StringComparison.OrdinalIgnoreCase)
				select path)
			{
				File.Delete(item);
			}
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			DiagnosticsLog.WriteException(LogCategory.Files, "archive index could not be kept in '" + indexFolder + "'; the next session reads the archives again", ex);
		}
		finally
		{
			if (File.Exists(text))
			{
				File.Delete(text);
			}
		}
	}

	private string IndexFile(GameInstall install, IEnumerable<RdaArchiveStamp> stamps)
	{
		string text = string.Join("\n", stamps.Select((RdaArchiveStamp stamp) => $"{stamp.Path}|{stamp.Length}|{stamp.LastWriteTimeUtcTicks}"));
		return Path.Combine(indexFolder, InstallKey(install) + "-" + Hash(text).Substring(0, 32) + ".rdaindex");
	}

	private static string InstallKey(GameInstall install)
	{
		return install.Profile.Id.ToString() + "-" + Hash(Path.GetFullPath(install.ArchiveFolder).ToUpperInvariant()).Substring(0, 16);
	}

	private static string Hash(string text)
	{
		return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
	}
}
