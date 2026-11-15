using System.Numerics;

namespace IslandEditor.Viewer;

/// <summary>The pure cbScattering packing math of FUN_141da2ef0.</summary>
internal sealed partial class SkyAtmosphere
{
	// FUN_141da2ef0 (0x141da310d-0x141da31f0): every colour is powf(x, 2.2) (0x14550da78)
	// before upload; the shader works in linear light.
	internal static Vector3 Pow22(Vector3 c) => new(MathF.Pow(MathF.Max(c.X, 0f), 2.2f), MathF.Pow(MathF.Max(c.Y, 0f), 2.2f), MathF.Pow(MathF.Max(c.Z, 0f), 2.2f));

	/// <summary>+0xf0/+0xf8: horizonFalloff * (1, 0.9, 0.75).</summary>
	internal static Vector3 PackHorizonFalloff(float horizonFalloffValue) => new Vector3(horizonFalloffValue, horizonFalloffValue * 0.9f, horizonFalloffValue * 0.75f);

	/// <summary>+0x120..+0x128: max(state+0x804, 0.01) * (1, 0.9, 0.75).</summary>
	internal static Vector3 PackDistanceFalloff(float falloffValue) => new Vector3(MathF.Max(falloffValue, 0.01f), MathF.Max(falloffValue, 0.01f) * 0.9f, MathF.Max(falloffValue, 0.01f) * 0.75f);

	/// <summary>
	/// +0x11c: the measured sun factor when <c>&lt;SunEnabled&gt;</c>, else 0 (FUN_141da2ef0:
	/// cbScattering+0x4C = 0 when the state byte +0x854 is 0).
	/// </summary>
	internal static float PackSunFactor(float? sunEnabled) => sunEnabled is > 0f ? MeasuredSunFactor : 0f;
}
