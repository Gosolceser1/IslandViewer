using IslandEditor.Core.Games;
using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>Reading the player's active preset out of a real-shaped engine.ini.</summary>
public class GameQualityPresetTests
{
	private static GameQualityPreset? Parse(string json)
	{
		string path = Path.GetTempFileName();
		try
		{
			File.WriteAllText(path, json);
			return GameQualityPreset.From(EngineIni.Load(path));
		}
		finally
		{
			File.Delete(path);
		}
	}

	[Fact]
	public void ActivePresetSuppliesEveryOption()
	{
		GameQualityPreset? preset = Parse("""{"RenderEngine":{"QualitySetting":"UltraHigh","UltraHigh":{"ViewDistance":4,"Texture":2,"Terrain":2,"Anti-Aliasing":1}}}""");
		Assert.NotNull(preset);
		Assert.Equal("UltraHigh", preset!.Tier);
		Assert.Equal(2, preset.Texture);
		Assert.Equal(2, preset.Terrain);
		Assert.Equal(1, preset.AntiAliasingIndex);
	}

	[Fact]
	public void CustomPresetTakesItsTierFromViewDistance()
	{
		Assert.Equal("High", Parse("""{"RenderEngine":{"QualitySetting":"Custom","Custom":{"ViewDistance":2}}}""")!.Tier);
	}

	[Fact]
	public void OutOfRangeValuesAreNotUsed()
	{
		GameQualityPreset? preset = Parse("""{"RenderEngine":{"QualitySetting":"Low","Low":{"ViewDistance":9,"Texture":7,"Terrain":-1}}}""");
		Assert.Null(preset!.Tier);
		Assert.Null(preset.Texture);
		Assert.Null(preset.Terrain);
	}

	[Fact]
	public void NoIniMeansNoPreset()
	{
		Assert.Null(GameQualityPreset.From(null));
	}
}
