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
	/// <summary>Prints the page placement, node-tile coverage, emitted levels and ground-object lines; records uncovered tiles.</summary>
	private static void ReportPlacementAndCoverage(TerrainBuildState s)
	{
		Console.WriteLine($"placement  {s.pagesAtOrigin}/{s.pagesUsed} page(s) start inside their (x,y) band  ->  vertex x/z are island-grid coordinates, no page offset added");
		int emptyChunkBounds = s.nodeCellsX * s.nodeCellsZ - s.occupied.Count;
		Console.WriteLine($"lod coverage bounds  {s.nodeCellsX * s.nodeCellsZ} node tile(s): {s.occupied.Count - s.coarseCells.Count} touched by level {s.finestLevel} chunk bounds, {s.coarseCells.Count} by coarser chunk bounds ({s.coarsePages.Count} page(s)), {emptyChunkBounds} with no selected chunk bounds");
		Console.WriteLine($"lod mosaic  a node tile is drawn at the finest level that ships a chunk over it; a coarser chunk is clipped to the tiles no finer level covers (engine: CreateTerrainQuadNode 0x141de21d0 collects a coarse node only where its finer children have no mesh)");
		if (emptyChunkBounds > 0)
		{
			// Defer the water-vs-ground verdict to Build, where the island's height field exists:
			// this method only has the mesh pages.
			for (int cz = 0; cz < s.nodeCellsZ; cz++)
			{
				for (int cx = 0; cx < s.nodeCellsX; cx++)
				{
					if (s.occupied.Contains((cx, cz)))
					{
						continue;
					}
					// Node-tile units, the same nodeSpan the occupied set is indexed with (cellX0/cellX1 above);
					// finestSpan is the page span and put most centres outside the island.
					s.mesh.UncoveredTileCentres.Add(((cx + 0.5f) * s.nodeSpan, (cz + 0.5f) * s.nodeSpan));
				}
			}
			// What the remaining tiles are, in the data: a tile is covered when a chunk at that level
			// has vertices over it (every level decoded into RawChunks). A level that covers a tile
			// whose chunk was skipped was a duplicate page, not a missing surface.
			int TileX(float x) => Math.Clamp((int)MathF.Floor(x / s.nodeSpan), 0, s.nodeCellsX - 1);
			int TileZ(float z) => Math.Clamp((int)MathF.Floor(z / s.nodeSpan), 0, s.nodeCellsZ - 1);
			bool[] shipped = new bool[s.nodeCellsX * s.nodeCellsZ];
			foreach (RawTerrainChunk chunk in s.mesh.RawChunks)
			{
				for (int cz = TileZ(chunk.MinZ); cz <= TileZ(chunk.MaxZ - 1e-4f); cz++)
				{
					for (int cx = TileX(chunk.MinX); cx <= TileX(chunk.MaxX - 1e-4f); cx++)
					{
						shipped[cz * s.nodeCellsX + cx] = true;
					}
				}
			}
			int outsideMesh = 0;
			foreach ((float x, float z) in s.mesh.UncoveredTileCentres)
			{
				if (!shipped[TileZ(z) * s.nodeCellsX + TileX(x)])
				{
					outsideMesh++;
				}
			}
			Console.WriteLine($"lod coverage data  of those {emptyChunkBounds} tile(s), {outsideMesh} lie outside the bounds of every shipped chunk at every level ({string.Join(", ", s.mesh.RawChunks.GroupBy(c => c.Level).OrderBy(g => g.Key).Select(g => $"L{g.Key}:{g.Count()}"))}); the rest are inside a chunk whose surface was not drawn");
		}
		Console.WriteLine($"lod levels emitted {s.emittedLevels.Count}: {string.Join(", ", s.emittedLevels.OrderBy(x => x))}");
		Console.WriteLine($"groundobjects  {s.groundObjectCount:N0} instance(s) over {s.groundObjectFiles.Count} distinct file(s) ids [{string.Join(", ", s.groundObjectIds.Order())}] raw positions {s.groundPositionBytes:N0} B / rotations {s.groundRotationBytes:N0} B / coverages {s.groundCoverageBytes:N0} B in the .tmc pages: {string.Join(", ", s.groundObjectFiles.OrderBy(x => x))}");
	}

	/// <summary>
	/// Drops incomplete triples. Skirts are kept: the merged mesh now mixes levels (a coarse chunk
	/// fills the tiles a finer level left empty), so a fine chunk's boundary is a real LOD crack and
	/// its shipped skirt is the wall that closes it. That is what the engine does with shipped meshes
	/// anyway — it uploads the page's single index buffer, skirts included, and never clips them
	/// (0x141ddf4c0 uploads verbatim, 0x141de4da0 always takes IB A, AGENT-SKIRT §3.1). The shipped
	/// data keeps the skirt edges that face open water below sea level at every level (§3.3), so	/// drawing them cannot put a wall in the air.
	/// </summary>
	private static void DropIncompleteAndSkirtTriangles(TerrainBuildState s)
	{
		// Drop incomplete triangles: only whole triples are drawn.
		int triangleCount = s.indices.Count / 3;
		s.indices.RemoveRange(triangleCount * 3, s.indices.Count - triangleCount * 3);

		int skirtTriangles = 0;
		for (int i = 0; i + 2 < s.indices.Count; i += 3)
		{
			if (s.skirts[(int)s.indices[i]] || s.skirts[(int)s.indices[i + 1]] || s.skirts[(int)s.indices[i + 2]])
			{
				skirtTriangles++;
			}
		}
		Console.WriteLine(
			$"skirt   {skirtTriangles:N0} shipped skirt triangle(s) kept over level(s) {string.Join(", ", s.emittedLevels.OrderBy(x => x))}: " +
			"they close the crack where a coarse chunk meets a finer one (AGENT-SKIRT §3.1: the engine always draws the with-skirt index buffer)");
	}

	/// <summary>Copies the build state's streams and counters onto the mesh, then frames and partitions it.</summary>
	private static void FinishMesh(TerrainBuildState s, float terrainCacheFactor)
	{
		s.mesh.Vertices = s.vertices.ToArray();
		s.mesh.Indices = s.indices.ToArray();
		s.mesh.Min = s.min;
		s.mesh.Max = s.max;
		s.mesh.Level = s.finestLevel;
		s.mesh.PageCount = s.pagesUsed;
		s.mesh.ChunkCount = s.vertices.Count == 0 ? 0 : s.mesh.Pages.Sum(p => p.Chunks);
		s.mesh.SourceVertices = s.sourceVertices;
		s.mesh.SourceIndices = s.sourceIndices;
		s.mesh.CoarseCellCount = s.coarseCells.Count;
		s.mesh.CoarsePageCount = s.coarsePages.Count;
		s.mesh.StreamCacheFactor = terrainCacheFactor;
		SetFraming(s.mesh, s.header);
		Partition(s.mesh, s.mesh.FinestPageSpan);
	}
}
