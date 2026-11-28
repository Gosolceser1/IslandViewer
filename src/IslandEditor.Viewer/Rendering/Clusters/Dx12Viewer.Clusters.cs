using System.Numerics;
using IslandEditor.Core.Data;
using IslandEditor.Core.Games;
using IslandEditor.Formats.FileDb;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Clusters;
using IslandEditor.Viewer.Passes;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Dxc;

using IslandEditor.Rendering;

using IslandEditor.Rendering.Passes;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// The distance-cluster pass: the octree over the island's props, the per-frame stream (budget,
/// nearest-first builds, FIFO eviction), the atlas and material buffer upload, and the draw that
/// replaces the per-instance props beyond <c>ClusterStartDistance</c>.
///
/// <para>
/// Engine evidence, all from ENGINE-1800.md §5 "Distance clusters": tree constructor
/// <c>FUN_141d10490</c> (16 m cells, 4096 m extent), insert <c>FUN_141d11110</c>, decision
/// <c>FUN_141d136d0</c>, gather <c>FUN_141cd3010</c>, piece append <c>FUN_141cd3a30</c>, build
/// <c>FUN_141cd2240</c>, finalise <c>FUN_141cd3640</c> (<c>"DistanceClusterVB"</c> /
/// <c>"DistanceClusterIB"</c>), budget <c>FUN_141d12360</c>, eviction <c>FUN_141e71c50</c>, atlas
/// allocator <c>FUN_141e71830</c>, material buffer <c>FUN_141cd7450</c> / <c>FUN_141e719e0</c>.
/// The vertex and material layouts are the shipped shaders <c>distance_cluster.fx</c> and
/// <c>distance_cluster_atlas_packer.fx</c>.
/// </para>
/// </summary>
public sealed partial class Dx12Viewer
{
	/// <summary>The engine's atlas: 64 x 64 tiles of 32 texels (slot &amp; 63, slot &gt;&gt; 6).</summary>
	private const int ClusterAtlasSize = 2048;

	/// <summary><c>FUN_141e725d0</c>: mips of 32 / 16 / 8 / 4 texels per tile.</summary>
	private const int ClusterAtlasMips = 4;

	/// <summary><c>FUN_141e71830</c>: at most 0x1000 atlas slots.</summary>
	private const int ClusterAtlasSlots = 0x1000;

	/// <summary><c>FUN_141cd7450</c>: the material buffer is capped at 0x4000 elements.</summary>
	private const int ClusterMaterialCap = 0x4000;

	/// <summary>b0 of the cluster pass: 16 (viewProjection) + 4 + 4 + 4 dwords.</summary>
	private const int ClusterFrameDwords = 28;

	/// <summary>One packer dispatch block: the 40-byte <c>cbAtlasPacker</c> rounded up to a CBV's 256.</summary>
	private const int ClusterPackerBlockBytes = 256;

	private ClusterSettings _clusterSettings;
	private ClusterOctree? _clusterOctree;
	private ClusterStreaming? _clusterStreaming;
	private ClusterSource?[] _clusterSources = [];
	private int[] _clusterNodeOfInstance = [];
	private readonly Dictionary<(int Diffuse, int Normal, int Metallic), int> _clusterAtlasSlot = [];
	private readonly List<(int Diffuse, int Normal, int Metallic)> _clusterAtlasKeys = [];
	private readonly List<(ID3D12Resource? Diffuse, ID3D12Resource? Normal, ID3D12Resource? Metallic)> _clusterAtlasResources = [];
	private readonly List<ID3D12Resource> _clusterSourceResources = [];
	private readonly Dictionary<(uint, uint, uint), int> _clusterMaterialIndex = [];
	private readonly List<uint> _clusterMaterialData = [];
	private int[] _clusterMaterialOfModel = [];
	private ID3D12Resource? _clusterMaterialBuffer;
	private ulong _clusterMaterialGpu;
	private int _clusterMaterialCount;
	private ID3D12Resource? _clusterDiffAlpha;
	private ID3D12Resource? _clusterGlossMetal;
	private ID3D12RootSignature? _clusterRootSignature;
	private ID3D12PipelineState? _clusterPipeline;
	private ID3D12DescriptorHeap? _clusterDrawHeap;
	private ID3D12RootSignature? _clusterPackerRoot;
	private ID3D12PipelineState? _clusterPackerPipeline;
	private ID3D12DescriptorHeap? _clusterPackerHeap;
	private ID3D12Resource? _clusterPackerConstants;
	private readonly Dictionary<ClusterMesh, (ID3D12Resource Vb, ID3D12Resource Ib)> _clusterGpu = [];
	private readonly List<(ClusterMesh Mesh, float Alpha)> _clusterDrawList = [];
	private bool _clusterInitialised;
	private bool _clusterPrewarmed;
	private bool _clusterBandsReported;
	private int _clusterDrawnInstances;
	private int _clusterDraws;
	private int _bandInside;
	private int _bandMiddle;
	private int _bandBeyond;
	private int _bandDrawnInside;
	private int _bandDrawnMiddle;
	private int _bandDrawnBeyond;

