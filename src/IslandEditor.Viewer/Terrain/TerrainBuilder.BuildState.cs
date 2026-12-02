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
public static partial class TerrainBuilder
{
	/// <summary>
	/// The mesh-page build state Build's steps share: the finest-level tile grid, the growing vertex
	/// streams and the counters the report lines print. Field names are the former Build locals.
	/// </summary>
	private sealed class TerrainBuildState
	{
		public required TerrainMesh mesh;
		public required TerrainHeader header;
		public required int finestLevel;
		public required int lastLevel;
		public required float finestSpan;
		public required int cellsX;
		public required int cellsZ;
		public required int nodeCellsX;
		public required int nodeCellsZ;
		public required float nodeSpan;
		public required float atlasWorldX;
		public required float atlasWorldZ;
		public required List<TerrainVertex> vertices;
		public required List<Vector3> normals;
		public required List<bool> skirts;
		public required List<uint> indices;
		public required HashSet<(int X, int Z)> occupied;
		public required HashSet<(int X, int Z)> coarseCells;
		public required HashSet<string> coarsePages;
		public required HashSet<int> emittedLevels;
		public required Vector3 min;
		public required Vector3 max;
		public required int pagesAtOrigin;
		public required int pagesUsed;
		public required long sourceVertices;
		public required long sourceIndices;
		public required long groundObjectCount;
		public required long groundPositionBytes;
		public required long groundRotationBytes;
		public required long groundCoverageBytes;
		public required HashSet<string> groundObjectFiles;
		public required HashSet<int?> groundObjectIds;
		public required List<string> emptyPages;
		/// <summary>Per-level chunk tallies for the <c>lod level N</c> line: what was drawn and what was skipped.</summary>
		public required Dictionary<int, ChunkTally> levelTallies;

		// --- Per-page vertex resolution (the mesh page loop resolves its own height field) ---
		// Set by Build after the height sources and materials have loaded, before the mesh pages are
		// decoded. Nullable fields because they are assigned in that order, not at construction.
		public TerrainHeightPages? heightPages;
		public PropTerrainHeightField? heightField;
		public TerrainNormalField? normals3d;
		public TerrainMaterialColors? materials;
		/// <summary>One flag per built vertex: true once a page pass assigned its Y, normal and colour.</summary>
		public readonly List<bool> resolved = new();
		/// <summary>Vertices whose Y came from a .ctt page (terrain.fxh:733-745, the node height page).</summary>
		public int fromPage;
		/// <summary>Vertices whose Y came from rd3d Terrain/CoarseHeightMap (no page covered the point).</summary>
		public int fromCoarse;
		/// <summary>Vertices that kept the stored .tmc Y (neither source covered the point).</summary>
		public int kept;
		public int pageNormalVertices;
		public int coarseNormalVertices;
		public int materialVertices;
		/// <summary>Lowered by the shipped skirt offset, from the chosen finest mesh level (terrain.fxh:752-755).</summary>
		public float skirtDrop;
	}

	/// <summary>What one level contributed to the merged mesh, and why its other chunks were skipped.</summary>
	private sealed class ChunkTally
	{
		public int Drawn;
		public int SkippedCovered;
		public int FilledTiles;
		public int Triangles;
		public int ClippedTriangles;
	}

	/// <summary>Per-page chunk counters for <see cref="DecodePage"/>.</summary>
	private sealed class PageTally
	{
		public int pageVertices;
		public int pageIndices;
		public int pageChunks;
		public int chunkNodes;
		public int chunkNodesWithAttributes;
		public int chunkNodesWithBytes;
		public int pageMinX = int.MaxValue;
		public int pageMinZ = int.MaxValue;
	}

