using System.Buffers.Binary;
using System.Security.Cryptography;
using IslandEditor.Core.Games;
using IslandEditor.Core.Logging;
using IslandEditor.Formats.Effects;
using IslandEditor.Rendering;
using IslandEditor.Rendering.Passes;
using IslandEditor.Sequence;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace IslandEditor.Viewer.Passes;

/// <summary>
/// Eye adaptation as the engine runs it: the three shipped compute techniques of <c>eye_adaptation.fx</c>
/// (ComputePerTileHistograms -> MergeHistograms -> CalculateExposure) dispatched from the game's own compiled
/// <c>.fxo</c> variant over the frame's HDR scene colour. Nothing about the shaders is typed here:
/// <list type="bullet">
/// <item>the effect path is the exe's string at <c>0x1451ffee0</c>;</item>
/// <item>bytecode, root signatures and static samplers come from the variant matching the device globals;</item>
/// <item>every root parameter is bound by the resource NAME the bytecode's RDEF declares at that register;</item>
/// <item>tile edge = the per-tile shader's <c>dcl_thread_group</c> X, tiles per merge group = the merge shader's X,
/// bin count = <c>#define HISTOGRAM_NUM_BINS</c> of the shipped source;</item>
/// <item><c>cbHistogram</c> is written by variable name at the RDEF offsets, values from the
/// <c>CPostEffectManager</c> constructor (<see cref="EyeAdaptationSettings"/>).</item>
/// </list>
/// The shipped merge zeroes the merged histogram inside the shader (no separate clear), and that is what runs here.
/// </summary>
internal sealed class EyeAdaptationPass : IDisposable
{
	/// <summary>
	/// 0x141d9f240 (renderer.c:265781-265795): <c>iStack_88 = 0x140</c>, zero-filled, then
	/// <c>*puStack_78 = 0x3f800000</c> - 0x140 bytes = 80 floats = HISTOGRAM_VIS_OFFSET 16 + 64 bins.
	/// </summary>
	public const int ExposureBufferBytes = 0x140;

	private const ulong EffectPathAddress = 0x1451ffee0;

	private static readonly string[] TechniqueNames = ["ComputePerTileHistograms", "MergeHistograms", "CalculateExposure"];

	private sealed class Technique
	{
		public required string Name { get; init; }
		public required ID3D12RootSignature Root { get; init; }
		public required ID3D12PipelineState Pipeline { get; init; }
		public required FxoTechnique Source { get; init; }
		public required IReadOnlyList<DxbcShader.Binding> Bindings { get; init; }
		public required (int X, int Y, int Z) Group { get; init; }

		/// <summary>Heap slot of each descriptor-table root parameter (index = root parameter).</summary>
		public int[] TableStart { get; set; } = [];
	}

	public ID3D12Resource? ExposureBuffer { get; private set; }
	private ResourceStates _exposureBufferState = ResourceStates.Common;
	private ID3D12Resource? _perTileHistogramBuffer;
	private ResourceStates _perTileHistogramState = ResourceStates.Common;
	private ID3D12Resource? _mergedHistogramBuffer;
	private ResourceStates _mergedHistogramState = ResourceStates.Common;
	private ID3D12Resource? _constantsBuffer;
	private ID3D12DescriptorHeap? _heap;
	private Technique[]? _techniques;
	private IReadOnlyList<DxbcShader.Variable>? _cbHistogram;
	private int _bins, _tileEdge, _tilesPerGroup;
	private ID3D12Resource? _sceneColor;
	private int _width, _height;
	private bool _viewsReady;

	public ID3D12Resource? ExposureReadback { get; private set; }
	public bool Failed { get; private set; }
	public bool ExposureLogged { get; set; }
	public float ExposureValue { get; set; } = 1f;

	/// <summary>The device's global define test for choosing the shipped variant (set by the viewer).</summary>
	public Func<IReadOnlySet<string>, bool>? GlobalsMatch { get; set; }

	/// <summary>The cbHistogram settings, from the engine constructor (see <see cref="EyeAdaptationSettings"/>).</summary>
	public EyeAdaptationSettings Settings { get; } = EyeAdaptationSettings.Shipped;

