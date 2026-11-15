using System.Globalization;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>
/// <c>SequenceCore --water-audit &lt;game&gt; [csv] [filter]</c>: reads <see cref="IslandWater"/> from
/// every shipped <c>.a7m</c> and writes one CSV row per island plus a markdown summary. Nothing is
/// interpreted: grid sizes, payload length, bytes per cell and spline counts are printed as read.
/// </summary>
public static class IslandWaterAudit
{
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
		List<string> islands = source.Paths
			.Where(path => path.EndsWith(".a7m", StringComparison.OrdinalIgnoreCase))
			.Where(path => islandFilter == null || path.Contains(islandFilter, StringComparison.OrdinalIgnoreCase))
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.Order(StringComparer.OrdinalIgnoreCase)
			.ToList();

		// Waterfalls are not named by the island bundle: the placement carries the asset GUID, and the
		// shipped assets.xml maps it to the effect record. Read the shipped document once and keep
		// only the records that name a waterfall, so the GUID set is data, not a typed constant.
		Dictionary<string, string> waterfallAssets = new(StringComparer.Ordinal);
		foreach (string document in source.Paths.Where(path => path.EndsWith("assets.xml", StringComparison.OrdinalIgnoreCase)))
		{
			if (!source.TryFind(document, out _))
			{
				continue;
			}
			using MemoryStream stream = new(source.Read(document), writable: false);
			IslandAssetIndex waterfallIndex = IslandAssetIndex.ReadMatching(stream, "waterfall");
			foreach ((string guid, IslandAssetIndex.AssetRecord record) in waterfallIndex.Records)
			{
				waterfallAssets[guid] = $"{record.Name ?? "(unnamed)"} [{record.Template ?? "(no template)"}]";
			}
		}
		Console.WriteLine($"waterfalls   {waterfallAssets.Count} shipped asset record(s) name a waterfall, over {source.Paths.Count(path => path.EndsWith("assets.xml", StringComparison.OrdinalIgnoreCase))} asset document(s)");

		List<(string Path, IslandWater Water, AmbientWater? Ambient, IReadOnlyList<string> Waterfalls)> rows = new();
		List<string> failures = new();
		TextWriter console = Console.Out;
		foreach (string island in islands)
		{
			try
			{
				FileDbDocument rd3d = FileDbDocument.Read(source.Read(island + "|rd3d.data"), install.Profile.FileDb, island + "|rd3d.data");
				// GameDataTree prints its container counts; that is per-island noise in a population run.
				Console.SetOut(TextWriter.Null);
				GameDataTree gameData;
				AmbientWater? ambient;
				try
				{
					FileDbDocument gamedata = FileDbDocument.Read(source.Read(island + "|gamedata.data"), install.Profile.FileDb, island + "|gamedata.data");
					gameData = GameDataTree.Read(gamedata, install.Profile.FileDb);
					ambient = AmbientWater.Read(source, install.Profile, gamedata);
				}
				finally
				{
					Console.SetOut(console);
				}
				List<string> waterfalls = new();
				foreach (AreaObjectPlacement placement in gameData.StaticPlacements)
				{
					if (placement.Guid != null && waterfallAssets.TryGetValue(placement.Guid, out string? asset))
					{
						waterfalls.Add($"{asset} at {placement.Position}");
					}
				}
				rows.Add((island, IslandWater.Read(rd3d, gameData), ambient, waterfalls));
			}
			catch (Exception ex)
			{
				failures.Add($"{island}\t{ex.GetType().Name}: {ex.Message}");
			}
		}

