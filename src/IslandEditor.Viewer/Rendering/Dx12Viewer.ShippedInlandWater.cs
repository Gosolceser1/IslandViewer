using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Passes;
using Vortice.Direct3D12;
using Vortice.DXGI;

using IslandEditor.Core.Logging;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>
/// Anno 1800's inland water (rivers, lakes) drawn the way the engine draws it, with the game's own compiled
/// shaders - not the viewer's ported river shading. It is the default; <c>ISLAND_SHIPPED_INLAND=0</c> selects the port.
///
/// <para><b>Mesh</b> (<c>FUN_141e3e3e0</c>, anno-editor-trunk docs/anno1800/WATER.md section 1-4): a river (descriptor
/// type 1) is the strip <c>FUN_141e3fff0</c> builds - two 48-byte <c>InlandWaterVertex</c> per stored path point, no
/// Bezier evaluation (<see cref="InlandWaterStrip117"/>, Anno 1800 tangent rule); a lake is the stored polygon
/// ear-clipped by <c>FUN_141e3f440</c> (<see cref="RiverMesh.EarClip"/>) with the constant N/T/B bytes. The vertex
/// layout is the engine's <c>P3f_T4b_T4b_T4b_T2f_T3f_T1u</c> (registry <c>0x145f24580</c>; capture frame 100367
/// event 19268 binds exactly these formats at offsets 0/12/16/20/24/32/44, stride 48).</para>
///
/// <para><b>Flow map</b> (<c>FUN_141e41340</c>/<c>FUN_141e41870</c>): one RGBA8 texture per cluster of rivers whose
/// width squares around each point overlap, 1 texel per world unit over floor(min)..ceil(max); cleared to 0, every
/// river strip of the cluster drawn in <c>RenderOrder</c> order with the shipped <c>vsClusterFlow</c>/<c>psClusterFlow</c>
/// (<c>water_cluster_flow.fx</c> technique ClusterFlow, its own dual-source state block), then one shipped
/// <c>csExpandFlow</c> into InlandWater_TempFlowTex, then <c>csDilateFlow</c> back into the cluster texture (sub_141e41340). Built on the GPU, once.</para>
///
/// <para><b>Surface</b> (<c>water_inland_water.fx</c>): rivers draw technique RiverDefault - pass 0
/// <c>vsRiverClearDepth</c> (depth reset where the ocean set the water stencil bit), pass 1 <c>vsRiver</c>/<c>psRiver</c>;
/// lakes draw LakeDefault. Every state comes from the compiled state blocks (stencil included,
/// <see cref="ShippedPipelines.ApplyStates"/>), every binding is resolved by the name the compiled shader reflects;
/// a name with no source is bound as a null view and printed.</para>
/// </summary>
public sealed partial class Dx12Viewer
{
	/// <summary>On by default (2026-11-25); <c>ISLAND_SHIPPED_INLAND=0</c> selects the viewer's ported river shading for an A/B.</summary>
	private static bool ShippedInlandRequested => ViewerSwitches.ShippedInland;

	/// <summary>One shipped technique pass: its root signature, pipeline, stencil reference and reflected names.</summary>
	private sealed class InlandPass
	{
		public required ID3D12RootSignature Root { get; init; }
		public required ID3D12PipelineState Pipeline { get; init; }
		public required FxoTechnique Technique { get; init; }
		public required uint StencilRef { get; init; }
		/// <summary>(stage, kind, space, register) -> the name the compiled shader gives that binding.</summary>
		public required Dictionary<(char Stage, string Kind, uint Space, uint Register), string> Names { get; init; }
		/// <summary>Root parameter index -> first heap slot of that table, per (frame, cluster).</summary>
		public Dictionary<(int Frame, int Cluster, int Parameter), int> Tables { get; } = [];
		/// <summary>Table sets per frame when they are not the flow clusters (the water-effects ping-pong parity).</summary>
		public int? TableSets { get; init; }
	}

	private sealed class InlandObject
	{
		public required string Label { get; init; }
		public required bool Lake { get; init; }
		public required int Order { get; init; }
		public required int FirstVertex { get; init; }
		public required int VertexCount { get; init; }
		public int FirstIndex { get; init; }
		public int IndexCount { get; init; }
		public required Vector3 Color { get; init; }
		public required uint Flags { get; init; }
		public required float Turbidity { get; init; }
		public int Cluster { get; set; } = -1;
		public required Vector2 BoundsMin { get; init; }
		public required Vector2 BoundsMax { get; init; }
		public required IReadOnlyList<WaterKnot> Points { get; init; }
	}

	private sealed class InlandCluster
	{
		public required Vector2 Origin { get; init; }
		public required int Width { get; init; }
		public required int Height { get; init; }
		public required ID3D12Resource Raster { get; init; }
		public required ID3D12Resource Flow { get; init; }

		/// <summary>"InlandWater_TempFlowTex": csExpandFlow's destination and csDilateFlow's source (sub_141e41340).</summary>
		public required ID3D12Resource Temp { get; init; }
	}

	private InlandPass? _inlandClearDepth;
	private InlandPass? _inlandRiver;
	private InlandPass? _inlandLake;
	private InlandPass? _inlandFlowRaster;
	/// <summary>One water_cluster_flow compute technique: its root, pipeline, technique and reflected names.</summary>
	private sealed record FlowCompute(string Name, ID3D12RootSignature Root, ID3D12PipelineState Pipeline, FxoTechnique Technique, Dictionary<(char, string, uint, uint), string> Names);

	private FlowCompute? _inlandExpand;
	private FlowCompute? _inlandDilate;
	private ID3D12DescriptorHeap? _inlandHeap;
	private ID3D12DescriptorHeap? _inlandRtvHeap;
	private ID3D12Resource? _inlandVertices;
	private ID3D12Resource? _inlandIndices;
	private ID3D12Resource? _inlandObjectConstants;
	private ID3D12Resource? _inlandWaterBlocks;
	private ID3D12Resource? _inlandClusterConstants;
	private ID3D12Resource? _inlandNoiseTex;
	private ID3D12Resource? _inlandDuckweed;
	private ID3D12Resource? _inlandDuckweedNorm;
	private readonly List<InlandObject> _inlandObjects = [];
	private readonly List<InlandCluster> _inlandClusters = [];
	private Dictionary<string, DxbcShader.ConstantBuffer>? _inlandBuffers;
	private bool _inlandFlowBuilt;
	private bool _inlandGlobalsWritten;
	private int _inlandSlotCursor;
	private double _inlandLogTime = -10.0;

	private const int InlandVertexStride = InlandWaterVertex117.Size;
	private int _inlandTableStart;
	private bool _inlandTablesStale;

	/// <summary>Every pass's tables, from the table region's start (a resize re-creates the depth/colour copies).</summary>
	private void AllocateAllInlandTables()
	{
		_inlandSlotCursor = _inlandTableStart;
		_skyMipTables.Clear(); // re-created after the inland tables by the next sky cube render
		_ssrCopyTable = -1; // re-created after the inland tables by the next SSR copy
		foreach (InlandPass? pass in new[] { _inlandClearDepth, _inlandRiver, _inlandLake, _inlandFlowRaster, _skyCubePass, _skyCubeGreyPass, _skyBoxPass, _ssrStrip, _ssrList, _ssrBlurX, _ssrBlurY }.Where(pass => true).Concat(WaterEffectsPasses()))
		{
			if (pass != null)
			{
				pass.Tables.Clear();
				AllocateInlandTables(pass);
			}
		}
	}
	private const int InlandObjectBlockBytes = 256;
	private const int InlandWaterBlockBytes = 512; // cbOceanFFT at +0, cbWater at +256, per frame
	private const int InlandHeapSlots = 8192;

	private bool ShippedInlandActive => (_inlandRiver != null || _inlandLake != null) && _inlandObjects.Count > 0;

	/// <summary>Builds everything once the water pass and the island's water splines exist.</summary>
	/// <summary>
	/// An island without rivers or lakes still needs the engine's sky cube (skyCubeMap, sub_141eae440): the ocean samples
	/// it everywhere. The cube pass binds through the inland heap, so the heap, the per-frame blocks and the cube are created
	/// without any river/lake mesh.
	/// </summary>
	private void CreateSkyCubeOnlyHeap(ArchiveGameDataSource source)
	{
		Dictionary<string, DxbcShader.ConstantBuffer> skyBuffers = new(StringComparer.Ordinal);
		_inlandHeap = DescriptorHeapFactory.Create(_device, DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, InlandHeapSlots, DescriptorHeapFlags.ShaderVisible);
		_inlandSlotCursor = ShippedGlobalSlots * FrameCount;
		_inlandObjectConstants = CreateUploadBuffer((ulong)InlandObjectBlockBytes);
		_inlandWaterBlocks = CreateUploadBuffer((ulong)(InlandWaterBlockBytes * FrameCount));
		_inlandClusterConstants = CreateUploadBuffer((ulong)InlandObjectBlockBytes);
		CreateShippedSkyCube(source, skyBuffers);
		_inlandBuffers = skyBuffers;
		EnsureShippedFrameResources(skyBuffers);
		_inlandTableStart = _inlandSlotCursor;
		_inlandTablesStale = true;
	}

