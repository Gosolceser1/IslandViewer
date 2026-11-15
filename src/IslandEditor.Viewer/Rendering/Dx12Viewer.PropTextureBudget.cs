using System.Text.RegularExpressions;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace IslandEditor.Viewer;

/// <summary>
/// Prop textures loaded the way Anno 1800's texture manager keeps them: the shipped BC blocks with the file's own mips
/// (no RGBA8 decode), at the full level while the TMMU budget accepts it and otherwise at the downgraded level
/// (<c>TextureManager_ResolveDowngradedPath 0x141ec1830</c>: the coarsest shipped level from 2 down to the level above
/// the full one). See <see cref="TextureMemoryBudget"/>.
/// </summary>
public sealed partial class Dx12Viewer
{
	private static readonly Regex LevelSuffix = new(@"_(\d)\.dds$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	/// <summary>
	/// Loads one prop texture into <paramref name="handle"/>; null when the file is missing or cannot be read.
	/// <paramref name="normalMips"/> only matters for the decode fallback (a non-BC file).
	/// </summary>
	private ID3D12Resource? LoadPropTextureBudgeted(string path, Func<string, byte[]?> reader, CpuDescriptorHandle handle, bool normalMips, out string error)
	{
		error = "";
		byte[]? data = reader(path);
		if (data == null)
		{
			error = "not in the game index";
			return null;
		}
		bool full = true;
		ulong size = GpuBytes(data);
		if (_textureBudget is { Enabled: true } budget && !budget.Accepts(size)
			&& LevelSuffix.Match(path) is { Success: true } match)
		{
			int fullLevel = match.Groups[1].Value[0] - '0';
			string stem = path[..match.Index];
			for (int level = 2; level > fullLevel; level--)
			{
				if (reader($"{stem}_{level}.dds") is { } downgraded)
				{
					data = downgraded;
					size = GpuBytes(data);
					full = false;
					break;
				}
			}
		}
		_textureBudget?.Add(size, full);

		if (RawDds.TryParse(data, out RawDds? raw) && raw != null)
		{
			return UploadRawDds(raw, data, handle);
		}
		DdsImage? image = DecodePropTexture(data, out error);
		return image == null ? null : UploadPropTexture(image.Rgba, image.Width, image.Height, handle, normalMips);
	}

	/// <summary>The bytes a file occupies on the GPU: the BC chain as shipped, else RGBA8 with a full mip chain (the decode path).</summary>
	private static ulong GpuBytes(byte[] data)
	{
		if (RawDds.TryParse(data, out RawDds? raw) && raw != null)
		{
			ulong total = 0;
			for (int level = 0; level < raw.Levels; level++)
			{
				total += (ulong)raw.Pitches[level] * (ulong)raw.Rows[level];
			}
			return total;
		}
		if (data.Length < 20)
		{
			return 0;
		}
		ulong width = BitConverter.ToUInt32(data, 16), height = BitConverter.ToUInt32(data, 12);
		return width * height * 4 * 4 / 3;
	}

	/// <summary>The shipped blocks and mips as one Texture2D, with the SRV mapping that keeps the decoder's BC4 channels.</summary>
	private ID3D12Resource UploadRawDds(RawDds raw, byte[] data, CpuDescriptorHandle handle)
	{
		ID3D12Resource texture = UploadRawDdsTexture(raw, data, handle);
		_propTextureResources.Add(texture);
		return texture;
	}

	/// <summary><see cref="UploadRawDds"/> without registering the resource with the prop list; the caller owns it.</summary>
	private ID3D12Resource UploadRawDdsTexture(RawDds raw, byte[] data, CpuDescriptorHandle handle)
	{
		// A volume (waves_small_xz/y.dds: BC6H 512x512x48; noise_3d.dds: R8 64^3) is a Texture3D whose level
		// holds one slice after another. Building a Texture2D here would upload the first slice of every level
		// while reporting success, so the volume gets its own resource and a per-slice copy.
		if (raw.Depth > 1)
		{
			return UploadRawDdsVolume(raw, data, handle);
		}
		ResourceDescription description = ResourceDescription.Texture2D(raw.Format, (uint)raw.Width, (uint)raw.Height, 1, (ushort)raw.Levels);
		ID3D12Resource texture = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None, description, ResourceStates.CopyDest, null);
		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[raw.Levels];
		_device.GetCopyableFootprints(description, 0, (uint)raw.Levels, 0, footprints, new uint[raw.Levels], new ulong[raw.Levels], out ulong totalBytes);
		ID3D12Resource upload = CreateTransferBuffer(totalBytes);
		Span<byte> mapped = upload.Map<byte>(0, (int)totalBytes);
		for (int level = 0; level < raw.Levels; level++)
		{
			int pitch = raw.Pitches[level];
			for (int row = 0; row < raw.Rows[level]; row++)
			{
				data.AsSpan(raw.Offsets[level] + (row * pitch), pitch)
					.CopyTo(mapped.Slice((int)footprints[level].Offset + (row * (int)footprints[level].Footprint.RowPitch), pitch));
			}
		}
		upload.Unmap(0, null);
		SubmitCopy(list =>
		{
			for (int level = 0; level < raw.Levels; level++)
			{
				list.CopyTextureRegion(new TextureCopyLocation(texture, (uint)level), 0, 0, 0, new TextureCopyLocation(upload, footprints[level]), null);
			}
			list.ResourceBarrierTransition(texture, ResourceStates.CopyDest, ResourceStates.PixelShaderResource);
		});
		_device.CreateShaderResourceView(texture, new ShaderResourceViewDescription
		{
			Format = raw.Format,
			ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
			Shader4ComponentMapping = (uint)raw.ComponentMapping,
			Texture2D = new Texture2DShaderResourceView { MipLevels = (uint)raw.Levels },
		}, handle);
		return texture;
	}

