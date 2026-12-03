using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using IslandEditor.Core.Common;
using IslandEditor.Core.Games;
using IslandEditor.Core.Terrain;
using IslandEditor.Formats;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Passes;

using IslandEditor.Rendering;
using IslandEditor.Rendering.Passes;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// Assembles the island's props from the game's own data, following the chain proven in
/// docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md:
///
/// <code>
/// rd3d.data PropGrid/FileNames[i] → &lt;prop&gt;.prp → MeshFileName → &lt;mesh&gt;_lod0.rdm
///                                   └─ Materials/Material → &lt;tex&gt;.psd → &lt;tex&gt;_0.dds
/// PropGrid/Instances[j] → Index/Position/Rotation/Scale
/// </code>
///
/// <para>
/// Nothing is converted to a separate format and nothing is cached to disk: the shipped <c>.rdm</c>
/// bytes are decoded in memory, the shipped BC7 DDS is decoded through D3D12, and a missing file is
/// reported as <c>NOT FOUND</c> rather than substituted (the engine resolves the exact
/// <c>MeshFileName</c>).
/// </para>
/// </summary>
public sealed partial class PropScene
{
	/// <summary>
	/// Island resources already reported as missing, so one absent atlas named by many islands prints
	/// once per process. The viewer runs one island per process, but a multi-island run exists.
	/// </summary>
	private static readonly HashSet<string> ReportedUnresolvedResources = new(StringComparer.OrdinalIgnoreCase);

	public required IReadOnlyList<PropModel> Models { get; init; }
	public required IReadOnlyList<IslandPropInstance> Instances { get; init; }

	/// <summary>
	/// The <c>.cfg</c> MODEL parts whose MATERIAL sets <c>CUT_OUT_TERRAIN</c>/<c>CUT_OUT_WATER</c> = 1, with every placement
	/// instance. They are not surfaces: the cutout pass draws them with the compiled cutout effect into the stencil and depth.
	/// </summary>
	public IReadOnlyList<CutoutVolume> CutoutVolumes { get; init; } = [];
	public required IReadOnlyList<string> Unresolved { get; init; }

	/// <summary>The placement record behind an instance of <see cref="Instances"/>, by index. PropGrid instances have none.</summary>
	public IReadOnlyDictionary<int, IslandPlacementInstance> PlacementOrigins { get; init; } = new Dictionary<int, IslandPlacementInstance>();

	/// <summary>The island's ambient document (the archive path <see cref="IslandAmbient.Path"/> resolved), or null when it did not resolve.</summary>
	public string? AmbientPath { get; init; }

	/// <summary>
	/// <c>&lt;GrassTint&gt;</c> of the island's ambient document — <c>cbPerFrame cGrassTint</c>
	/// (<c>constants.fxh:206</c>), the <c>lowQualityAlbedo</c> of
	/// <c>AirQualityAlbedoModify</c> (<c>prop_terrain_object.fxh:181-183</c>). Null when the document
	/// does not carry the element (113 of the 116 shipped documents do not); the grass path then prints
	/// an omission and uses the multiplicative identity.
	/// </summary>
	public Vector3? GrassTint { get; init; }

	/// <summary>The document <see cref="GrassTint"/> was read from, so the log can name it.</summary>
	public string? GrassTintSource { get; init; }

	/// <summary>
	/// &lt;LeafTint&gt; / &lt;TrunkTint&gt; of the ambient document -> cbPerFrame cLeafTint / cTrunkTint (+0x2c0 / +0x2d0).
	/// Proven 2026-12-02: CAmbientSettings_SerializeInfo 0x141c70b20 stores them at serializer +0x718 / +0x728 =
	/// CAmbientSettings +0x7b8 / +0x7c8, which cbPerFrame_Fill 0x141e678a0 copies. Null when the document lacks the tag.
	/// </summary>
	public Vector3? LeafTint { get; init; }

	public Vector3? TrunkTint { get; init; }

	public int VertexCount => Models.Sum(m => m.Mesh.Vertices.Length);
	public int TriangleCount => Models.Sum(m => m.Mesh.Indices.Length / 3);

	/// <summary>Instance-weighted totals, i.e. what the draw actually submits.</summary>
	public long InstanceVertices => Instances.Sum(i => i.FileIndex >= 0 && i.FileIndex < Models.Count ? (long)Models[i.FileIndex].Mesh.Vertices.Length : 0);
	public long InstanceTriangles => Instances.Sum(i => i.FileIndex >= 0 && i.FileIndex < Models.Count ? (long)Models[i.FileIndex].Mesh.Indices.Length / 3 : 0);

	/// <param name="propGridInstances">How many of <paramref name="scene"/>'s instances are the island's own
	/// <c>PropGrid/Instances</c> (the caller appends the <c>.tmc</c> GroundObjects after them); null = all of them.</param>
	public static PropScene Load(IslandScene scene, IGameDataSource source, GameProfile profile, int? propGridInstances = null)
	{
		int staticPropInstances = Math.Min(propGridInstances ?? scene.PropInstances.Count, scene.PropInstances.Count);
		scene = AddVegetationFiles(scene, source, out List<List<int>>? vegetationModels);
		TextureMisses.Clear();
		TextureGame = profile.Id;
		DescriptorSubstitutionsDropped.Clear();
		PropDescriptor.ResetReports();
		List<PropModel> models = new();
		List<string> unresolved = new();
		int descriptors = 0;
		int meshes = 0;
		int diffuseResolved = 0;
		int diffuseMissing = 0;
		int diffuseDisabled = 0;
		int propsWithoutMaterial = 0;
		int materialIndexBound = 0;
		List<string> materialIndexOutOfRange = new();
		HashSet<string> reportedMultiInstanceProps = new(StringComparer.OrdinalIgnoreCase);
		List<string> terrainMaterialMissing = new();
		int terrainMaterialResolved = 0;
		int terrainPropNormalResolved = 0;
		int terrainPropNormalMissing = 0;
		int plantPropNormalResolved = 0;
		int plantMaskMeshes = 0;
		int plantNoMaskMeshes = 0;
		int plantPropNormalMissing = 0;
		int simplePropNormalResolved = 0;
		int simplePropNormalMissing = 0;
		int simplePropNormalNoKey = 0;
		int simplePropMetallicResolved = 0;
		int simplePropMetallicMissing = 0;
		int simplePropMetallicNoKey = 0;
		int terrainRepetitionDefaulted = 0;
		// Anno 117's PropGrid names <prop>.cfg (the object-config format the placement path reads);
		// Anno 1800's names <prop>.prp. These counters are the 117 side only, so the 1800 lines above
		// and below are unchanged.
		int brpOnlyProps = 0;
		int cfgDocuments = 0;
		int cfgParts = 0;
		int cfgDrawModels = 0;
		int cfgFbxReferences = 0;
		int cfgFbxResolved = 0;
		int cfgFbxMissing = 0;
		int cfgDecalParts = 0;
		int cfgNestedParts = 0;
		int cfgInvisibleParts = 0;
		int cfgCutoutParts = 0;
		int cfgNoUvParts = 0;
		int cfgUntexturedParts = 0;
		int cfgLevelMeshes = 0;
		int cfgDiffuseBound = 0;
		int cfgDiffuseMissing = 0;
		int cfgNormalBound = 0;
		int cfgMetallicBound = 0;
		int cfgInstances = 0;
		int cfgInstanceExpansions = 0;
		HashSet<string> reportedCfgMesh = new(StringComparer.OrdinalIgnoreCase);
		List<string> cfgMissingMesh = new();
		// One entry per draw model of a 117 .cfg prop, with the part transform the document authors:
		// a prop whose document carries several MODEL/DECAL parts draws one instance per part.
		Dictionary<int, List<CfgPartSlot>> cfgPartSlots = new();
		List<(int FileIndex, PropModel Model, CfgPartSlot Slot)> cfgExtraModels = new();

		for (int i = 0; i < scene.PropFiles.Count; i++)
		{
			// Loading-screen sub-progress: one unit per prop file the scene references.
			LoadProgress.Fraction((double)i / Math.Max(1, scene.PropFiles.Count));
			string declared = scene.PropFiles[i];
			string? descriptorPath = ResolveDescriptor(source, declared, out string reason);
			if (descriptorPath == null)
			{
				unresolved.Add($"{declared}: {reason}");
				models.Add(PropModel.Empty(declared));
				continue;
			}
			if (descriptorPath.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase))
			{
				cfgDocuments++;
				CfgDocumentLoad cfgLoad = LoadCfgDocument(source, declared, descriptorPath, i, reportedCfgMesh);
				meshes += cfgLoad.Counters.Meshes;
				cfgParts += cfgLoad.Counters.Parts;
				cfgFbxReferences += cfgLoad.Counters.FbxReferences;
				cfgFbxResolved += cfgLoad.Counters.FbxResolved;
				cfgFbxMissing += cfgLoad.Counters.FbxMissing;
				cfgDecalParts += cfgLoad.Counters.DecalParts;
				cfgNestedParts += cfgLoad.Counters.NestedParts;
				cfgInvisibleParts += cfgLoad.Counters.InvisibleParts;
				cfgCutoutParts += cfgLoad.Counters.CutoutParts;
				cfgNoUvParts += cfgLoad.Counters.NoUvParts;
				cfgUntexturedParts += cfgLoad.Counters.UntexturedParts;
				cfgLevelMeshes += cfgLoad.Counters.LevelMeshes;
				cfgDiffuseBound += cfgLoad.Counters.DiffuseBound;
				cfgDiffuseMissing += cfgLoad.Counters.DiffuseMissing;
				cfgNormalBound += cfgLoad.Counters.NormalBound;
				cfgMetallicBound += cfgLoad.Counters.MetallicBound;
				unresolved.AddRange(cfgLoad.Unresolved);
				cfgMissingMesh.AddRange(cfgLoad.MissingMeshes);
				materialIndexOutOfRange.AddRange(cfgLoad.MaterialIndexOutOfRange);
				cfgDrawModels += cfgLoad.Models.Count;
				if (cfgLoad.Models.Count == 0)
				{
					models.Add(PropModel.Empty(declared));
					continue;
				}
				models.Add(cfgLoad.Models[0]);
				cfgPartSlots[i] = [cfgLoad.Slots[0]];
				for (int extra = 1; extra < cfgLoad.Models.Count; extra++)
				{
					cfgExtraModels.Add((i, cfgLoad.Models[extra], cfgLoad.Slots[extra]));
				}
				continue;
			}
			if (!descriptorPath.EndsWith(".prp", StringComparison.OrdinalIgnoreCase))
			{
				// Only the same-stem .brp ships. A .brp is a FileDB document, not the .prp display
				// descriptor: shipped ones carry LowPolyData (distance clusters) or only a Prop/ProbeGrid
				// of SH light probes (rocks_coast/rock_coast_01..03.brp: no mesh or material reference).
				// No shipped document read here links the prop to a mesh, so nothing is drawn and the
				// gap is classified, not counted as an unresolved reference (docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md §5).
				brpOnlyProps++;
				Console.WriteLine($"RenderOmission  prop {declared}: the .prp display descriptor is not shipped; only {descriptorPath} is, and a .brp names no display mesh, so this PropGrid prop is not drawn (docs/anno1800/island/PROP-MODELS.md §5)");
				models.Add(PropModel.Empty(declared));
				continue;
			}

			PrpDocumentLoad prpLoad = LoadPrpDocument(source, declared, descriptorPath, reportedMultiInstanceProps);
			models.Add(prpLoad.Model);
			unresolved.AddRange(prpLoad.Unresolved);
			terrainMaterialMissing.AddRange(prpLoad.TerrainMaterialMissing);
			materialIndexOutOfRange.AddRange(prpLoad.MaterialIndexOutOfRange);
			descriptors += prpLoad.Counters.Descriptors;
			meshes += prpLoad.Counters.Meshes;
			propsWithoutMaterial += prpLoad.Counters.PropsWithoutMaterial;
			materialIndexBound += prpLoad.Counters.MaterialIndexBound;
			diffuseResolved += prpLoad.Counters.DiffuseResolved;
			diffuseMissing += prpLoad.Counters.DiffuseMissing;
			diffuseDisabled += prpLoad.Counters.DiffuseDisabled;
			terrainMaterialResolved += prpLoad.Counters.TerrainMaterialResolved;
			terrainPropNormalResolved += prpLoad.Counters.TerrainPropNormalResolved;
			terrainPropNormalMissing += prpLoad.Counters.TerrainPropNormalMissing;
			plantMaskMeshes += prpLoad.Counters.PlantMaskMeshes;
			plantNoMaskMeshes += prpLoad.Counters.PlantNoMaskMeshes;
			plantPropNormalResolved += prpLoad.Counters.PlantPropNormalResolved;
			plantPropNormalMissing += prpLoad.Counters.PlantPropNormalMissing;
			simplePropNormalResolved += prpLoad.Counters.SimplePropNormalResolved;
			simplePropNormalMissing += prpLoad.Counters.SimplePropNormalMissing;
			simplePropNormalNoKey += prpLoad.Counters.SimplePropNormalNoKey;
			simplePropMetallicResolved += prpLoad.Counters.SimplePropMetallicResolved;
			simplePropMetallicMissing += prpLoad.Counters.SimplePropMetallicMissing;
			simplePropMetallicNoKey += prpLoad.Counters.SimplePropMetallicNoKey;
			terrainRepetitionDefaulted += prpLoad.Counters.TerrainRepetitionDefaulted;
		}

