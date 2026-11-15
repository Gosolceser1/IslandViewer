using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace IslandEditor.Formats.Archive;

public sealed class RdaArchive : IDisposable
{
	private readonly RdaMemberReader _reader;

	public string Name => _reader.Name;

	public RdaDirectory Directory { get; }

	public IReadOnlyList<RdaEntry> Files => (from entry in RdaFileSystem.Merge(new global::ReadOnlySingleElementList<RdaDirectory>(Directory))
		select entry.Entry).ToArray();

	private RdaArchive(RdaByteSource source)
	{
		try
		{
			Directory = RdaDirectory.Read(source);
			_reader = new RdaMemberReader(source, Directory.ResidentBuffers);
		}
		catch
		{
			source.Dispose();
			throw;
		}
	}

	public static RdaArchive Open(string path)
	{
		return new RdaArchive(RdaByteSource.Map(path));
	}

	public static RdaArchive FromBytes(string name, ReadOnlyMemory<byte> bytes)
	{
		return new RdaArchive(RdaByteSource.FromBytes(name, bytes));
	}

	public byte[] Read(RdaEntry entry)
	{
		return _reader.Read(entry);
	}

	public int ReadPrefix(RdaEntry entry, Span<byte> destination)
	{
		return _reader.ReadPrefix(entry, destination);
	}

	public void CopyTo(RdaEntry entry, Stream destination)
	{
		_reader.CopyTo(entry, destination);
	}

	public void Dispose()
	{
		_reader.Dispose();
	}
}
