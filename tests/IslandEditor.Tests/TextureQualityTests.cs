using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>The exe's Texture Quality rule: tier to start level, and stepping finer when a level is absent.</summary>
public class TextureQualityTests
{
	[Theory]
	[InlineData(0, 2)]
	[InlineData(1, 1)]
	[InlineData(2, 0)]
	public void StartLevelIsTwoMinusTier(int tier, int level)
	{
		Assert.Equal(level, TextureQuality.StartLevelOf(tier));
	}

	[Theory]
	[InlineData(2, "a_2.dds")]
	[InlineData(1, "a_1.dds")]
	[InlineData(0, "a_0.dds")]
	public void OpensTheStartLevelWhenItShips(int start, string expected)
	{
		Assert.Equal(expected, TextureQuality.Resolve("a", start, _ => true));
	}

	[Fact]
	public void StepsFinerNeverCoarserWhenALevelIsMissing()
	{
		HashSet<string> shipped = ["a_0.dds", "a_3.dds"];
		Assert.Equal("a_0.dds", TextureQuality.Resolve("a", 2, shipped.Contains));
	}

	[Fact]
	public void NothingShippedIsNull()
	{
		Assert.Null(TextureQuality.Resolve("a", 2, _ => false));
	}

	[Theory]
	[InlineData("0", 0)]
	[InlineData("2", 2)]
	[InlineData("3", -1)]
	[InlineData("-1", -1)]
	[InlineData("low", 0)]
	[InlineData("High", 2)]
	[InlineData("Ultra", -1)]
	[InlineData(null, -1)]
	public void ParsesTierNumbersAndShippedNames(string? value, int expected)
	{
		Assert.Equal(expected, TextureQuality.ParseTier(value));
	}

	[Fact]
	public void OptionIsReplacedOrAppended()
	{
		Assert.Equal(["g", "--texture", "0", "--wpf"], TextureQuality.WithOption(["g", "--texture", "2", "--wpf"], "--texture", "0"));
		Assert.Equal(["g", "--texture", "1"], TextureQuality.WithOption(["g"], "--texture", "1"));
	}

	[Fact]
	public void TextureOptionParses()
	{
		Assert.Equal(1, Options.Parse(["--texture", "Medium"]).TextureTier);
		Assert.Null(Options.Parse([]).TextureTier);
		Assert.Throws<InvalidDataException>(() => Options.Parse(["--texture", "Ultra"]));
	}
}
