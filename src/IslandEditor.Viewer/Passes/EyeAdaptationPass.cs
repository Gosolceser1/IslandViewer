using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Dxc;

namespace IslandEditor.Viewer.Passes;

/// <summary>
/// Eye adaptation (docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md): the three shipped compute techniques of
/// <c>eye_adaptation.fx</c> dispatched over the frame's own HDR scene colour target. This class owns
/// the exposure / histogram buffers, cbHistogram, the descriptor heap, the root signature, the four
/// PSOs and the 4-byte readback; the viewer seeds the exposure buffer, binds it into the post chain
/// and reads it back once per screenshot.
/// </summary>
internal sealed class EyeAdaptationPass : IDisposable
{
	/// <summary>
	/// 0x141d9f240 (renderer.c:265781-265795): <c>iStack_88 = 0x140</c>, zero-filled, then
	/// <c>*puStack_78 = 0x3f800000</c> - 0x140 bytes = 80 floats = HISTOGRAM_VIS_OFFSET 16 + 64 bins.
	/// </summary>
	public const int ExposureBufferBytes = 0x140;

	public ID3D12Resource? ExposureBuffer { get; private set; }
	private ResourceStates _exposureBufferState = ResourceStates.Common;
	private ID3D12Resource? _perTileHistogramBuffer;
	private ResourceStates _perTileHistogramState = ResourceStates.Common;
	private ID3D12Resource? _mergedHistogramBuffer;
	private ResourceStates _mergedHistogramState = ResourceStates.Common;
	private ID3D12Resource? _constantsBuffer;
	private ID3D12DescriptorHeap? _heap;
	private ID3D12RootSignature? _rootSignature;
	private ID3D12PipelineState? _perTilePipeline;
	private ID3D12PipelineState? _mergePipeline;
	private ID3D12PipelineState? _clearPipeline;
	private ID3D12PipelineState? _exposurePipeline;
	public ID3D12Resource? ExposureReadback { get; private set; }
	public bool Failed { get; private set; }
	public bool ExposureLogged { get; set; }
	public float ExposureValue { get; set; } = 1f;

	/// <summary>
	/// The cbHistogram settings, from the engine constructor (see <see cref="EyeAdaptationSettings"/>).
	/// </summary>
	public EyeAdaptationSettings Settings { get; } = EyeAdaptationSettings.Shipped;

	/// <summary>
	/// Reference-only shader transcription; it is not compiled or dispatched while the engine's
	/// histogram parameters remain unknown. The <c>cbHistogram</c> block of
	/// <c>data/shaders/fx/eye_adaptation.fx:9-30</c>, byte for byte,
	/// plus the shipped constants of <c>include/constants_eye_adaptation.fxh:10-17</c> and the two
	/// binning helpers (:52-64). The engine uploads exactly 64 bytes
	/// (<c>0x141ee8a31 MOV R8D,0x40</c>, docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md 3.3), which is what three
	/// <c>uint2</c> pairs plus ten scalars pack to.
	///
	/// <para>
	/// The three techniques are compiled from three sources instead of one effect: each technique
	/// uses exactly one input and one output, and the same buffer is a UAV in one technique and an
	/// SRV in the next (the per-tile histogram, the merged histogram). Declaring them at <c>t0/u0</c>
	/// per source lets one 18-DWORD root signature bind only what the running technique touches, so
	/// no descriptor is ever bound in a state the current dispatch would not allow.
	/// </para>
	/// </summary>
	private const string EyeHistogramBlock = """
		cbuffer Histogram : register(b0)
		{
			uint2 cImageOffset;
			uint2 cImageSize;
			uint2 cNumTiles;
			float cHistogramMin;
			float cHistogramRange;
			float cHistogramFilterMin;
			float cHistogramFilterMax;
			float cMinExposure;
			float cMaxExposure;
			int   cProgressive;
			float cAdaptationSpeedUp;
			float cAdaptationSpeedDown;
			float cDeltaTime;
		};

		#define HISTOGRAM_NUM_BINS 64
		#define HISTOGRAM_TILE_SIZE 32
		#define NUM_TILES_PER_GROUP 1024
		#define LUMINANCE_CHANNEL_WEIGHTS float3(0.299, 0.587, 0.114)

		float GetLuminance(float3 col)
		{
			return dot(col, LUMINANCE_CHANNEL_WEIGHTS);
		}

		uint GetHistogramBin(float3 col)
		{
			float logLuminance = log2(GetLuminance(col));
			uint bin = uint(float(HISTOGRAM_NUM_BINS) * saturate((logLuminance - cHistogramMin) / cHistogramRange));
			return min(bin, HISTOGRAM_NUM_BINS - 1);
		}
		""";

