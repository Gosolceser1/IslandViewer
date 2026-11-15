using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>
/// Anno 117's <c>&lt;PhysicalAtmosphere&gt;</c>: the Rayleigh/Mie/ozone single-scattering model of
/// <c>includes/functions_atmosphere.fxh</c> driven by the ambient document.
///
/// <para>
/// <b>The model.</b> <c>SampleAtmosphere</c> (<c>functions_atmosphere.fxh:127-189</c>), the
/// transmittance LUT of <c>csComputeTransmittanceLUT</c> (<c>fx/sky.fx:556-606</c>), the
/// multi-scatter LUT of <c>csComputeMultiscatLUT</c> (<c>fx/sky.fx:647-776</c>) and its two
/// consumers: <c>csComputeSky</c> (<c>fx/sky.fx:853-927</c>) for the sky, and
/// <c>ComputeAtmosphereEnd</c> (<c>fx/environment.fx:3180-3194</c>) for the aerial perspective of
/// every surface. Nothing here is 1800's keyframe scattering graph
/// (<c>functions_scattering.fxh</c>) and no value is typed in: every member is a document field or
/// an exe default with the instruction that stores it, and each of those is printed by
/// <see cref="Report"/>.
/// </para>
///
/// <para>
/// <b>Where the field-to-constant mapping comes from.</b> The 117 parser is a per-element
/// (de)serializer: <c>0x1422f1ab0</c> (728 B) loads the element name and its target offset, then
/// calls <c>0x1405015f0</c> (the comma-separated vector reader) or <c>0x140433c50</c> (the single
/// float reader). Every name is a <c>LEA</c> of a shipped string and every target a
/// <c>LEA [RBX+0xNN]</c>, so the block's layout is read off the instructions, not inferred. The
/// block's constructor <c>0x1422f19d0</c> stores the defaults for the four slots the document does
/// not carry. The mapping of the block onto <c>cbAtmosphere</c>'s declaration order
/// (<c>constants_atmosphere.fxh:30-68</c>) is then positional and is reported as INFERRED where the
/// two orders only agree by type.
/// </para>
/// </summary>
internal sealed partial class PhysicalAtmosphere
{
	/// <summary>The atmosphere-data constant of <c>functions_atmosphere.fxh:15</c> (1/π).</summary>
	public const float AtmosphericLightSunFactor = 1f / MathF.PI;

	/// <summary><c>ATMOSPHERE_MULTISCAT_MIN_MU_S</c> (<c>functions_atmosphere.fxh:11</c>).</summary>
	public const float MultiscatMinMuS = -0.25f;

	/// <summary><c>LookupTransmittanceToSun</c>'s <c>sunAngularRadius</c> (<c>functions_atmosphere.fxh:299</c>).</summary>
	public const float SunAngularRadius = 0.004675f;

	/// <summary>
	/// <c>ATMOSPHERE_STAR_LIGHT</c> (<c>functions_atmosphere.fxh:18</c>): <c>0.0005·(1,1,1)</c>, an
	/// "arbitrary constant" in the shader's own words. The star term itself is multiplied by
	/// <c>0</c> in <c>csComputeSky</c> (<c>sky.fx:914</c>), so it never reaches the sky.
	/// </summary>
	public const float StarLight = 0.0005f;

	/// <summary>Transmittance LUT size (viewer choice: the engine's own is not in any shipped file).</summary>
	public const int TransmittanceWidth = 256;
	public const int TransmittanceHeight = 64;

	/// <summary>
	/// Multi-scatter LUT size. <c>csComputeMultiscatLUT</c> is dispatched 1x1x64
	/// (<c>sky.fx:647</c>), so its texel count is whatever the target was created with; the engine's
	/// creation site is not recovered and 32x32 is this viewer's choice, printed by
	/// <see cref="Report"/>.
	/// </summary>
	public const int MultiscatWidth = 32;
	public const int MultiscatHeight = 32;

	/// <summary>The two LUTs' texel payloads, RGBA float, row-major, row 0 first.</summary>
	public float[] TransmittanceLut { get; private set; } = [];
	public float[] MultiscatLut { get; private set; } = [];

	// ------------------------------------------------------------------ the parsed block
	// Offsets are the targets of the serializer 0x1422f1ab0; see the class summary.

