using IslandEditor.Sequence;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

public sealed partial class PropScene
{
	/// <summary>
	/// The values one placement pass reports. The property names are the resolution loop's local
	/// names on purpose: the report body moved here verbatim, so no log line or expression had to be
	/// rewritten during the split. Private DTO; it is built once and never mutated.
	/// </summary>
	private sealed class PlacementReport
	{
		public required List<IslandPlacementInstance> placementInstances { get; init; }
		public required int placementModels { get; init; }
		public required int placementDrawn { get; init; }
		public required List<string> placementNotDrawable { get; init; }
		public required List<string> placementMissing { get; init; }
		public required List<string> placementMissingFiles { get; init; }
		public required List<string> placementUnresolved { get; init; }
		public required List<string> placementWaterfalls { get; init; }
		public required int splitDrawModels { get; init; }
		public required long splitExtraDrawInstances { get; init; }
		public required HashSet<string> splitMeshPaths { get; init; }
		public required int diffuseBound { get; init; }
		public required int placementDiffuseMissing { get; init; }
		public required int diffuseDisabled { get; init; }
		public required int diffuseUnnamed { get; init; }
		public required int normalBound { get; init; }
		public required int metallicDeclared { get; init; }
		public required int placementMetallicResolved { get; init; }
		public required int placementMetallicMissing { get; init; }
		public required int placementMetallicNoKey { get; init; }
		public required int placementTerrainDiffuseResolved { get; init; }
		public required int placementTerrainDiffuseMissing { get; init; }
		public required int placementTerrainDiffuseNoKey { get; init; }
		public required int placementTerrainNormalResolved { get; init; }
		public required int placementTerrainNormalMissing { get; init; }
		public required int placementTerrainNormalNoKey { get; init; }
		public required int propParts { get; init; }
		public required int propPlacements { get; init; }
		public required HashSet<string> propConfigs { get; init; }
		public required long scaledDrawInstances { get; init; }
		public required HashSet<string> scaledPartKeys { get; init; }
		public required int cutoutModels { get; init; }
		public required int cutoutPlacements { get; init; }
		public required HashSet<string> cutoutConfigs { get; init; }
		public required int invisibleModels { get; init; }
		public required int invisiblePlacements { get; init; }
		public required HashSet<string> invisibleConfigs { get; init; }
		public required int untexturableModels { get; init; }
		public required int untexturedModels { get; init; }
		public required int placementPropsWithoutMaterial { get; init; }
		public required int authoredAlphaRefs { get; init; }

