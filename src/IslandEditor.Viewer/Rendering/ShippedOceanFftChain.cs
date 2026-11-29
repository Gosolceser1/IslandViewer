using IslandEditor.Core.Games;
using IslandEditor.Formats.Effects;
using System.Buffers.Binary;
using Vortice.Direct3D12;
using Vortice.DXGI;

using IslandEditor.Core.Logging;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>
/// The shipped ocean simulation: the seven compute techniques of <c>data/shaders/fx/water_ocean.fx</c>
/// plus the engine's own mip generator (<c>generate_mips.fx</c>), dispatched from their shipped DXBC.
///
/// <para>
/// The chain is <c>InitWaveHeightMap</c> -> <c>UpdateWaveSpectrumCS</c> -> the six radix-8 stages ->
/// <c>OceanFFTWrapUp</c> -> <c>OceanGradients2</c> (large-wave gradient) and <c>OceanGradients</c>
/// (small-wave gradient) -> mip generation. Order, target sizes, formats, strides, thread counts and
/// barriers are the ones in <c>docs/anno1800/water/ANNO1800-WATER.md</c> §3-§4; every constant
/// the passes read comes from <see cref="OceanFftConstants"/>, whose sources are the shipped
/// <c>&lt;Water&gt;</c> block and the exe's stores at <c>0x141daaf70</c>.
/// </para>
///
/// <para>
/// Products: <c>cLargeWaveDisplacementMap</c> (the wrap-up output, xyz displacement) and the two
/// gradient maps <c>psWaterFFT</c> samples with auto-mip (<c>water_ocean.fx:248-249</c>) with a full
/// mip chain — which is what filters the wave normal to the pixel footprint instead of aliasing it.
/// </para>
/// </summary>
internal sealed class ShippedOceanFftChain : IDisposable
{
	/// <summary><c>FFT_MAP_SIZE</c>: the shipped compile define (512.000000).</summary>
	public const int FftMapSize = 512;

	/// <summary><c>IN_WIDTH</c> = <c>ACTUAL_DIM + 4</c> (compile define, 516); the H(0) row pitch.</summary>
	private const int InWidth = 516;

	/// <summary><c>ADDRESS_OFFSET_DX</c> (compile define, 262144): the Dx block of the FFT scratch.</summary>
	private const int AddressOffsetDx = 262144;

	/// <summary><c>ADDRESS_OFFSET_DY</c> (compile define, 524288): the Dy block.</summary>
	private const int AddressOffsetDy = 524288;

	/// <summary>
	/// H(0) elements: <c>water_ocean.fx:1087</c> reads <c>(512-y)*516 + (512-x)</c>, max 264,704 at (0,0),
	/// so the buffer holds 264,705 elements (WATER-FFT-RESOURCES §3.1).
	/// </summary>
	private const int HeightFieldElements = 264_705;

	/// <summary>Omega elements: <c>water_ocean.fx:1086</c> addresses 0..264,187 (§3.1).</summary>
	private const int OmegaElements = 264_188;

	/// <summary>The FFT scratch: three 512^2 blocks (H(t) at 0, Dx at +262144, Dy at +524288).</summary>
	private const int ScratchElements = 3 * FftMapSize * FftMapSize;

	/// <summary>
	/// Mip levels of the two gradient maps: 512 -> 1. The consumers sample them with auto-mip
	/// (<c>water_ocean.fx:248-249</c>, <c>SAMPLETEXTURE2D_UPSCALED</c>; <c>functions_water.fxh:145</c>
	/// asks for explicit LOD 1), so levels beyond 0 must exist; their count is not recorded, and a full
	/// chain is the only choice that makes the sampler's LOD selection exact at every distance.
	/// </summary>
	public const int GradientMipLevels = 10;

	/// <summary><c>CS_BLOCK_SIZE_X/Y</c> and <c>FFT_GRADIENTS_THREAD_GROUPS</c> (compile defines, 16).</summary>
	private const int GroupEdge = 16;

	/// <summary>
	/// <c>cThreadCount</c>: one thread per eight elements of the whole three-block scratch
	/// (786,432 / 8 = 98,304). That is what the exe stores, in every stage record it fills:
	/// <c>FUN_141d14ae0</c> computes it at <c>0x141d14c1a</c>
	/// (<c>MOV EAX,[RBX]; SHL EAX,0x12; SHR EAX,0x3</c> = <c>size &lt;&lt; 18 &gt;&gt; 3</c>) with
	/// <c>size = 3</c> written by the caller at <c>0x141d158e7</c> (<c>MOV dword ptr [RCX],0x3</c>:
	/// the three planes of the <c>OceanSim_Ht(SB)</c> buffer, 0x300000 B at <c>0x141d15d..</c>), and
	/// stores it at <c>0x141d14c22</c> (<c>[RBX+0x4]</c>) plus once per record at <c>0x141d14c41</c>,
	/// <c>0x141d14c60</c>, <c>0x141d14c7f</c>, <c>0x141d14c9e</c> and <c>0x141d14cbd</c> (the sixth
	/// record's fifth slot at <c>+0x7c</c> is the one the constructor leaves unwritten; the value is
	/// the same 98,304). The shader's guard <c>thread_id.x &gt;= cThreadCount</c>
	/// (<c>water_ocean.fx:1132</c>) is therefore tight at exactly 98,304 threads = 768 groups of
	/// <see cref="RadixGroupSize"/>.
	///
	/// <para>
	/// The consequence is the one that matters here: a radix stage transforms <b>three</b> planes —
	/// H(t) at 0, Dx at +262,144 and Dy at +524,288 — because the address arithmetic repeats per
	/// plane (stage 1: <c>iaddr</c> spans 0…262,143 for threads 0…32,767 and 262,144…524,287 for
	/// 32,768…65,535). So the wrap-up reads the transformed choppy spectra, not raw ones. With
	/// 32,768 threads only H(t) would be transformed.
	/// </para>
	/// </summary>
	private const int RadixThreads = ScratchElements / 8;

	/// <summary><c>COHERENCY_GRANULARITY</c> = 128 threads per radix group (compile define).</summary>
	private const int RadixGroupSize = 128;

	/// <summary><c>FFT_MAP_SIZE / CS_BLOCK_SIZE</c> = 32 groups (WATER-FFT-RESOURCES §4.1).</summary>
	private const int MapGroups = FftMapSize / GroupEdge;

	/// <summary><c>FFT_WRAPUP_THREAD_GROUPS</c> = 32 threads per axis -> 16 groups.</summary>
	private const int WrapUpGroups = FftMapSize / 32;

	/// <summary><c>numthreads(8, 8, 1)</c> of <c>csGenerateMipsTex2D</c> (<c>generate_mips.fx:30</c>).</summary>
	private const int MipGroupEdge = 8;

	/// <summary>Byte offsets of the constant blocks inside the 8 KiB block (a CBV location must be 256-aligned).</summary>
	private const int CbPerFrame = 0;
	private const int CbHeightMapInit = 1024;
	private const int CbOceanFft = 1280;
	private const int CbFftPerCall = 1536;
	private const int CbMipGen = 3072;
	private const int ConstantBytes = 8192;

	/// <summary>
	/// A D3D12_CONSTANT_BUFFER_VIEW_DESC's SizeInBytes must be a multiple of 256 (the API's alignment
	/// rule, D3D12_CONSTANT_BUFFER_VIEW_DESC::SizeInBytes), so the block's authored register count is
	/// rounded up to the API granularity. The rounded range never crosses the next block: 752 -> 1024
	/// is exactly [cPerFrame] and 32/80 -> 256 is exactly one [cHeightMapInit]/[cOceanFft] block.
	/// Passing the raw 752/32/80 to CreateConstantBufferView is what returned E_INVALIDARG and made
	/// DX12 unavailable before this was fixed.
	/// </summary>
	private static uint CbvSize(uint bytes) => (bytes + 255u) & ~255u;

