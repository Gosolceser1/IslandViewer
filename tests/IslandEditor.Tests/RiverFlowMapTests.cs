using System.Numerics;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;
using IslandEditor.Sequence;
using IslandEditor.Viewer;
using Xunit;

namespace IslandEditor.Tests;

/// <summary>
/// The flow map's two shipped-data tests silence the engine's per-island console output, and
/// <see cref="System.Console.Out"/> is process-wide: the collection keeps them from racing the rest of the
/// suite, which xunit would otherwise run in parallel.
/// </summary>
[CollectionDefinition(nameof(RiverFlowMapTests), DisableParallelization = true)]
public sealed class RiverFlowMapCollection;

/// <summary>
/// The inland-water cluster flow map, built on the CPU as <c>water_cluster_flow.fx</c> builds it on the
/// GPU. These tests pin the arithmetic the viewer performs — the cluster bounds, the direction bytes,
/// the speed scale, the overlap alpha and the fact that it walks the same ribbon as
/// <see cref="RiverMesh"/> — plus, against the installed game, that every shipped island's rivers fit
/// inside the bounds their map is allocated for and that <c>colony01_c_01</c>'s map matches the texels
/// frame 100367 captured.
///
/// The citations are the source of truth: <c>water_cluster_flow.fx:131-180</c> for the strip builder,
/// <c>:290-327</c> for the dilate, <c>defines.fxh:299-304</c> for the blend, and the capture in
/// <c>docs/anno1800/water/ANNO1800-WATER.md §K.X</c> §3 for the 1-texel-per-unit layout.
/// </summary>
[Collection(nameof(RiverFlowMapTests))]
public sealed class RiverFlowMapTests
{
	private static WaterSpline River(params WaterKnot[] knots)
	{
		return new WaterSpline("1", "c", "River", unchecked((int)0xFF129AB2), "0xff129ab2", knots, 0);
	}

	private static WaterSpline River(int order, params WaterKnot[] knots)
	{
		return new WaterSpline("1", "c", "River", unchecked((int)0xFF129AB2), "0xff129ab2", knots, 0, null, null, order);
	}

	private static WaterKnot Knot(float x, float y, float z, float width, float speed)
	{
		return new WaterKnot(new Vector3(x, y, z), null, null, width, new Vector3(speed));
	}

	/// <summary>
	/// The stored <c>FlowDir</c> tangent is per game: Anno 1800 uses the normalised bisector of the unit
	/// 3D segment directions, Anno 117 the normalised 3D <b>central chord</b> <c>p[k+1] − p[k−1]</c>
	/// (trunk <c>docs/anno117/WATER.md</c> "The 117 river strip rule"). On a straight run the two agree,
	/// so both games must store the same cluster-flow texels; on a 1 WS-in / 10 WS-out turn the bisector
	/// is (1, 1)/√2 against the chord's (1, 10)/√101, so the stored direction byte must differ. This is
	/// the <em>tangent</em> slot only — the vertex offset both games use is the XZ bisector.
	/// </summary>
	[Fact]
	public void TheStoredFlowDirectionUsesTheGamesOwnTangent()
	{
		WaterSpline straight = River(Knot(0f, 5f, 0f, 8f, 4f), Knot(10f, 5f, 0f, 8f, 4f), Knot(20f, 5f, 0f, 8f, 4f));
		Assert.Equal(RiverFlowMap.Build([straight], FlatGround).Texels, RiverFlowMap.Build([straight], FlatGround, GameId.Anno117).Texels);

		WaterSpline turn = River(Knot(0f, 5f, 0f, 8f, 4f), Knot(1f, 5f, 0f, 8f, 4f), Knot(1f, 5f, 10f, 8f, 4f));
		byte[] bisector = RiverFlowMap.Build([turn], FlatGround).Texels;
		byte[] chord = RiverFlowMap.Build([turn], FlatGround, GameId.Anno117).Texels;
		Assert.False(bisector.SequenceEqual(chord), "the 1800 bisector and the 117 chord must store different FlowDir bytes on an unequal turn");
	}

	/// <summary>Sea level everywhere: the flow map's water-over-ground term is then the knot's own y.</summary>
	private static bool FlatGround(float x, float z, out float height)
	{
		height = 0f;
		return true;
	}

