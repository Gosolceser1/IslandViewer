using System.Buffers.Binary;
using System.IO.Compression;
using IslandEditor.Core.Data;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>
/// One island page as it sits in the index: where it came from, how many bytes were stored and
/// how many bytes the FileDB document is. Nothing is decoded until <c>Read</c> is called, and
/// every byte goes through the <see cref="RdaFileSystemReader"/> the caller already opened.
/// </summary>
public sealed record IslandPageHeader(
	string Path,
	GameIslandPageKind Kind,
	int Level,
	int X,
	int Y,
	int StoredSize,
	int DocumentSize,
	string Magic,
	string HeaderHex,
	string ZlibHeader);

/// <summary>A decoded height page: the <c>_CTT</c> header plus the FileDB document it carries.</summary>
public sealed record HeightPage(IslandPageHeader Header, byte[] Document, FileDbPageInfo Info);

/// <summary>
/// Buffer sizes read from the chunk-mesh attributes, without interpreting the geometry.
/// <para><see cref="Chunks"/> counts the cluster nodes (<c>Meshes/map/&lt;child&gt;</c>), not the
/// attributes; <see cref="VertexCount"/> is <see cref="VertexBytes"/> / 16 and
/// <see cref="IndexCount"/> is <see cref="IndexBytes"/> / 2 — see
/// <see cref="MeshPageReader.Measure"/> for the two instructions that fix those widths.</para>
/// </summary>
public sealed record MeshBuffers(int Chunks, long VertexBytes, long VertexCount, long IndexBytes, long IndexCount);

/// <summary>A decoded chunk mesh: the FileDB document plus the buffer sizes its attributes declare.</summary>
public sealed record MeshPage(IslandPageHeader Header, byte[] Document, FileDbPageInfo Info, MeshBuffers Buffers);

/// <summary>What the FileDB header of a page document says, and how many root tags it has.</summary>
public sealed record FileDbPageInfo(int Version, int TopLevelTags, int TagNames, int AttributeNames, int DocumentBytes);

/// <summary>
/// Decodes an island height page (<c>.ctt</c>). The stored layout is:
/// <code>
///   offset 0  4  "_CTT"                       (5F 43 54 54)
///   offset 4  4  uint32 LE uncompressed size
///   offset 8  …  zlib stream (RFC 1950, deflate level 1 → 78 01)
/// </code>
/// The zlib payload is a FileDB document; its length must equal the size at offset 4.
/// </summary>
public sealed class HeightPageReader(RdaFileSystem index, RdaFileSystemReader reader, GameFileDbFormat format)
{
	public const int HeaderSize = 8;

	/// <summary>ASCII magic of a compressed height page: <c>_CTT</c>.</summary>
	public static ReadOnlySpan<byte> Magic => "_CTT"u8;

	/// <summary>Reads and decodes one page; the index is only touched for this page.</summary>
	public HeightPage Read(GameIslandPage page)
	{
		return Decode(page, GameIsland.ReadPage(index, reader, page), format);
	}

	public static HeightPage Decode(GameIslandPage page, byte[] stored, GameFileDbFormat format)
	{
		byte[] document = IslandPageBytes.DecompressCtt(page.Path, stored, out string zlib);
		IslandPageHeader header = new(
			page.Path,
			page.Kind,
			page.Level,
			page.X,
			page.Y,
			stored.Length,
			document.Length,
			"_CTT",
			IslandPageBytes.Hex(stored.AsSpan(0, Math.Min(HeaderSize, stored.Length))),
			zlib);
		return new HeightPage(header, document, IslandPageInfo.Describe(document, format, page.Path));
	}
}

/// <summary>
/// Decodes an island chunk mesh (<c>.tmc</c>). A mesh page is a plain FileDB document; the
/// reader also accepts a <c>_CTT</c> wrapper so a compressed mesh cannot be misread as a
/// document.
///
/// <para><b>What the engine does.</b> The shipped page is
/// <c>&lt;Meshes width=4 height=4&gt; / &lt;map&gt; / &lt;child&gt;{Indices, Vertices,
/// UsedMaterialBits, &lt;GroundObjects&gt;}</c>; one <c>&lt;child&gt;</c> per terrain cluster.
/// The per-cluster reader is <c>0x141ddecd0</c> (<c>CTerrainMeshPage::Deserialize</c>), the
/// cluster-grid walker is <c>0x141e238b0</c>, the single-cluster variant is
/// <c>0x141e280e0</c>. None of them interprets a vertex or an index — the buffers are copied
/// verbatim into the engine's cluster record, so the widths below are the whole field table the
/// reader is allowed to have.</para>
///
/// <para>No <c>_CTT</c> wrapper exists on a shipped <c>.tmc</c>: the file starts at offset 0 with
/// the FileDB header (<c>meshes/2/0x0.tmc</c> begins <c>02 00</c> = FileDB version 2). The
/// <c>_CTT</c> acceptance below is a viewer affordance, not engine behaviour.</para>
/// </summary>
public sealed class MeshPageReader(RdaFileSystem index, RdaFileSystemReader reader, GameFileDbFormat format)
{
	/// <summary>Reads and decodes one page; the index is only touched for this page.</summary>
	public MeshPage Read(GameIslandPage page)
	{
		return Decode(page, GameIsland.ReadPage(index, reader, page), format);
	}

