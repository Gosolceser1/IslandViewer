using IslandEditor.Core.Games;
using System.Numerics;

namespace IslandEditor.Viewer;

/// <summary>
/// Anno 1800 ocean patch quadtree, decoded from Anno1800.exe (BN view_3 / Ghidra ghproj_anim):
/// <list type="bullet">
/// <item>root (<c>sub_141ec4e80</c> 0x141ec4f58..0x141ec502a): minPatch = P[0]*P[1] (P = watermgr+0x4680, defaults
/// <c>sub_141d157b0</c>: 4096 * 1/256 = 16 m); size = nextPow2(trunc(far / minPatch)) * minPatch; origin = eye.xz -
/// fmod(eye.xz, minPatch) - size/2; far = camera view +0x13C.</item>
/// <item>subdivision (<c>sub_141ec7a50</c>): error = <c>sub_141ec71b0</c> * screenW * screenH; a patch splits into four
/// half-size children while error &gt; CEngineSettings+0x100 and size &gt; minPatch.</item>
/// <item>error (<c>sub_141ec71b0</c>): k = (size/128)^2 * proj.m00 * proj.m11 (view +0x210 / +0x224, the projection
/// <c>sub_141c79ff0</c> stores); error = 0.25 * max over the 16 samples (u,v) of .rdata 0x145206bc0 of
/// k / ((x + size*u - eye.x)^2 + (z + size*v - eye.z)^2 + eye.y^2).</item>
/// <item>threshold CEngineSettings+0x100: ctor <c>0x141c34cd0</c> writes 32.0, the Water applier <c>0x14f8dc270</c>
/// overwrites it with 16.0 (0xf13148ff ^ 0xb0b148ff) on every tier.</item>
/// <item>leaf level: 0, then x4 per step while error &lt;= threshold, clamped to levels-2 (levels = watermgr+0x1fc =
/// log2(cells), <c>sub_141ec29b0</c> 0x141ec2c46..0x141ec2c60). Leaf draw scale = size / (cells &gt;&gt; level)
/// (<c>sub_141d1aa10</c>).</item>
/// </list>
/// Per-patch cull <c>sub_141ec6e50</c>: 9 points against the island ocean-block bitset (all set over the footprint) + view box
/// <c>sub_141fb4b90</c>), both reproduced.
/// screenW * screenH: TLS+0x1560 -&gt; +0x28 -&gt; +0x118 * +0x11C, taken as the render target size (INFERRED).
/// </summary>
public sealed partial class Dx12Viewer
{
	// Upload capacity of per-patch cbOceanFFTPerCall blocks per frame (viewer buffer size, not an engine cap):
	// leaves past it are counted and printed, never silently dropped.
	private const int OceanPatchCapacity = 4096;


	private readonly record struct OceanLeafPatch(float X, float Z, float Size, int Level, int SetIndex);

	// One quadtree node per patch the engine appends to watermgr+0x4658 (36-byte record: x, z, size, level, children[4]).
	private readonly record struct OceanNode(float X, float Z, float Size, int Level, int C0, int C1, int C2, int C3)
	{
		public bool IsLeaf => C0 < 0 && C1 < 0 && C2 < 0 && C3 < 0;
	}

	private readonly List<OceanLeafPatch> _oceanPatches = new();
	private readonly List<OceanNode> _oceanNodes = new();
	private int _oceanLevels;
	/// <summary>
	/// One index set of <c>sub_141ec29b0</c> (entry {vcount, strip prims, strip start, vcount, list tris, list start}): the inner
	/// triangle strip, drawn with technique 0 <c>WaterFFT_TriStrip</c>, and the stitched edge list, drawn with technique 1
	/// <c>WaterFFT_TriList</c> (<c>sub_141d1a460</c> calls the leaf walker <c>sub_141d1aa10</c> with 0, then with 1).
	/// </summary>
	private readonly record struct OceanIndexSet(int StripStart, int StripCount, int ListStart, int ListCount);

