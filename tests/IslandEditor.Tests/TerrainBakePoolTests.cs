using System.Numerics;
using IslandEditor.Viewer;
using IslandEditor.Viewer.Passes;

namespace IslandEditor.Tests;

/// <summary>
/// The terrain bake slice pool: which node owns which array slice, the per-frame budget, LRU eviction
/// (RecycleTerrainBakeSlice 0x141ddfdd0 / EvictTerrainBakeNode 0x141eb9dc0) and the indirection packing
/// the terrain shader reads (slot+1 in bits 0-11, log2(cells) in bits 12-15).
/// </summary>
public class TerrainBakePoolTests
{
	private static TerrainNodeSelection.Node Node(float x, float z, float size = 4f, int level = 2) => new(level, x, z, size, 0f);

	[Fact]
	public void New_nodes_take_free_slices_in_order()
	{
		var pool = new TerrainBakePool(slices: 3, cellsX: 4, cellsZ: 4, cellSize: 4f);
		var baked = pool.Assign([Node(0, 0), Node(4, 0)], Vector3.Zero, budget: 10);
		Assert.Equal([0, 1], baked.Select(b => b.Slot));
	}

	[Fact]
	public void The_per_frame_budget_limits_new_bakes()
	{
		var pool = new TerrainBakePool(slices: 8, cellsX: 4, cellsZ: 4, cellSize: 4f);
		var baked = pool.Assign([Node(0, 0), Node(4, 0), Node(8, 0)], Vector3.Zero, budget: 2);
		Assert.Equal(2, baked.Count);
	}

	[Fact]
	public void Nodes_nearest_the_camera_are_baked_first()
	{
		var pool = new TerrainBakePool(slices: 8, cellsX: 8, cellsZ: 1, cellSize: 4f);
		var baked = pool.Assign([Node(0, 0), Node(24, 0)], new Vector3(26f, 50f, 2f), budget: 1);
		Assert.Equal(24f, baked.Single().Node.X);
	}

	[Fact]
	public void An_already_baked_node_is_not_baked_again()
	{
		var pool = new TerrainBakePool(slices: 4, cellsX: 4, cellsZ: 4, cellSize: 4f);
		pool.Assign([Node(0, 0)], Vector3.Zero, budget: 10);
		Assert.Empty(pool.Assign([Node(0, 0)], Vector3.Zero, budget: 10));
	}

	[Fact]
	public void A_full_pool_evicts_the_least_recently_used_node()
	{
		var pool = new TerrainBakePool(slices: 2, cellsX: 4, cellsZ: 4, cellSize: 4f);
		pool.Assign([Node(0, 0)], Vector3.Zero, budget: 10);   // frame 1: slot 0
		pool.Assign([Node(4, 0)], Vector3.Zero, budget: 10);   // frame 2: slot 1
		var baked = pool.Assign([Node(8, 0)], Vector3.Zero, budget: 10); // frame 3: evicts frame-1 node
		Assert.Equal(0, baked.Single().Slot);
		Assert.False(pool.IsBaked(Node(0, 0)));
	}

	[Fact]
	public void Slices_selected_this_frame_are_never_evicted()
	{
		var pool = new TerrainBakePool(slices: 1, cellsX: 4, cellsZ: 4, cellSize: 4f);
		var baked = pool.Assign([Node(0, 0), Node(4, 0)], Vector3.Zero, budget: 10);
		Assert.Single(baked);
		Assert.True(pool.IsBaked(Node(0, 0)));
	}

	[Fact]
	public void Indirection_packs_slot_plus_one_and_the_cell_shift()
	{
		var pool = new TerrainBakePool(slices: 4, cellsX: 4, cellsZ: 4, cellSize: 4f);
		TerrainNodeSelection.Node big = Node(0, 0, size: 8f, level: 3); // 2x2 cells, shift 1
		pool.Assign([big], Vector3.Zero, budget: 10);
		ushort[] grid = pool.BuildIndirection([big]);
		ushort expected = (ushort)((0 + 1) | (1 << 12));
		Assert.Equal([expected, expected, 0, 0, expected, expected, 0, 0], grid.Take(8));
	}

	[Fact]
	public void Unbaked_cells_stay_zero_for_the_per_pixel_fallback()
	{
		var pool = new TerrainBakePool(slices: 4, cellsX: 4, cellsZ: 4, cellSize: 4f);
		Assert.All(pool.BuildIndirection([Node(0, 0)]), cell => Assert.Equal(0, cell));
	}
}
