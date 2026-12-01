using IslandEditor.Rendering;
using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// The Terrain row of the game's Graphics options. <c>0x14f8dd560</c> (reached from the applier
/// <c>0x141c358fb</c>, slot <c>settings+0x58</c>) writes these per tier; the literals are XOR-stored in
/// the image and decoded in docs/anno1800/ANNO1800-17-GRAPHICS-SETTINGS.md section 8b. Tier 2 equals
/// the values read live at Terrain 2 (+0x164 = 209,715,200, +0x16c = -0.3, +0x170 = 5).
/// </summary>
internal static class TerrainQuality
{
	/// <summary>settings+0x164 bake budget, settings+0x16c LOD bias, settings+0x170 bakes per frame.</summary>
	public readonly record struct Row(long BakeBudgetBytes, float LodBias, int BakesPerFrame);

	public static readonly Row[] Rows =
	[
		new(78_643_200, 0f, 2),
		new(167_772_160, -0.15f, 3),
		new(209_715_200, -0.3f, 5),
	];

	/// <summary>Null when nothing selected a tier: the active value is user state, not in maindata.</summary>
	public static int? Tier { get; private set; }

	/// <summary>The bias is neutral with no selection; budget and bake rate stay the measured tier-2 values.</summary>
	public static Row Active => Tier is { } tier ? Rows[tier] : Rows[^1] with { LodBias = 0f };

	public static void Apply(int? requested)
	{
		Tier = requested;
		Row row = Active;
		Log.Info("terrain.quality", requested is { } tier
			? $"terrain  quality {TextureQuality.Tiers[tier]} (0x14f8dd560): bake budget {row.BakeBudgetBytes:N0} B, LOD bias {row.LodBias:0.##}, {row.BakesPerFrame} bake(s) per frame"
			: $"terrain  quality not selected (user state, not in maindata; --terrain selects): measured budget {row.BakeBudgetBytes:N0} B and {row.BakesPerFrame} bake(s) per frame, neutral LOD bias 0");
	}
}

/// <summary>
/// The game's Graphics options row <c>Water</c> (<c>settings+0x4c</c>, max 2), whose visible effect on
/// this port is the planar reflection target scale <c>settings+0xf0</c>: the tier applier
/// <c>0x14f8dc270</c> writes <b>0.5 / 0.5 / 1.0</b> (0.5 is XOR-stored, decoded
/// <c>0x1526A9F50 ^ 0x6486882A = 0x3F000000</c>; 1.0 is written literally at <c>0x14f8dc2bd</c>), and
/// the reflection targets are the back buffer multiplied by it (`ENGINE-ANTIALIASING.md` §ocean planar
/// reflection; live <c>+0xf0 = 1.0</c> at 3840x2160). Without a preset the viewer keeps scale 1.0, the
/// captured value, and says so.
/// </summary>
internal static class WaterQuality
{
	/// <summary>Reflection target scale for a Water tier; 1.0 when no tier selected.</summary>
	public static float ReflectionScale(int? tier) => tier switch
	{
		0 => 0.5f,
		1 => 0.5f,
		2 => 1.0f,
		_ => 1.0f,
	};

	/// <summary>The tier the process is running with, or null when <c>engine.ini</c> carries no preset.</summary>
	public static int? Tier => ViewerSwitches.WaterTier ?? GameQualityPreset.Current?.Water;

	/// <summary>
	/// <c>settings+0xfc</c> from the Water row: the applier <c>0x14f8dc270</c> writes 32, 64 or 128
	/// cells per side for tiers 0/1/2. With no preset the captured tier-2 value 128 is kept.
	/// </summary>
	public static int GridCells(int? tier) => tier switch
	{
		0 => 32,
		1 => 64,
		2 => 128,
		_ => 128,
	};

