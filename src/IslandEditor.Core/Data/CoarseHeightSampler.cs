using System;
using IslandEditor.Core.Models;

namespace IslandEditor.Core.Terrain;

/// <summary>
/// Faithful port of the engine's only CPU terrain-height sampler,
/// <c>rd3d::CTerrainIsland::GetHeight</c> at <c>0x141dd8730</c> (recovered from
/// <c>Anno1800.exe</c>, <c>TerrainIsland.cpp</c>).
///
/// Decompiled body, verbatim in <c>docs\reference\testings\RD3D-TERRAIN-DECOMPILED.txt</c>:
/// <code>
///   int  w = *(int *)(this + 0x270);          // heightmap width
///   int  h = *(int *)(this + 0x274);          // heightmap height
///   short *data = *(short **)(this + 0x280);  // int16 samples
///   if (data == 0) return DAT_14550e26c;      // -12.0f
///   int ix = (int)(2.0f * x + 0.5f);          // DAT_14550d700 == 0.5f  -> 2 texels per unit
///   int iy = (int)(2.0f * y + 0.5f);
///   ix = clamp(ix, 0, w - 1);
///   iy = clamp(iy, 0, h - 1);
///   return (float)data[w * iy + ix] * (1.0f / 256.0f);   // DAT_14550d480 == 0x3b800000
/// </code>
///
/// Properties that matter and are easy to get wrong:
/// <list type="bullet">
/// <item><b>Nearest neighbour, single tap.</b> No bilinear filtering — the recovered body has one load.</item>
/// <item><b>2 samples per world unit.</b> The multiplier is the shipped constant <c>0.5f</c>.</item>
/// <item><b>1/256 world units per raw step</b>, signed int16.</item>
/// <item><b>Missing map returns −12.0f</b>, not 0 and not sea level.</item>
/// </list>
///
/// The map this samples is <c>this+0x270</c>, which <c>CTerrainIsland::SerializeBinary</c>
/// (<c>0x141dd6890</c>) writes as the <c>CoarseHeightMap</c> tag via <c>0x141e13680</c>, and whose
/// declared size is <c>(2·cellsX·unitScale + 1) × (2·cellsZ·unitScale + 1)</c> — for a
/// 128-cell island at <c>unitScale</c> 1 that is exactly the shipped 257 × 257
/// <c>CoarseHeightMap</c>.
/// </summary>
public static class CoarseHeightSampler
{
	/// <summary>Texels per world unit: the shipped <c>DAT_14550d700</c> = 0.5f.</summary>
	public const float TexelsPerWorldUnit = 2f;

	/// <summary>World units per raw step: the shipped <c>DAT_14550d480</c> = 0x3b800000 = 1/256.</summary>
	public const float WorldUnitsPerRawStep = 1f / 256f;

	/// <summary>Returned when the island has no height map: the shipped <c>DAT_14550e26c</c>.</summary>
	public const float MissingMapHeight = -12f;

	/// <summary>
	/// Samples exactly as <c>0x141dd8730</c> does. <paramref name="x"/> and <paramref name="y"/> are
	/// world units, not nuggets and not grid indices.
	/// </summary>
	public static float GetHeight(CoarseHeightMap? map, float x, float y)
	{
		if (map == null || map.Width <= 0 || map.Height <= 0 || map.Samples == null || map.Samples.Length < map.Width * map.Height)
		{
			return MissingMapHeight;
		}
		// (int) truncation, not rounding: the recovered code is a plain cvttss2si on (2x + 0.5).
		int ix = (int)(TexelsPerWorldUnit * x + 0.5f);
		int iy = (int)(TexelsPerWorldUnit * y + 0.5f);
		ix = Math.Clamp(ix, 0, map.Width - 1);
		iy = Math.Clamp(iy, 0, map.Height - 1);
		float raw = map.Samples[iy * map.Width + ix];
		return raw * WorldUnitsPerRawStep;
	}

