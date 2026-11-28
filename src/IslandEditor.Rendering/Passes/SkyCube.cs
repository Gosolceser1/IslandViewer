using System.Buffers.Binary;
using System.Numerics;

namespace IslandEditor.Rendering;

/// <summary>
/// Averages the ambient document's diffuse sky cubemap, which is the engine's actual source for the
/// ambient light colour — no constant is involved.
///
/// <para>
/// Shipped format, verified from the file header: DDS with <c>FourCC 'q'</c> (0x71), 16×16, six faces
/// (<c>caps2 &amp; 0x200</c>), 8 bytes per texel = four half-floats (RGBA16F). The whole file is
/// 12,416 B = 128 header + 6 × 16 × 16 × 8.
/// </para>
///
/// <para>
/// This returns the mean RGB of all six faces. That is a colour, not a light model: the engine's
/// per-direction evaluation and its variance multipliers still have to be applied by the caller.
/// </para>
/// </summary>
public static class SkyCube
{
	private const uint DdsMagic = 0x20534444u;
	private const int HeaderBytes = 128;
	private const uint FourCcHalf = 0x71; // 'q'

	public static Vector3? Average(byte[] dds, out string reason)
	{
		reason = "";
		if (dds.Length < HeaderBytes || BinaryPrimitives.ReadUInt32LittleEndian(dds) != DdsMagic)
		{
			reason = "not a DDS";
			return null;
		}
		int height = BinaryPrimitives.ReadInt32LittleEndian(dds.AsSpan(12));
		int width = BinaryPrimitives.ReadInt32LittleEndian(dds.AsSpan(16));
		uint fourCc = BinaryPrimitives.ReadUInt32LittleEndian(dds.AsSpan(84));
		uint caps2 = BinaryPrimitives.ReadUInt32LittleEndian(dds.AsSpan(112));
		if (fourCc != FourCcHalf)
		{
			reason = $"FourCC 0x{fourCc:X} is not 'q' (RGBA16F)";
			return null;
		}
		int faces = (caps2 & 0x200u) != 0 ? 6 : 1;
		int texelBytes = 8;
		long needed = (long)HeaderBytes + (long)width * height * faces * texelBytes;
		if (width <= 0 || height <= 0 || dds.Length < needed)
		{
			reason = $"needs {needed} B, file has {dds.Length} B";
			return null;
		}

		double r = 0, g = 0, b = 0;
		int count = 0;
		int offset = HeaderBytes;
		for (int face = 0; face < faces; face++)
		{
			for (int texel = 0; texel < width * height; texel++)
			{
				r += (float)BitConverter.ToHalf(dds, offset);
				g += (float)BitConverter.ToHalf(dds, offset + 2);
				b += (float)BitConverter.ToHalf(dds, offset + 4);
				count++;
				offset += texelBytes;
			}
		}
		if (count == 0)
		{
			reason = "no texels";
			return null;
		}
		return new Vector3((float)(r / count), (float)(g / count), (float)(b / count));
	}
}