	/// <summary>
	/// Technique <c>ComputePerTileHistograms</c> (<c>eye_adaptation.fx:517-524</c>) ->
	/// <c>csPerTileHistogram</c> (:68-123). One group per 32x32 tile of the image rect; every thread
	/// adds its pixel's bin to a 64-entry <c>groupshared</c> histogram, thread 0 writes the tile out.
	/// <para>
	/// One deviation from :61-64: the shipped <c>return min(bin, HISTOGRAM_NUM_BINS)</c> can return
	/// 64 for a sample at or above <c>cHistogramMin + cHistogramRange</c>, which indexes one past the
	/// 64-bin groupshared array; the clamp above returns 63 instead (docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md 4.4).
	/// </para>
	/// </summary>
	private const string EyePerTileShaderSource = EyeHistogramBlock + "\n" + """
		Texture2D cImageTex : register(t0);
		RWStructuredBuffer<uint> cPerTileHistogramsOut : register(u0);

		groupshared uint histogram[HISTOGRAM_NUM_BINS];

		[numthreads(HISTOGRAM_TILE_SIZE, HISTOGRAM_TILE_SIZE, 1)]
		void csPerTileHistogram(uint3 dtID : SV_DispatchThreadID, uint3 gtID : SV_GroupThreadID, uint3 gID : SV_GroupID)
		{
			uint localIndex = gtID.x + gtID.y * HISTOGRAM_TILE_SIZE;
			uint tileIndex  = gID.x  + gID.y  * cNumTiles.x;

			if (localIndex == 0)
			{
				for (uint i = 0; i < HISTOGRAM_NUM_BINS; ++i)
				{
					histogram[i] = 0;
				}
			}

			GroupMemoryBarrierWithGroupSync();

			if (dtID.x < cImageSize.x && dtID.y < cImageSize.y)
			{
				int2 pixelCoords = int2(cImageOffset + dtID.xy);
				float3 pixelColor = cImageTex.Load(int3(pixelCoords, 0)).rgb;
				uint bin = GetHistogramBin(pixelColor);
				InterlockedAdd(histogram[bin], 1);
			}

			GroupMemoryBarrierWithGroupSync();

			if (localIndex == 0)
			{
				uint baseIndex = HISTOGRAM_NUM_BINS * tileIndex;

				for (uint j = 0; j < HISTOGRAM_NUM_BINS; ++j)
				{
					cPerTileHistogramsOut[baseIndex + j] = histogram[j];
				}
			}
		}
		""";

	/// <summary>
	/// Technique <c>MergeHistograms</c> (<c>eye_adaptation.fx:527-534</c>) -> <c>csMergeHistograms</c>
	/// (:127-149) and the one-dispatch zero fill that replaces its in-shader init.
	/// <para>
	/// :129-136 zeroes <c>cMergedHistogramOut</c> in thread 0 of <b>every</b> group, and the engine
	/// dispatches <c>ceil(numTiles/1024)</c> groups (<c>141ee8b39</c>). At 3840x2160 the tile grid is
	/// 120x68 = 8160 tiles, i.e. 8 groups, so the shipped init races the accumulation of the other
	/// seven groups. The viewer zeroes the buffer with <c>csClearMergedHistogram</c> before the
	/// dispatch and keeps the accumulation of :140-147 verbatim.
	/// </para>
	/// </summary>
	private const string EyeMergeShaderSource = EyeHistogramBlock + "\n" + """
		StructuredBuffer<uint> cPerTileHistogramsIn : register(t0);
		RWStructuredBuffer<uint> cMergedHistogramOut : register(u0);

		[numthreads(NUM_TILES_PER_GROUP, 1, 1)]
		void csMergeHistograms(uint3 dtID : SV_DispatchThreadID)
		{
			if (dtID.x < (cNumTiles.x * cNumTiles.y))
			{
				for (uint i = 0; i < HISTOGRAM_NUM_BINS; ++i)
				{
					InterlockedAdd(cMergedHistogramOut[i], cPerTileHistogramsIn[dtID.x * HISTOGRAM_NUM_BINS + i]);
				}
			}
		}

		[numthreads(HISTOGRAM_NUM_BINS, 1, 1)]
		void csClearMergedHistogram(uint3 dtID : SV_DispatchThreadID)
		{
			cMergedHistogramOut[dtID.x] = 0;
		}
		""";