	/// <summary>
	/// Uploads a volume (<c>dwDepth &gt; 1</c>) as a <c>Texture3D</c>: one slice after another per level, copied
	/// into the footprint the runtime assigns. The shipped cases are <c>waves_small_xz/y.dds</c> (BC6H
	/// 512×512×48) and <c>noise_3d.dds</c> (R8 64³).
	/// </summary>
	private ID3D12Resource UploadRawDdsVolume(RawDds raw, byte[] data, CpuDescriptorHandle handle)
	{
		ResourceDescription description = ResourceDescription.Texture3D(raw.Format, (uint)raw.Width, (uint)raw.Height, (ushort)raw.Depth, (ushort)raw.Levels);
		ID3D12Resource texture = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None, description, ResourceStates.CopyDest, null);
		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[raw.Levels];
		_device.GetCopyableFootprints(description, 0, (uint)raw.Levels, 0, footprints, new uint[raw.Levels], new ulong[raw.Levels], out ulong totalBytes);
		ID3D12Resource upload = CreateTransferBuffer(totalBytes);
		Span<byte> mapped = upload.Map<byte>(0, (int)totalBytes);
		for (int level = 0; level < raw.Levels; level++)
		{
			int rows = raw.Rows[level], pitch = raw.Pitches[level];
			int slices = Math.Max(1, raw.Depth >> level);
			int sourceSlice = pitch * rows;
			int targetSlice = (int)footprints[level].Footprint.RowPitch * rows;
			for (int slice = 0; slice < slices; slice++)
			{
				for (int row = 0; row < rows; row++)
				{
					data.AsSpan(raw.Offsets[level] + (slice * sourceSlice) + (row * pitch), pitch)
						.CopyTo(mapped.Slice((int)footprints[level].Offset + (slice * targetSlice) + (row * (int)footprints[level].Footprint.RowPitch), pitch));
				}
			}
		}
		upload.Unmap(0, null);
		SubmitCopy(list =>
		{
			for (int level = 0; level < raw.Levels; level++)
			{
				list.CopyTextureRegion(new TextureCopyLocation(texture, (uint)level), 0, 0, 0, new TextureCopyLocation(upload, footprints[level]), null);
			}
			list.ResourceBarrierTransition(texture, ResourceStates.CopyDest, ResourceStates.PixelShaderResource);
		});
		_device.CreateShaderResourceView(texture, new ShaderResourceViewDescription
		{
			Format = raw.Format,
			ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture3D,
			Shader4ComponentMapping = (uint)raw.ComponentMapping,
			Texture3D = new Texture3DShaderResourceView { MipLevels = (uint)raw.Levels },
		}, handle);
		return texture;
	}
}
