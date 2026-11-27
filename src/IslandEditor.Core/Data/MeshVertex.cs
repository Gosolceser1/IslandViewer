using System;
using System.Globalization;

namespace IslandEditor.Core.Terrain;

/// <summary>
/// <b>Legacy, vestigial model — not the <c>.tmc</c> vertex.</b>
///
/// <para>This class models eight 32-bit words (a 32-byte vertex). The shipped <c>.tmc</c> vertex is
/// 16 bytes: four little-endian <c>uint16</c> at <c>+0x0..+0x7</c> then two packed
/// <c>RGBA8</c> words at <c>+0x8</c> and <c>+0xC</c>. The authoritative decode is
/// <see cref="IslandEditor.Core.Data.NuggetVertexCodec"/>; the stride and the field order are
/// proved at <c>0x141ddf2dd</c>/<c>0x141ddf2e3</c> (stride) and
/// <c>include/terrain.fxh:482-487</c> + <c>include/functions_terrain_internal.fxh:8-10</c>
/// (order and arithmetic). Nothing in the render path reads this class.</para>
///
/// <para>Kept only because <see cref="MeshCluster"/> and <see cref="MeshPage"/> reference it. Do
/// not extend it: add a field to <see cref="IslandEditor.Core.Data.NuggetVertex"/> instead.
/// See <c>docs/anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md</c>.</para>
/// </summary>
public sealed class MeshVertex
{
	public int Raw0 { get; set; }

	public int Raw1 { get; set; }

	public int Raw2 { get; set; }

	public int Raw3 { get; set; }

	public int Raw4 { get; set; }

	public int Raw5 { get; set; }

	public int Raw6 { get; set; }

	public int Raw7 { get; set; }

	public int X => (ushort)Raw0;

	public int HeightRaw => Raw1;

	public int Z => (ushort)Raw2;

	public int DecodedHeight => DecodeHeightRaw(Raw1);

	public float WorldHeight => TerrainHeightEncoding.MeshRawToWorldHeight(Raw1);

	public TerrainVertexAttributes Attributes => TerrainVertexAttributeCodec.Decode(this);

	public int[] RawValues
	{
		get
		{
			return new int[8] { Raw0, Raw1, Raw2, Raw3, Raw4, Raw5, Raw6, Raw7 };
		}
		set
		{
			int[] array = value ?? Array.Empty<int>();
			Raw0 = ((array.Length != 0) ? array[0] : 0);
			Raw1 = ((array.Length > 1) ? array[1] : 0);
			Raw2 = ((array.Length > 2) ? array[2] : 0);
			Raw3 = ((array.Length > 3) ? array[3] : 0);
			Raw4 = ((array.Length > 4) ? array[4] : 0);
			Raw5 = ((array.Length > 5) ? array[5] : 0);
			Raw6 = ((array.Length > 6) ? array[6] : 0);
			Raw7 = ((array.Length > 7) ? array[7] : 0);
		}
	}

	public float[] PackedValues
	{
		get
		{
			return new float[8] { Raw0, Raw1, Raw2, Raw3, Raw4, Raw5, Raw6, Raw7 };
		}
		set
		{
			float[] packed = value ?? Array.Empty<float>();
			Raw0 = ReadPackedValue(packed, 0);
			Raw1 = ReadPackedValue(packed, 1);
			Raw2 = ReadPackedValue(packed, 2);
			Raw3 = ReadPackedValue(packed, 3);
			Raw4 = ReadPackedValue(packed, 4);
			Raw5 = ReadPackedValue(packed, 5);
			Raw6 = ReadPackedValue(packed, 6);
			Raw7 = ReadPackedValue(packed, 7);
		}
	}

	public static int DecodeHeightRaw(int rawValue)
	{
		return TerrainHeightEncoding.MeshRawToLegacyFineHeight(rawValue);
	}

	public static int EncodeDecodedHeight(float decodedHeight)
	{
		return TerrainHeightEncoding.LegacyFineHeightToMeshRaw(decodedHeight);
	}

	public static int EncodeWorldHeight(float worldHeight)
	{
		return TerrainHeightEncoding.WorldHeightToMeshSignedTextRaw(worldHeight);
	}

	public string BuildRawSummary()
	{
		return $"[{Raw0.ToString(CultureInfo.InvariantCulture)}, {Raw1.ToString(CultureInfo.InvariantCulture)}, {Raw2.ToString(CultureInfo.InvariantCulture)}, {Raw3.ToString(CultureInfo.InvariantCulture)}, {Raw4.ToString(CultureInfo.InvariantCulture)}, {Raw5.ToString(CultureInfo.InvariantCulture)}, {Raw6.ToString(CultureInfo.InvariantCulture)}, {Raw7.ToString(CultureInfo.InvariantCulture)}]";
	}

	private static int ReadPackedValue(float[] packed, int index)
	{
		if (index < 0 || index >= packed.Length)
		{
			return 0;
		}
		return (int)Math.Round(packed[index], MidpointRounding.AwayFromZero);
	}
}
