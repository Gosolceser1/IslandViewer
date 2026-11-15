using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>
/// The legacy default sequence: <c>SequenceCore &lt;gameFolder&gt; [islandName]</c> reads the
/// game only in the engine's order and prints what it resolved. This is the fallthrough after the
/// command dispatch chain; it keeps the original exit codes and the unguarded
/// <c>GameFileDatabase.Open</c> behaviour.
/// </summary>
internal static class DefaultSequence
{
	internal static int Run(string[] args)
	{
		string gameFolder = Path.GetFullPath(args[0]);
		string maindata = Path.Combine(gameFolder, "maindata");
		if (!Directory.Exists(maindata))
		{
			maindata = gameFolder;
		}
	
		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		Console.WriteLine($"[1] file.db      v{database.Version}  {database.Files.Count:N0} live  {database.DeletedRecords:N0} deleted  {database.ResidentRecords:N0} resident  {database.Archives.Count} archives  {database.ParseMilliseconds} ms");
		Console.WriteLine($"    md5          {database.Md5Hex}");
	
		// The executable is the profile's install evidence (GameInstallEvidence.ExecutablePath),
		// not a literal here. Verify() reports ExecutableMissing when the file is absent, so the
		// former Directory.Exists probe is unnecessary.
		GameInstall install = GameInstall.Detect(gameFolder);
		string executable = install.Profile.Install.ExecutableUnder(gameFolder);
		GameChecksumResult checksum = GameFileChecksum.Verify(maindata, executable, database.Md5Hex);
		Console.WriteLine($"[2] checksum.db  {checksum.Status}  {checksum.Actual}");
	
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
	
		GamePathTable paths = install.Profile.Paths;
	
		Console.WriteLine("[3] archives     " + string.Join(", ", database.ArchiveNames.Select(Path.GetFileName)));
	
		foreach ((string label, string path) in new[]
		{
			("assets.xml", paths.AssetsFile),
			("properties.xml", paths.AssetPropertiesFile),
			("templates.xml", paths.AssetTemplatesFile),
		})
		{
			Report(index, label, paths.GamePath(path));
		}
	
		string? island = args.Length > 1
			? index.Files.Select(f => f.Path).FirstOrDefault(p => p.EndsWith(".a7m", StringComparison.OrdinalIgnoreCase) && p.Contains(args[1], StringComparison.OrdinalIgnoreCase))
			: index.Files.Select(f => f.Path).FirstOrDefault(p => p.EndsWith(".a7m", StringComparison.OrdinalIgnoreCase));
		if (island == null)
		{
			Console.WriteLine("[4] island       NOT FOUND");
			return 0;
		}
		Console.WriteLine($"[4] island       {island}");
	
		string gamedata = island + "|gamedata.data";
		string rd3d = island + "|rd3d.data";
		Report(index, "gamedata.data", gamedata);
		Report(index, "rd3d.data", rd3d);
	
		byte[]? rd3dBytes = TryRead(index, reader, rd3d);
		if (rd3dBytes != null)
		{
			Console.WriteLine("[5] rd3d header (typed by the shipped schema)");
			foreach (KeyValuePair<string, string> pair in TypedDocument.Read(rd3dBytes, install, FileDbDocumentKind.Rd3d, rd3d, name => name is "MaterialMapWidth" or "MaterialMapHeight" or "MaterialIDBlockSize" or "GridWidth" or "GridHeight" or "NodeSize" or "PageSize" or "TintMapWidth" or "TintMapHeight" or "MinMeshLevel" or "NodesPerMeshCluster" or "UnitScale" or "HeightPageBorderTexels" or "UsingSplitImageHeightMaps"))
			{
				Console.WriteLine($"    {pair.Key,-28} {pair.Value}");
			}
		}
	
		byte[]? gamedataBytes = TryRead(index, reader, gamedata);
		if (gamedataBytes != null)
		{
			Console.WriteLine("[6] island names (from gamedata.data)");
			foreach (KeyValuePair<string, string> pair in TypedDocument.Read(gamedataBytes, install, FileDbDocumentKind.GameData, gamedata, name => name.Contains("Ambient", StringComparison.OrdinalIgnoreCase) || name.Contains("MaterialSet", StringComparison.OrdinalIgnoreCase) || name.Contains("Vegetation", StringComparison.OrdinalIgnoreCase)))
			{
				Console.WriteLine($"    {pair.Key,-28} {pair.Value}");
			}
		}
	
		// [7] The island bundle is a nested RDA 2.2: the pages live inside the .a7m, not in file.db.
		// This is the engine's nested mount (CArchive_Mount recursion), done in memory.
		byte[]? bundle = TryRead(index, reader, island);
		if (bundle != null)
		{
			using RdaArchive archive = RdaArchive.FromBytes(island, bundle);
			Console.WriteLine($"[7] island bundle: {archive.Files.Count:N0} entries inside {Path.GetFileName(island)} ({bundle.Length:N0} B)");
			foreach (IGrouping<string, RdaEntry> group in archive.Files.GroupBy(f => Path.GetExtension(f.Path).ToLowerInvariant()).OrderByDescending(g => g.Sum(f => f.Size)))
			{
				Console.WriteLine($"    {group.Key,-12} {group.Count(),6:N0}  {group.Sum(f => f.Size),14:N0} B");
			}
		}
	
		// [7b] Where the island's pages actually live in the live index (the _gamedata copies are
		// tombstones; the shipped pages must be somewhere else).
		string islandName = Path.GetFileNameWithoutExtension(island);
		List<RdaFileSystemEntry> related = index.Files.Where(f => f.Path.Contains(islandName, StringComparison.OrdinalIgnoreCase)).ToList();
		Console.WriteLine($"[7b] live files containing '{islandName}': {related.Count:N0}");
		foreach (IGrouping<string, RdaFileSystemEntry> group in related.GroupBy(f => Path.GetExtension(f.Path).ToLowerInvariant()).OrderByDescending(g => g.Sum(f => f.Entry.Size)).Take(8))
		{
			Console.WriteLine($"    {group.Key,-12} {group.Count(),6:N0}  {group.Sum(f => f.Entry.Size),14:N0} B   e.g. {group.First().Path}");
		}
		// [8] The island as a page set: the reader the renderer will pull from.
		GameIsland gameIsland = GameIsland.Open(index, island);
		Console.WriteLine($"[8] GameIsland  '{gameIsland.Name}'  {gameIsland.Meshes.Count:N0} mesh page(s), {gameIsland.Heights.Count:N0} height page(s)");
		foreach (IGrouping<int, GameIslandPage> group in gameIsland.Meshes.GroupBy(p => p.Level).OrderBy(g => g.Key))
		{
			Console.WriteLine($"    meshes  level {group.Key}: {group.Count(),3:N0}  {group.Sum(p => p.Size),12:N0} B");
		}
		foreach (IGrouping<int, GameIslandPage> group in gameIsland.Heights.GroupBy(p => p.Level).OrderBy(g => g.Key))
		{
			Console.WriteLine($"    heights level {group.Key}: {group.Count(),3:N0}  {group.Sum(p => p.Size),12:N0} B");
		}
		// [9] The first height page: _CTT + u32 uncompressed size + zlib(FileDB document).
		GameIslandPage? heightPage = gameIsland.Heights.FirstOrDefault();
		if (heightPage == null)
		{
			Console.WriteLine("[9] height page  NOT FOUND");
		}
		else
		{
			HeightPage page = new HeightPageReader(index, reader, install.Profile.FileDb).Read(heightPage);
			Console.WriteLine($"[9] height page  level {page.Header.Level}  {page.Header.X}x{page.Header.Y}  {page.Header.Path}");
			Console.WriteLine($"    magic          {page.Header.Magic} ({IslandPageBytes.Hex(HeightPageReader.Magic)})  header {page.Header.HeaderHex}");
			Console.WriteLine($"    zlib           {page.Header.ZlibHeader}");
			Console.WriteLine($"    compressed     {page.Header.StoredSize,12:N0} B");
			Console.WriteLine($"    uncompressed   {page.Header.DocumentSize,12:N0} B");
			WriteDocumentInfo(page.Info);
		}
	
		// [10] The first mesh page: a plain FileDB document (chunk mesh).
		GameIslandPage? meshPage = gameIsland.Meshes.FirstOrDefault();
		if (meshPage == null)
		{
			Console.WriteLine("[10] mesh page  NOT FOUND");
		}
		else
		{
			MeshPage page = new MeshPageReader(index, reader, install.Profile.FileDb).Read(meshPage);
			Console.WriteLine($"[10] mesh page  level {page.Header.Level}  {page.Header.X}x{page.Header.Y}  {page.Header.Path}");
			Console.WriteLine($"    magic          {(page.Header.Magic == "none" ? "none (plain FileDB document)" : page.Header.Magic)}  head {page.Header.HeaderHex}");
			Console.WriteLine($"    compressed     {page.Header.StoredSize,12:N0} B");
			Console.WriteLine($"    uncompressed   {page.Header.DocumentSize,12:N0} B");
			WriteDocumentInfo(page.Info);
			WriteBuffers(page.Buffers);
		}
	
		// [10b] The first mesh page is an empty chunk grid; the largest page shows the buffers.
		GameIslandPage? largestMesh = gameIsland.Meshes.OrderByDescending(p => p.Size).FirstOrDefault();
		if (largestMesh != null && largestMesh != meshPage)
		{
			MeshPage page = new MeshPageReader(index, reader, install.Profile.FileDb).Read(largestMesh);
			Console.WriteLine($"[10b] largest mesh page  level {page.Header.Level}  {page.Header.X}x{page.Header.Y}  {page.Header.Path}");
			WriteBuffers(page.Buffers);
		}
		// [11] The chain check: each step's result is what the next step needs.
		Console.WriteLine("[11] sequence verification");
		IReadOnlyList<SequenceCheck> checks = SequenceVerification.Run(install, database, checksum, index, reader, island);
		foreach (SequenceCheck check in checks)
		{
			Console.WriteLine($"    {(check.Passed ? "PASS" : "FAIL")}  {check.Step,-46} {check.Detail}");
		}
		Console.WriteLine($"    {checks.Count(c => c.Passed)}/{checks.Count} steps passed");
		return 0;
	}

