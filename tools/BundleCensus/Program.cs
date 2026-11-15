using System.Globalization;
using System.Text;
using System.Xml.Linq;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;
using IslandEditor.Sequence;

namespace BundleCensus;

/// <summary>
/// Measures, over every shipped island bundle, which element names appear under a placed object in
/// <c>gamedata.data</c> and which of them the viewer's reader (<see cref="GameDataTree"/>) carries,
/// plus a census of the <c>BezierPath/Path/BezierCurve</c> point tags.
///
/// Nothing here parses a new format: the document is decoded by the project's own
/// <see cref="FileDbDocument"/> + <see cref="FileDbXmlConverter"/> (the same pair
/// <c>SequenceCore --dump-island</c> uses), and the reader view is
/// <see cref="GameDataTree.StaticPlacements"/> itself. The tool only counts.
/// </summary>
public static class Program
{
	private sealed class Counter
	{
		public int Islands;
		public long Occurrences;
		private string _lastIsland = "";
		public readonly HashSet<string> Examples = new(StringComparer.Ordinal);

		public void Add(string island, string? example)
		{
			if (!string.Equals(_lastIsland, island, StringComparison.Ordinal))
			{
				_lastIsland = island;
				Islands++;
			}
			Occurrences++;
			if (example != null && Examples.Count < 8)
			{
				Examples.Add(example);
			}
		}
	}

	public static int Main(string[] args)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		if (args.Length >= 2 && args[0] == "--bezier")
		{
			return BezierDetail.Run(args[1], args[2], args.Length > 3 ? args[3] : null);
		}
		if (args.Length >= 2 && args[0] == "--info")
		{
			return MinInfoCensus.Run(args[1], args[2]);
		}
		if (args.Length >= 2 && args[0] == "--rd3d")
		{
			return Rd3dCensus.Run(args[1], args[2], args.Length > 3 ? args[3] : null);
		}
		if (args.Length >= 2 && args[0] == "--members")
		{
			return MemberCensus.Run(args[1], args[2], args.Length > 3 ? args[3] : null);
		}
		if (args.Length < 2)
		{
			Console.Error.WriteLine("usage: BundleCensus <gameFolder> <outDir> [islandFilter]");
			Console.Error.WriteLine("       BundleCensus --bezier <gameFolder> <outDir> [islandFilter]");
			Console.Error.WriteLine("       BundleCensus --info <gameFolder> <outDir>");
			return 2;
		}
		string gameFolder = args[0];
		string outDir = args[1];
		string? filter = args.Length > 2 ? args[2] : null;
		string maindata = Path.Combine(gameFolder, "maindata");
		if (!Directory.Exists(maindata))
		{
			maindata = gameFolder;
		}
		Directory.CreateDirectory(outDir);

		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		GameInstall install = GameInstall.Detect(gameFolder);
		GameProfile profile = install.Profile;

		List<RdaFileSystemEntry> bundles = index.Files
			.Where(file => file.Path.EndsWith(".a7m", StringComparison.OrdinalIgnoreCase))
			.Where(file => filter == null || file.Path.Contains(filter, StringComparison.OrdinalIgnoreCase))
			.OrderBy(file => file.Path, StringComparer.OrdinalIgnoreCase)
			.ToList();

		Dictionary<string, Counter> containers = new(StringComparer.Ordinal);
		Dictionary<string, Counter> directNames = new(StringComparer.Ordinal);
		Dictionary<string, Counter> paths = new(StringComparer.Ordinal);
		Dictionary<string, Counter> readerDirectNames = new(StringComparer.Ordinal);
		Dictionary<string, Counter> readerPaths = new(StringComparer.Ordinal);
		Dictionary<string, Counter> signatures = new(StringComparer.Ordinal);
		Dictionary<string, Counter> pointTags = new(StringComparer.Ordinal);
		Dictionary<string, Counter> tagValues = new(StringComparer.Ordinal);
		Dictionary<string, Counter> bezierChildNames = new(StringComparer.Ordinal);

