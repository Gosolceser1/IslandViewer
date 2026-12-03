using System.Buffers.Binary;
using System.Globalization;
using System.Numerics;
using System.Text;

namespace IslandEditor.Sequence;

/// <summary>
/// One shipped waterfall effect object: a <c>.cfg</c> whose <c>PARTICLE</c> entries name the
/// <c>.rdp</c> particle documents the effect plays.
///
/// <para><b>Where the effect lives.</b> The install ships six configs whose name carries
/// <c>waterfall</c> — <c>data/graphics/effects/water/waterfall_01.cfg</c> plus
/// <c>waterfall_01_bttm</c>, <c>waterfall_02_bttm</c>, <c>waterfall_03_bttm</c> in the same folder,
/// <c>data/dlc06/graphics/effects/water/waterfall_01_darker.cfg</c> and
/// <c>data/graphics/effects/animated/waterfall_01.cfg</c> — and between them they name nine
/// <c>.rdp</c> files. The format of both is documented, with the byte evidence, in
/// <c>docs/anno1800/water/ANNO1800-WATER.md (old WATERFALL-EFFECT-DATA)</c>.</para>
///
/// <para><b>Both documents are the engine's pseudo-XML, not XML.</b> An element opens with
/// <c>&lt;Name&gt;</c> and closes with either <c>&lt;/&gt;</c> (the innermost open element, which is
/// what every <c>.rdp</c> uses) or <c>&lt;/Name&gt;</c>. In a <c>.rdp</c> a leaf may instead carry a
/// binary payload: the text <c>CDATA[</c>, a little-endian <c>uint32</c> byte count, that many raw
/// bytes, then <c>]</c>. The count is what makes the payload recoverable — a scan for the <c>]</c>
/// terminator would be ambiguous, because the payload is arbitrary bytes.</para>
/// </summary>
/// <param name="ConfigPath">The <c>.cfg</c>'s game path, as the index spells it.</param>
/// <param name="Center">The object's <c>Center.x/y/z</c>, in the object's own space; null when absent.</param>
/// <param name="Extent">
/// The object's <c>Extent.x/y/z</c>: the <b>half</b> size of the effect's box, the same number the
/// sibling <c>.ifo</c> ships as <c>BoundingBox/Extents</c>. Evidence: the decoded particle positions
/// reproduce <c>Center ± Extent</c> as their exact span (see <see cref="WaterfallParticleSystem"/>).
/// </param>
/// <param name="Radius">The object's <c>Radius</c> (the <c>.ifo</c> box diagonal), null when absent.</param>
/// <param name="Emitters">Every <c>&lt;Config&gt;&lt;ConfigType&gt;PARTICLE</c> entry, in document order.</param>
/// <param name="UnreadFields">Top-level fields this reader does not interpret, with their offsets.</param>
public sealed record WaterfallEffect(
	string ConfigPath,
	Vector3? Center,
	Vector3? Extent,
	float? Radius,
	IReadOnlyList<WaterfallEmitter> Emitters,
	IReadOnlyList<WaterfallField> UnreadFields)
{
	/// <summary>The document's <c>FILE</c> entries, in document order.</summary>
	public IReadOnlyList<WaterfallFileReference> Files { get; init; } = [];

	/// <summary>Every <c>ParticleID</c> a <c>SEQUENCE</c> track element of the document names.</summary>
	public IReadOnlyList<int> SequenceParticleIds { get; init; } = [];

	/// <summary>Every distinct <c>.rdp</c> the effect's emitters name, in document order.</summary>
	public IEnumerable<string> ParticlePaths =>
		Emitters.Select(emitter => emitter.ParticlePath).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase);

	/// <summary>
	/// Reads one waterfall <c>.cfg</c> and every <c>.rdp</c> it names, through the archive source the
	/// sequence layer already uses (<see cref="IGameDataSource"/>, normally <see cref="ArchiveGameDataSource"/>).
	/// </summary>
	/// <exception cref="FileNotFoundException">The config or a particle document is not in the source.</exception>
	/// <exception cref="WaterfallFormatException">A document does not have the shipped shape.</exception>
	public static WaterfallEffect Read(IGameDataSource source, string configPath)
	{
		if (!source.TryFind(configPath, out _))
		{
			throw new FileNotFoundException($"the game source has no {configPath}", configPath);
		}
		WaterfallDocument document = WaterfallDocument.Parse(source.Read(configPath), configPath);
		WaterfallNode main = document.Root.Children.FirstOrDefault(child => string.Equals(child.Child("ConfigType")?.Value, "MAIN", StringComparison.Ordinal))
			?? document.Root.Children.FirstOrDefault()
			?? throw new WaterfallFormatException($"{configPath}: the document has no element");

		List<WaterfallEmitter> emitters = new();
		List<WaterfallField> unread = new();
		foreach (WaterfallNode child in main.Children)
		{
			// Center/Extent are read from either spelling (<Center.x> leaves or a <Center> group), so
			// both spellings count as interpreted; everything else this reader does not model is kept.
			bool interpreted = child.Name is "ConfigType" or "Radius" or "Particles"
				|| child.Name == "Center" || child.Name.StartsWith("Center.", StringComparison.Ordinal)
				|| child.Name == "Extent" || child.Name.StartsWith("Extent.", StringComparison.Ordinal);
			if (interpreted)
			{
				continue;
			}
			unread.Add(WaterfallField.Of(child));
		}
		Dictionary<int, SortedSet<string>> played = ParticleGate.SequenceParticles(document.Root);
		CollectEmitters(main, source, configPath, emitters, played);
		List<WaterfallFileReference> files = [];
		CollectFiles(main, files);
		return new WaterfallEffect(
			configPath,
			Vector3Field(main, "Center"),
			Vector3Field(main, "Extent"),
			Number(main, "Radius"),
			emitters,
			unread)
		{
			Files = files,
			SequenceParticleIds = played.Keys.Order().ToArray(),
		};
	}

	/// <summary>
	/// Every <c>&lt;Config&gt;&lt;ConfigType&gt;FILE</c> in the tree, in document order: a nested document the
	/// object places with its own <c>ORIENTATION_TRANSFORM</c> (e.g. <c>mining_01_middle.cfg</c> places
	/// <c>mining_01_coal_heap_big.cfg</c> at (2.478, 0, 1.566), rotation (0, 0.5563, 0, 0.8310), scale 0.856).
	/// </summary>
	private static void CollectFiles(WaterfallNode node, List<WaterfallFileReference> files)
	{
		foreach (WaterfallNode child in node.Children)
		{
			if (child.Name == "Config" && string.Equals(child.Child("ConfigType")?.Value, "FILE", StringComparison.Ordinal))
			{
				WaterfallNode? orientation = Transform(child, "ORIENTATION_TRANSFORM");
				string? fileName = Text(child, "FileName");
				files.Add(new WaterfallFileReference(
					files.Count,
					fileName == null ? null : NormalizePath(fileName),
					orientation == null ? null : Vector3Field(orientation, "Position"),
					orientation == null ? null : QuaternionField(orientation),
					orientation == null ? null : Number(orientation, "Scale"),
					Flag(child, "AdaptTerrainHeight"),
					Transform(child, "UNEVENTERRAIN_TRANSFORM") != null,
					ParticleGate.Of(child, null)) { Transformers = ParticleGate.TransformersOf(child) });
				continue;
			}
			CollectFiles(child, files);
		}
	}

	/// <summary>
	/// Every <c>PARTICLE</c> config in the tree, in document order. The nodes are nested under
	/// <c>&lt;Particles&gt;</c> in every shipped waterfall config, but nothing in the document shape
	/// guarantees that, so the walk is by <c>ConfigType</c> rather than by that parent's name.
	/// </summary>
	private static void CollectEmitters(WaterfallNode node, IGameDataSource source, string configPath, List<WaterfallEmitter> emitters, Dictionary<int, SortedSet<string>> played)
	{
		foreach (WaterfallNode child in node.Children)
		{
			if (child.Name == "Config" && string.Equals(child.Child("ConfigType")?.Value, "PARTICLE", StringComparison.Ordinal))
			{
				int index = emitters.Count;
				emitters.Add(ReadEmitter(child, source, configPath, index) with
				{
					Gate = ParticleGate.Of(child, played.GetValueOrDefault(index)),
					Transformers = ParticleGate.TransformersOf(child),
					PlayingSequences = played.GetValueOrDefault(index),
				});
			}
			else if (child.Name == "Config" && string.Equals(child.Child("ConfigType")?.Value, "FILE", StringComparison.Ordinal))
			{
				// A nested document is read on its own (CollectFiles); its entries are not this document's.
				continue;
			}
			CollectEmitters(child, source, configPath, emitters, played);
		}
	}

	private static WaterfallEmitter ReadEmitter(WaterfallNode config, IGameDataSource source, string configPath, int index)
	{
		string? fileName = Text(config, "FileName");
		string? particlePath = fileName == null ? null : NormalizePath(fileName);
		WaterfallNode? orientation = Transform(config, "ORIENTATION_TRANSFORM");
		WaterfallNode? dayNight = Transform(config, "DAYNIGHT_TRANSFORM");
		WaterfallParticleSystem? particle = null;
		if (particlePath != null && particlePath.EndsWith(".rdp", StringComparison.OrdinalIgnoreCase))
		{
			try
			{
				particle = WaterfallParticleSystem.Read(source, particlePath);
			}
			catch (FileNotFoundException error)
			{
				throw new FileNotFoundException($"{configPath}: emitter {index} names {particlePath}: {error.Message}", error);
			}
		}
		return new WaterfallEmitter(
			index,
			particlePath,
			particle,
			orientation == null ? null : Vector3Field(orientation, "Position"),
			orientation == null ? null : QuaternionField(orientation),
			orientation == null ? null : Number(orientation, "Scale"),
			dayNight == null ? null : Number(dayNight, "FadeTime"),
			dayNight == null ? null : Integer(dayNight, "TimeSlice"),
			Text(config, "Name"),
			Number(config, "TimeScale"),
			Number(config, "WindImpact"),
			Flag(config, "ReceiveShadows"),
			Flag(config, "SoftParticlesEnabled"),
			Flag(config, "EarlyPass"),
			Flag(config, "IsEmitterBound"),
			Flag(config, "UseDepthBias"),
			// particle.fx:218: UseVeryHighDepthBias raises the world-space bias from 1 to 18 units.
			Flag(config, "UseVeryHighDepthBias"),
			Flag(config, "AdaptTerrainHeight"),
			Flag(config, "DelayFadeOut"),
			Flag(config, "AlwaysVisible"),
			Flag(config, "DarkenAtNight"),
			Vector3Field(config, "Color"),
			Number(config, "Alpha"),
			Text(config, "TextureAtlas")) { UnreadFields = UnreadEmitterFields(config) };
	}

	/// <summary>The <c>PARTICLE</c> config keys <see cref="ReadEmitter"/> reads.</summary>
	private static readonly HashSet<string> EmitterFields = new(StringComparer.Ordinal)
	{
		"ConfigType", "Transformer", "Name", "FileName", "TimeScale", "WindImpact", "ReceiveShadows",
		"SoftParticlesEnabled", "EarlyPass", "IsEmitterBound", "UseDepthBias", "UseVeryHighDepthBias",
		"AdaptTerrainHeight", "DelayFadeOut", "AlwaysVisible", "DarkenAtNight", "Color", "Alpha", "TextureAtlas",
	};

	/// <summary>The transformer configs <see cref="ReadEmitter"/> reads, with the keys it reads from each.</summary>
	private static readonly Dictionary<string, HashSet<string>> TransformerFields = new(StringComparer.Ordinal)
	{
		["ORIENTATION_TRANSFORM"] = new(StringComparer.Ordinal)
		{
			"ConfigType", "Position.x", "Position.y", "Position.z", "Rotation.x", "Rotation.y", "Rotation.z", "Rotation.w", "Scale",
		},
		["DAYNIGHT_TRANSFORM"] = new(StringComparer.Ordinal) { "ConfigType", "FadeTime", "TimeSlice" },
	};

	/// <summary>
	/// Every key of one <c>PARTICLE</c> config the reader does not interpret, named by its path below the
	/// config (<c>Transformer/ORIENTATION_TRANSFORM/Conditions</c>): an unknown emitter key, a transformer
	/// key outside <see cref="TransformerFields"/>, a transformer of another <c>ConfigType</c>, or a second
	/// transformer of a type already read (<see cref="Transform"/> takes the first).
	/// </summary>
	private static IReadOnlyList<WaterfallField> UnreadEmitterFields(WaterfallNode config)
	{
		List<WaterfallField> unread = [];
		foreach (WaterfallNode child in config.Children)
		{
			if (!EmitterFields.Contains(child.Name))
			{
				unread.Add(WaterfallField.Of(child));
			}
		}
		HashSet<string> seen = new(StringComparer.Ordinal);
		foreach (WaterfallNode transform in config.Child("Transformer")?.Children ?? [])
		{
			string? type = transform.Name == "Config" ? transform.Child("ConfigType")?.Value : null;
			if (type == null || !TransformerFields.TryGetValue(type, out HashSet<string>? read) || !seen.Add(type))
			{
				unread.Add(WaterfallField.Of(transform) with { Name = "Transformer/" + (type ?? transform.Name) });
				continue;
			}
			foreach (WaterfallNode field in transform.Children.Where(field => !read.Contains(field.Name)))
			{
				unread.Add(WaterfallField.Of(field) with { Name = $"Transformer/{type}/{field.Name}" });
			}
		}
		return unread;
	}

	internal static WaterfallNode? Transform(WaterfallNode config, string configType) =>
		config.Child("Transformer")?.Children.FirstOrDefault(child =>
			child.Name == "Config" && string.Equals(child.Child("ConfigType")?.Value, configType, StringComparison.Ordinal));

	internal static string? Text(WaterfallNode node, string name) =>
		node.Child(name) is { Value.Length: > 0 } child ? child.Value : null;

	internal static float? Number(WaterfallNode node, string name)
	{
		string? text = Text(node, name);
		return text != null && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : null;
	}

	internal static int? Integer(WaterfallNode node, string name)
	{
		string? text = Text(node, name);
		return text != null && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : null;
	}

	/// <summary>A shipped flag is <c>0</c>/<c>1</c>; an absent one stays null rather than defaulting.</summary>
	internal static bool? Flag(WaterfallNode node, string name) => Integer(node, name) is { } value ? value != 0 : null;

	/// <summary>
	/// A three-component group, read in both shipped spellings: the waterfall configs write
	/// <c>&lt;Center.x&gt;</c> as one leaf name, the particle documents write
	/// <c>&lt;Center&gt;&lt;x&gt;</c>. Absent stays null.
	/// </summary>
	internal static Vector3? Vector3Field(WaterfallNode node, string name)
	{
		float? x = Number(node, name + ".x");
		float? y = Number(node, name + ".y");
		float? z = Number(node, name + ".z");
		if (x != null && y != null && z != null)
		{
			return new Vector3(x.Value, y.Value, z.Value);
		}
		if (node.Child(name) is not { } group)
		{
			return null;
		}
		x = Number(group, "x");
		y = Number(group, "y");
		z = Number(group, "z");
		return x != null && y != null && z != null ? new Vector3(x.Value, y.Value, z.Value) : null;
	}

	private static Quaternion? QuaternionField(WaterfallNode node)
	{
		float? x = Number(node, "Rotation.x");
		float? y = Number(node, "Rotation.y");
		float? z = Number(node, "Rotation.z");
		float? w = Number(node, "Rotation.w");
		return x != null && y != null && z != null && w != null ? new Quaternion(x.Value, y.Value, z.Value, w.Value) : null;
	}

	/// <summary>The documents spell paths with backslashes; the index's paths use forward slashes.</summary>
	internal static string NormalizePath(string path) => path.Trim().Replace('\\', '/');
}

