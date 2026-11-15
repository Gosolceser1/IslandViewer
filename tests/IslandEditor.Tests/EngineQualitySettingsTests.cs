using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>The pure document parser and tier accessors of <c>EngineQualitySettings</c>, on inline XML.</summary>
public class EngineQualitySettingsTests
{
	private const string TwoTiers = """
		<ViewDistance>
		  <QualityLevel0>
		    <ViewDistance>300</ViewDistance>
		    <ObjectViewDistance>250</ObjectViewDistance>
		    <TerrainCacheSizeFactor>0.5</TerrainCacheSizeFactor>
		    <LODDistances><LOD0>0</LOD0><LOD1>0</LOD1><LOD2>40</LOD2><LOD3>110</LOD3><LOD4>375</LOD4></LODDistances>
		  </QualityLevel0>
		  <QualityLevel1>
		    <ViewDistance>600</ViewDistance>
		    <MinimumObjectSizeInPixels>2</MinimumObjectSizeInPixels>
		    <PropFadeDistanceMultiplier>bad</PropFadeDistanceMultiplier>
		    <LODDistances><LOD0>30</LOD0><LOD2>100</LOD2></LODDistances>
		  </QualityLevel1>
		</ViewDistance>
		""";

	[Theory]
	[InlineData("Low", 0)]
	[InlineData("Very High", 3)]
	[InlineData("VeryHigh", 3)]
	[InlineData("Ultra High", 4)]
	[InlineData("Custom", -1)]
	[InlineData("", -1)]
	[InlineData(null, -1)]
	public void MenuTextMatchesEngineTierIgnoringSpaces(string? choice, int expected)
	{
		Assert.Equal(expected, EngineQualitySettings.TierIndexOfChoice(choice));
	}

	[Fact]
	public void ParsesEveryTierAndScalar()
	{
		EngineQualitySettings s = EngineQualitySettings.Parse(TwoTiers, "doc.xml")!;
		Assert.Equal("doc.xml", s.Source);
		Assert.Equal(["QualityLevel0", "QualityLevel1"], s.TierNames);
		Assert.Equal([0f, 0f, 40f, 110f, 375f], s.LodDistances[0]);
		Assert.Equal(300f, s.ViewDistances[0]);
		Assert.Equal(250f, s.ObjectViewDistances[0]);
		Assert.Null(s.ObjectViewDistances[1]);
		Assert.Null(s.PropFadeDistanceMultipliers[1]);
		Assert.Equal(2f, s.MinimumObjectSizesInPixels[1]);
	}

	[Fact]
	public void MissingLodIndexIsNaNAndNeverSelected()
	{
		EngineQualitySettings s = EngineQualitySettings.Parse(TwoTiers, "doc.xml")!;
		float[] ladder = s.LodDistances[1];
		Assert.Equal(3, ladder.Length);
		Assert.True(float.IsNaN(ladder[1]));
		Assert.Equal(2, s.LevelForDistanceSquared(1, 50f * 50f));
	}

	[Fact]
	public void NoTiersReturnsNull()
	{
		Assert.Null(EngineQualitySettings.Parse("<ViewDistance/>", "doc.xml"));
	}

	[Fact]
	public void LevelRuleAndFinestReachable()
	{
		EngineQualitySettings s = EngineQualitySettings.Parse(TwoTiers, "doc.xml")!;
		Assert.Equal(2, s.LevelForDistanceSquared(0, 0f));
		Assert.Equal(5, s.LevelForDistanceSquared(0, 400f * 400f));
		Assert.Equal(EngineQualitySettings.NotDrawnLevel, s.LevelForDistanceSquared(7, 0f));
		Assert.Equal(2, s.FinestReachableLevel(0));
		Assert.Equal(0, s.FinestReachableLevel(1));
	}

	[Fact]
	public void AccessorsApplyNeutralDefaults()
	{
		EngineQualitySettings s = EngineQualitySettings.Parse(TwoTiers, "doc.xml")!;
		Assert.Equal(0.5f, s.TerrainCacheFactor(0));
		Assert.Equal(1f, s.TerrainCacheFactor(1));
		Assert.Equal(float.PositiveInfinity, s.ObjectViewDistance(1));
		Assert.Equal(float.PositiveInfinity, s.ClusterStartDistance(0));
		Assert.Equal(1f, s.DClusterCacheFactor(0));
		Assert.Equal(0f, s.PropFadeDistanceMultiplier(1));
		Assert.Equal(1, s.IndexOfTier("medium"));
		Assert.Null(s.IndexOfTier("UltraHigh"));
	}

	[Fact]
	public void DescribePrintsDocumentValuesOnly()
	{
		EngineQualitySettings s = EngineQualitySettings.Parse(TwoTiers, "doc.xml")!;
		Assert.Equal("Medium    view 600  obj ?  cluster ?/?  dcluster ?  terrain ?  minpx 2  fade×?  LOD 30/?/100", s.Describe(1));
		Assert.Equal("tier out of range", s.Describe(2));
	}
}
