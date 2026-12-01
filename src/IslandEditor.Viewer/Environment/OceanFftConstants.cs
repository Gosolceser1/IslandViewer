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

	/// <summary><c>Ocean_AdvanceWaveTime</c> <c>0x141daa5b0</c>: <c>+= frameMs/1000 * 0.1</c>, i.e. 0.1 per second.</summary>
	/// Read from Anno1800.exe: frame ms (clock +0x3c) DIVSS [0x14550df10] (1000, ms -> s) at 0x141daa5da, MULSS [0x14550d580]
	/// at 0x141daa5e2, so the per-second rate is [0x14550d580] x 1000 / [0x14550df10]; skipped while [[0x1462d7748]+0x388] (pause) is set.
	public static float WaveTimeScale { get; } =
		IslandEditor.Core.Games.EngineConstant.Float(0x14550d580, "OceanWaveTimeRate")
		* 1000f / IslandEditor.Core.Games.EngineConstant.Float(0x14550df10, "EngineMsPerSecond");

	/// <summary><c>cWaveTime</c>: 0.1 x elapsed scene seconds (<c>0x141daa5e2</c> <c>MULSS [0x14550d580]</c>).</summary>
	public float WaveTime => (float)(SceneSeconds * WaveTimeScale);

	/// <summary>
	/// The weather object's initial wind, used when the ambient document has no <c>&lt;WindDirection&gt;</c>.
	/// The weather ctor <c>sub_141e73650</c> (which also sets the global <c>0x1462bc7c8</c>) stores
	/// <c>MOV qword [rdi+0x2c], imm32</c> at <c>0x141e7376a</c> (48 C7 47 2C imm32). The sign-extended imm32 gives
	/// +0x2c = imm (1.0) and +0x30 = its high half (0). Read from Anno1800.exe. The runtime wind simulation that later
	/// overwrites it is not reproduced.
	/// </summary>
	public static Vector2 ViewerWindDirection { get; } = ReadWeatherInitialWind();

	private static Vector2 ReadWeatherInitialWind()
	{
		byte[]? code = IslandEditor.Core.Games.GameExecutable.Anno1800?.Read(0x141e7376a, 8, out _);
		if (code is not [0x48, 0xC7, 0x47, 0x2C, ..])
		{
			Log.NotFound("NF-ENGINE-CONSTANT", "WeatherInitialWind", "0x141e7376a is not MOV qword [rdi+0x2c], imm32 - the weather ctor's initial wind cannot be read");
			return new Vector2(float.NaN);
		}
		int imm = BitConverter.ToInt32(code, 4);
		long extended = imm; // MOV r/m64, imm32 sign-extends
		return new Vector2(BitConverter.Int32BitsToSingle((int)extended), BitConverter.Int32BitsToSingle((int)(extended >> 32)));
	}

	/// <summary>
	/// Builds the block from the island's ambient <c>&lt;Water&gt;</c> fields, or reports which
	/// one is missing and returns <c>null</c>. The five preset fields are exactly the ones the exe
	/// reads (<c>OceanSim_SetDescFFT</c> <c>0x141c65b50</c>, sim <c>+0x4c..+0x5c</c>).
	/// </summary>
	public static OceanFftConstants? From(AmbientWater ambient, double sceneSeconds)
	{
		string source = ambient.Path ?? "the ambient document";
		// Anno 117's <CoastalWave*>/<OffshoreWave*> vocabulary is read by the ambient reader, but its
		// ocean spectrum is removed together with the viewer ocean path; the chain cannot run on it.
		if (ambient.WaveAmplitude is null && (ambient.CoastalWaveFetch is not null || ambient.OffshoreWaveFetch is not null))
		{
			Log.NotFound("NF-WATER-FFT", "water.fft.117", "the 117 wave vocabulary is present but the 117 ocean spectrum is removed with the viewer ocean path; no FFT chain runs");
			return null;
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

		// The ocean parameter block P (watermgr+0x4680), read from Anno1800.exe: sub_141ec2550 builds it from .rdata
		// 0x14550f780 (P[0..3]) 0x14550f7e0 (P[4..7]) 0x14550f1f0 (P[8..11]) 0x14550d610 (P[12]) 0x14550d894 (P[13]); the cbOceanFFT
		// writer sub_141daaf70 (0x141dab2a0..) maps it: amplitude P[5..7], octave P[11..13], gradient P[8..10], size P[3],
		// texelLengthX2 = P[0] * [0x14550d46c] * 2, uvScale = 1 / (P[0] * P[1]), gridLen = [0x14550ded0] / P[0],
		// displacementScale = P[1], uvOffset = imm32 at 0x141dab2f8 (MOV [RDI+0xd0], imm at 0x141dab2f2).
		static float P(ulong address, string name) => IslandEditor.Core.Games.EngineConstant.Float(address, name);
		// The seed multiply is code, not data: 0x141d1836d = 8D 0C rr (LEA ecx,[rax+rax*2^ss]) then 03 C9 (ADD ecx,ecx),
		// so the scale is (1 + 2^ss) * 2, read from the SIB byte's scale field.
		static float SeedScale()
		{
			byte[]? code = IslandEditor.Core.Games.GameExecutable.Anno1800?.Read(0x141d1836d, 5, out _);
			if (code is not [0x8D, 0x0C, var sib, 0x03, 0xC9] || (sib & 7) != 0 || ((sib >> 3) & 7) != 0)
			{
				Log.NotFound("NF-ENGINE-CONSTANT", "OceanSeedScale", "0x141d1836d is not LEA ecx,[rax+rax*s]; ADD ecx,ecx - the seed scale cannot be read");
				return float.NaN;
			}
			return (1 + (1 << (sib >> 6))) * 2;
		}
		float patchLength = P(0x14550f780, "OceanP0PatchLength");
		float displacementScale = P(0x14550f784, "OceanP1DisplacementScale");
		float uvOffset = IslandEditor.Core.Games.GameExecutable.Anno1800?.Float(0x141dab2f8, out _) ?? float.NaN;
		Vector2 windDirection = ambient.WindDirection ?? ViewerWindDirection;
		OceanFftConstants block = new(
			patchLength,
			// cbHeightMapInit writer sub_141d18260 (0x141d1833d..): amplitude = P[0x13] * [0x14550d410] (MULSS 0x141d1834b),
			// wind P[0x14], damping P[0x15], minSize P[0x16], seed = P[0x17] * 10 (LEA ecx,[rax+rax*4]; ADD ecx,ecx at 0x141d1836d).
			// P[0x13..0x15,0x17] are overwritten from the water manager's ambient <Water> copy (sub_141d17630);
			// P[0x16] keeps its init value: sub_141ec2550 MOVAPS [0x14550f820] -> P+0x4c..+0x58, so minSize = [0x14550f82c].
			amplitude * P(0x14550d410, "OceanAmplitudeScale"),
			windSpeed,
			damping,
			P(0x14550f82c, "OceanMinWaveSize"),
			(uint)Math.Clamp(seed * SeedScale(), 1f, 4e9f),
			choppy,
			P(0x14550ded0, "OceanFftMapSize") / patchLength, // cGridLen = [0x14550ded0] / P[0]
			displacementScale,
			1f / (patchLength * displacementScale), // 0x141dab309
			uvOffset,                            // imm32 at 0x141dab2f8
			patchLength * P(0x14550d46c, "OceanTexelLengthFactor") * 2f, // 0x141dab2c5 MULSS [0x14550d46c]
			new Vector3(P(0x14550f7e4, "OceanP5"), P(0x14550f7e8, "OceanP6"), P(0x14550f7ec, "OceanP7")),  // cPerlinAmplitude = P[5..7]
			new Vector3(P(0x14550f1fc, "OceanP11"), P(0x14550d610, "OceanP12"), P(0x14550d894, "OceanP13")), // cPerlinOctave = P[11..13]
			new Vector3(P(0x14550f1f0, "OceanP8"), P(0x14550f1f4, "OceanP9"), P(0x14550f1f8, "OceanP10")),  // cPerlinGradient = P[8..10]
			P(0x14550f78c, "OceanP3PerlinSize"),  // cPerlinSize = P[3]
			P(0x14550dd64, "OceanPatchBlendBegin"), // PATCH_BLEND_BEGIN define, ocean loader sub_141daa620 MOVSS 0x141daa8e5
			P(0x14550de88, "OceanPatchBlendEnd"),   // PATCH_BLEND_END define, MOVSS 0x141daa923
			windDirection,
			sceneSeconds);
		Console.WriteLine(
			$"water    fft cbOceanFFT: patch {block.PatchLength:0}  amplitude {block.WaveAmplitude:0.0########} (= <WaveAmplitude> {amplitude:0.####} x [0x14550d410])  wind {block.WindSpeed:0.##}  damping {block.WindDamping:0.###}  seed {block.Seed} (= <WaveSeed> {seed:0.###} x SeedScale 0x141d1836d)  choppy {block.ChoppyScale:0.###}");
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
				$"water fft: {source} carries no <WindDirection> (the field ships in 7 of the 116 extracted ambient documents, always just above <WindStrength>; absence means the exe reads a live wind simulation at weather [+0x2c,+0x30] that is in no file), so cWindDirection is the weather object's initial wind read from Anno1800.exe (ctor sub_141e73650 MOV [rdi+0x2c] at 0x141e7376a; live value = (cos, sin) of game-state angle +0xbc8 in sub_141e73f10, angle source NOT FOUND) (+1, 0). It is neutral in the shader's use: Phillips reads it only as Kcos = dot(K, W), so a unit vector keeps the spectrum's amplitude scale (zero would cancel every wave, and a non-unit vector would rescale the amplitude through Kcos^2) and only the crest direction is a viewer choice - the wave crests run along +x instead of the session's wind",
				Confidence.Unknown, "0x141e67ff3", "docs/anno1800/engine/ANNO1800-CBPERFRAME-FILL.md:61");
		}
		return block;
	}

	}
