namespace IslandEditor.Viewer;

/// <summary>
/// The shipped csSynthesize port (terrain_compress.fx:214-222): bicubic Hermite upsample of the next
/// coarser level plus the dequantised Deltas band. Pure math, no state.
/// </summary>
internal static class HeightPageSynthesis
{
	/// <summary>One quantised Deltas band as stored (finest first in the band list).</summary>
	internal readonly record struct DeltaBand(byte[] Samples, int Width, int Height);

	/// <summary>See <c>TerrainHeightPages.Page.Synthesize</c> for the shader-line citations.</summary>
	internal static float[] Synthesize(ushort[] baseSamples, int baseWidth, int baseHeight, DeltaBand[] bands, float[] bandScaleFactors, int[] bandQuantBits)
	{
		int width = baseWidth;
		int height = baseHeight;
		float[] current = new float[width * height];
		for (int i = 0; i < current.Length; i++)
		{
			current[i] = baseSamples[i] / 65535f;
		}
		for (int band = bands.Length - 1; band >= 0; band--)
		{
			DeltaBand delta = bands[band];
			int half = 1 << (bandQuantBits[band] - 1);
			float scale = bandScaleFactors[band] * half;
			current = UpsampleDouble(current, width, height, delta, half, scale);
			width = delta.Width;
			height = delta.Height;
		}
		return current;
	}

	/// <summary>
	/// The band upsample of <see cref="Synthesize"/>, specialised for the shipped doubling: every
	/// sample is taken at <c>(x·0.5 − 0.25, y·0.5 − 0.25)</c>, so the fractional part of each axis
	/// only alternates between 0.75 (even) and 0.25 (odd). That makes the four Hermite weights and
	/// the four mirrored source indices constant for a whole row/column, which is what this hoists
	/// out of the inner loop. The arithmetic and the accumulation order are the reference's own
	/// (<see cref="SampleBicubic"/>), so the result is the same field — <see cref="SampleBicubic"/>
	/// stays as the oracle and the test compares the two sample for sample.
	/// </summary>
	internal static float[] UpsampleDouble(float[] current, int width, int height, DeltaBand delta, int half, float scale)
	{
		int destinationWidth = delta.Width;
		int destinationHeight = delta.Height;
		float[] next = new float[destinationWidth * destinationHeight];
		(int Offset, float W0, float W1, float W2, float W3, float Sum) phaseX0 = Phase(0f);
		(int Offset, float W0, float W1, float W2, float W3, float Sum) phaseX1 = Phase(1f);
		// Per destination column / row: the four Hermite weights and the four mirrored source indices.
		Span<float> wx = stackalloc float[4];
		Span<int> mx = stackalloc int[4];
		Span<float> wy = stackalloc float[4];
		Span<int> my = stackalloc int[4];
		for (int y = 0; y < destinationHeight; y++)
		{
			var py = (y & 1) == 0 ? phaseX0 : phaseX1;
			// Even index: floor(x/2 − 0.25) = x/2 − 1. Odd: floor((x−1)/2 + 0.25) = (x−1)/2.
			int baseY = (y & 1) == 0 ? (y >> 1) - 1 : (y - 1) >> 1;
			wy[0] = py.W0; wy[1] = py.W1; wy[2] = py.W2; wy[3] = py.W3;
			// The reference's taps are yi−1 .. yi+2 (terrain_compress.fx:83-88), i.e. from the floor
			// of the sample position minus one.
			my[0] = MirrorOnce(baseY - 1, height);
			my[1] = MirrorOnce(baseY, height);
			my[2] = MirrorOnce(baseY + 1, height);
			my[3] = MirrorOnce(baseY + 2, height);
			int rowBase = y * destinationWidth;
			for (int x = 0; x < destinationWidth; x++)
			{
				var px = (x & 1) == 0 ? phaseX0 : phaseX1;
				int baseX = (x & 1) == 0 ? (x >> 1) - 1 : (x - 1) >> 1;
				wx[0] = px.W0; wx[1] = px.W1; wx[2] = px.W2; wx[3] = px.W3;
				mx[0] = MirrorOnce(baseX - 1, width);
				mx[1] = MirrorOnce(baseX, width);
				mx[2] = MirrorOnce(baseX + 1, width);
				mx[3] = MirrorOnce(baseX + 2, width);
				float result = 0f;
				float wsum = 0f;
				for (int b = 0; b < 4; b++)
				{
					float wyb = wy[b];
					int row = my[b] * width;
					if (wyb == 0f)
					{
						continue;
					}
					for (int a = 0; a < 4; a++)
					{
						float w = wx[a] * wyb;
						result += w * current[row + mx[a]];
						wsum += w;
					}
				}
				float lo = wsum > 0f ? result / wsum : result;
				float hi = (delta.Samples[rowBase + x] - half) / scale;
				next[rowBase + x] = lo + hi;
			}
		}
		return next;
	}

	/// <summary>The four Hermite weights and their sum for one of the two fractional phases.</summary>
	private static (int Offset, float W0, float W1, float W2, float W3, float Sum) Phase(float parity)
	{
		// Even destination index: cx = x/2 - 0.25. Odd: cx = (x-1)/2 + 0.25. The base index is the
		// floor of cx, so it is one below the first tap; Phase reports only the fractional part.
		float fraction = parity == 0f ? 0.75f : 0.25f;
		float w0 = Hermite(MathF.Abs(-1f - fraction));
		float w1 = Hermite(MathF.Abs(-fraction));
		float w2 = Hermite(MathF.Abs(1f - fraction));
		float w3 = Hermite(MathF.Abs(2f - fraction));
		return (0, w0, w1, w2, w3, (w0 + w1 + w2 + w3));
	}

	/// <summary>terrain_compress.fx:56-73 GetMirrorOnceCoords.</summary>
	internal static int MirrorOnce(int c, int size)
	{
		c = Math.Abs(c);
		if (c >= size)
		{
			c = 2 * (size - 1) - c;
		}
		return Math.Clamp(c, 0, size - 1);
	}

	/// <summary>functions.fxh:1017-1050 GetBicubicWeight1D_Hermite, a = -0.5.</summary>
	internal static float Hermite(float x)
	{
		const float a = -0.5f;
		float x2 = x * x;
		float x3 = x * x2;
		if (x <= 1f)
		{
			return (a + 2f) * x3 - (a + 3f) * x2 + 1f;
		}
		if (x < 2f)
		{
			return a * x3 - 5f * a * x2 + 8f * a * x - 4f * a;
		}
		return 0f;
	}

	/// <summary>terrain_compress.fx:78-105 SampleBicubic.</summary>
	internal static float SampleBicubic(float[] grid, int width, int height, float cx, float cy)
	{
		int xi = (int)MathF.Floor(cx);
		int yi = (int)MathF.Floor(cy);
		float result = 0f;
		float wsum = 0f;
		for (int j = yi - 1; j <= yi + 2; j++)
		{
			float wy = Hermite(MathF.Abs(j - cy));
			int my = MirrorOnce(j, height);
			for (int i = xi - 1; i <= xi + 2; i++)
			{
				float w = Hermite(MathF.Abs(i - cx)) * wy;
				result += w * grid[my * width + MirrorOnce(i, width)];
				wsum += w;
			}
		}
		return wsum > 0f ? result / wsum : result;
	}
}
