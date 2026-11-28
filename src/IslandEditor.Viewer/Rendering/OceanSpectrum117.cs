using System.Numerics;
using IslandEditor.Sequence;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// Anno 117's ocean spectrum, built from the session's own <c>&lt;Water&gt;</c> block. This is the
/// only wave model 117 states: its ambient documents carry <c>&lt;CoastalWave*&gt;</c> /
/// <c>&lt;OffshoreWave*&gt;</c> instead of Anno 1800's <c>&lt;WaveSize&gt;</c> /
/// <c>&lt;WaveAmplitude&gt;</c> / <c>&lt;WaveChoppiness&gt;</c> / <c>&lt;WindDamping&gt;</c>, so the
/// 1800 Phillips initialiser has no input and the sea stays flat without this class.
///
/// <para>
/// <b>Field to parameter map, with the shader line that consumes each.</b> 117's initialiser is
/// <c>csInitWaveSpectrum</c> in <c>data/shaders/fx/ocean_simulation.fx</c> and its input is one
/// <c>FFTWaveSpectrumParams</c> record (:26-41):
/// </para>
/// <list type="table">
/// <item><term><c>&lt;CoastalWaveFetch&gt;</c> 16000</term><description><c>params.Fetch</c> (m), read at
///   :207 and used by :209 <c>alpha = 0.076 (U² / (F g))^0.22</c> and :210
///   <c>omegaP = 22 (g² / (U F))^0.33</c>. No conversion: the document is already SI metres.</description></item>
/// <item><term><c>&lt;CoastalWaveWindSpeed&gt;</c> 2</term><description><c>params.WindSpeed</c> = U_10 in
///   m/s (:208), the same two lines. This is the spectrum's wind amplitude — <b>not</b>
///   <c>&lt;WindStrength&gt;</c>.</description></item>
/// <item><term><c>&lt;CoastalWaveChoppiness&gt;</c> 1</term><description><c>params.ChoppyScale</c>: the
///   Gerstner pinch, applied to the IFFT's Dx/Dz in the radix pass (:594, :756) — the 1800 chain's
///   <c>cChoppyScale</c> slot, so it also feeds this chain unchanged.</description></item>
/// <item><term><c>&lt;CoastalWaveDirectionality&gt;</c> 0.819</term><description><c>params.Directionality</c>:
///   the <c>lerp(flat, DonelanBanner, strength)</c> of the directional spread (:150), read at :234.</description></item>
/// <item><term><c>&lt;CoastalWaveOceanDepth&gt;</c> 100</term><description><c>params.OceanDepth</c> (m): the
///   TMA depth correction <c>phi(omega sqrt(depth/g))</c> (:101-117), read at :235.</description></item>
/// <item><term><c>&lt;OffshoreWave*&gt;</c> 80000 / 13 / 1.503 / 0.81 / 100</term><description>the same five
///   fields for the second sea state (Sim1).</description></item>
/// <item><term><c>&lt;WaveSeed&gt;</c> 51</term><description><c>params.WaveSeed</c>: the argument of every
///   <c>Gauss(x, y, seed)</c> draw (:223-227), i.e. the phase and the amplitude noise of the spectrum.
///   The value is used raw — 1800's exe multiplies its own <c>&lt;WaveSeed&gt;</c> by 10 before storing
///   <c>cWaveSeed</c>, and no 117 code path does that.</description></item>
/// <item><term><c>&lt;WindStrength&gt;</c> 2.862131</term><description><b>No consumer in this model.</b>
///   It is <c>cCurrWindStrength</c> (constants.fxh:92), read by vegetation (functions_wind.fxh:20-27),
///   particles (:579, :896) and rain (:962) — no 117 water shader reads it, and the spectrum's wind is
///   <c>&lt;CoastalWaveWindSpeed&gt;</c>/<c>&lt;OffshoreWaveWindSpeed&gt;</c> (2 and 13 m/s, neither of
///   which equals 2.86). Feeding it to the spectrum would be a substitution, so it is not.</description></item>
/// <item><term><c>&lt;OffshoreDistance&gt;</c> 1 / <c>&lt;OffshoreTransitionDist&gt;</c> 80</term>
///   <description>not spectrum inputs: the coast-distance band of the per-pixel Sim0/Sim1 blend
///   (functions_water.fxh:255-262 <c>fade = saturate((coastDist - cOffshoreDistance) /
///   cOffshoreTransitionDist)</c>, :392-402).</description></item>
/// </list>
///
/// <para>
/// <b>Which set drives the displacement.</b> Neither exclusively: 117 runs <i>two</i> spectra every
/// frame (Sim0 = coastal, Sim1 = offshore) and blends them per pixel by distance from the coast,
/// <c>FactorsSim0 *= (1 - fade)</c>, <c>FactorsSim1 *= fade</c> (functions_water.fxh:388-402), with
/// <c>coastDist</c> read from <c>cTerrainSDF</c> (:413) and the band 1..81 m for this document. The
/// blend is a surface-sampling step, not part of the FFT: each spectrum is integrated over the whole
/// sea. This chain carries one spectrum, so it runs the <b>offshore</b> set — the field over the open
/// sea, where the coastal set has already faded out — and the coastal set plus the blend are reported
/// as not reproduced.
/// </para>
///
/// <para>
/// <b>What is integrated.</b> <c>csInitWaveSpectrum</c> (:168-244), transcribed expression for
/// expression: JONSWAP (:65-92) with the TMA depth factor (:94-119) and the Donelan-Banner spread
/// (:123-151), converted from the (omega, theta) domain to the wave-number domain at :239, scaled by
/// <c>sqrt(2 tmaWavenumber dirSpread deltaK deltaK)</c> (:240) and given 117's random amplitude and
/// phase (:223-228). The dispersion relation is 117's own <c>omega = sqrt(g k)</c> with
/// <c>g = 9.81</c> (:193-194) — not 1800's <c>GRAV_ACCEL 981</c>.
/// </para>
///
/// <para>
/// <b>Two conversions the chain needs, both derived rather than typed.</b>
/// </para>
/// <list type="number">
/// <item>The chain's H(0) element is a packed half2 written by the shipped initialiser
///   (<c>water_ocean.fx:1055-1061</c>: index <c>x (dim + 4) + y</c>, real part in the high half —
///   <c>PackFloat16_2</c> at :845-848). This class writes the same layout.</item>
/// <item>The IFFT output is read by the surface as <c>map x cDisplacementScale</c>
///   (<c>water_ocean.fx:148</c>, <c>cDisplacementScale</c> = 1/256), so a height in world units is
///   stored as <c>height / cDisplacementScale</c>. 117's spectrum is in metres (its own g, fetch and
///   depth are SI), so H(0) is multiplied by <c>1 / cDisplacementScale</c> = 256 and the surface's own
///   multiply returns metres.</item>
/// </list>
/// </summary>
public sealed record Anno117WaveSet(
	string Prefix,
	float Fetch,
	float WindSpeed,
	float Choppiness,
	float Directionality,
	float OceanDepth);

