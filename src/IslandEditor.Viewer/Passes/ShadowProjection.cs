using System.Numerics;

namespace IslandEditor.Viewer.Passes;

/// <summary>
/// Pure light-space math of the shadow pass: light view, off-centre ortho, the engine's bias/scale,
/// the padded depth range and the receiver depth bias. No GPU state; every constant is
/// <see cref="ShadowPass"/>'s cited one.
/// </summary>
internal static class ShadowProjection
{
	/// <summary>
	/// The light view matrix, ported from <c>141fb18e0</c>. The engine's shadow caller builds it from
	/// the <b>origin</b> along the light direction - there is no light position
	/// (<c>renderer.c:288908-288915</c>: eye <c>(0,0,0)</c>, target <c>(light+0x18, +0x1c, +0x20)</c>).
	/// Decompiled order: <c>fwd = normalize(target-eye)</c>,
	/// <c>right = normalize(cross(up, fwd))</c>, <c>up2 = normalize(cross(fwd, right))</c>, then
	/// <c>[right, up2, fwd, -dot(eye, axis)]</c> as the four rows - the same layout as
	/// <c>Camera.ViewProjection</c> (Camera.cs:198-202), i.e. row vectors and translation in row 4.
	///
	/// <para>
	/// Note: <c>docs/anno1800/engine/ENGINE-SHADOWS.md</c> section 4.1 prints the cross as <c>cross(fwd, up)</c>. The
	/// binary computes <c>cross(up, fwd)</c> (the stored x component is
	/// <c>up.y*fwd.z - up.z*fwd.y</c>), which is the left-handed basis the rest of the engine uses;
	/// the doc's order would mirror the map.
	/// </para>
	/// </summary>
	/// <param name="lightDirection">
	/// The direction the light <b>travels</b> - the shipped <c>&lt;LightDirection&gt;</c>, i.e. the
	/// viewer's <c>_cLgtDirection</c>, not the negated toward-light vector (<c>_lightDirection</c>).
	/// </param>
	/// <param name="roll">
	/// Optional roll about the light direction, as <c>141fb18e0</c>'s 5th argument applies it
	/// (<c>row0' = cos(-roll)*row0 + sin(-roll)*row1</c>, <c>row1' = -sin(-roll)*row0 + cos(-roll)*row1</c>).
	/// The shadow caller's roll value was not read (docs/anno1800/engine/ENGINE-SHADOWS.md section 4.1), so 0 - no roll -
	/// is the neutral default.
	/// </param>
	public static Matrix4x4 LightView(Vector3 lightDirection, float roll = 0f)
	{
		Vector3 forward = Vector3.Normalize(lightDirection);
		// renderer.c:288898: up is (1,0,0) when dir.x == 0 && dir.z == 0, else (0,1,0).
		Vector3 up = lightDirection.X == 0f && lightDirection.Z == 0f ? Vector3.UnitX : Vector3.UnitY;
		Vector3 right = Vector3.Normalize(Vector3.Cross(up, forward));
		Vector3 up2 = Vector3.Normalize(Vector3.Cross(forward, right));

		float c = MathF.Cos(-roll);
		float s = MathF.Sin(-roll);
		float r0 = right.X;
		float r1 = right.Y;
		float r2 = right.Z;
		float u0 = up2.X;
		float u1 = up2.Y;
		float u2 = up2.Z;
		if (roll != 0f)
		{
			right = new Vector3(c * r0 + s * u0, c * r1 + s * u1, c * r2 + s * u2);
			up2 = new Vector3(-s * r0 + c * u0, -s * r1 + c * u1, -s * r2 + c * u2);
		}
		// eye = (0,0,0), so every translation is -dot(eye, axis) = 0.
		return new Matrix4x4(
			right.X, up2.X, forward.X, 0f,
			right.Y, up2.Y, forward.Y, 0f,
			right.Z, up2.Z, forward.Z, 0f,
			0f, 0f, 0f, 1f);
	}

	/// <summary>
	/// Off-centre orthographic projection, verbatim from <c>shadow.fx:442-457</c>
	/// (<c>D3DXMatrixOrthoOffCenterLH</c>): <c>2/width</c>, <c>2/height</c>,
	/// <c>1/(far-near)</c> = <c>1/799</c>, translations <c>-(maxX+minX)/width</c> and
	/// <c>-(maxY+minY)/height</c>, <c>near/(near-far)</c>. The z mapping is fixed - the AABB's z only
	/// enters through <see cref="DepthRange"/>, exactly as <c>shadow.fx:461</c> stores it.
	/// </summary>
	public static Matrix4x4 OffCentreOrtho(Vector2 minLightSpace, Vector2 maxLightSpace)
	{
		float width = maxLightSpace.X - minLightSpace.X;
		float height = maxLightSpace.Y - minLightSpace.Y;
		if (width <= 0f || height <= 0f)
		{
			throw new ArgumentException("the light-space AABB is degenerate; the shadow projection would divide by zero");
		}
		float translationX = -((maxLightSpace.X + minLightSpace.X) / width);
		float translationY = -((maxLightSpace.Y + minLightSpace.Y) / height);
		return new Matrix4x4(
			2f / width, 0f, 0f, 0f,
			0f, 2f / height, 0f, 0f,
			0f, 0f, 1f / (ShadowPass.ShadowFarPlane - ShadowPass.ShadowNearPlane), 0f,
			translationX, translationY, ShadowPass.ShadowNearPlane / (ShadowPass.ShadowNearPlane - ShadowPass.ShadowFarPlane), 1f);
	}