	public static MeshPage Decode(GameIslandPage page, byte[] stored, GameFileDbFormat format)
	{
		bool wrapped = stored.Length >= HeightPageReader.HeaderSize && stored.AsSpan(0, 4).SequenceEqual(HeightPageReader.Magic);
		string zlib = "";
		byte[] document = wrapped
			? IslandPageBytes.DecompressCtt(page.Path, stored, out zlib)
			: stored;
		IslandPageHeader header = new(
			page.Path,
			page.Kind,
			page.Level,
			page.X,
			page.Y,
			stored.Length,
			document.Length,
			wrapped ? "_CTT" : "none",
			IslandPageBytes.Hex(stored.AsSpan(0, Math.Min(HeightPageReader.HeaderSize, stored.Length))),
			zlib);
		FileDbDocument parsed = FileDbDocument.Read(document, format, page.Path);
		return new MeshPage(header, document, IslandPageInfo.Describe(parsed, document), Measure(parsed));
	}

	/// <summary>
	/// Sums the declared buffer attributes and counts the cluster nodes.
	///
	/// <para><b>Vertex width 16.</b> <c>141ddf2dd  TEST AL,0xf</c> — a <c>Vertices</c> attribute
	/// whose byte length is not a multiple of 16 is dropped (the vector is left empty), and
	/// <c>141ddf2e3  SHR RDX,0x4</c> — the element count is <c>bytes / 16</c>. Both inside
	/// <c>0x141ddecd0</c>'s read path (<c>141ddf2db..141ddf2fb</c>, followed by the memcpy
	/// <c>1443d82b0</c> of the whole attribute). The serialiser agrees:
	/// <c>141ddf336  AND R8D,0xfffffff0</c>.</para>
	///
	/// <para><b>Index width 2.</b> <c>0x141cf8770</c> is the read helper the deserialiser calls for
	/// <c>Indices</c> (at <c>141ddecd0</c>, the <c>param_2+0x40 != 0</c> branch): it rejects an
	/// attribute whose size is odd (<c>(*puVar3 &amp; 1) == 0</c>) and resizes the destination to
	/// <c>*puVar3 &gt;&gt; 1</c> elements. The serialiser writes
	/// <c>(end - begin &gt;&gt; 1) * 2</c> bytes (<c>141ddf167  SAR RAX,0x1</c> /
	/// <c>141ddf16a  LEA R8D,[RAX+RAX*1]</c>).</para>
	///
	/// <para><b>Cluster count.</b> The engine walks the cluster array it already sized and consumes
	/// one child tag per cluster (<c>0x141e238b0</c>: <c>lVar3 = uStack_138 * 0x60 + lVar3</c>,
	/// <c>(param_3[1] - lVar3) / 0x60</c> records, one <c>FileDb_WriteEnd</c> each). It does not
	/// filter by child name, so this counts the cluster nodes rather than the
	/// <c>UsedMaterialBits</c> attributes — that attribute is optional: the engine writes it only
	/// when the value is not its <c>0xffffffff</c> "absent" sentinel
	/// (<c>1400997c0</c>, <c>if (param_4 != *param_3)</c>).</para>
	///
	/// <para>Shipped pages agree with all of it: <c>meshes/2/0x0.tmc</c> declares
	/// <c>Meshes.width = 32</c>, <c>Meshes.height = 32</c> and carries exactly 1,024
	/// <c>Meshes/map/None</c> nodes.</para>
	/// </summary>
	public static MeshBuffers Measure(FileDbDocument document)
	{
		int chunks = 0;
		foreach (FileDbNode node in document.Nodes())
		{
			if (string.Equals(node.Path, "Meshes/map/None", StringComparison.Ordinal))
			{
				chunks++;
			}
		}
		FileDbAttribute[] vertices = document.Attributes("Meshes/map/None/Vertices").ToArray();
		FileDbAttribute[] indices = document.Attributes("Meshes/map/None/Indices").ToArray();
		long vertexBytes = vertices.Sum(attribute => (long)attribute.Content.Length);
		long indexBytes = indices.Sum(attribute => (long)attribute.Content.Length);
		if ((vertexBytes & (NuggetVertexCodec.Stride - 1)) != 0)
		{
			throw new InvalidDataException($"chunk mesh: vertex buffers total {vertexBytes:N0} B, which is not a multiple of the engine's {NuggetVertexCodec.Stride}-byte vertex stride (0x141ddf2dd)");
		}
		if ((indexBytes & 1) != 0)
		{
			throw new InvalidDataException($"chunk mesh: index buffers total {indexBytes:N0} B, which is not a multiple of the engine's 2-byte index width (0x141cf8770)");
		}
		return new MeshBuffers(chunks, vertexBytes, vertexBytes / NuggetVertexCodec.Stride, indexBytes, indexBytes / 2);
	}
}