	private static byte[] Texel(RiverFlowMap map, float worldX, float worldZ)
	{
		Assert.True(map.TryTexel(worldX, worldZ, out int x, out int z), $"({worldX}, {worldZ}) is outside the {map.Width}x{map.Height} map at ({map.Origin.X}, {map.Origin.Y})");
		return map.Texel(x, z).ToArray();
	}

	/// <summary>
	/// The cluster rule: the union of the side-w squares around every path point, floor(min)..ceil(max)
	/// (inland-water audit §4, which reproduces the captured 251x477 cluster at (1715, 1865) on
	/// <c>colony01_c_01</c>). Two rivers far apart still share the one map, so its bounds are the union
	/// of both.
	/// </summary>
	[Fact]
	public void ClusterBoundsAreTheUnionOfThePointSquaresFlooredAndCeiled()
	{
		// Squares: x [8.2, 12.2] and [18.7, 22.7] for the first river (w = 4), x [25, 27] and [29, 31]
		// for the second (w = 2); z [-2, 2] and [-1, 1].
		RiverFlowMap map = RiverFlowMap.Build(
			[
				River(Knot(10.2f, 5f, 0f, 4f, 4f), Knot(20.7f, 5f, 0f, 4f, 4f)),
				River(Knot(26f, 5f, 0f, 2f, 4f), Knot(30f, 5f, 0f, 2f, 4f)),
			],
			FlatGround);

		Assert.Equal(2, map.Rivers);
		Assert.Equal(8f, map.Origin.X);
		Assert.Equal(-2f, map.Origin.Y);
		Assert.Equal(23, map.Width);    // ceil(31) - 8
		Assert.Equal(4, map.Height);    // ceil(2) - (-2)
		Assert.Equal(23 * 4 * 4, map.Texels.Length);

		// The squares reach past the ribbon's own vertices: the axis-aligned square is wider than the
		// strip's perpendicular extent when the river runs diagonally, which is what the captured bounds
		// show (the audit's "3-8 m short" note).
		foreach (Vector3 vertex in map.RibbonVertices)
		{
			Assert.InRange(vertex.X, map.Origin.X, map.Origin.X + map.Width);
			Assert.InRange(vertex.Z, map.Origin.Y, map.Origin.Y + map.Height);
		}
	}

	/// <summary>
	/// The direction channel is <c>normalize(Tangent.xz) * 0.5 + 0.5</c> into RGBA8, where the tangent is
	/// the normalised bisector of the unit 3D segment directions stored round-to-nearest in 8 bits
	/// (<c>water_cluster_flow.fx:140</c>, <c>:170</c>, <c>:176</c>; audit §4: exact on 376 of 376 captured
	/// vertices). The 8-bit round trip leaves 0.0039 in the perpendicular component, so an east-bound
	/// river stores (255, 128) and not (255, 127).
	/// </summary>
	[Fact]
	public void AStraightEastRiverStoresTheEastDirectionBytes()
	{
		// Three knots so that the middle knot is an interior one: IsStartEnd is 0 there, so the blend
		// factor is 1 and the stored bytes are the shader's own output rather than a faded mix.
		RiverFlowMap map = RiverFlowMap.Build(
			[River(Knot(10.5f, 5f, 0.5f, 8f, 4f), Knot(20.5f, 5f, 0.5f, 8f, 4f), Knot(30.5f, 5f, 0.5f, 8f, 4f))],
			FlatGround);

		byte[] east = Texel(map, 20.5f, 0.5f);
		Assert.Equal(255, east[0]);
		Assert.Equal(128, east[1]);

		// North: flow direction +Z.
		RiverFlowMap north = RiverFlowMap.Build(
			[
				River(
					Knot(0.5f, 5f, 10.5f, 8f, 4f),
					Knot(0.5f, 5f, 20.5f, 8f, 4f),
					Knot(0.5f, 5f, 30.5f, 8f, 4f)),
			],
			FlatGround);
		byte[] usingZ = Texel(north, 0.5f, 20.5f);
		Assert.Equal(128, usingZ[0]);
		Assert.Equal(255, usingZ[1]);

		// West: the same bytes mirrored, so the channel really is a signed direction.
		RiverFlowMap west = RiverFlowMap.Build(
			[River(Knot(30.5f, 5f, 0.5f, 8f, 4f), Knot(20.5f, 5f, 0.5f, 8f, 4f), Knot(10.5f, 5f, 0.5f, 8f, 4f))],
			FlatGround);
		byte[] usingWest = Texel(west, 20.5f, 0.5f);
		Assert.Equal(0, usingWest[0]);
		Assert.Equal(128, usingWest[1]);
	}

