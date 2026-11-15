using System.Numerics;

namespace IslandEditor.Viewer;

/// <summary>
/// Anno 117's own terrain refinement predicate: the cluster-tree descent
/// <c>FUN_1423ed940</c> with the metric <c>FUN_1423eeef0</c> (image base <c>0x140000000</c>,
/// sha256 <c>7a95636a…3493e6f</c>). It is <b>not</b> the 1800 quadtree of
/// <see cref="TerrainNodeSelection"/> (<c>CreateTerrainQuadNode 0x141de21d0</c>) and must not be
/// swapped with it: 1800 splits as soon as the metric exceeds 1.0, 117 splits only at 2.0 or more
/// and keeps its current level in between.
///
/// <para><b>The predicate, at instruction level</b> (<c>verify 0x1423ed940</c>, in
/// <c>FUN_1423ed940</c>):</para>
/// <code>
/// 1423ee4b7  CALL 0x1423eeef0            ; XMM0 = P, the metric
/// 1423ee4bc  VMOVAPS XMM6,XMM0
/// 1423ee4c0  VMOVSS XMM0,[0x14638c4c8]   ; 1.0f
/// 1423ee4c8  VCOMISS XMM0,XMM6           ; 1.0 vs P
/// 1423ee4cc  JNC 0x1423ee4d8              ; 1.0 &gt;= P  -> ACCEPT
/// 1423ee4d3  TEST R12D,R12D / JNZ …      ; level != 0 -> not accepted
/// 1423ee4d8  MOV byte [RSP+0x43],0x1     ; accepted (P &lt;= 1.0, or level == 0)
/// 1423ee4dd  VCOMISS XMM6,[0x14638c830]  ; P vs 2.0f
/// 1423ee4e5  SETNC R14B                  ; split flag = (P &gt;= 2.0)
/// 1423ee522  CALL 0x1423e73b0            ; LoadMeshCluster(level,x&gt;&gt;shift,y&gt;&gt;shift,0,0)
/// 1423ee527  TEST R14B,R14B / JZ …       ; not P &gt;= 2.0 -> stop here
/// 1423ee531  TEST R14D,0x3c00000         ; level = (key &gt;&gt; 22) &amp; 0xf
/// 1423ee538  JBE …                        ; level == 0 -> stop here
/// 1423ee563  CALL 0x1423ef820            ; descend into the four children
/// </code>
/// <para>
/// So: <b>accept</b> at <c>P &lt;= 1.0</c> (or at the floor level), <b>split</b> at <c>P &gt;= 2.0</c>
/// while <c>level &gt; 0</c>, and between the two thresholds the node <b>keeps its current level</b> —
/// the hysteresis band. In a top-down build with no previous-frame level the band means "stop
/// here", so the walk descends while <c>P &gt;= 2.0</c> and accepts everything else, and the two
/// bands are still counted separately (<see cref="Result.Accepted"/> / <see cref="Result.Kept"/>)
/// because they are two different instructions with two different thresholds.
/// </para>
///
/// <para><b>The metric</b> (<c>verify 0x1423eeef0</c>), P =
/// <c>geom / (max(0.001, d) · 2·tan(fov/2)) / K</c>:</para>
/// <code>
/// 1423eefed  SHLX ECX,[RSI+8],EBP        ; geom = baseRes &lt;&lt; level   (RSI = the level table)
/// 1423eefff  VCVTSI2SS XMM2,XMM2,RCX
/// 1423eefe1  VMOVSS XMM0,[R14+0x10]
/// 1423eefe7  VSUBSS XMM1,XMM0,[R14+0x4]
/// 1423eeff3  VMULSS XMM1,XMM1,[0x14638c1ec]; 0.25f
/// 1423ef004  VADDSS XMM6,XMM1,XMM2       ; geom += (a[0x10]-a[4]) * 0.25   when flags&amp;4 &amp;&amp; no neighbour
/// 1423ef019  CALL 0x1423ef0b0            ; f = 2*tan(fov/2)
/// 1423ef01e  VMOVSS XMM1,[0x14638bfbc]   ; 0.001f
/// 1423ef026  VMAXSS XMM1,XMM1,[RSP+0x68]; d = max(0.001, distance)
/// 1423ef02c  VMULSS XMM0,XMM1,XMM0
/// 1423ef030  VDIVSS XMM6,XMM6,XMM0       ; P = geom / (d * f)
/// 1423ef034  CALL 0x1423ef120            ; K
/// 1423ef039  VDIVSS XMM4,XMM6,XMM0       ; P = P / K
/// 1423ef03d  TEST EDI,EDI / JNZ …        ; flags&amp;4 set -> skip the output scale
/// 1423ef041…1423ef077  P *= 0.5 | 0.125  ; flags&amp;1 -> 0.5, else flags&amp;8 ? 0.5 : 0.125
/// 1423ef091  VMULSS XMM0,XMM4,[RAX+0x160]; P *= CTerrainManager+0x160
/// </code>
/// <para>
/// <c>d</c> is the distance from the camera to the node's box: <c>1423ee381-1423ee431</c> subtracts
/// the camera from the node bounds, takes <c>abs</c> (<c>VANDPS [0x14638ff60]</c>), subtracts the
/// half extent, clamps at 0 (<c>VMAXSS …,XMM9</c> with <c>XMM9 = 0</c>) and takes
/// <c>sqrt(dx²+dy²+dz²)</c> (<c>1423ee418 VSQRTSS</c>), i.e. the same box distance
/// <see cref="TerrainNodeSelection.Select"/> uses. <c>K</c> is <c>2^bias · 512 / hEff</c>
/// (<see cref="PixelScale"/>).
/// </para>
///
/// <para><b>What this class does not establish, and therefore does not invent</b> (printed as
/// <c>RenderOmission</c> once per island by the caller):</para>
/// <list type="bullet">
/// <item>the node-neighbour gap term <c>0.25·(MaxY−MinY)</c>, gated on <c>flags&amp;4</c> plus the
/// per-level <c>HasMesh</c> bitmask (<c>1423eef45…1423eefd1</c>); the viewer has the built chunks,
/// not that bitmask, so the proven <c>geom = node size</c> arm is used;</item>
/// <item><c>CTerrainManager+0x160</c> (<c>1423ef091</c>), written from the scene settings object
/// (<c>1423ef091</c> ← <c>0x14735b590</c>; the field is set at <c>0x142563bc5</c> from
/// <c>0x1425825a0</c> = <c>[[0x1474f5a08]+0x50]+0x18</c>) and initialised to <c>1.0f</c> at
/// <c>0x1425f67a2</c>; no shipped value exists, so 1.0 is used.</item>
/// </list>
/// <para>
/// The <c>flags</c> dword itself is built per node from the cluster-visibility state
/// (<c>1423ee439-1423ee470</c>: bit 4 = the node's triangle cull was not empty, bit 1/bit 8 from the
/// child state). Every node this class evaluates has already passed a frustum test, so it uses the
/// flags&amp;4 arm — which is the arm where the instruction stream <i>skips</i> the 0.5/0.125 output
/// scale (<c>1423ef03d JNZ 0x1423ef07b</c>). That scale is therefore not a missing term: it does not
/// apply to a visible node.
/// </para>
/// </summary>
public static class TerrainNodeSelection117
{
	/// <summary>The accept threshold: <c>[0x14638c4c8]</c> = 1.0f, compared at <c>1423ee4c8</c>.</summary>
	public const float AcceptThreshold = 1.0f;

