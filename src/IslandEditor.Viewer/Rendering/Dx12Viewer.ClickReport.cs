using System.Text;
using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// Every Object Info report (click, jump, focus) is appended in full to <c>clicks.txt</c> in the run folder, and one
/// log line names it with its check counts, so a click can be verified from the run's own files without a screenshot.
/// </summary>
public sealed partial class Dx12Viewer
{
	private int _clickReports;

	private void WriteClickReport(IReadOnlyList<InfoEntry> entries)
	{
		_clickReports++;
		string title = entries.FirstOrDefault(entry => entry.Kind == InfoLineKind.Title).Term ?? "(untitled)";
		int ok = entries.Count(entry => entry.Kind == InfoLineKind.Ok);
		int warn = entries.Count(entry => entry.Kind == InfoLineKind.Warn);
		int error = entries.Count(entry => entry.Kind == InfoLineKind.Error);
		StringBuilder text = new();
		text.AppendLine(FormattableString.Invariant($"===== click {_clickReports} at {DateTime.Now:HH:mm:ss.fff}: {title} | ok {ok}, warn {warn}, error {error}"));
		foreach (InfoEntry entry in entries)
		{
			text.AppendLine(entry.Kind switch
			{
				InfoLineKind.Title => $"# {entry.Term}  {entry.Value}",
				InfoLineKind.Section => $"-- {entry.Term}",
				InfoLineKind.Field => $"   {entry.Term}: {entry.Value}",
				InfoLineKind.Ok => $"   [OK]    {entry.Term} [{entry.Stage}] {entry.Value}",
				InfoLineKind.Warn => $"   [WARN]  {entry.Term} [{entry.Stage}] {entry.Value}",
				InfoLineKind.Error => $"   [ERROR] {entry.Term} [{entry.Stage}] {entry.Value}",
				_ => $"   {entry.Term} {entry.Value}",
			});
		}
		string? folder = Log.RunDirectory;
		string where = "(no run folder)";
		if (folder != null)
		{
			where = Path.Combine(folder, "clicks.txt");
			try
			{
				File.AppendAllText(where, text.ToString());
			}
			catch (IOException exception)
			{
				where = $"(clicks.txt not written: {exception.Message})";
			}
		}
		Console.WriteLine(FormattableString.Invariant($"click    report {_clickReports}: {title} - {ok} ok, {warn} warning(s), {error} error(s), {entries.Count} row(s) -> {where}"));
	}
}
