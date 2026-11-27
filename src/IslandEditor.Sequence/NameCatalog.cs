using System.Globalization;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>
/// Collects every tag and attribute name the shipped documents declare, family by family. The names
/// come from each document's own dictionary, so this is the game's vocabulary, not ours: it is the
/// list a schema has to cover, and the quickest way to see a field we still do not read.
/// </summary>
public static class NameCatalog
{
	private sealed class Family
	{
		public int Documents;
		public int Failures;
		public readonly HashSet<string> Tags = new(StringComparer.Ordinal);
		public readonly HashSet<string> Attributes = new(StringComparer.Ordinal);
		public readonly Dictionary<string, int> TagDocuments = new(StringComparer.Ordinal);
		public readonly Dictionary<string, int> AttributeDocuments = new(StringComparer.Ordinal);
	}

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

		Dictionary<string, Family> families = new(StringComparer.Ordinal);
		Family FamilyOf(string name)
		{
			if (!families.TryGetValue(name, out Family? family))
			{
				family = new Family();
				families[name] = family;
			}
			return family;
		}

		void Add(string familyName, byte[] bytes, string source)
		{
			Family family = FamilyOf(familyName);
			try
			{
				FileDbDocument document = FileDbDocument.Read(bytes, install.Profile.FileDb, source);
				family.Documents++;
				foreach (FileDbName tag in document.Layout.Tags)
				{
					family.Tags.Add(tag.Name);
					family.TagDocuments[tag.Name] = family.TagDocuments.GetValueOrDefault(tag.Name) + 1;
				}
				foreach (FileDbName attribute in document.Layout.Attributes)
				{
					family.Attributes.Add(attribute.Name);
					family.AttributeDocuments[attribute.Name] = family.AttributeDocuments.GetValueOrDefault(attribute.Name) + 1;
				}
			}
			catch
			{
				family.Failures++;
			}
		}

		// island bundles: gamedata.data + rd3d.data
		IReadOnlySet<string> islandSet = IslandContainers.Set(new ArchiveGameDataSource(index, reader));
		foreach (RdaFileSystemEntry entry in index.Files.Where(file => islandSet.Contains(file.Path)))
		{
			try
			{
				using RdaArchive archive = RdaArchive.FromBytes(entry.Path, reader.Read(entry));
				foreach (RdaEntry member in archive.Files)
				{
					string name = Path.GetFileName(member.Path);
					if (name.Equals("gamedata.data", StringComparison.OrdinalIgnoreCase) || name.Equals("rd3d.data", StringComparison.OrdinalIgnoreCase))
					{
						Add("island " + name, archive.Read(member), entry.Path + "|" + name);
					}
				}
			}
			catch
			{
				FamilyOf("island bundle").Failures++;
			}
		}

		// session templates: gamedata.data
		foreach (RdaFileSystemEntry entry in index.Files.Where(file => file.Path.EndsWith(".a7t", StringComparison.OrdinalIgnoreCase)))
		{
			try
			{
				using RdaArchive archive = RdaArchive.FromBytes(entry.Path, reader.Read(entry));
				foreach (RdaEntry member in archive.Files)
				{
					if (Path.GetFileName(member.Path).Equals("gamedata.data", StringComparison.OrdinalIgnoreCase))
					{
						Add("session gamedata.data", archive.Read(member), entry.Path + "|gamedata.data");
					}
				}
			}
			catch
			{
				FamilyOf("session bundle").Failures++;
			}
		}

		// island pages
		foreach (RdaFileSystemEntry entry in index.Files)
		{
			bool ctt = entry.Path.EndsWith(".ctt", StringComparison.OrdinalIgnoreCase);
			bool tmc = entry.Path.EndsWith(".tmc", StringComparison.OrdinalIgnoreCase);
			if (!ctt && !tmc)
			{
				continue;
			}
			try
			{
				byte[] stored = reader.Read(entry);
				byte[] document = ctt ? IslandPageBytes.DecompressCtt(entry.Path, stored, out _) : stored;
				Add(ctt ? "height page .ctt" : "mesh page .tmc", document, entry.Path);
			}
			catch
			{
				FamilyOf(ctt ? "height page .ctt" : "mesh page .tmc").Failures++;
			}
		}

		// island/session info
		foreach (RdaFileSystemEntry entry in index.Files)
		{
			if (entry.Path.EndsWith(".a7minfo", StringComparison.OrdinalIgnoreCase) || entry.Path.EndsWith(".a7tinfo", StringComparison.OrdinalIgnoreCase))
			{
				Add("island/session info", reader.Read(entry), entry.Path);
			}
		}

