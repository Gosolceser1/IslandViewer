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
using IslandEditor.Core.Logging;
// Core.Terrain also declares a MeshPage; the terrain chunk-mesh page used here is the Sequence reader.
using MeshPage = IslandEditor.Sequence.MeshPage;

namespace IslandEditor.Viewer;
public static partial class TerrainBuilder
{
	/// <summary>
	/// Decodes the mesh pages level by level, finest first. Every level the island ships is read; a
	/// chunk is added to the merged mesh only where the finer levels left its node tiles empty (the
	/// engine's per-node selection, <c>CreateTerrainQuadNode 0x141de21d0</c>, AGENT-SKIRT §3.2), and
	/// a coarse chunk is clipped to those tiles so it never duplicates the finer surface.
	/// </summary>
	private static readonly bool FinestOnly = System.Environment.GetEnvironmentVariable("ISLAND_TERRAIN_FINEST_ONLY") == "1";

	private static void DecodeMeshLevels(TerrainBuildState s, GameIsland island, IGameDataSource source, GameProfile profile)
	{
		// The shipped skirt offset, from the island's own finest mesh level (terrain.fxh:752-755). One
		// value for every mesh page, so the per-page pass and the final pass apply the same drop.
		s.skirtDrop = MathF.Max((float)((1 << s.finestLevel) >> 6), 0.25f);
		for (int level = s.finestLevel; level <= s.lastLevel && level < s.header.Levels.Count; level++)
		{
			TerrainLevel? levelInfo = s.header.Levels.FirstOrDefault(l => l.Index == level);
			if (levelInfo == null || levelInfo.NodeSizeWS <= 0)
			{
				continue;
			}
			float pageSpan = s.header.PageWorld(level);
			float pageSpanNuggets = pageSpan / s.header.UnitScale;
			List<GameIslandPage> pages = island.Meshes.Where(p => p.Level == level).OrderBy(p => p.Y).ThenBy(p => p.X).ToList();
			foreach (GameIslandPage page in pages)
			{
				DecodePage(s, page, level, pageSpanNuggets, source, profile);
			}
			if (s.emptyPages.Count > 0)
			{
				// One line per level instead of one per page: the file is present and every chunk has
				// zero payload, so these are empty shipped pages, not lost ones.
				Console.WriteLine(
					$"RenderOmission  mesh pages: {s.emptyPages.Count} level-{level} page(s) are present but every chunk has zero payload " +
					$"(empty shipped pages, not lost ones): {string.Join(", ", s.emptyPages)}");
				s.emptyPages.Clear();
			}
			// Per-level trace: how many pages this island ships at the level, how many produced geometry,
			// and whether the rd3d HasMeshArray even claims meshes there. A level that ships a page but
			// emits nothing is the difference between "the island is coarse here" and "a page was not read".
			ChunkTally? tally = s.levelTallies.TryGetValue(level, out ChunkTally? counted) ? counted : null;
			// Trace: the decoded height range of this level's raw chunks (what the live terrain draws at this LOD). A coarse
			// level whose range differs from the finest one would move the seabed under the sea as the LOD changes.
			{
				float yLo = float.MaxValue, yHi = float.MinValue;
				int n = 0;
				foreach (RawTerrainChunk raw in s.mesh.RawChunks)
				{
					if (raw.Level != level)
					{
						continue;
					}
					n++;
					for (int v = 0; v + NuggetVertexCodec.Stride <= raw.Vertices.Length; v += NuggetVertexCodec.Stride)
					{
						float y = NuggetVertexCodec.Decode(raw.Vertices.AsSpan(v, NuggetVertexCodec.Stride), s.header.UnitScale).Position.Y;
						yLo = MathF.Min(yLo, y);
						yHi = MathF.Max(yHi, y);
					}
				}
				Console.WriteLine(n == 0 ? $"lod level {level}: raw chunk heights - no chunk" : $"lod level {level}: raw chunk heights {yLo:0.###}..{yHi:0.###} over {n} chunk(s)");
			}
			Console.WriteLine(
				$"lod level {level}: {pages.Count} page(s) shipped, {pages.Count(p => s.mesh.UsedPages.Contains(p))} used, " +
				$"HasMesh {levelInfo.HasMesh}, NodeSizeWS {levelInfo.NodeSizeWS:0.###}" +
				(tally == null
					? "  (no chunk with geometry)"
					: $"  ->  {tally.Drawn} chunk(s) drawn over {tally.FilledTiles} tile(s) the finer levels left empty" +
					  (tally.ClippedTriangles > 0 ? $" ({tally.ClippedTriangles:N0} clipped triangle(s))" : "") +
					  $", {tally.SkippedCovered} chunk(s) skipped (finer geometry covers the whole node)"));
			if (FinestOnly && s.occupied.Count >= s.nodeCellsX * s.nodeCellsZ)
			{
				break; // ISLAND_TERRAIN_FINEST_ONLY=1: the previous behaviour, for A/B comparison only
			}
			// No early stop when the finer levels cover every tile: the coarse levels still have to be read, because the live
			// terrain (CreateTerrainQuadNode 0x141de21d0) draws a coarse node with its own chunk and its own bake when the LOD
			// error allows it. Stopping here left only finest-level chunks, so every coarse node was split into its fine chunks
			// and ran the 763-slice bake pool dry (pale holes when zoomed out, 2026-11-30 campaign_colony01_prologue).
			// AppendChunk still skips a coarse chunk for the merged mesh when finer geometry covers its node.
		}
	}

