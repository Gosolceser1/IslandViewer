using System;
using System.Numerics;
using IslandEditor.Core.Models;

namespace IslandEditor.Core.Terrain;

public sealed class QuantizedDeltaLevel
{
	public int Width { get; set; }

	public int Height { get; set; }

	public int? ScaleFactor { get; set; }

	public int? QuantBits { get; set; }

	[field: SnapshotByReference]
	public byte[] RawData { get; set; } = Array.Empty<byte>();

	[field: SnapshotByReference]
	public int[] QuantizedSamples { get; set; } = Array.Empty<int>();

	public int EffectiveQuantBits => QuantBits ?? QuantBitsFor(QuantizedSamples);

	public static int QuantBitsFor(ReadOnlySpan<int> samples)
	{
		int num = 0;
		ReadOnlySpan<int> readOnlySpan = samples;
		for (int i = 0; i < readOnlySpan.Length; i++)
		{
			int num2 = readOnlySpan[i];
			if (num2 > num)
			{
				num = num2;
			}
		}
		return (num <= 0) ? 1 : (BitOperations.Log2((uint)num) + 1);
	}
}
