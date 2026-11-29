using System.Buffers.Binary;
using System.Text;
using IslandEditor.Core.Common;
using IslandEditor.Core.Games;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>
/// The engine's own island list: one entry per shipped <c>.a7minfo</c> document, read through the
/// FileDB reader (<see cref="FileDbDocument"/>) — the same reader the editor uses for every other
/// shipped document.
/// <para>
/// An island is <b>not</b> "a path that ends in <c>.a7m</c>". The engine ships a separate info
/// document next to each island container, and that document carries the island's own values:
/// </para>
/// <list type="bullet">
/// <item><c>ActiveMapGrid/x</c>, <c>ActiveMapGrid/y</c> — the active grid in cells, beside a 64-byte
/// <c>bits</c> mask.</item>
/// <item><c>MapSize</c> — <b>NOT PRESENT</b>: the element occurs on 0 of 301 shipped documents
/// (docs/anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md §9). The world size the viewer prints comes from the
/// island header (grid cells x unit scale), not from this document, so the two fields below stay 0
/// and are not a silent default of a shipped value.</item>
/// <item><c>MapSource/SourceMap</c> — the editor map document (<c>.a7me</c>), <b>not</b> the render
/// container; the container is the sibling <c>.a7m</c> of the same stem (301 of each are shipped,
/// one pair per island).</item>
/// <item><c>Version/VersionList/None</c> — one node per document in the bundle; the node whose
/// <c>FileTypeName</c> is <c>EditorFile</c> carries the editor document version.</item>
/// </list>
/// <para>
/// A <c>.a7minfo</c> that cannot be read, or whose sibling <c>.a7m</c> is missing, is reported, never
/// skipped silently: the island list must not look complete when it is not.
/// </para>
/// </summary>
public static class IslandCatalog
{
	public sealed record Entry(
		string InfoPath,
		string ContainerPath,
		string EditorMapPath,
		string Name,
		int MapSizeX,
		int MapSizeY,
		int ActiveGridX,
		int ActiveGridY,
		RectI ActiveMapRect,
		int EditorFileVersion);

	public sealed record Catalog(IReadOnlyList<Entry> Entries, int Unreadable, int WithoutContainer);

	/// <summary>
	/// The shipped data folder and session that group an island in the island list: the first path
	/// component under <c>data</c> (the pack - <c>dlc03</c>, <c>eoy21</c>, ...; <c>data</c> itself when
	/// the path is <c>data/sessions/...</c>) plus the island name's own prefix (<c>colony03</c>,
	/// <c>moderate</c>, <c>campaign</c>, ...). A campaign island is grouped by its <b>chapter</b> folder
	/// instead, because that folder is the story stage the record was authored for
	/// (<c>data/sessions/islands/campaign/moderate/chapter04/...</c> → <c>data/campaign/chapter04</c>);
	/// the map template that places it is the stage selector (docs/evidence/ANNO1800-CAMPAIGN-STAGES-2026-11-29.md).
	/// The island's parent folder is always <c>pool</c> and is not a group, which is what the picker and
	/// File &gt; Open Island used to show for every island.
	/// </summary>
	public static string GroupOf(Entry entry) => GroupOf(entry.InfoPath, entry.Name);

	/// <inheritdoc cref="GroupOf(Entry)"/>
	public static string GroupOf(string infoPath, string name)
	{
		string[] parts = infoPath.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
		string pack = "data";
		for (int i = 0; i + 1 < parts.Length; i++)
		{
			if (string.Equals(parts[i], "data", StringComparison.OrdinalIgnoreCase)
				&& !string.Equals(parts[i + 1], "sessions", StringComparison.OrdinalIgnoreCase))
			{
				pack = parts[i + 1];
				break;
			}
		}
		int islands = Array.FindIndex(parts, part => string.Equals(part, "islands", StringComparison.OrdinalIgnoreCase));
		if (islands >= 0 && islands + 3 < parts.Length
			&& string.Equals(parts[islands + 1], "campaign", StringComparison.OrdinalIgnoreCase))
		{
			// islands/campaign/<session>/<chapter>/<island>/... - the chapter folder is the stage.
			return pack + "/campaign/" + parts[islands + 3];
		}
		int cut = name.IndexOf('_', StringComparison.Ordinal);
		string session = cut > 0 ? name[..cut] : name;
		return pack + "/" + session;
	}

