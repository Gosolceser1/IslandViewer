using System.Numerics;
using IslandEditor.Sequence;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// The engine's <c>cbOceanFFT</c> / <c>cbHeightMapInit</c> block for the ocean FFT
/// (<c>include/constants_water.fxh:28-70</c>), built from the session's shipped
/// <c>&lt;Water&gt;</c> block plus the simulation values the exe bakes once per ocean
/// (<c>Ocean_CompileShaders</c> <c>0x141daa620</c>, <c>Ocean_UpdateConstantBuffers</c>
/// <c>0x141daaf70</c>; every number and its instruction is listed in
/// <c>docs/anno1800/water/ANNO1800-WATER.md</c> §2 and <c>ENGINE-WATER-IMPL.md</c> §3.8).
///
/// <para>
/// Nothing here is a viewer value: a field is either a shipped document field, a literal the
/// exe stores at an address named in the comment, or a compile define of the shipped effect.
/// A document field the island does not carry yields <c>null</c> from <see cref="From"/> after a
/// <c>NOT FOUND</c> line, and the chain does not run.
/// </para>
/// </summary>
public sealed record OceanFftConstants(
	/// <summary><c>cOceanPatchLength</c> 4096 m: sim <c>+0x00</c> (WATER-FFT-PORT §2). Also <c>PATCH</c> size.</summary>
	float PatchLength,
	/// <summary><c>cWaveAmplitude</c> = <c>&lt;WaveAmplitude&gt;</c> x 1e-8; <c>DAT_14550d410</c> (ENGINE-WATER-IMPL §3.8).</summary>
	float WaveAmplitude,
	/// <summary><c>cWaveWindSpeed</c> = <c>&lt;WaveSize&gt;</c>: sim <c>+0x50</c> (WATER-FFT-PORT §2, measured 850/800 cm/s).</summary>
	float WindSpeed,
	/// <summary><c>cWaveWindDamping</c> = <c>&lt;WindDamping&gt;</c>: sim <c>+0x54</c>.</summary>
	float WindDamping,
	/// <summary><c>cWaveMinSize</c> 1000: sim <c>+0x58</c>.</summary>
	float MinWaveSize,
	/// <summary><c>cWaveSeed</c> = <c>&lt;WaveSeed&gt;</c> x 10: sim <c>+0x5c</c> (13 -> 130).</summary>
	uint Seed,
	/// <summary><c>cChoppyScale</c> = <c>&lt;WaveChoppiness&gt;</c>: sim <c>+0x50</c>-side preset (1.4/1.6 measured).</summary>
	float ChoppyScale,
	/// <summary><c>cGridLen</c> = 512 / patch length = 0.125 (<c>0x141dab31b</c>).</summary>
	float GridLength,
	/// <summary><c>cDisplacementScale</c> = 1/256 (<c>0x141dab33a</c>).</summary>
	float DisplacementScale,
	/// <summary><c>cUVScale</c> = 1 / (patchLength x displacementScale) = 1/16 (<c>0x141dab309</c>).</summary>
	float UVScale,
	/// <summary><c>cUVOffset</c> = 1/1024, the literal <c>0x3a800000</c> (<c>0x141dab2f2</c>).</summary>
	float UVOffset,
	/// <summary><c>cTexelLengthX2</c> = patchLength x 0.001953125 x 2 = 16 (<c>0x141dab2c1</c>-<c>0x141dab2d1</c>).</summary>
	float TexelLengthX2,
	/// <summary><c>cPerlinAmplitude</c> (35, 39, 46) (<c>0x141dab340</c>).</summary>
	Vector3 PerlinAmplitude,
	/// <summary><c>cPerlinOctave</c> (0.45, 0.23, 1.09).</summary>
	Vector3 PerlinOctave,
	/// <summary><c>cPerlinGradient</c> (2.0, 2.2, 2.6).</summary>
	Vector3 PerlinGradient,
	/// <summary><c>cPerlinSize</c> 2.6 (<c>0x141dab37b</c>).</summary>
	float PerlinSize,
	/// <summary><c>PATCH_BLEND_BEGIN</c> 35: compile define, <c>DAT_14550dd64</c>, <c>water_ocean.fx:80</c>.</summary>
	float PatchBlendBegin,
	/// <summary><c>PATCH_BLEND_END</c> 320: compile define, <c>DAT_14550de88</c>, <c>water_ocean.fx:81</c>.</summary>
	float PatchBlendEnd,
	/// <summary>
	/// <c>cWindDirection</c>: the ambient document's <c>&lt;WindDirection&gt;&lt;x/&gt;&lt;y/&gt;</c> when it
	/// carries one (a shipped field: 7 of the 116 extracted ambient documents, always immediately above
	/// <c>&lt;WindStrength&gt;</c>, e.g. <c>moderate_session_2.xml</c> = (1, 0)). It is the same value the exe
	/// copies into <c>cbPerFrame+0xf8</c> from the weather state's <c>[+0x2c,+0x30]</c>
	/// (<c>141e67ff3</c>, ANNO1800-CBPERFRAME-FILL.md:61), so when the document has it, the spectrum's crest
	/// direction is shipped data. The other 109 documents do not carry it — the exe then takes the value
	/// from a live wind simulation that is in no file — and <see cref="From"/> reports that omission and uses
	/// <see cref="ViewerWindDirection"/>.
	/// </summary>
	Vector2 WindDirection,
	/// <summary>The scene seconds the block was built for (the wave clock is derived from it).</summary>
	double SceneSeconds)
{
	/// <summary>
	/// Lower k bound (rad/m) for the 117 spectrum's H(0), a <b>viewer rule for a band pass</b>: 117
	/// splits its spectrum into four band-limited FFTs whose patch dims are 2521 / 1201 / 211 / 31 m
	/// (shipped table 0x1426087e0: (2521, 0, 0.13), (1201, 0.13, 0.2), (211, 0.2, 1.19), (31, 1.19,
	/// FLT_MAX)). 0 runs the full spectrum (the large-wave set), the band-2 chain carries k >= 0.2.
	/// </summary>
	public float BandMinK { get; init; }

	/// <summary>Upper k bound (rad/m) for the same band pass; +infinity runs the full spectrum.</summary>
	public float BandMaxK { get; init; } = float.PositiveInfinity;

	/// <summary>
	/// Anno 117's own spectrum, when the document carries 117's wave vocabulary instead of 1800's
	/// (see <see cref="OceanSpectrum117"/>). Null on an 1800 document, where the shipped Phillips
	/// initialiser runs unchanged. It replaces only the INITIALISER: the rest of the chain (the
	/// spectrum update, the six radix stages, the wrap-up, the gradients and the surface) is the
	/// shipped one.
	/// </summary>
	public OceanSpectrum117? Spectrum117 { get; init; }

	/// <summary><c>Ocean_AdvanceWaveTime</c> <c>0x141daa5b0</c>: <c>+= frameMs/1000 * 0.1</c>, i.e. 0.1 per second.</summary>
	public const float WaveTimeScale = 0.1f;

	/// <summary><c>cWaveTime</c>: 0.1 x elapsed scene seconds (<c>0x141daa5e2</c> <c>MULSS [0x14550d580]</c>).</summary>
	public float WaveTime => (float)(SceneSeconds * WaveTimeScale);

	/// <summary>The +x unit vector, used only when the ambient document has no <c>&lt;WindDirection&gt;</c> (see <see cref="WindDirection"/>).</summary>
	public static readonly Vector2 ViewerWindDirection = new(1f, 0f);

	/// <summary>
	/// Builds the block from the island's ambient <c>&lt;Water&gt;</c> fields, or reports which
	/// one is missing and returns <c>null</c>. The five preset fields are exactly the ones the exe
	/// reads (<c>OceanSim_SetDescFFT</c> <c>0x141c65b50</c>, sim <c>+0x4c..+0x5c</c>).
	/// </summary>
	public static OceanFftConstants? From(AmbientWater ambient, double sceneSeconds)
	{
		string source = ambient.Path ?? "the ambient document";
		// Anno 117: no <WaveAmplitude>/<WaveSize>/<WindDamping>/<WaveChoppiness>, but the two
		// <CoastalWave*>/<OffshoreWave*> sea states, which are 117's own FFT input. The Phillips block
		// below cannot run on them (a fetch/wind/directionality sea state is not a Phillips A/v/damping
		// tuple, and inventing the conversion would be the substitution this viewer forbids), so the
		// spectrum is replaced instead: the constants here stay the chain's geometry, and
		// OceanSpectrum117 supplies H(0)/omega.
		if (ambient.WaveAmplitude is null && (ambient.CoastalWaveFetch is not null || ambient.OffshoreWaveFetch is not null))
		{
			return From117(ambient, sceneSeconds);
		}
		if (ambient.WaveAmplitude is not { } amplitude)
		{
			Log.NotFound("NF-WATER-FFT", "water.fft.amplitude", $"<Water><WaveAmplitude> in {source}; the ocean FFT (cbHeightMapInit.cWaveAmplitude, sim +0x4c) cannot run, so the sea keeps the shipped small-wave volumes only");
			return null;
		}
		if (ambient.WaveSize is not { } windSpeed)
		{
			Log.NotFound("NF-WATER-FFT", "water.fft.windspeed", $"<Water><WaveSize> in {source}; the ocean FFT (cbHeightMapInit.cWaveWindSpeed, sim +0x50) cannot run");
			return null;
		}
		if (ambient.WindDamping is not { } damping)
		{
			Log.NotFound("NF-WATER-FFT", "water.fft.damping", $"<Water><WindDamping> in {source}; the ocean FFT (cbHeightMapInit.cWaveWindDamping, sim +0x54) cannot run");
			return null;
		}
		if (ambient.WaveSeed is not { } seed)
		{
			Log.NotFound("NF-WATER-FFT", "water.fft.seed", $"<Water><WaveSeed> in {source}; the ocean FFT (cbHeightMapInit.cWaveSeed, sim +0x5c) cannot run");
			return null;
		}
		if (ambient.WaveChoppiness is not { } choppy)
		{
			Log.NotFound("NF-WATER-FFT", "water.fft.choppiness", $"<Water><WaveChoppiness> in {source}; the ocean FFT (cbOceanFFT.cChoppyScale) cannot run");
			return null;
		}

		const float patchLength = 4096f;        // sim +0x00
		const float displacementScale = 1f / 256f; // 0x141dab33a
		Vector2 windDirection = ambient.WindDirection ?? ViewerWindDirection;
		OceanFftConstants block = new(
			patchLength,
			amplitude * 1e-8f,                   // DAT_14550d410 = 1e-08
			windSpeed,
			damping,
			1000f,                               // sim +0x58
			(uint)Math.Clamp(seed * 10f, 1f, 4e9f), // sim +0x5c (x10)
			choppy,
			512f / patchLength,                  // 0x141dab31b (FFT_MAP_SIZE / patch length)
			displacementScale,
			1f / (patchLength * displacementScale), // 0x141dab309
			1f / 1024f,                          // 0x3a800000 at 0x141dab2f2
			patchLength * 0.001953125f * 2f,     // 0x141dab2c1..d1 (1/512)
			new Vector3(35f, 39f, 46f),          // 0x141dab340
			new Vector3(0.45f, 0.23f, 1.09f),
			new Vector3(2f, 2.2f, 2.6f),
			2.6f,                                // 0x141dab37b
			35f,                                 // PATCH_BLEND_BEGIN
			320f,                                // PATCH_BLEND_END
			windDirection,
			sceneSeconds);
		Console.WriteLine(
			$"water    fft cbOceanFFT: patch {block.PatchLength:0}  amplitude {block.WaveAmplitude:0.0########} (= <WaveAmplitude> {amplitude:0.####} x 1e-8)  wind {block.WindSpeed:0.##}  damping {block.WindDamping:0.###}  seed {block.Seed} (= <WaveSeed> {seed:0.###} x 10)  choppy {block.ChoppyScale:0.###}");
		Console.WriteLine(
			$"water    fft built-ins: texelLengthX2 {block.TexelLengthX2:0.###}  uvScale {block.UVScale:0.####}  uvOffset {block.UVOffset:0.########}  gridLen {block.GridLength:0.####}  displacementScale {block.DisplacementScale:0.########}  perlinAmplitude ({block.PerlinAmplitude.X:0.##}, {block.PerlinAmplitude.Y:0.##}, {block.PerlinAmplitude.Z:0.##})  perlinOctave ({block.PerlinOctave.X:0.##}, {block.PerlinOctave.Y:0.##}, {block.PerlinOctave.Z:0.##})  perlinGradient ({block.PerlinGradient.X:0.##}, {block.PerlinGradient.Y:0.##}, {block.PerlinGradient.Z:0.##})  perlinSize {block.PerlinSize:0.##}  patchBlend {block.PatchBlendBegin:0}..{block.PatchBlendEnd:0}  (0x141daaf70)");
		if (ambient.WindDirection is { } shippedWind)
		{
			// The document's own direction. Copied raw, as the exe copies [+0x2c,+0x30]: the shader reads it
			// through Phillips' Kcos = dot(K, W), so its length is part of the value (a unit-ish vector is what
			// the captures carry), and normalising it here would change the spectrum's amplitude scale.
			Console.WriteLine(
				$"water    fft cWindDirection ({shippedWind.X:0.####}, {shippedWind.Y:0.####})  length {shippedWind.Length():0.####}  from {source} <WindDirection> (cbPerFrame+0xf8 from weather [+0x2c,+0x30], 0x141e67ff3) - shipped, so the wave crests run along the session's wind");
			Log.Info("water.fft.wind",
				$"water fft: cWindDirection ({shippedWind.X:0.####}, {shippedWind.Y:0.####}) is the ambient document's own <WindDirection>; the spectrum's crest direction is therefore shipped data, not a viewer choice");
		}
		else
		{
			Log.Omission("RO-WATER-FFT", "water.fft.wind",
				$"water fft: {source} carries no <WindDirection> (the field ships in 7 of the 116 extracted ambient documents, always just above <WindStrength>; absence means the exe reads a live wind simulation at weather [+0x2c,+0x30] that is in no file), so cWindDirection is the labelled neutral unit vector (+1, 0). It is neutral in the shader's use: Phillips reads it only as Kcos = dot(K, W), so a unit vector keeps the spectrum's amplitude scale (zero would cancel every wave, and a non-unit vector would rescale the amplitude through Kcos^2) and only the crest direction is a viewer choice - the wave crests run along +x instead of the session's wind",
				Confidence.Unknown, "0x141e67ff3", "docs/anno1800/engine/ANNO1800-CBPERFRAME-FILL.md:61");
		}
		return block;
	}

	/// <summary>
	/// The 117 branch: the chain's geometry unchanged (it is the exe's, derived from
	/// <c>cOceanPatchLength</c>), the wave inputs replaced by 117's own spectrum. <c>cChoppyScale</c> does
	/// take a document field here, <c>&lt;OffshoreWaveChoppiness&gt;</c>, because it is the same
	/// quantity 117 applies to the IFFT's Dx/Dz scale (ocean_simulation.fx:594); every other value the
	/// 117 spectrum needs travels in <see cref="OceanSpectrum117"/>.
	/// </summary>
	private static OceanFftConstants? From117(AmbientWater ambient, double sceneSeconds)
	{
		string source = ambient.Path ?? "the ambient document";
		if (ambient.WaveSeed is null)
		{
			Log.NotFound("NF-WATER-FFT", "water.fft.117.seed",
				$"<Water><WaveSeed> in {source}; the 117 spectrum's Gauss draws (ocean_simulation.fx:223-227) have no seed and the sea keeps a flat surface");
			return null;
		}
		if (ambient.OffshoreWaveChoppiness is not { } choppiness)
		{
			Log.NotFound("NF-WATER-FFT", "water.fft.117.choppiness",
				$"<Water><OffshoreWaveChoppiness> in {source}; cChoppyScale (ocean_simulation.fx:594, the chain's radix Dx/Dz pinch) has no 117 value and the sea keeps a flat surface");
			return null;
		}
		// The chain's patch length is the one geometry constant a spectrum depends on: a 512² grid over P
		// resolves a wavelength L with P/(512 L) texels... i.e. 512 L / P texels. 117's own bands carry
		// their patch size in cbWater (cBand0PatchDims.., constants_water.fxh:39-42), which no <Water>
		// field states, so the size is derived from the document's own sea state instead of typed: the
		// largest of the chain's powers of two that keeps at least 16 texels per peak wavelength
		// (Lp = 2 pi g / omegaP^2, from the same Fetch/WindSpeed the spectrum uses), so the slope field
		// the normal is built from is resolved rather than aliased. Printed with its derivation.
		if (ambient.OffshoreWaveWindSpeed is null || ambient.OffshoreWaveFetch is null)
		{
			Log.Omission("RO-WATER-FFT", "water.fft.117.patch", $"water fft 117 patch: <OffshoreWaveWindSpeed> or <OffshoreWaveFetch> is not in {source}; the patch-length derivation uses the identity 1 for the absent field");
		}
		float omegaPeak = 22f * MathF.Pow(9.81f * 9.81f / ((ambient.OffshoreWaveWindSpeed ?? 1f) * (ambient.OffshoreWaveFetch ?? 1f)), 0.33f);
		float peakWavelength = omegaPeak > 0f ? 2f * MathF.PI * 9.81f / (omegaPeak * omegaPeak) : 0f;
		float patchLength = 4096f;                 // sim +0x00, the chain's cOceanPatchLength
		while (patchLength > 32f && (512f * peakWavelength / patchLength) < 16f)
		{
			patchLength *= 0.5f;
		}
		const float displacementScale = 1f / 256f; // 0x141dab33a
		Vector2 windDirection = ambient.WindDirection ?? ViewerWindDirection;
		if (peakWavelength > 0f)
		{
			Console.WriteLine(
				$"water    fft 117 patch: {patchLength:0} m (the chain's cOceanPatchLength reduced from 4096 m by the document's peak wavelength {peakWavelength:0.#} m: a {512}x{512} grid over this patch gives {512f * peakWavelength / patchLength:0} texel(s) per peak wave, and the shipped GPU chain's band sizes are not in any <Water> field)");
		}
		OceanFftConstants block = new(
			patchLength,
			0f,                                        // cWaveAmplitude: the Phillips initialiser is not used
			ambient.OffshoreWaveWindSpeed ?? 0f,        // cWaveWindSpeed: reported, not read by the 117 init
			0f,                                        // cWaveWindDamping: 117 has no such field
			1000f,                                     // sim +0x58
			(uint)Math.Clamp(ambient.WaveSeed.Value, 1f, 4e9f), // 117's seed, raw (no 1800 x10)
			choppiness,                                // <OffshoreWaveChoppiness> (ocean_simulation.fx:594)
			512f / patchLength,
			displacementScale,
			// cUVScale: the SURFACE samples the chain's maps with WaveCoords(world) = world * this. The
			// 1800 shipped chain writes its wrap-up map in displacement-scaled space, hence the shipped
			// 1/(patch x displacementScale) = 0.125 here. The viewer's own 117 chain (Shaders/Ocean117.hlsl)
			// writes its field in PATCH space (the FFT grid covers the patch directly), so the matching
			// scale is 1/patch; with 0.125 the surface sampled the 512^2 map 256x too densely, every
			// vertex read an unrelated wave and the sea shattered into shards (reproduced 2026-11-16).
			1f / patchLength,
			1f / 1024f,
			patchLength * 0.001953125f * 2f,
			new Vector3(35f, 39f, 46f),
			new Vector3(0.45f, 0.23f, 1.09f),
			new Vector3(2f, 2.2f, 2.6f),
			2.6f,
			35f,
			320f,
			windDirection,
			sceneSeconds);
		OceanSpectrum117? spectrum = OceanSpectrum117.From(ambient, block);
		if (spectrum == null)
		{
			return null;
		}
		Console.WriteLine(
			$"water    fft 117 chain: patch {block.PatchLength:0} m  cChoppyScale {block.ChoppyScale:0.###} (= <OffshoreWaveChoppiness>)  seed {block.Seed} (= <WaveSeed>, raw)  displacementScale {block.DisplacementScale:0.########}  uvScale {block.UVScale:0.####}  (the Phillips cWaveAmplitude/cWaveWindSpeed/cWaveWindDamping slots are unused: the 117 spectrum writes H(0) directly)");
		return block with { Spectrum117 = spectrum };
	}
}
