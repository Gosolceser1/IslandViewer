using System.Numerics;
using IslandEditor.Core.Games;
using IslandEditor.Sequence;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// The terrain height at a world XZ, for the flow map's water-over-ground term
/// (<c>water_cluster_flow.fx:150-153</c>). Returns <c>false</c> when the island has no proven height
/// there; the flow map leaves that texel empty and counts it rather than inventing a height.
/// </summary>
public delegate bool RiverGroundHeight(float x, float z, out float height);

/// <summary>
/// Anno 1800's inland-water cluster flow map (<c>cInlandWaterClusterFlowTex</c>), built on the CPU the
/// way <c>data/shaders/fx/water_cluster_flow.fx</c> builds it on the GPU: every river strip rasterised
/// by <c>vsClusterFlow</c>/<c>psClusterFlow</c> into an RGBA8 map of one texel per world unit with
/// dual-source blending, then one <c>csDilateFlow</c> pass.
///
/// <para><b>Layout.</b> Texel <c>(x, z)</c> covers the world square
/// <c>[origin + (x, z), origin + (x + 1, z + 1))</c>; its centre is <c>origin + (x + 0.5, z + 0.5)</c>.
/// That is what <c>psRiver</c> assumes when it computes <c>uv = (worldXZ - origin) * recSize</c> and
/// then <c>uv - halfTexel</c> before fetching four texels (<c>water_inland_water.fx:81-111</c>), and it
/// is measured: frame 100367 binds a 251x477 map with <c>recSize</c> = 1/251, 1/477 over the session
/// rectangle at (1715, 1865) (<c>docs/anno1800/water/ANNO1800-WATER.md §K.X</c> §3), i.e. 1 texel per unit.
/// Channels are <c>R,G = flowDir * 0.5 + 0.5</c>, <c>B = waterHeightOverGround / MAX_WATER_HEIGHT</c>,
/// <c>A = flowSpeed / MAX_RIVER_FLOW_SPEED</c> (<c>water_cluster_flow.fx:45-61</c>, <c>:176</c>).</para>
///
/// <para><b>What is measured and what is INFERRED.</b> The texel size, the captured origin and format,
/// the round-to-nearest 8-bit store, the tangent rule, the shore index, both blend channels and the
/// cluster bounds are measured: the five texels frame 100367's dump holds for <c>colony01_c_01</c> match
/// to the byte, including one that two rivers overlap (inland-water audit §4;
/// <c>tests/IslandEditor.Tests/RiverFlowMapTests.cs</c>). The rasteriser's 1/256 subpixel snap and its
/// fill rule are the device's, not a shipped value, and no test isolates them. One map over the union of
/// every river instead of one texture per connected cluster, and the membership rule (rivers with a
/// colour and two widths — the ribbons <see cref="RiverMesh"/> draws), are INFERRED and printed. All of
/// it is set out in <c>docs/anno1800/water/ANNO1800-WATER.md (old RIVER-FLOW-MAP)</c>.</para>
/// </summary>
public sealed class RiverFlowMap
{
	/// <summary>
	/// <c>MAX_RIVER_FLOW_SPEED</c>, which the exe defines when it compiles this effect: the float
	/// <c>8.0</c> at <c>0x145207e0c</c>, passed by <c>FUN_141e76f30</c> (inland-water audit §4).
	/// The shader clamps with it (<c>water_cluster_flow.fx:141</c>) and divides by it
	/// (<c>:174</c>).
	/// </summary>
	public static float MaxRiverFlowSpeed => IslandEditor.Core.Games.EngineConstant.Float(0x145207e0c, "MaxRiverFlowSpeed");

	/// <summary><c>MAX_WATER_HEIGHT</c> (<c>water_cluster_flow.fx:10</c>), the scale of channel B.</summary>
	public const float MaxWaterHeight = 8f;

	/// <summary>
	/// One texel per world unit: frame 100367's map is 251 x 477 texels and its reciprocal size is
	/// exactly 1/251, 1/477 (<c>docs/anno1800/water/ANNO1800-WATER.md §K.X</c> §3).
	/// </summary>
	public const int TexelsPerWorldUnit = 1;

	/// <summary><c>RGBA8</c> (<c>water_cluster_flow.fx:345</c>: <c>RenderTarget = R8G8B8A8</c>).</summary>
	public const int BytesPerTexel = 4;

	/// <summary>An empty map: no river produced a strip, so no texture is uploaded.</summary>
	public static RiverFlowMap Empty { get; } = new(Vector2.Zero, 0, 0, [], [], default);

	private RiverFlowMap(Vector2 origin, int width, int height, byte[] texels, IReadOnlyList<Vector3> ribbonVertices, Counts counts)
	{
		Origin = origin;
		Width = width;
		Height = height;
		Texels = texels;
		RibbonVertices = ribbonVertices;
		Rivers = counts.Rivers;
		SkippedNoColour = counts.SkippedNoColour;
		SkippedNoWidth = counts.SkippedNoWidth;
		SkippedDegenerate = counts.SkippedDegenerate;
		SkippedKind = counts.SkippedKind;
		MissingRenderOrder = counts.MissingRenderOrder;
		PointsWithoutFlowSpeed = counts.PointsWithoutFlowSpeed;
		TexelsWithoutGround = counts.TexelsWithoutGround;
		CoveredTexels = counts.CoveredTexels;
	}

