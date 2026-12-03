using System.Numerics;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Passes;
using IslandEditor.Viewer.Water;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Dxc;

using IslandEditor.Rendering;

using IslandEditor.Rendering.Passes;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer.Passes;

/// <summary>
/// The water inputs the shipped water passes share: the descriptor slots of the island's water textures (WaterInfos,
/// the small-wave volumes, foam/flow/noise, the FFT maps, the surf state and normals, the scene colour and depth copies,
/// the planar reflection), the region's <c>&lt;Water&gt;</c> values, and the shipped <c>cbOceanFFT</c>/<c>cbWater</c>
/// blocks written by RDEF name (<see cref="WriteShippedWaterBlocks"/>). It draws nothing itself: the ocean, inland
/// water and model water run the game's own compiled effects (Dx12Viewer.EngineOcean / ShippedInlandWater /
/// ShippedModelWater), which re-create these views in their own heaps with <see cref="RecreateSrv"/>.
/// </summary>
internal sealed class WaterPass : IDisposable
{
	/// <summary>
	/// The <b>live</b> frame depth as an <c>R32_Float</c> SRV at heap slot 7. Only the surf compute step
	/// reads it (PhysicalWavesPass binds the same slot as a compute table): it runs before the water
	/// draws, while the depth is still a plain shader resource and no DSV is bound. The water surface
	/// itself reads the <b>copy</b> at <see cref="DepthCopySrvSlot"/>.
	/// </summary>
	public const int DepthSrvSlot = 7;

	/// <summary>
	/// t7 <c>cDepthBufferCopy</c> (constants.fxh:302) for the surface: a copy of the opaque frame depth,
	/// heap slot 187. The engine makes this copy in its own "Copy Default" pass after the opaque phase
	/// (docs/anno1800/water/ANNO1800-WATER.md (old OCEAN §5.5.1) pass 1, <c>vs 2062 / ps 2063</c>), and it is what <c>psWaterFFT</c> samples at
	/// t7 (<c>water_ocean.fx:443</c>). The surface cannot sample the live target: D3D12 forbids one
	/// resource being a DSV and an SRV at once, and the surface now binds the frame DSV to write the
	/// water stencil bit.
	/// </summary>
	public const int DepthCopySrvSlot = 187;

	/// <summary>
	/// t54/t55 for the surf step's compute table, one two-descriptor set per ping-pong parity: both
	/// slots of a set hold the map that step <b>reads</b>, so the shader's <c>cState.x</c> branch reads
	/// the state the previous step wrote and the map being written is never bound as an SRV (D3D12
	/// forbids one resource being an SRV and a UAV in the same dispatch, d3d12:538). They sit after the
	/// water pass's own slots: 188/189 = state 0 twice, 190/191 = state 1 twice.
	/// </summary>
	public const int PhysicalWavesReadState0SrvSlot = 188;

	public const int PhysicalWavesReadState1SrvSlot = 190;

	/// <summary>
	/// The water stencil bits are per game and live in <see cref="WaterStencil"/>: 1800 uses
	/// <c>WATER_STENCIL_REF</c> 4 and <c>WATER_CUTOUT_STENCIL_REF</c> 1, 117 uses 8 and 1 with an
	/// inland cut-out bit 2 (captured PSOs 3897/3900/4033/4030/4071 and the state blocks in
	/// <c>water_inland_water.fx</c>). Read <see cref="Stencil"/> rather than a shared constant.
	/// </summary>
	public const int WaterStencilRef = 0x04;

	/// <summary>First slot the material-map array does not use: <c>MaterialMapSlot + MaterialMapSlots</c> = 162.</summary>
	public const int InfoSrvSlot = 162;

	public const int WaveXZSrvSlot = 163;

	public const int WaveYSrvSlot = 164;
	public const int FoamSrvSlot = 165;
	public const int FlowSrvSlot = 166;
	public const int NoiseSrvSlot = 167;

	/// <summary>t46: a copy of the shadow map descriptor at heap slot 6 (the table's 7th entry).</summary>
	public const int ShadowSrvSlot = 168;

	/// <summary>t47: unused, kept so the table stays contiguous; a null SRV.</summary>
	public const int SpareSrvSlot = 169;