	/// <summary><c>&lt;GroundAlbedo&gt;</c> — serializer target <c>+0x18</c> (vector reader).</summary>
	public required Vector3 GroundAlbedo { get; init; }
	/// <summary><c>&lt;MieStrength&gt;</c> — <c>+0x34</c>.</summary>
	public required float MieStrength { get; set; }
	/// <summary><c>&lt;NearFadeDist&gt;</c> — <c>+0x68</c>. Read, no consumer traced (see <see cref="Report"/>).</summary>
	public required float NearFadeDist { get; init; }
	/// <summary><c>&lt;Scale&gt;</c> — <c>+0x64</c>. Read, no consumer traced (see <see cref="Report"/>).</summary>
	public required float Scale { get; init; }
	/// <summary><c>&lt;RayleighStrength&gt;</c> — <c>+0x48</c>.</summary>
	public required float RayleighStrength { get; init; }
	/// <summary><c>&lt;OzoneStrength&gt;</c> — <c>+0x58</c>.</summary>
	public required float OzoneStrength { get; init; }
	/// <summary><c>&lt;MieG&gt;</c> — <c>+0x30</c>.</summary>
	public required float MieG { get; init; }
	/// <summary><c>&lt;MieScaleHeight&gt;</c> — <c>+0x2c</c>.</summary>
	public required float MieScaleHeight { get; init; }
	/// <summary><c>&lt;RayleighScaleHeight&gt;</c> — <c>+0x44</c>.</summary>
	public required float RayleighScaleHeight { get; init; }
	/// <summary><c>&lt;RayleighScattering&gt;</c> — <c>+0x38</c> (vector reader).</summary>
	public required Vector3 RayleighScattering { get; init; }
	/// <summary><c>&lt;SunIrradiance&gt;</c> — <c>+0x08</c> (vector reader).</summary>
	public required Vector3 SunIrradiance { get; init; }
	/// <summary><c>&lt;SunStrength&gt;</c> — <c>+0x14</c>.</summary>
	public required float SunStrength { get; set; }
	/// <summary><c>&lt;CustomScattering&gt;</c> — <c>+0x6c</c> (vector reader).</summary>
	public required Vector3 CustomScattering { get; init; }
	/// <summary><c>&lt;CustomAbsorption&gt;</c> — <c>+0x7c</c> (vector reader).</summary>
	public required Vector3 CustomAbsorption { get; init; }
	/// <summary><c>&lt;CustomStrength&gt;</c> — <c>+0x8c</c>.</summary>
	public required float CustomStrength { get; init; }
	/// <summary><c>&lt;CustomHeight&gt;</c> — <c>+0x78</c>.</summary>
	public required float CustomHeight { get; init; }
	/// <summary><c>&lt;CustomWidth&gt;</c> — <c>+0x88</c>.</summary>
	public required float CustomWidth { get; init; }

	// ------------------------------------------------------------------ derived, from the exe defaults

	/// <summary><c>+0x00</c> of the block: 6,360,000 m (<c>0x1422f19d0</c> slot 0).</summary>
	public required float RadiusBottom { get; init; }
	/// <summary><c>+0x04</c>: 6,420,000 m (<c>0x1422f19d0</c> slot 1).</summary>
	public required float RadiusTop { get; init; }
	/// <summary><c>+0x4c..+0x54</c>: the ozone absorption triple (0.65, 1.88, 0.085).</summary>
	public required Vector3 OzoneAbsorption { get; init; }
	/// <summary><c>+0x5c</c>: 15,000 m — <c>0.25·(RadiusTop−RadiusBottom)</c>, exactly what the shader comment states.</summary>
	public required float OzonePeak { get; init; }
	/// <summary><c>+0x60</c>: 25,000 m.</summary>
	public required float OzoneWidth { get; init; }
	/// <summary><c>+0x24</c>: 4.0 — Mie scattering coefficient.</summary>
	public required float MieScattering { get; init; }
	/// <summary><c>+0x28</c>: 0.4 — Mie absorption coefficient.</summary>
	public required float MieAbsorption { get; init; }

	// ------------------------------------------------------------------ the rest of cbAtmosphere

	/// <summary><c>cGroundColorAmbient</c> (<c>fx/sky.fx:42</c>): <c>&lt;GroundColorAmbient&gt;</c>.</summary>
	public required Vector3 GroundColorAmbient { get; init; }
	/// <summary><c>cLgtDirectionUncapped</c> (<c>constants.fxh:134</c>): the direction the sun's light travels.</summary>
	public required Vector3 SunDirection { get; init; }
	/// <summary><c>&lt;MoonDirection&gt;</c>; read but only reported (the moon path is not implemented).</summary>
	public required Vector3 MoonDirection { get; init; }
	/// <summary><c>cDayNight</c> (<c>constants.fxh:84</c>) — the viewer's neutral day identity.</summary>
	public required Vector4 DayNight { get; init; }
	/// <summary>The document path the block came from.</summary>
	public required string DocumentPath { get; init; }
	/// <summary>The four <c>&lt;Info&gt;</c> fields the sky pass also needs, for the report.</summary>
	public required float? Exposure { get; init; }
	public required float? ToneMappingMaxLinear { get; init; }
	/// <summary>The document's <c>&lt;LightColor&gt;/PI</c>, i.e. what the viewer feeds as cLgtDiffuse.</summary>
	public Vector3? LightColorDiffuse { get; init; }

	/// <summary>The document's <c>&lt;PhysicalAtmosphere&gt;</c> text, for the per-field report.</summary>
	public required string Block { get; init; }

