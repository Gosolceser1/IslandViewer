using System.Numerics;
using IslandEditor.Viewer.Passes;
using Vortice.Direct3D12;
using Vortice.DXGI;

using IslandEditor.Rendering;
using IslandEditor.Rendering.Passes;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer.Water;

/// <summary>
/// The ocean surface as the engine draws it: a camera-centred quadtree of 8/16/32/64/128 m patches
/// sharing one 129x129 vertex grid. The single camera-centred quad the viewer used before this file
/// exists only as the <c>ISLAND_WATER_QUAD=1</c> diagnostic arm.
///
/// <para>
/// This file is geometry only: it allocates the shared vertex buffer and the index buffers and
/// produces the per-frame patch list. It does not write the per-patch constant block and does not
/// touch the shader: <see cref="Record"/> hands each patch to a caller-supplied callback that writes
/// whatever the integrator's shader needs. The wave DISPLACEMENT is <c>Shaders/WaterPatch.hlsl</c>'s
/// (the shipped <c>vsWaterFFT</c>), applied per vertex to this grid, so the patches are the surface
/// and not only its tessellation.
/// </para>
///
/// <para>
/// Sources for every constant, per <c>AGENTS.md</c> "No hardcoded content":
/// </para>
///
/// <list type="table">
/// <item><term>patch sizes 8, 16, 32, 64, 128 m and scales 0.125-2</term><description>
///   <c>docs/anno1800/water/ANNO1800-WATER.md (old OCEAN)</c> §0.0 #16 (measured from <c>cbOceanFFTPerCall</c> of
///   161/163/315 draws), repeated in §5.5.2 and §10 B5.</description></item>
/// <item><term>one shared 129x129 vertex grid; index sets for the full strips, the edge-dropped
///   strips and the 288/570-index seams; 161 draws, 1 instance each; dry patches culled</term>
///   <description><c>docs/anno1800/water/ANNO1800-WATER.md (old OCEAN)</c> §0.0 #3 and #16, §5.5.2.</description></item>
/// <item><term>patch size P used at about [8P, 16P) eye distance</term><description><c>docs/anno1800/water/ANNO1800-WATER.md (old OCEAN)</c>
///   §0.0 #16 ("measured"). Implemented here as the quadtree rule "subdivide a node while the eye is
///   closer than 8·P"; that is the invariant whose consequence is the quoted band (see
///   <see cref="RingRatio"/>).</description></item>
/// <item><term><c>cUVBase = patchOrigin / (cDisplacementScale · cOceanPatchLength) · cPerlinSize</c></term>
///   <description><c>docs/anno1800/water/ANNO1800-WATER.md (old PORT-PLAN)</c> §1b (<c>0x141d1af47</c>/<c>0x141d1af4f</c>;
///   the capture's <c>(353.6, 403.0)</c> is <c>(2176, 2480) × 0.1625</c>).</description></item>
/// <item><term><c>cMtxOceanLocal</c> / <c>cMtxOceanWorld</c> / <c>cUVBase</c> / <c>cPerlinMovement</c> /
///   <c>cLocalEye</c> are the per-call block</term><description><c>constants_water.fxh:44-51</c>, as
///   tabulated in <c>docs/anno1800/water/ANNO1800-WATER.md (old OCEAN)</c> §5.2.</description></item>
/// <item><term>triangles are drawn <c>TriangleList</c> with back-face culling off (seam lists are
///   <c>CullMode = NONE</c>)</term><description><c>water_ocean.fx:1242-1265</c>, <c>docs/anno1800/water/ANNO1800-WATER.md (old OCEAN)</c>
///   §2.3. The viewer's water PSO is already <c>CullNone</c>, so the meshes here do not depend on a
///   winding convention.</description></item>
/// </list>
///
/// <para>
/// Inferred (marked so they are not mistaken for recovered facts):
/// </para>
///
/// <list type="bullet">
/// <item><description><b>Base patch length 64 m.</b> The doc gives sizes 8-128 m and the captured
///   <c>cMtxOceanLocal</c> scales 0.125-2 (<c>docs/anno1800/water/ANNO1800-WATER.md (old OCEAN)</c> §0.0 #16), and the viewer's own constants
///   trace records the engine's x/z scale as <c>patchSize / (settings+0xfc &gt;&gt; level)</c>
///   (<c>Environment/WaterSettings.cs</c> §"perlin base"), i.e. the shared grid spans 64 units and a
///   patch of size P is that grid scaled by P/64. So the 64 m base is the engine's, not a viewer
///   choice: 8/0.125 = 128/2 = 64.</description></item>
/// <item><description><b>The local vertex positions are centred on the patch</b>
///   (<c>x, z ∈ [-32, +32]</c> at the 64 m base, cell 0.5 m). The engine's <c>posLocal</c>
///   (<c>water_ocean.fx:129</c>) is not established as corner- or centre-origin - a pure
///   <c>cMtxOceanLocal</c> scale maps either anchoring, and the captured <c>cUVBase</c>
///   <c>(2176, 2480)</c> is a multiple of 8, consistent with both. <see cref="OceanPatch"/> exposes the
///   centre, the min corner and the matrices, so a frame diff can settle it without touching this
///   file's geometry.</description></item>
/// <item><description><b>The edge-dropped index set drops every second vertex of a boundary edge and
///   closes the strip with a three-triangle fan.</b> The doc proves that such an index set exists ("the
///   edge-dropped strips") but not its packing, so this is one implementation of a 2:1 stitch: the finer
///   side of a level boundary drops the odd vertices of that edge, the coarser side keeps its full edge,
///   and the two then share exactly the same vertex positions. The engine additionally draws the levels'
///   join as a separate no-cull triangle list (technique 1, 15 of the 161 draws, <c>docs/anno1800/water/ANNO1800-WATER.md (old OCEAN)</c> §0.0
///   #4); those seam lists' "288/570 index" packing is not established and is not reproduced
///   here.</description></item>
/// <item><description><b>Node selection uses the planar (XZ) distance from the eye to the node
///   rectangle</b>, not to its centre. With the "closer than 8P" test the accepted leaf's distance
///   therefore lands in [8P, ~17P) instead of the measured [8P, 16P): the parent's test bounds it only
///   by 16P on the parent rectangle. Using the rectangle rather than the centre is deliberate - a
///   node that extends under the camera must not stay coarse because its centre is far.</description></item>
/// <item><description><b>What <c>cLocalEye</c> means</b> is not recovered. <see cref="OceanPatch.LocalEye"/>
///   returns the eye in this file's patch-local frame, which is the inverse of the patch transform and
///   the only reading consistent with the name; it is a convenience for the integrator, unused here.</description></item>
/// </list>
///
/// <para>
/// <b>The captured 8190/8320 index counts are a Water-tier difference, now decoded.</b> The engine's
/// patch grid resolution is not a constant: it is <c>settings+0xfc</c>, which the Water tier applier
/// <c>0x14f8dc270</c> writes as <b>32 / 64 / 128</b> cells per side for tiers 0 / 1 / 2. The mesh
/// builder <c>0x141ec29b0</c> reads it (<c>uVar8 = *(uint *)(settings + 0xfc)</c>), allocates
/// <c>(n+1)^2 * 8</c> bytes for the shared vertex grid and fills each vertex with <c>(col, row)</c> as
/// floats - the 8-byte patch-local vertex this file mirrors.
///
/// A patch drawn as a triangle strip is <c>n</c> rows of <c>2n+2</c> indices, i.e. <c>2n^2 + 2n</c>:
/// <c>n = 64</c> gives <b>8,320</b> and <c>n = 32</c> gives 2,112 - so the capture's <c>8320</c> (and
/// <c>8190</c>, one row short) came from a session whose <c>settings+0xfc</c> was <b>64</b>, i.e.
/// **Water tier 1**, not tier 2. The 129x129 grid this file builds is exactly tier 2's
/// <c>n = 128</c> (128 rows of 258 = 33,024 indices), so both are right for their own tier and there
/// is no 4x overdraw to explain - only a tier the capture happened to use.
///
/// The same builder derives the cascade's level count from <c>n</c> (<c>log2(n)</c>, stored at
/// <c>watermgr+0x1fc</c>), which is why the engine's extent clamp is <c>+0x1fc - 2</c>
/// (<c>docs/anno1800/water/ANNO1800-WATER.md</c> §5.3), and holds per-level index counts
/// <c>{0, 0, 4284, 18828, 69444, 254412, 956916, 3689820, 14464836}</c> at <c>0x141ec2c1x</c>.
/// </para>
///
/// <para>
/// Viewer rendering rule (allowable literal, <c>AGENTS.md</c> case 3): the quadtree's outer half-extent
/// is a parameter the caller derives from the camera's far plane - the same rule the current water quad
/// uses (<c>WaterVS</c> scales the quad by the far plane, <c>docs/anno1800/water/ANNO1800-WATER.md (old OCEAN)</c> §4.8), so the sea keeps the
/// extent it has today.
/// </para>
/// </summary>
internal sealed class OceanPatchMesh : IDisposable
{
	/// <summary>The engine's default Water tier-2 row: 128 cells per side (<c>settings+0xfc</c>).</summary>
	public const int DefaultGridCells = 128;

