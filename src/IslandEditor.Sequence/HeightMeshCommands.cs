using IslandEditor.Core.Games;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>
/// <c>--height-mesh</c>, <c>--height-field</c>, <c>--height-page</c> and <c>--mesh-stats</c>: check
/// height pages and mesh pages against each other and print their stored layout. The
/// argument-count guard and token match stay in <c>Main</c> (guard style A); each method keeps the
/// exact path expressions and file writes of its original branch.
/// </summary>
internal static class HeightMeshCommands
{
	/// <summary>Runs <c>--height-mesh &lt;gameFolder&gt; &lt;islandName&gt;</c>.</summary>
	internal static int HeightMesh(string[] args)
	{
		return HeightFieldCheck.Run(Path.GetFullPath(args[1]), args[2]);
	}

	/// <summary>Runs <c>--height-field &lt;heightPage&gt; &lt;outPath&gt;</c>.</summary>
	internal static int HeightField(string[] args)
	{
		string path = Path.GetFullPath(args[1]);
		byte[] stored = File.ReadAllBytes(path);
		bool wrapped = stored.Length >= 8 && stored.AsSpan(0, 4).SequenceEqual(HeightPageReader.Magic);
		byte[] document = wrapped ? IslandPageBytes.DecompressCtt(args[1], stored, out _) : stored;
		FileDbDocument doc = FileDbDocument.Read(document, GameProfiles.Anno1800.FileDb, args[1]);
		HeightPageTerrain terrain = HeightPageTerrainDecoder.Decode(doc, args[1]);
		using (FileStream stream = File.Create(Path.GetFullPath(args[2])))
		using (BinaryWriter writer = new(stream))
		{
			writer.Write(terrain.Width);
			writer.Write(terrain.Height);
			writer.Write(terrain.DownsampledWidth);
			writer.Write(terrain.DownsampledHeight);
			foreach (short sample in terrain.FineSamples)
			{
				writer.Write(sample);
			}
		}
		Console.WriteLine($"{terrain.Width}x{terrain.Height} fine, {terrain.DownsampledWidth}x{terrain.DownsampledHeight} downsampled -> {args[2]} ({terrain.FineSamples.Length * 2 + 16:N0} B)");
		return 0;
	}

	/// <summary>Runs <c>--height-page &lt;heightPage&gt;</c>.</summary>
	internal static int HeightPage(string[] args)
	{
		string path = Path.GetFullPath(args[1]);
		byte[] stored = File.ReadAllBytes(path);
		bool wrapped = stored.Length >= 8 && stored.AsSpan(0, 4).SequenceEqual(HeightPageReader.Magic);
		byte[] document = wrapped
			? IslandPageBytes.DecompressCtt(args[1], stored, out _)
			: stored;
		FileDbDocument doc = FileDbDocument.Read(document, GameProfiles.Anno1800.FileDb, args[1]);
		HeightPageTerrain terrain = HeightPageTerrainDecoder.Decode(doc, args[1]);
		Console.WriteLine($"file        {args[1]}");
		Console.WriteLine($"container   {(wrapped ? "_CTT + zlib" : "plain FileDB")}  {stored.Length:N0} B -> {document.Length:N0} B");
		Console.WriteLine($"finest      {terrain.Width} x {terrain.Height} = {terrain.Width * terrain.Height:N0} samples");
		Console.WriteLine($"downsampled {terrain.DownsampledWidth} x {terrain.DownsampledHeight}");
		int dsMin = terrain.Downsampled.Length == 0 ? 0 : terrain.Downsampled.Min();
		int dsMax = terrain.Downsampled.Length == 0 ? 0 : terrain.Downsampled.Max();
		Console.WriteLine($"  raw int16 {dsMin}..{dsMax}  world {(dsMin - 32768) / 256f:F3}..{(dsMax - 32768) / 256f:F3}");
		for (int i = 0; i < terrain.Levels.Count; i++)
		{
			HeightPageLevel level = terrain.Levels[i];
			Console.WriteLine($"delta {i}     {level.Width} x {level.Height}  ScaleFactor {level.ScaleFactor:G9}  QuantBits {level.QuantBits}  centre {level.Centre}  step {level.Step:G9}");
			Console.WriteLine($"  byte {level.Data.Min()}..{level.Data.Max()}  contributes {(level.Data.Min() - level.Centre) * level.Step:F1}..{(level.Data.Max() - level.Centre) * level.Step:F1} raw");
		}
		int fineMin = terrain.FineSamples.Length == 0 ? 0 : terrain.FineSamples.Min();
		int fineMax = terrain.FineSamples.Length == 0 ? 0 : terrain.FineSamples.Max();
		Console.WriteLine($"reconstructed raw {fineMin}..{fineMax}  world {fineMin / 256f:F3}..{fineMax / 256f:F3}  meshRaw {fineMin + 32768}..{fineMax + 32768}");
		return 0;
	}

	/// <summary>Runs <c>--mesh-stats &lt;meshPage&gt;</c>.</summary>
	internal static int MeshStats(string[] args)
	{
		byte[] bytes = File.ReadAllBytes(Path.GetFullPath(args[1]));
		FileDbDocument document = FileDbDocument.Read(bytes, GameProfiles.Anno1800.FileDb, args[1]);
		int chunks = 0;
		int maxIndexAll = -1;
		int minValidStride = int.MaxValue;
		int minBytesPerIndex = int.MaxValue;
		foreach (FileDbNode node in document.Nodes())
		{
			if (!string.Equals(node.Path, "Meshes/map/None", StringComparison.Ordinal))
			{
				continue;
			}
			FileDbAttribute? vertices = node.Attribute("Vertices");
			FileDbAttribute? indices = node.Attribute("Indices");
			if (vertices == null || indices == null)
			{
				continue;
			}
			int max = -1;
			foreach (short value in System.Runtime.InteropServices.MemoryMarshal.Cast<byte, short>(indices.Value.Content))
			{
				if (value > max) max = value;
			}
			if (max > maxIndexAll) maxIndexAll = max;
			int need = max + 1;
			int valid = need <= 0 ? int.MaxValue : vertices.Value.Content.Length / need;
			if (valid < minValidStride) minValidStride = valid;
			if (need > 0)
			{
				int perIndex = vertices.Value.Content.Length / need;
				if (perIndex < minBytesPerIndex) minBytesPerIndex = perIndex;
			}
			chunks++;
		}
		Console.WriteLine($"chunks {chunks:N0}  max index {maxIndexAll}  max valid stride {minValidStride}  min vertex bytes per index {minBytesPerIndex}");
		return 0;
	}
}
