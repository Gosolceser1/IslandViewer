using System.Buffers.Binary;
using System.Security.Cryptography;
using IslandEditor.Core.Data;
using IslandEditor.Core.Games;
using IslandEditor.Core.Terrain;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;
using Vortice.Direct3D12;
using Vortice.DXGI;

using IslandEditor.Core.Logging;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>
/// The game's own terrain bake (Anno 1800 <c>data/shaders/fx/terrain_baking.fx</c>, technique <c>TerrainBakeSplat</c>,
/// <c>vsBaking</c> + <c>psBakeSplat</c> from the shipped <c>.fxo</c>): each node's shipped <c>.tmc</c> chunk is drawn
/// in its own UV space once per material, alpha-blended, into the four <c>RTT_TERRAIN_BAKE</c> targets
/// (albedo, height, gloss, normal; <c>terrain_baking.fx:182-191</c>). Nothing here is a hand-written shader.
///
/// Step 1 of docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md: run as a diagnostic
/// (<c>ISLAND_SHIPPED_DIAG=bake</c>) that bakes a few nodes and writes the four targets as PNG with channel
/// statistics, before the result replaces the slice arrays.
/// </summary>
public sealed partial class Dx12Viewer
{
	/// <summary>The bake effect's root tables, in the order the .fxo declares them (dumped 2026-11-09).</summary>
	private sealed class ShippedBakeVariant
	{
		public required ID3D12RootSignature Root { get; init; }
		public required ID3D12PipelineState Splat { get; init; }
		public required IReadOnlyDictionary<string, DxbcShader.ConstantBuffer> Buffers { get; init; }
		public required uint GlobalTable { get; init; }
		public required int PixelConstants { get; init; }
		public required int PixelTextures { get; init; }
		public required int VertexConstants { get; init; }
		public required IReadOnlyList<string> PixelTextureNames { get; init; }
		public required string Path { get; init; }
	}

	/// <summary>Number of nodes the diagnostic bakes (viewer rule: enough to see several materials, not a game value).</summary>
	private const int ShippedBakeProbeNodes = 4;

	/// <summary>Bytes of one cbTerrainBaking view: the reflected 256-byte block (RDEF of vsBaking/psBakeSplat).</summary>
	private const int ShippedBakeConstantBytes = 256;

	/// <summary>
	/// <c>InitTerrainBakingPass</c> <c>0x141de8900</c>: <c>BAKE_HEIGHT_MAP</c> when settings <c>+0x174 || +0x176 || +0x177</c>,
	/// <c>BAKE_NORMAL_MAP</c> when <c>+0x175</c> (docs/anno1800/ANNO1800-06-SHADERS-FXO.md). The viewer has no
	/// terrain-quality writer for those bytes yet, so it uses the constructor's <c>0x141c34f42 MOV [RDI+0x174],0x01010101</c>
	/// (all four set), which is also what the live game's terrain variant showed on 2026-11-09.
	/// </summary>
	private static readonly string[] ShippedBakeLocals = ["BAKE_HEIGHT_MAP", "BAKE_NORMAL_MAP"];

	/// <summary>
	/// The default map per slot when a material names none (<c>PTR_DAT_145f04e58</c>, docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md §7.3):
	/// diffuse <c>0x1451f5b20</c>, height <c>0x1451f5c00</c>, spec <c>0x1451f5c60</c>, normal <c>0x1451f5ba0</c>.
	/// </summary>
	private static readonly string[] ShippedBakeDefaultMaps =
	[
		"data/graphics/effects/default_diffuse.png",
		"data/graphics/effects/default_height.png",
		"data/graphics/effects/default_terrain_spec.png",
		"data/graphics/effects/default_normal.png",
	];

	/// <summary>The engine's material textures carry 4 mips: <c>desc+0x18 = (old &amp; 0xFFFFFC04) | 4</c> (RD3D-TERRAIN-BAKE.md §7.3).</summary>
	private const int ShippedMaterialMips = 4;

	private ArchiveGameDataSource EnsureShippedSource(string folder)
	{
		if (_shippedSource != null)
		{
			return _shippedSource;
		}
		string maindata = Path.Combine(folder, "maindata");
		_shippedDatabase = GameFileDatabase.Open(Directory.Exists(maindata) ? maindata : folder);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(_shippedDatabase);
		_shippedReader = index.OpenReader();
		_shippedSource = new ArchiveGameDataSource(index, _shippedReader);
		return _shippedSource;
	}

