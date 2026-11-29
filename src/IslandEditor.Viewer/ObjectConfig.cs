using System.Globalization;
using System.Numerics;
using IslandEditor.Formats;
using IslandEditor.Sequence;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// One shipped object config (<c>.cfg</c>): the <c>&lt;Models&gt;</c> list of
/// <c>&lt;Config&gt;&lt;ConfigType&gt;MODEL&lt;/ConfigType&gt;</c> entries, each naming one <c>.rdm</c> in
/// <c>&lt;FileName&gt;</c> and carrying its own <c>&lt;Materials&gt;</c> list of
/// <c>&lt;Config&gt;&lt;ConfigType&gt;MATERIAL&lt;/ConfigType&gt;</c> entries.
///
/// <para>
/// <b>Why the tree and not a regex.</b> A <c>.cfg</c> is one <c>&lt;Config&gt;</c> tree with a
/// <c>&lt;ConfigType&gt;</c> on every node. Reading the first <c>&lt;cModelDiffTex&gt;</c> in the text
/// and applying it to every <c>.rdm</c> the file mentions binds one material to meshes that declare
/// their own — and to meshes that are not <c>MODEL</c> entries at all (see
/// <see cref="UndeclaredMeshPaths"/>). A shipped example,
/// <c>data/graphics/buildings/3rd_party/quay_system_02/quay_system_02_element_02_var_02.cfg</c>, holds
/// two <c>MODEL</c> nodes: a textured surface (<c>&lt;ShaderID&gt;8</c>, diffuse/normal/metallic,
/// <c>P4h_N4b_G4b_B4b_T2h</c>) and a <b>cutout volume</b> (<c>&lt;ShaderID&gt;5</c>,
/// <c>&lt;VertexFormat&gt;P4h</c>, no texture keys at all, <c>&lt;CUT_OUT_WATER&gt;1</c>).
/// </para>
///
/// <para>
/// The grammar is the engine's own tolerant pseudo-XML, already implemented by
/// <see cref="PropNode.Parse"/> (a tag whose first character is <c>/</c> closes the current element,
/// which is why both <c>&lt;/&gt;</c> and <c>&lt;/Config&gt;</c> work).
/// </para>
///
/// <para>
/// <b>One model, two containers.</b> <see cref="Read(byte[], string, out string)"/> decides from the
/// bytes alone (<see cref="ObjectConfigFormat.Detect"/>) whether the document is the engine's
/// pseudo-XML text or a FileDB document, and every call then runs the same <see cref="Collect"/>
/// pass — so a config cannot mean one thing on one install and another on the other. Both installs
/// ship <c>.cfg</c> as text (7,927/7,927 Anno 1800, 19,439/19,439 Anno 117); a <c>.brp</c> prop
/// representation is FileDB. A document that is neither is reported with the evidence for both
/// tests and decoded as nothing.
/// </para>
///
/// <para>
/// <b>Every element is accounted for.</b> A node name the model does not read is printed once per
/// process as an <c>RO-CFG-ELEMENT</c> omission naming the element, its occurrence count and an
/// example document — the config is not silently narrowed to the keys this reader happens to know,
/// which is how a 117 element (<c>NonUniformScale</c>, the <c>[ModelCommon]</c> groups) would
/// otherwise vanish. Anno 117 keys are read by their own shipped name, never replaced by an Anno
/// 1800 key that means something else.
/// </para>
/// </summary>
public sealed class ObjectConfig
{
	/// <summary>The constant the model shader uses instead of a diffuse texture (<c>include/model_common.fxh:325,361</c>).</summary>
	public const float DiffuseDisabledValue = 0.5f;

	/// <summary>The cutout alpha threshold the model material shader hardcodes (<c>include/model_materials.fxh:39</c>).</summary>
	public const float ModelAlphaRef = 0.3f;

	private static bool _diffuseDefaultReported;

	public required string Path { get; init; }
	public required IReadOnlyList<ObjectModel> Models { get; init; }

	/// <summary>
	/// Every <c>&lt;Config&gt;&lt;ConfigType&gt;PROP&lt;/ConfigType&gt;</c> node: the config it points at
	/// plus the local transform it is spawned with. A shipped example,
	/// <c>data/graphics/props/storage/wooden_box_pile_small_01.cfg</c>, is a <c>MAIN</c> config with no
	/// <c>MODEL</c> at all and one <c>PROPCONTAINER</c> holding one <c>PROP</c> whose
	/// <c>&lt;FileName&gt;</c> is <c>wooden_box_pile_small_01.prp</c> with
	/// <c>&lt;Position.x/y/z&gt;</c>, a quaternion <c>&lt;Rotation.x/y/z/w&gt;</c> and
	/// <c>&lt;Scale.x/y/z&gt;</c>.
	/// </summary>
	public required IReadOnlyList<ObjectProp> Props { get; init; }

	/// <summary>
	/// Every <c>&lt;Config&gt;&lt;ConfigType&gt;FILE&lt;/ConfigType&gt;</c> node: a nested
	/// <c>.cfg</c> the object composes, with its own local transform. This is how the shipped
	/// <c>small_boats_04.cfg</c> names its boat models.
	/// </summary>
	public required IReadOnlyList<ObjectFile> Files { get; init; }

	/// <summary>
	/// Number of <c>&lt;ConfigType&gt;CLOTH&lt;/ConfigType&gt;</c> nodes. The cloth simulation is not
	/// implemented; the caller reports it as a <c>RenderOmission</c>, not as an unresolved reference.
	/// </summary>
	public int ClothCount { get; init; }

	/// <summary>Every <c>DECAL</c> node of <c>&lt;Type&gt;Terrain</c>; the other decal types have other draw paths.</summary>
	public IReadOnlyList<ObjectDecal> Decals { get; init; } = [];

	/// <summary>
	/// The first content <c>ConfigType</c> that is not geometry (DECAL, LIGHT, PARTICLE, AUDIO, …).
	/// Such a config declares no mesh on purpose; the caller reports it as a <c>RenderOmission</c>,
	/// not as an unresolved reference.
	/// </summary>
	public string? NonDrawableType { get; init; }

	/// <summary>
	/// Every <c>.rdm</c> path the config's text mentions that is not a <c>MODEL</c>
	/// <c>&lt;FileName&gt;</c>: <c>PROPCONTAINER</c>/<c>PROP</c> entries, animation clips
	/// (<c>…/anim/…_walk01.rdm</c>) and cloth meshes (<c>…_cloth.rdm</c>). They are named here so the
	/// caller can report what it is <b>not</b> drawing instead of drawing them at the parent object's
	/// transform.
	/// </summary>
	public required IReadOnlyList<string> UndeclaredMeshPaths { get; init; }

	/// <summary>
	/// The document's <c>&lt;RenderPropertyFlags&gt;</c> — shipped on 19,439/19,439 Anno 117
	/// <c>.cfg</c> and 7,927/7,927 Anno 1800 ones. The value is carried as authored; the bit meanings
	/// are not decoded (no shipped bit table was recovered), and <see cref="ReportRenderFlagsOnce"/>
	/// prints that gap instead of the reader pretending the flags were applied.
	/// </summary>
	public int? RenderPropertyFlags { get; init; }

	/// <summary>Per-process decode census: which container each object config came in.</summary>
	private static int _xmlDocuments;
	private static int _fileDbNotDecoded;
	private static int _unknownDocuments;
	private static readonly HashSet<string> ReportedElements = new(StringComparer.Ordinal);
	private static readonly Dictionary<string, int> UnmappedElements = new(StringComparer.Ordinal);
	private static int _nonUniformDiffers;
	private static int _nonUniformNonOne;
	private static int _nonUniformNonOneScaleOne;
	private static int _nonUniformNonOneScaleNotOne;
	private static string? _nonUniformExample;
	private static bool _scalePairReported;
	private static bool _renderFlagsReported;

	/// <summary>
	/// Distinct object configs that carried a <c>Common [ModelWater]</c> material this run (the model
	/// water waterfall meshes); the water look itself is not implemented, so each is reported once.
	/// </summary>
	private static int _modelWaterConfigs;

	/// <summary><c>ShaderID</c> of <c>model_water.fx</c> (dispatch doc section 5: 217 materials carry <c>FLOW_MAP_ENABLED</c>/<c>cWater*Tex</c>).</summary>
	public const int ModelWaterShaderId = 7;

	/// <summary>
	/// <c>ShaderID</c> of <c>model_glass.fx</c> on a MODEL material (owner-node census over 7,927 <c>.cfg</c>: 98 MODEL materials,
	/// engine shader record table <c>0x145f246d0</c>, catalogue section 14; <c>docs/anno1800/audit/ANNO1800-GAP-LEDGER.md</c>).
	/// The same id on a DECAL node is <c>decal_terrain.fx</c> (67/67 <c>Terrain-Baked</c>), so it is applied to MODEL parts only.
	/// </summary>
	public const int ModelGlassShaderId = 2;

	/// <summary><c>ShaderID</c> of <c>model_pbr.fx</c> (shader record table <c>0x145f246d0</c>, ANNO1800-GAP-LEDGER.md: "8 <c>model_pbr</c>").</summary>
	public const int ModelPbrShaderId = 8;

	private static readonly HashSet<string> ReportedModelWater = new(StringComparer.Ordinal);

	/// <summary>How many distinct configs carried a model-water material (printed by the placement report).</summary>
	public static int ModelWaterConfigs => Volatile.Read(ref _modelWaterConfigs);

	private static int _absentTransformNodes;

