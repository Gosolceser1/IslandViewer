using System.Globalization;
using System.Numerics;
using System.Xml;
using IslandEditor.Core.Common;

namespace IslandEditor.Sequence;

/// <summary>
/// Anno 1800: the actors a placed feedback object shows (walkers, goats, patrols, talking groups), as placement
/// instances of the actors' own configs, so the props path draws them like any other placed config.
/// <para>Rules, with their evidence status (docs/anno1800/audit/ANNO1800-ISLAND-CONTENT-GAPS-2026-11-26.md §2a):</para>
/// <list type="bullet">
/// <item>The feedback file is the config's sibling <c>.fc</c> (<c>0x140ca8960</c>, confirmed).</item>
/// <item>The running feedback sequence S is the object's <c>FeedbackController/DefaultFeedbackSequence</c> (asset, else
/// its template, else the <c>properties.xml</c> default), as a <c>FeedbackSequenceType</c> value (name table
/// <c>0x145123a00</c>). That the runner starts there is INFERRED from the field's name; its consumer is not traced.</item>
/// <item>The loop is <c>SequenceDefinitions[FeedbackLoops[S]].Loop[n]</c> (<c>0x14402d800</c>, confirmed); loops 0 and 2
/// run once and loop 1 repeats (runner <c>0x144033e10</c>, the <c>(loop &amp; ~2) == 0</c> test). The still frame shows
/// the repeating loop 1 (or the only loop present), with the actor at that loop's <c>DefaultState</c> dummy.</item>
/// <item>Visibility: a loop's <c>DefaultState</c> is applied at its start (<c>0x144032940</c>), elements of type 6 then
/// show/hide (<c>0x144032270</c>). An actor is drawn when loop 0 or the shown loop makes it visible (its
/// <c>DefaultState.Visible</c> or a <c>ShowObject 1</c> element); otherwise it is held back and counted.</item>
/// <item>Actor: the first <c>GuidVariationList</c> pair. Variation -1 is exact when the asset ships one model; with
/// several, the engine's pick is NOT FOUND and the first model is used and counted.</item>
/// <item>Pose: the actor's skinned meshes draw in bind pose; the loop's <c>SequenceID</c> is reported, not played.</item>
/// </list>
/// </summary>
public static class FeedbackActors
{
	/// <summary>The <c>FeedbackSequenceType</c> names in exe order (table <c>0x145123a00</c>).</summary>
	private static readonly string[] SequenceTypes =
		["Default", "Work", "LowProductivity", "Cheer", "Boosted", "Riot", "RiotSpecial01", "RiotSpecial02", "RiotSpecial03"];

	private const int ShowObjectElement = 6;

	public sealed class Report
	{
		public int FeedbackPlacements { get; set; }
		public int Files { get; set; }
		public int ReadErrors { get; set; }
		public int Actors { get; set; }
		public int HeldInvisible { get; set; }
		public int NoLoop { get; set; }
		public int DummyMissing { get; set; }
		public int ActorUnresolved { get; set; }
		public int VariationGuessed { get; set; }
		public int NotChosen { get; set; }
		public int RootAnchored { get; set; }
		public Dictionary<string, int> Sequences { get; } = new(StringComparer.Ordinal);
		public Dictionary<int, int> SequenceIds { get; } = [];
		public List<string> Problems { get; } = [];
		public List<string> Samples { get; } = [];
	}