	/// <summary>Runs the diagnostic bake when <c>ISLAND_SHIPPED_DIAG</c> contains <c>bake</c>.</summary>
	private void ProbeShippedTerrainBake(TerrainMesh terrain)
	{
		if (!ShippedDiag("bake") || ShippedGameFolder is not { } folder)
		{
			return;
		}
		try
		{
			using (Log.Time("shipped.bake.probe"))
			{
				RunShippedTerrainBake(terrain, EnsureShippedSource(folder));
			}
		}
		catch (Exception exception) when (exception is SharpGen.Runtime.SharpGenException or InvalidDataException or InvalidOperationException or KeyNotFoundException)
		{
			Console.WriteLine($"NOT FOUND  shipped bake: {exception.GetType().Name}: {exception.Message}");
			DrainValidation();
		}
	}

	private ShippedBakeVariant? CreateShippedBakeVariant(ArchiveGameDataSource source, Format[] targets)
	{
		// Keyed by the MD5 of the 1800 .fx SOURCE, which Anno 117 does not ship (compiled .fxo only).
		// A missing source must not abort device init: it means "this game has no shipped bake to use".
		if (!source.TryFind(Dx12Viewer.EngineShaderPath(0x145201f40, "TerrainBakingEffectPath"), out _))
		{
			Console.WriteLine($"NOT FOUND  shipped terrain bake: this data source ships no data/shaders/fx/terrain_baking.fx, so the engine's own TerrainBakeSplat variant cannot be identified; the viewer's own bake runs instead");
			return null;
		}
		string hash2 = Convert.ToHexString(MD5.HashData(source.Read(Dx12Viewer.EngineShaderPath(0x145201f40, "TerrainBakingEffectPath"))));
		string indexPath = Path.Combine(Path.GetTempPath(), "IslandEditor", $"fxo-index-{hash2}.tsv");
		FxoFamily family = FxoFamily.Load(hash2, source.Paths, source.Read, path => FxoDocument.Read(source.Read(path), GameProfiles.Anno1800.FileDb, path), indexPath, globals => ShippedGlobalsMatch(globals, _msaaSamples));
		string? path = family.Find(ShippedBakeLocals);
		if (path == null)
		{
			Console.WriteLine($"NOT FOUND  shipped bake: terrain_baking has no variant for these globals with [{string.Join(' ', ShippedBakeLocals)}] ({family.Variants} variant(s), index {indexPath})");
			return null;
		}
		byte[] bytes = source.Read(path);
		FxoDocument document = FxoDocument.Read(bytes, GameProfiles.Anno1800.FileDb, path);
		FxoEffectFile effect = FxoEffect.Read(bytes);
		FxoTechnique technique = document.Techniques.First(item => item.Name == "TerrainBakeSplat");
		FxoPass pass = technique.Passes[0];
		ID3D12RootSignature root = _device.CreateRootSignature(ShippedPipelines.RootSignature(document, technique));
		// The bake renders into single-sample 512^2 targets with no depth buffer (sbTerrainSplatBaking: ZEnable FALSE).
		ID3D12PipelineState splat = _device.CreateGraphicsPipelineState(ShippedPipelines.Pipeline(document, effect, pass, 0, root, ShippedPipelines.InputLayout("C4u_C4c_C4c"), targets, Format.Unknown, 1));
		Dictionary<string, DxbcShader.ConstantBuffer> buffers = new(StringComparer.Ordinal);
		List<DxbcShader.Binding> pixelBindings = [];
		foreach (string stage in new[] { pass.VertexShader, pass.PixelShader })
		{
			(IReadOnlyList<DxbcShader.ConstantBuffer> stageBuffers, IReadOnlyList<DxbcShader.Binding> bindings) = DxbcShader.ReadBindings(effect.Find(stage)!.Dxbc);
			foreach (DxbcShader.ConstantBuffer buffer in stageBuffers)
			{
				buffers.TryAdd(buffer.Name, buffer);
			}
			if (stage == pass.PixelShader)
			{
				pixelBindings.AddRange(bindings);
			}
		}
		// Root parameters: a table with TableType is the shared global table; the others are matched by the register
		// space-0 range kind and visibility (1 vertex, 5 pixel) the .fxo declares.
		uint global = 0;
		int pixelConstants = -1, pixelTextures = -1, vertexConstants = -1;
		for (int i = 0; i < technique.Parameters.Count; i++)
		{
			FxoRootParameter parameter = technique.Parameters[i];
			if (parameter.Type != 0 || parameter.Ranges.Count == 0)
			{
				continue;
			}
			if (parameter.Ranges.Any(range => range.Space == 1))
			{
				global = (uint)i;
			}
			else if (parameter.Ranges[0].Type == 2 && parameter.Visibility == 5)
			{
				pixelConstants = i;
			}
			else if (parameter.Ranges[0].Type == 0 && parameter.Visibility == 5)
			{
				pixelTextures = i;
			}
			else if (parameter.Ranges[0].Type == 2 && parameter.Visibility == 1)
			{
				vertexConstants = i;
			}
		}
		if (pixelConstants < 0 || pixelTextures < 0 || vertexConstants < 0)
		{
			Console.WriteLine($"NOT FOUND  shipped bake: {Path.GetFileName(path)} root tables are not the dumped layout (pixel CBV {pixelConstants}, pixel SRV {pixelTextures}, vertex CBV {vertexConstants})");
			return null;
		}
		string[] textureNames = pixelBindings.Where(binding => binding.Kind == "texture" && binding.Space == 0).OrderBy(binding => binding.BindPoint).Select(binding => binding.Name).ToArray();
		Console.WriteLine($"shipped  terrain_baking/TerrainBakeSplat: {Path.GetFileName(path)} [{string.Join(' ', document.LocalDefines)}], pixel t0..t{textureNames.Length - 1} = {string.Join(' ', textureNames)}");
		return new ShippedBakeVariant
		{
			Root = root, Splat = splat, Buffers = buffers, GlobalTable = global,
			PixelConstants = pixelConstants, PixelTextures = pixelTextures, VertexConstants = vertexConstants,
			PixelTextureNames = textureNames, Path = path,
		};
	}