	/// <summary>The split threshold: <c>[0x14638c830]</c> = 2.0f, compared at <c>1423ee4dd</c>.</summary>
	public const float SplitThreshold = 2.0f;

	/// <summary><c>[0x14638bfbc]</c> = 0.001f, the floor on the distance (<c>1423ef026 VMAXSS</c>).</summary>
	public const float DistanceFloor = 0.001f;

	/// <summary><c>[0x14638cf10]</c> = 2,304,000.0f, the pixel budget of a 1920×1200 frame (<c>1423ef1a5</c>).</summary>
	public const float PixelBudget = 2304000f;

	/// <summary><c>[0x14638cde8]</c> = 1200.0f, the cap on the effective height (<c>1423ef1d8 VMINSS</c>).</summary>
	public const float HeightCap = 1200f;

	/// <summary><c>[0x14638cd9c]</c> = 512.0f, the numerator of K (<c>1423ef1e7</c>).</summary>
	public const float PixelNumerator = 512f;

	/// <summary>One selection: the accepted nodes and the two predicate bands, counted.</summary>
	public sealed class Result
	{
		public required List<TerrainNodeSelection.Node> Nodes { get; init; }

		/// <summary><c>P &lt;= 1.0</c> (or the floor level): the accept arm at <c>1423ee4c8</c>.</summary>
		public required int Accepted { get; init; }

