using System.Text;
using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>
/// The tint decode's final factor is `GammaToLinear(result * 2)` in functions_terrain.fxh:95-126
/// (UncompressTintColor), while the YCC matrix and the gamma live in functions.fxh. Reading only
/// functions.fxh left the scale at 1, so every island's tint ran at (1/2)^2.2 of its strength and the
/// ground came out dark olive instead of the game's green.
/// </summary>
public class TintColorSettingsTests
{
	// Excerpts in the shipped shapes the loader parses (functions.fxh YCCtoRGB + GammaToLinear;
	// functions_terrain.fxh UncompressTintColor).
	private const string FunctionsFxh = """
		float3 YCCtoRGB(float3 ycc)
		{
			float y = ycc.x;
			float cb = ycc.y - 0.5;
			float cr = ycc.z - 0.5;
			float3 rgb;
			rgb.x = y + 1.402 * cr;
			rgb.y = y - 0.344 * cb - 0.714 * cr;
			rgb.z = y + 1.772 * cb;
			return rgb;
		}
		float GammaToLinear(float x) { return AbsPow(x, 2.2); }
		""";

	private const string FunctionsTerrainFxh = """
		float3 UncompressTintColor(float3 tintSample)
		{
			float3 result = tintSample;
			float3 tintRGB = YCCtoRGB(tintYCC.yxz);
			result = tintRGB;
			return GammaToLinear(result * 2);
		}
		""";

	private static Func<string, byte[]?> Reader(Dictionary<string, string> files) =>
		path => files.TryGetValue(path, out string? text) ? Encoding.UTF8.GetBytes(text) : null;

	[Fact]
	public void Scale_comes_from_functions_terrain_fxh()
	{
		TintColorSettings settings = TintColorSettings.Load(Reader(new()
		{
			["data/shaders/include/functions.fxh"] = FunctionsFxh,
			["data/shaders/include/functions_terrain.fxh"] = FunctionsTerrainFxh,
		}), out _);

		Assert.Equal(2f, settings.Scale);
		Assert.Equal(2.2f, settings.Gamma, 3);
		Assert.Equal(1.402f, settings.CrFromCr, 3);
	}

	[Fact]
	public void Missing_terrain_source_keeps_the_neutral_scale()
	{
		TintColorSettings settings = TintColorSettings.Load(Reader(new()
		{
			["data/shaders/include/functions.fxh"] = FunctionsFxh,
		}), out _);

		Assert.Equal(1f, settings.Scale);
	}
}