	/// <summary>
	/// World XZ of texel (0, 0)'s corner — the shader's <c>cClusterFlowOriginWS</c>. Integral: the
	/// cluster rule floors the bounds (<c>csExpandFlow</c>'s <c>GetTerrainHeight</c>,
	/// <c>water_cluster_flow.fx:72</c>, recovers <c>origin = positionWS - (dtID + 0.5) / recSize</c>
	/// from an integer texel, so the origin lies on the world-unit lattice).
	/// </summary>
	public Vector2 Origin { get; }

	/// <summary>Map width in texels (<c>cClusterFlowTextureSize.x</c>).</summary>
	public int Width { get; }

	/// <summary>Map height in texels (<c>cClusterFlowTextureSize.y</c>), one row per world Z.</summary>
	public int Height { get; }

	/// <summary>
	/// The map, RGBA8, row-major: texel <c>(x, z)</c> is at <c>((z * Width + x) * 4)</c>, i.e. row 0 is
	/// the row of world Z <c>Origin.Y</c>. <c>vsClusterFlow</c> flips Y (<c>water_cluster_flow.fx:136</c>),
	/// which puts world Z on the row index, so the layout needs no flip here.
	/// </summary>
	public byte[] Texels { get; }

	/// <summary>Rivers that produced a strip and were rasterised, in <c>RenderOrder</c> order.</summary>
	public int Rivers { get; }

	/// <summary>River splines skipped for having no <c>WaterColor</c> — the same set the ribbon mesh draws.</summary>
	public int SkippedNoColour { get; }

	/// <summary>River splines with fewer than two knots carrying a width (<c>RiverMesh.Build</c>'s rule).</summary>
	public int SkippedNoWidth { get; }

	/// <summary>River splines whose knots have no usable XZ direction (two coincident knots).</summary>
	public int SkippedDegenerate { get; }

	/// <summary>Lake/coastline splines: no capture shows a lake, and only <c>psRiver</c> reads this map.</summary>
	public int SkippedKind { get; }

	/// <summary>Rivers with no <c>RenderOrder</c>; they are drawn first because nothing else orders them.</summary>
	public int MissingRenderOrder { get; }

	/// <summary>River points with no <c>u0</c>, whose three flow speeds are therefore 0.</summary>
	public int PointsWithoutFlowSpeed { get; }

	/// <summary>Texel writes with no proven terrain height under them; those texels stay 0.</summary>
	public int TexelsWithoutGround { get; }

	/// <summary>Texels with a non-zero alpha after the dilate pass (the map's water).</summary>
	public int CoveredTexels { get; }

	/// <summary>
	/// The ribbon vertices the map rasterised, in draw order, two per knot. The pair is in the captured
	/// vertex buffer's order (the <c>IVF_IS_RIGHT_SHORE</c> vertex, at <c>p + perp·w/2</c>, is second), so
	/// it is the same pair of points <see cref="RiverMesh.Build"/> emits in the opposite order — the
	/// property exists so a caller (or a test) can check that, and that the bounds contain them.
	/// </summary>
	public IReadOnlyList<Vector3> RibbonVertices { get; }

	public bool IsEmpty => Width <= 0 || Height <= 0;

