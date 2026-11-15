using System.Numerics;
using IslandEditor.Viewer;
using IslandEditor.Viewer.Passes;

namespace IslandEditor.Tests;

/// <summary>
/// The shadow pass' pure light-space math, extracted from ShadowPass.cs. The constants under test are
/// ShadowPass' cited ones (shadow.fx:433-457, functions_shadow.fxh:312, 141eaa100); no new value.
/// </summary>
public class ShadowProjectionTests
{
	[Fact]
	public void LightViewMapsLightDirectionToPositiveZ()
	{
		Vector3 direction = Vector3.Normalize(new Vector3(0.3f, -1f, 0.2f));
		Vector3 mapped = Vector3.Transform(direction, ShadowProjection.LightView(direction));
		Assert.Equal(0f, mapped.X, 5);
		Assert.Equal(0f, mapped.Y, 5);
		Assert.Equal(1f, mapped.Z, 5);
	}

	[Fact]
	public void OffCentreOrthoMapsAabbCornersToClipEdges()
	{
		Matrix4x4 ortho = ShadowProjection.OffCentreOrtho(new Vector2(-10f, 4f), new Vector2(30f, 24f));
		Vector3 min = Vector3.Transform(new Vector3(-10f, 4f, ShadowPass.ShadowNearPlane), ortho);
		Vector3 max = Vector3.Transform(new Vector3(30f, 24f, ShadowPass.ShadowFarPlane), ortho);
		Assert.Equal(new Vector3(-1f, -1f, 0f), min);
		Assert.Equal(1f, max.X, 5);
		Assert.Equal(1f, max.Y, 5);
		Assert.Equal(1f, max.Z, 5);
	}

	[Fact]
	public void OffCentreOrthoRejectsDegenerateAabb()
	{
		Assert.Throws<ArgumentException>(() => ShadowProjection.OffCentreOrtho(Vector2.Zero, new Vector2(0f, 5f)));
	}

	[Fact]
	public void DepthRangeAndBiasFollowEngineFormulas()
	{
		Vector3 min = new(-8f, -8f, 5f);
		Vector3 max = new(8f, 8f, 25f);
		Vector2 range = ShadowProjection.DepthRange(min, max);
		Assert.Equal(new Vector2(5f - ShadowPass.LightSpaceZPadding, 25f + ShadowPass.LightSpaceZPadding), range);
		float expected = ShadowPass.DepthBiasCoefficient * MathF.Pow(16f, 1f / 3f) * (range.Y - range.X) / (ShadowPass.ShadowFarPlane - ShadowPass.ShadowNearPlane);
		Assert.Equal(expected, ShadowProjection.DepthBias(min, max), 7);
	}

	[Fact]
	public void BuildProjectionAppliesBiasScaleAndMatchesForwarder()
	{
		Vector3 direction = new(0.2f, -1f, 0.4f);
		Vector3 min = new(-50f, -40f, 0f);
		Vector3 max = new(60f, 30f, 100f);
		ShadowPass.Projection projection = ShadowProjection.BuildProjection(direction, min, max);
		Assert.Equal(projection.LightViewProjection * ShadowProjection.BiasScale(ShadowPass.MapSize, ShadowPass.MapSize), projection.ShadowMatrix);
		Assert.Equal(projection.ShadowMatrix, ShadowPass.BuildProjection(direction, min, max).ShadowMatrix);
		Assert.Equal(min, projection.MinLightSpace);
		Assert.Equal(max, projection.MaxLightSpace);
	}
}
