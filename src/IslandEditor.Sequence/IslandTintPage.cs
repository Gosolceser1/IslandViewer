using IslandEditor.Core.Terrain;

namespace IslandEditor.Sequence;

/// <summary>
/// One tint-map page as it sits in the index. The page is a <c>.dds</c> whose width and height must
/// equal <c>Terrain/TintPageSize</c> (B10); the bytes are not decoded here, so the DDS header and its
/// mip chain stay with the texture reader.
/// </summary>
public sealed record IslandTintPage(TerrainPageKey Key, string Path, long Size, long Offset, int Archive);
