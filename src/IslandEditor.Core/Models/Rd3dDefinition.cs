using System.Collections.Generic;
using IslandEditor.Core.Terrain;

namespace IslandEditor.Core.Models;

public sealed class Rd3dDefinition
{
	public int GridWidth { get; set; }

	public int GridHeight { get; set; }

	public int MaterialMapWidth { get; set; }

	public int MaterialMapHeight { get; set; }

	// Shipped field (rd3d Terrain/MaterialIDBlockSize). 0 means NOT FOUND: the engine's own default
	// is 4 (docs/anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md:154) and the measured islands carry 2
	// (docs/anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md:31), so neither may be typed in as a fallback. The reader sets
	// this from the document; a missing value stays 0 and the material map reports no block size.
	public int MaterialIDBlockSize { get; set; }

	public TerrainMaterialMap MaterialMap { get; set; } = new TerrainMaterialMap();

	public int TintMapWidth { get; set; }

	public int TintMapHeight { get; set; }

	public int NodeSize { get; set; }

	public float UnitScale { get; set; }

	public int PageSize { get; set; }

	public int TintPageSize { get; set; }

	public int MinMeshLevel { get; set; }

	public int NodesPerMeshCluster { get; set; }

	public bool UsingSplitImageHeightMaps { get; set; }

	public int HeightPageBorderTexels { get; set; }

	public string? MaterialSetFileName { get; set; }

	public PropGridDefinition PropGrid { get; set; } = new PropGridDefinition();

	public List<string> RawLevels { get; set; } = new List<string>();

	public string? LevelsRawText { get; set; }

	public Dictionary<string, string> RawUnknownBlocks { get; set; } = new Dictionary<string, string>();
}