	/// <summary>Actor instances for every feedback placement in <paramref name="placements"/>.</summary>
	public static List<IslandPlacementInstance> Expand(IReadOnlyList<IslandPlacementInstance> placements, IGameDataSource source, Report report)
	{
		List<IslandPlacementInstance> actors = [];
		Dictionary<string, FeedbackDocument?> documents = new(StringComparer.Ordinal);
		List<(IslandPlacementInstance Placement, FeedbackDocument Document)> feedback = [];
		foreach (IslandPlacementInstance placement in placements)
		{
			string? path = FeedbackDocument.PathFor(placement.ConfigPath);
			if (path == null)
			{
				continue;
			}
			if (!documents.TryGetValue(path, out FeedbackDocument? document))
			{
				// The .fc companion is optional per config: an expected-maybe-absent probe, not a request (GameDataProbe).
				document = source.Probe(path) ? FeedbackDocument.Read(path, source.Read(path)) : null;
				documents[path] = document;
				if (document != null)
				{
					report.Files++;
					if (document.Error != null)
					{
						report.ReadErrors++;
						report.Problems.Add($"{path}: {document.Error}");
					}
				}
			}
			if (document != null)
			{
				feedback.Add((placement, document));
			}
		}
		report.FeedbackPlacements = feedback.Count;
		if (feedback.Count == 0)
		{
			return actors;
		}

		Dictionary<string, string> defaultSequence = DefaultSequences(source, feedback.Select(entry => entry.Placement.Guid).OfType<string>().ToHashSet(StringComparer.Ordinal));

		// Actor GUID + variation -> config, by the placement resolver.
		List<(int Guid, int Variation)> keys = feedback.SelectMany(entry => entry.Document.Configs)
			.SelectMany(config => config.Actors.Take(1)).Select(actor => (actor.Guid, Variation: Math.Max(0, actor.Variation))).Distinct().ToList();
		List<AreaObjectPlacement> probes = keys.Select(key => new AreaObjectPlacement(
			key.Guid.ToString(CultureInfo.InvariantCulture), null, null, null,
			key.Variation.ToString(CultureInfo.InvariantCulture), [], [], new AreaObjectDataNode("", null, []))).ToList();
		List<(AreaObjectPlacement Placement, IslandAssetResolution? Resolution)> resolved = IslandPlacementAssets.ResolvePlacements(probes, source);
		Dictionary<(int, int), IslandAssetResolution?> actorConfigs = [];
		for (int i = 0; i < keys.Count; i++)
		{
			actorConfigs[keys[i]] = resolved[i].Resolution;
		}

		foreach ((IslandPlacementInstance placement, FeedbackDocument document) in feedback)
		{
			string sequenceName = placement.Guid != null && defaultSequence.TryGetValue(placement.Guid, out string? name) ? name : "Default";
			int sequence = Array.IndexOf(SequenceTypes, sequenceName);
			report.Sequences[sequenceName] = report.Sequences.GetValueOrDefault(sequenceName) + 1;
			foreach (FeedbackConfig config in document.Configs)
			{
				if (config.Actors.Count == 0)
				{
					continue;
				}
				if (config.Actors.Count > 1)
				{
					report.NotChosen += config.Actors.Count - 1;
				}
				int definitionIndex = config.FeedbackLoops.FirstOrDefault(pair => pair.Key == sequence, new KeyValuePair<int, int>(-1, -1)).Value;
				if (definitionIndex < 0 || definitionIndex >= config.SequenceDefinitions.Count)
				{
					report.NoLoop++;
					continue;
				}
				FeedbackSequenceDefinition definition = config.SequenceDefinitions[definitionIndex];
				FeedbackLoop? shown = definition.Loops.Count > 1 && definition.Loops[1] != null ? definition.Loops[1] : definition.Loops.FirstOrDefault(loop => loop != null);
				if (shown == null)
				{
					report.NoLoop++;
					continue;
				}
				FeedbackLoop? start = definition.Loops.Count > 0 ? definition.Loops[0] : null;
				if (!MakesVisible(shown) && !(start != null && MakesVisible(start)))
				{
					report.HeldInvisible++;
					continue;
				}
				FeedbackActorChoice actor = config.Actors[0];
				IslandAssetResolution? resolution = actorConfigs.GetValueOrDefault((actor.Guid, Math.Max(0, actor.Variation)));
				if (resolution?.ConfigPath == null)
				{
					report.ActorUnresolved++;
					report.Problems.Add($"{document.Path}: actor {actor.Guid}:{actor.Variation} {resolution?.Reason ?? "no asset record"}");
					continue;
				}
				if (actor.Variation < 0 && resolution.VariationCount > 1)
				{
					report.VariationGuessed++;
				}
				FeedbackDefaultState state = shown.DefaultState;
				Vector3 offset = Vector3.Zero;
				Quaternion local = Quaternion.Identity;
				if (state.DummyId == 0)
				{
					report.RootAnchored++;
				}
				else
				{
					if (document.Dummy(state.DummyId) is not { } dummy)
					{
						report.DummyMissing++;
						continue;
					}
					offset = dummy.Position;
					local = dummy.Orientation;
				}
				report.SequenceIds[state.SequenceId] = report.SequenceIds.GetValueOrDefault(state.SequenceId) + 1;
				// The container composition: parent.Offset + parent.Rotation * (child.Offset * parent.Scale).
				Vector3 scale = new(placement.Scale.X, placement.Scale.Y, placement.Scale.Z);
				Vector3 world = new Vector3(placement.Position.X, placement.Position.Y, placement.Position.Z) + Vector3.Transform(offset * scale, placement.Rotation);
				Quaternion rotation = Quaternion.Normalize(placement.Rotation * local);
				actors.Add(placement with
				{
					ConfigPath = resolution.ConfigPath,
					Guid = actor.Guid.ToString(CultureInfo.InvariantCulture),
					Variation = actor.Variation.ToString(CultureInfo.InvariantCulture),
					Meshes = [],
					Position = new Float3(world.X, world.Y, world.Z),
					Rotation = rotation,
					ScaleOrigin = "feedback actor of " + placement.ConfigPath,
					Conditions = 0,
					CurrentSequenceId = -1,
				});
				if (report.Samples.Count < 12)
				{
					report.Samples.Add(FormattableString.Invariant($"{Path.GetFileNameWithoutExtension(resolution.ConfigPath)} at ({world.X:F1}, {world.Y:F1}, {world.Z:F1}) for {Path.GetFileNameWithoutExtension(placement.ConfigPath)}, dummy {state.DummyName}{(state.DummyId == 0 ? "(root)" : "")}, sequence {state.SequenceId}"));
				}
				report.Actors++;
			}
		}
		return actors;
	}