		// Extra parts of a multi-part 117 prop document get their model index after the per-file
		// slots, so models[i] stays prop file i and no other prop's FileIndex moves.
		foreach ((int fileIndex, PropModel extraModel, CfgPartSlot extraSlot) in cfgExtraModels)
		{
			int modelIndex = models.Count;
			models.Add(extraModel);
			cfgPartSlots[fileIndex].Add(extraSlot with { ModelIndex = modelIndex });
		}

		Console.WriteLine($"props    PropGrid {scene.PropFiles.Count} prop file(s), {descriptors} descriptor(s), {meshes} .rdm mesh(es), {scene.PropInstances.Count:N0} instance(s)");
		// The shipped .ifo bounds of every model, compared with the mesh bounds (DeepSeek 00a3edb; consumer NOT traced).
		ReportModelInfo(source, models);
		// Engine request rule (BN re-check of 0x141e91ed0, 2026-11-30): the resolver always requests the
		// declared descriptor AND a .brp companion, with no "only when absent" condition. What each of the
		// two files is for beyond being requested is not shown by the code (INFERRED: IslandFileAudit
		// calls the .brp a binary prop document). The viewer instead resolves one descriptor with .prp
		// preferred and reads a .brp only when it is the descriptor itself (the probe-grid path reads .brp
		// separately), so this stage is APPROXIMATE, not the engine's two-request behaviour.
		Log.Omission("RO-PROP-COMPANION", "prop.companion",
			$"prop descriptor stage: requests follow the engine's resolver 0x141e91ed0 (declared descriptor kind 0 + .brp companion kind 1, both traced as model/resolve and model/companion); {brpOnlyProps:N0} prop(s) of {scene.PropFiles.Count:N0} ship only the companion. The companion's bytes are not consumed when the .prp ships (what the engine reads from it is not traced), so this stage stays APPROXIMATE");
		if (!DescriptorSubstitutionsDropped.IsEmpty)
		{
			Log.Omission("RO-PROP-DESCRIPTOR-RULE", "prop.descriptor-rule",
				$"{DescriptorSubstitutionsDropped.Count:N0} prop request(s) the removed viewer rule 'open the same-stem .prp' answered differently from the engine resolver (not drawn: the engine requests a declared .brp as kind 0 into its text prop loader 0x141f04220, which finds no Prop root and reads no MeshFileName, so it has no display mesh either - INFERRED, docs/anno1800/engine/ANNO1800-FILE-TYPE-ENGINE-MAP.md section 5): " + string.Join("; ", DescriptorSubstitutionsDropped));
		}
		if (cfgDocuments > 0)
		{
			// Anno 117 config companion: the request rule is NOT traced in Anno117.exe. Binary Ninja's
			// indexed string list cannot be used to prove absence: it does not index UTF-16 paths (0 hits
			// for "effects/water" where a Ghidra byte search finds 9 on Anno 1800). No resolver was
			// located, and the Anno 117 Ghidra project is missing on disk, so the 117 byte search is
			// blocked. The install ships 19,469 .bfg beside 19,444 .cfg (archive inventory, 2026-11-30),
			// which is consistent with a companion request but does not prove one. The viewer reads the
			// text .cfg only; what the .bfg additionally carries is INFERRED at most (IslandFileAudit
			// calls it a binary config).
			Log.Omission("RO-CFG-COMPANION", "cfg.companion",
				$"117 model config stage: whether the engine requests a .bfg companion beside the .cfg is UNKNOWN (no resolver traced in Anno117.exe; the 117 Ghidra project is missing and BN does not index UTF-16 strings, so absence is not established; the install ships 19,469 .bfg beside 19,444 .cfg). The viewer reads {cfgDocuments:N0} text .cfg document(s) and never requests a companion, so any companion data stays unread");
		}
		if (cfgDocuments > 0)
		{
			Console.WriteLine($"props    117 prop documents: {cfgDocuments} .cfg ({cfgParts} MODEL/DECAL part(s) -> {cfgDrawModels} draw model(s)), {cfgFbxReferences} .fbx reference(s) named by these documents -> {cfgFbxResolved} sibling .rdm resolved, {cfgFbxMissing} NOT FOUND; {cfgDecalParts} terrain decal(s), {cfgNestedParts} nested PROP/FILE part(s), {cfgInvisibleParts} start-invisible, {cfgCutoutParts} cutout volume(s), {cfgNoUvParts} without UV, {cfgUntexturedParts} with no texture key");
			Console.WriteLine($"props    117 mesh rule: a MODEL <FileName> names the authoring .fbx; the cooked mesh is the same directory, same stem, extension .rdm (LodSibling). The ladder is <stem>.rdm = level 0 and <stem>_lod1.rdm..<stem>_lod4.rdm = levels 1..4 (117 does not ship 1800's <stem>_lod0.rdm); {cfgLevelMeshes} coarser level file(s) decode for this island's {cfgDrawModels} draw model(s)");
			Console.WriteLine($"props    117 materials: {cfgDiffuseBound} cModelDiffTex resolved, {cfgDiffuseMissing} NOT FOUND, {cfgNormalBound} cModelNormalTex bound, {cfgMetallicBound} cModelMetallicTex bound; the model-effect rule (ALPHA_REF 0.3, DIFFUSE_ENABLED=0 -> (0.5,0.5,0.5,1), glow) is the same projection the placement path binds");
		}
		Console.WriteLine($"props    Terrain-effect cPropNormalTex: {terrainPropNormalResolved} resolved, {terrainPropNormalMissing} NOT FOUND (prop_terrain.fx:388,405-412; same tangent frame as SimplePBR)");
		Console.WriteLine($"props    Plant foliage mask (COLOR(0).x, prop_plant.fx:351,578): {plantMaskMeshes} Plant mesh(es) carry it, {plantNoMaskMeshes} do not (their colour multiplies every pixel)");
		Console.WriteLine($"props    Plant-effect cPropNormalTex (NORMAL_MAP_ENABLED=1): {plantPropNormalResolved} resolved, {plantPropNormalMissing} NOT FOUND (prop_plant.fx:452-454,583-595; un-negated tangents)");
		Console.WriteLine($"props    SimplePBR cModelNormalTex (NORMAL_ENABLED=1): {simplePropNormalResolved} resolved, {simplePropNormalMissing} NOT FOUND, {simplePropNormalNoKey} enabled with no cModelNormalTex (model_common.fxh:392-460; xy normal, b glow, a gloss)");
		Console.WriteLine($"props    SimplePBR cModelMetallicTex (METALLIC_TEX_ENABLED=1): {simplePropMetallicResolved} resolved, {simplePropMetallicMissing} NOT FOUND, {simplePropMetallicNoKey} enabled with no cModelMetallicTex (compiled psProp 03_psProp.asm:361-386; R metallic, A AO)");
		Console.WriteLine($"props    terrain material: {terrainMaterialResolved} Terrain prop(s) with ENABLE_TERRAIN_MATERIAL map cPropTerrainDiffuseTex/NormalTex tri-planar at PositionWS / cTerrainTexRepetition and keep an 8x high-pass of their own diffuse (prop_terrain.fx:416-491)");
		if (terrainRepetitionDefaulted > 0)
		{
			Console.WriteLine($"default  terrain material: {terrainRepetitionDefaulted} prop(s) omit cTerrainTexRepetition; the effect's declared default 4.0 (prop_terrain.fx:136-143) is used");
		}
		foreach (string line in terrainMaterialMissing)
		{
			Console.WriteLine($"NOT FOUND  terrain material texture {line}; the prop keeps its own diffuse");
		}
		long instanceVertices = 0;
		long instanceTriangles = 0;
		foreach (IslandPropInstance instance in scene.PropInstances)
		{
			if (instance.FileIndex >= 0 && instance.FileIndex < models.Count)
			{
				instanceVertices += models[instance.FileIndex].Mesh.Vertices.Length;
				instanceTriangles += models[instance.FileIndex].Mesh.Indices.Length / 3;
			}
		}
		Console.WriteLine($"props    {models.Sum(m => m.Mesh.Vertices.Length):N0} unique vertices / {models.Sum(m => m.Mesh.Indices.Length / 3):N0} triangles; instance-weighted {instanceVertices:N0} vertices / {instanceTriangles:N0} triangles");
		Console.WriteLine($"props    diffuse {diffuseResolved} resolved, {diffuseMissing} missing (psd -> <stem>_0.dds), {diffuseDisabled} DIFFUSE_ENABLED=0 (the model shader's 0.5 constant, texture not sampled)");
		if (propsWithoutMaterial > 0)
		{
			Console.WriteLine($"RenderOmission  props without a material: {propsWithoutMaterial} .prp descriptor(s) declare no <Material>; the neutral white, opaque, single-sided record is bound (there is no shipped material to read)");
		}
		Console.WriteLine($"props    material index: {materialIndexBound} prop(s) bound a non-zero mesh-instance material, {materialIndexOutOfRange.Count} out of range");
		int tinted = models.Count(m => m.UseTerrainTint);
		Console.WriteLine($"props    AlwaysVisible: {models.Count(m => m.AlwaysVisible)} of {models.Count} prop-grid model(s) set it, so the distance and screen-size culls skip them (0x141e50380 bAllowCull)");
		int plantTinted = models.Count(m => m.UseTerrainTint && string.Equals(m.Type, "Plant", StringComparison.Ordinal));
		Console.WriteLine($"props    terrain tint: {tinted} prop(s) multiply by the island tint map ({plantTinted} Plant, i.e. trees/bushes, at cTerrainTintIntensity prop_plant.fx:473-490; the rest Terrain, prop_terrain.fx:564-568)");
		int grassModels = models.Count(m => string.Equals(m.Type, "Grass", StringComparison.Ordinal));
		if (grassModels > 0)
		{
			// The Type=Grass family is drawn with the shipped prop_grass effect when its .fxo variant
			// resolves; the count of meshes that actually took it, and of those that did not, is
			// printed by Dx12Viewer.PropGrassEffect.cs once the family is loaded (it needs the device
			// and the archive source, which do not exist here).
			Console.WriteLine($"props    {grassModels} Grass prop(s) (<Type>Grass</>): drawn with the shipped prop_grass.fx effect where its .fxo variant matches (PropGrassEffect.cs), otherwise with the model shader");
		}
		Console.WriteLine("RenderOmission  prop shading: the Plant wind and air-quality terms are not applied (the edge fade, cutout * 0.25, foliage mask, Plant/Terrain .prp normal maps and the model-family glow are); the Terrain effect's grit overlay and terrain-normal blend are applied, but the grit map is read with a wrap sampler instead of cLinearMirrorSampler (identical inside the island). The prop diffuse mip chain is the shipped DDS chain, not a rebuild: 279/279 prop uploads on moderate_3rdparty06_01 took the shipped-level path (docs/audit/READER-DDS-2026-11-10.md §6). Terrain material pages are the ones that decode mip 0 and rebuild a 2x2 box chain (TerrainMaterialColors.cs:321, Terrain.cs:603-650)");
		foreach (string line in materialIndexOutOfRange)
		{
			Console.WriteLine($"NOT FOUND  {line}");
		}
		IReadOnlyList<IslandPropInstance> instances = AdaptInstancesToTerrainHeight(scene, source, profile);