		/// <summary><c>1.0 &lt; P &lt; 2.0</c>: neither arm fires, the node keeps its current level.</summary>
		public required int Kept { get; init; }

		/// <summary><c>P &gt;= 2.0</c> and <c>level &gt; 0</c>: the expand arm at <c>1423ee4dd</c>.</summary>
		public required int Split { get; init; }

		/// <summary>Nodes dropped with their subtree by the frustum test (the engine's own cull).</summary>
		public required int Culled { get; init; }

		/// <summary>The one line the caller prints once per island.</summary>
		public string Histogram() => string.Join(" ", Nodes.GroupBy(n => n.Level).OrderBy(g => g.Key).Select(g => $"{g.Key}:{g.Count()}"));
	}

	/// <summary>
	/// <c>K = 2^bias · 512 / hEff</c> (<c>FUN_1423ef120</c>). <c>hEff</c> is the viewport height
	/// scaled down to the pixel budget and <b>capped at 1200</b>:
	/// <code>
	/// 1423ef154  CALL [RAX+0xd0]            ; viewport width
	/// 1423ef183  CALL [RAX+0xd0]            ; viewport height
	/// 1423ef1a5  VMULSS XMM2,XMM0,[0x14638cf10] ; budget = settings+0xe8 * 2,304,000
	/// 1423ef1ad  VMULSS XMM1,XMM7,XMM6     ; w*h
	/// 1423ef1b5  JBE 0x1423ef1d8            ; area &lt;= budget -> keep h
	/// 1423ef1b7  VDIVSS XMM1,XMM2,XMM1 / sqrt / VMULSS XMM7,XMM7,XMM0  ; h *= sqrt(budget/area)
	/// 1423ef1d8  VMINSS XMM1,XMM7,[0x14638cde8]  ; hEff = min(h, 1200)
	/// 1423ef1e7  VDIVSS XMM6,[0x14638cd9c],XMM1  ; 512/hEff
	/// 1423ef226  CALL 0x1452388e0 (pow) with 2.0      ; 2^bias
	/// 1423ef231  VMULSS XMM0,XMM0,XMM6     ; K
	/// </code>
	/// <c>VMINSS</c> is why this is not <see cref="TerrainNodeSelection.PixelScale"/>: that port keeps
	/// the 1800 form in use by this viewer (<c>MathF.Max(h, 1200)</c>) and must stay byte-identical,
	/// so the two games get their own function.
	/// </summary>
	public static float PixelScale(int viewportWidth, int viewportHeight, float budgetFactor, float lodBias)
	{
		float budget = budgetFactor * PixelBudget;
		float h = viewportHeight;
		float area = (float)viewportWidth * viewportHeight;
		if (area > budget && area > 0f)
		{
			h *= MathF.Sqrt(budget / area);
		}
		h = MathF.Min(h, HeightCap);
		return MathF.Pow(2f, lodBias) * PixelNumerator / h;
	}

