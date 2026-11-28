using System;
using System.Threading;
using Vortice.Direct3D12;

namespace IslandEditor.Rendering;

/// <summary>
/// One fence and the monotonic value that goes with it: the single owner of the GPU wait primitive.
/// The value is incremented only by <see cref="Signal"/>, so a caller can wait on exactly the value it
/// submitted instead of re-reading a field that a later submit may already have advanced.
/// </summary>
internal sealed class GpuFence : IDisposable
{
	private readonly ID3D12Fence _fence;
	private readonly AutoResetEvent _event = new(false);
	private ulong _value;

	public GpuFence(ID3D12Device device)
	{
		_fence = device.CreateFence(0, FenceFlags.None);
	}

	public ulong CompletedValue => _fence.CompletedValue;

	/// <summary>The last value submitted, for bookkeeping that retires resources against the current submission.</summary>
	public ulong Value => _value;

	/// <summary>Submits a signal on the queue and returns the value to wait on.</summary>
	public ulong Signal(ID3D12CommandQueue queue)
	{
		ulong value = ++_value;
		queue.Signal(_fence, value);
		return value;
	}

	public bool IsComplete(ulong value) => _fence.CompletedValue >= value;

	/// <summary>Waits without a deadline (the GPU must finish; used for readbacks and shutdown).</summary>
	public void Wait(ulong value)
	{
		if (_fence.CompletedValue >= value)
		{
			return;
		}
		_fence.SetEventOnCompletion(value, _event);
		_event.WaitOne();
	}

	/// <summary>Waits with a deadline; a queue that never signals is reported, not waited on forever.</summary>
	public void Wait(ulong value, int timeoutMilliseconds)
	{
		if (_fence.CompletedValue >= value)
		{
			return;
		}
		_fence.SetEventOnCompletion(value, _event);
		if (!_event.WaitOne(timeoutMilliseconds))
		{
			throw new TimeoutException($"the GPU did not reach fence {value} within {timeoutMilliseconds} ms (completed {_fence.CompletedValue}); the device is lost or the queue never signalled");
		}
	}

	public void Dispose()
	{
		_event.Dispose();
		_fence.Dispose();
	}
}
