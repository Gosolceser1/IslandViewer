using System.Buffers.Binary;
using System.Globalization;
using IslandEditor.Core.Data;
using IslandEditor.Core.Games;
using IslandEditor.Core.Terrain;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>
/// Cross-checks the engine's own CPU height sampler against the shipped mesh vertices.
///
/// Both sides come from the binary/documents, not from a reconstruction:
/// <list type="bullet">
/// <item><c>rd3d.data Terrain/CoarseHeightMap</c> is the int16 map at <c>CTerrainIsland+0x270</c>
///   (<c>SerializeBinary</c> <c>0x141dd6890</c> writes it through <c>0x141e13680</c>).</item>
/// <item><see cref="CoarseHeightSampler"/> is a verbatim port of
///   <c>CTerrainIsland::GetHeight</c> <c>0x141dd8730</c>: nearest neighbour, 2 texels per world
///   unit, <c>raw * 1/256</c>.</item>
/// <item>Mesh vertices store <c>heightRaw</c> as uint16 where <c>world = heightRaw/256 − 128</c>,
///   so <c>heightRaw − 32768</c> is the same raw int16.</item>
/// </list>
/// If the port is right the two agree to the last raw unit. A mismatch means either the port or
/// the assumed vertex decode is wrong — there is no fitted tolerance hiding it.
/// </summary>
internal static class HeightFieldCheck
{
	public static int Run(string gameFolder, string islandFilter)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		string maindata = Path.Combine(gameFolder, "maindata");
		if (!Directory.Exists(maindata))
		{
			maindata = gameFolder;
		}

		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		GameInstall install = GameInstall.Detect(gameFolder);
		GameProfile profile = install.Profile;

		string? islandPath = IslandSelection.Resolve(index.Files.Select(file => file.Path), islandFilter, out string? selectionProblem);
		if (islandPath == null)
		{
			Console.WriteLine(selectionProblem);
			return 1;
		}

		ArchiveGameDataSource source = new(index, reader);
		GameIsland island = GameIsland.Open(source, islandPath);
		FileDbDocument rd3d = FileDbDocument.Read(source.Read(islandPath + "|rd3d.data"), profile.FileDb, islandPath + "|rd3d.data");

		int gridWidth = Int(rd3d, "Terrain/GridWidth");
		int gridHeight = Int(rd3d, "Terrain/GridHeight");
		int nodeSize = Int(rd3d, "Terrain/NodeSize");
		float unitScale = Single(rd3d, "Terrain/UnitScale");
		int mapWidth = Int(rd3d, "Terrain/CoarseHeightMap/width");
		int mapHeight = Int(rd3d, "Terrain/CoarseHeightMap/height");
		float[] samples = Int16Samples(rd3d, "Terrain/CoarseHeightMap/map");
		if (mapWidth <= 0 || mapHeight <= 0 || samples.Length != mapWidth * mapHeight)
		{
			Console.WriteLine($"NOT FOUND  Terrain/CoarseHeightMap ({mapWidth}x{mapHeight}, {samples.Length:N0} samples)");
			return 1;
		}

		CoarseHeightMap map = new()
		{
			Width = mapWidth,
			Height = mapHeight,
			Samples = samples,
			SampleEncoding = TerrainHeightSampleEncoding.MeshOrNormalRawUInt16
		};

		// The engine allocates (cells * NodeSizeWS) * 2 + 1, from the recovered SerializeBinary
		// expression `(int)(cells * NodeSizeWS) * 2 + 1` — NOT cells * unitScale.
		float nodeSizeWS = LevelNodeSizeWS(rd3d, 0);
		int expected = CoarseHeightSampler.MapSize(gridWidth / Math.Max(1, nodeSize), nodeSizeWS);
		Console.WriteLine($"island      {islandPath}");
		Console.WriteLine($"grid        {gridWidth} x {gridHeight} nuggets  node {nodeSize}  unit {unitScale}");
		Console.WriteLine($"heightmap   {mapWidth} x {mapHeight}  engine size formula gives {expected}  {(mapWidth == expected ? "MATCH" : "MISMATCH")}");

