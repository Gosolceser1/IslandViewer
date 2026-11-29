using System.Numerics;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// Reads a shipped <c>.rdm</c> prop mesh. The format is a pointer-linked block file
/// (docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md §4): every 32-bit field is a file offset to a payload, and that payload's
/// <c>count</c>/<c>stride</c> sit 8 bytes before the offset it points at.
///
/// <para>
/// No vertex stride is hard-coded. The layout is read from the file's own format descriptors
/// (semantic / storage / interpretation / component count), so the 24-byte and 32-byte prop
/// formats — and any other descriptor list — decode through the same path.
/// </para>
///
/// <para>
/// Only what a prop draw needs is emitted: position (f32×3), normal (f32×3), uv (f32×2), and the
/// tangent/bitangent pair (f32×3 each) the model shader needs for its normal map. The two
/// extra <c>C4b</c> channels on <c>Plant</c> meshes are carried in the descriptor list but their
/// meaning is UNKNOWN (§9), so they are not exposed.
/// </para>
///
/// <para>
/// The type is split by responsibility: this file holds the public shape and the <see cref="Read"/>
/// entry; <c>RdmMesh.Layout.cs</c> the file offsets and block primitives; <c>RdmMesh.Descriptors.cs</c>
/// the vertex-format descriptors; <c>RdmMesh.Attributes.cs</c> the per-vertex unpacking;
/// <c>RdmMesh.Instances.cs</c> the index buffer and <c>meshInfo</c> records; <c>RdmMesh.Reporting.cs</c>
/// the skip/omission accounting.
/// </para>
/// </summary>
public sealed partial class RdmMesh
{
	public required string Format { get; init; }
	public required string ModelName { get; init; }
	public required Vector3 BoundsMin { get; init; }
	public required Vector3 BoundsMax { get; init; }
	public required RdmVertex[] Vertices { get; init; }

	/// <summary>The vertex block as shipped, for binding the game's own shaders; <see cref="RawStride"/> bytes per vertex.</summary>
	public byte[]? RawVertices { get; init; }

	public int RawStride { get; init; }
	/// <summary>
	/// Triangle indices, stored 32-bit regardless of the shipped index width. The file's index format
	/// payload names the element type: <c>3</c> = u16, <c>5</c> = u32. Both are decoded without
	/// truncation; the upload picks R16_UINT when every index fits, R32_UINT otherwise, so a u32-index
	/// mesh whose vertex count exceeds 65 535 (monuments, hangars, detail decals) draws whole instead
	/// of being rejected or wrapped.
	/// </summary>
	public required uint[] Indices { get; init; }

	/// <summary>
	/// The vertex block declares a <c>T</c> (UV) semantic. The position-only format
	/// <c>P4h</c> does not: every vertex then decodes to UV (0,0), so the surface would sample one
	/// texel. The shipped position-only meshes are the water/terrain cutout volumes
	/// (<c>quay_system_02_element_02_cutout_lod0.rdm</c>, <c>terrain_cutout_sphere</c>), whose material
	/// declares no texture at all.
	/// </summary>
	public required bool HasUv { get; init; }

	/// <summary>
	/// <c>meta+0x18</c> skeletonIndex: <c>-1</c> when the record carries no skeleton, <c>0</c> when it
	/// does (19,122 / 2,328 shipped records; ANNO1800-04 §4.2, <c>chunk-18.c:138094</c>). Stored rather
	/// than dropped; the skin block is still decoded as bind pose only.
	/// </summary>
	public int SkeletonIndex { get; init; }

	/// <summary>
	/// <c>root+0x0C</c> skin block header: record count and stride (<c>Block</c> reads the two dwords
	/// before the payload). Zero on an unskinned mesh; the skin records themselves are not evaluated.
	/// </summary>
	public int SkinRecordCount { get; init; }

	/// <summary>The skin block's record stride in bytes; 0 when <see cref="SkinRecordCount"/> is 0.</summary>
	public int SkinRecordStride { get; init; }