	/// <summary>Creates the exposure buffer (first build only); the histogram buffers follow the shipped shaders' sizes.</summary>
	public void CreateBuffers(ID3D12Device device, int width, int height)
	{
		ExposureBuffer = device.CreateCommittedResource(
			new HeapProperties(HeapType.Default),
			HeapFlags.None,
			ResourceDescription.Buffer(ExposureBufferBytes, ResourceFlags.AllowUnorderedAccess, 0),
			// Buffers are always created in COMMON and promoted implicitly to COPY_DEST on first copy.
			ResourceStates.Common,
			null);
		_exposureBufferState = ResourceStates.Common;
	}

	private ID3D12Resource? _exposureInitialUpload;
	private bool _exposureInitialised;

	/// <summary>
	/// The engine's initial exposure buffer (0x141d9f240, FUN_1443d5968(0x140), "Posteffect exposure buffer"): 0x140 bytes,
	/// zero-filled, <c>[0] = 1.0f</c>. Written once, whether or not the compute chain ever runs: the bright pass and the
	/// combine multiply by <c>cExposureBuffer[0]</c> (posteffect_aa_bloom.fx:175-182, :407-414), so a never-written buffer
	/// (all 0) makes every frame black.
	/// </summary>
	private void InitialiseExposureBuffer(ID3D12Device device, ID3D12GraphicsCommandList commandList)
	{
		if (_exposureInitialised || ExposureBuffer == null)
		{
			return;
		}
		_exposureInitialised = true;
		_exposureInitialUpload = GpuUpload.CreateBuffer(device, ExposureBufferBytes);
		Span<float> values = _exposureInitialUpload.Map<float>(0, ExposureBufferBytes / sizeof(float));
		values.Clear();
		values[0] = 1f;
		_exposureInitialUpload.Unmap(0);
		_exposureBufferState = ResourceStates.Common;
		Transition(commandList, ExposureBuffer, ref _exposureBufferState, ResourceStates.CopyDest);
		commandList.CopyBufferRegion(ExposureBuffer, 0, _exposureInitialUpload, 0, ExposureBufferBytes);
		Transition(commandList, ExposureBuffer, ref _exposureBufferState, ResourceStates.AllShaderResource);
	}

	/// <summary>Records the scene target and creates the exposure readback (first build only).</summary>
	public void CreateViews(ID3D12Device device, int width, int height, ID3D12Resource sceneColor)
	{
		_sceneColor = sceneColor;
		_width = width;
		_height = height;
		_viewsReady = false;
		ExposureReadback = device.CreateCommittedResource(
			new HeapProperties(HeapType.Readback),
			HeapFlags.None,
			ResourceDescription.Buffer(sizeof(float), ResourceFlags.None, 0),
			ResourceStates.CopyDest,
			null);
	}

	/// <summary>
	/// A resize: the size-dependent buffers, cbHistogram and every descriptor are rebuilt on the next <see cref="Record"/>
	/// (called after the GPU is idle, so nothing in flight uses the old ones).
	/// </summary>
	public void Resize(ID3D12Device device, int width, int height, ID3D12Resource? sceneColor)
	{
		_sceneColor = sceneColor;
		_width = width;
		_height = height;
		_viewsReady = false;
	}

