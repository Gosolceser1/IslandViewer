using System.Numerics;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Dxc;

using IslandEditor.Rendering;
using IslandEditor.Rendering.Passes;

namespace IslandEditor.Viewer.Passes;

/// <summary>
/// Anno 117's aerial perspective: <c>fx/environment.fx:3180-3194</c> <c>ComputeAtmosphereEnd</c> -
/// the same <see cref="PhysicalAtmosphere"/> single-scattering integral the sky pass runs, but
/// integrated from the camera to the depth of the pixel in front of it, so a surface is attenuated by
/// the transmittance of the air between it and the eye and gains that air's in-scatter.
///
/// <para>
/// <b>Why it is a screen-space pass.</b> In 117 the sky and the fog are one deferred volume
/// (<c>fx/environment.fx</c> is the volumetric pass over the deferred scene); the viewer's terrain,
/// prop and water shaders are 1800's forward shaders whose scattering comes from <c>cbScattering</c>
/// (<c>functions_scattering.fxh</c>), a different model. Rather than bend that block into a
/// Rayleigh/Mie fit, this pass runs the 117 model once over the finished scene colour, where it
/// applies to every surface - terrain, props, water - identically.
/// </para>
///
/// <para>
/// It runs after the MSAA resolve and before eye adaptation, so it reads a single-sampled scene copy
/// plus the depth buffer and writes the scene colour target. The water pass writes no depth (its
/// shader samples the depth as an SRV, so the DSV cannot be bound), so a pixel whose depth is still
/// the cleared value is treated as the unbounded sea at <c>y = sea level</c> when the eye ray points
/// down, and as sky (returned untouched) when it points up. Without that rule the sea's far field,
/// which is most of a downward-looking frame, would keep the black sky reflection the water shader
/// substitutes for the engine's <c>cSkyRenderTarget</c> cube.
/// </para>
/// </summary>
internal sealed class AerialPerspectivePass : IDisposable
{
	/// <summary>Frames in flight; one constant-buffer slot per frame.</summary>
	private const int FrameCount = Dx12Viewer.FrameCount;

	/// <summary>A CBV must sit on a 256-byte boundary; the block is 96 dwords (384 B).</summary>
	private const int FrameSlotBytes = 512;

	private ID3D12RootSignature? _rootSignature;
	private ID3D12PipelineState? _pipelineSingleSample;
	private ID3D12PipelineState? _pipelineMultisampled;
	private ID3D12DescriptorHeap? _srvHeap;
	private ID3D12Resource? _frameConstants;
	private ID3D12Resource? _transmittanceLut;
	private ID3D12Resource? _multiscatLut;
	private PhysicalAtmosphere? _atmosphere;
	private ID3D12Device? _device;
	private bool _disposed;

	/// <summary>True once <see cref="Initialize"/> built the pipelines.</summary>
	public bool IsReady => _pipelineSingleSample != null;

	/// <summary>Draws this pass recorded; reported at the end of the run.</summary>
	public int Draws { get; private set; }

	/// <summary>True when the depth buffer is multisampled (the pass has a Texture2DMS variant for it).</summary>
	public bool Multisampled { get; private set; }
	/// <summary>
	/// Builds the pipelines and the descriptor heap. The two LUTs are the sky pass's, so the two passes
	/// are guaranteed to integrate the same air; the scene copy and the depth buffer are per frame
	/// because a resize recreates them.
	/// </summary>
	public void Initialize(
		ID3D12Device device,
		PhysicalAtmosphere atmosphere,
		ID3D12Resource transmittanceLut,
		ID3D12Resource multiscatLut,
		Format colourFormat,
		bool multisampled)
	{
		ObjectDisposedException.ThrowIf(_disposed, this);
		ArgumentNullException.ThrowIfNull(device);
		ArgumentNullException.ThrowIfNull(atmosphere);
		ArgumentNullException.ThrowIfNull(transmittanceLut);
		ArgumentNullException.ThrowIfNull(multiscatLut);
		if (IsReady)
		{
			throw new InvalidOperationException("AerialPerspectivePass.Initialize may only be called once");
		}
		_atmosphere = atmosphere;
		_transmittanceLut = transmittanceLut;
		_multiscatLut = multiscatLut;
		_device = device;
		Multisampled = multisampled;

		Step("pipeline", () => CreatePipeline(device, colourFormat));
		Step("constants", () => _frameConstants = SkyGpuUpload.CreateUploadBuffer(device, FrameSlotBytes * FrameCount));
		Step("descriptors", () => CreateSrvHeap(device));
	}

