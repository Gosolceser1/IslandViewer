using System.Diagnostics;

namespace IslandEditor.Viewer.Passes;

/// <summary>
/// One render pass, with the engine's own contract: a pass is two callbacks and nothing else.
///
/// <para>
/// Proven from <c>Anno1800.exe</c> — <c>BeginTerrainTechniquePass 0x141cdd240</c> indexes the
/// technique set's pass vector (<c>set+0x30</c>/<c>+0x38</c>), calls <c>pass->vtable[0x28]</c> and
/// treats a non-zero return as "started"; <c>EndTerrainTechniquePass 0x141cdd310</c> calls
/// <c>pass->vtable[0x30]</c>. The engine stores the running pass at <c>ctx+0x130</c> and clears it on
/// end. Full evidence: <c>docs/anno1800/engine/ENGINE-TECHNIQUE-SETS.md</c>.
/// </para>
///
/// <para>
/// Nothing in this interface knows what terrain, water or a prop is — that is the point. The engine
/// runs seven scene groups through one such list.
/// </para>
/// </summary>
public interface IRenderPass
{
	/// <summary>The pass's name in its technique set (the engine resolves sets and passes by name).</summary>
	string Name { get; }

	/// <summary>
	/// Engine <c>vtable[0x28]</c>. Returning <c>false</c> means "this pass did not start", exactly as
	/// the engine leaves <c>ctx+0x130</c> null when <c>Begin</c> fails.
	/// </summary>
	bool Begin();

	/// <summary>Engine <c>vtable[0x30]</c>.</summary>
	void End();
}

/// <summary>
/// A pass implemented from two delegates. The viewer's existing draw code is already written as
/// methods and blocks, so adapting it this way changes no pixels: the same calls run in the same
/// order, only the ordering now lives in a list.
/// </summary>
public sealed class DelegatePass : IRenderPass
{
	private readonly Func<bool> _begin;
	private readonly Action? _end;

	public DelegatePass(string name, Func<bool> begin, Action? end = null)
	{
		ArgumentException.ThrowIfNullOrEmpty(name);
		ArgumentNullException.ThrowIfNull(begin);
		Name = name;
		_begin = begin;
		_end = end;
	}

	public string Name { get; }

	public bool Begin() => _begin();

	public void End() => _end?.Invoke();
}

/// <summary>
/// A named, ordered list of passes — the engine's technique set (<c>ctx+0x128</c>, pass vector at
/// <c>+0x30</c>/<c>+0x38</c>). The engine registers three terrain techniques into one set
/// (<c>InitTerrainTechniques 0x141da4f80</c>); the viewer registers the phases of one frame.
/// </summary>
public sealed class TechniqueSet
{
	private readonly List<IRenderPass> _passes = [];

	public TechniqueSet(string name)
	{
		ArgumentException.ThrowIfNullOrEmpty(name);
		Name = name;
	}

	public string Name { get; }

	public IReadOnlyList<IRenderPass> Passes => _passes;

	/// <summary>
	/// Appends a pass. Order is execution order — the engine's pass vector is likewise ordered, and
	/// <c>Begin</c> takes the index directly.
	/// </summary>
	public TechniqueSet Add(IRenderPass pass)
	{
		ArgumentNullException.ThrowIfNull(pass);
		_passes.Add(pass);
		return this;
	}
}

/// <summary>
/// Technique sets by name, plus the engine's "current pass" state.
///
/// <para>
/// Engine counterparts: <c>FindTechniqueSetByName 0x141e9b9b0</c> resolves a set by name,
/// <c>RegisterTerrainTechnique 0x141da5990</c> binds a pass index, and the running pass lives at
/// <c>ctx+0x130</c> until <c>EndTerrainTechniquePass 0x141cdd310</c> clears it. The registry keeps
/// the same two pieces of state so a pass can be nested or replaced without the frame knowing.
/// </para>
/// </summary>
public sealed class PassRegistry
{
	private readonly Dictionary<string, TechniqueSet> _sets = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>The set that is currently running, or null.</summary>
	public TechniqueSet? CurrentSet { get; private set; }

	/// <summary>The pass that is currently running, or null. Engine: <c>ctx+0x130</c>.</summary>
	public IRenderPass? CurrentPass { get; private set; }

	public TechniqueSet GetOrAdd(string name)
	{
		if (!_sets.TryGetValue(name, out TechniqueSet? set))
		{
			set = new TechniqueSet(name);
			_sets[name] = set;
		}
		return set;
	}

	/// <summary>Engine <c>FindTechniqueSetByName</c>: null when the set does not exist.</summary>
	public TechniqueSet? Find(string name) => _sets.TryGetValue(name, out TechniqueSet? set) ? set : null;

	/// <summary>
	/// Runs a whole set in order. A pass whose <see cref="IRenderPass.Begin"/> returns false is skipped
	/// without <see cref="IRenderPass.End"/>, matching the engine (no pass is recorded at
	/// <c>ctx+0x130</c>, so <c>End</c> has nothing to end).
	/// </summary>
	public void Run(TechniqueSet set)
	{
		ArgumentNullException.ThrowIfNull(set);
		TechniqueSet? previousSet = CurrentSet;
		CurrentSet = set;
		try
		{
			foreach (IRenderPass pass in set.Passes)
			{
				long start = Stopwatch.GetTimestamp();
				// Draws the pass records, taken as the delta of the geometry counter around Begin: the
				// draw sites stay the only place a draw is counted (Rendering/FrameStats.cs).
				long drawsBefore = FrameStats.Draws;
				bool began = pass.Begin();
				// The frame's cost broken down by the pass that spent it (Rendering/FrameStats.cs).
				FrameStats.Add(PassStage(set.Name, pass.Name), Stopwatch.GetElapsedTime(start).TotalMilliseconds);
				FrameStats.StageDraws(PassStage(set.Name, pass.Name), FrameStats.Draws - drawsBefore);
				if (!began)
				{
					continue;
				}
				CurrentPass = pass;
				try
				{
					pass.End();
				}
				finally
				{
					CurrentPass = null;
				}
			}
		}
		finally
		{
			CurrentSet = previousSet;
		}
	}

	/// <summary>Runs a named set, creating it if this is its first frame.</summary>
	public void Run(string setName) => Run(GetOrAdd(setName));

	/// <summary>
	/// The stage name one pass records under: <c>pass.setup.shadow</c>. The <c>frame.</c> prefix every
	/// set name carries is dropped, so the line names the phase and not the frame.
	/// </summary>
	private static string PassStage(string set, string pass) =>
		"pass." + (set.StartsWith("frame.", StringComparison.Ordinal) ? set["frame.".Length..] : set) + "." + pass;
}