	/// <summary>The default grid's 129 vertices per side.</summary>
	public const int DefaultGridVertices = DefaultGridCells + 1;

	/// <summary><c>POSITION</c> R32G32B32_Float, 12 bytes - the layout <c>WaterVS</c> already consumes.</summary>
	public const int VertexStride = 12;

	/// <summary>
	/// The length the shared vertex grid is authored at: 8 m / 0.125 = 128 m / 2 = 64 m
	/// (<c>docs/anno1800/water/ANNO1800-WATER.md (old OCEAN)</c> §0.0 #16). A patch of size P is drawn with the grid scaled by P/64.
	/// </summary>
	public const float BasePatchSize = 64f;

	/// <summary>The finest patch, i.e. <c>PatchSizes[0]</c> (<c>docs/anno1800/water/ANNO1800-WATER.md (old OCEAN)</c> §0.0 #16).</summary>
	public const float FinestPatchSize = 8f;

	/// <summary>The coarsest patch, i.e. <c>PatchSizes[^1]</c>: also the quadtree root's cell size.</summary>
	public const float RootSize = 128f;

	/// <summary>Patch sizes in metres, finest first (<c>docs/anno1800/water/ANNO1800-WATER.md (old OCEAN)</c> §0.0 #16).</summary>
	public static readonly float[] PatchSizes = [FinestPatchSize, 16f, 32f, 64f, RootSize];

	/// <summary>
	/// The quadtree's "size P is used at [8P, 16P)" rule, as the subdivision invariant: a node of size
	/// P is split while the eye is closer than <c>RingRatio · P</c> (<c>docs/anno1800/water/ANNO1800-WATER.md (old OCEAN)</c> §0.0 #16).
	/// </summary>
	public const float RingRatio = 8f;

	/// <summary>Side flags of <see cref="OceanPatch.DropMask"/>: the edge has no same-size neighbour.</summary>
	public const int EdgeWest = 1;

	public const int EdgeEast = 2;

	public const int EdgeSouth = 4;

	public const int EdgeNorth = 8;

