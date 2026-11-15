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

/// <summary>
/// Assembles the island's props from the game's own data, following the chain proven in
/// docs/anno1800/island/PROP-MODELS.md:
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
public sealed class PropScene
{
	/// <summary>
	/// Island resources already reported as missing, so one absent atlas named by many islands prints
	/// once per process. The viewer runs one island per process, but a multi-island run exists.
	/// </summary>
	private static readonly HashSet<string> ReportedUnresolvedResources = new(StringComparer.OrdinalIgnoreCase);

	public required IReadOnlyList<PropModel> Models { get; init; }
	public required IReadOnlyList<IslandPropInstance> Instances { get; init; }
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

	public int VertexCount => Models.Sum(m => m.Mesh.Vertices.Length);
	public int TriangleCount => Models.Sum(m => m.Mesh.Indices.Length / 3);

	/// <summary>Instance-weighted totals, i.e. what the draw actually submits.</summary>
	public long InstanceVertices => Instances.Sum(i => i.FileIndex >= 0 && i.FileIndex < Models.Count ? (long)Models[i.FileIndex].Mesh.Vertices.Length : 0);
	public long InstanceTriangles => Instances.Sum(i => i.FileIndex >= 0 && i.FileIndex < Models.Count ? (long)Models[i.FileIndex].Mesh.Indices.Length / 3 : 0);