	/// <summary>RTT_TERRAIN_BAKE target names (CreateTerrainBakingTargetGroups 0x141de8af0: Diff0 / Height0 / Gloss0 / Normal0).</summary>
	private static readonly string[] ShippedBakeTargetNames = ["albedo", "height", "gloss", "normal"];

	/// <summary>
	/// Engine format ids 6 / 0xb / 0xc / 6 = <c>RF_R8G8B8A8</c> / <c>RF_R8</c> / <c>RF_R8G8</c> / <c>RF_R8G8B8A8</c>: the name -> id map is
	/// built by <c>0x141eeb3a0</c> (<c>map[string("RF_R8G8B8A8")] = 6</c>, <c>0x141eeb4bc LEA</c> / <c>0x141eeb4d6 MOV [RAX],6</c>;
	/// <c>RF_R8</c> 0xb at <c>0x141eeb5a3</c>, <c>RF_R8G8</c> 0xc at <c>0x141eeb5cc</c>). The _SRGB/_SNORM/_UINT variants are separate ids,
	/// so these are the UNORM formats.
	/// </summary>
	private static readonly Format[] ShippedBakeFormats = [Format.R8G8B8A8_UNorm, Format.R8_UNorm, Format.R8G8_UNorm, Format.R8G8B8A8_UNorm];

	/// <summary>Everything one bake draw needs that does not depend on the node: per-material constants and textures.</summary>
	private sealed class ShippedBakeSetup : IDisposable
	{
		public required ShippedBakeVariant Variant { get; init; }
		public required ID3D12DescriptorHeap Heap { get; init; }
		public required int[] MaterialIds { get; init; }
		public required int PerMaterial { get; init; }
		public required int Edge { get; init; }
		public required List<ID3D12Resource> Owned { get; init; }

		public void Dispose()
		{
			foreach (ID3D12Resource resource in Owned.Distinct())
			{
				resource.Dispose();
			}
			Heap.Dispose();
			Variant.Splat.Dispose();
			Variant.Root.Dispose();
		}
	}

