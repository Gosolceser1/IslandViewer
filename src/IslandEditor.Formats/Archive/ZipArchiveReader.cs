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
		RenderProvenance.DeclareBudget("import.pagePollMs", PagePollMilliseconds, "milliseconds between consumer polls of the page queue", "ZipArchiveReader.ProcessEntriesTextPipelined");
		RenderProvenance.DeclareBudget("import.stallTimeoutMs", PageStallTimeoutMilliseconds, "milliseconds without a page batch before the read pipeline reports a failure", "ZipArchiveReader.ProcessEntriesTextPipelined");
		RenderProvenance.DeclareBudget("import.drainTimeoutMs", ReaderDrainTimeoutMilliseconds, "milliseconds to wait for reader sessions after the queue closes", "ZipArchiveReader.ProcessEntriesTextPipelined");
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

	/// <summary>A batch of inflated entry texts plus the paths that produced them, in the same order.</summary>
	private sealed record PageTextBatch(string[] Paths, string[] Texts);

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

	// Bounded waits of the page-read pipeline. They are safety nets, not tuning: a page is about a
	// megabyte of XML, so a window this long without a single batch means the pass is wedged.
	private const int PagePollMilliseconds = 500;

	private const int PageStallTimeoutMilliseconds = 120000;

	private const int ReaderDrainTimeoutMilliseconds = 30000;

	/// <summary>
	/// Reads the requested text entries with <paramref name="readers"/> independent archive handles and
	/// hands each batch to <paramref name="consumeBatch"/> as soon as it has been read, inflated and
	/// UTF-8 decoded. The batches are bounded (<paramref name="readers"/> batches queued at most), so a
	/// caller that parses on its own thread overlaps inflate and parse without holding the whole island
	/// in memory.
	///
	/// One handle per reader is required, not a detail: a <see cref="ZipArchive"/> shares its
	/// underlying stream with every entry it opens, so concurrent reads through one session corrupt
	/// each other. Separate sessions are separate FileStreams over the same file (FileShare.Read).
	/// A folder-backed island opens folder sessions instead, where each read is an independent
	/// File.ReadAllText and the parallelism is safe for the same reason.
	/// </summary>
	public ArchiveReadStats ProcessEntriesTextPipelined(string archivePath, IEnumerable<string> relativePaths, int batchSize, int readers, Action<IReadOnlyList<string>, IReadOnlyList<string>> consumeBatch, CancellationToken token)
	{
		ArgumentNullException.ThrowIfNull(archivePath, nameof(archivePath));
		ArgumentNullException.ThrowIfNull(relativePaths, nameof(relativePaths));
		ArgumentNullException.ThrowIfNull(consumeBatch, nameof(consumeBatch));
		if (batchSize <= 0)
		{
			throw new ArgumentOutOfRangeException(nameof(batchSize));
		}
		List<RequestedPath> requested = PrepareRequestedPaths(relativePaths);
		if (requested.Count == 0)
		{
			return new ArchiveReadStats(0, 0, 0, 0L, 0L);
		}
		string[] paths = requested.Select((RequestedPath path) => path.Original).ToArray();
		int readerCount = Math.Clamp(readers, 1, paths.Length);
		long[] readMilliseconds = new long[1];
		Exception?[] failure = new Exception?[1];
		int[] runningReaders = new int[1] { readerCount };
		int delivered = 0;
		int batches = 0;
		Stopwatch wall = Stopwatch.StartNew();
		using BlockingCollection<PageTextBatch> queue = new BlockingCollection<PageTextBatch>(readerCount);
		Task[] workers = new Task[readerCount];
		try
		{
			for (int i = 0; i < readerCount; i++)
			{
				int offset = i;
				workers[i] = Task.Run(delegate
				{
					try
					{
						ReadChunk(archivePath, paths, batchSize, readerCount, offset, queue, readMilliseconds, failure);
					}
					finally
					{
						// The consumer's loop below only ends when the collection says no more items
						// will arrive. A reader that simply runs out of work must say so, or the
						// consumer blocks on an empty queue forever: that was the hang that froze
						// island open after the fast import whenever the page pass succeeded.
						if (Interlocked.Decrement(ref runningReaders[0]) == 0)
						{
							queue.CompleteAdding();
						}
					}
				});
			}
			int idleMilliseconds = 0;
			while (true)
			{
				token.ThrowIfCancellationRequested();
				if (queue.TryTake(out PageTextBatch? batch, PagePollMilliseconds) && batch != null)
				{
					idleMilliseconds = 0;
					// Parsing happens here, on the calling thread, while the readers keep inflating.
					consumeBatch(batch.Paths, batch.Texts);
					batches++;
					delivered += batch.Texts.Length;
					continue;
				}
				if (workers.All((Task worker) => worker.IsCompleted))
				{
					// Every reader is done and the queue is drained. Without the completion signal
					// above this is also the guard that ends the loop instead of waiting forever.
					break;
				}
				idleMilliseconds += PagePollMilliseconds;
				if (idleMilliseconds >= PageStallTimeoutMilliseconds)
				{
					// A page batch is about a megabyte of XML and takes milliseconds: a whole stall
					// window with readers still alive means the pipeline is wedged. Report it as a
					// read failure (the caller keeps the coarse map) instead of hanging the open.
					throw new InvalidOperationException(TextCatalog.F($"Page read pipeline stalled: {delivered} of {paths.Length} page(s) delivered in {batches} batch(es), {runningReaders[0]} of {readerCount} reader(s) still running after {idleMilliseconds} ms without a batch (source '{archivePath}')."));
				}
			}
		}
		finally
		{
			// Unblocks readers that are waiting for queue space when the consumer stops (cancel or a
			// parse failure), then waits for them so no worker outlives the caller. The wait is
			// bounded: a reader stuck in the OS can no longer freeze the caller's thread.
			queue.CompleteAdding();
			if (!Task.WaitAll(workers, ReaderDrainTimeoutMilliseconds))
			{
				DiagnosticsLog.Write(LogCategory.Import, $"page read pipeline: {workers.Count((Task worker) => !worker.IsCompleted)} of {readerCount} reader(s) did not stop within {ReaderDrainTimeoutMilliseconds} ms after the queue closed; abandoning them so the caller can finish (source '{archivePath}')", LogLevel.Warning);
			}
		}
		token.ThrowIfCancellationRequested();
		if (failure[0] != null)
		{
			ExceptionDispatchInfo.Capture(failure[0]).Throw();
		}
		return new ArchiveReadStats(delivered, batches, readerCount, Interlocked.Read(ref readMilliseconds[0]), wall.ElapsedMilliseconds);
	}

	private void ReadChunk(string archivePath, string[] paths, int batchSize, int readerCount, int offset, BlockingCollection<PageTextBatch> queue, long[] readMilliseconds, Exception?[] failure)
	{
		try
		{
			using IIslandArchiveSession session = OpenAnySession(archivePath);
			// Interleaved batches: consecutive batches go to different readers so one large page
			// cannot leave the other readers idle at the end of the list.
			for (int start = offset * batchSize; start < paths.Length; start += readerCount * batchSize)
			{
				int length = Math.Min(batchSize, paths.Length - start);
				string[] texts = new string[length];
				Stopwatch read = Stopwatch.StartNew();
				for (int i = 0; i < length; i++)
				{
					texts[i] = session.ReadEntryText(paths[start + i]);
				}
				read.Stop();
				Interlocked.Add(ref readMilliseconds[0], read.ElapsedMilliseconds);
				string[] batchPaths = new string[length];
				Array.Copy(paths, start, batchPaths, 0, length);
				queue.Add(new PageTextBatch(batchPaths, texts));
			}
		}
		catch (InvalidOperationException) when (queue.IsAddingCompleted)
		{
			// The queue was closed because the consumer stopped (or another reader failed); nothing
			// left to deliver. Any other InvalidOperationException is a real failure and is recorded.
		}
		catch (Exception ex) when (ex is not OutOfMemoryException)
		{
			Interlocked.CompareExchange(ref failure[0], ex, null);
			queue.CompleteAdding();
		}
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
