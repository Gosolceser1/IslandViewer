namespace IslandEditor.Viewer;

public sealed partial class TerrainHeightPages
{
	/// <summary>One bilinear-sampled stored grid of the coarse <c>Downsampled</c> map (<c>uint16</c>,
	/// 32768 = world 0).</summary>
	private readonly record struct WordGrid(ushort[] Samples, int Width, int Height);

	/// <summary>One bilinear-sampled quantised <c>Deltas</c> band with its own centre and step from the
	/// shipped document (<see cref="HeightPageLevel.Centre"/>, <see cref="HeightPageLevel.Step"/>).</summary>
	private readonly record struct ByteGrid(byte[] Samples, int Width, int Height, int Centre, double Step);

	/// <summary>One decoded page: its world placement and its four stored grids.</summary>
	private sealed class Page
	{
		public required int Level { get; init; }
		public required int X { get; init; }
		public required int Y { get; init; }

		/// <summary>World X of the page's own left edge: <c>x · span</c>.</summary>
		public required float OriginX { get; init; }

		/// <summary>World Z of the page's own top edge: <c>y · span</c>.</summary>
		public required float OriginZ { get; init; }

		/// <summary>World size of one page texel: <c>span / PageSize = 2^level · UnitScale</c>.</summary>
		public required float Spacing { get; init; }

		/// <summary>Stored texels of <c>HeightPageBorderTexels</c> before texel 0 of the page.</summary>
		public required int Border { get; init; }

		/// <summary>Stored texel count per axis (<c>PageSize + 2 · Border</c>).</summary>
		public required int Width { get; init; }
		public required int Height { get; init; }
		public required WordGrid Base { get; init; }
		public required ByteGrid[] Bands { get; init; }

		/// <summary>Per band (finest first): the document's ScaleFactor / QuantBits (engine table when absent).</summary>
		public required float[] BandScaleFactors { get; init; }
		public required int[] BandQuantBits { get; init; }

		/// <summary>
		/// The engine's own page reconstruction, terrain_compress.fx:214-222 csSynthesize applied from the
		/// coarse Downsampled grid up through every Deltas band: <c>lo = SampleBicubic(next coarser,
		/// x*0.5-0.25)</c> (:78-105, Hermite a = -0.5 from functions.fxh:1017-1061, mirror-once edges),
		/// <c>hi = Dequantize(byte)</c> = <c>(byte - 2^(Q-1)) / (ScaleFactor * 2^(Q-1))</c> (:110-128),
		/// <c>level = lo + hi</c>. Values are the normalised (0,1) height, world = h * 256 - 128
		/// (UnpackTerrainHeightSample, functions_terrain.fxh:207-211). The Downsampled grid is the coarsest
		/// level read as unorm16.
		/// </summary>
		public float[] Synthesize()
		{
			return HeightPageSynthesis.Synthesize(
				Base.Samples,
				Base.Width,
				Base.Height,
				Bands.Select(band => new HeightPageSynthesis.DeltaBand(band.Samples, band.Width, band.Height)).ToArray(),
				BandScaleFactors,
				BandQuantBits);
		}

		/// <summary>Page texels per world unit: <c>PageSize / span = 1 / (2^level · UnitScale)</c>.</summary>
		public float TexelsPerWorldUnit => 1f / Spacing;

		/// <summary>
		/// The reconstructed world height at page texel <c>(i,j)</c>: the coarse grid plus every band,
		/// each upsampled bilinearly, minus <see cref="HeightPageTerrain.PageRawZero"/>, in world units.
		/// </summary>
		public float WorldHeightAt(int i, int j)
		{
			float[] field = Owner!.Synthesized(this);
			int x = Math.Clamp(i, 0, Width - 1);
			int y = Math.Clamp(j, 0, Height - 1);
			// UnpackTerrainHeightSample (functions_terrain.fxh:207-211): h * 256 - 128.
			return field[y * Width + x] * 256f - 128f;
		}

		/// <summary>The collection that caches this page's synthesized field.</summary>
		public TerrainHeightPages? Owner { get; set; }

		/// <summary>
		/// Stored source coordinate of page texel <paramref name="index"/> along an axis, for a grid of
		/// <paramref name="gridTexels"/> samples covering <paramref name="pageTexels"/> page texels. Texel
		/// centres are aligned: <c>(i + 0.5) · grid/page − 0.5</c>.
		/// </summary>
		private static float Source(float index, int pageTexels, int gridTexels)
		{
			return (index + 0.5f) * gridTexels / pageTexels - 0.5f;
		}

		private static double Bilinear(WordGrid grid, float x, float y)
		{
			Locate(grid.Width, grid.Height, x, y, out int x0, out int y0, out int x1, out int y1, out float fx, out float fy);
			return Bilerp(
				grid.Samples[y0 * grid.Width + x0],
				grid.Samples[y0 * grid.Width + x1],
				grid.Samples[y1 * grid.Width + x0],
				grid.Samples[y1 * grid.Width + x1],
				fx,
				fy);
		}

		private static double Bilinear(ByteGrid grid, float x, float y)
		{
			Locate(grid.Width, grid.Height, x, y, out int x0, out int y0, out int x1, out int y1, out float fx, out float fy);
			return Bilerp(
				grid.Samples[y0 * grid.Width + x0],
				grid.Samples[y0 * grid.Width + x1],
				grid.Samples[y1 * grid.Width + x0],
				grid.Samples[y1 * grid.Width + x1],
				fx,
				fy);
		}

		/// <summary>The two texels and two weights a bilinear read at <c>(x,y)</c> uses, clamped at the edge.</summary>
		private static void Locate(int width, int height, float x, float y, out int x0, out int y0, out int x1, out int y1, out float fx, out float fy)
		{
			x0 = (int)MathF.Floor(Math.Clamp(x, 0f, width - 1f));
			y0 = (int)MathF.Floor(Math.Clamp(y, 0f, height - 1f));
			x1 = Math.Min(x0 + 1, width - 1);
			y1 = Math.Min(y0 + 1, height - 1);
			fx = Math.Clamp(x - x0, 0f, 1f);
			fy = Math.Clamp(y - y0, 0f, 1f);
		}

		private static double Bilerp(double a, double b, double c, double d, float fx, float fy)
		{
			return (a * (1f - fx) + b * fx) * (1f - fy) + (c * (1f - fx) + d * fx) * fy;
		}
	}
}
