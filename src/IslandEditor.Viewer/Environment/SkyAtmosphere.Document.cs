using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;

namespace IslandEditor.Viewer;

/// <summary>Readers for the flat ambient document format (graphs, numbers, rgb).</summary>
internal sealed partial class SkyAtmosphere
{
	/// <summary>
	/// The four scalar graphs (<c>ScatteringStart</c>, <c>ScatteringIntensity</c>,
	/// <c>ScatteringFallOff</c>, <c>HorizonFallOff</c>) carry this constant grey in every key's rgb and
	/// put the value in <c>c.a</c> (moderate_global_03.xml:153-157). It is a constant of the shipped
	/// document format, so dividing it back out is not an invented number: the parser asserts it.
	/// </summary>
	private const float ScalarGraphGrey = 0.627451f;

	/// <summary>
	/// One graph keyframe, evaluated exactly like <see cref="LightingGraph.Evaluate"/> but returning
	/// <c>c.a</c>. The scalar graphs repeat the shipped format's grey in every key's rgb, so the value
	/// is the pre-multiplied red divided back out by that grey. A graph that breaks that contract is
	/// reported instead of being silently mis-scaled.
	/// </summary>
	internal static float Scalar(LightingGraph graph, float t, string name)
	{
		foreach (LightingKey key in graph.Keys)
		{
			if (MathF.Abs(key.Colour.X - ScalarGraphGrey) > 1e-3f
				|| MathF.Abs(key.Colour.Y - ScalarGraphGrey) > 1e-3f
				|| MathF.Abs(key.Colour.Z - ScalarGraphGrey) > 1e-3f)
			{
				Console.WriteLine($"NOT FOUND  {name} key t={key.Time:0.######}: rgb ({key.Colour.X:0.######}, {key.Colour.Y:0.######}, {key.Colour.Z:0.######}) is not the scalar format grey {ScalarGraphGrey}; the c.a recovery may be off");
				break;
			}
		}
		return graph.Evaluate(t).X / ScalarGraphGrey;
	}

	/// <summary>
	/// The interpolated key alpha <c>c.a</c> of a graph, i.e. the engine's <c>EvalScalar</c>
	/// (<c>0x141fc97e0</c>, docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md §3.2): a linear lerp of the key
	/// alpha. Needed for the slots whose graph is a colour graph (<c>DiffuseGraph</c>), where dividing
	/// the pre-multiplied red by the scalar grey — what <see cref="Scalar"/> does for the four
	/// scalar-format graphs — is not valid.
	/// </summary>
	internal static float Alpha(LightingGraph graph, float t)
	{
		IReadOnlyList<LightingKey> keys = graph.Keys;
		if (keys.Count == 0)
		{
			return 1f;
		}
		if (t <= keys[0].Time)
		{
			return keys[0].Scale;
		}
		if (t >= keys[^1].Time)
		{
			return keys[^1].Scale;
		}
		for (int i = 1; i < keys.Count; i++)
		{
			if (t <= keys[i].Time)
			{
				LightingKey a = keys[i - 1];
				LightingKey b = keys[i];
				float f = b.Time == a.Time ? 0f : (t - a.Time) / (b.Time - a.Time);
				return b.Scale * f + a.Scale * (1f - f);
			}
		}
		return keys[^1].Scale;
	}

	private static string Text(byte[]? bytes)
	{
		return bytes == null ? "" : Encoding.UTF8.GetString(bytes);
	}

	internal static string LowerFile(string path)
	{
		int slash = path.LastIndexOf('/');
		return slash < 0 ? path.ToLowerInvariant() : path[..(slash + 1)] + path[(slash + 1)..].ToLowerInvariant();
	}

	private static readonly Regex GraphKey = new(
		@"<t>([^<]*)</>\s*<c\.r>([^<]*)</>\s*<c\.g>([^<]*)</>\s*<c\.b>([^<]*)</>\s*<c\.a>([^<]*)</>",
		RegexOptions.CultureInvariant);

	/// <summary>
	/// Reads one keyframe graph from the global ambient document. The document is flat, so the section
	/// is bounded by the next top-level element rather than by a matching close tag
	/// (docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md section 2.3).
	/// </summary>
	internal static LightingGraph? Graph(string text, string element, string? next)
	{
		IslandEditor.Core.Logging.AmbientFieldUse.Mark(element, "SkyAtmosphere");
		int start = text.IndexOf("<" + element + ">", StringComparison.Ordinal);
		if (start < 0)
		{
			return null;
		}
		int end = next == null ? -1 : text.IndexOf("<" + next + ">", start, StringComparison.Ordinal);
		string section = end < 0 ? text[start..] : text[start..end];
		List<LightingKey> keys = new();
		foreach (Match match in GraphKey.Matches(section))
		{
			keys.Add(new LightingKey(
				Parse(match.Groups[1].Value, element + " <t>"),
				new Vector3(
					Parse(match.Groups[2].Value, element + " <c.r>"),
					Parse(match.Groups[3].Value, element + " <c.g>"),
					Parse(match.Groups[4].Value, element + " <c.b>")),
				Parse(match.Groups[5].Value, element + " <c.a>")));
		}
		return keys.Count == 0 ? null : new LightingGraph(keys);
	}

	internal static float? Number(string text, string element)
	{
		IslandEditor.Core.Logging.AmbientFieldUse.Mark(element, "SkyAtmosphere");
		Match match = Regex.Match(text, "<" + Regex.Escape(element) + ">([^<]*)</>", RegexOptions.CultureInvariant);
		if (!match.Success || !float.TryParse(match.Groups[1].Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
		{
			return null;
		}
		return value;
	}

	internal static Vector3? Rgb(string text, string element)
	{
		IslandEditor.Core.Logging.AmbientFieldUse.Mark(element, "SkyAtmosphere");
		Match match = Regex.Match(
			text,
			"<" + Regex.Escape(element) + @">\s*<r>([^<]*)</>\s*<g>([^<]*)</>\s*<b>([^<]*)</>",
			RegexOptions.CultureInvariant);
		if (!match.Success)
		{
			return null;
		}
		return new Vector3(
			Parse(match.Groups[1].Value, element + " <r>"),
			Parse(match.Groups[2].Value, element + " <g>"),
			Parse(match.Groups[3].Value, element + " <b>"));
	}

	/// <summary>
	/// One shipped number. A value that does not parse is reported as <c>NOT FOUND</c> and read as 0 —
	/// the neutral identity — never substituted silently (the same rule
	/// <see cref="AmbientSettings"/> applies to the light graphs).
	/// </summary>
	private static float Parse(string text, string where)
	{
		if (float.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
		{
			return value;
		}
		if (Unparsable.Add(where + "|" + text))
		{
			Console.WriteLine($"NOT FOUND  atmosphere value '{text}' in {where} is not a number; using 0");
		}
		return 0f;
	}

	private static readonly HashSet<string> Unparsable = new(StringComparer.Ordinal);
}
