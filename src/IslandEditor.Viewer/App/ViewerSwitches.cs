using System;
using System.Collections.Generic;

namespace IslandEditor.Viewer;

/// <summary>
/// The viewer's environment switches, read once and named in one place. Each switch selects a diagnostic
/// A/B arm, never a shipped value: the game data supplies the content, and a switch only decides which
/// code path is exercised on this run. The definitions table exists so a non-default switch can be
/// reported at startup instead of silently changing a frame.
/// </summary>
internal static class ViewerSwitches
{
	internal enum Kind
	{
		Feature,
		Diagnostic,
	}

	internal readonly record struct Definition(string Name, bool DefaultOn, Kind Kind, string Purpose);

	private static readonly Definition[] BooleanSwitches =
	[
		new("ISLAND_NO_WATER_FFT", false, Kind.Diagnostic, "ocean simulation off, the sea keeps the shipped small-wave volumes"),
		new("ISLAND_NO_WATER_SURF", false, Kind.Diagnostic, "csPhysicalWaves surf step off"),
		new("ISLAND_NO_WATER_REFLECTION", false, Kind.Diagnostic, "no reflection targets and no mirrored terrain pass"),
		new("ISLAND_NO_WATER_SHADOW", false, Kind.Diagnostic, "water shadow term off"),
		new("ISLAND_NO_WATER_CAUSTICS", false, Kind.Diagnostic, "cCausticsIntensity zeroed"),
		new("ISLAND_WATER_CAUSTIC_VIEW", false, Kind.Diagnostic, "surface outputs the caustic intensity as grey"),
		new("ISLAND_WATER_SURF_VIEW", false, Kind.Diagnostic, "surface outputs the surf data"),
		new("ISLAND_WATER_QUAD", false, Kind.Diagnostic, "single camera-centred quad instead of the patch cascade"),
		new("ISLAND_WATER_DRYCULL", false, Kind.Diagnostic, "re-enables the mask dry-patch cull test"),
		new("ISLAND_WATER_GRID_STATS", false, Kind.Diagnostic, "per-channel distribution of a water grid"),
		new("ISLAND_WATER_SURF_READBACK", false, Kind.Diagnostic, "copies the surf state and normals map to a readback buffer"),
		new("ISLAND_WATER_SURF_THROTTLE", false, Kind.Diagnostic, "steps the surf at most once per the shipped interval"),
		new("ISLAND_WATER_SURF_NO_SPAWN", false, Kind.Diagnostic, "drops the object-contact and coast spawn"),
		new("ISLAND_WATER_SURF_NO_COAST", false, Kind.Diagnostic, "drops the coast and beach spawn"),
		new("ISLAND_WATER_SURF_NO_CONTACT", false, Kind.Diagnostic, "drops the object-contact spawn"),
		new("ISLAND_WATER_FFT_READBACK", false, Kind.Diagnostic, "copies every FFT chain intermediate to a readback buffer"),
		new("ISLAND_WATER_NO_DISPLACEMENT", false, Kind.Diagnostic, "binds the neutral displacement map"),
		new("ISLAND_WATER_NO_GRADIENTS", false, Kind.Diagnostic, "binds the neutral gradient maps"),
		new("ISLAND_WATER_117_NO_SMALL", false, Kind.Diagnostic, "does not bind the small-wave gradient block (117)"),
		new("ISLAND_OCEAN117_CPU", false, Kind.Diagnostic, "integrates the 117 spectrum on the CPU"),
		new("ISLAND_OCEAN117_COMPARE", false, Kind.Diagnostic, "compares the 117 GPU chain against the CPU field"),
		new("ISLAND_NO_WATERFALLS", false, Kind.Diagnostic, "skips the waterfall pass"),
		new("ISLAND_NO_WATERFALL_MOVIES", false, Kind.Diagnostic, "treats a waterfall movie stream as unresolved"),
		new("ISLAND_WATERFALL_NO_SOFT", false, Kind.Diagnostic, "waterfall A/B arm without the soft-particle fade"),
		new("ISLAND_WATERFALL_NO_LIGHTING", false, Kind.Diagnostic, "waterfall A/B arm with the pre-port shading"),
		new("ISLAND_WATERFALL_NO_VOLUMELINE", false, Kind.Diagnostic, "draws LineType-1 emitters as quads, not as the marching volume line"),
		new("ISLAND_WATERFALL_OLD_SCALE", false, Kind.Diagnostic, "pre-fix view-aligned waterfall scale"),
		new("ISLAND_WATERFALL_NODEPTH", true, Kind.Diagnostic, "disables the waterfall depth test"),
	];

