namespace IslandEditor.Sequence;

/// <summary>
/// Anno 1800: whether a <c>.cfg</c>'s <c>PARTICLE</c> (or <c>FILE</c>) entry plays on an object that is only placed, i.e.
/// one that runs no sequence and carries no gameplay state. Everything here is read from the entry itself; the
/// rule is the data's own structure, not a name, template or family list.
///
/// <para><b>What holds an entry back</b> (measured over the 20,389 emitters the 301 shipped islands place,
/// <c>SequenceCore --particle-population</c>):</para>
/// <list type="bullet">
/// <item>A <c>SEQUENCE</c> config of the same document plays it: a <c>TrackElement</c> of <c>Type 1</c> names its
/// index as <c>ParticleID</c> with a Start/EndTime, e.g. <c>residence_tier01_normal_m_01.cfg</c> SEQUENCE 1053 plays
/// ParticleID 0 (<c>riot_torch.rdp</c>) from 1319 to 4318 ms. A placed object runs no sequence.</item>
/// <item>A transformer whose effect depends on an object state: <c>VISIBILITY_TRANSFORM</c> (reader
/// <c>0x141ccb370</c>: <c>Conditions</c> u32 at +0x18, <c>AnimationTime</c> +0x20, <c>AnimationMode</c> +0x24),
/// <c>COLOR_TRANSFORM</c> (reader <c>0x141c95780</c>: <c>Conditions</c> +0x18, <c>ApplyAlways</c> bit 0 and
/// <c>StartInvisible</c> bit 1 of +0x20, states at +0x28 of 0x1c bytes with their own <c>Condition</c> at +0x14),
/// <c>DAMAGE_TRANSFORM</c> (reader <c>0x14f918080</c>: <c>StartDamage</c>/<c>EndDamage</c>/<c>StartScale</c>),
/// <c>BONELINK_TRANSFORM</c> (follows an animated bone) and an <c>ORIENTATION_TRANSFORM</c> with non-zero
/// <c>Conditions</c>. The readers and the run-time test are confirmed (VISIBILITY <c>0x141cca420</c>
/// <c>TEST dword ptr [RDX+0x34],R8D</c>; COLOR <c>0x141c952b0</c>). What is simulated is only the <b>load-time</b>
/// object state (<c>Mesh/Conditions</c>, default 0, and <c>CurrentSequenceID</c>); the gameplay producers that set
/// later condition bits (<c>0x140ad76c0</c>/<c>0x140ad7b60</c>) are not, so an entry the load-time state does not
/// satisfy is not drawn and its reason is printed.</item>
/// <item>A transformer type this rule does not know: not drawn, named in the reason.</item>
/// </list>
/// <para><c>DAYNIGHT_TRANSFORM</c> (reader <c>0x14f91acf0</c>) and <c>UNEVENTERRAIN_TRANSFORM</c> do not hold an entry
/// back; the caller counts them, because the viewer does not apply either.</para>
/// </summary>
public static class ParticleGate
{
	/// <summary>Transformer types that position or adapt an entry but never hide it.</summary>
	private static readonly HashSet<string> Positional = new(StringComparer.Ordinal)
	{
		"ORIENTATION_TRANSFORM", "DAYNIGHT_TRANSFORM", "UNEVENTERRAIN_TRANSFORM",
	};

	/// <summary>One <c>COLOR_TRANSFORM</c> state: its <c>Condition</c> (+0x14) and <c>Color.a</c> (+0xc), 0x141c95780.</summary>
	public readonly record struct ColorState(uint Condition, float? Alpha);

	/// <summary>One transformer of an entry, independent of the document reader that produced it.</summary>
	/// <param name="Type">Its <c>ConfigType</c>.</param>
	/// <param name="Field">Reads one leaf of the transformer (null when absent).</param>
	/// <param name="States">The <c>State</c> children (COLOR_TRANSFORM), in document order.</param>
	public readonly record struct Transformer(string Type, Func<string, string?> Field, IReadOnlyList<ColorState> States);

