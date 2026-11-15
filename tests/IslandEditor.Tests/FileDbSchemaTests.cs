using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using IslandEditor.Formats.Archive;
using Xunit;

namespace IslandEditor.Tests;

/// <summary>
/// The FileDB index reader against synthetic documents: the Anno 117 flat layout and the schema
/// guard. The guard is the important one — a document whose FileMap is not understood must throw,
/// never return an empty index.
/// </summary>
public sealed class FileDbSchemaTests
{
	private const ushort ArchiveMap = 2;
	private const ushort FileMap = 3;
	private const ushort FileTree = 4;
	private const ushort PathMap = 5;
	private const ushort ArchiveFiles = 6;
	private const ushort ResidentBuffers = 7;
	private const ushort List = 1;
	private const ushort End = 0;
	private const ushort StringId = 0x8000;
	private const ushort FileName = 0x8001;
	private const ushort ArchiveFileIndex = 0x8002;
	private const ushort Position = 0x8003;
	private const ushort CompressedSize = 0x8004;
	private const ushort UncompressedSize = 0x8005;
	private const ushort ModificationTime = 0x8006;
	private const ushort Flags = 0x8007;
	private const ushort LastArchiveFile = 0x8008;

	[Fact]
	public void FlatFileMap_UnderArchiveMap_IsRead()
	{
		byte[] document = Build(flat: true);
		string path = Write(document);
		try
		{
			using GameFileDatabase database = GameFileDatabase.Open(Path.GetDirectoryName(path)!);
			Assert.Equal(3, database.Version);
			Assert.Single(database.Files);
			Assert.Equal("data/x.dds", database.Files[0].Path);
			Assert.Equal(3, database.Files[0].Archive);
			Assert.Equal(792, database.Files[0].Entry.Offset);
			Assert.Single(database.ArchiveNames);
			Assert.Equal("maindata/x.rda", database.ArchiveNames[0]);
			Assert.Equal(0, database.UnlocatedRecords);
		}
		finally
		{
			File.Delete(path);
		}
	}