	/// <summary>
	/// The raw int16 the engine would read, before the 1/256 scale. Useful for comparing against
	/// mesh <c>heightRaw</c>, which is the same value offset by 32768.
	/// </summary>
	public static int GetRawSample(CoarseHeightMap? map, float x, float y)
	{
		if (map == null || map.Width <= 0 || map.Height <= 0 || map.Samples == null || map.Samples.Length < map.Width * map.Height)
		{
			return int.MinValue;
		}
		int ix = (int)(TexelsPerWorldUnit * x + 0.5f);
		int iy = (int)(TexelsPerWorldUnit * y + 0.5f);
		ix = Math.Clamp(ix, 0, map.Width - 1);
		iy = Math.Clamp(iy, 0, map.Height - 1);
		return (int)map.Samples[iy * map.Width + ix];
	}

	/// <summary>
	/// Faithful port of <c>rd3d::CTerrainIsland::GetHeightEx</c> at <c>0x141dd87c0</c> — the
	/// **bilinear** variant of the sampler, recovered from the disassembly because the decompiler
	/// lost the float expression (it showed two bare <c>FUN_144c0af48()</c> calls, which are
	/// <c>floorf</c>).
	///
	/// Recovered sequence:
	/// <code>
	///   XMM7 = 2x ; XMM6 = 2y                    // ADDSS XMM7,XMM7
	///   ix = (int)2x ; iy = (int)2y              // CVTTSS2SI
	///   fx = 2x - floorf(2x) ; fy = 2y - floorf(2y)   // CALL 0x144c0af48; SUBSS
	///   one = 1.0f                                // [0x14550d868]
	///   w00 = (1-fx)*fy ; w01 = (1-fx)*(1-fy) ; w10 = fy*fx ; w11 = (1-fy)*fx
	///   A,B,C,D = data[clamp(iy..iy+1)*w + clamp(ix..ix+1)]      // MOVSX word
	///   return (A*w00 + B*w01 + C*w10 + D*w11) * (1/256)          // [0x14550d480]
	/// </code>
	/// Indices are clamped **per corner**, not by clamping the base index, exactly as the
	/// disassembly's four <c>CMOVNS/CMOVL</c> pairs do.
	/// </summary>
	public static float GetHeightBilinear(CoarseHeightMap? map, float x, float y)
	{
		int raw = GetRawBilinear(map, x, y);
		return raw == int.MinValue ? MissingMapHeight : raw * WorldUnitsPerRawStep;
	}

	/// <summary>Raw bilinear sample (see <see cref="GetHeightBilinear"/>).</summary>
	public static int GetRawBilinear(CoarseHeightMap? map, float x, float y)
	{
		if (map == null || map.Width <= 0 || map.Height <= 0 || map.Samples == null || map.Samples.Length < map.Width * map.Height)
		{
			return int.MinValue;
		}
		float fx2 = TexelsPerWorldUnit * x;
		float fy2 = TexelsPerWorldUnit * y;
		int ix = (int)MathF.Floor(fx2);
		int iy = (int)MathF.Floor(fy2);
		float fx = fx2 - MathF.Floor(fx2);
		float fy = fy2 - MathF.Floor(fy2);
		int ix1 = Math.Clamp(ix + 1, 0, map.Width - 1);
		int iy1 = Math.Clamp(iy + 1, 0, map.Height - 1);
		int ix0 = Math.Clamp(ix, 0, map.Width - 1);
		int iy0 = Math.Clamp(iy, 0, map.Height - 1);
		float a = map.Samples[iy0 * map.Width + ix0];
		float b = map.Samples[iy0 * map.Width + ix1];
		float c = map.Samples[iy1 * map.Width + ix0];
		float d = map.Samples[iy1 * map.Width + ix1];
		float top = a + (b - a) * fx;
		float bottom = c + (d - c) * fx;
		return (int)MathF.Round(top + (bottom - top) * fy, MidpointRounding.AwayFromZero);
	}

	/// <summary>
	/// The size <c>CTerrainIsland</c> allocates for its height map, from the recovered
	/// <c>SerializeBinary</c> formula <c>(int)(cells * unitScale) * 2 + 1</c>.
	/// </summary>
	public static int MapSize(int cells, float unitScale)
	{
		return (int)((float)cells * unitScale) * 2 + 1;
	}
}
