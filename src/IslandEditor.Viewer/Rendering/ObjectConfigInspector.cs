using System.Collections.Concurrent;
using System.Text;
using IslandEditor.Formats;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>
/// The Object Info sections that come from the picked object's own <c>.cfg</c>: its MODEL parts, the
/// attachments it declares (BONELINK, PARTICLE, LIGHT, CLOTH, DECAL and every other non-geometry
/// <c>ConfigType</c>), and the whole document as a node tree.
///
/// <para>
/// Read-only. The bytes come from the same data source the load used (<c>session.Source</c> through the
/// viewer's reader), the model comes from <see cref="ObjectConfig.Read(byte[], string, out string, Func{string, byte[]?})"/>,
/// the same reader <c>PlacementGraphic</c> uses, and the tree from <see cref="PropNode.Parse"/>. Results are
/// cached by path, so a document is read at most once per session. A FileDB container is reported and not
/// decoded, the same as the loader does. ShaderID is shown as authored in the document; ObjectMaterial does
/// not carry it.
/// </para>
/// </summary>
public static class ObjectConfigInspector
{
	private sealed record Parsed(ObjectConfig? Config, PropNode? Tree, string? Error);

	private static readonly ConcurrentDictionary<string, Parsed> Cache = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>Appends the MODEL PARTS, ATTACHMENTS and CFG TREE sections for <paramref name="cfgPath"/>.</summary>
	public static IReadOnlyList<InfoEntry> Append(IReadOnlyList<InfoEntry> entries, string cfgPath, Func<string, byte[]?> read)
	{
		List<InfoEntry> result = new(entries);
		if (string.IsNullOrEmpty(cfgPath) || !cfgPath.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase))
		{
			return result;
		}
		Parsed parsed = Cache.GetOrAdd(cfgPath, path => Parse(path, read));
		result.Add(InfoEntry.Section("MODEL PARTS"));
		if (parsed.Tree == null)
		{
			result.Add(new InfoEntry(InfoLineKind.Error, "document", parsed.Error ?? "not read", "reader"));
			return result;
		}
		List<PropNode> configs = new();
		Collect(parsed.Tree, configs);
		// A config inside a <Transformer> block is a transformer of its owner (UNEVENTERRAIN_TRANSFORM, VISIBILITY_TRANSFORM, ...
		// sit on FILE/PROP/PARTICLE entries); it has no children of its own and is shown with its owner, not as an attachment.
		HashSet<PropNode> transformers = new(ReferenceEqualityComparer.Instance);
		CollectTransformers(parsed.Tree, transformers);
		Dictionary<int, SortedSet<string>> played = SequenceParticles(parsed.Tree);
		int particleIndex = 0;

		// MODEL parts, in document order, matched to ObjectConfig.Models by file name and order.
		List<PropNode> models = configs.Where(node => TypeOf(node) == "MODEL").ToList();
		List<ObjectModel> kept = parsed.Config?.Models.Where(model => !model.IsCloth).ToList() ?? [];
		if (models.Count == 0)
		{
			result.Add(new InfoEntry(InfoLineKind.Note, "none", "the document declares no MODEL part", "reader"));
		}
		for (int i = 0; i < models.Count; i++)
		{
			PropNode node = models[i];
			string file = node.Child("FileName")?.Value ?? ObjectInspector.Missing;
			ObjectModel? model = kept.FirstOrDefault(candidate => string.Equals(Path.GetFileNameWithoutExtension(candidate.FileName), Path.GetFileNameWithoutExtension(file), StringComparison.OrdinalIgnoreCase));
			(InfoLineKind kind, string state) = Drawn(model, parsed.Config);
			result.Add(new InfoEntry(kind, $"part {i + 1}", $"{file}   {state}", "reader"));
			foreach (PropNode material in Materials(node))
			{
				string name = material.Child("Name")?.Value ?? ObjectInspector.Missing;
				string shader = material.Child("ShaderID")?.Value ?? ObjectInspector.Missing;
				result.Add(InfoEntry.Data($"part {i + 1} material", $"{name}   ShaderID {shader}", cfgPath, "Materials/Config/Name, ShaderID"));
			}
		}

