using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;
using IslandEditor.Core.Localization;

namespace IslandEditor.Formats.Archive;

public sealed class RdaDirectory
{
	// Shipped-format constants of the RDA V2.2 container. The engine's own reader is
	// Rda_ReadHeader 0x140076d80 (reads 0x318 bytes, compares the version string at +0x000 and
	// reads the u64 at +0x310 as the first block descriptor) and Rda_NextBlock 0x140076ea0
	// (32-byte descriptors). docs/anno1800/ANNO1800-01-CONTAINERS-FILEDB.md §1, docs/anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md §8.
	private static readonly byte[] Magic = Encoding.UTF8.GetBytes("Resource File V2.2"); // header +0x000, Rda_ReadHeader 0x140076d80

	private const int FirstBlockOffsetPosition = 784; // 0x310: u64 offset of the first block descriptor

	private const int HeaderSize = 792; // 0x318: sizeof(the V2.2 header), the size Rda_ReadHeader reads

	// {u32 flags, u32 entryCount, u64 compressedSize, u64 uncompressedSize, u64 next};
	// the payload sits immediately *before* its descriptor (docs/anno1800/ANNO1800-01-CONTAINERS-FILEDB.md §1).
	private const int BlockHeaderSize = 32;

	private const int BlockEntryCountOffset = 4;
	private const int BlockCompressedSizeOffset = 8;
	private const int BlockUncompressedSizeOffset = 16;
	private const int BlockNextOffset = 24;

	// Two u64 (offset, size) immediately before a memory-resident block's data.
	private const int ResidentSizesSize = 16;

	// Directory entry, 0x230 bytes: UTF-16 path in the first 520 bytes, then four u64 fields.
	// Measured on maindata/data0.rda and maindata/data1.rda (57,294 entries): +520 = Position,
	// +528 and +536 = the two sizes (equal on every shipped entry examined), +544 = modification
	// time (Unix seconds, e.g. 1526811513). docs/anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md §8 labels +0x218/+0x220 in
	// the opposite order; the shipped bytes put the timestamp at +0x220, which is the mapping
	// this reader uses. Field width is a format constant, not content.
	private const int EntrySize = 560;

	private const int PathSize = 520;

	private const int EntryFieldSize = 8; // u64

	public IReadOnlyList<RdaEntry> Entries { get; }

	public IReadOnlyList<RdaResidentBuffer> ResidentBuffers { get; }

	private RdaDirectory(IReadOnlyList<RdaEntry> entries, IReadOnlyList<RdaResidentBuffer> residentBuffers)
	{
		Entries = entries;
		ResidentBuffers = residentBuffers;
	}

	public static RdaDirectory Read(RdaByteSource source)
	{
		Span<byte> destination = stackalloc byte[HeaderSize];
		if (source.Length < HeaderSize)
		{
			throw NotV22(source);
		}
		source.Read(0L, destination);
		if (!((ReadOnlySpan<byte>)destination.Slice(0, Magic.Length)).SequenceEqual((ReadOnlySpan<byte>)Magic))
		{
			throw NotV22(source);
		}
		List<RdaEntry> list = new List<RdaEntry>();
		List<RdaResidentBuffer> list2 = new List<RdaResidentBuffer>();
		long num = BinaryPrimitives.ReadInt64LittleEndian(destination.Slice(FirstBlockOffsetPosition));
		Span<byte> span = stackalloc byte[BlockHeaderSize];
		long num2 = 0L;
		while (num < source.Length)
		{
			if (num2 > source.Length / BlockHeaderSize || num < HeaderSize)
			{
				throw source.Damaged(num);
			}
			source.Read(num, span);
			RdaBlockFlags rdaBlockFlags = (RdaBlockFlags)BinaryPrimitives.ReadInt32LittleEndian(span);
			uint num3 = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(BlockEntryCountOffset));
			long num4 = BinaryPrimitives.ReadInt64LittleEndian(span.Slice(BlockCompressedSizeOffset));
			long num5 = BinaryPrimitives.ReadInt64LittleEndian(span.Slice(BlockUncompressedSizeOffset));
			long num6 = BinaryPrimitives.ReadInt64LittleEndian(span.Slice(BlockNextOffset));
			if (num5 != (long)num3 * EntrySize || num4 < 0)
			{
				throw source.Damaged(num);
			}
			bool flag = (rdaBlockFlags & RdaBlockFlags.MemoryResident) != 0;
			long num7 = num - num4 - (flag ? ResidentSizesSize : 0);
			if (num7 < HeaderSize)
			{
				throw source.Damaged(num);
			}
			int residentBuffer = -1;
			if (flag)
			{
				residentBuffer = list2.Count;
				list2.Add(ReadResidentBuffer(source, rdaBlockFlags, num7, num));
			}
			if (num3 != 0)
			{
				byte[] array = RdaStoredBytes.Decode(source.Read(num7, num4), rdaBlockFlags, num5, source, num7);
				for (int i = 0; i < num3; i++)
				{
					list.Add(ReadEntry(array.AsSpan(i * EntrySize, EntrySize), rdaBlockFlags, residentBuffer));
				}
			}
			num = num6;
			num2++;
		}
		if (num != source.Length)
		{
			throw source.Damaged(num);
		}
		return new RdaDirectory(list, list2);
	}

	private static RdaResidentBuffer ReadResidentBuffer(RdaByteSource source, RdaBlockFlags flags, long directoryOffset, long blockOffset)
	{
		Span<byte> span = stackalloc byte[ResidentSizesSize];
		source.Read(blockOffset - ResidentSizesSize, span);
		long num = BinaryPrimitives.ReadInt64LittleEndian(span);
		long num2 = BinaryPrimitives.ReadInt64LittleEndian(span.Slice(EntryFieldSize));
		long num3 = directoryOffset - num;
		if (num < 0 || num2 < 0 || num3 < HeaderSize)
		{
			throw source.Damaged(blockOffset);
		}
		return new RdaResidentBuffer(num3, num, num2, flags);
	}

	private static RdaEntry ReadEntry(ReadOnlySpan<byte> entry, RdaBlockFlags flags, int residentBuffer)
	{
		ReadOnlySpan<byte> pathBytes = entry.Slice(0, PathSize);
		int i;
		for (i = 0; i < PathSize && (pathBytes[i] | pathBytes[i + 1]) != 0; i += 2)
		{
		}
		// +520 Position, +528 CompressedSize, +536 UncompressedSize, +544 ModificationTime
		// (measured; see the EntrySize comment above).
		return new RdaEntry(
			Encoding.Unicode.GetString(pathBytes.Slice(0, i)),
			BinaryPrimitives.ReadInt64LittleEndian(entry.Slice(PathSize)),
			BinaryPrimitives.ReadInt64LittleEndian(entry.Slice(PathSize + EntryFieldSize)),
			BinaryPrimitives.ReadInt64LittleEndian(entry.Slice(PathSize + EntryFieldSize * 2)),
			BinaryPrimitives.ReadInt64LittleEndian(entry.Slice(PathSize + EntryFieldSize * 3)),
			flags,
			residentBuffer);
	}

	private static InvalidDataException NotV22(RdaByteSource source)
	{
		return new InvalidDataException(TextCatalog.F($"{source.Name} n’est pas une archive RDA V2.2."));
	}
}
