namespace IslandEditor.Sequence;

/// <summary>
/// <c>--water-audit</c>, <c>--waterfalls</c> and <c>--water-splines</c>: thin delegates whose
/// argument-count guard and token match stay in <c>Main</c> (guard style A); each keeps the exact
/// path normalisation and optional-argument expressions of its original branch.
/// </summary>
internal static class WaterCommands
{
	/// <summary>Runs <c>--water-audit &lt;gameFolder&gt; [csv] [islandFilter]</c>.</summary>
	internal static int Audit(string[] args)
	{
		return IslandWaterAudit.Run(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null, args.Length > 3 ? args[3] : null);
	}

	/// <summary>Runs <c>--water-read &lt;gameFolder&gt; [json]</c>.</summary>
	internal static int FullRead(string[] args)
	{
		return WaterFullRead.Run(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null);
	}

	/// <summary>Runs <c>--waterfalls &lt;gameFolder&gt; [csv]</c>.</summary>
	internal static int Waterfalls(string[] args)
	{
		// The shipped waterfall effect data: every *waterfall* .cfg, the .rdp documents it names,
		// their decoded streams, and how many islands place one.
		return WaterfallEffectAudit.Run(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null);
	}

	/// <summary>Runs <c>--water-splines &lt;gameFolder&gt; &lt;reportPath&gt; [islandFilter]</c>.</summary>
	internal static int Splines(string[] args)
	{
		return IslandWaterSplines.Run(Path.GetFullPath(args[1]), Path.GetFullPath(args[2]), args.Length > 3 ? args[3] : null);
	}
}
