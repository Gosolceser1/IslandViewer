namespace IslandEditor.Viewer;

public sealed partial class TerrainHeightPages
{
	/// <summary>
	/// Identity of one decoded height page — the unit the per-page terrain pass resolves, uses and
	/// then drops. Names the page by the shipped rd3d grid (<c>level/x x y.ctt</c>), not by an index,
	/// so a log line can refer to the same page a reader would open.
	/// </summary>
	public readonly record struct HeightPageKey(int Level, int X, int Y);

	// What the per-page pass actually held. The fields are synthesized one page at a time (a bounded
	// batch in parallel, because one page's synthesis is ~20 ms and serialising 2,600 of them is what
	// made the load 108 s), then released as soon as that page's vertices are resolved. The peak is
	// the number of fields resident at once, not the number of pages the island has.
	private readonly object _cacheGate = new();
	private readonly Dictionary<Page, LinkedListNode<(Page Page, float[] Field)>> _cache = new();
	private readonly LinkedList<(Page Page, float[] Field)> _lru = new();
	private int _residentCount;
	private int _residentPeak;
	private long _synthesizedCount;

	/// <summary>Synthesized fields currently held. Zero between pages once the pass released them.</summary>
	internal int ResidentCount
	{
		get
		{
			lock (_cacheGate)
			{
				return _cache.Count;
			}
		}
	}

	/// <summary>Largest number of synthesized fields held at one time during the build.</summary>
	internal int ResidentPeak => Volatile.Read(ref _residentPeak);

	/// <summary>How many times <see cref="Synthesized"/> actually ran the shipped kernel (a cache miss).</summary>
	internal long SynthesizedCount => Interlocked.Read(ref _synthesizedCount);

	/// <summary>
	/// Synthesizes the page's field if it is not resident. Safe to call from parallel callers; the
	/// caller later calls <see cref="Release"/> when that page's vertices are resolved.
	/// </summary>
	internal void Preload(HeightPageKey key)
	{
		if (_byKey.TryGetValue((key.Level, key.X, key.Y), out Page? page))
		{
			Synthesized(page);
		}
	}

	/// <summary>
	/// Drops one page's synthesized field. The decoded page record (the shipped base grid and quantised
	/// bands) stays: it is the shipped data, not a derived field, and re-synthesizing it is
	/// deterministic. This is what makes the per-page pass' residency one page instead of every page.
	/// </summary>
	internal void Release(HeightPageKey key)
	{
		if (!_byKey.TryGetValue((key.Level, key.X, key.Y), out Page? page))
		{
			return;
		}
		lock (_cacheGate)
		{
			if (_cache.TryGetValue(page, out LinkedListNode<(Page Page, float[] Field)>? node))
			{
				_lru.Remove(node);
				_cache.Remove(page);
				_residentCount = _cache.Count;
			}
		}
	}

	/// <summary>Drops every synthesized field. Called once after the terrain build has resolved every vertex.</summary>
	internal void ReleaseAll()
	{
		lock (_cacheGate)
		{
			_cache.Clear();
			_lru.Clear();
			_residentCount = 0;
		}
	}

	private float[] Synthesized(Page page)
	{
		lock (_cacheGate)
		{
			if (_cache.TryGetValue(page, out LinkedListNode<(Page Page, float[] Field)>? hit))
			{
				_lru.Remove(hit);
				_lru.AddFirst(hit);
				return hit.Value.Field;
			}
		}
		// Synthesize outside the lock so parallel callers (a preload batch) do not serialise.
		float[] field = page.Synthesize();
		Interlocked.Increment(ref _synthesizedCount);
		lock (_cacheGate)
		{
			if (_cache.TryGetValue(page, out LinkedListNode<(Page Page, float[] Field)>? raced))
			{
				return raced.Value.Field;
			}
			LinkedListNode<(Page Page, float[] Field)> node = _lru.AddFirst((page, field));
			_cache[page] = node;
			_residentCount = _cache.Count;
			if (_residentCount > _residentPeak)
			{
				Volatile.Write(ref _residentPeak, _residentCount);
			}
			return field;
		}
	}

	/// <summary>
	/// Diagnostic only: synthesizes every page so the agreement report can sample the whole island.
	/// This is the old pre-warm path, kept behind <c>--height-agreement</c> because that report is how
	/// the shipped height quantisation was validated; it is no longer part of the load path (the
	/// per-page pass synthesizes each page exactly when it resolves that page's vertices).
	/// </summary>
	public void SynthesizeAll()
	{
		var clock = System.Diagnostics.Stopwatch.StartNew();
		Parallel.ForEach(_pages, page => Synthesized(page));
		long bytes = _pages.Sum(page => (long)page.Width * page.Height * sizeof(float));
		Console.WriteLine($"heights  diagnostic: {_pages.Count} page(s) synthesized in {clock.ElapsedMilliseconds} ms on {Environment.ProcessorCount} thread(s); {bytes / (1024.0 * 1024.0):0} MiB held for the agreement report (--height-agreement)");
	}
}
