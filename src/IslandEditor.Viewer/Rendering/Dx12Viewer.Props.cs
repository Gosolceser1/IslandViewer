using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using IslandEditor.Core.Data;
using IslandEditor.Core.Rendering;
using IslandEditor.Core.Terrain;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Passes;
using SharpGen.Runtime;
using Vortice;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.Direct3D12.Debug;
using Vortice.DXGI;
using Vortice.Dxc;
using Vortice.Mathematics;
using static Vortice.Direct3D12.D3D12;

using IslandEditor.Rendering.Passes;

using IslandEditor.Core.Logging;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>Prop scene upload, prop textures, prop constants, prop and failure-marker draws.</summary>
public sealed partial class Dx12Viewer
{
	/// <summary>The finest mesh LOD the engine streams for this run's Object option (CEngineSettings+0x80, 0x14f8da980 / 0x141e7ee70).</summary>
	private readonly int _finestStreamedLevel = ReportFinestStreamedLevel();

	private static int ReportFinestStreamedLevel()
	{
		int level = ObjectQuality.FinestStreamedLevel(ObjectQuality.Tier);
		Console.WriteLine($"props    Object option {(ObjectQuality.Tier?.ToString() ?? "absent (engine default)")} -> finest streamed mesh LOD {level} (CEngineSettings+0x80, applier 0x14f8da980, streamer 0x141e7ee70)");
		return level;
	}

	/// <summary>
	/// <c>cShadowAlphaRef</c>'s shipped default, from the effect's own annotation
	/// (data/shaders/fx/prop_plant.fx:134-140: min 0.01, max 0.99, default 0.3), used when a Plant
	/// material does not set it - the same rule as the engine's effect parameter default.
	/// </summary>
	private const float ShippedShadowAlphaRefDefault = 0.3f;

	/// <summary>
	/// data/shaders/fx/prop_terrain.fx:136-143: <c>cTerrainTexRepetition</c> declares
	/// <c>default 4.0</c>; this is the shipped effect default the material inherits when it omits
	/// <c>&lt;TerrainRepetition&gt;</c> (the loader reports the omission). Named so the value is not a
	/// bare literal (ANNO1800-25 §1.1).
	/// </summary>
	private const float ShippedTerrainRepetitionDefault = 4f;

	/// <summary>data/shaders/fx/prop_decal.fx: <c>int cAlignOnWater { min 0, max 2, default 2 }</c> (0=OFF, 1=Y, 2=XYZ) - the decal effect's own default.</summary>
	private const float ShippedDecalAlignOnWaterDefault = 2f;

	/// <summary>data/shaders/fx/prop_decal.fx:108 <c>float cDepthBias { min 0.0, max 1.0, default 0.1 }</c> - the decal effect's own default.</summary>
	private const float ShippedDecalDepthBiasDefault = 0.1f;

	/// <summary><c>cOpacity</c>'s shipped default (data/shaders/fx/prop_decal.fx:66-72: min 0, max 1, default 1.0).</summary>
	private const float ShippedDecalOpacityDefault = 1f;

	/// <summary><c>cGlossinessFactor</c>'s shipped default (data/shaders/include/model_materials.fxh:89-95: min 0, max 2, default 1.0).</summary>
	private const float ShippedGlossinessFactorDefault = 1f;

	/// <summary>Meshes already reported as drawing through the WATER_CUTOUT_ENABLED stencil PSO.</summary>
	private readonly HashSet<PropGpuMesh> _waterCutoutReported = new();

	/// <summary>Meshes whose Prop.hlsl fallback choice was already recorded for Object Info.</summary>
	private readonly HashSet<PropGpuMesh> _propFallbackRecorded = new();