	/// <summary>
	/// The six radix stages exactly as the exe's table stores them:
	/// <c>(technique, cOStride, cIStride, cPStride, cPhaseBase)</c>.
	///
	/// <para>
	/// <b>Record layout (verified).</b> <c>FUN_141d14ae0</c> writes one <b>0x14</b>-byte record per
	/// stage at <c>0x141d14c25..0x141d14cd5</c>; the stride is proven by the five phase stores
	/// <c>+0x14, +0x28, +0x3c, +0x50, +0x64, +0x78</c>. Each record is
	/// <c>{ uint A, uint B, uint C, float phase, uint threadCount }</c>. Every immediate:
	/// <code>
	/// 0x141d14c25 [RBX+0x08]=0x8000  0x141d14c2c [RBX+0x0c]=0x8000  0x141d14c33 [RBX+0x10]=0x200
	/// 0x141d14c3a [RBX+0x14]=0xb7c90fdb   (record 1, then +0x14 per record)
	/// 0x141d14c44 0x8000  0x141d14c4b 0x1000  0x141d14c52 0x200  0x141d14c59 0xb9490fdb   (2)
	/// 0x141d14c63 0x8000  0x141d14c6a 0x0200  0x141d14c71 0x200  0x141d14c78 0xbac90fdb   (3)
	/// 0x141d14c82 0x0040  0x141d14c89 0x0040  0x141d14c90 0x001  0x141d14c97 0xbc490fdb   (4)
	/// 0x141d14ca1 0x0040  0x141d14ca8 0x0008  0x141d14caf 0x001  0x141d14cb6 0xbdc90fdb   (5)
	/// 0x141d14cc0 0x0040  0x141d14cc7 0x0001  0x141d14cce 0x001  0x141d14cd5 0xbf490fdb   (6)
	/// </code>
	/// The phase bit patterns are <c>-pi/4 / B</c> exactly (<c>b7c90fdb</c> = -pi/4/32768,
	/// <c>b9490fdb</c> = -pi/4/4096, <c>bac90fdb</c> = -pi/4/512, <c>bc490fdb</c> = -pi/4/64,
	/// <c>bdc90fdb</c> = -pi/4/8, <c>bf490fdb</c> = -pi/4/1), and every power of two in the divisor is
	/// an exact float scale, so <c>-MathF.PI / 4f / IStride</c> reproduces those bits.
	/// </para>
	///
	/// <para>
	/// <b>Which field is which (verified two ways).</b> The shader fixes the roles:
	/// <c>imod = tid &amp; (cIStride-1)</c>, so <c>cIStride</c> is the <b>read</b> stride;
	/// <c>omod = tid &amp; (cOStride-1)</c>, so <c>cOStride</c> is the <b>write</b> stride;
	/// <c>p = tid &amp; (cIStride - cPStride)</c>, so <c>cPStride</c> is the twiddle-index guard.
	/// For stage 1 the twiddle must be <c>exp(-2*pi*i*r*k/512)</c> with <c>r = tid &gt;&gt; 9</c> (the
	/// butterfly spans 64 rows of a 512x512 plane) and <c>cPhaseBase*p</c> reaches that only when
	/// <c>cIStride = B = 0x8000</c> and <c>cPStride = C = 0x200</c>: <c>p = tid &amp; 0x7e00 = 512r</c>,
	/// <c>-pi/4/32768 * 512r = -pi/4 * r/64</c>. The same identity holds for stage 4
	/// (<c>p = tid &amp; 0x3f</c>, <c>-pi/4/64 * p</c> = <c>-pi/4 * (col mod 64)/64</c>).
	/// Independently, a CPU reproduction of the two shaders' arithmetic with
	/// <c>(cOStride, cIStride, cPStride) = (A, B, C)</c> maps a single input plane wave of the
	/// 512x512 spectrum to a <b>single</b> output bin of height 262,144 = N with no other bin above
	/// 5%, i.e. an exact DFT; every other assignment of A/B/C leaves 34…20,479 bins (the reproduction
	/// is <c>tests/IslandEditor.Tests/WaterFftRadixTests.TheSixStagesComposedAreADFT</c>). <c>A</c> is
	/// the only field left, and as <c>cOStride</c> it is also the only value that makes the store
	/// cover each of the 786,432 scratch elements exactly once.
	/// </para>
	///
	/// <para>
	/// <b>All six stages use the twiddling shader.</b> <c>csRadix008A_2</c> applies no
	/// <c>TWIDDLE_8</c> (<c>water_ocean.fx:1165-1192</c>) and only equals <c>_1</c> where
	/// <c>cIStride - cPStride == 0</c>, which is stage 6 alone (1 - 1). Stages 4 and 5 carry real
	/// phases (<c>-pi/4/64</c>, <c>-pi/4/8</c>) and are only a transform with the twiddle, so they
	/// are <c>csRadix008A_1</c>; stage 6 is numerically identical in both, and the viewer uses
	/// <c>_1</c> for the whole chain so the schedule is one shader. The reproduction confirms it:
	/// <c>_2</c> for stages 4-6 leaves 10 bins at 5% instead of 0.
	/// </para>
	/// </summary>
	private static readonly (string Technique, uint OStride, uint IStride, uint PStride, float PhaseBase)[] RadixStages =
	[
		// The divisor is the record's own cIStride; it is written as an int so no hex literal can end in
		// 'f' (0x8000f is 524303, not 32768f), and every divisor is a power of two, so the quotient is
		// exactly the stored bit pattern.
		("FftCS1", 0x8000, 0x8000, 0x200, -MathF.PI / 4f / 0x8000),
		("FftCS1", 0x8000, 0x1000, 0x200, -MathF.PI / 4f / 0x1000),
		("FftCS1", 0x8000, 0x0200, 0x200, -MathF.PI / 4f / 0x0200),
		("FftCS1", 0x0040, 0x0040, 0x001, -MathF.PI / 4f / 0x0040),
		("FftCS1", 0x0040, 0x0008, 0x001, -MathF.PI / 4f / 0x0008),
		("FftCS1", 0x0040, 0x0001, 0x001, -MathF.PI / 4f),
	];

	/// <summary>What a root descriptor points at.</summary>
	private enum RootKind
	{
		ConstantBuffer,
		ShaderResource,
		UnorderedAccess,
	}

	/// <summary>
	/// One root descriptor of a pass: the parameter, the kind of view, the resource and the byte offset
	/// (a constant buffer view only). Resolved when the pass is built, not when it is bound: the
	/// spectrum pass's destination, the radix ping-pong parity and the wrap-up's source are fixed by
	/// the chain's shape, and inferring them from a stage index at bind time is what bound the
	/// spectrum pass's UAV to <c>scratchB</c> while <c>scratchA</c> was the buffer it transitioned and
	/// radix stage 1 read.
	/// </summary>
	private readonly record struct RootBinding(uint Parameter, RootKind Kind, ID3D12Resource? Resource, ulong Offset);

	private sealed class ComputePass
	{
		public required ID3D12RootSignature Root { get; init; }
		public required ID3D12PipelineState Pipeline { get; init; }

		/// <summary>(root parameter, first descriptor of its table).</summary>
		public required (uint Parameter, int First)[] Tables { get; init; }

		/// <summary>(root parameter, kind, resource, byte offset) for a root CBV/SRV/UAV, in parameter order.</summary>
		public required RootBinding[] Roots { get; init; }

		/// <summary>
		/// The resource this pass writes through its root UAV, or null when it has none. <see cref="Record"/>
		/// transitions exactly this resource, so the barrier can never name a different buffer than the
		/// binding.
		/// </summary>
		public ID3D12Resource? UnorderedAccessTarget =>
			Roots.FirstOrDefault(root => root.Kind == RootKind.UnorderedAccess).Resource;
	}

	private readonly ID3D12Resource _heightField;
	private readonly ID3D12Resource _omega;
	private readonly ID3D12Resource _scratchA;
	private readonly ID3D12Resource _scratchB;
	private readonly ID3D12Resource _constantBuffer;
	private readonly ID3D12Resource _zeroFill;

	/// <summary>
	/// Anno 117's H(0)/Omega, uploaded once in place of the shipped Phillips initialiser: H(0) at 0 and
	/// Omega at the next 4 KiB boundary. Null on an 1800 document, where <c>InitWaveHeightMap</c> runs.
	/// </summary>
	private readonly ID3D12Resource? _spectrum117;	private readonly ID3D12DescriptorHeap _heap;
	private readonly uint _increment;
	private readonly GpuDescriptorHandle _gpuStart;
	private readonly ComputePass _init;
	private readonly ComputePass _spectrum;
	private readonly ComputePass?[] _radix;
	private readonly ComputePass _wrapUp;
	private readonly ComputePass _gradientsSmall;
	private readonly ComputePass _gradientsLarge;
	private readonly ComputePass? _mips;
	private readonly uint _mipTableParameter;
	private readonly uint _mipConstantParameter;
	private readonly int[] _largeLevels;
	private readonly int[] _smallLevels;

	/// <summary>Every tracked resource's current state, so a transition is always from the state it is really in.</summary>
	private readonly List<(ID3D12Resource Resource, ResourceStates State)> _states = [];

	private bool _initialised;
	private float _lastWaveTime = float.NaN;

	/// <summary>The wrap-up output: <c>cLargeWaveDisplacementMap</c>, R16G16B16A16_FLOAT 512^2, 1 mip.</summary>
	public ID3D12Resource LargeWaveDisplacement { get; }

	/// <summary><c>cLargeWaveGradientMap</c>: xy = gradient, a = Jacobian fold squared.</summary>
	public ID3D12Resource LargeWaveGradient { get; }

	/// <summary><c>cSmallWaveGradientMap</c>: the shipped small-wave volumes folded by <c>csOceanGradients</c>.</summary>
	public ID3D12Resource SmallWaveGradient { get; }

	/// <summary>True when the gradient maps really carry the mip chain (without it the normal shimmers).</summary>
	public bool HasMipChain => _mips != null;

	/// <summary>Dispatches recorded by the last <see cref="Record"/> that ran.</summary>
	public int Dispatches { get; private set; }

	/// <summary>
	/// Diagnostic capture (<c>ISLAND_WATER_FFT_READBACK=1</c>): every intermediate of the chain is
	/// copied into one READBACK buffer inside <see cref="Record"/> and printed by
	/// <see cref="DumpReadback"/> once the frame's fence has completed. It is a diagnostic, not a
	/// rendering option: it changes no dispatch, constant or binding, and costs one 16 MiB buffer.
	/// </summary>
	private static readonly bool CaptureEnabled = ViewerSwitches.WaterFftReadback;

	/// <summary>Capture slots: H(t) after the spectrum pass, then after each of the six radix stages.</summary>
	private static readonly int CaptureStageSlots = RadixStages.Length + 1;

	private const int CaptureBlockBytes = FftMapSize * FftMapSize * 4;      // one 512^2 u32 plane
	private const int CaptureTextureBytes = FftMapSize * FftMapSize * 8;    // one 512^2 R16G16B16A16 level

	/// <summary>Rounds a copy offset up to the 4 KiB ALIGNMENT that a buffer copy offset needs.</summary>
	private static int AlignBlock(int bytes) => (bytes + 4095) & ~4095;