	private void CreateShippedInlandWater(TerrainMesh terrain)
	{
		if (!ShippedInlandRequested)
		{
			return;
		}
		// The session's own archive (ViewerSession sets it for every run), not the one the props path opens: with
		// --no-props that one is never created and the inland pass would stand down without a word.
		if ((ShippedArchive ?? _shippedSource) is not { } source || _water == null)
		{
			Log.NotFound("NF-WATER-INLAND", "water.inland.source", $"shipped inland: not created - {(_water == null ? "this session has no water pass" : "no archive data source")}; rivers and lakes fall back to the viewer's ported shading");
			return;
		}
		using IDisposable timer = Log.Time("shipped.inland.create");
		if (terrain.WaterSplines is not { Count: > 0 } splines)
		{
			Console.WriteLine("shipped  inland: the island declares no water spline; nothing to draw - the heap and the sky cube are still created for the ocean");
			CreateSkyCubeOnlyHeap(source);
			return;
		}
		(FxoDocument Document, FxoEffectFile Effect, string Path)? inland = LoadSingleVariant(source, EngineShaderPath(0x1451fd990, "InlandEffectPath"));
		(FxoDocument Document, FxoEffectFile Effect, string Path)? cluster = LoadSingleVariant(source, EngineShaderPath(0x14520abf0, "ClusterFlowEffectPath"));
		if (inland == null || cluster == null)
		{
			return;
		}
		_inspectInlandFxo = (inland.Value.Path, cluster.Value.Path); // read-only, for the water inspector
		BuildInlandObjects(splines);
		if (_inlandObjects.Count == 0)
		{
			// No river or lake to draw, but the engine's sky cube (skyCubeMap, sub_141eae440) does not depend on
			// rivers: the ocean samples it on every island. The cube pass binds through this heap, so the heap, the
			// frame constants and the cube are still created; only the river/lake meshes are skipped.
			Console.WriteLine("shipped  inland: no River/Lake object of this island builds a mesh; nothing to draw - the heap and the sky cube are still created for the ocean");
			CreateSkyCubeOnlyHeap(source);
			return;
		}
		Dictionary<string, DxbcShader.ConstantBuffer> buffers = new(StringComparer.Ordinal);
		Format[] targets = [Format.R16G16B16A16_Float];
		// The river technique, the flow raster and the dilate exist for rivers only: the engine's flow pass draws
		// descriptor type 1 alone (FUN_141e41870) and psLake reads no flow map, so a lake-only island
		// (moderate_s_05, moderate_s_11) builds none of them - and binds no flow texture it would never read.
		bool rivers = _inlandObjects.Any(item => !item.Lake);
		if (rivers)
		{
			_inlandClearDepth = CreateInlandPass(inland.Value.Document, inland.Value.Effect, "RiverDefault", 0, targets, FrameDepthFormat, _msaaSamples, buffers);
			_inlandRiver = CreateInlandPass(inland.Value.Document, inland.Value.Effect, "RiverDefault", 1, targets, FrameDepthFormat, _msaaSamples, buffers);
		}
		if (_inlandObjects.Any(item => item.Lake))
		{
			// LakeDefault and SwampDefault are the same technique: one pass vsLake/psLake, state block sbInlandWater,
			// TriList, InlandWaterVertex (water_inland_water.fx:1391-1418 vs :1458-1485), and all 96 compiled variants
			// give both the same pass, shaders, block and root (SequenceCore --fxo-family). Which LakeType selects
			// which is therefore image-neutral.
			_inlandLake = CreateInlandPass(inland.Value.Document, inland.Value.Effect, "LakeDefault", 0, targets, FrameDepthFormat, _msaaSamples, buffers);
			Log.Info("water.inland.laketype", "shipped inland: lakes drawn with technique LakeDefault; SwampDefault is identical (one pass vsLake/psLake, sbInlandWater, TriList, InlandWaterVertex; water_inland_water.fx:1391-1418 vs :1458-1485; 96/96 compiled variants agree), so the LakeType -> technique choice changes no pixel");
		}
		if (rivers)
		{
			_inlandFlowRaster = CreateInlandPass(cluster.Value.Document, cluster.Value.Effect, "ClusterFlow", 0, [Format.R8G8B8A8_UNorm], Format.Unknown, 1, buffers);
			// sub_141e41340 runs technique 1 (ExpandFlow, `lea r8d,[r15+1]` 0x141e4165e) then technique 2 (Dilate, 0x141e416f6).
			_inlandExpand = CreateFlowCompute(cluster.Value.Document, cluster.Value.Effect, "ExpandFlow");
			_inlandDilate = CreateFlowCompute(cluster.Value.Document, cluster.Value.Effect, "Dilate");
		}
		CreateShippedInlandSsr(inland.Value, source, buffers);
		CreateShippedWaterEffects(source, buffers);
		_inlandBuffers = buffers;
		EnsureShippedFrameResources(buffers);
		string maxSpeed = cluster.Value.Document.GlobalDefines.Concat(cluster.Value.Document.LocalDefines).FirstOrDefault(define => define.StartsWith("MAX_RIVER_FLOW_SPEED=", StringComparison.Ordinal)) ?? "MAX_RIVER_FLOW_SPEED NOT FOUND in the variant's defines";
		Console.WriteLine($"shipped  inland: {Path.GetFileName(inland.Value.Path)} + {Path.GetFileName(cluster.Value.Path)} ({maxSpeed}, set by FUN_141e76f30 from 0x145207e0c)");

		UploadInlandMesh();
		ReportEngineStripAgainstGround(terrain, _inlandObjects);
		BuildInlandClusters();
		UploadInlandTextures();
		_inlandHeap = DescriptorHeapFactory.Create(_device, DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, InlandHeapSlots, DescriptorHeapFlags.ShaderVisible);
		_inlandSlotCursor = ShippedGlobalSlots * FrameCount;
		_inlandObjectConstants = CreateUploadBuffer((ulong)(InlandObjectBlockBytes * _inlandObjects.Count));
		WriteInlandObjectConstants();
		_inlandWaterBlocks = CreateUploadBuffer((ulong)(InlandWaterBlockBytes * FrameCount));
		_inlandClusterConstants = CreateUploadBuffer((ulong)(InlandObjectBlockBytes * Math.Max(1, _inlandClusters.Count)));
		WriteClusterConstants();
		CreateShippedSkyCube(source, buffers);
		_inlandTableStart = _inlandSlotCursor;
		// The tables are written at the first draw: the sky pass loads the preset's cloud/night boxes after this
		// point of the device init, and a table written now would hold null views for them.
		_inlandTablesStale = true;
		int lakes = _inlandObjects.Count(item => item.Lake);
		Console.WriteLine($"shipped  inland: {_inlandObjects.Count - lakes} river strip(s), {lakes} lake(s), {_inlandClusters.Count} flow cluster(s) " +
			$"({string.Join(", ", _inlandClusters.Select(c => $"{c.Width}x{c.Height} at ({c.Origin.X:0}, {c.Origin.Y:0})"))}); vertex layout P3f_T4b_T4b_T4b_T2f_T3f_T1u, stride {InlandVertexStride}");
		ReportInlandDepths(terrain);
	}

	/// <summary>
	/// psRiver's turbidity mix is pow(saturate((sceneDepth - waterDistance) / (cWaterViewDepth * (1 - 0.8 * waterInfos.r))), 3)
	/// (water_inland_water.fx): a water column deeper than that range shows only the water colour. Prints, per river, the
	/// column at its shipped knots (knot y - CoarseHeightMap height) and the WaterInfos .r brush there, so an opaque river can
	/// be traced to its data.
	/// </summary>
	private void ReportInlandDepths(TerrainMesh terrain)
	{
		if (terrain.CoarseHeights is not { } heights || terrain.CoarseWidth <= 0)
		{
			Console.WriteLine("NOT FOUND  inland depth probe: no CoarseHeightMap");
			return;
		}
		int width = terrain.CoarseWidth, rows = heights.Length / width;
		float cellX = terrain.GridWorldX / width, cellZ = terrain.GridWorldZ / Math.Max(1, rows);
		WaterGrid? infos = terrain.WaterInfos;
		(float range, _, _, _) = (_water?.FrameWaterValues.ViewDepth ?? 0f, 0, 0, 0);
		foreach (InlandObject item in _inlandObjects.Take(12))
		{
			List<float> depths = [], brush = [];
			foreach (WaterKnot knot in item.Points)
			{
				int hx = Math.Clamp((int)(knot.Position.X / cellX), 0, width - 1), hz = Math.Clamp((int)(knot.Position.Z / cellZ), 0, rows - 1);
				depths.Add(knot.Position.Y - (heights[(hz * width) + hx] / 256f));
				if (infos is { Width: > 0, Height: > 0 } grid && grid.Data.Length >= grid.Width * grid.Height * 4)
				{
					int ix = Math.Clamp((int)(knot.Position.X / (terrain.GridWorldX / grid.Width)), 0, grid.Width - 1);
					int iz = Math.Clamp((int)(knot.Position.Z / (terrain.GridWorldZ / grid.Height)), 0, grid.Height - 1);
					brush.Add(grid.Data[((iz * grid.Width) + ix) * 4] / 255f);
				}
			}
			if (depths.Count == 0)
			{
				continue;
			}
			float meanBrush = brush.Count > 0 ? brush.Average() : float.NaN;
			Console.WriteLine(FormattableString.Invariant(
				$"DIAG     inland depth {item.Label} mid knot ({item.Points[item.Points.Count / 2].Position.X:0.0}, {item.Points[item.Points.Count / 2].Position.Y:0.0}, {item.Points[item.Points.Count / 2].Position.Z:0.0}): column knot y - terrain = min {depths.Min():0.00} mean {depths.Average():0.00} max {depths.Max():0.00} m over {depths.Count} knot(s); WaterInfos.r mean {meanBrush:0.000}; turbidity range cWaterViewDepth {range:0.0} * (1 - 0.8 r) = {range * (1 - (0.8f * (float.IsNaN(meanBrush) ? 0 : meanBrush))):0.00} m"));
		}
	}

	private (FxoDocument Document, FxoEffectFile Effect, string Path)? LoadSingleVariant(ArchiveGameDataSource source, string fx)
	{
		// fx is the engine's own path literal (EngineShaderPath), never a typed path.
		string effectName = Path.GetFileNameWithoutExtension(fx);
		if (fx.Length == 0 || !source.TryFind(fx, out _))
		{
			Log.NotFound("NF-WATER-INLAND", "water.inland.effect", $"shipped inland: this data source ships no {fx}, so its compiled variants cannot be identified");
			return null;
		}
		string hash2 = Convert.ToHexString(MD5.HashData(source.Read(fx)));
		FxoFamily family = FxoFamily.Load(hash2, source.Paths, source.Read, path => FxoDocument.Read(source.Read(path), GameProfiles.Anno1800.FileDb, path), ShippedTerrainDefines.IndexPath(hash2), globals => ShippedGlobalsMatch(globals, _msaaSamples));
		if (family.Variants != 1 || family.Find(family.Vocabulary) is not { } path)
		{
			Log.NotFound("NF-WATER-INLAND", "water.inland.variant", $"shipped inland: {effectName} has {family.Variants} local define set(s) for this device's globals; the engine's choice among several is not traced");
			return null;
		}
		byte[] bytes = source.Read(path);
		return (FxoDocument.Read(bytes, GameProfiles.Anno1800.FileDb, path), FxoEffect.Read(bytes), path);
	}

