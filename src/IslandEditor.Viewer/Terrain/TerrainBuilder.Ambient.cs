using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using System.Runtime.InteropServices;
using IslandEditor.Core.Common;
using IslandEditor.Core.Rendering;
using IslandEditor.Core.Data;
using IslandEditor.Core.Games;
using IslandEditor.Core.Terrain;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;
using IslandEditor.Sequence;
// Core.Terrain also declares a MeshPage; the terrain chunk-mesh page used here is the Sequence reader.
using MeshPage = IslandEditor.Sequence.MeshPage;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;
public static partial class TerrainBuilder
{
	/// <summary>Loads the session ambient document and prints the shading direction it gives.</summary>
	private static AmbientSettings? LoadAndReportLight(GameIsland island, IGameDataSource source, GameProfile profile, out Vector3? towardLight)
	{
		// Shading direction comes from the session's own ambient document, not a literal.
		AmbientSettings? ambient = AmbientSettings.Load(island, source, profile);
		towardLight = ambient?.TowardLight;
		if (ambient == null)
		{
			Console.WriteLine("NOT FOUND  ambient settings (terrain shading direction; flat shading)");
		}
		else if (towardLight == null)
		{
			Console.WriteLine($"NOT FOUND  <LightDirection> in {ambient.Path} (terrain shading direction; flat shading)");
		}
		else
		{
			Vector3 light = Vector3.Normalize(towardLight.Value);
			Console.WriteLine($"light    ({light.X:0.####}, {light.Y:0.####}, {light.Z:0.####})  from {ambient.Path} <LightDirection> (negated: shipped vector points along travel)");
		}
		return ambient;
	}