/// <summary>
/// One <c>PARTICLE</c> entry of a waterfall config: the <c>.rdp</c> it plays, its local transform
/// inside the effect, and the per-emitter parameters the config ships. Every value is the shipped
/// text; an absent key is null, never a default.
/// </summary>
/// <param name="Index">Position in the config's document order, so two emitters are distinguishable.</param>
/// <param name="ParticlePath">The <c>FileName</c> with forward slashes, or null when the entry names none.</param>
/// <param name="Particle">The decoded document, or null when the entry names something that is not a <c>.rdp</c>.</param>
/// <param name="Offset">The <c>ORIENTATION_TRANSFORM</c>'s <c>Position.x/y/z</c>, or null when the entry ships no transform.</param>
/// <param name="Rotation">The same transform's <c>Rotation.x/y/z/w</c> quaternion, or null.</param>
/// <param name="TransformScale">The same transform's scalar <c>Scale</c>, or null.</param>
/// <param name="DayNightFadeTime">The <c>DAYNIGHT_TRANSFORM</c>'s <c>FadeTime</c>, or null.</param>
/// <param name="DayNightTimeSlice">The same transform's <c>TimeSlice</c>, or null.</param>
/// <param name="TimeScale">The entry's <c>TimeScale</c>: how fast the baked track is replayed (the
/// engine multiplies the effect clock by it, by name; no engine function was traced for it).</param>
public sealed record WaterfallEmitter(
	int Index,
	string? ParticlePath,
	WaterfallParticleSystem? Particle,
	Vector3? Offset,
	Quaternion? Rotation,
	float? TransformScale,
	float? DayNightFadeTime,
	int? DayNightTimeSlice,
	string? Name,
	float? TimeScale,
	float? WindImpact,
	bool? ReceiveShadows,
	bool? SoftParticles,
	bool? EarlyPass,
	bool? IsEmitterBound,
	bool? UseDepthBias,
	bool? UseVeryHighDepthBias,
	bool? AdaptTerrainHeight,
	bool? DelayFadeOut,
	bool? AlwaysVisible,
	bool? DarkenAtNight,
	Vector3? Color,
	float? Alpha,
	string? TextureAtlas)
{
	/// <summary>The keys of this <c>PARTICLE</c> config the reader does not interpret, with their offsets.</summary>
	public IReadOnlyList<WaterfallField> UnreadFields { get; init; } = [];

	/// <summary>
	/// <see cref="ParticleGate.Of"/>: null when nothing in the entry holds it back on a placed object, else why it
	/// does not play there (a sequence plays it, or a state-dependent transformer gates it).
	/// </summary>
	public string? Gate { get; init; }

	/// <summary>The entry's transformers, for <see cref="ParticleGate.Of(IEnumerable{ParticleGate.Transformer}, IReadOnlyCollection{string}, bool, ParticleGate.ObjectState)"/> per placed object.</summary>
	public IReadOnlyList<ParticleGate.Transformer> Transformers { get; init; } = [];

	/// <summary>The SEQUENCE ids whose track elements play this entry, or null.</summary>
	public IReadOnlyCollection<string>? PlayingSequences { get; init; }
}