	/// <summary>
	/// Builds the map from the island's water splines. <paramref name="ground"/> answers
	/// <c>water_cluster_flow.fx:150</c>'s height query; <c>null</c> means the island has no proven
	/// height field, so every texel stays empty and the run says so.
	/// </summary>
	public static RiverFlowMap Build(IReadOnlyList<WaterSpline> splines, RiverGroundHeight? ground, GameId game = GameId.Anno1800)
	{
		using (Log.Time("water.river.flowmap"))
		{
			Counts counts = default;
			List<FlowStrip> strips = [];
			for (int i = 0; i < splines.Count; i++)
			{
				WaterSpline spline = splines[i];
				if (spline.Kind != "River")
				{
					if (spline.Kind is "Lake" or "CoastLine")
					{
						counts.SkippedKind++;
					}
					continue;
				}
				// The map walks exactly the strips the ribbon mesh draws (RiverMesh.Build): a River with
				// a colour and at least two knots that carry a width. The colour test is the same one
				// the mesh uses: a 1800 object with no <WaterColor> is drawn with the property
				// serializer's default (RiverMesh.DefaultWaterColorArgb), so it is not skipped; a 117
				// object has no WaterColor field at all and stays out. The exe's own cluster membership
				// for a colourless river is not captured; that alignment is INFERRED and is printed by
				// Report below.
				if (spline.WaterColorArgb == null && game != GameId.Anno1800)
				{
					counts.SkippedNoColour++;
					continue;
				}
				if (BuildStrip(spline, i, ref counts, game) is { } strip)
				{
					strips.Add(strip);
				}
			}

			if (strips.Count == 0)
			{
				RiverFlowMap none = new(Vector2.Zero, 0, 0, [], [], counts);
				Report(none, counts);
				return none;
			}

			// Cluster bounds: the union of the sides-w squares around every point, floor(min)..
			// ceil(max). Measured: on colony01_c_01 the 41 rivers that touch give exactly the captured
			// cluster, origin (115, 265) island / (1715, 1865) session, 251 x 477 (inland-water audit §4).
			Vector2 lo = new(float.MaxValue, float.MaxValue);
			Vector2 hi = new(float.MinValue, float.MinValue);
			foreach (FlowStrip strip in strips)
			{
				lo = Vector2.Min(lo, strip.Lo);
				hi = Vector2.Max(hi, strip.Hi);
			}
			Vector2 origin = new(MathF.Floor(lo.X), MathF.Floor(lo.Y));
			int width = Math.Max(1, (int)MathF.Ceiling(hi.X) - (int)origin.X);
			int height = Math.Max(1, (int)MathF.Ceiling(hi.Y) - (int)origin.Y);
			byte[] texels = new byte[width * height * BytesPerTexel];   // cleared to 0 (technique ClusterFlow)

			// Draw order: RenderOrder ascending, ties by spline index. It decides which river wins where
			// two overlap, because every strip blends over what the previous ones wrote.
			strips.Sort((a, b) => a.Order != b.Order ? a.Order.CompareTo(b.Order) : a.Spline.CompareTo(b.Spline));
			foreach (FlowStrip strip in strips)
			{
				Draw(strip, origin, texels, width, height, ground, ref counts);
			}

			byte[] dilated = Dilate(texels, width, height);
			for (int i = 3; i < dilated.Length; i += BytesPerTexel)
			{
				if (dilated[i] > 0)
				{
					counts.CoveredTexels++;
				}
			}
			List<Vector3> ribbon = new(strips.Count * 8);
			foreach (FlowStrip strip in strips)
			{
				foreach (FlowVertex vertex in strip.Vertices)
				{
					ribbon.Add(vertex.Position);
				}
			}
			RiverFlowMap map = new(origin, width, height, dilated, ribbon, counts);
			Report(map, counts);
			return map;
		}
	}

	/// <summary>
	/// The shader's UV for a world XZ (<c>water_inland_water.fx:85</c>):
	/// <c>(worldXZ - origin) / textureSize</c>.
	/// </summary>
	public Vector2 Uv(float worldX, float worldZ)
	{
		if (IsEmpty)
		{
			return Vector2.Zero;
		}
		return new Vector2((worldX - Origin.X) / Width, (worldZ - Origin.Y) / Height);
	}

	/// <summary>The texel index holding a world XZ, or <c>false</c> when it lies outside the map.</summary>
	public bool TryTexel(float worldX, float worldZ, out int x, out int z)
	{
		x = (int)MathF.Floor((worldX - Origin.X) * TexelsPerWorldUnit);
		z = (int)MathF.Floor((worldZ - Origin.Y) * TexelsPerWorldUnit);
		return x >= 0 && z >= 0 && x < Width && z < Height;
	}

	/// <summary>Texel <c>(x, z)</c> as RGBA8.</summary>
	public ReadOnlySpan<byte> Texel(int x, int z)
	{
		if (x < 0 || z < 0 || x >= Width || z >= Height)
		{
			throw new ArgumentOutOfRangeException(nameof(x), $"texel ({x}, {z}) is outside the {Width}x{Height} map");
		}
		return Texels.AsSpan(((z * Width) + x) * BytesPerTexel, BytesPerTexel);
	}

	// ------------------------------------------------------------------ strip construction

	private struct Counts
	{
		public int Rivers;
		public int SkippedNoColour;
		public int SkippedNoWidth;
		public int SkippedDegenerate;
		public int SkippedKind;
		public int MissingRenderOrder;
		public int PointsWithoutFlowSpeed;
		public int TexelsWithoutGround;
		public int CoveredTexels;
	}

	/// <summary>One vertex of the strip as <c>vsClusterFlow</c> receives it.</summary>
	private readonly struct FlowVertex(
		Vector3 position,
		Vector2 direction,
		Vector3 speeds,
		float shoreIndex,
		float isStartEnd)
	{
		/// <summary><c>VSInputInlandWater::Position</c>: the ribbon vertex, world units.</summary>
		public Vector3 Position { get; } = position;

		/// <summary>
		/// <c>Tangent.xz</c> (<c>water_cluster_flow.fx:140</c>) after the vertex stores it in 8 bits and
		/// <c>UnpackVertexInput</c> decodes it (<c>:32-41</c>, audit: round-to-nearest in 8 bits, exact
		/// on 376 of 376 captured vertices).
		/// </summary>
		public Vector2 Direction { get; } = direction;

		/// <summary>The point's <c>u0</c> (left shore, centre, right shore), clamped by <c>:141</c>.</summary>
		public Vector3 Speeds { get; } = speeds;

		/// <summary><c>(Flags &amp; IVF_IS_RIGHT_SHORE) ? 1 : 0</c> (<c>water_cluster_flow.fx:142</c>).</summary>
		public float ShoreIndex { get; } = shoreIndex;

		/// <summary><c>(Flags &amp; (IVF_IS_START | IVF_IS_END)) ? 1 : 0</c> (<c>:143</c>).</summary>
		public float IsStartEnd { get; } = isStartEnd;
	}

