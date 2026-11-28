using IslandEditor.Rendering;
using IslandEditor.Viewer;
using Xunit;

namespace IslandEditor.Tests;

public class ShaderSourcesTests
{
	[Theory]
	[InlineData("Terrain.hlsl", new[] { "VSMain", "PSMain", "PSBake", "SkyVS", "SkyPS" })]
	[InlineData("Prop.hlsl", new[] { "PropVS", "PropPS" })]
	[InlineData("Post.hlsl", new[] { "PostVS", "PSBright", "PSBlurHorizontal", "PSBlurVertical", "PSBlurHorizontalWide", "PSBlurVerticalWide", "PSCombine" })]
	[InlineData("Text.hlsl", new[] { "TextVS", "TextPS", "TextBackgroundPS" })]
	public void EmbeddedShaderLoadsWithEntryPoints(string file, string[] entryPoints)
	{
		string source = ShaderSources.Load(file);
		Assert.False(string.IsNullOrWhiteSpace(source));
		Assert.DoesNotContain('\r', source);
		Assert.All(source, c => Assert.True(c < 128, $"non-ASCII char U+{(int)c:X4} in {file}"));
		foreach (string entry in entryPoints)
		{
			Assert.Matches(@"\b" + entry + @"\s*\(", source);
		}
	}

	[Fact]
	public void MissingResourceThrowsWithName()
	{
		InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() => ShaderSources.Load("Missing.hlsl"));
		Assert.Contains("Missing.hlsl", ex.Message);
	}
}
