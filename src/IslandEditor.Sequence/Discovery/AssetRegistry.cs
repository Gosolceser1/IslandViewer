using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence.Discovery;

/// <summary>One file the engine index maps.</summary>
/// <param name="Path">The index path (for a nested member: <c>container|member</c>).</param>
/// <param name="Archive">Archive index in the engine's ArchiveFiles order; -1 for a memory-resident file.</param>
public sealed record AssetRecord(string Path, string Extension, int Archive, long Size, long StoredSize, RdaBlockFlags Flags, string? Container)
{
	public bool IsResident => Archive < 0;
	public bool IsNested => Container != null;
}

/// <summary>Per-extension census with the handler this codebase has for it.</summary>
public sealed record FormatSummary(string Extension, int Count, long Bytes, string ContentKind, FormatHandler? Handler);

/// <summary>
/// The asset registry (step 3 of the data-driven runtime): one queryable view of every file the engine's own index
/// (<c>file.db</c> / <c>file_h.db</c>) maps, for Anno 1800 and Anno 117 alike. Consumers ask it instead of rescanning
/// <see cref="RdaFileSystem.Files"/> with their own filters, so discovery, path normalisation and the
/// supported/unsupported verdict live in one place and every query is the same for every consumer.
///
/// <para>Path lookup applies only the normalisation every Anno 1800 resolver shares (lowercase via the index
/// comparer, <c>\</c> → <c>/</c>, leading <c>/</c> stripped unless <c>//</c>; PROVEN, e.g. <c>sub_141ebca50</c> and
/// <c>sub_141e59210</c>). Type-specific resolver rules (texture slices, fallbacks, companion files) belong to the
/// per-format resolver stage, not here. For Anno 117 the same normalisation is applied as the index comparer's
/// behaviour only; Anno 117's own resolver normalisation is NOT traced.</para>
/// </summary>
public sealed class AssetRegistry : IDisposable
{
	private readonly AssetRecord[] _records;
	private readonly Dictionary<string, AssetRecord> _byPath;
	private readonly RdaFileSystemReader _reader;
	private readonly RdaFileSystem _index;
	private IReadOnlyList<FormatSummary>? _formats;

	public GameId Game { get; }
	public GameFileDatabase Database { get; }
	public IReadOnlyList<AssetRecord> Records => _records;

	private AssetRegistry(GameId game, GameFileDatabase database)
	{
		Game = game;
		Database = database;
		_index = RdaFileSystem.FromFileDatabase(database);
		_reader = _index.OpenReader();
		_records = database.Files.Select(file =>
		{
			int bar = file.Path.IndexOf('|');
			return new AssetRecord(file.Path, ExtensionOf(bar >= 0 ? file.Path[(bar + 1)..] : file.Path), file.Archive, file.Entry.Size, file.Entry.StoredSize, file.Entry.Flags, bar >= 0 ? file.Path[..bar] : null);
		}).ToArray();
		_byPath = new Dictionary<string, AssetRecord>(_records.Length, RdaFileSystem.PathComparer);
		foreach (AssetRecord record in _records)
		{
			_byPath[record.Path] = record;
		}
	}

	/// <summary>Opens the registry from the install's own engine index; throws when the install has none.</summary>
	public static AssetRegistry Open(GameInstall install)
	{
		if (!GameFileDatabase.Exists(install.ArchiveFolder))
		{
			throw new FileNotFoundException($"no engine index ({GameFileDatabase.DatabaseFileName}) in '{install.ArchiveFolder}'");
		}
		return new AssetRegistry(install.Profile.Id, GameFileDatabase.Open(install.ArchiveFolder));
	}

	/// <summary>The shared resolver normalisation (see the class summary); not a type-specific rule.</summary>
	public static string Normalize(string path)
	{
		string normal = path.Replace('\\', '/');
		return normal.StartsWith("//", StringComparison.Ordinal) ? normal : normal.TrimStart('/');
	}

	public bool TryGet(string path, out AssetRecord record) => _byPath.TryGetValue(Normalize(path), out record!);

	public bool Contains(string path) => _byPath.ContainsKey(Normalize(path));

