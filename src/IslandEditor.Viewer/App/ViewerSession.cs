using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Xml.Linq;
using IslandEditor.Core.Common;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>
/// The data source, the resolved island and the profile; the game's own <c>maindata</c> archive only.
/// Opened in two steps so the loading screen can show the shipped painting while the island index and
/// the island's own documents are still being read: <see cref="OpenArchives"/> opens
/// <c>file.db</c> and the archives, <see cref="Resolve"/> reads the island catalog and picks the island.
/// </summary>
internal sealed class ViewerSession : IDisposable
{
	private readonly GameFileDatabase? _database;
	private readonly RdaFileSystemReader? _reader;

	private ViewerSession(GameFileDatabase? database, RdaFileSystemReader? reader, GameProfile profile, IGameDataSource source)
	{
		_database = database;
		_reader = reader;
		Profile = profile;
		Source = source;
	}

	public GameProfile Profile { get; }

	public IGameDataSource Source { get; }

	/// <summary>The island, set by <see cref="Resolve"/>.</summary>
	public GameIsland Island { get; private set; } = null!;

	/// <summary>The <c>.a7minfo</c> entry the island was resolved from.</summary>
	public IslandCatalog.Entry CatalogEntry { get; private set; } = null!;

	/// <summary>Every island of the shipped <c>.a7minfo</c> index, in index order (File &gt; Open Island).</summary>
	public IReadOnlyList<IslandCatalog.Entry> CatalogEntries { get; private set; } = Array.Empty<IslandCatalog.Entry>();

	/// <summary>True when no island was named, so an index entry was chosen instead.</summary>
	public bool IslandDefaulted { get; private set; }

	/// <summary>Chooses the island when none was named; null for a scripted run, which takes the index's first entry.</summary>
	internal static Func<IReadOnlyList<IslandCatalog.Entry>, IslandCatalog.Entry?>? IslandChooser { get; set; }

	/// <summary>
	/// Opens <c>maindata\file.db</c> and the archives it lists. This is the step that must finish before
	/// any shipped file (the loading painting included) can be read.
	/// </summary>
	public static ViewerSession OpenArchives(string gameFolder)
	{
		LoadProgress.Begin("index");
		string maindata = Path.Combine(gameFolder, "maindata");
		if (!Directory.Exists(maindata))
		{
			maindata = gameFolder;
		}
		GameFileDatabase database = GameFileDatabase.Open(maindata);
		LoadProgress.Fraction(0.5);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		RdaFileSystemReader reader = index.OpenReader();
		GameInstall install = GameInstall.Detect(gameFolder);
		IslandEditor.Core.Logging.Log.TraceGame = install.Profile.Id.ToString();
		// The engine's own constants are read from this install's executable at run time (GameExecutable), not typed in.
		if (install.Profile.Id == GameId.Anno1800)
		{
			GameExecutable.Anno1800 = install.Executable != null ? GameExecutable.Open(install.Executable) : null;
			Console.WriteLine(GameExecutable.Anno1800 is { } exe
				? $"engine   constants are read from {exe.Path} (image base 0x{exe.ImageBase:x}) at run time"
				: $"NOT FOUND engine executable: {install.Executable ?? "(none detected)"} - every exe-read engine constant reports NOT FOUND");
		}
		// The shipped prop-shader path (Dx12Viewer.CreateShippedPlants) needs the raw archive source for
		// its path list and .fxo reads. It used to open the whole index again, which cost a second
		// 1.6 s index build; it takes this one instead.
		ArchiveGameDataSource archive = new(index, reader);
		Dx12Viewer.ShippedArchive = archive;
		TracedGameDataSource source = new(archive);
		// Texture-resolver candidates are probes (traced as probe/absent), not requests.
		EngineTextureName.CandidateProbe = path => source.Probe(path, out _);
		try
		{
			UnderwaterConfig underwater = UnderwaterConfig.Read(archive);
			IReadOnlyList<UnderwaterConfig.Asset> assets = underwater.Audit(archive);
			int resolved = assets.Count(asset => asset.Resolved != null);
			Console.WriteLine($"underwater config: {underwater.Objects.Count} object(s), {underwater.SplatHeightmaps.Count} splat heightmap(s), {underwater.GroundTextures.Count} ground texture(s), {resolved}/{assets.Count} referenced asset(s) resolved <- {UnderwaterConfig.Path}");
			foreach (UnderwaterConfig.Asset missing in assets.Where(asset => asset.Resolved == null))
			{
				Console.WriteLine($"underwater config: MISSING {missing.Path}");
			}
		}
		catch (Exception exception) when (exception is IOException or InvalidDataException or KeyNotFoundException or System.Xml.XmlException)
		{
			Console.WriteLine($"underwater config: NOT READ ({exception.GetType().Name}: {exception.Message})");
		}
		LoadProgress.Fraction(1);
		return new ViewerSession(database, reader, install.Profile, source);
	}

