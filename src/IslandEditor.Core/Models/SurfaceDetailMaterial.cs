using IslandEditor.Core.Terrain;

namespace IslandEditor.Core.Models;

public sealed class SurfaceDetailMaterial
{
	public string SourcePath { get; set; } = "";

	public string CustomPath { get; set; } = "";

	public RockSurfaceOptions Options { get; set; } = new RockSurfaceOptions();
}
