using System.Buffers.Binary;
using System.Numerics;
using IslandEditor.Core.Games;
using IslandEditor.Core.Logging;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;
using IslandEditor.Rendering;
using IslandEditor.Viewer.Clusters;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace IslandEditor.Viewer;

/// <summary>
/// The distance-cluster pass on the game's own compiled shaders (no viewer HLSL):
/// <list type="bullet">
/// <item><c>distance_cluster.fx</c> (path at <c>0x1451fde20</c>) technique <c>DistanceCluster</c> draws the clusters;
/// <c>distance_cluster_atlas_packer.fx</c> (<c>0x14520a710</c>) technique <c>InsertAtlasTex</c> packs the atlas tiles.</item>
/// <item>Atlas size and tile from the defines <c>FUN_141d8a0f0</c> compiles the effect with: DCLUSTER_ATLAS_WIDTH
/// <c>[0x1451fd480]</c>, HEIGHT <c>[0x1451fd47c]</c>, PARTITION_SIZE <c>[0x1451fd478]</c> (verified 2026-12-02: 2048, 2048, 32).</item>
/// <item>Insert as <c>sub_141e725d0</c> does it (verified 2026-12-02): per mip m the packer writes compressed blocks into two
/// small scratch textures (one thread per 4x4 block, cbAtlasPacker = min/max UV, mip size <c>tile &gt;&gt; m</c>, flags 3 no
/// diffuse | 4 no gloss | 8 no metal), then each scratch mip is copied into the atlas at <c>((slot &amp; 63), (slot &gt;&gt; 6)) x
/// (tile &gt;&gt; m)</c>. The atlases are BC3 (diffuse + alpha) and BC1 (gloss + metal); the scratch formats are the block-sized
/// integer formats the shader's <c>uint4</c> packing implies (INFERRED: the engine's scratch creation is not traced).</item>
/// <item>Every root parameter is bound by the resource name the shipped bytecode declares at that register.</item>
/// </list>
/// </summary>
public sealed partial class Dx12Viewer
{
	private sealed class ClusterTechnique
	{
		public required ID3D12RootSignature Root { get; init; }
		public required ID3D12PipelineState Pipeline { get; init; }
		public required FxoTechnique Source { get; init; }
		public required Dictionary<(string Class, int Register, int Space), string> Names { get; init; }
		public required IReadOnlyDictionary<string, DxbcShader.ConstantBuffer> Buffers { get; init; }
		public (int X, int Y, int Z) Group { get; init; }
	}

	private ClusterTechnique? _clusterDraw;
	private ClusterTechnique? _clusterPack;
	private ID3D12Resource? _clusterDrawConstants;
	/// <summary>One root-CBV block: D3D12_CONSTANT_BUFFER_DATA_PLACEMENT_ALIGNMENT (an API rule, not an engine value).</summary>
	private static int ClusterDrawBlockBytes => (int)Vortice.Direct3D12.D3D12.ConstantBufferDataPlacementAlignment;
	private int _clusterDrawCapacity;
	private bool _clusterCapacityReported;
	private readonly List<ID3D12Resource> _clusterTransient = [];

	private static int ClusterAtlasWidth => (int)(EngineConstant.Dword(0x1451fd480, "DCLUSTER_ATLAS_WIDTH") ?? 0);
	private static int ClusterAtlasHeight => (int)(EngineConstant.Dword(0x1451fd47c, "DCLUSTER_ATLAS_HEIGHT") ?? 0);
	private static int ClusterTile => (int)(EngineConstant.Dword(0x1451fd478, "DCLUSTER_ATLAS_PARTITION_SIZE") ?? 0);

