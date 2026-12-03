using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.Effects;
using IslandEditor.Viewer.Passes;
using Vortice.Direct3D12;
using Vortice.DXGI;

using IslandEditor.Core.Logging;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>
/// The game's own terrain effect (Anno 1800; step 4 of docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md): every
/// baked node is drawn from its shipped <c>.tmc</c> chunk with the effect the material set's <c>ShaderType</c> selects
/// (<c>terrain.fx</c> / <c>terrain_arctic.fx</c> / <c>terrain_africa.fx</c>, table <c>0x1451f56f0</c>, read in
/// <c>FUN_141de4da0</c>), first <c>TerrainNormalsDepth</c> into depth, then <c>TerrainDefault</c> with depth EQUAL
/// (<c>sbTerrain</c>, terrain.fxh:1984-1990). This is the DEFAULT surface path and replaces the viewer's own terrain
/// pass; nodes without a baked slice are not drawn and are counted. <c>ISLAND_SHIPPED_TERRAIN=0</c> selects the hand
/// shader instead (A/B only).
/// </summary>
public sealed partial class Dx12Viewer
{
	/// <summary>The engine's terrain effect table <c>0x1451f56f0</c>, shared with the bake-size read.</summary>
	private static string[] ShippedTerrainEffects => ShippedTerrainDefines.Effects;

	/// <summary>
	/// The terrain flags the engine turns into local defines (<c>FUN_141da5990</c>, ENGINE-SHADER-CACHE-HASH3.md): the
	/// constructor sets all of them (<c>0x141c34f42 MOV [RDI+0x174],0x01010101</c>), the same set the live game's variant had.
	/// </summary>
	private static readonly string[] ShippedTerrainLocals =
		["DIFFUSE_ENABLED", "BUMP_ENABLED", "NORMAL_ENABLED", "PARALLAX_ENABLED", "SELF_SHADOWING_ENABLED", "TINT_MAP_ENABLED", "GRIT_ENABLED", "CAVITY_MAP_ENBLED"];

	private sealed class ShippedTerrainPass
	{
		public required ID3D12RootSignature Root { get; init; }
		public required ID3D12PipelineState Pipeline { get; init; }
		public required int Global { get; init; }
		public required int RenderParams { get; init; }
		public required int Node { get; init; }
		public required int PerContext { get; init; }
		public required int Clusters { get; init; }
		public required int NodeTextures { get; init; }
		public required int BakedTextures { get; init; }
		public required int WaterConstants { get; init; }
		/// <summary>Descriptors in the t2.. table: the sum of its ranges (9 for terrain_arctic, 9 for terrain, 11 for terrain_africa).</summary>
		public required int BakedTextureCount { get; init; }

		/// <summary>The state block's StencilRef (key 0x15), set per draw; null when the block states none.</summary>
		public uint? StencilRef { get; init; }
	}

	private ShippedTerrainPass? _terrainDepthPass;
	private ShippedTerrainPass? _terrainShadePass;
	private ID3D12DescriptorHeap? _terrainHeap;
	private Dictionary<string, DxbcShader.ConstantBuffer>? _terrainBuffers;
	private ID3D12Resource? _terrainRenderParams;
	private ID3D12Resource? _terrainNodeConstants;
	private ID3D12Resource? _terrainNodeNormal;
	private ID3D12Resource? _terrainSubSurface;
	private ID3D12Resource? _terrainVegetate;
	private int _terrainNodeCapacity;
	private bool _terrainGlobalsWritten;
	private string _terrainEffect = "";
	private double _terrainLogTime = -10.0;

	private const int TerrainNodeConstantBytes = 256;

	/// <summary>Descriptors after the global tables: t0..t1 (node normal, node tint) then t2..t8 (baked arrays, cliff, sub-surface).</summary>
	private const int TerrainNodeTableSlots = 2, TerrainWaterTableSlots = 2;
	private int _terrainBakedTableSlots;
	private ID3D12Resource? _terrainWaterConstants;

	/// <summary>cbOceanFFT / cbWater per frame: two 256-byte blocks (the same layout the inland water block uses).</summary>
	private const int TerrainWaterBlockBytes = 512;

	/// <summary>RDEF bind point of each space-0 cbuffer the terrain stages declare (cbOceanFFT b1, cbWater b2 in terrain.fx).</summary>
	private readonly Dictionary<string, int> _terrainCbRegisters = new(StringComparer.Ordinal);

	/// <summary>Base register of the shading pass's water-constant table (its first range, r2:1+2@0 in terrain.fx).</summary>
	private int _terrainWaterBaseRegister = -1;

	/// <summary>Terrain table slots that view a water-pass resource: heap slot, RDEF name, water slot.</summary>
	private readonly List<(int Slot, string Name, int WaterSlot)> _terrainWaterTextures = [];

	/// <summary>The resource each of those slots was last written with, so a changed source rewrites the table.</summary>
	private readonly Dictionary<string, ID3D12Resource?> _terrainWaterWritten = new(StringComparer.Ordinal);
	private bool _terrainWaterTexturesWritten;
	private bool _terrainWaterReported;

	private bool ShippedTerrainActive => _terrainShadePass != null && _terrainDepthPass != null && _liveBakeArrays != null;

	private void CreateShippedTerrainDraw(TerrainMesh terrain)
	{
		if (!ShippedTerrainRequested || _liveBake == null || _liveBakeArrays == null || _shippedSource is not { } source || terrain.Materials is not { } materials)
		{
			// Never silent (2026-12-02: a lost decode device dropped the material set and the whole terrain vanished with no line
			// saying why). Each missing precondition is named.
			Log.Check("terrain.shipped-draw-created", !ShippedTerrainRequested,
				$"the shipped terrain draw was not created: requested {ShippedTerrainRequested}, live bake {(_liveBake != null)}, bake arrays {(_liveBakeArrays != null)}, shipped source {(_shippedSource != null)}, material set {(terrain.Materials != null)} - the terrain is not drawn");
			return;
		}
		using IDisposable timer = Log.Time("shipped.terrain.create");
		string setText = Encoding.UTF8.GetString(source.Read(materials.SetPath));
		int shaderType = Regex.Match(setText, @"<ShaderType>(\d+)</") is { Success: true } match ? int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) : -1;
		if (shaderType < 0 || shaderType >= ShippedTerrainEffects.Length)
		{
			Console.WriteLine($"NOT FOUND  shipped terrain: material set {materials.SetPath} has no ShaderType 0..{ShippedTerrainEffects.Length - 1} ({shaderType}); the viewer's terrain pass stays");
			return;
		}
		_terrainEffect = ShippedTerrainEffects[shaderType];
		string terrainFx = ShippedTerrainDefines.EffectPaths[shaderType];
		// Keyed by the MD5 of the 1800 .fx SOURCE, which Anno 117 does not ship (compiled .fxo only).
		// A missing source must not abort device init; the viewer's own terrain pass handles the frame.
		if (!source.TryFind(terrainFx, out _))
		{
			Console.WriteLine($"NOT FOUND  shipped terrain: this data source ships no {terrainFx}, so the engine's own terrain effect cannot be identified; the viewer's terrain pass stays");
			return;
		}
		string hash2 = Convert.ToHexString(MD5.HashData(source.Read(terrainFx)));
		string indexPath = ShippedTerrainDefines.IndexPath(hash2);
		FxoFamily family = FxoFamily.Load(hash2, source.Paths, source.Read, path => FxoDocument.Read(source.Read(path), GameProfiles.Anno1800.FileDb, path), indexPath, globals => ShippedGlobalsMatch(globals, _msaaSamples));
		// TERRAIN_BAKED_TEX_SIZE carries a value (FUN_141da5990 formats it): the size read from this family's own
		// variants (ShippedTerrainDefines), the one the bake used.
		string[] locals = [.. ShippedTerrainLocals, $"{ShippedTerrainDefines.BakedTexSizeDefine}={terrain.BakedTexSize}"];
		string? path = family.Find(locals);
		if (path == null)
		{
			Console.WriteLine($"NOT FOUND  shipped terrain: {_terrainEffect} has no variant with [{string.Join(' ', locals)}] for these globals ({family.Variants} variant(s), vocabulary {string.Join(' ', family.Vocabulary.Order(StringComparer.Ordinal))})");
			return;
		}
		byte[] bytes = source.Read(path);
		FxoDocument document = FxoDocument.Read(bytes, GameProfiles.Anno1800.FileDb, path);
		FxoEffectFile effect = FxoEffect.Read(bytes);
		_terrainDrawVariantPath = path;
		_terrainDrawDefines = document.GlobalDefines.Concat(document.LocalDefines).Select(define => define.Split('=')[0]).ToHashSet(StringComparer.Ordinal);
		Dictionary<string, DxbcShader.ConstantBuffer> buffers = new(StringComparer.Ordinal);
		_terrainDepthPass = CreateTerrainPass(document, effect, "TerrainNormalsDepth", [], buffers);
		_terrainShadePass = CreateTerrainPass(document, effect, "TerrainDefault", [Format.R16G16B16A16_Float], buffers);
		CreateShippedTerrainReflection(document, effect, buffers);
		CreateShippedTerrainShadow(document, effect, buffers);
		_terrainBuffers = buffers;
		EnsureShippedFrameResources(buffers);

