using System.Globalization;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>
/// <c>SequenceCore --placed-models &lt;game&gt; &lt;tsv&gt; [islandFilter]</c> (Anno 1800): every drawable entry
/// (<c>MODEL</c>, <c>CLOTH</c>, <c>PROP</c>) a placed config reaches through its <c>FILE</c>/<c>PROPCONTAINER</c> tree,
/// with the transformer types on the entry and on every container above it. This is the measurement behind the
/// model gate: which shipped entries carry a state-dependent transformer (<see cref="ParticleGate"/>) that the props
/// walk draws regardless.
/// </summary>
public static class PlacedModelAudit
{
	private sealed record Entry(string Document, string Kind, string Path, string Transformers, string? Gate, string Chain);

	public static int Run(string gameFolder, string tsvPath, string? islandFilter)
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

		List<string> islandPaths = IslandContainers.Find(source).Distinct(StringComparer.OrdinalIgnoreCase)
			.Where(path => islandFilter == null || path.Contains(islandFilter, StringComparison.OrdinalIgnoreCase))
			.Order(StringComparer.OrdinalIgnoreCase).ToList();
		List<(string Island, AreaObjectPlacement Placement)> all = new();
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
				all.AddRange(tree.StaticPlacements.Select(placement => (island, placement)));
			}
			catch (Exception ex)
			{
				Console.WriteLine($"FAILED   {island}: {ex.GetType().Name}: {ex.Message}");
			}
		}
		Console.WriteLine($"islands   {islandPaths.Count:N0} (filter '{islandFilter ?? "(none)"}'), {all.Count:N0} static placement(s)");
		List<(AreaObjectPlacement Placement, IslandAssetResolution? Resolution)> resolved =
			IslandPlacementAssets.ResolvePlacements(all.Select(entry => entry.Placement).ToList(), source);

		Dictionary<string, List<Entry>> trees = new(StringComparer.OrdinalIgnoreCase);
		Dictionary<string, (HashSet<string> Islands, int Placements)> use = new(StringComparer.OrdinalIgnoreCase);
		for (int i = 0; i < resolved.Count; i++)
		{
			string? path = resolved[i].Resolution?.ConfigPath?.Replace('\\', '/');
			if (path == null)
			{
				continue;
			}
			ParticleGate.ObjectState objectState = new(resolved[i].Placement.Conditions, resolved[i].Placement.CurrentSequenceId);
			string config = path + " [" + objectState + "]";
			if (!trees.ContainsKey(config))
			{
				List<Entry> entries = [];
				Walk(source, path, null, "", new HashSet<string>(StringComparer.OrdinalIgnoreCase), entries, objectState);
				trees[config] = entries;
			}
			if (!use.TryGetValue(config, out var usage))
			{
				usage = (new HashSet<string>(StringComparer.OrdinalIgnoreCase), 0);
			}
			usage.Islands.Add(all[i].Island);
			use[config] = (usage.Islands, usage.Placements + 1);
		}

		Dictionary<string, int> typeCensus = new(StringComparer.Ordinal);
		int drawable = 0, gated = 0;
		StringBuilder tsv = new();
		tsv.AppendLine("config\tplacements\tislands\tdocument\tkind\tpath\ttransformers\tgate\tchain\tislandNames");
		foreach ((string config, var usage) in use.OrderByDescending(pair => pair.Value.Placements))
		{
			foreach (Entry entry in trees[config])
			{
				drawable += usage.Placements;
				if (entry.Gate != null)
				{
					gated += usage.Placements;
				}
				foreach (string type in entry.Transformers.Split(',', StringSplitOptions.RemoveEmptyEntries))
				{
					typeCensus[entry.Kind + ":" + type] = typeCensus.GetValueOrDefault(entry.Kind + ":" + type) + usage.Placements;
				}
				tsv.Append(config).Append('\t').Append(usage.Placements).Append('\t').Append(usage.Islands.Count).Append('\t')
					.Append(entry.Document).Append('\t').Append(entry.Kind).Append('\t').Append(entry.Path).Append('\t')
					.Append(entry.Transformers).Append('\t').Append(entry.Gate ?? "").Append('\t').Append(entry.Chain).Append('\t')
					.AppendLine(string.Join(",", usage.Islands.Select(path => Path.GetFileNameWithoutExtension(path.Split('|')[0])).Order(StringComparer.OrdinalIgnoreCase)));
			}
		}
		Console.WriteLine($"entries   {drawable:N0} placed drawable entr(ies), {gated:N0} under a state-dependent transformer");
		foreach ((string type, int count) in typeCensus.OrderByDescending(pair => pair.Value))
		{
			Console.WriteLine($"  {count,8:N0}  {type}");
		}
		File.WriteAllText(tsvPath, tsv.ToString());
		Console.WriteLine($"tsv -> {tsvPath}");
		return 0;
	}

	/// <summary>The transformer types of one entry, in document order, e.g. <c>ORIENTATION_TRANSFORM,VISIBILITY_TRANSFORM</c>.</summary>
	private static string Types(WaterfallNode node) => string.Join(",",
		(node.Child("Transformer")?.Children ?? []).Where(child => child.Name == "Config").Select(child => child.Child("ConfigType")?.Value ?? "?"));

	private static void Walk(IGameDataSource source, string document, string? inherited, string chain, HashSet<string> path, List<Entry> entries, ParticleGate.ObjectState state)
	{
		if (!document.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase) || !source.TryFind(document, out _) || !path.Add(document))
		{
			return;
		}
		WaterfallDocument parsed;
		try
		{
			parsed = WaterfallDocument.Parse(source.Read(document), document);
		}
		catch (WaterfallFormatException)
		{
			path.Remove(document);
			return;
		}
		string link = chain.Length == 0 ? document : chain + " > " + document;
		Visit(parsed.Root, inherited);
		path.Remove(document);

		void Visit(WaterfallNode node, string? gate)
		{
			foreach (WaterfallNode child in node.Children)
			{
				string? type = child.Name == "Config" ? child.Child("ConfigType")?.Value : null;
				string? own = type is "MODEL" or "CLOTH" or "FILE" or "PROP" or "PROPCONTAINER" ? ParticleGate.Of(ParticleGate.TransformersOf(child), null, drawable: true, state) : null;
				string? combined = gate == null ? own : own == null ? gate : gate + "; " + own;
				string? file = WaterfallEffect.Text(child, "FileName")?.Replace('\\', '/').Trim();
				switch (type)
				{
					case "DECAL":
						// Terrain decals are drawn as a decal grid; Terrain-Baked ones are baked into the terrain textures.
						entries.Add(new Entry(document, "DECAL:" + (WaterfallEffect.Text(child, "Type") ?? "(no Type)"), file ?? "(inline)", Types(child), combined, link));
						continue;
					case "SEQUENCE":
						// A sequence whose track elements spawn objects by GUID (TrackElement Type 3) - feedback life.
						int spawns = child.Children.Where(track => track.Name == "Track").SelectMany(track => track.Children)
							.Count(element => element.Name == "TrackElement" && element.Child("Type")?.Value == "3");
						entries.Add(new Entry(document, "SEQUENCE", $"SequenceID {WaterfallEffect.Text(child, "SequenceID") ?? "?"}, {spawns} spawn element(s)", Types(child), null, link));
						continue;
					case "PROPCONTAINER":
						// The container's own ORIENTATION_TRANSFORM places every PROP inside it (e.g.
						// 3rd_party_10_firebowl_fire_daynight.cfg: Scale 0.160295 around wood_log_pile_04.prp).
						WaterfallNode? orientation = child.Child("Transformer")?.Children.FirstOrDefault(t => t.Child("ConfigType")?.Value == "ORIENTATION_TRANSFORM");
						string transform = orientation == null ? "(none)"
							: $"pos {WaterfallEffect.Text(orientation, "Position.x")},{WaterfallEffect.Text(orientation, "Position.y")},{WaterfallEffect.Text(orientation, "Position.z")} rot {WaterfallEffect.Text(orientation, "Rotation.x")},{WaterfallEffect.Text(orientation, "Rotation.y")},{WaterfallEffect.Text(orientation, "Rotation.z")},{WaterfallEffect.Text(orientation, "Rotation.w")} scale {WaterfallEffect.Text(orientation, "Scale")}";
						entries.Add(new Entry(document, type, transform, Types(child), combined, link));
						break;
					case "MODEL" or "CLOTH" or "PROP":
						entries.Add(new Entry(document, type, file ?? "(no FileName)", Types(child), combined, link));
						break;
					case "FILE":
						entries.Add(new Entry(document, type, file ?? "(no FileName)", Types(child), combined, link));
						if (file != null)
						{
							Walk(source, file, combined, link, path, entries, state);
						}
						continue;
				}
				if (type is "MODEL" or "CLOTH" or "PROP")
				{
					continue;
				}
				Visit(child, type == "PROPCONTAINER" ? combined : gate);
			}
		}
	}
}