	/// <summary>Reads one .tmc page: its ground-object batches, then its terrain chunks, then the page report.</summary>
	private static void DecodePage(TerrainBuildState s, GameIslandPage page, int level, float pageSpanNuggets, IGameDataSource source, GameProfile profile)
	{
		MeshPage decoded;
		try
		{
			decoded = MeshPageReader.Decode(page, source.Read(page.Path), profile.FileDb);
		}
		catch (Exception ex)
		{
			Console.WriteLine($"NOT FOUND  mesh page {page.Path}: {ex.Message}");
			return;
		}
		FileDbDocument document = FileDbDocument.Read(decoded.Document, profile.FileDb, page.Path);
		// Ground objects come from the finest level's pages only. A coarse page repeats the same
		// grass/vegetation batches for the same ground, so reading them too would triple the scene
		// (measured on colony01_l_06_river_01: 1,490 -> 4,470 instances) - the coarse levels exist here
		// to fill tiles the finest level does not cover, not to add instances.
		if (level == s.finestLevel)
		{
			ReadGroundObjects(s, document);
		}
		PageTally t = new();
		int vertexStart = s.vertices.Count;

		foreach (FileDbNode node in document.Nodes())
		{
			AppendChunk(s, page, level, node, t);
		}

		// This page's own vertices now get their Y, normal and material colour from the height pages
		// that cover them, and those fields are dropped before the next mesh page is decoded. This is
		// the load-path restructure: there is no whole-island synthesis pass any more.
		ResolvePageVertices(s, vertexStart, s.vertices.Count);


		if (t.pageChunks == 0)
		{
			// Two very different cases: a page that is shipped empty (the file exists, every chunk
			// node declares Vertices/Indices but carries zero payload) and a page that carries
			// geometry only where a finer level already is (it contributes no new tile, which is
			// correct - the coarse LOD is a duplicate, not missing data).
			if (t.chunkNodesWithBytes == 0)
			{
				// Verified on moderate_dst_04 meshes/2/0x1.tmc: 21,622 B, 1,024 chunk nodes, max
				// index -1, no stride. The page lies outside the island's built content, so an
				// empty page is the shipped state, not a lost one.
				s.emptyPages.Add($"{page.Path} ({t.chunkNodes} node(s), {t.chunkNodesWithAttributes} with Vertices+Indices)");
			}
			else
			{
				Console.WriteLine(
					$"lod page {page.Path}: {t.chunkNodesWithBytes:N0} chunk(s) with data, none in a node tile the finer levels left empty -> contributes no new tiles");
			}
			return;
		}
		s.sourceVertices += t.pageVertices;
		s.sourceIndices += t.pageIndices;
		s.pagesUsed++;
		// The page (x,y) names the band its vertices must fall in. Proving that keeps the
		// "already global" placement honest instead of assuming it.
		float expectedX = page.X * pageSpanNuggets;
		float expectedZ = page.Y * pageSpanNuggets;
		if (t.pageMinX >= expectedX - 1 && t.pageMinX < expectedX + pageSpanNuggets
			&& t.pageMinZ >= expectedZ - 1 && t.pageMinZ < expectedZ + pageSpanNuggets)
		{
			s.pagesAtOrigin++;
		}
		s.mesh.Pages.Add(new PageInfo(page.Level, page.X, page.Y, t.pageChunks, t.pageVertices, t.pageIndices, page.Path));
		s.mesh.UsedPages.Add(page);
	}

