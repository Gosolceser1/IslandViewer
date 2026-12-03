using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using IslandEditor.Core.Games;
using IslandEditor.Core.Terrain;
using IslandEditor.Formats.FileDb;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>
/// The island's <b>per-page</b> terrain height pages
/// (<c>_gamedata/&lt;island&gt;/normalmaps/&lt;level&gt;/&lt;x&gt;x&lt;y&gt;.ctt</c>) as a world-space height/normal
/// field at <b>page resolution</b> — the resolution the engine's <c>csComputeNormalMap</c> pass works at.
///
/// <para><b>Why the pages and not the coarse map.</b> The engine does not shade terrain with the mesh
/// normal or with the <c>CoarseHeightMap</c> gradient: <c>psTerrain</c> replaces <c>NormalWS</c> with a
/// sample of <c>cNodeNormalMap</c> (<c>data/shaders/include/terrain.fxh:857-886</c>), a BC5 page that
/// <c>csComputeNormalMap</c> derives from the <c>.ctt</c> height page
/// (<c>data/shaders/fx/terrain_compress.fx:290-308</c>). The coarse map is 2 texels per world unit
/// (<see cref="CoarseHeightSampler.TexelsPerWorldUnit"/>, <c>DAT_14550d700</c> = 0.5f); a level-0 page
/// is 512 texels across 16 world units, i.e. 32 texels per world unit — 16× denser.</para>
///
/// <para><b>The page grid comes from rd3d.</b> Height page <c>(level, x, y)</c> covers
/// <c>[x·span, (x+1)·span)</c> with <c>span = PageSize · 2^level · UnitScale</c>
/// (<see cref="TerrainHeader.TintPageWorld"/>; height and tint pages share that grid — the shipped
/// <c>Terrain/AllNormalMapLevels</c> and <c>Terrain/TintMapLevels</c> flags declare
/// <c>GridWidth / (PageSize · 2^level)</c> cells per axis on all 301 installed islands,
/// <c>docs/anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md</c> §7), so one page texel is <c>2^level · UnitScale</c> world units wide.
/// Both numbers are read from the island's own <c>rd3d.data</c>; nothing here is a constant.</para>
///
/// <para><b>The texel grid of a page.</b> The finest stored grid is
/// <c>PageSize + 2 · HeightPageBorderTexels</c> samples square — 512 + 2·8 = 528 on
/// <c>moderate_3rdparty06_01</c> (<c>Terrain/PageSize</c> 512, <c>Terrain/HeightPageBorderTexels</c> 8;
/// all 63 pages decode to 528×528). The border is what the shipped kernel needs: it fetches
/// <c>coord + int2(1,0)</c> and <c>coord + int2(0,1)</c> (<c>terrain_compress.fx:298-299</c>), and the
/// pass's destination is exactly <c>(width − 2·border) × (height − 2·border)</c> = 512×512 —
/// <c>FUN_141dd4610</c> computes <c>uVar10 = (*(uint *)(param_3 + 0xac) &amp; 0xffff) + param_5 * -2</c>
/// and <c>uVar9 = (*(uint *)(param_3 + 0xac) &gt;&gt; 0x10) + param_5 * -2</c> with <c>param_5</c> the
/// border count (<c>Testings Anno 1800/RD3D-TERRAIN-DECOMPILED.txt</c>, <c>FUN_141dd4610</c> lines
/// 4995-4996) and binds <c>TerrainCompress.NormalTexBC5</c> at <c>uVar10 &gt;&gt; 2, uVar9 &gt;&gt; 2</c>
/// (line 5022). So stored texels <c>border … border+PageSize−1</c> are the page itself, and the 8 texels
/// on each side exist so every interior texel has the forward neighbour the kernel fetches.</para>
///
/// <para><b>The height stored in a page.</b> The document is a coarse <c>uint16</c> <c>Downsampled</c>
/// grid (66×66) plus three quantised <c>Deltas</c> bands (528², 264², 132²), each with its own
/// <c>ScaleFactor</c>/<c>QuantBits</c> (<see cref="HeightPageLevel"/> records the recovered arithmetic:
/// <c>CHeightPage::DeserializeCTT</c> <c>0x141dd11e0</c> turns each band into a
/// <c>(uint16)byte &lt;&lt; 8</c> page and keeps <c>ScaleFactor[3]</c>/<c>QuantBits[3]</c> at
/// <c>+0x70/+0x7c</c>). The height is the coarse grid plus every band, in 1/256 world units with
/// <c>32768</c> = world 0 — the same arithmetic as <see cref="HeightPageTerrain.Reconstruct"/>, which is
/// a <b>viewer-only</b> reconstruction (<c>docs/anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md</c> §"Retraction"): no recovered function
/// performs it. The engine uploads the bands as a 16-bit mip chain
/// (<c>CHeightPage::UploadPages</c> <c>0x141dd41c0</c>) and runs the normal kernel on the GPU. Measured
/// on this island against the shipped <c>CoarseHeightMap</c>, the reconstruction agrees to a mean 19.2
/// raw units (0.075 world units) on a level-0 page and 111.7 raw on the level-3 page (whose coarse grid
/// is 1.94 world units per texel); the finest band read alone as an absolute height is off by 23,258 raw
/// units, which is why the bands are summed and not used directly.</para>
///
/// <para><b>The interpolation is linear, and that is the engine's own filter.</b> Each stored grid is
/// upsampled bilinearly to the page grid rather than with the nearest-neighbour resample
/// <see cref="HeightPageTerrain.Reconstruct"/> uses: the 66×66 coarse grid on a 16 world-unit page is one
/// sample every 8 page texels, and a nearest resample turns that into 8-texel steps whose normal jumps
/// are far larger than the terrain's own slope. The engine samples height data with a linear clamp
/// sampler (<c>data/shaders/include/functions_terrain.fxh:216-224</c>, <c>cLinearClampSampler</c>), which
/// is the filter applied here.</para>
///
/// <para><b>The kernel is the shipped one.</b> At page texel <c>(i,j)</c>, with the page's own texel
/// size <c>t</c> world units and <c>texelsPerWorldUnit = 1/t</c>:
/// <code>
/// h0 = H(i, j);  hx = H(i+1, j);  hz = H(i, j+1)              // terrain_compress.fx:297-299
/// n  = normalize(-(hx-h0)·texelsPerWorldUnit, 1, -(hz-h0)·texelsPerWorldUnit)
/// </code>
/// which is <c>cross(dz, dx)</c> for <c>dx = (1, Δh·cNormalScale, 0)</c> and
/// <c>dz = (0, Δh·cNormalScale, 1)</c> (<c>terrain_compress.fx:300-304</c>). <c>cNormalScale</c>
/// converts a height delta into world units per texel, so it is <c>1/t</c> here — see
/// <see cref="TerrainNormalField"/> for the derivation from the shipped literal.</para>
///
/// <para><b>Page selection.</b> The shipped levels are nested LODs of the same island (level 0 ships 44
/// pages of 16 world units, level 3 one page covering the whole 128 world-unit island on
/// <c>moderate_3rdparty06_01</c>). A world XZ is taken from the <b>finest</b> level that ships a page
/// covering it, so the field is as dense as the island's own pages allow; where no page covers a point
/// the caller falls back to the coarse map for that point only.</para>
///
/// <para><b>Measured on <c>moderate_3rdparty06_01</c>.</b> 63 pages decode (level 0: 44, 1: 14, 2: 4,
/// 3: 1) = 17,563,392 texels; the field reaches 32 texels/WS at level 0 against the coarse map's 2. On a
/// 1 world-unit grid over the whole island the reconstructed height agrees with the shipped
/// <c>CoarseHeightMap</c> to a mean 0.0304 world units (max 4.655, at a cliff edge), and every sample in
/// <c>[0,128)²</c> is covered by a page — the 22 declared page cells the island does not ship are all
/// covered by a coarser level. One consequence of the shipped quantisation that the caller reports: the
/// finest band's step is <c>ScaleFactor / 2^QuantBits</c> = 32 raw = <b>0.125 world units</b>, four times
/// the 0.03125 WS page texel, so a one-step difference between adjacent page texels already is a 4:1
/// slope — the page field is a staircase at its own texel scale, which is exactly the scale the shipped
/// kernel differentiates.</para>
/// </summary>
public sealed partial class TerrainHeightPages
{
	private readonly List<Page> _pages;
	private readonly Dictionary<(int Level, int X, int Y), Page> _byKey;
	private readonly int[] _levels;
	private readonly float[] _spans;
	private readonly int[] _pagesPerLevel;

