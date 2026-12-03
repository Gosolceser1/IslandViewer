using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using IslandEditor.Core.Localization;
using IslandEditor.Core.Rendering;

namespace IslandEditor.Formats.Archive;

/// <summary>
/// Reader for <c>maindata\file.db</c>, the index the engine opens before any archive.
///
/// Container format (published, and confirmed against the shipped bytes):
/// <list type="bullet">
/// <item>v1: https://github.com/lysannschlegel/RDAExplorer/wiki/file.db-format</item>
/// <item>v2/v3: https://github.com/anno-mods/FileDBReader/wiki/Anno-Fileformats:-compression-version-2-%26-3</item>
/// <item>reference reader: https://github.com/lysannschlegel/AnnoRDA (AnnoRDA.FileDB/Reader/FileSystemReader.cs)</item>
/// </list>
///
/// Tree grammar, as the reference reader walks it:
/// <code>
/// ArchiveMap
///   FileTree
///     PathMap  @String "data"      + List { PathMap | FileMap }
///     FileMap  @String "x.xml"     + List { @FileName @ArchiveFileIndex @Position
///                                          @CompressedSize @UncompressedSize
///                                          @ModificationTime @Flags @ResidentBufferIndex }
///   ArchiveFiles     -> List of List { @String "maindata/data0.rda" }
///   ResidentBuffers  -> List of List { @Size @Buffer }
/// </code>
///
/// Records are bound by the names in the document's own dictionary, never by numeric id: the
/// shipped ids do not match the order some published tools document.
/// </summary>
public sealed class GameFileDatabase : IDisposable
{
	public const string DatabaseFileName = "file.db";

	/// <summary>
	/// The index names a shipped install uses. Anno 1800 ships <c>file.db</c>; Anno 117 ships
	/// <c>file_h.db</c> (148,229,944 B, measured 2026-11-07). This is discovery only: whether the
	/// 117 document parses is a separate question, and a parse failure is reported, never guessed.
	/// </summary>
	public static readonly string[] IndexFileNames = ["file.db", "file_h.db"];

	/// <summary>The first shipped index in the folder, or null when neither name exists.</summary>
	public static string? FindIndex(string archiveFolder)
	{
		foreach (string name in IndexFileNames)
		{
			string candidate = System.IO.Path.Combine(archiveFolder, name);
			if (File.Exists(candidate))
			{
				return candidate;
			}
		}
		return null;
	}

	private const ushort StructureEndId = 0x0000;
	private const ushort ListId = 0x0001;
	private const ushort StringId = 0x8000;
	private const ushort FirstAttributeId = 0x8000;

	private const string ArchiveMapName = "ArchiveMap";
	private const string FileTreeName = "FileTree";
	private const string PathMapName = "PathMap";
	private const string FileMapName = "FileMap";
	private const string ArchiveFilesName = "ArchiveFiles";
	private const string ResidentBuffersName = "ResidentBuffers";

	private const string FileNameName = "FileName";
	private const string ArchiveFileIndexName = "ArchiveFileIndex";
	private const string PositionName = "Position";
	private const string CompressedSizeName = "CompressedSize";
	private const string UncompressedSizeName = "UncompressedSize";
	private const string ModificationTimeName = "ModificationTime";
	private const string FlagsName = "Flags";
	private const string ResidentBufferIndexName = "ResidentBufferIndex";
	private const string LastArchiveFileName = "LastArchiveFile";
	private const string SizeName = "Size";
	private const string BufferName = "Buffer";

	// FileDB footer sentinels: FileDb_ParseFooter 0x140099120 tests the high half of the u64 at
	// len-8 for -3 (0xFFFFFFFD) and accepts the alternate -2 (0xFFFFFFFE).
	// docs/anno1800/ANNO1800-01-CONTAINERS-FILEDB.md §1.3, docs/anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md §8.
	private const uint MagicV2 = 0xFFFFFFFEu;
	private const uint MagicV3 = 0xFFFFFFFDu;