	/// <summary>t48 <c>cLargeWaveDisplacementMap</c>: the ocean FFT's wrap-up output (vsWaterFFT reads it at t0).</summary>
	public const int LargeWaveDisplacementSrvSlot = 170;

	/// <summary>t49 <c>cLargeWaveGradientMap</c> (psWaterFFT pixel block t4, sampled with auto-mip).</summary>
	public const int LargeWaveGradientSrvSlot = 171;

	/// <summary>t50 <c>cSmallWaveGradientMap</c> (psWaterFFT pixel block t11, sampled with auto-mip).</summary>
	public const int SmallWaveGradientSrvSlot = 172;

	/// <summary>t51 <c>cPerlinNoiseTex</c>: <c>data/graphics/effects/noise/perlin_noise.dds</c>.</summary>
	public const int PerlinSrvSlot = 173;

	/// <summary>t52 <c>cNoiseTex2</c>: <c>data/graphics/effects/noise/noise01_0.dds</c>.</summary>
	public const int Noise01SrvSlot = 174;

	/// <summary>t53 the coarse terrain height map (<c>Terrain/CoarseHeightMap</c>, world units).</summary>
	public const int TerrainHeightSrvSlot = 175;

	/// <summary>t54/t55 <c>cPhysicalWavesMap0/1</c>: the surf step's two ping-pong state maps.</summary>
	public const int PhysicalWaves0SrvSlot = 176;

	public const int PhysicalWaves1SrvSlot = 177;


	/// <summary>t56 the surf normals map (Sobel .xy, choppy offset .zw).</summary>
	public const int PhysicalNormalsSrvSlot = 178;

	/// <summary>
	/// t57 <c>cColorBufferCopy</c>: the opaque scene colour before the water (water_ocean.fx:488). It
	/// must stay adjacent to t56 and t58 because the pass binds one contiguous table
	/// (t40..t58 = heap 162..180).
	/// </summary>
	public const int SceneColourSrvSlot = 179;

	/// <summary>t58 <c>cInlandWaterClusterFlowTex</c>: the CPU-built river flow field.</summary>

	/// <summary>
	/// t9 <c>cReflectionColorMap</c> (<c>RT_REFLECTION_MAP_COLOR</c>, 774): the terrain-only mirrored
	/// render, 3 mips. t9 is the engine's measured register for this map (the ocean pixel shader
	/// binds 774 at t9). It sits at heap slot 185, after the surf UAVs at 181..184, and shares root
	/// parameter 3's table through <c>OffsetInDescriptorsFromTableStart = 23</c>.
	/// </summary>
	public const int ReflectionColorSrvSlot = 185;

	/// <summary>
	/// t10 <c>cReflectionDepthMap</c> (<c>RT_REFLECTION_MAP_DEPTH</c>, 775). The depth map's engine
	/// register was not measured — only the colour map's t9 is — so t10 is this port's choice, and
	/// <c>CreateWater</c> prints that.
	/// </summary>
	public const int ReflectionDepthSrvSlot = 186;

	/// <summary>
	/// u0/u1 write-target sets. A typed UAV cannot be a root descriptor (d3d12:882), so the step binds
	/// descriptors: this set writes state 1 + normals (the read parity is 0), and the set at
	/// <see cref="PhysicalWavesWriteEvenUavSlot"/> writes state 0 + normals (the read parity is 1).
	/// </summary>
	public const int PhysicalWavesWriteOddUavSlot = 181;

	/// <summary>u0 = state 0, u1 = normals (used when state 1 is the read source).</summary>
	public const int PhysicalWavesWriteEvenUavSlot = 183;



	private readonly ID3D12Device _device;


	/// <summary>
	/// This session's water stencil scheme; the viewer sets it from <see cref="RenderPath.Game"/> before
	/// any PSO is created. The two games do not share the bits (<see cref="WaterStencil"/>), so the
	/// PSOs and every per-draw <c>OMSetStencilRef</c> read this property, never a constant.
	/// </summary>
	public WaterStencil Stencil { get; set; } = WaterStencil.Anno1800;
	private ID3D12Resource? _waveXZ;
	private ID3D12Resource? _waveY;
	private Vector3 _shallow;
	private float _viewDepth;
	private Vector4 _footprint;
	private bool _waterInfosBound;
	private bool _reflectionBound;
	private float _lightDepth;
	private float _absorption;
	private OceanFftConstants? _fft;








