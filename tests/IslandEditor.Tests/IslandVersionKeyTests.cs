using System.Text;
using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>
/// Anno 1800 island versions grouped by the engine's base name (rdgs::CMapGenerator, sub_141179780): IslandBaseName
/// when the RandomIsland asset states it, else the asset Name cut before the "_river" text the exe loads at 0x1411798c2.
/// </summary>
public class IslandVersionKeyTests
{
	private static IslandEditor.Core.Games.GameExecutable? Exe()
	{
		for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
		{
			string path = Path.Combine(dir.FullName, "tools", "Anno1800.exe");
			if (File.Exists(path))
			{
				return IslandEditor.Core.Games.GameExecutable.Open(path);
			}
		}
		return null;
	}

	private static string Asset(string guid, string name, string file, string? baseName) =>
		$"<Asset><Template>RandomIsland</Template><Values><Standard><GUID>{guid}</GUID><Name>{name}</Name></Standard>"
		+ $"<RandomIsland><FilePath>{file}</FilePath><IslandRegion>Moderate</IslandRegion>"
		+ (baseName != null ? $"<IslandBaseName>{baseName}</IslandBaseName>" : "")
		+ "</RandomIsland></Values></Asset>";

	[Fact]
	public void VersionsShareTheEngineBaseName()
	{
		if (Exe() is not { } exe)
		{
			return;
		}
		IslandEditor.Core.Games.GameExecutable.Anno1800 = exe;
		string xml = "<AssetList><Groups><Group><Assets>"
			+ Asset("1", "moderate_l_01", "data/a/moderate_l_01/moderate_l_01.a7m", null)
			+ Asset("2", "moderate_l_01_river_01", "data/a/moderate_l_01/moderate_l_01_river_01.a7m", "moderate_l_01")
			// No IslandBaseName: the engine derives it from the name, cut before "_river".
			+ Asset("3", "test_s_02_river_03", "data/a/test_s_02/test_s_02_river_03.a7m", null)
			+ Asset("4", "test_s_02", "data/a/test_s_02/test_s_02.a7m", null)
			// "_river" at position 0 is kept whole (the engine keeps the cut only when the position is > 0).
			+ Asset("5", "_river_only", "data/a/x/_river_only.a7m", null)
			+ "</Assets></Group></Groups></AssetList>";
		SessionDayTime dayTime = SessionDayTime.Read(new MemoryStream(Encoding.UTF8.GetBytes(xml)), Stream.Null);

		IReadOnlyList<SessionDayTime.IslandVersion> l01 = dayTime.VersionsOf("data/a/moderate_l_01/moderate_l_01.a7m");
		Assert.Equal(2, l01.Count);
		Assert.Contains(l01, version => version.Path.EndsWith("moderate_l_01_river_01.a7m", StringComparison.Ordinal));

		IReadOnlyList<SessionDayTime.IslandVersion> s02 = dayTime.VersionsOf("data/a/test_s_02/test_s_02_river_03");
		Assert.Equal(2, s02.Count);

		Assert.Empty(dayTime.VersionsOf("data/a/x/_river_only.a7m"));
	}

	/// <summary>
	/// sub_1411713e0: the first MapGenerator/IslandSizes entry (document order, first three) whose MaxWidth/MaxHeight hold
	/// the ActiveMapRect width and height; class 2 when none holds it. Pool islands group by region · class · type.
	/// </summary>
	[Fact]
	public void EngineGroupUsesTheMapGeneratorSizeClass()
	{
		string xml = "<AssetList><Groups><Group><Assets>"
			+ "<Asset><Template>MapGenerator</Template><Values><Standard><GUID>2002538</GUID><Name>MapGenerator</Name></Standard>"
			+ "<MapGenerator><IslandSizes><Small><MaxWidth>192</MaxWidth><MaxHeight>192</MaxHeight></Small>"
			+ "<Medium><MaxWidth>272</MaxWidth><MaxHeight>272</MaxHeight></Medium>"
			+ "<Large><MaxWidth>384</MaxWidth><MaxHeight>384</MaxHeight></Large></IslandSizes></MapGenerator></Values></Asset>"
			+ "<Asset><Template>RandomIsland</Template><Values><Standard><GUID>9</GUID><Name>m</Name></Standard><RandomIsland>"
			+ "<FilePath>data/a/m/m.a7m</FilePath><IslandRegion>Moderate</IslandRegion><IslandType>Normal;Starter</IslandType>"
			+ "</RandomIsland></Values></Asset>"
			+ "</Assets></Group></Groups></AssetList>";
		SessionDayTime dayTime = SessionDayTime.Read(new MemoryStream(Encoding.UTF8.GetBytes(xml)), Stream.Null);

		Assert.Equal("Small", dayTime.SizeClass(new IslandEditor.Core.Common.RectI(10, 10, 202, 202)));
		Assert.Equal("Medium", dayTime.SizeClass(new IslandEditor.Core.Common.RectI(0, 0, 193, 100)));
		Assert.Equal("Large", dayTime.SizeClass(new IslandEditor.Core.Common.RectI(0, 0, 384, 384)));
		Assert.Equal("Large", dayTime.SizeClass(new IslandEditor.Core.Common.RectI(0, 0, 500, 500)));
		Assert.Equal("Moderate · Medium · Normal;Starter", dayTime.EngineGroup("data/a/m/m.a7m", new IslandEditor.Core.Common.RectI(0, 0, 250, 250)));
		Assert.Equal("no RandomIsland asset and no session template", dayTime.EngineGroup("data/a/x/x.a7m", default));
	}
}