	/// <summary>Every edge is a level boundary (the default "edge-dropped" set).</summary>
	public const int EdgeAll = EdgeWest | EdgeEast | EdgeSouth | EdgeNorth;

	private readonly int _cells;
	private readonly int _gridVertices;
	private readonly int _vertexCount;
	private readonly int _fullIndexCount;
	private readonly int _stripIndexCount;
	private readonly float _cellEpsilon;

	private readonly ID3D12Device _device;
	private readonly ID3D12Resource _vertices;

	/// <summary>
	/// The same 129x129 grid as <see cref="_vertices"/>, but as the engine's <c>float2 PositionOS</c>
	/// (x, z) — the input signature <c>vsWaterFFT</c> declares. The ported vertex shader reads a
	/// <c>float3</c> and builds (x, 0, z); the shipped shader reads the first two floats as its 2D grid.
	/// </summary>
	private readonly ID3D12Resource _shippedVertices;

	private const uint ShippedVertexStride = 8;
	private readonly Dictionary<int, IndexRange> _indexSets = new();

	/// <summary>The quadtree's leaves. Rebuilt only when the eye crosses a root cell (see <see cref="Update"/>).</summary>
	private readonly List<OceanPatch> _leaves = new();

	/// <summary>The leaves that survive this frame's culls; what <see cref="Patches"/> returns.</summary>
	private readonly List<OceanPatch> _visible = new();

	/// <summary>Leaf index + 1 per 8 m cell, for the cull/stitch neighbour probe; 0 = not covered.</summary>
	private int[] _cover = [];

	private int _coverMinCellX;
	private int _coverMinCellZ;
	private int _coverSide;
	private int _treeCellX = int.MinValue;
	private int _treeCellZ = int.MinValue;
	private float _treeCoverage = float.NaN;
	private bool _reported;

	/// <summary>
	/// Dry-land cull: returns <c>true</c> when the patch rectangle (min xz, max xz) lies entirely over
	/// land, which skips the patch (<c>docs/anno1800/water/ANNO1800-WATER.md (old OCEAN)</c> §0.0 #16: "patches that are entirely dry are
	/// culled"). The caller supplies the predicate from the island's water mask; this file reads no
	/// files and holds no island data.
	/// </summary>
	public Func<Vector2, Vector2, bool>? DryCull { get; set; }

	/// <summary>
	/// Optional second cull (a frustum test, typically). Returns <c>true</c> to skip the patch. Kept
	/// separate from <see cref="DryCull"/> because the two have different meanings and only this one
	/// changes every frame.
	/// </summary>
	public Func<OceanPatch, bool>? Cull { get; set; }

	/// <summary>The shared 129x129 vertex buffer (positions in patch-local metres, <c>y = 0</c>).</summary>
	public ID3D12Resource VertexBuffer => _vertices;

	/// <summary>The shared grid's vertex count (<c>(cells + 1)²</c>).</summary>
	public int Vertices => _vertexCount;

	/// <summary>The engine's <c>settings+0xfc</c> for this session: 32, 64 or 128 cells per side.</summary>
	public int Cells => _cells;

	/// <summary>
	/// This frame's patches, in draw order. Valid until the next <see cref="Update"/> call; the list is
	/// reused, so do not hold on to it.
	/// </summary>
	public IReadOnlyList<OceanPatch> Patches => _visible;

	/// <summary>Leaves the eye-distance rule placed for this tree, before the culls.</summary>
	public int LeafCount => _leaves.Count;

	/// <summary>Leaves <see cref="DryCull"/> removed this frame; 0 when no predicate is set.</summary>
	public int DryCulled { get; private set; }

	/// <summary>Leaves <see cref="Cull"/> removed this frame.</summary>
	public int Culled { get; private set; }

	public OceanPatchMesh(ID3D12Device device, int gridCells = DefaultGridCells)
	{
		if (gridCells is not (32 or 64 or 128))
		{
			throw new ArgumentOutOfRangeException(nameof(gridCells), gridCells, "the engine's Water row writes 32, 64 or 128 cells per side (settings+0xfc)");
		}
		_device = device;
		_cells = gridCells;
		_gridVertices = gridCells + 1;
		_vertexCount = _gridVertices * _gridVertices;
		_fullIndexCount = _cells * _cells * 6;
		_stripIndexCount = 2 * _cells * (_cells + 1);
		_cellEpsilon = FinestPatchSize / _cells / 2f;
		// The grid at the 64 m base: x, z in [-32, +32], cell 0.5 m at tier 2. INFERRED centre origin (header).
		Vector3[] vertices = new Vector3[_vertexCount];
		float half = BasePatchSize * 0.5f;
		float step = BasePatchSize / _cells;
		for (int j = 0; j < _gridVertices; j++)
		{
			for (int i = 0; i < _gridVertices; i++)
			{
				vertices[j * _gridVertices + i] = new Vector3(-half + i * step, 0f, -half + j * step);
			}
		}
		_vertices = GpuUpload.CreateBuffer(device, (ulong)vertices.Length * VertexStride);
		Span<Vector3> destination = _vertices.Map<Vector3>(0, vertices.Length);
		vertices.AsSpan().CopyTo(destination);
		_vertices.Unmap(0);
		Vector2[] shipped = new Vector2[vertices.Length];
		for (int i = 0; i < vertices.Length; i++)
		{
			shipped[i] = new Vector2(vertices[i].X, vertices[i].Z);
		}
		_shippedVertices = GpuUpload.CreateBuffer(device, (ulong)shipped.Length * ShippedVertexStride);
		Span<Vector2> shippedDestination = _shippedVertices.Map<Vector2>(0, shipped.Length);
		shipped.AsSpan().CopyTo(shippedDestination);
		_shippedVertices.Unmap(0);

		// Both sets the engine's two techniques need exist before the first frame: the full grid and
		// the all-sides-dropped stitch. Any other mask is built on first use.
		IndexSet(0);
		IndexSet(EdgeAll);
	}