	// Index sets of sub_141ec29b0: [level * 81 + ((L*3 + R)*3 + B)*3 + T].
	private OceanIndexSet[] _oceanSetRanges = [];
	private int _oceanPatchesSkipped;
	private int _oceanPatchesCulled;
	private int _oceanPatchesLand;
	private OceanWaterGrid? _oceanWaterGrid;
	private static readonly bool OceanLandCullOn = System.Environment.GetEnvironmentVariable("ISLAND_OCEAN_LANDCULL") != "0";
	private double _oceanPatchLogTime = double.NegativeInfinity;


	/// <summary>
	/// The 81 stitched index sets per level of <c>sub_141ec29b0</c>: for level L (cL = cells &gt;&gt; L, L = 0..levels-2) and
	/// edge divisors a (left, -x), b (right, +x), c (bottom, -z), d (top, +z) each in {cL, cL/2, cL/4} (code 0, 1, 2):
	/// an inner triangle strip over [a!=cL, c!=cL] .. [b!=cL ? cL-1 : cL, d!=cL ? cL-1 : cL] (<c>sub_141ec6cb0</c>) and an
	/// edge triangle list over the full [0,0]..[cL,cL] with the stitched edges (<c>sub_141ec6530</c>). Indices address the
	/// full (cells+1)^2 vertex grid. The strip is kept as a strip (drawn with the strip technique, whose sbWaterFFT culls back
	/// faces) and the edges as a list (the list technique, sbWaterFFTNoCull), as the engine draws them.
	/// </summary>
	private static List<uint> BuildOceanIndexSets(int cells, int levels, out OceanIndexSet[] ranges)
	{
		List<uint> all = new();
		int setLevels = Math.Max(1, levels - 1);
		ranges = new OceanIndexSet[setLevels * 81];
		int stride = cells + 1;
		for (int level = 0; level < setLevels; level++)
		{
			int cl = Math.Max(1, cells >> level);
			for (int a = 0; a < 3; a++)
			for (int b = 0; b < 3; b++)
			for (int c = 0; c < 3; c++)
			for (int d = 0; d < 3; d++)
			{
				int va = cl >> a, vb = cl >> b, vc = cl >> c, vd = cl >> d;
				int stripStart = all.Count;
				// sub_141ec6cb0: rect {x0, y0, x1, y1}
				int x0 = va != cl ? 1 : 0, y0 = vc != cl ? 1 : 0;
				int x1 = vb != cl ? cl - 1 : cl, y1 = vd != cl ? cl - 1 : cl;
				List<int> strip = Strip(x0, y0, x1, y1, stride);
				all.AddRange(strip.Select(index => (uint)index));
				int listStart = all.Count;
				Edges(all, a == 0 ? 0 : va, b == 0 ? 0 : vb, c == 0 ? 0 : vc, d == 0 ? 0 : vd, cl, stride);
				ranges[(level * 81) + (((((a * 3) + b) * 3) + c) * 3) + d] = new OceanIndexSet(stripStart, listStart - stripStart, listStart, all.Count - listStart);
			}
		}
		return all;
	}

	private static List<int> Strip(int x0, int y0, int x1, int y1, int stride)
	{
		List<int> o = new();
		int w = x1 - x0, rows = y1 - y0;
		bool back = false;
		for (int r = 0; r < rows; r++)
		{
			int row = y0 + r;
			if (back)
			{
				o.Add(((row + 1) * stride) + x0 + w);
				o.Add((row * stride) + x0 + w);
				for (int k = w - 1; k >= 0; k--)
				{
					o.Add(((row + 1) * stride) + x0 + k);
					o.Add((row * stride) + x0 + k);
				}
			}
			else
			{
				o.Add((row * stride) + x0);
				o.Add(((row + 1) * stride) + x0);
				for (int k = 0; k < w; k++)
				{
					o.Add((row * stride) + 1 + x0 + k);
					o.Add(((row + 1) * stride) + x0 + k + 1);
				}
			}
			back = !back;
		}
		return o;
	}

