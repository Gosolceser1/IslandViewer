// Anno 117's physical atmosphere, ported from the shipped shaders:
//   include/functions_atmosphere.fxh  (SampleAtmosphere, the transmittance and multi-scatter lookups)
//   include/constants_atmosphere.fxh  (cbAtmosphere, declaration order and packing)
//   fx/sky.fx                        (csComputeSky: the sky radiance in one direction)
//   fx/environment.fx                (ComputeAtmosphereEnd: the aerial perspective of a surface)
//
// Two entry points share this file: PhysicalSkyPS writes the sky behind the geometry, and
// AerialPerspectivePS composites the same model over the opaque scene. Both read the same
// cbAtmosphere block and the same two LUTs (Environment/PhysicalAtmosphere.cs computes the LUTs on
// the CPU with the shipped algorithms, because the engine creates them at run time).
//
// ASCII only: Vortice.Dxc marshals the source as UTF-8 but sizes it in characters
// (docs/anno1800/process/D3D12-RULES.md section 4).

cbuffer PhysicalFrame : register(b0)
{
    row_major float4x4 cMtxViewProjInv;   // constants.fxh:231
    float4 cCameraPosition;               // constants.fxh:215 (w unused)
    float4 cSunDirection;                 // constants.fxh:134, direction of travel (xyz; w unused)
    float4 cMoonDirection;                // <MoonDirection> (xyz; w unused)
    float4 cDayNight;                     // constants.fxh:84
    float4 cCameraNearFar;                // x near, y far, z near-fade start, w unused

    // constants_atmosphere.fxh:30-68, verbatim declaration order.
    float3 cAtmosphereSunIrradiance;
    float  cAtmosphereRadiusBottom;

    float3 cAtmosphereGroundAlbedo;
    float  cAtmosphereRadiusTop;

    float3 cAtmosphereRayleighScattering;
    float  cAtmosphereRayleighScaleHeight;

    float3 cAtmosphereOzoneAbsorption;
    float  cAtmosphereOzoneStrength;

    float  cAtmosphereOzonePeak;
    float  cAtmosphereOzoneWidth;
    float  cAtmosphereMieScattering;
    float  cAtmosphereMieAbsorption;

    float  cAtmosphereMieScaleHeight;
    float  cAtmosphereMieG;
    float  cAtmosphereMieStrength;
    float  cAtmosphereRayleighStrength;

    float3 cAtmosphereMoonStrength;
    float  cAtmosphereMoonScatterFactor;

    float  cAtmosphereStarLight;
    float  cAtmosphereDistantScatterStrength;
    float  cAtmosphereDistantScatterStart;
    float  cAtmosphereDistantScatterDist;

    float3 cAtmosphereCustomLayerScattering;
    float  cAtmosphereCustomLayerHeight;

    float3 cAtmosphereCustomLayerAbsorption;
    float  cAtmosphereCustomLayerWidth;

    float  cAtmosphereCustomLayerStrength;
    float3 cAtmospherePad;
};

// fx/sky.fx:19-21 (both LUTs are RGBA16F in the engine; this pass reads them as float4). t2/t3 so
// the aerial-perspective pass can keep the scene copy and the depth buffer at t0/t1 in the same file.
Texture2D<float4> cAtmosphereTransmittanceLUT : register(t2);
Texture2D<float4> cAtmosphereMultiscatLUT : register(t3);
// AerialPerspectivePS reads these; the sky pass never touches them. Two depth views exist because a
// multisampled resource cannot be read as Texture2D: the MS variant is produced by rewriting this
// declaration and its load (PhysicalAtmosphereShader.MultisampledSource), as WaterPass does.
Texture2D<float4> cSceneColour : register(t0);
Texture2D<float> cDepth : register(t1);
SamplerState cLinearClampSampler : register(s0);

static const float PI = 3.14159265358979323846f;

// functions_atmosphere.fxh:11 / :15 / :18 / :299
static const float ATMOSPHERE_MULTISCAT_MIN_MU_S = -0.25f;
static const float ATMOSPHERIC_LIGHT_SUN_FACTOR = 0.31830988618f;
static const float ATMOSPHERE_STAR_LIGHT = 0.0005f;
static const float SUN_ANGULAR_RADIUS = 0.004675f;

