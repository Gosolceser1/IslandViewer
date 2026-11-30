using System.Collections.Generic;
using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence;

/// <summary>
/// Game data backed by the installed RDA archives: the file.db index plus one reader. This is the
/// original source, and the reference every other source has to reproduce byte for byte.
/// </summary>
public sealed class ArchiveGameDataSource : IGameDataSource
{
	private readonly RdaFileSystem _index;
	private readonly RdaFileSystemReader _reader;
	private string[]? _paths;

	public ArchiveGameDataSource(RdaFileSystem index, RdaFileSystemReader reader)
	{
		_index = index;
		_reader = reader;
	}

	public IEnumerable<string> Paths
	{
		get
		{
			_paths ??= _index.Files.Select(file => file.Path).ToArray();
			return _paths;
		}
	}

	public bool TryFind(string path, out GameSourceEntry entry)
	{
		if (_index.TryFind(path, out RdaFileSystemEntry file))
		{
			entry = new GameSourceEntry(file.Path, file.Entry.Size, file.Entry.Offset, file.Archive);
			return true;
		}
		entry = default;
		return false;
	}

	public byte[] Read(string path)
	{
		// The game writes the shader variants it actually compiled to
		// <Documents>\<game>\shaders\precompiled\*.fxo.  Those files are absolute paths, not archive
		// members: read them off disk so the engine can run the exact variant the game chose on this
		// machine instead of the archive's compile-time variants.
		if (Path.IsPathRooted(path) && File.Exists(path))
		{
			return File.ReadAllBytes(path);
		}
		if (!_index.TryFind(path, out RdaFileSystemEntry file))
		{
			throw new FileNotFoundException($"not in the game index: {path}", path);
		}
		return _reader.Read(file);
	}

	public byte[] ReadPrefix(string path, int count)
	{
		if (!_index.TryFind(path, out RdaFileSystemEntry file))
		{
			throw new FileNotFoundException($"not in the game index: {path}", path);
		}
		byte[] buffer = new byte[Math.Min(count, file.Entry.Size)];
		int read = _reader.ReadPrefix(file, buffer);
		return read == buffer.Length ? buffer : buffer[..read];
	}
}
