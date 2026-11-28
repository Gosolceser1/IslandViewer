using System.Numerics;
using IslandEditor.Viewer.Passes;

using IslandEditor.Rendering;
using IslandEditor.Rendering.Passes;

namespace IslandEditor.Tests;

/// <summary>Mesh level rules of 0x141e7ec90, 0x141e50380 and the caller at 0x141d82e70.</summary>
public class PropLodTests
{
	private static readonly float[] UltraHighSquared = [30f * 30f, 60f * 60f, 100f * 100f, 200f * 200f, 600f * 600f];

	[Theory]
	[InlineData("data/x/tree_lod0.rdm", 2, "data/x/tree_lod2.rdm")]
	[InlineData("data/x/tree_lod0_lod0.rdm", 1, "data/x/tree_lod0_lod1.rdm")]
	[InlineData("data/x/tree.rdm", 1, null)]
	[InlineData("data/x/tree_lod1.rdm", 2, null)]
	public void Level_paths_follow_the_lod0_marker(string path, int level, string? expected)
	{
		Assert.Equal(expected, PropLod.LevelPath(path, level));
	}

	[Theory]
	[InlineData(0f, 0)]
	[InlineData(29.9f, 0)]
	[InlineData(30f, 1)]
	[InlineData(199f, 3)]
	[InlineData(599f, 4)]
	[InlineData(600f, 5)]
	public void A_distance_selects_the_first_larger_threshold(float distance, int level)
	{
		Assert.Equal(level, PropLod.Select(UltraHighSquared, distance * distance, allowCull: true));
	}

	[Fact]
	public void Without_culling_the_last_level_is_kept()
	{
		Assert.Equal(4, PropLod.Select(UltraHighSquared, 1e9f, allowCull: false));
	}

	[Fact]
	public void A_zero_width_level_is_skipped()
	{
		float[] low = [0f, 0f, 1600f, 12100f, 140625f];

		Assert.Equal(2, PropLod.Select(low, 0f, allowCull: true));
	}

	[Fact]
	public void The_nearest_shipped_level_at_or_below_draws()
	{
		Assert.Equal(1, PropLod.NearestShipped(4, level => level <= 1));
		Assert.Equal(3, PropLod.NearestShipped(3, _ => true));
		Assert.Equal(5, PropLod.NearestShipped(5, _ => true));
		Assert.Equal(2, PropLod.NearestShipped(2, level => level == 4));
	}

	[Fact]
	public void A_level_change_draws_both_levels_with_one_timer()
	{
		PropFadeState state = new(1);
		Vector3 at = new(10f, 0f, 20f);
		state.Update(0, 0, at, 100f, 1, 16);

		PropFadeState.Result result = state.Update(0, 2, at, 100f, 2, 16);

		Assert.True(result.Fading && result.FadeIn);
		Assert.Equal(2, result.Level);
		Assert.Equal(0, result.Outgoing);
	}
}
