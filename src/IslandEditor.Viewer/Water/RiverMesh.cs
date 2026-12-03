using System.Globalization;
using System.Numerics;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Sequence;

using IslandEditor.Core.Logging;

using IslandEditor.Rendering;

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

/// <summary>
/// One built spline's slice of <see cref="RiverMesh.Vertices"/>: a river is two vertices per ribbon
/// point, a lake is one vertex per stored path point (<see cref="Lake"/> true).
/// </summary>
public readonly record struct RiverStrip(string? Guid, int FirstVertex, int VertexCount, int Knots, int Points, bool Lake);

/// <summary>
/// The river ribbon mesh, built as the engine builds it. Two vertices per path point at
/// <c>p ± (w / 2) · perp</c>, where <c>w</c> is the point's width and <c>perp</c> is the horizontal
/// perpendicular (<c>n = normalize(t.z, −t.x)</c>) of the normalised bisector of the unit XZ
/// directions into and out of the point, one segment at the ends, no mitre. That offset rule is the
/// <b>same in both games</b>: Anno 1800's capture (24 rivers / 376 vertices, position error ≤ 0.39 mm)
/// and Anno 117's vertex-by-vertex check (frame 12088, 67/67 points / 134 vertices on three islands;
/// frames 25932/21767 too — 294 vertices, 11 rivers, 5 islands, residual ≤ 0.0015) both use it.
///
/// <para>
/// The games differ only in the frame <b>tangent T</b>, which this mesh does not carry: 1800 uses the
/// 3D bisector of the unit segment directions, 117 the normalised <b>central chord</b>
/// <c>p[k+1] − p[k−1]</c> (trunk <c>docs/anno117/WATER.md</c> "The 117 river strip rule": the chord
/// makes the 117 normal/tangent 134/134 bytes byte-exact). T exists in the shipped N/T/B vertex
/// columns; <see cref="RiverVertex"/> has position/colour/turbidity/fade only, so the ribbon geometry
/// is one rule for both games and the per-game T is not encoded here.
/// </para>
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
/// carried on the knot and not used here: the flow field is built on the GPU by the shipped water_cluster_flow.fx (Dx12Viewer.ShippedInlandWater).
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
	/// <summary>
	/// 1800 river/lake objects that ship no <c>&lt;WaterColor&gt;</c> and were drawn with the property
	/// serializer's own default. The default is the engine's, not a viewer value: the
	/// <c>CPropertyLake</c> serializer <c>FUN_14105e000</c> and the <c>CPropertyRiver</c> serializer
	/// <c>FUN_140da6080</c> both default <c>WaterColor</c> to <c>0xff0a5596</c> (RGB 10, 85, 150),
	/// <c>RenderFlags</c> to 3 and a river's <c>Turbidity</c> to 1.0
	/// (<c>anno-editor-trunk/docs/anno1800/WATER.md</c> §"serializers", address + string
	/// <c>0x145143cb0</c> = "LakeType"). 4 of the 6 shipped 1800 lakes declare no colour; before this
	/// default they were reported as unbuildable, i.e. absent from the frame.
	/// </summary>
	int DefaultedWaterColor,
	int Segments,
	/// <summary>
	/// Lakes whose ear-clipping fallback fired (a polygon with no valid ear, e.g. self-intersecting).
	/// The mesh still gets n-2 triangles; the count exists so the caller can report it instead of
	/// pretending the triangulation was clean.
	/// </summary>
	int LakeFallbacks,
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
	/// <c>anno1800_frame41884</c> (<c>docs/anno1800/water/ANNO1800-WATER.md (old INLAND)</c> §3, set C-1..C-4). This is the
	/// captured value, and the exe confirms it is the serializer's default (2026-11-24, Ghidra):
	/// CPropertyRiver FUN_140da6080 holds Turbidity at +0x20, compares |Turbidity| against 1.0
	/// (0x3f800000, epsilon test) and skips the write when equal - an absent &lt;Turbidity&gt; IS 1.0.
	/// Two sources: the exe and the two captured frames.
	/// </summary>
	public const float DefaultTurbidity = 1f;

	/// <summary>
	/// <c>cInlandWaterColor</c> for a 1800 river/lake object whose document carries no
	/// <c>&lt;WaterColor&gt;</c>: the property serializers' own default <c>0xff0a5596</c>
	/// (<c>CPropertyRiver</c> <c>FUN_140da6080</c>, <c>CPropertyLake</c> <c>FUN_14105e000</c>;
	/// <c>anno-editor-trunk/docs/anno1800/WATER.md</c> §"serializers"). The engine writes this default
	/// into the object's property block before serialising, so a document that omits the field is a
	/// document whose value IS this colour — it is not a viewer stand-in. Bytes/255, no sRGB decode,
	/// like every other <c>WaterColor</c>. 4 of the 6 shipped 1800 lakes carry no colour.
	/// </summary>
	/// Read from Anno1800.exe (the serializer immediates, <see cref="InlandWaterDefaults"/>); null when the exe is not served.
	public static int? DefaultWaterColorArgb(bool lake) => lake ? IslandEditor.Viewer.Water.InlandWaterDefaults.LakeColorArgb : IslandEditor.Viewer.Water.InlandWaterDefaults.RiverColorArgb;

	/// <summary>
	/// Diagnostic (<c>ISLAND_RIVER_CHORD=1</c>): build the ribbon as two vertices per knot — the chord
	/// strip the GPU capture shows — instead of flattening the shipped cubic. It exists so a
	/// with/without frame diff is one binary and one environment variable; two builds are not comparable
	/// here because every other change in the tree (post, terrain, props) also moves the frame. It is a
	/// diagnostic, not a rendering option, and it says so in the log.
	/// </summary>
	private static readonly bool ChordStrip = ViewerSwitches.RiverChord;

	public static RiverMesh Build(IReadOnlyList<WaterSpline> splines, GameId game = GameId.Anno1800)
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
		int missingTangent = 0, segments = 0, lakeFallbacks = 0, defaultedWaterColor = 0;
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
			// Rivers and lakes are two different, both settled rules: a river is the captured ribbon
			// strip, a lake is the stored polygon ear-clipped in XZ (below). Neither inherits the other.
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
			// A 1800 river/lake object that ships no <WaterColor> is drawn by the engine with the
			// property serializer's default 0xff0a5596 (FUN_140da6080 / FUN_14105e000, trunk
			// docs/anno1800/WATER.md §"serializers"), not left undrawn and not given a viewer colour.
			// 117 has no WaterColor field at all, so this default applies to 1800 only; a 117 spline
			// with no colour stays reported (its colours live in ColorDeep/ColorShallow).
			int? argb = spline.WaterColorArgb;
			if (argb is null && game == GameId.Anno1800)
			{
				argb = DefaultWaterColorArgb(spline.Kind == "Lake");
				defaultedWaterColor++;
			}
			if (argb is not { } argbValue)
			{
				skippedNoColour++;
				// 1800 objects carry an ARGB <WaterColor>; 117 objects carry a three-float
				// <ScatterColor> (the captured cbInlandWater.cIWScatterColor mirrors it, frame 21767
				// eid 8424). The viewer's inland shader takes the surface colour from the vertex (the
				// 1800 rule) while 117's shipped psRiver/psLake take it from cIWColorDeep/Shallow +
				// cIWScatterColor, so the field is reported, never substituted into the wrong slot.
				if (spline.ColorDeep is { } deep && spline.ColorShallow is { } shallow)
				{
					// CONFIRMED (capture 12088): these document fields ARE cbInlandWater.cIWColorDeep /
					// cIWColorShallow — the captured triples (0.215686, 0.25098, 0.290196 and 0.258824,
					// 0.301961, 0.34902) equal this node's values digit for digit. The engine sets them
					// as per-draw constants; the viewer's water path still binds the 1800 per-vertex
					// colour, so the 117 draw is not implemented and is reported, not substituted.
					Report(spline,
						$"117 ColorDeep ({TripleText(deep)}) / ColorShallow ({TripleText(shallow)}) present " +
						"(CONFIRMED = cbInlandWater.cIWColorDeep/.cIWColorShallow, capture 12088); the 117 per-draw " +
						"constant path (+ cIWScatterColor, water_inland_water.fx:956-963/1168) is NOT implemented");
				}
				else if (spline.ScatterColor is { } scatter)
				{
					Report(spline,
						$"117 ScatterColor ({TripleText(scatter)}) present, but the object declares no " +
						"ColorDeep/ColorShallow; the 117 inland colour path is NOT implemented");
				}
				else
				{
					Report(spline, "no WaterColor / ScatterColor / ColorDeep / ColorShallow");
				}
				continue;
			}
			Vector3 colour = new(
				((argbValue >> 16) & 0xFF) / 255f,
				((argbValue >> 8) & 0xFF) / 255f,
				(argbValue & 0xFF) / 255f);
			// cInlandWaterTurbidity (water_inland_water.fx:1036) from the object's <Turbidity>, whose
			// document field is the float's IEEE-754 bits in an Int32 (IslandWater.FloatBits). 263 of the
			// 521 shipped rivers carry no <Turbidity>; absent = the serializer default 1.0 (FUN_140da6080,
			// DefaultTurbidity) and the count is reported as information.
			float turbidity = spline.Turbidity ?? DefaultTurbidity;
			if (spline.Turbidity is null)
			{
				missingTurbidity++;
			}
			// RenderFlags absent = 3: the river property serializer's own default (CPropertyRiver
			// FUN_140da6080 writes RenderFlags 3 before serialising, docs/anno1800/water/ANNO1800-WATER.md C5.3;
			// the CPropertyLake serializer FUN_14105e000 writes the same RenderFlags 3 / WaterColor 0xff0a5596,
			// catalog §29/§30),
			// matching the 24 captured rivers; it drives the start/end fade only (water_inland_water.fx:630-638).
			int flags = spline.RenderFlags ?? (spline.Kind == "Lake" ? IslandEditor.Viewer.Water.InlandWaterDefaults.LakeRenderFlags : IslandEditor.Viewer.Water.InlandWaterDefaults.RiverRenderFlags) ?? 0; // serializer defaults read from the exe
			if (spline.Kind == "Lake")
			{
				// CONFIRMED lake rule (Claude session 2026-11-15: 14 lakes, 9 islands, 2 frames
				// byte-exact against Anno 1800's inland_mesh::lake_mesh, FUN_141e3f440): one vertex
				// per stored path point at its own y, and the closed XZ polygon ear-clipped into
				// n-2 triangles. The engine's vertex bytes are fixed there (N/T/B constant,
				// uv/flow/flags zero); this vertex carries none of those channels, so there is
				// nothing to compute for them. cIWHeightOffset is 0 in every captured inland draw,
				// so the height is the stored y: a lake that sits below the viewer's terrain is
				// drawn at that y, never snapped to the ground.
				int ring = spline.Knots.Count;
				uint lakeBase = (uint)vertices.Count;
				Vector3[] lakePoints = new Vector3[ring];
				for (int i = 0; i < ring; i++)
				{
					lakePoints[i] = spline.Knots[i].Position;
					vertices.Add(new RiverVertex(lakePoints[i], colour, turbidity, 1f));
				}
				int beforeIndices = indices.Count;
				int fallbacks = 0;
				if (!EarClip(lakePoints, indices, lakeBase, ref fallbacks))
				{
					indices.RemoveRange(beforeIndices, indices.Count - beforeIndices);
					vertices.RemoveRange((int)lakeBase, ring);
					skipped++;
					Report(spline, "degenerate lake polygon (zero XZ area)");
					continue;
				}
				lakeFallbacks += fallbacks;
				strips.Add(new RiverStrip(spline.Guid, (int)lakeBase, ring, ring, ring, Lake: true));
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
				// The offset direction is the SAME rule in both games (CONFIRMED: frame 12088, 67 of 67
				// path points / 134 vertices on three islands; frames 25932/21767 too — 294 vertices, 11
				// rivers, 5 islands, position residual <= 0.0015, trunk docs/anno117/WATER.md "The 117
				// river strip rule"): the left perpendicular of the normalised bisector of the unit XZ
				// directions into and out of the point, one segment at the ends, no mitre. The shipped
				// form is n = normalize(t.z, -t.x) with
				// t = normalize_xz(p_k - p_{k-1}) + normalize_xz(p_{k+1} - p_k).
				//
				// The two games differ in the FRAME TANGENT T, not in this offset: 1800 uses the 3D
				// bisector of the unit segment directions, 117 the normalised central chord
				// p_{k+1} - p_{k-1} (the same document: 134/134 normal/tangent bytes byte-exact only with
				// the chord). T exists only in the shipped N/T/B vertex columns, which this mesh does not
				// build (RiverVertex carries position/colour/turbidity/fade), so the ribbon geometry is
				// one rule for both games and the per-game T is not encoded here.
				Vector2 dirIn = i > 0 ? Direction(points[i - 1].Position, p) : Vector2.Zero;
				Vector2 dirOut = i < ribbonPoints - 1 ? Direction(p, points[i + 1].Position) : Vector2.Zero;
				Vector2 tangent;
				if (dirIn == Vector2.Zero && dirOut == Vector2.Zero)
				{
					tangent = Vector2.Zero;
				}
				else
				{
					if (dirIn == Vector2.Zero)
					{
						dirIn = dirOut;
					}
					if (dirOut == Vector2.Zero)
					{
						dirOut = dirIn;
					}
					tangent = dirIn + dirOut;
					if (tangent.LengthSquared() < 1e-8f)
					{
						// A 180 degree turn: fall back to the left perpendicular of dirIn (the shipped
						// form's own degenerate fallback), so the ribbon still has an offset.
						tangent = new Vector2(-dirIn.Y, dirIn.X);
					}
					else
					{
						tangent = Vector2.Normalize(tangent);
					}
				}
				if (tangent == Vector2.Zero)
				{
					built = false;
					break;
				}
				Vector2 perp = new(-tangent.Y, tangent.X);
				Vector3 offset = new(perp.X, 0f, perp.Y);
				float halfWidth = points[i].Width * 0.5f;
				float fade = (i == 0 && (flags & 1) != 0) || (i == ribbonPoints - 1 && (flags & 2) != 0) ? 0f : 1f;
				// The engine's pair order, from FUN_141e3fff0's vertex layout: the FIRST vertex is the
				// LEFT shore = p + (w/2)·B, with B the bitangent pointing right→left; with our
				// left-hand perpendicular perp = (−t.y, t.x) the engine's B is −perp, so the left shore
				// is p − (w/2)·perp and the right shore (second, IVF_IS_RIGHT_SHORE) is p + (w/2)·perp.
				// The flow map emits the same order; the triangle list's winding is irrelevant to the
				// frame because the water PSOs rasterize with CullMode NONE.
				vertices.Add(new RiverVertex(p - offset * halfWidth, colour, turbidity, fade));
				vertices.Add(new RiverVertex(p + offset * halfWidth, colour, turbidity, fade));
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
			strips.Add(new RiverStrip(spline.Guid, start, vertices.Count - start, knots.Count, ribbonPoints, Lake: false));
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
			defaultedWaterColor,
			segments,
			lakeFallbacks,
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
			if (strip.Lake)
			{
				// A lake is a polygon, not a vertex-pair ribbon: the pair arithmetic below does not
				// describe it, and its height is the stored path y by rule (cIWHeightOffset = 0).
				continue;
			}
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
			if (strip.Lake)
			{
				continue;
			}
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

	/// <summary>
	/// Each lake's stored surface against the island's own ground: the lake path's y (the engine draws the lake at
	/// each point's y, FUN_141e3f440, with cInlandWaterHeightOffset 0) and the ground the island data gives inside the
	/// polygon, sampled on a grid of <paramref name="step"/> world units (point-in-polygon in XZ). A sample whose ground
	/// is above the surface is a place the depth test hides the lake - in the game as in the viewer.
	/// </summary>
	public string? LakeSurfaceReport(RiverGroundHeight ground, string name, float step)
	{
		StringBuilder text = new();
		for (int s = 0; s < Strips.Length; s++)
		{
			RiverStrip strip = Strips[s];
			if (!strip.Lake || strip.VertexCount < 3)
			{
				continue;
			}
			Vector2[] ring = new Vector2[strip.VertexCount];
			float surfaceMin = float.MaxValue, surfaceMax = float.MinValue;
			Vector2 min = new(float.MaxValue), max = new(float.MinValue);
			for (int i = 0; i < strip.VertexCount; i++)
			{
				Vector3 p = Vertices[strip.FirstVertex + i].Position;
				ring[i] = new Vector2(p.X, p.Z);
				surfaceMin = MathF.Min(surfaceMin, p.Y);
				surfaceMax = MathF.Max(surfaceMax, p.Y);
				min = Vector2.Min(min, ring[i]);
				max = Vector2.Max(max, ring[i]);
			}
			int inside = 0, measured = 0, buried = 0;
			float groundMin = float.MaxValue, groundMax = float.MinValue;
			for (float z = min.Y + (step * 0.5f); z < max.Y; z += step)
			{
				for (float x = min.X + (step * 0.5f); x < max.X; x += step)
				{
					if (!Inside(ring, x, z))
					{
						continue;
					}
					inside++;
					if (!ground(x, z, out float h))
					{
						continue;
					}
					measured++;
					groundMin = MathF.Min(groundMin, h);
					groundMax = MathF.Max(groundMax, h);
					if (h > surfaceMax)
					{
						buried++;
					}
				}
			}
			string where = $"{strip.Guid ?? "(no guid)"} at ({(min.X + max.X) * 0.5f:0.##}, {(min.Y + max.Y) * 0.5f:0.##}), {max.X - min.X:0.##} x {max.Y - min.Y:0.##} WS, {strip.VertexCount} point(s)";
			text.AppendLine(measured == 0
				? $"water    lake surface ({name}): {where}: surface y {surfaceMin:0.###}..{surfaceMax:0.###}; NOT FOUND ground under it ({inside} sample(s) inside, none covered by {name})"
				: $"water    lake surface ({name}): {where}: surface y {surfaceMin:0.###}..{surfaceMax:0.###}, ground inside {groundMin:0.###}..{groundMax:0.###}; {buried}/{measured} sample(s) at {step:0.##} WS have ground above the surface (hidden by the depth test), {measured - buried}/{measured} below it");
		}
		return text.Length == 0 ? null : text.ToString();

		static bool Inside(Vector2[] ring, float x, float z)
		{
			bool inside = false;
			for (int i = 0, j = ring.Length - 1; i < ring.Length; j = i++)
			{
				if ((ring[i].Y > z) != (ring[j].Y > z) && x < ((ring[j].X - ring[i].X) * (z - ring[i].Y) / (ring[j].Y - ring[i].Y)) + ring[i].X)
				{
					inside = !inside;
				}
			}
			return inside;
		}
	}

	/// <summary>Formats a shipped three-float colour for a report line, invariant culture.</summary>
	private static string TripleText(Vector3 value) =>
		$"{value.X.ToString("0.#####", CultureInfo.InvariantCulture)} " +
		$"{value.Y.ToString("0.#####", CultureInfo.InvariantCulture)} " +
		$"{value.Z.ToString("0.#####", CultureInfo.InvariantCulture)}";

	private static Vector2 Direction(Vector3 from, Vector3 to)
	{
		Vector2 d = new(to.X - from.X, to.Z - from.Z);
		return d.LengthSquared() > 1e-12f ? Vector2.Normalize(d) : Vector2.Zero;
	}

	/// <summary>
	/// Ear-clips a closed polygon given in order into n-2 triangles, appending indices (offset by
	/// <paramref name="baseIndex"/>) to <paramref name="indices"/>. The polygon is <b>not</b>
	/// re-ordered — the winding may be either way (the water pipeline has culling off) and the
	/// engine's own ear order is not compared here. <paramref name="fallbacks"/> counts vertices
	/// clipped without a valid ear (self-intersecting or numerically nasty polygons); the triangle
	/// count is n-2 either way. Returns false for a zero-area polygon, which the caller reports.
	/// </summary>
	internal static bool EarClip(Vector3[] points, List<uint> indices, uint baseIndex, ref int fallbacks)
	{
		int n = points.Length;
		double area2 = 0;
		for (int i = 0; i < n; i++)
		{
			Vector3 a = points[i], b = points[(i + 1) % n];
			area2 += ((double)a.X * b.Z) - ((double)b.X * a.Z);
		}
		if (Math.Abs(area2) < 1e-6)
		{
			return false;
		}
		float sign = area2 > 0 ? 1f : -1f;
		List<int> ring = new(n);
		for (int i = 0; i < n; i++)
		{
			ring.Add(i);
		}
		while (ring.Count > 3)
		{
			int ear = -1;
			for (int p = 0; p < ring.Count && ear < 0; p++)
			{
				int ia = ring[(p + ring.Count - 1) % ring.Count];
				int ib = ring[p];
				int ic = ring[(p + 1) % ring.Count];
				if (Convex(points[ia], points[ib], points[ic], sign) && !Blocked(points, ring, ia, ib, ic, sign))
				{
					ear = p;
				}
			}
			int choose = ear;
			if (choose < 0)
			{
				fallbacks++;
				choose = MostConvex(points, ring, sign);
			}
			int i0 = ring[(choose + ring.Count - 1) % ring.Count];
			int i1 = ring[choose];
			int i2 = ring[(choose + 1) % ring.Count];
			indices.Add(baseIndex + (uint)i0);
			indices.Add(baseIndex + (uint)i1);
			indices.Add(baseIndex + (uint)i2);
			ring.RemoveAt(choose);
		}
		indices.Add(baseIndex + (uint)ring[0]);
		indices.Add(baseIndex + (uint)ring[1]);
		indices.Add(baseIndex + (uint)ring[2]);
		return true;
	}

	private static bool Convex(Vector3 a, Vector3 b, Vector3 c, float sign)
	{
		// b is convex when the turn a->b->c follows the polygon's own winding; a collinear point
		// (cross 0) is treated as an ear so a straight run still triangulates without a fallback.
		float cross = ((b.X - a.X) * (c.Z - a.Z)) - ((b.Z - a.Z) * (c.X - a.X));
		return cross * sign >= -1e-6f;
	}

	private static bool Blocked(Vector3[] points, List<int> ring, int ia, int ib, int ic, float sign)
	{
		Vector3 a = points[ia], b = points[ib], c = points[ic];
		foreach (int iv in ring)
		{
			if (iv == ia || iv == ib || iv == ic)
			{
				continue;
			}
			if (InsideTriangle(points[iv], a, b, c, sign))
			{
				return true;
			}
		}
		return false;
	}

	/// <summary>
	/// Inside <b>or on the boundary</b>: a rim point sitting on the candidate ear's diagonal must
	/// block it, otherwise the clipped triangle covers part of a notch and the triangles overlap.
	/// Measured on the concave test lake (a 75 WS² polygon): a strict-inside test summed 125 WS².
	/// </summary>
	private static bool InsideTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c, float sign)
	{
		const float Epsilon = 1e-6f;
		float d1 = ((b.X - a.X) * (p.Z - a.Z)) - ((b.Z - a.Z) * (p.X - a.X));
		float d2 = ((c.X - b.X) * (p.Z - b.Z)) - ((c.Z - b.Z) * (p.X - b.X));
		float d3 = ((a.X - c.X) * (p.Z - c.Z)) - ((a.Z - c.Z) * (p.X - c.X));
		return (d1 * sign) >= -Epsilon && (d2 * sign) >= -Epsilon && (d3 * sign) >= -Epsilon;
	}

	private static int MostConvex(Vector3[] points, List<int> ring, float sign)
	{
		int best = 0;
		float bestCross = float.NegativeInfinity;
		for (int p = 0; p < ring.Count; p++)
		{
			Vector3 a = points[ring[(p + ring.Count - 1) % ring.Count]];
			Vector3 b = points[ring[p]];
			Vector3 c = points[ring[(p + 1) % ring.Count]];
			float cross = (((b.X - a.X) * (c.Z - a.Z)) - ((b.Z - a.Z) * (c.X - a.X))) * sign;
			if (cross > bestCross)
			{
				bestCross = cross;
				best = p;
			}
		}
		return best;
	}
}