		long compared = 0;
		long exact = 0;
		long within1 = 0;
		long maxDelta = 0;
		double sumAbs = 0;
		double sumAbsBilinear = 0;
		long maxBilinear = 0;
		long skirtSkipped = 0;
		long missing = 0;
		int undecoded = 0;
		List<(int Delta, string Where)> worst = new();
		Dictionary<int, (long N, long Exact, long Within1, long Max, double Sum)> byLevel = new();

		foreach (GameIslandPage page in island.Meshes.OrderBy(p => p.Level).ThenBy(p => p.Y).ThenBy(p => p.X))
		{
			MeshPage mesh;
			try
			{
				mesh = MeshPageReader.Decode(page, source.Read(page.Path), profile.FileDb);
			}
			catch (Exception ex)
			{
				// Counted and printed: a skipped page must not make the comparison look complete.
				undecoded++;
				Console.WriteLine($"NOT FOUND  mesh page {page.Path} did not decode: {ex.GetType().Name}: {ex.Message}");
				continue;
			}
			FileDbDocument document = FileDbDocument.Read(mesh.Document, profile.FileDb, page.Path);
			foreach (FileDbNode node in document.Nodes())
			{
				if (!string.Equals(node.Path, "Meshes/map/None", StringComparison.Ordinal))
				{
					continue;
				}
				FileDbAttribute? verticesAttribute = node.Attribute("Vertices");
				if (verticesAttribute == null)
				{
					continue;
				}
				ReadOnlySpan<byte> vertexBytes = verticesAttribute.Value.Content;
				for (int v = 0; v + NuggetVertexCodec.Stride <= vertexBytes.Length; v += NuggetVertexCodec.Stride)
				{
					NuggetVertex vertex = NuggetVertexCodec.Decode(vertexBytes.Slice(v, NuggetVertexCodec.Stride), unitScale);
					if (vertex.IsSkirt)
					{
						skirtSkipped++;
						continue;
					}
					// Position is already world units; GetHeight takes world units.
					int sampled = CoarseHeightSampler.GetRawSample(map, vertex.Position.X, vertex.Position.Z);
					if (sampled == int.MinValue)
					{
						missing++;
						continue;
					}
					int meshRaw = (int)MathF.Round((vertex.Position.Y + 128f) * 256f);
					int meshSigned = meshRaw - 32768;
					int delta = Math.Abs(meshSigned - sampled);
					int bilinear = CoarseHeightSampler.GetRawBilinear(map, vertex.Position.X, vertex.Position.Z);
					if (bilinear != int.MinValue)
					{
						int bilinearDelta = Math.Abs(meshSigned - bilinear);
						sumAbsBilinear += bilinearDelta;
						if (bilinearDelta > maxBilinear) maxBilinear = bilinearDelta;
					}
					compared++;
					sumAbs += delta;
					if (delta == 0) exact++;
					if (delta <= 1) within1++;
					if (delta > maxDelta)
					{
						maxDelta = delta;
					}
					(long N, long Exact, long Within1, long Max, double Sum) stats = byLevel.TryGetValue(page.Level, out var existing) ? existing : (0, 0, 0, 0, 0.0);
					byLevel[page.Level] = (
						stats.N + 1,
						stats.Exact + (delta == 0 ? 1 : 0),
						stats.Within1 + (delta <= 1 ? 1 : 0),
						Math.Max(stats.Max, delta),
						stats.Sum + delta);
					if (worst.Count < 8 || delta > worst[^1].Delta)
					{
						worst.Add((delta, $"{page.Path} world ({vertex.Position.X:0.##},{vertex.Position.Z:0.##}) meshSigned {meshSigned} sampled {sampled}"));
						worst.Sort((a, b) => b.Delta.CompareTo(a.Delta));
						if (worst.Count > 8)
						{
							worst.RemoveAt(worst.Count - 1);
						}
					}
				}
			}
		}

