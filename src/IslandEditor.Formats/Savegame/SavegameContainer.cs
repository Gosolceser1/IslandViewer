using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Formats.Savegame;

/// <summary>
/// An Anno savegame (<c>.a7s</c>): the engine's "Resource File V2.2" container, the same envelope
/// the <c>.rda</c> archives use, but whose blocks carry zlib-compressed document streams instead of
/// archive entries.
///
/// <para>
/// Layout, measured on a real save (bytes, not a guess):
/// <list type="bullet">
/// <item>offset 0: <c>"Resource File V2.2"</c> magic;</item>
/// <item>offset 784: <c>int64</c> = the next block header's offset (1521 in the sample) - this is the
///   same field <see cref="Archive.RdaDirectory"/> reads as its "first block offset";</item>
/// <item>offset 792: the first block's zlib stream (<c>78 DA</c>), i.e. block data starts at
///   <c>header + 32</c> where <c>header = 792 - 32 = 760</c>;</item>
/// <item>every block header is 32 bytes and its <c>+24</c> field holds the next header's offset, so
///   the chain is header -> data -> next header -> data ...</item>
/// </list>
/// Inflating the first block of that save yields the engine's document node stream
/// (<c>04 00 00 00 01 80 00 00 1d 00 00 00</c> then UTF-16 <c>"Anno 1800"</c>), i.e. the payload is
/// the FileDB document encoding this project already reads.
/// </para>
/// </summary>
public sealed class SavegameContainer
{
	// The savegame is the same "Resource File V2.2" envelope as an .rda: 792-byte header
	// (Rda_ReadHeader 0x140076d80 reads 0x318 bytes), 32-byte block descriptors whose +24 field is
	// the next descriptor's offset (Rda_NextBlock 0x140076ea0). docs/anno1800/ANNO1800-01-CONTAINERS-FILEDB.md §1.
	private const int HeaderSize = 792;
	private const int BlockHeaderSize = 32;
	private const int NextBlockOffsetField = 24;

	// Chain guard, not a game value: a block chain longer than this is a loop, and the
	// nextHeader == headerOffset test below already rejects the direct cycle.
	private const int MaxBlocks = 1 << 16;

	// zlib CMF for a 32 KiB window with the deflate method: CM=8 in the low nibble, CINFO=7 in the
	// high nibble (RFC 1950 §2.2). Only used to skip a block that is not a zlib stream.
	private const byte ZlibCmfDeflate32K = 0x78;

	private static readonly byte[] Magic = Encoding.ASCII.GetBytes("Resource File V2.2");

	private SavegameContainer(string path, IReadOnlyList<SavegameBlock> blocks)
	{
		Path = path;
		Blocks = blocks;
	}

	public string Path { get; }

	public IReadOnlyList<SavegameBlock> Blocks { get; }

	/// <summary>Opens a savegame and inflates every block.</summary>
	public static SavegameContainer Open(string path)
	{
		byte[] bytes = File.ReadAllBytes(path);
		if (bytes.Length < HeaderSize)
		{
			throw new InvalidDataException($"{path}: shorter than the {HeaderSize}-byte header");
		}
		if (!((ReadOnlySpan<byte>)bytes.AsSpan(0, Magic.Length)).SequenceEqual(Magic))
		{
			throw new InvalidDataException($"{path}: not a \"Resource File V2.2\" container");
		}

		List<SavegameBlock> blocks = new();
		// The first block header sits immediately before HeaderSize; its +24 field is the next one.
		long headerOffset = HeaderSize - BlockHeaderSize;
		for (int index = 0; index < MaxBlocks; index++)
		{
			if (headerOffset < 0 || headerOffset + BlockHeaderSize > bytes.Length)
			{
				break;
			}
			long dataOffset = headerOffset + BlockHeaderSize;
			long nextHeader = BinaryPrimitives.ReadInt64LittleEndian(bytes.AsSpan((int)headerOffset + NextBlockOffsetField, 8));
			byte[]? payload = TryInflate(bytes, dataOffset, out int consumed);
			blocks.Add(new SavegameBlock(index, headerOffset, dataOffset, consumed, payload));
			if (nextHeader <= 0 || nextHeader >= bytes.Length || nextHeader == headerOffset)
			{
				break;
			}
			headerOffset = nextHeader;
		}
		if (blocks.Count == 0)
		{
			throw new InvalidDataException($"{path}: no blocks found");
		}
		return new SavegameContainer(path, blocks);
	}

	/// <summary>Inflates one zlib stream starting at <paramref name="offset"/>.</summary>
	private static byte[]? TryInflate(byte[] bytes, long offset, out int consumed)
	{
		consumed = 0;
		if (offset <= 0 || offset + 2 > bytes.Length)
		{
			return null;
		}
		if (bytes[offset] != ZlibCmfDeflate32K)
		{
			return null;
		}
		using MemoryStream input = new(bytes, (int)offset, bytes.Length - (int)offset, writable: false);
		using MemoryStream output = new();
		try
		{
			// leaveOpen: the position after the stream ends is how the block's compressed length is
			// measured, so the source must survive the ZLibStream's Dispose.
			using (ZLibStream zlib = new(input, CompressionMode.Decompress, leaveOpen: true))
			{
				zlib.CopyTo(output);
			}
			consumed = (int)input.Position;
		}
		catch (InvalidDataException)
		{
			return null;
		}
		return output.ToArray();
	}
}

/// <summary>One block of a savegame container.</summary>
public sealed record SavegameBlock(int Index, long HeaderOffset, long DataOffset, int CompressedBytes, byte[]? Payload)
{
	public int PayloadBytes => Payload?.Length ?? 0;

	/// <summary>
	/// True when the payload begins with the engine's document node encoding: a 32-bit node id
	/// followed by an id in <c>1..0xFFFF</c> (1..0x7FFF are tags, 0x8000.. are attributes).
	/// </summary>
	public bool LooksLikeDocument =>
		Payload is { Length: >= 12 } p
		&& BitConverter.ToInt32(p, 0) >= 0
		&& BitConverter.ToInt32(p, 4) is >= FileDbNames.NoneTagId and <= ushort.MaxValue;
}