		// A 117 prop document may carry several MODEL/DECAL parts, each with its own
		// ORIENTATION_TRANSFORM inside the object. The engine draws each part at that composed
		// transform, so one PropGrid instance becomes one draw instance per part model. A document
		// with a single part at the identity keeps its instance object unchanged (no re-normalise, no
		// drift), which is every 1800 prop and most 117 ones.
		if (cfgPartSlots.Count > 0)
		{
			List<IslandPropInstance> expanded = new(instances.Count + cfgExtraModels.Count);
			foreach (IslandPropInstance instance in instances)
			{
				if (instance.FileIndex < 0 || !cfgPartSlots.TryGetValue(instance.FileIndex, out List<CfgPartSlot>? slots))
				{
					expanded.Add(instance);
					continue;
				}
				if (slots.Count == 1 && slots[0].ModelIndex == instance.FileIndex && slots[0].IsIdentity)
				{
					expanded.Add(instance);
					continue;
				}
				Vector3 instanceScale = new(instance.Scale.X, instance.Scale.Y, instance.Scale.Z);
				foreach (CfgPartSlot slot in slots)
				{
					Vector3 local = Vector3.Transform(slot.Position * instanceScale, instance.Rotation);
					Vector3 partScale = instanceScale * slot.Scale;
					expanded.Add(new IslandPropInstance(
						slot.ModelIndex,
						new Float3(instance.Position.X + local.X, instance.Position.Y + local.Y, instance.Position.Z + local.Z),
						Quaternion.Normalize(slot.Rotation * instance.Rotation),
						new Float3(partScale.X, partScale.Y, partScale.Z),
						instance.Color,
						instance.AdaptTerrainHeight));
				}
				cfgInstanceExpansions++;
			}
			instances = expanded;
		}
		if (cfgDocuments > 0)
		{
			cfgInstances = instances.Count;
			Console.WriteLine($"props    117 instances: {cfgInstances:N0} draw instance(s) from {scene.PropInstances.Count:N0} PropGrid instance(s) ({cfgInstanceExpansions:N0} instance(s) expanded into their document's part models)");
		}

