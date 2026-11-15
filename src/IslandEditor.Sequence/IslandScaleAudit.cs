using System.Globalization;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence;

/// <summary>
/// Cross-references every shipped island's prop-instance scales (<c>rd3d.data</c>
/// <c>PropGrid/Instances/None/Scale</c>) and every game-object placement scale (<c>gamedata.data</c>
/// <c>Mesh/Scale</c> / <c>Prop/Scale</c>) against the island's own frame, and answers whether the
/// shipped numbers are self-consistent or whether a global factor is missing.
///
/// <para><b>Sources.</b> <see cref="IslandSceneLoader.ReadPropGrid"/> for the prop grid (the same
/// reader the viewer and the bake use), <see cref="GameDataTree.Read"/> for the placement objects,
/// <see cref="IslandPlacementAssets.TryParseScale"/> for the three shipped scale forms, and
/// <see cref="RdmBounds"/> for the engine's own <c>meta+0x1C</c>/<c>+0x28</c> mesh bounds. No value
/// here is typed in: <c>ws = GridWidth · UnitScale</c> from the island's <c>rd3d.data</c>.</para>
///
/// <para><b>What it does not do.</b> It does not clamp, default or normalise anything. An absent
/// header field is <c>NOT FOUND</c> in the CSV; a scale array the document does not carry is
/// reported, never replaced by 1. Non-finite scale components are counted and excluded from the
/// ranges (a NaN in a min/max would poison the whole column); the count is printed so the exclusion
/// is visible.</para>
/// </summary>
public static partial class IslandScaleAudit
{
	/// <summary><c>|s − 1|</c> above which a component counts as "not unit".</summary>
	private const float UnitTolerance = 1e-6f;

	/// <summary>How many of the most widespread prop files the world-size test follows.</summary>
	private const int OversizedPropBudget = 5;

	/// <summary>Histogram edges, half-open <c>[edge, next)</c>; the last bucket is <c>&gt;= 4</c>.</summary>
	private static readonly float[] HistogramEdges = [0.5f, 0.9f, 1.1f, 2f, 4f];

	/// <summary>
	/// Magnitude above which a parsed placement scale is reported with its raw shipped text instead
	/// of being averaged silently into the population. It is a reporting threshold, not a clamp: the
	/// value still enters the CSV, and the report prints the text the reader consumed.
	/// </summary>
	private const float OutlierMagnitude = 1e4f;

	private static readonly string[] HistogramLabels = ["<0.5", "0.5-0.9", "0.9-1.1", "1.1-2", "2-4", ">=4"];

	/// <summary>Runs the audit over every shipped island and writes the CSV and the report.</summary>
	public static int Run(string gameFolder, string? outPath, string? islandFilter)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		string maindata = Path.Combine(gameFolder, "maindata");
		if (!Directory.Exists(maindata))
		{
			maindata = gameFolder;
		}

		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		GameInstall install = GameInstall.Detect(gameFolder);
		ArchiveGameDataSource source = new(index, reader);
		string[] paths = source.Paths.ToArray();

		List<string> islands = paths
			.Where(path => path.EndsWith(".a7m", StringComparison.OrdinalIgnoreCase))
			.Where(path => islandFilter == null || path.Contains(islandFilter, StringComparison.OrdinalIgnoreCase))
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.Order(StringComparer.OrdinalIgnoreCase)
			.ToList();

		Dictionary<string, PropAggregate> propAggregates = new(StringComparer.OrdinalIgnoreCase);
		Population population = new();
		List<ScaleRow> rows = new(islands.Count);
		List<string> failures = new();
		foreach (string islandPath in islands)
		{
			try
			{
				ScaleRow row = Audit(install.Profile, source, islandPath, propAggregates, population);
				rows.Add(row);
			}
			catch (Exception ex)
			{
				failures.Add($"{islandPath}\t{ex.GetType().Name}: {ex.Message}");
			}
		}

		List<OversizedProp> oversized = Oversized(install.Profile, source, propAggregates);
		Console.WriteLine($"islands {islands.Count:N0}  audited {rows.Count:N0}  failed {failures.Count:N0}");
		Console.WriteLine($"props   {population.PropInstances:N0} instance(s), {population.PropFiniteComponents:N0} finite component(s), {population.PropNonFinite:N0} non-finite instance(s)");
		Console.WriteLine($"places  {population.Placements:N0} object(s), {population.PlacementScaled:N0} with a shipped scale ({population.PlacementMissingScale:N0} without, {population.PlacementMalformedScale:N0} unparsable)");
		if (outPath != null)
		{
			File.WriteAllText(outPath, Csv(rows));
			string reportPath = Path.ChangeExtension(outPath, ".md");
			File.WriteAllText(reportPath, Report(rows, failures, population, propAggregates, oversized, islands.Count));
			Console.WriteLine($"csv    -> {outPath}");
			Console.WriteLine($"report -> {reportPath}");
		}
		foreach (string failure in failures.Take(20))
		{
			Console.WriteLine($"FAILED   {failure}");
		}
		return failures.Count == 0 ? 0 : 1;
	}

}