	/// <summary>
	/// Rebuilds the patch list for this frame. <paramref name="eye"/> is the camera position in world
	/// metres; <paramref name="coverage"/> is the quadtree's half-extent, which the caller derives from
	/// the camera far plane (viewer rendering rule - see the class header).
	///
	/// <para>
	/// The quadtree is aligned to its own 128 m world grid and is rebuilt only when the eye crosses a
	/// 128 m cell boundary (or the coverage changes), so patch boundaries never swim while the camera
	/// moves inside a cell. Culling is applied every frame: that is the cheap part.
	/// </para>
	///
	/// <para>
	/// Cost: the patch count grows with the square of <paramref name="coverage"/>, and each patch is a
	/// full 128x128-cell grid, so a large far plane produces a large draw volume. Supply <see cref="Cull"/>
	/// (a frustum test) and note the class header's measured-cost discrepancy before choosing coverage.
	/// </para>
	/// </summary>
	public void Update(Vector3 eye, float coverage)
	{
		if (!(coverage > 0f) || !float.IsFinite(coverage))
		{
			throw new ArgumentOutOfRangeException(nameof(coverage), coverage, "the ocean's half-extent must be a positive finite distance (derive it from the camera far plane)");
		}
		int cellX = (int)MathF.Floor(eye.X / RootSize);
		int cellZ = (int)MathF.Floor(eye.Z / RootSize);
		if (cellX != _treeCellX || cellZ != _treeCellZ || MathF.Abs(coverage - _treeCoverage) > 1e-3f)
		{
			Rebuild(eye, coverage, cellX, cellZ);
			_treeCellX = cellX;
			_treeCellZ = cellZ;
			_treeCoverage = coverage;
		}
		Filter();
		if (!_reported && _visible.Count > 0)
		{
			_reported = true;
			Log.Info("water.mesh.patches", $"water    ocean patch mesh: {Describe()}, shared {_gridVertices}x{_gridVertices} grid, {RingRatio:0}x ring rule, stripe {_stripIndexCount} indices (FUN_141ec6cb0: 2n^2+2n, drawn as a triangle strip) / 2:1-stitched list {_fullIndexCount} / edge-dropped {IndexSet(EdgeAll).Count} (docs/anno1800/readers/ENGINE-READERS-CATALOG.md 43.1-43.2); the captured 8190/8320 is n = 64 (settings+0xfc = 64, Water tier 1), so this 129x129 grid is tier 2");
		}
	}

