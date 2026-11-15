namespace IslandEditor.Sequence;

/// <summary>
/// The thin audit delegates: <c>--linkage</c>, <c>--managers</c>, <c>--corpus</c>,
/// <c>--island-audit</c>, <c>--island-data-audit</c>, <c>--scale-audit</c>,
/// <c>--editor-level-audit</c>, <c>--island-refs</c>, <c>--validate-island</c>, <c>--sessions</c>,
/// <c>--names</c> and <c>--verify-all</c>. Their argument-count guard and token match stay in
/// <c>Main</c> (guard style A); each method keeps the exact path normalisation and optional-argument
/// expressions of its original branch.
/// </summary>
internal static class AuditCommands
{
	/// <summary>Runs <c>--linkage &lt;gameFolder&gt; [csv]</c>.</summary>
	internal static int Linkage(string[] args)
	{
		return LinkageAudit.Run(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null);
	}

	/// <summary>Runs <c>--managers &lt;gameFolder&gt; [csv]</c>.</summary>
	internal static int Managers(string[] args)
	{
		return ManagerCatalog.Run(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null);
	}

	/// <summary>Runs <c>--corpus &lt;gameFolder&gt; [csv]</c>.</summary>
	internal static int Corpus(string[] args)
	{
		return IslandCorpus.Run(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null);
	}

	/// <summary>Runs <c>--island-audit &lt;gameFolder&gt; [csv] [islandFilter]</c>.</summary>
	internal static int IslandAudit(string[] args)
	{
		return IslandGeometryAudit.Run(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null, args.Length > 3 ? args[3] : null);
	}

	/// <summary>Runs <c>--island-data-audit &lt;gameFolder&gt; &lt;reportPath&gt; [islandFilter]</c>.</summary>
	internal static int IslandData(string[] args)
	{
		return IslandDataAudit.Run(Path.GetFullPath(args[1]), Path.GetFullPath(args[2]), args.Length > 3 ? args[3] : null);
	}

	/// <summary>Runs <c>--scale-audit &lt;gameFolder&gt; [csv] [islandFilter]</c>.</summary>
	internal static int ScaleAudit(string[] args)
	{
		return IslandScaleAudit.Run(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null, args.Length > 3 ? args[3] : null);
	}

	/// <summary>Runs <c>--editor-level-audit &lt;gameFolder&gt; [csv] [islandFilter]</c>.</summary>
	internal static int EditorLevel(string[] args)
	{
		return EditorLevelAudit.Run(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null, args.Length > 3 ? args[3] : null);
	}

	/// <summary>Runs <c>--island-refs &lt;gameFolder&gt; [csv] [islandFilter]</c>.</summary>
	internal static int IslandRefs(string[] args)
	{
		return IslandReferenceAudit.Run(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null, args.Length > 3 ? args[3] : null);
	}

	/// <summary>Runs <c>--validate-island &lt;gameFolder&gt; &lt;reportPath&gt; [islandFilter]</c>.</summary>
	internal static int ValidateIsland(string[] args)
	{
		return IslandPortValidator.Run(Path.GetFullPath(args[1]), Path.GetFullPath(args[2]), args.Length > 3 ? args[3] : null);
	}

	/// <summary>Runs <c>--sessions &lt;gameFolder&gt; [csv]</c>.</summary>
	internal static int Sessions(string[] args)
	{
		return SessionAudit.Run(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null);
	}

	/// <summary>Runs <c>--names &lt;gameFolder&gt; [csv]</c>.</summary>
	internal static int Names(string[] args)
	{
		return NameCatalog.Run(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null);
	}

	/// <summary>Runs <c>--verify-all &lt;gameFolder&gt; [csv]</c>.</summary>
	internal static int VerifyAll(string[] args)
	{
		return IndexAudit.Run(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null);
	}
}
