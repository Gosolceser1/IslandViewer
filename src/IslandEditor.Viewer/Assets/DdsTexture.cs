using System.Buffers.Binary;
using System.Text;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>A decoded DDS surface, always expanded to 8-bit RGBA.</summary>
public sealed record DdsImage(int Width, int Height, byte[] Rgba, string Format);

/// <summary>
/// Decodes the block-compressed DDS pages the island ships (BC1/BC2/BC3/BC4/BC5) and the
/// uncompressed 32/24-bit fallback. The format is taken from the header: FourCC, DX10 dxgiFormat,
/// or the channel masks. Mip 0 is decoded; the tint pages ship one mip.
/// </summary>
public static class DdsTexture
{
	public static DdsImage? Decode(byte[] bytes, out string error)
	{
		long start = System.Diagnostics.Stopwatch.GetTimestamp();
		DdsImage? image = DecodeCore(bytes, out error);
		// "unsupported format" is the hand-over to the GPU decoder, which traces its own result.
		Log.Trace("texture", "decode-cpu", image != null ? "ok" : error.StartsWith("unsupported format", StringComparison.Ordinal) ? "to-gpu" : "FAIL", Log.LastRead, bytes.Length,
			System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds,
			image != null ? $"{image.Width}x{image.Height} {image.Format}" : error);
		return image;
	}