	/// <summary>
	/// Uploads every drawable prop mesh and its <c>.prp</c> diffuse. One vertex/index buffer per
	/// unique mesh (docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md §8): position f32x3, normal f32x3, uv f32x2 = 32 B.
	/// Textures are decoded through the shipped DDS path and cached by path.
	/// </summary>
	private void CreatePropGeometry(PropScene props, Func<string, byte[]?>? textureReader)
	{
		_propScene = props;
		_textureReader = textureReader;
		List<PropModel> models = new();
		foreach (PropModel model in props.Models)
		{
			if (model.Mesh.Vertices.Length > 0 && model.Mesh.Indices.Length > 0)
			{
				models.Add(model);
			}
		}
		if (models.Count == 0)
		{
			Console.WriteLine("props    no drawable prop mesh");
			return;
		}

		List<string> texturePaths = new();
		List<string> normalPaths = new();
		List<string> metallicPaths = new();
		HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
		HashSet<string> seenNormal = new(StringComparer.OrdinalIgnoreCase);
		foreach (PropModel model in models)
		{
			if (model.DiffusePath is { } path && seen.Add(path))
			{
				texturePaths.Add(path);
			}
			if (model.NormalPath is { } normal && seenNormal.Add(normal))
			{
				normalPaths.Add(normal);
			}
			if (model.MetallicPath is { } metallic && !metallicPaths.Contains(metallic, StringComparer.OrdinalIgnoreCase))
			{
				metallicPaths.Add(metallic);
			}
			// Terrain effect (prop_terrain.fx:120-134): albedo goes with the diffuse maps (albedo mips),
			// the terrain normal with the normal maps (normal mips).
			if (model.TerrainDiffusePath is { } terrainDiffuse && seen.Add(terrainDiffuse))
			{
				texturePaths.Add(terrainDiffuse);
			}
			if (model.TerrainNormalPath is { } terrainNormal && seenNormal.Add(terrainNormal))
			{
				normalPaths.Add(terrainNormal);
			}
			// cPropTintTex (prop_plant.fx:173,500) is a colour map sampled by the Plant PS; it is uploaded
			// with the diffuse maps and bound at the Plant material table's fourth slot (ShippedPlants.cs).
			if (model.PropTintPath is { } propTint && seen.Add(propTint))
			{
				texturePaths.Add(propTint);
			}
		}
		// [0..n-1] diffuse, [n] LUT, [n+1] blue noise, [n+2..] normal maps. No 1x1 diffuse or
		// flat-normal placeholder: a missing map is skipped by the shader's toneMap.x/y flags.
		int normalBase = texturePaths.Count + 2;
		int metallicBase = normalBase + normalPaths.Count;
		int textureCount = metallicBase + metallicPaths.Count;
		// The last slot is the shadow map (t4); the prop root signature binds it once per frame.
		int shadowDescriptor = textureCount;
		textureCount += 1;
		int heightDescriptor = textureCount;
		textureCount += 9; // height, two cubes, tint atlas, grit coverage, grit diffuse, spec0, spec1, BRDF
		// Root table 1 per mesh: [diffuse t0, terrain diffuse t9, terrain normal t10].
		int tripleBase = textureCount;
		textureCount += 3 * models.Count;
		_props.SrvHeap = _device.CreateDescriptorHeap(new DescriptorHeapDescription(
			DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView,
			(uint)textureCount,
			DescriptorHeapFlags.ShaderVisible,
			0));
		_props.SrvHeap.Name = $"Dx12Viewer.Props:props SrvHeap x{textureCount}";
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle baseHandle = _props.SrvHeap.GetCPUDescriptorHandleForHeapStart();
		// The last slots are the colour-grading LUT (t1) and cBlueNoiseTex (t2);
		// CreateColorGradingLut fills the LUT when the ambient document's <LUTTexturePath> resolves.
		_props.LutDescriptor = texturePaths.Count;
		_props.NoiseDescriptor = texturePaths.Count + 1;
		// The prop pass binds this slot inside a static descriptor range, and D3D12 validates the whole
		// range whether or not a draw samples it: an unwritten slot is a 646 "has not been initialized".
		// Anno 117's ambient document carries no <BlueNoisePath>, so the blue-noise upload never runs
		// there. A null SRV keeps the range valid; the upload overwrites it when the texture resolves.
		{
			CpuDescriptorHandle noiseHandle = baseHandle;
			noiseHandle = DescriptorTable.At(noiseHandle, increment, (uint)_props.NoiseDescriptor);
			WriteNullTexture2DSrv(noiseHandle);
		}

		Dictionary<string, int> textureIndex = new(StringComparer.OrdinalIgnoreCase);
		Dictionary<string, ID3D12Resource> textureResource = new(StringComparer.OrdinalIgnoreCase);
		Dictionary<string, ID3D12Resource> normalResource = new(StringComparer.OrdinalIgnoreCase);
		int resolvedTextures = 0;
		using (Log.Time("init.propdiffuse"))
		{
			for (int i = 0; i < texturePaths.Count; i++)
		{
			string path = texturePaths[i];
			int index = i;
			CpuDescriptorHandle handle = baseHandle;
			DescriptorTable.Advance(ref handle, increment, (uint)index);
			string error = "";
			if (textureReader == null || LoadPropTextureBudgeted(path, textureReader, handle, normalMips: false, out error) is not { } diffuse)
			{
				Log.NotFound("NF-PROP-DIFFUSE", "prop-diffuse:" + path, $"prop texture {path}{(textureReader == null ? "" : $" ({error})")}");
				continue;
			}
			textureResource[path] = diffuse;
			textureIndex[path] = index;
			resolvedTextures++;
		}
		}

		Dictionary<string, int> normalIndex = new(StringComparer.OrdinalIgnoreCase);
		int resolvedNormals = 0;
		using (Log.Time("init.propnormal"))
		{
		for (int i = 0; i < normalPaths.Count; i++)
		{
			string path = normalPaths[i];
			int index = normalBase + i;
			CpuDescriptorHandle handle = baseHandle;
			DescriptorTable.Advance(ref handle, increment, (uint)index);
			string error = "";
			if (textureReader == null || LoadPropTextureBudgeted(path, textureReader, handle, normalMips: true, out error) is not { } normal)
			{
				Log.NotFound("NF-PROP-NORMAL", "prop-normal:" + path, $"prop normal texture {path}{(textureReader == null ? "" : $" ({error})")}");
				continue;
			}
			normalResource[path] = normal;
			normalIndex[path] = index;
			resolvedNormals++;
		}
		}

		// cModelMetallicTex (R metallic, A AO; 03_psProp.asm:361). Colour data, so the albedo mip chain.
		Dictionary<string, int> metallicIndex = new(StringComparer.OrdinalIgnoreCase);
		for (int i = 0; i < metallicPaths.Count; i++)
		{
			string path = metallicPaths[i];
			int index = metallicBase + i;
			CpuDescriptorHandle handle = baseHandle;
			DescriptorTable.Advance(ref handle, increment, (uint)index);
			if (textureReader == null || LoadPropTextureBudgeted(path, textureReader, handle, normalMips: false, out _) is not { } metallic)
			{
				Log.NotFound("NF-PROP-METALLIC", "prop-metallic:" + path, $"prop metallic texture {path}");
				continue;
			}
			normalResource[path + "|metallic"] = metallic;
			metallicIndex[path] = index;
		}
		Console.WriteLine($"props    {metallicIndex.Count}/{metallicPaths.Count} metallic map(s) bound (cModelMetallicTex, root table 3)");
		if (_textureBudget != null)
		{
			Console.WriteLine($"texture  prop textures as shipped BC blocks: {_textureBudget}");
			Log.Omission("RO-TMMU-ORDER", "tmmu.order", "texture budget: textures are accepted in load order (the engine's list sort key 0x141ceeaa0 is not decompiled) and sized by the bytes uploaded (the engine's size function 0x141dba420 is not decompiled); the 150-frame idle downgrade never fires in a view that draws every texture");
		}

		// Shadow map (t4). The SRV was created by ShadowPass in its own heap; copy it into the last
		// slot of this heap so one descriptor table can bind it per frame.
		_props.ShadowDescriptor = shadowDescriptor;
		CpuDescriptorHandle shadowHandle = baseHandle;
		DescriptorTable.Advance(ref shadowHandle, increment, (uint)shadowDescriptor);
		_device.CopyDescriptorsSimple(1, shadowHandle, _shadowPass!.SrvCpuHandle, DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		_props.HeightDescriptor = heightDescriptor;
		BindPropHeightAndCubes(baseHandle, increment, heightDescriptor);

		int nextTriple = tripleBase;
		int terrainMaterialMeshes = 0;
		int shippedLevels = 0;
		int decalNoAlign = 0, decalNoDepthBias = 0;
		for (int i = 0; i < props.Models.Count; i++)
		{
			PropModel model = props.Models[i];
			if (model.Mesh.Vertices.Length == 0 || model.Mesh.Indices.Length == 0)
			{
				continue;
			}
			bool plantMesh = string.Equals(model.Type, "Plant", StringComparison.Ordinal) && model.TypeFromPropDocument;
			(int vertexCount, ID3D12Resource vertexBuffer, ID3D12Resource indexBuffer) = UploadRdmMesh(model.Mesh, plantMesh);
			PropLevelBuffers?[]? levelBuffers = UploadLevelMeshes(model, plantMesh);
			shippedLevels += levelBuffers?.Count(level => level != null) ?? 0;

			int texture = model.DiffusePath != null && textureIndex.TryGetValue(model.DiffusePath, out int t) ? t : -1;
			int normal = model.NormalPath != null && normalIndex.TryGetValue(model.NormalPath, out int n) ? n : -1;

			// This mesh's [t0, t9, t10] run. A slot with no texture gets a null SRV; the shader's
			// flags keep it from being sampled.
			int triple = nextTriple;
			nextTriple += 3;
			ID3D12Resource? tripleDiffuse = model.DiffusePath != null && textureResource.TryGetValue(model.DiffusePath, out ID3D12Resource? d0) ? d0 : null;
			ID3D12Resource? tripleTerrainDiffuse = model.TerrainDiffusePath != null && textureResource.TryGetValue(model.TerrainDiffusePath, out ID3D12Resource? d1) ? d1 : null;
			ID3D12Resource? tripleTerrainNormal = model.TerrainNormalPath != null && normalResource.TryGetValue(model.TerrainNormalPath, out ID3D12Resource? d2) ? d2 : null;
			ID3D12Resource?[] tripleResources = [tripleDiffuse, tripleTerrainDiffuse, tripleTerrainNormal];
			for (int k = 0; k < 3; k++)
			{
				CpuDescriptorHandle slot = baseHandle;
				slot.Ptr = UIntPtr.Add(slot.Ptr, (int)(increment * (uint)(triple + k)));
				if (tripleResources[k] is { } resource)
				{
					_device.CreateSrvNoted(resource, null, slot);
				}
				else
				{
					WriteNullTexture2DSrv(slot);
				}
			}
			bool terrainMaterial = tripleTerrainDiffuse != null && tripleTerrainNormal != null && texture >= 0;
			bool terrainProp = model.TypeFromPropDocument && string.Equals(model.Type, "Terrain", StringComparison.Ordinal);
			if (terrainMaterial)
			{
				terrainMaterialMeshes++;
			}
			if (model.TerrainDecal)
			{
				decalNoAlign += model.Material.AlignOnWater is null ? 1 : 0;
				decalNoDepthBias += model.Material.DepthBias is null ? 1 : 0;
			}
			Log.Trace("prop", "upload", "ok", model.DeclaredPath, detail: $"descriptor {model.DescriptorPath}; type {model.Type}; diffuse {model.DiffusePath ?? "none"}");
			_propMeshByModel[i] = new PropGpuMesh
			{
				TerrainDecal = model.TerrainDecal,
				ModelDecal = model.ModelDecal,
				Opacity = model.Material.Opacity ?? ShippedDecalOpacityDefault,
				// model_decal.fx has no water alignment and a fixed ApplyDepthBias(..., 0.01) (:57).
				AlignOnWater = model.ModelDecal ? 0f : model.Material.AlignOnWater ?? ShippedDecalAlignOnWaterDefault,
				DepthBias = model.ModelDecal ? ModelDecalDepthBias : model.Material.DepthBias ?? ShippedDecalDepthBiasDefault,
				VertexBuffer = vertexBuffer,
				IndexBuffer = indexBuffer,
				VertexCount = (uint)vertexCount,
				IndexCount = (uint)model.Mesh.Indices.Length,
				Levels = levelBuffers,
				// A placed .prp's descriptor path is its .cfg, so the mesh path (in the prop's own folder) names it.
				DistanceCategory = !model.TypeFromPropDocument
					? PropCuller.NotAProp
					: PropCuller.CategoryOf(model.DescriptorPath.EndsWith(".prp", StringComparison.OrdinalIgnoreCase) ? model.DescriptorPath : model.DeclaredPath),
				TextureIndex = texture,
				NormalTextureIndex = normal,
				DiffuseResource = model.DiffusePath != null && textureResource.TryGetValue(model.DiffusePath, out ID3D12Resource? diffuseTex) ? diffuseTex : null,
				NormalResource = model.NormalPath != null && normalResource.TryGetValue(model.NormalPath, out ID3D12Resource? normalTex) ? normalTex : null,
				MetallicResource = model.MetallicPath != null && normalResource.TryGetValue(model.MetallicPath + "|metallic", out ID3D12Resource? metallicTex) ? metallicTex : null,
				MetallicTextureIndex = model.MetallicPath != null && metallicIndex.TryGetValue(model.MetallicPath, out int metallicSlot) ? metallicSlot : -1,
				GlossEncoding = PropGlossEncoding(model),
				ShadowAlphaRef = model.TypeFromPropDocument && string.Equals(model.Type, "Plant", StringComparison.Ordinal)
					// The shipped effect's declared default when the material omits it:
				// data/shaders/fx/prop_plant.fx:134-140 cShadowAlphaRef { min 0.01, max 0.99, default 0.3 }.
				? model.Material.ShadowAlphaRef ?? ShippedShadowAlphaRefDefault
					: string.Equals(model.Type, "SimplePBR", StringComparison.Ordinal) ? 0.3f : model.Material.AlphaRef,
				EmissiveLinear = PropEmissiveLinear(model),
				GlowEnabled = PropGlowEnabled(model),
				DiffuseColor = model.Material.DiffuseColor,
				// SimplePBR ignores cAlphaRef: model_materials.fxh:39 defines ALPHA_REF 0.3.
				// Plant and the other families use the authored .prp cAlphaRef.
				AlphaRef = string.Equals(model.Type, "SimplePBR", StringComparison.Ordinal) ? 0.3f : model.Material.AlphaRef,
				DoubleSided = model.Material.DoubleSided,
				WaterCutout = model.Material.WaterCutout,
				LocalCenter = (model.Mesh.BoundsMin + model.Mesh.BoundsMax) * 0.5f,
				LocalRadius = Vector3.Distance(model.Mesh.BoundsMin, model.Mesh.BoundsMax) * 0.5f,
				// A ShaderID 6 MODEL (model_decal.fx) draws in the decal pass: blended, no depth write (PropModel.ModelDecal).
				PropType = model.ModelDecal ? DecalPropType : model.TypeFromPropDocument ? PropTypeIndex(model.Type) : 0,
				AlwaysVisible = model.AlwaysVisible,
				// Only a .prp Type is a table lookup; a .cfg MODEL part takes the fall-through arm
				// (renderer.c 270431) and has no name to report.
				PropTypeName = model.TypeFromPropDocument ? model.Type : null,
				// The MODEL's own terrain-adapt arm (a .prp prop keeps the instance flag instead). Prop.hlsl
				// only has the relative and absolute arms; the vertex-coloured lerp runs in the shipped variant.
				TerrainAdaptMode = model.TerrainAdaption switch
				{
					ObjectTerrainAdaption.Relative => PropConstantLayout.TerrainAdaptRelative,
					ObjectTerrainAdaption.Absolute => PropConstantLayout.TerrainAdaptAbsolute,
					_ => PropConstantLayout.TerrainAdaptNone,
				},
				VertexColouredAdapt = model.VertexColouredTerrainAdaption,
				ShadowTerrainAdaptMode = model.TerrainAdaption switch
				{
					ObjectTerrainAdaption.Absolute or ObjectTerrainAdaption.AbsoluteVertexColored => PropConstantLayout.TerrainAdaptAbsolute,
					ObjectTerrainAdaption.Relative or ObjectTerrainAdaption.VertexColored => PropConstantLayout.TerrainAdaptRelative,
					_ => PropConstantLayout.TerrainAdaptNone,
				},
				FromPropDocument = model.TypeFromPropDocument,
				UseTerrainTint = model.UseTerrainTint,
				TerrainTintIntensity = model.TerrainTintIntensity,
				TripleIndex = triple,
				// prop_terrain.fx:136-143: cTerrainTexRepetition, the effect's declared default 4.0
				// when the material omits it (reported by the loader). 0 = terrain material off.
				TerrainRepetition = terrainMaterial ? model.Material.TerrainRepetition ?? ShippedTerrainRepetitionDefault : 0f,
				// cNormalSkirtHeight feeds the grit skirt (functions_terrain.fxh:457-465) and the terrain
				// normal blend (prop_terrain.fx:457-466, :493-506); Terrain effect only.
				TerrainSkirtHeight = terrainProp ? model.Material.NormalSkirtHeight : 0f,
				TerrainFlags = (model.UseTerrainTint ? 1 : 0)
					| (terrainProp && model.Material.UseTerrainGrit ? 2 : 0)
					| (terrainProp && model.Material.AdaptToTerrainNormal ? 4 : 0)
					// bit 3: cBoostTerrainTinting (prop_plant.fx:218-224 default true, filter :478-484).
					// The Plant effect applies it to the sampled tint before the intensity blend.
					| (model.UseTerrainTint && model.BoostTerrainTint ? 8 : 0)
					// bits 8..15: cTerrainTintIntensity * 255 (prop_plant.fx:486). 0 means
					// full strength, which is the Terrain effect's unconditional multiply.
					| (model.UseTerrainTint && model.TerrainTintIntensity < 0.999f
						? (int)MathF.Round(Math.Clamp(model.TerrainTintIntensity, 0f, 1f) * 255f) << 8
						: 0),
				WorldExtent = MathF.Max(
					model.Mesh.BoundsMax.X - model.Mesh.BoundsMin.X,
					MathF.Max(model.Mesh.BoundsMax.Y - model.Mesh.BoundsMin.Y, model.Mesh.BoundsMax.Z - model.Mesh.BoundsMin.Z)),
			};
		}
		if (decalNoAlign > 0 || decalNoDepthBias > 0)
		{
			// prop_decal.fx:97-114 declares cAlignOnWater default 2 and cDepthBias default 0.1. The viewer keeps
			// the neutral 0 for an absent field and reports it; adopting the annotation is a separate decision.
			Log.Omission("RO-PROP", "prop.decal.defaults", $"prop decal: {decalNoAlign} decal mesh(es) without <cAlignOnWater> and {decalNoDepthBias} without <cDepthBias> use the neutral 0 (prop_decal.fx:97-114 declares defaults 2 and 0.1, not applied)");
		}
		Console.WriteLine($"props    {_propMeshByModel.Count} GPU mesh(es), {resolvedTextures}/{texturePaths.Count} diffuse texture(s), {resolvedNormals}/{normalPaths.Count} normal map(s), {terrainMaterialMeshes} terrain-material mesh(es), {_propMeshByModel.Values.Sum(m => (long)m.VertexCount):N0} vertices");
		using (Log.Time("init.shippedplants"))
		{
			CreateShippedPlants(props, textureResource, normalResource);
			CreateShippedModelWater(props, textureResource, normalResource);
			CreateShippedModelGlass(props, textureResource, normalResource);
			CreateShippedModelPbr(props, textureResource, normalResource);
		CreateShippedCloth(props, textureResource, normalResource);
			CreateShippedDecals(props, textureResource, normalResource);
			CreateCutoutVolumes(props);
			// Grass is a different shipped effect (prop_grass, not prop_plant), with its own family,
			// material block and instance buffer; it reuses the archive source and frame resources the
			// Plant path just created.
			CreateShippedGrass(props, textureResource);
			// .prp classes 0/4 -> prop_simple_pbr, 6 -> prop_terrain, 7 -> prop_decal_detail (effect table 0x1451FD340).
			CreateShippedFamilies(props, textureResource, normalResource);
			ReportPropShaderRouting(props);
		}
		Console.WriteLine($"props    LOD: {shippedLevels} shipped coarser mesh level(s) over {_propMeshByModel.Count} mesh(es) (<stem>_lodN.rdm, 0x141e7ec90), selected per instance by LODDistances (0x141e50380)");
		Console.WriteLine($"props    distance category (0x141f06470, names at 0x1451f17c0): {string.Join(", ", _propMeshByModel.Values.GroupBy(m => m.DistanceCategory).OrderBy(g => g.Key).Select(g => $"{g.Key}: {g.Count()}"))} mesh(es); 2 trees and 3 rocks stay raw, -1 is a .cfg MODEL, the others scale by PropFadeDistanceMultiplier");
		Console.WriteLine("RenderOmission  prop distance: a placed .prp takes its category from its mesh path rather than the .prp path, the case fold at 141e91f9e being lower-case is INFERRED from the lower-case category names, a .cfg MODEL keeps its raw distance because no scaling for it was established, and the instance flag [inst+0x78]&0x10 that skips the scaling is not read; the merged distance-cluster meshes beyond ClusterStartDistance are built by Rendering/Clusters (see the cluster lines)");
		Console.WriteLine("RenderOmission  prop LOD: the minimum level settings+0x80 and the forced level settings+0x84 are not read (neutral: none), the shadow pass still draws level 0, and drawing both levels during the 800 ms change is INFERRED");
		// Distance clusters (Anno 1800 only): the octree, the per-node decision, the gather and the
		// atlas/material upload. 117 has no such pass, and this method only runs on the 1800 scene path.
		CreateDistanceClusters(props);
	}

	/// <summary>
	/// The shipped DDS through the CPU block decoder, and through D3D12 for the BC7/BC6H pages the
	/// CPU decoder reports as an unsupported format (the same order the <c>--dds</c> probe uses).
	/// </summary>
	private static DdsImage? DecodePropTexture(byte[] bytes, out string error)
	{
		DdsImage? image = DdsTexture.Decode(bytes, out error);
		if (image == null && error.StartsWith("unsupported format", StringComparison.Ordinal))
		{
			image = GpuTextureDecode.Decode(bytes, out _);
		}
		return image;
	}

	/// <summary>
	/// Uploads one decoded <see cref="RdmMesh"/> as position f32x3, normal f32x3, uv f32x2, tangent
	/// f32x3 and bitangent f32x3 (56 B) plus u16 indices, the layout both the prop pipeline and the
	/// failure-marker draw read.
	/// </summary>
	/// <summary>
	/// Per-family gloss source for PropPS (see the toneMap.x note there). A .cfg MODEL part (no Type)
	/// and SimplePBR run model_common.fxh:530-538 with cGlossinessFactor, whose declared default is 1.0
	/// (model_materials.fxh:89-95) when the MATERIAL omits it. Terrain fixes gloss 0
	/// (prop_terrain.fx:400-402); Plant reads n.a unscaled (prop_plant.fx:583-595).
	/// </summary>
	private static float PropGlossEncoding(PropModel model)
	{
		// prop_simple_pbr.fx:23, model_pbr.fx:8 and model_decal.fx:10 #define DISABLE_GLOSS_FACTOR, which skips the
		// cGlossinessFactor multiply (model_common.fxh:532-535): those families keep their gloss unscaled (factor 1).
		if (string.Equals(model.Type, "SimplePBR", StringComparison.Ordinal) || (model.Type.Length == 0 && model.GlossFactorDisabled))
		{
			return 2f;
		}
		if (model.Type.Length == 0 || model.TerrainDecal)
		{
			return 1f + (model.Material.GlossinessFactor ?? ShippedGlossinessFactorDefault);
		}
		return string.Equals(model.Type, "Plant", StringComparison.Ordinal) ? -1f : 1f;
	}

	/// <summary>
	/// GammaToLinear(cEmissiveColor) (functions.fxh:107-108, pow 2.2) for a model-family draw with
	/// GLOW_ENABLED, zero otherwise. The Terrain and Plant prop effects carry no glow term.
	///
	/// <para>
	/// A MATERIAL that enables glow and declares no <c>cEmissiveColor</c> takes the model effect's own
	/// declared default 2.0 (<c>model_materials.fxh:277-286</c>); that default is applied here, once,
	/// and printed, instead of being stored in the material record as if the document had carried it.
	/// A material that does not enable glow gets no emissive term at all, so its absent colour is
	/// never read.
	/// </para>
	/// </summary>
	private static Vector3 PropEmissiveLinear(PropModel model)
	{
		if (!PropGlowEnabled(model))
		{
			return Vector3.Zero;
		}
		Vector3 e;
		if (model.Material.Emissive is { } authored)
		{
			e = Vector3.Max(authored, Vector3.Zero);
		}
		else
		{
			e = new Vector3(PropDescriptor.EmissiveDefault);
			if (_reportedEmissiveDefault.Add(model.DescriptorPath))
			{
				Log.Omission("RO-PROP", "prop-emissive-default:" + model.DescriptorPath,
					$"prop emissive: {model.DescriptorPath} has <GLOW_ENABLED>1</> but declares no <cEmissiveColor>; the model effect's declared default 2.0 is used (model_materials.fxh:277-286)");
			}
		}
		return new Vector3(MathF.Pow(e.X, 2.2f), MathF.Pow(e.Y, 2.2f), MathF.Pow(e.Z, 2.2f));
	}

	/// <summary>Descriptor paths already reported for the model effect's declared emissive default.</summary>
	private static readonly HashSet<string> _reportedEmissiveDefault = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>GLOW_ENABLED on a model-family draw; the Terrain and Plant prop effects carry no glow term.</summary>
	private static bool PropGlowEnabled(PropModel model) =>
		model.Material.Glow && (model.Type.Length == 0 || string.Equals(model.Type, "SimplePBR", StringComparison.Ordinal));

	private (int VertexCount, ID3D12Resource VertexBuffer, ID3D12Resource IndexBuffer) UploadRdmMesh(RdmMesh mesh, bool plant)
	{
		const int VertexStride = ShadowPass.PropVertexStride;
		int vertexCount = mesh.Vertices.Length;
		byte[] vertexBytes = new byte[vertexCount * VertexStride];
		Span<float> floats = MemoryMarshal.Cast<byte, float>(vertexBytes.AsSpan());
		int f = 0;
		foreach (RdmMesh.RdmVertex vertex in mesh.Vertices)
		{
			floats[f++] = vertex.Position.X;
			floats[f++] = vertex.Position.Y;
			floats[f++] = vertex.Position.Z;
			floats[f++] = vertex.Normal.X;
			floats[f++] = vertex.Normal.Y;
			floats[f++] = vertex.Normal.Z;
			floats[f++] = vertex.Uv.X;
			floats[f++] = vertex.Uv.Y;
			floats[f++] = vertex.Tangent.X;
			floats[f++] = vertex.Tangent.Y;
			floats[f++] = vertex.Tangent.Z;
			floats[f++] = vertex.Bitangent.X;
			floats[f++] = vertex.Bitangent.Y;
			floats[f++] = vertex.Bitangent.Z;
			// The foliage mask: COLOR(0).x for a Plant mesh that carries C, -1 (no mask) otherwise.
			floats[f++] = plant && vertex.HasColor0 ? vertex.Color0.X : -1f;
		}
		// GPU-local; the init step's flush (InitStage) lands the copy before the first draw.
		ID3D12Resource vertexBuffer = _staticUploads!.Create(vertexBytes);
		ID3D12Resource indexBuffer = _staticUploads.Create(MemoryMarshal.AsBytes(mesh.Indices.AsSpan()));
		return (vertexCount, vertexBuffer, indexBuffer);
	}

	/// <summary>
	/// Uploads the engine's shipped failure object once (<c>failure_mesh.rdm</c> with
	/// <c>failure_texture_0.dds</c> and the <c>failure_config.cfg</c> material values), plus the world
	/// transforms of every instance whose asset the prop loader reported as missing. Nothing is
	/// uploaded or drawn when the loader reported nothing missing, so the scene render is unchanged.
	/// </summary>
	private void CreateFailureMarkers(PropScene? props, Func<string, byte[]?>? textureReader)
	{
		if (textureReader == null)
		{
			return;
		}
		_failureMarkers = FailureMarkers.Collect(props);
		if (_failureMarkers.Count == 0)
		{
			return;
		}
		FailureMarkerAssets? assets = FailureMarkerAssets.Load(textureReader, out string error);
		if (assets == null)
		{
			Console.WriteLine($"NOT FOUND  failure marker: {error}");
			return;
		}
		if (assets.Mesh.Vertices.Length == 0 || assets.Mesh.Indices.Length == 0)
		{
			Console.WriteLine($"NOT FOUND  failure marker: {assets.MeshPath} decoded to no drawable geometry");
			return;
		}
		(int vertexCount, ID3D12Resource vertexBuffer, ID3D12Resource indexBuffer) = UploadRdmMesh(assets.Mesh, plant: false);
		_failureSrvHeap = _device.CreateDescriptorHeap(new DescriptorHeapDescription(
			DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView,
			10, // marker texture + height, two cubes, tint atlas, grit coverage, grit diffuse (root table 7), spec0/spec1/BRDF (root table 2)
			DescriptorHeapFlags.ShaderVisible,
			0));
		_failureSrvHeap.Name = "Dx12Viewer.Props:failure-marker SrvHeap x10";
		UploadPropTexture(assets.Texture.Rgba, assets.Texture.Width, assets.Texture.Height, _failureSrvHeap.GetCPUDescriptorHandleForHeapStart());
		uint failureIncrement = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		BindPropHeightAndCubes(_failureSrvHeap.GetCPUDescriptorHandleForHeapStart(), failureIncrement, 1);
		// The cull sphere is the config's own MeshCenter/MeshRadius; when either is absent the mesh's
		// own bounds are used rather than a guessed radius.
		bool hasConfigSphere = assets.MeshRadius > 0f;
		_failureMarkerMesh = new PropGpuMesh
		{
			VertexBuffer = vertexBuffer,
			IndexBuffer = indexBuffer,
			VertexCount = (uint)vertexCount,
			IndexCount = (uint)assets.Mesh.Indices.Length,
			TextureIndex = 0,
			NormalTextureIndex = -1,
			MetallicTextureIndex = -1,
			GlossEncoding = 0f,
			ShadowAlphaRef = assets.AlphaRef,
			EmissiveLinear = Vector3.Zero,
			GlowEnabled = false,
			DiffuseColor = assets.DiffuseColor,
			AlphaRef = assets.AlphaRef,
			DoubleSided = false,
			LocalCenter = hasConfigSphere ? assets.MeshCenter : (assets.Mesh.BoundsMin + assets.Mesh.BoundsMax) * 0.5f,
			LocalRadius = hasConfigSphere ? assets.MeshRadius : Vector3.Distance(assets.Mesh.BoundsMin, assets.Mesh.BoundsMax) * 0.5f,
			// Viewer-only debug marker: it is not a game prop, so it has no .prp Type. It is drawn by
			// DrawFailureMarkers, which never consults the type or the distance/screen-size cull.
			PropType = 0,
			PropTypeName = null,
			TerrainAdaptMode = PropConstantLayout.TerrainAdaptNone,
			VertexColouredAdapt = false,
			ShadowTerrainAdaptMode = PropConstantLayout.TerrainAdaptNone,
			FromPropDocument = false,
			WorldExtent = MathF.Max(
				assets.Mesh.BoundsMax.X - assets.Mesh.BoundsMin.X,
				MathF.Max(assets.Mesh.BoundsMax.Y - assets.Mesh.BoundsMin.Y, assets.Mesh.BoundsMax.Z - assets.Mesh.BoundsMin.Z)),
		};
		Console.WriteLine($"failure  {_failureMarkers.Count:N0} instance(s) at assets the prop loader reports missing; F4 or --failure-markers draws the marker (off by default)");
		foreach (FailureMarker marker in _failureMarkers.Take(8))
		{
			Console.WriteLine($"failure  marker at ({marker.Position.X:0.###}, {marker.Position.Y:0.###}, {marker.Position.Z:0.###})  scale ({marker.Scale.X:0.###}, {marker.Scale.Y:0.###}, {marker.Scale.Z:0.###})  {marker.Reason}");
		}
	}

	private ID3D12Resource UploadPropTexture(byte[] rgba, int width, int height, CpuDescriptorHandle handle, bool normalMips = false)
	{
		// A mip chain for square power-of-two textures (the shipped prop DDS are; e.g.
		// rock_coast_01_lg_diff ships _0.._4): prop_terrain.fx:475 samples the prop diffuse at LOD 7
		// for its high-pass, which a one-mip texture would collapse to LOD 0 (a flat 0.5). Other
		// shapes keep one level; the 2x2 box is the same printed deviation as the material arrays.
		bool chain = width == height && width > 1 && (width & (width - 1)) == 0;
		byte[][] levels = !chain ? [rgba] : normalMips ? BuildNormalMipChain(rgba, width, out _) : BuildAlbedoMipChain(rgba, width, out _);
		int mipLevels = levels.Length;
		ResourceDescription description = ResourceDescription.Texture2D(Format.R8G8B8A8_UNorm, (uint)width, (uint)height, 1, (ushort)mipLevels);
		ID3D12Resource texture = _device.CreateCommittedResource(
			new HeapProperties(HeapType.Default), HeapFlags.None, description, ResourceStates.CopyDest, null);
		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[mipLevels];
		uint[] rows = new uint[mipLevels];
		ulong[] rowSizes = new ulong[mipLevels];
		_device.GetCopyableFootprints(description, 0, (uint)mipLevels, 0, footprints, rows, rowSizes, out ulong totalBytes);
		ID3D12Resource upload = CreateTransferBuffer(totalBytes);
		Span<byte> mapped = upload.Map<byte>(0, (int)totalBytes);
		for (int mip = 0; mip < mipLevels; mip++)
		{
			int mipWidth = Math.Max(1, width >> mip);
			int mipHeight = Math.Max(1, height >> mip);
			uint rowPitch = footprints[mip].Footprint.RowPitch;
			int baseOffset = (int)footprints[mip].Offset;
			for (int y = 0; y < mipHeight; y++)
			{
				levels[mip].AsSpan(y * mipWidth * 4, mipWidth * 4).CopyTo(mapped.Slice(baseOffset + (int)(y * rowPitch), mipWidth * 4));
			}
		}
		upload.Unmap(0, null);

		// Same copies and the same barrier as before; during start-up they join the load batch
		// instead of waiting once per texture (SubmitCopy).
		SubmitCopy(list =>
		{
			for (int mip = 0; mip < mipLevels; mip++)
			{
				list.CopyTextureRegion(
					new TextureCopyLocation(texture, (uint)mip), 0, 0, 0,
					new TextureCopyLocation(upload, footprints[mip]), null);
			}
			list.ResourceBarrierTransition(texture, ResourceStates.CopyDest, ResourceStates.PixelShaderResource);
		});
		_device.CreateSrvNoted(texture, null, handle);
		_propTextureResources.Add(texture);
		return texture;
	}

	/// <summary>A null 2D SRV: keeps a static descriptor range valid where a draw samples nothing.</summary>
	private void WriteNullTexture2DSrv(CpuDescriptorHandle handle)
	{
		_device.CreateSrvNoted(null, new ShaderResourceViewDescription
		{
			Format = Format.R8G8B8A8_UNorm,
			ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
			Shader4ComponentMapping = ShaderComponentMapping.Default,
			Texture2D = new Texture2DShaderResourceView { MipLevels = 1 },
		}, handle);
	}

	/// <summary>
	/// The <c>.prp</c> <c>Type</c> as an index into the engine's own table <c>PTR_DAT_1451f17f0</c>
	/// (<c>[0] SimplePBR [1] Plant [2] Grass [3] Pebble [4] Arctic [5] Decal [6] Terrain
	/// [7] Decal Detail [8] Impostor</c>; docs/anno1800/ANNO1800-11-VEGETATION.md §3.2). The names are the shipped
	/// strings; the index is what the fade-distance branches compare against
	/// (<c>renderer.c</c> 270425/270430/270432). Returns -1 for a name outside the table so the
	/// caller can report it instead of silently classifying it.
	/// </summary>
	private static int PropTypeIndex(string? type) => type switch
	{
		"SimplePBR" => 0,
		"Plant" => 1,
		"Grass" => 2,
		"Pebble" => 3,
		"Arctic" => 4,
		"Decal" => 5,
		"Terrain" => 6,
		"Decal Detail" => 7,
		"Impostor" => 8,
		_ => -1,
	};

	/// <summary>Index of "Decal" in the engine's prop type table (see <see cref="PropTypeIndex"/>).</summary>
	private const int DecalPropType = 5;

	/// <summary><c>0.8 * cDepthBiasFactor</c> (decal_pbr.fx:226); the factor is 1, or 0.2 when bit 33 of the frame flags is set (<c>141e6860e</c>), and read 1 live (LIVE-READ-2026-11-06.md:177-178).</summary>
	private const float TerrainDecalDepthBias = 0.8f;

	/// <summary>model_decal.fx:57 <c>ApplyDepthBias(output.Position, output.PositionWS, 0.01)</c>.</summary>
	private const float ModelDecalDepthBias = 0.01f;

	private void DrawProps(Matrix4x4 viewProjection, ReadOnlySpan<Vector4> frustum, bool screenshot, bool decalPass = false)
	{
		if (_propScene == null || _props.Pipeline == null || _props.PipelineTwoSided == null || _props.RootSignature == null || _props.SrvHeap == null)
		{
			return;
		}
		float[] constants = BuildPropConstants(viewProjection);
		// Shadow block (b1): written on the CPU before the per-frame root tables are bound.
		WritePropShadowConstants();
		GpuDescriptorHandle gpuBase = _props.BindFrame(_commandList, _device, out uint increment);
		int drawn = 0;
		int culled = 0;
		ID3D12PipelineState? currentPipeline = null;
		// Re-binding the same mesh's descriptor tables and input layout is redundant when the previous
		// instance already used it, which happens in runs of identical props. Skipping it is exactly
		// neutral: mesh identity fixes tables 1/3/4 and both buffers, so re-setting them cannot change
		// state. (Reordering instances is deliberately NOT done: BindMeshTextures leaves table 3 from
		// the previous mesh when MetallicTextureIndex < 0, so a reorder would change which stale
		// metallic texture a mesh without one picks up.)
		PropGpuMesh? boundMesh = null;
		int boundLevel = -1;

		// Per-tier cull inputs, read once per frame from the shipped enginesettings document.
		// ObjectViewDistance / PropFadeDistanceMultiplier / MinimumObjectSizeInPixels are the three
		// fields FUN_141c72190 parses into CEngineSettings +0x98 / +0xbc / +0xb8
		// (docs/anno1800/ANNO1800-11-VEGETATION.md §3.1). Absent fields fall back to a value that cannot cull, and
		// the fallback is reported rather than assumed.
		EngineQualitySettings? quality = TerrainBuilder.Quality;
		int tier = 0;
		float objectViewDistance = float.PositiveInfinity;
		float propFadeMultiplier = 1f;
		float minimumObjectSizeInPixels = 0f;
		if (quality != null)
		{
			tier = _viewDistanceTier ?? quality.IndexOfTier(TerrainBuilder.QualityTier ?? EngineQualitySettings.TierOrder[^1]) ?? 0;
			objectViewDistance = quality.ObjectViewDistance(tier);
			propFadeMultiplier = quality.PropFadeDistanceMultiplier(tier);
			minimumObjectSizeInPixels = quality.MinimumObjectSizeInPixels(tier);
			if (propFadeMultiplier <= 0f)
			{
				// Neutral value for a multiplier. The engine's compiled default is 0.01, which is not
				// neutral (it would scale every grass distance to ~0), so 1 (identity) is used and the
				// absence is printed instead of substituting the compiled default.
				if (!_cullParametersLogged)
				{
					Console.WriteLine("RenderOmission  quality PropFadeDistanceMultiplier missing; grass/pebble fade uses identity 1");
				}
				propFadeMultiplier = 1f;
			}
			if (!_cullParametersLogged)
			{
				Console.WriteLine(
					$"cull     tier {EngineQualitySettings.TierOrder[tier]}  objectViewDistance {objectViewDistance:0.#}  " +
					$"propFade x{propFadeMultiplier:0.###}  minPixels {minimumObjectSizeInPixels:0.#}");
				_cullParametersLogged = true;
			}
		}
		else if (!_cullParametersLogged)
		{
			Console.WriteLine("RenderOmission  quality enginesettings not loaded; no prop distance or screen-size cull");
			_cullParametersLogged = true;
		}

		// Distance fade of the shipped Grass/Plant families: no CPU ramp is applied. The engine's per-instance alpha
		// (0x141da6d90, ANNO1800-11 §6.2) reaches the shaders only as FadeState (data0.w), and FadeState is read only by the
		// depth pre-pass and shadow pixel shaders (psGrassNormalsDepth prop_terrain_object.fxh:805, psGrassShadow :649-657;
		// psPlantNormalsDepth prop_plant.fx:1003); the colour passes psGrass (:400-527) and psPlant never dither and draw with
		// ZFunc EQUAL behind that pre-pass (sbGrass :838-846). GetDistanceAlpha (:221-233, cGrassViewDistance) is called only
		// inside commented-out blocks (:478-487, :807-816), so the compiled shader has no distance fade of its own.
		if (!decalPass && !_propFadeRadiusReported)
		{
			_propFadeRadiusReported = true;
			Log.Omission("RO-PROP-FADE", "props.fade.prepass",
				"props    distance fade: data0.w carries only the LOD cross-fade (0x141d82d40, PropFadeState); the per-instance distance alpha of 0x141da6d90 (ANNO1800-11 §6.2) is not fed: its radius is min(cell², OV²/m) with the cluster cell size (0x141eba140) NOT FOUND numerically, and it has no else branch (an instance past R keeps its last alpha), so reproducing it needs the cluster hand-off the viewer does not match; the dither itself runs in the compiled NormalsDepth pre-pass (GetDistanceAlpha/cGrassViewDistance is dead code: its call sites prop_terrain_object.fxh:478-487 and :807-816 are commented out)");
		}
		var culler = new PropCuller(objectViewDistance, propFadeMultiplier, minimumObjectSizeInPixels, _camera.FieldOfView, distanceCullsEnabled: !screenshot || ShippedDiag("cull"));
		// The parser squares LODDistances into settings+0xd4..+0xe4 (0x141c72425..0x141c72469).
		float[] squaredLodDistances = quality != null && tier < quality.LodDistances.Count
			? quality.LodDistances[tier].Select(distance => distance * distance).ToArray()
			: [];
		Vector3 cameraPosition = _camera.Position;
		int culledByDistance = 0;
		int culledByScreenSize = 0;
		// Distance clusters: the stream for this frame runs before the instance loop, because an
		// instance whose node has a resident cluster is drawn by the cluster instead.
		if (!decalPass)
		{
			PrepareDistanceClusters();
		}
		int individualCalls = 0;

		if (_propFade?.Count != _propScene.Instances.Count)
		{
			_propFade = new PropFadeState(_propScene.Instances.Count);
		}
		int fadeElapsedMs = 0;
		if (!decalPass)
		{
			_propFadeFrame++;
			// A frozen scene time means a still frame: a LOD change started here is shown settled, as
			// 0x141d83092 does for an instance the previous frame did not see. Reading the wall clock
			// instead left instances mid-dissolve at a run-dependent alpha, which is where the last
			// ~5 % of the run-to-run pixel difference came from (measured: --no-props renders identical).
			fadeElapsedMs = _frozenSceneSeconds != null
				? PropFadeState.FadeMilliseconds
				: (int)Math.Min(_propFadeClock.ElapsedMilliseconds, PropFadeState.FadeMilliseconds);
			_propFadeClock.Restart();
		}
		if (!decalPass && _propLevelThisFrame.Length != _propScene.Instances.Count)
		{
			_propLevelThisFrame = new int[_propScene.Instances.Count];
		}
		int instanceIndex = -1;
		foreach (IslandPropInstance instance in _propScene.Instances)
		{
			instanceIndex++;
			if (!_propMeshByModel.TryGetValue(instance.FileIndex, out PropGpuMesh? mesh) || (mesh.PropType == DecalPropType) != decalPass)
			{
				continue;
			}
			// A Terrain DECAL with a compiled decal_pbr variant already drew after the terrain (Dx12Viewer.ShippedDecals.cs).
			if (mesh.ShippedDecal != null)
			{
				continue;
			}
			if (!float.IsFinite(instance.Scale.X) || !float.IsFinite(instance.Scale.Y) || !float.IsFinite(instance.Scale.Z))
			{
				continue;
			}
			Vector3 position = new(instance.Position.X, instance.Position.Y, instance.Position.Z);
			Vector3 scale = new(instance.Scale.X, instance.Scale.Y, instance.Scale.Z);
			Matrix4x4 world = Matrix4x4.CreateScale(scale)
				* Matrix4x4.CreateFromQuaternion(instance.Rotation)
				* Matrix4x4.CreateTranslation(position);

			// Distance-cluster band census (viewer instrumentation, no effect on the draw).
			if (!decalPass && _clusterInitialised)
			{
				NotePropBand(position, cameraPosition);
			}

			// Engine-grade frustum cull: the mesh's local bounding sphere through the instance's world
			// matrix, tested against the six view-projection planes. A culled instance is one draw less.
			(Vector3 worldCenter, float worldRadius) = PropCullSphere(instanceIndex, instance, mesh, world);
			// Object Info "isolate" (viewer debug view): every other instance is skipped in this pass.
			if (_isolatedInstance >= 0 && instanceIndex != _isolatedInstance)
			{
				continue;
			}
			if (!SphereInFrustum(frustum, worldCenter, worldRadius))
			{
				NoteInspectorLevel(decalPass, instanceIndex, PropLevelFrustumCulled);
				culled++;
				continue;
			}

			float instanceScale = MathF.Max(MathF.Abs(scale.X), MathF.Max(MathF.Abs(scale.Y), MathF.Abs(scale.Z)));
			PropCuller.Verdict verdict = culler.Classify(position, cameraPosition, mesh.PropType, mesh.WorldExtent, instanceScale, mesh.AlwaysVisible, mesh.DistanceCategory);
			culledByDistance += verdict == PropCuller.Verdict.CulledByDistance ? 1 : 0;
			culledByScreenSize += verdict == PropCuller.Verdict.CulledByScreenSize ? 1 : 0;
			int selectedLevel = PropLod.NotDrawn;
			if (verdict == PropCuller.Verdict.Draw)
			{
				// The model streamer 0x141e7ee70 never loads a level finer than CEngineSettings+0x80 (Object option).
				int byDistance = culler.SelectLevel(position, cameraPosition, mesh.PropType, mesh.AlwaysVisible, squaredLodDistances, mesh.DistanceCategory);
				selectedLevel = PropLod.NearestShipped(byDistance >= PropLod.NotDrawn ? byDistance : Math.Max(byDistance, _finestStreamedLevel), mesh.HasLevel);
				if (selectedLevel >= PropLod.NotDrawn)
				{
					culledByDistance++;
				}
			}
			PropFadeState.Result fade = new(selectedLevel < PropLod.NotDrawn, 0f, false, false, selectedLevel, -1);
			if (!screenshot && !decalPass)
			{
				fade = _propFade.Update(instanceIndex, selectedLevel, position, Vector3.DistanceSquared(position, cameraPosition), _propFadeFrame, fadeElapsedMs);
			}
			NoteInspectorLevel(decalPass, instanceIndex, fade.Draw ? fade.Level : PropLod.NotDrawn);
			if (!fade.Draw)
			{
				continue;
			}
			// A resident cluster past ClusterStartDistance replaces this instance (the engine's
			// FUN_141d136d0 cluster list). Inside ClusterStartDistance this is always false.
			if (!decalPass && ClusterReplacesInstance(instanceIndex, Vector3.DistanceSquared(position, cameraPosition)))
			{
				continue;
			}
			if (!decalPass && _clusterInitialised)
			{
				NotePropDrawn(position, cameraPosition);
			}
			// ShaderID 7 parts draw in the model_water pass after the water block (Dx12Viewer.ShippedModelWater.cs).
			if (!decalPass && mesh.ModelWater != null && QueueShippedModelWater(mesh, instance, fade.Level))
			{
				drawn++;
				continue;
			}
			// ShaderID 2 MODEL parts draw in the blended model_glass pass after the water block (Dx12Viewer.ShippedModelGlass.cs).
			// ShaderID 8 MODEL parts draw in the opaque model_pbr pass right after the props (Dx12Viewer.ShippedModelPbr.cs).
			if (!decalPass && mesh.ModelPbr != null && QueueShippedModelPbr(mesh, instance, fade.Level))
			{
				drawn++;
				continue;
			}
			if (!decalPass && mesh.ModelGlass != null && QueueShippedModelGlass(mesh, instance, fade.Level))
			{
				drawn++;
				continue;
			}
			// ShaderID 0 CLOTH parts draw in the compiled cloth pass after the models (Dx12Viewer.ShippedCloth.cs).
			if (!decalPass && mesh.ShippedCloth != null)
			{
				drawn++;
				continue;
			}
			if (!decalPass && mesh.Shipped != null && QueueShippedProp(mesh, instance, fade.Level, fade.Fading, fade.FadeIn ? fade.Alpha : 1f - fade.Alpha))
			{
				if (fade.Outgoing >= 0)
				{
					QueueShippedProp(mesh, instance, fade.Outgoing, true, 1f - fade.Alpha);
				}
				drawn++;
				continue;
			}

			ID3D12PipelineState pipeline = decalPass
				// sbModelDecals (model_decal.fx:76-80) has no water stencil test, like the .cfg terrain decal state.
				? (mesh.TerrainDecal || mesh.ModelDecal ? _props.PipelineTerrainDecal! : _props.PipelineDecal!)
				: mesh.WaterCutout
					? (mesh.DoubleSided ? _props.PipelineWaterCutoutTwoSided! : _props.PipelineWaterCutout!)
					: mesh.DoubleSided ? _props.PipelineTwoSided : _props.Pipeline;
			if (!ReferenceEquals(pipeline, currentPipeline))
			{
				_commandList.SetPipelineState(pipeline);
				currentPipeline = pipeline;
				// The PSO carries the stencil enable/mask/ops; the reference is per draw (model_footer.fxh:479,
				// water_ocean.fx:1239). Only the water-cutout PSOs have stencil enabled.
				if (mesh.WaterCutout)
				{
					uint cutoutRef = (uint)(_water?.Stencil ?? WaterStencil.Anno1800).OceanCutoutRef;
					_commandList.OMSetStencilRef(cutoutRef);
					if (_waterCutoutReported.Add(mesh))
					{
						Console.WriteLine($"prop water cut-out: instance {instanceIndex} {Path.GetFileNameWithoutExtension(_propScene.Models[instance.FileIndex].DeclaredPath)} draws with the WATER_CUTOUT_ENABLED stencil PSO (ref {cutoutRef}); the ocean's NotEqual {cutoutRef} test skips its pixels");
					}
				}
			}
			// The prop loop is the fallback for a part whose shipped effect/variant was not selected.
			// A vertex-coloured terrain-adaption part cannot reproduce its lerp here: Prop.hlsl's vertex
			// layout has no model vertex colour (VERTEX_COLOR_ENABLED is defined by the shipped variant,
			// model_materials.fxh:415-418), so the part keeps its stored Y and says so.
			if (!decalPass && mesh.VertexColouredAdapt && instance.AdaptTerrainHeight
				&& _terrainAdaptFallbackReported.Add(mesh))
			{
				Log.Omission("RO-TERRAIN-ADAPT-VARIANT", "placement.terrain-adapt.fallback",
					$"placement terrain adaption: {Path.GetFileName(_propScene.Models[instance.FileIndex].DeclaredPath)} requests VERTEX_COLORED_TERRAIN_ADAPTION but no shipped model variant was selected, so it draws on Prop.hlsl, whose vertex layout has no model vertex colour; the part keeps its stored Y (the shipped shader's 1 - Color.r lerp is not applied)");
			}
			// Record the choice once so Object Info says what actually drew it instead of "pass NOT FOUND".
			if (!decalPass && _propFallbackRecorded.Add(mesh))
			{
				bool hasChoice;
				lock (_shaderChoices)
				{
					hasChoice = _shaderChoices.ContainsKey(mesh);
				}
				if (!hasChoice)
				{
					RecordShaderChoice(mesh, new ShaderChoice(
						mesh.WaterCutout ? "props (viewer Prop.hlsl, water cut-out stencil)" : "props (viewer Prop.hlsl)",
						"Prop.hlsl", null, "PropPS", [],
						"the shipped effect/variant was not selected; the viewer Prop.hlsl path draws it"));
				}
			}

			WriteInstanceConstants(constants, world, mesh, instance, position.Y);
			float flags = constants[PropConstantLayout.TextureFlags];
			if (fade.Fading)
			{
				constants[PropConstantLayout.TextureFlags] = flags + PropConstantLayout.EncodeFade(fade.Alpha, fade.FadeIn);
			}
			// ISLAND_SHIPPED_DIAG=propdump writes every drawn instance's decision and constant block, so
			// a run-to-run pixel difference can be attributed to the CPU inputs or to the GPU side.
			if (ShippedDiag("propdump"))
			{
				PropDump(instanceIndex, fade, mesh, constants);
			}
			_commandList.SetGraphicsRoot32BitConstants(0, constants, 0);
			if (!ReferenceEquals(mesh, boundMesh))
			{
				BindMeshTextures(mesh, gpuBase, increment);
				boundMesh = mesh;
				boundLevel = -1;
			}
			DrawPropLevel(mesh, fade.Level, ref boundLevel);
			individualCalls++;
			if (fade.Outgoing >= 0)
			{
				constants[PropConstantLayout.TextureFlags] = flags + PropConstantLayout.EncodeFade(fade.Alpha, fadeIn: false);
				_commandList.SetGraphicsRoot32BitConstants(0, constants, 0);
				DrawPropLevel(mesh, fade.Outgoing, ref boundLevel);
				individualCalls++;
			}
			drawn++;
		}
		if (decalPass)
		{
			return;
		}
		if (_propDump is { } dump)
		{
			byte[] hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(dump.ToString()));
			Console.WriteLine($"propdump {drawn} instance(s) sha256 {Convert.ToHexString(hash),64} {dump.Length} chars");
			_propDump = null;
		}
		DrawShippedPlants(viewProjection, (float)_width / _height);
		DrawShippedGrass(viewProjection, (float)_width / _height);
		DrawShippedFamilies(viewProjection, (float)_width / _height);
		// Distance clusters, after the per-instance props they replace: opaque geometry in the band.
		DrawDistanceClusters(constants, decalPass);
		ReportClusterBands(drawn, individualCalls);
		if (drawn != _lastDrawnProps || culled != _lastCulledProps)
		{
			_lastDrawnProps = drawn;
			_lastCulledProps = culled;
			// Debug level: the counts move every frame while the camera moves, so printing them at
			// NOTICE flooded the log at frame rate. The live value is on the overlay status line.
			DebugLog.Engine(
				LogModule.Rd3d,
				"CIslandViewer::Render",
				LogLevel.Debug,
				$"props    drew {drawn:N0} instance(s), culled {culled:N0} (frustum), " +
				$"{culledByDistance:N0} (ObjectViewDistance), {culledByScreenSize:N0} (MinimumObjectSizeInPixels)");
		}
		_overlayDrawnProps = drawn;
		_overlayCulledByDistance = culledByDistance;
		_overlayCulledByScreenSize = culledByScreenSize;
		if (!_cullCountsLogged)
		{
			// One NOTICE line so the cull is verifiable from a log without switching to DEBUG. The
			// per-frame value stays on the overlay line.
			_cullCountsLogged = true;
			// What the engine's batching key would save: it groups by (mesh pointer, material id) and
			// issues one draw per group (0x141df4470, ENGINE-STREAMING.md §4.9), so "draws -> groups"
			// is the draw-call reduction an instanced path would buy on this island. Counted once.
			HashSet<(int Material, ulong Mesh)> groups = new();
			foreach (IslandPropInstance candidate in _propScene.Instances)
			{
				if (_propMeshByModel.TryGetValue(candidate.FileIndex, out PropGpuMesh? groupMesh)
					&& (groupMesh.PropType == DecalPropType) == decalPass
					&& float.IsFinite(candidate.Scale.X) && float.IsFinite(candidate.Scale.Y) && float.IsFinite(candidate.Scale.Z))
				{
					groups.Add((groupMesh.TripleIndex, groupMesh.VertexBuffer.GPUVirtualAddress));
				}
			}
			Console.WriteLine(
				$"cull     drew {drawn:N0} of {_propScene.Instances.Count:N0} instance(s); culled {culled + culledByDistance + culledByScreenSize:N0} " +
				$"(frustum {culled:N0}, ObjectViewDistance {culledByDistance:N0}, MinimumObjectSizeInPixels {culledByScreenSize:N0})");
			Console.WriteLine(
				$"props    batching potential {groups.Count:N0} group(s) by (mesh, material) for {drawn:N0} draw(s) " +
				$"(engine rule 0x141df4470; an instanced path draws one call per group)");
		}
		if (!_propTypeOmissionLogged)
		{
			// A .prp type outside PTR_DAT_1451f17f0 gets the raw-distance branch. Saying so is cheaper
			// than letting a mistyped name look like a correct classification. The types come from the
			// shipped .prp documents and cannot change while the scene is loaded, so this is counted
			// once over every instance rather than per frame over the frustum survivors.
			_propTypeOmissionLogged = true;
			ReportUnmappedPropTypes();
		}
	}

