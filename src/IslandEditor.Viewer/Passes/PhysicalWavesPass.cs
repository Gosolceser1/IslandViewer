using System.Numerics;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Dxc;

namespace IslandEditor.Viewer.Passes;

/// <summary>
/// The surf simulation: <c>csPhysicalWaves</c> from <c>data/shaders/fx/water_physical_waves.fx</c>,
/// run once per frame between the opaque depth and the water surface.
///
/// <para>
/// The targets are the shipped sizes and format: two 2048x2048 <c>R16G16B16A16_FLOAT</c> state maps
/// that ping-pong (height .x, previous height .y, FFT foam .z, physical foam .w) and one normals map
/// (Sobel .xy, choppy offset .zw), stepped with <c>Dispatch(256,256,1)</c> at 8x8 threads - the same
/// dispatch both captures record (anno1800_frame100367 / frame125265, events 9801 / 9655).
/// </para>
///
/// <para>
/// The 256 m window follows the eye: its centre is <see cref="CentreAhead"/> world units ahead of
/// the camera and the origin is snapped to the shipped 0.125 m texel, so every step is a whole-texel
/// scroll. <c>cSettings1.xy</c> carries that per-step texel offset, which is how the shipped shader
/// keeps the state world-anchored while the window moves (<c>water_physical_waves.fx:52</c>). The
/// captured origins (1805.625, 2073.75) and (1803.875, 2099.875) sit 125.7 m and 128.2 m ahead of
/// the eye, so 128 m is a measured fit; the code that fills <c>cSettings0</c> is not in the
/// decompiled set and this placement is printed as a <c>RenderOmission</c>.
/// </para>
/// </summary>
internal sealed class PhysicalWavesPass : IDisposable
{
	/// <summary>The shipped map edge: <c>2048</c> (both captures' RT 525/526/527).</summary>
	public const int MapSize = 2048;

	/// <summary>The shipped world size of the map: 256 m (capture <c>cSettings0</c> zw).</summary>
	private const float WorldSize = 256f;

	/// <summary>World units per texel: 256 / 2048 = 0.125 m (both captured origins lie on that grid).</summary>
	private const float Texel = WorldSize / MapSize;

	/// <summary>Measured fit of the map centre ahead of the eye (see the class remark).</summary>
	private const float CentreAhead = 128f;

	private const int ThreadGroups = MapSize / 8;

	private const int ConstantFloats = 64;

	private readonly ID3D12Device _device;
	private readonly ID3D12Resource _state0;
	private readonly ID3D12Resource _state1;
	private readonly ID3D12Resource _normals;
	private readonly ID3D12Resource _constants;
	private readonly ID3D12RootSignature _root;
	private readonly ID3D12PipelineState _pipeline;
	private readonly List<(ID3D12Resource Resource, ResourceStates State)> _states = [];

	private int _parity;
	private bool _seed = true;
	private bool _hasOrigin;
	private Vector3 _origin;

	/// <summary>
	/// Diagnostic (<c>ISLAND_WATER_SURF_READBACK=1</c>): the written state and the normals map are
	/// copied into one READBACK buffer inside <see cref="Record"/> and printed by
	/// <see cref="DumpReadback"/> after the frame's fence. It changes no dispatch, constant or
	/// binding; it costs one 64 MiB buffer.
	/// </summary>
	private static readonly bool CaptureEnabled = Environment.GetEnvironmentVariable("ISLAND_WATER_SURF_READBACK") == "1";

	private const int MapBytes = MapSize * MapSize * 8;
	private const int CaptureBytes = MapBytes * 2;
	private readonly ID3D12Resource? _capture;
	private readonly PlacedSubresourceFootPrint _captureFootprint;
	private bool _capturePending;