	/// <summary>Collects the page's <c>Meshes/map/None/GroundObjects/None</c> batches into the mesh's ground objects.</summary>
	private static void ReadGroundObjects(TerrainBuildState s, FileDbDocument document)
	{
		foreach (FileDbNode groundNode in document.Nodes())
		{
			// Match by node name, not by one hardcoded prefix: a page may carry the batch under a
			// different map/level prefix, and the exact-path test silently dropped those batches.
			if (!groundNode.Path.EndsWith("/GroundObjects/None", StringComparison.Ordinal))
			{
				continue;
			}
			if (!string.Equals(groundNode.Path, "Meshes/map/None/GroundObjects/None", StringComparison.Ordinal))
			{
				Console.WriteLine($"groundobjects  read batch '{groundNode.Path}' - a path the exact-match reader did not reach");
			}
			if (groundNode.Attribute("FileName") is not { Content.Length: > 0 } fileAttribute)
			{
				continue;
			}
			string fileName = DecodePageText(fileAttribute.Content).Replace('\\', '/');
			if (fileName.Length == 0)
			{
				continue;
			}
			s.groundObjectFiles.Add(fileName);
			// <ID> is the material-set <ID> the batch belongs to (terra_01: 32..41); it is
			// the same field GroundObjectInstance.Id carries. A batch without a 4-byte ID is
			// reported, not given a 0 that would look like a real material id.
			int? groundId = groundNode.Attribute("ID") is { Content.Length: >= 4 } idAttribute
				? BinaryPrimitives.ReadInt32LittleEndian(idAttribute.Content)
				: null;
			if (groundId == null)
			{
				Console.WriteLine($"NOT FOUND  GroundObjects <ID> for {fileName}: the batch carries no 4-byte ID; the field is left absent");
			}
			// A GroundObjects record stores each array as one attribute per batch, so the
			// full list is the concatenation of every same-named attribute (the shipped
			// reader does the same: FileDbXmlConverter emits them all, MeshPageReader
			// parses the whole text). Reading only the first attribute dropped 421 of the
			// 502 instances on this island.
			byte[] positions = ConcatAttributes(groundNode, "PositionsXZ");
			byte[] rotations = ConcatAttributes(groundNode, "RotationsY");
			byte[] coverages = ConcatAttributes(groundNode, "Coverages");
			s.groundPositionBytes += positions.Length;
			s.groundRotationBytes += rotations.Length;
			s.groundCoverageBytes += coverages.Length;
			s.groundObjectIds.Add(groundId);
			// PositionsXZ is float2 (8 B per instance); RotationsY and Coverages are byte
			// arrays (1 B each, 0..255 - the engine's GroundObjectYawRadians clamps to that
			// range). Dividing their byte length by 4 read only a quarter of the instances.
			int instances = positions.Length / 8;
			if (rotations.Length < instances)
			{
				instances = rotations.Length;
			}
			if (coverages.Length < instances)
			{
				instances = coverages.Length;
			}
			s.groundObjectCount += instances;
			for (int g = 0; g < instances; g++)
			{
				s.mesh.GroundObjects.Add(new GroundObjectPlacement(
					groundId,
					fileName,
					BinaryPrimitives.ReadSingleLittleEndian(positions.AsSpan(g * 8)),
					BinaryPrimitives.ReadSingleLittleEndian(positions.AsSpan(g * 8 + 4)),
					rotations[g],
					coverages[g]));
			}
		}
	}

