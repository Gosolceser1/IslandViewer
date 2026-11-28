using Vortice.Direct3D12;
using Vortice.DXGI;

namespace IslandEditor.Rendering.Passes;

/// <summary>
/// Uploads a CPU-computed RGBA float LUT as one 2D texture. The row pitch and the total size always
/// come from <c>GetCopyableFootprints</c>: D3D12 requires a buffer-to-texture copy's source row pitch
/// to be 256-byte aligned, so a hand-computed payload is invalid even when the texel data is smaller
/// (<c>SkyGpuUpload.CreateCube</c> records the E_INVALIDARG this produced for a 4x4 face).
/// </summary>
internal static class LutUpload
{
	/// <summary>Creates and fills one <c>R32G32B32A32_FLOAT</c> texture, left in PIXEL_SHADER_RESOURCE.</summary>
	internal static ID3D12Resource Create(ID3D12Device device, ID3D12CommandQueue queue, float[] rgba, int width, int height)
	{
		ArgumentNullException.ThrowIfNull(device);
		ArgumentNullException.ThrowIfNull(queue);
		ArgumentNullException.ThrowIfNull(rgba);
		if (rgba.Length < width * height * 4)
		{
			throw new ArgumentException($"the LUT payload is {rgba.Length} floats but {width}x{height}x4 = {width * height * 4} are needed", nameof(rgba));
		}

		ResourceDescription description = new()
		{
			Dimension = ResourceDimension.Texture2D,
			Alignment = 0,
			Width = (ulong)width,
			Height = (uint)height,
			DepthOrArraySize = 1,
			MipLevels = 1,
			Format = Format.R32G32B32A32_Float,
			SampleDescription = new SampleDescription(1, 0),
			Layout = TextureLayout.Unknown,
			Flags = ResourceFlags.None,
		};
		ID3D12Resource texture = device.CreateCommittedResource(
			new HeapProperties(HeapType.Default), HeapFlags.None, description, ResourceStates.CopyDest, null);

		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[1];
		uint[] rowCounts = new uint[1];
		ulong[] rowSizes = new ulong[1];
		device.GetCopyableFootprints(description, 0, 1, 0, footprints, rowCounts, rowSizes, out ulong totalBytes);

		using ID3D12Resource upload = SkyGpuUpload.CreateUploadBuffer(device, totalBytes);
		Span<byte> mapped = upload.Map<byte>(0, (int)totalBytes);
		mapped.Clear();
		int rowFloats = width * 4;
		for (int y = 0; y < height; y++)
		{
			int source = y * rowFloats;
			int destination = (int)footprints[0].Offset + y * (int)footprints[0].Footprint.RowPitch;
			for (int i = 0; i < rowFloats; i++)
			{
				BitConverter.TryWriteBytes(mapped[(destination + i * 4)..], rgba[source + i]);
			}
		}
		upload.Unmap(0, null);

		SkyGpuUpload.UploadAndSubmit(device, device.CreateCommandAllocator(CommandListType.Direct), (list) =>
		{
			list.CopyTextureRegion(
				new TextureCopyLocation(texture, 0), 0, 0, 0,
				new TextureCopyLocation(upload, footprints[0]), null);
			list.ResourceBarrierTransition(texture, ResourceStates.CopyDest, ResourceStates.PixelShaderResource);
		}, queue);
		return texture;
	}
}
