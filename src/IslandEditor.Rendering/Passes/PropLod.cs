namespace IslandEditor.Rendering.Passes;

/// <summary>
/// The engine's per-object mesh level: which <c>.rdm</c> belongs to a level (<c>0x141e7ec90</c>), which level a
/// distance selects (<c>0x141e50380</c>) and which shipped level then draws (<c>0x141d82e70..0x141d82e96</c>).
/// </summary>
internal static class PropLod
{
	/// <summary><c>141e503b1 mov ebx,5</c>: five levels; the value 5 itself means "not drawn".</summary>
	internal const int NotDrawn = 5;

	/// <summary>
	/// The file of <paramref name="level"/>, or null when <paramref name="path"/> has no level ladder.
	/// <c>0x141e7ec90</c> searches backwards for <c>"_lod0."</c> (<c>0x14520b630</c>) and formats
	/// <c>"%ls_lod%u.rdm"</c> (<c>0x14520b640</c>) from what precedes it.
	/// </summary>
	internal static string? LevelPath(string path, int level)
	{
		const string Marker = "_lod0.";
		int at = path.LastIndexOf(Marker, StringComparison.OrdinalIgnoreCase);
		return at < 0 ? null : $"{path[..at]}_lod{level}.rdm";
	}

	/// <summary>
	/// <c>141e503c0..141e503f6</c>: the first level whose squared distance exceeds the distance; past the last it is
	/// <see cref="NotDrawn"/>, which becomes the last level when culling is not allowed.
	/// </summary>
	internal static int Select(ReadOnlySpan<float> squaredDistances, float distanceSquared, bool allowCull)
	{
		int level = NotDrawn;
		for (int i = 0; i < squaredDistances.Length && i < NotDrawn; i++)
		{
			if (squaredDistances[i] > distanceSquared)
			{
				level = i;
				break;
			}
		}
		return !allowCull && level == NotDrawn ? NotDrawn - 1 : level;
	}

	/// <summary><c>141d82e80..141d82e96</c>: the nearest shipped level at or below the selected one; unchanged when there is none.</summary>
	internal static int NearestShipped(int selected, Func<int, bool> shipped)
	{
		if (selected >= NotDrawn)
		{
			return selected;
		}
		for (int level = selected; level >= 0; level--)
		{
			if (shipped(level))
			{
				return level;
			}
		}
		return selected;
	}
}
