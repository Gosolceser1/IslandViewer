using System.Collections.Generic;

namespace IslandEditor.Sequence;

/// <summary>One file in a <see cref="IGameDataSource"/>.</summary>
/// <param name="Path">The game's virtual path, e.g. <c>data/graphics/…</c>.</param>
/// <param name="Size">Uncompressed byte length.</param>
/// <param name="Offset">Byte offset inside the archive; 0 for folder-backed sources.</param>
/// <param name="Archive">Archive ordinal; -1 for folder-backed sources.</param>
public readonly record struct GameSourceEntry(string Path, long Size, long Offset, int Archive)
{
	/// <summary>A folder-backed entry has no archive location.</summary>
	public bool IsArchiveBacked => Archive >= 0;
}

/// <summary>
/// A read-only view of game data that does not care where it comes from: the installed archives or
/// an extracted island package. Paths are the game's virtual paths (<c>data/…</c>), so a scene
/// loader built on this interface runs unchanged against either source.
/// </summary>
public interface IGameDataSource
{
	/// <summary>Every path the source holds, in stable order.</summary>
	IEnumerable<string> Paths { get; }

	/// <summary>True when the path exists; <paramref name="entry"/> carries its location and size.</summary>
	bool TryFind(string path, out GameSourceEntry entry);

	/// <summary>The path's bytes. Throws when the path is not in the source.</summary>
	byte[] Read(string path);

	/// <summary>The first <paramref name="count"/> bytes, or the whole file when it is shorter.</summary>
	byte[] ReadPrefix(string path, int count)
	{
		byte[] bytes = Read(path);
		return bytes.Length <= count ? bytes : bytes[..count];
	}
}
