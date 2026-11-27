using System;
using System.Numerics;

namespace IslandEditor.Viewer.Water;

/// <summary>
/// The Anno 117 ocean surface's band blend, ported from the shipped source
/// <c>data/shaders/include/functions_water.fxh</c>:
/// <list type="bullet">
/// <item><c>ComputeFFTBlendInfo</c> (:343-407) — the four band factors and the two-simulation split;</item>
/// <item><c>GetSimulationFade</c> (:255-266) — <c>saturate((coastDist - cOffshoreDistance) /
/// cOffshoreTransitionDist)</c>;</item>
/// <item>the constants <c>BAND1..3_FADEOUT_DIST</c> (<c>constants_water.fxh:19-21</c>) and
/// <c>METERS_PER_WORLD_UNIT</c> / <c>WORLD_UNITS_PER_M</c> (<c>defines.fxh:27-28</c>).</item>
/// </list>
///
/// <para>
/// This is the rule the shipped surface uses to combine two simulations (Sim0 = coastal, Sim1 =
/// offshore) over four wave bands: band 0 is always full strength, bands 1..3 fade out with the camera's
/// horizontal distance at 3750 / 1450 / 200 m, every band then fades with water depth to stop large
/// waves clipping through islands, and finally the two simulations cross-fade with the coast distance.
/// The build's render path does not consume it yet (it blends with the 1800 <c>PATCH_BLEND</c> band);
/// this type is the recovered rule, unit-tested against the shipped constants, and is what the 117
/// water constant block will carry.
/// </para>
///
/// <para>
/// The captured band patch dims are <b>2521 / 1201 / 211 / 31</b> m (frame 12088). They are captured
/// values, not file data, and are labelled as such by <see cref="CapturedFrom"/>.
/// </para>
/// </summary>
public readonly record struct OceanBlend117(
	Vector4 BandPatchDims,
	float OffshoreDistance,
	float OffshoreTransitionDist)
{
	/// <summary>`BAND1_FADEOUT_DIST` — <c>constants_water.fxh:19</c>.</summary>
	public const float Band1FadeoutDistance = 3750f;

	/// <summary>`BAND2_FADEOUT_DIST` — <c>constants_water.fxh:20</c>.</summary>
	public const float Band2FadeoutDistance = 1450f;

	/// <summary>`BAND3_FADEOUT_DIST` — <c>constants_water.fxh:21</c>.</summary>
	public const float Band3FadeoutDistance = 200f;

	/// <summary>`NUM_OCEAN_BANDS` — four bands, two simulations (texture array slices 0..3 and 4..7).</summary>
	public const int Bands = 4;

	/// <summary>`METERS_PER_WORLD_UNIT` — <c>defines.fxh:27</c>.</summary>
	public const float MetersPerWorldUnit = 4f;

	/// <summary>`WORLD_UNITS_PER_M` — <c>defines.fxh:28</c>.</summary>
	public const float WorldUnitsPerMeter = 0.25f;

	/// <summary>The captured quartet (frame 12088); capture-only data, reported as such.</summary>
	public const string CapturedFrom = "capture 12088 cBand0..3PatchDims = 2521 / 1201 / 211 / 31 m";

	/// <summary>The patch dims the engine binds for the captured frame (capture-only values).</summary>
	public static Vector4 CapturedBandPatchDims { get; } = new(2521f, 1201f, 211f, 31f);

	/// <summary>`coastDist <= -5` zeroes every factor: this is how the shipped surface keeps waves off lakes near shores (`:352-358`).</summary>
	public const float NoWaveCoastDepth = -5f;

	/// <summary>
	/// `ComputeFFTBlendInfo` (:343-407). Returns the four per-simulation factors; <paramref name="coastDistance"/>
	/// is the shipped <c>cTerrainSDF</c> sample (class 9 in this build — the caller passes what it has and
	/// reports when it has nothing), <paramref name="cameraDistance2D"/> the horizontal camera distance,
	/// <paramref name="waterDepth"/> the water-info depth.
	/// </summary>
	public (Vector4 Sim0, Vector4 Sim1) ComputeFactors(float cameraDistance2D, float waterDepth, float coastDistance)
	{
		if (coastDistance <= NoWaveCoastDepth)
		{
			return (Vector4.Zero, Vector4.Zero);
		}

		Vector4 sim0 = Vector4.One;
		sim0.Y = BandFade(cameraDistance2D, Band1FadeoutDistance);
		sim0.Z = BandFade(cameraDistance2D, Band2FadeoutDistance);
		sim0.W = BandFade(cameraDistance2D, Band3FadeoutDistance);

		// :372-385 - each band fades out at its own water depth so a large wave cannot clip through terrain.
		float depth0 = Lerp(0.12f, 1f, SmoothStep(0f, 0.80f, waterDepth));
		float depth1 = Lerp(0.40f, 1f, SmoothStep(0f, 0.40f, waterDepth));
		sim0.X *= depth0;
		sim0.Y *= depth1;
		// bands 2 and 3 keep depthFactor 1.

		// :388-401 - the two simulations cross-fade with the distance from the closest shore.
		float fade = GetSimulationFade(coastDistance);
		Vector4 sim1 = sim0;
		return (sim0 * (1f - fade), sim1 * fade);
	}

	/// <summary>
	/// `GetSimulationFade` (:255-266): <c>saturate((coastDist - cOffshoreDistance) / cOffshoreTransitionDist)</c>.
	/// The shipped comment names the unsimplified form it replaces: <c>Remap(coastDist, cOffshoreDistance,
	/// cOffshoreDistance + cOffshoreTransitionDist, 0, 1)</c>.
	/// </summary>
	public float GetSimulationFade(float coastDistance)
	{
		if (OffshoreTransitionDist == 0f)
		{
			// The shipped expression divides by it; a document that declares 0 cannot produce a finite fade
			// and the viewer reports it rather than inventing a denominator.
			return 0f;
		}
		return Saturate((coastDistance - OffshoreDistance) / OffshoreTransitionDist);
	}

	/// <summary>`saturate(1 - camDist2D / fadeoutDist)` for a band being closer than its fade-out distance, else 0.</summary>
	public static float BandFade(float cameraDistance2D, float fadeoutDistance)
	{
		if (fadeoutDistance <= 0f)
		{
			return 0f;
		}
		return Saturate(1f - (cameraDistance2D / fadeoutDistance));
	}

	private static float Saturate(float value) => Math.Clamp(value, 0f, 1f);

	private static float Lerp(float a, float b, float t) => a + ((b - a) * t);

	// HLSL smoothstep: t = saturate((x - edge0) / (edge1 - edge0)); t * t * (3 - 2 t).
	private static float SmoothStep(float edge0, float edge1, float x)
	{
		float t = Saturate((x - edge0) / (edge1 - edge0));
		return t * t * (3f - (2f * t));
	}
}

