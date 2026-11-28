using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace IslandEditor.Core.Games;

public sealed record EngineGlobals(float? NoRtAmbientFactor, float? MinimumSkyLight, float? StarStrength, float? TonemapLowEdge, float? TonemapLowPower, float? LightFactor, float? NightGlowFactor, float? GlowFactor, float? EyeAdaptionMaxExposure)
{
	private static readonly Regex Tag = new Regex("<([A-Za-z][A-Za-z0-9_ ]*)>\\s*([^<]*?)\\s*</>", RegexOptions.CultureInvariant);

	public static EngineGlobals Parse(string xml)
	{
		ArgumentNullException.ThrowIfNull(xml, nameof(xml));
		Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		foreach (Match item in Tag.Matches(xml))
		{
			values[item.Groups[1].Value.Trim()] = item.Groups[2].Value;
		}
		return new EngineGlobals(Number("NoRTAmbientFactor"), Number("MinimumSkyLight"), Number("StarStrength"), Number("TonemapLowEdge"), Number("TonemapLowPower"), Number("LightFactor"), Number("NightGlowFactor"), Number("GlowFactor"), Number("EyeAdaptionMaxExposure"));
		float? Number(string name)
		{
			string value;
			float result;
			return (values.TryGetValue(name, out value) && float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result)) ? new float?(result) : ((float?)null);
		}
	}

	public override string ToString()
	{
		return $"no-RT ambient={Show(NoRtAmbientFactor)}, minimum sky light={Show(MinimumSkyLight)}, star strength={Show(StarStrength)}, tone low edge={Show(TonemapLowEdge)}, tone low power={Show(TonemapLowPower)}, light factor={Show(LightFactor)}, night glow={Show(NightGlowFactor)}, glow={Show(GlowFactor)}, eye adaptation max={Show(EyeAdaptionMaxExposure)}";
	}

	private static string Show(float? value)
	{
		return value?.ToString("0.####", CultureInfo.InvariantCulture) ?? "absent";
	}
}
