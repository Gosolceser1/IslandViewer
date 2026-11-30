using System.Buffers.Binary;
using System.Text;
using IslandEditor.Formats.Effects;

namespace IslandEditor.Tests;

/// <summary>
/// Anno 1800 shipped DXBC: the ISGN signature layout of the physical-waves <c>water_ocean.fx</c> variant's
/// <c>vsWaterFFT</c> (payload = count, first-element offset 8, 24-byte elements, name offset from the payload start).
/// Before the fix the reader returned an empty semantic name and D3D rejected the ocean layout (d3d12:65, 96/96 PSOs).
/// </summary>
public sealed class DxbcSignatureTests
{
	[Fact]
	public void ReadsTheOceanVertexInputSignature()
	{
		// Payload bytes exactly as in the shipped variant: 01000000 | 08000000 | 20000000 | 0 | 0 | 03000000 | 0 | 03030000 | "SV_Position\0".
		byte[] payload = new byte[44];
		BinaryPrimitives.WriteInt32LittleEndian(payload, 1);
		BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(4), 8);
		BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(8), 0x20);
		BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(20), 3);
		payload[28] = 0x03;
		payload[29] = 0x03;
		Encoding.ASCII.GetBytes("SV_Position\0").CopyTo(payload, 32);

		const int chunkOffset = 36; // 32-byte header + one chunk offset
		byte[] dxbc = new byte[chunkOffset + 8 + payload.Length];
		Encoding.ASCII.GetBytes("DXBC").CopyTo(dxbc, 0);
		BinaryPrimitives.WriteInt32LittleEndian(dxbc.AsSpan(24), dxbc.Length);
		BinaryPrimitives.WriteInt32LittleEndian(dxbc.AsSpan(28), 1);
		BinaryPrimitives.WriteInt32LittleEndian(dxbc.AsSpan(32), chunkOffset);
		Encoding.ASCII.GetBytes("ISGN").CopyTo(dxbc, chunkOffset);
		BinaryPrimitives.WriteInt32LittleEndian(dxbc.AsSpan(chunkOffset + 4), payload.Length);
		payload.CopyTo(dxbc, chunkOffset + 8);

		DxbcShader.InputElement input = Assert.Single(DxbcShader.ReadInputs(dxbc));
		Assert.Equal("SV_Position", input.Semantic);
		Assert.Equal(0, input.Index);
		Assert.Equal(3u, input.ComponentType);
		Assert.Equal(0, input.Register);
		Assert.Equal((byte)0x03, input.Mask);
	}
}
