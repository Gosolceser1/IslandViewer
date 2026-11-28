using Vortice.Direct3D12;

namespace IslandEditor.Rendering.Passes;

/// <summary>
/// Upload-heap buffer creation shared by the passes. This helper lived beside the water pass; with the
/// water pass deleted it has its own file, because the bake targets, the eye-adaptation chain, the static
/// uploader and the viewer's own constant buffers all still need it.
/// </summary>
internal static class GpuUpload
{
	/// <summary>A committed buffer in the upload heap, in <c>GENERIC_READ</c>, ready to be mapped once.</summary>
	public static ID3D12Resource CreateBuffer(ID3D12Device device, ulong bytes)
	{
		return device.CreateCommittedResource(
			new HeapProperties(HeapType.Upload),
			HeapFlags.None,
			ResourceDescription.Buffer(bytes),
			ResourceStates.GenericRead,
			null);
	}
}
