using System.Numerics;

namespace IslandEditor.Viewer;

/// <summary>
/// The engine's sky-pass inputs: the seven <c>&lt;Atmosphere&gt;</c> graphs of the global ambient
/// document evaluated at the local document's <c>&lt;Time&gt;</c> and multiplied by the same-named
/// variance, i.e. the seven registers of <c>cbScattering</c> (<c>include/constants_scattering.fxh:18-33</c>,
/// <c>register(b2)</c>, 0x70 bytes), plus the three <c>cbPerFrame</c> values the scattering reads
/// (<c>include/constants.fxh:83/84/134</c>).
///
/// <para>
/// Everything here is a shipped value or a <c>RenderOmission</c>; see
/// docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md section 1.3/1.4 for the provenance of every member and section 2
/// for the graph pairing. The evaluation is the existing <see cref="LightingGraph.Evaluate"/>, which
/// is the engine's <c>EvalFloat4</c> (<c>0x141fc95f0</c>: alpha pre-multiplied, linear in t, clamped).
/// </para>
/// </summary>
internal sealed partial class SkyAtmosphere
{
	/// <summary>Time of day from the local document's <c>&lt;Time&gt;</c>.</summary>
	public required float Time { get; init; }

	/// <summary>The local ambient document that supplied the atmosphere values.</summary>
	public required string LocalPath { get; init; }

	/// <summary>The global document the graphs came from.</summary>
	public required string GlobalPath { get; init; }

	// cbScattering, in the shipped declaration order (constants_scattering.fxh:18-33). The pairing
	// graph x variance is docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md section 2.4.
	public required Vector3 ZenithColor { get; init; }              // +0x00
	public required float RelativeCameraHeight { get; init; }       // +0x0c
	public required Vector3 HorizonColor { get; init; }             // +0x10
	public required float CameraHeightFactor { get; init; }         // +0x1c
	public required Vector3 HorizonFalloff { get; init; }           // +0x20
	/// <summary>
	/// <c>cScatteringIntensity</c> (+0x2c): <c>(1 − state+0x7f0 · cbScattering+0x68) · state+0x7fc</c>
	/// (<c>0x141da3389..0x141da3470</c>, stored by <c>0x141da34a3 MOVSS [RDI+0xfc],XMM7</c>).
	/// <c>cbScattering+0x68</c> is NOT FOUND and is uploaded as 0
	/// (<see cref="ScatteringParameter68"/>), which leaves <c>state+0x7fc</c>.
	/// </summary>
	public required float Intensity { get; init; }                  // +0x2c
	public required Vector3 SunColor { get; init; }                 // +0x30
	public required float SunCosOuterAngle { get; init; }           // +0x3c
	public required Vector3 SunFalloff { get; init; }               // +0x40
	public required float SunFactor { get; init; }                  // +0x4c
	/// <summary>
	/// <c>cScatteringDistanceFalloff</c> (+0x50..+0x58): <c>max(state+0x804, 0.01) · (1, 0.9, 0.75)</c>
	/// (<c>0x141da337a..0x141da34bb</c>, stored by the three <c>MOVSS [RDI+0x120/+0x124/+0x128]</c>).
	/// </summary>
	public required Vector3 DistanceFalloff { get; init; }          // +0x50
	/// <summary>
	/// The state half of <c>cbScattering+0x5c</c> <c>cScatteringStart</c>, <b>without</b> the camera
	/// near plane: <c>trunc(trunc(50·(1 − clamp)) · state+0x7f0)</c>, i.e. the offset
	/// <c>0x141da3315..0x141da3325</c> computes before <c>0x141da3339 ADDSS XMM8,[RCX+0x140]</c> adds
	/// <c>camera+0x140</c> (near). The camera half is per frame, so
	/// <c>Dx12Viewer.UploadScattering</c> writes the sum into the block every frame; the value here
	/// is only what the block is created with.
	/// </summary>
	public required float StartOffset { get; init; }                // +0x5c (state part)
	/// <summary>
	/// <c>cScatteringFactor</c> (+0x60). <b>Per-frame</b>: <c>1 / (camera far − start − 5)</c>, or 0
	/// when that denominator is not positive (<c>0x141da3361..0x141da3376</c>, stored by
	/// <c>0x141da34d3 MOVSS [RDI+0x130],XMM6</c>). The viewer writes it per frame
	/// (<c>Dx12Viewer.UploadScattering</c>); the value here is only what the block is created with.
	/// </summary>
	public required float Factor { get; init; }                     // +0x60
	/// <summary>
	/// <c>&lt;Atmosphere&gt;&lt;SlopeScatteringFactor&gt;</c>, read by the engine parser into
	/// <c>CAmbientSettings+0x750</c> (<c>0x141c6e055</c>). Its consumer is
	/// <c>0x141da3320 MULSS XMM0,XMM11</c>: the multiplier inside <c>cScatteringStart</c>
	/// (docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md §2). Null when the document does not carry the
	/// key; the mapping of the key to that state field is INFERRED (§6.1), so the viewer reports it.
	/// </summary>
	public required float? SlopeScatteringFactor { get; init; }
	/// <summary><c>&lt;Atmosphere&gt;&lt;Rain&gt;</c> — the rain-side scalar of the start clamp (state <c>+0xba4</c>, INFERRED, §6.1).</summary>
	public float? Rain { get; init; }
	/// <summary><c>&lt;Atmosphere&gt;&lt;Snow&gt;</c> — the snow-side scalar of the start clamp (state <c>+0xbac</c>, INFERRED, §6.1).</summary>
	public float? Snow { get; init; }