		result.Add(InfoEntry.Section("ATTACHMENTS"));
		int attachments = 0;
		List<InfoEntry> attachmentLines = [];
		foreach (PropNode node in configs)
		{
			string type = TypeOf(node);
			bool isParticle = type == "PARTICLE" && !transformers.Contains(node);
			int index = isParticle ? particleIndex++ : -1;
			if (transformers.Contains(node) || type is "" or "MAIN" or "MODEL" or "MATERIAL" or "PROPCONTAINER" or "PROP" or "FILE" or "ORIENTATION_TRANSFORM" or "OBJECTLINK_TRANSFORM")
			{
				continue;
			}
			attachments++;
			string label = node.Child("Name")?.Value is { Length: > 0 } named ? named : node.Child("FileName")?.Value ?? string.Empty;
			(InfoLineKind kind, string state) = isParticle
				? Particle(node, played.GetValueOrDefault(index))
				: Attachment(type, node, cfgPath, parsed.Config, read);
			attachmentLines.Add(new InfoEntry(kind, type.ToLowerInvariant(), label.Length > 0 ? $"{label}: {state}" : state, kind == InfoLineKind.Note ? "known" : "reader"));
		}
		result.AddRange(Fold(attachmentLines));
		if (attachments == 0)
		{
			result.Add(new InfoEntry(InfoLineKind.Note, "none", "the document declares no attachment, particle, light, cloth or decal", "reader"));
		}

