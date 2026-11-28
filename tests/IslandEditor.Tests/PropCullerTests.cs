using System.Numerics;
using IslandEditor.Viewer.Passes;

using IslandEditor.Rendering.Passes;

namespace IslandEditor.Tests;

/// <summary>
/// The engine's prop distance and screen-size cull (renderer.c 270408-270434, 85370-85378): which
/// instances survive at a given range, by prop type, and that a screenshot keeps every instance.
/// </summary>
public class PropCullerTests
{
	private static readonly Vector3 Camera = Vector3.Zero;

	private static PropCuller Culler(float viewDistance = 100f, float fade = 1f, float minPixels = 0f, bool enabled = true) =>
		new(viewDistance, fade, minPixels, verticalFov: MathF.PI / 2f, viewportHeight: 1000, distanceCullsEnabled: enabled);

	[Fact]
	public void A_prop_inside_the_view_distance_is_drawn()
	{
		Assert.Equal(PropCuller.Verdict.Draw, Culler().Classify(new Vector3(50, 0, 0), Camera, propType: 0, worldExtent: 1f, instanceScale: 1f));
	}

	[Fact]
	public void A_prop_beyond_the_view_distance_is_culled()
	{
		Assert.Equal(PropCuller.Verdict.CulledByDistance, Culler().Classify(new Vector3(150, 0, 0), Camera, 0, 1f, 1f));
	}

	[Fact]
	public void Decal_detail_is_culled_240_times_sooner_in_squared_distance()
	{
		// sqrt(100^2 / 240) = 6.45: a decal at 7 units is already past the scaled limit.
		Assert.Equal(PropCuller.Verdict.CulledByDistance, Culler().Classify(new Vector3(7, 0, 0), Camera, PropCuller.DecalDetailType, 1f, 1f));
		Assert.Equal(PropCuller.Verdict.Draw, Culler().Classify(new Vector3(6, 0, 0), Camera, PropCuller.DecalDetailType, 1f, 1f));
	}

	[Theory]
	[InlineData("data/graphics/props/terrain_props/vegetation/grass/a.prp", 0)]
	[InlineData("data/graphics/props/terrain_props/vegetation/bushes/a.prp", 1)]
	[InlineData("data/graphics/props/terrain_props/vegetation/trees/moderate/a.prp", 2)]
	[InlineData("data/graphics/props/terrain_props/rocks/rocks_moderate/a.prp", 3)]
	[InlineData("data/graphics/props/quay/a.prp", 4)]
	[InlineData("data/graphics/props/terrain_props/vegetation/water/a.prp", 5)]
	[InlineData("data/graphics/props/storage/a.prp", PropCuller.NoCategory)]
	[InlineData("data/graphics/props/trees/grass/a.prp", 0)]
	[InlineData("Data/Graphics/Props/Trees/A.prp", 2)]
	public void The_category_is_the_first_table_name_in_the_path(string path, int category)
	{
		Assert.Equal(category, PropCuller.CategoryOf(path));
	}

	[Theory]
	[InlineData(0)]
	[InlineData(1)]
	[InlineData(4)]
	[InlineData(5)]
	[InlineData(PropCuller.NoCategory)]
	public void Other_props_scale_by_the_fade_multiplier(int category)
	{
		// fade 4 -> limit 100 / sqrt(4) = 50.
		Assert.Equal(PropCuller.Verdict.CulledByDistance, Culler(fade: 4f).Classify(new Vector3(60, 0, 0), Camera, 1, 1f, 1f, category: category));
		Assert.Equal(PropCuller.Verdict.Draw, Culler(fade: 4f).Classify(new Vector3(40, 0, 0), Camera, 1, 1f, 1f, category: category));
	}

	[Theory]
	[InlineData(2)]
	[InlineData(3)]
	[InlineData(PropCuller.NotAProp)]
	public void Trees_rocks_and_cfg_models_keep_the_raw_distance(int category)
	{
		Assert.Equal(PropCuller.Verdict.Draw, Culler(fade: 4f).Classify(new Vector3(90, 0, 0), Camera, 1, 1f, 1f, category: category));
	}

	[Fact]
	public void A_quay_prop_is_never_culled_by_screen_size()
	{
		Assert.Equal(PropCuller.Verdict.Draw, Culler(minPixels: 1000f).Classify(new Vector3(40, 0, 0), Camera, 1, 1f, 1f, category: 4));
	}

	[Fact]
	public void A_prop_smaller_than_the_minimum_pixels_is_culled()
	{
		// fov 90 deg -> tan 1; 1 unit at 50 units on a 1000 px viewport = 1 / 50 * 500 = 10 px.
		Assert.Equal(PropCuller.Verdict.CulledByScreenSize, Culler(minPixels: 12f).Classify(new Vector3(50, 0, 0), Camera, 0, 1f, 1f));
		Assert.Equal(PropCuller.Verdict.Draw, Culler(minPixels: 8f).Classify(new Vector3(50, 0, 0), Camera, 0, 1f, 1f));
	}

	[Fact]
	public void A_screenshot_keeps_every_prop()
	{
		Assert.Equal(PropCuller.Verdict.Draw, Culler(minPixels: 1000f, enabled: false).Classify(new Vector3(5000, 0, 0), Camera, 0, 1f, 1f));
	}
}
