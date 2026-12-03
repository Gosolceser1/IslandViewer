using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using System.Runtime.InteropServices;
using IslandEditor.Core.Common;
using IslandEditor.Core.Rendering;
using IslandEditor.Core.Data;
using IslandEditor.Core.Games;
using IslandEditor.Core.Terrain;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;
using IslandEditor.Sequence;
// Core.Terrain also declares a MeshPage; the terrain chunk-mesh page used here is the Sequence reader.
using MeshPage = IslandEditor.Sequence.MeshPage;

namespace IslandEditor.Viewer;

/// <summary>One terrain LOD: the shipped per-level grid and the world size of one node.</summary>
public sealed record TerrainLevel(int Index, int LevelSizeX, int LevelSizeZ, int NodeSizeWS, bool HasMesh)
{
	/// <summary>
	/// Per-node height bounds from <c>Terrain/Levels/None/MinYArray|MaxYArray</c> (<c>width</c>, <c>height</c>,
	/// <c>map</c> of int16 world units, row-major), or null when the level ships no array. The engine's node
	/// bounds use the same rules: MinY = trunc(min) (0x141dd9c60 141dd9df6 CVTTSS2SI), MaxY = ceilf(max)
	/// (141dd9e04 CALL 0x14499c1dc); matched against CoarseHeightMap on 372,736 nodes
	/// (docs/anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md).
	/// </summary>
	public short[]? MinY { get; init; }

	public short[]? MaxY { get; init; }

	public int HeightArrayWidth { get; init; }

	public int HeightArrayHeight { get; init; }
}

/// <summary>
/// The rd3d terrain header, read from the island's own <c>rd3d.data</c>. Nothing here is a
/// constant: the page span, the world placement and the height scale all come from these fields.
///
/// <c>Terrain/Levels/None[i]</c> is LOD <c>i</c>: <c>LevelSizeX/Z</c> nodes across, each node
/// <c>NodeSizeWS</c> world units wide, and <c>HasMeshArray</c> tells which nodes carry a mesh.
/// A mesh page groups <c>NodesPerMeshCluster</c> of those nodes, so its world span is
/// <c>NodesPerMeshCluster * NodeSizeWS</c> and page <c>(x,y)</c> starts at
/// <c>(x,y) * span</c>. The vertex <c>x/z</c> are island-grid coordinates, so no page offset is
/// added; the page coordinate is used to choose the LOD and to validate the span.
/// </summary>
public sealed class TerrainHeader
{
	public int GridWidth;
	public int GridHeight;
	public int NodeSize;
	public int PageSize;
	public int NodesPerMeshCluster;
	public float UnitScale;
	public int MinMeshLevel;

	/// <summary>
	/// <c>Terrain/MaxMeshLevel</c> (island +0xdc); absent on shipped islands, so the reader's default applies
	/// (<c>sub_141c72510</c>: <c>mov r9d, 8</c> at 0x141c72b70, read from the exe). -1 when neither is readable.
	/// </summary>
	public int MaxMeshLevel = -1;

	/// <summary><c>Terrain/UsingSplitImageHeightMaps</c> (island +0xe4); with the top Terrain tier it lowers the mesh floor to 0.</summary>
	public bool UsingSplitImageHeightMaps;

	/// <summary>
	/// <c>Terrain/Flags</c> (island +0xf0). Its low nibble gates the engine's second terrain draw with the mirrored
	/// (CW) state block slot 1 in DrawTerrainNode <c>sub_141de4da0</c>: pass 0 draws chunks whose flip bits are 00/11,
	/// pass 1 those with 01/10. Null when the island carries no tag.
	/// </summary>
	public uint? Flags;
	public int TintPageSize;
	/// <summary>
	/// Shipped <c>Terrain/HeightPageBorderTexels</c> — how many extra texels a <c>.ctt</c> height page
	/// stores outside its own footprint (8 on <c>moderate_3rdparty06_01</c>, which makes the finest
	/// stored grid 512 + 2·8 = 528 square). The shipped normal pass needs them: it fetches
	/// <c>coord + int2(1,0)</c> / <c>coord + int2(0,1)</c> (<c>terrain_compress.fx:298-299</c>) and its
	/// destination is <c>(width − 2·border) × (height − 2·border)</c> (<c>FUN_141dd4610</c> lines
	/// 4995-4996 in <c>Testings Anno 1800/RD3D-TERRAIN-DECOMPILED.txt</c>).
	/// </summary>
	public int HeightPageBorderTexels;
	public List<TerrainLevel> Levels = [];