	// The footer word at len-8 is the literal 8 in both shipped variants (READER-FILEDB §1.3:
	// "-0x08 | u32 | 8 — UNKNOWN meaning"; only its high half is tested). DetectVersion uses it
	// to tell a v2/v3 document from a v1 one, whose last u32 is a table offset.
	private const uint FooterWord = 8;

	// Smallest possible document: one 8-byte chunk header + the 24-byte footer.
	private const int MinimumDocumentSize = 8 + 24;

	// v2/v3 footer (24 bytes, READER-FILEDB §1.3): tag-table offset at len-0x10, attribute-table
	// offset at len-0x0C. v1 has no sentinel and its tag-table offset is the last u32 (len-4).
	private const int TagTableOffsetFromEnd = 16;
	private const int AttributeTableOffsetFromEnd = 12;

	// Corruption guard on the name-table count, not a content limit: the shipped maindata\file.db
	// (589,185,296 B) declares 6 tag names and 11 attribute names. A count above this cannot be a
	// name table and is rejected before allocating.
	private const int MaximumDictionaryEntries = 1 << 20;

	// I/O budget for the MD5 pass over file.db (4 MiB). Not a document value.
	private const int HashBufferBytes = 4 * 1024 * 1024;

	static GameFileDatabase()
	{
		RenderProvenance.DeclareBudget("import.fileDbHashBufferBytes", HashBufferBytes, "bytes per sequential MD5 read over file.db", "GameFileDatabase.HashOf");
	}

	private enum State
	{
		Root,
		ArchiveMap,
		FileTree,
		PathMap,
		PathContents,
		FileMap,
		FileContents,
		ArchiveFiles,
		ArchiveFileEntry,
		ResidentBuffers,
		ResidentBufferEntry,
		Skipped,
	}

	private sealed class FileRecord
	{
		public string? Path;
		public int ArchiveIndex;
		public long Position;
		public long CompressedSize;
		public long UncompressedSize;
		public long ModificationTime;
		public RdaBlockFlags Flags;
		public int ResidentBuffer = -1;
		public bool HasLocation;
	}

	private readonly RdaByteSource _source;

	private int _disposed;

	private GameFileDatabase(
		string path,
		RdaByteSource source,
		int version,
		IReadOnlyList<RdaArchiveStamp> archives,
		IReadOnlyList<string> archiveNames,
		IReadOnlyList<RdaFileSystemEntry> files,
		IReadOnlyList<RdaResidentBuffer> residentBuffers,
		string? lastArchiveFile,
		long parseMilliseconds,
		int deletedRecords,
		int residentRecords,
		int unlocatedRecords)
	{
		Path = path;
		_source = source;
		Version = version;
		Archives = archives;
		ArchiveNames = archiveNames;
		Files = files;
		ResidentBuffers = residentBuffers;
		LastArchiveFile = lastArchiveFile;
		ParseMilliseconds = parseMilliseconds;
		DeletedRecords = deletedRecords;
		ResidentRecords = residentRecords;
		UnlocatedRecords = unlocatedRecords;
	}

	/// <summary>Full path of the document this instance reads.</summary>
	public string Path { get; }

	public int Version { get; }

	/// <summary>Archives in <c>ArchiveFiles</c> order, resolved against the install folder.</summary>
	public IReadOnlyList<RdaArchiveStamp> Archives { get; }

	/// <summary>The archive names exactly as the document stores them (e.g. <c>maindata/data0.rda</c>).</summary>
	public IReadOnlyList<string> ArchiveNames { get; }

	/// <summary>Live file records; memory-resident entries carry <see cref="RdaFileSystemEntry.Archive"/> = -1.</summary>
	public IReadOnlyList<RdaFileSystemEntry> Files { get; }

	/// <summary>Resident buffers embedded in this document, addressed by <see cref="RdaEntry.ResidentBuffer"/>.</summary>
	public IReadOnlyList<RdaResidentBuffer> ResidentBuffers { get; }

	/// <summary>Last entry of <c>ArchiveFiles</c> as the document records it; the engine asserts it matches.</summary>
	public string? LastArchiveFile { get; }

