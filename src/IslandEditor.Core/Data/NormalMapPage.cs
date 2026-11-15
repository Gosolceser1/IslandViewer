using System;
using System.Collections.Generic;
using IslandEditor.Core.Models;

namespace IslandEditor.Core.Terrain;

public sealed class NormalMapPage
{
	public TerrainPageKey Key { get; set; }

	public int DownsampledWidth { get; set; }

	public int DownsampledHeight { get; set; }

	[field: SnapshotByReference]
	public byte[] DownsampledData { get; set; } = Array.Empty<byte>();

	[field: SnapshotByReference]
	public int[] DownsampledSamples { get; set; } = Array.Empty<int>();

	public TerrainHeightSampleEncoding DownsampledEncoding { get; set; } = TerrainHeightSampleEncoding.MeshOrNormalRawUInt16;

	public List<QuantizedDeltaLevel> DeltaLevels { get; set; } = new List<QuantizedDeltaLevel>();

	public string OriginalRelativePath { get; set; } = string.Empty;

	public Dictionary<string, string> RawUnknownFields { get; set; } = new Dictionary<string, string>();
}