	/// <summary>Appends one <c>Meshes/map/None</c> chunk node's vertices and indices; returns early for a skipped chunk.</summary>
	private static void AppendChunk(TerrainBuildState s, GameIslandPage page, int level, FileDbNode node, PageTally t)
	{
		if (!string.Equals(node.Path, "Meshes/map/None", StringComparison.Ordinal))
		{
			return;
		}
		t.chunkNodes++;
		FileDbAttribute? verticesAttribute = node.Attribute("Vertices");
		FileDbAttribute? indicesAttribute = node.Attribute("Indices");
		if (verticesAttribute == null || indicesAttribute == null)
		{
			return;
		}
		t.chunkNodesWithAttributes++;
		ReadOnlySpan<byte> vertexBytes = verticesAttribute.Value.Content;
		ReadOnlySpan<byte> indexBytes = indicesAttribute.Value.Content;
		if (vertexBytes.Length > 0 && indexBytes.Length > 0)
		{
			t.chunkNodesWithBytes++;
		}
		if (vertexBytes.Length == 0 || indexBytes.Length == 0)
		{
			return;
		}
		if (vertexBytes.Length % NuggetVertexCodec.Stride != 0)
		{
			Console.WriteLine($"NOT FOUND  {page.Path}: vertex buffer {vertexBytes.Length} B is not a multiple of the {NuggetVertexCodec.Stride}-byte stride");
			return;
		}

		int chunkVertexCount = vertexBytes.Length / NuggetVertexCodec.Stride;
		NuggetVertex[] chunk = new NuggetVertex[chunkVertexCount];
		float chunkMinX = float.MaxValue, chunkMaxX = float.MinValue;
		float chunkMinZ = float.MaxValue, chunkMaxZ = float.MinValue;
		for (int v = 0; v < chunkVertexCount; v++)
		{
			NuggetVertex nugget = NuggetVertexCodec.Decode(vertexBytes.Slice(v * NuggetVertexCodec.Stride, NuggetVertexCodec.Stride), s.header.UnitScale);
			chunk[v] = nugget;
			chunkMinX = MathF.Min(chunkMinX, nugget.Position.X);
			chunkMaxX = MathF.Max(chunkMaxX, nugget.Position.X);
			chunkMinZ = MathF.Min(chunkMinZ, nugget.Position.Z);
			chunkMaxZ = MathF.Max(chunkMaxZ, nugget.Position.Z);
			if ((int)MathF.Round(nugget.Position.X / s.header.UnitScale) < t.pageMinX) t.pageMinX = (int)MathF.Round(nugget.Position.X / s.header.UnitScale);
			if ((int)MathF.Round(nugget.Position.Z / s.header.UnitScale) < t.pageMinZ) t.pageMinZ = (int)MathF.Round(nugget.Position.Z / s.header.UnitScale);
		}

		s.mesh.RawChunks.Add(new RawTerrainChunk(level, chunkMinX, chunkMinZ, chunkMaxX, chunkMaxZ, vertexBytes.ToArray(), indexBytes.ToArray()));

		// The tile is one node of the finest level (the HasMeshArray resolution). A chunk at level L
		// spans NodeSizeWS(L)/NodeSizeWS(finest) of those tiles.
		//
		// The finest level covers its whole rect. A coarser chunk supplies only the tiles the finer
		// levels left empty, so the merged mesh is a mosaic of the level each node is drawn at: the
		// engine collects a coarse node only where its finer children have no mesh
		// (CreateTerrainQuadNode 0x141de21d0, AGENT-SKIRT §3.2). It cannot copy a whole coarse chunk
		// there: a coarse node is 2..64 finest tiles wide (measured on colony01_l_06_river_01: 3.9 at
		// level 4, 15.1 at level 6, 38 at level 8), so its rectangle also covers tiles the finer levels
		// already drew, and adding the whole chunk duplicates the surface ("slabs" over the island
		// below the water plane). Clipping the chunk to the empty tiles keeps only the surface that is
		// missing; the seam it leaves at a tile edge is the LOD crack the finer chunk's own shipped
		// skirt hides.
		int cellX0 = Math.Clamp((int)MathF.Floor(chunkMinX / s.nodeSpan), 0, s.nodeCellsX - 1);
		int cellX1 = Math.Clamp((int)MathF.Floor((chunkMaxX - 1e-4f) / s.nodeSpan), cellX0, s.nodeCellsX - 1);
		int cellZ0 = Math.Clamp((int)MathF.Floor(chunkMinZ / s.nodeSpan), 0, s.nodeCellsZ - 1);
		int cellZ1 = Math.Clamp((int)MathF.Floor((chunkMaxZ - 1e-4f) / s.nodeSpan), cellZ0, s.nodeCellsZ - 1);

		// Shipped pages carry no skirt flag: a skirt vertex is a duplicate of an open-boundary
		// vertex at the same X/Z with a lower height (the engine marks runtime-generated
		// skirts by negating normal.Y, but no shipped vertex has a negative normal Y).
		// The ×1000 rounding is viewer numeric precision for exact-duplicate detection
		// (positions land on UnitScale multiples far coarser than 1/1000 WS); it is not a
		// game value.
		//
		// NOTE: `nugget.IsSkirt` is NOT usable here. It decodes the packed normal.Y sign,
		// which the engine sets only for runtime-generated skirts; measured over shipped
		// pages no vertex carries it, so using it silently disables all skirt handling
		// (verified: doing so produced terrain artefacts). The duplicate-XZ test below is
		// what matches this data.
		Dictionary<(int X, int Z), float> highestByXz = new(chunkVertexCount);
		for (int v = 0; v < chunkVertexCount; v++)
		{
			Vector3 p = chunk[v].Position;
			(int, int) key = ((int)MathF.Round(p.X * 1000f), (int)MathF.Round(p.Z * 1000f));
			if (!highestByXz.TryGetValue(key, out float highest) || p.Y > highest)
			{
				highestByXz[key] = p.Y;
			}
		}
		bool[] skirt = new bool[chunkVertexCount];
		for (int v = 0; v < chunkVertexCount; v++)
		{
			Vector3 p = chunk[v].Position;
			(int, int) key = ((int)MathF.Round(p.X * 1000f), (int)MathF.Round(p.Z * 1000f));
			skirt[v] = highestByXz[key] > p.Y + 1e-4f;
		}
		ChunkTally tally = TallyFor(s, level);
		int chunkIndexCount = indexBytes.Length / 2;

		if (level > s.finestLevel)
		{
			List<(int X, int Z)> needed = [];
			for (int cz = cellZ0; cz <= cellZ1; cz++)
			{
				for (int cx = cellX0; cx <= cellX1; cx++)
				{
					if (!s.occupied.Contains((cx, cz)))
					{
						needed.Add((cx, cz));
					}
				}
			}
			if (needed.Count == 0)
			{
				// The finer levels already drew every tile this node covers: the engine would not
				// draw this node either (its finer children have a mesh).
				tally.SkippedCovered++;
				return;
			}
			int clipped = AppendCoarseClipped(s, chunk, skirt, indexBytes, needed);
			tally.Drawn++;
			tally.FilledTiles += needed.Count;
			tally.ClippedTriangles += clipped;
			tally.Triangles += clipped;
			foreach ((int cx, int cz) in needed)
			{
				s.occupied.Add((cx, cz));
				s.coarseCells.Add((cx, cz));
			}
		}
		else
		{
			int baseVertex = s.vertices.Count;
			for (int v = 0; v < chunkVertexCount; v++)
			{
				NuggetVertex nugget = chunk[v];
				s.vertices.Add(new TerrainVertex
				{
					Position = nugget.Position,
					// DEVIATION, deliberate: the `.tmc` vertex also stores a packed UV
					// (`nugget.TexCoord`, uint16 u + split v). The engine feeds that to the tint
					// page together with the node's `cTrnTintPageParams` (offset X/Y, size), so
					// it is NODE-LOCAL. This viewer samples one island-wide tint atlas, where
					// the correct coordinate is the world position normalised by the atlas
					// span. Substituting the packed UV here without also applying the node
					// offset would sample the wrong tile, so the world-derived UV stands.
					// See docs/anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md ("TintUV") and docs/anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md.
					TintUV = new Vector2(nugget.Position.X / s.atlasWorldX, nugget.Position.Z / s.atlasWorldZ),
					// The shipped vertex's own tangent (COLOR(2)). The engine turns it into the tangent
					// frame the bump, self-shadow, parallax and cliff-normal blocks use
					// (terrain.fxh:561-572), so the viewer no longer has to infer a frame from the normal.
					Tangent = nugget.Tangent,
				});
				s.normals.Add(nugget.Normal);
				s.skirts.Add(skirt[v]);
				s.min = Vector3.Min(s.min, nugget.Position);
				s.max = Vector3.Max(s.max, nugget.Position);
			}
			for (int i = 0; i < chunkIndexCount; i++)
			{
				short value = BinaryPrimitives.ReadInt16LittleEndian(indexBytes.Slice(i * 2, 2));
				if (value < 0 || value >= chunkVertexCount)
				{
					continue;
				}
				s.indices.Add((uint)(baseVertex + value));
			}
			tally.Drawn++;
			tally.FilledTiles += (cellX1 - cellX0 + 1) * (cellZ1 - cellZ0 + 1);
			tally.Triangles += chunkIndexCount / 3;
			for (int cz = cellZ0; cz <= cellZ1; cz++)
			{
				for (int cx = cellX0; cx <= cellX1; cx++)
				{
					s.occupied.Add((cx, cz));
				}
			}
		}
		t.pageVertices += chunkVertexCount;
		t.pageIndices += chunkIndexCount;
		t.pageChunks++;
		s.emittedLevels.Add(level);
		int pageCellX = Math.Clamp((int)MathF.Floor((chunkMinX + chunkMaxX) * 0.5f / s.finestSpan), 0, s.cellsX - 1);
		int pageCellZ = Math.Clamp((int)MathF.Floor((chunkMinZ + chunkMaxZ) * 0.5f / s.finestSpan), 0, s.cellsZ - 1);
		s.mesh.CellPages.TryAdd((pageCellX, pageCellZ), page);
		if (level > s.finestLevel)
		{
			s.coarsePages.Add(page.Path);
		}
	}

