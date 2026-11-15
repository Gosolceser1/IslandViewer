using System.Globalization;

namespace IslandEditor.Sequence;

/// <summary>
/// <c>SequenceCore --xml-audit &lt;gameFolder&gt; [csv] [archiveIndex]</c>: parses the optional
/// CSV path and archive-index filter and hands them to <see cref="XmlAudit"/>. The token match has
/// no length guard, so a bare <c>--xml-audit</c> prints its own usage line and returns 2.
/// </summary>
internal static class XmlAuditCommand
{
	/// <summary>Runs the command. <paramref name="args"/>[0] is <c>--xml-audit</c>.</summary>
	internal static int Run(string[] args)
	{
		if (args.Length < 2)
		{
			Console.WriteLine("usage: SequenceCore --xml-audit <gameFolder> [csv] [archiveIndex]");
			return 2;
		}
		int? archive = null;
		string? csv = args.Length > 2 ? args[2] : null;
		if (args.Length == 3 && int.TryParse(args[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int bareIndex))
		{
			// `--xml-audit <game> 5` reads naturally as the archive index; do not write a CSV
			// file literally named 5.
			archive = bareIndex;
			csv = null;
		}
		if (args.Length > 3)
		{
			// A mistyped filter must not silently run the whole install.
			if (!int.TryParse(args[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int archiveIndex))
			{
				Console.WriteLine($"invalid archive index '{args[3]}' — usage: SequenceCore --xml-audit <gameFolder> [csv] [archiveIndex]");
				return 2;
			}
			archive = archiveIndex;
		}
		return XmlAudit.Run(Path.GetFullPath(args[1]), csv, archive);
	}
}