public sealed record OceanSpectrum117(
	/// <summary>The sea state the chain integrates (the offshore set; see the class remarks).</summary>
	Anno117WaveSet Set,
	/// <summary><c>&lt;WaveSeed&gt;</c>, raw (117 has no exe multiplier).</summary>
	uint Seed,
	/// <summary>The crest direction, <c>params.WindDirection</c> (ocean_simulation.fx:214).</summary>
	Vector2 WindDirection,
	/// <summary><c>&lt;OffshoreDistance&gt;</c> (report only).</summary>
	float? OffshoreDistance,
	/// <summary><c>&lt;OffshoreTransitionDist&gt;</c> (report only).</summary>
	float? OffshoreTransitionDist)
{
	/// <summary>One 117 sea state: the five <c>FFTWaveSpectrumParams</c> fields a document supplies.</summary>
	private const float Gravity = 9.81f;

	/// <summary>
	/// Builds the spectrum from the document, or returns null (after printing which field is missing)
	/// when this is not a 117 document or the offshore set is incomplete.
	/// </summary>
	public static OceanSpectrum117? From(AmbientWater ambient, OceanFftConstants chain)
	{
		string source = ambient.Path ?? "the ambient document";
		if (ambient.CoastalWaveFetch is null && ambient.OffshoreWaveFetch is null)
		{
			return null;
		}
		if (ambient.OffshoreWaveFetch is not { } fetch || ambient.OffshoreWaveWindSpeed is not { } wind
			|| ambient.OffshoreWaveChoppiness is not { } choppy || ambient.OffshoreWaveDirectionality is not { } directionality
			|| ambient.OffshoreWaveOceanDepth is not { } depth)
		{
			Log.NotFound("NF-WATER-FFT", "water.fft.117.set",
				$"<Water><OffshoreWaveFetch>/<OffshoreWaveWindSpeed>/<OffshoreWaveChoppiness>/<OffshoreWaveDirectionality>/<OffshoreWaveOceanDepth> in {source} (ocean_simulation.fx:26-41 FFTWaveSpectrumParams); the 117 ocean spectrum cannot be built and the sea keeps a flat surface");
			return null;
		}
		if (ambient.WaveSeed is not { } seed)
		{
			Log.NotFound("NF-WATER-FFT", "water.fft.117.seed",
				$"<Water><WaveSeed> in {source}; the 117 spectrum's Gauss draws (ocean_simulation.fx:223-227) have no seed and the sea keeps a flat surface");
			return null;
		}
		Anno117WaveSet set = new("Offshore", fetch, wind, choppy, directionality, depth);
		Vector2 direction = ambient.WindDirection ?? OceanFftConstants.ViewerWindDirection;
		OceanSpectrum117 spectrum = new(set, (uint)Math.Clamp(seed, 1f, 4e9f), direction,
			ambient.OffshoreDistance, ambient.OffshoreTransitionDist);
		spectrum.Report(ambient, chain);
		return spectrum;
	}

	/// <summary>The mapping table and the sea state it produces, one line per fact.</summary>
	private void Report(AmbientWater ambient, OceanFftConstants chain)
	{
		string source = ambient.Path ?? "the ambient document";
		Console.WriteLine(
			$"water    waves 117: <CoastalWaveFetch> {Show(ambient.CoastalWaveFetch)}  <CoastalWaveWindSpeed> {Show(ambient.CoastalWaveWindSpeed)}  <CoastalWaveChoppiness> {Show(ambient.CoastalWaveChoppiness)}  <CoastalWaveDirectionality> {Show(ambient.CoastalWaveDirectionality)}  <CoastalWaveOceanDepth> {Show(ambient.CoastalWaveOceanDepth)}  from {source}");
		Console.WriteLine(
			$"water    waves 117: <OffshoreWaveFetch> {Show(ambient.OffshoreWaveFetch)}  <OffshoreWaveWindSpeed> {Show(ambient.OffshoreWaveWindSpeed)}  <OffshoreWaveChoppiness> {Show(ambient.OffshoreWaveChoppiness)}  <OffshoreWaveDirectionality> {Show(ambient.OffshoreWaveDirectionality)}  <OffshoreWaveOceanDepth> {Show(ambient.OffshoreWaveOceanDepth)}  <WaveSeed> {Show(ambient.WaveSeed)}  <OffshoreDistance> {Show(ambient.OffshoreDistance)}  <OffshoreTransitionDist> {Show(ambient.OffshoreTransitionDist)}  from {source}");
		float alpha = Alpha(Set.Fetch, Set.WindSpeed);
		float omegaP = PeakOmega(Set.Fetch, Set.WindSpeed);
		// Hs = 4 sqrt(m0) with m0 = integral S(omega) domega; a JONSWAP sea's fully developed m0 is
		// alpha g^2 / (5 omegaP^4) (the Pierson-Moskowitz fifth-power law the JONSWAP peak sits on).
		float hs = 4f * MathF.Sqrt(alpha * Gravity * Gravity / (5f * omegaP * omegaP * omegaP * omegaP));
		float peakWavelength = 2f * MathF.PI * Gravity / (omegaP * omegaP);
		Console.WriteLine(
			$"water    waves 117 spectrum: {Set.Prefix} set -> params.Fetch {Set.Fetch:0} m  params.WindSpeed {Set.WindSpeed:0.##} m/s (U_10)  params.ChoppyScale {Set.Choppiness:0.###}  params.Directionality {Set.Directionality:0.###}  params.OceanDepth {Set.OceanDepth:0.##} m  params.WaveSeed {Seed} (raw <WaveSeed>)  wind direction ({WindDirection.X:0.####}, {WindDirection.Y:0.####})  (ocean_simulation.fx:26-41, :207-235)");
		Console.WriteLine(
			$"water    waves 117 derived: alpha {alpha:0.0####} (= 0.076 (U^2/(F g))^0.22, :209)  omegaP {omegaP:0.####} rad/s (= 22 (g^2/(U F))^0.33, :210)  peak wavelength {peakWavelength:0.#} m  Hs {hs:0.###} m  patch {chain.PatchLength:0} m -> deltaK {2f * MathF.PI / chain.PatchLength:0.0#####} rad/m  fft {chain.GridLength:0.####}  H(0) x {1f / chain.DisplacementScale:0.#} so the surface's cDisplacementScale returns metres");
		Log.Info("water.fft.117",
			$"water fft: the spectrum is Anno 117's own (JONSWAP + TMA + Donelan-Banner, ocean_simulation.fx:65-244) fed from {source}; 1800's <WaveSize>/<WaveAmplitude>/<WaveChoppiness>/<WindDamping> are absent from this document and no 1800 value is substituted");
		Log.Omission("RO-WATER-FFT", "water.fft.117.sets",
			$"water fft: 117 runs TWO spectra every frame - Sim0 = coastal (<CoastalWaveFetch> {Show(ambient.CoastalWaveFetch)}, <CoastalWaveWindSpeed> {Show(ambient.CoastalWaveWindSpeed)}) and Sim1 = offshore - and blends them per pixel by distance from the coast: fade = saturate((coastDist - <OffshoreDistance> {Show(ambient.OffshoreDistance)}) / <OffshoreTransitionDist> {Show(ambient.OffshoreTransitionDist)}), Sim0 x (1 - fade), Sim1 x fade (functions_water.fxh:255-262, :388-402, coastDist from cTerrainSDF at :413). This chain carries one spectrum, so it integrates the offshore set only: the coastal set and the 1..81 m blend are not reproduced, and inside that band the sea shows the open-sea waves instead of the calmer coastal ones");
		Log.Omission("RO-WATER-FFT", "water.fft.117.bands",
			"water fft: 117 keeps four wave bands per spectrum (cBand0PatchDims..cBand3PatchDims, constants_water.fxh:39-42; the captured cbWater table is 2521 / 1201 / 211 / 31, CAPTURE-12088-WATER-PASSES §3) and samples the band whose patch size suits the pixel's distance, fading them out at BAND1/2/3_FADEOUT_DIST 3750/1450/200 m (constants_water.fxh:19-21, functions_water.fxh:360-363). This chain integrates one band at the 1800 patch length, so the far-field band cascade is not reproduced; the surface samples one displacement map at one scale");
		if (ambient.WindStrength is { } windStrength)
		{
			Log.Info("water.fft.117.windstrength",
				$"water fft: <WindStrength> {windStrength:0.######} is cCurrWindStrength (constants.fxh:92) and is read by vegetation, particles and rain; no 117 water shader reads it, and the spectrum's wind amplitude is params.WindSpeed = <OffshoreWaveWindSpeed> {Set.WindSpeed:0.##} m/s (ocean_simulation.fx:208), which is a different number. It is therefore NOT used as the wave amplitude");
		}
	}

	/// <summary>JONSWAP <c>alpha</c> (<c>ocean_simulation.fx:209</c>).</summary>
	private static float Alpha(float fetch, float wind)
	{
		return 0.076f * MathF.Pow(wind * wind / (fetch * Gravity), 0.22f);
	}

	/// <summary>JONSWAP peak angular frequency (<c>ocean_simulation.fx:210</c>).</summary>
	private static float PeakOmega(float fetch, float wind)
	{
		return 22f * MathF.Pow(Gravity * Gravity / (wind * fetch), 0.33f);
	}

	/// <summary>
	/// H(0) as the chain stores it: <c>water_ocean.fx:1055</c> <c>index = x (dim + 4) + y</c>, one packed
	/// half2 per element, real part in the high half (<c>PackFloat16_2</c>, :845-848), scaled by
	/// <c>1 / cDisplacementScale</c> so the surface's own multiply returns metres.
	/// </summary>
	public uint[] HeightField(OceanFftConstants chain)
	{
		Vector2[] complex = H0(chain);
		int dim = ShippedOceanFftChain.FftMapSize;
		int rowPitch = dim + 4;
		float scale = 1f / chain.DisplacementScale;
		uint[] field = new uint[rowPitch * rowPitch];
		for (int x = 0; x < dim; x++)
		{
			for (int y = 0; y < dim; y++)
			{
				Vector2 value = complex[(x * dim) + y];
				field[(x * rowPitch) + y] = Pack(value.X * scale, value.Y * scale);
			}
		}
		return field;
	}

	/// <summary>
	/// H(0) as complex amplitudes in metres, indexed <c>x * 512 + y</c> with the chain's grid
	/// (<c>deltaK = 2 pi / cOceanPatchLength</c>). <see cref="HeightField"/> packs the same values for the
	/// GPU chain; <see cref="OceanWaves117"/> integrates them in its compute chain by default, and on
	/// the CPU only under the <c>ISLAND_OCEAN117_CPU=1</c> diagnostic arm.
	/// </summary>
	public Vector2[] H0(OceanFftConstants chain)
	{
		int dim = ShippedOceanFftChain.FftMapSize;
		Vector2[] complex = new Vector2[dim * dim];
		float deltaK = 2f * MathF.PI / chain.PatchLength;
		float halfLength = dim / 2f;
		float alpha = Alpha(Set.Fetch, Set.WindSpeed);
		float omegaP = PeakOmega(Set.Fetch, Set.WindSpeed);
		float theta0 = MathF.Atan2(WindDirection.X, WindDirection.Y);
		for (int x = 0; x < dim; x++)
		{
			for (int y = 0; y < dim; y++)
			{
				// The 1800 grid's own axis order (water_ocean.fx:1050-1051): K.y from the row, K.x from
				// the column. 117's own grid is (N.x, N.y) * deltaK (:188-189); using the shipped order
				// keeps the downstream FFT's axes, and the crest direction follows WindDirection.
				Vector2 k = new((-halfLength + y) * deltaK, (-halfLength + x) * deltaK);
				float kLength = k.Length();
				if (kLength <= 0f || deltaK <= 0f)
				{
					continue;
				}
				// Viewer band pass: the 117 pipeline splits this spectrum into four band-limited FFTs
				// (shipped patch dims 2521/1201/211/31 m, k ranges in OceanFftConstants.BandMinK), and
				// the surface blends the band that suits the pixel. A mode outside the requested band
				// is left at zero so a second chain can integrate just one band.
				if (kLength < chain.BandMinK || kLength > chain.BandMaxK)
				{
					continue;
				}
				float omega = MathF.Sqrt(Gravity * kLength);
				float dOmega = Gravity / (2f * omega);
				float theta = MathF.Atan2(k.Y, k.X) - theta0;
				theta = theta < -MathF.PI ? theta + 2f * MathF.PI : theta;
				theta = theta > MathF.PI ? theta - 2f * MathF.PI : theta;
				float spread = DirectionalSpread(theta, omegaP, omega, Set.Directionality);
				float tma = Tma(Set.OceanDepth, alpha, omegaP, omega);
				float tmaWaveNumber = tma * dOmega / kLength;
				float magnitude = MathF.Sqrt(MathF.Max(0f, 2f * tmaWaveNumber * spread * deltaK * deltaK));
				float amplitude = Gauss(x, y, Seed);
				float phase = 2f * MathF.PI * Gauss(0f, y, Seed);
				complex[(x * dim) + y] = new Vector2(
					amplitude * MathF.Cos(phase) * magnitude,
					amplitude * MathF.Sin(phase) * magnitude);
			}
		}
		return complex;
	}

	/// <summary>
	/// Omega, the dispersion relation <c>omega = sqrt(g k)</c> (<c>ocean_simulation.fx:193-194</c>). 1800's
	/// initialiser writes <c>sqrt(GRAV_ACCEL |K|)</c> with 981 (<c>water_ocean.fx:1077</c>); this uses
	/// 117's 9.81, so the phase advances at 117's own rate for the same <c>cWaveTime</c>.
	/// </summary>
	public double[] Omega512(OceanFftConstants chain)
	{
		double[] omega = new double[ShippedOceanFftChain.FftMapSize * ShippedOceanFftChain.FftMapSize];
		int dim = ShippedOceanFftChain.FftMapSize;
		double deltaK = 2.0 * Math.PI / chain.PatchLength;
		double half = dim / 2.0;
		for (int x = 0; x < dim; x++)
		{
			for (int y = 0; y < dim; y++)
			{
				double kx = (-half + y) * deltaK;
				double kz = (-half + x) * deltaK;
				omega[(x * dim) + y] = Math.Sqrt(Gravity * Math.Sqrt((kx * kx) + (kz * kz)));
			}
		}
		return omega;
	}

	/// <summary>
	/// Omega in the chain's packed row pitch (<c>dim + 4</c>), which is what the GPU initialiser writes
	/// (<c>water_ocean.fx:1077</c>).
	/// </summary>
	public float[] Omega(OceanFftConstants chain)
	{
		int dim = ShippedOceanFftChain.FftMapSize;
		int rowPitch = dim + 4;
		float[] omega = new float[rowPitch * rowPitch];
		float deltaK = 2f * MathF.PI / chain.PatchLength;
		float halfLength = dim / 2f;
		for (int x = 0; x < dim; x++)
		{
			for (int y = 0; y < dim; y++)
			{
				Vector2 k = new((-halfLength + y) * deltaK, (-halfLength + x) * deltaK);
				omega[(x * rowPitch) + y] = MathF.Sqrt(Gravity * k.Length());
			}
		}
		return omega;
	}

	/// <summary>Donelan-Banner directional spreading, <c>lerp(flat, DonelanBanner, strength)</c> (<c>ocean_simulation.fx:123-151</c>).</summary>
	private static float DirectionalSpread(float theta, float omegaP, float omega, float strength)
	{
		float beta;
		float frac = omega / omegaP;
		if (frac < 0.95f)
		{
			beta = 2.61f * MathF.Pow(frac, 1.3f);
		}
		else if (frac < 1.6f)
		{
			beta = 2.28f * MathF.Pow(frac, -1.3f);
		}
		else
		{
			beta = MathF.Pow(10f, -0.4f + (0.8393f * MathF.Exp(-0.567f * MathF.Log(frac * frac))));
		}
		float sech = 1f / MathF.Cosh(beta * theta);
		float tanh = MathF.Tanh(beta * MathF.PI);
		float donelanBanner = 0.5f * beta * sech * sech / tanh;
		float flat = 1f / (2f * MathF.PI);
		return flat + (strength * (donelanBanner - flat));
	}

	/// <summary>TMA depth correction times JONSWAP (<c>ocean_simulation.fx:94-119</c>).</summary>
	private static float Tma(float depth, float alpha, float omegaP, float omega)
	{
		float omegaH = omega * MathF.Sqrt(depth / Gravity);
		float phi;
		if (omegaH <= 1f)
		{
			phi = omegaH * omegaH / 2f;
		}
		else if (omegaH < 2f)
		{
			phi = 1f - (0.5f * (2f - omegaH) * (2f - omegaH));
		}
		else
		{
			phi = 1f;
		}
		return phi * Jonswap(alpha, omegaP, omega);
	}

	/// <summary>JONSWAP spectrum, <c>ocean_simulation.fx:65-92</c> (gamma 3.3, sigma 0.07/0.09).</summary>
	private static float Jonswap(float alpha, float omegaP, float omega)
	{
		if (omegaP == 0f || omega == 0f)
		{
			return 0f;
		}
		float omega2 = omega * omega;
		float omega5 = omega2 * omega2 * omega;
		float frac = omegaP / omega;
		float frac2 = frac * frac;
		float frac4 = frac2 * frac2;
		float diff = omega - omegaP;
		float diff2 = diff * diff;
		const float gamma = 3.3f;
		float sigma = omega <= omegaP ? 0.07f : 0.09f;
		float denominator = 2f * sigma * sigma * omegaP * omegaP;
		float g2 = Gravity * Gravity;
		float r = MathF.Exp(-diff2 / denominator);
		return alpha * g2 / omega5 * MathF.Exp(-1.25f * frac4) * MathF.Pow(gamma, r);
	}

	/// <summary>
	/// <c>Gauss(x, y, seed)</c> of <c>functions_water.fxh:1026-1048</c> (Box-Muller over <c>TeaRand</c>,
	/// <c>functions.fxh:1046-1059</c>). Identical in 1800 and 117.
	/// </summary>
	private static float Gauss(float x, float y, uint seed)
	{
		uint ux = BitConverter.SingleToUInt32Bits(x);
		uint uy = BitConverter.SingleToUInt32Bits(y);
		float u1 = (TeaRand(ux, uy) % seed) / (float)seed;
		float u2 = (TeaRand(uy, ux) % seed) / (float)seed;
		if (u1 < 0.000001f)
		{
			u1 = 0.000001f;
		}
		return MathF.Sqrt(-2f * MathF.Log(u1)) * MathF.Cos(2f * MathF.PI * u2);
	}

	/// <summary>TEA's GPU variant (<c>functions.fxh:1046-1059</c>), one round.</summary>
	private static uint TeaRand(uint v0, uint v1)
	{
		const uint Delta = 0x9e3779b9;
		const uint K0 = 0xa341316c;
		const uint K1 = 0xc8013ea4;
		const uint K2 = 0xad90777d;
		const uint K3 = 0x7e95761e;
		v0 += ((v1 << 4) + K0) ^ (v1 + Delta) ^ ((v1 >> 5) + K1);
		v1 += ((v0 << 4) + K2) ^ (v0 + Delta) ^ ((v0 >> 5) + K3);
		return v1;
	}

	/// <summary><c>PackFloat16_2</c> (<c>water_ocean.fx:845-848</c>): x in the high half, y in the low.</summary>
	private static uint Pack(float x, float y)
	{
		return ((uint)BitConverter.HalfToUInt16Bits((Half)x) << 16) | BitConverter.HalfToUInt16Bits((Half)y);
	}

	private static string Show(float? value)
	{
		return value.HasValue ? value.Value.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture) : "NOT FOUND";
	}
}