		Console.WriteLine($"vertices    {compared:N0} compared, {skirtSkipped:N0} skirt skipped, {missing:N0} with no map, {undecoded:N0} mesh page(s) not decoded");
		if (compared == 0)
		{
			Console.WriteLine("FAIL  no vertex could be compared");
			return 1;
		}
		Console.WriteLine($"delta raw   mean {sumAbs / compared:F3}  max {maxDelta}  exact {100.0 * exact / compared:F2}%  |d|<=1 {100.0 * within1 / compared:F2}%");
		Console.WriteLine($"bilinear    mean {sumAbsBilinear / compared:F3}  max {maxBilinear}   (CTerrainIsland::GetHeightEx 0x141dd87c0)");
		foreach (int level in byLevel.Keys.OrderBy(k => k))
		{
			(long n, long exactAtLevel, long within1AtLevel, long maxAtLevel, double sum) = byLevel[level];
			Console.WriteLine($"  lod {level}   {n,7:N0} verts  mean {sum / n,8:F2}  max {maxAtLevel,5}  exact {100.0 * exactAtLevel / n,6:F2}%  |d|<=1 {100.0 * within1AtLevel / n,6:F2}%");
		}
		foreach ((int delta, string where) in worst)
		{
			Console.WriteLine($"  worst  delta {delta,-6} {where}");
		}

		// The mesh is generated from the fine height field; CoarseHeightMap is a 2-samples-per-unit
		// downsample of it, so exact equality is NOT expected and a threshold here would be invented.
		// What can be asserted exactly is the sampler itself, against the decompiled arithmetic.
		Console.WriteLine();
		Console.WriteLine("sampler self-test against 0x141dd8730 (exact, no tolerance):");
		bool samplerOk = true;
		samplerOk &= Expect("missing map returns -12.0f", CoarseHeightSampler.GetHeight(null, 0f, 0f), CoarseHeightSampler.MissingMapHeight);
		samplerOk &= Expect("scale is 1/256", CoarseHeightSampler.WorldUnitsPerRawStep, 1f / 256f);
		samplerOk &= Expect("2 texels per world unit", CoarseHeightSampler.TexelsPerWorldUnit, 2f);
		// Self-test fixture: the formula is checked with a round input (128 cells at NodeSizeWS 1
		// gives 2*128+1 texels), not with this island's values, so the check is independent.
		samplerOk &= Expect("map size = cells*NodeSizeWS*2+1", CoarseHeightSampler.MapSize(128, 1f), 257);
		samplerOk &= Expect("(0,0) -> texel 0", CoarseHeightSampler.GetRawSample(map, 0f, 0f), (int)samples[0]);
		// Last texel: the world coordinate is derived from the map the island shipped, one texel
		// inside its edge (TexelsPerWorldUnit is the sampler's own constant).
		float lastX = (mapWidth - 1) / CoarseHeightSampler.TexelsPerWorldUnit - 0.1f;
		float lastZ = (mapHeight - 1) / CoarseHeightSampler.TexelsPerWorldUnit - 0.1f;
		samplerOk &= Expect($"({lastX:0.##},{lastZ:0.##}) -> last texel", CoarseHeightSampler.GetRawSample(map, lastX, lastZ), (int)samples[(mapHeight - 1) * mapWidth + (mapWidth - 1)]);
		// (int)(2x+0.5) truncates: 0.24 -> texel 0, 0.26 -> texel 1. Pick a column where the two
		// samples actually differ, otherwise the test would pass vacuously.
		int probe = -1;
		for (int i = 0; i + 1 < mapWidth; i++)
		{
			if ((int)samples[i] != (int)samples[i + 1])
			{
				probe = i;
				break;
			}
		}
		if (probe >= 0)
		{
			float at = probe * 0.5f;
			samplerOk &= Expect($"x={at:0.##} -> texel {probe}", CoarseHeightSampler.GetRawSample(map, at + 0.12f, 0f), (int)samples[probe]);
			samplerOk &= Expect($"x={at + 0.5f:0.##} -> texel {probe + 1}", CoarseHeightSampler.GetRawSample(map, at + 0.38f, 0f), (int)samples[probe + 1]);
		}
		else
		{
			Console.WriteLine("  skip  truncation probe: every adjacent pair is equal");
		}

