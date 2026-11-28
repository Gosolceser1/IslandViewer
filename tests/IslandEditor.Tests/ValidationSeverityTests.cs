using IslandEditor.Viewer;
using Xunit;

using IslandEditor.Core.Logging;

namespace IslandEditor.Tests;

public class ValidationSeverityTests
{
	[Theory]
	[InlineData(0, LogLevel.Emergency, true)]
	[InlineData(1, LogLevel.Error, true)]
	[InlineData(2, LogLevel.Warning, false)]
	[InlineData(3, LogLevel.Info, false)]
	[InlineData(4, LogLevel.Debug, false)]
	public void FollowsTheD3D12SeverityEnum(int severity, LogLevel level, bool fails)
	{
		Assert.Equal(level, ValidationSeverity.ToLogLevel(severity));
		Assert.Equal(fails, ValidationSeverity.FailsValidation(severity));
	}
}