	/// <summary>
	/// Channel A is <c>GetFlowSpeed(u0, shoreIndex) / MAX_RIVER_FLOW_SPEED</c> with the vertex speed
	/// clamped to <c>MAX_RIVER_FLOW_SPEED</c> (<c>water_cluster_flow.fx:141</c>, <c>:161</c>,
	/// <c>:174</c>); the constant is 8.0 from the exe (<c>0x145207e0c</c>, audit §4). The sample sits on
	/// the river's centre line, where the shore masks pick the middle speed exactly.
	/// </summary>
	[Fact]
	public void SpeedIsScaledByMaxRiverFlowSpeed()
	{
		Assert.Equal(8f, RiverFlowMap.MaxRiverFlowSpeed);
		Assert.Equal(8f, RiverFlowMap.MaxWaterHeight);

		static byte Speed(float speed)
		{
			RiverFlowMap map = RiverFlowMap.Build(
				[River(Knot(0f, 5f, 0.5f, 8f, speed), Knot(20f, 5f, 0.5f, 8f, speed))],
				FlatGround);
			return Texel(map, 10.5f, 0.5f)[3];
		}

		Assert.Equal(255, Speed(8f));    // 8 / 8 = 1.0
		Assert.Equal(255, Speed(16f));   // clamped to 8 by water_cluster_flow.fx:141
		Assert.Equal(128, Speed(4f));    // 0.5
		Assert.Equal(32, Speed(1f));     // 0.125
		Assert.Equal(0, Speed(0f));

		// The three-speed triple is the left shore, the centre and the right shore (fx:105, :84-93). A
		// one-unit-wide river is a single texel row whose pixel centre sits exactly on the centre line, so
		// the shore mask picks the middle speed alone — and with no neighbour texels the dilate pass has
		// nothing to fill it with.
		static byte Narrow(Vector3 u0)
		{
			WaterKnot knot = new(new Vector3(0f, 5f, 0.5f), null, null, 1f, u0);
			WaterKnot end = new(new Vector3(20f, 5f, 0.5f), null, null, 1f, u0);
			RiverFlowMap map = RiverFlowMap.Build([River(knot, end)], FlatGround);
			Assert.Equal(1, map.Height);
			return Texel(map, 10.5f, 0.5f)[3];
		}

		Assert.Equal(255, Narrow(new Vector3(0f, 8f, 0f)));
		Assert.Equal(0, Narrow(new Vector3(8f, 0f, 0f)));
		Assert.Equal(0, Narrow(new Vector3(0f, 0f, 8f)));
	}

	/// <summary>
	/// The shore index is not a free choice: the captured buffer puts <c>IVF_IS_RIGHT_SHORE</c> on the
	/// vertex at <c>p + perp·w/2</c>, so <c>flowSpeeds.x</c> belongs to that side and
	/// <c>flowSpeeds.z</c> to <c>p - perp·w/2</c> (<c>water_cluster_flow.fx:142</c> feeds
	/// <c>:88-90</c>'s mask, which is 1 in x at shore index 1). An east-bound river has <c>perp</c> along
	/// +Z, so each side of the ribbon answers to one end of the triple. Swapping the pair mirrors this
	/// and shifts every speed by the shore profile — which is a byte difference in the captured map.
	/// </summary>
	[Fact]
	public void TheRightShoreIsTheVertexAtPlusPerpendicular()
	{
		static byte Side(Vector3 u0, float z)
		{
			WaterKnot start = new(new Vector3(0f, 5f, 10f), null, null, 8f, u0);
			WaterKnot end = new(new Vector3(10f, 5f, 10f), null, null, 8f, u0);
			RiverFlowMap map = RiverFlowMap.Build([River(start, end)], FlatGround);
			return Texel(map, 5.5f, z)[3];
		}

		// Near the two shores of an 8-wide ribbon at z = 10: 6.5 is the -perp side (no flag), 13.5 the
		// +perp side (IVF_IS_RIGHT_SHORE).
		Assert.True(Side(new Vector3(8f, 0f, 0f), 13.5f) > 0, "flowSpeeds.x is the flagged, p + perp side");
		Assert.Equal(0, Side(new Vector3(8f, 0f, 0f), 6.5f));
		Assert.True(Side(new Vector3(0f, 0f, 8f), 6.5f) > 0, "flowSpeeds.z is the p - perp side");
		Assert.Equal(0, Side(new Vector3(0f, 0f, 8f), 13.5f));
	}

