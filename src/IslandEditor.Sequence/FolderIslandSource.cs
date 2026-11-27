using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence;

/// <summary>
/// Read-only source for one island copied out of the game: the island folder wins, everything else
/// comes from the 1800 index. Validator-only — the viewer never constructs it (<c>AGENTS.md</c>: the
/// viewer reads <c>&lt;game&gt;\maindata</c> only).
/// </summary>
/// <remarks>
/// The folder is presented under a virtual <c>data/</c> directory so the loader's sibling rules work:
/// <c>data/&lt;name&gt;.a7m</c> has <c>data/_gamedata/&lt;name&gt;/…</c> beside it. Each <c>.a7m</c> is
/// opened as the nested archive the engine mounts, and its members are exposed with the index's
/// separator (<c>data/&lt;name&gt;.a7m|rd3d.data</c>), so the scene loader reads a folder island the
/// same way it reads one out of <c>file.db</c>.
/// </remarks>
public sealed class FolderIslandSource : IGameDataSource
{
	private const string Prefix = "data/";

	private readonly Dictionary<string, byte[]> _files = new(StringComparer.OrdinalIgnoreCase);
	private readonly IGameDataSource _fallback;
	private readonly string[] _paths;

	public FolderIslandSource(string folder, IGameDataSource fallback)
	{
		if (!Directory.Exists(folder))
		{
			throw new DirectoryNotFoundException($"island folder not found: {folder}");
		}
		_fallback = fallback;
		List<string> paths = new();
		foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Order(StringComparer.OrdinalIgnoreCase))
		{
			string relative = Path.GetRelativePath(folder, file).Replace('\\', '/');
			string path = Prefix + relative;
			byte[] bytes = File.ReadAllBytes(file);
			_files[path] = bytes;
			paths.Add(path);
			// Island containers by content (IslandContainers), not by extension.
			if (IslandContainers.IsIslandContainer(path, bytes))
			{
				AddMembers(path, bytes, paths);
			}
		}
		_paths = paths
			.Concat(fallback.Paths.Where(path => !_files.ContainsKey(path)))
			.ToArray();
	}

	private void AddMembers(string container, byte[] bytes, List<string> paths)
	{
		using RdaArchive nested = RdaArchive.FromBytes(container, bytes);
		foreach (RdaEntry entry in nested.Files)
		{
			string member = entry.Path.Replace('\\', '/').TrimStart('/');
			if (member.Length == 0)
			{
				continue;
			}
			string path = container + "|" + member;
			_files[path] = nested.Read(entry);
			paths.Add(path);
		}
	}

	public IEnumerable<string> Paths => _paths;

	public bool TryFind(string path, out GameSourceEntry entry)
	{
		if (_files.TryGetValue(path, out byte[]? bytes))
		{
			entry = new GameSourceEntry(path, bytes.LongLength, 0, -1);
			return true;
		}
		return _fallback.TryFind(path, out entry);
	}

	public byte[] Read(string path)
	{
		if (_files.TryGetValue(path, out byte[]? bytes))
		{
			return bytes;
		}
		return _fallback.Read(path);
	}

	public byte[] ReadPrefix(string path, int count)
	{
		if (_files.TryGetValue(path, out byte[]? bytes))
		{
			return bytes.Length <= count ? bytes : bytes[..count];
		}
		return _fallback.ReadPrefix(path, count);
	}
}
