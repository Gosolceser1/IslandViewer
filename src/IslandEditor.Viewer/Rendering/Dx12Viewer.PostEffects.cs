using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using IslandEditor.Core.Data;
using IslandEditor.Core.Rendering;
using IslandEditor.Core.Terrain;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Passes;
using SharpGen.Runtime;
using Vortice;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.Direct3D12.Debug;
using Vortice.DXGI;
using Vortice.Dxc;
using Vortice.Mathematics;
using static Vortice.Direct3D12.D3D12;

namespace IslandEditor.Viewer;

/// <summary>Sky, scattering, colour grading, bloom and eye-adaptation resources and passes.</summary>
public sealed partial class Dx12Viewer
{
	/// <summary>
	/// Diagnostic (<c>ISLAND_SCATTERING_LIVE_START=1</c>): forces the second arm of the recovered
	/// render-context branch (<c>0x141da335b JNZ</c> / <c>0x141da335d MOVAPS XMM8,XMM3</c>), i.e.
	/// <c>cScatteringStart = camera far</c> and therefore <c>cScatteringFactor = 0</c> — the state one
	/// live frame read recorded (docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md §8). A/B arm, not a
	/// rendering option.
	/// </summary>
	private static readonly bool ScatteringStartAtFar = Environment.GetEnvironmentVariable("ISLAND_SCATTERING_LIVE_START") == "1";

	/// <summary>
	/// Prints the post-effect tail state. Two of the four values used to be neutral defaults; they are
	/// now proven shipped values and are reported as such, with the address that writes them. What is
	/// left is the one branch that needs a runtime device field. Called once, from
	/// <see cref="CreateGeometry"/>; the texture-dependent lines are printed by their loaders.
	/// </summary>
	private void ReportPostEffectOmissions()
	{
		if (_postOmissionsReported)
		{
			return;
		}
		_postOmissionsReported = true;
		Console.WriteLine("shade    terrain and props: ambient and sun from the engine's own include/functions_pbr_lighting.fxh - :74 GetAmbientLighting (EnvIrradiance * albedo * cLgtAmbient * ao) and :336 GetAnalyticalLighting (PI * albedo * cLgtDiffuse * max(0.0001, N.L) * ao), with lightDirWS = -cLgtDirection (functions_lighting_base.fxh:1006) and radiance = shadow * cLgtDiffuse (:1005), shadow sampled from the 2048^2 RT_SHADOW_DEPTH pass");
			Console.WriteLine("shade    EnvIrradiance samples cPrefilteredDiffuseCube0/1 (functions_pbr_lighting.fxh:367-370, mip 100) when <DiffuseCubePath0/1> resolve; a missing cube is a 1x1 zero face, which is the neutral irradiance");
		Console.WriteLine("shade    terrain: analytical GGX specular applied - D_GGX/Vis_Schlick/Fresnel_Schlick_Spherical (functions_pbr_lighting.fxh:322-330) with roughness = 1 - GlossHeight.r (baked from the material SpecFileName maps) and the engine's dielectric F0 = 0.04 (GameLighting.hlsli:389, Metallic = 0)");
		Console.WriteLine("shade    terrain specular environment: GetSpecularEnvironmentRadiance (functions_pbr_lighting.fxh:180-210) when <SpecularCubePath0/1> and prefiltered_environment_brdf.dds resolve");
		Console.WriteLine("shade    props: analytical GGX sun specular (GameLighting.hlsli:386-401, F0 0.04) with gloss per family - model/SimplePBR normal.a * cGlossinessFactor (shipped, declared default 1.0 when absent) clamped by GetMaxGeometryGloss, Terrain 0, Plant normal.a");
		Console.WriteLine("shade    props: specular environment GetSpecularEnvironmentRadiance (functions_pbr_lighting.fxh:180-210) on the same cubes and BRDF LUT as the terrain (prop root table 2, t13..t15)");
		// cDarkeningFactor = 1.0 is the shipped value, not a neutral default: 0x141ee6030
		// (renderer.c:483140-483151) sets cbPostEffect+0xd4 = 1.0 (0x14550d868) whenever the two
		// build-grid lists (DAT_1462bc698+0x190/+0x198 and +0x1a8/+0x1b0) are both empty, and no
		// shipped config carries a darkening key. The viewer draws no build grid.
		Console.WriteLine("post     cDarkeningFactor = 1.0  verified at 0x141ee6030 (renderer.c:483140-483151, no build grid)");
		// cGammaAdjust is 1.0 in the render-target branch; the other branch needs
		// *(float*)(render device +0x34), a runtime field (docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md section 3).
		// Measured 2026-11-06 with ReadProcessMemory on a running session (docs/anno1800/ANNO1800-20-EXE-MAP-TOOLING.md):
		// cbPerFrame+0x1a0 = 1.0, so the value the viewer uploads equals the game's on the default
		// Window.Gamma; the branch that depends on device+0x34 is still not recovered.
		Console.WriteLine("post     gamma: cGammaAdjust (constants.fxh:144, cbPerFrame+0x1a0) = 1.0, the value read live from a running session (docs/anno1800/audit/LIVE-READ-2026-11-06.md); a non-default in-game gamma setting (device+0x34 branch, 0x141e678a0) is not modelled");
		// Bloom chain (default.pfx:12-41). Three claims are reported rather than guessed:
		Console.WriteLine("post     bloom: 3 x half-res R11G11B10F bright targets, Bright -> BlurH -> BlurV -> BlurHWide -> BlurVWide -> BloomCombineAA (default.pfx:12-41, posteffect_aa_bloom.fx:517-601); no mip chain");
		Console.WriteLine("RenderOmission  bloom: the eye-adaptation gate byte [CPostEffectManager+0x330] (read as char at FUN_141ee6030) has exactly one byte-wide store in the whole 403,488,768-byte image - the constructor's MOV byte [RDI+0x330],0 at 0x141e8416e; the dword stores at 0x141ee0a59/0x141ee1133/0x141c39ad5 (FUN_141ee09a0/FUN_141ee0ae0/FUN_141c398e0) write 1.0f or an unresolved float copy whose low byte is 0 for 1.0f, so the shipped gate reads off and the viewer keeps the scene multiply off by default (--eye-adaptation applies it); FUN_141e98260's DISABLE_EYE_ADAPTATION define path is likewise unresolved (docs/anno1800/engine/ENGINE-EYE-ADAPTATION.md §2.6/§6)");
		Console.WriteLine("RenderOmission  bloom: g_ColorInput's DXGI format is UNKNOWN (default.pfx:7 binds it by name; docs/anno1800/engine/ENGINE-AA-SSAO-BLOOM.md section 1.5), so the scene colour target is R16G16B16A16_FLOAT - the neutral HDR container the combine needs for the scene-alpha bloom mask (posteffect_aa_bloom.fx:438-440)");
		Console.WriteLine("RenderOmission  bloom: the combine's cFilmicToneMapEnabled branch (posteffect_aa_bloom.fx:452-455, FilmicToneMapping) reads byte [0x1462bc6e8+0x141] (141e685b1), whose value is not recovered, so it is not applied; only cExposure + ToneMappingLite run (:473-478)");
		Console.WriteLine("RenderOmission  bloom: the combine reads no stencil (no pass writes CIRCLE_INTERSECTION_AREA_REF, and the combine binds no stencil view), so the shipped `(stencil & CIRCLE_INTERSECTION_AREA_REF) == 0` gate at :458 is always true and cDarkeningFactor is applied to every pixel");
	}

