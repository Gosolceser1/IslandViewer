using Vortice.Direct3D12;

namespace IslandEditor.Rendering.Passes;

/// <summary>The shipped sky cube map file layout: a DXT5 (BC3) DDS cube with six faces, each with its full mip chain.</summary>
internal static class SkyCubeDds
{
	/// <summary>DDS header size; the shipped sky box header says <c>dwSize 124</c> at +4.</summary>
	internal const int DdsHeaderBytes = 128;

	private const uint DdsMagic = 0x20534444u;

	/// <summary>
	/// <c>'DXT5'</c> little-endian = <c>0x35545844</c>. The engine's DDS loader maps it to
	/// <c>BC3_UNORM</c> (docs/anno1800/ANNO1800-05-TEXTURES-DDS-PNG.md:240, loader <c>0x141db9090</c>), which is why the cube is
	/// uploaded block-compressed and <c>GammaToLinear</c> happens in the shader
	/// (<c>functions_sky.fxh:38-39</c>) rather than in an <c>_SRGB</c> format.
	/// </summary>
	private const uint DdsFourCcDxt5 = 0x35545844u;

	/// <summary><c>DDSCAPS2_CUBEMAP</c> (0x200) plus the six face bits (0xFC00).</summary>
	private const uint DdsCaps2Cube = 0x0000FE00u;

	/// <summary>BC3 stores one 16-byte block per 4x4 texel tile.</summary>
	private const uint Bc3BlockBytes = 16;

	/// <summary>A cube has six faces: the six face bits of <see cref="DdsCaps2Cube"/>.</summary>
	internal const int CubeFaces = 6;

	/// <summary>
	/// Validates the shipped DDS header. Only the DXT5 cube layout is accepted, because that is what
	/// the shipped sky boxes are; any other format is reported instead of decoded.
	/// </summary>
	internal static bool TryReadHeader(byte[] dds, out uint width, out uint height, out int mips, out string reason)
	{
		width = 0;
		height = 0;
		mips = 0;
		reason = "";
		if (dds.Length < DdsHeaderBytes || BitConverter.ToUInt32(dds, 0) != DdsMagic)
		{
			reason = "not a DDS (magic)";
			return false;
		}
		height = BitConverter.ToUInt32(dds, 12);
		width = BitConverter.ToUInt32(dds, 16);
		mips = BitConverter.ToInt32(dds, 28);
		uint pixelFlags = BitConverter.ToUInt32(dds, 80);
		uint fourCc = BitConverter.ToUInt32(dds, 84);
		uint caps2 = BitConverter.ToUInt32(dds, 112);
		if (mips <= 0)
		{
			mips = 1;
		}
		if ((pixelFlags & 0x4u) == 0 || fourCc != DdsFourCcDxt5)
		{
			reason = $"fourCC 0x{fourCc:X8} is not 'DXT5'";
			return false;
		}
		if ((caps2 & DdsCaps2Cube) != DdsCaps2Cube)
		{
			reason = $"caps2 0x{caps2:X8} does not carry the cubemap + six-face bits";
			return false;
		}
		if (width == 0 || height == 0 || width != height)
		{
			reason = $"{width}x{height} is not a square cube face";
			return false;
		}
		long needed = DdsHeaderBytes;
		for (int mip = 0; mip < mips; mip++)
		{
			(uint rowBytes, uint rows) = Bc3Footprint(width >> mip, height >> mip);
			needed += (long)CubeFaces * rowBytes * rows;
		}
		if (dds.Length < needed)
		{
			reason = $"the {mips}-mip chain needs {needed} B, the file has {dds.Length} B";
			return false;
		}
		return true;
	}

	/// <summary>
	/// Copies every face and mip of <paramref name="dds"/> into the mapped upload buffer at the
	/// row pitches <c>GetCopyableFootprints</c> returned.
	/// </summary>
	internal static void CopySubresources(byte[] dds, uint width, uint height, int mips, PlacedSubresourceFootPrint[] footprints, Span<byte> mapped)
	{
		// The DDS stores each face's full mip chain back to back, so subresource i of the GPU
		// resource (mip + slice * mipLevels) is face * mips + mip of the file.
		int source = DdsHeaderBytes;
		for (int face = 0; face < CubeFaces; face++)
		{
			for (int mip = 0; mip < mips; mip++)
			{
				int subresource = face * mips + mip;
				(uint rowBytes, uint rows) = Bc3Footprint(width >> mip, height >> mip);
				long destination = (long)footprints[subresource].Offset;
				uint rowPitch = footprints[subresource].Footprint.RowPitch;
				for (uint row = 0; row < rows; row++)
				{
					dds.AsSpan(source + (int)(row * rowBytes), (int)rowBytes)
						.CopyTo(mapped.Slice((int)(destination + row * rowPitch), (int)rowBytes));
				}
				source += (int)(rowBytes * rows);
			}
		}
	}

	/// <summary>Bytes per row and row count of one BC3 mip: one 16-byte block per 4x4 texel tile.</summary>
	internal static (uint RowBytes, uint Rows) Bc3Footprint(uint width, uint height)
	{
		uint blocksX = Math.Max(1u, (width + 3) / 4);
		uint blocksY = Math.Max(1u, (height + 3) / 4);
		return (blocksX * Bc3BlockBytes, blocksY);
	}
}
