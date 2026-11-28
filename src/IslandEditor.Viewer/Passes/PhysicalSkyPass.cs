using System.Numerics;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Dxc;

using IslandEditor.Rendering;
using IslandEditor.Rendering.Passes;

namespace IslandEditor.Viewer.Passes;

/// <summary>
/// Anno 117's sky pass: <c>fx/sky.fx:853-927</c> <c>csComputeSky</c> - the Rayleigh/Mie/ozone
/// single-scattering integral with the transmittance and multi-scatter LUTs - evaluated per pixel
/// instead of into the engine's sky cube, and drawn as a full-screen triangle at <c>z = 0.99999</c>
/// with <c>ZFunc LESS</c> so it fills only the pixels the opaque pass left at the cleared depth.
///
/// <para>
/// Every value it reads is the session's <see cref="PhysicalAtmosphere"/> (the document's
/// <c>&lt;PhysicalAtmosphere&gt;</c> block) or a LUT computed from that block on the CPU by the
/// shipped algorithms (<see cref="PhysicalAtmosphere.ComputeTransmittanceLut"/>,
/// <see cref="PhysicalAtmosphere.ComputeMultiscatLut"/>). The two LUT sizes are viewer choices and
/// <see cref="PhysicalAtmosphere.Report"/> prints them.
/// </para>
/// </summary>
internal sealed class PhysicalSkyPass : IDisposable
{
	/// <summary>Frames in flight; one constant-buffer slot per frame.</summary>
	private const int FrameCount = Dx12Viewer.FrameCount;

	/// <summary>A CBV must sit on a 256-byte boundary; the block is 96 dwords (384 B).</summary>
	private const int FrameSlotBytes = 512;

	/// <summary><c>D3D12_DEFAULT_SHADER_4_COMPONENT_MAPPING</c> (0x1688): identity RGBA mapping.</summary>
	private const uint DefaultComponentMapping = 5768;

	private ID3D12RootSignature? _rootSignature;
	private ID3D12PipelineState? _pipeline;
	private ID3D12PipelineState? _pipelineReflection;
	private ID3D12DescriptorHeap? _srvHeap;
	private ID3D12Resource? _frameConstants;
	private ID3D12Resource? _transmittanceLut;
	private ID3D12Resource? _multiscatLut;
	private PhysicalAtmosphere? _atmosphere;
	private bool _disposed;

	/// <summary>True once <see cref="Initialize"/> built the pipeline; <see cref="Draw"/> is a no-op before that.</summary>
	public bool IsReady => _pipeline != null;

	/// <summary>The transmittance LUT the pass reads (t2), exposed so the aerial-perspective pass binds the same one.</summary>
	internal ID3D12Resource? TransmittanceLutResource => _transmittanceLut;

	/// <summary>The multi-scatter LUT the pass reads (t3).</summary>
	internal ID3D12Resource? MultiscatLutResource => _multiscatLut;

	/// <summary>
	/// Builds the PSO, the two LUT textures and the constant buffer. The LUT texels come from
	/// <see cref="PhysicalAtmosphere"/>, which must already have run both computations.
	/// </summary>
	public void Initialize(ID3D12Device device, ID3D12CommandQueue queue, PhysicalAtmosphere atmosphere, Format colourFormat, Format depthFormat, int sampleCount = 1)
	{
		ObjectDisposedException.ThrowIf(_disposed, this);
		ArgumentNullException.ThrowIfNull(device);
		ArgumentNullException.ThrowIfNull(queue);
		ArgumentNullException.ThrowIfNull(atmosphere);
		if (IsReady)
		{
			throw new InvalidOperationException("PhysicalSkyPass.Initialize may only be called once; Dispose and create a new instance instead");
		}
		_atmosphere = atmosphere;

		Step("pipeline", () => CreatePipeline(device, colourFormat, depthFormat, sampleCount));
		Step("constants", () => _frameConstants = SkyGpuUpload.CreateUploadBuffer(device, FrameSlotBytes * FrameCount));
		Step("luts", () =>
		{
			_transmittanceLut = LutUpload.Create(device, queue, atmosphere.TransmittanceLut, PhysicalAtmosphere.TransmittanceWidth, PhysicalAtmosphere.TransmittanceHeight);
			_multiscatLut = LutUpload.Create(device, queue, atmosphere.MultiscatLut, PhysicalAtmosphere.MultiscatWidth, PhysicalAtmosphere.MultiscatHeight);
		});
		Step("descriptors", () => CreateSrvHeap(device));
	}

	/// <summary>
	/// One sky draw. The caller owns the render target, the depth buffer, the viewport and the
	/// scissor - the opaque phase does - exactly as the engine runs "Sky (after opaque)" inside its
	/// opaque group.
	/// </summary>
	public void Draw(ID3D12GraphicsCommandList list, Matrix4x4 inverseViewProjection, Vector3 cameraPosition, float nearPlane, float farPlane, int frameIndex)
	{
		DrawWith(list, _pipeline, inverseViewProjection, cameraPosition, nearPlane, farPlane, frameIndex);
	}

	/// <summary>
	/// The same sky into the engine's planar reflection map (<c>RT_REFLECTION_MAP_COLOR</c>, pass 8),
	/// with the mirrored camera's inverse view-projection. The reflection target is single-sampled, so
	/// this uses a 1x PSO even when the scene is multisampled. The water shader reflects the map where
	/// its alpha is non-zero (<c>water_reflection.fx:79-80</c>), which is what gives the sea a sky
	/// instead of the black it has when only the 1800 scattering function stands in for
	/// <c>cSkyRenderTarget</c>.
	/// </summary>
	public void DrawReflection(ID3D12GraphicsCommandList list, Matrix4x4 inverseMirrorViewProjection, Vector3 cameraPosition, float nearPlane, float farPlane, int frameIndex)
	{
		DrawWith(list, _pipelineReflection, inverseMirrorViewProjection, cameraPosition, nearPlane, farPlane, frameIndex);
	}

