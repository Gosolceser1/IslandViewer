using System.Numerics;
using System.Security.Cryptography;
using IslandEditor.Core.Games;
using IslandEditor.Core.Logging;
using IslandEditor.Formats.Effects;
using IslandEditor.Viewer.Passes;
using Vortice.Direct3D12;
using Vortice.DXGI;
using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>
/// Anno 1800's open sea, drawn with the shipped <c>water_ocean.fx</c> bytecode as <c>sub_141d1a460</c> draws it: every leaf
/// patch's inner strip with technique 0 <c>WaterFFT_TriStrip</c> (state block <c>sbWaterFFT</c>: no CullMode, so the
/// default back-face cull), then every leaf's stitched edge list with technique 1 <c>WaterFFT_TriList</c>
/// (<c>sbWaterFFTNoCull</c>); both <c>vsWaterFFT</c>/<c>psWaterFFT</c>. Seen from below, only the edge lists are drawn.
///
/// <para><b>Variant</b>: the engine loads the effect in <c>sub_141daa620</c> with the local defines
/// <c>PHYSICAL_WAVES_ENABLED</c> (string 0x145200b78, loaded at 0x141daa9ef) and <c>FFT_GRADIENTS_THREAD_GROUPS=16</c>
/// (0x141daa9a4); the file is found among the shipped variants whose globals pass <see cref="ShippedGlobalsMatch"/>.</para>
///
/// <para><b>Grid</b>: <c>sub_141ec29b0</c> rebuilds a <c>(cells+1)^2</c> vertex buffer of <c>float2</c> grid indices;
/// <c>cells</c> is the Water quality setting <c>settings+0xfc</c> (<see cref="WaterQuality.GridCells"/>); the index sets are
/// <c>sub_141ec29b0</c>'s (strip + stitched edge list per set). The coverage is the engine's root ocean patch
/// (<c>sub_141ec4e80</c>: nextPow2(far / 16 m) x 16 m around the eye snapped to 16 m), split by the engine's screen-error
/// quadtree (<c>sub_141ec7a50</c>, Dx12Viewer.EngineOceanPatches.cs) into leaf patches drawn one call each; the per-patch
/// cull is NOT reproduced (visually equivalent: it only drops land-covered or off-view patches). Both are printed.</para>
///
/// <para><b>Inputs</b>: every register is bound by the name the compiled shader reflects. A map with no producer in
/// this build is a registered 1x1 neutral (<c>RO-PLACEHOLDER-BOUND</c>) and one <c>NOT FOUND</c> line.</para>
/// </summary>
public sealed partial class Dx12Viewer
{
	/// <summary>Technique 1 of <c>sub_141d1aa10</c>: the stitched edge lists, CullMode NONE (sbWaterFFTNoCull).</summary>
	private const string EngineOceanTechnique = "WaterFFT_TriList";

	/// <summary>Technique 0 of <c>sub_141d1aa10</c>: the inner strips, sbWaterFFT (default back-face cull).</summary>
	private const string EngineOceanStripTechnique = "WaterFFT_TriStrip";

	/// <summary>The strip technique's pipeline; it shares <see cref="_oceanPass"/>'s root (same vsWaterFFT/psWaterFFT).</summary>
	private ID3D12PipelineState? _oceanStripPipeline;

	// cbOceanFFT at +0, cbWater at +256 of each frame's 512 bytes (a CBV is 256-aligned).
	private const int EngineOceanWaterBlockBytes = 512;
	// cbOceanFFTPerCall is 160 bytes (RDEF); a root CBV address must be 256-aligned.
	private const int EngineOceanPerCallBytes = 256;

	private InlandPass? _oceanPass;
	private ID3D12DescriptorHeap? _oceanHeap;
	private ID3D12Resource? _oceanVertices;
	private ID3D12Resource? _oceanIndices;
	private ID3D12Resource? _oceanWaterBlocks;
	private ID3D12Resource? _oceanPerCall;
	private ID3D12Resource? _oceanPerlin;
	private Dictionary<string, DxbcShader.ConstantBuffer>? _oceanBuffers;
	private readonly Dictionary<string, ID3D12Resource> _oceanNeutrals = new(StringComparer.Ordinal);

	/// <summary>The engine's null Texture2D view for cUnderwaterHeightMap (<see cref="EngineNullTexture2DView"/>); null when unreadable.</summary>
	private (Format Format, ShaderResourceViewDimension Dimension, int Mapping)? _oceanUnderwaterNullView;
	private readonly Dictionary<string, (int Slot, ID3D12Resource? Resource)> _oceanSlotSources = new(StringComparer.Ordinal);
	private readonly HashSet<string> _oceanReported = new(StringComparer.Ordinal);
	private int _oceanCells;
	private int _oceanVertexCount;
	private int _oceanIndexCount;
	private int _oceanTableSlots;
	private bool _oceanTablesStale = true;
	private int _oceanTargetsVersion;
	private bool _oceanGlobalsWritten;
	/// <summary>The shadow map the space-1 global table was written with; null until the first write.</summary>
	private ID3D12Resource? _oceanShadowSource;
	/// <summary>Set once the per-frame constants/origin line has printed.</summary>
	private bool _oceanGridReported;
	private bool _oceanDrawReported;

	private bool EngineOceanActive => _oceanPass != null && _oceanHeap != null;

	/// <summary>Builds the pass once the water inputs exist (called from <see cref="CreateWater"/>).</summary>
	/// <summary>
	/// A shader path as the engine spells it: the UTF-16 literal at <paramref name="address"/> in Anno1800.exe, with the
	/// engine's '\' separators turned into the archive's '/'. Empty when unreadable (NF-ENGINE-CONSTANT is logged).
	/// </summary>
	internal static string EngineShaderPath(ulong address, string name) =>
		IslandEditor.Core.Games.EngineConstant.WideString(address, name)?.Replace('\\', '/') ?? "";

	/// <summary>
	/// The engine has one set of ocean FFT outputs that every water consumer samples (ocean, inland rivers/lakes, terrain
	/// coast, water effects: the same cLargeWaveDisplacementMap / cLargeWaveGradientMap / cSmallWaveGradientMap names in
	/// water_ocean.fx, water_inland_water.fx, terrain.fx and water_effects.fx). The ocean binds them directly; the other
	/// consumers read the water pass's slots 170-172, which held no view. Writing the ocean's outputs into those slots
	/// connects every consumer to the one producer.
	/// </summary>
	private void PublishOceanMapsToWaterSlots()
	{
		if (_water == null)
		{
			return;
		}
		foreach ((int slot, ID3D12Resource? map, string name) in new[]
		{
			(WaterPass.LargeWaveDisplacementSrvSlot, _oceanDisplacement, "cLargeWaveDisplacementMap"),
			(WaterPass.LargeWaveGradientSrvSlot, _oceanLargeGradient, "cLargeWaveGradientMap"),
			(WaterPass.SmallWaveGradientSrvSlot, _oceanSmallGradient, "cSmallWaveGradientMap"),
		})
		{
			if (map == null)
			{
				Console.WriteLine($"engine ocean: {name} has no producer in this run; water slot {slot} keeps no view");
				continue;
			}
			_water.WriteSrv(_srvHeap, slot, map, map.Description.Format, false, map.Description.MipLevels);
			Console.WriteLine($"engine ocean: {name} published to water slot {slot} ({map.Description.Width}x{map.Description.Height}, {map.Description.MipLevels} mip(s)) for the inland, terrain and water-effects passes");
		}
	}

