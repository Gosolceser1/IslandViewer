/* Anno 117 0x14d885cc0 bezier_path_component_ctor — CONFIRMED: installs vtable 0x1457275e8 and the BezierCurve vtable 0x1455c2520 at +0x10, then Reset | Ghidra 12.3 decompilation, body rebuilt by flow (24 insns); see the doc that cites this file. */

undefined8 * FUN_14d885cc0(void)

{
  undefined8 *in_RCX;
  undefined8 *puStack0000000000000008;
  
  in_RCX[1] = 0;
  *in_RCX = &UNK_1457275e8;
  puStack0000000000000008 = in_RCX + 2;
  *puStack0000000000000008 = &UNK_1455c2520;
  in_RCX[3] = 0;
  in_RCX[4] = 0;
  in_RCX[5] = 0;
  in_RCX[9] = 0;
  in_RCX[10] = 0;
  in_RCX[0xb] = 0;
  FUN_14227e2a0();
  return in_RCX;
}

