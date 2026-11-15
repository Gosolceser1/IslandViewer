/* Anno 117 0x1440e56e0 lua_BezierPath_call_ctor — INFERRED: BezierPath __call (bound at 0x1440d5735); calls Reset 0x14227e2a0 at 0x1440e57eb | Ghidra 12.3 decompilation, body rebuilt by flow (108 insns); see the doc that cites this file. */

/* WARNING: Globals starting with '_' overlap smaller symbols at the same address */

undefined8 FUN_1440e56e0(undefined8 param_1,undefined8 param_2,undefined8 param_3,long param_4)

{
  undefined8 *puVar1;
  long *plVar2;
  code *pcVar3;
  long lVar4;
  undefined *puVar5;
  undefined8 uVar6;
  undefined8 *puVar7;
  long in_GS_OFFSET;
  undefined8 uStack0000000000000018;
  
  uVar6 = 0;
  uStack0000000000000018 = param_2;
  if (*(ulong *)(*(long *)(param_4 + 0x18) + 0x40) <= *(ulong *)(*(long *)(param_4 + 0x18) + 0x48))
  {
    FUN_144bf38e0();
  }
  if ((*(byte *)(param_4 + 1) & 4) != 0) {
    *(byte *)(param_4 + 1) = *(byte *)(param_4 + 1) & 0xfb;
    *(undefined8 *)(param_4 + 0x68) = *(undefined8 *)(*(long *)(param_4 + 0x18) + 0x30);
    *(long *)(*(long *)(param_4 + 0x18) + 0x30) = param_4;
  }
  lVar4 = FUN_144bf2560();
  *(undefined **)(lVar4 + 0x90) = &UNK_140b91a80;
  plVar2 = *(long **)(param_4 + 8);
  *plVar2 = lVar4;
  *(undefined4 *)((long)plVar2 + 0xc) = 8;
  *(long *)(param_4 + 8) = *(long *)(param_4 + 8) + 0x10;
  puVar7 = (undefined8 *)(lVar4 + 0x10);
  *(undefined8 *)(lVar4 + 0x18) = uVar6;
  *puVar7 = &UNK_145818e58;
  FUN_140b93a00();
  puVar5 = (undefined *)(*(long *)(param_4 + 8) + -0x10);
  if ((puVar5 == &UNK_1458f7328) || (*(int *)(*(long *)(param_4 + 8) + -4) != 6)) {
    *(undefined **)(param_4 + 8) = puVar5;
    (**(code **)*puVar7)();
    if ((*(int *)(**(long **)(in_GS_OFFSET + 0x58) + 0x10) < _DAT_1474f5228) &&
       (FUN_144f79d74(), _DAT_1474f5228 == -1)) {
      FUN_144f79c78();
      FUN_144f79d08();
    }
  }
  else {
    FUN_144bea290();
    if (puVar7 != (undefined8 *)0x0) {
      puVar1 = puVar7 + 2;
      *puVar1 = &UNK_1455c2520;
      puVar7[3] = uVar6;
      puVar7[4] = uVar6;
      puVar7[5] = uVar6;
      puVar7[9] = uVar6;
      puVar7[10] = uVar6;
      puVar7[0xb] = uVar6;
      FUN_14227e2a0();
      puVar7[1] = puVar1;
      return 1;
    }
  }
  FUN_1403aec80();
  func_0x0001403954a0();
  FUN_140e7db30();
  pcVar3 = (code *)swi(3);
  uVar6 = (*pcVar3)();
  return uVar6;
}