	/// <summary>Loads the shipped variant once: bytecode, root signatures, pipelines, bindings and sizes.</summary>
	private bool EnsureShipped(ID3D12Device device)
	{
		if (_techniques != null)
		{
			return true;
		}
		string effectPath = Dx12Viewer.EngineShaderPath(EffectPathAddress, "EyeAdaptationEffectPath");
		if (Dx12Viewer.ShippedArchive is not { } source || effectPath.Length == 0 || !source.TryFind(effectPath, out _))
		{
			return Fail($"no game archive or no {(effectPath.Length == 0 ? "effect path at 0x1451ffee0" : effectPath)}");
		}
		string hash2 = Convert.ToHexString(MD5.HashData(source.Read(effectPath)));
		Func<IReadOnlySet<string>, bool> match = GlobalsMatch ?? (_ => true);
		FxoFamily family = FxoFamily.Load(hash2, source.Paths, source.Read, path => FxoDocument.Read(source.Read(path), GameProfiles.Anno1800.FileDb, path), ShippedTerrainDefines.IndexPath(hash2), match);
		string? path = family.LocalSets.Select(set => set.Path).Order(StringComparer.Ordinal).FirstOrDefault();
		if (path == null)
		{
			return Fail($"no {effectPath} variant matches this device's globals ({family.Variants} kept)");
		}
		byte[] bytes = source.Read(path);
		FxoDocument document = FxoDocument.Read(bytes, GameProfiles.Anno1800.FileDb, path);
		FxoEffectFile effect = FxoEffect.Read(bytes);
		List<Technique> techniques = [];
		foreach (string name in TechniqueNames)
		{
			FxoTechnique? technique = document.Techniques.FirstOrDefault(item => item.Name == name);
			byte[]? dxbc = technique is { Passes.Count: > 0 } ? effect.Find(technique.Passes[0].ComputeShader)?.Dxbc : null;
			if (technique == null || dxbc == null || DxbcShader.ReadThreadGroup(dxbc) is not { } group)
			{
				return Fail($"{Path.GetFileName(path)} has no compute bytecode / thread group for technique {name}");
			}
			(IReadOnlyList<DxbcShader.ConstantBuffer> buffers, IReadOnlyList<DxbcShader.Binding> bindings) = DxbcShader.ReadBindings(dxbc);
			_cbHistogram ??= buffers.FirstOrDefault(item => item.Name == "cbHistogram")?.Variables;
			ID3D12RootSignature root = device.CreateRootSignature(ShippedPipelines.RootSignature(document, technique));
			ID3D12PipelineState pipeline = device.CreateComputePipelineState(new ComputePipelineStateDescription { RootSignature = root, ComputeShader = dxbc });
			techniques.Add(new Technique { Name = name, Root = root, Pipeline = pipeline, Source = technique, Bindings = bindings, Group = group });
		}
		_bins = (int)ShippedEffectDefaults.Define(effectPath, "HISTOGRAM_NUM_BINS") is var bins and > 0 ? bins : 0;
		_tileEdge = techniques[0].Group.X;
		_tilesPerGroup = techniques[1].Group.X;
		_techniques = [.. techniques];
		if (_bins <= 0 || _cbHistogram == null)
		{
			return Fail(_bins <= 0 ? "HISTOGRAM_NUM_BINS not read from the shipped source" : "the shipped bytecode declares no cbHistogram");
		}
		Console.WriteLine($"eye      shipped {Path.GetFileName(path)} ({effectPath}): {string.Join(" -> ", TechniqueNames)}; tile {_tileEdge}x{_tileEdge} (csPerTileHistogram numthreads), {_tilesPerGroup} tiles per merge group, {_bins} bins (HISTOGRAM_NUM_BINS); root signatures and bindings from the .fxo");
		return true;
	}

	private bool Fail(string reason)
	{
		Failed = true;
		Log.NotFound("NF-EYE-ADAPTATION", "eye.shipped", $"eye adaptation: {reason}; the compute chain does not run and cExposureBuffer[0] keeps the constructor's initial 1.0");
		return false;
	}