		long bezierWater = 0;
		long bezierNonWater = 0;
		long curves = 0;
		long points = 0;
		long pointsWithoutP = 0;
		long curvesWithoutPoint = 0;
		long readerMalformed = 0;
		long readerSplines = 0;
		long readerObjects = 0;
		long xmlObjects = 0;
		int failed = 0;
		int islandsWithObjects = 0;
		int mismatchedIslands = 0;
		List<string> islandRows = new()
		{
			"island,status,objects,readerObjects,containers,bezierPaths,waterPaths,curves,points,readerSplines"
		};

		int done = 0;
		foreach (RdaFileSystemEntry entry in bundles)
		{
			string island = Path.GetFileNameWithoutExtension(entry.Path);
			try
			{
				byte[] bytes = reader.Read(entry);
				using RdaArchive archive = RdaArchive.FromBytes(entry.Path, bytes);
				RdaEntry member = archive.Files.FirstOrDefault(file => Path.GetFileName(file.Path).Equals("gamedata.data", StringComparison.OrdinalIgnoreCase));
				if (member.Path == null)
				{
					islandRows.Add($"{island},NO_GAMEDATA,0,0,0,0,0,0,0,0");
					continue;
				}
				byte[] documentBytes = archive.Read(member);
				FileDbDocument document = FileDbDocument.Read(documentBytes, profile.FileDb, entry.Path + "|gamedata.data");
				FileDbSchema schema = FileDbSchemaLibrary.For(profile.FileDb.SchemaSet, FileDbDocumentKind.GameData);
				string xml = FileDbXmlConverter.ToXml(document, schema, profile.FileDb, entry.Path + "|gamedata.data");
				XDocument xdoc = XDocument.Parse(xml);

				// ------------------------------------------------------------ the file's view
				int islandObjects = 0;
				int islandBezier = 0;
				int islandWater = 0;
				int islandCurves = 0;
				int islandPoints = 0;
				HashSet<string> islandContainers = new(StringComparer.Ordinal);
				XElement[] managers = xdoc.Descendants("AreaManagerData")
					.SelectMany(manager => manager.Elements("None"))
					.SelectMany(section => section.Elements("Data"))
					.SelectMany(data => data.Elements("Content"))
					.SelectMany(content => content.Elements("AreaObjectManager"))
					.ToArray();
				foreach (XElement manager in managers)
				{
					foreach (XElement container in manager.Elements())
					{
						string containerName = container.Name.LocalName;
						foreach (XElement array in container.Elements("objects"))
						{
							foreach (XElement item in array.Elements("None"))
							{
								islandObjects++;
								Add(containers, containerName, island, null);
								islandContainers.Add(containerName);
								CountXml(island, item, directNames, paths, "");
								CensusBezier(island, item, islandBezier: ref islandBezier, islandWater: ref islandWater,
									islandCurves: ref islandCurves, islandPoints: ref islandPoints,
									bezierWater: ref bezierWater, bezierNonWater: ref bezierNonWater, curves: ref curves, points: ref points,
									pointsWithoutP: ref pointsWithoutP, curvesWithoutPoint: ref curvesWithoutPoint,
									signatures: signatures, pointTags: pointTags, tagValues: tagValues,
									bezierChildNames: bezierChildNames);
							}
						}
					}
				}
				xmlObjects += islandObjects;

				// ------------------------------------------------------------ the reader's view
				GameDataTree tree = GameDataTree.Read(document, profile.FileDb);
				int islandReaderObjects = tree.StaticPlacements.Count;
				readerObjects += islandReaderObjects;
				foreach (AreaObjectPlacement placement in tree.StaticPlacements)
				{
					CountReader(island, placement.Data, readerDirectNames, readerPaths, "");
				}
				IslandWater water = IslandWater.Read(document, tree);
				readerSplines += water.Splines.Count;
				readerMalformed += water.Splines.Sum(spline => spline.MalformedKnots);
				if (water.Splines.Count != islandBezier)
				{
					Console.WriteLine($"SPLINE MISMATCH {island}: BezierPath in file {islandBezier}, reader splines {water.Splines.Count}");
				}
				if (islandObjects != islandReaderObjects)
				{
					mismatchedIslands++;
					Console.WriteLine($"OBJECT MISMATCH {island}: file {islandObjects}, reader {islandReaderObjects}");
				}
				if (islandObjects > 0)
				{
					islandsWithObjects++;
				}
				islandRows.Add(
					$"{island},OK,{islandObjects},{islandReaderObjects},{islandContainers.Count},{islandBezier},{islandWater},{islandCurves},{islandPoints},{water.Splines.Count}");
			}
			catch (Exception ex)
			{
				failed++;
				Console.WriteLine($"FAIL {entry.Path}: {ex.GetType().Name}: {ex.Message}");
				islandRows.Add($"{island},FAIL {ex.GetType().Name},0,0,0,0,0,0,0,0");
			}
			done++;
			if (done % 20 == 0)
			{
				Console.WriteLine($"  {done}/{bundles.Count}");
			}
		}

