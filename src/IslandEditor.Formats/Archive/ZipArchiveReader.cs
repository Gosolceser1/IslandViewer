using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using IslandEditor.Core.Common;
using IslandEditor.Core.Localization;
using IslandEditor.Core.Rendering;

namespace IslandEditor.Formats.Archive;

public sealed class ZipArchiveReader
{
	// 128 KB read buffer: an I/O budget, not island content.
	private const int PageReadBufferBytes = 131072;

	// Read-pipeline safety budgets, declared once so the session report can tell them apart from a
	// game value. They bound time, never content: the pages and their payloads come from the archive.
	static ZipArchiveReader()
	{
		RenderProvenance.DeclareBudget("import.readBufferBytes", PageReadBufferBytes, "bytes per archive FileStream read buffer", "ZipArchiveReader.ZipArchiveReadSession ctor");
	}

	public sealed class ZipArchiveReadSession : IIslandArchiveSession
	{
		private readonly FileStream _stream;

		private readonly ZipArchive _archive;

		private readonly Dictionary<string, ZipArchiveEntry> _entriesByPath;

		private bool _disposed;

		internal ZipArchiveReadSession(string zipPath)
		{
			// 128 KB read buffer + sequential hint: an I/O budget, not island content.
			_stream = new FileStream(zipPath, FileMode.Open, FileAccess.Read, FileShare.Read, PageReadBufferBytes, FileOptions.SequentialScan);
			_archive = new ZipArchive(_stream, ZipArchiveMode.Read, leaveOpen: true);
			_entriesByPath = BuildEntryLookup(_archive);
		}

		public IReadOnlyList<ArchiveEntryIndex> ReadIndex()
		{
			ThrowIfDisposed();
			return (from entry in _archive.Entries
				where !string.IsNullOrWhiteSpace(entry.Name)
				select new ArchiveEntryIndex
				{
					RelativePath = NormalizePath(entry.FullName),
					SizeInBytes = entry.Length
				}).ToList();
		}

		public byte[] ReadEntryBytes(string relativePath)
		{
			ThrowIfDisposed();
			return ZipArchiveReader.ReadEntryBytes(FindEntry(relativePath));
		}

		public string ReadEntryText(string relativePath)
		{
			ThrowIfDisposed();
			return ZipArchiveReader.ReadEntryText(FindEntry(relativePath));
		}

		public IReadOnlyDictionary<string, byte[]> ReadEntriesBytes(IEnumerable<string> relativePaths)
		{
			ArgumentNullException.ThrowIfNull(relativePaths, nameof(relativePaths));
			ThrowIfDisposed();
			List<RequestedPath> list = PrepareRequestedPaths(relativePaths);
			Dictionary<string, byte[]> dictionary = new Dictionary<string, byte[]>(list.Count, StringComparer.OrdinalIgnoreCase);
			foreach (RequestedPath item in list)
			{
				dictionary[item.Original] = ZipArchiveReader.ReadEntryBytes(FindEntry(item));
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
				dictionary[item.Original] = ZipArchiveReader.ReadEntryText(FindEntry(item));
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
				consumeEntry(item.Original, ZipArchiveReader.ReadEntryBytes(FindEntry(item)));
			}
		}

		public void Dispose()
		{
			if (!_disposed)
			{
				_archive.Dispose();
				_stream.Dispose();
				_disposed = true;
			}
		}

		private ZipArchiveEntry FindEntry(string relativePath)
		{
			RequestedPath path = new RequestedPath(relativePath, NormalizePath(relativePath));
			return FindEntry(path);
		}

		private ZipArchiveEntry FindEntry(RequestedPath path)
		{
			if (!_entriesByPath.TryGetValue(path.Normalized, out ZipArchiveEntry value))
			{
				throw new FileNotFoundException(TextCatalog.F($"Entrée ZIP introuvable : {path.Original}"));
			}
			return value;
		}

		private void ThrowIfDisposed()
		{
			ObjectDisposedException.ThrowIf(_disposed, this);
		}
	}

	private sealed record RequestedPath(string Original, string Normalized);

	public ZipArchiveReadSession OpenSession(string zipPath)
	{
		return new ZipArchiveReadSession(zipPath);
	}

	public FolderArchiveReadSession OpenFolderSession(string folderPath)
	{
		return new FolderArchiveReadSession(folderPath);
	}

	/// <summary>Opens a ZIP archive or a decoded island folder using the matching session.</summary>
	public IIslandArchiveSession OpenAnySession(string path)
	{
		ArgumentNullException.ThrowIfNull(path, nameof(path));
		return Directory.Exists(path) ? new FolderArchiveReadSession(path) : new ZipArchiveReadSession(path);
	}

