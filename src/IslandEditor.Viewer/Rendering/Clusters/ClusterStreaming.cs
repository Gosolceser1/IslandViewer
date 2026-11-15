using System.Numerics;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer.Clusters;

/// <summary>
/// The per-node cluster decision of <c>FUN_141d136d0</c> and the cache budget of
/// <c>FUN_141d12360</c> / <c>FUN_141e71c50</c>.
///
/// <para>
/// <b>Decision.</b> A node joins the cluster list when its box-centre distance is
/// <c>start^2 &lt;= d^2 &lt;= view^2 * scale</c> and its build latch is clear. The cluster fades in
/// over <c>[start, start + r)</c> and out over <c>[0.8 * view, view)</c>; the instances of the node
/// fade out over <c>[start + r, start + 2r)</c>. <c>r = 2^level * 16 * 0.7 * sqrt(2)</c>.
/// </para>
///
/// <para>
/// <b>Budget.</b> Builds run only while <c>resident + 2 MiB &lt; DClusterCacheSizeFactor * 50 MiB</c>,
/// at most 20 per walk, nearest first (<c>FUN_141d14290</c>'s ascending sort). Eviction is
/// first-in-first-out: a completed cluster is linked at the head and the tail is evicted while the
/// resident bytes exceed the budget, clearing the node's latch so it can be requested again
/// (<c>FUN_141e71c50</c>; no re-link on use was seen, so it is FIFO, not LRU).
/// </para>
/// </summary>
internal sealed class ClusterStreaming
{
	/// <summary>A resident cluster and the node it belongs to.</summary>
	internal sealed class Resident
	{
		public required ClusterOctree.Node Node { get; init; }
		public required ClusterMesh Mesh { get; init; }
		public required long Sequence { get; init; }
	}

	private readonly ClusterSettings _settings;
	private readonly ClusterOctree _octree;
	private readonly int[] _nodeOfInstance;
	private readonly List<Resident> _resident = [];
	private readonly List<(float DistanceSquared, ClusterOctree.Node Node)> _candidates = [];
	private long _sequence;
	private long _residentBytes;

	public ClusterStreaming(ClusterSettings settings, ClusterOctree octree, int[] nodeOfInstance)
	{
		_settings = settings;
		_octree = octree;
		_nodeOfInstance = nodeOfInstance;
	}

	public ClusterSettings Settings => _settings;

	/// <summary>The resident list, newest first (the engine's <c>+0x1c0</c> list).</summary>
	public IReadOnlyList<Resident> ResidentClusters => _resident;

	public long ResidentBytes => _residentBytes;

	public int Built { get; private set; }

	public int Evicted { get; private set; }

	public int Walks { get; private set; }

	public int InstanceCount { get; private set; }

	public int ClusteredInstanceCount { get; private set; }

	public int IndividualInstanceCount { get; private set; }

	public int RejectedVertexLimit { get; private set; }

	/// <summary>The node a prop instance was filed into, or null.</summary>
	public ClusterOctree.Node? NodeOf(int instanceIndex) =>
		instanceIndex >= 0 && instanceIndex < _nodeOfInstance.Length && _nodeOfInstance[instanceIndex] >= 0
			? _octree.Nodes[_nodeOfInstance[instanceIndex]]
			: null;

	/// <summary>
	/// One walk: decide every node, then build up to <see cref="ClusterSettings.BuildsPerWalk"/>
	/// clusters nearest first while the budget allows. Returns the number of builds started.
	/// </summary>
	public int Walk(
		Vector3 camera,
		IReadOnlyList<IslandPropInstance> instances,
		Func<int, ClusterSource?> sourceOf,
		float distanceScale,
		Action<Resident>? onBuilt = null)
	{
		Walks++;
		_candidates.Clear();
		foreach (ClusterOctree.Node node in _octree.Nodes)
		{
			if (!node.HasBox || node.ObjectCount == 0 || node.Cluster != null)
			{
				continue;
			}
			float d2 = DistanceSquared(camera, node.Centre) * distanceScale;
			if (d2 < _settings.StartSquared || d2 > _settings.ViewSquared * distanceScale)
			{
				continue;
			}
			// The build latch (node+0x70 & 4) is set once the build is requested; cleared on eviction.
			if (node.BuildRequested)
			{
				continue;
			}
			_candidates.Add((d2, node));
		}
		// FUN_141d14290: ascending squared distance, nearest first.
		_candidates.Sort(static (a, b) => a.DistanceSquared.CompareTo(b.DistanceSquared));
		int builds = 0;
		foreach ((float d2, ClusterOctree.Node node) in _candidates)
		{
			if (builds >= ClusterSettings.BuildsPerWalk)
			{
				break;
			}
			// FUN_141d12360: resident + 2 MiB < factor * 50 MiB.
			if (_residentBytes + ClusterSettings.BuildHeadroomBytes >= _settings.BudgetBytes)
			{
				break;
			}
			node.BuildRequested = true;
			List<IslandPropInstance> members = [];
			foreach (int index in node.Objects0)
			{
				members.Add(instances[index]);
			}
			foreach (int index in node.Objects1)
			{
				members.Add(instances[index]);
			}
			ClusterMesh? mesh = ClusterBuilder.Build(members, sourceOf, out ClusterBuildReport report);
			RejectedVertexLimit += report.RejectedVertexLimit;
			if (mesh == null)
			{
				// Nothing gathered: the job state becomes 2 and goes back to the pool. The latch
				// stays set, as the engine's FUN_141d10230 sets it on every exit.
				continue;
			}
			node.Cluster = mesh;
			Resident entry = new() { Node = node, Mesh = mesh, Sequence = ++_sequence };
			// New clusters are linked at the head, so the oldest is at the tail.
			_resident.Insert(0, entry);
			_residentBytes += mesh.ResidentBytes;
			Built++;
			builds++;
			onBuilt?.Invoke(entry);
		}
		Evict();
		return builds;
	}

