using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;
using IslandEditor.Sequence;

namespace IslandEditor.Tests;

/// <summary>
/// The 117 inland colour constants are game data, not an engine default: the island's own
/// <c>River/ColorDeep</c> and <c>River/ColorShallow</c> are the values the frame-12088 capture reads
/// as <c>cbInlandWater.cIWColorDeep</c> / <c>.cIWColorShallow</c>. Earlier rounds probed the ambient
/// <c>&lt;Water&gt;</c> block and the WaterInfos grid and excluded both; the field was simply one
/// level deeper than the <c>ScatterColor</c> the reader already took.
/// </summary>
public sealed class InlandColourSourceTests
{
	// The frame-12088 cbInlandWater values (docs/anno117/tools/CAPTURE-12088-WATER-PASSES-2026-11-15.md).
	private static readonly System.Numerics.Vector3 CapturedDeep = new(0.21568628f, 0.2509804f, 0.2901961f);
	private static readonly System.Numerics.Vector3 CapturedShallow = new(0.25882354f, 0.3019608f, 0.34901962f);

	[Fact]
	public void RiverColoursAreTheCapturedInlandWaterConstants()
	{
		string? folder = GameInstallLocator.Find(GameProfiles.Anno117);
		Assert.False(string.IsNullOrEmpty(folder), "no 117 install");
		using GameFileDatabase database = GameFileDatabase.Open(Path.Combine(folder!, "maindata"));
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		GameInstall install = GameInstall.Detect(folder!);
		ArchiveGameDataSource source = new(index, reader);
		string island = source.Paths.First(path => path.EndsWith(".a7m", StringComparison.OrdinalIgnoreCase)
			&& path.Contains("celtic_island_3rdparty_trader_02", StringComparison.OrdinalIgnoreCase));
		FileDbDocument rd3d = FileDbDocument.Read(source.Read(island + "|rd3d.data"), install.Profile.FileDb, island + "|rd3d.data");
		FileDbDocument gamedata = FileDbDocument.Read(source.Read(island + "|gamedata.data"), install.Profile.FileDb, island + "|gamedata.data");
		GameDataTree tree = GameDataTree.Read(gamedata, install.Profile.FileDb);
		IslandWater water = IslandWater.Read(rd3d, tree);

		WaterSpline river = water.Splines.First(spline => spline.Kind == "River" && spline.ColorDeep != null);
		Assert.Equal(CapturedDeep.X, river.ColorDeep!.Value.X, 6);
		Assert.Equal(CapturedDeep.Y, river.ColorDeep.Value.Y, 6);
		Assert.Equal(CapturedDeep.Z, river.ColorDeep.Value.Z, 6);
		Assert.NotNull(river.ColorShallow);
		Assert.Equal(CapturedShallow.X, river.ColorShallow!.Value.X, 6);
		Assert.Equal(CapturedShallow.Y, river.ColorShallow.Value.Y, 6);
		Assert.Equal(CapturedShallow.Z, river.ColorShallow.Value.Z, 6);
		// The node repeats the same triple on every segment of the river.
		Assert.All(water.Splines.Where(spline => spline.ColorDeep != null),
			spline => Assert.Equal(river.ColorDeep, spline.ColorDeep));

		// The island's lake declares no colour: that must stay null and be reported, not defaulted.
		WaterSpline? lake = water.Splines.FirstOrDefault(spline => spline.Kind == "Lake");
		Assert.NotNull(lake);
		Assert.Null(lake!.ColorDeep);
		Assert.Null(lake.ColorShallow);

		// The scatter colour is its own field (captured cIWScatterColor), read since an earlier round.
		Assert.Contains(water.Splines, spline => spline.ScatterColor != null);
		// And a river's other surface terms come from the same node.
		Assert.Contains(water.Splines, spline => spline.WaveIntensity != null);
		Assert.Contains(water.Splines, spline => spline.ViewDepth != null);
		Assert.Contains(water.Splines, spline => spline.ScatterStrength != null);
	}
}