	private ShippedBakeSetup? CreateShippedBakeSetup(TerrainMesh terrain, ArchiveGameDataSource source)
	{
		if (terrain.Materials is not { HasData: true } materials || _materialIdTexture == null || _materialAlphaTexture == null)
		{
			Console.WriteLine("NOT FOUND  shipped bake: the island's material map did not resolve, so there is nothing to bake");
			return null;
		}
		int edge = terrain.BakedTexSize;
		if (edge <= 0)
		{
			Console.WriteLine("NOT FOUND  shipped bake: TERRAIN_BAKED_TEX_SIZE is not in the profile");
			return null;
		}
		ShippedBakeVariant? variant = CreateShippedBakeVariant(source, ShippedBakeFormats);
		if (variant == null)
		{
			return null;
		}
		// The engine's splat order: its material-record vector ([terrain+0x2d8 .. +0x2e0], 0x120-byte records, id at +0x80)
		// walked twice - GritEnabled == 0 first (0x141de6f50, test [rec+0xf0] at 0x141de6f59), then GritEnabled == 1
		// (0x141de70be) - each record drawn only when the chunk's mask has its id bit (bt [mask+0x40], id at 0x141de6f76).
		// The composite is a sequential "over", so the order decides which material shows. SplatOrder is the material set's
		// document order split the same way (TerrainMaterialColors). PROVEN: the set parser 0x141d0ae60 walks the <Material>
		// nodes in document order (linked list, push_back into 0x80-byte descriptors via 0x141d0a770), and 0x141ddb400 copies
		// that vector in order into [terrain+0x2d8] (push_back, [terrain+0x2e0] += 0x120) - no sort anywhere.
		int[] ids = materials.SplatOrder.Where(materials.Surfaces.ContainsKey).ToArray();

		// Material textures as the engine creates them: one Texture2D per map, the shipped map or the default one.
		List<ID3D12Resource> owned = [];
		Dictionary<(int Id, int Slot), ID3D12Resource> maps = [];
		ID3D12Resource?[] defaults = new ID3D12Resource?[4];
		for (int slot = 0; slot < 4; slot++)
		{
			if (LoadBakeDefault(source, ShippedBakeDefaultMaps[slot], slot == 3) is { } texture)
			{
				defaults[slot] = texture;
				owned.Add(texture);
			}
		}
		int defaulted = 0;
		foreach (int id in ids)
		{
			TerrainMaterialColors.MaterialSurface surface = materials.Surfaces[id];
			DdsImage?[] images = [surface.Image, surface.HeightImage, surface.SpecImage, surface.NormalImage];
			for (int slot = 0; slot < 4; slot++)
			{
				if (images[slot] is { } image && image.Width == image.Height && UploadBakeSource(image, slot == 3) is { } texture)
				{
					maps[(id, slot)] = texture;
					owned.Add(texture);
				}
				else if (defaults[slot] is { } fallback)
				{
					maps[(id, slot)] = fallback;
					defaulted++;
				}
			}
		}
		// The uploads above ride the start-up copy batch; they must have executed before a bake samples them.
		LoadFlush();

		// Descriptors: [0, 37) global table, then per material one CBV (the vertex and pixel tables both point at it)
		// and the pixel textures. cbTerrainBaking does not depend on the node in TerrainBakeSplat, so one block per material.
		int textureSlots = variant.PixelTextureNames.Count;
		int perMaterial = 1 + textureSlots;
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		ID3D12DescriptorHeap heap = DescriptorHeapFactory.Create(_device, DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, (uint)(ShippedGlobalSlots + (ids.Length * perMaterial)), DescriptorHeapFlags.ShaderVisible);
		CpuDescriptorHandle cpu = heap.GetCPUDescriptorHandleForHeapStart();
		ID3D12Resource perFrame = CreateUploadBuffer(1024);
		owned.Add(perFrame);
		perFrame.Map<byte>(0, 1024).Clear();
		perFrame.Unmap(0, null);
		for (int slot = 0; slot < ShippedGlobalSlots; slot++)
		{
			WriteNullTexture2DSrv(Handle(cpu, increment, slot));
		}
		// cbPerFrame b0/space1: psBakeSplat reads it only in the cTrnBakeDisplacementEnabled branch (cTerrainSize,
		// terrain_baking.fx:146-160), which is off here, so the zero block is never read.
		_device.CreateConstantBufferView(new ConstantBufferViewDescription(perFrame.GPUVirtualAddress, 1024), Handle(cpu, increment, 0));
		ShippedSrv(Handle(cpu, increment, ShippedGlobalCbvs + 11), _shippedHeightTexture ?? _propHeightTexture);

		ID3D12Resource constants = CreateUploadBuffer((ulong)(ids.Length * ShippedBakeConstantBytes));
		owned.Add(constants);
		Span<byte> constantData = constants.Map<byte>(0, ids.Length * ShippedBakeConstantBytes);
		constantData.Clear();
		TerrainMaterialMap map = materials.Map;
		float texelX = terrain.GridWorldX / map.Width;
		float texelZ = terrain.GridWorldZ / map.Height;
		if (MathF.Abs(texelX - texelZ) > 1e-5f * MathF.Max(texelX, texelZ))
		{
			Log.Omission("RO-SHIPPED-BAKE-TEXEL", "shipped.bake.texel", $"shipped bake: material texels are {texelX} x {texelZ} WS; cTrnBakeMatTexelSizeWS is one float, so X is used");
		}
		for (int m = 0; m < ids.Length; m++)
		{
			int id = ids[m];
			TerrainMaterialColors.MaterialSurface surface = materials.Surfaces[id];
			Span<byte> block = constantData.Slice(m * ShippedBakeConstantBytes, ShippedBakeConstantBytes);
			IReadOnlyDictionary<string, DxbcShader.ConstantBuffer> buffers = variant.Buffers;
			Set(buffers, "cbTerrainBaking", block, "cTrnBakeSplatData", id, surface.Repetition, surface.AlphaSharpness, 0f);
			Set(buffers, "cbTerrainBaking", block, "cTrnIslandSize", terrain.GridWorldX, terrain.GridWorldZ);
			Set(buffers, "cbTerrainBaking", block, "cTrnUnitScale", terrain.UnitScale);
			Set(buffers, "cbTerrainBaking", block, "cTrnBakeMatTexelSizeWS", texelX);
			// The viewer draws the island in its own local space: identity rotation, no translation.
			Set(buffers, "cbTerrainBaking", block, "cTrnIslandMatrix0", 1f, 0f, 0f, 0f);
			Set(buffers, "cbTerrainBaking", block, "cTrnIslandMatrix1", 0f, 1f, 0f, 0f);
			Set(buffers, "cbTerrainBaking", block, "cTrnIslandMatrixInv0", 1f, 0f, 0f, 0f);
			Set(buffers, "cbTerrainBaking", block, "cTrnIslandMatrixInv1", 0f, 1f, 0f, 0f);
			SetUInt(buffers, block, "cTrnMatIDBlockSize", (uint)Math.Max(1, map.MaterialIdBlockSize));
			// cTrnBakeDisplacementEnabled stays 0: the viewer does not tessellate, which is the engine's off state.
			int at = ShippedGlobalSlots + (m * perMaterial);
			_device.CreateConstantBufferView(new ConstantBufferViewDescription(constants.GPUVirtualAddress + (ulong)(m * ShippedBakeConstantBytes), ShippedBakeConstantBytes), Handle(cpu, increment, at));
			for (int t = 0; t < textureSlots; t++)
			{
				ID3D12Resource? resource = variant.PixelTextureNames[t] switch
				{
					"cDiffuseTexture" => maps.GetValueOrDefault((id, 0)),
					"cHeightTexture" => maps.GetValueOrDefault((id, 1)),
					"cSpecTexture" => maps.GetValueOrDefault((id, 2)),
					"cNormalTexture" => maps.GetValueOrDefault((id, 3)),
					"cMaterialIDTex" => _materialIdTexture,
					"cMaterialAlphaTex" => _materialAlphaTexture,
					// The node page textures are read only by the displacement and grit branches.
					_ => null,
				};
				CpuDescriptorHandle srv = Handle(cpu, increment, at + 1 + t);
				if (resource != null && resource.Description.Format == Format.R32_UInt)
				{
					_device.CreateSrvNoted(resource, new ShaderResourceViewDescription
					{
						Format = Format.R32_UInt,
						ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
						Shader4ComponentMapping = ShaderComponentMapping.Default,
						Texture2D = new Texture2DShaderResourceView { MipLevels = 1 },
					}, srv);
				}
				else
				{
					ShippedSrv(srv, resource);
				}
			}
		}
		constants.Unmap(0, null);
		Console.WriteLine($"shipped  bake setup: {ids.Length} material(s), {maps.Count - defaulted} shipped map(s), {defaulted} engine default map(s), {edge}^2 targets, {Path.GetFileName(variant.Path)}");
		Log.Omission("RO-SHIPPED-BAKE-STAGES", "shipped.bake.stages", "shipped bake: TerrainBakeGritSplat, TerrainBakeDecal, TerrainGenerateMip and the BC1/BC4 compression are not run yet; materials are drawn in the material set's document order, non-grit then grit (the engine's two record loops 0x141de6f50 / 0x141de70be over the record vector 0x141ddb400 fills in document order - PROVEN); material mips are the viewer's box chain cut to the engine's 4 levels, not the .dds levels");
		return new ShippedBakeSetup { Variant = variant, Heap = heap, MaterialIds = ids, PerMaterial = perMaterial, Edge = edge, Owned = owned };
	}

