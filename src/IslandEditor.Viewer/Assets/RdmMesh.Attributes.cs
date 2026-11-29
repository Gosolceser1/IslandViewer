using System.Numerics;

namespace IslandEditor.Viewer;

/// <summary>
/// Per-vertex attribute decoding: walks the descriptor list over each vertex record and unpacks
/// position, normal, tangent frame, UV and COLOR(0).
/// </summary>
public sealed partial class RdmMesh
{
	private static bool PackedNormalReported;

	/// <summary>
	/// Decodes every vertex. Returns null (after <see cref="Reject"/>) when a field lies outside the
	/// file; a degenerate packed normal is counted and reported as one <c>RenderOmission</c> line.
	/// </summary>
	private static RdmVertex[]? DecodeVertices(byte[] data, string path, int vertexPayload, int vertexCount, int vertexStride, List<Descriptor> descriptors, out bool hasUv, out string error)
	{
		error = "";
		RdmVertex[] vertices = new RdmVertex[vertexCount];
		int degenerateNormals = 0;
		hasUv = false;
		for (int i = 0; i < vertexCount; i++)
		{
			int baseOffset = vertexPayload + i * vertexStride;
			Vector3 position = default;
			Vector3 normal = Vector3.UnitY;
			Vector2 uv = default;
			Vector2 uv1 = default;
			bool uv0Read = false;
			bool hasUv1 = false;
			Vector3 tangent = default;
			Vector3 bitangent = default;
			Vector4 color0 = default;
			Vector4 color1 = default;
			bool hasColor0 = false;
			bool hasColor1 = false;
			byte packedFlags = 0;
			int offset = 0;
			foreach (Descriptor descriptor in descriptors)
			{
				int size = ComponentBytes(descriptor.Storage) * descriptor.Count;
				int at = baseOffset + offset;
				offset += size;
				if (!Fits(data, at, size))
				{
					Reject(path, "vertex-field-out-of-range", $"vertex {i} field at {at} out of range", out error);
					return null;
				}
				switch (descriptor.Semantic)
				{
					case SemanticPosition:
						position = ReadVector3(data, at, descriptor.Storage);
						break;
					case SemanticNormal:
						normal = ReadNormal(data, at, descriptor.Storage, out bool degenerate, out byte normalFlags);
						packedFlags |= normalFlags;
						if (degenerate)
						{
							degenerateNormals++;
						}
						break;
					case SemanticTangent:
						tangent = ReadPackedVector(data, at, descriptor.Storage, out byte tangentFlags);
						packedFlags |= tangentFlags;
						break;
					case SemanticBitangent:
						bitangent = ReadPackedVector(data, at, descriptor.Storage, out byte bitangentFlags);
						packedFlags |= bitangentFlags;
						break;
					case SemanticUv when !uv0Read:
						// Only the FIRST T is UV0. 157 shipped .rdm carry two T descriptors, and assigning
						// both made the second overwrite UV0, so those meshes were textured with UV1
						// (docs/anno1800/ANNO1800-12-PROPS-RENDER.md §2). The second set is now kept as
						// Uv1/HasUv1 (F8) but no shader consumes it yet.
						uv = ReadVector2(data, at, descriptor.Storage);
						uv0Read = true;
						hasUv = true;
						break;
					case SemanticUv:
						uv1 = ReadVector2(data, at, descriptor.Storage);
						hasUv1 = true;
						break;
					case SemanticColor when !hasColor0:
						// Only the first C is COLOR(0). u32 storage holds four unorm bytes (the same
						// packing as the G/B semantics); f32 holds the components directly.
						if (descriptor.Storage == StorageF32)
						{
							color0 = new Vector4(F32(data, at), descriptor.Count > 1 ? F32(data, at + 4) : 0f, descriptor.Count > 2 ? F32(data, at + 8) : 0f, descriptor.Count > 3 ? F32(data, at + 12) : 0f);
							hasColor0 = true;
						}
						else if (descriptor.Storage == StorageU32)
						{
							color0 = UnpackUnorm4(data, at);
							hasColor0 = true;
						}
						break;
					case SemanticColor:
						// F2: a second C follows the same packing; keep it rather than dropping it.
						if (descriptor.Storage == StorageF32)
						{
							color1 = new Vector4(F32(data, at), descriptor.Count > 1 ? F32(data, at + 4) : 0f, descriptor.Count > 2 ? F32(data, at + 8) : 0f, descriptor.Count > 3 ? F32(data, at + 12) : 0f);
						}
						else if (descriptor.Storage == StorageU32)
						{
							color1 = UnpackUnorm4(data, at);
						}
						else
						{
							break;
						}
						hasColor1 = true;
						break;
				}
			}
			vertices[i] = new RdmVertex(position, normal, uv, tangent, bitangent, color0, hasColor0, uv1, hasUv1, packedFlags, color1, hasColor1);
		}
		if (degenerateNormals > 0)
		{
			Console.WriteLine($"RenderOmission  {path}: {degenerateNormals} packed vertex normals decode to zero length; +Y used as the viewer fallback (no engine source)");
		}
		return vertices;
	}

	internal static Vector3 ReadVector3(byte[] data, int at, uint storage)
	{
		return storage switch
		{
			StorageF16 => new Vector3(
				(float)BitConverter.ToHalf(data, at),
				(float)BitConverter.ToHalf(data, at + 2),
				(float)BitConverter.ToHalf(data, at + 4)),
			StorageF32 => new Vector3(F32(data, at), F32(data, at + 4), F32(data, at + 8)),
			_ => Vector3.Zero,
		};
	}