	/// <summary>
	/// Fields this island's <c>rd3d.data</c> does not carry, so the value above is the reader's
	/// substitute and not the document's. Empty on a complete document. Reported once by the builder
	/// as a <c>RenderOmission</c>; a missing grid is not a zero-size island.
	/// </summary>
	public List<string> MissingFields = [];

	/// <summary>
	/// <c>Terrain/Version</c>. The engine's read arm fails the island unless it is exactly this value
	/// (<c>0x141dd6f79 cmp r14d, 2</c> / <c>jne 0x141dd7c2b</c>, docs/anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md section 1).
	/// </summary>
	internal const int RequiredVersion = 2;

	/// <summary>"This node stored no bounds" in <c>MinY</c>/<c>MaxY</c> (<c>0x141ddeb25 mov r12d, 0xfffffc19</c>), never a height.</summary>
	internal const short NoBoundsMarker = -999;

	public int Version;


	internal static int CountNoBoundsMarkers(short[] values) => values.Count(value => value == NoBoundsMarker);

	public float PageWorld(int level)
	{
		TerrainLevel? entry = Levels.FirstOrDefault(l => l.Index == level);
		return entry == null ? 0f : NodesPerMeshCluster * entry.NodeSizeWS;
	}

	/// <summary>
	/// World span of one height/tint page at <paramref name="level"/>:
	/// <c>PageSize · 2^level · UnitScale</c>. The shipped <c>Terrain/TintMapLevels/Flags</c> and
	/// <c>Terrain/AllNormalMapLevels/Flags</c> bitmaps declare exactly
	/// <c>GridWidth / (PageSize · 2^level)</c> cells per axis, on every one of the 301 installed
	/// islands (<c>SequenceCore --island-audit</c>, <c>heightGridOk</c> / <c>tintGridOk</c>), and the
	/// DDS a tint page names is <c>TintPageSize</c> px square. So this — not
	/// <see cref="PageWorld"/> — is the grid tint and height pages live on.
	/// </summary>
	public float TintPageWorld(int level)
	{
		if (PageSize <= 0 || UnitScale <= 0f || level < 0 || level > 30)
		{
			return 0f;
		}
		long cells = (long)PageSize << level;
		return (float)cells * UnitScale;
	}

	/// <summary>
	/// World size of one <c>.ctt</c> height-page texel at <paramref name="level"/>:
	/// <c>TintPageWorld(level) / PageSize = 2^level · UnitScale</c>. A height page stores
	/// <c>PageSize</c> of these texels across its own footprint plus
	/// <see cref="HeightPageBorderTexels"/> on each side, so its finest stored grid is
	/// <c>PageSize + 2 · HeightPageBorderTexels</c> samples square.
	/// </summary>
	public float HeightPageTexelWorld(int level)
	{
		if (UnitScale <= 0f || level < 0 || level > 30)
		{
			return 0f;
		}
		long cells = (long)1 << level;
		return (float)cells * UnitScale;
	}

	public static TerrainHeader Read(FileDbDocument rd3d, string document)
	{
		List<string> missing = [];
		TerrainHeader header = new()
		{
			Version = Int(rd3d, "Terrain/Version", document, missing),
			GridWidth = Int(rd3d, "Terrain/GridWidth", document, missing),
			GridHeight = Int(rd3d, "Terrain/GridHeight", document, missing),
			NodeSize = Int(rd3d, "Terrain/NodeSize", document, missing),
			PageSize = Int(rd3d, "Terrain/PageSize", document, missing),
			NodesPerMeshCluster = Int(rd3d, "Terrain/NodesPerMeshCluster", document, missing),
			UnitScale = Single(rd3d, "Terrain/UnitScale", document, missing),
			MinMeshLevel = Int(rd3d, "Terrain/MinMeshLevel", document, missing),
			TintPageSize = Int(rd3d, "Terrain/TintPageSize", document, missing),
			HeightPageBorderTexels = Int(rd3d, "Terrain/HeightPageBorderTexels", document, missing),
		};
		byte[] maxMesh = Content(rd3d, "Terrain/MaxMeshLevel");
		header.MaxMeshLevel = maxMesh.Length == 4
			? BinaryPrimitives.ReadInt32LittleEndian(maxMesh)
			: (int)(IslandEditor.Core.Games.EngineConstant.Immediate(0x141c72b70, "41B9", 4, "TerrainMaxMeshLevelDefault") ?? -1);
		header.UsingSplitImageHeightMaps = Content(rd3d, "Terrain/UsingSplitImageHeightMaps") is { Length: >= 1 } split && split[0] != 0;
		header.Flags = Content(rd3d, "Terrain/Flags") is { Length: >= 4 } flags ? BitConverter.ToUInt32(flags, 0) : null;
		header.MissingFields = missing;

		// The level array is a repeated tag: each Terrain/Levels/None node is one LOD.
		int level = 0;
		foreach (FileDbNode node in rd3d.Nodes())
		{
			if (!string.Equals(node.Path, "Terrain/Levels/None", StringComparison.Ordinal))
			{
				continue;
			}
			int sizeX = node.Attribute("LevelSizeX") is { } x ? ReadInt(x.Content) : 0;
			int sizeZ = node.Attribute("LevelSizeZ") is { } z ? ReadInt(z.Content) : 0;
			int nodeSizeWS = node.Attribute("NodeSizeWS") is { } n ? ReadInt(n.Content) : 0;
			header.Levels.Add(new TerrainLevel(level, sizeX, sizeZ, nodeSizeWS, false));
			level++;
		}

		// HasMeshArray is one bit per node, per level, in the same order.
		List<byte[]> bits = rd3d.Attributes("Terrain/Levels/None/HasMeshArray/bits").Select(a => a.Content.ToArray()).ToList();
		for (int i = 0; i < header.Levels.Count && i < bits.Count; i++)
		{
			bool any = bits[i].Any(value => value != 0);
			header.Levels[i] = header.Levels[i] with { HasMesh = any };
		}

		// MinYArray / MaxYArray: one node per level, in the same order as the level records.
		ReadHeightArrays(rd3d, header);
		return header;
	}

