using System.Collections.Generic;

namespace IslandEditor.Viewer;

/// <summary>
/// Decoded DDS surfaces, keyed by the virtual path they were read from, so one file is decoded once
/// per run. The trace showed 554 decodes of 99 distinct files: 1,178 ms of the 1,816 ms spent
/// decoding was the same surface decoded again (<c>m_default_spec_0.dds</c> 20 times,
/// <c>m_underwater_01_diff_0.dds</c> 4 times, each <c>.ctt</c> normal page ~25 times, once per node
/// the live bake touched).
///
/// <para>
/// Bounded by bytes with least-recently-used eviction, because a decoded surface is always RGBA8:
/// the 2,048-square diffuse maps are 16 MiB each and there are 37 materials. The budget is a viewer
/// memory rule, not a shipped value; it is printed with the hit rate so the effect stays auditable.
/// </para>
/// </summary>
internal static class TextureDecodeCache
{
	/// <summary>Decoded bytes kept before the least recently used surface is dropped.</summary>
	private const long BudgetBytes = 64L << 20;

	/// <summary>
	/// Largest surface worth keeping. The cache earns its memory on the many small maps a material
	/// set shares (<c>m_default_spec_0.dds</c>, the 256-square height/spec maps); a 2,048-square
	/// diffuse map is 16 MiB and decoded once anyway, so it is not retained.
	/// </summary>
	private const long MaxEntryBytes = 4L << 20;

	private static readonly object Gate = new();
	private static readonly Dictionary<string, Entry> Entries = new(StringComparer.Ordinal);
	private static readonly LinkedList<string> Recency = new();
	private static long _bytes;
	private static long _hits;
	private static long _misses;

	private sealed class Entry(DdsImage image, LinkedListNode<string> node)
	{
		public DdsImage Image { get; } = image;
		public LinkedListNode<string> Node { get; } = node;
		public long Bytes => (long)Image.Width * Image.Height * 4L;
	}

	/// <summary>
	/// The surface at <paramref name="key"/>, decoded by <paramref name="load"/> on the first use.
	/// A null result is not cached: a missing or unsupported file is retried, which keeps the
	/// caller's NOT FOUND reporting exactly as before.
	/// </summary>
	public static DdsImage? Get(string key, Func<DdsImage?> load)
	{
		lock (Gate)
		{
			if (Entries.TryGetValue(key, out Entry? hit))
			{
				Recency.Remove(hit.Node);
				Recency.AddFirst(hit.Node);
				_hits++;
				return hit.Image;
			}
			_misses++;
		}
		DdsImage? image = load();
		if (image == null)
		{
			return null;
		}
		lock (Gate)
		{
			if (Entries.TryGetValue(key, out Entry? raced))
			{
				// Another thread decoded the same file while this one held the lock open.
				return raced.Image;
			}
			if ((long)image.Width * image.Height * 4L > MaxEntryBytes)
			{
				return image;
			}
			LinkedListNode<string> node = Recency.AddFirst(key);
			Entry entry = new(image, node);
			Entries[key] = entry;
			_bytes += entry.Bytes;
			while (_bytes > BudgetBytes && Recency.Last is { } last && Recency.Count > 1)
			{
				if (Entries.Remove(last.Value, out Entry? dropped))
				{
					_bytes -= dropped.Bytes;
				}
				Recency.RemoveLast();
			}
			return entry.Image;
		}
	}

	/// <summary>Decodes with the CPU decoder, then the D3D12 one, memoised by path.</summary>
	public static DdsImage? Decode(string path, byte[] bytes, out string error) =>
		Decode(path, bytes, out error, out _);

	/// <summary>As above, also reporting whether the D3D12 decoder produced the surface.</summary>
	public static DdsImage? Decode(string path, byte[] bytes, out string error, out bool usedGpu)
	{
		string failure = "";
		bool gpu = false;
		DdsImage? image = Get(path, () =>
		{
			DdsImage? cpu = DdsTexture.Decode(bytes, out string cpuError);
			if (cpu != null)
			{
				return cpu;
			}
			if (!cpuError.StartsWith("unsupported format", StringComparison.Ordinal))
			{
				failure = cpuError;
				return null;
			}
			gpu = true;
			DdsImage? fromGpu = GpuTextureDecode.Decode(bytes, out string gpuError);
			if (fromGpu == null)
			{
				failure = cpuError + " -> " + gpuError;
			}
			return fromGpu;
		});
		error = image != null ? "" : failure;
		usedGpu = gpu;
		return image;
	}

	/// <summary>One line for the run report: what the cache saved.</summary>
	public static string Report()
	{
		lock (Gate)
		{
			long total = _hits + _misses;
			return $"decode cache {_hits:N0} hit(s) / {total:N0} lookup(s) ({(_hits * 100.0 / Math.Max(1, total)):0.0} %), " +
				$"{Entries.Count:N0} surface(s) resident, {_bytes / 1048576.0:0} MiB of the {BudgetBytes >> 20} MiB budget";
		}
	}
}
