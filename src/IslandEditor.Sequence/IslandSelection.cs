using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace IslandEditor.Sequence;

/// <summary>
/// Resolves one island bundle from the index. The rule this replaces — first <c>.a7m</c> whose path
/// <em>contains</em> the filter — silently picks a sibling: <c>colony01_m_01</c> also matches
/// <c>colony01_m_01_river_01</c>, and <c>moderate_s_1</c> matches <c>moderate_s_10</c>. Every
/// single-island tool that resolved its target that way could therefore read the wrong island and
/// report it as the requested one.
/// </summary>
internal static class IslandSelection
{
	/// <summary>
	/// Picks one of <paramref name="islands"/> - the island containers found by content
	/// (<see cref="IslandContainers.Find(IGameDataSource)"/>), not every path. Precedence: exact path, exact
	/// container stem, then a unique substring match. Ambiguity is reported instead of resolved by list order.
	/// The ".a7m" handling below only normalises what the user typed; it does not select files.
	/// </summary>
	public static string? Resolve(IEnumerable<string> islands, string filter, out string? problem)
	{
		string normalised = filter.Trim().Replace('\\', '/').TrimStart('/');
		if (normalised.EndsWith(".a7m", StringComparison.OrdinalIgnoreCase))
		{
			normalised = normalised[..^4];
		}
		string stem = normalised.Contains('/') ? normalised[(normalised.LastIndexOf('/') + 1)..] : normalised;

		List<string> candidates = islands.ToList();

		string? match =
			candidates.FirstOrDefault(path => string.Equals(path, normalised + ".a7m", StringComparison.OrdinalIgnoreCase))
			?? candidates.FirstOrDefault(path => string.Equals(Path.GetFileNameWithoutExtension(path), stem, StringComparison.OrdinalIgnoreCase))
			?? candidates.FirstOrDefault(path => path.EndsWith("/" + normalised + ".a7m", StringComparison.OrdinalIgnoreCase));
		if (match != null)
		{
			problem = null;
			return match;
		}

		List<string> loose = candidates
			.Where(path => path.Contains(normalised, StringComparison.OrdinalIgnoreCase))
			.ToList();
		if (loose.Count == 1)
		{
			problem = null;
			return loose[0];
		}
		problem = loose.Count == 0
			? $"island '{filter}' NOT FOUND"
			: $"island '{filter}' is ambiguous: {string.Join(", ", loose.Take(6).Select(Path.GetFileNameWithoutExtension))}{(loose.Count > 6 ? ", …" : "")}";
		return null;
	}
}