		// cbTerrainRenderParams (constants_terrain.fxh:22-36), constant for the island.
		_terrainRenderParams = CreateUploadBuffer(256);
		Span<byte> block = _terrainRenderParams.Map<byte>(0, 256);
		block.Clear();
		// cTrnRenderParams = (s+0x38, 2 * s+0x3c, s+0x40, s+0x44) of the terrain settings [0x1462bc670] (DrawTerrainNode
		// sub_141de4da0: movss xmm0,[rax+0x3c] at 0x141de4efa, addss xmm0,xmm0 at 0x141de4f04), whose defaults CreateTerrainSettings
		// sub_141da4cb0 writes at 0x141da4d04..0x141da4d19 - read from Anno1800.exe (they reproduce the live (20, 7, 3, 1.5)).
		float normalIntensity = EngineTerrainSettings.NormalMapIntensity;
		float parallax = EngineTerrainSettings.ParallaxIntensity;
		float selfShadow = EngineTerrainSettings.SelfShadowIntensity;
		float selfShadowLength = EngineTerrainSettings.SelfShadowLength;
		Set(buffers, "cbTerrainRenderParams", block, "cTrnRenderParams", normalIntensity, parallax, selfShadow, selfShadowLength);
		Console.WriteLine($"shipped  terrain: cTrnRenderParams ({normalIntensity}, {parallax}, {selfShadow}, {selfShadowLength}) from CreateTerrainSettings sub_141da4cb0 via DrawTerrainNode sub_141de4da0 (y doubled), read from Anno1800.exe");
		Set(buffers, "cbTerrainRenderParams", block, "cTrnUnitScale", terrain.UnitScale);
		Set(buffers, "cbTerrainRenderParams", block, "cSubSurfaceTiling", SetFloat(setText, "SubSurfaceTiling"));
		Set(buffers, "cbTerrainRenderParams", block, "cSubSurfaceDistortion", SetFloat(setText, "SubSurfaceDistortion"));
		Set(buffers, "cbTerrainRenderParams", block, "cSubSurfaceDepth", SetFloat(setText, "SubSurfaceDepth"));
		// The viewer draws the island in its own local space: identity rotation, no translation.
		Set(buffers, "cbTerrainRenderParams", block, "cTrnIslandMatrix0", 1f, 0f, 0f, 0f);
		Set(buffers, "cbTerrainRenderParams", block, "cTrnIslandMatrix1", 0f, 1f, 0f, 0f);
		Set(buffers, "cbTerrainRenderParams", block, "cTrnIslandSize", terrain.GridWorldX, terrain.GridWorldZ);
		_terrainRenderParams.Unmap(0, null);
		Log.Omission("RO-SHIPPED-TERRAIN-PARAMS", "shipped.terrain.params", "shipped terrain: cTrnHeightPageUVFactor/Offset stay 0 (read only by the tessellated technique TerrainDefaultDetailed, which the viewer does not draw yet)");

		_terrainNodeCapacity = _liveBakeSlices;
		_terrainNodeConstants = CreateUploadBuffer((ulong)(_terrainNodeCapacity * TerrainNodeConstantBytes * FrameCount));

		// cNodeNormalMap: the engine binds a streamed per-node page (or its base texture) generated by csComputeNormalMap
		// (terrain_compress.fx:297-304). The viewer evaluates that kernel per texel over the shipped height pages
		// (TerrainNormalField) into one island texture at the finest page density; cTrnNormalPageParams then maps the
		// whole island (offset 0, size 1) through GetNodePageTexCoord (functions_terrain.fxh:565-573).
		_terrainNodeNormal = BuildIslandNodeNormal(terrain);
		_terrainSubSurface = Regex.Match(setText, @"<SubSurfaceTexture>([^<]+)</") is { Success: true } sub
			? LoadBakeDefault(source, sub.Groups[1].Value.Trim().Replace('\\', '/'), false)
			: null;

