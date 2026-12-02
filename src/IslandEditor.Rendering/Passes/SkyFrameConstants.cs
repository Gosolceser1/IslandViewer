using System.Numerics;

namespace IslandEditor.Rendering.Passes;

/// <summary>Packs the viewer's <c>cbSkyFrame</c> block (<see cref="SkyShader.Source"/>) in its declaration order.</summary>
internal static class SkyFrameConstants
{
	/// <summary>
	/// Dwords in <see cref="SkyShader.Source"/>'s <c>cbSkyFrame</c>: two <c>float4x4</c> (32), four
	/// <c>float4</c> (16), two <c>float4x4</c> (32), one <c>float4</c> (4) = 84.
	/// </summary>
	internal const int SkyFrameFloats = 84;

	/// <summary>Writes one frame's <see cref="SkyFrameFloats"/> dwords into <paramref name="target"/>.</summary>
	internal static void Pack(Span<float> target, Matrix4x4 viewProjection, Matrix4x4 inverseViewProjection, Vector3 cameraPosition, Vector4 dayNight, Vector4 timeOfDay, Vector3 lightDirectionUncapped, float skyCloudDensity, bool cloudBoxBound, bool denseCloudBoxBound, bool nightSkyBoxBound)
	{
		WriteMatrix(target, 0, viewProjection);
		WriteMatrix(target, 16, inverseViewProjection);
		target[32] = cameraPosition.X;
		target[33] = cameraPosition.Y;
		target[34] = cameraPosition.Z;
		target[35] = 0f;
		target[36] = dayNight.X;
		target[37] = dayNight.Y;
		target[38] = dayNight.Z;
		target[39] = dayNight.W;
		target[40] = timeOfDay.X;
		target[41] = timeOfDay.Y;
		target[42] = timeOfDay.Z;
		target[43] = timeOfDay.W;
		target[44] = lightDirectionUncapped.X;
		target[45] = lightDirectionUncapped.Y;
		target[46] = lightDirectionUncapped.Z;
		target[47] = 0f;
		(Matrix4x4 skyRotationDay, Matrix4x4 skyRotationNight) = SkyRotation(timeOfDay.X);
		WriteMatrix(target, 48, skyRotationDay);
		WriteMatrix(target, 64, skyRotationNight);
		target[80] = skyCloudDensity;
		target[81] = cloudBoxBound ? 1f : 0f;
		target[82] = denseCloudBoxBound ? 1f : 0f;
		target[83] = nightSkyBoxBound ? 1f : 0f;
	}

	/// <summary>
	/// <c>cMtxSkyRotDay</c> / <c>cMtxSkyRotNight</c> from <c>cTimeOfDay.x</c>: the session clock writer
	/// <c>0x141e95bc0</c> (<c>141e95f42..141e96268</c>; <c>0x14550dc44</c> is 2π, <c>0x14550d700</c> is 0.5),
	/// rows as stored at <c>+0x4d88</c>/<c>+0x4dc8</c>. No live read of these matrices exists; see
	/// docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md section 8a.
	/// </summary>
	internal static (Matrix4x4 Day, Matrix4x4 Night) SkyRotation(float timeOfDay)
	{
		// 2pi and 0.5 are the writer's own constants, read from Anno1800.exe.
		float tau = IslandEditor.Core.Games.EngineConstant.Float(0x14550dc44, "SkyRotationTwoPi");
		float half = IslandEditor.Core.Games.EngineConstant.Float(0x14550d700, "SkyRotationHalf");
		float a = timeOfDay * tau;
		float b = tau - a;
		float halfTurn = timeOfDay + half;
		float d = (halfTurn - MathF.Floor(halfTurn)) * tau * half;
		(float sinA, float cosA) = MathF.SinCos(a);
		(float sinB, float cosB) = MathF.SinCos(b);
		(float sinD, float cosD) = MathF.SinCos(d);
		Matrix4x4 day = new(
			cosA, 0f, sinA, 0f,
			0f, 1f, 0f, 0f,
			-sinA, 0f, cosA, 0f,
			0f, 0f, 0f, 1f);
		Matrix4x4 night = new(
			cosB, 0f, sinB, 0f,
			sinD * sinB, cosD, -sinD * cosB, 0f,
			-cosD * sinB, sinD, cosD * cosB, 0f,
			0f, 0f, 0f, 1f);
		return (day, night);
	}

	/// <summary>Row-major <c>float4x4</c>, the layout the shaders declare with <c>row_major</c>.</summary>
	private static void WriteMatrix(Span<float> target, int offset, Matrix4x4 matrix)
	{
		target[offset + 0] = matrix.M11;
		target[offset + 1] = matrix.M12;
		target[offset + 2] = matrix.M13;
		target[offset + 3] = matrix.M14;
		target[offset + 4] = matrix.M21;
		target[offset + 5] = matrix.M22;
		target[offset + 6] = matrix.M23;
		target[offset + 7] = matrix.M24;
		target[offset + 8] = matrix.M31;
		target[offset + 9] = matrix.M32;
		target[offset + 10] = matrix.M33;
		target[offset + 11] = matrix.M34;
		target[offset + 12] = matrix.M41;
		target[offset + 13] = matrix.M42;
		target[offset + 14] = matrix.M43;
		target[offset + 15] = matrix.M44;
	}
}
