using IslandEditor.Core.Logging;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>The once-per-run sky/atmosphere log lines.</summary>
internal sealed partial class SkyAtmosphere
{
	/// <summary>
	/// Diagnostic (<c>ISLAND_SCATTERING_BINARYCOLS=1</c>): uploads the binary slot pairing of the
	/// <c>cbScattering</c> scalar slots (the <c>CAmbientSettings+0xa0</c> offset correspondence of
	/// docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md §6.1) instead of the by-name column
	/// (<c>ScatteringIntensityGraph</c> / <c>ScatteringFallOffGraph</c>), so the two readings can be
	/// compared on one frame.
	///
	/// <para>
	/// The default is the BY-NAME column: it is the shipped key the register's own name states, while
	/// the binary column rests on the offset correspondence that §7 records as INFERRED. Measured on
	/// <c>colony01_l_06_river_01</c> at 1280x720, the binary column puts the document's
	/// <c>HorizonColor</c> (2.58, 3.18, 3.45) through 24 % extinction at 500 wu
	/// ((500 - 55.34) * 5.44e-4) and flattens the frame to a grey-blue; the by-name column keeps the
	/// game's deep water and saturated island. Both numbers stay printed, and the pairing stays a
	/// <c>RenderOmission</c>, whichever column runs.
	/// </para>
	/// </summary>
	public static readonly bool UseByNameColumn = !ViewerSwitches.ScatteringBinaryColumns;

