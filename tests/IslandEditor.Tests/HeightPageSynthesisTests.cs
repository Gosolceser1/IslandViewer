using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>The csSynthesize port (terrain_compress.fx:56-128, functions.fxh:1017-1050) on hand-built grids.</summary>
public class HeightPageSynthesisTests
{
	[Theory]
	[InlineData(0f, 1f)]
	[InlineData(1f, 0f)]
	[InlineData(2f, 0f)]
	[InlineData(3f, 0f)]
	public void HermiteHasCatmullRomKnots(float x, float expected)
	{
		Assert.Equal(expected, HeightPageSynthesis.Hermite(x), 6);
	}

	[Theory]
	[InlineData(0, 4, 0)]
	[InlineData(-1, 4, 1)]
	[InlineData(3, 4, 3)]
	[InlineData(4, 4, 2)]
	[InlineData(5, 4, 1)]
	public void MirrorOnceReflectsAboutTheEdgeTexel(int c, int size, int expected)
	{
		Assert.Equal(expected, HeightPageSynthesis.MirrorOnce(c, size));
	}

	[Fact]
	public void BicubicOfAConstantGridIsThatConstant()
	{
		float[] grid = Enumerable.Repeat(0.25f, 9).ToArray();
		Assert.Equal(0.25f, HeightPageSynthesis.SampleBicubic(grid, 3, 3, 0.75f, -0.25f), 6);
	}

	[Fact]
	public void CentredDeltaKeepsTheCoarseHeight()
	{
		ushort[] coarse = Enumerable.Repeat((ushort)32768, 4).ToArray();
		byte[] delta = Enumerable.Repeat((byte)128, 16).ToArray();
		float[] field = HeightPageSynthesis.Synthesize(coarse, 2, 2, [new HeightPageSynthesis.DeltaBand(delta, 4, 4)], [1f], [8]);
		Assert.Equal(16, field.Length);
		Assert.All(field, h => Assert.Equal(32768 / 65535f, h, 6));
	}

	[Fact]
	public void DeltaIsDequantisedByScaleTimesHalfRange()
	{
		ushort[] coarse = [0];
		float[] field = HeightPageSynthesis.Synthesize(coarse, 1, 1, [new HeightPageSynthesis.DeltaBand([192], 1, 1)], [2f], [8]);
		Assert.Equal((192 - 128) / (2f * 128), field[0], 6);
	}

	/// <summary>
	/// The hoisted-weight upsample must produce the reference field, sample for sample. The reference
	/// is <see cref="HeightPageSynthesis.SampleBicubic"/> at the shipped sample position
	/// <c>(x·0.5 − 0.25, y·0.5 − 0.25)</c> with the same accumulation order (row outer, column inner),
	/// so the tolerance is float noise, not a redesign.
	/// </summary>
	[Theory]
	[InlineData(3, 5)]
	[InlineData(4, 8)]
	[InlineData(7, 11)]
	public void FastUpsampleMatchesTheReferenceBicubic(int coarseSize, int fineSize)
	{
		Random random = new(1234 + coarseSize);
		float[] coarse = new float[coarseSize * coarseSize];
		for (int i = 0; i < coarse.Length; i++)
		{
			coarse[i] = (float)random.NextDouble();
		}
		byte[] deltas = new byte[fineSize * fineSize];
		random.NextBytes(deltas);

		float[] fast = HeightPageSynthesis.UpsampleDouble(coarse, coarseSize, coarseSize, new HeightPageSynthesis.DeltaBand(deltas, fineSize, fineSize), 128, 128f);

		Assert.Equal(fineSize * fineSize, fast.Length);
		for (int y = 0; y < fineSize; y++)
		{
			for (int x = 0; x < fineSize; x++)
			{
				float lo = HeightPageSynthesis.SampleBicubic(coarse, coarseSize, coarseSize, x * 0.5f - 0.25f, y * 0.5f - 0.25f);
				float hi = (deltas[y * fineSize + x] - 128) / 128f;
				float expected = lo + hi;
				float actual = fast[y * fineSize + x];
				Assert.True(MathF.Abs(expected - actual) < 1e-5f,
					$"({x},{y}) coarse {coarseSize} fine {fineSize}: reference {expected:0.000000} fast {actual:0.000000}");
			}
		}
	}

	/// <summary>A mirror-once edge is the case a hoisted index array gets wrong; check the corners.</summary>
	[Fact]
	public void FastUpsampleMirrorsAtThePageEdge()
	{
		float[] coarse = [0f, 1f, 0.5f, 0.25f];
		byte[] deltas = [0, 64, 128, 255];
		float[] fast = HeightPageSynthesis.UpsampleDouble(coarse, 2, 2, new HeightPageSynthesis.DeltaBand(deltas, 2, 2), 128, 1f);
		for (int y = 0; y < 2; y++)
		{
			for (int x = 0; x < 2; x++)
			{
				float lo = HeightPageSynthesis.SampleBicubic(coarse, 2, 2, x * 0.5f - 0.25f, y * 0.5f - 0.25f);
				float hi = (deltas[y * 2 + x] - 128) / 1f;
				Assert.Equal(lo + hi, fast[y * 2 + x], 6);
			}
		}
	}
}