	/// <summary>Copies the ambient light, post, cube, occlusion and wave fields onto the mesh and declares their provenance.</summary>
	private static void ApplyAmbient(TerrainMesh mesh, AmbientSettings? ambient, Vector3? towardLight)
	{
		mesh.LightDirection = towardLight is { } lightDirection2 ? Vector3.Normalize(lightDirection2) : Vector3.Zero;
		if (ambient?.AmbientColour is { } ambientColour && ambient.DiffuseColour is { } diffuseColour)
		{
			mesh.AmbientShare = ambientColour;
			mesh.DiffuseShare = diffuseColour;
			Console.WriteLine($"light    ambient ({ambientColour.X:0.###}, {ambientColour.Y:0.###}, {ambientColour.Z:0.###})  diffuse ({diffuseColour.X:0.###}, {diffuseColour.Y:0.###}, {diffuseColour.Z:0.###})  from {ambient.GlobalName} at t={ambient.Time ?? 0.5f:0.######} (pow(graph*variance,2.2))");
		}
		else
		{
			mesh.AmbientShare = AmbientShare;
			mesh.DiffuseShare = DiffuseShare;
			Console.WriteLine("RenderOmission  light colours: the global ambient graph did not resolve; using the proven structure with ambient 0 / diffuse 1");
		}
		// A missing ambient field is not silently replaced: the neutral value is used and the field is
		// named. The previous form (`ambient?.Exposure ?? 1f`) hid which field was absent.
		List<string> missingAmbient = new();
		if (ambient == null)
		{
			missingAmbient.Add("the whole ambient document");
		}
		else
		{
			if (ambient.Exposure is null) missingAmbient.Add("<Exposure>");
			if (ambient.ToneMappingMaxLinear is null) missingAmbient.Add("<ToneMappingMaxLinear>");
			if (ambient.ToneMappingWhite is null) missingAmbient.Add("<ToneMappingWhite>");
			if (ambient.ToneMappingEnabled is null) missingAmbient.Add("<ToneMappingEnabled>");
			if (ambient.FogColor is null) missingAmbient.Add("<FogColor>");
			if (ambient.FogDensity is null) missingAmbient.Add("<FogDensity>");
		}
		mesh.Exposure = ambient?.Exposure ?? 1f;
		mesh.ToneMapMaxLinear = ambient?.ToneMappingMaxLinear ?? 0f;
		mesh.ToneMapWhite = ambient?.ToneMappingWhite ?? 1f;
		mesh.ToneMappingEnabled = ambient?.ToneMappingEnabled ?? 0f;
		mesh.FogColor = ambient?.FogColor ?? Vector3.Zero;
		mesh.FogDensity = ambient?.FogDensity ?? 0f;
		Console.WriteLine($"post     exposure {mesh.Exposure:0.###}  tone map enabled {mesh.ToneMappingEnabled:0.###}  max linear {mesh.ToneMapMaxLinear:0.###}  white {mesh.ToneMapWhite:0.###}  from {ambient?.Path ?? "no ambient document"}");
		mesh.SessionClockTime = ambient?.SessionClockTime;
		if (ambient != null)
		{
			// The engine does not always use path 0 and path 1: PrefilteredCubeSelection.Select
			// picks the cube pair and the blend factor from <Time> (0.25 = sunrise, 0.75 = sundown,
			// dip half width 1/13). On Moderate_01 (Time 0.447917) it selects dawn/noon with lerp 1,
			// which is why the old hardcoded 0 was only accidentally right.
			if (ambient.Time is not { } time)
			{
				Console.WriteLine("NOT FOUND  ambient time of day: no session clock and no <Time>, so no prefiltered cube pair is selected");
			}
			else
			{
				Log.Omission("RO-CUBE-LERP", "shade.cube.lerp",
					"cPrefilteredCubeMapLerpFac: the engine computes 1 - (saturate((cDayNight.y - 0.25) * 4) + saturate((cDayNight.z - 0.5) * 2)) (141e67d70..141e67db3, functions_pbr_lighting.fxh:33); the viewer's <Time> rule with half-width 1/13 and its cube-pair choice are in no shipped line (INVENTED), kept until the engine's cube index mapping is read");
				(string? diffuse0, string? diffuse1, float diffuseLerp) = PrefilteredCubeSelection.Resolve(
					[ambient.DiffuseCubePath0, ambient.DiffuseCubePath1, ambient.DiffuseCubePath2], time);
				(string? specular0, string? specular1, float specularLerp) = PrefilteredCubeSelection.Resolve(
					[ambient.SpecularCubePath0, ambient.SpecularCubePath1, ambient.SpecularCubePath2], time);
				mesh.DiffuseCubePath0 = diffuse0;
				mesh.DiffuseCubePath1 = diffuse1;
				mesh.IrradianceLerp = diffuseLerp;
				mesh.SpecularCubePath0 = specular0;
				mesh.SpecularCubePath1 = specular1;
				mesh.SpecularLerp = specularLerp;
			}
		}
		mesh.EnvironmentRotation = ambient?.EnvironmentRotation;
		// cSunAO / cAOIntensity / cSOIntensity from the local ambient's <SunAO>/<AOIntensity>/
		// <SpecOcclusionIntensity>. Absent = 0, i.e. no occlusion applied (neutral), and reported.
		mesh.SunAO = ambient?.SunAO ?? 0f;
		mesh.AOIntensity = ambient?.AOIntensity ?? 0f;
		mesh.SOIntensity = ambient?.SpecOcclusionIntensity ?? 0f;
		// cbShadow cCloudShadows/cInvertCloudShadows. Left zero only when the document does not carry
		// them, and then the 3x sun factor of functions_shadow.fxh:184 is printed instead of hidden.
		mesh.CloudShadowParams = ambient?.CloudShadowParams ?? Vector4.Zero;
		mesh.InvertCloudShadows = ambient?.InvertCloudShadows ?? 0f;
		if (ambient?.CloudShadowParams is { } cloudShadows)
		{
			Console.WriteLine(
				$"shade    cloud shadows: cCloudShadows ({cloudShadows.X:0.###}, {cloudShadows.Y:0.###}, {cloudShadows.Z:0.###}, {cloudShadows.W:0.###}) " +
				$"(scale, speed, density, intensity) and cInvertCloudShadows {mesh.InvertCloudShadows:0.###} from {ambient.Path} " +
				"<CloudShadowParams>/<InvertCloudShadows> (constants_shadow.fxh:28-30)");
		}
		else
		{
			Console.WriteLine(
				"RenderOmission  cloud shadows: <CloudShadowParams> is not in the ambient document, so cCloudShadows stays (0,0,0,0) " +
				"and functions_shadow.fxh:184 gives 1 + CalculateCloudShadow * (1 - invert) * (2 + intensity) = 3x the sun on every " +
				"shipped-effect prop draw; the factor is NOT neutralised with an invented density");
		}
		if (ambient?.InvertCloudShadows is null && ambient?.CloudShadowParams is not null)
		{
			Console.WriteLine(
				$"NOT FOUND  <InvertCloudShadows> in {ambient.Path}: cInvertCloudShadows stays 0 (the normal cloud-shadow branch, " +
				"constants_shadow.fxh:30) and the shipped cloud term of functions_shadow.fxh:174-184 is applied unchanged");
		}
		if (ambient?.SunAO is null || ambient.AOIntensity is null || ambient.SpecOcclusionIntensity is null)
		{
			Console.WriteLine($"NOT FOUND  <SunAO>/<AOIntensity>/<SpecOcclusionIntensity> in {ambient?.Path ?? "(no ambient)"}: the metallic-map AO is not applied");
		}
		else
		{
			Console.WriteLine($"shade    AO: SunAO {ambient.SunAO} AOIntensity {ambient.AOIntensity} SpecOcclusionIntensity {ambient.SpecOcclusionIntensity} from {ambient.Path} (cbPerFrame +0xE0)");
		}
		if (ambient?.EnvironmentRotation is float environmentRotation)
		{
			RenderProvenance.DeclareGame("shade.environmentRotation", environmentRotation, ambient.Path, "<EnvironmentRotation>");
		}
		if (ambient?.Exposure is float exposureValue)
		{
			RenderProvenance.DeclareGame("post.exposure", exposureValue, ambient.Path, "<Exposure>");
		}
		else
		{
			RenderProvenance.DeclareConstant("post.exposure", 1, "Terrain.cs neutral; <Exposure> absent");
		}
		if (ambient?.ToneMappingWhite is float whiteValue)
		{
			RenderProvenance.DeclareGame("post.toneMapWhite", whiteValue, ambient.Path, "<ToneMappingWhite>");
		}
		else
		{
			RenderProvenance.DeclareConstant("post.toneMapWhite", 1, "Terrain.cs neutral; <ToneMappingWhite> absent");
		}
		if (ambient?.FogDensity is float fogDensity)
		{
			RenderProvenance.DeclareGame("post.fogDensity", fogDensity, ambient.Path, "<FogDensity>");
		}
		else
		{
			RenderProvenance.DeclareConstant("post.fogDensity", 0, "Terrain.cs neutral; <FogDensity> absent");
		}
		if (ambient?.FogColor is Vector3 fog)
		{
			RenderProvenance.DeclareGame("post.fog.r", fog.X, ambient.Path, "<FogColor>");
			RenderProvenance.DeclareGame("post.fog.g", fog.Y, ambient.Path, "<FogColor>");
			RenderProvenance.DeclareGame("post.fog.b", fog.Z, ambient.Path, "<FogColor>");
		}
		else
		{
			RenderProvenance.DeclareConstant("post.fog.r", 0, "Terrain.cs neutral; <FogColor> absent");
		}
		if (ambient?.WaveSize is float waveSize)
		{
			// Named for the shipped field only: the ocean patch length is the exe's 4096 and what this
			// value drives is inferred (docs/anno1800/water/ANNO1800-WATER.md section 4b).
			RenderProvenance.DeclareGame("water.wave.size", waveSize, ambient.Path, "<WaveSize>");
		}
		if (ambient?.WaveAmplitude is float waveAmplitude)
		{
			RenderProvenance.DeclareGame("water.wave.amplitude", waveAmplitude, ambient.Path, "<WaveAmplitude>");
		}
		if (ambient?.WaveChoppiness is float choppiness)
		{
			RenderProvenance.DeclareGame("water.wave.choppiness", choppiness, ambient.Path, "<WaveChoppiness>");
		}
		if (missingAmbient.Count > 0)
		{
			Console.WriteLine(
				$"RenderOmission  post/lighting: {missingAmbient.Count} ambient field(s) are not in the document ({string.Join(", ", missingAmbient)}); " +
				$"the viewer used its neutral value (exposure 1, tone map 0/1/0, fog colour 0, fog density 0)");
		}
	}
}
