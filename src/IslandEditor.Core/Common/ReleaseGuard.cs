using System;
using System.Threading;

namespace IslandEditor.Core.Common;

public sealed class ReleaseGuard
{
	private const int Live = 0;

	private const int Requested = 1;

	private const int Released = 2;

	private int _activeCalls;

	private int _state;

	public int ActiveCalls => Volatile.Read(in _activeCalls);

	public bool IsReleaseRequested => Volatile.Read(in _state) != 0;

	public bool IsReleased => Volatile.Read(in _state) == 2;

	public void Enter()
	{
		Interlocked.Increment(ref _activeCalls);
	}

	public bool Exit()
	{
		int num = Interlocked.Decrement(ref _activeCalls);
		if (num < 0)
		{
			throw new InvalidOperationException("ReleaseGuard.Exit without a matching Enter.");
		}
		return num == 0 && Interlocked.CompareExchange(ref _state, 2, 1) == 1;
	}

	public bool RequestRelease()
	{
		if (Interlocked.CompareExchange(ref _state, 1, 0) != 0)
		{
			return false;
		}
		return Volatile.Read(in _activeCalls) == 0 && Interlocked.CompareExchange(ref _state, 2, 1) == 1;
	}
}