	/// <summary>
	/// Where two rivers cover a texel, channel A blends with the shipped alpha state
	/// <c>SrcBlendAlpha = INV_DST_ALPHA</c>, <c>DstBlendAlpha = ONE</c> (<c>defines.fxh:303-304</c>), so
	/// it accumulates instead of averaging: <c>a = src + dst·(1 − src)</c>. Two rivers of speed 4 on the
	/// same texel therefore reach 128 → 192, not 128.
	///
	/// <para>The dual-source factor (1 − IsStartEnd) reaches the colour channels only, which is why a
	/// ribbon's first and last rows still carry their flow speed.</para>
	/// </summary>
	[Fact]
	public void OverlappingRiversAccumulateTheAlphaChannel()
	{
		WaterKnot[] knots = [Knot(0f, 5f, 0.5f, 8f, 4f), Knot(20f, 5f, 0.5f, 8f, 4f)];
		RiverFlowMap one = RiverFlowMap.Build([River(0, knots)], FlatGround);
		Assert.Equal(128, Texel(one, 10.5f, 0.5f)[3]);

		RiverFlowMap two = RiverFlowMap.Build([River(0, knots), River(1, knots)], FlatGround);
		// 0.5 + (128/255) * 0.5 = 0.75098 -> 192.
		Assert.Equal(192, Texel(two, 10.5f, 0.5f)[3]);
		// The colour channels blend with the dual-source factor instead (SRC1_ALPHA), which is 1 in the
		// middle of a two-knot ribbon's quad only where IsStartEnd is 0; the alpha channel ignores it.
		Assert.Equal(2, two.Rivers);
	}

	/// <summary>
	/// The rows next to the ribbon are filled by one <c>csDilateFlow</c> pass from the 3x3 neighbours that
	/// have flow (<c>water_cluster_flow.fx:290-327</c>); the pass reads the pre-pass map, so exactly one
	/// texel of margin is filled and the second stays 0.
	/// </summary>
	[Fact]
	public void OneDilatePassWidensTheRibbonByOneTexel()
	{
		// A river along +X from x = 0 to 20 with w = 8 has its squares from x = -4 to 24, so the map has
		// four empty columns at each end and the ribbon covers texel columns 4..23.
		RiverFlowMap map = RiverFlowMap.Build([River(Knot(0f, 5f, 4f, 8f, 4f), Knot(20f, 5f, 4f, 8f, 4f))], FlatGround);

		Assert.Equal(-4f, map.Origin.X);
		Assert.Equal(28, map.Width);
		// Column 3 (world x in [-1, 0)) is not covered but touches column 4, so the dilate fills it.
		Assert.Equal(128, Texel(map, -0.5f, 4.5f)[3]);
		// Column 2 (world x in [-2, -1)) does not touch a covered column and stays empty.
		Assert.Equal(0, Texel(map, -1.5f, 4.5f)[3]);
		// Column 24 (world x in [20, 21)) touches column 23 from the far end.
		Assert.Equal(128, Texel(map, 20.5f, 4.5f)[3]);
		Assert.Equal(0, Texel(map, 21.5f, 4.5f)[3]);
	}

