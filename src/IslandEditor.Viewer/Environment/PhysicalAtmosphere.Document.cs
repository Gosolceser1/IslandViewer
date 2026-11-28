using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using IslandEditor.Sequence;

using IslandEditor.Core.Logging;
using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>
/// Resolution and reporting of the 117 <c>&lt;PhysicalAtmosphere&gt;</c> block: the document read,
/// the field-to-block table (serializer <c>0x1422f1ab0</c>) and the omissions.
/// </summary>
internal sealed partial class PhysicalAtmosphere
{
	/// <summary>
	/// Reads the session's ambient document (through <see cref="ShippedPost.ResolveAmbient"/>, the one
	/// resolver for it) and returns the shipped 117 atmosphere, or null with a reason when the document
	/// is not a 117 physical one. Nothing is substituted: a missing element falls back to the exe's own
	/// constructor default and that fallback is printed.
	/// </summary>
	public static PhysicalAtmosphere? Load(
		Func<string, byte[]?> read, IReadOnlyList<GameIslandPage> pages, out string error, float? resolvedSessionClock = null)
	{
		AmbientSettings? ambient = ShippedPost.ResolveAmbient(read, pages, out error, resolvedSessionClock);
		if (ambient == null)
		{
			return null;
		}
		byte[]? bytes = read(ambient.Path);
		if (bytes == null)
		{
			error = $"{ambient.Path} did not read back";
			return null;
		}
		string text = Encoding.UTF8.GetString(bytes);
		string? block = AmbientSettings.Section(text, "PhysicalAtmosphere");
		if (block == null)
		{
			error = $"{ambient.Path} carries no <PhysicalAtmosphere> (an 1800-shaped document)";
			return null;
		}
		if (ambient.UseAtmosphere is { } use && use <= 0f)
		{
			error = $"{ambient.Path} carries <PhysicalAtmosphere> but <UseAtmosphere> is {use:0.###}, so the document says the sky is not the atmosphere";
			return null;
		}

		Vector3 sunDirection = ambient.SunDirectionUncapped ?? ambient.LightDirection ?? Vector3.Zero;
		if (sunDirection.LengthSquared() > 1e-12f)
		{
			sunDirection = Vector3.Normalize(sunDirection);
		}
		else
		{
			// Falling back to straight down is what the document's own placeholder carries; the omission
			// for a missing <SunDirection> is printed by AmbientSettings.
			sunDirection = new Vector3(0f, -1f, 0f);
		}

		// Every scalar the shader consumes; a missing element takes the exe constructor's default
		// (0x1422f19d0) and says so. The order of the defaults is the one that constructor stores.
		float mieStrength = Number(block, "MieStrength", 5e-06f, ambient.Path);
		float nearFadeDist = Number(block, "NearFadeDist", 50f, ambient.Path);
		float scale = Number(block, "Scale", 10f, ambient.Path);
		float rayleighStrength = Number(block, "RayleighStrength", 1e-04f, ambient.Path);
		float ozoneStrength = Number(block, "OzoneStrength", 1e-06f, ambient.Path);
		float mieG = Number(block, "MieG", 0.8f, ambient.Path);
		float mieScaleHeight = Number(block, "MieScaleHeight", 1200f, ambient.Path);
		float rayleighScaleHeight = Number(block, "RayleighScaleHeight", 8000f, ambient.Path);
		float sunStrength = Number(block, "SunStrength", 15f, ambient.Path);
		float customStrength = Number(block, "CustomStrength", 0f, ambient.Path);
		float customHeight = Number(block, "CustomHeight", 0f, ambient.Path);
		float customWidth = Number(block, "CustomWidth", 0f, ambient.Path);
		Vector3 groundAlbedo = Vector(block, "GroundAlbedo", new Vector3(0.3f), ambient.Path);
		Vector3 rayleighScattering = Vector(block, "RayleighScattering", new Vector3(0.058f, 0.135f, 0.331f), ambient.Path);
		Vector3 sunIrradiance = Vector(block, "SunIrradiance", Vector3.One, ambient.Path);
		Vector3 customScattering = Vector(block, "CustomScattering", Vector3.Zero, ambient.Path);
		Vector3 customAbsorption = Vector(block, "CustomAbsorption", Vector3.Zero, ambient.Path);

		PhysicalAtmosphere atmosphere = new()
		{
			DocumentPath = ambient.Path,
			Block = block,
			GroundAlbedo = groundAlbedo,
			MieStrength = mieStrength,
			NearFadeDist = nearFadeDist,
			Scale = scale,
			RayleighStrength = rayleighStrength,
			OzoneStrength = ozoneStrength,
			MieG = mieG,
			MieScaleHeight = mieScaleHeight,
			RayleighScaleHeight = rayleighScaleHeight,
			RayleighScattering = rayleighScattering,
			SunIrradiance = sunIrradiance,
			SunStrength = sunStrength,
			CustomScattering = customScattering,
			CustomAbsorption = customAbsorption,
			CustomStrength = customStrength,
			CustomHeight = customHeight,
			CustomWidth = customWidth,
			// The four slots no document element writes: the block constructor 0x1422f19d0 stores these.
			RadiusBottom = 6_360_000f,
			RadiusTop = 6_420_000f,
			OzoneAbsorption = new Vector3(0.65f, 1.88f, 0.085f),
			OzonePeak = 15_000f,
			OzoneWidth = 25_000f,
			MieScattering = 4f,
			MieAbsorption = 0.4f,
			GroundColorAmbient = ambient.GroundColorAmbient ?? Vector3.Zero,
			SunDirection = sunDirection,
			MoonDirection = ambient.MoonDirection ?? Vector3.Zero,
			// cDayNight's night half is the neutral 0 the viewer uploads everywhere else (no shipped
			// file states the day/night split); the moon path is not implemented, so only w matters and
			// it is 0, which is why no moon term is added.
			// The captured daylight state (1, 0, 1, 0) (see SkyAtmosphere.Loading); x = 0 read as night in psRiver.
			DayNight = new Vector4(1f, 0f, 1f, 0f),
			Exposure = ambient.Exposure,
			ToneMappingMaxLinear = ambient.ToneMappingMaxLinear,
			LightColorDiffuse = ambient.SunDiffuseShare,
		};

		// Diagnostic A/B arms, not rendering options: they replace one document scalar so a run can
		// prove the sky is the model rather than a constant. Each prints what it replaced.
		if (ParseOverride("ISLAND_117_SUN_STRENGTH", atmosphere.SunStrength) is { } sunOverride)
		{
			Console.WriteLine($"diag     ISLAND_117_SUN_STRENGTH={sunOverride:0.####}: <SunStrength> {atmosphere.SunStrength:0.####} -> {sunOverride:0.####} (A/B arm for the atmosphere model, not a rendering option)");
			atmosphere.SunStrength = sunOverride;
		}
		if (ParseOverride("ISLAND_117_MIE_STRENGTH", atmosphere.MieStrength) is { } mieOverride)
		{
			Console.WriteLine($"diag     ISLAND_117_MIE_STRENGTH={mieOverride:0.####e+0}: <MieStrength> {atmosphere.MieStrength:0.####e+0} -> {mieOverride:0.####e+0} (A/B arm for the atmosphere model, not a rendering option)");
			atmosphere.MieStrength = mieOverride;
		}

		error = "";
		return atmosphere;
	}

