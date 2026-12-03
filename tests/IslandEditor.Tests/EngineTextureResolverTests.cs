using IslandEditor.Core.Games;

namespace IslandEditor.Tests;

/// <summary>
/// Anno 1800 texture resolver rules (EngineTextureResolver; decoded from Anno1800.exe sub_141ebca50 / sub_141ec11f0 /
/// sub_141ec1750 / sub_141c35170) on synthetic file sets, and the Anno 117 not-traced label.
/// </summary>
public sealed class EngineTextureResolverTests
{
	private static Func<string, bool> Ships(params string[] files)
	{
		HashSet<string> set = new(files, StringComparer.OrdinalIgnoreCase);
		return set.Contains;
	}

	[Fact]
	public void NamedFileShipsIsOpenedAsIs()
	{
		TextureResolution r = EngineTextureResolver.Resolve(GameId.Anno1800, @"\Data\Graphics\a.dds", Ships("data/graphics/a.dds"));
		Assert.Equal(TextureResolutionStatus.AsNamed, r.Status);
		Assert.Equal("data/graphics/a.dds", r.Path);
	}

	[Theory]
	[InlineData(0, 0)] // High
	[InlineData(1, 1)] // Medium
	[InlineData(2, 2)] // Low
	public void SplitSliceFollowsTheQualityIndex(int qualityIndex, int expectedSlice)
	{
		TextureResolution r = EngineTextureResolver.Resolve(GameId.Anno1800, "data/x/foam.psd", Ships("data/x/foam_0.dds", "data/x/foam_1.dds", "data/x/foam_2.dds"), qualityIndex);
		Assert.Equal(TextureResolutionStatus.Split, r.Status);
		Assert.Equal($"data/x/foam_{expectedSlice}.dds", r.Path);
	}

	[Fact]
	public void MissingSliceStepsToTheNextFinerOne()
	{
		TextureResolution r = EngineTextureResolver.Resolve(GameId.Anno1800, "data/x/foam.psd", Ships("data/x/foam_0.dds"), 2);
		Assert.Equal("data/x/foam_0.dds", r.Path);
	}

	[Fact]
	public void SliceNamesAreRejected()
	{
		TextureResolution r = EngineTextureResolver.Resolve(GameId.Anno1800, "data/x/foam_1.dds", Ships("data/x/foam_1.dds"));
		Assert.Equal(TextureResolutionStatus.Rejected, r.Status);
		Assert.Null(r.Path);
	}

	[Fact]
	public void NothingShippingIsTheEngineFallback()
	{
		TextureResolution r = EngineTextureResolver.Resolve(GameId.Anno1800, "data/x/missing.png", Ships("data/x/foam_0.dds"));
		Assert.Equal(TextureResolutionStatus.Fallback, r.Status);
		Assert.Null(r.Path);
	}

	[Fact]
	public void Anno117IsLabelledNotTraced()
	{
		TextureResolution r = EngineTextureResolver.Resolve(GameId.Anno117, "data/x/foam.psd", Ships("data/x/foam_0.dds"));
		Assert.Equal(TextureResolutionStatus.NotTraced, r.Status);
		Assert.Contains("INFERRED", r.Trace);
	}
}
