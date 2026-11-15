using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace IslandEditor.Viewer;

/// <summary>
/// Minimal PNG writer: 8-bit RGBA, one IDAT, filter 0 per row. No encoder dependency, so the
/// screenshot path stays deterministic on a machine without System.Drawing.
/// </summary>
public static class PngWriter
{
	private static readonly uint[] CrcTable = BuildCrcTable();

	public static void Write(string path, int width, int height, ReadOnlySpan<byte> rgba)
	{
		if (rgba.Length != width * height * 4)
		{
			throw new ArgumentException($"expected {width * height * 4} bytes, got {rgba.Length}");
		}
		string? directory = Path.GetDirectoryName(Path.GetFullPath(path));
		if (!string.IsNullOrEmpty(directory))
		{
			Directory.CreateDirectory(directory);
		}

		using FileStream file = File.Create(path);
		file.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });

		byte[] header = new byte[13];
		BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(0, 4), width);
		BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4, 4), height);
		header[8] = 8;   // bit depth
		header[9] = 6;   // colour type RGBA
		header[10] = 0;  // deflate
		header[11] = 0;  // adaptive filtering
		header[12] = 0;  // no interlace
		WriteChunk(file, "IHDR", header);

		using MemoryStream compressed = new();
		using (ZLibStream zlib = new(compressed, CompressionLevel.Optimal, leaveOpen: true))
		{
			byte[] row = new byte[width * 4 + 1];
			for (int y = 0; y < height; y++)
			{
				row[0] = 0;
				rgba.Slice(y * width * 4, width * 4).CopyTo(row.AsSpan(1));
				zlib.Write(row);
			}
		}
		WriteChunk(file, "IDAT", compressed.ToArray());
		WriteChunk(file, "IEND", []);
	}

	private static void WriteChunk(Stream stream, string type, ReadOnlySpan<byte> data)
	{
		byte[] length = new byte[4];
		BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
		stream.Write(length);

		byte[] typeBytes = Encoding.ASCII.GetBytes(type);
		stream.Write(typeBytes);
		stream.Write(data);

		uint crc = Crc(typeBytes, data);
		byte[] crcBytes = new byte[4];
		BinaryPrimitives.WriteUInt32BigEndian(crcBytes, crc);
		stream.Write(crcBytes);
	}

	private static uint Crc(ReadOnlySpan<byte> first, ReadOnlySpan<byte> second)
	{
		uint crc = 0xFFFFFFFFu;
		foreach (byte value in first)
		{
			crc = CrcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
		}
		foreach (byte value in second)
		{
			crc = CrcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
		}
		return crc ^ 0xFFFFFFFFu;
	}

	private static uint[] BuildCrcTable()
	{
		uint[] table = new uint[256];
		for (uint n = 0; n < 256; n++)
		{
			uint c = n;
			for (int k = 0; k < 8; k++)
			{
				c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
			}
			table[n] = c;
		}
		return table;
	}
}
