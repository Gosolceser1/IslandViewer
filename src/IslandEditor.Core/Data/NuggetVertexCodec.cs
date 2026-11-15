using System;
using System.Buffers.Binary;
using System.Numerics;

namespace IslandEditor.Core.Data;

/// <summary>
/// Decodes the 16-byte terrain vertex the game stores in <c>.tmc</c> pages.
///
/// <para><b>Stride 16 is the engine's own requirement, not a fit.</b> The mesh-page deserialiser
/// rejects a <c>Vertices</c> attribute whose byte length is not a multiple of 16 and divides it by
/// 16 to get the element count: <c>141ddf2dd  TEST AL,0xf</c> then
/// <c>141ddf2e3  SHR RDX,0x4</c> in <c>CTerrainMeshPage::Deserialize</c> <c>0x141ddecd0</c>
/// (read path, <c>141ddf2c8..141ddf2fb</c>). The serialiser applies the same rule as
/// <c>length &amp; 0xfffffff0</c> (<c>141ddf336  AND R8D,0xfffffff0</c>).</para>
///
/// <para><b>The field order is the shipped vertex shader's input signature.</b> The engine stores
/// the vertex raw — it copies the 16 bytes into its own array and uploads them unchanged — so the
/// interpretation is entirely the shader's. <c>data/shaders/include/terrain.fxh:482-487</c>:</para>
/// <code>
/// struct VSInputTerrain {
///     VTX_UINT4 PositionOS : COLOR(0);   /// [Position-x, Position-y, Position-z, Texcoord-u]
///     float4    NormalWS   : COLOR(1);   /// [Normal-x, Normal-y, Normal-z, Texcoord-v low byte]
///     float4    TangentWS  : COLOR(2);   /// [Tangent-x, Tangent-y, Tangent-z, Texcoord-v high byte]
/// };
/// </code>
/// <para>and the arithmetic is <c>data/shaders/include/functions_terrain_internal.fxh:8-10</c>:</para>
/// <code>
/// #define UNPACK_POSITION(v)                    (v * float3(cTrnUnitScale, 1.0/256.0, cTrnUnitScale) + float3(0.0, -128.0, 0.0))
/// #define UNPACK_TEXCOORD_U(v)                  (float(v) / 65535.0)
/// #define UNPACK_TEXCOORD_V(lowByte, highByte)  ((lowByte + highByte * 256.0) * 255.0 / 65535.0)
/// </code>
/// <para>The skirt flag is <c>terrain.fxh:552-554</c> — "Vertex normal Y's sign is used for packing
/// an is-skirt-vtx flag. Remove it here." — <c>output.NormalWS.w = normalOS.y &lt; 0.0;
/// normalOS.y = abs(normalOS.y);</c>.</para>
///
/// <para>Byte map of one vertex (little endian):</para>
/// <code>
/// +0x0  u16  position.x          island grid coordinate, scaled by cTrnUnitScale
/// +0x2  u16  position.y          height raw, /256 then -128 world units
/// +0x4  u16  position.z          island grid coordinate, scaled by cTrnUnitScale
/// +0x6  u16  texcoord.u          /65535
/// +0x8  u8   normal.z            UNORM, *2-1 (GetColor swizzles bgra)
/// +0x9  u8   normal.y            UNORM, *2-1; the sign before the *2-1 decode is the skirt flag
/// +0xA  u8   normal.x            UNORM, *2-1
/// +0xB  u8   texcoord.v low byte
/// +0xC  u8   tangent.z           UNORM, *2-1
/// +0xD  u8   tangent.y           UNORM, *2-1
/// +0xE  u8   tangent.x           UNORM, *2-1
/// +0xF  u8   texcoord.v high byte
/// </code>
///
/// <para><b>Viewer deviation (documented, not fixed):</b> the shader normalises
/// <c>normalWS</c> (<c>terrain.fxh:565</c>) but never normalises <c>tangentWS</c> — it only
/// shortens it on cliffs (<c>:568-572</c>). <see cref="Decode"/> normalises both, because the
/// viewer's CPU shading consumes a unit tangent. On the shipped data the packed tangent already
/// decodes to length 0.994..1.006, so the difference is below the byte quantisation.</para>
/// </summary>
public static class NuggetVertexCodec
{
	/// <summary>Bytes per <c>.tmc</c> vertex. Proved by <c>141ddf2dd</c> / <c>141ddf2e3</c>.</summary>
	public const int Stride = 16;