	/// <summary>
	/// Resolves the sky pass inputs and uploads the sphere it draws. The engine draws a sky sphere at
	/// infinity as pass 2 sub-pass 13 of the opaque group ("Sky (after opaque)", registered at
	/// <c>0x141c39680</c> with callback <c>0x141dc2670</c>); everything the shader reads is a shipped
	/// document value or a reported omission (docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md sections 1-2, 5.5).
	/// </summary>
	private void CreateSky(TerrainMesh terrain, Func<string, byte[]?>? textureReader)
	{
		if (textureReader == null)
		{
			Console.WriteLine("NOT FOUND  sky: this session has no texture reader, so the ambient document and its atmosphere graphs cannot be resolved");
			UseNeutralScattering("this session has no texture reader");
			return;
		}
		// The sky model is the session's render path, fixed from its GameProfile before any document
		// was read. It used to be told apart by "which document shape loaded first", which let a
		// document's shape choose the other game's engine path; the path now chooses, and Require
		// refuses the arm that does not belong to this session.
		switch (_renderPath.Sky)
		{
			case SkyModel.ScatteringGraphs:
				_renderPath.Require(RenderPathCapability.ScatteringGraphSky);
				CreateScatteringGraphSky(terrain, textureReader);
				return;
			case SkyModel.PhysicalAtmosphere:
				_renderPath.Require(RenderPathCapability.PhysicalAtmosphereSky);
				CreatePhysicalSky117(terrain, textureReader);
				return;
			default:
				throw new InvalidOperationException($"render path: {_renderPath.Game} declares no sky model");
		}
	}

	/// <summary>
	/// Anno 1800's sky: the scattering graphs of the ambient document
	/// (<see cref="SkyAtmosphere"/>), drawn by <see cref="SkyPass"/>. Only an 1800 session reaches this
	/// method (<see cref="RenderPath.Require"/> at the caller).
	/// </summary>
	private void CreateScatteringGraphSky(TerrainMesh terrain, Func<string, byte[]?> textureReader)
	{
		SkyAtmosphere? sky = SkyAtmosphere.Load(textureReader, terrain.UsedPages, out string error, terrain.SessionClockTime);
		if (sky == null)
		{
			Console.WriteLine($"NOT FOUND  sky: this session's path is 1800's scattering graphs, and {error}; the sky pass does not run and the clear colour is what is behind the scene");
			UseNeutralScattering(error);
			return;
		}
		// The shipped block is 28 dwords; the remaining 20 carry the shadow block and are written
		// per frame by UploadScattering.
		sky.Registers().CopyTo(_scattering, 0);
		_timeOfDay = sky.TimeOfDay;
		_dayNight = sky.DayNight;
		_cLgtDirection = sky.LightDirectionUncapped;
		_shippedLightDirection = _cLgtDirection;
		SkyAtmosphere.ReportOmissions(sky);

		// The shipped sky shader owns the whole background now: it writes z = w - 0.0001 with
		// ZFunc LESS (fx/sky.fx:207-208, :251), so every pixel is covered and the clear colour no
		// longer reaches the screen.
		_skyPass = new SkyPass();
		_skyPass.Initialize(_device, _queue, textureReader, sky.LocalPath, Format.R16G16B16A16_Float, FrameDepthFormat, Math.Max(1, _msaaSamples));
		CreateScatteringBuffer();
		_scatteringStartOffset = sky.StartOffset;
		// The camera half of cScatteringStart and the whole of cScatteringFactor are per frame
		// (0x141da34ca / 0x141da34d3); this prints the pair the first frame will upload.
		float firstStart = _camera.NearPlane + _scatteringStartOffset;
		float firstSpan = _camera.FarPlane - firstStart - 5f;
		Console.WriteLine($"scattering +0x5c start = near {_camera.NearPlane:0.######} + {_scatteringStartOffset:0.######} = {firstStart:0.######}  +0x60 factor = 1/(far {_camera.FarPlane:0.######} - start - 5) = {(firstSpan > 0f ? 1f / firstSpan : 0f):0.######e+0}  (0x141da34ca / 0x141da34d3, recomputed every frame){(ScatteringStartAtFar ? "  [DIAGNOSTIC ISLAND_SCATTERING_LIVE_START=1: start = far, factor = 0, the flag-off arm]" : "")}");
	}

	/// <summary>
	/// Anno 117's sky: <c>&lt;PhysicalAtmosphere&gt;</c> of the same ambient document. Only a 117
	/// session reaches this method (<see cref="RenderPath.Require"/> at the caller); the document is
	/// still checked, because the path says which model this session runs, not that its document
	/// carries the block. A miss is a <c>NOT FOUND</c> and the neutral scattering identity.
	/// </summary>
	private void CreatePhysicalSky117(TerrainMesh terrain, Func<string, byte[]?> textureReader)
	{
		PhysicalAtmosphere? physical = PhysicalAtmosphere.Load(textureReader, terrain.UsedPages, out string physicalError, terrain.SessionClockTime);
		if (physical == null)
		{
			Console.WriteLine($"NOT FOUND  sky: this session's path is 117's <PhysicalAtmosphere>, and {physicalError}; the sky pass does not run and the clear colour is what is behind the scene");
			UseNeutralScattering(physicalError);
			return;
		}
		CreatePhysicalSky(terrain, textureReader, physical);
	}

