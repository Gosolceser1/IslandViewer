namespace IslandEditor.Sequence;

/// <summary>
/// Bounded CPU-side residency for decoded island pages. The renderer may hold a page only until it
/// has been uploaded; this cache is the test stand-in for that window, so the sequence can prove
/// that streaming keeps a fixed budget instead of growing with the island.
///
/// Eviction is LRU over the pages the LOD rule does <b>not</b> require. The engine evicts the pages
/// whose level fails <c>(baseRes &lt;&lt; level) * scale + 0.5 &gt;= 128</c> and keeps the ones it
/// requires (0x14f9937f0, ENGINE-STREAMING.md §4.4); a coarse page leaving the working set is what
/// that rule selects. When every resident page is required, the cache falls back to plain LRU, which
/// is the engine's own behaviour under pressure.
///
/// A single page larger than the whole budget is served but not retained, and is counted as oversized
/// rather than silently breaking the budget.
/// </summary>
public sealed class PageResidency(long budgetBytes, int? requiredThroughLevel = null)
{
	private sealed record Entry(string Key, byte[] Bytes, int Level);

	private readonly Dictionary<string, LinkedListNode<Entry>> _index = new(StringComparer.Ordinal);

	private readonly LinkedList<Entry> _lru = new();

	public long BudgetBytes { get; } = budgetBytes;

	public long ResidentBytes { get; private set; }

	public long PeakResidentBytes { get; private set; }

	public int ResidentPages => _lru.Count;

	public int PeakResidentPages { get; private set; }

	public int Hits { get; private set; }

	public int Misses { get; private set; }

	public int Evictions { get; private set; }

	public int Oversized { get; private set; }

	public bool TryGet(string key, out byte[] bytes)
	{
		if (_index.TryGetValue(key, out LinkedListNode<Entry>? node))
		{
			_lru.Remove(node);
			_lru.AddFirst(node);
			Hits++;
			bytes = node.Value.Bytes;
			return true;
		}
		Misses++;
		bytes = [];
		return false;
	}

	public void Add(string key, byte[] bytes, int level = 0)
	{
		if (_index.TryGetValue(key, out LinkedListNode<Entry>? existing))
		{
			ResidentBytes -= existing.Value.Bytes.Length;
			_lru.Remove(existing);
			_index.Remove(key);
		}
		if (bytes.Length > BudgetBytes)
		{
			Oversized++;
			return;
		}
		while (ResidentBytes + bytes.Length > BudgetBytes && _lru.Last is { } last)
		{
			LinkedListNode<Entry> victim = EvictionVictim(last);
			ResidentBytes -= victim.Value.Bytes.Length;
			_index.Remove(victim.Value.Key);
			_lru.Remove(victim);
			Evictions++;
		}
		LinkedListNode<Entry> node = _lru.AddFirst(new Entry(key, bytes, level));
		_index[key] = node;
		ResidentBytes += bytes.Length;
		if (ResidentBytes > PeakResidentBytes)
		{
			PeakResidentBytes = ResidentBytes;
		}
		if (_lru.Count > PeakResidentPages)
		{
			PeakResidentPages = _lru.Count;
		}
	}

	/// <summary>
	/// The entry to drop: the least-recently-used page whose level is coarser than the required set,
	/// or the least-recently-used page when every resident page is required. Walks from the LRU end so
	/// recency still decides among equals.
	/// </summary>
	private LinkedListNode<Entry> EvictionVictim(LinkedListNode<Entry> last)
	{
		if (requiredThroughLevel is not { } required)
		{
			return last;
		}
		for (LinkedListNode<Entry>? node = last; node != null; node = node.Previous)
		{
			if (node.Value.Level > required)
			{
				return node;
			}
		}
		return last;
	}

	public void Clear()
	{
		_index.Clear();
		_lru.Clear();
		ResidentBytes = 0;
	}
}