	/// <summary>
	/// Resolves the island the way the engine addresses it: the shipped <c>.a7minfo</c> document is the
	/// island record (its <c>MapSize</c>, active grid and editor version are the island's own fields),
	/// and the container is the sibling <c>.a7m</c> of the same stem. <c>MapSource/SourceMap</c> names
	/// the <c>.a7me</c> editor map, not the render container. An empty <paramref name="islandStem"/>
	/// takes the first entry of the shipped island index, or asks <see cref="IslandChooser"/>.
	/// </summary>
	public void Resolve(string islandStem)
	{
		LoadProgress.Begin("catalog");
		IslandCatalog.Catalog catalog = IslandCatalog.Read(Source, Profile);
		CatalogEntries = catalog.Entries;
		// The picker and File > Open Island show the shipped template role labels, so the session
		// templates are parsed before the chooser. A batch mode (--screenshot, --dump-props, --probe)
		// has no chooser and must not pay the parse: its ambient stage reads the same cached instance
		// only when it needs the session clock.
		if (IslandChooser != null)
		{
			IslandRoleIndex.Load(SessionDayTime.For(Source, Profile));
			Console.WriteLine($"island roles: {IslandRoleIndex.Count} island(s) carry a shipped template role label");
			Console.WriteLine($"island versions: {IslandRoleIndex.VersionGroupCount} group(s) of shipped files linked by RandomIsland/IslandBaseName (File > Island versions)");
			var engineGroups = catalog.Entries.GroupBy(IslandRoleIndex.Group).ToArray();
			Console.WriteLine($"island groups: {engineGroups.Length} engine group(s) over {catalog.Entries.Count} island(s) (RandomIsland region · MapGenerator size class · type, or the placing session template); "
				+ $"{engineGroups.Where(g => g.Key.StartsWith("no RandomIsland", StringComparison.Ordinal)).Sum(g => g.Count())} island(s) have neither");
		}
		LoadProgress.Fraction(0.5);
		bool defaulted = islandStem.Length == 0;
		IslandCatalog.Entry? entry = !defaulted ? IslandCatalog.Find(catalog, islandStem)
			: IslandChooser != null ? IslandChooser(catalog.Entries) ?? throw new OperationCanceledException("no island was chosen")
			: catalog.Entries.FirstOrDefault();
		if (entry == null)
		{
			throw new InvalidDataException(
				$"NOT FOUND  island '{islandStem}' in the shipped .a7minfo index ({catalog.Entries.Count:N0} island(s); --list-islands prints them)");
		}
		IslandCatalog.Trace(entry, Source, Profile);
		if (!Source.TryFind(entry.ContainerPath, out _))
		{
			throw new InvalidDataException(
				$"NOT FOUND  {entry.ContainerPath} (the container beside {entry.InfoPath})");
		}
		LoadProgress.Begin("island");
		Island = GameIsland.Open(Source, entry.ContainerPath);
		LoadProgress.Fraction(1);
		CatalogEntry = entry;
		IslandDefaulted = defaulted;
	}

	public void Dispose()
	{
		// The shipped prop path borrows this session's index; drop the reference before the reader goes.
		Dx12Viewer.ShippedArchive = null;
		_reader?.Dispose();
		_database?.Dispose();
	}
}
