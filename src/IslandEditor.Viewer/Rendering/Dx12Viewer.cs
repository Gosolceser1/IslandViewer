using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using IslandEditor.Core.Data;
using IslandEditor.Core.Games;
using IslandEditor.Core.Rendering;
using IslandEditor.Core.Terrain;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Passes;
using IslandEditor.Viewer.Water;
using SharpGen.Runtime;
using Vortice;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.Direct3D12.Debug;
using Vortice.DXGI;
using Vortice.Dxc;
using Vortice.Mathematics;
using static Vortice.Direct3D12.D3D12;

using IslandEditor.Rendering;
using IslandEditor.Rendering.Passes;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// Minimal DX12 viewer: one Win32 window, a flip-model swapchain, three frames in flight, a
/// fence per frame, one root signature (20 root constants + one tint SRV + one static sampler),
/// a terrain pipeline and a water pipeline. Both shaders are compiled at run time with DXC.
/// </summary>
public sealed partial class Dx12Viewer : IDisposable
{
	// Swap-chain buffers = frames in flight. CDevice3D12::SetupSwapChain (0x141d461d0) creates 2;
	// 3 added a frame of input latency the game does not have.
	internal const int FrameCount = 2;

	/// <summary>
	/// One <c>cbScattering</c> slot: <c>0x70</c> bytes of constants (<c>constants_scattering.fxh:18-33</c>)
	/// padded to the 256-byte alignment a constant-buffer view requires.
	/// </summary>
	private const int ScatteringSlotBytes = 256;

	private const int ScatteringSlotFloats = ScatteringSlotBytes / sizeof(float);

	/// <summary>
	/// Engine residency budget: <c>0x14f9937f0</c> compares <c>[RDI+0x24]</c> against <c>0x5000000</c>
	/// (80 MiB) and evicts LRU pages (docs/anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md).
	/// </summary>
	private const long EngineResidencyBudget = 80L * 1024 * 1024;

	/// <summary>
	/// Per-update page-build depth limit. The engine keeps at most <b>3</b> mesh pages in flight
	/// (<c>+0x3088 &lt; 3</c> at <c>0x141dde030</c>, <c>ENGINE-STREAMING.md</c> §4.1) and one height
	/// page per two ticks (<c>+0xd8 = tick + 2</c> at <c>0x141dcfb40</c>). The viewer applies the depth
	/// number to its normal-page builds: the first fill is unlimited so a screenshot is complete,
	/// afterwards a camera jump costs at most this many builds in one frame.
	/// </summary>
	private const int EnginePagesPerUpdate = 3;

	/// <summary>
	/// Terrain + water HLSL. <b>ASCII only.</b> <c>Vortice.Dxc</c> marshals the source as UTF-8 but
	/// sizes it in characters, so every non-ASCII character silently truncates the HLSL by one byte
	/// at the end (measured: 8,247-byte source, 8,240 chars, last 7 bytes lost, which surfaced as
	/// DXC "expected ')'" on the final function). Write "section", "+/-", "-" instead of the
	/// typographic characters.
	/// </summary>
	private static readonly string ShaderSource = ShaderSources.Load("Terrain.hlsl");

	/// <summary>
	/// Prop shader: one draw per prop instance, with the instance's world matrix in root constants.
	/// The material is the <c>.prp</c>/<c>.cfg</c> diffuse plus <c>cDiffuseColor</c>; shading uses the
	/// same proven <c>ambient + diffuse * max(N.L, 0)</c> as the terrain. The instance transform is
	/// <c>T * R * S</c> (docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md §7).
	///
	/// <para>
	/// A <c>.cfg</c> MODEL material that sets <c>&lt;NORMAL_ENABLED&gt;1</c> also binds its
	/// <c>cModelNormalTex</c> at <c>t3</c>, decoded exactly as <c>include/model_common.fxh:392-460</c>
	/// does: <c>xy = 2*n.xy-1</c>, <c>z = sqrt(1-saturate(dot(xy,xy)))</c>, then the vertex frame
	/// <c>(T, B, N)</c> with T and B negated (<c>prop_simple_pbr.fx:165-166</c>). The map's
	/// <c>a</c> channel is the engine's gloss and its <c>b</c> channel is glow; this pass has no
	/// specular or emissive term, so both are reported as a <c>RenderOmission</c> and not read.
	/// </para>
	/// </summary>
	private static readonly string PropShaderSource = ShaderSources.Load("Prop.hlsl");

	/// <summary>
	/// The bloom chain of <c>data/config/engine/posteffects/post/default.pfx:1-41</c>, one entry point
	/// per technique of <c>data/shaders/fx/posteffect_aa_bloom.fx</c> (:517-601):
	///
	/// <code>
	/// default.pfx:12  bright0 = Bright            (scene colour -> half-res threshold)
	/// default.pfx:19  bright1 = BlurHorizontal    (scale 1.0, reads bright0)
	/// default.pfx:23  bright2 = BlurVertical      (scale 1.0, reads bright1)
	/// default.pfx:27  bright1 = BlurHorizontalWide(scale 2.0, reads bright2)
	/// default.pfx:31  bright0 = BlurVerticalWide  (scale 2.0, reads bright1)
	/// default.pfx:41  g_Result = BloomCombineAA   (bright0 + bright2 + scene -> back buffer)
	/// </code>
	///
	/// The combine is also where the engine resolves MSAA and runs the whole post-effect tail, so the
	/// tone map, the dither, the gamma adjust and the colour-grading LUT live here and in this order
	/// (posteffect_aa_bloom.fx:405-500). <b>ASCII only</b> - see <see cref="ShaderSource"/> for why.
	/// </summary>
	internal static readonly string PostShaderSource = ShaderSources.Load("Post.hlsl");

	private static readonly string TextShaderSource = ShaderSources.Load("Text.hlsl");

	/// <summary>
	/// The colour the render target is cleared to. It is <b>not</b> an engine art value and it cannot
	/// reach the screen: the engine's colour clear is a runtime variable
	/// (<c>RENDERENGINE_SET_CLEARCOLOR</c> at <c>0x1451e59b0</c>) whose call site was not found
	/// (docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md section 3.1), and the sky pass paints every pixel the scene did
	/// not cover (<c>fx/sky.fx:198-212</c> projects a direction with <c>z = w - 0.0001</c>, <c>sbSky</c>
	/// is <c>ZFunc LESS</c> / <c>ZWriteEnable FALSE</c> at <c>:247-254</c>, and the depth buffer is
	/// cleared to 1.0 at <c>0x141d60fda</c>). Neutral black is used, and the omission line says so.
	/// </summary>
	private static readonly Color4 ClearColor = new(0f, 0f, 0f, 1f);

	private readonly nint _hwnd;
	private int _width;
	private int _height;
	private readonly bool _headless;
	/// <summary>The WPF image this viewer presents through, or null for the Win32 swap chain.</summary>
	private readonly System.Windows.Interop.D3DImage? _wpfImage;
	private D3DImagePresenter? _presenter;
	/// <summary>Which of the presenter's shared slots the current frame is copied into (ping-pong).</summary>
	private int _presentSlot;
	/// <summary>The adapter the D3D12 device was created on; the D3D9 bridge must use the same one.</summary>
	private IDXGIAdapter1? _adapter;

	private IDXGIFactory4 _factory = null!;

	[DllImport("d3d12.dll", ExactSpelling = true, EntryPoint = "D3D12GetDebugInterface")]
	private static extern int D3D12GetDebugInterfaceNative(ref Guid riid, out IntPtr debugInterface);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	private delegate void EnableDebugLayerFn(IntPtr self);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	private delegate void SetGpuValidationFn(IntPtr self, int enable);

	private readonly DeviceContext _deviceContext = new();

	private ID3D12Device _device => _deviceContext.Device;


	/// <summary>Enable the D3D12 debug layer and drain validation messages (<c>--debug-device</c>).</summary>
	public static bool DebugDevice { get; set; }

	/// <summary>Enable GPU-based validation; very slow, implies <see cref="DebugDevice"/>.</summary>
	public static bool GpuValidation { get; set; }

	private readonly ValidationLog _validation = new();
	private ID3D12CommandQueue _queue => _deviceContext.Queue;

	private IDXGISwapChain3 _swapChain = null!;
	private ID3D12DescriptorHeap _rtvHeap = null!;
	private ID3D12DescriptorHeap _dsvHeap = null!;
	private ID3D12DescriptorHeap _srvHeap = null!;
	private PropFadeState? _propFade;
	private uint _propFadeFrame;
	private readonly System.Diagnostics.Stopwatch _propFadeClock = System.Diagnostics.Stopwatch.StartNew();
	/// <summary>
	/// The frame's scene clock, which every animated input reads (water time, prop LOD fades). A
	/// screenshot freezes it through <see cref="FreezeSceneTime"/>; without that two runs of the same
	/// command sample different times and their frames differ, which made every pixel-diff claim
	/// unverifiable. The value is viewer input (a chosen instant), never a game value.
	/// </summary>
	private readonly System.Diagnostics.Stopwatch _sceneClock = System.Diagnostics.Stopwatch.StartNew();
	private double? _frozenSceneSeconds;
	/// <summary>
	/// Anno 117's <c>rdgs::CGameClock</c> (<c>--game-speed</c> / <c>--paused</c> take it out of the
	/// shipped default). The 117 session renders on its <b>game time</b>; 1800 keeps <see cref="_sceneClock"/>.
	/// The clock's transcription and the NOT FOUND cbPerFrame mapping are in
	/// <see cref="GameClock117"/> and trunk <c>docs/anno117/ENGINE.md</c>.
	/// </summary>
	private GameClock117? _gameClock117;
	private readonly System.Diagnostics.Stopwatch _realClock = System.Diagnostics.Stopwatch.StartNew();
	private double _lastRealMilliseconds;
	/// <summary>The 117 game clock speed level from <c>--game-speed 2|3|4</c> (null = Normal).</summary>
	internal int? GameSpeedLevel { get; set; }
	/// <summary>True when <c>--paused</c> starts the 117 game clock paused.</summary>
	internal bool StartPaused { get; set; }
	/// <summary>Fixes the scene clock, so the same command renders the same frame twice.</summary>
	internal void FreezeSceneTime(double seconds)
	{
		_frozenSceneSeconds = seconds;
		// The 117 clock starts at the requested instant, so the frozen frame's animated inputs are the
		// same on every run (<c>--scene-time</c>). Anno 1800 needs no clock object: its world clock is
		// the frozen value itself (WorldSeconds1800, hardcoded 1x).
		if (_renderPath.Game == GameId.Anno117)
		{
			_gameClock117 = new GameClock117(seconds * 1000.0);
		}
	}
	/// <summary>The scene instant a non-interactive screenshot renders (<c>--scene-time</c>); 0 when absent.</summary>
	internal double? ScreenshotSceneSeconds { get; set; }
	/// <summary>
	/// Anno 1800's world clock in seconds, at the shipped 1x speed: real time since the viewer started.
	/// Every animated water input reads it (cTimer, cWaveTime = world x 0.1, cPerlinMovement), so no
	/// speed path can rescale the sea. <see cref="SceneSeconds"/> is frozen for screenshots (<c>--scene-time</c>).
	/// </summary>
	internal double WorldSeconds1800 => _sceneClock.Elapsed.TotalSeconds;
	/// <summary>Seconds of scene time this frame represents: the frozen value, else the 1800 world clock, else the 117 game clock, else wall time.</summary>
	internal double SceneSeconds => _frozenSceneSeconds
		?? (_renderPath.Game == GameId.Anno1800
			? WorldSeconds1800
			: _gameClock117 is { } clock117 ? clock117.GameMilliseconds / 1000.0 : _sceneClock.Elapsed.TotalSeconds);

