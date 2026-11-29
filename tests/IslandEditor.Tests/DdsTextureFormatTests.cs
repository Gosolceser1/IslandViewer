using System.Buffers.Binary;
using System.Text;

using IslandEditor.Viewer;

using Xunit;

namespace IslandEditor.Tests;

/// <summary>
/// The CPU DDS decoder must agree with the engine's accepted-format table (ANNO1800-05 §6.2): the typed
/// UNORM BC ids decode; TYPELESS and SNORM are refused by the engine (`0x141db9642`) and used to be
/// silently decoded as UNORM here. The fixture headers are synthesised, so the test needs no install.
/// </summary>
public class DdsTextureFormatTests
{
	private static byte[] Header(uint dxgi, int payload = 0)
	{
		byte[] bytes = new byte[148 + payload];
		BinaryPrimitives.WriteUInt32LittleEndian(bytes, 0x20534444u); // "DDS "
		BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(12), 4); // height
		BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16), 4); // width
		BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(28), 1); // mip count
		BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(80), 0x4); // DDPF_FOURCC
		Encoding.ASCII.GetBytes("DX10", bytes.AsSpan(84, 4));
		BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(128), dxgi);
		return bytes;
	}

	[Theory]
	[InlineData(79u)] // BC4_TYPELESS
	[InlineData(81u)] // BC4_SNORM
	[InlineData(82u)] // BC5_TYPELESS
	[InlineData(84u)] // BC5_SNORM
	public void EngineRefusedBcFormatsAreNotDecoded(uint dxgi)
	{
		DdsImage? image = DdsTexture.Decode(Header(dxgi), out string error);
		Assert.Null(image);
		Assert.Contains("refused by the engine", error);
	}

	[Fact]
	public void Bc4UnormStillDecodes()
	{
		DdsImage? image = DdsTexture.Decode(Header(80u, 8), out string error);
		Assert.NotNull(image);
		Assert.Equal("BC4", image!.Format);
		Assert.Empty(error);
	}

	[Fact]
	public void TruncatedBlockIsRefusedInsteadOfReturningAPartialImage()
	{
		byte[] bytes = Header(71u, 4); // BC1 needs 8 B for its one 4x4 block

		DdsImage? image = DdsTexture.Decode(bytes, out string error);

		Assert.Null(image);
		Assert.Contains("truncated", error);
	}

	[Fact]
	public void Bc1EndpointsUseHardwareBitReplication()
	{
		byte[] bytes = Header(71u, 8);
		BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(148), 0x1863); // r=3, g=3, b=3
		BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(150), 0x0000);
		BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(152), 0); // every texel index 0 -> c0

		DdsImage? image = DdsTexture.Decode(bytes, out string error);

		Assert.NotNull(image);
		Assert.Empty(error);
		Assert.Equal(24, image!.Rgba[0]); // (3 << 3) | (3 >> 2)
		Assert.Equal(12, image.Rgba[1]);  // (3 << 2) | (3 >> 4)
		Assert.Equal(24, image.Rgba[2]);
	}

	[Fact]
	public void Bc1C0LeC1KeepsTheTransparentThreeColourMode()
	{
		byte[] bytes = Header(71u, 8); // BC1_UNORM, one 4x4 block
		BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(148), 0x0000); // c0 = black
		BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(150), 0xFFFF); // c1 = white, c0 <= c1
		BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(152), 0xFFFFFFFF); // every texel index 3

		DdsImage? image = DdsTexture.Decode(bytes, out string error);

		Assert.NotNull(image);
		Assert.Empty(error);
		Assert.Equal(0, image!.Rgba[3]); // BC1 index 3 is transparent black in this mode
		Assert.Equal(0, image.Rgba[0]);
	}

	[Fact]
	public void Bc3C0LeC1UsesTheFourColourTableAndItsOwnAlpha()
	{
		byte[] bytes = Header(77u, 16); // BC3_UNORM, one 4x4 block
		bytes[148] = 255; // alpha endpoint a0
		bytes[149] = 255; // alpha endpoint a1 -> every alpha index decodes to 255
		BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(156), 0x0000); // c0 = black
		BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(158), 0xFFFF); // c1 = white, c0 <= c1
		BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(160), 0xFFFFFFFF); // every texel index 3

		DdsImage? image = DdsTexture.Decode(bytes, out string error);

		Assert.NotNull(image);
		Assert.Empty(error);
		// Four-colour table: colour 3 = (c0 + 2 c1) / 3 = 170, NOT the BC1 transparent black.
		Assert.Equal(170, image!.Rgba[0]);
		Assert.Equal(170, image.Rgba[1]);
		Assert.Equal(170, image.Rgba[2]);
		Assert.Equal(255, image.Rgba[3]);
	}
}