	/// <summary>
	/// Reads the three cluster settings, builds the octree over every prop instance, resolves each
	/// model's cluster geometry and material, uploads the atlas and the material buffer, and creates
	/// the pass's pipelines.
	/// </summary>
	private void CreateDistanceClusters(PropScene props)
	{
		// Distance clusters are the Anno 1800 forward renderer's pass (ENGINE-1800.md §5). Anno 117 is
		// deferred (psTerrainDeferred) and has no such pass, so this is gated on the session's render
		// path - the game's own rule, not a viewer switch. 117's frame is therefore untouched by this
		// file: no octree, no atlas, no cluster draw, and no per-instance branch taken.
		if (_renderPath.Game != GameId.Anno1800)
		{
			return;
		}
		// OFF BY DEFAULT: the cluster geometry replaces distant props with a coarser merged mesh, and
		// its look is not yet equivalent to the per-instance path (the atlas tiles are rebuilt from the
		// prop texture rather than the engine's pre-packed ones, so vegetation reads paler). Visual
		// accuracy is not tradeable, so a normal run keeps the per-instance props; ISLAND_DCLUSTER=1
		// enables the pass for measurement. This is a viewer diagnostic switch, not a game setting.
		if (!ViewerSwitches.DistanceClusters)
		{
			Log.Omission("RO-CLUSTER-DEFAULT", "cluster.default",
				"distance clusters are OFF by default: the pass replaces every prop beyond ClusterStartDistance with a merged cluster mesh, and its look is not yet equal to the per-instance path (the shipped pre-packed DiffAlpha/GlossMetal atlas tiles are absent from this install, so the atlas is rebuilt from each prop's own texture and vegetation reads paler). Set ISLAND_DCLUSTER=1 to enable the pass; the per-instance props are what a default run draws",
				Confidence.Verified, "FUN_141cd3010", "distance_cluster.fx:230-349");
			return;
		}
		using (Log.Time("init.distanceclusters"))
		{
			EngineQualitySettings? quality = TerrainBuilder.Quality;
			int tier = 0;
			if (quality != null)
			{
				tier = _viewDistanceTier ?? quality.IndexOfTier(TerrainBuilder.QualityTier ?? EngineQualitySettings.TierOrder[^1]) ?? 0;
			}
			_clusterSettings = ClusterSettings.Read(quality, tier);
			if (!_clusterSettings.Enabled)
			{
				Log.Omission("RO-CLUSTER-SETTINGS", "cluster.settings",
					quality == null
						? "distance clusters are off: the shipped enginesettings document did not load, so ClusterStartDistance / ClusterViewDistance / DClusterCacheSizeFactor (CEngineSettings +0xa0 / +0xa8 / +0xb4, reader 0x141c72190) have no value and nothing is assumed"
						: $"distance clusters are off: tier {EngineQualitySettings.TierOrder[tier]} ships no ClusterViewDistance or no DClusterCacheSizeFactor, and neither is substituted",
					Confidence.Unknown, "0x141c72190", "CEngineSettings +0xa0/+0xa8/+0xb4");
				return;
			}
			Console.WriteLine(_clusterSettings.Describe());

			// Per-model cluster geometry: the shipped LowPolyData block of the prop's own .brp (the
			// engine's baked cluster mesh - FUN_141cd6b50 reads it out of the document, FUN_141cc6140
			// descends into it), and the coarsest shipped _lodN level only for the models whose block
			// ships no geometry. 117 never reaches this file (the render-path gate above), so a .bfg
			// block is only consulted for an 1800 .cfg model.
			ArchiveGameDataSource? clusterSource = ShippedArchive ?? _shippedSource;
			_clusterSources = new ClusterSource?[props.Models.Count];
			_clusterMaterialOfModel = new int[props.Models.Count];
			int lowPolyUsed = 0;
			int coarsestUsed = 0;
			int baseUsed = 0;
			int noMesh = 0;
			int lowPolyNoSibling = 0;
			int lowPolyNoBlock = 0;
			int lowPolyNoGeometry = 0;
			int lowPolyUnreadable = 0;
			int lowPolyMultiSet = 0;
			int lowPolyBoxMismatch = 0;
			int lowPolyUnreadWord = 0;
			long lowPolyVertices = 0;
			long lowPolyTriangles = 0;
			string? firstLowPolyProblem = null;
			Dictionary<string, LowPolyData?> lowPolyByPath = new(StringComparer.OrdinalIgnoreCase);
			for (int i = 0; i < props.Models.Count; i++)
			{
				PropModel model = props.Models[i];
				if (!_propMeshByModel.TryGetValue(i, out PropGpuMesh? gpu))
				{
					noMesh++;
					continue;
				}
				// The LowPolyData sibling: a .prp's is its .brp (docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md §5),
				// a .cfg MODEL's is its .bfg (FUN_141e5ed70 builds {".bfg", ".cfg"}).
				ClusterGeometry? geometry = null;
				if (clusterSource != null && (model.DescriptorPath.EndsWith(".prp", StringComparison.OrdinalIgnoreCase)
					|| model.DescriptorPath.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase)))
				{
					string sibling = Path.ChangeExtension(model.DescriptorPath,
						model.DescriptorPath.EndsWith(".prp", StringComparison.OrdinalIgnoreCase) ? ".brp" : ".bfg");
					if (!lowPolyByPath.TryGetValue(sibling, out LowPolyData? lowPoly))
					{
						lowPoly = ReadLowPolyData(clusterSource, sibling, out string blockReason);
						lowPolyByPath[sibling] = lowPoly;
						if (lowPoly == null)
						{
							firstLowPolyProblem ??= $"{sibling}: {blockReason}";
						}
					}
					if (lowPoly == null)
					{
						if (clusterSource.TryFind(sibling, out _))
						{
							lowPolyNoBlock++;
						}
						else
						{
							lowPolyNoSibling++;
						}
					}
					else
					{
						geometry = ClusterGeometry.FromLowPoly(lowPoly, out string geometryReason);
						if (geometry == null)
						{
							lowPolyNoGeometry++;
							firstLowPolyProblem ??= $"{sibling}: {geometryReason}";
						}
						else
						{
							if (lowPoly.TextureSets.Count > 1)
							{
								lowPolyMultiSet++;
							}
							if (!lowPoly.BoxMatchesVertices)
							{
								lowPolyBoxMismatch++;
							}
							if (lowPoly.Vertices.Any(v => v.Unread != 0))
							{
								lowPolyUnreadWord++;
							}
							lowPolyVertices += lowPoly.Vertices.Count;
							lowPolyTriangles += lowPoly.TriangleCount;
						}
					}
				}
				else if (clusterSource == null && (model.DescriptorPath.EndsWith(".prp", StringComparison.OrdinalIgnoreCase)
					|| model.DescriptorPath.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase)))
				{
					lowPolyUnreadable++;
				}
				int level = 0;
				if (geometry == null)
				{
					RdmMesh mesh = model.Mesh;
					if (model.LevelMeshes is { } levels)
					{
						for (int l = levels.Length - 1; l >= 1; l--)
						{
							if (levels[l] is { Vertices.Length: > 0, Indices.Length: > 0 } coarser)
							{
								mesh = coarser;
								level = l;
								break;
							}
						}
					}
					if (mesh.Vertices.Length == 0 || mesh.Indices.Length == 0)
					{
						noMesh++;
						continue;
					}
					geometry = ClusterGeometry.FromRdm(mesh);
					if (level > 0)
					{
						coarsestUsed++;
					}
					else
					{
						baseUsed++;
					}
				}
				else
				{
					lowPolyUsed++;
				}
				// The engine's cluster material type (distance_cluster.fx:19-22).
				int type = gpu.PropType switch
				{
					1 or 2 or 3 => 1, // Plant / Grass / Pebble -> DCM_PLANT
					5 or 7 => 2,      // Decal / Decal Detail -> DCM_DECAL
					_ => 0,           // DCM_STANDARD
				};
				// One atlas slot per (diffuse, normal, metallic) descriptor triple, the engine's
				// per-material dedup (FUN_141e71830).
				(int, int, int) atlasKey = (gpu.TextureIndex, gpu.NormalTextureIndex, gpu.MetallicTextureIndex);
				if (!_clusterAtlasSlot.TryGetValue(atlasKey, out int slot))
				{
					slot = _clusterAtlasKeys.Count;
					if (slot >= ClusterAtlasSlots)
					{
						noMesh++;
						continue;
					}
					_clusterAtlasSlot[atlasKey] = slot;
					_clusterAtlasKeys.Add(atlasKey);
					_clusterAtlasResources.Add((gpu.DiffuseResource, gpu.NormalResource, gpu.MetallicResource));
				}
				// Gloss: 0 for a Plant (distance_cluster.fx:9), the neutral 1.0 for everything else.
				float gloss = type == 1 ? 0f : 1f;
				uint[] element = ClusterBuilder.Element(type, slot, gpu.DiffuseColor, gloss, (uint)gpu.TerrainFlags);
				// FUN_141e719e0: dedup on the three dwords.
				if (!_clusterMaterialIndex.TryGetValue((element[0], element[1], element[2]), out int material))
				{
					material = _clusterMaterialData.Count / 3;
					if (material >= ClusterMaterialCap)
					{
						noMesh++;
						continue;
					}
					_clusterMaterialIndex[(element[0], element[1], element[2])] = material;
					_clusterMaterialData.AddRange(element);
				}
				_clusterMaterialOfModel[i] = material;
				// The gather rule's extent stays the model's own render bounds: it is the footprint the
				// engine's 16 m / 6 m test is defined on, and LowPolyData's box is the same object at a
				// coarser tessellation, so switching it would move the rule rather than follow it.
				Vector3 extent = model.Mesh.BoundsMax - model.Mesh.BoundsMin;
				_clusterSources[i] = new ClusterSource(geometry, gpu.PropType, material, extent, level);
			}
			_clusterMaterialCount = _clusterMaterialData.Count / 3;