	/// <summary>Loads both shipped cluster techniques. A failure leaves the pass off (reported), never a stand-in.</summary>
	private void CreateClusterPipelines()
	{
		try
		{
			if (ShippedArchive is not { } source)
			{
				throw new InvalidOperationException("no game archive is open");
			}
			_clusterDraw = LoadClusterTechnique(source, EngineShaderPath(0x1451fde20, "DistanceClusterEffectPath"), "DistanceCluster", compute: false);
			_clusterPack = LoadClusterTechnique(source, EngineShaderPath(0x14520a710, "DistanceClusterAtlasPackerEffectPath"), "InsertAtlasTex", compute: true);
			if (ClusterAtlasWidth <= 0 || ClusterAtlasHeight <= 0 || ClusterTile <= 0)
			{
				throw new InvalidOperationException("DCLUSTER_ATLAS_WIDTH/HEIGHT/PARTITION_SIZE not read from Anno1800.exe 0x1451fd478..0x1451fd480");
			}
			Console.WriteLine($"cluster  shipped distance_cluster DistanceCluster + distance_cluster_atlas_packer InsertAtlasTex (packer group {_clusterPack.Group.X}x{_clusterPack.Group.Y}); atlas {ClusterAtlasWidth}x{ClusterAtlasHeight}, tile {ClusterTile} (FUN_141d8a0f0 defines)");
		}
		catch (Exception ex)
		{
			DisposeClusterTechniques();
			Log.Omission("RO-CLUSTER-PSO", "cluster.pso",
				$"distance clusters are off: the shipped distance_cluster / atlas packer techniques could not be created ({ex.Message.Trim()}); every prop stays on the per-instance path",
				Confidence.Unknown, "distance_cluster.fx:363-375");
		}
	}

	private ClusterTechnique LoadClusterTechnique(ArchiveGameDataSource source, string fx, string techniqueName, bool compute)
	{
		if (LoadSingleVariant(source, fx) is not { } loaded)
		{
			throw new InvalidOperationException($"no single shipped variant of {fx}");
		}
		FxoTechnique technique = loaded.Document.Techniques.FirstOrDefault(item => item.Name == techniqueName)
			?? throw new InvalidOperationException($"{Path.GetFileName(loaded.Path)} has no technique {techniqueName}");
		FxoPass pass = technique.Passes[0];
		ID3D12RootSignature root = _device.CreateRootSignature(ShippedPipelines.RootSignature(loaded.Document, technique));
		Dictionary<(string, int, int), string> names = [];
		Dictionary<string, DxbcShader.ConstantBuffer> buffers = new(StringComparer.Ordinal);
		(int, int, int) group = (0, 0, 0);
		foreach (string entry in compute ? [pass.ComputeShader] : new[] { pass.VertexShader, pass.PixelShader })
		{
			byte[] dxbc = loaded.Effect.Find(entry)?.Dxbc ?? throw new InvalidOperationException($"{techniqueName}: entry {entry} has no bytecode");
			(IReadOnlyList<DxbcShader.ConstantBuffer> cbs, IReadOnlyList<DxbcShader.Binding> bindings) = DxbcShader.ReadBindings(dxbc);
			foreach (DxbcShader.ConstantBuffer cb in cbs)
			{
				buffers.TryAdd(cb.Name, cb);
			}
			foreach (DxbcShader.Binding binding in bindings)
			{
				for (int i = 0; i < Math.Max(1, binding.BindCount); i++)
				{
					names.TryAdd((KindClass(binding.Kind), binding.BindPoint + i, binding.Space), binding.Name);
				}
			}
			if (compute)
			{
				group = DxbcShader.ReadThreadGroup(dxbc) ?? throw new InvalidOperationException($"{techniqueName}: no dcl_thread_group");
			}
		}
		ID3D12PipelineState pipeline;
		if (compute)
		{
			pipeline = _device.CreateComputePipelineState(new ComputePipelineStateDescription { RootSignature = root, ComputeShader = loaded.Effect.Find(pass.ComputeShader)!.Dxbc });
		}
		else
		{
			InputElementDescription[] layout = InputLayoutFromSignature(loaded.Effect.Find(pass.VertexShader)!.Dxbc!);
			pipeline = _device.CreateGraphicsPipelineState(ShippedPipelines.Pipeline(loaded.Document, loaded.Effect, pass, 0, root, layout, Format.R16G16B16A16_Float, FrameDepthFormat, _msaaSamples));
		}
		return new ClusterTechnique { Root = root, Pipeline = pipeline, Source = technique, Names = names, Buffers = buffers, Group = group };
	}