	/// <summary>
	/// <c>cAtmosphereSunIrradiance</c>: <c>&lt;SunIrradiance&gt; × &lt;SunStrength&gt;</c>. INFERRED:
	/// the block carries both fields and <c>cbAtmosphere</c> has one member; the shader multiplies the
	/// member by the scattering (never by a strength of its own), so the product is the only reading
	/// that consumes both.
	/// </summary>
	public Vector3 SunIrradianceScaled => SunIrradiance * SunStrength;

	/// <summary>The sun's unit vector toward the light: <c>-cSunDirection</c> (<c>functions_atmosphere.fxh:57</c>).</summary>
	public Vector3 TowardSun => -SunDirection;

	/// <summary>The definition of one pixel of <c>cbAtmosphere</c>: 96 dwords (384 B).</summary>
	public const int RegisterCount = 96;

	/// <summary>
	/// The 96 dwords of the physical frame block in the order the shaders declare it
	/// (<see cref="Shaders.AerialPerspective"/> / <see cref="Shaders.PhysicalSky"/>): the camera and
	/// day/night header first, then <c>cbAtmosphere</c> verbatim
	/// (<c>constants_atmosphere.fxh:30-68</c>).
	/// </summary>
	public float[] Registers(
		Matrix4x4 inverseViewProjection,
		Vector3 cameraPosition,
		float nearPlane,
		float farPlane,
		float nearFadeStart,
		float seaLevel)
	{
		float[] r = new float[RegisterCount];
		Write(inverseViewProjection, cameraPosition, nearPlane, farPlane, nearFadeStart, seaLevel, r);
		return r;
	}

	/// <summary>Writes the block into an existing array (one frame slot of a constant buffer).</summary>
	public void Write(
		Matrix4x4 inverseViewProjection,
		Vector3 cameraPosition,
		float nearPlane,
		float farPlane,
		float nearFadeStart,
		float seaLevel,
		Span<float> r)
	{
		int d = 0;
		r[d++] = inverseViewProjection.M11; r[d++] = inverseViewProjection.M12; r[d++] = inverseViewProjection.M13; r[d++] = inverseViewProjection.M14;
		r[d++] = inverseViewProjection.M21; r[d++] = inverseViewProjection.M22; r[d++] = inverseViewProjection.M23; r[d++] = inverseViewProjection.M24;
		r[d++] = inverseViewProjection.M31; r[d++] = inverseViewProjection.M32; r[d++] = inverseViewProjection.M33; r[d++] = inverseViewProjection.M34;
		r[d++] = inverseViewProjection.M41; r[d++] = inverseViewProjection.M42; r[d++] = inverseViewProjection.M43; r[d++] = inverseViewProjection.M44;
		r[d++] = cameraPosition.X; r[d++] = cameraPosition.Y; r[d++] = cameraPosition.Z; r[d++] = 1f;
		r[d++] = SunDirection.X; r[d++] = SunDirection.Y; r[d++] = SunDirection.Z; r[d++] = 0f;
		r[d++] = MoonDirection.X; r[d++] = MoonDirection.Y; r[d++] = MoonDirection.Z; r[d++] = 0f;
		r[d++] = DayNight.X; r[d++] = DayNight.Y; r[d++] = DayNight.Z; r[d++] = DayNight.W;
		r[d++] = nearPlane; r[d++] = farPlane; r[d++] = nearFadeStart; r[d++] = seaLevel;

		Vector3 irradiance = SunIrradianceScaled;
		r[d++] = irradiance.X; r[d++] = irradiance.Y; r[d++] = irradiance.Z; r[d++] = RadiusBottom;
		r[d++] = GroundAlbedo.X; r[d++] = GroundAlbedo.Y; r[d++] = GroundAlbedo.Z; r[d++] = RadiusTop;
		r[d++] = RayleighScattering.X; r[d++] = RayleighScattering.Y; r[d++] = RayleighScattering.Z; r[d++] = RayleighScaleHeight;
		r[d++] = OzoneAbsorption.X; r[d++] = OzoneAbsorption.Y; r[d++] = OzoneAbsorption.Z; r[d++] = OzoneStrength;
		r[d++] = OzonePeak; r[d++] = OzoneWidth; r[d++] = MieScattering; r[d++] = MieAbsorption;
		r[d++] = MieScaleHeight; r[d++] = MieG; r[d++] = MieStrength; r[d++] = RayleighStrength;
		// Moon, star and distant-scatter terms: no shipped file carries them and neither the moon path
		// nor the distance-scatter boost is implemented, so they are 0 and Report says so.
		r[d++] = 0f; r[d++] = 0f; r[d++] = 0f; r[d++] = 0f;
		r[d++] = 0f; r[d++] = 0f; r[d++] = 0f; r[d++] = 0f;
		r[d++] = CustomScattering.X; r[d++] = CustomScattering.Y; r[d++] = CustomScattering.Z; r[d++] = CustomHeight;
		r[d++] = CustomAbsorption.X; r[d++] = CustomAbsorption.Y; r[d++] = CustomAbsorption.Z; r[d++] = CustomWidth;
		r[d++] = CustomStrength;
	}

