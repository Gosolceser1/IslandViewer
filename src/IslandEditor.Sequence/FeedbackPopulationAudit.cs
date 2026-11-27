using System.Globalization;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>
/// <c>SequenceCore --feedback-population &lt;game&gt; &lt;tsv&gt; [islandFilter]</c> (Anno 1800): every placed object whose
/// config has a sibling feedback file by the engine's path rule (<see cref="FeedbackDocument.PathFor"/>), read with
/// <see cref="FeedbackDocument"/>, with its actors resolved GUID + variation → asset → config the way placements are.
/// No name or template filter: the population is whatever the placed configs have a <c>.fc</c> for. Prints the
/// asset templates and property sections of those objects, the <c>FeedbackLoops</c> keys, the loops present per
/// <c>SequenceDefinitions</c> entry, the <c>DefaultState</c> visibility and the element types, so the runtime
/// rules can be checked against the whole shipped population rather than one file.
/// </summary>
public static class FeedbackPopulationAudit
{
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
		List<(string Island, AreaObjectPlacement Placement)> all = [];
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

		// Placed configs with a sibling feedback file.
		Dictionary<string, FeedbackDocument> documents = new(StringComparer.Ordinal);
		Dictionary<string, (HashSet<string> Islands, int Placements, HashSet<string> Templates, HashSet<string> Sections, HashSet<string> States)> use = new(StringComparer.Ordinal);
		int withFc = 0;
		for (int i = 0; i < resolved.Count; i++)
		{
			IslandAssetResolution? resolution = resolved[i].Resolution;
			string? fc = resolution?.ConfigPath is { } config ? FeedbackDocument.PathFor(config) : null;
			if (fc == null || !source.TryFind(fc, out _))
			{
				continue;
			}
			withFc++;
			if (!documents.ContainsKey(fc))
			{
				documents[fc] = FeedbackDocument.Read(fc, source.Read(fc));
			}
			if (!use.TryGetValue(fc, out var entry))
			{
				entry = (new HashSet<string>(StringComparer.OrdinalIgnoreCase), 0, new HashSet<string>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal));
			}
			entry.Islands.Add(all[i].Island);
			entry.Templates.Add(resolution!.Template ?? "(none)");
			entry.Sections.UnionWith(resolution.ValuesSections ?? []);
			entry.States.Add($"{resolved[i].Placement.Conditions}/{resolved[i].Placement.CurrentSequenceId}");
			use[fc] = (entry.Islands, entry.Placements + 1, entry.Templates, entry.Sections, entry.States);
		}

		// Actors: GUID + variation index -> asset -> config, by the placement resolver.
		List<(int Guid, int Variation)> actorKeys = documents.Values.SelectMany(document => document.Configs)
			.SelectMany(config => config.Actors).Select(actor => (actor.Guid, actor.Variation)).Distinct().ToList();
		List<AreaObjectPlacement> actorPlacements = actorKeys.Select(key => new AreaObjectPlacement(
			key.Guid.ToString(CultureInfo.InvariantCulture), null, null, null, key.Variation.ToString(CultureInfo.InvariantCulture),
			[], [], new AreaObjectDataNode("", null, []))).ToList();
		List<(AreaObjectPlacement Placement, IslandAssetResolution? Resolution)> actorResolved = IslandPlacementAssets.ResolvePlacements(actorPlacements, source);
		Dictionary<(int, int), IslandAssetResolution?> actors = new();
		for (int i = 0; i < actorKeys.Count; i++)
		{
			actors[actorKeys[i]] = actorResolved[i].Resolution;
		}

		Dictionary<string, int> templates = new(StringComparer.Ordinal), sections = new(StringComparer.Ordinal), actorTemplates = new(StringComparer.Ordinal);
		Dictionary<string, int> loopKeys = new(StringComparer.Ordinal), loopShapes = new(StringComparer.Ordinal), defaultVisible = new(StringComparer.Ordinal);
		Dictionary<int, int> elementTypes = [];
		int configs = 0, definitions = 0, actorsUnresolved = 0, dummiesMissing = 0, errors = 0;
		StringBuilder tsv = new();
		tsv.AppendLine("fc\tplacements\tislands\ttemplates\tconfig\tactors\tactorConfigs\tFeedbackLoops\tdefinition\tloops\tdefault(dummy:seq:visible)\telementTypes\tActorCount\tMaxActorCount\tCreateChance\tstates");
		foreach ((string fc, FeedbackDocument document) in documents.OrderBy(pair => pair.Key, StringComparer.Ordinal))
		{
			var u = use[fc];
			foreach (string template in u.Templates)
			{
				templates[template] = templates.GetValueOrDefault(template) + 1;
			}
			foreach (string section in u.Sections)
			{
				sections[section] = sections.GetValueOrDefault(section) + 1;
			}
			if (document.Error != null)
			{
				errors++;
				Console.WriteLine($"ERROR    {fc}: {document.Error}");
			}
			for (int c = 0; c < document.Configs.Count; c++)
			{
				FeedbackConfig config = document.Configs[c];
				configs++;
				string keys = string.Join(' ', config.FeedbackLoops.Select(pair => $"{pair.Key}>{pair.Value}"));
				loopKeys[keys] = loopKeys.GetValueOrDefault(keys) + 1;
				List<string> actorConfigs = [];
				foreach (FeedbackActorChoice actor in config.Actors)
				{
					IslandAssetResolution? resolution = actors.GetValueOrDefault((actor.Guid, actor.Variation));
					string template = resolution?.Template ?? "(unresolved)";
					actorTemplates[template] = actorTemplates.GetValueOrDefault(template) + 1;
					if (resolution?.ConfigPath == null)
					{
						actorsUnresolved++;
						actorConfigs.Add($"{actor.Guid}:{actor.Variation} UNRESOLVED ({resolution?.Reason ?? "no record"})");
					}
					else
					{
						actorConfigs.Add($"{actor.Guid}:{actor.Variation} {template} {resolution.ConfigPath}");
					}
				}
				for (int d = 0; d < config.SequenceDefinitions.Count; d++)
				{
					definitions++;
					FeedbackSequenceDefinition definition = config.SequenceDefinitions[d];
					string shape = string.Concat(definition.Loops.Select((loop, n) => loop == null ? "-" : n.ToString(CultureInfo.InvariantCulture)));
					loopShapes[shape] = loopShapes.GetValueOrDefault(shape) + 1;
					List<string> defaults = [];
					HashSet<int> types = [];
					for (int n = 0; n < definition.Loops.Count; n++)
					{
						if (definition.Loops[n] is not { } loop)
						{
							continue;
						}
						FeedbackDefaultState state = loop.DefaultState;
						bool dummyFound = state.DummyId == 0 || document.Dummy(state.DummyId) != null;
						if (!dummyFound)
						{
							dummiesMissing++;
						}
						string visibleKey = $"Loop{n} Visible {(state.Visible ? 1 : 0)}";
						defaultVisible[visibleKey] = defaultVisible.GetValueOrDefault(visibleKey) + 1;
						defaults.Add($"L{n} {(state.DummyId == 0 ? "root" : state.DummyName)}{(dummyFound ? "" : "(MISSING)")}:{state.SequenceId}:{(state.Visible ? 1 : 0)}");
						foreach (FeedbackElement element in Flatten(loop.Elements))
						{
							types.Add(element.Type);
							elementTypes[element.Type] = elementTypes.GetValueOrDefault(element.Type) + 1;
						}
					}
					tsv.Append(fc).Append('\t').Append(u.Placements).Append('\t').Append(u.Islands.Count).Append('\t')
						.Append(string.Join(' ', u.Templates.Order(StringComparer.Ordinal))).Append('\t').Append(c).Append('\t')
						.Append(config.Actors.Count).Append('\t').Append(string.Join(" | ", actorConfigs)).Append('\t').Append(keys).Append('\t')
						.Append(d).Append('\t').Append(shape).Append('\t').Append(string.Join(' ', defaults)).Append('\t')
						.Append(string.Join(' ', types.Order())).Append('\t').Append(config.ActorCount).Append('\t').Append(config.MaxActorCount).Append('\t')
						.Append(config.CreateChance).Append('\t').Append(string.Join(' ', u.States.Order(StringComparer.Ordinal))).AppendLine();
				}
			}
		}
		File.WriteAllText(tsvPath, tsv.ToString());
		Console.WriteLine($"feedback  {withFc:N0} placement(s) have a sibling .fc (0x140ca8960 rule): {documents.Count:N0} distinct file(s), {errors} read error(s), {configs:N0} FeedbackConfigs, {definitions:N0} SequenceDefinitions entr(ies)");
		Console.WriteLine($"actors    {actorKeys.Count:N0} distinct GUID:variation, {actorsUnresolved:N0} actor reference(s) without a config; actor templates: {Top(actorTemplates)}");
		Console.WriteLine($"objects   templates: {Top(templates)}");
		Console.WriteLine($"objects   property sections: {Top(sections)}");
		Console.WriteLine($"loops     FeedbackLoops key>value sets: {Top(loopKeys)}");
		Console.WriteLine($"loops     Loop0/1/2 present per definition: {Top(loopShapes)}");
		Console.WriteLine($"loops     DefaultState: {Top(defaultVisible)}; {dummiesMissing} DummyId(s) not in DummyRoot");
		Console.WriteLine($"elements  types: {string.Join(", ", elementTypes.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key} x{pair.Value}"))}");
		Console.WriteLine($"tsv       {tsvPath}");
		return 0;
	}

	private static IEnumerable<FeedbackElement> Flatten(IEnumerable<FeedbackElement> elements)
	{
		foreach (FeedbackElement element in elements)
		{
			yield return element;
			foreach (FeedbackElement nested in Flatten(element.Branches))
			{
				yield return nested;
			}
		}
	}

	private static string Top(Dictionary<string, int> counts) =>
		string.Join(", ", counts.OrderByDescending(pair => pair.Value).Take(14).Select(pair => $"{(pair.Key.Length == 0 ? "(empty)" : pair.Key)} x{pair.Value}"));
}