		Write(outDir, "objects-containers.tsv", containers, null);
		Write(outDir, "objects-direct-names.tsv", directNames, readerDirectNames);
		Write(outDir, "objects-paths.tsv", paths, readerPaths);
		Write(outDir, "object-reader-direct-names.tsv", readerDirectNames, null);
		Write(outDir, "object-reader-paths.tsv", readerPaths, null);
		Write(outDir, "bezier-point-signatures.tsv", signatures, null);
		Write(outDir, "bezier-point-tags.tsv", pointTags, null);
		Write(outDir, "bezier-path-children.tsv", bezierChildNames, null);
		Write(outDir, "bezier-tag-values.tsv", tagValues, null);
		File.WriteAllLines(Path.Combine(outDir, "islands-objects.csv"), islandRows, new UTF8Encoding(false));

		Console.WriteLine(
			$"{bundles.Count} bundle(s), {failed} failed, {mismatchedIslands} island(s) with an object-count mismatch; " +
			$"objects file {xmlObjects:N0} / reader {readerObjects:N0}; islands with objects {islandsWithObjects}; " +
			$"containers {containers.Count}; direct names {directNames.Count}; relative paths {paths.Count}");
		Console.WriteLine(
			$"bezier: paths {bezierWater + bezierNonWater:N0} (water {bezierWater:N0}, non-water {bezierNonWater:N0}); " +
			$"curves {curves:N0}; points {points:N0}; points without <p> {pointsWithoutP:N0}; curves without points {curvesWithoutPoint:N0}; " +
			$"reader splines {readerSplines:N0}; reader malformed knots {readerMalformed:N0}");
		return failed == 0 ? 0 : 1;
	}

	private static void CountXml(string island, XElement element, Dictionary<string, Counter> direct, Dictionary<string, Counter> paths, string prefix)
	{
		foreach (XElement child in element.Elements())
		{
			string name = child.Name.LocalName;
			Add(direct, name, island, null);
			string path = prefix.Length == 0 ? name : prefix + "/" + name;
			Add(paths, path, island, null);
			CountXml(island, child, direct, paths, path);
		}
	}

	private static void CountReader(string island, AreaObjectDataNode node, Dictionary<string, Counter> readerDirect, Dictionary<string, Counter> readerPaths, string prefix)
	{
		foreach (AreaObjectDataNode child in node.Children)
		{
			Add(readerDirect, child.Name, island, null);
			string path = prefix.Length == 0 ? child.Name : prefix + "/" + child.Name;
			Add(readerPaths, path, island, null);
			CountReader(island, child, readerDirect, readerPaths, path);
		}
	}

	private static void Add(Dictionary<string, Counter> counters, string key, string island, string? example)
	{
		if (!counters.TryGetValue(key, out Counter? counter))
		{
			counter = new Counter();
			counters[key] = counter;
		}
		counter.Add(island, example);
	}

	private static void CensusBezier(
		string island, XElement item,
		ref int islandBezier, ref int islandWater, ref int islandCurves, ref int islandPoints,
		ref long bezierWater, ref long bezierNonWater, ref long curves, ref long points,
		ref long pointsWithoutP, ref long curvesWithoutPoint,
		Dictionary<string, Counter> signatures, Dictionary<string, Counter> pointTags, Dictionary<string, Counter> tagValues,
		Dictionary<string, Counter> bezierChildNames)
	{
		bool water = item.Elements().Any(child => child.Name.LocalName is "River" or "Lake" or "CoastLine");
		string config = item.Element("DynamicVariation")?.Element("ConfigFilename")?.Value
			?? item.Element("Prop")?.Element("FileName")?.Value
			?? item.Element("guid")?.Value
			?? "?";
		foreach (XElement bezier in item.Elements("BezierPath"))
		{
			islandBezier++;
			if (water)
			{
				islandWater++;
				bezierWater++;
			}
			else
			{
				bezierNonWater++;
			}
			foreach (XElement child in bezier.Elements())
			{
				Add(bezierChildNames, "BezierPath/" + child.Name.LocalName, island, config);
			}
			foreach (XElement path in bezier.Elements("Path"))
			{
				foreach (XElement child in path.Elements())
				{
					Add(bezierChildNames, "Path/" + child.Name.LocalName, island, config);
				}
				foreach (XElement curve in path.Elements("BezierCurve"))
				{
					islandCurves++;
					curves++;
					int count = 0;
					foreach (XElement point in curve.Elements())
					{
						count++;
						islandPoints++;
						points++;
						string signature = string.Join(' ', point.Elements().Select(element => element.Name.LocalName));
						Add(signatures, signature, island, config);
						foreach (XElement tag in point.Elements())
						{
							Add(pointTags, tag.Name.LocalName, island, config);
							if (tag.Name.LocalName is "d" or "u0" or "w" or "c" or "closed" or "flags" or "type")
							{
								string value = tag.Value.Replace('\n', ' ').Replace('\r', ' ').Trim();
								Add(tagValues, tag.Name.LocalName + "=" + (value.Length > 40 ? value[..40] : value), island, config);
							}
						}
						if (!point.Elements().Any(element => element.Name.LocalName == "p"))
						{
							pointsWithoutP++;
						}
					}
					if (count == 0)
					{
						curvesWithoutPoint++;
					}
				}
			}
		}
	}

	private static void Write(string outDir, string name, Dictionary<string, Counter> counters, Dictionary<string, Counter>? reader)
	{
		StringBuilder builder = new();
		builder.AppendLine(reader == null
			? "key\tislands\toccurrences\texamples"
			: "key\tislands\toccurrences\treader_islands\treader_occurrences\texamples");
		foreach ((string key, Counter counter) in counters
			.OrderByDescending(pair => pair.Value.Occurrences)
			.ThenBy(pair => pair.Key, StringComparer.Ordinal))
		{
			builder.Append(key).Append('\t')
				.Append(counter.Islands).Append('\t')
				.Append(counter.Occurrences).Append('\t');
			if (reader != null)
			{
				int readerIslands = reader.TryGetValue(key, out Counter? readerCounter) ? readerCounter.Islands : 0;
				long readerOccurrences = readerCounter?.Occurrences ?? 0;
				builder.Append(readerIslands).Append('\t').Append(readerOccurrences).Append('\t');
			}
			builder.AppendLine(string.Join(" | ", counter.Examples.Take(4)));
		}
		File.WriteAllText(Path.Combine(outDir, name), builder.ToString(), new UTF8Encoding(false));
	}
}
