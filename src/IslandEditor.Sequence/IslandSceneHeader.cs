namespace IslandEditor.Sequence;

/// <summary>
/// The typed <c>rd3d.data</c> terrain header (B1). Every member is nullable: <c>null</c> means the
/// shipped document does not carry that field (NOT FOUND), never a substituted default. The field
/// names and offsets are the ones the shipped schema declares, not editor guesses.
/// </summary>
public sealed record IslandSceneHeader(
	int? GridWidth,
	int? GridHeight,
	int? MaterialMapWidth,
	int? MaterialMapHeight,
	int? MaterialIDBlockSize,
	int? TintMapWidth,
	int? TintMapHeight,
	int? TintPageSize,
	int? NodeSize,
	int? PageSize,
	int? MinMeshLevel,
	int? NodesPerMeshCluster,
	float? UnitScale,
	bool? UsingSplitImageHeightMaps,
	int? HeightPageBorderTexels,
	string? MaterialSetFileName);
