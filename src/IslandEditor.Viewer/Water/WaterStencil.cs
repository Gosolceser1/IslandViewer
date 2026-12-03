using IslandEditor.Core.Games;
using Vortice.Direct3D12;

namespace IslandEditor.Viewer;

/// <summary>
/// One game's water stencil scheme, as the shipped water shaders' own state blocks and the captured PSOs
/// state it. Every value is a stencil bit number, not a mask shift; the two games do not share the bits
/// (1800 uses 1/4, 117 uses 1/2/8), so a shared constant would silently test the wrong bit on one game.
///
/// <para>
/// 1800 values: the viewer's water pass was built from its captures and shipped shaders —
/// <c>WATER_STENCIL_REF</c> 4, <c>WATER_CUTOUT_STENCIL_REF</c> 1, ocean ref 5, <c>sbInlandWater</c>
/// ALWAYS ref 4 mask 0xFF, <c>sbInlandWaterClearDepthOnOcean</c> EQUAL ref 4 mask 4, <c>sbWaterFFT</c>
/// NOT_EQUAL mask 1 ref 5, ZFunc LESS.
/// </para>
/// <para>
/// 117 values, from <c>data/shaders/fx/water_inland_water.fx</c> (state blocks: <c>ZFunc ALWAYS</c>,
/// <c>StencilFunc EQUAL</c> / <c>NOT_EQUAL</c>, <c>StencilRef = INLAND_WATER_CUTOUT_STENCIL_REF |
/// WATER_STENCIL_REF</c>, <c>StencilMask = INLAND_WATER_CUTOUT_STENCIL_REF</c>,
/// <c>StencilWriteMask = WATER_STENCIL_REF</c>) and frame f12088's captured PSOs: ocean 3897/3900
/// (NOT_EQUAL ref 9, read 1, write 8, REPLACE, ZFunc GREATER), inland cutout 4033 (EQUAL ref 8, read 8,
/// ZFunc ALWAYS, ZWrite TRUE), inland surface 4030/4071 (NOT_EQUAL ref 10, read 2, write 8, REPLACE,
/// ZFunc GREATER). So <c>WATER_STENCIL_REF</c> = 8, <c>OCEAN_CUTOUT_STENCIL_REF</c> = 1,
/// <c>INLAND_WATER_CUTOUT_STENCIL_REF</c> = 2, ocean ref 9, surface ref 10.
/// </para>
/// </summary>
public sealed record WaterStencil(
	/// <summary>The bit the water surface writes (<c>WATER_STENCIL_REF</c>).</summary>
	int WaterRef,
	/// <summary>The bit the ocean's cut-out test reads (<c>WATER_CUTOUT_STENCIL_REF</c>).</summary>
	int OceanCutoutRef,
	/// <summary>The ocean draw's per-draw stencil reference (cut-out bit | water bit).</summary>
	int OceanRef,
	/// <summary>The river/lake surface's per-draw stencil reference (inland cut-out bit | water bit).</summary>
	int SurfaceRef,
	/// <summary>The surface's stencil read mask: the inland cut-out bit it must see cleared.</summary>
	int SurfaceReadMask,
	/// <summary>The surface's stencil write mask: the water bit it sets.</summary>
	int SurfaceWriteMask,
	/// <summary>The surface's stencil comparison (1800 ALWAYS, 117 NOT_EQUAL: a cut-out pixel is not water).</summary>
	ComparisonFunction SurfaceFunc,
	/// <summary>
	/// The surface's depth comparison in <b>this viewer's</b> convention (LESS for both games). The 117
	/// capture says GREATER because the 117 engine is reversed-Z (trunk <c>docs/anno117/ENGINE.md:591</c>:
	/// projection reversed-Z, infinite far, <c>depth = near / z_view</c>), while the viewer's frame depth
	/// is standard-Z (cleared to 1.0; the 1800 path has always used LESS). The equivalent test here is
	/// therefore LESS; using the captured GREATER made the sea draw over the island.
	/// </summary>
	ComparisonFunction SurfaceDepthFunc,
	/// <summary>The ocean's stencil comparison (NOT_EQUAL both games).</summary>
	ComparisonFunction OceanFunc,
	/// <summary>The ocean's depth comparison in this viewer's standard-Z frame (LESS for both games; the 117 capture's GREATER is the engine's reversed-Z projection, trunk ENGINE.md:591).</summary>
	ComparisonFunction OceanDepthFunc)
{
	/// <summary>
	/// Anno 1800: <c>WATER_STENCIL_REF</c> 4, <c>WATER_CUTOUT_STENCIL_REF</c> 1, ocean ref 5. The values
	/// the viewer's water pass has carried since it was built from 1800 captures; kept identical so the
	/// 1800 path does not move.
	/// </summary>
	public static WaterStencil Anno1800 { get; } = new(
		WaterRef: 4,
		OceanCutoutRef: 1,
		OceanRef: 5,
		SurfaceRef: 4,
		SurfaceReadMask: 0xFF,
		SurfaceWriteMask: 4,
		SurfaceFunc: ComparisonFunction.Always,
		SurfaceDepthFunc: ComparisonFunction.Less,
		OceanFunc: ComparisonFunction.NotEqual,
		OceanDepthFunc: ComparisonFunction.Less);

	/// <summary>
	/// Anno 117: <c>WATER_STENCIL_REF</c> 8, <c>OCEAN_CUTOUT_STENCIL_REF</c> 1,
	/// <c>INLAND_WATER_CUTOUT_STENCIL_REF</c> 2, ocean ref 9, surface ref 10. Captured PSOs and the
	/// shipped inland state blocks; see the type doc for the evidence.
	/// </summary>
	public static WaterStencil Anno117 { get; } = new(
		WaterRef: 8,
		OceanCutoutRef: 1,
		OceanRef: 9,
		SurfaceRef: 10,
		SurfaceReadMask: 2,
		SurfaceWriteMask: 8,
		SurfaceFunc: ComparisonFunction.NotEqual,
		SurfaceDepthFunc: ComparisonFunction.Less,
		OceanFunc: ComparisonFunction.NotEqual,
		OceanDepthFunc: ComparisonFunction.Less);

	/// <summary>The scheme of <paramref name="game"/>; 1800 for anything that is not 117.</summary>
	public static WaterStencil For(GameId game) => game == GameId.Anno117 ? Anno117 : Shipped1800 ?? Anno1800;

	/// <summary>The 1800 scheme read from the shipped <c>defines.fxh</c> by <see cref="LoadShipped"/>; null until then or when unreadable.</summary>
	private static WaterStencil? Shipped1800;

	/// <summary>
	/// Reads <c>WATER_CUTOUT_STENCIL_REF</c> and <c>WATER_STENCIL_REF</c> from the shipped
	/// <c>data/shaders/include/defines.fxh</c> (1800: lines 71/73) and builds the 1800 scheme from them: the ocean ref is
	/// cut-out | water (<c>water_ocean.fx</c> sbWaterFFT <c>StencilRef = WATER_CUTOUT_STENCIL_REF | WATER_STENCIL_REF</c>), the
	/// inland surface ref and write mask are the water bit. A missing file or define is NOT FOUND and the captured scheme stays.
	/// </summary>
	public static void LoadShipped(Func<string, byte[]?>? reader)
	{
		byte[]? bytes = reader?.Invoke("data/shaders/include/defines.fxh");
		string? text = bytes == null ? null : System.Text.Encoding.UTF8.GetString(bytes);
		int? Define(string name)
		{
			System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(text ?? "",
				@"#define\s+" + name + @"\s+\(?\s*(0[xX][0-9a-fA-F]+|\d+)", System.Text.RegularExpressions.RegexOptions.CultureInvariant);
			if (!m.Success) { return null; }
			string v = m.Groups[1].Value;
			return v.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? Convert.ToInt32(v[2..], 16) : int.Parse(v, System.Globalization.CultureInfo.InvariantCulture);
		}
		if (Define("WATER_STENCIL_REF") is not int water || Define("WATER_CUTOUT_STENCIL_REF") is not int cutout)
		{
			IslandEditor.Core.Logging.Log.NotFound("NF-WATER-STENCIL", "water.stencil.defines",
				$"WATER_STENCIL_REF / WATER_CUTOUT_STENCIL_REF in data/shaders/include/defines.fxh ({(text == null ? "file not readable" : "define absent")}); the 1800 water stencil keeps the captured scheme (water 4, cut-out 1, ocean 5)");
			return;
		}
		Shipped1800 = Anno1800 with { WaterRef = water, OceanCutoutRef = cutout, OceanRef = cutout | water, SurfaceRef = water, SurfaceWriteMask = water };
		Console.WriteLine($"water    stencil: WATER_STENCIL_REF {water}, WATER_CUTOUT_STENCIL_REF {cutout}, ocean ref {cutout | water} read from the shipped defines.fxh");
	}
}
