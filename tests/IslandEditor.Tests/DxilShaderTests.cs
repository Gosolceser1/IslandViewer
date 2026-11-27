using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;
using IslandEditor.Viewer;
using Vortice.DXGI;

namespace IslandEditor.Tests;

/// <summary>
/// The shipped 117 inland shaders are DXIL (not the DXBC/RDEF form Anno 1800 ships), so their register
/// bindings come from the PSV0 chunk. This pins the tables the shipped-DXBC binding (item 3b) has to
/// satisfy: a root CBV for <c>cbInlandWater</c> at <b>space 1, b0</b> (the shader source calls it
/// <c>shared root_descriptor cbuffer cbInlandWater</c>) and the descriptor-table resources in spaces 0
/// and 1.
/// </summary>
public sealed class DxilShaderTests
{
	[Fact]
	public void TheShippedInlandShadersBindTheirResourcesAtTheExtractedRegisters()
	{
		(FxoDocument effect, FxoTechnique river) = InlandEffect();
		FxoTechnique lake = effect.Techniques.First(technique => technique.Name == "LakeDefault");
		FxoPass surface = river.Passes.First(pass => pass.PixelShader == "psRiver");

		byte[] vsRiver = effect.ByteCode(surface, "VertexShader")!;
		Assert.True(DxilShader.IsDxil(vsRiver), "the 117 vsRiver must be a DXIL shader");
		IReadOnlyList<DxilShader.Binding> vertex = DxilShader.ReadBindings(vsRiver);
		// The vertex shaders read cbInlandWater (root descriptor, space 1 b0) and one structured SRV.
		Assert.Equal(2, vertex.Count);
		Assert.Equal(new DxilShader.Binding(DxilShader.ResourceType.Cbv, 1, 0, 0, 13, 0), vertex[0]);
		Assert.Equal(DxilShader.ResourceType.SrvStructured, vertex[1].Type);
		Assert.Equal(0, vertex[1].Space);
		Assert.Equal(59, vertex[1].LowerBound);
		// The lake vertex shader is the same shape.
		IReadOnlyList<DxilShader.Binding> vsLake = DxilShader.ReadBindings(effect.ByteCode(lake.Passes[0], "VertexShader")!);
		Assert.Equal(vertex[0], vsLake[0]);

		byte[] psRiver = effect.ByteCode(surface, "PixelShader")!;
		List<DxilShader.Binding> pixel = [.. DxilShader.ReadBindings(psRiver)];
		// Six constant buffers: three in space 0 (the engine globals) and three in space 1 (the
		// effect's own cbInlandWater / cbInlandWaterGlobal / cbWater), b0..b2 each.
		Assert.Equal(6, pixel.Count(binding => binding.Type == DxilShader.ResourceType.Cbv));
		Assert.Equal(3, pixel.Count(binding => binding.Type == DxilShader.ResourceType.Cbv && binding.Space == 1));
		Assert.Contains(pixel, b => b.Type == DxilShader.ResourceType.Cbv && b.Space == 1 && b.LowerBound == 0);
		// Samplers, typed SRVs and structured SRVs.
		Assert.Equal(7, pixel.Count(binding => binding.Type == DxilShader.ResourceType.Sampler));
		Assert.True(pixel.Count(binding => binding.Type == DxilShader.ResourceType.SrvTyped) >= 20);
		Assert.Equal(3, pixel.Count(binding => binding.Type == DxilShader.ResourceType.SrvStructured));
		// The depth-only and the cut-out pixel shaders declare no resources at all.
		Assert.Empty(DxilShader.ReadBindings(effect.ByteCode(river.Passes.First(p => p.PixelShader == "psRiverDepthOnly"), "PixelShader")!));
		FxoTechnique cutout = effect.Techniques.First(technique => technique.Name == "RiverCutout");
		Assert.Empty(DxilShader.ReadBindings(effect.ByteCode(cutout.Passes[0], "PixelShader")!));
	}

	[Fact]
	public void OnlyADxilContainerIsTreatedAsDxil()
	{
		Assert.False(DxilShader.IsDxil(ReadOnlySpan<byte>.Empty));
		Assert.False(DxilShader.IsDxil("this is not a shader container"u8));
		// A DXBC header (magic + 28 bytes) with zero chunks: not DXIL, and the reader yields nothing.
		byte[] header = new byte[32];
		"DXBC"u8.CopyTo(header);
		Assert.False(DxilShader.IsDxil(header));
		Assert.Empty(DxilShader.ReadBindings(header));
	}


