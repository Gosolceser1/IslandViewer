namespace IslandEditor.Viewer;

/// <summary>
/// Load progress for the loading screen's percentage.
///
/// <para>
/// The percentage is the share of the viewer's own load that has completed. The stages and their
/// shares are a viewer UI rule: the engine's own load-progress weights are not recovered, so they are
/// printed once per run by <see cref="Describe"/> and must not be read as game data. The percentage
/// only moves when a real stage (or a real sub-step inside one) has finished, so it is a measurement
/// of work done, never a timer animation.
/// </para>
/// </summary>
internal static class LoadProgress
{
	/// <summary>One stage of the load, in execution order, with its share of the bar.</summary>
	private sealed record Stage(string Key, string Label, double Share);

	/// <summary>
	/// The stages, in the order <c>Program.RunViewer</c> runs them, with the share of the bar each one
	/// owns. Shares are viewer progress weights (a rendering rule), 100 in total.
	/// </summary>
	private static readonly Stage[] Stages =
	[
		new("index", "opening the game index", 12),
		new("catalog", "reading the island index", 16),
		new("island", "reading the island documents", 8),
		new("terrain", "building terrain", 30),
		new("tint", "building the tint atlas", 8),
		new("scene", "reading placements", 6),
		new("props", "loading props", 14),
		new("waterfalls", "loading waterfalls", 2),
		new("device", "starting the renderer", 4),
	];

	private static readonly object Gate = new();
	private static int _stage = -1;
	private static double _fraction;
	private static bool _done;

	/// <summary>The stage the load is in, for the loading screen's status line.</summary>
	public static string Label
	{
		get
		{
			lock (Gate)
			{
				return _done ? "done" : _stage >= 0 ? Stages[_stage].Label : "starting";
			}
		}
	}

	/// <summary>Completed share of the load, 0..100.</summary>
	public static double Percent
	{
		get
		{
			lock (Gate)
			{
				if (_done)
				{
					return 100;
				}
				double total = 0;
				double done = 0;
				for (int i = 0; i < Stages.Length; i++)
				{
					total += Stages[i].Share;
					if (i < _stage)
					{
						done += Stages[i].Share;
					}
					else if (i == _stage)
					{
						done += Stages[i].Share * Math.Clamp(_fraction, 0, 1);
					}
				}
				return total <= 0 ? 0 : done / total * 100;
			}
		}
	}

	/// <summary>The stage table as one line, so every run records what the percentage is made of.</summary>
	public static string Describe()
	{
		double total = 0;
		foreach (Stage stage in Stages)
		{
			total += stage.Share;
		}
		return string.Join(", ", Stages.Select(stage => $"{stage.Key} {stage.Share / total * 100:0.#}%"));
	}

	/// <summary>Starts the named stage. A stage before the current one is ignored: progress never goes back.</summary>
	public static void Begin(string key)
	{
		lock (Gate)
		{
			if (_done)
			{
				return;
			}
			int found = Array.FindIndex(Stages, stage => string.Equals(stage.Key, key, StringComparison.Ordinal));
			if (found < 0)
			{
				Console.WriteLine($"NOT FOUND  load stage '{key}' is not in the progress table ({string.Join(", ", Stages.Select(stage => stage.Key))})");
				return;
			}
			if (found <= _stage)
			{
				return;
			}
			_stage = found;
			_fraction = 0;
		}
	}

	/// <summary>Completed fraction (0..1) of the current stage, e.g. decoded pages or loaded prop files.</summary>
	public static void Fraction(double fraction)
	{
		lock (Gate)
		{
			if (_done)
			{
				return;
			}
			_fraction = Math.Max(_fraction, Math.Clamp(fraction, 0, 1));
		}
	}

	/// <summary>Every stage is finished (the first frame is about to be presented).</summary>
	public static void Finish()
	{
		lock (Gate)
		{
			_done = true;
			_stage = Stages.Length;
			_fraction = 1;
		}
	}
}
