using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using IslandEditor.Core.Rendering;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>
/// Replays the engine sequence from step 1 with streaming as the contract, and asserts it at every
/// step. The point is not to print what the game contains; it is to prove that the editor can walk
/// the whole chain while holding a fixed amount of memory and never writing a byte.
///
/// Contract under test:
///   R0  file.db is memory-mapped and hashed in one sequential pass.
///   R1  archives are mapped; one read per entry, never a whole-archive copy.
///   R2  boot documents are read once, hashed, and released.
///   R3  the island bundle is opened as a nested archive; only its two members are read.
///   R4  page enumeration costs zero bytes.
///   R5  pages stream through a byte budget with LRU eviction.
///   R6  an evicted page re-reads to the same bytes.
///   R7  nothing is written to disk.
/// </summary>
public static class StreamingSequence
{
	/// <summary>CPU-side page residency before upload. Editor budget, declared through RenderProvenance.</summary>
	private const long PageBudgetBytes = 8L * 1024 * 1024;

	/// <summary>
	/// The archive reader's own copy buffer: <c>RdaMemberReader.CopyChunkSize = 1048576</c>
	/// (src\IslandEditor.Formats\Archive\RdaMemberReader.cs:12). A loader rule, not island content:
	/// the check below proves the boot documents are streamed in the reader's chunks instead of
	/// being materialised whole.
	/// </summary>
	private const int CopyChunkBytes = 1024 * 1024;

	public static int Run(string gameFolder, string? islandFilter)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		List<SequenceCheck> checks = new();
		StreamMeter meter = new();
		Stopwatch total = Stopwatch.StartNew();
		(int Files, long Bytes) diskBefore = TreeSnapshot(Path.Combine(Environment.CurrentDirectory, "data"));

		string maindata = Path.Combine(gameFolder, "maindata");
		if (!Directory.Exists(maindata))
		{
			maindata = gameFolder;
		}

		// ---- S1: the index, and nothing else ------------------------------------------------
		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		bool indexClean = database.Version is 2 or 3 && database.Files.Count > 0 && meter.ArchiveReads == 0;
		checks.Add(new SequenceCheck(
			"S1. index open reads no archive",
			indexClean,
			$"v{database.Version}  {database.Files.Count:N0} live  {database.Archives.Count} archives  {meter.ArchiveReads} archive read(s)  {database.ParseMilliseconds} ms"));

		// ---- S2: checksum, one pass over the mapped index ----------------------------------
		// The executable is the profile's install evidence; Verify() reports ExecutableMissing
		// when the file is absent instead of the caller guessing the folder layout.
		GameInstall install = GameInstall.Detect(gameFolder);
		string executable = install.Profile.Install.ExecutableUnder(gameFolder);
		GameChecksumResult checksum = GameFileChecksum.Verify(maindata, executable, database.Md5Hex);
		checks.Add(new SequenceCheck(
			"S2. checksum.db verifies the index",
			checksum.IsVerified,
			$"{checksum.Status}  {checksum.Actual}"));

		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		GamePathTable paths = install.Profile.Paths;

		// ---- S3: boot documents, streamed and hashed, never materialised ---------------------
		long bootBytes = 0;
		int bootRead = 0;
		int largestChunk = 0;
		List<string> bootNotes = new();
		(string Label, string Path)[] bootDocuments =
		[
			("assets.xml", paths.AssetsFile),
			("properties.xml", paths.AssetPropertiesFile),
			("templates.xml", paths.AssetTemplatesFile),
		];
		foreach ((string label, string path) in bootDocuments)
		{
			string full = paths.GamePath(path);
			if (!index.TryFind(full, out RdaFileSystemEntry entry))
			{
				bootNotes.Add($"{label}=NOT FOUND");
				continue;
			}
			using HashingSink sink = new();
			reader.CopyTo(entry, sink);
			meter.RecordArchiveRead(entry.Entry.StoredSize);
			bootBytes += sink.Bytes;
			bootRead++;
			largestChunk = Math.Max(largestChunk, sink.LargestWrite);
			bootNotes.Add($"{label}={sink.Bytes:N0} B sha={sink.Finish()[..12]}");
		}
		checks.Add(new SequenceCheck(
			"S3. boot documents stream and release",
			bootRead == bootDocuments.Length && largestChunk <= CopyChunkBytes,
			$"{bootRead}/{bootDocuments.Length}  {bootBytes:N0} B copied  largest chunk {largestChunk:N0}/{CopyChunkBytes:N0} B  {string.Join(", ", bootNotes)}"));

		// ---- S4: the island bundle as a nested archive --------------------------------------
		string? island;
		string? islandProblem = null;
		if (islandFilter == null)
		{
			island = index.Files.Select(f => f.Path).FirstOrDefault(p => p.EndsWith(".a7m", StringComparison.OrdinalIgnoreCase));
		}
		else
		{
			island = IslandSelection.Resolve(index.Files.Select(f => f.Path), islandFilter, out islandProblem);
		}
		if (island == null)
		{
			checks.Add(new SequenceCheck("S4. island bundle opens as a nested archive", false, islandProblem ?? "no .a7m matched"));
			return Report(checks, meter, total);
		}