	private readonly HashSet<PropGpuMesh> _terrainAdaptFallbackReported = [];
	private readonly HashSet<PropGpuMesh> _terrainAdaptShadowReported = [];

	/// <summary>The per-draw slots of the prop constant block (layout: <see cref="PropConstantLayout"/>).</summary>
	private void WriteInstanceConstants(float[] constants, Matrix4x4 world, PropGpuMesh mesh, IslandPropInstance instance, float instanceY)
	{
		WriteMatrix(constants, PropConstantLayout.World, world);
		constants[PropConstantLayout.DiffuseColour + 0] = mesh.DiffuseColor.X * instance.Color.X;
		constants[PropConstantLayout.DiffuseColour + 1] = mesh.DiffuseColor.Y * instance.Color.Y;
		constants[PropConstantLayout.DiffuseColour + 2] = mesh.DiffuseColor.Z * instance.Color.Z;
		constants[PropConstantLayout.AlphaRef] = mesh.AlphaRef;
		// The shader samples cModelNormalTex at t3 only when this is non-zero: the failure-marker heap
		// has one descriptor and must not sample t3.
		constants[PropConstantLayout.ToneMapX] = mesh.NormalTextureIndex >= 0 ? mesh.GlossEncoding : 0f;
		// Without a cModelDiffTex the shader uses the shipped DIFFUSE_ENABLED=0 constant and skips t0.
		constants[PropConstantLayout.TextureFlags] = PropConstantLayout.EncodeTextureFlags(mesh.TextureIndex >= 0, mesh.MetallicTextureIndex >= 0, mesh.GlowEnabled);
		constants[PropConstantLayout.TerrainFlags] = mesh.TerrainFlags; // Terrain-family tint multiply, prop_terrain.fx:564-568
		constants[PropConstantLayout.TerrainRepetition] = mesh.TerrainRepetition;
		constants[PropConstantLayout.TerrainSkirtHeight] = mesh.TerrainSkirtHeight;
		// A .cfg MODEL carries its material's arm (relative, or absolute = height + 0.01, model_base.fxh:487-488);
		// a .prp prop keeps the instance's own AdaptTerrainHeight flag. Both need the coarse height map bound.
		constants[PropConstantLayout.AdaptTerrainHeight] = !_propHeightBound
			? PropConstantLayout.TerrainAdaptNone
			: mesh.FromPropDocument
				? (instance.AdaptTerrainHeight ? PropConstantLayout.TerrainAdaptRelative : PropConstantLayout.TerrainAdaptNone)
				: mesh.TerrainAdaptMode;
		constants[PropConstantLayout.InstanceY] = instanceY;
		constants[PropConstantLayout.EmissiveX] = mesh.EmissiveLinear.X;
		constants[PropConstantLayout.EmissiveY] = mesh.EmissiveLinear.Y;
		constants[PropConstantLayout.EmissiveZ] = mesh.EmissiveLinear.Z;
		if (mesh.PropType == DecalPropType)
		{
			// The Decal shader has no alpha test; these slots carry cOpacity, the align mode and cDepthBias (Prop.hlsl).
			constants[PropConstantLayout.AlphaRef] = mesh.Opacity * instance.Color.W;
			constants[PropConstantLayout.AdaptTerrainHeight] = mesh.TerrainDecal && _propHeightBound ? 4f : mesh.AlignOnWater > 0f ? 2f : 3f;
			constants[PropConstantLayout.InstanceY] = mesh.TerrainDecal ? TerrainDecalDepthBias : mesh.DepthBias;
		}
	}

