using System.Numerics;
using IslandEditor.Core.Terrain;

namespace IslandEditor.Viewer;

/// <summary>
/// The terrain shading normal: the shipped <c>csComputeNormalMap</c> kernel evaluated over the island's
/// own <c>.ctt</c> height pages at page resolution (<see cref="TerrainHeightPages"/>), with the
/// <c>rd3d Terrain/CoarseHeightMap</c> gradient as the fallback where no page covers a point.
///
/// <para><b>Why a height-field normal at all.</b> The engine does not shade terrain with the mesh's
/// packed normal. <c>psTerrain</c> replaces <c>NormalWS</c> with a sample of <c>cNodeNormalMap</c>
/// (<c>data/shaders/include/terrain.fxh:857-886</c>), a BC5 page that <c>csComputeNormalMap</c> derives from
/// the height page (<c>data/shaders/fx/terrain_compress.fx:290-308</c>). The vertex normal survives only
/// as the backward-normal fix-up (<c>terrain.fxh:862-866</c>,
/// <c>lerp(nWS, vertexNormalWS, saturate(0.2 - dot))</c>), which this class does not apply.</para>
///
/// <para><b>The kernel is the shipped one, not a substitute.</b> <c>terrain_compress.fx:297-304</c>:</para>
/// <code>
/// float h0 = TEXELFETCH2D(cSrc1, coord,              0).r;
/// float hx = TEXELFETCH2D(cSrc2, coord + int2(1, 0), 0).r;
/// float hz = TEXELFETCH2D(cSrc3, coord + int2(0, 1), 0).r;
/// float3 dx = float3(1, (hx - h0) * cNormalScale, 0);
/// float3 dz = float3(0, (hz - h0) * cNormalScale, 1);
/// float3 n  = normalize(cross(dz, dx));            // == normalize(-(hx-h0)*S, 1, -(hz-h0)*S)
/// </code>
/// <para>
/// That is a <b>forward</b> difference of one texel, not a central difference. <c>cross(dz, dx)</c> is
/// expanded rather than called so the sign of each term is visible: the <c>y</c> term is exactly
/// <c>1</c>, so the normal can never point down and the lighting cannot invert.
/// </para>
///
/// <para><b>Which height field.</b> Two, in this order:</para>
/// <list type="number">
/// <item><b>Per-page <c>.ctt</c> height, at page resolution</b> — <see cref="TerrainHeightPages"/>, the
/// same source the engine's compute pass reads. On <c>moderate_3rdparty06_01</c> a level-0 page is 512
/// texels over 16 world units = <b>32 texels per world unit</b>, 16× the coarse field.</item>
/// <item><b><c>rd3d.data Terrain/CoarseHeightMap</c></b> — 2 texels per world unit
/// (<see cref="CoarseHeightSampler.TexelsPerWorldUnit"/>, the shipped <c>DAT_14550d700</c> = 0.5f), read
/// through the already-ported engine functions <c>CTerrainIsland::GetHeight</c> <c>0x141dd8730</c> /
/// <c>GetHeightEx</c> <c>0x141dd87c0</c> (<see cref="CoarseHeightSampler"/>,
/// <see cref="PropTerrainHeightField"/>). Used only where no page covers the point, and reported as a
/// <c>RenderOmission</c> when that happens.</item>
/// </list>
///
/// <para><b><c>cNormalScale</c> — now recovered.</b> The engine computes it as
/// <c>256.0f / ((1 &lt;&lt; mip) * UnitScale)</c>: the literal <c>256.0f</c> is at <c>0x14550de70</c>
/// (<c>0x141dd4867 MOVSS XMM0,[0x14550de70]</c>), the shift is <c>0x141dd4727/29 MOV EAX,1 / SHL EAX,CL</c>,
/// and <c>UnitScale</c> arrives from <c>island+0xb0</c> (<c>0x141dda52b MOVSS XMM3,[R14+0xb0]</c>),
/// divided at <c>0x141dd487a DIVSS</c> and stored at <c>0x141dd488e MOVSS [RSI+0x100]</c>. At mip 0
/// with <c>PageSize 512</c> over 16 world units that is <c>256 / 0.03125 = 8192</c> — arithmetically
/// the <c>256 · texelsPerWorldUnit</c> this class already used, but sourced from <c>UnitScale</c>.
/// (Previously reported as UNKNOWN; see <c>docs/anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md</c>.)</para>
/// </summary>
public sealed class TerrainNormalField
{
	/// <summary>
	/// World size of one coarse height-field texel: <c>1 / TexelsPerWorldUnit</c> = 0.5 world units. The
	/// page field's texel size comes from rd3d per level (<see cref="TerrainHeader.HeightPageTexelWorld"/>).
	/// </summary>
	public const float TexelWorldSize = 1f / CoarseHeightSampler.TexelsPerWorldUnit;

