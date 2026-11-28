using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using IslandEditor.Core.Common;
using IslandEditor.Core.Localization;

namespace IslandEditor.Formats.Archive;
/// <summary>
/// Folder-backed implementation used for decoded game islands. It maps the same relative paths a
/// ZIP archive exposes to files below the decoded island folder, so import code does not need to
/// materialise an intermediate <c>*__interpreted.zip</c>.
/// </summary>
public sealed class FolderArchiveReadSession : IIslandArchiveSession
{
	private readonly string _root;

	private sealed record RequestedPath(string Original, string Normalized);

	private readonly Dictionary<string, string> _filesByPath;

	private bool _disposed;

	public FolderArchiveReadSession(string folderPath)
	{
		ArgumentNullException.ThrowIfNull(folderPath, nameof(folderPath));
		_root = Path.GetFullPath(folderPath);
		if (!Directory.Exists(_root))
		{
			throw new DirectoryNotFoundException(TextCatalog.F($"Dossier d’île introuvable : {folderPath}"));
		}
		_filesByPath = BuildFileLookup(_root);
	}

	public IReadOnlyList<ArchiveEntryIndex> ReadIndex()
	{
		ThrowIfDisposed();
		return (from pair in _filesByPath
			orderby pair.Key, StringComparer.OrdinalIgnoreCase
			select new ArchiveEntryIndex
			{
				RelativePath = pair.Key,
				SizeInBytes = new FileInfo(pair.Value).Length
			}).ToList();
	}

	public string ReadEntryText(string relativePath)
	{
		ThrowIfDisposed();
		return ReadText(FindFile(relativePath));
	}

	public byte[] ReadEntryBytes(string relativePath)
	{
		ThrowIfDisposed();
		return File.ReadAllBytes(FindFile(relativePath));
	}

	public IReadOnlyDictionary<string, byte[]> ReadEntriesBytes(IEnumerable<string> relativePaths)
	{
		ArgumentNullException.ThrowIfNull(relativePaths, nameof(relativePaths));
		ThrowIfDisposed();
		List<RequestedPath> list = PrepareRequestedPaths(relativePaths);
		Dictionary<string, byte[]> dictionary = new Dictionary<string, byte[]>(list.Count, StringComparer.OrdinalIgnoreCase);
		foreach (RequestedPath item in list)
		{
			dictionary[item.Original] = File.ReadAllBytes(FindFile(item));
		}
		return dictionary;
	}

	public void ProcessEntriesTextBatched(IEnumerable<string> relativePaths, int batchSize, Action<IReadOnlyDictionary<string, string>> consumeBatch)
	{
		ArgumentNullException.ThrowIfNull(relativePaths, nameof(relativePaths));
		ArgumentNullException.ThrowIfNull(consumeBatch, nameof(consumeBatch));
		if (batchSize <= 0)
		{
			throw new ArgumentOutOfRangeException(nameof(batchSize));
		}
		ThrowIfDisposed();
		List<RequestedPath> list = PrepareRequestedPaths(relativePaths);
		Dictionary<string, string> dictionary = new Dictionary<string, string>(Math.Min(batchSize, list.Count), StringComparer.OrdinalIgnoreCase);
		foreach (RequestedPath item in list)
		{
			dictionary[item.Original] = ReadText(FindFile(item));
			if (dictionary.Count >= batchSize)
			{
				consumeBatch(dictionary);
				dictionary = new Dictionary<string, string>(Math.Min(batchSize, list.Count), StringComparer.OrdinalIgnoreCase);
			}
		}
		if (dictionary.Count > 0)
		{
			consumeBatch(dictionary);
		}
	}

	public void ProcessEntriesBytes(IEnumerable<string> relativePaths, Action<string, byte[]> consumeEntry)
	{
		ArgumentNullException.ThrowIfNull(relativePaths, nameof(relativePaths));
		ArgumentNullException.ThrowIfNull(consumeEntry, nameof(consumeEntry));
		ThrowIfDisposed();
		foreach (RequestedPath item in PrepareRequestedPaths(relativePaths))
		{
			consumeEntry(item.Original, File.ReadAllBytes(FindFile(item)));
		}
	}

	public void Dispose()
	{
		_disposed = true;
	}

	private string FindFile(string relativePath)
	{
		return FindFile(new RequestedPath(relativePath, NormalizePath(relativePath)));
	}

	private string FindFile(RequestedPath path)
	{
		if (!_filesByPath.TryGetValue(path.Normalized, out string value))
		{
			throw new FileNotFoundException(TextCatalog.F($"Entrée d’île introuvable : {path.Original}"));
		}
		return value;
	}

	private void ThrowIfDisposed()
	{
		ObjectDisposedException.ThrowIf(_disposed, this);
	}

	private static string ReadText(string path)
	{
		using StreamReader streamReader = new StreamReader(path, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
		return PseudoXmlCharSanitizer.Sanitize(streamReader.ReadToEnd());
	}

	private static Dictionary<string, string> BuildFileLookup(string root)
	{
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		foreach (string file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
		{
			string key = NormalizePath(Path.GetRelativePath(root, file));
			dictionary.TryAdd(key, file);
		}
		return dictionary;
	}

	private static List<RequestedPath> PrepareRequestedPaths(IEnumerable<string> relativePaths)
	{
		return (from @group in (from path in relativePaths
				where !string.IsNullOrWhiteSpace(path)
				select new RequestedPath(path, NormalizePath(path))).GroupBy<RequestedPath, string>((RequestedPath path) => path.Normalized, StringComparer.OrdinalIgnoreCase)
			select @group.First()).ToList();
	}

	private static string NormalizePath(string path)
	{
		return path.Replace('\\', '/').TrimStart('/');
	}
}