	/// <summary>
	/// The engine's scale/offset bias, from <c>141eaa100</c>:
	/// <c>sx = 0.5/width + 0.5</c>, <c>sy = 0.5/height + 0.5</c> (or plain <c>0.5</c> when there is no
	/// target), and <c>M2 = M1 * S</c> with <c>S = [[0.5,0,0,0],[0,-0.5,0,0],[0,0,1,0],[sx,sy,0,1]]</c>.
	/// The <c>-0.5</c> row is the y flip and the half-texel term is what stops the shadow edges from
	/// crawling when the camera moves (docs/anno1800/engine/ENGINE-SHADOWS.md section 4.3). Apply it on the <b>right</b>
	/// of the light view-projection, like the engine: <c>shadow = lightViewProjection * S</c>.
	/// </summary>
	public static Matrix4x4 BiasScale(int width, int height)
	{
		float sx = 0.5f / width + 0.5f;
		float sy = 0.5f / height + 0.5f;
		return new Matrix4x4(
			0.5f, 0f, 0f, 0f,
			0f, -0.5f, 0f, 0f,
			0f, 0f, 1f, 0f,
			sx, sy, 0f, 1f);
	}

	/// <summary>
	/// The partition's light-space depth range with the <c>zOffset</c> padding applied -
	/// <c>shadow.fx:439-440</c> (<c>minZ = MinZ - zOffset; maxZ = MaxZ + zOffset</c>) stored at
	/// <c>shadow.fx:461</c> as <c>DepthRange</c>.
	/// </summary>
	public static Vector2 DepthRange(Vector3 minLightSpace, Vector3 maxLightSpace)
	{
		return new Vector2(minLightSpace.Z - ShadowPass.LightSpaceZPadding, maxLightSpace.Z + ShadowPass.LightSpaceZPadding);
	}

	/// <summary>
	/// The receiver's depth bias in the <b>raw ortho</b> depth units this pass writes.
	/// <c>functions_shadow.fxh:306-312</c>:
	/// <c>avgLength = ((MaxLS.x - MinLS.x) + (MaxLS.y - MinLS.y)) * 0.5</c>,
	/// <c>zBias = 0.0004 * pow(abs(avgLength), 1/3)</c>.
	///
	/// <para>
	/// The engine's <c>zBias</c> is expressed in the renormalised <c>LinearStep(DepthRange, depthLS)</c>
	/// units it stores in the map (<c>functions_shadow.fxh:389-394, 315</c>). This pass writes the
	/// ortho's own <c>[0,1]</c> depth instead, whose scale is <c>1/(far-near) = 1/799</c>
	/// (<c>shadow.fx:456</c>), so the bias is rescaled by <c>(DepthRange.y - DepthRange.x) / 799</c> -
	/// the conversion docs/anno1800/engine/ENGINE-SHADOWS.md section 8.1 item 5 prescribes. It is <b>not</b> a re-tune:
	/// the same engine expression, in the units this map uses.
	/// </para>
	/// </summary>
	public static float DepthBias(Vector3 minLightSpace, Vector3 maxLightSpace)
	{
		float avgLength = ((maxLightSpace.X - minLightSpace.X) + (maxLightSpace.Y - minLightSpace.Y)) * 0.5f;
		float zBias = ShadowPass.DepthBiasCoefficient * MathF.Pow(MathF.Abs(avgLength), 1.0f / 3.0f);
		Vector2 range = DepthRange(minLightSpace, maxLightSpace);
		return zBias * (range.Y - range.X) / (ShadowPass.ShadowFarPlane - ShadowPass.ShadowNearPlane);
	}

	/// <summary>
	/// One partition's complete projection: the light view, the off-centre ortho fitted to the
	/// light-space AABB, the biased world-to-UV matrix, and the depth range and bias the surface
	/// shader needs. Feed <see cref="ShadowPass.Projection.LightViewProjection"/> to <see cref="ShadowPass.BeginPass"/> and
	/// upload <see cref="ShadowPass.Projection.ShadowMatrix"/>, <see cref="ShadowPass.Projection.DepthBias"/> and
	/// <see cref="ShadowPass.Projection.DepthRange"/> to the surface shaders.
	/// </summary>
	public static ShadowPass.Projection BuildProjection(Vector3 lightDirection, Vector3 minLightSpace, Vector3 maxLightSpace)
	{
		Matrix4x4 lightView = LightView(lightDirection);
		Matrix4x4 ortho = OffCentreOrtho(new Vector2(minLightSpace.X, minLightSpace.Y), new Vector2(maxLightSpace.X, maxLightSpace.Y));
		Matrix4x4 lightViewProjection = lightView * ortho;
		return new ShadowPass.Projection(
			lightViewProjection,
			lightViewProjection * BiasScale(ShadowPass.MapSize, ShadowPass.MapSize),
			DepthRange(minLightSpace, maxLightSpace),
			DepthBias(minLightSpace, maxLightSpace),
			minLightSpace,
			maxLightSpace);
	}
}
