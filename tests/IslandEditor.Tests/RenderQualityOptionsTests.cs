using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>Terrain Quality's exe table and the Anti-Aliasing menu strings.</summary>
public class RenderQualityOptionsTests
{
	/// <summary>tools/Anno1800.exe beside the repo, or null (the exe-run checks then have nothing to run).</summary>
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

	[Fact]
	public void TerrainHighFromTheExeMatchesTheValuesReadLive()
	{
		if (Exe() is not { } exe)
		{
			return;
		}
		IslandEditor.Core.Games.GameExecutable.Anno1800 = exe;
		byte[]? image = EngineSettingsImage.For(null, 2);
		Assert.NotNull(image);
		// Read live in the running game at Terrain 2 (+0x164 = 209,715,200, +0x16c = -0.3, +0x170 = 5).
		Assert.Equal(209_715_200, EngineSettingsImage.I(image!, 0x164));
		Assert.Equal(-0.3f, EngineSettingsImage.F(image!, 0x16c));
		Assert.Equal(5, EngineSettingsImage.I(image!, 0x170));
	}

	[Fact]
	public void WaterReflectionRowsFromTheExeMatchTheDecodedApplier()
	{
		if (Exe() is not { } exe)
		{
			return;
		}
		IslandEditor.Core.Games.GameExecutable.Anno1800 = exe;
		(int Tier, bool Terrain, bool Objects, float Scale)[] decoded = [(0, false, false, 0.5f), (1, true, false, 0.5f), (2, true, true, 1f)];
		foreach ((int tier, bool terrain, bool objects, float scale) in decoded)
		{
			byte[]? image = EngineSettingsImage.For(tier, null);
			Assert.NotNull(image);
			Assert.Equal(terrain, image![0xec] != 0);
			Assert.Equal(objects, image[0xed] != 0);
			Assert.Equal(scale, EngineSettingsImage.F(image, 0xf0));
		}
	}

	[Fact]
	public void EachTerrainTierHasARowForTheMenu()
	{
		Assert.Equal(TextureQuality.Tiers.Length, TerrainQuality.TierCount);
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
