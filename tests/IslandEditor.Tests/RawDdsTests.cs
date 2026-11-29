using System.Buffers.Binary;
using IslandEditor.Viewer;
using Vortice.DXGI;
using Xunit;

namespace IslandEditor.Tests;

/// <summary>
/// <see cref="RawDds"/> header parsing, using the header bytes the four problem files actually carry
/// (dumped from <c>maindata</c> with <c>DdsReader --dump</c>, and cross-checked by that independent
/// parser's engine-format table). The fixtures are synthesised so the test needs no game install, but
/// every field value below is the shipped one:
/// <list type="bullet">
/// <item><c>noise_3d.dds</c> — 64³, 7 mips, <c>DDPF_LUMINANCE</c>, 8 bit, R mask <c>0xFF</c> → R8_UNORM;</item>
/// <item><c>waves_small_xz.dds</c> — 512²×48, 1 mip, DX10 dxgi <b>96</b> <c>BC6H_SF16</c>, <c>TEXTURE3D</c>;</item>
/// <item><c>perlin_noise.dds</c> — 64², 7 mips, FourCC <b>113</b> (<c>D3DFMT_A16B16G16R16F</c>).</item>
/// </list>
/// </summary>
public class RawDdsTests
{
	private static byte[] Header(int width, int height, uint flags, int depth, int levels, uint fourCc = 0,
		uint? dxgi = null, uint bits = 0, uint red = 0, uint green = 0, uint blue = 0, uint alpha = 0)
	{
		int size = 128 + (dxgi.HasValue ? 20 : 0);
		byte[] bytes = new byte[size + (16 << 20)]; // room for a 512x512x48 volume chain
		BinaryPrimitives.WriteUInt32LittleEndian(bytes, 0x20534444u);
		BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), 124);
		BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(12), height);
		BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16), width);
		BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(24), depth);
		BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(28), levels);
		BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(76), 32);
		BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(80), flags);
		BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(84), dxgi.HasValue ? 0x30315844u : fourCc);
		BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(88), bits);
		BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(92), red);
		BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(96), green);
		BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(100), blue);
		BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(104), alpha);
		if (dxgi.HasValue)
		{
			BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(128), dxgi.Value);
			BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(132), 4); // TEXTURE3D
		}
		return bytes;
	}

	[Theory]
	[InlineData(79u)] // BC4_TYPELESS
	[InlineData(81u)] // BC4_SNORM
	[InlineData(82u)] // BC5_TYPELESS
	[InlineData(94u)] // BC6H_TYPELESS
	[InlineData(97u)] // BC7_TYPELESS
	public void RefusesTypelessAndSignedDxgiIdsTheEngineRefuses(uint dxgi)
	{
		byte[] bytes = Header(4, 4, 0x4, 1, 1, dxgi: dxgi);
		Assert.False(RawDds.TryParse(bytes, out _));
	}

	[Fact]
	public void ReadsLuminanceR8Volume()
	{
		// noise_3d.dds: dwFlags 0x0082100F, ddspf.dwFlags 0x00020000 (DDPF_LUMINANCE), 8 bit, R 0xFF.
		byte[] bytes = Header(64, 64, 0x00020000, 64, 7, bits: 8, red: 0xFF);
		Assert.True(RawDds.TryParse(bytes, out RawDds? raw));
		Assert.Equal(Format.R8_UNorm, raw!.Format);
		Assert.Equal(64, raw.Depth);
		Assert.Equal(7, raw.Levels);
		Assert.Equal(64, raw.Pitches[0]); // one byte per pixel
		Assert.Equal(64, raw.Rows[0]);
		// A 64^3 chain down to 1^3 is 299,593 B, which with the 128 B header is the file's 299,721 B.
		Assert.Equal(128 + 299593, raw.Offsets[6] + (raw.Pitches[6] * raw.Rows[6]));
	}

	[Fact]
	public void ReadsSignedBc6hVolumeSlices()
	{
		// waves_small_xz.dds: 512x512x48, 1 mip, DX10 dxgi 96 (BC6H_SF16) - the signed variant, not 95.
		byte[] bytes = Header(512, 512, 0x4, 48, 1, dxgi: 96);
		Assert.True(RawDds.TryParse(bytes, out RawDds? raw));
		Assert.Equal(Format.BC6H_Sf16, raw!.Format);
		Assert.Equal(48, raw.Depth);
		Assert.Equal(1, raw.Levels);
		Assert.Equal(2048, raw.Pitches[0]); // 128 blocks of 16 B
		Assert.Equal(128, raw.Rows[0]);
	}

	[Fact]
	public void ReadsLegacyD3dFmt113AsHalfFloat()
	{
		// perlin_noise.dds carries the numeric fourCC 113 (D3DFMT_A16B16G16R16F), not an ASCII code,
		// and states dwDepth 0 because it is a 2D texture: 64^2 down to 1^2 at 8 B per texel is 43,688 B.
		byte[] bytes = Header(64, 64, 0x4, 0, 7, fourCc: 113);
		Assert.True(RawDds.TryParse(bytes, out RawDds? raw));
		Assert.Equal(Format.R16G16B16A16_Float, raw!.Format);
		Assert.Equal(1, raw.Depth);
		Assert.Equal(7, raw.Levels);
		Assert.Equal(512, raw.Pitches[0]); // 64 pixels * 8 bytes
		Assert.Equal(64, raw.Rows[0]);
	}

	[Fact]
	public void TwoDimensionalBc1ChainIsUnchanged()
	{
		byte[] bytes = Header(8, 8, 0x4, 1, 2, dxgi: 71);
		Assert.True(RawDds.TryParse(bytes, out RawDds? raw));
		Assert.Equal(Format.BC1_UNorm, raw!.Format);
		Assert.Equal(1, raw.Depth);
		Assert.Equal(2, raw.Levels);
		Assert.Equal(32, raw.Offsets[1] - raw.Offsets[0]); // level 0: 2x2 blocks of 8 bytes
	}

	[Fact]
	public void UnmappedMaskStaysRefusedRatherThanGuessed()
	{
		// A 16-bit single-channel surface is not one of the shipped cases; it must be refused, not
		// silently uploaded as R8 (which would slide every value by half).
		byte[] bytes = Header(64, 64, 0x00020000, 1, 1, bits: 16, red: 0xFFFF);
		Assert.False(RawDds.TryParse(bytes, out _));
	}
}

