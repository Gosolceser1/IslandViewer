namespace IslandEditor.Viewer.EngineConfig;

/// <summary>How the engine reads one field: the reader function its serializer calls for that tag.</summary>
public enum EngineFieldKind
{
	/// <summary><c>0x140077b40</c>, std::string.</summary>
	String,
	/// <summary><c>0x140077c70</c>, a file name.</summary>
	FileName,
	/// <summary><c>0x1400903e0</c>, 4-byte integer.</summary>
	Int,
	/// <summary><c>0x140090960</c>, float.</summary>
	Float,
	/// <summary><c>0x140077d90</c>, bool.</summary>
	Bool,
	/// <summary>A reader whose value format is not traced (<c>0x141c24310</c>, <c>0x141c240f0</c>, a nested element); kept as text.</summary>
	Raw,
}

/// <summary>One field a ConfigType's serializer reads, with the call site that proves it.</summary>
public readonly record struct EngineField(string Tag, EngineFieldKind Kind, string Evidence);

/// <summary>One ConfigType: its index in the engine table, its serializer and the fields it reads.</summary>
/// <param name="Proven">True when the serializer was tied to the type by its vtable getter; false when inferred from the fields.</param>
public sealed record EngineConfigType(int Index, string Name, string? Serializer, bool Proven, IReadOnlyList<EngineField> Fields);

/// <summary>
/// Anno 1800: the engine's <c>.cfg</c> ConfigType table (<c>0x145f047c0</c>, 31 names) and each type's serializer field
/// list, exactly as recorded in <c>docs/anno1800/engine/ANNO1800-CFG-CONFIG-DISPATCH-2026-11-27.md</c>. This is data
/// transcribed from the exe, not a viewer choice: a type whose serializer is not recovered has <c>Serializer = null</c>
/// and an empty field list, and everything under it is reported as unread.
/// </summary>
public static class EngineConfigSchema
{
	/// <summary>The 31 names in table order (<c>ptrstr 0x145f047c0</c>); the index is the stored <c>ConfigType</c> of a <c>.bfg</c>.</summary>
	public static IReadOnlyList<string> TypeNames { get; } =
	[
		"ROOT", "FILE", "MODEL", "CLOTH", "PROPCONTAINER", "PARTICLE", "BILLBOARD", "DECAL", "LIGHT", "COLLISION",
		"SEQUENCE", "MAIN", "MATERIAL", "ANIMATION", "COLLISIONSHAPE", "PROP", "LOD_TRANSFORM", "ANIMATION_TRANSFORM",
		"DAMAGE_TRANSFORM", "DESTRUCTION_TRANSFORM", "COLOR_TRANSFORM", "BONELINK_TRANSFORM", "OBJECTLINK_TRANSFORM",
		"ORIENTATION_TRANSFORM", "PHYSICS_TRANSFORM", "VISIBILITY_TRANSFORM", "DISTANCESCALE_TRANSFORM",
		"RENDERFLAG_TRANSFORM", "DAYNIGHT_TRANSFORM", "UNEVENTERRAIN_TRANSFORM", "WATERWAVE_TRANSFORM",
	];

	/// <summary>Read by the shared base serializer <c>0x141c96fc0</c> for every type.</summary>
	public static EngineField ConfigTypeField { get; } = new("ConfigType", EngineFieldKind.String, "0x141c96fc0 (base serializer, matched against 0x145f047c0)");

	private static EngineField S(string tag, string at) => new(tag, EngineFieldKind.String, at);
	private static EngineField F(string tag, string at) => new(tag, EngineFieldKind.FileName, at);
	private static EngineField I(string tag, string at) => new(tag, EngineFieldKind.Int, at);
	private static EngineField R(string tag, string at) => new(tag, EngineFieldKind.Float, at);
	private static EngineField B(string tag, string at) => new(tag, EngineFieldKind.Bool, at);
	private static EngineField X(string tag, string at) => new(tag, EngineFieldKind.Raw, at);

	private static IEnumerable<EngineField> Xyz(string prefix, string a, string b, string c) =>
		[R(prefix + ".x", a), R(prefix + ".y", b), R(prefix + ".z", c)];

	private static readonly Dictionary<string, EngineConfigType> ByName = Build().ToDictionary(type => type.Name, StringComparer.Ordinal);

	/// <summary>The type for a <c>&lt;ConfigType&gt;</c> text, or null when the name is not in the engine table.</summary>
	public static EngineConfigType? Find(string name) => ByName.GetValueOrDefault(name);

	public static IReadOnlyCollection<EngineConfigType> All => ByName.Values;

