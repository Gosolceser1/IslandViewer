using System.Globalization;
using System.Text;
using System.Xml.Linq;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>
/// <c>SequenceCore --river-load &lt;game&gt; &lt;csv&gt; [islandFilter]</c> (Anno 1800): every river, lake and coastline of every
/// island, checked stage by stage so nothing the island ships is lost between the file and the inland pass:
/// <list type="number">
/// <item><b>raw</b> — <c>River</c>/<c>Lake</c>/<c>CoastLine</c> elements counted straight from the gamedata XML (an object
/// item that carries a <c>BezierPath</c>), independent of the reader;</item>
/// <item><b>read</b> — the splines <see cref="IslandWater"/> returns for the same island, by kind;</item>
/// <item><b>decoded</b> — <c>WaterColor</c> parsed (ARGB), <c>Turbidity</c> float bits in a sane range, <c>RenderFlags</c> /
/// <c>RenderOrder</c> integers, knots with a parseable <c>p</c>;</item>
/// <item><b>buildable</b> — the engine's mesh minimum the inland pass applies (river: 2 knots with a width; lake: 3 points;
/// <c>FUN_141e3fff0</c> / <c>FUN_141e3f440</c>).</item>
/// </list>
/// One CSV row per spline; the console prints per-island mismatches and the totals. Exit 1 when any island reads fewer
/// splines than it ships or a field fails to decode.
/// </summary>
public static class RiverLoadAudit
{
	private const string Header = "island,kind,guid,knots,widthKnots,malformedKnots,waterColorText,waterColorArgb,colorParsed,turbidityText,turbidity,renderFlags,renderOrder,buildable,problem";

	public static int Run(string gameFolder, string csvPath, string? islandFilter)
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
		ArchiveGameDataSource source = new(index, reader);
		GameInstall install = GameInstall.Detect(gameFolder);
		List<string> islands = IslandContainers.Find(source)
			.Where(path => islandFilter == null || path.Contains(islandFilter, StringComparison.OrdinalIgnoreCase))
			.Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToList();