	private static void ReadHeightArrays(FileDbDocument rd3d, TerrainHeader header)
	{
		List<FileDbNode> mins = rd3d.Nodes().Where(n => string.Equals(n.Path, "Terrain/Levels/None/MinYArray", StringComparison.Ordinal)).ToList();
		List<FileDbNode> maxs = rd3d.Nodes().Where(n => string.Equals(n.Path, "Terrain/Levels/None/MaxYArray", StringComparison.Ordinal)).ToList();
		if (mins.Count != header.Levels.Count || maxs.Count != header.Levels.Count)
		{
			header.HeightArrayStatus = $"NOT FOUND per-level MinYArray/MaxYArray: {mins.Count}/{maxs.Count} array(s) for {header.Levels.Count} level(s)";
			return;
		}
		List<string> withoutBounds = [];
		for (int i = 0; i < header.Levels.Count; i++)
		{
			short[]? min = HeightArray(mins[i], out int w, out int h);
			short[]? max = HeightArray(maxs[i], out int w2, out int h2);
			if (min == null || max == null || w != w2 || h != h2)
			{
				header.HeightArrayStatus = $"NOT FOUND level {i} MinYArray/MaxYArray: unreadable or mismatched ({w}x{h} vs {w2}x{h2})";
				return;
			}
			// The engine replaces a marked node from its BoxMin/BoxMax, which these arrays do not carry;
			// such a level is left without shipped bounds rather than reading -999 as a height.
			int marked = CountNoBoundsMarkers(min) + CountNoBoundsMarkers(max);
			if (marked > 0)
			{
				withoutBounds.Add($"level {i}: {marked} value(s) of {NoBoundsMarker}");
				continue;
			}
			header.Levels[i] = header.Levels[i] with { MinY = min, MaxY = max, HeightArrayWidth = w, HeightArrayHeight = h };
		}
		header.HeightArrayStatus = withoutBounds.Count == 0
			? $"read: {header.Levels.Count} level(s) of Terrain/Levels/None/MinYArray|MaxYArray"
			: $"NOT FOUND node bounds marked as absent ({string.Join("; ", withoutBounds)})";
	}

	private static short[]? HeightArray(FileDbNode node, out int width, out int height)
	{
		width = node.Attribute("width") is { } w ? ReadInt(w.Content) : 0;
		height = node.Attribute("height") is { } h ? ReadInt(h.Content) : 0;
		if (width <= 0 || height <= 0 || node.Attribute("map") is not { } map || map.Content.Length < width * height * 2)
		{
			return null;
		}
		short[] values = new short[width * height];
		System.Runtime.InteropServices.MemoryMarshal.Cast<byte, short>(map.Content[..(width * height * 2)]).CopyTo(values);
		return values;
	}

	/// <summary>Whether the per-level node height arrays were read, and why not.</summary>
	public string HeightArrayStatus { get; private set; } = "not read";