	/// <summary>
	/// <c>cbScattering+0x68</c>, the spare dword <c>cScatteringIntensity</c> multiplies
	/// <c>state+0x7f0</c> by (<c>0x141da33a2 MULSS XMM11,[RDI+0x138]</c>). It is <b>NOT FOUND</b>: no
	/// store anywhere in the image overlaps it and the fill writes every other dword of the block
	/// (docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md §4/§7). 0 is the neutral identity; the omission
	/// is printed by <see cref="ReportOmissions"/>.
	/// </summary>
	public const float ScatteringParameter68 = 0f;

	/// <summary>
	/// The two weather terms the <c>cScatteringStart</c> clamp adds to <c>&lt;Rain&gt;</c>/<c>&lt;Snow&gt;</c>
	/// live in the wind/weather singleton <c>*(0x1462bc7c8)+0xc / +0x8</c> (<c>0x141da32e0 ADDSS</c>,
	/// <c>0x141da32f1 ADDSS</c>). That object is <b>NOT FOUND</b> — no shipped file names it and the
	/// producer of the two fields is not traced — so 0 (no precipitation) is uploaded and the omission
	/// is printed.
	/// </summary>
	public const float WeatherSingletonScalar = 0f;

	/// <summary>
	/// The by-name reading of the same two slots: <c>ScatteringIntensityGraph × ScatteringIntensityVariance</c>
	/// and <c>max(ScatteringFallOffGraph × ScatteringFallOffVariance, 0.01) · (1, 0.9, 0.75)</c>. Not
	/// uploaded; printed next to the binary pairing so the two readings of §6.1 can be compared
	/// (docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md §8).
	/// </summary>
	public required float IntensityByName { get; init; }

	/// <summary>See <see cref="IntensityByName"/>.</summary>
	public required Vector3 DistanceFalloffByName { get; init; }

	/// <summary><c>cTimeOfDay</c> (constants.fxh:83): x time of day, y IsDay, z DayProgress, w NightProgress.</summary>
	public required Vector4 TimeOfDay { get; init; }

	/// <summary><c>cDayNight</c> (constants.fxh:84): x day ratio, y night ratio, z day value, w night value.</summary>
	public required Vector4 DayNight { get; init; }

	/// <summary>
	/// <c>cLgtDirectionUncapped</c> (constants.fxh:134): the direction the light travels, unclamped.
	/// The shipped <c>&lt;LightDirection&gt;</c> is exactly that vector (AmbientSettings.cs:79-87), so
	/// it is used without negation; the scattering negates it in the shader
	/// (<c>functions_scattering.fxh:19</c> uses <c>-cLgtDirectionUncapped</c>).
	/// </summary>
	public required Vector3 LightDirectionUncapped { get; init; }

