using IslandEditor.Viewer;

using IslandEditor.Core.Logging;

namespace IslandEditor.Tests;

/// <summary>
/// The stable codes and confidence/evidence fields in events.jsonl and summary.json. Each case is a
/// line the viewer prints today; the mis-coded ones were found in the 2026-11-06 all-island run.
/// </summary>
public class LogCodeTests
{
	[Theory]
	// "displacement" contains "placement": was RO-PLACEMENT.
	[InlineData("RenderOmission  water displacement: cUVScale and cUVOffset are per-patch stores whose formula was not recovered", "RO-WATER")]
	// The topic "placement" won over the specific needle: was RO-PLACEMENT.
	[InlineData("RenderOmission  placement: 21 placement(s) name no drawable mesh in the shipped documents (audio spots, light-only and particle-only configs) and are not drawn.", "RO-NONDRAWABLE")]
	// No needle matched "post/lighting": was RO-OTHER on 12 islands.
	[InlineData("RenderOmission  post/lighting: 2 ambient field(s) are not in the document (<FogColor>, <FogDensity>); the viewer used its neutral value", "RO-AMBIENT-FIELD")]
	// The topic is a path, so only the head scan can see it: was RO-OTHER.
	[InlineData("RenderOmission  mesh page data/dlc01/sessions/islands/pool/moderate_dst_04/_gamedata/moderate_dst_04/meshes/2/0x1.tmc: 1024 chunk node(s), 0 with data", "RO-MESH-PAGE")]
	// No needle: was RO-OTHER.
	[InlineData("RenderOmission  software rasterizer background: the engine's render-target clear colour is not recovered", "RO-SOFTWARE")]
	// The topic pass keeps "water: ... sky ..." out of RO-SKY.
	[InlineData("RenderOmission  water: the reflection samples the 64^2 sky scattering cube", "RO-WATER")]
	// A path containing "water" must still be RO-SKINNED.
	[InlineData("RenderOmission  data/graphics/props/bucket_water_01/bucket_water_01.rdm: skinned mesh drawn in bind pose", "RO-SKINNED")]
	[InlineData("NOT FOUND  tint pages not shipped: 248 page(s) of the grid are absent from the index", "NF-TINT")]
	public void CodeFor_groups_the_line(string line, string expected)
	{
		Assert.Equal(expected, Log.CodeFor(line));
	}

	[Theory]
	[InlineData("terrain  near grid 597,529 vertex/vertices")]
	[InlineData("PASS  reader")]
	public void CodeFor_leaves_ordinary_output_uncoded(string line)
	{
		Assert.Null(Log.CodeFor(line));
	}

	[Theory]
	[InlineData("the light direction is inferred from the shadow pass", "INFERRED")]
	[InlineData("cMtxSkyRotDay has no recovered producer", "UNKNOWN")]
	[InlineData("the gate byte is verified at 0x141ee6030", "VERIFIED")]
	// A known gap is not a claim about the engine, so it has no confidence.
	[InlineData("water FFT is not implemented", null)]
	public void LegacyConfidence_reads_the_phrase(string text, string? expected)
	{
		Assert.Equal(expected, Log.LegacyConfidence(text));
	}

	[Fact]
	public void LegacyEvidence_keeps_addresses_and_shader_lines_but_not_struct_offsets()
	{
		string[]? evidence = Log.LegacyEvidence(
			"read at FUN_141ee6030 (0x141ee6030); shipped lighting functions_lighting_base.fxh:1006; header root+0x0C");

		Assert.NotNull(evidence);
		Assert.Contains("0x141ee6030", evidence);
		Assert.Contains("functions_lighting_base.fxh:1006", evidence);
		Assert.DoesNotContain("0x0C", evidence);
	}
}