	private sealed class FlowStrip
	{
		/// <summary>The object's <c>RenderOrder</c>, or 0 when it stores none (counted by the caller).</summary>
		public required int Order { get; init; }

		/// <summary>Index of the spline in the input list (the stable tie-break of the draw order).</summary>
		public required int Spline { get; init; }

		/// <summary>Union of this river's per-point squares, before floor/ceil.</summary>
		public required Vector2 Lo { get; init; }

		public required Vector2 Hi { get; init; }

		/// <summary>
		/// Two vertices per knot: <c>p - perp·w/2</c> (no flag, shore index 0), then
		/// <c>p + perp·w/2</c> (<c>IVF_IS_RIGHT_SHORE</c>, shore index 1) — the captured buffer's order.
		/// </summary>
		public required FlowVertex[] Vertices { get; init; }
	}

	/// <summary>
	/// The ribbon, with the two things <c>vsClusterFlow</c>'s input carries that the mesh's
	/// <see cref="RiverVertex"/> does not: the point's width (for the cluster squares) and the flags.
	/// The position rule is the mesh's, line for line (inland-water audit §2 and the 117 cross-check:
	/// two vertices per point at <c>p ± (w/2)·perp</c>, where <c>perp</c> is the horizontal
	/// perpendicular of the normalised bisector of the unit XZ directions into and out of the point -
	/// the rule both games share, 1800 at ≤0.39 mm and 117 byte-exact. The central chord
	/// <c>T = normalize(p[k+1] − p[k−1])</c> is the 117 <em>tangent</em>, a different column the ribbon
	/// does not carry, not the offset direction), one segment at the ends, no mitre, <c>y = p.y</c>).
	/// </summary>
	private static FlowStrip? BuildStrip(WaterSpline spline, int index, ref Counts counts, GameId game)
	{
		List<WaterKnot> knots = spline.Knots.Where(knot => knot.Width is > 0f).ToList();
		if (knots.Count < 2)
		{
			counts.SkippedNoWidth++;
			return null;
		}
		FlowVertex[] vertices = new FlowVertex[knots.Count * 2];
		List<RiverSpline.Sample> samples = new();
		Vector2 lo = new(float.MaxValue, float.MaxValue);
		Vector2 hi = new(float.MinValue, float.MinValue);
		int order = spline.RenderOrder ?? 0;
		if (spline.RenderOrder == null)
		{
			counts.MissingRenderOrder++;
		}
		for (int i = 0; i < knots.Count; i++)
		{
			Vector3 p = knots[i].Position;
			// The mesh's rule, applied on the knots (the flow map walks the captured two-vertices-per-knot
			// strip): the left perpendicular of the normalised bisector of the unit XZ directions
			// (docs/anno1800/water/ANNO1800-WATER.md (old INLAND):157 for 1800; trunk docs/anno117/WATER.md "The 117 river strip rule" for 117's
			// 67/67 captured points — the offset rule is the same in both games).
			Vector2 dirIn = i > 0 ? Direction(knots[i - 1].Position, p) : Vector2.Zero;
			Vector2 dirOut = i < knots.Count - 1 ? Direction(p, knots[i + 1].Position) : Vector2.Zero;
			if (dirIn == Vector2.Zero)
			{
				dirIn = dirOut;
			}
			if (dirOut == Vector2.Zero)
			{
				dirOut = dirIn;
			}
			Vector2 tangentRule = dirIn + dirOut;
			tangentRule = tangentRule.LengthSquared() < 1e-8f
				? new Vector2(-dirIn.Y, dirIn.X)
				: Vector2.Normalize(tangentRule);
			if (tangentRule == Vector2.Zero)
			{
				// RiverMesh drops the whole river here; walking a shorter strip would not be the
				// mesh's strip.
				counts.SkippedDegenerate++;
				return null;
			}
			Vector2 perp = new(-tangentRule.Y, tangentRule.X);
			float halfWidth = knots[i].Width!.Value * 0.5f;

			Vector3 tangent = Tangent(knots, i, game);
			// The vertex stores Tangent as an 8-bit unorm (UnBias + GetColor in UnpackVertexInput); the
			// shader's FlowDir is that decoded value's XZ, normalised per pixel (:170). Round-to-nearest,
			// as the captured tangent bytes are (audit §4).
			Vector2 direction = new(StoreTangent(tangent.X), StoreTangent(tangent.Z));
			Vector3 speeds = knots[i].FlowSpeed is { } u0
				? Vector3.Min(u0, new Vector3(MaxRiverFlowSpeed))
				: Vector3.Zero;
			if (knots[i].FlowSpeed == null)
			{
				counts.PointsWithoutFlowSpeed++;
			}
			float ends = i == 0 || i == knots.Count - 1 ? 1f : 0f;
			// The pair's order is the captured vertex buffer's: p - perp*w/2 carries no flag and
			// p + perp*w/2 carries IVF_IS_RIGHT_SHORE (frame 100367, vertex 1). The mask at :88-90 makes
			// mask.x 1 at shore index 1, so the flagged side reads flowSpeeds.x — although the shader's
			// own comment names x "speed at left shore" (:105). The code and the capture agree, so the
			// builder follows them; getting this wrong leaves a straight ribbon's direction and height
			// bytes untouched and moves every speed byte (docs/anno1800/water/ANNO1800-WATER.md (old RIVER-FLOW-MAP §7)).
			Vector3 offset = new(perp.X, 0f, perp.Y);
			vertices[i * 2] = new FlowVertex(p - (offset * halfWidth), direction, speeds, 0f, ends);
			vertices[(i * 2) + 1] = new FlowVertex(p + (offset * halfWidth), direction, speeds, 1f, ends);

			// The cluster squares: side w around the point, axis aligned (not the ribbon's own
			// perpendicular extent), which is what reproduces the captured bounds.
			Vector2 centre = new(p.X, p.Z);
			Vector2 half = new(halfWidth, halfWidth);
			lo = Vector2.Min(lo, centre - half);
			hi = Vector2.Max(hi, centre + half);

			// The ribbon the mesh draws follows the shipped cubic between two knots, so the rectangle
			// has to contain the flattened points too and not only the knots; the bow is up to
			// 0.478 WS, and leaving it out puts 4 ribbon vertices of 2 of the 301 shipped islands
			// outside the map they sample (EveryShippedIslandsRiversFitInsideTheirFlowMapBounds). The
			// rectangle only grows here — the raster below stays the captured two-per-knot strip.
			if (i + 1 < knots.Count)
			{
				samples.Clear();
				RiverSpline.Flatten(knots[i], knots[i + 1], samples);
				foreach (RiverSpline.Sample sample in samples)
				{
					Vector2 sampleHalf = new(sample.Width * 0.5f, sample.Width * 0.5f);
					Vector2 sampleCentre = new(sample.Position.X, sample.Position.Z);
					lo = Vector2.Min(lo, sampleCentre - sampleHalf);
					hi = Vector2.Max(hi, sampleCentre + sampleHalf);
				}
			}
		}
		counts.Rivers++;
		return new FlowStrip { Order = order, Spline = index, Lo = lo, Hi = hi, Vertices = vertices };
	}