	/// <summary>The vertex layout as the shipped VS's input signature declares it: one element per input, packed in register order.</summary>
	private static InputElementDescription[] InputLayoutFromSignature(byte[] dxbc)
	{
		List<InputElementDescription> elements = [];
		uint offset = 0;
		foreach (DxbcShader.InputElement input in DxbcShader.ReadInputs(dxbc).Where(item => item.Semantic is not ("SV_VertexID" or "SV_InstanceID")).OrderBy(item => item.Register))
		{
			int components = System.Numerics.BitOperations.PopCount(input.Mask);
			// D3D_REGISTER_COMPONENT_TYPE: 1 uint32, 2 sint32, 3 float32.
			Format format = (input.ComponentType, components) switch
			{
				(1, 1) => Format.R32_UInt, (1, 2) => Format.R32G32_UInt, (1, 3) => Format.R32G32B32_UInt, (1, 4) => Format.R32G32B32A32_UInt,
				(2, 1) => Format.R32_SInt, (2, 2) => Format.R32G32_SInt, (2, 3) => Format.R32G32B32_SInt, (2, 4) => Format.R32G32B32A32_SInt,
				(3, 1) => Format.R32_Float, (3, 2) => Format.R32G32_Float, (3, 3) => Format.R32G32B32_Float, _ => Format.R32G32B32A32_Float,
			};
			elements.Add(new InputElementDescription(input.Semantic, (uint)input.Index, format, offset, 0));
			offset += (uint)(components * 4);
		}
		return [.. elements];
	}

	private static bool IsGlobalTable(FxoRootParameter parameter) =>
		parameter.Type == 0 && parameter.Raw.TryGetValue("TableType", out byte[]? tableType) && tableType.Length > 0 && tableType[0] == 0;

	private static string? RootDescriptorName(ClusterTechnique technique, FxoRootParameter parameter)
	{
		int register = parameter.Raw.TryGetValue("Register", out byte[]? raw) && raw.Length > 0 ? raw[0] : 0;
		int space = parameter.Raw.TryGetValue("Space", out byte[]? rawSpace) && rawSpace.Length > 0 ? rawSpace[0] : 0;
		string cls = parameter.Type switch { 2 => "cbv", 4 => "uav", _ => "srv" };
		return technique.Names.GetValueOrDefault((cls, register, space));
	}

	/// <summary>Descriptors of every non-global table of <paramref name="technique"/>, in root order.</summary>
	private static int TableDescriptors(ClusterTechnique technique) =>
		technique.Source.Parameters.Where(p => p.Type == 0 && !IsGlobalTable(p)).Sum(p => ShippedPipelines.RangeOffsets(p.Ranges).Width);

