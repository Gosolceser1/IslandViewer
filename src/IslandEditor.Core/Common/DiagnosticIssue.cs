namespace IslandEditor.Core.Common;

public sealed record DiagnosticIssue(DiagnosticSeverity Severity, string Area, string Code, string Title, string Detail, string Fix, string? Reference = null, int Count = 1, string? Verify = null)
{
	public string Line => $"[{Area}] {Code} x{Count}: {Title} | {Detail} | fix: {Fix}" + ((Reference == null) ? string.Empty : (" | see: " + Reference)) + ((Verify == null) ? string.Empty : (" | verify: " + Verify));
}