	/// <summary>
	/// <c>settings+0xf8</c>, the physical-wave map edge N in texels (PROVEN, Anno1800.exe): the Water applier
	/// <c>0x14f8dc270</c> writes 0 for tier 0 (no simulation), 0x600 for tier 1 and 0x800 for every other value.
	/// With no preset the CEngineSettings ctor <c>0x141c34cd0</c> leaves the option at 0x7fffffff, so the applier
	/// takes its default branch: 0x800. The pass creates two N x N targets from it (<c>0x141ec4440</c>).
	/// </summary>
	public static int PhysicalWavesMapSize(int? tier) => tier switch
	{
		0 => 0,
		1 => 0x600,
		_ => 0x800,
	};
}

/// <summary>
/// The player's active Graphics Quality preset from the game's own <c>engine.ini</c>
/// (<c>RenderEngine.QualitySetting</c> and that preset's option block, read by the engine at
/// <c>0x140a6f7a0</c> / <c>0x140a70580</c>). Null fields mean the document does not carry the option.
/// </summary>
internal sealed record GameQualityPreset(
	string Name,
	string? Tier,
	int? Texture,
	int? Terrain,
	int? AntiAliasingIndex,
	int? Shader = null,
	int? VSync = null,
	int? Water = null,
	int? Lighting = null,
	int? Shadow = null,
	int? Smaa = null,
	int? PostEffects = null,
	int? Object = null,
	int? ViewDistance = null,
	int? FsrUpscaling = null,
	int? FeedbackQualityLevel = null)
{
	/// <summary>Set once at start-up; null when <c>engine.ini</c> or its active preset is absent.</summary>
	public static GameQualityPreset? Current { get; set; }

	public static GameQualityPreset? From(IslandEditor.Core.Games.EngineIni? ini, string? nameOverride = null)
	{
		string? name = nameOverride ?? ini?.QualitySetting;
		if (ini == null || name is not { Length: > 0 })
		{
			return null;
		}
		int? view = ini.TierOption(name, "ViewDistance");
		return new GameQualityPreset(
			name,
			view is >= 0 && view < EngineQualitySettings.TierOrder.Length ? EngineQualitySettings.TierOrder[view.Value] : null,
			ini.TierOption(name, "Texture") is >= 0 and < 3 and var texture ? texture : null,
			ini.TierOption(name, "Terrain") is >= 0 and < 3 and var terrain ? terrain : null,
			ini.TierOption(name, "Anti-Aliasing"),
			ini.TierOption(name, "Shader"),
			// The engine's own VSync row (engine.ini "VSYNC", read by 0x140a70580). The viewer used to
			// present uncapped (Present(0)), which tears a smooth sea into moving bands.
			ini.TierOption(name, "VSYNC"),
			ini.TierOption(name, "Water"),
			ini.TierOption(name, "Lighting"),
			ini.TierOption(name, "Shadow"),
			ini.TierOption(name, "SMAA"),
			ini.TierOption(name, "PostEffects"),
			ini.TierOption(name, "Object"),
			ini.TierOption(name, "ViewDistance"),
			ini.TierOption(name, "FSRUpscaling"),
			ini.TierOption(name, "FeedbackQualityLevel"));
	}

	/// <summary>
	/// The preset rows this build does not act on, each with the reason. A <c>Custom</c> preset can put
	/// any value in them, so printing them is the difference between "the game asked for this" and a
	/// frame that silently ignores it.
	/// </summary>
	public IEnumerable<string> Unapplied()
	{
		// The Shadow row is not a gap: exhaustive scan of the shadow manager's range
		// (0x141e90000..0x141eb0000) for disp 0x1e4/0x1e8 finds the map edges written ONLY by the ctor
		// (0x141e9dac0 / 0x141e9dbc4 / 0x141e9daca / 0x141e9dbce, all 2048) and read only by the rebuild
		// 0x141ea05d0 (0x141ea0605 / 0x141ea060f). The tier's settings+0x108 = 2048..5120 therefore never
		// reaches the map, so the fixed 2048^2 this build uses is the engine's own behaviour, not an
		// unimplemented row. Catalogue §44.
		if (Lighting is { } lighting)
		{
			// The Lighting row is the SSAO preset: +0x154 NUM_DIRECTIONS 6/8, +0x158 NUM_STEPS 2/4,
			// +0x15c KERNEL_RADIUS 2/4 (0x14f8db900, ANNO1800-17-GRAPHICS-SETTINGS.md §3.4).
			yield return $"Lighting {lighting} (the tier is the SSAO preset - NUM_DIRECTIONS 6/8, NUM_STEPS 2/4, KERNEL_RADIUS 2/4 at +0x154/+0x158/+0x15c; this build has no SSAO pass, so nothing reads them)";
		}
		// The Water row is acted on: `settings+0xf0` is the planar reflection target scale and the tier
		// writes 0.5 / 0.5 / 1.0 (0x14f8dc270; 0.5 XOR-decoded at 0x1526A9F50 ^ 0x6486882A, 1.0 written
		// literally at 0x14f8dc2bd). See WaterQuality.ReflectionScale.
		if (Smaa is { } smaa)
		{
			yield return $"SMAA {smaa} (the shipped SMAA pass is a post effect this build does not have; it renders with hardware MSAA instead, see AntiAliasing)";
		}
		if (PostEffects is { } post)
		{
			yield return $"PostEffects {post} (the post chain is the fixed bloom + tone map + LUT of default.pfx; the tier's own effect set is not switched)";
		}
		if (Shader is { } shader)
		{
			// Not a gap: the tier selects effect variants by their compiled defines, and this build picks
			// the variant from the device's own defines (DX11/DX12, quality, MSAA), which is the same
			// mechanism the engine's compile key uses. Printed because a Custom preset can still ask for
			// a different row than the device implies.
			yield return $"Shader {shader} (the row selects compiled variants by define; this build matches the device's defines instead, so the effect set is the same but not driven by this row)";
		}
		if (FsrUpscaling is { } fsr && fsr != 0)
		{
			yield return $"FSRUpscaling {fsr} (not implemented; the frame renders at the back-buffer size)";
		}
		if (FeedbackQualityLevel is { } feedback)
		{
			yield return $"FeedbackQualityLevel {feedback} (the shipped feedback path has no consumer in this build)";
		}
	}
}

