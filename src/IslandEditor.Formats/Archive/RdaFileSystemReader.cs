using System;
using System.IO;
using System.Linq;
using System.Threading;
using IslandEditor.Core.Localization;

namespace IslandEditor.Formats.Archive;

public sealed class RdaFileSystemReader : IDisposable
{
	private readonly RdaFileSystem _fileSystem;

	private readonly Lazy<RdaMemberReader>[] _archives;

	private readonly Lazy<RdaByteSource>? _residentSource;

	/// <summary>
	/// One decoded resident block per entry of <see cref="RdaFileSystem.GlobalResidentBuffers"/>.
	/// Before this cache the block was read and decoded again for every resident file, which the
	/// profile showed as ~2.0 s of ReadResident (1.5 s of it memmove).
	/// </summary>
	private readonly Lazy<byte[]>[] _residentBlocks;

	internal RdaFileSystemReader(RdaFileSystem fileSystem)
	{
		_fileSystem = fileSystem;
		_archives = (from index in Enumerable.Range(0, fileSystem.Archives.Count)
			select new Lazy<RdaMemberReader>(() => Open(index), LazyThreadSafetyMode.ExecutionAndPublication)).ToArray();
		if (fileSystem.ResidentSource != null && fileSystem.GlobalResidentBuffers.Count > 0)
		{
			string source = fileSystem.ResidentSource;
			_residentSource = new Lazy<RdaByteSource>(() => RdaByteSource.Map(source), LazyThreadSafetyMode.ExecutionAndPublication);
		}
		_residentBlocks = new Lazy<byte[]>[fileSystem.GlobalResidentBuffers.Count];
		for (int i = 0; i < _residentBlocks.Length; i++)
		{
			int index = i;
			_residentBlocks[index] = new Lazy<byte[]>(
				() => DecodeResident(index),
				LazyThreadSafetyMode.ExecutionAndPublication);
		}
	}

	/// <summary>Decode one whole resident buffer, once per reader.</summary>
	private byte[] DecodeResident(int index)
	{
		if (_residentSource == null)
		{
			throw new InvalidDataException(TextCatalog.F($"the index declares resident buffers but has no resident source"));
		}
		RdaResidentBuffer buffer = _fileSystem.GlobalResidentBuffers[index];
		RdaByteSource source = _residentSource.Value;
		return RdaStoredBytes.Decode(source.Read(buffer.Offset, buffer.StoredSize), buffer.Flags, buffer.Size, source, buffer.Offset);
	}

	public byte[] Read(RdaFileSystemEntry file)
	{
		if (file.Archive < 0)
		{
			return ReadResident(file.Entry).ToArray();
		}
		return _archives[file.Archive].Value.Read(file.Entry);
	}

	public int ReadPrefix(RdaFileSystemEntry file, Span<byte> destination)
	{
		if (file.Archive < 0)
		{
			ReadOnlySpan<byte> slice = ReadResident(file.Entry);
			int count = Math.Min(destination.Length, slice.Length);
			slice.Slice(0, count).CopyTo(destination);
			return count;
		}
		return _archives[file.Archive].Value.ReadPrefix(file.Entry, destination);
	}

	public void CopyTo(RdaFileSystemEntry file, Stream destination)
	{
		if (file.Archive < 0)
		{
			destination.Write(ReadResident(file.Entry));
			return;
		}
		_archives[file.Archive].Value.CopyTo(file.Entry, destination);
	}

	private ReadOnlySpan<byte> ReadResident(RdaEntry entry)
	{
		if (_residentSource == null)
		{
			throw new InvalidDataException(TextCatalog.F($"{entry.Path} is memory-resident but the index has no resident source."));
		}
		if (entry.ResidentBuffer < 0 || entry.ResidentBuffer >= _fileSystem.GlobalResidentBuffers.Count)
		{
			throw new InvalidDataException(TextCatalog.F($"{entry.Path} names resident buffer {entry.ResidentBuffer}, which the index does not hold."));
		}
		byte[] block = _residentBlocks[entry.ResidentBuffer].Value;
		if (entry.Offset < 0 || entry.Size < 0 || entry.Offset > block.LongLength - entry.Size)
		{
			throw new InvalidDataException(TextCatalog.F($"{entry.Path} points outside resident buffer {entry.ResidentBuffer}."));
		}
		return block.AsSpan((int)entry.Offset, (int)entry.Size);
	}

	private RdaMemberReader Open(int index)
	{
		RdaArchiveStamp rdaArchiveStamp = _fileSystem.Archives[index];
		if (RdaArchiveStamp.Of(rdaArchiveStamp.Path) != rdaArchiveStamp)
		{
			throw new InvalidDataException(TextCatalog.F($"L’archive {Path.GetFileName(rdaArchiveStamp.Path)} a changé depuis la lecture des archives du jeu."));
		}
		return new RdaMemberReader(RdaByteSource.Map(rdaArchiveStamp.Path), _fileSystem.ResidentBuffers[index]);
	}

	public void Dispose()
	{
		foreach (Lazy<RdaMemberReader> item in _archives.Where((Lazy<RdaMemberReader> archive) => archive.IsValueCreated))
		{
			item.Value.Dispose();
		}
		if (_residentSource != null && _residentSource.IsValueCreated)
		{
			_residentSource.Value.Dispose();
		}
	}
}