		result.Add(InfoEntry.Section("CFG TREE"));
		AppendTree(result, parsed.Tree, 0);
		return result;
	}

	private static Parsed Parse(string path, Func<string, byte[]?> read)
	{
		byte[]? bytes = read(path);
		if (bytes == null)
		{
			return new Parsed(null, null, $"{path} is not in the data source");
		}
		ObjectConfigContainer container = ObjectConfigFormat.Detect(bytes, out string reason);
		if (container != ObjectConfigContainer.XmlText)
		{
			return new Parsed(null, null, $"{path} is not pseudo-XML text ({reason}); the inspector does not decode it, the same as the loader");
		}
		PropNode tree = PropNode.Parse(ObjectConfigFormat.DecodeXmlText(bytes));
		ObjectConfig? config = ObjectConfig.Read(bytes, path, out string error, read);
		return new Parsed(config, tree, config == null ? error : null);
	}

	private static void Collect(PropNode node, List<PropNode> configs)
	{
		if (node.Name == "Config" && node.Child("ConfigType") != null)
		{
			configs.Add(node);
		}
		foreach (PropNode child in node.Children)
		{
			Collect(child, configs);
		}
	}

	private static string TypeOf(PropNode node) => node.Child("ConfigType")?.Value.Trim() ?? string.Empty;

	private static IEnumerable<PropNode> Materials(PropNode model) =>
		model.Child("Materials")?.Children.Where(child => TypeOf(child) == "MATERIAL") ?? [];

	/// <summary>Whether the object path draws a MODEL part, from the fields ObjectConfig sets on it.</summary>
	private static (InfoLineKind, string) Drawn(ObjectModel? model, ObjectConfig? config)
	{
		if (config == null)
		{
			return (InfoLineKind.Error, "not drawn: ObjectConfig.Read returned no model for this document");
		}
		if (model == null)
		{
			return (InfoLineKind.Warn, "not in ObjectConfig.Models (the reader did not keep this part)");
		}
		if (model.Gate is { } gate)
		{
			// The same rule PlacementGraphic applies per placement (EntryGate.Evaluate), here for a placed idle object:
			// Mesh/Conditions 0, CurrentSequenceID -1 (ParticleGate.ObjectState.Placed). A transformer is not a gate by itself.
			string types = string.Join(", ", gate.Transformers.Select(t => $"{t.Type} Conditions {t.Field("Conditions") ?? "(absent)"}"));
			return gate.Evaluate(ParticleGate.ObjectState.Placed) is { } held
				? (InfoLineKind.Warn, $"held at {ParticleGate.ObjectState.Placed}: {held}")
				: (InfoLineKind.Ok, $"drawn by the object path (transformers {types} do not hide it at {ParticleGate.ObjectState.Placed})");
		}
		return model.InvisibleAtStart
			? (InfoLineKind.Warn, "InvisibleAtStart: hidden when placed")
			: (InfoLineKind.Ok, "drawn by the object path");
	}

	/// <summary>
	/// A PARTICLE entry under the particle pass's rule (<see cref="ParticleGate.Of(IEnumerable{ParticleGate.Transformer}, IReadOnlyCollection{string}, bool, ParticleGate.ObjectState)"/>,
	/// the call PlacedParticleEffect makes) for a placed idle object. Whether the .rdp itself decodes is the particle pass's own report.
	/// </summary>
	private static (InfoLineKind, string) Particle(PropNode node, IReadOnlyCollection<string>? playing)
	{
		ParticleGate.Transformer[] list = (node.Child("Transformer")?.Children ?? []).Where(child => child.Name == "Config" && child.Child("ConfigType") != null)
			.Select(child => new ParticleGate.Transformer(
				TypeOf(child),
				name => child.Child(name)?.Value,
				child.Children.Where(state => state.Name == "State").Select(state => new ParticleGate.ColorState(
					uint.TryParse(state.Child("Condition")?.Value, out uint condition) ? condition : 0u,
					float.TryParse(state.Child("Color.a")?.Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float a) ? a : null)).ToArray()))
			.ToArray();
		string bits = list.Length == 0 ? "no transformer" : string.Join(", ", list.Select(t => $"{t.Type} Conditions {t.Field("Conditions") ?? "(absent)"}"));
		return ParticleGate.Of(list, playing, drawable: false, ParticleGate.ObjectState.Placed) is { } held
			? (InfoLineKind.Note, $"held by the state gate at {ParticleGate.ObjectState.Placed}: {held}; the engine also leaves it off at this object state")
			: (InfoLineKind.Ok, $"emitted by the particle pass at {ParticleGate.ObjectState.Placed} ({bits})");
	}

	/// <summary>Identical consecutive-or-not lines folded into one with a ×N count, first occurrence order kept.</summary>
	internal static IEnumerable<InfoEntry> Fold(IEnumerable<InfoEntry> lines) =>
		lines.GroupBy(line => (line.Kind, line.Term, line.Value, line.Stage))
			.Select(group => group.Count() == 1 ? group.First() : group.First() with { Value = $"{group.First().Value}   \u00d7{group.Count()}" });

	private static void CollectTransformers(PropNode node, HashSet<PropNode> transformers)
	{
		foreach (PropNode child in node.Children)
		{
			if (node.Name == "Transformer" && child.Name == "Config")
			{
				transformers.Add(child);
			}
			CollectTransformers(child, transformers);
		}
	}

	/// <summary>ParticleGate.SequenceParticles over a PropNode tree: ParticleID of every TrackElement Type 1, by SEQUENCE.</summary>
	private static Dictionary<int, SortedSet<string>> SequenceParticles(PropNode root)
	{
		Dictionary<int, SortedSet<string>> played = new();
		Visit(root, null);
		return played;

		void Visit(PropNode node, string? sequence)
		{
			foreach (PropNode child in node.Children)
			{
				string? current = sequence;
				if (child.Name == "Config" && TypeOf(child) == "SEQUENCE")
				{
					current = child.Child("SequenceID")?.Value ?? "(no SequenceID)";
				}
				if (child.Name == "TrackElement" && child.Child("Type")?.Value == "1" && int.TryParse(child.Child("ParticleID")?.Value, out int id))
				{
					if (!played.TryGetValue(id, out SortedSet<string>? set))
					{
						played[id] = set = new SortedSet<string>(StringComparer.Ordinal);
					}
					set.Add(current ?? "(outside a SEQUENCE)");
				}
				Visit(child, current);
			}
		}
	}

	/// <summary>Draw state of one non-geometry config, from what ObjectConfig and the placement load record.</summary>
	private static (InfoLineKind, string) Attachment(string type, PropNode node, string path, ObjectConfig? config, Func<string, byte[]?> read)
	{
		switch (type)
		{
			case "CLOTH":
				return (InfoLineKind.Note, "drawn by the compiled cloth.fx pass at its rest shape (ObjectModel.IsCloth, Dx12Viewer.ShippedCloth); the cloth simulation is a known viewer limitation (RenderOmission)");
			case "ANIMATION":
				string clipPath = (node.Child("FileName")?.Value ?? string.Empty).Replace('\\', '/').Trim();
				if (clipPath.Length == 0)
				{
					return (InfoLineKind.Warn, "animation clip has no FileName; the cfg cannot resolve it");
				}
				byte[]? clipBytes = read(clipPath);
				if (clipBytes == null)
				{
					return (InfoLineKind.Warn, $"animation clip {clipPath} is not in the data source");
				}
				RdmAnimation? clip = RdmAnimation.Read(clipBytes, clipPath, out string clipError);
				return clip == null
					? (InfoLineKind.Warn, $"animation clip {clipPath} is not decodable: {clipError}")
					: (InfoLineKind.Note, $"animation clip read: {clip.Objects.Count} object(s), {clip.Joints.Count} track(s) on the first, {clip.Duration:0.###} s at {clip.FramesPerSecond} fps, {clip.Objects[0].KeyCount} key(s); pose composition is blocked on the missing full inverse-bind matrix (docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md section 7.4b), so the model is drawn in its rest pose");
			case "SEQUENCE":
				return (InfoLineKind.Note, "sequence state machine: it selects animation/particle state but is not a drawable surface; the viewer does not run the track timeline (known limitation)");
			case "DECAL":
				string decalType = node.Child("Type")?.Value ?? ObjectInspector.Missing;
				return decalType == "Terrain" && config?.Decals.Count > 0
					? (InfoLineKind.Ok, $"Type {decalType}: in ObjectConfig.Decals ({config.Decals.Count}), drawn by the terrain-decal path")
					: (InfoLineKind.Warn, $"Type {decalType}: not in ObjectConfig.Decals; this object path does not draw it");
			case "BONELINK":
				return ObjectConfig.BoneLinkedDocuments.ContainsKey(path)
					? (InfoLineKind.Ok, "this document placed at least one BONELINK entry at its bone rest pose")
					: (InfoLineKind.Warn, "no BONELINK entry of this document was placed (held: skeleton or bone not resolved)");
			default:
				return config?.NonDrawableType == type
					? (InfoLineKind.Warn, $"not drawn: non-geometry config ({type}), reported as RenderOmission by the loader")
					: (InfoLineKind.Warn, "not drawn by the object path");
		}
	}

	/// <summary>The tree as <see cref="InfoLineKind.Tree"/> entries; Stage holds the depth.</summary>
	private static void AppendTree(List<InfoEntry> result, PropNode node, int depth)
	{
		foreach (PropNode child in node.Children)
		{
			string label = child.Name;
			if (child.Name == "Config" && TypeOf(child) is { Length: > 0 } type)
			{
				label = $"Config  {type}";
			}
			result.Add(new InfoEntry(InfoLineKind.Tree, label, child.Children.Count > 0 ? string.Empty : child.Value, depth.ToString(System.Globalization.CultureInfo.InvariantCulture)));
			AppendTree(result, child, depth + 1);
		}
	}

	/// <summary>Plain-text form of a tree section (for the log text body).</summary>
	internal static string TreeLine(InfoEntry entry)
	{
		int depth = int.TryParse(entry.Stage, out int parsed) ? parsed : 0;
		StringBuilder line = new();
		line.Append(' ', 6 + depth * 2).Append(entry.Term);
		if (entry.Value.Length > 0)
		{
			line.Append(" = ").Append(entry.Value);
		}
		return line.ToString();
	}
}
