using System.Numerics;
using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>
/// The pure cbScattering packing and the document readers of <c>SkyAtmosphere</c>. Expected floats
/// were computed with the pre-split expressions (<c>MathF.Pow(MathF.Max(x, 0f), 2.2f)</c>, the
/// <c>(1, 0.9, 0.75)</c> falloff products) before the code was moved.
/// </summary>
public class SkyAtmosphereTests
{
	[Fact]
	public void Pow22MatchesCapturedValues()
	{
		Vector3 c = SkyAtmosphere.Pow22(new Vector3(0.5f, 0.25f, 1.5f));
		Assert.Equal(0.21763763f, c.X);
		Assert.Equal(0.04736614f, c.Y);
		Assert.Equal(2.4400616f, c.Z);
		Assert.Equal(Vector3.Zero, SkyAtmosphere.Pow22(new Vector3(-1f, 0f, -0.5f)));
	}

	[Fact]
	public void FalloffsMatchCapturedValues()
	{
		Assert.Equal(new Vector3(2.5f, 2.25f, 1.875f), SkyAtmosphere.PackHorizonFalloff(2.5f));
		Assert.Equal(new Vector3(0.01f, 0.009f, 0.0075f), SkyAtmosphere.PackDistanceFalloff(0.001f));
		Assert.Equal(new Vector3(2.5f, 2.25f, 1.875f), SkyAtmosphere.PackDistanceFalloff(2.5f));
	}

	[Fact]
	public void SunFactorIsGatedBySunEnabled()
	{
		Assert.Equal(SkyAtmosphere.MeasuredSunFactor, SkyAtmosphere.PackSunFactor(1f));
		Assert.Equal(0f, SkyAtmosphere.PackSunFactor(0f));
		Assert.Equal(0f, SkyAtmosphere.PackSunFactor(null));
	}

	[Fact]
	public void ReadsFlatDocumentValues()
	{
		const string text = "<SunEnabled>1</><ZenithColorVariance><r>0.5</><g>0.25</><b>2</></ZenithColorVariance>";
		Assert.Equal(1f, SkyAtmosphere.Number(text, "SunEnabled"));
		Assert.Null(SkyAtmosphere.Number(text, "Missing"));
		Assert.Equal(new Vector3(0.5f, 0.25f, 2f), SkyAtmosphere.Rgb(text, "ZenithColorVariance"));
		Assert.Equal("data/A/moderate_global.xml", SkyAtmosphere.LowerFile("data/A/Moderate_Global.xml"));
	}

	[Fact]
	public void GraphIsBoundedByTheNextElement()
	{
		const string text = "<AGraph><t>0</><c.r>1</><c.g>1</><c.b>1</><c.a>1</></AGraph>"
			+ "<BGraph><t>0</><c.r>2</><c.g>2</><c.b>2</><c.a>1</><t>1</><c.r>4</><c.g>4</><c.b>4</><c.a>1</></BGraph>";
		Assert.Single(SkyAtmosphere.Graph(text, "AGraph", "BGraph")!.Keys);
		Assert.Equal(2, SkyAtmosphere.Graph(text, "BGraph", null)!.Keys.Count);
		Assert.Null(SkyAtmosphere.Graph(text, "CGraph", null));
	}
}