		// <VegetateDiffuseTexture> (exe string 0x1451f6208, beside SubSurfaceTexture) for terrain_africa's cTerrainVegetateDiffTex.
		_terrainVegetate = Regex.Match(setText, @"<VegetateDiffuseTexture>([^<]+)</") is { Success: true } vegetate
			? LoadBakeDefault(source, vegetate.Groups[1].Value.Trim().Replace('\\', '/'), false)
			: null;
		// cTerrainVegetateMask (constants.fxh:281): one texel per tile, 0xFF irrigated / 0 not (0x141dcdb60), R8 so .r reads 1/0.
		_terrainVegetateMask?.Dispose();
		_terrainVegetateMask = VegetateMask is { } mask ? UploadR8(mask.Texels, mask.Width, mask.Height) : null;
		if (VegetateMask is { } built && (Math.Abs(built.Width - terrain.GridWorldX) > 0.5f || Math.Abs(built.Height - terrain.GridWorldZ) > 0.5f))
		{
			Log.Omission("RO-TERRAIN", "terrain.vegetate.extent", $"vegetate mask: {built.Width}x{built.Height} tiles against a terrain of {terrain.GridWorldX}x{terrain.GridWorldZ} world units; SampleVegetateMask maps positionWS.xz * cTerrainSize.zw over the whole texture");
		}
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		int tables = ShippedGlobalSlots * FrameCount;
		_terrainBakedTableSlots = _terrainShadePass.BakedTextureCount;
		// One extra node table per coarser tint level (EngineTintPageLevel): the same textures, cNodeTintMap = that level's atlas.
		UploadTintLevelTextures(terrain);
		_terrainHeap = DescriptorHeapFactory.Create(_device, DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, (uint)(tables + TerrainNodeTableSlots + _terrainBakedTableSlots + (TerrainWaterTableSlots * FrameCount) + ReflectionGlobalTableSlots + (_tintLevelTextures.Count * TerrainNodeTableSlots) + ShadowGlobalTableSlots), DescriptorHeapFlags.ShaderVisible);
		_terrainReflectGlobalBase = tables + TerrainNodeTableSlots + _terrainBakedTableSlots + (TerrainWaterTableSlots * FrameCount);
		_terrainTintLevelBase = _terrainReflectGlobalBase + ReflectionGlobalTableSlots;
		_terrainShadowGlobalBase = _terrainShadowPass != null ? _terrainTintLevelBase + (_tintLevelTextures.Count * TerrainNodeTableSlots) : -1;
		CpuDescriptorHandle cpu = _terrainHeap.GetCPUDescriptorHandleForHeapStart();
		// D3D12 descriptor copies require a non-shader-visible source. Stage the shared node table
		// once, then copy it to the default and tint-level tables in the shader-visible heap.
		using ID3D12DescriptorHeap nodeTableStaging = DescriptorHeapFactory.Create(_device,
			DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, (uint)TerrainNodeTableSlots, DescriptorHeapFlags.None);
		CpuDescriptorHandle stagedNodeTable = nodeTableStaging.GetCPUDescriptorHandleForHeapStart();
		for (int register = 0; register < TerrainNodeTableSlots + _terrainBakedTableSlots; register++)
		{
			WriteNullTexture2DSrv(TerrainTextureHandle(register));
		}
		CpuDescriptorHandle TerrainTextureHandle(int register) => register < TerrainNodeTableSlots
			? Handle(stagedNodeTable, increment, register)
			: Handle(cpu, increment, tables + register);
		// b1/b2 space0 cbOceanFFT / cbWater (terrain.fx wet shore, terrain.fxh:1421; not in terrain_arctic): one pair per frame,
		// written every frame by WriteTerrainWaterBlocks through WaterPass.WriteShippedWaterBlocks (the inland pass's writer),
		// each CBV placed at its RDEF register within the table.
		_terrainWaterConstants = CreateUploadBuffer((ulong)(TerrainWaterBlockBytes * FrameCount));
		_terrainWaterConstants.Map<byte>(0, TerrainWaterBlockBytes * FrameCount).Clear();
		_terrainWaterConstants.Unmap(0, null);
		int waterSlot = tables + TerrainNodeTableSlots + _terrainBakedTableSlots;
		for (int f = 0; f < FrameCount; f++)
		{
			ulong frameAddress = _terrainWaterConstants.GPUVirtualAddress + (ulong)(f * TerrainWaterBlockBytes);
			bool[] placed = new bool[TerrainWaterTableSlots];
			foreach ((string buffer, ulong offset) in new[] { ("cbOceanFFT", 0ul), ("cbWater", 256ul) })
			{
				if (_terrainWaterBaseRegister >= 0 && _terrainCbRegisters.TryGetValue(buffer, out int register) && register - _terrainWaterBaseRegister is int index && index >= 0 && index < TerrainWaterTableSlots)
				{
					placed[index] = true;
					_device.CreateConstantBufferView(new ConstantBufferViewDescription(frameAddress + offset, 256), Handle(cpu, increment, waterSlot + (f * TerrainWaterTableSlots) + index));
				}
			}
			for (int index = 0; index < TerrainWaterTableSlots; index++)
			{
				if (!placed[index])
				{
					// A table register no reflected cbOceanFFT/cbWater names: a null CBV (reads 0).
					_device.CreateConstantBufferView(null, Handle(cpu, increment, waterSlot + (f * TerrainWaterTableSlots) + index));
				}
			}
		}
		if (_terrainShadePass.WaterConstants >= 0)
		{
			Console.WriteLine($"shipped  terrain: water table base b{_terrainWaterBaseRegister}; cbOceanFFT b{(_terrainCbRegisters.TryGetValue("cbOceanFFT", out int fftRegister) ? fftRegister : -1)}, cbWater b{(_terrainCbRegisters.TryGetValue("cbWater", out int waterRegister) ? waterRegister : -1)} (RDEF), filled per frame by WaterPass.WriteShippedWaterBlocks");
		}
		// t0..t1 then t2.. by reflected name: the three effects put different textures in the same registers
		// (terrain.fx t8..t10 = water wave/info maps, terrain_arctic t8 = cTerrainSubSurfaceTex).
		ID3D12Resource?[] arrays = [_liveBakeArrays[0], _liveBakeArrays[1], _liveBakeArrays[2], _liveBakeArrays[3]];
		List<string> unbound = [];
		_terrainSlotRecord.Clear();
		foreach ((int register, string name) in _terrainPixelTextures)
		{
			int slot = tables + register;
			if (register >= TerrainNodeTableSlots + _terrainBakedTableSlots)
			{
				unbound.Add($"t{register} {name} (outside the table)");
				continue;
			}
			int array = name switch
			{
				"cBakedDiffTexArray" => 0,
				"cBakedHeightTexArray" => 1,
				"cBakedSpecTexArray" => 2,
				"cBakedNormalTexArray" => 3,
				_ => -1,
			};
			if (array >= 0)
			{
				_device.CreateSrvNoted(arrays[array], new ShaderResourceViewDescription
				{
					Format = ShippedCompress[array].Array,
					ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2DArray,
					Shader4ComponentMapping = ShaderComponentMapping.Default,
					Texture2DArray = new Texture2DArrayShaderResourceView { MipLevels = (uint)ShippedCompress[array].Levels, ArraySize = (uint)_liveBakeSlices },
				}, TerrainTextureHandle(register));
				_terrainSlotRecord.Add((register, name, () => arrays[array], "live terrain bake array (TerrainBake* passes)"));
				continue;
			}
			int waterTexture = name switch
			{
				// terrain.fx psTerrain t8..t10 (RDEF): the water pass's own views, the ones the inland and ocean draws read.
				"cWaterInfoMap" => WaterPass.InfoSrvSlot,
				"cWaterFlowMap" => WaterPass.FlowSrvSlot,
				"cLargeWaveDisplacementMap" => WaterPass.LargeWaveDisplacementSrvSlot,
				"cSmallWaveDisplacementMapY" => WaterPass.WaveYSrvSlot,
				"cLargeWaveGradientMap" => WaterPass.LargeWaveGradientSrvSlot,
				"cSmallWaveGradientMap" => WaterPass.SmallWaveGradientSrvSlot,
				_ => -1,
			};
			if (waterTexture >= 0)
			{
				// Written at draw time (the water pass may not exist yet) and rewritten whenever the source resource changes.
				_terrainWaterTextures.Add((slot, name, waterTexture));
				int sourceSlot = waterTexture;
				_terrainSlotRecord.Add((register, name, () => _water?.ViewResource(sourceSlot), $"water pass slot {sourceSlot}, rewritten at draw time"));
				continue;
			}
			ID3D12Resource? resource = name switch
			{
				"cNodeNormalMap" => _terrainNodeNormal,
				// cNodeTintMap: the engine binds the streamed tint page of the node (terrain.fxh:1395-1400). The island's shipped
				// tintmaps/<level>/<x>x<y>.dds pages are composited, still encoded (UncompressTintColor runs in the shader), into
				// one island texture at the finest shipped level (TintAtlas); cTrnTintPageParams (0, 0, 1, 1) maps it whole.
				"cNodeTintMap" => _tintTexture,
				"cCliffDiffuseTex" => _cliffTexture,
				"cCliffNormalTex" => _cliffNormalMapTexture,
				"cTerrainSubSurfaceTex" => _terrainSubSurface,
				"cTerrainVegetateDiffTex" => _terrainVegetate,
				// terrain_africa's compiled TerrainDefault PS declares the 'shared' cTerrainVegetateMask (constants.fxh:281) in
				// this space-0 table (t11 in 1322b0adf14ac311..._d625239a....fxo), not among the space-1 globals.
				"cTerrainVegetateMask" => _terrainVegetateMask,
				_ => null,
			};
			ShippedSrv(TerrainTextureHandle(register), resource);
			ID3D12Resource? bound = resource;
			_terrainSlotRecord.Add((register, name, () => bound, bound == null ? "no viewer resource is wired to this name" : "terrain table writer"));
			if (resource == null)
			{
				unbound.Add($"t{register} {name}");
			}
		}
		if (unbound.Count > 0)
		{
			Log.Omission("RO-SHIPPED-TERRAIN-TEXTURES", "shipped.terrain.textures", $"shipped terrain {_terrainEffect}: null textures (read as 0): {string.Join(", ", unbound)}");
		}
		_device.CopyDescriptorsSimple((uint)TerrainNodeTableSlots, Handle(cpu, increment, tables), stagedNodeTable,
			DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		WriteTintLevelTables(cpu, increment, stagedNodeTable);
		Console.WriteLine($"shipped  terrain: ShaderType {shaderType} -> {_terrainEffect}.fx, {Path.GetFileName(path)}; up to {_terrainNodeCapacity} node draw(s) per frame; sub-surface map {(_terrainSubSurface != null ? "bound" : "none")}");
		Log.Omission("RO-SHIPPED-TERRAIN", "shipped.terrain", "shipped terrain: no stencil (decal/street NO_TERRAIN_SHADING marks), the streamed tint page of a node is its engine tint level (sub_141dcfe00) as one island-wide atlas per level (TintAtlas, cTrnTintPageParams (0,0,1,1)) rather than one page texture per node, no LOD cross-fade (cTrnFading 0), shadows and the planar reflection still draw the viewer's terrain");
	}

