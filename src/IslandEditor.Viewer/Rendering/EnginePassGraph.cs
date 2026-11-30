namespace IslandEditor.Viewer;

/// <summary>
/// The engine's frame pass graph as recovered from <c>0x141c37c30</c>/<c>0x141c41f80</c>
/// (<c>docs/anno1800/ANNO1800-16-RENDERER-CORE.md</c> §5.2, CONFIRMED 2026-11-29).
///
/// The view path schedules four contexts (<c>ctx2..ctx5</c>) and executes <c>ctx0</c> through
/// <c>ExecutePassList</c>; the direct/no-view path iterates the creation-order pass-id vector instead.
/// This table exists so the viewer can compare its own frame order against the engine's, not as a
/// substitute renderer.
/// </summary>
internal static class EnginePassGraph
{
	internal sealed record PassContext(int Index, IReadOnlyList<int> PassIds);

	/// <summary>All 15 pass ids created by the engine, exactly once across the six contexts.</summary>
	public static readonly IReadOnlyList<int> PassIds = [0x1, 0x2, 0x3, 0x4, 0x5, 0x6, 0x7, 0x8, 0x9, 0xa, 0xb, 0xd, 0xe, 0x10, 0x12];

	/// <summary>Context pass lists in append order (<c>0x141c385a1..0x141c388f6</c>).</summary>
	public static readonly IReadOnlyList<PassContext> Contexts =
	[
		new(0, [0xa, 0x8, 0x9, 0x1]),
		new(1, []),
		new(2, [0x2]),
		new(3, [0xe, 0x12, 0x10, 0x3]),
		new(4, [0xd, 0xb]),
		new(5, [0x4, 0x5, 0x6, 0x7]),
	];

	/// <summary>Passes executed by the main-thread <c>ExecutePassList(ctx0)</c> in order.</summary>
	public static IReadOnlyList<int> MainThreadOrder => Contexts[0].PassIds;

	/// <summary>Passes owned by the four scheduled view contexts, in context order.</summary>
	public static IEnumerable<int> WorkerOrder => Contexts.Skip(2).SelectMany(context => context.PassIds);
}