	private static float? ParseOverride(string variable, float current)
	{
		string? text = ViewerSwitches.RawText(variable);
		if (string.IsNullOrWhiteSpace(text))
		{
			return null;
		}
		if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) && float.IsFinite(value))
		{
			return value;
		}
		Console.WriteLine($"NOT FOUND  {variable}='{text}' is not a number; the document's {current:0.####e+0} stays");
		return null;
	}

	/// <summary>One scalar of the block; a missing element takes the exe default and is printed.</summary>
	private static float Number(string block, string element, float fallback, string path)
	{
		Match match = Regex.Match(block, "<" + Regex.Escape(element) + ">([^<]*)</>", RegexOptions.CultureInvariant);
		if (match.Success && float.TryParse(match.Groups[1].Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
		{
			return value;
		}
		Log.Defaulted("DEF-AMBIENT-FIELD", "phys117.default." + element,
			$"atmosphere 117: <{element}> is absent from {path}'s <PhysicalAtmosphere>; the exe's block constructor default {fallback:0.######e+0} (0x1422f19d0) is used");
		return fallback;
	}

	/// <summary>One vector of the block (<c>&lt;x/&gt;&lt;y/&gt;&lt;z/&gt;</c>), same fallback rule.</summary>
	private static Vector3 Vector(string block, string element, Vector3 fallback, string path)
	{
		Match match = Regex.Match(
			block,
			"<" + Regex.Escape(element) + @">\s*<x>([^<]*)</>\s*<y>([^<]*)</>\s*<z>([^<]*)</>",
			RegexOptions.CultureInvariant);
		if (match.Success
			&& float.TryParse(match.Groups[1].Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float x)
			&& float.TryParse(match.Groups[2].Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float y)
			&& float.TryParse(match.Groups[3].Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float z))
		{
			return new Vector3(x, y, z);
		}
		Log.Defaulted("DEF-AMBIENT-FIELD", "phys117.default." + element,
			$"atmosphere 117: <{element}> is absent from {path}'s <PhysicalAtmosphere>; the exe's block constructor default ({fallback.X:0.######}, {fallback.Y:0.######}, {fallback.Z:0.######}) (0x1422f19d0) is used");
		return fallback;
	}

	/// <summary>
	/// Prints the model, the inputs it was built from and every gap. Called once, before the first
	/// frame, after <see cref="ComputeTransmittanceLut"/>/<see cref="ComputeMultiscatLut"/> ran.
	/// </summary>
	public void Report()
	{
		Vector3 irradiance = SunIrradianceScaled;
		Log.Info("phys117.block",
			$"atmosphere 117 model: <PhysicalAtmosphere> of {DocumentPath} - Rayleigh strength {RayleighStrength:0.####e+0}, scattering ({RayleighScattering.X:0.####}, {RayleighScattering.Y:0.####}, {RayleighScattering.Z:0.####}) 1/m, scale height {RayleighScaleHeight:0.###} m; " +
			$"Mie strength {MieStrength:0.####e+0}, G {MieG:0.###}, scale height {MieScaleHeight:0.###} m, scattering/absorption {MieScattering:0.###}/{MieAbsorption:0.###}; ozone strength {OzoneStrength:0.####e+0}, " +
			$"peak {OzonePeak:0.###} m, width {OzoneWidth:0.###} m, absorption ({OzoneAbsorption.X:0.####}, {OzoneAbsorption.Y:0.####}, {OzoneAbsorption.Z:0.####}); ground albedo ({GroundAlbedo.X:0.###}, {GroundAlbedo.Y:0.###}, {GroundAlbedo.Z:0.###}); " +
			$"radii {RadiusBottom:0.###}/{RadiusTop:0.###} m; custom layer strength {CustomStrength:0.###} height {CustomHeight:0.###} width {CustomWidth:0.###} " +
			$"(functions_atmosphere.fxh:127-189, constants_atmosphere.fxh:30-68 as filled by the document block; parser 0x1422f1ab0)");

		Log.Info("phys117.sunIrradiance",
			$"atmosphere 117 sun: cAtmosphereSunIrradiance ({irradiance.X:0.####}, {irradiance.Y:0.####}, {irradiance.Z:0.####}) = <SunIrradiance> ({SunIrradiance.X:0.####}, {SunIrradiance.Y:0.####}, {SunIrradiance.Z:0.####}) x <SunStrength> {SunStrength:0.####}; " +
			$"the sun's transmittance along the document direction ({SunDirection.X:0.####}, {SunDirection.Y:0.####}, {SunDirection.Z:0.####}) is ({SunTransmittance.X:0.####}, {SunTransmittance.Y:0.####}, {SunTransmittance.Z:0.####})");

		Vector3 zenith = SkyRadiance(new Vector3(0f, 1f, 0f));
		Vector3 horizon = SkyRadiance(new Vector3(0.866f, 0.02f, 0.5f));
		Vector3 sunOnly = SkyRadiance(Vector3.Normalize(TowardSun + new Vector3(0f, 0.15f, 0.35f)));
		Log.Info("phys117.skySample",
			$"atmosphere 117 sky (CPU evaluation of csComputeSky, linear radiance): zenith ({zenith.X:0.#####}, {zenith.Y:0.#####}, {zenith.Z:0.#####}), " +
			$"horizon ({horizon.X:0.#####}, {horizon.Y:0.#####}, {horizon.Z:0.#####}), 20 deg off the sun ({sunOnly.X:0.#####}, {sunOnly.Y:0.#####}, {sunOnly.Z:0.#####})");
		(Vector3 apTransmittance, Vector3 apInscatter) = Aerial(new Vector3(0f, 200f, 0f), new Vector3(0f, -0.2f, 0.98f), 300f);
		Log.Info("phys117.aerialSample",
			$"atmosphere 117 aerial perspective at 300 m (ComputeAtmosphereEnd, environment.fx:3180): transmittance ({apTransmittance.X:0.#####}, {apTransmittance.Y:0.#####}, {apTransmittance.Z:0.#####}), in-scatter ({apInscatter.X:0.#####e+0}, {apInscatter.Y:0.#####e+0}, {apInscatter.Z:0.#####e+0})");

		// The shipped light path: sky.fx:810-829 computes cLightBuffer[0].LgtDiffuse from the same
		// integral. The viewer keeps the document's <LightColor>/PI (see AmbientSettings.SunDiffuseShare).
		float muS = Math.Clamp(TowardSun.Y, 0.05f, 1f);
		Vector3 sunLight = LookupTransmittanceToSun(RadiusBottom, muS) * irradiance * AtmosphericLightSunFactor;
		string kept = LightColorDiffuse is { } lc
			? $"({lc.X:0.####}, {lc.Y:0.####}, {lc.Z:0.####}) = <LightColor>/PI"
			: "unavailable (the document carries no <LightColor>)";
		Log.Omission("RO-AMBIENT-FIELD", "phys117.lightcolor",
			$"atmosphere 117 sun light: the shipped path derives the sun's diffuse light from this model - cLightBuffer[0].LgtDiffuse = ATMOSPHERIC_LIGHT_SUN_FACTOR(1/PI) * transmittance * cAtmosphereSunIrradiance * sunStrength (sky.fx:810-824), " +
			$"which for this document is ({sunLight.X:0.####}, {sunLight.Y:0.####}, {sunLight.Z:0.####}) at muS {muS:0.####}. The viewer does NOT feed it to the surfaces: it keeps {kept} " +
			"as the sun's cLgtDiffuse, because that mapping is measured from the document's own tone-map pair while the exe's transfer of this field into cLightBuffer[0] was not read. " +
			"The model's transmittance is used inside the sky and the aerial perspective, where it belongs physically; switching the surface light to the shipped expression would change every island's exposure",
			Confidence.Inferred, "fx/sky.fx:810-829", "Environment/AmbientSettings.cs SunDiffuseShare");

		Log.Omission("RO-AMBIENT-FIELD", "phys117.constants",
			$"atmosphere 117 constants not in any shipped document: the block carries 17 elements and the shader's cbAtmosphere has 25 members. Four slots are never written by an element and take the block constructor's defaults (0x1422f19d0): " +
			$"radii 6,360,000/6,420,000 m (slots 0/1), ozone absorption (0.65, 1.88, 0.085) (slots 0x4c..0x54, the three floats immediately before <OzoneStrength> and the standard ozone cross-sections x 1e3), " +
			$"ozone peak 15,000 m / width 25,000 m (0x5c/0x60; 15,000 = 0.25 x (RadiusTop-RadiusBottom), exactly the shader's own comment at functions_atmosphere.fxh:84) and Mie scattering/absorption 4.0/0.4 (0x24/0x28, ratio 0.1). " +
			"Their pairing to cbAtmosphere members is positional and INFERRED - the engine's cbuffer fill was not traced - and each value is the exe's, not a substitute",
			Confidence.Inferred, "0x1422f19d0", "constants_atmosphere.fxh:30-68", "functions_atmosphere.fxh:84-85");

		Log.Omission("RO-AMBIENT-FIELD", "phys117.scale",
			$"atmosphere 117 <Scale> {Scale:0.####} and <NearFadeDist> {NearFadeDist:0.####} are read (block offsets 0x64/0x68, serializer 0x1422f1ab0) but no consumer was traced: the block itself already carries the two radii, so these two are distance knobs of the environment pass " +
			"(fx/environment.fx:3083-3122 cScatterFadeScatterDist/cScatterFadeScatterBlendDist and the distant-scatter band at :3112-3119, whose fill is not recovered). They are NOT applied: changing them changes no pixel yet, and the radii above are the exe defaults rather than a Scale multiple",
			Confidence.Unknown, "0x1422f1ab0", "fx/environment.fx:3083-3122");

		Log.Omission("RO-AMBIENT-FIELD", "phys117.luts",
			$"atmosphere 117 precomputation: the transmittance LUT ({TransmittanceWidth}x{TransmittanceHeight}) and the multi-scatter LUT ({MultiscatWidth}x{MultiscatHeight}) are computed on the CPU from this document by the shipped algorithms - csComputeTransmittanceLUT (sky.fx:556-606, 256 optical-depth steps) and " +
			"csComputeMultiscatLUT (sky.fx:647-776, 64 Hammersley directions x 8-32 ray steps, geometric series l2/(1-fms)) - because the engine creates them at run time and no shipped file carries a texel. Their sizes are viewer choices: no shipped file states the engine's. " +
			"MultiscatUVFromRMuS (functions_atmosphere.fxh:264-272) normalises by the transmittance LUT's size even when it addresses the multi-scatter LUT; this port normalises each by its own size",
			Confidence.Inferred, "fx/sky.fx:556-606", "fx/sky.fx:647-776");

		Log.Omission("RO-AMBIENT-FIELD", "phys117.unimplemented",
			"atmosphere 117 not implemented, read from the shader and left out on purpose: cAtmosphereMoonStrength / cAtmosphereMoonScatterFactor and the ASF_MOON path (functions_atmosphere.fxh:108-122, 159-178) - the viewer has no moon light, so cDayNight.w is 0 and the term would be 0 anyway; " +
			"ATMOSPHERE_STAR_LIGHT and the night sky box (sky.fx:914 multiplies the star term by 0); cAtmosphereDistantScatterStrength/Start/Dist (fx/environment.fx:3112-3119, a distance-scatter boost whose fill is not recovered); " +
			"cMinimumSkyLight (a sky-generation parameter in cbSkyGen, sky.fx:47, in no shipped document, so the minimum-brightness clamp at sky.fx:916-923 is skipped); the sun disc (AddSunDiskLight, fx/environment.fx:3198-3223) and the sky's SH convolution (ConvolveSkyIrradiance, sky.fx:944-1156), so AmbientRadianceSH still has no producer",
			Confidence.Verified, "functions_atmosphere.fxh:108-122", "fx/environment.fx:3198-3223", "fx/sky.fx:944-1156");
	}

	/// <summary>The sun's transmittance along the document direction, at the ground (<c>r = RadiusBottom</c>).</summary>
	public Vector3 SunTransmittance => LookupTransmittanceToSun(RadiusBottom, Math.Clamp(TowardSun.Y, -1f, 1f));
}
