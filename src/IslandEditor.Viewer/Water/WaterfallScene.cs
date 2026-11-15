using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Sequence;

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
	bool VeryHighDepthBias)
{
	/// <summary>One loop of the stream in seconds: <c>FrameCount * FrameTime(ms) / 1000</c>, scaled.</summary>
	public double LoopSeconds => System.LoopSeconds / Math.Max(0.0001f, TimeScale);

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
		// The GUID -> asset map lives in the shipped assets.xml documents, the only place a placement's
		// GUID becomes a file name (WaterfallEffectAudit.Population does the same for the population).
		List<IslandAssetIndex> indexes = [];
		foreach (string document in source.Paths.Where(path => path.EndsWith("assets.xml", StringComparison.OrdinalIgnoreCase)))
		{
			if (!source.TryFind(document, out _))
			{
				continue;
			}
			using MemoryStream stream = new(source.Read(document), writable: false);
			indexes.Add(IslandAssetIndex.ReadMatching(stream, "waterfall"));
		}

		List<WaterfallEmitterInstance> emitters = [];
		List<string> skipped = [];
		Dictionary<string, WaterfallEffect?> effects = new(StringComparer.OrdinalIgnoreCase);
		foreach (AreaObjectPlacement placement in scene.GameData.StaticPlacements)
		{
			string? config = null;
			foreach (IslandAssetIndex index in indexes)
			{
				IslandAssetResolution resolution = index.Resolve(placement);
				if (resolution.Resolved && resolution.ConfigPath!.Contains("waterfall", StringComparison.OrdinalIgnoreCase))
				{
					config = resolution.ConfigPath.Replace('\\', '/');
					break;
				}
			}
			if (config == null && placement.ConfigFilename is { } named && named.Contains("waterfall", StringComparison.OrdinalIgnoreCase))
			{
				config = named.Replace('\\', '/');
			}
			if (config == null)
			{
				continue;
			}
			if (!effects.TryGetValue(config, out WaterfallEffect? effect))
			{
				try
				{
					effect = WaterfallEffect.Read(source, config);
				}
				catch (Exception exception) when (exception is FileNotFoundException or InvalidDataException or FormatException)
				{
					skipped.Add($"{config}: {exception.GetType().Name}: {exception.Message}");
					effect = null;
				}
				effects[config] = effect;
			}
			if (effect == null)
			{
				continue;
			}
			if (!TryPosition(placement.Position, out Vector3 position))
			{
				skipped.Add($"{config} at '{placement.Position}': the placement's position does not parse, so the stream has no origin");
				continue;
			}
			Quaternion rotation = Quaternion.Identity;
			if (placement.Direction is { } direction && TryEuler(direction, out Quaternion turned))
			{
				rotation = turned;
			}
			float scale = 1f;
			if (placement.Scale != null && float.TryParse(placement.Scale, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedScale))
			{
				scale = parsedScale;
			}
			foreach (WaterfallEmitter emitter in effect.Emitters)
			{
				if (emitter.Particle == null)
				{
					skipped.Add($"{config} emitter {emitter.Index}: '{emitter.ParticlePath ?? "(no FileName)"}' is not a decodable .rdp");
					continue;
				}
				if (!(emitter.ParticlePath ?? "").Contains("waterfall", StringComparison.OrdinalIgnoreCase))
				{
					// A config can also play non-waterfall streams (duckweed, fountain spray).
					continue;
				}
				WaterfallTextures textures;
				try
				{
					textures = WaterfallTextures.Build(emitter.Particle);
				}
				catch (ArgumentException exception)
				{
					skipped.Add($"{config} emitter {emitter.Index}: {exception.Message}");
					continue;
				}
				// The emitter's own offset/orientation/scale sit in the placement's frame; the engine
				// applies them before the object transform (ORIENTATION_TRANSFORM, §8 item 6).
				Vector3 localPosition = position + (emitter.Offset ?? Vector3.Zero) * scale;
				Quaternion localRotation = rotation * (emitter.Rotation ?? Quaternion.Identity);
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
						skipped.Add($"{config} emitter {emitter.Index}: the materials of {emitter.ParticlePath} name two filmstrips ({movieTexture} and {candidate.MovieTexturePath}) and one draw binds one texture, so the stream is not drawn");
						mixedForms = true;
						break;
					}
				}
				if (mixedForms)
				{
					continue;
				}
				emitters.Add(new WaterfallEmitterInstance(
					config,
					effect,
					emitter,
					emitter.Particle,
					textures,
					localPosition,
					localRotation,
					scale * (emitter.TransformScale ?? 1f),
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
					// §8 item 6: both depth-bias keys come from the .cfg; an absent key is false, the
					// shipped documents all declare it explicitly.
					emitter.UseDepthBias ?? false,
					emitter.UseVeryHighDepthBias ?? false));
			}
		}
		return new WaterfallScene(emitters, skipped);
	}

	/// <summary><c>"x y z"</c>, the placement's own encoding (the same one <c>IslandWater.Vec</c> reads).</summary>
	private static bool TryPosition(string? text, out Vector3 position)
	{
		position = Vector3.Zero;
		return text != null && TryTriple(text, out position);
	}

	/// <summary>The placement's <c>Direction</c> as an Euler triple, in radians.</summary>
	private static bool TryEuler(string text, out Quaternion rotation)
	{
		rotation = Quaternion.Identity;
		if (!TryTriple(text, out Vector3 euler))
		{
			return false;
		}
		rotation = Quaternion.CreateFromYawPitchRoll(euler.Y, euler.X, euler.Z);
		return true;
	}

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
