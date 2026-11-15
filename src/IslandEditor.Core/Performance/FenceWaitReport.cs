using System;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace IslandEditor.Core.Performance;

public readonly record struct FenceWaitReport(int Frames, TimeSpan Window, double AverageWaitMs, double MaxWaitMs, double AverageFrameMs, double MaxFrameMs)
{
	public double WaitShare => (AverageFrameMs <= 0.0) ? 0.0 : Math.Clamp(AverageWaitMs / AverageFrameMs, 0.0, 1.0);

	public override string ToString()
	{
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		InlineArray7<object> buffer = default(InlineArray7<object>);
		buffer[0] = Frames;
		buffer[1] = Window.TotalSeconds;
		buffer[2] = AverageWaitMs;
		buffer[3] = MaxWaitMs;
		buffer[4] = AverageFrameMs;
		buffer[5] = MaxFrameMs;
		buffer[6] = WaitShare;
		return string.Format((IFormatProvider?)invariantCulture, "{0} frames in {1:F1} s, wait avg {2:F2} ms max {3:F2} ms, frame avg {4:F2} ms max {5:F2} ms, wait share {6:P0}", (ReadOnlySpan<object?>)buffer);
	}
}