/// <summary>
/// One <c>FILE</c> entry of a <c>.cfg</c>: a nested document placed by the object with its own
/// <c>ORIENTATION_TRANSFORM</c>. Absent transform keys stay null, never a default.
/// </summary>
public sealed record WaterfallFileReference(
	int Index,
	string? Path,
	Vector3? Offset,
	Quaternion? Rotation,
	float? Scale,
	bool? AdaptTerrainHeight,
	bool UnevenTerrain,
	string? Gate)
{
	/// <summary>The FILE entry's transformers, for the per-placement gate.</summary>
	public IReadOnlyList<ParticleGate.Transformer> Transformers { get; init; } = [];
}

/// <summary>
/// One <c>.rdp</c> particle document, decoded to its streams.
///
/// <para><b>The document is a baked animation, not an emitter description.</b> It loops over
/// <see cref="FrameCount"/> frames of <see cref="FrameTime"/> each; every <see cref="Particles">particle</see>
/// is alive from <see cref="WaterfallParticle.StartFrame"/> to <see cref="WaterfallParticle.EndFrame"/>
/// (inclusive, wrapping at <see cref="FrameCount"/>) and carries one sample per frame of its life in
/// each of the four <c>T_</c> streams. There is no velocity, gravity, spawn-rate or emitter-shape
/// field: those are all consequences of the stored per-frame track, and
/// <see cref="WaterfallEffectAudit"/> derives them from it.</para>
///
/// <para><b>Stream strides, measured (file length = count × stride in all 20 shipped waterfall
/// documents).</b> <c>P_Starts</c>/<c>P_Ends</c> 2 bytes per particle, <c>P_Materials</c> 1,
/// <c>T_Positions</c> 6 (3 × <c>int16</c>), <c>T_Rotations</c> 3, <c>T_Scales</c> 3,
/// <c>T_Colors</c> 4 (RGBA8), <c>T_Occlusion</c> 4. <c>TotalTickCount</c> is the sum of the
/// particles' lifetimes, which is what proves each stream is a concatenation of per-particle tracks.</para>
/// </summary>
public sealed record WaterfallParticleSystem(
	string Path,
	int ByteCount,
	int FrameCount,
	float FrameTime,
	bool Looped,
	int ParticleCount,
	int TotalTickCount,
	bool SelfOcclusion,
	bool Lighting,
	bool DoSort,
	bool Invincible,
	float MaxScale,
	Vector3 Center,
	Vector3 Extent,
	string? TexturePath,
	IReadOnlyList<WaterfallMaterial> Materials,
	IReadOnlyList<WaterfallParticle> Particles,
	IReadOnlyList<WaterfallField> UnreadFields)
{
	/// <summary><c>T_Positions</c> bytes per sample: three <c>int16</c>.</summary>
	internal const int PositionStride = 6;

	/// <summary><c>T_Rotations</c> bytes per sample: three bytes, meaning UNKNOWN (kept raw).</summary>
	internal const int RotationStride = 3;

	/// <summary><c>T_Scales</c> bytes per sample: three bytes, one per axis.</summary>
	internal const int ScaleStride = 3;

	/// <summary><c>T_Colors</c> bytes per sample: RGBA8.</summary>
	internal const int ColorStride = 4;

	/// <summary><c>T_Occlusion</c> bytes per sample: four bytes; only some files ship it.</summary>
	internal const int OcclusionStride = 4;

	/// <summary>
	/// The divisor that turns a stored <c>int16</c> position back into the box's normalised
	/// coordinate: <c>world = Center + raw / 32767 * Extent</c>. 32767 is <c>int16.MaxValue</c>, and
	/// the shipped arrays use the whole range — in every one of the 20 waterfall documents the decoded
	/// positions reproduce <c>Center ± Extent</c> exactly (measured max |raw| = 32767, and the span of
	/// x on <c>waterfall_bottom_flow.rdp</c> is 2 × 2.541557 = the shipped <c>Extent.x</c>).
	/// </summary>
	internal const float PositionDivisor = 32767f;

	/// <summary><c>FrameTime</c> per tick in seconds, assuming the shipped value is milliseconds (INFERRED: 33.333332 ≈ 1000/30, 17.916666 ≈ 1000/55.8, and nothing else makes a 49–114 frame loop a plausible effect length).</summary>
	public float TickSeconds => FrameTime / 1000f;

	/// <summary>One loop of the effect, in seconds, under the same millisecond reading of <see cref="FrameTime"/>.</summary>
	public float LoopSeconds => FrameCount * TickSeconds;

	/// <summary>Reads one <c>.rdp</c> out of the game source.</summary>
	public static WaterfallParticleSystem Read(IGameDataSource source, string path)
	{
		if (!source.TryFind(path, out _))
		{
			throw new FileNotFoundException($"the game source has no {path}", path);
		}
		return Parse(source.Read(path), path);
	}

	/// <summary>Decodes one <c>.rdp</c> document. Every length is checked against the declared counts.</summary>
	/// <exception cref="WaterfallFormatException">A required field is missing or a stream's length disagrees with its count.</exception>
	public static WaterfallParticleSystem Parse(byte[] bytes, string path)
	{
		WaterfallDocument document = WaterfallDocument.Parse(bytes, path);
		// A .rdp is a flat list of top-level elements (FrameCount, FrameTime, …); a document that wraps
		// them in one container element is read from that container instead.
		WaterfallNode root = document.Root.Children is [WaterfallNode only] && only.Children.Count > 0
			? only
			: document.Root;
		if (root.Children.Count == 0)
		{
			throw new WaterfallFormatException($"{path}: the document has no element");
		}

		int frameCount = Require(root, "FrameCount", path);
		float frameTime = WaterfallEffect.Number(root, "FrameTime") ?? throw new WaterfallFormatException($"{path}: <FrameTime> is missing or not a number");
		int particleCount = Require(root, "ParticleCount", path);
		int totalTicks = Require(root, "TotalTickCount", path);
		Vector3 center = WaterfallEffect.Vector3Field(root, "Center") ?? throw new WaterfallFormatException($"{path}: <Center> is missing");
		Vector3 extent = WaterfallEffect.Vector3Field(root, "Extents") ?? throw new WaterfallFormatException($"{path}: <Extents> is missing");
		if (frameCount <= 0 || particleCount <= 0)
		{
			throw new WaterfallFormatException($"{path}: FrameCount {frameCount} and ParticleCount {particleCount} must be positive");
		}

		ushort[] starts = UInt16s(root, "P_Starts", particleCount, path);
		ushort[] ends = UInt16s(root, "P_Ends", particleCount, path);
		byte[] materials = Blob(root, "P_Materials", particleCount, path);
		short[] positions = Int16s(root, "T_Positions", totalTicks * PositionStride / 2, path);
		byte[] rotations = Blob(root, "T_Rotations", totalTicks * RotationStride, path);
		byte[] scales = Blob(root, "T_Scales", totalTicks * ScaleStride, path);
		byte[] colors = Blob(root, "T_Colors", totalTicks * ColorStride, path);
		WaterfallNode? occlusionNode = root.Child("T_Occlusion");
		byte[]? occlusion = occlusionNode == null ? null : Blob(root, "T_Occlusion", totalTicks * OcclusionStride, path);

		// The lifetimes must add up to the tick count: that identity is the proof that the T_ streams
		// are per-particle tracks concatenated in particle order, and it is checked rather than assumed.
		long lifetimeSum = 0;
		for (int i = 0; i < particleCount; i++)
		{
			if (starts[i] >= frameCount || ends[i] >= frameCount)
			{
				throw new WaterfallFormatException($"{path}: particle {i} spans frames {starts[i]}..{ends[i]}, outside the {frameCount}-frame loop");
			}
			lifetimeSum += Lifetime(starts[i], ends[i], frameCount);
		}
		if (lifetimeSum != totalTicks)
		{
			throw new WaterfallFormatException(
				$"{path}: the {particleCount} particle lifetimes add up to {lifetimeSum} ticks but TotalTickCount is {totalTicks}");
		}

		List<WaterfallMaterial> materialList = new();
		List<WaterfallField> unread = new();
		foreach (WaterfallNode materialNode in root.Child("Materials")?.Children ?? [])
		{
			if (materialNode.Name == "Material")
			{
				materialList.Add(WaterfallMaterial.Read(materialNode));
			}
			else
			{
				// A child of <Materials> that is not a <Material> is kept, not skipped.
				unread.Add(WaterfallField.Of(materialNode) with { Name = "Materials/" + materialNode.Name });
			}
		}
		if (materialList.Count == 0)
		{
			throw new WaterfallFormatException($"{path}: <Materials> carries no <Material>");
		}
		foreach (byte index in materials)
		{
			if (index >= materialList.Count)
			{
				throw new WaterfallFormatException($"{path}: P_Materials contains index {index} but only {materialList.Count} material(s) are declared");
			}
		}

		List<WaterfallParticle> particles = new(particleCount);
		int tick = 0;
		for (int i = 0; i < particleCount; i++)
		{
			int lifetime = Lifetime(starts[i], ends[i], frameCount);
			Vector3[] track = new Vector3[lifetime];
			Vector3[] trackScale = new Vector3[lifetime];
			byte[] trackRotation = new byte[lifetime * RotationStride];
			Vector4[] trackColor = new Vector4[lifetime];
			for (int k = 0; k < lifetime; k++)
			{
				int at = tick + k;
				Vector3 raw = new(
					positions[at * 3] / PositionDivisor,
					positions[at * 3 + 1] / PositionDivisor,
					positions[at * 3 + 2] / PositionDivisor);
				if (MathF.Abs(raw.X) > 1f + 1e-4f || MathF.Abs(raw.Y) > 1f + 1e-4f || MathF.Abs(raw.Z) > 1f + 1e-4f)
				{
					// A value outside the box means the /32767 + Center/Extent mapping is wrong for this
					// file; refuse it rather than draw a particle somewhere plausible.
					throw new WaterfallFormatException(
						$"{path}: particle {i} tick {k} has raw position {positions[at * 3]},{positions[at * 3 + 1]},{positions[at * 3 + 2]}, which is outside the ±Extent box the /{PositionDivisor:0} mapping assumes");
				}
				track[k] = center + raw * extent;
				trackScale[k] = new Vector3(
					scales[at * ScaleStride] / 255f,
					scales[at * ScaleStride + 1] / 255f,
					scales[at * ScaleStride + 2] / 255f);
				Array.Copy(rotations, at * RotationStride, trackRotation, k * RotationStride, RotationStride);
				// sub_141edc110 (0x141edc238..0x141edc2a7) reads each tick as one little-endian uint32 ARGB:
				// R = byte 2, G = byte 1, B = byte 0, A = byte 3 (PROVEN, waterfall audit item 1). The viewer read R from byte 0.
				trackColor[k] = new Vector4(
					colors[at * ColorStride + 2] / 255f,
					colors[at * ColorStride + 1] / 255f,
					colors[at * ColorStride] / 255f,
					colors[at * ColorStride + 3] / 255f);
			}
			particles.Add(new WaterfallParticle(i, starts[i], ends[i], materials[i], track, trackScale, trackRotation, trackColor));
			tick += lifetime;
		}

		foreach (WaterfallNode child in root.Children)
		{
			if (child.Name is "FrameCount" or "FrameTime" or "Looped" or "ParticleCount" or "SelfOcclusion"
				or "Lighting" or "DoSort" or "Invincible" or "MaxScale" or "Center" or "Extents" or "TexturePath"
				or "Materials" or "P_Starts" or "P_Ends" or "P_Materials" or "TotalTickCount" or "T_Positions"
				or "T_Rotations" or "T_Scales" or "T_Colors" or "T_Occlusion" or "MaxSH")
			{
				continue;
			}
			unread.Add(WaterfallField.Of(child));
		}

		return new WaterfallParticleSystem(
			path,
			bytes.Length,
			frameCount,
			frameTime,
			WaterfallEffect.Flag(root, "Looped") ?? false,
			particleCount,
			totalTicks,
			WaterfallEffect.Flag(root, "SelfOcclusion") ?? false,
			WaterfallEffect.Flag(root, "Lighting") ?? false,
			WaterfallEffect.Flag(root, "DoSort") ?? false,
			WaterfallEffect.Flag(root, "Invincible") ?? false,
			WaterfallEffect.Number(root, "MaxScale") ?? throw new WaterfallFormatException($"{path}: <MaxScale> is missing"),
			center,
			extent,
			WaterfallEffect.Text(root, "TexturePath") is { } texture ? WaterfallEffect.NormalizePath(texture) : null,
			materialList,
			particles,
			unread) { OcclusionBytes = occlusion?.Length ?? 0, MaxSH = ReadMaxSH(root.Child("MaxSH")) };
	}

	/// <summary>
	/// <c>&lt;MaxSH&gt;</c> (w, x, y, z as written; 35 of 307 shipped .rdp, all with Lighting 1 and SelfOcclusion 1), null when
	/// absent. The exe reads it into the particle system +0x44 (Read_Extents_FrameTime_MaxScale 0x141edac80 via sub_141cef030,
	/// zeroed first) and the binary form copies header +0x10 there. Nothing consumes it: the only "MaxSH" string reference is
	/// that loader, no particle code loads the system's +0x44, and the shipped GetSelfOcclusion (functions_particle.fxh:312)
	/// computes occlusion from the effect centre, extents and light direction without any baked SH data. Kept for parity only.
	/// </summary>
	public System.Numerics.Vector4? MaxSH { get; init; }

	private static System.Numerics.Vector4? ReadMaxSH(WaterfallNode? node) =>
		node == null ? null : new System.Numerics.Vector4(
			WaterfallEffect.Number(node, "x") ?? 0f, WaterfallEffect.Number(node, "y") ?? 0f,
			WaterfallEffect.Number(node, "z") ?? 0f, WaterfallEffect.Number(node, "w") ?? 0f);

	/// <summary>Bytes of the optional <c>T_Occlusion</c> stream (0 when the document ships none).</summary>
	public int OcclusionBytes { get; init; }

	/// <summary>Samples of the optional <c>T_Occlusion</c> stream; the meaning of its four bytes is UNKNOWN.</summary>
	public int OcclusionSamples => OcclusionBytes / OcclusionStride;

	/// <summary>
	/// Frames a particle is alive: <c>((end - start) mod FrameCount) + 1</c>. Both endpoints are frame
	/// indices in the same <see cref="FrameCount"/>-frame loop and the span wraps, which is why an
	/// emitter that spawns late in the loop reports an <c>EndFrame</c> below its <c>StartFrame</c>
	/// (<c>waterfall_falling_white_new.rdp</c>: 65 → 56 is 58 frames).
	/// </summary>
	public static int Lifetime(int startFrame, int endFrame, int frameCount) =>
		((endFrame - startFrame + frameCount) % frameCount) + 1;

	private static int Require(WaterfallNode node, string name, string path) =>
		WaterfallEffect.Integer(node, name) ?? throw new WaterfallFormatException($"{path}: <{name}> is missing or not an integer");

	private static ushort[] UInt16s(WaterfallNode node, string name, int count, string path)
	{
		byte[] blob = Blob(node, name, count * 2, path);
		ushort[] values = new ushort[count];
		for (int i = 0; i < count; i++)
		{
			values[i] = BinaryPrimitives.ReadUInt16LittleEndian(blob.AsSpan(i * 2, 2));
		}
		return values;
	}

	private static short[] Int16s(WaterfallNode node, string name, int count, string path)
	{
		byte[] blob = Blob(node, name, count * 2, path);
		short[] values = new short[count];
		for (int i = 0; i < count; i++)
		{
			values[i] = BinaryPrimitives.ReadInt16LittleEndian(blob.AsSpan(i * 2, 2));
		}
		return values;
	}

	private static byte[] Blob(WaterfallNode node, string name, int expected, string path)
	{
		WaterfallNode element = node.Child(name)
			?? throw new WaterfallFormatException($"{path}: <{name}> is missing");
		byte[] blob = element.Blob
			?? throw new WaterfallFormatException($"{path}: <{name}> at byte {element.Offset} carries no CDATA payload");
		if (blob.Length != expected)
		{
			int stride = Stride(name);
			throw new WaterfallFormatException(
				$"{path}: <{name}> at byte {element.Offset} is {blob.Length} bytes; {expected} was measured for the declared count (stride {stride})");
		}
		return blob;
	}

	/// <summary>The bytes per sample each stream was measured at, for the length error.</summary>
	private static int Stride(string stream) => stream switch
	{
		"P_Starts" or "P_Ends" => 2,
		"P_Materials" => 1,
		"T_Positions" => PositionStride,
		"T_Rotations" => RotationStride,
		"T_Scales" => ScaleStride,
		"T_Occlusion" => OcclusionStride,
		_ => ColorStride,
	};
}

