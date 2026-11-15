using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using IslandEditor.Core.Games;

namespace IslandEditor.Sequence;

/// <summary>One chunk cell of an editor level: <c>&lt;Chunk&gt;XxY&lt;/Chunk&gt;</c>.</summary>
public readonly record struct EditorLevelChunk(int X, int Y);

/// <summary>
/// The island's <c>&lt;AnnoEditorLevel&gt;</c> document (<c>&lt;island&gt;.a7me</c>): the Anno
/// Editor's level definition — the world extent, the editor's chunk size, and the chunk cells the
/// level lists. Plain XML, one file per island that ships one.
///
/// <para><b>What it is, with evidence.</b> Not a name guess:</para>
/// <list type="bullet">
/// <item>The root element is <c>AnnoEditorLevel</c> and the body is <c>FileVersion</c>,
/// <c>Dimensions/X|Z</c>, <c>ChunkSize/X|Z</c> and <c>Chunks/Column/Chunk</c>
/// (<c>data/sessions/islands/pool/moderate/moderate_l_01/moderate_l_01.a7me</c>, 1,330 B, read
/// byte for byte).</item>
/// <item>The island's <c>.a7minfo</c> points at it: <c>MapSource/SourceMap</c> is
/// <c>data\sessions\islands\pool\moderate\moderate_l_01.a7me</c> (UTF-16LE, 136 B); the container
/// is the sibling <c>.a7m</c> (<see cref="IslandCatalog"/>).</item>
/// <item>Its <c>Dimensions</c> equals the <c>rd3d</c> header's <c>Terrain/GridWidth ×
/// Terrain/UnitScale</c> on every island checked by <c>--editor-level-audit</c>.</item>
/// </list>
///
/// <para><b>The retail executable never reads it.</b> A scan of the whole 430,808,600-byte
/// <c>Anno1800.exe</c> finds 0 ASCII and 0 UTF-16LE occurrences of <c>a7me</c>, <c>.a7me</c>,
/// <c>AnnoEditorLevel</c> and <c>MapSource</c> — the last being the only shipped pointer to the
/// file, which the engine therefore cannot even follow. The viewer reads the document to account
/// for the family and to cross-check the island's extent; nothing in the render path consumes it.
/// </para>
///
/// <para>Every member is nullable for the same reason as <see cref="IslandSceneHeader"/>: <c>null</c>
/// means the document does not carry the field (NOT FOUND), never a substituted default.</para>
/// </summary>
public sealed record EditorLevel(
	string Path,
	int? FileVersion,
	int? DimensionX,
	int? DimensionZ,
	int? ChunkSizeX,
	int? ChunkSizeZ,
	IReadOnlyList<EditorLevelChunk> Chunks,
	int ColumnCount,
	int DistinctChunkCount,
	int UnparsedChunks,
	int OutOfGridChunks,
	int ColumnIndexMismatches)
{
	/// <summary>Chunk cells across one axis: <c>Dimensions/X / ChunkSize/X</c>, 0 when either is absent.</summary>
	public int GridColumns => DimensionX is { } dimension && ChunkSizeX is { } size && size > 0 ? dimension / size : 0;

	/// <summary>Chunk cells across one axis: <c>Dimensions/Z / ChunkSize/Z</c>, 0 when either is absent.</summary>
	public int GridRows => DimensionZ is { } dimension && ChunkSizeZ is { } size && size > 0 ? dimension / size : 0;

	/// <summary>True when the document lists every cell of the grid it declares.</summary>
	public bool ListsFullGrid => GridColumns > 0 && GridRows > 0 && DistinctChunkCount == GridColumns * GridRows;
}

/// <summary>
/// Where one island's <c>.a7me</c> was found and what it parsed to. <see cref="Path"/> is null when
/// the island ships none; <see cref="Level"/> is null when it ships one that does not parse
/// (<see cref="Error"/> says why).
/// </summary>
public sealed record EditorLevelCheck(
	string BundlePath,
	string InfoPath,
	string? PointerPath,
	string? PointerError,
	string SiblingPath,
	bool SiblingResolves,
	string? Path,
	string Via,
	EditorLevel? Level,
	string? Error);

/// <summary>
/// Reads and reports <c>.a7me</c>. See <see cref="EditorLevel"/> for what the document is and for
/// the proof that the engine does not read it.
/// </summary>
public static class EditorLevelFile
{
	/// <summary>Same extent tolerance <see cref="IslandGeometryAudit"/> applies to world sizes.</summary>
	private const float ExtentTolerance = 1e-3f;

