namespace IslandEditor.Rendering.Passes;

/// <summary>
/// Where a terrain-adapted prop really is for visibility. The vertex shader moves each vertex to
/// <c>y + (h - propPosition.y)</c> (<c>functions_prop.fxh:140-146</c>, <c>functions_terrain.fxh:295-303</c>), so a
/// bounding sphere built from the stored instance Y sits at the wrong height: 502 of the 770 adapted
/// instances on moderate_3rdparty06_01 store Y = 0. The heights are the same <c>Terrain/CoarseHeightMap</c>
/// world heights the shader samples; every texel under the sphere is read, so no sample count is chosen.
/// </summary>
internal static class PropTerrainCullBounds
{
	/// <summary>The sphere's Y shift and its radius growth over the terrain relief below it.</summary>
	internal readonly record struct Adjustment(float CenterOffsetY, float ExtraRadius);

	/// <param name="heights">World heights, row by row.</param>
	/// <param name="texelsPerWorldUnit"><c>CoarseHeightSampler.TexelsPerWorldUnit</c>.</param>
	/// <param name="anchorY">The Y the shader subtracts: the instance's own (a terrain decal, flattened to h, passes the sphere centre).</param>
	public static Adjustment Evaluate(float[] heights, int width, int height, float texelsPerWorldUnit, float centerX, float centerZ, float radius, float anchorY)
	{
		int minX = Math.Clamp((int)MathF.Floor((centerX - radius) * texelsPerWorldUnit), 0, width - 1);
		int maxX = Math.Clamp((int)MathF.Ceiling((centerX + radius) * texelsPerWorldUnit), 0, width - 1);
		int minZ = Math.Clamp((int)MathF.Floor((centerZ - radius) * texelsPerWorldUnit), 0, height - 1);
		int maxZ = Math.Clamp((int)MathF.Ceiling((centerZ + radius) * texelsPerWorldUnit), 0, height - 1);
		float low = float.PositiveInfinity;
		float high = float.NegativeInfinity;
		for (int z = minZ; z <= maxZ; z++)
		{
			for (int x = minX; x <= maxX; x++)
			{
				float h = heights[(z * width) + x];
				low = MathF.Min(low, h);
				high = MathF.Max(high, h);
			}
		}
		return new Adjustment(((low + high) * 0.5f) - anchorY, (high - low) * 0.5f);
	}
}