	/// <summary>
	/// Reads the island record of every island container, in the order the index lists them (the shipped
	/// order - no name sort, no size sort). The containers are found by content
	/// (<see cref="IslandContainers"/>), and each record's name follows the engine's own rule:
	/// <c>FUN_1411710e0</c> swaps the UTF-16 <c>".a7m"</c> (0x145150d18) for <c>".a7minfo"</c> (0x145150d28).
	/// A container whose record is missing, or which lacks the engine's suffix, is counted in
	/// <see cref="Catalog.WithoutContainer"/> (now: islands without a record) instead of disappearing.
	/// </summary>
	public static Catalog Read(IGameDataSource source, GameProfile profile)
	{
		List<Entry> entries = new();
		int unreadable = 0;
		int withoutContainer = 0;
		IReadOnlySet<string> islands = IslandContainers.Set(source);
		foreach (string islandContainer in source.Paths.Where(islands.Contains))
		{
			if (!islandContainer.EndsWith(".a7m", StringComparison.OrdinalIgnoreCase))
			{
				Console.WriteLine($"NOT FOUND  island record for {islandContainer}: the container lacks the engine's .a7m suffix, so FUN_1411710e0's .a7minfo name does not apply");
				withoutContainer++;
				continue;
			}
			string path = islandContainer[..^".a7m".Length] + ".a7minfo";
			if (!source.TryFind(path, out _))
			{
				Console.WriteLine($"NOT FOUND  island record {path} (container {islandContainer} ships without it)");
				withoutContainer++;
				continue;
			}
			FileDbDocument document;
			try
			{
				document = FileDbDocument.Read(source.Read(path), profile.FileDb, path);
			}
			catch (Exception exception) when (exception is InvalidDataException or ArgumentException or IndexOutOfRangeException)
			{
				unreadable++;
				continue;
			}
			string container = islandContainer;
			byte[] mapSize = Content(document, "MapSize");
			int mapSizeX = mapSize.Length >= 4 ? BinaryPrimitives.ReadInt32LittleEndian(mapSize) : 0;
			int mapSizeY = mapSize.Length >= 8 ? BinaryPrimitives.ReadInt32LittleEndian(mapSize.AsSpan(4)) : 0;
			// ActiveMapRect is the 16-byte root attribute engine-a7minfo-activemaprect.tsv decoded on
			// 301/301 islands: x0, y0, x1, y1 in map cells (the interleaved order; the split order is
			// invalid on 142). 252/301 islands are smaller than the map. The engine uses it as the
			// playable/frame region; the viewer reads it here and does not frame with it yet (C15).
			byte[] activeRect = Content(document, "ActiveMapRect");
			RectI activeMapRect;
			if (activeRect.Length >= 16)
			{
				activeMapRect = new RectI(
					BinaryPrimitives.ReadInt32LittleEndian(activeRect),
					BinaryPrimitives.ReadInt32LittleEndian(activeRect.AsSpan(4)),
					BinaryPrimitives.ReadInt32LittleEndian(activeRect.AsSpan(8)),
					BinaryPrimitives.ReadInt32LittleEndian(activeRect.AsSpan(12)));
				if (activeMapRect.Left < 0 || activeMapRect.Top < 0
					|| activeMapRect.Right > mapSizeX || activeMapRect.Bottom > mapSizeY
					|| activeMapRect.Right <= activeMapRect.Left || activeMapRect.Bottom <= activeMapRect.Top)
				{
					Console.WriteLine($"NOT FOUND  {path}: ActiveMapRect {activeMapRect.Left} {activeMapRect.Top} {activeMapRect.Right} {activeMapRect.Bottom} is not inside MapSize {mapSizeX}x{mapSizeY}; the full map is the neutral rect");
					activeMapRect = new RectI(0, 0, mapSizeX, mapSizeY);
				}
			}
			else
			{
				Console.WriteLine($"NOT FOUND  {path}: ActiveMapRect is absent; the full MapSize is the neutral rect");
				activeMapRect = new RectI(0, 0, mapSizeX, mapSizeY);
			}
			FileDbNode? grid = document.Nodes().FirstOrDefault(node => string.Equals(node.Path, "ActiveMapGrid", StringComparison.Ordinal));
			int gridX = U32(grid?.Attribute("x"));
			int gridY = U32(grid?.Attribute("y"));
			int editorVersion = 0;
			foreach (FileDbNode node in document.Nodes())
			{
				if (!string.Equals(node.Path, "Version/VersionList/None", StringComparison.Ordinal))
				{
					continue;
				}
				if (string.Equals(AttributeText(node, "FileTypeName"), "EditorFile", StringComparison.Ordinal))
				{
					editorVersion = U32(node.Attribute("FileVersion"));
					break;
				}
			}
			FileDbAttribute? sourceMap = document.Nodes()
				.FirstOrDefault(node => string.Equals(node.Path, "MapSource", StringComparison.Ordinal))
				?.Attribute("SourceMap");
			string? editorMap = sourceMap is { } mapAttribute ? Decode(mapAttribute.Content) : null;
			entries.Add(new Entry(
				path,
				container,
				(editorMap ?? "").Replace('\\', '/'),
				Path.GetFileNameWithoutExtension(container),
				mapSizeX,
				mapSizeY,
				gridX,
				gridY,
				activeMapRect,
				editorVersion));
		}
		return new Catalog(entries, unreadable, withoutContainer);
	}

	/// <summary>Case-insensitive match on the container's file name, the name the viewer takes as an island.</summary>
	public static Entry? Find(Catalog catalog, string islandStem)
	{
		return catalog.Entries.FirstOrDefault(entry => string.Equals(entry.Name, islandStem, StringComparison.OrdinalIgnoreCase));
	}

