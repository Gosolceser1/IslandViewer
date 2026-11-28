using System;

namespace IslandEditor.Core.Performance;

public sealed class FenceWaitMeter
{
	private readonly TimeSpan _interval;

	private TimeSpan? _windowStart;

	private int _frames;

	private double _waitTotal;

	private double _waitMax;

	private double _frameTotal;

	private double _frameMax;

	public FenceWaitMeter(TimeSpan interval)
	{
		if (interval <= TimeSpan.Zero)
		{
			throw new ArgumentOutOfRangeException(nameof(interval));
		}
		_interval = interval;
	}

	public FenceWaitReport? Record(double waitMilliseconds, double frameMilliseconds, TimeSpan now)
	{
		TimeSpan valueOrDefault = _windowStart.GetValueOrDefault();
		if (!_windowStart.HasValue)
		{
			valueOrDefault = now;
			_windowStart = valueOrDefault;
		}
		_frames++;
		_waitTotal += waitMilliseconds;
		_waitMax = Math.Max(_waitMax, waitMilliseconds);
		_frameTotal += frameMilliseconds;
		_frameMax = Math.Max(_frameMax, frameMilliseconds);
		TimeSpan timeSpan = now - _windowStart.Value;
		if (timeSpan < _interval)
		{
			return null;
		}
		FenceWaitReport value = new FenceWaitReport(_frames, timeSpan, _waitTotal / (double)_frames, _waitMax, _frameTotal / (double)_frames, _frameMax);
		_windowStart = now;
		_frames = 0;
		_waitTotal = (_waitMax = (_frameTotal = (_frameMax = 0.0)));
		return value;
	}
}