	private InlandPass CreateInlandPass(FxoDocument document, FxoEffectFile effect, string techniqueName, int passIndex, Format[] targets, Format depth, int samples, Dictionary<string, DxbcShader.ConstantBuffer> buffers, string vertexFormat = "P3f_T4b_T4b_T4b_T2f_T3f_T1u", RenderTargetBlendDescription? targetBlend = null)
	{
		FxoTechnique technique = document.Techniques.First(item => item.Name == techniqueName);
		FxoPass pass = technique.Passes[passIndex];
		ID3D12RootSignature root = _device.CreateRootSignature(ShippedPipelines.RootSignature(document, technique));
		GraphicsPipelineStateDescription description = ShippedPipelines.Pipeline(document, effect, pass, 0, root, ShippedPipelines.InputLayout(vertexFormat), targets, depth, samples);
		if (targetBlend is { } blend)
		{
			// The ocean's dual-source blend is the pass's, not the effect state block's: sbWaterFFT leaves
			// AlphaBlendEnable unassigned and the engine binds the water blend at draw time
			// (water_ocean.fx:689; the port's WaterPass.PipelineDescription uses the same pair).
			BlendDescription blendState = description.BlendState;
			blendState.RenderTarget[0] = blend;
			description.BlendState = blendState;
		}
		ID3D12PipelineState pipeline = _device.CreateGraphicsPipelineState(description);
		ShippedPipelines.PipelineState state = ShippedPipelines.ApplyStates(document.RenderStates[pass.StateBlocks[0]]);
		Dictionary<(char, string, uint, uint), string> names = [];
		foreach ((char stage, string entry) in new[] { ('v', pass.VertexShader), ('p', pass.PixelShader) })
		{
			if (string.IsNullOrEmpty(entry) || effect.Find(entry)?.Dxbc is not { } dxbc)
			{
				continue;
			}
			(IReadOnlyList<DxbcShader.ConstantBuffer> stageBuffers, IReadOnlyList<DxbcShader.Binding> bindings) = DxbcShader.ReadBindings(dxbc);
			foreach (DxbcShader.ConstantBuffer buffer in stageBuffers)
			{
				buffers.TryAdd(buffer.Name, buffer);
			}
			foreach (DxbcShader.Binding binding in bindings)
			{
				for (int i = 0; i < Math.Max(1, binding.BindCount); i++)
				{
					names[(stage, KindClass(binding.Kind), (uint)binding.Space, (uint)(binding.BindPoint + i))] = binding.Name;
				}
			}
		}
		return new InlandPass { Root = root, Pipeline = pipeline, Technique = technique, StencilRef = state.StencilRef ?? 0, Names = names };
	}

	private FlowCompute CreateFlowCompute(FxoDocument document, FxoEffectFile effect, string techniqueName)
	{
		FxoTechnique technique = document.Techniques.First(item => item.Name == techniqueName);
		string entry = technique.Passes[0].ComputeShader;
		byte[] dxbc = effect.Find(entry)?.Dxbc ?? throw new InvalidDataException($"water_cluster_flow: entry point {entry} has no bytecode");
		ID3D12RootSignature root = _device.CreateRootSignature(ShippedPipelines.RootSignature(document, technique));
		ID3D12PipelineState pipeline = _device.CreateComputePipelineState(new ComputePipelineStateDescription { RootSignature = root, ComputeShader = dxbc });
		Dictionary<(char, string, uint, uint), string> names = [];
		foreach (DxbcShader.Binding binding in DxbcShader.ReadBindings(dxbc).Bindings)
		{
			names[('c', KindClass(binding.Kind), (uint)binding.Space, (uint)binding.BindPoint)] = binding.Name;
		}
		return new FlowCompute(techniqueName, root, pipeline, technique, names);
	}

	/// <summary>Reflection kind -> descriptor range class: SRV, UAV, CBV or sampler.</summary>
	private static string KindClass(string kind) => kind switch
	{
		"cbuffer" => "cbv",
		"sampler" => "sampler",
		"uav" => "uav",
		_ => "srv",
	};

	private static string RangeClass(uint type) => type switch { 0 => "srv", 1 => "uav", 2 => "cbv", _ => "sampler" };

	/// <summary>The rivers and lakes the engine builds, in RenderOrder order (the flow pass sorts them, FUN_141f28cd0).</summary>
	private void BuildInlandObjects(IReadOnlyList<WaterSpline> splines)
	{
		int skipped = 0;
		foreach (WaterSpline spline in splines)
		{
			bool lake = spline.Kind == "Lake";
			if (spline.Kind != "River" && !lake)
			{
				continue;
			}
			// Absent WaterColor = the serializer's own default (InlandWaterDefaults: river imm32 0x140da60ba, lake 0x14105e02a).
			int argb = spline.WaterColorArgb ?? (lake ? IslandEditor.Viewer.Water.InlandWaterDefaults.LakeColorArgb : IslandEditor.Viewer.Water.InlandWaterDefaults.RiverColorArgb) ?? 0;
			// cbInlandWater colour = ((c >> 16) & 255, (c >> 8) & 255, c & 255) / 255, no sRGB (FUN_141e42910).
			Vector3 color = new(((argb >> 16) & 255) / 255f, ((argb >> 8) & 255) / 255f, (argb & 255) / 255f);
			List<WaterKnot> points = lake ? spline.Knots.ToList() : spline.Knots.ToList(); // the engine keeps every knot, a zero width included (strip builder FUN_141e3fff0; audit row 19)
			int? minPoints = lake ? IslandEditor.Viewer.Water.InlandWaterDefaults.LakeMinPoints : IslandEditor.Viewer.Water.InlandWaterDefaults.RiverMinPoints;
			if (minPoints is not int needed)
			{
				skipped++;
				continue;
			}
			if (points.Count < needed)
			{
				skipped++;
				continue;
			}
			// FUN_141e3e3e0 bounds: river point +/- w/2 on all axes, other types the points.
			Vector2 min = new(float.MaxValue), max = new(float.MinValue);
			foreach (WaterKnot knot in points)
			{
				float half = lake ? 0f : (knot.Width ?? 0f) * IslandEditor.Viewer.Water.InlandWaterDefaults.BoundsHalf;
				min = Vector2.Min(min, new Vector2(knot.Position.X - half, knot.Position.Z - half));
				max = Vector2.Max(max, new Vector2(knot.Position.X + half, knot.Position.Z + half));
			}
			_inlandObjects.Add(new InlandObject
			{
				Label = spline.Guid ?? "(no guid)",
				Lake = lake,
				Order = spline.RenderOrder ?? IslandEditor.Viewer.Water.InlandWaterDefaults.RenderOrder ?? 0, // serializer default (xor r9d,r9d 0x140da6620)
				FirstVertex = 0,
				VertexCount = 0,
				Color = color,
				Flags = (uint)(spline.RenderFlags ?? (lake ? IslandEditor.Viewer.Water.InlandWaterDefaults.LakeRenderFlags : IslandEditor.Viewer.Water.InlandWaterDefaults.RiverRenderFlags) ?? 0), // serializer defaults read from the exe
				Turbidity = spline.Turbidity ?? IslandEditor.Viewer.Water.InlandWaterDefaults.Turbidity, // [0x14550d868], written only when different (0x140da60f7)
				BoundsMin = min,
				BoundsMax = max,
				Points = points,
			});
		}
		if (_inlandObjects.Any(item => item.Lake) && splines.Where(spline => spline.Kind == "Lake").Any(spline => spline.Turbidity == null))
		{
			Log.Omission(Placeholders.BoundCode, "water.inland.lake.turbidity", "shipped inland: a lake's turbidity has no engine source - CPropertyLake (sub_14105e000) serializes no Turbidity and the gameplay code that builds the lake descriptor is not decoded - so lakes use the river serializer's default [0x14550d868] as a PLACEHOLDER");
		}
		// sub_141e771a0: one list per type, each sorted by RenderOrder (+0x20, sort call 0x141e772e5); the lists are drawn
		// lakes then rivers (technique table 0x145208c10). Ordering by type, then RenderOrder, then arrival keeps each list's
		// own order and the list order in one sequence.
		List<InlandObject> ordered = [.. _inlandObjects.Select((item, index) => (item, index)).OrderBy(pair => pair.item.Lake ? 0 : 1).ThenBy(pair => pair.item.Order).ThenBy(pair => pair.index).Select(pair => pair.item)];
		_inlandObjects.Clear();
		_inlandObjects.AddRange(ordered);
		if (skipped > 0)
		{
			Console.WriteLine($"shipped  inland: {skipped} River/Lake object(s) have too few points with a width (river < {IslandEditor.Viewer.Water.InlandWaterDefaults.RiverMinPoints?.ToString() ?? "NOT FOUND"}, lake < {IslandEditor.Viewer.Water.InlandWaterDefaults.LakeMinPoints?.ToString() ?? "NOT FOUND"}, read from 0x141e4001f / 0x141e3f4ae) and build no mesh, as in sub_141e3fff0/sub_141e3f440");
		}
	}

	private void UploadInlandMesh()
	{
		List<byte> vertices = [];
		List<uint> indices = [];
		for (int o = 0; o < _inlandObjects.Count; o++)
		{
			InlandObject item = _inlandObjects[o];
			int firstVertex = vertices.Count / InlandVertexStride;
			int firstIndex = indices.Count;
			if (!item.Lake)
			{
				foreach (InlandWaterVertex117 vertex in InlandWaterStrip117.Build(item.Points, GameId.Anno1800))
				{
					vertices.AddRange(vertex.Bytes());
				}
			}
			else
			{
				// FUN_141e3f440: position = point, N up, T +x, B -z (bytes 80 ff 80 00 / 80 80 ff 00 / 00 80 80 00), uv,
				// flow, flags 0. The engine also merges coincident vertices (0.001); that changes index sharing only.
				Vector3[] ring = item.Points.Select(point => point.Position).ToArray();
				int fallbacks = 0;
				List<uint> lakeIndices = [];
				if (!RiverMesh.EarClip(ring, lakeIndices, (uint)firstVertex, ref fallbacks))
				{
					Console.WriteLine($"shipped  inland: lake {item.Label} has no ear-clippable polygon (zero XZ area); not drawn");
					continue;
				}
				foreach (Vector3 point in ring)
				{
					vertices.AddRange(new InlandWaterVertex117(point, Vector3.UnitY, Vector3.UnitX, -Vector3.UnitZ, Vector2.Zero, Vector3.Zero, 0).Bytes());
				}
				indices.AddRange(lakeIndices);
			}
			_inlandObjects[o] = new InlandObject
			{
				Label = item.Label, Lake = item.Lake, Order = item.Order, Color = item.Color, Flags = item.Flags, Turbidity = item.Turbidity,
				BoundsMin = item.BoundsMin, BoundsMax = item.BoundsMax, Points = item.Points,
				FirstVertex = firstVertex, VertexCount = (vertices.Count / InlandVertexStride) - firstVertex,
				FirstIndex = firstIndex, IndexCount = indices.Count - firstIndex,
			};
		}
		// Diagnostic only: ISLAND_SHIPPED_DIAG=inlanddump writes each object's vertex bytes (the engine's 48-byte
		// InlandWaterVertex) as %TEMP%\IslandEditor\inland\<order>_<label>.bin, to be diffed against a capture's VBs.
		if (ShippedDiag("inlanddump"))
		{
			string folder = Path.Combine(Path.GetTempPath(), "IslandEditor", "inland");
			Directory.CreateDirectory(folder);
			byte[] all = vertices.ToArray();
			foreach (InlandObject item in _inlandObjects)
			{
				File.WriteAllBytes(Path.Combine(folder, $"{item.Order:D3}_{item.Label}_{item.FirstVertex}.bin"),
					all.AsSpan(item.FirstVertex * InlandVertexStride, item.VertexCount * InlandVertexStride).ToArray());
			}
			Console.WriteLine($"DIAG     shipped inland: {_inlandObjects.Count} object vertex dump(s) -> {folder}");
		}
		_inlandVertices = CreateUploadBuffer((ulong)Math.Max(InlandVertexStride, vertices.Count));
		vertices.ToArray().CopyTo(_inlandVertices.Map<byte>(0, vertices.Count));
		_inlandVertices.Unmap(0, null);
		_inlandIndices = CreateUploadBuffer((ulong)Math.Max(4, indices.Count * 4));
		if (indices.Count > 0)
		{
			indices.ToArray().CopyTo(_inlandIndices.Map<uint>(0, indices.Count));
			_inlandIndices.Unmap(0, null);
		}
	}