	/// <summary>
	/// The <c>MapSource/SourceMap</c> value of one <c>.a7minfo</c>, decoded and with the shipped
	/// backslashes turned into index separators, or <c>null</c> when the document or the field is
	/// absent. The single definition of that field lives here, so a reader that needs the editor map
	/// path for one island reuses this decoding rule instead of growing a second copy.
	/// </summary>
	public static string? EditorMapPath(IGameDataSource source, GameProfile profile, string infoPath)
	{
		if (!source.TryFind(infoPath, out _))
		{
			return null;
		}
		FileDbDocument document = FileDbDocument.Read(source.Read(infoPath), profile.FileDb, infoPath);
		FileDbAttribute? sourceMap = document.Nodes()
			.FirstOrDefault(node => string.Equals(node.Path, "MapSource", StringComparison.Ordinal))
			?.Attribute("SourceMap");
		return sourceMap is { } mapAttribute ? Decode(mapAttribute.Content)?.Replace('\\', '/') : null;
	}

	private static byte[] Content(FileDbDocument document, string path)
	{
		return document.Attributes(path).Select(attribute => attribute.Content.ToArray()).FirstOrDefault() ?? [];
	}

	private static string? AttributeText(FileDbDocument document, string path, string name)
	{
		return AttributeText(document.Nodes().FirstOrDefault(node => string.Equals(node.Path, path, StringComparison.Ordinal)), name);
	}

	private static string? AttributeText(FileDbNode? node, string name)
	{
		return node?.Attribute(name) is { } attribute ? Decode(attribute.Content) : null;
	}

	private static int U32(FileDbAttribute? attribute)
	{
		return attribute is { } value && value.Content.Length == 4 ? BinaryPrimitives.ReadInt32LittleEndian(value.Content) : 0;
	}

	/// <summary>
	/// Prints the chosen island record's fields with the bytes they were decoded from, so the island's
	/// identity can be checked against the shipped document instead of against the viewer's claims.
	/// Called only for the island being opened, not for the whole catalog.
	/// </summary>
	public static void Trace(Entry entry, IGameDataSource source, GameProfile profile)
	{
		if (!ReaderTrace.Enabled)
		{
			return;
		}
		FileDbDocument document = FileDbDocument.Read(source.Read(entry.InfoPath), profile.FileDb, entry.InfoPath);
		byte[] mapSize = Content(document, "MapSize");
		ReaderTrace.Field(entry.InfoPath, "MapSize", mapSize, $"{entry.MapSizeX} x {entry.MapSizeY} world unit(s)");
		byte[] activeRect = Content(document, "ActiveMapRect");
		ReaderTrace.Field(entry.InfoPath, "ActiveMapRect", activeRect,
			$"{entry.ActiveMapRect.Left} {entry.ActiveMapRect.Top} {entry.ActiveMapRect.Right} {entry.ActiveMapRect.Bottom}");
		FileDbNode? grid = document.Nodes().FirstOrDefault(node => string.Equals(node.Path, "ActiveMapGrid", StringComparison.Ordinal));
		if (grid?.Attribute("x") is { } x)
		{
			ReaderTrace.Field(entry.InfoPath, "ActiveMapGrid/x", x.Content, ReaderTrace.Number(entry.ActiveGridX));
		}
		if (grid?.Attribute("y") is { } y)
		{
			ReaderTrace.Field(entry.InfoPath, "ActiveMapGrid/y", y.Content, ReaderTrace.Number(entry.ActiveGridY));
		}
		FileDbAttribute? sourceMap = document.Nodes()
			.FirstOrDefault(node => string.Equals(node.Path, "MapSource", StringComparison.Ordinal))
			?.Attribute("SourceMap");
		if (sourceMap is { } mapAttribute)
		{
			ReaderTrace.Field(entry.InfoPath, "MapSource/SourceMap", mapAttribute.Content, entry.EditorMapPath);
		}
		ReaderTrace.Derived(
			entry.InfoPath,
			"container",
			entry.ContainerPath,
			"sibling .a7m of the same stem, present in the index; SourceMap names the .a7me editor map, not this");
	}

	/// <summary>
	/// FileDB text is UTF-16LE when every second byte is zero, else UTF-8. This is the same rule
	/// <see cref="SessionAudit"/> and <c>IslandSceneLoader</c> apply to a field whose encoding no
	/// shipped schema declares.
	/// </summary>
	private static string? Decode(ReadOnlySpan<byte> content)
	{
		if (content.IsEmpty)
		{
			return null;
		}
		byte[] bytes = content.ToArray();
		if (bytes.Length >= 2 && bytes.Length % 2 == 0 && bytes.Where((_, index) => index % 2 == 1).All(b => b == 0))
		{
			string wide = Encoding.Unicode.GetString(bytes).TrimEnd('\0');
			return wide.Length == 0 ? null : wide;
		}
		string narrow = Encoding.UTF8.GetString(bytes).TrimEnd('\0');
		return narrow.Length == 0 ? null : narrow;
	}
}
