using System.Numerics;

namespace IslandEditor.Sequence;

/// <summary>
/// One <c>PARTICLE</c> entry a placed object's config plays, wherever it sits in the config's <c>FILE</c> tree.
/// <see cref="Offset"/>/<see cref="Rotation"/>/<see cref="Scale"/> place the emitter in the placement's own frame:
/// every <c>FILE</c> entry's <c>ORIENTATION_TRANSFORM</c> on the way down, then the emitter's own, each applied as
/// <c>parent.Offset + parent.Rotation * (child.Offset * parent.Scale)</c> - the same composition the waterfall
/// path applies between the placement and the emitter.
/// </summary>
public sealed record PlacedParticle(
	string Document,
	WaterfallEffect Effect,
	WaterfallEmitter Emitter,
	Vector3 Offset,
	Quaternion Rotation,
	float Scale,
	string? Gate,
	string FileChain,
	bool AdaptTerrainHeight,
	bool UnevenTerrain);

/// <summary>
/// Anno 1800: every <c>PARTICLE</c> entry of a placed config and of the documents its <c>FILE</c> entries name, each
/// with the gate <see cref="ParticleGate"/> reads from the data. No name filter: the waterfalls, fountains, braziers
/// and lamps are found the same way, and everything a gate holds back is returned with its reason, not dropped.
/// </summary>
public static class PlacedParticleEffect
{
	/// <summary>
	/// Reads <paramref name="config"/> and its <c>FILE</c> tree. A document that cannot be read, a <c>FILE</c> entry
	/// without a <c>FileName</c>, a missing nested document and a reference cycle are written to <paramref name="skipped"/>.
	/// A <c>FILE</c> entry naming something other than a <c>.cfg</c> is not a particle source and is not followed.
	/// </summary>
	public static List<PlacedParticle> Read(IGameDataSource source, string config, List<string> skipped, Action<WaterfallEffect>? onDocument = null, ParticleGate.ObjectState? state = null)
	{
		List<PlacedParticle> result = [];
		// The placement's own condition mask and running sequence (Mesh/Conditions, Mesh/SequenceData/CurrentSequenceID);
		// absent, the engine's defaults 0 and -1.
		ParticleGate.ObjectState objectState = state ?? ParticleGate.ObjectState.Placed;
		Visit(config, Vector3.Zero, Quaternion.Identity, 1f, null, "", [], false, false);
		return result;

		void Visit(string document, Vector3 offset, Quaternion rotation, float scale, string? inheritedGate, string chain, HashSet<string> path, bool adapt, bool uneven)
		{
			if (!path.Add(document))
			{
				skipped.Add($"{config}: FILE chain {chain} names {document} again (a cycle); not followed");
				return;
			}
			WaterfallEffect effect;
			try
			{
				effect = WaterfallEffect.Read(source, document);
			}
			catch (Exception exception) when (exception is FileNotFoundException or InvalidDataException or FormatException or WaterfallFormatException)
			{
				skipped.Add($"{(chain.Length == 0 ? config : chain + " > " + document)}: {exception.GetType().Name}: {exception.Message}");
				path.Remove(document);
				return;
			}
			onDocument?.Invoke(effect);
			foreach (WaterfallEmitter emitter in effect.Emitters)
			{
				(Vector3 o, Quaternion r, float s) = Compose(offset, rotation, scale, emitter.Offset, emitter.Rotation, emitter.TransformScale);
				// A one-shot stream (.rdp Looped 0) plays once from whatever starts it; no sequence or transformer of the
				// cfg does, and the event that does is NOT FOUND. Measured: the only ungated one-shots the 301 islands
				// place are gunboat.cfg's water_shot_miss_01/_02 and water_effect and frigate.cfg's hit_wood_base_smoke.
				string? oneShot = emitter.Particle is { Looped: false } ? $"one-shot {emitter.ParticlePath} (Looped 0): the event that starts it is NOT FOUND" : null;
				string? gate = Join(Join(inheritedGate, ParticleGate.Of(emitter.Transformers, emitter.PlayingSequences, drawable: false, objectState)), oneShot);
				result.Add(new PlacedParticle(document, effect, emitter, o, r, s, gate, chain, adapt || emitter.AdaptTerrainHeight == true, uneven));
			}
			foreach (WaterfallFileReference file in effect.Files)
			{
				if (file.Path == null)
				{
					skipped.Add($"{document}: FILE entry {file.Index} names no FileName");
					continue;
				}
				if (!file.Path.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				(Vector3 o, Quaternion r, float s) = Compose(offset, rotation, scale, file.Offset, file.Rotation, file.Scale);
				string link = chain.Length == 0 ? document : chain + " > " + document;
				Visit(file.Path, o, r, s, Join(inheritedGate, ParticleGate.Of(file.Transformers, null, drawable: true, objectState) is { } fileGate ? $"FILE entry {file.Index} of {document}: {fileGate}" : null), link, path,
					adapt || file.AdaptTerrainHeight == true, uneven || file.UnevenTerrain);
			}
			path.Remove(document);
		}
	}

	private static (Vector3, Quaternion, float) Compose(Vector3 offset, Quaternion rotation, float scale, Vector3? childOffset, Quaternion? childRotation, float? childScale) =>
		(offset + Vector3.Transform((childOffset ?? Vector3.Zero) * scale, rotation),
		 rotation * (childRotation ?? Quaternion.Identity),
		 scale * (childScale ?? 1f));

	private static string? Join(string? a, string? b) => a == null ? b : b == null ? a : a + "; " + b;
}