	private static Vector2 Direction(Vector3 from, Vector3 to)
	{
		Vector2 d = new(to.X - from.X, to.Z - from.Z);
		return d.LengthSquared() > 1e-12f ? Vector2.Normalize(d) : Vector2.Zero;
	}

	/// <summary>
	/// The stored tangent (the shader's <c>FlowDir</c>), per game: 1800 uses the normalised bisector of
	/// the unit <b>3D</b> segment directions into and out of the point (one segment at the ends;
	/// inland-water audit §4, exact on 376 of 376 captured vertices), 117 the normalised 3D
	/// <b>central chord</b> <c>p[k+1] − p[k−1]</c> (single segment at the ends), which is what makes the
	/// captured 117 normal/tangent 134/134 bytes (trunk docs/anno117/WATER.md "The 117 river strip
	/// rule"). The two differ on sloped rivers — the waterfall strip is where the bytes separate.
	/// </summary>
	private static Vector3 Tangent(List<WaterKnot> knots, int i, GameId game)
	{
		if (game == GameId.Anno117)
		{
			Vector3 chord = i > 0 && i < knots.Count - 1
				? knots[i + 1].Position - knots[i - 1].Position
				: i > 0
					? knots[i].Position - knots[i - 1].Position
					: knots[i + 1].Position - knots[i].Position;
			return Unit3(chord);
		}
		Vector3 sum = Vector3.Zero;
		if (i > 0)
		{
			sum += Unit3(knots[i].Position - knots[i - 1].Position);
		}
		if (i < knots.Count - 1)
		{
			sum += Unit3(knots[i + 1].Position - knots[i].Position);
		}
		return Unit3(sum);
	}

	private static Vector3 Unit3(Vector3 v)
	{
		float length = v.Length();
		return length > 1e-9f ? v / length : Vector3.Zero;
	}

	/// <summary>Float to UNORM8, round to nearest (<c>water_cluster_flow.fx:345</c>'s RGBA8 target).</summary>
	private static byte EncodeUnorm8(float value)
	{
		return (byte)MathF.Floor((Math.Clamp(value, 0f, 1f) * 255f) + 0.5f);
	}

	/// <summary>
	/// One component of the stored tangent: the vertex carries it as <c>value * 0.5 + 0.5</c> in 8 bits,
	/// and <c>UnpackVertexInput</c>'s <c>UnBias</c> + <c>GetColor</c> reads it back as
	/// <c>byte / 255 * 2 - 1</c> (<c>water_cluster_flow.fx:32-41</c>).
	/// </summary>
	private static float StoreTangent(float value)
	{
		return DecodeUnorm8(EncodeUnorm8((value * 0.5f) + 0.5f));
	}