	// ------------------------------------------------------------------ the model (CPU)

	/// <summary><c>CalculateOzoneDensity</c> (<c>functions_atmosphere.fxh:81-87</c>): the tent function.</summary>
	public float OzoneDensity(float height) => MathF.Max(0f, 1f - MathF.Abs(height - OzonePeak) / OzoneWidth);

	/// <summary><c>CalculateCustomLayerDensity</c> (<c>functions_atmosphere.fxh:91-104</c>).</summary>
	public float CustomDensity(float height) =>
		CustomWidth <= 0f || CustomStrength <= 0f
			? 0f
			: CustomStrength * MathF.Exp(-MathF.Abs(height - CustomPeak) / CustomWidth);

	/// <summary><c>cAtmosphereCustomLayerHeight</c> — the block's <c>&lt;CustomHeight&gt;</c>.</summary>
	public float CustomPeak => CustomHeight;

	/// <summary><c>DistanceToAtmosphereTop</c> (<c>functions_atmosphere.fxh:203-207</c>).</summary>
	public float DistanceToTop(float r, float mu)
	{
		float d = r * r * (mu * mu - 1f) + RadiusTop * RadiusTop;
		return MathF.Max(-r * mu + MathF.Sqrt(MathF.Max(d, 0f)), 0f);
	}

	/// <summary><c>DistanceToAtmosphereBottom</c> (<c>functions_atmosphere.fxh:211-215</c>).</summary>
	public float DistanceToBottom(float r, float mu)
	{
		float d = r * r * (mu * mu - 1f) + RadiusBottom * RadiusBottom;
		return MathF.Max(-r * mu - MathF.Sqrt(MathF.Max(d, 0f)), 0f);
	}

	/// <summary><c>AtmosphereRayIntersectsGround</c> (<c>functions_atmosphere.fxh:219-222</c>).</summary>
	public static bool IntersectsGround(float r, float mu, float radiusBottom) =>
		mu < 0f && r * r * (mu * mu - 1f) + radiusBottom * radiusBottom >= 0f;

	/// <summary><c>DistanceToAtmosphereBoundary</c> (<c>functions_atmosphere.fxh:226-231</c>).</summary>
	public float DistanceToBoundary(float r, float mu, bool intersectsGround) =>
		intersectsGround ? DistanceToBottom(r, mu) : DistanceToTop(r, mu);

	/// <summary><c>ComputeHGPhase</c> (<c>functions_volumetric.fxh:116-121</c>).</summary>
	public static float HgPhase(float g, float nu)
	{
		float gg = g * g;
		return 1f / (4f * MathF.PI) * (1f - gg) / MathF.Pow(MathF.Max(1f + gg - 2f * g * nu, 1e-12f), 1.5f);
	}

	/// <summary><c>TransmittanceUVFromRay</c> (<c>functions_atmosphere.fxh:235-260</c>), including the
	/// 0.01 scale that keeps the products out of float precision trouble.</summary>
	private (float U, float V) TransmittanceUv(float r, float mu)
	{
		const float scale = 0.01f;
		float top = scale * RadiusTop;
		float bot = scale * RadiusBottom;
		float h = MathF.Sqrt(top * top - bot * bot) / scale;
		float rho = MathF.Sqrt(MathF.Max(scale * scale * r * r - bot * bot, 0f)) / scale;
		float xr = rho / h;
		float d = DistanceToTop(r, mu);
		float dmin = RadiusTop - r;
		float dmax = rho + h;
		float xmu = (d - dmin) / (dmax - dmin);
		return (UnitRange(xmu, TransmittanceWidth), UnitRange(xr, TransmittanceHeight));
	}

	/// <summary><c>UVFromUnitRange</c> (<c>functions_atmosphere.fxh:196-199</c>).</summary>
	private static float UnitRange(float x, int size) => 0.5f / size + x * (1f - 1f / size);

	/// <summary>
	/// <c>MultiscatUVFromRMuS</c> (<c>functions_atmosphere.fxh:264-272</c>). The shipped function
	/// normalises by <c>cAtmosphereTransmittanceLUT</c>'s dimensions even though it addresses the
	/// multi-scatter LUT (<c>:257-259</c>), which is only correct when the two LUTs have the same
	/// size; this port normalises each by its own size and <see cref="Report"/> prints the choice.
	/// </summary>
	private (float U, float V) MultiscatUv(float r, float muS)
	{
		float xmu = LinearStep(MultiscatMinMuS, 1f, muS);
		float xr = LinearStep(RadiusBottom, RadiusTop, r);
		return (UnitRange(xmu, MultiscatWidth), UnitRange(xr, MultiscatHeight));
	}