	/// <summary>
	/// The flow map walks the ribbon <see cref="RiverMesh.Build"/> draws, vertex for vertex: the same
	/// two points per knot at <c>p ± (w/2)·perp</c> with <c>y = p.y</c> (inland-water audit §2). The
	/// order inside a pair differs on purpose — the flow map keeps the captured vertex buffer's order,
	/// which puts <c>IVF_IS_RIGHT_SHORE</c> on the <c>p + perp·w/2</c> vertex, while the mesh emits that
	/// one first without flags — so the pair is compared as a pair. If the two copies of the rule ever
	/// drift apart, this fails instead of the river quietly shifting.
	/// </summary>
	[Fact]
	public void TheFlowMapWalksTheSameRibbonAsTheMesh()
	{
		WaterSpline river = new(
			"1",
			"c",
			"River",
			unchecked((int)0xFF129AB2),
			"0xff129ab2",
			[
				Knot(0f, 5f, 0f, 6f, 3f),
				Knot(10f, 6f, 4f, 8f, 5f),
				Knot(24f, 4f, 12f, 8f, 2f),
				Knot(30f, 3f, 20f, 4f, 1f),
			],
			0);
		RiverMesh mesh = RiverMesh.Build([river]);
		RiverFlowMap map = RiverFlowMap.Build([river], FlatGround);

		Assert.Equal(1, map.Rivers);
		Assert.Equal(mesh.Vertices.Length, map.RibbonVertices.Count);
		for (int i = 0; i + 1 < mesh.Vertices.Length; i += 2)
		{
			Vector3 a = mesh.Vertices[i].Position;
			Vector3 b = mesh.Vertices[i + 1].Position;
			Vector3 c = map.RibbonVertices[i];
			Vector3 d = map.RibbonVertices[i + 1];
			// Same order, not just the same pair: the first vertex is the engine's LEFT shore
			// (p − (w/2)·perp) and the second its RIGHT shore (p + (w/2)·perp) in both builders.
			Assert.True(Vector3.Distance(a, c) < 1e-5f && Vector3.Distance(b, d) < 1e-5f,
				$"knot {i / 2}: mesh ({a}) / ({b}) against the flow map's ({c}) / ({d})");
		}
	}

	/// <summary>
	/// A spline with no width is reported, and contributes no texels. A 1800 river with no
	/// <c>WaterColor</c> is drawn with the property serializers' default
	/// (<c>RiverMesh.DefaultWaterColorArgb</c>) and therefore reaches the map too; a 117 river has no
	/// WaterColor field at all and stays out.
	/// </summary>
	[Fact]
	public void OnlyRiversWithAColourAndTwoWidthsReachTheMap()
	{
		WaterSpline noColour = new("2", "c", "River", null, null, [Knot(0f, 5f, 0f, 4f, 1f), Knot(8f, 5f, 0f, 4f, 1f)], 0);
		WaterSpline noWidth = new("3", "c", "River", unchecked((int)0xFF129AB2), "0xff129ab2", [Knot(0f, 5f, 0f, 0f, 1f), Knot(8f, 5f, 0f, 0f, 1f)], 0);
		WaterSpline lake = new("4", "c", "Lake", unchecked((int)0xFF129AB2), "0xff129ab2", [Knot(0f, 5f, 0f, 4f, 1f), Knot(8f, 5f, 0f, 4f, 1f)], 0);

		RiverFlowMap map = RiverFlowMap.Build([noColour, noWidth, lake], FlatGround);

		Assert.Equal(1, map.Rivers);
		Assert.Equal(0, map.SkippedNoColour);
		Assert.Equal(1, map.SkippedNoWidth);
		Assert.Equal(1, map.SkippedKind);

		RiverFlowMap anno117 = RiverFlowMap.Build([noColour, noWidth, lake], FlatGround, IslandEditor.Core.Games.GameId.Anno117);
		Assert.Equal(0, anno117.Rivers);
		Assert.Equal(1, anno117.SkippedNoColour);
		Assert.True(anno117.IsEmpty);
	}