	private void CreateEngineOcean()
	{
		if (_water == null)
		{
			return;
		}
		// The shipped ocean pass here is Anno 1800's water_ocean.fx chain (WaterFFT technique, FFT chain,
		// TMMU texture set). Anno 117's sea path is not reproduced by this build: the 117 install ships
		// data/shaders/fx/ocean_simulation.fx (PROVEN file, archive inventory 2026-11-30), and that this
		// effect is 117's sea is INFERRED - it is not traced in Anno117.exe. Running the 1800 pass over
		// 117 data crashed in WriteOceanConstants (WaterPass layout mismatch, 2026-11-30), so 117 gets no
		// ocean pass and the gap is reported instead of a wrong one.
		if (_renderPath.Game != GameId.Anno1800)
		{
			Log.NotFound("NF-OCEAN-117", "ocean.117", "engine ocean: not applied to Anno 117 data - the Anno 1800 water_ocean.fx chain needs the 1800 cbWater/cbOceanFFT layouts and crashed on a 117 session (WriteOceanConstants, 2026-11-30). The 117 install ships data/shaders/fx/ocean_simulation.fx; that it is 117's sea path is INFERRED (not traced in Anno117.exe), so 117 draws no sea through this build's ocean pass (APPROXIMATE/MISSING)");
			return;
		}
		if ((ShippedArchive ?? _shippedSource) is not { } source)
		{
			Log.NotFound("NF-OCEAN", "ocean.source", "engine ocean: not created - no archive data source; no sea is drawn");
			return;
		}
		// The engine's own path literal (u"data/shaders/fx/water_ocean.fx" at 0x145200b38), read from Anno1800.exe.
		string fx = EngineShaderPath(0x145200b38, "OceanEffectPath");
		if (fx.Length == 0 || !source.TryFind(fx, out _))
		{
			Log.NotFound("NF-OCEAN", "ocean.effect", $"engine ocean: the data source ships no {fx}; its compiled variants cannot be identified; no sea is drawn");
			return;
		}
		string hash2 = Convert.ToHexString(MD5.HashData(source.Read(fx)));
		FxoFamily family = FxoFamily.Load(hash2, source.Paths, source.Read, path => FxoDocument.Read(ReadVariant(path), GameProfiles.Anno1800.FileDb, path), ShippedTerrainDefines.IndexPath(hash2), globals => ShippedGlobalsMatch(globals, _msaaSamples));
		// The engine's local define set (sub_141daa620: 0x141daa9ef PHYSICAL_WAVES_ENABLED, 0x141daa9a4 FFT_GRADIENTS_THREAD_GROUPS = 16).
		string[] locals = ["PHYSICAL_WAVES_ENABLED", "FFT_GRADIENTS_THREAD_GROUPS=16"];
		// Each variant's locals also carry the effect's own fixed defines (CS_BLOCK_SIZE_X, PATCH_BLEND_*, ...), so the
		// variant is the one kept set that contains both engine defines; anything but exactly one is NOT FOUND.
		var matches = family.LocalSets.Where(set => locals.All(set.Locals.Contains)).ToArray();
		if (matches.Length != 1)
		{
			Log.NotFound("NF-OCEAN", "ocean.variant", $"engine ocean: {matches.Length} shipped water_ocean.fx variant(s) for this device's globals contain [{string.Join(";", locals)}] (need exactly 1); kept sets: {string.Join(" | ", family.LocalSets.Select(set => string.Join(";", set.Locals)))}; no sea is drawn");
			return;
		}
		string path = matches[0].Path;
		byte[] bytes = ReadVariant(path);
		FxoDocument document = FxoDocument.Read(bytes, GameProfiles.Anno1800.FileDb, path);
		FxoEffectFile effect = FxoEffect.Read(bytes);
		Console.WriteLine($"engine ocean: {Path.GetFileName(path)} locals={string.Join(";", document.LocalDefines)} (globals filtered for {_msaaSamples}x MSAA)");

		Dictionary<string, DxbcShader.ConstantBuffer> buffers = new(StringComparer.Ordinal);
		FxoTechnique? technique = document.Techniques.FirstOrDefault(item => item.Name == EngineOceanTechnique);
		if (technique == null || technique.Passes.Count == 0)
		{
			Log.NotFound("NF-OCEAN", "ocean.technique", $"engine ocean: {Path.GetFileName(path)} has no technique {EngineOceanTechnique}; no sea is drawn");
			return;
		}
		FxoPass pass = technique.Passes[0];
		InputElementDescription[] layout = ShippedPipelines.InputLayoutFromShader(document, pass);
		if (layout.Length == 0)
		{
			Log.NotFound("NF-OCEAN", "ocean.layout", $"engine ocean: {pass.VertexShader} declares no readable input signature; no sea is drawn");
			return;
		}
		ID3D12RootSignature root = _device.CreateRootSignature(ShippedPipelines.RootSignature(document, technique));
		ID3D12PipelineState pipeline = _device.CreateGraphicsPipelineState(ShippedPipelines.Pipeline(document, effect, pass, 0, root, layout, Format.R16G16B16A16_Float, FrameDepthFormat, _msaaSamples));
		ShippedPipelines.PipelineState state = ShippedPipelines.ApplyStates(document.RenderStates[pass.StateBlocks[0]]);
		Dictionary<(char, string, uint, uint), string> names = [];
		foreach ((char stage, string entry) in new[] { ('v', pass.VertexShader), ('p', pass.PixelShader) })
		{
			if (string.IsNullOrEmpty(entry) || effect.Find(entry)?.Dxbc is not { } dxbc)
			{
				continue;
			}
			(IReadOnlyList<DxbcShader.ConstantBuffer> stageBuffers, IReadOnlyList<DxbcShader.Binding> bindings) = DxbcShader.ReadBindings(dxbc);
			foreach (DxbcShader.ConstantBuffer buffer in stageBuffers)
			{
				buffers.TryAdd(buffer.Name, buffer);
			}
			foreach (DxbcShader.Binding binding in bindings)
			{
				for (int i = 0; i < Math.Max(1, binding.BindCount); i++)
				{
					names[(stage, KindClass(binding.Kind), (uint)binding.Space, (uint)(binding.BindPoint + i))] = binding.Name;
				}
			}
		}
		_oceanPass = new InlandPass { Root = root, Pipeline = pipeline, Technique = technique, StencilRef = state.StencilRef ?? 0, Names = names };
		FxoTechnique? stripTechnique = document.Techniques.FirstOrDefault(item => item.Name == EngineOceanStripTechnique);
		if (stripTechnique is { Passes.Count: > 0 } && stripTechnique.Passes[0] is { } stripPass
			&& stripPass.VertexShader == pass.VertexShader && stripPass.PixelShader == pass.PixelShader
			&& stripTechnique.Parameters.Count == technique.Parameters.Count)
		{
			_oceanStripPipeline = _device.CreateGraphicsPipelineState(ShippedPipelines.Pipeline(document, effect, stripPass, 0, root, layout, Format.R16G16B16A16_Float, FrameDepthFormat, _msaaSamples));
			ShippedPipelines.PipelineState stripState = ShippedPipelines.ApplyStates(document.RenderStates[stripPass.StateBlocks[0]]);
			Console.WriteLine($"engine ocean: PSO {EngineOceanStripTechnique} pass 0 (state block {stripPass.StateBlocks[0]}, cull {stripState.Cull}, stencil ref {stripState.StencilRef}) for the inner strips; {EngineOceanTechnique} (cull {state.Cull}) for the stitched edges");
		}
		else
		{
			Log.NotFound("NF-OCEAN", "ocean.strip", $"engine ocean: {Path.GetFileName(path)} has no {EngineOceanStripTechnique} with the list technique's shaders and root, so the inner strips are not drawn");
		}
		_oceanBuffers = buffers;
		EnsureShippedFrameResources(buffers);
		Console.WriteLine($"engine ocean: PSO {EngineOceanTechnique} pass 0 ({pass.VertexShader}/{pass.PixelShader}, state block {pass.StateBlocks[0]}, input {string.Join(", ", layout.Select(element => $"{element.SemanticName}{element.SemanticIndex} {element.Format} @{element.AlignedByteOffset}"))}, target R16G16B16A16_Float, depth {FrameDepthFormat}, {_msaaSamples}x) created; stencil ref {_oceanPass.StencilRef} from the block (WaterStencil.Anno1800.OceanRef {_water.Stencil.OceanRef})");

		BuildOceanGrid();
		_oceanPerlin = UploadEngineTexture(EngineWaterTextures.PerlinNoise);

		// Heap: the global tables, then every non-global table of the technique, per frame.
		_oceanTableSlots = technique.Parameters.Where(parameter => parameter.Type == 0 && parameter.Ranges.Count > 0 && !parameter.Ranges.Any(range => range.Space == 1))
			.Sum(parameter => parameter.Ranges.Sum(range => (int)range.Count));
		_oceanHeap = DescriptorHeapFactory.Create(_device, DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, (uint)((ShippedGlobalSlots + _oceanTableSlots) * FrameCount), DescriptorHeapFlags.ShaderVisible);
		_oceanWaterBlocks = CreateUploadBuffer((ulong)(EngineOceanWaterBlockBytes * FrameCount));
		_oceanPerCall = CreateUploadBuffer((ulong)(EngineOceanPerCallBytes * OceanPatchCapacity * FrameCount));
		// The shipped OceanGradients dispatch writes cSmallWaveGradientMap from the wave volumes; it needs
		// the cbOceanFFT block above, so it is created here, after the blocks exist.
		CreateOceanSmallWaveGradients(document, effect, path);
		// The shipped FFT chain (H0 -> Ht -> radix FFT -> wrap-up -> gradients2) supplies the two
		// large-wave maps; it needs the same cbOceanFFT block and the shared frame block (cWindDirection).
		CreateOceanFft(document, effect, path);
		// The physical-wave simulation (csPhysicalWaves) supplies cPhysicalWavesMap0/1; it is created
		// from its own effect family and lists the shipped water_physical_waves.fx variant.
		CreateOceanSurf(source);
		// The gradient maps get the engine's own mip chain (generate_mips.fx) so their LOD sampling matches.
		CreateOceanMipChain(source);
		PublishOceanMapsToWaterSlots();
		Console.WriteLine($"engine ocean: heap {ShippedGlobalSlots} global + {_oceanTableSlots} table slot(s) per frame x {FrameCount}");
		ReportOceanMissingProducers();
		// The neutrals are uploaded here, not at table-write time (an upload inside the frame's recording fails).
		// cUnderwaterHeightMap gets the engine's own null view (EngineNullTexture2DView); the labelled neutral is only made
		// when that view's values cannot be read from Anno1800.exe.
		_oceanUnderwaterNullView = EngineNullTexture2DView();
		foreach ((string name, string why) in (_oceanUnderwaterNullView == null
			? new[] { ("cUnderwaterHeightMap", "PLACEHOLDER: the engine's null Texture2D view (sub_141d54590) could not be read from Anno1800.exe (see NF-ENGINE-CONSTANT); this all-zero neutral stands in for it") }
			: [])
			.Concat(OceanFftActive ? [] : new[] { ("cLargeWaveDisplacementMap", "the FFT chain is not run"), ("cLargeWaveGradientMap", "OceanGradients2 is not run") }))
		{
			_oceanNeutrals[name] = PlaceholderFlat("ocean." + name, $"engine ocean: {name} - {why}", Format.R16G16B16A16_Float, 8);
		}

		byte[] ReadVariant(string variant) => File.Exists(variant) ? File.ReadAllBytes(variant) : source.Read(variant);
	}

