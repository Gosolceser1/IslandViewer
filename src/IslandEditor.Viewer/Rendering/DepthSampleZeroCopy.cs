using Vortice.Direct3D12;
using Vortice.Dxc;
using Vortice.DXGI;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>
/// Single-sample copy of the multisampled frame depth for the shipped Anno 1800 inland-water pass.
///
/// <para>The shipped <c>water_inland_water.fx</c> declares <c>cDepthBufferCopy</c> as a plain
/// <c>Texture2D</c> (its compiled <c>.fxo</c> binds a non-MS view, as the capture's inland draws do).
/// Binding a <c>Texture2DMS</c> view there is undefined and reads garbage. D3D12 has no depth resolve
/// for <c>R32G8X24</c>, so this compute pass loads sample 0 into an <c>R32_FLOAT</c> texture.
/// Viewer rendering rule: the sample count is the viewer's MSAA setting (the device input), and
/// sample 0 is the same pick every other viewer depth reader makes under MSAA. Only used when
/// MSAA &gt; 1; at 1x the frame depth copy is already single-sampled.</para>
/// </summary>
internal sealed class DepthSampleZeroCopy : IDisposable
{
	private const string Source = @"
Texture2DMS<float> cSource : register(t0);
RWTexture2D<float> cTarget : register(u0);
[numthreads(8, 8, 1)]
void CopySampleZero(uint3 id : SV_DispatchThreadID)
{
	uint w, h, n;
	cSource.GetDimensions(w, h, n);
	if (id.x < w && id.y < h)
	{
		cTarget[id.xy] = cSource.Load(int2(id.xy), 0);
	}
}";

	private readonly ID3D12Device _device;
	private readonly ID3D12RootSignature _root;
	private readonly ID3D12PipelineState _pipeline;
	private readonly ID3D12DescriptorHeap _heap;
	private readonly uint _increment;
	private int _width;
	private int _height;

	/// <summary>The single-sample depth (<c>R32_FLOAT</c>), in <c>PIXEL_SHADER_RESOURCE</c> between copies.</summary>
	public ID3D12Resource? Target { get; private set; }

	public DepthSampleZeroCopy(ID3D12Device device)
	{
		_device = device;
		_root = device.CreateRootSignature(new RootSignatureDescription1(
			RootSignatureFlags.None,
			[
				new RootParameter1(new RootDescriptorTable1([new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 1, 0, 0, 0, DescriptorRangeFlags.DescriptorsVolatile)]), ShaderVisibility.All),
				new RootParameter1(new RootDescriptorTable1([new DescriptorRange1(DescriptorRangeType.UnorderedAccessView, 1, 0, 0, 0, DescriptorRangeFlags.DescriptorsVolatile)]), ShaderVisibility.All),
			],
			[]));
		byte[] bytecode = ShaderBytecodeCache.GetOrCompile("Compute", "CopySampleZero", "Model6_0", "DepthSampleZeroCopy", Source, () =>
		{
			DxcCompilerOptions options = new() { ShaderModel = DxcShaderModel.Model6_0 };
			using IDxcResult result = DxcCompiler.Compile(DxcShaderStage.Compute, Source, "CopySampleZero", options, "DepthSampleZeroCopy", null, null, []);
			if (!result.GetStatus().Success)
			{
				throw new InvalidOperationException($"DXC Compute/CopySampleZero: {result.GetErrors()}");
			}
			return result.GetObjectBytecodeArray();
		});
		_pipeline = device.CreateComputePipelineState(new ComputePipelineStateDescription { RootSignature = _root, ComputeShader = bytecode });
		_heap = device.CreateDescriptorHeap(new DescriptorHeapDescription(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, 2, DescriptorHeapFlags.ShaderVisible, 0));
		_increment = device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
	}

	/// <summary>(Re)creates the target for the multisampled <paramref name="source"/> and writes both views.</summary>
	public void Resize(ID3D12Resource source, Format sourceSrvFormat, int width, int height)
	{
		Target?.Dispose();
		_width = width;
		_height = height;
		Target = _device.CreateCommittedResource(
			new HeapProperties(HeapType.Default),
			HeapFlags.None,
			ResourceDescription.Texture2D(Format.R32_Float, (uint)width, (uint)height, 1, 1, 1, 0, ResourceFlags.AllowUnorderedAccess),
			ResourceStates.PixelShaderResource,
			null);
		CpuDescriptorHandle cpu = _heap.GetCPUDescriptorHandleForHeapStart();
		_device.CreateSrvNoted(source, new ShaderResourceViewDescription
		{
			Format = sourceSrvFormat,
			ViewDimension = ShaderResourceViewDimension.Texture2DMultisampled,
			Shader4ComponentMapping = 5768,
		}, cpu);
		cpu.Ptr += _increment;
		_device.CreateUnorderedAccessView(Target, null, new UnorderedAccessViewDescription
		{
			Format = Format.R32_Float,
			ViewDimension = UnorderedAccessViewDimension.Texture2D,
		}, cpu);
	}

	/// <summary>Copies sample 0. <paramref name="source"/> must be readable by a non-pixel shader.</summary>
	public void Copy(ID3D12GraphicsCommandList list)
	{
		if (Target == null)
		{
			return;
		}
		list.ResourceBarrierTransition(Target, ResourceStates.PixelShaderResource, ResourceStates.UnorderedAccess);
		list.SetDescriptorHeaps(_heap);
		list.SetComputeRootSignature(_root);
		list.SetPipelineState(_pipeline);
		GpuDescriptorHandle gpu = _heap.GetGPUDescriptorHandleForHeapStart();
		list.SetComputeRootDescriptorTable(0, gpu);
		gpu.Ptr += _increment;
		list.SetComputeRootDescriptorTable(1, gpu);
		list.Dispatch((uint)((_width + 7) / 8), (uint)((_height + 7) / 8), 1);
		list.ResourceBarrierTransition(Target, ResourceStates.UnorderedAccess, ResourceStates.PixelShaderResource);
	}

	public void Dispose()
	{
		Target?.Dispose();
		_heap.Dispose();
		_pipeline.Dispose();
		_root.Dispose();
	}
}
