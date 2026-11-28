using System.Globalization;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>
/// <c>SequenceCore --particle-population &lt;game&gt; [tsv]</c> (Anno 1800): every <c>PARTICLE</c> entry the shipped
/// islands place, found by the loader's own rule rather than by a name, and read through the same reader the viewer
/// draws from (<see cref="PlacedParticleEffect"/>, gate <see cref="ParticleGate"/>). Each island's static placements
/// are resolved with <see cref="IslandPlacementAssets.ResolvePlacements"/>, each config is walked through its
/// <c>FILE</c> tree, and every entry is listed with its document, FILE chain, <c>.rdp</c>, whether the <c>.rdp</c>
/// decodes, the gate that holds it back (empty: the viewer draws it) and whether the former <c>waterfall</c> name
/// filter let it through.
/// </summary>
public static class ParticlePopulationAudit
{
	public static int Run(string gameFolder, string? tsvPath)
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

		List<string> islandPaths = IslandContainers.Find(source).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToList();
		List<(string Island, AreaObjectPlacement Placement)> all = new();
		int failedIslands = 0;
		TextWriter console = Console.Out;
		foreach (string island in islandPaths)
		{
			try
			{
				Console.SetOut(TextWriter.Null);
				GameDataTree tree;
				try
				{
					FileDbDocument gamedata = FileDbDocument.Read(source.Read(island + "|gamedata.data"), install.Profile.FileDb, island + "|gamedata.data");
					tree = GameDataTree.Read(gamedata, install.Profile.FileDb);
				}
				finally
				{
					Console.SetOut(console);
				}
				foreach (AreaObjectPlacement placement in tree.StaticPlacements)
				{
					all.Add((island, placement));
				}
			}
			catch (Exception ex)
			{
				failedIslands++;
				Console.WriteLine($"FAILED   {island}: {ex.GetType().Name}: {ex.Message}");
			}
		}
		Console.WriteLine($"islands   {islandPaths.Count:N0} found, {failedIslands} unreadable, {all.Count:N0} static placement(s)");

		List<(AreaObjectPlacement Placement, IslandAssetResolution? Resolution)> resolved =
			IslandPlacementAssets.ResolvePlacements(all.Select(entry => entry.Placement).ToList(), source);

		Dictionary<string, List<PlacedParticle>> trees = new(StringComparer.OrdinalIgnoreCase);
		Dictionary<string, (HashSet<string> Islands, int Placements, SortedSet<string> Templates)> use = new(StringComparer.OrdinalIgnoreCase);
		List<string> skipped = new();
		List<string> outOfRange = new();
		Dictionary<string, string> firstPlacement = new(StringComparer.OrdinalIgnoreCase);
		int noConfig = 0;
		for (int i = 0; i < resolved.Count; i++)
		{
			string? path = resolved[i].Resolution?.ConfigPath?.Replace('\\', '/');
			if (path == null)
			{
				noConfig++;
				continue;
			}
			// One walk per config and placement state (Mesh/Conditions, Mesh/SequenceData/CurrentSequenceID).
			ParticleGate.ObjectState objectState = new(resolved[i].Placement.Conditions, resolved[i].Placement.CurrentSequenceId);
			string config = path + " [" + objectState + "]";
			if (!trees.TryGetValue(config, out List<PlacedParticle>? placed))
			{
				placed = source.TryFind(path, out _)
					? PlacedParticleEffect.Read(source, path, skipped, effect =>
					{
						int bad = effect.SequenceParticleIds.Count(id => id < 0 || id >= effect.Emitters.Count);
						if (bad > 0)
						{
							outOfRange.Add($"{effect.ConfigPath}: {bad} SEQUENCE ParticleID(s) outside the document's {effect.Emitters.Count} PARTICLE entr(ies)");
						}
					}, objectState)
					: [];
				trees[config] = placed;
			}
			if (placed.Count == 0)
			{
				continue;
			}
			if (!use.TryGetValue(config, out var entry))
			{
				entry = (new HashSet<string>(StringComparer.OrdinalIgnoreCase), 0, new SortedSet<string>(StringComparer.Ordinal));
			}
			firstPlacement.TryAdd(config, $"{all[i].Island}@{all[i].Placement.Position}");
			entry.Islands.Add(all[i].Island);
			entry.Templates.Add(resolved[i].Resolution?.Template ?? "(" + resolved[i].Resolution?.Reason + ")");
			use[config] = (entry.Islands, entry.Placements + 1, entry.Templates);
		}

