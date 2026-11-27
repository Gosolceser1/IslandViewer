using System.Globalization;
using System.Numerics;
using IslandEditor.Core.Games;

namespace IslandEditor.Sequence;

/// <summary>
/// Anno 1800 feedback file (<c>.fc</c>): the actors a feedback object (walkers, goats, patrols, talking groups) shows
/// and where. Read with the engine's own field names and nesting:
/// <list type="bullet">
/// <item><c>0x140ca8960</c> builds the path: the object's lowercased path with <c>.cfg</c> (string <c>0x145112640</c>)
/// replaced by <c>.fc</c> (<c>0x1451127e0</c>), else <c>.prp</c> (<c>0x1451127f0</c>) by <c>.fc</c>; the same with
/// <c>.ifo</c> (<c>0x145112800</c>) for the info file.</item>
/// <item><c>0x140cab680</c> reads the root: <c>DummyRoot</c> (<c>FUN_140cbb400</c> into <c>+0x2c8</c>), <c>SplineData</c>
/// (<c>+0x330</c>), <c>FeedbackDefinition</c> (<c>FUN_140cc91f0</c> into a 0x40-byte object at <c>+0x340</c>).</item>
/// <item><c>0x14402d200</c> reads one <c>FeedbackConfigs</c> entry: <c>AssetVariationList</c>, <c>MainObject</c>,
/// <c>FeedbackLoops</c> (<c>FUN_144038ae0</c> into <c>+0x38</c>), <c>SequenceDefinitions</c> (<c>FUN_144037980</c>,
/// a vector at <c>+0x48</c>; afterwards each entry i gets index i and its three loop objects at entry+8/+0x10/+0x18 are
/// tagged (i, 0), (i, 1), (i, 2) — the <c>Loop0</c>/<c>Loop1</c>/<c>Loop2</c> elements), the flags at <c>+0xb8</c>,
/// <c>ActorCount</c>/<c>MaxActorCount</c>/<c>CreateChance</c> (<c>+0xa8/+0xac/+0xb0</c>, then
/// <c>MaxActorCount = max(ActorCount, MaxActorCount)</c>).</item>
/// <item><c>0x14402cbb0</c> reads one loop: <c>DefaultState</c> (<c>0x14402d050</c>: <c>DummyName</c> +0, <c>DummyId</c>
/// +0x20, <c>SequenceID</c> +0x24, <c>ForceSequenceRestart</c> +0x28, <c>Visible</c> +0x29, <c>FadeVisibility</c> +0x2a,
/// <c>ResetToDefaultEveryLoop</c> +0x2b, <c>StartDummyGroup</c> +0x30) and <c>ElementContainer</c> (virtual reader at
/// loop+0x60).</item>
/// </list>
/// <c>CDATA[</c> payloads arrive without their u32 byte count (<see cref="GameDocumentReader.CutBinaryPayloads"/>).
/// </summary>
public sealed record FeedbackDocument(
	string Path,
	IReadOnlyList<FeedbackDummy> Dummies,
	IReadOnlyList<FeedbackConfig> Configs,
	IReadOnlyList<int> ValidSequenceIds,
	string? Error)
{
	/// <summary>The engine's path rule (<c>0x140ca8960</c>): lowercased, <c>.cfg</c> or else <c>.prp</c> replaced by <c>.fc</c>.</summary>
	public static string? PathFor(string objectPath)
	{
		string lower = objectPath.Replace('\\', '/').ToLowerInvariant();
		foreach (string from in new[] { ".cfg", ".prp" })
		{
			if (lower.EndsWith(from, StringComparison.Ordinal))
			{
				return lower[..^from.Length] + ".fc";
			}
		}
		return null;
	}

	public FeedbackDummy? Dummy(int id) => Dummies.FirstOrDefault(dummy => dummy.Id == id);

	public static FeedbackDocument Read(string path, byte[] data)
	{
		GameDocument document = GameDocumentReader.Read(path, data, GameProfiles.Anno1800.FileDb);
		List<FeedbackDummy> dummies = [];
		List<FeedbackConfig> configs = [];
		List<int> valid = [];
		GameNode? dummyRoot = Child(document.Root, "DummyRoot");
		if (dummyRoot != null)
		{
			CollectDummies(dummyRoot, "", dummies);
		}
		GameNode? definition = Child(document.Root, "FeedbackDefinition");
		if (definition != null)
		{
			foreach (GameNode item in Items(Child(definition, "FeedbackConfigs")))
			{
				configs.Add(ReadConfig(item));
			}
			valid.AddRange(Ints(Child(definition, "ValidSequenceIDs")));
		}
		string? error = document.Error ?? (dummyRoot == null ? "no <DummyRoot>" : definition == null ? "no <FeedbackDefinition>" : null);
		return new FeedbackDocument(path, dummies, configs, valid, error);
	}

	private static void CollectDummies(GameNode group, string groupPath, List<FeedbackDummy> dummies)
	{
		string name = Text(group, "Name") ?? "";
		string here = groupPath.Length == 0 ? name : name.Length == 0 ? groupPath : groupPath + "/" + name;
		foreach (GameNode dummy in Items(Child(group, "Dummies")))
		{
			dummies.Add(new FeedbackDummy(
				Int(dummy, "Id") ?? -1,
				Text(dummy, "Name") ?? "",
				here,
				Vector(Child(dummy, "Position")),
				Child(dummy, "Orientation") is { } q
					? new Quaternion(Float(q, "x") ?? 0f, Float(q, "y") ?? 0f, Float(q, "z") ?? 0f, Float(q, "w") ?? 1f)
					: Quaternion.Identity,
				Float(dummy, "RotationY"),
				Int(dummy, "HeightAdaptationMode") ?? 0));
		}
		foreach (GameNode child in Items(Child(group, "Groups")))
		{
			CollectDummies(child, here, dummies);
		}
	}

	private static FeedbackConfig ReadConfig(GameNode item)
	{
		List<FeedbackActorChoice> actors = [];
		if (Child(Child(item, "AssetVariationList"), "GuidVariationList") is { Bytes.Length: > 0 } list)
		{
			ReadOnlySpan<byte> bytes = list.Bytes.Span;
			for (int at = 0; at + 8 <= bytes.Length; at += 8)
			{
				actors.Add(new FeedbackActorChoice(BitConverter.ToInt32(bytes[at..]), BitConverter.ToInt32(bytes[(at + 4)..])));
			}
		}
		// FeedbackLoops: alternating <k>/<v> children (the map read by FUN_144038ae0).
		List<KeyValuePair<int, int>> loops = [];
		if (Child(item, "FeedbackLoops") is { } map)
		{
			int? key = null;
			foreach (GameNode child in map.Children)
			{
				if (child.Name == "k" && TryInt(child.Text, out int k))
				{
					key = k;
				}
				else if (child.Name == "v" && key != null && TryInt(child.Text, out int v))
				{
					loops.Add(new KeyValuePair<int, int>(key.Value, v));
					key = null;
				}
			}
		}
		List<FeedbackSequenceDefinition> definitions = [];
		foreach (GameNode definition in Items(Child(item, "SequenceDefinitions")))
		{
			FeedbackLoop?[] slots = new FeedbackLoop?[3];
			for (int n = 0; n < slots.Length; n++)
			{
				if (Child(definition, "Loop" + n.ToString(CultureInfo.InvariantCulture)) is { } loop)
				{
					slots[n] = ReadLoop(loop);
				}
			}
			definitions.Add(new FeedbackSequenceDefinition(slots));
		}
		return new FeedbackConfig(
			actors,
			Int(item, "MainObject") ?? 0,
			loops,
			definitions,
			Int(item, "ActorCount") ?? 0,
			Int(item, "MaxActorCount") ?? 0,
			Int(item, "CreateChance") ?? 0,
			Text(item, "BoneLink"),
			Text(item, "MultiplyActorByDummyCount"),
			Int(item, "IgnoreRootObjectXZRotation") == 1,
			Int(item, "IsAlwaysVisibleActor") == 1,
			Int(item, "ApplyScaleToMovementSpeed") == 1,
			Int(item, "IgnoreDistanceScale") == 1);
	}

	private static FeedbackLoop ReadLoop(GameNode loop)
	{
		GameNode? state = Child(loop, "DefaultState");
		FeedbackDefaultState defaults = new(
			Text(state, "DummyName") ?? "",
			Int(state, "DummyId") ?? 0,
			Int(state, "SequenceID") ?? -1,
			Int(state, "ForceSequenceRestart") == 1,
			Int(state, "Visible") == 1,
			Int(state, "FadeVisibility") == 1,
			Int(state, "ResetToDefaultEveryLoop") == 1,
			Text(state, "StartDummyGroup") ?? "");
		List<FeedbackElement> elements = [];
		CollectElements(Child(Child(loop, "ElementContainer"), "Elements"), elements);
		return new FeedbackLoop(defaults, elements);
	}

	private static void CollectElements(GameNode? container, List<FeedbackElement> elements)
	{
		foreach (GameNode element in Items(container))
		{
			Dictionary<string, string> fields = new(StringComparer.Ordinal);
			List<FeedbackElement> branches = [];
			foreach (GameNode child in element.Children)
			{
				if (child.Name == "BranchList")
				{
					foreach (GameNode branch in child.Children.Where(node => node.Name == "i"))
					{
						CollectElements(Child(Child(branch, "pair2"), "Elements"), branches);
					}
				}
				else if (child.Children.Count == 0 && child.Name != "hasValue")
				{
					fields[child.Name] = child.Bytes.Length > 0 ? string.Join(' ', IntsOf(child.Bytes.Span)) : child.Text ?? "";
				}
			}
			elements.Add(new FeedbackElement(Int(element, "elementType") ?? -1, fields, branches));
		}
	}

	internal static GameNode? Child(GameNode? node, string name) => node?.Children.FirstOrDefault(child => child.Name == name);

	private static IEnumerable<GameNode> Items(GameNode? node) =>
		node == null ? [] : node.Children.Where(child => child.Name == "i" && Int(child, "hasValue") != 0);

	private static string? Text(GameNode? node, string name) => Child(node, name)?.Text?.Trim();

	private static int? Int(GameNode? node, string name) => TryInt(Text(node, name), out int value) ? value : null;

	private static float? Float(GameNode? node, string name) =>
		float.TryParse(Text(node, name), NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : null;

	private static Vector3 Vector(GameNode? node) => new(Float(node, "x") ?? 0f, Float(node, "y") ?? 0f, Float(node, "z") ?? 0f);

	private static bool TryInt(string? text, out int value) => int.TryParse(text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);

	private static IEnumerable<int> Ints(GameNode? node) => node == null ? [] : IntsOf(node.Bytes.Span);

	private static List<int> IntsOf(ReadOnlySpan<byte> bytes)
	{
		List<int> values = new(bytes.Length / 4);
		for (int at = 0; at + 4 <= bytes.Length; at += 4)
		{
			values.Add(BitConverter.ToInt32(bytes[at..]));
		}
		return values;
	}
}

/// <summary>A named dummy of the <c>DummyRoot</c> tree (position/orientation in the feedback object's frame).</summary>
public sealed record FeedbackDummy(int Id, string Name, string Group, Vector3 Position, Quaternion Orientation, float? RotationY, int HeightAdaptationMode);

/// <summary>One <c>GuidVariationList</c> pair: the actor asset GUID and the index into its <c>Object/Variations</c>.</summary>
public sealed record FeedbackActorChoice(int Guid, int Variation);

/// <summary>One <c>FeedbackConfigs</c> entry (<c>0x14402d200</c>).</summary>
public sealed record FeedbackConfig(
	IReadOnlyList<FeedbackActorChoice> Actors,
	int MainObject,
	IReadOnlyList<KeyValuePair<int, int>> FeedbackLoops,
	IReadOnlyList<FeedbackSequenceDefinition> SequenceDefinitions,
	int ActorCount,
	int MaxActorCount,
	int CreateChance,
	string? BoneLink,
	string? MultiplyActorByDummyCount,
	bool IgnoreRootObjectXZRotation,
	bool IsAlwaysVisibleActor,
	bool ApplyScaleToMovementSpeed,
	bool IgnoreDistanceScale);

/// <summary>One <c>SequenceDefinitions</c> entry: up to three loops, <c>Loop0</c>..<c>Loop2</c> (null when absent).</summary>
public sealed record FeedbackSequenceDefinition(IReadOnlyList<FeedbackLoop?> Loops);

public sealed record FeedbackLoop(FeedbackDefaultState DefaultState, IReadOnlyList<FeedbackElement> Elements);

/// <summary><c>DefaultState</c> as <c>0x14402d050</c> reads it.</summary>
public sealed record FeedbackDefaultState(
	string DummyName,
	int DummyId,
	int SequenceId,
	bool ForceSequenceRestart,
	bool Visible,
	bool FadeVisibility,
	bool ResetToDefaultEveryLoop,
	string StartDummyGroup);

/// <summary>One element of a loop: its <c>elementType</c> (dispatched in <c>0x144038290</c>), its leaf fields as text, and the elements of any <c>BranchList</c>.</summary>
public sealed record FeedbackElement(int Type, IReadOnlyDictionary<string, string> Fields, IReadOnlyList<FeedbackElement> Branches);