	/// <summary>
	/// Advances Anno 1800's world clock one frame and prints the one-time bind line. The viewer runs it at
	/// <b>1x, hardcoded</b>: the game's <c>rdgs::CPauseManager</c> levels are 0.5/1/2/5x with level 2 = pause
	/// (CONFIRMED, docs/anno1800/ENGINE.md "Game speed"), but applying them needs a gameplay speed source the
	/// viewer has no reader for, so the clock stays at the shipped 1x default rather than risk a wrong speed
	/// breaking every animated input. The wave clock is still the engine rule: cWaveTime = world x 0.1
	/// (CONFIRMED over 15 captures, WATER.md), so waves advance with the world clock at the shipped rate.
	/// </summary>
	private void AdvanceWorldClock1800()
	{
		if (_renderPath.Game != GameId.Anno1800 || _worldClock1800Reported)
		{
			return;
		}
		_worldClock1800Reported = true;
		Console.WriteLine($"clock    1800 world clock: 1x speed (hardcoded), scene {(SceneSeconds):0.###} s -> cWaveTime {(SceneSeconds * OceanFftConstants.WaveTimeScale):0.####} (world x {OceanFftConstants.WaveTimeScale:0.###}, read from 0x14550d580/0x14550df10), cTimer from the same clock; {(_frozenSceneSeconds is null ? "advancing in real time" : "frozen by --scene-time")}");
		Log.Omission("RO-CLOCK1800", "clock.1800.speed",
			"clock 1800: the world clock runs at 1x (hardcoded). The shipped CPauseManager speed levels 0.5/1/2/5x and pause (docs/anno1800/ENGINE.md, CONFIRMED) are not applied because the viewer has no reader for the session's requested speed; waves, cTimer and every animated water input still advance at the shipped 1x rate, so no speed path can rescale them wrongly");
	}
	private bool _worldClock1800Reported;

	/// <summary>
	/// Advances the 117 game clock one frame (real delta → speed-scaled game time, 100 ms game ticks) and
	/// prints the one-time bind line. A frozen screenshot clock is not advanced.
	/// </summary>
	private void AdvanceGameClock117()
	{
		if (_renderPath.Game != GameId.Anno117 || _frozenSceneSeconds is not null)
		{
			return;
		}
		if (_gameClock117 == null)
		{
			_gameClock117 = new GameClock117();
			if (GameSpeedLevel is { } level)
			{
				_gameClock117.SetSpeedLevel(level);
			}
			if (StartPaused)
			{
				_gameClock117.Pause();
			}
			Console.WriteLine(
				$"clock    117 CGameClock: the frame's scene time is the game clock's game time (speed {_gameClock117.SpeedFactor:0.###}{ (GameSpeedLevel is { } l ? $" from level {l}" : " (Normal, the shipped default)") }, {(_gameClock117.IsPaused ? "paused" : "unpaused")}), game tick 100 ms (CGameClock::NextGameTick)");
			Log.Omission("RO-CLOCK117", "clock.117.cbuffer-mapping",
				"clock 117: every animated input reads the game clock's game time; which cbPerFrame member (cTimer, cRealTimer, cShaderClockToMuS, cLavaTimer, cSnowTimer, cWaveTime, cTimeOfDay, cAccumulatedWind) reads game time and which real time is NOT FOUND (trunk docs/anno117/ENGINE.md), so one mapping is used for all");
			_lastRealMilliseconds = _realClock.Elapsed.TotalMilliseconds;
			return;
		}
		double now = _realClock.Elapsed.TotalMilliseconds;
		_gameClock117.AdvanceAndTick(now - _lastRealMilliseconds);
		_lastRealMilliseconds = now;
	}
	/// <summary>The engine's single-partition shadow pass (docs/anno1800/ANNO1800-15-SHADOWS.md).</summary>
	private ShadowPass? _shadowPass;
	/// <summary>This frame's light view-projection, biased matrix and bias (null when there is no light).</summary>
	private ShadowPass.Projection? _shadowProjection;
	/// <summary>
	/// The frame's technique sets — the engine's pass seam. The engine indexes a set's pass vector and
	/// records the running pass at <c>ctx+0x130</c> (docs/anno1800/ANNO1800-06-SHADERS-FXO.md); keeping the same
	/// shape here means a phase is added to a set, not to the frame method.
	/// </summary>
	private readonly PassRegistry _framePasses = new();
	private ID3D12RootSignature _rootSignature = null!;
	private ID3D12PipelineState _terrainPipeline = null!;

	/// <summary>
	/// The single-sampled terrain PSO the planar reflection pass draws with; null when the scene is
	/// single-sampled too, in which case the pass reuses <see cref="_terrainPipeline"/>.
	/// </summary>
	private ID3D12PipelineState? _reflectionTerrainPipeline;

	private int _msaaSamples = 1;
	private ID3D12Resource? _msaaColor;

	/// <summary>
	/// The frame depth's <b>resource</b> format. The engine's depth resource is created typeless from
	/// the table at <c>0x1451f5860</c> (<c>R16_TYPELESS</c>, <c>R24G8_TYPELESS</c>,
	/// <c>R32G8X24_TYPELESS</c>, <c>R32_TYPELESS</c> - docs/anno1800/ANNO1800-16-RENDERER-CORE.md:583)
	/// and its depth-stencil default is <c>D32_FLOAT_S8X24_UINT</c>, not <c>D32_FLOAT</c>
	/// (docs/anno1800/ANNO1800-18-CAMERA-WINDOW-INPUT.md:1137), so <c>R32G8X24_TYPELESS</c> is the family that can
	/// carry both that DSV and the stencil the water and decal shaders use.
	/// </summary>
	public const Format FrameDepthResourceFormat = Format.R32G8X24_Typeless;

	/// <summary>
	/// The frame depth's DSV format: the engine's <c>D32_FLOAT_S8X24_UINT</c> default
	/// (docs/anno1800/ANNO1800-18-CAMERA-WINDOW-INPUT.md:1137). Every PSO that draws against the frame depth must
	/// declare this value, or D3D12 rejects the PSO (<c>E_INVALIDARG</c>) / the debug layer reports the
	/// DSV mismatch.
	/// </summary>
	public const Format FrameDepthFormat = Format.D32_Float_S8X24_UInt;

	/// <summary>
	/// The frame depth's SRV format. D3D12 only lets a view name a format from the resource's own
	/// typeless family: for <c>R32G8X24_TYPELESS</c> that is <c>R32_FLOAT_X8X24_TYPELESS</c>, and
	/// naming plain <c>R32_FLOAT</c> is an illegal cast. The call still returns success, but it leaves
	/// the device in a failed state (<c>GetDeviceRemovedReason</c> = <c>0x887A0001</c>) and the next
	/// committed-resource creation - the shadow map - then fails with
	/// <c>DXGI_ERROR_DEVICE_REMOVED</c> (<c>0x887A0005</c>). Measured on this device.
	/// </summary>
	public const Format FrameDepthSrvFormat = Format.R32_Float_X8X24_Typeless;

	/// <summary>
	/// The engine's Anti-Aliasing option is an index into the device's supported MSAA modes, 0 = off
	/// (0x141e98a02: MSAA_ENABLED / AA_SAMPLES = modes[index]; ENGINE-ANTIALIASING.md). No value is
	/// read from engine.ini: the shipped data carries no active AA index, so the viewer starts with
	/// MSAA off and says so.
	/// </summary>
	private int ChooseMsaaSamples()
	{
		List<int> modes = new() { 1 };
		foreach (int count in new[] { 2, 4, 8, 16 })
		{
			if (_device.CheckMultisampleQualityLevels(Format.R16G16B16A16_Float, (uint)count) > 0
				&& _device.CheckMultisampleQualityLevels(FrameDepthFormat, (uint)count) > 0)
			{
				modes.Add(count);
			}
		}
		// Neutral identity: the active Anti-Aliasing value is user state and is not in maindata, so the
		// viewer does not choose 2x/4x/8x on the player's behalf. The device modes are only printed.
		if (AntiAliasing.Requested is not { } requested)
		{
			Console.WriteLine($"RenderOmission  msaa: no active Anti-Aliasing value in maindata; 1x (off) is the neutral identity, device supports {string.Join('/', modes)} (0x141e98a02 MSAA_ENABLED / AA_SAMPLES)");
			return 1;
		}
		if (!modes.Contains(requested))
		{
			Console.WriteLine($"RenderOmission  msaa: {requested}x was selected but this device supports only {string.Join('/', modes)}; running 1x");
			return 1;
		}
		Console.WriteLine($"msaa     {requested}x selected (device supports {string.Join('/', modes)}; 0x141e98a02 MSAA_ENABLED / AA_SAMPLES)");
		return requested;
	}
	private ID3D12PipelineState? _bakePipeline;
	private int _bakedTexSize;
	// Engine bake target formats (CreateTerrainBakingTargetGroups 0x141de8af0): Diff0 fmt 6, Height0
	// 0xb (R8_UNORM), Gloss0 0xc (R8G8_UNORM), Normal0 6. Engine id 6 is read as R8G8B8A8_UNORM
	// (INFERRED: the engine's format table is not decoded; 0xb/0xc are the documented R8/R8G8).
	// Two targets, not the engine's four: D3D12 requires every simultaneous render target to share
	// one size, and the engine's Height/Spec arrays are 256^2 next to 512^2 Diffuse/Normal. Height
	// and gloss ride in the alpha channels (RenderOmission printed by CreateBakePool).
	private static readonly Format[] BakeFormats = [Format.R8G8B8A8_UNorm, Format.R8G8B8A8_UNorm];
	private static readonly string[] BakeTargetNames = ["albedo_gloss", "normal_height"];

	// cbScattering (include/constants_scattering.fxh:18-33): shared by the sky pass and by the
	// terrain/water shaders, which run ComputeScattering per vertex. Dwords 28..47 carry the shadow
	// block in the same 256-byte CBV slot; the terrain root signature has no room for a b3 CBV.
	private ID3D12Resource? _scatteringBuffer;
	private float[] _scattering = new float[64];
	/// <summary>GPU address of this frame's <c>cbScattering</c> slot (see <see cref="UploadScattering"/>).</summary>
	private ulong _scatteringAddress;
	/// <summary>
	/// The session half of <c>cbScattering+0x5c</c> <c>cScatteringStart</c>:
	/// <c>trunc(trunc(50·(1 − clamp))·state+0x7f0)</c> from the ambient document
	/// (<see cref="SkyAtmosphere.StartOffset"/>). The camera near plane is added per frame by
	/// <see cref="UploadScattering"/> (<c>0x141da3339 ADDSS XMM8,[RCX+0x140]</c>).
	/// </summary>
	private float _scatteringStartOffset;
	private Vector4 _timeOfDay;
	private Vector4 _dayNight;
	// <EnvironmentRotation> (radians about +Y). The engine's cMtxEnvironmentRotation is
	// Matrix4x4.CreateRotationY(EnvironmentRotation) (GameLightSettings.EnvironmentRotationMatrix).
	private float _environmentRotation;
	// cLgtDirectionUncapped / cLgtDirection: the shipped <LightDirection>, which points along the
	// light's travel. Both shipped shaders negate it where they need the vector toward the light
	// (functions_lighting_base.fxh:1006 `lightDirWS = -cLgtDirection.xyz`, and
	// functions_scattering.fxh:19 `dot(normViewDirection, -cLgtDirectionUncapped)`), so the raw
	// vector is uploaded and the negation happens in HLSL rather than on the CPU.
	private Vector3 _cLgtDirection;

	// Per-node normal pages (terrain.fxh:857-884). Slices = the engine's page-residency budget
	// (EngineResidencyBudget, 0x5000000) / one 512^2 RGBA8 page; filled nearest-to-camera first.
	private ID3D12Resource? _pageNormalArray;
	private ID3D12Resource? _pageIndirection;
	private int _pageSlices;
	private int _pageInterior;
	private int _pageCellsX;
	private int _pageCellsZ;
	private float _pageSpan;
	private readonly Dictionary<(int X, int Y), int> _pageSlotByCell = new();
	private (int X, int Y)[] _pageCellBySlot = [];
	private ushort[] _pageIndirectionData = [];
	private HashSet<(int X, int Y)> _pageShipped = new();
	private bool _pageNormalsFilled;

	/// <summary>D3D12_TEXTURE_DATA_PLACEMENT_ALIGNMENT: the API's required offset alignment for texture copies (not a game value).</summary>
	private const ulong PlacementAlignment = 512;

	/// <summary>The ambient document's own <c>&lt;LightDirection&gt;</c>, kept so a camera-bound sun can be rebuilt each frame.</summary>
	private Vector3 _shippedLightDirection;

	/// <summary>
	/// The in-game "Fix Sun Position" switch. The shipped data carries no value for it, so the viewer
	/// keeps the shipped ambient document's <c>&lt;LightDirection&gt;</c> (switch off). engine.ini is
	/// not read.
	/// </summary>