	/// <summary>
	/// cbOceanFFT / cbWater for this frame's terrain table, through the writer the inland pass uses
	/// (<see cref="WaterPass.WriteShippedWaterBlocks"/>) and the terrain's own RDEF layouts. cWaterInfoCoord is
	/// 1 / span of the island's water-info block, as for the inland surfaces (functions_water.fxh:51).
	/// </summary>
	private void WriteTerrainWaterBlocks()
	{
		if (_terrainWaterConstants == null || _terrainShadePass is not { WaterConstants: >= 0 })
		{
			return;
		}
		if (_water == null)
		{
			if (!_terrainWaterReported)
			{
				_terrainWaterReported = true;
				Log.Omission("RO-SHIPPED-TERRAIN-WATER", "shipped.terrain.water", "shipped terrain: no water pass exists, so cbOceanFFT/cbWater stay zero blocks and the wet shore band (terrain.fxh:1421-1460) reads 0");
			}
			return;
		}
		IReadOnlyDictionary<string, DxbcShader.ConstantBuffer> layout = _terrainBuffers!;
		byte[] fft = new byte[256];
		byte[] water = new byte[256];
		Vector2 info = _waterPlane is { } plane && plane.MaxX > plane.MinX && plane.MaxZ > plane.MinZ ? plane.InfoReciprocal : Vector2.Zero;
		_water.WriteShippedWaterBlocks((buffer, name, values) => Set(layout, buffer, buffer == "cbOceanFFT" ? fft : water, name, values), SceneSeconds, info);
		Span<byte> frameBlock = _terrainWaterConstants.Map<byte>(0, TerrainWaterBlockBytes * FrameCount).Slice((int)_frameIndex * TerrainWaterBlockBytes, TerrainWaterBlockBytes);
		fft.CopyTo(frameBlock);
		water.CopyTo(frameBlock[256..]);
		_terrainWaterConstants.Unmap(0, null);
		if (!_terrainWaterReported)
		{
			_terrainWaterReported = true;
			Console.WriteLine($"shipped  terrain: cbOceanFFT/cbWater routed from the water pass (cWaterInfoCoord {info.X:0.######}, {info.Y:0.######}; cWaveTime = scene seconds x {OceanFftConstants.WaveTimeScale})");
			if (_waterPlane is { } p && (p.MinX != 0f || p.MinZ != 0f))
			{
				Log.Omission("RO-WATER", "water.terrain.infoorigin", $"shipped terrain: the island's water-info block starts at ({p.MinX}, {p.MinZ}), but the shipped lookup is positionWS.xz * cWaterInfoCoord with no origin (functions_water.fxh:51), so the wet shore reads it shifted by that origin");
			}
			Log.Omission("RO-WATER", "water.terrain.causticsoffset", "shipped terrain: cbOceanFFT.cWaterInfoDebugMode is 0, as in the engine: its only writer is a debug command (0x141c4d494 in the command handler 0x141c46150, int argument -> [[0x1462bc658]+0x44]); cbWater.cWaterCausticsOffset is the engine scroll of sub_141daaf70");
		}
	}

	/// <summary>
	/// Writes the terrain table's water-pass views (cWaterInfoMap, the wave maps) and rewrites them whenever the water
	/// pass's resource at that slot changes, as the inland tables do. The FFT displacement is held as a null view until the
	/// chain has recorded once: before that it is in NON_PIXEL_SHADER_RESOURCE only, and the terrain pixel stage samples it.
	/// </summary>
	private void RefreshTerrainWaterTextures()
	{
		if (_terrainHeap == null || _terrainWaterTextures.Count == 0 || _water == null)
		{
			return;
		}
		// The ocean FFT chain is removed (the viewer ocean path is not the engine pass), so the terrain's
		// wave maps have no producer: fftReady stays false and TerrainWaterSource reports them NOT FOUND.
		bool fftReady = false;
		bool changed = !_terrainWaterTexturesWritten;
		foreach ((int _, string name, int waterSlot) in _terrainWaterTextures)
		{
			ID3D12Resource? now = TerrainWaterSource(name, waterSlot, fftReady);
			if (!_terrainWaterWritten.TryGetValue(name, out ID3D12Resource? written) || !ReferenceEquals(written, now))
			{
				changed = true;
			}
		}
		if (!changed)
		{
			return;
		}
		if (_terrainWaterTexturesWritten)
		{
			Console.WriteLine("shipped  terrain: a water-pass view changed resource since the terrain table was written; rewriting the terrain water views");
		}
		_terrainWaterTexturesWritten = true;
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle cpu = _terrainHeap.GetCPUDescriptorHandleForHeapStart();
		int nodeTable = ShippedGlobalSlots * FrameCount;
		List<string> bound = [], unbound = [];
		foreach ((int slot, string name, int waterSlot) in _terrainWaterTextures)
		{
			ID3D12Resource? now = TerrainWaterSource(name, waterSlot, fftReady);
			_terrainWaterWritten[name] = now;
			bool written = WriteWaterView(slot);
			int register = slot - nodeTable;
			if (register < TerrainNodeTableSlots)
			{
				foreach (int tintTable in _tintLevelTables.Values)
				{
					WriteWaterView(tintTable + register);
				}
			}
			if (written && now is not null)
			{
				bound.Add($"{name} <- water slot {waterSlot} {now.Description.Width}x{now.Description.Height}");
				continue;
			}
			unbound.Add(now == null && !fftReady ? $"{name} (FFT not recorded yet)" : $"{name} (water slot {waterSlot} holds no view)");

			bool WriteWaterView(int destination)
			{
				CpuDescriptorHandle handle = Handle(cpu, increment, destination);
				if (now != null && _water.RecreateSrv(waterSlot, handle))
				{
					return true;
				}
				WriteNullTexture2DSrv(handle);
				return false;
			}
		}
		Console.WriteLine($"shipped  terrain: water views {string.Join(", ", bound)}{(unbound.Count > 0 ? "; null: " + string.Join(", ", unbound) : "")}");
	}

