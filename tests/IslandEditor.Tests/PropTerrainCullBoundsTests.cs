using IslandEditor.Viewer.Passes;

using IslandEditor.Rendering;
using IslandEditor.Rendering.Passes;

namespace IslandEditor.Tests;

/// <summary>The visibility sphere of a prop the vertex shader moves onto the terrain.</summary>
public class PropTerrainCullBoundsTests
{
	[Fact]
	public void A_prop_stored_at_zero_on_a_plateau_moves_to_the_plateau()
	{
		float[] heights = Enumerable.Repeat(40f, 16).ToArray();

		PropTerrainCullBounds.Adjustment result = PropTerrainCullBounds.Evaluate(heights, 4, 4, 2f, 1f, 1f, 0.5f, 0f);

		Assert.Equal(40f, result.CenterOffsetY);
		Assert.Equal(0f, result.ExtraRadius);
	}

	[Fact]
	public void Relief_under_the_sphere_grows_the_radius_to_cover_both_extremes()
	{
		float[] heights = [10f, 10f, 30f, 30f];

		PropTerrainCullBounds.Adjustment result = PropTerrainCullBounds.Evaluate(heights, 2, 2, 1f, 0.5f, 0.5f, 1f, 5f);

		Assert.Equal(15f, result.CenterOffsetY);
		Assert.Equal(10f, result.ExtraRadius);
	}

	[Fact]
	public void A_sphere_outside_the_map_reads_the_edge()
	{
		float[] heights = [1f, 2f, 3f, 4f];

		PropTerrainCullBounds.Adjustment result = PropTerrainCullBounds.Evaluate(heights, 2, 2, 1f, 50f, 50f, 1f, 0f);

		Assert.Equal(4f, result.CenterOffsetY);
	}
}