	/// <summary>
	/// Every river's engine strip against the island's own ground: for each stored knot (the only points
	/// FUN_141e3fff0 places - no Bezier resampling), the surface y against the island's height pages at the knot
	/// (the centre) and at five points from the left to the right shore vertex of that knot (the bed of its own width).
	/// Same quantities as RiverMesh.SurfaceReport, measured on the strip the engine draws instead of the viewer's
	/// flattened-spline ribbon. One summary line per island, one line per river with a knot below the ground.
	/// </summary>
	private static void ReportEngineStripAgainstGround(TerrainMesh terrain, List<InlandObject> objects)
	{
		if (terrain.HeightPages is not { } pages)
		{
			return;
		}
		int measured = 0, aboveGround = 0, aboveBed = 0, rivers = 0;
		float sum = 0f, low = float.MaxValue, high = float.MinValue;
		foreach (InlandObject item in objects.Where(item => !item.Lake))
		{
			IReadOnlyList<InlandWaterVertex117> strip = InlandWaterStrip117.Build(item.Points, GameId.Anno1800);
			int riverMeasured = 0, riverAbove = 0;
			float riverLow = float.MaxValue;
			for (int k = 0; k + 1 < strip.Count; k += 2)
			{
				Vector3 left = strip[k].Position, right = strip[k + 1].Position;
				Vector3 centre = (left + right) * 0.5f;
				if (!pages.TryHeight(centre.X, centre.Z, out float ground))
				{
					continue;
				}
				float bed = ground;
				bool covered = true;
				for (int s = 0; s <= 4; s++)
				{
					Vector3 p = Vector3.Lerp(left, right, s / 4f);
					if (!pages.TryHeight(p.X, p.Z, out float h))
					{
						covered = false;
						break;
					}
					bed = MathF.Min(bed, h);
				}
				if (!covered)
				{
					continue;
				}
				float gap = centre.Y - ground;
				measured++;
				riverMeasured++;
				sum += gap;
				low = MathF.Min(low, gap);
				high = MathF.Max(high, gap);
				riverLow = MathF.Min(riverLow, gap);
				if (gap > 0f)
				{
					aboveGround++;
					riverAbove++;
				}
				if (centre.Y - bed > 0f)
				{
					aboveBed++;
				}
			}
			rivers++;
			if (riverMeasured > 0 && riverAbove < riverMeasured)
			{
				Console.WriteLine($"water    river strip vs ground (engine strip, height pages): {item.Label} - {riverAbove}/{riverMeasured} knot(s) above the ground, lowest river y - ground y {riverLow:0.###}");
			}
		}
		if (measured > 0)
		{
			Console.WriteLine($"water    river surface (engine strip, height pages): {aboveGround}/{measured} knot(s) of {rivers} river(s) with the river above the ground, mean river y - ground y {sum / measured:0.###}, range {low:0.###}..{high:0.###}; {aboveBed}/{measured} above the bed of their own width");
		}
	}