	/// <summary>sub_141ec6530 transcribed: arg2 = left, arg3 = right, arg4 = bottom, arg5 = top, rect {0, 0, cl, cl}.</summary>
	private static void Edges(List<uint> o, int left, int right, int bottom, int top, int cl, int stride)
	{
		const int X = 0, Y = 0;
		int w = cl, h = cl;
		void T(int p, int q, int r) { o.Add((uint)p); o.Add((uint)q); o.Add((uint)r); }
		if (bottom > 0)
		{
			int step = w / bottom, half = step / 2;
			for (int r9 = 0; r9 < w; r9 += step)
			{
				T((stride * Y) + X + r9, (stride * (Y + 1)) + X + half + r9, (stride * Y) + X + r9 + step);
				for (int k = 0; k < half; k++)
				{
					if (r9 != 0 || k != 0 || left <= 0)
					{
						T((stride * Y) + X + r9, (stride * (Y + 1)) + X + k + r9, r9 + 1 + (stride * (Y + 1)) + X + k);
					}
				}
				for (int k = half; k < step; k++)
				{
					if (r9 != w - step || k != step - 1 || right <= 0)
					{
						T((stride * Y) + X + r9 + step, (stride * (Y + 1)) + X + k + r9, r9 + 1 + (stride * (Y + 1)) + X + k);
					}
				}
			}
		}
		if (right > 0)
		{
			int step = h / right, half = step / 2;
			for (int r9 = 0; r9 < h; r9 += step)
			{
				T(((Y + r9) * stride) + X + w, w - 1 + ((Y + half + r9) * stride) + X, ((Y + r9 + step) * stride) + X + w);
				for (int k = 0; k < half; k++)
				{
					if (r9 != 0 || k != 0 || bottom <= 0)
					{
						T(((Y + r9) * stride) + X + w, w - 1 + ((Y + k + r9) * stride) + X, w - 1 + ((Y + 1 + k + r9) * stride) + X);
					}
				}
				for (int k = half; k < step; k++)
				{
					if (r9 != h - step || k != step - 1 || top <= 0)
					{
						T(((Y + r9 + step) * stride) + X + w, w - 1 + ((Y + k + r9) * stride) + X, w - 1 + ((Y + 1 + k + r9) * stride) + X);
					}
				}
			}
		}
		if (top > 0)
		{
			int step = w / top, half = step / 2;
			for (int r9 = 0; r9 < w; r9 += step)
			{
				T(((Y + h) * stride) + X + r9, ((Y - 1 + h) * stride) + half + X + r9, ((Y + h) * stride) + X + r9 + step);
				for (int k = 0; k < half; k++)
				{
					if (r9 != 0 || k != 0 || left <= 0)
					{
						T(((Y + h) * stride) + X + r9, ((Y - 1 + h) * stride) + X + k + r9, r9 + 1 + ((Y - 1 + h) * stride) + X + k);
					}
				}
				for (int k = half; k < step; k++)
				{
					if (r9 != w - step || k != step - 1 || right <= 0)
					{
						T(((Y + h) * stride) + X + r9 + step, ((Y - 1 + h) * stride) + X + k + r9, r9 + 1 + ((Y - 1 + h) * stride) + X + k);
					}
				}
			}
		}
		if (left > 0)
		{
			int step = h / left, half = step / 2;
			for (int r9 = 0; r9 < h; r9 += step)
			{
				T(((Y + r9) * stride) + X, ((Y + half + r9) * stride) + X + 1, ((Y + r9 + step) * stride) + X);
				for (int k = 0; k < half; k++)
				{
					if (r9 != 0 || k != 0 || bottom <= 0)
					{
						T(((Y + r9) * stride) + X, ((Y + k + r9) * stride) + X + 1, ((Y + 1 + k + r9) * stride) + X + 1);
					}
				}
				for (int k = half; k < step; k++)
				{
					if (r9 != h - step || k != step - 1 || top <= 0)
					{
						T(((Y + r9 + step) * stride) + X, ((Y + k + r9) * stride) + X + 1, ((Y + 1 + k + r9) * stride) + X + 1);
					}
				}
			}
		}
	}