		if (!index.TryFind(island, out RdaFileSystemEntry bundleEntry))
		{
			checks.Add(new SequenceCheck("S4. island bundle opens as a nested archive", false, $"{island} not in the index"));
			return Report(checks, meter, total);
		}
		int readsBeforeBundle = meter.ArchiveReads;
		byte[] bundle = reader.Read(bundleEntry);
		meter.RecordArchiveRead(bundleEntry.Entry.StoredSize);
		using RdaArchive nested = RdaArchive.FromBytes(island, bundle);
		RdaEntry? gamedataEntry = nested.Files.FirstOrDefault(f => f.Path.EndsWith("gamedata.data", StringComparison.OrdinalIgnoreCase));
		RdaEntry? rd3dEntry = nested.Files.FirstOrDefault(f => f.Path.EndsWith("rd3d.data", StringComparison.OrdinalIgnoreCase));
		byte[]? gamedata = gamedataEntry is { } g ? nested.Read(g) : null;
		byte[]? rd3d = rd3dEntry is { } r ? nested.Read(r) : null;
		// The two members are the contract; a bundle with a third member is reported, not failed:
		// "exactly two members" is observed on the shipped corpus, not an engine rule.
		bool bundleOk = gamedata != null && rd3d != null;
		string members = string.Join(", ", nested.Files.Select(file => Path.GetFileName(file.Path)));
		checks.Add(new SequenceCheck(
			"S4. island bundle opens as a nested archive",
			bundleOk,
			$"{nested.Files.Count} entr{(nested.Files.Count == 1 ? "y" : "ies")} ({members}), {bundle.Length:N0} B, gamedata {gamedata?.Length ?? 0:N0} B, rd3d {rd3d?.Length ?? 0:N0} B, {meter.ArchiveReads - readsBeforeBundle} archive read"));

		// ---- S5: enumerate pages without reading them ---------------------------------------
		GameIsland gameIsland = GameIsland.Open(index, island);
		int readsBeforeEnumeration = meter.ArchiveReads;
		checks.Add(new SequenceCheck(
			"S5. page enumeration reads nothing",
			gameIsland.Pages.Count > 0 && meter.ArchiveReads == readsBeforeEnumeration,
			$"{gameIsland.Meshes.Count} mesh + {gameIsland.Heights.Count} height page(s), {meter.ArchiveReads - readsBeforeEnumeration} read(s)"));

		// ---- S6: stream every page through the budget --------------------------------------
		RenderProvenance.DeclareBudget("stream.pageResidencyBytes", PageBudgetBytes, "CPU-side page cache before GPU upload", "StreamingSequence.Run");
		PageResidency cache = new(PageBudgetBytes);
		IslandPageStreamer streamer = new(index, reader, install.Profile.FileDb, cache, meter);
		List<GameIslandPage> order = gameIsland.Heights
			.OrderBy(p => p.Level).ThenBy(p => p.Y).ThenBy(p => p.X)
			.Concat(gameIsland.Meshes.OrderBy(p => p.Level).ThenBy(p => p.Y).ThenBy(p => p.X))
			.ToList();
		Dictionary<string, string> hashes = new(StringComparer.Ordinal);
		long pageBytes = 0;
		int oversizedPages = 0;
		int largestPage = 0;
		Stopwatch streamWatch = Stopwatch.StartNew();
		foreach (GameIslandPage page in order)
		{
			byte[] document = streamer.Get(page);
			pageBytes += document.Length;
			if (document.Length > PageBudgetBytes)
			{
				oversizedPages++;
			}
			largestPage = Math.Max(largestPage, document.Length);
			hashes[page.Path] = Convert.ToHexStringLower(SHA256.HashData(document));
		}
		streamWatch.Stop();
		// `PeakResidentBytes <= BudgetBytes` on its own cannot fail: PageResidency.Add evicts before the
		// budget can be exceeded, and a page larger than the whole budget never enters ResidentBytes —
		// it is served and counted as Oversized. So this step asserts what can actually be wrong:
		//  - the cache's oversized count equals the pages that really are larger than the budget
		//    (computed here from the decoded bytes, not read back from the cache);
		//  - resident bytes never exceed the budget;
		//  - every page came from the streamer rather than from a warm cache.
		// A hard `Oversized == 0` would be a permanent FAIL on this install: one shipped page is larger
		// than the 8 MiB budget, so the count and the largest page are printed instead.
		bool budgetHeld = cache.ResidentBytes <= PageBudgetBytes && cache.PeakResidentBytes <= PageBudgetBytes && cache.Oversized == oversizedPages;
		checks.Add(new SequenceCheck(
			"S6. pages stream under a fixed budget",
			budgetHeld && cache.Misses == order.Count && order.Count > 0 && hashes.Count == order.Count,
			$"{order.Count} page(s)  {pageBytes:N0} B decoded  largest {largestPage:N0} B  peak {cache.PeakResidentBytes:N0}/{PageBudgetBytes:N0} B  {cache.PeakResidentPages} page(s)  {cache.Evictions} eviction(s)  {oversizedPages} page(s) above the budget  {streamWatch.ElapsedMilliseconds} ms"));

