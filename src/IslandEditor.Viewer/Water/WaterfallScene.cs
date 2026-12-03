using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Sequence;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer.Water;

/// <summary>
/// One placed waterfall particle stream: the island's placement transform, the emitter values from the
/// effect's <c>.cfg</c>, and the five baked textures <see cref="WaterfallTextures.Build"/> produces.
/// </summary>
public sealed record WaterfallEmitterInstance(
	string ConfigPath,
	WaterfallEffect Effect,
	WaterfallEmitter Emitter,
	WaterfallParticleSystem System,
	WaterfallTextures Textures,
	Vector3 Position,
	Quaternion Rotation,
	float Scale,
	Vector3 Colour,
	float Alpha,
	float TimeScale,
	string? TextureAtlas,
	// The filmstrip a movie-material stream samples instead of the atlas (particle.fx:271-346).
	// Null when every material of the stream is an atlas crop.
	string? MovieTexturePath,
	bool ViewAligned,
	bool Additive,
	// particle.fx:215-226: a world-space bias toward the camera, 1 unit normally and 18 with
	// UseVeryHighDepthBias. Both keys come from the effect's .cfg.
	bool UseDepthBias,
	bool VeryHighDepthBias,
	/// <summary>
	/// The cfg's <c>DarkenAtNight</c> flag. The shipped particle colour is multiplied by
	/// <c>1 - cDayNight.y * 0.65 * DarkenAtNight</c> (<c>functions_particle.fxh:655-696</c>): a fall
	/// that does not set the flag keeps its daytime brightness at night.
	/// </summary>
	bool DarkenAtNight = false,
	/// <summary>
	/// The cfg's <c>ReceiveShadows</c> flag. Kept as a read value: this pass has no shadow map bound,
	/// so the shipped shadow multiply is not applied and the count is reported.
	/// </summary>
	bool ReceiveShadows = false,
	/// <summary>
	/// The cfg's <c>SoftParticles</c> flag: the shipped pixel stage multiplies the particle alpha by
	/// <c>GetSoftParticleFactor</c> (<c>particle.fx:896-903</c>, <c>functions_particle.fxh:654-696</c>),
	/// which fades the sprite where the scene depth behind it is within
	/// <c>SOFT_DELTA_THRESHOLD (0.2) * scale</c> view units - capped at 5 m.
	/// </summary>
	bool SoftParticles = false,
	/// <summary>
	/// The primary material's <c>ColorBoost</c> byte as the engine's factor
	/// <c>pow(byte * 0.07, 2.1) + 1</c> (<c>FUN_141ede090</c>, the literal <c>0x400ccccd</c> = 2.1);
	/// 1 when the material declares none, which is the same arithmetic on byte 0.
	/// </summary>
	float ColorBoost = 1f)
{
	/// <summary>One loop of the stream in seconds: <c>FrameCount * FrameTime(ms) / 1000</c>, scaled.</summary>
	// FUN_141cb48f0: loop = FrameCount * FrameTime * config->TimeScale (+0xcc) * timeScaleMul - TimeScale
	// MULTIPLIES the period, i.e. a larger TimeScale plays the stream slower (docs/anno1800/water/
	// ANNO1800-WATER.md, the FUN_141cb48f0 listing; anno-editor-trunk WATER.md "Simulation (exe)").
	// Dividing (the earlier form) played falling_white_new (3.4) ~11.6x and bottom_vapor (5) 25x too fast.
	public double LoopSeconds => System.LoopSeconds * TimeScale;

	/// <summary>
	/// The pass's stream group: the baked textures are shared per <c>.rdp</c>, and the texture the
	/// stream samples (atlas or filmstrip) is part of the key because one group binds one <c>t5</c>.
	/// </summary>
	public string TextureKey => System.Path + "|" + (TextureAtlas ?? "") + "|" + (MovieTexturePath ?? "");
}