// constants_atmosphere.fxh:13-26
#define ASF_MOON   1u
#define ASF_OZONE  4u
#define ASF_MULTI  8u
#define ASF_CUSTOM 16u

// environment.fx:791
#define GROUND_HEIGHT 0.0f

struct AtmosphereRay
{
    float R;
    float Mu;
    float MuS;
    float NuS;
    float RayleighPhaseS;
    float MiePhaseS;
    float DensityFactor;
};

struct VolumeSample
{
    float3 Inscatter;
    float3 Extinction;
};

struct FullscreenOut
{
    float4 position : SV_Position;
    float2 uv : TEXCOORD0;
};

// functions_volumetric.fxh:116-121
float ComputeHGPhase(float g, float lightDotView)
{
    float gg = g * g;
    return 1.0f / (4.0f * PI) * (1.0f - gg) / pow(max(1.0f + gg - 2.0f * g * lightDotView, 1e-12f), 1.5f);
}

// functions.fxh LinearStep / SmoothStep (the engine's helpers, saturating).
float LinearStep(float edge0, float edge1, float x)
{
    return edge0 == edge1 ? (x < edge0 ? 0.0f : 1.0f) : saturate((x - edge0) / (edge1 - edge0));
}

float SmoothStepHs(float edge0, float edge1, float x)
{
    float t = LinearStep(edge0, edge1, x);
    return t * t * (3.0f - 2.0f * t);
}

// functions_atmosphere.fxh:55-77
AtmosphereRay InitAtmosphereRay(float r, float3 rayDir)
{
    const float3 toSun = -cSunDirection.xyz;

    AtmosphereRay ray;
    ray.R = r;
    ray.Mu = rayDir.y;
    ray.DensityFactor = 1.0f;
    ray.MuS = toSun.y;
    ray.NuS = dot(toSun, rayDir);
    ray.RayleighPhaseS = 3.0f * (1.0f + ray.NuS * ray.NuS) / (16.0f * PI);
    ray.MiePhaseS = ComputeHGPhase(cAtmosphereMieG, ray.NuS);
    return ray;
}

// functions_atmosphere.fxh:81-87
float CalculateOzoneDensity(float height)
{
    return max(0.0f, 1.0f - abs(height - cAtmosphereOzonePeak) / cAtmosphereOzoneWidth);
}

// functions_atmosphere.fxh:91-104
float CalculateCustomLayerDensity(float height)
{
    if (cAtmosphereCustomLayerWidth <= 0.0f || cAtmosphereCustomLayerStrength <= 0.0f)
    {
        return 0.0f;
    }
    return cAtmosphereCustomLayerStrength * exp(-abs(height - cAtmosphereCustomLayerHeight) / cAtmosphereCustomLayerWidth);
}

// functions_atmosphere.fxh:196-199
float2 UVFromUnitRange(float2 range, float2 size)
{
    return 0.5f / size + range * (1.0f - 1.0f / size);
}

// functions_atmosphere.fxh:203-222
float DistanceToAtmosphereTop(float r, float mu)
{
    float d = r * r * (mu * mu - 1.0f) + cAtmosphereRadiusTop * cAtmosphereRadiusTop;
    return max(-r * mu + sqrt(max(d, 0.0f)), 0.0f);
}

float DistanceToAtmosphereBottom(float r, float mu)
{
    float d = r * r * (mu * mu - 1.0f) + cAtmosphereRadiusBottom * cAtmosphereRadiusBottom;
    return max(-r * mu - sqrt(max(d, 0.0f)), 0.0f);
}

bool AtmosphereRayIntersectsGround(float r, float mu)
{
    return mu < 0.0f && r * r * (mu * mu - 1.0f) + cAtmosphereRadiusBottom * cAtmosphereRadiusBottom >= 0.0f;
}

float DistanceToAtmosphereBoundary(float r, float mu, bool intersectsGround)
{
    return intersectsGround ? DistanceToAtmosphereBottom(r, mu) : DistanceToAtmosphereTop(r, mu);
}

