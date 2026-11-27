using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>
/// Enumerates every element and attribute path of every island bundle's two FileDB members
/// (<c>rd3d.data</c> and <c>gamedata.data</c>), across the population, without writing XML.
///
/// <para>One pass per document: each node contributes its element path, each attribute contributes
/// <c>element/attribute</c> with a rendered value. Values are rendered only when they are small;
/// a large payload records its byte length instead of being split, so the run stays linear.</para>
/// </summary>
public static class IslandDataAudit
{
	private const int DistinctCap = 12;

	private sealed class Rec
	{
		public int Files;
		public long Occ;
		public long BigTexts;
		public long MaxChars;
		public long Min = long.MaxValue;
		public long Max = long.MinValue;
		public bool AnyNumber;
		public readonly HashSet<string> Distinct = new(StringComparer.Ordinal);
	}

	public static int Run(string gameFolder, string outCsv, string? filter)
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

		// Islands by content (IslandContainers), not by extension.
		IReadOnlySet<string> islandSet = IslandContainers.Set(new ArchiveGameDataSource(index, reader));
		List<RdaFileSystemEntry> bundles = index.Files
			.Where(file => islandSet.Contains(file.Path))
			.Where(file => filter == null || file.Path.Contains(filter, StringComparison.OrdinalIgnoreCase))
			.OrderBy(file => file.Path, StringComparer.OrdinalIgnoreCase)
			.ToList();

		Dictionary<string, Dictionary<string, Rec>> docs = new(StringComparer.Ordinal);
		List<string> islandRows = new()
		{
			"island,bundle,worldSize,gridWidth,gridHeight,unitScale,pageSize,minMeshLevel,levels,materialMap,coarseHeight,waterInfos,waterFlow,propFiles,propInstances,tintLevels,normalLevels,materialSet"
		};

		int done = 0;
		int failed = 0;
		foreach (RdaFileSystemEntry entry in bundles)
		{
			string bundlePath = entry.Path;
			string name = Path.GetFileNameWithoutExtension(bundlePath);
			try
			{
				byte[] bytes = reader.Read(entry);
				using RdaArchive archive = RdaArchive.FromBytes(bundlePath, bytes);
				Dictionary<string, string> scalars = new(StringComparer.Ordinal);
				Dictionary<string, int> nodeCounts = new(StringComparer.Ordinal);
				bool sawRd3d = false;
				foreach (RdaEntry member in archive.Files)
				{
					string memberName = Path.GetFileName(member.Path);
					string? key = memberName.Equals("rd3d.data", StringComparison.OrdinalIgnoreCase) ? "rd3d"
						: memberName.Equals("gamedata.data", StringComparison.OrdinalIgnoreCase) ? "gamedata"
						: null;
					if (key == null)
					{
						continue;
					}
					byte[] documentBytes = archive.Read(member);
					FileDbDocument document = FileDbDocument.Read(documentBytes, install.Profile.FileDb, bundlePath + "|" + memberName);
					Walk(docs, key, document, name, key == "rd3d" ? scalars : null, key == "rd3d" ? nodeCounts : null);
					if (key == "rd3d")
					{
						sawRd3d = true;
					}
				}
				if (sawRd3d)
				{
					islandRows.Add(Summary(name, bundlePath, scalars, nodeCounts));
				}
			}
			catch (Exception ex)
			{
				failed++;
				Console.WriteLine($"FAIL {bundlePath}: {ex.GetType().Name}: {ex.Message}");
			}
			done++;
			if (done % 10 == 0)
			{
				Console.WriteLine($"  {done}/{bundles.Count}");
			}
		}