	/// <summary>
	/// Reads one <c>.a7me</c>. Returns <c>null</c> when the source does not hold the path
	/// (<paramref name="error"/> stays null) or when the bytes are not a readable
	/// <c>AnnoEditorLevel</c> document (<paramref name="error"/> says why).
	/// </summary>
	public static EditorLevel? TryRead(IGameDataSource source, string path, out string? error)
	{
		error = null;
		if (!source.TryFind(path, out _))
		{
			return null;
		}
		XDocument document;
		try
		{
			XmlReaderSettings settings = new()
			{
				// A shipped island document has no DTD; refusing one keeps the reader from
				// resolving an external entity named by the file.
				DtdProcessing = DtdProcessing.Prohibit,
				XmlResolver = null,
			};
			using StringReader text = new(Decode(source.Read(path)));
			using XmlReader xml = XmlReader.Create(text, settings);
			document = XDocument.Load(xml);
		}
		catch (Exception exception) when (exception is XmlException or DecoderFallbackException or IOException)
		{
			error = $"{exception.GetType().Name}: {exception.Message}";
			return null;
		}
		if (document.Root is not { } root)
		{
			error = "the document has no root element";
			return null;
		}
		if (!string.Equals(root.Name.LocalName, "AnnoEditorLevel", StringComparison.Ordinal))
		{
			error = $"the root element is <{root.Name.LocalName}>, not <AnnoEditorLevel>";
			return null;
		}

		int? fileVersion = Int(root.Element("FileVersion"));
		XElement? dimensions = root.Element("Dimensions");
		XElement? chunkSize = root.Element("ChunkSize");
		int? dimensionX = Int(dimensions?.Element("X"));
		int? dimensionZ = Int(dimensions?.Element("Z"));
		int? chunkSizeX = Int(chunkSize?.Element("X"));
		int? chunkSizeZ = Int(chunkSize?.Element("Z"));

		List<EditorLevelChunk> chunks = new();
		int columns = 0;
		int unparsed = 0;
		int columnMismatches = 0;
		foreach (XElement column in root.Element("Chunks")?.Elements("Column") ?? [])
		{
			columns++;
			int columnIndex = -1;
			foreach (XElement chunk in column.Elements("Chunk"))
			{
				if (!TryParseChunk(chunk.Value, out EditorLevelChunk cell))
				{
					unparsed++;
					continue;
				}
				if (columnIndex < 0)
				{
					columnIndex = cell.X;
				}
				else if (columnIndex != cell.X)
				{
					// The <Column> grouping and the cell's own X disagree: one of the two is wrong,
					// and the reader will not pick one.
					columnMismatches++;
				}
				chunks.Add(cell);
			}
		}

		int gridColumns = dimensionX is { } dx && chunkSizeX is { } cx && cx > 0 ? dx / cx : 0;
		int gridRows = dimensionZ is { } dz && chunkSizeZ is { } cz && cz > 0 ? dz / cz : 0;
		int outOfGrid = gridColumns > 0 && gridRows > 0
			? chunks.Count(cell => cell.X < 0 || cell.Y < 0 || cell.X >= gridColumns || cell.Y >= gridRows)
			: 0;

		return new EditorLevel(
			path,
			fileVersion,
			dimensionX,
			dimensionZ,
			chunkSizeX,
			chunkSizeZ,
			chunks,
			columns,
			chunks.Distinct().Count(),
			unparsed,
			outOfGrid,
			columnMismatches);
	}

	/// <summary>
	/// Finds one island's <c>.a7me</c>. The shipped pointer is <c>MapSource/SourceMap</c> in the
	/// island's <c>.a7minfo</c>; the same-stem sibling of the <c>.a7m</c> is used only when the
	/// pointer is absent or names a path the index does not hold, and <see cref="EditorLevelCheck.Via"/>
	/// says which one was used and why.
	/// </summary>
	public static EditorLevelCheck Check(GameProfile profile, IGameDataSource source, string bundlePath)
	{
		string infoPath = Sibling(bundlePath, ".a7minfo");
		string? pointer = null;
		string? pointerError = null;
		try
		{
			pointer = IslandCatalog.EditorMapPath(source, profile, infoPath);
		}
		catch (IOException exception)
		{
			pointerError = exception.Message;
		}

		string sibling = Sibling(bundlePath, ".a7me");
		bool siblingResolves = source.TryFind(sibling, out _);
		string? path;
		string via;
		if (pointer is { } named && source.TryFind(named, out _))
		{
			path = named;
			via = "MapSource";
		}
		else if (siblingResolves)
		{
			path = sibling;
			via = pointerError != null
				? $"sibling; {infoPath} did not read ({pointerError})"
				: pointer is { } namedPointer
					? $"sibling; MapSource names {namedPointer}, which the index does not hold"
					: $"sibling; {infoPath} has no MapSource/SourceMap";
		}
		else
		{
			path = null;
			via = pointer == null ? "absent" : $"absent; MapSource names {pointer}";
		}

		EditorLevel? level = null;
		string? error = null;
		if (path != null)
		{
			level = TryRead(source, path, out error);
		}
		return new EditorLevelCheck(bundlePath, infoPath, pointer, pointerError, sibling, siblingResolves, path, via, level, error);
	}