	/// <summary>
	/// Draws every visible patch: binds the shared vertex buffer and the index buffer for the patch's
	/// edge mask, calls <paramref name="writePerCall"/> (the caller writes its per-patch constants
	/// there) and issues one <c>DrawIndexedInstanced</c> with one instance - the engine's own draw
	/// structure (<c>docs/anno1800/water/ANNO1800-WATER.md (old OCEAN)</c> §0.0 #3).
	///
	/// <para>
	/// The caller owns the root signature, the PSO and the descriptor heap. Returns the number of draws
	/// issued.
	/// </para>
	/// </summary>
	public int Record(ID3D12GraphicsCommandList commandList, Action<ID3D12GraphicsCommandList, OceanPatch>? writePerCall = null, bool shippedVertices = false)
	{
		if (_visible.Count == 0)
		{
			return 0;
		}
		ID3D12Resource vertexBuffer = shippedVertices ? _shippedVertices : _vertices;
		uint stride = shippedVertices ? ShippedVertexStride : VertexStride;
		commandList.IASetVertexBuffers(0, new VertexBufferView(vertexBuffer.GPUVirtualAddress, (uint)(_vertexCount * stride), stride));
		commandList.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleList);
		int boundMask = -1;
		uint boundCount = 0;
		bool boundStrip = false;
		int draws = 0;
		foreach (OceanPatch patch in _visible)
		{
			// Mask 0 is the engine's serpentine strip over the whole grid (FUN_141ec6cb0, drawn as the
			// shipped technique 0's TriStrip); a stitched set is a triangle list.
			bool strip = patch.DropMask == 0;
			if (patch.DropMask != boundMask || strip != boundStrip)
			{
				IndexRange range = IndexSet(patch.DropMask);
				commandList.IASetIndexBuffer(range.Buffer.GPUVirtualAddress, range.Count * 4, Format.R32_UInt);
				commandList.IASetPrimitiveTopology(strip
					? Vortice.Direct3D.PrimitiveTopology.TriangleStrip
					: Vortice.Direct3D.PrimitiveTopology.TriangleList);
				boundMask = patch.DropMask;
				boundStrip = strip;
				boundCount = range.Count;
			}
			writePerCall?.Invoke(commandList, patch);
			commandList.DrawIndexedInstanced(boundCount, 1, 0, 0, 0);
			draws++;
		}
		return draws;
	}

	/// <summary>
	/// The index buffer for one edge mask, built on first use. Mask 0 is the engine's serpentine strip
	/// over the full grid (<see cref="_stripIndexCount"/> = 33,024 indices at n = 128, drawn as a triangle
	/// strip); <see cref="EdgeAll"/> is the 2:1 stitch on all four edges as a triangle list
	/// (<see cref="_fullIndexCount"/>-sized). Every patch of the same mask shares one buffer.
	/// </summary>
	public (ID3D12Resource Buffer, int Count) IndexBuffer(int dropMask)
	{
		IndexRange range = IndexSet(dropMask);
		return (range.Buffer, (int)range.Count);
	}

	/// <summary>"N patches (8 m: a, 16 m: b, ...), N draws" - for the run log, not for the frame path.</summary>
	public string Describe()
	{
		Span<int> counts = stackalloc int[PatchSizes.Length];
		foreach (OceanPatch patch in _visible)
		{
			counts[patch.Level]++;
		}
		string sizes = string.Empty;
		for (int level = 0; level < PatchSizes.Length; level++)
		{
			if (counts[level] == 0)
			{
				continue;
			}
			sizes += sizes.Length == 0 ? $"{PatchSizes[level]:0} m: {counts[level]}" : $", {PatchSizes[level]:0} m: {counts[level]}";
		}
		return $"{_visible.Count} patch(es) ({sizes}), {_visible.Count} 1-instance draw(s)";
	}

	// ------------------------------------------------------------------ quadtree

	private void Rebuild(Vector3 eye, float coverage, int cellX, int cellZ)
	{
		_leaves.Clear();
		float rootX = cellX * RootSize;
		float rootZ = cellZ * RootSize;
		// Root cells covering the whole square of side 2*coverage, world-aligned to RootSize.
		int n = (int)MathF.Ceiling(coverage / RootSize);
		Stack<(float X, float Z, float Size)> pending = new();
		for (int gz = -n; gz < n; gz++)
		{
			for (int gx = -n; gx < n; gx++)
			{
				pending.Push((rootX + gx * RootSize, rootZ + gz * RootSize, RootSize));
			}
		}
		while (pending.Count > 0)
		{
			(float x, float z, float size) = pending.Pop();
			float centreX = x + size * 0.5f;
			float centreZ = z + size * 0.5f;
			// Planar distance from the eye to the node rectangle (header: INFERRED choice).
			float dx = MathF.Max(0f, MathF.Abs(eye.X - centreX) - size * 0.5f);
			float dz = MathF.Max(0f, MathF.Abs(eye.Z - centreZ) - size * 0.5f);
			float distance = MathF.Sqrt(dx * dx + dz * dz);
			if (size > FinestPatchSize && distance < RingRatio * size)
			{
				float half = size * 0.5f;
				pending.Push((x, z, half));
				pending.Push((x + half, z, half));
				pending.Push((x, z + half, half));
				pending.Push((x + half, z + half, half));
				continue;
			}
			_leaves.Add(new OceanPatch(centreX, centreZ, size, LevelOf(size), 0));
		}

		// Neighbour cover: one entry per 8 m cell (the finest patch size, so every edge lands on it).
		int cellsPerRoot = (int)(RootSize / FinestPatchSize);
		_coverMinCellX = cellX * cellsPerRoot - n * cellsPerRoot;
		_coverMinCellZ = cellZ * cellsPerRoot - n * cellsPerRoot;
		_coverSide = 2 * n * cellsPerRoot;
		BuildCover();

		// 2:1 balance. AddStitch joins a patch to a neighbour exactly twice its size (it drops every
		// second edge vertex); a larger level jump would leave a T-junction slit, which is the straight
		// line seen along a patch edge. Split any leaf whose edge has a neighbour more than one level
		// finer, and rebuild the cover until the tree is balanced. This is the quadtree rule the stitch
		// requires, not a rendering preference.
		for (int pass = 0; pass < 8; pass++)
		{
			List<OceanPatch> balanced = new(_leaves.Count);
			bool split = false;
			foreach (OceanPatch patch in _leaves)
			{
				if (patch.Size <= FinestPatchSize || !FinerThanHalfAcross(patch))
				{
					balanced.Add(patch);
					continue;
				}
				float half = patch.Size * 0.5f;
				float quarter = half * 0.5f;
				balanced.Add(new OceanPatch(patch.CentreX - quarter, patch.CentreZ - quarter, half, LevelOf(half), 0));
				balanced.Add(new OceanPatch(patch.CentreX + quarter, patch.CentreZ - quarter, half, LevelOf(half), 0));
				balanced.Add(new OceanPatch(patch.CentreX - quarter, patch.CentreZ + quarter, half, LevelOf(half), 0));
				balanced.Add(new OceanPatch(patch.CentreX + quarter, patch.CentreZ + quarter, half, LevelOf(half), 0));
				split = true;
			}
			if (!split)
			{
				break;
			}
			_leaves.Clear();
			_leaves.AddRange(balanced);
			BuildCover();
		}

		// A side is dropped when the patch across it is coarser: the finer side gives up its odd edge
		// vertices so both edges share the same positions (header: INFERRED stitch).
		for (int k = 0; k < _leaves.Count; k++)
		{
			OceanPatch patch = _leaves[k];
			int mask = 0;
			if (CoarserAcross(patch, EdgeWest))
			{
				mask |= EdgeWest;
			}
			if (CoarserAcross(patch, EdgeEast))
			{
				mask |= EdgeEast;
			}
			if (CoarserAcross(patch, EdgeSouth))
			{
				mask |= EdgeSouth;
			}
			if (CoarserAcross(patch, EdgeNorth))
			{
				mask |= EdgeNorth;
			}
			if (mask != 0)
			{
				_leaves[k] = patch with { DropMask = mask };
			}
		}
		// Build the index sets this tree needs here, not in the middle of command recording.
		foreach (OceanPatch patch in _leaves)
		{
			IndexSet(patch.DropMask);
		}
	}

	/// <summary>
	/// True when a neighbour across one of the four edges is more than one level finer than
	/// <paramref name="patch"/> (less than half its size). The stitch can only join a 2:1 pair.
	/// </summary>
	private bool FinerThanHalfAcross(OceanPatch patch)
	{
		float cx = patch.CentreX;
		float cz = patch.CentreZ;
		float q = patch.Size * 0.25f;
		Span<float> probeX = stackalloc float[12];
		Span<float> probeZ = stackalloc float[12];
		int n = 0;
		// West and east: three probes along z.
		for (int side = 0; side < 2; side++)
		{
			float x = side == 0 ? patch.MinX - _cellEpsilon : patch.MaxX + _cellEpsilon;
			probeX[n] = x; probeZ[n++] = patch.MinZ + q;
			probeX[n] = x; probeZ[n++] = cz;
			probeX[n] = x; probeZ[n++] = patch.MaxZ - q;
		}
		// South and north: three probes along x.
		for (int side = 0; side < 2; side++)
		{
			float z = side == 0 ? patch.MinZ - _cellEpsilon : patch.MaxZ + _cellEpsilon;
			probeX[n] = patch.MinX + q; probeZ[n++] = z;
			probeX[n] = cx; probeZ[n++] = z;
			probeX[n] = patch.MaxX - q; probeZ[n++] = z;
		}
		for (int i = 0; i < n; i++)
		{
			int column = CellX(probeX[i]) - _coverMinCellX;
			int row = CellZ(probeZ[i]) - _coverMinCellZ;
			if (column < 0 || row < 0 || column >= _coverSide || row >= _coverSide)
			{
				continue;
			}
			int neighbour = _cover[row * _coverSide + column];
			if (neighbour != 0 && _leaves[neighbour - 1].Size * 2f < patch.Size)
			{
				return true;
			}
		}
		return false;
	}

	private static int CellX(float worldX) => (int)MathF.Floor(worldX / FinestPatchSize);

	private static int CellZ(float worldZ) => (int)MathF.Floor(worldZ / FinestPatchSize);

	/// <summary>Fills the 8 m neighbour cover with leaf index + 1 from the current leaves.</summary>
	private void BuildCover()
	{
		if (_cover.Length != _coverSide * _coverSide)
		{
			_cover = new int[_coverSide * _coverSide];
		}
		else
		{
			Array.Clear(_cover);
		}
		for (int k = 0; k < _leaves.Count; k++)
		{
			OceanPatch patch = _leaves[k];
			int c0x = CellX(patch.MinX);
			int c1x = CellX(patch.MaxX - _cellEpsilon);
			int c0z = CellZ(patch.MinZ);
			int c1z = CellZ(patch.MaxZ - _cellEpsilon);
			for (int cz = c0z; cz <= c1z; cz++)
			{
				int row = (cz - _coverMinCellZ) * _coverSide;
				for (int cx = c0x; cx <= c1x; cx++)
				{
					int index = row + (cx - _coverMinCellX);
					if ((uint)index < (uint)_cover.Length)
					{
						_cover[index] = k + 1;
					}
				}
			}
		}
	}

	/// <summary>The patch across one side of <paramref name="patch"/> is larger than the patch itself.</summary>
	private bool CoarserAcross(OceanPatch patch, int side)
	{
		// Probe just outside the edge at three points along it, so a corner-adjacent finer patch cannot
		// hide a coarse one.
		float cx = patch.CentreX;
		float cz = patch.CentreZ;
		float q = patch.Size * 0.25f;
		Span<float> probeX = stackalloc float[3];
		Span<float> probeZ = stackalloc float[3];
		switch (side)
		{
			case EdgeWest:
				probeX[0] = probeX[1] = probeX[2] = patch.MinX - _cellEpsilon;
				probeZ[0] = patch.MinZ + q; probeZ[1] = cz; probeZ[2] = patch.MaxZ - q;
				break;
			case EdgeEast:
				probeX[0] = probeX[1] = probeX[2] = patch.MaxX + _cellEpsilon;
				probeZ[0] = patch.MinZ + q; probeZ[1] = cz; probeZ[2] = patch.MaxZ - q;
				break;
			case EdgeSouth:
				probeZ[0] = probeZ[1] = probeZ[2] = patch.MinZ - _cellEpsilon;
				probeX[0] = patch.MinX + q; probeX[1] = cx; probeX[2] = patch.MaxX - q;
				break;
			default:
				probeZ[0] = probeZ[1] = probeZ[2] = patch.MaxZ + _cellEpsilon;
				probeX[0] = patch.MinX + q; probeX[1] = cx; probeX[2] = patch.MaxX - q;
				break;
		}
		bool coarser = false;
		for (int i = 0; i < 3; i++)
		{
			int column = CellX(probeX[i]) - _coverMinCellX;
			int row = CellZ(probeZ[i]) - _coverMinCellZ;
			if (column < 0 || row < 0 || column >= _coverSide || row >= _coverSide)
			{
				// Outside the quadtree: the outer boundary of the sea. Dropping the edge there is free.
				return true;
			}
			int neighbour = _cover[row * _coverSide + column];
			if (neighbour == 0)
			{
				continue;
			}
			if (_leaves[neighbour - 1].Size > patch.Size)
			{
				coarser = true;
			}
		}
		return coarser;
	}

	private void Filter()
	{
		_visible.Clear();
		DryCulled = 0;
		Culled = 0;
		foreach (OceanPatch patch in _leaves)
		{
			if (DryCull is { } dry && dry(new Vector2(patch.MinX, patch.MinZ), new Vector2(patch.MaxX, patch.MaxZ)))
			{
				DryCulled++;
				continue;
			}
			if (Cull is { } cull && cull(patch))
			{
				Culled++;
				continue;
			}
			_visible.Add(patch);
		}
	}

	private static int LevelOf(float size)
	{
		for (int level = 0; level < PatchSizes.Length; level++)
		{
			if (PatchSizes[level] == size)
			{
				return level;
			}
		}
		return PatchSizes.Length - 1;
	}

	// ------------------------------------------------------------------ index sets

	/// <summary>
	/// The engine's patch index list for a cell rectangle: <b>one serpentine triangle strip</b>, transcribed
	/// line for line from <c>FUN_141ec6cb0</c> (docs/anno1800/readers/ENGINE-READERS-CATALOG.md §43.1).
	/// Even rows walk right to left, odd rows left to right, two indices per column step and one extra
	/// pair to turn the row; the strip is drawn with <c>PrimitiveTopology.TriangleStrip</c>, which is the
	/// topology the shipped technique 0 declares. <c>2n^2 + 2n</c> indices for a full patch.
	/// </summary>
	private uint[] BuildStrip(int colStart, int rowStart, int colEnd, int rowEnd)
	{
		int cols = colEnd - colStart;
		int rows = rowEnd - rowStart;
		List<uint> indices = new(2 * rows * (cols + 1));
		bool flip = false;
		for (int row = 0; row < rows; row++)
		{
			int r = rowStart + row;
			if (!flip)
			{
				indices.Add(Vertex(colStart + cols, r + 1));
				indices.Add(Vertex(colStart + cols, r));
				for (int c = cols - 1; c >= 0; c--)
				{
					indices.Add(Vertex(colStart + c, r + 1));
					indices.Add(Vertex(colStart + c, r));
				}
			}
			else
			{
				indices.Add(Vertex(colStart, r));
				indices.Add(Vertex(colStart, r + 1));
				for (int c = 0; c < cols; c++)
				{
					indices.Add(Vertex(colStart + c + 1, r));
					indices.Add(Vertex(colStart + c + 1, r + 1));
				}
			}
			flip = !flip;
		}
		return indices.ToArray();
	}

	/// <summary>
	/// Builds one index set. Mask 0 is the engine's serpentine strip over the whole grid
	/// (<see cref="BuildStrip"/>). On a dropped side the edge keeps only every second vertex and the
	/// strip between it and the first full row is closed by a three-triangle fan (<see cref="AddStitch"/>),
	/// so the patch joins a neighbour twice its size on exactly that neighbour's vertex positions with no
	/// T-junction on either side of the join. The horizontal bands own the four corner cells, so no cell
	/// is emitted twice.
	/// </summary>
	private uint[] BuildIndices(int mask)
	{
		List<uint> indices = new(_fullIndexCount);
		if (mask == 0)
		{
			return BuildStrip(0, 0, _cells, _cells);
		}

		// Interior: cells 1..126 on both axes, at full density.
		for (int j = 1; j < _cells - 1; j++)
		{
			for (int i = 1; i < _cells - 1; i++)
			{
				AddQuad(indices, i, j, i + 1, j + 1);
			}
		}
		// South / north rows (j = 0 / 127), stitching along x; these own the corner cells.
		if ((mask & EdgeSouth) != 0)
		{
			for (int i = 0; i < _cells; i += 2)
			{
				AddStitch(indices, Vertex(i, 0), Vertex(i + 2, 0), Vertex(i + 1, 1), Vertex(i, 1), Vertex(i + 2, 1));
			}
		}
		else
		{
			for (int i = 0; i < _cells; i++)
			{
				AddQuad(indices, i, 0, i + 1, 1);
			}
		}
		if ((mask & EdgeNorth) != 0)
		{
			for (int i = 0; i < _cells; i += 2)
			{
				AddStitch(indices, Vertex(i, _cells), Vertex(i + 2, _cells), Vertex(i + 1, _cells - 1), Vertex(i, _cells - 1), Vertex(i + 2, _cells - 1));
			}
		}
		else
		{
			for (int i = 0; i < _cells; i++)
			{
				AddQuad(indices, i, _cells - 1, i + 1, _cells);
			}
		}
		// West / east columns (i = 0 / 127), stitching along z, excluding the corner cells the rows own.
		if ((mask & EdgeWest) != 0)
		{
			for (int j = 1; j < _cells - 1; j += 2)
			{
				AddStitch(indices, Vertex(0, j), Vertex(0, j + 2), Vertex(1, j + 1), Vertex(1, j), Vertex(1, j + 2));
			}
		}
		else
		{
			for (int j = 1; j < _cells - 1; j++)
			{
				AddQuad(indices, 0, j, 1, j + 1);
			}
		}
		if ((mask & EdgeEast) != 0)
		{
			for (int j = 1; j < _cells - 1; j += 2)
			{
				AddStitch(indices, Vertex(_cells, j), Vertex(_cells, j + 2), Vertex(_cells - 1, j + 1), Vertex(_cells - 1, j), Vertex(_cells - 1, j + 2));
			}
		}
		else
		{
			for (int j = 1; j < _cells - 1; j++)
			{
				AddQuad(indices, _cells - 1, j, _cells, j + 1);
			}
		}
		return indices.ToArray();
	}

	/// <summary>
	/// One 2x1-cell strip whose outer edge (vertices <paramref name="a"/> and <paramref name="b"/>, two
	/// cells apart) has no middle vertex, closed against the full row at <paramref name="l"/>,
	/// <paramref name="m"/> and <paramref name="r"/> by three triangles. The classic 2:1 stitch: it
	/// covers exactly the two cells, uses no vertex on the dropped edge between a and b, and leaves no
	/// T-junction on the interior side. Culling is off, so the winding is only kept consistent.
	/// </summary>
	private static void AddStitch(List<uint> indices, uint a, uint b, uint m, uint l, uint r)
	{
		indices.Add(a);
		indices.Add(b);
		indices.Add(m);
		indices.Add(a);
		indices.Add(m);
		indices.Add(l);
		indices.Add(m);
		indices.Add(b);
		indices.Add(r);
	}

	/// <summary>Two triangles over the cell block (i0,j0)-(i1,j1), consistent winding (culling is off).</summary>
	private void AddQuad(List<uint> indices, int i0, int j0, int i1, int j1)
	{
		uint a = Vertex(i0, j0);
		uint b = Vertex(i1, j0);
		uint c = Vertex(i1, j1);
		uint d = Vertex(i0, j1);
		indices.Add(a);
		indices.Add(b);
		indices.Add(d);
		indices.Add(b);
		indices.Add(c);
		indices.Add(d);
	}

	private uint Vertex(int i, int j) => (uint)(j * _gridVertices + i);

	private IndexRange IndexSet(int dropMask)
	{
		if (_indexSets.TryGetValue(dropMask, out IndexRange cached))
		{
			return cached;
		}
		uint[] indices = BuildIndices(dropMask);
		ID3D12Resource buffer = GpuUpload.CreateBuffer(_device, (ulong)indices.Length * 4);
		Span<uint> destination = buffer.Map<uint>(0, indices.Length);
		indices.AsSpan().CopyTo(destination);
		buffer.Unmap(0);
		IndexRange range = new(buffer, (uint)indices.Length);
		_indexSets[dropMask] = range;
		return range;
	}

	public void Dispose()
	{
		_vertices.Dispose();
		_shippedVertices.Dispose();
		foreach (IndexRange range in _indexSets.Values)
		{
			range.Buffer.Dispose();
		}
		_indexSets.Clear();
	}

	private readonly record struct IndexRange(ID3D12Resource Buffer, uint Count);
}

