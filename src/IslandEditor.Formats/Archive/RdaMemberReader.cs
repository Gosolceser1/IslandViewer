using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using IslandEditor.Core.Localization;

namespace IslandEditor.Formats.Archive;

public sealed class RdaMemberReader : IDisposable
{
	// Streaming copy granularity: an I/O budget (1 MiB), not an archive value. The member's size
	// always comes from the directory entry, never from this constant.
	private const int CopyChunkSize = 1024 * 1024;

	private readonly RdaByteSource _source;

	private readonly Lazy<byte[]>[] _residentBuffers;

	public string Name => _source.Name;

	public RdaMemberReader(RdaByteSource source, IReadOnlyList<RdaResidentBuffer> residentBuffers)
	{
		_source = source;
		_residentBuffers = residentBuffers.Select((RdaResidentBuffer buffer) => new Lazy<byte[]>(() => DecodeResidentBuffer(buffer), LazyThreadSafetyMode.ExecutionAndPublication)).ToArray();
	}

	public byte[] Read(RdaEntry entry)
	{
		if (entry.IsDeleted)
		{
			throw Deleted(entry);
		}
		if (entry.ResidentBuffer >= 0)
		{
			return ResidentSlice(entry).ToArray();
		}
		if (entry.Size > Array.MaxLength)
		{
			throw TooLarge(entry);
		}
		return RdaStoredBytes.Decode(_source.Read(entry.Offset, entry.StoredSize), entry.Flags, entry.Size, _source, entry.Offset);
	}

	public int ReadPrefix(RdaEntry entry, Span<byte> destination)
	{
		if (entry.IsDeleted)
		{
			throw Deleted(entry);
		}
		if (entry.ResidentBuffer >= 0)
		{
			ReadOnlySpan<byte> readOnlySpan = ResidentSlice(entry);
			int num = Math.Min(destination.Length, readOnlySpan.Length);
			readOnlySpan.Slice(0, num).CopyTo(destination);
			return num;
		}
		if ((entry.Flags & (RdaBlockFlags.Compressed | RdaBlockFlags.Encrypted)) != RdaBlockFlags.None)
		{
			byte[] array = Read(entry);
			int num2 = Math.Min(destination.Length, array.Length);
			array.AsSpan(0, num2).CopyTo(destination);
			return num2;
		}
		if (entry.StoredSize != entry.Size)
		{
			throw _source.Damaged(entry.Offset);
		}
		int num3 = (int)Math.Min(entry.Size, destination.Length);
		if (num3 > 0)
		{
			_source.Read(entry.Offset, destination.Slice(0, num3));
		}
		return num3;
	}

	public void CopyTo(RdaEntry entry, Stream destination)
	{
		if (entry.IsDeleted)
		{
			throw Deleted(entry);
		}
		if (entry.ResidentBuffer >= 0)
		{
			destination.Write(ResidentSlice(entry));
			return;
		}
		if ((entry.Flags & (RdaBlockFlags.Compressed | RdaBlockFlags.Encrypted)) != RdaBlockFlags.None)
		{
			destination.Write(Read(entry));
			return;
		}
		if (entry.StoredSize != entry.Size)
		{
			throw _source.Damaged(entry.Offset);
		}
		byte[] array = new byte[(int)Math.Min(entry.Size, (long)CopyChunkSize)];
		for (long num = 0L; num < entry.Size; num += array.Length)
		{
			Span<byte> span = array.AsSpan(0, (int)Math.Min(array.Length, entry.Size - num));
			_source.Read(entry.Offset + num, span);
			destination.Write(span);
		}
	}

	private ReadOnlySpan<byte> ResidentSlice(RdaEntry entry)
	{
		if (entry.ResidentBuffer >= _residentBuffers.Length)
		{
			throw _source.Damaged(entry.Offset);
		}
		byte[] value = _residentBuffers[entry.ResidentBuffer].Value;
		if (entry.Offset < 0 || entry.Size < 0 || entry.Offset > value.LongLength - entry.Size)
		{
			throw _source.Damaged(entry.Offset);
		}
		return value.AsSpan((int)entry.Offset, (int)entry.Size);
	}

	private byte[] DecodeResidentBuffer(RdaResidentBuffer buffer)
	{
		return RdaStoredBytes.Decode(_source.Read(buffer.Offset, buffer.StoredSize), buffer.Flags, buffer.Size, _source, buffer.Offset);
	}

	private InvalidDataException Deleted(RdaEntry entry)
	{
		return new InvalidDataException(TextCatalog.F($"{entry.Path} est supprimé par l’archive {Name} et n’a pas de contenu."));
	}

	private InvalidDataException TooLarge(RdaEntry entry)
	{
		return new InvalidDataException(TextCatalog.F($"{entry.Path} ({entry.Size} octets) de l’archive {Name} est trop grand pour être lu en mémoire."));
	}

	public void Dispose()
	{
		_source.Dispose();
	}
}
