using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>A shipped-shape CLOTH node must reach the draw list with its own material slots.</summary>
public class ObjectConfigClothTests
{
	private const string Cloth = """
		<Config><ConfigType>MAIN</ConfigType>
		<Clothes><Config><ConfigType>CLOTH</ConfigType>
		<Materials><Config><ConfigType>MATERIAL</ConfigType>
		<DIFFUSE_ENABLED>1</DIFFUSE_ENABLED>
		<cClothDiffuseTex>data/a/flag_diff.psd</cClothDiffuseTex>
		<NORMAL_ENABLED>1</NORMAL_ENABLED>
		<cClothNormalTex>data/a/flag_norm.psd</cClothNormalTex>
		</Config></Materials>
		<FileName>data\a\rdm\flag_lod0.rdm</FileName>
		</Config></Clothes>
		</Config>
		""";

	[Fact]
	public void ClothIsADrawableModelWithItsOwnTextures()
	{
		ObjectConfig? config = ObjectConfig.Read(Cloth, "data/a/flag.cfg", out string error);
		Assert.True(config != null, error);
		Assert.Equal(1, config!.ClothCount);
		ObjectModel model = Assert.Single(config.Models);
		Assert.Equal("data/a/rdm/flag_lod0.rdm", model.FileName);
		ObjectMaterial material = Assert.Single(model.Materials);
		Assert.Equal("data/a/flag_diff.psd", material.DiffusePath);
		Assert.Equal("data/a/flag_norm.psd", material.NormalPath);
	}
}
