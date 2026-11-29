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

using IslandEditor.Core.Logging;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

public sealed partial class PropScene
{
	private static readonly string? PlacementHide = ViewerSwitches.PlacementHide;

	/// <summary><c>ShaderID</c> of <c>model_decal.fx</c>: binary-format constant read from the data (see <see cref="PropModel.ModelDecal"/>).</summary>
	private const int ModelDecalShaderId = 6;

	/// <summary><c>ShaderID</c> of <c>model_pbr.fx</c> (the default model family, 20,611 materials; dispatch doc §5).</summary>
	private const int ModelPbrShaderId = 8;

	/// <summary><c>ShaderID</c> of <c>model_icon.fx</c> (engine record id 14, 162 MODEL materials; <c>model_icon.fx:7</c> defines DISABLE_GLOSS_FACTOR).</summary>
	private const int ModelIconShaderId = 14;

	/// <summary>Diagnostic ISLAND_PLACEMENT_NEAR="x,z,radius" (world units), or null.</summary>
	private static readonly Vector3? PlacementNear = ViewerSwitches.PlacementNearText is { } text
		&& text.Split(',') is { Length: 3 } parts
		&& float.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float x)
		&& float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float z)
		&& float.TryParse(parts[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float r)
		? new Vector3(x, z, r)
		: null;

	/// <summary>
	/// Static placements (<c>gamedata AreaManagerData</c>) resolved through the shipped asset/config
	/// documents into draw models and instances. It reuses the prop draw path and owns its entire
	/// report, so the log order is the same as when this block lived inside <see cref="Load"/>.
	/// </summary>
	private sealed record PlacementResult(
		List<IslandPropInstance> Instances,
		Dictionary<int, IslandPlacementInstance> Origins,
		List<CutoutVolume> CutoutVolumes);

	private static PlacementResult LoadPlacements(
		IslandScene scene,
		GameProfile profile,
		IGameDataSource source,
		IReadOnlyList<IslandPropInstance> instances,
		List<PropModel> models,
		List<string> materialIndexOutOfRange)
	{
		List<string> placementWaterfalls = new();
		List<IslandPlacementInstance> feedbackPlacements = new();
		// The placement ledger: one record per declared placement (PlacementLedger.Write -> placements.jsonl).
		List<PlacementLedgerRecord> ledgerRecords = new();
		(List<IslandPlacementInstance> placementInstances, List<string> placementNotDrawable, List<string> placementMissing, List<string> placementUnresolved) =
			IslandPlacementAssets.ResolveInstances(scene, profile, source, placementWaterfalls, feedbackPlacements, ledgerRecords);
		HashSet<IslandPlacementInstance> actorInstances = new(ReferenceEqualityComparer.Instance);
		Dictionary<int, PlacementLedgerLog.Tally> ledgerTallies = new();
		// Feedback objects (walkers, animals, patrols): their .fc actors become placements of the actors' own configs.
		using (Log.Time("load.feedback"))
		{
			FeedbackActors.Report feedbackReport = new();
			// Both the mesh-less feedback objects and drawn objects with a .fc (a kontor, a fisher hut) carry actors.
			List<IslandPlacementInstance> feedbackActors = FeedbackActors.Expand([.. placementInstances, .. feedbackPlacements], source, feedbackReport);
			actorInstances.UnionWith(feedbackActors);
			placementInstances = [.. placementInstances, .. feedbackActors];
			ReportFeedback(feedbackReport);
		}
		List<IslandPropInstance> allInstances = new(instances);
		Dictionary<int, IslandPlacementInstance> placementOrigins = new();
		Dictionary<string, int[]> placementMeshIndex = new(StringComparer.OrdinalIgnoreCase);
		Dictionary<string, PlacementGraphic> placementGraphics = new(StringComparer.OrdinalIgnoreCase);
		HashSet<string> reportedConfigs = new(StringComparer.OrdinalIgnoreCase);
		// Paths the shipped .cfg/.prp documents name and the install does not hold (a stale path or
		// an unshipped LOD). They are data conditions, printed as RenderOmission, not reader failures.
		List<string> placementMissingFiles = new();
		HashSet<string> cutoutConfigs = new(StringComparer.OrdinalIgnoreCase);
		List<CutoutVolume> cutoutVolumes = new();
		Dictionary<string, List<CutoutVolume>> cutoutByKey = new(StringComparer.OrdinalIgnoreCase);
		HashSet<string> invisibleConfigs = new(StringComparer.OrdinalIgnoreCase);
		HashSet<string> propConfigs = new(StringComparer.OrdinalIgnoreCase);
		int placementModels = 0;
		int placementDrawn = 0;
		int cutoutModels = 0;
		int cutoutPlacements = 0;
		int invisibleModels = 0;
		// MODEL/FILE/PROP entries held back by ParticleGate's mesh rule (a state, bone or object link a placed
		// object does not have), per placement instance, by kind and reason.
		Dictionary<string, int> heldKinds = new(StringComparer.Ordinal);
		HashSet<string> heldConfigs = new(StringComparer.OrdinalIgnoreCase);
		// Per config: held entries over all its placements and the first entry with its reason, so the
		// state-gated total is attributable to a config and a transformer instead of one opaque count.
		Dictionary<string, (int Count, string Example)> heldByConfig = new(StringComparer.OrdinalIgnoreCase);
		HashSet<string> boneLinkedShown = new(StringComparer.OrdinalIgnoreCase);
		int terrainAdaptedInstances = 0;
		int absoluteAdaptedInstances = 0;
		int vertexColouredAdaptionInstances = 0;
		int absoluteWithoutAdjustParts = 0;
		int invisiblePlacements = 0;
		int propParts = 0;
		int propPlacements = 0;
		int untexturableModels = 0;
		int untexturedModels = 0;
		int diffuseBound = 0;
		int placementDiffuseMissing = 0;
		int diffuseUnnamed = 0;
		int diffuseDisabled = 0;
		int normalBound = 0;
		int metallicDeclared = 0;
		int placementMetallicResolved = 0;
		int placementMetallicMissing = 0;
		int placementMetallicNoKey = 0;
		int placementPropsWithoutMaterial = 0;
		// A placed Terrain .prp (ENABLE_TERRAIN_MATERIAL, or a <Type>Terrain</Type> part) resolves the
		// same cPropTerrainDiffuseTex/cPropTerrainNormalTex pair the PropGrid path resolves, so
		// Dx12Viewer can engage the tri-planar material (prop_terrain.fx:112-118,416-491). The three
		// outcomes are counted per path so the line reconciles with the PropGrid counters above.
		int placementTerrainDiffuseResolved = 0;
		int placementTerrainDiffuseMissing = 0;
		int placementTerrainDiffuseNoKey = 0;
		int placementTerrainNormalResolved = 0;
		int placementTerrainNormalMissing = 0;
		int placementTerrainNormalNoKey = 0;
		int authoredAlphaRefs = 0;
		long scaledDrawInstances = 0;
		HashSet<string> scaledPartKeys = new(StringComparer.Ordinal);
		// Per-instance material split accounting: a .rdm whose meshInfo instances carry differing
		// material indices (meshInfo+0x08) becomes one draw model per distinct index, and each
		// placement of such a part emits one draw instance per model. These counters prove the draw
		// instance count only grows for meshes whose instances truly differ in material index.
		int splitDrawModels = 0;
		long splitExtraDrawInstances = 0;
		HashSet<string> splitMeshPaths = new(StringComparer.OrdinalIgnoreCase);
		foreach (IslandPlacementInstance placement in placementInstances)
		{
			// Engine object transform: S(Mesh/Scale) * R(Mesh/Orientation or -Direction) * T(Position)
			// (IslandGameObject.Read / ConfigTransform.Compose). The placement scale is the object's
			// own <Mesh><Scale>, not a viewer default; 370 of the 695 shipped values on this island
			// are below 1, so omitting it drew those objects oversized.
			Quaternion rotation = placement.Rotation;
			Vector3 placementScale = new(placement.Scale.X, placement.Scale.Y, placement.Scale.Z);
			// One chain per config and placement state: which entries draw depends on the placement's own
			// Mesh/Conditions and running sequence (ParticleGate, 0x141cca420/0x141c952b0).
			ParticleGate.ObjectState objectState = new(placement.Conditions, placement.CurrentSequenceId);
			string graphicKey = placement.ConfigPath + "|" + objectState;
			if (!placementGraphics.TryGetValue(graphicKey, out PlacementGraphic? graphic))
			{
				graphic = PlacementGraphic.Resolve(source, placement.ConfigPath, objectState);
				ReportGraphicMissing(placement.ConfigPath, graphic, reportedConfigs, placementMissingFiles, placementUnresolved);
				placementGraphics[graphicKey] = graphic;
			}
			// Diagnostic (ISLAND_PLACEMENT_NEAR="x,z,radius"): name every placement within the radius, to tie a frame
			// artefact to the configs that draw there.
			if (PlacementNear is { } near && MathF.Abs(placement.Position.X - near.X) <= near.Z && MathF.Abs(placement.Position.Z - near.Y) <= near.Z)
			{
				Console.WriteLine($"diag     placement near ({near.X}, {near.Y}): {placement.ConfigPath} at ({placement.Position.X:0.##}, {placement.Position.Y:0.##}, {placement.Position.Z:0.##})");
			}
			// Diagnostic (ISLAND_PLACEMENT_HIDE="substring"): skip placements whose config path contains it (A/B a frame artefact).
			if (PlacementHide is { Length: > 0 } hide && placement.ConfigPath.Contains(hide, StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			if (ObjectConfig.BoneLinkedDocuments.ContainsKey(placement.ConfigPath) && boneLinkedShown.Add(placement.ConfigPath))
			{
				Console.WriteLine($"placement BONELINK first instance: {placement.ConfigPath} at world ({placement.Position.X:0.##}, {placement.Position.Y:0.##}, {placement.Position.Z:0.##})");
			}
			bool isActor = actorInstances.Contains(placement);
			if (!ledgerTallies.TryGetValue(placement.PlacementIndex, out PlacementLedgerLog.Tally? ledgerTally))
			{
				ledgerTally = new PlacementLedgerLog.Tally();
				ledgerTallies[placement.PlacementIndex] = ledgerTally;
			}
			if (isActor)
			{
				ledgerTally.Actors++;
			}
			foreach (string heldEntry in graphic.Held)
			{
				// "KIND path: REASON ..." -> "KIND REASON" for the per-island count.
				int colon = heldEntry.IndexOf(": ", StringComparison.Ordinal);
				string kind = heldEntry.Split(' ', 2)[0] + " " + heldEntry[(colon + 2)..].Split(' ', 2)[0];
				heldKinds[kind] = heldKinds.GetValueOrDefault(kind) + 1;
				heldConfigs.Add(placement.ConfigPath);
				(int Count, string Example) seen = heldByConfig.GetValueOrDefault(placement.ConfigPath, (0, heldEntry));
				heldByConfig[placement.ConfigPath] = (seen.Count + 1, seen.Example);
				ledgerTally.Held++;
				ledgerTally.Example ??= "held " + heldEntry;
			}

			// A PROPCONTAINER's PROP mesh is spawned at the container's own local transform; a MODEL
			// mesh belongs to the object itself. Both are counted so the log says which is which.
			bool placed = false;
			bool placedProp = false;
			foreach (PlacementPart part in graphic.Parts)
			{
				if (part.FromProp)
				{
					propParts++;
					propConfigs.Add(placement.ConfigPath);
				}
				ledgerTally.Parts++;
				if (part.InvisibleAtStart)
				{
					ledgerTally.InvisibleAtStart++;
					// The shipped COLOR_TRANSFORM starts this model invisible (<StartInvisible>1 or an
					// ApplyAlways state with Color.a 0); the sequence that fades it in is runtime state
					// the viewer does not simulate, so the engine's frame-0 render does not draw it.
					invisibleModels++;
					invisibleConfigs.Add(placement.ConfigPath);
					invisiblePlacements++;
					continue;
				}
				// The material choice depends on the mesh instance's material index, so the cache key
				// carries the part's whole material list as well as the mesh path: two MODEL nodes can
				// name the same .rdm with different materials, and each needs its own binding. The
				// transform is not part of the key — instances carry it. The cached value is the list
				// of draw models created for the key: one per distinct mesh-instance material index
				// (meshInfo+0x08), because a shipped .rdm with 2+ meshInfo instances can bind a
				// different material per instance — all nine 2-instance meshes of
				// moderate_3rdparty06_01 do (byte-verified, e.g. fishing_boat_lod0.rdm instances
				// (0, 1467, material 0) and (1467, 3741, material 1)).
				string meshKey = part.MeshPath + "|" + MaterialKey(part);
				if (!placementMeshIndex.TryGetValue(meshKey, out int[]? modelIndices))
				{
					modelIndices = [];
					RdmMesh? mesh = DecodePlacementMesh(source, part, out string meshError);
					if (mesh == null)
					{
						if (reportedConfigs.Add(part.MeshPath))
						{
							if (meshError == "not present in this data source")
							{
								// The shipped .cfg names this .rdm and the install does not hold it,
								// e.g. a LOD the archive does not ship. docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md records
								// that the engine's LOD-sibling rule is not recovered, so no other
								// LOD is substituted; the model is omitted and the path is printed.
								placementMissingFiles.Add($"{part.MeshPath}: named by {placement.ConfigPath}, which this data source does not hold");
							}
							else
							{
								placementUnresolved.Add($"{part.MeshPath}: named by {placement.ConfigPath}, .rdm could not be decoded ({meshError})");
							}
						}
						ledgerTally.NoDrawModel++;
						ledgerTally.Example ??= $"part {part.MeshPath}: .rdm not decoded ({meshError})";
						continue;
					}
					// One draw model per distinct instance material index: each model carries only
					// the index slices of the meshInfo instances that bind its material, so every
					// material gets its own instance set instead of one material painting the whole
					// merged buffer. A mesh whose instances all agree on the material index stays a
					// single model over the whole buffer (the draw instance count is unchanged).
					List<int> created = new();
					bool untexturableCounted = false;
					bool cutoutPlacementCounted = false;
					// A .prp part with no <Material> is not "untextured": the document declares no
					// material at all. The PropGrid path draws it white and reports that case.
					if (part.Materials.Count == 0 && part.Type.Length != 0)
					{
						placementPropsWithoutMaterial++;
					}
					foreach (IGrouping<int, RdmMesh.RdmMeshInstance> group in mesh.Instances.GroupBy(instance => instance.MaterialIndex))
					{
						ObjectMaterial material = part.Materials.Count == 0
							? ObjectConfig.DefaultMaterial
							: group.Key >= 0 && group.Key < part.Materials.Count
								? part.Materials[group.Key]
								: part.Materials[0];
						if (part.Materials.Count > 0 && (group.Key < 0 || group.Key >= part.Materials.Count))
						{
							materialIndexOutOfRange.Add(
								$"{part.MeshPath}: mesh instance material index {group.Key} but the part declares {part.Materials.Count} material(s); Materials[0] used");
						}
						// A .prp part carries its shipped material set; the projection above is only the
						// .cfg-shaped view of it (no DOUBLE_SIDED, cShadowAlphaRef, ENABLE_TERRAIN_MATERIAL,
						// cTerrainTexRepetition, cNormalSkirtHeight, cUseTerrainGrit or
						// cAdaptToTerrainNormal), so binding the projection made the same descriptor shade
						// differently depending on whether a PropGrid or a placement reached it. The index
						// rule is the one the .cfg branch uses: the mesh instance's material index selects
						// the record, Materials[0] when it is out of range.
						PropMaterial? propSource = part.PropSourceMaterials is { } propSources && propSources.Count > 0
							? group.Key >= 0 && group.Key < propSources.Count ? propSources[group.Key] : propSources[0]
							: null;
						if (material.Cutout)
						{
							// CUT_OUT_WATER / CUT_OUT_TERRAIN=1: a volume that erases water or terrain inside
							// the object's footprint. Its MATERIAL declares no texture key and its .rdm is
							// position-only (P4h, so it has no UV), so drawing it paints one flat texel over a
							// rectangle — the pure-black slabs this replaced.
							cutoutModels++;
							cutoutConfigs.Add(placement.ConfigPath);
							// Kept for the cutout pass (Dx12Viewer.Cutout): once per mesh key and material index.
							if (!cutoutByKey.TryGetValue(meshKey, out List<CutoutVolume>? keyed))
							{
								keyed = new();
								cutoutByKey[meshKey] = keyed;
							}
							if (material.CutoutFields != null && part.DecalGrid == null && SliceForMaterial(mesh, group.Key) is { } cutMesh
								&& !keyed.Any(volume => ReferenceEquals(volume.Material, material)))
							{
								CutoutVolume volume = new() { MeshPath = part.MeshPath, ConfigPath = placement.ConfigPath, Mesh = cutMesh, Material = material };
								keyed.Add(volume);
								cutoutVolumes.Add(volume);
							}
							if (!cutoutPlacementCounted)
							{
								cutoutPlacements++;
								cutoutPlacementCounted = true;
							}
							continue;
						}
						if (!mesh.HasUv)
						{
							if (!untexturableCounted)
							{
								untexturableModels++;
								untexturableCounted = true;
							}
							continue;
						}
						if (material.DiffusePath == null && material.NormalPath.Length == 0 && material.MetallicPath.Length == 0
							&& !material.NormalEnabled && !material.MetallicEnabled)
						{
							// No texture key at all: only cDiffuseColor, cGlossinessFactor, cMetallicLowPoly and
							// cGlow (shipped example: the 1x1_ground_decal_01 "mining blocker" MODEL in
							// 3rd_party_06_platform_trim_complete_01.cfg, <ShaderID>18</ShaderID>, no DIFFUSE_ENABLED
							// and no cModelDiffTex). Binding the white default paints a flat white quad — at the
							// shipped <Scale>21.838</Scale> a 22-unit one. Nothing shipped says what to sample, so
							// the mesh is not drawn and the case is reported.
							untexturedModels++;
							continue;
						}
						string? diffuse = material.DiffuseEnabled ? ResolveTexture(source, material.DiffusePath) : null;
						string? normal = material.NormalEnabled ? ResolveTexture(source, material.NormalPath) : null;
						if (material.DiffuseEnabled)
						{
							if (diffuse != null)
							{
								diffuseBound++;
							}
							else if (material.DiffusePath is { } missPath)
							{
								placementDiffuseMissing++;
								if (reportedConfigs.Add("texture|" + missPath))
								{
									placementUnresolved.Add($"{missPath}: named by {placement.ConfigPath} <cModelDiffTex>, no shipped .dds has that stem");
								}
							}
							else
							{
								diffuseUnnamed++;
							}
						}
						else
						{
							diffuseDisabled++;
						}
						if (normal != null)
						{
							normalBound++;
						}
						// Resolve once, count the three outcomes, and reuse the value for the draw.
						string? metallic = null;
						if (material.MetallicEnabled)
						{
							if (material.MetallicPath.Length == 0)
							{
								placementMetallicNoKey++;
							}
							else
							{
								metallicDeclared++;
								metallic = ResolveTexture(source, material.MetallicPath);
								if (metallic != null)
								{
									placementMetallicResolved++;
								}
								else
								{
									placementMetallicMissing++;
								}
							}
						}
						// The shipped .prp's terrain pair, resolved with the same <stem>_0.dds rule the
						// PropGrid path uses. A placed Terrain .prp reaches the same descriptor through
						// a PROPCONTAINER/PROP, so it must bind cPropTerrainDiffuseTex/cPropTerrainNormalTex
						// too: Dx12Viewer engages the tri-planar material only when both resolve and the
						// diffuse binds (prop_terrain.fx:112-118,416-491). Resolved once each; a missing
						// key and a key with no shipped .dds are counted apart.
						string? terrainDiffuse = null;
						string? terrainNormal = null;
						if (string.Equals(part.Type, "Terrain", StringComparison.Ordinal) || propSource?.TerrainMaterial == true)
						{
							string? terrainDiffuseKey = propSource?.TerrainDiffusePath;
							string? terrainNormalKey = propSource?.TerrainNormalPath;
							if (string.IsNullOrWhiteSpace(terrainDiffuseKey))
							{
								placementTerrainDiffuseNoKey++;
							}
							else
							{
								terrainDiffuse = ResolveTexture(source, terrainDiffuseKey);
								if (terrainDiffuse != null) placementTerrainDiffuseResolved++; else placementTerrainDiffuseMissing++;
							}
							if (string.IsNullOrWhiteSpace(terrainNormalKey))
							{
								placementTerrainNormalNoKey++;
							}
							else
							{
								terrainNormal = ResolveTexture(source, terrainNormalKey);
								if (terrainNormal != null) placementTerrainNormalResolved++; else placementTerrainNormalMissing++;
							}
						}
						// The group's draw mesh: the decoded mesh itself when this group covers the
						// whole index buffer (one instance, or every instance binds the same
						// material), otherwise a derived mesh over the group's index slices. The
						// vertex buffer is shared; a slice's indices address the same vertices.
						int materialKey = group.Key;
						// The terrain arm this MATERIAL asks for. ADJUST_TO_TERRAIN_HEIGHT gates the whole
						// adaptation block (model_common.fxh:146-156); ABSOLUTE_TERRAIN_ADAPTION replaces the
						// relative arm inside it (model_base.fxh:487-488). The vertex-coloured arm needs the
						// model vertex colour in the compiled variant (VERTEX_COLOR_ENABLED, model_base.fxh:493-498),
						// which this viewer does not select, so such a part stays unadapted and is reported.
						ObjectTerrainAdaption requestedAdaption =
							part.DecalGrid == null && part.Type.Length == 0 ? material.TerrainAdaption : ObjectTerrainAdaption.None;
						if (!ViewerSwitches.TerrainAbsoluteAdaption
							&& requestedAdaption is ObjectTerrainAdaption.Absolute or ObjectTerrainAdaption.AbsoluteVertexColored)
						{
							// ISLAND_TERRAIN_ABSADAPT=0: the pre-absolute A/B arm, not a rendering option.
							requestedAdaption = ObjectTerrainAdaption.None;
						}
						// The requested arm is kept as-is: the shipped model variant carries ABSOLUTE/VERTEX_COLORED
						// as compile defines and defines VERTEX_COLOR_ENABLED from the latter
						// (model_materials.fxh:415-418), so the combined arm is reproducible there. Prop.hlsl can
						// only do Relative and Absolute; a fallback vertex-coloured part is reported when it draws.
						ObjectTerrainAdaption terrainAdaption = requestedAdaption;
						if (material.AbsoluteTerrainAdaption && !material.AdjustToTerrainHeight)
						{
							absoluteWithoutAdjustParts++;
						}
						models.Add(new PropModel
						{
							DeclaredPath = part.MeshPath,
							DescriptorPath = placement.ConfigPath,
							PropDescriptorPath = part.PropDescriptorPath,
							Type = part.Type,
							AlwaysVisible = part.AlwaysVisible,
							// Only the .prp branch of PlacementGraphic fills part.Type; a .cfg MODEL
							// part leaves it empty and has no <Type> in the document.
							TypeFromPropDocument = part.Type.Length != 0,
							Mesh = SliceForMaterial(mesh, materialKey)!,
							LevelMeshes = part.DecalGrid != null ? null : ReadLevelMeshes(source, part.MeshPath, level => SliceForMaterial(level, materialKey)),
							LevelPaths = part.DecalGrid != null ? null : LevelPathList(part.MeshPath),
							// DIFFUSE_ENABLED=0 makes the model shader use the constant (0.5,0.5,0.5,1) instead
							// of a texture (include/model_common.fxh:325,361). The white 1x1 default texture
							// (pow(1, 2.2) == 1) times cDiffuseColor * 0.5 reproduces that exactly.
							//
							// The cutout threshold is the model shader's hardcoded ALPHA_REF 0.3
							// (include/model_materials.fxh:39) for a .cfg MODEL; a .cfg MATERIAL's own
							// <cAlphaRef> is not read by any shipped model shader, so it is reported instead of
							// used. A .prp part keeps the prop path's rule (SimplePBR 0.3, otherwise authored).
							// A .prp part binds the shipped record itself (PropSourceMaterials); a .cfg
							// part has none and binds the projection built here.
							Material = propSource ?? CfgMaterial(material, part.Type),
							DiffusePath = diffuse,
							NormalPath = normal,
							MetallicPath = metallic,
							TerrainDiffusePath = terrainDiffuse,
							TerrainNormalPath = terrainNormal,
							PropTintPath = string.Equals(part.Type, "Plant", StringComparison.Ordinal) ? ResolveTexture(source, propSource?.PropTintPath) : null,
							UseTerrainTint = part.UseTerrainTint,
							BoostTerrainTint = part.BoostTerrainTint,
							TerrainDecal = part.DecalGrid != null,
							DecalMaterial = part.DecalGrid != null && material.DecalFields != null ? material : null,
							DecalExtents = part.DecalExtents,
							ModelDecal = part.DecalGrid == null && material.ShaderId == ModelDecalShaderId,
							ModelWaterMaterial = part.DecalGrid == null && material.ShaderId == ObjectConfig.ModelWaterShaderId && material.ModelWaterFields != null ? material : null,
							ModelGlassMaterial = part.DecalGrid == null && part.Type.Length == 0 && material.ShaderId == ObjectConfig.ModelGlassShaderId && material.ModelWaterFields != null ? material : null,
							ModelPbrMaterial = part.DecalGrid == null && part.Type.Length == 0 && material.ShaderId == ObjectConfig.ModelPbrShaderId && material.ModelWaterFields != null ? material : null,
							ClothMaterial = part.DecalGrid == null && material.ShaderId == 0 && material.ClothFields != null ? material : null,
							GlossFactorDisabled = material.ShaderId is ModelPbrShaderId or ModelDecalShaderId or ModelIconShaderId,
							TerrainAdaption = terrainAdaption,
						});
						if (part.Type.Length == 0
							&& material.AuthoredAlphaRef is { } authored
							&& MathF.Abs(authored - ObjectConfig.ModelAlphaRef) > 1e-6f)
						{
							authoredAlphaRefs++;
						}
						created.Add(models.Count - 1);
						placementModels++;
					}
					if (created.Count > 0)
					{
						modelIndices = [.. created];
						placementMeshIndex[meshKey] = modelIndices;
						if (modelIndices.Length > 1)
						{
							splitDrawModels += modelIndices.Length;
							splitMeshPaths.Add(part.MeshPath);
						}
					}
				}
				if (cutoutByKey.TryGetValue(meshKey, out List<CutoutVolume>? partVolumes) && partVolumes.Count > 0)
				{
					(Float3 cutPosition, Quaternion cutRotation, Vector3 cutScale) = ComposePlacementInstance(placement, part, placementScale, rotation);
					foreach (CutoutVolume volume in partVolumes)
					{
						volume.Instances.Add(new IslandPropInstance(-1, cutPosition, cutRotation, new Float3(cutScale.X, cutScale.Y, cutScale.Z), placement.Color, true));
					}
				}
				if (modelIndices.Length > 0)
				{
					if (isActor)
					{
						ledgerTally.ActorDraws++;
					}
					else
					{
						ledgerTally.DrawnParts++;
					}
				}
				else if (cutoutByKey.TryGetValue(meshKey, out List<CutoutVolume>? cutParts) && cutParts.Count > 0)
				{
					ledgerTally.Cutout++;
				}
				else
				{
					// Decoded, but no draw model: no UV, a material with no texture key, or a cutout material whose
					// volume could not be sliced (each counted by the placement report above).
					ledgerTally.NoDrawModel++;
					ledgerTally.Example ??= $"part {part.MeshPath}: no draw model (no UV, untextured material or cutout)";
				}
				if (modelIndices.Length > 0)
				{
					// The part's local offset is expressed in the object's local space, so the
					// placement's own scale multiplies it before the placement rotation. The part's
					// scale then composes with the placement scale (uniform scales, as the shipped
					// objects use).
					(Float3 position, Quaternion partRotation, Vector3 instanceScale) =
						ComposePlacementInstance(placement, part, placementScale, rotation);
					foreach (int index in modelIndices)
					{
						placementOrigins[allInstances.Count] = placement;
						// <Colors> is the per-instance colour: the engine picks one authored entry per
						// instance and the shipped plant/SimplePBR shaders multiply it into the base
						// colour (data3.x -> UnpackPropColor, functions_prop.fxh:101-110). The pick itself
						// is random in the engine and its seed is not recovered, so the viewer hashes the
						// instance's world position (viewer rule, printed once by ReportPaletteChoice).
						Vector4 instanceColor = PaletteColor(part.Colors, position, placement.Color);
						// Any arm clears the instance's NoTerrainAdapt bit: the shipped model shader then runs
						// the material's own arm (relative, absolute, or the vertex-coloured lerp) from its
						// compile defines (model_common.fxh:146-156, model_base.fxh:485-501).
						bool adaptTerrain = models[index].TerrainAdaption != ObjectTerrainAdaption.None;
						if (adaptTerrain)
						{
							if (models[index].AbsoluteTerrainAdaption)
							{
								absoluteAdaptedInstances++;
							}
							else if (models[index].VertexColouredTerrainAdaption)
							{
								vertexColouredAdaptionInstances++;
							}
							else
							{
								terrainAdaptedInstances++;
							}
						}
						allInstances.Add(new IslandPropInstance(index, position, partRotation, new Float3(instanceScale.X, instanceScale.Y, instanceScale.Z), instanceColor, adaptTerrain));
						if (MathF.Abs(instanceScale.X - 1f) > 1e-6f || MathF.Abs(instanceScale.Y - 1f) > 1e-6f || MathF.Abs(instanceScale.Z - 1f) > 1e-6f)
						{
							scaledDrawInstances++;
							scaledPartKeys.Add(placement.ConfigPath + "|" + part.MeshPath + "|" + instanceScale.ToString());
						}
						placementDrawn++;
						placed = true;
						placedProp |= part.FromProp;
					}
					if (modelIndices.Length > 1)
					{
						splitExtraDrawInstances += modelIndices.Length - 1;
					}
				}
			}
			if (placed && placedProp)
			{
				propPlacements++;
			}
		}
		Console.WriteLine($"placement terrain adaption: {terrainAdaptedInstances:N0} .cfg MODEL instance(s) relative (y + h(xz) - objectY, functions_terrain.fxh:295-305); {absoluteAdaptedInstances:N0} absolute (y = h(xz) + 0.01, model_base.fxh:487-488); {vertexColouredAdaptionInstances:N0} vertex-coloured (the arm above, then lerped by 1 - Color.r, model_base.fxh:493-498, reproduced by the shipped model shader)");
		if (absoluteWithoutAdjustParts > 0)
		{
			Log.Omission("RO-TERRAIN-ADAPT-VARIANT", "placement.terrain-adapt", $"placement terrain adaption: {absoluteWithoutAdjustParts:N0} part(s) set ABSOLUTE_TERRAIN_ADAPTION without ADJUST_TO_TERRAIN_HEIGHT, the runtime gate of the whole adaptation block (model_materials.fxh:221, model_common.fxh:148), so they adapt nothing; objectY is the engine's packed 6.9 fixed-point value (model_base.fxh GetApproxObjectPosY)");
		}
		(int bonePlaced, int boneHeld) = ObjectConfig.BoneLinks;
		if (bonePlaced + boneHeld > 0)
		{
			Console.WriteLine($"placement BONELINK: {bonePlaced:N0} entr(ies) placed at their bone's rest pose from the model .rdm skeleton (inverse bind pose inverted, RdmSkeleton), {boneHeld:N0} still held (reasons printed once each)");
		}
		if (heldKinds.Count > 0)
		{
			Log.Omission("RO-PLACEMENT", "placement.state-gated", $"placement state-gated parts: {heldKinds.Values.Sum():N0} MODEL/FILE/PROP entr(ies) of {heldConfigs.Count} config(s) are not drawn because a transformer ties them to a state, bone or object a placed object does not have ("
				+ string.Join(", ", heldKinds.OrderByDescending(pair => pair.Value).Select(pair => $"{pair.Key} {pair.Value:N0}"))
				+ "); readers 0x141ccb370 (VISIBILITY), 0x14f918080 (DAMAGE); the run-time test of the state bits and the bone/object link are NOT FOUND");
			foreach ((string config, (int count, string example)) in heldByConfig.OrderByDescending(pair => pair.Value.Count))
			{
				Console.WriteLine($"placement state-gated  x{count,-4} {config}  first: {(example.Length > 260 ? example[..260] : example)}");
			}
		}
		PlacementReport report = new()
		{
			placementInstances = placementInstances,
			placementModels = placementModels,
			placementDrawn = placementDrawn,
			placementNotDrawable = placementNotDrawable,
			placementMissing = placementMissing,
			placementMissingFiles = placementMissingFiles,
			placementUnresolved = placementUnresolved,
			placementWaterfalls = placementWaterfalls,
			splitDrawModels = splitDrawModels,
			splitExtraDrawInstances = splitExtraDrawInstances,
			splitMeshPaths = splitMeshPaths,
			diffuseBound = diffuseBound,
			placementDiffuseMissing = placementDiffuseMissing,
			diffuseDisabled = diffuseDisabled,
			diffuseUnnamed = diffuseUnnamed,
			normalBound = normalBound,
			metallicDeclared = metallicDeclared,
			placementMetallicResolved = placementMetallicResolved,
			placementMetallicMissing = placementMetallicMissing,
			placementMetallicNoKey = placementMetallicNoKey,
			placementTerrainDiffuseResolved = placementTerrainDiffuseResolved,
			placementTerrainDiffuseMissing = placementTerrainDiffuseMissing,
			placementTerrainDiffuseNoKey = placementTerrainDiffuseNoKey,
			placementTerrainNormalResolved = placementTerrainNormalResolved,
			placementTerrainNormalMissing = placementTerrainNormalMissing,
			placementTerrainNormalNoKey = placementTerrainNormalNoKey,
			propParts = propParts,
			propPlacements = propPlacements,
			propConfigs = propConfigs,
			scaledDrawInstances = scaledDrawInstances,
			scaledPartKeys = scaledPartKeys,
			cutoutModels = cutoutModels,
			cutoutPlacements = cutoutPlacements,
			cutoutConfigs = cutoutConfigs,
			invisibleModels = invisibleModels,
			invisiblePlacements = invisiblePlacements,
			invisibleConfigs = invisibleConfigs,
			untexturableModels = untexturableModels,
			untexturedModels = untexturedModels,
			placementPropsWithoutMaterial = placementPropsWithoutMaterial,
			authoredAlphaRefs = authoredAlphaRefs,
		};
		report.Write(scene);
		PlacementLedgerLog.Write(scene, ledgerRecords, ledgerTallies);
		return new PlacementResult(allInstances, placementOrigins, cutoutVolumes);
	}

	/// <summary>
	/// Classifies one config's missing entries: a bare path is a child file the shipped document
	/// names and the install does not hold; an entry with a reason suffix is a file that exists and
	/// failed to read, which stays unresolved.
	/// </summary>
	/// <summary>The feedback actors added by <see cref="FeedbackActors.Expand"/>, and everything it held back or guessed.</summary>
	private static void ReportFeedback(FeedbackActors.Report report)
	{
		if (report.FeedbackPlacements == 0)
		{
			return;
		}
		Log.Info("props.feedback", $"props    feedback: {report.FeedbackPlacements:N0} placed object(s) with a .fc (0x140ca8960), {report.Files:N0} file(s), {report.ReadErrors} read error(s); {report.Actors:N0} actor(s) placed at their shown loop's DefaultState dummy (FeedbackLoops -> SequenceDefinitions -> Loop1, 0x14402d800); sequences {string.Join(", ", report.Sequences.Select(pair => $"{pair.Key} x{pair.Value}"))}");
		Log.Omission("RO-FEEDBACK", "props.feedback.held",
			$"feedback actors: {report.HeldInvisible} hidden in the start and shown loop (no DefaultState.Visible, no ShowObject 1), {report.NoLoop} with no loop for the running sequence, "
			+ $"{report.DummyMissing} DefaultState dummy not in DummyRoot, {report.ActorUnresolved} actor GUID without a config, {report.NotChosen} further GuidVariationList choice(s) not shown (the engine's pick is NOT FOUND; the first is drawn), "
			+ $"{report.VariationGuessed} actor(s) with variation -1 over several models drawn with the first (pick NOT FOUND), "
			+ $"{report.RootAnchored} actor(s) whose shown loop names DummyId 0 placed at the object's origin (INFERRED: the DefaultState applier, [runner+0x18]->vtable[0x30] from 0x144032940, is not decoded). Still frame: no walk, no timeline (elements are compiled to timed events, 0x144032270), "
			+ $"the DefaultState SequenceID is not played ({string.Join(", ", report.SequenceIds.OrderByDescending(pair => pair.Value).Take(8).Select(pair => $"{pair.Key} x{pair.Value}"))}); the starting sequence is INFERRED from DefaultFeedbackSequence; "
			+ "FeedbackParametersGlobal UnitScaleFactor/ClipDistances/NightBehavior and the scale element (type 9) are not applied");
		foreach (string sample in report.Samples)
		{
			Log.Info("props.feedback.sample", "props    feedback actor " + sample);
		}
		foreach (string problem in report.Problems.Take(10))
		{
			Log.Omission("RO-FEEDBACK", "props.feedback.problem", "feedback actor: " + problem);
		}
	}

	private static void ReportGraphicMissing(
		string configPath,
		PlacementGraphic graphic,
		HashSet<string> reportedConfigs,
		List<string> missingFiles,
		List<string> unresolved)
	{
		foreach (string line in graphic.Missing)
		{
			if (reportedConfigs.Add(line))
			{
				if (!line.Contains(": ", StringComparison.Ordinal))
				{
					missingFiles.Add($"{configPath}: {line}");
				}
				else
				{
					unresolved.Add($"{configPath}: {line}");
				}
			}
		}
	}

	/// <summary>Composes one placement part's world transform with the placement's own transform.</summary>
	private static (Float3 Position, Quaternion Rotation, Vector3 Scale) ComposePlacementInstance(
		IslandPlacementInstance placement,
		PlacementPart part,
		Vector3 placementScale,
		Quaternion placementRotation)
	{
		Vector3 local = Vector3.Transform(part.Offset * placementScale, placementRotation);
		Float3 position = new(placement.Position.X + local.X, placement.Position.Y + local.Y, placement.Position.Z + local.Z);
		Quaternion partRotation = Quaternion.Normalize(part.Rotation * placementRotation);
		Vector3 instanceScale = placementScale * part.Scale;
		return (position, partRotation, instanceScale);
	}

	/// <summary>
	/// Decodes one placement part's mesh: a decal grid is generated, otherwise the shipped
	/// <c>.rdm</c> is read. A missing file is reported as <c>"not present in this data source"</c>,
	/// the same string the caller classifies.
	/// </summary>
	private static RdmMesh? DecodePlacementMesh(IGameDataSource source, PlacementPart part, out string meshError)
	{
		if (part.DecalGrid is { } decalGrid)
		{
			meshError = "";
			return DecalMesh.Build(decalGrid.Columns, decalGrid.Rows);
		}
		if (source.TryFind(part.MeshPath, out _))
		{
			return RdmMesh.Read(source.Read(part.MeshPath), part.MeshPath, out meshError);
		}
		meshError = "not present in this data source";
		return null;
	}
}