	/// <summary>Builds this frame's node tree and leaf list; returns the root (origin, size).</summary>
	private (float X, float Z, float Size) BuildOceanPatches(Vector3 eye, float sea, Matrix4x4 projection)
	{
		_oceanPatches.Clear();
		_oceanNodes.Clear();
		// Every quadtree constant is read from the installed Anno1800.exe (Water/OceanEngineValues); none is typed in.
		if (IslandEditor.Viewer.Water.OceanEngineValues.Current is not { } engine)
		{
			return (0f, 0f, 0f);
		}
		float OceanMinPatch = engine.MinPatch, OceanSplitThreshold = engine.SplitThreshold, OceanPatchPad = engine.PatchPad;
		float[] OceanErrorSamples = engine.ErrorSamples;
		uint count = Math.Max(1u, (uint)(int)(_camera.FarPlane / OceanMinPatch));
		float size = BitOperations.RoundUpToPowerOf2(count) * OceanMinPatch;
		float x = eye.X - (eye.X % OceanMinPatch) - (size * engine.Half); // sub_141ec4e80 half = [0x14550d700]
		float z = eye.Z - (eye.Z % OceanMinPatch) - (size * engine.Half);
		// Engine plane y = 0; the viewer's sea sits at `sea`, so the eye height is taken relative to it.
		float height = eye.Y - sea;
		float screen = (float)_width * _height;
		// View planes of sub_141fb4b90 (6 planes, n.p + d >= 0 inside), from this frame's view-projection.
		Matrix4x4 vp = _camera.View() * projection;
		Vector4[] planes =
		[
			new(vp.M14 + vp.M11, vp.M24 + vp.M21, vp.M34 + vp.M31, vp.M44 + vp.M41),
			new(vp.M14 - vp.M11, vp.M24 - vp.M21, vp.M34 - vp.M31, vp.M44 - vp.M41),
			new(vp.M14 + vp.M12, vp.M24 + vp.M22, vp.M34 + vp.M32, vp.M44 + vp.M42),
			new(vp.M14 - vp.M12, vp.M24 - vp.M22, vp.M34 - vp.M32, vp.M44 - vp.M42),
			new(vp.M13, vp.M23, vp.M33, vp.M43),
			new(vp.M14 - vp.M13, vp.M24 - vp.M23, vp.M34 - vp.M33, vp.M44 - vp.M43),
		];
		_oceanPatchesCulled = 0;
		_oceanPatchesLand = 0;
		// Land half of sub_141ec6e50. Each sample point first reads the water grid of the world terrain manager
		// ([[0x1462bc740]+8]+0x90, built by sub_141d19b80 from sub_141dbf970). A nonzero byte keeps the patch. Only a zero byte
		// ("every sample of the cell is land") goes on to the island lookup and the island bit (all set at load, sub_141dd5f60),
		// and then the point is blocked. A patch is dropped when all 9 points are blocked.
		// On by default (ISLAND_OCEAN_LANDCULL=0 disables). The 2026-11-30 prologue run showed the pale hole with the cull OFF too, so it was
		// the terrain (coarse nodes without a chunk), not this grid; the height pages and the coarse map give the same land cells.
		OceanWaterGrid? builtGrid = OceanWaterGridFor();
		OceanWaterGrid? waterGrid = OceanLandCullOn ? builtGrid : null;
		int root = Subdivide(x, z, size);
		if (root < 0)
		{
			return (x, z, size);
		}
		// Seams (sub_141ec76d0): per leaf, the record containing a point minPatch/2 past each edge midpoint; its cell size
		// over ours > 3.999 -> 2, > 1.999 -> 1, else 0 (only when it is larger: size > ours * 0.999).
		foreach (OceanNode node in _oceanNodes)
		{
			if (!node.IsLeaf)
			{
				continue;
			}
			float m = OceanMinPatch * engine.Half, hs = node.Size * engine.Half; // sub_141ec76d0 probes at half a patch (zmm5 = 0.5)
			int l = Code(node, Find(node.X - m, node.Z + hs));
			int r = Code(node, Find(node.X + node.Size + m, node.Z + hs));
			int b = Code(node, Find(node.X + hs, node.Z - m));
			int t = Code(node, Find(node.X + hs, node.Z + node.Size + m));
			int set = (node.Level * 81) + (((((l * 3) + r) * 3) + b) * 3) + t;
			_oceanPatches.Add(new OceanLeafPatch(node.X, node.Z, node.Size, node.Level, set));
		}
		return (x, z, size);

		int Code(OceanNode self, int other)
		{
			if (other < 0)
			{
				return 0;
			}
			OceanNode n = _oceanNodes[other];
			// sub_141ec76d0 (0x141ec781e..0x141ec782e): the size tolerance [0x14550d84c] and the two ratio limits
			// [0x14550dbe8] / [0x14550da44], read from Anno1800.exe.
			if (n.Size <= self.Size * EngineConstant.Float(0x14550d84c, "OceanSeamSizeTolerance"))
			{
				return 0;
			}
			float ratio = (_oceanCells >> self.Level) * n.Size / self.Size / (_oceanCells >> n.Level);
			return ratio > EngineConstant.Float(0x14550dbe8, "OceanSeamRatioTwo") ? 2 : ratio > EngineConstant.Float(0x14550da44, "OceanSeamRatioOne") ? 1 : 0;
		}

		// sub_141ec75e0: descend from the root (the last record) into the child whose square holds the point.
		int Find(float px, float pz)
		{
			int at = root, found = -1;
			while (true)
			{
				OceanNode n = _oceanNodes[at];
				if (n.IsLeaf)
				{
					return found;
				}
				int next = -1;
				foreach (int c in new[] { n.C0, n.C1, n.C2, n.C3 })
				{
					if (c >= 0)
					{
						OceanNode k = _oceanNodes[c];
						if (!(px < k.X) && !(k.X + k.Size < px) && !(pz < k.Z) && k.Z + k.Size >= pz)
						{
							next = c;
							break;
						}
					}
				}
				if (next < 0)
				{
					return -1;
				}
				found = at = next;
			}
		}

		// sub_141ec6e50 tail: box [x - P[2], -1, z - P[2]] .. [x + s - 1 + P[2], 1, z + s - 1 + P[2]] (P[2] from Anno1800.exe;
		// engine sea plane y = 0 -> the viewer's sea level) against the view planes (sub_141fb4b90: n.p + d < 0 for the
		// positive vertex = outside); outside -> the record is not appended (-1). The land test before it is AllLand.
		bool Visible(float px, float pz, float s)
		{
			// y range [0x14550e1b0] .. imm32 at 0x141ec7134, edge x + s - [0x14550d868] (OceanEngineValues).
			Vector3 min = new(px - OceanPatchPad, sea + engine.BoxMinY, pz - OceanPatchPad);
			Vector3 max = new(px + s - engine.EdgeInset + OceanPatchPad, sea + engine.BoxMaxY, pz + s - engine.EdgeInset + OceanPatchPad);
			foreach (Vector4 p in planes)
			{
				float d = (p.X * (p.X > 0f ? max.X : min.X)) + (p.Y * (p.Y > 0f ? max.Y : min.Y)) + (p.Z * (p.Z > 0f ? max.Z : min.Z)) + p.W;
				if (d < 0f)
				{
					return false;
				}
			}
			return true;
		}

		// sub_141ec6e50 sample points: centre, the four corners (far edge x + s - 1) and the four edge midpoints. A patch is
		// dropped only when every point is blocked by island land (0x141ec6e50 returns 0 after 9 blocked points).
		bool AllLand(float px, float pz, float s)
		{
			if (waterGrid is null)
			{
				return false;
			}
			// Grid level: node +0x20 as the engine's own sub_141e42170 computes it (run from the exe, OceanNodeGridLevel);
			// the cull reads entry max(0, +0x20 - 1) (`dec ecx` 0x141ec6faa, cmovg against 0).
			if (OceanNodeGridLevel.For(s) is not int nodeLevel)
			{
				return false;
			}
			int level = Math.Max(0, nodeLevel - engine.CullEntryDecrement);
			float cx = px + (s * engine.Half), cz = pz + (s * engine.Half), x2 = px + s - engine.EdgeInset, z2 = pz + s - engine.EdgeInset;
			ReadOnlySpan<(float X, float Z)> points = [(cx, cz), (px, pz), (x2, z2), (px, z2), (x2, pz), (px, cz), (x2, cz), (cx, pz), (cx, z2)];
			if (points.Length != engine.CullPoints)
			{
				// The engine's loop bound (cmp esi, imm8 at 0x141ec70bb) must match the sample set built here.
				IslandEditor.Core.Logging.Log.NotFound("NF-OCEAN-CULL", "ocean.cull.points", $"engine ocean: the cull samples {engine.CullPoints} points (0x141ec70bb) but the viewer builds {points.Length}; land cull skipped");
				return false;
			}
			foreach ((float x, float z) in points)
			{
				if (waterGrid.KeepsOcean(level, x, z))
				{
					return false;
				}
			}
			return true;
		}

		int Subdivide(float px, float pz, float s)
		{
			if (AllLand(px, pz, s))
			{
				_oceanPatchesLand++;
				return -1;
			}
			if (!Visible(px, pz, s))
			{
				_oceanPatchesCulled++;
				return -1;
			}
			float error = Error(px, pz, s) * screen;
			int c0 = -1, c1 = -1, c2 = -1, c3 = -1;
			if (error > OceanSplitThreshold && s > OceanMinPatch)
			{
				float h = s * engine.Half; // sub_141ec7a50: child size = size x [0x14550d700] (0x141ec7b46)
				c0 = Subdivide(px, pz, h);
				c1 = Subdivide(px + h, pz, h);
				c2 = Subdivide(px + h, pz + h, h);
				c3 = Subdivide(px, pz + h, h);
			}
			int level = 0;
			// sub_141ec7a50 0x141ec7c84..0x141ec7d57: up to levels + disp8(lea edx,[r8-1]) steps, error x [0x14550dbec] each,
			// then cmovge to levels + disp8(lea eax,[r8-2]).
			while (level < _oceanLevels + engine.LevelLoopOffset && !(error > OceanSplitThreshold))
			{
				level++;
				error *= engine.LevelErrorStep;
			}
			level = Math.Min(level, _oceanLevels + engine.LevelClampOffset);
			_oceanNodes.Add(new OceanNode(px, pz, s, level, c0, c1, c2, c3));
			return _oceanNodes.Count - 1;
		}

		float Error(float px, float pz, float s)
		{
			float r = s * engine.ErrorScale;
			float k = r * r * projection.M11 * projection.M22;
			float best = 0f;
			for (int i = 0; i < OceanErrorSamples.Length; i += 2)
			{
				float dx = px + (s * OceanErrorSamples[i]) - eye.X;
				float dz = pz + (s * OceanErrorSamples[i + 1]) - eye.Z;
				float d = (dx * dx) + (dz * dz) + (height * height);
				best = MathF.Max(k / d, best);
			}
			return best * engine.ErrorFinal;
		}
	}