	/// <summary>The shader's read of that byte: <c>UnBias</c> + <c>GetColor</c> (0..1 → −1..1).</summary>
	private static float DecodeUnorm8(byte value)
	{
		return ((value / 255f) * 2f) - 1f;
	}

	// ------------------------------------------------------------------ rasterisation

	/// <summary>
	/// <c>vsClusterFlow</c> + <c>psClusterFlow</c> for one strip: rasterise the triangle strip into the
	/// texel grid, evaluate the pixel shader per covered texel centre, and blend with
	/// <c>STANDARD_SEPARATE_ALPHA_BLEND_STATES</c>.
	/// </summary>
	private static void Draw(
		FlowStrip strip,
		Vector2 origin,
		byte[] texels,
		int width,
		int height,
		RiverGroundHeight? ground,
		ref Counts counts)
	{
		FlowVertex[] v = strip.Vertices;
		Vector2[] tri = new Vector2[3];
		for (int i = 0; i + 2 < v.Length; i++)
		{
			for (int corner = 0; corner < 3; corner++)
			{
				Vector3 p = v[i + corner].Position;
				tri[corner] = Snap(new Vector2(
					(p.X - origin.X) * TexelsPerWorldUnit,
					(p.Z - origin.Y) * TexelsPerWorldUnit));
			}
			double area = Edge(tri[0], tri[1], tri[2]);
			if (Math.Abs(area) < 1e-9)
			{
				continue;
			}
			// Pixel x covers [x, x + 1) with its centre at x + 0.5, so the covered indices are the whole
			// pixels the triangle's box can contain.
			int x0 = Math.Max(0, (int)Math.Ceiling(Math.Min(tri[0].X, Math.Min(tri[1].X, tri[2].X)) - 0.5f));
			int z0 = Math.Max(0, (int)Math.Ceiling(Math.Min(tri[0].Y, Math.Min(tri[1].Y, tri[2].Y)) - 0.5f));
			int x1 = Math.Min(width - 1, (int)Math.Floor(Math.Max(tri[0].X, Math.Max(tri[1].X, tri[2].X)) - 0.5f));
			int z1 = Math.Min(height - 1, (int)Math.Floor(Math.Max(tri[0].Y, Math.Max(tri[1].Y, tri[2].Y)) - 0.5f));
			for (int z = z0; z <= z1; z++)
			{
				for (int x = x0; x <= x1; x++)
				{
					Vector2 centre = new(x + 0.5f, z + 0.5f);
					double w0 = Edge(tri[1], tri[2], centre) / area;
					double w1 = Edge(tri[2], tri[0], centre) / area;
					double w2 = Edge(tri[0], tri[1], centre) / area;
					if (w0 < 0d || w1 < 0d || w2 < 0d)
					{
						continue;
					}
					Shade(v, i, w0, w1, w2, ground, texels, ((z * width) + x) * BytesPerTexel, ref counts);
				}
			}
		}
	}

	/// <summary>
	/// <c>psClusterFlow</c> (<c>water_cluster_flow.fx:148-180</c>) at one texel, blended into the target.
	/// </summary>
	private static void Shade(
		FlowVertex[] v,
		int first,
		double w0,
		double w1,
		double w2,
		RiverGroundHeight? ground,
		byte[] texels,
		int at,
		ref Counts counts)
	{
		Vector3 world = (v[first].Position * (float)w0) + (v[first + 1].Position * (float)w1) + (v[first + 2].Position * (float)w2);
		Vector2 flowDir = (v[first].Direction * (float)w0) + (v[first + 1].Direction * (float)w1) + (v[first + 2].Direction * (float)w2);
		Vector3 speeds = (v[first].Speeds * (float)w0) + (v[first + 1].Speeds * (float)w1) + (v[first + 2].Speeds * (float)w2);
		float shoreIndex = ((v[first].ShoreIndex * (float)w0) + (v[first + 1].ShoreIndex * (float)w1)) + (v[first + 2].ShoreIndex * (float)w2);
		float isStartEnd = ((v[first].IsStartEnd * (float)w0) + (v[first + 1].IsStartEnd * (float)w1)) + (v[first + 2].IsStartEnd * (float)w2);

		// fx:150-153: the terrain height is sampled 0.125 m back in X and Z, and h is the water surface
		// over it.
		if (ground == null || !ground(world.X - 0.125f, world.Z - 0.125f, out float terrainHeight))
		{
			counts.TexelsWithoutGround++;
			return;
		}
		float h = world.Y - terrainHeight;

		// fx:84-93, :161: the three u0 weights from the (interpolated) shore index; they sum to 1.
		float speed = (speeds.X * Math.Clamp((shoreIndex * 2f) - 1f, 0f, 1f))
			+ (speeds.Y * (1f - (2f * MathF.Abs(shoreIndex - 0.5f))))
			+ (speeds.Z * Math.Clamp(1f - (2f * shoreIndex), 0f, 1f));
		if (h <= 0f)
		{
			// fx:163-167: dry ground inside the ribbon gets no direction and no speed.
			flowDir = Vector2.Zero;
			speed = 0f;
		}
		else if (flowDir.LengthSquared() > 0f)
		{
			flowDir = Vector2.Normalize(flowDir);   // fx:170
		}
		speed /= MaxRiverFlowSpeed;   // fx:174

		// fx:45-61, :176: the packing (flowDir * 0.5 + 0.5, LinearStep(0, MAX_WATER_HEIGHT, h), speed).
		float srcR = (flowDir.X * 0.5f) + 0.5f;
		float srcG = (flowDir.Y * 0.5f) + 0.5f;
		float srcB = Math.Clamp(h / MaxWaterHeight, 0f, 1f);
		float srcA = speed;
		// fx:179: the second target carries 1 - IsStartEnd, which the blend states use as the factor.
		float factor = 1f - isStartEnd;

		// defines.fxh:301-302: SrcBlend = SRC1_ALPHA, DstBlend = INV_SRC1_ALPHA.
		float dstR = texels[at] / 255f;
		float dstG = texels[at + 1] / 255f;
		float dstB = texels[at + 2] / 255f;
		float dstA = texels[at + 3] / 255f;
		texels[at] = EncodeUnorm8((srcR * factor) + (dstR * (1f - factor)));
		texels[at + 1] = EncodeUnorm8((srcG * factor) + (dstG * (1f - factor)));
		texels[at + 2] = EncodeUnorm8((srcB * factor) + (dstB * (1f - factor)));
		// defines.fxh:303-304: the alpha channel keeps its own pair, SrcBlendAlpha = INV_DST_ALPHA and
		// DstBlendAlpha = ONE, so the factor does not enter it.
		texels[at + 3] = EncodeUnorm8(srcA + (dstA * (1f - srcA)));
	}

