using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>
/// Reads the session templates (<c>.a7tinfo</c>) and island infos (<c>.a7minfo</c>). A template's
/// <c>MapTemplate/TemplateElement/Element</c> nodes are the islands the session places: each carries
/// the <c>.a7m</c> path, a UTF-8 label, a 2-float position, a 90° rotation step, the fertility GUIDs
/// and the random-island config. This is the session -> island link, taken from the document.
/// </summary>
public static class SessionAudit
{
	public sealed record Element(string Path, string? Label, float X, float Z, int Rotation90, int FertilityGuids);

	public sealed record Template(string Source, int ElementCount, IReadOnlyList<Element> Elements);

	public static int Run(string gameFolder, string? outPath)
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
		// The FileDB format is the detected install's profile, not a named profile constant.
		GameInstall install = GameInstall.Detect(gameFolder);

		List<Template> templates = new();
		int unreadable = 0;
		int malformed = 0;
		foreach (RdaFileSystemEntry entry in index.Files.Where(file => file.Path.EndsWith(".a7tinfo", StringComparison.OrdinalIgnoreCase)))
		{
			try
			{
				FileDbDocument document = FileDbDocument.Read(reader.Read(entry), install.Profile.FileDb, entry.Path);
				templates.Add(ReadTemplate(document, entry.Path, out int templateMalformed));
				malformed += templateMalformed;
			}
			catch
			{
				unreadable++;
			}
		}

		int elements = templates.Sum(template => template.Elements.Count);
		int resolved = 0;
		int missing = 0;
		List<string> missingPaths = new();
		foreach (Template template in templates)
		{
			foreach (Element element in template.Elements)
			{
				if (index.TryFind(element.Path, out _))
				{
					resolved++;
				}
				else
				{
					missing++;
					if (missingPaths.Count < 20)
					{
						missingPaths.Add($"{template.Source} -> {element.Path}");
					}
				}
			}
		}

		// island infos: the source map each island info points at
		int islandInfos = 0;
		int islandSources = 0;
		int islandSourcesMissing = 0;
		List<string> missingSources = new();
		foreach (RdaFileSystemEntry entry in index.Files.Where(file => file.Path.EndsWith(".a7minfo", StringComparison.OrdinalIgnoreCase)))
		{
			try
			{
				FileDbDocument document = FileDbDocument.Read(reader.Read(entry), install.Profile.FileDb, entry.Path);
				islandInfos++;
				string? source = Text(document, "MapSource/SourceMap")?.Replace('\\', '/');
				if (source == null)
				{
					continue;
				}
				islandSources++;
				if (!index.TryFind(source, out _))
				{
					islandSourcesMissing++;
					if (missingSources.Count < 20)
					{
						missingSources.Add($"{entry.Path} -> {source}");
					}
				}
			}
			catch
			{
				unreadable++;
			}
		}

		Console.WriteLine($"templates {templates.Count:N0}  elements {elements:N0}  resolved {resolved:N0}  missing {missing:N0}  malformed {malformed:N0}  unreadable {unreadable:N0}");
		Console.WriteLine($"island infos {islandInfos:N0}  source maps {islandSources:N0}  missing {islandSourcesMissing:N0}");

