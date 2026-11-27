using System.Text;

namespace IslandEditor.Viewer;

/// <summary>
/// Vertex-format descriptors: the 16-byte (semantic, storage, interpretation, count) records the
/// file declares its vertex layout with, and the shipped format name (<c>P4h_N4b_...</c>) built from them.
/// </summary>
public sealed partial class RdmMesh
{
	internal const uint StorageU16 = 3;
	internal const uint StorageU32 = 5;
	internal const uint StorageF16 = 6;
	internal const uint StorageF32 = 7;

	private const uint SemanticPosition = 0;
	private const uint SemanticNormal = 1;
	private const uint SemanticTangent = 2;
	private const uint SemanticBitangent = 3;
	private const uint SemanticUv = 4;
	/// <summary>C, the vertex colour semantic (docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md §4.4). The first C is COLOR(0), the Plant attributes (prop_plant.fx:351).</summary>
	private const uint SemanticColor = 5;
	/// <summary>W, bone weights (docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md §4.4).</summary>
	private const uint SemanticBoneWeights = 6;
	/// <summary>I, bone indices (docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md §4.4; one per vertex on fishing_boat_lod0.rdm).</summary>
	private const uint SemanticBoneIndices = 7;

	/// <summary>One descriptor record: four u32 words at +0/+4/+8/+12.</summary>
	private const int DescriptorBytes = 16;

	private readonly record struct Descriptor(uint Semantic, uint Storage, uint Interpretation, int Count);

	private static List<Descriptor> ReadDescriptors(byte[] data, int formatPayload, out string error, out string kind)
	{
		error = "";
		kind = "bad-descriptor-container";
		List<Descriptor> result = new();
		if (formatPayload <= 0 || !Fits(data, formatPayload, 4))
		{
			error = "missing format identifiers";
			kind = "missing-format-identifiers";
			return result;
		}
		int container = (int)U32(data, formatPayload);
		(int count, int stride) = Block(data, container);
		if (count <= 0 || stride < DescriptorBytes || !Fits(data, container, count * stride))
		{
			// Fall back: the payload may itself be the container.
			container = formatPayload;
			(count, stride) = Block(data, container);
		}
		if (count <= 0 || stride < DescriptorBytes || !Fits(data, container, count * stride))
		{
			error = $"bad vertex descriptor container (offset {container}, count {count}, stride {stride})";
			return result;
		}
		for (int i = 0; i < count; i++)
		{
			int at = container + i * stride;
			result.Add(new Descriptor(
				U32(data, at),
				U32(data, at + 4),
				U32(data, at + 8),
				(int)U32(data, at + 12)));
		}
		return result;
	}

	private static int DeclaredStride(List<Descriptor> descriptors)
	{
		int declaredStride = 0;
		foreach (Descriptor descriptor in descriptors)
		{
			declaredStride += ComponentBytes(descriptor.Storage) * descriptor.Count;
		}
		return declaredStride;
	}

	private static string FormatName(List<Descriptor> descriptors)
	{
		StringBuilder builder = new();
		foreach (Descriptor descriptor in descriptors)
		{
			if (builder.Length > 0)
			{
				builder.Append('_');
			}
			builder.Append(SemanticName(descriptor.Semantic));
			// The shipped name counts byte components: a packed u32 (storage 5) with word count 1
			// is N4b, not N1b. The byte offset is already correct (ComponentBytes(5) == 4).
			builder.Append(descriptor.Storage == StorageU32 ? descriptor.Count * 4 : descriptor.Count);
			builder.Append(StorageCode(descriptor.Storage));
		}
		return builder.ToString();
	}

	internal static string SemanticName(uint semantic)
	{
		return semantic switch
		{
			SemanticPosition => "P",
			SemanticNormal => "N",
			SemanticTangent => "G",
			SemanticBitangent => "B",
			SemanticUv => "T",
			SemanticColor => "C",
			SemanticBoneWeights => "W",
			SemanticBoneIndices => "I",
			_ => "?",
		};
	}

	internal static string StorageCode(uint storage)
	{
		return storage switch
		{
			StorageU16 => "h",
			StorageU32 => "b",
			StorageF16 => "h",
			StorageF32 => "f",
			_ => "?",
		};
	}

	/// <summary>
	/// Empty when every descriptor's storage id has a per-component decode, otherwise the message
	/// naming the first one that does not. The engine's size table covers ids 0..9; the decoder in
	/// <c>RdmMesh.Attributes.cs</c> implements 3 (u16), 5 (u32), 6 (f16) and 7 (f32). A mesh that uses
	/// another id must fail by name rather than decode to zeros.
	/// </summary>
	private static string UndecodableStorage(List<Descriptor> descriptors)
	{
		foreach (Descriptor descriptor in descriptors)
		{
			if (descriptor.Storage is StorageU16 or StorageU32 or StorageF16 or StorageF32)
			{
				continue;
			}
			return $"vertex descriptor {SemanticName(descriptor.Semantic)}{descriptor.Count} uses storage id {descriptor.Storage} "
				+ $"({ComponentBytes(descriptor.Storage)} B/component, engine size table DAT_1454DAF50); the viewer decodes only "
				+ $"ids {StorageU16} (u16), {StorageU32} (u32), {StorageF16} (f16), {StorageF32} (f32), so this mesh's components would be zeros";
		}
		return "";
	}

	internal static int ComponentBytes(uint storage)
	{
		// The engine's own table: DAT_1454DAF50 = [1,1,2,2,4,4,2,4,8,4] for storage ids 0..9
		// (ENGINE-STREAMING.md §4.5, READER-AUDIT.md:63, hex dump of 0x1454daf50). Ids 3/5/6/7 give
		// 2/4/2/4, which is what the viewer decoded before this table replaced its four-case switch;
		// the other six (0,1,2,4,8,9) are what made a mesh using them unreadable.
		return storage < StorageBytes.Length ? StorageBytes[storage] : 0;
	}

	private static readonly int[] StorageBytes = [1, 1, 2, 2, 4, 4, 2, 4, 8, 4];
}