	public PhysicalWavesPass(ID3D12Device device, int sampleCount)
	{
		_device = device;
		_state0 = CreateMap(device, ResourceFlags.AllowUnorderedAccess);
		_state1 = CreateMap(device, ResourceFlags.AllowUnorderedAccess);
		_normals = CreateMap(device, ResourceFlags.AllowUnorderedAccess);
		// Named so the validation layer's messages identify which of the three maps it means.
		_state0.Name = "water.surf cPhysicalWavesMap0 (state 0)";
		_state1.Name = "water.surf cPhysicalWavesMap1 (state 1)";
		_normals.Name = "water.surf cPhysicalWavesMap normals";
		_constants = GpuUpload.CreateBuffer(device, (ulong)(ConstantFloats * sizeof(float)) * (ulong)Dx12Viewer.FrameCount);
		try
		{
			RootSignature = _root = CreateRootSignature(device);
		}
		catch (Exception exception)
		{
			throw new InvalidOperationException("surf pass: root signature", exception);
		}
		byte[] bytecode;
		try
		{
			bytecode = Dx12Viewer.CompileShader(DxcShaderStage.Compute, "PhysicalWavesCS", Source(sampleCount), "PhysicalWaves.hlsl");
		}
		catch (Exception exception)
		{
			throw new InvalidOperationException("surf pass: shader compile", exception);
		}
		try
		{
			Pipeline = _pipeline = device.CreateComputePipelineState(new ComputePipelineStateDescription
			{
				RootSignature = _root,
				ComputeShader = bytecode,
			});
		}
		catch (Exception exception)
		{
			throw new InvalidOperationException("surf pass: pipeline state", exception);
		}
		_states.Add((_state0, ResourceStates.AllShaderResource));
		_states.Add((_state1, ResourceStates.AllShaderResource));
		_states.Add((_normals, ResourceStates.AllShaderResource));
		if (CaptureEnabled)
		{
			_capture = device.CreateCommittedResource(new HeapProperties(HeapType.Readback), HeapFlags.None,
				ResourceDescription.Buffer((ulong)CaptureBytes, ResourceFlags.None, 0), ResourceStates.CopyDest, null);
			PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[1];
			uint[] rows = new uint[1];
			ulong[] rowSizes = new ulong[1];
			device.GetCopyableFootprints(_state0.Description, 0, 1, 0, footprints, rows, rowSizes, out _);
			_captureFootprint = footprints[0];
			Console.WriteLine($"water    surf readback: ISLAND_WATER_SURF_READBACK=1 (diagnostic) - the written state and the normals map are copied to one {CaptureBytes / (1024 * 1024)} MiB readback buffer and printed after the frame's fence (row pitch {_captureFootprint.Footprint.RowPitch})");
		}
	}

	/// <summary>Copies the written state (slot 0) and the normals (slot 1) into the capture buffer.</summary>
	private void CaptureTexture(ID3D12GraphicsCommandList list, ID3D12Resource source, int destinationOffset)
	{
		if (_capture == null)
		{
			return;
		}
		PlacedSubresourceFootPrint footprint = _captureFootprint;
		footprint.Offset = (uint)destinationOffset;
		Transition(list, source, ResourceStates.CopySource);
		list.CopyTextureRegion(new TextureCopyLocation(_capture, footprint), 0, 0, 0,
			new TextureCopyLocation(source, 0), null);
		Transition(list, source, ResourceStates.AllShaderResource);
		_capturePending = true;
	}

	/// <summary>
	/// Maps the capture buffer and prints the state and normals statistics. Only call it after the fence
	/// that covers the frame <see cref="Record"/> recorded.
	/// </summary>
	public void DumpReadback()
	{
		if (_capture == null || !_capturePending)
		{
			return;
		}
		_capturePending = false;
		Span<byte> mapped = _capture.Map<byte>(0, CaptureBytes);
		try
		{
			uint pitch = _captureFootprint.Footprint.RowPitch;
			Log.Info("water.surf.readback.height", $"water    surf readback state   .x height        {Stats(mapped, 0, pitch, 0)}");
			Log.Info("water.surf.readback.previous", $"water    surf readback state   .y prev height   {Stats(mapped, 0, pitch, 2)}");
			Log.Info("water.surf.readback.fftfoam", $"water    surf readback state   .z FFT foam      {Stats(mapped, 0, pitch, 4)}");
			Log.Info("water.surf.readback.physfoam", $"water    surf readback state   .w physical foam {Stats(mapped, 0, pitch, 6)}");
			Log.Info("water.surf.readback.normal", $"water    surf readback normals .x/.y Sobel     {Stats(mapped, MapBytes, pitch, 0)}");
		}
		finally
		{
			_capture.Unmap(0);
		}
	}