			// The octree: every prop instance at level 0, list 0.
			_clusterOctree = new ClusterOctree();
			_clusterNodeOfInstance = new int[props.Instances.Count];
			Vector3[] positions = new Vector3[props.Instances.Count];
			int outside = 0;
			for (int i = 0; i < props.Instances.Count; i++)
			{
				IslandPropInstance instance = props.Instances[i];
				positions[i] = new Vector3(instance.Position.X, instance.Position.Y, instance.Position.Z);
				ClusterOctree.Node? node = _clusterOctree.Insert(positions[i], 0, i);
				_clusterNodeOfInstance[i] = node?.Index ?? -1;
				if (node == null)
				{
					outside++;
				}
			}
			_clusterOctree.MergeBoxes(positions);
			_clusterStreaming = new ClusterStreaming(_clusterSettings, _clusterOctree, _clusterNodeOfInstance);

			Console.WriteLine(
				$"cluster  octree {_clusterOctree.NodeCount:N0} node(s) over {props.Instances.Count:N0} instance(s) " +
				$"({outside:N0} outside the +/-4096 m extent, dropped as FUN_141d10860 does); " +
				$"cluster geometry: {lowPolyUsed:N0} model(s) on the shipped LowPolyData block ({lowPolyVertices:N0} vertex, {lowPolyTriangles:N0} triangle(s) over {lowPolyByPath.Count(p => p.Value != null):N0} unique document(s)), " +
				$"{coarsestUsed:N0} on the coarsest _lodN fallback, {baseUsed:N0} on the base mesh fallback, {noMesh:N0} without a mesh");

			Log.Omission("RO-CLUSTER-LOWPOLY", "cluster.lowpoly",
				$"distance-cluster source geometry is READ: the engine's own baked cluster mesh, Prop/LowPolyData (a .prp's .brp) or Config/LowPolyData (a .cfg's .bfg), read by FUN_141cd6b50 (it builds the literal \"Vertices\" and looks it up by FNV-1a-64) and descended into by FUN_141cc6140 (0x141cc697f lea rdx,[0x1451ebc88] = \"LowPolyData\"). The 0x14-byte vertex is float3 position at +0, u16 u at +0x0c, u16 v at +0x0e, u16 at +0x10: rd3d::CLowPolyData::Add (0x141cd9050) writes TRUNC(clamp(uv,0.015625f,0.984375f)*65535f) at +0x0c (0x141cd989e) and +0x0e (0x141cd98ab), and 0xffff at +0x10 (0x141cd98af). The stored unorm pair is multiplied by the texture set's MaxUV: on baobab_tree_large_01.brp 534 vertices sit at a position its own .rdm also has and the stored u equals the .rdm u to 5 decimals while the stored v is exactly .rdm v / MaxUV.y. This run: {lowPolyUsed:N0} of {props.Models.Count:N0} model(s) on the shipped block, {coarsestUsed + baseUsed:N0} on a render LOD ({coarsestUsed:N0} coarser shipped level, {baseUsed:N0} base mesh) because their block ships no geometry ({lowPolyNoGeometry:N0} present but empty), {lowPolyNoBlock:N0} model(s) whose sibling document has no block at all, {lowPolyNoSibling:N0} whose sibling is not shipped, {noMesh:N0} without a mesh. Fallback reasons are legitimate data states, not substitutions: e.g. iceberg_01.bfg (368 B) carries Vertices(0)/Indices(0) and iceberg_01.brp carries no LowPolyData at all, and irrigation_channel_3way_01.bfg (10,728 B) is Vertices(0)/Indices(0) too. Across the install, 4,358 of 11,309 .brp/.bfg carry non-empty geometry (606 .brp, 67,689 vertices). The word at +0x10 is NOT FOUND (0 on the tree impostors, 1/2 on solid meshes; not a normal under 2b/255-1, (b-128)/127, R10G10B10A2 or octahedral 2x16) and the block's Flags is NOT FOUND; neither is used for rendering{(lowPolyUnreadWord > 0 ? $" and {lowPolyUnreadWord:N0} model(s) here carry a non-zero +0x10" : "")}. The MinUV arm of the UV rule is INFERRED (no shipped block observed with MinUV != 0) and {lowPolyMultiSet:N0} model(s) here draw a block with more than one texture set, where the set-0 scale is used because the port binds one material per model",
				Confidence.Verified, "FUN_141cd6b50", "0x141cd989e", "0x141cd98ab", "FUN_141cc6140", "baobab_tree_large_01.brp");
			Log.Omission("RO-CLUSTER-LISTS", "cluster.lists",
				"distance-cluster octree lists: FUN_141cd3010 gathers [node+0x78][0] and [1] only, and the identities of the five inserters (FUN_141c55260 list 0, FUN_141dc7350 list 1, FUN_141dca050 list 2, FUN_141c9d0f0/FUN_141c9dcd0 list 3, FUN_141e36f50 list 4) are unlabelled in the source analysis; every island prop is filed into list 0 and list 1 stays empty, so the list 0 = scene objects / list 1 = terrain instances split is not reproduced",
				Confidence.Unknown, "FUN_141cd3010", "FUN_141c55260", "FUN_141dc7350");
			Log.Omission("RO-CLUSTER-GATHER", "cluster.gather",
				"distance-cluster gather rule: this port applies the shipped thresholds (under 16 m scaled footprint, median scaled extent at most 6 m) with the .prp type standing in for the mesh kind, because the kind bits live on the runtime object that rd3d::CLowPolyData::Add builds from an .rdm (obj+0x98), not in any shipped file, so they cannot be evaluated per merged piece here. What the bits are is now read at instruction level and CORRECTS the earlier note: bit 3 (0x8) is not \"never merge\" but a per-object capacity overflow - 0x141cd9137 CMP RDX,0xffff / 0x141cd913c OR dword ptr [R15+0x98],0x8 when the accumulated vertex count would pass 65,535, and 0x141cd915c CMP RAX,0xbbb (=3,003) for the index count; bit 5 (0x20) is set at 0x141cd9f47 when the piece's material record has +0x38 == 0 and +0x20 == 1; and 0x141cda691 ORs &UNK_1451ebf80[param_6] (the four dwords 1, 2, 4, 0) into the same field, so bits 0..2 are a kind code the caller supplies",
				Confidence.Verified, "0x141cd9137", "0x141cd913c", "0x141cd915c", "0x141cd9f47", "0x141cda691", "&UNK_1451ebf80");
			Log.Omission("RO-CLUSTER-VERTEX", "cluster.vertex",
				"distance-cluster vertex packing: FUN_141cd3a30 writes the source normal halves into bits 22..31 of the first dword, but the shipped shader reads those 10 bits as the 5|5 texture coordinate (distance_cluster.fx:184-190); this port follows the shader and writes the UV there, so a cluster vertex carries position (8|6|8), UV (5|5), colour (6|6|5) and the material index (14 bits) in 8 bytes and no normal (the shader rebuilds the normal from screen-space derivatives, :263-271)",
				Confidence.Verified, "FUN_141cd3a30", "distance_cluster.fx:160-190", "distance_cluster.fx:263-271");
			Log.Omission("RO-CLUSTER-ATLAS", "cluster.atlas",
				"distance-cluster atlas: the engine packs two block-compressed atlases (cDstTexDiffAlpha BC3, cDstTexGlossMetal BC1, distance_cluster_atlas_packer.fx:27-28) with the shipped compute pass and, when the descriptor carries them, uploads the pre-packed DiffAlphaData / GlossMetalData tiles directly (FUN_141e72ba0) - and this install DOES ship those blocks (cypress_tree_02.brp carries DiffAlphaData and GlossMetalData beside MinUV/MaxUV). This port does not read them yet: the same packer expressions run into two 2048x2048 RGBA8 atlases with the engine's tile layout (32 >> mip, column slot & 63, row slot >> 6) and the same alpha remap, so the tile is a re-derivation of the texture rather than the shipped block",
				Confidence.Verified, "distance_cluster_atlas_packer.fx:319-375", "FUN_141e72ba0", "FUN_141e725d0");
			Log.Omission("RO-CLUSTER-ATLAS-SIZE", "cluster.atlas.size",
				"distance-cluster atlas dimensions: DCLUSTER_ATLAS_WIDTH / _HEIGHT / _PARTITION_SIZE are C++ compile defines and ship in no .fx; 2048 x 2048 with 32-texel partitions is inferred from the packer's (slot & 63, slot >> 6) tile arithmetic, the 32 >> mip tile sizes and the 0x1000 slot cap, which is what ENGINE-1800.md records",
				Confidence.Inferred, "distance_cluster_atlas_packer.fx:52-57", "FUN_141e725d0");
			Log.Omission("RO-CLUSTER-MATERIAL", "cluster.material",
				"distance-cluster material buffer: the 12-byte element is the shipped layout (distance_cluster.fx:36-45), but the engine fills its colour from the sub-mesh record s+0x08..0x10 (INFERRED as a tint) and its gloss from s+0x04, and neither field is recovered; the prop material's cDiffuseColor is written at its shipped value and the gloss multiplier is the neutral 1.0",
				Confidence.Inferred, "FUN_141cdb240", "distance_cluster.fx:99-128");
			Log.Omission("RO-CLUSTER-DISTSCALE", "cluster.distance",
				"distance-cluster distance scale: FUN_141d14190 multiplies the squared camera-to-node distance by [g_1462bc808+0x6f8], whose writer is not traced; the multiplier is the neutral 1.0 and no value is substituted",
				Confidence.Unknown, "FUN_141d14190", "g_1462bc808+0x6f8");
			Log.Omission("RO-CLUSTER-FADE", "cluster.fade",
				"distance-cluster instance fade: FUN_141d136d0 fades a node's instances out over [start + r, start + 2r) through *instAlpha; this port draws the cluster with the shipped fade-in over [start, start + r) and drops the instances at start + r instead of ramping them, because the per-instance path's dissolve bits carry the LOD fade and have no second alpha channel",
				Confidence.Verified, "FUN_141d136d0");
			Log.Omission("RO-CLUSTER-SHADING", "cluster.shading",
				"distance-cluster shading: the VS/PS decode, atlas mapping, tile bleeding fix, plant up-normal, DARKENING_FACTOR 0.7 and the alpha test are the shipped distance_cluster.fx expressions, but the lighting is this viewer's prop model (Prop.hlsl) rather than a compiled distance_cluster.fx, because the shipped effect needs the FX preprocessor (tools/shaderprep) and the install ships no compiled .fxo of it. The plant arm's cTintAtlasTex tint and cNoiseTex noise (:282-311) and the irradiance cube are not bound, so those terms are absent",
				Confidence.Verified, "distance_cluster.fx:230-349", "Prop.hlsl:493-620");

