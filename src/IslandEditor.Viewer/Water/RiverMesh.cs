using System.Numerics;
using System.Text;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>
/// One ribbon vertex: world position, the river's linear colour (already /255), the object's
/// <c>Turbidity</c> and the start/end fade the vertex shader would carry (<c>vsInlandWater</c>'s
/// <c>output.Alpha</c>, water_inland_water.fx:630-638).
/// </summary>
public readonly record struct RiverVertex(Vector3 Position, Vector3 Colour, float Turbidity, float Fade);

/// <summary>
/// One declared river or lake that is NOT built, with the single reason from the closed set
/// (<c>no WaterColor</c>, <c>no Width</c>, <c>degenerate spline (&lt;3 points / zero length)</c>,
/// <c>malformed knots (N)</c>, <c>not a River/Lake object</c>) and the object's own GUID and first
/// knot, so a person can find it in the island document. Every declared spline is either built or
/// listed here, which is what makes <c>declared = built + reported</c> hold per island.
/// </summary>
public readonly record struct RiverSkip(string? Guid, string Kind, Vector3? Position, string Reason);

/// <summary>One river's slice of <see cref="RiverMesh.Vertices"/> (two vertices per ribbon point).</summary>
public readonly record struct RiverStrip(string? Guid, int FirstVertex, int VertexCount, int Knots, int Points);

