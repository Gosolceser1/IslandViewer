using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace IslandEditor.Viewer;

public sealed partial class TerrainHeightPages
{
	/// <summary>
	/// The engine's per-node normal page for one finest-level page, RGBA8, interior size only:
	/// FUN_141dd4610 lines 43-44 / 67 size the normal target to the stored grid minus 2 x border
	/// (verified 2026-11-06 in ghproj_claude). Each texel is terrain_compress.fx:290-308
	/// csComputeNormalMap over the csSynthesize heights: dx = (1, dh*s, 0), dz = (0, dh*s, 1),
	/// n = normalize(cross(dz, dx)), stored n.xzy * 0.5 + 0.5 (unpacked by functions_terrain.fxh:589-592
	/// UnpackTerrainNodeNormalMap = normalize(sample.xzy * 2 - 1)). s = 1 / texel world size, which is
	/// cNormalScale for world-unit heights. Returns null when the cell ships no finest-level page.
	/// </summary>
	public byte[]? BuildNormalPage(int x, int y)
	{
		if (!_byKey.TryGetValue((FinestLevel, x, y), out Page? page))
		{
			return null;
		}
		int interior = page.Width - 2 * page.Border;
		byte[] rgba = new byte[interior * interior * 4];
		float s = page.TexelsPerWorldUnit;
		// One cache fetch per page; world = h * 256 - 128 (UnpackTerrainHeightSample).
		float[] field = Synthesized(page);
		int width = page.Width;
		int last = page.Width - 1;
		float H(int i, int j) => field[Math.Min(j, last) * width + Math.Min(i, last)] * 256f - 128f;
		for (int j = 0; j < interior; j++)
		{
			int sj = page.Border + j;
			for (int i = 0; i < interior; i++)
			{
				int si = page.Border + i;
				float h0 = H(si, sj);
				float hx = H(si + 1, sj);
				float hz = H(si, sj + 1);
				Vector3 n = Vector3.Normalize(new Vector3(-(hx - h0) * s, 1f, -(hz - h0) * s));
				int o = (j * interior + i) * 4;
				rgba[o] = (byte)Math.Clamp((int)MathF.Round((n.X * 0.5f + 0.5f) * 255f), 0, 255);
				rgba[o + 1] = (byte)Math.Clamp((int)MathF.Round((n.Z * 0.5f + 0.5f) * 255f), 0, 255);
				rgba[o + 2] = (byte)Math.Clamp((int)MathF.Round((n.Y * 0.5f + 0.5f) * 255f), 0, 255);
				rgba[o + 3] = 255;
			}
		}
		return rgba;
	}

	/// <summary>
	/// The shipped-kernel normal at a world XZ, from the finest page that covers it. <c>false</c> means no
	/// page covers the point, and the caller must use the coarse field (or the vertex normal) there.
	/// </summary>
	public bool TryNormal(float x, float z, out Vector3 normal)
	{
		normal = Vector3.UnitY;
		if (!TryLocate(x, z, out Page? page, out int i, out int j))
		{
			return false;
		}
		// The stored grid carries HeightPageBorderTexels texels before the page and as many after it, so
		// every interior texel has the +1 neighbour terrain_compress.fx:298-299 fetches; only the
		// outermost stored texel clamps.
		//
		// Slope scale: the shipped uniform is cNormalScale = 256 / ((1<<mip) * UnitScale)
		// (0x141dd4867..0x141dd488e, 256.0f at 0x14550de70), where 256 is the normalisation of the
		// engine's height texture. This reconstruction returns WORLD heights, so the equivalent slope is
		// dh_world / texel_world = dh * TexelsPerWorldUnit. The two forms are equal only if that
		// normalisation is 256; the equivalence is INFERRED (the texture format in
		// CHeightPage::UploadPages 0x141dd41c0 was not read). docs/anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md.
		int i1 = Math.Min(i + 1, page.Width - 1);
		int j1 = Math.Min(j + 1, page.Height - 1);
		float h0 = page.WorldHeightAt(i, j);
		float hx = page.WorldHeightAt(i1, j);
		float hz = page.WorldHeightAt(i, j1);
		float texelsPerWorldUnit = page.TexelsPerWorldUnit;
		normal = Vector3.Normalize(new Vector3(-(hx - h0) * texelsPerWorldUnit, 1f, -(hz - h0) * texelsPerWorldUnit));
		return true;
	}