	/// <summary>
	/// Diagnostic (<c>ISLAND_SHIPPED_DIAG=oceanflow</c>): reads back the resource the water pass holds at
	/// <see cref="WaterPass.FlowSrvSlot"/> (heap 166 = t44 of the ocean table, Water.hlsl <c>waterFlowTex</c>) and compares
	/// it byte for byte with the island's shipped <c>WaterFlow</c> grid, so the upload -> SRV -> register chain is proven
	/// on the GPU copy rather than on the upload call.
	/// </summary>
	internal void DumpOceanFlowMap()
	{
		if (!ShippedDiag("oceanflow") || _water?.ViewResource(WaterPass.FlowSrvSlot) is not { } flow)
		{
			return;
		}
		var grid = _terrain?.WaterFlow;
		byte[] bytes = ReadBackSubresource(flow, 0, ResourceStates.AllShaderResource, out uint pitch);
		int width = (int)flow.Description.Width, height = (int)flow.Description.Height, same = 0, directed = 0;
		for (int y = 0; y < height; y++)
		{
			for (int x = 0; x < width; x++)
			{
				int o = (int)(y * pitch) + (x * 4);
				if (Math.Abs(bytes[o] - 127) > 2 || Math.Abs(bytes[o + 1] - 127) > 2)
				{
					directed++;
				}
				if (grid != null && grid.Width == width && grid.Height == height && bytes.AsSpan(o, 4).SequenceEqual(grid.Data.AsSpan(((y * width) + x) * 4, 4)))
				{
					same++;
				}
			}
		}
		Console.WriteLine($"DIAG     ocean flow: water slot {WaterPass.FlowSrvSlot} (t44) holds {flow.Name ?? "(unnamed)"} {width}x{height} {flow.Description.Format}; {same:N0} of {width * height:N0} texel(s) equal the shipped WaterFlow grid ({(grid == null ? "no grid" : $"{grid.Width}x{grid.Height}")}); {directed:N0} carry a direction (|rg-127| > 2)");
	}

	private ID3D12Resource? TerrainWaterSource(string name, int waterSlot, bool fftReady) =>
		!fftReady && name is "cLargeWaveDisplacementMap" or "cLargeWaveGradientMap" or "cSmallWaveGradientMap" ? null : _water!.ViewResource(waterSlot);

	/// <summary>The shading pass's pixel textures in space 0 by register (reflected), so each effect's table is bound by name.</summary>
	private readonly SortedDictionary<int, string> _terrainPixelTextures = [];

	/// <summary>The shipped terrain draw variant and its defines (global + local), for the Object Info terrain click.</summary>
	private string? _terrainDrawVariantPath;
	private HashSet<string> _terrainDrawDefines = new(StringComparer.Ordinal);

	/// <summary>What the terrain table writer put at each reflected pixel texture (for the Object Info terrain click).</summary>
	private readonly List<(int Register, string Name, Func<ID3D12Resource?> Resource, string Rule)> _terrainSlotRecord = [];

	/// <summary>The island's vegetate mask, built at load (Environment/IrrigationVegetateMask); null when the island has none.</summary>
	internal static IrrigationVegetateMask.Result? VegetateMask { get; set; }

	private ID3D12Resource? _terrainVegetateMask;