	private TerrainHeightPages(List<Page> pages, int[] levels, float[] spans, int[] pagesPerLevel, List<string> missing, int missingCount, List<string> errors)
	{
		_pages = pages;
		foreach (Page page in pages)
		{
			page.Owner = this;
		}
		_byKey = pages.ToDictionary(page => (page.Level, page.X, page.Y));
		_levels = levels;
		_spans = spans;
		_pagesPerLevel = pagesPerLevel;
		MissingPages = missing;
		MissingPageCount = missingCount;
		LoadErrors = errors;
		TexelCount = pages.Sum(page => (long)page.Width * page.Height);
		FinestLevel = levels.Length == 0 ? -1 : levels[0];
		FinestTexelsPerWorldUnit = pages.Count == 0 ? 0f : pages.Max(page => page.TexelsPerWorldUnit);
	}

	/// <summary>Pages that decoded and are usable, across every shipped level.</summary>
	public int Count => _pages.Count;

	/// <summary>The finest level's page cells (x, y) and world span; the per-pixel normal pages stream these.</summary>
	public IReadOnlyList<(int X, int Y)> FinestPageCells =>
		_pages.Where(page => page.Level == FinestLevel).Select(page => (page.X, page.Y)).ToList();

	/// <summary>World span of one finest-level page (<c>x * span</c> is its origin).</summary>
	public float FinestPageSpan => _pages.Where(page => page.Level == FinestLevel).Select(page => page.Spacing * (page.Width - 2 * page.Border)).FirstOrDefault();