/// <summary>
/// The river ribbon mesh, built as the engine builds it. The rule is recovered from a GPU capture of
/// 24 rivers / 376 vertices (position error &lt;= 0.39 mm): two vertices per path point at
/// <c>p ± (w / 2) · perp</c>, where <c>w</c> is the point's width and <c>perp</c> is the left-hand
/// perpendicular of the normalised bisector of the unit XZ directions into and out of the point
/// (one segment at the ends, no mitre).
///
/// <para>
/// The points are the <em>flattened shipped spline</em>, not the knots: each knot interval is the cubic
/// Bézier the document carries (<c>o</c> handle of the knot, <c>i</c> handle of the next), flattened by
/// the engine's own tessellator rule (<see cref="RiverSpline"/>). The captured vertex buffer is two
/// vertices per knot — straight chords — so this is finer than the engine's upload; that is the one
/// deliberate deviation, printed as <c>RO-WATER water.river.spline.points</c> together with the A/B
/// diagnostic switch <c>ISLAND_RIVER_CHORD</c>. Everything else is the
/// captured rule applied to a denser polyline: <c>y</c> comes from the curve (equal to the knot's own
/// <c>p.y</c> at the knots), the width from the two knots' widths, and the perpendicular from the
/// neighbouring points exactly as before.
/// </para>
///
/// <para>
/// The per-river colour is the object's <c>WaterColor</c> (<c>0xAARRGGBB</c>) divided by 255 with no
/// sRGB decode: the captured <c>cInlandWaterColor</c> is exactly <c>(0x12, 0x9a, 0xb2) / 255</c>.
/// </para>
///
/// <para>
/// The point's normal/tangent/bitangent bytes are not recovered from the capture (the audit says so),
/// so the ribbon carries no normal; the shader uses the wave normal. <c>u0</c> (three flow speeds) is
/// carried on the knot and not used here: the flow field is built by <see cref="RiverFlowMap"/>.
/// </para>
/// </summary>
public sealed record RiverMesh(
	RiverVertex[] Vertices,
	uint[] Indices,
	RiverStrip[] Strips,
	int Rivers,
	int Lakes,
	int Skipped,
	int SkippedNoColour,
	int SkippedNoWidth,
	int MissingTurbidity,
	int MissingTangent,
	int Segments,
	/// <summary>River splines the island declares (every object whose water role is <c>River</c>).</summary>
	int RiversDeclared,
	/// <summary>Lake splines the island declares.</summary>
	int LakesDeclared,
	/// <summary>Every declared spline that is not built, with its reason.</summary>
	IReadOnlyList<RiverSkip> Skips)
{
	/// <summary>Vertex stride in bytes (position 12 + colour 12 + turbidity 4 + fade 4 = 32).</summary>
	public const int Stride = 32;

	/// <summary>
	/// <c>cInlandWaterTurbidity</c> for a river object whose document carries no <c>&lt;Turbidity&gt;</c>.
	/// The field's storage default (0) is not a usable substitution: the shipped shore term is
	/// <c>opacity = saturate(length(positionWS - scenePositionWS) * 6 * cInlandWaterTurbidity)</c> and
	/// <c>waterColor = lerp(refractionColorSample, waterColor, opacity)</c>
	/// (<c>water_inland_water.fx:1036-1038</c>), so at 0 the surface becomes the raw scene sample — the
	/// bed with no water — while the capture never binds 0. The only river family whose objects ship no
	/// turbidity is the <c>WaterColor</c> 3,28,50 family (72 islands, e.g. <c>moderate_c_01</c>'s 22
	/// rivers and <c>campaign_moderate_player01_01</c>'s 5, all of them absent), and the engine draws it
	/// with <b>cInlandWaterTurbidity = 1.0</b> in <c>anno1800_frame21198</c> and
	/// <c>anno1800_frame41884</c> (<c>docs/anno1800/water/INLAND.md</c> §3, set C-1..C-4). This is the
	/// captured value of the family that ships none, used for every river that ships none, and it is
	/// reported every run (<c>NF-WATER-RIVER water.river.turbidity</c>); it is not a value read from the
	/// island document.
	/// </summary>
	public const float DefaultTurbidity = 1f;

	/// <summary>
	/// Diagnostic (<c>ISLAND_RIVER_CHORD=1</c>): build the ribbon as two vertices per knot — the chord
	/// strip the GPU capture shows — instead of flattening the shipped cubic. It exists so a
	/// with/without frame diff is one binary and one environment variable; two builds are not comparable
	/// here because every other change in the tree (post, terrain, props) also moves the frame. It is a
	/// diagnostic, not a rendering option, and it says so in the log.
	/// </summary>
	private static readonly bool ChordStrip = Environment.GetEnvironmentVariable("ISLAND_RIVER_CHORD") == "1";

	public static RiverMesh Build(IReadOnlyList<WaterSpline> splines)
	{
		if (ChordStrip)
		{
			Log.Omission("RO-WATER", "water.river.spline.diagnostic",
				"water river ribbon: ISLAND_RIVER_CHORD=1 (diagnostic) - the ribbon is two vertices per knot, i.e. the chord strip the GPU capture shows, so the shipped BezierCurve is not flattened; this is the A/B arm for a frame diff, not a rendering option");
		}
		List<RiverVertex> vertices = new();
		List<uint> indices = new();
		List<RiverStrip> strips = new();
		List<RiverSpline.Sample> points = new();
		int rivers = 0, lakes = 0, skipped = 0, skippedNoColour = 0, skippedNoWidth = 0, missingTurbidity = 0;
		int missingTangent = 0, segments = 0;
		int riversDeclared = 0, lakesDeclared = 0;
		List<RiverSkip> skips = new();
		// One reason per declared spline that is not built, from the closed set. The first knot is the
		// locator: a GUID alone is not searchable in a FileDB document by hand.
		void Report(WaterSpline spline, string reason)
		{
			Vector3? position = spline.Knots.Count > 0 ? spline.Knots[0].Position : null;
			skips.Add(new RiverSkip(spline.Guid, spline.Kind ?? "?", position, reason));
			if (position is { } p)
			{
				Console.WriteLine($"water    river/lake not built: {spline.Kind} {spline.Guid} at ({p.X:0.##}, {p.Y:0.##}, {p.Z:0.##}) - {reason}");
			}
			else
			{
				Console.WriteLine($"water    river/lake not built: {spline.Kind} {spline.Guid} - {reason}");
			}
		}
		foreach (WaterSpline spline in splines)
		{
			// Rivers and lakes both become a strip. The river rule is recovered from a GPU capture; the
			// lake rule is not (no capture shows a lake), so a lake uses the same strip and the caller
			// reports that inference.
			//
			// The accounting is exact: every spline the island declares as River or Lake is either built
			// or reported here with exactly one reason, so declared = built + reported holds per island
			// (the caller prints the balance). A CoastLine is not declared inland water and is not
			// counted at all.
			bool isRiver = spline.Kind == "River";
			bool isLake = spline.Kind == "Lake";
			if (isRiver)
			{
				riversDeclared++;
			}
			if (isLake)
			{
				lakesDeclared++;
			}
			if (!isRiver && !isLake)
			{
				continue;
			}
			// A knot the document declares but the reader could not parse is reported as such rather
			// than as a plain degenerate spline: the two have different fixes.
			if (spline.MalformedKnots > 0 && spline.Knots.Count < (isLake ? 3 : 2))
			{
				skipped++;
				Report(spline, $"malformed knots ({spline.MalformedKnots})");
				continue;
			}
			if (spline.Knots.Count < (isLake ? 3 : 2))
			{
				skipped++;
				Report(spline, "degenerate spline (<3 points / zero length)");
				continue;
			}
			if (spline.WaterColorArgb is not { } argb)
			{
				skippedNoColour++;
				Report(spline, "no WaterColor");
				continue;
			}
			Vector3 colour = new(
				((argb >> 16) & 0xFF) / 255f,
				((argb >> 8) & 0xFF) / 255f,
				(argb & 0xFF) / 255f);
			// cInlandWaterTurbidity (water_inland_water.fx:1036) from the object's <Turbidity>, whose
			// document field is the float's IEEE-754 bits in an Int32 (IslandWater.FloatBits). 263 of the
			// 521 shipped rivers carry no <Turbidity>; their value is the captured default of the family
			// that ships none (DefaultTurbidity) and the count is reported.
			float turbidity = spline.Turbidity ?? DefaultTurbidity;
			if (spline.Turbidity is null)
			{
				missingTurbidity++;
			}
			// RenderFlags absent is 3 on the 24 captured rivers (inland-water audit §1); it is the
			// start/end fade only (water_inland_water.fx:630-638).
			int flags = spline.RenderFlags ?? 3;
			if (spline.Kind == "Lake")
			{
				// A lake is a closed spline and its knots carry no per-knot width, so the river strip
				// rule cannot build it. The surface here is the knot polygon filled from its centroid
				// (INFERRED: no capture shows a lake; the caller reports that). y is the knots' own y.
				if (spline.Knots.Count < 3)
				{
					// Unreachable: the prologue rejects a lake below three knots with the same reason.
					skipped++;
					Report(spline, "degenerate spline (<3 points / zero length)");
					continue;
				}
				uint lakeBase = (uint)vertices.Count;
				Vector3 centre = Vector3.Zero;
				foreach (WaterKnot knot in spline.Knots)
				{
					centre += knot.Position;
				}
				centre /= spline.Knots.Count;
				vertices.Add(new RiverVertex(centre, colour, turbidity, 1f));
				foreach (WaterKnot knot in spline.Knots)
				{
					vertices.Add(new RiverVertex(knot.Position, colour, turbidity, 1f));
				}
				for (int i = 0; i < spline.Knots.Count; i++)
				{
					indices.Add(lakeBase);
					indices.Add(lakeBase + 1 + (uint)i);
					indices.Add(lakeBase + 1 + (uint)((i + 1) % spline.Knots.Count));
				}
				lakes++;
				continue;
			}
			List<WaterKnot> knots = spline.Knots.Where(k => k.Width is > 0f).ToList();
			if (knots.Count < 2)
			{
				skippedNoWidth++;
				// The engine's default for a river without <Width> is NOT FOUND (no capture shows one and
				// no shipped file states it), so the river stays unbuilt and says why - a default width
				// would be an invented value.
				Report(spline, "no Width (engine default NOT FOUND)");
				continue;
			}
			int start = vertices.Count;
			uint baseIndex = (uint)vertices.Count;
			// The ribbon points: the knots, and between two knots the flattened shipped cubic (or, with
			// the diagnostic, just the next knot — the captured chord strip).
			points.Clear();
			points.Add(new RiverSpline.Sample(knots[0].Position, knots[0].Width!.Value));
			for (int k = 1; k < knots.Count; k++)
			{
				if (ChordStrip)
				{
					points.Add(new RiverSpline.Sample(knots[k].Position, knots[k].Width!.Value));
					continue;
				}
				RiverSpline.Flatten(knots[k - 1], knots[k], points, ref segments, ref missingTangent);
			}
			bool built = true;
			int ribbonPoints = points.Count;
			for (int i = 0; i < ribbonPoints; i++)
			{
				Vector3 p = points[i].Position;
				Vector2 dirIn = i > 0 ? Direction(points[i - 1].Position, p) : Vector2.Zero;
				Vector2 dirOut = i < ribbonPoints - 1 ? Direction(p, points[i + 1].Position) : Vector2.Zero;
				if (dirIn == Vector2.Zero && dirOut == Vector2.Zero)
				{
					built = false;
					break;
				}
				if (dirIn == Vector2.Zero)
				{
					dirIn = dirOut;
				}
				if (dirOut == Vector2.Zero)
				{
					dirOut = dirIn;
				}
				Vector2 bisector = dirIn + dirOut;
				if (bisector.LengthSquared() < 1e-8f)
				{
					// A 180 degree turn: fall back to the left perpendicular of the incoming segment.
					bisector = new Vector2(-dirIn.Y, dirIn.X);
				}
				bisector = Vector2.Normalize(bisector);
				Vector2 perp = new(-bisector.Y, bisector.X);
				Vector3 offset = new(perp.X, 0f, perp.Y);
				float halfWidth = points[i].Width * 0.5f;
				float fade = (i == 0 && (flags & 1) != 0) || (i == ribbonPoints - 1 && (flags & 2) != 0) ? 0f : 1f;
				vertices.Add(new RiverVertex(p + offset * halfWidth, colour, turbidity, fade));
				vertices.Add(new RiverVertex(p - offset * halfWidth, colour, turbidity, fade));
			}
			if (!built)
			{
				vertices.RemoveRange(start, vertices.Count - start);
				skipped++;
				Report(spline, "degenerate spline (<3 points / zero length)");
				continue;
			}
			// Triangle strip (L0,R0,L1,R1,...) expanded to a triangle list; culling is off, so the
			// winding does not matter.
			for (int i = 0; i < ribbonPoints - 1; i++)
			{
				uint l0 = baseIndex + (uint)(i * 2);
				uint r0 = l0 + 1;
				uint l1 = l0 + 2;
				uint r1 = l0 + 3;
				indices.Add(l0); indices.Add(r0); indices.Add(l1);
				indices.Add(r0); indices.Add(r1); indices.Add(l1);
			}
			strips.Add(new RiverStrip(spline.Guid, start, vertices.Count - start, knots.Count, ribbonPoints));
			rivers++;
		}
		return new RiverMesh(
			vertices.ToArray(),
			indices.ToArray(),
			strips.ToArray(),
			rivers,
			lakes,
			skipped,
			skippedNoColour,
			skippedNoWidth,
			missingTurbidity,
			missingTangent,
			segments,
			riversDeclared,
			lakesDeclared,
			skips);
	}

	/// <summary>
	/// Per-river height report over the vertices actually drawn: the range of
	/// <c>river y − ground y</c>, the range of both, and how many vertices sit above the ground. The
	/// flow map's own height channel is the same quantity (<c>water_cluster_flow.fx:150-153</c>), so this
	/// is the number that decides whether a ribbon lies in its channel.
	/// </summary>
	/// <returns>One line per river plus a summary, or null when no vertex has a proven ground height.</returns>
	public string? HeightReport(RiverGroundHeight ground)
	{
		StringBuilder text = new();
		int aboveTotal = 0, measuredTotal = 0;
		float minRiver = float.MaxValue, maxRiver = float.MinValue;
		float minGround = float.MaxValue, maxGround = float.MinValue;
		for (int s = 0; s < Strips.Length; s++)
		{
			RiverStrip strip = Strips[s];
			int above = 0, measured = 0;
			float maxGap = 0f;
			for (int v = strip.FirstVertex; v < strip.FirstVertex + strip.VertexCount; v++)
			{
				Vector3 position = Vertices[v].Position;
				if (!ground(position.X - 0.125f, position.Z - 0.125f, out float groundY))
				{
					continue;
				}
				measured++;
				float gap = position.Y - groundY;
				if (MathF.Abs(gap) > maxGap)
				{
					maxGap = MathF.Abs(gap);
				}
				if (gap > 0f)
				{
					above++;
				}
				minRiver = MathF.Min(minRiver, position.Y);
				maxRiver = MathF.Max(maxRiver, position.Y);
				minGround = MathF.Min(minGround, groundY);
				maxGround = MathF.Max(maxGround, groundY);
			}
			aboveTotal += above;
			measuredTotal += measured;
			if (measured > 0)
			{
				text.AppendLine($"water    river heights {s}: {strip.Knots} knot(s) -> {strip.Points} point(s), {strip.VertexCount} vertex/vertices, max |river y - ground y| {maxGap:0.###}, {above} above ground");
			}
		}
		if (measuredTotal == 0)
		{
			return null;
		}
		text.Append($"water    river flow height: river y {minRiver:0.###}..{maxRiver:0.###}  ground {minGround:0.###}..{maxGround:0.###}  {aboveTotal}/{measuredTotal} ribbon vertex(es) with river above ground (water_cluster_flow.fx:150-153)");
		return text.ToString();
	}

	/// <summary>
	/// Per-river report of the ribbon's <b>centre line</b> against a ground field: <c>river y − ground y</c>
	/// at the centre point, and <c>river y − bed y</c> where the bed is the lowest ground sample across
	/// the ribbon's own width. A ribbon pair is <c>p ± perp·w/2</c>, so the centre and the width are the
	/// midpoint and the half-distance of a pair, exactly.
	/// <para>
	/// The centre line is what decides whether a surface lies in its channel; the vertex-pair report
	/// (<see cref="HeightReport"/>) mixes in the two shore edges, which are on the bank by construction.
	/// </para>
	/// </summary>
	/// <param name="ground">World height at a world XZ; <c>false</c> when the field does not cover it.</param>
	/// <param name="name">What the field is, for the log line.</param>
	public string? SurfaceReport(RiverGroundHeight ground, string name)
	{
		StringBuilder text = new();
		int aboveBedTotal = 0, measuredTotal = 0, aboveCentreTotal = 0;
		float meanSum = 0f, maxGap = float.MinValue, minGap = float.MaxValue;
		for (int s = 0; s < Strips.Length; s++)
		{
			RiverStrip strip = Strips[s];
			int points = strip.VertexCount / 2;
			int aboveBed = 0, measured = 0;
			float sum = 0f, worst = float.MinValue, best = float.MaxValue;
			float bedMean = 0f;
			for (int i = 0; i < points; i++)
			{
				Vector3 a = Vertices[strip.FirstVertex + (i * 2)].Position;
				Vector3 b = Vertices[strip.FirstVertex + (i * 2) + 1].Position;
				Vector3 centre = (a + b) * 0.5f;
				Vector3 across = a - b;
				float half = across.Length() * 0.5f;
				Vector3 perp = half > 1e-6f ? across / (half * 2f) : Vector3.Zero;
				if (!ground(centre.X, centre.Z, out float centreGround))
				{
					continue;
				}
				float bed = centreGround;
				bool covered = true;
				for (int k = -2; k <= 2; k++)
				{
					if (!ground(centre.X + (perp.X * half * 0.5f * k), centre.Z + (perp.Z * half * 0.5f * k), out float h))
					{
						covered = false;
						break;
					}
					bed = MathF.Min(bed, h);
				}
				if (!covered)
				{
					continue;
				}
				measured++;
				float gap = centre.Y - centreGround;
				float overBed = centre.Y - bed;
				sum += gap;
				bedMean += overBed;
				worst = MathF.Max(worst, gap);
				best = MathF.Min(best, gap);
				if (gap > 0f)
				{
					aboveCentreTotal++;
				}
				if (overBed > 0f)
				{
					aboveBed++;
				}
			}
			aboveBedTotal += aboveBed;
			measuredTotal += measured;
			if (measured > 0)
			{
				meanSum += sum;
				maxGap = MathF.Max(maxGap, worst);
				minGap = MathF.Min(minGap, best);
				text.AppendLine($"water    river surface {s} ({name}): {measured} centre point(s), river y - ground y mean {sum / measured:0.###} min {best:0.###} max {worst:0.###}, river y - bed y mean {bedMean / measured:0.###}, {aboveBed}/{measured} with surface above the bed");
			}
		}
		if (measuredTotal == 0)
		{
			return null;
		}
		text.Append($"water    river surface ({name}): {aboveCentreTotal}/{measuredTotal} centre point(s) with river above ground, mean river y - ground y {meanSum / measuredTotal:0.###}, range {minGap:0.###}..{maxGap:0.###}; {aboveBedTotal}/{measuredTotal} with river above the bed of its own width");
		return text.ToString();
	}

	private static Vector2 Direction(Vector3 from, Vector3 to)
	{
		Vector2 d = new(to.X - from.X, to.Z - from.Z);
		return d.LengthSquared() > 1e-12f ? Vector2.Normalize(d) : Vector2.Zero;
	}
}
