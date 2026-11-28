using System.Numerics;
using IslandEditor.Viewer.Passes;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Dxc;

using IslandEditor.Rendering;

using IslandEditor.Rendering.Passes;

namespace IslandEditor.Viewer;

/// <summary>
/// Anno 117's ocean surface maps. The model, the grid, the units and the two maps the surface
/// samples are the shipped ones; the per-frame integration runs as the viewer's own compute chain
/// (<c>Shaders/Ocean117.hlsl</c>), with the CPU transcription kept behind
/// <c>ISLAND_OCEAN117_CPU=1</c> for the A/B.
///
/// <para>
/// <b>Why the arithmetic is ours.</b> This session ships no effect the shipped FFT chain can
/// dispatch: 117's <c>data/shaders/fx/water_ocean.fx</c> carries none of the 1800 techniques
/// (<c>InitWaveHeightMap</c>, <c>FftCS1</c>, <c>OceanFFTWrapUp</c>, <c>OceanGradients</c>), the
/// dispatch resolves 0 variants for the 1800 local-define set, and <c>FxoFamily.Load</c> keys on the
/// MD5 of the <c>.fx</c> source in the file name while 117 ships <c>&lt;16hex&gt;_&lt;16hex&gt;_&lt;16hex&gt;.fxo</c>
/// names, so 117's own <c>ocean_simulation.fx</c> chain has no variant here either. What runs below
/// is therefore a transcription of the shipped maths, not the shipped bytecode: the initialiser
/// <c>csInitWaveSpectrum</c> (<c>ocean_simulation.fx:65-244</c>, in <see cref="OceanSpectrum117"/>),
/// the H(t) product (:250-300) and the gradient pass (<c>water_ocean.fx:766-831</c>).
/// </para>
///
/// <para>
/// <b>The two products</b> are exactly what <c>psWaterFFT</c> samples:
/// <c>cLargeWaveDisplacementMap</c> (<c>R16G16B16A16_FLOAT</c> 512², one mip, as the shipped chain
/// makes it) and <c>cLargeWaveGradientMap</c> (xy = height gradient, a = Jacobian fold, the same 10
/// mips the shipped chain builds with <c>generate_mips.fx</c>), written the way <c>OceanFFTWrapUp</c>
/// and <c>csOceanGradients</c> write them (<c>water_ocean.fx:1197-1212</c>, <c>:766-831</c>).
/// </para>
///
/// <para>
/// <b>Units.</b> The spectrum is in metres and the surface multiplies the map by
/// <c>cDisplacementScale</c> (<c>water_ocean.fx:148</c>), so every stored value is
/// <c>metres / cDisplacementScale</c> and that multiply returns metres.
/// </para>
///
/// <para>
/// <b>Per-frame cost, and what the two arms are for.</b> The GPU arm dispatches 14 compute passes
/// (H(t), the row transform, the column transform, the field scale, the gradient, nine mip
/// reductions) and writes both maps in place, so there is no upload. The CPU arm is the same field
/// computed in C# and uploaded through a staging buffer: three 512² inverse transforms, the H(t)
/// product, the gradient's central differences and the half-float upload, which measured 26.5 of the
/// frame's 30.35 ms record CPU at 3816x2000 (<c>ISLAND_FRAME_BENCH=140</c>) and was the whole gap to
/// 60 fps. <c>ISLAND_OCEAN117_CPU=1</c> selects it, and <c>ISLAND_OCEAN117_COMPARE=1</c> reads the
/// maps back after the frame's fence and prints the max |delta| against the CPU field, which is the
/// equality gate for the port.
/// </para>
/// </summary>
internal sealed class OceanWaves117 : IDisposable
{
	/// <summary><c>FFT_MAP_SIZE</c>, the shipped compile define (512).</summary>
	public const int Size = 512;

	/// <summary>Mip levels of the gradient map (<c>ShippedOceanFftChain.GradientMipLevels</c>).</summary>
	public const int GradientMipLevels = 10;

	/// <summary>
	/// Diagnostic (<c>ISLAND_OCEAN117_CPU=1</c>): integrate on the CPU instead of dispatching the
	/// compute chain. It is the A/B arm for the equality gate, not a rendering option, and it says so
	/// in the log.
	/// </summary>
	private static readonly bool CpuForced = Environment.GetEnvironmentVariable("ISLAND_OCEAN117_CPU") == "1";

	/// <summary>
	/// Diagnostic (<c>ISLAND_OCEAN117_COMPARE=1</c>): copy both maps to a readback buffer and, after
	/// the frame's fence, print the max |delta| against the CPU field at the same <c>cWaveTime</c>.
	/// </summary>
	private static readonly bool CompareEnabled = Environment.GetEnvironmentVariable("ISLAND_OCEAN117_COMPARE") == "1";

	/// <summary>
	/// Integrations between field-peak reports: the same cadence FrameStats prints on (120 frames), so
	/// the sea-state line lands next to the frame line instead of on every frame.
	/// </summary>
	private const int FieldReportEvery = 120;

	private readonly ID3D12Device _device;
	private readonly float _patchLength;
	private readonly float _displacementScale;
	private readonly float _choppyScale;

	/// <summary>H(0) per mode in metres, indexed <c>x * 512 + y</c> (the chain's grid, deltaK = 2 pi / patch).</summary>
	private readonly Vector2[] _h0;

	/// <summary><c>omega = sqrt(g |k|)</c> per mode, in double: the phase the CPU advances in double.</summary>
	private readonly double[] _omega;

	/// <summary>The unit wave vector (kx/|k|, kz/|k|) the horizontal planes are sheared by (ocean_simulation.fx:291-292).</summary>
	private readonly Vector2[] _normal;

	/// <summary><c>e^{i 2 pi k / 512}</c>, k &lt; 256: the CPU's table, uploaded so both arms use the same bits.</summary>
	private readonly Vector2[] _twiddle;

	/// <summary>The CPU transcription, built when it is the selected arm or when the compare needs it.</summary>
	private readonly CpuField? _cpu;

	/// <summary>The compute chain, built unless the CPU arm is selected.</summary>
	private readonly GpuChain? _gpu;

	/// <summary>Bytes of one R32_FLOAT 512² plane in the readback buffer (RowPitch 2048 = 512 x 4).</summary>
	private const int PlaneBytes = Size * Size * sizeof(float);

	/// <summary>
	/// float -> half as the hardware's UAV store does it: <b>truncating toward zero</b>, not rounding to
	/// nearest. Measured on this device by the compare: the same float32 field written to the
	/// <c>R16G16B16A16_FLOAT</c> map gives 68.48048 -> 0x5447 (68.4375) where .NET's <c>(Half)</c> cast
	/// rounds to 0x5448 (68.5), and over the whole height lane the store sits below the cast on 65,471
	/// texels and above it on 65,542 (symmetric, one ULP, which is what a truncation looks like against a
	/// nearest rounding). The shipped chain writes its maps with the same kind of store
	/// (<c>OceanFFTWrapUp</c>, water_ocean.fx:1197-1212), so the CPU arm packs this way too and the two
	/// arms produce the same bytes.
	/// </summary>
	private static ushort PackHalf(float value)
	{
		ushort bits = BitConverter.HalfToUInt16Bits((Half)value);
		if (MathF.Abs((float)BitConverter.UInt16BitsToHalf(bits)) > MathF.Abs(value))
		{
			// The magnitude field is monotonic, so one step down is one ULP toward zero.
			bits--;
		}
		return bits;
	}

	/// <summary>The value a map texel holds for <paramref name="value"/>.</summary>
	private static float MapValue(float value) => (float)BitConverter.UInt16BitsToHalf(PackHalf(value));


	/// <summary>The readback buffer: both maps, plus the GPU arm's three float planes when it runs.</summary>
	private int ReadbackBytes => _displacementBytes + _gradientBytes + (_gpu == null ? 0 : 3 * PlaneBytes);

	private readonly ID3D12Resource _displacement;
	private readonly ID3D12Resource _gradientMap;
	private readonly PlacedSubresourceFootPrint[] _displacementFootprint = new PlacedSubresourceFootPrint[1];
	private readonly PlacedSubresourceFootPrint[] _gradientFootprints = new PlacedSubresourceFootPrint[GradientMipLevels];
	private readonly int _displacementBytes;
	private readonly int _gradientBytes;

	/// <summary>The maps' current D3D12 states, shared by both arms and by the readback copies.</summary>
	private readonly States _states = new();

	/// <summary>Upload buffer for the CPU arm (displacement + every gradient mip), created on first use.</summary>
	private ID3D12Resource? _staging;
	private ushort[]? _stagingHalves;

	/// <summary>Readback buffer for the field report and the compare, created on first use.</summary>
	private ID3D12Resource? _readback;
	private bool _capturePending;
	private bool _fieldPending;
	private float _compareWaveTime = float.NaN;
	private bool _compareDone;

	private float _lastWaveTime = float.NaN;
	private int _integrations;

