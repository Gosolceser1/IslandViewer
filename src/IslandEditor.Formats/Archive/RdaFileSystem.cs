using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace IslandEditor.Formats.Archive;

public sealed class RdaFileSystem
{
	public static readonly StringComparer PathComparer = StringComparer.OrdinalIgnoreCase;

	private readonly RdaFileSystemEntry[] _files;

	public IReadOnlyList<RdaArchiveStamp> Archives { get; }

	public IReadOnlyList<IReadOnlyList<RdaResidentBuffer>> ResidentBuffers { get; }

	/// <summary>
	/// Resident buffers embedded in <c>maindata\file.db</c> (the engine's memory-resident files).
	/// Entries with <see cref="RdaFileSystemEntry.Archive"/> = -1 are sliced out of these.
	/// </summary>
	public IReadOnlyList<RdaResidentBuffer> GlobalResidentBuffers { get; }

	/// <summary>Path of the document that holds <see cref="GlobalResidentBuffers"/>; null when unused.</summary>
	public string? ResidentSource { get; }

	public IReadOnlyList<RdaFileSystemEntry> Files => _files;

	internal RdaFileSystem(IReadOnlyList<RdaArchiveStamp> archives, IReadOnlyList<IReadOnlyList<RdaResidentBuffer>> residentBuffers, RdaFileSystemEntry[] sortedFiles)
		: this(archives, residentBuffers, sortedFiles, Array.Empty<RdaResidentBuffer>(), null)
	{
	}

	internal RdaFileSystem(IReadOnlyList<RdaArchiveStamp> archives, IReadOnlyList<IReadOnlyList<RdaResidentBuffer>> residentBuffers, RdaFileSystemEntry[] sortedFiles, IReadOnlyList<RdaResidentBuffer> globalResidentBuffers, string? residentSource)
	{
		Archives = archives;
		ResidentBuffers = residentBuffers;
		_files = sortedFiles;
		GlobalResidentBuffers = globalResidentBuffers;
		ResidentSource = residentSource;
	}

	/// <summary>
	/// Builds the index from the engine's own <c>maindata\file.db</c>: the archive list is the
	/// document's <c>ArchiveFiles</c> order and every entry is the record the engine would read.
	/// </summary>
	public static RdaFileSystem FromFileDatabase(GameFileDatabase database)
	{
		IReadOnlyList<RdaResidentBuffer>[] residentPerArchive = new IReadOnlyList<RdaResidentBuffer>[database.Archives.Count];
		for (int i = 0; i < residentPerArchive.Length; i++)
		{
			residentPerArchive[i] = Array.Empty<RdaResidentBuffer>();
		}
		return new RdaFileSystem(database.Archives, residentPerArchive, database.Files.ToArray(), database.ResidentBuffers, database.Path);
	}

	public static RdaFileSystem Build(IReadOnlyList<string> archivesInLoadOrder)
	{
		RdaArchiveStamp[] stamps = archivesInLoadOrder.Select(RdaArchiveStamp.Of).ToArray();
		RdaDirectory[] directories = new RdaDirectory[stamps.Length];
		Parallel.For(0, stamps.Length, delegate(int index)
		{
			using RdaByteSource source = RdaByteSource.Map(stamps[index].Path);
			directories[index] = RdaDirectory.Read(source);
		});
		return new RdaFileSystem(stamps, directories.Select((RdaDirectory directory) => directory.ResidentBuffers).ToArray(), Merge(directories));
	}

	internal static RdaFileSystemEntry[] Merge(IReadOnlyList<RdaDirectory> directoriesInLoadOrder)
	{
		Dictionary<string, RdaFileSystemEntry> dictionary = new Dictionary<string, RdaFileSystemEntry>(PathComparer);
		for (int i = 0; i < directoriesInLoadOrder.Count; i++)
		{
			foreach (RdaEntry entry in directoriesInLoadOrder[i].Entries)
			{
				if (entry.IsDeleted)
				{
					dictionary.Remove(entry.Path);
				}
				else
				{
					dictionary[entry.Path] = new RdaFileSystemEntry(i, entry);
				}
			}
		}
		RdaFileSystemEntry[] array = dictionary.Values.ToArray();
		Array.Sort(array, (RdaFileSystemEntry left, RdaFileSystemEntry right) => PathComparer.Compare(left.Path, right.Path));
		return array;
	}

	public bool TryFind(string path, out RdaFileSystemEntry file)
	{
		int num = LowerBound(path);
		if (num < _files.Length && PathComparer.Equals(_files[num].Path, path))
		{
			file = _files[num];
			return true;
		}
		file = default(RdaFileSystemEntry);
		return false;
	}

	public IEnumerable<RdaFileSystemEntry> StartingWith(string prefix)
	{
		for (int index = LowerBound(prefix); index < _files.Length && _files[index].Path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase); index++)
		{
			yield return _files[index];
		}
	}

	public RdaFileSystemReader OpenReader()
	{
		return new RdaFileSystemReader(this);
	}

	private int LowerBound(string path)
	{
		int num = 0;
		int num2 = _files.Length;
		while (num < num2)
		{
			int num3 = num + (num2 - num) / 2;
			if (PathComparer.Compare(_files[num3].Path, path) < 0)
			{
				num = num3 + 1;
			}
			else
			{
				num2 = num3;
			}
		}
		return num;
	}
}