	/// <summary>
	/// The 2×2 signed area of <c>(a, b, p)</c> in double precision: the raster's barycentrics over a few
	/// hundred units of texel space.
	/// </summary>
	private static double Edge(Vector2 a, Vector2 b, Vector2 p)
	{
		return ((double)(b.X - a.X) * (p.Y - a.Y)) - ((double)(b.Y - a.Y) * (p.X - a.X));
	}

	/// <summary>
	/// The vertex position on the rasteriser's fixed-point grid: D3D's subpixel precision is 8 fractional
	/// bits, so a vertex snaps to 1/256 of a texel before coverage is decided. Not a shipped file value —
	/// a device rule; it is listed as INFERRED in <c>docs/anno1800/water/ANNO1800-WATER.md (old RIVER-FLOW-MAP)</c>.
	/// </summary>
	private static Vector2 Snap(Vector2 texel)
	{
		return new Vector2(MathF.Round(texel.X * 256f) / 256f, MathF.Round(texel.Y * 256f) / 256f);
	}

	// ------------------------------------------------------------------ dilate

	/// <summary>
	/// One <c>csDilateFlow</c> pass (<c>water_cluster_flow.fx:290-327</c>): a texel whose alpha is 0 takes
	/// the mean of the 3×3 neighbours whose alpha is not 0, and stays 0 when none is. An out-of-range
	/// neighbour reads 0 (<c>TEXELFETCH2D</c> is <c>Texture.Load</c>, <c>defines.fxh:160</c>).
	/// </summary>
	private static byte[] Dilate(byte[] src, int width, int height)
	{
		byte[] dst = (byte[])src.Clone();
		for (int z = 0; z < height; z++)
		{
			for (int x = 0; x < width; x++)
			{
				int at = ((z * width) + x) * BytesPerTexel;
				if (src[at + 3] > 0)
				{
					continue;
				}
				float r = 0f, g = 0f, b = 0f, a = 0f;
				int neighbours = 0;
				for (int dz = -1; dz <= 1; dz++)
				{
					for (int dx = -1; dx <= 1; dx++)
					{
						int sx = x + dx;
						int sz = z + dz;
						if (sx < 0 || sz < 0 || sx >= width || sz >= height)
						{
							continue;
						}
						int sat = ((sz * width) + sx) * BytesPerTexel;
						if (src[sat + 3] == 0)
						{
							continue;
						}
						r += src[sat] / 255f;
						g += src[sat + 1] / 255f;
						b += src[sat + 2] / 255f;
						a += src[sat + 3] / 255f;
						neighbours++;
					}
				}
				if (neighbours == 0)
				{
					continue;
				}
				dst[at] = EncodeUnorm8(r / neighbours);
				dst[at + 1] = EncodeUnorm8(g / neighbours);
				dst[at + 2] = EncodeUnorm8(b / neighbours);
				dst[at + 3] = EncodeUnorm8(a / neighbours);
			}
		}
		return dst;
	}

	// ------------------------------------------------------------------ reporting

