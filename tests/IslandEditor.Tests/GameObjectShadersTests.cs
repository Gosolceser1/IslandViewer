using IslandEditor.Core.Games;

using Xunit;

namespace IslandEditor.Tests;

/// <summary>
/// The ShaderID table is this project's decoding, not shipped data, so every entry needs its own
/// evidence. ShaderID 5 is backed by
/// <c>data/graphics/buildings/3rd_party/quay_system_02/quay_system_02_element_02_var_02.cfg</c>: its
/// second MODEL has <c>&lt;ShaderID&gt;5</c>, <c>&lt;VertexFormat&gt;P4h</c>, <c>CUT_OUT_WATER 1</c>
/// and no texture keys (ObjectConfig.cs:23-25). ShaderID 4 is backed by
/// <c>data/dlc06/graphics/buildings/special/river_mine_colony_02/river_mine_pump_building.cfg</c>:
/// its MODEL has <c>&lt;ShaderID&gt;4</c>, <c>&lt;VertexFormat&gt;P4h</c>, <c>CUT_OUT_TERRAIN 1</c>
/// and <c>CUT_OUT_WATER 1</c>.
/// </summary>
public class GameObjectShadersTests
{
	[Fact]
	public void ShaderIdFiveIsTheCutoutFamily()
	{
		Assert.Equal(ObjectShaderFamily.Cutout, GameProfiles.Anno1800.ObjectShaders.For(5));
	}

	[Fact]
	public void ShaderIdFourIsTheCutoutFamily()
	{
		Assert.Equal(ObjectShaderFamily.Cutout, GameProfiles.Anno1800.ObjectShaders.For(4));
	}
}
