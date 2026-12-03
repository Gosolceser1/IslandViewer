using System;
using System.Collections.Generic;
using System.Globalization;
using IslandEditor.Core;
using IslandEditor.Core.Logging;
using IslandEditor.Core.Performance;

using IslandEditor.Rendering;

namespace IslandEditor.Rendering;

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
		new("ISLAND_NO_WATER_REFLECTION", false, Kind.Diagnostic, "no reflection targets and no mirrored terrain pass"),
		new("ISLAND_NO_WATER_SHADOW", false, Kind.Diagnostic, "water shadow term off"),
		new("ISLAND_NO_WATER_CAUSTICS", false, Kind.Diagnostic, "cCausticsIntensity zeroed"),
		new("ISLAND_WATER_CAUSTIC_VIEW", false, Kind.Diagnostic, "surface outputs the caustic intensity as grey"),
		new("ISLAND_WATER_SURF_VIEW", false, Kind.Diagnostic, "surface outputs the surf data"),
			new("ISLAND_WATER_DRYCULL", false, Kind.Diagnostic, "re-enables the mask dry-patch cull test"),
		new("ISLAND_WATER_DRY_OFF", false, Kind.Diagnostic, "no dry-patch cull (A/B arm; the default classifies a patch from the island's own terrain heights)"),
		new("ISLAND_WATER_GRID_STATS", false, Kind.Diagnostic, "per-channel distribution of a water grid"),
		new("ISLAND_WATER_SURF_READBACK", false, Kind.Diagnostic, "copies the surf state and normals map to a readback buffer"),
		new("ISLAND_WATER_SURF_THROTTLE", false, Kind.Diagnostic, "steps the surf at most once per the shipped interval"),
		new("ISLAND_WATER_SURF_NO_SPAWN", false, Kind.Diagnostic, "drops the object-contact and coast spawn"),
		new("ISLAND_WATER_SURF_NO_COAST", false, Kind.Diagnostic, "drops the coast and beach spawn"),
		new("ISLAND_WATER_SURF_NO_CONTACT", false, Kind.Diagnostic, "drops the object-contact spawn"),
		new("ISLAND_WATER_WORLD_UV", false, Kind.Diagnostic, "world-anchored FFT/perlin uv for the shipped surface (no per-patch phase reset); A/B for the measured patch-boundary seams"),
		new("ISLAND_CAMERA_TERRAIN_CONSTRAINT", true, Kind.Feature, "the engine's camera terrain rule (sub_1413e46c0 / sub_1413e6020): a camera step whose eye would be below ground + camera.xml MinFromHeight, or whose view ray meets the ground within MinTerrainDistance, is refused; 0 flies free for inspection"),
		new("ISLAND_WATER_FFT_READBACK", false, Kind.Diagnostic, "copies every FFT chain intermediate to a readback buffer"),
	new("ISLAND_WATER_SHADER_PROBE", false, Kind.Diagnostic, "prints the shipped water_ocean surface techniques, passes and RDEF bindings"),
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
		new("ISLAND_WATERFALL_NODEPTH", false, Kind.Diagnostic, "disables the waterfall depth test"),
		new("ISLAND_NO_DECALS", false, Kind.Diagnostic, "skips the decal pass"),
		new("ISLAND_GPU_TIMERS", true, Kind.Diagnostic, "prints the per-pass GPU spans"),
		new("ISLAND_MODEL_ANIM", true, Kind.Feature, "play a MODEL's shipped .rdm clip on its skinned palette (off = rest pose, the A/B arm)"),
		new("ISLAND_OPEN_SETTINGS", false, Kind.Diagnostic, "opens the settings panel on the first frame"),
		new("ISLAND_PROP_DEBUG", false, Kind.Diagnostic, "debug shader source for the prop pass"),
		new("ISLAND_SCATTERING_LIVE_START", false, Kind.Diagnostic, "starts the scattering live view at the far plane"),
		new("ISLAND_SCATTERING_BINARYCOLS", false, Kind.Diagnostic, "reads the scattering table's binary column instead of its by-name column"),
		new("ISLAND_CLOUD_SHADOW_OFF", false, Kind.Diagnostic, "turns the cloud shadow term off"),
		new("ISLAND_RIVER_CHORD", false, Kind.Diagnostic, "uses the river chord strip instead of the fan"),
		new("ISLAND_NO_BAKE", false, Kind.Diagnostic, "skips the terrain bake"),
		new("ISLAND_TERRAIN_LOD_FLOOR", false, Kind.Diagnostic, "floors the terrain LOD height at 1200 instead of capping it"),
		new("ISLAND_TERRAIN_ABSADAPT", true, Kind.Feature, "ABSOLUTE_TERRAIN_ADAPTION parts take y = h + 0.01 (off = the pre-fix A/B arm)"),
		new("ISLAND_DCLUSTER", false, Kind.Feature, "enables the distance-cluster builds"),
		new("ISLAND_GAME_SHADERS", false, Kind.Feature, "uses the shipped compiled shaders instead of the viewer's HLSL"),
		new("ISLAND_SHIPPED_INLAND", true, Kind.Feature, "draws inland water through the shipped effect"),
		new("ISLAND_SHIPPED_INLAND_SSR", false, Kind.Feature, "opt-in SSR; off because cScreenReflectEnabled/ResFactor come from a settings object whose writer is NOT FOUND, so frame 100367's 1/0.5 are not used"),
		new("ISLAND_SHIPPED_MODELPBR", true, Kind.Feature, "draws model_pbr props through the shipped effect"),
		new("ISLAND_SHIPPED_CLOTH", true, Kind.Feature, "draws .cfg CLOTH parts through the compiled cloth.fx Default technique at their rest pose"),
		new("ISLAND_SHIPPED_PLANTS", true, Kind.Feature, "draws plants through the shipped effect"),
		new("ISLAND_SHIPPED_GRASS", true, Kind.Feature, "draws grass through the shipped effect"),
		new("ISLAND_SHIPPED_TERRAIN", true, Kind.Feature, "draws terrain with the shipped TerrainDefault pass (the game shader: vsTerrain/hsTerrain/dsTerrain/psTerrain); the viewer Terrain.hlsl is the A/B arm when set to 0"),
		new("ISLAND_SHIPPED_BAKE", false, Kind.Feature, "runs the shipped terrain bake instead of the viewer's"),
		new("ISLAND_SHIPPED_SKY", true, Kind.Feature, "draws the sky with the shipped sky.fx SkyBoxAtmosphere on the engine dome (sub_141dc2670); the viewer's SkyShader port is the A/B arm when set to 0"),
	];

	private static readonly string[] TextSwitches =
	[
		"ISLAND_WATER_SURF_DUMP",
		"ISLAND_WATER_TIER",
		"ISLAND_WATER_REFLECTION_DUMP",
		"ISLAND_OCEAN_TAG",
		"ISLAND_DIAG_RESIZE",
		"ISLAND_ORBIT_CAPTURE",
		"ISLAND_BAKE_TEST",
		"ISLAND_FRAME_SEQUENCE",
		"ISLAND_FRAME_SEQUENCE_DOLLY",
		"ISLAND_FRAME_BENCH",
		"ISLAND_UPLOAD_BATCH_MB",
		"ISLAND_LIGHT_SCALE",
		"ISLAND_PLACEMENT_HIDE",
		"ISLAND_PLACEMENT_NEAR",
		"ISLAND_LSAO_DUMP",
		"ISLAND_PLANT_CONST_DUMP",
		"ISLAND_LOADING_PAINTING",
		"ISLAND_LOADING_CAPTURE",
		"ISLAND_SHIPPED_PSO",
		"ISLAND_SHIPPED_PSO_DUMP",
		"ISLAND_SHIPPED_DIAG",
		// Atmosphere overrides read by PhysicalAtmosphere.ParseOverride; listed here so the startup report
		// names them like every other diagnostic (the 2026-11-28 review: four lookups were outside the registry).
		"ISLAND_117_SUN_STRENGTH",
		"ISLAND_117_MIE_STRENGTH",
	];

	/// <summary>
	/// Environment knobs read outside this table by Core (the terrain scheduler and memory monitor). They keep
	/// their own readers because Core cannot reference this assembly, so the report reads the same names here:
	/// a run that changes them is never silent.
	/// </summary>
	private static readonly (string Name, string Purpose)[] ExternalKnobs =
	[
		(TerrainComputeScheduler.MaxThreadsEnvironmentVariable, "terrain compute thread cap"),
		(TerrainMemoryMonitor.PageBatchEnvironmentVariable, "terrain page import batch size"),
		(TerrainMemoryMonitor.RetainRawPagesEnvironmentVariable, "keeps a page's raw text after import"),
	];

	private static readonly Dictionary<string, string?> Values = new(StringComparer.Ordinal);

	/// <summary>Family switches are dynamic (<c>ISLAND_SHIPPED_&lt;code&gt;</c>), so they are read on first use.</summary>
	private static readonly Dictionary<string, string?> FamilyValues = new(StringComparer.Ordinal);

	private static readonly object FamilyGate = new();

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

	private static bool One(string name) => Values.TryGetValue(name, out string? value) && string.Equals(value, "1", StringComparison.Ordinal);

	private static string? Text(string name) => Values.TryGetValue(name, out string? value) ? value : null;

	/// <summary>The registered text value of <paramref name="name"/>; null when unset or not a registered switch.</summary>
	internal static string? RawText(string name) => Text(name);

	public static bool NoWaterFft => One("ISLAND_NO_WATER_FFT");

	public static bool NoWaterReflection => One("ISLAND_NO_WATER_REFLECTION");

	public static bool NoWaterShadow => One("ISLAND_NO_WATER_SHADOW");

	public static bool NoWaterCaustics => One("ISLAND_NO_WATER_CAUSTICS");

	public static bool WaterCausticView => One("ISLAND_WATER_CAUSTIC_VIEW");

	public static bool WaterSurfView => One("ISLAND_WATER_SURF_VIEW");

	public static bool WaterDryCull => One("ISLAND_WATER_DRYCULL");

	/// <summary>No dry-patch cull at all: the A/B arm that proves the height-cell cull removes no visible pixel.</summary>
	public static bool WaterDryOff => One("ISLAND_WATER_DRY_OFF");

	/// <summary>A MODEL's shipped clip drives its skinned palette (default on); off keeps the rest pose.</summary>
	public static bool ModelAnim => !string.Equals(Text("ISLAND_MODEL_ANIM"), "0", StringComparison.Ordinal);

	public static bool WaterGridStats => One("ISLAND_WATER_GRID_STATS");

	public static bool WaterSurfReadback => One("ISLAND_WATER_SURF_READBACK");

	public static bool WaterSurfThrottle => One("ISLAND_WATER_SURF_THROTTLE");

	public static bool WaterFftReadback => One("ISLAND_WATER_FFT_READBACK");

	/// <summary>Diagnostic <c>ISLAND_WATER_SHADER_PROBE=1</c>: print the shipped <c>water_ocean</c> surface techniques and RDEF bindings.</summary>
	public static bool WaterShaderProbe => One("ISLAND_WATER_SHADER_PROBE");

	/// <summary>Diagnostic <c>ISLAND_WATER_WORLD_UV=1</c>: world-anchored FFT/perlin uv instead of the engine's per-patch local uv.</summary>
	public static bool WaterWorldUv => One("ISLAND_WATER_WORLD_UV");

	/// <summary>Diagnostic <c>ISLAND_CAMERA_TERRAIN_CONSTRAINT=1</c>: apply the shipped camera MinFromHeight/MinTerrainDistance as an elevation clamp.</summary>
	public static bool CameraTerrainConstraint => NotZero("ISLAND_CAMERA_TERRAIN_CONSTRAINT");

	/// <summary>Diagnostic <c>ISLAND_WATER_TIER=0|1|2</c>: forces the engine's Water row (32/64/128 cells) instead of the preset.</summary>
	public static int? WaterTier => Text("ISLAND_WATER_TIER") is { Length: 1 } text && text[0] is >= '0' and <= '2' ? text[0] - '0' : null;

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

	/// <summary>Diagnostic A/B: keep quad waterfall streams on the viewer's own Waterfall.hlsl pass instead of the shipped vsParticle/psParticle.</summary>
	public static bool WaterfallViewerQuads => One("ISLAND_WATERFALL_VIEWER_QUADS");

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

	/// <summary>
	/// DIAGNOSTIC A/B (off by default): <c>ISLAND_OCEAN_TAG=&lt;input&gt;=r,g,b,a</c> binds a 1x1 texture of that value to one
	/// engine-ocean shader input (e.g. <c>cColorBufferCopy=1,0,1,1</c>), so a wrong colour can be attributed to the input
	/// it comes from. It changes the frame on purpose and is printed as a placeholder.
	/// </summary>
	public static string? OceanTag => Text("ISLAND_OCEAN_TAG");

	/// <summary>
	/// DIAGNOSTIC (off by default): <c>ISLAND_DIAG_RESIZE=&lt;warm-up frame&gt;</c> resizes the frame buffers 64 px smaller at that
	/// warm-up frame and back on the next, through the same OnResize a window resize takes, so resize bugs reproduce in a
	/// scripted capture.
	/// </summary>
	public static int? DiagResizeFrame => int.TryParse(Text("ISLAND_DIAG_RESIZE"), out int frame) ? frame : null;

	public static bool NoDecals => One("ISLAND_NO_DECALS");

	/// <summary>The GPU timers are on unless <c>ISLAND_GPU_TIMERS=0</c>.</summary>
	public static bool GpuTimers => !string.Equals(Text("ISLAND_GPU_TIMERS"), "0", StringComparison.Ordinal);

	public static bool OpenSettings => One("ISLAND_OPEN_SETTINGS");

	public static bool PropDebug => One("ISLAND_PROP_DEBUG");

	public static bool ScatteringLiveStart => One("ISLAND_SCATTERING_LIVE_START");

	/// <summary>The scattering table reads the by-name column unless <c>ISLAND_SCATTERING_BINARYCOLS=1</c>.</summary>
	public static bool ScatteringBinaryColumns => One("ISLAND_SCATTERING_BINARYCOLS");

	public static bool CloudShadowOff => One("ISLAND_CLOUD_SHADOW_OFF");

	public static bool RiverChord => One("ISLAND_RIVER_CHORD");

	public static bool NoBake => One("ISLAND_NO_BAKE");

	public static bool TerrainLodFloor => One("ISLAND_TERRAIN_LOD_FLOOR");

	/// <summary><c>ABSOLUTE_TERRAIN_ADAPTION</c> is applied unless <c>ISLAND_TERRAIN_ABSADAPT=0</c> (the A/B arm).</summary>
	public static bool TerrainAbsoluteAdaption => !string.Equals(Text("ISLAND_TERRAIN_ABSADAPT"), "0", StringComparison.Ordinal);

	public static bool DistanceClusters => One("ISLAND_DCLUSTER");

	public static bool GameShaders => One("ISLAND_GAME_SHADERS");

	public static string? OrbitCapture => Text("ISLAND_ORBIT_CAPTURE");

	public static string? BakeTest => Text("ISLAND_BAKE_TEST");

	public static string? FrameSequence => Text("ISLAND_FRAME_SEQUENCE");

	public static float FrameSequenceDolly =>
		float.TryParse(Text("ISLAND_FRAME_SEQUENCE_DOLLY"), NumberStyles.Float, CultureInfo.InvariantCulture, out float step) ? step : 0f;

	public static int? FrameBenchFrames =>
		int.TryParse(Text("ISLAND_FRAME_BENCH"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int frames) ? frames : null;

	public static ulong? UploadBatchMb =>
		ulong.TryParse(Text("ISLAND_UPLOAD_BATCH_MB"), NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong mb) ? mb : null;

	public static float? LightScale =>
		float.TryParse(Text("ISLAND_LIGHT_SCALE"), NumberStyles.Float, CultureInfo.InvariantCulture, out float scale) ? scale : null;

	public static string? PlacementHide => Text("ISLAND_PLACEMENT_HIDE");

	public static string? PlacementNearText => Text("ISLAND_PLACEMENT_NEAR");

	public static bool LsaoDump => Text("ISLAND_LSAO_DUMP") is { Length: > 0 };

	public static string? PlantConstantDump => Text("ISLAND_PLANT_CONST_DUMP");

	public static string? LoadingPainting => Text("ISLAND_LOADING_PAINTING");

	public static string? LoadingCapture => Text("ISLAND_LOADING_CAPTURE");

	public static string? ShippedPipelineSpec => Text("ISLAND_SHIPPED_PSO");

	public static string? ShippedPipelineDump => Text("ISLAND_SHIPPED_PSO_DUMP");

	public static string ShippedDiagnostics => Text("ISLAND_SHIPPED_DIAG") ?? "";

	/// <summary>The shipped-effect families are on unless their switch is <c>0</c>.</summary>
	private static bool NotZero(string name) => !string.Equals(Text(name), "0", StringComparison.Ordinal);

	public static bool ShippedInland => NotZero("ISLAND_SHIPPED_INLAND");

	// Opt-in, not default-on: the engine's cScreenReflectEnabled/ResFactor come from a settings object
	// whose writer is NOT FOUND, so the chain has no game-derived values and does not run unless requested.
	public static bool ShippedInlandSsr => One("ISLAND_SHIPPED_INLAND_SSR");

	public static bool ShippedModelPbr => NotZero("ISLAND_SHIPPED_MODELPBR");

	public static bool ShippedCloth => NotZero("ISLAND_SHIPPED_CLOTH");

	public static bool ShippedPlants => NotZero("ISLAND_SHIPPED_PLANTS");

	public static bool ShippedGrass => NotZero("ISLAND_SHIPPED_GRASS");

	public static bool ShippedTerrain => NotZero("ISLAND_SHIPPED_TERRAIN");

	public static bool ShippedSky => NotZero("ISLAND_SHIPPED_SKY");

	public static bool ShippedBake => One("ISLAND_SHIPPED_BAKE");

	/// <summary>A family that is held back only runs when its own <c>ISLAND_SHIPPED_&lt;code&gt;</c> is <c>1</c>.</summary>
	public static bool ShippedFamilyOnlyWhenOne(string code) => string.Equals(Family(code), "1", StringComparison.Ordinal);

	/// <summary>A family that is released runs unless its own <c>ISLAND_SHIPPED_&lt;code&gt;</c> is <c>0</c>.</summary>
	public static bool ShippedFamilyOnByDefault(string code) => !string.Equals(Family(code), "0", StringComparison.Ordinal);

	private static string? Family(string code)
	{
		string name = "ISLAND_SHIPPED_" + code;
		// A family code that collides with a fixed switch would silently read the fixed switch's value
		// (ISLAND_SHIPPED_TERRAIN did exactly that once). Only a comment held the two apart before; fail
		// instead, so a new family code cannot take over a fixed switch.
		foreach (Definition definition in BooleanSwitches)
		{
			if (string.Equals(definition.Name, name, StringComparison.Ordinal))
			{
				throw new InvalidOperationException($"shipped family code '{code}' collides with the fixed switch {name}; pick another family code");
			}
		}
		if (TextSwitches.Contains(name, StringComparer.Ordinal))
		{
			throw new InvalidOperationException($"shipped family code '{code}' collides with the text switch {name}; pick another family code");
		}
		lock (FamilyGate)
		{
			if (!FamilyValues.TryGetValue(name, out string? value))
			{
				value = Environment.GetEnvironmentVariable(name);
				FamilyValues[name] = value;
				if (value != null)
				{
					Log.Info("switch." + name.ToLowerInvariant(), $"{name}={value} (Feature) - shipped family '{code}'");
				}
			}
			return value;
		}
	}

	/// <summary>
	/// The switches whose effective value differs from their default, with the value the viewer runs. A switch
	/// declared <see cref="Definition.DefaultOn"/> is read the way its consumer reads it — on unless the
	/// environment says <c>0</c> — and every other switch is on only when the environment says <c>1</c>.
	/// Comparing the raw <c>== "1"</c> against the default (the 2026-11-28 review's bug) inverted every
	/// default-on switch and hid a real change to a default-off one.
	/// </summary>
	internal static IReadOnlyList<(string Name, bool Effective)> NonDefaultSwitches(Func<string, string?>? read = null)
	{
		List<(string Name, bool Effective)> changed = [];
		foreach (Definition definition in BooleanSwitches)
		{
			string? value = read != null
				? read(definition.Name)
				: Values.TryGetValue(definition.Name, out string? stored) ? stored : null;
			bool effective = definition.DefaultOn
				? !string.Equals(value, "0", StringComparison.Ordinal)
				: string.Equals(value, "1", StringComparison.Ordinal);
			if (effective != definition.DefaultOn)
			{
				changed.Add((definition.Name, effective));
			}
		}
		return changed;
	}

	/// <summary>Reports every switch that is not at its default; called once when the viewer starts.</summary>
	public static void ReportNonDefaults()
	{
		foreach ((string name, bool effective) in NonDefaultSwitches())
		{
			Definition definition = BooleanSwitches.First(item => item.Name == name);
			Log.Info("switch." + name.ToLowerInvariant(), $"{name}={(effective ? "1" : "0")} ({definition.Kind}, default {(definition.DefaultOn ? "1" : "0")}) - {definition.Purpose}");
		}
		foreach (string name in TextSwitches)
		{
			if (Values[name] is { Length: > 0 } value)
			{
				Log.Info("switch." + name.ToLowerInvariant(), $"{name}={value} (Diagnostic)");
			}
		}
		foreach ((string name, string purpose) in ExternalKnobs)
		{
			if (EnvironmentSwitch.Get(name) is { Length: > 0 } value)
			{
				Log.Info("switch." + name.ToLowerInvariant(), $"{name}={value} (Diagnostic) - {purpose}");
			}
		}
	}
}