	/// <summary>
	/// <c>root+0x08</c> blobToMat block count: the material slot count the mesh instances index
	/// (<c>FUN_144283ab0</c>/<c>FUN_144288f40</c>, F5). Zero when the root does not carry the block.
	/// </summary>
	public int MaterialSlotCount { get; init; }

	/// <summary>
	/// The material index of the <b>first</b> mesh instance (<c>meshInfo+0x08</c>). The engine
	/// copies three dwords per <c>0xC</c> element into <c>meta+0x60</c> and
	/// <c>rd3d::CLowPolyData::Add</c> @ <c>0x141cd9050</c> reads that vector, so the index is part
	/// of the file (docs/anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md §1.1, <c>FUN_144286700:5037-5055</c>). Stored rather than
	/// dropped; whether a caller binds it is the caller's decision. Callers that need the material
	/// of every instance read <see cref="Instances"/> instead.
	/// </summary>
	public required int MaterialIndex { get; init; }

	/// <summary>
	/// One record per shipped <c>meshInfo</c> instance (stride 28: <c>startIndexLocation@+0x00</c>,
	/// <c>indexCount@+0x04</c>, <c>material@+0x08</c>, docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md §4.5). Shipped files with
	/// 2+ instances reference different materials per instance — byte-verified on
	/// <c>fishing_boat_lod0.rdm</c> (instance 0 = start 0, count 1467, material 0; instance 1 =
	/// start 1467, count 3741, material 1) and on all nine 2-instance meshes of
	/// <c>moderate_3rdparty06_01</c> — so a caller that binds one material to the merged buffer
	/// draws part of the mesh with the wrong material.
	///
	/// <para>
	/// <see cref="RdmMeshInstance.StartIndex"/> is relative to the returned <see cref="Indices"/>
	/// (the merged buffer): the instances are concatenated in file order, so each record names the
	/// slice of <see cref="Indices"/> that instance occupies and the material index it binds. When
	/// the <c>meshInfo</c> block is absent or unusable, a single record covers the whole index
	/// buffer with material index 0 (reported as a <c>RenderOmission</c> by <see cref="Read"/>).
	/// </para>
	/// </summary>
	public required IReadOnlyList<RdmMeshInstance> Instances { get; init; }

	/// <summary>
	/// Records in the <c>meta</c> block. The engine allocates one mesh per record and reads each; this
	/// reader decodes every record whose vertex format matches record 0 and merges them into this mesh
	/// (a record with another format is printed as a RenderOmission and not drawn).
	/// Measured over the shipped population: 415 files carry 2..261 records (3,911 sub-meshes), 120 of
	/// them are named by a shipped <c>.cfg</c>/<c>.prp</c> (1,139 meshes) — e.g. <c>harbor_14_lod0.rdm</c>
	/// has 4 (small/big/medium tank + harbour), <c>mining_07_slot_01_lod0.rdm</c> has 258.
	/// <c>docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md</c> §3. Reported by the loader; not a silent drop.
	/// </summary>
	public int DeclaredSubMeshes { get; init; } = 1;

	/// <summary>One <c>meshInfo</c> instance: its slice of <see cref="Indices"/> and its material index.</summary>
	public readonly record struct RdmMeshInstance(int StartIndex, int IndexCount, int MaterialIndex);

	/// <summary>An empty mesh for a prop that failed to resolve; never drawn.</summary>
	public static RdmMesh Empty { get; } = new()
	{
		Format = "",
		ModelName = "",
		BoundsMin = Vector3.Zero,
		BoundsMax = Vector3.Zero,
		Vertices = [],
		Indices = [],
		MaterialIndex = 0,
		Instances = [],
		HasUv = false,
	};

	/// <summary>
	/// One decoded vertex. Normal is already unpacked to a unit vector.
	///
	/// <para>
	/// <see cref="Tangent"/>/<see cref="Bitangent"/> are the <c>G4b</c>/<c>B4b</c> semantics (2 G
	/// tangent, 3 B bitangent, docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md §4.4, byte-checked on
	/// <c>tree_moderate_var05_02_lod0.rdm</c>). Both are zero when the format does not carry them.
	/// </para>
	/// </summary>
	public readonly record struct RdmVertex(Vector3 Position, Vector3 Normal, Vector2 Uv, Vector3 Tangent, Vector3 Bitangent, Vector4 Color0 = default, bool HasColor0 = false, Vector2 Uv1 = default, bool HasUv1 = false, byte PackedFlags = 0, Vector4 Color1 = default, bool HasColor1 = false);

