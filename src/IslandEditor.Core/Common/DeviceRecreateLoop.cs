using System;

namespace IslandEditor.Core.Common;

public static class DeviceRecreateLoop
{
	public const int Attempts = 5;

	public static TimeSpan FirstDelay => TimeSpan.FromSeconds(1L);

	public static bool KeepsRetrying(int attemptsDone)
	{
		return attemptsDone < 5;
	}

	public static TimeSpan DelayBefore(int attempt)
	{
		return FirstDelay * Math.Clamp(attempt, 1, 5);
	}
}