	/// <summary>Runs walks until no node is left to build or <paramref name="maxWalks"/> is reached.</summary>
	public int Prewarm(Vector3 camera, IReadOnlyList<IslandPropInstance> instances, Func<int, ClusterSource?> sourceOf, float distanceScale, int maxWalks, Action<Resident>? onBuilt = null)
	{
		int walks = 0;
		for (int i = 0; i < maxWalks; i++)
		{
			walks++;
			if (Walk(camera, instances, sourceOf, distanceScale, onBuilt) == 0)
			{
				break;
			}
		}
		return walks;
	}

	/// <summary><c>FUN_141e71c50</c>: evict the tail while the resident bytes exceed the budget.</summary>
	private void Evict()
	{
		while (_residentBytes > _settings.BudgetBytes && _resident.Count > 0)
		{
			Resident oldest = _resident[^1];
			_resident.RemoveAt(_resident.Count - 1);
			_residentBytes -= oldest.Mesh.ResidentBytes;
			oldest.Node.Cluster = null;
			// Clears node+0x70 & 4 so the node can be requested again.
			oldest.Node.BuildRequested = false;
			Evicted++;
		}
	}

	/// <summary>
	/// The cluster's alpha at <paramref name="distanceSquared"/>: the fade-in over
	/// <c>[start, start + r)</c> and the far fade-out over <c>[0.8 * view, view)</c>, exactly as
	/// <c>FUN_141d136d0</c> writes it to <c>node+0x90 + 0x21</c>.
	/// </summary>
	public float ClusterAlpha(int level, float distanceSquared, float distanceScale)
	{
		float start = _settings.StartDistance;
		float radius = ClusterSettings.NodeRadius(level);
		float fadeIn = Saturate((distanceSquared - (start * start)) / MathF.Max(1e-6f, (start + radius) * (start + radius) - (start * start)));
		float view = _settings.ViewDistance;
		float scaled = distanceSquared / MathF.Max(1e-6f, distanceScale);
		float fadeOut = 1f - Saturate((scaled - (0.8f * view * view)) / MathF.Max(1e-6f, (view * view) - (0.8f * view * view)));
		return MathF.Min(fadeIn, fadeOut);
	}

	/// <summary>
	/// True when this instance is replaced by its node's resident cluster: the node has a cluster and
	/// the instance is past the cluster's fade-in end (<c>start + r</c>). Inside
	/// <c>ClusterStartDistance</c> this is always false, so the per-instance path is untouched there.
	/// </summary>
	public bool Replaced(int instanceIndex, float distanceSquared, float distanceScale)
	{
		ClusterOctree.Node? node = NodeOf(instanceIndex);
		if (node?.Cluster == null)
		{
			return false;
		}
		float start = _settings.StartDistance;
		float radius = ClusterSettings.NodeRadius(node.Level);
		float scaled = distanceSquared / MathF.Max(1e-6f, distanceScale);
		return scaled >= (start + radius) * (start + radius);
	}

	/// <summary>Counts the frame's split once, for the log.</summary>
	public void CountSplit(IReadOnlyList<IslandPropInstance> instances, Vector3 camera, float distanceScale, Func<int, bool> drawn)
	{
		InstanceCount = instances.Count;
		ClusteredInstanceCount = 0;
		IndividualInstanceCount = 0;
		for (int i = 0; i < instances.Count; i++)
		{
			if (!drawn(i))
			{
				continue;
			}
			float d2 = DistanceSquared(camera, new Vector3(instances[i].Position.X, instances[i].Position.Y, instances[i].Position.Z)) * distanceScale;
			if (Replaced(i, d2, distanceScale))
			{
				ClusteredInstanceCount++;
			}
			else
			{
				IndividualInstanceCount++;
			}
		}
	}

	public static float DistanceSquared(Vector3 a, Vector3 b)
	{
		Vector3 d = a - b;
		return d.X * d.X + d.Y * d.Y + d.Z * d.Z;
	}

	private static float Saturate(float value) => value < 0f ? 0f : value > 1f ? 1f : value;
}
