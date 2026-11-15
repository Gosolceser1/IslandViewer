namespace IslandEditor.Sequence;

/// <summary>
/// <c>SequenceCore --island-files &lt;gameFolder&gt; [csv]</c> and
/// <c>--archive-files &lt;gameFolder&gt; [csv]</c>: both match the token without a length guard, so
/// a short invocation prints its own usage line and returns 2; otherwise they hand the folder and
/// optional CSV path to <see cref="IslandFileAudit"/>.
/// </summary>
internal static class IslandFileCommands
{
	/// <summary>Runs <c>--island-files</c>. <paramref name="args"/>[0] is <c>--island-files</c>.</summary>
	internal static int Run(string[] args)
	{
		if (args.Length < 2)
		{
			Console.WriteLine("usage: SequenceCore --island-files <gameFolder> [csv]");
			return 2;
		}
		return IslandFileAudit.Run(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null);
	}

	/// <summary>Runs <c>--archive-files</c>. <paramref name="args"/>[0] is <c>--archive-files</c>.</summary>
	internal static int RunByArchive(string[] args)
	{
		if (args.Length < 2)
		{
			Console.WriteLine("usage: SequenceCore --archive-files <gameFolder> [csv]");
			return 2;
		}
		return IslandFileAudit.RunByArchive(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null);
	}
}