	/// <summary>The 28 dwords of <c>cbScattering</c> (0x70 bytes) in declaration order.</summary>
	// The sun disc, decoded (Binary Ninja, Anno1800.exe): the ambient Atmosphere group (ambient +0x7e8, reader
	// sub_141c6e030) has no tag for +0x80/+0x84/+0x88 - the gap between SunEnabled (+0x6c) and InvertCloudShadows (+0x8c) -
	// so no shipped document sets them and they keep the group constructor's values (sub_14f901e30, called by the ambient
	// record ctor sub_14f906fc0): MOV dword [rcx+0x80], imm (inner angle, rad) at 0x14f901f6e, [rcx+0x84] (outer angle) at
	// 0x14f901f78, [rcx+0x88] (falloff) at 0x14f901f82. The consumer sub_141da2ef0 (0x141da3222..0x141da3286) turns them into
	// cbScattering: cos outer = cos(+0x86c); factor = SunEnabled (+0x854) ? 1 / (cos(+0x868) - cos outer) : 0 (also 0 when
	// render flag +0x13c bit 2); falloff = +0x870 broadcast. These replace the former live-register measurements.

	/// <summary>Sun disc inner angle (rad): the Atmosphere group ctor's immediate at 0x14f901f6e.</summary>
	public static float EngineSunInnerAngle { get; } = IslandEditor.Core.Games.EngineConstant.ImmediateFloat(0x14f901f6e, "C78180000000", "AtmosphereSunInnerAngle");

	/// <summary>Sun disc outer angle (rad): the Atmosphere group ctor's immediate at 0x14f901f78.</summary>
	public static float EngineSunOuterAngle { get; } = IslandEditor.Core.Games.EngineConstant.ImmediateFloat(0x14f901f78, "C78184000000", "AtmosphereSunOuterAngle");

	/// <summary>cbScattering+0x3C cScatteringSunCosOuterAngle = cos(outer angle) (sub_141da2ef0, 0x141da3236).</summary>
	public static float EngineSunCosOuterAngle => MathF.Cos(EngineSunOuterAngle);

	/// <summary>cbScattering+0x4C cScatteringSunFactor when SunEnabled = [0x14550d868] / (cos inner - cos outer) (0x141da3253..0x141da3268).</summary>
	public static float EngineSunFactor => IslandEditor.Core.Games.EngineConstant.Float(0x14550d868, "One") / (MathF.Cos(EngineSunInnerAngle) - EngineSunCosOuterAngle);

	/// <summary>cbScattering+0x40 cScatteringSunFalloff: the Atmosphere group ctor's immediate at 0x14f901f82, broadcast (0x141da3278).</summary>
	public static float EngineSunFalloff { get; } = IslandEditor.Core.Games.EngineConstant.ImmediateFloat(0x14f901f82, "C78188000000", "AtmosphereSunFalloff");

	/// <summary>The local ambient's &lt;SunEnabled&gt;.</summary>
	public bool SunEnabled { get; init; }

	public float[] Registers()
	{
		float[] r = new float[28];
		r[0] = ZenithColor.X;
		r[1] = ZenithColor.Y;
		r[2] = ZenithColor.Z;
		r[3] = RelativeCameraHeight;
		r[4] = HorizonColor.X;
		r[5] = HorizonColor.Y;
		r[6] = HorizonColor.Z;
		r[7] = CameraHeightFactor;
		r[8] = HorizonFalloff.X;
		r[9] = HorizonFalloff.Y;
		r[10] = HorizonFalloff.Z;
		r[11] = Intensity;
		r[12] = SunColor.X;
		r[13] = SunColor.Y;
		r[14] = SunColor.Z;
		r[15] = SunCosOuterAngle;
		r[16] = SunFalloff.X;
		r[17] = SunFalloff.Y;
		r[18] = SunFalloff.Z;
		r[19] = SunFactor;
		r[20] = DistanceFalloff.X;
		r[21] = DistanceFalloff.Y;
		r[22] = DistanceFalloff.Z;
		r[23] = StartOffset;
		r[24] = Factor;
		// 25..27 stay 0: the block is padded to 7 registers (0x70 bytes).
		return r;
	}
}
