/* Anno 117 0x140e86880 bezier_curve_make_shared — CONFIRMED: control block (counts 1/1), BezierCurve vtable 0x1455c2520, Reset | Ghidra 12.3 decompilation, body rebuilt by flow (40 insns); see the doc that cites this file. */

undefined8 * FUN_140e86880(void)

{
  undefined1 (*pauVar1) [16];
  undefined1 (*pauVar2) [16];
  undefined8 *in_RCX;
  undefined1 (*pauStack0000000000000008) [16];
  
  pauStack0000000000000008 = (undefined1 (*) [16])in_RCX;
  pauVar2 = (undefined1 (*) [16])FUN_144f79c90();
  *pauVar2 = (undefined1  [16])0x0;
  *(undefined4 *)(*pauVar2 + 8) = 1;
  *(undefined4 *)(*pauVar2 + 0xc) = 1;
  *(undefined **)*pauVar2 = &UNK_14557aa48;
  pauVar1 = pauVar2 + 1;
  *(undefined **)*pauVar1 = &UNK_1455c2520;
  *(undefined8 *)(pauVar2[1] + 8) = 0;
  *(undefined8 *)pauVar2[2] = 0;
  *(undefined8 *)(pauVar2[2] + 8) = 0;
  *(undefined8 *)(pauVar2[4] + 8) = 0;
  *(undefined8 *)pauVar2[5] = 0;
  *(undefined8 *)(pauVar2[5] + 8) = 0;
  pauStack0000000000000008 = pauVar2;
  FUN_14227e2a0();
  *in_RCX = pauVar1;
  in_RCX[1] = pauVar2;
  return in_RCX;
}

