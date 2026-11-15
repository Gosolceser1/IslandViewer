using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>Terrain Quality's exe table and the Anti-Aliasing menu strings.</summary>
public class RenderQualityOptionsTests
{
	[Fact]
	public void TerrainHighMatchesTheValuesReadLive()
	{
		TerrainQuality.Row high = TerrainQuality.Rows[2];
		Assert.Equal(209_715_200, high.BakeBudgetBytes);
		Assert.Equal(-0.3f, high.LodBias);
		Assert.Equal(5, high.BakesPerFrame);
	}

	[Fact]
	public void EachTerrainTierHasARowForTheMenu()
	{
		Assert.Equal(TextureQuality.Tiers.Length, TerrainQuality.Rows.Length);
	}

	[Theory]
	[InlineData("Off", 1)]
	[InlineData("2x", 2)]
	[InlineData("4X", 4)]
	[InlineData("8", 8)]
	[InlineData("3x", -1)]
	[InlineData("16x", -1)]
	[InlineData("max", -1)]
	[InlineData(null, -1)]
	public void AntiAliasingParsesTheShippedChoices(string? value, int samples)
	{
		Assert.Equal(samples, AntiAliasing.ParseSamples(value));
	}

	[Fact]
	public void OptionsParseTheNewFlags()
	{
		Options options = Options.Parse(["--terrain", "Medium", "--msaa", "4x"]);
		Assert.Equal(1, options.TerrainTier);
		Assert.Equal(4, options.MsaaSamples);
		Assert.Null(Options.Parse([]).TerrainTier);
		Assert.Null(Options.Parse([]).MsaaSamples);
		Assert.Throws<InvalidDataException>(() => Options.Parse(["--terrain", "Ultra"]));
		Assert.Throws<InvalidDataException>(() => Options.Parse(["--msaa", "3x"]));
	}
}