	/// <summary>The per-level tally of what <see cref="AppendChunk"/> drew, for the <c>lod level N</c> line.</summary>
	private static ChunkTally TallyFor(TerrainBuildState s, int level)
	{
		if (!s.levelTallies.TryGetValue(level, out ChunkTally? tally))
		{
			tally = new ChunkTally();
			s.levelTallies[level] = tally;
		}
		return tally;
	}

	/// <summary>A coarse-chunk vertex while it is clipped: position plus the two directions interpolated with it.</summary>
	private struct ClipVertex
	{
		public Vector3 Position;
		public Vector3 Normal;
		public Vector3 Tangent;

		public static ClipVertex Lerp(ClipVertex a, ClipVertex b, float t) => new()
		{
			Position = Vector3.Lerp(a.Position, b.Position, t),
			Normal = Vector3.Lerp(a.Normal, b.Normal, t),
			Tangent = Vector3.Lerp(a.Tangent, b.Tangent, t),
		};

		public static ClipVertex From(NuggetVertex nugget) => new()
		{
			Position = nugget.Position,
			Normal = nugget.Normal,
			Tangent = nugget.Tangent,
		};
	}

	/// <summary>
	/// Appends the part of a coarse chunk that lies inside the given finest-level tiles: every
	/// terrain triangle is clipped against each tile rect (Sutherland–Hodgman in XZ) and each piece
	/// is fan-triangulated with its normal and tangent interpolated along the original edges. No
	/// height is invented — a clipped vertex lies on a shipped triangle, so its Y is that triangle's.
	/// Skirt triangles are left out: a coarse node's skirt is the wall it would show against open
	/// water, while here its neighbours are either the finer surface that must show through (its own
	/// shipped skirt closes that crack) or another chunk of the same level, whose boundary vertices
	/// sit on the same shipped lattice and therefore leave no T-junction to cover.
	/// Returns the number of triangles written.
	/// </summary>
	private static int AppendCoarseClipped(TerrainBuildState s, NuggetVertex[] chunk, bool[] skirt, ReadOnlySpan<byte> indexBytes, List<(int X, int Z)> tiles)
	{
		int chunkVertexCount = chunk.Length;
		int triangleCount = indexBytes.Length / 6;
		List<ClipVertex> poly = new(8);
		List<ClipVertex> scratchA = new(8);
		List<ClipVertex> scratchB = new(8);
		int written = 0;
		foreach ((int tileX, int tileZ) in tiles)
		{
			float x0 = tileX * s.nodeSpan;
			float x1 = (tileX + 1) * s.nodeSpan;
			float z0 = tileZ * s.nodeSpan;
			float z1 = (tileZ + 1) * s.nodeSpan;
			for (int t = 0; t < triangleCount; t++)
			{
				short a = BinaryPrimitives.ReadInt16LittleEndian(indexBytes.Slice(t * 6, 2));
				short b = BinaryPrimitives.ReadInt16LittleEndian(indexBytes.Slice(t * 6 + 2, 2));
				short c = BinaryPrimitives.ReadInt16LittleEndian(indexBytes.Slice(t * 6 + 4, 2));
				if (a < 0 || b < 0 || c < 0 || a >= chunkVertexCount || b >= chunkVertexCount || c >= chunkVertexCount)
				{
					continue;
				}
				if (skirt[a] || skirt[b] || skirt[c])
				{
					continue;
				}
				poly.Clear();
				poly.Add(ClipVertex.From(chunk[a]));
				poly.Add(ClipVertex.From(chunk[b]));
				poly.Add(ClipVertex.From(chunk[c]));
				List<ClipVertex>? clipped = ClipToTile(poly, scratchA, scratchB, x0, x1, z0, z1);
				if (clipped == null)
				{
					continue;
				}
				int baseVertex = s.vertices.Count;
				foreach (ClipVertex v in clipped)
				{
					s.vertices.Add(new TerrainVertex
					{
						Position = v.Position,
						TintUV = new Vector2(v.Position.X / s.atlasWorldX, v.Position.Z / s.atlasWorldZ),
						Tangent = v.Tangent.LengthSquared() > 1e-12f ? Vector3.Normalize(v.Tangent) : v.Tangent,
					});
					s.normals.Add(v.Normal.LengthSquared() > 1e-12f ? Vector3.Normalize(v.Normal) : v.Normal);
					s.skirts.Add(false);
					s.min = Vector3.Min(s.min, v.Position);
					s.max = Vector3.Max(s.max, v.Position);
				}
				for (int i = 1; i + 1 < clipped.Count; i++)
				{
					s.indices.Add((uint)baseVertex);
					s.indices.Add((uint)(baseVertex + i));
					s.indices.Add((uint)(baseVertex + i + 1));
					written++;
				}
			}
		}
		return written;
	}

