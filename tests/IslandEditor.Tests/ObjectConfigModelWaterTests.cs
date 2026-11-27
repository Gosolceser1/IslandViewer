using System.Numerics;
using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>
/// The model-water material block Anno 117's waterfall meshes carry. The shipped example
/// <c>waterfall_thin_02.cfg</c> declares <c>&lt;ShaderID&gt;7</c>, <c>Common [ModelWater]</c>
/// (absorption 8, scattering 1) and <c>Common [Flipbook]</c> (16x5, 80 frames, 0.03 s). Reading it is
/// the first half of item 5; the shading itself is not implemented, which the parser reports.
/// </summary>
public sealed class ObjectConfigModelWaterTests
{
	private const string Config = """
		<Config><ConfigType>MAIN</ConfigType>
		<Models><Config><ConfigType>MODEL</ConfigType>
		<FileName>data/base/graphics/library/effects/water/rdm/waterfall_thin_02.fbx</FileName>
		<Materials><Config><ConfigType>MATERIAL</ConfigType>
		<Name>waterfall_shapes_lambert2</Name>
		<ShaderID>7</ShaderID>
		<Common [ModelWater]>Common [ModelWater]</Common [ModelWater]>
		<cFlowNormalIntensity>1</cFlowNormalIntensity>
		<cWaterTexScale>1</cWaterTexScale>
		<cWaterDistortion>0.5</cWaterDistortion>
		<cWaterDepthFade>0</cWaterDepthFade>
		<cAbsorption>8</cAbsorption>
		<cScattering>1</cScattering>
		<Common [Flipbook]>Common [Flipbook]</Common [Flipbook]>
		<FLIPBOOK_ENABLED>1</FLIPBOOK_ENABLED>
		<cNumSubImagesX>16</cNumSubImagesX>
		<cNumSubImagesY>5</cNumSubImagesY>
		<cNumFrames>80</cNumFrames>
		<cFrameDuration>0.03</cFrameDuration>
		<cFlipbookTiling.x>1</cFlipbookTiling.x>
		<cFlipbookTiling.y>0.1</cFlipbookTiling.y>
		</Config></Materials>
		</Config></Models>
		</Config>
		""";

	[Fact]
	public void ModelWaterAndFlipbookAreRead()
	{
		ObjectConfig? config = ObjectConfig.Read(Config, "waterfall_thin_02.cfg", out string error);
		Assert.Equal("", error);
		Assert.NotNull(config);
		ObjectMaterial material = Assert.Single(Assert.Single(config!.Models).Materials);

		Assert.Equal(7, material.ShaderId);
		Assert.NotNull(material.ModelWater);
		Assert.Equal(8f, material.ModelWater!.Absorption, 4);
		Assert.Equal(1f, material.ModelWater.Scattering, 4);
		Assert.Equal(0.5f, material.ModelWater.WaterDistortion, 4);
		Assert.Equal(1f, material.ModelWater.WaterTexScale, 4);

		Assert.NotNull(material.Flipbook);
		Assert.True(material.Flipbook!.Enabled);
		Assert.Equal(16, material.Flipbook.SubImagesX);
		Assert.Equal(5, material.Flipbook.SubImagesY);
		Assert.Equal(80, material.Flipbook.Frames);
		Assert.Equal(0.03f, material.Flipbook.FrameDuration, 4);
		Assert.Equal(new Vector2(1f, 0.1f), material.Flipbook.Tiling);
	}

	[Fact]
	public void APlainMaterialCarriesNeitherBlock()
	{
		const string plain = """
			<Config><ConfigType>MAIN</ConfigType>
			<Models><Config><ConfigType>MODEL</ConfigType>
			<FileName>data/base/graphics/x/x.fbx</FileName>
			<Materials><Config><ConfigType>MATERIAL</ConfigType>
			<Name>plain</Name><ShaderID>8</ShaderID>
			</Config></Materials>
			</Config></Models>
			</Config>
			""";
		ObjectConfig? config = ObjectConfig.Read(plain, "plain.cfg", out string error);
		Assert.Equal("", error);
		ObjectMaterial material = Assert.Single(Assert.Single(config!.Models).Materials);
		Assert.Equal(8, material.ShaderId);
		Assert.Null(material.ModelWater);
		Assert.Null(material.Flipbook);
	}
}