	/// <summary>min/max/non-zero over one half-float channel of a mapped 2048x2048 R16G16B16A16 texture.</summary>
	private static string Stats(Span<byte> mapped, int baseOffset, uint rowPitch, int channelOffset)
	{
		float min = float.MaxValue, max = float.MinValue;
		int nonZero = 0;
		for (int y = 0; y < MapSize; y++)
		{
			// The readback rows are the map's rows: row 0 is texel row 0.
			int rowStart = baseOffset + (y * (int)rowPitch);
			for (int x = 0; x < MapSize; x++)
			{
				float value = (float)BitConverter.ToHalf(mapped.Slice(rowStart + (x * 8) + channelOffset, 2));
				if (!float.IsFinite(value))
				{
					continue;
				}
				min = MathF.Min(min, value);
				max = MathF.Max(max, value);
				if (value != 0f)
				{
					nonZero++;
				}
			}
		}
		return nonZero == 0
			? $"min {0f,10:0.######} max {0f,10:0.######} non-zero        0/{MapSize * MapSize} (all zero)"
			: $"min {min,10:0.######} max {max,10:0.######} non-zero {nonZero,8}/{MapSize * MapSize} ({100.0 * nonZero / (MapSize * MapSize):0.0}%)";
	}

	/// <summary>The state map written by the last step: <c>cPhysicalWavesMap0</c>.</summary>
	public ID3D12Resource State => _parity == 0 ? _state0 : _state1;

	/// <summary>The other state map: the next step's read source.</summary>
	public ID3D12Resource OtherState => _parity == 0 ? _state1 : _state0;

	/// <summary>The normals map: <c>cPhysicalWavesMap1</c> (Sobel .xy, choppy offset .zw).</summary>
	public ID3D12Resource Normals => _normals;

	/// <summary>State 0 of the ping-pong pair, for the SRV at t54.</summary>
	public ID3D12Resource State0 => _state0;

	/// <summary>State 1 of the ping-pong pair, for the SRV at t55.</summary>
	public ID3D12Resource State1 => _state1;

	/// <summary>0 or 1: which state map the ocean must sample this frame.</summary>
	public int WrittenParity => _parity;

	public ID3D12RootSignature RootSignature { get; }

	public ID3D12PipelineState Pipeline { get; }

	/// <summary>The map origin in world units (x, z), or null before the first step.</summary>
	public Vector2? Origin => _hasOrigin ? new Vector2(_origin.X, _origin.Z) : null;

	/// <summary>1 / 256: <c>cPhysicalWaves.zw</c> of the ocean's per-frame block.</summary>
	public static float InverseWorldSize => 1f / WorldSize;