	/// <summary>
	/// Measured, not recovered (docs/anno1800/ANNO1800-20-EXE-MAP-TOOLING.md, four reads over two sessions and two
	/// ambient documents): with LightBoundToCamera the game's cLgtDirection azimuth is the camera's view
	/// azimuth minus 75.55 deg, independent of the document's own azimuth (-25 and -45 deg both give
	/// light - camera-yaw = -169.2 deg), while its elevation follows the document's LightDirection.y.
	/// </summary>

	/// <summary>
	/// The shipped sky pass (<c>fx/sky.fx:190-234</c> plus <c>include/functions_sky.fxh</c>). It
	/// replaces the former hand-built sphere so the sky is the engine's own shader, including the
	/// cloud-box pair the previous code collapsed to a constant atmosphere colour.
	/// </summary>
	private SkyPass? _skyPass;

	/// <summary>
	/// Anno 117's physical atmosphere (<c>&lt;PhysicalAtmosphere&gt;</c>): the model the document's
	/// Rayleigh/Mie/ozone coefficients build. Null on an 1800 document, which keeps 1800's keyframe
	/// scattering path untouched.
	/// </summary>
	private PhysicalAtmosphere? _physicalAtmosphere;

	/// <summary>
	/// 117's sky pass. Draws after the opaque phase, before water, exactly where the engine's
	/// "Sky (after opaque)" sub-pass sits.
	/// </summary>
	private PhysicalSkyPass? _physicalSkyPass;

	/// <summary>
	/// 117's aerial perspective. Runs between the opaque phase and the sky pass: it attenuates the
	/// opaque colour by the atmosphere's transmittance along the eye ray and adds its in-scatter.
	/// </summary>
	private AerialPerspectivePass? _aerialPerspectivePass;

	/// <summary>The water surface pass (sea quad + shipped wave volumes); null with <c>--no-water</c>.</summary>
	private WaterPass? _water;

	/// <summary>The water plane resolved from the ambient document; null when <c>--no-water</c>.</summary>
	private WaterPlane? _waterPlane;

	/// <summary>The island's <c>WaterInfos</c> texture bound at <c>t40</c> (cWaterInfoMap).</summary>
	private ID3D12Resource? _waterInfoTexture;

	/// <summary>The two shipped small-wave volumes (<c>t41</c>/<c>t42</c>) and the 1x1 fallback.</summary>
	private ID3D12Resource? _waveVolumeXZ;

	private ID3D12Resource? _waveVolumeY;

	private ID3D12Resource? _waveFallback;

	/// <summary>cWaterFoamMap (t43), cWaterFlowMap (t44) and cNoiseTex3D (t45).</summary>
	private ID3D12Resource? _waterFoamTexture;
	private ID3D12Resource? _waterFlowTexture;
	private ID3D12Resource? _propVisibilityTexture;
	private ID3D12Resource? _noiseVolume;

	/// <summary><c>cWaterRippleBumpMap</c> (global t16): the shipped 256x256x16 BC3 rain-splash volume, sampled only when rain is on.</summary>
	private ID3D12Resource? _rippleVolume;

	/// <summary>1x1 R32_Float shadow fallback for the water's t46 when no shadow map exists.</summary>
	private ID3D12Resource? _shadowFallback;

	/// <summary>1x1 black R16G16B16A16_FLOAT at t57 until the scene-colour copy exists (it is filled per frame).</summary>
	private ID3D12Resource? _sceneColourFallback;

	/// <summary>cInlandWaterClusterFlowTex (t58): the CPU-built river flow field.</summary>
	private ID3D12Resource? _riverFlowTexture;


	private ID3D12Resource[] _renderTargets = [];
	private ID3D12Resource _depth = null!;

	/// <summary>
	/// The copy of the frame depth the water samples (the engine's <c>cDepthBufferCopy</c>,
	/// <c>constants.fxh:302</c>, made by the "Copy Default" pass - docs/anno1800/water/ANNO1800-WATER.md (old OCEAN §5.5.1) pass 1). The water
	/// draws bind the frame DSV to write the water stencil bit, and D3D12 forbids one resource being a
	/// DSV and an SRV at once, so they read this copy at t7 instead. It shares the frame depth's format
	/// family because <c>CopyResource</c> requires it (<see cref="FrameDepthResourceFormat"/>), and its
	/// SRV names <see cref="FrameDepthSrvFormat"/>, the same legal cast the live depth's SRV uses.
	/// </summary>
	private ID3D12Resource? _depthCopy;
	private DepthSampleZeroCopy? _depthSampleZero;

	private ID3D12CommandAllocator[] _allocators = [];
	private ID3D12GraphicsCommandList _commandList = null!;
	private GpuFence _gpuFence = null!;
	private ulong[] _frameFenceValues = new ulong[FrameCount];
	private int _frameIndex;

	/// <summary>
	/// GPU timestamps per pass (Rendering/GpuTimers.cs). Created with the queue, reports into the
	/// <c>frame.gpu</c> line beside <c>frame.stats</c>; <see cref="GpuTimers.Disabled"/> until then and
	/// when <c>ISLAND_GPU_TIMERS=0</c>.
	/// </summary>
	private GpuTimers _gpu = GpuTimers.Disabled;
	private ID3D12Resource _vertexBuffer = null!;
	private ID3D12Resource _indexBuffer = null!;
	private uint _vertexCount;
	private uint _indexCount;

	// Camera-driven chunk residency: only chunks near the camera are uploaded, and chunks beyond the
	// byte budget are evicted. The budget is the engine's 80 MiB residency budget (0x14f9937f0).
	private List<TerrainChunk> _chunks = [];
	private TerrainMesh? _terrain;
	/// <summary>The shipped terrain surface model for this island (material set &lt;ShaderType&gt;).</summary>
	private TerrainVariant _variant = TerrainVariant.Unknown;
	private TerrainNodeSelection.HeightBounds? _nodeBounds;
	private Vector3 _nodeLogCamera = new(float.NaN);
	private double _nodeLogTime = -10.0;
	public IReadOnlyList<TerrainNodeSelection.Node> LastNodeSelection { get; private set; } = [];

	/// <summary>
	/// Runs the engine's quadtree level selection (TerrainNodeSelection) for the current camera and
	/// logs the level histogram when the camera moved, at most once a second. Stage 1 of the bake
	/// port: nothing is drawn from it yet; the histogram is compared against the live game
	/// (tools/annore/live_state.py --sync).
	/// </summary>
	private bool _cacheFactorReported;

	private readonly Dictionary<string, ResidentChunk> _resident = new();
	private long _streamBudgetBytes;
	private long _residentBytes;
	private long _peakResidentBytes;
	private int _evictions;
	private bool _streamReported;
	private int _lastDrawnProps = -1;
	private int _lastCulledProps = -1;
	/// <summary>Set once the per-tier cull inputs have been reported, so the line is not printed per frame.</summary>
	private bool _cullParametersLogged;
	private bool _propFadeRadiusReported;	/// <summary>Set once the first frame's cull counts have been reported at NOTICE.</summary>
	private bool _cullCountsLogged;
	/// <summary>
	/// Set once the <c>.prp</c> types outside the engine's table have been reported. The set of prop
	/// types is static (it comes from the shipped <c>.prp</c> documents), so re-testing it every frame
	/// printed the same RenderOmission at frame rate.
	/// </summary>
	private bool _propTypeOmissionLogged;
	/// <summary>Last frame's prop draw/cull counts, for the overlay status line.</summary>
	private int _overlayDrawnProps;
	private int _overlayCulledByDistance;
	private int _overlayCulledByScreenSize;


	/// <summary>Current depth-buffer state, so the water can read it and the frame can clear it again.</summary>
	private ID3D12Resource _tintTexture = null!;
	private ID3D12Resource? _tintColorBuffer;
	private TintColorSettings _tintColor = TintColorSettings.Identity;
	private ID3D12Resource _cliffTexture = null!;
	// Per-pixel terrain material path (terrain_baking.fx SampleTextures + functions_terrain.fxh
	// GetTriPlanarWeights): the material map and the material diffuse/normal/spec maps. This
	// replaces the whole-island CPU atlas, so the ground detail is the material textures' own.
	private ID3D12Resource? _materialIdTexture;
	private ID3D12Resource? _materialAlphaTexture;
	private ID3D12Resource? _materialParamsTexture;
	private ID3D12Resource? _cliffNormalMapTexture;
	private ID3D12Resource? _gritMapTexture;
	private ID3D12Resource? _gritTexture;
	private float _materialMapEnabled;
	private float _materialBlockSize;
	private Vector2 _materialTexelScale = Vector2.One;
	private float _gritTilingRec;
	// BUMP_ENABLED inputs (cbScattering dwords 48..50), set by CreateMaterialTextures.
	private float _bumpNodeRecSpan;
	private float _bumpIntensity;
	private float _bumpTexelSize;
	// cTrnRenderParams.y/.z/.w (constants_terrain.fxh:24), written to cbScattering dwords 52..54.
	private float _terrainParallaxIntensity;
	private float _terrainSelfShadowIntensity;
	private float _terrainSelfShadowLength;
	/// <summary>First heap slot of the per-material map table (space1 t0..t127 in Terrain.hlsl): map * 32 + id.</summary>
	private const int MaterialMapSlot = 34;
	/// <summary>4 maps x 32 ids; 32 is the 5-bit material id field (functions_terrain_internal.fxh:62-68).</summary>
	private const int MaterialMapSlots = 4 * 32;
	private readonly List<ID3D12Resource> _materialMapTextures = [];
	private float _gritSlope;
	private float _gritSharpness;
	private ID3D12Resource? _irradiance0;
	private ID3D12Resource? _irradiance1;
	private ID3D12Resource? _spec0;
	private Format _spec0Format;
	private Format _spec1Format;
	private int _spec0Mips;
	private int _spec1Mips;
	private ID3D12Resource? _spec1;
	private ID3D12Resource? _brdf;
	private ID3D12Resource? _propHeightTexture;
	private bool _propHeightBound;
	private float _heightRecX;
	private float _heightRecZ;
	private float _irradianceLerp;
	private float _specCubeLog2;
	private Format _brdfFormat = Format.R16G16B16A16_Float;
	private int _brdfMips = 1;
	private Format _irradiance0Format = Format.R16G16B16A16_Float;
	private Format _irradiance1Format = Format.R16G16B16A16_Float;
	private int _irradiance0Mips = 1;
	private int _irradiance1Mips = 1;
	private Vector2 _materialUvScale = Vector2.One;
	private Vector3 _lightDirection = Vector3.Zero;
	// No invented colour. Both are overwritten from the terrain, which carries only what the
	// ambient document produced (currently the proven structure with no colour: ambient 0, diffuse 1).
	private Vector3 _ambientShare = Vector3.Zero;
	private Vector3 _diffuseShare = Vector3.One;
	private bool _hasLight;
	private float _cliffTilingRec;
	private float _cliffSlope;
	private float _cliffSharpness;
	private float _exposure = 1f;
	private float _toneMapMaxLinear;
	private float _toneMapWhite = 1f;
	private float _toneMappingEnabled;

	// Post-effect tail (posteffect_aa_bloom.fx:461 cDarkeningFactor, :500 GammaAdjust). Both are 1 on
	// the paths the viewer models; evidence and the unrecovered branches are in
	// docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md sections 2 and 3, and PostEffects prints them.
	private const float CDarkeningFactor = 1f;
	/// <summary>cGammaAdjust from the player's engine.ini gamma; 1 at the default.</summary>
	internal static float GammaAdjust { get; set; } = 1f;

	private static float CGammaAdjust => GammaAdjust;
	private bool _postOmissionsReported;

	// Colour grading: the shipped 32^3 LUT from the ambient document's <LUTTexturePath>
	// (posteffect_colorgrade.fx:38-60, docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md sections 3.5/4.3/4.4). Bound at t3
	// for terrain/water and t1 for props; _lutEnabled is 0 when it did not resolve, and the omission
	// is printed instead.
	private ID3D12Resource? _colorGradingLut;
	private float _lutEnabled;

	// cBlueNoiseTex for FixBanding (posteffect_aa_bloom.fx:98): the shipped
	// data/graphics/effects/noise/blue_noise_32_0.dds, 32x32 R8_UNORM, bound at t4 (terrain/water)
	// and t2 (props). _blueNoiseEnabled is 0 when the source does not carry it, and the shader falls
	// back to the viewer hash.
	private ID3D12Resource? _blueNoise;
	private float _blueNoiseEnabled;

