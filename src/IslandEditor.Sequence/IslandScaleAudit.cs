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

	/// <summary>Reads one island's scales and folds them into the population totals.</summary>
	private static ScaleRow Audit(
		GameProfile profile,
		IGameDataSource source,
		string islandPath,
		Dictionary<string, PropAggregate> propAggregates,
		Population population)
	{
		(List<string> propFiles, List<IslandPropInstance> propInstances) = ReadPropGrid(profile, source, islandPath);
		FileDbDocument rd3d = FileDbDocument.Read(source.Read(islandPath + "|rd3d.data"), profile.FileDb, islandPath + "|rd3d.data");
		IslandSceneHeader header = IslandSceneLoader.ReadHeader(rd3d);
		GameDataTree gameData = GameDataTree.Read(
			FileDbDocument.Read(source.Read(islandPath + "|gamedata.data"), profile.FileDb, islandPath + "|gamedata.data"),
			profile.FileDb);

		int? gridWidth = header.GridWidth;
		int? gridHeight = header.GridHeight;
		float? unitScale = header.UnitScale;
		float? ws = gridWidth is { } w && unitScale is { } u ? w * u : null;

		// --- prop instances -------------------------------------------------
		List<float> propComponents = new();
		int propNonUnit = 0;
		int propNonFinite = 0;
		int propOutOfRangeIndex = 0;
		HashSet<(float, float, float)> propDistinct = new();
		bool propOutside = false;
		foreach (IslandPropInstance instance in propInstances)
		{
			Float3 scale = instance.Scale;
			if (!float.IsFinite(scale.X) || !float.IsFinite(scale.Y) || !float.IsFinite(scale.Z))
			{
				// Excluded from every range below and counted, so the exclusion is visible.
				propNonFinite++;
				population.PropNonFinite++;
				continue;
			}
			AddComponent(propComponents, scale.X, population.PropHistogram);
			AddComponent(propComponents, scale.Y, population.PropHistogram);
			AddComponent(propComponents, scale.Z, population.PropHistogram);
			population.PropFiniteComponents += 3;
			if (MathF.Abs(scale.X - 1f) > UnitTolerance || MathF.Abs(scale.Y - 1f) > UnitTolerance || MathF.Abs(scale.Z - 1f) > UnitTolerance)
			{
				propNonUnit++;
			}
			if (scale.X < 0.5f || scale.X > 2f || scale.Y < 0.5f || scale.Y > 2f || scale.Z < 0.5f || scale.Z > 2f)
			{
				propOutside = true;
			}
			propDistinct.Add((scale.X, scale.Y, scale.Z));

			if (instance.FileIndex < 0 || instance.FileIndex >= propFiles.Count)
			{
				propOutOfRangeIndex++;
				continue;
			}
			string propFile = propFiles[instance.FileIndex];
			if (!propAggregates.TryGetValue(propFile, out PropAggregate? aggregate))
			{
				aggregate = new PropAggregate();
				propAggregates[propFile] = aggregate;
			}
			aggregate.Add(islandPath, ws, (scale.X, scale.Y, scale.Z));
		}
		population.PropInstances += propInstances.Count;
		if (propOutside)
		{
			population.PropOutsideIslands.Add(islandPath);
		}
		if (propOutOfRangeIndex > 0)
		{
			population.PropOutOfRangeIndex += propOutOfRangeIndex;
		}

		// --- placement objects ----------------------------------------------
		List<float> placementComponents = new();
		int placementNonUnit = 0;
		int placementMissing = 0;
		int placementMalformed = 0;
		HashSet<(float, float, float)> placementDistinct = new();
		foreach (AreaObjectPlacement placement in gameData.StaticPlacements)
		{
			if (TryParsePlacementScale(placement.Scale, out Vector3 scale, out bool hexForm))
			{
				if (hexForm)
				{
					population.HexFormPlacements++;
					// What the shipped reader makes of the same bytes, for the discrepancy section.
					if (IslandPlacementAssets.TryParseScale(placement.Scale, out Vector3 shipped)
						&& (MathF.Abs(shipped.X - scale.X) > 1e-3f * MathF.Max(1f, MathF.Abs(scale.X))
							|| MathF.Abs(shipped.Y - scale.Y) > 1e-3f * MathF.Max(1f, MathF.Abs(scale.Y))
							|| MathF.Abs(shipped.Z - scale.Z) > 1e-3f * MathF.Max(1f, MathF.Abs(scale.Z))))
					{
						population.HexFormMisread++;
						if (population.HexFormSamples.Count < 10)
						{
							population.HexFormSamples.Add($"{islandPath}\t'{placement.Scale}'\tcorrect ({N(scale.X)}, {N(scale.Y)}, {N(scale.Z)})\tshipped reader ({N(shipped.X)}, {N(shipped.Y)}, {N(shipped.Z)})");
						}
					}
				}
				if (MathF.Abs(scale.X) > OutlierMagnitude || MathF.Abs(scale.Y) > OutlierMagnitude || MathF.Abs(scale.Z) > OutlierMagnitude)
				{
					// Not clamped and not dropped: the raw shipped text and what the reader made of it
					// are printed, because a magnitude this far outside every other placement is a
					// parse question, not a value to average into the population.
					if (population.OutlierSamples.Count < 40)
					{
						population.OutlierSamples.Add($"{islandPath}\t'{placement.Scale}'\t-> ({N(scale.X)}, {N(scale.Y)}, {N(scale.Z)})\tguid {placement.Guid}");
					}
					population.OutlierScaled++;
				}
				AddComponent(placementComponents, scale.X, population.PlacementHistogram);
				AddComponent(placementComponents, scale.Y, population.PlacementHistogram);
				AddComponent(placementComponents, scale.Z, population.PlacementHistogram);
				population.PlacementFiniteComponents += 3;
				if (MathF.Abs(scale.X - 1f) > UnitTolerance || MathF.Abs(scale.Y - 1f) > UnitTolerance || MathF.Abs(scale.Z - 1f) > UnitTolerance)
				{
					placementNonUnit++;
				}
				placementDistinct.Add((scale.X, scale.Y, scale.Z));
				population.PlacementScaled++;
			}
			else if (string.IsNullOrWhiteSpace(placement.Scale))
			{
				// The engine's own fallback is Vector3.One (IslandGameObject.Read, Floats.Scale ?? 1);
				// it is counted, not folded into the shipped values.
				placementMissing++;
				population.PlacementMissingScale++;
			}
			else
			{
				placementMalformed++;
				population.PlacementMalformedScale++;
				if (population.MalformedSamples.Count < 20)
				{
					population.MalformedSamples.Add($"{islandPath}: '{placement.Scale}'");
				}
			}
		}
		population.Placements += gameData.StaticPlacements.Count;

		return new ScaleRow(
			islandPath,
			ws,
			unitScale,
			gridWidth,
			gridHeight,
			propInstances.Count,
			propComponents,
			propNonUnit,
			propNonFinite,
			propDistinct.Count,
			gameData.StaticPlacements.Count,
			placementComponents,
			placementNonUnit,
			placementMissing,
			placementMalformed,
			placementDistinct);
	}

	private static void AddComponent(List<float> components, float value, int[] histogram)
	{
		components.Add(value);
		histogram[Bucket(value)]++;
	}

	private static int Bucket(float value)
	{
		for (int i = 0; i < HistogramEdges.Length; i++)
		{
			if (value < HistogramEdges[i])
			{
				return i;
			}
		}
		return HistogramEdges.Length;
	}

	/// <summary>
	/// Parses the shipped <c>&lt;Mesh&gt;&lt;Scale&gt;</c> / <c>&lt;Prop&gt;&lt;Scale&gt;</c>.
	///
	/// <para>The text form (one scalar or three numbers) is handed to
	/// <see cref="IslandPlacementAssets.TryParseScale"/>, the shipped reader. The 24-hex-digit form
	/// is a raw FileDB float3 payload, and the XML converter writes those bytes in file order
	/// (little-endian), so each 8-digit group must be assembled little-endian. The shipped reader
	/// used to assemble them big-endian, which turned the overwhelmingly common identity payload
	/// <c>0000803F0000803F0000803F</c> into <c>2.35e-41</c> instead of <c>1.0</c>; that was fixed on
	/// 2026-11-07 (<c>BinaryPrimitives.ReverseEndianness</c>, both overloads), and this audit's own
	/// decode is the independent check that the two now agree.</para>
	/// </summary>
	private static bool TryParsePlacementScale(string? text, out Vector3 scale, out bool hexForm)
	{
		hexForm = false;
		scale = Vector3.One;
		if (string.IsNullOrWhiteSpace(text))
		{
			return false;
		}
		if (text.Length == 24 && IsHex(text) && TryDecodeHexFloat3(text, out float x, out float y, out float z))
		{
			hexForm = true;
			scale = new Vector3(x, y, z);
			return true;
		}
		return IslandPlacementAssets.TryParseScale(text, out scale);
	}

	private static bool IsHex(string text)
	{
		foreach (char c in text)
		{
			bool hex = c is >= '0' and <= '9' or >= 'a' and <= 'f' or >= 'A' and <= 'F';
			if (!hex)
			{
				return false;
			}
		}
		return true;
	}

	/// <summary>Three little-endian f32 values, each written as 8 hex digits in file byte order.</summary>
	private static bool TryDecodeHexFloat3(string text, out float x, out float y, out float z)
	{
		x = y = z = 0f;
		if (!TryDecodeHexFloat(text, 0, out x) || !TryDecodeHexFloat(text, 8, out y) || !TryDecodeHexFloat(text, 16, out z))
		{
			return false;
		}
		return float.IsFinite(x) && float.IsFinite(y) && float.IsFinite(z);
	}

	private static bool TryDecodeHexFloat(string text, int at, out float value)
	{
		value = 0f;
		Span<byte> bytes = stackalloc byte[4];
		for (int i = 0; i < 4; i++)
		{
			if (!byte.TryParse(text.AsSpan(at + i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out bytes[i]))
			{
				return false;
			}
		}
		value = BinaryPrimitives.ReadSingleLittleEndian(bytes);
		return true;
	}

	/// <summary>The prop grid, through the same reader the viewer and the bake use.</summary>
	private static (List<string> Files, List<IslandPropInstance> Instances) ReadPropGrid(GameProfile profile, IGameDataSource source, string islandPath)
	{
		FileDbDocument rd3d = FileDbDocument.Read(source.Read(islandPath + "|rd3d.data"), profile.FileDb, islandPath + "|rd3d.data");
		return IslandSceneLoader.ReadPropGrid(rd3d);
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

	private static float? WorldSize(GameProfile profile, IGameDataSource source, string islandPath)
	{
		FileDbDocument rd3d = FileDbDocument.Read(source.Read(islandPath + "|rd3d.data"), profile.FileDb, islandPath + "|rd3d.data");
		IslandSceneHeader header = IslandSceneLoader.ReadHeader(rd3d);
		return header.GridWidth is { } width && header.UnitScale is { } unit ? width * unit : null;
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
