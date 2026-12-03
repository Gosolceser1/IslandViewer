namespace IslandEditor.Viewer.Clusters;

/// <summary>
/// The three shipped distance-cluster settings plus the two octree constants, read from the game's
/// own <c>enginesettings/default.xml</c> through <see cref="EngineQualitySettings"/>.
///
/// <para>
/// The engine keeps them in <c>CEngineSettings</c> at <c>+0xa0</c> (ClusterStartDistance),
/// <c>+0xa8</c> (ClusterViewDistance) and <c>+0xb4</c> (DClusterCacheSizeFactor), written by the
/// QualityLevel reader <c>0x141c72190</c> together with their squares at <c>+0xa4</c> / <c>+0xac</c>
/// (ENGINE-1800.md "Distance clusters: settings and per-node decision"). The two octree constants are
/// the tree constructor's arguments: <c>FUN_141d10490(tree, kind, cell, ext)</c> called from
/// <c>0x141dbd52f</c> with <c>cell = [0x14550dcc8] = 16.0</c> and <c>ext = [0x14550df6c] = 4096.0</c>.
/// </para>
///
/// <para>
/// Nothing here is typed in: a missing element keeps the accessor's neutral and the caller prints
/// the omission. The budget is the engine's own product, <c>factor x 50 MiB</c>
/// (<c>FUN_141d12360</c>: <c>[g_1462bc5e8+0xb4] * 52,428,800</c>).
/// </para>
/// </summary>
internal readonly record struct ClusterSettings(
	float StartDistance,
	float ViewDistance,
	float CacheFactor,
	int Tier,
	bool FromShippedDocument)
{
	/// <summary><c>tree+0x48</c>: the level-0 cell size in metres (<c>[0x14550dcc8] = 16.0</c>).</summary>
	public static float CellSizeMetres => IslandEditor.Core.Games.EngineConstant.Float(0x14550dcc8, "ClusterCellSize");

	/// <summary><c>tree+0x4c</c>: the accepted position extent (<c>[0x14550df6c] = 4096.0</c>).</summary>
	public static float ExtentMetres => IslandEditor.Core.Games.EngineConstant.Float(0x14550df6c, "ClusterExtent");

	/// <summary>50 MiB, the multiplier <c>FUN_141d12360</c> applies to <c>DClusterCacheSizeFactor</c>.</summary>
	public const long BudgetUnitBytes = 52_428_800;

	/// <summary>The level of the root node: 4096 m extent / 16 m cells = 2^8.</summary>
	public const int RootLevel = 8;

	/// <summary>The build gate's headroom: <c>[g_1462bc788+0x1bc] + 0x200000 &lt; budget</c>.</summary>
	public const long BuildHeadroomBytes = 0x200000;

	/// <summary>The per-walk build cap (<c>if (0x13 &lt; i) break</c>).</summary>
	public const int BuildsPerWalk = 20;

	public float StartSquared => StartDistance * StartDistance;

	public float ViewSquared => ViewDistance * ViewDistance;

	public long BudgetBytes => (long)(CacheFactor * BudgetUnitBytes);

	/// <summary>True when a distance can take part in the cluster decision at all.</summary>
	public bool Enabled => float.IsFinite(StartDistance) && float.IsFinite(ViewDistance) && ViewDistance > 0f && BudgetBytes > 0;

	/// <summary>
	/// The engine's cluster radius for a node of <paramref name="level"/>:
	/// <c>r = 2^level * [tree+0x48] * 0.7 * sqrt(2)</c> (<c>FUN_141d136d0</c>).
	/// </summary>
	public static float NodeRadius(int level) => MathF.Pow(2f, level) * CellSizeMetres * 0.7f * 1.41421356f;

	public static ClusterSettings Read(EngineQualitySettings? quality, int tier)
	{
		if (quality == null)
		{
			return new ClusterSettings(float.PositiveInfinity, float.PositiveInfinity, 0f, tier, false);
		}
		return new ClusterSettings(
			quality.ClusterStartDistance(tier),
			quality.ClusterViewDistance(tier),
			quality.DClusterCacheFactor(tier),
			tier,
			true);
	}

	/// <summary>The settings line: every value plus the document it came from.</summary>
	public string Describe() =>
		$"cluster  tier {EngineQualitySettings.TierOrder[Tier]}  ClusterStartDistance {StartDistance:0.###} m  " +
		$"ClusterViewDistance {ViewDistance:0.###} m  DClusterCacheSizeFactor {CacheFactor:0.###} " +
		$"-> cache budget {BudgetBytes / (1024.0 * 1024.0):0.#} MiB (factor x 50 MiB, FUN_141d12360)  " +
		$"octree {CellSizeMetres:0} m cells, extent {ExtentMetres:0} m, root level {RootLevel}";
}
