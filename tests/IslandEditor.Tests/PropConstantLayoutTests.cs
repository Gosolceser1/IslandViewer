using IslandEditor.Viewer.Passes;
using Xunit;

using IslandEditor.Rendering;
using IslandEditor.Rendering.Passes;

namespace IslandEditor.Tests;

public class PropConstantLayoutTests
{
	[Theory]
	[InlineData(false, false, false, 0f)]
	[InlineData(true, false, false, 1f)]
	[InlineData(false, true, false, 2f)]
	[InlineData(false, false, true, 4f)]
	[InlineData(true, true, true, 7f)]
	public void TextureFlagsAreIndependentBits(bool diffuse, bool metallic, bool glow, float expected)
	{
		Assert.Equal(expected, PropConstantLayout.EncodeTextureFlags(diffuse, metallic, glow));
	}
}