	/// <summary>Clips a convex XZ polygon to one tile rect, or returns null when nothing is left.</summary>
	private static List<ClipVertex>? ClipToTile(List<ClipVertex> poly, List<ClipVertex> a, List<ClipVertex> b, float x0, float x1, float z0, float z1)
	{
		if (!ClipHalfPlane(poly, a, 0, x0, true) || !ClipHalfPlane(a, b, 0, x1, false)
			|| !ClipHalfPlane(b, a, 1, z0, true) || !ClipHalfPlane(a, b, 1, z1, false))
		{
			return null;
		}
		return b;
	}

	/// <summary>One Sutherland–Hodgman pass: keeps the part of <paramref name="src"/> on one side of an XZ axis plane.</summary>
	private static bool ClipHalfPlane(List<ClipVertex> src, List<ClipVertex> dst, int axis, float value, bool keepAbove)
	{
		dst.Clear();
		int count = src.Count;
		for (int i = 0; i < count; i++)
		{
			ClipVertex current = src[i];
			ClipVertex next = src[(i + 1) % count];
			float dc = (axis == 0 ? current.Position.X : current.Position.Z) - value;
			float dn = (axis == 0 ? next.Position.X : next.Position.Z) - value;
			bool insideCurrent = keepAbove ? dc >= 0f : dc <= 0f;
			bool insideNext = keepAbove ? dn >= 0f : dn <= 0f;
			if (insideCurrent)
			{
				dst.Add(current);
			}
			if (insideCurrent != insideNext)
			{
				dst.Add(ClipVertex.Lerp(current, next, dc / (dc - dn)));
			}
		}
		return dst.Count >= 3;
	}