	public static RdmMesh? Read(byte[] data, string path, out string error)
	{
		error = "";
		RecordAttempt(path);
		if (data.Length < PreambleBytes)
		{
			return Reject(path, "short-file", $"file shorter than the RDM preamble ({data.Length} bytes)", out error);
		}
		if (data[0] != (byte)'R' || data[1] != (byte)'D' || data[2] != (byte)'M')
		{
			return Reject(path, "missing-signature", "missing RDM signature", out error);
		}
		// Byte 3 is the version. The engine reads every header field through a swap guarded by
		// `if (uStack_f8._3_1_ != '\x01') uVar9 = bswap(uVar9)` @ 0x144287560:5539, and the same
		// guard precedes every count/stride read (:5573-5575, :5598-5600). Only the little-endian
		// version is implemented here; any other version must fail loudly rather than decode as
		// little-endian garbage.
		if (data[VersionByte] != LittleEndianVersion)
		{
			return Reject(path, "unsupported-version", $"RDM version {data[VersionByte]}: only version 1 (little-endian) is implemented; "
				+ "the engine byte-swaps every header field when the version byte is not 1 (0x144287560:5539)", out error);
		}

		int root = (int)U32(data, HeaderRootOffset);
		int rootCount = (int)U32(data, HeaderRootCount);
		int rootStride = (int)U32(data, HeaderRootStride);
		// Header invariants the engine's reader checks before it copies anything (0x144287560,
		// ENGINE-STREAMING.md §4.5 "Our reader should reject exactly these and no more"). A file that
		// fails one of them is not loadable by the game, so rejecting it here cannot drop a mesh the
		// engine renders.
		if (U32(data, HeaderSizeOffset) != HeaderSizeValue)
		{
			return Reject(path, "bad-header-size", $"RDM header size {U32(data, HeaderSizeOffset)} at +0x04: the engine requires 0x14 (0x144287560)", out error);
		}
		if (U32(data, HeaderReservedOffset) != 0)
		{
			return Reject(path, "bad-header-reserved", $"RDM header field at +0x08 is {U32(data, HeaderReservedOffset)}: the engine requires 0 (0x144287560)", out error);
		}
		if (U32(data, HeaderField4Offset) != HeaderField4Value)
		{
			return Reject(path, "bad-header-field4", $"RDM header field at +0x0C is {U32(data, HeaderField4Offset)}: the engine requires 4 (0x144287560; the field's meaning is UNKNOWN, ENGINE-STREAMING.md §4.6)", out error);
		}
		if (root < HeaderFirstPayloadMin)
		{
			return Reject(path, "bad-first-payload", $"RDM first payload offset {root} is below the engine's minimum {HeaderFirstPayloadMin} (0x144287560)", out error);
		}
		if (rootCount < 1 || rootStride < RootMinStride || !Fits(data, root, rootStride))
		{
			return Reject(path, "bad-root", $"bad root (offset {root}, count {rootCount}, stride {rootStride})", out error);
		}

		// The root record (docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md §4.2, byte-verified on the shipped meshes of
		// moderate_3rdparty06_01) carries: exportInfo@+0x00, meta@+0x04, blobToMat@+0x08,
		// skin@+0x0C (0 = no skeleton) and metaAnim@+0x10 (0 = not an animation). The shipped
		// data/graphics/.../anim/*.rdm files are animation clips, not meshes: all 24 of them in the
		// moderate_3rdparty06_01 package carry meta = 0 and metaAnim != 0 (e.g.
		// 3rd_party_06_kontor_01_idle01.rdm: root+0x04 = 0x0, root+0x10 = 0x132), so they hold no
		// vertex/index block at all. Classify them by those two fields before touching meta, so the
		// failure names what the file is instead of reporting a null block offset.
		int metaPayload = (int)U32(data, root + RootMeta);
		// root+0x08 blobToMat: its block count is the material slot count (F5, FUN_144283ab0/FUN_144288f40).
		int blobToMatPayload = (int)U32(data, root + RootBlobToMat);
		(int materialSlotCount, _) = blobToMatPayload != 0 ? Block(data, blobToMatPayload) : (0, 0);
		int skinPayload = (int)U32(data, root + RootSkin);
		// root+0x0C skin block header: count/stride 8/4 bytes before the payload (same Block rule).
		(int skinCount, int skinStride) = skinPayload != 0 ? Block(data, skinPayload) : (0, 0);
		int metaAnimPayload = (int)U32(data, root + RootMetaAnim);
		if (metaPayload == 0 && metaAnimPayload != 0)
		{
			(int animCount, int animStride) = Block(data, metaAnimPayload);
			return Reject(path, "animation-clip", $"animation clip, not a mesh: root+0x04 meta payload is 0 (null) and root+0x10 metaAnim payload is 0x{metaAnimPayload:X} (block count {animCount}, stride {animStride}); the file carries keyframe data and no vertex/index block (docs/anno1800/island/PROP-MODELS.md §4.2), and skeletal animation playback is not implemented", out error);
		}
		if (metaPayload == 0)
		{
			return Reject(path, "no-meta-payload", $"root+0x04 meta payload is 0 (null) and root+0x10 metaAnim payload is 0x{metaAnimPayload:X}: the file declares no mesh metadata block", out error);
		}

		int meta = metaPayload;
		(int metaCount, int metaStride) = Block(data, meta);
		if (metaCount < 1 || metaStride < MetaMinStride || !Fits(data, meta, metaCount * metaStride))
		{
			return Reject(path, "bad-meta-block", $"bad meta block (offset {meta}, count {metaCount}, stride {metaStride})", out error);
		}

		// The engine allocates and reads one mesh per meta record (READER-RDM §3); every record whose vertex
		// format matches record 0 is decoded and merged here (vertices appended, indices rebased, instances
		// kept with their material index, bounds unioned), so a multi-record file draws all its sub-meshes.
		RecordPart? first = null;
		List<RdmVertex> allVertices = [];
		List<byte> allRaw = [];
		List<uint> allIndices = [];
		List<RdmMeshInstance> allInstances = [];
		Vector3 boundsMin = new(float.MaxValue), boundsMax = new(float.MinValue);
		int merged = 0;
		for (int r = 0; r < metaCount; r++)
		{
			RecordPart? part = ReadRecord(data, path, meta + (r * metaStride), out string recordError, out string recordKind);
			if (part == null)
			{
				if (r == 0)
				{
					return Reject(path, recordKind, recordError, out error);
				}
				ReportSkippedRecord(path, r, metaCount, recordError);
				continue;
			}
			if (first != null && (part.Format != first.Format || part.RawStride != first.RawStride))
			{
				ReportSkippedRecord(path, r, metaCount, $"vertex format {part.Format} (stride {part.RawStride}) differs from record 0's {first.Format} (stride {first.RawStride}); one GPU vertex buffer cannot carry both");
				continue;
			}
			first ??= part;
			if (!part.HasModelName)
			{
				NameHopFailures++;
			}
			uint baseVertex = (uint)allVertices.Count;
			int baseIndex = allIndices.Count;
			allVertices.AddRange(part.Vertices);
			allRaw.AddRange(part.Raw);
			foreach (uint index in part.Indices)
			{
				allIndices.Add(index + baseVertex);
			}
			foreach (RdmMeshInstance instance in part.Instances)
			{
				allInstances.Add(instance with { StartIndex = instance.StartIndex + baseIndex });
			}
			boundsMin = Vector3.Min(boundsMin, part.BoundsMin);
			boundsMax = Vector3.Max(boundsMax, part.BoundsMax);
			merged++;
		}
		if (merged > 1)
		{
			ReportMergedRecords(path, merged, metaCount);
		}
		// F13: seven shipped meshes carry min == max bounds (seagull_lod0/1/2, history_ornament_lod1..4);
		// a zero-extent box is reported instead of being used silently by the culler.
		if (boundsMin == boundsMax)
		{
			Log.Omission("RO-RDM-BOUNDS", "rdm.bounds", $"{path}: degenerate bounds ({boundsMin.X:0.###}, {boundsMin.Y:0.###}, {boundsMin.Z:0.###}); the mesh has a zero-extent cull box");
		}
		if (skinPayload != 0)
		{
			// The skin payload is decoded as bind pose; report it once per path so a skinned mesh is not
			// silently drawn as static (RecordSkinned had no caller before 2026-11-29).
			RecordSkinned(path, first!.SkeletonIndex, skinCount, skinStride);
		}
		if (materialSlotCount > 0)
		{
			int outOfRange = allInstances.Count(instance => instance.MaterialIndex >= materialSlotCount);
			if (outOfRange > 0)
			{
				Log.Omission("RO-RDM-MATERIAL", "rdm.material", $"{path}: {outOfRange} of {allInstances.Count} mesh instance(s) have material index >= blobToMat slot count {materialSlotCount}");
			}
		}
		return new RdmMesh
		{
			Format = first!.Format,
			ModelName = first.ModelName,
			BoundsMin = boundsMin,
			BoundsMax = boundsMax,
			Vertices = allVertices.ToArray(),
			RawVertices = allRaw.ToArray(),
			RawStride = first.RawStride,
			Indices = allIndices.ToArray(),
			MaterialIndex = first.MaterialIndex,
			Instances = allInstances,
			HasUv = first.HasUv,
			SkeletonIndex = first.SkeletonIndex,
			SkinRecordCount = skinCount,
			SkinRecordStride = skinStride,
			MaterialSlotCount = materialSlotCount,
			DeclaredSubMeshes = metaCount,
		};
	}