	/// <summary>
	/// Prints the island's <c>.a7me</c> accounting line, or the reason it is not there. Called once
	/// per island from <see cref="IslandSceneLoader.Load"/>, the same place the scene reader reports
	/// the island's map images, so the family is never silently skipped.
	///
	/// <para>The chunk list is reported but not consumed: the viewer builds every page the index
	/// holds, so which cells the editor enabled changes no render input. The line says so.</para>
	/// </summary>
	/// <param name="nodeSizeWsL0">Finest <c>Terrain/Levels/None/NodeSizeWS</c>, for the mesh page span.</param>
	public static void Report(
		GameProfile profile,
		IGameDataSource source,
		string bundlePath,
		IslandSceneHeader header,
		int? nodeSizeWsL0)
	{
		EditorLevelCheck check = Check(profile, source, bundlePath);
		if (check.Path == null)
		{
			Console.WriteLine(
				$"content  a7me  not shipped for this island ({check.Via}); the editor level definition is " +
				"editor tooling, and the retail executable does not read it");
			return;
		}
		if (check.Level == null)
		{
			Console.WriteLine($"NOT FOUND  a7me {check.Path} is not a readable <AnnoEditorLevel> document: {check.Error}");
			return;
		}

		EditorLevel level = check.Level;
		string dimensions = level.DimensionX is { } dimensionX && level.DimensionZ is { } dimensionZ
			? $"{dimensionX}x{dimensionZ} WS"
			: "NOT FOUND";
		// The editor level's extent is the island's extent. When the two shipped documents agree,
		// the line says which rd3d fields it was checked against; when they disagree, ExtentFindings
		// below prints both values and neither is preferred.
		float? unit = header.UnitScale;
		float? gridWorldX = header.GridWidth is { } gridWidth && unit is { } scaleX ? gridWidth * scaleX : null;
		float? gridWorldZ = header.GridHeight is { } gridHeight && unit is { } scaleZ ? gridHeight * scaleZ : null;
		string extent = level.DimensionX is { } editorX && level.DimensionZ is { } editorZ
			&& gridWorldX is { } worldX && gridWorldZ is { } worldZ
			&& MathF.Abs(editorX - worldX) <= ExtentTolerance
			&& MathF.Abs(editorZ - worldZ) <= ExtentTolerance
				? $" = rd3d GridWidth*UnitScale {WorldText(worldX)}x{WorldText(worldZ)}"
				: "";
		string chunkSize = level.ChunkSizeX is { } sizeX && level.ChunkSizeZ is { } sizeZ
			? sizeX == sizeZ ? $"{sizeX} WS" : $"{sizeX}x{sizeZ} WS"
			: "NOT FOUND";
		string grid = level.GridColumns > 0 && level.GridRows > 0
			? $"{level.GridColumns}x{level.GridRows}"
			: "NOT FOUND";
		string listed = level.ListsFullGrid
			? $"{level.DistinctChunkCount} listed, full grid"
			: $"{level.DistinctChunkCount} of {level.GridColumns * level.GridRows} cell(s) listed";
		string meshSpan = header.NodesPerMeshCluster is { } cluster && nodeSizeWsL0 is { } nodeSize && cluster > 0 && nodeSize > 0
			? $"{IntText(cluster * nodeSize)} WS"
			: "NOT FOUND";
		string pageSpan = header.PageSize is { } pageSize && header.UnitScale is { } unitScale && pageSize > 0 && unitScale > 0f
			? WorldText(pageSize * unitScale) + " WS"
			: "NOT FOUND";

		Console.WriteLine(
			$"content  a7me  FileVersion {IntText(level.FileVersion)}  Dimensions {dimensions}{extent}  " +
			$"ChunkSize {chunkSize}  chunks {grid} ({listed}; the list is not consumed)  " +
			$"mesh page {meshSpan}, page span {pageSpan}  via {check.Via}  {check.Path}");

		foreach (string finding in ExtentFindings(level, header))
		{
			Console.WriteLine(finding);
		}
		foreach (string finding in StructureFindings(level))
		{
			Console.WriteLine(finding);
		}
	}

