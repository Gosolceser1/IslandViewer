using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// The game's Texture Quality rule (docs/anno1800/ANNO1800-17-GRAPHICS-SETTINGS.md section 8).
/// <c>0x141c359bc</c> stores <c>settings+0x180 = 2 - tier</c>; <c>0x141ebc2b0</c> copies it to the
/// texture manager, and <c>0x141ec1750</c> / <c>0x141ec1830</c> open <c>&lt;stem&gt;_&lt;level&gt;.dds</c>,
/// stepping one level finer while a level is missing. The engine tests a per-level "exists" byte
/// (asset+0x38); here the same question is whether the file is in the game index (inferred equivalent).
/// </summary>
internal static class TextureQuality
{
	/// <summary>The menu's tiers in the engine's order (0..2); the names are the shipped choices.</summary>
	public static readonly string[] Tiers = ["Low", "Medium", "High"];

	/// <summary>High: level 0, the viewer's behaviour when nothing selects a tier.</summary>
	public const int DefaultTier = 2;

	public static int Tier { get; private set; } = DefaultTier;

	/// <summary>The first <c>_N.dds</c> level tried for the active tier.</summary>
	public static int StartLevel => StartLevelOf(Tier);

	/// <summary><c>0x141c359bc</c>: tier 0 -> 2, tier 1 -> 1, tier 2 -> 0.</summary>
	public static int StartLevelOf(int tier) => 2 - tier;

	/// <summary>Accepts a tier number or a shipped tier name; -1 when it is neither.</summary>
	public static int ParseTier(string? value)
	{
		if (int.TryParse(value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int number))
		{
			return number < Tiers.Length ? number : -1;
		}
		return Array.FindIndex(Tiers, tier => string.Equals(tier, value, StringComparison.OrdinalIgnoreCase));
	}

	/// <summary>Selects the tier for this run and tells the terrain material loader.</summary>
	public static void Apply(int? requested)
	{
		Tier = requested ?? DefaultTier;
		TerrainMaterialColors.TextureLevel = StartLevel;
		Log.Info("texture.quality", requested is null
			? $"texture  quality {Tiers[Tier]} (level {StartLevel}): viewer default, the active value is user state and not in maindata (--texture selects another)"
			: $"texture  quality {Tiers[Tier]} (level {StartLevel}, 0x141c359bc start = 2 - tier): files open as <stem>_{StartLevel}.dds, or the next finer level that ships");
	}

	/// <summary>The file for <paramref name="stem"/> at <paramref name="startLevel"/>, or null when no level from there down to 0 ships.</summary>
	public static string? Resolve(string stem, int startLevel, Func<string, bool> exists)
	{
		for (int level = startLevel; level >= 0; level--)
		{
			string candidate = $"{stem}_{level}.dds";
			if (exists(candidate))
			{
				Log.Trace("texture", "resolve", level == startLevel ? "ok" : "finer-level", candidate, detail: $"started at level {startLevel}");
				return candidate;
			}
		}
		Log.Trace("texture", "resolve", "MISS", stem, detail: $"no _{startLevel}.dds down to _0.dds ships");
		return null;
	}

	/// <summary>
	/// The command line for a relaunch with <paramref name="flag"/> set to <paramref name="value"/>:
	/// an existing occurrence is replaced, otherwise the pair is appended. The game marks this option
	/// restart-required, and the viewer likewise decodes textures only at load.
	/// </summary>
	public static List<string> WithOption(IReadOnlyList<string> arguments, string flag, string value)
	{
		List<string> result = [];
		bool replaced = false;
		for (int i = 0; i < arguments.Count; i++)
		{
			if (string.Equals(arguments[i], flag, StringComparison.OrdinalIgnoreCase) && i + 1 < arguments.Count)
			{
				result.Add(flag);
				result.Add(value);
				i++;
				replaced = true;
				continue;
			}
			result.Add(arguments[i]);
		}
		if (!replaced)
		{
			result.Add(flag);
			result.Add(value);
		}
		return result;
	}
}