	private static DdsImage? DecodeCore(byte[] bytes, out string error)
	{
		error = "";
		if (bytes.Length < 128 || BinaryPrimitives.ReadUInt32LittleEndian(bytes) != 0x20534444u)
		{
			error = "not a DDS (magic)";
			return null;
		}
		int height = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(12));
		int width = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(16));
		int mips = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(28));
		if (mips <= 0)
		{
			mips = 1;
		}
		uint pixelFlags = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(80));
		uint fourCc = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(84));
		uint bitCount = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(88));
		uint rMask = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(92));
		uint gMask = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(96));
		uint bMask = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(100));
		uint aMask = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(104));
		if (width <= 0 || height <= 0)
		{
			error = $"bad dimensions {width}x{height}";
			return null;
		}

		bool dx10 = (pixelFlags & 0x4) != 0 && fourCc == 0x30315844u; // "DX10"
		int dataOffset = 128 + (dx10 ? 20 : 0);
		string format;
		uint dxgiFormat = 0;
		if (dx10)
		{
			dxgiFormat = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(128));
			// The engine refuses every TYPELESS and SNORM variant (`0x141db9642`, ANNO1800-05 §6.2):
			// only the typed UNORM/SRGB ids are accepted. Decoding a SNORM block as UNORM (the old
			// 79/80/81 -> BC4 rule) reads a different image than the engine samples, so the signed and
			// typeless ids are refused here too instead of being silently reinterpreted.
			format = dxgiFormat switch
			{
				70 or 73 or 76 or 79 or 82 => "TYPELESS",
				71 or 72 => "BC1",
				74 or 75 => "BC2",
				77 or 78 => "BC3",
				80 => "BC4",
				81 => "BC4_SNORM",
				83 => "BC5",
				84 => "BC5_SNORM",
				_ => $"DXGI {dxgiFormat}",
			};
		}
		else if ((pixelFlags & 0x4) != 0)
		{
			string cc = Encoding.ASCII.GetString(bytes, 84, 4);
			format = cc switch
			{
				"DXT1" => "BC1",
				"DXT3" => "BC2",
				"DXT5" => "BC3",
				"ATI1" or "BC4U" => "BC4",
				"ATI2" or "BC5U" => "BC5",
				_ => cc,
			};
		}
		else
		{
			format = bitCount switch
			{
				32 => "RGBA8",
				24 => "RGB8",
				_ => $"{bitCount}bpp",
			};
		}

		byte[] rgba = new byte[width * height * 4];
		// A DDS can be a 2D array or a volume; DdsImage is one 2D surface, so only slice 0 is decoded.
		// Two shipped files are affected (damage_interior_diff_0.dds array x2, rainsplash2_bump.dds
		// 256x256x16); the reduction used to be silent, so it is reported here (ANNO1800-05 §6.2).
		int declaredDepth = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(24));
		int arraySize = dx10 && bytes.Length >= 148 ? BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(140)) : 1;
		int slices = Math.Max(Math.Max(declaredDepth, 1), Math.Max(arraySize, 1));
		if (slices > 1)
		{
			Log.Omission("RO-TEXTURE", "dds.slice", $"{width}x{height} {format}: {slices} slice(s)/array element(s); DdsTexture decodes slice 0 only");
		}
		bool decoded;
		switch (format)
		{
			case "BC1":
				decoded = DecodeBc1(bytes, dataOffset, width, height, rgba);
				break;
			case "BC2":
				decoded = DecodeBc2(bytes, dataOffset, width, height, rgba);
				break;
			case "BC3":
				decoded = DecodeBc3(bytes, dataOffset, width, height, rgba);
				break;
			case "BC4":
				decoded = DecodeBc4(bytes, dataOffset, width, height, rgba, twoChannel: false);
				break;
			case "BC5":
				decoded = DecodeBc4(bytes, dataOffset, width, height, rgba, twoChannel: true);
				break;
			case "RGBA8":
			case "RGB8":
				decoded = DecodeUncompressed(bytes, dataOffset, width, height, rgba, format == "RGBA8" ? 4 : 3, rMask, gMask, bMask, aMask);
				break;
			case "TYPELESS":
			case "BC4_SNORM":
			case "BC5_SNORM":
				// The engine refuses these ids (`0x141db9642`); decoding them as UNORM would produce a
				// different image from the one the engine samples (ANNO1800-05 §6.2).
				error = $"dxgiFormat {dxgiFormat} is refused by the engine (typeless/signed BCn); not decoded";
				return null;
			default:
				error = $"unsupported format {format}";
				return null;
		}
		if (!decoded)
		{
			// A short file used to yield a partial image with the missing blocks left black and a
			// success result. The engine's decoder stops at the declared level, so a file that cannot
			// fill mip 0 is refused here rather than rendered as a truncated texture (ANNO1800-05 §5).
			error = $"truncated {format}: the file ends before the last block/texel of mip 0";
			return null;
		}
		return new DdsImage(width, height, rgba, format);
	}

	/// <summary>
	/// Raw BC1 blocks without a DDS header (rd3d stores <c>map</c> blobs this way: <c>width</c> x <c>height</c> blocks of 8 bytes)
	/// to RGBA8 of (4 x blocksWide) x (4 x blocksHigh) texels; null when the blob is shorter than the blocks it declares.
	/// </summary>
	public static DdsImage? DecodeBc1Blocks(byte[] blocks, int blocksWide, int blocksHigh)
	{
		if (blocksWide <= 0 || blocksHigh <= 0 || blocks.Length < (long)blocksWide * blocksHigh * 8)
		{
			return null;
		}
		int width = blocksWide * 4, height = blocksHigh * 4;
		byte[] rgba = new byte[width * height * 4];
		return DecodeBc1(blocks, 0, width, height, rgba) ? new DdsImage(width, height, rgba, "BC1 (raw rd3d blocks)") : null;
	}

	private static bool DecodeBc1(byte[] bytes, int offset, int width, int height, byte[] rgba)
	{
		// One 4-entry colour table per call, reused for every block. The previous form allocated a
		// new (byte,byte,byte)[4] per 4x4 block: 16,384 allocations per 512^2 page, 8.5 M across the
		// 522 tint pages of a 384 WS island.
		Span<(byte R, byte G, byte B)> colors = stackalloc (byte, byte, byte)[4];
		for (int by = 0; by < height; by += 4)
		{
			for (int bx = 0; bx < width; bx += 4)
			{
				if (offset + 8 > bytes.Length)
				{
					return false;
				}
				ushort c0 = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset));
				ushort c1 = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset + 2));
				uint bits = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset + 4));
				offset += 8;
				FillColours(c0, c1, colors, fourColorAlways: false);
				WriteBc1Block(bits, c0, c1, colors, bx, by, width, height, rgba, bc1Alpha: true);
			}
		}
		return true;
	}

	private static bool DecodeBc2(byte[] bytes, int offset, int width, int height, byte[] rgba)
	{
		Span<(byte R, byte G, byte B)> colors = stackalloc (byte, byte, byte)[4];
		for (int by = 0; by < height; by += 4)
		{
			for (int bx = 0; bx < width; bx += 4)
			{
				if (offset + 16 > bytes.Length)
				{
					return false;
				}
				ulong alphaBits = BinaryPrimitives.ReadUInt64LittleEndian(bytes.AsSpan(offset));
				ushort c0 = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset + 8));
				ushort c1 = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset + 10));
				uint bits = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset + 12));
				FillColours(c0, c1, colors, fourColorAlways: true);
				WriteBc1Block(bits, c0, c1, colors, bx, by, width, height, rgba, bc1Alpha: false);
				for (int y = 0; y < 4; y++)
				{
					for (int x = 0; x < 4; x++)
					{
						int px = bx + x;
						int py = by + y;
						if (px >= width || py >= height)
						{
							continue;
						}
						int alpha = (int)((alphaBits >> (4 * (y * 4 + x))) & 0xF) * 17;
						rgba[(py * width + px) * 4 + 3] = (byte)alpha;
					}
				}
				offset += 16;
			}
		}
		return true;
	}

	private static bool DecodeBc3(byte[] bytes, int offset, int width, int height, byte[] rgba)
	{
		Span<(byte R, byte G, byte B)> colors = stackalloc (byte, byte, byte)[4];
		Span<byte> alphas = stackalloc byte[8];
		for (int by = 0; by < height; by += 4)
		{
			for (int bx = 0; bx < width; bx += 4)
			{
				if (offset + 16 > bytes.Length)
				{
					return false;
				}
				DecodeAlphaBlock(bytes, offset, alphas);
				ushort c0 = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset + 8));
				ushort c1 = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset + 10));
				uint bits = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset + 12));
				FillColours(c0, c1, colors, fourColorAlways: true);
				WriteBc1Block(bits, c0, c1, colors, bx, by, width, height, rgba, bc1Alpha: false);
				for (int y = 0; y < 4; y++)
				{
					for (int x = 0; x < 4; x++)
					{
						int px = bx + x;
						int py = by + y;
						if (px >= width || py >= height)
						{
							continue;
						}
						int index = (int)((BinaryPrimitives.ReadUInt64LittleEndian(bytes.AsSpan(offset + 2)) >> (3 * (y * 4 + x))) & 0x7);
						rgba[(py * width + px) * 4 + 3] = alphas[index];
					}
				}
				offset += 16;
			}
		}
		return true;
	}

	private static bool DecodeBc4(byte[] bytes, int offset, int width, int height, byte[] rgba, bool twoChannel)
	{
		int blockSize = twoChannel ? 16 : 8;
		Span<byte> first = stackalloc byte[8];
		Span<byte> second = stackalloc byte[8];
		for (int by = 0; by < height; by += 4)
		{
			for (int bx = 0; bx < width; bx += 4)
			{
				if (offset + blockSize > bytes.Length)
				{
					return false;
				}
				DecodeAlphaBlock(bytes, offset, first);
				if (twoChannel)
				{
					DecodeAlphaBlock(bytes, offset + 8, second);
				}
				for (int y = 0; y < 4; y++)
				{
					for (int x = 0; x < 4; x++)
					{
						int px = bx + x;
						int py = by + y;
						if (px >= width || py >= height)
						{
							continue;
						}
						// The index field is 6 bytes (48 bits, 3 bits per texel) in BC4's 8-byte block
						// as well as BC5's 16-byte one. Reading a UInt64 here reads 2 bytes past a
						// BC4 block and overruns the buffer on the last block, so the 48 bits are
						// assembled from exactly the bytes the format defines.
						ulong indices = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset + 2))
							| ((ulong)BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset + 6)) << 32);
						int index = (int)((indices >> (3 * (y * 4 + x))) & 0x7);
						int at = (py * width + px) * 4;
						byte r = first[index];
						rgba[at] = r;
						rgba[at + 1] = twoChannel ? second[index] : r;
						rgba[at + 2] = twoChannel ? (byte)0 : r;
						rgba[at + 3] = 255;
					}
				}
				offset += blockSize;
			}
		}
		return true;
	}

	private static void DecodeAlphaBlock(byte[] bytes, int offset, Span<byte> values)
	{
		byte a0 = bytes[offset];
		byte a1 = bytes[offset + 1];
		values[0] = a0;
		values[1] = a1;
		if (a0 > a1)
		{
			for (int i = 2; i < 8; i++)
			{
				values[i] = (byte)(((8 - i) * a0 + (i - 1) * a1) / 7);
			}
		}
		else
		{
			for (int i = 2; i < 6; i++)
			{
				values[i] = (byte)(((6 - i) * a0 + (i - 1) * a1) / 5);
			}
			values[6] = 0;
			values[7] = 255;
		}
	}

	private static void FillColours(ushort c0, ushort c1, Span<(byte R, byte G, byte B)> colors, bool fourColorAlways)
	{
		(byte r0, byte g0, byte b0) = Rgb565(c0);
		(byte r1, byte g1, byte b1) = Rgb565(c1);
		colors[0] = (r0, g0, b0);
		colors[1] = (r1, g1, b1);
		// BC2/BC3 colour blocks always use the four-colour table, even when c0 <= c1: only BC1 has the
		// three-colour + transparent-black mode (DXT spec; the engine's BC2/BC3 cases decode the full
		// table). Using the BC1 rule here made BC2/BC3 texels with c0 <= c1 read the half colour and
		// transparent black instead of the 2/3 and 1/3 blends (ANNO1800-05 §6.2).
		if (fourColorAlways || c0 > c1)
		{
			colors[2] = ((byte)((2 * r0 + r1) / 3), (byte)((2 * g0 + g1) / 3), (byte)((2 * b0 + b1) / 3));
			colors[3] = ((byte)((r0 + 2 * r1) / 3), (byte)((g0 + 2 * g1) / 3), (byte)((b0 + 2 * b1) / 3));
		}
		else
		{
			colors[2] = ((byte)((r0 + r1) / 2), (byte)((g0 + g1) / 2), (byte)((b0 + b1) / 2));
			colors[3] = (0, 0, 0);
		}
	}

	private static void WriteBc1Block(uint bits, ushort c0, ushort c1, Span<(byte R, byte G, byte B)> colors, int bx, int by, int width, int height, byte[] rgba, bool bc1Alpha)
	{
		for (int y = 0; y < 4; y++)
		{
			for (int x = 0; x < 4; x++)
			{
				int px = bx + x;
				int py = by + y;
				if (px >= width || py >= height)
				{
					continue;
				}
				int index = (int)((bits >> (2 * (y * 4 + x))) & 0x3);
				(byte r, byte g, byte b) = colors[index];
				int at = (py * width + px) * 4;
				rgba[at] = r;
				rgba[at + 1] = g;
				rgba[at + 2] = b;
				// The transparent index-3 texel is a BC1-only rule; BC2/BC3 carry alpha in their own block.
				rgba[at + 3] = bc1Alpha && c0 <= c1 && index == 3 ? (byte)0 : (byte)255;
			}
		}
	}

	// The engine does not read the channel masks. `0x141db9090` decides an uncompressed DDS from
	// ddspf.dwFlags and ddspf.dwRGBBitCount alone: `CMP ECX,0x41` / `CMP EAX,0x20` -> R8G8B8A8_UNORM
	// at 0x141db9601..0x141db960b, `CMP ECX,0x40` / `CMP EAX,0x20` -> B8G8R8X8_UNORM at
	// 0x141db9612..0x141db961c, `CMP EAX,0x18` -> the 24-bpp member at 0x141db9623..0x141db9628, and
	// `CMP EAX,0x8` -> R8_UNORM at 0x141db9633..0x141db9638. For the 3 shipped files whose masks say
	// B8G8R8A8 the engine therefore samples red and blue exchanged, and for the 2 alpha-only 8-bpp
	// files it reads alpha as red. This decoder keeps honouring the mask the file states;
	// docs/anno1800/ANNO1800-05-TEXTURES-DDS-PNG.md §8 records the difference instead of reproducing the engine's swap.
	private static bool DecodeUncompressed(byte[] bytes, int offset, int width, int height, byte[] rgba, int bytesPerPixel, uint rMask, uint gMask, uint bMask, uint aMask)
	{
		for (int y = 0; y < height; y++)
		{
			for (int x = 0; x < width; x++)
			{
				int at = offset + (y * width + x) * bytesPerPixel;
				if (at + bytesPerPixel > bytes.Length)
				{
					return false;
				}
				uint value = bytesPerPixel == 4
					? BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at))
					: (uint)(bytes[at] | (bytes[at + 1] << 8) | (bytes[at + 2] << 16));
				int o = (y * width + x) * 4;
				rgba[o] = Extract(value, rMask);
				rgba[o + 1] = Extract(value, gMask);
				rgba[o + 2] = Extract(value, bMask);
				rgba[o + 3] = aMask == 0 ? (byte)255 : Extract(value, aMask);
			}
		}
		return true;
	}

	private static byte Extract(uint value, uint mask)
	{
		if (mask == 0)
		{
			return 0;
		}
		int shift = System.Numerics.BitOperations.TrailingZeroCount(mask);
		uint shifted = mask >> shift;
		int bits = System.Numerics.BitOperations.PopCount(shifted);
		uint raw = (value & mask) >> shift;
		uint max = bits >= 32 ? uint.MaxValue : (1u << bits) - 1;
		return (byte)((raw * 255u + max / 2) / max);
	}

	private static (byte R, byte G, byte B) Rgb565(ushort value)
	{
		int r = (value >> 11) & 0x1F;
		int g = (value >> 5) & 0x3F;
		int b = value & 0x1F;
		// Hardware expands 5/6-bit endpoints by bit replication, not by a multiply-and-round:
		// 5 bits -> (v << 3) | (v >> 2), 6 bits -> (v << 2) | (v >> 4). The old (v * 255 + 15) / 31
		// form differed by up to 6 LSB from the hardware decode (ANNO1800-05 §5 item 2).
		return ((byte)((r << 3) | (r >> 2)), (byte)((g << 2) | (g >> 4)), (byte)((b << 3) | (b >> 2)));
	}
}
