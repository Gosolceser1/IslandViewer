namespace IslandEditor.Core.Games;

public enum FileDbSchemaSet
{
	Anno1800Island,

	/// <summary>
	/// Anno 117's island schema, shipped as the six embedded
	/// <c>IslandEditor.Formats.FileDb.Schemas.Anno117Island.*.xml</c> resources: <c>GameData</c>,
	/// <c>Rd3d</c>, <c>HeightPage</c>, <c>MeshPage</c>, <c>IslandInfo</c> and <c>MapTemplate</c>.
	///
	/// <para>
	/// 117's element vocabulary is 1800's for the managers both games carry, but its documents differ:
	/// it has no <c>SlushMap</c>/<c>TintsMap</c>/<c>SpawnAreaPoints</c>, it carries 117-only managers
	/// (<c>ObjectSpawnManager</c>, <c>WeatherManager</c>, <c>SeasonManager</c>, …) and a third object
	/// container (<c>EditorOnlyObject</c>), and it nests tags 1800 declares as leaves
	/// (<c>Mesh/SequenceData/CurrentSequenceID/SequenceID</c>). Each 117 field is measured over the
	/// whole population, never inherited: see <c>docs/anno117/islands/ANNO117-SCHEMA-SET.md</c>.
	/// </para>
	/// </summary>
	Anno117Island
}