	internal static Vector2 ReadVector2(byte[] data, int at, uint storage)
	{
		return storage switch
		{
			StorageF16 => new Vector2(
				(float)BitConverter.ToHalf(data, at),
				(float)BitConverter.ToHalf(data, at + 2)),
			StorageF32 => new Vector2(F32(data, at), F32(data, at + 4)),
			_ => Vector2.Zero,
		};
	}

	/// <summary>COLOR(0) in u32 storage: four unorm bytes, each divided by 255.</summary>
	internal static Vector4 UnpackUnorm4(byte[] data, int at)
	{
		return new Vector4(data[at], data[at + 1], data[at + 2], data[at + 3]) / 255f;
	}

	/// <summary>One packed vector component: <c>2 * byte / 255 - 1</c> (divisor inferred, see <see cref="ReadNormal"/>).</summary>
	internal static float UnpackSigned(byte value)
	{
		return value * (2f / 255f) - 1f;
	}

	/// <summary>
	/// Packed vectors decode as <c>2 * byte / 255 - 1</c>; the fourth byte is padding.
	///
	/// <para>
	/// <b>The divisor 255 is UNKNOWN</b> (docs/anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md §1.2, row 8). No instruction in the
	/// <c>.rdm</c> path was found that contains this constant: the only packed-vector decoder
	/// recovered is <c>FUN_1423adfe0</c> = <c>2x/127 - 1</c> (divisor <c>127.0f</c> at
	/// <c>0x14550de04</c>), and that belongs to the <c>rd3d::CLowPolyData</c> converter
	/// (<c>0x141cd9050</c>), not to the prop draw. The value is kept because the shipped normals
	/// support it — on the 204-vertex cypress, area-weighted face normals, 546 indices, the mean
	/// <c>dot(vertexN, faceN)</c> is <b>0.876</b> for <c>2b/255-1</c> and <c>(b-128)/127</c> but
	/// <b>0.639</b> for <c>2b/127-1</c>. The prop vertex shader that would settle it is not
	/// extracted (no <c>.fx</c>/<c>.fxh</c> sources ship under <c>data\</c>), so this is
	/// inferred from the data, not proven from an address.
	/// </para>
	///
	/// <para>
	/// A degenerate result (zero length) falls back to <c>+Y</c>. That fallback has no engine
	/// source either — it is a viewer guard so a zero vector never reaches the shader — and every
	/// occurrence is reported as a <c>RenderOmission</c> by the caller.
	/// </para>
	/// </summary>
	internal static Vector3 ReadNormal(byte[] data, int at, uint storage, out bool degenerate)
	{
		return ReadNormal(data, at, storage, out degenerate, out _);
	}

	/// <inheritdoc cref="ReadNormal(byte[], int, uint, out bool)"/>
	/// <param name="flags">The packed word's 4th byte, preserved raw; its meaning is UNKNOWN (F4).</param>
	internal static Vector3 ReadNormal(byte[] data, int at, uint storage, out bool degenerate, out byte flags)
	{
		degenerate = false;
		flags = 0;
		if (storage == StorageF32)
		{
			return new Vector3(F32(data, at), F32(data, at + 4), F32(data, at + 8));
		}
		if (!PackedNormalReported)
		{
			PackedNormalReported = true;
			Console.WriteLine(
				"RenderOmission  prop normals: the packed decode 2*b/255-1 is inferred from the shipped normals "
				+ "(mean dot(vertexN, faceN) 0.876, vs 0.639 for 2*b/127-1); no address and no shipped prop "
				+ "vertex shader was found, so the divisor 255 is UNKNOWN");
		}
		float x = UnpackSigned(data[at]);
		float y = UnpackSigned(data[at + 1]);
		float z = UnpackSigned(data[at + 2]);
		flags = data[at + 3];
		Vector3 normal = new(x, y, z);
		if (normal.LengthSquared() > 1e-6f)
		{
			return Vector3.Normalize(normal);
		}
		degenerate = true;
		return Vector3.UnitY;
	}

	/// <summary>
	/// The <c>G4b</c>/<c>B4b</c> tangent and bitangent: the same 4-byte packed rule as the normal
	/// (<c>2.0 * byte / 255.0 - 1.0</c>, fourth byte padding), byte-checked on
	/// <c>tree_moderate_var05_02_lod0.rdm</c> where they decode to <c>+Z</c> and <c>+X</c> beside a
	/// <c>+Y</c> normal — a right-handed <c>T × B = N</c> frame (docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md §4.4). f32
	/// storage is read directly. Zero stays zero: the caller only needs the frame when a normal map is
	/// bound.
	/// </summary>
	internal static Vector3 ReadPackedVector(byte[] data, int at, uint storage)
	{
		return ReadPackedVector(data, at, storage, out _);
	}

	/// <inheritdoc cref="ReadPackedVector(byte[], int, uint)"/>
	internal static Vector3 ReadPackedVector(byte[] data, int at, uint storage, out byte flags)
	{
		flags = 0;
		if (storage == StorageF32)
		{
			return new Vector3(F32(data, at), F32(data, at + 4), F32(data, at + 8));
		}
		flags = data[at + 3];
		return new Vector3(
			UnpackSigned(data[at]),
			UnpackSigned(data[at + 1]),
			UnpackSigned(data[at + 2]));
	}
}