	/// <summary>H(0)/Omega are captured too: the chain is zero before the radix stages if the init pass fails.</summary>
	private static readonly int CaptureHeightOffset = 0;
	private static readonly int CaptureOmegaOffset = AlignBlock(CaptureHeightOffset + (HeightFieldElements * 4));
	private static readonly int CaptureStageBase = AlignBlock(CaptureOmegaOffset + (OmegaElements * 4));
	private static readonly int CaptureFinalOffset = CaptureStageBase + (CaptureStageSlots * CaptureBlockBytes);
	private static readonly int CaptureDisplacementOffset = CaptureFinalOffset + AlignBlock(ScratchElements * 4);
	private static readonly int CaptureLargeGradientOffset = CaptureDisplacementOffset + CaptureTextureBytes;
	private static readonly int CaptureSmallGradientOffset = CaptureLargeGradientOffset + CaptureTextureBytes;
	private static readonly int CaptureBytes = CaptureSmallGradientOffset + CaptureTextureBytes;

	/// <summary>The one readback allocation, or null when the diagnostic is off.</summary>
	private ID3D12Resource? _capture;

	/// <summary>True while the buffer holds a frame the caller has not printed yet.</summary>
	private bool _capturePending;

	private ShippedOceanFftChain(
		ID3D12Resource heightField,
		ID3D12Resource omega,
		ID3D12Resource scratchA,
		ID3D12Resource scratchB,
		ID3D12Resource constantBuffer,
		ID3D12Resource zeroFill,
		ID3D12Resource? spectrum117,
		ID3D12Resource largeWave,
		ID3D12Resource largeGradient,
		ID3D12Resource smallGradient,
		ID3D12DescriptorHeap heap,
		uint increment,
		ComputePass init,
		ComputePass spectrum,
		ComputePass?[] radix,
		ComputePass wrapUp,
		ComputePass gradientsSmall,
		ComputePass gradientsLarge,
		ComputePass? mips,
		uint mipTableParameter,
		uint mipConstantParameter,
		int[] largeLevels,
		int[] smallLevels)
	{
		_heightField = heightField;
		_omega = omega;
		_scratchA = scratchA;
		_scratchB = scratchB;
		_constantBuffer = constantBuffer;
		_zeroFill = zeroFill;
		_spectrum117 = spectrum117;
		LargeWaveDisplacement = largeWave;
		LargeWaveGradient = largeGradient;
		SmallWaveGradient = smallGradient;
		_heap = heap;
		_increment = increment;
		_gpuStart = heap.GetGPUDescriptorHandleForHeapStart();
		_init = init;
		_spectrum = spectrum;
		_radix = radix;
		_wrapUp = wrapUp;
		_gradientsSmall = gradientsSmall;
		_gradientsLarge = gradientsLarge;
		_mips = mips;
		_mipTableParameter = mipTableParameter;
		_mipConstantParameter = mipConstantParameter;
		_largeLevels = largeLevels;
		_smallLevels = smallLevels;
		foreach ((ID3D12Resource resource, ResourceStates state) in new[]
		{
			(heightField, ResourceStates.Common), (omega, ResourceStates.Common),
			(scratchA, ResourceStates.Common), (scratchB, ResourceStates.Common),
			(largeWave, ResourceStates.NonPixelShaderResource),
			(largeGradient, ResourceStates.NonPixelShaderResource),
			(smallGradient, ResourceStates.NonPixelShaderResource),
		})
		{
			_states.Add((resource, state));
		}
	}

	/// <summary>
	/// Diagnostic <c>ISLAND_WATER_SHADER_PROBE=1</c>: the effect's techniques and the surface passes'
	/// stage names / root ranges, so the shipped <c>vsWaterFFT</c>/<c>psWaterFFT</c> surface switch can
	/// be checked against the viewer's port without a Ghidra/DXBC session.
	/// </summary>
	private static void DumpWaterTechniques(FxoDocument document, string effectName)
	{
		Console.WriteLine($"water shader probe: {effectName} has {document.Techniques.Count} technique(s): {string.Join(", ", document.Techniques.Select(t => t.Name))}");
		foreach (FxoTechnique technique in document.Techniques.Where(t =>
			t.Name.Contains("Water", StringComparison.OrdinalIgnoreCase) || t.Name.Contains("Ocean", StringComparison.OrdinalIgnoreCase)))
		{
			Console.WriteLine($"water shader probe: technique {technique.Name} topology {technique.Topology} root '{technique.RootSignatureName}' passes {technique.Passes.Count}");
			if (technique.RootSignature != null)
			{
				Console.WriteLine($"water shader probe:   root attributes [{string.Join(", ", technique.RootSignature.Select(pair => $"{pair.Key}={pair.Value.Length}B"))}]");
			}
			foreach (FxoPass pass in technique.Passes)
			{
				Console.WriteLine($"water shader probe:   pass {pass.Name}: vs '{pass.VertexShader}' ps '{pass.PixelShader}' gs '{pass.GeometryShader}' cs '{pass.ComputeShader}' bindings [{string.Join(", ", pass.Bindings.Select(b => $"{b.Group}:{b.Name}"))}]");
			}
			foreach (FxoRootParameter parameter in technique.Parameters)
			{
				Console.WriteLine($"water shader probe:   root type {parameter.Type} visibility {parameter.Visibility} ranges {parameter.RangeCount}: {string.Join(", ", parameter.Ranges.Select(r => $"type {r.Type} base {r.BaseRegister} space {r.Space} count {r.Count}"))}");
			}
		}
	}