	/// <summary>
	/// The editor level's extent against the <c>rd3d</c> header's. When the two shipped documents
	/// disagree both values are printed and neither is preferred.
	/// </summary>
	public static IReadOnlyList<string> ExtentFindings(EditorLevel level, IslandSceneHeader header)
	{
		List<string> findings = new();
		float? gridWorldX = header.GridWidth is { } gridWidth && header.UnitScale is { } scaleX ? gridWidth * scaleX : null;
		float? gridWorldZ = header.GridHeight is { } gridHeight && header.UnitScale is { } scaleZ ? gridHeight * scaleZ : null;
		if (level.DimensionX is { } editorX && gridWorldX is { } worldX && MathF.Abs(editorX - worldX) > ExtentTolerance)
		{
			findings.Add(
				$"NOT FOUND  a7me Dimensions X {editorX} WS but rd3d GridWidth*UnitScale = {WorldText(worldX)} WS " +
				$"(Terrain/GridWidth {header.GridWidth}, Terrain/UnitScale {WorldText(header.UnitScale ?? 0f)}); neither value is preferred");
		}
		if (level.DimensionZ is { } editorZ && gridWorldZ is { } worldZ && MathF.Abs(editorZ - worldZ) > ExtentTolerance)
		{
			findings.Add(
				$"NOT FOUND  a7me Dimensions Z {editorZ} WS but rd3d GridHeight*UnitScale = {WorldText(worldZ)} WS " +
				$"(Terrain/GridHeight {header.GridHeight}, Terrain/UnitScale {WorldText(header.UnitScale ?? 0f)}); neither value is preferred");
		}
		return findings;
	}

	/// <summary>
	/// Facts about the document itself: a cell the declared grid cannot hold, a duplicate, a
	/// <c>&lt;Column&gt;</c> whose index disagrees with its own cells, or a cell that does not read as
	/// <c>XxY</c>. Each is checked against the document's own <c>Dimensions</c>/<c>ChunkSize</c>.
	/// </summary>
	public static IReadOnlyList<string> StructureFindings(EditorLevel level)
	{
		List<string> findings = new();
		if (level.OutOfGridChunks > 0)
		{
			string cells = string.Join(", ", level.Chunks
				.Where(cell => cell.X < 0 || cell.Y < 0 || cell.X >= level.GridColumns || cell.Y >= level.GridRows)
				.Take(8)
				.Select(cell => $"{cell.X}x{cell.Y}"));
			findings.Add(
				$"NOT FOUND  a7me chunk cell(s) outside the {level.GridColumns}x{level.GridRows} grid of " +
				$"{IntText(level.DimensionX)}x{IntText(level.DimensionZ)} WS / ChunkSize {IntText(level.ChunkSizeX)}: " +
				$"{level.OutOfGridChunks} ({cells})");
		}
		if (level.ColumnIndexMismatches > 0)
		{
			findings.Add(
				$"NOT FOUND  a7me {level.ColumnIndexMismatches} <Chunk> cell(s) whose X disagrees with their <Column> index; " +
				"the reader keeps each cell's own XxY and prefers neither");
		}
		if (level.UnparsedChunks > 0)
		{
			findings.Add($"NOT FOUND  a7me {level.UnparsedChunks} <Chunk> cell(s) do not read as XxY");
		}
		if (level.DistinctChunkCount != level.Chunks.Count)
		{
			findings.Add(
				$"NOT FOUND  a7me lists {level.Chunks.Count} chunk cell(s) but only {level.DistinctChunkCount} are distinct");
		}
		return findings;
	}

	/// <summary>
	/// The same-stem sibling of an island document with another extension: <c>…/x.a7m</c> →
	/// <c>…/x.a7me</c>. Not a name guess — the shipped <c>.a7minfo</c> names the a7me, and the
	/// sibling is the rule <see cref="IslandCatalog"/> already uses for the container itself.
	/// </summary>
	private static string Sibling(string path, string extension)
	{
		int at = path.LastIndexOf('.');
		int slash = path.LastIndexOf('/');
		return at <= slash ? path + extension : path[..at] + extension;
	}

	/// <summary>
	/// The document is XML text. The shipped files are UTF-8 without a BOM; a UTF-16 BOM is honoured
	/// so a re-encoded file reads instead of failing as "not XML".
	/// </summary>
	private static string Decode(byte[] bytes)
	{
		if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
		{
			return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
		}
		if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
		{
			return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
		}
		return Encoding.UTF8.GetString(bytes);
	}

	private static int? Int(XElement? element)
	{
		return element != null && int.TryParse(element.Value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
			? value
			: null;
	}

	/// <summary>Parses <c>XxY</c> (the shipped form is lowercase, e.g. <c>0x1</c>).</summary>
	private static bool TryParseChunk(string text, out EditorLevelChunk cell)
	{
		cell = default;
		string[] parts = text.Trim().Split('x', 'X');
		if (parts.Length != 2
			|| !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int x)
			|| !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int y))
		{
			return false;
		}
		cell = new EditorLevelChunk(x, y);
		return true;
	}

	internal static string IntText(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "NOT FOUND";

	internal static string WorldText(float value) => value.ToString("0.####", CultureInfo.InvariantCulture);
}
