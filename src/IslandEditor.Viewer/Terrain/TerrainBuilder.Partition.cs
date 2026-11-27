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
	/// Splits the built mesh into square spatial tiles so the renderer can hold only the chunks near
	/// the camera. The tile span is the island's own finest mesh page span
	/// (<c>NodesPerMeshCluster · NodeSizeWS</c>), declared, not a game value: the install ships grids
	/// from 2048 to 24576 cells (64 … 768 WS at <c>UnitScale</c> 0.03125), so there is no fixed
	/// island size and no fixed tile count. Triangles are assigned by centroid and vertices are
	/// deduplicated per chunk, so the union of all chunks is exactly the built mesh.
	/// </summary>
	private static void Partition(TerrainMesh mesh, float chunkSpan)
	{
		if (mesh.Vertices.Length == 0 || mesh.Indices.Length == 0 || chunkSpan <= 0f)
		{
			return;
		}
		int tilesX = Math.Max(1, (int)MathF.Ceiling(mesh.GridWorldX / chunkSpan));
		int tilesZ = Math.Max(1, (int)MathF.Ceiling(mesh.GridWorldZ / chunkSpan));
		Dictionary<(int X, int Z), ChunkBuilder> buckets = new();
		for (int t = 0; t + 2 < mesh.Indices.Length; t += 3)
		{
			uint ia = mesh.Indices[t];
			uint ib = mesh.Indices[t + 1];
			uint ic = mesh.Indices[t + 2];
			if (ia >= mesh.Vertices.Length || ib >= mesh.Vertices.Length || ic >= mesh.Vertices.Length)
			{
				continue;
			}
			Vector3 a = mesh.Vertices[ia].Position;
			Vector3 b = mesh.Vertices[ib].Position;
			Vector3 c = mesh.Vertices[ic].Position;
			Vector3 centre = (a + b + c) / 3f;
			int cx = Math.Clamp((int)MathF.Floor(centre.X / chunkSpan), 0, tilesX - 1);
			int cz = Math.Clamp((int)MathF.Floor(centre.Z / chunkSpan), 0, tilesZ - 1);
			if (!buckets.TryGetValue((cx, cz), out ChunkBuilder? builder))
			{
				builder = new ChunkBuilder();
				buckets[(cx, cz)] = builder;
			}
			builder.Add(mesh.Vertices[ia], ia);
			builder.Add(mesh.Vertices[ib], ib);
			builder.Add(mesh.Vertices[ic], ic);
		}
		foreach (KeyValuePair<(int X, int Z), ChunkBuilder> pair in buckets)
		{
			ChunkBuilder builder = pair.Value;
			if (builder.Indices.Count == 0)
			{
				continue;
			}
			mesh.Chunks.Add(new TerrainChunk
			{
				Key = $"{pair.Key.X}_{pair.Key.Z}",
				Min = builder.Min,
				Max = builder.Max,
				Vertices = builder.Vertices.ToArray(),
				Indices = builder.Indices.ToArray(),
			});
		}
		Console.WriteLine($"stream   {mesh.Chunks.Count} spatial chunk(s) over {tilesX}x{tilesZ} tiles of {chunkSpan:0.###} WS (finest page span), {mesh.Chunks.Sum(c => c.ByteSize):N0} B total, {mesh.Chunks.Sum(c => c.Indices.Length / 3):N0} triangle(s)");
		long totalBytes = mesh.Chunks.Sum(c => c.ByteSize);
		// The applied residency budget is the engine's own hard 80 MiB: 0x14f9937f0 (.text1) compares
		// the cache's byte counter against 0x5000000 and evicts LRU pages
		// (0x14f993842  CMP dword ptr [RDI+0x24],0x5000000; docs/anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md:47,259-287).
		// The renderer applies it (Dx12Viewer.EngineResidencyBudget); --stream-budget overrides it for
		// tests. The shipped <TerrainCacheSizeFactor> is reported but not turned into a budget: the
		// engine applies it to its own working set and its interaction with the 0x5000000 immediate
		// was not traced (docs/anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md §8).
		Console.WriteLine($"stream   working set {totalBytes:N0} B (viewer vertex format), {mesh.Chunks.Sum(c => c.EngineByteSize):N0} B as the engine counts it (u16 indices x2 + 16-B vertices, 0x141ddc1a0; 0x70-B records not counted); shipped TerrainCacheSizeFactor {mesh.StreamCacheFactor:0.###} (enginesettings/default.xml <TerrainCacheSizeFactor>, engine use against the hard budget not traced); applied residency budget = engine 80 MiB (0x14f9937f0, 0x14f993842 CMP [RDI+0x24],0x5000000)");
	}

	private sealed class ChunkBuilder
	{
		private readonly Dictionary<uint, uint> _local = new();

		public List<TerrainVertex> Vertices { get; } = new();
		public List<uint> Indices { get; } = new();
		public Vector3 Min { get; private set; } = new(float.MaxValue);
		public Vector3 Max { get; private set; } = new(float.MinValue);

		public void Add(TerrainVertex vertex, uint global)
		{
			if (!_local.TryGetValue(global, out uint local))
			{
				local = (uint)Vertices.Count;
				_local[global] = local;
				Vertices.Add(vertex);
				Min = Vector3.Min(Min, vertex.Position);
				Max = Vector3.Max(Max, vertex.Position);
			}
			Indices.Add(local);
		}
	}
}