	/// <summary>
	/// Steps the simulation once. <paramref name="waterInfosBound"/> says whether the island's grid is
	/// bound (a missing grid makes every cell deep, as the surface shader does).
	/// </summary>
	public void Record(
		ID3D12GraphicsCommandList commandList,
		ID3D12DescriptorHeap srvHeap,
		Matrix4x4 viewProjection,
		Matrix4x4 projection,
		Vector3 cameraPosition,
		Vector3 cameraForward,
		Vector4 footprint,
		Vector2 terrainReciprocal,
		bool terrainBound,
		float displacementScale,
		float uvScale,
		bool waterInfosBound,
		int width,
		int height,
		double sceneSeconds,
		int frameIndex)
	{
		// The desired centre, snapped to the shipped texel so every step is a whole-texel scroll.
		float centreX = MathF.Round((cameraPosition.X + cameraForward.X * CentreAhead) / Texel) * Texel;
		float centreZ = MathF.Round((cameraPosition.Z + cameraForward.Z * CentreAhead) / Texel) * Texel;
		float originX = centreX - WorldSize * 0.5f;
		float originZ = centreZ - WorldSize * 0.5f;
		float offsetU = _hasOrigin ? MathF.Round((originX - _origin.X) / Texel) : 0f;
		float offsetV = _hasOrigin ? MathF.Round((originZ - _origin.Z) / Texel) : 0f;
		_origin = new Vector3(originX, 0f, originZ);
		_hasOrigin = true;

		Matrix4x4.Invert(projection, out Matrix4x4 inverseProjection);

		Span<float> target = _constants.Map<float>(0, ConstantFloats * Dx12Viewer.FrameCount)
			.Slice(frameIndex * ConstantFloats, ConstantFloats);
		target.Clear();
		target[0] = originX;
		target[1] = originZ;
		target[2] = WorldSize;
		target[3] = WorldSize;
		target[4] = offsetU;
		target[5] = offsetV;
		target[6] = 1f / MapSize;
		target[7] = 1f / MapSize;
		Dx12Viewer.WriteMatrix(target, 8, viewProjection);
		Dx12Viewer.WriteMatrix(target, 24, inverseProjection);
		target[40] = cameraPosition.X;
		target[41] = cameraPosition.Y;
		target[42] = cameraPosition.Z;
		target[43] = (float)sceneSeconds;
		target[44] = cameraForward.X;
		target[45] = cameraForward.Y;
		target[46] = cameraForward.Z;
		target[47] = waterInfosBound ? 1f : 0f;
		target[48] = footprint.X;
		target[49] = footprint.Y;
		target[50] = footprint.Z;
		target[51] = footprint.W;
		target[52] = terrainReciprocal.X;
		target[53] = terrainReciprocal.Y;
		target[54] = terrainBound ? 1f : 0f;
		target[55] = 0f;
		target[56] = _seed ? 0f : (_parity == 1 ? 1f : 0f);
		target[57] = _seed ? 1f : 0f;
		target[58] = displacementScale;
		target[59] = uvScale;
		target[60] = width;
		target[61] = height;
		_constants.Unmap(0);

		// The source stays readable by every shader stage; only the two write targets change state.
		Transition(commandList, OtherState, ResourceStates.UnorderedAccess);
		Transition(commandList, _normals, ResourceStates.UnorderedAccess);

		commandList.SetPipelineState(Pipeline);
		commandList.SetComputeRootSignature(RootSignature);
		commandList.SetDescriptorHeaps(srvHeap);
		commandList.SetComputeRootConstantBufferView(0, _constants.GPUVirtualAddress + (ulong)(frameIndex * ConstantFloats * sizeof(float)));
		commandList.SetComputeRootDescriptorTable(1, HeapSlot(srvHeap, WaterPass.DepthSrvSlot));
		// t40..t53: base slot 162 plus the ranges' descriptor offsets (PhysicalWavesPass.CreateRootSignature).
		commandList.SetComputeRootDescriptorTable(2, HeapSlot(srvHeap, WaterPass.InfoSrvSlot));
		commandList.SetComputeRootDescriptorTable(3, HeapSlot(srvHeap, _parity == 0 ? WaterPass.PhysicalWavesWriteOddUavSlot : WaterPass.PhysicalWavesWriteEvenUavSlot));
		// t54/t55: both slots hold this step's READ map (State, i.e. the one OtherState is not), so the
		// shader's cState.x branch reads last step's state and the UAV target is never also an SRV.
		commandList.SetComputeRootDescriptorTable(4, HeapSlot(srvHeap, _parity == 0 ? WaterPass.PhysicalWavesReadState0SrvSlot : WaterPass.PhysicalWavesReadState1SrvSlot));
		// csPhysicalWaves writes its own dispatch size nowhere: the shipped shader is numthreads 8x8
		// (water_physical_waves.fx:42) and the capture dispatches 256x256 groups over the 2048 map.
		commandList.Dispatch(ThreadGroups, ThreadGroups, 1);

		Transition(commandList, OtherState, ResourceStates.AllShaderResource);
		Transition(commandList, _normals, ResourceStates.AllShaderResource);
		if (_capture != null)
		{
			CaptureTexture(commandList, OtherState, 0);
			CaptureTexture(commandList, _normals, MapBytes);
		}
		_parity ^= 1;
		_seed = false;
	}

	private void Transition(ID3D12GraphicsCommandList commandList, ID3D12Resource resource, ResourceStates to)
	{
		for (int i = 0; i < _states.Count; i++)
		{
			if (!ReferenceEquals(_states[i].Resource, resource))
			{
				continue;
			}
			ResourceStates from = _states[i].State;
			if (from == to)
			{
				return;
			}
			commandList.ResourceBarrierTransition(resource, from, to);
			_states[i] = (resource, to);
			return;
		}
		commandList.ResourceBarrierTransition(resource, ResourceStates.AllShaderResource, to);
		_states.Add((resource, to));
	}

