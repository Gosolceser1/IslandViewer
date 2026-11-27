using System.Numerics;
using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>
/// Anno 117's terrain refinement predicate (<c>FUN_1423ed940</c> / <c>FUN_1423eeef0</c>): accept at
/// <c>P &lt;= 1.0</c> (or the floor level), split only at <c>P &gt;= 2.0</c>, keep the current level
/// between the two. These are the two instructions at <c>0x1423ee4c8</c> and <c>0x1423ee4dd</c>; the
/// tests pin the thresholds and the deadband so a later edit cannot quietly turn 117 back into 1800's
/// single-threshold quadtree.
/// </summary>
public sealed class TerrainRefinement117Tests
{
	/// <summary>Two levels (1 = coarse root over 2 WS, 0 = fine over 1 WS), flat at sea level.</summary>
	private static TerrainNodeSelection.HeightBounds FlatBounds()
	{
		float[] min = [0f, 0f, 0f, 0f];
		float[] max = [0f, 0f, 0f, 0f];
		return new TerrainNodeSelection.HeightBounds
		{
			FinestLevel = 0,
			CoarsestLevel = 1,
			NodeSize = new Dictionary<int, int> { [0] = 1, [1] = 2 },
			Grid = new Dictionary<int, (int Nx, int Nz, float[] Min, float[] Max)>
			{
				[0] = (2, 2, min, max),
				[1] = (1, 1, [0f], [0f]),
			},
			Source = "test",
		};
	}

	/// <summary>The flat scene camera the tests share: 99 WS above the root node's box.</summary>
	private static readonly Vector3 Far = new(1f, 100f, 1f);

	/// <summary>
	/// Runs one selection with the metric scaled to <paramref name="targetP"/>. <c>K</c> is a free
	/// parameter of the metric, so choosing it is how the test places P exactly in a band.
	/// </summary>
	private static TerrainNodeSelection117.Result SelectAt(float targetP)
	{
		// P = nodeSize / (d * 2tan(fov/2)) / K for the root (nodeSize 2, d 99, fov 1.0 rad).
		const float twoTan = 1.0926046f;
		float k = 2f / (99f * twoTan) / targetP;
		return TerrainNodeSelection117.Select(FlatBounds(), Far, Vector3.UnitY, 1f, k, new Vector4[6], (_, _, _) => true);
	}

	[Fact]
	public void BelowTheAcceptThresholdTheNodeIsAccepted()
	{
		TerrainNodeSelection117.Result result = SelectAt(0.5f);
		Assert.Equal(1, result.Accepted);
		Assert.Equal(0, result.Kept);
		Assert.Equal(0, result.Split);
		Assert.Single(result.Nodes);
		Assert.Equal(1, result.Nodes[0].Level);
	}

	[Fact]
	public void BetweenTheTwoThresholdsTheNodeKeepsItsLevel()
	{
		TerrainNodeSelection117.Result result = SelectAt(1.5f);
		Assert.Equal(0, result.Accepted);
		Assert.Equal(1, result.Kept);
		Assert.Equal(0, result.Split);
		Assert.Single(result.Nodes);
		Assert.Equal(1, result.Nodes[0].Level);
	}

	[Fact]
	public void JustBelowTheSplitThresholdTheNodeStillKeepsItsLevel()
	{
		TerrainNodeSelection117.Result result = SelectAt(1.999f);
		Assert.Equal(0, result.Split);
		Assert.Single(result.Nodes);
	}

	[Fact]
	public void AtOrAboveTheSplitThresholdTheNodeIsSplitIntoFourChildren()
	{
		TerrainNodeSelection117.Result result = SelectAt(2.001f);
		Assert.Equal(1, result.Split);
		Assert.Equal(4, result.Nodes.Count);
		Assert.All(result.Nodes, node => Assert.Equal(0, node.Level));
		// The children are at the floor level, which the accept arm takes regardless of P.
		Assert.Equal(4, result.Accepted);
		Assert.Equal(0, result.Kept);
	}

	/// <summary>
	/// The thresholds are the two decoded constants: <c>0x14638c4c8</c> = 1.0f and
	/// <c>0x14638c830</c> = 2.0f. 1800 has one threshold at 1.0, so this pair is what keeps the games
	/// apart.
	/// </summary>
	[Fact]
	public void TheTwoThresholdsAreOneAndTwo()
	{
		Assert.Equal(1.0f, TerrainNodeSelection117.AcceptThreshold);
		Assert.Equal(2.0f, TerrainNodeSelection117.SplitThreshold);
		Assert.NotEqual(TerrainNodeSelection117.SplitThreshold, TerrainNodeSelection117.AcceptThreshold);
	}

	/// <summary>
	/// <c>K = 2^bias · 512 / min(hEff, 1200)</c>: <c>1423ef1d8 VMINSS XMM1,XMM7,[0x14638cde8]</c> caps
	/// the height, so a 720-high viewport keeps 720 and a 2000-high one is capped at 1200. Anno 1800's
	/// own <c>GetTerrainLodPixelScale 0x141de3b60</c> caps identically (<c>141de3bd4 COMISS XMM0,XMM6</c>
	/// / <c>141de3bd7 JA</c> away from <c>141de3bd9 MOVAPS XMM6,XMM0</c>, i.e. the move runs when
	/// hEff &gt;= 1200), so both games now produce the same K. The games differ in the refinement
	/// predicate (1.0 split vs the 1.0/2.0 deadband), not in this constant. 1800 floored here until
	/// 2026-11-15, which made its terrain refine 1.67× more eagerly than the game at 720 high.
	/// </summary>
	[Fact]
	public void ThePixelScaleCapsTheHeightInsteadOfFlooringIt()
	{
		float small = TerrainNodeSelection117.PixelScale(1280, 720, 1.55f, -0.3f);
		float tall = TerrainNodeSelection117.PixelScale(3816, 2000, 1.55f, -0.3f);
		Assert.Equal(MathF.Pow(2f, -0.3f) * 512f / 720f, small, 5);
		Assert.Equal(MathF.Pow(2f, -0.3f) * 512f / 1200f, tall, 5);
		// A taller viewport makes K smaller, so P larger: the rule refines further, up to the cap.
		Assert.True(tall < small);
		// 1800 caps too, so the same camera gives the same K in both games: a 720-high viewport keeps
		// 720 (no floor to 1200) and a 2000-high one is capped at 1200.
		Assert.Equal(small, TerrainNodeSelection.PixelScale(1280, 720, 1.55f, -0.3f), 5);
		Assert.Equal(tall, TerrainNodeSelection.PixelScale(3816, 2000, 1.55f, -0.3f), 5);
		// What separates the games is the predicate: one threshold for 1800, a deadband for 117.
		Assert.NotEqual(TerrainNodeSelection117.SplitThreshold, TerrainNodeSelection117.AcceptThreshold);
	}

	/// <summary>
	/// The metric is <c>nodeSize / (max(0.001, d) · 2tan(fov/2)) / K</c>; the 0.001 floor
	/// (<c>0x14638bfbc</c>) keeps a node the camera sits inside from dividing by zero.
	/// </summary>
	[Fact]
	public void TheDistanceIsFlooredAtOneThousandth()
	{
		float atZero = TerrainNodeSelection117.Metric(4f, 0f, 1f, 1f);
		float atFloor = TerrainNodeSelection117.Metric(4f, TerrainNodeSelection117.DistanceFloor, 1f, 1f);
		Assert.Equal(atFloor, atZero, 5);
		Assert.True(float.IsFinite(atZero));
		Assert.Equal(4f / (0.001f * 2f * MathF.Tan(0.5f)), atZero, 2);
	}
}
