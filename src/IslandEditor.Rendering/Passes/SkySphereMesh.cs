namespace IslandEditor.Rendering.Passes;


/// <summary>
/// The unit sphere whose positions the sky vertex shader treats as directions. Positions are
/// <c>float3 + pad</c> (16 B, <c>sky.fx:22-26</c>), four floats per vertex.
///
	/// <para>
	/// The engine's own sphere generator was not recovered, so the tessellation is a viewer choice and
	/// is reported. It cannot change the image: the vertex shader normalises the position and
	/// <c>ComputeSkyAndSunColor</c> normalises the interpolated direction again per pixel
	/// (<c>sky.fx:46-55</c>), so the tessellation only affects how finely the direction is interpolated.
	/// </para>
/// </summary>
internal static class SkySphereMesh
{
	/// <summary>Floats per vertex: <c>float3</c> position plus one pad float (<c>sky.fx:22-26</c>).</summary>
	internal const int FloatsPerVertex = 4;

	/// <summary>Longitude segments; a viewer choice, reported as a <c>RenderOmission</c>.</summary>
	internal const int Segments = 48;

	/// <summary>Latitude rings; a viewer choice, reported as a <c>RenderOmission</c>.</summary>
	internal const int Rings = 24;

	/// <summary>A <see cref="Segments"/> x <see cref="Rings"/> UV sphere: vertices and a triangle list.</summary>
	internal static (float[] Vertices, uint[] Indices) Build()
	{
		int vertexCount = (Rings + 1) * (Segments + 1);
		float[] vertices = new float[vertexCount * FloatsPerVertex];
		int v = 0;
		for (int ring = 0; ring <= Rings; ring++)
		{
			float phi = MathF.PI * ring / Rings;
			float sinPhi = MathF.Sin(phi);
			float cosPhi = MathF.Cos(phi);
			for (int segment = 0; segment <= Segments; segment++)
			{
				float theta = MathF.Tau * segment / Segments;
				vertices[v++] = sinPhi * MathF.Sin(theta);
				vertices[v++] = cosPhi;
				vertices[v++] = sinPhi * MathF.Cos(theta);
				vertices[v++] = 0f;
			}
		}
		uint[] indices = new uint[Rings * Segments * 6];
		int i = 0;
		for (int ring = 0; ring < Rings; ring++)
		{
			for (int segment = 0; segment < Segments; segment++)
			{
				uint a = (uint)(ring * (Segments + 1) + segment);
				uint b = (uint)((ring + 1) * (Segments + 1) + segment);
				indices[i++] = a;
				indices[i++] = b;
				indices[i++] = a + 1;
				indices[i++] = a + 1;
				indices[i++] = b;
				indices[i++] = b + 1;
			}
		}
		return (vertices, indices);
	}
}