	private void DrawWith(ID3D12GraphicsCommandList list, ID3D12PipelineState? pipeline, Matrix4x4 inverseViewProjection, Vector3 cameraPosition, float nearPlane, float farPlane, int frameIndex)
	{
		ArgumentNullException.ThrowIfNull(list);
		if (!IsReady || _atmosphere == null || pipeline == null)
		{
			return;
		}

		// The 117 sky's per-frame CPU cost (register fill + one dispatch) against the frame's budget.
		using FrameStats.StageScope stage = FrameStats.Stage("sky117.sky");
		int slot = ((frameIndex % FrameCount) + FrameCount) % FrameCount;
		Span<float> mapped = _frameConstants!.Map<float>(0, FrameCount * (FrameSlotBytes / sizeof(float)));
		Span<float> target = mapped.Slice(slot * (FrameSlotBytes / sizeof(float)), PhysicalAtmosphere.RegisterCount);
		_atmosphere.Write(inverseViewProjection, cameraPosition, nearPlane, farPlane, 0f, 0f, target);
		_frameConstants.Unmap(0, null);

		ulong address = _frameConstants.GPUVirtualAddress + (ulong)(slot * FrameSlotBytes);
		list.SetGraphicsRootSignature(_rootSignature);
		list.SetDescriptorHeaps(_srvHeap!);
		list.SetPipelineState(pipeline);
		list.SetGraphicsRootConstantBufferView(0, address);
		list.SetGraphicsRootDescriptorTable(1, _srvHeap!.GetGPUDescriptorHandleForHeapStart());
		list.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
		list.DrawInstanced(3, 1, 0, 0);
	}

	private static void Step(string name, Action action)
	{
		try
		{
			action();
		}
		catch (Exception ex)
		{
			throw new InvalidOperationException($"PhysicalSkyPass.Initialize step '{name}' failed: {ex.Message}", ex);
		}
	}

	/// <summary>
	/// <c>sbSky</c> (<c>sky.fx:247-254</c>): <c>ZEnable TRUE</c>, <c>ZFunc LESS</c>,
	/// <c>ZWriteEnable FALSE</c>, no blend. The root signature is a root CBV (b0), one descriptor
	/// table for the two LUTs at t2/t3 and one static clamp sampler (s0) - 4 of the 64 root DWORDs.
	/// </summary>
	private void CreatePipeline(ID3D12Device device, Format colourFormat, Format depthFormat, int sampleCount)
	{
		RootSignatureDescription1 rootDescription = new(
			RootSignatureFlags.AllowInputAssemblerInputLayout,
			[
				new RootParameter1(RootParameterType.ConstantBufferView, new RootDescriptor1(0, 0), ShaderVisibility.All),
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

		_pipeline = CreatePipelineState(device, colourFormat, depthFormat, sampleCount);
		// The planar reflection map is always single-sampled (ReflectionPass.CreateTargets), so a
		// multisampled session needs its own PSO to draw the sky into it. That map has its own depth
		// buffer, so this PSO declares the reflection target's DSV format, not the frame depth's.
		if (sampleCount > 1)
		{
			_pipelineReflection = CreatePipelineState(device, colourFormat, ReflectionPass.DepthFormat, 1);
		}
	}

	private ID3D12PipelineState CreatePipelineState(ID3D12Device device, Format colourFormat, Format depthFormat, int sampleCount)
	{
		GraphicsPipelineStateDescription description = new()
		{
			RootSignature = _rootSignature,
			VertexShader = PhysicalAtmosphereShader.Compile(DxcShaderStage.Vertex, "FullscreenVS"),
			PixelShader = PhysicalAtmosphereShader.Compile(DxcShaderStage.Pixel, "PhysicalSkyPS"),
			BlendState = BlendDescription.Opaque,
			RasterizerState = RasterizerDescription.CullNone,
			DepthStencilState = new DepthStencilDescription
			{
				DepthEnable = true,
				DepthWriteMask = DepthWriteMask.Zero,
				DepthFunc = ComparisonFunction.Less,
				StencilEnable = false,
			},
			PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
			RenderTargetFormats = [colourFormat],
			DepthStencilFormat = depthFormat,
			SampleDescription = new SampleDescription((uint)Math.Max(1, sampleCount), 0),
			SampleMask = uint.MaxValue,
		};
		return device.CreateGraphicsPipelineState(description);
	}

	/// <summary>Two SRV slots in the order the shader declares them: t2 transmittance, t3 multi-scatter.</summary>
	private void CreateSrvHeap(ID3D12Device device)
	{
		_srvHeap = device.CreateDescriptorHeap(new DescriptorHeapDescription(
			DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView,
			2,
			DescriptorHeapFlags.ShaderVisible,
			0));
		uint increment = device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle handle = _srvHeap.GetCPUDescriptorHandleForHeapStart();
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
		_pipeline?.Dispose();
		_pipelineReflection?.Dispose();
		_rootSignature?.Dispose();
		_srvHeap?.Dispose();
		_frameConstants?.Dispose();
		_transmittanceLut?.Dispose();
		_multiscatLut?.Dispose();	}
}