	/// <summary>Writes one technique's non-global tables at <paramref name="first"/>; <paramref name="write"/> fills a named slot (false = null view).</summary>
	private int WriteClusterTables(ClusterTechnique technique, CpuDescriptorHandle heapStart, uint increment, int first, Func<string, string, CpuDescriptorHandle, bool> write)
	{
		int next = first;
		foreach (FxoRootParameter parameter in technique.Source.Parameters.Where(p => p.Type == 0 && !IsGlobalTable(p)))
		{
			(int[] rangeOffsets, int width) = ShippedPipelines.RangeOffsets(parameter.Ranges);
			for (int r = 0; r < parameter.Ranges.Count; r++)
			{
				FxoDescriptorRange range = parameter.Ranges[r];
				string cls = RangeClass(range.Type);
				for (int i = 0; i < range.Count; i++)
				{
					CpuDescriptorHandle at = Handle(heapStart, increment, next + rangeOffsets[r] + i);
					string? name = technique.Names.GetValueOrDefault((cls, (int)range.BaseRegister + i, (int)range.Space));
					if (name != null && write(name, cls, at))
					{
						continue;
					}
					if (cls == "uav")
					{
						_device.CreateUnorderedAccessView(null, null, new UnorderedAccessViewDescription { Format = Format.R32_UInt, ViewDimension = UnorderedAccessViewDimension.Texture2D }, at);
					}
					else if (cls == "cbv")
					{
						_device.CreateConstantBufferView(null, at);
					}
					else
					{
						WriteNullTexture2DSrv(at);
					}
					if (name != null)
					{
						Log.NotFound("NF-CLUSTER-BINDING", "cluster.binding." + name, $"cluster: {technique.Source.Name} declares {name} ({cls} register {range.BaseRegister + i}), which the viewer has no resource for; bound as a null view");
					}
				}
			}
			next += width;
		}
		return next;
	}

	private void SetClusterConstant(ClusterTechnique technique, string buffer, Span<byte> block, string name, ReadOnlySpan<byte> value)
	{
		if (technique.Buffers.TryGetValue(buffer, out DxbcShader.ConstantBuffer? layout) && layout.Variables?.FirstOrDefault(item => item.Name == name) is { } variable)
		{
			value.CopyTo(block[variable.Offset..]);
		}
		else if (_clusterConstantMissing.Add(buffer + "." + name))
		{
			Log.NotFound("NF-CLUSTER-BINDING", "cluster.constant." + name, $"cluster: the shipped {buffer} declares no {name}; not written");
		}
	}

	private readonly HashSet<string> _clusterConstantMissing = new(StringComparer.Ordinal);