	/// <summary>The island footprint (minX, minZ, maxX, maxZ): cWaterInfoMap's world extent.</summary>
	public Vector4 Footprint => _footprint;

	/// <summary>True when the island's <c>WaterInfos</c> grid is bound at t40.</summary>
	public bool WaterInfosBound => _waterInfosBound;


	public Vector3 DeepColour { get; private set; }

	/// <summary>True once <see cref="Load"/> has taken the island's water plane.</summary>
	public bool HasWater { get; private set; }



	public WaterPass(ID3D12Device device)
	{
		_device = device;
	}

	public void SetWaterInfosBound(bool bound) => _waterInfosBound = bound;



	/// <summary>
	/// True once the planar reflection map and its depth are bound and sampled at t9/t10. It is the
	/// shader's <c>waterEdge.y</c> flag (<c>water_ocean.fx:403</c> <c>#ifdef ENABLE_REFLECTION_MAP</c>):
	/// false keeps the sky-scattering reflection and the omission that says so.
	/// </summary>
	public void SetReflectionBound(bool bound) => _reflectionBound = bound;


	/// <summary>
	/// Uploads the surface geometry and the water plane's shipped values. The geometry is the engine's
	/// camera-centred quadtree of 8/16/32/64/128 m patches over one shared vertex grid
	/// (<see cref="OceanPatchMesh"/>); the vertex and pixel stages are the shipped water_ocean.fx
	/// <c>vsWaterFFT</c>/<c>psWaterFFT</c> bytecode, not a viewer shader.
	/// </summary>
	/// <summary>
	/// The region's <c>&lt;Water&gt;</c> values the shipped passes read from <c>cbPerFrame</c> (constants.fxh:170-173):
	/// cAbsorption, cCausticsIntensity, cWaterLightDepth, cWaterViewDepth. Capture 100367 binds 4 / 0.5 / 13.7 / 27.9,
	/// exactly that island's south_america_caribic_01.xml <c>&lt;Absorption&gt;/&lt;CausticsIntensity&gt;/&lt;LightDepth&gt;/&lt;ViewDepth&gt;</c>
	/// (anno-editor-trunk FRAME.md:738,821,823), so each island binds its own region's document.
	/// </summary>
	public (float Absorption, float CausticsIntensity, float LightDepth, float ViewDepth) FrameWaterValues =>
		(_absorption, _causticsIntensity, _lightDepth, _viewDepth);

	public void Load(WaterPlane water)
	{
		HasWater = true;
		DeepColour = water.Color;
		_shallow = water.Shallow;
		_viewDepth = water.ViewDepth;
		_lightDepth = water.LightDepth;
		_absorption = water.Absorption;
		_fft = water.Fft;
		if (_fft == null)
		{
			// No typed stand-ins: every cbOceanFFT slot falls to the neutral 0 and the gap is reported,
			// instead of silently running on one region's captured values (AGENTS.md "no hardcoded content").
			Log.NotFound("NF-WATER-FFT", "water.fft.constants", "the ocean FFT constants (cbOceanFFT: cUVScale, cChoppyScale, perlin sets, PATCH_BLEND band) were not built from this island's ambient <Water> block; the slots are 0 and the open-sea waves are not drawn from data");
		}
		_causticsIntensity = water.CausticsIntensity ?? 0f;
	}


	public void SetIslandFootprint(TerrainMesh terrain)
	{
		_footprint = new Vector4(0f, 0f, terrain.GridWorldX, terrain.GridWorldZ);
	}


	/// <summary>Binds the two uploaded wave volumes (or keeps the 1x1 fallback when one did not resolve).</summary>
	public void SetWaveVolumes(ID3D12Resource? xz, ID3D12Resource? y, float texel)
	{
		_waveXZ = xz;
		_waveY = y;
	}


	/// <summary>
	/// Every SRV this pass created, by heap slot: the resource and the view description. A shipped pass
	/// that binds the same texture from its own descriptor heap re-creates the identical view with
	/// <see cref="RecreateSrv"/> (D3D12 cannot copy from a shader-visible heap, d3d12:654).
	/// </summary>
	private readonly Dictionary<int, (ID3D12Resource? Resource, ShaderResourceViewDescription Description)> _views = new();

