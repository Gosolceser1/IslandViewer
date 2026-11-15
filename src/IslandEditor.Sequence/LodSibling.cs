using System.Globalization;
using System.Text.RegularExpressions;

namespace IslandEditor.Sequence;

/// <summary>
/// A <c>.cfg</c> MODEL names one LOD (<c>..._lodN.rdm</c>). Some shipped configs name a level the
/// install does not hold — the DLC06 fortress <c>fortress_square_01_02.cfg</c> names
/// <c>..._lod0.rdm</c> while only <c>_lod1</c>..<c>_lod4</c> ship. The engine picks a shipped level at
/// runtime; that selection rule was not recovered, so this resolves to the next shipped sibling and
/// the caller reports the substitution instead of silently dropping the object.
///
/// <para>
/// <b>Anno 117 names the authoring <c>.fbx</c>, not the cooked <c>.rdm</c>.</b> A 117 MODEL
/// <c>&lt;FileName&gt;</c> is e.g.
/// <c>.../trees/tree_beech_02/rdm/tree_beech_02_a.fbx</c>, and the cooked mesh sits <b>beside it,
/// same directory, same stem, extension <c>.rdm</c></b> (<c>tree_beech_02_a.rdm</c>, 281,967 B).
/// Measured over the shipped archive: <b>481 of 481</b> <c>.fbx</c> references in the 603 prop
/// documents the 145 islands' PropGrids name resolve this way, and 0 of them have
/// <c>_lod0.rdm</c> (117 does not use Anno 1800's <c>&lt;stem&gt;_lod0.rdm</c> ladder). Anno 1800
/// never names a <c>.fbx</c>, so its resolution is unchanged.
/// </para>
/// </summary>
public static class LodSibling
{
	public static string Resolve(IGameDataSource source, string path)
	{
		if (source.TryFind(path, out _))
		{
			return path;
		}
		if (path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
		{
			// Anno 117: the cooked mesh is the same-stem .rdm in the same directory. Nothing else is
			// tried; the caller reports the miss when that sibling is absent too.
			string sibling = path[..^4] + ".rdm";
			return source.TryFind(sibling, out _) ? sibling : path;
		}
		Match match = Regex.Match(path, @"^(?<stem>.*_lod)(?<level>\d+)(?<ext>\.rdm)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
		if (!match.Success || !int.TryParse(match.Groups["level"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int level))
		{
			// A config may name the mesh without the LOD suffix (`wall_top_trim_01.rdm`) while the
			// files ship as `_lod0`..`_lod2`; a missing numbered level is handled below.
			if (path.EndsWith(".rdm", StringComparison.OrdinalIgnoreCase))
			{
				string stem = path[..^4];
				for (int candidateLevel = 0; candidateLevel <= 8; candidateLevel++)
				{
					string candidate = stem + "_lod" + candidateLevel.ToString(CultureInfo.InvariantCulture) + ".rdm";
					if (source.TryFind(candidate, out _))
					{
						return candidate;
					}
				}
			}
			return path;
		}
		for (int next = level + 1; next <= level + 8; next++)
		{
			string candidate = match.Groups["stem"].Value + next.ToString(CultureInfo.InvariantCulture) + match.Groups["ext"].Value;
			if (source.TryFind(candidate, out _))
			{
				return candidate;
			}
		}
		return path;
	}
}
