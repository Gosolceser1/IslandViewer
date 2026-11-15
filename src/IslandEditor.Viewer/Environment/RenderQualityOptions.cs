namespace IslandEditor.Viewer;

/// <summary>
/// The Terrain row of the game's Graphics options. <c>0x14f8dd560</c> (reached from the applier
/// <c>0x141c358fb</c>, slot <c>settings+0x58</c>) writes these per tier; the literals are XOR-stored in
/// the image and decoded in docs/anno1800/engine/ENGINE-GRAPHICS-SETTINGS.md section 8b. Tier 2 equals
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
		if (Shadow is { } shadow)
		{
			yield return $"Shadow {shadow} (the viewer's shadow pass is one 2048^2 partition; the shipped per-tier cascade count and resolution are not recovered)";
		}
		if (Lighting is { } lighting)
		{
			yield return $"Lighting {lighting} (the viewer evaluates the shipped forward lighting once per pixel; the tier's own quality switches are not recovered)";
		}
		if (Water is { } water)
		{
			yield return $"Water {water} (the ocean chain is the shipped FFT plus this build's patch cascade, which has no tier switch)";
		}
		if (Smaa is { } smaa)
		{
			yield return $"SMAA {smaa} (this build has MSAA only; the shipped SMAA pass is not implemented)";
		}
		if (PostEffects is { } post)
		{
			yield return $"PostEffects {post} (the post chain is fixed: bloom, tone map, LUT)";
		}
		if (Shader is { } shader)
		{
			yield return $"Shader {shader} (shader quality selects the shipped effect variants by their compiled defines, which this build matches from the device rather than from this row)";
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