	/// <summary>
	/// Without a proven height field the map stays empty and says so rather than treating the water as
	/// ground: <c>psClusterFlow</c> needs <c>h = PositionWS.y - terrainHeight</c>
	/// (<c>water_cluster_flow.fx:150-153</c>) and the builder has no substitute for it.
	/// </summary>
	[Fact]
	public void NoGroundFieldProducesNoFlowRatherThanAGuess()
	{
		RiverFlowMap map = RiverFlowMap.Build([River(Knot(0f, 5f, 0f, 8f, 4f), Knot(20f, 5f, 0f, 8f, 4f))], null);

		Assert.Equal(1, map.Rivers);
		Assert.Equal(0, map.CoveredTexels);
		Assert.True(map.TexelsWithoutGround > 0);
		Assert.All(map.Texels, value => Assert.Equal(0, value));
	}

	/// <summary>
	/// <c>colony01_c_01</c>'s flow map against the map Anno 1800 bound in frame 100367 (event 9547,
	/// <c>docs/anno1800/water/ANNO1800-WATER.md §K.X</c> §3: 251x477 at session (1715, 1865), the island placed
	/// at (1600, 1600), so island-space origin (115, 265)). The cluster's origin and height are exact; the
	/// five texels an independent port of this pipeline pinned against the dump match **to the byte**,
	/// including <c>(219, 264)</c>, where two rivers meet, so the direction bytes, the height, the speed
	/// and both blend channels are measured, not chosen.
	///
	/// <para>The map's width is 605 rather than 251 because it covers the union of every river on the
	/// island; the island has rivers outside the captured cluster (the game builds one texture per
	/// cluster). The texels inside the captured cluster are unaffected.</para>
	/// </summary>
	[Fact]
	public void Colony01C01FlowMapMatchesTheCapturedTexels()
	{
		string? folder = GameInstallLocator.Find(GameProfiles.Anno1800);
		Assert.False(
			string.IsNullOrEmpty(folder),
			"this test reads the shipped island; set ANNO1800_DIR to an Anno 1800 install (a skip would report a pass without having checked the capture)");

		using GameFileDatabase database = GameFileDatabase.Open(Path.Combine(folder!, "maindata"));
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		GameInstall install = GameInstall.Detect(folder!);
		ArchiveGameDataSource source = new(index, reader);
		string island = "data/dlc12/sessions/islands/pool/colony01/colony01_c_01/colony01_c_01.a7m";
		FileDbDocument rd3d = FileDbDocument.Read(source.Read(island + "|rd3d.data"), install.Profile.FileDb, island + "|rd3d.data");
		FileDbDocument gamedata = FileDbDocument.Read(source.Read(island + "|gamedata.data"), install.Profile.FileDb, island + "|gamedata.data");
		TextWriter console = System.Console.Out;
		GameDataTree tree;
		PropTerrainHeightField? ground;
		try
		{
			System.Console.SetOut(TextWriter.Null);
			tree = GameDataTree.Read(gamedata, install.Profile.FileDb);
			ground = PropTerrainHeightField.Load(source, install.Profile, island, out _);
		}
		finally
		{
			System.Console.SetOut(console);
		}
		Assert.NotNull(ground);
		IslandWater water = IslandWater.Read(rd3d, tree);
		System.Console.SetOut(TextWriter.Null);
		RiverFlowMap map;
		try
		{
			map = RiverFlowMap.Build(water.Splines, ground!.TrySample);
		}
		finally
		{
			System.Console.SetOut(console);
		}

		Assert.Equal(115f, map.Origin.X);
		Assert.Equal(265f, map.Origin.Y);
		Assert.Equal(477, map.Height);
		Assert.True(map.Width >= 251, $"the captured cluster is 251 wide, the union map is {map.Width}");
		Assert.Equal(0, map.TexelsWithoutGround);

		// (x, z) local to the captured cluster, and the RGBA8 the dump holds there.
		(int X, int Z, byte[] Rgba)[] captured =
		[
			(44, 72, [1, 111, 0, 76]),
			(88, 90, [0, 123, 26, 88]),
			(229, 230, [38, 37, 20, 94]),
			(219, 264, [10, 176, 16, 159]),
			(175, 334, [127, 0, 37, 123]),
		];
		foreach ((int x, int z, byte[] rgba) in captured)
		{
			byte[] got = Texel(map, 115 + x + 0.5f, 265 + z + 0.5f);
			Assert.Equal(rgba, got);
		}
	}