	/// <summary>
	/// <c>cbScattering</c>'s neutral identity, used when the sky document does not resolve: extinction 1,
	/// no in-scattering. Every surface passes its colour through <c>ApplyScattering</c> last
	/// (include/functions_scattering.fxh:99-128, <c>color * extinction + inscattering</c>;
	/// Terrain.hlsl:1236), and <c>ComputeScattering</c> derives the extinction from
	/// <c>cScatteringIntensity</c> and <c>cScatteringDistanceFalloff</c>
	/// (functions_scattering.fxh:60-83, Terrain.hlsl:1388-1412).
	///
	/// <para>
	/// An <b>all-zero</b> block is not neutral: <c>scatterAmount = pow(abs(scatteringDepth),
	/// cScatteringDistanceFalloff)</c> with both operands 0 is 1, so <c>extinction = 1 - 1 = 0</c> and
	/// every surface — terrain, water, props — is multiplied to black whatever its lighting says. That is
	/// what a run without a resolved sky document produced before this block existed. With
	/// <c>cScatteringIntensity</c> 0 the depth is 0 for every vertex, and a falloff exponent of 1 makes
	/// <c>pow(0, 1) = 0</c>, so <c>extinction = 1</c> and <c>inscattering = 0</c>: the identity of the
	/// blend, no aerial perspective. Both are the neutral value for missing data, and the omission below
	/// names the fields that would have supplied them.
	/// </para>
	/// <para>
	/// The two per-frame dwords <c>cScatteringStart</c> (+0x5c) and <c>cScatteringFactor</c> (+0x60) are
	/// still written by <see cref="UploadScattering"/>, which is harmless: the intensity already zeroes
	/// the depth.
	/// </para>
	/// </summary>
	private void UseNeutralScattering(string reason)
	{
		FillNeutralScattering();
		Log.Omission("RO-AMBIENT-FIELD", "sky.scattering.neutral",
			$"atmosphere: the sky's cbScattering did not resolve ({reason}), so every surface shader's ApplyScattering " +
			"(color * extinction + inscattering, functions_scattering.fxh:99-128) runs with the neutral identity - extinction 1, in-scattering 0: " +
			"no aerial perspective and no sky colour behind the scene. An all-zero block is NOT neutral there (pow(0,0) = 1 makes extinction 0 and every " +
			"surface black), which is why the identity is uploaded explicitly. The fields that would fill the block are the ambient document's atmosphere - " +
			"1800's <Atmosphere> keyframe graphs, 117's <PhysicalAtmosphere> Rayleigh/Mie/ozone coefficients and <SunIrradiance> evaluated by " +
			"functions_atmosphere.fxh - and neither is evaluated when the document does not resolve; nothing is substituted for them",
			Confidence.Verified, "functions_scattering.fxh:60-83", "Terrain.hlsl:1388-1421");
	}

	/// <summary>
	/// The neutral <c>cbScattering</c> identity: extinction 1, in-scattering 0, written into
	/// <see cref="_scattering"/> and uploaded. Both callers need it for the same reason - a block that
	/// is not 1800's keyframe model must not add a scattering function of its own - so the dword
	/// assignment exists once.
	/// </summary>
	private void FillNeutralScattering()
	{
		_scattering = new float[64];
		// +0x2c cScatteringIntensity, +0x50..0x58 cScatteringDistanceFalloff (see the summary).
		_scattering[11] = 0f;
		_scattering[20] = 1f;
		_scattering[21] = 1f;
		_scattering[22] = 1f;
		// +0x20..0x28 cScatteringHorizonFalloff and +0x40..0x48 cScatteringSunFalloff: 1, for the same
		// reason as the distance falloff. ComputeSkyColorHelper (functions_scattering.fxh:9-45) computes
		// `AbsPow(float3(horizonColorAmount), cScatteringHorizonFalloff)` (:38) and
		// `AbsPow(float3(sunColorAmount), cScatteringSunFalloff)` (:43); with the colours zero the bases
		// are 0, and an exponent of 0 makes that pow(0, 0), which the hardware evaluates as
		// exp2(0 * log2(0)) = NaN rather than the intrinsic's documented 1. The NaN is carried in the
		// interpolated Inscattering and ApplyScattering adds it to every surface, so the whole frame -
		// terrain, water and props - came out NaN (written as 0 by the combine). An exponent of 1 keeps
		// the term at 0 * 0 = 0, which is the in-scattering this identity means.
		_scattering[8] = 1f;
		_scattering[9] = 1f;
		_scattering[10] = 1f;
		_scattering[16] = 1f;
		_scattering[17] = 1f;
		_scattering[18] = 1f;
		_scatteringStartOffset = 0f;
		CreateScatteringBuffer();
	}

	/// <summary>
	/// The 117 arm of the sky selection (<see cref="CreateSky"/>): the session's ambient document carries
	/// <c>&lt;PhysicalAtmosphere&gt;</c>, so the sky and the aerial perspective are
	/// <see cref="PhysicalAtmosphere"/>'s Rayleigh/Mie/ozone single scattering
	/// (<c>functions_atmosphere.fxh:127-189</c>) instead of 1800's keyframe graphs.
	///
	/// <para>
	/// The two LUTs are computed here, on the CPU, by the shipped algorithms: the engine creates them
	/// at run time (<c>fx/sky.fx:556-606</c>, <c>:647-776</c>) and no shipped file carries a texel.
	/// </para>
	/// <para>
	/// The forward shaders' <c>cbScattering</c> keeps the neutral identity: 117's model is not
	/// 1800's, so filling that block from the physical coefficients would be a fit, not the model.
	/// The physical haze reaches the surfaces through <see cref="AerialPerspectivePass"/>.
	/// </para>
	/// </summary>
	private void CreatePhysicalSky(TerrainMesh terrain, Func<string, byte[]?> textureReader, PhysicalAtmosphere atmosphere)
	{
		_ = terrain;
		_ = textureReader;
		using (Log.Time("init.atmosphere117"))
		{
			atmosphere.ComputeTransmittanceLut();
			atmosphere.ComputeMultiscatLut();
		}
		atmosphere.Report();
		_physicalAtmosphere = atmosphere;
		_cLgtDirection = atmosphere.SunDirection;
		_shippedLightDirection = _cLgtDirection;
		FillNeutralScattering();
		Log.Info("phys117.scattering",
			"atmosphere 117: cbScattering keeps the neutral identity (extinction 1, in-scattering 0) - the forward terrain/prop/water shaders run 1800's functions_scattering.fxh, " +
			"which is a different model, so the physical haze reaches the surfaces through the aerial-perspective pass instead of a fitted cbScattering");

		_physicalSkyPass = new PhysicalSkyPass();
		_physicalSkyPass.Initialize(_device, _queue, atmosphere, Format.R16G16B16A16_Float, FrameDepthFormat, Math.Max(1, _msaaSamples));

		if (Math.Max(1, _msaaSamples) > 1)
		{
			Console.WriteLine($"sky      117 aerial perspective reads the depth buffer as Texture2DMS (the scene is {_msaaSamples}x multisampled; sample 0, viewer rule)");
		}
		_aerialPerspectivePass = new AerialPerspectivePass();
		_aerialPerspectivePass.Initialize(_device, atmosphere, _physicalSkyPass.TransmittanceLutResource!, _physicalSkyPass.MultiscatLutResource!, Format.R16G16B16A16_Float, Math.Max(1, _msaaSamples) > 1);

		Console.WriteLine(
			$"sky      117 physical atmosphere: sky pass PhysicalSkyPS (csComputeSky, fx/sky.fx:853-927) + aerial perspective AerialPerspectivePS (ComputeAtmosphereEnd, fx/environment.fx:3180-3194); " +
			$"LUTs {PhysicalAtmosphere.TransmittanceWidth}x{PhysicalAtmosphere.TransmittanceHeight} transmittance and {PhysicalAtmosphere.MultiscatWidth}x{PhysicalAtmosphere.MultiscatHeight} multi-scatter, computed on the CPU by csComputeTransmittanceLUT / csComputeMultiscatLUT; " +
			"the sky draws at z = 0.99999 with ZFunc LESS, so it fills exactly the pixels the opaque phase left at the cleared depth");
	}