/// <summary>
/// One particle of a <c>.rdp</c>: its lifetime inside the loop and its per-frame track.
/// </summary>
/// <param name="Index">Particle ordinal in the document; the track also occupies that position in the streams.</param>
/// <param name="StartFrame">The frame inside the loop the particle appears on.</param>
/// <param name="EndFrame">The last frame it is alive on; below <paramref name="StartFrame"/> when the lifetime wraps the loop.</param>
/// <param name="Material">Index into <see cref="WaterfallParticleSystem.Materials"/> (<c>P_Materials</c>).</param>
/// <param name="Positions">Per-frame world position in the object's space, <c>Center + raw/32767 × Extent</c>.</param>
/// <param name="Scales">Per-frame size, three axes normalised to 0…1 (<c>byte / 255</c>). Whether the renderer multiplies by <see cref="WaterfallParticleSystem.MaxScale"/> is UNKNOWN.</param>
/// <param name="Rotations">
/// The raw <c>T_Rotations</c> bytes, three per frame. The stream exists and is per-frame smooth, but
/// which rotation (and in what encoding) the three bytes carry is UNKNOWN, so they are kept verbatim
/// rather than guessed into an angle.
/// </param>
/// <param name="Colors">Per-frame RGBA, normalised to 0…1. The RGB is constant per particle in every shipped waterfall document; the alpha is the fade.</param>
public sealed record WaterfallParticle(
	int Index,
	int StartFrame,
	int EndFrame,
	int Material,
	IReadOnlyList<Vector3> Positions,
	IReadOnlyList<Vector3> Scales,
	IReadOnlyList<byte> Rotations,
	IReadOnlyList<Vector4> Colors)
{
	/// <summary>Frames the particle is alive (one sample each).</summary>
	public int LifetimeFrames => Positions.Count;

	/// <summary>The position it appears at: the emitter's spawn point for this particle.</summary>
	public Vector3 SpawnPosition => Positions[0];

	/// <summary>The position it disappears at.</summary>
	public Vector3 FinalPosition => Positions[^1];

	/// <summary>The three stored rotation bytes of one frame.</summary>
	public (byte X, byte Y, byte Z) Rotation(int frame)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(frame);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(frame, LifetimeFrames);
		return (Rotations[frame * 3], Rotations[frame * 3 + 1], Rotations[frame * 3 + 2]);
	}

	/// <summary>
	/// One frame's velocity in units per second, as the first difference of the stored positions
	/// (DERIVED — the document stores no velocity). <paramref name="tickSeconds"/> is
	/// <see cref="WaterfallParticleSystem.TickSeconds"/>.
	/// </summary>
	public Vector3 Velocity(int frame, float tickSeconds)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(frame);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(frame, LifetimeFrames - 1);
		return (Positions[frame + 1] - Positions[frame]) / tickSeconds;
	}
}