	/// <summary><c>LinearStep</c> (<c>functions.fxh</c>): the clamp of the ramp between two edges.</summary>
	public static float LinearStep(float edge0, float edge1, float x) =>
		edge0 == edge1 ? (x < edge0 ? 0f : 1f) : Math.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);

	/// <summary><c>SmoothStep</c>: the hermite ramp.</summary>
	public static float SmoothStep(float edge0, float edge1, float x)
	{
		float t = LinearStep(edge0, edge1, x);
		return t * t * (3f - 2f * t);
	}

	/// <summary><c>LookupTransmittanceToAtmosphereTop</c> (<c>functions_atmosphere.fxh:287-291</c>).</summary>
	public Vector3 LookupTransmittanceToTop(float r, float mu)
	{
		(float u, float v) = TransmittanceUv(r, mu);
		return SampleLut(TransmittanceLut, TransmittanceWidth, TransmittanceHeight, u, v);
	}

	/// <summary><c>LookupTransmittanceToSun</c> (<c>functions_atmosphere.fxh:295-307</c>).</summary>
	public Vector3 LookupTransmittanceToSun(float r, float muS)
	{
		float sinTH = RadiusBottom / r;
		float cosTH = -MathF.Sqrt(MathF.Max(1f - sinTH * sinTH, 0f));
		Vector3 toTop = LookupTransmittanceToTop(r, muS);
		float visible = SmoothStep(-sinTH * SunAngularRadius, sinTH * SunAngularRadius, muS - cosTH);
		return toTop * visible;
	}

	/// <summary>Bilinear sample of an RGBA float LUT, clamp to edge (the shipped <c>cLinearClampSampler</c>).</summary>
	private static Vector3 SampleLut(float[] lut, int width, int height, float u, float v)
	{
		float x = Math.Clamp(u * width - 0.5f, 0f, width - 1f);
		float y = Math.Clamp(v * height - 0.5f, 0f, height - 1f);
		int x0 = (int)MathF.Floor(x);
		int y0 = (int)MathF.Floor(y);
		int x1 = Math.Min(x0 + 1, width - 1);
		int y1 = Math.Min(y0 + 1, height - 1);
		float fx = x - x0;
		float fy = y - y0;
		Vector3 a = Texel(lut, width, x0, y0);
		Vector3 b = Texel(lut, width, x1, y0);
		Vector3 c = Texel(lut, width, x0, y1);
		Vector3 d = Texel(lut, width, x1, y1);
		return Vector3.Lerp(Vector3.Lerp(a, b, fx), Vector3.Lerp(c, d, fx), fy);
	}

	private static Vector3 Texel(float[] lut, int width, int x, int y)
	{
		int i = (y * width + x) * 4;
		return new Vector3(lut[i], lut[i + 1], lut[i + 2]);
	}

	/// <summary>
	/// <c>RayFromTransmittanceUV</c> (<c>fx/sky.fx:521-552</c>): the inverse of
	/// <see cref="TransmittanceUv"/> that <c>csComputeTransmittanceLUT</c> integrates.
	/// </summary>
	private void RayFromTransmittanceUv(float xmu, float xr, out float r, out float mu)
	{
		const float scale = 0.01f;
		float top = scale * RadiusTop;
		float bot = scale * RadiusBottom;
		float h = MathF.Sqrt(top * top - bot * bot) / scale;
		float rho = h * xr;
		r = MathF.Sqrt(scale * scale * rho * rho + bot * bot) / scale;
		float dmin = RadiusTop - r;
		float dmax = rho + h;
		float d = dmin + xmu * (dmax - dmin);
		mu = d == 0f ? 1f : (h * h - rho * rho - d * d) / (2f * r * d);
		mu = Math.Clamp(mu, -1f, 1f);
	}

	/// <summary>
	/// <c>csComputeTransmittanceLUT</c> (<c>fx/sky.fx:556-606</c>): 256 stratified steps of the
	/// optical depth of the three media to the top of the atmosphere, combined into the transmittance
	/// with the strengths and the per-medium coefficients.
	/// </summary>
	public void ComputeTransmittanceLut()
	{
		float[] lut = new float[TransmittanceWidth * TransmittanceHeight * 4];
		const int sampleCount = 256;
		for (int y = 0; y < TransmittanceHeight; y++)
		{
			float xr = y / (float)(TransmittanceHeight - 1);
			for (int x = 0; x < TransmittanceWidth; x++)
			{
				float xmu = x / (float)(TransmittanceWidth - 1);
				RayFromTransmittanceUv(xmu, xr, out float r, out float mu);

				float odMie = 0f, odOzone = 0f, odRayleigh = 0f, odCustom = 0f;
				float dx = DistanceToTop(r, mu) / sampleCount;
				for (int i = 0; i <= sampleCount; i++)
				{
					float di = i * dx;
					float ri = MathF.Sqrt(di * di + 2f * r * mu * di + r * r) - RadiusBottom;
					float wi = i == 0 || i == sampleCount ? 0.5f : 1f;
					float densityRayleigh = Math.Clamp(MathF.Exp(-ri / RayleighScaleHeight), 0f, 1f);
					float densityMie = Math.Clamp(MathF.Exp(-ri / MieScaleHeight), 0f, 1f);
					float densityOzone = Math.Clamp(OzoneDensity(ri), 0f, 1f);
					float densityCustom = Math.Clamp(CustomDensity(ri), 0f, 1f);
					odOzone += dx * wi * densityOzone;
					odRayleigh += dx * wi * densityRayleigh;
					odMie += dx * wi * densityMie;
					odCustom += dx * wi * densityCustom;
				}

				Vector3 tau =
					RayleighScattering * (RayleighStrength * odRayleigh)
					+ new Vector3(MieScattering + MieAbsorption) * (MieStrength * odMie)
					+ OzoneAbsorption * (OzoneStrength * odOzone)
					+ (CustomScattering + CustomAbsorption) * odCustom;
				Vector3 t = new(MathF.Exp(-tau.X), MathF.Exp(-tau.Y), MathF.Exp(-tau.Z));
				int i4 = (y * TransmittanceWidth + x) * 4;
				lut[i4] = t.X;
				lut[i4 + 1] = t.Y;
				lut[i4 + 2] = t.Z;
				lut[i4 + 3] = 1f;
			}
		}
		TransmittanceLut = lut;
	}

	/// <summary>
	/// <c>csComputeMultiscatLUT</c> (<c>fx/sky.fx:647-776</c>): for every (r, muS) texel, 64
	/// Hammersley directions over the sphere are integrated through the atmosphere (with the ground
	/// albedo's Lambertian reflection when they hit it), and the geometric series
	/// <c>l2 / (1 - fms)</c> is stored. This is the multi-scattering term ASF_MULTI reads, computed
	/// from the same document parameters rather than loaded from a file.
	/// </summary>
	public void ComputeMultiscatLut()
	{
		if (TransmittanceLut.Length == 0)
		{
			ComputeTransmittanceLut();
		}
		float[] lut = new float[MultiscatWidth * MultiscatHeight * 4];
		const int sphereSamples = 64;
		const float sphereSolidAngle = 4f * MathF.PI;
		const float isoPhase = 1f / sphereSolidAngle;

		for (int y = 0; y < MultiscatHeight; y++)
		{
			float xr = y / (float)(MultiscatHeight - 1);
			for (int x = 0; x < MultiscatWidth; x++)
			{
				float xmu = x / (float)(MultiscatWidth - 1);
				float r = RadiusBottom + xr * (RadiusTop - RadiusBottom);
				float muS = MultiscatMinMuS + xmu * (1f - MultiscatMinMuS);

				Vector3 l2 = Vector3.Zero;
				Vector3 fms = Vector3.Zero;
				for (uint i = 0; i < sphereSamples; i++)
				{
					// UniformSphereSample (fx/sky.fx:612-636): the Hammersley sequence on the sphere.
					Vector2 ham = Hammersley(i, sphereSamples);
					float phi = ham.X * 2f * MathF.PI;
					float yy = -1f + 2f * ham.Y;
					float st = MathF.Sqrt(MathF.Max(1f - yy * yy, 0f));
					float sx = st * MathF.Cos(phi);
					float sz = st * MathF.Sin(phi);

					float mu = yy;
					float nu = yy * muS + sx * MathF.Sqrt(MathF.Max(1f - muS * muS, 0f));

					bool intersectsGround = IntersectsGround(r, mu, RadiusBottom);
					float dist = DistanceToBoundary(r, mu, intersectsGround);
					int numRaySamples = (int)MathF.Round(Math.Clamp(0.0001f * dist, 0f, 1f) * (32f - 8f) + 8f);
					float dx = dist / numRaySamples;

					Vector3 transmittance = Vector3.One;
					Vector3 lf = Vector3.Zero;
					Vector3 lprime = Vector3.Zero;
					for (int j = 0; j < numRaySamples; j++)
					{
						float di = j * dx;
						float ri = Math.Clamp(MathF.Sqrt(di * di + 2f * r * mu * di + r * r), RadiusBottom, RadiusTop);
						float hi = ri - RadiusBottom;
						float muSi = Math.Clamp((r * muS + di * nu) / ri, -1f, 1f);

						float densityRayleigh = RayleighStrength * MathF.Exp(-hi / RayleighScaleHeight);
						float densityMie = MieStrength * MathF.Exp(-hi / MieScaleHeight);
						float densityOzone = OzoneStrength * OzoneDensity(hi);
						float densityCustom = CustomDensity(hi);

						Vector3 extinction = new Vector3(MieAbsorption + MieScattering) * densityMie
							+ new Vector3(MieAbsorption) * densityCustom
							+ RayleighScattering * densityRayleigh
							+ OzoneAbsorption * densityOzone
							+ CustomAbsorption * densityCustom;
						Vector3 scattering = new Vector3(MieScattering) * densityMie
							+ RayleighScattering * densityRayleigh
							+ CustomScattering * densityCustom;
						Vector3 inscat = scattering * isoPhase * LookupTransmittanceToSun(ri, muSi);

						IntegrateStep(scattering, extinction, dx, ref lf, ref transmittance, integrateTransmittance: false);
						IntegrateStep(inscat, extinction, dx, ref lprime, ref transmittance, integrateTransmittance: true);
					}

					if (intersectsGround)
					{
						float ri = RadiusBottom;
						float muSi = Math.Clamp((r * muS + dist * nu) / ri, -1f, 1f);
						Vector3 light = LookupTransmittanceToSun(ri, muSi);
						Vector3 l0 = GroundAlbedo * light * MathF.Max(muSi, 0f) / MathF.PI;
						lprime += transmittance * l0;
					}

					lprime *= isoPhase;
					lf *= isoPhase;
					l2 += lprime;
					fms += lf;
				}

				l2 *= sphereSolidAngle / sphereSamples;
				fms *= sphereSolidAngle / sphereSamples;
				Vector3 sum = new(
					l2.X / MathF.Max(1f - fms.X, 1e-6f),
					l2.Y / MathF.Max(1f - fms.Y, 1e-6f),
					l2.Z / MathF.Max(1f - fms.Z, 1e-6f));
				int i4 = (y * MultiscatWidth + x) * 4;
				lut[i4] = sum.X;
				lut[i4 + 1] = sum.Y;
				lut[i4 + 2] = sum.Z;
				lut[i4 + 3] = 1f;
			}
		}
		MultiscatLut = lut;
	}

	/// <summary><c>Hammersley</c> (<c>defines.fxh</c>): radical inverse base 2.</summary>
	private static Vector2 Hammersley(uint i, uint count)
	{
		uint bits = i;
		bits = (bits << 16) | (bits >> 16);
		bits = ((bits & 0x55555555u) << 1) | ((bits & 0xAAAAAAAAu) >> 1);
		bits = ((bits & 0x33333333u) << 2) | ((bits & 0xCCCCCCCCu) >> 2);
		bits = ((bits & 0x0F0F0F0Fu) << 4) | ((bits & 0xF0F0F0F0u) >> 4);
		bits = ((bits & 0x00FF00FFu) << 8) | ((bits & 0xFF00FF00u) >> 8);
		return new Vector2(i / (float)count, bits * 2.3283064365386963e-10f);
	}

	/// <summary>
	/// <c>IntegrateStep</c> (<c>functions_volumetric.fxh:75-98</c>) with
	/// <c>BETTER_SCATTER_INTEGRATION</c> defined: the analytic per-step in-scatter
	/// <c>incomingLight·(1 − e^{−σ·ds})/σ</c> multiplied by the accumulated transmittance.
	/// </summary>
	private static void IntegrateStep(Vector3 incomingLight, Vector3 extinction, float stepLength, ref Vector3 accumLight, ref Vector3 transmittance, bool integrateTransmittance)
	{
		Vector3 transmittanceStep = new(
			MathF.Exp(-extinction.X * stepLength),
			MathF.Exp(-extinction.Y * stepLength),
			MathF.Exp(-extinction.Z * stepLength));
		bool negligible = extinction.LengthSquared() < 1e-5f * 1e-5f;
		if (!negligible)
		{
			Vector3 inScatter = new(
				incomingLight.X * (1f - transmittanceStep.X) / extinction.X,
				incomingLight.Y * (1f - transmittanceStep.Y) / extinction.Y,
				incomingLight.Z * (1f - transmittanceStep.Z) / extinction.Z);
			accumLight += transmittance * inScatter;
		}
		if (integrateTransmittance)
		{
			transmittance = new Vector3(
				transmittance.X * transmittanceStep.X,
				transmittance.Y * transmittanceStep.Y,
				transmittance.Z * transmittanceStep.Z);
		}
	}

	/// <summary>
	/// <c>csComputeSky</c> (<c>fx/sky.fx:853-927</c>) on the CPU, used only to print what the sky pass
	/// should produce (and to check the frame against it).
	/// </summary>
	public Vector3 SkyRadiance(Vector3 direction, bool multiscatter = true)
	{
		float r = RadiusBottom; // GROUND_HEIGHT 0 (sky.fx:791)
		float mu = direction.Y;
		Vector3 toSun = TowardSun;
		float muS = toSun.Y;
		float nuS = Vector3.Dot(toSun, direction);
		float rayleighPhase = 3f * (1f + nuS * nuS) / (16f * MathF.PI);
		float miePhase = HgPhase(MieG, nuS);
		bool intersectsGround = IntersectsGround(r, mu, RadiusBottom);
		float dist = DistanceToBoundary(r, mu, intersectsGround);

		Vector3 transmittance = Vector3.One;
		Vector3 inscatter = Vector3.Zero;
		float stepLength = 10f;
		float t = 0f;
		while (t < dist)
		{
			Sample(r, mu, muS, nuS, rayleighPhase, miePhase, t, multiscatter, out Vector3 vsInscatter, out Vector3 vsExtinction);
			IntegrateStep(vsInscatter, vsExtinction, stepLength, ref inscatter, ref transmittance, integrateTransmittance: true);
			t += stepLength;
			stepLength *= 1.1f;
		}

		if (intersectsGround)
		{
			float ri = RadiusBottom;
			float muSi = Math.Clamp((r * muS + dist * nuS) / ri, -1f, 1f);
			Vector3 light = LookupTransmittanceToSun(ri, muSi) * SunIrradianceScaled;
			Vector3 l0 = GroundColorAmbient * light * MathF.Max(muSi, 0f) / MathF.PI;
			inscatter += transmittance * l0;
		}
		return inscatter;
	}

	/// <summary><c>SampleAtmosphere</c> (<c>functions_atmosphere.fxh:127-189</c>) without the moon and
	/// custom terms the viewer leaves at 0.</summary>
	private void Sample(float r, float mu, float muS, float nuS, float rayleighPhase, float miePhase, float d, bool multiscatter, out Vector3 inscatter, out Vector3 extinction)
	{
		float rd = Math.Clamp(MathF.Sqrt(d * d + 2f * r * mu * d + r * r), RadiusBottom, RadiusTop);
		float muSd = Math.Clamp((r * muS + d * nuS) / rd, -1f, 1f);
		float height = rd - RadiusBottom;
		float rayleighDensity = RayleighStrength * MathF.Exp(-height / RayleighScaleHeight);
		float mieDensity = MieStrength * MathF.Exp(-height / MieScaleHeight);

		extinction = new Vector3(MieAbsorption + MieScattering) * mieDensity + RayleighScattering * rayleighDensity;
		Vector3 mieScatter = new Vector3(MieScattering) * mieDensity;
		Vector3 rayleighScatter = RayleighScattering * rayleighDensity;

		float ozoneDensity = OzoneStrength * OzoneDensity(height);
		extinction += OzoneAbsorption * ozoneDensity;

		Vector3 sunTransmittance = LookupTransmittanceToSun(rd, muSd);
		Vector3 incomingLight = SunIrradianceScaled * sunTransmittance;
		Vector3 scattering = mieScatter * miePhase + rayleighScatter * rayleighPhase;
		inscatter = scattering * incomingLight;

		if (multiscatter && MultiscatLut.Length > 0)
		{
			(float u, float v) = MultiscatUv(rd, muSd);
			Vector3 multi = SampleLut(MultiscatLut, MultiscatWidth, MultiscatHeight, u, v) * (rayleighScatter + mieScatter);
			inscatter += multi * SunIrradianceScaled;
		}
	}

	/// <summary>
	/// The aerial perspective of <c>ComputeAtmosphereEnd</c> (<c>fx/environment.fx:3180-3194</c>):
	/// the transmittance and in-scatter of the ray from the camera to <paramref name="endDistance"/>.
	/// </summary>
	public (Vector3 Transmittance, Vector3 Inscatter) Aerial(Vector3 cameraPosition, Vector3 direction, float endDistance)
	{
		float r0 = RadiusBottom + cameraPosition.Y;
		float mu = direction.Y;
		bool intersectsGround = endDistance > 0f || IntersectsGround(r0, mu, RadiusBottom);
		float dist = endDistance > 0f ? endDistance : DistanceToBoundary(r0, mu, intersectsGround);

		Vector3 toSun = TowardSun;
		float muS = toSun.Y;
		float nuS = Vector3.Dot(toSun, direction);
		float rayleighPhase = 3f * (1f + nuS * nuS) / (16f * MathF.PI);
		float miePhase = HgPhase(MieG, nuS);

		Vector3 transmittance = Vector3.One;
		Vector3 inscatter = Vector3.Zero;
		float stepLength = MathF.Max(40f, 0.02f * 0f);
		float t = 0f;
		while (t < dist)
		{
			Sample(r0, mu, muS, nuS, rayleighPhase, miePhase, t, multiscatter: true, out Vector3 vsInscatter, out Vector3 vsExtinction);
			IntegrateStep(vsInscatter, vsExtinction, stepLength, ref inscatter, ref transmittance, integrateTransmittance: true);
			t += stepLength;
			stepLength = MathF.Max(stepLength, 0.05f * t);
			if (transmittance.LengthSquared() < 1e-8f)
			{
				break;
			}
		}
		return (transmittance, inscatter);
	}
}