	/// <summary>
	/// Uploads <c>cbScattering</c> (0x70 bytes, <c>constants_scattering.fxh:18-33</c>). It is bound as
	/// a root CBV at <c>b2</c>; every value except the two camera terms <c>cScatteringStart</c>
	/// (+0x5c) and <c>cScatteringFactor</c> (+0x60) is per-session, and those two are refreshed every
	/// frame by <see cref="UploadScattering"/>. Each of the
	/// <see cref="FrameCount"/> frames in flight gets its own 256-byte-aligned slot (a CBV's location
	/// must be 256-byte aligned), so a rewrite cannot tear a frame the GPU is still reading.
	/// </summary>
	private void CreateScatteringBuffer()
	{
		_scatteringBuffer = CreateUploadBuffer(ScatteringSlotBytes * FrameCount);
		for (int frame = 0; frame < FrameCount; frame++)
		{
			WriteScatteringSlot(frame);
		}
	}

	/// <summary>Copies the current <see cref="_scattering"/> block into one frame's slot.</summary>
	private void WriteScatteringSlot(int frame)
	{
		Span<float> mapped = _scatteringBuffer!.Map<float>(0, ScatteringSlotFloats * FrameCount);
		_scattering.AsSpan().CopyTo(mapped.Slice(frame * ScatteringSlotFloats, _scattering.Length));
		_scatteringBuffer.Unmap(0, null);
	}

	/// <summary>
	/// Writes this frame's <c>cbScattering</c> and returns its GPU address.
	///
	/// <para>
	/// Two dwords are per-frame because they are functions of the camera,
	/// <c>cScatteringStart</c> (+0x5c) and <c>cScatteringFactor</c> (+0x60). The recovered producers
	/// are <c>0x141da34ca MOVSS [RDI+0x12c],XMM8</c> and
	/// <c>0x141da34d3 MOVSS [RDI+0x130],XMM6</c> in the fill <c>0x141da2ef0</c>
	/// (docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md §2-§3):
	/// </para>
	/// <code>
	/// start  = near + trunc(trunc(50·(1 − clamp))·state+0x7f0)     (the offset is session state)
	/// factor = (far − start − 5) &gt; 0 ? 1/(far − start − 5) : 0
	/// </code>
	/// <para>
	/// <c>camera+0x140</c> / <c>+0x144</c> are the engine camera's near and far planes (INFERRED from
	/// the field pairing and from the division the fill performs); here they are this viewer's own
	/// projection, which is the same quantity. The render-context flag pair that can replace
	/// <c>start</c> with <c>far</c> is not recovered; <c>ISLAND_SCATTERING_LIVE_START=1</c> selects
	/// that arm for the A/B and the omission says so.
	/// </para>
	/// </summary>
	private ulong UploadScattering()
	{
		float farPlane = _camera.FarPlane;
		float nearPlane = _camera.NearPlane;
		// 0x141da3339 ADDSS XMM8,[RCX+0x140]: the near plane plus the session offset.
		float start = float.IsFinite(nearPlane) && float.IsFinite(_scatteringStartOffset) ? nearPlane + _scatteringStartOffset : 0f;
		// 0x141da335d MOVAPS XMM8,XMM3: the unset-flag arm makes start = far, so the factor below is 0.
		if (ScatteringStartAtFar)
		{
			start = farPlane;
		}
		_scattering[23] = start;
		// 0x141da3361 SUBSS XMM3,XMM8 / 0x141da3366 SUBSS XMM3,5.0f / 0x141da336e COMISS /
		// 0x141da3371 JBE / 0x141da3373-76 MOVAPS+DIVSS: 1/d only when d is positive.
		float span = float.IsFinite(farPlane) ? farPlane - start - 5f : 0f;
		_scattering[24] = span > 0f ? 1f / span : 0f;
		// FUN_141da2ef0 +0xdc / +0xec: relCamH = camera[+0x14] / camera[+0x144], factor 1/(relCamH+1).
		// camera[+0x144] is the far plane (the same field the start/factor terms use); camera[+0x14] is
		// read as the eye height (INFERRED from the live 0.1 = 100/1000).
		float relativeCameraHeight = float.IsFinite(farPlane) && farPlane > 0f ? _camera.Position.Y / farPlane : 0f;
		_scattering[3] = relativeCameraHeight;
		_scattering[7] = 1f / (relativeCameraHeight + 1f);
		// Dword 25 is the free pad between cScatteringFactor and the shadow block; it carries
		// <EnvironmentRotation>, which the terrain EnvIrradiance applies to the cube direction.
		_scattering[25] = _environmentRotation;
		// Dwords 26/27: the node normal-page lookup (1 / finest page span, bound flag).
		_scattering[26] = _pageNormalArray != null && _pageSpan > 0f ? 1f / _pageSpan : 0f;
		_scattering[27] = _pageNormalArray != null && _pageNormalsFilled ? 1f : 0f;
		_scattering[48] = _bumpNodeRecSpan;
		_scattering[49] = _bumpIntensity;
		_scattering[50] = _bumpTexelSize;
		_scattering[51] = 0f;
		// Dwords 52..54: cTrnRenderParams.y/.z/.w (constants_terrain.fxh:24, terrain.fxh:894-897).
		// Measured live 7 / 3 / 1.5; 0 leaves parallax and self-shadow off instead of guessing.
		_scattering[52] = _terrainParallaxIntensity;
		_scattering[53] = _terrainSelfShadowIntensity;
		_scattering[54] = _terrainSelfShadowLength;
		// Dwords 28..47: the shadow block the terrain PS reads from this same CBV. With no light the
		// matrix translates every world point outside [0,1] UV, so ShadowFactor returns lit (1).
		if (_shadowProjection is { } shadow)
		{
			WriteMatrix(_scattering, 28, shadow.ShadowMatrix);
			_scattering[44] = ShadowPass.MapSize;
			_scattering[45] = ShadowPass.MapSize;
			_scattering[46] = shadow.DepthBias;
			_scattering[47] = shadow.DepthRange.Y;
		}
		else
		{
			WriteMatrix(_scattering, 28, Matrix4x4.CreateTranslation(2f, 2f, 0f));
			_scattering[44] = 0f;
			_scattering[45] = 0f;
			_scattering[46] = 0f;
			_scattering[47] = 0f;
		}
		WriteScatteringSlot(_frameIndex);
		_scatteringAddress = _scatteringBuffer!.GPUVirtualAddress + (ulong)(_frameIndex * ScatteringSlotBytes);
		return _scatteringAddress;
	}

