using System.Collections.Concurrent;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence;

/// <summary>
/// Opens <c>&lt;game&gt;\maindata</c> through the engine's own index (<c>file.db</c> →
/// <see cref="RdaFileSystem"/>), reads EVERY live entry and decodes it with
/// <see cref="GameDocumentReader"/>. Results are streamed: a bounded queue holds at most a few
/// documents per worker, so the 80 GB install never sits in memory.
/// </summary>
internal sealed class MaindataReader : IDisposable
{
	private readonly GameFileDatabase _database;
	private readonly RdaFileSystem _index;
	private readonly RdaFileSystemReader _reader;
	private readonly GameFileDbFormat _fileDb;

	public MaindataReader(string maindata, GameFileDbFormat fileDb)
	{
		_database = GameFileDatabase.Open(maindata);
		_index = RdaFileSystem.FromFileDatabase(_database);
		_reader = _index.OpenReader();
		_fileDb = fileDb;
	}

	public IReadOnlyList<RdaFileSystemEntry> Entries => _index.Files;

	/// <summary>The engine file index (file.db), for path lookups.</summary>
	public RdaFileSystem Index => _index;

	/// <summary>
	/// Every selected entry, decoded. <paramref name="workers"/> is a CPU budget for this run
	/// (an execution rule, not a game value). Output order is completion order.
	/// </summary>
	public IEnumerable<GameDocument> ReadAll(IEnumerable<RdaFileSystemEntry> entries, int workers)
	{
		using BlockingCollection<GameDocument> output = new(boundedCapacity: workers * 4);
		Task producer = Task.Run(() =>
		{
			try
			{
				Parallel.ForEach(entries, new ParallelOptions { MaxDegreeOfParallelism = workers }, entry =>
				{
					output.Add(ReadOne(entry));
				});
			}
			finally
			{
				output.CompleteAdding();
			}
		});
		foreach (GameDocument document in output.GetConsumingEnumerable())
		{
			yield return document;
		}
		producer.GetAwaiter().GetResult();
	}

	/// <summary>The first bytes of one entry (format detection without reading the whole file).</summary>
	public int ReadPrefix(RdaFileSystemEntry entry, Span<byte> destination) => _reader.ReadPrefix(entry, destination);

	/// <summary>The raw bytes of one entry.</summary>
	public byte[] ReadBytes(RdaFileSystemEntry entry) => _reader.Read(entry);

	public GameDocument ReadOne(RdaFileSystemEntry entry)
	{
		byte[] data;
		try
		{
			data = _reader.Read(entry);
		}
		catch (Exception ex)
		{
			return GameDocumentReader.Failed(entry.Path, GameDocumentReader.FormatReadFailed, entry.Entry.Size, ex);
		}
		return GameDocumentReader.Read(entry.Path, data, _fileDb);
	}

	public void Dispose()
	{
		_reader.Dispose();
		_database.Dispose();
	}
}