	public int FinestPopulatedLevel()
	{
		foreach (TerrainLevel level in Levels.OrderBy(l => l.Index))
		{
			if (level.HasMesh && level.Index >= MinMeshLevel)
			{
				return level.Index;
			}
		}
		return Levels.Where(l => l.HasMesh).Select(l => l.Index).DefaultIfEmpty(-1).Min();
	}

	/// <summary>
	/// Cross-checks the reconstructed <c>.ctt</c> height against the island's own
	/// <c>Terrain/CoarseHeightMap</c> — two independent shipped height sources for the same surface.
	/// The coarse map is 2 texels per world unit and the pages are 32, so they cannot agree texel for
	/// texel, but a reconstruction that is right tracks the coarse field within its own smoothing; a
	/// large mean or a large maximum means the page reconstruction is inventing the surface, and every
	/// vertex Y, normal and prop height that depends on it is wrong.
	/// </summary>
	internal static void ReportHeightAgreement(TerrainHeightPages pages, PropTerrainHeightField field, TerrainHeader header)
	{
		float gridX = header.GridWidth * header.UnitScale;
		float gridZ = header.GridHeight * header.UnitScale;
		if (gridX <= 0f || gridZ <= 0f)
		{
			return;
		}
		const int Steps = 64;
		// One row per task: each sample may synthesize a page on first use (CPU csSynthesize), and the
		// sequential walk spent ~26 s on benchmark_island doing that one page at a time.
		var rows = new (int Samples, int Over1, double Sum, float Max, float X, float Z)[Steps + 1];
		Parallel.For(0, Steps + 1, j =>
		{
			float z = gridZ * j / Steps;
			var row = (Samples: 0, Over1: 0, Sum: 0.0, Max: 0f, X: 0f, Z: 0f);
			for (int i = 0; i <= Steps; i++)
			{
				float x = gridX * i / Steps;
				if (!pages.TryHeight(x, z, out float pageHeight) || !field.TrySample(x, z, out float coarseHeight))
				{
					continue;
				}
				float delta = MathF.Abs(pageHeight - coarseHeight);
				row.Samples++;
				row.Sum += delta;
				if (delta > 1f)
				{
					row.Over1++;
				}
				if (delta > row.Max)
				{
					row = (row.Samples, row.Over1, row.Sum, delta, x, z);
				}
			}
			rows[j] = row;
		});
		int samples = 0;
		int over1 = 0;
		double sum = 0;
		float max = 0f;
		float worstX = 0f;
		float worstZ = 0f;
		foreach (var row in rows)
		{
			samples += row.Samples;
			over1 += row.Over1;
			sum += row.Sum;
			if (row.Max > max)
			{
				max = row.Max;
				worstX = row.X;
				worstZ = row.Z;
			}
		}
		if (samples == 0)
		{
			Console.WriteLine("NOT FOUND  height cross-check: no point is covered by both a .ctt page and the CoarseHeightMap");
			return;
		}
		Console.WriteLine(
			$"height   .ctt page vs CoarseHeightMap: {samples:N0} sample(s)  mean |delta| {sum / samples:0.###} WS  max {max:0.###} WS at ({worstX:0.##}, {worstZ:0.##})  " +
			$"{over1:N0} over 1 WS ({(double)over1 / samples:P1})  -- both are shipped height data for the same surface");
	}

	private static byte[] Content(FileDbDocument document, string path)
	{
		return document.Attributes(path).Select(attribute => attribute.Content.ToArray()).FirstOrDefault() ?? [];
	}

	private static int Int(FileDbDocument document, string path, string source, List<string> missing)
	{
		byte[] bytes = Content(document, path);
		if (bytes.Length == 4)
		{
			int value = BinaryPrimitives.ReadInt32LittleEndian(bytes);
			ReaderTrace.Field(source, path, bytes, ReaderTrace.Number(value));
			return value;
		}
		ReaderTrace.Missing(source, path, "0");
		missing.Add(path);
		return 0;
	}

	private static int ReadInt(ReadOnlySpan<byte> bytes)
	{
		return bytes.Length == 4 ? BinaryPrimitives.ReadInt32LittleEndian(bytes) : 0;
	}

	private static float Single(FileDbDocument document, string path, string source, List<string> missing)
	{
		byte[] bytes = Content(document, path);
		if (bytes.Length == 4)
		{
			float value = BinaryPrimitives.ReadSingleLittleEndian(bytes);
			ReaderTrace.Field(source, path, bytes, ReaderTrace.Number(value));
			return value;
		}
		ReaderTrace.Missing(source, path, "0");
		missing.Add(path);
		return 0f;
	}
}
