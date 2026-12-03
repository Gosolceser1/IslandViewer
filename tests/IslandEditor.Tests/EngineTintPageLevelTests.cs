using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>
/// Anno 1800 tint page lookup (sub_141dceec0 level widths, sub_141dcfe00 node -> level), on the numbers of a 384 WS island
/// (ggj_l_01: GridWidth/Height 12288, NodeSize 32, TintPageSize 512).
/// </summary>
public class EngineTintPageLevelTests
{
	[Fact]
	public void LevelWidthsHalveWithCeiling()
	{
		Assert.Equal([24, 12, 6, 3, 2, 1], EngineTintPageLevel.LevelWidths(12288, 512));
		Assert.Equal([48, 24, 12, 6, 3, 2, 1], EngineTintPageLevel.LevelWidths(24576, 512));
	}

	[Theory]
	[InlineData(0, 0)]
	[InlineData(2, 0)]
	[InlineData(4, 0)]
	[InlineData(5, 1)]
	[InlineData(6, 2)]
	[InlineData(7, 3)]
	[InlineData(8, 4)]
	[InlineData(9, 5)]
	public void NodeLevelPicksTheFirstLevelNoWiderThanItsNodeCount(int nodeLevel, int tintLevel)
	{
		Assert.Equal(tintLevel, EngineTintPageLevel.ForNode(nodeLevel, 12288, 12288, 32, 512));
	}
}