	[Fact]
	public void FileMap_WhereTheParserDoesNotExpectIt_ThrowsInsteadOfReturningNoFiles()
	{
		// FileMap directly under Root: the state machine sends it to Skipped, so no record is seen.
		// Before the guard this returned 1 archive and 0 files with no exception.
		byte[] document = Build(flat: false);
		string path = Write(document);
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			InvalidDataException error = Assert.Throws<InvalidDataException>(() =>
			{
				using GameFileDatabase database = GameFileDatabase.Open(Path.GetDirectoryName(path)!);
			});
			Assert.Contains("refusing an empty index", error.Message, StringComparison.OrdinalIgnoreCase);
		}
		finally
		{
			File.Delete(path);
		}
	}

	[Fact]
	public async Task Md5Hex_RacingDispose_ReturnsTheValueOrThrowsObjectDisposed()
	{
		// Contract, not a reproduction of the timing window: whichever way the race falls, a reader
		// gets the md5 or ObjectDisposedException — never a crash and never a silent empty string.
		for (int i = 0; i < 200; i++)
		{
			string path = Write(Build(flat: true));
			string folder = Path.GetDirectoryName(path)!;
			try
			{
				GameFileDatabase database = GameFileDatabase.Open(folder);
				string? value = null;
				Exception? failure = null;
				using ManualResetEventSlim start = new(false);
				Task reader = Task.Run(() =>
				{
					start.Wait();
					try
					{
						value = database.Md5Hex;
					}
					catch (Exception error)
					{
						failure = error;
					}
				});
				Task disposer = Task.Run(() =>
				{
					start.Wait();
					database.Dispose();
				});
				start.Set();
				await Task.WhenAll(reader, disposer);
				database.Dispose();

				Assert.True(
					value != null || failure is ObjectDisposedException,
					$"iteration {i}: value={value ?? "null"} failure={failure?.GetType().Name ?? "none"}");
				Assert.True(failure == null || failure is ObjectDisposedException, failure?.ToString());
			}
			finally
			{
				Directory.Delete(folder, recursive: true);
			}
		}
	}

	// ------------------------------------------------------------------ document builder

	private static byte[] Build(bool flat)
	{
		List<(ushort Id, byte[] Payload)> chunks = new();
		void Add(ushort id, byte[]? payload = null) => chunks.Add((id, payload ?? Array.Empty<byte>()));

		Add(flat ? ArchiveMap : FileMap);
		Add(flat ? FileMap : ArchiveMap);
		Add(StringId, new byte[] { 0xF6, 0x57, 0xD5, 0x90, 0x40, 0x47, 0xAF, 0x1D });
		Add(List);
		Add(FileName, Utf16("data/x.dds"));
		Add(ArchiveFileIndex, U32(3));
		Add(Position, U64(792));
		Add(CompressedSize, U64(100));
		Add(UncompressedSize, U64(100));
		Add(ModificationTime, U64(1600000000));
		Add(End); // closes the List (record finalised)
		Add(End); // closes FileMap
		Add(ArchiveFiles);
		Add(List);
		Add(StringId, Utf16("maindata/x.rda"));
		Add(End);
		Add(End); // closes ArchiveFiles
		Add(End); // closes ArchiveMap
		Add(End); // root end

		using MemoryStream stream = new();
		foreach ((ushort id, byte[] payload) in chunks)
		{
			WriteChunk(stream, id, payload);
		}

		long tagsOffset = stream.Position;
		WriteDictionary(stream, new (ushort, string)[]
		{
			(ArchiveMap, "ArchiveMap"), (FileMap, "FileMap"), (FileTree, "FileTree"),
			(PathMap, "PathMap"), (ArchiveFiles, "ArchiveFiles"), (ResidentBuffers, "ResidentBuffers"),
		});
		long attributesOffset = stream.Position;
		WriteDictionary(stream, new (ushort, string)[]
		{
			(FileName, "FileName"), (ArchiveFileIndex, "ArchiveFileIndex"), (Position, "Position"),
			(CompressedSize, "CompressedSize"), (UncompressedSize, "UncompressedSize"),
			(ModificationTime, "ModificationTime"), (Flags, "Flags"), (LastArchiveFile, "LastArchiveFile"),
		});

		byte[] footer = new byte[24];
		BinaryPrimitives.WriteUInt32LittleEndian(footer.AsSpan(4), (uint)chunks.Count);
		BinaryPrimitives.WriteUInt32LittleEndian(footer.AsSpan(8), (uint)tagsOffset);
		BinaryPrimitives.WriteUInt32LittleEndian(footer.AsSpan(12), (uint)attributesOffset);
		BinaryPrimitives.WriteUInt32LittleEndian(footer.AsSpan(16), 8);
		BinaryPrimitives.WriteUInt32LittleEndian(footer.AsSpan(20), 0xFFFFFFFD);
		stream.Write(footer);
		return stream.ToArray();
	}

	private static void WriteChunk(Stream stream, ushort id, byte[] payload)
	{
		byte[] header = new byte[8];
		BinaryPrimitives.WriteInt32LittleEndian(header, payload.Length);
		BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(4), id);
		stream.Write(header);
		stream.Write(payload);
		int pad = (8 - (payload.Length & 7)) & 7;
		stream.Write(new byte[pad]);
	}

	private static void WriteDictionary(Stream stream, (ushort Id, string Name)[] entries)
	{
		byte[] count = new byte[4];
		BinaryPrimitives.WriteInt32LittleEndian(count, entries.Length);
		stream.Write(count);
		foreach ((ushort id, _) in entries)
		{
			byte[] idBytes = new byte[2];
			BinaryPrimitives.WriteUInt16LittleEndian(idBytes, id);
			stream.Write(idBytes);
		}
		foreach ((_, string name) in entries)
		{
			stream.Write(Encoding.ASCII.GetBytes(name));
			stream.WriteByte(0);
		}
		int pad = (int)((8 - (stream.Position & 7)) & 7);
		stream.Write(new byte[pad]);
	}

	private static byte[] U32(uint value)
	{
		byte[] bytes = new byte[4];
		BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
		return bytes;
	}

	private static byte[] U64(ulong value)
	{
		byte[] bytes = new byte[8];
		BinaryPrimitives.WriteUInt64LittleEndian(bytes, value);
		return bytes;
	}

	private static byte[] Utf16(string text)
	{
		byte[] bytes = Encoding.Unicode.GetBytes(text);
		byte[] padded = new byte[(bytes.Length + 1) & ~1];
		bytes.CopyTo(padded, 0);
		return padded;
	}

	private static string Write(byte[] document)
	{
		string folder = Path.Combine(Path.GetTempPath(), "islandeditor-tests", Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(folder);
		// The index resolves each ArchiveFiles entry against the install folder, and RdaArchiveStamp
		// reads the file's length, so the archive must exist on disk.
		File.WriteAllBytes(Path.Combine(folder, "x.rda"), new byte[16]);
		string path = Path.Combine(folder, "file.db");
		File.WriteAllBytes(path, document);
		return path;
	}
}