	/// <summary>Interior texel edge of a finest-level page (the stored grid minus both borders).</summary>
	public int FinestPageInterior => _pages.Where(page => page.Level == FinestLevel).Select(page => page.Width - 2 * page.Border).FirstOrDefault();


	/// <summary>Distinct LOD levels among the usable pages, finest first.</summary>
	public int LevelCount => _levels.Length;

	/// <summary>Sum of the stored texel counts of every usable page's finest grid.</summary>
	public long TexelCount { get; }

	/// <summary>Finest LOD level that ships a usable page (−1 when none did).</summary>
	public int FinestLevel { get; }

	/// <summary>
	/// The densest resolution the pages reach, <c>1 / (2^level · UnitScale)</c> texels per world unit.
	/// Compare <see cref="CoarseHeightSampler.TexelsPerWorldUnit"/> for the coarse map it replaces.
	/// </summary>
	public float FinestTexelsPerWorldUnit { get; }

	/// <summary>
	/// Page paths the rd3d page grid declares but the island does not ship (within the levels that do
	/// ship pages), capped for the log. Each one is a region this field cannot cover at that level.
	/// </summary>
	public IReadOnlyList<string> MissingPages { get; }

	/// <summary>How many declared page cells have no page, including the ones not named in
	/// <see cref="MissingPages"/>.</summary>
	public int MissingPageCount { get; }

	/// <summary>Pages that were shipped but could not be decoded or did not match the rd3d grid.</summary>
	public IReadOnlyList<string> LoadErrors { get; }

	/// <summary>Measured description for the loader log: pages per level, texels, achieved density.</summary>
	public string Describe()
	{
		string levels = string.Join(", ", _levels.Select((level, index) => $"level {level}: {_pagesPerLevel[index]}"));
		return string.Create(CultureInfo.InvariantCulture,
			$"{Count} page(s) ({levels})  {TexelCount:N0} texel(s)  {FinestTexelsPerWorldUnit:0.##} texel(s)/WS at level {FinestLevel} (coarse field: {CoarseHeightSampler.TexelsPerWorldUnit})");
	}
}