	// Bloom chain (data/config/engine/posteffects/post/default.pfx:1-41,
	// data/shaders/fx/posteffect_aa_bloom.fx techniques Bright/Blur*/BloomCombineAA). Three half-res
	// R11G11B10F targets are ping-ponged; there is no mip chain. The scene colour target is what the
	// surfaces write, because the combine pass - not the surface shaders - owns the post tail.
	private ID3D12Resource? _sceneColor;
	// cColorBufferCopy: the opaque scene colour before the water (water_ocean.fx:488).
	private ID3D12Resource? _sceneColorCopy;
	private ResourceStates _sceneColorState = ResourceStates.PixelShaderResource;
	private readonly PostChain _post = new();

	// -------------------------------------------------------------------------------------------
	// Eye adaptation (docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md): the three shipped compute techniques below are
	// dispatched over the frame's own HDR scene colour target, with the cbHistogram settings the
	// engine's CPostEffectManager constructor writes (EyeAdaptationSettings, 0x141e8417f..0x141e841cc).
	// The result lands in cExposureBuffer[0] and the post chain multiplies it at
	// posteffect_aa_bloom.fx:412 behind cUseEyeAdaptation (constants_posteffect.fxh:61).
	// -------------------------------------------------------------------------------------------

	/// <summary>
	/// Whether the post chain multiplies scene rgb by <c>cExposureBuffer[0]</c>
	/// (<c>cUseEyeAdaptation</c>, constants_posteffect.fxh:61). The engine's gate is
	/// <c>[CPostEffectManager+0x330] != 0 &amp;&amp; ([ambientState+0x30] &amp; 1)</c> in
	/// <c>FUN_141ee6030</c>, and a byte scan of the whole image (403,488,768 B) for every
	/// byte/dword store encoding of <c>+0x330</c> finds exactly one writer: the constructor's
	/// <c>MOV byte [RDI+0x330],0</c> at <c>141e8416e</c>. The shipped binary therefore never turns
	/// the gate on, the histogram chain stays dispatched but its result is not multiplied, and the
	/// viewer reproduces that by default. <c>--eye-adaptation</c> applies the computed exposure
	/// anyway (the number is printed either way).
	/// </summary>
	internal static bool EyeAdaptationMultiply { get; set; }

	// Eye adaptation GPU state (histogram buffers, cbHistogram, root signature, PSOs, readback).
	private readonly EyeAdaptationPass _eye = new();

	// Prop pass GPU state (root signature, pipelines, SRV heap, per-frame tables, b1 shadow block).
	private readonly PropPass _props = new();
	private readonly Dictionary<int, PropGpuMesh> _propMeshByModel = new();
	private readonly List<ID3D12Resource> _propTextureResources = new();
	private TextureMemoryBudget? _textureBudget;
	private PropScene? _propScene;
	private Func<string, byte[]?>? _textureReader;

	// Failure-highlighting debug mode (FailureMarkers.cs): the shipped failure_mesh.rdm box drawn at
	// the instances whose asset the prop loader reported as missing. Off by default, matching
	// engine.ini "EnableFailureHighlighting": false; --failure-markers / F4 turn it on.
	private PropGpuMesh? _failureMarkerMesh;
	private ID3D12DescriptorHeap? _failureSrvHeap;
	private IReadOnlyList<FailureMarker> _failureMarkers = [];
	private int _lastDrawnMarkers = -1;

	// In-viewer debug log overlay (engine/tooling, not game data).
	private ID3D12RootSignature? _textRootSignature;
	private ID3D12PipelineState? _textPipeline;
	private ID3D12PipelineState? _textBackgroundPipeline;
	private ID3D12DescriptorHeap? _textSrvHeap;
	private ID3D12Resource? _textAtlasTexture;
	private ID3D12Resource? _textVertexBuffer;
	private int _textVertexCapacity;
	private TextAtlas? _textAtlas;
	// The log panel's filter, scroll, selection and search (pure, shared with the tests).
	private readonly LogPanelState _logPanel = new();
	private LogPanelFrame? _logFrame;
	private LogPanelPaint? _logPaint;
	private LogDock _logDock;
	private string _logHoverPath = "";
	private LogWindowHost? _logWindow;
	private readonly System.Diagnostics.Stopwatch _overlayClock = System.Diagnostics.Stopwatch.StartNew();
	private double _lastOverlayBuild;
	private double _fps;
	private double _frameMs;
	private bool _logVisible = LogPanelAtStart;
	private int _logVersion = -1;
	// Viewer rule: the log panel is resizable by dragging its bottom-right corner. 0 = content-sized.
	private float _logPanelWidth;
	private float _logPanelHeight;
	private float _logPanelLeft;
	private float _logPanelTop;
	private float _logPanelRight;
	private float _logPanelBottom;
	private bool _logResizing;
	private int _logVertexCount;
	private int _logBackdropVertexCount;
	private bool _panelLogged;

	[StructLayout(LayoutKind.Sequential)]


	private sealed class PropGpuMesh
	{
		public required ID3D12Resource VertexBuffer { get; init; }
		public required ID3D12Resource IndexBuffer { get; init; }
		public required uint VertexCount { get; init; }
		public required uint IndexCount { get; init; }
		public required int TextureIndex { get; init; }
		/// <summary>Heap slot of the <c>cModelNormalTex</c> at <c>t3</c>, or -1 when the material has none.</summary>
		public required int NormalTextureIndex { get; init; }

		/// <summary>
		/// The textures behind <see cref="TextureIndex"/> / <see cref="NormalTextureIndex"/> /
		/// <see cref="MetallicTextureIndex"/>, or null. The distance-cluster atlas reads them in a
		/// compute pass, which needs them in ALL_SHADER_RESOURCE, so the cluster build transitions them
		/// once (a superset of the pixel state the prop pass uses).
		/// </summary>
		public ID3D12Resource? DiffuseResource { get; init; }

		/// <inheritdoc cref="DiffuseResource"/>
		public ID3D12Resource? NormalResource { get; init; }

		/// <inheritdoc cref="DiffuseResource"/>
		public ID3D12Resource? MetallicResource { get; init; }
		/// <summary>toneMap.x when a normal map is bound: 1 + gloss factor (model/SimplePBR; 1 = gloss 0 for Terrain), or -1 for Plant.</summary>
		public required float GlossEncoding { get; init; }
		/// <summary>
		/// Shadow-caster cutout threshold. Plant: cShadowAlphaRef (psPlantShadow, prop_plant.fx:860-866,
		/// carried by all 42 shipped Plant props; declared default 0.3 at :134-141). Others: AlphaRef.
		/// </summary>
		public required float ShadowAlphaRef { get; init; }
		/// <summary>Prop-heap slot of this draw's cModelMetallicTex, or -1.</summary>
		public required int MetallicTextureIndex { get; init; }
		/// <summary>Linear cEmissiveColor for a glowing model-family draw, zero otherwise.</summary>
		public required Vector3 EmissiveLinear { get; init; }
		/// <summary>GLOW_ENABLED on a model-family draw, independent of the emissive colour.</summary>
		public required bool GlowEnabled { get; init; }
		public required Vector3 DiffuseColor { get; init; }
		public required float AlphaRef { get; init; }
		public required bool DoubleSided { get; init; }

		/// <summary>
		/// The terrain-adapt mode the viewer's own vertex paths apply: <see cref="PropConstantLayout.TerrainAdaptNone"/>,
		/// <see cref="PropConstantLayout.TerrainAdaptRelative"/> or <see cref="PropConstantLayout.TerrainAdaptAbsolute"/>.
		/// Read from the MODEL's material (<see cref="PropModel.AdjustToTerrainHeight"/> /
		/// <see cref="PropModel.AbsoluteTerrainAdaption"/>); <c>.prp</c> props keep the instance's own
		/// <c>AdaptTerrainHeight</c> flag and use <see cref="PropConstantLayout.TerrainAdaptRelative"/>.
		/// </summary>
		public float TerrainAdaptMode { get; init; }

		/// <summary>
		/// The part's material asks for <c>VERTEX_COLORED_TERRAIN_ADAPTION</c>: the shipped model variant
		/// reproduces it (<c>model_materials.fxh:415-418</c> defines <c>VERTEX_COLOR_ENABLED</c>), while the
		/// viewer's Prop.hlsl and shadow vertex layout have no model vertex colour, so a fallback draw keeps
		/// the stored Y and reports it.
		/// </summary>
		public bool VertexColouredAdapt { get; init; }

		/// <summary>
		/// The mode the shadow pass applies to a vertex-coloured part: its own layout has no vertex colour,
		/// so the shadow takes the arm without the lerp (relative for a vertex-coloured-only material,
		/// absolute for an absolute + vertex-coloured one). Reported once per mesh as a RenderOmission.
		/// </summary>
		public float ShadowTerrainAdaptMode { get; init; }

		/// <summary>
		/// The part comes from a <c>.prp</c> document (<c>Part.Type</c> non-empty): its terrain adaption is
		/// the instance flag from the prop grid, not the <c>.cfg</c> MATERIAL tags behind
		/// <see cref="TerrainAdaptMode"/>.
		/// </summary>
		public bool FromPropDocument { get; init; }
		/// <summary>The MATERIAL's <c>WATER_CUTOUT_ENABLED</c>: the fallback PSO writes the ocean cut-out stencil.</summary>
		public bool WaterCutout { get; init; }
		/// <summary>The compiled cloth.fx Default pass of this ShaderID 0 part (Rendering/Dx12Viewer.ShippedCloth.cs).</summary>
		public ShippedModelMesh1800? ShippedCloth { get; set; }

		/// <summary>The shipped coarser levels by level (slot 0 is the mesh's own buffers); null with no ladder.</summary>
		public PropLevelBuffers?[]? Levels { get; init; }

		public bool HasLevel(int level) => level == 0 || Levels?[level] != null;

		/// <summary>Set when this mesh draws through the game's own compiled shaders.</summary>
		public ShippedPlantMesh? Shipped { get; set; }

		/// <summary>Set when this ShaderID 7 mesh draws through the compiled model_water variant.</summary>
		public ShippedModelMesh1800? ModelWater { get; set; }

		/// <summary>Set when this ShaderID 2 MODEL mesh draws through the compiled model_glass variant.</summary>
		public ShippedModelMesh1800? ModelGlass { get; set; }

		/// <summary>The compiled model_pbr pass (ShaderID 8 MODEL part); null keeps Prop.hlsl.</summary>
		public ShippedModelMesh1800? ModelPbr { get; set; }

		/// <summary>Set when this .cfg Terrain DECAL mesh draws through the compiled decal_pbr variant.</summary>
		public ShippedModelMesh1800? ShippedDecal { get; set; }

		/// <summary><see cref="PropCuller.CategoryOf"/> for a <c>.prp</c> prop; <see cref="PropCuller.NotAProp"/> otherwise.</summary>
		public int DistanceCategory { get; init; } = PropCuller.NotAProp;

		public required Vector3 LocalCenter { get; init; }
		public required float LocalRadius { get; init; }
		/// <summary>
		/// Index into the engine's 9-entry <c>.prp</c> type table <c>PTR_DAT_1451f17f0</c>:
		/// <c>[0] SimplePBR [1] Plant [2] Grass [3] Pebble [4] Arctic [5] Decal [6] Terrain
		/// [7] Decal Detail [8] Impostor</c> (docs/anno1800/ANNO1800-11-VEGETATION.md §3.2). Only the type selects
		/// which fade-distance branch applies at <c>renderer.c</c> 270430–270432, so it must travel
		/// with the mesh. -1 means the <c>.prp</c> named a type not in that table.
		/// </summary>
		public required int PropType { get; init; }

		/// <summary>Decal effect constants (prop_decal.fx:120-130); neutral when the .prp omits them.</summary>
		public float Opacity { get; init; } = 1f;

		/// <inheritdoc cref="Opacity"/>
		public float AlignOnWater { get; init; }

		/// <inheritdoc cref="Opacity"/>
		public float DepthBias { get; init; }

		/// <inheritdoc cref="PropModel.TerrainDecal"/>
		public bool TerrainDecal { get; init; }

