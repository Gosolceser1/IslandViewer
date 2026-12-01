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
	// Index sets of sub_141ec29b0: [level * 81 + ((L*3 + R)*3 + B)*3 + T] -> (start, count) in the index buffer.
	private (int Start, int Count)[] _oceanSetRanges = [];
	private int _oceanPatchesSkipped;
	private int _oceanPatchesCulled;
	private int _oceanPatchesLand;
	// False until the writer that clears the water bits of the island ocean-block bitset is decoded (see BuildOceanPatches).
	private static readonly bool OceanLandBitsDecoded = false;
	private double _oceanPatchLogTime = double.NegativeInfinity;


	/// <summary>
	/// The 81 stitched index sets per level of <c>sub_141ec29b0</c>: for level L (cL = cells &gt;&gt; L, L = 0..levels-2) and
	/// edge divisors a (left, -x), b (right, +x), c (bottom, -z), d (top, +z) each in {cL, cL/2, cL/4} (code 0, 1, 2):
	/// an inner triangle strip over [a!=cL, c!=cL] .. [b!=cL ? cL-1 : cL, d!=cL ? cL-1 : cL] (<c>sub_141ec6cb0</c>) and an
	/// edge triangle list over the full [0,0]..[cL,cL] with the stitched edges (<c>sub_141ec6530</c>). Indices address the
	/// full (cells+1)^2 vertex grid. The strip is expanded to the same triangles as a list (the list technique is drawn).
	/// </summary>
	private static List<uint> BuildOceanIndexSets(int cells, int levels, out (int Start, int Count)[] ranges)
	{
		List<uint> all = new();
		int setLevels = Math.Max(1, levels - 1);
		ranges = new (int, int)[setLevels * 81];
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
				int start = all.Count;
				// sub_141ec6cb0: rect {x0, y0, x1, y1}
				int x0 = va != cl ? 1 : 0, y0 = vc != cl ? 1 : 0;
				int x1 = vb != cl ? cl - 1 : cl, y1 = vd != cl ? cl - 1 : cl;
				List<int> strip = Strip(x0, y0, x1, y1, stride);
				for (int i = 0; i + 2 < strip.Count; i++)
				{
					all.Add((uint)strip[i]); all.Add((uint)strip[i + 1]); all.Add((uint)strip[i + 2]);
				}
				Edges(all, a == 0 ? 0 : va, b == 0 ? 0 : vb, c == 0 ? 0 : vc, d == 0 ? 0 : vd, cl, stride);
				ranges[(level * 81) + (((((a * 3) + b) * 3) + c) * 3) + d] = (start, all.Count - start);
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
		float x = eye.X - (eye.X % OceanMinPatch) - (size * 0.5f);
		float z = eye.Z - (eye.Z % OceanMinPatch) - (size * 0.5f);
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
		// Land half of sub_141ec6e50. The island's ocean-block bitset (terrain +0x298, YSZ) is sized at load by sub_141dd5f60
		// to (+0xa4 x +0xb0 / 8, +0xa8 x +0xb0 / 8) and filled with 0xFFFFFFFF (0x141dd674c..0x141dd6776). No other terrain code
		// writes it, so every 8 m block inside the island footprint blocks the ocean. sub_141dd9610 tests the bit; the world
		// map sub_141dcde40 records the island per 8 m cell. The footprint here is the shipped grid (GridWidth/Height x UnitScale).
		// OFF: the all-set fill is only the load-time state. The run of 2026-11-30 (colony01_3rdparty04_01) showed the ocean
		// missing over the whole footprint and cut on straight lines, while the game draws water inside the footprint, so some
		// later code clears the water bits. That writer is NOT FOUND, so the land test is disabled and every patch goes to the view box.
		bool haveIsland = OceanLandBitsDecoded && _terrain is { } landTerrain && landTerrain.IslandMax.X > landTerrain.IslandMin.X;
		float islandMinX = _terrain?.IslandMin.X ?? 0f, islandMinZ = _terrain?.IslandMin.Z ?? 0f;
		float islandMaxX = _terrain?.IslandMax.X ?? 0f, islandMaxZ = _terrain?.IslandMax.Z ?? 0f;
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
			float m = OceanMinPatch * 0.5f, hs = node.Size * 0.5f;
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
			if (n.Size <= self.Size * 0.999f)
			{
				return 0;
			}
			float ratio = (_oceanCells >> self.Level) * n.Size / self.Size / (_oceanCells >> n.Level);
			return ratio > 3.999f ? 2 : ratio > 1.999f ? 1 : 0;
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
			Vector3 min = new(px - OceanPatchPad, sea - 1f, pz - OceanPatchPad);
			Vector3 max = new(px + s - 1f + OceanPatchPad, sea + 1f, pz + s - 1f + OceanPatchPad);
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
			if (!haveIsland)
			{
				return false;
			}
			float cx = px + (s * 0.5f), cz = pz + (s * 0.5f), x2 = px + s - 1f, z2 = pz + s - 1f;
			ReadOnlySpan<(float X, float Z)> points = [(cx, cz), (px, pz), (x2, z2), (px, z2), (x2, pz), (px, cz), (x2, cz), (cx, pz), (cx, z2)];
			foreach ((float x, float z) in points)
			{
				float rx = MathF.Round(x), rz = MathF.Round(z);
				if (rx < islandMinX || rx >= islandMaxX || rz < islandMinZ || rz >= islandMaxZ)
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
				float h = s * 0.5f;
				c0 = Subdivide(px, pz, h);
				c1 = Subdivide(px + h, pz, h);
				c2 = Subdivide(px + h, pz + h, h);
				c3 = Subdivide(px, pz + h, h);
			}
			int level = 0;
			while (level < _oceanLevels - 1 && !(error > OceanSplitThreshold))
			{
				level++;
				error *= 4f;
			}
			level = Math.Max(0, Math.Min(level, _oceanLevels - 2));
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
}