	/// <summary>
	/// Binds the mesh's own textures: the [diffuse, terrain diffuse, terrain normal] run (root table 1:
	/// t0, t9, t10), the normal map (table 4) and, when present, the metallic map (table 3).
	/// </summary>
	private void BindMeshTextures(PropGpuMesh mesh, GpuDescriptorHandle heapStart, uint increment)
	{
		_commandList.SetGraphicsRootDescriptorTable(1, Offset(heapStart, increment, Math.Max(0, mesh.TripleIndex)));
		_commandList.SetGraphicsRootDescriptorTable(4, Offset(heapStart, increment, Math.Max(0, mesh.NormalTextureIndex)));
		if (mesh.MetallicTextureIndex >= 0)
		{
			_commandList.SetGraphicsRootDescriptorTable(3, Offset(heapStart, increment, mesh.MetallicTextureIndex));
		}
	}

	private static GpuDescriptorHandle Offset(GpuDescriptorHandle start, uint increment, int slot)
	{
		start.Ptr += (ulong)(increment * (uint)slot);
		return start;
	}

	/// <summary>
	/// Counts the instances whose <c>.prp</c> <c>Type</c> is not one of the engine's nine names	/// <summary>
	/// Counts the instances whose <c>.prp</c> <c>Type</c> is not one of the engine's nine names and
	/// prints the distinct names once, so the raw-distance branch is auditable from the log.
	/// </summary>
	private void ReportUnmappedPropTypes()
	{
		Dictionary<string, int> unmapped = new(StringComparer.Ordinal);
		int unmappedInstances = 0;
		if (_propScene is not { } scene)
		{
			return;
		}
		foreach (IslandPropInstance instance in scene.Instances)
		{
			if (!_propMeshByModel.TryGetValue(instance.FileIndex, out PropGpuMesh? mesh) || mesh.PropType >= 0)
			{
				continue;
			}
			unmappedInstances++;
			string name = mesh.PropTypeName ?? "(none)";
			unmapped[name] = unmapped.TryGetValue(name, out int count) ? count + 1 : 1;
		}
		if (unmappedInstances == 0)
		{
			return;
		}
		string names = string.Join(
			", ",
			unmapped.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.Ordinal)
				.Select(pair => $"'{pair.Key}' {pair.Value:N0}"));
		DebugLog.Engine(
			LogModule.Rd3d,
			"CIslandViewer::Render",
			LogLevel.Warning,
			$"RenderOmission  {unmappedInstances:N0} of {scene.Instances.Count:N0} prop instance(s) use a .prp Type outside the engine's 9-entry table and take the raw-distance branch; shipped type name(s): {names}");
	}

	/// <summary>
	/// The 56-dword prop constant block: view-projection, then the per-instance world matrix (written
	/// per draw at offset 16) and diffuse colour/alpha ref (offset 32), then the light, ambient,
	/// diffuse, tone-map and post-effect tail. Shared by the prop pass and the failure-marker draw, so
	/// the root constant size (56) and the offsets stay in one place.
	/// </summary>
	private float[] BuildPropConstants(Matrix4x4 viewProjection)
	{
		float[] constants = new float[PropConstantLayout.Count];
		WriteMatrix(constants, PropConstantLayout.ViewProjection, viewProjection);
		constants[PropConstantLayout.LightDirection + 0] = _cLgtDirection.X;
		constants[PropConstantLayout.LightDirection + 1] = _cLgtDirection.Y;
		constants[PropConstantLayout.LightDirection + 2] = _cLgtDirection.Z;
		constants[PropConstantLayout.AmbientShare + 0] = _ambientShare.X;
		constants[PropConstantLayout.AmbientShare + 1] = _ambientShare.Y;
		constants[PropConstantLayout.AmbientShare + 2] = _ambientShare.Z;
		constants[PropConstantLayout.DiffuseShare + 0] = _diffuseShare.X;
		constants[PropConstantLayout.DiffuseShare + 1] = _diffuseShare.Y;
		constants[PropConstantLayout.DiffuseShare + 2] = _diffuseShare.Z;
		constants[PropConstantLayout.ToneMapX] = _exposure;
		// The failure marker binds its diffuse texture and no metallic map. Every other slot stays 0:
		// no skirt, no emissive, no terrain material, no tint, no height adaptation (so a marker is
		// never displaced).
		constants[PropConstantLayout.TextureFlags] = 1f;
		return constants;
	}

	/// <summary>
	/// Writes the prop pass's b1 shadow block (20 dwords): the biased world-to-UV matrix, the map
	/// size, the receiver bias and the light-space depth range. Same values as the terrain block's
	/// tail; with no shadow projection the matrix pushes every point outside the map so the prop
	/// shader returns lit.
	/// </summary>
	private void WritePropShadowConstants(bool shadowEnabled = true)
	{
		if (_props.ShadowConstants == null)
		{
			return;
		}
		Span<float> data = _props.ShadowConstants.Map<float>(0, 92);
		// Dwords 48..75: this frame's cbScattering (constants_scattering.fxh:18-33, the 28 dwords the
		// sky/terrain/water read), so props run the shipped ComputeScattering (prop_simple_pbr.fx:175,
		// model_common.fxh:642 ApplyScattering). 76..79 cCamPosition, 80..83 cDayNight, 84..87 cTimeOfDay.
		for (int k = 0; k < 28; k++)
		{
			data[48 + k] = _scattering[k];
		}
		Vector3 eye = _camera.Position;
		data[76] = eye.X; data[77] = eye.Y; data[78] = eye.Z;
		data[79] = _terrain?.GlowBrightness ?? 0f; // cGlowBrightness (constants.fxh:127), measured live
		// propFrame: the pad after cScatteringFactor (written above from _scattering[25..27], which props
		// never read) now holds the per-frame height reciprocal and irradiance lerp.
		// 88..91 propAO: cSunAO, cAOIntensity, cSOIntensity (cbPerFrame +0xE0, measured live).
		data[88] = _terrain?.SunAO ?? 0f;
		data[89] = _terrain?.AOIntensity ?? 0f;
		data[90] = _terrain?.SOIntensity ?? 0f;
		// propAO.w is read by no shipped term; the viewer's prop shader reads it as the --debug-veg mode
		// (VegDiag). 0 is full shading, which is what every run without the flag writes.
		data[91] = VegDiag.ShaderMode;
		data[73] = _heightRecX;
		data[74] = _heightRecZ;
		data[75] = _irradianceLerp;
		data[80] = _dayNight.X; data[81] = _dayNight.Y; data[82] = _dayNight.Z; data[83] = _dayNight.W;
		data[84] = _timeOfDay.X; data[85] = _timeOfDay.Y; data[86] = _timeOfDay.Z; data[87] = _timeOfDay.W;
		// Dwords 40..47: BlendTerrainGrit inputs, the same values the terrain pass uploads
		// (cGritTilingRec, cGritSlope, cGritAlphaSharpness) and cTerrainSize.zw for SampleGritMap.
		data[40] = _gritTilingRec;
		data[41] = _gritSlope;
		data[42] = _gritSharpness;
		data[43] = _gritTexture != null && _gritMapTexture != null && _gritTilingRec > 0f ? 1f : 0f;
		data[44] = _terrain is { GridWorldX: > 0f } g1 ? 1f / g1.GridWorldX : 0f;
		data[45] = _terrain is { GridWorldZ: > 0f } g2 ? 1f / g2.GridWorldZ : 0f;
		// propTerrainSize.zw: cPrefilteredSpecCubeSizeLog2 (constants.fxh:135) and the spec-bound flag.
		data[46] = _specCubeLog2;
		data[47] = _spec0 != null && _spec1 != null && _brdf != null ? 1f : 0f;
		// Dwords 20..39: the tint decode for Terrain props (same values as the terrain tint CBV).
		data[20] = 1f; data[21] = 0f; data[22] = _tintColor.CrFromCr; data[23] = 0f;
		data[24] = 1f; data[25] = _tintColor.CbFromCb; data[26] = _tintColor.CrFromCrG; data[27] = 0f;
		data[28] = 1f; data[29] = _tintColor.CbFromCbB; data[30] = 0f; data[31] = 0f;
		data[32] = _tintColor.ChromaOffset;
		data[33] = _tintColor.Gamma;
		data[34] = _tintColor.Scale;
		data[35] = GlobalTintTexture != null && GlobalTintWorld is { X: > 0f, Y: > 0f } ? 1f : 0f;
		data[36] = GlobalTintWorld.X > 0f ? 1f / GlobalTintWorld.X : 0f;
		data[37] = GlobalTintWorld.Y > 0f ? 1f / GlobalTintWorld.Y : 0f;
		data[38] = 0f;
		data[39] = 0f;
		if (shadowEnabled && _shadowProjection is { } shadow)
		{
			WriteMatrix(data, 0, shadow.ShadowMatrix);
			data[16] = ShadowPass.MapSize;
			data[17] = ShadowPass.MapSize;
			data[18] = shadow.DepthBias;
			data[19] = shadow.DepthRange.Y;
		}
		else
		{
			WriteMatrix(data, 0, Matrix4x4.CreateTranslation(2f, 2f, 0f));
			data[16] = 0f;
			data[17] = 0f;
			data[18] = 0f;
			data[19] = 0f;
		}
		_props.ShadowConstants.Unmap(0, null);
	}

	/// <summary>
	/// Draws the shipped failure object at every instance whose asset the prop loader reported as
	/// missing, with the config's <c>cDiffuseColor</c> and <c>cAlphaRef</c> (the prop pixel shader's
	/// cutout test) and the instance's own shipped transform. Only reached when the debug mode is on.
	/// </summary>
	private void DrawFailureMarkers(Matrix4x4 viewProjection, ReadOnlySpan<Vector4> frustum)
	{
		if (!FailureMarkers.Enabled || _failureMarkerMesh == null || _failureSrvHeap == null || _props.Pipeline == null || _props.RootSignature == null)
		{
			return;
		}
		PropGpuMesh mesh = _failureMarkerMesh;
		_commandList.SetGraphicsRootSignature(_props.RootSignature);
		_commandList.SetDescriptorHeaps(_failureSrvHeap);
		_commandList.SetGraphicsRootDescriptorTable(1, _failureSrvHeap.GetGPUDescriptorHandleForHeapStart());
		// Root parameter 2 is the LUT table and 3 is cBlueNoiseTex; this heap has one descriptor, so
		// point both at the marker texture. post.z and post.w are forced to 0 below, so neither is
		// sampled on this path.
		GpuDescriptorHandle failureSpec = _failureSrvHeap.GetGPUDescriptorHandleForHeapStart();
		failureSpec.Ptr += (ulong)(7 * _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView));
		_commandList.SetGraphicsRootDescriptorTable(2, failureSpec);
		_commandList.SetGraphicsRootDescriptorTable(3, _failureSrvHeap.GetGPUDescriptorHandleForHeapStart());
		// Root parameter 4 is the model normal map at t3; toneMap.x is forced to 0 below, so it is
		// never sampled on this path. The address is still set because a root table must be bound.
		_commandList.SetGraphicsRootDescriptorTable(4, _failureSrvHeap.GetGPUDescriptorHandleForHeapStart());
		// Shadow: the debug markers take no shadow term, so the block's matrix is the lit identity
		// (translation outside [0,1]) and t4 is a bound-but-never-sampled descriptor.
		WritePropShadowConstants(shadowEnabled: false);
		_commandList.SetGraphicsRootConstantBufferView(5, _props.ShadowConstantsGpu);
		_commandList.SetGraphicsRootDescriptorTable(6, _failureSrvHeap.GetGPUDescriptorHandleForHeapStart());
		GpuDescriptorHandle failureHeight = _failureSrvHeap.GetGPUDescriptorHandleForHeapStart();
		failureHeight.Ptr += (ulong)_device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		_commandList.SetGraphicsRootDescriptorTable(7, failureHeight);
		_commandList.SetPipelineState(_props.Pipeline);
		_commandList.IASetVertexBuffers(0, new VertexBufferView(mesh.VertexBuffer.GPUVirtualAddress, (uint)(mesh.VertexCount * ShadowPass.PropVertexStride), ShadowPass.PropVertexStride));
		_commandList.IASetIndexBuffer(mesh.IndexBuffer.GPUVirtualAddress, (uint)(mesh.IndexCount * 4), Format.R32_UInt);
		_commandList.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
		float[] constants = BuildPropConstants(viewProjection);
		// This draw binds its own one-descriptor heap (_failureSrvHeap), so the colour-grading LUT is
		// not in the table: post.z must stay 0 or PropPS would sample an unbound t1.
		constants[PropConstantLayout.EmissiveX] = 0f;
		constants[PropConstantLayout.EmissiveY] = 0f;
		// No cModelNormalTex on this path: PropPS must take the vertex normal, not a texture.
		constants[PropConstantLayout.ToneMapX] = 0f;
		int drawn = 0;
		foreach (FailureMarker marker in _failureMarkers)
		{
			Matrix4x4 world = Matrix4x4.CreateScale(marker.Scale)
				* Matrix4x4.CreateFromQuaternion(marker.Rotation)
				* Matrix4x4.CreateTranslation(marker.Position);
			Vector3 center = Vector3.Transform(mesh.LocalCenter, world);
			float radius = mesh.LocalRadius * MathF.Max(MathF.Abs(marker.Scale.X), MathF.Max(MathF.Abs(marker.Scale.Y), MathF.Abs(marker.Scale.Z)));
			if (!SphereInFrustum(frustum, center, radius))
			{
				continue;
			}
			WriteMatrix(constants, PropConstantLayout.World, world);
			constants[PropConstantLayout.DiffuseColour + 0] = mesh.DiffuseColor.X;
			constants[PropConstantLayout.DiffuseColour + 1] = mesh.DiffuseColor.Y;
			constants[PropConstantLayout.DiffuseColour + 2] = mesh.DiffuseColor.Z;
			constants[PropConstantLayout.AlphaRef] = mesh.AlphaRef;
			_commandList.SetGraphicsRoot32BitConstants(0, constants, 0);
			FrameStats.CountIndexedDraw(mesh.IndexCount, 1);
			_commandList.DrawIndexedInstanced(mesh.IndexCount, 1, 0, 0, 0);
			drawn++;
		}
		if (drawn != _lastDrawnMarkers)
		{
			_lastDrawnMarkers = drawn;
			// Console only: the log panel is the engine-log view and its content is a separate
			// concern, so a per-frame draw count does not disturb it.
			Console.WriteLine($"failure  drew {drawn:N0} marker(s) of {_failureMarkers.Count:N0}");
		}
	}

	private void BindPropHeightAndCubes(CpuDescriptorHandle heapStart, uint increment, int slot)
	{
		EnsurePropHeightTexture();
		CpuDescriptorHandle height = heapStart;
		DescriptorTable.Advance(ref height, increment, (uint)slot);
		_device.CreateSrvNoted(_propHeightTexture, null, height);
		_irradiance0 ??= PlaceholderZeroCube("irradiance-cube-0", "no <DiffuseCubePath0> cube uploaded; ambient term 0", Format.R16G16B16A16_Float, 1);
		_irradiance1 ??= PlaceholderZeroCube("irradiance-cube-1", "no <DiffuseCubePath1> cube uploaded; ambient term 0", Format.R16G16B16A16_Float, 1);
		WriteCubeSrv(heapStart, slot + 1, _irradiance0, _irradiance0Format, _irradiance0Mips);
		WriteCubeSrv(heapStart, slot + 2, _irradiance1, _irradiance1Format, _irradiance1Mips);
		// t13..t15 (root parameter 2): cPrefilteredSpecularCube0/1 and the BRDF LUT, the resources the
		// terrain's GetSpecularEnvironmentRadiance samples. Null SRVs when not loaded; propTerrainSize.w
		// is then 0 and the prop shader does not sample them.
		if (_spec0 != null && _spec1 != null && _brdf != null)
		{
			WriteCubeSrv(heapStart, slot + 6, _spec0, _spec0Format, _spec0Mips);
			WriteCubeSrv(heapStart, slot + 7, _spec1, _spec1Format, _spec1Mips);
			WriteTexture2DSrv(heapStart, slot + 8, _brdf, _brdfFormat, _brdfMips);
		}
		else
		{
			for (int k = 6; k < 9; k++)
			{
				CpuDescriptorHandle empty = heapStart;
				empty.Ptr = UIntPtr.Add(empty.Ptr, (int)(increment * (uint)(slot + k)));
				WriteNullTexture2DSrv(empty);
			}
		}
		// t8: the island tint atlas. With no atlas a null SRV keeps the static range valid and
		// propTintParams.w = 0 keeps the shader from sampling it.
		// t11 / t12: the terrain's GritMap2 coverage and grit diffuse, the resources psTerrain samples
		// (functions_terrain.fxh:316-479). Null when the set ships none; propGrit.w = 0 then.
		ID3D12Resource?[] grit = [_gritMapTexture, _gritTexture];
		for (int k = 0; k < 2; k++)
		{
			CpuDescriptorHandle gritSlot = heapStart;
			gritSlot.Ptr = UIntPtr.Add(gritSlot.Ptr, (int)(increment * (uint)(slot + 4 + k)));
			if (grit[k] is { } gritResource)
			{
				_device.CreateSrvNoted(gritResource, null, gritSlot);
			}
			else
			{
				WriteNullTexture2DSrv(gritSlot);
			}
		}
		CpuDescriptorHandle tint = heapStart;
		tint.Ptr = UIntPtr.Add(tint.Ptr, (int)(increment * (uint)(slot + 3)));
		if (GlobalTintTexture != null)
		{
			_device.CreateSrvNoted(GlobalTintTexture, null, tint);
		}
		else
		{
			_device.CreateSrvNoted(null, new ShaderResourceViewDescription
			{
				Format = Format.R8G8B8A8_UNorm,
				ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
				Shader4ComponentMapping = ShaderComponentMapping.Default,
				Texture2D = new Texture2DShaderResourceView { MipLevels = 1 },
			}, tint);
		}
	}

	private float[]? _propHeightWorld;

	private PropTerrainCullBounds.Adjustment?[]? _propCullAdjustments;

	/// <summary>
	/// The instance's world bounding sphere where the vertex shader actually puts it: an adapted or
	/// terrain-decal prop is moved onto the terrain (<see cref="PropTerrainCullBounds"/>), so the frustum
	/// test and the shadow fit must not use its stored Y. Evaluated once per instance; the placement is static.
	/// </summary>
	private (Vector3 Center, float Radius) PropCullSphere(int instanceIndex, IslandPropInstance instance, PropGpuMesh mesh, Matrix4x4 world)
	{
		Vector3 center = Vector3.Transform(mesh.LocalCenter, world);
		float radius = mesh.LocalRadius * MathF.Max(MathF.Abs(instance.Scale.X), MathF.Max(MathF.Abs(instance.Scale.Y), MathF.Abs(instance.Scale.Z)));
		bool terrainDecal = mesh.PropType == DecalPropType && mesh.TerrainDecal;
		if (_propHeightWorld == null || !(terrainDecal || (instance.AdaptTerrainHeight && mesh.PropType != DecalPropType)))
		{
			return (center, radius);
		}
		if (_propCullAdjustments?.Length != _propScene!.Instances.Count)
		{
			_propCullAdjustments = new PropTerrainCullBounds.Adjustment?[_propScene.Instances.Count];
		}
		PropTerrainCullBounds.Adjustment adjustment = _propCullAdjustments[instanceIndex] ??= PropTerrainCullBounds.Evaluate(
			_propHeightWorld, _terrain!.CoarseWidth, _terrain.CoarseHeightSamples, CoarseHeightSampler.TexelsPerWorldUnit,
			center.X, center.Z, radius, terrainDecal ? center.Y : instance.Position.Y);
		return (center + new Vector3(0f, adjustment.CenterOffsetY, 0f), radius + adjustment.ExtraRadius);
	}

	/// <summary>One shipped coarser mesh level on the GPU.</summary>
	private sealed record PropLevelBuffers(ID3D12Resource VertexBuffer, ID3D12Resource IndexBuffer, uint VertexCount, uint IndexCount);

	/// <summary>
	/// Accumulates the drawn-instance list for <c>ISLAND_SHIPPED_DIAG=propdump</c>: instance index, level,
	/// fade, mesh and the whole per-draw constant block, hashed at the end of the batch. Two runs whose
	/// hashes match fed the GPU the same numbers, so a pixel difference is the GPU's, not the loader's.
	/// </summary>
	private void PropDump(int instanceIndex, PropFadeState.Result fade, PropGpuMesh mesh, float[] constants)
	{
		_propDump ??= new System.Text.StringBuilder();
		_propDump.Append(instanceIndex).Append(' ').Append(fade.Level).Append(' ')
			.Append(fade.Fading ? fade.Alpha.ToString("R", System.Globalization.CultureInfo.InvariantCulture) : "settled")
			.Append(' ').Append(mesh.PropType).Append(' ').Append(mesh.IndexCount);
		for (int k = 0; k < constants.Length; k++)
		{
			_propDump.Append(' ').Append(BitConverter.SingleToInt32Bits(constants[k]));
		}
		_propDump.AppendLine();
	}

	/// <summary>The accumulated dump, printed with its hash at the end of the batch.</summary>
	private System.Text.StringBuilder? _propDump;

	private PropLevelBuffers?[]? UploadLevelMeshes(PropModel model, bool plant)
	{
		if (model.LevelMeshes == null)
		{
			return null;
		}
		PropLevelBuffers?[] levels = new PropLevelBuffers?[model.LevelMeshes.Length];
		for (int level = 1; level < levels.Length; level++)
		{
			if (model.LevelMeshes[level] is { Vertices.Length: > 0, Indices.Length: > 0 } mesh)
			{
				(int vertices, ID3D12Resource vertexBuffer, ID3D12Resource indexBuffer) = UploadRdmMesh(mesh, plant);
				levels[level] = new PropLevelBuffers(vertexBuffer, indexBuffer, (uint)vertices, (uint)mesh.Indices.Length);
			}
		}
		return levels;
	}

	/// <summary>Draws one level of a mesh, setting its buffers only when the level differs from the bound one.</summary>
	private void DrawPropLevel(PropGpuMesh mesh, int level, ref int boundLevel)
	{
		PropLevelBuffers? buffers = level == 0 ? null : mesh.Levels?[level];
		uint indexCount = buffers?.IndexCount ?? mesh.IndexCount;
		if (level != boundLevel)
		{
			ID3D12Resource vertexBuffer = buffers?.VertexBuffer ?? mesh.VertexBuffer;
			ID3D12Resource indexBuffer = buffers?.IndexBuffer ?? mesh.IndexBuffer;
			uint vertexCount = buffers?.VertexCount ?? mesh.VertexCount;
			_commandList.IASetVertexBuffers(0, new VertexBufferView(vertexBuffer.GPUVirtualAddress, vertexCount * ShadowPass.PropVertexStride, ShadowPass.PropVertexStride));
			_commandList.IASetIndexBuffer(indexBuffer.GPUVirtualAddress, indexCount * 4, Format.R32_UInt);
			_commandList.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
			boundLevel = level;
		}
		FrameStats.CountIndexedDraw(indexCount, 1);
		_commandList.DrawIndexedInstanced(indexCount, 1, 0, 0, 0);
	}

	private void EnsurePropHeightTexture()
	{
		if (_propHeightTexture != null)
		{
			return;
		}
		float[]? raw = _terrain?.CoarseHeights;
		int width = _terrain?.CoarseWidth ?? 0;
		int height = _terrain?.CoarseHeightSamples ?? 0;
		if (raw == null || width <= 0 || height <= 0 || raw.Length < width * height)
		{
			_propHeightBound = false;
			_heightRecX = 0f;
			_heightRecZ = 0f;
			_propHeightTexture = UploadR32([0f], 1, 1);
			Console.WriteLine("RenderOmission  prop terrain height: no CoarseHeightMap on the mesh; AdaptTerrainHeight does not displace");
			return;
		}
		float[] world = new float[width * height];
		for (int i = 0; i < world.Length; i++)
		{
			world[i] = raw[i] * CoarseHeightSampler.WorldUnitsPerRawStep;
		}
		// functions_terrain.fxh:218-221. texel = 1/2 world unit, half texel = 0.25, rec = 2/mapSize,
		// so (xz + 0.25) * rec is the linear-sample coordinate of CoarseHeightSampler.GetHeightBilinear.
		_heightRecX = CoarseHeightSampler.TexelsPerWorldUnit / width;
		_heightRecZ = CoarseHeightSampler.TexelsPerWorldUnit / height;
		_propHeightBound = true;
		_propHeightWorld = world;
		_propHeightTexture = UploadR32(world, width, height);
		Console.WriteLine($"props    height texture {width}x{height} R32_Float from {PropTerrainHeightField.MapTag}, reciprocal ({_heightRecX:0.######}, {_heightRecZ:0.######})");
	}
}