	/// <summary>
	/// One aerial-perspective composite. The caller must have the scene colour bound as the render
	/// target (without the depth view), the depth buffer in PIXEL_SHADER_RESOURCE and
	/// <paramref name="sceneColourCopy"/> holding the resolved scene colour.
	/// </summary>
	public void Draw(
		ID3D12GraphicsCommandList list,
		ID3D12Resource sceneColourCopy,
		ID3D12Resource depth,
		Matrix4x4 inverseViewProjection,
		Vector3 cameraPosition,
		float nearPlane,
		float farPlane,
		float seaLevel,
		int frameIndex)
	{
		ArgumentNullException.ThrowIfNull(list);
		ArgumentNullException.ThrowIfNull(sceneColourCopy);
		ArgumentNullException.ThrowIfNull(depth);
		if (!IsReady || _atmosphere == null)
		{
			return;
		}

		// The 117 aerial-perspective pass's per-frame CPU cost (two SRVs + register fill + one draw).
		using FrameStats.StageScope stage = FrameStats.Stage("haze117.aerial");

		// t0/t1 are the per-frame resources; a resize recreates both, so the descriptors are rewritten
		// here instead of being cached.
		ID3D12Device device = _device!;
		uint increment = device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle handle = _srvHeap!.GetCPUDescriptorHandleForHeapStart();
		device.CreateSrvNoted(sceneColourCopy, null, handle);
		handle.Ptr = UIntPtr.Add(handle.Ptr, (int)increment);
		ShaderResourceViewDescription depthView = new()
		{
			// The frame depth is R32G8X24_Typeless, so the only float cast D3D12 allows from it is
			// R32_Float_X8X24_Typeless; naming plain R32_Float returns success but leaves the device in
			// a failed state and the next committed-resource creation fails with DEVICE_REMOVED.
			Format = Dx12Viewer.FrameDepthSrvFormat,
			ViewDimension = Multisampled ? Vortice.Direct3D12.ShaderResourceViewDimension.Texture2DMultisampled : Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
			Shader4ComponentMapping = 5768,
		};
		if (!Multisampled)
		{
			depthView.Texture2D = new Texture2DShaderResourceView { MostDetailedMip = 0, MipLevels = 1, PlaneSlice = 0 };
		}
		device.CreateSrvNoted(depth, depthView, handle);

		int slot = ((frameIndex % FrameCount) + FrameCount) % FrameCount;
		Span<float> mapped = _frameConstants!.Map<float>(0, FrameCount * (FrameSlotBytes / sizeof(float)));
		Span<float> target = mapped.Slice(slot * (FrameSlotBytes / sizeof(float)), PhysicalAtmosphere.RegisterCount);
		// The near-fade start is 0: <NearFadeDist>/<Scale> have no traced consumer (see
		// PhysicalAtmosphere.Report), so the air starts at the near plane rather than at 60 m.
		_atmosphere.Write(inverseViewProjection, cameraPosition, nearPlane, farPlane, 0f, seaLevel, target);
		_frameConstants.Unmap(0, null);

		ulong address = _frameConstants.GPUVirtualAddress + (ulong)(slot * FrameSlotBytes);
		list.SetGraphicsRootSignature(_rootSignature);
		list.SetDescriptorHeaps(_srvHeap);
		list.SetPipelineState(Multisampled ? _pipelineMultisampled! : _pipelineSingleSample!);
		list.SetGraphicsRootConstantBufferView(0, address);
		list.SetGraphicsRootDescriptorTable(1, _srvHeap.GetGPUDescriptorHandleForHeapStart());
		// The GPU handle of the LUT half of the heap (slot 2 is its first descriptor).
		GpuDescriptorHandle lutGpu = _srvHeap.GetGPUDescriptorHandleForHeapStart();
		lutGpu.Ptr += (ulong)(increment * 2u);
		list.SetGraphicsRootDescriptorTable(2, lutGpu);
		list.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
		list.DrawInstanced(3, 1, 0, 0);
		Draws++;
	}

