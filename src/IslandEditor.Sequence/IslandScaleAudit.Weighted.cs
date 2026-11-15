namespace IslandEditor.Sequence;

public static partial class IslandScaleAudit
{
	/// <summary>
	/// A measured value set kept as value→count, so a prop with hundreds of thousands of instances
	/// costs one entry per distinct world size instead of one per instance.
	/// </summary>
	private sealed class Weighted
	{
		private readonly Dictionary<float, long> _counts = new();

		public long Total { get; private set; }

		public int Distinct => _counts.Count;

		public float? Min => _counts.Count == 0 ? null : _counts.Keys.Min();

		public float? Max => _counts.Count == 0 ? null : _counts.Keys.Max();

		public float? Mean => Total == 0 ? null : (float)(_counts.Sum(entry => (double)entry.Key * entry.Value) / Total);

		public float? Median => Quantile(0.5f);

		public void Add(float value)
		{
			_counts[value] = _counts.GetValueOrDefault(value) + 1;
			Total++;
		}

		/// <summary>Nearest-rank quantile of the measured values.</summary>
		public float? Quantile(float q)
		{
			if (_counts.Count == 0)
			{
				return null;
			}
			long rank = (long)MathF.Round(q * (Total - 1), MidpointRounding.AwayFromZero);
			long seen = 0;
			foreach (KeyValuePair<float, long> entry in _counts.OrderBy(entry => entry.Key))
			{
				seen += entry.Value;
				if (seen > rank)
				{
					return entry.Key;
				}
			}
			return _counts.Keys.Max();
		}

		/// <summary>
		/// Equal-width buckets over the measured range. The edges are derived from the samples, not
		/// chosen: the audit reports the distribution it measured.
		/// </summary>
		public List<(float From, float To, long Count)> Histogram()
		{
			const int Buckets = 6;
			List<(float From, float To, long Count)> result = new();
			if (_counts.Count == 0)
			{
				return result;
			}
			float min = _counts.Keys.Min();
			float max = _counts.Keys.Max();
			if (max <= min)
			{
				result.Add((min, max, Total));
				return result;
			}
			float width = (max - min) / Buckets;
			long[] counts = new long[Buckets];
			foreach (KeyValuePair<float, long> entry in _counts)
			{
				int index = Math.Clamp((int)((entry.Key - min) / width), 0, Buckets - 1);
				counts[index] += entry.Value;
			}
			for (int i = 0; i < Buckets; i++)
			{
				result.Add((min + i * width, i == Buckets - 1 ? max : min + (i + 1) * width, counts[i]));
			}
			return result;
		}
	}
}