	/// <summary>
	/// Uploads the shipped colour-grading LUT as the 32^3 <c>R8G8B8A8_UNORM</c> volume the engine
	/// uses (<c>posteffect_colorgrade.fx:8</c> <c>cLUTTexture0</c>; layout proven in
	/// docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md §4.4: the chart is the top-left 1024x32 rect of the PNG, copied
	/// verbatim with no resample, no gamma decode and no pre-multiply). The path comes from the
	/// ambient document's <c>&lt;LUTTexturePath&gt;</c>; when it does not resolve, nothing is bound,
	/// <c>lutEnabled</c> stays 0 and the omission is printed instead.
	/// </summary>
	private void CreateColorGradingLut(Func<string, byte[]?>? textureReader, TerrainMesh terrain)
	{
		string path = "";
		string error;
		ColorGradingLut? lut = null;
		if (textureReader == null)
		{
			error = "this session has no texture reader";
		}
		else
		{
			lut = ShippedPost.LoadColorGradingLut(textureReader, terrain.UsedPages, out path, out error, terrain.SessionClockTime);
		}
		if (lut == null)
		{
			Console.WriteLine($"RenderOmission  colour grading: the shipped 32^3 LUT (posteffect_colorgrade.fx:38-60, run after BloomCombineAA at default.pfx:171) did not resolve ({error}), so it is NOT sampled and the tone-mapped image is passed through ungraded");
			// The slot is declared Texture3D (cLUTTexture0). A null descriptor of that dimension keeps the
			// table valid; a stale 2D descriptor there is a dimension mismatch (d3d12:1023). Nothing is
			// sampled from it: _lutEnabled stays 0.
			ShaderResourceViewDescription nullLut = new()
			{
				Format = Format.R8G8B8A8_UNorm,
				ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture3D,
				Shader4ComponentMapping = 5768,
				Texture3D = new Texture3DShaderResourceView { MostDetailedMip = 0, MipLevels = 1 },
			};
			uint nullIncrement = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
			CpuDescriptorHandle nullHandle = _srvHeap.GetCPUDescriptorHandleForHeapStart();
			nullHandle.Ptr = UIntPtr.Add(nullHandle.Ptr, (int)(nullIncrement * 3));
			_device.CreateShaderResourceView(null, nullLut, nullHandle);
			if (_props.SrvHeap != null && _props.LutDescriptor >= 0)
			{
				CpuDescriptorHandle propNull = _props.SrvHeap.GetCPUDescriptorHandleForHeapStart();
				propNull.Ptr = UIntPtr.Add(propNull.Ptr, (int)(nullIncrement * (uint)_props.LutDescriptor));
				_device.CreateShaderResourceView(null, nullLut, propNull);
			}
			return;
		}

		const int size = ColorGradingLut.Size;
		ResourceDescription description = ResourceDescription.Texture3D(
			Format.R8G8B8A8_UNorm, size, size, (ushort)size, 1, ResourceFlags.None, TextureLayout.Unknown, 0);
		_colorGradingLut = _device.CreateCommittedResource(
			new HeapProperties(HeapType.Default), HeapFlags.None, description, ResourceStates.CopyDest, null);

		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[1];
		uint[] rows = new uint[1];
		ulong[] rowSizes = new ulong[1];
		_device.GetCopyableFootprints(description, 0, 1, 0, footprints, rows, rowSizes, out ulong totalBytes);
		uint rowPitch = footprints[0].Footprint.RowPitch;
		// A 3-D texture is one subresource: slice pitch = row pitch x the footprint's row count.
		long slicePitch = (long)rowPitch * Math.Max(1u, rows[0]);

		using ID3D12Resource upload = CreateUploadBuffer(totalBytes);
		Span<byte> mapped = upload.Map<byte>(0, (int)totalBytes);
		for (int z = 0; z < size; z++)
		{
			for (int y = 0; y < size; y++)
			{
				// ((b*Size + g)*Size + r)*4 is the volume order ColorGradingLut wrote.
				lut.Rgba.AsSpan((z * size + y) * size * 4, size * 4)
					.CopyTo(mapped.Slice((int)(z * slicePitch + y * rowPitch), size * 4));
			}
		}
		upload.Unmap(0, null);

		ID3D12CommandAllocator allocator = _allocators[0];
		allocator.Reset();
		_commandList.Reset(allocator, _terrainPipeline);
		_commandList.CopyTextureRegion(
			new TextureCopyLocation(_colorGradingLut, 0), 0, 0, 0,
			new TextureCopyLocation(upload, footprints[0]), null);
		_commandList.ResourceBarrierTransition(_colorGradingLut, ResourceStates.CopyDest, ResourceStates.PixelShaderResource);
		_commandList.Close();
		_queue.ExecuteCommandLists([_commandList]);
		DrainValidation();
		_fenceValue++;
		_queue.Signal(_fence, _fenceValue);
		if (_fence.CompletedValue < _fenceValue)
		{
			_fence.SetEventOnCompletion(_fenceValue, _fenceEvent);
			_fenceEvent.WaitOne();
		}

		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle handle = _srvHeap.GetCPUDescriptorHandleForHeapStart();
		handle.Ptr = UIntPtr.Add(handle.Ptr, (int)(increment * 3));
		_device.CreateShaderResourceView(_colorGradingLut, null, handle);
		if (_props.SrvHeap != null && _props.LutDescriptor >= 0)
		{
			CpuDescriptorHandle propHandle = _props.SrvHeap.GetCPUDescriptorHandleForHeapStart();
			propHandle.Ptr = UIntPtr.Add(propHandle.Ptr, (int)(increment * (uint)_props.LutDescriptor));
			_device.CreateShaderResourceView(_colorGradingLut, null, propHandle);
		}

		_lutEnabled = 1f;
		Console.WriteLine($"lut      {size}^3 R8G8B8A8_UNORM  from {path} <LUTTexturePath>  chart (0,0)-(1024,32) copied verbatim; sampled at the end of the post tail (t3 terrain/water, t1 props)");
		// cLUTWeights = (1,0,0) and cUsedLUTTextures = 1 are PROVEN, not chosen: 0x141ee7980
		// (renderer.c:484364-484389) writes cbPostEffect+0xac = the LUT count and +0xb0/+0xb4/+0xb8 =
		// w[i] only for the LUTs that exist, with w[i] the ambient-area weight from 0x141e43a90
		// (renderer.c:378139-378153: w = 1 - saturate((d - rIn)/(rOut - rIn))), and 1.0 is
		// 0x14550d868. One ambient area contains the camera, so w0 = 1.0, sum = 1.0 (not > 1, so no
		// normalisation). With originalWeight = 1 - sum = 0 (posteffect_colorgrade.fx:41) the LUT
		// REPLACES the colour; the shader body is already that reduction.
		Console.WriteLine("lut      cLUTWeights = (1.0, 0.0, 0.0)  cUsedLUTTextures = 1  from the ambient-area blend (0x141ee7980 renderer.c:484364-484389; 0x141e43a90 renderer.c:378139-378153)  ->  originalWeight 0, the LUT replaces the colour");
	}

