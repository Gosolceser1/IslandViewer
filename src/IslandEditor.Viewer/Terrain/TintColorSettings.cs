using System.Globalization;
using System.Text.RegularExpressions;

namespace IslandEditor.Viewer;

/// <summary>
/// The tint decode constants, read from the shipped shader source instead of being typed into the
/// viewer's HLSL. The engine's <c>UncompressTintColor</c> is
/// <c>GammaToLinear(YCCtoRGB(tintYCC.yxz) * 2)</c> (<c>functions_terrain.fxh:95-126</c>), and
/// <c>YCCtoRGB</c> lives in <c>functions.fxh</c>. This class parses that shipped text at runtime and
/// hands the matrix, chroma offset, gamma exponent and scale to the terrain shader through a
/// constant buffer. No 1.402/0.344/0.714/1.772/0.5/2.2 literal is embedded in the HLSL.
///
/// <para>If the shipped text is missing or does not match, <see cref="Identity"/> (a neutral identity,
/// not the game's matrix) is used and the returned source says why, so the caller can report it.</para>
/// </summary>
public sealed record TintColorSettings(
	float CrFromCr,
	float CbFromCb,
	float CrFromCrG,
	float CbFromCbB,
	float ChromaOffset,
	float Gamma,
	float Scale)
{
	// Neutral identity, not the game's matrix: Y passes through, chroma is dropped, gamma/scale
	// are 1. Used only when the shipped constants cannot be read, and reported.
	public static readonly TintColorSettings Identity = new(
		CrFromCr: 0f,
		CbFromCb: 0f,
		CrFromCrG: 0f,
		CbFromCbB: 0f,
		ChromaOffset: 0f,
		Gamma: 1f,
		Scale: 1f);

	public static TintColorSettings Load(Func<string, byte[]?>? reader, out string source)
	{
		source = "viewer fallback (shipped functions.fxh not in this data source)";
		if (reader == null)
		{
			return Identity;
		}
		string? text = Read(reader, "data/shaders/include/functions.fxh");
		if (text == null)
		{
			text = Read(reader, "data/shaders/include/functions_terrain.fxh");
		}
		if (text == null)
		{
			return Identity;
		}
		// The shipped functions.fxh writes:
		//   float cb = ycc.y - 0.5;  float cr = ycc.z - 0.5;
		//   rgb.x = y + 1.402 * cr;
		//   rgb.y = y - 0.344 * cb - 0.714 * cr;
		//   rgb.z = y + 1.772 * cb;
		Match x = Regex.Match(text, @"rgb\.x\s*=\s*y\s*\+\s*([-+0-9.eE]+)\s*\*\s*cr", RegexOptions.CultureInvariant);
		Match y = Regex.Match(text, @"rgb\.y\s*=\s*y\s*-\s*([-+0-9.eE]+)\s*\*\s*cb\s*-\s*([-+0-9.eE]+)\s*\*\s*cr", RegexOptions.CultureInvariant);
		Match z = Regex.Match(text, @"rgb\.z\s*=\s*y\s*\+\s*([-+0-9.eE]+)\s*\*\s*cb", RegexOptions.CultureInvariant);
		Match chroma = Regex.Match(text, @"float\s+cb\s*=\s*ycc\.y\s*-\s*([-+0-9.eE]+)", RegexOptions.CultureInvariant);
		Match gamma = Regex.Match(text, @"GammaToLinear\s*\(\s*float\s+x\s*\)\s*\{\s*return\s+AbsPow\s*\(\s*x\s*,\s*([-+0-9.eE]+)\s*\)", RegexOptions.CultureInvariant);
		// The `* 2` lives in UncompressTintColor, which is in functions_terrain.fxh (:95-126), not in
		// functions.fxh. Reading only `text` (functions.fxh) made this match fail and the scale fell
		// back to 1 silently, so every island's tint ran at (1/2)^2.2 = 0.22 of its shipped strength.
		string scaleText = Read(reader, "data/shaders/include/functions_terrain.fxh") ?? text;
		Match scale = Regex.Match(scaleText, @"UncompressTintColor[\s\S]*?GammaToLinear\s*\(\s*result\s*\*\s*([-+0-9.eE]+)\s*\)", RegexOptions.CultureInvariant);
		if (!scale.Success)
		{
			Console.WriteLine("NOT FOUND  tint scale: UncompressTintColor's GammaToLinear(result * k) was not found in functions_terrain.fxh; the neutral scale 1 is used");
		}
		if (!gamma.Success)
		{
			Console.WriteLine("NOT FOUND  tint gamma: GammaToLinear's AbsPow(x, k) was not found in the shipped shader text; the neutral gamma 1 is used");
		}
		if (!x.Success || !y.Success || !z.Success || !chroma.Success)
		{
			source = "viewer fallback (the shipped shader text is present but its YCCtoRGB constants did not match)";
			return Identity;
		}
		float F(Match match, int group)
		{
			return float.Parse(match.Groups[group].Value, NumberStyles.Float, CultureInfo.InvariantCulture);
		}
		source = "shipped data/shaders/include/functions.fxh YCCtoRGB";
		return new TintColorSettings(
			CrFromCr: F(x, 1),
			CbFromCb: -F(y, 1),
			CrFromCrG: -F(y, 2),
			CbFromCbB: F(z, 1),
			ChromaOffset: F(chroma, 1),
			Gamma: gamma.Success ? F(gamma, 1) : 1f,
			Scale: scale.Success ? F(scale, 1) : 1f);
	}

	private static string? Read(Func<string, byte[]?> reader, string path)
	{
		byte[]? bytes = reader(path);
		if (bytes == null || bytes.Length == 0)
		{
			return null;
		}
		string text = System.Text.Encoding.UTF8.GetString(bytes);
		return text.Contains("YCCtoRGB", StringComparison.Ordinal) ? text : null;
	}
}
