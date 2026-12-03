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

	/// <summary><c>FUN_141e725d0</c>: mips of 32 / 16 / 8 / 4 texels per tile.</summary>
	private const int ClusterAtlasMips = 4;

	/// <summary><c>FUN_141e71830</c>: at most 0x1000 atlas slots.</summary>
	private const int ClusterAtlasSlots = 0x1000;

	/// <summary><c>FUN_141cd7450</c>: the material buffer is capped at 0x4000 elements.</summary>
	private const int ClusterMaterialCap = 0x4000;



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
	private ID3D12DescriptorHeap? _clusterDrawHeap;
	private ID3D12DescriptorHeap? _clusterPackerHeap;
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
			_clusterInitialised = _clusterDraw != null && _clusterDrawHeap != null && _clusterMaterialBuffer != null;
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
		DescriptorTable.Advance(ref handle, increment, (uint)index);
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