	/// <summary>Prints the omissions this pass carries, once per run.</summary>
	public static void ReportOmissions(SkyAtmosphere atmosphere)
	{
		Console.WriteLine($"sky      {atmosphere.GlobalPath} at t = {atmosphere.Time:0.######} (local <Time>)");
		Console.WriteLine($"sky      cScatteringZenithColor  ({atmosphere.ZenithColor.X:0.####}, {atmosphere.ZenithColor.Y:0.####}, {atmosphere.ZenithColor.Z:0.####})  HorizonColor ({atmosphere.HorizonColor.X:0.####}, {atmosphere.HorizonColor.Y:0.####}, {atmosphere.HorizonColor.Z:0.####})  HorizonFalloff {atmosphere.HorizonFalloff.X:0.####}");

		// The four dwords the fill FUN_141da2ef0 writes from the active CAmbientSettings
		// (docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md §2-§5). Every line names the store.
		Console.WriteLine($"scattering cbScattering+0x2c cScatteringIntensity = (1 - state+0x7f0 * cbScattering+0x68) * state+0x7fc = {atmosphere.Intensity:0.######}  (state+0x7fc = DiffuseGraph(t).a * <ScatteringIntensityVariance>; store 0x141da34a3 MOVSS [RDI+0xfc],XMM7)");
		Console.WriteLine($"scattering cbScattering+0x50..0x58 cScatteringDistanceFalloff = max(state+0x804, 0.01) * (1, 0.9, 0.75) = ({atmosphere.DistanceFalloff.X:0.######}, {atmosphere.DistanceFalloff.Y:0.######}, {atmosphere.DistanceFalloff.Z:0.######})  (state+0x804 = ScatteringStartGraph(t).a * <ScatteringFallOffVariance>; stores 0x141da34ab/b3/bb)");
		Console.WriteLine($"scattering cbScattering+0x5c cScatteringStart = camera near + trunc(trunc(50 * (1 - clamp)) * state+0x7f0) = near + {atmosphere.StartOffset:0.######}  (state+0x7f0 = <SlopeScatteringFactor>; clamp = saturate(max(Rain + w, Snow + w)), stores 0x141da3315..0x141da34ca)");
		Console.WriteLine("scattering cbScattering+0x60 cScatteringFactor = 1 / (camera far - start - 5), or 0 when that is not positive (0x141da3361..0x141da3376, store 0x141da34d3 MOVSS [RDI+0x130],XMM6); both camera halves are the viewer's own projection and are recomputed every frame");
		if (!UseByNameColumn)
		{
			Console.WriteLine("scattering DIAGNOSTIC ISLAND_SCATTERING_BINARYCOLS=1: +0x2c/+0x50..0x58 are the binary offset pairing (CAmbientSettings+0xa0, INFERRED), not the by-name column - the A/B arm, not a rendering option");
		}
		Console.WriteLine($"scattering <SlopeScatteringFactor> {atmosphere.SlopeScatteringFactor?.ToString("0.######") ?? "absent"}  <Rain> {atmosphere.Rain?.ToString("0.######") ?? "absent"}  <Snow> {atmosphere.Snow?.ToString("0.######") ?? "absent"}  from {atmosphere.LocalPath} <Atmosphere>");
		if (atmosphere.SlopeScatteringFactor is null)
		{
			Log.NotFound("NF-ATMOSPHERE", "ambient.slopeScattering", $"<SlopeScatteringFactor> in {atmosphere.LocalPath}: state+0x7f0 is not read from this document, so the scale is 1.0 - the identity of that multiply - and whatever the engine's constructor default is for CAmbientSettings+0x750 is not modelled (the key ships in some documents and not others)");
		}
		if (atmosphere.Rain is null || atmosphere.Snow is null)
		{
			Log.NotFound("NF-ATMOSPHERE", "ambient.precipitation", $"<Rain> / <Snow> in {atmosphere.LocalPath}: the cScatteringStart clamp uses 0 - no precipitation - for the missing one(s); the engine's CAmbientSettings default for state+0xba4/+0xbac is not recovered");
		}
		Console.WriteLine("scattering <ScatteringStartVariance> feeds atmosphere+0x0c (AmbientGraph x variance), which none of the four dwords reads: the distance falloff pairs the START graph with <ScatteringFallOffVariance> (section 6.1), so a viewer that multiplied the start graph by the start variance would saturate nothing and lose the haze");

		// What stays INFERRED. The chain state+0x7f0/+0x7fc/+0x804 -> <SlopeScatteringFactor> /
		// <ScatteringIntensityVariance> / <ScatteringFallOffVariance> (and <Rain>/<Snow>) is the
		// +0xa0 offset correspondence of §6.1: no instruction transfers those fields, so the pairing
		// of a shipped key to a state offset rests on one constant for eight independent fields.
		Console.WriteLine($"RenderOmission  atmosphere: the state -> <Atmosphere> pairing behind cbScattering+0x2c/+0x50..0x58/+0x5c is INFERRED (CAmbientSettings+0xa0 offset correspondence, docs/anno1800/engine/SCATTERING-PRODUCERS.md section 6.1): the four scalar stores are confirmed instructions (0x141da34a3, 0x141da34ab/b3/bb, 0x141da34ca) but no instruction transfers the shipped keys into state+0x7f0/+0x7fc/+0x804/+0xba4/+0xbac, whose producer is NOT FOUND (section 7). Under the by-name pairing the same document gives intensity {atmosphere.IntensityByName:0.######} and falloff ({atmosphere.DistanceFalloffByName.X:0.######}, {atmosphere.DistanceFalloffByName.Y:0.######}, {atmosphere.DistanceFalloffByName.Z:0.######}); the binary runs the columns printed above");
		Console.WriteLine($"RenderOmission  atmosphere: cbScattering+0x68 (0x141da33a2 MULSS [RDI+0x138]) is NOT FOUND - no store anywhere in the 419,756,544 executable bytes overlaps it and the fill writes every other dword of the 0x70-byte block (section 4/7), so {ScatteringParameter68:0.######} is uploaded and cScatteringIntensity reduces to state+0x7fc");
		Console.WriteLine($"RenderOmission  atmosphere: the two weather terms the cScatteringStart clamp adds to <Rain>/<Snow> come from the wind/weather singleton *(0x1462bc7c8)+0xc and +0x8 (0x141da32e0 / 0x141da32f1 ADDSS), which is NOT FOUND in any shipped document and whose producer is not traced; {WeatherSingletonScalar:0.######} is added, i.e. the document's own precipitation");
		Console.WriteLine("RenderOmission  atmosphere: the render-context pair *(0x1462d7748+0x304) bit 10 AND NOT *(0x1462d7748+0x308) bit 10 (0x141da3342..0x141da335b) selects between the computed cScatteringStart and start = camera far, which forces cScatteringFactor 0; those two context fields are not recovered, the viewer takes the COMPUTED arm, and one live frame read in the opposite state (factor 0, docs/anno1800/engine/ENGINE-ATMOSPHERE-IMPL.md section 8). ISLAND_SCATTERING_LIVE_START=1 selects the engine's start = far arm for the A/B");
		Console.WriteLine("RenderOmission  atmosphere: the sun term uses cLgtDirectionUncapped, but the shipped lighting reads the named clamped register functions_lighting_base.fxh:1006 'lightDirWS = -cLgtDirection.xyz'; only the scattering path uses the Uncapped variant (functions_scattering.fxh:19). The producer of cLgtDirection is not recovered: two live sessions recorded different values at +0x130 for the same document ((0.1927, -0.6118, 0.7672) and (0.1173, -0.6254, 0.7714), docs/anno1800/audit/LIVE-READ-2026-11-06.md), and four reads over two documents show the azimuth follows the camera (view azimuth - 75.55 deg) when engine.ini RenderEngine.LightBoundToCamera = true; the viewer applies that measured rule (INFERRED, the engine function is not recovered) and otherwise keeps the document's vector");
		Console.WriteLine("atmosphere props run the shipped aerial perspective (prop_simple_pbr.fx:175 ComputeScattering, model_common.fxh:642 ApplyScattering) with this frame's cbScattering copied into the prop b1 block; the water surface runs water_ocean.fx:702 ApplyScattering on the same block; both are evaluated per pixel instead of per vertex");
		Console.WriteLine("sky      cbScattering packed as FUN_141da2ef0 does: colours powf(x, 2.2); horizon/distance falloff * (1, 0.9, 0.75), distance floored at 0.01; relative camera height = eye.y / far, factor 1/(h+1) (per frame)");
		Console.WriteLine($"sky      sun disc: SunEnabled {atmosphere.SunEnabled}, inner {SkyAtmosphere.EngineSunInnerAngle} rad, outer {SkyAtmosphere.EngineSunOuterAngle} rad, falloff {SkyAtmosphere.EngineSunFalloff} - the Atmosphere group ctor immediates (sub_14f901e30: 0x14f901f6e/0x14f901f78/0x14f901f82; no shipped tag sets them) -> cos outer {SkyAtmosphere.EngineSunCosOuterAngle}, factor {SkyAtmosphere.EngineSunFactor} by sub_141da2ef0");
		Console.WriteLine("RenderOmission  atmosphere: cDayNight / cTimeOfDay.yzw - their inputs (state+0x4cf8..+0x4d10, written before 0x141e95bc0 copies them) are not recovered; the time of day goes into cTimeOfDay.x and the neutral day identity (IsDay 1, day value 1, night 0) is uploaded");
		// The cloud box and the clear colour are SkyPass's to report: it prints the cube map it
		// actually bound (path, format, mips) or the RenderOmission that replaced it, and it states
		// that the pass covers every pixel. Nothing is printed here for either, so the log cannot
		// claim "not implemented" next to a bound sky box.
	}
}