		// compiled effects
		foreach (RdaFileSystemEntry entry in index.Files.Where(file => file.Path.StartsWith("data/shaders/cache/", StringComparison.OrdinalIgnoreCase) && file.Path.EndsWith(".fxo", StringComparison.OrdinalIgnoreCase)))
		{
			Add("effect .fxo", reader.Read(entry), entry.Path);
		}

		// props: .brp is the binary FileDB document; .prp is the authoring XML, not a FileDB
		foreach (RdaFileSystemEntry entry in index.Files.Where(file => file.Path.EndsWith(".brp", StringComparison.OrdinalIgnoreCase)))
		{
			Add("prop .brp", reader.Read(entry), entry.Path);
		}

		Console.WriteLine();
		foreach ((string name, Family family) in families.OrderBy(pair => pair.Key, StringComparer.Ordinal))
		{
			Console.WriteLine($"{name,-26} {family.Documents,8:N0} doc  {family.Tags.Count,5} tag  {family.Attributes.Count,5} attr  {family.Failures,5} fail");
		}

		if (outPath != null)
		{
			File.WriteAllText(outPath, Report(families));
			File.WriteAllText(Path.ChangeExtension(outPath, ".csv"), Csv(families));
			Console.WriteLine($"report -> {outPath}");
		}
		return 0;
	}

	private static string Report(Dictionary<string, Family> families)
	{
		StringBuilder report = new();
		report.AppendLine("# Document name catalog");
		report.AppendLine();
		report.AppendLine("Every tag and attribute name the shipped FileDB documents declare, read from each");
		report.AppendLine("document's own dictionary. Grouped by document family.");
		report.AppendLine();
		report.AppendLine("## Families");
		report.AppendLine();
		report.AppendLine("| family | documents | tags | attributes | unreadable |");
		report.AppendLine("|---|---:|---:|---:|---:|");
		foreach ((string name, Family family) in families.OrderBy(pair => pair.Key, StringComparer.Ordinal))
		{
			report.AppendLine($"| `{name}` | {family.Documents:N0} | {family.Tags.Count:N0} | {family.Attributes.Count:N0} | {family.Failures:N0} |");
		}

		Dictionary<string, HashSet<string>> tagFamilies = new(StringComparer.Ordinal);
		Dictionary<string, HashSet<string>> attributeFamilies = new(StringComparer.Ordinal);
		foreach ((string name, Family family) in families)
		{
			foreach (string tag in family.Tags)
			{
				if (!tagFamilies.TryGetValue(tag, out HashSet<string>? set))
				{
					set = new HashSet<string>(StringComparer.Ordinal);
					tagFamilies[tag] = set;
				}
				set.Add(name);
			}
			foreach (string attribute in family.Attributes)
			{
				if (!attributeFamilies.TryGetValue(attribute, out HashSet<string>? set))
				{
					set = new HashSet<string>(StringComparer.Ordinal);
					attributeFamilies[attribute] = set;
				}
				set.Add(name);
			}
		}

		report.AppendLine();
		report.AppendLine($"## Tag names ({tagFamilies.Count:N0} distinct)");
		report.AppendLine();
		report.AppendLine("| tag | families |");
		report.AppendLine("|---|---|");
		foreach ((string tag, HashSet<string> set) in tagFamilies.OrderBy(pair => pair.Key, StringComparer.Ordinal))
		{
			report.AppendLine($"| `{tag}` | {string.Join(", ", set.Order(StringComparer.Ordinal))} |");
		}

		report.AppendLine();
		report.AppendLine($"## Attribute names ({attributeFamilies.Count:N0} distinct)");
		report.AppendLine();
		report.AppendLine("| attribute | families |");
		report.AppendLine("|---|---|");
		foreach ((string attribute, HashSet<string> set) in attributeFamilies.OrderBy(pair => pair.Key, StringComparer.Ordinal))
		{
			report.AppendLine($"| `{attribute}` | {string.Join(", ", set.Order(StringComparer.Ordinal))} |");
		}
		return report.ToString();
	}

	private static string Csv(Dictionary<string, Family> families)
	{
		StringBuilder csv = new();
		csv.AppendLine("kind,family,name,documents");
		foreach ((string name, Family family) in families.OrderBy(pair => pair.Key, StringComparer.Ordinal))
		{
			foreach ((string tag, int count) in family.TagDocuments.OrderBy(pair => pair.Key, StringComparer.Ordinal))
			{
				csv.AppendLine($"tag,{name},{tag},{count}");
			}
			foreach ((string attribute, int count) in family.AttributeDocuments.OrderBy(pair => pair.Key, StringComparer.Ordinal))
			{
				csv.AppendLine($"attribute,{name},{attribute},{count}");
			}
		}
		return csv.ToString();
	}
}