	/// <summary>
	/// Builds the chain from the shipped effect variant. <paramref name="waveXZ"/> / <paramref name="waveY"/>
	/// are the shipped <c>waves_small_*.dds</c> volumes <c>csOceanGradients</c> reads at t0/t1.
	/// Returns null after printing which technique, register layout or resource is missing.
	/// </summary>
	public static ShippedOceanFftChain? Create(
		ID3D12Device device,
		byte[] effectBytes,
		string effectPath,
		OceanFftConstants constants,
		ID3D12Resource waveXZ,
		ID3D12Resource waveY,
		(byte[] Bytes, string Path)? mipEffect = null)
	{
		FxoDocument document = FxoDocument.Read(effectBytes, GameProfiles.Anno1800.FileDb, effectPath);
		string effectName = Path.GetFileName(effectPath);
		if (ViewerSwitches.WaterShaderProbe)
		{
			DumpWaterTechniques(document, effectName);
		}
		string[] computeTechniques =
		[
			"InitWaveHeightMap", "UpdateWaveSpectrumCS", "FftCS1", "FftCS2", "OceanFFTWrapUp",
			"OceanGradients", "OceanGradients2",
		];
		Dictionary<string, FxoTechnique> techniques = new(StringComparer.Ordinal);
		foreach (string techniqueName in computeTechniques)
		{
			FxoTechnique? technique = document.Techniques.FirstOrDefault(item => item.Name == techniqueName);
			if (technique is not { Passes.Count: > 0 })
			{
				// An Anno 117 effect has no InitWaveHeightMap: 117's initialiser is csInitWaveSpectrum
				// (ocean_simulation.fx:169) against a different resource set, and the 117 spectrum is
				// uploaded instead (OceanSpectrum117). Every other technique below is still required.
				if (techniqueName == "InitWaveHeightMap" && constants.Spectrum117 != null)
				{
					continue;
				}
				Console.WriteLine($"NOT FOUND  water fft: {effectName} has no technique '{techniqueName}'; the ocean simulation cannot run and the sea keeps the shipped small-wave volumes only");
				return null;
			}
			techniques[techniqueName] = technique;
		}
		// The mip generator is its own shipped effect (generate_mips.fx), resolved by the caller.

		// --- targets (WATER-FFT-RESOURCES §3) ----------------------------------------------------
		ID3D12Resource heightField = CreateFftBuffer(device, HeightFieldElements);
		ID3D12Resource omega = CreateFftBuffer(device, OmegaElements);
		ID3D12Resource scratchA = CreateFftBuffer(device, ScratchElements);
		ID3D12Resource scratchB = CreateFftBuffer(device, ScratchElements);
		ID3D12Resource zeroFill = device.CreateCommittedResource(new HeapProperties(HeapType.Upload), HeapFlags.None,
			ResourceDescription.Buffer((ulong)HeightFieldElements * 4), ResourceStates.GenericRead, null);
		zeroFill.Map<byte>(0, HeightFieldElements * 4).Clear();
		zeroFill.Unmap(0, null);
		ID3D12Resource constantBuffer = device.CreateCommittedResource(new HeapProperties(HeapType.Upload), HeapFlags.None,
			ResourceDescription.Buffer(ConstantBytes), ResourceStates.GenericRead, null);
		ID3D12Resource largeWave = CreateGradientMap(device, 1);
		ID3D12Resource largeGradient = CreateGradientMap(device, GradientMipLevels);
		ID3D12Resource smallGradient = CreateGradientMap(device, GradientMipLevels);
		// Names, not decoration: the D3D12 validation layer prints the resource name in every message,
		// so a state or descriptor error names the chain's own target instead of an anonymous pointer.
		heightField.Name = "water.fft H(0)/H(t) height field";
		omega.Name = "water.fft Omega";
		scratchA.Name = "water.fft scratch A";
		scratchB.Name = "water.fft scratch B";
		largeWave.Name = "water.fft cLargeWaveDisplacementMap";
		largeGradient.Name = "water.fft cLargeWaveGradientMap";
		smallGradient.Name = "water.fft cSmallWaveGradientMap";

		// Anno 117's H(0)/Omega, in the layout the shipped initialiser writes (index x * (dim + 4) + y,
		// real part in the high half). One upload heap: H(0) at 0, Omega at the next 4 KiB boundary.
		ID3D12Resource? spectrum117 = null;
		if (constants.Spectrum117 is { } spectrum117Source)
		{
			int heightBytes = HeightFieldElements * 4;
			int omegaOffset = AlignBlock(heightBytes);
			uint[] field = spectrum117Source.HeightField(constants);
			float[] frequencies = spectrum117Source.Omega(constants);
			spectrum117 = device.CreateCommittedResource(new HeapProperties(HeapType.Upload), HeapFlags.None,
				ResourceDescription.Buffer((ulong)(omegaOffset + (OmegaElements * 4))), ResourceStates.GenericRead, null);
			Span<uint> heights = spectrum117.Map<uint>(0u, heightBytes / 4);
			field.AsSpan(0, Math.Min(field.Length, heights.Length)).CopyTo(heights);
			Span<float> omegas = spectrum117.Map<float>((uint)omegaOffset, OmegaElements);
			frequencies.AsSpan(0, Math.Min(frequencies.Length, omegas.Length)).CopyTo(omegas);
			spectrum117.Unmap(0);
		}

		// --- descriptors -------------------------------------------------------------------------
		uint increment = device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		const int InitGlobalSlots = 8 + 28 + 1; // CBV b0 x8, SRV t0 x28, UAV u0 x1 in space 1 (§2.1)
		int capacity = InitGlobalSlots + 16 + (2 * GradientMipLevels);
		ID3D12DescriptorHeap heap = DescriptorHeapFactory.Create(device, DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, (uint)capacity, DescriptorHeapFlags.ShaderVisible);
		CpuDescriptorHandle cpu = heap.GetCPUDescriptorHandleForHeapStart();
		int next = 0;
		CpuDescriptorHandle Slot() => Handle(cpu, increment, next++);

		// p0 of InitWaveHeightMap is the engine's global table; only cbPerFrame b0 space1 is read
		// (cWindDirection at +248, RDEF). Every other entry is addressable and unread (§6.9).
		int initGlobal = next;
		for (int i = 0; i < InitGlobalSlots; i++)
		{
			CpuDescriptorHandle handle = Handle(cpu, increment, next++);
			if (i == 0)
			{
				device.CreateConstantBufferView(new ConstantBufferViewDescription(constantBuffer.GPUVirtualAddress + CbPerFrame, CbvSize(752)), handle);
			}
			else if (i < 8)
			{
				device.CreateConstantBufferView(null, handle);
			}
			else if (i < 8 + 28)
			{
				device.CreateSrvNoted(null, NullSrv(), handle);
			}
			else
			{
				device.CreateUnorderedAccessView(null, null, NullUav(), handle);
			}
		}

		int cbHeightMapInitSlot = next;
		device.CreateConstantBufferView(new ConstantBufferViewDescription(constantBuffer.GPUVirtualAddress + CbHeightMapInit, CbvSize(32)), Slot());
		int omegaUavSlot = next;
		device.CreateUnorderedAccessView(omega, null, StructuredUav(OmegaElements), Slot());
		int cbSpectrumSlot = next;
		device.CreateConstantBufferView(new ConstantBufferViewDescription(constantBuffer.GPUVirtualAddress + CbOceanFft, CbvSize(80)), Slot());
		int omegaSrvSlot = next;
		device.CreateSrvNoted(omega, StructuredSrv(OmegaElements), Slot());
		int cbWrapUpSlot = next;
		device.CreateConstantBufferView(new ConstantBufferViewDescription(constantBuffer.GPUVirtualAddress + CbOceanFft, CbvSize(80)), Slot());
		int largeWaveUavSlot = next;
		device.CreateUnorderedAccessView(largeWave, null, TextureUav(0), Slot());
		int cbSmallSlot = next;
		device.CreateConstantBufferView(new ConstantBufferViewDescription(constantBuffer.GPUVirtualAddress + CbOceanFft, CbvSize(80)), Slot());
		int waveZSlot = next;
		device.CreateSrvNoted(waveXZ, VolumeSrv(Format.BC6H_Sf16), Slot());
		int waveHeightSlot = next;
		device.CreateSrvNoted(waveY, VolumeSrv(Format.BC6H_Sf16), Slot());
		int cbLargeSlot = next;
		device.CreateConstantBufferView(new ConstantBufferViewDescription(constantBuffer.GPUVirtualAddress + CbOceanFft, CbvSize(80)), Slot());
		int largeSrvSlot = next;
		device.CreateSrvNoted(largeWave, Texture2DSrv(Format.R16G16B16A16_Float, 0, 1), Slot());

		// Per-level UAVs: the gradient passes write level 0, the mip generator reads level L and writes
		// level L+1, and a UAV of one level needs its own descriptor (a root UAV cannot name a subresource).
		int[] largeLevels = new int[GradientMipLevels];
		int[] smallLevels = new int[GradientMipLevels];
		foreach ((ID3D12Resource map, int[] levels) in new[] { (largeGradient, largeLevels), (smallGradient, smallLevels) })
		{
			// The descriptors are written from the last level down, so the table a mip step binds at
			// levels[L + 1] reads [L + 1, L]: generate_mips.fx's table is (u0 = destination, u1 = source).
			// Binding [L, L + 1] (the earlier order) made every frame's first step write a 256x256 block of
			// stale level-1 data into level 0 of both gradient maps - the flat squares on the open sea
			// (A/B 2026-11-24, moderate_s_05 --target 64,-1,-30 --distance 60: squares present / gone).
			for (int k = 0; k < GradientMipLevels; k++)
			{
				int level = GradientMipLevels - 1 - k;
				levels[level] = next;
				device.CreateUnorderedAccessView(map, null, new UnorderedAccessViewDescription
				{
					Format = Format.R16G16B16A16_Float,
					ViewDimension = UnorderedAccessViewDimension.Texture2D,
					Texture2D = new Texture2DUnorderedAccessView { MipSlice = (uint)level },
				}, Slot());
			}
		}

		// --- pipelines ---------------------------------------------------------------------------
		Dictionary<string, (ID3D12RootSignature Root, ID3D12PipelineState Pipeline)> pipelines = new(StringComparer.Ordinal);
		List<string> pipelineReport = [];
		foreach (string techniqueName in computeTechniques)
		{
			FxoTechnique technique = techniques[techniqueName];
			byte[]? code = document.ByteCode(technique.Passes[0], "ComputeShader");
			if (code == null)
			{
				Console.WriteLine($"NOT FOUND  water fft: {effectName} {techniqueName} has no ComputeShader bytecode");
				return null;
			}
			ID3D12RootSignature root = device.CreateRootSignature(ShippedPipelines.RootSignature(document, technique));
			pipelines[techniqueName] = (root, device.CreateComputePipelineState(new ComputePipelineStateDescription { RootSignature = root, ComputeShader = code }));
			pipelineReport.Add(techniqueName);
			Console.WriteLine($"water    fft {techniqueName,-20} {Layout(technique)}");
		}

		// The mip generator is its own shipped effect (generate_mips.fx, technique GenerateMipsTex2D):
		// it is what gives the two gradient maps the mip chain the surface samples (:248-249).
		FxoTechnique? mipTechnique = null;
		if (mipEffect is { } mip)
		{
			FxoDocument mipDocument = FxoDocument.Read(mip.Bytes, GameProfiles.Anno1800.FileDb, mip.Path);
			mipTechnique = mipDocument.Techniques.FirstOrDefault(item => item.Name == "GenerateMipsTex2D" && item.Passes.Count > 0);
			byte[]? mipCode = mipTechnique == null ? null : mipDocument.ByteCode(mipTechnique.Passes[0], "ComputeShader");
			if (mipTechnique == null || mipCode == null)
			{
				Log.NotFound("NF-WATER-FFT", "water.fft.mips",
					$"water fft: {Path.GetFileName(mip.Path)} carries no GenerateMipsTex2D compute bytecode; the gradient maps have no mip chain and the wave normal aliases at distance (water_ocean.fx:248-249 samples it with auto-mip)", "Warning");
				mipTechnique = null;
			}
			else
			{
				ID3D12RootSignature mipRoot = device.CreateRootSignature(ShippedPipelines.RootSignature(mipDocument, mipTechnique));
				pipelines["GenerateMipsTex2D"] = (mipRoot, device.CreateComputePipelineState(new ComputePipelineStateDescription { RootSignature = mipRoot, ComputeShader = mipCode }));
				pipelineReport.Add("GenerateMipsTex2D");
				Console.WriteLine($"water    fft GenerateMipsTex2D      {Layout(mipTechnique)}  from {Path.GetFileName(mip.Path)}");
			}
		}
		else
		{
			Log.NotFound("NF-WATER-FFT", "water.fft.mips",
				"water fft: the engine's mip generator (generate_mips.fx, GenerateMipsTex2D) did not resolve, so the gradient maps have no mip chain and the wave normal aliases at distance (water_ocean.fx:248-249 samples it with auto-mip)", "Warning");
		}

		ComputePass Pass(string techniqueName, (uint, int)[] tables, RootBinding[] roots) => new()
		{
			Root = pipelines[techniqueName].Root,
			Pipeline = pipelines[techniqueName].Pipeline,
			Tables = tables,
			Roots = roots,
		};

		// §2.1: p0 global table, p1 root UAV = cDstData (H(0)), p2 table cbHeightMapInit,
		// p3 table UAV u1 = cDstOmega. A 117 session has no such technique (its initialiser is
		// csInitWaveSpectrum against different resources) and uploads H(0)/Omega instead, so the pass is
		// built only when the effect carries it.
		ComputePass init = techniques.ContainsKey("InitWaveHeightMap")
			? Pass("InitWaveHeightMap",
				[(0u, initGlobal), (2u, cbHeightMapInitSlot), (3u, omegaUavSlot)],
				[new(1u, RootKind.UnorderedAccess, heightField, 0)])
			: null!;
		// §2.2: p0 root SRV = cSrcData (H(0)), p1 root UAV = cDstData (H(t) + Dx + Dy), p2 table
		// cbOceanFFT, p3 table SRV t1 = cSrcOmega. The destination is scratch A — the buffer the chain
		// transitions and radix stage 1 reads.
		ComputePass spectrum = Pass("UpdateWaveSpectrumCS",
			[(2u, cbSpectrumSlot), (3u, omegaSrvSlot)],
			[new(0u, RootKind.ShaderResource, heightField, 0), new(1u, RootKind.UnorderedAccess, scratchA, 0)]);
		// §2.4: p0 root SRV = cSrcData (the final 3-plane scratch, which six even stages leave in A),
		// p1 table cbOceanFFT, p2 table UAV = cDstDataTex.
		ComputePass wrapUp = Pass("OceanFFTWrapUp",
			[(1u, cbWrapUpSlot), (2u, largeWaveUavSlot)],
			[new(0u, RootKind.ShaderResource, scratchA, 0)]);
		ComputePass gradientsSmall = Pass("OceanGradients",
			[(0u, cbSmallSlot), (1u, waveZSlot), (2u, smallLevels[0])],
			[]);
		ComputePass gradientsLarge = Pass("OceanGradients2",
			[(0u, cbLargeSlot), (1u, largeSrvSlot), (2u, largeLevels[0])],
			[]);

		// §2.3: p0 root CBV = that stage's cbFFTPerCall block, p1 root SRV = cSrcData, p2 root UAV =
		// cDstData. The six stages ping-pong A -> B -> A -> B -> A -> B, so six (an even count) leave the
		// result in A, where the wrap-up reads it; every stage transforms all three planes.
		ComputePass?[] radix = new ComputePass?[RadixStages.Length];
		for (int stage = 0; stage < RadixStages.Length; stage++)
		{
			ID3D12Resource source = stage % 2 == 0 ? scratchA : scratchB;
			ID3D12Resource destination = stage % 2 == 0 ? scratchB : scratchA;
			radix[stage] = Pass(RadixStages[stage].Technique, [],
			[
				new(0u, RootKind.ConstantBuffer, constantBuffer, (ulong)(CbFftPerCall + (stage * 256))),
				new(1u, RootKind.ShaderResource, source, 0),
				new(2u, RootKind.UnorderedAccess, destination, 0),
			]);
		}

		// The mip generator takes its two textures through one descriptor table whose UAV ranges must be
		// adjacent, so that "table base = level L" also covers level L+1.
		ComputePass? mips = null;
		uint mipTableParameter = 0;
		uint mipConstantParameter = 0;
		if (mipTechnique != null)
		{
			for (int p = 0; p < mipTechnique.Parameters.Count; p++)
			{
				FxoRootParameter parameter = mipTechnique.Parameters[p];
				if (parameter.Type == 2)
				{
					mipConstantParameter = (uint)p;
				}
				if (parameter.Type != 0)
				{
					continue;
				}
				int uavs = parameter.Ranges.Where(range => range.Type == 1).Sum(range => (int)range.Count);
				if (uavs >= 2)
				{
					mipTableParameter = (uint)p;
					mips = new ComputePass
					{
						Root = pipelines["GenerateMipsTex2D"].Root,
						Pipeline = pipelines["GenerateMipsTex2D"].Pipeline,
						Tables = [(mipTableParameter, largeLevels[0])],
						Roots = [],
					};
				}
			}
			if (mips == null)
			{
				Log.NotFound("NF-WATER-FFT", "water.fft.mips.bind",
					$"water fft: {effectName} GenerateMipsTex2D does not take both textures through one descriptor table, so a mip level cannot be selected; the gradient maps stay single-level and the wave normal aliases at distance (water_ocean.fx:248-249)", "Warning");
			}
		}
		else
		{
			Log.NotFound("NF-WATER-FFT", "water.fft.mips",
				$"water fft: {effectName} carries no GenerateMipsTex2D; the gradient maps have no mip chain and the wave normal aliases at distance (water_ocean.fx:248-249 samples them with auto-mip)", "Warning");
		}

		ShippedOceanFftChain chain = new(heightField, omega, scratchA, scratchB, constantBuffer, zeroFill, spectrum117,
			largeWave, largeGradient, smallGradient, heap, increment,
			init, spectrum, radix, wrapUp, gradientsSmall, gradientsLarge, mips, mipTableParameter, mipConstantParameter, largeLevels, smallLevels);
		chain.WriteStaticConstants(constants);
		chain.CreateCapture(device, largeWave);		Console.WriteLine($"water    fft chain: {pipelines.Count} compute pipeline(s) from {effectName}: {string.Join(", ", pipelineReport)}");
		Console.WriteLine($"water    fft targets: H(0) {HeightFieldElements:N0} u32 (pitch {InWidth}, transposed), Omega {OmegaElements:N0} f32, scratch {ScratchElements:N0} u32 (H(t) 0, Dx +{AddressOffsetDx}, Dy +{AddressOffsetDy}) x2, displacement + 2 gradient maps {FftMapSize}^2 R16G16B16A16_FLOAT (mip levels {(mips != null ? GradientMipLevels : 1)})");
		Console.WriteLine($"water    fft dispatch list per frame: spectrum {MapGroups}x{MapGroups}, radix {RadixThreads / RadixGroupSize}x1 x{RadixStages.Length} (cThreadCount {RadixThreads:N0} = {ScratchElements:N0}/8, three planes per stage), wrap-up {WrapUpGroups}x{WrapUpGroups}, gradients {MapGroups}x{MapGroups} x2, mips {(mips != null ? $"{GradientMipLevels - 1} x2" : "none")}; init {MapGroups}x{MapGroups} once (H(0)/Omega do not depend on the wave clock) - WATER-FFT-RESOURCES §4.1");
		for (int stage = 0; stage < RadixStages.Length; stage++)
		{
			Console.WriteLine($"water    fft stage {stage + 1}: {RadixStages[stage].Technique} cOStride {RadixStages[stage].OStride,5} cIStride {RadixStages[stage].IStride,5} cPStride {RadixStages[stage].PStride,3} cPhaseBase {RadixStages[stage].PhaseBase:E6} (0x{BitConverter.SingleToUInt32Bits(RadixStages[stage].PhaseBase):x8}) - FUN_141d14ae0 record {stage + 1} at 0x{0x141d14c25 + (stage * 0x14):x}");
		}
		Log.Info("water.fft.spectrum",
			$"water fft: the six radix stages run the shipped bytecode with the exe's own table (FUN_141d14ae0, records at 0x141d14c25 + n*0x14): cOStride 0x8000/0x8000/0x8000/0x40/0x40/0x40, cIStride 0x8000/0x1000/0x200/0x40/0x8/0x1, cPStride 0x200/0x200/0x200/0x1/0x1/0x1, cPhaseBase = -pi/4/cIStride, cThreadCount {RadixThreads:N0}; all six stages twiddle (csRadix008A_1) because only stage 6 has cIStride - cPStride = 0. The mapping A->cOStride, B->cIStride, C->cPStride is forced by the shader's own masks (water_ocean.fx:1139-1146) and by a CPU reproduction that turns one input plane wave into exactly one output bin (tests/IslandEditor.Tests/WaterFftRadixTests.TheSixStagesComposedAreADFT)");
		return chain;
	}

