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

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;
public static partial class TerrainBuilder
{
	/// <summary>
	/// Reports the shipped vertex-shader height rule the per-page pass applied, and classifies the node
	/// tiles without mesh-chunk bounds against sea level.
	///
	/// <para><b>Why the rule exists.</b> The engine's terrain vertex shader overwrites the stored vertex
	/// Y: <c>lo = SampleTerrainHeightMap(xz)</c> (the island <c>CoarseHeightMap</c>, 2 texels/WS),
	/// <c>hi = UnpackTerrainNodeHeightMap(cNodeHeightMap)</c> (the node's <c>.ctt</c> page, ±1 WS),
	/// <c>o.PositionWS.y = lo + hi</c> — <c>data/shaders/include/terrain.fxh:733-745</c>, with the shipped
	/// comment at <c>:749</c> saying the stored Y "is effectively overwritten here". XZ, indices,
	/// normals and the chunk lattice all stay as shipped. The near chunk level is
	/// <c>MinMeshLevel</c> (floor <c>island+0xd8</c>, <c>0x141de224d</c>); on a 768 WS island that is
	/// level 2, whose chunks are 4 WS wide with 9×9 vertices — 0.5 WS spacing, twice the density of the
	/// old 600k-vertex grid (0.99 WS on the same island).</para>
	///
	/// <para>The page sample the viewer holds is the decoded absolute height
	/// (<see cref="TerrainHeightPages.Page.WorldHeightAt"/>), which equals <c>lo + hi</c> wherever the
	/// page's base agrees with the coarse map — measured mean 0.009 WS, max 1.51 WS on
	/// <c>moderate_c_01</c>. Where no page covers the point the coarse map is used, and where neither
	/// covers it the shipped vertex Y is kept. Skirts get the engine's own offset,
	/// <c>max((1 &lt;&lt; level) &gt;&gt; 6, 0.25)</c> WS (<c>terrain.fxh:752-755</c>).</para>
	/// </summary>
	private static void ReportTopologyAndCoverage(TerrainBuildState s, TerrainHeightPages heightPages, PropTerrainHeightField? heightField, GameProfile profile)
	{
		Console.WriteLine(
			$"terrain  shipped topology {s.vertices.Count:N0} vertex/vertices, {s.indices.Count / 3:N0} triangle(s) kept; " +
			$"Y from the height pages for {s.fromPage:N0}, the coarse map for {s.fromCoarse:N0}, the stored .tmc Y for {s.kept:N0} " +
			$"(terrain.fxh:733-745: PositionWS.y = SampleTerrainHeightMap + UnpackTerrainNodeHeightMap); " +
			$"skirt vertices lowered {s.skirtDrop:0.###} WS (terrain.fxh:752-755)");
		Log.Check("terrain.topology.vertices", s.vertices.Count > 0, "no vertex left after the height pass");
		ReportUncoveredTiles(s.mesh, heightPages, heightField, profile);
	}

	/// <summary>
	/// Classifies the node tiles without mesh-chunk bounds against sea level using the island's own
	/// height sources. The tile centres are sampled page by page (each field is synthesized for the
	/// sample batch and released), so this report does not re-create the whole-island field the
	/// per-page build avoided.
	/// </summary>
	private static void ReportUncoveredTiles(TerrainMesh mesh, TerrainHeightPages heightPages, PropTerrainHeightField? heightField, GameProfile profile)
	{
		if (mesh.UncoveredTileCentres.Count == 0)
		{
			return;
		}
		Dictionary<TerrainHeightPages.HeightPageKey, List<(int Index, int I, int J)>> buckets = new();
		for (int index = 0; index < mesh.UncoveredTileCentres.Count; index++)
		{
			(float x, float z) = mesh.UncoveredTileCentres[index];
			if (heightPages.TryLocateKey(x, z, out TerrainHeightPages.HeightPageKey key, out int i, out int j))
			{
				if (!buckets.TryGetValue(key, out List<(int Index, int I, int J)>? list))
				{
					list = new List<(int Index, int I, int J)>();
					buckets[key] = list;
				}
				list.Add((index, i, j));
			}
		}
		float[] heights = new float[mesh.UncoveredTileCentres.Count];
		bool[] resolved = new bool[mesh.UncoveredTileCentres.Count];
		List<TerrainHeightPages.HeightPageKey> keys = buckets.Keys
			.OrderBy(key => key.Level)
			.ThenBy(key => key.Y)
			.ThenBy(key => key.X)
			.ToList();
		int batch = HeightFieldBatch;
		for (int offset = 0; offset < keys.Count; offset += batch)
		{
			int count = Math.Min(batch, keys.Count - offset);
			if (count > 1)
			{
				Parallel.For(0, count, index => heightPages.Preload(keys[offset + index]));
			}
			else
			{
				heightPages.Preload(keys[offset]);
			}
			for (int index = 0; index < count; index++)
			{
				TerrainHeightPages.HeightPageKey key = keys[offset + index];
				foreach ((int tileIndex, int i, int j) in buckets[key])
				{
					if (heightPages.TrySample(key, i, j, out float pageHeight, out _))
					{
						heights[tileIndex] = pageHeight;
						resolved[tileIndex] = true;
					}
				}
				heightPages.Release(key);
			}
		}
		int belowSea = 0;
		int aboveSea = 0;
		int outsideField = 0;
		// Sea level from the profile's declared constant (GameEngineConstants.SeaLevelWorldMetres,
		// INFERRED 0, ledger row game.sea_level_world_metres), not a typed 0f.
		float seaLevel = profile.Engine.SeaLevelWorldMetres;
		for (int index = 0; index < mesh.UncoveredTileCentres.Count; index++)
		{
			(float x, float z) = mesh.UncoveredTileCentres[index];
			float? height = resolved[index]
				? heights[index]
				: heightField != null && heightField.TrySample(x, z, out float coarseHeight)
					? coarseHeight
					: null;
			if (height is null)
			{
				outsideField++;
			}
			else if (height.Value <= seaLevel)
			{
				belowSea++;
			}
			else
			{
				aboveSea++;
			}
		}
		Console.WriteLine(
			$"RenderOmission  terrain coverage: {mesh.UncoveredTileCentres.Count} node tile(s) have no selected mesh-chunk bounds; " +
			$"the island's height field at each tile centre puts {belowSea} at or below sea level (water/shoreline, expected) and " +
			$"{aboveSea} above sea level (ground the mesh pages do not describe), {outsideField} outside the height field; no terrain is synthesized");
	}
}
