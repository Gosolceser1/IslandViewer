using IslandEditor.Viewer;

using IslandEditor.Core.Logging;

namespace IslandEditor.Tests;

/// <summary>Pure pieces split out of Log: code fallbacks and the report's subsystem grouping.</summary>
public class LogClassificationTests
{
	[Fact]
	public void Unmatched_bodies_fall_back_to_OTHER()
	{
		Assert.Equal("RO-OTHER", Log.OmissionCode("zzz nothing recognisable"));
		Assert.Equal("NF-OTHER", Log.NotFoundCode("zzz nothing recognisable"));
	}

	[Theory]
	[InlineData("CLAMP-EXPOSURE", "Checks and metrics")]
	[InlineData("INV-TRIS", "Checks and metrics")]
	[InlineData("RO-TERRAIN-LOD", "Terrain")]
	[InlineData("NF-TINT", "Terrain")]
	[InlineData("RO-MATERIAL", "Materials")]
	[InlineData("RO-NONDRAWABLE", "Props and placement")]
	[InlineData("RO-SKINNED", "Props and placement")]
	[InlineData("RO-WATER", "Water")]
	[InlineData("RO-SHADOW", "Shadows")]
	[InlineData("RO-AMBIENT-FIELD", "Sky, atmosphere, light")]
	[InlineData("RO-POST", "Post effects")]
	[InlineData("RO-CAMERA", "Camera")]
	[InlineData("RO-AUDIO", "Content not consumed")]
	[InlineData("RO-OTHER", "Other (uncoded)")]
	public void Subsystem_groups_the_code(string code, string expected)
	{
		Assert.Equal(expected, Log.Subsystem(code));
	}

	[Theory]
	[InlineData("RenderOmission  water: the reflection samples the 64^2 sky scattering cube")]
	[InlineData("NOT FOUND  tint pages not shipped: 248 page(s) of the grid are absent from the index")]
	public void Every_coded_line_lands_in_a_named_subsystem(string line)
	{
		string? code = Log.CodeFor(line);
		Assert.NotNull(code);
		Assert.NotEqual("Other (uncoded)", Log.Subsystem(code!));
	}
}
