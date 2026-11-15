using IslandEditor.Viewer;
using Xunit;

namespace IslandEditor.Tests;

public sealed class MaterialSetParserTests
{
	[Fact]
	public void ReadsRepetitionSharpnessAndGritPerMaterial()
	{
		const string text = "<Materials><Material><ID>3</><Repetition>2.5</><AlphaSharpness>0.75</><GritEnabled>1</><GritDirection>0.25</><GritSlopeThreshold>0.5</></>"
			+ "<Material><ID>7</><Repetition>4</><AlphaSharpness>1</><GritEnabled>0</></></>";
		var result = TerrainMaterialColors.ParseMaterialParameters(text);
		Assert.Equal(2, result.Count);
		Assert.Equal(new TerrainMaterialColors.MaterialParameters(2.5f, 0.75f, true, 0.25f, 0.5f), result[3]);
		Assert.Equal(new TerrainMaterialColors.MaterialParameters(4f, 1f, false, null, null), result[7]);
	}

	[Fact]
	public void MissingLeavesGiveZeroOrNullAndRecordsWithoutIdAreSkipped()
	{
		const string text = "<Material><Repetition>1</></><Material><ID>1</><Repetition>abc</></>";
		var result = TerrainMaterialColors.ParseMaterialParameters(text);
		Assert.Single(result);
		Assert.Equal(new TerrainMaterialColors.MaterialParameters(0f, 0f, false, null, null), result[1]);
	}
}