		// Static placements (gamedata AreaManagerData) resolved through the shipped assets.xml ->
		// .cfg MODEL/MATERIAL -> .rdm chain. They reuse the prop draw path, so the same PSO and vertex
		// layout carry the building geometry; the placement's own Position and Direction are the
		// transform. Each MODEL binds its own <Materials> entry, selected by the mesh instance's
		// material index (meshInfo+0x08) — the same rule the .prp path uses.
		PlacementResult placement = LoadPlacements(scene, profile, source, instances, models, materialIndexOutOfRange);
		instances = placement.Instances;
		Dictionary<int, IslandPlacementInstance> placementOrigins = placement.Origins;
		foreach (string line in cfgMissingMesh)
		{
			Console.WriteLine($"NOT FOUND  prop mesh {line}");
		}
		if (unresolved.Count > 0)
		{
			Console.WriteLine($"NOT FOUND  props: {unresolved.Count} unresolved");
			foreach (string line in unresolved)
			{
				Console.WriteLine($"           {line}");
			}
		}
		// End of asset loading: the per-process .rdm decode aggregate (attempts, failures, and the
		// failure count per reason kind — every kind was printed as a labelled 'rdm skip' line).
		RdmMesh.ReportSkipSummary();

		// The island's reference list, not just the PropGrid: a resource a shipped document names
		// and the install does not hold. Deduped by path across islands so one missing atlas does
		// not print once per island.
		foreach (string resource in scene.PropUnresolved)
		{
			if (ReportedUnresolvedResources.Add(resource))
			{
				Log.NotFound("NF-PROP-RESOURCE", "prop-resource:" + resource,
					$"prop resource {resource} is named by the island's shipped documents and is not present in this data source");
			}
		}
		// prop_sets.xml is recorded per island. The set is read with the engine's own element order
		// (CPropSet::Load 0x141e03c50), so its sections, radii, threshold pairs and props are visible;
		// what is still missing is the scatter that consumes them (the GPU compute pass
		// data/shaders/fx/prop_generate.fx), whose CPU parameter block was not recovered. Print the
		// inventory, then the gap, so the data is visible instead of silently unused.
		IslandVegetationPropSet vegetation = scene.Vegetation;
		if (vegetation.Name == null)
		{
			Log.Omission("RO-PROP-SET", "vegetation-prop-set",
				"the island declares no VegetationPropSetName; no vegetation set is selected");
		}
		else
		{
			ReportVegetationSet(vegetation, scene);
		}

