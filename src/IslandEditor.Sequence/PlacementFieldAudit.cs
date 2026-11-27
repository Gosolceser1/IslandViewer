using System.Globalization;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>
/// <c>SequenceCore --placement-fields &lt;game&gt; &lt;tsv&gt;</c> (Anno 1800): every field path the islands' static
/// placements (<c>AreaObjectManager/*/objects/None</c>) carry, over all islands, with its count, the number of
/// distinct values, examples, and whether <see cref="GameDataTree"/> reads it into <see cref="AreaObjectPlacement"/>.
/// A transform-bearing field nobody reads is a placement the viewer cannot get right.
/// </summary>
public static class PlacementFieldAudit
{
	/// <summary>The paths GameDataTree maps onto AreaObjectPlacement (GameDataTree.ReadPlacements).</summary>
	private static readonly HashSet<string> Read = new(StringComparer.Ordinal)
	{
		"guid", "ObjectFolderID", "Position", "Direction", "Variation", "Prop/Position", "Mesh/Scale", "Prop/Scale",
		"Mesh/Orientation", "Prop/Rotation", "Prop/Color", "Mesh/DyeColorDetail", "DynamicVariation/ConfigFilename",
	};

	public static int Run(string gameFolder, string tsvPath)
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

		Dictionary<string, (int Count, HashSet<string> Islands, HashSet<string> Values)> fields = new(StringComparer.Ordinal);
		int placements = 0;
		TextWriter console = Console.Out;
		foreach (string island in IslandContainers.Find(source).Distinct(StringComparer.OrdinalIgnoreCase))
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
				Console.WriteLine($"FAILED   {island}: {ex.GetType().Name}: {ex.Message}");
				continue;
			}
			string stem = Path.GetFileNameWithoutExtension(island.Split('|')[0]);
			foreach (AreaObjectPlacement placement in tree.StaticPlacements)
			{
				placements++;
				Walk(placement.Data, "", stem);
			}
		}

		void Walk(AreaObjectDataNode node, string prefix, string island)
		{
			foreach (AreaObjectDataNode child in node.Children)
			{
				string path = prefix.Length == 0 ? child.Name : prefix + "/" + child.Name;
				if (child.Children.Count == 0)
				{
					if (!fields.TryGetValue(path, out var entry))
					{
						entry = (0, new HashSet<string>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal));
					}
					entry.Islands.Add(island);
					if (entry.Values.Count < 2000)
					{
						entry.Values.Add(child.Value ?? "");
					}
					fields[path] = (entry.Count + 1, entry.Islands, entry.Values);
				}
				else
				{
					Walk(child, path, island);
				}
			}
		}

		StringBuilder tsv = new();
		tsv.AppendLine("path\tread\tcount\tislands\tdistinctValues\texamples");
		foreach ((string path, var entry) in fields.OrderByDescending(pair => pair.Value.Count))
		{
			tsv.Append(path).Append('\t').Append(Read.Contains(path) ? 1 : 0).Append('\t').Append(entry.Count).Append('\t')
				.Append(entry.Islands.Count).Append('\t').Append(entry.Values.Count >= 2000 ? "2000+" : entry.Values.Count.ToString(CultureInfo.InvariantCulture)).Append('\t')
				.AppendLine(string.Join(" | ", entry.Values.Take(4)));
		}
		File.WriteAllText(tsvPath, tsv.ToString());
		Console.WriteLine($"placements {placements:N0}, {fields.Count} distinct field path(s), {fields.Keys.Count(Read.Contains)} read by GameDataTree");
		Console.WriteLine($"tsv -> {tsvPath}");
		return 0;
	}
}