	public static NuggetVertex Decode(ReadOnlySpan<byte> bytes, float unitScale)
	{
		if (bytes.Length < Stride)
		{
			throw new ArgumentException($"a vertex needs {Stride} bytes, got {bytes.Length}", nameof(bytes));
		}
		// COLOR(0) = [Position-x, Position-y, Position-z, Texcoord-u]
		ushort x = BinaryPrimitives.ReadUInt16LittleEndian(bytes);
		ushort heightRaw = BinaryPrimitives.ReadUInt16LittleEndian(bytes[2..]);
		ushort z = BinaryPrimitives.ReadUInt16LittleEndian(bytes[4..]);
		ushort u = BinaryPrimitives.ReadUInt16LittleEndian(bytes[6..]);
		// COLOR(1) = [Normal-x, Normal-y, Normal-z, Texcoord-v low byte]
		uint normalPacked = BinaryPrimitives.ReadUInt32LittleEndian(bytes[8..]);
		// COLOR(2) = [Tangent-x, Tangent-y, Tangent-z, Texcoord-v high byte]
		uint tangentPacked = BinaryPrimitives.ReadUInt32LittleEndian(bytes[12..]);

		// UNPACK_POSITION: v * float3(cTrnUnitScale, 1.0/256.0, cTrnUnitScale) + float3(0, -128, 0)
		Vector3 position = new(x * unitScale, heightRaw / 256f - 128f, z * unitScale);
		Vector3 normal = Unpack(normalPacked, out byte normalAlpha);
		Vector3 tangent = Unpack(tangentPacked, out byte tangentAlpha);

		// UNPACK_TEXCOORD_V(lowByte, highByte) = (lowByte + highByte * 256) * 255 / 65535
		// (functions_terrain_internal.fxh:10), where the arguments are GetColor(...).a - UNORM8
		// channels already divided by 255 (terrain.fxh:583). With the raw bytes that is
		// (low + high*256) / 65535; feeding raw bytes into the shader formula gave V in 0..255.
		float v = (normalAlpha + tangentAlpha * 256f) / 65535f;
		// terrain.fxh:552-554: the sign of the unpacked normal Y is the is-skirt-vertex flag.
		bool skirt = normal.Y < 0f;
		normal.Y = MathF.Abs(normal.Y);

		// UNPACK_TEXCOORD_U: float(v) / 65535
		return new NuggetVertex(position, Normalize(normal), Normalize(tangent), new Vector2(u / 65535f, v), skirt);
	}

	/// <summary>
	/// <c>GetColor(x).rgb * 2.0 - 1.0</c> (<c>terrain.fxh:549-550</c>): a COLOR semantic is read as
	/// UNORM8, so each byte is <c>b / 255</c> and the decode is <c>b / 255 * 2 - 1</c>. <c>GetColor</c> is
	/// <c>color.bgra</c> on DX10+ (<c>functions.fxh:153-160</c>), so x is the third byte and z the first:
	/// on 365k shipped triangles of 3 islands dot(normal, face) is 0.96 this way and 0.67-0.73 the other.
	/// </summary>
	private static Vector3 Unpack(uint packed, out byte alpha)
	{
		alpha = (byte)(packed >> 24);
		return new Vector3(
			(((packed >> 16) & 0xFF) / 255f) * 2f - 1f,
			(((packed >> 8) & 0xFF) / 255f) * 2f - 1f,
			((packed & 0xFF) / 255f) * 2f - 1f);
	}

	private static Vector3 Normalize(Vector3 value)
	{
		float length = value.Length();
		return length > 1e-6f ? value / length : Vector3.UnitY;
	}
}
