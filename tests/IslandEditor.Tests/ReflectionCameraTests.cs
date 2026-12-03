using System.Numerics;
using IslandEditor.Viewer;
using Xunit;

namespace IslandEditor.Tests;

public class ReflectionCameraTests
{
	[Theory]
	[InlineData(1f)]
	[InlineData(-1f)]
	public void ObliqueProjectionClipsAtTheMirrorWithoutChangingOtherAxes(float planeOrientation)
	{
		// Synthetic camera and plane: both signs describe the same plane.
		const float height = 2f;
		Matrix4x4 view = ReflectionCamera.MirrorView(Matrix4x4.CreateTranslation(0, -8, 0), height);
		Matrix4x4 projection = Matrix4x4.CreatePerspectiveFieldOfViewLeftHanded(MathF.PI / 3, 1, 1, 100);
		Vector4 plane = ReflectionCamera.WorldPlane(height) * planeOrientation;

		Assert.True(ReflectionCamera.TryObliqueProjection(view, projection, plane, out Matrix4x4 clipped));
		Matrix4x4 viewProjection = view * clipped;
		Vector4 onPlane = new(3, height, 10, 1);
		Vector4 original = Vector4.Transform(onPlane, view * projection);
		Vector4 adjusted = Vector4.Transform(onPlane, viewProjection);

		Assert.Equal(original.X, adjusted.X);
		Assert.Equal(original.Y, adjusted.Y);
		Assert.Equal(original.W, adjusted.W);
		Assert.InRange(MathF.Abs(adjusted.Z), 0, 1e-4f);
		Assert.True(Vector4.Transform(onPlane + Vector4.UnitY, viewProjection).Z > 0);
		Assert.True(Vector4.Transform(onPlane - Vector4.UnitY, viewProjection).Z < 0);
	}

	[Fact]
	public void ExactZeroPlaneWPreservesTheProjection()
	{
		Assert.True(ReflectionCamera.TryObliqueProjection(Matrix4x4.Identity, Matrix4x4.Identity, Vector4.UnitY, out Matrix4x4 result));
		Assert.Equal(Matrix4x4.Identity, result);
	}

	[Fact]
	public void SingularViewProjectionCannotProduceAnObliqueProjection()
	{
		Assert.False(ReflectionCamera.TryObliqueProjection(default, Matrix4x4.Identity, Vector4.UnitY, out _));
	}
}