/// <summary>
/// One <c>MATERIAL</c> of a <c>.rdp</c>. The keys are the shipped names; the fields the viewer's
/// material path does not consume stay here as read values instead of being dropped.
/// </summary>
/// <param name="ViewAligned">1 when the sprite faces the camera in the shipped documents (17 of the 20 waterfall documents).</param>
/// <param name="LineType">The stored line type; what the renderer does with it is UNKNOWN.</param>
/// <param name="UvCrop">
/// The shipped <c>cropUVWH</c> group in document order (<c>w</c>, <c>x</c>, <c>y</c>, <c>z</c>). The
/// order is the document's; which member is the atlas cell's origin and which its size is not
/// established, so the record keeps the four numbers under the document's own names.
/// </param>
/// <param name="MovieFps">The shipped <c>MovieFPS</c> (0 in every waterfall document that carries it).</param>
/// <param name="MovieTexturePath">The shipped <c>MovieTexPath</c>: the authored animated texture, not a shipped <c>.dds</c>.</param>
public sealed record WaterfallMaterial(
	bool? ViewAligned,
	int? Order,
	int? ColorBoost,
	int? Refractive,
	int? WaveParticle,
	int? LineType,
	float? LineLength,
	int? LineTiling,
	WaterfallUvCrop? UvCrop,
	int? Additive,
	float? MovieFps,
	string? MovieTexturePath)
{
	internal static WaterfallMaterial Read(WaterfallNode node)
	{
		WaterfallNode? crop = node.Child("cropUVWH");
		WaterfallUvCrop? uv = null;
		if (crop != null
			&& WaterfallEffect.Number(crop, "w") is { } w
			&& WaterfallEffect.Number(crop, "x") is { } x
			&& WaterfallEffect.Number(crop, "y") is { } y
			&& WaterfallEffect.Number(crop, "z") is { } z)
		{
			uv = new WaterfallUvCrop(w, x, y, z);
		}
		return new WaterfallMaterial(
			WaterfallEffect.Flag(node, "ViewAligned"),
			WaterfallEffect.Integer(node, "Order"),
			WaterfallEffect.Integer(node, "ColorBoost"),
			WaterfallEffect.Integer(node, "Refractive"),
			WaterfallEffect.Integer(node, "WaveParticle"),
			WaterfallEffect.Integer(node, "LineType"),
			WaterfallEffect.Number(node, "LineLength"),
			WaterfallEffect.Integer(node, "LineTiling"),
			uv,
			WaterfallEffect.Integer(node, "Additive"),
			WaterfallEffect.Number(node, "MovieFPS"),
			WaterfallEffect.Text(node, "MovieTexPath") is { } movie ? WaterfallEffect.NormalizePath(movie) : null)
		{
			UnreadFields = node.Children.Where(child => !Fields.Contains(child.Name)).Select(WaterfallField.Of).ToList(),
		};
	}

	/// <summary>The <c>Material</c> keys <see cref="Read"/> interprets.</summary>
	private static readonly HashSet<string> Fields = new(StringComparer.Ordinal)
	{
		"ViewAligned", "Order", "ColorBoost", "Refractive", "WaveParticle", "LineType", "LineLength", "LineTiling",
		"cropUVWH", "Additive", "MovieFPS", "MovieTexPath",
	};

	/// <summary>The keys of this <c>Material</c> the reader does not interpret, with their offsets.</summary>
	public IReadOnlyList<WaterfallField> UnreadFields { get; init; } = [];
}

