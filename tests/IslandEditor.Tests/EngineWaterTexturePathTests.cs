using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>
/// The per-game engine-water-texture path rule (<see cref="EngineWaterTextures.ReadForGame"/>).
///
/// <para>
/// Anno 1800 names a texture by the name its exe holds and the manager resolves it with the
/// <c>&lt;stem&gt;_0.dds</c> rule (<c>EngineTextureName</c>, Anno1800.exe <c>FUN_141ec11f0</c>).
/// Anno117.exe holds no <c>_%u.dds</c> format string, so that rule is not established for 117: the
/// 117 profile stores the archive path the game ships and the viewer reads it directly. These tests
/// pin both halves, because applying the 1800 rule to a 117 miss would read a file the 117 engine
/// never opens.
/// </para>
/// </summary>
public sealed class EngineWaterTexturePathTests
{
	[Fact]
	public void Anno1800EngineNameResolvesByTheMip0Rule()
	{
		Dictionary<string, byte[]> files = new(StringComparer.OrdinalIgnoreCase)
		{
			["data/graphics/effects/water/foam01_0.dds"] = [1, 2, 3],
		};

		byte[]? bytes = EngineWaterTextures.ReadForGame(
			path => files.TryGetValue(path, out byte[]? value) ? value : null,
			EngineWaterTextures.Foam,
			// 1800's profile row is the engine name itself.
			EngineWaterTextures.Foam.Path,
			out string resolved);

		Assert.NotNull(bytes);
		Assert.Equal("data/graphics/effects/water/foam01_0.dds", resolved);
	}

	[Fact]
	public void Anno117ProfilePathIsReadDirectly()
	{
		const string shipped = "data/base/graphics/engine/water/foam01_0.dds";
		Dictionary<string, byte[]> files = new(StringComparer.OrdinalIgnoreCase)
		{
			[shipped] = [4, 5, 6],
		};

		byte[]? bytes = EngineWaterTextures.ReadForGame(
			path => files.TryGetValue(path, out byte[]? value) ? value : null,
			EngineWaterTextures.Foam,
			shipped,
			out string resolved);

		Assert.NotNull(bytes);
		Assert.Equal(shipped, resolved);
	}

	[Fact]
	public void Anno117MissDoesNotFallBackToTheAnno1800Mip0Rule()
	{
		const string shipped = "data/base/graphics/engine/water/foam01_0.dds";
		// A file the 1800 rule would derive from the 117 path. The 117 engine never opens it, so the
		// resolver must report the miss instead of reading it.
		Dictionary<string, byte[]> files = new(StringComparer.OrdinalIgnoreCase)
		{
			["data/base/graphics/engine/water/foam01_0_0.dds"] = [7, 8, 9],
		};

		byte[]? bytes = EngineWaterTextures.ReadForGame(
			path => files.TryGetValue(path, out byte[]? value) ? value : null,
			EngineWaterTextures.Foam,
			shipped,
			out string resolved);

		Assert.Null(bytes);
		Assert.Equal(shipped, resolved);
	}
}
