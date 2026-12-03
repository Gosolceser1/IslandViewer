using System.Numerics;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>
/// The engine's terrain quadtree level selection, ported from <c>CreateTerrainQuadNode</c>
/// (<c>0x141de21d0</c>, docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md §9 and §11). An iterative work stack starts at
/// the coarsest level; a node is accepted when it reaches the floor level or its projected size
/// P ≤ 1, otherwise it is split into four children one level down. Nodes outside the view are
/// dropped with their subtree (the engine's <c>EBX == 0</c> path).
/// </summary>
public static class TerrainNodeSelection
{
	public readonly record struct Node(int Level, float X, float Z, float Size, float P);

	/// <summary>Per-level min/max height over each node, built once from the terrain vertices.</summary>
	public sealed class HeightBounds
	{
		public required int FinestLevel { get; init; }
		public required int CoarsestLevel { get; init; }
		public required Dictionary<int, int> NodeSize { get; init; }
		public required Dictionary<int, (int Nx, int Nz, float[] Min, float[] Max)> Grid { get; init; }

		/// <summary>Where each level's heights came from, for the log.</summary>
		public required string Source { get; init; }

		public (float Min, float Max) At(int level, float x, float z)
		{
			var (nx, nz, min, max) = Grid[level];
			int size = NodeSize[level];
			int i = Math.Clamp((int)(x / size), 0, nx - 1);
			int j = Math.Clamp((int)(z / size), 0, nz - 1);
			return (min[j * nx + i], max[j * nx + i]);
		}

		/// <summary>
		/// The node's world box: the island's shipped per-node height range for this level
		/// (<c>MinYArray</c>/<c>MaxYArray</c>, <see cref="TerrainLevel.MinY"/>) and the node's own XZ extent.
		/// This is the box <c>sub_141de21d0</c> tests, so no margin is added - padding would be a viewer rule
		/// and the reflection visibility test must use the engine's box, not a conservative substitute.
		/// False when the node's level has no height grid, i.e. it is not a level the island ships.
		/// </summary>
		public bool TryBox(Node node, out Vector3 lo, out Vector3 hi)
		{
			lo = default;
			hi = default;
			if (!Grid.TryGetValue(node.Level, out var grid))
			{
				return false;
			}
			var (nx, nz, min, max) = grid;
			int size = NodeSize[node.Level];
			int i = Math.Clamp((int)((node.X + (node.Size * 0.5f)) / size), 0, nx - 1);
			int j = Math.Clamp((int)((node.Z + (node.Size * 0.5f)) / size), 0, nz - 1);
			int k = (j * nx) + i;
			lo = new Vector3(node.X, min[k], node.Z);
			hi = new Vector3(node.X + node.Size, max[k], node.Z + node.Size);
			return true;
		}
	}

	/// <summary>
	/// Per-node height range: the island's shipped rd3d MinYArray/MaxYArray for every level that ships
	/// one (the engine's node+0x28/+0x2a bounds, see <see cref="TerrainLevel.MinY"/>). A level without an
	/// array falls back to binning the built vertices, which is a viewer substitute and is named in
	/// <see cref="HeightBounds.Source"/> as RenderOmission.
	/// </summary>
	public static HeightBounds? BuildBounds(TerrainMesh terrain)
	{
		if (terrain.NodeSpanByLevel.Count == 0 || terrain.Vertices.Length == 0)
		{
			return null;
		}
		int finest = Math.Max(terrain.MinMeshLevel, terrain.NodeSpanByLevel.Keys.Min());
		int coarsest = terrain.NodeSpanByLevel.Keys.Max();
		var grids = new Dictionary<int, (int, int, float[], float[])>();
		List<int> shippedLevels = [];
		List<int> binnedLevels = [];
		foreach (var (level, size) in terrain.NodeSpanByLevel)
		{
			if (level < finest || size <= 0)
			{
				continue;
			}
			if (terrain.NodeHeightsByLevel.TryGetValue(level, out TerrainLevel? shipped) && shipped.MinY != null && shipped.MaxY != null)
			{
				int sw = shipped.HeightArrayWidth, sh = shipped.HeightArrayHeight;
				float[] smin = new float[sw * sh];
				float[] smax = new float[sw * sh];
				for (int k = 0; k < smin.Length; k++)
				{
					smin[k] = shipped.MinY[k];
					smax[k] = shipped.MaxY[k];
				}
				grids[level] = (sw, sh, smin, smax);
				shippedLevels.Add(level);
				continue;
			}
			binnedLevels.Add(level);
			int nx = Math.Max(1, (int)MathF.Ceiling(terrain.GridWorldX / size));
			int nz = Math.Max(1, (int)MathF.Ceiling(terrain.GridWorldZ / size));
			float[] min = new float[nx * nz];
			float[] max = new float[nx * nz];
			Array.Fill(min, float.PositiveInfinity);
			Array.Fill(max, float.NegativeInfinity);
			foreach (TerrainVertex v in terrain.Vertices)
			{
				int i = Math.Clamp((int)(v.Position.X / size), 0, nx - 1);
				int j = Math.Clamp((int)(v.Position.Z / size), 0, nz - 1);
				int k = j * nx + i;
				min[k] = MathF.Min(min[k], v.Position.Y);
				max[k] = MathF.Max(max[k], v.Position.Y);
			}
			for (int k = 0; k < min.Length; k++)
			{
				if (!float.IsFinite(min[k]))
				{
					min[k] = 0f; // no vertex in the cell: sea level (world 0), the neutral height
					max[k] = 0f;
				}
			}
			grids[level] = (nx, nz, min, max);
		}
		string source = binnedLevels.Count == 0
			? $"node heights from rd3d MinYArray/MaxYArray, level(s) {string.Join(",", shippedLevels.OrderBy(l => l))}"
			: $"RenderOmission  terrain node heights: level(s) {string.Join(",", binnedLevels.OrderBy(l => l))} use the built vertices binned per node ({terrain.NodeHeightStatus}); level(s) {(shippedLevels.Count == 0 ? "none" : string.Join(",", shippedLevels.OrderBy(l => l)))} use rd3d MinYArray/MaxYArray";
		return new HeightBounds { FinestLevel = finest, CoarsestLevel = coarsest, NodeSize = terrain.NodeSpanByLevel, Grid = grids, Source = source };
	}