		StringBuilder csv = new(Header + "\n");
		int islandsRead = 0, islandsWithWater = 0, failed = 0, mismatched = 0, rawTotal = 0, readTotal = 0, decodeProblems = 0, unbuildable = 0;
		Dictionary<string, int> rawByKind = new(StringComparer.Ordinal), readByKind = new(StringComparer.Ordinal), problems = new(StringComparer.Ordinal);
		TextWriter console = Console.Out;
		foreach (string island in islands)
		{
			GameDataTree tree;
			try
			{
				Console.SetOut(TextWriter.Null);
				try
				{
					FileDbDocument gamedata = FileDbDocument.Read(source.Read(island + "|gamedata.data"), install.Profile.FileDb, island + "|gamedata.data");
					tree = GameDataTree.Read(gamedata, install.Profile.FileDb);
				}
				finally
				{
					Console.SetOut(console);
				}
			}
			catch (Exception ex)
			{
				failed++;
				Console.WriteLine($"FAILED   {island}: {ex.GetType().Name}: {ex.Message}");
				continue;
			}
			islandsRead++;
			string name = island.Replace('\\', '/').Split('/').Last(part => part.Length > 0).Replace(".a7m", "", StringComparison.OrdinalIgnoreCase);

			// 1. raw: object items that carry a BezierPath, by their water child.
			Dictionary<string, int> raw = new(StringComparer.Ordinal);
			if (tree.Xml?.Root is { } root)
			{
				foreach (XElement item in root.Descendants("None").Where(element => element.Element("BezierPath") != null))
				{
					string kind = item.Elements().Select(child => child.Name.LocalName).FirstOrDefault(tag => IslandWater.WaterKinds.Contains(tag)) ?? "(no water child)";
					raw[kind] = raw.GetValueOrDefault(kind) + 1;
				}
			}
			// 2. read.
			IReadOnlyList<WaterSpline> splines = IslandWater.ReadSplines(tree.StaticPlacements);
			Dictionary<string, int> read = splines.GroupBy(spline => spline.Kind ?? "(no water child)").ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
			if (raw.Count > 0 || read.Count > 0)
			{
				islandsWithWater++;
			}
			foreach (string kind in raw.Keys.Union(read.Keys))
			{
				int r = raw.GetValueOrDefault(kind), s = read.GetValueOrDefault(kind);
				rawByKind[kind] = rawByKind.GetValueOrDefault(kind) + r;
				readByKind[kind] = readByKind.GetValueOrDefault(kind) + s;
				rawTotal += r;
				readTotal += s;
				if (r != s)
				{
					mismatched++;
					Console.WriteLine($"MISMATCH {name}: {kind} raw {r} read {s}");
				}
			}
			// 3./4. per spline.
			foreach (WaterSpline spline in splines)
			{
				bool lake = spline.Kind == "Lake", river = spline.Kind == "River";
				int widthKnots = spline.Knots.Count(knot => knot.Width is > 0f);
				List<string> issue = [];
				bool colorParsed = spline.WaterColorText == null || spline.WaterColorArgb != null;
				if (!colorParsed)
				{
					issue.Add("WaterColor unparsed");
				}
				if (spline.Turbidity is { } t && (float.IsNaN(t) || t < 0f || t > 100f))
				{
					issue.Add($"Turbidity {t} out of range");
				}
				if (spline.MalformedKnots > 0)
				{
					issue.Add($"{spline.MalformedKnots} malformed knot(s)");
				}
				bool buildable = river ? widthKnots >= 2 : lake ? spline.Knots.Count >= 3 : true;
				if (!buildable)
				{
					issue.Add(river ? $"river has {widthKnots} knot(s) with a width (< 2): the engine builds no mesh" : $"lake has {spline.Knots.Count} point(s) (< 3)");
					unbuildable++;
				}
				foreach (string text in issue)
				{
					string key = System.Text.RegularExpressions.Regex.Replace(text, @"[-\d.]+", "N");
					problems[key] = problems.GetValueOrDefault(key) + 1;
				}
				if (issue.Any(text => !text.Contains("no mesh", StringComparison.Ordinal) && !text.StartsWith("lake has", StringComparison.Ordinal)))
				{
					decodeProblems++;
				}
				csv.Append(string.Join(',',
					name, spline.Kind ?? "", spline.Guid ?? "", spline.Knots.Count, widthKnots, spline.MalformedKnots,
					spline.WaterColorText ?? "", spline.WaterColorArgb?.ToString("X8", CultureInfo.InvariantCulture) ?? "", colorParsed ? 1 : 0,
					"", spline.Turbidity?.ToString("0.###", CultureInfo.InvariantCulture) ?? "", spline.RenderFlags?.ToString(CultureInfo.InvariantCulture) ?? "",
					spline.RenderOrder?.ToString(CultureInfo.InvariantCulture) ?? "", buildable ? 1 : 0, "\"" + string.Join("; ", issue) + "\"")).Append('\n');
			}
		}
		File.WriteAllText(csvPath, csv.ToString());
		Console.WriteLine($"islands   {islands.Count:N0} (filter '{islandFilter ?? "(none)"}'), read {islandsRead:N0}, failed {failed}, with water objects {islandsWithWater:N0}");
		Console.WriteLine($"splines   raw {rawTotal:N0}  read {readTotal:N0}  ({string.Join(", ", rawByKind.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key} raw {pair.Value} read {readByKind.GetValueOrDefault(pair.Key)}"))})");
		Console.WriteLine($"islands   {mismatched} kind/island pair(s) where the reader returns a different count than the file ships");
		Console.WriteLine($"decode    {decodeProblems} spline(s) with a field that does not decode; {unbuildable} below the engine's mesh minimum (no mesh, as in the engine)");
		foreach (KeyValuePair<string, int> pair in problems.OrderByDescending(pair => pair.Value))
		{
			Console.WriteLine($"problem   x{pair.Value,-5} {pair.Key}");
		}
		Console.WriteLine($"csv       {csvPath}");
		return failed > 0 || mismatched > 0 || decodeProblems > 0 ? 1 : 0;
	}
}
