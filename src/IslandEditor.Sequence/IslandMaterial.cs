namespace IslandEditor.Sequence;

/// <summary>
/// One material of the resolved material set (B4). <c>TerrainFile</c> is the <c>FileName</c> slot
/// (the terrain material document); <c>ObjectFile</c> is the <c>ObjectFileName</c> slot (the
/// vegetation/object material document). Either may be absent; a material that sets only one is not
/// a miss.
/// </summary>
public sealed record IslandMaterial(
	int Id,
	string? TerrainFile,
	string? ObjectFile,
	IReadOnlyList<IslandTextureMipChain> Textures,
	string? GroundType = null);