/// <summary>
/// The island's waterfalls, resolved the way <see cref="WaterfallEffectAudit"/> resolves the
/// population: each placement's GUID becomes a <c>.cfg</c> through the shipped <c>assets.xml</c> (or the
/// placement names the effect directly), the <c>.cfg</c> names its <c>.rdp</c> streams, and each stream
/// becomes the engine's five baked textures.
///
/// <para>
/// Nothing is defaulted: an emitter with no decodable particle, no <c>ViewAligned</c> or no colour is
/// reported through <see cref="Skipped"/> with its reason, and the draw uses only what the document
/// states. The <c>.cfg</c> fields are read by <see cref="WaterfallEffect"/> (ENGINE-WATERFALLS §8 item 6).
/// </para>
/// </summary>
public sealed record WaterfallScene(
	IReadOnlyList<WaterfallEmitterInstance> Emitters,
	IReadOnlyList<string> Skipped)
{
	public static WaterfallScene Empty { get; } = new([], []);

	/// <summary>
	/// Resolves every waterfall the island places. <paramref name="source"/> must be the same archive
	/// source the scene was loaded from; the asset indexes are built once per call (one island per run).
	/// </summary>
	public static WaterfallScene Load(IslandScene scene, IGameDataSource source)
	{
		// Every placement, resolved by the props loader's own rule (DynamicVariation/ConfigFilename, else the
		// shipped assets.xml record for GUID + Variation). There is no name filter: until 2026-11-26 only
		// configs and streams whose path contained "waterfall" were read, which dropped 11,640 of the 20,389
		// emitters the 301 islands place (park/city fountains, braziers, lamps, ruins). Which entries play is
		// now the data's own gate (ParticleGate): a sequence that plays it, or a state-dependent transformer.
		TransformFromOrientation = TransformFromDirection = TransformFromNeither = 0;
		List<WaterfallEmitterInstance> emitters = [];
		List<string> skipped = [];
		Dictionary<string, List<PlacedParticle>> effects = new(StringComparer.OrdinalIgnoreCase);
		HashSet<string> reported = new(StringComparer.OrdinalIgnoreCase);
		HashSet<string> mixedBlendReported = new(StringComparer.OrdinalIgnoreCase);
		Dictionary<string, int> gated = new(StringComparer.Ordinal);
		HashSet<string> gatedConfigs = new(StringComparer.OrdinalIgnoreCase);
		int placementsWithParticles = 0, noConfig = 0, nested = 0, dayNight = 0, terrainAdapt = 0;
		foreach ((AreaObjectPlacement placement, IslandAssetResolution? resolution) in IslandPlacementAssets.ResolvePlacements(scene.GameData.StaticPlacements, source))
		{
			string? config = resolution?.ConfigPath?.Replace('\\', '/');
			if (config == null)
			{
				noConfig++;
				continue;
			}
			// The placement's own state decides which entries play (ParticleGate, 0x141cca420/0x141c952b0).
			ParticleGate.ObjectState objectState = new(placement.Conditions, placement.CurrentSequenceId);
			string effectKey = config + "|" + objectState;
			if (!effects.TryGetValue(effectKey, out List<PlacedParticle>? placed))
			{
				placed = source.TryFind(config, out _)
					? PlacedParticleEffect.Read(source, config, skipped, onDocument: null, state: objectState)
					: [];
				effects[effectKey] = placed;
			}
			if (placed.Count == 0)
			{
				continue;
			}
			// Report a document's unread fields only when the waterfall pass can actually draw one of its
			// emitters. A ship's smoke/wake is gated by the placement state (Conditions 32 on a static
			// object), so its config is not a particle-stream source here and its MAIN/Models, MAIN/Sequences
			// and physics fields are not "unread" by the object-config reader.
			foreach (WaterfallEffect drawable in placed.Where(entry => entry.Gate == null).Select(entry => entry.Effect).DistinctBy(effect => effect.ConfigPath, StringComparer.OrdinalIgnoreCase))
			{
				if (reported.Add(drawable.ConfigPath))
				{
					ReportUnread(drawable);
				}
			}
			placementsWithParticles++;
			if (!TryPosition(placement.Position, out Vector3 position))
			{
				skipped.Add($"{config} at '{placement.Position}': the placement's position does not parse, so the stream has no origin");
				continue;
			}
			// The engine's placement transform, shared with the props (IslandPlacementAssets): Mesh/Orientation
			// quaternion, else -Direction yaw about Y; Mesh/Scale. The shipped waterfall objects carry both,
			// e.g. moderate_c_01 guid 100961 at (437.99, 20.03, 402.94): Direction 2.8771348,
			// Orientation (0.00994, -0.99101, -0.01909, 0.13203), Scale 1.2423197. The earlier code parsed
			// Direction as three Euler angles, failed on the single yaw, and drew every fall unrotated.
			if (!IslandPlacementAssets.TryPlacementTransform(placement, out Quaternion rotation, out Vector3 scale3))
			{
				skipped.Add($"{config} at '{placement.Position}': a present Orientation/Direction/Scale does not parse ('{placement.Orientation}' / '{placement.Direction}' / '{placement.Scale}'), so the fall's transform is unknown");
				continue;
			}
			if (!string.IsNullOrWhiteSpace(placement.Orientation)) { TransformFromOrientation++; }
			else if (!string.IsNullOrWhiteSpace(placement.Direction)) { TransformFromDirection++; }
			else { TransformFromNeither++; }
			// The particle path takes one uniform scale (ParticleScale); a non-uniform Mesh/Scale is reported.
			float scale = scale3.X;
			if (MathF.Abs(scale3.Y - scale3.X) > 1e-4f || MathF.Abs(scale3.Z - scale3.X) > 1e-4f)
			{
				skipped.Add($"{config} at '{placement.Position}': non-uniform Mesh/Scale {scale3} drawn with x = {scale:0.####} (the particle emitter scale is one float)");
			}
			foreach (PlacedParticle entry in placed)
			{
				WaterfallEmitter emitter = entry.Emitter;
				string document = entry.Document;
				if (entry.Gate != null)
				{
					// Held back by the data's own gate; counted by its first reason's kind and printed below.
					string kind = GateKind(entry.Gate);
					gated[kind] = gated.GetValueOrDefault(kind) + 1;
					gatedConfigs.Add(document);
					continue;
				}
				if (emitter.Particle == null)
				{
					skipped.Add($"{document} emitter {emitter.Index}: '{emitter.ParticlePath ?? "(no FileName)"}' is not a decodable .rdp");
					continue;
				}
				if (entry.FileChain.Length > 0) { nested++; }
				if (emitter.DayNightTimeSlice != null || emitter.DayNightFadeTime != null) { dayNight++; }
				if (entry.AdaptTerrainHeight || entry.UnevenTerrain) { terrainAdapt++; }
				WaterfallTextures textures;
				try
				{
					textures = WaterfallTextures.Build(emitter.Particle);
				}
				catch (ArgumentException exception)
				{
					skipped.Add($"{document} emitter {emitter.Index}: {exception.Message}");
					continue;
				}
				// The emitter's own offset/orientation/scale sit in the placement's frame; the engine
				// applies them before the object transform (ORIENTATION_TRANSFORM, §8 item 6).
				// The offset is rotated by the object's rotation: position + R * (offset * scale). Adding it
				// unrotated (as before 2026-11-25) moved the emitters of colony01_c_01's 230 waterfalls by a
				// median 0.97 m, p90 4.0 m and up to 20.1 m, since the objects tilt up to 44.6 degrees.
				// entry.Offset/Rotation/Scale already compose every FILE entry's ORIENTATION_TRANSFORM on the way down
				// to the emitter's own (PlacedParticleEffect), e.g. mining_01_middle.cfg > mining_01_coal_heap_big.cfg.
				Vector3 localPosition = position + Vector3.Transform(entry.Offset * scale, rotation);
				Quaternion localRotation = rotation * entry.Rotation;
				// The material a particle references carries ViewAligned/Additive/cropUVWH; a stream can
				// in principle use several, so the first particle's material is the stream's primary one
				// and the count of distinct materials is reported when it is more than one.
				WaterfallMaterial? material = null;
				if (emitter.Particle.Materials.Count > 0)
				{
					int materialIndex = emitter.Particle.Particles.Count > 0 ? emitter.Particle.Particles[0].Material : 0;
					if (materialIndex >= 0 && materialIndex < emitter.Particle.Materials.Count)
					{
						material = emitter.Particle.Materials[materialIndex];
					}
				}
				// A WaveParticle material (record +0x13, sub_141edc370 at 0x141edcb0d) gets technique mode 6 = PARTICLE_WAVE_PARTICLE
				// (sub_141cb6f40), whose vertex shader writes PositionPS in cParticlePhysicalWavesArea space (particle.fx:228-235):
				// it is drawn into the physical-wave map, not the colour target. Drawing it as a colour quad was a visible square.
				// INFERRED: that mode-6 draws are routed out of the colour pass; the wave-map contribution is not built here.
				if (material?.WaveParticle is int wave && wave != 0)
				{
					skipped.Add($"{document} emitter {emitter.Index}: {emitter.ParticlePath} is a WaveParticle material (PARTICLE_WAVE_PARTICLE writes the physical-wave map, particle.fx:228-235); not drawn as a colour quad, and its wave-map contribution is NOT built");
					continue;
				}
				// One draw binds one blend state, so a stream whose materials disagree on Additive is drawn
				// with the primary material's blend; the mismatch is listed, not hidden.
				if (material != null && emitter.Particle.Materials.Any(m => ((m.Additive ?? 0) != 0) != ((material.Additive ?? 0) != 0))
					&& mixedBlendReported.Add(emitter.ParticlePath ?? document))
				{
					skipped.Add($"{document} emitter {emitter.Index}: the materials of {emitter.ParticlePath} mix Additive 0 and 1; the stream is drawn with the primary material's Additive {material.Additive ?? 0} (one blend state per draw)");
				}
				// A stream is one texture in the pass (t5). A material that declares MovieFPS names an
				// animated filmstrip instead of an atlas cell (particle.fx:80-99, 271-346), and the
				// shipped movie materials ship no cropUVWH at all, so the two forms are exclusive here.
				string? movieTexture = null;
				bool mixedForms = false;
				foreach (WaterfallMaterial candidate in emitter.Particle.Materials)
				{
					if (candidate.MovieFps == null || candidate.MovieTexturePath == null)
					{
						continue;
					}
					if (movieTexture == null)
					{
						movieTexture = candidate.MovieTexturePath;
					}
					else if (!string.Equals(movieTexture, candidate.MovieTexturePath, StringComparison.OrdinalIgnoreCase))
					{
						skipped.Add($"{document} emitter {emitter.Index}: the materials of {emitter.ParticlePath} name two filmstrips ({movieTexture} and {candidate.MovieTexturePath}) and one draw binds one texture, so the stream is not drawn");
						mixedForms = true;
						break;
					}
				}
				if (mixedForms)
				{
					continue;
				}
				emitters.Add(new WaterfallEmitterInstance(
					document,
					entry.Effect,
					emitter,
					emitter.Particle,
					textures,
					localPosition,
					localRotation,
					scale * entry.Scale,
					emitter.Color ?? Vector3.One,
					emitter.Alpha ?? 1f,
					emitter.TimeScale ?? 1f,
					// The .cfg's TextureAtlas is empty on the shipped waterfall documents; the atlas the crop
					// indexes is the one the .rdp names (TexturePath).
					emitter.TextureAtlas ?? emitter.Particle.TexturePath,
					// Null for an atlas stream; the filmstrip for a movie stream (the shipped movie
					// streams declare no TexturePath at all).
					movieTexture,
					material?.ViewAligned ?? false,
					(material?.Additive ?? 0) != 0,
					// An absent cfg key keeps the PARTICLE cfg reset value (sub_141cb5ed0, read from the exe by
					// WaterfallEngineValues): DarkenAtNight 1, the other flags 0. A default the exe cannot serve is false
					// and NF-ENGINE-CONSTANT says so.
					emitter.UseDepthBias ?? WaterfallEngineValues.UseDepthBiasDefault ?? false,
					emitter.UseVeryHighDepthBias ?? WaterfallEngineValues.UseVeryHighDepthBiasDefault ?? false,
					emitter.DarkenAtNight ?? WaterfallEngineValues.DarkenAtNightDefault ?? false,
					emitter.ReceiveShadows ?? WaterfallEngineValues.ReceiveShadowsDefault ?? false,
					emitter.SoftParticles ?? WaterfallEngineValues.SoftParticlesDefault ?? false,
					// sub_14f9c75a0: pow(byte x 7 / 100, 2.2) + 1, every constant read from the exe; absent = byte 0.
					WaterfallEngineValues.ColorBoost(material?.ColorBoost)));
			}
		}
		int noScale = emitters.Count(e => e.Emitter.TransformScale is null);
		int noAlpha = emitters.Count(e => e.Emitter.Alpha is null);
		int noTimeScale = emitters.Count(e => e.Emitter.TimeScale is null);
		int noColour = emitters.Count(e => e.Emitter.Color is null);
		if (noScale + noAlpha + noTimeScale + noColour > 0)
		{
			Log.Omission("RO-WATER", "water.waterfall.emitter", $"waterfall emitters: of {emitters.Count}, {noScale} carry no TransformScale, {noAlpha} no Alpha, {noTimeScale} no TimeScale, {noColour} no Color; the identity 1 (white for Color) is used (the engine's default is not recovered)");
		}
		int gatedTotal = gated.Values.Sum();
		Console.WriteLine($"water    placed particle streams: {placementsWithParticles} placement(s) whose config tree has PARTICLE entries, {emitters.Count} stream(s) drawn"
			+ $" ({nested} through a FILE entry), {gatedTotal} held back by the data's gate, {noConfig} placement(s) resolve to no config");
		if (gatedTotal > 0)
		{
			// ParticleGate: a SEQUENCE plays the entry, or a transformer makes it depend on an object state
			// (VISIBILITY/COLOR/DAMAGE/BONELINK). The readers and the test are confirmed (0x141ccb370, 0x141c95780,
			// 0x141cca420 TEST [RDX+0x34],R8D; 0x141c952b0). The state the test reads is the load-time
			// Mesh/Conditions (default 0) and CurrentSequenceID; the gameplay producers that set later condition bits
			// (0x140ad76c0/0x140ad7b60) are not simulated, so these entries are not drawn.
			Log.Omission("RO-PARTICLES", "particles.state-gated", $"placed particle streams: {gatedTotal} entr(ies) of {gatedConfigs.Count} document(s) play only in an object state the load-time mask does not have ("
				+ string.Join(", ", gated.OrderByDescending(pair => pair.Value).Select(pair => $"{pair.Key} {pair.Value}")) + "); the test is the engine's (VISIBILITY 0x141cca420), but the gameplay bits that enable them are not simulated");
		}
		if (dayNight > 0)
		{
			Log.Omission("RO-PARTICLES", "particles.daynight", $"placed particle streams: {dayNight} drawn stream(s) carry a DAYNIGHT_TRANSFORM (reader 0x14f91acf0: FadeTime/TimeSlice/ApplyRandomOffset); its effect is not applied, so they play at every time of day");
		}
		if (terrainAdapt > 0)
		{
			Log.Omission("RO-PARTICLES", "particles.terrain-adapt", $"placed particle streams: {terrainAdapt} drawn stream(s) set AdaptTerrainHeight or sit under an UNEVENTERRAIN_TRANSFORM; the terrain adaptation is not applied, they keep the placement's height");
		}
		Console.WriteLine($"water    particle placements: transform read by the shared engine rule (IslandPlacementAssets.TryPlacementTransform) - {TransformFromOrientation} from Mesh/Orientation, {TransformFromDirection} from -Direction yaw, {TransformFromNeither} with neither (identity)");
		return new WaterfallScene(emitters, skipped);
	}

	/// <summary>The kind of a <see cref="ParticleGate"/> reason, for the per-island count.</summary>
	private static string GateKind(string gate)
	{
		string first = gate.Split(' ', 2)[0];
		return first switch
		{
			"played" => "SEQUENCE",
			"FILE" => "FILE-entry",
			_ => first,
		};
	}

	/// <summary>
	/// Reads one waterfall config, or records why it cannot be read and returns null.
	/// <see cref="WaterfallFormatException"/> is the reader's own "not the shipped shape" error
	/// (<c>WaterfallEffect.cs</c>); before 2026-11-25 it was missing from this filter, so a malformed
	/// <c>.cfg</c>/<c>.rdp</c> ended the island load instead of being reported as a skipped effect.
	/// </summary>
	internal static WaterfallEffect? TryReadEffect(IGameDataSource source, string config, List<string> skipped)
	{
		try
		{
			return WaterfallEffect.Read(source, config);
		}
		catch (Exception exception) when (exception is FileNotFoundException or InvalidDataException or FormatException or WaterfallFormatException)
		{
			skipped.Add($"{config}: {exception.GetType().Name}: {exception.Message}");
			return null;
		}
	}

	/// <summary>
	/// One line per loaded waterfall config listing every field its readers keep but do not interpret
	/// (<see cref="WaterfallEffect.UnreadFields"/>, <see cref="WaterfallEmitter.UnreadFields"/>,
	/// <see cref="WaterfallParticleSystem.UnreadFields"/>, <see cref="WaterfallMaterial.UnreadFields"/>),
	/// each with its count, so a shipped field is never dropped without a word.
	/// </summary>
	private static void ReportUnread(WaterfallEffect effect)
	{
		Dictionary<string, int> fields = new(StringComparer.Ordinal);
		void Add(string scope, IEnumerable<WaterfallField> unread)
		{
			foreach (WaterfallField field in unread)
			{
				string key = scope + field.Name;
				fields[key] = fields.GetValueOrDefault(key) + 1;
			}
		}
		Add("MAIN/", effect.UnreadFields);
		foreach (WaterfallEmitter emitter in effect.Emitters)
		{
			Add("PARTICLE/", emitter.UnreadFields);
		}
		foreach (WaterfallParticleSystem system in effect.Emitters.Select(e => e.Particle).OfType<WaterfallParticleSystem>().DistinctBy(p => p.Path, StringComparer.OrdinalIgnoreCase))
		{
			Add("rdp/", system.UnreadFields);
			foreach (WaterfallMaterial material in system.Materials)
			{
				Add("rdp/Material/", material.UnreadFields);
			}
		}
		if (fields.Count > 0)
		{
			Log.Omission("RO-WATER", "water.waterfall.unread",
				$"particle-stream config {effect.ConfigPath}: {fields.Values.Sum()} field occurrence(s) are kept but not interpreted by the reader: "
				+ string.Join(", ", fields.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"{pair.Key} x{pair.Value}")));
		}
	}

	/// <summary><c>"x y z"</c>, the placement's own encoding (the same one <c>IslandWater.Vec</c> reads).</summary>
	private static bool TryPosition(string? text, out Vector3 position)
	{
		position = Vector3.Zero;
		return text != null && TryTriple(text, out position);
	}

	/// <summary>The placement's <c>Direction</c> as an Euler triple, in radians.</summary>
	/// <summary>How the last load read each waterfall placement's transform (printed per island).</summary>
	internal static int TransformFromOrientation, TransformFromDirection, TransformFromNeither;

	private static bool TryTriple(string text, out Vector3 value)
	{
		value = Vector3.Zero;
		string[] parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		if (parts.Length != 3
			|| !float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float x)
			|| !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float y)
			|| !float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float z))
		{
			return false;
		}
		value = new Vector3(x, y, z);
		return true;
	}
}
