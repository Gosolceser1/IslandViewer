using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>Retired GPU objects outlive every frame that could still reference them.</summary>
public class GpuRetirementQueueTests
{
	private sealed class Probe : IDisposable
	{
		public int Disposed;

		public void Dispose() => Disposed++;
	}

	[Fact]
	public void NothingIsReleasedBeforeTheFenceIsReached()
	{
		GpuRetirementQueue queue = new();
		Probe item = new();
		queue.Retire(item, lastSignaled: 10);
		queue.Collect(completed: 9);
		Assert.Equal(0, item.Disposed);
		Assert.Equal(1, queue.Count);
	}

	[Fact]
	public void ReleasedExactlyOnceWhenTheFenceIsReached()
	{
		GpuRetirementQueue queue = new();
		Probe item = new();
		queue.Retire(item, 10);
		queue.Collect(10);
		queue.Collect(11);
		Assert.Equal(1, item.Disposed);
		Assert.Equal(0, queue.Count);
	}

	[Fact]
	public void ReleasesOnlyTheItemsTheGpuHasFinished()
	{
		GpuRetirementQueue queue = new();
		Probe older = new(), newer = new();
		queue.Retire(older, 5);
		queue.Retire(newer, 6);
		queue.Collect(5);
		Assert.Equal(1, older.Disposed);
		Assert.Equal(0, newer.Disposed);
	}

	[Fact]
	public void ReleaseAllEmptiesTheQueue()
	{
		GpuRetirementQueue queue = new();
		Probe item = new();
		queue.Retire(item, 100);
		queue.ReleaseAll();
		Assert.Equal(1, item.Disposed);
		Assert.Equal(0, queue.Count);
	}
}
