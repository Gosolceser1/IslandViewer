using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace IslandEditor.Formats.Archive;

public static class RdaFileSystemIndexFile
{
	// This is *this tool's* cache file, not a shipped game format: the magic and version only have
	// to agree between Write and Read below. A mismatch makes Read return null, which rebuilds the
	// index from file.db, so the value is never used as game content.
	private static readonly byte[] Magic = "RDAFSIDX"u8.ToArray();

	private const int Version = 1; // layout of the cache file written by Write

	public static void Write(RdaFileSystem fileSystem, Stream stream)
	{
		using BinaryWriter binaryWriter = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
		binaryWriter.Write(Magic);
		binaryWriter.Write(Version);
		binaryWriter.Write(fileSystem.Archives.Count);
		for (int i = 0; i < fileSystem.Archives.Count; i++)
		{
			RdaArchiveStamp rdaArchiveStamp = fileSystem.Archives[i];
			binaryWriter.Write(rdaArchiveStamp.Path);
			binaryWriter.Write(rdaArchiveStamp.Length);
			binaryWriter.Write(rdaArchiveStamp.LastWriteTimeUtcTicks);
			binaryWriter.Write(fileSystem.ResidentBuffers[i].Count);
			foreach (RdaResidentBuffer item in fileSystem.ResidentBuffers[i])
			{
				binaryWriter.Write(item.Offset);
				binaryWriter.Write(item.StoredSize);
				binaryWriter.Write(item.Size);
				binaryWriter.Write((int)item.Flags);
			}
		}
		binaryWriter.Write(fileSystem.Files.Count);
		string previous = string.Empty;
		foreach (RdaFileSystemEntry file in fileSystem.Files)
		{
			int num = SharedPrefixLength(previous, file.Path);
			binaryWriter.Write7BitEncodedInt(num);
			binaryWriter.Write(file.Path.Substring(num));
			binaryWriter.Write7BitEncodedInt(file.Archive);
			binaryWriter.Write(file.Entry.Offset);
			binaryWriter.Write(file.Entry.StoredSize);
			binaryWriter.Write(file.Entry.Size);
			binaryWriter.Write(file.Entry.Timestamp);
			binaryWriter.Write((int)file.Entry.Flags);
			binaryWriter.Write7BitEncodedInt(file.Entry.ResidentBuffer + 1);
			previous = file.Path;
		}
	}

	public static RdaFileSystem? Read(Stream stream, IReadOnlyList<RdaArchiveStamp> archivesInLoadOrder)
	{
		using BinaryReader binaryReader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
		if (!((ReadOnlySpan<byte>)binaryReader.ReadBytes(Magic.Length).AsSpan()).SequenceEqual((ReadOnlySpan<byte>)Magic) || binaryReader.ReadInt32() != Version)
		{
			return null;
		}
		int num = binaryReader.ReadInt32();
		if (num != archivesInLoadOrder.Count)
		{
			return null;
		}
		IReadOnlyList<RdaResidentBuffer>[] array = new IReadOnlyList<RdaResidentBuffer>[num];
		for (int i = 0; i < num; i++)
		{
			RdaArchiveStamp stored = new RdaArchiveStamp(binaryReader.ReadString(), binaryReader.ReadInt64(), binaryReader.ReadInt64());
			if (!SameArchive(stored, archivesInLoadOrder[i]))
			{
				return null;
			}
			RdaResidentBuffer[] array2 = new RdaResidentBuffer[binaryReader.ReadInt32()];
			for (int j = 0; j < array2.Length; j++)
			{
				array2[j] = new RdaResidentBuffer(binaryReader.ReadInt64(), binaryReader.ReadInt64(), binaryReader.ReadInt64(), (RdaBlockFlags)binaryReader.ReadInt32());
			}
			array[i] = array2;
		}
		RdaFileSystemEntry[] array3 = new RdaFileSystemEntry[binaryReader.ReadInt32()];
		string text = string.Empty;
		for (int k = 0; k < array3.Length; k++)
		{
			int num2 = binaryReader.Read7BitEncodedInt();
			if (num2 > text.Length)
			{
				throw new InvalidDataException("RdaFileSystemIndexFile");
			}
			string text2 = string.Concat(text.AsSpan(0, num2), binaryReader.ReadString().AsSpan());
			int num3 = binaryReader.Read7BitEncodedInt();
			if (num3 >= num)
			{
				throw new InvalidDataException("RdaFileSystemIndexFile");
			}
			array3[k] = new RdaFileSystemEntry(num3, new RdaEntry(text2, binaryReader.ReadInt64(), binaryReader.ReadInt64(), binaryReader.ReadInt64(), binaryReader.ReadInt64(), (RdaBlockFlags)binaryReader.ReadInt32(), binaryReader.Read7BitEncodedInt() - 1));
			text = text2;
		}
		return new RdaFileSystem(archivesInLoadOrder, array, array3);
	}

	private static bool SameArchive(RdaArchiveStamp stored, RdaArchiveStamp current)
	{
		return string.Equals(stored.Path, current.Path, StringComparison.OrdinalIgnoreCase) && stored.Length == current.Length && stored.LastWriteTimeUtcTicks == current.LastWriteTimeUtcTicks;
	}

	private static int SharedPrefixLength(string previous, string path)
	{
		int num = Math.Min(previous.Length, path.Length);
		int i;
		for (i = 0; i < num && previous[i] == path[i]; i++)
		{
		}
		if (i > 0 && char.IsHighSurrogate(path[i - 1]))
		{
			i--;
		}
		return i;
	}
}