	/// <summary>(cells+1)^2 float2 grid indices (sub_141ec29b0); the viewer's triangle-list index packing.</summary>
	private void BuildOceanGrid()
	{
		_oceanCells = WaterQuality.GridCells(WaterQuality.Tier);
		int side = _oceanCells + 1;
		_oceanVertexCount = side * side;
		float[] vertices = new float[_oceanVertexCount * 2];
		for (int z = 0; z < side; z++)
		{
			for (int x = 0; x < side; x++)
			{
				vertices[((z * side) + x) * 2] = x;
				vertices[(((z * side) + x) * 2) + 1] = z;
			}
		}
		// levels = watermgr+0x1fc = number of halvings of cells down to 1 (sub_141ec29b0 0x141ec2c46..0x141ec2c60).
		_oceanLevels = 0;
		for (int c = _oceanCells; c > 1; c >>= 1)
		{
			_oceanLevels++;
		}
		// The engine's 81 stitched index sets per level (sub_141ec29b0 / sub_141ec6cb0 / sub_141ec6530).
		List<uint> list = BuildOceanIndexSets(_oceanCells, _oceanLevels, out _oceanSetRanges);
		uint[] indices = list.ToArray();
		_oceanIndexCount = indices.Length;
		_oceanVertices = CreateUploadBuffer((ulong)(vertices.Length * 4));
		vertices.CopyTo(_oceanVertices.Map<float>(0, vertices.Length));
		_oceanVertices.Unmap(0, null);
		_oceanIndices = CreateUploadBuffer((ulong)(indices.Length * 4));
		indices.CopyTo(_oceanIndices.Map<uint>(0, indices.Length));
		_oceanIndices.Unmap(0, null);
		Console.WriteLine($"engine ocean: grid {_oceanCells}x{_oceanCells}, {_oceanVertexCount} vertices, {_oceanIndexCount} indices in {_oceanSetRanges.Length} stitched sets (sub_141ec29b0: 81 per level), levels {_oceanLevels} " +
			$"(cells = settings+0xfc via WaterQuality tier {WaterQuality.Tier?.ToString() ?? "none"}; vertex {{x, y}} = grid indices as sub_141ec29b0; " +
			"index sets = engine sub_141ec29b0 (inner strip + stitched edge list); patches = engine quadtree sub_141ec7a50; seams = sub_141ec76d0)");
	}

	/// <summary>
	/// The descriptor the engine binds to a Texture2D shader variable whose resource is null. The D3D12 binder
	/// <c>sub_141d42eb0</c> falls back, per binding dimension, to the effect manager's default views (<c>[0x1462bc5f0]</c>
	/// +0x120..+0x178); the Texture2D case (jump-table case 3, <c>mov rax,[rip->0x1462bc5f0]; mov rax,[rax+0x148]</c> at
	/// 0x141d4307a) reads +0x148. <c>sub_141d54590</c> fills those slots with <c>sub_141d6aa90(device, nullptr, desc, slot)</c>,
	/// which calls <c>ID3D12Device::CreateShaderResourceView(nullptr, desc, handle)</c> (<c>[[0x1462bc600]+0x1f8]</c> slot 0x90):
	/// desc.Format = imm32 at 0x141d54605, Shader4ComponentMapping = imm32 at 0x141d5460e, and the +0x148 slot
	/// (<c>lea r9,[rdi+0x148]</c> at 0x141d54661) gets ViewDimension = imm32 at 0x141d54668. Each instruction's bytes are
	/// checked before its operand is taken; null when any read fails.
	/// </summary>
	private static (Format Format, ShaderResourceViewDimension Dimension, int Mapping)? EngineNullTexture2DView()
	{
		if (!EngineConstant.Is(0x141d4307a, "488B056F955704488B8048010000", "NullTexture2DBinderCase")
			|| !EngineConstant.Is(0x141d54661, "4C8D8F48010000", "NullTexture2DSlot"))
		{
			return null;
		}
		long? format = EngineConstant.Immediate(0x141d54605, "C745B7", 4, "NullViewFormat");
		long? mapping = EngineConstant.Immediate(0x141d5460e, "C745BF", 4, "NullViewComponentMapping");
		long? dimension = EngineConstant.Immediate(0x141d54668, "C745BB", 4, "NullTexture2DViewDimension");
		if (format is not long f || mapping is not long m || dimension is not long v)
		{
			return null;
		}
		return ((Format)(int)f, (ShaderResourceViewDimension)(int)v, (int)m);
	}

