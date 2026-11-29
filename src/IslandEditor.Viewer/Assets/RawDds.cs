using System.Buffers.Binary;
using Vortice.DXGI;

namespace IslandEditor.Viewer;

/// <summary>
/// A shipped <c>.dds</c> as it is on disk: its DXGI format, size, depth and its own mip chain, for upload
/// without decoding (the engine binds the shipped blocks; decoding to RGBA8 costs 4-8x the memory).
/// </summary>
/// <remarks>
/// Block-compressed BC1-BC7 with a top level that is a multiple of 4 qualify, and so do the uncompressed
/// formats the water/terrain data actually ships: <c>R8_UNORM</c> (the 64³ <c>noise_3d.dds</c> volume) and
/// <c>R16G16B16A16_FLOAT</c> (the legacy D3DFMT 113 <c>perlin_noise.dds</c>). <see cref="Depth"/> is the DDS
/// header's <c>dwDepth</c> (offset 24): 1 for a 2D texture or cube face, &gt;1 for a volume, and a volume's
/// chain is per-slice — ignoring it (as this reader did) silently truncated every 3D texture to one slice.
/// </remarks>
internal sealed record RawDds(Format Format, int Width, int Height, int Levels, int[] Offsets, int[] Pitches, int[] Rows, bool ReplicateRed, int Depth = 1)
{
	/// <summary>DDS_PIXELFORMAT flags: <c>DDPF_FOURCC</c>, <c>DDPF_RGB</c> and <c>DDPF_LUMINANCE</c> (offsets 80/84).</summary>
	private const uint FourCcFlag = 0x4, RgbFlag = 0x40, LuminanceFlag = 0x20000, Dx10 = 0x30315844;

	/// <summary>D3DFMT_A16B16G16R16F, the legacy code <c>perlin_noise.dds</c> carries instead of a string FourCC.</summary>
	private const uint D3dFmtA16B16G16R16F = 113;