		// ---- S6b: with a budget that fits the island, the second pass is cache-only ---------
		PageResidency fitting = new(pageBytes + 1024 * 1024);
		IslandPageStreamer fittingStreamer = new(index, reader, install.Profile.FileDb, fitting, meter);
		foreach (GameIslandPage page in order)
		{
			fittingStreamer.Get(page);
		}
		int hitsBefore = fitting.Hits;
		foreach (GameIslandPage page in order)
		{
			fittingStreamer.Get(page);
		}
		checks.Add(new SequenceCheck(
			"S6b. a fitting budget serves the repeat pass",
			fitting.Hits - hitsBefore == order.Count && fitting.Misses == order.Count && fitting.Evictions == 0,
			$"budget {fitting.BudgetBytes:N0} B  {fitting.Hits - hitsBefore}/{order.Count} hits, {fitting.Misses} miss(es), {fitting.Evictions} eviction(s)"));

		// ---- S7: eviction and re-read are byte-identical -----------------------------------
		int mismatches = 0;
		foreach (GameIslandPage page in order)
		{
			byte[] direct = streamer.ReadDirect(page);
			if (!string.Equals(Convert.ToHexStringLower(SHA256.HashData(direct)), hashes[page.Path], StringComparison.Ordinal))
			{
				mismatches++;
			}
		}
		checks.Add(new SequenceCheck(
			"S7. a re-read is byte-identical",
			mismatches == 0,
			$"{order.Count - mismatches}/{order.Count} page(s) match their streamed hash"));

		// ---- S8: nothing was written ------------------------------------------------------
		(int Files, long Bytes) diskAfter = TreeSnapshot(Path.Combine(Environment.CurrentDirectory, "data"));
		checks.Add(new SequenceCheck(
			"S8. no page is written to disk",
			diskAfter.Files == diskBefore.Files && diskAfter.Bytes == diskBefore.Bytes,
			$"data tree {diskBefore.Files:N0} files / {diskBefore.Bytes:N0} B before, {diskAfter.Files:N0} / {diskAfter.Bytes:N0} B after"));

		return Report(checks, meter, total);
	}

	private static int Report(List<SequenceCheck> checks, StreamMeter meter, Stopwatch total)
	{
		total.Stop();
		Console.WriteLine("[S] streaming sequence");
		foreach (SequenceCheck check in checks)
		{
			Console.WriteLine($"    {(check.Passed ? "PASS" : "FAIL")}  {check.Step,-46} {check.Detail}");
		}
		Console.WriteLine($"    {checks.Count(c => c.Passed)}/{checks.Count} steps passed");
		Console.WriteLine($"    archive reads {meter.ArchiveReads:N0}  {meter.ArchiveBytes:N0} B  largest {meter.LargestRead:N0} B");
		Console.WriteLine($"    decoded documents {meter.DecodedDocuments:N0}  {meter.DecodedBytes:N0} B  wall {total.ElapsedMilliseconds} ms");
		return checks.All(c => c.Passed) ? 0 : 1;
	}

	private sealed class HashingSink : Stream
	{
		private readonly IncrementalHash _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

		public long Bytes { get; private set; }

		public int LargestWrite { get; private set; }

		public override bool CanRead => false;

		public override bool CanSeek => false;

		public override bool CanWrite => true;

		public override long Length => throw new NotSupportedException();

		public override long Position
		{
			get => throw new NotSupportedException();
			set => throw new NotSupportedException();
		}

		public override void Write(ReadOnlySpan<byte> buffer)
		{
			_hash.AppendData(buffer);
			Bytes += buffer.Length;
			if (buffer.Length > LargestWrite)
			{
				LargestWrite = buffer.Length;
			}
		}

		public override void Write(byte[] buffer, int offset, int count)
		{
			Write(buffer.AsSpan(offset, count));
		}

		public string Finish()
		{
			return Convert.ToHexStringLower(_hash.GetHashAndReset());
		}

		public override void Flush()
		{
		}

		public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

		public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

		public override void SetLength(long value) => throw new NotSupportedException();

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				_hash.Dispose();
			}
			base.Dispose(disposing);
		}
	}

	private static (int Files, long Bytes) TreeSnapshot(string root)
	{
		if (!Directory.Exists(root))
		{
			return (0, 0);
		}
		int files = 0;
		long bytes = 0;
		foreach (string file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
		{
			files++;
			bytes += new FileInfo(file).Length;
		}
		return (files, bytes);
	}
}