	/// <summary>One technique's root layout, as the log prints it (the range types, not the parameter kinds).</summary>
	private static string Layout(FxoTechnique technique)
	{
		static string Range(FxoDescriptorRange range) =>
			$"{(range.Type == 0 ? "srv" : range.Type == 1 ? "uav" : range.Type == 2 ? "cbv" : "smp")} r{range.BaseRegister}s{range.Space}x{range.Count}";
		List<string> parts = [];
		foreach (FxoRootParameter parameter in technique.Parameters)
		{
			parts.Add(parameter.Type switch
			{
				0 => "table(" + string.Join(", ", parameter.Ranges.Select(Range)) + ")",
				1 => "root constants",
				2 => "root cbv",
				3 => "root srv",
				4 => "root uav",
				_ => $"type {parameter.Type}",
			});
		}
		return string.Join(" | ", parts);
	}

	private static ID3D12Resource CreateFftBuffer(ID3D12Device device, int elements)	{
		// A 4-byte element buffer (constants_water.fxh:86-89: uint pairs / float). This Vortice build's
		// ResourceDescription has no StructureByteStride, so the stride is carried by the views below and
		// by the shaders' own declarations (the engine binds cSrcData/cDstData as root descriptors, where
		// the stride is the shader's). Alignment stays 0: a buffer's Alignment must be 0 or 64 KiB.
		return device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None,
			ResourceDescription.Buffer((ulong)elements * 4, ResourceFlags.AllowUnorderedAccess, 0), ResourceStates.Common, null);
	}

	private static ID3D12Resource CreateGradientMap(ID3D12Device device, int levels)
	{
		return device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None,
			ResourceDescription.Texture2D(Format.R16G16B16A16_Float, FftMapSize, FftMapSize, 1, (ushort)levels, 1, 0, ResourceFlags.AllowUnorderedAccess),
			ResourceStates.NonPixelShaderResource, null);
	}

	private static CpuDescriptorHandle Handle(CpuDescriptorHandle start, uint increment, int slot)
	{
		CpuDescriptorHandle handle = start;
		handle.Ptr += (nuint)(increment * (uint)slot);
		return handle;
	}

	private GpuDescriptorHandle Gpu(int slot)
	{
		GpuDescriptorHandle handle = _gpuStart;
		handle.Ptr += (ulong)(_increment * (uint)slot);
		return handle;
	}

	private static ShaderResourceViewDescription? Texture2DSrv(Format format, uint mostDetailed, uint levels) => new()
	{
		Format = format,
		ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
		Shader4ComponentMapping = 5768,
		Texture2D = new Texture2DShaderResourceView { MostDetailedMip = mostDetailed, MipLevels = levels },
	};

	private static ShaderResourceViewDescription? StructuredSrv(int elements) => new()
	{
		Format = Format.Unknown,
		ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Buffer,
		Shader4ComponentMapping = 5768,
		Buffer = new BufferShaderResourceView { FirstElement = 0, NumElements = (uint)elements, StructureByteStride = 4, Flags = BufferShaderResourceViewFlags.None },
	};

	/// <summary>
	/// u0/u1 are StructuredBuffer&lt;uint&gt; views of the FFT buffers (stride 4, constants_water.fxh:86-89).
	/// A buffer UAV needs an explicit desc: a NULL desc is a device-removing invalid call (d3d12:341).
	/// </summary>
	private static UnorderedAccessViewDescription? StructuredUav(int elements) => new()
	{
		Format = Format.Unknown,
		ViewDimension = UnorderedAccessViewDimension.Buffer,
		Buffer = new BufferUnorderedAccessView { FirstElement = 0, NumElements = (uint)elements, StructureByteStride = 4, CounterOffsetInBytes = 0, Flags = BufferUnorderedAccessViewFlags.None },
	};

	/// <summary>A Texture2D UAV of one gradient-map mip level; a null desc is not a valid texture view either.</summary>
	private static UnorderedAccessViewDescription? TextureUav(uint level) => new()
	{
		Format = Format.R16G16B16A16_Float,
		ViewDimension = UnorderedAccessViewDimension.Texture2D,
		Texture2D = new Texture2DUnorderedAccessView { MipSlice = level },
	};

	private static ShaderResourceViewDescription? VolumeSrv(Format format) => new()
	{
		Format = format,
		ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture3D,
		Shader4ComponentMapping = 5768,
		Texture3D = new Texture3DShaderResourceView { MostDetailedMip = 0, MipLevels = 1 },
	};

	private static ShaderResourceViewDescription? NullSrv() => new()
	{
		Format = Format.R8G8B8A8_UNorm,
		ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
		Shader4ComponentMapping = 5768,
		Texture2D = new Texture2DShaderResourceView { MipLevels = 1 },
	};

	private static UnorderedAccessViewDescription? NullUav() => new()
	{
		Format = Format.R32_UInt,
		ViewDimension = UnorderedAccessViewDimension.Texture2D,
	};

	/// <summary>
	/// Writes every constant block except <c>cWaveTime</c>, at the RDEF offsets of
	/// <c>cbPerFrame</c> (248), <c>cbHeightMapInit</c> (0..20), <c>cbOceanFFT</c> (0..68),
	/// <c>cbFFTPerCall</c> (0..16, six stages) and <c>cbMipGenerator</c> (0..8 per level step).
	/// </summary>
	private void WriteStaticConstants(OceanFftConstants constants)
	{
		Span<float> block = _constantBuffer.Map<float>(0, ConstantBytes / 4);
		block.Clear();

		// cbPerFrame b0 space1: cWindDirection at +248 is the only field csInitWaveHeightMap reads.
		block[((CbPerFrame + 248) / 4) + 0] = constants.WindDirection.X;
		block[((CbPerFrame + 248) / 4) + 1] = constants.WindDirection.Y;

		// cbHeightMapInit (constants_water.fxh:62-70).
		int o = CbHeightMapInit / 4;
		block[o + 0] = constants.PatchLength;
		block[o + 1] = constants.WaveAmplitude;
		block[o + 2] = constants.WindSpeed;
		block[o + 3] = constants.WindDamping;
		block[o + 4] = constants.MinWaveSize;
		block[o + 5] = BitConverter.UInt32BitsToSingle(constants.Seed);

		// cbOceanFFT (constants_water.fxh:28-42), RDEF offsets.
		o = CbOceanFft / 4;
		block[o + 0] = constants.PerlinAmplitude.X;
		block[o + 1] = constants.PerlinAmplitude.Y;
		block[o + 2] = constants.PerlinAmplitude.Z;
		block[o + 3] = constants.TexelLengthX2;
		block[o + 4] = constants.PerlinOctave.X;
		block[o + 5] = constants.PerlinOctave.Y;
		block[o + 6] = constants.PerlinOctave.Z;
		block[o + 7] = constants.UVScale;
		block[o + 8] = constants.PerlinGradient.X;
		block[o + 9] = constants.PerlinGradient.Y;
		block[o + 10] = constants.PerlinGradient.Z;
		block[o + 11] = constants.PerlinSize;
		block[o + 12] = constants.UVOffset;
		block[o + 13] = constants.WaveTime;      // 0x141daa5b0; rewritten per frame
		block[o + 14] = constants.ChoppyScale;
		block[o + 15] = constants.GridLength;
		block[o + 16] = constants.DisplacementScale;
		block[o + 17] = 0f;                      // cWaterInfoDebugMode (ENABLE_TOOL_DEBUG_SHADERS only)

		// cbFFTPerCall (constants_water.fxh:53-60), one 256-byte block per stage.
		for (int stage = 0; stage < RadixStages.Length; stage++)
		{
			int s = (CbFftPerCall + (stage * 256)) / 4;
			block[s + 0] = BitConverter.UInt32BitsToSingle((uint)RadixThreads);
			block[s + 1] = BitConverter.UInt32BitsToSingle(RadixStages[stage].OStride);
			block[s + 2] = BitConverter.UInt32BitsToSingle(RadixStages[stage].IStride);
			block[s + 3] = BitConverter.UInt32BitsToSingle(RadixStages[stage].PStride);
			block[s + 4] = RadixStages[stage].PhaseBase;
		}

		// cbMipGenerator (generate_mips.fx:8-12): destination texel size and source size, per level step.
		for (int level = 0; level + 1 < GradientMipLevels; level++)
		{
			int dst = FftMapSize >> (level + 1);
			int src = FftMapSize >> level;
			int m = (CbMipGen + (level * 256)) / 4;
			block[m + 0] = 1f / dst;
			block[m + 1] = 1f / dst;
			block[m + 2] = src;
			block[m + 3] = src;
		}
		_constantBuffer.Unmap(0, null);
	}

	private void WriteWaveTime(float waveTime)
	{
		Span<float> block = _constantBuffer.Map<float>(0, ConstantBytes / 4);
		block[(CbOceanFft + 52) / 4] = waveTime;
		_constantBuffer.Unmap(0, null);
	}

	/// <summary>
	/// Records the chain for one wave-clock value and leaves every target in
	/// <see cref="ResourceStates.NonPixelShaderResource"/>|<see cref="ResourceStates.PixelShaderResource"/>,
	/// ready for the surface draw (which samples them from a table visible to every stage) and for the
	/// surf step's compute table. Returns false (and
	/// records nothing) when the value is the one already in the targets: the chain is a pure function
	/// of <c>cWaveTime</c> plus the island's constants, so a frozen clock must not recompute different bits.
	/// </summary>
	public bool Record(ID3D12GraphicsCommandList list, float waveTime)
	{
		if (waveTime.Equals(_lastWaveTime))
		{
			return false;
		}
		_lastWaveTime = waveTime;
		WriteWaveTime(waveTime);
		list.SetDescriptorHeaps(_heap);
		Dispatches = 0;

		// 1. InitWaveHeightMap: H(0) and Omega read only the island's constants (water_ocean.fx:1033-1078),
		//    so the pass runs once and the buffers keep their contents. An Anno 117 document has no
		//    1800 wave fields for that initialiser (its ambient block carries <CoastalWave*>/
		//    <OffshoreWave*>, OceanSpectrum117), so the same two buffers are uploaded from 117's own
		//    spectrum in exactly the layout the initialiser writes (index x * (dim + 4) + y, real part in
		//    the high half — water_ocean.fx:1055-1061, :845-848). Every later pass is the shipped one.
		if (!_initialised)
		{
			ID3D12Resource? source = _spectrum117;
			if (source != null)
			{
				ulong heightBytes = (ulong)HeightFieldElements * 4;
				ulong omegaBytes = (ulong)OmegaElements * 4;
				Transition(list, _heightField, ResourceStates.CopyDest);
				list.CopyBufferRegion(_heightField, 0, source, 0, heightBytes);
				Transition(list, _omega, ResourceStates.CopyDest);
				list.CopyBufferRegion(_omega, 0, source, (ulong)AlignBlock((int)heightBytes), omegaBytes);
				Transition(list, _heightField, ResourceStates.NonPixelShaderResource);
				Transition(list, _omega, ResourceStates.NonPixelShaderResource);
				Console.WriteLine($"water    fft 117 init: H(0) {HeightFieldElements:N0} u32 + Omega {OmegaElements:N0} f32 uploaded from Anno 117's spectrum (ShippedOceanFftChain's InitWaveHeightMap is 1800's Phillips initialiser and is skipped)");
			}
			else
			{
				// §3.1: the spectrum pass reads the padding row/column that init never writes, so H(0) is
				// cleared once before the first dispatch.
				Transition(list, _heightField, ResourceStates.CopyDest);
				list.CopyBufferRegion(_heightField, 0, _zeroFill, 0, (ulong)HeightFieldElements * 4);
				Transition(list, _heightField, ResourceStates.UnorderedAccess);
				Transition(list, _omega, ResourceStates.UnorderedAccess);
				Bind(list, _init);
				list.Dispatch(MapGroups, MapGroups, 1);
				Dispatches++;
			}
			CaptureBuffer(list, _heightField, CaptureHeightOffset, 0, (ulong)(HeightFieldElements * 4));
			CaptureBuffer(list, _omega, CaptureOmegaOffset, 0, (ulong)(OmegaElements * 4));
			// The initialiser's two UAVs are read by UpdateWaveSpectrumCS as an SRV (omega, t1) and a
			// root SRV (H(0)): they must not stay in UNORDERED_ACCESS across that bind, or the compute
			// table is bound with a resource the compute stage cannot read (d3d12:538). The 117 arm
			// already leaves them here after its upload copy; this is the same state for the dispatch arm.
			Transition(list, _heightField, ResourceStates.NonPixelShaderResource);
			Transition(list, _omega, ResourceStates.NonPixelShaderResource);
			_initialised = true;
		}

		// 2. UpdateWaveSpectrumCS: H(0) -> H(t), plus the two choppy blocks at +262144 / +524288. The
		//    destination is the pass's own root UAV (scratch A), not a buffer derived from a stage index.
		Transition(list, _spectrum.UnorderedAccessTarget!, ResourceStates.UnorderedAccess);
		Bind(list, _spectrum);
		list.Dispatch(MapGroups, MapGroups, 1);
		Dispatches++;
		CaptureBuffer(list, _spectrum.UnorderedAccessTarget!, CaptureStageBase, 0, CaptureBlockBytes);
		Transition(list, _spectrum.UnorderedAccessTarget!, ResourceStates.NonPixelShaderResource);

		// 3. The six radix stages: A -> B -> A -> B -> A -> B -> A (§3.2: an even count ending in A). Every
		//    stage transforms all three planes (cThreadCount = buffer elements / 8), so blocks 1 and 2 hold
		//    the transformed Dx and Dy, not raw ones.
		for (int stage = 0; stage < _radix.Length; stage++)
		{
			ID3D12Resource destination = _radix[stage]!.UnorderedAccessTarget!;
			Transition(list, destination, ResourceStates.UnorderedAccess);
			Bind(list, _radix[stage]!);
			list.Dispatch(RadixThreads / RadixGroupSize, 1, 1);
			Dispatches++;
			CaptureBuffer(list, destination, CaptureStageBase + ((stage + 1) * CaptureBlockBytes), 0, CaptureBlockBytes);
			if (stage + 1 == _radix.Length)
			{
				CaptureBuffer(list, destination, CaptureFinalOffset, 0, (ulong)(ScratchElements * 4));
			}
			Transition(list, destination, ResourceStates.NonPixelShaderResource);
		}

		// 4. OceanFFTWrapUp: the final H(t) plus the choppy blocks -> cLargeWaveDisplacementMap.
		Transition(list, LargeWaveDisplacement, ResourceStates.UnorderedAccess);
		Bind(list, _wrapUp);
		list.Dispatch(WrapUpGroups, WrapUpGroups, 1);
		Dispatches++;
		CaptureTexture(list, LargeWaveDisplacement, CaptureDisplacementOffset, ResourceStates.UnorderedAccess);
		Transition(list, LargeWaveDisplacement, ResourceStates.NonPixelShaderResource);

		// 5. OceanGradients2 (large waves) and OceanGradients (the two shipped small-wave volumes), each
		//    followed by the engine's mip generator down the whole chain.
		GenerateGradients(list, LargeWaveGradient, _largeLevels, _gradientsLarge, CaptureLargeGradientOffset);
		GenerateGradients(list, SmallWaveGradient, _smallLevels, _gradientsSmall, CaptureSmallGradientOffset);

		// The surface reads all three (displacement in the vertex and pixel stage, both gradients in the
		// pixel stage with auto-mip), and the surf step reads the same three through a COMPUTE table
		// (PhysicalWavesPass t48..t50). One state has to satisfy both, so it is the combined
		// NON_PIXEL_SHADER_RESOURCE|PIXEL_SHADER_RESOURCE: a PIXEL_SHADER_RESOURCE-only target is
		// invalid in the compute table (d3d12:538) and in the water table, which is declared visible to
		// all stages.
		ResourceStates surfaceRead = ResourceStates.NonPixelShaderResource | ResourceStates.PixelShaderResource;
		Transition(list, LargeWaveDisplacement, surfaceRead);
		Transition(list, LargeWaveGradient, surfaceRead);
		Transition(list, SmallWaveGradient, surfaceRead);
		return true;
	}

	private void GenerateGradients(ID3D12GraphicsCommandList list, ID3D12Resource map, int[] levels, ComputePass gradientPass, int captureOffset)
	{
		Transition(list, map, ResourceStates.UnorderedAccess);
		Bind(list, gradientPass);
		list.Dispatch(MapGroups, MapGroups, 1);
		Dispatches++;
		CaptureTexture(list, map, captureOffset, ResourceStates.UnorderedAccess);
		if (_mips == null)
		{
			return;
		}
		for (int level = 0; level + 1 < GradientMipLevels; level++)
		{
			int dst = FftMapSize >> (level + 1);
			// generate_mips.fx reads its source as a typed UAV in DX12, so a step is level L -> L+1, both
			// bound as UAVs of the same resource; the UAV barrier publishes the previous step's writes.
			list.ResourceBarrierUnorderedAccessView(map);
			list.SetComputeRootSignature(_mips.Root);
			list.SetPipelineState(_mips.Pipeline);
			list.SetComputeRootDescriptorTable(_mipTableParameter, Gpu(levels[level + 1]));
			list.SetComputeRootConstantBufferView(_mipConstantParameter, _constantBuffer.GPUVirtualAddress + (ulong)(CbMipGen + (level * 256)));
			list.Dispatch((uint)Math.Max(1, dst / MipGroupEdge), (uint)Math.Max(1, dst / MipGroupEdge), 1);
			Dispatches++;
		}
	}
	/// <summary>The capture row pitch and footprint, resolved once from the shipped target's format.</summary>
	private PlacedSubresourceFootPrint _captureFootprint;

	/// <summary>
	/// Allocates the diagnostic capture buffer. Called once from <see cref="Create"/>; a no-op unless
	/// <c>ISLAND_WATER_FFT_READBACK=1</c>. The constant blocks, the dispatches and the bindings are
	/// untouched: only copy commands are added, so the captured numbers are the frame's own.
	/// </summary>
	private void CreateCapture(ID3D12Device device, ID3D12Resource target)
	{
		if (!CaptureEnabled)
		{
			return;
		}
		_capture = device.CreateCommittedResource(new HeapProperties(HeapType.Readback), HeapFlags.None,
			ResourceDescription.Buffer((ulong)CaptureBytes, ResourceFlags.None, 0), ResourceStates.CopyDest, null);
		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[1];
		uint[] rows = new uint[1];
		ulong[] rowSizes = new ulong[1];
		device.GetCopyableFootprints(target.Description, 0, 1, 0, footprints, rows, rowSizes, out _);
		_captureFootprint = footprints[0];
		Console.WriteLine($"water    fft readback: ISLAND_WATER_FFT_READBACK=1 (diagnostic) - every intermediate is copied to one {CaptureBytes / (1024 * 1024)} MiB readback buffer and printed after the frame's fence: H(t), six radix stages, the final 3-plane scratch, the displacement map and level 0 of both gradient maps (row pitch {_captureFootprint.Footprint.RowPitch}, {rows[0]} row(s))");
	}

	/// <summary>
	/// Copies <paramref name="bytes"/> of a buffer plane into the capture slot at
	/// <paramref name="destinationOffset"/>. The caller must leave <paramref name="source"/> in
	/// UNORDERED_ACCESS; it is left there again, so the chain's own barriers are unchanged.
	/// </summary>
	private void CaptureBuffer(ID3D12GraphicsCommandList list, ID3D12Resource source, int destinationOffset, ulong sourceOffset, ulong bytes)
	{
		if (_capture == null)
		{
			return;
		}
		Transition(list, source, ResourceStates.CopySource);
		list.CopyBufferRegion(_capture, (ulong)destinationOffset, source, sourceOffset, bytes);
		Transition(list, source, ResourceStates.UnorderedAccess);
		_capturePending = true;
	}

	/// <summary>
	/// Copies mip 0 of a 512x512 R16G16B16A16_FLOAT target into the capture slot at
	/// <paramref name="destinationOffset"/>, then puts the target back into
	/// <paramref name="restore"/>.
	/// </summary>
	private void CaptureTexture(ID3D12GraphicsCommandList list, ID3D12Resource source, int destinationOffset, ResourceStates restore)
	{
		if (_capture == null)
		{
			return;
		}
		PlacedSubresourceFootPrint footprint = _captureFootprint;
		footprint.Offset = (uint)destinationOffset;
		Transition(list, source, ResourceStates.CopySource);
		list.CopyTextureRegion(new TextureCopyLocation(_capture, footprint), 0, 0, 0,
			new TextureCopyLocation(source, 0), null);
		Transition(list, source, restore);
		_capturePending = true;
	}

	/// <summary>
	/// Maps the capture buffer and prints one line per capture slot: min, max, how many of the
	/// 262,144 texels are non-zero, and a couple of raw texels. Call it only after the fence that
	/// covers the frame <see cref="Record"/> recorded, or the numbers are not final. Prints once.
	/// </summary>
	public void DumpReadback()
	{
		if (_capture == null || !_capturePending)
		{
			return;
		}
		_capturePending = false;
		Span<byte> mapped = _capture.Map<byte>(0, CaptureBytes);
		try
		{
			Log.Info("water.fft.readback.height0", $"water    fft readback H(0) after InitWaveHeightMap    {WordStats(mapped.Slice(CaptureHeightOffset, HeightFieldElements * 4))}");
			Log.Info("water.fft.readback.omega", $"water    fft readback Omega after InitWaveHeightMap     {FloatStats(mapped.Slice(CaptureOmegaOffset, OmegaElements * 4))}");
			string[] stageNames = ["H(t) after UpdateWaveSpectrumCS", "radix stage 1", "radix stage 2", "radix stage 3", "radix stage 4", "radix stage 5", "radix stage 6"];
			for (int slot = 0; slot < CaptureStageSlots; slot++)
			{
				Log.Info($"water.fft.readback.{slot}", $"water    fft readback {stageNames[slot],-32} {WordStats(mapped.Slice(CaptureStageBase + (slot * CaptureBlockBytes), CaptureBlockBytes))}");
			}
			// The final scratch holds H(t) in plane 0 and the transformed choppy spectra in planes 1 and 2.
			string[] planeNames = ["H(t)", "Dx (+262144)", "Dy (+524288)"];
			for (int plane = 0; plane < 3; plane++)
			{
				Log.Info($"water.fft.readback.final{plane}", $"water    fft readback final 3-plane scratch {planeNames[plane],-12} {WordStats(mapped.Slice(CaptureFinalOffset + (plane * CaptureBlockBytes), CaptureBlockBytes))}");
			}
			Log.Info("water.fft.readback.displacement", $"water    fft readback cLargeWaveDisplacementMap (t48) {TextureStats(mapped.Slice(CaptureDisplacementOffset, CaptureTextureBytes))}");
			Log.Info("water.fft.readback.largeGradient", $"water    fft readback cLargeWaveGradientMap L0 (t49) {TextureStats(mapped.Slice(CaptureLargeGradientOffset, CaptureTextureBytes))}");
			Log.Info("water.fft.readback.smallGradient", $"water    fft readback cSmallWaveGradientMap L0 (t50) {TextureStats(mapped.Slice(CaptureSmallGradientOffset, CaptureTextureBytes))}");
		}
		finally
		{
			_capture.Unmap(0, null);
		}
	}

	/// <summary>
	/// Statistics of one 262,144-word buffer plane. Each word is the shader's
	/// <c>PackFloat16_2</c> pair (two half floats, <c>water_ocean.fx:845-848</c>), so both halves are
	/// decoded and counted; a word counts as non-zero when either half is.
	/// </summary>
	private static string WordStats(ReadOnlySpan<byte> plane)
	{
		int words = plane.Length / 4;
		float lowFirst = HalfWord(plane, 0);
		float highFirst = HalfWord(plane, 1);
		float lowMiddle = HalfWord(plane, words / 2 * 2);
		float highMiddle = HalfWord(plane, words / 2 * 2 + 1);
		float min = float.PositiveInfinity;
		float max = float.NegativeInfinity;
		int nonZero = 0;
		int nonFinite = 0;
		for (int half = 0; half < words * 2; half++)
		{
			float value = HalfWord(plane, half);
			if (!float.IsFinite(value))
			{
				nonFinite++;
				continue;
			}
			min = MathF.Min(min, value);
			max = MathF.Max(max, value);
			if (value != 0f)
			{
				nonZero++;
			}
		}
		return $"min {min,12:0.######} max {max,12:0.######} non-zero {nonZero,7}/{words * 2} word-halves ({(double)nonZero / (words * 2):P1}) non-finite {nonFinite}" +
			$" [0] ({lowFirst:0.######}, {highFirst:0.######}) [centre] ({lowMiddle:0.######}, {highMiddle:0.######})";
	}

	/// <summary>One half float of a <c>PackFloat16_2</c> plane, by half-float index.</summary>
	private static float HalfWord(ReadOnlySpan<byte> plane, int half) =>
		(float)BitConverter.UInt16BitsToHalf(BinaryPrimitives.ReadUInt16LittleEndian(plane[(half * 2)..]));

	/// <summary>Statistics of one <c>RWStructuredBuffer&lt;float&gt;</c> plane (Omega).</summary>
	private static string FloatStats(ReadOnlySpan<byte> plane)
	{
		int count = plane.Length / 4;
		float min = float.PositiveInfinity;
		float max = float.NegativeInfinity;
		int nonZero = 0;
		int nonFinite = 0;
		for (int i = 0; i < count; i++)
		{
			float value = BinaryPrimitives.ReadSingleLittleEndian(plane[(i * 4)..]);
			if (!float.IsFinite(value))
			{
				nonFinite++;
				continue;
			}
			min = MathF.Min(min, value);
			max = MathF.Max(max, value);
			if (value != 0f)
			{
				nonZero++;
			}
		}
		return $"min {min,14:0.######} max {max,14:0.######} non-zero {nonZero,7}/{count} non-finite {nonFinite}" +
			$" [0] {BinaryPrimitives.ReadSingleLittleEndian(plane):0.######} [centre] {BinaryPrimitives.ReadSingleLittleEndian(plane[(count / 2 * 4)..]):0.######}";
	}

	/// <summary>Statistics of one 512x512 R16G16B16A16_FLOAT target at mip 0.</summary>
	private static string TextureStats(ReadOnlySpan<byte> texture)
	{
		int texels = FftMapSize * FftMapSize;
		float[] min = [float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity];
		float[] max = [float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity];
		int nonZero = 0;
		int nonFinite = 0;
		for (int texel = 0; texel < texels; texel++)
		{
			bool any = false;
			for (int channel = 0; channel < 4; channel++)
			{
				float value = HalfWord(texture, (texel * 4) + channel);
				if (!float.IsFinite(value))
				{
					nonFinite++;
					continue;
				}
				min[channel] = MathF.Min(min[channel], value);
				max[channel] = MathF.Max(max[channel], value);
				any |= value != 0f;
			}
			if (any)
			{
				nonZero++;
			}
		}
		int centre = texels / 2;
		return $"min ({min[0]:0.######},{min[1]:0.######},{min[2]:0.######},{min[3]:0.######}) max ({max[0]:0.######},{max[1]:0.######},{max[2]:0.######},{max[3]:0.######})" +
			$" non-zero texels {nonZero:N0}/{texels:N0} ({(double)nonZero / texels:P1}) non-finite {nonFinite}" +
			$" centre ({HalfWord(texture, centre * 4):0.######},{HalfWord(texture, centre * 4 + 1):0.######},{HalfWord(texture, centre * 4 + 2):0.######},{HalfWord(texture, centre * 4 + 3):0.######})";
	}

	private void Transition(ID3D12GraphicsCommandList list, ID3D12Resource resource, ResourceStates next)
	{
		for (int i = 0; i < _states.Count; i++)
		{
			if (!ReferenceEquals(_states[i].Resource, resource))
			{
				continue;
			}
			if (_states[i].State != next)
			{
				list.ResourceBarrierTransition(resource, _states[i].State, next);
				_states[i] = (resource, next);
			}
			return;
		}
		// A resource that was not registered starts in the state it was created in.
		throw new InvalidOperationException($"the FFT chain has no tracked state for {resource.Name ?? "a target"}");
	}

	/// <summary>
	/// Binds a pass: root signature, pipeline, its descriptor tables, and each root descriptor to the
	/// resource resolved when the pass was built. Nothing here is inferred from a stage index.
	/// </summary>
	private void Bind(ID3D12GraphicsCommandList list, ComputePass pass)
	{
		list.SetComputeRootSignature(pass.Root);
		list.SetPipelineState(pass.Pipeline);
		foreach ((uint parameter, int first) in pass.Tables)
		{
			list.SetComputeRootDescriptorTable(parameter, Gpu(first));
		}
		foreach (RootBinding binding in pass.Roots)
		{
			ID3D12Resource resource = binding.Resource
				?? throw new InvalidOperationException($"the FFT chain bound root parameter {binding.Parameter} with no resource");
			switch (binding.Kind)
			{
				case RootKind.ConstantBuffer:
					list.SetComputeRootConstantBufferView(binding.Parameter, resource.GPUVirtualAddress + binding.Offset);
					break;
				case RootKind.ShaderResource:
					list.SetComputeRootShaderResourceView(binding.Parameter, resource.GPUVirtualAddress + binding.Offset);
					break;
				case RootKind.UnorderedAccess:
					list.SetComputeRootUnorderedAccessView(binding.Parameter, resource.GPUVirtualAddress + binding.Offset);
					break;
				default:
					throw new InvalidOperationException($"the FFT chain has no root binding kind {binding.Kind}");
			}
		}
	}

	public void Dispose()
	{
		foreach (ComputePass pass in new ComputePass?[] { _init, _spectrum, _wrapUp, _gradientsSmall, _gradientsLarge }
			.Concat(_radix).Concat(_mips != null ? [_mips] : Array.Empty<ComputePass?>())
			.OfType<ComputePass>().Distinct())
		{
			pass.Pipeline.Dispose();
			pass.Root.Dispose();
		}
		_heightField.Dispose();
		_omega.Dispose();
		_scratchA.Dispose();
		_scratchB.Dispose();
		_constantBuffer.Dispose();
		_zeroFill.Dispose();
		_spectrum117?.Dispose();
		_capture?.Dispose();
		LargeWaveDisplacement.Dispose();
		LargeWaveGradient.Dispose();
		SmallWaveGradient.Dispose();
		_heap.Dispose();
	}
}