		public void Write(IslandScene scene)
		{
		int placementNotDrawableCount = placementNotDrawable.Distinct(StringComparer.Ordinal).Count();
		int placementMissingCount = placementMissing.Concat(placementMissingFiles).Distinct(StringComparer.Ordinal).Count();
		// A shipped .cfg can name a texture under the game's own test_data/ dev tree (e.g.
		// data/eoy21/.../mining_01_coal_heap_big.cfg -> test_data/graphics/dummy/carsten/...psd).
		// That is a dev placeholder path, not a session asset: it is classified as RO-DEV-PLACEHOLDER
		// instead of counting as an unresolved reference (AGENTS.md's allowed dev/test placeholder).
		static bool IsDevPlaceholder(string line) =>
			line.StartsWith("test_data/", StringComparison.OrdinalIgnoreCase)
			|| line.Contains("/dummy/", StringComparison.OrdinalIgnoreCase);
		List<string> devPlaceholders = [.. placementUnresolved.Where(IsDevPlaceholder).Distinct(StringComparer.Ordinal)];
		List<string> unresolvedRefs = [.. placementUnresolved.Where(line => !IsDevPlaceholder(line)).Distinct(StringComparer.Ordinal)];
		Console.WriteLine($"placement {placementInstances.Count:N0} resolved instance(s) -> {placementModels:N0} GPU mesh(es), {placementDrawn:N0} draw instance(s), {placementNotDrawableCount:N0} non-drawable placement(s), {placementMissingCount:N0} named-file(s) not shipped, {unresolvedRefs.Count:N0} placement unresolved reference(s), {scene.PropUnresolved.Count:N0} prop resource(s) NOT FOUND (printed below)");
		if (placementMissingCount > 0)
		{
			Console.WriteLine($"RenderOmission  placement named-file not shipped: {placementMissingCount} path(s) named by the shipped .cfg/.prp documents are not in this data source (a stale path or an unshipped LOD); the engine's LOD-sibling rule is not recovered (docs/anno1800/island/PROP-MODELS.md open question 7), so no other file is substituted and those models are not drawn");
			foreach (string line in placementMissing.Concat(placementMissingFiles).Distinct(StringComparer.Ordinal))
			{
				Console.WriteLine($"           {line}");
			}
		}
		if (splitDrawModels > 0)
		{
			Console.WriteLine($"placement per-instance materials: {splitMeshPaths.Count} .rdm mesh(es) carry 2+ meshInfo instances with differing material indices (meshInfo+0x08) and were split into {splitDrawModels} draw model(s) — one per instance material, each over its own index slice — adding {splitExtraDrawInstances:N0} draw instance(s); every other mesh keeps one draw model and its draw instance count is unchanged");
		}
		Console.WriteLine($"placement .cfg material: {diffuseBound} mesh(es) bound their own <cModelDiffTex> (_0.dds), {placementDiffuseMissing} cModelDiffTex NOT FOUND, {diffuseDisabled} with DIFFUSE_ENABLED=0 (the model shader's (0.5,0.5,0.5,1) constant), {normalBound} bound <cModelNormalTex>");
		Console.WriteLine($"placement terrain material: cPropTerrainDiffuseTex {placementTerrainDiffuseResolved} resolved / {placementTerrainDiffuseMissing} NOT FOUND / {placementTerrainDiffuseNoKey} no key, cPropTerrainNormalTex {placementTerrainNormalResolved} resolved / {placementTerrainNormalMissing} NOT FOUND / {placementTerrainNormalNoKey} no key; a placed Terrain .prp engages the tri-planar material only when both resolve and its diffuse binds (prop_terrain.fx:112-118,416-491)");
		if (TextureMisses.Count > 0)
		{
			Console.WriteLine(
				$"RenderOmission  material textures the engine resolver does not open: {TextureMisses.Count} request(s) " +
				"(Anno 1800: Fallback = neither the file nor its _0.dds slice ships, the engine binds its fallback texture G+0x70 whose path is not decoded; " +
				"Rejected = the name is a _0/_1/_2.dds slice; Anno 117: NotTraced lookup found nothing). The viewer binds no texture for them");
			foreach (string line in TextureMisses.Distinct().Take(40))
			{
				Console.WriteLine($"           {line}");
			}
		}
		Console.WriteLine($"placement PROPCONTAINER: {propParts:N0} PROP mesh draw(s) from {propConfigs.Count} config(s) use the container's shipped <Position>/<Rotation>/<Scale> inside {propPlacements:N0} placement(s)");
		Console.WriteLine($"placement repeated sibling PROPs: {PlacementGraphic.RepeatedSiblingProps:N0} PROP node(s) name a file their config already lists (each is its own instance at its own transform; before 2026-11-07 a whole-placement visited set dropped them){(PlacementGraphic.RepeatedSiblingExample is { } ex ? " - e.g. " + ex : "")}");
		Console.WriteLine($"placement scale: {scaledDrawInstances:N0} draw instance(s) apply a shipped non-unit <Scale> from {scaledPartKeys.Count:N0} distinct part transform(s) (MODEL <Transformer>/ORIENTATION_TRANSFORM and PROPCONTAINER PROP <Scale.x/y/z>); every other part draws at (1,1,1)");
		Console.WriteLine($"placement cutout volumes: {cutoutModels} MODEL(s) in {cutoutConfigs.Count} .cfg file(s) ({cutoutPlacements} placement instance(s)) declare <CUT_OUT_WATER>1</CUT_OUT_WATER> or <CUT_OUT_TERRAIN>1</CUT_OUT_TERRAIN>; they are not surfaces and are handed to the cutout pass (technique CutOut, Dx12Viewer.Cutout), which reports what it draws and refuses");
		if (invisibleModels > 0)
		{
			Console.WriteLine($"RenderOmission  placement start-invisible models: {invisibleModels} MODEL part(s) in {invisibleConfigs.Count} .cfg file(s) ({invisiblePlacements} placement instance(s)) carry a <Transformer><ConfigType>COLOR_TRANSFORM</ConfigType> with <StartInvisible>1</StartInvisible> or an ApplyAlways state at <Color.a>0</Color.a> (e.g. 3rd_party_06_platform_trim_complete_01.cfg's 21.838-scaled mining-blocker decal); the engine does not draw them until a runtime sequence fades them in, which the viewer does not simulate, so they are not drawn");
		}
		if (untexturableModels > 0)
		{
			Console.WriteLine($"RenderOmission  placement meshes without a UV semantic: {untexturableModels} MODEL mesh(es) decode to a position-only format (P4h), so every vertex would carry UV (0,0) and the surface would sample a single texel; not drawn");
		}
		if (diffuseUnnamed > 0)
		{
			Console.WriteLine($"RenderOmission  placement unnamed diffuse: {diffuseUnnamed} MODEL material(s) set DIFFUSE_ENABLED=1 but name no <cModelDiffTex> (the shipped resident configs do this); the white 1x1 default is bound without the shader's (0.5,0.5,0.5,1) constant, because what the engine binds for a declared-but-unnamed texture is not recoverable from the shipped files");
		}
		if (placementPropsWithoutMaterial > 0)
		{
			Console.WriteLine($"RenderOmission  placement prop without a material: {placementPropsWithoutMaterial} .prp part(s) declare no <Material>; the neutral white record is bound, as the PropGrid path does");
		}
		if (untexturedModels > 0)
		{
			Console.WriteLine($"RenderOmission  placement untextured MODEL(s): {untexturedModels} MODEL mesh(es) bind a MATERIAL that declares no texture key at all (no cModelDiffTex/cModelNormalTex/cModelMetallicTex, only cDiffuseColor/cGlossinessFactor/cMetallicLowPoly/cGlow — the shipped 1x1_ground_decal_01 'mining blocker' MODEL is one, at <Scale>21.838</Scale>); nothing shipped says what to sample, so they are not drawn");
		}
		if (metallicDeclared > 0 || placementMetallicNoKey > 0)
		{
			Console.WriteLine($"props    metallic/AO: {metallicDeclared} draw model(s) with METALLIC_TEX_ENABLED and a path: {placementMetallicResolved} resolved, {placementMetallicMissing} NOT FOUND; {placementMetallicNoKey} enabled with no cModelMetallicTex. A resolved map samples cModelMetallicTex (R metallic, A AO) as the compiled psProp does (03_psProp.asm:361-386,495-545)");
		}
		if (PropDescriptor.MaterialsWithoutAlphaRef > 0)
		{
			Console.WriteLine($"RenderOmission  prop alpha reference: {PropDescriptor.MaterialsWithoutAlphaRef} .prp MATERIAL read(s) declare no <cAlphaRef>; the neutral 0 (no clip) is stored, the effects' annotation default 0.3 (prop_plant.fx:125-131) is not applied");
		}
		if (ObjectConfig.AbsentTransformNodes > 0)
		{
			Console.WriteLine($"RenderOmission  placement transform: {ObjectConfig.AbsentTransformNodes} .cfg transform group(s) (PROP node, ORIENTATION_TRANSFORM position/rotation or scale, decal extents) omit a component; the identity (position 0, rotation (0,0,0,1), scale 1, extents 0) is used, the engine's own default is not recovered");
		}
		if (authoredAlphaRefs > 0)
		{
			Console.WriteLine($"RenderOmission  placement alpha reference: {authoredAlphaRefs} .cfg MATERIAL(s) author a <cAlphaRef> other than the shader's 0.3; the model material shader clips against the hardcoded #define ALPHA_REF 0.3 (include/model_materials.fxh:39) and no shipped model effect reads cAlphaRef, so 0.3 is used and the authored value is not honoured");
		}
		Console.WriteLine("props    model glow (model family only): FixBC7GlowArtifacts(normal.b) * GammaToLinear(cEmissiveColor) * cGlowBrightness added, base colour * (1 - glow) (model_common.fxh:428-430,466,516-528; functions_lighting_base.fxh:178,283); GLOW_ENABLED from the .cfg/.prp MATERIAL (absent = the material's shader has no glow define: off), cEmissiveColor from the MATERIAL, and the effect's declared default 2.0 only when GLOW_ENABLED is set and the colour is absent (model_materials.fxh:269-286). A Plant or Terrain prop never glows: prop_plant.fx:607 and prop_terrain.fx pass Glow = (0,0,0,0), so a Plant MATERIAL's <GLOW_ENABLED>/<cEmissiveColor> (5 of the 335 shipped vegetation material configurations carry both) has no consumer");
		Console.WriteLine("RenderOmission  placement night glow: NIGHT_GLOW_ENABLED / cNightGlowMap (model_common.fxh:470-512) depends on cDayNight and cTimeOfDay.yzw, whose inputs are not recovered");
		Console.WriteLine("RenderOmission  placement shading: the Direction->yaw axis/sign is inferred from the single scalar field the document carries, and a .cfg MODEL's PARALLAX_MAPPING_ENABLED / SELF_SHADOWING_ENABLED / WIND_RIPPLES_ENABLED are not applied");
		if (placementNotDrawable.Count > 0)
		{
			// The shipped asset/config for these declares no mesh, so the viewer draws nothing there.
			// It is an omission with evidence, not a resolution failure.
			Console.WriteLine($"RenderOmission  placement: {placementNotDrawable.Distinct(StringComparer.Ordinal).Count():N0} placement(s) name no drawable mesh in the shipped documents (audio spots, light-only and particle-only configs) and are not drawn.");
			foreach (string line in placementNotDrawable.Distinct(StringComparer.Ordinal))
			{
				Console.WriteLine($"           {line}");
			}
		}
		// Waterfalls are placed as asset GUIDs (VisualObject/VisualSoundEmitter/AudioSpots), so they
		// only become visible here, after assets.xml is resolved. They are effect objects with no
		// mesh (the .cfg drives .rdp particle streams), so they land in the non-drawable list above;
		// name the placements explicitly instead of leaving them inside a generic count.
		if (placementWaterfalls.Count > 0)
		{
			// A waterfall is one visual effect object per fall plus top/stream/bottom AudioSpots. The
			// spots are sound-only (the audio path is already reported as RO-AUDIO); counting them as
			// undrawn geometry overstated the omission.
			int visualWaterfalls = placementWaterfalls.Count(line =>
				line.Contains("[VisualObject]", StringComparison.Ordinal) || line.Contains("[VisualSoundEmitter]", StringComparison.Ordinal));
			int audioWaterfallSpots = placementWaterfalls.Count - visualWaterfalls;
			IEnumerable<string> visualSamples = placementWaterfalls
				.Where(line => line.Contains("[VisualObject]", StringComparison.Ordinal) || line.Contains("[VisualSoundEmitter]", StringComparison.Ordinal))
				.Distinct(StringComparer.Ordinal)
				.Take(4);
			Console.WriteLine($"water    waterfalls: {visualWaterfalls} visual effect object(s), {audioWaterfallSpots} audio spot(s){(visualWaterfalls > 0 ? "; first: " + string.Join("; ", visualSamples) : "")}");
			if (visualWaterfalls > 0)
			{
				Log.Info("water.waterfalls",
					$"water: {visualWaterfalls} placed waterfall effect object(s) resolve to the shipped effect documents (data/graphics/effects/water/waterfall_*.cfg with .rdp particle streams); the waterfall pass (Passes/WaterfallPass.cs) draws them - see water.waterfalls.draw for the emitter/stream count; {audioWaterfallSpots} audio spot(s) are sound-only and covered by RO-AUDIO");
			}
		}
		foreach (string line in unresolvedRefs)
		{
			Console.WriteLine($"NOT FOUND  placement {line}");
		}
		if (devPlaceholders.Count > 0)
		{
			Log.Omission("RO-DEV-PLACEHOLDER", "placement.dev-placeholder",
				$"placement: {devPlaceholders.Count} reference(s) name a texture under the shipped test_data/ dev tree (a dev placeholder path, not a session asset); no texture is substituted and the material keeps its neutral value: {string.Join("; ", devPlaceholders)}");
		}
		}
	}
}