	/// <summary>One decoded meta record.</summary>
	private sealed record RecordPart(string Format, string ModelName, bool HasModelName, Vector3 BoundsMin, Vector3 BoundsMax, RdmVertex[] Vertices, byte[] Raw, int RawStride, uint[] Indices, List<RdmMeshInstance> Instances, int MaterialIndex, int SkeletonIndex, bool HasUv);

	private static RecordPart? ReadRecord(byte[] data, string path, int meta, out string error, out string kind)
	{
		error = "";
		kind = "";
		int modelNamePayload = (int)U32(data, meta + MetaModelName);
		int formatPayload = (int)U32(data, meta + MetaFormat);
		int indexFormatPayload = (int)U32(data, meta + MetaIndexFormat);
		int vertexPayload = (int)U32(data, meta + MetaVertices);
		int indexPayload = (int)U32(data, meta + MetaIndices);
		int meshInfoPayload = (int)U32(data, meta + MetaMeshInfo);
		// meta+0x18 skeletonIndex: -1 on 19,122 shipped records, 0 on 2,328 (ANNO1800-04 §4.2, chunk-18.c:138094).
		int skeletonIndex = (int)U32(data, meta + MetaSkeletonIndex);
		(int vertexCount, int vertexStride) = Block(data, vertexPayload);
		(int indexCount, int indexStride) = Block(data, indexPayload);
		(int meshInfoCount, int meshInfoStride) = Block(data, meshInfoPayload);
		if (vertexCount <= 0 || vertexStride <= 0 || !Fits(data, vertexPayload, vertexCount * vertexStride))
		{
			(kind, error) = ("bad-vertex-block", $"bad vertex block (offset {vertexPayload}, count {vertexCount}, stride {vertexStride})");
			return null;
		}
		if (indexCount <= 0 || indexStride is not (2 or 4) || !Fits(data, indexPayload, indexCount * indexStride))
		{
			(kind, error) = ("bad-index-block", $"bad index block (offset {indexPayload}, count {indexCount}, stride {indexStride})");
			return null;
		}
		List<Descriptor> descriptors = ReadDescriptors(data, formatPayload, out string descriptorError, out string descriptorKind);
		if (descriptors.Count == 0)
		{
			(kind, error) = (descriptorKind, descriptorError);
			return null;
		}
		int declaredStride = DeclaredStride(descriptors);
		// F10: name the unsupported storage before comparing strides. ComponentBytes is 0 for an
		// unknown storage, so the stride test would otherwise report a misleading
		// "descriptor stride 0 does not match" instead of the real cause.
		string undecodable = UndecodableStorage(descriptors);
		if (undecodable.Length != 0)
		{
			(kind, error) = ("unsupported-storage", undecodable);
			return null;
		}
		if (declaredStride != vertexStride)
		{
			(kind, error) = ("descriptor-stride-mismatch", $"descriptor stride {declaredStride} does not match vertex block stride {vertexStride}");
			return null;
		}
		int elementType = indexFormatPayload > 0 ? (int)U32(data, indexFormatPayload) : IndexElementU16;
		if (elementType is not (IndexElementU16 or IndexElementU32))
		{
			(kind, error) = ("unsupported-index-elementType", $"unsupported index elementType {elementType} (shipped .rdm carry u16 (3) or u32 (5))");
			return null;
		}
		uint[] indices = ReadIndices(data, indexPayload, indexCount, indexStride, elementType);
		if (elementType == IndexElementU32)
		{
			ReportU32IndicesOnce(path, indices);
		}
		(indices, List<RdmMeshInstance> instances, int materialIndex) = MergeInstances(data, path, indices, meshInfoPayload, meshInfoCount, meshInfoStride);
		RdmVertex[]? vertices = DecodeVertices(data, path, vertexPayload, vertexCount, vertexStride, descriptors, out bool hasUv, out error);
		if (vertices is null)
		{
			kind = "vertex-decode";
			return null;
		}
		// R7 (ANNO1800-12 §14.2): an index at or past the vertex count is a corrupt mesh, not a
		// drawable one. The check holds on all 21,450 shipped .rdm; a mod that breaks it is reported
		// instead of producing an out-of-range index buffer.
		uint maxIndex = 0;
		foreach (uint index in indices)
		{
			if (index > maxIndex)
			{
				maxIndex = index;
			}
		}
		if (maxIndex >= (uint)vertices.Length)
		{
			Console.WriteLine($"RenderOmission  {path}: index {maxIndex} >= vertex count {vertices.Length}; the index buffer references vertices the mesh does not carry");
		}
		return new RecordPart(
			FormatName(descriptors),
			ReadString(data, modelNamePayload, out bool hasModelName),
			hasModelName,
			new Vector3(F32(data, meta + MetaBoundsMin), F32(data, meta + MetaBoundsMin + 4), F32(data, meta + MetaBoundsMin + 8)),
			new Vector3(F32(data, meta + MetaBoundsMax), F32(data, meta + MetaBoundsMax + 4), F32(data, meta + MetaBoundsMax + 8)),
			vertices,
			data.AsSpan(vertexPayload, vertexCount * vertexStride).ToArray(),
			vertexStride,
			indices,
			instances,
			materialIndex,
			skeletonIndex,
			hasUv);
	}

	private static int _mergedFiles;
	private static int _skippedRecords;
	private static readonly HashSet<string> ReportedRecordSkips = new(StringComparer.Ordinal);

	private static void ReportMergedRecords(string path, int merged, int declared)
	{
		if (Interlocked.Increment(ref _mergedFiles) <= 3)
		{
			Console.WriteLine($"rdm      {path}: {merged} of {declared} meta record(s) merged into one mesh (every record the engine reads, READER-RDM §3)");
		}
	}

	private static void ReportSkippedRecord(string path, int record, int declared, string reason)
	{
		Interlocked.Increment(ref _skippedRecords);
		lock (ReportedRecordSkips)
		{
			if (ReportedRecordSkips.Add(path + "|" + reason))
			{
				Console.WriteLine($"RenderOmission  rdm {path}: meta record {record} of {declared} not drawn: {reason}");
			}
		}
	}
}