	/// <summary>Derives the finest-level tile grid, copies the header onto the mesh and starts the build state.</summary>
	private static TerrainBuildState PlanLevelGrid(TerrainMesh mesh, TerrainHeader header, int finestLevel, TerrainLevel finestInfo, int? requestedLevel)
	{
		// CreateTerrainQuadNode (sub_141de21d0) takes the island's MaxMeshLevel (+0xdc) next to the floor; INFERRED: it is the
		// coarsest level the quad tree builds, so levels past it are not drawn.
		int lastLevel = requestedLevel ?? (header.MaxMeshLevel >= 0 ? Math.Min(header.Levels.Max(l => l.Index), header.MaxMeshLevel) : header.Levels.Max(l => l.Index));
		float finestSpan = header.PageWorld(finestLevel);
		int cellsX = Math.Max(1, (finestInfo.LevelSizeX + header.NodesPerMeshCluster - 1) / header.NodesPerMeshCluster);
		int cellsZ = Math.Max(1, (finestInfo.LevelSizeZ + header.NodesPerMeshCluster - 1) / header.NodesPerMeshCluster);
		int nodeCellsX = Math.Max(1, finestInfo.LevelSizeX);
		int nodeCellsZ = Math.Max(1, finestInfo.LevelSizeZ);
		float nodeSpan = finestInfo.NodeSizeWS;
		float atlasWorldX = cellsX * finestSpan;
		float atlasWorldZ = cellsZ * finestSpan;
		Console.WriteLine($"lod      finest level {finestLevel}  grid {finestInfo.LevelSizeX}x{finestInfo.LevelSizeZ}  node {finestInfo.NodeSizeWS} WS  page span {finestSpan} WS  node tiles {nodeCellsX}x{nodeCellsZ}  page tiles {cellsX}x{cellsZ}  atlas world {atlasWorldX}x{atlasWorldZ}");

		mesh.FinestLevel = finestLevel;
		mesh.FinestPageSpan = finestSpan;
		mesh.CellsX = cellsX;
		mesh.CellsZ = cellsZ;
		mesh.AtlasWorldX = atlasWorldX;
		mesh.AtlasWorldZ = atlasWorldZ;
		mesh.TintPageSize = header.TintPageSize;
		mesh.NodeSize = header.NodeSize;
		mesh.PageSize = header.PageSize;
		mesh.NodesPerMeshCluster = header.NodesPerMeshCluster;
		mesh.UnitScale = header.UnitScale;
		mesh.MinMeshLevel = header.MinMeshLevel;
		mesh.UsingSplitImageHeightMaps = header.UsingSplitImageHeightMaps;
		mesh.MissingHeaderFields = header.MissingFields.ToArray();
		mesh.GridWorldX = header.GridWidth * header.UnitScale;
		mesh.GridWorldZ = header.GridHeight * header.UnitScale;
		foreach (TerrainLevel level in header.Levels)
		{
			mesh.PageSpanByLevel[level.Index] = header.PageWorld(level.Index);
			mesh.TintSpanByLevel[level.Index] = header.TintPageWorld(level.Index);
			mesh.NodeSpanByLevel[level.Index] = level.NodeSizeWS;
			if (level.MinY != null)
			{
				mesh.NodeHeightsByLevel[level.Index] = level;
			}
		}
		mesh.NodeHeightStatus = header.HeightArrayStatus;

		List<TerrainVertex> vertices = new();
		List<Vector3> normals = new();
		List<bool> skirts = new();
		List<uint> indices = new();
		HashSet<(int X, int Z)> occupied = [];
		HashSet<(int X, int Z)> coarseCells = [];
		HashSet<string> coarsePages = [];
		HashSet<int> emittedLevels = [];
		Vector3 min = new(float.MaxValue);
		Vector3 max = new(float.MinValue);
		int pagesAtOrigin = 0;
		int pagesUsed = 0;
		long sourceVertices = 0;
		long sourceIndices = 0;
		// Ground objects are the .tmc page's per-cluster vegetation/decoration instances
		// (Meshes/map/None/GroundObjects/None). The viewer does not draw them yet; count them so the
		// grass/vegetation gap is a measured number, not a guess.
		long groundObjectCount = 0;
		long groundPositionBytes = 0;
		long groundRotationBytes = 0;
		long groundCoverageBytes = 0;
		HashSet<string> groundObjectFiles = new(StringComparer.OrdinalIgnoreCase);
		HashSet<int?> groundObjectIds = new();
		Dictionary<int, ChunkTally> levelTallies = new();

		List<string> emptyPages = new();
		return new TerrainBuildState
		{
			mesh = mesh, header = header, finestLevel = finestLevel, lastLevel = lastLevel, finestSpan = finestSpan,
			cellsX = cellsX, cellsZ = cellsZ, nodeCellsX = nodeCellsX, nodeCellsZ = nodeCellsZ, nodeSpan = nodeSpan,
			atlasWorldX = atlasWorldX, atlasWorldZ = atlasWorldZ,
			vertices = vertices, normals = normals, skirts = skirts, indices = indices,
			occupied = occupied, coarseCells = coarseCells, coarsePages = coarsePages, emittedLevels = emittedLevels,
			min = min, max = max, pagesAtOrigin = pagesAtOrigin, pagesUsed = pagesUsed,
			sourceVertices = sourceVertices, sourceIndices = sourceIndices,
			groundObjectCount = groundObjectCount, groundPositionBytes = groundPositionBytes,
			groundRotationBytes = groundRotationBytes, groundCoverageBytes = groundCoverageBytes,
			groundObjectFiles = groundObjectFiles, groundObjectIds = groundObjectIds, emptyPages = emptyPages,
			levelTallies = levelTallies,
		};
	}
}
