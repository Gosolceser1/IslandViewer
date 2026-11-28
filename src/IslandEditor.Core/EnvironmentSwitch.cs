using System;
using System.Collections.Generic;

namespace IslandEditor.Core;

/// <summary>
/// The single reader for the Core performance environment knobs. The viewer's rendering switches live in
/// <c>IslandEditor.Rendering.ViewerSwitches</c>; Core cannot reference that assembly, so the terrain
/// scheduler and memory monitor read through this cache instead of calling the process environment directly.
/// Values are read once, so the startup report and the consumer see the same text.
/// </summary>
internal static class EnvironmentSwitch
{
	private static readonly Dictionary<string, string?> Values = new(StringComparer.Ordinal);
	private static readonly object Gate = new();

	public static string? Get(string name)
	{
		lock (Gate)
		{
			if (!Values.TryGetValue(name, out string? value))
			{
				value = Environment.GetEnvironmentVariable(name);
				Values[name] = value;
			}
			return value;
		}
	}
}