	public static bool TryParse(byte[] bytes, out RawDds? raw)
	{
		raw = null;
		if (bytes.Length < 128 || BinaryPrimitives.ReadUInt32LittleEndian(bytes) != 0x20534444u)
		{
			return false;
		}
		int height = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(12));
		int width = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(16));
		int depth = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(24));
		int levels = Math.Max(1, BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(28)));
		if (depth <= 0)
		{
			depth = 1;
		}
		uint flags = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(80));
		uint fourCc = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(84));
		if (width <= 0 || height <= 0)
		{
			return false;
		}
		bool dx10 = (flags & FourCcFlag) != 0 && fourCc == Dx10;
		Format format;
		if ((flags & FourCcFlag) != 0)
		{
			format = dx10
				? BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(128)) switch
				{
					// Only the typed UNORM/SRGB ids the engine accepts (0x141db9642, ANNO1800-05 §6.1):
					// 70/73/76/79/82/94/97 are TYPELESS and 81/84 are SNORM, all refused by the engine.
					// Mapping them onto the concrete UNORM format would upload bytes the engine never
					// samples; leave them Unknown so TryParse reports the refusal.
					71 or 72 => Format.BC1_UNorm,
					74 or 75 => Format.BC2_UNorm,
					77 or 78 => Format.BC3_UNorm,
					80 => Format.BC4_UNorm,
					83 => Format.BC5_UNorm,
					95 => Format.BC6H_Uf16,
					96 => Format.BC6H_Sf16,
					98 or 99 => Format.BC7_UNorm,
					61 => Format.R8_UNorm,
					28 or 29 => Format.R8G8B8A8_UNorm,
					87 or 91 => Format.B8G8R8A8_UNorm,
					_ => Format.Unknown,
				}
				: fourCc switch
				{
					D3dFmtA16B16G16R16F => Format.R16G16B16A16_Float,
					_ => System.Text.Encoding.ASCII.GetString(bytes.AsSpan(84, 4)) switch
					{
						"DXT1" => Format.BC1_UNorm,
						"DXT2" or "DXT3" => Format.BC2_UNorm,
						"DXT4" or "DXT5" => Format.BC3_UNorm,
						"ATI1" or "BC4U" => Format.BC4_UNorm,
						"ATI2" or "BC5U" => Format.BC5_UNorm,
						_ => Format.Unknown,
					},
				};
		}
		else if ((flags & (RgbFlag | LuminanceFlag)) != 0)
		{
			// An uncompressed surface states its layout as channel masks, not as a FourCC. noise_3d.dds
			// (the R8 64^3 volume the ocean samples) is DDPF_LUMINANCE, 8 bits, R mask 0x000000FF; the
			// engine maps that header to DXGI 61 by its own reverse table (DdsFormatTables).
			uint bits = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(88));
			uint red = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(92));
			uint green = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(96));
			uint blue = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(100));
			uint alpha = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(104));
			format = (bits, red, green, blue, alpha) switch
			{
				(8, 0x000000FF, 0, 0, 0) => Format.R8_UNorm,
				(32, 0x000000FF, 0x0000FF00, 0x00FF0000, 0xFF000000) => Format.B8G8R8A8_UNorm,
				(32, 0x00FF0000, 0x0000FF00, 0x000000FF, 0xFF000000) => Format.R8G8B8A8_UNorm,
				_ => Format.Unknown,
			};
		}
		else
		{
			return false;
		}
		int blockBytes = BlockBytes(format);
		if (blockBytes == 0)
		{
			return false;
		}
		// A block format needs a 4-aligned top level; an uncompressed one does not.
		bool compressed = format is Format.BC1_UNorm or Format.BC2_UNorm or Format.BC3_UNorm or Format.BC4_UNorm
			or Format.BC4_SNorm or Format.BC5_UNorm or Format.BC5_SNorm or Format.BC6H_Uf16 or Format.BC6H_Sf16
			or Format.BC7_UNorm;
		if (compressed && (width % 4 != 0 || height % 4 != 0))
		{
			return false;
		}
		int offset = 128 + (dx10 ? 20 : 0);
		List<int> offsets = [], pitches = [], rows = [];
		for (int level = 0; level < levels; level++)
		{
			int w = Math.Max(1, width >> level), h = Math.Max(1, height >> level);
			int pitch, rowCount;
			if (compressed)
			{
				pitch = ((w + 3) / 4) * blockBytes;
				rowCount = (h + 3) / 4;
			}
			else
			{
				pitch = w * blockBytes;
				rowCount = h;
			}
			// A volume stores one slice after another inside the level, and a volume's depth shrinks with
			// the mip like its width does: noise_3d.dds is 64^3 down to 1^3 and 299,593 B of slices, not
			// 64 slices at every level (which would be 349,569 B and put every level after 0 at the wrong
			// offset). Confirmed against the file length: 128 B header + 299,593 B.
			int slices = Math.Max(1, depth >> level);
			long levelBytes = (long)pitch * rowCount * slices;
			if (offset + levelBytes > bytes.Length)
			{
				break; // a truncated chain keeps the levels that are complete
			}
			offsets.Add(offset);
			pitches.Add(pitch);
			rows.Add(rowCount);
			offset += (int)levelBytes;
		}
		if (offsets.Count == 0)
		{
			return false;
		}
		// DdsTexture's BC4 decode copies red into green and blue (DecodeBc4, twoChannel false); the SRV mapping keeps that.
		raw = new RawDds(format, width, height, offsets.Count, [.. offsets], [.. pitches], [.. rows],
			format is Format.BC4_UNorm or Format.BC4_SNorm, depth);
		return true;
	}

	/// <summary>Bytes per 4x4 block (compressed) or per pixel (uncompressed); 0 for a format this reader does not map.</summary>
	private static int BlockBytes(Format format) => format switch
	{
		Format.BC1_UNorm or Format.BC4_UNorm or Format.BC4_SNorm => 8,
		Format.BC2_UNorm or Format.BC3_UNorm or Format.BC5_UNorm or Format.BC5_SNorm => 16,
		Format.BC6H_Uf16 or Format.BC6H_Sf16 or Format.BC7_UNorm => 16,
		Format.R8_UNorm => 1,
		Format.R8G8B8A8_UNorm => 4,
		Format.R16G16B16A16_Float => 8,
		_ => 0,
	};

	/// <summary>The SRV component mapping: (R, R, R, 1) for BC4 as the CPU decoder gave it, otherwise the default.</summary>
	public int ComponentMapping => ReplicateRed ? (0 | (0 << 3) | (0 << 6) | (5 << 9) | (1 << 12)) : 5768;
}
