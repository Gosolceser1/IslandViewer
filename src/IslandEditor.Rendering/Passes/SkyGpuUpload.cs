using Vortice.Direct3D12;
using Vortice.DXGI;

namespace IslandEditor.Rendering.Passes;

/// <summary>One-shot GPU uploads for the sky pass: upload buffers and block-compressed cube maps.</summary>
internal static class SkyGpuUpload
{
	/// <summary>
	/// The 4x4 BC3_UNORM cube every unbound slot points at: one 16-byte block per face, six faces, one
	/// mip. Its content is never sampled (the shader only reads a cube behind a <c>cSkyParams</c> flag
	/// of 1), it only keeps the descriptor valid.
	/// </summary>
	internal static ResourceDescription DummyCubeDescription()
	{
		return CubeDescription(4, 4, 1);
	}

	/// <summary>A BC3_UNORM cube texture: six array slices, the given mip count.</summary>
	internal static ResourceDescription CubeDescription(uint width, uint height, ushort mips)
	{
		return new ResourceDescription
		{
			Dimension = ResourceDimension.Texture2D,
			Alignment = 0,
			Width = width,
			Height = height,
			DepthOrArraySize = SkyCubeDds.CubeFaces,
			MipLevels = mips,
			Format = Format.BC3_UNorm,
			SampleDescription = new SampleDescription(1, 0),
			Layout = TextureLayout.Unknown,
			Flags = ResourceFlags.None,
		};
	}

	/// <summary>
	/// Creates one cube resource and fills it from <paramref name="fill"/>, which writes each
	/// subresource's payload into the mapped upload buffer at
	/// <c>footprints[i].Offset + row * footprints[i].Footprint.RowPitch</c>.
	///
	/// <para>
	/// The upload buffer's size and row pitches ALWAYS come from <c>GetCopyableFootprints</c>. D3D12
	/// requires the source row pitch of a buffer-to-texture copy to be
	/// <c>D3D12_TEXTURE_DATA_PITCH_ALIGNMENT</c> (256) aligned, so a hand-computed payload size is
	/// invalid even when the data is smaller: a 4x4 BC3 face is 16 bytes of blocks but occupies a
	/// 256-byte row, and a 96-byte buffer for the six-face dummy failed <c>CopyTextureRegion</c> with
	/// E_INVALIDARG at <c>SkyPass.Initialize step 'dummy-copy'</c> (measured on the first run).
	/// </para>
	/// </summary>
	internal static ID3D12Resource CreateCube(
		ID3D12Device device,
		ID3D12CommandQueue queue,
		ResourceDescription description,
		uint subresourceCount,
		Action<PlacedSubresourceFootPrint[], Span<byte>> fill)
	{
		ID3D12Resource cube = device.CreateCommittedResource(
			new HeapProperties(HeapType.Default), HeapFlags.None, description, ResourceStates.CopyDest, null);

		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[subresourceCount];
		uint[] rowCounts = new uint[subresourceCount];
		ulong[] rowSizes = new ulong[subresourceCount];
		device.GetCopyableFootprints(description, 0, subresourceCount, 0, footprints, rowCounts, rowSizes, out ulong totalBytes);

		using ID3D12Resource upload = CreateUploadBuffer(device, totalBytes);
		Span<byte> mapped = upload.Map<byte>(0, (int)totalBytes);
		mapped.Clear();
		fill(footprints, mapped);
		upload.Unmap(0, null);

		UploadAndSubmit(device, device.CreateCommandAllocator(CommandListType.Direct), (list) =>
		{
			for (uint subresource = 0; subresource < subresourceCount; subresource++)
			{
				list.CopyTextureRegion(
					new TextureCopyLocation(cube, subresource), 0, 0, 0,
					new TextureCopyLocation(upload, footprints[subresource]), null);
			}
			list.ResourceBarrierTransition(cube, ResourceStates.CopyDest, ResourceStates.PixelShaderResource);
		}, queue);
		return cube;
	}

	/// <summary>
	/// Records <paramref name="record"/>, submits it and waits for the GPU. The allocator and the list
	/// are this call's own, so nothing the frame loop owns is touched; the queue is the session's and
	/// must be idle (the viewer calls <see cref="SkyPass.Initialize"/> from its init, before the first frame).
	/// </summary>
	internal static void UploadAndSubmit(ID3D12Device device, ID3D12CommandAllocator allocator, Action<ID3D12GraphicsCommandList> record, ID3D12CommandQueue queue)
	{
		ID3D12GraphicsCommandList? list = null;
		try
		{
			list = device.CreateCommandList<ID3D12GraphicsCommandList>(0, CommandListType.Direct, allocator, null);
			record(list);
			list.Close();
			queue.ExecuteCommandLists([list]);
			using ID3D12Fence fence = device.CreateFence(0, FenceFlags.None);
			using AutoResetEvent completed = new(false);
			queue.Signal(fence, 1);
			if (fence.CompletedValue < 1)
			{
				fence.SetEventOnCompletion(1, completed);
				completed.WaitOne();
			}
		}
		finally
		{
			// The list must be released before its allocator (D3D12 command-allocator rule).
			list?.Dispose();
			allocator.Dispose();
		}
	}

	internal static ID3D12Resource CreateUploadBuffer(ID3D12Device device, ulong bytes)
	{
		ResourceDescription description = ResourceDescription.Buffer(bytes, ResourceFlags.None, 0);
		return device.CreateCommittedResource(new HeapProperties(HeapType.Upload), HeapFlags.None, description, ResourceStates.GenericRead, null);
	}
}
