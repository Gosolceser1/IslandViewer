using IslandEditor.Core.Common;

namespace IslandEditor.Core.Terrain;

public readonly record struct TerrainVertexAttributes(Float2 TexCoord, Float3 Normal, Float3 Tangent, bool IsSkirtVertex, int RawTexCoordU, int RawTexCoordV);
