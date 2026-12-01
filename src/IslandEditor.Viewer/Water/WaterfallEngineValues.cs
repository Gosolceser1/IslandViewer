using IslandEditor.Core.Games;

namespace IslandEditor.Viewer.Water;

/// <summary>
/// Anno 1800 particle/waterfall values read from Anno1800.exe at run time (waterfall audit,
/// docs/anno1800/engine/ANNO1800-WATER-ENGINE-MAP.md section J). Instruction bytes are checked before an operand is taken.
/// <list type="bullet">
/// <item>PARTICLE cfg reset <c>sub_141cb5ed0</c>: <c>mov qword [rbx+0xd0], imm32</c> at 0x141cb5f77 sets the flag bytes
/// +0xd0..+0xd7 (ReceiveShadows +0xd0, SoftParticlesEnabled +0xd1, EarlyPass +0xd2, IsEmitterBound +0xd3, UseDepthBias +0xd4,
/// UseVeryHighDepthBias +0xd5, ...), and <c>mov word [rbx+0xd8], imm16</c> at 0x141cb5f82 sets AlwaysVisible +0xd8 and
/// DarkenAtNight +0xd9. The cfg reader (<c>sub_141cb6070</c>) leaves a field at this reset value when its key is absent.</item>
/// <item>ColorBoost (<c>sub_14f9c75a0</c>): pow(byte x [0x14550dc58] / [0x14550dde8], [0x14550da78]) + [0x14550d868].</item>
/// </list>
/// </summary>
internal static class WaterfallEngineValues
{
	private static long? FlagQword => EngineConstant.Immediate(0x141cb5f77, "48C783D0000000", 4, "ParticleCfgFlagReset");

	private static long? DarkenWord => EngineConstant.Immediate(0x141cb5f82, "66C783D8000000", 2, "ParticleCfgDarkenReset");

	/// <summary>Byte <paramref name="offset"/> (0xd0..0xd7) of the reset qword (imm32 sign-extended to 64 bits); null when not read.</summary>
	private static bool? FlagByte(int offset) => FlagQword is long q ? ((q >> (8 * (offset - 0xd0))) & 0xff) != 0 : null;

	public static bool? ReceiveShadowsDefault => FlagByte(0xd0);

	public static bool? SoftParticlesDefault => FlagByte(0xd1);

	public static bool? IsEmitterBoundDefault => FlagByte(0xd3);

	public static bool? UseDepthBiasDefault => FlagByte(0xd4);

	public static bool? UseVeryHighDepthBiasDefault => FlagByte(0xd5);

	/// <summary>DarkenAtNight = byte +0xd9, the high byte of the word stored at +0xd8.</summary>
	public static bool? DarkenAtNightDefault => DarkenWord is long w ? ((w >> 8) & 0xff) != 0 : null;

	/// <summary>The material colour boost for a shipped ColorBoost byte (absent = byte 0, as the material record starts).</summary>
	public static float ColorBoost(int? value)
	{
		float scale = EngineConstant.Float(0x14550dc58, "ColorBoostScale");
		float divisor = EngineConstant.Float(0x14550dde8, "ColorBoostDivisor");
		float exponent = EngineConstant.Float(0x14550da78, "ColorBoostExponent");
		float one = EngineConstant.Float(0x14550d868, "ColorBoostOffset");
		return MathF.Pow((value ?? 0) * scale / divisor, exponent) + one;
	}
}
