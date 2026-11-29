using System.Buffers.Binary;
using System.Text;

namespace IslandEditor.Viewer;

/// <summary>
/// The <c>.rdm</c> file layout: header/root/meta field offsets and the pointer-linked block
/// primitives (docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md §4). Every offset below is the one <see cref="Read"/> used before
/// the split; the evidence is the comment at its use site.
/// </summary>
public sealed partial class RdmMesh
{
	/// <summary>The preamble every file must hold before the root triple at 0x10..0x1B.</summary>
	private const int PreambleBytes = 0x20;
	/// <summary>Byte 3 is the version; the engine byte-swaps when it is not 1 (0x144287560:5539).</summary>
	private const int VersionByte = 3;
	private const byte LittleEndianVersion = 1;

	private const int HeaderRootOffset = 0x10;
	private const int HeaderRootCount = 0x14;
	private const int HeaderRootStride = 0x18;

	// The four header invariants the engine's reader enforces before it copies the root record
	// (0x144287560, ENGINE-STREAMING.md §4.5 and §7):
	//   +0x04 header size == 0x14   (uStack_f8._4_4_ != 0x14 -> return 0)
	//   +0x08            == 0       ((int)uStack_f0 != 0      -> return 0)
	//   +0x0C            == 4       (uStack_f0._4_4_ != 4     -> return 0)
	//   first payload    >= 9       (uStack_e8 < 9            -> return 0)
	private const int HeaderSizeOffset = 0x04;
	private const uint HeaderSizeValue = 0x14;
	private const int HeaderReservedOffset = 0x08;
	private const int HeaderField4Offset = 0x0C;
	private const uint HeaderField4Value = 4;
	private const int HeaderFirstPayloadMin = 9;

	// Root record (docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md §4.2): exportInfo@+0x00, meta@+0x04, blobToMat@+0x08,
	// skin@+0x0C, metaAnim@+0x10.
	private const int RootMinStride = 0x14;
	private const int RootMeta = 0x04;
	private const int RootBlobToMat = 0x08;
	private const int RootSkin = 0x0C;
	private const int RootMetaAnim = 0x10;

	// Meta record: name, format, index format, vertices, indices, meshInfo, skeletonIndex, bounds.
	// The bounds end at +0x33, so a record smaller than 0x34 cannot hold the fields ReadRecord reads
	// (F9, ANNO1800-04 §7.4): 0x2C passed the old check and read into the next record. Shipped
	// metaStride is 92.
	private const int MetaMinStride = 0x34;
	private const int MetaModelName = 0x00;
	private const int MetaFormat = 0x04;
	private const int MetaIndexFormat = 0x08;
	private const int MetaVertices = 0x0C;
	private const int MetaIndices = 0x10;
	private const int MetaMeshInfo = 0x14;
	private const int MetaSkeletonIndex = 0x18;
	private const int MetaBoundsMin = 0x1C;
	private const int MetaBoundsMax = 0x28;

	/// <summary>A block's count and stride sit 8 and 4 bytes before the payload offset (§4).</summary>
	private const int BlockHeaderBytes = 8;

	private static (int Count, int Stride) Block(byte[] data, int payload)
	{
		if (payload < BlockHeaderBytes || payload > data.Length - BlockHeaderBytes)
		{
			return (0, 0);
		}
		return ((int)U32(data, payload - 8), (int)U32(data, payload - 4));
	}

	private static bool Fits(byte[] data, int offset, int length)
	{
		return offset >= 0 && length >= 0 && offset <= data.Length - length;
	}

	private static string ReadString(byte[] data, int payload, out bool resolved)
	{
		resolved = false;
		(int count, int stride) = Block(data, payload);
		// The model-name field points at a one-record block whose first word is the string payload
		// (docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md §4.3). Follow that hop before reading the character block.
		if (count == 1 && stride != 1 && Fits(data, payload, 4))
		{
			int inner = (int)U32(data, payload);
			(int innerCount, int innerStride) = Block(data, inner);
			if (innerCount > 0 && innerStride == 1 && Fits(data, inner, innerCount))
			{
				resolved = true;
				return Encoding.ASCII.GetString(data, inner, innerCount);
			}
		}
		if (count <= 0 || stride != 1 || !Fits(data, payload, count))
		{
			return "";
		}
		resolved = true;
		return Encoding.ASCII.GetString(data, payload, count);
	}

	private static uint U32(byte[] data, int at)
	{
		return BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(at));
	}

	private static ushort U16(byte[] data, int at)
	{
		return BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(at));
	}

	private static float F32(byte[] data, int at)
	{
		return BinaryPrimitives.ReadSingleLittleEndian(data.AsSpan(at));
	}
}