	private static IEnumerable<EngineConfigType> Build()
	{
		Dictionary<int, EngineConfigType> known = new()
		{
			[1] = new(1, "FILE", "0x141ca1540", true, [S("Name", "0x141ca158c"), F("FileName", "0x141ca159f"), B("AdaptTerrainHeight", "0x141ca15b5")]),
			[4] = new(4, "PROPCONTAINER", "0x141cbea50", true, [S("Name", "0x141cbeaa0"), B("VariationEnabled", "0x141cbeab3"), I("VariationProbability", "0x141cbeac9"), B("AllowYScale", "0x141cbeadf"), B("AdaptTerrainHeight", "0x141cbeaf8")]),
			[5] = new(5, "PARTICLE", "0x141cb6070", true,
			[
				S("Name", "0x141cb60c0"), F("FileName", "0x141cb60d3"), R("TimeScale", "0x141cb60e9"), R("WindImpact", "0x141cb60ff"),
				B("ReceiveShadows", "0x141cb6115"), B("SoftParticlesEnabled", "0x141cb612e"), B("EarlyPass", "0x141cb6147"),
				B("IsEmitterBound", "0x141cb6160"), B("UseDepthBias", "0x141cb6179"), B("UseVeryHighDepthBias", "0x141cb6192"),
				B("AdaptTerrainHeight", "0x141cb61ab"), B("DelayFadeOut", "0x141cb61c4"), B("AlwaysVisible", "0x141cb61dd"),
				B("DarkenAtNight", "0x141cb61f6"), X("Color", "0x141cb620f -> 0x141c240f0"), R("Alpha", "0x141cb6222"), F("TextureAtlas", "0x141cb623b"),
			]),
			[8] = new(8, "LIGHT", "0x141ca2c40", true,
			[
				I("Type", "0x141ca2dc1"), S("Name", "0x141ca2dd4"), R("Diffuse.r", "0x141ca2de7"), R("Diffuse.g", "0x141ca2dfa"),
				R("Diffuse.b", "0x141ca2e0d"), R("Diffuse.a", "0x141ca2e20"), R("Range", "0x141ca2e36"), R("Falloff", "0x141ca2e4c"),
				R("Theta", "0x141ca2e5f"), R("Phi", "0x141ca2e72"), B("CastShadows", "0x141ca2e8b"), R("Volume", "0x141ca2ea1"),
				R("GraphDuration", "0x141ca2eb7"), X("ColorGraph", "0x141ca2ecf"), F("LightTexture", "0x141ca2f8e"),
				B("ClusteredShading", "0x141ca2fa7"), R("BaseOffset", "0x141ca2fbd"), B("TextureVolume", "0x141ca2fd6"),
				B("LensFlare", "0x141ca2fef"), B("AdaptTerrainHeight", "0x141ca3008"),
			]),
			[9] = new(9, "COLLISION", "0x141c949a0", true,
			[
				S("Name", "0x141c949ff"), B("AdaptTerrainHeight", "0x141c94a15"), S("CollisionType", "0x141c94a54"),
				.. Xyz("Extents", "0x141c94bab", "0x141c94bbe", "0x141c94bd1"), R("Length", "0x141c94be8"), R("Radius", "0x141c94bfb"),
			]),
			[10] = new(10, "SEQUENCE", "0x141cc8330", true, [I("SequenceID", "0x141cc835b"), B("Looped", "0x141cc8371"), R("Speed", "0x141cc8387"), B("DisableEffects", "0x141cc839a"), B("RestartEffects", "0x141cc83b0")]),
			[11] = new(11, "MAIN", "0x141cc5e30", true,
			[
				I("RenderPropertyFlags", "0x141cc5e52"), I("SimplygonFlags", "0x141cc5ea6"),
				.. Xyz("Center", "0x141cc5ebc", "0x141cc5ecf", "0x141cc5ee2"), .. Xyz("Extent", "0x141cc5ef5", "0x141cc5f08", "0x141cc5f1b"),
				R("Radius", "0x141cc5f2e"), R("Mass", "0x141cc5f41"), R("Drag", "0x141cc5f54"),
				.. Xyz("MeshCenter", "0x141cc5f67", "0x141cc5f7e", "0x141cc5f95"), .. Xyz("MeshExtent", "0x141cc5faf", "0x141cc5fc6", "0x141cc5fdd"),
				R("MeshRadius", "0x141cc6017"),
			]),
			[12] = new(12, "MATERIAL", "0x141ca8e70", true, [S("Name", "0x141ca8e9d"), I("ShaderID", "0x141ca8eb3"), I("ShaderIndex", "0x141ca8ed2"), S("VertexFormat", "0x141ca8ee8"), X("NumBonesPerVertex", "0x141ca8efb -> 0x141c24310")]),
			[13] = new(13, "ANIMATION", "0x141c8ba80", true, [F("FileName", "0x141c8baab"), I("LoopCount", "0x141c8babe"), R("Scale", "0x141c8bad4")]),
			[14] = new(14, "COLLISIONSHAPE", "0x141c95020", true, [S("Name", "0x141c9504b")]),
			[15] = new(15, "PROP", "0x141cba7b0", true,
			[
				F("FileName", "0x141cba7db"), .. Xyz("Position", "0x141cba7ee", "0x141cba801", "0x141cba814"),
				R("Rotation.x", "0x141cba827"), R("Rotation.y", "0x141cba83a"), R("Rotation.z", "0x141cba84d"), R("Rotation.w", "0x141cba860"),
				.. Xyz("Scale", "0x141cba873", "0x141cba886", "0x141cba899"), I("Flags", "0x141cba8ac"),
			]),
			[16] = new(16, "LOD_TRANSFORM", "0x141ca3cd0", true, [I("Conditions", "0x141ca3cf0"), I("MinLODLevel", "0x141ca3d06"), B("IsDistanceDependent", "0x141ca3d1c")]),
			[19] = new(19, "DESTRUCTION_TRANSFORM", "0x141ca0420", true, [I("Conditions", "0x141ca0457"), X("Params", "0x141ca0473")]),
			[20] = new(20, "COLOR_TRANSFORM", "0x141c95780", true, [I("Conditions", "0x141c957c4"), B("ApplyAlways", "0x141c95803"), B("StartInvisible", "0x141c95838"), X("State", "0x141c96163 (child list: Color.rgba, Time, Condition, Multiply)")]),
			[23] = new(23, "ORIENTATION_TRANSFORM", "0x141cb3630", true,
			[
				I("Conditions", "0x141cb3654"), .. Xyz("Position", "0x141cb366a", "0x141cb367d", "0x141cb3690"),
				R("Rotation.x", "0x141cb36a3"), R("Rotation.y", "0x141cb36b6"), R("Rotation.z", "0x141cb36c9"), R("Rotation.w", "0x141cb36dc"), R("Scale", "0x141cb36ef"),
			]),
			[24] = new(24, "PHYSICS_TRANSFORM", "0x141cba480", true, [I("Conditions", "0x141cba4a0")]),
			[25] = new(25, "VISIBILITY_TRANSFORM", "0x141ccb370", true, [I("Conditions", "0x141ccb390"), R("AnimationTime", "0x141ccb3a6"), X("AnimationMode", "0x141ccb3b9 -> 0x141c24310")]),
			[27] = new(27, "RENDERFLAG_TRANSFORM", "0x141cbf1f0", true, [I("Conditions", "0x141cbf210"), I("Flags", "0x141cbf226")]),
			[29] = new(29, "UNEVENTERRAIN_TRANSFORM", "0x141cbf1f0", true, [I("Conditions", "0x141cbf210"), I("Flags", "0x141cbf226")]),
			[30] = new(30, "WATERWAVE_TRANSFORM", "0x141ccb850", true, [I("Conditions", "0x141ccb870"), X("WaterWaveVisibility", "0x141ccb886 -> 0x141c24310")]),
			// INFERRED from the field names only (vtable slot in .text1 not resolved; doc §2).
			[18] = new(18, "DAMAGE_TRANSFORM", "0x14f918080", false, [I("Conditions", "0x14f9180a0"), X("StartDamage", "0x14f9180b6 -> 0x141c24310"), X("EndDamage", "0x14f9180c9 -> 0x141c24310"), R("StartScale", "0x14f9180dc"), R("EndScale", "0x14f9180ef")]),
			[21] = new(21, "BONELINK_TRANSFORM", "0x14f914ad0", false, [I("Conditions", "0x14f914af0"), I("ModelID", "0x14f914b0c"), I("SkeletonID", "0x14f914b22"), I("BoneID", "0x14f914b38")]),
			[22] = new(22, "OBJECTLINK_TRANSFORM", "0x14f920a60", false, [I("Conditions", "0x14f920a80"), I("ModelID", "0x14f920a96")]),
			[26] = new(26, "DISTANCESCALE_TRANSFORM", "0x14f91dfb0", false, [I("Conditions", "0x14f91dfde"), R("ScaleStart", "0x14f91dff4"), R("ScaleEnd", "0x14f91e007"), R("DistanceStart", "0x14f91e01a"), R("DistanceEnd", "0x14f91e02d")]),
			// Field set equals the census's 11 ANIMATION_TRANSFORM tags on 1,429/1,429 shipped nodes (data check, 2026-11-27).
			[17] = new(17, "ANIMATION_TRANSFORM", "0x14f9141c0", false,
			[
				I("Conditions", "0x14f9141e4"), R("Rotation.x", "0x14f9141fa"), R("Rotation.y", "0x14f91420d"), R("Rotation.z", "0x14f914220"),
				R("RotationSpeed", "0x14f914233"), R("Oscillation", "0x14f914246"), B("SpringEnabled", "0x14f91425f"), R("SpringMin", "0x14f914275"),
				R("SpringMax", "0x14f914288"), R("SpringOffset", "0x14f91429b"), X("Alignment", "0x14f9142ae -> 0x141c24310"),
			]),
			[28] = new(28, "DAYNIGHT_TRANSFORM", "0x14f91acf0", false, [I("Conditions", "0x14f91ad10"), R("FadeTime", "0x14f91ad26"), B("ApplyRandomOffset", "0x14f91ad39"), X("TimeSlice", "0x14f91ad4f -> 0x141c24310")]),
		};
		for (int index = 0; index < TypeNames.Count; index++)
		{
			yield return known.TryGetValue(index, out EngineConfigType? type) ? type : new EngineConfigType(index, TypeNames[index], null, false, []);
		}
	}
}