	/// <summary>
	/// The engine's ocean water grid (sub_141d19b80) over the island, built once per terrain. Level k has cells of 8 &lt;&lt; k m.
	/// At level 0 a cell is water (1) when it reaches past the world, or when any sample at (x0 + a, z0 + b), a, b = 0..cell,
	/// has height &lt;= [0x14550d4f0] (0.1), testing (x + h, z + h), h = [0x14550d700] (0.5), as well when the integer sample is above it.
	/// Height is sub_141dccf90: -12 where no island covers the point, else the island terrain height.
	/// Higher levels are the OR of their 2x2 children.
	/// </summary>
	private OceanWaterGrid? OceanWaterGridFor()
	{
		if (_terrain is not { } terrain || terrain.IslandMax.X <= terrain.IslandMin.X)
		{
			return null;
		}
		if (_oceanWaterGrid is { } cached && ReferenceEquals(cached.Terrain, terrain))
		{
			return cached;
		}
		TerrainHeightPages? pages = terrain.HeightPages;
		float minX = terrain.IslandMin.X, minZ = terrain.IslandMin.Z, maxX = terrain.IslandMax.X, maxZ = terrain.IslandMax.Z;
		float noIsland = IslandEditor.Core.Games.EngineConstant.Float(0x14550e26c, "OceanGridNoIslandHeight"); // sub_141dccf90 0x141dccffe
		float threshold = IslandEditor.Core.Games.EngineConstant.Float(0x14550d4f0, "OceanWaterGridThreshold"); // MOVSS xmm8 at 0x141d19cea
		float halfStep = IslandEditor.Core.Games.EngineConstant.Float(0x14550d700, "OceanWaterGridHalfStep"); // MOVSS xmm9 at 0x141d19cfc
		float Height(float x, float z)
		{
			if (x < minX || z < minZ || x >= maxX || z >= maxZ)
			{
				return noIsland;
			}
			if (pages != null && pages.TryHeight(x, z, out float h))
			{
				return h;
			}
			return GroundHeight(x, z, out float g) ? g : noIsland;
		}
		_oceanWaterGrid = OceanWaterGrid.Build(terrain, maxX, maxZ, threshold, halfStep, Height);
		// Diagnostic: the same grid from the coarse map alone, and the height range the pages report over the footprint.
		OceanWaterGrid coarse = OceanWaterGrid.Build(terrain, maxX, maxZ, threshold, halfStep,
			(x, z) => x < minX || z < minZ || x >= maxX || z >= maxZ ? noIsland : GroundHeight(x, z, out float g) ? g : noIsland);
		float lo = float.MaxValue, hi = float.MinValue;
		for (float z = minZ; z < maxZ; z += 8f)
		{
			for (float x = minX; x < maxX; x += 8f)
			{
				if (pages != null && pages.TryHeight(x, z, out float h))
				{
					lo = Math.Min(lo, h);
					hi = Math.Max(hi, h);
				}
			}
		}
		Console.WriteLine(FormattableString.Invariant($"engine ocean: water grid check - height pages {(pages == null ? "absent" : $"{lo:0.##}..{hi:0.##}")} over the footprint; coarse-map grid {coarse.Describe()}; land cull {(OceanLandCullOn ? "ON" : "OFF (ISLAND_OCEAN_LANDCULL=0)")}"));
		Console.WriteLine(FormattableString.Invariant($"engine ocean: water grid (sub_141d19b80) {_oceanWaterGrid.Describe()} over 0..{maxX:0} x 0..{maxZ:0}, threshold {threshold}"));
		return _oceanWaterGrid;
	}

	private sealed class OceanWaterGrid
	{
		public required object Terrain { get; init; }
		private readonly List<(int Cell, int Width, int Height, byte[] Bytes)> _levels = [];

		public static OceanWaterGrid Build(object terrain, float worldW, float worldH, float threshold, float halfStep, Func<float, float, float> height)
		{
			OceanWaterGrid grid = new() { Terrain = terrain };
			for (int k = 0; k < 4; k++)
			{
				int cell = 8 << k;
				int w = (int)MathF.Ceiling(worldW / cell), h = (int)MathF.Ceiling(worldH / cell);
				byte[] bytes = new byte[w * h];
				for (int row = 0; row < h; row++)
				{
					for (int col = 0; col < w; col++)
					{
						bool water;
						if ((col * cell) + cell > worldW || (row + 1) * cell > worldH)
						{
							water = true;
						}
						else if (k == 0)
						{
							water = false;
							for (int b = 0; b <= cell && !water; b++)
							{
								for (int a = 0; a <= cell && !water; a++)
								{
									float x = (col * cell) + a, z = (row * cell) + b;
									water = height(x, z) <= threshold || height(x + halfStep, z + halfStep) <= threshold;
								}
							}
						}
						else
						{
							(int pc, int pw, int ph, byte[] prev) = grid._levels[k - 1];
							water = false;
							for (int j = row * 2; j < Math.Min(ph, (row * 2) + 2) && !water; j++)
							{
								for (int i = col * 2; i < Math.Min(pw, (col * 2) + 2) && !water; i++)
								{
									water = prev[(j * pw) + i] != 0;
								}
							}
						}
						bytes[(row * w) + col] = water ? (byte)1 : (byte)0;
					}
				}
				grid._levels.Add((cell, w, h, bytes));
			}
			return grid;
		}

		/// <summary>sub_141ec6e50 for one point: outside the grid or a nonzero byte keeps the ocean.</summary>
		public bool KeepsOcean(int level, float x, float z)
		{
			(int cell, int w, int h, byte[] bytes) = _levels[Math.Min(level, _levels.Count - 1)];
			if (x < 0f || z < 0f || x >= w * cell || z >= h * cell)
			{
				return true;
			}
			int index = ((int)(z / cell) * w) + (int)(x / cell);
			return index >= bytes.Length || bytes[index] != 0;
		}

		public string Describe() => string.Join(", ", _levels.Select(l => FormattableString.Invariant($"{l.Cell} m: {l.Bytes.Count(b => b == 0)}/{l.Bytes.Length} land")));
	}
}
