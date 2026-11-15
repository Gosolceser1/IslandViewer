/* Anno 117 0x14227e220 bezier_curve_dtor — CONFIRMED: slot 0 of the BezierCurve vtable 0x1455c2520; frees the vectors | Ghidra 12.3 decompilation, body rebuilt by flow (21 insns); see the doc that cites this file. */

undefined8 * FUN_14227e220(undefined8 param_1,undefined8 param_2,ulong param_3,undefined8 *param_4)

{
  *param_4 = &UNK_1455c2520;
  FUN_14038e9e0(param_4,param_2,param_3,param_4 + 7);
  FUN_142280ae0();
  if ((param_3 & 1) != 0) {
    func_0x000144f79a40();
  }
  return param_4;
}