	private GpuDescriptorHandle HeapSlot(ID3D12DescriptorHeap heap, int slot)
	{
		GpuDescriptorHandle handle = heap.GetGPUDescriptorHandleForHeapStart();
		handle.Ptr += (ulong)(_device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView) * (uint)slot);
		return handle;
	}

	private static string Source(int sampleCount)
	{
		string source = ShaderSources.Load("PhysicalWaves.hlsl");
		return sampleCount > 1 ? "#define MSAA_ENABLED\n" + source : source;
	}

	private static ID3D12Resource CreateMap(ID3D12Device device, ResourceFlags flags)
	{
		return device.CreateCommittedResource(
			new HeapProperties(HeapType.Default),
			HeapFlags.None,
			ResourceDescription.Texture2D(Format.R16G16B16A16_Float, MapSize, MapSize, 1, 1, 1, 0, flags),
			ResourceStates.AllShaderResource,
			null);
	}

	private static ID3D12RootSignature CreateRootSignature(ID3D12Device device)
	{
		RootSignatureDescription1 description = new(
			RootSignatureFlags.None,
			[
				// b0: cbWaterPhysicalWaves plus the view/projection pair the step needs.
				new RootParameter1(RootParameterType.ConstantBufferView, new RootDescriptor1(0, 0), ShaderVisibility.All),
				// t7: the scene depth (one descriptor from the water pass's slot).
				new RootParameter1(new RootDescriptorTable1([new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 1, WaterPass.DepthSrvSlot, 0, 0)]), ShaderVisibility.All),
				// Exactly the registers csPhysicalWaves reads, one range per contiguous run
				// (PhysicalWaves.hlsl:29-37): t40..t42, t44, t48..t50, t52..t53. A range must not cover
				// a slot the shader never reads: the debug layer validates every descriptor of a
				// non-volatile range at bind/execute, so a 17-descriptor range over t40..t56 also demanded
				// valid, non-pixel-shader-only descriptors for t43/t45/t46/t47/t51/t56 - other passes'
				// inputs, and t47 (the water pass's spare slot) has no writer at all, which is a
				// "descriptor has not been initialized" (d3d12:646). The offsets are descriptor positions
				// from the table start, i.e. heap slot 162 (WaterPass.InfoSrvSlot).
				new RootParameter1(new RootDescriptorTable1([
					new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 3, 40, 0, 0),   // t40..t42 (162..164)
					new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 1, 44, 0, 4),   // t44      (166)
					new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 3, 48, 0, 8),   // t48..t50 (170..172)
					new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 2, 52, 0, 12),  // t52..t53 (174..175)
				]), ShaderVisibility.All),
				// u0..u1: the write state and the normals map. Two descriptors, not three: the shader
				// declares two RWTexture2D (PhysicalWaves.hlsl:47-48) and each write set is two
				// descriptors (WaterPass.WritePhysicalWaveUavs). A three-descriptor range read one slot
				// past the set: the even set starts at 183, so 183..185 covered 185 = cReflectionColorMap's
				// SRV, and an SRV in a UAV range is a descriptor-type error (d3d12:646).
				new RootParameter1(new RootDescriptorTable1([new DescriptorRange1(DescriptorRangeType.UnorderedAccessView, 2, 0, 0, 0)]), ShaderVisibility.All),
				// t54/t55: the ping-pong state. Both slots hold the map this step READS (two pre-made
				// descriptor sets, one per parity). The map being written is the other one, and D3D12
				// cannot have one resource bound as an SRV and a UAV in the same dispatch, so the write
				// target is absent from the table; the shader's cState.x branch picks t54 or t55 and both
				// point at the read map, so either branch reads the state the previous step wrote.
				new RootParameter1(new RootDescriptorTable1([new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 2, 54, 0, 0)]), ShaderVisibility.All),
			],
			[
				new StaticSamplerDescription(0, Filter.MinMagMipLinear, TextureAddressMode.Wrap, TextureAddressMode.Wrap, TextureAddressMode.Wrap, 0f, 1, ComparisonFunction.None, StaticBorderColor.OpaqueBlack, 0f, float.MaxValue, ShaderVisibility.All, 0),
				new StaticSamplerDescription(1, Filter.MinMagMipLinear, TextureAddressMode.Clamp, TextureAddressMode.Clamp, TextureAddressMode.Clamp, 0f, 1, ComparisonFunction.None, StaticBorderColor.OpaqueBlack, 0f, float.MaxValue, ShaderVisibility.All, 0),
				new StaticSamplerDescription(2, Filter.MinMagMipPoint, TextureAddressMode.Clamp, TextureAddressMode.Clamp, TextureAddressMode.Clamp, 0f, 1, ComparisonFunction.None, StaticBorderColor.OpaqueBlack, 0f, float.MaxValue, ShaderVisibility.All, 0),
			]);
		return device.CreateRootSignature(description);
	}

	public void Dispose()
	{
		_pipeline.Dispose();
		_root.Dispose();
		_constants.Dispose();
		_state0.Dispose();
		_state1.Dispose();
		_normals.Dispose();
	}
}