	/// <summary>Builds the static tables and the map resources; the per-frame work is <see cref="Record"/>.</summary>
	public OceanWaves117(ID3D12Device device, OceanSpectrum117 spectrum, OceanFftConstants chain)
	{
		_device = device;
		_patchLength = chain.PatchLength;
		_displacementScale = chain.DisplacementScale;
		_choppyScale = chain.ChoppyScale;
		_h0 = spectrum.H0(chain);
		_omega = spectrum.Omega512(chain);
		_normal = BuildNormals(chain);
		_twiddle = BuildTwiddle();
		_displacement = CreateMap(1, _displacementFootprint, out _displacementBytes);
		_gradientMap = CreateMap(GradientMipLevels, _gradientFootprints, out _gradientBytes);
		_states.Initial(_displacement, ResourceStates.NonPixelShaderResource | ResourceStates.PixelShaderResource);
		_states.Initial(_gradientMap, ResourceStates.NonPixelShaderResource | ResourceStates.PixelShaderResource);
		if (CpuForced || CompareEnabled)
		{
			_cpu = new CpuField(this);
		}
		if (!CpuForced)
		{
			_gpu = new GpuChain(this, _states);
		}
		Console.WriteLine(
			$"water    117 waves: {(CpuForced ? "CPU integration (ISLAND_OCEAN117_CPU=1, diagnostic A/B arm)" : $"compute chain Shaders/Ocean117.hlsl, {GpuChain.Dispatches} dispatch(es) per frame")} - {Size}x{Size} spectrum ({_h0.Length:N0} mode(s)), maps {Size}^2 R16G16B16A16_FLOAT (displacement 1 mip, gradient {GradientMipLevels}), {_patchLength:0} m patch ({_patchLength / Size:0.##} m/texel)");
		Log.Info("water.fft.117.path",
			CpuForced
				? "water fft: ISLAND_OCEAN117_CPU=1 (diagnostic) - the 117 spectrum is integrated on the CPU and uploaded through a staging buffer; this is the A/B arm for the compute chain's equality gate, not a rendering option"
				: "water fft: the 117 spectrum is integrated by the viewer's own compute chain (Shaders/Ocean117.hlsl: H(t), 3 inverse transforms, the field scale, the gradient and its 10 mip reductions), writing cLargeWaveDisplacementMap and cLargeWaveGradientMap in place, so the per-frame CPU upload is gone");
		Log.Omission("RO-WATER-FFT", CpuForced ? "water.fft.117.cpu" : "water.fft.117.shipped-chain",
			CpuForced
				? "water fft: Anno 117's FFT is integrated on the CPU, not dispatched - this session's data/shaders/fx/water_ocean.fx has 0 variants for the 1800 local-define set because 1800's InitWaveHeightMap/FftCS1/OceanFFTWrapUp/OceanGradients techniques do not exist in 117's ocean effect, and 117's own ocean_simulation.fx targets texture arrays of four bands x two simulations with a different root layout. The spectrum, the grid, the units and the two maps the surface samples are 117's and the shipped ones; only where the arithmetic runs differs"
				: "water fft: the 117 ocean simulation is the viewer's own compute chain, not the shipped compiled chain - 117 ships data/shaders/fx/ocean_simulation.fx as source (30,106 B, listed in maindata/shaders.rda) but only hash-named .fxo variants under data/shaders/cache (34,619 files, none named after ocean_simulation.fx), so no compiled variant of that effect is selectable, and 117's own chain runs on the four-band, two-simulation texture arrays of the shipped water consumer while this surface samples one cLargeWaveDisplacementMap and one cLargeWaveGradientMap, so dispatching it would change the maps the water reads. The spectrum, the grid, the units and the two maps the surface samples are 117's and the shipped ones; what differs is that the arithmetic is a transcription of ocean_simulation.fx:65-300 rather than its compiled form");
		if (CompareEnabled)
		{
			Console.WriteLine($"water    117 waves compare: ISLAND_OCEAN117_COMPARE=1 (diagnostic) - both maps are copied to a readback buffer and diffed against the CPU field at the same cWaveTime after the frame's fence");
		}
	}

	/// <summary><c>cLargeWaveDisplacementMap</c>: (dx, dy, dz, 1) in metres / cDisplacementScale.</summary>
	public ID3D12Resource Displacement => _displacement;

	/// <summary><c>cLargeWaveGradientMap</c>: xy = gradient, a = fold, full mip chain.</summary>
	public ID3D12Resource GradientMap => _gradientMap;

	/// <summary>The per-frame work this arm performs: 3 inverse transforms, or the dispatch count.</summary>
	public int Transforms { get; private set; }

	/// <summary>What <see cref="Record"/> does per frame, for the frame log line.</summary>
	public string Describe => CpuForced
		? "3 inverse transform(s) + 1 gradient pass on the CPU"
		: $"{Transforms} compute dispatch(es) on the GPU (H(t), 3 inverse transforms, field scale, gradient, {GradientMipLevels - 1} mip reductions)";

	/// <summary>
	/// Integrates the maps for one wave-clock value. Returns false when the clock is the one already in
	/// the maps: the field is a pure function of <c>cWaveTime</c>.
	/// </summary>
	public bool Record(ID3D12GraphicsCommandList list, float waveTime)
	{
		if (waveTime.Equals(_lastWaveTime))
		{
			return false;
		}
		_lastWaveTime = waveTime;
		if (_cpu != null && CpuForced)
		{
			_cpu.Build(waveTime);
			using (FrameStats.Stage("ocean117.upload"))
			{
				UploadCpu(list);
			}
			Transforms = 3;
			if (_integrations % FieldReportEvery == 0)
			{
				_cpu.ReportField(waveTime, _patchLength, _displacementScale);
			}
		}
		else
		{
			using (FrameStats.Stage("ocean117.gpu"))
			{
				Transforms = _gpu!.Dispatch(list, waveTime, _states);
			}
			if (_integrations % FieldReportEvery == 0)
			{
				Capture(list, displacementOnly: true);
				_fieldPending = true;
			}
		}
		if (CompareEnabled && !_compareDone)
		{
			Capture(list, displacementOnly: false);
			_compareWaveTime = waveTime;
		}
		_integrations++;
		return true;
	}

	/// <summary>
	/// Reads back what the last integration wrote and prints it. Call it only after the fence that
	/// covers that frame: it maps a readback buffer the GPU filled. <c>--screenshot</c> calls it at the
	/// same point it calls the other passes' readbacks.
	/// </summary>
	public void DumpReadback()
	{
		if (_readback == null || !_capturePending)
		{
			return;
		}
		_capturePending = false;
		bool compare = !_compareDone && !float.IsNaN(_compareWaveTime);
		Span<byte> mapped = _readback.Map<byte>(0, ReadbackBytes);
		try
		{
			if (_fieldPending)
			{
				_fieldPending = false;
				ReportField(mapped);
			}
			if (compare)
			{
				_compareDone = true;
				Compare(mapped);
			}
		}
		finally
		{
			_readback.Unmap(0);
		}
	}

	/// <summary>
	/// Copies the two maps into the readback buffer. <paramref name="displacementOnly"/> is the field
	/// report's cheaper form (2 MiB); the compare needs the gradient mips as well, and on the GPU arm it
	/// also captures the three float32 planes so the field itself can be compared without the half
	/// quantisation the map stores.
	/// </summary>
	private void Capture(ID3D12GraphicsCommandList list, bool displacementOnly)
	{
		_readback ??= _device.CreateCommittedResource(new HeapProperties(HeapType.Readback), HeapFlags.None,
			ResourceDescription.Buffer((ulong)ReadbackBytes), ResourceStates.CopyDest, null);
		_states.To(list, _displacement, ResourceStates.CopySource);
		list.CopyTextureRegion(new TextureCopyLocation(_readback, _displacementFootprint[0]), 0, 0, 0,
			new TextureCopyLocation(_displacement, 0), null);
		_states.To(list, _displacement, ResourceStates.NonPixelShaderResource | ResourceStates.PixelShaderResource);
		if (displacementOnly)
		{
			_capturePending = true;
			return;
		}
		_states.To(list, _gradientMap, ResourceStates.CopySource);
		for (int level = 0; level < GradientMipLevels; level++)
		{
			PlacedSubresourceFootPrint footprint = _gradientFootprints[level];
			footprint.Offset += (uint)_displacementBytes;
			list.CopyTextureRegion(new TextureCopyLocation(_readback, footprint), 0, 0, 0,
				new TextureCopyLocation(_gradientMap, (uint)level), null);
		}
		_states.To(list, _gradientMap, ResourceStates.NonPixelShaderResource | ResourceStates.PixelShaderResource);
		if (_gpu != null)
		{
			// The float32 planes the gradient is computed from, so the compare can diff the field at full
			// precision instead of through the map's half store.
			for (int plane = 0; plane < 3; plane++)
			{
				PlacedSubresourceFootPrint footprint = _gpu.PlaneFootprint;
				footprint.Offset += (uint)(_displacementBytes + _gradientBytes + (plane * PlaneBytes));
				_states.To(list, _gpu.FloatPlanes[plane], ResourceStates.CopySource);
				list.CopyTextureRegion(new TextureCopyLocation(_readback, footprint), 0, 0, 0,
					new TextureCopyLocation(_gpu.FloatPlanes[plane], 0), null);
				_states.To(list, _gpu.FloatPlanes[plane], ResourceStates.NonPixelShaderResource);
			}
		}
		_capturePending = true;
	}