	/// <summary>The metric: <c>nodeSize / (max(0.001, distance) · 2·tan(fov/2)) / K</c>.</summary>
	public static float Metric(float nodeSize, float distance, float verticalFov, float pixelScale)
	{
		float twoTan = 2f * MathF.Tan(verticalFov * 0.5f);
		return nodeSize / (MathF.Max(DistanceFloor, distance) * twoTan) / pixelScale;
	}

	/// <summary>
	/// The descent. Same walk as <see cref="TerrainNodeSelection.Select"/> — coarsest level, four
	/// children, frustum cull with the subtree — with 117's two thresholds and hysteresis band.
	/// </summary>
	public static Result Select(TerrainNodeSelection.HeightBounds bounds, Vector3 camera, Vector3 forward,
		float verticalFov, float pixelScale, Vector4[] frustum, Func<Vector4[], Vector3, float, bool> sphereInFrustum)
	{
		ArgumentNullException.ThrowIfNull(bounds);
		List<TerrainNodeSelection.Node> nodes = [];
		var stack = new Stack<(int Level, float X, float Z)>();
		int top = bounds.CoarsestLevel;
		int topSize = bounds.NodeSize[top];
		var (rootsX, rootsZ, _, _) = bounds.Grid[top];
		for (int j = 0; j < rootsZ; j++)
		{
			for (int i = 0; i < rootsX; i++)
			{
				stack.Push((top, i * topSize, j * topSize));
			}
		}
		int accepted = 0;
		int kept = 0;
		int split = 0;
		int culled = 0;
		while (stack.Count > 0)
		{
			var (level, x, z) = stack.Pop();
			float s = bounds.NodeSize[level];
			var (hMin, hMax) = bounds.At(level, x + s * 0.5f, z + s * 0.5f);
			Vector3 lo = new(x - 1f, hMin - 1f, z - 1f);
			Vector3 hi = new(x + s + 1f, hMax + 1f, z + s + 1f);
			Vector3 centre = (lo + hi) * 0.5f;
			if (!sphereInFrustum(frustum, centre, Vector3.Distance(lo, hi) * 0.5f))
			{
				culled++;
				continue;
			}
			Vector3 delta = Vector3.Max(Vector3.Max(lo - camera, camera - hi), Vector3.Zero);
			float d = MathF.Max(DistanceFloor, delta.Length());
			float p = Metric(s, d, verticalFov, pixelScale);
			int childSize = bounds.NodeSize.TryGetValue(level - 1, out int cs) ? cs : 0;
			bool atFloor = level <= bounds.FinestLevel;
			bool canSplit = !atFloor && childSize > 0;
			// 1423ee4cc JNC (1.0 >= P) accepts; 1423ee4d3 TEST R12D,R12D / JNZ keeps the accept flag
			// clear above the floor level, and 1423ee4d8 sets it at the floor regardless of P.
			// 1423ee4e5 SETNC (P >= 2.0) gates the expand arm at 1423ee563. Neither arm fires between
			// the two thresholds, and there the node keeps the level it is at - it stays in the list.
			if (atFloor || !canSplit || p < SplitThreshold)
			{
				nodes.Add(new TerrainNodeSelection.Node(level, x, z, s, p));
				if (atFloor || p <= AcceptThreshold)
				{
					accepted++;
				}
				else
				{
					kept++;
				}
				continue;
			}
			split++;
			for (int q = 0; q < 4; q++)
			{
				float cx = x + (q & 1) * childSize;
				float cz = z + (q >> 1) * childSize;
				if (cx < bounds.Grid[level - 1].Nx * childSize && cz < bounds.Grid[level - 1].Nz * childSize)
				{
					stack.Push((level - 1, cx, cz));
				}
			}
		}
		return new Result { Nodes = nodes, Accepted = accepted, Kept = kept, Split = split, Culled = culled };
	}
}