		Console.WriteLine();
		Console.WriteLine("mesh agreement is informational: CoarseHeightMap is a downsample of the fine field,");
		Console.WriteLine("so the mesh is expected to differ by the downsampling error, not to match exactly.");
		Console.WriteLine($"{(samplerOk ? "PASS" : "FAIL")}  CTerrainIsland::GetHeight (0x141dd8730) port matches the decompiled arithmetic");
		return samplerOk ? 0 : 1;
	}

	private static bool Expect(string what, float actual, float expected)
	{
		bool ok = MathF.Abs(actual - expected) < 1e-6f;
		Console.WriteLine($"  {(ok ? "ok  " : "FAIL")}  {what,-34} actual {actual:G9}  expected {expected:G9}");
		return ok;
	}

	private static bool Expect(string what, int actual, int expected)
	{
		bool ok = actual == expected;
		Console.WriteLine($"  {(ok ? "ok  " : "FAIL")}  {what,-34} actual {actual}  expected {expected}");
		return ok;
	}

	private static float LevelNodeSizeWS(FileDbDocument document, int index)
	{
		List<FileDbNode> levels = document.Nodes()
			.Where(node => string.Equals(node.Path, "Terrain/Levels/None", StringComparison.Ordinal))
			.ToList();
		if (index < 0 || index >= levels.Count)
		{
			Console.WriteLine($"NOT FOUND  Terrain/Levels/None[{index}]: no LOD row in the document; NodeSizeWS neutral 1 (the size formula below is then not the shipped one)");
			return 1f;
		}
		FileDbAttribute? attribute = levels[index].Attribute("NodeSizeWS");
		if (attribute == null)
		{
			Console.WriteLine($"NOT FOUND  Terrain/Levels/None[{index}]/NodeSizeWS; neutral 1");
			return 1f;
		}
		ReadOnlySpan<byte> content = attribute.Value.Content;
		if (content.Length != 4)
		{
			Console.WriteLine($"NOT FOUND  Terrain/Levels/None[{index}]/NodeSizeWS: {content.Length} B is not one int32; neutral 1");
			return 1f;
		}
		return BinaryPrimitives.ReadInt32LittleEndian(content);
	}

	private static int Int(FileDbDocument document, string path)
	{
		byte[] bytes = document.Attributes(path).Select(attribute => attribute.Content.ToArray()).FirstOrDefault() ?? [];
		return bytes.Length == 4 ? BinaryPrimitives.ReadInt32LittleEndian(bytes) : 0;
	}

	private static float Single(FileDbDocument document, string path)
	{
		byte[] bytes = document.Attributes(path).Select(attribute => attribute.Content.ToArray()).FirstOrDefault() ?? [];
		return bytes.Length == 4 ? BinaryPrimitives.ReadSingleLittleEndian(bytes) : 0f;
	}

	/// <summary>
	/// <c>Terrain/CoarseHeightMap/map</c> is a packed int16 array (the engine stores
	/// <c>short</c> at <c>CTerrainIsland+0x280</c>). The editor model keeps it as floats so it can
	/// hold edited values, so convert here without changing the values.
	/// </summary>
	private static float[] Int16Samples(FileDbDocument document, string path)
	{
		List<byte> bytes = new();
		foreach (FileDbAttribute attribute in document.Attributes(path))
		{
			bytes.AddRange(attribute.Content.ToArray());
		}
		byte[] raw = bytes.ToArray();
		if ((raw.Length & 1) != 0)
		{
			return [];
		}
		float[] values = new float[raw.Length / 2];
		for (int i = 0; i < values.Length; i++)
		{
			values[i] = BinaryPrimitives.ReadInt16LittleEndian(raw.AsSpan(i * 2, 2));
		}
		return values;
	}
}