// functions_atmosphere.fxh:235-260
float2 TransmittanceUVFromRay(float r, float mu)
{
    const float scale = 0.01f;
    const float top = scale * cAtmosphereRadiusTop;
    const float bot = scale * cAtmosphereRadiusBottom;
    const float h = sqrt(top * top - bot * bot) / scale;
    float rho = sqrt(max(scale * scale * r * r - bot * bot, 0.0f)) / scale;
    float xr = rho / h;
    float d = DistanceToAtmosphereTop(r, mu);
    float dmin = cAtmosphereRadiusTop - r;
    float dmax = rho + h;
    float xmu = (d - dmin) / (dmax - dmin);
    uint2 texDims;
    cAtmosphereTransmittanceLUT.GetDimensions(texDims.x, texDims.y);
    return UVFromUnitRange(float2(xmu, xr), (float2)texDims);
}

// functions_atmosphere.fxh:264-272. The shipped function normalises by the transmittance LUT's
// size even though it addresses the multi-scatter LUT; this port uses each LUT's own size.
float2 MultiscatUVFromRMuS(float r, float muS)
{
    float xmu = LinearStep(ATMOSPHERE_MULTISCAT_MIN_MU_S, 1.0f, muS);
    float xr = LinearStep(cAtmosphereRadiusBottom, cAtmosphereRadiusTop, r);
    uint2 texDims;
    cAtmosphereMultiscatLUT.GetDimensions(texDims.x, texDims.y);
    return UVFromUnitRange(float2(xmu, xr), (float2)texDims);
}

// functions_atmosphere.fxh:287-307
float3 LookupTransmittanceToAtmosphereTop(float r, float mu)
{
    return cAtmosphereTransmittanceLUT.SampleLevel(cLinearClampSampler, TransmittanceUVFromRay(r, mu), 0).rgb;
}

float3 LookupTransmittanceToSun(float r, float muS)
{
    float sinTH = cAtmosphereRadiusBottom / r;
    float cosTH = -sqrt(max(1.0f - sinTH * sinTH, 0.0f));
    float3 toTop = LookupTransmittanceToAtmosphereTop(r, muS);
    float visible = SmoothStepHs(-sinTH * SUN_ANGULAR_RADIUS, sinTH * SUN_ANGULAR_RADIUS, muS - cosTH);
    return visible * toTop;
}

// functions_atmosphere.fxh:127-189, without the moon path (cDayNight.w is 0: no moon light exists
// in this viewer) and with the custom layer at the document's zero strength.
VolumeSample SampleAtmosphere(AtmosphereRay ray, float d, float shadow, uint flags)
{
    VolumeSample vs;
    float rd = clamp(sqrt(d * d + 2.0f * ray.R * ray.Mu * d + ray.R * ray.R), cAtmosphereRadiusBottom, cAtmosphereRadiusTop);
    float muSd = clamp((ray.R * ray.MuS + d * ray.NuS) / rd, -1.0f, 1.0f);
    float height = rd - cAtmosphereRadiusBottom;
    float rayleighDensity = ray.DensityFactor * cAtmosphereRayleighStrength * exp(-height / cAtmosphereRayleighScaleHeight);
    float mieDensity = ray.DensityFactor * cAtmosphereMieStrength * exp(-height / cAtmosphereMieScaleHeight);

    vs.Extinction = (cAtmosphereMieAbsorption + cAtmosphereMieScattering) * mieDensity + cAtmosphereRayleighScattering * rayleighDensity;

    float3 mieScatter = cAtmosphereMieScattering * mieDensity;
    float3 rayleighScatter = cAtmosphereRayleighScattering * rayleighDensity;

    if ((flags & ASF_OZONE) != 0)
    {
        float ozoneDensity = ray.DensityFactor * cAtmosphereOzoneStrength * CalculateOzoneDensity(height);
        vs.Extinction += cAtmosphereOzoneAbsorption * ozoneDensity;
    }

    float3 sunTransmittance = LookupTransmittanceToSun(rd, muSd);
    float3 incomingLight = cAtmosphereSunIrradiance * sunTransmittance;

    float3 scattering = mieScatter * ray.MiePhaseS + rayleighScatter * ray.RayleighPhaseS;
    vs.Inscatter = scattering * incomingLight * shadow;

    if ((flags & ASF_MULTI) != 0)
    {
        float2 uv = MultiscatUVFromRMuS(rd, muSd);
        float3 multiscat = cAtmosphereMultiscatLUT.SampleLevel(cLinearClampSampler, uv, 0).rgb * (rayleighScatter + mieScatter);
        vs.Inscatter += multiscat * cAtmosphereSunIrradiance;
    }

    if ((flags & ASF_CUSTOM) != 0)
    {
        float customDensity = ray.DensityFactor * CalculateCustomLayerDensity(height);
        vs.Extinction += (cAtmosphereCustomLayerAbsorption + cAtmosphereCustomLayerScattering) * customDensity;
        vs.Inscatter += cAtmosphereCustomLayerScattering * customDensity * incomingLight;
    }

    return vs;
}