	/// <summary>The producers this build does not have; one NOT FOUND each, with the shading term it costs.</summary>
	private void ReportOceanMissingProducers()
	{
		if (!OceanFftActive)
		{
		Log.NotFound("NF-OCEAN-FFT", "ocean.cLargeWaveDisplacementMap", "engine ocean: cLargeWaveDisplacementMap (VS t0) - the FFT chain (UpdateWaveSpectrumCS/FftCS1/FftCS2/OceanFFTWrapUp) is not run; no large-wave displacement");
		Log.NotFound("NF-OCEAN-FFT", "ocean.cLargeWaveGradientMap", "engine ocean: cLargeWaveGradientMap (PS t4) - OceanGradients is not run; no large-wave normals/folding");
		}
		// cUnderwaterHeightMap: source is the active session's underwater object +8 (docs ANNO1800-WATER-ENGINE-MAP.md,
		// "Where the ocean's cUnderwaterHeightMap comes from"). A null +8 binds the engine's null Texture2D view (PROVEN);
		// that +8 stays null in a session is INFERRED (no writer found), so it is reported as an omission, not as EXACT.
		Log.Omission("RO-OCEAN-UNDERWATER", "ocean.cUnderwaterHeightMap", "engine ocean: cUnderwaterHeightMap (VS) - the engine binds the active session's underwater object texture [[[0x1462bc740]+8]+0xc0]+8 (sub_141d1a460 @0x141d1a601). " +
			"When that pointer is null, handle Set(0) (ZGZ slot 2, sub_141d30960) clears the binding record and the D3D12 binder (sub_141d42eb0) takes the effect manager's default Texture2D descriptor [[0x1462bc5f0]+0x148] (case 3 at 0x141d4307a), " +
			"which sub_141d54590 creates with ID3D12Device::CreateShaderResourceView(nullptr, ...) (sub_141d6aa90 -> [[0x1462bc600]+0x1f8] slot 0x90) - a null view that reads 0 (PROVEN); the viewer binds that same null view. " +
			"INFERRED: +8 stays null in a game session - the underwater builder (pass 33) only loads underwater.xml in this exe (singleton 0x1462bc700 never read, run-time vtable slots are stubs) and no writer of +8 was found");
		Log.Info("ocean.cUndiscoveredMask", "engine ocean: cUndiscoveredMask (space1 t15) is the gameplay discovery mask; the viewer shows a fully discovered map, for which the shader's null view gives coverage 0 (no fade) - the documented EXACT case (ANNO1800-WATER-ENGINE-MAP.md B); a partially discovered session has no source here");
		Log.Info("ocean.perlinmovement", "engine ocean: cPerlinMovement = (cWaveTime x -1.0 (0x14550e1b0) x 0.3 (ocean params +0x10, .rdata 0x14550f7e0, copied by sub_141ec2550 -> sub_141d157b0), 0) - Ghidra on Anno1800.exe; the time source [0x1462bc658]+0x40 is the ocean object's wave clock, advanced by its vtable slot 0x141daa5b0 (vtable 0x1451fb800, stored at 0x141c3ee2d) with the cWaveTime rule - PROVEN");
	}

	/// <summary>Fills the per-frame tables (p3..p6) by reflected name. Written at the first draw: the sky boxes load after create.</summary>
	private void WriteOceanTables()
	{
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle start = _oceanHeap!.GetCPUDescriptorHandleForHeapStart();
		InlandPass pass = _oceanPass!;
		pass.Tables.Clear();
		_oceanSlotSources.Clear();
		int cursor = ShippedGlobalSlots * FrameCount;
		for (int p = 0; p < pass.Technique.Parameters.Count; p++)
		{
			FxoRootParameter parameter = pass.Technique.Parameters[p];
			if (parameter.Type != 0 || parameter.Ranges.Count == 0 || parameter.Ranges.Any(range => range.Space == 1))
			{
				continue;
			}
			for (int frame = 0; frame < FrameCount; frame++)
			{
				pass.Tables[(frame, 0, p)] = cursor;
				foreach (FxoDescriptorRange range in parameter.Ranges)
				{
					for (uint i = 0; i < range.Count; i++)
					{
						string kind = RangeClass(range.Type);
						string? name = NameFor(pass.Names, parameter.Visibility, kind, range.Space, range.BaseRegister + i);
						WriteOceanDescriptor(Handle(start, increment, cursor++), kind, name, frame);
					}
				}
			}
		}
	}