	private static void Step(string name, Action action)
	{
		try
		{
			action();
		}
		catch (Exception ex)
		{
			throw new InvalidOperationException($"AerialPerspectivePass.Initialize step '{name}' failed: {ex.Message}", ex);
		}
	}

	/// <summary>
	/// No depth target and no depth test: the pass covers every pixel of the colour target it writes
	/// and returns the pixels with no surface (sky) unchanged. Two pixel shaders share the source; the
	/// multisampled one reads the depth as <c>Texture2DMS</c> because D3D12 has no other view of a
	/// multisampled resource.
	/// </summary>
	private void CreatePipeline(ID3D12Device device, Format colourFormat)
	{
		RootSignatureDescription1 rootDescription = new(
			RootSignatureFlags.AllowInputAssemblerInputLayout,
			[
				new RootParameter1(RootParameterType.ConstantBufferView, new RootDescriptor1(0, 0), ShaderVisibility.All),
				new RootParameter1(new RootDescriptorTable1([new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 2, 0, 0, 0, DescriptorRangeFlags.None)]), ShaderVisibility.Pixel),
				new RootParameter1(new RootDescriptorTable1([new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 2, 2, 0, 0, DescriptorRangeFlags.None)]), ShaderVisibility.Pixel),
			],
			[
				new StaticSamplerDescription(
					0,
					Filter.MinMagMipLinear,
					TextureAddressMode.Clamp,
					TextureAddressMode.Clamp,
					TextureAddressMode.Clamp,
					0f,
					1,
					ComparisonFunction.None,
					StaticBorderColor.OpaqueBlack,
					0f,
					float.MaxValue,
					ShaderVisibility.Pixel,
					0),
			]);
		_rootSignature = device.CreateRootSignature(rootDescription);

		_pipelineSingleSample = Create(device, colourFormat, multisampled: false);
		if (Multisampled)
		{
			_pipelineMultisampled = Create(device, colourFormat, multisampled: true);
		}
	}

	private ID3D12PipelineState Create(ID3D12Device device, Format colourFormat, bool multisampled)
	{
		GraphicsPipelineStateDescription description = new()
		{
			RootSignature = _rootSignature,
			VertexShader = PhysicalAtmosphereShader.Compile(DxcShaderStage.Vertex, "FullscreenVS"),
			PixelShader = PhysicalAtmosphereShader.Compile(DxcShaderStage.Pixel, "AerialPerspectivePS", multisampled),
			BlendState = BlendDescription.Opaque,
			RasterizerState = RasterizerDescription.CullNone,
			DepthStencilState = new DepthStencilDescription
			{
				DepthEnable = false,
				DepthWriteMask = DepthWriteMask.Zero,
				DepthFunc = ComparisonFunction.Always,
				StencilEnable = false,
			},
			PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
			RenderTargetFormats = [colourFormat],
			DepthStencilFormat = Format.Unknown,
			SampleDescription = new SampleDescription(1, 0),
			SampleMask = uint.MaxValue,
		};
		return device.CreateGraphicsPipelineState(description);
	}

	/// <summary>
	/// Four SRV slots: t0 scene copy, t1 depth, t2 transmittance LUT, t3 multi-scatter LUT. The two LUT
	/// descriptors are static (the sky pass owns the textures); the first two are rewritten per draw.
	/// </summary>
	private void CreateSrvHeap(ID3D12Device device)
	{
		_srvHeap = device.CreateDescriptorHeap(new DescriptorHeapDescription(
			DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView,
			4,
			DescriptorHeapFlags.ShaderVisible,
			0));
		uint increment = device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle handle = _srvHeap.GetCPUDescriptorHandleForHeapStart();
		handle.Ptr = UIntPtr.Add(handle.Ptr, (int)(increment * 2u));
		device.CreateSrvNoted(_transmittanceLut, null, handle);
		handle.Ptr = UIntPtr.Add(handle.Ptr, (int)increment);
		device.CreateSrvNoted(_multiscatLut, null, handle);
	}

	/// <inheritdoc />
	public void Dispose()
	{
		if (_disposed)
		{
			return;
		}
		_disposed = true;
		_pipelineSingleSample?.Dispose();
		_pipelineMultisampled?.Dispose();
		_rootSignature?.Dispose();
		_srvHeap?.Dispose();
		_frameConstants?.Dispose();
	}
}