	public IEnumerable<AssetRecord> WithExtension(string extension) =>
		_records.Where(record => string.Equals(record.Extension, extension, StringComparison.OrdinalIgnoreCase));

	/// <summary>Records whose path starts with <paramref name="folder"/> (normalised; a trailing '/' is added).</summary>
	public IEnumerable<AssetRecord> Under(string folder)
	{
		string prefix = Normalize(folder);
		if (!prefix.EndsWith('/'))
		{
			prefix += "/";
		}
		return _records.Where(record => record.Path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
	}

	/// <summary>Members the index maps inside a nested container (<c>container|member</c>).</summary>
	public IEnumerable<AssetRecord> MembersOf(string container) =>
		_records.Where(record => record.Container != null && RdaFileSystem.PathComparer.Equals(record.Container, Normalize(container)));

	public byte[] Read(AssetRecord record) => _reader.Read(ToEntry(record));

	public int ReadPrefix(AssetRecord record, Span<byte> destination) => _reader.ReadPrefix(ToEntry(record), destination);

	/// <summary>Census per extension, content kind from the first bytes of up to <paramref name="samples"/> files, and the handler.</summary>
	public IReadOnlyList<FormatSummary> Formats(int samples = 3)
	{
		if (_formats != null)
		{
			return _formats;
		}
		List<FormatSummary> result = [];
		foreach (IGrouping<string, AssetRecord> group in _records.GroupBy(record => record.Extension, StringComparer.OrdinalIgnoreCase))
		{
			HashSet<string> kinds = [];
			foreach (AssetRecord record in group.Take(samples))
			{
				byte[] prefix = new byte[24];
				try
				{
					kinds.Add(ContentKinds.Classify(prefix.AsSpan(0, ReadPrefix(record, prefix))));
				}
				catch (Exception exception) when (exception is IOException or InvalidDataException or ArgumentException)
				{
					kinds.Add($"UNREADABLE ({exception.GetType().Name})");
				}
			}
			string kind = string.Join(" / ", kinds.Order(StringComparer.Ordinal));
			result.Add(new FormatSummary(group.Key, group.Count(), group.Sum(record => record.Size), kind, FormatHandlers.For(Game, group.Key, kind)));
		}
		_formats = result.OrderByDescending(summary => summary.Count).ToArray();
		return _formats;
	}

	private RdaFileSystemEntry ToEntry(AssetRecord record)
	{
		_index.TryFind(record.Path, out RdaFileSystemEntry entry);
		return entry;
	}

	public static string ExtensionOf(string path)
	{
		string extension = System.IO.Path.GetExtension(path);
		return extension.Length == 0 ? "(none)" : extension.ToLowerInvariant();
	}

	public void Dispose()
	{
		_reader.Dispose();
		Database.Dispose();
	}
}

/// <summary>Content kind from a file's first bytes. Signatures are the formats' own magic values.</summary>
public static class ContentKinds
{
	public static string Classify(ReadOnlySpan<byte> bytes)
	{
		if (bytes.Length == 0)
		{
			return "empty";
		}
		if (bytes.StartsWith("PK\u0003\u0004"u8))
		{
			return "ZIP container";
		}
		if (bytes.StartsWith("Resource File V2.2"u8))
		{
			return "RDA container";
		}
		if (bytes.StartsWith("DDS "u8))
		{
			return "DDS";
		}
		if (bytes.StartsWith("\u0089PNG"u8))
		{
			return "PNG";
		}
		if (bytes.StartsWith("RIFF"u8))
		{
			return "RIFF";
		}
		if (bytes.StartsWith("DXBC"u8))
		{
			return "DXBC";
		}
		if (bytes.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]) || bytes.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE]))
		{
			return "text (BOM)";
		}
		if (bytes[0] == (byte)'<')
		{
			return "XML/text";
		}
		int printable = 0;
		foreach (byte b in bytes)
		{
			if (b is >= 0x20 and < 0x7f or (byte)'\r' or (byte)'\n' or (byte)'\t')
			{
				printable++;
			}
		}
		return printable == bytes.Length ? "text" : $"binary {Convert.ToHexString(bytes[..Math.Min(4, bytes.Length)])}";
	}
}
