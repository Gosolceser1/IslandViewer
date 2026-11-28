using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// Meaning of <c>D3D12_MESSAGE.Severity</c> (<c>d3d12sdklayers.h</c>, <c>D3D12_MESSAGE_SEVERITY</c>:
/// CORRUPTION 0, ERROR 1, WARNING 2, INFO 3, MESSAGE 4).
/// </summary>
internal static class ValidationSeverity
{
	public static LogLevel ToLogLevel(int severity) => severity switch
	{
		0 => LogLevel.Emergency,
		1 => LogLevel.Error,
		2 => LogLevel.Warning,
		3 => LogLevel.Info,
		_ => LogLevel.Debug,
	};

	/// <summary>True for CORRUPTION and ERROR, the severities that fail a validation gate.</summary>
	public static bool FailsValidation(int severity) => severity <= 1;
}