	/// <summary>
	/// Uploads <c>cBlueNoiseTex</c> for <c>FixBanding</c> (<c>posteffect_aa_bloom.fx:98/486</c>).
	///
	/// <para>
	/// The engine loads the source path <c>data/graphics/effects/noise/blue_noise_32.png</c> (UTF-16
	/// literal at <c>0x14520a9c0</c>, loaded by <c>0x141e66650</c> at <c>renderer.c:400928</c>) and binds
	/// the result to the constant name <c>cBlueNoiseTex</c> (<c>renderer.c:401021-401061</c>). The shipped
	/// file is <c>blue_noise_32_0.dds</c>: 32x32, one 8-bit channel, 1024 payload bytes
	/// (docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md §4.2). The payload is uploaded as <c>R8_UNORM</c> unchanged — the
	/// engine's own DDS loader maps <c>dwRGBBitCount == 8</c> to <c>R8_UNORM</c>
	/// (<c>0x141db9633..0x141db9638</c>), so there is nothing to decode.
	/// </para>
	///
	/// <para>
	/// A source without the texture (an extracted package) keeps the viewer's integer hash and says so;
	/// the shader branches on <c>blueNoiseEnabled</c> so an unbound t4 is never fetched.
	/// </para>
	/// </summary>
	private void CreateBlueNoiseTexture(Func<string, byte[]?>? textureReader)
	{
		string error = "";
		string blueNoisePath = ShippedPost.BlueNoiseEnginePath;
		byte[]? pixels = textureReader == null ? null : ShippedPost.TryReadBlueNoise(textureReader, out blueNoisePath, out error);
		if (textureReader == null)
		{
			error = "this session has no texture reader";
		}
		if (pixels == null)
		{
			Console.WriteLine($"RenderOmission  post dither: cBlueNoiseTex (constants.fxh:313, posteffect_aa_bloom.fx:98) did not resolve ({error}); FixBanding keeps the shipped +/-1/128 amplitude (:102) but the noise is the viewer integer hash");
			return;
		}

		const int size = ShippedPost.BlueNoiseSize;
		ResourceDescription description = ResourceDescription.Texture2D(Format.R8_UNorm, size, size, 1, 1);
		_blueNoise = _device.CreateCommittedResource(
			new HeapProperties(HeapType.Default), HeapFlags.None, description, ResourceStates.CopyDest, null);
		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[1];
		uint[] rows = new uint[1];
		ulong[] rowSizes = new ulong[1];
		_device.GetCopyableFootprints(description, 0, 1, 0, footprints, rows, rowSizes, out ulong totalBytes);
		uint rowPitch = footprints[0].Footprint.RowPitch;
		using ID3D12Resource upload = CreateUploadBuffer(totalBytes);
		Span<byte> mapped = upload.Map<byte>(0, (int)totalBytes);
		for (int y = 0; y < size; y++)
		{
			pixels.AsSpan(y * size, size).CopyTo(mapped.Slice((int)(y * rowPitch), size));
		}
		upload.Unmap(0, null);

		ID3D12CommandAllocator allocator = _allocators[0];
		allocator.Reset();
		_commandList.Reset(allocator, _terrainPipeline);
		_commandList.CopyTextureRegion(
			new TextureCopyLocation(_blueNoise, 0), 0, 0, 0,
			new TextureCopyLocation(upload, footprints[0]), null);
		_commandList.ResourceBarrierTransition(_blueNoise, ResourceStates.CopyDest, ResourceStates.PixelShaderResource);
		_commandList.Close();
		_queue.ExecuteCommandLists([_commandList]);
		DrainValidation();
		_fenceValue++;
		_queue.Signal(_fence, _fenceValue);
		if (_fence.CompletedValue < _fenceValue)
		{
			_fence.SetEventOnCompletion(_fenceValue, _fenceEvent);
			_fenceEvent.WaitOne();
		}

		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle handle = _srvHeap.GetCPUDescriptorHandleForHeapStart();
		handle.Ptr = UIntPtr.Add(handle.Ptr, (int)(increment * 4));
		_device.CreateShaderResourceView(_blueNoise, null, handle);
		if (_props.SrvHeap != null && _props.NoiseDescriptor >= 0)
		{
			CpuDescriptorHandle propHandle = _props.SrvHeap.GetCPUDescriptorHandleForHeapStart();
			propHandle.Ptr = UIntPtr.Add(propHandle.Ptr, (int)(increment * (uint)_props.NoiseDescriptor));
			_device.CreateShaderResourceView(_blueNoise, null, propHandle);
		}
		_blueNoiseEnabled = 1f;
		Console.WriteLine($"noise    {size}x{size} R8_UNORM  from {blueNoisePath} (engine name {ShippedPost.BlueNoiseEnginePath}, 0x14520a9c0)  cBlueNoiseTex (posteffect_aa_bloom.fx:98 TEXELFETCH .r, & 31)");
	}