	[Fact]
	public void TheShippedVertexStageDeclaresTheFortyEightByteInlandVertexLayout()
	{
		(FxoDocument effect, FxoTechnique river) = InlandEffect();
		FxoPass surface = river.Passes.First(pass => pass.PixelShader == "psRiver");
		byte[] vs = effect.ByteCode(surface, "VertexShader")!;
		IReadOnlyList<DxilShader.InputElement> inputs = DxilShader.ReadInputs(vs);
		Assert.Equal(7, inputs.Count);
		// register 0 SV_Position f32x3, registers 1-3 the 4-component packed directions, 4 the uv
		// (2 components), 5 the flow (3) and 6 the flags (uint, 1 component). CompType 3 = Float32,
		// 1 = UInt32.
		DxilShader.InputElement[] expected =
		[
			new("SV_Position", 0, 0, 3, 0, 0x07, 0),
			new("TEXCOORD", 0, 0, 3, 1, 0x0f, 0),
			new("TEXCOORD", 1, 0, 3, 2, 0x0f, 0),
			new("TEXCOORD", 2, 0, 3, 3, 0x0f, 0),
			new("TEXCOORD", 3, 0, 3, 4, 0x03, 0),
			new("TEXCOORD", 4, 0, 3, 5, 0x07, 0),
			new("TEXCOORD", 5, 0, 1, 6, 0x01, 0),
		];
		Assert.Equal(expected, inputs);

		// The declared signature and the vertex builder must be the same layout: same semantics in
		// the same order, offsets contiguous, total 48 bytes.
		int offset = 0;
		for (int i = 0; i < inputs.Count; i++)
		{
			(string semantic, int semanticIndex, Format format, int declaredOffset) = InlandWaterVertex117.InputLayout[i];
			Assert.Equal(inputs[i].Semantic, semantic);
			Assert.Equal(inputs[i].SemanticIndex, semanticIndex);
			Assert.Equal(declaredOffset, offset);
			offset += format switch
			{
				Format.R32G32B32_Float => 12,
				Format.R8G8B8A8_UNorm => 4,
				Format.R32G32_Float => 8,
				Format.R32_UInt => 4,
				_ => 0,
			};
		}
		Assert.Equal(InlandWaterVertex117.Size, offset);

		// The pixel stage interpolates the same 10 values the vertex stage writes.
		Assert.Equal(10, DxilShader.ReadInputs(effect.ByteCode(surface, "PixelShader")!).Count);
	}

	private static (FxoDocument Effect, FxoTechnique River) InlandEffect()
	{
		string? folder = GameInstallLocator.Find(GameProfiles.Anno117);
		Assert.False(string.IsNullOrEmpty(folder), "no 117 install");
		using GameFileDatabase database = GameFileDatabase.Open(Path.Combine(folder!, "maindata"));
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		ArchiveGameDataSource source = new(index, reader);
		// The effect hash is build-specific: the 2026-11-15 record used 9c92f829d6117667, the
		// installed build carries 80af7762aacae708 (trunk docs/anno117/WATER.md). Both are accepted and
		// the technique list still identifies the effect, so a patch that rehashes it does not make the
		// layout claims vanish.
		string[] hashes = ["80af7762aacae708", "9c92f829d6117667"];
		foreach (string candidate in source.Paths.Where(path =>
			hashes.Any(hash => path.Contains(hash, StringComparison.OrdinalIgnoreCase)) && path.EndsWith(".fxo", StringComparison.OrdinalIgnoreCase)))
		{
			FxoDocument document = FxoDocument.Read(source.Read(candidate), GameProfiles.Anno117.FileDb, candidate);
			if (document.Techniques.Any(technique => technique.Name == "RiverDefault"))
			{
				return (document, document.Techniques.First(technique => technique.Name == "RiverDefault"));
			}
		}
		throw new InvalidOperationException("the 117 inland effect (hashes 80af7762aacae708 / 9c92f829d6117667) was not found");
	}
}
