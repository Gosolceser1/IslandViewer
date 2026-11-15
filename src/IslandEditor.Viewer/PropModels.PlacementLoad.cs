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

namespace IslandEditor.Viewer;

public sealed partial class PropScene
{
	/// <summary>
	/// Static placements (<c>gamedata AreaManagerData</c>) resolved through the shipped asset/config
	/// documents into draw models and instances. It reuses the prop draw path and owns its entire
	/// report, so the log order is the same as when this block lived inside <see cref="Load"/>.
	/// </summary>
	private sealed record PlacementResult(
		List<IslandPropInstance> Instances,
		Dictionary<int, IslandPlacementInstance> Origins);

	private static PlacementResult LoadPlacements(
		IslandScene scene,
		GameProfile profile,
		IGameDataSource source,
		IReadOnlyList<IslandPropInstance> instances,
		List<PropModel> models,
		List<string> materialIndexOutOfRange)
	{
		List<string> placementWaterfalls = new();
		(List<IslandPlacementInstance> placementInstances, List<string> placementNotDrawable, List<string> placementMissing, List<string> placementUnresolved) =
			IslandPlacementAssets.ResolveInstances(scene, profile, source, placementWaterfalls);
		List<IslandPropInstance> allInstances = new(instances);
		Dictionary<int, IslandPlacementInstance> placementOrigins = new();
		Dictionary<string, int[]> placementMeshIndex = new(StringComparer.OrdinalIgnoreCase);
		Dictionary<string, PlacementGraphic> placementGraphics = new(StringComparer.OrdinalIgnoreCase);
		HashSet<string> reportedConfigs = new(StringComparer.OrdinalIgnoreCase);
		// Paths the shipped .cfg/.prp documents name and the install does not hold (a stale path or
		// an unshipped LOD). They are data conditions, printed as RenderOmission, not reader failures.
		List<string> placementMissingFiles = new();
		HashSet<string> cutoutConfigs = new(StringComparer.OrdinalIgnoreCase);
		HashSet<string> invisibleConfigs = new(StringComparer.OrdinalIgnoreCase);
		HashSet<string> propConfigs = new(StringComparer.OrdinalIgnoreCase);
		int placementModels = 0;
		int placementDrawn = 0;
		int cutoutModels = 0;
		int cutoutPlacements = 0;
		int invisibleModels = 0;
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
			if (!placementGraphics.TryGetValue(placement.ConfigPath, out PlacementGraphic? graphic))
			{
				graphic = PlacementGraphic.Resolve(source, placement.ConfigPath);
				foreach (string line in graphic.Missing)
				{
					if (reportedConfigs.Add(line))
					{
						// A bare path is a child file the shipped document names and the install
						// does not hold (a stale or region-specific path); an entry with a reason
						// suffix is a file that exists and failed to read, which stays unresolved.
						if (!line.Contains(": ", StringComparison.Ordinal))
						{
							placementMissingFiles.Add($"{placement.ConfigPath}: {line}");
						}
						else
						{
							placementUnresolved.Add($"{placement.ConfigPath}: {line}");
						}
					}
				}
				placementGraphics[placement.ConfigPath] = graphic;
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
				if (part.InvisibleAtStart)
				{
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
					string meshError;
					RdmMesh? mesh;
					if (part.DecalGrid is { } decalGrid)
					{
						mesh = DecalMesh.Build(decalGrid.Columns, decalGrid.Rows);
						meshError = "";
					}
					else if (source.TryFind(part.MeshPath, out _))
					{
						mesh = RdmMesh.Read(source.Read(part.MeshPath), part.MeshPath, out meshError);
					}
					else
					{
						mesh = null;
						meshError = "not present in this data source";
					}
					if (mesh == null)
					{
						if (reportedConfigs.Add(part.MeshPath))
						{
							if (meshError == "not present in this data source")
							{
								// The shipped .cfg names this .rdm and the install does not hold it,
								// e.g. a LOD the archive does not ship. docs/anno1800/island/PROP-MODELS.md records
								// that the engine's LOD-sibling rule is not recovered, so no other
								// LOD is substituted; the model is omitted and the path is printed.
								placementMissingFiles.Add($"{part.MeshPath}: named by {placement.ConfigPath}, which this data source does not hold");
							}
							else
							{
								placementUnresolved.Add($"{part.MeshPath}: named by {placement.ConfigPath}, .rdm could not be decoded ({meshError})");
							}
						}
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
						models.Add(new PropModel
						{
							DeclaredPath = part.MeshPath,
							DescriptorPath = placement.ConfigPath,
							Type = part.Type,
							AlwaysVisible = part.AlwaysVisible,
							// Only the .prp branch of PlacementGraphic fills part.Type; a .cfg MODEL
							// part leaves it empty and has no <Type> in the document.
							TypeFromPropDocument = part.Type.Length != 0,
							Mesh = SliceForMaterial(mesh, materialKey)!,
							LevelMeshes = part.DecalGrid != null ? null : ReadLevelMeshes(source, part.MeshPath, level => SliceForMaterial(level, materialKey)),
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
							UseTerrainTint = part.UseTerrainTint,
							BoostTerrainTint = part.BoostTerrainTint,
							TerrainDecal = part.DecalGrid != null,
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
				if (modelIndices.Length > 0)
				{
					// The part's local offset is expressed in the object's local space, so the
					// placement's own scale multiplies it before the placement rotation. The part's
					// scale then composes with the placement scale (uniform scales, as the shipped
					// objects use).
					Vector3 local = Vector3.Transform(part.Offset * placementScale, rotation);
					Float3 position = new(placement.Position.X + local.X, placement.Position.Y + local.Y, placement.Position.Z + local.Z);
					Quaternion partRotation = Quaternion.Normalize(part.Rotation * rotation);
					Vector3 instanceScale = placementScale * part.Scale;
					foreach (int index in modelIndices)
					{
						placementOrigins[allInstances.Count] = placement;
						// <Colors> is the per-instance colour: the engine picks one authored entry per
						// instance and the shipped plant/SimplePBR shaders multiply it into the base
						// colour (data3.x -> UnpackPropColor, functions_prop.fxh:101-110). The pick itself
						// is random in the engine and its seed is not recovered, so the viewer hashes the
						// instance's world position (viewer rule, printed once by ReportPaletteChoice).
						Vector4 instanceColor = PaletteColor(part.Colors, position, placement.Color);
						allInstances.Add(new IslandPropInstance(index, position, partRotation, new Float3(instanceScale.X, instanceScale.Y, instanceScale.Z), instanceColor, false));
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
		int placementNotDrawableCount = placementNotDrawable.Distinct(StringComparer.Ordinal).Count();
		int placementMissingCount = placementMissing.Concat(placementMissingFiles).Distinct(StringComparer.Ordinal).Count();
		Console.WriteLine($"placement {placementInstances.Count:N0} resolved instance(s) -> {placementModels:N0} GPU mesh(es), {placementDrawn:N0} draw instance(s), {placementNotDrawableCount:N0} non-drawable placement(s), {placementMissingCount:N0} named-file(s) not shipped, {placementUnresolved.Distinct(StringComparer.Ordinal).Count():N0} placement unresolved reference(s), {scene.PropUnresolved.Count:N0} prop resource(s) NOT FOUND (printed below)");
		if (placementMissingCount > 0)
		{
			Console.WriteLine($"RenderOmission  placement named-file not shipped: {placementMissingCount} path(s) named by the shipped .cfg/.prp documents are not in this data source (a stale path or an unshipped LOD); the engine's LOD-sibling rule is not recovered (docs/anno1800/island/PROP-MODELS.md open question 7), so no other file is substituted and those models are not drawn");
			foreach (string line in placementMissing.Concat(placementMissingFiles).Distinct(StringComparer.Ordinal))
			{
				Console.WriteLine($"           {line}");
			}
		}
		if (splitDrawModels > 0)
		{
			Console.WriteLine($"placement per-instance materials: {splitMeshPaths.Count} .rdm mesh(es) carry 2+ meshInfo instances with differing material indices (meshInfo+0x08) and were split into {splitDrawModels} draw model(s) — one per instance material, each over its own index slice — adding {splitExtraDrawInstances:N0} draw instance(s); every other mesh keeps one draw model and its draw instance count is unchanged");
		}
		Console.WriteLine($"placement .cfg material: {diffuseBound} mesh(es) bound their own <cModelDiffTex> (_0.dds), {placementDiffuseMissing} cModelDiffTex NOT FOUND, {diffuseDisabled} with DIFFUSE_ENABLED=0 (the model shader's (0.5,0.5,0.5,1) constant), {normalBound} bound <cModelNormalTex>");
		Console.WriteLine($"placement terrain material: cPropTerrainDiffuseTex {placementTerrainDiffuseResolved} resolved / {placementTerrainDiffuseMissing} NOT FOUND / {placementTerrainDiffuseNoKey} no key, cPropTerrainNormalTex {placementTerrainNormalResolved} resolved / {placementTerrainNormalMissing} NOT FOUND / {placementTerrainNormalNoKey} no key; a placed Terrain .prp engages the tri-planar material only when both resolve and its diffuse binds (prop_terrain.fx:112-118,416-491)");
		if (TextureRelocations.Count > 0)
		{
			Console.WriteLine(
				$"RenderOmission  placement material relocated: {TextureRelocations.Count} declared texture path(s) " +
				"name a directory the install does not carry; exactly one shipped .dds has the declared stem and is " +
				"used instead (viewer resolution rule, not a shipped mapping)");
			foreach (string line in TextureRelocations)
			{
				Console.WriteLine($"           {line}");
			}
		}
		Console.WriteLine($"placement PROPCONTAINER: {propParts:N0} PROP mesh draw(s) from {propConfigs.Count} config(s) use the container's shipped <Position>/<Rotation>/<Scale> inside {propPlacements:N0} placement(s)");
		Console.WriteLine($"placement repeated sibling PROPs: {PlacementGraphic.RepeatedSiblingProps:N0} PROP node(s) name a file their config already lists (each is its own instance at its own transform; before 2026-11-07 a whole-placement visited set dropped them){(PlacementGraphic.RepeatedSiblingExample is { } ex ? " - e.g. " + ex : "")}");
		Console.WriteLine($"placement scale: {scaledDrawInstances:N0} draw instance(s) apply a shipped non-unit <Scale> from {scaledPartKeys.Count:N0} distinct part transform(s) (MODEL <Transformer>/ORIENTATION_TRANSFORM and PROPCONTAINER PROP <Scale.x/y/z>); every other part draws at (1,1,1)");
		Console.WriteLine($"RenderOmission  placement cutout volumes: {cutoutModels} MODEL(s) in {cutoutConfigs.Count} .cfg file(s) ({cutoutPlacements} placement instance(s)) declare <CUT_OUT_WATER>1</CUT_OUT_WATER> or <CUT_OUT_TERRAIN>1</CUT_OUT_TERRAIN>; they cut water/terrain inside the object's footprint and are not surfaces (their MATERIAL carries no texture key and their .rdm is position-only P4h), so they are not drawn");
		if (invisibleModels > 0)
		{
			Console.WriteLine($"RenderOmission  placement start-invisible models: {invisibleModels} MODEL part(s) in {invisibleConfigs.Count} .cfg file(s) ({invisiblePlacements} placement instance(s)) carry a <Transformer><ConfigType>COLOR_TRANSFORM</ConfigType> with <StartInvisible>1</StartInvisible> or an ApplyAlways state at <Color.a>0</Color.a> (e.g. 3rd_party_06_platform_trim_complete_01.cfg's 21.838-scaled mining-blocker decal); the engine does not draw them until a runtime sequence fades them in, which the viewer does not simulate, so they are not drawn");
		}
		if (untexturableModels > 0)
		{
			Console.WriteLine($"RenderOmission  placement meshes without a UV semantic: {untexturableModels} MODEL mesh(es) decode to a position-only format (P4h), so every vertex would carry UV (0,0) and the surface would sample a single texel; not drawn");
		}
		if (diffuseUnnamed > 0)
		{
			Console.WriteLine($"RenderOmission  placement unnamed diffuse: {diffuseUnnamed} MODEL material(s) set DIFFUSE_ENABLED=1 but name no <cModelDiffTex> (the shipped resident configs do this); the white 1x1 default is bound without the shader's (0.5,0.5,0.5,1) constant, because what the engine binds for a declared-but-unnamed texture is not recoverable from the shipped files");
		}
		if (placementPropsWithoutMaterial > 0)
		{
			Console.WriteLine($"RenderOmission  placement prop without a material: {placementPropsWithoutMaterial} .prp part(s) declare no <Material>; the neutral white record is bound, as the PropGrid path does");
		}
		if (untexturedModels > 0)
		{
			Console.WriteLine($"RenderOmission  placement untextured MODEL(s): {untexturedModels} MODEL mesh(es) bind a MATERIAL that declares no texture key at all (no cModelDiffTex/cModelNormalTex/cModelMetallicTex, only cDiffuseColor/cGlossinessFactor/cMetallicLowPoly/cGlow — the shipped 1x1_ground_decal_01 'mining blocker' MODEL is one, at <Scale>21.838</Scale>); nothing shipped says what to sample, so they are not drawn");
		}
		if (metallicDeclared > 0 || placementMetallicNoKey > 0)
		{
			Console.WriteLine($"props    metallic/AO: {metallicDeclared} draw model(s) with METALLIC_TEX_ENABLED and a path: {placementMetallicResolved} resolved, {placementMetallicMissing} NOT FOUND; {placementMetallicNoKey} enabled with no cModelMetallicTex. A resolved map samples cModelMetallicTex (R metallic, A AO) as the compiled psProp does (03_psProp.asm:361-386,495-545)");
		}
		if (authoredAlphaRefs > 0)
		{
			Console.WriteLine($"RenderOmission  placement alpha reference: {authoredAlphaRefs} .cfg MATERIAL(s) author a <cAlphaRef> other than the shader's 0.3; the model material shader clips against the hardcoded #define ALPHA_REF 0.3 (include/model_materials.fxh:39) and no shipped model effect reads cAlphaRef, so 0.3 is used and the authored value is not honoured");
		}
		Console.WriteLine("props    model glow (model family only): FixBC7GlowArtifacts(normal.b) * GammaToLinear(cEmissiveColor) * cGlowBrightness added, base colour * (1 - glow) (model_common.fxh:428-430,466,516-528; functions_lighting_base.fxh:178,283); GLOW_ENABLED from the .cfg/.prp MATERIAL (absent = the material's shader has no glow define: off), cEmissiveColor from the MATERIAL, and the effect's declared default 2.0 only when GLOW_ENABLED is set and the colour is absent (model_materials.fxh:269-286). A Plant or Terrain prop never glows: prop_plant.fx:607 and prop_terrain.fx pass Glow = (0,0,0,0), so a Plant MATERIAL's <GLOW_ENABLED>/<cEmissiveColor> (5 of the 335 shipped vegetation material configurations carry both) has no consumer");
		Console.WriteLine("RenderOmission  placement night glow: NIGHT_GLOW_ENABLED / cNightGlowMap (model_common.fxh:470-512) depends on cDayNight and cTimeOfDay.yzw, whose inputs are not recovered");
		Console.WriteLine("RenderOmission  placement shading: the Direction->yaw axis/sign is inferred from the single scalar field the document carries, and a .cfg MODEL's PARALLAX_MAPPING_ENABLED / SELF_SHADOWING_ENABLED / WIND_RIPPLES_ENABLED are not applied");
		if (placementNotDrawable.Count > 0)
		{
			// The shipped asset/config for these declares no mesh, so the viewer draws nothing there.
			// It is an omission with evidence, not a resolution failure.
			Console.WriteLine($"RenderOmission  placement: {placementNotDrawable.Distinct(StringComparer.Ordinal).Count():N0} placement(s) name no drawable mesh in the shipped documents (audio spots, light-only and particle-only configs) and are not drawn.");
			foreach (string line in placementNotDrawable.Distinct(StringComparer.Ordinal))
			{
				Console.WriteLine($"           {line}");
			}
		}
		// Waterfalls are placed as asset GUIDs (VisualObject/VisualSoundEmitter/AudioSpots), so they
		// only become visible here, after assets.xml is resolved. They are effect objects with no
		// mesh (the .cfg drives .rdp particle streams), so they land in the non-drawable list above;
		// name the placements explicitly instead of leaving them inside a generic count.
		if (placementWaterfalls.Count > 0)
		{
			// A waterfall is one visual effect object per fall plus top/stream/bottom AudioSpots. The
			// spots are sound-only (the audio path is already reported as RO-AUDIO); counting them as
			// undrawn geometry overstated the omission.
			int visualWaterfalls = placementWaterfalls.Count(line =>
				line.Contains("[VisualObject]", StringComparison.Ordinal) || line.Contains("[VisualSoundEmitter]", StringComparison.Ordinal));
			int audioWaterfallSpots = placementWaterfalls.Count - visualWaterfalls;
			IEnumerable<string> visualSamples = placementWaterfalls
				.Where(line => line.Contains("[VisualObject]", StringComparison.Ordinal) || line.Contains("[VisualSoundEmitter]", StringComparison.Ordinal))
				.Distinct(StringComparer.Ordinal)
				.Take(4);
			Console.WriteLine($"water    waterfalls: {visualWaterfalls} visual effect object(s), {audioWaterfallSpots} audio spot(s){(visualWaterfalls > 0 ? "; first: " + string.Join("; ", visualSamples) : "")}");
			if (visualWaterfalls > 0)
			{
				Log.Info("water.waterfalls",
					$"water: {visualWaterfalls} placed waterfall effect object(s) resolve to the shipped effect documents (data/graphics/effects/water/waterfall_*.cfg with .rdp particle streams); the waterfall pass (Passes/WaterfallPass.cs) draws them - see water.waterfalls.draw for the emitter/stream count; {audioWaterfallSpots} audio spot(s) are sound-only and covered by RO-AUDIO");
			}
		}
		foreach (string line in placementUnresolved.Distinct(StringComparer.Ordinal))
		{
			Console.WriteLine($"NOT FOUND  placement {line}");
		}
		return new PlacementResult(allInstances, placementOrigins);
	}
}