	/// <summary>
	/// What the run-time transformers test, per placed object: the render object's condition mask
	/// (<c>Mesh/Conditions</c>, default 0, posted by <c>OBJECT_SET_CONDITIONS</c> at creation) and the running
	/// sequence (<c>Mesh/SequenceData/CurrentSequenceID</c>, default -1).
	/// </summary>
	public readonly record struct ObjectState(uint Conditions, int CurrentSequence)
	{
		public static ObjectState Placed { get; } = new(0, -1);

		public override string ToString() => $"mask {Conditions}, sequence {CurrentSequence}";
	}

	/// <summary>The transformers of a <see cref="WaterfallNode"/> entry.</summary>
	public static IReadOnlyList<Transformer> TransformersOf(WaterfallNode entry) =>
		(entry.Child("Transformer")?.Children ?? []).Where(child => child.Name == "Config").Select(child => new Transformer(
			child.Child("ConfigType")?.Value ?? "(no ConfigType)",
			name => WaterfallEffect.Text(child, name),
			child.Children.Where(state => state.Name == "State").Select(state => new ColorState(
				uint.TryParse(WaterfallEffect.Text(state, "Condition"), out uint condition) ? condition : 0u,
				WaterfallEffect.Number(state, "Color.a"))).ToArray())).ToArray();

	/// <summary>The gate for an object with no stored state and no sequence (mask 0, sequence -1).</summary>
	public static string? Of(WaterfallNode entry, IReadOnlyCollection<string>? playingSequences) =>
		Of(TransformersOf(entry), playingSequences, drawable: false, ObjectState.Placed);

	/// <summary>The mesh/particle gate for an object with no stored state and no sequence.</summary>
	public static string? Of(IEnumerable<Transformer> transformers, IReadOnlyCollection<string>? playingSequences, bool drawable) =>
		Of(transformers, playingSequences, drawable, ObjectState.Placed);

	/// <summary>
	/// The colour alpha a <c>COLOR_TRANSFORM</c> settles at for <paramref name="state"/>, the engine's apply
	/// <c>0x141c952b0</c>: when <c>ApplyAlways</c> is 0 and <c>ctx+0x30 &lt; 0</c> the transform is not applied, so the
	/// entry keeps its start colour (alpha 0 with <c>StartInvisible</c>, else 1) - INFERRED: ctx+0x30 is read as the
	/// running sequence (its default -1 matches SequenceData). Otherwise the mask is zeroed unless
	/// <c>Conditions &amp; mask != 0</c>, and the first state with <c>Condition &amp; mask != 0</c> (or, for mask 0, with
	/// <c>Condition == 0</c>) gives the target colour; with no such state the target is white, alpha 1.
	/// </summary>
	public static float ColorAlpha(Transformer transform, ObjectState state)
	{
		bool applyAlways = transform.Field("ApplyAlways") == "1";
		bool startInvisible = transform.Field("StartInvisible") == "1";
		if (!applyAlways && state.CurrentSequence < 0)
		{
			return startInvisible ? 0f : 1f;
		}
		uint conditions = uint.TryParse(transform.Field("Conditions"), out uint parsed) ? parsed : 0u;
		uint mask = (conditions & state.Conditions) == 0 ? 0u : state.Conditions;
		foreach (ColorState colorState in transform.States)
		{
			if ((mask & colorState.Condition) != 0 || (mask == 0 && colorState.Condition == 0))
			{
				return colorState.Alpha ?? 1f;
			}
		}
		return 1f;
	}

