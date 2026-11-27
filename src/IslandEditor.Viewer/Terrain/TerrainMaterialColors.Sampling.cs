using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using IslandEditor.Core.Data;
using IslandEditor.Core.Games;
using IslandEditor.Core.Terrain;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>Per-texel albedo sampling and the average-colour fallback.</summary>
public sealed partial class TerrainMaterialColors
{
	/// <summary>
	/// Blends the six per-texel material weights at a world position, bilinearly across the four
	/// neighbouring material-map texels — the engine samples the map as a texture, so nearest-texel
	/// sampling would make 0.5-world-unit blocks. Returns <c>null</c> when no neighbour has weight or
	/// none of their ids has a decoded diffuse.
	/// </summary>
	public Vector3? Sample(Vector3 world)
	{
		if (!HasData)
		{
			return null;
		}
		// The material map spans the whole island grid: grid texel / grid extent * map size.
		float mapX = MathF.Min(world.X / (_gridWidth * _unitScale) * _map.Width, _map.Width - 1f);
		float mapY = MathF.Min(world.Z / (_gridHeight * _unitScale) * _map.Height, _map.Height - 1f);
		int x0 = (int)MathF.Floor(mapX);
		int y0 = (int)MathF.Floor(mapY);
		float tx = mapX - x0;
		float ty = mapY - y0;

		Vector3 sum = Vector3.Zero;
		float total = 0f;
		bool centreHasWeight = false;
		bool centreHasColour = false;
		for (int dy = 0; dy < 2; dy++)
		{
			for (int dx = 0; dx < 2; dx++)
			{
				float weight = (dx == 0 ? 1f - tx : tx) * (dy == 0 ? 1f - ty : ty);
				if (weight <= 0f)
				{
					continue;
				}
				Vector3? colour = SampleTexel(x0 + dx, y0 + dy, new Vector2(world.X, world.Z), out bool hasWeight);
				if (dx == 0 && dy == 0)
				{
					centreHasWeight = hasWeight;
					centreHasColour = colour != null;
				}
				if (colour is { } value)
				{
					sum += value * weight;
					total += weight;
				}
			}
		}
		if (total <= 0f)
		{
			if (centreHasWeight)
			{
				MissingColorSamples++;
			}
			else
			{
				ZeroWeightSamples++;
			}
			return null;
		}
		return sum / total;
	}

	/// <summary>Weighted colour of one material-map texel; <paramref name="hasWeight"/> reports whether any of the six slots is non-zero.</summary>
	private Vector3? SampleTexel(int x, int y, Vector2 worldXZ, out bool hasWeight)
	{
		hasWeight = false;
		x = Math.Clamp(x, 0, _map.Width - 1);
		y = Math.Clamp(y, 0, _map.Height - 1);
		TerrainMaterialCell cell = _map.GetCell(x, y);

		Vector3 sum = Vector3.Zero;
		float total = 0f;
		int[] ids = cell.MaterialIds;
		int[] weights = cell.AlphaWeights;
		for (int i = 0; i < ids.Length && i < weights.Length; i++)
		{
			int weight = weights[i];
			if (weight <= 0)
			{
				continue;
			}
			hasWeight = true;
			Vector3 colour;
			if (_surfaces.TryGetValue(ids[i], out MaterialSurface? surface))
			{
				// The bake samples the material's own diffuse at uv = islandPosXZ / Repetition.
				colour = SampleImage(surface.Image, MaterialUv(worldXZ, surface.Repetition));
			}
			else if (!_colors.TryGetValue(ids[i], out colour))
			{
				continue;
			}
			sum += colour * weight;
			total += weight;
		}
		return total <= 0f ? null : sum / total;
	}

