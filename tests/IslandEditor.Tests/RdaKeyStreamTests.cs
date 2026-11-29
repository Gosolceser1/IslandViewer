using IslandEditor.Formats.Archive;

using Xunit;

namespace IslandEditor.Tests;

/// <summary>
/// The RDA key stream must stay the engine's MSVC <c>rand()</c> stream. The engine seeds
/// <c>srand(0x71C71C71)</c> inside <c>sub_14006ba80</c> (<c>0x14006ba80</c>) and XORs each u16 with
/// <c>rand()</c>, where <c>rand</c> is <c>0x1443f7aac</c>: <c>state = state*0x343FD + 0x269EC3</c>,
/// <c>(state&gt;&gt;16) &amp; 0x7FFF</c> (<c>0x1443f7ab5..0x1443f7ace</c>), and <c>srand</c> is
/// <c>0x1443f7ad8</c> storing the seed at TLS+0x28. The expected words were computed independently in
/// PowerShell from those three constants; they are the first eight words an encrypted archive block uses.
/// docs/anno1800/ANNO1800-01-CONTAINERS-FILEDB.md §2.9.
/// </summary>
public class RdaKeyStreamTests
{
	// Words: 0x63B2 0x19F1 0x3921 0x23F7 0x1FB2 0x777C 0x501C 0x2374, little-endian in the stream.
	private static readonly byte[] EngineWords =
	[
		0xB2, 0x63, 0xF1, 0x19, 0x21, 0x39, 0xF7, 0x23,
		0xB2, 0x1F, 0x7C, 0x77, 0x1C, 0x50, 0x74, 0x23,
	];

	[Fact]
	public void Apply_XorZeroBuffer_ProducesTheEngineStream()
	{
		byte[] data = new byte[16];

		RdaKeyStream.Apply(data);

		Assert.Equal(EngineWords, data);
	}

	[Fact]
	public void Apply_LeavesTheOddTrailingByteUntouched()
	{
		byte[] data = [0xFF, 0x00, 0x7A];

		RdaKeyStream.Apply(data);

		// word 0 = 0x00FF ^ 0x63B2 = 0x634D, byte 2 is below size/2 and stays as it was.
		Assert.Equal(new byte[] { 0x4D, 0x63, 0x7A }, data);
	}

	[Fact]
	public void Apply_RestartsFromTheSeedOnEveryCall()
	{
		byte[] first = new byte[8];
		byte[] second = new byte[8];

		RdaKeyStream.Apply(first);
		RdaKeyStream.Apply(second);

		Assert.Equal(first, second);
		Assert.Equal(EngineWords[..8], first);
	}
}