	/// <summary>
	/// Transform groups (PROP node, ORIENTATION_TRANSFORM position+rotation, its scale, decal extents) this run
	/// that omit at least one component; the reader keeps the identity (position 0, rotation (0,0,0,1), scale 1, extents 0) for it.
	/// The engine's own default for an absent component is not recovered. Printed by the placement report.
	/// </summary>
	public static int AbsentTransformNodes => Volatile.Read(ref _absentTransformNodes);

	private static void CountAbsentTransform(PropNode node, params string[] fields)
	{
		foreach (string field in fields)
		{
			if (Float(node, field) is null)
			{
				Interlocked.Increment(ref _absentTransformNodes);
				return;
			}
		}
	}
	private static int _renderFlagDocuments;

	/// <summary>Documents this process decoded through the XML branch.</summary>
	public static int XmlDocuments => Volatile.Read(ref _xmlDocuments);

	/// <summary>Documents this process could not classify as either container.</summary>
	public static int UnknownDocuments => Volatile.Read(ref _unknownDocuments);

	/// <summary>
	/// The element names the model actually reads, by name. Everything else a document carries is
	/// reported as an omission: the object config is a shipped document, not a schema, so "not in
	/// this list" means "this reader has no consumer for it", not "the element is invalid".
	/// </summary>
	private static readonly HashSet<string> ConsumedNames = new(StringComparer.Ordinal)
	{
		"", "Config", "ConfigType",
		"Models", "Model", "Materials", "Material", "Files", "File", "Decals", "Decal",
		"Props", "Prop", "PropContainers", "PropContainer",
		"Transformer", "FileName", "MeshFileName", "Name", "Type",
		"Position.x", "Position.y", "Position.z",
		"Rotation.x", "Rotation.y", "Rotation.z", "Rotation.w",
		"Scale", "Scale.x", "Scale.y", "Scale.z",
		"NonUniformScale.x", "NonUniformScale.y", "NonUniformScale.z",
		"Extents.x", "Extents.z",
		"StartInvisible", "ApplyAlways", "State", "Color.a",
		"RenderPropertyFlags",
		"DIFFUSE_ENABLED", "cModelDiffTex", "cClothDiffuseTex",
		"cModelNormalTex", "cClothNormalTex", "cModelMetallicTex",
		"cDiffuseColor.r", "cDiffuseColor.g", "cDiffuseColor.b",
		"NORMAL_ENABLED", "METALLIC_TEX_ENABLED", "cAlphaRef",
		"CUT_OUT_WATER", "CUT_OUT_TERRAIN", "ALPHA_BLEND_ENABLED", "WATER_CUTOUT_ENABLED",
		"cGlossinessFactor", "cOpacity", "GLOW_ENABLED",
		"cEmissiveColor.r", "cEmissiveColor.g", "cEmissiveColor.b",
		// The model-water material group (Anno 117's waterfall meshes: Common [ModelWater] with
		// CUT_OUT off and FLIPBOOK_ENABLED on). Read into ObjectMaterial.ModelWater / .Flipbook.
		"ShaderID", "Common [ModelWater]",
		"cFlowNormalIntensity", "cWaterTexScale", "cWaterDistortion", "cWaterDepthFade",
		"cAbsorption", "cScattering",
		"Common [Flipbook]", "FLIPBOOK_ENABLED",
		"cNumSubImagesX", "cNumSubImagesY", "cNumFrames", "cFrameDuration",
		"cFlipbookTiling.x", "cFlipbookTiling.y",
		// ShaderID 7 (model_water.fx) material fields, read by name into ObjectMaterial.ModelWaterFields and written to
		// the compiled variant's cbMaterialModelWater / cbMaterialModelCommon / material textures by RDEF name
		// (Rendering/Dx12Viewer.ShippedModelWater.cs). The section labels (FlowMap, DetailMap, ...) carry no value.
		"VertexFormat", "NumBonesPerVertex",
		"cWaterDepth", "cBaseReflectivity", "cWaterFoam", "VERTEX_COLOR_FOAM",
		"FLOW_MAP_ENABLED", "cWaterFlowTex", "cFlowSpeed",
		"USE_SMALL_WAVE_TEXTURE", "cSmallWaveTexScale",
		"DETAIL_MAP_ENABLED", "cWaterDetailTex", "cWaterDetailNormTex",
		"cUseLocalEnvironmentBox",
		"cEnvironmentBoundingBox.x", "cEnvironmentBoundingBox.y", "cEnvironmentBoundingBox.z", "cEnvironmentBoundingBox.w",
		"ADJUST_TO_TERRAIN_HEIGHT", "ABSOLUTE_TERRAIN_ADAPTION", "VERTEX_COLORED_TERRAIN_ADAPTION",
		// The 14 writer section markers documented in ANNO1800-03 §5.5: a single element whose value is
		// its own name (e.g. <Glow>Glow</Glow>), not a material key. They carry no value to apply, and
		// reporting them as "unread elements" buried the real gaps.
		"Common", "Glow", "WindRipples", "Wind", "TerrainIntegration", "Environment", "ShinySpots",
		"TerrainAdaption", "BackFace", "Transparency", "TiledTint", "TerrainMaterial", "ShadowNoise", "Arctic",
	};

	/// <summary>
	/// Reads one object config from its bytes, deciding the container from the content
	/// (<see cref="ObjectConfigFormat.Detect"/>): the engine's pseudo-XML text, or a FileDB document.
	/// The same <see cref="Collect"/> pass produces the model in both cases.
	/// </summary>
	/// <summary>
	/// The same read with access to the models' <c>.rdm</c> bytes, so a <c>BONELINK_TRANSFORM</c> entry is placed on its
	/// bone's rest pose (<see cref="RdmSkeleton"/>) instead of being held back.
	/// </summary>
	public static ObjectConfig? Read(byte[] bytes, string path, out string error, Func<string, byte[]?> meshBytes)
	{
		Func<string, byte[]?>? previous = _meshBytes;
		_meshBytes = meshBytes;
		try
		{
			return Read(bytes, path, out error);
		}
		finally
		{
			_meshBytes = previous;
		}
	}

	public static ObjectConfig? Read(byte[] bytes, string path, out string error)
	{
		ObjectConfigContainer container = ObjectConfigFormat.Detect(bytes, out string reason);
		if (container == ObjectConfigContainer.XmlText)
		{
			return Read(ObjectConfigFormat.DecodeXmlText(bytes), path, out error);
		}
		if (container == ObjectConfigContainer.FileDb)
		{
			// A FileDB object config needs the game's FileDbFormat to validate the version, which
			// this layer does not hold; the shipped .brp representations are decoded by the caller
			// that has the profile. Nothing is substituted for the missing model.
			Interlocked.Increment(ref _fileDbNotDecoded);
			error = $"{path} is a FileDB document, not the engine's pseudo-XML text ({reason}); this reader has no FileDbFormat in scope, so the object config is not modelled";
		}
		else
		{
			Interlocked.Increment(ref _unknownDocuments);
			error = $"{path} is neither the engine's pseudo-XML text nor a FileDB document ({reason})";
		}
		Console.WriteLine($"NOT FOUND  object-config container {error}");
		return null;
	}