	private void WriteOceanDescriptor(CpuDescriptorHandle handle, string kind, string? name, int frame)
	{
		if (kind == "cbv")
		{
			ulong blocks = _oceanWaterBlocks!.GPUVirtualAddress + (ulong)(frame * EngineOceanWaterBlockBytes);
			ulong address = name switch
			{
				"cbOceanFFT" => blocks,
				"cbWater" => blocks + 256,
				_ => 0,
			};
			if (address == 0)
			{
				if (name != null)
				{
					OceanReport(name, "no viewer block carries it");
				}
				address = blocks; // a valid block for a register no stage reads
			}
			_device.CreateConstantBufferView(new ConstantBufferViewDescription(address, 256), handle);
			return;
		}
		if (name != null && OceanTag(name) is { } tag)
		{
			ShippedSrv(handle, tag);
			EngineOceanBindings[name] = $"**DIAG TAG** ISLAND_OCEAN_TAG={ViewerSwitches.OceanTag} replaces this input with a 1x1 solid value";
			return;
		}
		switch (name)
		{
			case null:
				WriteNullTexture2DSrv(handle); // no stage reads this register
				return;
			case "cWaterInfoMap": Recreate(WaterPass.InfoSrvSlot); return;
			case "cWaterFlowMap": Recreate(WaterPass.FlowSrvSlot); return;
			case "cWaterFoamMap": Recreate(WaterPass.FoamSrvSlot); return;
			case "cNoiseTex3D": Recreate(WaterPass.NoiseSrvSlot); return;
			case "cSmallWaveDisplacementMapXZ": Recreate(WaterPass.WaveXZSrvSlot); return;
			case "cSmallWaveDisplacementMapY": Recreate(WaterPass.WaveYSrvSlot); return;
			case "cColorBufferCopy": Recreate(WaterPass.SceneColourSrvSlot); return;
			case "cReflectionColorMap": Recreate(WaterPass.ReflectionColorSrvSlot); return;
			case "cReflectionDepthMap": Recreate(WaterPass.ReflectionDepthSrvSlot); return;
			case "cDepthBufferCopy" when _depthSampleZero?.Target != null:
				_device.CreateShaderResourceView(_depthSampleZero.Target, new ShaderResourceViewDescription
				{
					Format = Format.R32_Float,
					ViewDimension = ShaderResourceViewDimension.Texture2D,
					Shader4ComponentMapping = 5768,
					Texture2D = new Texture2DShaderResourceView { MostDetailedMip = 0, MipLevels = 1, PlaneSlice = 0 },
				}, handle);
				Record(name, _depthSampleZero.Target, "the single-sample copy of this frame's MSAA depth");
				return;
			case "cDepthBufferCopy":
				_device.CreateShaderResourceView(_depthCopy, new ShaderResourceViewDescription
				{
					Format = FrameDepthSrvFormat,
					ViewDimension = ShaderResourceViewDimension.Texture2D,
					Shader4ComponentMapping = 5768,
					Texture2D = new Texture2DShaderResourceView { MostDetailedMip = 0, MipLevels = 1, PlaneSlice = 0 },
				}, handle);
				Record(name, _depthCopy, "this frame's depth copy");
				return;
			case "cPerlinNoiseTex" when _oceanPerlin != null:
				ShippedSrv(handle, _oceanPerlin);
				Record(name, _oceanPerlin, "the shipped perlin_noise.dds");
				return;
			case "cPropBlurredVisibilityTex" when _propVisibilityTexture != null:
				ShippedSrv(handle, _propVisibilityTexture);
				Record(name, _propVisibilityTexture, "the PropVisibilityGrid upload");
				return;
			case "cSkyRenderTarget" when _skyCube != null:
				WriteCubeSrv(handle, 0, _skyCube, SkyCubeFormat, SkyCubeMips);
				Record(name, _skyCube, "the shipped sky cube");
				return;
			case "cCloudBoxSparse" when _skyPass?.CloudBoxSparseTexture is { } sparse:
				WriteCubeSrv(handle, 0, sparse, sparse.Description.Format, (int)sparse.Description.MipLevels);
				Record(name, sparse, "the sparse cloud cube");
				return;
			case "cCloudBoxDense" when _skyPass?.CloudBoxDenseTexture is { } dense:
				WriteCubeSrv(handle, 0, dense, dense.Description.Format, (int)dense.Description.MipLevels);
				Record(name, dense, "the dense cloud cube");
				return;
			case "cSkyBoxNight" when _skyPass?.NightSkyBoxTexture is { } night:
				WriteCubeSrv(handle, 0, night, night.Description.Format, (int)night.Description.MipLevels);
				Record(name, night, "the night sky cube");
				return;
			case "cSmallWaveGradientMap" when _oceanSmallGradient != null:
				// The shipped OceanGradients dispatch writes this map every frame (EngineOceanGradients).
				ShippedSrv(handle, _oceanSmallGradient);
				Record(name, _oceanSmallGradient, "OceanGradients output");
				return;
			case "cLargeWaveDisplacementMap" when _oceanDisplacement != null:
				// The shipped FFT chain's wrap-up output (EngineOceanFft).
				ShippedSrv(handle, _oceanDisplacement);
				Record(name, _oceanDisplacement, "the FFT wrap-up output");
				return;
			case "cLargeWaveGradientMap" when _oceanLargeGradient != null:
				// The shipped OceanGradients2 dispatch's output (EngineOceanFft).
				ShippedSrv(handle, _oceanLargeGradient);
				Record(name, _oceanLargeGradient, "OceanGradients2 output");
				return;
			case "cPhysicalWavesMap0" when _oceanSurfState0 != null:
				// csPhysicalWaves writes state parity (1 - frame); bind what this frame slot wrote.
				EngineOceanBindings["cPhysicalWavesMap0"] = $"**RUNTIME** csPhysicalWaves state map, parity {1 - frame} (bound in the ocean table)";
				ShippedSrv(handle, frame == 0 ? _oceanSurfState1 : _oceanSurfState0);
				return;
			case "cPhysicalWavesMap1" when _oceanSurfNormal0 != null:
				EngineOceanBindings["cPhysicalWavesMap1"] = $"**RUNTIME** csPhysicalWaves normal/choppy map, parity {1 - frame} (bound in the ocean table)";
				ShippedSrv(handle, frame == 0 ? _oceanSurfNormal1 : _oceanSurfNormal0);
				return;
		}
		string reason = name switch
		{
			"cLargeWaveDisplacementMap" or "cLargeWaveGradientMap" or "cSmallWaveGradientMap" => "the FFT chain is not run",
			"cPhysicalWavesMap0" or "cPhysicalWavesMap1" => "csPhysicalWaves is not dispatched",
			"cUnderwaterHeightMap" => "PLACEHOLDER: the engine's null Texture2D view (sub_141d54590) could not be read from Anno1800.exe (see NF-ENGINE-CONSTANT); this all-zero neutral stands in for it",
			"cPerlinNoiseTex" => "perlin_noise.dds did not upload",
			"cPropBlurredVisibilityTex" => "the PropVisibilityGrid was not uploaded",
			"cSkyRenderTarget" => "the shipped sky cube was not created",
			"cCloudBoxDense" => "<CloudBoxDensePath> is empty in every shipped ambient document (RO-SKY), so there is no file for the engine either (NOT PRESENT in game data); the shader weight saturate((cSkyCloudDensity - 0.5) * 2) is 0 while density <= 0.5",
			"cSkyBoxNight" or "cCloudBoxSparse" => "the ambient preset's sky box did not resolve",
			_ => "no viewer resource is wired to this name",
		};
		if (name == "cUnderwaterHeightMap" && _oceanUnderwaterNullView is { } nullView)
		{
			// The engine's own fallback for this slot (see RO-OCEAN-UNDERWATER): its null Texture2D view, made with the
			// format, component mapping and view dimension sub_141d54590 passes, read from Anno1800.exe.
			EngineOceanBindings[name] = "**ENGINE NULL** the session underwater object's +8 is null (INFERRED, see RO-OCEAN-UNDERWATER), so the engine binds its default Texture2D null view [[0x1462bc5f0]+0x148] (sub_141d54590); the same null view is bound (reads 0)";
			OceanReport(name, "bound as the engine's null Texture2D view (sub_141d54590: format " + nullView.Format + ", mapping 0x" + nullView.Mapping.ToString("x", System.Globalization.CultureInfo.InvariantCulture) + ", dimension " + nullView.Dimension + ", read from Anno1800.exe)");
			_device.CreateShaderResourceView(null, new ShaderResourceViewDescription
			{
				Format = nullView.Format,
				ViewDimension = nullView.Dimension,
				Shader4ComponentMapping = (uint)nullView.Mapping,
				Texture2D = new Texture2DShaderResourceView { MipLevels = 1 },
			}, handle);
			return;
		}
		if (name is "cSkyRenderTarget" or "cSkyBoxNight" or "cCloudBoxDense" or "cCloudBoxSparse")
		{
			OceanReport(name, reason + "; bound as a null cube view");
			EngineOceanBindings[name] = $"**NULL** {reason}; a null cube view is bound";
			_device.CreateShaderResourceView(null, new ShaderResourceViewDescription
			{
				Format = Format.R16G16B16A16_Float,
				ViewDimension = ShaderResourceViewDimension.TextureCube,
				Shader4ComponentMapping = ShaderComponentMapping.Default,
				TextureCube = new TextureCubeShaderResourceView { MipLevels = 1 },
			}, handle);
			return;
		}
		BindNeutral(name, reason);

		void Recreate(int slot)
		{
			_oceanSlotSources[name!] = (slot, _water!.ViewResource(slot));
			if (!_water.RecreateSrv(slot, handle))
			{
				BindNeutral(name!, $"the water pass holds no view at slot {slot}");
				return;
			}
			Record(name!, _water.ViewResource(slot), $"water pass slot {slot}");
		}

		void BindNeutral(string key, string why)
		{
			if (_oceanNeutrals.TryGetValue(key, out ID3D12Resource? neutral))
			{
				OceanReport(key, why + "; bound as a labelled 1x1 neutral");
				EngineOceanBindings[key] = $"**NEUTRAL** {why}; a labelled 1x1 neutral is bound";
				ShippedSrv(handle, neutral);
				return;
			}
			OceanReport(key, why + "; bound as a null view (reads 0)");
			EngineOceanBindings[key] = $"**NULL** {why}; a null view is bound (reads 0)";
			WriteNullTexture2DSrv(handle);
		}

		// What the descriptor really points at: a registered placeholder means the game file or producer behind the
		// slot failed (its placeholder.created line names why), which a success return alone would hide.
		void Record(string key, ID3D12Resource? resource, string what)
		{
			string? placeholder = Placeholders.NameOf(resource);
			EngineOceanBindings[key] = resource == null
				? $"**MISSING** {what}: null resource"
				: placeholder != null
					? $"**PLACEHOLDER** {what} holds the registered placeholder '{placeholder}' - the file or producer behind it failed (see its placeholder.created line)"
					: $"**BOUND** {what} - {DescribeResource(resource)}";
		}
	}

