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
/// The water surface pass: the engine's patch cascade displaced by the shipped vertex stage
/// (<c>vsWaterFFT</c>, Shaders/WaterPatch.hlsl) and shaded by the shipped pixel stage
/// (<c>psWaterFFT</c>, Water.hlsl) from the shipped values the viewer has - the ambient document's
/// water colours, the island's <c>WaterInfos</c> grid, the scene depth, the FFT chain's displacement
/// and gradient maps, and the two shipped small-wave volumes <c>waves_small_xz.dds</c> /
/// <c>waves_small_y.dds</c> (512x512x48 BC6H_SF16).
///
/// <para>
/// The shader is a port of <c>data/shaders/fx/water_ocean.fx</c>, not the shipped bytecode; every
/// term it evaluates carries its shipped line. What the engine generates at run time and the
/// installation does not store (the sky cube, the prop visibility map, the underwater height map, the
/// water shadow map) is printed by <see cref="Load"/> / <see cref="ReportPatchOmissions"/> as a
/// <c>RenderOmission</c> and is not faked here.
/// </para>
///
/// <para>
/// The wave clock is the viewer's single scene clock: <c>cWaveTime</c> advances by
/// <c>dt_ms / 1000 * 0.1</c> (<c>0x141daa5b0</c>: <c>141daa5ea ADDSS XMM0,[RCX+0x40]</c> after
/// <c>DIVSS 1000</c> and <c>MULSS 0.1</c>), so it is 1x scene time scaled by the engine's own 0.1.
/// </para>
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
	public const int RiverFlowSrvSlot = 180;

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

	/// <summary>Descriptors the pass's single table spans: t40..t57 (18 contiguous heap slots 162..179).</summary>
	private const int TableDescriptors = 19;

	/// <summary>Where the reflection table's two descriptors start inside the table: heap slot 162 + 23 = 185.</summary>
	private const int ReflectionTableOffset = ReflectionColorSrvSlot - InfoSrvSlot;

	private const int VertexStride = 12;
	private const int FrameSlotBytes = 768;

	/// <summary>Dwords of the camera block the pass uploads at b0 (the terrain layout, 0..59).</summary>
	private const int CameraConstants = 60;

	/// <summary>A CBV's GPU VA has to be 256-byte aligned.</summary>
	private const int CameraBlockBytes = 256;
	private const int FrameCount = Dx12Viewer.FrameCount;
	private const int ConstantFloats = 152; // 52 water fields + 28 cbScattering + 20 shadow-tail dwords + 20 wave/wind fields + 8 surf fields + 8 river-flow fields + 8 (riverFlowFlags + cCamDirection) + 4 (waterTerrain) + 4 (waterSky)

	private readonly ID3D12Device _device;

	/// <summary>
	/// The session's render path: it decides the reflected-sky source and names the wave simulation in
	/// the load line. Passed in by <c>Dx12Viewer</c>, never re-derived here.
	/// </summary>
	private readonly RenderPath _renderPath;

	/// <summary>
	/// This session's water stencil scheme; the viewer sets it from <see cref="RenderPath.Game"/> before
	/// any PSO is created. The two games do not share the bits (<see cref="WaterStencil"/>), so the
	/// PSOs and every per-draw <c>OMSetStencilRef</c> read this property, never a constant.
	/// </summary>
	public WaterStencil Stencil { get; set; } = WaterStencil.Anno1800;
	private ID3D12Resource? _quad;
	private uint _quadVertices;
	private ID3D12Resource? _camera;
	private ID3D12Resource? _constants;
	private ID3D12Resource? _waveXZ;
	private ID3D12Resource? _waveY;
	private ID3D12Resource? _riverVertices;
	private ID3D12Resource? _riverIndices;
	private uint _riverIndexCount;
	private uint _riverVertexBytes;
	private int _riverCount;
	private Vector3 _shallow;
	private float _viewDepth;
	private Vector4 _footprint;
	private bool _waterInfosBound;
	private bool _wavesBound;
	private bool _perlinBound;
	private bool _reflectionBound;
	private float _lightDepth;
	private float _absorption;
	private float _waveTexel = 1f;
	private OceanFftConstants? _fft;

	/// <summary>
	/// The ocean surface geometry: the engine's camera-centred quadtree of 8/16/32/64/128 m patches
	/// over one shared 129x129 vertex grid (Water/OceanPatchMesh.cs). Created by <see cref="Load"/>.
	/// </summary>
	private OceanPatchMesh? _patches;

	/// <summary>Per-patch callback <see cref="OceanPatchMesh.Record"/> calls before each draw.</summary>
	private Action<ID3D12GraphicsCommandList, OceanPatch>? _writePatch;

	/// <summary>16 dwords of b2, reused so a per-patch draw allocates nothing.</summary>
	private readonly float[] _patchConstants = new float[PatchConstantDwords];

	/// <summary>This frame's eye, camera block dwords 32..34 (Water.hlsl:22).</summary>
	private Vector3 _eye;

	/// <summary>This frame's view x projection, for the patch cull.</summary>
	private Matrix4x4 _viewProjection;

	private float _farPlane;
	private int _patchDraws;
	private bool _noCoverageReported;

	/// <summary>Set once <see cref="ReportSkyReflection"/> has printed its one-shot line.</summary>
	private bool _skyReflectionReported;

	/// <summary>
	/// True when the session's render path reflects the frame's own sky (Anno 117's physical atmosphere)
	/// into this surface rather than 1800's cbScattering block. Set every frame by <c>Dx12Viewer</c> from
	/// <see cref="RenderPath.WaterSky"/>; false on 1800, where nothing changes.
	/// </summary>
	private bool _skyFromFrame;

	/// <summary>Which sky source the session's render path names; null until the first frame sets it.</summary>
	private WaterSkySource? _waterSky;

	/// <summary>
	/// Selects the reflected-sky source from the session's <see cref="RenderPath.WaterSky"/>.
	/// <paramref name="frameSkyReady"/> is the physical precondition that the session's sky pass wrote
	/// its image this frame - it is not the selector. Asking for a source this session's path does not
	/// have throws with the capability's name (<see cref="RenderPath.Require"/>).
	/// </summary>
	public void SetSkyFromFrame(WaterSkySource source, bool frameSkyReady)
	{
		_renderPath.Require(source == WaterSkySource.FrameSky ? RenderPathCapability.FrameWaterSky : RenderPathCapability.CbScatteringWaterSky);
		bool fromFrame = source == WaterSkySource.FrameSky && frameSkyReady;
		if (_waterSky == source && fromFrame == _skyFromFrame)
		{
			return;
		}
		if (_waterSky != source)
		{
			Console.WriteLine(source == WaterSkySource.FrameSky
				? "water    reflected sky: this frame's own sky (the session's atmosphere pass), sampled along the reflected view"
				: "water    reflected sky: cbScattering (1800's scattering graphs), evaluated along the reflected view");
			_waterSky = source;
		}
		_skyFromFrame = fromFrame;
	}
	private (int Leaves, int Draws, int Culled, int Dry)? _patchSignature;
	private string _patchLine = string.Empty;

	/// <summary>b2: this patch's <c>cMtxOceanLocal * cMtxOceanWorld</c> (WaterPatch.hlsl).</summary>
	private const int PatchConstantsRoot = 4;

	private const int PatchConstantDwords = 16;

	public ID3D12RootSignature RootSignature { get; }

	public ID3D12PipelineState? Pipeline { get; set; }

	/// <summary>The river ribbon PSO (same root signature and constants, a different vertex layout).</summary>
	public ID3D12PipelineState? RiverPipeline { get; set; }

	/// <summary>
	/// The river technique's pass 0 (<c>water_inland_water.fx:1424-1442</c>): clears the ocean's depth
	/// where the water stencil bit is set, before the ribbon itself is drawn. Null when no river was
	/// built, so <see cref="DrawRivers"/> skips both passes.
	/// </summary>
	public ID3D12PipelineState? RiverClearDepthPipeline { get; set; }

	public bool HasRivers => _riverIndices != null && _riverIndexCount > 0 && RiverPipeline != null;

	/// <summary>The island footprint (minX, minZ, maxX, maxZ): cWaterInfoMap's world extent.</summary>
	public Vector4 Footprint => _footprint;

	/// <summary>True when the island's <c>WaterInfos</c> grid is bound at t40.</summary>
	public bool WaterInfosBound => _waterInfosBound;

	/// <summary><c>cDisplacementScale</c> of cbOceanFFT, the surf step's displacement scale.</summary>
	public float FftDisplacementScale => _fft?.DisplacementScale ?? 0f;

	/// <summary><c>cUVScale</c> of cbOceanFFT, the surf step's wave coordinate scale.</summary>
	public float FftUvScale => _fft?.UVScale ?? 0f;

	public Vector3 DeepColour { get; private set; }

	public bool HasWater => _patches != null && _constants != null;

	/// <summary>Read-only: the ocean patch cascade (the water inspector picks against its visible leaves).</summary>
	internal OceanPatchMesh? Patches => _patches;

	public WaterPass(ID3D12Device device, RenderPath renderPath)
	{
		_device = device;
		_renderPath = renderPath;
		RootSignature = CreateRootSignature(device);
	}

	public void SetWaterInfosBound(bool bound) => _waterInfosBound = bound;

	/// <summary>
	/// True once the planar reflection map and its depth are bound and sampled at t9/t10. It is the
	/// shader's <c>waterEdge.y</c> flag (<c>water_ocean.fx:403</c> <c>#ifdef ENABLE_REFLECTION_MAP</c>):
	/// false keeps the sky-scattering reflection and the omission that says so.
	/// </summary>
	public void SetReflectionBound(bool bound) => _reflectionBound = bound;

	/// <summary>True when the planar reflection map is bound and sampled (t9/t10).</summary>
	public bool ReflectionBound => _reflectionBound;

	/// <summary>
	/// Uploads the surface geometry, the constants and the water plane's shipped values. The geometry
	/// is no longer a quad: it is the engine's camera-centred quadtree of 8/16/32/64/128 m patches over
	/// one shared 129x129 vertex grid (<see cref="OceanPatchMesh"/>), drawn by
	/// <c>WaterPatch.hlsl</c>'s vertex stage and shaded by <c>Water.hlsl</c>'s <c>WaterPS</c>.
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
		// The wave simulation named here is the session's render path, so the line never claims the
		// other game's spectrum.
		Console.WriteLine(_renderPath.Spectrum switch
		{
			OceanSpectrumModel.ShippedDxbcChain =>
				"water    surface: the shading is WaterPS (psWaterFFT); the wave simulation feeding it is the game's own FFT compute chain (Rendering/ShippedOceanFftChain); the displacement is vsWaterFFT's, applied per vertex in WaterPatch.hlsl (:148-160, :164-183), and the gradient-fed normal is psWaterFFT's (:248-308)",
			OceanSpectrumModel.Spectrum117 =>
				"water    surface: the shading is WaterPS (psWaterFFT); the wave simulation feeding it is this session's <CoastalWave*>/<OffshoreWave*> spectrum (Rendering/OceanSpectrum117) integrated by the viewer's compute chain (Shaders/Ocean117.hlsl, dispatched from Rendering/OceanWaves117.cs - a transcription of ocean_simulation.fx's initialiser, H(t) product and gradient pass, because this install's ocean_simulation.fx has no resolvable .fxo variant and its own chain targets eight-slice band arrays with a different consumer); the displacement is vsWaterFFT's, applied per vertex in WaterPatch.hlsl (:148-160, :164-183), and the gradient-fed normal is psWaterFFT's (:248-308)",
			_ => throw new InvalidOperationException("render path: no ocean spectrum")
		});
		Console.WriteLine("water    surface geometry: the engine's camera-centred quadtree of 8/16/32/64/128 m patches over one shared 129x129 vertex grid (water_ocean.fx:85-86, docs/anno1800/water/ANNO1800-WATER.md (old OCEAN) 0.0 #3 and 0.0 #16), displaced per vertex by Shaders/WaterPatch.hlsl's WaterPatchVS (vsWaterFFT) and shaded by Shaders/Water.hlsl's WaterPS (psWaterFFT); both entry points compile from one translation unit, so the wave field that moves the vertex is the one the pixel stage samples");
		// The patch cascade is the surface. Its geometry file is Water/OceanPatchMesh.cs; this pass owns
		// the per-patch constant (b2) and the frustum cull, and nothing else about the ocean changes:
		// the FFT maps, the wave amplitudes, the colours and cUVBase = 0 are the frame's.
		int waterCells = WaterQuality.GridCells(WaterQuality.Tier);
		_patches = new OceanPatchMesh(_device, waterCells);
		Log.Info("water.quality", $"water    grid: {waterCells} cells per side (settings+0xfc, applier 0x14f8dc270) for Water tier {WaterQuality.Tier?.ToString() ?? "not selected (the captured tier-2 128)"}; shared {waterCells + 1}x{waterCells + 1} vertex grid");
		_patches.Cull = CullPatch;
		_writePatch = (list, patch) => WritePatchMatrix(list, patch.LocalToWorld);
		if (QuadArm)
		{
			// Diagnostic A/B arm: the pre-patch surface, one camera-centred quad scaled to the far
			// plane by b2 instead of the cascade. Same pixel stage, same footprint, so a frame diff
			// isolates the tessellation.
			Vector3[] corners =
			[
				new(-1f, 0f, -1f), new(1f, 0f, -1f), new(1f, 0f, 1f),
				new(-1f, 0f, -1f), new(1f, 0f, 1f), new(-1f, 0f, 1f),
			];
			_quad = GpuUpload.CreateBuffer(_device, (ulong)corners.Length * VertexStride);
			Span<Vector3> destination = _quad.Map<Vector3>(0, corners.Length);
			corners.AsSpan().CopyTo(destination);
			_quad.Unmap(0);
			_quadVertices = (uint)corners.Length;
			Console.WriteLine("water    surface geometry: ISLAND_WATER_QUAD=1 (diagnostic) - the pre-patch single camera-centred quad is drawn instead of the 8/16/32/64/128 m patch cascade; same pixel stage, same far-plane footprint, so this is the A/B arm and not a rendering option");
		}
		_constants = GpuUpload.CreateBuffer(_device, FrameSlotBytes * FrameCount);
		_camera = GpuUpload.CreateBuffer(_device, CameraBlockBytes * FrameCount);
		ReportPatchOmissions();
	}

	/// <summary>
	/// Diagnostic (<c>ISLAND_WATER_QUAD=1</c>): draw the single camera-centred quad the viewer had
	/// before the patch cascade, so a with/without frame diff isolates the tessellation. It is the A/B
	/// arm, not a rendering option.
	/// </summary>
	private static readonly bool QuadArm = ViewerSwitches.WaterQuad;

	/// <summary>
	/// The parts of the engine's per-patch ocean the viewer cannot reproduce, printed once at load.
	/// Each is a fact about this port, not a stand-in value: the log says which selection step is
	/// missing so a patch count that disagrees with the capture is never mistaken for the engine's.
	/// </summary>
	private static void ReportPatchOmissions()
	{
		// The dry-patch cull is wired by SetIslandFootprint, which runs immediately after Load on every
		// path that creates the cascade: it either installs the cull from the island's own
		// GameSessionManager/WorldManager/Water mask or reports that the mask is absent (the omission
		// is emitted there, so it is never reported for a run that does apply the cull).
		Log.Omission("RO-WATER-PATCH", "water.patch.seams",
			"the engine's patch joins are a separate no-cull triangle list, technique 1, 15 of its 161 surface draws (docs/anno1800/water/ANNO1800-WATER.md (old OCEAN) 0.0 #4 and .2.3); the 288/570-index seam packing is not established, so the cascade is drawn as technique 0's shared grid with the 2:1 edge stitch OceanPatchMesh.BuildIndices builds (INFERRED) and no separate seam draw is issued");
		Log.Omission("RO-WATER-PATCH", "water.patch.visibilityblock",
			"vsWaterFFT damps the waves where buildings stand: water_ocean.fx:107-113 multiplies the wave-depth blend and the perlin amplitude by wavesBlockedByBuildings = 1 - cPropBlurredVisibilityTex.a (a blurred prop-visibility map, sampled with cTerrainSize.zw). The viewer has no prop-visibility texture, so the neutral 1.0 is used - nothing damps the waves - and the displacement under a coastal building is the open-sea one");
		Log.Omission("RO-WATER-PATCH", "water.patch.underwater",
			"vsWaterFFT re-writes WaterInfos.r from cUnderwaterHeightMap (water_ocean.fx:115-126) so hills under the sea show through the water; that map has no producer in the installation state the viewer reads, so the water-info depth is the shipped grid's own r channel in both stages (the pixel stage has never had it either)");
		Log.Omission("RO-WATER-PATCH", "water.patch.extent",
			"the cascade's own extent is not recovered (the engine's level clamp is watermgr+0x1fc - 2, renderer.c:463091, with a 4.0 LOD distance factor per level, docs/anno1800/water/ANNO1800-WATER.md (old OCEAN) .5.3); the viewer runs the rule over the camera far plane - the footprint rule the single quad used - so the sea keeps its extent and the quadtree's own 128 m grid decides where the levels stop");
	}

	public void SetIslandFootprint(TerrainMesh terrain)
	{
		_footprint = new Vector4(0f, 0f, terrain.GridWorldX, terrain.GridWorldZ);
		// The ocean cascade's dry-patch cull, in three arms:
		// 1. default — the island's own terrain heights (WaterDryCells, a viewer rendering rule: the
		//    engine's dry predicate is NOT FOUND, ANNO1800-WATER.md §A13.3 records only that patches
		//    over land are absent in captures). A patch is drawn unless every 8 m cell it covers has
		//    all of its height samples above the sea plane, so a partially wet patch is never cut.
		// 2. ISLAND_WATER_DRY_OFF=1 — no cull (the A/B arm that proves the cull changes no visible pixel).
		// 3. ISLAND_WATER_DRYCULL=1 — the diagnostic gameplay-mask arm: WorldManager/Water is the
		//    navigation mask, whose land bit also covers shallow non-navigable sea, so it cuts wet
		//    patches (straight patch-edge cuts on campaign_colony01_prosperity_01).
		if (_patches == null)
		{
			return;
		}
		if (ViewerSwitches.WaterDryOff)
		{
			_patches.DryCull = null;
			Log.Omission("RO-WATER-PATCH", "water.patch.drycull.off",
				"the ocean quadtree's dry-patch cull is disabled by ISLAND_WATER_DRY_OFF=1 (A/B arm): every leaf of the cascade is drawn");
			return;
		}
		if (!ViewerSwitches.WaterDryCull)
		{
			if (WaterDryCells.Build(terrain, out string why) is { } dry)
			{
				_patches.DryCull = dry.IsDry;
				Console.WriteLine($"water    dry-patch cull on (viewer rule): {dry.Describe()}; the engine's dry predicate is NOT FOUND, so the test is the island's own terrain height against the sea plane and a patch is drawn unless every cell it covers is dry");
				return;
			}
			_patches.DryCull = null;
			Log.Omission("RO-WATER-PATCH", "water.patch.drycull.height",
				$"the ocean quadtree's dry-patch cull is not applied for this island: {why}, so there is no height to classify a patch against and every leaf of the cascade is drawn");
			return;
		}
		if (terrain.WorldWater is { } mask && mask.Width > 0 && mask.Height > 0 && mask.Data.Length > 0
			&& terrain.GridWorldX > 0f && terrain.GridWorldZ > 0f && _patches != null)
		{
			_patches.DryCull = (min, max) => IsDryPatch(mask, terrain.GridWorldX, terrain.GridWorldZ, min, max);
			long cells = (long)mask.Width * mask.Height;
			long land = 0;
			foreach (byte b in mask.Data)
			{
				land += System.Numerics.BitOperations.PopCount(b);
			}
			Console.WriteLine($"water    dry-patch cull on: WorldManager/Water {mask.Width}x{mask.Height} 1 bit per world unit over {terrain.GridWorldX:0.#}x{terrain.GridWorldZ:0.#} m, {100.0 * land / cells:0.#}% land (bit 1 = land); patches entirely over land are skipped");
			return;
		}
		Log.Omission("RO-WATER-PATCH", "water.patch.drycull",
			$"the ocean quadtree's dry-patch cull (docs/anno1800/water/ANNO1800-WATER.md (old OCEAN) 0.0 #16: patches entirely over land are culled) is not applied for this island: its GameSessionManager/WorldManager/Water mask {(terrain.WorldWater is null ? "is not shipped" : "is empty")}, so every leaf of the cascade is drawn and the printed patch count is the tree's full set, not the engine's visible set");
	}

	/// <summary>
	/// The engine's dry-patch rule for one patch rectangle: true when <b>every</b> cell it covers is
	/// land. The mask is 1 bit per world unit, LSB-first, bit index <c>z * width + x</c>, 1 = land
	/// (measured: the island rect's four corners read 0, the centre 1 on <c>moderate_l_01</c>).
	/// </summary>
	private static bool IsDryPatch(WaterGrid mask, float worldX, float worldZ, Vector2 min, Vector2 max)
	{
		int w = mask.Width, h = mask.Height;
		float scaleX = w / worldX, scaleZ = h / worldZ;
		int x0 = Math.Clamp((int)MathF.Floor(min.X * scaleX), 0, w - 1);
		int x1 = Math.Clamp((int)MathF.Ceiling(max.X * scaleX) - 1, 0, w - 1);
		int z0 = Math.Clamp((int)MathF.Floor(min.Y * scaleZ), 0, h - 1);
		int z1 = Math.Clamp((int)MathF.Ceiling(max.Y * scaleZ) - 1, 0, h - 1);
		for (int z = z0; z <= z1; z++)
		{
			for (int x = x0; x <= x1; x++)
			{
				int bit = z * w + x;
				int index = bit >> 3;
				if (index < mask.Data.Length && (mask.Data[index] & (1 << (bit & 7))) == 0)
				{
					return false;
				}
			}
		}
		return true;
	}

	/// <summary>Uploads the river ribbon mesh built by <see cref="RiverMesh.Build"/>.</summary>
	public void LoadRivers(RiverMesh mesh)
	{
		_riverCount = mesh.Rivers;
		if (mesh.Indices.Length == 0 || mesh.Vertices.Length == 0)
		{
			return;
		}
		_riverVertices = GpuUpload.CreateBuffer(_device, (ulong)mesh.Vertices.Length * RiverMesh.Stride);
		_riverVertexBytes = (uint)(mesh.Vertices.Length * RiverMesh.Stride);
		Span<RiverVertex> vertices = _riverVertices.Map<RiverVertex>(0, mesh.Vertices.Length);
		mesh.Vertices.AsSpan().CopyTo(vertices);
		_riverVertices.Unmap(0);
		_riverIndices = GpuUpload.CreateBuffer(_device, (ulong)mesh.Indices.Length * 4);
		Span<uint> indices = _riverIndices.Map<uint>(0, mesh.Indices.Length);
		mesh.Indices.AsSpan().CopyTo(indices);
		_riverIndices.Unmap(0);
		_riverIndexCount = (uint)mesh.Indices.Length;
		if (mesh.Vertices.Length > 0)
		{
			float minY = float.MaxValue, maxY = float.MinValue;
			float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
			foreach (RiverVertex vertex in mesh.Vertices)
			{
				minY = MathF.Min(minY, vertex.Position.Y);
				maxY = MathF.Max(maxY, vertex.Position.Y);
				minX = MathF.Min(minX, vertex.Position.X);
				maxX = MathF.Max(maxX, vertex.Position.X);
				minZ = MathF.Min(minZ, vertex.Position.Z);
				maxZ = MathF.Max(maxZ, vertex.Position.Z);
			}
			// The ribbon is the shipped BezierCurve flattened by the engine's own tessellator rule
			// (Water/RiverSpline.cs: flatness 0.001 |1 - cos| at [0x14550d460], minimum arm 0.1 WS at
			// [0x14550d580], de Casteljau at t = 0.5, two vertices per flattened point), so a knot
			// interval is a polyline through the cubic and not a chord. Its height is the curve's own y,
			// which equals the knot's y at the knots. The bounds below are therefore the drawn surface's.
			Console.WriteLine($"water    inland ribbon bounds: x {minX:0.#}..{maxX:0.#}  y {minY:0.##}..{maxY:0.##}  z {minZ:0.#}..{maxZ:0.#} (world metres, over the drawn vertices: the shipped BezierCurve flattened by the engine's tessellator rule, Water/RiverSpline.cs, not a chord between knots - measured on colony01_l_06_river_01 the flattening takes 216 chord vertices to 888 and drops the max deviation from the shipped cubic from 0.478 to 0.0776 world units)");
		}
	}

	/// <summary>Binds the two uploaded wave volumes (or keeps the 1x1 fallback when one did not resolve).</summary>
	public void SetWaveVolumes(ID3D12Resource? xz, ID3D12Resource? y, float texel)
	{
		_waveXZ = xz;
		_waveY = y;
		_wavesBound = xz != null && y != null;
		if (_wavesBound)
		{
			_waveTexel = texel;
		}
	}

	public bool WavesBound => _wavesBound;

	/// <summary>True when the ocean FFT chain's displacement and gradient maps are bound (t48..t51).</summary>

	/// <summary>True when <c>cPerlinNoiseTex</c> resolved (t51).</summary>
	public void SetPerlinBound(bool bound) => _perlinBound = bound;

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
	/// starts at 0, and the caller reports any other origin. <c>cWaterCausticsOffset</c> and
	/// <c>cWaterInfoDebugMode</c> are left 0: their writer is not traced, and the caller prints that.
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

	/// <summary>
	/// One surface draw location. The caller has bound the scene RTV <b>and the frame DSV</b> and
	/// cleared both; the surface samples the depth <b>copy</b> at t7 and writes the water stencil bit
	/// (ref 5, write mask 4) into the frame depth. The sea is drawn as the patch cascade, each patch
	/// with its own transform in b2; everything the pixel stage reads is the frame's, written once by
	/// <see cref="WriteConstants"/>.
	/// </summary>
	public void Draw(
		ID3D12GraphicsCommandList commandList,
		ID3D12DescriptorHeap srvHeap,
		float[] cameraConstants,
		Matrix4x4 viewProjection,
		int width,
		int height,
		float farPlane,
		Vector3 lightDirection,
		Vector3 cameraDirection,
		double sceneSeconds,
		ReadOnlySpan<float> scattering,
		int frameIndex,
		bool drawGeometry = true)
	{
		if (Pipeline == null || _patches == null)
		{
			return;
		}
		WriteConstants(viewProjection, width, height, farPlane, lightDirection, cameraDirection, sceneSeconds, scattering, frameIndex);
		ReportSkyReflection(scattering);
		commandList.SetGraphicsRootSignature(RootSignature);
		commandList.SetDescriptorHeaps(srvHeap);
		// t7 is the depth copy, not the live target (see DepthCopySrvSlot): the DSV is bound for this draw.
		commandList.SetGraphicsRootDescriptorTable(1, HeapSlot(srvHeap, DepthCopySrvSlot));
		commandList.SetGraphicsRootConstantBufferView(2, _constants!.GPUVirtualAddress + (ulong)(FrameSlot(frameIndex) * FrameSlotBytes));
		commandList.SetGraphicsRootDescriptorTable(3, HeapSlot(srvHeap, InfoSrvSlot));
		commandList.SetPipelineState(Pipeline);
		// water_ocean.fx:1239 StencilRef = WATER_CUTOUT_STENCIL_REF | WATER_STENCIL_REF: the reference is
		// per draw, never a PSO field. The test is (stencil & 1) != 1 and the pass REPLACEs bit 2.
		commandList.OMSetStencilRef((uint)Stencil.OceanRef);
		WriteCameraBlock(cameraConstants, frameIndex);
		commandList.SetGraphicsRootConstantBufferView(0, _camera!.GPUVirtualAddress + (ulong)(FrameSlot(frameIndex) * CameraBlockBytes));
		if (drawGeometry)
		{
			DrawPatches(commandList, cameraConstants, viewProjection, farPlane);
		}
	}

	/// <summary>
	/// One-shot report for the case where the surface has no sky to reflect. <c>Water.hlsl</c>'s
	/// reflection is the ambient document's scattering function evaluated along the reflected view
	/// (the port's substitute for the engine's <c>cSkyRenderTarget</c>, which always holds the sky).
	/// When that block is the neutral identity - zenith and horizon colour both 0, which is what
	/// <c>Dx12Viewer.FillNeutralScattering</c> writes for a game whose ambient document has no 1800
	/// scattering graphs - the reflection has no radiance, and the shader keeps the surface's own
	/// colour instead of replacing the open sea with black at grazing angles. Printed so the frame is
	/// never read as "the reflected sky is black by design".
	/// </summary>
	private void ReportSkyReflection(ReadOnlySpan<float> scattering)
	{
		if (_skyReflectionReported || scattering.Length < 7)
		{
			return;
		}
		_skyReflectionReported = true;
		if (_skyFromFrame)
		{
			// The session's own sky is drawn into this frame (117's PhysicalSkyPS): the reflected sky is
			// that image read along the reflected view (Water.hlsl waterSky.x), so the neutral cbScattering
			// block is not consulted and nothing is omitted here.
			Log.Info("water.reflection.sky",
				"water reflection: the reflected sky is this frame's own sky (the session's physical-atmosphere pass, PhysicalSkyPS = fx/sky.fx:853-927 SkyRadiance/SampleAtmosphere), sampled along the reflected view direction as the stand-in for cSkyRenderTarget; the planar reflection map at t9/t10 still wins wherever it holds terrain");
			return;
		}
		float radiance = MathF.Abs(scattering[0]) + MathF.Abs(scattering[1]) + MathF.Abs(scattering[2])
			+ MathF.Abs(scattering[4]) + MathF.Abs(scattering[5]) + MathF.Abs(scattering[6]);
		if (radiance > 1e-6f)
		{
			return;
		}
		Log.Omission("RO-WATER", "water.reflection.sky-absent",
			"water reflection: cbScattering is the neutral identity (cScatteringZenithColor and cScatteringHorizonColor both 0, Dx12Viewer.FillNeutralScattering) and no physical-atmosphere sky is drawn this frame, i.e. this session's ambient document carries no 1800 scattering block - Anno 117 ships <PhysicalAtmosphere> instead, and its atmosphere is reported separately as not implemented. The engine's cSkyRenderTarget always holds the sky, so the shipped reflection never subtracts it; here Water.hlsl keeps the surface's own shaded colour where the reflected sky would be 0 (and the planar map still contributes where it has terrain), so the open sea keeps its shipped < WaterColorDeep > instead of turning black at grazing angles. When the session's sky supplies radiance the shipped expression runs unchanged");
	}

	/// <summary>
	/// Uploads the 60-dword camera block <see cref="Dx12Viewer"/> hands every pass (the layout
	/// <c>Water.hlsl</c>'s <c>Camera</c> cbuffer declares, and the one the terrain shader keeps at
	/// indices 0..59) to this pass's root CBV. It is the same array the terrain uploads; the only
	/// difference is that a CBV leaves the root signature room for b2.
	/// </summary>
	private void WriteCameraBlock(float[] cameraConstants, int frameIndex)
	{
		Span<float> target = _camera!.Map<float>(0, (CameraBlockBytes / sizeof(float)) * FrameCount)
			.Slice(FrameSlot(frameIndex) * (CameraBlockBytes / sizeof(float)), CameraConstants);
		cameraConstants.AsSpan(0, CameraConstants).CopyTo(target);
		_camera.Unmap(0);
	}

	/// <summary>
	/// Rebuilds this frame's patch list and issues one 1-instance draw per visible patch. The
	/// quadtree is world-aligned and rebuilt only when the eye crosses a 128 m cell, so the
	/// tessellation does not swim with the camera; the cull runs every frame because that is the
	/// cheap part.
	///
	/// <para>
	/// Coverage is the camera far plane: the same footprint rule the single camera-centred quad used
	/// (<c>Water.hlsl</c>'s <c>WaterVS</c> scaled the quad by <c>waterEdge.z</c>, the far plane), so the
	/// ocean is still unbounded and there is no separate far-field surface to seam against. The
	/// quadtree's square is <c>ceil(far / 128) * 128</c> half-extent, i.e. always at least the far
	/// square around its 128 m grid origin, and the frustum only reaches 0.58 x far sideways, so the
	/// visible sea is covered with no edge on screen.
	/// </para>
	/// </summary>
	private void DrawPatches(ID3D12GraphicsCommandList commandList, float[] cameraConstants, Matrix4x4 viewProjection, float farPlane)
	{
		// cameraPosition is b0 dwords 32..34 (Water.hlsl:22 / Dx12Viewer.BuildConstants): the same
		// block the pixel stage reconstructs its eye ray and its scattering from, so the patch draw
		// reads it instead of taking a second copy of the camera.
		_eye = new Vector3(cameraConstants[32], cameraConstants[33], cameraConstants[34]);
		_viewProjection = viewProjection;
		_farPlane = farPlane;
		if (QuadArm)
		{
			DrawQuad(commandList);
			return;
		}
		if (!(farPlane > 0f) || !float.IsFinite(farPlane))
		{
			if (!_noCoverageReported)
			{
				_noCoverageReported = true;
				Log.NotFound("NF-WATER-PATCH", "water.patch.coverage", $"the camera far plane reads {farPlane}, so the cascade has no extent to cover; the sea is not drawn");
			}
			return;
		}
		_patches!.Update(_eye, farPlane);
		_patchDraws = _patches.Record(commandList, _writePatch);
		ReportPatches();
	}

	/// <summary>
	/// The patch cascade for a caller that owns the root signature, PSO and per-patch constants:
	/// rebuilds the visible list from the same eye/frustum the ported path uses, then hands every patch
	/// to <paramref name="writePerCall"/> and draws it. Used by the shipped `WaterFFT_TriStrip`/
	/// `TriList` surface, which shares this geometry but not the ported b2 block.
	/// </summary>
	internal int RecordPatchesShipped(ID3D12GraphicsCommandList commandList, Vector3 eye, Matrix4x4 viewProjection, float farPlane, Action<IReadOnlyList<OceanPatch>>? prepare, Action<ID3D12GraphicsCommandList, OceanPatch> writePerCall)
	{
		_eye = eye;
		_viewProjection = viewProjection;
		_farPlane = farPlane;
		if (_patches == null)
		{
			return 0;
		}
		_patches.Update(_eye, farPlane);
		// One map for the whole frame's per-call blocks: the visible list is known here, before Record
		// draws. Mapping per patch cost ~331 Map/Unmap pairs per frame in the first shipped pass.
		prepare?.Invoke(_patches.Patches);
		_patchDraws = _patches.Record(commandList, writePerCall, shippedVertices: true);
		ReportPatches();
		return _patchDraws;
	}

	/// <summary>
	/// The pre-patch surface for the A/B arm: one quad of unit corners at sea level, scaled to the far
	/// plane by b2 and centred by the eye, which is what <c>Water.hlsl</c>'s <c>WaterVS</c> used to do
	/// with <c>cameraPosition</c> and <c>waterEdge.z</c>.
	/// </summary>
	private void DrawQuad(ID3D12GraphicsCommandList commandList)
	{
		Matrix4x4 local = Matrix4x4.CreateScale(_farPlane, 1f, _farPlane)
			* Matrix4x4.CreateTranslation(_eye.X, 0f, _eye.Z);
		WritePatchMatrix(commandList, local);
		commandList.IASetVertexBuffers(0, new VertexBufferView(_quad!.GPUVirtualAddress, (uint)(_quadVertices * VertexStride), (uint)VertexStride));
		commandList.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleList);
		commandList.DrawInstanced(_quadVertices, 1, 0, 0);
	}

	/// <summary>
	/// Conservative frustum cull for the cascade: a patch is skipped only when all four of its
	/// sea-level corners lie outside one clip plane, and never when a corner is at or behind the eye
	/// (there the side planes do not bound the rectangle). So no patch that can put a pixel on screen
	/// is dropped, and the sea keeps the coverage of the quad this replaces.
	/// </summary>
	private bool CullPatch(OceanPatch patch)
	{
		Vector4 nearLeft = Vector4.Transform(new Vector4(patch.MinX, 0f, patch.MinZ, 1f), _viewProjection);
		Vector4 nearRight = Vector4.Transform(new Vector4(patch.MaxX, 0f, patch.MinZ, 1f), _viewProjection);
		Vector4 farRight = Vector4.Transform(new Vector4(patch.MaxX, 0f, patch.MaxZ, 1f), _viewProjection);
		Vector4 farLeft = Vector4.Transform(new Vector4(patch.MinX, 0f, patch.MaxZ, 1f), _viewProjection);
		Span<Vector4> corners = [nearLeft, nearRight, farRight, farLeft];
		int inFront = 0;
		bool right = true;
		bool left = true;
		bool above = true;
		bool below = true;
		bool beyond = true;
		bool beforeNear = true;
		foreach (Vector4 corner in corners)
		{
			if (corner.W <= 0f)
			{
				continue;
			}
			inFront++;
			right &= corner.X > corner.W;
			left &= corner.X < -corner.W;
			above &= corner.Y > corner.W;
			below &= corner.Y < -corner.W;
			beyond &= corner.Z > corner.W;
			beforeNear &= corner.Z < 0f;
		}
		if (inFront == 0)
		{
			return true;
		}
		if (inFront < corners.Length)
		{
			return false;
		}
		return right || left || above || below || beyond || beforeNear;
	}

	/// <summary>
	/// Writes one patch's <c>cMtxOceanLocal * cMtxOceanWorld</c> into b2 (WaterPatch.hlsl). Row-major,
	/// 16 dwords: the only per-patch state the surface has, so no wave amplitude, colour or uv base can
	/// vary with the patch.
	/// </summary>
	private void WritePatchMatrix(ID3D12GraphicsCommandList commandList, Matrix4x4 matrix)
	{
		Dx12Viewer.WriteMatrix(_patchConstants, 0, matrix);
		commandList.SetGraphicsRoot32BitConstants(PatchConstantsRoot, _patchConstants, 0);
	}

	/// <summary>
	/// The one line this pass prints about the surface geometry: the patch count per size, the draws,
	/// the culls and the eye-distance rule. Rebuilt only when the numbers change (the eye crossing a
	/// 128 m cell), so a still camera prints it once.
	/// </summary>
	private void ReportPatches()
	{
		if (_patches == null)
		{
			return;
		}
		(int Leaves, int Draws, int Culled, int Dry) signature = (_patches.LeafCount, _patchDraws, _patches.Culled, _patches.DryCulled);
		// The leaf set follows the camera, so it changes almost every frame; a per-change line flooded the
		// log. Log rule: print the first set, then only when the leaf or draw count moves by a quarter of
		// the last printed value (a different view, not camera jitter).
		if (_patchSignature == signature
			|| (_patchSignature is { } shown && shown.Leaves > 0
				&& Math.Abs(signature.Leaves - shown.Leaves) * 4 < shown.Leaves
				&& Math.Abs(signature.Draws - shown.Draws) * 4 < Math.Max(1, shown.Draws)))
		{
			return;
		}
		_patchSignature = signature;
		_patchLine = $"water    ocean surface: {_patches.Describe()}, coverage = the camera far plane ({_farPlane:0.#} m: the footprint rule the single quad used, so the sea is still unbounded), {_patches.Culled} culled by the frustum, {_patches.DryCulled} culled dry, {_patches.LeafCount} leaf/leaves in the tree; eye-distance rule subdivide while eye closer than {OceanPatchMesh.RingRatio:0}x P (docs/anno1800/water/ANNO1800-WATER.md (old OCEAN) 0.0 #16) over the shared {_patches.Cells + 1}x{_patches.Cells + 1} vertex grid, P in 8/16/32/64/128 m, cUVBase = 0 for every patch (world-anchored uvCoords, water.perlin.base)";
		Log.Info("water.patches", _patchLine);
	}


	/// <summary>
	/// Draws the river ribbons after <see cref="Draw"/>: the root signature, heap, descriptor table,
	/// constants and depth copy are already bound, only the PSO and the input assembler change.
	/// <para>
	/// The engine's <c>RiverDefault</c> technique is <b>two</b> passes (<c>water_inland_water.fx:1424-1442</c>):
	/// p0 <c>sbInlandWaterClearDepthOnOcean</c> (<c>vsRiverClearDepth</c>/<c>psRiverClearDepth</c>, z = w so
	/// the fragment lands on the far plane, colour write off, stencil <c>EQUAL</c> ref 4 mask 4, all
	/// operations <c>KEEP</c>) and p1 <c>sbInlandWater</c> (the river itself, stencil <c>ALWAYS</c> ref 4,
	/// write mask 4). p0 exists because the ocean has already written its own depth: without it a river
	/// mouth that the sea covers would be z-rejected. Both passes are issued here, in that order, over the
	/// whole ribbon set - the technique draws every river once per pass, not pass 0/1 per river.
	/// </para>
	/// </summary>
	public void DrawRivers(ID3D12GraphicsCommandList commandList)
	{
		if (!HasRivers)
		{
			return;
		}
		commandList.IASetVertexBuffers(0, new VertexBufferView(_riverVertices!.GPUVirtualAddress, _riverVertexBytes, RiverMesh.Stride));
		commandList.IASetIndexBuffer(_riverIndices!.GPUVirtualAddress, _riverIndexCount * 4, Format.R32_UInt);
		commandList.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleList);
		// p0: clear the ocean's depth where it marked the water stencil bit, so the river in front of it is
		// not clipped by the sea. The reference is the water bit (4) and the mask is the same bit.
		if (RiverClearDepthPipeline != null)
		{
			commandList.SetPipelineState(RiverClearDepthPipeline);
			commandList.OMSetStencilRef((uint)Stencil.WaterRef);
			commandList.DrawIndexedInstanced(_riverIndexCount, 1, 0, 0, 0);
		}
		// p1: the river. sbInlandWater (1800: ALWAYS ref 4; 117: NOT_EQUAL ref 10, read mask 2).
		commandList.SetPipelineState(RiverPipeline!);
		commandList.OMSetStencilRef((uint)Stencil.SurfaceRef);
		commandList.DrawIndexedInstanced(_riverIndexCount, 1, 0, 0, 0);
	}

	private static int FrameSlot(int frameIndex) => ((frameIndex % FrameCount) + FrameCount) % FrameCount;	private GpuDescriptorHandle HeapSlot(ID3D12DescriptorHeap heap, int slot)
	{
		GpuDescriptorHandle handle = heap.GetGPUDescriptorHandleForHeapStart();
		handle.Ptr += (ulong)(_device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView) * (uint)slot);
		return handle;
	}

	private void WriteConstants(Matrix4x4 viewProjection, int width, int height, float farPlane, Vector3 lightDirection, Vector3 cameraDirection, double sceneSeconds, ReadOnlySpan<float> scattering, int frameIndex)
	{
		Matrix4x4.Invert(viewProjection, out Matrix4x4 inverse);
		// One slot per frame in flight, and the slot the map writes must be the slot the draw binds:
		// the bind is GPUVirtualAddress + FrameSlot*FrameSlotBytes (SetGraphicsRootConstantBufferView
		// above), so the map/slice stride is FrameSlotBytes/4 floats, NOT ConstantFloats. Writing slots
		// at 0/480/960 while binding 0/512/1024 made frames 1 and 2 read shifted constants (waterDeep,
		// waterInvViewProj) and uninitialised bytes, which is the per-frame sea strobe.
		const int SlotFloats = FrameSlotBytes / sizeof(float);
		Span<float> target = _constants!.Map<float>(0, SlotFloats * FrameCount).Slice(FrameSlot(frameIndex) * SlotFloats, ConstantFloats);
		target.Clear();
		Dx12Viewer.WriteMatrix(target, 0, inverse);
		target[16] = _shallow.X;
		target[17] = _shallow.Y;
		target[18] = _shallow.Z;
		target[20] = DeepColour.X;
		target[21] = DeepColour.Y;
		target[22] = DeepColour.Z;
		target[24] = _viewDepth;
		target[25] = 0f;
		target[26] = width;
		target[27] = height;
		target[28] = _footprint.X;
		target[29] = _footprint.Y;
		target[30] = _footprint.Z;
		target[31] = _footprint.W;
		target[33] = _reflectionBound ? 1f : 0f; // waterEdge.y: the planar reflection map is bound and sampled
		target[34] = farPlane;
		target[35] = _waterInfosBound ? 1f : 0f;
		target[36] = _lightDepth;
		target[37] = _absorption;
		target[38] = lightDirection.Y;
		// cbOceanFFT (constants_water.fxh:28-42). When the FFT block exists every value is the
		// document-derived one (OceanFftConstants, built from <Wave*> and the exe's stores); without it
		// (a missing <Water> field, reported as NOT FOUND) the pass keeps the live-measured values of
		// frame100367 / frame12456 so the small-wave path reads what it did before.
		target[40] = (float)(sceneSeconds * OceanFftConstants.WaveTimeScale); // cWaveTime, 0x141daa5b0
		target[41] = _fft?.UVScale ?? 0f;
		target[42] = _fft?.UVOffset ?? 0f;
		target[43] = _fft?.DisplacementScale ?? 0f;
		target[44] = _fft?.TexelLengthX2 ?? 0f;
		target[45] = _fft?.ChoppyScale ?? 0f;
		target[46] = _fft?.GridLength ?? 0f;
		target[47] = _wavesBound ? _waveTexel : 1f;
		// Perlin far-field blend (:139-143, :260-268) and the blend band PATCH_BLEND_BEGIN/END.
		target[100] = _fft?.PerlinAmplitude.X ?? 0f;
		target[101] = _fft?.PerlinAmplitude.Y ?? 0f;
		target[102] = _fft?.PerlinAmplitude.Z ?? 0f;
		target[103] = _fft?.PerlinSize ?? 0f;
		target[104] = _fft?.PerlinOctave.X ?? 0f;
		target[105] = _fft?.PerlinOctave.Y ?? 0f;
		target[106] = _fft?.PerlinOctave.Z ?? 0f;
		target[107] = _perlinBound ? 1f : 0f;
		target[108] = _fft?.PerlinGradient.X ?? 0f;
		target[109] = _fft?.PerlinGradient.Y ?? 0f;
		target[110] = _fft?.PerlinGradient.Z ?? 0f;
		target[111] = 0f;
		target[112] = _fft?.PatchBlendBegin ?? 0f;
		target[113] = _fft?.PatchBlendEnd ?? 0f;
		// cPerlinMovement: measured from the capture (frame100367: cWaveTime 159.0618 -> (-47.7233429, 0),
		// i.e. -0.3 x cWaveTime; the doc's decode of 0x141d1af5f, now with its input established).
		target[114] = (float)(-0.3 * sceneSeconds * OceanFftConstants.WaveTimeScale);
		target[115] = 0f;
		// cLgtDirection (the capped shipped light direction, constants.fxh:128) and cLgtCamBoundActive
		// (0: the live capture reads 0 for this session, functions_water.fxh:444).
		target[116] = lightDirection.X;
		target[117] = lightDirection.Y;
		target[118] = lightDirection.Z;
		target[119] = 0f;
		// The surf map (water_ocean.fx:206 cPhysicalWaves): xy the map origin, z 1/256, w which state
		// map holds this frame's step. It stays 0 until the first step so the surface reads a 1x1
		// fallback rather than a map that was never written.
		target[120] = _physicalOrigin.X;
		target[121] = _physicalOrigin.Y;
		target[122] = _physicalInverseWorldSize;
		target[123] = _physicalParity;
		target[124] = _physicalBound ? 1f : 0f;
		// Diagnostic view (ISLAND_WATER_SURF_VIEW=1): the surface writes the surf data straight to the
		// colour target, so where the map lands on screen is visible instead of inferred.
		target[125] = _surfView ? 1f : 0f;
		// cCausticsIntensity (cbPerFrame, capture 100367 = 0.5): the region's <CausticsIntensity>,
		// water_ocean.fx:513. 0 when the document does not carry it, and water.caustics is printed.
		// ISLAND_NO_WATER_CAUSTICS=1 (diagnostic) zeroes it for the A/B frame diff.
		target[126] = _noCaustics ? 0f : _causticsIntensity;
		// Diagnostic view (ISLAND_WATER_CAUSTIC_VIEW=1): the surface writes the caustic intensity as
		// grey, so a term that reads 0 is visible instead of inferred.
		target[127] = _causticView ? 1f : 0f;
		// cClusterFlowOriginWS / cClusterFlowRecSizeWS / cClusterFlowTextureSize (water_inland_water.fx:81-89).
		target[128] = _riverFlowOrigin.X;
		target[129] = _riverFlowOrigin.Y;
		target[130] = _riverFlowReciprocal.X;
		target[131] = _riverFlowReciprocal.Y;
		target[132] = _riverFlowSize.X;
		target[133] = _riverFlowSize.Y;
		target[134] = _riverFlowBound ? 1f : 0f;
		// cCamDirection.xy of the MAIN camera block: the reflection lookup's vertical slide is
		// saturate(dot(cCamDirection.xz, normal.xz)) * 0.5 * reflectionDepth (water_ocean.fx:408).
		// Never the reflection pass's block: the engine packs +eye.y into cCamDirection there
		// (docs/anno1800/water/ANNO1800-WATER.md (old OCEAN) section 5.6.2) and the water would inherit that bug.
		target[140] = cameraDirection.X;
		target[141] = cameraDirection.Z;
		// The vertex stage's cTerrainSize.zw and the t53 bound flag (Water.hlsl SampleTerrainHeight):
		// 1 / the coarse height map's world extent, from the map's own shipped dimensions.
		target[144] = _heightReciprocal.X;
		target[145] = _heightReciprocal.Y;
		target[146] = _heightBound ? 1f : 0f;
		// waterSky.x: 1 when the session's sky is drawn by its own atmosphere pass (Anno 117's
		// PhysicalSkyPS) into this frame, so the reflected sky is that image read along the reflected
		// view instead of 1800's cbScattering block (Water.hlsl's reflection block). Set per frame by
		// Dx12Viewer once the sky pass exists.
		target[148] = _skyFromFrame ? 1f : 0f;
		target[48] = scattering.Length >= 15 ? scattering[12] : 0f; // cScatteringSunColor
		target[51] = (float)sceneSeconds;                          // cTimer for the foam (:604, :650)
		target[49] = scattering.Length >= 15 ? scattering[13] : 0f;
		target[50] = scattering.Length >= 15 ? scattering[14] : 0f;
		// cbScattering, the same 28 dwords the sky pass binds at b2 (constants_scattering.fxh:18-33).
		for (int i = 0; i < 28 && i < scattering.Length; i++)
		{
			target[52 + i] = scattering[i];
		}
		// The shadow tail (cMtxShadowVP, map size, bias, depth range) the terrain PS reads from the
		// same block, so the water can run psShadow2Obj.
		for (int i = 0; i < 20 && 28 + i < scattering.Length; i++)
		{
			target[80 + i] = scattering[28 + i];
		}
		// Diagnostic: ISLAND_NO_WATER_SHADOW=1 turns the water shadow term off (matrix off-screen, so
		// ShadowFactor returns 1) to isolate a shadow-acne strobe from the wave/normal path.
		if (_noWaterShadow)
		{
			for (int i = 0; i < 20; i++)
			{
				target[80 + i] = i is >= 0 and < 16 ? (i % 5 == 0 ? 1f : 0f) : 2f;
			}
		}
		_constants.Unmap(0);
	}

	private static readonly bool _noWaterShadow = ViewerSwitches.NoWaterShadow;

	/// <summary>
	/// Diagnostic (<c>ISLAND_NO_WATER_CAUSTICS=1</c>): zeroes <c>cCausticsIntensity</c> so the caustics
	/// term is off - the A/B arm for a with/without frame diff. A diagnostic, printed by the CPU side.
	/// </summary>
	private static readonly bool _noCaustics = ViewerSwitches.NoWaterCaustics;

	/// <summary>Diagnostic (<c>ISLAND_WATER_CAUSTIC_VIEW=1</c>): the surface outputs the caustic intensity as grey.</summary>
	private static readonly bool _causticView = ViewerSwitches.WaterCausticView;

	private static readonly bool _surfView = ViewerSwitches.WaterSurfView;

	private Vector2 _physicalOrigin;
	private int _physicalParity;
	private bool _physicalBound;
	/// <summary>1 / surf world size (1800 1/256, 117 1/1440): cPhysicalWaves.z of the ocean block.</summary>
	private float _physicalInverseWorldSize = 1f / 256f;
	private float _causticsIntensity;
	private Vector2 _riverFlowOrigin;
	private Vector2 _riverFlowReciprocal;
	private Vector2 _riverFlowSize;
	private bool _riverFlowBound;

	/// <summary>
	/// Binds this frame's surf step: the map origin, which ping-pong state holds the step, and whether
	/// the maps exist. Without it the surface keeps the shipped small-wave volumes only.
	/// </summary>
	/// <summary>The CPU-built river flow field: origin, 1/size, texel size and whether it is bound.</summary>
	public void SetRiverFlow(Vector2 origin, Vector2 reciprocal, Vector2 size, bool bound)
	{
		_riverFlowOrigin = origin;
		_riverFlowReciprocal = reciprocal;
		_riverFlowSize = size;
		_riverFlowBound = bound;
	}

	public void SetPhysicalWaves(Vector2 origin, int parity, bool bound, float inverseWorldSize)
	{
		_physicalOrigin = origin;
		_physicalParity = parity;
		_physicalBound = bound;
		_physicalInverseWorldSize = inverseWorldSize;
	}

	/// <summary>
	/// The terrain height map's cTerrainSize.zw and whether t53 is a real map. Only the vertex stage's
	/// shallow-beach damping reads it (water_ocean.fx:154-157), so a missing map damps nothing rather
	/// than substituting a height. The two reciprocals are <c>2 texels per world unit / map size</c>,
	/// the same recipe the prop terrain path uses (functions_terrain.fxh:221, Dx12Viewer.Props).
	/// </summary>
	public void SetTerrainHeight(Vector2 reciprocal, bool bound)
	{
		_heightReciprocal = reciprocal;
		_heightBound = bound;
	}

	private Vector2 _heightReciprocal;
	private bool _heightBound;

	public GraphicsPipelineStateDescription PipelineDescription(byte[] vertexShader, byte[] pixelShader, int sampleCount)
	{
		return new GraphicsPipelineStateDescription
		{
			RootSignature = RootSignature,
			VertexShader = vertexShader,
			PixelShader = pixelShader,
			// output = added + scene * sceneWeight (water_ocean.fx:689): dual-source blend.
			BlendState = new BlendDescription(Blend.One, Blend.Source1Color, Blend.One, Blend.Zero),
			RasterizerState = RasterizerDescription.CullNone,
			// water_ocean.fx:1228-1239 (sbWaterFFT / sbWaterFFTNoCull): the cut-out test and the water
			// stencil write. The block never assigns ZEnable/ZFunc/ZWriteEnable, so the engine's own
			// defaults apply (RD3D-PASSBIND.md §6.3: ZEnable TRUE, ZFunc LESS, ZWriteEnable TRUE).
			DepthStencilState = OceanDepthStencilState(Stencil),
			InputLayout = new InputLayoutDescription(new InputElementDescription("POSITION", 0, Format.R32G32B32_Float, 0, 0)),
			PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
			RenderTargetFormats = [Format.R16G16B16A16_Float],
			// The surface writes the stencil plane, so the frame DSV is bound for this draw and the PSO
			// declares its format (a stencil-enabled PSO with Format.Unknown is E_INVALIDARG).
			DepthStencilFormat = Dx12Viewer.FrameDepthFormat,
			SampleDescription = new SampleDescription((uint)Math.Max(1, sampleCount), 0),
			SampleMask = uint.MaxValue,
		};
	}

	/// <summary>
	/// <c>water_ocean.fx:1228-1239</c>, the ocean's state block: the cut-out test reads bit 0
	/// (<c>StencilMask = WATER_CUTOUT_STENCIL_REF</c>, <c>StencilFunc NOT_EQUAL</c>, so a pixel whose
	/// cut-out bit is set is not water) and every fragment that passes REPLACEs bit 2
	/// (<c>StencilWriteMask = WATER_STENCIL_REF</c>). Fail and z-fail KEEP. The reference (5) is per draw.
	/// </summary>
	private static DepthStencilDescription OceanDepthStencilState(WaterStencil stencil)
	{
		DepthStencilOperationDescription face = new()
		{
			StencilFailOp = StencilOperation.Keep,
			StencilDepthFailOp = StencilOperation.Keep,
			StencilPassOp = StencilOperation.Replace,
			StencilFunc = stencil.OceanFunc,
		};
		return new DepthStencilDescription
		{
			DepthEnable = true,
			DepthWriteMask = DepthWriteMask.All,
			DepthFunc = stencil.OceanDepthFunc,
			StencilEnable = true,
			StencilReadMask = (byte)stencil.OceanCutoutRef,
			StencilWriteMask = (byte)stencil.WaterRef,
			FrontFace = face,
			BackFace = face,
		};
	}

	/// <summary>The river PSO: the same blend and constants, with the ribbon's position+colour layout.</summary>
	public GraphicsPipelineStateDescription RiverPipelineDescription(byte[] vertexShader, byte[] pixelShader, int sampleCount)
	{
		GraphicsPipelineStateDescription description = PipelineDescription(vertexShader, pixelShader, sampleCount);
		description.InputLayout = RiverInputLayout();
		// water_inland_water.fx:1330-1336 (sbInlandWater): StencilFunc ALWAYS, StencilPass REPLACE,
		// StencilWriteMask = StencilRef = WATER_STENCIL_REF (4), fail/zfail KEEP; StencilMask is not
		// assigned, so the engine default 0xff applies. ZEnable/ZWriteEnable TRUE, ZFunc default LESS.
		description.DepthStencilState = RiverDepthStencilState(Stencil);
		return description;
	}

	/// <summary>
	/// <c>water_inland_water.fx:1347-1363</c> (sbInlandWaterClearDepthOnOcean): the pass that clears the
	/// ocean's depth where the water stencil bit is set, so a river mouth the sea covers is not clipped.
	/// Colour write off, <c>ZFunc ALWAYS</c>, <c>ZWriteEnable TRUE</c> (the vertex stage puts z at w, i.e.
	/// the far plane), stencil <c>EQUAL</c> ref 4 mask 4 with every operation KEEP.
	/// </summary>
	public GraphicsPipelineStateDescription RiverClearDepthPipelineDescription(byte[] vertexShader, byte[] pixelShader, int sampleCount)
	{
		GraphicsPipelineStateDescription description = PipelineDescription(vertexShader, pixelShader, sampleCount);
		description.InputLayout = RiverInputLayout();
		// ColorWriteEnable = 0x0: the pass writes no colour. The mask must be set on a local: BlendState
		// is a property that returns the struct by value, so writing through it would be a discarded copy.
		BlendDescription clearBlend = BlendDescription.Opaque;
		clearBlend.RenderTarget[0].RenderTargetWriteMask = ColorWriteEnable.None;
		description.BlendState = clearBlend;
		DepthStencilOperationDescription face = new()
		{
			StencilFailOp = StencilOperation.Keep,
			StencilDepthFailOp = StencilOperation.Keep,
			StencilPassOp = StencilOperation.Keep,
			StencilFunc = ComparisonFunction.Equal,
		};
		description.DepthStencilState = new DepthStencilDescription
		{
			DepthEnable = true,
			DepthWriteMask = DepthWriteMask.All,
			DepthFunc = ComparisonFunction.Always,
			StencilEnable = true,
			StencilReadMask = (byte)Stencil.WaterRef,
			StencilWriteMask = (byte)Stencil.WaterRef,
			FrontFace = face,
			BackFace = face,
		};
		return description;
	}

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

	/// <summary>The ribbon's position + colour + two scalars, shared by the river and its clear-depth pass.</summary>
	private static InputLayoutDescription RiverInputLayout() => new(
		new InputElementDescription("POSITION", 0, Format.R32G32B32_Float, 0, 0),
		new InputElementDescription("COLOR", 0, Format.R32G32B32_Float, 12, 0),
		new InputElementDescription("TEXCOORD", 0, Format.R32_Float, 24, 0),
		new InputElementDescription("TEXCOORD", 1, Format.R32_Float, 28, 0));

	/// <summary>
	/// Compiles the sea's two entry points from one translation unit: the displaced vertex stage
	/// (<c>WaterPatch.hlsl</c>, the shipped <c>vsWaterFFT</c>) and the surface pixel stage
	/// (<c>Water.hlsl</c>'s <c>WaterPS</c>, the shipped <c>psWaterFFT</c>). The vertex stage is spliced
	/// into Water.hlsl at its marker so both stages see the same b0/b1 layout, textures and helpers -
	/// two copies of the constant blocks could drift, and a drifted b1 reads the wrong field silently.
	/// </summary>
	public static (byte[] Vertex, byte[] Pixel) Compile(int sampleCount)
	{
		string source = PatchSource(sampleCount);
		return (Dx12Viewer.CompileShader(DxcShaderStage.Vertex, "WaterPatchVS", source, "Water.hlsl"),
			Dx12Viewer.CompileShader(DxcShaderStage.Pixel, "WaterPS", source, "Water.hlsl"));
	}

	/// <summary>Water.hlsl with the caustics module and the vertex stage spliced in.</summary>
	private static string PatchSource(int sampleCount) =>
		Source(sampleCount).Replace("// @@WATER_PATCH_VS@@", ShaderSources.Load("WaterPatch.hlsl"));

	/// <summary>Compiles the river ribbon's two entry points (same source, same constants).</summary>
	public static (byte[] Vertex, byte[] Pixel) CompileRiver(int sampleCount) =>
		(Dx12Viewer.CompileShader(DxcShaderStage.Vertex, "RiverVS", Source(sampleCount), "Water.hlsl"),
		 Dx12Viewer.CompileShader(DxcShaderStage.Pixel, "RiverPS", Source(sampleCount), "Water.hlsl"));

	/// <summary>
	/// Compiles the river technique's pass 0 (<c>vsRiverClearDepth</c>/<c>psRiverClearDepth</c>,
	/// <c>water_inland_water.fx:1062-1085</c>): the vertex stage puts z at w, the pixel stage writes
	/// nothing, so the pass only writes the far plane's depth where the water stencil bit is set.
	/// </summary>
	public static (byte[] Vertex, byte[] Pixel) CompileRiverClearDepth(int sampleCount) =>
		(Dx12Viewer.CompileShader(DxcShaderStage.Vertex, "RiverClearDepthVS", Source(sampleCount), "Water.hlsl"),
		 Dx12Viewer.CompileShader(DxcShaderStage.Pixel, "RiverClearDepthPS", Source(sampleCount), "Water.hlsl"));

	/// <summary>With MSAA the depth read becomes a multisampled load.</summary>
	private static string Source(int sampleCount)
	{
		string source = ShaderSources.Load("Water.hlsl");
		// The caustics module is a separate file for review, but DXC is handed one source string with a
		// null include handler (Dx12Viewer.CompileShader), so an #include would not resolve:
		// docs/anno1800/water/ANNO1800-WATER.md (old CAUSTICS-PORT). Splice it at its marker instead.
		source = source.Replace("// @@CAUSTICS_MODULE@@", ShaderSources.Load("WaterCaustics.hlsl"));
		if (sampleCount > 1)
		{
			source = source
				.Replace("Texture2D<float> waterDepthTex : register(t7);", "Texture2DMS<float> waterDepthTex : register(t7);")
				.Replace("waterDepthTex.Load(int3(int2(position.xy), 0))", "waterDepthTex.Load(int2(position.xy), 0)")
				.Replace("waterDepthTex.Load(int3(int2(input.position.xy), 0))", "waterDepthTex.Load(int2(input.position.xy), 0)")
				// The refraction block's shifted read goes through the same substitution.
				.Replace("waterDepthTex.Load(int3(int2(refractionUV * float2(waterParams.zw)), 0))", "waterDepthTex.Load(int2(refractionUV * float2(waterParams.zw)), 0)")
				// The sky lookup's own depth read (FrameDepthAt): same substitution, one sample.
				.Replace("waterDepthTex.Load(int3(pixel, 0))", "waterDepthTex.Load(pixel, 0)");
		}
		return source;
	}

	private static ID3D12RootSignature CreateRootSignature(ID3D12Device device)
	{
		RootSignatureDescription1 description = new(
			RootSignatureFlags.AllowInputAssemblerInputLayout,
			[
				// b0: the 60-dword terrain camera block, as a root CBV rather than 60 root constants.
				// Root constants would spend 60 of the 64 root-signature DWORDs (this signature was at
				// 64/64), leaving no room for the surface patch's b2 below; a CBV costs 2 and the
				// shader sees the identical block at the identical register, so Water.hlsl's Camera
				// declaration and Dx12Viewer.BuildConstants are unchanged.
				new RootParameter1(RootParameterType.ConstantBufferView, new RootDescriptor1(0, 0), ShaderVisibility.All),
				// t7: the scene depth (one descriptor from heap slot 7). The descriptor table is
				// re-pointed at the per-frame depth copy; DESCRIPTORS_VOLATILE lets the debug layer
				// accept the handle while an earlier command list still references it.
				new RootParameter1(new RootDescriptorTable1([new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 1, 7, 0, 0, DescriptorRangeFlags.DescriptorsVolatile)]), ShaderVisibility.Pixel),
				// b1: water-only values.
				new RootParameter1(RootParameterType.ConstantBufferView, new RootDescriptor1(1, 0), ShaderVisibility.All),
				// The table's descriptors are heap slots 162..180, declared at base register 40
				// (t40 WaterInfos, t41/t42 the wave volumes, t43 foam, t44 flow, t45 noise3d, t46 shadow,
				// t47 spare, t48 large-wave displacement, t49/t50 the two gradient maps, t51 perlin).
				// The second range is the planar reflection: t9/t10 at heap slots 185/186, i.e. 23
				// descriptors past the table start (181..184 are the surf UAVs and must not be reused).
				// Visibility is All because the surface's VERTEX stage (the shipped vsWaterFFT) samples
				// t40, t41/t42, t48, t51, t53 and the surf maps for the displacement; the pixel stage
				// reads the same table. A Pixel-only table would make those reads undefined.
				new RootParameter1(new RootDescriptorTable1([
					new DescriptorRange1(DescriptorRangeType.ShaderResourceView, TableDescriptors, 40, 0, 0, DescriptorRangeFlags.DescriptorsVolatile),
					new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 2, 9, 0, ReflectionTableOffset, DescriptorRangeFlags.DescriptorsVolatile),
				]), ShaderVisibility.All),
				// b2: the surface patch's own transform, 16 dwords of root constants rewritten per
				// patch (WaterPass.WritePatchMatrix). Vertex-only: the pixel stage does not displace, so
				// it takes no per-patch state and keeps reading the frame's camera block.
				new RootParameter1(new RootConstants(2, 0, PatchConstantDwords), ShaderVisibility.Vertex),
			],
			[
				// s0: cLinearWrapSampler (the wave volumes wrap on all three axes). All stages: the
				// vertex stage samples the small-wave volumes, the FFT map and the perlin texture with it.
				new StaticSamplerDescription(0, Filter.MinMagMipLinear, TextureAddressMode.Wrap, TextureAddressMode.Wrap, TextureAddressMode.Wrap, 0f, 1, ComparisonFunction.None, StaticBorderColor.OpaqueBlack, 0f, float.MaxValue, ShaderVisibility.All, 0),
				// s1: cLinearClampSampler (cWaterInfoMap, and the coarse height map in the vertex stage).
				new StaticSamplerDescription(1, Filter.MinMagMipLinear, TextureAddressMode.Clamp, TextureAddressMode.Clamp, TextureAddressMode.Clamp, 0f, 1, ComparisonFunction.None, StaticBorderColor.OpaqueBlack, 0f, float.MaxValue, ShaderVisibility.All, 0),
				// s3: the shadow comparison sampler, the same state the terrain root signature binds
				// (ComparisonMinMagMipLinear / LessEqual / OpaqueWhite).
				new StaticSamplerDescription(3, Filter.ComparisonMinMagMipLinear, TextureAddressMode.Clamp, TextureAddressMode.Clamp, TextureAddressMode.Clamp, 0f, 1, ComparisonFunction.LessEqual, StaticBorderColor.OpaqueWhite, 0f, float.MaxValue, ShaderVisibility.Pixel, 0),
				// s4: cLinearBorderSampler, the surf maps' sampler (water_ocean.fx:318-319). All stages:
				// the vertex stage reads the surf height and choppiness for the displacement.
				new StaticSamplerDescription(4, Filter.MinMagMipLinear, TextureAddressMode.Border, TextureAddressMode.Border, TextureAddressMode.Border, 0f, 1, ComparisonFunction.None, StaticBorderColor.TransparentBlack, 0f, float.MaxValue, ShaderVisibility.All, 0),
				// s5: cAnisoWrapSampler, which the shipped surface uses for the FFT gradient maps at
				// water_ocean.fx:249 (constants.fxh:358, MAX_ANISOTROPY 8 from defines.fxh:38). With the
				// isotropic s0 the LOD follows the grazing view axis and erases the crests at distance.
				new StaticSamplerDescription(5, Filter.Anisotropic, TextureAddressMode.Wrap, TextureAddressMode.Wrap, TextureAddressMode.Wrap, 0f, 8, ComparisonFunction.None, StaticBorderColor.OpaqueBlack, 0f, float.MaxValue, ShaderVisibility.Pixel, 0),
				// s2: cPointClampSampler, the sampler the reflection depth map is read with
				// (water_ocean.fx:407 SAMPLEDEPTH). s2 was the one register the water signature did not
				// use; the shipped texture sampler block also keeps a point+clamp sampler.
				new StaticSamplerDescription(2, Filter.MinMagMipPoint, TextureAddressMode.Clamp, TextureAddressMode.Clamp, TextureAddressMode.Clamp, 0f, 1, ComparisonFunction.None, StaticBorderColor.OpaqueBlack, 0f, float.MaxValue, ShaderVisibility.Pixel, 0),
			]);
		return device.CreateRootSignature(description);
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

	/// <summary>Writes <c>cInlandWaterClusterFlowTex</c> at t58 (RGBA8, one texel per world unit).</summary>
	public void WriteRiverFlowSrv(ID3D12DescriptorHeap srvHeap, ID3D12Resource flow)
	{
		WriteTexture2DSrv(srvHeap, RiverFlowSrvSlot, flow, Format.R8G8B8A8_UNorm);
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

	/// <summary>
	/// Writes the two UAV descriptor sets the step binds by parity: the set at
	/// <see cref="PhysicalWavesWriteOddUavSlot"/> is (u0 = state 1, u1 = normals), the set at
	/// <see cref="PhysicalWavesWriteEvenUavSlot"/> is (u0 = state 0, u1 = normals).
	/// </summary>
	public void WritePhysicalWaveUavs(ID3D12DescriptorHeap srvHeap, ID3D12Resource state0, ID3D12Resource state1, ID3D12Resource normals)
	{
		WriteTexture2DUav(srvHeap, PhysicalWavesWriteOddUavSlot, state1, Format.R16G16B16A16_Float);
		WriteTexture2DUav(srvHeap, PhysicalWavesWriteOddUavSlot + 1, normals, Format.R16G16B16A16_Float);
		WriteTexture2DUav(srvHeap, PhysicalWavesWriteEvenUavSlot, state0, Format.R16G16B16A16_Float);
		WriteTexture2DUav(srvHeap, PhysicalWavesWriteEvenUavSlot + 1, normals, Format.R16G16B16A16_Float);
	}

	private void WriteTexture2DUav(ID3D12DescriptorHeap heap, int slot, ID3D12Resource resource, Format format)
	{
		CpuDescriptorHandle handle = heap.GetCPUDescriptorHandleForHeapStart();
		handle.Ptr += (nuint)(_device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView) * (uint)slot);
		_device.CreateUnorderedAccessView(resource, null, new UnorderedAccessViewDescription
		{
			Format = format,
			ViewDimension = Vortice.Direct3D12.UnorderedAccessViewDimension.Texture2D,
			Texture2D = new Texture2DUnorderedAccessView { MipSlice = 0, PlaneSlice = 0 },
		}, handle);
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
		_constants?.Dispose();
		_camera?.Dispose();
		_quad?.Dispose();
		_patches?.Dispose();
		Pipeline?.Dispose();
		RiverPipeline?.Dispose();
		_riverVertices?.Dispose();
		_riverIndices?.Dispose();
		RootSignature.Dispose();
		_waveXZ?.Dispose();
		_waveY?.Dispose();
	}
}