/// <summary>Reads the FileDB header of a page document and counts its root tags.</summary>
public static class IslandPageInfo
{
	public static FileDbPageInfo Describe(byte[] document, GameFileDbFormat format, string source)
	{
		return Describe(FileDbDocument.Read(document, format, source), document);
	}

	public static FileDbPageInfo Describe(FileDbDocument document, byte[] bytes)
	{
		return new FileDbPageInfo(
			document.Version,
			TopLevelTags(bytes, document.Version),
			document.Layout.Tags.Count,
			document.Layout.Attributes.Count,
			bytes.Length);
	}

	/// <summary>
	/// Walks the node stream the way the FileDB parser does and counts the tags that sit at
	/// level 0. Version 1 nodes are <c>u16 id</c> (attributes add a 7-bit length); versions 2 and
	/// 3 are <c>int32 size + int32 id</c> with 8-byte attribute blocks. The walk stops on the
	/// root terminator, so the tag dictionary after it is never read.
	/// </summary>
	public static int TopLevelTags(byte[] document, int version)
	{
		int position = 0;
		int level = 0;
		int roots = 0;
		while (level >= 0)
		{
			if (version == 1)
			{
				Require(document, position, 2, version);
				int id = BinaryPrimitives.ReadUInt16LittleEndian(document.AsSpan(position));
				position += 2;
				if (id == 0)
				{
					level--;
					continue;
				}
				if (id >= 0x8000)
				{
					position = SkipAttributeV1(document, position, version);
					continue;
				}
				if (level == 0)
				{
					roots++;
				}
				level++;
			}
			else
			{
				Require(document, position, 8, version);
				int size = BinaryPrimitives.ReadInt32LittleEndian(document.AsSpan(position));
				int id = BinaryPrimitives.ReadInt32LittleEndian(document.AsSpan(position + 4)) & 0xFFFF;
				position += 8;
				if (id == 0)
				{
					level--;
					continue;
				}
				if (id >= 0x8000)
				{
					if (size < 0)
					{
						throw new InvalidDataException($"FileDB v{version}: negative attribute size {size} at offset {position - 8}");
					}
					long block = ((long)size + 7) / 8 * 8;
					if (position + block > document.Length)
					{
						throw new InvalidDataException($"FileDB v{version}: attribute at offset {position - 8} declares {size:N0} bytes past the end of the {document.Length:N0}-byte document");
					}
					position += (int)block;
					continue;
				}
				if (level == 0)
				{
					roots++;
				}
				level++;
			}
		}
		return roots;
	}

	private static int SkipAttributeV1(byte[] document, int position, int version)
	{
		int size = 0;
		int shift = 0;
		while (true)
		{
			Require(document, position, 1, version);
			byte value = document[position++];
			size |= (value & 0x7F) << shift;
			if ((value & 0x80) == 0)
			{
				break;
			}
			shift += 7;
			if (shift > 28)
			{
				throw new InvalidDataException($"FileDB v{version}: attribute length at offset {position} does not end");
			}
		}
		if (size < 0 || (long)position + size > document.Length)
		{
			throw new InvalidDataException($"FileDB v{version}: attribute at offset {position} declares {size:N0} bytes past the end of the {document.Length:N0}-byte document");
		}
		return position + size;
	}

	private static void Require(byte[] document, int position, int count, int version)
	{
		if (position + count > document.Length)
		{
			throw new InvalidDataException($"FileDB v{version}: node stream ends at offset {position:N0} before the root terminator ({document.Length:N0} bytes)");
		}
	}
}

internal static class IslandPageBytes
{
	public static string Hex(ReadOnlySpan<byte> bytes)
	{
		return string.Join(' ', bytes.ToArray().Select(value => value.ToString("X2")));
	}

	public static byte[] DecompressCtt(string source, byte[] stored, out string zlib)
	{
		if (stored.Length < HeightPageReader.HeaderSize)
		{
			throw new InvalidDataException($"{source}: {stored.Length:N0} B is shorter than the {HeightPageReader.HeaderSize}-byte _CTT header ({Hex(stored)})");
		}
		if (!stored.AsSpan(0, 4).SequenceEqual(HeightPageReader.Magic))
		{
			throw new InvalidDataException($"{source}: magic {Hex(stored.AsSpan(0, HeightPageReader.HeaderSize))} is not _CTT (5F 43 54 54)");
		}
		uint declared = BinaryPrimitives.ReadUInt32LittleEndian(stored.AsSpan(4, 4));
		zlib = stored.Length >= HeightPageReader.HeaderSize + 2
			? Hex(stored.AsSpan(HeightPageReader.HeaderSize, 2))
			: "NOT FOUND";
		using MemoryStream input = new(stored, HeightPageReader.HeaderSize, stored.Length - HeightPageReader.HeaderSize, writable: false);
		using ZLibStream stream = new(input, CompressionMode.Decompress);
		using MemoryStream output = new();
		stream.CopyTo(output);
		byte[] document = output.ToArray();
		if (declared != (uint)document.Length)
		{
			throw new InvalidDataException($"{source}: header declares {declared:N0} uncompressed bytes, zlib produced {document.Length:N0}");
		}
		return document;
	}
}