	private readonly Dictionary<string, ID3D12Resource> _oceanTags = new(StringComparer.Ordinal);

	/// <summary>
	/// DIAGNOSTIC (ViewerSwitches.OceanTag, off by default): the 1x1 R32G32B32A32 texture that replaces the ocean input
	/// <paramref name="name"/>, or null when the switch does not name it.
	/// </summary>
	private ID3D12Resource? OceanTag(string name)
	{
		if (ViewerSwitches.OceanTag is not { } spec || spec.IndexOf('=') is not (> 0 and var at) || !string.Equals(spec[..at], name, StringComparison.Ordinal))
		{
			return null;
		}
		if (_oceanTags.TryGetValue(name, out ID3D12Resource? cached))
		{
			return cached;
		}
		float[] value = spec[(at + 1)..].Split(',').Select(part => float.Parse(part, System.Globalization.CultureInfo.InvariantCulture)).Concat(Enumerable.Repeat(1f, 4)).Take(4).ToArray();
		byte[] bytes = new byte[16];
		Buffer.BlockCopy(value, 0, bytes, 0, 16);
		ID3D12Resource tag = Placeholder2D("ocean.tag." + name, $"DIAGNOSTIC ISLAND_OCEAN_TAG: {name} replaced by the solid value ({string.Join(", ", value)})", bytes, 1, 1, Format.R32G32B32A32_Float, false, 16);
		Console.WriteLine($"DIAG     ocean tag: {name} = ({string.Join(", ", value)}) for this run (ISLAND_OCEAN_TAG)");
		_oceanTags[name] = tag;
		return tag;
	}

	private void OceanReport(string name, string reason)
	{
		if (_oceanReported.Add(name))
		{
			Log.Omission("RO-OCEAN", "ocean.unbound." + name, $"engine ocean: {name} - {reason}");
		}
	}

	private bool OceanSourceChanged() =>
		_oceanSlotSources.Any(pair => !ReferenceEquals(pair.Value.Resource, _water!.ViewResource(pair.Value.Slot)));

	/// <summary>cbOceanFFT/cbWater (WriteShippedWaterBlocks) and cbOceanFFTPerCall for this frame.</summary>
	private void WriteOceanConstants()
	{
		IReadOnlyDictionary<string, DxbcShader.ConstantBuffer> layout = _oceanBuffers!;
		byte[] fft = new byte[256], waterBlock = new byte[256];
		Vector2 info = _waterPlane?.InfoReciprocal ?? Vector2.Zero;
		_water!.WriteShippedWaterBlocks((buffer, name, values) =>
		{
			EngineOceanConstants[$"{buffer}.{name}"] = string.Join(", ", values.Select(value => value.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture)));
			Set(layout, buffer, buffer == "cbOceanFFT" ? fft : waterBlock, name, values);
		}, SceneSeconds, info);
		Span<byte> blocks = _oceanWaterBlocks!.Map<byte>(0, EngineOceanWaterBlockBytes * FrameCount).Slice(_frameIndex * EngineOceanWaterBlockBytes, EngineOceanWaterBlockBytes);
		fft.CopyTo(blocks);
		waterBlock.CopyTo(blocks[256..]);
		_oceanWaterBlocks.Unmap(0, null);