			try
			{
				UploadClusterMaterials();
			}
			catch (Exception ex)
			{
				throw new InvalidOperationException($"distance clusters: material buffer upload failed: {ex.Message}", ex);
			}
			try
			{
				BuildClusterAtlases();
			}
			catch (Exception ex)
			{
				throw new InvalidOperationException($"distance clusters: atlas build failed: {ex.Message}", ex);
			}
			_clusterInitialised = _clusterRootSignature != null && _clusterPipeline != null && _clusterMaterialBuffer != null;
			if (!_clusterInitialised)
			{
				// A cluster pass that did not come up must not touch the frame: the per-instance prop
				// path is exactly what a run without this pass draws, and the omission names it.
				Log.Omission("RO-CLUSTER-OFF", "cluster.off",
					"distance clusters are off for this run: the cluster pass's root signature, pipeline state or material buffer did not come up (the reason is printed by 'cluster-pso' above), so every prop is drawn on the per-instance path and no cluster geometry is built into the frame",
					Confidence.Unknown, "FUN_141cd3640");
			}
		}
	}

	/// <summary>
	/// Reads a prop's or model's <c>LowPolyData</c> block out of its sibling document. A read failure
	/// is reported once and turns into the render-LOD fallback, never into a substituted mesh.
	/// </summary>
	private static LowPolyData? ReadLowPolyData(ArchiveGameDataSource source, string path, out string reason)
	{
		reason = "";
		if (!source.TryFind(path, out _))
		{
			reason = "not shipped";
			return null;
		}
		try
		{
			FileDbDocument document = FileDbDocument.Read(source.Read(path), GameProfiles.Anno1800.FileDb, path);
			return LowPolyData.Read(document, path, out reason);
		}
		catch (Exception ex) when (ex is FileDbFormatException or IOException or ArgumentException or InvalidOperationException)
		{
			reason = $"{ex.GetType().Name}: {ex.Message}";
			return null;
		}
	}

	/// <summary>
	/// Creates the cluster pass's root signatures and PSOs. A failure here disables the pass and is
	/// reported: a feature that cannot come up must never take the frame down, so this never throws.
	/// </summary>
	private void CreateClusterPipelines()
	{
		try
		{
			CreateClusterPipelinesCore();
		}
		catch (Exception ex)
		{
			_clusterPipeline?.Dispose();
			_clusterPipeline = null;
			_clusterRootSignature?.Dispose();
			_clusterRootSignature = null;
			_clusterPackerPipeline?.Dispose();
			_clusterPackerPipeline = null;
			_clusterPackerRoot?.Dispose();
			_clusterPackerRoot = null;
			Log.Omission("RO-CLUSTER-PSO", "cluster.pso",
				$"distance clusters are off: the cluster pass's pipeline state could not be created ({ex.Message.Trim()}), so every prop stays on the per-instance path; the shipped distance_cluster.fx is not compiled by this build",
				Confidence.Unknown, "distance_cluster.fx:363-375");
		}
	}

	private void CreateClusterPipelinesCore()
	{
		string source = ShaderSources.Load("DistanceCluster.hlsl");
		byte[] vs = CompileShader(DxcShaderStage.Vertex, "VSCluster", source, "DistanceCluster.hlsl");
		byte[] ps = CompileShader(DxcShaderStage.Pixel, "PSCluster", source, "DistanceCluster.hlsl");
		_clusterRootSignature = _device.CreateRootSignature(new RootSignatureDescription1(
			RootSignatureFlags.AllowInputAssemblerInputLayout,
			[
				// b0: the cluster frame block: viewProjection, lightDirection, ambientShare, diffuseShare,
				// copied from the prop pass's block so a cluster is lit by the same terms. 28 dwords keeps
				// the root signature inside D3D12's 64-dword limit (56 + 8 + 2 + 1 + 1 would be 68).
				new RootParameter1(new RootConstants(0, 0, ClusterFrameDwords), ShaderVisibility.All),
				// b1: cbDistanceCluster (distance_cluster.fx:29-34).
				new RootParameter1(new RootConstants(1, 0, 8), ShaderVisibility.All),
				// b2: the prop pass's shadow block, which carries cbScattering and cCamPosition.
				new RootParameter1(RootParameterType.ConstantBufferView, new RootDescriptor1(2, 0), ShaderVisibility.All),
				// t0: cClusterMaterialBuffer.
				new RootParameter1(new RootDescriptorTable1([new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 1, 0, 0, 0, DescriptorRangeFlags.None)]), ShaderVisibility.All),
				// t1..t6: cClusterDiffAlphaTex, cClusterGlossMetalTex, cClusterTintAtlasTex, shadow map,
				// the two prefiltered diffuse cubes (the prop path's ambient).
				new RootParameter1(new RootDescriptorTable1([new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 6, 1, 0, 0, DescriptorRangeFlags.None)]), ShaderVisibility.Pixel),
			],
			[
				// s1: cLinearClampSampler (constants.fxh), the sampler the shipped PS uses.
				new StaticSamplerDescription(1, Filter.MinMagMipLinear, TextureAddressMode.Clamp, TextureAddressMode.Clamp, TextureAddressMode.Clamp, 0f, 1, ComparisonFunction.None, StaticBorderColor.OpaqueBlack, 0f, float.MaxValue, ShaderVisibility.Pixel, 0),
				// s3: cLinearClampCmpSampler (constants.fxh:362), the shadow comparison sampler.
				new StaticSamplerDescription(3, Filter.ComparisonMinMagMipLinear, TextureAddressMode.Clamp, TextureAddressMode.Clamp, TextureAddressMode.Clamp, 0f, 1, ComparisonFunction.LessEqual, StaticBorderColor.OpaqueWhite, 0f, float.MaxValue, ShaderVisibility.Pixel, 0),
			]));
		if (_clusterRootSignature == null)
		{
			throw new InvalidOperationException("CreateRootSignature returned null (the description was rejected: the root signature's 32-bit-value cost must stay at or below 64)");
		}
		InputElementDescription[] elements =
		[
			// DClusterVertex: 8 bytes, the two packed dwords (distance_cluster.fx:132-136).
			new InputElementDescription("POSITION", 0, Format.R32_UInt, 0, 0),
			new InputElementDescription("TEXCOORD", 0, Format.R32_UInt, 4, 0),
		];
		_clusterPipeline = _device.CreateGraphicsPipelineState(new GraphicsPipelineStateDescription
		{
			RootSignature = _clusterRootSignature,
			VertexShader = vs,
			PixelShader = ps,
			BlendState = BlendDescription.Opaque,
			RasterizerState = RasterizerDescription.CullNone,
			DepthStencilState = DepthStencilDescription.Default,
			InputLayout = new InputLayoutDescription(elements),
			PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
			RenderTargetFormats = [Format.R16G16B16A16_Float],
			DepthStencilFormat = FrameDepthFormat,
			SampleDescription = new SampleDescription((uint)Math.Max(1, _msaaSamples), 0),
			SampleMask = uint.MaxValue,
		});

		string packer = ShaderSources.Load("DistanceClusterAtlas.hlsl");
		byte[] cs = CompileShader(DxcShaderStage.Compute, "CSInsertAtlasTex", packer, "DistanceClusterAtlas.hlsl");
		_clusterPackerRoot = _device.CreateRootSignature(new RootSignatureDescription1(
			RootSignatureFlags.None,
			[
				new RootParameter1(RootParameterType.ConstantBufferView, new RootDescriptor1(0, 0), ShaderVisibility.All),
				new RootParameter1(new RootDescriptorTable1([new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 3, 0, 0, 0, DescriptorRangeFlags.None)]), ShaderVisibility.All),
				new RootParameter1(new RootDescriptorTable1([new DescriptorRange1(DescriptorRangeType.UnorderedAccessView, 2, 0, 0, 0, DescriptorRangeFlags.None)]), ShaderVisibility.All),
			],
			[
				new StaticSamplerDescription(0, Filter.MinMagMipLinear, TextureAddressMode.Clamp, TextureAddressMode.Clamp, TextureAddressMode.Clamp, 0f, 1, ComparisonFunction.None, StaticBorderColor.OpaqueBlack, 0f, float.MaxValue, ShaderVisibility.All, 0),
			]));
		_clusterPackerPipeline = _device.CreateComputePipelineState(new ComputePipelineStateDescription
		{
			RootSignature = _clusterPackerRoot,
			ComputeShader = cs,
		});
	}

	/// <summary>The 12-byte material elements (<c>FUN_141cd7450</c> / <c>cClusterMaterialBuffer</c>).</summary>
	private void UploadClusterMaterials()
	{
		if (_clusterMaterialCount == 0)
		{
			return;
		}
		byte[] bytes = new byte[_clusterMaterialCount * 12];
		for (int i = 0; i < _clusterMaterialData.Count; i++)
		{
			System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(i * 4, 4), _clusterMaterialData[i]);
		}
		_clusterMaterialBuffer = _device.CreateCommittedResource(
			new HeapProperties(HeapType.Upload),
			HeapFlags.None,
			ResourceDescription.Buffer((ulong)bytes.Length),
			ResourceStates.GenericRead,
			null);
		bytes.CopyTo(_clusterMaterialBuffer.Map<byte>(0, bytes.Length));
		_clusterMaterialBuffer.Unmap(0, null);
		_clusterMaterialGpu = _clusterMaterialBuffer.GPUVirtualAddress;
		Console.WriteLine(
			$"cluster  cClusterMaterialBuffer: {_clusterMaterialCount:N0} element(s) of 12 B " +
			$"(FNV-deduplicated, cap 0x{ClusterMaterialCap:X4}) over {_clusterAtlasKeys.Count:N0} atlas slot(s)");
	}

	/// <summary>
	/// The two atlases: one packer dispatch per (material, mip), the shipped pass's inputs
	/// (<c>distance_cluster_atlas_packer.fx:319-375</c>) into the engine's tile layout.
	/// </summary>
	private void BuildClusterAtlases()
	{
		if (_clusterAtlasKeys.Count == 0 || _clusterPackerRoot == null || _clusterPackerPipeline == null || _clusterMaterialBuffer == null)
		{
			return;
		}
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);

		// Draw-side heap: [0] material buffer, [1] DiffAlpha, [2] GlossMetal, [3] tint atlas,
		// [4] the shadow map, [5] and [6] the two prefiltered diffuse cubes (the prop path's ambient).
		// The count must match the root signature's SRV range (t1..t6 = 6) plus slot 0: writing a slot
		// past the heap end is an out-of-bounds descriptor write, which the debug layer reports as
		// "atlas build failed" and release mode turns into silent corruption of whatever follows.
		const int ClusterDrawSlots = 7;
		_clusterDrawHeap = _device.CreateDescriptorHeap(new DescriptorHeapDescription(
			DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, ClusterDrawSlots, DescriptorHeapFlags.ShaderVisible, 0));
		CpuDescriptorHandle drawBase = _clusterDrawHeap.GetCPUDescriptorHandleForHeapStart();
		_device.CreateSrvNoted(_clusterMaterialBuffer, new ShaderResourceViewDescription
		{
			Format = Format.Unknown,
			ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Buffer,
			Shader4ComponentMapping = 5768,
			Buffer = new BufferShaderResourceView
			{
				FirstElement = 0,
				NumElements = (uint)_clusterMaterialCount,
				StructureByteStride = 12,
				Flags = BufferShaderResourceViewFlags.None,
			},
		}, drawBase);

		_clusterSourceResources.Clear();
		foreach ((ID3D12Resource? d, ID3D12Resource? n, ID3D12Resource? m) in _clusterAtlasResources)
		{
			foreach (ID3D12Resource? resource in new[] { d, n, m })
			{
				if (resource != null && !_clusterSourceResources.Contains(resource))
				{
					_clusterSourceResources.Add(resource);
				}
			}
		}
		_clusterDiffAlpha = CreateClusterAtlas();
		_clusterGlossMetal = CreateClusterAtlas();
		WriteClusterAtlasSrv(_clusterDiffAlpha, Offset(drawBase, increment, 1));
		WriteClusterAtlasSrv(_clusterGlossMetal, Offset(drawBase, increment, 2));
		// The island tint atlas, the same texture the prop path samples at t8 (cTintAtlasTex). A run
		// without a tint atlas leaves a null view and the shader's propTintParams.w gate keeps the
		// tint at identity.
		if (_tintTexture != null)
		{
			_device.CreateSrvNoted(_tintTexture, new ShaderResourceViewDescription
			{
				Format = _tintTexture.Description.Format,
				ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
				Shader4ComponentMapping = 5768,
				Texture2D = new Texture2DShaderResourceView { MipLevels = uint.MaxValue, MostDetailedMip = 0 },
			}, Offset(drawBase, increment, 3));
		}
		else
		{
			WriteNullTexture2DSrv(Offset(drawBase, increment, 3));
		}
		// The shadow map (t4), copied from the shadow pass's own heap the way the prop heap binds it.
		if (_shadowPass != null)
		{
			_device.CopyDescriptorsSimple(1, Offset(drawBase, increment, 4), _shadowPass.SrvCpuHandle, DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		}
		else
		{
			WriteNullTexture2DSrv(Offset(drawBase, increment, 4));
		}
		// t5/t6: the prop path's prefiltered diffuse cubes (Prop.hlsl:152-153), the ambient term the
		// cluster shader samples at mip 100. A zero cube is the neutral irradiance, the same fallback
		// the prop path uses when the ambient document names no <DiffuseCubePath0/1>.
		_irradiance0 ??= PlaceholderZeroCube("irradiance-cube-0", "no <DiffuseCubePath0> cube uploaded; ambient term 0", Format.R16G16B16A16_Float, 1);
		_irradiance1 ??= PlaceholderZeroCube("irradiance-cube-1", "no <DiffuseCubePath1> cube uploaded; ambient term 0", Format.R16G16B16A16_Float, 1);
		WriteCubeSrv(drawBase, 5, _irradiance0, _irradiance0Format, _irradiance0Mips);
		WriteCubeSrv(drawBase, 6, _irradiance1, _irradiance1Format, _irradiance1Mips);

		// Packer heap: one contiguous UAV pair per mip first, then three source descriptors per slot.
		// Every descriptor is written here, before the load list is recording: a heap bound as a static
		// descriptor table must not be rewritten while the command list that references it is open
		// (d3d12:654).
		int uavBase = 0;
		int sourceBase = ClusterAtlasMips * 2;
		int packerSlots = sourceBase + (_clusterAtlasKeys.Count * 3);
		_clusterPackerHeap = _device.CreateDescriptorHeap(new DescriptorHeapDescription(
			DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, (uint)packerSlots, DescriptorHeapFlags.ShaderVisible, 0));
		CpuDescriptorHandle packerBase = _clusterPackerHeap.GetCPUDescriptorHandleForHeapStart();
		for (int mip = 0; mip < ClusterAtlasMips; mip++)
		{
			WriteClusterAtlasUav(_clusterDiffAlpha, mip, Offset(packerBase, increment, (uint)(uavBase + (mip * 2))));
			WriteClusterAtlasUav(_clusterGlossMetal, mip, Offset(packerBase, increment, (uint)(uavBase + (mip * 2) + 1)));
		}
		for (int slot = 0; slot < _clusterAtlasResources.Count; slot++)
		{
			(ID3D12Resource? diffuse, ID3D12Resource? normal, ID3D12Resource? metallic) = _clusterAtlasResources[slot];
			WriteClusterSourceResource(diffuse, Offset(packerBase, increment, (uint)(sourceBase + (slot * 3))));
			WriteClusterSourceResource(normal, Offset(packerBase, increment, (uint)(sourceBase + (slot * 3) + 1)));
			WriteClusterSourceResource(metallic, Offset(packerBase, increment, (uint)(sourceBase + (slot * 3) + 2)));
		}

		// One constant block per (slot, mip) dispatch.
		int dispatches = _clusterAtlasKeys.Count * ClusterAtlasMips;
		byte[] constants = new byte[dispatches * ClusterPackerBlockBytes];
		for (int slot = 0; slot < _clusterAtlasKeys.Count; slot++)
		{
			(int diffuse, int normal, int metallic) = _clusterAtlasKeys[slot];
			uint flags = 0;
			if (diffuse < 0)
			{
				flags |= 0x1 | 0x2; // APS_USE_SOLID_DIFFUSE | APS_USE_SOLID_ALPHA
			}
			if (normal < 0)
			{
				flags |= 0x4; // APS_USE_SOLID_GLOSS
			}
			if (metallic < 0)
			{
				flags |= 0x8; // APS_USE_SOLID_METAL
			}
			for (int mip = 0; mip < ClusterAtlasMips; mip++)
			{
				uint t = (uint)(32 >> mip);
				int at = ((slot * ClusterAtlasMips) + mip) * ClusterPackerBlockBytes;
				WriteSingle(constants, at + 0, 0f);   // cMinUV
				WriteSingle(constants, at + 4, 0f);
				WriteSingle(constants, at + 8, 1f);   // cMaxUV
				WriteSingle(constants, at + 12, 1f);
				WriteUInt(constants, at + 16, t);     // cMipSize
				WriteUInt(constants, at + 20, t);
				WriteUInt(constants, at + 24, (uint)(slot & 63) * t); // cTileOrigin
				WriteUInt(constants, at + 28, (uint)(slot >> 6) * t);
				WriteUInt(constants, at + 32, flags); // cFlags
			}
		}
		_clusterPackerConstants = _device.CreateCommittedResource(
			new HeapProperties(HeapType.Upload),
			HeapFlags.None,
			ResourceDescription.Buffer((ulong)constants.Length),
			ResourceStates.GenericRead,
			null);
		constants.CopyTo(_clusterPackerConstants.Map<byte>(0, constants.Length));
		_clusterPackerConstants.Unmap(0, null);

		using (Log.Time("init.distanceclusters.atlas"))
		{
			SubmitCopy(list =>
			{
				ID3D12DescriptorHeap[] heaps = [_clusterPackerHeap];
				list.SetDescriptorHeaps(heaps);
				list.SetComputeRootSignature(_clusterPackerRoot);
				list.SetPipelineState(_clusterPackerPipeline);
				GpuDescriptorHandle gpuStart = _clusterPackerHeap.GetGPUDescriptorHandleForHeapStart();
				// The packer samples the prop textures from a compute stage: they are uploaded as
				// PIXEL_SHADER_RESOURCE, and ALL_SHADER_RESOURCE is the state that covers both stages
				// (the prop pass keeps sampling them as a pixel resource).
				foreach (ID3D12Resource resource in _clusterSourceResources)
				{
					list.ResourceBarrierTransition(resource, ResourceStates.PixelShaderResource, ResourceStates.AllShaderResource);
				}
				for (int slot = 0; slot < _clusterAtlasKeys.Count; slot++)
				{
					for (int mip = 0; mip < ClusterAtlasMips; mip++)
					{
						int at = ((slot * ClusterAtlasMips) + mip) * ClusterPackerBlockBytes;
						list.SetComputeRootConstantBufferView(0, _clusterPackerConstants.GPUVirtualAddress + (ulong)at);
						list.SetComputeRootDescriptorTable(1, Offset(gpuStart, increment, (uint)(sourceBase + (slot * 3))));
						list.SetComputeRootDescriptorTable(2, Offset(gpuStart, increment, (uint)(uavBase + (mip * 2))));
						uint t = (uint)(32 >> mip);
						list.Dispatch((t + 7) / 8, (t + 7) / 8, 1);
					}
				}
			});
		}
		// The packer wrote through UAVs; the draw samples both atlases, and table 0 is visible to All,
		// so the state must cover the non-pixel stage too.
		SubmitCopy(list =>
		{
			list.ResourceBarrierTransition(_clusterDiffAlpha, ResourceStates.UnorderedAccess, ResourceStates.AllShaderResource);
			list.ResourceBarrierTransition(_clusterGlossMetal, ResourceStates.UnorderedAccess, ResourceStates.AllShaderResource);
		});
		Console.WriteLine(
			$"cluster  atlas {ClusterAtlasSize}x{ClusterAtlasSize} x2 RGBA8, {ClusterAtlasMips} mip(s), " +
			$"{_clusterAtlasKeys.Count:N0} tile(s) packed by the ported csInsertAtlasTex (tile = 32 >> mip, column slot & 63, row slot >> 6)");
	}

	private ID3D12Resource CreateClusterAtlas()
	{
		ResourceDescription description = ResourceDescription.Texture2D(
			Format.R8G8B8A8_UNorm,
			ClusterAtlasSize,
			ClusterAtlasSize,
			1,
			(ushort)ClusterAtlasMips,
			1,
			0,
			ResourceFlags.AllowUnorderedAccess);
		// Created in UNORDERED_ACCESS for the packer and left there until the last dispatch has been
		// recorded; BuildClusterAtlases transitions both atlases afterwards (a texture cannot be a
		// UAV and an SRV at once, and the draw's SRV tables need ALL_SHADER_RESOURCE because table 0
		// is visible to the vertex stage).
		return _device.CreateCommittedResource(
			new HeapProperties(HeapType.Default),
			HeapFlags.None,
			description,
			ResourceStates.UnorderedAccess,
			null);
	}

	private void WriteClusterAtlasSrv(ID3D12Resource texture, CpuDescriptorHandle handle)
	{
		_device.CreateSrvNoted(texture, new ShaderResourceViewDescription
		{
			Format = Format.R8G8B8A8_UNorm,
			ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
			Shader4ComponentMapping = 5768,
			Texture2D = new Texture2DShaderResourceView { MipLevels = ClusterAtlasMips, MostDetailedMip = 0 },
		}, handle);
	}

	private void WriteClusterAtlasUav(ID3D12Resource texture, int mip, CpuDescriptorHandle handle)
	{
		_device.CreateUnorderedAccessView(texture, null, new UnorderedAccessViewDescription
		{
			Format = Format.R8G8B8A8_UNorm,
			ViewDimension = UnorderedAccessViewDimension.Texture2D,
			Texture2D = new Texture2DUnorderedAccessView { MipSlice = (uint)mip, PlaneSlice = 0 },
		}, handle);
	}

	/// <summary>
	/// The packer's source view: the prop texture itself, in its shipped format. A null texture (the
	/// material has none) gets a null view and the packer's APS_USE_SOLID_* flag.
	/// </summary>
	private void WriteClusterSourceResource(ID3D12Resource? texture, CpuDescriptorHandle handle)
	{
		if (texture == null)
		{
			WriteNullTexture2DSrv(handle);
			return;
		}
		_device.CreateSrvNoted(texture, new ShaderResourceViewDescription
		{
			Format = texture.Description.Format,
			ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
			Shader4ComponentMapping = 5768,
			Texture2D = new Texture2DShaderResourceView { MipLevels = uint.MaxValue, MostDetailedMip = 0 },
		}, handle);
	}

	/// <summary>
	/// The per-frame cluster stream: prewarm on the first frame, then one walk (decide, nearest-first
	/// builds under the budget, FIFO eviction). Fills <see cref="_clusterDrawList"/>.
	/// </summary>
	private void PrepareDistanceClusters()
	{
		_clusterDrawList.Clear();
		_clusterDrawnInstances = 0;
		_clusterDraws = 0;
		if (!_clusterInitialised || _clusterStreaming == null || _propScene == null)
		{
			return;
		}
		Vector3 camera = _camera.Position;
		ClusterStreaming stream = _clusterStreaming;
		Func<int, ClusterSource?> sourceOf = index =>
			index >= 0 && index < _clusterSources.Length ? _clusterSources[index] : null;
		if (!_clusterPrewarmed)
		{
			// The engine spreads these over 20-per-walk frames. A still frame needs them now, so the
			// same walk runs until it has nothing left to build (same order, same cap per walk).
			int walks = stream.Prewarm(camera, _propScene.Instances, sourceOf, 1f, 200, entry => UploadCluster(entry.Mesh));
			_clusterPrewarmed = true;
			Console.WriteLine(
				$"cluster  prewarm: {walks} walk(s), {stream.Built:N0} cluster(s), {stream.ResidentBytes / 1024.0:0.#} KiB resident " +
				$"of {_clusterSettings.BudgetBytes / (1024.0 * 1024.0):0.#} MiB (<= {ClusterSettings.BuildsPerWalk} builds per walk, nearest first)");
		}
		else
		{
			stream.Walk(camera, _propScene.Instances, sourceOf, 1f, entry => UploadCluster(entry.Mesh));
		}
		foreach (ClusterStreaming.Resident entry in stream.ResidentClusters)
		{
			float d2 = ClusterStreaming.DistanceSquared(camera, entry.Node.Centre);
			if (d2 < _clusterSettings.StartSquared || d2 > _clusterSettings.ViewSquared)
			{
				continue;
			}
			float alpha = stream.ClusterAlpha(entry.Node.Level, d2, 1f);
			if (alpha <= 0.001f)
			{
				continue;
			}
			_clusterDrawList.Add((entry.Mesh, alpha));
		}
	}

	/// <summary>Uploads a built cluster's two buffers (the engine's <c>"DistanceClusterVB/IB"</c>).</summary>
	private void UploadCluster(ClusterMesh mesh)
	{
		if (_clusterGpu.ContainsKey(mesh))
		{
			return;
		}
		byte[] vertexBytes = new byte[mesh.Packed.Length * 4];
		Buffer.BlockCopy(mesh.Packed, 0, vertexBytes, 0, vertexBytes.Length);
		byte[] indexBytes = new byte[mesh.Indices.Length * 2];
		Buffer.BlockCopy(mesh.Indices, 0, indexBytes, 0, indexBytes.Length);
		_clusterGpu[mesh] = (UploadClusterBuffer(vertexBytes), UploadClusterBuffer(indexBytes));
	}

	private ID3D12Resource UploadClusterBuffer(byte[] bytes)
	{
		ID3D12Resource buffer = _device.CreateCommittedResource(
			new HeapProperties(HeapType.Upload),
			HeapFlags.None,
			ResourceDescription.Buffer((ulong)Math.Max(4, bytes.Length)),
			ResourceStates.GenericRead,
			null);
		bytes.CopyTo(buffer.Map<byte>(0, bytes.Length));
		buffer.Unmap(0, null);
		return buffer;
	}

	/// <summary>True when the instance's node has a resident cluster and the instance is past its fade-in end.</summary>
	private bool ClusterReplacesInstance(int instanceIndex, float distanceSquared) =>
		_clusterInitialised && _clusterStreaming != null && _clusterStreaming.Replaced(instanceIndex, distanceSquared, 1f);

	/// <summary>Draws every resident cluster in the band. Opaque geometry, after the per-instance props.</summary>
	private void DrawDistanceClusters(float[] constants, bool decalPass)
	{
		if (decalPass || !_clusterInitialised || _clusterDrawList.Count == 0 || _clusterDrawHeap == null)
		{
			return;
		}
		using (FrameStats.Stage("pass.opaque.clusters"))
		{
			float[] frameConstants = BuildClusterFrameConstants(constants, _irradianceLerp);
			Span<float> clusterConstants = stackalloc float[8];
			_commandList.SetGraphicsRootSignature(_clusterRootSignature);
			_commandList.SetPipelineState(_clusterPipeline);
			_commandList.SetDescriptorHeaps(_clusterDrawHeap);
			_commandList.SetGraphicsRoot32BitConstants(0, frameConstants, 0);
			_commandList.SetGraphicsRootConstantBufferView(2, _props.ShadowConstantsGpu);
			GpuDescriptorHandle heap = _clusterDrawHeap.GetGPUDescriptorHandleForHeapStart();
			uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
			_commandList.SetGraphicsRootDescriptorTable(3, heap);
			_commandList.SetGraphicsRootDescriptorTable(4, Offset(heap, increment, 1));
			_commandList.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
			foreach ((ClusterMesh mesh, float alpha) in _clusterDrawList)
			{
				if (!_clusterGpu.TryGetValue(mesh, out (ID3D12Resource Vb, ID3D12Resource Ib) gpu))
				{
					continue;
				}
				clusterConstants[0] = mesh.Centre.X;
				clusterConstants[1] = mesh.Centre.Y;
				clusterConstants[2] = mesh.Centre.Z;
				clusterConstants[3] = alpha;
				clusterConstants[4] = mesh.Scale.X;
				clusterConstants[5] = mesh.Scale.Y;
				clusterConstants[6] = mesh.Scale.Z;
				clusterConstants[7] = 0f;
				_commandList.SetGraphicsRoot32BitConstants(1, clusterConstants, 0);
				_commandList.IASetVertexBuffers(0, new VertexBufferView(gpu.Vb.GPUVirtualAddress, (uint)(mesh.VertexCount * 8), 8));
				_commandList.IASetIndexBuffer(gpu.Ib.GPUVirtualAddress, (uint)(mesh.IndexCount * 2), Format.R16_UInt);
				_commandList.DrawIndexedInstanced((uint)mesh.IndexCount, 1, 0, 0, 0);
				_clusterDrawnInstances += mesh.InstanceCount;
				_clusterDraws++;
			}
		}
	}

	/// <summary>
	/// The cluster frame block (b0): viewProjection, lightDirection, ambientShare, diffuseShare, taken
	/// from the prop pass's own block at the same dword offsets, so the cluster's lighting terms are
	/// exactly the ones the props beside it are drawn with.
	/// </summary>
	private static float[] BuildClusterFrameConstants(float[] prop, float irradianceLerp)
	{
		float[] frame = new float[ClusterFrameDwords];
		Array.Copy(prop, PropConstantLayout.ViewProjection, frame, 0, 16);
		Array.Copy(prop, PropConstantLayout.LightDirection, frame, 16, 4);
		Array.Copy(prop, PropConstantLayout.AmbientShare, frame, 20, 4);
		Array.Copy(prop, PropConstantLayout.DiffuseShare, frame, 24, 4);
		// ambientShare.w: the prefiltered-diffuse-cube lerp factor (cPrefilteredCubeMapLerpFac). The
		// prop block keeps it in its own per-frame dword (data[75]); the cluster block has no spare
		// dword and ambientShare.w is otherwise unused there, so it travels in that lane.
		frame[23] = irradianceLerp;
		return frame;
	}

	/// <summary>Records the band an instance falls in (the population census).</summary>
	private void NotePropBand(Vector3 position, Vector3 camera)
	{
		switch (BandOf(position, camera))
		{
			case 0: _bandInside++; break;
			case 1: _bandMiddle++; break;
			default: _bandBeyond++; break;
		}
	}

	/// <summary>Records that an instance in this band reached a draw.</summary>
	private void NotePropDrawn(Vector3 position, Vector3 camera)
	{
		switch (BandOf(position, camera))
		{
			case 0: _bandDrawnInside++; break;
			case 1: _bandDrawnMiddle++; break;
			default: _bandDrawnBeyond++; break;
		}
	}

	private int BandOf(Vector3 position, Vector3 camera)
	{
		float distance = MathF.Sqrt(ClusterStreaming.DistanceSquared(camera, position));
		return distance < _clusterSettings.StartDistance ? 0 : distance <= _clusterSettings.ViewDistance ? 1 : 2;
	}

	/// <summary>The per-band draw census, printed once per run.</summary>
	private void ReportClusterBands(int individualDrawn, int individualCalls)
	{
		if (_clusterBandsReported || _propScene == null || !_clusterInitialised)
		{
			return;
		}
		_clusterBandsReported = true;
		Console.WriteLine(
			$"cluster  bands (ClusterStartDistance {_clusterSettings.StartDistance:0.#} m, ClusterViewDistance {_clusterSettings.ViewDistance:0.#} m): " +
			$"inside {_bandDrawnInside:N0}/{_bandInside:N0} instance(s) drawn, band {_bandDrawnMiddle:N0}/{_bandMiddle:N0}, " +
			$"beyond {_bandDrawnBeyond:N0}/{_bandBeyond:N0}");
		Console.WriteLine(
			$"cluster  split: {individualDrawn:N0} instance(s) on the per-instance path ({individualCalls:N0} draw call(s)), " +
			$"{_clusterDrawList.Count:N0} cluster(s) drawn covering {_clusterDrawnInstances:N0} instance(s), " +
			$"{(_clusterStreaming?.ResidentBytes ?? 0) / 1024.0:0.#} KiB resident of {_clusterSettings.BudgetBytes / (1024.0 * 1024.0):0.#} MiB");
	}

	private static CpuDescriptorHandle Offset(CpuDescriptorHandle handle, uint increment, uint index)
	{
		handle.Ptr = UIntPtr.Add(handle.Ptr, (int)(increment * index));
		return handle;
	}

	private static GpuDescriptorHandle Offset(GpuDescriptorHandle handle, uint increment, uint index)
	{
		handle.Ptr += (ulong)(increment * index);
		return handle;
	}

	private static void WriteUInt(byte[] target, int at, uint value) =>
		System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(target.AsSpan(at, 4), value);

	private static void WriteSingle(byte[] target, int at, float value) =>
		System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(target.AsSpan(at, 4), value);
}
