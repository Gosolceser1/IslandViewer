using IslandEditor.Core.Data;

namespace IslandEditor.Tests;

/// <summary>The packed normal and tangent are read through GetColor's bgra swizzle (functions.fxh:153-160).</summary>
public class NuggetVertexChannelOrderTests
{
	[Fact]
	public void First_byte_is_z_and_third_byte_is_x()
	{
		byte[] vertex = new byte[NuggetVertexCodec.Stride];
		// Normal bytes: z = 255 (+1), y = 127 (about 0), x = 0 (-1).
		vertex[8] = 255;
		vertex[9] = 127;
		vertex[10] = 0;
		// Tangent bytes: z = 0 (-1), y = 127 (about 0), x = 255 (+1).
		vertex[12] = 0;
		vertex[13] = 127;
		vertex[14] = 255;

		NuggetVertex decoded = NuggetVertexCodec.Decode(vertex, 0.03125f);

		Assert.True(decoded.Normal.X < -0.7f && decoded.Normal.Z > 0.7f);
		Assert.True(decoded.Tangent.X > 0.7f && decoded.Tangent.Z < -0.7f);
	}
}
