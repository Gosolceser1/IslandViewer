using System.Text;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

public sealed partial class PropScene
{
	/// <summary>
	/// One Anno 1800 <c>.prp</c> display descriptor resolved into one draw model. The descriptor
	/// names the cooked <c>.rdm</c>; the mesh's first instance selects the material
	/// (<c>meshInfo+0x08</c>). A failure still returns an <see cref="PropModel.Empty"/> model and
	/// the reason in <see cref="Unresolved"/>, so the caller's per-file model index never shifts.
	/// </summary>
	private sealed record PrpDocumentLoad(
		PropModel Model,
		List<string> Unresolved,
		List<string> TerrainMaterialMissing,
		List<string> MaterialIndexOutOfRange,
		PrpDocumentCounters Counters);

	private sealed record PrpDocumentCounters(
		int Descriptors,
		int Meshes,
		int PropsWithoutMaterial,
		int MaterialIndexBound,
		int DiffuseResolved,
		int DiffuseMissing,
		int DiffuseDisabled,
		int TerrainMaterialResolved,
		int TerrainPropNormalResolved,
		int TerrainPropNormalMissing,
		int PlantMaskMeshes,
		int PlantNoMaskMeshes,
		int PlantPropNormalResolved,
		int PlantPropNormalMissing,
		int SimplePropNormalResolved,
		int SimplePropNormalMissing,
		int SimplePropNormalNoKey,
		int SimplePropMetallicResolved,
		int SimplePropMetallicMissing,
		int SimplePropMetallicNoKey,
		int TerrainRepetitionDefaulted);

	private static PrpDocumentLoad LoadPrpDocument(
		IGameDataSource source,
		string declared,
		string descriptorPath,
		HashSet<string> reportedMultiInstanceProps)
	{
		int descriptors = 0;
		int meshes = 0;
		int propsWithoutMaterial = 0;
		int materialIndexBound = 0;
		int diffuseResolved = 0;
		int diffuseMissing = 0;
		int diffuseDisabled = 0;
		int terrainMaterialResolved = 0;
		int terrainPropNormalResolved = 0;
		int terrainPropNormalMissing = 0;
		int plantMaskMeshes = 0;
		int plantNoMaskMeshes = 0;
		int plantPropNormalResolved = 0;
		int plantPropNormalMissing = 0;
		int simplePropNormalResolved = 0;
		int simplePropNormalMissing = 0;
		int simplePropNormalNoKey = 0;
		int simplePropMetallicResolved = 0;
		int simplePropMetallicMissing = 0;
		int simplePropMetallicNoKey = 0;
		int terrainRepetitionDefaulted = 0;
		List<string> unresolved = new();
		List<string> terrainMaterialMissing = new();
		List<string> materialIndexOutOfRange = new();
		PrpDocumentCounters Counters() => new(
			descriptors,
			meshes,
			propsWithoutMaterial,
			materialIndexBound,
			diffuseResolved,
			diffuseMissing,
			diffuseDisabled,
			terrainMaterialResolved,
			terrainPropNormalResolved,
			terrainPropNormalMissing,
			plantMaskMeshes,
			plantNoMaskMeshes,
			plantPropNormalResolved,
			plantPropNormalMissing,
			simplePropNormalResolved,
			simplePropNormalMissing,
			simplePropNormalNoKey,
			simplePropMetallicResolved,
			simplePropMetallicMissing,
			simplePropMetallicNoKey,
			terrainRepetitionDefaulted);

		PropDescriptor? descriptor = PropDescriptor.Read(Encoding.UTF8.GetString(source.Read(descriptorPath)), descriptorPath, out string error);
		if (descriptor == null)
		{
			unresolved.Add($"{descriptorPath}: {error}");
			return new PrpDocumentLoad(PropModel.Empty(declared), unresolved, terrainMaterialMissing, materialIndexOutOfRange, Counters());
		}
		descriptors++;

		if (!source.TryFind(descriptor.MeshFileName, out _))
		{
			unresolved.Add($"{descriptorPath}: mesh {descriptor.MeshFileName} NOT FOUND");
			return new PrpDocumentLoad(PropModel.Empty(declared), unresolved, terrainMaterialMissing, materialIndexOutOfRange, Counters());
		}
		RdmMesh? mesh = RdmMesh.Read(source.Read(descriptor.MeshFileName), descriptor.MeshFileName, out string meshError);
		if (mesh == null)
		{
			unresolved.Add($"{descriptor.MeshFileName}: {meshError}");
			return new PrpDocumentLoad(PropModel.Empty(declared), unresolved, terrainMaterialMissing, materialIndexOutOfRange, Counters());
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
		string? diffuse = material.DiffuseEnabled ? ResolveTexture(source, material.DiffusePath) : null;
		if (!material.DiffuseEnabled)
		{
			diffuseDisabled++;
		}
		else if (material.DiffusePath != null)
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

		PropModel model = new()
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
			LevelPaths = LevelPathList(descriptor.MeshFileName),
			Material = material.DiffuseEnabled ? material : material with { DiffuseColor = material.DiffuseColor * ObjectConfig.DiffuseDisabledValue },
			DiffusePath = diffuse,
			NormalPath = propNormal,
			MetallicPath = propMetallic,
			TerrainDiffusePath = terrainDiffuse,
			TerrainNormalPath = terrainNormal,
			PropTintPath = isPlant ? ResolveTexture(source, material.PropTintPath) : null,
		};
		return new PrpDocumentLoad(model, unresolved, terrainMaterialMissing, materialIndexOutOfRange, Counters());
	}
}