	/// <summary>The size-dependent half: histogram buffers, cbHistogram by RDEF name, and each technique's descriptor tables.</summary>
	private void BuildViews(ID3D12Device device)
	{
		int tilesX = (_width + _tileEdge - 1) / _tileEdge;
		int tilesY = (_height + _tileEdge - 1) / _tileEdge;
		_perTileHistogramBuffer?.Dispose();
		_perTileHistogramBuffer = device.CreateCommittedResource(
			new HeapProperties(HeapType.Default), HeapFlags.None,
			ResourceDescription.Buffer((ulong)(tilesX * tilesY * _bins * sizeof(uint)), ResourceFlags.AllowUnorderedAccess, 0),
			ResourceStates.Common, null);
		_perTileHistogramState = ResourceStates.Common;
		_mergedHistogramBuffer ??= device.CreateCommittedResource(
			new HeapProperties(HeapType.Default), HeapFlags.None,
			ResourceDescription.Buffer((ulong)(_bins * sizeof(uint)), ResourceFlags.AllowUnorderedAccess, 0),
			ResourceStates.Common, null);
		_mergedHistogramState = ResourceStates.Common;

		// cbHistogram: the upload of 0x141ee8780, written field by field at the offsets the shipped RDEF gives.
		// cDeltaTime carries the steady state (a still frame is the fixed point of the temporal blend).
		_constantsBuffer ??= GpuUpload.CreateBuffer(device, 256);
		byte[] cb = new byte[256];
		void U32(string name, uint value) { if (Offset(name) is { } at) BinaryPrimitives.WriteUInt32LittleEndian(cb.AsSpan(at), value); }
		void F32(string name, float value) { if (Offset(name) is { } at) BinaryPrimitives.WriteSingleLittleEndian(cb.AsSpan(at), value); }
		U32("cImageOffset", 0); // the crop rect origin (0x141d9f0b0); y follows at +4 and stays 0
		if (Offset("cImageSize") is { } size) { BinaryPrimitives.WriteUInt32LittleEndian(cb.AsSpan(size), (uint)_width); BinaryPrimitives.WriteUInt32LittleEndian(cb.AsSpan(size + 4), (uint)_height); }
		if (Offset("cNumTiles") is { } tiles) { BinaryPrimitives.WriteUInt32LittleEndian(cb.AsSpan(tiles), (uint)tilesX); BinaryPrimitives.WriteUInt32LittleEndian(cb.AsSpan(tiles + 4), (uint)tilesY); }
		F32("cHistogramMin", Settings.HistogramMin);
		F32("cHistogramRange", Settings.HistogramRange);
		F32("cHistogramFilterMin", Settings.HistogramFilterMin);
		F32("cHistogramFilterMax", Settings.HistogramFilterMax);
		F32("cMinExposure", Settings.MinExposure);
		F32("cMaxExposure", Settings.MaxExposure);
		U32("cProgressive", Settings.Progressive ? 1u : 0u);
		F32("cAdaptationSpeedUp", Settings.AdaptationSpeedUp);
		F32("cAdaptationSpeedDown", Settings.AdaptationSpeedDown);
		F32("cDeltaTime", float.PositiveInfinity);
		cb.CopyTo(_constantsBuffer.Map<byte>(0, 256));
		_constantsBuffer.Unmap(0, null);

		int total = _techniques!.Sum(t => t.Source.Parameters.Where(p => p.Type == 0).Sum(p => p.Ranges.Sum(r => (int)r.Count)));
		_heap?.Dispose();
		_heap = DescriptorHeapFactory.Create(device, DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, (uint)Math.Max(1, total), DescriptorHeapFlags.ShaderVisible);
		uint increment = device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle heapStart = _heap!.GetCPUDescriptorHandleForHeapStart();
		int next = 0;
		foreach (Technique technique in _techniques!)
		{
			technique.TableStart = new int[technique.Source.Parameters.Count];
			for (int p = 0; p < technique.Source.Parameters.Count; p++)
			{
				FxoRootParameter parameter = technique.Source.Parameters[p];
				if (parameter.Type != 0)
				{
					continue;
				}
				technique.TableStart[p] = next;
				(int[] rangeOffsets, int tableWidth) = IslandEditor.Viewer.ShippedPipelines.RangeOffsets(parameter.Ranges);
				for (int r = 0; r < parameter.Ranges.Count; r++)
				{
					FxoDescriptorRange range = parameter.Ranges[r];
					for (int i = 0; i < range.Count; i++)
					{
						CpuDescriptorHandle at = heapStart;
						at.Ptr += (nuint)(increment * (uint)(technique.TableStart[p] + rangeOffsets[r] + i));
						WriteDescriptor(device, technique, (DescriptorRangeType)range.Type, (int)range.BaseRegister + i, at, tilesX * tilesY);
					}
				}
				next = technique.TableStart[p] + tableWidth;
			}
		}
		_viewsReady = true;
		Console.WriteLine($"eye      views for {_width}x{_height}: per-tile histogram {tilesX}x{tilesY} tiles x {_bins} bins, {next} descriptor(s) placed by the shipped root signatures");
	}

	private int? Offset(string name) => _cbHistogram?.FirstOrDefault(item => item.Name == name)?.Offset;

	/// <summary>The named resource the technique's bytecode declares at (kind, register).</summary>
	private static string? NameAt(Technique technique, DescriptorRangeType type, int register)
	{
		string[] kinds = type switch
		{
			DescriptorRangeType.ConstantBufferView => ["cbuffer"],
			DescriptorRangeType.UnorderedAccessView => ["uav"],
			_ => ["texture", "structured", "tbuffer", "byteaddress"],
		};
		return technique.Bindings.FirstOrDefault(item => kinds.Contains(item.Kind) && register >= item.BindPoint && register < item.BindPoint + Math.Max(1, item.BindCount))?.Name;
	}

