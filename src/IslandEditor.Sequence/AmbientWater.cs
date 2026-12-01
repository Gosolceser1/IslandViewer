using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using IslandEditor.Core.Games;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>
/// The water block of the session's ambient document, resolved the way the game resolves it:
/// the island's <c>gamedata.data</c> names <c>GlobalAmbientName</c>, the profile maps that name to
/// an <c>ambientsettings/local</c> document, and that document carries
/// <c>&lt;Water&gt;&lt;WaterColorDeep&gt;</c>, <c>&lt;WaterColorShallow&gt;</c>,
/// <c>&lt;ViewDepth&gt;</c> and the wave/wind fields.
///
/// <para>This is the one parser for those fields: <c>WaterSettings</c>, the terrain's underwater
/// ramp and the population audit all read this record instead of re-parsing the document. A field
/// the document does not carry stays <c>null</c>; the caller reports <c>NOT FOUND</c>, never a
/// default colour.</para>
/// </summary>
public sealed record AmbientWater(
	string? Name,
	string? Path,
	Vector3? Deep,
	Vector3? Shallow,
	float? ViewDepth,
	float? Absorption,
	float? WaveSize,
	float? WaveAmplitude,
	float? WaveChoppiness,
	float? WindDamping,
	float? WindStrength,
	float? WaveSeed,
	float? LightDepth = null,
	// Region ambient <CausticsIntensity>: the capture's cbPerFrame cCausticsIntensity (0.5 on a colony
	// region, 1.0 on Moderate, 0.15 on Arctic - anno-editor-trunk/work/REGION-WATER.md). Absent stays
	// null and the caustics term is reported as NOT FOUND rather than given a default.
	float? CausticsIntensity = null,
	// Ambient <WindDirection><x/><y/>: a shipped field (7 of the 116 extracted ambient documents, always
	// immediately above <WindStrength>; e.g. moderate_session_2.xml = (1, 0)), which is what feeds
	// cbPerFrame.cWindDirection = [weather+0x2c, +0x30] (ANNO1800-CBPERFRAME-FILL.md:61). Absent stays
	// null: the ocean FFT then reports the omission and uses the weather ctor's initial wind (exe).
	Vector2? WindDirection = null,
	// Anno 117's wave vocabulary (its ambient documents have no <WaveSize>/<WaveAmplitude>/
	// <WaveChoppiness>/<WindDamping>): two wave sets, coastal and offshore, each a JONSWAP/TMA sea state
	// (ocean_simulation.fx:26-41 FFTWaveSpectrumParams). The names and their consumers are listed in
	// Environment/OceanSpectrum117.cs; absent stays null and the set cannot be built.
	float? CoastalWaveFetch = null,
	float? CoastalWaveWindSpeed = null,
	float? CoastalWaveChoppiness = null,
	float? CoastalWaveDirectionality = null,
	float? CoastalWaveOceanDepth = null,
	float? OffshoreWaveFetch = null,
	float? OffshoreWaveWindSpeed = null,
	float? OffshoreWaveChoppiness = null,
	float? OffshoreWaveDirectionality = null,
	float? OffshoreWaveOceanDepth = null,
	// <OffshoreDistance> / <OffshoreTransitionDist>: the coast-distance band in which the two sets
	// blend (functions_water.fxh:343-405 GetSimulationFade / ComputeFFTBlendInfo).
	float? OffshoreDistance = null,
	float? OffshoreTransitionDist = null,
	// <AbsorptionShallow>: 117's absorption strength (constants_water.fxh:34 cAbsorptionShallow). It is
	// NOT 1800's <Absorption>; kept so the gap is named rather than the field silently dropped.
	float? AbsorptionShallow = null,
	// The rest of the 117 <Water> vocabulary, from the region table in
	// <anno-editor-trunk>/docs/anno117/WATER.md §"Anno 117 water values per region" (all 101 ambient
	// presets parsed there; the shipped shape is <ScatterColor><x/><y/><z/>, <ScatterStrength>,
	// <ShallowWaterDepth>, <AbsorptionSmoothness>, <SpraySizeFactor>, <WaveScatterScale0/1> and
	// <AmbientLightFactorOcean>). Read so the session-preset differences are visible and no field is
	// dropped silently: the capture's cbWater reads cIWScatterColor/cIWScatterStrength from this block,
	// which is what separates amb_celtic_01 (ScatterStrength 0.15) from amb_celtic_03 (0.10).
	Vector3? ScatterColor = null,
	float? ScatterStrength = null,
	float? ShallowWaterDepth = null,
	float? AbsorptionSmoothness = null,
	float? SpraySizeFactor = null,
	float? WaveScatterScale0 = null,
	float? WaveScatterScale1 = null,
	float? AmbientLightFactorOcean = null)
{
	/// <summary>
	/// Resolves the island's ambient document and parses its water block. <c>null</c> only when the
	/// island document itself cannot be read; a missing name or document returns a record with
	/// <see cref="Name"/>/<see cref="Path"/> null so the caller can report which step failed.
	/// </summary>
	public static AmbientWater? Read(IGameDataSource source, GameProfile profile, FileDbDocument gamedata)
	{
		string? name = Text(gamedata, "GameSessionManager/SessionSettings/GlobalAmbientName")
			?? Text(gamedata, "GlobalAmbientName");
		if (name == null)
		{
			return new AmbientWater(null, null, null, null, null, null, null, null, null, null, null, null);
		}
		GamePathTable paths = profile.Paths;
		string? ambientPath = AmbientDocumentIndex.LocalPath(source, paths, name);
		if (ambientPath == null)
		{
			return new AmbientWater(name, null, null, null, null, null, null, null, null, null, null, null);
		}
		string text = Encoding.UTF8.GetString(source.Read(ambientPath));
		return Parse(name, ambientPath, text);
	}

	/// <summary>Parses the water block of an ambient document already in memory.</summary>
	public static AmbientWater Parse(string? name, string? path, string text)
	{
		ReportUnreadWaterFields(path, text);
		return new AmbientWater(
			name,
			path,
			Rgb(text, "WaterColorDeep"),
			Rgb(text, "WaterColorShallow"),
			Number(text, "ViewDepth"),
			Number(text, "Absorption"),
			Number(text, "WaveSize"),
			Number(text, "WaveAmplitude"),
			Number(text, "WaveChoppiness"),
			Number(text, "WindDamping"),
			Number(text, "WindStrength"),
			Number(text, "WaveSeed"),
			Number(text, "LightDepth"),
			Number(text, "CausticsIntensity"),
			Vector2OrNull(text, "WindDirection"),
			Number(text, "CoastalWaveFetch"),
			Number(text, "CoastalWaveWindSpeed"),
			Number(text, "CoastalWaveChoppiness"),
			Number(text, "CoastalWaveDirectionality"),
			Number(text, "CoastalWaveOceanDepth"),
			Number(text, "OffshoreWaveFetch"),
			Number(text, "OffshoreWaveWindSpeed"),
			Number(text, "OffshoreWaveChoppiness"),
			Number(text, "OffshoreWaveDirectionality"),
			Number(text, "OffshoreWaveOceanDepth"),
			Number(text, "OffshoreDistance"),
			Number(text, "OffshoreTransitionDist"),
			Number(text, "AbsorptionShallow"),
			Rgb(text, "ScatterColor"),
			Number(text, "ScatterStrength"),
			Number(text, "ShallowWaterDepth"),
			Number(text, "AbsorptionSmoothness"),
			Number(text, "SpraySizeFactor"),
			Number(text, "WaveScatterScale0"),
			Number(text, "WaveScatterScale1"),
			Number(text, "AmbientLightFactorOcean"));
	}

	/// <summary>Every <c>&lt;Water&gt;</c> field <see cref="Parse"/> reads (both games), plus vector components.</summary>
	private static readonly HashSet<string> ReadWaterFields = new(StringComparer.Ordinal)
	{
		"WaterColorDeep", "WaterColorShallow", "ViewDepth", "Absorption", "WaveSize", "WaveAmplitude",
		"WaveChoppiness", "WindDamping", "WindStrength", "WaveSeed", "LightDepth", "CausticsIntensity",
		"WindDirection", "CoastalWaveFetch", "CoastalWaveWindSpeed", "CoastalWaveChoppiness",
		"CoastalWaveDirectionality", "CoastalWaveOceanDepth", "OffshoreWaveFetch", "OffshoreWaveWindSpeed",
		"OffshoreWaveChoppiness", "OffshoreWaveDirectionality", "OffshoreWaveOceanDepth", "OffshoreDistance",
		"OffshoreTransitionDist", "AbsorptionShallow", "ScatterColor", "ScatterStrength", "ShallowWaterDepth",
		"AbsorptionSmoothness", "SpraySizeFactor", "WaveScatterScale0", "WaveScatterScale1",
		"AmbientLightFactorOcean",
	};

	/// <summary>
	/// Prints the direct children of the document's <c>&lt;Water&gt;</c> block that nothing here reads, so a
	/// field is never dropped silently. The Anno 1800 engine's ambient reader <c>0x141c70b20</c> reads 11
	/// fields there (docs/anno1800/water/ANNO1800-WATER.md §R1); a field outside them is ignored by the engine
	/// too, which the line says. The tree follows the engine's tag rule: '/' closes, anything else opens.
	/// </summary>
	private static void ReportUnreadWaterFields(string? path, string text)
	{
		int start = text.IndexOf("<Water>", StringComparison.Ordinal);
		if (start < 0)
		{
			return;
		}
		List<string> unread = [];
		int depth = 0;
		int i = start + "<Water>".Length;
		while (i < text.Length)
		{
			int open = text.IndexOf('<', i);
			int close = open < 0 ? -1 : text.IndexOf('>', open + 1);
			if (open < 0 || close < 0)
			{
				break;
			}
			if (text[open + 1] == '/')
			{
				if (depth == 0)
				{
					break;
				}
				depth--;
			}
			else
			{
				string tag = text[(open + 1)..close];
				if (depth == 0 && !ReadWaterFields.Contains(tag))
				{
					unread.Add(tag);
				}
				if (!tag.EndsWith('/'))
				{
					depth++;
				}
			}
			i = close + 1;
		}
		if (unread.Count > 0)
		{
			Console.WriteLine($"water    <Water> in {path} has {unread.Count} field(s) this viewer does not read: "
				+ string.Join(", ", unread) + " (the Anno 1800 engine's ambient reader 0x141c70b20 reads 11 water fields and ignores the rest)");
		}
	}

	/// <summary>Parses a <c>&lt;x&gt;/&lt;y&gt;</c> pair (the ambient document's 2-vectors).</summary>
	private static Vector2? Vector2OrNull(string text, string element)
	{
		IslandEditor.Core.Logging.AmbientFieldUse.Mark(element, "AmbientWater");
		Match match = Regex.Match(
			text,
			"<" + Regex.Escape(element) + @">\s*<x>([^<]*)</>\s*<y>([^<]*)</>",
			RegexOptions.CultureInvariant);
		if (!match.Success)
		{
			return null;
		}
		return Parse(match.Groups[1].Value) is { } x && Parse(match.Groups[2].Value) is { } y ? new Vector2(x, y) : null;
	}

	/// <summary>Parses a <c>&lt;x&gt;/&lt;y&gt;/&lt;z&gt;</c> colour block.</summary>
	private static Vector3? Rgb(string text, string element)
	{
		IslandEditor.Core.Logging.AmbientFieldUse.Mark(element, "AmbientWater");
		Match match = Regex.Match(
			text,
			"<" + Regex.Escape(element) + @">\s*<x>([^<]*)</>\s*<y>([^<]*)</>\s*<z>([^<]*)</>",
			RegexOptions.CultureInvariant);
		if (!match.Success)
		{
			return null;
		}
		return Parse(match.Groups[1].Value) is { } x && Parse(match.Groups[2].Value) is { } y && Parse(match.Groups[3].Value) is { } z
			? new Vector3(x, y, z)
			: null;
	}

	private static float? Number(string text, string element)
	{
		IslandEditor.Core.Logging.AmbientFieldUse.Mark(element, "AmbientWater");
		Match match = Regex.Match(text, "<" + Regex.Escape(element) + ">([^<]*)</>", RegexOptions.CultureInvariant);
		return match.Success && float.TryParse(match.Groups[1].Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
			? value
			: null;
	}

	/// <summary>
	/// One vector component; null when it does not parse, so the whole vector is absent and its caller
	/// reports it. Before 2026-11-25 a component that did not parse became 0, i.e. a black or zero
	/// vector that looked like shipped data (no shipped <c>&lt;Water&gt;</c> component fails; the rule
	/// is pinned by AmbientWaterTests).
	/// </summary>
	private static float? Parse(string text)
	{
		return float.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : null;
	}

	private static byte[] Content(FileDbDocument document, string path)
	{
		return document.Attributes(path).Select(attribute => attribute.Content.ToArray()).FirstOrDefault() ?? [];
	}

	private static string? Text(FileDbDocument document, string path)
	{
		return Decode(Content(document, path));
	}

	/// <summary>Text in a FileDB document is UTF-16LE when every second byte is zero, else UTF-8.</summary>
	private static string? Decode(byte[] bytes)
	{
		if (bytes.Length >= 2 && bytes.Length % 2 == 0)
		{
			bool wide = true;
			for (int i = 1; i < bytes.Length; i += 2)
			{
				if (bytes[i] != 0)
				{
					wide = false;
					break;
				}
			}
			if (wide)
			{
				string text = Encoding.Unicode.GetString(bytes).TrimEnd('\0');
				return text.Length == 0 ? null : text;
			}
		}
		string narrow = Encoding.UTF8.GetString(bytes).TrimEnd('\0');
		return narrow.Length == 0 ? null : narrow;
	}
}
