using System.Numerics;
using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>The pure decode pieces split out of <c>RdmMesh</c>, checked on hand-built bytes.</summary>
public class RdmMeshPiecesTests
{
	[Theory]
	[InlineData((byte)0, -1f)]
	[InlineData((byte)255, 1f)]
	[InlineData((byte)128, 128 * (2f / 255f) - 1f)]
	public void PackedComponentIsTwoBOver255MinusOne(byte value, float expected)
	{
		Assert.Equal(expected, RdmMesh.UnpackSigned(value));
	}

	[Fact]
	public void PackedNormalDecodesAndNormalizes()
	{
		byte[] data = [255, 128, 128, 0];
		Vector3 normal = RdmMesh.ReadNormal(data, 0, RdmMesh.StorageU32, out bool degenerate);
		Assert.False(degenerate);
		Vector3 expected = Vector3.Normalize(new Vector3(1f, RdmMesh.UnpackSigned(128), RdmMesh.UnpackSigned(128)));
		Assert.Equal(expected, normal);
	}

	[Fact]
	public void PackedVectorKeepsUnnormalizedValue()
	{
		byte[] data = [128, 255, 0, 77];
		Vector3 vector = RdmMesh.ReadPackedVector(data, 0, RdmMesh.StorageU32);
		Assert.Equal(new Vector3(RdmMesh.UnpackSigned(128), 1f, -1f), vector);
	}

	[Fact]
	public void HalfFloatUvAndPositionUnpack()
	{
		byte[] data = new byte[6];
		BitConverter.TryWriteBytes(data.AsSpan(0), (Half)0.5f);
		BitConverter.TryWriteBytes(data.AsSpan(2), (Half)(-2f));
		BitConverter.TryWriteBytes(data.AsSpan(4), (Half)1.25f);
		Assert.Equal(new Vector2(0.5f, -2f), RdmMesh.ReadVector2(data, 0, RdmMesh.StorageF16));
		Assert.Equal(new Vector3(0.5f, -2f, 1.25f), RdmMesh.ReadVector3(data, 0, RdmMesh.StorageF16));
	}

	[Fact]
	public void UnknownStorageDecodesToZero()
	{
		byte[] data = new byte[12];
		Assert.Equal(Vector3.Zero, RdmMesh.ReadVector3(data, 0, 99));
		Assert.Equal(0, RdmMesh.ComponentBytes(99));
		Assert.Equal("?", RdmMesh.StorageCode(99));
		Assert.Equal("?", RdmMesh.SemanticName(99));
	}

	[Fact]
	public void UnormColorDividesBy255()
	{
		byte[] data = [0, 255, 51, 102];
		Assert.Equal(new Vector4(0f, 255f, 51f, 102f) / 255f, RdmMesh.UnpackUnorm4(data, 0));
	}

	[Fact]
	public void StorageAndSemanticCodesMatchShippedFormatNames()
	{
		Assert.Equal(2, RdmMesh.ComponentBytes(RdmMesh.StorageF16));
		Assert.Equal(4, RdmMesh.ComponentBytes(RdmMesh.StorageU32));
		Assert.Equal("h", RdmMesh.StorageCode(RdmMesh.StorageF16));
		Assert.Equal("b", RdmMesh.StorageCode(RdmMesh.StorageU32));
		Assert.Equal("f", RdmMesh.StorageCode(RdmMesh.StorageF32));
		Assert.Equal("PNGBTCWI", string.Concat(Enumerable.Range(0, 8).Select(i => RdmMesh.SemanticName((uint)i))));
	}

	[Fact]
	public void ShortFileIsRejectedWithError()
	{
		RdmMesh? mesh = RdmMesh.Read(new byte[4], "test/short.rdm", out string error);
		Assert.Null(mesh);
		Assert.Contains("shorter than the RDM preamble", error);
	}
}