	private ID3D12Resource UploadR8(byte[] pixels, int width, int height)
	{
		ResourceDescription description = ResourceDescription.Texture2D(Format.R8_UNorm, (uint)width, (uint)height, 1, 1);
		ID3D12Resource texture = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None, description, ResourceStates.CopyDest, null);
		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[1];
		uint[] rows = new uint[1];
		ulong[] rowSizes = new ulong[1];
		_device.GetCopyableFootprints(description, 0, 1, 0, footprints, rows, rowSizes, out ulong totalBytes);
		ID3D12Resource upload = CreateTransferBuffer(totalBytes);
		Span<byte> mapped = upload.Map<byte>(0, (int)totalBytes);
		uint rowPitch = footprints[0].Footprint.RowPitch;
		for (int y = 0; y < height; y++)
		{
			pixels.AsSpan(y * width, width).CopyTo(mapped.Slice((int)(y * rowPitch), width));
		}
		upload.Unmap(0, null);
		SubmitCopy(list =>
		{
			list.CopyTextureRegion(new TextureCopyLocation(texture, 0), 0, 0, 0, new TextureCopyLocation(upload, footprints[0]), null);
			list.ResourceBarrierTransition(texture, ResourceStates.CopyDest, ResourceStates.AllShaderResource);
		});
		return texture;
	}

	private ShippedTerrainPass CreateTerrainPass(FxoDocument document, FxoEffectFile effect, string techniqueName, Format[] targets, Dictionary<string, DxbcShader.ConstantBuffer> buffers, Format? depthFormat = null, int? samples = null, string? rootTechnique = null)
	{
		FxoPass pass = document.Techniques.First(item => item.Name == techniqueName).Passes[0];
		// The root layout: the technique's own, or another technique that declares the same RootSignature template.
		FxoTechnique technique = document.Techniques.First(item => item.Name == (rootTechnique ?? techniqueName));
		ID3D12RootSignature root = _device.CreateRootSignature(ShippedPipelines.RootSignature(document, technique));
		// Slot 0 = the technique's first StateBlockName (sbTerrain / sbTerrainNormalsDepth); the .fxo can list a second
		// block for mirrored chunks (sbTerrainReflectionCW). ISLAND_SHIPPED_DIAG=terraincw selects slot 1 for the A/B.
		int stateSlot = ShippedDiag("terraincw") && pass.StateBlocks.Count > 1 ? 1 : 0;
		GraphicsPipelineStateDescription description = ShippedPipelines.Pipeline(document, effect, pass, stateSlot, root, ShippedPipelines.InputLayout("C4u_C4c_C4c"), targets, depthFormat ?? FrameDepthFormat, samples ?? _msaaSamples);
		if (ShippedDiag("terrainnoeq") && targets.Length > 0)
		{
			// Diagnostic only: shade without the pre-pass, depth LESS_EQUAL with write.
			DepthStencilDescription depth = description.DepthStencilState;
			depth.DepthFunc = ComparisonFunction.LessEqual;
			depth.DepthWriteMask = DepthWriteMask.All;
			description.DepthStencilState = depth;
		}
		ShippedPipelines.PipelineState applied = ShippedPipelines.ApplyStates(document.RenderStates[pass.StateBlocks[stateSlot]]);
		Console.WriteLine($"shipped  terrain {techniqueName} state blocks [{string.Join(",", pass.StateBlocks)}] slot {stateSlot} = {pass.StateBlocks[stateSlot]}: {applied}; targets [{string.Join(",", targets)}] depth {depthFormat ?? FrameDepthFormat} samples {samples ?? _msaaSamples}");
		ID3D12PipelineState pipeline = _device.CreateGraphicsPipelineState(description);
		foreach (string stage in new[] { pass.VertexShader, pass.PixelShader })
		{
			(IReadOnlyList<DxbcShader.ConstantBuffer> stageBuffers, IReadOnlyList<DxbcShader.Binding> bindings) = DxbcShader.ReadBindings(effect.Find(stage)!.Dxbc);
			foreach (DxbcShader.ConstantBuffer buffer in stageBuffers)
			{
				buffers.TryAdd(buffer.Name, buffer);
			}
			foreach (DxbcShader.Binding binding in bindings.Where(binding => binding.Kind == "cbuffer" && binding.Space == 0))
			{
				_terrainCbRegisters.TryAdd(binding.Name, binding.BindPoint);
			}
			if (stage == pass.PixelShader && targets.Length > 0)
			{
				foreach (DxbcShader.Binding binding in bindings.Where(binding => binding.Kind == "texture" && binding.Space == 0))
				{
					_terrainPixelTextures[binding.BindPoint] = binding.Name;
				}
			}
		}
		int global = -1, renderParams = -1, node = -1, perContext = -1, clusters = -1, nodeTextures = -1, bakedTextures = -1, water = -1;
		for (int i = 0; i < technique.Parameters.Count; i++)
		{
			FxoRootParameter parameter = technique.Parameters[i];
			uint register = Field(parameter, "Register"), space = Field(parameter, "Space");
			switch (parameter.Type)
			{
				case 0 when parameter.Ranges.Any(range => range.Space == 1):
					global = i;
					break;
				case 0 when parameter.Ranges.Count > 0 && parameter.Ranges[0].Type == 2:
					water = i;
					_terrainWaterBaseRegister = (int)parameter.Ranges[0].BaseRegister;
					break;
				case 0 when parameter.Ranges.Count > 0 && parameter.Ranges[0].BaseRegister == 0:
					nodeTextures = i;
					break;
				case 0 when parameter.Ranges.Count > 0:
					bakedTextures = i;
					break;
				case 2 when space == 3 && register == 0:
					renderParams = i;
					break;
				case 2 when space == 3 && register == 1:
					node = i;
					break;
				case 2:
					perContext = i;
					break;
				case 3:
					clusters = i;
					break;
			}
		}
		if (targets.Length > 0)
		{
			Console.WriteLine($"shipped  terrain {techniqueName} pixel shader {pass.PixelShader} binds (RDEF, space 0): {string.Join(", ", _terrainPixelTextures.Select(pair => $"t{pair.Key} {pair.Value}"))}");
		}
		Console.WriteLine($"shipped  terrain {techniqueName}: root params {technique.Parameters.Count} = global {global}, cbTerrainRenderParams {renderParams}, cbTerrainNode {node}, cbPerContext {perContext}, clusters {clusters}, node textures {nodeTextures}, baked textures {bakedTextures}, water constants {water}; {string.Join(" | ", technique.Parameters.Select(p => $"type {p.Type} vis {p.Visibility} {string.Join(",", p.Raw.Where(kv => kv.Key is "Register" or "Space").Select(kv => kv.Key + "=" + kv.Value[0]))} {string.Join(",", p.Ranges.Select(r => $"r{r.Type}:{r.BaseRegister}+{r.Count}@{r.Space}"))}"))}");
		return new ShippedTerrainPass
		{
			Root = root, Pipeline = pipeline, Global = global, RenderParams = renderParams, Node = node,
			PerContext = perContext, Clusters = clusters, NodeTextures = nodeTextures, BakedTextures = bakedTextures, WaterConstants = water,
			BakedTextureCount = bakedTextures >= 0 ? technique.Parameters[bakedTextures].Ranges.Sum(range => (int)range.Count) : 0,
			StencilRef = applied.StencilRef,
		};

		static uint Field(FxoRootParameter parameter, string name)
		{
			if (!parameter.Raw.TryGetValue(name, out byte[]? raw))
			{
				return 0;
			}
			uint value = 0;
			for (int b = 0; b < raw.Length && b < 4; b++)
			{
				value |= (uint)raw[b] << (8 * b);
			}
			return value;
		}
	}

	private static float SetFloat(string setText, string name) =>
		Regex.Match(setText, $@"<{name}>([^<]+)</") is { Success: true } match && float.TryParse(match.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float value) ? value : 0f;

	/// <summary>The island's node normal map: (n.x, n.z, n.y) * 0.5 + 0.5, the inverse of UnpackTerrainNodeNormalMap (functions_terrain.fxh:589-592).</summary>
	private ID3D12Resource? BuildIslandNodeNormal(TerrainMesh terrain)
	{
		TerrainNormalField field = new(null, terrain.HeightPages);
		if (terrain.HeightPages is not { } pages || pages.FinestPageInterior <= 0 || pages.FinestPageSpan <= 0f)
		{
			Console.WriteLine("NOT FOUND  shipped terrain: no decoded height page, so cNodeNormalMap has no source; the node normal is not bound");
			return null;
		}
		float density = pages.FinestPageInterior / pages.FinestPageSpan;
		int width = (int)MathF.Ceiling(terrain.GridWorldX * density);
		int height = (int)MathF.Ceiling(terrain.GridWorldZ * density);
		// Device limit, not game data: D3D12_REQ_TEXTURE2D_U_OR_V_DIMENSION. Rejected, never resampled.
		const int D3D12MaxTextureEdge = 16384;
		if (width > D3D12MaxTextureEdge || height > D3D12MaxTextureEdge)
		{
			Console.WriteLine($"RenderOmission  shipped terrain: the island node normal map would be {width}x{height} at the page density {density:0.##} texel/WS, over the D3D12 limit {D3D12MaxTextureEdge}; the engine streams it per node, which the viewer does not, so it is not bound");
			return null;
		}
		byte[] rgba = new byte[width * height * 4];
		int missing = 0;
		Parallel.For(0, height, z =>
		{
			int localMissing = 0;
			for (int x = 0; x < width; x++)
			{
				int o = ((z * width) + x) * 4;
				if (!field.TryNormal((x + 0.5f) / density, (z + 0.5f) / density, out Vector3 n))
				{
					// No shipped height there (open sea): the neutral up normal, counted below.
					n = Vector3.UnitY;
					localMissing++;
				}
				rgba[o] = (byte)Math.Clamp((int)MathF.Round(((n.X * 0.5f) + 0.5f) * 255f), 0, 255);
				rgba[o + 1] = (byte)Math.Clamp((int)MathF.Round(((n.Z * 0.5f) + 0.5f) * 255f), 0, 255);
				rgba[o + 2] = (byte)Math.Clamp((int)MathF.Round(((n.Y * 0.5f) + 0.5f) * 255f), 0, 255);
				rgba[o + 3] = 255;
			}
			Interlocked.Add(ref missing, localMissing);
		});
		Console.WriteLine($"shipped  terrain node normal: {width}x{height} at {density:0.##} texel/WS from the shipped height pages (csComputeNormalMap kernel); {missing:N0} texel(s) outside every page hold the up normal");
		ID3D12Resource texture = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None, ResourceDescription.Texture2D(Format.R8G8B8A8_UNorm, (uint)width, (uint)height, 1, 1), ResourceStates.CopyDest, null);
		PlacedSubresourceFootPrint[] footprint = new PlacedSubresourceFootPrint[1];
		_device.GetCopyableFootprints(texture.Description, 0, 1, 0, footprint, new uint[1], new ulong[1], out ulong total);
		ID3D12Resource upload = CreateTransferBuffer(total);
		Span<byte> mapped = upload.Map<byte>(0, (int)total);
		for (int z = 0; z < height; z++)
		{
			rgba.AsSpan(z * width * 4, width * 4).CopyTo(mapped.Slice((int)footprint[0].Offset + (z * (int)footprint[0].Footprint.RowPitch), width * 4));
		}
		upload.Unmap(0, null);
		SubmitCopy(list =>
		{
			list.CopyTextureRegion(new TextureCopyLocation(texture, 0), 0, 0, 0, new TextureCopyLocation(upload, footprint[0]), null);
			list.ResourceBarrierTransition(texture, ResourceStates.CopyDest, ResourceStates.AllShaderResource);
		});
		return texture;
	}

	/// <summary>The opaque terrain: depth pre-pass, then shading with depth EQUAL, one draw per baked node.</summary>
	private void DrawShippedTerrain(float aspect, Matrix4x4 viewProjection, CpuDescriptorHandle rtv, CpuDescriptorHandle dsv)
	{
		if (!ShippedTerrainActive || _terrainHeap == null || _terrainNodeConstants == null || _terrainRenderParams == null)
		{
			return;
		}
		int count = PrepareShippedTerrainFrame(aspect, viewProjection);
		int frameBase = (int)_frameIndex * _terrainNodeCapacity * TerrainNodeConstantBytes;

		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		GpuDescriptorHandle heap = _terrainHeap.GetGPUDescriptorHandleForHeapStart();
		ulong contextAddress = _shippedFrameConstants!.GPUVirtualAddress + (ulong)(((int)_frameIndex * _shippedFrameBytes) + 2816);
		_commandList.SetDescriptorHeaps(_terrainHeap);
		_commandList.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleList);
		int drawn = 0;
		foreach ((ShippedTerrainPass pass, bool depthOnly) in new[] { (_terrainDepthPass!, true), (_terrainShadePass!, false) })
		{
			if (depthOnly && ShippedDiag("terrainnoeq"))
			{
				continue;
			}
			if (depthOnly)
			{
				_commandList.OMSetRenderTargets(Array.Empty<CpuDescriptorHandle>(), dsv);
			}
			else
			{
				// Z pre-pass sub-pass CutOut follows Terrain (0x141c389b0); sbTerrain's ZFunc EQUAL then skips the cleared depth
				// (terrain.fxh:1990). The cutout draws bind their own heap and root, so the terrain heap is set again.
				if (DrawCutoutVolumes(aspect, viewProjection, dsv))
				{
					_commandList.SetDescriptorHeaps(_terrainHeap);
					_commandList.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleList);
				}
				_commandList.OMSetRenderTargets(rtv, dsv);
			}
			drawn += DrawTerrainPassNodes(pass, Offset(heap, increment, (int)_frameIndex * ShippedGlobalSlots), contextAddress, count, frameBase);
		}
		RestoreViewerRoot();
		double now = _overlayClock.Elapsed.TotalSeconds;
		if (now - _terrainLogTime >= 2.0)
		{
			_terrainLogTime = now;
			Console.WriteLine($"shipped  terrain {_terrainEffect}: {count} baked node(s) drawn twice (TerrainNormalsDepth + TerrainDefault), {_liveBakeUnmatched} selected node(s) without a chunk not drawn");
		}
	}

	private long _terrainPreparedFor = -1;

	/// <summary>
	/// Once per frame, whichever terrain technique draws first (the reflection runs before the scene): the shared
	/// frame blocks, the global tables, this frame's node constants and the water blocks. Returns the node count.
	/// </summary>
	private int PrepareShippedTerrainFrame(float aspect, Matrix4x4 viewProjection)
	{
		int count = Math.Min(_liveBakeVisible.Count, _terrainNodeCapacity);
		if (_terrainPreparedFor == _shippedFrameSerial)
		{
			return count;
		}
		_terrainPreparedFor = _shippedFrameSerial;
		WriteShippedFrameOnce(aspect, viewProjection);
		if (!_terrainGlobalsWritten)
		{
			_terrainGlobalsWritten = true;
			WriteShippedGlobalTables(_terrainHeap!.GetCPUDescriptorHandleForHeapStart(), ShippedGlobalSlots * FrameCount, terrain: true);
		}
		Span<byte> constants = _terrainNodeConstants!.Map<byte>(0, _terrainNodeCapacity * TerrainNodeConstantBytes * FrameCount);
		int frameBase = (int)_frameIndex * _terrainNodeCapacity * TerrainNodeConstantBytes;
		IReadOnlyDictionary<string, DxbcShader.ConstantBuffer> layout = _terrainBuffers!;
		for (int n = 0; n < count; n++)
		{
			(TerrainNodeSelection.Node node, int slot) = _liveBakeVisible[n];
			Span<byte> block = constants.Slice(frameBase + (n * TerrainNodeConstantBytes), TerrainNodeConstantBytes);
			block.Clear();
			// xy = the chunk's mirror-patch bytes (int8)chunk+0x08/+0x09, zw = flip (READER-CBTERRAINNODE.md): the viewer has no
			// mirrored patches, so offset 0 and flip 1 (ApplyIslandMirroring, terrain.fxh:158-180, then leaves the position alone).
			Set(layout, "cbTerrainNode", block, "cTrnChunkOffsetFlip", 0f, 0f, 1f, 1f);
			// The whole island texture: offset 0, size factor 1 (GetNodePageTexCoord).
			Set(layout, "cbTerrainNode", block, "cTrnNormalPageParams", 0f, 0f, 1f);
			// Streamed tint on (w = 1) when the island's tint pages were composited; else the old global path (w = 0, cTerrainTintTex).
			Set(layout, "cbTerrainNode", block, "cTrnTintPageParams", 0f, 0f, 1f, _tintTexture != null ? 1f : 0f);
			// DrawTerrainNode 0x141de5339..0x141de537e: (node+0x2c >> 22 & 0xf) | (island+0xe4 UsingSplitImageHeightMaps != 0) << 4.
			SetTerrainUInt(layout, block, "cTrnChunkLevelParams", (uint)(node.Level & 0xf) | (_terrain?.UsingSplitImageHeightMaps == true ? 0x10u : 0u));
			SetTerrainUInt(layout, block, "cTrnBakedTexArrayIndex", (uint)slot);
		}
		_terrainNodeConstants.Unmap(0, null);
		WriteTerrainWaterBlocks();
		RefreshTerrainWaterTextures();
		return count;
	}

	/// <summary>
	/// Binds one shipped terrain technique's root parameters and draws this frame's visible nodes with it.
	/// <paramref name="subset"/> is a list of indices into the same visible-node list (the reflection draws
	/// the nodes its mirrored box test keeps); null draws all of them.
	/// </summary>
	private int DrawTerrainPassNodes(ShippedTerrainPass pass, GpuDescriptorHandle globalTable, ulong contextAddress, int count, int frameBase, IReadOnlyList<int>? subset = null)
	{
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		GpuDescriptorHandle heap = _terrainHeap!.GetGPUDescriptorHandleForHeapStart();
		int tables = ShippedGlobalSlots * FrameCount;
		int drawn = 0;
		_commandList.SetGraphicsRootSignature(pass.Root);
		_commandList.SetPipelineState(pass.Pipeline);
		if (pass.StencilRef is uint stencilRef)
		{
			// sbTerrain: NOT_EQUAL ref 0x10 mask 0x10 (shipped block key 0x15/0x16) - skips pixels marked NO_TERRAIN_SHADING.
			_commandList.OMSetStencilRef(stencilRef);
		}
		if (pass.Global >= 0)
		{
			_commandList.SetGraphicsRootDescriptorTable((uint)pass.Global, globalTable);
		}
		if (pass.RenderParams >= 0)
		{
			_commandList.SetGraphicsRootConstantBufferView((uint)pass.RenderParams, _terrainRenderParams!.GPUVirtualAddress);
		}
		if (pass.PerContext >= 0)
		{
			_commandList.SetGraphicsRootConstantBufferView((uint)pass.PerContext, contextAddress);
		}
		if (pass.Clusters >= 0)
		{
			_commandList.SetGraphicsRootShaderResourceView((uint)pass.Clusters, _emptyLightClusters!.GPUVirtualAddress);
		}
		if (pass.NodeTextures >= 0)
		{
			_commandList.SetGraphicsRootDescriptorTable((uint)pass.NodeTextures, Offset(heap, increment, tables));
		}
		if (pass.BakedTextures >= 0)
		{
			_commandList.SetGraphicsRootDescriptorTable((uint)pass.BakedTextures, Offset(heap, increment, tables + TerrainNodeTableSlots));
		}
		if (pass.WaterConstants >= 0)
		{
			_commandList.SetGraphicsRootDescriptorTable((uint)pass.WaterConstants, Offset(heap, increment, tables + TerrainNodeTableSlots + _terrainBakedTableSlots + ((int)_frameIndex * TerrainWaterTableSlots)));
		}
		int draws = subset?.Count ?? count;
		int boundNodeTable = tables;
		for (int i = 0; i < draws; i++)
		{
			int n = subset?[i] ?? i;
			var chunk = _liveBakeChunks[ChunkKey(_liveBakeVisible[n].Node)];
			if (pass.NodeTextures >= 0 && NodeTextureTable(_liveBakeVisible[n].Node.Level, tables) is int nodeTable && nodeTable != boundNodeTable)
			{
				// sub_141de4da0 binds the node's own tint page (+0xa0); the node's engine tint level selects the atlas table.
				_commandList.SetGraphicsRootDescriptorTable((uint)pass.NodeTextures, Offset(heap, increment, nodeTable));
				boundNodeTable = nodeTable;
			}
			if (pass.Node >= 0)
			{
				_commandList.SetGraphicsRootConstantBufferView((uint)pass.Node, _terrainNodeConstants!.GPUVirtualAddress + (ulong)(frameBase + (n * TerrainNodeConstantBytes)));
			}
			_commandList.IASetVertexBuffers(0, new VertexBufferView(chunk.Vertices.GPUVirtualAddress, chunk.VertexBytes, (uint)IslandEditor.Core.Data.NuggetVertexCodec.Stride));
			_commandList.IASetIndexBuffer(chunk.Indices.GPUVirtualAddress, chunk.IndexCount * 2, Format.R16_UInt);
			FrameStats.CountIndexedDraw(chunk.IndexCount, 1);
		_commandList.DrawIndexedInstanced(chunk.IndexCount, 1, 0, 0, 0);
			drawn++;
		}
		return drawn;
	}

	private static void SetTerrainUInt(IReadOnlyDictionary<string, DxbcShader.ConstantBuffer> buffers, Span<byte> block, string name, uint value)
	{
		if (buffers.TryGetValue("cbTerrainNode", out DxbcShader.ConstantBuffer? layout) && layout.Variables?.FirstOrDefault(item => item.Name == name) is { } variable)
		{
			System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(block[variable.Offset..], value);
		}
	}

	/// <summary>The viewer's own root state, as the opaque phase set it before the first draw.</summary>
	private void RestoreViewerRoot()
	{
		_commandList.SetGraphicsRootSignature(_rootSignature);
		_commandList.SetDescriptorHeaps(_srvHeap);
		_commandList.SetGraphicsRootDescriptorTable(1, _srvHeap.GetGPUDescriptorHandleForHeapStart());
		if (_scatteringBuffer != null)
		{
			_commandList.SetGraphicsRootConstantBufferView(2, UploadScattering());
		}
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		GpuDescriptorHandle tintCbv = _srvHeap.GetGPUDescriptorHandleForHeapStart();
		tintCbv.Ptr += (ulong)(increment * 23u);
		_commandList.SetGraphicsRootDescriptorTable(3, tintCbv);
	}

	private void DisposeShippedTerrainDraw()
	{
		DisposeShippedTerrainShadow();
		foreach (ShippedTerrainPass? pass in new[] { _terrainDepthPass, _terrainShadePass })
		{
			pass?.Pipeline.Dispose();
			pass?.Root.Dispose();
		}
		_terrainHeap?.Dispose();
		foreach (ID3D12Resource levelTexture in _tintLevelTextures.Values)
		{
			levelTexture.Dispose();
		}
		_tintLevelTextures.Clear();
		_terrainRenderParams?.Dispose();
		_terrainNodeConstants?.Dispose();
		_terrainNodeNormal?.Dispose();
		_terrainSubSurface?.Dispose();
		_terrainVegetate?.Dispose();
		_terrainVegetateMask?.Dispose();
		_terrainWaterConstants?.Dispose();
	}

	private readonly SortedDictionary<int, ID3D12Resource> _tintLevelTextures = [];
	private readonly Dictionary<int, int> _tintLevelTables = [];
	private int _terrainTintLevelBase;
	private int[] _tintNodeLevel = [];

	/// <summary>Uploads every coarser tint level atlas once (single mip, as the default atlas) and maps node levels to them.</summary>
	private void UploadTintLevelTextures(TerrainMesh terrain)
	{
		if (_tintLevelTextures.Count > 0 || terrain.TintLevelAtlases.Count == 0 || _tintTexture == null)
		{
			return;
		}
		foreach ((int level, TintAtlas atlas) in terrain.TintLevelAtlases)
		{
			_tintLevelTextures[level] = UploadRgbaSingleMip(atlas.Rgba, atlas.Width, atlas.Height, $"tint level {level} atlas");
		}
		int gridWidth = (int)MathF.Round(terrain.GridWorldX / terrain.UnitScale), gridHeight = (int)MathF.Round(terrain.GridWorldZ / terrain.UnitScale);
		_tintNodeLevel = [.. Enumerable.Range(0, 16).Select(level => EngineTintPageLevel.ForNode(level, gridWidth, gridHeight, terrain.NodeSize, terrain.TintPageSize))];
	}

	/// <summary>Copies the node table once per tint level and points its cNodeTintMap at that level's atlas.</summary>
	private void WriteTintLevelTables(CpuDescriptorHandle cpu, uint increment, CpuDescriptorHandle stagedNodeTable)
	{
		_tintLevelTables.Clear();
		int tintRegister = _terrainPixelTextures.FirstOrDefault(pair => pair.Value == "cNodeTintMap").Key;
		if (_tintLevelTextures.Count == 0 || !_terrainPixelTextures.ContainsValue("cNodeTintMap") || tintRegister >= TerrainNodeTableSlots)
		{
			return;
		}
		int index = 0;
		foreach ((int level, ID3D12Resource texture) in _tintLevelTextures)
		{
			int table = _terrainTintLevelBase + (index++ * TerrainNodeTableSlots);
			_device.CopyDescriptorsSimple((uint)TerrainNodeTableSlots, Handle(cpu, increment, table), stagedNodeTable,
				DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
			ShippedSrv(Handle(cpu, increment, table + tintRegister), texture);
			_tintLevelTables[level] = table;
		}
		Console.WriteLine($"shipped  terrain: cNodeTintMap per engine tint level (sub_141dcfe00): node level -> table " +
			string.Join(", ", _tintNodeLevel.Select((tintLevel, nodeLevel) => $"L{nodeLevel}->{(_tintLevelTables.ContainsKey(tintLevel) ? $"tint {tintLevel}" : "default")}")));
	}

	/// <summary>The node texture table for a node of <paramref name="nodeLevel"/>: its engine tint level's table, else the default one.</summary>
	private int NodeTextureTable(int nodeLevel, int tables) =>
		nodeLevel >= 0 && nodeLevel < _tintNodeLevel.Length && _tintLevelTables.TryGetValue(_tintNodeLevel[nodeLevel], out int table) ? table : tables;

	private ID3D12Resource UploadRgbaSingleMip(byte[] rgba, int width, int height, string name)
	{
		ResourceDescription description = ResourceDescription.Texture2D(Format.R8G8B8A8_UNorm, (uint)width, (uint)height, 1, 1);
		ID3D12Resource texture = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None, description, ResourceStates.CopyDest, null);
		texture.Name = name;
		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[1];
		uint[] rows = new uint[1];
		ulong[] rowSizes = new ulong[1];
		_device.GetCopyableFootprints(description, 0, 1, 0, footprints, rows, rowSizes, out ulong totalBytes);
		ID3D12Resource upload = CreateTransferBuffer(totalBytes);
		Span<byte> mapped = upload.Map<byte>(0, (int)totalBytes);
		uint rowPitch = footprints[0].Footprint.RowPitch;
		for (int y = 0; y < height; y++)
		{
			rgba.AsSpan(y * width * 4, width * 4).CopyTo(mapped.Slice((int)(y * rowPitch), width * 4));
		}
		upload.Unmap(0, null);
		SubmitCopy(list =>
		{
			list.CopyTextureRegion(new TextureCopyLocation(texture, 0), 0, 0, 0, new TextureCopyLocation(upload, footprints[0]), null);
			list.ResourceBarrierTransition(texture, ResourceStates.CopyDest, ResourceStates.AllShaderResource);
		});
		return texture;
	}
}