/// <summary>One atlas-crop group, in the document's own member order.</summary>
public readonly record struct WaterfallUvCrop(float W, float X, float Y, float Z);

/// <summary>
/// A field of a waterfall document this reader does not interpret, kept with the byte offset it was
/// read from (the standards' "preserve unknowns" rule: nothing is silently dropped).
/// </summary>
/// <param name="Name">The element name.</param>
/// <param name="Offset">Byte offset of the element's <c>&lt;</c> in the document.</param>
/// <param name="Length">Byte length of the payload (text length, or the CDATA byte count).</param>
/// <param name="Value">The leaf text, or null when the element carries a binary payload or children.</param>
/// <param name="HasPayload">True when the element carried a <c>CDATA[</c> payload.</param>
public sealed record WaterfallField(string Name, int Offset, int Length, string? Value, bool HasPayload)
{
	internal static WaterfallField Of(WaterfallNode node)
	{
		if (node.Blob != null)
		{
			return new WaterfallField(node.Name, node.Offset, node.Blob.Length, null, true);
		}
		// A container (Sequences, MaxSH) is preserved as its leaves' "name=value" text, so nothing the
		// document carried is dropped just because this reader does not model it.
		string? text = node.Value ?? Flatten(node);
		return new WaterfallField(node.Name, node.Offset, text?.Length ?? 0, text, false);
	}