	private void WriteDescriptor(ID3D12Device device, Technique technique, DescriptorRangeType type, int register, CpuDescriptorHandle at, int tiles)
	{
		string? name = NameAt(technique, type, register);
		switch (name)
		{
			case "cbHistogram":
				device.CreateConstantBufferView(new ConstantBufferViewDescription(_constantsBuffer!.GPUVirtualAddress, 256), at);
				break;
			case "cImageTex":
				device.CreateSrvNoted(_sceneColor, null, at);
				break;
			case "cPerTileHistogramsIn":
				device.CreateSrvNoted(_perTileHistogramBuffer, StructuredView(tiles * _bins), at);
				break;
			case "cMergedHistogramIn":
				device.CreateSrvNoted(_mergedHistogramBuffer, StructuredView(_bins), at);
				break;
			case "cPerTileHistogramsOut":
				device.CreateUnorderedAccessView(_perTileHistogramBuffer, null, StructuredUav(tiles * _bins), at);
				break;
			case "cMergedHistogramOut":
				device.CreateUnorderedAccessView(_mergedHistogramBuffer, null, StructuredUav(_bins), at);
				break;
			case "cExposureOut":
				device.CreateUnorderedAccessView(ExposureBuffer, null, StructuredUav(ExposureBufferBytes / sizeof(float)), at);
				break;
			default:
				// A slot of the shared root signature this technique's bytecode does not read: a null view of the range's type.
				if (type == DescriptorRangeType.UnorderedAccessView)
				{
					device.CreateUnorderedAccessView(null, null, StructuredUav(1), at);
				}
				else if (type == DescriptorRangeType.ConstantBufferView)
				{
					device.CreateConstantBufferView(null, at);
				}
				else
				{
					device.CreateSrvNoted(null, StructuredView(1), at);
				}
				if (name != null)
				{
					Log.NotFound("NF-EYE-ADAPTATION", "eye.binding." + name, $"eye adaptation: {technique.Name} declares {name} ({type} register {register}), which the viewer has no resource for; bound as a null view");
				}
				break;
		}
	}

	internal static ShaderResourceViewDescription StructuredView(int elements)
	{
		return new ShaderResourceViewDescription
		{
			Format = Format.Unknown,
			ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Buffer,
			Shader4ComponentMapping = 5768, // D3D12_DEFAULT_SHADER_4_COMPONENT_MAPPING
			Buffer = new BufferShaderResourceView
			{
				FirstElement = 0,
				NumElements = (uint)elements,
				StructureByteStride = sizeof(float),
				Flags = BufferShaderResourceViewFlags.None,
			},
		};
	}

	private static UnorderedAccessViewDescription StructuredUav(int elements)
	{
		return new UnorderedAccessViewDescription
		{
			Format = Format.Unknown,
			ViewDimension = Vortice.Direct3D12.UnorderedAccessViewDimension.Buffer,
			Buffer = new BufferUnorderedAccessView
			{
				FirstElement = 0,
				NumElements = (uint)elements,
				StructureByteStride = sizeof(float),
				CounterOffsetInBytes = 0,
				Flags = BufferUnorderedAccessViewFlags.None,
			},
		};
	}

	/// <summary>Binds every root parameter of <paramref name="technique"/>: tables from the heap, root CBVs to cbHistogram.</summary>
	private void Bind(ID3D12GraphicsCommandList commandList, Technique technique)
	{
		commandList.SetComputeRootSignature(technique.Root);
		commandList.SetPipelineState(technique.Pipeline);
		uint increment = commandList.GetDevice<ID3D12Device>().GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		GpuDescriptorHandle heap = _heap!.GetGPUDescriptorHandleForHeapStart();
		for (int p = 0; p < technique.Source.Parameters.Count; p++)
		{
			FxoRootParameter parameter = technique.Source.Parameters[p];
			if (parameter.Type == 0)
			{
				GpuDescriptorHandle at = heap;
				at.Ptr += (ulong)(increment * (uint)technique.TableStart[p]);
				commandList.SetComputeRootDescriptorTable((uint)p, at);
			}
			else if (parameter.Type == 2)
			{
				commandList.SetComputeRootConstantBufferView((uint)p, _constantsBuffer!.GPUVirtualAddress);
			}
		}
	}