/// <summary>
/// One ocean patch: centre, size, level and which of its four edges have no same-size neighbour. The
/// per-call block the engine writes for each of its 161 draws carries exactly this plus the eye, so this
/// record is what the integrator's constants callback needs (<c>cbOceanFFTPerCall</c>:
/// <c>constants_water.fxh:44-51</c>).
/// </summary>
internal readonly record struct OceanPatch(float CentreX, float CentreZ, float Size, int Level, int DropMask)
{
	/// <summary>The grid's scale for this patch: <c>Size / 64</c>, i.e. the captured 0.125..2 range.</summary>
	public float Scale => Size / OceanPatchMesh.BasePatchSize;

	public float MinX => CentreX - Size * 0.5f;

	public float MaxX => CentreX + Size * 0.5f;

	public float MinZ => CentreZ - Size * 0.5f;

	public float MaxZ => CentreZ + Size * 0.5f;

	public Vector2 Centre => new(CentreX, CentreZ);

	/// <summary>
	/// <c>cMtxOceanLocal</c>: the shared grid scaled by <see cref="Scale"/> with <c>y</c> collapsed to 0,
	/// which is the engine's per-call x/z scale <c>patchSize / (settings+0xfc &gt;&gt; level)</c> =
	/// <c>patchSize / 64</c> and its "y 0" (<c>constants_water.fxh:44-51</c>;
	/// <c>Environment/WaterSettings.cs</c> "perlin base" records the same reading).
	/// </summary>
	public Matrix4x4 OceanLocal => Matrix4x4.CreateScale(Scale, 0f, Scale);

	/// <summary>
	/// <c>cMtxOceanWorld</c>: the identity translated by the patch origin
	/// (<c>constants_water.fxh:44-51</c>, <c>Environment/WaterSettings.cs</c> "perlin base"). With the
	/// centred local grid of this file the origin is the patch centre.
	/// </summary>
	public Matrix4x4 OceanWorld => Matrix4x4.CreateTranslation(CentreX, 0f, CentreZ);

	/// <summary>
	/// <c>cMtxOceanLocal</c> · <c>cMtxOceanWorld</c> as one matrix, for a shader that takes one.
	/// Row-vector convention, like the rest of the viewer.
	/// </summary>
	public Matrix4x4 LocalToWorld => OceanLocal * OceanWorld;

	/// <summary>
	/// <c>cUVBase</c> for this patch: <c>patchOrigin / (cDisplacementScale · cOceanPatchLength) ·
	/// cPerlinSize</c> (<c>docs/anno1800/water/ANNO1800-WATER.md (old PORT-PLAN)</c> §1b, <c>0x141d1af47</c>/<c>0x141d1af4f</c>; the captured
	/// value is <c>origin × 0.1625</c> for <c>1/256</c> and <c>4096</c>). The three constants are the
	/// caller's shipped ones, never literals here. The origin used is <see cref="OceanWorld"/>'s
	/// translation, i.e. the patch centre under this file's centring (see the class header: the
	/// corner-vs-centre anchoring is the one open question; <see cref="MinX"/>/<see cref="MinZ"/> give
	/// the other candidate).
	/// </summary>
	public Vector2 UvBase(float cPerlinSize, float cDisplacementScale, float cOceanPatchLength)
	{
		float metresPerUnit = cDisplacementScale * cOceanPatchLength;
		return metresPerUnit > 0f ? new Vector2(CentreX, CentreZ) / metresPerUnit * cPerlinSize : Vector2.Zero;
	}

	/// <summary>
	/// The eye in this patch's local frame - the inverse of <see cref="LocalToWorld"/>, which is the only
	/// reading of <c>cLocalEye</c> consistent with the name (INFERRED; unused by this file).
	/// </summary>
	public Vector2 LocalEye(Vector3 eye) => new((eye.X - CentreX) / Scale, (eye.Z - CentreZ) / Scale);
}