		/// <inheritdoc cref="PropModel.ModelDecal"/>
		public bool ModelDecal { get; init; }
		/// <summary>
		/// The <c>.prp</c> <c>Type</c> exactly as the document spells it, kept so an unmapped name can be
		/// printed instead of only counted. Null when the descriptor carried no type.
		/// </summary>
		public required string? PropTypeName { get; init; }
		/// <summary>Terrain-family tint multiply (prop_terrain.fx:564-568); see <see cref="PropDescriptor.UseTerrainTint"/>.</summary>
		public bool UseTerrainTint { get; init; }
		/// <summary>cTerrainTintIntensity for the Plant effect (prop_plant.fx:486), 1 for Terrain.</summary>
		public float TerrainTintIntensity { get; init; } = 1f;
		/// <summary>cBoostTerrainTinting (prop_plant.fx:218-224, default true; filter at :478-484).</summary>
		public bool BoostTerrainTint { get; init; }
		/// <summary>First of this mesh's three root-table-1 descriptors (t0, t9, t10); -1 for the failure marker.</summary>
		public int TripleIndex { get; init; } = -1;
		/// <summary>cTerrainTexRepetition when ENABLE_TERRAIN_MATERIAL applies, else 0.</summary>
		public float TerrainRepetition { get; init; }
		/// <summary>cNormalSkirtHeight of a Terrain-effect prop (prop_terrain.fx:101-108), else 0.</summary>
		public float TerrainSkirtHeight { get; init; }
		/// <summary>Terrain-effect switches: bit0 USE_TERRAIN_TINT, bit1 cUseTerrainGrit, bit2 cAdaptToTerrainNormal.</summary>
		public int TerrainFlags { get; init; }
		/// <summary>
		/// Largest axis of the local bounding box (<c>max(max-min)</c> per axis), the <c>fVar19</c> of
		/// the screen-size test at <c>renderer.c</c> 85370–85378.
		/// </summary>
		public required float WorldExtent { get; init; }

		/// <summary>The <c>.prp</c>'s <c>AlwaysVisible</c>: never removed by the distance or screen-size cull.</summary>
		public bool AlwaysVisible { get; init; }
	}

	private ID3D12Resource? _readback;
	private PlacedSubresourceFootPrint _footprint;
	private ulong _readbackBytes;
	private uint _rowPitch;

	private readonly OrbitCamera _camera;
	/// <summary>
	/// Which engine paths this session runs. Built once from the session's <see cref="GameProfile"/>
	/// (<see cref="RenderPath.For"/>) before any device resource exists, so no per-game branch can be
	/// selected by whether a pass happens to be ready. Every sky/haze/water-sky/spectrum call site reads
	/// this object; a capability the session does not have throws with its name.
	/// </summary>
	private readonly RenderPath _renderPath;

	/// <summary>The engine textures the island's own game names (GameProfile.Paths.EngineTextures).</summary>
	private readonly GameEngineTextureSet _engineTextures;
	private bool _running = true;
	private bool _vsync = InitialVsync();

	/// <summary>
	/// VSync starts from the active engine.ini preset's own <c>VSYNC</c> row (the game's
	/// GraphicSettings toggle, 0x140a70580), and off when the ini or that row is absent — the neutral
	/// identity. <c>V</c> toggles it.
	/// </summary>
	private static bool InitialVsync()
	{
		// The game's own row: engine.ini "VSYNC" in the active Graphics Quality preset (0x140a70580
		// reads the preset's options). Present(0) tears a smooth sea into moving bands at 100+ fps.
		if (GameQualityPreset.Current is { VSync: { } vsync } preset)
		{
			Console.WriteLine($"vsync    {(vsync != 0 ? "on" : "off")} from engine.ini preset {preset.Name} (\"VSYNC\": {vsync}); V toggles");
			return vsync != 0;
		}
		Console.WriteLine("RenderOmission  v-sync: no VSYNC value in the active engine.ini preset; off is the neutral identity (V toggles)");
		return false;
	}
	private int _fpsFrames;
	private double _fpsStart;
	private bool _drag;
	private int _dragButton = -1;
	private int _lastMouseX;
	private int _lastMouseY;

	private Dx12Viewer(nint hwnd, int width, int height, bool headless, GameProfile profile, OrbitCamera camera, System.Windows.Interop.D3DImage? wpfImage)
	{
		ViewerSwitches.ReportNonDefaults();
		_hwnd = hwnd;
		_width = width;
		_height = height;
		_headless = headless;
		_camera = camera;
		_wpfImage = wpfImage;
		// The session's render path is fixed here, from the profile and before any pass exists.
		_renderPath = RenderPath.For(profile);
		// The game's own precompiled shader cache (Documents\<game>\shaders\precompiled) is the
		// engine's record of which .fxo variant it compiled on this machine; install it before any
		// effect family is loaded so variant selection reads it first.
		GameShaderCache.Install(_renderPath.Game);
		_engineTextures = profile.Paths.EngineTextures;
	}

	public static Dx12Viewer Create(nint hwnd, int width, int height, bool headless, GameProfile profile, OrbitCamera camera, TerrainMesh terrain, TintAtlas? tint, WaterPlane? water = null, PropScene? props = null, Func<string, byte[]?>? textureReader = null, System.Windows.Interop.D3DImage? wpfImage = null, WaterfallScene? waterfalls = null)
	{
		Dx12Viewer viewer = new(hwnd, width, height, headless, profile, camera, wpfImage);
		viewer.Initialize(terrain, tint, water, props, textureReader, waterfalls);
		return viewer;
	}

	/// <summary>Camera-driven residency budget in bytes; defaults to the engine's 80 MiB budget.</summary>
	public long StreamBudgetBytes
	{
		get => _streamBudgetBytes;
		set => _streamBudgetBytes = Math.Max(1L, value);
	}

	/// <summary>The adapter the renderer runs on (for the settings panel).</summary>
	public string AdapterName => _adapter?.Description.Description ?? "NOT FOUND";

	/// <summary>The MSAA sample count in use (viewer state, not a shipped value).</summary>
	public int MsaaSamples => _msaaSamples;

	/// <summary>Size the renderer was created with.</summary>
	public (int Width, int Height) RenderSize => (_width, _height);

	/// <summary>Frames per second measured over the last half second (0 until the first sample).</summary>
	public double Fps => _fps;

	private readonly System.Diagnostics.Stopwatch _initClock = new();

	/// <summary>GPU-local vertex/index buffers, filled on the copy queue (created with the device).</summary>
	private StaticBufferUploader? _staticUploads;

	/// <summary>The Agility SDK device factory, or null when the system runtime is used (printed).</summary>
	private AgilityRuntime? _agility;

	/// <summary>DXGI non-local (system) memory budget, 0 when the adapter does not report it.</summary>
	private ulong _nonLocalBudgetBytes;

	/// <summary>
	/// Records the time spent in <paramref name="finished"/> as stage <c>init.&lt;name&gt;</c> and
	/// starts timing <paramref name="next"/>. Returns <paramref name="next"/> so it replaces the
	/// plain <c>stage = "..."</c> assignment that names the failing step on an exception.
	/// </summary>
	private string InitStage(string finished, string next)
	{
		// Every buffer a finished step recorded is on the GPU before the next step can use it.
		_staticUploads?.Flush();
		if (_batchLoads)
		{
			LoadFlush();
		}
		Log.StageEvent("init." + finished, _initClock.Elapsed.TotalMilliseconds);
		LogMemory("init." + finished);
		_initClock.Restart();
		return next;
	}

	/// <summary>Committed (private) bytes of the process and the managed heap after a stage: where the viewer's memory goes.</summary>
	internal static void LogMemory(string stage)
	{
		using System.Diagnostics.Process self = System.Diagnostics.Process.GetCurrentProcess();
		GCMemoryInfo gc = GC.GetGCMemoryInfo();
		Console.WriteLine($"memory   {stage,-24} private {self.PrivateMemorySize64 / 1048576,7:N0} MiB  managed heap {GC.GetTotalMemory(false) / 1048576,6:N0} MiB (committed {gc.TotalCommittedBytes / 1048576:N0} MiB)  working set {self.WorkingSet64 / 1048576:N0} MiB");
	}

	private void Initialize(TerrainMesh terrain, TintAtlas? tint, WaterPlane? water, PropScene? props, Func<string, byte[]?>? textureReader, WaterfallScene? waterfalls = null)
	{
		// One line per session: which engine is drawing this frame and which subsystem each path
		// turned on or off. It comes from the profile above, so it is a statement about the session,
		// not about whatever a loader happened to resolve.
		Console.WriteLine(_renderPath.Banner);
		Log.SetRunInfo("renderPath", _renderPath.Banner);
		LogMemory("init.start");
		string stage = "factory";
		_initClock.Restart();
		_textureReader = textureReader;
		_waterPlane = water;
		// The island's own surface model, selected before any shader compiles: the material set's
		// <ShaderType> (engine effect table 0x1451f56f0). Nothing here names a region.
		_variant = TerrainVariant.For(terrain.Materials);
		_variant.Report();
		_tintColor = TintColorSettings.Load(textureReader, out string tintColorSource);
		Console.WriteLine($"tint     colour constants from {tintColorSource}: CrFromCr {_tintColor.CrFromCr:0.####}  CbFromCb {_tintColor.CbFromCb:0.####}  CrFromCrG {_tintColor.CrFromCrG:0.####}  CbFromCbB {_tintColor.CbFromCbB:0.####}  chroma {_tintColor.ChromaOffset:0.####}  gamma {_tintColor.Gamma:0.####}  scale {_tintColor.Scale:0.####}");
		try
		{
			// The debug layer requires the DXGI factory to be created with the debug flag; creating it
			// without it makes D3D12CreateDevice fail with DXGI_ERROR_DEVICE_RESET on this driver.
			_factory = DXGI.CreateDXGIFactory2<IDXGIFactory4>(DebugDevice);
			IDXGIAdapter1? adapter = EngineAdapter.Select(_factory, EngineIni.Load(EngineIni.DefaultPath)?.Int("RenderEngine", "Adapter"));
			if (adapter == null)
			{
				throw new InvalidOperationException("no DXGI adapter");
			}
			stage = InitStage(stage, "device");
			_agility = AgilityRuntime.TryCreate("renderer");
			Log.SetRunInfo("d3d12Runtime", _agility != null ? $"Agility SDK {_agility.SdkVersion}" : "system");
			Log.SetRunInfo("gpu", adapter.Description.Description);
			Log.SetRunInfo("featureLevel", "12_0");
			// The shipped game requires D3D_FEATURE_LEVEL_12_0 with no fallback:
			//   CDevice3D12::CreateDevice (0x141d45e50) -> D3D12CreateDevice(adapter, 0xC000, ...)
			// Recovered from Anno1800.exe; this install runs the DX12 backend.
			// --debug-device: the debug layer must be enabled before the device exists, and the
			// InfoQueue is attached after it. A missing Graphics Tools install is a warning, not a
			// failure: the viewer still renders, it just cannot capture validation messages.
			(IntPtr debugPointer, bool debugLayerEnabled) = AcquireDebugLayer();
			EnableDred();
			CreateDevice(adapter, debugPointer, debugLayerEnabled);

			ApplyAdapterBudgets(adapter);

			stage = InitStage(stage, "queue");
			CreateQueueAndTimers(adapter);

			stage = InitStage(stage, "swapchain");
			CreateSwapChainOrPresenter(adapter);

			stage = InitStage(stage, "msaa");
			_msaaSamples = ChooseMsaaSamples();
			stage = InitStage(stage, "descriptor-heaps");
			CreateDescriptorHeaps();

			stage = InitStage(stage, "render-targets");
			CreateRenderTargets();

			stage = InitStage(stage, "depth");
			CreateDepthResources();

			stage = InitStage(stage, "pipeline");
			CreatePipeline();

			stage = InitStage(stage, "commands");
			CreateCommandInfrastructure();

			stage = InitStage(stage, "geometry");
			CreateGeometry(terrain);
			stage = InitStage(stage, "tint");
			CreateTintTexture(tint);
			CreateTerrainTintMapTexture(terrain);
			CreateAlbedoTexture(terrain);
			CreatePageNormals(terrain);
			CreateBakePool(terrain);
			stage = InitStage(stage, "water");
			CreateWater(terrain, water, textureReader);
			stage = InitStage(stage, "waterfalls");
			CreateWaterfalls(waterfalls, textureReader);
			stage = InitStage(stage, "props");
			if (props != null)
			{
				// The engine's vegetation scatter (shipped prop_generate.fx): its instances join the scene before the
				// prop geometry is built, so they draw through the same Plant/Grass paths as the PropGrid props.
				props = RunShippedPropGenerate(props, terrain);
				using (Log.Time("init.propgeometry"))
				{
					CreatePropGeometry(props, textureReader);
				}
			}
			using (Log.Time("init.probebake"))
			{
				ProbeShippedTerrainBake(terrain);
			}
			using (Log.Time("init.shippedbake"))
			{
				CreateShippedTerrainBake(terrain);
			}
			using (Log.Time("init.shippeddraw"))
			{
				CreateShippedTerrainDraw(terrain);
			}
			using (Log.Time("init.shippedinland"))
			{
				CreateShippedInlandWater(terrain);
			}
			using (Log.Time("init.shippedocean"))
			{
				CreateEngineOcean();
			}
			stage = InitStage(stage, "colour-grading");
			CreateColorGradingLut(textureReader, terrain);
			stage = InitStage(stage, "blue-noise");
			CreateBlueNoiseTexture(textureReader);
			stage = InitStage(stage, "bloom");
			CreateBloom(textureReader, terrain);
			stage = InitStage(stage, "failure-markers");
			CreateFailureMarkers(props, textureReader);
			stage = InitStage(stage, "sky");
			CreateSky(terrain, textureReader);
			stage = InitStage(stage, "text");
			CreateTextOverlay();

			if (_headless)
			{
				stage = InitStage(stage, "readback");
				PrepareReadback();
			}
			InitStage(stage, "done");
			EndLoadBatch();
			Log.StageEvent("init.shader-compile", ShaderCompileMilliseconds);
			Console.WriteLine($"timing   shader bytecode cache: {ShaderBytecodeCache.Hits} hit(s), {ShaderBytecodeCache.Misses} compiled, {ShaderBytecodeCache.Failures} I/O failure(s), {ShaderCompileMilliseconds:0} ms in {ShaderBytecodeCache.Location} (viewer speed rule; key = compiler + model + stage + entry + source hash)");
		}
		catch (Exception ex)
		{
			throw new InvalidOperationException($"DX12 init stage '{stage}' failed: {ex.Message}", ex);
		}
	}