	public void Record(ID3D12Device device, ID3D12GraphicsCommandList commandList, int width, int height, ID3D12Resource? sceneColor, ref ResourceStates sceneColorState)
	{
		InitialiseExposureBuffer(device, commandList);
		if (Failed || sceneColor == null || ExposureBuffer == null || !EnsureShipped(device))
		{
			return;
		}
		if (!_viewsReady || !ReferenceEquals(sceneColor, _sceneColor) || width != _width || height != _height)
		{
			_sceneColor = sceneColor;
			_width = width;
			_height = height;
			BuildViews(device);
		}
		// Buffers decay to COMMON when the ExecuteCommandLists that last used them completes, so every
		// buffer this pass tracks starts the frame in COMMON.
		_exposureBufferState = ResourceStates.Common;
		_perTileHistogramState = ResourceStates.Common;
		_mergedHistogramState = ResourceStates.Common;

		try
		{
			int tilesX = (width + _tileEdge - 1) / _tileEdge;
			int tilesY = (height + _tileEdge - 1) / _tileEdge;
			Technique perTile = _techniques![0], merge = _techniques[1], exposure = _techniques[2];
			commandList.SetDescriptorHeaps(_heap!);

			// The histogram reads the scene target as a non-pixel resource.
			Transition(commandList, sceneColor, ref sceneColorState, ResourceStates.NonPixelShaderResource);

			// ComputePerTileHistograms: one group per tile of the image rect (0x141d9f0b0).
			Transition(commandList, _perTileHistogramBuffer!, ref _perTileHistogramState, ResourceStates.UnorderedAccess);
			Bind(commandList, perTile);
			commandList.Dispatch((uint)tilesX, (uint)tilesY, 1);
			commandList.ResourceBarrierUnorderedAccessView(_perTileHistogramBuffer!);

			// MergeHistograms: ceil(numTiles / tiles-per-group) groups (141ee8b39); the shader zeroes the merged histogram itself.
			Transition(commandList, _perTileHistogramBuffer!, ref _perTileHistogramState, ResourceStates.NonPixelShaderResource);
			Transition(commandList, _mergedHistogramBuffer!, ref _mergedHistogramState, ResourceStates.UnorderedAccess);
			Bind(commandList, merge);
			commandList.Dispatch((uint)((tilesX * tilesY + _tilesPerGroup - 1) / _tilesPerGroup), 1, 1);
			commandList.ResourceBarrierUnorderedAccessView(_mergedHistogramBuffer!);

			// CalculateExposure: one thread writes cExposureOut[0].
			Transition(commandList, _mergedHistogramBuffer!, ref _mergedHistogramState, ResourceStates.NonPixelShaderResource);
			Transition(commandList, ExposureBuffer, ref _exposureBufferState, ResourceStates.UnorderedAccess);
			Bind(commandList, exposure);
			commandList.Dispatch(1, 1, 1);

			// The post combine reads cExposureBuffer in its PIXEL shader, so it must be readable by every stage.
			Transition(commandList, ExposureBuffer, ref _exposureBufferState, ResourceStates.AllShaderResource);
			Transition(commandList, sceneColor, ref sceneColorState, ResourceStates.PixelShaderResource);
		}
		catch (Exception ex)
		{
			Failed = true;
			Console.WriteLine($"RenderOmission  eye adaptation: the compute chain could not run ({ex.Message}); cUseEyeAdaptation stays 0 and cExposureBuffer[0] keeps the constructor's initial 1.0");
		}
	}

	/// <summary>Records the copy of <c>cExposureBuffer[0]</c> into the readback buffer.</summary>
	public void RecordExposureCopy(ID3D12GraphicsCommandList commandList)
	{
		_exposureBufferState = ResourceStates.Common;
		Transition(commandList, ExposureBuffer!, ref _exposureBufferState, ResourceStates.CopySource);
		commandList.CopyBufferRegion(ExposureReadback, 0, ExposureBuffer, 0, sizeof(float));
		Transition(commandList, ExposureBuffer!, ref _exposureBufferState, ResourceStates.NonPixelShaderResource);
	}

	private static void Transition(ID3D12GraphicsCommandList commandList, ID3D12Resource resource, ref ResourceStates state, ResourceStates next)
	{
		if (state == next)
		{
			return;
		}
		commandList.ResourceBarrierTransition(resource, state, next);
		state = next;
	}

	public void Dispose()
	{
		_exposureInitialUpload?.Dispose();
		foreach (Technique technique in _techniques ?? [])
		{
			technique.Pipeline.Dispose();
			technique.Root.Dispose();
		}
		_heap?.Dispose();
		_constantsBuffer?.Dispose();
		ExposureBuffer?.Dispose();
		_perTileHistogramBuffer?.Dispose();
		_mergedHistogramBuffer?.Dispose();
		ExposureReadback?.Dispose();
	}
}
