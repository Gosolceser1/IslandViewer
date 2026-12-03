using IslandEditor.Core.Games;

namespace IslandEditor.Viewer.Water;

/// <summary>
/// Anno 1800 river/lake property defaults and mesh limits, read from Anno1800.exe at run time. Each instruction's
/// bytes are checked before its operand is taken (<see cref="EngineConstant"/>), so a different build reports NOT FOUND.
/// <list type="bullet">
/// <item>CPropertyRiver serializer <c>sub_140da6080</c>: WaterColor default = imm32 of <c>mov r9d, imm32</c> at 0x140da60ba;
/// RenderFlags default = <c>lea r9d, [r12+imm8]</c> at 0x140da60d3 with r12 = 0 (<c>xor r12d, r12d</c> at 0x140da60af);
/// Turbidity default [0x14550d868] (compared at 0x140da60f7, written only when different).</item>
/// <item>CPropertyLake serializer <c>sub_14105e000</c>: WaterColor imm32 at 0x14105e02a, RenderFlags imm32 at 0x14105e043.</item>
/// <item>RenderOrder default 0: <c>xor r9d, r9d</c> at 0x140da6620.</item>
/// <item>Mesh builders: a river needs <c>cmp r8d, imm8</c> (0x141e4001f, sub_141e3fff0) points, a lake <c>cmp r14d, imm8</c>
/// (0x141e3f4ae, sub_141e3f440); a river's bounds grow by width x [0x14550d700] (0x141e3e4d0, sub_141e3e3e0).</item>
/// </list>
/// </summary>
internal static class InlandWaterDefaults
{
	public static int? RiverColorArgb => (int?)EngineConstant.Immediate(0x140da60ba, "41B9", 4, "RiverDefaultWaterColor");

	public static int? LakeColorArgb => (int?)EngineConstant.Immediate(0x14105e02a, "41B9", 4, "LakeDefaultWaterColor");

	public static int? RiverRenderFlags =>
		EngineConstant.Is(0x140da60af, "4533E4", "RiverSerializerZeroR12") ? (int?)EngineConstant.Immediate(0x140da60d3, "458D4C24", 1, "RiverDefaultRenderFlags") : null;

	public static int? LakeRenderFlags => (int?)EngineConstant.Immediate(0x14105e043, "41B9", 4, "LakeDefaultRenderFlags");

	/// <summary>0 when the serializer's <c>xor r9d, r9d</c> is where it was decoded; null otherwise.</summary>
	public static int? RenderOrder => EngineConstant.Is(0x140da6620, "4533C9", "InlandDefaultRenderOrder") ? 0 : null;

	public static float Turbidity => EngineConstant.Float(0x14550d868, "InlandDefaultTurbidity");

	public static int? RiverMinPoints => (int?)EngineConstant.Immediate(0x141e4001f, "4183F8", 1, "RiverMinPoints");

	public static int? LakeMinPoints => (int?)EngineConstant.Immediate(0x141e3f4ae, "4183FE", 1, "LakeMinPoints");

	public static float BoundsHalf => EngineConstant.Float(0x14550d700, "RiverBoundsHalf");
}