		int placedEntries = 0, drawn = 0, formerlyDrawn = 0;
		HashSet<string> islandsDrawn = new(StringComparer.OrdinalIgnoreCase);
		HashSet<string> islandsFormerly = new(StringComparer.OrdinalIgnoreCase);
		Dictionary<string, int> gateKinds = new(StringComparer.Ordinal);
		StringBuilder tsv = new();
		tsv.AppendLine("config\tplacements\tislands\ttemplates\tdocument\tfileChain\tindex\trdp\tdecodes\tformerFilterDraws\tadditive\tgate\tfirstPlacement\tislandNames");
		foreach ((string config, var usage) in use.OrderByDescending(pair => pair.Value.Placements).ThenBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
		{
			foreach (PlacedParticle entry in trees[config])
			{
				bool decodes = entry.Emitter.Particle != null;
				bool former = config.Contains("waterfall", StringComparison.OrdinalIgnoreCase) && entry.FileChain.Length == 0
					&& (entry.Emitter.ParticlePath ?? "").Contains("waterfall", StringComparison.OrdinalIgnoreCase) && decodes;
				placedEntries += usage.Placements;
				if (entry.Gate == null && decodes)
				{
					drawn += usage.Placements;
					islandsDrawn.UnionWith(usage.Islands);
				}
				else if (entry.Gate != null)
				{
					string kind = entry.Gate.Split(' ', 2)[0] switch { "played" => "SEQUENCE", "FILE" => "FILE-entry", string first => first };
					gateKinds[kind] = gateKinds.GetValueOrDefault(kind) + usage.Placements;
				}
				if (former)
				{
					formerlyDrawn += usage.Placements;
					islandsFormerly.UnionWith(usage.Islands);
				}
				tsv.Append(config).Append('\t').Append(usage.Placements).Append('\t').Append(usage.Islands.Count).Append('\t')
					.Append(string.Join(",", usage.Templates)).Append('\t').Append(entry.Document).Append('\t').Append(entry.FileChain).Append('\t')
					.Append(entry.Emitter.Index).Append('\t').Append(entry.Emitter.ParticlePath ?? "(no FileName)").Append('\t')
					.Append(decodes ? 1 : 0).Append('\t').Append(former ? 1 : 0).Append('\t').Append(entry.Emitter.Particle?.Materials.Any(m => (m.Additive ?? 0) != 0) == true ? 1 : 0).Append('\t').Append(entry.Gate ?? "").Append('\t').Append(firstPlacement[config]).Append('\t').AppendLine(string.Join(",", usage.Islands.Order(StringComparer.OrdinalIgnoreCase)));
			}
		}
		Console.WriteLine($"placements {noConfig:N0} resolve to no config (counted, not walked)");
		Console.WriteLine($"configs   {trees.Count:N0} distinct placed config(s) walked, {use.Count:N0} with PARTICLE entries in their FILE tree");
		Console.WriteLine($"entries   {placedEntries:N0} placed PARTICLE entr(ies); drawn {drawn:N0} on {islandsDrawn.Count:N0} island(s) "
			+ $"(the former 'waterfall' name filter drew {formerlyDrawn:N0} on {islandsFormerly.Count:N0}); held back by the data's gate: "
			+ string.Join(", ", gateKinds.OrderByDescending(pair => pair.Value).Select(pair => $"{pair.Key} {pair.Value:N0}")));
		Console.WriteLine($"documents {skipped.Count:N0} skipped reference(s), {outOfRange.Count:N0} document(s) with a SEQUENCE ParticleID outside their PARTICLE list");
		foreach (string line in skipped.Concat(outOfRange).Take(30))
		{
			Console.WriteLine($"NOTE     {line}");
		}
		if (tsvPath != null)
		{
			File.WriteAllText(tsvPath, tsv.ToString());
			Console.WriteLine($"tsv -> {tsvPath}");
		}
		return skipped.Count + outOfRange.Count == 0 ? 0 : 1;
	}
}
