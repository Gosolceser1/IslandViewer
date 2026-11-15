using IslandEditor.Core.Terrain;

namespace IslandEditor.Viewer;

/// <summary>
/// Writes the buffers the terrain path already computed as PNGs next to the beauty shot: the tint
/// atlas, the material-ID map, the GritMap2 coverage and the height field. A 64x64 screenshot cannot
/// be judged by eye; these are the inputs the shader sampled, at a size a human can read.
///
/// <para>
/// Every view is a direct projection of an in-memory buffer the run already built; nothing is
/// recomputed and no value is invented. The material-ID palette is a viewer debugging aid (a hash of
/// the shipped id), not a game colour.
/// </para>
/// </summary>
public static class DebugViews
{
	public static void Write(string directory, TerrainMesh mesh, TintAtlas? tint, int maxEdge = 1024)
	{
		Directory.CreateDirectory(directory);
		int written = 0;
		if (tint != null && tint.Width > 0 && tint.Height > 0)
		{
			WriteScaled(Path.Combine(directory, "tint.png"), tint.Rgba, tint.Width, tint.Height, maxEdge);
			written++;
		}
		if (mesh.MaterialMap is { Width: > 0, Height: > 0 } map)
		{
			WriteMaterialIds(Path.Combine(directory, "material-ids.png"), map, maxEdge);
			written++;
		}
		if (mesh.MaterialCoverage is { Width: > 0, Height: > 0 } coverage)
		{
			WriteCoverage(Path.Combine(directory, "grit-cliff.png"), coverage, maxEdge);
			written++;
		}
		if (mesh.CoarseHeights is { Length: > 0 } heights && mesh.CoarseWidth > 0 && mesh.CoarseHeightSamples > 0)
		{
			WriteHeight(Path.Combine(directory, "height.png"), heights, mesh.CoarseWidth, mesh.CoarseHeightSamples, maxEdge);
			written++;
		}
		Console.WriteLine($"debug    {written} view(s) written to {directory} (tint, material-ids, grit-cliff, height)");
	}

	private static void WriteScaled(string path, byte[] rgba, int width, int height, int maxEdge)
	{
		int scale = Math.Max(1, Math.Max(width, height) / Math.Max(1, maxEdge));
		int outWidth = Math.Max(1, width / scale);
		int outHeight = Math.Max(1, height / scale);
		byte[] output = new byte[outWidth * outHeight * 4];
		for (int y = 0; y < outHeight; y++)
		{
			int sourceY = Math.Min(height - 1, y * scale);
			for (int x = 0; x < outWidth; x++)
			{
				int sourceX = Math.Min(width - 1, x * scale);
				int from = (sourceY * width + sourceX) * 4;
				int to = (y * outWidth + x) * 4;
				output[to] = rgba[from];
				output[to + 1] = rgba[from + 1];
				output[to + 2] = rgba[from + 2];
				output[to + 3] = rgba[from + 3];
			}
		}
		PngWriter.Write(path, outWidth, outHeight, output);
	}

	private static void WriteMaterialIds(string path, TerrainMaterialMap map, int maxEdge)
	{
		int scale = Math.Max(1, Math.Max(map.Width, map.Height) / Math.Max(1, maxEdge));
		int outWidth = Math.Max(1, map.Width / scale);
		int outHeight = Math.Max(1, map.Height / scale);
		byte[] output = new byte[outWidth * outHeight * 4];
		for (int y = 0; y < outHeight; y++)
		{
			int sourceY = Math.Min(map.Height - 1, y * scale);
			for (int x = 0; x < outWidth; x++)
			{
				int sourceX = Math.Min(map.Width - 1, x * scale);
				TerrainMaterialCell cell = map.GetCell(sourceX, sourceY);
				int best = 0;
				int bestAlpha = -1;
				for (int slot = 0; slot < cell.MaterialIds.Length; slot++)
				{
					if (cell.AlphaWeights[slot] > bestAlpha)
					{
						bestAlpha = cell.AlphaWeights[slot];
						best = cell.MaterialIds[slot];
					}
				}
				(byte r, byte g, byte b) = Palette(best);
				float weight = Math.Clamp(bestAlpha / 31f, 0f, 1f);
				int to = (y * outWidth + x) * 4;
				output[to] = (byte)(r * weight);
				output[to + 1] = (byte)(g * weight);
				output[to + 2] = (byte)(b * weight);
				output[to + 3] = 255;
			}
		}
		PngWriter.Write(path, outWidth, outHeight, output);
	}

	/// <summary>Stable colour per shipped material id; a debugging palette, not a game colour.</summary>
	private static (byte R, byte G, byte B) Palette(int id)
	{
		uint hash = (uint)(id * 2654435761u);
		byte r = (byte)(64 + (hash & 0xBF));
		byte g = (byte)(64 + ((hash >> 8) & 0xBF));
		byte b = (byte)(64 + ((hash >> 16) & 0xBF));
		return (r, g, b);
	}

	private static void WriteCoverage(string path, TerrainGritMap coverage, int maxEdge)
	{
		int scale = Math.Max(1, Math.Max(coverage.Width, coverage.Height) / Math.Max(1, maxEdge));
		int outWidth = Math.Max(1, coverage.Width / scale);
		int outHeight = Math.Max(1, coverage.Height / scale);
		byte[] output = new byte[outWidth * outHeight * 4];
		for (int y = 0; y < outHeight; y++)
		{
			int sourceY = Math.Min(coverage.Height - 1, y * scale);
			for (int x = 0; x < outWidth; x++)
			{
				int sourceX = Math.Min(coverage.Width - 1, x * scale);
				int from = sourceY * coverage.Width + sourceX;
				int to = (y * outWidth + x) * 4;
				output[to] = coverage.Grit[from];
				output[to + 1] = coverage.Cliff[from];
				output[to + 2] = 0;
				output[to + 3] = 255;
			}
		}
		PngWriter.Write(path, outWidth, outHeight, output);
	}

	private static void WriteHeight(string path, float[] heights, int width, int height, int maxEdge)
	{
		float min = float.MaxValue;
		float max = float.MinValue;
		foreach (float value in heights)
		{
			min = Math.Min(min, value);
			max = Math.Max(max, value);
		}
		if (max <= min)
		{
			max = min + 1f;
		}
		int scale = Math.Max(1, Math.Max(width, height) / Math.Max(1, maxEdge));
		int outWidth = Math.Max(1, width / scale);
		int outHeight = Math.Max(1, height / scale);
		byte[] output = new byte[outWidth * outHeight * 4];
		for (int y = 0; y < outHeight; y++)
		{
			int sourceY = Math.Min(height - 1, y * scale);
			for (int x = 0; x < outWidth; x++)
			{
				int sourceX = Math.Min(width - 1, x * scale);
				float value = heights[sourceY * width + sourceX];
				byte level = (byte)Math.Clamp((int)((value - min) / (max - min) * 255f), 0, 255);
				int to = (y * outWidth + x) * 4;
				// Sea level (0 WS) is marked green so a water/flat region is distinguishable from
				// the lowest land even when the range is asymmetric.
				bool sea = MathF.Abs(value) < 0.05f;
				output[to] = level;
				output[to + 1] = sea ? (byte)255 : level;
				output[to + 2] = level;
				output[to + 3] = 255;
			}
		}
		PngWriter.Write(path, outWidth, outHeight, output);
	}
}