		string dir = Path.GetDirectoryName(Path.GetFullPath(outCsv)) ?? ".";
		Directory.CreateDirectory(dir);
		foreach ((string key, Dictionary<string, Rec> paths) in docs)
		{
			string file = Path.Combine(dir, $"paths-{key}.tsv");
			using StreamWriter writer = new(file, false, new UTF8Encoding(false));
			writer.WriteLine("path\tfiles\toccurrences\tbig_texts\tmax_chars\tmin\tmax\tdistinct");
			foreach ((string path, Rec rec) in paths.OrderBy(pair => pair.Key, StringComparer.Ordinal))
			{
				string distinct = string.Join(" | ", rec.Distinct.OrderBy(v => v, StringComparer.Ordinal).Take(DistinctCap));
				writer.WriteLine(string.Join('\t',
					path,
					rec.Files.ToString(CultureInfo.InvariantCulture),
					rec.Occ.ToString(CultureInfo.InvariantCulture),
					rec.BigTexts.ToString(CultureInfo.InvariantCulture),
					rec.MaxChars.ToString(CultureInfo.InvariantCulture),
					rec.AnyNumber ? rec.Min.ToString(CultureInfo.InvariantCulture) : "",
					rec.AnyNumber ? rec.Max.ToString(CultureInfo.InvariantCulture) : "",
					distinct));
			}
			Console.WriteLine($"{key}: {paths.Count} paths -> {file}");
		}
		string islandFile = Path.Combine(dir, "islands.csv");
		File.WriteAllLines(islandFile, islandRows, new UTF8Encoding(false));
		Console.WriteLine($"{bundles.Count} bundle(s), {failed} failed, {islandRows.Count - 1} island row(s) -> {islandFile}");
		return failed == 0 ? 0 : 1;
	}

	private static void Walk(Dictionary<string, Dictionary<string, Rec>> docs, string key, FileDbDocument document,
		string island, Dictionary<string, string>? scalars, Dictionary<string, int>? nodeCounts)
	{
		if (!docs.TryGetValue(key, out Dictionary<string, Rec>? paths))
		{
			paths = new Dictionary<string, Rec>(StringComparer.Ordinal);
			docs[key] = paths;
		}
		HashSet<string> seen = new(StringComparer.Ordinal);
		foreach (FileDbNode node in document.Nodes())
		{
			string element = node.Path;
			Rec elementRec = Get(paths, element);
			elementRec.Occ++;
			if (seen.Add("E:" + element))
			{
				elementRec.Files++;
			}
			if (nodeCounts != null)
			{
				nodeCounts.TryGetValue(element, out int n);
				nodeCounts[element] = n + 1;
			}
			foreach (FileDbAttribute attribute in node.Attributes)
			{
				string path = element + "/" + attribute.Name;
				Rec rec = Get(paths, path);
				rec.Occ++;
				if (seen.Add(path))
				{
					rec.Files++;
				}
				if (nodeCounts != null)
				{
					nodeCounts.TryGetValue(path, out int count);
					nodeCounts[path] = count + 1;
				}
				ReadOnlySpan<byte> content = attribute.Content;
				if (content.Length == 0)
				{
					continue;
				}
				if (content.Length > 4096)
				{
					rec.BigTexts++;
					if (content.Length > rec.MaxChars)
					{
						rec.MaxChars = content.Length;
					}
					continue;
				}
				string text = Format(content);
				if (rec.Distinct.Count < DistinctCap)
				{
					rec.Distinct.Add(text.Length > 40 ? text[..40] : text);
				}
				if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out long number))
				{
					rec.AnyNumber = true;
					rec.Min = Math.Min(rec.Min, number);
					rec.Max = Math.Max(rec.Max, number);
				}
				scalars?.TryAdd(path, text);
			}
		}
	}

	private static Rec Get(Dictionary<string, Rec> paths, string path)
	{
		if (!paths.TryGetValue(path, out Rec? rec))
		{
			rec = new Rec();
			paths[path] = rec;
		}
		return rec;
	}

	private static string Format(ReadOnlySpan<byte> content)
	{
		switch (content.Length)
		{
			case 1:
				return content[0].ToString(CultureInfo.InvariantCulture);
			case 2:
				return BinaryPrimitives.ReadInt16LittleEndian(content).ToString(CultureInfo.InvariantCulture);
			case 4:
			{
				int value = BinaryPrimitives.ReadInt32LittleEndian(content);
				if (Math.Abs((long)value) < 100_000)
				{
					return value.ToString(CultureInfo.InvariantCulture);
				}
				float single = BitConverter.Int32BitsToSingle(value);
				if (float.IsFinite(single) && MathF.Abs(single) < 1e7f)
				{
					return string.Create(CultureInfo.InvariantCulture, $"{value} (f {single:0.######})");
				}
				return value.ToString(CultureInfo.InvariantCulture);
			}
			case 8:
			{
				long value = BinaryPrimitives.ReadInt64LittleEndian(content);
				return value.ToString(CultureInfo.InvariantCulture);
			}
		}
		string? text = TryText(content);
		if (text != null)
		{
			return text;
		}
		if (content.Length % 4 == 0 && content.Length >= 8)
		{
			List<string> floats = new(content.Length / 4);
			for (int i = 0; i < content.Length; i += 4)
			{
				float value = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(content[i..]));
				if (!float.IsFinite(value) || MathF.Abs(value) > 1e7f)
				{
					return $"{content.Length} B";
				}
				floats.Add(value.ToString("0.######", CultureInfo.InvariantCulture));
			}
			return string.Join(", ", floats);
		}
		return $"{content.Length} B";
	}

	/// <summary>
	/// A string payload only. Numeric vectors are not text: a 12-byte position decoded as UTF-8 is
	/// printable by coincidence, so UTF-8 is accepted only when the bytes read as a path/name
	/// (a separator or an extension is present), and UTF-16 only when every high byte is NUL.
	/// </summary>
	private static string? TryText(ReadOnlySpan<byte> content)
	{
		if (content.Length >= 4 && content.Length % 2 == 0)
		{
			bool asciiUtf16 = true;
			for (int i = 1; i < content.Length; i += 2)
			{
				if (content[i] != 0)
				{
					asciiUtf16 = false;
					break;
				}
			}
			if (asciiUtf16)
			{
				string utf16 = Encoding.Unicode.GetString(content).TrimEnd('\0');
				if (utf16.Length > 0 && utf16.All(c => c >= 32 && c < 127))
				{
					return utf16.Length > 80 ? utf16[..80] : utf16;
				}
			}
		}
		if (content.Length >= 4)
		{
			bool printable = true;
			for (int i = 0; i < content.Length; i++)
			{
				if (content[i] < 32 || content[i] >= 127)
				{
					printable = false;
					break;
				}
			}
			if (printable)
			{
				string utf8 = Encoding.ASCII.GetString(content);
				if (utf8.Contains('/') || utf8.Contains('.') || utf8.Contains('_') || utf8.Contains(' '))
				{
					return utf8.Length > 80 ? utf8[..80] : utf8;
				}
			}
		}
		return null;
	}

	/// <summary>A scalar rendered by <see cref="Format"/>: "1023410176 (f 0.03125)" yields the float.</summary>
	private static bool TryScalarFloat(string text, out double value)
	{
		int marker = text.IndexOf("(f ", StringComparison.Ordinal);
		if (marker >= 0)
		{
			string inner = text[(marker + 3)..].TrimEnd(')');
			return double.TryParse(inner, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
		}
		return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
	}

	private static string Summary(string name, string bundlePath, Dictionary<string, string> scalars, Dictionary<string, int> nodeCounts)
	{
		string Scalar(string path) => scalars.TryGetValue(path, out string? value) ? value : "";

		int LevelCount() => nodeCounts.TryGetValue("Terrain/Levels/None", out int n) ? n : 0;
		int Count(string path) => nodeCounts.TryGetValue(path, out int n) ? n : 0;

		string gridWidth = Scalar("Terrain/GridWidth");
		string unitScale = Scalar("Terrain/UnitScale");
		string worldSize = "";
		if (double.TryParse(gridWidth, NumberStyles.Integer, CultureInfo.InvariantCulture, out double grid)
			&& TryScalarFloat(unitScale, out double unit))
		{
			worldSize = (grid * unit).ToString("0.###", CultureInfo.InvariantCulture);
		}
		string materialMap = $"{Scalar("Terrain/MaterialMapWidth")}x{Scalar("Terrain/MaterialMapHeight")}";
		string coarse = $"{Scalar("Terrain/CoarseHeightMap/width")}x{Scalar("Terrain/CoarseHeightMap/height")}";
		string water = $"{Scalar("WaterInfos/width")}x{Scalar("WaterInfos/height")}";
		string flow = $"{Scalar("WaterFlow/width")}x{Scalar("WaterFlow/height")}";
		string tintLevels = Count("Terrain/TintMapLevels/Levels/None").ToString(CultureInfo.InvariantCulture);
		string normalLevels = Count("Terrain/AllNormalMapLevels/Levels/None").ToString(CultureInfo.InvariantCulture);
		return string.Join(',',
			name, bundlePath, worldSize, gridWidth, Scalar("Terrain/GridHeight"), unitScale,
			Scalar("Terrain/PageSize"), Scalar("Terrain/MinMeshLevel"),
			LevelCount().ToString(CultureInfo.InvariantCulture), materialMap, coarse, water, flow,
			Count("PropGrid/FileNames/None").ToString(CultureInfo.InvariantCulture),
			Count("PropGrid/Instances/None").ToString(CultureInfo.InvariantCulture),
			tintLevels, normalLevels, Scalar("Terrain/MaterialSetFileName"));
	}
}
