namespace IslandEditor.Sequence;

/// <summary>
/// <c>SequenceCore --shader-audit &lt;gameFolder&gt; [entryPoint ...] [--csv &lt;path&gt;]</c>:
/// parses the entry-point/option arguments and hands them to <see cref="ShaderAudit"/>. The
/// command owns its own argument parsing; <c>Main</c> only matches the token and guards the
/// argument count, so a one-argument invocation still falls through to the default path.
/// </summary>
internal static class ShaderAuditCommand
{
	/// <summary>Runs the command. <paramref name="args"/>[0] is <c>--shader-audit</c>.</summary>
	internal static int Run(string[] args)
	{
		string? csv = null;
		List<string> entries = new();
		for (int i = 2; i < args.Length; i++)
		{
			if (string.Equals(args[i], "--csv", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
			{
				csv = args[++i];
			}
			else
			{
				entries.Add(args[i]);
			}
		}
		if (entries.Count == 0)
		{
			entries.Add("vsWaterFFT");
			entries.Add("psWaterFFT");
		}
		return ShaderAudit.Run(Path.GetFullPath(args[1]), csv, entries);
	}
}