	/// <summary>
	/// Prints the map's shape and every way it differs from the shipped build. The omissions are the
	/// parts of <c>water_cluster_flow.fx</c> this CPU build cannot run or cannot prove.
	/// </summary>
	private static void Report(RiverFlowMap map, Counts counts)
	{
		if (map.IsEmpty)
		{
			Log.Info("water.river.flowmap", "water    river flow map: no River spline carries a width and a WaterColor, so cInlandWaterClusterFlowTex is empty and psRiver has no flow field");
			if (counts.SkippedNoColour > 0)
			{
				Log.NotFound("NF-WATER-RIVER", "water.river.flowmap.colour", $"{counts.SkippedNoColour} river spline(s) carry no WaterColor, so they are neither drawn nor in the flow map (the engine's fallback colour is not recovered)");
			}
			if (counts.SkippedKind > 0)
			{
				Log.Omission("RO-WATER", "water.river.flowmap.lake", $"{counts.SkippedKind} lake/coastline spline(s) contribute no flow texels: no capture in this install shows a lake, and only psRiver reads this map (GetFlowDirections has one call site, water_inland_water.fx:663)");
			}
			return;
		}

		Log.Info("water.river.flowmap", $"water    river flow map: {map.Width}x{map.Height} RGBA8 texel(s), {map.Rivers} river(s), {map.CoveredTexels:N0} texel(s) with flow, 1 texel per world unit at origin ({map.Origin.X:0}, {map.Origin.Y:0}); the raster is the captured CHORD strip, two vertices per shipped knot, while the ribbon Water/RiverMesh.cs draws is the same knot interval flattened into the BezierCurve by the engine's tessellator (Water/RiverSpline.cs) - a deliberate split: the capture-derived texels are byte-exact against frame 100367's dump (tests/IslandEditor.Tests/RiverFlowMapTests.cs) and regenerating them from the subdivided curve would replace that reference with a viewer-derived field. uv = (worldXZ - origin) / size (water_cluster_flow.fx:131-176)");
		Log.Omission("RO-WATER", "water.river.flowmap.expand", "this CPU flow map (inspector only; no drawn pass reads it) has no csExpandFlow pass. The drawn GPU cluster maps run csExpandFlow -> InlandWater_TempFlowTex then csDilateFlow -> cluster texture as sub_141e41340 does (0x141e4165e / 0x141e416f6). Dilate returns on covered texels, so those keep the raw raster in both - consistent with frame 100367's dump (raw raster on 73 % of water texels); only the rim differs");
		Log.Omission("RO-WATER", "water.river.flowmap.clusters", "one map covers the union of every river's bounds, not one texture per connected cluster: the exe builds one cInlandWaterCluster per group (the captured colony01_c_01 group is 251x477 at (1715, 1865), inland-water audit §4). A union map is the same 1 m raster with empty margin, and uv = (worldXZ - origin) / size samples it identically; the per-cluster split is not captured");
		Log.Omission("RO-WATER", "water.river.flowmap.dump", "the map is not compared against a dumped texture in this repo: the build is checked against the five texels frame 100367's dump holds for colony01_c_01 (tests/IslandEditor.Tests/RiverFlowMapTests.cs, all five byte-exact including one covered by two rivers), not against the whole 251x477 map");
		if (counts.TexelsWithoutGround > 0)
		{
			Log.NotFound("NF-WATER-RIVER", "water.river.flowmap.ground", $"{counts.TexelsWithoutGround:N0} flow-map texel write(s) have no proven terrain height (water_cluster_flow.fx:150 samples the session height texture at PositionWS - (0.125, 0, 0.125)); those texels stay 0");
		}
		if (counts.PointsWithoutFlowSpeed > 0)
		{
			Log.NotFound("NF-WATER-RIVER", "water.river.flowmap.speeds", $"{counts.PointsWithoutFlowSpeed} river point(s) carry no u0 (FlowSpeed), so their three flow speeds are 0: the engine's value for such a point is not recovered");
		}
		if (counts.MissingRenderOrder > 0)
		{
			Log.Info("water.river.flowmap.order", $"water    {counts.MissingRenderOrder} river(s) store no RenderOrder; the serializer default is 0 (FUN_140da6080, +0x24), so they sort at 0, ties by spline index");
		}
		if (counts.SkippedNoColour > 0)
		{
			Log.NotFound("NF-WATER-RIVER", "water.river.flowmap.colour", $"{counts.SkippedNoColour} river spline(s) carry no WaterColor, so they are neither drawn nor in the flow map (the engine's fallback colour is not recovered)");
		}
		if (counts.SkippedKind > 0)
		{
			Log.Omission("RO-WATER", "water.river.flowmap.lake", $"{counts.SkippedKind} lake/coastline spline(s) contribute no flow texels: no capture in this install shows a lake, and only psRiver reads this map (GetFlowDirections has one call site, water_inland_water.fx:663)");
		}
		if (counts.SkippedNoWidth > 0)
		{
			Log.Omission("RO-WATER", "water.river.flowmap.width", $"{counts.SkippedNoWidth + counts.SkippedDegenerate} river spline(s) have fewer than two knots with a width (or two coincident knots), so no strip exists to rasterise — the same rule the ribbon mesh uses");
		}
	}
}