/// <summary>
/// The Anti-Aliasing row: hardware MSAA (0x141e98a02 MSAA_ENABLED / AA_SAMPLES). The choices are the
/// shipped menu strings, so the sample count is named by the row itself.
/// </summary>
internal static class AntiAliasing
{
	/// <summary>Samples asked for on the command line, or null for the neutral 1x.</summary>
	public static int? Requested { get; set; }

	/// <summary>"Off"/"2x"/"4x"/"8x" or a bare count; -1 when it is neither.</summary>
	public static int ParseSamples(string? value)
	{
		if (string.Equals(value, "off", StringComparison.OrdinalIgnoreCase))
		{
			return 1;
		}
		string digits = (value ?? string.Empty).TrimEnd('x', 'X');
		return int.TryParse(digits, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int samples) && samples is 1 or 2 or 4 or 8
			? samples
			: -1;
	}
}

/// <summary>
/// The engine.ini <c>Object</c> option (index 10 of the option table 0x145f046a0, CEngineSettings+0x74). Its applier
/// <c>0x14f8da980</c> writes CEngineSettings+0x80 = the finest mesh LOD the model streamer <c>0x141e7ee70</c> loads
/// (PROVEN; the tier 0/1 values are XOR-stored: 0x1526a9f1c ^ 0x3149df8b = 2, 0x1526a9f14 ^ 0xd3c14929 = 1; every other
/// value, and no preset (the ctor leaves the option at 0x7fffffff), gives 0). +0x88 (50/60/70/85/100) and +0x8c
/// (3.0/2.5/1.8/1.4/1.0) are written by the same applier; their consumers are NOT traced.
/// </summary>
internal static class ObjectQuality
{
	public static int? Tier => GameQualityPreset.Current?.Object;

	public static int FinestStreamedLevel(int? tier) => tier switch
	{
		0 => 2,
		1 => 1,
		_ => 0,
	};
}

