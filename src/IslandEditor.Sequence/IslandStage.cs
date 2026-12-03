namespace IslandEditor.Sequence;

/// <summary>
/// Which stage of an Anno 1800 island the viewer draws. Every placement is kept and resolved; the stage only
/// decides whether an object the game hides is drawn.
///
/// <para>The data behind the stages (docs/anno1800/engine/ANNO1800-FILE-TYPE-ENGINE-MAP.md section 3, correction 2026-12-01):
/// an island record ships one object set. Two asset fields hide part of it in a running session, read by the
/// engine in <c>0x1422b25a0</c> (<see cref="AssetMeshVisibility"/>): <c>Mesh/InitialVisibility 0</c> ("invisible on
/// map load (first session enter)"; a quest later shows it with <c>ActionSetObjectVisibility</c>) and
/// <c>Mesh/OnlyVisibleInEditor 1</c>. The campaign records use the first for their quest pieces: on
/// <c>campaign_moderate_player01_01</c> each ruin is placed twice at the same spot (<c>CQO_RuinsA</c>, hidden at
/// start, and <c>CQO_RuinsA_Fake</c>, shown), plus 41 collectables; refugees, rioters and hostages on the other
/// chapter islands. No campaign island ships a second record for an earlier stage: the burnt island is a separate
/// island on the chapter-3 map (608,872), not a later state of Izabel's (832,752).</para>
/// </summary>
public enum IslandStageKind
{
	/// <summary>Nothing hidden: game-start objects, objects quests reveal later, and editor-only objects.</summary>
	Everything,

	/// <summary>Game-start objects plus the objects quests reveal later (<c>InitialVisibility 0</c>); editor-only objects hidden.</summary>
	QuestObjects,

	/// <summary>What the game shows on first session enter: <c>InitialVisibility 0</c> and <c>OnlyVisibleInEditor 1</c> hidden.</summary>
	GameStart,
}

/// <summary>The active <see cref="IslandStageKind"/>; set once before an island loads (changing it reloads the viewer).</summary>
public static class IslandStage
{
	/// <summary>The stage choices in menu order: command-line value and menu label.</summary>
	public static readonly (IslandStageKind Kind, string Value, string Label)[] Choices =
	[
		(IslandStageKind.Everything, "everything", "Everything (nothing hidden)"),
		(IslandStageKind.QuestObjects, "quest", "Quest objects shown (InitialVisibility 0 drawn)"),
		(IslandStageKind.GameStart, "start", "Game start (first session enter)"),
	];

	/// <summary>
	/// The active stage. Tools that audit what the game shows keep <see cref="IslandStageKind.GameStart"/>;
	/// the viewer sets its own choice (<c>--stage</c>) before loading.
	/// </summary>
	public static IslandStageKind Current { get; set; } = IslandStageKind.GameStart;

	/// <summary>The menu label of <see cref="Current"/>.</summary>
	public static string CurrentLabel => Choices.First(choice => choice.Kind == Current).Label;

	/// <summary>The stage named by a command-line value (<c>everything</c>, <c>quest</c>, <c>start</c>), or null.</summary>
	public static IslandStageKind? Parse(string value)
	{
		foreach ((IslandStageKind kind, string name, string _) in Choices)
		{
			if (string.Equals(name, value, StringComparison.OrdinalIgnoreCase))
			{
				return kind;
			}
		}
		return null;
	}

	/// <summary>The command-line value of <paramref name="kind"/>.</summary>
	public static string Value(IslandStageKind kind) => Choices.First(choice => choice.Kind == kind).Value;

	/// <summary>Whether the active stage draws an object the game hides for <paramref name="editorOnly"/> (else: hidden at map load).</summary>
	public static bool Draws(bool editorOnly) => Current switch
	{
		IslandStageKind.Everything => true,
		IslandStageKind.QuestObjects => !editorOnly,
		_ => false,
	};
}
