namespace IslandEditor.Sequence;

public static partial class IslandScaleAudit
{
	/// <summary>World-size aggregate for one prop across every instance of it on every island.</summary>
	private sealed class PropWorld
	{
		public long Count { get; private set; }

		public Weighted Heights { get; } = new();

		public Weighted Footprints { get; } = new();

		public float? MinFraction { get; private set; }

		public float? MaxFraction { get; private set; }

		private double _fractionSum;

		private long _fractionCount;

		public float? MeanFraction => _fractionCount == 0 ? null : (float)(_fractionSum / _fractionCount);

		/// <summary>World height per island world size, so the same prop can be compared across frames.</summary>
		public Dictionary<float, (double HeightSum, long Count)> ByWorldSize { get; } = new();

		public void Add(float scaleX, float scaleY, float scaleZ, float extentX, float extentY, float extentZ, float? worldSize)
		{
			Count++;
			float height = extentY * MathF.Abs(scaleY);
			Heights.Add(height);
			Footprints.Add(MathF.Max(extentX * MathF.Abs(scaleX), extentZ * MathF.Abs(scaleZ)));
			if (worldSize is { } ws && ws > 0f)
			{
				float fraction = height / ws;
				MinFraction = MinFraction is { } low ? MathF.Min(low, fraction) : fraction;
				MaxFraction = MaxFraction is { } high ? MathF.Max(high, fraction) : fraction;
				_fractionSum += fraction;
				_fractionCount++;
				(double sum, long count) = ByWorldSize.GetValueOrDefault(ws);
				ByWorldSize[ws] = (sum + height, count + 1);
			}
		}
	}

	/// <summary>Per-prop-file scale census across islands, so the world-size test can pick by occurrence.</summary>
	private sealed class PropAggregate
	{
		public int Instances { get; private set; }

		public HashSet<string> Islands { get; } = new(StringComparer.OrdinalIgnoreCase);

		public Dictionary<(float X, float Y, float Z), int> Scales { get; } = new();

		public void Add(string island, float? worldSize, (float X, float Y, float Z) scale)
		{
			Instances++;
			Islands.Add(island);
			Scales[scale] = Scales.GetValueOrDefault(scale) + 1;
		}
	}

	/// <summary>Population-wide counters filled while the islands are read.</summary>
	private sealed class Population
	{
		public long PropInstances { get; set; }

		public long PropFiniteComponents { get; set; }

		public int PropNonFinite { get; set; }

		public int PropOutOfRangeIndex { get; set; }

		public HashSet<string> PropOutsideIslands { get; } = new(StringComparer.OrdinalIgnoreCase);

		public int[] PropHistogram { get; } = new int[HistogramLabels.Length];

		public long Placements { get; set; }

		public long PlacementFiniteComponents { get; set; }

		public int PlacementScaled { get; set; }

		public int PlacementMissingScale { get; set; }

		public int PlacementMalformedScale { get; set; }

		public int[] PlacementHistogram { get; } = new int[HistogramLabels.Length];

		public List<string> MalformedSamples { get; } = new();

		/// <summary>Placements whose parsed scale is larger than <see cref="OutlierMagnitude"/> on an axis.</summary>
		public List<string> OutlierSamples { get; } = new();

		public int OutlierScaled { get; set; }

		/// <summary>Placements whose scale ships as a raw 24-hex-digit float3 payload.</summary>
		public int HexFormPlacements { get; set; }

		/// <summary>Of those, how many the shipped reader decodes differently from the file's bytes.</summary>
		public int HexFormMisread { get; set; }

		public List<string> HexFormSamples { get; } = new();
	}
}
