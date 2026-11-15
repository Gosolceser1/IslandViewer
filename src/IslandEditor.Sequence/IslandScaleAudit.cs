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

	// --- statistics -------------------------------------------------------

	private static float? Min(List<float> values) => values.Count == 0 ? null : values.Min();

	private static float? Max(List<float> values) => values.Count == 0 ? null : values.Max();

	private static float? Mean(List<float> values) => values.Count == 0 ? null : (float)values.Average(value => (double)value);

	/// <summary>
	/// A measured value set kept as value→count, so a prop with hundreds of thousands of instances
	/// costs one entry per distinct world size instead of one per instance.
	/// </summary>
	private sealed class Weighted
	{
		private readonly Dictionary<float, long> _counts = new();

		public long Total { get; private set; }

		public int Distinct => _counts.Count;

		public float? Min => _counts.Count == 0 ? null : _counts.Keys.Min();

		public float? Max => _counts.Count == 0 ? null : _counts.Keys.Max();

		public float? Mean => Total == 0 ? null : (float)(_counts.Sum(entry => (double)entry.Key * entry.Value) / Total);

		public float? Median => Quantile(0.5f);

		public void Add(float value)
		{
			_counts[value] = _counts.GetValueOrDefault(value) + 1;
			Total++;
		}

		/// <summary>Nearest-rank quantile of the measured values.</summary>
		public float? Quantile(float q)
		{
			if (_counts.Count == 0)
			{
				return null;
			}
			long rank = (long)MathF.Round(q * (Total - 1), MidpointRounding.AwayFromZero);
			long seen = 0;
			foreach (KeyValuePair<float, long> entry in _counts.OrderBy(entry => entry.Key))
			{
				seen += entry.Value;
				if (seen > rank)
				{
					return entry.Key;
				}
			}
			return _counts.Keys.Max();
		}

		/// <summary>
		/// Equal-width buckets over the measured range. The edges are derived from the samples, not
		/// chosen: the audit reports the distribution it measured.
		/// </summary>
		public List<(float From, float To, long Count)> Histogram()
		{
			const int Buckets = 6;
			List<(float From, float To, long Count)> result = new();
			if (_counts.Count == 0)
			{
				return result;
			}
			float min = _counts.Keys.Min();
			float max = _counts.Keys.Max();
			if (max <= min)
			{
				result.Add((min, max, Total));
				return result;
			}
			float width = (max - min) / Buckets;
			long[] counts = new long[Buckets];
			foreach (KeyValuePair<float, long> entry in _counts)
			{
				int index = Math.Clamp((int)((entry.Key - min) / width), 0, Buckets - 1);
				counts[index] += entry.Value;
			}
			for (int i = 0; i < Buckets; i++)
			{
				result.Add((min + i * width, i == Buckets - 1 ? max : min + (i + 1) * width, counts[i]));
			}
			return result;
		}
	}

	/// <summary>Pearson product-moment coefficient; <c>null</c> when either side is constant.</summary>
	private static (double R, int N)? Pearson(IEnumerable<(double X, double Y)> points)
	{
		List<(double X, double Y)> list = points.ToList();
		if (list.Count < 3)
		{
			return null;
		}
		double meanX = list.Average(point => point.X);
		double meanY = list.Average(point => point.Y);
		double covariance = list.Sum(point => (point.X - meanX) * (point.Y - meanY));
		double varianceX = list.Sum(point => (point.X - meanX) * (point.X - meanX));
		double varianceY = list.Sum(point => (point.Y - meanY) * (point.Y - meanY));
		if (varianceX <= 0 || varianceY <= 0)
		{
			return null;
		}
		return (covariance / Math.Sqrt(varianceX * varianceY), list.Count);
	}

	private static string N(float? value)
	{
		return value is { } present ? present.ToString("0.########", CultureInfo.InvariantCulture) : "NOT FOUND";
	}

	private static string Corr(double value)
	{
		return value.ToString("0.######", CultureInfo.InvariantCulture);
	}

	private static string Triple((float X, float Y, float Z) value)
	{
		return $"{N(value.X)}|{N(value.Y)}|{N(value.Z)}";
	}

	private static string Quote(string value)
	{
		return value.Contains(',') || value.Contains('"') ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
	}

	// --- CSV --------------------------------------------------------------

	private static string Csv(List<ScaleRow> rows)
	{
		string[] columns =
		[
			"island", "ws", "unitScale", "gridWidth", "gridHeight",
			"propInstances", "propScaleMin", "propScaleMax", "propScaleMean",
			"propNonUnit", "propNonFinite", "propDistinctScaleValues",
			"placementInstances", "placementScaleMin", "placementScaleMax", "placementNonUnit",
			"gamedataScaleValues",
		];
		StringBuilder csv = new();
		csv.AppendLine(string.Join(',', columns));
		foreach (ScaleRow row in rows)
		{
			string[] values =
			[
				Quote(row.Path),
				N(row.WorldSize),
				N(row.UnitScale),
				row.GridWidth?.ToString(CultureInfo.InvariantCulture) ?? "NOT FOUND",
				row.GridHeight?.ToString(CultureInfo.InvariantCulture) ?? "NOT FOUND",
				row.PropInstances.ToString(CultureInfo.InvariantCulture),
				N(Min(row.PropComponents)),
				N(Max(row.PropComponents)),
				N(Mean(row.PropComponents)),
				row.PropNonUnit.ToString(CultureInfo.InvariantCulture),
				row.PropNonFinite.ToString(CultureInfo.InvariantCulture),
				row.PropDistinct.ToString(CultureInfo.InvariantCulture),
				row.Placements.ToString(CultureInfo.InvariantCulture),
				N(Min(row.PlacementComponents)),
				N(Max(row.PlacementComponents)),
				row.PlacementNonUnit.ToString(CultureInfo.InvariantCulture),
				Quote(row.PlacementDistinct.Count == 0 ? "NOT FOUND" : string.Join(';', row.PlacementDistinct.Order().Select(Triple))),
			];
			csv.AppendLine(string.Join(',', values));
		}
		return csv.ToString();
	}

	// --- report -----------------------------------------------------------

	private static string Report(
		List<ScaleRow> rows,
		List<string> failures,
		Population population,
		Dictionary<string, PropAggregate> aggregates,
		List<OversizedProp> oversized,
		int islandCount)
	{
		StringBuilder report = new();
		report.AppendLine("# Scale cross-reference — every shipped island");
		report.AppendLine();
		report.AppendLine($"- islands in the index: {islandCount:N0}; audited: {rows.Count:N0}; failed to load: {failures.Count:N0}");
		report.AppendLine($"- prop instances: {population.PropInstances:N0}; finite scale components: {population.PropFiniteComponents:N0}; non-finite instances (excluded from ranges): {population.PropNonFinite:N0}");
		report.AppendLine($"- placement objects: {population.Placements:N0}; with a shipped scale: {population.PlacementScaled:N0}; without: {population.PlacementMissingScale:N0}; unparsable: {population.PlacementMalformedScale:N0}");
		report.AppendLine();
		report.AppendLine("Sources: `rd3d.data` `Terrain/GridWidth`·`Terrain/UnitScale` and `PropGrid/Instances/None/Scale`;");
		report.AppendLine("`gamedata.data` `AreaObjectManager/*/objects/*/Mesh/Scale` (or `Prop/Scale`); mesh extents from");
		report.AppendLine("`.rdm` `meta+0x1C`/`meta+0x28` (`docs/anno1800/island/PROP-MODELS.md` §4.3). No value is typed in.");
		report.AppendLine();

		report.AppendLine("## Prop-scale distribution (all three axes of every finite instance)");
		report.AppendLine();
		report.AppendLine("| bucket | prop components | placement components |");
		report.AppendLine("|---|---:|---:|");
		for (int i = 0; i < HistogramLabels.Length; i++)
		{
			report.AppendLine($"| {HistogramLabels[i]} | {population.PropHistogram[i]:N0} | {population.PlacementHistogram[i]:N0} |");
		}
		report.AppendLine();

		report.AppendLine("## Per-island ranges");
		report.AppendLine();
		report.AppendLine($"- prop scale range over the whole population: {N(Min(rows.SelectMany(row => row.PropComponents).ToList()))} .. {N(Max(rows.SelectMany(row => row.PropComponents).ToList()))}");
		report.AppendLine($"- prop scale mean over the whole population: {N(Mean(rows.SelectMany(row => row.PropComponents).ToList()))}");
		report.AppendLine($"- islands with every prop instance at unit scale: {rows.Count(row => row.PropInstances > 0 && row.PropNonUnit == 0):N0} of {rows.Count(row => row.PropInstances > 0):N0} islands that carry props");
		report.AppendLine($"- islands with any prop scale outside [0.5, 2.0]: {population.PropOutsideIslands.Count:N0}");
		report.AppendLine();

		report.AppendLine("## Scale against the island frame");
		report.AppendLine();
		report.AppendLine("`ws = GridWidth · UnitScale`. Pearson r is over islands, using the island's mean prop scale.");
		report.AppendLine();
		report.AppendLine("| pair | r | n |");
		report.AppendLine("|---|---:|---:|");
		AddCorrelation(report, "prop mean ~ ws", rows.Where(row => row.PropInstances > 0 && row.WorldSize != null).Select(row => ((double)row.WorldSize!.Value, (double)Mean(row.PropComponents)!.Value)));
		AddCorrelation(report, "prop mean ~ unitScale", rows.Where(row => row.PropInstances > 0 && row.UnitScale != null).Select(row => ((double)row.UnitScale!.Value, (double)Mean(row.PropComponents)!.Value)));
		AddCorrelation(report, "prop mean ~ gridWidth", rows.Where(row => row.PropInstances > 0 && row.GridWidth != null).Select(row => ((double)row.GridWidth!.Value, (double)Mean(row.PropComponents)!.Value)));
		AddCorrelation(report, "placement mean ~ ws", rows.Where(row => row.PlacementComponents.Count > 0 && row.WorldSize != null).Select(row => ((double)row.WorldSize!.Value, (double)Mean(row.PlacementComponents)!.Value)));
		AddCorrelation(report, "placement mean ~ unitScale", rows.Where(row => row.PlacementComponents.Count > 0 && row.UnitScale != null).Select(row => ((double)row.UnitScale!.Value, (double)Mean(row.PlacementComponents)!.Value)));
		report.AppendLine();

		report.AppendLine("### By world size");
		report.AppendLine();
		report.AppendLine("| ws | islands | prop instances | prop min | prop max | prop mean | placement mean |");
		report.AppendLine("|---:|---:|---:|---:|---:|---:|---:|");
		foreach (IGrouping<float, ScaleRow> group in rows.Where(row => row.WorldSize != null).GroupBy(row => row.WorldSize!.Value).OrderBy(group => group.Key))
		{
			List<float> components = group.SelectMany(row => row.PropComponents).ToList();
			List<float> placement = group.SelectMany(row => row.PlacementComponents).ToList();
			report.AppendLine($"| {N(group.Key)} | {group.Count()} | {group.Sum(row => row.PropInstances):N0} | {N(Min(components))} | {N(Max(components))} | {N(Mean(components))} | {N(Mean(placement))} |");
		}
		report.AppendLine();

		report.AppendLine("### By unit scale");
		report.AppendLine();
		report.AppendLine("| unitScale | islands | ws values | prop mean | placement mean |");
		report.AppendLine("|---:|---:|---|---:|---:|");
		foreach (IGrouping<float, ScaleRow> group in rows.Where(row => row.UnitScale != null).GroupBy(row => row.UnitScale!.Value).OrderBy(group => group.Key))
		{
			List<float> components = group.SelectMany(row => row.PropComponents).ToList();
			List<float> placement = group.SelectMany(row => row.PlacementComponents).ToList();
			string sizes = string.Join(", ", group.Select(row => row.WorldSize).Where(value => value != null).Distinct().Order().Select(value => N(value)));
			report.AppendLine($"| {N(group.Key)} | {group.Count()} | {sizes} | {N(Mean(components))} | {N(Mean(placement))} |");
		}
		report.AppendLine();

		report.AppendLine("## Islands with a prop scale outside [0.5, 2.0]");
		report.AppendLine();
		if (population.PropOutsideIslands.Count == 0)
		{
			report.AppendLine("None.");
		}
		else
		{
			report.AppendLine("| island | ws | prop instances | prop min | prop max | prop non-unit | distinct values |");
			report.AppendLine("|---|---:|---:|---:|---:|---:|---:|");
			foreach (ScaleRow row in rows.Where(row => population.PropOutsideIslands.Contains(row.Path)).OrderBy(row => row.Path))
			{
				report.AppendLine($"| `{row.Path}` | {N(row.WorldSize)} | {row.PropInstances:N0} | {N(Min(row.PropComponents))} | {N(Max(row.PropComponents))} | {row.PropNonUnit:N0} | {row.PropDistinct:N0} |");
			}
		}
		report.AppendLine();

		report.AppendLine("## Prop world size — bounds × instance scale");
		report.AppendLine();
		report.AppendLine($"The {oversized.Count} prop file(s) that occur on the most islands, selected by measured occurrence.");
		report.AppendLine("`height` = `(boundsMax.y − boundsMin.y) · |scale.y|`; `footprint` = the larger of the X and Z extents.");
		report.AppendLine();
		foreach (OversizedProp prop in oversized)
		{
			report.AppendLine($"### `{prop.PropFile}`");
			report.AppendLine();
			report.AppendLine($"- islands: {prop.Aggregate.Islands.Count:N0}; instances: {prop.Aggregate.Instances:N0}; distinct scale values: {prop.Aggregate.Scales.Count:N0}");
			report.AppendLine($"- mesh: `{prop.Mesh ?? "NOT FOUND"}`");
			Vector3? extent = prop.Extent;
			if (extent is { } box)
			{
				report.AppendLine($"- mesh extent (`meta+0x1C`/`+0x28`): ({N(box.X)}, {N(box.Y)}, {N(box.Z)}) WS");
			}
			if (prop.Problem != null || prop.World == null)
			{
				report.AppendLine($"- {prop.Problem ?? "NOT FOUND: no instance was measured"}");
				report.AppendLine();
				continue;
			}
			PropWorld world = prop.World;
			Weighted height = world.Heights;
			Weighted footprint = world.Footprints;
			report.AppendLine($"- height WS: min {N(height.Min)} p25 {N(height.Quantile(0.25f))} median {N(height.Median)} p75 {N(height.Quantile(0.75f))} mean {N(height.Mean)} max {N(height.Max)}");
			report.AppendLine($"- footprint WS: min {N(footprint.Min)} median {N(footprint.Median)} mean {N(footprint.Mean)} max {N(footprint.Max)}");
			report.AppendLine($"- height / ws: min {N(world.MinFraction)} mean {N(world.MeanFraction)} max {N(world.MaxFraction)}");
			report.AppendLine($"- distinct world heights: {world.Heights.Distinct:N0} across {world.Count:N0} instance(s) — the world size is {(world.Heights.Distinct == 1 ? "constant, so the scale normalises this prop" : "not constant, so the per-instance scale changes the world size")}");
			if (height.Min is { } low && height.Max is { } high && low > 0f)
			{
				report.AppendLine($"- max/min height ratio: {N(high / low)}");
			}
			report.AppendLine();
			report.AppendLine("Most frequent scales for this prop:");
			report.AppendLine();
			report.AppendLine("| scale | instances | height WS | footprint WS |");
			report.AppendLine("|---|---:|---:|---:|");
			foreach (KeyValuePair<(float X, float Y, float Z), int> entry in prop.Aggregate.Scales
				.OrderByDescending(entry => entry.Value)
				.ThenBy(entry => entry.Key)
				.Take(8))
			{
				float scaleHeight = extent is { } size ? size.Y * MathF.Abs(entry.Key.Y) : float.NaN;
				float scaleFootprint = extent is { } size2 ? MathF.Max(size2.X * MathF.Abs(entry.Key.X), size2.Z * MathF.Abs(entry.Key.Z)) : float.NaN;
				report.AppendLine($"| {Triple(entry.Key)} | {entry.Value:N0} | {N(scaleHeight)} | {N(scaleFootprint)} |");
			}
			report.AppendLine();
			report.AppendLine("World-height distribution (equal-width buckets over the measured min..max):");
			report.AppendLine();
			report.AppendLine("| height WS from | to | instances |");
			report.AppendLine("|---:|---:|---:|");
			foreach ((float From, float To, long Count) bucket in world.Heights.Histogram())
			{
				report.AppendLine($"| {N(bucket.From)} | {N(bucket.To)} | {bucket.Count:N0} |");
			}
			report.AppendLine();
			report.AppendLine("The same prop against each island frame it occurs in:");
			report.AppendLine();
			report.AppendLine("| ws | instances | mean height WS | mean height / ws |");
			report.AppendLine("|---:|---:|---:|---:|");
			foreach (KeyValuePair<float, (double HeightSum, long Count)> entry in world.ByWorldSize.OrderBy(entry => entry.Key))
			{
				double meanHeight = entry.Value.HeightSum / entry.Value.Count;
				report.AppendLine($"| {N(entry.Key)} | {entry.Value.Count:N0} | {N((float)meanHeight)} | {N((float)(meanHeight / entry.Key))} |");
			}
			report.AppendLine();
		}

		report.AppendLine("## Scale values the gamedata carries");
		report.AppendLine();
		report.AppendLine("| scale | islands carrying it |");
		report.AppendLine("|---|---:|");
		Dictionary<(float, float, float), int> placementScales = new();
		foreach (ScaleRow row in rows)
		{
			foreach ((float, float, float) scale in row.PlacementDistinct)
			{
				placementScales[scale] = placementScales.GetValueOrDefault(scale) + 1;
			}
		}
		const int ScaleTableBudget = 25;
		foreach (KeyValuePair<(float, float, float), int> entry in placementScales
			.OrderByDescending(entry => entry.Value)
			.ThenBy(entry => entry.Key)
			.Take(ScaleTableBudget))
		{
			report.AppendLine($"| {Triple(entry.Key)} | {entry.Value:N0} |");
		}
		if (placementScales.Count > ScaleTableBudget)
		{
			report.AppendLine();
			report.AppendLine($"{placementScales.Count - ScaleTableBudget:N0} further distinct scale value(s) are not listed here; the CSV's `gamedataScaleValues` column carries the full set per island.");
		}
		report.AppendLine();
		report.AppendLine("`placementInstances` in the CSV counts every object the island's `gamedata.data` carries; the range and");
		report.AppendLine("`placementNonUnit` cover only the objects that actually ship a `<Mesh><Scale>` or `<Prop><Scale>`. An");
		report.AppendLine("object without one uses the engine's own `Vector3.One` (`IslandGameObject.Read`, `Floats.Scale ?? 1`) and");
		report.AppendLine($"is counted separately: {population.PlacementMissingScale:N0} object(s) on this population.");

		if (population.MalformedSamples.Count > 0)
		{
			report.AppendLine();
			report.AppendLine("### Unparsable placement scales");
			report.AppendLine();
			report.AppendLine("```");
			foreach (string sample in population.MalformedSamples)
			{
				report.AppendLine(sample);
			}
			report.AppendLine("```");
		}

		if (population.OutlierSamples.Count > 0)
		{
			report.AppendLine();
			report.AppendLine("### Placement scales above the reporting threshold");
			report.AppendLine();
			report.AppendLine($"{population.OutlierScaled:N0} placement(s) parse to a component larger than {N(OutlierMagnitude)}. The raw shipped");
			report.AppendLine("text is printed so the parse can be judged; the values are not clamped and are still in the CSV.");
			report.AppendLine();
			report.AppendLine("```");
			foreach (string sample in population.OutlierSamples)
			{
				report.AppendLine(sample);
			}
			report.AppendLine("```");
		}

		report.AppendLine();
		report.AppendLine("## The hex text form and the shipped reader");
		report.AppendLine();
		report.AppendLine($"{population.HexFormPlacements:N0} of {population.PlacementScaled:N0} scaled placement(s) ship their scale as a raw 24-hex-digit");
		report.AppendLine("FileDB float3 payload instead of decimal text. The XML converter writes those bytes in file");
		report.AppendLine("order (little-endian), so `0000803F0000803F0000803F` is `1.0 1.0 1.0`. The shipped");
		report.AppendLine("`IslandPlacementAssets.TryParseHexFloats` assembles each 8-digit group big-endian, so it reads");
		report.AppendLine($"that identity payload as `2.35e-41` (printed as `0` in a `0.######` format). {population.HexFormMisread:N0} of the");
		report.AppendLine("hex-form placements therefore decode differently from the bytes the game ships. The audit decodes");
		report.AppendLine("them little-endian for every number above; the shipped reader is unchanged.");
		if (population.HexFormSamples.Count > 0)
		{
			report.AppendLine();
			report.AppendLine("```");
			foreach (string sample in population.HexFormSamples)
			{
				report.AppendLine(sample);
			}
			report.AppendLine("```");
		}

		if (failures.Count > 0)
		{
			report.AppendLine();
			report.AppendLine("## Load failures");
			report.AppendLine();
			report.AppendLine("```");
			foreach (string failure in failures)
			{
				report.AppendLine(failure);
			}
			report.AppendLine("```");
		}
		return report.ToString();
	}

	private static void AddCorrelation(StringBuilder report, string label, IEnumerable<(double X, double Y)> points)
	{
		(double R, int N)? correlation = Pearson(points);
		report.AppendLine(correlation is { } value ? $"| {label} | {Corr(value.R)} | {value.N:N0} |" : $"| {label} | n/a (constant or fewer than 3 islands) | — |");
	}

	// --- records ----------------------------------------------------------

	private sealed record ScaleRow(
		string Path,
		float? WorldSize,
		float? UnitScale,
		int? GridWidth,
		int? GridHeight,
		int PropInstances,
		List<float> PropComponents,
		int PropNonUnit,
		int PropNonFinite,
		int PropDistinct,
		int Placements,
		List<float> PlacementComponents,
		int PlacementNonUnit,
		int PlacementMissing,
		int PlacementMalformed,
		HashSet<(float, float, float)> PlacementDistinct);

	private sealed record OversizedProp(
		string PropFile,
		PropAggregate Aggregate,
		string? Mesh,
		Vector3? Extent,
		PropWorld? World,
		string? Problem);

	/// <summary>World-size aggregate for one prop across every instance of it on every island.</summary>
	private sealed class PropWorld
	{
		public long Count { get; private set; }

		public Weighted Heights { get; } = new();

		public Weighted Footprints { get; } = new();

		public float? MinFraction { get; private set; }

		public float? MaxFraction { get; private set; }

		private double _fractionSum;

		private long _fractionCount;

		public float? MeanFraction => _fractionCount == 0 ? null : (float)(_fractionSum / _fractionCount);

		/// <summary>World height per island world size, so the same prop can be compared across frames.</summary>
		public Dictionary<float, (double HeightSum, long Count)> ByWorldSize { get; } = new();

		public void Add(float scaleX, float scaleY, float scaleZ, float extentX, float extentY, float extentZ, float? worldSize)
		{
			Count++;
			float height = extentY * MathF.Abs(scaleY);
			Heights.Add(height);
			Footprints.Add(MathF.Max(extentX * MathF.Abs(scaleX), extentZ * MathF.Abs(scaleZ)));
			if (worldSize is { } ws && ws > 0f)
			{
				float fraction = height / ws;
				MinFraction = MinFraction is { } low ? MathF.Min(low, fraction) : fraction;
				MaxFraction = MaxFraction is { } high ? MathF.Max(high, fraction) : fraction;
				_fractionSum += fraction;
				_fractionCount++;
				(double sum, long count) = ByWorldSize.GetValueOrDefault(ws);
				ByWorldSize[ws] = (sum + height, count + 1);
			}
		}
	}

	/// <summary>Per-prop-file scale census across islands, so the world-size test can pick by occurrence.</summary>
	private sealed class PropAggregate
	{
		public int Instances { get; private set; }

		public HashSet<string> Islands { get; } = new(StringComparer.OrdinalIgnoreCase);

		public Dictionary<(float X, float Y, float Z), int> Scales { get; } = new();

		public void Add(string island, float? worldSize, (float X, float Y, float Z) scale)
		{
			Instances++;
			Islands.Add(island);
			Scales[scale] = Scales.GetValueOrDefault(scale) + 1;
		}
	}

	/// <summary>Population-wide counters filled while the islands are read.</summary>
	private sealed class Population
	{
		public long PropInstances { get; set; }

		public long PropFiniteComponents { get; set; }

		public int PropNonFinite { get; set; }

		public int PropOutOfRangeIndex { get; set; }

		public HashSet<string> PropOutsideIslands { get; } = new(StringComparer.OrdinalIgnoreCase);

		public int[] PropHistogram { get; } = new int[HistogramLabels.Length];

		public long Placements { get; set; }

		public long PlacementFiniteComponents { get; set; }

		public int PlacementScaled { get; set; }

		public int PlacementMissingScale { get; set; }

		public int PlacementMalformedScale { get; set; }

		public int[] PlacementHistogram { get; } = new int[HistogramLabels.Length];

		public List<string> MalformedSamples { get; } = new();

		/// <summary>Placements whose parsed scale is larger than <see cref="OutlierMagnitude"/> on an axis.</summary>
		public List<string> OutlierSamples { get; } = new();

		public int OutlierScaled { get; set; }

		/// <summary>Placements whose scale ships as a raw 24-hex-digit float3 payload.</summary>
		public int HexFormPlacements { get; set; }

		/// <summary>Of those, how many the shipped reader decodes differently from the file's bytes.</summary>
		public int HexFormMisread { get; set; }

		public List<string> HexFormSamples { get; } = new();
	}
}
