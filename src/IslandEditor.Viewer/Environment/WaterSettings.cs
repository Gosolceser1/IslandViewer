using System.Globalization;
using System.Numerics;
using IslandEditor.Core.Games;
using IslandEditor.Formats.FileDb;
using IslandEditor.Sequence;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// Resolves the water plane from the shipped ambient document. The one parser for the
/// <c>&lt;Water&gt;</c> block is <see cref="AmbientWater"/>; this class only selects the values the
/// surface pass consumes and reports the ones the document does not carry.
///
/// <para>
/// The colour is the document's own triple. The engine gamma-decodes it (<c>pow(x, 2.2)</c>,
/// <c>functions.fxh:107 GammaToLinear</c>, stored by <c>0x141daaf70</c> at <c>141dab15d</c> /
/// <c>141dab1b9</c>), so the plane stores the decoded value and the pass uploads it as linear.
/// </para>
/// </summary>
public static class WaterSettings
{
	/// <param name="loaded">
	/// The <c>&lt;Water&gt;</c> block the island loader already parsed into
	/// <see cref="IslandAmbient.Water"/> (one read of the gamedata and the ambient document). Null
	/// falls back to reading the island's own <c>gamedata.data</c> and ambient here; the values are
	/// parsed by the same reader either way.
	/// </param>
	public static WaterPlane? Load(GameIsland island, IGameDataSource source, GameProfile profile, TerrainMesh mesh, AmbientWater? loaded = null)
	{
		AmbientWater? ambient = loaded;
		if (ambient == null)
		{
			string gamedataPath = island.BundlePath + "|gamedata.data";
			if (!source.TryFind(gamedataPath, out _))
			{
				Log.NotFound("NF-WATER", "water.gamedata", "gamedata.data (water colour); the water plane is not drawn");
				return null;
			}
			FileDbDocument gamedata = FileDbDocument.Read(source.Read(gamedataPath), profile.FileDb, gamedataPath);
			ambient = AmbientWater.Read(source, profile, gamedata);
		}
		if (ambient == null)
		{
			Log.NotFound("NF-WATER", "water.ambient", "the island's gamedata.data could not be read into an ambient record; the water plane is not drawn");
			return null;
		}
		if (ambient.Name == null)
		{
			Log.NotFound("NF-WATER", "water.ambient", "GlobalAmbientName in gamedata.data; the water plane is not drawn");
			return null;
		}
		if (ambient.Path == null)
		{
			GamePathTable paths = profile.Paths;
			Log.NotFound("NF-WATER", "water.ambient", $"ambient {paths.GamePath(paths.AmbientLocalFile(ambient.Name))}; the water plane is not drawn");
			return null;
		}
		if (ambient.Deep is not { } deep)
		{
			Log.NotFound("NF-WATER", "water.deep", $"<Water><WaterColorDeep> in {ambient.Path}; the water plane is not drawn");
			return null;
		}

		// A1/A2 of docs/anno1800/water/ANNO1800-WATER.md: the engine gamma-decodes both
		// colours with pow(x, 2.2) at 0x141dab15d / 0x141dab1b9.
		Vector3 linearDeep = GammaToLinear(deep);
		Vector3 linearShallow = GammaToLinear(ambient.Shallow ?? deep);
		float viewDepth = ambient.ViewDepth ?? 0f;
		// The real session world size and the island cell offset come from the shipped .a7tinfo
		// MapTemplate, not from the island footprint.
		SessionDayTime sessionDayTime = SessionDayTime.For(source, profile);
		SessionDayTime.SessionPlacement? placement = sessionDayTime.PlacementOf(island.BundlePath);
		// The engine composites every island the session template places into its session
		// WaterInfos/Flow grid. Load the other islands' shipped water blocks too; terrain/props for
		// them are a separate engine subsystem.
		List<SessionWaterLayer>? sessionLayers = null;
		if (placement is { } sessionPlacement)
		{
			foreach (SessionDayTime.SessionElement element in sessionDayTime.ElementsOf(sessionPlacement.Map))
			{
				string a = Path.GetFileNameWithoutExtension(element.Island);
				string b = Path.GetFileNameWithoutExtension(island.BundlePath);
				if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase)
					&& string.Equals(element.Island.Replace('\\', '/'), island.BundlePath.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase))
				{
					// Same island name, different path spelling; do not composite the current block twice.
					continue;
				}
				try
				{
					IslandWater water = IslandSceneLoader.ReadWater(source, profile, element.Island);
					if (water.Infos != null || water.Flow != null)
					{
						(sessionLayers ??= []).Add(new SessionWaterLayer(water.Infos, water.Flow, element.CellX, element.CellZ));
					}
				}
				catch (Exception exception) when (exception is InvalidDataException or IOException or IndexOutOfRangeException or ArgumentException)
				{
					Console.WriteLine($"water    session layer {element.Island}: NOT READ ({exception.GetType().Name}: {exception.Message})");
				}
			}
		}
		float x = mesh.GridWorldX > 0f ? mesh.GridWorldX : mesh.Max.X;
		float z = mesh.GridWorldZ > 0f ? mesh.GridWorldZ : mesh.Max.Z;
		float minX = MathF.Min(0f, mesh.Min.X);
		float minZ = MathF.Min(0f, mesh.Min.Z);
		// The wave simulation's constant block: the same document's <Wave*> fields, scaled by the
		// engine's own factors (docs/anno1800/water/ANNO1800-WATER.md §2). Null when a field is
		// missing, and then the chain does not run (the omission is printed by the factory).
		OceanFftConstants? fft = OceanFftConstants.From(ambient, 0.0);
		WaterPlane plane = new(
			linearDeep,
			linearShallow,
			viewDepth,
			minX,
			MathF.Max(x, mesh.Max.X),
			minZ,
			MathF.Max(z, mesh.Max.Z),
			ambient.Path + " <Water><WaterColorDeep>",
			ambient.LightDepth ?? 0f,
			ambient.Absorption ?? 0f,
			fft,
			ambient.CausticsIntensity,
			ambient,
			placement?.Width ?? 0f,
			placement?.Height ?? 0f,
			placement?.CellX ?? 0,
			placement?.CellZ ?? 0,
			sessionLayers);

		if (ambient.CausticsIntensity is null)
		{
			Log.Omission("RO-WATER", "water.caustics", $"<CausticsIntensity> is not in {ambient.Path}, so the caustics term (water_ocean.fx:511-513) has no strength and the seabed shows no light pattern");
		}
		else
		{
			Console.WriteLine($"water    caustics cCausticsIntensity {ambient.CausticsIntensity:0.###} from {ambient.Path} <CausticsIntensity> (cbPerFrame cCausticsIntensity; capture 100367 reads 0.5 on a colony region, Moderate 1.0 per REGION-WATER.md)");
		}

		if (ambient.LightDepth is null || ambient.Absorption is null)
		{
			Log.Omission("RO-WATER", "water.absorption", $"<LightDepth> or <Absorption> is not in {ambient.Path}, so the seabed is seen with no light absorption (water_ocean.fx:517). The missing <Absorption> is also cAbsorption, the exponent scale of the same line's pow(abs(1 - lightDepth), ...): with it absent the exponent is 0 and the base is 0 on the open ocean (lightDepth saturates to 1), which is pow(0, 0) = NaN in HLSL, so Shaders/Water.hlsl uses the neutral identity 1 (no extinction, the value pow(x, 0) already returns for x > 0) instead of letting the NaN turn the sea black. 117 ships <AbsorptionShallow> / <AbsorptionSmoothness> here and its own absorption model (constants_water.fxh:34,38); neither is fed to the 1800 expression");
		}
		if (ambient.ViewDepth is null or <= 0f)
		{
			Log.Omission("RO-WATER", "water.viewdepth", "<Water><ViewDepth> is not in the ambient document, so the surface keeps the deep colour and the shallow shelf is not blended");
		}
		Console.WriteLine($"water    deep ({linearDeep.X:0.###}, {linearDeep.Y:0.###}, {linearDeep.Z:0.###})  shallow ({linearShallow.X:0.###}, {linearShallow.Y:0.###}, {linearShallow.Z:0.###})  ViewDepth {viewDepth:0.###}  from {plane.Source}  (sRGB -> linear pow(x, 2.2), 0x141dab15d)");
		if (profile.Id == IslandEditor.Core.Games.GameId.Anno117)
		{
			// 117 takes the <Water> block from the SESSION's ambient, not from the island's own
			// <GlobalAmbientName>: capture 21767 is that region's session and binds cbWater
			// ScatterStrength 0.15 (= amb_celtic_01), while an island of the same session names
			// amb_celtic_03 (ScatterStrength 0.1). The captured values recur on 12088/25932 over five
			// islands, so the session selection is what ties them; the field that names the session
			// ambient is NOT FOUND. The viewer therefore resolves the island's own document and says so
			// rather than substituting a preset: the deep/shallow/ViewDepth happen to equal
			// amb_celtic_01's, but the wave fields do not (<OffshoreWaveFetch> 120000 vs 80000,
			// <OffshoreWaveWindSpeed> 21.5 vs 13, <ScatterStrength> 0.1 vs 0.15).
			Log.NotFound("NF-WATER", "water.ambient.session",
				$"117 water preset: the engine takes the <Water> block from the session's ambient (capture 21767 binds cbWater ScatterStrength 0.15 = amb_celtic_01, while this island's GlobalAmbientName resolves {ambient.Name} with <ScatterStrength> {Show(ambient.ScatterStrength)} and <ScatterColor> {ShowColour(ambient.ScatterColor)}); the session field naming that ambient is NOT FOUND, so the viewer resolves the island's own document {ambient.Path} and its wave/scatter terms may not be the captured session's");
			if (ambient.ScatterStrength is not null || ambient.ScatterColor is not null)
			{
				Log.Omission("RO-WATER", "water.ambient.117",
					$"117 preset fields read but not consumed by this build: <ScatterColor> {ShowColour(ambient.ScatterColor)}, <ScatterStrength> {Show(ambient.ScatterStrength)}, <AbsorptionShallow> {Show(ambient.AbsorptionShallow)}, <ShallowWaterDepth> {Show(ambient.ShallowWaterDepth)}, <AbsorptionSmoothness> {Show(ambient.AbsorptionSmoothness)}, <SpraySizeFactor> {Show(ambient.SpraySizeFactor)}, <WaveScatterScale0/1> {Show(ambient.WaveScatterScale0)}/{Show(ambient.WaveScatterScale1)}, <AmbientLightFactorOcean> {Show(ambient.AmbientLightFactorOcean)} from {ambient.Path}; the shipped psRiver/psLake/psOcean that consume them are not bound (the viewer's water path is the 1800 expression), and <WaveScatterScale0/1> are inert in the shipped shader too (water_ocean.fx:447-506 commented out)");
			}
		}
		Console.WriteLine($"water    footprint {plane.MinX:0.##}..{plane.MaxX:0.##} x {plane.MinZ:0.##}..{plane.MaxZ:0.##} (the quad is centred on the camera and reaches its far plane; viewer rule, the engine ocean is unbounded)");
		Log.Info("water.open-ocean",
			"water    open sea: the engine's WaterInfos grid is session-wide at 2 WS/cell and pre-filled with (1,1,0,0) (A13.5, 0x141d18d70); the island ships only its own block, so the viewer uploads that block with a one-texel engine-fill ring (A13.4, viewer rule for the missing session grid). Outside the island the shipped clamp sampler now reads the fill (r=1, g=1, b=0, a=0), not the island border or a zero; cWaterInfoCoord stays 1/island span. FlowData gets the matching session fill (127,127,255,0) at 0x141d18ed3");
		Console.WriteLine($"water    waves <WaveSize> {Show(ambient.WaveSize)}  <WaveAmplitude> {Show(ambient.WaveAmplitude)}  <WaveChoppiness> {Show(ambient.WaveChoppiness)}  <WindDamping> {Show(ambient.WindDamping)}  <WindStrength> {Show(ambient.WindStrength)}  <WaveSeed> {Show(ambient.WaveSeed)}  from {ambient.Path}");
		Log.Info("water.fft.heights",
			"water fft: the OceanWaveHeights downsample/blur chain (water_ocean.fx:963-1027) is not built, with no visible loss: no shipped shader samples cWaveHeightsFFT except that chain's own blur (water_ocean.fx:1019) and a commented-out line (:1026); the declaration is constants_water.fxh:81 (156 shipped .fx/.fxh scanned). Surfaces that need wave height call GetFFTWaveHeight (functions_water.fxh:86-100, e.g. prop_decal.fx:224) on the displacement maps instead; the engine's only consumer is the CPU readback ring waveHeightsStaging");
		Log.Omission("RO-WATER", "water.underwater.scatter",
			"underwater: underwater.fx technique Underwater is not drawn - its object positions (NUM_UNDERWATER_NODE_CONSTANTS=512 node constants per draw) are generated by the engine at run time (class 9); the island data stores no underwater placements and data/config/engine/underwater/underwater.xml lists only the scatterable objects and splat heightmaps, so no position is read or invented");
		Log.Omission("RO-WATER", "water.reflection.sky",
			"the sky half of the reflection is the scattering function evaluated along the reflected view (sky.fx:46-55) plus the fake cloud reflection (water_ocean.fx:374-400, cNoiseTex2) WHEN the session draws no sky of its own, because the engine's cSkyRenderTarget cube (the scattered sky plus the physical sky box) is not bound; a session whose own atmosphere pass draws the sky (Anno 117's PhysicalSkyPS, printed as 'reflected sky: this frame's own sky') reflects that image instead, so this substitution applies to 1800 only; the planar reflection map IS bound and sampled (RT_REFLECTION_MAP_COLOR at t9, RT_REFLECTION_MAP_DEPTH at t10, Dx12Viewer.Rendering.Dx12Viewer.Reflection), so this approximation is what the surface reflects only where that map has no terrain - its alpha is 0 there (the shipped blur's step(0.001, a) test, water_reflection.fx:79-80) - and, with ISLAND_NO_WATER_REFLECTION=1, everywhere (water_ocean.fx:429, the #else arm)");
		Log.Omission("RO-WATER", "water.sunDisc",
			"the reflected sky is the scattering function (sky.fx:46-55) evaluated along the reflected view; its sun disc is left out of the reflection because the engine samples cSkyRenderTarget at LOD roughness * 4 (water_ocean.fx:366), where the disc is a broad glow rather than a sub-pixel term");
		// cUVBase needs no per-frame upload for this surface, and its zero is a derivation rather than a
		// stand-in, so it is not an omission:
		//   engine: cUVBase = patchOrigin / (cDisplacementScale * cOceanPatchLength) * cPerlinSize
		//           (0x141d1af35 DIVSS / 0x141d1af3d MULSS / 0x141d1af47 MOVSS [perCall+0x10c],
		//            0x141d1af4f MOVSS [perCall+0x108]; ANNO1800-WATER-CONSTANTS-TRACE.md section 4)
		//           = patchOrigin * (1/16) * 2.6 = patchOrigin * cUVScale * cPerlinSize, because
		//           cDisplacementScale * cOceanPatchLength = (1/256) * 4096 = 16.
		//   capture: frame100367 has cUVBase (353.6, 403.0) for a patch at world (2176, 0, 2480):
		//           2176 * 0.0625 * 2.6 = 353.6 and 2480 * 0.0625 * 2.6 = 403.0.
		//   shader:  perlinCoords = uvCoords * cPerlinSize + cUVBase (water_ocean.fx:139) with
		//           uvCoords = posLocal.xz * cUVScale + cUVOffset (:129) and positionWS = posLocal +
		//           patchOrigin (cMtxOceanWorld is the identity translated by the patch origin, section 4),
		//           so uvCoords = (world.xz - patchOrigin) * cUVScale + cUVOffset and the two terms
		//           telescope to (world.xz * cUVScale + cUVOffset) * cPerlinSize. That is exactly what
		//           Shaders/Water.hlsl evaluates with its world-anchored uvCoords and cUVBase = 0, so the
		//           perlin field is continuous in world space and identical to the engine's for every
		//           patch origin.
		Log.Info("water.perlin.base",
			$"water    perlin base: cUVBase = 0 is the exact value for this world-anchored surface, not a stand-in - the engine's per-patch cUVBase = patchOrigin x cUVScale x cPerlinSize (0x141d1af47, {plane.Source}) telescopes with its patch-local uvCoords into (world x cUVScale + cUVOffset) x cPerlinSize, which is the shader's expression at cUVBase = 0 (capture frame100367: cUVBase (353.6, 403.0) = (2176, 2480) x 0.0625 x 2.6). A patch cascade would have to supply, per patch, its origin (2176, 0, 2480) -> cUVBase = origin x 0.1625, cMtxOceanLocal (x/z x patchSize/(settings+0xfc >> level), y 0), cMtxOceanWorld (identity + origin) and cLocalEye; cPerlinMovement = -0.3 x cWaveTime is already the same for every patch (0x141d1af5f, measured 159.0618 -> -47.7233)");
		Console.WriteLine(placement is { } session
			? $"water    session: .a7tinfo {session.Map} MapTemplate/Size {session.Width}x{session.Height} WS, island at cell ({session.CellX}, {session.CellZ}); WaterInfos/Flow grid {session.Width / 2}x{session.Height / 2} at 2 WS/cell, cWaterInfoCoord {plane.InfoReciprocal.X:0.######} (actual session template)"
			: "water    session: no .a7tinfo MapTemplate/Size places this island; the island-footprint WaterInfos fallback and cWaterInfoCoord are used and printed");
		return plane;
	}

	/// <summary>
	/// The engine's own gamma decode for a shipped water colour: <c>pow(x, 2.2)</c>
	/// (<c>functions.fxh:107 GammaToLinear</c>, applied by <c>0x141daaf70</c> at <c>141dab15d</c> /
	/// <c>141dab1b9</c>). The preset stores the sRGB triple; the pass uploads this linear value.
	/// </summary>
	public static Vector3 GammaToLinear(Vector3 srgb)
	{
		return new Vector3(
			MathF.Pow(MathF.Max(srgb.X, 0f), 2.2f),
			MathF.Pow(MathF.Max(srgb.Y, 0f), 2.2f),
			MathF.Pow(MathF.Max(srgb.Z, 0f), 2.2f));
	}

	private static string Show(float? value)
	{
		return value.HasValue ? value.Value.ToString("0.######", CultureInfo.InvariantCulture) : "NOT FOUND";
	}

	private static string ShowColour(Vector3? value)
	{
		return value is { } colour
			? $"({colour.X.ToString("0.######", CultureInfo.InvariantCulture)}, {colour.Y.ToString("0.######", CultureInfo.InvariantCulture)}, {colour.Z.ToString("0.######", CultureInfo.InvariantCulture)})"
			: "NOT FOUND";
	}
}