	/// <summary>
	/// MD5 of the whole index document, computed on first read and cached for the lifetime of the
	/// database. <c>_hash</c> is non-null exactly when a hash has started; <c>_hashLock</c> guards
	/// both it and <c>_disposedForHash</c>, so a <see cref="Dispose"/> that races a reader either
	/// waits for the running hash or makes the factory refuse with <see cref="ObjectDisposedException"/>.
	/// </summary>
	/// <remarks>
	/// Deliberate difference from the engine: <c>rdsdk::CInOutBinary::ReadFromFile</c> (0x14009c4b0)
	/// hashes <c>file.db</c> while it opens it. We hash on first read because only checksum
	/// verification uses the value and the viewer never verifies — so the viewer pays nothing, and
	/// the tools pay only when they ask. No output changes.
	/// </remarks>
	private Task<string>? _hash;

	private object? _hashLock;

	private bool _disposedForHash;

	public string Md5Hex
	{
		get
		{
			Task<string> hash = LazyInitializer.EnsureInitialized(ref _hash, ref _hashLock, () =>
			{
				// EnsureInitialized runs this factory while holding _hashLock, and Dispose takes the
				// same lock to set the flag, so the check and the start cannot interleave.
				if (_disposedForHash)
				{
					throw new ObjectDisposedException(nameof(GameFileDatabase));
				}
				return Task.Run(() => HashOf(_source));
			});
			return hash.GetAwaiter().GetResult();
		}
	}

	public long ParseMilliseconds { get; }

	public int DeletedRecords { get; }

	/// <summary>Tag name -> number of subtrees this parser skipped because it does not consume that tag.</summary>
	public IReadOnlyDictionary<string, int> SkippedTags { get; private init; } = new Dictionary<string, int>();

	/// <summary>Attribute name -> number of file records that carried it without a field reading it.</summary>
	public IReadOnlyDictionary<string, int> UnreadRecordAttributes { get; private init; } = new Dictionary<string, int>();

	public int ResidentRecords { get; }

	/// <summary>
	/// Live records that declare no location (no <c>Position</c>/<c>CompressedSize</c>/<c>UncompressedSize</c>).
	/// Anno 117 ships one; the record is kept so its path still resolves, and a read of it fails
	/// with its own error rather than silently returning zero bytes.
	/// </summary>
	public int UnlocatedRecords { get; }

	public static string PathOf(string archiveFolder)
	{
		return FindIndex(archiveFolder) ?? System.IO.Path.Combine(archiveFolder, DatabaseFileName);
	}

	public static bool Exists(string archiveFolder)
	{
		return FindIndex(archiveFolder) != null;
	}

	public static GameFileDatabase Open(string archiveFolder)
	{
		string path = FindIndex(archiveFolder) ?? System.IO.Path.Combine(archiveFolder, DatabaseFileName);
		if (!File.Exists(path))
		{
			throw new FileNotFoundException(
				TextCatalog.F($"The game index is missing: tried {string.Join(", ", IndexFileNames)} in '{archiveFolder}'."), path);
		}
		Stopwatch stopwatch = Stopwatch.StartNew();
		RdaByteSource source = RdaByteSource.Map(path);
		try
		{
			// rdsdk::CInOutBinary::ReadFromFile (0x14009c4b0) hashes file.db while it opens it. We
			// deliberately hash lazily instead (see Md5Hex): only checksum verification reads the
			// value, and the viewer never does, so the parse no longer pays for it at all.
			// FileDb_ParseFooter (0x140099120) + CFileTree_ReadSections (0x14007db50).
			GameFileDatabase database = Parse(path, archiveFolder, source, stopwatch);
			stopwatch.Stop();
			return database;
		}
		catch
		{
			source.Dispose();
			throw;
		}
	}

