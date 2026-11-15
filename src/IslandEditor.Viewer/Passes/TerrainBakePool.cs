using System.Numerics;

namespace IslandEditor.Viewer.Passes;

/// <summary>
/// Which terrain node owns which slice of the bake arrays — the engine's slice pool with
/// <c>RecycleTerrainBakeSlice 0x141ddfdd0</c> / <c>EvictTerrainBakeNode 0x141eb9dc0</c>: a slice is taken
/// when a selected node is baked and returned, least recently used first, when the pool is empty.
/// Pure bookkeeping, no GPU: the caller bakes what <see cref="Assign"/> returns and uploads
/// <see cref="BuildIndirection"/>.
/// </summary>
internal sealed class TerrainBakePool
{
	/// <summary>The indirection stores slot+1 in the low 12 bits and log2(node cells) in the high 4.</summary>
	private const int CellShiftBit = 12;

	private readonly Stack<int> _free = new();
	private readonly Dictionary<(int Level, float X, float Z), (int Slot, long Used)> _slots = new();
	private readonly ushort[] _indirection;
	private long _frame;

	public TerrainBakePool(int slices, int cellsX, int cellsZ, float cellSize)
	{
		Slices = slices;
		CellsX = cellsX;
		CellsZ = cellsZ;
		CellSize = cellSize;
		_indirection = new ushort[cellsX * cellsZ];
		for (int i = slices - 1; i >= 0; i--)
		{
			_free.Push(i);
		}
	}

	public int Slices { get; }

	public int CellsX { get; }

	public int CellsZ { get; }

	/// <summary>World size of one indirection cell: the finest node span.</summary>
	public float CellSize { get; }

	/// <summary>Slices currently owned by a node.</summary>
	public int InUse => _slots.Count;

	public bool IsBaked(TerrainNodeSelection.Node node) => _slots.ContainsKey(Key(node));

	/// <summary>The slice a node owns, when it has one.</summary>
	public bool TryGetSlot(TerrainNodeSelection.Node node, out int slot)
	{
		bool found = _slots.TryGetValue(Key(node), out var entry);
		slot = found ? entry.Slot : -1;
		return found;
	}

	/// <summary>
	/// Starts a frame: marks the selected nodes that already own a slice as used, then gives slices to
	/// the others, nearest to <paramref name="camera"/> first (INFERRED order; the engine's queue order is
	/// not recovered), at most <paramref name="budget"/> of them. Returns the nodes to bake now.
	/// </summary>
	public List<(TerrainNodeSelection.Node Node, int Slot)> Assign(IReadOnlyList<TerrainNodeSelection.Node> nodes, Vector3 camera, int budget)
	{
		_frame++;
		List<TerrainNodeSelection.Node> pending = MarkUsed(nodes);
		pending.Sort((a, b) => DistanceToCamera(a, camera).CompareTo(DistanceToCamera(b, camera)));
		var toBake = new List<(TerrainNodeSelection.Node, int)>();
		foreach (TerrainNodeSelection.Node node in pending)
		{
			if (toBake.Count >= budget || !TryTakeSlot(out int slot))
			{
				break;
			}
			_slots[Key(node)] = (slot, _frame);
			toBake.Add((node, slot));
		}
		return toBake;
	}

	/// <summary>
	/// The indirection grid for <paramref name="nodes"/>: every selected node with a slice covers its
	/// cells; everything else is 0, so the surface falls back to the per-pixel composite there.
	/// </summary>
	public ushort[] BuildIndirection(IReadOnlyList<TerrainNodeSelection.Node> nodes)
	{
		Array.Clear(_indirection);
		foreach (TerrainNodeSelection.Node node in nodes)
		{
			if (_slots.TryGetValue(Key(node), out var entry))
			{
				FillCells(node, entry.Slot);
			}
		}
		return _indirection;
	}

	private List<TerrainNodeSelection.Node> MarkUsed(IReadOnlyList<TerrainNodeSelection.Node> nodes)
	{
		var pending = new List<TerrainNodeSelection.Node>();
		foreach (TerrainNodeSelection.Node node in nodes)
		{
			if (_slots.TryGetValue(Key(node), out var entry))
			{
				_slots[Key(node)] = (entry.Slot, _frame);
			}
			else
			{
				pending.Add(node);
			}
		}
		return pending;
	}

	/// <summary>A free slice, or the least recently used one not selected this frame.</summary>
	private bool TryTakeSlot(out int slot)
	{
		if (_free.Count > 0)
		{
			slot = _free.Pop();
			return true;
		}
		var victim = _slots.Where(p => p.Value.Used < _frame).OrderBy(p => p.Value.Used).FirstOrDefault();
		if (victim.Value.Used >= _frame || !_slots.Remove(victim.Key))
		{
			slot = -1;
			return false; // every slice is in use by this frame's selection
		}
		slot = victim.Value.Slot;
		return true;
	}

	private void FillCells(TerrainNodeSelection.Node node, int slot)
	{
		int cells = Math.Max(1, (int)MathF.Round(node.Size / CellSize));
		int shift = BitOperations.Log2((uint)cells);
		ushort packed = (ushort)((slot + 1) | (shift << CellShiftBit));
		int x0 = (int)(node.X / CellSize);
		int z0 = (int)(node.Z / CellSize);
		for (int z = z0; z < Math.Min(CellsZ, z0 + cells); z++)
		{
			for (int x = x0; x < Math.Min(CellsX, x0 + cells); x++)
			{
				_indirection[z * CellsX + x] = packed;
			}
		}
	}

	private static float DistanceToCamera(TerrainNodeSelection.Node node, Vector3 camera) =>
		Vector2.DistanceSquared(new(node.X + node.Size / 2, node.Z + node.Size / 2), new(camera.X, camera.Z));

	private static (int Level, float X, float Z) Key(TerrainNodeSelection.Node node) => (node.Level, node.X, node.Z);
}
