using System.Globalization;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>
/// <c>SequenceCore --water-splines &lt;game&gt; &lt;splineCsv&gt; [filter]</c>: writes every shipped water
/// spline of every island as one row per spline (<c>&lt;splineCsv&gt;</c>) and one row per knot
/// (<c>&lt;splineCsv&gt;.knots.csv</c>), with the island's region and ambient document on each row.
///
/// <para>Nothing is interpreted: a knot is the stored <c>p</c>/<c>i</c>/<c>o</c>/<c>w</c> of a
/// <c>BezierCurve</c> child (<see cref="WaterKnot"/>), the role is the shipped water child tag
/// (<c>River</c> / <c>Lake</c> / <c>CoastLine</c>), and the colour is the <c>WaterColor</c> value as
/// stored (decimal ARGB, with its text form kept). The region is the island path's second segment
/// (<c>data/dlc01/…</c> → <c>dlc01</c>; the base game's pool is <c>data/sessions/…</c> → <c>data</c>),
/// the same split the island audit reports.</para>
/// </summary>
public static class IslandWaterSplines
{
	/// <summary>Spline kinds written; anything else is kept with its own tag rather than dropped.</summary>
	private const string Header = "island,region,ambientName,ambientPath,kind,splineIndex,guid,container,knots,malformedKnots,widthMin,widthMax,yMin,yMax,waterColor,waterColorArgb";

	private const string KnotHeader = "island,region,kind,splineIndex,knotIndex,x,y,z,inX,inY,inZ,outX,outY,outZ,width,waterColorArgb";

	private const string WaterfallHeader = "island,region,ambientName,asset,template,container,position";

	public static int Run(string gameFolder, string outPath, string? islandFilter)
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

		StringBuilder splines = new(Header + "\n");
		StringBuilder knots = new(KnotHeader + "\n");
		StringBuilder falls = new(WaterfallHeader + "\n");

