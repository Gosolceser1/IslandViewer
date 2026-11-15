namespace IslandEditor.Viewer;

/// <summary>
/// Holds GPU objects that are no longer used by new frames until the fence shows every frame that
/// could reference them has finished (docs/process/ENGINEERING-STANDARDS.md section 4). Owned by the render
/// thread; not synchronized.
/// </summary>
internal sealed class GpuRetirementQueue
{
	private readonly Queue<(IDisposable Item, ulong Fence)> _pending = new();

	public int Count => _pending.Count;

	/// <summary>Retires <paramref name="item"/>; <paramref name="lastSignaled"/> is the newest fence value already submitted.</summary>
	public void Retire(IDisposable item, ulong lastSignaled) => _pending.Enqueue((item, lastSignaled));

	/// <summary>Releases everything whose fence the GPU has reached. Fence values only grow, so this stops at the first that has not.</summary>
	public void Collect(ulong completed)
	{
		while (_pending.Count > 0 && _pending.Peek().Fence <= completed)
		{
			_pending.Dequeue().Item.Dispose();
		}
	}

	/// <summary>Releases everything. Only for a caller that has already waited for the GPU.</summary>
	public void ReleaseAll() => Collect(ulong.MaxValue);
}