	/// <summary>
	/// Creates the bloom render targets and the descriptor windows the six post passes bind, and
	/// resolves the three <c>cbPostEffect</c> bloom fields from the session's shipped ambient
	/// document (<see cref="BloomSettings"/>).
	///
	/// <para>
	/// <c>default.pfx:1-3</c> declares <c>bright0/1/2 = new(0.5, 0.5, RF_R11G11B10F)</c>: half the
	/// frame, <c>R11G11B10F</c>, no mips. The scene colour target the surfaces write is not declared
	/// by the pfx (it is <c>g_ColorInput</c>, bound by name at <c>default.pfx:7</c>); its DXGI format
	/// is UNKNOWN (docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md section 1.5), so <c>R16G16B16A16_FLOAT</c> is used -
	/// the neutral HDR container, which is also what lets the combine mask the bloom addition by the
	/// scene alpha (<c>posteffect_aa_bloom.fx:438-440</c>) while the bright targets carry none.
	/// </para>
	/// </summary>
	private void CreateBloom(Func<string, byte[]?>? textureReader, TerrainMesh terrain)
	{
		string stage = "settings";
		try
		{
			_post.LoadSettings(textureReader, terrain);
			stage = "heaps";
			_post.CreateHeaps(_device);
			stage = "targets";
			CreateBloomTargets();
		}
		catch (Exception ex)
		{
			throw new InvalidOperationException($"bloom step '{stage}' failed: {ex.Message}", ex);
		}
	}

