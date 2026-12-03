using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>
/// The three bloom inputs of <c>cbPostEffect</c> that the engine takes from the current
/// <c>CAmbientSettings</c>, read from the session's own shipped ambient document.
///
/// <para>
/// The field mapping is proved by the writer of <c>cbPostEffect</c>, <c>0x141ee6030</c>
/// (<c>renderer.c:483134-483150</c>):
/// <c>*(param_1 + 0x50) = CAmbientSettings+0xc0c</c> (PostBlur),
/// <c>+0x54 = +0xc20</c> (BloomBias), <c>+0x58 = +0xc24</c> (BloomBrightness), and
/// <c>constants_posteffect.fxh:12-17</c> declares those three at <c>+0x00/+0x04/+0x08</c> of
/// <c>cbPostEffect</c> in exactly that order. The values themselves are per-scene shipped data:
/// <c>data/config/engine/ambientsettings/local/moderate_01.xml</c> carries
/// <c>&lt;PostBlur&gt;0.000000&lt;/&gt;</c> (:93), <c>&lt;BloomBias&gt;1.800000&lt;/&gt;</c> (:98) and
/// <c>&lt;BloomBrightness&gt;0.650000&lt;/&gt;</c> (:99) in the installed archive.
/// </para>
///
/// <para>
/// Nothing is defaulted silently: a tag the document does not carry comes back null and the caller
/// prints a <c>RenderOmission</c> and uses the engine's neutral value (bias 0, brightness 1, post
/// blur 0 = the pure bloom branch of <c>posteffect_aa_bloom.fx:431-434</c>).
/// </para>
/// </summary>
internal sealed record BloomSettings(string DocumentPath, float? Bias, float? Brightness, float? PostBlur, float? GlowBrightness = null, float? NightGlowBrightness = null)
{
	/// <summary>
	/// Resolves the ambient document the same way the rest of the viewer does
	/// (<see cref="ShippedPost.ResolveAmbient"/>: island bundle -> <c>gamedata.data</c> ->
	/// <c>GlobalAmbientName</c> -> the local document) and reads the three bloom tags out of it.
	/// </summary>
	public static BloomSettings? Load(Func<string, byte[]?> read, IReadOnlyList<GameIslandPage> pages, out string error, float? resolvedSessionClock = null)
	{
		AmbientSettings? ambient = ShippedPost.ResolveAmbient(read, pages, out error, resolvedSessionClock);
		if (ambient == null)
		{
			return null;
		}
		byte[]? bytes = read(ambient.Path);
		if (bytes == null)
		{
			error = $"{ambient.Path} is not readable through this session's source";
			return null;
		}
		string text = Encoding.UTF8.GetString(bytes);
		error = "";
		return new BloomSettings(
			ambient.Path,
			Number(text, "BloomBias"),
			Number(text, "BloomBrightness"),
			Number(text, "PostBlur"),
			// CAmbientSettings +0xc28 / +0xc2c: sub_141e79570 publishes pow(x, 2.2) as cGlowBrightness / cNightGlowBrightness.
			Number(text, "GlowBrightness"),
			Number(text, "NightGlowBrightness"));
	}

	/// <summary>
	/// Reads a plain <c>&lt;Name&gt;value&lt;/&gt;</c> leaf. The ambient document is the engine's own
	/// FileDB text serialization, which closes elements with <c>&lt;/&gt;</c> and is not well-formed
	/// XML, so this is the same targeted-regex read <see cref="AmbientSettings"/> uses.
	/// </summary>
	private static float? Number(string text, string element)
	{
		IslandEditor.Core.Logging.AmbientFieldUse.Mark(element, "BloomSettings");
		Match match = Regex.Match(
			text,
			"<" + Regex.Escape(element) + ">([^<]*)</>",
			RegexOptions.CultureInvariant);
		if (!match.Success || !float.TryParse(match.Groups[1].Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
		{
			return null;
		}
		return value;
	}
}