	/// <summary>
	/// K = 2^lodBias · 512 / hEff (<c>GetTerrainLodPixelScale 0x141de3b60</c>): hEff is the viewport
	/// height scaled down to a budget of factor · 1920·1200 pixels (<c>0x14550e010</c> = 2,304,000)
	/// and <b>capped</b> at 1200 (<c>0x14550df24</c>); 512 is <c>0x14550ded0</c>.
	/// <para>
	/// The cap, at instruction level: <c>141de3bcc MOVSS XMM0,[0x14550df24]</c> (1200.0) /
	/// <c>141de3bd4 COMISS XMM0,XMM6</c> (XMM6 = hEff) / <c>141de3bd7 JA 0x141de3bdc</c> — the jump is
	/// <i>away</i> from the move when 1200 &gt; hEff, so <c>141de3bd9 MOVAPS XMM6,XMM0</c> runs only when
	/// hEff &gt;= 1200 and replaces it with 1200: that is <c>min(hEff, 1200)</c>, not a floor. This port
	/// had it as <c>MathF.Max</c> until 2026-11-15, which made every 1800 frame split more eagerly than
	/// the game (<c>p ∝ hEff</c>, so a 720-px viewport was evaluated as 1200 — 1.67× too eager).
	/// </para>
	/// </summary>
	public static float PixelScale(int viewportWidth, int viewportHeight, float budgetFactor, float lodBias)
	{
		float budget = budgetFactor * 2304000f;
		float h = viewportHeight;
		float area = (float)viewportWidth * viewportHeight;
		if (budget < area)
		{
			h *= MathF.Sqrt(budget / area);
		}
		// Diagnostic (ISLAND_TERRAIN_LOD_FLOOR=1): the pre-2026-11-15 arm, MathF.Max. It splits more
		// eagerly than the exe (the instruction-level evidence for min() is in the summary above), so it
		// exists only to A/B a frame when the node LOD itself is the suspect.
		h = ViewerSwitches.TerrainLodFloor ? MathF.Max(h, 1200f) : MathF.Min(h, 1200f);
		return MathF.Pow(2f, lodBias) * 512f / h;
	}

	public static List<Node> Select(HeightBounds bounds, Vector3 camera, Vector3 forward, float verticalFov, float pixelScale, Vector4[] frustum, Func<Vector4[], Vector3, float, bool> sphereInFrustum)
	{
		var accepted = new List<Node>();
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
		// w = 0.5 + 0.5 (1 - (1 - |cam+0x3c|)^4), cam+0x3c = the view pitch term (INFERRED, §11).
		float pitch = MathF.Min(1f, MathF.Abs(forward.Y));
		float w = 0.5f + 0.5f * (1f - MathF.Pow(1f - pitch, 4f));
		float twoTan = 2f * MathF.Tan(verticalFov * 0.5f);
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
				continue;
			}
			Vector3 delta = Vector3.Max(Vector3.Max(lo - camera, camera - hi), Vector3.Zero);
			float d = MathF.Max(0.001f, delta.Length());
			float p = ((1f - w) * (hMax - hMin + 2f) + w * s) / (d * twoTan) / pixelScale;
			if (level <= bounds.FinestLevel || p <= 1f)
			{
				accepted.Add(new Node(level, x, z, s, p));
				continue;
			}
			int child = level - 1;
			if (!bounds.NodeSize.TryGetValue(child, out int cs) || cs <= 0)
			{
				accepted.Add(new Node(level, x, z, s, p));
				continue;
			}
			for (int q = 0; q < 4; q++)
			{
				float cx = x + (q & 1) * cs;
				float cz = z + (q >> 1) * cs;
				if (cx < bounds.Grid[child].Nx * cs && cz < bounds.Grid[child].Nz * cs)
				{
					stack.Push((child, cx, cz));
				}
			}
		}
		return accepted;
	}
}

