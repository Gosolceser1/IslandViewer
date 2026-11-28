using System.Globalization;
using System.Text.RegularExpressions;

namespace IslandEditor.Rendering.Passes;

/// <summary>Reads the plain leaves the sky needs out of a FileDB text ambient document.</summary>
internal static class SkyAmbientDocument
{
	/// <summary>Reads a plain <c>&lt;Name&gt;value&lt;/&gt;</c> leaf of the FileDB text document; ""
	/// when absent or empty (<c>&lt;CloudBoxDensePath&gt;&lt;/&gt;</c> is a shipped empty value).</summary>
	internal static string Leaf(string text, string element)
	{
		Match match = Regex.Match(text, "<" + Regex.Escape(element) + ">([^<]*)</>", RegexOptions.CultureInvariant);
		return match.Success ? match.Groups[1].Value.Trim() : "";
	}

	/// <summary>A <see cref="Leaf"/> parsed as an invariant-culture float; null when absent, empty or not a number.</summary>
	internal static float? Number(string text, string element)
	{
		if (!float.TryParse(Leaf(text, element), NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
		{
			return null;
		}
		return value;
	}
}