	/// <summary>
	/// Records one node's bake: clear the four targets, then one TerrainBakeSplat draw per material over the node's
	/// shipped chunk. The caller has the targets in RENDER_TARGET state.
	/// </summary>
	private void RecordShippedBakeNode(ID3D12GraphicsCommandList list, ShippedBakeSetup setup, CpuDescriptorHandle[] rtvs, ID3D12Resource vertices, ID3D12Resource indices, uint vertexBytes, uint indexCount)
	{
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		GpuDescriptorHandle gpu = setup.Heap.GetGPUDescriptorHandleForHeapStart();
		foreach (CpuDescriptorHandle rtv in rtvs)
		{
			// The clear colour is the neutral identity 0; the engine's clear of these targets is not traced.
			list.ClearRenderTargetView(rtv, new Vortice.Mathematics.Color4(0f, 0f, 0f, 0f));
		}
		list.OMSetRenderTargets(rtvs, null);
		list.RSSetViewport(new Vortice.Mathematics.Viewport(0, 0, setup.Edge, setup.Edge, 0f, 1f));
		list.RSSetScissorRect(new Vortice.RawRect(0, 0, setup.Edge, setup.Edge));
		list.SetDescriptorHeaps(setup.Heap);
		list.SetGraphicsRootSignature(setup.Variant.Root);
		list.SetPipelineState(setup.Variant.Splat);
		list.SetGraphicsRootDescriptorTable(setup.Variant.GlobalTable, gpu);
		list.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleList);
		list.IASetVertexBuffers(0, new VertexBufferView(vertices.GPUVirtualAddress, vertexBytes, (uint)NuggetVertexCodec.Stride));
		list.IASetIndexBuffer(indices.GPUVirtualAddress, indexCount * 2, Format.R16_UInt);
		for (int m = 0; m < setup.MaterialIds.Length; m++)
		{
			int at = ShippedGlobalSlots + (m * setup.PerMaterial);
			list.SetGraphicsRootDescriptorTable((uint)setup.Variant.VertexConstants, Offset(gpu, increment, at));
			list.SetGraphicsRootDescriptorTable((uint)setup.Variant.PixelConstants, Offset(gpu, increment, at));
			list.SetGraphicsRootDescriptorTable((uint)setup.Variant.PixelTextures, Offset(gpu, increment, at + 1));
			list.DrawIndexedInstanced(indexCount, 1, 0, 0, 0);
		}
	}

	private void RunShippedTerrainBake(TerrainMesh terrain, ArchiveGameDataSource source)
	{
		using ShippedBakeSetup? setup = CreateShippedBakeSetup(terrain, source);
		if (setup == null)
		{
			return;
		}
		int edge = setup.Edge;
		// Nodes to bake: the finest shipped level, the chunks with the most vertices (the most detailed ground).
		int finest = terrain.RawChunks.Count == 0 ? 0 : terrain.RawChunks.Min(chunk => chunk.Level);
		RawTerrainChunk[] nodes = terrain.RawChunks.Where(chunk => chunk.Level == finest)
			.OrderByDescending(chunk => chunk.Vertices.Length).Take(ShippedBakeProbeNodes).ToArray();
		if (nodes.Length == 0)
		{
			Console.WriteLine("NOT FOUND  shipped bake: the island has no shipped .tmc chunk with vertices");
			return;
		}
		List<ID3D12Resource> owned = [];
		List<(ID3D12Resource Vertices, ID3D12Resource Indices)> geometry = [];
		foreach (RawTerrainChunk chunk in nodes)
		{
			ID3D12Resource vertices = CreateUploadBuffer((ulong)chunk.Vertices.Length);
			chunk.Vertices.CopyTo(vertices.Map<byte>(0, chunk.Vertices.Length));
			vertices.Unmap(0, null);
			ID3D12Resource indices = CreateUploadBuffer((ulong)chunk.Indices.Length);
			chunk.Indices.CopyTo(indices.Map<byte>(0, chunk.Indices.Length));
			indices.Unmap(0, null);
			owned.Add(vertices);
			owned.Add(indices);
			geometry.Add((vertices, indices));
		}
		ID3D12Resource[] targets = new ID3D12Resource[4];
		using ID3D12DescriptorHeap rtvHeap = DescriptorHeapFactory.Create(_device, DescriptorHeapType.RenderTargetView, 4, DescriptorHeapFlags.None);
		uint rtvIncrement = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
		CpuDescriptorHandle[] rtvs = new CpuDescriptorHandle[4];
		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[4];
		ulong readbackBytes = 0;
		for (int i = 0; i < 4; i++)
		{
			ResourceDescription description = ResourceDescription.Texture2D(ShippedBakeFormats[i], (uint)edge, (uint)edge, 1, 1, 1, 0, ResourceFlags.AllowRenderTarget);
			targets[i] = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None, description, ResourceStates.RenderTarget, new ClearValue(ShippedBakeFormats[i], new Vortice.Mathematics.Color4(0f, 0f, 0f, 0f)));
			owned.Add(targets[i]);
			rtvs[i] = Handle(rtvHeap.GetCPUDescriptorHandleForHeapStart(), rtvIncrement, i);
			_device.CreateRenderTargetView(targets[i], null, rtvs[i]);
			PlacedSubresourceFootPrint[] one = new PlacedSubresourceFootPrint[1];
			_device.GetCopyableFootprints(description, 0, 1, readbackBytes, one, new uint[1], new ulong[1], out ulong bytes);
			footprints[i] = one[0];
			readbackBytes = (readbackBytes + bytes + 511) & ~511ul;
		}
		using ID3D12Resource readback = _device.CreateCommittedResource(new HeapProperties(HeapType.Readback), HeapFlags.None, ResourceDescription.Buffer(readbackBytes * (ulong)nodes.Length), ResourceStates.CopyDest, null);
		for (int n = 0; n < nodes.Length; n++)
		{
			int node = n;
			SubmitCopyNow(list =>
			{
				RecordShippedBakeNode(list, setup, rtvs, geometry[node].Vertices, geometry[node].Indices, (uint)nodes[node].Vertices.Length, (uint)(nodes[node].Indices.Length / 2));
				for (int i = 0; i < 4; i++)
				{
					list.ResourceBarrierTransition(targets[i], ResourceStates.RenderTarget, ResourceStates.CopySource);
					PlacedSubresourceFootPrint at = footprints[i];
					at.Offset += readbackBytes * (ulong)node;
					list.CopyTextureRegion(new TextureCopyLocation(readback, at), 0, 0, 0, new TextureCopyLocation(targets[i], 0), null);
					list.ResourceBarrierTransition(targets[i], ResourceStates.CopySource, ResourceStates.RenderTarget);
				}
			});
		}
		Span<byte> data = readback.Map<byte>(0, (int)(readbackBytes * (ulong)nodes.Length));
		for (int n = 0; n < nodes.Length; n++)
		{
			for (int i = 0; i < 4; i++)
			{
				PlacedSubresourceFootPrint at = footprints[i];
				at.Offset += readbackBytes * (ulong)n;
				WriteBakeTarget(data, at, i, edge, $"node{n}_L{nodes[n].Level}_{nodes[n].MinX:0}_{nodes[n].MinZ:0}", $"probe node {n} (L{nodes[n].Level} at {nodes[n].MinX:0},{nodes[n].MinZ:0}, {nodes[n].Vertices.Length / NuggetVertexCodec.Stride} vertices)");
			}
		}
		readback.Unmap(0, null);
		Console.WriteLine($"shipped  bake probe: {nodes.Length} node(s) x {setup.MaterialIds.Length} material(s) = {nodes.Length * setup.MaterialIds.Length} TerrainBakeSplat draw(s)");
		DrainValidation();
		foreach (ID3D12Resource resource in owned)
		{
			resource.Dispose();
		}
	}

	/// <summary>Writes one read-back bake target as PNG and prints its coverage and channel means.</summary>
	private static void WriteBakeTarget(ReadOnlySpan<byte> data, PlacedSubresourceFootPrint at, int target, int edge, string fileStem, string label)
	{
		int[] channels = [4, 1, 2, 4];
		int count = channels[target];
		byte[] rgba = new byte[edge * edge * 4];
		long[] sum = new long[4];
		int covered = 0;
		for (int y = 0; y < edge; y++)
		{
			for (int x = 0; x < edge; x++)
			{
				int sourceAt = (int)at.Offset + (y * (int)at.Footprint.RowPitch) + (x * count);
				int pixel = ((y * edge) + x) * 4;
				bool any = false;
				for (int c = 0; c < count; c++)
				{
					byte value = data[sourceAt + c];
					sum[c] += value;
					any |= value != 0;
				}
				covered += any ? 1 : 0;
				// Single-channel targets are shown as grey, two-channel as R/G.
				rgba[pixel] = data[sourceAt];
				rgba[pixel + 1] = count >= 2 ? data[sourceAt + 1] : data[sourceAt];
				rgba[pixel + 2] = count >= 3 ? data[sourceAt + 2] : (count == 1 ? data[sourceAt] : (byte)0);
				rgba[pixel + 3] = 255;
			}
		}
		string folder = Path.Combine(Path.GetTempPath(), "IslandEditor", "shipped-bake");
		Directory.CreateDirectory(folder);
		string file = Path.Combine(folder, $"{fileStem}_{ShippedBakeTargetNames[target]}.png");
		PngWriter.Write(file, edge, edge, rgba);
		int texels = edge * edge;
		Console.WriteLine($"shipped  bake {label} {ShippedBakeTargetNames[target],-6} {ShippedBakeFormats[target]}: {covered * 100.0 / texels:0.#} % of texels written, channel mean {string.Join(" ", sum.Take(count).Select(total => (total / (double)texels / 255.0).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)))} -> {file}");
	}

	private static void SetUInt(IReadOnlyDictionary<string, DxbcShader.ConstantBuffer> buffers, Span<byte> block, string name, uint value)
	{
		if (buffers.TryGetValue("cbTerrainBaking", out DxbcShader.ConstantBuffer? layout) && layout.Variables?.FirstOrDefault(item => item.Name == name) is { } variable)
		{
			BinaryPrimitives.WriteUInt32LittleEndian(block[variable.Offset..], value);
			return;
		}
		ReportUnwrittenConstant(buffers, "cbTerrainBaking", name);
	}

	private ID3D12Resource? LoadBakeDefault(ArchiveGameDataSource source, string path, bool normal)
	{
		string stem = path[..^Path.GetExtension(path).Length];
		string? dds = TextureQuality.Resolve(stem, TerrainMaterialColors.TextureLevel, candidate => source.TryFind(candidate, out _));
		DdsImage? image = null;
		if (dds != null)
		{
			byte[] bytes = source.Read(dds);
			image = TextureDecodeCache.Decode(dds, bytes, out _);
		}
		else if (source.TryFind(path, out _))
		{
			StbImageSharp.ImageResult png = StbImageSharp.ImageResult.FromMemory(source.Read(path), StbImageSharp.ColorComponents.RedGreenBlueAlpha);
			image = new DdsImage(png.Width, png.Height, png.Data, "png");
		}
		if (image == null || image.Width != image.Height)
		{
			Console.WriteLine($"NOT FOUND  shipped bake default map {path} ({(dds ?? "no .dds")}); materials without that map bind none");
			return null;
		}
		return UploadBakeSource(image, normal);
	}

	/// <summary>A square material map as its own Texture2D with the engine's mip count (<see cref="ShippedMaterialMips"/>).</summary>
	private ID3D12Resource? UploadBakeSource(DdsImage image, bool normal)
	{
		int size = image.Width;
		byte[][] chain = normal ? BuildNormalMipChain(image.Rgba, size, out _) : BuildAlbedoMipChain(image.Rgba, size, out _);
		int mipLevels = Math.Min(ShippedMaterialMips, chain.Length);
		ResourceDescription description = ResourceDescription.Texture2D(Format.R8G8B8A8_UNorm, (uint)size, (uint)size, 1, (ushort)mipLevels);
		ID3D12Resource texture = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None, description, ResourceStates.CopyDest, null);
		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[mipLevels];
		_device.GetCopyableFootprints(description, 0, (uint)mipLevels, 0, footprints, new uint[mipLevels], new ulong[mipLevels], out ulong totalBytes);
		ID3D12Resource upload = CreateTransferBuffer(totalBytes);
		Span<byte> mapped = upload.Map<byte>(0, (int)totalBytes);
		for (int mip = 0; mip < mipLevels; mip++)
		{
			int mipSize = Math.Max(1, size >> mip);
			for (int y = 0; y < mipSize; y++)
			{
				chain[mip].AsSpan(y * mipSize * 4, mipSize * 4).CopyTo(mapped.Slice((int)footprints[mip].Offset + (y * (int)footprints[mip].Footprint.RowPitch), mipSize * 4));
			}
		}
		upload.Unmap(0, null);
		SubmitCopy(list =>
		{
			for (int mip = 0; mip < mipLevels; mip++)
			{
				list.CopyTextureRegion(new TextureCopyLocation(texture, (uint)mip), 0, 0, 0, new TextureCopyLocation(upload, footprints[mip]), null);
			}
			list.ResourceBarrierTransition(texture, ResourceStates.CopyDest, ResourceStates.AllShaderResource);
		});
		return texture;
	}
}
