using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Sequence;

namespace IslandEditor.Tests;

/// <summary>
/// The shipped model-water effect of Anno 117 — <c>data/shaders/fx/model_water.fx</c>, the effect the
/// waterfall assets' <c>&lt;ShaderID&gt;7</c> / <c>Common [ModelWater]</c> material selects. This pins
/// the entry points, the material block and the flip-book include that a shipped-DXBC binding of item 5
/// must use, and that the material constants the viewer reads from the cfg
/// (<c>cAbsorption</c>, <c>cScattering</c>, <c>cWaterDepthFade</c>, <c>cWaterDistortion</c>,
/// <c>cWaterTexScale</c>, <c>cFlowNormalIntensity</c> …) are exactly the shader's
/// <c>MATERIAL_CONSTANT(ModelWater, …)</c> names.
/// </summary>
public sealed class ModelWaterEffectTests
{
	[Fact]
	public void ShippedModelWaterEffectDeclaresTheWaterfallMaterialInterface()
	{
		string? folder = GameInstallLocator.Find(GameProfiles.Anno117);
		Assert.False(string.IsNullOrEmpty(folder), "no 117 install");
		using GameFileDatabase database = GameFileDatabase.Open(Path.Combine(folder!, "maindata"));
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		ArchiveGameDataSource source = new(index, reader);
		string path = source.Paths.First(candidate =>
			candidate.EndsWith("data/shaders/fx/model_water.fx", StringComparison.OrdinalIgnoreCase));
		string text = System.Text.Encoding.UTF8.GetString(source.Read(path));

		// Both stage entry points the effect compiles.
		Assert.Contains("void vsModelWater(", text, StringComparison.Ordinal);
		Assert.Contains("void psModelWater(", text, StringComparison.Ordinal);
		// The material block the cfg's Common [ModelWater] group fills.
		Assert.Contains("MaterialRef ModelWater;", text, StringComparison.Ordinal);
		// The flip-book animation is an include, not a constant of this file.
		Assert.Contains("#include \"../include/functions_flipbook.fxh\"", text, StringComparison.Ordinal);
		Assert.Contains("#include \"../include/constants_water.fxh\"", text, StringComparison.Ordinal);

		// Every constant the viewer reads from the cfg must be one the shader actually samples.
		foreach (string constant in new[]
		{
			"cAbsorption", "cScattering", "cWaterDepthFade", "cWaterDistortion", "cWaterTexScale",
			"cFlowNormalIntensity", "cFlowSpeed", "cWaterFoam", "cAlphaBlendsOpaque",
			"cOpaqueAlpha", "cSmallWaveTexScale",
		})
		{
			Assert.Contains($"MATERIAL_CONSTANT(ModelWater, {constant})", text, StringComparison.Ordinal);
		}
		// The flow map is a material texture, not a scalar constant.
		Assert.Contains("MATERIAL_TEX_INDEX(ModelWater, cWaterFlowTex)", text, StringComparison.Ordinal);

		// The techniques the engine selects between; the captured waterfall draw is the transparent pass.
		foreach (string technique in new[] { "DepthPrepass", "Deferred", "Forward", "Transparent", "Reflection", "ScreenSpaceReflect" })
		{
			Assert.Contains($"technique {technique}", text, StringComparison.Ordinal);
		}
	}
}