	private static void WriteDocumentInfo(FileDbPageInfo info)
	{
		Console.WriteLine($"    filedb         version {info.Version}  {info.DocumentBytes:N0} B  {info.TopLevelTags:N0} top-level tag(s)  {info.TagNames:N0} tag name(s)  {info.AttributeNames:N0} attribute name(s)");
	}

	private static void WriteBuffers(MeshBuffers buffers)
	{
		Console.WriteLine($"    buffers        {buffers.Chunks,6:N0} chunk(s)  vertices {buffers.VertexBytes,10:N0} B / {buffers.VertexCount,9:N0} value(s)  indices {buffers.IndexBytes,10:N0} B / {buffers.IndexCount,9:N0} value(s)");
	}

	private static void Report(RdaFileSystem index, string label, string path)
	{
		if (!index.TryFind(path, out RdaFileSystemEntry entry))
		{
			Console.WriteLine($"    {label,-16} NOT FOUND  {path}");
			return;
		}
		Console.WriteLine($"    {label,-16} archive {entry.Archive,2}  offset {entry.Entry.Offset,12:N0}  stored {entry.Entry.StoredSize,12:N0}  size {entry.Entry.Size,12:N0}  flags {entry.Entry.Flags}");
	}

	private static byte[]? TryRead(RdaFileSystem index, RdaFileSystemReader reader, string path)
	{
		if (!index.TryFind(path, out RdaFileSystemEntry entry))
		{
			return null;
		}
		return reader.Read(entry);
	}
}