	/// <summary>
	/// Decodes in full every mesh page below the build's finest level (levels the engine creates nodes for only above its
	/// floor, <c>sub_141de21d0</c>): their chunks and their <c>GroundObjects</c> (read per chunk by <c>sub_141ddecd0</c> ->
	/// <c>sub_141e0ed00</c>). A finer level re-batches the same ground objects per smaller node, so its positions are checked
	/// against the built level's; geometry or a ground object the built level does not carry is reported, never dropped silently.
	/// </summary>
	private static void DecodeFinerMeshPages(TerrainBuildState s, GameIsland island, IGameDataSource source, GameProfile profile)
	{
		List<GameIslandPage> pages = [.. island.Meshes.Where(page => page.Level < s.finestLevel).OrderBy(page => page.Level).ThenBy(page => page.Y).ThenBy(page => page.X)];
		if (pages.Count == 0)
		{
			return;
		}
		HashSet<(float X, float Z)> built = [.. s.mesh.GroundObjects.Select(ground => (ground.X, ground.Z))];
		foreach (IGrouping<int, GameIslandPage> level in pages.GroupBy(page => page.Level))
		{
			int chunks = 0, geometryChunks = 0, entries = 0, positions = 0, outside = 0, failed = 0;
			HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
			foreach (GameIslandPage page in level)
			{
				FileDbDocument document;
				try
				{
					MeshPage decoded = MeshPageReader.Decode(page, source.Read(page.Path), profile.FileDb);
					document = FileDbDocument.Read(decoded.Document, profile.FileDb, page.Path);
				}
				catch (Exception ex)
				{
					failed++;
					Console.WriteLine($"NOT FOUND  mesh page {page.Path} did not decode: {ex.GetType().Name}: {ex.Message}");
					continue;
				}
				foreach (FileDbNode node in document.Nodes())
				{
					if (string.Equals(node.Path, "Meshes/map/None", StringComparison.Ordinal))
					{
						chunks++;
						if (node.Attribute("Vertices") is { Content.Length: > 0 } && node.Attribute("Indices") is { Content.Length: > 0 })
						{
							geometryChunks++;
						}
						continue;
					}
					if (!node.Path.EndsWith("/GroundObjects/None", StringComparison.Ordinal))
					{
						continue;
					}
					entries++;
					if (node.Attribute("FileName") is { Content.Length: > 0 } file)
					{
						names.Add(DecodePageText(file.Content).Replace('\\', '/'));
					}
					byte[] xz = ConcatAttributes(node, "PositionsXZ");
					for (int at = 0; at + 8 <= xz.Length; at += 8)
					{
						positions++;
						if (!built.Contains((BinaryPrimitives.ReadSingleLittleEndian(xz.AsSpan(at)), BinaryPrimitives.ReadSingleLittleEndian(xz.AsSpan(at + 4)))))
						{
							outside++;
						}
					}
				}
			}
			string verdict = outside == 0 && geometryChunks == 0
				? $"no geometry, and every one of its ground objects is a position the level-{s.finestLevel} batches already place"
				: $"{geometryChunks} chunk(s) carry geometry and {outside} ground object position(s) are not among the level-{s.finestLevel} ones";
			Console.WriteLine($"mesh     level {level.Key}: {level.Count()} page(s) decoded in full ({failed} failed), {chunks} chunk(s), {entries} GroundObjects entr(ies) / {positions} position(s) of {names.Count} prop(s): {verdict}");
			if (outside > 0 || geometryChunks > 0)
			{
				Log.Omission("RO-TERRAIN-LEVELS", "terrain.finer.levels." + level.Key, $"terrain: mesh level {level.Key} (below the built floor {s.finestLevel}) carries {geometryChunks} geometry chunk(s) and {outside} ground object position(s) the built level does not; they are not drawn");
			}
		}
	}
}
