using System;
using System.Collections.Generic;
using IslandEditor.Core.Common;
using IslandEditor.Core.Terrain;

namespace IslandEditor.Core.Models;

public sealed class GameDataDefinition
{
	public CoarseHeightMap TerrainHeightMap { get; set; } = new CoarseHeightMap();

	public RectI PlayableArea { get; set; }

	public List<AreaDefinition> Areas { get; set; } = new List<AreaDefinition>();

	public List<AreaLinkDefinition> AreaLinks { get; set; } = new List<AreaLinkDefinition>();

	public List<SpawnAreaPointDefinition> SpawnAreaPoints { get; set; } = new List<SpawnAreaPointDefinition>();

	public Dictionary<string, string> RawManagers { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	public Dictionary<string, GameplayBlockInfo> GameplayBlocks { get; set; } = new Dictionary<string, GameplayBlockInfo>(StringComparer.OrdinalIgnoreCase);
}