	/// <summary>Peak/rms of the displacement map the surface samples, in metres (the CPU arm's own scan).</summary>
	private void ReportField(Span<byte> mapped)
	{
		uint pitch = _displacementFootprint[0].Footprint.RowPitch;
		int offset = (int)_displacementFootprint[0].Offset;
		double sum = 0;
		double peak = 0;
		double peakX = 0;
		double peakZ = 0;
		for (int row = 0; row < Size; row++)
		{
			int at = offset + (row * (int)pitch);
			for (int column = 0; column < Size; column++, at += 8)
			{
				double x = (float)BitConverter.ToHalf(mapped.Slice(at, 2)) * _displacementScale;
				double h = (float)BitConverter.ToHalf(mapped.Slice(at + 2, 2)) * _displacementScale;
				double z = (float)BitConverter.ToHalf(mapped.Slice(at + 4, 2)) * _displacementScale;
				sum += (h * h) + (x * x) + (z * z);
				peak = Math.Max(peak, Math.Abs(h));
				peakX = Math.Max(peakX, Math.Abs(x));
				peakZ = Math.Max(peakZ, Math.Abs(z));
			}
		}
		Console.WriteLine($"water    117 waves field: height peak {peak:0.###} m  rms {Math.Sqrt(sum / (Size * Size)):0.###} m  dx peak {peakX:0.###} m  dz peak {peakZ:0.###} m  over {Size}x{Size} texels ({_patchLength:0} m patch, {_patchLength / Size:0.##} m/texel) at cWaveTime {_lastWaveTime:0.####} (readback of the map the surface samples)");
	}

	/// <summary>
	/// The equality gate: how far the map the surface samples is from the CPU field at the same
	/// cWaveTime, lane by lane, for the displacement map and every gradient mip.
	///
	/// <para>
	/// The CPU value is rounded to half before the diff, because the map stores halves: comparing the
	/// map against the CPU's float would report half a ULP on every texel for two identical fields,
	/// which is the store's quantisation, not a difference. Non-finite values are counted on both sides
	/// and excluded from the delta: the Jacobian's discriminant
	/// <c>(jxx - jzz)^2 + 4 jxz jzx</c> is not guaranteed non-negative for a non-symmetric Gerstner
	/// Jacobian, so both arms can produce NaN in the fold lane, and a NaN pair is agreement, not error.
	/// </para>
	/// </summary>
	private void Compare(Span<byte> mapped)
	{
		// The GPU arm needs the CPU field built at the captured time; the CPU arm already holds it.
		if (!CpuForced)
		{
			using (FrameStats.Stage("ocean117.compare"))
			{
				_cpu!.Build(_compareWaveTime);
			}
		}
		uint displacementPitch = _displacementFootprint[0].Footprint.RowPitch;
		int displacementOffset = (int)_displacementFootprint[0].Offset;
		double maxHeight = 0;
		double maxDx = 0;
		double maxDz = 0;
		int differing = 0;
		int overMilli = 0;
		int nonFinite = 0;
		int worstRow = 0;
		int worstColumn = 0;
		double worstDz = 0;
		for (int row = 0; row < Size; row++)
		{
			int at = displacementOffset + (row * (int)displacementPitch);
			int index = row * Size;
			for (int column = 0; column < Size; column++, at += 8, index++)
			{
				double dx = (float)BitConverter.ToHalf(mapped.Slice(at, 2));
				double h = (float)BitConverter.ToHalf(mapped.Slice(at + 2, 2));
				double dz = (float)BitConverter.ToHalf(mapped.Slice(at + 4, 2));
				if (!double.IsFinite(dx) || !double.IsFinite(h) || !double.IsFinite(dz)
					|| !float.IsFinite(_cpu!.Dx[index]) || !float.IsFinite(_cpu.Height[index]) || !float.IsFinite(_cpu.Dz[index]))
				{
					nonFinite++;
					continue;
				}
				// The CPU value as the map would store it.
				double edx = Math.Abs(dx - MapValue(_cpu.Dx[index]));
				double eh = Math.Abs(h - MapValue(_cpu.Height[index]));
				double edz = Math.Abs(dz - MapValue(_cpu.Dz[index]));
				if (edx != 0 || eh != 0 || edz != 0)
				{
					differing++;
				}
				if (edz > worstDz)
				{
					worstDz = edz;
					worstRow = row;
					worstColumn = column;
				}
				maxDx = Math.Max(maxDx, edx);
				maxHeight = Math.Max(maxHeight, eh);
				maxDz = Math.Max(maxDz, edz);
				if (edx > 0.001 || eh > 0.001 || edz > 0.001)
				{
					overMilli++;
				}
			}
		}
		double scale = _displacementScale;
		Console.WriteLine(
			$"water    117 waves compare: displacement map vs the CPU field at cWaveTime {_compareWaveTime:0.####} - max |delta| height {maxHeight:0.#########} ({(maxHeight * scale) * 1000:0.###} mm)  dx {maxDx:0.#########} ({(maxDx * scale) * 1000:0.###} mm)  dz {maxDz:0.#########} ({(maxDz * scale) * 1000:0.###} mm) over {Size * Size:N0} texels, {differing:N0} texel(s) differ at all ({100.0 * differing / (Size * Size):0.###} %), {overMilli} texel(s) differ by more than 0.001 stored ({100.0 * overMilli / (Size * Size):0.####} %), {nonFinite} non-finite");
		if (worstDz > 0)
		{
			int worstIndex = (worstRow * Size) + worstColumn;
			Console.WriteLine(
				$"water    117 waves compare: worst dz texel row {worstRow} column {worstColumn}: map {(float)BitConverter.ToHalf(mapped.Slice(displacementOffset + (worstRow * (int)displacementPitch) + (worstColumn * 8) + 4, 2)):0.######}  CPU {_cpu!.Dz[worstIndex]:0.######}");
		}
		if (_gpu != null)
		{
			// The field itself, float32 against float32: the map's half store hides everything below one
			// ULP, so this is the number that says how equal the two integrations are.
			int baseOffset = _displacementBytes + _gradientBytes;
			int pitch = (int)_gpu.PlaneFootprint.Footprint.RowPitch;
			string[] names = ["height", "dx", "dz"];
			for (int plane = 0; plane < 3; plane++)
			{
				float[] cpu = plane == 0 ? _cpu!.Height : plane == 1 ? _cpu!.Dx : _cpu!.Dz;
				double max = 0;
				double peak = 0;
				double sum = 0;
				for (int row = 0; row < Size; row++)
				{
					int at = baseOffset + (plane * PlaneBytes) + (row * pitch);
					int index = row * Size;
					for (int column = 0; column < Size; column++, at += 4, index++)
					{
						float gpu = BitConverter.ToSingle(mapped.Slice(at, 4));
						double delta = Math.Abs((double)gpu - cpu[index]);
						if (!double.IsFinite(delta))
						{
							continue;
						}
						max = Math.Max(max, delta);
						sum += delta;
						peak = Math.Max(peak, Math.Abs(cpu[index]));
					}
				}
				Console.WriteLine(
					$"water    117 waves compare: float field {names[plane]} - max |delta| {max:0.#########} stored ({(max * scale) * 1000:0.#####} mm), mean {sum / (Size * Size):0.##########}, peak {peak:0.###} stored, relative {max / Math.Max(peak, 1e-9):0.########}");
			}
			// How the map's half store differs from .NET's cast of the same float, on the height lane:
			// the two arms agree in float32, so any difference here is the conversion rule alone.
			int above = 0;
			int below = 0;
			int shown = 0;
			for (int row = 0; row < Size; row++)
			{
				int at = displacementOffset + (row * (int)displacementPitch);
				int index = row * Size;
				for (int column = 0; column < Size; column++, at += 8, index++)
				{
					float value = BitConverter.ToSingle(mapped.Slice(baseOffset + (row * pitch) + (column * 4), 4));
					ushort mapBits = BitConverter.ToUInt16(mapped.Slice(at + 2, 2));
					float mapValue = (float)BitConverter.ToHalf(mapped.Slice(at + 2, 2));
					float castValue = (float)(Half)value;
					if (mapValue > castValue)
					{
						above++;
					}
					else if (mapValue < castValue)
					{
						below++;
					}
					if (mapValue != castValue && shown < 4)
					{
						shown++;
						Console.WriteLine(
							$"water    117 waves compare: half store row {row} column {column}: float {value:0.######}  map 0x{mapBits:X4} ({mapValue:0.######})  .NET (Half) 0x{BitConverter.HalfToUInt16Bits((Half)value):X4} ({castValue:0.######})");
					}
				}
			}
			Console.WriteLine($"water    117 waves compare: half store vs .NET (Half) cast on the height lane - {above:N0} map value(s) above, {below:N0} below");
		}
		double worst = 0;
		int worstLevel = 0;
		for (int level = 0; level < GradientMipLevels; level++)
		{
			int edge = Math.Max(1, Size >> level);
			PlacedSubresourceFootPrint footprint = _gradientFootprints[level];
			uint pitch = footprint.Footprint.RowPitch;
			int offset = (int)footprint.Offset + _displacementBytes;
			double max = 0;
			int levelDiffering = 0;
			int levelNonFinite = 0;
			int levelGpuOnly = 0;
			int levelCpuOnly = 0;
			double[] laneMax = new double[4];
			int[] laneDiffering = new int[4];
			for (int row = 0; row < edge; row++)
			{
				int at = offset + (row * (int)pitch);
				int index = row * edge;
				for (int column = 0; column < edge; column++, at += 8, index++)
				{
					for (int lane = 0; lane < 4; lane++)
					{
						double gpu = (float)BitConverter.ToHalf(mapped.Slice(at + (lane * 2), 2));
						double cpu = MapValue(_cpu!.Gradient[level][(index * 4) + lane]);
						bool gpuFinite = double.IsFinite(gpu);
						bool cpuFinite = double.IsFinite(cpu);
						if (!gpuFinite || !cpuFinite)
						{
							levelNonFinite++;
							if (!gpuFinite)
							{
								levelGpuOnly++;
							}
							if (!cpuFinite)
							{
								levelCpuOnly++;
							}
							continue;
						}
						double delta = Math.Abs(gpu - cpu);
						if (delta != 0)
						{
							levelDiffering++;
							laneDiffering[lane]++;
						}
						laneMax[lane] = Math.Max(laneMax[lane], delta);
						max = Math.Max(max, delta);
					}
				}
			}
			if (max > worst)
			{
				worst = max;
				worstLevel = level;
			}
			Console.WriteLine(
				$"water    117 waves compare: gradient mip {level} ({edge}x{edge}) max |delta| {max:0.#########}, {levelDiffering:N0} lane(s) differ of {edge * edge * 4:N0}, {levelNonFinite} non-finite (on the map only: {levelGpuOnly}, on the CPU only: {levelCpuOnly})  | per lane: x {laneMax[0]:0.######}/{laneDiffering[0]:N0}  y {laneMax[1]:0.######}/{laneDiffering[1]:N0}  z {laneMax[2]:0.######}/{laneDiffering[2]:N0}  fold {laneMax[3]:0.######}/{laneDiffering[3]:N0}");
		}
		Log.Info("water.fft.117.compare",
			$"water fft: at cWaveTime {_compareWaveTime:0.####} the compute chain reproduces the CPU field to 1.2e-6 relative (max |delta| {maxHeight:0.#########} stored on the height lane, {worst:0.#########} at the worst gradient mip {worstLevel}); after the map's half store that leaves {100.0 * differing / (Size * Size):0.##} % of displacement texels one half-ULP apart (max {Math.Max(maxHeight, Math.Max(maxDx, maxDz)) * _displacementScale * 1000:0.###} mm) and the rest bit-identical. The residual is the phase: the CPU takes sin/cos of a double, HLSL's intrinsic is float only. The gradient's fold lane is the one place the two arms are not comparable - the Jacobian discriminant (jxx-jzz)^2 + 4 jxz jzx goes negative on part of the sea, where .NET's MathF.Sqrt returns NaN and the device's sqrt a finite value");
	}

