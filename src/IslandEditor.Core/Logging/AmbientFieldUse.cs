using System.Collections.Concurrent;

namespace IslandEditor.Core.Logging;

/// <summary>
/// Live record of which ambient-document elements the viewer's readers asked for in this run. Every field helper
/// (AmbientSettings, BloomSettings, SkyAtmosphere, AmbientWater) marks the element name it looks up, so the full
/// ambient table can say per field whether anything read it, from the run itself rather than from a typed list.
/// </summary>
public static class AmbientFieldUse
{
	private static readonly ConcurrentDictionary<string, string> Readers = new(StringComparer.Ordinal);

	/// <summary>Marks <paramref name="element"/> as read by <paramref name="reader"/> (the helper's owner type).</summary>
	public static void Mark(string element, string reader) => Readers.TryAdd(element, reader);

	/// <summary>The reader that asked for <paramref name="element"/>, or null when nothing did in this run.</summary>
	public static string? ReaderOf(string element) => Readers.TryGetValue(element, out string? reader) ? reader : null;
}