	/// <summary>
	/// The page covering a world XZ, its key and the page texel <c>(i,j)</c>. The per-page build pass
	/// uses this to bucket a mesh page's vertices by height page, so one field is resolved, used and
	/// released before the next is synthesized — the residency unit is the page, not the island.
	/// </summary>
	internal bool TryLocateKey(float x, float z, out HeightPageKey key, out int i, out int j)
	{
		key = default;
		if (!TryLocate(x, z, out Page? page, out i, out j))
		{
			return false;
		}
		key = new HeightPageKey(page.Level, page.X, page.Y);
		return true;
	}

	/// <summary>
	/// The height and the <c>csComputeNormalMap</c> normal at page texel <c>(i,j)</c> of the given
	/// page, reproducing exactly what <see cref="TryHeight"/> and <see cref="TryNormal"/> compute for a
	/// world XZ that lands on that texel: <c>world = field*256 - 128</c>
	/// (UnpackTerrainHeightSample, functions_terrain.fxh:207-211) and one forward texel on each axis
	/// (terrain_compress.fx:297-304). False means the page is not among the decoded pages.
	/// </summary>
	internal bool TrySample(in HeightPageKey key, int i, int j, out float height, out Vector3 normal)
	{
		height = 0f;
		normal = Vector3.UnitY;
		if (!_byKey.TryGetValue((key.Level, key.X, key.Y), out Page? page))
		{
			return false;
		}
		float[] field = Synthesized(page);
		int width = page.Width;
		int ii = Math.Clamp(i, 0, page.Width - 1);
		int jj = Math.Clamp(j, 0, page.Height - 1);
		int i1 = Math.Min(ii + 1, page.Width - 1);
		int j1 = Math.Min(jj + 1, page.Height - 1);
		float h0 = field[(jj * width) + ii] * 256f - 128f;
		float hx = field[(jj * width) + i1] * 256f - 128f;
		float hz = field[(j1 * width) + ii] * 256f - 128f;
		float texelsPerWorldUnit = page.TexelsPerWorldUnit;
		height = h0;
		normal = Vector3.Normalize(new Vector3(-(hx - h0) * texelsPerWorldUnit, 1f, -(hz - h0) * texelsPerWorldUnit));
		return true;
	}

	/// <summary>The reconstructed world height at a world XZ, from the finest page that covers it.</summary>
	public bool TryHeight(float x, float z, out float height)
	{
		height = 0f;
		if (!TryLocate(x, z, out Page? page, out int i, out int j))
		{
			return false;
		}
		height = page.WorldHeightAt(i, j);
		return true;
	}

	/// <summary>
	/// The page covering a world XZ and the page texel <c>(i,j)</c> the point falls in. Levels are tried
	/// finest first; the page's own footprint is <c>[x·span, (x+1)·span)</c>, so the border texels are
	/// never used to *select* a page — only as the forward neighbour inside one.
	/// </summary>
	private bool TryLocate(float x, float z, [NotNullWhen(true)] out Page? page, out int i, out int j)
	{
		page = null;
		i = 0;
		j = 0;
		if (!float.IsFinite(x) || !float.IsFinite(z))
		{
			return false;
		}
		for (int level = 0; level < _levels.Length; level++)
		{
			float span = _spans[level];
			if (span <= 0f)
			{
				continue;
			}
			int cellX = (int)MathF.Floor(x / span);
			int cellZ = (int)MathF.Floor(z / span);
			if (!_byKey.TryGetValue((_levels[level], cellX, cellZ), out Page? hit))
			{
				continue;
			}
			// Texel i sits at OriginX + (i − Border + 0.5)·Spacing, so invert that and take the nearest
			// texel — the same nearest-sample convention CTerrainIsland::GetHeight 0x141dd8730 uses
			// (ix = (int)(2x + 0.5f)).
			i = Math.Clamp((int)MathF.Round((x - hit.OriginX) / hit.Spacing + hit.Border - 0.5f), 0, hit.Width - 1);
			j = Math.Clamp((int)MathF.Round((z - hit.OriginZ) / hit.Spacing + hit.Border - 0.5f), 0, hit.Height - 1);
			page = hit;
			return true;
		}
		return false;
	}
}