	/// <summary>The shipped coarse height field; <c>null</c> makes <see cref="TryCoarseNormal"/> fail.</summary>
	private readonly PropTerrainHeightField? _height;

	/// <summary>The shipped per-page height pages; <c>null</c> makes <see cref="TryPageNormal"/> fail.</summary>
	private readonly TerrainHeightPages? _pages;

	public TerrainNormalField(PropTerrainHeightField? height, TerrainHeightPages? pages)
	{
		_height = height;
		_pages = pages;
	}

	public PropTerrainHeightField? Height => _height;

	/// <summary>The decoded <c>.ctt</c> pages, or <c>null</c> when the island ships none that decode.</summary>
	public TerrainHeightPages? Pages => _pages;

	/// <summary>
	/// The normal at a world XZ: the page field first, the coarse field where no page covers the point.
	/// Returns <c>false</c> when neither has a sample there — the caller must then keep the vertex normal
	/// rather than substitute one.
	/// </summary>
	public bool TryNormal(float x, float z, out Vector3 normal)
	{
		return TryPageNormal(x, z, out normal) || TryCoarseNormal(x, z, out normal);
	}

	/// <summary>
	/// The <c>csComputeNormalMap</c> normal at page resolution. <c>false</c> means no shipped page covers
	/// this world XZ.
	/// </summary>
	public bool TryPageNormal(float x, float z, out Vector3 normal)
	{
		if (_pages != null)
		{
			return _pages.TryNormal(x, z, out normal);
		}
		normal = Vector3.UnitY;
		return false;
	}

	/// <summary>
	/// The <c>csComputeNormalMap</c> normal over the coarse height field, at its 2 texels per world unit.
	/// <c>false</c> means the field has no sample there.
	/// </summary>
	public bool TryCoarseNormal(float x, float z, out Vector3 normal)
	{
		normal = Vector3.UnitY;
		if (_height == null || !_height.TrySample(x, z, out float h0))
		{
			return false;
		}
		// One texel forward on each axis, the shader's coord + int2(1,0) / + int2(0,1). At the map
		// border the forward neighbour does not exist; the sampler clamps, so the gradient is 0 there,
		// which is what the GPU's clamped fetch does too.
		float hx = _height.TrySample(x + TexelWorldSize, z, out float sampleX) ? sampleX : h0;
		float hz = _height.TrySample(x, z + TexelWorldSize, out float sampleZ) ? sampleZ : h0;

		float slopeX = (hx - h0) * CoarseHeightSampler.TexelsPerWorldUnit;
		float slopeZ = (hz - h0) * CoarseHeightSampler.TexelsPerWorldUnit;
		Vector3 value = new(-slopeX, 1f, -slopeZ);
		normal = Vector3.Normalize(value);
		return true;
	}

	/// <summary>The <c>normalWS.y</c> the shipped <c>BlendTerrainGrit</c> slope factors use.</summary>
	public bool TryNormalY(float x, float z, out float normalY)
	{
		if (!TryNormal(x, z, out Vector3 normal))
		{
			normalY = 0f;
			return false;
		}
		normalY = normal.Y;
		return true;
	}
}