	/// <summary>
	/// (Re)creates the size-dependent bloom resources and their views, and fills the six SRV windows:
	///
	/// <code>
	/// Bright             t0 = scene colour              (default.pfx:7  setTexture(2, g_ColorInput))
	/// BlurHorizontal     t0 = bright0                   (default.pfx:18 setTexture(0, bright0))
	/// BlurVertical       t0 = bright1                   (default.pfx:22)
	/// BlurHorizontalWide t0 = bright2                   (default.pfx:26)
	/// BlurVerticalWide   t0 = bright1                   (default.pfx:30)
	/// Combine            t0 = bright0, t1 = bright2, t2 = scene colour, t3 = LUT, t4 = blue noise
	///                                                    (default.pfx:37-39)
	/// </summary>
	private void CreateBloomTargets()
	{
		if (_post.RtvHeap == null || _post.SrvHeap == null)
		{
			return;
		}
		string stage = "dispose";
		try
		{
			_sceneColor?.Dispose();
			_post.DisposeTargets();
			stage = "scene";
			_sceneColor = _device.CreateCommittedResource(
				new HeapProperties(HeapType.Default),
				HeapFlags.None,
				// The scene colour carries alpha (the combine's halo mask, :438-440) and must hold linear
				// HDR before the tone map, so R11G11B10F - the bright targets' format - cannot be used.
				ResourceDescription.Texture2D(Format.R16G16B16A16_Float, (uint)_width, (uint)_height, 1, 1, flags: ResourceFlags.AllowRenderTarget),
				ResourceStates.PixelShaderResource,
				// The frame clears this target to ClearColor; without it the runtime reports d3d12:820.
				new ClearValue(Format.R16G16B16A16_Float, ClearColor));
			stage = "bright";
			// cColorBufferCopy (water_ocean.fx:488): the opaque scene colour before the water, which the
			// refraction/caustics block samples. A copy of the scene target, created with it so a
			// resize keeps the pair together. It is resolved from the MSAA target (or copied from the
			// scene target) once per frame before the water draw (Dx12Viewer.Frame.cs).
			_sceneColorCopy?.Dispose();
			_sceneColorCopy = _device.CreateCommittedResource(
				new HeapProperties(HeapType.Default),
				HeapFlags.None,
				ResourceDescription.Texture2D(Format.R16G16B16A16_Float, (uint)_width, (uint)_height, 1, 1),
				ResourceStates.PixelShaderResource,
				null);
			_post.CreateTargets(_device, _width, _height);
			_sceneColorState = ResourceStates.PixelShaderResource;
			_post.ResetTargetStates();

			stage = "rtv";
			CpuDescriptorHandle rtv = _post.RtvHeap.GetCPUDescriptorHandleForHeapStart();
			uint rtvIncrement = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
			CpuDescriptorHandle sceneRtv = rtv;
			_device.CreateRenderTargetView(_sceneColor, null, sceneRtv);
			_msaaColor?.Dispose();
			_msaaColor = null;
			if (_msaaSamples > 1)
			{
				_msaaColor = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None,
					ResourceDescription.Texture2D(Format.R16G16B16A16_Float, (uint)_width, (uint)_height, 1, 1, (uint)_msaaSamples, 0, ResourceFlags.AllowRenderTarget),
					ResourceStates.RenderTarget, new ClearValue(Format.R16G16B16A16_Float, ClearColor));
				CpuDescriptorHandle msaaRtv = rtv;
				msaaRtv.Ptr = UIntPtr.Add(rtv.Ptr, (int)(4 * rtvIncrement));
				_device.CreateRenderTargetView(_msaaColor, null, msaaRtv);
			}
			_post.CreateTargetViews(_device, rtv, rtvIncrement);

			_post.FillSrvWindows(_device, _sceneColor, _colorGradingLut, _blueNoise);

			// Slot 5 is the structured cExposureBuffer SRV (constants_posteffect.fxh:75). The buffer
			// is the engine's own 0x140-byte exposure buffer, written by csCalculateExposure
			// (eye_adaptation.fx:237) and seeded with the constructor's proven initial value 1.0
			// (0x141d9f240).
			stage = "eye-adaptation";
			CreateEyeAdaptationResources();
		}
		catch (Exception ex)
		{
			throw new InvalidOperationException($"target step '{stage}' failed: {ex.Message}", ex);
		}
	}

	/// <summary>
	/// Builds the eye-adaptation chain's buffers and descriptors: the engine's 0x140-byte exposure
	/// buffer (default heap, UAV-writable, seeded with the constructor's initial 1.0 through a copy),
	/// the per-tile and merged histogram buffers at the shipped sizes
	/// (<c>ceil(rect/32)^2 * 64</c> uints and <c>64</c> uints, <c>0x141d9f0b0</c>), the 64-byte
	/// <c>cbHistogram</c> upload (<c>0x141ee8780</c> uploads exactly 0x40 bytes) and one 8-slot heap
	/// holding the CBV, the four SRVs and the three UAVs the four dispatches bind. The t5 slot of
	/// every post-pass window receives the exposure buffer's SRV.
	/// </summary>
	private void CreateEyeAdaptationResources()
	{
		if (_eye.ExposureBuffer != null)
		{
			// Resize: CreateBloomTargets has just replaced the scene colour. Before this, everything
			// below ran only once, so _eyeHeap kept an SRV of the DISPOSED scene colour and the histogram
			// compute read freed memory every frame -> GPU page fault -> driver TDR (nvlddmkm, 2026-11-07)
			// -> device removed -> crash. Rebuild every size-dependent piece against the new frame.
			_eye.Resize(_device, _width, _height, _sceneColor);
		}
		else
		{
			_eye.CreateBuffers(_device, _width, _height);

			// 0x141d9f240: the buffer object is 0x140 zeroed bytes with the first float at 1.0.
			using (ID3D12Resource seed = CreateUploadBuffer(EyeAdaptationPass.ExposureBufferBytes))
			{
				Span<float> exposure = seed.Map<float>(0, EyeAdaptationPass.ExposureBufferBytes / sizeof(float));
				exposure.Clear();
				exposure[0] = 1f;
				seed.Unmap(0, null);

				ID3D12CommandAllocator allocator = _allocators[0];
				allocator.Reset();
				_commandList.Reset(allocator, _terrainPipeline);
				_commandList.CopyBufferRegion(_eye.ExposureBuffer, 0, seed, 0, EyeAdaptationPass.ExposureBufferBytes);
				_commandList.Close();
				_queue.ExecuteCommandLists([_commandList]);
		DrainValidation();
				_fenceValue++;
				_queue.Signal(_fence, _fenceValue);
				if (_fence.CompletedValue < _fenceValue)
				{
					_fence.SetEventOnCompletion(_fenceValue, _fenceEvent);
					_fenceEvent.WaitOne();
				}
			}

			_eye.CreateViews(_device, _width, _height, _sceneColor!);
		}

		_post.WriteExposureViews(_device, _eye.ExposureBuffer);

		Console.WriteLine($"eye      cbHistogram from CPostEffectManager ctor 0x141e8417f..0x141e841cc: min {_eye.Settings.HistogramMin:0.####} max {_eye.Settings.HistogramMax:0.####} (range {_eye.Settings.HistogramRange:0.####}) filter {_eye.Settings.HistogramFilterMin:0.####}/{_eye.Settings.HistogramFilterMax:0.####} exposure clamp {_eye.Settings.MinExposure:0.####}/{_eye.Settings.MaxExposure:0.####} progressive {_eye.Settings.Progressive} speeds {_eye.Settings.AdaptationSpeedUp:0.####}/{_eye.Settings.AdaptationSpeedDown:0.####}; csPerTileHistogram -> csMergeHistograms -> csCalculateExposure over the frame's own HDR target; cUseEyeAdaptation (the scene multiply) = {(EyeAdaptationMultiply ? 1 : 0)} (--eye-adaptation) because the gate byte's only byte-wide writer in the whole image is the constructor's zero (0x141e8416e)");
	}

	/// <summary>
	/// Runs the engine's eye-adaptation chain over the frame's HDR scene colour target, in the
	/// dispatch order <c>0x141ee8780</c> records them (docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md §3.4): zero the
	/// merged histogram, one group per 32x32 tile, <c>ceil(tiles/1024)</c> merge groups, one exposure
	/// thread. The result stays in <c>cExposureBuffer[0]</c> for the post chain; the scene target is
	/// left in pixel-shader state for the bloom bright pass.
	/// <para>
	/// Synchronization (win32/direct3d12 multi-engine rules): every dispatch, the copy chain and the
	/// bloom passes live in the frame's single command list on the one DIRECT queue, so in-queue
	/// ordering is the only guarantee needed - no cross-queue fences. The CPU reads GPU results only
	/// through <see cref="ReadEyeExposureOnce"/>, which fences after the copy and waits before
	/// mapping. If the chain ever moves to a COMPUTE queue, the histogram and exposure buffers need
	/// per-frame renaming plus queue-to-queue fence waits (the doc's ring-buffer latency pattern).
	/// </para>
	/// </summary>
	private void RunEyeAdaptation()
	{
		_eye.Record(_device, _commandList, _width, _height, _sceneColor, ref _sceneColorState);
	}

	/// <summary>Runs the bloom chain and the combine (<see cref="PostChain.Record"/>).</summary>
	private void DrawPostEffects()
	{
		_post.Record(_device, _commandList, _sceneColor, ref _sceneColorState, _renderTargets[_frameIndex], _rtvHeap, _frameIndex, _width, _height,
			new PostTailInputs(_exposure, _toneMapMaxLinear, _toneMapWhite, _toneMappingEnabled, CDarkeningFactor, CGammaAdjust, _lutEnabled, _blueNoiseEnabled, EyeAdaptationMultiply && !_eye.Failed));
	}

	/// <summary>
	/// Emits the <c>D3D12_RESOURCE_BARRIER</c> UAV form (<c>using-resource-barriers</c>: all prior
	/// UAV accesses to the resource complete before any future UAV access). Vortice 3.8.3 wraps it
	/// as the command-list companion of <c>ResourceBarrierTransition</c>; its struct factory is
	/// <c>ResourceBarrier.BarrierUnorderedAccessView</c> and the payload type is
	/// <c>ResourceUnorderedAccessViewBarrier</c> (D3D12_RESOURCE_UAV_BARRIER).
	/// </summary>
	private void UavBarrier(ID3D12Resource resource)
	{
		_commandList.ResourceBarrierUnorderedAccessView(resource);
	}

	/// <summary>Barrier helper that keeps the tracked state of a resource honest.</summary>
	private void Transition(ID3D12Resource resource, ref ResourceStates state, ResourceStates next)
	{
		if (state == next)
		{
			return;
		}
		_commandList.ResourceBarrierTransition(resource, state, next);
		state = next;
	}
}
