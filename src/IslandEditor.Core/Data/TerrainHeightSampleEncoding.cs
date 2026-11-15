namespace IslandEditor.Core.Terrain;

public enum TerrainHeightSampleEncoding
{
	Unknown,
	GameDataRawUInt16,
	MeshOrNormalRawUInt16,
	WorldUnits,
	LegacyFineHeight
}