	/// <summary>
	/// Enables the D3D12 debug layer before device creation: the Agility configuration interface when
	/// present, the system export otherwise, plus GPU-based validation when requested. A missing
	/// Graphics Tools install is a warning, not a failure — it returns a zero pointer and the viewer
	/// still renders, it just cannot capture validation messages.
	/// </summary>
	private (IntPtr Pointer, bool Enabled) AcquireDebugLayer()
	{
		IntPtr debugPointer = IntPtr.Zero;
		bool debugLayerEnabled = false;
		if (DebugDevice)
		{
			try
			{
				Guid iid = typeof(ID3D12Debug).GUID;
				int hr;
				if (_agility != null)
				{
					// The debug layer must belong to the runtime that creates the device: with the
					// Agility SDK that is the factory's configuration interface, not the system export.
					hr = _agility.Factory.GetConfigurationInterface(D3D12DebugClsId, out ID3D12Debug? factoryDebug).Code;
					if (hr >= 0 && factoryDebug != null)
					{
						debugPointer = factoryDebug.NativePointer;
						Marshal.AddRef(debugPointer); // owned by the finally below, like the system path
						factoryDebug.Dispose();
					}
				}
				else
				{
					hr = D3D12GetDebugInterfaceNative(ref iid, out debugPointer);
				}
				if (hr < 0 || debugPointer == IntPtr.Zero)
				{
					throw new SharpGen.Runtime.SharpGenException($"D3D12GetDebugInterface 0x{hr:X8}");
				}
				// ID3D12Debug vtable: IUnknown 0-2, EnableDebugLayer 3.
				IntPtr vtable = Marshal.ReadIntPtr(debugPointer);
				EnableDebugLayerFn enable = Marshal.GetDelegateForFunctionPointer<EnableDebugLayerFn>(Marshal.ReadIntPtr(vtable, 8 * 3));
				enable(debugPointer);
				debugLayerEnabled = true;
				if (GpuValidation)
				{
					// ID3D12Debug1: SetEnableGPUBasedValidation is slot 5 (IUnknown 0-2,
					// EnableDebugLayer 3, DisableDebugLayer 4, SetEnableGPUBasedValidation 5).
					Guid debug1Iid = new("77ACCE80-638E-4E65-8895-C1F23386863E");
					if (Marshal.QueryInterface(debugPointer, in debug1Iid, out IntPtr debug1) == 0 && debug1 != IntPtr.Zero)
					{
						try
						{
							IntPtr debug1Vtable = Marshal.ReadIntPtr(debug1);
							SetGpuValidationFn setGpu = Marshal.GetDelegateForFunctionPointer<SetGpuValidationFn>(Marshal.ReadIntPtr(debug1Vtable, 8 * 5));
							setGpu(debug1, 1);
						}
						finally
						{
							Marshal.Release(debug1);
						}
					}
				}
				Console.WriteLine($"device   D3D12 debug layer enabled{(GpuValidation ? " with GPU-based validation" : "")}");
			}
			catch (Exception exception) when (exception is SharpGen.Runtime.SharpGenException or DllNotFoundException or EntryPointNotFoundException)
			{
				Console.WriteLine($"RenderOmission  device: D3D12 debug layer unavailable ({exception.Message}); validation messages will not be captured");
				debugPointer = IntPtr.Zero;
			}
		}
		return (debugPointer, debugLayerEnabled);
	}

	/// <summary>
	/// Creates the D3D12 device and, when the debug layer is active, attaches the InfoQueue. The debug
	/// pointer is released in the finally on every path. A device-creation failure with the layer
	/// active is rethrown, never silently retried without it (ViewerApp turns it into exit 2).
	/// </summary>
	private void CreateDevice(IDXGIAdapter1 adapter, IntPtr debugPointer, bool debugLayerEnabled)
	{
		try
		{
			_deviceContext.AttachDevice(_agility != null
				? _agility.Factory.CreateDevice<ID3D12Device>(adapter, FeatureLevel.Level_12_0)
				: D3D12CreateDevice<ID3D12Device>(adapter, FeatureLevel.Level_12_0));
		}
		catch (SharpGen.Runtime.SharpGenException exception) when (debugLayerEnabled)
		{
			// This driver/install cannot create a device with the debug layer (DEVICE_RESET on the
			// current NVIDIA driver). Do not silently retry without it: a validation gate that ran
			// without validation is a false pass. ViewerApp turns this into exit 2 for
			// --debug-device.
			Console.WriteLine($"RenderOmission  device: device creation with the D3D12 debug layer failed ({exception.Message}); no validation ran");
			throw;
		}
		finally
		{
			if (debugPointer != IntPtr.Zero)
			{
				Marshal.Release(debugPointer);
			}
		}
		if (debugLayerEnabled)
		{
			_validation.Attach(_device);
		}
	}

	/// <summary>
	/// Creates one allocator per frame, the load command list (closed, so the batch can record on it),
	/// the fence, and opens the load batch with the non-local budget. Must run after CreatePipeline:
	/// the command list is created on the terrain pipeline.
	/// </summary>
	private void CreateCommandInfrastructure()
	{
		_allocators = new ID3D12CommandAllocator[FrameCount];
		for (int i = 0; i < FrameCount; i++)
		{
			_allocators[i] = _device.CreateCommandAllocator(CommandListType.Direct);
		}
		_commandList = _device.CreateCommandList<ID3D12GraphicsCommandList>(0, CommandListType.Direct, _allocators[0], _terrainPipeline);
		_commandList.Close();
		_gpuFence = new GpuFence(_device);
		BeginLoadBatch(_nonLocalBudgetBytes);
	}

	/// <summary>
	/// Creates the depth buffer, its DSV (multisampled when MSAA is active) and the depth copy/SRV
	/// the water passes sample.
	/// </summary>
	private void CreateDepthResources()
	{
		_depth = CreateDepthBuffer(_width, _height);
		_device.CreateDepthStencilView(_depth, new DepthStencilViewDescription { Format = FrameDepthFormat, ViewDimension = _msaaSamples > 1 ? DepthStencilViewDimension.Texture2DMultisampled : DepthStencilViewDimension.Texture2D }, _dsvHeap.GetCPUDescriptorHandleForHeapStart());
		CreateDepthSrv();
		CreateDepthCopy();
	}

	/// <summary>
	/// Creates either the WPF D3DImage shared-surface presenter (fixed size) or the flip-discard
	/// swap chain, and records the first frame index in both cases.
	/// </summary>
	private void CreateSwapChainOrPresenter(IDXGIAdapter1 adapter)
	{
		if (_wpfImage != null)
		{
			// WPF D3DImage can only take an IDirect3DSurface9, so the D3D12 frame goes through the
			// shared-surface bridge instead of a swap chain. Fixed size: the host window does not
			// resize the image (a resize rebuilds the whole bridge).
			_presenter = D3DImagePresenter.Create(_width, _height, _wpfImage, _device, adapter, _hwnd);
			_frameIndex = 0;
			Console.WriteLine($"present  WPF D3DImage {_width}x{_height}: D3D12 -> D3D11 shared -> D3D9Ex surface (two GPU copies per frame; D3DImage accepts only IDirect3DSurface9)");
		}
		else
		{
			// Matches CDevice3D12::SetupSwapChain (0x141d461d0): FLIP_DISCARD, 2 buffers,
			// RENDER_TARGET_OUTPUT, SCALING_STRETCH, ALPHA_MODE_IGNORE, ALLOW_MODE_SWITCH,
			// SampleDesc {1,0}, CreateSwapChainForHwnd(queue, hwnd, ...), then
			// MakeWindowAssociation(hwnd, 7).
			SwapChainDescription1 swapChainDescription = new(
				(uint)_width,
				(uint)_height,
				Format.B8G8R8A8_UNorm,
				false,
				Usage.RenderTargetOutput,
				FrameCount,
				Scaling.Stretch,
				SwapEffect.FlipDiscard,
				AlphaMode.Ignore,
				SwapChainFlags.AllowModeSwitch);
			using IDXGISwapChain1 swapChain1 = _factory.CreateSwapChainForHwnd(_queue, _hwnd, swapChainDescription);
			_swapChain = swapChain1.QueryInterface<IDXGISwapChain3>();
			_frameIndex = (int)_swapChain.CurrentBackBufferIndex;
			// The game passes 7 = DXGI_MWA_VALID (NO_WINDOW_CHANGES|NO_ALT_ENTER|NO_PRINT_SCREEN).
			// Vortice names that value Valid; IgnoreAll is only 1.
			_factory.MakeWindowAssociation(_hwnd, WindowAssociationFlags.Valid);
		}
	}

	/// <summary>
	/// Creates the direct queue, the per-pass GPU timers that belong to it, the static uploader and
	/// records the adapter. The timers' labels name what each per-game span covers.
	/// </summary>
	private void CreateQueueAndTimers(IDXGIAdapter1 adapter)
	{
		_deviceContext.AttachQueue(_device.CreateCommandQueue(CommandListType.Direct, CommandQueuePriority.Normal, CommandQueueFlags.None, 0));
		// Per-pass GPU timestamps, created with the queue they belong to: one heap sized for the
		// frames in flight, one readback per slot. The labels say what the per-game spans cover,
		// so a table from one game is never read as the other's.
		_gpu = GpuTimers.Create(_device, _queue, FrameCount, $"sky = {_renderPath.Sky}, haze = {_renderPath.Haze}");
		FrameStats.Gpu = _gpu;
		_staticUploads = new StaticBufferUploader(_device);
		_adapter = adapter;
	}

	/// <summary>
	/// Applies the adapter's own memory budgets: the atlas edge comes from DXGI local-memory budget
	/// (never a viewer constant), and the texture budget from DedicatedVideoMemory.
	/// </summary>
	private void ApplyAdapterBudgets(IDXGIAdapter1 adapter)
	{
		// The albedo/normal atlas edge is decided by the island's own density and by what this
		// adapter can hold, not by a viewer constant: the budget is the adapter's own
		// DXGI_QUERY_VIDEO_MEMORY_INFO.Budget for local memory.
		if (adapter is IDXGIAdapter3 adapter3)
		{
			try
			{
				QueryVideoMemoryInfo memory = adapter3.QueryVideoMemoryInfo(0, MemorySegmentGroup.Local);
				TerrainBuilder.AtlasBudgetBytes = (long)memory.Budget;
				_nonLocalBudgetBytes = adapter3.QueryVideoMemoryInfo(0, MemorySegmentGroup.NonLocal).Budget;
			}
			catch (SharpGen.Runtime.SharpGenException exception)
			{
				Log.Omission("device.videoMemoryBudget", $"device: video memory budget unavailable (0x{(uint)exception.HResult:X8} {exception.Message}); no atlas budget is applied");
				TerrainBuilder.AtlasBudgetBytes = null;
			}
		}

		if (adapter != null)
		{
			ulong dedicated = (ulong)adapter.Description1.DedicatedVideoMemory;
			_textureBudget = TextureMemoryBudget.Create(dedicated, TextureQuality.StartLevel, IslandEditor.Core.Games.EngineIni.Load(IslandEditor.Core.Games.EngineIni.DefaultPath)?.DisableTmmu);
			Console.WriteLine($"texture  budget from DedicatedVideoMemory {dedicated / 1048576.0:N0} MiB at level {TextureQuality.StartLevel}: {_textureBudget}");
		}
	}