	private ID3D12DescriptorHeap? _viewHeap;

	private int SlotOf(CpuDescriptorHandle handle) =>
		_viewHeap == null ? -1 : (int)((handle.Ptr - _viewHeap.GetCPUDescriptorHandleForHeapStart().Ptr) / _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView));

	private void CreateView(int slot, ID3D12Resource? resource, ShaderResourceViewDescription description, CpuDescriptorHandle handle)
	{
		_device.CreateShaderResourceView(resource, description, handle);
		Placeholders.NoteBound("WaterPass", $"t{slot}", resource);
		if (slot >= 0)
		{
			_views[slot] = (resource, description);
		}
	}

	/// <summary>Diagnostic: the resource this pass's view at <paramref name="slot"/> points at, or null.</summary>
	public ID3D12Resource? ViewResource(int slot) => _views.TryGetValue(slot, out var view) ? view.Resource : null;

	/// <summary>Writes the view this pass holds at <paramref name="slot"/> into <paramref name="destination"/>; false when it holds none.</summary>
	public bool RecreateSrv(int slot, CpuDescriptorHandle destination)
	{
		if (!_views.TryGetValue(slot, out (ID3D12Resource? Resource, ShaderResourceViewDescription Description) view))
		{
			return false;
		}
		_device.CreateShaderResourceView(view.Resource, view.Description, destination);
		Placeholders.NoteBound("WaterPass.RecreateSrv (shipped pass table)", $"water t{slot}", view.Resource);
		return true;
	}

	/// <summary>
	/// The shipped <c>cbOceanFFT</c> and <c>cbWater</c> blocks (constants_water.fxh), written by variable name into the
	/// reflected layouts of a shipped effect, from the same values this pass's own block carries (<see cref="WriteConstants"/>):
	/// the document-derived <see cref="OceanFftConstants"/>, the scene clock and the ambient water colours.
	/// <c>cWaterInfoCoord</c> is <c>1 / span</c> of the island's water-info block: the shipped lookup is
	/// <c>positionWS.xz * cWaterInfoCoord</c> (functions_water.fxh:51) with no origin, so it is exact when the block
	/// starts at 0, and the caller reports any other origin. <c>cWaterCausticsOffset</c> is the engine's per-frame scroll (sub_141daaf70, constants from Anno1800.exe);
	/// <c>cWaterInfoDebugMode</c> stays 0: its writer is not traced, and the caller prints that.
	/// </summary>
	public void WriteShippedWaterBlocks(Action<string, string, float[]> set, double sceneSeconds, Vector2 infoReciprocal)
	{
		set("cbOceanFFT", "cPerlinAmplitude", [_fft?.PerlinAmplitude.X ?? 0f, _fft?.PerlinAmplitude.Y ?? 0f, _fft?.PerlinAmplitude.Z ?? 0f]);
		set("cbOceanFFT", "cTexelLengthX2", [_fft?.TexelLengthX2 ?? 0f]);
		set("cbOceanFFT", "cPerlinOctave", [_fft?.PerlinOctave.X ?? 0f, _fft?.PerlinOctave.Y ?? 0f, _fft?.PerlinOctave.Z ?? 0f]);
		set("cbOceanFFT", "cUVScale", [_fft?.UVScale ?? 0f]);
		set("cbOceanFFT", "cPerlinGradient", [_fft?.PerlinGradient.X ?? 0f, _fft?.PerlinGradient.Y ?? 0f, _fft?.PerlinGradient.Z ?? 0f]);
		set("cbOceanFFT", "cPerlinSize", [_fft?.PerlinSize ?? 0f]);
		set("cbOceanFFT", "cUVOffset", [_fft?.UVOffset ?? 0f]);
		set("cbOceanFFT", "cWaveTime", [(float)(sceneSeconds * OceanFftConstants.WaveTimeScale)]);
		set("cbOceanFFT", "cChoppyScale", [_fft?.ChoppyScale ?? 0f]);
		set("cbOceanFFT", "cGridLen", [_fft?.GridLength ?? 0f]);
		set("cbOceanFFT", "cDisplacementScale", [_fft?.DisplacementScale ?? 0f]);
		set("cbWater", "cWaterColorDeep", [DeepColour.X, DeepColour.Y, DeepColour.Z]);
		set("cbWater", "cWaterColorShallow", [_shallow.X, _shallow.Y, _shallow.Z]);
		set("cbWater", "cWaterInfoCoord", [infoReciprocal.X, infoReciprocal.Y]);
		// cWaterCausticsOffset (cbWater +0x00): the engine's cbWater writer sub_141daaf70 computes it every frame from the
		// game clock t = [[0x1462bc7d0]+0x4d60]+0x34 ms (the scene clock here) as
		//   x = frac(t / [0x14550df10] * [0x14550d520]),  y = frac(0) = 0,
		//   z = frac(t / [0x14550df10] * [0x14550d520] + [0x14550d700]),  w = frac([0x14550d694])
		// (0x141daafef .. 0x141dab038), every constant read from the installed Anno1800.exe.
		float seconds = (float)(sceneSeconds * 1000.0) / IslandEditor.Core.Games.EngineConstant.Float(0x14550df10, "CausticsTimeDivisor");
		float scrolled = seconds * IslandEditor.Core.Games.EngineConstant.Float(0x14550d520, "CausticsRate");
		float half = IslandEditor.Core.Games.EngineConstant.Float(0x14550d700, "CausticsPhase");
		float fourth = IslandEditor.Core.Games.EngineConstant.Float(0x14550d694, "CausticsW");
		static float Frac(float value) => value - MathF.Floor(value);
		set("cbWater", "cWaterCausticsOffset", [Frac(scrolled), 0f, Frac(scrolled + half), Frac(fourth)]);
	}

	/// <summary>Writes an SRV at one of the pass's descriptor slots (the caller owns the resource).</summary>
	public void WriteSrv(ID3D12DescriptorHeap srvHeap, int slot, ID3D12Resource resource, Format format, bool volume, uint levels = 1)
	{
		_viewHeap = srvHeap;
		CpuDescriptorHandle handle = srvHeap.GetCPUDescriptorHandleForHeapStart();
		handle.Ptr += (nuint)(_device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView) * (uint)slot);
		if (volume)
		{
			CreateView(SlotOf(handle), resource, new ShaderResourceViewDescription
			{
				Format = format,
				ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture3D,
				Shader4ComponentMapping = 5768,
				Texture3D = new Texture3DShaderResourceView { MostDetailedMip = 0, MipLevels = levels },
			}, handle);
			return;
		}
		CreateView(SlotOf(handle), resource, new ShaderResourceViewDescription
		{
			Format = format,
			ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
			Shader4ComponentMapping = 5768,
			Texture2D = new Texture2DShaderResourceView { MostDetailedMip = 0, MipLevels = levels },
		}, handle);
	}


	private float _causticsIntensity;

	/// <summary>
	/// The river/lake surface's state: 1800 <c>sbInlandWater</c> ALWAYS ref 4 mask 0xFF, ZFunc LESS;
	/// 117 the captured 4030/4071 — NOT_EQUAL ref 10, read mask 2 (the inland cut-out bit), write mask 8,
	/// pass REPLACE, ZFunc GREATER. Public so the PSO description is testable without a device.
	/// </summary>
	public static DepthStencilDescription RiverDepthStencilState(WaterStencil stencil)
	{
		DepthStencilOperationDescription face = new()
		{
			StencilFailOp = StencilOperation.Keep,
			StencilDepthFailOp = StencilOperation.Keep,
			StencilPassOp = StencilOperation.Replace,
			StencilFunc = stencil.SurfaceFunc,
		};
		return new DepthStencilDescription
		{
			DepthEnable = true,
			DepthWriteMask = DepthWriteMask.All,
			DepthFunc = stencil.SurfaceDepthFunc,
			StencilEnable = true,
			StencilReadMask = (byte)stencil.SurfaceReadMask,
			StencilWriteMask = (byte)stencil.SurfaceWriteMask,
			FrontFace = face,
			BackFace = face,
		};
	}


	/// <summary>
	/// Initialises the t47 slot (heap <see cref="SpareSrvSlot"/>) that the pass's single 19-descriptor
	/// table spans but no register reads. Every descriptor of a non-volatile range must be initialised
	/// before the range is set, so an unwritten slot is a "descriptor has not been initialized"
	/// (d3d12:646) on the first bind of the table - by the water draw and by the surf step's compute
	/// list. The value is a NULL SRV (no resource, with a view description: D3D12 rejects a null
	/// resource and a null description, d3d12:32), which reads as zero; nothing samples t47.
	/// </summary>
	public void WriteSpareSrv(ID3D12DescriptorHeap srvHeap)
	{
		_viewHeap = srvHeap;
		CpuDescriptorHandle handle = srvHeap.GetCPUDescriptorHandleForHeapStart();
		handle.Ptr += (nuint)(_device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView) * SpareSrvSlot);
		CreateView(SlotOf(handle), null, new ShaderResourceViewDescription
		{
			Format = Format.R8G8B8A8_UNorm,
			ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
			Shader4ComponentMapping = 5768,
			Texture2D = new Texture2DShaderResourceView { MostDetailedMip = 0, MipLevels = 1 },
		}, handle);
	}

	/// <summary>A 1x1 R32_Float SRV at t46 when no shadow map exists: depth 1.0 keeps every pixel lit.</summary>
	public void WriteShadowFallbackSrv(ID3D12DescriptorHeap srvHeap, ID3D12Resource resource)
	{
		_viewHeap = srvHeap;
		CpuDescriptorHandle handle = srvHeap.GetCPUDescriptorHandleForHeapStart();
		handle.Ptr += (nuint)(_device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView) * ShadowSrvSlot);
		CreateView(SlotOf(handle), resource, new ShaderResourceViewDescription
		{
			Format = Format.R32_Float,
			ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
			Shader4ComponentMapping = 5768,
			Texture2D = new Texture2DShaderResourceView { MostDetailedMip = 0, MipLevels = 1 },
		}, handle);
	}

	/// <summary>Writes the WaterInfos 2D SRV the pass samples at t40.</summary>
	public void WriteInfoSrv(ID3D12DescriptorHeap srvHeap, ID3D12Resource resource)
	{
		_viewHeap = srvHeap;
		CpuDescriptorHandle handle = srvHeap.GetCPUDescriptorHandleForHeapStart();
		handle.Ptr += (nuint)(_device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView) * InfoSrvSlot);
		CreateView(SlotOf(handle), resource, new ShaderResourceViewDescription
		{
			Format = Format.R8G8B8A8_UNorm,
			ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
			Shader4ComponentMapping = 5768,
			Texture2D = new Texture2DShaderResourceView { MostDetailedMip = 0, MipLevels = 1 },
		}, handle);
	}

	/// <summary>Writes the foam/flow 2D SRVs (t43/t44) and the R8 noise volume (t45).</summary>
	public void WriteFoamSrvs(ID3D12DescriptorHeap srvHeap, ID3D12Resource foam, Format foamFormat, ID3D12Resource flow, ID3D12Resource noise)
	{
		WriteTexture2DSrv(srvHeap, FoamSrvSlot, foam, foamFormat);
		WriteTexture2DSrv(srvHeap, FlowSrvSlot, flow, Format.R8G8B8A8_UNorm);
		WriteVolumeSrv(srvHeap, NoiseSrvSlot, noise, Format.R8_UNorm);
	}

	/// <summary>Writes <c>cNoiseTex2</c> at t52 and the coarse terrain height map at t53.</summary>
	public void WriteSurfInputSrvs(ID3D12DescriptorHeap srvHeap, ID3D12Resource noise01, Format noiseFormat, ID3D12Resource terrainHeight)
	{
		WriteTexture2DSrv(srvHeap, Noise01SrvSlot, noise01, noiseFormat);
		WriteTexture2DSrv(srvHeap, TerrainHeightSrvSlot, terrainHeight, Format.R32_Float);
	}

	/// <summary>Writes <c>cColorBufferCopy</c> at t57 (the opaque scene colour before the water).</summary>
	public void WriteSceneColourSrv(ID3D12DescriptorHeap srvHeap, ID3D12Resource sceneColour)
	{
		WriteTexture2DSrv(srvHeap, SceneColourSrvSlot, sceneColour, Format.R16G16B16A16_Float);
	}

	/// <summary>
	/// Writes <c>cReflectionColorMap</c> at t9 (all three mips: the water samples it at
	/// LOD = roughness = 1.0..2.25, <c>water_ocean.fx:411</c>) and <c>cReflectionDepthMap</c> at t10.
	/// The depth resource is R32_Typeless, read here as R32_Float (<c>constants_water.fxh:77</c>).
	/// </summary>
	public void WriteReflectionSrvs(ID3D12DescriptorHeap srvHeap, ID3D12Resource color, ID3D12Resource depth, uint colorMips)
	{
		WriteTexture2DSrv(srvHeap, ReflectionColorSrvSlot, color, Format.R16G16B16A16_Float, colorMips);
		WriteTexture2DSrv(srvHeap, ReflectionDepthSrvSlot, depth, Format.R32_Float);
	}

	/// <summary>Writes the surf step's two state maps and its normals map (t54..t56).</summary>
	public void WritePhysicalWaveSrvs(ID3D12DescriptorHeap srvHeap, ID3D12Resource state0, ID3D12Resource state1, ID3D12Resource normals)
	{
		WriteTexture2DSrv(srvHeap, PhysicalWaves0SrvSlot, state0, Format.R16G16B16A16_Float);
		WriteTexture2DSrv(srvHeap, PhysicalWaves1SrvSlot, state1, Format.R16G16B16A16_Float);
		WriteTexture2DSrv(srvHeap, PhysicalNormalsSrvSlot, normals, Format.R16G16B16A16_Float);
		// The two parity sets the surf step's own table binds: both slots hold the read map (see
		// PhysicalWavesReadState0SrvSlot). Written once, so no descriptor changes while a command list
		// that bound it is still in flight.
		WriteTexture2DSrv(srvHeap, PhysicalWavesReadState0SrvSlot, state0, Format.R16G16B16A16_Float);
		WriteTexture2DSrv(srvHeap, PhysicalWavesReadState0SrvSlot + 1, state0, Format.R16G16B16A16_Float);
		WriteTexture2DSrv(srvHeap, PhysicalWavesReadState1SrvSlot, state1, Format.R16G16B16A16_Float);
		WriteTexture2DSrv(srvHeap, PhysicalWavesReadState1SrvSlot + 1, state1, Format.R16G16B16A16_Float);
	}

	private void WriteTexture2DSrv(ID3D12DescriptorHeap srvHeap, int slot, ID3D12Resource resource, Format format, uint levels = 1)
	{
		_viewHeap = srvHeap;
		CpuDescriptorHandle handle = srvHeap.GetCPUDescriptorHandleForHeapStart();
		handle.Ptr += (nuint)(_device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView) * (uint)slot);
		CreateView(SlotOf(handle), resource, new ShaderResourceViewDescription
		{
			Format = format,
			ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
			Shader4ComponentMapping = 5768,
			Texture2D = new Texture2DShaderResourceView { MostDetailedMip = 0, MipLevels = levels },
		}, handle);
	}

	/// <summary>Writes the two volume SRVs the pass samples at t41/t42.</summary>
	public void WriteWaveSrvs(ID3D12DescriptorHeap srvHeap, ID3D12Resource xz, ID3D12Resource y, Format format)
	{
		WriteVolumeSrv(srvHeap, WaveXZSrvSlot, xz, format);
		WriteVolumeSrv(srvHeap, WaveYSrvSlot, y, format);
	}

	public void WriteVolumeSrv(ID3D12DescriptorHeap srvHeap, int slot, ID3D12Resource resource, Format format)
	{
		_viewHeap = srvHeap;
		CpuDescriptorHandle handle = srvHeap.GetCPUDescriptorHandleForHeapStart();
		handle.Ptr += (nuint)(_device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView) * (uint)slot);
		CreateView(SlotOf(handle), resource, new ShaderResourceViewDescription
		{
			Format = format,
			ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture3D,
			Shader4ComponentMapping = 5768,
			Texture3D = new Texture3DShaderResourceView { MostDetailedMip = 0, MipLevels = 1 },
		}, handle);
	}

	public void Dispose()
	{
		_waveXZ?.Dispose();
		_waveY?.Dispose();
	}
}