		Console.WriteLine($"islands {islands.Count:N0}  read {rows.Count:N0}  failed {failures.Count:N0}");
		Console.WriteLine($"ambient      named {rows.Count(r => r.Ambient?.Name != null):N0}/{rows.Count:N0}  document found {rows.Count(r => r.Ambient?.Path != null):N0}/{rows.Count:N0}  deep {rows.Count(r => r.Ambient?.Deep != null):N0}  shallow {rows.Count(r => r.Ambient?.Shallow != null):N0}  ViewDepth {rows.Count(r => r.Ambient?.ViewDepth != null):N0}");
		foreach (IGrouping<string?, string?> name in rows.Select(r => r.Ambient?.Name).GroupBy(n => n).OrderByDescending(g => g.Count()))
		{
			Console.WriteLine($"ambient      {name.Count(),4:N0}  {name.Key ?? "NOT FOUND"}");
		}
		Console.WriteLine($"waterfalls   {rows.Sum(r => r.Waterfalls.Count):N0} placed waterfall asset(s) on {rows.Count(r => r.Waterfalls.Count > 0):N0} island(s) (visual effect objects + audio spots)");
		foreach (IGrouping<string, string> reference in rows
			.SelectMany(r => r.Waterfalls)
			.GroupBy(value => value.Split(" at ", 2, StringSplitOptions.None)[0])
			.OrderByDescending(group => group.Count()))
		{
			Console.WriteLine($"waterfalls   {reference.Count(),4:N0} placement(s)  {reference.Key}");
		}
		Console.WriteLine($"WaterInfos   {Presence(rows, w => w.Infos)}  {Shapes(rows, w => w.Infos)}");
		Console.WriteLine($"WaterFlow    {Presence(rows, w => w.Flow)}  {Shapes(rows, w => w.Flow)}");
		Console.WriteLine($"World Water  {Presence(rows, w => w.WorldWater)}  {Shapes(rows, w => w.WorldWater)}");
		Console.WriteLine($"RiverGrid    {Presence(rows, w => w.RiverGrid)}  {Shapes(rows, w => w.RiverGrid)}");
		foreach (IGrouping<string, WaterSpline> kind in rows.SelectMany(row => row.Water.Splines).GroupBy(s => $"{s.Container}/{s.Kind ?? "(no water child)"}").OrderBy(g => g.Key))
		{
			Console.WriteLine($"splines  {kind.Key,-32} {kind.Count(),6:N0} path(s)  {kind.Sum(s => s.Knots.Count),8:N0} knot(s)  {kind.Count(s => s.WaterColorArgb != null),5:N0} with WaterColor  {kind.Sum(s => s.MalformedKnots):N0} malformed knot(s)  on {rows.Count(r => r.Water.Splines.Any(s => $"{s.Container}/{s.Kind ?? "(no water child)"}" == kind.Key)):N0} island(s)");
		}
		if (outPath != null)
		{
			File.WriteAllText(outPath, Csv(rows));
			Console.WriteLine($"csv -> {outPath}");
		}
		foreach (string failure in failures.Take(20))
		{
			Console.WriteLine($"FAILED   {failure}");
		}
		return failures.Count == 0 ? 0 : 1;
	}

	private static string Presence(List<(string Path, IslandWater Water, AmbientWater? Ambient, IReadOnlyList<string> Waterfalls)> rows, Func<IslandWater, WaterGrid?> grid)
	{
		return $"on {rows.Count(row => grid(row.Water) != null):N0}/{rows.Count:N0}";
	}

	/// <summary>Distinct (width x height, bytes per cell) shapes with their island counts.</summary>
	private static string Shapes(List<(string Path, IslandWater Water, AmbientWater? Ambient, IReadOnlyList<string> Waterfalls)> rows, Func<IslandWater, WaterGrid?> grid)
	{
		return string.Join("  ", rows
			.Select(row => grid(row.Water))
			.Where(g => g != null)
			.GroupBy(g => $"{g!.Width}x{g.Height} {g.BytesPerCell:0.###}B/cell")
			.OrderByDescending(g => g.Count())
			.Select(g => $"[{g.Key}: {g.Count()}]"));
	}

	private static string Csv(List<(string Path, IslandWater Water, AmbientWater? Ambient, IReadOnlyList<string> Waterfalls)> rows)
	{
		StringBuilder csv = new();
		csv.AppendLine("island,ambientName,ambientPath,waterDeep,waterShallow,viewDepth,absorption,waveSize,waveAmplitude,waveChoppiness,windDamping,windStrength,waveSeed,waterfalls,infosSize,infosBytes,infosBytesPerCell,infosNonZero,flowSize,flowBytes,flowBytesPerCell,flowNonZero,worldWaterSize,worldWaterBytes,worldWaterNonZero,riverGridSize,riverGridBytes,riverGridNonZero,rivers,lakes,coastLines,otherPaths,knots,riverWidthMin,riverWidthMax,riverYMin,riverYMax,lakeYMin,lakeYMax,waterColors,malformedKnots");
		foreach ((string path, IslandWater water, AmbientWater? ambient, IReadOnlyList<string> waterfalls) in rows)
		{
			List<WaterSpline> rivers = water.Splines.Where(s => s.Kind == "River").ToList();
			List<WaterSpline> lakes = water.Splines.Where(s => s.Kind == "Lake").ToList();
			IEnumerable<float> widths = rivers.SelectMany(s => s.Knots).Select(k => k.Width).OfType<float>();
			IEnumerable<float> riverY = rivers.SelectMany(s => s.Knots).Select(k => k.Position.Y);
			IEnumerable<float> lakeY = lakes.SelectMany(s => s.Knots).Select(k => k.Position.Y);
			csv.AppendLine(string.Join(',',
				path,
				Quote(ambient?.Name), Quote(ambient?.Path),
				Vector(ambient?.Deep), Vector(ambient?.Shallow),
				Number(ambient?.ViewDepth), Number(ambient?.Absorption),
				Number(ambient?.WaveSize), Number(ambient?.WaveAmplitude), Number(ambient?.WaveChoppiness),
				Number(ambient?.WindDamping), Number(ambient?.WindStrength), Number(ambient?.WaveSeed),
				"\"" + string.Join("; ", waterfalls) + "\"",
				Size(water.Infos), water.Infos?.Data.Length ?? 0, Per(water.Infos), water.Infos?.NonZeroBytes ?? 0,
				Size(water.Flow), water.Flow?.Data.Length ?? 0, Per(water.Flow), water.Flow?.NonZeroBytes ?? 0,
				Size(water.WorldWater), water.WorldWater?.Data.Length ?? 0, water.WorldWater?.NonZeroBytes ?? 0,
				Size(water.RiverGrid), water.RiverGrid?.Data.Length ?? 0, water.RiverGrid?.NonZeroBytes ?? 0,
				rivers.Count,
				water.Splines.Count(s => s.Kind == "Lake"),
				water.Splines.Count(s => s.Kind == "CoastLine"),
				water.Splines.Count(s => s.Kind == null),
				water.Splines.Sum(s => s.Knots.Count),
				widths.Any() ? widths.Min().ToString("0.###", CultureInfo.InvariantCulture) : "",
				widths.Any() ? widths.Max().ToString("0.###", CultureInfo.InvariantCulture) : "",
				riverY.Any() ? riverY.Min().ToString("0.###", CultureInfo.InvariantCulture) : "",
				riverY.Any() ? riverY.Max().ToString("0.###", CultureInfo.InvariantCulture) : "",
				lakeY.Any() ? lakeY.Min().ToString("0.###", CultureInfo.InvariantCulture) : "",
				lakeY.Any() ? lakeY.Max().ToString("0.###", CultureInfo.InvariantCulture) : "",
				"\"" + string.Join(' ', water.Splines.Select(s => s.WaterColorText).OfType<string>().Distinct()) + "\"",
				water.Splines.Sum(s => s.MalformedKnots)));
		}
		return csv.ToString();
	}

	private static string Quote(string? value) => value == null ? "" : "\"" + value + "\"";

	private static string Vector(System.Numerics.Vector3? value) =>
		value is { } v ? string.Create(CultureInfo.InvariantCulture, $"{v.X:0.######} {v.Y:0.######} {v.Z:0.######}") : "";

	private static string Number(float? value) =>
		value is { } v ? v.ToString("0.######", CultureInfo.InvariantCulture) : "";

	private static string Size(WaterGrid? grid) => grid == null ? "absent" : $"{grid.Width}x{grid.Height}";

	private static string Per(WaterGrid? grid) => grid == null ? "" : grid.BytesPerCell.ToString("0.###", CultureInfo.InvariantCulture);
}
