using System.Numerics;

namespace IslandEditor.Viewer.Clusters;

/// <summary>
/// The engine's distance-cluster octree, as built by <c>FUN_141d11110(tree, node, pos, L)</c> and
/// <c>FUN_141d10860(tree, obj, list, pos, …)</c> (ENGINE-1800.md "Octree insert").
///
/// <para>
/// A level-<c>l</c> cell is <c>2^l * tree+0x48</c> metres, i.e. 16 m at level 0, and every insert
/// goes in at <b>level 0</b> (<c>FUN_141d10860</c> passes <c>L = 0</c>), so the nodes that carry
/// objects are the 16 m leaves. The engine's tree also keeps the ancestors, created on the way down
/// with path compression, because its walk (<c>FUN_141d12750</c>) descends them and a coarse node's
/// cluster covers its whole subtree. Which of those levels the walk actually builds a cluster for is
/// not recovered, so this port builds one cluster per <b>leaf</b> (a node that carries objects) and
/// says so: that is the granularity the inserts define, and it keeps every cluster's box equal to the
/// union of the props it contains.
/// </para>
///
/// <para>
/// Object lists: the gather (<c>FUN_141cd3010</c>) reads <c>[node+0x78][0]</c> and
/// <c>[node+0x78][1]</c> only, so only those two lists cluster; lists 2..4 sit in the octree for
/// culling and never cluster. The identities of the five inserters are unlabelled in the source
/// analysis, so this build files every island prop into list 0 and prints that.
/// </para>
/// </summary>
internal sealed class ClusterOctree
{
	internal sealed class Node
	{
		public required int Level { get; init; }
		public required int Cx { get; init; }
		public required int Cy { get; init; }
		public required int Cz { get; init; }

		/// <summary>Index into <see cref="ClusterOctree.Nodes"/>, so an instance can name its node.</summary>
		public int Index { get; set; }

		/// <summary>List 0 (<c>[node+0x78][0]</c>): the scene objects.</summary>
		public List<int> Objects0 { get; } = [];

		/// <summary>List 1 (<c>[node+0x78][1]</c>): the terrain-side instances.</summary>
		public List<int> Objects1 { get; } = [];

		/// <summary>The merged world box (<c>node+0x58</c> min, <c>node+0x64</c> max).</summary>
		public Vector3 BoxMin { get; set; }

		public Vector3 BoxMax { get; set; }

		public bool HasBox { get; set; }

		/// <summary>The once-per-node build latch, <c>node+0x70 &amp; 4</c>.</summary>
		public bool BuildRequested { get; set; }

		/// <summary>The resident cluster at <c>node+0x90</c>, or null.</summary>
		public ClusterMesh? Cluster { get; set; }

		public Vector3 Centre => (BoxMin + BoxMax) * 0.5f;

		public int ObjectCount => Objects0.Count + Objects1.Count;
	}

	private readonly Dictionary<(int X, int Y, int Z), Node> _leaves = [];
	private readonly List<Node> _all = [];

	public int NodeCount => _all.Count;

	public IReadOnlyList<Node> Nodes => _all;

	/// <summary>
	/// <c>FUN_141d10860</c>: rejects a position outside <c>±tree+0x4c</c> (4096 m), then inserts at
	/// level 0 into node list <paramref name="list"/>. Returns the leaf, or null when the position is
	/// out of range (the engine's wrapper drops it the same way).
	/// </summary>
	public Node? Insert(Vector3 position, int list, int objectIndex)
	{
		if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(position.Z))
		{
			return null;
		}
		if (MathF.Abs(position.X) > ClusterSettings.ExtentMetres
			|| MathF.Abs(position.Y) > ClusterSettings.ExtentMetres
			|| MathF.Abs(position.Z) > ClusterSettings.ExtentMetres)
		{
			return null;
		}
		int cx = (int)MathF.Floor(position.X / ClusterSettings.CellSizeMetres);
		int cy = (int)MathF.Floor(position.Y / ClusterSettings.CellSizeMetres);
		int cz = (int)MathF.Floor(position.Z / ClusterSettings.CellSizeMetres);
		if (!_leaves.TryGetValue((cx, cy, cz), out Node? node))
		{
			node = new Node { Level = 0, Cx = cx, Cy = cy, Cz = cz, Index = _all.Count };
			_leaves[(cx, cy, cz)] = node;
			_all.Add(node);
		}
		if (list == 1)
		{
			node.Objects1.Add(objectIndex);
		}
		else
		{
			node.Objects0.Add(objectIndex);
		}
		return node;
	}

	/// <summary>
	/// The merged world box of every node: <c>func_0x141d12120(node+0x58, node+0x64)</c> merges the
	/// inserted positions, and the engine's parent box is the union over the subtree.
	/// </summary>
	public void MergeBoxes(Vector3[] positions)
	{
		foreach (Node node in _all)
		{
			node.HasBox = false;
			foreach (int index in node.Objects0)
			{
				Grow(node, positions[index]);
			}
			foreach (int index in node.Objects1)
			{
				Grow(node, positions[index]);
			}
		}
	}

	private static void Grow(Node node, Vector3 point)
	{
		if (!node.HasBox)
		{
			node.BoxMin = point;
			node.BoxMax = point;
			node.HasBox = true;
			return;
		}
		node.BoxMin = Vector3.Min(node.BoxMin, point);
		node.BoxMax = Vector3.Max(node.BoxMax, point);
	}
}
