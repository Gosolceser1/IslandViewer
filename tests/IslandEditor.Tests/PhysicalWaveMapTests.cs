using IslandEditor.Core.Games;
using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>
/// The surf-simulation window per game. 1800: 2048² over 256 m, dispatch 256×256 (both 1800 captures'
/// dispatch). 117: 1440² over 180 m, dispatch 180×180 — the capture's <c>cSettings1</c> is exactly
/// 1/1440 and <c>cSettings0.zw</c> is (180, 180). Both keep the 0.125 m texel the captured origins sit
/// on, so only the window size differs.
/// </summary>
public sealed class PhysicalWaveMapTests
{
	[Fact]
	public void GamesShipDifferentSurfWindows()
	{
		Assert.Equal(2048, PhysicalWaveMap.Anno1800.MapSize);
		Assert.Equal(256f, PhysicalWaveMap.Anno1800.WorldSize);
		Assert.Equal(256, PhysicalWaveMap.Anno1800.ThreadGroups);
		Assert.Equal(1440, PhysicalWaveMap.Anno117.MapSize);
		Assert.Equal(180f, PhysicalWaveMap.Anno117.WorldSize);
		Assert.Equal(180, PhysicalWaveMap.Anno117.ThreadGroups);
		Assert.Same(PhysicalWaveMap.Anno1800, PhysicalWaveMap.For(GameId.Anno1800));
		Assert.Same(PhysicalWaveMap.Anno117, PhysicalWaveMap.For(GameId.Anno117));
	}

	[Fact]
	public void BothGamesUseTheSameTexelAndMatchTheCapturedSettings()
	{
		Assert.Equal(0.125f, PhysicalWaveMap.Anno1800.Texel, 6);
		Assert.Equal(0.125f, PhysicalWaveMap.Anno117.Texel, 6);
		// The surf shader's cSettings1.zw is 1/map edge (the pass writes 1/MapSize); 117's capture is
		// exactly 1/1440, 1800's map is 2048.
		Assert.Equal(1f / 1440f, 1f / PhysicalWaveMap.Anno117.MapSize, 8);
		Assert.Equal(1f / 2048f, 1f / PhysicalWaveMap.Anno1800.MapSize, 8);
		// The ocean block's cPhysicalWaves.z is 1/world size: 1/256 on 1800 (captured); 117's world
		// size is inferred from the 0.125 m texel x 1440 texels = 180 m.
		Assert.Equal(1f / 256f, PhysicalWaveMap.Anno1800.InverseWorldSize, 8);
		Assert.Equal(1f / 180f, PhysicalWaveMap.Anno117.InverseWorldSize, 8);
		Assert.Equal(2048 * 2048 * 8, PhysicalWaveMap.Anno1800.MapBytes);
		Assert.Equal(1440 * 1440 * 8, PhysicalWaveMap.Anno117.MapBytes);
	}

	[Fact]
	public void DispatchCoversTheWholeMapInEightByEightGroups()
	{
		foreach (PhysicalWaveMap map in new[] { PhysicalWaveMap.Anno1800, PhysicalWaveMap.Anno117 })
		{
			Assert.Equal(map.MapSize, map.ThreadGroups * 8);
		}
	}
}