	/// <summary>
	/// Bakes an XZ-only albedo texture. It follows the proven parts of the shipped splat bake: for each
	/// material in descriptor order, compute its bilinear coverage from the six ID/alpha slots, clip
	/// coverage below 0.02, sample diffuse RGBA, compute BlendSplat(diffuse.a, coverage, sharpness), and
	/// source-alpha blend diffuse RGB over the prior material. The XZ-only projection is not the engine's
	/// slope-driven triplanar projection.
	///
	/// <para>
	/// The XZ UV's V flip follows <c>terrain_baking.fx:317-320</c> plus its XZ projection at :82.
	/// Triplanar sampling, non-albedo bake outputs, and variant/runtime attachment details are not
	/// reproduced; those remain <c>RenderOmission</c>s.
	/// </para>
	///
	/// <para>
	/// <b>Grit / cliff layer.</b> After the material composite this applies the shipped
	/// <c>BlendTerrainGrit</c> (<c>data/shaders/include/functions_terrain.fxh:316-479</c>) per texel:
	/// the coverage comes from <c>GritMap2</c> (<c>.r</c> grit, <c>.g</c> cliff), the layer albedo from
	/// the material set's own textures tiled by <c>1 / GritTiling</c> on the XZ projection, and the
	/// slope factor from the height-field normal. The slope factor needs
	/// <paramref name="normalAt"/>; without it the layer is not applied at all, because a coverage map
	/// with no slope test would paint the layer on flat ground too.
	/// </para>
	///
	/// <para>
	/// <b>Per-material grit.</b> The set marks materials <c>GritEnabled=1</c> (4 of 37 on
	/// <c>terra_01.xml</c>). The engine draws those in a second splat loop
	/// (<c>0x141de70be</c>, docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md §1.2) whose coverage carries an extra per-material
	/// slope mask, <c>GetGritCoverage</c> = <c>pow(saturate(1 - saturate(|GritDirection - N.y|) +
	/// GritSlopeThreshold), 16)</c> (<c>functions_terrain_internal.fxh:183-190</c>). That is a different
	/// field from the set header's <c>GritSlope</c>, which the runtime layer uses; both are honoured
	/// separately. A material with <c>GritEnabled=0</c> is drawn in the first loop and takes no mask.
	/// </para>
	///
	/// <para>
	/// <b>Baked normal.</b> Two shipped layers produce <see cref="TerrainAlbedoBake.NormalRgba"/>.
	/// First the material normals: each splat's <c>NormalFileName</c> map is sampled on the three
	/// axis projections and rotated to world space by the shipped
	/// <c>TransformTriPlanarNormalMapsToWS</c>, whose frames come from the geometry normal alone
	/// (<c>terrain_baking.fx:104-136</c>, <c>functions_terrain.fxh:37-91</c>), then composited with
	/// the same alpha-over weight as the albedo. Second, on the texels the cliff coverage reaches,
	/// the set's <c>CliffNormalTexture</c> is blended on top with the shipped dual-planar weight
	/// (<c>terrain.fxh:1098-1167</c>).
	/// </para>
	/// <para>
	/// <b>Deviation.</b> The shipped bake target is tangent space and the surface applies it through
	/// the mesh TBN plus a screen-derivative height bump (<c>terrain.fxh:888-891,1093-1228</c>); this
	/// bake writes world space and applies no bump. Reported as <c>RenderOmission</c> by the loader.
	/// </para>
	/// </summary>
	/// <param name="size">Edge length of the baked texture.</param>
	/// <param name="normalAt">
	/// The world-space normal at a world XZ (from <see cref="TerrainNormalField"/>); <c>null</c> when the
	/// height field has no sample there. A null function disables the grit/cliff layers.
	/// </param>
	/// <param name="heightAt">
	/// The world height (<c>PositionWS.y</c>) at a world XZ. Needed by the material normal maps (their
	/// ZY and XY projections are vertical planes, so those axes are the world height) and by the
	/// cliff-normal block (<c>terrain.fxh:1104-1105</c>). <c>null</c> disables both.
	/// </param>
	private static Vector3 SampleImage(DdsImage image, Vector2 uv)
	{
		float u = uv.X - MathF.Floor(uv.X);
		float v = uv.Y - MathF.Floor(uv.Y);
		float fx = u * image.Width - 0.5f;
		float fy = v * image.Height - 0.5f;
		int x0 = (int)MathF.Floor(fx);
		int y0 = (int)MathF.Floor(fy);
		float tx = fx - x0;
		float ty = fy - y0;
		Vector3 c00 = Texel(image, x0, y0);
		Vector3 c10 = Texel(image, x0 + 1, y0);
		Vector3 c01 = Texel(image, x0, y0 + 1);
		Vector3 c11 = Texel(image, x0 + 1, y0 + 1);
		return Vector3.Lerp(Vector3.Lerp(c00, c10, tx), Vector3.Lerp(c01, c11, tx), ty);
	}
	private static Vector2 MaterialUv(Vector2 worldXZ, float repetition)
	{
		return new Vector2(worldXZ.X / repetition, -worldXZ.Y / repetition);
	}
	private static Vector3 Texel(DdsImage image, int x, int y)
	{
		int w = image.Width;
		int h = image.Height;
		x = ((x % w) + w) % w;
		y = ((y % h) + h) % h;
		int o = (y * w + x) * 4;
		return new Vector3(image.Rgba[o] / 255f, image.Rgba[o + 1] / 255f, image.Rgba[o + 2] / 255f);
	}

	private static Vector3? Average(DdsImage image)
	{
		int pixels = image.Width * image.Height;
		if (pixels <= 0 || image.Rgba.Length < pixels * 4)
		{
			return null;
		}
		int stride = Math.Max(1, pixels / MaxSamplesPerTexture);

		Vector3 all = Vector3.Zero;
		int allCount = 0;
		for (int p = 0; p < pixels; p += stride)
		{
			int o = p * 4;
			all += new Vector3(image.Rgba[o] / 255f, image.Rgba[o + 1] / 255f, image.Rgba[o + 2] / 255f);
			allCount++;
		}
		return allCount > 0 ? all / allCount : null;
	}
}