	/// <summary>True when the loop starts visible or a ShowObject element (type 6, any branch) shows the actor.</summary>
	private static bool MakesVisible(FeedbackLoop loop) => loop.DefaultState.Visible || Shows(loop.Elements);

	private static bool Shows(IEnumerable<FeedbackElement> elements) =>
		elements.Any(element => (element.Type == ShowObjectElement && element.Fields.TryGetValue("ShowObject", out string? show) && show.Trim() == "1")
			|| Shows(element.Branches));

	/// <summary>
	/// <c>FeedbackController/DefaultFeedbackSequence</c> per GUID: the asset's value, else its template's, else the
	/// <c>properties.xml</c> default (reader site <c>0x1422115ec</c>).
	/// </summary>
	private static Dictionary<string, string> DefaultSequences(IGameDataSource source, HashSet<string> guids)
	{
		string? propertyDefault = null;
		foreach (string path in source.Paths.Where(path => path.EndsWith("properties.xml", StringComparison.OrdinalIgnoreCase)))
		{
			propertyDefault ??= FirstValue(source.Read(path), "FeedbackController", "DefaultFeedbackSequence");
		}
		Dictionary<string, string> templateValues = new(StringComparer.Ordinal);
		foreach (string path in source.Paths.Where(path => path.EndsWith("templates.xml", StringComparison.OrdinalIgnoreCase)))
		{
			foreach ((string name, string value) in TemplateValues(source.Read(path)))
			{
				templateValues.TryAdd(name, value);
			}
		}
		Dictionary<string, string> result = new(StringComparer.Ordinal);
		foreach (string path in source.Paths.Where(path => path.EndsWith("assets.xml", StringComparison.OrdinalIgnoreCase)))
		{
			using XmlReader reader = XmlReader.Create(new MemoryStream(source.Read(path), writable: false), new XmlReaderSettings { IgnoreComments = true, IgnoreWhitespace = true, DtdProcessing = DtdProcessing.Ignore });
			while (reader.ReadToFollowing("Asset"))
			{
				string? template = null, guid = null, value = null;
				using XmlReader asset = reader.ReadSubtree();
				Stack<string> path2 = new();
				while (asset.Read())
				{
					if (asset.NodeType == XmlNodeType.Element)
					{
						if (!asset.IsEmptyElement)
						{
							path2.Push(asset.Name);
						}
					}
					else if (asset.NodeType == XmlNodeType.EndElement)
					{
						path2.TryPop(out _);
					}
					else if (asset.NodeType == XmlNodeType.Text && path2.Count > 0)
					{
						string leaf = path2.Peek();
						if (leaf == "Template" && path2.Count == 2)
						{
							template = asset.Value.Trim();
						}
						else if (leaf == "GUID" && guid == null)
						{
							guid = asset.Value.Trim();
						}
						else if (leaf == "DefaultFeedbackSequence" && path2.Contains("FeedbackController"))
						{
							value = asset.Value.Trim();
						}
					}
				}
				if (guid != null && guids.Contains(guid))
				{
					string? resolvedValue = value ?? (template != null && templateValues.TryGetValue(template, out string? fromTemplate) ? fromTemplate : propertyDefault);
					if (resolvedValue != null)
					{
						result[guid] = resolvedValue;
					}
				}
			}
		}
		return result;
	}

	private static IEnumerable<(string Template, string Value)> TemplateValues(byte[] data)
	{
		using XmlReader reader = XmlReader.Create(new MemoryStream(data, writable: false), new XmlReaderSettings { IgnoreComments = true, IgnoreWhitespace = true, DtdProcessing = DtdProcessing.Ignore });
		List<(string, string)> values = [];
		while (reader.ReadToFollowing("Template"))
		{
			if (reader.IsEmptyElement)
			{
				continue;
			}
			string? name = null, value = null;
			using XmlReader template = reader.ReadSubtree();
			while (template.Read())
			{
				if (template.NodeType != XmlNodeType.Element)
				{
					continue;
				}
				if (template.Name == "Name" && name == null && template.Depth == 1)
				{
					name = template.ReadElementContentAsString().Trim();
				}
				else if (template.Name == "DefaultFeedbackSequence")
				{
					value = template.ReadElementContentAsString().Trim();
				}
			}
			if (name != null && value != null)
			{
				values.Add((name, value));
			}
		}
		return values;
	}

	private static string? FirstValue(byte[] data, string section, string field)
	{
		using XmlReader reader = XmlReader.Create(new MemoryStream(data, writable: false), new XmlReaderSettings { IgnoreComments = true, IgnoreWhitespace = true, DtdProcessing = DtdProcessing.Ignore });
		while (reader.ReadToFollowing(section))
		{
			using XmlReader sub = reader.ReadSubtree();
			while (sub.ReadToFollowing(field))
			{
				return sub.ReadElementContentAsString().Trim();
			}
		}
		return null;
	}
}
