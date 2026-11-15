using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using IslandEditor.Core.Data;
using IslandEditor.Core.Games;
using IslandEditor.Core.Terrain;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>Pure reader of the per-material fields in the material set document text.</summary>
public sealed partial class TerrainMaterialColors
{
	internal static Dictionary<int, MaterialParameters> ParseMaterialParameters(string text)
	{
		Dictionary<int, MaterialParameters> result = new();
		// FileDB's text form closes every leaf with </>, so matching <Material>…</> stops
		// immediately after <ID>. The loader uses this same split strategy for material records.
		foreach (string block in Regex.Split(text, "<Material>", RegexOptions.CultureInvariant).Skip(1))
		{
			string body = block;
			Match idMatch = Regex.Match(body, "<ID>(\\d+)</>", RegexOptions.CultureInvariant);
			if (!idMatch.Success || !int.TryParse(idMatch.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
			{
				continue;
			}
			float repetition = FloatLeaf(body, "Repetition");
			float sharpness = FloatLeaf(body, "AlphaSharpness");
			// Per-material grit rule (fix 2). <GritEnabled> is an integer flag in the document; the
			// float fields are paired with it and are read even when the flag is 0 so the report can
			// show what a disabled entry would have used.
			string? gritEnabledText = Leaf(body, "GritEnabled");
			bool gritEnabled = gritEnabledText != null
				&& float.TryParse(gritEnabledText, NumberStyles.Float, CultureInfo.InvariantCulture, out float gritEnabledValue)
				&& gritEnabledValue != 0f;
			result[id] = new MaterialParameters(
				repetition,
				sharpness,
				gritEnabled,
				NullableFloatLeaf(body, "GritDirection"),
				NullableFloatLeaf(body, "GritSlopeThreshold"));
		}
		return result;
	}

	private static float FloatLeaf(string body, string name)
	{
		Match match = Regex.Match(body, "<" + name + ">([^<]*)</>", RegexOptions.CultureInvariant);
		if (!match.Success)
		{
			Console.WriteLine($"NOT FOUND  material <{name}> is not in the material set; using 0");
			return 0f;
		}
		if (float.TryParse(match.Groups[1].Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
		{
			return value;
		}
		Console.WriteLine($"NOT FOUND  material <{name}> value '{match.Groups[1].Value}' is not a number; using 0");
		return 0f;
	}

	/// <summary>
	/// A leaf that keeps "absent" distinct from "0", so a missing field can be reported as NOT FOUND
	/// instead of being replaced by a zero the document does not contain.
	/// </summary>
	private static float? NullableFloatLeaf(string body, string name)
	{
		Match match = Regex.Match(body, "<" + name + ">([^<]*)</>", RegexOptions.CultureInvariant);
		if (!match.Success)
		{
			return null;
		}
		return float.TryParse(match.Groups[1].Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : null;
	}

	private static string? Leaf(string body, string name)
	{
		Match match = Regex.Match(body, "<" + name + ">([^<]*)</>", RegexOptions.CultureInvariant);
		return match.Success ? match.Groups[1].Value.Trim() : null;
	}
}
