/* Anno 117 0x142c906f0 bezier_path_component_dtor — CONFIRMED: vtable 0x1457275e8 slot 0 | Ghidra 12.3 decompilation, body rebuilt by flow (23 insns); see the doc that cites this file. */

undefined8 * FUN_142c906f0(undefined8 param_1,undefined8 param_2,ulong param_3,undefined8 *param_4)

{
  *param_4 = &UNK_1457275e8;
  param_4[2] = &UNK_1455c2520;
  FUN_14038e9e0(param_4,param_2,param_3,param_4 + 9);
  FUN_142280ae0();
  if ((param_3 & 1) != 0) {
    func_0x000144f79a40();
  }
  return param_4;
}