	/// <summary>
	/// Technique <c>CalculateExposure</c> (<c>eye_adaptation.fx:537-544</c>) ->
	/// <c>csCalculateExposure</c> (:153-250), the VISUALIZE_HISTOGRAM blocks removed (the define is
	/// commented out at <c>constants_eye_adaptation.fxh:24</c>). One thread: walk the 64 bins, drop
	/// <c>cHistogramFilterMin</c> of the samples from the dark end, keep at most
	/// <c>cHistogramFilterMax</c> of the rest, average the bin centres, then
	/// <c>clamp(0.18 / exp2(avg), cMinExposure, cMaxExposure)</c>.
	/// </summary>
	private const string EyeExposureShaderSource = EyeHistogramBlock + "\n" + """
		StructuredBuffer<uint> cMergedHistogramIn : register(t0);
		RWStructuredBuffer<float> cExposureOut : register(u0);

		[numthreads(1, 1, 1)]
		void csCalculateExposure()
		{
			const uint numSamples = cImageSize.x * cImageSize.y;

			uint filterSamplesMin = uint(round(float(numSamples) * cHistogramFilterMin));
			uint filterSamplesMax = uint(round(float(numSamples) * cHistogramFilterMax));

			const float binDelta = cHistogramRange / float(HISTOGRAM_NUM_BINS);

			float avgLogLuminance = 0.0;
			uint  numUsedSamples = 0;

			for (uint i = 0; i < HISTOGRAM_NUM_BINS; ++i)
			{
				uint binSamples = cMergedHistogramIn[i];
				uint minimum = min(binSamples, filterSamplesMin);

				binSamples -= minimum;

				filterSamplesMin -= minimum;
				filterSamplesMax -= minimum;

				binSamples = min(binSamples, filterSamplesMax);

				filterSamplesMax -= binSamples;

				numUsedSamples += binSamples;

				float binAverage = cHistogramMin + (float(i) + 0.5) * binDelta;

				avgLogLuminance += binAverage * float(binSamples);
			}

			avgLogLuminance *= 1.0 / max(float(numUsedSamples), 1.0);

			// eye_adaptation.fx:219 `const float targetLuminance = 0.18;` - the shipped shader's value,
			// not a viewer choice (also used at :248).
			const float targetLuminance = 0.18;

			float exposure = targetLuminance / (exp2(avgLogLuminance));

			exposure = clamp(exposure, cMinExposure, cMaxExposure);

			if (cProgressive)
			{
				float lastExposure = cExposureOut[0];
				float adaptSpeed   = (exposure > lastExposure) ? cAdaptationSpeedDown : cAdaptationSpeedUp;

				exposure = lastExposure + (exposure - lastExposure) * (1.0 - exp(-cDeltaTime * adaptSpeed));
			}

			cExposureOut[0] = exposure;
		}
		""";