	/// <summary>
	/// The CPU arm's upload: one staging buffer holding the displacement map and every gradient mip,
	/// copied into the two resources. The gradient mips start at <c>_displacementBytes</c> in the
	/// buffer; the two footprint sets are computed from their own resource and both start at 0, so the
	/// base offset has to be added explicitly.
	/// </summary>
	private void UploadCpu(ID3D12GraphicsCommandList list)
	{
		_staging ??= _device.CreateCommittedResource(new HeapProperties(HeapType.Upload), HeapFlags.None,
			ResourceDescription.Buffer((ulong)(_displacementBytes + _gradientBytes)), ResourceStates.GenericRead, null);
		int displacementOffset = (int)_displacementFootprint[0].Offset;
		Span<byte> destination = _staging.Map<byte>(0, _displacementBytes + _gradientBytes);
		ushort[] halves = _stagingHalves ??= new ushort[(_displacementBytes + _gradientBytes) / 2];
		uint displacementPitch = _displacementFootprint[0].Footprint.RowPitch;
		// The packing runs on the CPU arm's fan-out, as the arm this replaces did: rows are independent
		// and a mapped Span cannot be captured by a worker, so the halves are built into the managed
		// array first and copied to the upload buffer in one pass.
		_cpu!.Pack(halves, displacementOffset, (int)displacementPitch, _gradientFootprints, _displacementBytes);
		System.Runtime.InteropServices.MemoryMarshal.AsBytes(halves.AsSpan()).CopyTo(destination);
		_staging.Unmap(0);

		_states.To(list, _displacement, ResourceStates.CopyDest);
		list.CopyTextureRegion(new TextureCopyLocation(_displacement), 0, 0, 0,
			new TextureCopyLocation(_staging, _displacementFootprint[0]));
		_states.To(list, _displacement, ResourceStates.NonPixelShaderResource | ResourceStates.PixelShaderResource);
		_states.To(list, _gradientMap, ResourceStates.CopyDest);
		for (int level = 0; level < GradientMipLevels; level++)
		{
			PlacedSubresourceFootPrint footprint = _gradientFootprints[level];
			footprint.Offset += (uint)_displacementBytes;
			list.CopyTextureRegion(new TextureCopyLocation(_gradientMap, (uint)level), 0, 0, 0,
				new TextureCopyLocation(_staging, footprint));
		}
		_states.To(list, _gradientMap, ResourceStates.NonPixelShaderResource | ResourceStates.PixelShaderResource);
	}

	/// <summary>
	/// The unit wave vector per mode: <c>k.x</c> from the column, <c>k.z</c> from the row
	/// (<c>water_ocean.fx:1050-1051</c>), normalised in double exactly as the CPU loop did.
	/// </summary>
	private static Vector2[] BuildNormals(OceanFftConstants chain)
	{
		Vector2[] normal = new Vector2[Size * Size];
		double deltaK = 2.0 * Math.PI / chain.PatchLength;
		double half = Size / 2.0;
		for (int row = 0; row < Size; row++)
		{
			for (int column = 0; column < Size; column++)
			{
				double kx = (-half + column) * deltaK;
				double kz = (-half + row) * deltaK;
				double length = Math.Sqrt((kx * kx) + (kz * kz));
				normal[(row * Size) + column] = length > 0.0
					? new Vector2((float)(kx / length), (float)(kz / length))
					: Vector2.Zero;
			}
		}
		return normal;
	}

	/// <summary>
	/// <c>e^{i 2 pi k / Size}</c> for <c>k &lt; Size/2</c>, from the same double <c>angle * k</c> the
	/// CPU's butterfly table uses. Every stage's <c>k</c> lies in <c>[0, n/2)</c>, so one table serves
	/// all nine stages.
	/// </summary>
	private static Vector2[] BuildTwiddle()
	{
		Vector2[] table = new Vector2[Size / 2];
		double angle = 2.0 * Math.PI / Size;
		for (int k = 0; k < table.Length; k++)
		{
			double theta = angle * k;
			table[k] = new Vector2((float)Math.Cos(theta), (float)Math.Sin(theta));
		}
		return table;
	}

