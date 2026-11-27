using System;
using System.Collections.Generic;
using System.Linq;
using IslandEditor.Core.Common;

namespace IslandEditor.Core.Terrain;

public sealed class TerrainHeightEditState
{
	public int MapWidth { get; set; }

	public int MapHeight { get; set; }

	public int Rd3dGridWidth { get; set; }

	public int Rd3dGridHeight { get; set; }

	// Shipped field: the document declares its height encoding. Unknown is NOT FOUND, not a guess
	// between GameDataRawUInt16 and MeshOrNormalRawUInt16 (docs/anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md §3.4).
	public TerrainHeightSampleEncoding SampleEncoding { get; set; } = TerrainHeightSampleEncoding.Unknown;

	public Dictionary<int, TerrainDirtySample> DirtyGameDataSamples { get; set; } = new Dictionary<int, TerrainDirtySample>();

	public Dictionary<TerrainPageKey, int> MeshVerticesTouched { get; set; } = new Dictionary<TerrainPageKey, int>();

	public HashSet<TerrainPageKey> NormalMapPagesTouched { get; set; } = new HashSet<TerrainPageKey>();

	public HashSet<TerrainPageKey> TintMapPagesTouched { get; set; } = new HashSet<TerrainPageKey>();

	public RectI? DirtySampleBounds { get; set; }

	public int TotalBrushOperations { get; set; }

	public float LastHeightVerificationThreshold { get; set; } = 0f;

	public List<string> RecentOperations { get; set; } = new List<string>();

	public bool HasEdits => DirtyGameDataSamples.Count > 0 || MeshVerticesTouched.Count > 0 || NormalMapPagesTouched.Count > 0 || TintMapPagesTouched.Count > 0;

	public bool HasGeometryEdits => DirtyGameDataSamples.Count > 0 || MeshVerticesTouched.Count > 0 || DirtySampleBounds.HasValue;

	public void Reset(int mapWidth, int mapHeight, int rd3dGridWidth, int rd3dGridHeight, TerrainHeightSampleEncoding sampleEncoding)
	{
		MapWidth = Math.Max(0, mapWidth);
		MapHeight = Math.Max(0, mapHeight);
		Rd3dGridWidth = Math.Max(0, rd3dGridWidth);
		Rd3dGridHeight = Math.Max(0, rd3dGridHeight);
		SampleEncoding = sampleEncoding;
		DirtyGameDataSamples.Clear();
		MeshVerticesTouched.Clear();
		NormalMapPagesTouched.Clear();
		TintMapPagesTouched.Clear();
		DirtySampleBounds = null;
		TotalBrushOperations = 0;
		LastHeightVerificationThreshold = 0f;
		RecentOperations.Clear();
	}

	public void MarkGameDataSample(int x, int z, float beforeRaw, float afterRaw, TerrainHeightSampleEncoding sampleEncoding)
	{
		if (MapWidth > 0 && MapHeight > 0 && x >= 0 && z >= 0 && x < MapWidth && z < MapHeight && float.IsFinite(beforeRaw) && float.IsFinite(afterRaw) && !(Math.Abs(afterRaw - beforeRaw) <= 0.0001f))
		{
			if (sampleEncoding == TerrainHeightSampleEncoding.Unknown)
			{
				sampleEncoding = SampleEncoding;
			}
			int key = z * MapWidth + x;
			if (DirtyGameDataSamples.TryGetValue(key, out TerrainDirtySample value))
			{
				value.AfterRaw = afterRaw;
				value.AfterWorldHeight = TerrainHeightEncoding.SampleToWorldHeight(afterRaw, sampleEncoding);
			}
			else
			{
				DirtyGameDataSamples[key] = new TerrainDirtySample
				{
					X = x,
					Z = z,
					BeforeRaw = beforeRaw,
					AfterRaw = afterRaw,
					BeforeWorldHeight = TerrainHeightEncoding.SampleToWorldHeight(beforeRaw, sampleEncoding),
					AfterWorldHeight = TerrainHeightEncoding.SampleToWorldHeight(afterRaw, sampleEncoding)
				};
			}
			DirtySampleBounds = ((!DirtySampleBounds.HasValue) ? new RectI(x, z, x, z) : new RectI(Math.Min(DirtySampleBounds.Value.Left, x), Math.Min(DirtySampleBounds.Value.Top, z), Math.Max(DirtySampleBounds.Value.Right, x), Math.Max(DirtySampleBounds.Value.Bottom, z)));
		}
	}

	public void MarkMeshPageTouched(TerrainPageKey key, int changedVertices = 1)
	{
		changedVertices = Math.Max(1, changedVertices);
		MeshVerticesTouched[key] = (MeshVerticesTouched.TryGetValue(key, out var value) ? (value + changedVertices) : changedVertices);
	}

	public void MarkNormalMapTouched(TerrainPageKey key)
	{
		NormalMapPagesTouched.Add(key);
	}

	public void MarkTintMapTouched(TerrainPageKey key)
	{
		TintMapPagesTouched.Add(key);
	}

	public void MarkOperation(string label)
	{
		TotalBrushOperations++;
		if (!string.IsNullOrWhiteSpace(label))
		{
			RecentOperations.Add($"{DateTime.Now:yyyy-MM-dd HH:mm:ss} - {label}");
			while (RecentOperations.Count > 24)
			{
				RecentOperations.RemoveAt(0);
			}
		}
	}

	public IReadOnlyList<TerrainDirtySample> GetDirtySamplesOrdered()
	{
		return (from s in DirtyGameDataSamples.Values
			orderby s.Z, s.X
			select s).ToList();
	}

	public bool TryGetAfterHeightMaximum(out TerrainDirtySample? sample)
	{
		sample = null;
		foreach (TerrainDirtySample value in DirtyGameDataSamples.Values)
		{
			if (sample == null || value.AfterWorldHeight > sample.AfterWorldHeight)
			{
				sample = value;
			}
		}
		return sample != null;
	}

	public int CountSamplesAboveThreshold(float thresholdWorldHeight)
	{
		return DirtyGameDataSamples.Values.Count((TerrainDirtySample s) => s.AfterWorldHeight > thresholdWorldHeight);
	}
}