		// Waterfalls are not named by the island bundle: the placement carries the asset GUID and the
		// shipped assets.xml maps it to the effect record (same read as IslandWaterAudit).
		Dictionary<string, string> waterfallAssets = new(StringComparer.Ordinal);
		Dictionary<string, string> waterfallTemplates = new(StringComparer.Ordinal);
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
				waterfallAssets[guid] = record.Name ?? "(unnamed)";
				waterfallTemplates[guid] = record.Template ?? "(no template)";
			}
		}
		List<string> failures = new();
		TextWriter console = Console.Out;
		int islandCount = 0;
		int splineCount = 0;
		Dictionary<string, int> byKind = new(StringComparer.Ordinal);
		Dictionary<string, int> byRegion = new(StringComparer.Ordinal);
		int knotCount = 0;
		int waterfallCount = 0;
		Dictionary<string, int> byRegionWaterfall = new(StringComparer.Ordinal);

		foreach (string island in islands)
		{
			try
			{
				FileDbDocument rd3d = FileDbDocument.Read(source.Read(island + "|rd3d.data"), install.Profile.FileDb, island + "|rd3d.data");
				GameDataTree gameData;
				AmbientWater? ambient;
				Console.SetOut(TextWriter.Null);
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

				IslandWater water = IslandWater.Read(rd3d, gameData);
				string region = Region(island);
				byRegion[region] = byRegion.GetValueOrDefault(region) + water.Splines.Count;
				islandCount++;
				for (int i = 0; i < water.Splines.Count; i++)
				{
					WaterSpline spline = water.Splines[i];
					string kind = spline.Kind ?? "(no water child)";
					byKind[kind] = byKind.GetValueOrDefault(kind) + 1;
					splineCount++;
					IEnumerable<float> widths = spline.Knots.Select(k => k.Width).OfType<float>();
					IEnumerable<float> heights = spline.Knots.Select(k => k.Position.Y);
					splines.Append(string.Join(',',
						island,
						region,
						Quote(ambient?.Name),
						Quote(ambient?.Path),
						Quote(spline.Kind),
						i,
						Quote(spline.Guid),
						Quote(spline.Container),
						spline.Knots.Count,
						spline.MalformedKnots,
						widths.Any() ? widths.Min().ToString("0.######", CultureInfo.InvariantCulture) : "",
						widths.Any() ? widths.Max().ToString("0.######", CultureInfo.InvariantCulture) : "",
						heights.Any() ? heights.Min().ToString("0.######", CultureInfo.InvariantCulture) : "",
						heights.Any() ? heights.Max().ToString("0.######", CultureInfo.InvariantCulture) : "",
						Quote(spline.WaterColorText),
						spline.WaterColorArgb?.ToString(CultureInfo.InvariantCulture) ?? ""));
					splines.Append('\n');
					for (int k = 0; k < spline.Knots.Count; k++)
					{
						WaterKnot knot = spline.Knots[k];
						knotCount++;
						knots.Append(string.Join(',',
							island, region, Quote(spline.Kind), i, k,
							N(knot.Position.X), N(knot.Position.Y), N(knot.Position.Z),
							knot.In is { } vin ? N(vin.X) : "", knot.In is { } vinY ? N(vinY.Y) : "", knot.In is { } vinZ ? N(vinZ.Z) : "",
							knot.Out is { } vout ? N(vout.X) : "", knot.Out is { } voutY ? N(voutY.Y) : "", knot.Out is { } voutZ ? N(voutZ.Z) : "",
							knot.Width is { } w ? N(w) : "",
							spline.WaterColorArgb?.ToString(CultureInfo.InvariantCulture) ?? ""));
						knots.Append('\n');
					}
				}

				foreach (AreaObjectPlacement placement in gameData.StaticPlacements)
				{
					if (placement.Guid == null || !waterfallAssets.TryGetValue(placement.Guid, out string? asset))
					{
						continue;
					}
					waterfallCount++;
					byRegionWaterfall[region] = byRegionWaterfall.GetValueOrDefault(region) + 1;
					falls.Append(string.Join(',',
						island, region, Quote(ambient?.Name), Quote(asset),
						Quote(waterfallTemplates[placement.Guid]), Quote(placement.Container),
						Quote(placement.Position)));
					falls.Append('\n');
				}
			}
			catch (Exception ex)
			{
				failures.Add($"{island}\t{ex.GetType().Name}: {ex.Message}");
			}
		}

		File.WriteAllText(outPath, splines.ToString());
		File.WriteAllText(outPath + ".knots.csv", knots.ToString());
		File.WriteAllText(outPath + ".waterfalls.csv", falls.ToString());
		Console.WriteLine($"islands      {islands.Count:N0}  read {islandCount:N0}  failed {failures.Count:N0}");
		Console.WriteLine($"splines      {splineCount:N0}  knots {knotCount:N0}  waterfall placement(s) {waterfallCount:N0}  asset record(s) {waterfallAssets.Count:N0}");
		foreach ((string region, int count) in byRegionWaterfall.OrderBy(pair => pair.Key, StringComparer.Ordinal))
		{
			Console.WriteLine($"waterfalls   {region,-22} {count,6:N0} placement(s)");
		}
		foreach ((string kind, int count) in byKind.OrderByDescending(pair => pair.Value))
		{
			Console.WriteLine($"kind         {kind,-22} {count,6:N0}");
		}
		foreach ((string region, int count) in byRegion.OrderBy(pair => pair.Key, StringComparer.Ordinal))
		{
			Console.WriteLine($"region       {region,-22} {count,6:N0} spline(s)");
		}
		Console.WriteLine($"csv -> {outPath}");
		Console.WriteLine($"csv -> {outPath}.knots.csv");
		Console.WriteLine($"csv -> {outPath}.waterfalls.csv");
		foreach (string failure in failures.Take(20))
		{
			Console.WriteLine($"FAILED   {failure}");
		}
		return failures.Count == 0 ? 0 : 1;
	}

	/// <summary>
	/// The island path's region: the segment immediately before <c>sessions</c>, exactly as
	/// <see cref="IslandGeometryAudit"/> reports it, so the two audits agree on the name
	/// (<c>data/dlc01/sessions/…</c> → <c>dlc01</c>, <c>data/sessions/…</c> → <c>data</c>,
	/// <c>data/dlc11/scenario03/sessions/…</c> → <c>scenario03</c>).
	/// </summary>
	private static string Region(string path)
	{
		string[] parts = path.Split('/');
		for (int i = 0; i < parts.Length - 1; i++)
		{
			if (parts[i].Equals("sessions", StringComparison.OrdinalIgnoreCase))
			{
				return i > 0 ? parts[i - 1] : "sessions";
			}
		}
		return parts.Length > 1 ? parts[^2] : "(no region)";
	}

	private static string N(float value) => value.ToString("0.######", CultureInfo.InvariantCulture);

	private static string Quote(string? value) => value == null ? "" : "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}
