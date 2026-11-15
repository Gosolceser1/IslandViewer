using IslandEditor.Sequence;

namespace IslandEditor.Tests;

/// <summary>
/// <see cref="PageResidency"/> eviction. The engine evicts the pages the LOD rule does not require
/// and keeps the ones it does (0x14f9937f0, ENGINE-STREAMING.md §4.4); a plain LRU would drop a
/// required page under pressure.
/// </summary>
public class PageResidencyTests
{
	private static byte[] Page(int bytes) => new byte[bytes];

	[Fact]
	public void WithoutARuleItEvictsLeastRecentlyUsed()
	{
		PageResidency cache = new(budgetBytes: 30);
		cache.Add("a", Page(10));
		cache.Add("b", Page(10));
		cache.Add("c", Page(10));

		cache.Add("d", Page(10));   // needs room: one of a/b/c must go

		Assert.False(cache.TryGet("a", out _));      // the oldest
		Assert.True(cache.TryGet("b", out _));
		Assert.True(cache.TryGet("c", out _));
		Assert.True(cache.TryGet("d", out _));
	}

	[Fact]
	public void CoarsePageIsEvictedBeforeARequiredOne()
	{
		// Required set is levels 0..1, so level 2 is the one the LOD rule does not require.
		PageResidency cache = new(budgetBytes: 30, requiredThroughLevel: 1);
		cache.Add("fine", Page(10), level: 0);      // required, and the oldest
		cache.Add("coarse", Page(10), level: 2);    // not required
		cache.Add("fine2", Page(10), level: 1);     // required

		cache.Add("new", Page(10));

		Assert.True(cache.TryGet("fine", out _));    // oldest, but required -> kept
		Assert.False(cache.TryGet("coarse", out _)); // not required -> evicted
		Assert.True(cache.TryGet("fine2", out _));
		Assert.True(cache.TryGet("new", out _));
	}

	[Fact]
	public void FallsBackToLruWhenEverythingIsRequired()
	{
		PageResidency cache = new(budgetBytes: 30, requiredThroughLevel: 4);
		cache.Add("a", Page(10), level: 0);
		cache.Add("b", Page(10), level: 3);
		cache.Add("c", Page(10), level: 4);

		cache.Add("d", Page(10));

		Assert.False(cache.TryGet("a", out _));      // all required -> plain LRU again
		Assert.True(cache.TryGet("b", out _));
		Assert.True(cache.TryGet("c", out _));
		Assert.True(cache.TryGet("d", out _));
	}

	[Fact]
	public void OversizedPageIsNotRetainedAndDoesNotBreakTheBudget()
	{
		PageResidency cache = new(budgetBytes: 30);
		cache.Add("huge", Page(40));

		Assert.Equal(1, cache.Oversized);
		Assert.Equal(0, cache.ResidentBytes);
		Assert.False(cache.TryGet("huge", out _));
	}
}