	private static byte[] Floats(params float[] values)
	{
		byte[] bytes = new byte[values.Length * 4];
		for (int i = 0; i < values.Length; i++)
		{
			BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(i * 4), values[i]);
		}
		return bytes;
	}

	private static byte[] UInts(params uint[] values)
	{
		byte[] bytes = new byte[values.Length * 4];
		for (int i = 0; i < values.Length; i++)
		{
			BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(i * 4), values[i]);
		}
		return bytes;
	}

	/// <summary>
	/// The atlases (BC3 diffuse+alpha, BC1 gloss+metal) packed tile by tile with the shipped InsertAtlasTex through two
	/// scratch textures, then the draw heap: the shared global tables and the DistanceCluster material table.
	/// </summary>
	private void BuildClusterAtlases()
	{
		if (_clusterAtlasKeys.Count == 0 || _clusterDraw == null || _clusterPack == null || _clusterMaterialBuffer == null)
		{
			return;
		}
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		int tile = ClusterTile, mips = ClusterAtlasMips, blocks = tile / 4;
		_clusterDiffAlpha = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None,
			ResourceDescription.Texture2D(Format.BC3_UNorm, (uint)ClusterAtlasWidth, (uint)ClusterAtlasHeight, 1, (ushort)mips), ResourceStates.CopyDest, null);
		_clusterGlossMetal = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None,
			ResourceDescription.Texture2D(Format.BC1_UNorm, (uint)ClusterAtlasWidth, (uint)ClusterAtlasHeight, 1, (ushort)mips), ResourceStates.CopyDest, null);
		ID3D12Resource scratchDiff = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None,
			ResourceDescription.Texture2D(Format.R32G32B32A32_UInt, (uint)blocks, (uint)blocks, 1, (ushort)mips, 1, 0, ResourceFlags.AllowUnorderedAccess), ResourceStates.UnorderedAccess, null);
		ID3D12Resource scratchGloss = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None,
			ResourceDescription.Texture2D(Format.R16G16B16A16_UInt, (uint)blocks, (uint)blocks, 1, (ushort)mips, 1, 0, ResourceFlags.AllowUnorderedAccess), ResourceStates.UnorderedAccess, null);

		// Kept until disposal: the load batch that records the packer may execute after this method returns.
		_clusterTransient.Add(scratchDiff);
		_clusterTransient.Add(scratchGloss);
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

		// Packer: one cbAtlasPacker block and one set of tables per (slot, mip); every descriptor is written before recording.
		int perDispatch = Math.Max(1, TableDescriptors(_clusterPack));
		int dispatches = _clusterAtlasKeys.Count * mips;
		int globals = ShippedGlobalSlots * FrameCount;
		_clusterPackerHeap = DescriptorHeapFactory.Create(_device, DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, (uint)(globals + (dispatches * perDispatch)), DescriptorHeapFlags.ShaderVisible);
		CpuDescriptorHandle packerStart = _clusterPackerHeap.GetCPUDescriptorHandleForHeapStart();
		WriteShippedGlobalTables(packerStart, globals, terrain: false);
		ID3D12Resource packerConstants = CreateUploadBuffer((ulong)(dispatches * ClusterDrawBlockBytes));
		_clusterTransient.Add(packerConstants);
		Span<byte> packerData = packerConstants.Map<byte>(0, dispatches * ClusterDrawBlockBytes);
		for (int slot = 0; slot < _clusterAtlasKeys.Count; slot++)
		{
			(int diffuse, int normal, int metallic) = _clusterAtlasKeys[slot];
			(ID3D12Resource? diffTex, ID3D12Resource? normalTex, ID3D12Resource? metalTex) = _clusterAtlasResources[slot];
			// sub_141e725d0: flags = 3 without a diffuse texture, |4 without gloss, |8 without metal.
			uint flags = (diffuse < 0 ? 3u : 0u) | (normal < 0 ? 4u : 0u) | (metallic < 0 ? 8u : 0u);
			for (int mip = 0; mip < mips; mip++)
			{
				int index = (slot * mips) + mip;
				Span<byte> block = packerData.Slice(index * ClusterDrawBlockBytes, ClusterDrawBlockBytes);
				block.Clear();
				uint size = (uint)(tile >> mip);
				// INFERRED: the viewer passes the full 0..1 UV range; the engine copies min/max UV from the material record
				// (arg3+0x60/+0x68), whose fill is not traced.
				SetClusterConstant(_clusterPack, "cbAtlasPacker", block, "cMinUV", Floats(0f, 0f));
				SetClusterConstant(_clusterPack, "cbAtlasPacker", block, "cMaxUV", Floats(1f, 1f));
				SetClusterConstant(_clusterPack, "cbAtlasPacker", block, "cMipSize", UInts(size, size));
				SetClusterConstant(_clusterPack, "cbAtlasPacker", block, "cFlags", UInts(flags));
				ulong cbAddress = packerConstants.GPUVirtualAddress + (ulong)(index * ClusterDrawBlockBytes);
				int m = mip;
				WriteClusterTables(_clusterPack, packerStart, increment, globals + (index * perDispatch), (name, cls, at) =>
				{
					switch (name)
					{
						case "cSrcTexDiffAlpha": WriteClusterSourceResource(diffTex, at); return true;
						case "cSrcTexGloss": WriteClusterSourceResource(normalTex, at); return true;
						case "cSrcTexMetal": WriteClusterSourceResource(metalTex, at); return true;
						case "cDstTexDiffAlpha": WriteScratchUav(scratchDiff, Format.R32G32B32A32_UInt, m, at); return true;
						case "cDstTexGlossMetal": WriteScratchUav(scratchGloss, Format.R16G16B16A16_UInt, m, at); return true;
						case "cbAtlasPacker": _device.CreateConstantBufferView(new ConstantBufferViewDescription(cbAddress, (uint)ClusterDrawBlockBytes), at); return true;
						default: return false;
					}
				});
			}
		}
		packerConstants.Unmap(0, null);

		using (Log.Time("init.distanceclusters.atlas"))
		{
			SubmitCopy(list =>
			{
				list.SetDescriptorHeaps(_clusterPackerHeap);
				list.SetComputeRootSignature(_clusterPack.Root);
				list.SetPipelineState(_clusterPack.Pipeline);
				GpuDescriptorHandle gpuStart = _clusterPackerHeap.GetGPUDescriptorHandleForHeapStart();
				foreach (ID3D12Resource resource in _clusterSourceResources)
				{
					list.ResourceBarrierTransition(resource, ResourceStates.PixelShaderResource, ResourceStates.AllShaderResource);
				}
				for (int slot = 0; slot < _clusterAtlasKeys.Count; slot++)
				{
					for (int mip = 0; mip < mips; mip++)
					{
						int index = (slot * mips) + mip;
						int next = globals + (index * perDispatch);
						for (int p = 0; p < _clusterPack.Source.Parameters.Count; p++)
						{
							FxoRootParameter parameter = _clusterPack.Source.Parameters[p];
							if (IsGlobalTable(parameter))
							{
								list.SetComputeRootDescriptorTable((uint)p, gpuStart);
							}
							else if (parameter.Type == 0)
							{
								list.SetComputeRootDescriptorTable((uint)p, Offset(gpuStart, increment, (uint)next));
								next += ShippedPipelines.RangeOffsets(parameter.Ranges).Width;
							}
							else if (parameter.Type == 2 && RootDescriptorName(_clusterPack, parameter) == "cbAtlasPacker")
							{
								list.SetComputeRootConstantBufferView((uint)p, packerConstants.GPUVirtualAddress + (ulong)(index * ClusterDrawBlockBytes));
							}
						}
						uint mipBlocks = (uint)Math.Max(1, (tile >> mip) / 4);
						list.Dispatch((mipBlocks + (uint)_clusterPack.Group.X - 1) / (uint)_clusterPack.Group.X, (mipBlocks + (uint)_clusterPack.Group.Y - 1) / (uint)_clusterPack.Group.Y, 1);
					}
					// The slot's blocks into the atlases (device vtable +0x138 in sub_141e725d0), mip by mip.
					list.ResourceBarrierTransition(scratchDiff, ResourceStates.UnorderedAccess, ResourceStates.CopySource);
					list.ResourceBarrierTransition(scratchGloss, ResourceStates.UnorderedAccess, ResourceStates.CopySource);
					for (int mip = 0; mip < mips; mip++)
					{
						uint size = (uint)(tile >> mip);
						uint mipBlocks = Math.Max(1u, size / 4);
						uint x = (uint)(slot & 63) * size, y = (uint)(slot >> 6) * size;
						Vortice.Mathematics.Box box = new(0, 0, 0, (int)mipBlocks, (int)mipBlocks, 1);
						list.CopyTextureRegion(new TextureCopyLocation(_clusterDiffAlpha, (uint)mip), x, y, 0, new TextureCopyLocation(scratchDiff, (uint)mip), box);
						list.CopyTextureRegion(new TextureCopyLocation(_clusterGlossMetal, (uint)mip), x, y, 0, new TextureCopyLocation(scratchGloss, (uint)mip), box);
					}
					list.ResourceBarrierTransition(scratchDiff, ResourceStates.CopySource, ResourceStates.UnorderedAccess);
					list.ResourceBarrierTransition(scratchGloss, ResourceStates.CopySource, ResourceStates.UnorderedAccess);
				}
				list.ResourceBarrierTransition(_clusterDiffAlpha, ResourceStates.CopyDest, ResourceStates.AllShaderResource);
				list.ResourceBarrierTransition(_clusterGlossMetal, ResourceStates.CopyDest, ResourceStates.AllShaderResource);
			});
		}

		// Draw heap: the frame's global tables, then DistanceCluster's material table by name.
		int drawSlots = globals + Math.Max(1, TableDescriptors(_clusterDraw));
		_clusterDrawHeap = DescriptorHeapFactory.Create(_device, DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, (uint)drawSlots, DescriptorHeapFlags.ShaderVisible);
		CpuDescriptorHandle drawStart = _clusterDrawHeap.GetCPUDescriptorHandleForHeapStart();
		WriteShippedGlobalTables(drawStart, globals, terrain: false);
		WriteClusterTables(_clusterDraw, drawStart, increment, globals, (name, cls, at) =>
		{
			switch (name)
			{
				case "cClusterMaterialBuffer":
					_device.CreateSrvNoted(_clusterMaterialBuffer, new ShaderResourceViewDescription
					{
						Format = Format.Unknown,
						ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Buffer,
						Shader4ComponentMapping = ShaderComponentMapping.Default,
						Buffer = new BufferShaderResourceView { NumElements = (uint)_clusterMaterialCount, StructureByteStride = 12 },
					}, at);
					return true;
				case "cClusterDiffAlphaTex": ShippedSrv(at, _clusterDiffAlpha); return true;
				case "cClusterGlossMetalTex": ShippedSrv(at, _clusterGlossMetal); return true;
				default: return false;
			}
		});
		Console.WriteLine($"cluster  atlas {ClusterAtlasWidth}x{ClusterAtlasHeight} BC3 + BC1, {mips} mip(s), {_clusterAtlasKeys.Count:N0} tile(s) packed by the shipped InsertAtlasTex through block scratch textures and copied in (sub_141e725d0)");
	}

	private void WriteScratchUav(ID3D12Resource texture, Format format, int mip, CpuDescriptorHandle handle) =>
		_device.CreateUnorderedAccessView(texture, null, new UnorderedAccessViewDescription
		{
			Format = format,
			ViewDimension = UnorderedAccessViewDimension.Texture2D,
			Texture2D = new Texture2DUnorderedAccessView { MipSlice = (uint)mip },
		}, handle);

	/// <summary>Draws every resident cluster in the band with the shipped DistanceCluster technique.</summary>
	private void DrawDistanceClusters(Matrix4x4 viewProjection, bool decalPass)
	{
		if (decalPass || !_clusterInitialised || _clusterDrawList.Count == 0 || _clusterDrawHeap == null || _clusterDraw == null)
		{
			return;
		}
		using (FrameStats.Stage("pass.opaque.clusters"))
		{
			float aspect = (float)_width / _height;
			WriteShippedFrameOnce(aspect, viewProjection);
			int needed = _clusterDrawList.Count;
			if (_clusterDrawConstants == null)
			{
				_clusterDrawCapacity = Math.Max(needed, _clusterStreaming?.ResidentClusters.Count() ?? needed) * 2;
				_clusterDrawConstants = CreateUploadBuffer((ulong)(_clusterDrawCapacity * ClusterDrawBlockBytes * FrameCount));
			}
			int count = Math.Min(needed, _clusterDrawCapacity);
			if (count < needed && !_clusterCapacityReported)
			{
				_clusterCapacityReported = true;
				Log.Omission("RO-CLUSTER", "cluster.capacity", $"cluster: {needed} cluster draw(s) this frame exceed the cbDistanceCluster capacity {_clusterDrawCapacity}; the rest are not drawn");
			}
			int frameBase = (int)_frameIndex * _clusterDrawCapacity * ClusterDrawBlockBytes;
			Span<byte> all = _clusterDrawConstants.Map<byte>(0, _clusterDrawCapacity * ClusterDrawBlockBytes * FrameCount);
			for (int i = 0; i < count; i++)
			{
				(ClusterMesh mesh, float alpha) = _clusterDrawList[i];
				Span<byte> block = all.Slice(frameBase + (i * ClusterDrawBlockBytes), ClusterDrawBlockBytes);
				block.Clear();
				SetClusterConstant(_clusterDraw, "cbDistanceCluster", block, "cClusterPositionWS", Floats(mesh.Centre.X, mesh.Centre.Y, mesh.Centre.Z));
				SetClusterConstant(_clusterDraw, "cbDistanceCluster", block, "cClusterAlpha", Floats(alpha));
				SetClusterConstant(_clusterDraw, "cbDistanceCluster", block, "cClusterScaleWS", Floats(mesh.Scale.X, mesh.Scale.Y, mesh.Scale.Z));
			}
			_clusterDrawConstants.Unmap(0, null);

			uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
			GpuDescriptorHandle heap = _clusterDrawHeap.GetGPUDescriptorHandleForHeapStart();
			ulong contextAddress = _shippedFrameConstants!.GPUVirtualAddress + (ulong)(((int)_frameIndex * _shippedFrameBytes) + 2816);
			_commandList.SetDescriptorHeaps(_clusterDrawHeap);
			_commandList.SetGraphicsRootSignature(_clusterDraw.Root);
			_commandList.SetPipelineState(_clusterDraw.Pipeline);
			_commandList.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
			int clusterParameter = -1;
			int next = ShippedGlobalSlots * FrameCount;
			for (int p = 0; p < _clusterDraw.Source.Parameters.Count; p++)
			{
				FxoRootParameter parameter = _clusterDraw.Source.Parameters[p];
				if (IsGlobalTable(parameter))
				{
					_commandList.SetGraphicsRootDescriptorTable((uint)p, Offset(heap, increment, (int)_frameIndex * ShippedGlobalSlots));
				}
				else if (parameter.Type == 0)
				{
					_commandList.SetGraphicsRootDescriptorTable((uint)p, Offset(heap, increment, next));
					next += ShippedPipelines.RangeOffsets(parameter.Ranges).Width;
				}
				else if (parameter.Type == 2)
				{
					string? name = RootDescriptorName(_clusterDraw, parameter);
					if (name == "cbDistanceCluster")
					{
						clusterParameter = p;
					}
					else
					{
						_commandList.SetGraphicsRootConstantBufferView((uint)p, contextAddress);
					}
				}
				else if (parameter.Type == 3)
				{
					_commandList.SetGraphicsRootShaderResourceView((uint)p, _emptyLightClusters!.GPUVirtualAddress);
				}
			}
			for (int i = 0; i < count; i++)
			{
				(ClusterMesh mesh, float _) = _clusterDrawList[i];
				if (!_clusterGpu.TryGetValue(mesh, out (ID3D12Resource Vb, ID3D12Resource Ib) gpu))
				{
					continue;
				}
				if (clusterParameter >= 0)
				{
					_commandList.SetGraphicsRootConstantBufferView((uint)clusterParameter, _clusterDrawConstants.GPUVirtualAddress + (ulong)(frameBase + (i * ClusterDrawBlockBytes)));
				}
				_commandList.IASetVertexBuffers(0, new VertexBufferView(gpu.Vb.GPUVirtualAddress, (uint)(mesh.VertexCount * 8), 8));
				_commandList.IASetIndexBuffer(gpu.Ib.GPUVirtualAddress, (uint)(mesh.IndexCount * 2), Format.R16_UInt);
				_commandList.DrawIndexedInstanced((uint)mesh.IndexCount, 1, 0, 0, 0);
				_clusterDrawnInstances += mesh.InstanceCount;
				_clusterDraws++;
			}
		}
	}

	private void DisposeClusterTechniques()
	{
		foreach (ClusterTechnique? technique in new[] { _clusterDraw, _clusterPack })
		{
			technique?.Pipeline.Dispose();
			technique?.Root.Dispose();
		}
		_clusterDraw = null;
		_clusterPack = null;
		_clusterDrawConstants?.Dispose();
		_clusterDrawConstants = null;
		foreach (ID3D12Resource resource in _clusterTransient)
		{
			resource.Dispose();
		}
		_clusterTransient.Clear();
	}
}
