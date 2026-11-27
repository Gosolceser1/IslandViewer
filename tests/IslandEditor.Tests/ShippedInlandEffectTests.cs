using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;

namespace IslandEditor.Tests;

/// <summary>
/// The shipped inland effect of Anno 117 (<c>data/shaders/cache/windx12/…_&lt;effect hash&gt;_*.fxo</c>)
/// carries the exact entry points item 3 names — vsInlandWaterClearDepth/psInlandWaterClearDepth,
/// vsLake/psLake, vsRiver/psRiver — and this pins that a technique's pass resolves to its DXBC blob.
/// That linkage is what a future shipped-DXBC binding uses; the viewer still compiles its own ports.
/// <para>
/// The effect hash is build-specific and a game patch replaces it: the 2026-11-15 record used
/// <c>9c92f829d6117667</c>, and the installed build now carries <c>80af7762aacae708</c> (trunk
/// <c>docs/anno117/WATER.md</c> §"water_inland_water.fx" lists it as the current one). The candidate
/// list accepts either and still requires the technique set, so the test checks the effect and not a
/// hash.
/// </para>
/// </summary>
public sealed class ShippedInlandEffectTests
{
	private static readonly string[] EffectHashes = ["80af7762aacae708", "9c92f829d6117667"];

	[Fact]
	public void InlandTechniquesResolveToTheirShippedBytecode()
	{
		string? folder = GameInstallLocator.Find(GameProfiles.Anno117);
		Assert.False(string.IsNullOrEmpty(folder), "no 117 install");
		using GameFileDatabase database = GameFileDatabase.Open(Path.Combine(folder!, "maindata"));
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		ArchiveGameDataSource source = new(index, reader);
		GameProfile profile = GameProfiles.Anno117;

		FxoDocument? inland = null;
		string? effectPath = null;
		foreach (string candidate in source.Paths.Where(path =>
			EffectHashes.Any(hash => path.Contains(hash, StringComparison.OrdinalIgnoreCase))
			&& path.EndsWith(".fxo", StringComparison.OrdinalIgnoreCase)))
		{
			FxoDocument document = FxoDocument.Read(source.Read(candidate), profile.FileDb, candidate);
			if (document.Techniques.Any(technique => technique.Name == "RiverDefault"))
			{
				inland = document;
				effectPath = candidate;
				break;
			}
		}
		Assert.NotNull(inland);
		Assert.Contains(EffectHashes, hash => effectPath!.Contains(hash, StringComparison.OrdinalIgnoreCase));
		Assert.Contains(inland!.Techniques, technique => technique.Name == "LakeDefault");
		Assert.Contains(inland.Techniques, technique => technique.Name == "RiverCutout");

		FxoTechnique river = inland.Techniques.First(technique => technique.Name == "RiverDefault");
		Assert.True(river.Passes.Count >= 2, $"RiverDefault has {river.Passes.Count} pass(es)");
		// Both passes draw the river geometry with vsRiver; one writes colour with psRiver, the other is
		// the depth-only variant the engine runs as its depth preparation pass.
		Assert.All(river.Passes, pass => Assert.Equal("vsRiver", pass.VertexShader));
		Assert.Contains(river.Passes, pass => pass.PixelShader == "psRiver");
		Assert.Contains(river.Passes, pass => pass.PixelShader == "psRiverDepthOnly");
		FxoPass surface = river.Passes.First(pass => pass.PixelShader == "psRiver");
		byte[] vertex = inland.ByteCode(surface, "VertexShader")!;
		byte[] pixel = inland.ByteCode(surface, "PixelShader")!;
		Assert.NotNull(vertex);
		Assert.NotNull(pixel);
		Assert.Equal("DXBC"u8.ToArray(), vertex[..4]);
		Assert.Equal("DXBC"u8.ToArray(), pixel[..4]);
		Assert.True(pixel.Length > vertex.Length, $"psRiver {pixel.Length} B should exceed vsRiver {vertex.Length} B");

		FxoTechnique lake = inland.Techniques.First(technique => technique.Name == "LakeDefault");
		Assert.Equal("vsLake", lake.Passes[0].VertexShader);
		Assert.Equal("psLake", lake.Passes[0].PixelShader);

		FxoTechnique cutout = inland.Techniques.First(technique => technique.Name == "RiverCutout");
		Assert.Equal("vsInlandWaterClearDepth", cutout.Passes[0].VertexShader);
		Assert.Equal("psInlandWaterClearDepth", cutout.Passes[0].PixelShader);

		// The interface a shipped-psRiver binding must satisfy, from the effect's own pass record.
		string[] constantBuffers = [.. surface.Bindings.Where(binding => binding.Group == "ConstantBuffers").Select(binding => binding.Name)];
		Assert.Contains("cbInlandWater", constantBuffers);
		Assert.Contains("cbInlandWaterGlobal", constantBuffers);
		Assert.Contains("cbWater", constantBuffers);
		string[] srvs = [.. surface.Bindings.Where(binding => binding.Group == "ConstantsSRV").Select(binding => binding.Name)];
		foreach (string expected in new[]
		{
			"cDepthBufferCopy", "cColorBufferCopy", "cWaterInfoMapBA", "cPhysicalWavesMap0",
			"cRiverGradientsRO", "cWaterFoamMap", "cInlandWaterClusterFlowTex", "cChurnNoise", "cOceanFoamMap",
		})
		{
			Assert.Contains(expected, srvs);
		}
		string[] globals = [.. surface.Bindings.Where(binding => binding.Group == "GlobalsSRV").Select(binding => binding.Name)];
		foreach (string expected in new[] { "cShadowMap", "cTransmittanceMap", "cTerrainHeightTex", "cBlueNoiseTex", "cUndiscoveredMask" })
		{
			Assert.Contains(expected, globals);
		}
	}
}
