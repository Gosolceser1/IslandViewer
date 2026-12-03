using IslandEditor.Rendering;
using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// The Terrain row of the game's Graphics options (option slot <c>settings+0x58</c>, applier <c>sub_14f8dd560</c>), Anno 1800.
/// The row is read from the CEngineSettings object the engine's own code builds (<see cref="EngineSettingsImage"/>):
/// <c>+0x164</c> bake budget, <c>+0x16c</c> LOD bias, <c>+0x170</c> bakes per frame. No row is typed for 1800.
/// </summary>
internal static class TerrainQuality
{
	/// <summary>settings+0x164 bake budget, settings+0x16c LOD bias, settings+0x170 bakes per frame.</summary>
	public readonly record struct Row(long BakeBudgetBytes, float LodBias, int BakesPerFrame);

	/// <summary>
	/// PLACEHOLDER, used only when CEngineSettings cannot be run from Anno1800.exe (an Anno 117 session, which has no
	/// decoded settings object of its own, or a missing exe). Every use prints RO-PLACEHOLDER-BOUND. The values are the
	/// older typed 1800 rows; they are never used for an Anno 1800 session with its exe.
	/// </summary>
	private static readonly Row[] PlaceholderRows =
	[
		new(78_643_200, 0f, 2),
		new(167_772_160, -0.15f, 3),
		new(209_715_200, -0.3f, 5),
	];

	/// <summary>Number of tiers the menu offers (the option's choices).</summary>
	public static int TierCount => PlaceholderRows.Length;

	/// <summary>Null when nothing selected a tier: the engine then keeps the constructor's "not set" value (0x7fffffff).</summary>
	public static int? Tier { get; private set; }

	public static Row Active
	{
		get
		{
			if (EngineSettingsImage.For(WaterQuality.Tier, Tier) is { } image)
			{
				return new Row((uint)EngineSettingsImage.I(image, 0x164), EngineSettingsImage.F(image, 0x16c), EngineSettingsImage.I(image, 0x170));
			}
			Log.Omission(Placeholders.BoundCode, "terrain.quality.placeholder", "terrain quality: CEngineSettings could not be run from Anno1800.exe in this session (NF-ENGINE-SETTINGS says why), so the bake budget / LOD bias / bakes per frame come from the PLACEHOLDER rows in RenderQualityOptions.cs, not from the engine");
			return Tier is { } tier ? PlaceholderRows[tier] : PlaceholderRows[^1] with { LodBias = 0f };
		}
	}

	public static void Apply(int? requested)
	{
		Tier = requested;
		if (IslandEditor.Core.Games.GameExecutable.Anno1800 == null)
		{
			// Called before the session opens the exe: the row is read on first use, after it is open.
			Log.Info("terrain.quality", $"terrain  quality tier {(requested is { } t ? TextureQuality.Tiers[t] : "not selected")} recorded; the row is read from CEngineSettings once Anno1800.exe is open");
			return;
		}
		Row row = Active;
		Log.Info("terrain.quality", requested is { } tier
			? $"terrain  quality {TextureQuality.Tiers[tier]} (applier sub_14f8dd560 run from the exe): bake budget {row.BakeBudgetBytes:N0} B, LOD bias {row.LodBias:0.##}, {row.BakesPerFrame} bake(s) per frame"
			: $"terrain  quality not selected: the constructor's unset option (0x7fffffff) runs the applier's default branch: bake budget {row.BakeBudgetBytes:N0} B, LOD bias {row.LodBias:0.##}, {row.BakesPerFrame} bake(s) per frame");
	}
}

/// <summary>
/// The game's Graphics options row <c>Water</c> (option slot <c>settings+0x4c</c>, applier <c>sub_14f8dc270</c>), Anno 1800.
/// Every field is read from the CEngineSettings object the engine's own code builds (<see cref="EngineSettingsImage"/>):
/// <c>+0xec</c> terrain reflection, <c>+0xed</c> object reflection, <c>+0xf0</c> reflection RT scale, <c>+0xf8</c> physical-wave
/// map edge, <c>+0xfc</c> ocean grid cells. With no tier selected the constructor's unset option takes the applier's
/// default branch, exactly as the engine does.
/// </summary>
internal static class WaterQuality
{
	public readonly record struct ReflectionRow(bool Terrain, bool Objects, float Scale);

	/// <summary>The tier the process is running with, or null when <c>engine.ini</c> carries no preset.</summary>
	public static int? Tier => ViewerSwitches.WaterTier ?? GameQualityPreset.Current?.Water;

	private static byte[]? Image(int? tier) => EngineSettingsImage.For(tier, TerrainQuality.Tier);

	/// <summary>The reflection row; null when CEngineSettings cannot be run (the caller turns the reflection off and says so).</summary>
	public static ReflectionRow? Reflection(int? tier) =>
		Image(tier) is { } image ? new ReflectionRow(image[0xec] != 0, image[0xed] != 0, EngineSettingsImage.F(image, 0xf0)) : null;

	/// <summary>Reflection target scale; NaN when the row is not known.</summary>
	public static float ReflectionScale(int? tier) => Reflection(tier)?.Scale ?? float.NaN;

	/// <summary>
	/// <c>settings+0xfc</c>, the ocean grid cells per side. PLACEHOLDER 128 (RO-PLACEHOLDER-BOUND) only when CEngineSettings
	/// cannot be run (Anno 117 / no exe); the shared water pass needs a grid to exist at all.
	/// </summary>
	public static int GridCells(int? tier)
	{
		if (Image(tier) is { } image)
		{
			return EngineSettingsImage.I(image, 0xfc);
		}
		Log.Omission(Placeholders.BoundCode, "water.quality.gridcells.placeholder", "water quality: CEngineSettings could not be run from Anno1800.exe in this session, so the ocean grid uses the PLACEHOLDER 128 cells per side (RenderQualityOptions.cs), not settings+0xfc");
		return 128;
	}

	/// <summary><c>settings+0xf8</c>, the physical-wave map edge N; 0 (no simulation, reported) when CEngineSettings cannot be run.</summary>
	public static int PhysicalWavesMapSize(int? tier)
	{
		if (Image(tier) is { } image)
		{
			return EngineSettingsImage.I(image, 0xf8);
		}
		Log.NotFound("NF-ENGINE-SETTINGS", "water.quality.physwaves", "water quality: CEngineSettings could not be run, so settings+0xf8 (physical-wave map edge) is unknown and the surf simulation is not run");
		return 0;
	}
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

