using System.Globalization;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace BundleCensus;

/// <summary>
/// Every path in the islands' <c>rd3d.data</c>, with the payload bytes it accounts for across the
/// population. The reader's side of the comparison is not measured here — it is read from the code
/// (<c>IslandSceneLoader</c>, <c>TerrainHeader</c>, <c>TerrainGritMap</c>, <c>TerrainMaterialMap</c>,
/// <c>IslandWater</c>) and stated in docs/anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md.
/// </summary>
internal static class Rd3dCensus
{
	private sealed class Block
	{
		public int Islands;
		public long Occurrences;
		public long Bytes;
		public long MaxBytes;
		public string Last = "";
	}

	public static int Run(string gameFolder, string outDir, string? filter)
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

		Dictionary<string, Block> blocks = new(StringComparer.Ordinal);
		int failed = 0;
		int islands = 0;
		long documentBytes = 0;

		foreach (RdaFileSystemEntry entry in index.Files
			.Where(file => file.Path.EndsWith(".a7m", StringComparison.OrdinalIgnoreCase))
			.Where(file => filter == null || file.Path.Contains(filter, StringComparison.OrdinalIgnoreCase))
			.OrderBy(file => file.Path, StringComparer.OrdinalIgnoreCase))
		{
			string island = Path.GetFileNameWithoutExtension(entry.Path);
			try
			{
				byte[] bytes = reader.Read(entry);
				using RdaArchive archive = RdaArchive.FromBytes(entry.Path, bytes);
				RdaEntry member = archive.Files.FirstOrDefault(file => Path.GetFileName(file.Path).Equals("rd3d.data", StringComparison.OrdinalIgnoreCase));
				if (member.Path == null)
				{
					continue;
				}
				byte[] documentBytes2 = archive.Read(member);
				documentBytes += documentBytes2.Length;
				islands++;
				FileDbDocument document = FileDbDocument.Read(documentBytes2, profile.FileDb, entry.Path + "|rd3d.data");
				foreach (FileDbNode node in document.Nodes())
				{
					string path = node.Path;
					if (!blocks.TryGetValue(path, out Block? block))
					{
						block = new Block();
						blocks[path] = block;
					}
					if (!string.Equals(block.Last, island, StringComparison.Ordinal))
					{
						block.Last = island;
						block.Islands++;
					}
					block.Occurrences++;
					foreach (FileDbAttribute attribute in node.Attributes)
					{
						string key = path + "/" + attribute.Name;
						if (!blocks.TryGetValue(key, out Block? field))
						{
							field = new Block();
							blocks[key] = field;
						}
						if (!string.Equals(field.Last, island, StringComparison.Ordinal))
						{
							field.Last = island;
							field.Islands++;
						}
						field.Occurrences++;
						field.Bytes += attribute.Content.Length;
						field.MaxBytes = Math.Max(field.MaxBytes, attribute.Content.Length);
					}
				}
			}
			catch (Exception ex)
			{
				failed++;
				Console.WriteLine($"FAIL {entry.Path}: {ex.GetType().Name}: {ex.Message}");
			}
		}

		StringBuilder table = new();
		table.AppendLine("path\tislands\toccurrences\tbytes_total\tbytes_max");
		foreach ((string path, Block block) in blocks.OrderBy(pair => pair.Key, StringComparer.Ordinal))
		{
			table.Append(path).Append('\t')
				.Append(block.Islands).Append('\t')
				.Append(block.Occurrences).Append('\t')
				.Append(block.Bytes).Append('\t')
				.AppendLine(block.MaxBytes.ToString(CultureInfo.InvariantCulture));
		}
		File.WriteAllText(Path.Combine(outDir, "rd3d-blocks.tsv"), table.ToString(), new UTF8Encoding(false));
		Console.WriteLine($"{islands} rd3d document(s), {documentBytes:N0} B total, {blocks.Count} path(s), {failed} failed");
		return failed == 0 ? 0 : 1;
	}
}
