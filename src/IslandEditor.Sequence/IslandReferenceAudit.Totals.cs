namespace IslandEditor.Sequence;

public static partial class IslandReferenceAudit
{
	// ------------------------------------------------------------------ totals

	private sealed class KindTotals
	{
		public int Total { get; private set; }

		public int Resolved { get; private set; }

		public int Unresolved => Total - Resolved;

		public List<string> Samples { get; } = new();

		public void Add(string value, bool resolved)
		{
			Total++;
			if (resolved)
			{
				Resolved++;
			}
			else if (Samples.Count < 5)
			{
				Samples.Add(value);
			}
		}

		public void Add(KindTotals other)
		{
			Total += other.Total;
			Resolved += other.Resolved;
			foreach (string sample in other.Samples)
			{
				if (Samples.Count < 5)
				{
					Samples.Add(sample);
				}
			}
		}
	}

	private sealed class Totals
	{
		public Dictionary<string, KindTotals> Rows { get; } = new(StringComparer.Ordinal);

		/// <summary>Every unresolved (kind, value) with its occurrence count, for the unresolved CSV.</summary>
		public Dictionary<(string Kind, string Value), int> Unresolved { get; } = new();

		public void Add(string kind, KindTotals value)
		{
			if (!Rows.TryGetValue(kind, out KindTotals? totals))
			{
				totals = new KindTotals();
				Rows[kind] = totals;
			}
			totals.Add(value);
		}

		public void NoteUnresolved(string kind, string value)
		{
			Unresolved[(kind, value)] = Unresolved.GetValueOrDefault((kind, value)) + 1;
		}
	}
}