	public static ObjectConfig? Read(string text, string path, out string error)
	{
		error = "";
		Interlocked.Increment(ref _xmlDocuments);
		_documentPath = path;
		PropNode root = PropNode.Parse(text);
		List<ObjectModel> models = new();
		List<ObjectProp> props = new();
		List<ObjectFile> files = new();
		int clothCount = 0;
		string? nonDrawable = null;
		List<ObjectDecal> decals = new();
		// The engine dispatch (docs/anno1800/engine/ANNO1800-CFG-CONFIG-DISPATCH-2026-11-27.md): every top-level <Config>
		// typed through the 31-name table and read with its serializer's field list.
		foreach (EngineConfig.EngineConfigNode config in EngineConfig.EngineConfigLoader.Load(root))
		{
			Collect(config, models, props, files, decals, ref clothCount, ref nonDrawable, path, ContainerFrame.Identity);
		}
		int? renderPropertyFlags = DocumentInt(root, "RenderPropertyFlags");
		if (renderPropertyFlags != null)
		{
			Interlocked.Increment(ref _renderFlagDocuments);
			ReportRenderFlagsOnce();
		}
		if (models.Count == 0 && props.Count == 0 && files.Count == 0 && clothCount == 0 && nonDrawable == null)
		{
			error = "no <Config><ConfigType>MODEL</ConfigType> node with a <FileName>, no <Config><ConfigType>PROP</ConfigType> node and no <Config><ConfigType>FILE</ConfigType> node";
			return null;
		}
		HashSet<string> declared = new(models.Select(model => model.FileName), StringComparer.OrdinalIgnoreCase);
		List<string> undeclared = new();
		int index = 0;
		while (index < text.Length)
		{
			int at = text.IndexOf(".rdm", index, StringComparison.OrdinalIgnoreCase);
			if (at < 0)
			{
				break;
			}
			int start = at;
			while (start > 0 && IsPathChar(text[start - 1]))
			{
				start--;
			}
			string candidate = text[start..(at + 4)].Replace('\\', '/');
			index = at + 4;
			if (candidate.Length <= 4 || !candidate.StartsWith("data/", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			if (!declared.Contains(candidate) && !undeclared.Contains(candidate, StringComparer.OrdinalIgnoreCase))
			{
				undeclared.Add(candidate);
			}
		}
		// ShaderID 7 = model_water.fx (dispatch doc section 5). The draw is the viewer's shipped model_water pass
		// (Rendering/Dx12Viewer.ShippedModelWater.cs), which prints the drawn-part count and every unimplemented input.
		ObjectMaterial? water = models.SelectMany(model => model.Materials).FirstOrDefault(material => material.ShaderId == ModelWaterShaderId || material.ModelWater != null);
		if (water != null)
		{
			Interlocked.Increment(ref _modelWaterConfigs);
			lock (ReportedModelWater)
			{
				if (ReportedModelWater.Add(path) && water.Flipbook is { Enabled: true } book)
				{
					Log.Omission("RO-MODEL-WATER", "modelwater.flipbook:" + path, $"model-water material: {path} enables FLIPBOOK_ENABLED ({book.SubImagesX}x{book.SubImagesY}, {book.Frames} frame(s) at {book.FrameDuration.ToString("0.###", CultureInfo.InvariantCulture)} s); the flip-book animation is not implemented by the model_water pass");
				}
			}
		}
		return new ObjectConfig
		{
			Path = path,
			Models = models,
			Props = props,
			Files = files,
			ClothCount = clothCount,
			Decals = decals,
			NonDrawableType = nonDrawable,
			UndeclaredMeshPaths = undeclared,
			RenderPropertyFlags = renderPropertyFlags,
		};
	}

	/// <summary>
	/// An integer leaf that sits directly on a document root element (<c>&lt;Config&gt;</c>), not on
	/// the node the model descends through: <c>&lt;Config&gt;&lt;ConfigType&gt;MAIN&lt;/ConfigType&gt;
	/// &lt;RenderPropertyFlags&gt;…</c> is the shipped shape of both installs.
	/// </summary>
	private static int? DocumentInt(PropNode root, string name)
	{
		foreach (PropNode config in root.Children)
		{
			if (int.TryParse(config.Text(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
			{
				return value;
			}
		}
		return null;
	}

	/// <summary>
	/// Prints, once per process, that <c>&lt;RenderPropertyFlags&gt;</c> is carried as a number but not
	/// interpreted. The field is on every shipped object config, so one line per run keeps it from
	/// reading as decoded state.
	/// </summary>
	private static void ReportRenderFlagsOnce()
	{
		if (_renderFlagsReported)
		{
			return;
		}
		_renderFlagsReported = true;
		Console.WriteLine(
			"RenderOmission  object-config render flags: <RenderPropertyFlags> is carried as the shipped integer (ObjectConfig.RenderPropertyFlags) but no bit table for it was recovered, so the viewer selects no render behaviour from it and the value is not applied");
	}

	/// <summary>Material used when a <c>MODEL</c> declares none.</summary>
	public static ObjectMaterial DefaultMaterial { get; } = new(
		null, "", "", Vector3.One, true, false, false, null, false, false, "");

	private static bool IsPathChar(char value)
	{
		return char.IsAsciiLetterOrDigit(value) || value is '_' or '-' or '.' or '/' or '\\';
	}

	/// <summary>
	/// <see cref="ParticleGate"/>'s mesh rule over this entry's transformers: null when nothing holds the mesh back on a
	/// placed object (no sequence or gameplay state), else every reason (VISIBILITY/DAMAGE/BONELINK/OBJECTLINK, ...).
	/// </summary>
	/// <summary>
	/// Reads a model's <c>.rdm</c> for the current <see cref="Read(byte[], string, out string, Func{string, byte[]?})"/>
	/// call; null outside one, in which case a BONELINK stays a gate.
	/// </summary>
	[ThreadStatic]
	private static Func<string, byte[]?>? _meshBytes;

	/// <summary>The document the current <see cref="Read(string, string, out string)"/> is collecting (for the BONELINK report).</summary>
	[ThreadStatic]
	private static string? _documentPath;

	private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (RdmSkeleton? Skeleton, string Error)> Skeletons = new(StringComparer.OrdinalIgnoreCase);

	private static int _boneLinksPlaced;
	private static int _boneLinksHeld;

	/// <summary>BONELINK entries placed at their bone's rest pose / held back this process (printed by the placement report).</summary>
	public static (int Placed, int Held) BoneLinks => (Volatile.Read(ref _boneLinksPlaced), Volatile.Read(ref _boneLinksHeld));

	private static readonly HashSet<string> ReportedBoneLinks = new(StringComparer.Ordinal);

	/// <summary>Documents that placed at least one BONELINK entry (for the placement report's first-instance position).</summary>
	public static readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte> BoneLinkedDocuments = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>
	/// A <c>BONELINK_TRANSFORM</c> (ModelID, SkeletonID, BoneID — serializer <c>0x14f914ad0</c>) puts the entry on that bone
	/// of the document's MODEL <c>ModelID</c> (MODEL entries only, document order, like OBJECTLINK). An object that runs
	/// no animation keeps its bones at the rest pose, read from the model's <c>.rdm</c> (<see cref="RdmSkeleton"/>). Null
	/// when the entry has no BONELINK or it cannot be resolved; the unresolved case stays a gate (<see cref="GateOf"/>).
	/// </summary>
	private static ContainerFrame? BoneFrame(PropNode node, List<ObjectModel> models)
	{
		if (node.Child("Transformer")?.Children.Any(child => child.Text("ConfigType") == "BONELINK_TRANSFORM") != true || _meshBytes == null)
		{
			return null;
		}
		ContainerFrame? frame = TryBone(node, models, out string? reason);
		if (frame != null)
		{
			Interlocked.Increment(ref _boneLinksPlaced);
			return frame;
		}
		Interlocked.Increment(ref _boneLinksHeld);
		lock (ReportedBoneLinks)
		{
			if (ReportedBoneLinks.Add(reason!))
			{
				Console.WriteLine($"RenderOmission  placement BONELINK: {reason}; the entry stays held back");
			}
		}
		return null;
	}

	private static bool BoneFrameResolves(PropNode node, List<ObjectModel> models) => TryBone(node, models, out _) != null;

	private static ContainerFrame? TryBone(PropNode node, List<ObjectModel> models, out string? reason)
	{
		reason = null;
		PropNode? link = node.Child("Transformer")?.Children.FirstOrDefault(child => child.Text("ConfigType") == "BONELINK_TRANSFORM");
		if (link == null || _meshBytes == null)
		{
			reason = "no BONELINK_TRANSFORM or no mesh source";
			return null;
		}
		ContainerFrame? frame = null;
		ObjectModel? target = int.TryParse(link.Text("ModelID"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int modelId)
			? models.Where(model => !model.IsCloth).ElementAtOrDefault(modelId)
			: null;
		if (target == null)
		{
			reason = $"ModelID {link.Text("ModelID") ?? "(absent)"} names no MODEL of the document read before it";
		}
		else
		{
			Func<string, byte[]?> read = _meshBytes;
			(RdmSkeleton? skeleton, string error) = Skeletons.GetOrAdd(target.FileName, path =>
				read(path) is { } bytes ? (RdmSkeleton.Read(bytes, out string readError), readError) : (null, $"{path} is not in the data source"));
			int skeletonId = int.TryParse(link.Text("SkeletonID"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int s) ? s : -1;
			int boneId = int.TryParse(link.Text("BoneID"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int b) ? b : -1;
			if (skeleton == null)
			{
				reason = $"{target.FileName}: {error}";
			}
			else if (skeleton.RestPose(skeletonId, boneId, out string poseError) is { } pose)
			{
				frame = ContainerFrame.Identity.Compose(target.Position, target.Rotation, target.Scale).Compose(pose.Position, pose.Rotation, Vector3.One) with { Gate = target.Gate };
				BoneLinkedDocuments.TryAdd(_documentPath ?? "", 0);
				string key = $"{_documentPath}|{target.FileName}|{skeletonId}|{boneId}";
				lock (ReportedBoneLinks)
				{
					if (ReportedBoneLinks.Add(key))
					{
						Console.WriteLine($"placement BONELINK {_documentPath}: model {modelId} {target.FileName} skeleton {skeletonId} bone {boneId} '{skeleton.Skeletons[skeletonId][boneId].Name}' rest position ({pose.Position.X:0.###}, {pose.Position.Y:0.###}, {pose.Position.Z:0.###}) in the model");
					}
				}
			}
			else
			{
				reason = $"{target.FileName}: {poseError}";
			}
		}
		return frame;
	}

	private static EntryGate? GateOf(PropNode node, List<ObjectModel>? models = null)
	{
		// A BONELINK that BoneFrame resolved is a transform, not a gate; an unresolved one keeps holding the entry back.
		bool boneResolved = models != null && _meshBytes != null && BoneFrameResolves(node, models);
		ParticleGate.Transformer[] transformers = (node.Child("Transformer")?.Children ?? []).Where(child => child.Text("ConfigType") is not null)
			.Where(child => !(boneResolved && child.Text("ConfigType") == "BONELINK_TRANSFORM")).Select(child =>
			new ParticleGate.Transformer(
				child.Text("ConfigType")!,
				name => child.Text(name),
				child.Children.Where(state => state.Name == "State").Select(state => new ParticleGate.ColorState(
					uint.TryParse(state.Text("Condition"), NumberStyles.Integer, CultureInfo.InvariantCulture, out uint condition) ? condition : 0u,
					Float(state, "Color.a"))).ToArray())).ToArray();
		return transformers.Length == 0 ? null : new EntryGate(transformers, null);
	}

	private static EntryGate? JoinGate(EntryGate? outer, EntryGate? inner) => outer == null ? inner : inner == null ? outer : outer.Join(inner);

	/// <summary>
	/// The frame an <c>OBJECTLINK_TRANSFORM</c> puts an entry in: the transform of the document's <c>MODEL</c> at index
	/// <c>ModelID</c> (MODEL entries only, document order; residence_tier04_07.cfg links its containers to models 0-2
	/// of its 3), carrying that model's own gate. Identity when the entry has no link; a link naming no MODEL read so
	/// far is a gate, printed, not a guess.
	/// </summary>
	private static ContainerFrame LinkFrame(PropNode node, List<ObjectModel> models)
	{
		if (BoneFrame(node, models) is { } bone)
		{
			return bone;
		}
		PropNode? link = node.Child("Transformer")?.Children.FirstOrDefault(child => child.Text("ConfigType") == "OBJECTLINK_TRANSFORM");
		if (link == null)
		{
			return ContainerFrame.Identity;
		}
		string? id = link.Text("ModelID");
		ObjectModel? target = int.TryParse(id, NumberStyles.Integer, CultureInfo.InvariantCulture, out int index)
			? models.Where(model => !model.IsCloth).ElementAtOrDefault(index)
			: null;
		if (target == null)
		{
			return ContainerFrame.Identity with { Gate = new EntryGate([], $"OBJECTLINK_TRANSFORM ModelID {id ?? "(absent)"} names no MODEL of the document read before it") };
		}
		return ContainerFrame.Identity.Compose(target.Position, target.Rotation, target.Scale) with { Gate = target.Gate };
	}

	private static void Collect(EngineConfig.EngineConfigNode node, List<ObjectModel> models, List<ObjectProp> props, List<ObjectFile> files, List<ObjectDecal> decals, ref int clothCount, ref string? nonDrawable, string documentPath, ContainerFrame container)
	{
		Census(node, documentPath);
		// The engine table names the type (0x145f047c0); a name outside it keeps its text and is reported by the census.
		string? type = node.Type?.Name ?? (node.TypeText.Length > 0 ? node.TypeText : null);
		if (type is not null
			&& !string.Equals(type, "MAIN", StringComparison.Ordinal)
			&& !string.Equals(type, "FILE", StringComparison.Ordinal)
			&& !string.Equals(type, "MODEL", StringComparison.Ordinal)
			&& !string.Equals(type, "PROP", StringComparison.Ordinal)
			&& !string.Equals(type, "PROPCONTAINER", StringComparison.Ordinal)
			&& !string.Equals(type, "MATERIAL", StringComparison.Ordinal)
			&& !string.Equals(type, "ORIENTATION_TRANSFORM", StringComparison.Ordinal)
			&& !string.Equals(type, "COLOR_TRANSFORM", StringComparison.Ordinal)
			&& !string.Equals(type, "CLOTH", StringComparison.Ordinal)
			&& nonDrawable == null)
		{
			nonDrawable = type;
		}
		// A CLOTH node names an ordinary .rdm and carries a MATERIAL list like a MODEL; only the
		// simulation that moves it is absent, so it draws at its authored rest shape (reported by PlacementGraphic).
		if ((string.Equals(type, "MODEL", StringComparison.Ordinal) || string.Equals(type, "CLOTH", StringComparison.Ordinal))
			&& node.Field("FileName") is { Length: > 0 } file)
		{
			List<ObjectMaterial> materials = new();
			// <Materials> (plural, one material per child) is the shipped form; <Material> (singular)
			// is the engine's one-material case, the same pair the .prp reader handles
			// (PropDescriptor.Read, docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md §3.1).
			if (node.Lists.ContainsKey("Materials"))
			{
				foreach (EngineConfig.EngineConfigNode child in node.List("Materials"))
				{
					if (string.Equals(child.Type?.Name, "MATERIAL", StringComparison.Ordinal))
					{
						materials.Add(ReadMaterial(child.Source));
					}
				}
			}
			else if (node.Source.Child("Material") is { } single)
			{
				materials.Add(ReadMaterial(single));
			}
			(Vector3 position, Quaternion rotation, Vector3 scale) = ReadOrientation(node.Source);
			// COLOR_TRANSFORM visibility is now the per-placement gate (ParticleGate.ColorAlpha, 0x141c952b0): for an object
			// with mask 0 and no sequence it reproduces the former StartInvisible / ApplyAlways-alpha-0 rule.
			const bool invisibleAtStart = false;
			ContainerFrame placed = LinkFrame(node.Source, models).Compose(position, rotation, scale);
			models.Add(new ObjectModel(file.Replace('\\', '/').Trim(), materials, placed.Position, placed.Rotation, placed.Scale, invisibleAtStart)
			{
				Animations = ReadAnimations(node.Source),
				Gate = JoinGate(placed.Gate, GateOf(node.Source, models)),
				IsCloth = string.Equals(type, "CLOTH", StringComparison.Ordinal),
			});
		}
		if (string.Equals(type, "DECAL", StringComparison.Ordinal)
			&& string.Equals(node.Field("Type"), "Terrain", StringComparison.Ordinal))
		{
			List<ObjectMaterial> decalMaterials = new();
			foreach (EngineConfig.EngineConfigNode child in node.List("Materials"))
			{
				if (string.Equals(child.Type?.Name, "MATERIAL", StringComparison.Ordinal))
				{
					// Every scalar field by shipped name: the decal pass selects the compiled decal_pbr variant from the material's
					// own defines and writes its material blocks and textures by RDEF name (Dx12Viewer.ShippedDecals.cs).
					decalMaterials.Add(ReadMaterial(child.Source) with
					{
						DecalFields = child.Source.Children.Where(field => field.Children.Count == 0).GroupBy(field => field.Name, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First().Value.Trim(), StringComparer.Ordinal),
					});
				}
			}
			(Vector3 position, Quaternion rotation, Vector3 scale) = ReadOrientation(node.Source);
			CountAbsentTransform(node.Source, "Extents.x", "Extents.z");
			decals.Add(new ObjectDecal(decalMaterials, position, rotation, scale, node.Float("Extents.x") ?? 0f, node.Float("Extents.z") ?? 0f));
		}
		if (string.Equals(type, "PROPCONTAINER", StringComparison.Ordinal))
		{
			// The container's own <Transformer> ORIENTATION_TRANSFORM places every PROP inside it, e.g.
			// 3rd_party_10_firebowl_fire_daynight.cfg: position (-0.0498, 0.01, 0.1056), Scale 0.160295 around
			// wood_log_pile_04.prp. Until 2026-11-26 it was not read, so the 7,917 placed containers with a
			// non-identity transform (45 islands; 2,154 of them scaled) drew their props unscaled, unturned and
			// unshifted - the fire-bowl log piles 6.2x too large (SequenceCore --placed-models).
			(Vector3 containerPosition, Quaternion containerRotation, Vector3 containerScale) = ReadOrientation(node.Source);
			// OBJECTLINK_TRANSFORM puts the container in one of this document's models' frame first.
			ContainerFrame link = LinkFrame(node.Source, models);
			container = container.Compose(link.Position, link.Rotation, link.Scale).Compose(containerPosition, containerRotation, containerScale) with
			{
				Gate = JoinGate(JoinGate(container.Gate, link.Gate), GateOf(node.Source, models)),
			};
		}
		if (string.Equals(type, "PROP", StringComparison.Ordinal)
			&& node.Field("FileName") is { Length: > 0 } propFile)
		{
			CountAbsentTransform(node.Source, "Position.x", "Position.y", "Position.z", "Rotation.x", "Rotation.y", "Rotation.z", "Rotation.w", "Scale.x", "Scale.y", "Scale.z");
			// A PROP on a bone sits in that bone's frame inside its container, as a linked container does above.
			ContainerFrame propBase = BoneFrame(node.Source, models) is { } bone ? container.Compose(bone.Position, bone.Rotation, bone.Scale) : container;
			ContainerFrame placed = propBase.Compose(
				new Vector3(node.Float("Position.x") ?? 0f, node.Float("Position.y") ?? 0f, node.Float("Position.z") ?? 0f),
				Quaternion.Normalize(new Quaternion(
					node.Float("Rotation.x") ?? 0f,
					node.Float("Rotation.y") ?? 0f,
					node.Float("Rotation.z") ?? 0f,
					node.Float("Rotation.w") ?? 1f)),
				new Vector3(node.Float("Scale.x") ?? 1f, node.Float("Scale.y") ?? 1f, node.Float("Scale.z") ?? 1f));
			props.Add(new ObjectProp(propFile.Replace('\\', '/').Trim(), placed.Position, placed.Rotation, placed.Scale)
			{
				Gate = JoinGate(container.Gate, GateOf(node.Source, models)),
			});
		}
		if (string.Equals(type, "FILE", StringComparison.Ordinal)
			&& node.Field("FileName") is { Length: > 0 } nestedFile)
		{
			(Vector3 position, Quaternion rotation, Vector3 scale) = ReadOrientation(node.Source);
			ContainerFrame placed = LinkFrame(node.Source, models).Compose(position, rotation, scale);
			files.Add(new ObjectFile(nestedFile.Replace('\\', '/').Trim(), placed.Position, placed.Rotation, placed.Scale) { Gate = JoinGate(placed.Gate, GateOf(node.Source, models)) });
		}
		if (string.Equals(type, "CLOTH", StringComparison.Ordinal))
		{
			clothCount++;
		}
		foreach (EngineConfig.EngineConfigNode child in node.Children)
		{
			Collect(child, models, props, files, decals, ref clothCount, ref nonDrawable, documentPath, container);
		}
	}

	/// <summary>
	/// Counts every element the model reads and reports every element it does not, once per name per
	/// process. Runs inside <see cref="Collect"/> so the census costs no extra traversal.
	///
	/// <para>
	/// The report is deliberately per element name and not per file: a 117 <c>.cfg</c> carries the
	/// <c>[ModelCommon]</c> display groups, <c>PresetName</c>, <c>VisibleFlags</c>,
	/// <c>MaterialLODInfos</c> and the physics envelope (<c>Mass</c>, <c>Density</c>, <c>Drag</c>),
	/// none of which this model has a consumer for. Naming them once is what keeps "the reader
	/// understood the config" from being an overstatement.
	/// </para>
	/// </summary>
	private static void Census(EngineConfig.EngineConfigNode node, string documentPath)
	{
		// A ShaderID 2/7/8 material's scalar leaves are all stored by ReadMaterial in
		// ObjectMaterial.ModelWaterFields and consumed by name (RDEF) in the model_glass/model_water/
		// model_pbr writers. The schema leaves them Unread because it has no per-shader field table;
		// reporting them as "no viewer consumer" was false (76 RO-CFG-ELEMENT lines on the prologue).
		if (string.Equals(node.Type?.Name, "MATERIAL", StringComparison.Ordinal)
			&& node.Get<int>("ShaderID") is ModelGlassShaderId or ModelWaterShaderId or ModelPbrShaderId)
		{
			return;
		}
		// Only tags the type's engine serializer does not read (EngineConfigNode.Unread) and no viewer consumer reads
		// (ConsumedNames: the material/decal/model keys read from the element text) are reported, per ConfigType.
		foreach (EngineConfig.EngineUnread unread in node.Unread)
		{
			if (!ConsumedNames.Contains(unread.Tag))
			{
				CensusTag(new PropNode($"{unread.Tag}", unread.Text), node.Type?.Name ?? node.TypeText, documentPath);
			}
		}
	}

	private static void CensusTag(PropNode node, string type, string documentPath)
	{
		_ = type;
		int count;
		lock (UnmappedElements)
		{
			UnmappedElements[node.Name] = UnmappedElements.GetValueOrDefault(node.Name) + 1;
			if (!ReportedElements.Add(node.Name))
			{
				return;
			}
			count = UnmappedElements[node.Name];
		}
		bool attribute = node.Name.Contains("=\"", StringComparison.Ordinal);
		// Console (the namespace shim) rather than Log.Omission: a typed omission is written to
		// DebugLog, which has no console in the unattached batch modes (--cfg-audit, --dump-props), and
		// a report nobody can read is the same as no report. The text carries the needle that classifies
		// it as RO-CFG-ELEMENT (Log.Codes.cs), so the text log and the JSONL record agree.
		Console.WriteLine(attribute
			? $"RenderOmission  object-config element <{node.Name}>: XML attribute syntax inside the tag; the engine's post-fix tree builder (FUN_14008c860) has no attribute case, so the attribute is part of the element name and is not applied to anything"
			: $"RenderOmission  object-config element <{node.Name}>: the object-config model (ObjectConfig.cs) reads no element of this name, so the value it carries has no consumer in the viewer; first seen in {documentPath}; nothing is substituted for it");
	}

	/// <summary>
	/// The per-run census: how many object configs came in each container, and which element names the
	/// model could not map. Called by the population gate (<c>--cfg-audit</c>) so the count of
	/// unread elements is a number a run can be compared on, not an impression.
	/// </summary>
	public static void ReportCensus()
	{
		Console.WriteLine($"cfg      object config containers: {XmlDocuments:N0} pseudo-XML decoded, {_fileDbNotDecoded:N0} FileDB documents this model does not decode, {UnknownDocuments:N0} neither (ObjectConfigFormat.Detect)");
		int mapped = ConsumedNames.Count;
		(string Name, int Count)[] unmapped;
		lock (UnmappedElements)
		{
			unmapped = UnmappedElements
				.OrderByDescending(pair => pair.Value)
				.ThenBy(pair => pair.Key, StringComparer.Ordinal)
				.Select(pair => (pair.Key, pair.Value))
				.ToArray();
		}
		Console.WriteLine($"cfg      elements: {mapped:N0} name(s) read by the model, {unmapped.Length:N0} name(s) reported as unread ({(unmapped.Length == 0 ? "none" : string.Join(", ", unmapped.Take(12).Select(pair => pair.Name)))})");
		Console.WriteLine($"cfg      <RenderPropertyFlags>: {_renderFlagDocuments:N0}/{XmlDocuments:N0} document(s) carry it and it is stored on ObjectConfig.RenderPropertyFlags; no bit table was recovered, so nothing reads it");
		if (_nonUniformDiffers > 0 || _nonUniformNonOne > 0)
		{
			// The three groups a "one field wins" reading would each lose part of.
			int onlyScale = _nonUniformDiffers - _nonUniformNonOne;
			Console.WriteLine(
				$"cfg      NonUniformScale: {_nonUniformDiffers:N0} ORIENTATION_TRANSFORM(s) declare a <NonUniformScale> that differs from their <Scale>; "
				+ $"{onlyScale:N0} are non-neutral only in <Scale>, {_nonUniformNonOneScaleOne:N0} only in <NonUniformScale>, {_nonUniformNonOneScaleNotOne:N0} in both "
				+ $"({_nonUniformNonOne:N0} have a per-axis value that is not (1,1,1)); the viewer multiplies the two channels. Example {_nonUniformExample ?? "none"}");
		}
	}

	/// <summary>
	/// Prints the one line that says the <c>&lt;Scale&gt;</c> × <c>&lt;NonUniformScale&gt;</c> pairing
	/// is inferred from the shipped values rather than read from an engine reader, once per process.
	/// </summary>
	private static void ReportScalePairOnce()
	{
		if (_scalePairReported)
		{
			return;
		}
		_scalePairReported = true;
		Console.WriteLine(
			"RenderOmission  object-config transform scale: this document carries both <Scale> and <NonUniformScale.x/y/z> (the Anno 117 form); the viewer multiplies them. The pairing is INFERRED from the shipped values (the run prints how many transforms are non-neutral in each channel) — no Anno117.exe reader was located for the field pair, so the product is a reading of the data, not a recovered rule");
	}

	/// <summary>
	/// The <c>MODEL</c>'s own local transform: <c>&lt;Transformer&gt;&lt;Config&gt;&lt;ConfigType&gt;
	/// ORIENTATION_TRANSFORM</c> with <c>&lt;Position.x/y/z&gt;</c>, a <c>&lt;Rotation.x/y/z/w&gt;</c>
	/// quaternion and a scalar <c>&lt;Scale&gt;</c>. Shipped example,
	/// <c>data/dlc01/graphics/buildings/3rd_party/3rd_party_06_kontor_02/3rd_party_06_kontor_02.cfg</c>
	/// (37 such nodes in 83,136 B):
	/// <code>
	/// &lt;Transformer&gt;&lt;Config&gt;&lt;ConfigType&gt;ORIENTATION_TRANSFORM&lt;/ConfigType&gt;
	/// &lt;Conditions&gt;0&lt;/Conditions&gt;
	/// &lt;Position.x&gt;0.474523&lt;/Position.x&gt; … &lt;Rotation.w&gt;-0.999999&lt;/Rotation.w&gt;
	/// &lt;Scale&gt;1.000000&lt;/Scale&gt;
	/// </code>
	///
	/// <para>
	/// These transforms are what makes the config's declared <c>MeshExtent/MeshCenter/MeshRadius</c>
	/// come out right: composing every <c>MODEL</c>'s <c>.rdm</c> bounds through its own orientation
	/// reproduces the declaration for that file to 4 decimals (centre <c>(-0.328508, 5.643387,
	/// 0.055554)</c> against declared <c>(-0.327967, 5.643387, 0.055554)</c>, radius
	/// <c>10.35765</c> against <c>10.357935</c>). Missing the transformer is therefore not a cosmetic
	/// omission — it is the reason the union does not match the shipped numbers.
	/// </para>
	/// </summary>
	/// <summary>
	/// Every <c>&lt;Config&gt;&lt;ConfigType&gt;ANIMATION</c> child of a MODEL's <c>&lt;Animations&gt;</c>
	/// list, in document order (serializer <c>0x141c8ba80</c>: <c>FileName</c>, <c>LoopCount</c>,
	/// <c>Scale</c>). A field the document omits stays null so the caller reports it instead of assuming
	/// the reference tool's default.
	/// </summary>
	private static List<ObjectAnimation> ReadAnimations(PropNode model)
	{
		List<ObjectAnimation> animations = [];
		if (model.Child("Animations") is not { } list)
		{
			return animations;
		}
		foreach (PropNode child in list.Children)
		{
			if (!string.Equals(child.Text("ConfigType"), "ANIMATION", StringComparison.Ordinal)
				|| child.Text("FileName") is not { Length: > 0 } file)
			{
				continue;
			}
			int? loops = int.TryParse(child.Text("LoopCount"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedLoops)
				? parsedLoops
				: null;
			animations.Add(new ObjectAnimation(file.Replace('\\', '/').Trim(), loops, Float(child, "Scale")));
		}
		return animations;
	}

	private static (Vector3 Position, Quaternion Rotation, Vector3 Scale) ReadOrientation(PropNode model)
	{
		// The orientation lives inside <Transformer><Config>, and that Config node is the one whose
		// ConfigType is ORIENTATION_TRANSFORM; a node without it places the model at the object origin.
		PropNode? orientation = model.Child("Transformer")?.Children.FirstOrDefault(
			child => string.Equals(child.Text("ConfigType"), "ORIENTATION_TRANSFORM", StringComparison.Ordinal));
		if (orientation == null)
		{
			return (Vector3.Zero, Quaternion.Identity, Vector3.One);
		}
		// A MODEL scale is shipped as one scalar (<Scale>1.600000</Scale>); the per-axis form is
		// accepted too because the PROP node uses it and the reader must not silently drop either.
		float? uniform = Float(orientation, "Scale");
		CountAbsentTransform(orientation, "Position.x", "Position.y", "Position.z", "Rotation.x", "Rotation.y", "Rotation.z", "Rotation.w");
		if (uniform is null)
		{
			CountAbsentTransform(orientation, "Scale.x", "Scale.y", "Scale.z");
		}
		// Anno 117 writes a per-axis form beside the scalar on every one of its 125,038 shipped
		// ORIENTATION_TRANSFORM nodes: <Scale>1.2119284</Scale> with <NonUniformScale.x/y/z>1,1,1 is a
		// uniform placement, <Scale>1</Scale> with <NonUniformScale>1,1,0.5999999</NonUniformScale> is a
		// per-axis one. They are two independent channels, not a rename: measured over the 19,439
		// shipped 117 .cfg, 27,227 transforms carry a non-neutral <Scale> with a neutral per-axis value,
		// 12,468 a neutral Scale with a non-neutral per-axis value, and 6,115 both non-neutral
		// (--cfg-audit prints the counts). Under "one field wins" at least one of the first two groups
		// would lose an authored scale, so the reader multiplies them — the composition of a uniform and
		// a per-axis scale, which a single TRS expresses exactly.
		// INFERRED: the pairing rule comes from the shipped values, not from a recovered Anno117.exe
		// reader (none was located for this field pair); the omission line below says so every run.
		float? nonUniformX = Float(orientation, "NonUniformScale.x");
		float? nonUniformY = Float(orientation, "NonUniformScale.y");
		float? nonUniformZ = Float(orientation, "NonUniformScale.z");
		bool hasNonUniform = nonUniformX is not null && nonUniformY is not null && nonUniformZ is not null;
		if (hasNonUniform && uniform is { } scalar)
		{
			bool nonUniformNonOne = nonUniformX != 1f || nonUniformY != 1f || nonUniformZ != 1f;
			if (nonUniformNonOne)
			{
				// The decisive measurement for "does <Scale> still apply beside <NonUniformScale>":
				// a transform whose per-axis value is not unity cannot be the placeholder form.
				Interlocked.Increment(ref _nonUniformNonOne);
				if (scalar == 1f)
				{
					Interlocked.Increment(ref _nonUniformNonOneScaleOne);
				}
				else
				{
					Interlocked.Increment(ref _nonUniformNonOneScaleNotOne);
				}
				_nonUniformExample ??= $"{orientation.Text("Name") ?? "(unnamed)"}: <Scale>{scalar}</Scale> vs <NonUniformScale>{nonUniformX},{nonUniformY},{nonUniformZ}";
			}
			if (nonUniformX != scalar || nonUniformY != scalar || nonUniformZ != scalar)
			{
				Interlocked.Increment(ref _nonUniformDiffers);
			}
			ReportScalePairOnce();
		}
		float baseX = (Float(orientation, "Scale.x") ?? uniform) ?? 1f;
		float baseY = (Float(orientation, "Scale.y") ?? uniform) ?? 1f;
		float baseZ = (Float(orientation, "Scale.z") ?? uniform) ?? 1f;
		float scaleX = baseX;
		float scaleY = baseY;
		float scaleZ = baseZ;
		if (hasNonUniform)
		{
			scaleX = baseX * nonUniformX.GetValueOrDefault(1f);
			scaleY = baseY * nonUniformY.GetValueOrDefault(1f);
			scaleZ = baseZ * nonUniformZ.GetValueOrDefault(1f);
		}
		return (
			new Vector3(Float(orientation, "Position.x") ?? 0f, Float(orientation, "Position.y") ?? 0f, Float(orientation, "Position.z") ?? 0f),
			Quaternion.Normalize(new Quaternion(
				Float(orientation, "Rotation.x") ?? 0f,
				Float(orientation, "Rotation.y") ?? 0f,
				Float(orientation, "Rotation.z") ?? 0f,
				Float(orientation, "Rotation.w") ?? 1f)),
			new Vector3(scaleX, scaleY, scaleZ));
	}

	/// <summary>
	/// A <c>MODEL</c> the engine does not draw at the start of a session: its
	/// <c>&lt;Transformer&gt;</c> carries a <c>&lt;Config&gt;&lt;ConfigType&gt;COLOR_TRANSFORM</c> with
	/// <c>&lt;StartInvisible&gt;1&lt;/StartInvisible&gt;</c>, or an <c>ApplyAlways</c> state whose
	/// <c>&lt;Color.a&gt;</c> is 0. Shipped example,
	/// <c>data/dlc01/graphics/buildings/3rd_party/3rd_party_06/3rd_party_06_platform_trim_complete_01.cfg</c>:
	/// <code>
	/// &lt;Config&gt;&lt;ConfigType&gt;COLOR_TRANSFORM&lt;/ConfigType&gt;
	/// &lt;Conditions&gt;0&lt;/Conditions&gt;&lt;ApplyAlways&gt;1&lt;/ApplyAlways&gt;
	/// &lt;StartInvisible&gt;1&lt;/StartInvisible&gt;
	/// &lt;State&gt;&lt;Color.a&gt;0.000000&lt;/Color.a&gt;…&lt;/State&gt;&lt;/Config&gt;
	/// </code>
	/// Both fields are shipped data; the sequence that fades such a model in is runtime state the
	/// viewer does not simulate, so the honest frame-0 render is "not drawn", reported as an omission.
	/// </summary>
	private static bool ReadStartInvisible(PropNode model)
	{
		PropNode? transformer = model.Child("Transformer");
		if (transformer == null)
		{
			return false;
		}
		foreach (PropNode child in transformer.Children)
		{
			if (!string.Equals(child.Text("ConfigType"), "COLOR_TRANSFORM", StringComparison.Ordinal))
			{
				continue;
			}
			if ((child.Text("StartInvisible") ?? "0") == "1")
			{
				return true;
			}
			bool applyAlways = (child.Text("ApplyAlways") ?? "0") == "1";
			float? alpha = Float(child.Child("State") ?? child, "Color.a");
			if (applyAlways && alpha is 0f)
			{
				return true;
			}
		}
		return false;
	}

	private static ObjectMaterial ReadMaterial(PropNode material)
	{
		string? diffuse = material.Text("cModelDiffTex") ?? material.Text("cClothDiffuseTex");
		string? diffuseEnabledText = material.Text("DIFFUSE_ENABLED");
		if (diffuseEnabledText == null && !_diffuseDefaultReported)
		{
			// No engine reader for the absent-key case was found, so 1 (sample the named diffuse) is
			// the reference preview's default, not a shipped value. Reported once per process instead
			// of being applied silently.
			_diffuseDefaultReported = true;
			Console.WriteLine("RenderOmission  .cfg material DIFFUSE_ENABLED: a MATERIAL declares no <DIFFUSE_ENABLED>; 1 (sample cModelDiffTex) is assumed — no engine default for the absent key was recovered");
		}
		bool diffuseEnabled = (diffuseEnabledText ?? "1") == "1";
		return new ObjectMaterial(
			string.IsNullOrWhiteSpace(diffuse) ? null : diffuse.Trim(),
			(material.Text("cModelNormalTex") ?? material.Text("cClothNormalTex") ?? "").Trim(),
			(material.Text("cModelMetallicTex") ?? "").Trim(),
			Color3(material, "cDiffuseColor") ?? Vector3.One,
			diffuseEnabled,
			(material.Text("NORMAL_ENABLED") ?? "0") == "1",
			(material.Text("METALLIC_TEX_ENABLED") ?? "0") == "1",
			Float(material, "cAlphaRef"),
			(material.Text("CUT_OUT_WATER") ?? "0") == "1" || (material.Text("CUT_OUT_TERRAIN") ?? "0") == "1",
			(material.Text("ALPHA_BLEND_ENABLED") ?? "0") == "1",
			material.Text("Name") ?? "")
		{
			WaterCutout = (material.Text("WATER_CUTOUT_ENABLED") ?? "0") == "1",
			GlossinessFactor = Float(material, "cGlossinessFactor"),
			Opacity = Float(material, "cOpacity"),
			GlowEnabled = material.Text("GLOW_ENABLED") is { } glow ? glow == "1" : null,
			EmissiveColor = Color3(material, "cEmissiveColor"),
			ShaderId = Integer(material, "ShaderID"),
			// Shader parameters of the MATERIAL's parameter block (0x141ec99b0 / 0x141ecd7f0, catalogue §13), read by the
			// model vertex shader: model_common.fxh:146-155 -> model_base.fxh AdaptModelToTerrainHeight.
			AdjustToTerrainHeight = material.Text("ADJUST_TO_TERRAIN_HEIGHT")?.Trim() == "1",
			AbsoluteTerrainAdaption = material.Text("ABSOLUTE_TERRAIN_ADAPTION")?.Trim() == "1",
			VertexColoredTerrainAdaption = material.Text("VERTEX_COLORED_TERRAIN_ADAPTION")?.Trim() == "1",
			// Every scalar field of a ShaderID 7 MATERIAL, by its shipped name: the model_water pass writes them into the
			// compiled variant's constant blocks by RDEF variable name and resolves its textures from them.
			CutOutTerrain = (material.Text("CUT_OUT_TERRAIN") ?? "0") == "1",
			CutOutWater = (material.Text("CUT_OUT_WATER") ?? "0") == "1",
			// Every scalar field of a cutout MATERIAL (CUT_OUT_TERRAIN / CUT_OUT_WATER = 1), by shipped name: the cutout pass
			// selects the compiled model_cutout / model_volume_cutout variant from them and writes cbMaterialCutOut by name.
			CutoutFields = (material.Text("CUT_OUT_WATER") ?? "0") == "1" || (material.Text("CUT_OUT_TERRAIN") ?? "0") == "1"
				? material.Children.Where(child => child.Children.Count == 0).GroupBy(child => child.Name, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First().Value.Trim(), StringComparer.Ordinal)
				: null,
			ModelWaterFields = Integer(material, "ShaderID") is ModelWaterShaderId or ModelGlassShaderId or ModelPbrShaderId
				?material.Children.Where(child => child.Children.Count == 0).GroupBy(child => child.Name, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First().Value.Trim(), StringComparer.Ordinal)
				: null,
			// ShaderID 0 = cloth.fx (catalogue §14): the compiled cloth pass selects its variant from these fields
			// and writes cbMaterialCloth by RDEF name; absent fields take the effect's schema defaults.
			ClothFields = Integer(material, "ShaderID") == 0
				? material.Children.Where(child => child.Children.Count == 0).GroupBy(child => child.Name, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First().Value.Trim(), StringComparer.Ordinal)
				: null,
			ModelWater = material.Child("Common [ModelWater]") == null ? null : new ModelWaterMaterial(
				Float(material, "cFlowNormalIntensity") ?? 0f,
				Float(material, "cWaterTexScale") ?? 1f,
				Float(material, "cWaterDistortion") ?? 0f,
				Float(material, "cWaterDepthFade") ?? 0f,
				Float(material, "cAbsorption") ?? 0f,
				Float(material, "cScattering") ?? 0f),
			Flipbook = material.Child("Common [Flipbook]") == null ? null : new FlipbookMaterial(
				(material.Text("FLIPBOOK_ENABLED") ?? "0") == "1",
				Integer(material, "cNumSubImagesX") ?? 1,
				Integer(material, "cNumSubImagesY") ?? 1,
				Integer(material, "cNumFrames") ?? 0,
				Float(material, "cFrameDuration") ?? 0f,
				new Vector2(Float(material, "cFlipbookTiling.x") ?? 1f, Float(material, "cFlipbookTiling.y") ?? 1f)),
		};
	}

	private static int? Integer(PropNode node, string name)
	{
		string? text = node.Text(name);
		return text != null && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : null;
	}

	private static float? Float(PropNode node, string name)
	{
		string? text = node.Text(name);
		if (text == null)
		{
			return null;
		}
		return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : null;
	}

	private static Vector3? Color3(PropNode node, string name)
	{
		float? r = Float(node, name + ".r");
		float? g = Float(node, name + ".g");
		float? b = Float(node, name + ".b");
		return r is null || g is null || b is null ? null : new Vector3(r.Value, g.Value, b.Value);
	}
}

/// <summary>
/// One <c>MODEL</c> node: the <c>.rdm</c> it draws, the materials it may bind, and its local
/// transform from the node's own <c>&lt;Transformer&gt;&lt;ConfigType&gt;ORIENTATION_TRANSFORM</c>
/// (<see cref="ObjectConfig.Read"/> §"orientation"), identity/unity when the model declares none.
/// </summary>
public sealed record ObjectModel(
	string FileName,
	IReadOnlyList<ObjectMaterial> Materials,
	Vector3 Position,
	Quaternion Rotation,
	Vector3 Scale,
	bool InvisibleAtStart)
{
	/// <summary>Why a placed object does not draw this mesh (<see cref="ParticleGate"/>'s mesh rule), or null.</summary>
	public EntryGate? Gate { get; init; }

	/// <summary>A CLOTH entry: drawn like a MODEL, but not counted by an OBJECTLINK_TRANSFORM's ModelID.</summary>
	public bool IsCloth { get; init; }

	/// <summary>
	/// The <c>&lt;Animations&gt;</c> children of this MODEL, in document order: the clips the engine may
	/// play on it (serializer <c>0x141c8ba80</c>: <c>FileName</c>, <c>LoopCount</c>, <c>Scale</c>).
	/// Read since 2026-11-28; which clip runs is gameplay state (the SEQUENCE track system), so a placed
	/// object carries the list and not the choice.
	/// </summary>
	public IReadOnlyList<ObjectAnimation> Animations { get; init; } = [];
}

/// <summary>
/// One <c>ANIMATION</c> entry of a MODEL: the clip file and its authored loop/scale. A field the document
/// does not carry stays null instead of being given the reference tool's default.
/// </summary>
public sealed record ObjectAnimation(string FileName, int? LoopCount, float? Scale);

/// <summary>
/// One <c>DECAL</c> node of <c>&lt;Type&gt;Terrain</c>. <paramref name="ExtentX"/> and <paramref name="ExtentZ"/>
/// are the shipped half sizes: the owning config's <c>Radius</c> equals the length of its <c>Extent</c>.
/// </summary>
public sealed record ObjectDecal(IReadOnlyList<ObjectMaterial> Materials, Vector3 Position, Quaternion Rotation, Vector3 Scale, float ExtentX, float ExtentZ);

/// <summary>
/// One <c>PROP</c> node: the config it spawns (<c>.prp</c> or <c>.cfg</c>) and its local transform,
/// read from the shipped <c>&lt;Position.*&gt;</c>, <c>&lt;Rotation.*&gt;</c> quaternion and
/// <c>&lt;Scale.*&gt;</c>.
/// </summary>
public sealed record ObjectProp(string FileName, Vector3 Position, Quaternion Rotation, Vector3 Scale)
{
	/// <summary>The PROP's own gate joined with its containers' (<see cref="ParticleGate"/>'s mesh rule), or null.</summary>
	public EntryGate? Gate { get; init; }
}

/// <summary>
/// The local frame of the <c>PROPCONTAINER</c>s around a <c>PROP</c>, composed with the rule
/// <see cref="PlacementGraphic"/> applies between a config and its <c>FILE</c>/<c>PROP</c> children: the child's
/// position is scaled and rotated by the parent, rotations compose as <c>child * parent</c>, scales multiply.
/// </summary>
internal readonly record struct ContainerFrame(Vector3 Position, Quaternion Rotation, Vector3 Scale)
{
	public static ContainerFrame Identity { get; } = new(Vector3.Zero, Quaternion.Identity, Vector3.One);

	/// <summary>The containers' joined gate: a gated PROPCONTAINER holds back every PROP inside it.</summary>
	public EntryGate? Gate { get; init; }

	public ContainerFrame Compose(Vector3 position, Quaternion rotation, Vector3 scale) =>
		new(Position + Vector3.Transform(position * Scale, Rotation), Quaternion.Normalize(rotation * Rotation), Scale * scale) { Gate = Gate };
}

/// <summary>
/// The transformers that decide whether a placed object draws an entry (its own and its containers'), plus a fixed
/// reason when the document itself rules it out. <see cref="Evaluate"/> applies <see cref="ParticleGate"/>'s mesh rule
/// for one placement's state (Mesh/Conditions, Mesh/SequenceData/CurrentSequenceID).
/// </summary>
public sealed record EntryGate(IReadOnlyList<ParticleGate.Transformer> Transformers, string? Fixed)
{
	public EntryGate Join(EntryGate other) => new(
		[.. Transformers, .. other.Transformers],
		Fixed == null ? other.Fixed : other.Fixed == null ? Fixed : Fixed + "; " + other.Fixed);

	/// <summary>Null when the entry draws for <paramref name="state"/>, else every reason.</summary>
	public string? Evaluate(ParticleGate.ObjectState state)
	{
		string? rule = ParticleGate.Of(Transformers, null, drawable: true, state);
		return Fixed == null ? rule : rule == null ? Fixed : Fixed + "; " + rule;
	}
}

/// <summary>
/// One <c>FILE</c> node: a nested <c>.cfg</c> the object composes, with its local transform from the
/// node's own <c>ORIENTATION_TRANSFORM</c>. The shipped <c>small_boats_04.cfg</c> is a <c>MAIN</c>
/// config whose <c>&lt;Files&gt;</c> list holds two <c>FILE</c> nodes pointing at boat models.
/// </summary>
public sealed record ObjectFile(string FileName, Vector3 Position, Quaternion Rotation, Vector3 Scale)
{
	/// <summary>The FILE entry's gate (<see cref="ParticleGate"/>'s mesh rule); a gated FILE holds back its whole document.</summary>
	public EntryGate? Gate { get; init; }
}

/// <summary>
/// One <c>MATERIAL</c> node of a <c>.cfg</c>. Every field is a shipped key read by name —
/// <c>DIFFUSE_ENABLED</c>, <c>cModelDiffTex</c>, <c>NORMAL_ENABLED</c>, <c>cModelNormalTex</c>,
/// <c>METALLIC_TEX_ENABLED</c>, <c>cModelMetallicTex</c>, <c>cDiffuseColor.r/.g/.b</c>,
/// <c>cAlphaRef</c>, <c>ALPHA_BLEND_ENABLED</c> — plus the two cutout flags
/// <c>CUT_OUT_WATER</c>/<c>CUT_OUT_TERRAIN</c>. The engine's material reader looks these up by name
/// (docs/anno1800/ANNO1800-12-PROPS-RENDER.md §"material keys", docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md §3.2 for the same reader on
/// <c>.prp</c>).
/// </summary>
/// <param name="DiffusePath">The authored <c>.psd</c>/<c>.png</c>, not the <c>_0.dds</c>.</param>
/// <param name="Cutout">
/// <c>CUT_OUT_WATER</c> or <c>CUT_OUT_TERRAIN</c> is 1. Such a <c>MODEL</c> is a volume the engine uses
/// to erase water/terrain inside the object's footprint, not a surface: its material carries no texture
/// key at all and its mesh is position-only (<c>P4h</c>, so it has no UV either). Drawing it as opaque
/// geometry paints a flat rectangle, which is what the viewport showed before this was read.
/// </param>
/// <param name="AuthoredAlphaRef">
/// The shipped <c>&lt;cAlphaRef&gt;</c>, or null when the material does not carry it. Only 21 of the
/// 238 <c>MATERIAL</c> nodes on the example island carry the key (values 0.1 … 0.5) and <b>no shipped
/// model shader reads it</b>: <c>cAlphaRef</c> is absent from <c>prop_simple_pbr.fx</c>,
/// <c>include/model_common.fxh</c> and <c>include/model_materials.fxh</c>, which clip against the
/// hardcoded <c>#define ALPHA_REF 0.3</c> (<c>model_materials.fxh:39</c>). The value is kept so the
/// caller can report the materials whose authored threshold it is not honouring.
/// </param>
/// <summary>
/// The terrain-adaptation arm a <c>MATERIAL</c> asks for. The shipped model vertex shader runs the
/// adaptation block only when the material's <c>ADJUST_TO_TERRAIN_HEIGHT</c> constant is set
/// (<c>model_materials.fxh:221</c>, <c>model_common.fxh:148</c>), then chooses the arm inside it:
/// <c>ABSOLUTE_TERRAIN_ADAPTION</c> is a compile define that replaces the world Y with the sampled
/// height + 0.01 (<c>model_base.fxh:487-488</c>), otherwise <c>AdjustToTerrainHeight</c> adds
/// <c>h - objectY</c> (<c>functions_terrain.fxh:295-303</c>).
/// <c>VERTEX_COLORED_TERRAIN_ADAPTION</c> then lerps the adapted Y by <c>1 - Color.r</c> when the
/// variant also defines <c>VERTEX_COLOR_ENABLED</c> (<c>model_base.fxh:493-498</c>).
/// </summary>
public enum ObjectTerrainAdaption
{
	/// <summary>The vertex keeps its world Y (no adaptation block, or <c>ADJUST_TO_TERRAIN_HEIGHT</c> absent).</summary>
	None,

	/// <summary><c>ADJUST_TO_TERRAIN_HEIGHT</c> only: <c>y += h - objectY</c>.</summary>
	Relative,

	/// <summary><c>ABSOLUTE_TERRAIN_ADAPTION</c>: <c>y = h + 0.01</c>.</summary>
	Absolute,

	/// <summary><c>VERTEX_COLORED_TERRAIN_ADAPTION</c> only: relative, then lerped by <c>1 - Color.r</c>.</summary>
	VertexColored,

	/// <summary>Both flags: absolute, then the vertex-colour lerp.</summary>
	AbsoluteVertexColored,
}

public sealed record ObjectMaterial(
	string? DiffusePath,
	string NormalPath,
	string MetallicPath,
	Vector3 DiffuseColor,
	bool DiffuseEnabled,
	bool NormalEnabled,
	bool MetallicEnabled,
	float? AuthoredAlphaRef,
	bool Cutout,
	bool AlphaBlend,
	string Name)
{
	/// <summary>The shipped <c>&lt;cGlossinessFactor&gt;</c> (<c>model_materials.fxh:89-95</c>), or null when absent.</summary>
	public float? GlossinessFactor { get; init; }

	/// <summary>The shipped <c>&lt;cOpacity&gt;</c>, or null when absent.</summary>
	public float? Opacity { get; init; }

	/// <summary><c>&lt;GLOW_ENABLED&gt;</c> (<c>model_materials.fxh:269-275</c>, declared default true), or null when absent.</summary>
	public bool? GlowEnabled { get; init; }

	/// <summary><c>&lt;cEmissiveColor&gt;</c> (<c>model_materials.fxh:277-286</c>, declared default 2.0), or null when absent.</summary>
	public Vector3? EmissiveColor { get; init; }

	/// <summary>The shipped <c>&lt;ShaderID&gt;</c>; 7 is the water family the model-water waterfalls use.</summary>
	public int? ShaderId { get; init; }

	/// <summary><c>ADJUST_TO_TERRAIN_HEIGHT</c>: each vertex y += terrainHeight(xz) − objectY (functions_terrain.fxh:295-305).</summary>
	public bool AdjustToTerrainHeight { get; init; }

	/// <summary><c>ABSOLUTE_TERRAIN_ADAPTION</c>: y = terrainHeight + 0.01 instead (model_base.fxh AdaptModelToTerrainHeight).</summary>
	public bool AbsoluteTerrainAdaption { get; init; }

	/// <summary><c>VERTEX_COLORED_TERRAIN_ADAPTION</c>: the adapted y is lerped by 1 − vertex color.r (model_base.fxh).</summary>
	public bool VertexColoredTerrainAdaption { get; init; }

	/// <summary>
	/// The arm the shipped vertex shader would take for this material. <c>ADJUST_TO_TERRAIN_HEIGHT</c> is
	/// the runtime gate of the whole adaptation block (<c>model_materials.fxh:221</c> as a material
	/// constant, <c>model_common.fxh:148</c>), so the two variant tags alone adapt nothing; within the
	/// block <c>ABSOLUTE_TERRAIN_ADAPTION</c> replaces the relative arm and
	/// <c>VERTEX_COLORED_TERRAIN_ADAPTION</c> lerps its result.
	/// </summary>
	public ObjectTerrainAdaption TerrainAdaption =>
		!AdjustToTerrainHeight ? ObjectTerrainAdaption.None
		: AbsoluteTerrainAdaption
			? VertexColoredTerrainAdaption ? ObjectTerrainAdaption.AbsoluteVertexColored : ObjectTerrainAdaption.Absolute
			: VertexColoredTerrainAdaption ? ObjectTerrainAdaption.VertexColored : ObjectTerrainAdaption.Relative;

	/// <summary>The <c>Common [ModelWater]</c> parameters, or null when the material is not model water.</summary>
	public ModelWaterMaterial? ModelWater { get; init; }

	/// <summary>Every scalar field of a <c>ShaderID 7</c> (<c>model_water.fx</c>) or <c>ShaderID 2</c> (<c>model_glass.fx</c> on a MODEL) material by shipped name; null for other shaders.</summary>
	public IReadOnlyDictionary<string, string>? ModelWaterFields { get; init; }

	/// <summary>Every scalar field of a <c>ShaderID 0</c> (<c>cloth.fx</c>) material by shipped name; null otherwise.</summary>
	public IReadOnlyDictionary<string, string>? ClothFields { get; init; }

	/// <summary>Every scalar field of a <c>.cfg</c> <c>DECAL</c> <c>Type Terrain</c> material by shipped name (<c>decal_pbr.fx</c>); null otherwise.</summary>
	public IReadOnlyDictionary<string, string>? DecalFields { get; init; }

	/// <summary>The <c>Common [Flipbook]</c> parameters, or null when the material is not a flip-book.</summary>
	public FlipbookMaterial? Flipbook { get; init; }

	/// <summary><c>&lt;CUT_OUT_TERRAIN&gt;1</c> (<c>model_cutout.fx:13-19</c>): the volume clears the terrain depth (technique CutOut p1).</summary>
	public bool CutOutTerrain { get; init; }

	/// <summary><c>&lt;CUT_OUT_WATER&gt;1</c> (<c>model_cutout.fx:21-27</c>): the volume marks WATER_CUTOUT_STENCIL_REF, which the ocean tests.</summary>
	public bool CutOutWater { get; init; }

	/// <summary>
	/// <c>&lt;WATER_CUTOUT_ENABLED&gt;1</c> (<c>model_materials.fxh:208-216</c>, "This mesh can't be
	/// covered by ocean water"): a material-level water cut-out, distinct from the <c>CUT_OUT_*</c>
	/// geometry volume. The engine's <c>model_footer.fxh:473-482</c> gives the model pre-pass a stencil
	/// write of <c>WATER_CUTOUT_STENCIL_REF</c> (1800 bit 1), which the ocean's <c>NOT_EQUAL</c> test
	/// reads (<c>water_ocean.fx:1228-1239</c>).
	/// </summary>
	public bool WaterCutout { get; init; }

	/// <summary>Every scalar field of a cutout material by shipped name; null when the material is not a cutout.</summary>
	public IReadOnlyDictionary<string, string>? CutoutFields { get; init; }
}

/// <summary>
/// A material's <c>Common [ModelWater]</c> block. Shipped example
/// <c>data/base/graphics/library/effects/water/waterfall_thin_02.cfg</c>: <c>cAbsorption 8</c>,
/// <c>cScattering 1</c>, <c>cWaterTexScale 1</c>, <c>cWaterDistortion 0.5</c>,
/// <c>cWaterDepthFade 0</c>, <c>cFlowNormalIntensity 1</c>. Read so the delivery gap is named; no
/// ModelWater shader is implemented, so the mesh still draws with the generic prop shading.
/// </summary>
public sealed record ModelWaterMaterial(
	float FlowNormalIntensity,
	float WaterTexScale,
	float WaterDistortion,
	float WaterDepthFade,
	float Absorption,
	float Scattering);

/// <summary>
/// A material's <c>Common [Flipbook]</c> block. Shipped example <c>waterfall_thin_02.cfg</c>: 16x5
/// sub-images, 80 frames, 0.03 s per frame, tiling 1 x 0.1. Read; the animation is not implemented.
/// </summary>
public sealed record FlipbookMaterial(
	bool Enabled,
	int SubImagesX,
	int SubImagesY,
	int Frames,
	float FrameDuration,
	Vector2 Tiling);