	public IReadOnlyList<ArchiveEntryIndex> ReadIndex(string zipPath)
	{
		using ZipArchiveReadSession zipArchiveReadSession = OpenSession(zipPath);
		return zipArchiveReadSession.ReadIndex();
	}

	public byte[] ReadEntryBytes(string zipPath, string relativePath)
	{
		using ZipArchiveReadSession zipArchiveReadSession = OpenSession(zipPath);
		return zipArchiveReadSession.ReadEntryBytes(relativePath);
	}

	public string ReadEntryText(string zipPath, string relativePath)
	{
		using ZipArchiveReadSession zipArchiveReadSession = OpenSession(zipPath);
		return zipArchiveReadSession.ReadEntryText(relativePath);
	}

	public IReadOnlyDictionary<string, byte[]> ReadEntriesBytes(string zipPath, IEnumerable<string> relativePaths)
	{
		ArgumentNullException.ThrowIfNull(relativePaths, nameof(relativePaths));
		var list = (from @group in (from path in relativePaths
				where !string.IsNullOrWhiteSpace(path)
				select new
				{
					Original = path,
					Normalized = NormalizePath(path)
				}).GroupBy(path => path.Normalized, StringComparer.OrdinalIgnoreCase)
			select @group.First()).ToList();
		if (list.Count == 0)
		{
			return new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
		}
		using ZipArchiveReadSession zipArchiveReadSession = OpenSession(zipPath);
		return zipArchiveReadSession.ReadEntriesBytes(list.Select(path => path.Original));
	}

	public void ProcessEntriesTextBatched(string zipPath, IEnumerable<string> relativePaths, int batchSize, Action<IReadOnlyDictionary<string, string>> consumeBatch)
	{
		ArgumentNullException.ThrowIfNull(relativePaths, nameof(relativePaths));
		ArgumentNullException.ThrowIfNull(consumeBatch, nameof(consumeBatch));
		if (batchSize <= 0)
		{
			throw new ArgumentOutOfRangeException(nameof(batchSize));
		}
		using ZipArchiveReadSession zipArchiveReadSession = OpenSession(zipPath);
		zipArchiveReadSession.ProcessEntriesTextBatched(relativePaths, batchSize, consumeBatch);
	}

	public void ProcessEntriesBytes(string zipPath, IEnumerable<string> relativePaths, Action<string, byte[]> consumeEntry)
	{
		ArgumentNullException.ThrowIfNull(relativePaths, nameof(relativePaths));
		ArgumentNullException.ThrowIfNull(consumeEntry, nameof(consumeEntry));
		using ZipArchiveReadSession zipArchiveReadSession = OpenSession(zipPath);
		zipArchiveReadSession.ProcessEntriesBytes(relativePaths, consumeEntry);
	}

	private static byte[] ReadEntryBytes(ZipArchiveEntry entry)
	{
		if (entry.Length > int.MaxValue)
		{
			throw new InvalidDataException(TextCatalog.F($"Entrée ZIP trop volumineuse : {entry.FullName}"));
		}
		using Stream stream = entry.Open();
		byte[] array = GC.AllocateUninitializedArray<byte>((int)entry.Length);
		stream.ReadExactly(array);
		return array;
	}

	private static string ReadEntryText(ZipArchiveEntry entry)
	{
		using Stream stream = entry.Open();
		using StreamReader streamReader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
		return PseudoXmlCharSanitizer.Sanitize(streamReader.ReadToEnd());
	}

	private static List<RequestedPath> PrepareRequestedPaths(IEnumerable<string> relativePaths)
	{
		return (from @group in (from path in relativePaths
				where !string.IsNullOrWhiteSpace(path)
				select new RequestedPath(path, NormalizePath(path))).GroupBy<RequestedPath, string>((RequestedPath path) => path.Normalized, StringComparer.OrdinalIgnoreCase)
			select @group.First()).ToList();
	}

	private static Dictionary<string, ZipArchiveEntry> BuildEntryLookup(ZipArchive archive)
	{
		return archive.Entries.Where((ZipArchiveEntry entry) => !string.IsNullOrWhiteSpace(entry.Name)).GroupBy<ZipArchiveEntry, string>((ZipArchiveEntry entry) => NormalizePath(entry.FullName), StringComparer.OrdinalIgnoreCase).ToDictionary<IGrouping<string, ZipArchiveEntry>, string, ZipArchiveEntry>((IGrouping<string, ZipArchiveEntry> group) => group.Key, (IGrouping<string, ZipArchiveEntry> group) => group.First(), StringComparer.OrdinalIgnoreCase);
	}

	private static string NormalizePath(string path)
	{
		return path.Replace('\\', '/').TrimStart('/');
	}
}