	private static string? Flatten(WaterfallNode node)
	{
		List<string> pairs = new();
		Collect(node, pairs);
		return pairs.Count == 0 ? null : string.Join(' ', pairs);
	}

	private static void Collect(WaterfallNode node, List<string> pairs)
	{
		foreach (WaterfallNode child in node.Children)
		{
			if (child.Blob != null)
			{
				pairs.Add($"{child.Name}=CDATA[{child.Blob.Length}B]");
			}
			else if (child.Value != null)
			{
				pairs.Add($"{child.Name}={child.Value}");
			}
			else
			{
				Collect(child, pairs);
			}
		}
	}
}

/// <summary>A waterfall document that does not have the shipped shape; the message names the file, the element and the offset.</summary>
public sealed class WaterfallFormatException : Exception
{
	public WaterfallFormatException(string message) : base(message)
	{
	}
}

/// <summary>One element of a waterfall document, with the byte offset it started at.</summary>
public sealed class WaterfallNode
{
	internal WaterfallNode(string name, int offset)
	{
		Name = name;
		Offset = offset;
	}

	public string Name { get; }

	/// <summary>Byte offset of the element's <c>&lt;</c>.</summary>
	public int Offset { get; }

	/// <summary>Leaf text, or null when the element has children or a binary payload.</summary>
	public string? Value { get; internal set; }