	/// <summary>
	/// Creates the RTV/DSV/SRV heaps in the order the later resource views need. The SRV heap is
	/// shader-visible and sized for the terrain slots, the material-map array and the water pass.
	/// </summary>
	private void CreateDescriptorHeaps()
	{
		_rtvHeap = DescriptorHeapFactory.Create(_device, DescriptorHeapType.RenderTargetView, FrameCount, DescriptorHeapFlags.None);
		_dsvHeap = DescriptorHeapFactory.Create(_device, DescriptorHeapType.DepthStencilView, 1, DescriptorHeapFlags.None);
		// 26: slots 0..22 terrain SRVs, 23 the tint CBV, 24 the per-node normal-page array (t23),
		// 25 its page-cell indirection (t24), 26 the material height array (t25).
		// 34..161 = per-material maps (space1 t0..t127); 162..178 = the water pass: t40 WaterInfos,
		// t41/t42 wave volumes, t43 foam, t44 flow, t45 noise3d, t46 shadow, t47 spare,
		// t48 large-wave displacement, t49/t50 gradient maps, t51 perlin, t52 cNoiseTex2,
		// t53 the coarse height map, t54/t55 the surf state maps, t56 the surf normals.
		_srvHeap = DescriptorHeapFactory.Create(_device, DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, MaterialMapSlot + MaterialMapSlots + 32, DescriptorHeapFlags.ShaderVisible);
	}

	private void CreateRenderTargets()
	{
		CpuDescriptorHandle rtvStart = _rtvHeap.GetCPUDescriptorHandleForHeapStart();
		uint rtvSize = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
		_renderTargets = new ID3D12Resource[FrameCount];
		for (int i = 0; i < FrameCount; i++)
		{
			if (_swapChain != null)
			{
				_renderTargets[i] = _swapChain.GetBuffer<ID3D12Resource>((uint)i);
			}
			else
			{
				// Offscreen presentation: the frame is copied into the D3DImage bridge's shared
				// texture. The docs' performance tip: give the runtime the clear value at creation
				// so the driver can pick the fastest clear path.
				ResourceDescription targetDescription = ResourceDescription.Texture2D(
					Format.B8G8R8A8_UNorm, (uint)_width, (uint)_height, 1, 1, 1, 0, ResourceFlags.AllowRenderTarget);
				_renderTargets[i] = _device.CreateCommittedResource(
					new HeapProperties(HeapType.Default),
					HeapFlags.None,
					targetDescription,
					ResourceStates.RenderTarget,
					new ClearValue(Format.B8G8R8A8_UNorm, ClearColor));
			}
			CpuDescriptorHandle handle = rtvStart;
			handle = DescriptorTable.At(rtvStart, rtvSize, (uint)i);
			_device.CreateRenderTargetView(_renderTargets[i], null, handle);
		}
		if (_swapChain != null)
		{
			_frameIndex = (int)_swapChain.CurrentBackBufferIndex;
		}
	}

	/// <summary>Recreates the size-dependent resources after a window resize (WM_SIZE).</summary>
	/// <summary>
	/// Bumped by <see cref="OnResize"/> after the frame depth, the depth copy and its sample-0 copy are recreated. Tables
	/// that hold views of them and are not rewritten every frame (engine ocean surface, physical-waves dispatch) rewrite
	/// when their recorded version differs; the GPU is idle at that point because the resize waited for it.
	/// </summary>
	private int FrameTargetsVersion { get; set; }

	public void OnResize(int width, int height)
	{
		if (_swapChain == null || width <= 0 || height <= 0 || (width == _width && height == _height))
		{
			return;
		}		WaitForGpuIdle();
		_width = width;
		_height = height;
		foreach (ID3D12Resource target in _renderTargets)
		{
			target.Dispose();
		}
		_depth?.Dispose();
		_readback?.Dispose();
		_readback = null;
		// Same flags as creation: ResizeBuffers replaces them, and None dropped ALLOW_MODE_SWITCH.
		_swapChain.ResizeBuffers(FrameCount, (uint)width, (uint)height, Format.B8G8R8A8_UNorm, SwapChainFlags.AllowModeSwitch);
		CreateRenderTargets();
		_depth = CreateDepthBuffer(width, height);
		_device.CreateDepthStencilView(_depth, new DepthStencilViewDescription { Format = FrameDepthFormat, ViewDimension = _msaaSamples > 1 ? DepthStencilViewDimension.Texture2DMultisampled : DepthStencilViewDimension.Texture2D }, _dsvHeap.GetCPUDescriptorHandleForHeapStart());
		CreateDepthSrv();
		CreateDepthCopy();
		// Every descriptor written for the frame depth, its copy or the sample-0 copy now points at a destroyed resource;
		// table owners compare this version before drawing and rewrite (FrameTargetsVersion).
		FrameTargetsVersion++;
		// The scene colour target and the three half-res bright targets follow the frame size
		// (default.pfx:1-3 declares them at 0.5 x 0.5); their views are rewritten on the same
		// descriptor handles, so nothing else has to be rebound.
		CreateBloomTargets();
		// The planar reflection targets follow the back-buffer size too (the engine's 774/775/776 are
		// 1.0 x the back buffer), and their two SRVs are rewritten on the same descriptor handles.
		ResizeReflection();
		if (_headless)
		{
			PrepareReadback();
		}
	}

	private void WaitForGpuIdle()
	{
		WaitForFenceValue(_gpuFence.Signal(_queue));
	}

	/// <summary>Waits for the GPU with the shutdown bound, so a lost queue cannot keep the process alive.</summary>
	private void WaitForGpuIdleForShutdown()
	{
		_gpuFence.Wait(_gpuFence.Signal(_queue), ShutdownFenceTimeoutMs);
	}

	private void CreateGeometry(TerrainMesh terrain)
	{
		_terrain = terrain;
		_nodeBounds = TerrainNodeSelection.BuildBounds(terrain);
		if (_nodeBounds != null)
		{
			Console.WriteLine(_nodeBounds.Source.StartsWith("RenderOmission", StringComparison.Ordinal) ? _nodeBounds.Source : "nodes    " + _nodeBounds.Source);
		}
		_exposure = terrain.Exposure;
		_toneMapMaxLinear = terrain.ToneMapMaxLinear;
		_toneMapWhite = terrain.ToneMapWhite;
		_toneMappingEnabled = terrain.ToneMappingEnabled;
		// The engine's HDR fix is the eye-adaptation multiply at posteffect_aa_bloom.fx:412 (and
		// :180 in the AA sample loop), gated by cUseEyeAdaptation: the post chain reads
		// cExposureBuffer[0], which RunEyeAdaptation writes with the shipped compute chain.
		ReportPostEffectOmissions();
		_chunks = terrain.Chunks;
		_streamBudgetBytes = EngineResidencyBudget;
		if (_chunks.Count == 0)
		{
			_vertexBuffer = _staticUploads!.Create(MemoryMarshal.AsBytes(terrain.Vertices.AsSpan()));
			_indexBuffer = _staticUploads.Create(MemoryMarshal.AsBytes(terrain.Indices.AsSpan()));
			_staticUploads.Flush();

			_vertexCount = (uint)terrain.Vertices.Length;
			_indexCount = (uint)terrain.Indices.Length;
		}

	}