// functions_volumetric.fxh:75-105 with BETTER_SCATTER_INTEGRATION: the analytic per-step in-scatter.
void IntegrateStep(float3 incomingLight, float3 extinction, float stepLength, inout float3 accumLight, inout float3 accumTransmittance)
{
    float3 transmittanceStep = exp(-extinction * stepLength);
    if (dot(extinction, extinction) < 0.00001f * 0.00001f)
    {
        return;
    }
    float3 inScatter = incomingLight * (1.0f - transmittanceStep) / max(extinction, 1e-12f);
    accumLight += accumTransmittance * inScatter;
    accumTransmittance *= transmittanceStep;
}

void IntegrateVolumeStep(inout float3 inscatter, inout float3 transmittance, float stepLength, VolumeSample vsample)
{
    IntegrateStep(vsample.Inscatter, vsample.Extinction, stepLength, inscatter, transmittance);
}

// fx/sky.fx:102-110 RayFromTransmittanceUV is only needed by the LUT generation (CPU side).

// ---------------------------------------------------------------------------------------------
// Full-screen triangle. The sky draws at z = 0.99999 so the depth test keeps it behind every
// opaque pixel (the shipped pass projects a sphere to w - 0.0001, fx/sky.fx:207-208).
// ---------------------------------------------------------------------------------------------

FullscreenOut FullscreenVS(uint vertexId : SV_VertexID)
{
    FullscreenOut output;
    float2 uv = float2((vertexId << 1) & 2, vertexId & 2);
    output.position = float4(uv * float2(2.0f, -2.0f) + float2(-1.0f, 1.0f), 0.99999f, 1.0f);
    output.uv = uv;
    return output;
}

// The world-space direction of one pixel: the inverse view-projection (constants.fxh:231).
float3 RayDirection(float2 uv)
{
    float2 ndc = float2(uv.x * 2.0f - 1.0f, 1.0f - uv.y * 2.0f);
    float4 farPoint = mul(float4(ndc, 1.0f, 1.0f), cMtxViewProjInv);
    float4 nearPoint = mul(float4(ndc, 0.0f, 1.0f), cMtxViewProjInv);
    farPoint.xyz /= farPoint.w;
    nearPoint.xyz /= nearPoint.w;
    return normalize(farPoint.xyz - nearPoint.xyz);
}

// fx/sky.fx:853-927 csComputeSky: integrate the atmosphere along one direction from the ground.
float3 SkyRadiance(float3 dir)
{
    const float r = cAtmosphereRadiusBottom + GROUND_HEIGHT;
    const AtmosphereRay ray = InitAtmosphereRay(r, dir);
    const bool intersectsGround = AtmosphereRayIntersectsGround(ray.R, ray.Mu);
    const float dist = DistanceToAtmosphereBoundary(ray.R, ray.Mu, intersectsGround);
    const uint atmosFlags = ASF_MULTI | ASF_CUSTOM | ASF_OZONE;

    float3 transmittance = 1.0f;
    float3 inscatter = 0.0f;
    float stepLength = 10.0f;
    float t = 0.0f;
    int guard = 0;
    while (t < dist && guard < 512)
    {
        VolumeSample vs = SampleAtmosphere(ray, t, 1.0f, atmosFlags);
        IntegrateVolumeStep(inscatter, transmittance, stepLength, vs);
        t += stepLength;
        stepLength *= 1.1f;
        guard++;
    }

    if (intersectsGround)
    {
        float ri = cAtmosphereRadiusBottom;
        float muSi = clamp((ray.R * ray.MuS + dist * ray.NuS) / ri, -1.0f, 1.0f);
        float3 light = LookupTransmittanceToSun(ri, muSi) * cAtmosphereSunIrradiance;
        float3 l0 = cAtmosphereGroundAlbedo * light * max(muSi, 0.0f) / PI;
        inscatter += transmittance * l0;
    }
    // sky.fx:916-923 lifts a too-dark sky with cMinimumSkyLight; that value is a sky-generation
    // parameter in no shipped document, so the clamp is skipped (PhysicalAtmosphere.Report says so).
    return inscatter;
}