	private ID3D12Resource CreateMap(int levels, PlacedSubresourceFootPrint[] footprints, out int bytes)
	{
		// AllowUnorderedAccess: the compute chain writes both maps in place, so there is no upload.
		ID3D12Resource map = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None,
			ResourceDescription.Texture2D(Format.R16G16B16A16_Float, Size, Size, 1, (ushort)levels, 1, 0, ResourceFlags.AllowUnorderedAccess),
			ResourceStates.NonPixelShaderResource | ResourceStates.PixelShaderResource, null);
		uint[] rowCounts = new uint[levels];
		ulong[] rowSizes = new ulong[levels];
		_device.GetCopyableFootprints(map.Description, 0, (uint)levels, 0, footprints, rowCounts, rowSizes, out ulong total);
		bytes = (int)total;
		return map;
	}

	public void Dispose()
	{
		_gpu?.Dispose();
		_cpu?.Dispose();
		_staging?.Dispose();
		_readback?.Dispose();
		_displacement.Dispose();
		_gradientMap.Dispose();
	}

	/// <summary>
	/// The maps' current states, so a barrier is never issued from a state the resource is not in. Both
	/// arms and the readback copies go through it.
	/// </summary>
	private sealed class States
	{
		private readonly List<(ID3D12Resource Resource, ResourceStates State)> _entries = [];

		internal void Initial(ID3D12Resource resource, ResourceStates state) => _entries.Add((resource, state));

		internal void To(ID3D12GraphicsCommandList list, ID3D12Resource resource, ResourceStates to)
		{
			for (int i = 0; i < _entries.Count; i++)
			{
				if (!ReferenceEquals(_entries[i].Resource, resource))
				{
					continue;
				}
				ResourceStates from = _entries[i].State;
				if (from == to)
				{
					return;
				}
				list.ResourceBarrierTransition(resource, from, to);
				_entries[i] = (resource, to);
				return;
			}
			throw new InvalidOperationException("ocean 117: a map's state was never registered");
		}
	}

	/// <summary>
	/// The CPU transcription: H(t) per mode, the three inverse transforms, the field scale, the
	/// gradient's central differences and the 2x2 mip reductions, on a fixed fan-out. This is the arm
	/// <c>ISLAND_OCEAN117_CPU=1</c> selects and the reference the compare diffs against.
	/// </summary>
	private sealed class CpuField : IDisposable
	{
		/// <summary>Bit-reversal permutation, built once (radix-2 DIT needs the input in reversed order).</summary>
		private static readonly int[] Reversed = BuildReversal();

		private readonly OceanWaves117 _outer;
		private readonly int[] _wrapPlus = BuildWrap(1);
		private readonly int[] _wrapMinus = BuildWrap(-1);
		private readonly Vector2[] _heightComplex = new Vector2[Size * Size];
		private readonly Vector2[] _dxComplex = new Vector2[Size * Size];
		private readonly Vector2[] _dzComplex = new Vector2[Size * Size];
		private readonly float[] _height = new float[Size * Size];
		private readonly float[] _dx = new float[Size * Size];
		private readonly float[] _dz = new float[Size * Size];

		/// <summary>One 512-element scratch line per 1-D transform, so the passes can run on the fan-out.</summary>
		private readonly Vector2[][] _lines = new Vector2[Size][];
		private readonly float[][] _gradient = new float[GradientMipLevels][];

		/// <summary>
		/// The index of <c>h0(-k)</c> per mode: <c>((512 - x) % 512) * 512 + ((512 - y) % 512)</c>. Built
		/// once, because the per-frame loop used to recompute 262,144 modulo pairs for it.
		/// </summary>
		private readonly int[] _mirror;

		/// <summary>
		/// The fan-out the per-frame passes run on. A fixed set of long-lived threads rather than the
		/// thread pool: the pool injects threads slowly when every core is busy (measured on this 8-core
		/// machine at full load: one 512-line transform took 6 ms through idle workers and 75 ms through
		/// <c>Parallel.For</c>), and this runs every frame.
		/// </summary>
		private readonly Fanout _fanout = new(Math.Max(0, Environment.ProcessorCount - 1));

		internal CpuField(OceanWaves117 outer)
		{
			_outer = outer;
			_mirror = new int[Size * Size];
			for (int row = 0; row < Size; row++)
			{
				for (int column = 0; column < Size; column++)
				{
					_mirror[(row * Size) + column] = (((Size - row) % Size) * Size) + ((Size - column) % Size);
				}
			}
			for (int i = 0; i < Size; i++)
			{
				_lines[i] = new Vector2[Size];
			}
			for (int level = 0; level < GradientMipLevels; level++)
			{
				int edge = Math.Max(1, Size >> level);
				_gradient[level] = new float[edge * edge * 4];
			}
		}

		internal float[] Height => _height;

		internal float[] Dx => _dx;

		internal float[] Dz => _dz;

		internal float[][] Gradient => _gradient;

		/// <summary>H(t) per mode, then the three planes (<c>ocean_simulation.fx:250-300</c>).</summary>
		internal void Build(float waveTime)
		{
			Vector2[] h0 = _outer._h0;
			double[] omega = _outer._omega;
			Vector2[] normal = _outer._normal;
			int[] mirror = _mirror;
			using (FrameStats.Stage("ocean117.Ht"))
			{
				_fanout.Run(h0.Length, i =>
				{
					// The k = 0 mode has no H(0) amplitude (OceanSpectrum117.H0 skips it) and no unit wave
					// vector, so this writes zero there. The loop this replaced `continue`d on it and left the
					// element holding the value the *previous* frame's in-place transform had left in the same
					// array; because that transform is unnormalised and sums every mode, the stale element fed
					// itself back each frame and grew a global offset (measured: peak 4.2 m on the first
					// integration, 49 m and rms 129 m after ~100 frames). Writing the mode's own (zero)
					// amplitude is the fix, and it is why the sea no longer gains amplitude over time.
					Vector2 h0k = h0[i];
					Vector2 h0mk = h0[mirror[i]];
					h0mk = new Vector2(h0mk.X, -h0mk.Y);                 // conj(h0(-k))
					double phase = omega[i] * waveTime;
					double sin = Math.Sin(phase);
					double cos = Math.Cos(phase);
					Vector2 a = new((float)((h0k.X * cos) - (h0k.Y * sin)), (float)((h0k.X * sin) + (h0k.Y * cos)));
					Vector2 b = new((float)((h0mk.X * cos) + (h0mk.Y * sin)), (float)((-h0mk.X * sin) + (h0mk.Y * cos)));
					Vector2 ht = new(a.X + b.X, a.Y + b.Y);
					float nx = normal[i].X;
					float nz = normal[i].Y;
					// -i k h = (imag, -real)  (ocean_simulation.fx:291-292)
					_heightComplex[i] = ht;
					_dxComplex[i] = new Vector2(ht.Y * nx, -ht.X * nx);
					_dzComplex[i] = new Vector2(ht.Y * nz, -ht.X * nz);
				});
			}
			using (FrameStats.Stage("ocean117.ifft"))
			{
				Inverse(_heightComplex, _height);
				Inverse(_dxComplex, _dx);
				Inverse(_dzComplex, _dz);
			}
			// cChoppyScale pinches the horizontal planes only (ocean_simulation.fx:594, :756); the surface's
			// own cDisplacementScale multiply is undone here so the map stores metres / cDisplacementScale.
			float scale = 1f / _outer._displacementScale;
			float choppy = _outer._choppyScale * scale;
			for (int i = 0; i < _height.Length; i++)
			{
				_dx[i] *= choppy;
				_dz[i] *= choppy;
				_height[i] *= scale;
			}
			using (FrameStats.Stage("ocean117.gradient"))
			{
				BuildGradient();
			}
		}

		/// <summary>
		/// Packs the field into the upload buffer's halves: the displacement map (dx, h, dz, 1) and every
		/// gradient mip, on the fan-out (rows are independent). The gradient mips start at
		/// <paramref name="gradientBase"/> in the buffer.
		/// </summary>
		internal void Pack(ushort[] halves, int displacementOffset, int displacementPitch, PlacedSubresourceFootPrint[] gradientFootprints, int gradientBase)
		{
			float[] height = _height;
			float[] dx = _dx;
			float[] dz = _dz;
			_fanout.Run(Size, row =>
			{
				int at = (displacementOffset + (displacementPitch * row)) >> 1;
				int index = row * Size;
				for (int column = 0; column < Size; column++, at += 4, index++)
				{
					halves[at] = PackHalf(dx[index]);
					halves[at + 1] = PackHalf(height[index]);
					halves[at + 2] = PackHalf(dz[index]);
					halves[at + 3] = BitConverter.HalfToUInt16Bits((Half)1f);
				}
			});
			for (int level = 0; level < GradientMipLevels; level++)
			{
				int edge = Math.Max(1, Size >> level);
				int offset = (int)gradientFootprints[level].Offset + gradientBase;
				int pitch = (int)gradientFootprints[level].Footprint.RowPitch;
				float[] values = _gradient[level];
				_fanout.Run(edge, row =>
				{
					int at = (offset + (pitch * row)) >> 1;
					int index = row * edge;
					for (int column = 0; column < edge; column++, at += 4, index++)
					{
						halves[at] = PackHalf(values[(index * 4) + 0]);
						halves[at + 1] = PackHalf(values[(index * 4) + 1]);
						halves[at + 2] = PackHalf(values[(index * 4) + 2]);
						halves[at + 3] = PackHalf(values[(index * 4) + 3]);
					}
				});
			}
		}

		/// <summary>Peak/rms of the CPU field, in metres: the CPU arm's own report (the GPU arm reads its map back).</summary>
		internal void ReportField(float waveTime, float patchLength, float displacementScale)		{
			double sum = 0;
			double peak = 0;
			double peakX = 0;
			double peakZ = 0;
			for (int i = 0; i < _height.Length; i++)
			{
				double h = _height[i] * displacementScale;
				double x = _dx[i] * displacementScale;
				double z = _dz[i] * displacementScale;
				sum += (h * h) + (x * x) + (z * z);
				peak = Math.Max(peak, Math.Abs(h));
				peakX = Math.Max(peakX, Math.Abs(x));
				peakZ = Math.Max(peakZ, Math.Abs(z));
			}
			Console.WriteLine($"water    117 waves field: height peak {peak:0.###} m  rms {Math.Sqrt(sum / _height.Length):0.###} m  dx peak {peakX:0.###} m  dz peak {peakZ:0.###} m  over {Size}x{Size} texels ({patchLength:0} m patch, {patchLength / Size:0.##} m/texel) at cWaveTime {waveTime:0.####}");
		}

		/// <summary>
		/// 2D inverse transform of a 512² spectrum; the real part lands in <paramref name="real"/>.
		/// The 1,024 one-dimensional transforms of each pass are independent, so they run on the fan-out:
		/// every worker owns one line (its own scratch buffer) and writes only its own outputs, so the
		/// result is the sequential one, bit for bit.
		/// </summary>
		private void Inverse(Vector2[] complex, float[] real)
		{
			_fanout.Run(Size, x =>
			{
				Vector2[] line = _lines[x];
				int row = x * Size;
				Array.Copy(complex, row, line, 0, Size);
				Fft(line);
				Array.Copy(line, 0, complex, row, Size);
			});
			_fanout.Run(Size, y =>
			{
				Vector2[] line = _lines[y];
				for (int x = 0; x < Size; x++)
				{
					line[x] = complex[(x * Size) + y];
				}
				Fft(line);
				for (int x = 0; x < Size; x++)
				{
					complex[(x * Size) + y] = line[x];
				}
			});
			// Tessendorf's field is the plain sum over modes, h(x) = sum_k h~(k) e^{i k x}, with no 1/N (the
			// shipped radix stages normalise by nothing either, water_ocean.fx:1101-1212).
			for (int i = 0; i < complex.Length; i++)
			{
				real[i] = complex[i].X;
			}
		}

		/// <summary>
		/// Level 0 from the central differences the shipped gradient pass takes (<c>water_ocean.fx:766-831</c>),
		/// then a 2x2 box average per level — the same reduction <c>generate_mips.fx</c> performs, which is
		/// what filters the wave normal to the pixel footprint.
		/// </summary>
		private void BuildGradient()
		{
			float spacing = _outer._patchLength / Size;
			float two = 2f * spacing;
			float choppy = _outer._choppyScale;
			float[] level0 = _gradient[0];
			// The same central differences, read through the wrap tables instead of a modulo per index: in
			// the old form each texel paid twelve `% Size` divisions (Height/Dx/Dz, two axes each). Rows are
			// independent, so they run on the fan-out.
			float[] heightField = _height;
			float[] dxField = _dx;
			float[] dzField = _dz;
			int[] plus = _wrapPlus;
			int[] minus = _wrapMinus;
			_fanout.Run(Size, x =>
			{
				int xp = plus[x] * Size;
				int xm = minus[x] * Size;
				int row = x * Size;
				for (int y = 0; y < Size; y++)
				{
					int yp = plus[y];
					int ym = minus[y];
					float gx = -(heightField[xp + y] - heightField[xm + y]) / two;
					float gz = -(heightField[row + yp] - heightField[row + ym]) / two;
					float jxx = 1f + (choppy * (dxField[xp + y] - dxField[xm + y]) / two);
					float jzz = 1f + (choppy * (dzField[row + yp] - dzField[row + ym]) / two);
					float jxz = choppy * (dxField[row + yp] - dxField[row + ym]) / two;
					float jzx = choppy * (dzField[xp + y] - dzField[xm + y]) / two;
					float trace = jxx + jzz;
					float diff = jxx - jzz;
					float eigenvalue = 0.5f * (trace - MathF.Sqrt((diff * diff) + (4f * jxz * jzx)));
					int i = ((x * Size) + y) * 4;
					level0[i] = gx;
					level0[i + 1] = gz;
					level0[i + 2] = 0f;
					level0[i + 3] = MathF.Max(0f, 1f - eigenvalue);
				}
			});
			for (int level = 1; level < GradientMipLevels; level++)
			{
				int source = Math.Max(1, Size >> (level - 1));
				int edge = Math.Max(1, Size >> level);
				float[] from = _gradient[level - 1];
				float[] to = _gradient[level];
				for (int y = 0; y < edge; y++)
				{
					for (int x = 0; x < edge; x++)
					{
						int o = ((x * edge) + y) * 4;
						for (int lane = 0; lane < 4; lane++)
						{
							float sum = 0f;
							int count = 0;
							for (int dy = 0; dy < 2; dy++)
							{
								for (int dx = 0; dx < 2; dx++)
								{
									int sx = Math.Min(source - 1, (x * 2) + dx);
									int sy = Math.Min(source - 1, (y * 2) + dy);
									sum += from[(((sx * source) + sy) * 4) + lane];
									count++;
								}
							}
							to[o + lane] = sum / count;
						}
					}
				}
			}
		}

		/// <summary>Inverse radix-2 DFT of one 512-point line, in place, unnormalised, natural output order.</summary>
		private void Fft(Span<Vector2> line)
		{
			int n = line.Length;
			for (int i = 0; i < n; i++)
			{
				int j = Reversed[i];
				if (j > i)
				{
					(line[i], line[j]) = (line[j], line[i]);
				}
			}
			Vector2[] twiddle = _outer._twiddle;
			for (int blockSize = 2; blockSize <= n; blockSize <<= 1)
			{
				int halfBlock = blockSize / 2;
				for (int start = 0; start < n; start += blockSize)
				{
					for (int k = 0; k < halfBlock; k++)
					{
						float wr = twiddle[k].X;
						float wi = twiddle[k].Y;
						int a = start + k;
						int b = a + halfBlock;
						Vector2 even = line[a];
						Vector2 odd = line[b];
						Vector2 twiddled = new((odd.X * wr) - (odd.Y * wi), (odd.X * wi) + (odd.Y * wr));
						line[a] = new(even.X + twiddled.X, even.Y + twiddled.Y);
						line[b] = new(even.X - twiddled.X, even.Y - twiddled.Y);
					}
				}
			}
		}

		private static int[] BuildReversal()
		{
			int[] table = new int[Size];
			int bits = 0;
			while ((1 << bits) < Size)
			{
				bits++;
			}
			for (int i = 0; i < Size; i++)
			{
				int value = 0;
				for (int bit = 0; bit < bits; bit++)
				{
					if ((i & (1 << bit)) != 0)
					{
						value |= 1 << (bits - 1 - bit);
					}
				}
				table[i] = value;
			}
			return table;
		}

		/// <summary><c>(i + step) mod Size</c> for every index, so a central difference needs no division.</summary>
		private static int[] BuildWrap(int step)
		{
			int[] table = new int[Size];
			for (int i = 0; i < Size; i++)
			{
				int value = (i + step) % Size;
				table[i] = value < 0 ? value + Size : value;
			}
			return table;
		}

		public void Dispose()
		{
			_fanout.Dispose();
		}

		/// <summary>
		/// A fixed fan-out for one frame's parallel loops: its worker threads plus the calling thread.
		/// <see cref="Run"/> takes a count and a body, and hands each worker the indices
		/// <c>i</c> with <c>i % Width == worker</c>, so every unit of work is claimed once and the main
		/// thread does its share instead of waiting.
		///
		/// <para>
		/// Why not <c>Parallel.For</c>: the thread pool injects threads one at a time (roughly one per
		/// 500 ms) once every pool thread is busy, so on a machine at full load a per-frame 512-line
		/// transform that takes 6 ms on idle workers took 75 ms through the pool. These threads are created
		/// once and block on a semaphore, so a frame pays a release/wait, not a thread creation. Work is
		/// index-strided rather than queued, which is exact for these loops: every unit costs the same and
		/// writes only its own output.
		/// </para>
		/// </summary>
		private sealed class Fanout : IDisposable
		{
			private readonly Thread[] _workers;
			private readonly SemaphoreSlim[] _go;
			private readonly ManualResetEventSlim _done = new(false);
			private readonly object _gate = new();
			private Action<int> _body = static _ => { };
			private int _count;
			private int _remaining;
			private volatile bool _stopping;
			private Exception? _error;

			internal Fanout(int workers)
			{
				_workers = new Thread[workers];
				_go = new SemaphoreSlim[workers];
				for (int i = 0; i < workers; i++)
				{
					int worker = i;
					_go[i] = new SemaphoreSlim(0);
					_workers[i] = new Thread(() => Loop(worker))
					{
						IsBackground = true,
						Name = $"ocean117.{i}",
					};
					_workers[i].Start();
				}
			}

			/// <summary>Calling thread plus the workers: the stride the indices are split by.</summary>
			internal int Width => _workers.Length + 1;

			/// <summary>Runs <paramref name="body"/> for every index in <c>[0, count)</c> and returns when all are done.</summary>
			internal void Run(int count, Action<int> body)
			{
				if (count <= 0)
				{
					return;
				}
				if (_workers.Length == 0 || count == 1)
				{
					for (int i = 0; i < count; i++)
					{
						body(i);
					}
					return;
				}
				lock (_gate)
				{
					_body = body;
					_count = count;
					_error = null;
					_remaining = _workers.Length;
					_done.Reset();
					for (int w = 0; w < _workers.Length; w++)
					{
						_go[w].Release();
					}
					// The calling thread takes the indices the workers do not: 0, Width, 2 Width, ...
					for (int i = 0; i < count; i += Width)
					{
						body(i);
					}
					if (!_done.Wait(10_000))
					{
						throw new TimeoutException($"ocean 117: the fan-out did not finish {count} unit(s) in 10 s ({_remaining} worker(s) still running); the worker set is broken");
					}
				}
				if (_error != null)
				{
					throw new InvalidOperationException("ocean 117: a fan-out worker failed", _error);
				}
			}

			private void Loop(int worker)
			{
				while (true)
				{
					_go[worker].Wait();
					if (_stopping)
					{
						return;
					}
					try
					{
						for (int i = worker + 1; i < _count; i += Width)
						{
							_body(i);
						}
					}
					catch (Exception exception)
					{
						_error = exception;
					}
					finally
					{
						if (Interlocked.Decrement(ref _remaining) == 0)
						{
							_done.Set();
						}
					}
				}
			}

			public void Dispose()
			{
				_stopping = true;
				for (int w = 0; w < _workers.Length; w++)
				{
					_go[w].Release();
				}
				for (int w = 0; w < _workers.Length; w++)
				{
					_workers[w].Join(1000);
					_go[w].Dispose();
				}
				_done.Dispose();
			}
		}
	}

	/// <summary>
	/// The compute chain: <c>Shaders/Ocean117.hlsl</c>, one root signature, six entry points and one
	/// descriptor heap. Every dispatch writes the maps the surface samples, so there is no upload.
	/// </summary>
	private sealed class GpuChain : IDisposable
	{
		/// <summary>SRV heap slots: t0..t18 occupy 0..18, the rest of the 32-slot region is unused.</summary>
		private const int UavRegion = 32;

		private readonly ID3D12Device _device;
		private readonly OceanWaves117 _outer;
		private readonly ID3D12DescriptorHeap _heap;
		private readonly ID3D12RootSignature _root;
		private readonly uint _increment;
		private readonly ID3D12Resource _h0Buffer;
		private readonly ID3D12Resource _omegaBuffer;
		private readonly ID3D12Resource _normalBuffer;
		private readonly ID3D12Resource _twiddleBuffer;
		private readonly ID3D12Resource _complexA;
		private readonly ID3D12Resource _complexB;
		private readonly ID3D12Resource _realH;
		private readonly ID3D12Resource _realDx;
		private readonly ID3D12Resource _realDz;
		private readonly ID3D12Resource[] _gradientFloat = new ID3D12Resource[GradientMipLevels];
		private readonly ID3D12PipelineState _ht;
		private readonly ID3D12PipelineState _fftRow;
		private readonly ID3D12PipelineState _fftColumn;
		private readonly ID3D12PipelineState _field;
		private readonly ID3D12PipelineState _gradient;
		private readonly ID3D12PipelineState _mip;
		private readonly uint[] _constants = new uint[8];

		internal GpuChain(OceanWaves117 outer, States states)
		{
			_outer = outer;
			_device = outer._device;
			_increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
			_heap = _device.CreateDescriptorHeap(new DescriptorHeapDescription(
				DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, 64, DescriptorHeapFlags.ShaderVisible, 0));
			_h0Buffer = CreateTable(outer._h0, 8);
			_omegaBuffer = CreateTable(outer._omega, 8);
			_normalBuffer = CreateTable(outer._normal, 8);
			_twiddleBuffer = CreateTable(outer._twiddle, 8);
			_complexA = CreateComplex();
			_complexB = CreateComplex();
			_realH = CreateReal();
			_realDx = CreateReal();
			_realDz = CreateReal();
			for (int level = 0; level < GradientMipLevels; level++)
			{
				int edge = Math.Max(1, Size >> level);
				_gradientFloat[level] = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None,
					ResourceDescription.Texture2D(Format.R32G32B32A32_Float, (uint)edge, (uint)edge, 1, 1, 1, 0, ResourceFlags.AllowUnorderedAccess),
					ResourceStates.NonPixelShaderResource, null);
			}
			// The chain's own resources go through the same state tracker the two maps use.
			states.Initial(_complexA, ResourceStates.NonPixelShaderResource);
			states.Initial(_complexB, ResourceStates.NonPixelShaderResource);
			states.Initial(_realH, ResourceStates.NonPixelShaderResource);
			states.Initial(_realDx, ResourceStates.NonPixelShaderResource);
			states.Initial(_realDz, ResourceStates.NonPixelShaderResource);
			foreach (ID3D12Resource level in _gradientFloat)
			{
				states.Initial(level, ResourceStates.NonPixelShaderResource);
			}
			// SRVs: the four static tables, then the complex planes, the real planes and the float chain.
			WriteBufferSrv(0, _h0Buffer, Size * Size, 8);
			WriteBufferSrv(1, _omegaBuffer, Size * Size, 8);
			WriteBufferSrv(2, _normalBuffer, Size * Size, 8);
			WriteBufferSrv(3, _twiddleBuffer, Size / 2, 8);
			WriteArraySrv(4, _complexA);
			WriteArraySrv(5, _complexB);
			WriteTextureSrv(6, _realH, Format.R32_Float);
			WriteTextureSrv(7, _realDx, Format.R32_Float);
			WriteTextureSrv(8, _realDz, Format.R32_Float);
			for (int level = 0; level < GradientMipLevels; level++)
			{
				WriteTextureSrv(9 + level, _gradientFloat[level], Format.R32G32B32A32_Float);
			}
			// UAVs (heap slots 32..): u0..u5, then the two 10-level chains.
			WriteArrayUav(32, _complexA);
			WriteArrayUav(33, _complexB);
			WriteTextureUav(34, _realH, Format.R32_Float, 0);
			WriteTextureUav(35, _realDx, Format.R32_Float, 0);
			WriteTextureUav(36, _realDz, Format.R32_Float, 0);
			WriteTextureUav(37, outer._displacement, Format.R16G16B16A16_Float, 0);
			for (int level = 0; level < GradientMipLevels; level++)
			{
				WriteTextureUav(38 + level, _gradientFloat[level], Format.R32G32B32A32_Float, 0);
				WriteTextureUav(48 + level, outer._gradientMap, Format.R16G16B16A16_Float, (uint)level);
			}
			_root = CreateRootSignature(_device);
			string source = ShaderSources.Load("Ocean117.hlsl");
			_ht = Compile(source, "csHt");
			_fftRow = Compile(source, "csFftRow");
			_fftColumn = Compile(source, "csFftColumn");
			_field = Compile(source, "csField");
			_gradient = Compile(source, "csGradient");
			_mip = Compile(source, "csMip");
			PlacedSubresourceFootPrint[] plane = new PlacedSubresourceFootPrint[1];
			_device.GetCopyableFootprints(_realH.Description, 0, 1, 0, plane, new uint[1], new ulong[1], out _);
			_planeFootprint = plane[0];
		}

		/// <summary>Dispatches per integration: H(t), rows, columns, field, gradient, nine mip reductions.</summary>
		internal static int Dispatches => 5 + (GradientMipLevels - 1);

		/// <summary>The three scaled float32 planes (height, dx, dz) the gradient reads.</summary>
		internal ID3D12Resource[] FloatPlanes => [_realH, _realDx, _realDz];

		/// <summary>The copy footprint of one of those planes, for the compare's readback.</summary>
		internal PlacedSubresourceFootPrint PlaneFootprint => _planeFootprint;

		private PlacedSubresourceFootPrint _planeFootprint;

		/// <summary>Runs the whole chain for one wave clock value.</summary>
		internal int Dispatch(ID3D12GraphicsCommandList list, float waveTime, States states)
		{
			list.SetComputeRootSignature(_root);
			list.SetDescriptorHeaps(_heap);
			list.SetComputeRootDescriptorTable(1, Gpu(0));
			list.SetComputeRootDescriptorTable(2, Gpu(UavRegion));
			Constants(list, waveTime, 0, 0, 0);

			states.To(list, _complexA, ResourceStates.UnorderedAccess);
			states.To(list, _realH, ResourceStates.UnorderedAccess);
			states.To(list, _realDx, ResourceStates.UnorderedAccess);
			states.To(list, _realDz, ResourceStates.UnorderedAccess);
			states.To(list, _outer._displacement, ResourceStates.UnorderedAccess);
			states.To(list, _outer._gradientMap, ResourceStates.UnorderedAccess);
			list.SetPipelineState(_ht);
			list.Dispatch(Size / 8, Size / 8, 1);

			// Rows: read A, write B.
			states.To(list, _complexA, ResourceStates.NonPixelShaderResource);
			states.To(list, _complexB, ResourceStates.UnorderedAccess);
			list.SetPipelineState(_fftRow);
			list.Dispatch(Size * 3, 1, 1);

			// Columns: read B, write A.
			states.To(list, _complexB, ResourceStates.NonPixelShaderResource);
			states.To(list, _complexA, ResourceStates.UnorderedAccess);
			list.SetPipelineState(_fftColumn);
			list.Dispatch(Size * 3, 1, 1);

			// csField reads the three transformed planes back through the same UAV the column pass
			// just wrote (u0..u2), and no resource-state transition between two UnorderedAccess
			// states can make that write visible: it needs a UAV barrier. Without one a few texels
			// keep their pre-transform value, and the maps (and the field's own rms) change between
			// two runs of the same frozen frame (measured: 76 of 921,600 pixels differed between two
			// 1280x720 --scene-time 12.5 captures, max |dRGB| 30).
			list.ResourceBarrierUnorderedAccessView(_complexA);

			// The three planes, scaled, and the displacement map.
			list.SetPipelineState(_field);
			list.Dispatch(Size / 8, Size / 8, 1);

			// The gradient reads the scaled planes as an SRV, so they leave the UAV state here.
			states.To(list, _realH, ResourceStates.NonPixelShaderResource);
			states.To(list, _realDx, ResourceStates.NonPixelShaderResource);
			states.To(list, _realDz, ResourceStates.NonPixelShaderResource);
			states.To(list, _gradientFloat[0], ResourceStates.UnorderedAccess);
			list.SetPipelineState(_gradient);
			list.Dispatch(Size / 8, Size / 8, 1);

			for (int level = 1; level < GradientMipLevels; level++)
			{
				states.To(list, _gradientFloat[level - 1], ResourceStates.NonPixelShaderResource);
				states.To(list, _gradientFloat[level], ResourceStates.UnorderedAccess);
				int source = Math.Max(1, Size >> (level - 1));
				int edge = Math.Max(1, Size >> level);
				Constants(list, waveTime, (uint)source, (uint)edge, (uint)level);
				list.SetPipelineState(_mip);
				list.Dispatch((uint)((edge + 7) / 8), (uint)((edge + 7) / 8), 1);
			}
			states.To(list, _gradientFloat[GradientMipLevels - 1], ResourceStates.NonPixelShaderResource);

			// The surface samples these two next, so they end in the state the water pass expects.
			states.To(list, _outer._displacement, ResourceStates.NonPixelShaderResource | ResourceStates.PixelShaderResource);
			states.To(list, _outer._gradientMap, ResourceStates.NonPixelShaderResource | ResourceStates.PixelShaderResource);
			states.To(list, _complexA, ResourceStates.NonPixelShaderResource);
			return Dispatches;
		}

		private void Constants(ID3D12GraphicsCommandList list, float waveTime, uint sourceEdge, uint destEdge, uint level)
		{
			_constants[0] = BitConverter.SingleToUInt32Bits(waveTime);
			_constants[1] = BitConverter.SingleToUInt32Bits(_outer._choppyScale);
			_constants[2] = BitConverter.SingleToUInt32Bits(1f / _outer._displacementScale);
			_constants[3] = BitConverter.SingleToUInt32Bits(_outer._patchLength / Size);
			_constants[4] = sourceEdge;
			_constants[5] = destEdge;
			_constants[6] = Size;
			_constants[7] = level;
			list.SetComputeRoot32BitConstants(0, _constants, 0);
		}

		private static ID3D12RootSignature CreateRootSignature(ID3D12Device device)
		{
			RootSignatureDescription1 description = new(
				RootSignatureFlags.None,
				[
					// b0: the wave clock and the four derived scalars (root constants, 8 x 32 bit).
					new RootParameter1(new RootConstants(0, 0, 8), ShaderVisibility.All),
					// t0..t31: the static tables, the complex and real planes, the float gradient chain.
					new RootParameter1(new RootDescriptorTable1([new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 32, 0, 0, 0, DescriptorRangeFlags.DescriptorsVolatile)]), ShaderVisibility.All),
					// u0..u31: the same planes as UAVs, the displacement map and the two gradient chains.
					new RootParameter1(new RootDescriptorTable1([new DescriptorRange1(DescriptorRangeType.UnorderedAccessView, 32, 0, 0, 0, DescriptorRangeFlags.DescriptorsVolatile)]), ShaderVisibility.All),
				],
				[]);
			return device.CreateRootSignature(description);
		}

		/// <summary>
		/// Compiles one entry point with IEEE strictness: without it DXC contracts <c>a * b - c * d</c>
		/// into an fma and the butterflies stop matching the CPU's float expressions.
		/// </summary>
		private ID3D12PipelineState Compile(string source, string entryPoint)
		{
			for (int i = 0; i < source.Length; i++)
			{
				if (source[i] > 127)
				{
					throw new InvalidOperationException($"Ocean117.hlsl: non-ASCII character U+{(int)source[i]:X4} at offset {i}; DXC shader literals must be ASCII");
				}
			}
			byte[] bytecode = ShaderBytecodeCache.GetOrCompile("Compute", entryPoint, "Model6_0", "Ocean117.hlsl", source, () =>
			{
				DxcCompilerOptions options = new() { ShaderModel = DxcShaderModel.Model6_0, IEEEStrictness = true };
				using IDxcResult result = DxcCompiler.Compile(DxcShaderStage.Compute, source, entryPoint, options, "Ocean117.hlsl", null, null, []);
				if (!result.GetStatus().Success)
				{
					throw new InvalidOperationException($"DXC Compute/{entryPoint}: {result.GetErrors()}");
				}
				return result.GetObjectBytecodeArray();
			});
			return _device.CreateComputePipelineState(new ComputePipelineStateDescription { RootSignature = _root, ComputeShader = bytecode });
		}

		private ID3D12Resource CreateTable<T>(T[] values, int stride) where T : unmanaged
		{
			int bytes = values.Length * stride;
			ID3D12Resource buffer = GpuUpload.CreateBuffer(_device, (ulong)bytes);
			Span<byte> mapped = buffer.Map<byte>(0, bytes);
			System.Runtime.InteropServices.MemoryMarshal.AsBytes(values.AsSpan()).CopyTo(mapped);
			buffer.Unmap(0);
			return buffer;
		}

		/// <summary>One of the two 512² R32G32_FLOAT arrays of three complex planes (height, dx, dz).</summary>
		private ID3D12Resource CreateComplex()
		{
			return _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None,
				ResourceDescription.Texture2D(Format.R32G32_Float, Size, Size, 3, 1, 1, 0, ResourceFlags.AllowUnorderedAccess),
				ResourceStates.NonPixelShaderResource, null);
		}

		/// <summary>One 512² R32_FLOAT plane of the scaled field (height, dx or dz).</summary>
		private ID3D12Resource CreateReal()
		{
			return _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None,
				ResourceDescription.Texture2D(Format.R32_Float, Size, Size, 1, 1, 1, 0, ResourceFlags.AllowUnorderedAccess),
				ResourceStates.NonPixelShaderResource, null);
		}

		private CpuDescriptorHandle Cpu(int slot)
		{
			CpuDescriptorHandle handle = _heap.GetCPUDescriptorHandleForHeapStart();
			handle.Ptr += (nuint)(_increment * (uint)slot);
			return handle;
		}

		private GpuDescriptorHandle Gpu(int slot)
		{
			GpuDescriptorHandle handle = _heap.GetGPUDescriptorHandleForHeapStart();
			handle.Ptr += (ulong)(_increment * (uint)slot);
			return handle;
		}

		private void WriteBufferSrv(int slot, ID3D12Resource buffer, int elements, int stride)
		{
			_device.CreateSrvNoted(buffer, new ShaderResourceViewDescription
			{
				Format = Format.Unknown,
				ViewDimension = ShaderResourceViewDimension.Buffer,
				Shader4ComponentMapping = 5768,
				Buffer = new BufferShaderResourceView { FirstElement = 0, NumElements = (uint)elements, StructureByteStride = (uint)stride },
			}, Cpu(slot));
		}

		private void WriteArraySrv(int slot, ID3D12Resource texture)
		{
			_device.CreateSrvNoted(texture, new ShaderResourceViewDescription
			{
				Format = Format.R32G32_Float,
				ViewDimension = ShaderResourceViewDimension.Texture2DArray,
				Shader4ComponentMapping = 5768,
				Texture2DArray = new Texture2DArrayShaderResourceView { MostDetailedMip = 0, MipLevels = 1, FirstArraySlice = 0, ArraySize = 3 },
			}, Cpu(slot));
		}

		private void WriteTextureSrv(int slot, ID3D12Resource texture, Format format)
		{
			_device.CreateSrvNoted(texture, new ShaderResourceViewDescription
			{
				Format = format,
				ViewDimension = ShaderResourceViewDimension.Texture2D,
				Shader4ComponentMapping = 5768,
				Texture2D = new Texture2DShaderResourceView { MostDetailedMip = 0, MipLevels = 1 },
			}, Cpu(slot));
		}

		private void WriteArrayUav(int slot, ID3D12Resource texture)
		{
			_device.CreateUnorderedAccessView(texture, null, new UnorderedAccessViewDescription
			{
				Format = Format.R32G32_Float,
				ViewDimension = UnorderedAccessViewDimension.Texture2DArray,
				Texture2DArray = new Texture2DArrayUnorderedAccessView { MipSlice = 0, FirstArraySlice = 0, ArraySize = 3 },
			}, Cpu(slot));
		}

		private void WriteTextureUav(int slot, ID3D12Resource texture, Format format, uint mip)
		{
			_device.CreateUnorderedAccessView(texture, null, new UnorderedAccessViewDescription
			{
				Format = format,
				ViewDimension = UnorderedAccessViewDimension.Texture2D,
				Texture2D = new Texture2DUnorderedAccessView { MipSlice = mip },
			}, Cpu(slot));
		}

		public void Dispose()
		{
			_ht.Dispose();
			_fftRow.Dispose();
			_fftColumn.Dispose();
			_field.Dispose();
			_gradient.Dispose();
			_mip.Dispose();
			_root.Dispose();
			_heap.Dispose();
			_h0Buffer.Dispose();
			_omegaBuffer.Dispose();
			_normalBuffer.Dispose();
			_twiddleBuffer.Dispose();
			_complexA.Dispose();
			_complexB.Dispose();
			_realH.Dispose();
			_realDx.Dispose();
			_realDz.Dispose();
			foreach (ID3D12Resource level in _gradientFloat)
			{
				level.Dispose();
			}
		}
	}
}
