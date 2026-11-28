using System.Numerics;
using IslandEditor.Viewer.Passes;

using IslandEditor.Rendering;
using IslandEditor.Rendering.Passes;

namespace IslandEditor.Tests;

/// <summary>The instance fade state machine of 0x141d82d40.</summary>
public class PropFadeStateTests
{
	private static readonly Vector3 At = new(10f, 0f, 20f);

	[Fact]
	public void First_sight_does_not_fade()
	{
		PropFadeState.Result result = new PropFadeState(1).Update(0, 0, At, 100f, 1, 16);

		Assert.True(result.Draw);
		Assert.False(result.Fading);
	}

	[Fact]
	public void A_cull_dissolves_out_and_then_stops_drawing()
	{
		PropFadeState state = new(1);
		state.Update(0, 0, At, 100f, 1, 16);

		PropFadeState.Result fading = state.Update(0, 5, At, 100f, 2, 16);
		Assert.True(fading.Draw && fading.Fading && !fading.FadeIn);

		PropFadeState.Result last = fading;
		for (uint frame = 3; frame < 100; frame++)
		{
			last = state.Update(0, 5, At, 100f, frame, 16);
		}
		Assert.False(last.Draw);
		Assert.False(last.Fading);
	}

	[Fact]
	public void An_instance_that_missed_a_frame_snaps()
	{
		PropFadeState state = new(1);
		state.Update(0, 0, At, 100f, 1, 16);

		PropFadeState.Result result = state.Update(0, 5, At, 100f, 5, 16);

		Assert.False(result.Draw);
		Assert.False(result.Fading);
	}

	[Fact]
	public void Start_timer_stays_in_the_stagger_range_without_a_distance_change()
	{
		Assert.InRange(PropFadeState.StartTimer(At, 100f, 100f), 0, 599);
		Assert.Equal(PropFadeState.FadeMilliseconds, PropFadeState.StartTimer(At, 100f, 0f));
	}
}