		// Ocean patches: the engine's root + screen-error quadtree (Dx12Viewer.EngineOceanPatches.cs). One cbOceanFFTPerCall
		// block per leaf patch, written exactly as sub_141d1aa10 does per patch: scale = size / (cells >> level).
		Vector3 eye = _camera.Position;
		// The sea plane height: sub_141d1aa10 builds cMtxOceanWorld from the identity rows at .rdata 0x145e64e90..0x145e64ec0 and
		// writes only the patch x / z into its translation (0x141d1ad9e..), so the translation y is the identity row's own
		// [0x145e64ec4]; the cLocalEye transform drops the y term the same way. Read from Anno1800.exe, not typed.
		float sea = IslandEditor.Core.Games.EngineConstant.Float(0x145e64ec4, "OceanWorldTranslationY");
		(float rootX, float rootZ, float extent) = BuildOceanPatches(eye, sea, _camera.Projection((float)_width / Math.Max(1, _height)));
		float uvScale = _waterPlane?.Fft?.UVScale ?? 0f, perlinSize = _waterPlane?.Fft?.PerlinSize ?? 0f;
		float displacementScale = _waterPlane?.Fft?.DisplacementScale ?? 0f, patchLength = _waterPlane?.Fft?.PatchLength ?? 0f;
		// The engine's rule (0x141d1af47/0x141d1af4f): cUVBase = patchOrigin / (cDisplacementScale * cOceanPatchLength) * cPerlinSize.
		// The telescoped form origin * cUVScale * cPerlinSize is only equal while cUVScale = 1 / (cDisplacementScale * cOceanPatchLength)
		// (0.0625 == 1/16 for the shipped table); use the decoded rule and fall back only when its inputs are absent.
		float metresPerUv = displacementScale * patchLength;
		float waveTime = (float)(SceneSeconds * OceanFftConstants.WaveTimeScale);
		// sub_141d1aa10 writes the block at rdi+0x88 (cMtxOceanLocal), so +0x110/+0x114 = cPerlinMovement.x/.y.
		// x (0x141d1af57..0x141d1af7e) = [[0x1462bc658]+0x40] * [0x14550e1b0] (-1.0) * P[+0x10], P = [[0x1462bc748]+0x4680], the ocean
		// parameter block sub_141d157b0 copies from the caller's stack image (sub_141ec2550 0x141ec25b6: .rdata 0x14550f7e0 -> P+0x10 = 0.3).
		// The time value is the ocean object's wave clock (PROVEN, BN on Anno1800.exe): 0x141c3edcc puts vtable 0x1451fb800 in the new
		// ocean object and 0x141c3ee2d stores it in [0x1462bc658] (the dtor 0x141daa200 clears it at 0x141daa22b); that vtable's
		// slot 0x1451fb848 = 0x141daa5b0 does [this+0x40] += frameMs / [0x14550df10] x [0x14550d580] unless paused, the exact
		// WaveTimeScale rule, so +0x40 = cWaveTime (also matches the measured 159.0618 -> -47.7233).
		// y (0x141d1af67/0x141d1af86) = cWaveTime * xmm15, and xmm15 is 0 on every path there: zeroed at 0x141d1ab07, re-zeroed at
		// 0x141d1b422 before both loop back-jumps (0x141d1b728, 0x141d1b7a5), no branch between its write at 0x141d1afea and 0x141d1b422.
		float PerlinMovementSign = GameExecutable.Anno1800?.Float(0x14550e1b0, out _) ?? float.NaN;   // .rdata 0x14550e1b0, read from Anno1800.exe
		float PerlinMovementSpeed = GameExecutable.Anno1800?.Float(0x14550f7e0, out _) ?? float.NaN;  // ocean params +0x10, .rdata 0x14550f7e0, read from Anno1800.exe (NaN = exe not served: reported by NF-OCEAN-EXE)
		int drawn = Math.Min(_oceanPatches.Count, OceanPatchCapacity);
		_oceanPatchesSkipped = _oceanPatches.Count - drawn;
		int frameBytes = EngineOceanPerCallBytes * OceanPatchCapacity;
		Span<byte> frameBlocks = _oceanPerCall!.Map<byte>(0, frameBytes * FrameCount).Slice(_frameIndex * frameBytes, frameBytes);
		for (int i = 0; i < drawn; i++)
		{
			OceanLeafPatch patch = _oceanPatches[i];
			float cell = patch.Size / Math.Max(1, _oceanCells >> patch.Level);
			Vector3 origin = new(patch.X, sea, patch.Z);
			Vector2 uvBase = metresPerUv > 0f
				? new Vector2(origin.X, origin.Z) / metresPerUv * perlinSize
				: new Vector2(origin.X * uvScale * perlinSize, origin.Z * uvScale * perlinSize);
			Span<byte> perCall = frameBlocks.Slice(i * EngineOceanPerCallBytes, EngineOceanPerCallBytes);
			perCall.Clear();
			SetMatrix(layout, "cbOceanFFTPerCall", perCall, "cMtxOceanLocal", Matrix4x4.CreateScale(cell, 0f, cell));
			SetMatrix(layout, "cbOceanFFTPerCall", perCall, "cMtxOceanWorld", Matrix4x4.CreateTranslation(origin));
			Set(layout, "cbOceanFFTPerCall", perCall, "cUVBase", uvBase.X, uvBase.Y);
			Set(layout, "cbOceanFFTPerCall", perCall, "cPerlinMovement", waveTime * PerlinMovementSign * PerlinMovementSpeed, 0f);
			Set(layout, "cbOceanFFTPerCall", perCall, "cLocalEye", eye.X - origin.X, eye.Y - origin.Y, eye.Z - origin.Z);
		}
		_oceanPerCall.Unmap(0, null);
		EngineOceanConstants["cbOceanFFTPerCall.cPerlinMovement"] = (waveTime * PerlinMovementSign * PerlinMovementSpeed).ToString("G6", System.Globalization.CultureInfo.InvariantCulture) + ", 0";
		EngineOceanConstants["ocean.root"] = FormattableString.Invariant($"{rootX:0.##}, {rootZ:0.##}, size {extent:0.#}");
		EngineOceanConstants["ocean.patches"] = FormattableString.Invariant($"{_oceanPatches.Count} leaves, {_oceanPatchesCulled} culled by the view box, {_oceanPatchesLand} under island land, {_oceanPatchesSkipped} past capacity");
		if (_oceanPatchesSkipped > 0 && _oceanReported.Add("ocean.patch.capacity"))
		{
			Log.Omission("RO-OCEAN", "ocean.patch.capacity", $"engine ocean: {_oceanPatchesSkipped} leaf patch(es) past the viewer upload capacity {OceanPatchCapacity} not drawn this frame");
		}
		double oceanNow = _overlayClock.Elapsed.TotalSeconds;
		if (oceanNow - _oceanPatchLogTime >= 5.0)
		{
			_oceanPatchLogTime = oceanNow;
			ReportFullAmbientOnce();
			Console.WriteLine(FormattableString.Invariant($"engine ocean: frame patches - root size {extent:0} m, {_oceanPatches.Count} leaf draw(s), {_oceanPatchesCulled} record(s) culled by the view box (sub_141ec6e50 -> sub_141fb4b90), eye ({eye.X:0}, {eye.Y:0}, {eye.Z:0})"));
		}
		if (!_oceanGridReported)
		{
			_oceanGridReported = true;
			int[] perLevel = new int[Math.Max(1, _oceanLevels)];
			foreach (OceanLeafPatch p in _oceanPatches)
			{
				perLevel[p.Level]++;
			}
			Console.WriteLine(FormattableString.Invariant($"engine ocean: root ({rootX:0.##}, {rootZ:0.##}) size {extent:0.#} m (nextPow2(far {_camera.FarPlane:0.#} / 16) x 16, sub_141ec4e80); {_oceanPatches.Count} leaf patches by sub_141ec7a50 (threshold {IslandEditor.Viewer.Water.OceanEngineValues.Current?.SplitThreshold} read from Anno1800.exe, screen {_width}x{_height}), per level [{string.Join(", ", perLevel)}]; sub_141ec6e50 removed {_oceanPatchesLand} patch(es) under island land and {_oceanPatchesCulled} by the view box; sea level {sea} = cMtxOceanWorld translation y, the identity row [0x145e64ec4] sub_141d1aa10 keeps (read from Anno1800.exe); cUVScale {uvScale}, cPerlinSize {perlinSize}; cUVBase by {(metresPerUv > 0f ? $"the engine rule origin / (cDisplacementScale {displacementScale:0.####} x cOceanPatchLength {patchLength:0}) x cPerlinSize" : "origin x cUVScale x cPerlinSize - cDisplacementScale or cOceanPatchLength is absent, reported above")}"));
		}
	}

	/// <summary>
	/// The water phase's simulation half, recorded right after the depth copy and before the frame DSV
	/// is bound again: this frame's cbOceanFFT/cbOceanFFTPerCall, the shipped FFT chain, the physical-wave
	/// simulation (which reads the live depth, still in NON_PIXEL_SHADER_RESOURCE there) and the small-wave
	/// gradient dispatch. The surface draw then only binds tables and draws.
	/// </summary>
	private void DispatchOceanSimulation(float aspect, Matrix4x4 viewProjection)
	{
		if (!EngineOceanActive)
		{
			return;
		}
		WriteShippedFrameOnce(aspect, viewProjection);
		WriteOceanConstants();
		DispatchOceanFft();
		DispatchOceanSurf(_frameIndex);
		DispatchOceanSmallWaveGradients();
		DispatchOceanMips();
	}

	/// <summary>Draws the sea at GpuMark.WaterOcean: frame depth in DEPTH_WRITE, scene target and DSV bound by the caller.</summary>
	private void DrawEngineOcean(float aspect, Matrix4x4 viewProjection, CpuDescriptorHandle rtv, CpuDescriptorHandle dsv)
	{
		if (!EngineOceanActive)
		{
			return;
		}
		if (_oceanTargetsVersion != FrameTargetsVersion)
		{
			// A resize recreated the frame depth and its copies: cDepthBufferCopy in every frame table points at freed memory.
			_oceanTargetsVersion = FrameTargetsVersion;
			_oceanTablesStale = true;
		}
		if (!_oceanTablesStale && OceanSourceChanged())
		{
			WaitForGpuIdle();
		_oceanTablesStale = true;
		}
		WriteShippedFrameOnce(aspect, viewProjection);
		// The space-1 global table copies the shadow map's SRV; a map that appears (or is replaced) after
		// the first write would otherwise leave a stale descriptor for the rest of the run.
		ID3D12Resource? shadowMap = _shadowPass is { IsInitialized: true } ? _shadowPass.Map : null;
		if (_oceanGlobalsWritten && !ReferenceEquals(_oceanShadowSource, shadowMap))
		{
			WaitForGpuIdle();
			_oceanGlobalsWritten = false;
		}
		if (!_oceanGlobalsWritten)
		{
			_oceanGlobalsWritten = true;
			_oceanShadowSource = shadowMap;
			WriteShippedGlobalTables(_oceanHeap!.GetCPUDescriptorHandleForHeapStart(), ShippedGlobalSlots * FrameCount, terrain: false);
		}
		if (_oceanTablesStale)
		{
			_oceanTablesStale = false;
			WriteOceanTables();
		}
		InlandPass pass = _oceanPass!;
		int frame = _frameIndex;
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		GpuDescriptorHandle heap = _oceanHeap!.GetGPUDescriptorHandleForHeapStart();
		_commandList.SetDescriptorHeaps(_oceanHeap);
		_commandList.OMSetRenderTargets(rtv, dsv);
		_commandList.RSSetViewport(new Vortice.Mathematics.Viewport(0, 0, _width, _height));
		_commandList.RSSetScissorRect(new Vortice.Mathematics.RectI(0, 0, _width, _height));
		_commandList.SetGraphicsRootSignature(pass.Root);
		uint? perCallRoot = null;
		ulong PerCallRoot(uint parameterIndex)
		{
			perCallRoot = parameterIndex;
			return _oceanPerCall!.GPUVirtualAddress + (ulong)(frame * EngineOceanPerCallBytes * OceanPatchCapacity);
		}
		for (int p = 0; p < pass.Technique.Parameters.Count; p++)
		{
			FxoRootParameter parameter = pass.Technique.Parameters[p];
			if (parameter.Type == 0)
			{
				if (parameter.Ranges.Any(range => range.Space == 1))
				{
					_commandList.SetGraphicsRootDescriptorTable((uint)p, Offset(heap, increment, frame * ShippedGlobalSlots));
				}
				else if (pass.Tables.TryGetValue((frame, 0, p), out int first))
				{
					_commandList.SetGraphicsRootDescriptorTable((uint)p, Offset(heap, increment, first));
				}
				continue;
			}
			if (parameter.Type != 2)
			{
				continue;
			}
			uint register = parameter.Raw.TryGetValue("Register", out byte[]? raw) && raw.Length > 0 ? raw[0] : 0u;
			uint space = parameter.Raw.TryGetValue("Space", out byte[]? rawSpace) && rawSpace.Length > 0 ? rawSpace[0] : 0u;
			string? name = NameFor(pass.Names, parameter.Visibility, "cbv", space, register);
			ulong address = name switch
			{
				"cbOceanFFTPerCall" => PerCallRoot((uint)p),
				"cbPerContext" => _shippedFrameConstants!.GPUVirtualAddress + (ulong)((frame * _shippedFrameBytes) + 2816),
				_ => 0,
			};
			if (address == 0)
			{
				if (name != null)
				{
					OceanReport(name, "no viewer block carries this root CBV");
				}
				address = _oceanWaterBlocks!.GPUVirtualAddress;
			}
			_commandList.SetGraphicsRootConstantBufferView((uint)p, address);
		}
		_commandList.OMSetStencilRef(pass.StencilRef);
		_commandList.IASetVertexBuffers(0, new VertexBufferView(_oceanVertices!.GPUVirtualAddress, (uint)(_oceanVertexCount * 8), 8));
		_commandList.IASetIndexBuffer(_oceanIndices!.GPUVirtualAddress, (uint)(_oceanIndexCount * 4), Format.R32_UInt);
		// sub_141d1a460 walks the +0x4658 leaf records twice (sub_141d1aa10): technique 0 draws every leaf's inner strip,
		// then technique 1 every leaf's stitched edge list; the per-call block is rewritten per leaf in both walks.
		ulong perCallFrame = _oceanPerCall!.GPUVirtualAddress + (ulong)(frame * EngineOceanPerCallBytes * OceanPatchCapacity);
		int patchDraws = Math.Min(_oceanPatches.Count, OceanPatchCapacity);
		int drawCalls = 0;
		for (int walk = 0; walk < 2; walk++)
		{
			bool strips = walk == 0;
			if (strips && _oceanStripPipeline == null)
			{
				continue;
			}
			_commandList.SetPipelineState(strips ? _oceanStripPipeline! : pass.Pipeline);
			_commandList.IASetPrimitiveTopology(strips ? Vortice.Direct3D.PrimitiveTopology.TriangleStrip : Vortice.Direct3D.PrimitiveTopology.TriangleList);
			for (int i = 0; i < patchDraws; i++)
			{
				OceanIndexSet set = _oceanSetRanges[Math.Min(_oceanPatches[i].SetIndex, _oceanSetRanges.Length - 1)];
				(int start, int count) = strips ? (set.StripStart, set.StripCount) : (set.ListStart, set.ListCount);
				if (count < 3)
				{
					continue;
				}
				if (perCallRoot is uint root)
				{
					_commandList.SetGraphicsRootConstantBufferView(root, perCallFrame + (ulong)(i * EngineOceanPerCallBytes));
				}
				_commandList.DrawIndexedInstanced((uint)count, 1, (uint)start, 0, 0);
				drawCalls++;
			}
		}
		RestoreViewerRoot();
		if (!_oceanDrawReported)
		{
			_oceanDrawReported = true;
			Console.WriteLine($"engine ocean: drawn - {drawCalls} DrawIndexed over {patchDraws} leaf patches (strip walk {EngineOceanStripTechnique}, then edge-list walk {EngineOceanTechnique}; {_oceanPatchesSkipped} past capacity), stencil ref {pass.StencilRef}, frame {frame}");
		}
	}

	private void DisposeEngineOcean()
	{
		DisposeOceanSurf();
		DisposeOceanMips();
		DisposeOceanSmallWaveGradients();
		DisposeOceanFft();
		_oceanPass?.Pipeline.Dispose();
		_oceanStripPipeline?.Dispose();
		_oceanStripPipeline = null;
		_oceanPass?.Root.Dispose();
		_oceanHeap?.Dispose();
		_oceanVertices?.Dispose();
		_oceanIndices?.Dispose();
		_oceanWaterBlocks?.Dispose();
		_oceanPerCall?.Dispose();
		_oceanPerlin?.Dispose();
		foreach (ID3D12Resource neutral in _oceanNeutrals.Values)
		{
			neutral.Dispose();
		}
	}

	private bool _ambientFullReported;

	/// <summary>
	/// Once, after every ambient reader has run (first 5-second ocean log): the session's whole ambient document as a
	/// table (AmbientDocumentFields) - every field, its exe offset, and whether the viewer read it.
	/// </summary>
	private void ReportFullAmbientOnce()
	{
		if (_ambientFullReported)
		{
			return;
		}
		_ambientFullReported = true;
		string? source = _waterPlane?.Source;
		string? path = source is null ? null : (source.IndexOf(" <", StringComparison.Ordinal) is int cut and > 0 ? source[..cut] : source);
		if (path is null || _textureReader?.Invoke(path) is not { } bytes)
		{
			Log.NotFound("NF-AMBIENT-FULL", "ambient.full", $"the session ambient document ({path ?? "no path"}) could not be re-read for the full field table");
			return;
		}
		AmbientDocumentFields.Report(path, System.Text.Encoding.UTF8.GetString(bytes));
	}
}
