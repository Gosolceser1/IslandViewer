using Vortice.Direct3D12;

namespace IslandEditor.Rendering;

/// <summary>
/// One way to create a descriptor heap: type, count, flags, node mask 0. The engine never uses a
/// non-zero node mask (single adapter), and every heap in the viewer is one of the three standard
/// types, so the rule is written once instead of at every call site.
/// </summary>
internal static class DescriptorHeapFactory
{
	public static ID3D12DescriptorHeap Create(ID3D12Device device, DescriptorHeapType type, uint count, DescriptorHeapFlags flags = DescriptorHeapFlags.None) =>
		device.CreateDescriptorHeap(new DescriptorHeapDescription(type, count, flags, 0));

	public static ID3D12DescriptorHeap CreateShaderVisibleSrv(ID3D12Device device, uint count) =>
		Create(device, DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, count, DescriptorHeapFlags.ShaderVisible);
}