		foreach (IslandPropInstance instance in instances)
		{
			if (instance.FileIndex >= 0 && instance.FileIndex < models.Count)
			{
				PropModel model = models[instance.FileIndex];
				Vector3 size = model.Mesh.BoundsMax - model.Mesh.BoundsMin;
				Log.Trace("prop", "instance", instance.AdaptTerrainHeight ? "adapt" : "fixed", model.DeclaredPath,
					detail: FormattableString.Invariant($"pos {instance.Position.X:0.###} {instance.Position.Y:0.###} {instance.Position.Z:0.###}; scale {instance.Scale.X:0.####} {instance.Scale.Y:0.####} {instance.Scale.Z:0.####}; mesh {size.X:0.###} {size.Y:0.###} {size.Z:0.###}; meshMinY {model.Mesh.BoundsMin.Y:0.###}"));
			}
		}
		(Vector3? grassTint, string? grassTintSource) = ReadAmbientTint(scene, source, "GrassTint");
		(Vector3? leafTint, _) = ReadAmbientTint(scene, source, "LeafTint");
		(Vector3? trunkTint, _) = ReadAmbientTint(scene, source, "TrunkTint");
		return new PropScene
		{
			Models = models,
			Instances = instances,
			Unresolved = unresolved,
			PlacementOrigins = placementOrigins,
			CutoutVolumes = placement.CutoutVolumes,
			AmbientPath = scene.Ambient.Path,
			GrassTint = grassTint,
			GrassTintSource = grassTintSource,
			LeafTint = leafTint,
			TrunkTint = trunkTint,
			Scatter = scene.Vegetation.Set is { } scatterSet && vegetationModels != null
				? new VegetationScatterInput(scatterSet, vegetationModels, staticPropInstances, scene.MaterialSet.Materials, scene.MaterialSet.Name)
				: null,
		};
	}

	/// <summary>
	/// <c>&lt;GrassTint&gt;</c> from the island's own ambient document, the value <c>cbPerFrame
	/// cGrassTint</c> carries (<c>constants.fxh:206</c>, read at <c>prop_terrain_object.fxh:181</c>).
	///
	/// <para>
	/// The document is the one <see cref="IslandAmbient"/> already resolved for this island, so this is
	/// one archive read, not a second ambient parse. The element is an <c>&lt;r&gt;/&lt;g&gt;/&lt;b&gt;
	/// </c> block like <c>&lt;LeafTint&gt;</c>/<c>&lt;TrunkTint&gt;</c> and ships in only 3 of the 116
	/// ambient documents (<c>colony_02_scenario02.xml</c>, <c>colony_02_movie_city_test_oliver.xml</c>,
	/// <c>south_america_caribic_ggj.xml</c>), so most islands get null here and the grass path reports
	/// the gap; nothing is substituted.
	/// </para>
	/// </summary>
	private static (Vector3? Tint, string? Source) ReadAmbientTint(IslandScene scene, IGameDataSource source, string tag)
	{
		if (scene.Ambient.Path is not { } path || !source.TryFind(path, out _))
		{
			return (null, null);
		}
		string text = Encoding.UTF8.GetString(source.Read(path));
		Match match = Regex.Match(text, "<" + tag + @">\s*<r>([^<]*)</>\s*<g>([^<]*)</>\s*<b>([^<]*)</>", RegexOptions.CultureInvariant);
		if (!match.Success)
		{
			return (null, path);
		}
		if (float.TryParse(match.Groups[1].Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float r)
			&& float.TryParse(match.Groups[2].Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float g)
			&& float.TryParse(match.Groups[3].Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float b))
		{
			return (new Vector3(r, g, b), path);
		}
		Console.WriteLine($"NOT FOUND  {path} <{tag}> is not three numbers; the tint is not applied");
		return (null, path);
	}

	/// <summary>
	/// Prints the island's vegetation set as the engine's reader sees it, then the one line that says
	/// what is still missing.
	///
	/// <para><b>What is read.</b> <c>CPropSet::Load</c> 0x141e03c50 binds the set's three sections
	/// <c>Large</c>/<c>Medium</c>/<c>Small</c> (name table 0x1451fa138) and the section reader
	/// 0x141e03a00 reads <c>Radius</c>, <c>ThresholdMin</c>, <c>ThresholdMax</c>,
	/// <c>VegetateThresholdMin</c>, <c>VegetateThresholdMax</c> and every <c>Prop</c> child through
	/// 0x141e03950 — see <see cref="PropSetDocument"/> for the field offsets.</para>
	///
	/// <para><b>The ground-type link.</b> The set's <c>&lt;GroundType&gt;</c> name is not a terrain
	/// material id: the document's <c>&lt;GroundTypes&gt;</c> list is the vocabulary, and the scatter
	/// takes the dominating terrain material at a candidate position and asks which of those names the
	/// material declares. The material set ships exactly that field — a material set's
	/// <c>&lt;Material&gt;&lt;GroundType&gt;</c> (<c>IslandMaterial.GroundType</c>, read from
	/// <c>data/config/engine/material_sets/&lt;set&gt;.xml</c>) — and <c>0x141eff7d0</c> is the code
	/// that resolves each material's name to an index in the document's <c>&lt;GroundTypes&gt;</c>
	/// vector (<c>+0x40</c> of the document object): it walks the material records (stride
	/// <c>0x120</c>, ground-type string at <c>+0xb0</c>) and stores one index per material at
	/// <c>+0x50</c> of the per-material record, with the set pointer at <c>+0x48</c>. So a ground type
	/// with no matching material is reachable here from data alone, and is reported.</para>
	/// </summary>
	private static void ReportVegetationSet(IslandVegetationPropSet vegetation, IslandScene scene)
	{
		string listed = vegetation.Listed ? "lists it" : "does not list it";
		string key = "vegetation-prop-set:" + vegetation.Name;
		if (vegetation.Set is not { } set)
		{
			Log.Omission("RO-PROP-SET", key,
				$"vegetation set '{vegetation.Name}' (prop_sets.xml {listed}) could not be read as a <PropSet>: the document has no <PropSet><Name>{vegetation.Name}</>, so no section, radius, threshold or prop is available and nothing can be scattered");
			return;
		}

		int noFile = 0;
		int noGroundType = 0;
		int noScale = 0;
		int adapt = 0;
		int vegetate = 0;
		foreach (PropSetProp prop in set.Sections.SelectMany(section => section.Props))
		{
			noFile += string.IsNullOrEmpty(prop.FileName) ? 1 : 0;
			noGroundType += string.IsNullOrEmpty(prop.GroundType) ? 1 : 0;
			noScale += prop.MinScaleFactor == null || prop.MaxScaleFactor == null ? 1 : 0;
			adapt += prop.AdaptTerrainHeight ? 1 : 0;
			vegetate += prop.Vegetate ? 1 : 0;
		}
		Console.WriteLine(
			$"props    vegetation set '{set.Name}' ({vegetation.PropSetsFile}) {set.Sections.Count} section(s), {set.PropCount} prop(s), "
			+ $"{set.GroundTypes.Count} <GroundTypes> entr(ies); {adapt} prop(s) AdaptTerrainHeight, {vegetate} <Vegetate>; "
			+ $"{noGroundType} without <GroundType>, {noScale} without a complete MinScaleFactor/MaxScaleFactor");
		foreach (PropSetSection section in set.Sections)
		{
			string bands = section.VegetateThresholdMin is { } vmin && section.VegetateThresholdMax is { } vmax
				? FormattableString.Invariant($"[{vmin:0.###}, {vmax:0.###}]")
				: "absent";
			string groups = string.Join(", ", section.Props
				.GroupBy(prop => string.IsNullOrEmpty(prop.GroundType) ? "(none)" : prop.GroundType!, StringComparer.Ordinal)
				.OrderByDescending(group => group.Count())
				.ThenBy(group => group.Key, StringComparer.Ordinal)
				.Select(group => FormattableString.Invariant($"{group.Key} {group.Count()}")));
			string radius = section.Radius is { } r ? FormattableString.Invariant($"{r:0.###}") : "absent";
			string band = section.ThresholdMin is { } tmin && section.ThresholdMax is { } tmax
				? FormattableString.Invariant($"[{tmin:0.###}, {tmax:0.###}]")
				: "absent";
			string[] ranges = section.Props
				.Where(prop => prop.MinScaleFactor is { } && prop.MaxScaleFactor is { })
				.Select(prop => FormattableString.Invariant($"{prop.MinScaleFactor:0.###}..{prop.MaxScaleFactor:0.###}"))
				.Distinct(StringComparer.Ordinal)
				.ToArray();
			string scales = ranges.Length switch
			{
				0 => "none",
				1 => ranges[0],
				_ => FormattableString.Invariant($"varies ({ranges.Length} ranges)"),
			};
			Console.WriteLine(
				$"props    vegetation set {section.Name}: Radius {radius} Threshold {band} VegetateThreshold {bands}  "
				+ $"{section.Props.Count} prop(s) {(groups.Length == 0 ? "(no <Prop>)" : "(" + groups + ")")}  scale {scales}");
		}
		// The ground-type link, from the island's own material set. A material that declares no
		// <GroundType> is not a miss: the shipped sets leave it empty on every material the scatter
		// must not touch.
		IReadOnlyList<IslandMaterial> materials = scene.MaterialSet.Materials;
		int declared = materials.Count(material => !string.IsNullOrEmpty(material.GroundType));
		Console.WriteLine(
			$"props    vegetation set ground types: the material set '{scene.MaterialSet.Name}' declares a <GroundType> on {declared}/{materials.Count} material(s)");
		foreach (string groundType in set.Sections
			.SelectMany(section => section.Props)
			.Select(prop => prop.GroundType)
			.Where(type => !string.IsNullOrEmpty(type))
			.Select(type => type!)
			.Distinct(StringComparer.Ordinal)
			.Order(StringComparer.Ordinal))
		{
			List<int> ids = materials
				.Where(material => string.Equals(material.GroundType, groundType, StringComparison.Ordinal))
				.Select(material => material.Id)
				.Order()
				.ToList();
			int props = set.Sections.SelectMany(section => section.Props)
				.Count(prop => string.Equals(prop.GroundType, groundType, StringComparison.Ordinal));
			Console.WriteLine(
				ids.Count == 0
					? $"props    vegetation ground type {groundType}: {props} prop(s), but no material of '{scene.MaterialSet.Name}' declares it, so this ground type has no surface to scatter on"
					: $"props    vegetation ground type {groundType}: {props} prop(s) on material id(s) {string.Join(",", ids)}");
		}
		if (noFile > 0)
		{
			Console.WriteLine($"NOT FOUND  vegetation prop: {noFile} <Prop> element(s) of set '{set.Name}' declare no <FileName>, so no .prp can be instantiated for them (0x141e03950 reads FileName at +0x00)");
		}

		Console.WriteLine(
			$"props    vegetation set '{vegetation.Name}' (prop_sets.xml {listed}): scattered on the GPU at device start by the shipped "
			+ "data/shaders/fx/prop_generate.fx techniques per 8-WS chunk (Dx12Viewer.ShippedPropGenerate.cs; inputs docs/anno1800/scene/CBPROPGENERATE-RECOVERY-2026-11-12.md), "
			+ "then placed by the CPU step of FUN_141f02fa0 (GeneratedPropPlacement); a run without a device (--dump-props) does not scatter");
	}

	/// <summary>
	/// Applies <c>AdaptTerrainHeight</c> as far as a CPU pass without a bound height texture can:
	/// each flagged instance is translated so the <b>mesh's lowest local vertex</b> — its ground
	/// contact, wherever the pivot happens to be — sits at the terrain height sampled at the
	/// instance's origin.
	///
	/// <para><b>What the engine does.</b> <c>prop_simple_pbr.fx:145-152</c> builds
	/// <c>positionWS = RotateWithQuaternion(local * scale, rotation) + propPosition</c>, then for
	/// <c>adaptTerrainHeight &gt; 0</c> sets <c>positionWS.y = AdaptPropToTerrainHeight(positionWS,
	/// propPosition.y, positionY_OS)</c>. That adds <c>positionY_OS</c>, then
	/// <c>AdjustToTerrainHeight</c> (<c>data/shaders/include/functions_terrain.fxh:295-303</c>) returns
	/// <c>y + (h − propPosition.y)</c>, so the final vertex Y is
	/// <c>rotatedLocalY + positionY_OS + h</c>: the stored <c>Position.y</c> is replaced by the sampled
	/// height <b>per vertex</b>, using that vertex's own XZ.</para>
	///
	/// <para><b>What this does.</b> It loads the island's coarse height field, reports the map and its
	/// texel scale, and returns the instances unchanged: the colour and shadow vertex shaders displace
	/// each vertex (<c>prop_simple_pbr.fx:148-152</c> and <c>:285-289</c>). Displacing here as well
	/// would apply the snap twice. The per-instance object-space pivot offset <c>positionY_OS</c>
	/// (<c>prop_simple_pbr.fx:142</c>) has no recovered producer and is 0, which is printed as a
	/// <c>RenderOmission</c>.</para>
	///
	/// <para><b>Why the lowest vertex and not the pivot.</b> The shipped placement agrees: on this island
	/// most of the flagged props (trees, bushes, grass, clouds) have a pivot at their base, so their
	/// authored <c>Position.y</c> already equals this sampler's value to ~1 mm — the run prints how many
	/// instances are in that class. The rock and underwater meshes are the ones whose pivot is not their
	/// base; for them the pivot-plane rule lifted the whole mesh into the air (visible at 4K), which is
	/// what this rule fixes.</para>
	///
	/// <para>Instances without the flag are passed through untouched (the same object, so their
	/// transform is byte-identical). An instance whose origin has no sample — outside the map, or no
	/// map at all — is left at its stored Y and counted, as is one whose mesh has no decoded vertices
	/// or a non-finite transform.</para>
	/// </summary>
	private static IReadOnlyList<IslandPropInstance> AdaptInstancesToTerrainHeight(IslandScene scene, IGameDataSource source, GameProfile profile)
	{
		int adapted = scene.PropInstances.Count(instance => instance.AdaptTerrainHeight);
		if (adapted == 0)
		{
			return scene.PropInstances;
		}

		PropTerrainHeightField? field = PropTerrainHeightField.Load(source, profile, scene.BundlePath, out string status);
		if (field == null)
		{
			Console.WriteLine($"NOT FOUND  prop terrain height: {status}");
			Console.WriteLine($"RenderOmission  prop terrain height: {adapted} instance(s) have AdaptTerrainHeight=True; the engine snaps the base to the terrain per vertex (AdjustToTerrainHeight, data/shaders/include/functions_terrain.fxh:295-303) and the viewer has no sampleable height field for this island, so all {adapted} keep their stored Y");
			return scene.PropInstances;
		}
		// The colour pass displaces each vertex (prop_simple_pbr.fx:148-152). Doing it here as well
		// would apply the snap twice. positionY_OS stays 0: data3.y has no recovered producer.
		Console.WriteLine($"props    terrain height {field.Map.Width}x{field.Map.Height} from {PropTerrainHeightField.MapTag} in {status}; {CoarseHeightSampler.TexelsPerWorldUnit:0.##} texel(s) per world unit, world extent {field.WorldExtentX:0.###} x {field.WorldExtentZ:0.###}");
		Console.WriteLine($"props    AdaptTerrainHeight {adapted} instance(s): per vertex in the prop vertex shader (prop_simple_pbr.fx:148-152 calls AdjustToTerrainHeight, functions_terrain.fxh:295-303), sampling {PropTerrainHeightField.MapTag} at each vertex XZ");
		Console.WriteLine("RenderOmission  prop terrain height: positionY_OS (prop_simple_pbr.fx:142, instance data3.y) has no recovered producer; the vertex shader adds 0");
		Console.WriteLine("RenderOmission  prop terrain height: positionY_OS is 0 in the shadow vertex shader too (prop_simple_pbr.fx:279, vsPropShadow). The shadow pass displaces with the same AdaptPropToTerrainHeight as the colour pass (prop_simple_pbr.fx:285-289)");
		return scene.PropInstances;

	}

	/// <summary>
	/// The declared prop document through the engine's model resolver (<see cref="EngineModelResolver"/>): the
	/// declared file (kind 0), else its companion (kind 1) when only that ships. The former viewer rule
	/// "open the same-stem .prp" is removed; every request it would have answered differently is listed in
	/// <see cref="DescriptorSubstitutionsDropped"/> and reported, not drawn.
	/// </summary>
	internal static string? ResolveDescriptor(IGameDataSource source, string declared, out string reason)
	{
		ModelResolution r = EngineModelResolver.Resolve(TextureGame, declared, candidate => source.TryFind(candidate, out _));
		Log.Trace("model", "resolve", r.Status.ToString(), declared, detail: r.Trace, caller: "PropModels.ResolveDescriptor");
		if (r.Companion != null)
		{
			Log.Trace("model", "companion", r.CompanionShips ? "ok" : "MISS", r.Companion, detail: "kind 1 request beside " + declared, caller: "PropModels.ResolveDescriptor");
		}
		string normal = declared.Replace('\\', '/');
		string stemPrp = normal[..^Path.GetExtension(normal).Length] + ".prp";
		if (!string.Equals(stemPrp, normal, StringComparison.OrdinalIgnoreCase) && !string.Equals(r.Path, stemPrp, StringComparison.OrdinalIgnoreCase) && source.TryFind(stemPrp, out _))
		{
			DescriptorSubstitutionsDropped.Add($"{declared} (the removed viewer rule opened {stemPrp}; the engine resolver opens {r.Path ?? "nothing"})");
		}
		reason = r.Found ? "" : "descriptor NOT FOUND: " + r.Trace;
		return r.Path;
	}

	/// <summary>Requests the removed "prefer &lt;stem&gt;.prp" viewer rule would have answered differently (printed per load).</summary>
	internal static readonly System.Collections.Concurrent.ConcurrentBag<string> DescriptorSubstitutionsDropped = new();

	/// <summary>
	/// A stable fingerprint of a placement part's material list, used to decide whether two parts that
	/// name the same <c>.rdm</c> can share one GPU mesh. The transform deliberately does not take part:
	/// it lives on the instance.
	/// </summary>
	/// <summary>
	/// The per-instance colour from a <c>.prp</c> <c>&lt;Colors&gt;</c> palette. The engine chooses one
	/// authored entry per instance at random; its seed is not recovered, so the viewer picks by hashing
	/// the instance's world position (uniform over the authored entries, INFERRED).
	/// </summary>
	internal static Vector4 PaletteColor(IReadOnlyList<Vector3> palette, Float3 position, Vector4 fallback)
	{
		if (palette.Count == 0)
		{
			return fallback;
		}
		uint hash = 2166136261u;
		hash = (hash ^ BitConverter.SingleToUInt32Bits(position.X)) * 16777619u;
		hash = (hash ^ BitConverter.SingleToUInt32Bits(position.Y)) * 16777619u;
		hash = (hash ^ BitConverter.SingleToUInt32Bits(position.Z)) * 16777619u;
		Vector3 chosen = palette[(int)(hash % (uint)palette.Count)];
		return new Vector4(chosen.X, chosen.Y, chosen.Z, fallback.W);
	}

	private static string MaterialKey(PlacementPart part)
	{
		IReadOnlyList<PropMaterial>? propSources = part.PropSourceMaterials;
		if (part.Materials.Count == 0 && propSources is not { Count: > 0 })
		{
			return "";
		}
		StringBuilder builder = new();
		foreach (ObjectMaterial material in part.Materials)
		{
			builder.Append(material.DiffusePath).Append('\u0001')
				.Append(material.NormalPath).Append('\u0001')
				.Append(material.MetallicPath).Append('\u0001')
				.Append(material.DiffuseColor.X.ToString("R", CultureInfo.InvariantCulture)).Append(',')
				.Append(material.DiffuseColor.Y.ToString("R", CultureInfo.InvariantCulture)).Append(',')
				.Append(material.DiffuseColor.Z.ToString("R", CultureInfo.InvariantCulture)).Append('\u0001')
				.Append(material.DiffuseEnabled).Append(material.NormalEnabled).Append(material.Cutout)
				.Append('\u0002');
		}
		// A .prp part binds its shipped record, not the projection, so the flags the projection drops
		// take part in the key: two parts naming the same .rdm may not share one draw model when they
		// differ only in DOUBLE_SIDED/cShadowAlphaRef/ENABLE_TERRAIN_MATERIAL/cTerrainTexRepetition/
		// cNormalSkirtHeight/cUseTerrainGrit/cAdaptToTerrainNormal.
		if (propSources != null)
		{
			foreach (PropMaterial source in propSources)
			{
				builder.Append('\u0003')
					.Append(source.DoubleSided)
					.Append(source.ShadowAlphaRef?.ToString("R", CultureInfo.InvariantCulture))
					.Append(source.TerrainMaterial)
					.Append(source.TerrainRepetition?.ToString("R", CultureInfo.InvariantCulture))
					.Append(source.NormalSkirtHeight.ToString("R", CultureInfo.InvariantCulture))
					.Append(source.UseTerrainGrit)
					.Append(source.AdaptToTerrainNormal)
					.Append('\u0004');
			}
		}
		return builder.ToString();
	}

	/// <summary>
	/// The part of <paramref name="mesh"/> that binds one material: the mesh itself when that is all of it,
	/// otherwise a derived mesh over those index slices (the vertex buffer is shared). Null when no
	/// instance binds the material, which a coarser level can do when it merged or dropped a part.
	/// </summary>
	private static RdmMesh? SliceForMaterial(RdmMesh mesh, int materialIndex)
	{
		List<RdmMesh.RdmMeshInstance> records = mesh.Instances.Where(instance => instance.MaterialIndex == materialIndex).ToList();
		if (records.Count == 0)
		{
			return null;
		}
		if (records.Count == mesh.Instances.Count && records[0].StartIndex == 0 && records.Sum(record => record.IndexCount) == mesh.Indices.Length)
		{
			return mesh;
		}
		uint[] slice = new uint[records.Sum(record => record.IndexCount)];
		List<RdmMesh.RdmMeshInstance> rebased = new(records.Count);
		int at = 0;
		foreach (RdmMesh.RdmMeshInstance record in records)
		{
			Array.Copy(mesh.Indices, record.StartIndex, slice, at, record.IndexCount);
			rebased.Add(new RdmMesh.RdmMeshInstance(at, record.IndexCount, record.MaterialIndex));
			at += record.IndexCount;
		}
		return new RdmMesh
		{
			Format = mesh.Format,
			ModelName = mesh.ModelName,
			// The .rdm header bounds cover the whole mesh; the slice's own bounds are not separately
			// declared in the file, so the shipped bounds are kept (a conservative superset for culling).
			BoundsMin = mesh.BoundsMin,
			BoundsMax = mesh.BoundsMax,
			Vertices = mesh.Vertices,
			RawVertices = mesh.RawVertices,
			RawStride = mesh.RawStride,
			Indices = slice,
			MaterialIndex = materialIndex,
			Instances = rebased,
			HasUv = mesh.HasUv,
		};
	}

	/// <summary>
	/// Anno 117's mesh ladder. The document names the authoring <c>.fbx</c>; the cooked meshes are the
	/// same-stem <c>.rdm</c> (level 0) and <c>&lt;stem&gt;_lod1.rdm</c> … <c>&lt;stem&gt;_lod4.rdm</c>
	/// (levels 1..4). Measured over the shipped archive: 481 of 481 <c>.fbx</c> references in the 603
	/// prop documents resolve to a sibling <c>.rdm</c>, and <c>_lod0.rdm</c> exists for none of them —
	/// 117 does not use Anno 1800's <c>&lt;stem&gt;_lod0.rdm</c> anchor. A 117 stem that already ends
	/// in <c>_lod0</c> (the shipped mountain element) keeps the anchor before that suffix, which is the
	/// same arithmetic 1800's <c>PropLod.LevelPath</c> does.
	/// </summary>
	private static string? CfgLevelPath(string meshPath, int level)
	{
		if (level == 0)
		{
			return meshPath;
		}
		string stem = meshPath[..^Path.GetExtension(meshPath).Length];
		const string Anchor = "_lod0";
		int at = stem.LastIndexOf(Anchor, StringComparison.OrdinalIgnoreCase);
		string root = at >= 0 && at + Anchor.Length == stem.Length ? stem[..at] : stem;
		return $"{root}_lod{level}.rdm";
	}

	/// <summary>
	/// A <c>.cfg</c> <c>MATERIAL</c> as the draw's material record. The rule is the placement path's
	/// (<c>ModelAlphaRef</c> 0.3 for a MODEL, <c>DIFFUSE_ENABLED=0</c> multiplying by the shader's
	/// 0.5 constant, glow only when the material declares it), shared so the same document cannot
	/// shade differently depending on whether a PropGrid or a placement reached it.
	/// </summary>
	internal static PropMaterial CfgMaterial(ObjectMaterial material, string partType)
	{
		return new PropMaterial(
			material.DiffuseEnabled ? material.DiffusePath : null,
			material.NormalEnabled ? material.NormalPath : null,
			material.MetallicPath,
			material.DiffuseEnabled ? material.DiffuseColor : material.DiffuseColor * ObjectConfig.DiffuseDisabledValue,
			partType.Length == 0
				? ObjectConfig.ModelAlphaRef
				: partType == "SimplePBR" ? ObjectConfig.ModelAlphaRef : material.AuthoredAlphaRef ?? ObjectConfig.ModelAlphaRef,
			DoubleSided: false,
			// model_materials.fxh:269-286 declares GLOW_ENABLED for the model effect. The exporter
			// writes that define into every model-shader MATERIAL (shipped data: 156/156 ShaderID 8
			// materials in data/dlc01/graphics/buildings/3rd_party carry it, 141 as 0); the only
			// materials without the key are other shaders (ShaderID 0 cloth/sails, 18 decal), which
			// have no glow define. Absent = the material's shader has no glow, so no glow is drawn (it
			// used to default to true and blew those surfaces out to white).
			Glow: material.GlowEnabled ?? false,
			// As authored: null when the MATERIAL does not declare it. The model effect's declared
			// default 2.0 is applied by PropEmissiveLinear, and only for a glow-enabled model-family draw.
			Emissive: material.EmissiveColor)
		{
			GlossinessFactor = material.GlossinessFactor,
			Opacity = material.Opacity,
			// The .cfg switches are the model_pbr defines; the draw's texture binding already follows
			// NormalPath/MetallicPath, and the inspector must not report the normal as "switch off" when
			// the shipped MATERIAL turned it on.
			ModelNormalEnabled = material.NormalEnabled,
			ModelNormalPath = material.NormalEnabled ? material.NormalPath : null,
			MetallicEnabled = material.MetallicEnabled,
			WaterCutout = material.WaterCutout,
		};
	}

	/// <summary>The paths <see cref="ReadLevelMeshes"/> reads, through the same level-path function, for the inspector.</summary>
	private static string?[]? LevelPathList(string meshPath, Func<string, int, string?>? levelPath = null)
	{
		levelPath ??= PropLod.LevelPath;
		if (levelPath(meshPath, 0) == null)
		{
			return null;
		}
		string?[] paths = new string?[PropLod.NotDrawn];
		for (int level = 0; level < PropLod.NotDrawn; level++)
		{
			paths[level] = levelPath(meshPath, level);
		}
		return paths;
	}

	private static readonly Dictionary<string, RdmMesh?> LevelMeshCache = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>Levels 1..4 of a mesh, indexed by level; slot 0 stays null because <see cref="PropModel.Mesh"/> is level 0.</summary>
	private static RdmMesh?[]? ReadLevelMeshes(IGameDataSource source, string meshPath, Func<RdmMesh, RdmMesh?> project, Func<string, int, string?>? levelPath = null)
	{
		levelPath ??= PropLod.LevelPath;
		if (levelPath(meshPath, 0) == null)
		{
			return null;
		}
		RdmMesh?[] levels = new RdmMesh?[PropLod.NotDrawn];
		for (int level = 1; level < PropLod.NotDrawn; level++)
		{
			string path = levelPath(meshPath, level)!;
			if (!LevelMeshCache.TryGetValue(path, out RdmMesh? decoded))
			{
				decoded = null;
				// LOD levels past the last shipped one are expected to be absent (GameDataProbe).
				if (source.Probe(path))
				{
					decoded = RdmMesh.Read(source.Read(path), path, out string error);
					if (decoded == null)
					{
						Log.Omission("RO-PROP-LOD", "prop.lod:" + path, $"prop LOD: {path} could not be decoded ({error}); the level below it draws instead");
					}
					else if (!decoded.HasUv)
					{
						Log.Omission("RO-PROP-LOD", "prop.lod:" + path, $"prop LOD: {path} has no texture coordinates; the level below it draws instead");
						decoded = null;
					}
				}
				LevelMeshCache[path] = decoded;
			}
			levels[level] = decoded == null ? null : project(decoded);
		}
		return levels;
	}

	/// <summary>
	/// Resolves a material texture path the way the engine does (<see cref="EngineTextureResolver"/>): Anno 1800's
	/// decoded resolver + loader rules (named file, else the <c>_N.dds</c> slice for the quality index
	/// <see cref="TextureQuality.StartLevel"/>, else the engine's fallback texture, whose path is not decoded), and for
	/// Anno 117 the labelled data-inferred lookup. The former "unique basename anywhere in the archive" relocation is
	/// gone: the engine never does it. Every request that ends in a fallback or a rejection is recorded and printed.
	/// </summary>
	internal static string? ResolveTexture(IGameDataSource source, string? path)
	{
		if (string.IsNullOrWhiteSpace(path))
		{
			return null;
		}
		TextureResolution resolution = EngineTextureResolver.Resolve(TextureGame, path, candidate => source.Probe(candidate), TextureQuality.StartLevel);
		Log.Trace("texture", "resolve", resolution.Status.ToString(), path, detail: resolution.Trace);
		if (!resolution.Found)
		{
			TextureMisses.Add($"{path} [{resolution.Status}] {resolution.Trace}");
		}
		else if (resolution.Path != null)
		{
			IslandEditor.Core.Logging.LoadUse.MarkResolved(resolution.Path, path);
		}
		return resolution.Path;
	}

	/// <summary>The game whose resolver rules apply; set by <see cref="Load"/> from the session's profile.</summary>
	internal static GameId TextureGame { get; set; } = GameId.Anno1800;

	private static readonly List<string> TextureMisses = new();

	/// <summary>
	/// One draw model of a 117 <c>.cfg</c> prop document and the transform the document authors for
	/// that part inside the object (<c>ORIENTATION_TRANSFORM</c> / <c>DECAL</c> node). A PropGrid
	/// instance of the prop composes it with its own transform.
	/// </summary>
	private readonly record struct CfgPartSlot(int ModelIndex, Vector3 Position, Quaternion Rotation, Vector3 Scale)
	{
		public bool IsIdentity =>
			Position == Vector3.Zero && Rotation == Quaternion.Identity && Scale == Vector3.One;
	}

	/// <summary>A copy of <paramref name="mesh"/> with tangent and bitangent negated (see the Plant note in the PropGrid loop).</summary>
	private static RdmMesh NegateTangents(RdmMesh mesh)
	{
		RdmMesh.RdmVertex[] vertices = new RdmMesh.RdmVertex[mesh.Vertices.Length];
		for (int i = 0; i < vertices.Length; i++)
		{
			RdmMesh.RdmVertex v = mesh.Vertices[i];
			vertices[i] = v with { Tangent = -v.Tangent, Bitangent = -v.Bitangent };
		}
		return new RdmMesh
		{
			Format = mesh.Format,
			ModelName = mesh.ModelName,
			BoundsMin = mesh.BoundsMin,
			BoundsMax = mesh.BoundsMax,
			Vertices = vertices,
			RawVertices = mesh.RawVertices,
			RawStride = mesh.RawStride,
			Indices = mesh.Indices,
			HasUv = mesh.HasUv,
			MaterialIndex = mesh.MaterialIndex,
			Instances = mesh.Instances,
		};
	}
}