	private static readonly string[] TextSwitches =
	[
		"ISLAND_WATER_SURF_DUMP",
		"ISLAND_WATER_REFLECTION_DUMP",
	];

	private static readonly Dictionary<string, string?> Values = new(StringComparer.Ordinal);

	static ViewerSwitches()
	{
		foreach (Definition definition in BooleanSwitches)
		{
			Values[definition.Name] = Environment.GetEnvironmentVariable(definition.Name);
		}
		foreach (string name in TextSwitches)
		{
			Values[name] = Environment.GetEnvironmentVariable(name);
		}
	}

	private static bool One(string name) => string.Equals(Values[name], "1", StringComparison.Ordinal);

	private static string? Text(string name) => Values[name];

	public static bool NoWaterFft => One("ISLAND_NO_WATER_FFT");

	public static bool NoWaterSurf => One("ISLAND_NO_WATER_SURF");

	public static bool NoWaterReflection => One("ISLAND_NO_WATER_REFLECTION");

	public static bool NoWaterShadow => One("ISLAND_NO_WATER_SHADOW");

	public static bool NoWaterCaustics => One("ISLAND_NO_WATER_CAUSTICS");

	public static bool WaterCausticView => One("ISLAND_WATER_CAUSTIC_VIEW");

	public static bool WaterSurfView => One("ISLAND_WATER_SURF_VIEW");

	public static bool WaterQuad => One("ISLAND_WATER_QUAD");

	public static bool WaterDryCull => One("ISLAND_WATER_DRYCULL");

	public static bool WaterGridStats => One("ISLAND_WATER_GRID_STATS");

	public static bool WaterSurfReadback => One("ISLAND_WATER_SURF_READBACK");

	public static bool WaterSurfThrottle => One("ISLAND_WATER_SURF_THROTTLE");

	public static bool WaterFftReadback => One("ISLAND_WATER_FFT_READBACK");

	public static bool WaterNoDisplacement => One("ISLAND_WATER_NO_DISPLACEMENT");

	public static bool WaterNoGradients => One("ISLAND_WATER_NO_GRADIENTS");

	public static bool Water117NoSmall => One("ISLAND_WATER_117_NO_SMALL");

	public static bool Ocean117Cpu => One("ISLAND_OCEAN117_CPU");

	public static bool Ocean117Compare => One("ISLAND_OCEAN117_COMPARE");

	public static bool NoWaterfalls => One("ISLAND_NO_WATERFALLS");

	public static bool NoWaterfallMovies => One("ISLAND_NO_WATERFALL_MOVIES");

	public static bool WaterfallNoSoft => One("ISLAND_WATERFALL_NO_SOFT");

	public static bool WaterfallNoLighting => One("ISLAND_WATERFALL_NO_LIGHTING");

	public static bool WaterfallNoVolumeLine => One("ISLAND_WATERFALL_NO_VOLUMELINE");

	public static bool WaterfallOldScale => One("ISLAND_WATERFALL_OLD_SCALE");

	/// <summary><c>ISLAND_WATERFALL_NODEPTH</c> disables the depth test, so the depth is on by default.</summary>
	public static bool WaterfallDepth => !One("ISLAND_WATERFALL_NODEPTH");

	/// <summary>The surf A/B arm as the constant the shader reads: 3 = no spawn, 2 = no coast, 1 = no contact.</summary>
	public static int SurfFlags =>
		One("ISLAND_WATER_SURF_NO_SPAWN") ? 3 :
		One("ISLAND_WATER_SURF_NO_COAST") ? 2 :
		One("ISLAND_WATER_SURF_NO_CONTACT") ? 1 : 0;

	public static string? SurfDumpPath => Text("ISLAND_WATER_SURF_DUMP");

	public static string? ReflectionDumpPath => Text("ISLAND_WATER_REFLECTION_DUMP");

	/// <summary>Reports every switch that is not at its default; called once when the viewer starts.</summary>
	public static void ReportNonDefaults()
	{
		foreach (Definition definition in BooleanSwitches)
		{
			bool on = One(definition.Name);
			if (on == definition.DefaultOn)
			{
				continue;
			}
			Log.Info("switch." + definition.Name.ToLowerInvariant(), $"{definition.Name}={(on ? "1" : "0")} ({definition.Kind}) - {definition.Purpose}");
		}
		foreach (string name in TextSwitches)
		{
			if (Values[name] is { Length: > 0 } value)
			{
				Log.Info("switch." + name.ToLowerInvariant(), $"{name}={value} (Diagnostic)");
			}
		}
	}
}
