using System.Numerics;
using IslandEditor.Viewer.Passes;

using IslandEditor.Rendering.Passes;

namespace IslandEditor.Tests;

/// <summary>bAllowCull is the inverse of the .prp's AlwaysVisible in both callers of 0x141e50380.</summary>
public class PropCullerAlwaysVisibleTests
{
	private static PropCuller Culler() => new(100f, 1f, 12f, 1f, 1000, distanceCullsEnabled: true);

	[Fact]
	public void An_always_visible_prop_survives_both_culls()
	{
		Vector3 far = new(5000f, 0f, 0f);

		Assert.Equal(PropCuller.Verdict.CulledByDistance, Culler().Classify(far, Vector3.Zero, 0, 1f, 1f));
		Assert.Equal(PropCuller.Verdict.Draw, Culler().Classify(far, Vector3.Zero, 0, 1f, 1f, alwaysVisible: true));
	}
}
