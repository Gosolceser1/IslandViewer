using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using IslandEditor.Core.Data;
using IslandEditor.Core.Games;
using IslandEditor.Core.Terrain;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>Records produced by the material set load.</summary>
public sealed partial class TerrainMaterialColors
{
	/// <summary>
	/// One material's decoded diffuse plus the bake parameters the set declares for it:
	/// <c>Repetition</c>/<c>AlphaSharpness</c> and the per-material grit rule
	/// (<c>GritEnabled</c>/<c>GritDirection</c>/<c>GritSlopeThreshold</c>). The two grit floats stay
	/// nullable: an entry that enables grit without declaring them must be reported, not given a 0.
	/// </summary>
	/// <summary>
	/// The decoded inputs of one terrain material splat: the diffuse map plus the
	/// <c>NormalFileName</c> / <c>SpecFileName</c> maps and the shipped bake parameters. Public so
	/// the renderer can build the per-pixel material texture arrays instead of a CPU atlas.
	/// </summary>
	public sealed record MaterialSurface(
		DdsImage Image,
		float Repetition,
		float AlphaSharpness,
		bool GritEnabled,
		float? GritDirection,
		float? GritSlopeThreshold,
		// The material's decoded NormalFileName map, or null when the set declares none or it could
		// not be decoded. A null here is not an error: the bake then keeps the geometry normal for
		// that material, which is what the shader's #else branch does with float3(0,0,0)
		// (terrain_baking.fx:118-122).
		DdsImage? NormalImage,
		// The material's decoded SpecFileName map, or null. The shipped bake reads gloss.r from it
		// with the same triplanar weights as the diffuse (GroundBake.hlsl:156-190,260).
		DdsImage? SpecImage,
		// The material's decoded HeightFileName map (cHeightTexture, terrain_baking.fx:57,94-96), or
		// null. The bake writes its triplanar .r into the baked height target that BUMP_ENABLED and
		// PARALLAX_ENABLED read (terrain_baking.fx:134,364; terrain.fxh:1180-1185).
		DdsImage? HeightImage = null)
	{
		/// <summary>The shipped <c>.dds</c> bytes of each map (block-compressed), or null when that map is absent.</summary>
		public byte[]? DiffuseFile { get; init; }

		public byte[]? NormalFile { get; init; }

		public byte[]? SpecFile { get; init; }

		public byte[]? HeightFile { get; init; }
	}

	/// <summary>The per-material fields this bake reads from one <c>&lt;Material&gt;</c> record.</summary>
	internal readonly record struct MaterialParameters(
		float Repetition,
		float AlphaSharpness,
		bool GritEnabled,
		float? GritDirection,
		float? GritSlopeThreshold);

	/// <summary>
	/// A slope-driven layer from the material set (<c>CliffDiffuseTexture</c> and its
	/// <c>Tiling</c>/<c>AlphaSharpness</c>/<c>Slope</c>). The engine adds these on top of the six
	/// material weights; our bake previously ignored them, which is why steep ground had no rock.
	/// </summary>
	public sealed record SlopeLayer(byte[] Rgba, int Size, float Tiling, float Sharpness, float Slope);

	/// <summary>
	/// The set's arctic ice texture (<c>SubSurfaceTexture</c>) plus the three header values
	/// <c>AddArcticTerrainIceEffect</c> reads: <c>SubSurfaceTiling</c> (a divisor of the world
	/// position), and the distortion and depth that scale its parallax offset
	/// (<c>functions_terrain.fxh:687-692</c>).
	/// </summary>
	public sealed record SubSurfaceLayer(byte[] Rgba, int Size, float Tiling, float Distortion, float Depth);
}