	/// <summary>One root signature binds every eye dispatch (see <see cref="CreatePipelines"/>).</summary>
	public void CreateRootSignature(ID3D12Device device)
	{
		RootSignatureDescription1 eyeRootDescription = new(
			RootSignatureFlags.None,
			[
				new RootParameter1(RootParameterType.ConstantBufferView, new RootDescriptor1(0, 0), ShaderVisibility.All),
				new RootParameter1(new RootDescriptorTable1([new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 1, 0, 0, 0, DescriptorRangeFlags.None)]), ShaderVisibility.All),
				new RootParameter1(new RootDescriptorTable1([new DescriptorRange1(DescriptorRangeType.UnorderedAccessView, 1, 0, 0, 0, DescriptorRangeFlags.None)]), ShaderVisibility.All),
			],
			[]);
		_rootSignature = device.CreateRootSignature(eyeRootDescription);
	}

	public void CreatePipelines(ID3D12Device device)
	{
		ComputePipelineStateDescription eyeDescription = new()
		{
			RootSignature = _rootSignature,
			ComputeShader = Dx12Viewer.CompileShader(DxcShaderStage.Compute, "csPerTileHistogram", EyePerTileShaderSource, "EyeAdaptation.hlsl"),
		};
		_perTilePipeline = device.CreateComputePipelineState(eyeDescription);
		eyeDescription.ComputeShader = Dx12Viewer.CompileShader(DxcShaderStage.Compute, "csMergeHistograms", EyeMergeShaderSource, "EyeAdaptation.hlsl");
		_mergePipeline = device.CreateComputePipelineState(eyeDescription);
		eyeDescription.ComputeShader = Dx12Viewer.CompileShader(DxcShaderStage.Compute, "csClearMergedHistogram", EyeMergeShaderSource, "EyeAdaptation.hlsl");
		_clearPipeline = device.CreateComputePipelineState(eyeDescription);
		eyeDescription.ComputeShader = Dx12Viewer.CompileShader(DxcShaderStage.Compute, "csCalculateExposure", EyeExposureShaderSource, "EyeAdaptation.hlsl");
		_exposurePipeline = device.CreateComputePipelineState(eyeDescription);
	}

	/// <summary>Creates the exposure, per-tile and merged histogram buffers (first build only).</summary>
	public void CreateBuffers(ID3D12Device device, int width, int height)
	{
		ExposureBuffer = device.CreateCommittedResource(
			new HeapProperties(HeapType.Default),
			HeapFlags.None,
			ResourceDescription.Buffer(ExposureBufferBytes, ResourceFlags.AllowUnorderedAccess, 0),
			// Buffers are always created in COMMON (the runtime ignored COPY_DEST, d3d12:1328) and are
			// promoted implicitly to COPY_DEST on first copy; the tracked state says the same.
			ResourceStates.Common,
			null);
		_exposureBufferState = ResourceStates.Common;

		int tilesX = (width + 31) / 32;
		int tilesY = (height + 31) / 32;
		_perTileHistogramBuffer = device.CreateCommittedResource(
			new HeapProperties(HeapType.Default),
			HeapFlags.None,
			ResourceDescription.Buffer((ulong)(tilesX * tilesY * 64 * sizeof(uint)), ResourceFlags.AllowUnorderedAccess, 0),
			ResourceStates.Common,
			null);
		_perTileHistogramState = ResourceStates.Common;
		_mergedHistogramBuffer = device.CreateCommittedResource(
			new HeapProperties(HeapType.Default),
			HeapFlags.None,
			ResourceDescription.Buffer(64 * sizeof(uint), ResourceFlags.AllowUnorderedAccess, 0),
			ResourceStates.Common,
			null);
		_mergedHistogramState = ResourceStates.Common;
	}

	/// <summary>Creates cbHistogram, the eye descriptor heap and the exposure readback (first build only).</summary>
	public void CreateViews(ID3D12Device device, int width, int height, ID3D12Resource sceneColor)
	{
		int tilesX = (width + 31) / 32;
		int tilesY = (height + 31) / 32;
		// cbHistogram, byte for byte the upload of 0x141ee8780 (MOV R8D,0x40): the crop rect and
		// tile grid from 0x141d9f0b0, then the nine constructor constants; cDeltaTime carries the
		// steady-state statement of docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md §4.7 (a still frame is the
		// fixed point of the temporal blend, so 1-exp(-dt*speed) = 1). The CBV itself is padded
		// to D3D12_CONSTANT_BUFFER_DATA_PLACEMENT_ALIGNMENT (256 B); the shader reads the first 64.
		_constantsBuffer = GpuUpload.CreateBuffer(device, 256);
		Span<byte> cb = _constantsBuffer.Map<byte>(0, 64);
		cb.Clear();
		WriteU32(cb, 0, 0);                 // cImageOffset.x
		WriteU32(cb, 4, 0);                 // cImageOffset.y
		WriteU32(cb, 8, (uint)width);      // cImageSize.x
		WriteU32(cb, 12, (uint)height);    // cImageSize.y
		WriteU32(cb, 16, (uint)((width + 31) / 32));   // cNumTiles.x
		WriteU32(cb, 20, (uint)((height + 31) / 32));  // cNumTiles.y
		WriteF32(cb, 24, Settings.HistogramMin);
		WriteF32(cb, 28, Settings.HistogramRange);
		WriteF32(cb, 32, Settings.HistogramFilterMin);
		WriteF32(cb, 36, Settings.HistogramFilterMax);
		WriteF32(cb, 40, Settings.MinExposure);
		WriteF32(cb, 44, Settings.MaxExposure);
		WriteU32(cb, 48, Settings.Progressive ? 1u : 0u);
		WriteF32(cb, 52, Settings.AdaptationSpeedUp);
		WriteF32(cb, 56, Settings.AdaptationSpeedDown);
		WriteF32(cb, 60, float.PositiveInfinity);  // cDeltaTime: steady state, §4.7
		_constantsBuffer.Unmap(0, null);

		_heap = device.CreateDescriptorHeap(new DescriptorHeapDescription(
			DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView,
			8,
			DescriptorHeapFlags.ShaderVisible,
			0));
		uint increment = device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle at = _heap.GetCPUDescriptorHandleForHeapStart();
		device.CreateConstantBufferView(new ConstantBufferViewDescription(
			_constantsBuffer.GPUVirtualAddress, 256), at);
		at.Ptr = UIntPtr.Add(at.Ptr, (int)increment);
		device.CreateShaderResourceView(sceneColor, null, at);
		at.Ptr = UIntPtr.Add(at.Ptr, (int)increment);
		device.CreateShaderResourceView(_perTileHistogramBuffer, StructuredView(tilesX * tilesY * 64), at);
		at.Ptr = UIntPtr.Add(at.Ptr, (int)increment);
		device.CreateShaderResourceView(_mergedHistogramBuffer, StructuredView(64), at);
		at.Ptr = UIntPtr.Add(at.Ptr, (int)increment);
		device.CreateShaderResourceView(ExposureBuffer, StructuredView(ExposureBufferBytes / sizeof(float)), at);
		at.Ptr = UIntPtr.Add(at.Ptr, (int)increment);
		device.CreateUnorderedAccessView(_perTileHistogramBuffer, null, StructuredUav(tilesX * tilesY * 64), at);
		at.Ptr = UIntPtr.Add(at.Ptr, (int)increment);
		device.CreateUnorderedAccessView(_mergedHistogramBuffer, null, StructuredUav(64), at);
		at.Ptr = UIntPtr.Add(at.Ptr, (int)increment);
		device.CreateUnorderedAccessView(ExposureBuffer, null, StructuredUav(ExposureBufferBytes / sizeof(float)), at);

		ExposureReadback = device.CreateCommittedResource(
			new HeapProperties(HeapType.Readback),
			HeapFlags.None,
			ResourceDescription.Buffer(sizeof(float), ResourceFlags.None, 0),
			ResourceStates.CopyDest,
			null);
	}

	/// <summary>
	/// The size-dependent half of <c>Dx12Viewer.CreateEyeAdaptationResources</c>, for a resize: the per-tile
	/// histogram buffer (<c>ceil(w/32)*ceil(h/32)*64</c> uints), cbHistogram's image size and tile grid,
	/// and every <c>_heap</c> descriptor (rewritten so none points at a released resource). Called
	/// after <c>Dx12Viewer.WaitForGpuIdle</c> in <c>Dx12Viewer.OnResize</c>, so nothing in flight uses the old ones.
	/// </summary>
	public void Resize(ID3D12Device device, int width, int height, ID3D12Resource? sceneColor)
	{
		if (_heap == null || _constantsBuffer == null || _mergedHistogramBuffer == null || ExposureBuffer == null || sceneColor == null)
		{
			return;
		}
		int tilesX = (width + 31) / 32;
		int tilesY = (height + 31) / 32;
		_perTileHistogramBuffer?.Dispose();
		_perTileHistogramBuffer = device.CreateCommittedResource(
			new HeapProperties(HeapType.Default),
			HeapFlags.None,
			ResourceDescription.Buffer((ulong)(tilesX * tilesY * 64 * sizeof(uint)), ResourceFlags.AllowUnorderedAccess, 0),
			ResourceStates.Common,
			null);
		_perTileHistogramState = ResourceStates.Common;

		Span<byte> cb = _constantsBuffer.Map<byte>(0, 64);
		WriteU32(cb, 8, (uint)width);      // cImageSize.x
		WriteU32(cb, 12, (uint)height);    // cImageSize.y
		WriteU32(cb, 16, (uint)tilesX);     // cNumTiles.x
		WriteU32(cb, 20, (uint)tilesY);     // cNumTiles.y
		_constantsBuffer.Unmap(0, null);

		// Same slot order as the first build: CBV, scene SRV, per-tile SRV, merged SRV, exposure SRV,
		// per-tile UAV, merged UAV, exposure UAV.
		uint increment = device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle at = _heap.GetCPUDescriptorHandleForHeapStart();
		device.CreateConstantBufferView(new ConstantBufferViewDescription(_constantsBuffer.GPUVirtualAddress, 256), at);
		at.Ptr = UIntPtr.Add(at.Ptr, (int)increment);
		device.CreateShaderResourceView(sceneColor, null, at);
		at.Ptr = UIntPtr.Add(at.Ptr, (int)increment);
		device.CreateShaderResourceView(_perTileHistogramBuffer, StructuredView(tilesX * tilesY * 64), at);
		at.Ptr = UIntPtr.Add(at.Ptr, (int)increment);
		device.CreateShaderResourceView(_mergedHistogramBuffer, StructuredView(64), at);
		at.Ptr = UIntPtr.Add(at.Ptr, (int)increment);
		device.CreateShaderResourceView(ExposureBuffer, StructuredView(ExposureBufferBytes / sizeof(float)), at);
		at.Ptr = UIntPtr.Add(at.Ptr, (int)increment);
		device.CreateUnorderedAccessView(_perTileHistogramBuffer, null, StructuredUav(tilesX * tilesY * 64), at);
		at.Ptr = UIntPtr.Add(at.Ptr, (int)increment);
		device.CreateUnorderedAccessView(_mergedHistogramBuffer, null, StructuredUav(64), at);
		at.Ptr = UIntPtr.Add(at.Ptr, (int)increment);
		device.CreateUnorderedAccessView(ExposureBuffer, null, StructuredUav(ExposureBufferBytes / sizeof(float)), at);
		Console.WriteLine($"eye      resized to {width}x{height}: per-tile histogram {tilesX}x{tilesY} tiles, cbHistogram and all 8 eye descriptors rebuilt");
	}

	private static void WriteU32(Span<byte> target, int at, uint value)
	{
		System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(target[at..], value);
	}

	private static void WriteF32(Span<byte> target, int at, float value)
	{
		System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(target[at..], value);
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

	public void Record(ID3D12Device device, ID3D12GraphicsCommandList commandList, int width, int height, ID3D12Resource? sceneColor, ref ResourceStates sceneColorState)
	{
		if (Failed
			|| sceneColor == null
			|| _rootSignature == null || _heap == null
			|| _perTilePipeline == null || _mergePipeline == null
			|| _clearPipeline == null || _exposurePipeline == null
			|| _constantsBuffer == null || ExposureBuffer == null
			|| _perTileHistogramBuffer == null || _mergedHistogramBuffer == null)
		{
			return;
		}
		// Buffers decay to COMMON when the ExecuteCommandLists that last used them completes (D3D12
		// "State decay to common": buffer resources on any queue type). Record runs once per frame
		// in a new command list, after the previous frame's list has executed, so every buffer this
		// pass tracks starts the frame in COMMON; carrying last frame's state forward made the first
		// barrier's Before state wrong.
		_exposureBufferState = ResourceStates.Common;
		_perTileHistogramState = ResourceStates.Common;
		_mergedHistogramState = ResourceStates.Common;

		try
		{
			int tilesX = (width + 31) / 32;
			int tilesY = (height + 31) / 32;
			uint increment = device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
			GpuDescriptorHandle heapGpu = _heap.GetGPUDescriptorHandleForHeapStart();
			GpuDescriptorHandle At(int slot)
			{
				GpuDescriptorHandle handle = heapGpu;
				handle.Ptr += (ulong)(increment * (uint)slot);
				return handle;
			}

			commandList.SetComputeRootSignature(_rootSignature);
			commandList.SetDescriptorHeaps(_heap);
			commandList.SetComputeRootConstantBufferView(0, _constantsBuffer.GPUVirtualAddress);

			// The histogram reads the scene target as a non-pixel resource.
			Transition(commandList, sceneColor, ref sceneColorState, ResourceStates.NonPixelShaderResource);

			// 0x141ee8b39 zeros the merged histogram in a separate dispatch because the shipped
			// in-shader init of csMergeHistograms races across groups (EyeMergeShaderSource).
			Transition(commandList, _mergedHistogramBuffer, ref _mergedHistogramState, ResourceStates.UnorderedAccess);
			commandList.SetPipelineState(_clearPipeline);
			commandList.SetComputeRootDescriptorTable(1, At(1));
			commandList.SetComputeRootDescriptorTable(2, At(6));
			commandList.Dispatch(1, 1, 1);
			// win32/direct3d12 using-resource-barriers: UAV accesses are not implicitly ordered
			// between dispatches; csMergeHistograms writes the same buffer csClearMergedHistogram
			// just wrote, so a UAV barrier separates them (read-only pairs would be exempt).
			UavBarrier(commandList, _mergedHistogramBuffer);

			// csPerTileHistogram: one group per tile of the image rect (0x141d9f0b0).
			Transition(commandList, _perTileHistogramBuffer, ref _perTileHistogramState, ResourceStates.UnorderedAccess);
			commandList.SetPipelineState(_perTilePipeline);
			commandList.SetComputeRootDescriptorTable(1, At(1));
			commandList.SetComputeRootDescriptorTable(2, At(5));
			commandList.Dispatch((uint)tilesX, (uint)tilesY, 1);
			UavBarrier(commandList, _perTileHistogramBuffer);

			// csMergeHistograms: ceil(numTiles / NUM_TILES_PER_GROUP) groups (141ee8b39).
			Transition(commandList, _perTileHistogramBuffer, ref _perTileHistogramState, ResourceStates.NonPixelShaderResource);
			commandList.SetPipelineState(_mergePipeline);
			commandList.SetComputeRootDescriptorTable(1, At(2));
			commandList.SetComputeRootDescriptorTable(2, At(6));
			commandList.Dispatch((uint)((tilesX * tilesY + 1023) / 1024), 1, 1);
			UavBarrier(commandList, _mergedHistogramBuffer);

			// csCalculateExposure: one thread writes cExposureOut[0] (eye_adaptation.fx:237).
			Transition(commandList, _mergedHistogramBuffer, ref _mergedHistogramState, ResourceStates.NonPixelShaderResource);
			Transition(commandList, ExposureBuffer, ref _exposureBufferState, ResourceStates.UnorderedAccess);
			commandList.SetPipelineState(_exposurePipeline);
			commandList.SetComputeRootDescriptorTable(1, At(3));
			commandList.SetComputeRootDescriptorTable(2, At(7));
			commandList.Dispatch(1, 1, 1);

			// The bloom bright pass reads the scene target again (default.pfx:12).
			// The post combine reads cExposureBuffer in its PIXEL shader (posteffect_aa_bloom.fx:412), so
			// the buffer must be readable by pixel stages too (d3d12:538: NON_PIXEL alone was invalid).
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
		// Recorded in its own command list (ReadEyeExposureOnce), after the frame's list executed, so
		// the buffer has decayed to COMMON (see Record).
		_exposureBufferState = ResourceStates.Common;
		Transition(commandList, ExposureBuffer!, ref _exposureBufferState, ResourceStates.CopySource);
		commandList.CopyBufferRegion(ExposureReadback, 0, ExposureBuffer, 0, sizeof(float));
		Transition(commandList, ExposureBuffer!, ref _exposureBufferState, ResourceStates.NonPixelShaderResource);
	}

	private static void UavBarrier(ID3D12GraphicsCommandList commandList, ID3D12Resource resource)
	{
		commandList.ResourceBarrierUnorderedAccessView(resource);
	}

	/// <summary>Barrier helper that keeps the tracked state of a resource honest.</summary>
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
		_perTilePipeline?.Dispose();
		_mergePipeline?.Dispose();
		_clearPipeline?.Dispose();
		_exposurePipeline?.Dispose();
		_rootSignature?.Dispose();
		_heap?.Dispose();
		_constantsBuffer?.Dispose();
		ExposureBuffer?.Dispose();
		_perTileHistogramBuffer?.Dispose();
		_mergedHistogramBuffer?.Dispose();
		ExposureReadback?.Dispose();
	}
}
