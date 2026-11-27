using System.Numerics;
using IslandEditor.Viewer.Water;
using Xunit;

namespace IslandEditor.Tests;

/// <summary>
/// Pins the Anno 117 band blend recovered from the shipped source: the constants
/// (<c>constants_water.fxh:19-21</c>, <c>defines.fxh:27-28</c>), the per-band camera fade, the per-band
/// depth fade, the <c>coastDist &lt;= -5</c> suppression and the two-simulation cross-fade
/// (<c>functions_water.fxh:255-266, :343-407</c>). These are shipped rules, not viewer values, so the
/// numbers are asserted exactly.
/// </summary>
public sealed class OceanBlend117Tests
{
	private static OceanBlend117 Blend(float offshoreDistance = 1000f, float transitionDistance = 500f) =>
		new(OceanBlend117.CapturedBandPatchDims, offshoreDistance, transitionDistance);

	[Fact]
	public void TheShippedConstantsAreTheDocumentedOnes()
	{
		Assert.Equal(3750f, OceanBlend117.Band1FadeoutDistance);
		Assert.Equal(1450f, OceanBlend117.Band2FadeoutDistance);
		Assert.Equal(200f, OceanBlend117.Band3FadeoutDistance);
		Assert.Equal(4f, OceanBlend117.MetersPerWorldUnit);
		Assert.Equal(0.25f, OceanBlend117.WorldUnitsPerMeter);
		Assert.Equal(4, OceanBlend117.Bands);
		Assert.Equal(-5f, OceanBlend117.NoWaveCoastDepth);
		Assert.Equal(new System.Numerics.Vector4(2521f, 1201f, 211f, 31f), OceanBlend117.CapturedBandPatchDims);
	}

	[Fact]
	public void AtTheCameraBandsOneToThreeAreFullAndFadeWithDistance()
	{
		Assert.Equal(1f, OceanBlend117.BandFade(0f, OceanBlend117.Band1FadeoutDistance), 5);
		Assert.Equal(0.5f, OceanBlend117.BandFade(OceanBlend117.Band1FadeoutDistance / 2f, OceanBlend117.Band1FadeoutDistance), 5);
		Assert.Equal(0f, OceanBlend117.BandFade(OceanBlend117.Band1FadeoutDistance, OceanBlend117.Band1FadeoutDistance), 5);
		Assert.Equal(0f, OceanBlend117.BandFade(OceanBlend117.Band1FadeoutDistance * 2f, OceanBlend117.Band1FadeoutDistance), 5);
		Assert.Equal(0f, OceanBlend117.BandFade(10f, 0f), 5);
	}

	[Fact]
	public void TheDepthFadeIsTheShippedPair()
	{
		// Deep water: both bands full.
		(Vector4 deep0, _) = Blend().ComputeFactors(0f, 1f, 0f);
		Assert.Equal(1f, deep0.X, 5);
		Assert.Equal(1f, deep0.Y, 5);

		// Dry/shallow: band 0 keeps 0.12, band 1 keeps 0.40 (bands 2 and 3 keep 1).
		(Vector4 shallow0, _) = Blend().ComputeFactors(0f, 0f, 0f);
		Assert.Equal(0.12f, shallow0.X, 5);
		Assert.Equal(0.40f, shallow0.Y, 5);
		Assert.Equal(1f, shallow0.Z, 5);
		Assert.Equal(1f, shallow0.W, 5);
	}

	[Fact]
	public void WavesAreSuppressedAtAndBeyondTheLakeCoastDepth()
	{
		(Vector4 sim0, Vector4 sim1) = Blend().ComputeFactors(0f, 1f, OceanBlend117.NoWaveCoastDepth);
		Assert.Equal(Vector4.Zero, sim0);
		Assert.Equal(Vector4.Zero, sim1);

		(Vector4 below0, Vector4 below1) = Blend().ComputeFactors(0f, 1f, OceanBlend117.NoWaveCoastDepth - 1f);
		Assert.Equal(Vector4.Zero, below0);
		Assert.Equal(Vector4.Zero, below1);
	}

	[Fact]
	public void TheTwoSimulationsCrossFadeWithTheCoastDistance()
	{
		// fade = saturate((coastDist - offshoreDistance) / transitionDistance)
		Assert.Equal(1f, Blend().GetSimulationFade(2000f), 5);
		Assert.Equal(0f, Blend().GetSimulationFade(1000f), 5);
		Assert.Equal(0.5f, Blend().GetSimulationFade(1250f), 5);

		(Vector4 near0, Vector4 near1) = Blend().ComputeFactors(0f, 1f, 1000f);
		Assert.Equal(1f, near0.X, 5);
		Assert.Equal(0f, near1.X, 5);

		(Vector4 far0, Vector4 far1) = Blend().ComputeFactors(0f, 1f, 2000f);
		Assert.Equal(0f, far0.X, 5);
		Assert.Equal(1f, far1.X, 5);

		// Half way: both simulations carry half the band.
		(Vector4 mid0, Vector4 mid1) = Blend().ComputeFactors(0f, 1f, 1250f);
		Assert.Equal(0.5f, mid0.X, 5);
		Assert.Equal(0.5f, mid1.X, 5);
	}

	[Fact]
	public void AZeroTransitionDistanceCannotProduceAFade()
	{
		OceanBlend117 blend = Blend(transitionDistance: 0f);
		Assert.Equal(0f, blend.GetSimulationFade(float.MaxValue), 5);
	}
}


