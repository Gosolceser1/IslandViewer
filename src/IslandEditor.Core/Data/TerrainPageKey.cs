namespace IslandEditor.Core.Terrain;

public readonly record struct TerrainPageKey(int Lod, int X, int Y)
{
	public override string ToString()
	{
		return $"LOD{Lod}:{X}x{Y}";
	}
}