	/// <summary>The <c>CDATA[</c> payload, or null.</summary>
	public byte[]? Blob { get; internal set; }

	public List<WaterfallNode> Children { get; } = new();

	public WaterfallNode? Child(string name) => Children.FirstOrDefault(child => child.Name == name);
}

/// <summary>
/// The engine's pseudo-XML, read from bytes because a <c>.rdp</c> interleaves text with binary
/// payloads: <c>&lt;Name&gt;</c> opens, <c>&lt;/&gt;</c> closes the innermost open element,
/// <c>&lt;/Name&gt;</c> closes back to that element, and a leaf is either text up to the next
/// <c>&lt;</c> or <c>CDATA[</c> + little-endian <c>uint32</c> count + payload + <c>]</c>.
///
/// <para>This is the same grammar <see cref="PropSetDocument"/> implements for text documents
/// (<c>&lt;Name&gt;value&lt;/&gt;</c> over string tokens); it is re-implemented here rather than
/// reused because the input is a byte span that carries raw binary between the tags, and the byte
/// offset of each element is part of the result.</para>
/// </summary>
internal sealed class WaterfallDocument
{
	private static readonly byte[] PayloadMarker = "CDATA["u8.ToArray();

	private WaterfallDocument(WaterfallNode root)
	{
		Root = root;
	}

	public WaterfallNode Root { get; }

	public static WaterfallDocument Parse(byte[] bytes, string path)
	{
		WaterfallNode root = new("#document", 0);
		Stack<WaterfallNode> open = new();
		open.Push(root);
		int i = 0;
		while (i < bytes.Length)
		{
			int lt = Array.IndexOf(bytes, (byte)'<', i);
			if (lt < 0)
			{
				break;
			}
			int gt = Array.IndexOf(bytes, (byte)'>', lt + 1);
			if (gt < 0)
			{
				throw new WaterfallFormatException($"{path}: the element starting at byte {lt} is not closed by '>'");
			}
			string tag = Encoding.UTF8.GetString(bytes, lt + 1, gt - lt - 1);
			i = gt + 1;
			if (tag.StartsWith('/'))
			{
				if (open.Count == 1)
				{
					throw new WaterfallFormatException($"{path}: a closing element at byte {lt} has nothing open");
				}
				if (tag.Length == 1)
				{
					open.Pop();
					continue;
				}
				string name = tag[1..].Trim();
				while (open.Count > 1 && open.Peek().Name != name)
				{
					open.Pop();
				}
				if (open.Count == 1)
				{
					throw new WaterfallFormatException($"{path}: the closing element at byte {lt} names '{name}', which is not open");
				}
				open.Pop();
				continue;
			}
			WaterfallNode node = new(tag, lt);
			open.Peek().Children.Add(node);
			open.Push(node);
			if (bytes.AsSpan(i).StartsWith(PayloadMarker))
			{
				if (i + 10 > bytes.Length)
				{
					throw new WaterfallFormatException($"{path}: the CDATA header at byte {i} is truncated");
				}
				uint count = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(i + PayloadMarker.Length, 4));
				long start = i + PayloadMarker.Length + 4;
				long end = start + count;
				if (end + 1 > bytes.Length)
				{
					throw new WaterfallFormatException($"{path}: the CDATA payload at byte {i} declares {count} bytes but only {bytes.Length - start} remain");
				}
				if (bytes[end] != (byte)']')
				{
					throw new WaterfallFormatException($"{path}: the CDATA payload at byte {i} is not followed by ']' (byte {end} is 0x{bytes[end]:x2}), so its declared length is wrong");
				}
				node.Blob = bytes[(int)start..(int)end];
				i = (int)end + 1;
				continue;
			}
			int next = Array.IndexOf(bytes, (byte)'<', i);
			if (next < 0)
			{
				next = bytes.Length;
			}
			string value = Encoding.UTF8.GetString(bytes, i, next - i).Trim();
			if (value.Length > 0)
			{
				node.Value = value;
			}
			i = next;
		}
		return new WaterfallDocument(root);
	}
}