	/// <summary>
	/// Every shipped island's rivers fit inside the bounds their own map is allocated for. This reads the
	/// install rather than a fixture: the point is that the bounds rule (the union of the side-w squares,
	/// floor/ceil) still contains every ribbon vertex the mesh draws on all of them, not on one island.
	/// </summary>
	[Fact]
	public void EveryShippedIslandsRiversFitInsideTheirFlowMapBounds()
	{
		string? folder = GameInstallLocator.Find(GameProfiles.Anno1800);
		Assert.False(
			string.IsNullOrEmpty(folder),
			"this test reads the shipped islands; set ANNO1800_DIR to an Anno 1800 install (a skip would report a pass without having checked the data)");

		using GameFileDatabase database = GameFileDatabase.Open(Path.Combine(folder!, "maindata"));
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		GameInstall install = GameInstall.Detect(folder!);
		ArchiveGameDataSource source = new(index, reader);
		List<string> islands = source.Paths
			.Where(path => path.EndsWith(".a7m", StringComparison.OrdinalIgnoreCase))
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.Order(StringComparer.OrdinalIgnoreCase)
			.ToList();
		Assert.NotEmpty(islands);

		TextWriter console = System.Console.Out;
		int withRivers = 0;
		int vertices = 0;
		long texels = 0;
		List<string> failures = new();
		try
		{
			foreach (string island in islands)
			{
				// GameDataTree prints its container counts; that is per-island noise here.
				System.Console.SetOut(TextWriter.Null);
				try
				{
					FileDbDocument rd3d = FileDbDocument.Read(source.Read(island + "|rd3d.data"), install.Profile.FileDb, island + "|rd3d.data");
					FileDbDocument gamedata = FileDbDocument.Read(source.Read(island + "|gamedata.data"), install.Profile.FileDb, island + "|gamedata.data");
					GameDataTree gameData = GameDataTree.Read(gamedata, install.Profile.FileDb);
					IslandWater water = IslandWater.Read(rd3d, gameData);
					// The bounds do not depend on the height field, so none is passed: the channels stay
					// 0 here and only the allocation is checked.
					RiverFlowMap map = RiverFlowMap.Build(water.Splines, null);
					RiverMesh mesh = RiverMesh.Build(water.Splines);
					if (map.Rivers == 0)
					{
						Assert.True(mesh.Rivers == 0, $"{island}: the mesh draws {mesh.Rivers} river(s) but the flow map has none");
						continue;
					}
					withRivers++;
					texels += map.Texels.Length / RiverFlowMap.BytesPerTexel;
					Assert.Equal(mesh.Rivers, map.Rivers);
					// Only river strips: a lake is a polygon the flow map deliberately does not cover
					// (printed as water.river.flowmap.lake), so its vertices are not expected inside
					// the river map's bounds.
					foreach (RiverStrip strip in mesh.Strips)
					{
						if (strip.Lake)
						{
							continue;
						}
						for (int v = strip.FirstVertex; v < strip.FirstVertex + strip.VertexCount; v++)
						{
							RiverVertex vertex = mesh.Vertices[v];
							vertices++;
							if (vertex.Position.X < map.Origin.X || vertex.Position.Z < map.Origin.Y
								|| vertex.Position.X > map.Origin.X + map.Width || vertex.Position.Z > map.Origin.Y + map.Height)
							{
								failures.Add($"{island}: vertex ({vertex.Position.X:0.###}, {vertex.Position.Z:0.###}) outside ({map.Origin.X}, {map.Origin.Y}) + {map.Width}x{map.Height}");
							}
						}
					}
				}
				catch (Exception ex)
				{
					System.Console.SetOut(console);
					failures.Add($"{island}: {ex.GetType().Name}: {ex.Message}");
				}
				finally
				{
					System.Console.SetOut(console);
				}
			}
		}
		finally
		{
			System.Console.SetOut(console);
		}

		System.Console.WriteLine($"flow map bounds: {withRivers}/{islands.Count} island(s) with rivers, {vertices:N0} ribbon vertex, {texels:N0} texel");
		Assert.Empty(failures);
		Assert.True(withRivers > 0, "no shipped island produced a river strip");
	}
}
