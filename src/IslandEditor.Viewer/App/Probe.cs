using System.Buffers.Binary;
using System.Globalization;
using IslandEditor.Core.Data;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>
/// Diagnostic dump of the decoded page set: page coordinates, chunk counts and the numeric range
/// of the packed vertex fields. It reads only the shipped bytes and prints what they contain.
/// </summary>
public static class Probe
{
	public static void Run(GameProfile profile, IGameDataSource source, GameIsland island)
	{
		FileDbDocument rd3d = FileDbDocument.Read(source.Read(island.BundlePath + "|rd3d.data"), profile.FileDb, island.BundlePath + "|rd3d.data");
		TerrainHeader header = TerrainHeader.Read(rd3d, island.BundlePath + "|rd3d.data");
		// Every node path the bundle actually carries, so a reader that filters by one literal path
		// can be checked against the whole set instead of hiding the paths it never matched.
		Dictionary<string, int> census = new(StringComparer.Ordinal);
		foreach (FileDbNode node in rd3d.Nodes())
		{
			census[node.Path] = census.GetValueOrDefault(node.Path) + 1;
		}
		Console.WriteLine($"header grid {header.GridWidth}x{header.GridHeight} node {header.NodeSize} page {header.PageSize} cluster {header.NodesPerMeshCluster} unit {header.UnitScale} minMeshLevel {header.MinMeshLevel}");
		foreach (FileDbNode node in rd3d.Nodes())
		{
			if (!node.Path.Contains("Levels", StringComparison.Ordinal) && !node.Path.Contains("Mesh", StringComparison.Ordinal) && !node.Path.Contains("Page", StringComparison.Ordinal))
			{
				continue;
			}
			List<string> values = new();
			foreach (FileDbAttribute attribute in node.Attributes)
			{
				byte[] content = attribute.Content.ToArray();
				values.Add(content.Length == 4 ? $"{attribute.Name}={BinaryPrimitives.ReadInt32LittleEndian(content)}" : $"{attribute.Name}[{content.Length}]");
			}
			Console.WriteLine($"  rd3d {node.Path}  {string.Join(" ", values)}");
		}

		foreach (GameIslandPage page in island.Meshes.OrderBy(p => p.Level).ThenBy(p => p.Y).ThenBy(p => p.X))
		{
			MeshPage decoded = MeshPageReader.Decode(page, source.Read(page.Path), profile.FileDb);
			FileDbDocument document = FileDbDocument.Read(decoded.Document, profile.FileDb, page.Path);
			foreach (FileDbNode counted in document.Nodes())
			{
				census[counted.Path] = census.GetValueOrDefault(counted.Path) + 1;
			}
			int width = Int(document, "Meshes/width");
			int height = Int(document, "Meshes/height");
			int chunks = 0;
			int nonEmpty = 0;
			int vertexTotal = 0;
			int indexTotal = 0;
			int maxV0 = -1, maxV2 = -1, maxHeightRaw = short.MinValue, minHeightRaw = short.MaxValue;
			int minV0 = int.MaxValue, minV2 = int.MaxValue;
			int aboveSea = 0, belowSea = 0;
			int sampleCount = 0;
			int maxIndex = -1;
			int maxChunkVerts = 0;
			int chunkCursor = 0;
			List<(int X, int Y, int Verts)> samples = new();
			bool dumpedChunk = false;
			int uvSpanLines = 0;
			foreach (FileDbNode node in document.Nodes())
			{
				if (!string.Equals(node.Path, "Meshes/map/None", StringComparison.Ordinal))
				{
					continue;
				}
				int cx = chunkCursor % Math.Max(1, width);
				int cy = chunkCursor / Math.Max(1, width);
				chunkCursor++;
				chunks++;
				FileDbAttribute? vertices = node.Attribute("Vertices");
				FileDbAttribute? indices = node.Attribute("Indices");
				if (vertices == null || indices == null)
				{
					continue;
				}
				ReadOnlySpan<byte> vb = vertices.Value.Content;
				ReadOnlySpan<byte> ib = indices.Value.Content;
				if (vb.Length == 0)
				{
					continue;
				}
				nonEmpty++;
				// Stride 16 is the engine's own rule (CTerrainMeshPage::Deserialize 0x141ddecd0:
				// 141ddf2dd TEST AL,0xf / 141ddf2e3 SHR RDX,0x4; NuggetVertexCodec.Stride).
				int count = vb.Length / NuggetVertexCodec.Stride;
				vertexTotal += count;
				indexTotal += ib.Length / 2;
				if (count > maxChunkVerts) maxChunkVerts = count;
				if (samples.Count < 3) samples.Add((cx, cy, count));
				List<int> chunkX = new();
				List<int> chunkZ = new();
				for (int v = 0; v < count; v++)
				{
					ReadOnlySpan<byte> s = vb.Slice(v * NuggetVertexCodec.Stride, NuggetVertexCodec.Stride);
					int v0 = BinaryPrimitives.ReadUInt16LittleEndian(s);
					short hr = BinaryPrimitives.ReadInt16LittleEndian(s.Slice(2, 2));
					int v2 = BinaryPrimitives.ReadUInt16LittleEndian(s.Slice(4, 2));
					chunkX.Add(v0);
					chunkZ.Add(v2);
					ushort uh = BinaryPrimitives.ReadUInt16LittleEndian(s.Slice(2, 2));
					// Height decode is the shipped UNPACK_POSITION y lane
					// (functions_terrain_internal.fxh:8: v * 1.0/256.0 + (-128.0)); sea level is
					// INFERRED world 0 (GameEngineConstants.SeaLevelWorldMetres), so raw >= 128*256
					// means above sea.
					if (uh / 256f - 128f >= 0f) aboveSea++;
					else belowSea++;
					if (sampleCount < 8)
					{
						// The world X/Z come from the island's own Terrain/UnitScale (shader
						// UNPACK_POSITION: v * cTrnUnitScale); 0.03125 is only the 4096-grid value
						// and is wrong for the 2048 … 24576 grids the install ships.
						Console.WriteLine($"    v {v0},{uh},{v2}  -> {(v0 * header.UnitScale):0.###},{uh / 256f - 128f:0.###},{(v2 * header.UnitScale):0.###}");
						sampleCount++;
					}
					if (v0 > maxV0) maxV0 = v0;
					if (v2 > maxV2) maxV2 = v2;
					if (v0 < minV0) minV0 = v0;
					if (v2 < minV2) minV2 = v2;
					if (hr > maxHeightRaw) maxHeightRaw = hr;
					if (hr < minHeightRaw) minHeightRaw = hr;
				}
				// Baked-slice footprint: the surface samples cBaked*TexArray at the vertex UV
				// (terrain.fxh:582-583 UNPACK_TEXCOORD_U/V), so world-span / UV-span per chunk is the
				// world area one baked slice covers. Printed per chunk as 'uvspan'.
				{
					float uMin = float.MaxValue, uMax = float.MinValue, vMin = float.MaxValue, vMax = float.MinValue;
					float xMin = float.MaxValue, xMax = float.MinValue, zMin = float.MaxValue, zMax = float.MinValue;
					for (int v = 0; v < count; v++)
					{
						NuggetVertex n = NuggetVertexCodec.Decode(vb.Slice(v * NuggetVertexCodec.Stride, NuggetVertexCodec.Stride), header.UnitScale);
						uMin = MathF.Min(uMin, n.TexCoord.X); uMax = MathF.Max(uMax, n.TexCoord.X);
						vMin = MathF.Min(vMin, n.TexCoord.Y); vMax = MathF.Max(vMax, n.TexCoord.Y);
						xMin = MathF.Min(xMin, n.Position.X); xMax = MathF.Max(xMax, n.Position.X);
						zMin = MathF.Min(zMin, n.Position.Z); zMax = MathF.Max(zMax, n.Position.Z);
					}
					if (uvSpanLines < 6)
					{
						Console.WriteLine($"  uvspan L{page.Level} chunk ({cx},{cy})  u [{uMin:0.####}..{uMax:0.####}] v [{vMin:0.####}..{vMax:0.####}]  x [{xMin:0.###}..{xMax:0.###}] z [{zMin:0.###}..{zMax:0.###}]  WS per UV: x {(uMax > uMin ? (xMax - xMin) / (uMax - uMin) : float.NaN):0.###} z {(vMax > vMin ? (zMax - zMin) / (vMax - vMin) : float.NaN):0.###}");
						uvSpanLines++;
					}
				}
				if (!dumpedChunk)
				{
					dumpedChunk = true;
					int[] ux = chunkX.Distinct().Order().ToArray();
					int[] uz = chunkZ.Distinct().Order().ToArray();
					Console.WriteLine($"  chunk ({cx},{cy}) verts {count} idx {ib.Length / 2}  x [{chunkX.Min()}..{chunkX.Max()}] {string.Join(",", ux.Take(20))}  z [{chunkZ.Min()}..{chunkZ.Max()}] {string.Join(",", uz.Take(20))}");
				}
				for (int i = 0; i + 1 < ib.Length; i += 2)
				{
					int value = BinaryPrimitives.ReadInt16LittleEndian(ib.Slice(i, 2));
					if (value > maxIndex) maxIndex = value;
				}
			}
			Console.WriteLine($"page L{page.Level} {page.X}x{page.Y}  grid {width}x{height} chunks {chunks} nonEmpty {nonEmpty} verts {vertexTotal} idx {indexTotal}  x [{minV0}..{maxV0}] z [{minV2}..{maxV2}] maxIdx {maxIndex} maxChunkVerts {maxChunkVerts}  heightRaw [{minHeightRaw},{maxHeightRaw}] aboveSea {aboveSea} belowSea {belowSea}  first {string.Join(",", samples.Select(s => $"({s.X},{s.Y})={s.Verts}"))}");
		}
		Console.WriteLine($"paths    {census.Count} distinct node path(s) across rd3d.data and {island.Meshes.Count} mesh page(s):");
		foreach (KeyValuePair<string, int> entry in census.OrderBy(pair => pair.Key, StringComparer.Ordinal))
		{
			Console.WriteLine($"paths      {entry.Value,7}  {entry.Key}");
		}
	}

	private static int Int(FileDbDocument document, string path)
	{
		byte[] bytes = document.Attributes(path).Select(a => a.Content.ToArray()).FirstOrDefault() ?? [];
		return bytes.Length == 4 ? BinaryPrimitives.ReadInt32LittleEndian(bytes) : 0;
	}
}