		if (outPath != null)
		{
			StringBuilder report = new();
			report.AppendLine("# Session templates");
			report.AppendLine();
			report.AppendLine("| | |");
			report.AppendLine("|---|---:|");
			report.AppendLine($"| `.a7tinfo` templates | {templates.Count:N0} |");
			report.AppendLine($"| island elements | {elements:N0} |");
			report.AppendLine($"| resolved `.a7m` | {resolved:N0} |");
			report.AppendLine($"| missing `.a7m` | {missing:N0} |");
			report.AppendLine($"| elements whose `MapFilePath` did not decode | {malformed:N0} |");
			report.AppendLine($"| `.a7minfo` island infos | {islandInfos:N0} |");
			report.AppendLine($"| source maps | {islandSources:N0} |");
			report.AppendLine($"| source maps missing | {islandSourcesMissing:N0} |");
			report.AppendLine();
			report.AppendLine("## Templates");
			report.AppendLine();
			report.AppendLine("| template | ElementCount | elements with path |");
			report.AppendLine("|---|---:|---:|");
			foreach (Template template in templates.OrderBy(template => template.Source, StringComparer.Ordinal))
			{
				report.AppendLine($"| `{template.Source}` | {template.ElementCount:N0} | {template.Elements.Count:N0} |");
			}
			report.AppendLine();
			report.AppendLine("## First elements");
			report.AppendLine();
			report.AppendLine("| template | path | label | position | rot | fertilities |");
			report.AppendLine("|---|---|---|---:|---:|---:|");
			foreach (Template template in templates.OrderBy(template => template.Source, StringComparer.Ordinal))
			{
				foreach (Element element in template.Elements.Take(3))
				{
					report.AppendLine($"| `{Path.GetFileName(template.Source)}` | `{element.Path}` | {element.Label ?? ""} | {element.X:0.##},{element.Z:0.##} | {element.Rotation90} | {element.FertilityGuids} |");
				}
			}
			if (missingPaths.Count > 0)
			{
				report.AppendLine();
				report.AppendLine("## Missing island paths");
				report.AppendLine();
				report.AppendLine("```");
				foreach (string line in missingPaths)
				{
					report.AppendLine(line);
				}
				report.AppendLine("```");
			}
			if (missingSources.Count > 0)
			{
				report.AppendLine();
				report.AppendLine("## Missing source maps");
				report.AppendLine();
				report.AppendLine("```");
				foreach (string line in missingSources)
				{
					report.AppendLine(line);
				}
				report.AppendLine("```");
			}
			File.WriteAllText(outPath, report.ToString());
			Console.WriteLine($"report -> {outPath}");
		}
		return missing == 0 && islandSourcesMissing == 0 && unreadable == 0 && malformed == 0 ? 0 : 1;
	}

	private static Template ReadTemplate(FileDbDocument document, string source, out int malformed)
	{
		malformed = 0;
		int elementCount = Int(document, "MapTemplate/ElementCount");
		List<Element> elements = new();
		foreach (FileDbNode node in document.Nodes())
		{
			if (!string.Equals(node.Path, "MapTemplate/TemplateElement/Element", StringComparison.Ordinal))
			{
				continue;
			}
			FileDbAttribute? path = node.Attribute("MapFilePath");
			if (path == null)
			{
				continue;
			}
			// No shipped schema declares MapTemplate, so the encoding is not a schema fact: use the
			// same UTF-16/UTF-8 detector as every other text field here and in IslandSceneLoader.
			// A path that still carries a NUL did not decode, and an element dropped for that reason
			// would make the session -> island link look complete while it is not — count it instead.
			string? file = Decode(path.Value.Content);
			if (string.IsNullOrEmpty(file) || file.Contains('\0'))
			{
				malformed++;
				continue;
			}
			file = file.Replace('\\', '/');
			string? label = node.Attribute("IslandLabel") is { } labelAttribute ? Decode(labelAttribute.Content) : null;
			float x = 0f;
			float z = 0f;
			FileDbAttribute? positionAttribute = node.Attribute("Position");
			if (positionAttribute is { } position && position.Content.Length == 8)
			{
				// MapTemplate/TemplateElement/Element/Position is an Int32 pair: "lower-left corner of
				// the island square, in cells" (docs/anno1800/water/ANNO1800-WATER.md (old DATA-DESIGN), 1,400 values over
				// 71/71 session templates, 0..2560). It was read as two float32, which yields denormals
				// (~1e-42) for every real cell coordinate - a decode bug, not a data problem.
				x = BinaryPrimitives.ReadInt32LittleEndian(position.Content);
				z = BinaryPrimitives.ReadInt32LittleEndian(position.Content[4..]);
			}
			FileDbAttribute? rotationAttribute = node.Attribute("Rotation90");
			int rotation = rotationAttribute is { } rotationValue && rotationValue.Content.Length == 1 ? rotationValue.Content[0] : 0;
			FileDbAttribute? fertilityAttribute = node.Attribute("FertilityGuids");
			int fertility = fertilityAttribute is { } fertilityValue ? fertilityValue.Content.Length / 4 : 0;
			elements.Add(new Element(file, label, x, z, rotation, fertility));
		}
		return new Template(source, elementCount, elements);
	}

	private static int Int(FileDbDocument document, string path)
	{
		FileDbAttribute? attribute = document.Attributes(path).FirstOrDefault();
		return attribute is { } value && value.Content.Length == 4 ? BinaryPrimitives.ReadInt32LittleEndian(value.Content) : 0;
	}

	private static string? Text(FileDbDocument document, string path)
	{
		FileDbAttribute? attribute = document.Attributes(path).FirstOrDefault();
		if (attribute is not { } value)
		{
			return null;
		}
		return Decode(value.Content);
	}

	/// <summary>
	/// FileDB text is UTF-16LE when every second byte is zero, else UTF-8. The rule is the same one
	/// <c>IslandSceneLoader.Decode</c> uses, so a field whose encoding is not declared by a schema is
	/// read the same way everywhere.
	/// </summary>
	private static string? Decode(ReadOnlySpan<byte> content)
	{
		byte[] bytes = content.ToArray();
		if (bytes.Length >= 2 && bytes.Length % 2 == 0 && bytes.Where((_, index) => index % 2 == 1).All(b => b == 0))
		{
			string wide = Encoding.Unicode.GetString(bytes).TrimEnd('\0');
			return wide.Length == 0 ? null : wide;
		}
		string narrow = Encoding.UTF8.GetString(bytes).TrimEnd('\0');
		return narrow.Length == 0 ? null : narrow;
	}
}