	public static PropScene Load(IslandScene scene, IGameDataSource source, GameProfile profile)
	{
		TextureRelocations.Clear();
		_ddsByName = null;
		PropDescriptor.ResetReports();
		List<PropModel> models = new();
		List<string> unresolved = new();
		int descriptors = 0;
		int meshes = 0;
		int diffuseResolved = 0;
		int diffuseMissing = 0;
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
				// Anno 117 ships its PropGrid prop documents as <prop>.cfg — the same object config the
				// placement path reads — and Anno 1800 ships none (0 of its 94 prop files, 0 of its 7,927
				// object configs is reached here), so this branch is the 117 path and leaves 1800 alone.
				//
				// The document's MODEL <FileName> is the authoring .fbx, whose cooked mesh is the
				// same-stem sibling .rdm (LodSibling). The walk is PlacementGraphic's, so a document
				// that composes [[FILE]]/[[PROP]] children or a Terrain DECAL reaches the same parts the
				// placement path would draw, with the transform the document authors for each part.
				cfgDocuments++;
				byte[] cfgBytes = source.Read(descriptorPath);
				if (ObjectConfigFormat.Detect(cfgBytes, out _) == ObjectConfigContainer.XmlText)
				{
					string cfgText = ObjectConfigFormat.DecodeXmlText(cfgBytes);
					foreach (Match meshReference in Regex.Matches(cfgText, "<FileName>([^<]+)</FileName>", RegexOptions.CultureInvariant))
					{
						string named = meshReference.Groups[1].Value.Replace('\\', '/').Trim();
						if (!named.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
						{
							continue;
						}
						cfgFbxReferences++;
						if (source.TryFind(named[..^4] + ".rdm", out _))
						{
							cfgFbxResolved++;
						}
						else
						{
							cfgFbxMissing++;
							// Named once per process: a prop document shared by many islands must not
							// repeat the miss on each island's load.
							if (reportedCfgMesh.Add(named))
							{
								cfgMissingMesh.Add($"{named}: the .cfg names the authoring .fbx and this install holds no same-stem sibling {named[..^4]}.rdm; the cooked mesh is not shipped for this part, so it is not drawn (no other file is substituted)");
							}
						}
					}
				}
				PlacementGraphic graphic = PlacementGraphic.Resolve(source, descriptorPath);
				foreach (string line in graphic.Missing)
				{
					if (line.Contains(": ", StringComparison.Ordinal))
					{
						unresolved.Add($"{descriptorPath}: {line}");
					}
					else
					{
						cfgMissingMesh.Add($"{line}: named by {descriptorPath}, which this data source does not hold");
					}
				}
				List<PropModel> docModels = new();
				List<CfgPartSlot> docSlots = new();
				foreach (PlacementPart part in graphic.Parts)
				{
					cfgParts++;
					if (part.InvisibleAtStart)
					{
						// The document's COLOR_TRANSFORM starts it invisible; the sequence that fades it
						// in is runtime state the viewer does not simulate (same rule as the placement path).
						cfgInvisibleParts++;
						continue;
					}
					if (part.FromProp)
					{
						cfgNestedParts++;
					}
					RdmMesh? partMesh;
					string partError;
					if (part.DecalGrid is { } decalGrid)
					{
						partMesh = DecalMesh.Build(decalGrid.Columns, decalGrid.Rows);
						partError = "";
						cfgDecalParts++;
					}
					else if (source.TryFind(part.MeshPath, out _))
					{
						partMesh = RdmMesh.Read(source.Read(part.MeshPath), part.MeshPath, out partError);
					}
					else
					{
						partMesh = null;
						partError = "";
					}
					if (partMesh == null)
					{
						if (partError.Length > 0)
						{
							unresolved.Add($"{part.MeshPath}: {partError}");
						}
						continue;
					}
					if (part.DecalGrid == null)
					{
						meshes++;
					}
					// The same per-material split the placement path applies: a .rdm whose meshInfo
					// instances bind different materials becomes one draw model per material.
					foreach (IGrouping<int, RdmMesh.RdmMeshInstance> group in partMesh.Instances.GroupBy(instance => instance.MaterialIndex))
					{
						ObjectMaterial cfgMaterial = part.Materials.Count == 0
							? ObjectConfig.DefaultMaterial
							: group.Key >= 0 && group.Key < part.Materials.Count
								? part.Materials[group.Key]
								: part.Materials[0];
						if (part.Materials.Count > 0 && (group.Key < 0 || group.Key >= part.Materials.Count))
						{
							materialIndexOutOfRange.Add(
								$"{part.MeshPath}: mesh instance material index {group.Key} but the part declares {part.Materials.Count} material(s); Materials[0] used");
						}
						if (cfgMaterial.Cutout)
						{
							cfgCutoutParts++;
							continue;
						}
						if (!partMesh.HasUv)
						{
							cfgNoUvParts++;
							continue;
						}
						if (cfgMaterial.DiffusePath == null && cfgMaterial.NormalPath.Length == 0 && cfgMaterial.MetallicPath.Length == 0
							&& !cfgMaterial.NormalEnabled && !cfgMaterial.MetallicEnabled)
						{
							cfgUntexturedParts++;
							continue;
						}
						string? cfgDiffuse = cfgMaterial.DiffuseEnabled ? ResolveTexture(source, cfgMaterial.DiffusePath) : null;
						string? cfgNormal = cfgMaterial.NormalEnabled ? ResolveTexture(source, cfgMaterial.NormalPath) : null;
						string? cfgMetallic = cfgMaterial.MetallicEnabled && cfgMaterial.MetallicPath.Length > 0 ? ResolveTexture(source, cfgMaterial.MetallicPath) : null;
						if (cfgMaterial.DiffuseEnabled)
						{
							if (cfgDiffuse != null) cfgDiffuseBound++; else if (cfgMaterial.DiffusePath != null) cfgDiffuseMissing++;
						}
						if (cfgNormal != null) cfgNormalBound++;
						if (cfgMetallic != null) cfgMetallicBound++;
						RdmMesh?[]? levels = part.DecalGrid != null
							? null
							: ReadLevelMeshes(source, part.MeshPath, level => SliceForMaterial(level, group.Key), CfgLevelPath);
						cfgLevelMeshes += levels?.Count(level => level != null) ?? 0;
						docModels.Add(new PropModel
						{
							DeclaredPath = declared,
							DescriptorPath = descriptorPath,
							// A .cfg MODEL part has no <Type>; "Decal" is the walker's marker for a
							// generated terrain decal grid (the same value the placement path passes).
							Type = part.Type,
							AlwaysVisible = part.AlwaysVisible,
							TypeFromPropDocument = part.Type.Length != 0,
							Mesh = SliceForMaterial(partMesh, group.Key)!,
							LevelMeshes = levels,
							Material = CfgMaterial(cfgMaterial, part.Type),
							DiffusePath = cfgDiffuse,
							NormalPath = cfgNormal,
							MetallicPath = cfgMetallic,
							UseTerrainTint = part.UseTerrainTint,
							BoostTerrainTint = part.BoostTerrainTint,
							TerrainDecal = part.DecalGrid != null,
						});
						docSlots.Add(new CfgPartSlot(i, part.Offset, part.Rotation, part.Scale));
					}
				}
				cfgDrawModels += docModels.Count;
				if (docModels.Count == 0)
				{
					models.Add(PropModel.Empty(declared));
					continue;
				}
				models.Add(docModels[0]);
				cfgPartSlots[i] = [docSlots[0]];
				for (int extra = 1; extra < docModels.Count; extra++)
				{
					cfgExtraModels.Add((i, docModels[extra], docSlots[extra]));
				}
				continue;
			}
			if (!descriptorPath.EndsWith(".prp", StringComparison.OrdinalIgnoreCase))
			{
				// Only the same-stem .brp ships. A .brp is a FileDB document, not the .prp display
				// descriptor: shipped ones carry LowPolyData (distance clusters) or only a Prop/ProbeGrid
				// of SH light probes (rocks_coast/rock_coast_01..03.brp: no mesh or material reference).
				// No shipped document read here links the prop to a mesh, so nothing is drawn and the
				// gap is classified, not counted as an unresolved reference (docs/anno1800/island/PROP-MODELS.md §5).
				Console.WriteLine($"RenderOmission  prop {declared}: the .prp display descriptor is not shipped; only {descriptorPath} is, and a .brp names no display mesh, so this PropGrid prop is not drawn (docs/anno1800/island/PROP-MODELS.md §5)");
				models.Add(PropModel.Empty(declared));
				continue;
			}

			PropDescriptor? descriptor = PropDescriptor.Read(Encoding.UTF8.GetString(source.Read(descriptorPath)), descriptorPath, out string error);
			if (descriptor == null)
			{
				unresolved.Add($"{descriptorPath}: {error}");
				models.Add(PropModel.Empty(declared));
				continue;
			}
			descriptors++;

			if (!source.TryFind(descriptor.MeshFileName, out _))
			{
				unresolved.Add($"{descriptorPath}: mesh {descriptor.MeshFileName} NOT FOUND");
				models.Add(PropModel.Empty(declared));
				continue;
			}
			RdmMesh? mesh = RdmMesh.Read(source.Read(descriptor.MeshFileName), descriptor.MeshFileName, out string meshError);
			if (mesh == null)
			{
				unresolved.Add($"{descriptor.MeshFileName}: {meshError}");
				models.Add(PropModel.Empty(declared));
				continue;
			}
			meshes++;
			RdmMesh shippedMesh = mesh;

			// The mesh instance names which of the descriptor's materials it uses (meshInfo+0x08,
			// RdmMesh.MaterialIndex). Binding Materials[0] unconditionally silently drew the wrong
			// material on the shipped meshes whose first instance carries index 1.
			PropMaterial material = PropMaterial.Default;
			if (descriptor.Materials.Count == 0)
			{
				// The .prp declares no <Material> at all: the neutral white/opaque record draws the
				// mesh untextured. Nothing shipped says what to bind, so it is counted and reported.
				propsWithoutMaterial++;
			}
			if (descriptor.Materials.Count > 0)
			{
				int materialIndex = mesh.MaterialIndex;
				if (materialIndex >= 0 && materialIndex < descriptor.Materials.Count)
				{
					material = descriptor.Materials[materialIndex];
					if (materialIndex != 0)
					{
						materialIndexBound++;
					}
				}
				else
				{
					material = descriptor.Materials[0];
					materialIndexOutOfRange.Add(
						$"{descriptorPath}: mesh instance material index {materialIndex} but the descriptor declares {descriptor.Materials.Count} material(s); Materials[0] used");
				}
			}
			string? diffuse = ResolveTexture(source, material.DiffusePath);
			if (material.DiffusePath != null)
			{
				if (diffuse != null) diffuseResolved++; else diffuseMissing++;
			}
			if (mesh.Instances.Count > 1
				&& mesh.Instances.Select(instance => instance.MaterialIndex).Distinct().Count() > 1
				&& reportedMultiInstanceProps.Add(descriptor.MeshFileName))
			{
				// The PropGrid path keeps one PropModel (one material) per descriptor; a .rdm whose
				// instances bind different materials would need the placement path's per-instance
				// split, which the PropGrid instance mapping (one FileIndex per prop) does not carry.
				Console.WriteLine($"RenderOmission  {descriptor.MeshFileName}: this .rdm carries {mesh.Instances.Count} mesh instances with differing material indices (meshInfo+0x08: {string.Join(", ", mesh.Instances.Select(instance => instance.MaterialIndex))}) but the PropGrid prop draw binds one material per prop (Materials[{mesh.MaterialIndex}]); the per-instance material split the placement path applies is not applied here");
			}

			// ENABLE_TERRAIN_MATERIAL is a Terrain-effect define (prop_terrain.fx:112-118); both terrain
			// textures must resolve, else the prop keeps its own diffuse and the gap is counted.
			string? terrainDiffuse = null;
			string? terrainNormal = null;
			if (string.Equals(descriptor.Type, "Terrain", StringComparison.Ordinal) && material.TerrainMaterial)
			{
				terrainDiffuse = ResolveTexture(source, material.TerrainDiffusePath);
				terrainNormal = ResolveTexture(source, material.TerrainNormalPath);
				if (terrainDiffuse == null || terrainNormal == null)
				{
					terrainMaterialMissing.Add($"{descriptorPath}: cPropTerrainDiffuseTex {material.TerrainDiffusePath ?? "(none)"} -> {terrainDiffuse ?? "NOT FOUND"}, cPropTerrainNormalTex {material.TerrainNormalPath ?? "(none)"} -> {terrainNormal ?? "NOT FOUND"}");
					terrainDiffuse = null;
					terrainNormal = null;
				}
				else
				{
					terrainMaterialResolved++;
					if (material.TerrainRepetition is null)
					{
						terrainRepetitionDefaulted++;
					}
				}
			}

			// cPropNormalTex. The Terrain effect samples it unconditionally (prop_terrain.fx:388, no
			// define) and decodes it as normalize(mul(n.rbg, (T, N, B))) with VS-negated tangents
			// (:372-373, :405-412) - algebraically x*T + y*B + z*N, the decode PropPS already runs for
			// SimplePBR (prop_simple_pbr.fx:165-166). Plant gates the map on NORMAL_MAP_ENABLED
			// (prop_plant.fx:72-78, default false) and decodes x*T + y*B + z*N (:583-595) with tangents
			// NOT negated (:452-454); PropVS negates for every family, so a Plant mesh is uploaded with
			// pre-negated tangents and the two negations cancel.
			string? propNormal = null;
			bool isTerrain = string.Equals(descriptor.Type, "Terrain", StringComparison.Ordinal);
			bool isPlant = string.Equals(descriptor.Type, "Plant", StringComparison.Ordinal);
			if (isPlant)
			{
				if (mesh.Vertices.Length > 0 && mesh.Vertices[0].HasColor0) plantMaskMeshes++; else plantNoMaskMeshes++;
			}
			if ((isTerrain || (isPlant && material.NormalMapEnabled)) && !string.IsNullOrEmpty(material.NormalPath))
			{
				propNormal = ResolveTexture(source, material.NormalPath);
				if (propNormal != null)
				{
					if (isPlant) { plantPropNormalResolved++; mesh = NegateTangents(mesh); } else terrainPropNormalResolved++;
				}
				else if (isPlant) plantPropNormalMissing++; else terrainPropNormalMissing++;
			}
			// SimplePBR: the model effect's own switch and packing. prop_simple_pbr.fx has no normal
			// sampling of its own — its pixel shader fills a PSModelInput and calls psPbrDefault
			// (:215-238), so the map is gated by NORMAL_ENABLED (:83,107,164,224) and packed like
			// cModelNormalTex: xy = tangent normal, z rebuilt, b = glow, a = gloss
			// (model_common.fxh:392-460). PropGlossEncoding already returns the model value
			// (1 + cGlossinessFactor) for this family, so binding it here is enough.
			bool isModelFamily = !isTerrain && !isPlant;
			if (isModelFamily && material.ModelNormalEnabled)
			{
				if (string.IsNullOrEmpty(material.ModelNormalPath))
				{
					simplePropNormalNoKey++;
				}
				else
				{
					propNormal = ResolveTexture(source, material.ModelNormalPath);
					if (propNormal != null)
					{
						simplePropNormalResolved++;
					}
					else
					{
						simplePropNormalMissing++;
					}
				}
			}
			// Metallic: the model effect gates cModelMetallicTex on METALLIC_TEX_ENABLED, the same
			// rule the .cfg reader applies (ObjectConfig.cs:326), and a shipped SimplePBR .prp
			// writes the key. The PropGrid path used to parse the path and drop it.
			string? propMetallic = null;
			if (isModelFamily && material.MetallicEnabled)
			{
				if (string.IsNullOrEmpty(material.MetallicPath))
				{
					simplePropMetallicNoKey++;
				}
				else
				{
					propMetallic = ResolveTexture(source, material.MetallicPath);
					if (propMetallic != null)
					{
						simplePropMetallicResolved++;
					}
					else
					{
						simplePropMetallicMissing++;
					}
				}
			}

			models.Add(new PropModel
			{
				DeclaredPath = declared,
				DescriptorPath = descriptorPath,
				Type = descriptor.Type,
				AlwaysVisible = descriptor.AlwaysVisible,
				TypeFromPropDocument = true,
				Colors = descriptor.Colors,
				UseTerrainTint = descriptor.UseTerrainTint,
				TerrainTintIntensity = descriptor.TerrainTintIntensity,
				BoostTerrainTint = descriptor.BoostTerrainTint,
				Mesh = mesh,
				LevelMeshes = ReadLevelMeshes(source, descriptor.MeshFileName, level => ReferenceEquals(mesh, shippedMesh) ? level : NegateTangents(level)),
				Material = material,
				DiffusePath = diffuse,
				NormalPath = propNormal,
				MetallicPath = propMetallic,
				TerrainDiffusePath = terrainDiffuse,
				TerrainNormalPath = terrainNormal,
			});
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
		Console.WriteLine($"props    diffuse {diffuseResolved} resolved, {diffuseMissing} missing (psd -> <stem>_0.dds)");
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
		instances = allInstances;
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
		(Vector3? grassTint, string? grassTintSource) = ReadGrassTint(scene, source);
		return new PropScene
		{
			Models = models,
			Instances = instances,
			Unresolved = unresolved,
			PlacementOrigins = placementOrigins,
			AmbientPath = scene.Ambient.Path,
			GrassTint = grassTint,
			GrassTintSource = grassTintSource,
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
	private static (Vector3? Tint, string? Source) ReadGrassTint(IslandScene scene, IGameDataSource source)
	{
		if (scene.Ambient.Path is not { } path || !source.TryFind(path, out _))
		{
			return (null, null);
		}
		string text = Encoding.UTF8.GetString(source.Read(path));
		Match match = Regex.Match(text, @"<GrassTint>\s*<r>([^<]*)</>\s*<g>([^<]*)</>\s*<b>([^<]*)</>", RegexOptions.CultureInvariant);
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
		Console.WriteLine($"NOT FOUND  {path} <GrassTint> is not three numbers; the grass tint is not applied");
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

		Log.Omission("RO-PROP-SET", key,
			$"vegetation set '{vegetation.Name}' (prop_sets.xml {listed}) is read ({set.Sections.Count} section(s), {set.PropCount} prop(s) above) but not scattered. "
			+ "The engine scatters it in the compute pass data/shaders/fx/prop_generate.fx csPropGenerateExecute:274-455: a hexagonal candidate lattice per chunk "
			+ "(cHexagonOffset/cCircleRadius/cCircleCount:289-313), a density MRT built from the chunk's static prop objects as one gradient blob per object "
			+ "(vsPropDensity/psPropDensity:102-139, summed additively, then blurred by PropDensityBlurH/V:497-525), a band test against the section's "
			+ "ThresholdMin/ThresholdMax (the VegetateThreshold pair when SampleVegetateMask>0.7:339-348; SampleVegetateMask is cTerrainVegetateMask, "
			+ "include/functions_terrain.fxh:196-201), rejection under water (:362) and above a 35 slope difference over the section Radius (:383-390), then a "
			+ "dominant-terrain-material lookup whose GroundType picks the prop (:403-445). Its CPU inputs are NOT recovered - cHexagonOffset, cCircleRadius, "
			+ "cCircleCount, cMatIDBlockSize, the density MRT's size/contents and the ThresholdMin/Max scaling are filled from CPropManager (constructor "
			+ "0x141e8e870, CPropManager string 0x14520b2b8, cbPropGenerate resolved at 0x141e910f4) - and the per-instance pick by Probability, the scale in "
			+ "[MinScaleFactor, MaxScaleFactor], the rotation and the instance colour are chosen after the pass in code that was not located");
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

	/// <summary>Prefers <c>&lt;stem&gt;.prp</c>; falls back to the declared file (a <c>.brp</c>).</summary>
	internal static string? ResolveDescriptor(IGameDataSource source, string declared, out string reason)
	{
		reason = "";
		string stem = declared[..^Path.GetExtension(declared).Length].Replace('\\', '/');
		string prp = stem + ".prp";
		if (source.TryFind(prp, out _))
		{
			return prp;
		}
		if (source.TryFind(declared, out _))
		{
			return declared;
		}
		// The PropGrid can name a .prp the install does not ship while the same-stem .brp exists
		// (colony01_m_06: rocks_coast/rock_coast_01..03). Return the .brp so the caller classifies it.
		string brp = stem + ".brp";
		if (source.TryFind(brp, out _))
		{
			return brp;
		}
		reason = "descriptor NOT FOUND";
		return null;
	}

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
	private static PropMaterial CfgMaterial(ObjectMaterial material, string partType)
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
		};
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
				if (source.TryFind(path, out _))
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

	/// <summary>Resolves a shipped <c>.psd</c>/<c>.png</c> material path to its <c>_0.dds</c>.</summary>
	internal static string? ResolveTexture(IGameDataSource source, string? path)
	{
		if (string.IsNullOrWhiteSpace(path))
		{
			return null;
		}
		string stem = path[..^Path.GetExtension(path).Length].Replace('\\', '/');
		string? level = TextureQuality.Resolve(stem, TextureQuality.StartLevel, candidate => source.TryFind(candidate, out _));
		if (level != null)
		{
			return level;
		}
		string dds = stem + "_0.dds";
		// A shipped .cfg can name a directory the install no longer carries because the asset moved
		// between patches (campaign_moderate_enemy01_01: world_fair_02_diff.psd under
		// buildings/public/world_fair, shipped under campaign/buildings/tunnel/maps). When exactly
		// one shipped .dds carries the declared basename, use it and print the substitution; an
		// ambiguous or absent stem stays unresolved. This is a viewer resolution rule, not a
		// shipped mapping.
		_ddsByName ??= BuildDdsNameIndex(source);
		string name = Path.GetFileName(dds);
		if (_ddsByName.TryGetValue(name, out List<string>? matches) && matches.Count == 1)
		{
			string used = matches[0];
			TextureRelocations.Add($"{dds} -> {used}");
			return used;
		}
		return null;
	}

	private static Dictionary<string, List<string>>? _ddsByName;
	private static readonly List<string> TextureRelocations = new();

	private static Dictionary<string, List<string>> BuildDdsNameIndex(IGameDataSource source)
	{
		Dictionary<string, List<string>> index = new(StringComparer.OrdinalIgnoreCase);
		foreach (string path in source.Paths)
		{
			if (!path.EndsWith(".dds", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			string name = Path.GetFileName(path);
			if (!index.TryGetValue(name, out List<string>? list))
			{
				list = new List<string>();
				index[name] = list;
			}
			list.Add(path);
		}
		return index;
	}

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
	public required PropMaterial Material { get; init; }
	public required string? DiffusePath { get; init; }

	/// <summary>A <c>.cfg</c> Terrain <c>DECAL</c>: drawn by the <c>decal_pbr.fx</c> vertex rules in Prop.hlsl.</summary>
	public bool TerrainDecal { get; init; }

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
