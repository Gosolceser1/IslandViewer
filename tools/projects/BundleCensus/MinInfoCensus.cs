using System.Globalization;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;
using IslandEditor.Sequence;

namespace BundleCensus;

/// <summary>
/// Every field the shipped <c>.a7minfo</c> carries, against the fields
/// <see cref="IslandCatalog"/> reads. The catalog's own <see cref="IslandCatalog.Entry"/> values are
/// printed beside the raw bytes so a value that is a substitute (0) is visible.
/// </summary>
internal static class MinInfoCensus
{
	private sealed class Field
	{
		public int Islands;
		public long Occurrences;
		public readonly SortedSet<int> Lengths = new();
		public readonly HashSet<string> Samples = new(StringComparer.Ordinal);
		public string Last = "";
	}

	public static int Run(string gameFolder, string outDir)
	{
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
		ArchiveGameDataSource source = new(index, reader);

		Dictionary<string, Field> fields = new(StringComparer.Ordinal);
		IslandCatalog.Catalog catalog = IslandCatalog.Read(source, profile);
		int islands = 0;
		int unreadable = 0;
		int mapSizePresent = 0;
		int withContainer = 0;
		int editorFileVersionNonZero = 0;
		List<string> rows = new() { "island,infoBytes,mapSizeX,mapSizeY,gridX,gridY,editorVersion,sourceMap" };

		foreach (string path in index.Files.Select(file => file.Path).Where(p => p.EndsWith(".a7minfo", StringComparison.OrdinalIgnoreCase)).OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
		{
			string island = Path.GetFileNameWithoutExtension(path);
			byte[] bytes;
			FileDbDocument document;
			try
			{
				bytes = source.Read(path);
				document = FileDbDocument.Read(bytes, profile.FileDb, path);
			}
			catch (Exception ex)
			{
				unreadable++;
				Console.WriteLine($"UNREADABLE {path}: {ex.GetType().Name}: {ex.Message}");
				continue;
			}
			islands++;
			foreach (FileDbNode node in document.Nodes())
			{
				string key = node.Path;
				if (key == "MapSize")
				{
					mapSizePresent++;
				}
				foreach (FileDbAttribute attribute in node.Attributes)
				{
					string fieldKey = key + "/" + attribute.Name;
					if (!fields.TryGetValue(fieldKey, out Field? field))
					{
						field = new Field();
						fields[fieldKey] = field;
					}
					if (!string.Equals(field.Last, island, StringComparison.Ordinal))
					{
						field.Last = island;
						field.Islands++;
					}
					field.Occurrences++;
					ReadOnlySpan<byte> content = attribute.Content;
					field.Lengths.Add(content.Length);
					if (field.Samples.Count < 3 && content.Length is 4 or 2 or 8)
					{
						field.Samples.Add(content.Length switch
						{
							2 => BitConverter.ToInt16(content).ToString(CultureInfo.InvariantCulture),
							4 => $"{BitConverter.ToInt32(content)} ({BitConverter.ToSingle(content):0.####})",
							_ => BitConverter.ToInt64(content).ToString(CultureInfo.InvariantCulture)
						});
					}
					else if (field.Samples.Count < 3 && content.Length > 0)
					{
						field.Samples.Add(Encoding.ASCII.GetString(content[..Math.Min(content.Length, 40)]).TrimEnd('\0'));
					}
				}
			}

			IslandCatalog.Entry? entry = IslandCatalog.Find(catalog, island);
			if (entry != null)
			{
				if (index.TryFind(entry.ContainerPath, out _))
				{
					withContainer++;
				}
				if (entry.EditorFileVersion != 0)
				{
					editorFileVersionNonZero++;
				}
				rows.Add($"{island},{bytes.Length},{entry.MapSizeX},{entry.MapSizeY},{entry.ActiveGridX},{entry.ActiveGridY},{entry.EditorFileVersion},{entry.EditorMapPath}");
			}
		}

		StringBuilder table = new();
		table.AppendLine("field\tislands\toccurrences\tlengths\tvalue_kind\tsamples");
		foreach ((string key, Field field) in fields.OrderBy(pair => pair.Key, StringComparer.Ordinal))
		{
			bool read = key is "MapSize"
				or "ActiveMapGrid/x" or "ActiveMapGrid/y"
				or "MapSource/SourceMap"
				|| (key.StartsWith("Version/VersionList/None/", StringComparison.Ordinal) && key is "Version/VersionList/None/FileTypeName" or "Version/VersionList/None/FileVersion");
			table.Append(key).Append('\t')
				.Append(field.Islands).Append('\t')
				.Append(field.Occurrences).Append('\t')
				.Append(string.Join(',', field.Lengths)).Append('\t')
				.Append(read ? "READ" : "not read").Append('\t')
				.AppendLine(string.Join(" | ", field.Samples));
		}
		File.WriteAllText(Path.Combine(outDir, "a7minfo-fields.tsv"), table.ToString(), new UTF8Encoding(false));
		File.WriteAllLines(Path.Combine(outDir, "a7minfo-islands.csv"), rows, new UTF8Encoding(false));

		Console.WriteLine(
			$"{islands} .a7minfo read, {unreadable} unreadable; MapSize present on {mapSizePresent}; sibling .a7m present on {withContainer}; " +
			$"EditorFile version non-zero on {editorFileVersionNonZero}; {fields.Count} field(s)");
		return unreadable == 0 ? 0 : 1;
	}
}