	/// <summary>
	/// Rivers whose width squares around each point overlap share one cluster (anno-editor-trunk WATER.md section 4,
	/// reproducing the captured 251x477 cluster of colony01_c_01); its texture spans floor(min)..ceil(max) at 1 texel
	/// per world unit (FUN_141e41340, ceilf 0x14499c1dc). Only rivers (type 1) are drawn into it (FUN_141e41870).
	/// </summary>
	private void BuildInlandClusters()
	{
		List<InlandObject> rivers = _inlandObjects.Where(item => !item.Lake && item.VertexCount > 0).ToList();
		int[] parent = Enumerable.Range(0, rivers.Count).ToArray();
		int Find(int i) => parent[i] == i ? i : parent[i] = Find(parent[i]);
		// sub_141e42f30 (PROVEN, inland audit item 4): every river AABB covers the cells (int)(min x [0x14550d5ac]) ..
		// (int)((max + [0x14550dc58]) x [0x14550d5ac]), both ends inclusive (0x141e42fa1/0x141e42fa9, loops `<=`); a cell
		// another river already owns merges the two clusters. cvttss2si = truncation toward zero.
		float cellScale = IslandEditor.Core.Games.EngineConstant.Float(0x14550d5ac, "InlandClusterCellScale");
		float cellPad = IslandEditor.Core.Games.EngineConstant.Float(0x14550dc58, "InlandClusterCellPad");
		if (float.IsNaN(cellScale) || float.IsNaN(cellPad))
		{
			Log.NotFound("NF-WATER-INLAND", "water.inland.cluster.cells", "shipped inland: the cluster cell constants 0x14550d5ac / 0x14550dc58 were not read from Anno1800.exe; every river keeps its own flow cluster");
		}
		else
		{
			Dictionary<(int X, int Z), int> owner = [];
			for (int r = 0; r < rivers.Count; r++)
			{
				int x0 = (int)(rivers[r].BoundsMin.X * cellScale), z0 = (int)(rivers[r].BoundsMin.Y * cellScale);
				int x1 = (int)((rivers[r].BoundsMax.X + cellPad) * cellScale), z1 = (int)((rivers[r].BoundsMax.Y + cellPad) * cellScale);
				for (int z = z0; z <= z1; z++)
				{
					for (int x = x0; x <= x1; x++)
					{
						if (owner.TryGetValue((x, z), out int other))
						{
							if (Find(other) != Find(r))
							{
								parent[Find(other)] = Find(r);
							}
						}
						else
						{
							owner[(x, z)] = r;
						}
					}
				}
			}
		}
		Dictionary<int, int> clusterOfRoot = [];
		foreach (IGrouping<int, int> group in Enumerable.Range(0, rivers.Count).GroupBy(Find))
		{
			Vector2 min = new(float.MaxValue), max = new(float.MinValue);
			foreach (int i in group)
			{
				min = Vector2.Min(min, rivers[i].BoundsMin);
				max = Vector2.Max(max, rivers[i].BoundsMax);
			}
			// sub_141e41340: origin by CVTTSS2SI (0x141e41367 / 0x141e4136e) - truncation, not floor.
			Vector2 origin = new(MathF.Truncate(min.X), MathF.Truncate(min.Y));
			int width = (int)(MathF.Ceiling(max.X) - origin.X);
			int height = (int)(MathF.Ceiling(max.Y) - origin.Y);
			ResourceDescription texture = ResourceDescription.Texture2D(Format.R8G8B8A8_UNorm, (uint)Math.Max(1, width), (uint)Math.Max(1, height), 1, 1, 1, 0, ResourceFlags.AllowRenderTarget | ResourceFlags.AllowUnorderedAccess);
			ID3D12Resource raster = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None, texture, ResourceStates.RenderTarget, new ClearValue(Format.R8G8B8A8_UNorm, new Vortice.Mathematics.Color4(0f, 0f, 0f, 0f)));
			ID3D12Resource flow = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None, texture, ResourceStates.UnorderedAccess, null);
			ID3D12Resource temp = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None, texture, ResourceStates.UnorderedAccess, null);
			clusterOfRoot[group.Key] = _inlandClusters.Count;
			_inlandClusters.Add(new InlandCluster { Origin = origin, Width = Math.Max(1, width), Height = Math.Max(1, height), Raster = raster, Flow = flow, Temp = temp });
		}
		for (int i = 0; i < rivers.Count; i++)
		{
			rivers[i].Cluster = clusterOfRoot[Find(i)];
		}

	}

	/// <summary>The engine textures psRiver/psLake read that no viewer pass uploads: cNoiseTex and the duckweed pair.</summary>
	private void UploadInlandTextures()
	{
		_inlandNoiseTex = UploadEngineTexture(EngineWaterTextures.NoiseTex);
		if (_inlandObjects.Any(item => item.Lake))
		{
			_inlandDuckweed = UploadEngineTexture(EngineWaterTextures.Duckweed);
			_inlandDuckweedNorm = UploadEngineTexture(EngineWaterTextures.DuckweedNormal);
		}
	}

	private ID3D12Resource? UploadEngineTexture(EngineWaterTextures.Entry entry)
	{
		byte[]? bytes = EngineWaterTextures.Read(_textureReader, entry, out string resolved);
		if (bytes == null || !RawDds.TryParse(bytes, out RawDds? raw) || raw == null)
		{
			Log.NotFound("NF-WATER-INLAND", "water.inland.texture." + entry.Slot, $"shipped inland: {entry.Slot} - {entry.Path} (engine string {entry.StringVa}) did not resolve to a DDS by the engine name rule; bound as a null view");
			return null;
		}
		// A scratch heap slot receives the upload's own view; the tables re-create theirs.
		using ID3D12DescriptorHeap scratch = DescriptorHeapFactory.Create(_device, DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, 1, DescriptorHeapFlags.None);
		ID3D12Resource texture = UploadRawDdsTexture(raw, bytes, scratch.GetCPUDescriptorHandleForHeapStart());
		Console.WriteLine($"shipped  inland: {entry.Slot} <- {resolved} {raw.Width}x{raw.Height} {raw.Format} (engine string {entry.StringVa}, loaded at {entry.LoadSite})");
		return texture;
	}

	private void WriteInlandObjectConstants()
	{
		IReadOnlyDictionary<string, DxbcShader.ConstantBuffer> layout = _inlandBuffers!;
		Span<byte> blocks = _inlandObjectConstants!.Map<byte>(0, InlandObjectBlockBytes * _inlandObjects.Count);
		blocks.Clear();
		for (int o = 0; o < _inlandObjects.Count; o++)
		{
			InlandObject item = _inlandObjects[o];
			Span<byte> block = blocks.Slice(o * InlandObjectBlockBytes, InlandObjectBlockBytes);
			if (item.Cluster >= 0)
			{
				InlandCluster cluster = _inlandClusters[item.Cluster];
				Set(layout, "cbInlandWater", block, "cClusterFlowOriginWS", cluster.Origin.X, cluster.Origin.Y);
				Set(layout, "cbInlandWater", block, "cClusterFlowRecSizeWS", 1f / cluster.Width, 1f / cluster.Height);
				Set(layout, "cbInlandWater", block, "cClusterFlowTextureSize", cluster.Width, cluster.Height, 1f / cluster.Width, 1f / cluster.Height);
			}
			Set(layout, "cbInlandWater", block, "cInlandWaterColor", item.Color.X, item.Color.Y, item.Color.Z);
			SetUInt(layout, "cbInlandWater", block, "cInlandWaterFlags", item.Flags);
			// Diagnostic only: ISLAND_SHIPPED_DIAG=inlandturb0 writes turbidity 0, so psRiver shows refraction * absorption alone.
			Set(layout, "cbInlandWater", block, "cInlandWaterTurbidity", ShippedDiag("inlandturb0") ? 0f : item.Turbidity);
			// River object +0x68, copied to the block's +0x7c by sub_141e42910. It only changes through the synced game command
			// "MoveRiverLevel"(level, ms): sender sub_141b851c0 (string 0x1451d9f28, single reference), and its only caller is the
			// script binding River.SetMoveRiverLevel (0x1412416f2), used by debug-menu strings only. With no script issuing it,
			// the value is the object's initial 0, which all 96 inland draws of capture frame 100367 show.
			Set(layout, "cbInlandWater", block, "cInlandWaterHeightOffset", 0f);
		}
		_inlandObjectConstants.Unmap(0, null);
		Log.Omission("RO-WATER", "water.inland.heightoffset", "shipped inland: cInlandWaterHeightOffset = 0 (river object +0x68 -> block +0x7c, sub_141e42910; it moves only through the scripted MoveRiverLevel command, sender sub_141b851c0 called only by the River.SetMoveRiverLevel binding 0x1412416f2; no script issues it in a still scene; 0 in all 96 captured inland draws). The river object ctor that sets the initial 0 is not located");
	}

	private void WriteClusterConstants()
	{
		IReadOnlyDictionary<string, DxbcShader.ConstantBuffer> layout = _inlandBuffers!;
		Span<byte> blocks = _inlandClusterConstants!.Map<byte>(0, InlandObjectBlockBytes * Math.Max(1, _inlandClusters.Count));
		blocks.Clear();
		float worldX = _terrain?.GridWorldX ?? 0f, worldZ = _terrain?.GridWorldZ ?? 0f;
		for (int c = 0; c < _inlandClusters.Count; c++)
		{
			InlandCluster cluster = _inlandClusters[c];
			Span<byte> block = blocks.Slice(c * InlandObjectBlockBytes, InlandObjectBlockBytes);
			// cbInlandWaterClusterFlow (water_cluster_flow.fx:18-24): int2 origin, 1/size, size and 1/size, 1/terrain size.
			SetInt(layout, "cbInlandWaterClusterFlow", block, "cClusterFlowOriginWS", (int)cluster.Origin.X, (int)cluster.Origin.Y);
			Set(layout, "cbInlandWaterClusterFlow", block, "cClusterFlowRecSizeWS", 1f / cluster.Width, 1f / cluster.Height);
			Set(layout, "cbInlandWaterClusterFlow", block, "cClusterFlowTextureSize", cluster.Width, cluster.Height, 1f / cluster.Width, 1f / cluster.Height);
			Set(layout, "cbInlandWaterClusterFlow", block, "cClusterFlowRecTerrainSize", worldX > 0f ? 1f / worldX : 0f, worldZ > 0f ? 1f / worldZ : 0f);
		}
		_inlandClusterConstants.Unmap(0, null);
	}

	private static void SetUInt(IReadOnlyDictionary<string, DxbcShader.ConstantBuffer> buffers, string buffer, Span<byte> block, string name, uint value)
	{
		if (buffers.TryGetValue(buffer, out DxbcShader.ConstantBuffer? layout) && layout.Variables?.FirstOrDefault(item => item.Name == name) is { } variable)
		{
			System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(block[variable.Offset..], value);
			return;
		}
		ReportUnwrittenConstant(buffers, buffer, name);
	}

	private static void SetInt(IReadOnlyDictionary<string, DxbcShader.ConstantBuffer> buffers, string buffer, Span<byte> block, string name, int x, int y)
	{
		if (buffers.TryGetValue(buffer, out DxbcShader.ConstantBuffer? layout) && layout.Variables?.FirstOrDefault(item => item.Name == name) is { } variable)
		{
			System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(block[variable.Offset..], x);
			System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(block[(variable.Offset + 4)..], y);
			return;
		}
		ReportUnwrittenConstant(buffers, buffer, name);
	}

	/// <summary>
	/// One copy of every non-global table of <paramref name="pass"/> per frame and per cluster, each descriptor created
	/// from the name the compiled shader gives its register. The global space-1 table is the shared per-frame layout.
	/// </summary>
	private void AllocateInlandTables(InlandPass pass)
	{
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle start = _inlandHeap!.GetCPUDescriptorHandleForHeapStart();
		int clusters = pass.TableSets ?? Math.Max(1, _inlandClusters.Count);
		_allocatingPass = pass;
		for (int p = 0; p < pass.Technique.Parameters.Count; p++)
		{
			FxoRootParameter parameter = pass.Technique.Parameters[p];
			if (parameter.Type != 0 || parameter.Ranges.Count == 0 || parameter.Ranges.Any(range => range.Space == 1))
			{
				continue;
			}
			for (int frame = 0; frame < FrameCount; frame++)
			{
				for (int c = 0; c < clusters; c++)
				{
					int first = _inlandSlotCursor;
					foreach (FxoDescriptorRange range in parameter.Ranges)
					{
						for (uint i = 0; i < range.Count; i++)
						{
							string kind = RangeClass(range.Type);
							string? name = NameFor(pass.Names, parameter.Visibility, kind, range.Space, range.BaseRegister + i);
							if (ShippedDiag("wfxnames") && pass.Technique.Name.StartsWith("WaterEffects", StringComparison.Ordinal))
							{
								Console.WriteLine($"DIAG     wfx table {pass.Technique.Name} p{p} {kind} space{range.Space} t{range.BaseRegister + i} -> {name ?? "NULL"}");
							}
							if (_inlandSlotCursor >= InlandHeapSlots)
							{
								throw new InvalidOperationException($"shipped inland: {InlandHeapSlots} descriptor slots are not enough for {_inlandClusters.Count} cluster(s)");
							}
							WriteInlandDescriptor(Handle(start, increment, _inlandSlotCursor++), kind, name, frame, c);
						}
					}
					pass.Tables[(frame, c, p)] = first;
				}
			}
		}
		_allocatingPass = null;
	}

	private static string? NameFor(Dictionary<(char, string, uint, uint), string> names, uint visibility, string kind, uint space, uint register)
	{
		// D3D12_SHADER_VISIBILITY: 0 all, 1 vertex, 5 pixel.
		char[] stages = visibility switch { 1 => ['v'], 5 => ['p'], _ => ['v', 'p', 'c'] };
		foreach (char stage in stages)
		{
			if (names.TryGetValue((stage, kind, space, register), out string? name))
			{
				return name;
			}
		}
		return null;
	}

	private readonly HashSet<string> _inlandUnboundReported = [];

	private void WriteInlandDescriptor(CpuDescriptorHandle handle, string kind, string? name, int frame, int cluster)
	{
		if (kind == "cbv")
		{
			ulong address = name switch
			{
				"cbOceanFFT" => _inlandWaterBlocks!.GPUVirtualAddress + (ulong)(frame * InlandWaterBlockBytes),
				"cbWater" => _inlandWaterBlocks!.GPUVirtualAddress + (ulong)(frame * InlandWaterBlockBytes) + 256,
				"cbWaterEffects" when _wfxConstants != null => _wfxConstants.GPUVirtualAddress + (ulong)(frame * WaterEffectsBlockBytes),
				_ => 0,
			};
			if (address == 0)
			{
				if (name != null)
				{
					ReportInlandUnbound(name, "no viewer block carries it");
				}
				address = _inlandWaterBlocks!.GPUVirtualAddress; // a valid block for a register the shader does not read
			}
			_device.CreateConstantBufferView(new ConstantBufferViewDescription(address, 256), handle);
			return;
		}
		InlandCluster? flow = cluster < _inlandClusters.Count ? _inlandClusters[cluster] : null;
		// Diagnostic, not a rendering option: ISLAND_SHIPPED_DIAG=inlandnull:<name> binds a null view (reads 0) for one input
		// of the shipped inland pass, so a frame diff measures that input's weight in psRiver/psLake.
		if (name != null && ShippedDiag("inlandnull:" + name + ";"))
		{
			Console.WriteLine($"DIAG     shipped inland: {name} bound as a null view (ISLAND_SHIPPED_DIAG inlandnull)");
			_device.CreateShaderResourceView(null, new ShaderResourceViewDescription
			{
				Format = Format.R8G8B8A8_UNorm,
				ViewDimension = name is "cSkyRenderTarget" or "cCloudBoxSparse" or "cCloudBoxDense" or "cSkyBoxNight"
					? ShaderResourceViewDimension.TextureCube
					: ShaderResourceViewDimension.Texture2D,
				Shader4ComponentMapping = ShaderComponentMapping.Default,
				Texture2D = new Texture2DShaderResourceView { MipLevels = 1 },
				TextureCube = new TextureCubeShaderResourceView { MipLevels = 1 },
			}, handle);
			return;
		}
		if (name != null && WriteWaterEffectsDescriptor(handle, name, cluster, frame))
		{
			return;
		}
		if (name != null && WriteSsrDescriptor(handle, name))
		{
			return;
		}
		switch (name)
		{
			case "cColorBufferCopy":
				Recreate(WaterPass.SceneColourSrvSlot);
				return;
			case "cWaterInfoMap":
				Recreate(WaterPass.InfoSrvSlot);
				return;
			case "cWaterFoamMap":
				Recreate(WaterPass.FoamSrvSlot);
				return;
			case "cSmallWaveGradientMap":
				Recreate(WaterPass.SmallWaveGradientSrvSlot);
				return;
			case "cLargeWaveDisplacementMap":
				Recreate(WaterPass.LargeWaveDisplacementSrvSlot);
				return;
			case "cLargeWaveGradientMap":
				Recreate(WaterPass.LargeWaveGradientSrvSlot);
				return;
			case "cSmallWaveDisplacementMapXZ":
				Recreate(WaterPass.WaveXZSrvSlot);
				return;
			case "cSmallWaveDisplacementMapY":
				Recreate(WaterPass.WaveYSrvSlot);
				return;
			case "cWaterFlowMap":
				Recreate(WaterPass.FlowSrvSlot);
				return;
			case "cPerlinNoiseTex":
				Recreate(WaterPass.PerlinSrvSlot);
				return;
			case "cReflectionColorMap":
				Recreate(WaterPass.ReflectionColorSrvSlot);
				return;
			case "cReflectionDepthMap":
				Recreate(WaterPass.ReflectionDepthSrvSlot);
				return;
			case "cUnderwaterHeightMap":
				// The engine's cUnderwaterHeightMap is the underwater_builder destination; its requester is not traced (see NF-OCEAN-UNDERWATER).
				ReportInlandUnbound(name, "NOT traced: cUnderwaterHeightMap is the underwater_builder output. Ghidra (Anno1800.exe): its bind function 0x141def130 is slot 1 of the vtable at 0x1451fa278, which the pass factory 0x141c3dd70 stores in its case 33 (0x141c3e5cc) and the destructor 0x141ded6e0 restores; the factory is reached only through pointers (0x141d1d416 / 0x141d37db7, type from a register), so whether pass type 33 is ever requested is not traced. No viewer producer: the map is bound as a null view here and the underwater depth correction is absent");
				WriteNullTexture2DSrv(handle);
				return;
			case "cPropBlurredVisibilityTex":
				if (_propVisibilityTexture == null)
				{
					ReportInlandUnbound(name, "the empty PropVisibilityGrid was not uploaded; waves are not damped by the visibility map");
					WriteNullTexture2DSrv(handle);
					return;
				}
				ShippedSrv(handle, _propVisibilityTexture);
				return;
			case "cPhysicalWavesMap0":
			case "cPhysicalWavesMap1":
				// The engine ocean runs the shipped csPhysicalWaves (EngineOceanSurf); bound per frame slot exactly as the ocean
				// and the water effects bind it (frame f samples the parity frame f's step wrote, 1 - f).
				ID3D12Resource? physical = name == "cPhysicalWavesMap0"
					? (frame == 0 ? _oceanSurfState1 : _oceanSurfState0)
					: (frame == 0 ? _oceanSurfNormal1 : _oceanSurfNormal0);
				if (physical != null)
				{
					ShippedSrv(handle, physical);
					return;
				}
				ReportInlandUnbound(name, "the engine ocean's csPhysicalWaves pass did not build in this run (see NF-OCEAN-SURF / RO-OCEAN-SURF)");
				WriteNullTexture2DSrv(handle);
				return;
			case "cNoiseTex3D":
				Recreate(WaterPass.NoiseSrvSlot);
				return;
			case "cDepthBufferCopy" when _depthSampleZero?.Target != null:
				// MSAA: the .fxo declares a plain Texture2D; bind the single-sample copy of sample 0.
				_device.CreateShaderResourceView(_depthSampleZero.Target, new ShaderResourceViewDescription
				{
					Format = Format.R32_Float,
					ViewDimension = ShaderResourceViewDimension.Texture2D,
					Shader4ComponentMapping = 5768,
					Texture2D = new Texture2DShaderResourceView { MostDetailedMip = 0, MipLevels = 1, PlaneSlice = 0 },
				}, handle);
				return;
			case "cDepthBufferCopy":
				_device.CreateShaderResourceView(_depthCopy, new ShaderResourceViewDescription
				{
					Format = FrameDepthSrvFormat,
					ViewDimension = ShaderResourceViewDimension.Texture2D,
					Shader4ComponentMapping = 5768,
					Texture2D = new Texture2DShaderResourceView { MostDetailedMip = 0, MipLevels = 1, PlaneSlice = 0 },
				}, handle);
				return;
			case "cInlandWaterClusterFlowTex" when flow != null:
				ShippedSrv(handle, flow.Flow);
				return;
			case "cFlowTerrainHeightTex" when _shippedHeightTexture != null:
				ShippedSrv(handle, _shippedHeightTexture);
				return;
			case "cNoiseTex" when _inlandNoiseTex != null:
				ShippedSrv(handle, _inlandNoiseTex);
				return;
			case "cWaterDuckweedMap" when _inlandDuckweed != null:
				ShippedSrv(handle, _inlandDuckweed);
				return;
			case "cWaterDuckweedNormMap" when _inlandDuckweedNorm != null:
				ShippedSrv(handle, _inlandDuckweedNorm);
				return;
			case "cSkyRenderTarget" when _skyCube != null:
				WriteCubeSrv(handle, 0, _skyCube, SkyCubeFormat, SkyCubeMips);
				return;
			case "cCloudBoxSparse" when _skyPass?.CloudBoxSparseTexture is { } sparse:
				WriteCubeSrv(handle, 0, sparse, sparse.Description.Format, (int)sparse.Description.MipLevels);
				return;
			case "cCloudBoxDense" when _skyPass?.CloudBoxDenseTexture is { } dense:
				WriteCubeSrv(handle, 0, dense, dense.Description.Format, (int)dense.Description.MipLevels);
				return;
			case "cMoonMap" when _skyMoonTexture != null:
				ShippedSrv(handle, _skyMoonTexture);
				return;
			case "cSkyBoxNight" when _skyPass?.NightSkyBoxTexture is { } night:
				WriteCubeSrv(handle, 0, night, night.Description.Format, (int)night.Description.MipLevels);
				return;
			case null:
				// No stage of this pass reads the register: a null view, not a missing input.
				WriteNullTexture2DSrv(handle);
				return;
		}
		ReportInlandUnbound(name ?? $"(unnamed {kind})", name switch
		{
			"cScreenReflectMap" or "cScreenReflectNormalMap" => "the inland SSR passes (ScreenSpaceReflectTriStrip + posteffect_ssr) were not created",
			"cSkyRenderTarget" => "the shipped sky cube (sky.fx SkyCubeMap) was not created",
			"cCloudBoxDense" => "<CloudBoxDensePath> is empty in every shipped ambient document (RO-SKY), so there is no file for the engine either (NOT PRESENT in game data); the shader weight saturate((cSkyCloudDensity - 0.5) * 2) is 0 while density <= 0.5",
			"cSkyBoxNight" or "cCloudBoxSparse" => "the ambient preset's sky box (SkyBoxPath / CloudBoxDensePath / SkyBoxPathNight) did not resolve in the sky pass",
			_ => "no viewer resource is wired to this name",
		});
		WriteNullTexture2DSrv(handle);

		void Recreate(int slot)
		{
			ID3D12Resource? source = _water!.ViewResource(slot);
			_inlandSlotSources[name!] = (slot, source);
			if (ShippedDiag("inlandslots"))
			{
				Console.WriteLine($"DIAG     inland table write: {name} <- slot {slot} = {source?.Name ?? "(none)"} {(source != null ? source.Description.Width + "x" + source.Description.Height : "")}");
			}
			if (!_water!.RecreateSrv(slot, handle))
			{
				ReportInlandUnbound(name!, $"the water pass holds no view at slot {slot}");
				WriteNullTexture2DSrv(handle);
			}
		}
	}

	private readonly Dictionary<string, (int Slot, ID3D12Resource? Resource)> _inlandSlotSources = [];
	private int _inlandSlotChecks;

	private bool InlandSlotSourceChanged()
	{
		foreach ((string name, (int slot, ID3D12Resource? written)) in _inlandSlotSources)
		{
			if (!ReferenceEquals(written, _water!.ViewResource(slot)))
			{
				Console.WriteLine($"shipped  inland: {name} (water slot {slot}) changed resource since the tables were written; rewriting the inland tables");
				return true;
			}
		}
		return false;
	}

	/// <summary>Diagnostic (<c>ISLAND_SHIPPED_DIAG=inlandslots</c>): at draw time, compares each recreated inland SRV's source with what the water pass holds now.</summary>
	private void CheckInlandSlotSources()
	{
		if (!ShippedDiag("inlandslots") || _inlandSlotChecks >= 3)
		{
			return;
		}
		_inlandSlotChecks++;
		foreach ((string name, (int slot, ID3D12Resource? written)) in _inlandSlotSources)
		{
			ID3D12Resource? now = _water!.ViewResource(slot);
			Console.WriteLine($"DIAG     inland draw {_inlandSlotChecks}: {name} slot {slot} table={written?.Name ?? "(none)"} now={now?.Name ?? "(none)"} {(ReferenceEquals(written, now) ? "same" : "STALE")}");
		}
	}

	private void ReportInlandUnbound(string name, string reason)
	{
		if (_inlandUnboundReported.Add(name))
		{
			Log.Omission("RO-WATER", "water.inland.unbound." + name, $"shipped inland: {name} is bound as a null view - {reason}");
		}
	}

	/// <summary>The flow maps, built once on the GPU at the first frame (cleared, rastered, dilated).</summary>
	private void BuildInlandFlowMaps()
	{
		_inlandFlowBuilt = true;
		if (_inlandFlowRaster == null || _inlandClusters.Count == 0)
		{
			return;
		}
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		uint rtvIncrement = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
		_inlandRtvHeap = DescriptorHeapFactory.Create(_device, DescriptorHeapType.RenderTargetView, (uint)_inlandClusters.Count, DescriptorHeapFlags.None);
		_commandList.SetDescriptorHeaps(_inlandHeap!);
		_commandList.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleStrip);
		_commandList.IASetVertexBuffers(0, new VertexBufferView(_inlandVertices!.GPUVirtualAddress, (uint)(_inlandObjects.Sum(item => item.VertexCount) * InlandVertexStride), InlandVertexStride));
		for (int c = 0; c < _inlandClusters.Count; c++)
		{
			InlandCluster cluster = _inlandClusters[c];
			CpuDescriptorHandle rtv = Handle(_inlandRtvHeap.GetCPUDescriptorHandleForHeapStart(), rtvIncrement, c);
			_device.CreateRenderTargetView(cluster.Raster, null, rtv);
			_commandList.ClearRenderTargetView(rtv, new Vortice.Mathematics.Color4(0f, 0f, 0f, 0f));
			_commandList.OMSetRenderTargets(rtv, null);
			_commandList.RSSetViewport(new Vortice.Mathematics.Viewport(0, 0, cluster.Width, cluster.Height));
			_commandList.RSSetScissorRect(new Vortice.Mathematics.RectI(0, 0, cluster.Width, cluster.Height));
			_commandList.SetGraphicsRootSignature(_inlandFlowRaster.Root);
			_commandList.SetPipelineState(_inlandFlowRaster.Pipeline);
			BindInlandRoot(_inlandFlowRaster, 0, c, -1, _inlandClusterConstants!.GPUVirtualAddress + (ulong)(c * InlandObjectBlockBytes));
			foreach (InlandObject item in _inlandObjects.Where(item => !item.Lake && item.Cluster == c))
			{
				_commandList.DrawInstanced((uint)item.VertexCount, 1, (uint)item.FirstVertex, 0);
			}
			// csDilateFlow returns early on every texel whose source alpha is > 0 (water_cluster_flow.fx:293-299) and writes
			// cExpandFlowDst only for the empty texels around the river, so the destination must already hold the raster:
			// the shader dilates into a copy of its source. Without the copy the dilated map was the river's one-texel
			// outline on an uninitialised interior, psRiver's 2x2 flow fetch (water_inland_water.fx:77-112) read speed 0
			// inside every river, and its scroll, normals and foam (:138-188, :665-700) stood still.
			_commandList.ResourceBarrierTransition(cluster.Raster, ResourceStates.RenderTarget, ResourceStates.CopySource);
			_commandList.ResourceBarrierTransition(cluster.Flow, ResourceStates.UnorderedAccess, ResourceStates.CopyDest);
			_commandList.CopyResource(cluster.Flow, cluster.Raster);
			_commandList.ResourceBarrierTransition(cluster.Raster, ResourceStates.CopySource, ResourceStates.NonPixelShaderResource);
			// sub_141e41340: ExpandFlow reads the cluster texture and writes "InlandWater_TempFlowTex" (functor 0x145202fc8),
			// then Dilate reads TempFlowTex and writes the cluster texture (functor 0x145203000). Dilate returns on covered
			// texels, so those keep the raster; the rim is dilated from the expanded map.
			_commandList.ResourceBarrierTransition(cluster.Flow, ResourceStates.CopyDest, ResourceStates.NonPixelShaderResource);
			DispatchFlowCompute(_inlandExpand!, cluster, source: cluster.Flow, destination: cluster.Temp, increment);
			_commandList.ResourceBarrierTransition(cluster.Temp, ResourceStates.UnorderedAccess, ResourceStates.NonPixelShaderResource);
			_commandList.ResourceBarrierTransition(cluster.Flow, ResourceStates.NonPixelShaderResource, ResourceStates.UnorderedAccess);
			DispatchFlowCompute(_inlandDilate!, cluster, source: cluster.Temp, destination: cluster.Flow, increment);
			_commandList.ResourceBarrierTransition(cluster.Temp, ResourceStates.NonPixelShaderResource, ResourceStates.UnorderedAccess);
			_commandList.ResourceBarrierTransition(cluster.Flow, ResourceStates.UnorderedAccess, ResourceStates.PixelShaderResource | ResourceStates.NonPixelShaderResource);
		}
		Console.WriteLine($"shipped  inland: {_inlandClusters.Count} flow map(s) built on the GPU (vsClusterFlow/psClusterFlow, then csExpandFlow -> TempFlowTex and csDilateFlow -> cluster texture, as sub_141e41340)");
	}

	private void DispatchFlowCompute(FlowCompute pass, InlandCluster cluster, ID3D12Resource source, ID3D12Resource destination, uint increment)
	{
		CpuDescriptorHandle start = _inlandHeap!.GetCPUDescriptorHandleForHeapStart();
		GpuDescriptorHandle gpu = _inlandHeap.GetGPUDescriptorHandleForHeapStart();
		_commandList.SetComputeRootSignature(pass.Root);
		_commandList.SetPipelineState(pass.Pipeline);
		FxoTechnique technique = pass.Technique;
		for (int p = 0; p < technique.Parameters.Count; p++)
		{
			FxoRootParameter parameter = technique.Parameters[p];
			if (parameter.Type == 0)
			{
				int first = _inlandSlotCursor;
				foreach (FxoDescriptorRange range in parameter.Ranges)
				{
					for (uint i = 0; i < range.Count; i++)
					{
						string kind = RangeClass(range.Type);
						string? name = NameFor(pass.Names, 0, kind, range.Space, range.BaseRegister + i);
						CpuDescriptorHandle handle = Handle(start, increment, _inlandSlotCursor++);
						if (name == "cExpandFlowSrc")
						{
							ShippedSrv(handle, source);
						}
						else if (name == "cExpandFlowDst")
						{
							_device.CreateUnorderedAccessView(destination, null, new UnorderedAccessViewDescription { Format = Format.R8G8B8A8_UNorm, ViewDimension = UnorderedAccessViewDimension.Texture2D }, handle);
						}
						else if (kind == "uav")
						{
							ReportInlandUnbound(name ?? "(unnamed UAV)", $"{pass.Name} names a UAV the viewer does not provide");
							_device.CreateUnorderedAccessView(destination, null, new UnorderedAccessViewDescription { Format = Format.R8G8B8A8_UNorm, ViewDimension = UnorderedAccessViewDimension.Texture2D }, handle);
						}
						else
						{
							ReportInlandUnbound(name ?? $"(unnamed {kind})", $"{pass.Name} names a resource the viewer does not provide");
							WriteNullTexture2DSrv(handle);
						}
					}
				}
				_commandList.SetComputeRootDescriptorTable((uint)p, Offset(gpu, increment, first));
			}
			else if (parameter.Type == 2)
			{
				_commandList.SetComputeRootConstantBufferView((uint)p, _inlandClusterConstants!.GPUVirtualAddress + (ulong)(_inlandClusters.IndexOf(cluster) * InlandObjectBlockBytes));
			}
		}
		_commandList.Dispatch((uint)((cluster.Width + 15) / 16), (uint)((cluster.Height + 15) / 16), 1);
	}

	/// <summary>Binds the global table, every root CBV and every table of <paramref name="pass"/>.</summary>
	private void BindInlandRoot(InlandPass pass, int frame, int cluster, int objectIndex, ulong clusterFlowAddress = 0, string? extraName = null, ulong extraAddress = 0, ID3D12DescriptorHeap? descriptorHeap = null)
	{
		ID3D12DescriptorHeap? useHeap = descriptorHeap ?? _inlandHeap;
		if (useHeap == null)
		{
			return;
		}
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		GpuDescriptorHandle heap = useHeap.GetGPUDescriptorHandleForHeapStart();
		for (int p = 0; p < pass.Technique.Parameters.Count; p++)
		{
			FxoRootParameter parameter = pass.Technique.Parameters[p];
			if (parameter.Type == 0)
			{
				if (parameter.Ranges.Any(range => range.Space == 1))
				{
					_commandList.SetGraphicsRootDescriptorTable((uint)p, Offset(heap, increment, frame * ShippedGlobalSlots));
				}
				else if (pass.Tables.TryGetValue((frame, Math.Max(0, cluster), p), out int first))
				{
					_commandList.SetGraphicsRootDescriptorTable((uint)p, Offset(heap, increment, first));
				}
				continue;
			}
			if (parameter.Type != 2)
			{
				continue;
			}
			uint register = parameter.Raw.TryGetValue("Register", out byte[]? raw) && raw.Length > 0 ? raw[0] : 0u;
			uint space = parameter.Raw.TryGetValue("Space", out byte[]? rawSpace) && rawSpace.Length > 0 ? rawSpace[0] : 0u;
			string? name = NameFor(pass.Names, parameter.Visibility, "cbv", space, register);
			ulong address = name switch
			{
				_ when name != null && name == extraName => extraAddress,
				"cbInlandWater" when objectIndex >= 0 => _inlandObjectConstants!.GPUVirtualAddress + (ulong)(objectIndex * InlandObjectBlockBytes),
				"cbInlandWaterClusterFlow" => clusterFlowAddress,
				"cbPerContext" => _shippedFrameConstants!.GPUVirtualAddress + (ulong)((frame * _shippedFrameBytes) + 2816),
				_ => 0,
			};
			if (address == 0)
			{
				// A register no stage of this pass reads (e.g. the clear-depth pass's pixel-visible CBVs) needs a valid
				// address only; it is not a missing input. A named one is.
				if (name != null)
				{
					ReportInlandUnbound(name, "no viewer block carries it");
				}
				address = _inlandWaterBlocks!.GPUVirtualAddress;
			}
			_commandList.SetGraphicsRootConstantBufferView((uint)p, address);
		}
	}

	/// <summary>
	/// Draws after the ocean surface, as the engine orders it (frame 100367: ocean, then clear depth, then psRiver).
	/// The scene target and the frame depth are bound by the caller.
	/// </summary>
	/// <summary>
	/// The inland heap's per-frame setup (tables, globals, frame constants) and the sky cube draw, once per frame. The
	/// frame calls it before the engine ocean: the render graph hands <c>skyCubeMap</c> to the water passes as an input
	/// (sub_141c398e0), so the cube must be drawn before any water samples it. It used to run inside the inland draw,
	/// after the ocean, so the ocean sampled the previous frame's cube (an empty one on the first frame).
	/// </summary>
	private void PrepareShippedInlandFrame(float aspect, Matrix4x4 viewProjection)
	{
		// Gated on the heap only: an island without rivers/lakes still draws the sky cube the ocean samples.
		if (_inlandHeap == null || _inlandPreparedSerial == _shippedFrameSerial)
		{
			return;
		}
		_inlandPreparedSerial = _shippedFrameSerial;
		// A table copies the water pass's view at write time (RecreateSrv). A source the water pass replaces later - the scene
		// colour copy is a 1x1 placeholder until its first frame-sized copy exists - would leave psRiver sampling the old
		// resource, so the tables are rewritten whenever a recorded source no longer matches.
		if (!_inlandTablesStale && (InlandSlotSourceChanged() || WaterEffectsSourceChanged()))
		{
			WaitForGpuIdle();
			_inlandTablesStale = true;
		}
		if (_inlandTablesStale)
		{
			_inlandTablesStale = false;
			_inlandSlotSources.Clear();
			_wfxSources.Clear();
			AllocateAllInlandTables();
		}
		if (!_inlandFlowBuilt)
		{
			BuildInlandFlowMaps();
		}
		WriteShippedFrameOnce(aspect, viewProjection);
		if (!_inlandGlobalsWritten)
		{
			_inlandGlobalsWritten = true;
			WriteShippedGlobalTables(_inlandHeap.GetCPUDescriptorHandleForHeapStart(), ShippedGlobalSlots * FrameCount, terrain: false);
		}
		WriteInlandWaterBlocks();
		DumpInlandConstants();
		CheckInlandSlotSources();
		_commandList.SetDescriptorHeaps(_inlandHeap);
		RenderShippedSkyCube();
	}

	private long _inlandPreparedSerial = -1;

	private void DrawShippedInland(float aspect, Matrix4x4 viewProjection, CpuDescriptorHandle rtv, CpuDescriptorHandle dsv)
	{
		if (!ShippedInlandActive || _inlandHeap == null)
		{
			return;
		}
		PrepareShippedInlandFrame(aspect, viewProjection);
		if (_inlandObjects.Count == 0)
		{
			return;
		}
		// Frame preparation may have run before an intervening pass changed the command list's heap.
		_commandList.SetDescriptorHeaps(_inlandHeap);
		_commandList.OMSetRenderTargets(rtv, dsv);
		_commandList.RSSetViewport(new Vortice.Mathematics.Viewport(0, 0, _width, _height));
		_commandList.RSSetScissorRect(new Vortice.Mathematics.RectI(0, 0, _width, _height));
		_commandList.IASetVertexBuffers(0, new VertexBufferView(_inlandVertices!.GPUVirtualAddress, (uint)(_inlandObjects.Sum(item => item.VertexCount) * InlandVertexStride), InlandVertexStride));
		_commandList.IASetIndexBuffer(_inlandIndices!.GPUVirtualAddress, (uint)Math.Max(4, _inlandObjects.Sum(item => item.IndexCount) * 4), Format.R32_UInt);
		int frame = _frameIndex;
		int rivers = 0, lakes = 0;
		// sub_141e42910: one list per inland type, drawn in the technique table's order (.rdata 0x145208c10, sub_141e42270:
		// lakes, then rivers), and inside a list the technique's PASS loop (sub_141cdd240 at 0x141e42ab9) is the outer loop:
		// every object draws pass 0 before any object draws pass 1. For rivers that means all clear-depth draws, then all
		// psRiver draws - a later river's clear-depth never erases an earlier river's depth (PROVEN, inland audit item 2).
		if (_inlandLake != null)
		{
			_commandList.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleList);
			_commandList.SetGraphicsRootSignature(_inlandLake.Root);
			_commandList.SetPipelineState(_inlandLake.Pipeline);
			_commandList.OMSetStencilRef(_inlandLake.StencilRef);
			for (int o = 0; o < _inlandObjects.Count; o++)
			{
				InlandObject item = _inlandObjects[o];
				if (!item.Lake || item.VertexCount == 0 || item.IndexCount == 0)
				{
					continue;
				}
				BindInlandRoot(_inlandLake, frame, Math.Max(0, item.Cluster), o);
				_commandList.DrawIndexedInstanced((uint)item.IndexCount, 1, (uint)item.FirstIndex, 0, 0);
				lakes++;
			}
		}
		_commandList.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleStrip);
		foreach (InlandPass pass in new[] { _inlandClearDepth!, _inlandRiver! })
		{
			_commandList.SetGraphicsRootSignature(pass.Root);
			_commandList.SetPipelineState(pass.Pipeline);
			_commandList.OMSetStencilRef(pass.StencilRef);
			for (int o = 0; o < _inlandObjects.Count; o++)
			{
				InlandObject item = _inlandObjects[o];
				if (item.Lake || item.VertexCount == 0)
				{
					continue;
				}
				BindInlandRoot(pass, frame, item.Cluster, o);
				_commandList.DrawInstanced((uint)item.VertexCount, 1, (uint)item.FirstVertex, 0);
				if (pass == _inlandRiver)
				{
					rivers++;
				}
			}
		}
		RestoreViewerRoot();
		double now = _overlayClock.Elapsed.TotalSeconds;
		if (now - _inlandLogTime >= 2.0)
		{
			_inlandLogTime = now;
			Console.WriteLine($"shipped  inland: {rivers} river(s) drawn with RiverDefault (clear depth + vsRiver/psRiver), {lakes} lake(s) with LakeDefault (vsLake/psLake)");
		}
	}

	private void WriteInlandWaterBlocks()
	{
		IReadOnlyDictionary<string, DxbcShader.ConstantBuffer> layout = _inlandBuffers!;
		// Sky-cube-only heap (no river/lake on this island): no shader of this heap reflects cbOceanFFT/cbWater, so there is
		// no consumer to write for. The ocean and terrain fill their own copies through their own layouts.
		if (!layout.ContainsKey("cbOceanFFT") && !layout.ContainsKey("cbWater"))
		{
			if (!_inlandInfoReported)
			{
				_inlandInfoReported = true;
				Console.WriteLine($"shipped  inland: no inland pass on this island - the heap's shaders ({string.Join(", ", layout.Keys.Order(StringComparer.Ordinal))}) read no cbOceanFFT/cbWater, so none is written");
			}
			return;
		}
		Span<byte> blocks = _inlandWaterBlocks!.Map<byte>(0, InlandWaterBlockBytes * FrameCount);
		Span<byte> frameBlock = blocks.Slice(_frameIndex * InlandWaterBlockBytes, InlandWaterBlockBytes);
		frameBlock.Clear();
		byte[] fft = new byte[256];
		byte[] water = new byte[256];
		Vector2 info = _waterPlane is { } plane && plane.MaxX > plane.MinX && plane.MaxZ > plane.MinZ ? plane.InfoReciprocal : Vector2.Zero;
		_water!.WriteShippedWaterBlocks((buffer, name, values) => Set(layout, buffer, buffer == "cbOceanFFT" ? fft : water, name, values), SceneSeconds, info);
		fft.CopyTo(frameBlock);
		water.CopyTo(frameBlock[256..]);
		_inlandWaterBlocks.Unmap(0, null);
		if (!_inlandInfoReported)
		{
			_inlandInfoReported = true;
			if (_waterPlane is { } p && (p.MinX != 0f || p.MinZ != 0f))
			{
				Log.Omission("RO-WATER", "water.inland.infoorigin", $"shipped inland: the island's water-info block starts at ({p.MinX}, {p.MinZ}), but the shipped lookup is positionWS.xz * cWaterInfoCoord with no origin (functions_water.fxh:51), so the inland surfaces read it shifted by that origin");
			}
			Log.Omission("RO-WATER", "water.inland.causticsoffset", "shipped inland: cbOceanFFT.cWaterInfoDebugMode is 0, as in the engine: its only writer is a debug command (0x141c4d494 in the command handler 0x141c46150, int argument -> [[0x1462bc658]+0x44]); cbWater.cWaterCausticsOffset is the engine scroll of sub_141daaf70");
		}
	}

	private bool _inlandInfoReported;

	/// <summary>
	/// Diagnostic (<c>ISLAND_SHIPPED_DIAG=inlandflow</c>): reads back each cluster's raster and dilated flow map after the
	/// frame and prints how many texels carry a direction (|xy*2-1| &gt; 0.05) and a speed (a &gt; 0), so a river whose psRiver
	/// scroll, normals and foam all collapse (water_inland_water.fx:138-188, :665-700) can be traced to the map.
	/// </summary>
	internal void DumpInlandFlowMaps()
	{
		if (!ShippedDiag("inlandflow") || !_inlandFlowBuilt)
		{
			return;
		}
		for (int c = 0; c < _inlandClusters.Count; c++)
		{
			InlandCluster cluster = _inlandClusters[c];
			foreach ((string label, ID3D12Resource resource, ResourceStates state) in new[] { ("raster", cluster.Raster, ResourceStates.NonPixelShaderResource), ("flow", cluster.Flow, ResourceStates.PixelShaderResource | ResourceStates.NonPixelShaderResource) })
			{
				byte[] bytes = ReadBackSubresource(resource, 0, state, out uint pitch);
				int directed = 0, speed = 0;
				float maxA = 0f;
				for (int y = 0; y < cluster.Height; y++)
				{
					for (int x = 0; x < cluster.Width; x++)
					{
						int o = (int)(y * pitch) + (x * 4);
						float dx = (bytes[o] / 255f * 2f) - 1f, dz = (bytes[o + 1] / 255f * 2f) - 1f;
						if (MathF.Sqrt((dx * dx) + (dz * dz)) > 0.05f)
						{
							directed++;
						}
						if (bytes[o + 3] > 0)
						{
							speed++;
							maxA = MathF.Max(maxA, bytes[o + 3] / 255f);
						}
					}
				}
				byte[] image = new byte[cluster.Width * cluster.Height * 4];
				for (int y = 0; y < cluster.Height; y++)
				{
					for (int x = 0; x < cluster.Width; x++)
					{
						int o = (int)(y * pitch) + (x * 4), t = ((y * cluster.Width) + x) * 4;
						image[t] = bytes[o + 3];
						image[t + 1] = bytes[o + 2];
						image[t + 2] = bytes[o];
						image[t + 3] = 255;
					}
				}
				PngWriter.Write(Path.Combine(Path.GetTempPath(), $"inland-flow-{c}-{label}.png"), cluster.Width, cluster.Height, image);
				Console.WriteLine($"DIAG     inland flow cluster {c} {label}: {cluster.Width}x{cluster.Height}, {directed} texel(s) with a direction, {speed} with speed > 0 (max a {maxA:0.###})");
			}
		}
	}

	private void DisposeShippedInland()
	{
		foreach (InlandPass? pass in new[] { _inlandClearDepth, _inlandRiver, _inlandLake, _inlandFlowRaster })
		{
			pass?.Pipeline.Dispose();
			pass?.Root.Dispose();
		}
		_inlandDilate?.Pipeline.Dispose();
		_inlandExpand?.Pipeline.Dispose();
		DisposeShippedSkyCube();
		DisposeShippedInlandSsr();
		_inlandDilate?.Root.Dispose();
		_inlandExpand?.Root.Dispose();
		_inlandHeap?.Dispose();
		DisposeShippedWaterEffects();
		_inlandRtvHeap?.Dispose();
		_inlandVertices?.Dispose();
		_inlandIndices?.Dispose();
		_inlandObjectConstants?.Dispose();
		_inlandWaterBlocks?.Dispose();
		_inlandClusterConstants?.Dispose();
		_inlandNoiseTex?.Dispose();
		_inlandDuckweed?.Dispose();
		_inlandDuckweedNorm?.Dispose();
		foreach (InlandCluster cluster in _inlandClusters)
		{
			cluster.Raster.Dispose();
			cluster.Flow.Dispose();
			cluster.Temp.Dispose();
		}
	}

	private bool _inlandConstantsDumped;

	/// <summary>
	/// Diagnostic only: <c>ISLAND_SHIPPED_DIAG=inlandcb</c> decodes, once, every named field of the constant blocks the
	/// shipped inland draw binds (cbPerFrame, cbCamera, cbPerContext from the shared frame block; cbOceanFFT and cbWater
	/// from the inland water block; cbInlandWater for the first object) at the offsets of the inland effect's own RDEF.
	/// </summary>
	private void DumpInlandConstants()
	{
		if (_inlandConstantsDumped || !ShippedDiag("inlandcb") || _inlandBuffers == null || _shippedFrameConstants == null)
		{
			return;
		}
		_inlandConstantsDumped = true;
		int frameBase = (int)_frameIndex * _shippedFrameBytes;
		byte[] frame = _shippedFrameConstants.Map<byte>(0, _shippedFrameBytes * FrameCount).Slice(frameBase, _shippedFrameBytes).ToArray();
		_shippedFrameConstants.Unmap(0, null);
		byte[] water = _inlandWaterBlocks!.Map<byte>(0, InlandWaterBlockBytes * FrameCount).Slice((int)_frameIndex * InlandWaterBlockBytes, InlandWaterBlockBytes).ToArray();
		_inlandWaterBlocks.Unmap(0, null);
		byte[] objects = _inlandObjects.Count > 0 ? _inlandObjectConstants!.Map<byte>(0, InlandObjectBlockBytes).ToArray() : [];
		if (_inlandObjects.Count > 0)
		{
			_inlandObjectConstants!.Unmap(0, null);
		}
		(string Name, byte[] Bytes, int Offset)[] blocks =
		[
			("cbPerFrame", frame, 0), ("cbCamera", frame, 1024), ("cbPerContext", frame, 2816),
			("cbOceanFFT", water, 0), ("cbWater", water, 256), ("cbInlandWater", objects, 0),
		];
		foreach ((string name, byte[] bytes, int offset) in blocks)
		{
			if (!_inlandBuffers.TryGetValue(name, out DxbcShader.ConstantBuffer? buffer) || buffer.Variables == null)
			{
				Console.WriteLine($"DIAG     inland cb {name}: not in the inland effect's RDEF");
				continue;
			}
			foreach (DxbcShader.Variable variable in buffer.Variables)
			{
				if (variable.Size > 16 || offset + variable.Offset + variable.Size > bytes.Length)
				{
					continue;
				}
				float[] values = new float[variable.Size / 4];
				for (int i = 0; i < values.Length; i++)
				{
					values[i] = BitConverter.ToSingle(bytes, offset + variable.Offset + (i * 4));
				}
				Console.WriteLine(FormattableString.Invariant($"DIAG     inland cb {name}+0x{variable.Offset:X3} {variable.Name} = ({string.Join(", ", values.Select(v => v.ToString("G6", System.Globalization.CultureInfo.InvariantCulture)))})"));
			}
		}
	}
}

