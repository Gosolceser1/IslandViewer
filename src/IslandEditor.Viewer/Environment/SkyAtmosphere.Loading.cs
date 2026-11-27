using System.Numerics;
using IslandEditor.Core.Games;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>Resolves the shipped ambient documents and builds the block.</summary>
internal sealed partial class SkyAtmosphere
{
	/// <summary>
	/// Resolves the local ambient document (through <see cref="ShippedPost.ResolveAmbient"/>, the one
	/// existing resolver for it), the six scattering variances it carries, and the seven graphs of the
	/// global document it names. Returns null with a reason when a shipped input is missing; nothing is
	/// substituted silently.
	/// </summary>
	public static SkyAtmosphere? Load(Func<string, byte[]?> read, IReadOnlyList<GameIslandPage> pages, out string error, float? resolvedSessionClock = null)
	{
		AmbientSettings? ambient = ShippedPost.ResolveAmbient(read, pages, out error, resolvedSessionClock);
		if (ambient == null)
		{
			return null;
		}
		if (ambient.Time is not { } time)
		{
			error = $"no <Time> in {ambient.Path}";
			return null;
		}
		string? globalName = ambient.GlobalName;
		if (globalName == null)
		{
			error = $"no <GlobalName> in {ambient.Path}";
			return null;
		}
		string localText = Text(read(ambient.Path));
		if (localText.Length == 0)
		{
			error = $"{ambient.Path} did not read back";
			return null;
		}

		GamePathTable paths = GameProfiles.Anno1800.Paths;
		string? relative = paths.AmbientGlobalFile(globalName);
		if (relative == null)
		{
			error = "the profile has no ambient global folder";
			return null;
		}
		string globalPath = paths.GamePath(relative);
		string? globalText = null;
		// The archive stores the global document in lower case; <GlobalName> is mixed case
		// (AmbientSettings.cs:120-127 does the same fallback for the light graphs).
		foreach (string candidate in new[] { globalPath, LowerFile(globalPath) })
		{
			byte[]? bytes = read(candidate);
			if (bytes != null)
			{
				globalText = Text(bytes);
				globalPath = candidate;
				break;
			}
		}
		if (globalText == null)
		{
			error = $"{paths.GamePath(relative)} is not in this source";
			return null;
		}

		LightingGraph? start = Graph(globalText, "ScatteringStartGraph", "ScatteringIntensityGraph");
		LightingGraph? intensity = Graph(globalText, "ScatteringIntensityGraph", "ScatteringFallOffGraph");
		LightingGraph? falloff = Graph(globalText, "ScatteringFallOffGraph", "HorizonColorGraph");
		LightingGraph? horizon = Graph(globalText, "HorizonColorGraph", "ZenithColorGraph");
		LightingGraph? zenith = Graph(globalText, "ZenithColorGraph", "HorizonFallOffGraph");
		LightingGraph? horizonFalloff = Graph(globalText, "HorizonFallOffGraph", "SunColorGraph");
		LightingGraph? sun = Graph(globalText, "SunColorGraph", null);
		// cbScattering+0x2c reads the DiffuseGraph slot, not the ScatteringIntensityGraph one
		// (state+0x7fc = atmosphere+0x14 = DiffuseGraph(t).a * ScatteringIntensityVariance,
		// docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md §6.1). The offset correspondence is INFERRED;
		// ReportOmissions says so.
		LightingGraph? diffuse = Graph(globalText, "DiffuseGraph", "ScatteringStartGraph");
		foreach ((string name, LightingGraph? graph) in new[]
		{
			("ScatteringStartGraph", start),
			("ScatteringIntensityGraph", intensity),
			("ScatteringFallOffGraph", falloff),
			("HorizonColorGraph", horizon),
			("ZenithColorGraph", zenith),
			("HorizonFallOffGraph", horizonFalloff),
			("SunColorGraph", sun),
			("DiffuseGraph", diffuse),
		})
		{
			if (graph == null)
			{
				error = $"<{name}> not found in {globalPath}";
				return null;
			}
		}

		float? startVariance = Number(localText, "ScatteringStartVariance");
		float? slopeScatteringFactor = Number(localText, "SlopeScatteringFactor");
		float? intensityVariance = Number(localText, "ScatteringIntensityVariance");
		float? falloffVariance = Number(localText, "ScatteringFallOffVariance");
		float? horizonFalloffVariance = Number(localText, "HorizonFallOffVariance");
		// The two weather scalars of the cScatteringStart clamp (state+0xba4 <Rain> / +0xbac <Snow>,
		// INFERRED offset correspondence, docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md §6.1).
		float? rain = Number(localText, "Rain");
		float? snow = Number(localText, "Snow");
		// <SunEnabled> (atmosphere block +0x6C, 0x141c6e030): gates the sun disc factor
		// (FUN_141da2ef0: cbScattering+0x4C = 0 when the state byte +0x854 is 0).
		float? sunEnabled = Number(localText, "SunEnabled");
		Vector3? horizonVariance = Rgb(localText, "HorizonColorVariance");
		Vector3? zenithVariance = Rgb(localText, "ZenithColorVariance");
		foreach ((string name, bool present) in new[]
		{
			("ScatteringStartVariance", startVariance.HasValue),
			("ScatteringIntensityVariance", intensityVariance.HasValue),
			("ScatteringFallOffVariance", falloffVariance.HasValue),
			("HorizonFallOffVariance", horizonFalloffVariance.HasValue),
			("HorizonColorVariance", horizonVariance.HasValue),
			("ZenithColorVariance", zenithVariance.HasValue),
		})
		{
			if (!present)
			{
				error = $"<{name}> not found in {ambient.Path}";
				return null;
			}
		}

		// Scalars need c.a, not the pre-multiplied rgb (ENGINE-ATMOSPHERE-IMPL.md section 2.3).
		// state+0x804 = ScatteringStartGraph(t).a * <ScatteringFallOffVariance> (SCATTERING-PRODUCERS
		// §6.1/§8: the evaluator pairs each graph with the NEXT variance, so the distance falloff reads
		// the start graph times the fall-off variance - not <ScatteringStartVariance>).
		float falloffBase = Scalar(start!, time, "ScatteringStartGraph") * falloffVariance!.Value;
		// state+0x7fc = DiffuseGraph(t).a * <ScatteringIntensityVariance>, NOT the
		// ScatteringIntensityGraph slot (§4/§6.1). The two readings differ (for
		// south_america_caribic_01 at its document time: 1.400729 here against 1.104297 for the by-name
		// slot); ReportOmissions prints both.
		float intensityValue = Alpha(diffuse!, time) * intensityVariance!.Value;
		float byNameIntensity = Scalar(intensity!, time, "ScatteringIntensityGraph") * intensityVariance!.Value;
		float byNameFalloff = Scalar(falloff!, time, "ScatteringFallOffGraph") * falloffVariance!.Value;
		float horizonFalloffValue = Scalar(horizonFalloff!, time, "HorizonFallOffGraph") * horizonFalloffVariance!.Value;
		// The two weather terms of the clamp are the wind/weather singleton's scalars
		// *(0x1462bc7c8)+0xc and +0x8, which are NOT FOUND; 0 is the neutral identity and the omission
		// is printed. <Rain>/<Snow> are the shipped state values (INFERRED offset correspondence).
		float clamp = Math.Clamp(Math.Max((rain ?? 0f) + WeatherSingletonScalar, (snow ?? 0f) + WeatherSingletonScalar), 0f, 1f);
		// 0x141da330d MULSS by 0x14550dd90 = 50.0f, then two truncations around * state+0x7f0.
		// A missing <SlopeScatteringFactor> leaves state+0x7f0 unread; 1.0 is the identity of that
		// multiply and the omission says the field is absent.
		float slope = slopeScatteringFactor ?? 1f;
		float startOffsetValue = MathF.Truncate(MathF.Truncate(50f * (1f - clamp)) * slope);
		Vector3 horizonValue = horizon!.Evaluate(time) * horizonVariance!.Value;
		Vector3 zenithValue = zenith!.Evaluate(time) * zenithVariance!.Value;
		// SunColorGraph is the last element and has no variance; the engine does not evaluate it at all
		// (0x141c6e610 skips it, ENGINE-ATMOSPHERE-IMPL.md section 2.2), so the pairing is INFERRED.
		Vector3 sunValue = sun!.Evaluate(time);

		Vector3 lightDirection = ambient.SunDirectionUncapped ?? ambient.LightDirection ?? Vector3.Zero;
		if (lightDirection.LengthSquared() > 1e-12f)
		{
			lightDirection = Vector3.Normalize(lightDirection);
		}
		else
		{
			Console.WriteLine($"NOT FOUND  <LightDirection> in {ambient.Path}: cLgtDirectionUncapped is 0, so the sun term and the horizon lighting are neutral");
		}

		return new SkyAtmosphere
		{
			Time = time,
			LocalPath = ambient.Path,
			GlobalPath = globalPath,
			// Every colour is powf(x, 2.2) before upload (Pow22).
			ZenithColor = Pow22(zenithValue),
			// cScatteringRelativeCameraHeight and cScatteringCameraHeightFactor have no recovered
			// producer (ENGINE-ATMOSPHERE-IMPL.md section 6 item 3): neutral 0 / 1.
			RelativeCameraHeight = 0f,
			HorizonColor = Pow22(horizonValue),
			CameraHeightFactor = 1f,
			HorizonFalloff = PackHorizonFalloff(horizonFalloffValue),
			// +0x2c = (1 - state+0x7f0 * cbScattering+0x68) * state+0x7fc, with +0x68 uploaded as 0.
			Intensity = (1f - slope * ScatteringParameter68) * (UseByNameColumn ? byNameIntensity : intensityValue),
			SunColor = Pow22(sunValue),
			// +0x10c cos(state+0x86c), +0x11c 1/(cos(state+0x868) - cos(state+0x86c)) when <SunEnabled>,
			// +0x110 state+0x870 broadcast. The three state values are in no shipped document; the
			// registers are the live read of the running game (MEASURED, docs/anno1800/ANNO1800-20-EXE-MAP-TOOLING.md).
			SunCosOuterAngle = MeasuredSunCosOuterAngle,
			SunFalloff = new Vector3(MeasuredSunFalloff),
			SunFactor = PackSunFactor(sunEnabled),
			DistanceFalloff = PackDistanceFalloff(UseByNameColumn ? byNameFalloff : falloffBase),
			SunEnabled = sunEnabled is > 0f,
			// +0x5c without the camera near plane (0x141da3339 adds camera+0x140 per frame).
			StartOffset = startOffsetValue,
			// cScatteringFactor is per frame: 1/(far - start - 5) or 0 (0x141da34d3). UploadScattering
			// writes it; the value here is only what the block is created with.
			Factor = 0f,
			SlopeScatteringFactor = slopeScatteringFactor,
			Rain = rain,
			Snow = snow,
			IntensityByName = byNameIntensity,
			DistanceFalloffByName = PackDistanceFalloff(byNameFalloff),
			// x is the time of day the graphs were evaluated at. The day/night decomposition's inputs
			// are not recovered (ANNO1800-CBPERFRAME-FILL.md section 8a), so the day state is uploaded and
			// reported: cDayNight = (1, 0, 1, 0), the value every captured Anno 1800 daylight frame binds
			// (frame 26268 campaign_prologue_river_topdown, 2026-11-26; frame 100367, anno-editor-trunk
			// FRAME.md:747; TERRAIN.md:978), night frames bind (0, 1, 0, 1) (FRAME.md:624). The earlier
			// (0, 0, 1, 0) put x = 0, which psRiver reads as night (waterColor * max(cDayNight.x, 0.025),
			// water_inland_water.fx) and turned every river grey.
			TimeOfDay = new Vector4(time, 1f, 0f, 0f),
			DayNight = new Vector4(1f, 0f, 1f, 0f),
			LightDirectionUncapped = lightDirection,
		};
	}
}
