using System.Collections.Generic;
using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence;

/// <summary>
/// Game data backed by the installed RDA archives: the file.db index plus one reader. This is the
/// original source, and the reference every other source has to reproduce byte for byte.
/// </summary>
public sealed class ArchiveGameDataSource : IGameDataSource, IProbingGameDataSource
{
	/// <summary>
	/// Set while a traced wrapper (the viewer's TracedGameDataSource) is calling in: that wrapper records the operation,
	/// so this source does not record it twice. A direct call (a render pass holding the raw archive) is traced here, so
	/// no read of the session escapes the trace.
	/// </summary>
	[ThreadStatic]
	private static int _wrapperDepth;

	public static void EnterWrapper() => _wrapperDepth++;

	public static void ExitWrapper() => _wrapperDepth--;

	private static string DirectCaller()
	{
		System.Diagnostics.StackTrace stack = new(2, false);
		foreach (System.Diagnostics.StackFrame frame in stack.GetFrames())
		{
			Type? type = frame.GetMethod()?.DeclaringType;
			while (type is { DeclaringType: not null } && type.Name.StartsWith('<'))
			{
				type = type.DeclaringType;
			}
			if (type != null && type != typeof(ArchiveGameDataSource) && !type.Name.Contains("GameDataSource", StringComparison.Ordinal))
			{
				return $"{type.Name}.{frame.GetMethod()!.Name}";
			}
		}
		return "";
	}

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
		bool found = _index.TryFind(path, out RdaFileSystemEntry file);
		entry = found ? new GameSourceEntry(file.Path, file.Entry.Size, file.Entry.Offset, file.Archive) : default;
		if (_wrapperDepth == 0)
		{
			IslandEditor.Core.Logging.Log.Trace("data", "find", found ? "ok" : "MISS", path, found ? file.Entry.Size : -1, detail: "direct archive call", caller: DirectCaller());
		}
		return found;
	}

	/// <summary>An existence check whose miss is expected (traced as probe / absent, not find / MISS).</summary>
	public bool Probe(string path, out GameSourceEntry entry)
	{
		bool found = _index.TryFind(path, out RdaFileSystemEntry file);
		entry = found ? new GameSourceEntry(file.Path, file.Entry.Size, file.Entry.Offset, file.Archive) : default;
		if (_wrapperDepth == 0)
		{
			IslandEditor.Core.Logging.Log.Trace("data", "probe", found ? "ok" : "absent", path, found ? file.Entry.Size : -1, detail: "direct archive call, expected-maybe-absent check", caller: DirectCaller());
		}
		return found;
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
		byte[] bytes = _reader.Read(file);
		if (_wrapperDepth == 0)
		{
			IslandEditor.Core.Logging.Log.Trace("data", "read", "ok", path, bytes.Length, detail: "direct archive call", caller: DirectCaller());
			IslandEditor.Core.Logging.LoadUse.MarkRead(path);
		}
		return bytes;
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