	/// <summary>
	/// The gate over an entry's transformers for one placed object's <paramref name="state"/>. <paramref name="drawable"/>
	/// selects the mesh rule (<c>MODEL</c>, <c>CLOTH</c>, <c>PROP</c>, <c>FILE</c>, <c>PROPCONTAINER</c>):
	/// <c>ANIMATION_TRANSFORM</c>/<c>DISTANCESCALE_TRANSFORM</c> do not hide a mesh on any evidence found, and
	/// <c>OBJECTLINK_TRANSFORM</c> places the entry in one of the config's own models' frame, which the props walk
	/// composes. In the particle rule <c>OBJECTLINK_TRANSFORM</c> still holds the entry back: that path does not
	/// track the document's models.
	/// </summary>
	public static string? Of(IEnumerable<Transformer> transformers, IReadOnlyCollection<string>? playingSequences, bool drawable, ObjectState state)
	{
		List<string> reasons = [];
		if (playingSequences is { Count: > 0 }
			&& !playingSequences.Contains(state.CurrentSequence.ToString(System.Globalization.CultureInfo.InvariantCulture)))
		{
			reasons.Add($"played only by SEQUENCE {string.Join(",", playingSequences)} (TrackElement Type 1); the placement runs {(state.CurrentSequence < 0 ? "no sequence" : "sequence " + state.CurrentSequence)}");
		}
		foreach (Transformer transform in transformers)
		{
			string conditions = transform.Field("Conditions") ?? "(absent)";
			bool matches = !uint.TryParse(conditions, out uint bits) || bits == 0 || (bits & state.Conditions) != 0;
			switch (transform.Type)
			{
				// INFERRED by analogy with VISIBILITY: an ORIENTATION_TRANSFORM whose condition bits miss the mask.
				case "ORIENTATION_TRANSFORM" when !matches:
					reasons.Add($"ORIENTATION_TRANSFORM Conditions {conditions}, object mask {state.Conditions}");
					break;
				// 0x141cca420: hidden when Conditions != 0 and (object mask & Conditions) == 0 (TEST [RDX+0x34],R8D).
				case "VISIBILITY_TRANSFORM" when !matches:
					reasons.Add($"VISIBILITY_TRANSFORM Conditions {conditions}, object mask {state.Conditions}");
					break;
				case "VISIBILITY_TRANSFORM":
					break;
				case "COLOR_TRANSFORM":
					if (ColorAlpha(transform, state) <= 0f)
					{
						reasons.Add($"COLOR_TRANSFORM settles at alpha 0 (Conditions {conditions}, StartInvisible {transform.Field("StartInvisible") ?? "(absent)"}, ApplyAlways {transform.Field("ApplyAlways") ?? "(absent)"}, {state})");
					}
					break;
				case "DAMAGE_TRANSFORM":
					reasons.Add($"DAMAGE_TRANSFORM StartDamage {transform.Field("StartDamage") ?? "(absent)"}");
					break;
				case "BONELINK_TRANSFORM":
					reasons.Add($"BONELINK_TRANSFORM ModelID {transform.Field("ModelID") ?? "(absent)"} (follows an animated bone)");
					break;
				case "OBJECTLINK_TRANSFORM" when !drawable:
					reasons.Add($"OBJECTLINK_TRANSFORM ModelID {transform.Field("ModelID") ?? "(absent)"} (follows one of the config's models; the particle path does not compose it)");
					break;
				// A mesh's OBJECTLINK_TRANSFORM (ModelID = index into the same document's MODEL list, e.g.
				// residence_tier04_07.cfg links its 5 containers to models 0-2 of its 3) is composed by the caller.
				case "ANIMATION_TRANSFORM" or "DISTANCESCALE_TRANSFORM" or "OBJECTLINK_TRANSFORM" when drawable:
					break;
				default:
					if (!Positional.Contains(transform.Type))
					{
						reasons.Add($"{transform.Type} (a transformer this rule does not model)");
					}
					break;
			}
		}
		return reasons.Count == 0 ? null : string.Join("; ", reasons);
	}

	/// <summary>
	/// The document's sequences by the <c>ParticleID</c> they play: every <c>TrackElement</c> of <c>Type 1</c> inside a
	/// <c>SEQUENCE</c> config, keyed by its <c>ParticleID</c>, with the playing <c>SequenceID</c>s.
	/// </summary>
	public static Dictionary<int, SortedSet<string>> SequenceParticles(WaterfallNode root)
	{
		Dictionary<int, SortedSet<string>> played = new();
		Visit(root, null);
		return played;

		void Visit(WaterfallNode node, string? sequence)
		{
			foreach (WaterfallNode child in node.Children)
			{
				string? current = sequence;
				if (child.Name == "Config" && child.Child("ConfigType")?.Value == "SEQUENCE")
				{
					current = child.Child("SequenceID")?.Value ?? "(no SequenceID)";
				}
				if (child.Name == "TrackElement" && child.Child("Type")?.Value == "1" && WaterfallEffect.Integer(child, "ParticleID") is int id)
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
}
