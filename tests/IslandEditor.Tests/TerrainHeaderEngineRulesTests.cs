using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>Engine constants the terrain header applies (docs/anno1800/readers/READER-CODE-DEFAULTS.md sections 1 and 3.1).</summary>
public class TerrainHeaderEngineRulesTests
{
	[Fact]
	public void Engine_constants_match_the_instructions()
	{
		Assert.Equal(2, TerrainHeader.RequiredVersion);
		Assert.Equal(unchecked((short)0xfc19), TerrainHeader.NoBoundsMarker);
	}

	[Fact]
	public void Only_the_marker_counts_as_no_bounds()
	{
		Assert.Equal(0, TerrainHeader.CountNoBoundsMarkers([-998, 0, 999, short.MinValue]));
		Assert.Equal(2, TerrainHeader.CountNoBoundsMarkers([-999, 5, -999]));
	}
}
