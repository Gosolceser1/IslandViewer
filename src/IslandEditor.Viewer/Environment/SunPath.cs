using System.Numerics;

namespace IslandEditor.Viewer;

/// <summary>
/// The engine's sun path, <c>0x141c719f0</c> (<c>141c71d1c..141c71fa9</c>): turns the ambient document's
/// <c>&lt;LightDirection&gt;</c> by the day or night progress. Mid-day (progress 0.5) is the authored vector.
/// Constants from the exe: <c>0x14550d938</c> π/2, <c>0x14550df30</c> 1440, <c>0x14550db50</c> π,
/// <c>0x14550d5d4</c> π/20, <c>0x14550e10c</c> -π/8 (docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md section 8b).
/// </summary>
internal static class SunPath
{
	private const float HalfPi = MathF.PI / 2f;
	private const float Elevation = MathF.PI / 20f;
	private const float CappedElevation = -MathF.PI / 8f;
	private const float Steps = 1440f;

	/// <summary>
	/// The day progress of a renderer time of day: <c>(t - 0.25) / 0.5</c>, null outside the day. INFERRED
	/// from a live sun height (section 8c); the writer of <c>[state+0x4cfc]</c> is not recovered.
	/// </summary>
	internal static float? DayProgress(float timeOfDay)
	{
		float progress = (timeOfDay - 0.25f) / 0.5f;
		return progress is >= 0f and <= 1f ? progress : null;
	}

	/// <summary>
	/// <c>Capped</c> is <c>CAmbientSettings+0x6d4</c>, quantised to 1440 steps with the -π/8 limit;
	/// <c>Uncapped</c> is <c>+0x6ec</c>, with neither.
	/// </summary>
	internal static (Vector3 Capped, Vector3 Uncapped) Evaluate(Vector3 document, float progress, bool isDay)
	{
		float azimuth = MathF.Atan2(document.Z, document.X);
		float elevation = HalfPi - MathF.Acos(document.Y / document.Length()) - Elevation;
		float sign = isDay ? 1f : -1f;
		float quantised = MathF.Floor(progress * Steps + 0.5f) / Steps * MathF.PI;
		float exact = progress * MathF.PI;

		Vector3 capped = Direction(
			azimuth + sign * HalfPi * MathF.Cos(quantised),
			HalfPi - MathF.Min(CappedElevation, MathF.Sin(quantised) * elevation + Elevation));
		Vector3 uncapped = Direction(
			azimuth + sign * HalfPi * MathF.Cos(exact),
			HalfPi - (MathF.Sin(exact) * elevation + Elevation));
		return (capped, uncapped);
	}

	private static Vector3 Direction(float azimuth, float polar)
	{
		float sinPolar = MathF.Sin(polar);
		return new Vector3(MathF.Cos(azimuth) * sinPolar, MathF.Cos(polar), MathF.Sin(azimuth) * sinPolar);
	}
}