	/// <summary>MD5 of the whole mapped document, in one sequential pass.</summary>
	private static string HashOf(RdaByteSource source)
	{
		using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.MD5);
		byte[] buffer = new byte[HashBufferBytes];
		long offset = 0;
		while (offset < source.Length)
		{
			int count = (int)Math.Min(buffer.Length, source.Length - offset);
			source.Read(offset, buffer.AsSpan(0, count));
			hash.AppendData(buffer, 0, count);
			offset += count;
		}
		return Convert.ToHexStringLower(hash.GetHashAndReset());
	}

	public void Dispose()
	{
		// Microsoft's dispose pattern: Dispose is idempotent and must not throw. A hash that has
		// already started is waited for, so the mapping is never unmapped under it; a hash that was
		// never started is not started here. Reading the field and setting the flag happen under the
		// same lock the factory takes, which is what makes "started" observable without a race.
		if (Interlocked.Exchange(ref _disposed, 1) != 0)
		{
			return;
		}
		object gate = LazyInitializer.EnsureInitialized(ref _hashLock)!;
		Task<string>? running;
		lock (gate)
		{
			_disposedForHash = true;
			running = _hash;
		}
		if (running != null)
		{
			// WhenAny completes successfully even when the inner task faults, so this waits without
			// throwing; reading Exception marks it observed.
			Task.WhenAny(running).GetAwaiter().GetResult();
			_ = running.Exception;
		}
		_source.Dispose();
	}

	private static GameFileDatabase Parse(string path, string archiveFolder, RdaByteSource source, Stopwatch stopwatch)
	{
		long size = source.Length;
		if (size < MinimumDocumentSize)
		{
			throw new InvalidDataException(TextCatalog.F($"'{path}' is too small to be a FileDB document."));
		}

		int version = DetectVersion(source, path);
		long tagsOffset;
		long attributesOffset;
		Dictionary<ushort, string> tagNames;
		Dictionary<ushort, string> attributeNames;
		if (version == 1)
		{
			tagsOffset = ReadInt32At(source, size - 4);
			(tagNames, long afterTags) = ReadDictionaryV1(source, tagsOffset);
			(attributeNames, _) = ReadDictionaryV1(source, afterTags);
			attributesOffset = afterTags;
		}
		else
		{
			tagsOffset = ReadUInt32At(source, size - TagTableOffsetFromEnd);
			attributesOffset = ReadUInt32At(source, size - AttributeTableOffsetFromEnd);
			tagNames = ReadDictionary(source, tagsOffset);
			attributeNames = ReadDictionary(source, attributesOffset);
		}

		Dictionary<string, ushort> tagIds = Invert(tagNames);
		Dictionary<string, ushort> attributeIds = Invert(attributeNames);

		ushort archiveMapId = RequireTag(tagIds, ArchiveMapName, path);
		ushort fileTreeId = RequireTag(tagIds, FileTreeName, path);
		ushort pathMapId = RequireTag(tagIds, PathMapName, path);
		ushort fileMapId = RequireTag(tagIds, FileMapName, path);
		ushort archiveFilesId = RequireTag(tagIds, ArchiveFilesName, path);
		ushort residentBuffersId = RequireTag(tagIds, ResidentBuffersName, path);

		ushort fileNameId = RequireAttribute(attributeIds, FileNameName, path);
		// The writer omits an attribute whose value is its default — Anno 1800's rule, measured again
		// on Anno 117 where Flags is absent in 429,300 of 452,477 records and ArchiveFileIndex in
		// 1,389. A missing optional attribute reads as 0; only FileName is required.
		ushort archiveIndexId = OptionalAttribute(attributeIds, ArchiveFileIndexName);
		ushort positionId = OptionalAttribute(attributeIds, PositionName);
		ushort compressedSizeId = OptionalAttribute(attributeIds, CompressedSizeName);
		ushort uncompressedSizeId = OptionalAttribute(attributeIds, UncompressedSizeName);
		ushort modificationTimeId = OptionalAttribute(attributeIds, ModificationTimeName);
		ushort flagsId = OptionalAttribute(attributeIds, FlagsName);
		ushort residentIndexId = OptionalAttribute(attributeIds, ResidentBufferIndexName);
		ushort lastArchiveFileId = RequireAttribute(attributeIds, LastArchiveFileName, path);
		ushort sizeId = OptionalAttribute(attributeIds, SizeName);
		ushort bufferId = OptionalAttribute(attributeIds, BufferName);

		// Capacity hints only. No value is read from them: the lists grow to whatever the document
		// declares, and the archive count/size come from ArchiveFiles and each RDA header.
		List<RdaFileSystemEntry> files = new List<RdaFileSystemEntry>();
		List<RdaResidentBuffer> residentBuffers = new List<RdaResidentBuffer>();
		List<string> archiveNames = new List<string>();
		string? lastArchiveFile = null;
		int deleted = 0;
		int resident = 0;
		int recordsSeen = 0;
		int unlocated = 0;
		// Reported, never silently dropped: tags this walk does not consume (their whole subtree is skipped)
		// and attributes on a file record that no field above reads (e.g. Anno 117's per-record key).
		Dictionary<string, int> skippedTags = new Dictionary<string, int>(StringComparer.Ordinal);
		Dictionary<string, int> unreadRecordAttributes = new Dictionary<string, int>(StringComparer.Ordinal);

		Stack<State> states = new Stack<State>();
		states.Push(State.Root);
		FileRecord? record = null;
		bool archiveEntryNamed = false;
		long residentOffset = -1;
		long residentStoredSize = 0;
		long residentSize = 0;

		byte[] header = new byte[8];
		byte[] small = new byte[8];
		long offset = 0;
		while (offset < tagsOffset)
		{
			source.Read(offset, header);
			int payloadSize = BinaryPrimitives.ReadInt32LittleEndian(header);
			ushort id = BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(4));
			offset += 8;
			if (payloadSize < 0 || offset + payloadSize > size)
			{
				throw source.Damaged(offset - 8);
			}

			if (id == StructureEndId)
			{
				if (states.Count <= 1)
				{
					break;
				}
				State finished = states.Pop();
				if (finished == State.FileContents && record != null)
				{
					if (record.Path != null)
					{
						if ((record.Flags & RdaBlockFlags.Deleted) != 0)
						{
							deleted++;
						}
						else if ((record.Flags & RdaBlockFlags.MemoryResident) != 0)
						{
							// The writer omits ResidentBufferIndex when it is 0, so residency is
							// decided by Flags and an absent index means buffer 0.
							int buffer = record.ResidentBuffer >= 0 ? record.ResidentBuffer : 0;
							resident++;
							files.Add(new RdaFileSystemEntry(-1, new RdaEntry(record.Path, record.Position, record.UncompressedSize, record.UncompressedSize, record.ModificationTime, RdaBlockFlags.None, buffer)));
						}
						else
						{
							if (!record.HasLocation)
							{
								// The writer omitted Position/CompressedSize/UncompressedSize. Anno 117
								// ships exactly one such live record; keep it, count it, and let a read
								// fail with its own error.
								unlocated++;
							}
							files.Add(new RdaFileSystemEntry(record.ArchiveIndex, new RdaEntry(record.Path, record.Position, record.CompressedSize, record.UncompressedSize, record.ModificationTime, record.Flags, -1)));
						}
					}
					record = null;
				}
				else if (finished == State.ResidentBufferEntry && residentOffset >= 0)
				{
					residentBuffers.Add(new RdaResidentBuffer(residentOffset, residentStoredSize, residentSize, RdaBlockFlags.None));
					residentOffset = -1;
				}
				continue;
			}

			if (id >= FirstAttributeId)
			{
				State state = states.Peek();
				if (id == StringId)
				{
					if (state == State.ArchiveFileEntry && !archiveEntryNamed)
					{
						archiveNames.Add(ReadString(source, offset, payloadSize));
						archiveEntryNamed = true;
					}
					else if (state == State.FileMap && record == null)
					{
						// The first 0x8000 value is the leaf name in Anno 1800 and an 8-byte FNV-1a64
						// key in Anno 117. Adopt it as a path only when it is printable UTF-16;
						// FileName overwrites it either way, but a hash must never become a path.
						record = new FileRecord
						{
							Path = IsUtf16Text(source, offset, payloadSize)
								? ReadString(source, offset, payloadSize)
								: string.Empty
						};
					}
				}
				else if (state == State.FileContents && record != null)
				{
					if (id == fileNameId)
					{
						record.Path = ReadString(source, offset, payloadSize);
					}
					else if (id == archiveIndexId)
					{
						record.ArchiveIndex = (int)ReadUnsigned(source, offset, payloadSize, small);
					}
					else if (id == positionId)
					{
						record.Position = (long)ReadUnsigned(source, offset, payloadSize, small);
					record.HasLocation = true;
					}
					else if (id == compressedSizeId)
					{
						record.CompressedSize = (long)ReadUnsigned(source, offset, payloadSize, small);
					}
					else if (id == uncompressedSizeId)
					{
						record.UncompressedSize = (long)ReadUnsigned(source, offset, payloadSize, small);
					}
					else if (id == modificationTimeId)
					{
						record.ModificationTime = (long)ReadUnsigned(source, offset, payloadSize, small);
					}
					else if (id == flagsId)
					{
						record.Flags = (RdaBlockFlags)ReadUnsigned(source, offset, payloadSize, small);
					}
					else if (id == residentIndexId)
					{
						record.ResidentBuffer = (int)ReadUnsigned(source, offset, payloadSize, small);
					}
					else
					{
						string name = attributeNames.TryGetValue(id, out string? known) ? known : $"#{id}";
						unreadRecordAttributes[name] = unreadRecordAttributes.GetValueOrDefault(name) + 1;
					}
				}
				else if (state == State.ArchiveMap && id == lastArchiveFileId)
				{
					lastArchiveFile = ReadString(source, offset, payloadSize);
				}
				else if (state == State.ResidentBufferEntry)
				{
					if (id == sizeId)
					{
						residentSize = (long)ReadUnsigned(source, offset, payloadSize, small);
					}
					else if (id == bufferId)
					{
						residentOffset = offset;
						residentStoredSize = payloadSize;
					}
				}
				offset += Align(payloadSize);
				continue;
			}

			State current = states.Peek();
			State next;
			if (id == archiveMapId && current == State.Root)
			{
				next = State.ArchiveMap;
			}
			else if (id == fileTreeId && current == State.ArchiveMap)
			{
				next = State.FileTree;
			}
			else if (id == pathMapId && (current == State.FileTree || current == State.PathContents))
			{
				next = State.PathMap;
			}
			else if (id == fileMapId && (current == State.FileTree || current == State.PathContents || current == State.ArchiveMap))
			{
				// Anno 117 puts FileMap directly under ArchiveMap (no FileTree/PathMap levels); the
				// path comes from each record's FileName, not from the tree.
				next = State.FileMap;
			}
			else if (id == ListId && current == State.PathMap)
			{
				next = State.PathContents;
			}
			else if (id == ListId && current == State.FileMap)
			{
				next = State.FileContents;
				recordsSeen++;
			}
			else if (id == archiveFilesId && current == State.ArchiveMap)
			{
				next = State.ArchiveFiles;
			}
			else if (id == ListId && current == State.ArchiveFiles)
			{
				next = State.ArchiveFileEntry;
				archiveEntryNamed = false;
			}
			else if (id == residentBuffersId && current == State.ArchiveMap)
			{
				next = State.ResidentBuffers;
			}
			else if (id == ListId && current == State.ResidentBuffers)
			{
				next = State.ResidentBufferEntry;
				residentOffset = -1;
				residentStoredSize = 0;
				residentSize = 0;
			}
			else
			{
				next = State.Skipped;
				if (current != State.Skipped)
				{
					string name = tagNames.TryGetValue(id, out string? known) ? known : $"#{id}";
					skippedTags[name] = skippedTags.GetValueOrDefault(name) + 1;
				}
			}
			states.Push(next);
		}

		// A document that yields no file is not an empty index: it is a schema this parser does not
		// understand. This is the trap that matters — with the attributes relaxed and no
		// flat-FileMap branch, Anno 117 produced 42 archives and 0 files with no exception.
		if (files.Count == 0)
		{
			throw new InvalidDataException(TextCatalog.F(
				$"'{path}' declares {archiveNames.Count} archive(s) and {recordsSeen} file record(s) but no file survived the walk; refusing an empty index."));
		}

		RdaFileSystemEntry[] sorted = files.ToArray();
		Array.Sort(sorted, (RdaFileSystemEntry left, RdaFileSystemEntry right) => RdaFileSystem.PathComparer.Compare(left.Path, right.Path));

		foreach (RdaFileSystemEntry entry in sorted)
		{
			if (string.IsNullOrEmpty(entry.Path) || entry.Path.Contains('\uFFFD'))
			{
				throw new InvalidDataException(TextCatalog.F(
					$"'{path}' has a live record with no usable path (archive {entry.Archive})."));
			}
		}

		// Path rule, not a stored value: ArchiveFiles records names as the engine sees them from the
		// install root ("maindata/data0.rda"), while archiveFolder is the folder that holds file.db
		// (normally ...\maindata). The original names stay available in ArchiveNames.
		RdaArchiveStamp[] archives = archiveNames
			.Select((string name) => RdaArchiveStamp.Of(System.IO.Path.Combine(archiveFolder, System.IO.Path.GetFileName(name))))
			.ToArray();

		return new GameFileDatabase(path, source, version, archives, archiveNames, sorted, residentBuffers, lastArchiveFile, stopwatch.ElapsedMilliseconds, deleted, resident, unlocated)
		{
			SkippedTags = skippedTags,
			UnreadRecordAttributes = unreadRecordAttributes,
		};
	}

	private static int DetectVersion(RdaByteSource source, string path)
	{
		long size = source.Length;
		byte[] tail = new byte[8];
		source.Read(size - 8, tail);
		uint first = BinaryPrimitives.ReadUInt32LittleEndian(tail);
		uint second = BinaryPrimitives.ReadUInt32LittleEndian(tail.AsSpan(4));
		if (first == FooterWord && second == MagicV2)
		{
			return 2;
		}
		if (first == FooterWord && second == MagicV3)
		{
			return 3;
		}
		int offset = ReadInt32At(source, size - 4);
		if (offset >= 2 && offset <= size - 4)
		{
			return 1;
		}
		throw new InvalidDataException(TextCatalog.F($"'{path}' is not a FileDB document (tail {first:X8} {second:X8})."));
	}

	private static Dictionary<ushort, string> ReadDictionary(RdaByteSource source, long offset)
	{
		byte[] buffer = new byte[4];
		source.Read(offset, buffer);
		int count = BinaryPrimitives.ReadInt32LittleEndian(buffer);
		if (count < 0 || count > MaximumDictionaryEntries)
		{
			throw source.Damaged(offset);
		}
		byte[] ids = new byte[count * 2];
		source.Read(offset + 4, ids);
		Dictionary<ushort, string> names = new Dictionary<ushort, string>(count);
		long position = offset + 4 + count * 2;
		for (int i = 0; i < count; i++)
		{
			ushort id = BinaryPrimitives.ReadUInt16LittleEndian(ids.AsSpan(i * 2));
			names[id] = ReadNullTerminated(source, ref position);
		}
		return names;
	}

	private static (Dictionary<ushort, string> Names, long Position) ReadDictionaryV1(RdaByteSource source, long offset)
	{
		long position = offset;
		int count = Read7BitEncodedInt(source, ref position);
		Dictionary<ushort, string> names = new Dictionary<ushort, string>(count);
		byte[] idBytes = new byte[2];
		for (int i = 0; i < count; i++)
		{
			string name = ReadNullTerminated(source, ref position);
			source.Read(position, idBytes);
			position += 2;
			names[BinaryPrimitives.ReadUInt16LittleEndian(idBytes)] = name;
		}
		return (names, position);
	}

	private static string ReadNullTerminated(RdaByteSource source, ref long position)
	{
		List<byte> bytes = new List<byte>(32);
		byte[] one = new byte[1];
		while (true)
		{
			source.Read(position, one);
			position++;
			if (one[0] == 0)
			{
				break;
			}
			bytes.Add(one[0]);
		}
		return Encoding.ASCII.GetString(bytes.ToArray());
	}

	private static int Read7BitEncodedInt(RdaByteSource source, ref long position)
	{
		int result = 0;
		int shift = 0;
		byte[] one = new byte[1];
		while (true)
		{
			source.Read(position, one);
			position++;
			result |= (one[0] & 0x7F) << shift;
			if ((one[0] & 0x80) == 0)
			{
				return result;
			}
			shift += 7;
			// 7 bits per byte; an int32 needs at most 5 bytes (35 bits) in .NET's 7-bit encoding.
			if (shift > 35)
			{
				throw source.Damaged(position);
			}
		}
	}

	private static string ReadString(RdaByteSource source, long offset, int length)
	{
		if (length <= 0)
		{
			return string.Empty;
		}
		byte[] bytes = source.Read(offset, length);
		return Encoding.Unicode.GetString(bytes).TrimEnd('\0');
	}

	private static ulong ReadUnsigned(RdaByteSource source, long offset, int length, byte[] buffer)
	{
		int take = Math.Min(Math.Min(length, buffer.Length), 8);
		if (take <= 0)
		{
			return 0;
		}
		source.Read(offset, buffer.AsSpan(0, take));
		ulong value = 0;
		for (int i = take - 1; i >= 0; i--)
		{
			value = (value << 8) | buffer[i];
		}
		return value;
	}

	private static long ReadUInt32At(RdaByteSource source, long offset)
	{
		byte[] buffer = new byte[4];
		source.Read(offset, buffer);
		return BinaryPrimitives.ReadUInt32LittleEndian(buffer);
	}

	private static int ReadInt32At(RdaByteSource source, long offset)
	{
		byte[] buffer = new byte[4];
		source.Read(offset, buffer);
		return BinaryPrimitives.ReadInt32LittleEndian(buffer);
	}

	private static long Align(long value)
	{
		return (value + 7) & ~7L;
	}

	private static Dictionary<string, ushort> Invert(Dictionary<ushort, string> names)
	{
		Dictionary<string, ushort> result = new Dictionary<string, ushort>(names.Count, StringComparer.Ordinal);
		foreach (KeyValuePair<ushort, string> pair in names)
		{
			result[pair.Value] = pair.Key;
		}
		return result;
	}

	private static ushort RequireTag(Dictionary<string, ushort> ids, string name, string path)
	{
		if (!ids.TryGetValue(name, out ushort id))
		{
			throw new InvalidDataException(TextCatalog.F($"'{path}' has no '{name}' structure in its dictionary."));
		}
		return id;
	}

	private static ushort RequireAttribute(Dictionary<string, ushort> ids, string name, string path)
	{
		if (!ids.TryGetValue(name, out ushort id))
		{
			throw new InvalidDataException(TextCatalog.F($"'{path}' has no '{name}' attribute in its dictionary."));
		}
		return id;
	}

	/// <summary>
	/// An attribute the writer may omit. Returns 0 ("absent") instead of throwing; every attribute
	/// id is at least <c>0x8000</c>, so 0 cannot collide with a real one.
	/// </summary>
	private static ushort OptionalAttribute(Dictionary<string, ushort> ids, string name)
	{
		return ids.TryGetValue(name, out ushort id) ? id : (ushort)0;
	}

	/// <summary>
	/// True when a payload decodes as printable UTF-16 (trailing NUL padding allowed). Used to tell
	/// an Anno 1800 leaf name from an Anno 117 8-byte FNV key before the FileName attribute arrives.
	/// </summary>
	private static bool IsUtf16Text(RdaByteSource source, long offset, int length)
	{
		if (length <= 0 || (length & 1) != 0)
		{
			return false;
		}
		byte[] bytes = new byte[length];
		source.Read(offset, bytes);
		for (int i = 0; i + 1 < bytes.Length; i += 2)
		{
			char c = (char)(bytes[i] | (bytes[i + 1] << 8));
			if (c == '\0')
			{
				continue;
			}
			if (c < 0x20 || c == '\uFFFD')
			{
				return false;
			}
		}
		return true;
	}
}