/// <summary>One prop's display mesh and its <c>.prp</c>/<c>.cfg</c> material.</summary>
public sealed class PropModel
{
	public required string DeclaredPath { get; init; }
	public required string DescriptorPath { get; init; }

	/// <summary>
	/// The <c>.prp</c> that authored this model when <see cref="DescriptorPath"/> is only the enclosing
	/// <c>.cfg</c> (a <c>PROPCONTAINER</c>/<c>PROP</c> part). The <c>.prp</c> is the document with the
	/// <c>&lt;Type&gt;</c>, the material keys and the effect's define switches; the <c>.cfg</c> merely names
	/// it. Null for a part the <c>.cfg</c> itself declares, which has no prop descriptor.
	/// </summary>
	public string? PropDescriptorPath { get; init; }
	public required string Type { get; init; }

	/// <summary>
	/// The <c>.prp</c> <c>&lt;Colors&gt;</c> palette: the engine uses one authored entry per instance as
	/// the packed instance colour (<c>data3.x</c>, <c>functions_prop.fxh:101-110</c>). Empty for a
	/// <c>.cfg</c> model or a prop with no palette.
	/// </summary>
	public IReadOnlyList<Vector3> Colors { get; init; } = [];
	/// <summary><see cref="PropDescriptor.AlwaysVisible"/>.</summary>
	public bool AlwaysVisible { get; init; }
	/// <summary>
	/// True when <see cref="Type"/> came from a <c>.prp</c> <c>&lt;Type&gt;</c> element. A <c>.cfg</c>
	/// <c>MODEL</c> part has no type element at all, which is not the same as a <c>.prp</c> naming a
	/// type outside the engine's table: the fade branch falls through to the "every other type" arm
	/// (<c>renderer.c</c> 270431) for a model part, so it must not be reported as unmapped.
	/// </summary>
	public bool TypeFromPropDocument { get; init; }

