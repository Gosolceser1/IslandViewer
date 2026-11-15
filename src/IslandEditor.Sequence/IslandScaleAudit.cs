using System.Buffers.Binary;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using IslandEditor.Core.Common;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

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

	/// <summary>
	/// For the prop files that occur on the most islands, resolves the shipped mesh, reads the
	/// engine's own bounds and reports the world size every instance of that prop actually has.
	/// The prop files are selected by measured occurrence, not by name.
	///
	/// <para>The second pass reads each island in the union of the selected props' island sets
	/// exactly once and folds every matching instance into that prop's aggregate, so the test costs
	/// one extra prop-grid read per island rather than one per prop.</para>
	/// </summary>
	private static List<OversizedProp> Oversized(GameProfile profile, IGameDataSource source, Dictionary<string, PropAggregate> aggregates)
	{
		List<OversizedProp> results = new();
		List<(string PropFile, PropAggregate Aggregate, string Mesh, Vector3 Extent, PropWorld World)> chosen = new();
		foreach (KeyValuePair<string, PropAggregate> entry in aggregates
			.OrderByDescending(pair => pair.Value.Islands.Count)
			.ThenByDescending(pair => pair.Value.Instances)
			.Take(OversizedPropBudget))
		{
			string propFile = entry.Key;
			List<string> meshes = MeshFiles(profile, source, propFile);
			if (meshes.Count == 0)
			{
				results.Add(new OversizedProp(propFile, entry.Value, null, null, null, "NOT FOUND: the descriptor names no resolvable .rdm"));
				continue;
			}
			string mesh = meshes.FirstOrDefault(path => path.Contains("_lod0", StringComparison.OrdinalIgnoreCase)) ?? meshes[0];
			if (!source.TryFind(mesh, out _))
			{
				results.Add(new OversizedProp(propFile, entry.Value, mesh, null, null, "NOT FOUND: the named mesh is not in the index"));
				continue;
			}
			(Vector3 Min, Vector3 Max)? bounds = RdmBounds.TryRead(source.Read(mesh), out string reason);
			if (bounds is not { } box)
			{
				results.Add(new OversizedProp(propFile, entry.Value, mesh, null, null, $"NOT FOUND: {reason}"));
				continue;
			}
			chosen.Add((propFile, entry.Value, mesh, box.Max - box.Min, new PropWorld()));
		}

		HashSet<string> islands = new(chosen.SelectMany(entry => entry.Aggregate.Islands), StringComparer.OrdinalIgnoreCase);
		foreach (string islandPath in islands.Order(StringComparer.OrdinalIgnoreCase))
		{
			(List<string> files, List<IslandPropInstance> instances) = ReadPropGrid(profile, source, islandPath);
			if (instances.Count == 0)
			{
				continue;
			}
			float? ws = WorldSize(profile, source, islandPath);
			foreach ((string propFile, PropAggregate _, string _, Vector3 extent, PropWorld world) in chosen)
			{
				List<int> indices = files
					.Select((path, index) => (Path: path, Index: index))
					.Where(entry => string.Equals(entry.Path, propFile, StringComparison.OrdinalIgnoreCase))
					.Select(entry => entry.Index)
					.ToList();
				if (indices.Count == 0)
				{
					continue;
				}
				foreach (IslandPropInstance instance in instances.Where(instance => indices.Contains(instance.FileIndex)))
				{
					Float3 scale = instance.Scale;
					if (!float.IsFinite(scale.X) || !float.IsFinite(scale.Y) || !float.IsFinite(scale.Z))
					{
						continue;
					}
					world.Add(
						scale.X, scale.Y, scale.Z,
						extent.X * MathF.Abs(scale.X),
						extent.Y * MathF.Abs(scale.Y),
						extent.Z * MathF.Abs(scale.Z),
						ws);
				}
			}
		}

		foreach ((string propFile, PropAggregate aggregate, string mesh, Vector3 extent, PropWorld world) in chosen)
		{
			results.Add(new OversizedProp(propFile, aggregate, mesh, extent, world, null));
		}
		// Keep the selection order (most widespread first).
		return results
			.OrderByDescending(result => result.Aggregate.Islands.Count)
			.ThenByDescending(result => result.Aggregate.Instances)
			.ToList();
	}

	/// <summary>
	/// The <c>.rdm</c> files a prop descriptor names, resolved the way
	/// <see cref="IslandSceneLoader"/> resolves them (exact path, then the document's region, then a
	/// suffix match). A <c>.prp</c> is the game's XML dialect and names <c>&lt;MeshFileName&gt;</c>;
	/// a <c>.brp</c> is a FileDB document whose text attributes name the same kind of files.
	/// </summary>
	private static List<string> MeshFiles(GameProfile profile, IGameDataSource source, string propPath)
	{
		string path = propPath;
		if (!source.TryFind(path, out _) && path.EndsWith(".prp", StringComparison.OrdinalIgnoreCase))
		{
			path = path[..^4] + ".brp";
		}
		if (!source.TryFind(path, out _))
		{
			return new List<string>();
		}
		string? region = RegionOf(path);
		List<string> candidates = new();
		if (path.EndsWith(".prp", StringComparison.OrdinalIgnoreCase))
		{
			candidates.AddRange(MeshPath().Matches(Encoding.UTF8.GetString(source.Read(path))).Select(match => match.Value));
		}
		else
		{
			FileDbDocument document;
			try
			{
				document = FileDbDocument.Read(source.Read(path), profile.FileDb, path);
			}
			catch (Exception)
			{
				return new List<string>();
			}
			foreach (FileDbNode node in document.Nodes())
			{
				foreach (FileDbAttribute attribute in node.Attributes)
				{
					string? text = Decode(attribute.Content.ToArray());
					if (text != null)
					{
						candidates.AddRange(MeshPath().Matches(text).Select(match => match.Value));
					}
				}
			}
		}
		List<string> meshes = new();
		foreach (string candidate in candidates.Select(value => value.Replace('\\', '/').Trim()).Distinct(StringComparer.OrdinalIgnoreCase))
		{
			string? resolved = ResolvePath(source, candidate, region);
			if (resolved != null)
			{
				meshes.Add(resolved);
			}
		}
		return meshes;
	}

	private static string? RegionOf(string path)
	{
		string[] parts = path.Split('/');
		if (parts.Length > 2 && parts[0].Equals("data", StringComparison.OrdinalIgnoreCase)
			&& (parts[2].Equals("graphics", StringComparison.OrdinalIgnoreCase)
				|| parts[2].Equals("config", StringComparison.OrdinalIgnoreCase)
				|| parts[2].Equals("shaders", StringComparison.OrdinalIgnoreCase)
				|| parts[2].Equals("sessions", StringComparison.OrdinalIgnoreCase)))
		{
			return parts[1];
		}
		return null;
	}

	private static string? ResolvePath(IGameDataSource source, string value, string? region)
	{
		if (source.TryFind(value, out _))
		{
			return value;
		}
		if (region != null && value.StartsWith("data/", StringComparison.OrdinalIgnoreCase))
		{
			string regional = "data/" + region + "/" + value["data/".Length..];
			if (source.TryFind(regional, out _))
			{
				return regional;
			}
		}
		if (!value.StartsWith("data", StringComparison.OrdinalIgnoreCase))
		{
			return null;
		}
		string suffix = value["data".Length..];
		foreach (string path in source.Paths)
		{
			if (path.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) && source.TryFind(path, out _))
			{
				return path;
			}
		}
		return null;
	}

	/// <summary>Text in a FileDB document is UTF-16LE when every second byte is zero, else UTF-8.</summary>
	private static string? Decode(byte[] bytes)
	{
		if (bytes.Length >= 2 && bytes.Length % 2 == 0)
		{
			bool wide = true;
			for (int i = 1; i < bytes.Length; i += 2)
			{
				if (bytes[i] != 0)
				{
					wide = false;
					break;
				}
			}
			if (wide)
			{
				string text = Encoding.Unicode.GetString(bytes).TrimEnd('\0');
				return text.Length == 0 ? null : text;
			}
		}
		string narrow = Encoding.UTF8.GetString(bytes).TrimEnd('\0');
		return narrow.Length == 0 ? null : narrow;
	}

	[GeneratedRegex(@"[A-Za-z0-9_\-\./\\]*\.rdm", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
	private static partial Regex MeshPath();

}