	/// <summary>
	/// Creates the depth SRV for the depth resource at descriptor slot 6 (<c>t7</c> in the
	/// water signature, which binds a one-descriptor table at that register). The water pass reads it
	/// to blend the shipped shallow colour into the deep one by how much water lies between the surface
	/// and the seabed — the engine's <c>cWaterQuality</c> lerp (<c>water_ocean.fx:443</c>). The resource
	/// is <c>R32G8X24_Typeless</c> so this SRV and the <c>D32_Float_S8X24_UInt</c> DSV share one
	/// allocation, and the SRV names <see cref="FrameDepthSrvFormat"/> — the only float cast D3D12
	/// allows from that family.
	/// <para>
	/// <c>MipLevels</c> must be stated: the struct default is 0, which is not a valid view of a
	/// one-mip resource, and the resulting invalid descriptor made the next
	/// <c>CreateGraphicsPipelineState</c> fail with <c>E_INVALIDARG</c>.
	/// </para>
	/// </summary>
	private void CreateDepthSrv()
	{
		CpuDescriptorHandle handle = _srvHeap.GetCPUDescriptorHandleForHeapStart();
		handle.Ptr += (nuint)(_device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView) * 7);
		if (_msaaSamples > 1)
		{
			_device.CreateSrvNoted(_depth, new ShaderResourceViewDescription
			{
				Format = FrameDepthSrvFormat,
				ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2DMultisampled,
				Shader4ComponentMapping = 5768,
			}, handle);
			return;
		}
		_device.CreateSrvNoted(
			_depth,
			new ShaderResourceViewDescription
			{
				Format = FrameDepthSrvFormat,
				ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
				Shader4ComponentMapping = 5768,
				Texture2D = new Texture2DShaderResourceView
				{
					MostDetailedMip = 0,
					MipLevels = 1,
					PlaneSlice = 0,
				},
			},
			handle);
	}

	/// <summary>
	/// Creates the water's depth copy and writes its SRV at <see cref="WaterPass.DepthCopySrvSlot"/>
	/// (heap slot 187, after the water table's 162..186). The copy is created in
	/// <c>PIXEL_SHADER_RESOURCE</c> because the first frame transitions it from that state; its content
	/// is written by <c>CopyDepthForWater</c> before the water draws.
	/// </summary>
	private void CreateDepthCopy()
	{
		_depthCopy?.Dispose();
		ResourceDescription description = ResourceDescription.Texture2D(
			FrameDepthResourceFormat, (uint)_width, (uint)_height, 1, 1, (uint)Math.Max(1, _msaaSamples), 0,
			ResourceFlags.AllowDepthStencil);
		_depthCopy = _device.CreateCommittedResource(
			new HeapProperties(HeapType.Default),
			HeapFlags.None,
			description,
			ResourceStates.PixelShaderResource,
			null);
		CpuDescriptorHandle handle = _srvHeap.GetCPUDescriptorHandleForHeapStart();
		handle.Ptr += (nuint)(_device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView) * (uint)WaterPass.DepthCopySrvSlot);
		_device.CreateSrvNoted(_depthCopy, new ShaderResourceViewDescription
		{
			Format = FrameDepthSrvFormat,
			ViewDimension = _msaaSamples > 1
				? Vortice.Direct3D12.ShaderResourceViewDimension.Texture2DMultisampled
				: Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
			Shader4ComponentMapping = 5768,
			Texture2D = new Texture2DShaderResourceView { MostDetailedMip = 0, MipLevels = 1, PlaneSlice = 0 },
		}, handle);
		if (_msaaSamples > 1)
		{
			_depthSampleZero ??= new DepthSampleZeroCopy(_device);
			_depthSampleZero.Resize(_depthCopy, FrameDepthSrvFormat, _width, _height);
			Console.WriteLine($"water    cDepthBufferCopy for the shipped inland pass: sample 0 of the {_msaaSamples}x depth copied to a single-sample R32_FLOAT Texture2D (the .fxo declares Texture2D; viewer rule, no depth resolve exists for R32G8X24)");
		}
		// The shipped inland tables hold their own views of this copy and of the colour copy: rebuilt at the next draw.
		_inlandTablesStale = true;
		// The waterfall pass reads the same copy for its soft-particle fade; its view follows a resize.
		_waterfallPass?.WriteDepthSrv(_depthCopy, FrameDepthSrvFormat);
		VlWriteDepth(_depthCopy);
	}

	private ID3D12Resource CreateDepthBuffer(int width, int height)
	{
		// The resource is typeless so one allocation carries both views: the DSV (depth test, and the
		// stencil plane the water writes and the decal tests) and the SRV the water pass reads to blend
		// shallow/deep colour by how much water lies above the seabed. The family is the engine's
		// (FrameDepthResourceFormat); a plain D32_Float resource can carry neither an SRV nor a stencil.
		ResourceDescription description = ResourceDescription.Texture2D(
			FrameDepthResourceFormat, (uint)width, (uint)height, 1, 1, (uint)Math.Max(1, _msaaSamples), 0,
			ResourceFlags.AllowDepthStencil);
		return _device.CreateCommittedResource(
			new HeapProperties(HeapType.Default),
			HeapFlags.None,
			description,
			ResourceStates.DepthWrite,
			new ClearValue(FrameDepthFormat, 1f, 0));
	}

	// ---- Batched start-up uploads -------------------------------------------------------------
	// During Initialize every SubmitCopy records into one direct-queue "load" list instead of
	// submitting and waiting on its own; LoadFlush executes the list once per init step (InitStage)
	// and frees the upload buffers. A direct list keeps every explicit barrier exactly as before, so
	// no resource-state rule changes. Nothing reads these textures on the GPU before the frame loop,
	// which starts after the final flush. The batch is also flushed when its upload buffers reach a
	// quarter of the adapter's non-local (system) memory budget, a viewer rule from
	// QueryVideoMemoryInfo(NonLocal); without that budget every copy flushes on its own, as before.
	private ID3D12CommandAllocator? _loadAllocator;
	private ID3D12GraphicsCommandList? _loadList;
	private bool _batchLoads;
	private bool _loadRecording;
	private readonly List<ID3D12Resource> _transferBuffers = new();
	private ulong _transferBytes;
	private ulong _transferBudgetBytes;
	private int _loadCopies;
	private int _loadFlushes;

	/// <summary>
	/// An upload buffer owned by the copy submission that uses it: it is freed after that copy has
	/// executed (immediately in <see cref="SubmitCopy"/>, or at the next <see cref="LoadFlush"/>).
	/// Callers must not dispose it.
	/// </summary>
	private ID3D12Resource CreateTransferBuffer(ulong bytes)
	{
		ID3D12Resource upload = CreateUploadBuffer(bytes);
		_transferBuffers.Add(upload);
		_transferBytes += bytes;
		return upload;
	}

	private void BeginLoadBatch(ulong nonLocalBudgetBytes)
	{
		_loadAllocator = _device.CreateCommandAllocator(CommandListType.Direct);
		_loadList = _device.CreateCommandList<ID3D12GraphicsCommandList>(0, CommandListType.Direct, _loadAllocator, null);
		_loadList.Close();
		// DXGI's non-local budget is 0 on this NVIDIA driver (measured 2026-11-07: "batch cap 0 MiB"),
		// which silently disabled the batch. The fallback is the physical memory .NET reports for the
		// process (GCMemoryInfo.TotalAvailableMemoryBytes) - a machine value, printed with its source.
		long physical = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
		_transferBudgetSource = nonLocalBudgetBytes > 0 ? "DXGI non-local budget" : "physical memory (DXGI non-local budget is 0)";
		_transferBudgetBytes = (nonLocalBudgetBytes > 0 ? nonLocalBudgetBytes : (ulong)Math.Max(0L, physical)) / 4;
		if (ViewerSwitches.UploadBatchMb is { } mb)
		{
			_transferBudgetBytes = mb * 1024 * 1024;
			_transferBudgetSource = $"ISLAND_UPLOAD_BATCH_MB={mb} x4 (diagnostic)";
		}
		_batchLoads = _transferBudgetBytes > 0;
		if (!_batchLoads)
		{
			Console.WriteLine("RenderOmission  start-up uploads: no memory budget is known (DXGI non-local and GC physical are both 0), so every copy waits on its own");
		}
	}

	private string _transferBudgetSource = "";

	private void EndLoadBatch()
	{
		LoadFlush();
		_batchLoads = false;
		Console.WriteLine($"timing   start-up uploads: {_loadCopies:N0} copy submission(s) in {_loadFlushes:N0} GPU wait(s) (batch cap {_transferBudgetBytes / (1024 * 1024):N0} MiB = 1/4 of the {_transferBudgetSource}; viewer rule)");
		_loadList?.Dispose();
		_loadAllocator?.Dispose();
		_loadList = null;
		_loadAllocator = null;
	}

	/// <summary>Executes the recorded load copies, waits once, and frees their upload buffers.</summary>
	private void LoadFlush()
	{
		if (_loadRecording && _loadList != null)
		{
			_loadList.Close();
			_queue.ExecuteCommandLists([_loadList]);
			DrainValidation();
			WaitForGpuIdle();
			_loadRecording = false;
			_loadFlushes++;
		}
		ReleaseTransferBuffers();
	}

	private void ReleaseTransferBuffers()
	{
		foreach (ID3D12Resource buffer in _transferBuffers)
		{
			buffer.Dispose();
		}
		_transferBuffers.Clear();
		_transferBytes = 0;
	}

	private void SubmitCopy(Action<ID3D12GraphicsCommandList> record)
	{
		_loadCopies++;
		if (_batchLoads && _loadList != null && _loadAllocator != null)
		{
			if (!_loadRecording)
			{
				_loadAllocator.Reset();
				_loadList.Reset(_loadAllocator, null);
				_loadRecording = true;
			}
			record(_loadList);
			if (_transferBytes >= _transferBudgetBytes)
			{
				LoadFlush();
			}
			return;
		}
		SubmitCopyNow(record);
		ReleaseTransferBuffers();
	}

	private void SubmitCopyNow(Action<ID3D12GraphicsCommandList> record)
	{
		ID3D12CommandAllocator allocator = _allocators[0];
		allocator.Reset();
		_commandList.Reset(allocator, _terrainPipeline);
		record(_commandList);
		_commandList.Close();
		_queue.ExecuteCommandLists([_commandList]);
		DrainValidation();
		_gpuFence.Wait(_gpuFence.Signal(_queue));
	}

	public void Dispose()
	{
		// Resolved-but-never-loaded files once the session ends (prop textures can stream in after the load end).
		IslandEditor.Core.Logging.LoadUse.Report("at exit");
		// Everything every placed object declares, judged by this run's trace (dependencies.tsv in the run folder).
		try
		{
			IEnumerable<string> roots = (_propScene?.Models.Select(model => model.DescriptorPath ?? model.DeclaredPath) ?? [])
				.Concat(_inspectWaterfalls?.Emitters.Select(emitter => emitter.ConfigPath) ?? []);
			LiveTrace.AuditScene(roots, _textureReader);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			IslandEditor.Core.Logging.Log.NotFound("NF-OBJECT-DEPENDENCY", "dependencies.write", $"object dependencies: dependencies.tsv was not written ({exception.Message})");
		}
		DisposeFrameCap();
		long shutdownStarted = Environment.TickCount64;
		long shutdownIdleMs = 0;
		bool gpuIdle = false;
		// The last interactive frame is still in flight when the loop exits, and nothing below may
		// be released while the GPU can reference it. The fence and queue are null when Initialize
		// threw before creating them. A lost device must not stop the releases below or replace the
		// exception that may be unwinding through this Dispose.
		if (_queue != null && _gpuFence != null)
		{
			long idleStarted = Environment.TickCount64;
			try
			{
				WaitForGpuIdleForShutdown();
				gpuIdle = true;
			}
			catch (SharpGen.Runtime.SharpGenException ex)
			{
				Log.Info("dx12.dispose.idleWait", $"shutdown: could not wait for the GPU before releasing resources: 0x{(uint)ex.HResult:X8} {ex.Message}");
			}
			catch (TimeoutException ex)
			{
				// Shutdown is the one place a stalled queue must not win: report it and keep going,
				// because the alternative is a window that is gone and a process that never exits.
				Log.Info("dx12.dispose.idleTimeout", $"shutdown: {ex.Message}; releasing the resources anyway and letting the driver reclaim the GPU work");
			}
			shutdownIdleMs = Environment.TickCount64 - idleStarted;
		}
		// The GPU is idle, so the last frames' timestamp slots are final: read them now. It is the same
		// one-slot-late Retire the frame loop does, done once more at shutdown so a run shorter than a
		// report window (a single --screenshot frame) still prints its GPU time and not a CPU-only line.
		// A lost queue (no idle) skips it: a map of a slot the GPU may still be writing is not a measurement.
		// An idle wait succeeds on a removed device (its fences complete), so idle is not health: read
		// the removed reason first and skip every map when the device is gone.
		if (gpuIdle && !CheckDeviceRemoved("shutdown"))
		{
			for (int slot = 0; slot < FrameCount; slot++)
			{
				_gpu.Retire(slot);
			}
		}
		_retiredChunks.ReleaseAll();
		DisposeShippedTerrainDraw();
		DisposeShippedInland();
		DisposeEngineOcean();
		DisposeShippedModelWater();
		DisposeShippedModelGlass();
		DisposeShippedModelPbr();
		DisposeShippedCloth();
		DisposeShippedDecals();
		DisposeCutoutVolumes();
		DisposeShippedTerrainBake();
		_staticUploads?.Dispose();
		// Only non-empty when Initialize threw mid-step; the GPU never ran those copies.
		ReleaseTransferBuffers();
		_loadList?.Dispose();
		_loadAllocator?.Dispose();
		_readback?.Dispose();
		_eye.ExposureBuffer?.Dispose();
		_tintTexture?.Dispose();
		_commandList?.Dispose();
		foreach (ID3D12CommandAllocator allocator in _allocators)
		{
			allocator?.Dispose();
		}
		_vertexBuffer?.Dispose();
		_indexBuffer?.Dispose();
		foreach (ResidentChunk chunk in _resident.Values)
		{
			chunk.VertexBuffer.Dispose();
			chunk.IndexBuffer.Dispose();
		}
		_resident.Clear();
		_props.Dispose();
		_bakeTargets?.Dispose();
		_colorGradingLut?.Dispose();
		_blueNoise?.Dispose();
		_irradiance0?.Dispose();
		_irradiance1?.Dispose();
		_spec0?.Dispose();
		_spec1?.Dispose();
		_brdf?.Dispose();
		_propHeightTexture?.Dispose();
		foreach (ID3D12Resource texture in _materialMapTextures)
		{
			texture.Dispose();
		}
		_materialMapTextures.Clear();
		_sceneColor?.Dispose();
		_sceneColorCopy?.Dispose();
		_post.Dispose();
		_eye.Dispose();
		_terrainPipeline?.Dispose();
		_skyPass?.Dispose();
		_aerialPerspectivePass?.Dispose();
		_physicalSkyPass?.Dispose();
		_water?.Dispose();
		_reflection?.Dispose();
		_reflectionColorFallback?.Dispose();
		_reflectionDepthFallback?.Dispose();
		_reflectionTerrainPipeline?.Dispose();
		_waterInfoTexture?.Dispose();
		_waveVolumeXZ?.Dispose();
		_waveVolumeY?.Dispose();
		_waveFallback?.Dispose();
		Placeholders.ReportTotals();
		_sceneColourFallback?.Dispose();
		_riverFlowTexture?.Dispose();
		_waterFoamTexture?.Dispose();
		_waterFlowTexture?.Dispose();
		_propVisibilityTexture?.Dispose();
		_noiseVolume?.Dispose();
		_rippleVolume?.Dispose();
		_shadowFallback?.Dispose();
		_scatteringBuffer?.Dispose();
		_rootSignature?.Dispose();
		_depth?.Dispose();
		_depthSampleZero?.Dispose();
		_depthCopy?.Dispose();
		foreach (ID3D12Resource target in _renderTargets)
		{
			target?.Dispose();
		}
		_srvHeap?.Dispose();
		_dsvHeap?.Dispose();
		_rtvHeap?.Dispose();
		_swapChain?.Dispose();
		_presenter?.Dispose();
		_gpu.Dispose();
		_gpuFence?.Dispose();
		_deviceContext.Dispose();
		_agility?.Dispose();
		_factory?.Dispose();
		Log.Info("dx12.dispose.done", $"shutdown: renderer disposed after {Environment.TickCount64 - shutdownStarted} ms (fence wait {shutdownIdleMs} ms)");
		// The last frame-timing line: a run shorter than one report window would otherwise never print
		// the frame rate it ran at (Rendering/FrameStats.cs).
		FrameStats.Report("exit");
	}
}