	/// <summary><see cref="PropDescriptor.UseTerrainTint"/>: the Terrain/Plant tint-map multiply.</summary>
	public bool UseTerrainTint { get; init; }

	/// <summary><see cref="PropDescriptor.TerrainTintIntensity"/>: <c>cTerrainTintIntensity</c> for the Plant effect, 1 for Terrain.</summary>
	public float TerrainTintIntensity { get; init; } = 1f;

	/// <summary><see cref="PropDescriptor.BoostTerrainTint"/>: the Plant tint contrast filter (<c>prop_plant.fx:478-484</c>).</summary>
	public bool BoostTerrainTint { get; init; }
	public required RdmMesh Mesh { get; init; }

	/// <summary>The shipped coarser levels, indexed by level (slot 0 unused); null when the path has no ladder.</summary>
	public RdmMesh?[]? LevelMeshes { get; init; }

	/// <summary>The path each <see cref="LevelMeshes"/> slot was read from (same index), or null when the path has no ladder.</summary>
	public string?[]? LevelPaths { get; init; }
	public required PropMaterial Material { get; init; }
	public required string? DiffusePath { get; init; }

	/// <summary>
	/// A <c>.cfg</c> Terrain <c>DECAL</c>: drawn with the compiled <c>decal_pbr</c> variant (<see cref="DecalMaterial"/>,
	/// Rendering/Dx12Viewer.ShippedDecals.cs); only a part with no shipped variant falls back to the Prop.hlsl decal rules.
	/// </summary>
	public bool TerrainDecal { get; init; }