float4 PhysicalSkyPS(FullscreenOut input) : SV_Target
{
    return float4(SkyRadiance(RayDirection(input.uv)), 1.0f);
}

// ---------------------------------------------------------------------------------------------
// fx/environment.fx:3180-3194 ComputeAtmosphereEnd, applied to the opaque scene colour with the
// depth buffer as the ray's end distance.
// ---------------------------------------------------------------------------------------------

/// <summary>
/// Reads the scene's depth at one pixel. The multisampled variant of this function and its texture
/// declaration are rewritten at compile time (PhysicalAtmosphereShader.MultisampledSource): sample 0
/// is used as a viewer rule, since the samples differ by at most one pixel of geometry and the
/// integral is smooth in the distance.
/// </summary>
float SceneDepth(int2 pixel)
{
    return cDepth.Load(int3(pixel, 0));
}

float4 AerialPerspectivePS(FullscreenOut input) : SV_Target
{
    float4 scene = cSceneColour.SampleLevel(cLinearClampSampler, input.uv, 0);
    int2 pixel = (int2)input.position.xy;
    float depth = SceneDepth(pixel);

    float3 dir = RayDirection(input.uv);
    float endDist;
    if (depth >= 0.999999f)
    {
        // Nothing was written here. Two cases, and the ray separates them: the sky (the sky pass ran
        // before this pass and its pixels must keep its colour) and the unbounded sea the water pass
        // draws without writing depth (it samples the depth as an SRV, so the DSV cannot be bound,
        // Water.hlsl:586-596). A downward ray therefore ends on the sea plane y = cCameraNearFar.w,
        // which is the water's mirror height (ReflectionCamera.MirrorHeight); an upward ray has no
        // surface and is returned untouched.
        if (!(dir.y < -1e-6f))
        {
            return scene;
        }
        endDist = (cCameraNearFar.w - cCameraPosition.y) / dir.y;
        if (!(endDist > 0.0f))
        {
            return scene;
        }
        endDist = min(endDist, cCameraNearFar.y);
    }
    else
    {
        float2 ndc = float2(input.uv.x * 2.0f - 1.0f, 1.0f - input.uv.y * 2.0f);
        float4 world = mul(float4(ndc, depth, 1.0f), cMtxViewProjInv);
        world.xyz /= world.w;
        endDist = length(world.xyz - cCameraPosition.xyz);
        if (!(endDist > 0.0f))
        {
            return scene;
        }
    }

    const float3 ro = cCameraPosition.xyz;
    const float r0 = cAtmosphereRadiusBottom + ro.y;
    const AtmosphereRay ray = InitAtmosphereRay(r0, dir);
    const uint atmosFlags = ASF_MULTI | ASF_CUSTOM | ASF_OZONE;

    // environment.fx:3134-3140: the step length is 40 m or 2% of the start distance, whichever is
    // larger, and grows with the travelled distance (:3166-3174).
    float start = cCameraNearFar.z;
    float stepLength = max(40.0f, 0.02f * start);
    float t = start;
    float3 transmittance = 1.0f;
    float3 inscatter = 0.0f;
    int guard = 0;
    while (t < endDist && guard < 512)
    {
        VolumeSample vs = SampleAtmosphere(ray, t, 1.0f, atmosFlags);
        IntegrateVolumeStep(inscatter, transmittance, stepLength, vs);
        t += stepLength;
        stepLength = max(stepLength, 0.05f * t);
        if (dot(transmittance, transmittance) < 1e-8f)
        {
            break;
        }
        guard++;
    }

    return float4(scene.rgb * transmittance + inscatter, scene.a);
}
