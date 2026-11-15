/* Anno 117 0x1436645b0 owner_ctor_vt1457d36c0 — OBSERVED: class with vtable 0x1457d36c0, BezierCurve at +0xa8, Reset | Ghidra 12.3 decompilation, body rebuilt by flow (57 insns); see the doc that cites this file. */

undefined8 *
FUN_1436645b0(undefined8 param_1,undefined8 param_2,undefined8 param_3,undefined8 *param_4)

{
  undefined8 *puVar1;
  undefined8 uVar2;
  undefined8 *puStack0000000000000008;
  undefined8 uStack0000000000000020;
  
  uVar2 = 0;
  puStack0000000000000008 = param_4;
  uStack0000000000000020 = param_2;
  puVar1 = (undefined8 *)FUN_144f79c90();
  puVar1[1] = uVar2;
  *puVar1 = &UNK_1457d36c0;
  *(int *)(puVar1 + 2) = (int)uVar2;
  puStack0000000000000008 = puVar1;
  func_0x00014045dd00();
  puVar1[0x15] = &UNK_1455c2520;
  puVar1[0x16] = uVar2;
  puVar1[0x17] = uVar2;
  puVar1[0x18] = uVar2;
  puVar1[0x1c] = uVar2;
  puVar1[0x1d] = uVar2;
  puVar1[0x1e] = uVar2;
  FUN_14227e2a0();
  puVar1[0x23] = uVar2;
  puVar1[0x24] = uVar2;
  puVar1[0x25] = uVar2;
  puVar1[0x26] = uVar2;
  puVar1[0x27] = uVar2;
  puVar1[0x28] = uVar2;
  puVar1[0x29] = uVar2;
  puVar1[0x2a] = uVar2;
  puVar1[0x2b] = uVar2;
  *(undefined2 *)(puVar1 + 0x2c) = 0x100;
  *(int *)((long)puVar1 + 0x164) = (int)uVar2;
  puVar1[0x2d] = uVar2;
  puVar1[0x2e] = uVar2;
  puVar1[0x2f] = uVar2;
  *(int *)(puVar1 + 0x30) = (int)uVar2;
  *(char *)(puVar1 + 0x32) = (char)uVar2;
  *param_4 = puVar1;
  return param_4;
}

