using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using IslandEditor.Core.Logging;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>
/// The default of an effect parameter as the shipped shader source declares it: the annotation block
/// <c>float cName { name = "...", min = ..., max = ..., default = 0.1 };</c> in the archive's <c>.fx</c>, or in a file it
/// <c>#include</c>s (resolved relative to the including file, as the shader compiler does). This is the engine's effect
/// parameter default (the value a material inherits when it omits the field), read from game data instead of typed.
/// NaN with a NOT FOUND line when the source, the parameter or its default is not there.
/// </summary>
internal static class ShippedEffectDefaults
{
	private static readonly ConcurrentDictionary<(string Effect, string Name), float> Cache = new();

	private static readonly Regex Include = new(@"^\s*#include\s+""([^""]+)""", RegexOptions.Multiline | RegexOptions.Compiled);

	public static float Get(string effectPath, string parameter)
	{
		if (Cache.TryGetValue((effectPath, parameter), out float cached))
		{
			return cached;
		}
		float value = float.NaN;
		if (Dx12Viewer.ShippedArchive is not { } source || effectPath.Length == 0)
		{
			Log.NotFound("NF-EFFECT-DEFAULT", "effect.default." + parameter, $"effect default {parameter}: no game archive or effect path ({effectPath}); no value");
		}
		else if (Find(source, effectPath, parameter, new HashSet<string>(StringComparer.OrdinalIgnoreCase)) is { } found)
		{
			value = found.Value;
			Log.Info("effect.default." + parameter, $"effect   default {parameter} = {value.ToString(CultureInfo.InvariantCulture)} read from {found.File} (annotation 'default')");
		}
		else
		{
			Log.NotFound("NF-EFFECT-DEFAULT", "effect.default." + parameter, $"effect default {parameter}: no annotated declaration with a 'default' in {effectPath} or its includes; no value");
		}
		Cache[(effectPath, parameter)] = value;
		return value;
	}

	/// <summary>The value of <c>#define <paramref name="name"/> value</c> in the shipped effect or its includes; NaN (printed) when absent.</summary>
	public static float Define(string effectPath, string name) =>
		Lookup(effectPath, "#define " + name, @"^\s*#define\s+" + Regex.Escape(name) + @"\s+([-+0-9.eE]+)", "define");

	/// <summary>
	/// The last argument of a call <c><paramref name="function"/>(..., value)</c> in the shipped effect or its includes, when
	/// it is a numeric literal; NaN (printed) when absent.
	/// </summary>
	public static float CallLiteral(string effectPath, string function) =>
		Lookup(effectPath, function + "(...)", @"\b" + Regex.Escape(function) + @"\s*\([^;]*?,\s*([-+0-9.eE]+)\s*\)", "call literal");

	/// <summary>The numeric literal multiplied into <c><paramref name="variable"/></c> (<c>value * variable</c>) in the shipped effect or its includes; NaN (printed) when absent.</summary>
	public static float FactorOf(string effectPath, string variable) =>
		Lookup(effectPath, "* " + variable, @"([0-9]*\.?[0-9]+(?:[eE][-+]?[0-9]+)?)\s*\*\s*" + Regex.Escape(variable) + @"\b", "factor");

	private static float Lookup(string effectPath, string key, string pattern, string what)
	{
		if (Cache.TryGetValue((effectPath, key), out float cached))
		{
			return cached;
		}
		float value = float.NaN;
		if (Dx12Viewer.ShippedArchive is { } source && effectPath.Length > 0
			&& Find(source, effectPath, pattern, new HashSet<string>(StringComparer.OrdinalIgnoreCase), raw: true) is { } found)
		{
			value = found.Value;
			Log.Info("effect.default." + key, $"effect   {what} {key} = {value.ToString(CultureInfo.InvariantCulture)} read from {found.File}");
		}
		else
		{
			Log.NotFound("NF-EFFECT-DEFAULT", "effect.default." + key, $"effect {what} {key}: not found in {effectPath} or its includes; no value");
		}
		Cache[(effectPath, key)] = value;
		return value;
	}

	private static (float Value, string File)? Find(ArchiveGameDataSource source, string path, string parameter, HashSet<string> seen, bool raw = false)
	{
		if (!seen.Add(path) || !source.TryFind(path, out _))
		{
			return null;
		}
		string text = Encoding.UTF8.GetString(source.Read(path));
		Match match = raw
			? Regex.Match(text, parameter, RegexOptions.Multiline)
			: Regex.Match(text, @"\b" + Regex.Escape(parameter) + @"\s*\{[^}]*?\bdefault\s*=\s*([-+0-9.eE]+)", RegexOptions.Singleline);
		if (match.Success && float.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
		{
			return (value, path);
		}
		string folder = path[..(path.LastIndexOf('/') + 1)];
		foreach (Match include in Include.Matches(text))
		{
			string resolved = Normalize(folder + include.Groups[1].Value.Replace('\\', '/'));
			if (Find(source, resolved, parameter, seen, raw) is { } found)
			{
				return found;
			}
		}
		return null;
	}

	private static string Normalize(string path)
	{
		List<string> parts = [];
		foreach (string part in path.Split('/'))
		{
			if (part == "..")
			{
				if (parts.Count > 0)
				{
					parts.RemoveAt(parts.Count - 1);
				}
			}
			else if (part.Length > 0 && part != ".")
			{
				parts.Add(part);
			}
		}
		return string.Join('/', parts);
	}
}