	/// <summary>
	/// A <c>.cfg</c> MODEL whose material is <c>ShaderID 6</c> = <c>model_decal.fx</c> (the only shipped model effect
	/// declaring that family's <c>TEXTURE_ATLAS_ENABLED</c>; census of 7,927 <c>.cfg</c>, 619 materials). That effect
	/// <c>#define FORCE_ALPHA_BLEND</c>s with <c>USE_ALPHA_REF</c> off (model_decal.fx:2-3), draws with
	/// <c>sbModelDecals</c> = <c>ZWriteEnable FALSE</c> + <c>PREMULT_ALPHA_BLEND_STATES</c> (:76-80) and biases depth
	/// by 0.01 toward the camera (:57). E.g. the harbor dirt stains <c>landscape/terrain/decals/harbor/*.cfg</c>.
	/// </summary>
	public bool ModelDecal { get; init; }

	/// <summary>
	/// The <c>.cfg</c> MATERIAL when it is <c>ShaderID 7</c> = <c>model_water.fx</c> (dispatch doc section 5); the part then
	/// draws with the compiled model_water variant (Rendering/Dx12Viewer.ShippedModelWater.cs). Null otherwise.
	/// </summary>
	public ObjectMaterial? ModelWaterMaterial { get; init; }

	/// <summary>
	/// The <c>.cfg</c> MODEL material when it is <c>ShaderID 2</c> (<c>model_glass.fx</c>): the part draws with the compiled
	/// model_glass variant (Rendering/Dx12Viewer.ShippedModelGlass.cs). Null otherwise.
	/// </summary>
	public ObjectMaterial? ModelGlassMaterial { get; init; }

	/// <summary>A ShaderID 8 (<c>model_pbr.fx</c>) MODEL part's material; drawn by the compiled model_pbr pass.</summary>
	public ObjectMaterial? ModelPbrMaterial { get; init; }

	/// <summary>
	/// A ShaderID 0 (<c>cloth.fx</c>) MODEL/CLOTH part's material; drawn by the compiled cloth pass at the
	/// mesh's authored rest shape (the simulation is not advanced, reported as <c>RO-CLOTH</c>).
	/// </summary>
	public ObjectMaterial? ClothMaterial { get; init; }

	/// <summary>
	/// The <c>.cfg</c> <c>DECAL Type Terrain</c> material with its fields by name: the part draws with the compiled
	/// <c>decal_pbr</c> variant (Rendering/Dx12Viewer.ShippedDecals.cs). Null otherwise.
	/// </summary>
	public ObjectMaterial? DecalMaterial { get; init; }

	/// <summary>The DECAL's shipped <c>Extents.x</c>/<c>Extents.z</c>; zero for a shipped mesh.</summary>
	public System.Numerics.Vector2 DecalExtents { get; init; }

	/// <summary>
	/// The part's effect compiles <c>cGlossinessFactor</c> out (<c>#define DISABLE_GLOSS_FACTOR</c>, which skips
	/// <c>model_common.fxh:532-535</c>): <c>model_pbr.fx:8</c> (ShaderID 8) and <c>model_decal.fx:10</c> (ShaderID 6),
	/// by the ShaderID → effect match in the dispatch doc §5. The authored factor is then not applied (factor 1).
	/// </summary>
	public bool GlossFactorDisabled { get; init; }

	/// <summary>
	/// The terrain arm the MODEL's MATERIAL asks for (<see cref="ObjectMaterial.TerrainAdaption"/>): the shipped
	/// model vertex shader runs the adaptation block only when the material's <c>ADJUST_TO_TERRAIN_HEIGHT</c>
	/// constant is set (<c>model_materials.fxh:221</c>, <c>model_common.fxh:148</c>), then picks the arm from
	/// its compile defines. A part with any arm is uploaded with the instance's <c>NoTerrainAdapt</c> bit clear,
	/// so the compiled variant performs the rule; the viewer's own Prop.hlsl and shadow shader evaluate
	/// <see cref="AbsoluteTerrainAdaption"/> directly and can only do the relative/absolute arms.
	/// </summary>
	public ObjectTerrainAdaption TerrainAdaption { get; init; }

	/// <summary><see cref="ObjectTerrainAdaption.Relative"/>: <c>y += terrainHeight(xz) − objectY</c> (functions_terrain.fxh:295-305).</summary>
	public bool AdjustToTerrainHeight => TerrainAdaption == ObjectTerrainAdaption.Relative;

	/// <summary><see cref="ObjectTerrainAdaption.Absolute"/>: <c>y = terrainHeight(xz) + 0.01</c> (model_base.fxh:487-488).</summary>
	public bool AbsoluteTerrainAdaption => TerrainAdaption == ObjectTerrainAdaption.Absolute;

	/// <summary>
	/// The MATERIAL asks for <c>VERTEX_COLORED_TERRAIN_ADAPTION</c> (<see cref="ObjectTerrainAdaption.VertexColored"/>
	/// or <see cref="ObjectTerrainAdaption.AbsoluteVertexColored"/>). The shipped variant defines
	/// <c>VERTEX_COLOR_ENABLED</c> itself (<c>model_materials.fxh:415-418</c>), so a shipped model pass reproduces
	/// the lerp; the viewer's Prop.hlsl fallback has no model vertex colour and keeps the stored y, reported.
	/// </summary>
	public bool VertexColouredTerrainAdaption => TerrainAdaption is ObjectTerrainAdaption.VertexColored or ObjectTerrainAdaption.AbsoluteVertexColored;

	/// <summary>
	/// The resolved normal map (<c>_0.dds</c>) for this draw, or null. A <c>.cfg</c> MODEL material
	/// gates it on <c>NORMAL_ENABLED</c>; a <c>.prp</c> prop resolves it for Plant/Terrain
	/// (<c>NORMAL_MAP_ENABLED</c>) and for the model family (<c>NORMAL_ENABLED</c>, binding
	/// <c>cModelNormalTex</c> only). <see cref="PropMaterial.NormalPath"/> is the descriptor key, not
	/// this resolved path.
	/// </summary>
	public string? NormalPath { get; init; }

	/// <summary>The resolved <c>cModelMetallicTex</c> of a <c>.cfg</c> MATERIAL with <c>METALLIC_TEX_ENABLED=1</c>, or null.</summary>
	public string? MetallicPath { get; init; }

	/// <summary>Resolved <c>cPropTerrainDiffuseTex</c> (<c>_0.dds</c>) of an ENABLE_TERRAIN_MATERIAL Terrain prop, or null.</summary>
	public string? TerrainDiffusePath { get; init; }

	/// <summary>Resolved <c>cPropTerrainNormalTex</c> (<c>_0.dds</c>), set together with <see cref="TerrainDiffusePath"/>.</summary>
	public string? TerrainNormalPath { get; init; }

	/// <summary>Resolved <c>cPropTintTex</c> (<c>_0.dds</c>) of a Plant prop (<c>prop_plant.fx:492-505</c>), or null.</summary>
	public string? PropTintPath { get; init; }

	public static PropModel Empty(string declared)
	{
		return new PropModel
		{
			DeclaredPath = declared,
			DescriptorPath = "",
			Type = "",
			Mesh = RdmMesh.Empty,
			Material = PropMaterial.Default,
			DiffusePath = null,
			NormalPath = null,
		};
	}
}

/// <summary>One cutout MODEL part (mesh + its MATERIAL) and the world placements that draw it.</summary>
public sealed class CutoutVolume
{
	public required string MeshPath { get; init; }
	public required string ConfigPath { get; init; }
	public required RdmMesh Mesh { get; init; }
	public required ObjectMaterial Material { get; init; }
	public List<IslandPropInstance> Instances { get; } = [];
}
