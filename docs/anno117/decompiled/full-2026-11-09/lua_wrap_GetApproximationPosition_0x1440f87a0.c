/* Anno 117 0x1440f87a0 lua_wrap_GetApproximationPosition — CONFIRMED: Luau C wrapper (same pattern) | Ghidra 12.3 decompilation, body rebuilt by flow (128 insns); see the doc that cites this file. */

undefined8
FUN_1440f87a0(undefined8 param_1,undefined8 param_2,undefined8 param_3,undefined8 param_4,
             undefined8 param_5,long param_6)

{
  undefined *puVar1;
  code *pcVar2;
  long lVar3;
  long *plVar4;
  undefined8 *puVar5;
  int iVar6;
  int iVar7;
  undefined8 uVar8;
  undefined8 uStack0000000000000018;
  undefined8 uStack0000000000000020;
  undefined8 uStack_58;
  undefined4 uStack_50;
  undefined4 uStack_48;
  char cStack_38;
  
  uStack0000000000000018 = param_4;
  uStack0000000000000020 = param_3;
  lVar3 = func_0x000144be8a90(param_3,param_4,0xffffd8ed);
  if ((*(int *)(lVar3 + 0xc) == 8) || (*(int *)(lVar3 + 0xc) == 2)) {
    func_0x000144be8a90();
  }
  puVar1 = *(undefined **)(param_6 + 0x10);
  if ((((*(undefined **)(param_6 + 8) <= puVar1) || (puVar1 == &UNK_1458f7328)) ||
      (*(int *)(puVar1 + 0xc) != 0)) &&
     ((lVar3 = FUN_140e7b260(), lVar3 != 0 && (*(long *)(lVar3 + 8) != 0)))) {
    plVar4 = (long *)func_0x000144be8a90();
    iVar7 = 0;
    if (*(int *)((long)plVar4 + 0xc) == 8) {
      puVar5 = (undefined8 *)(*plVar4 + 0x10);
    }
    else if (*(int *)((long)plVar4 + 0xc) == 2) {
      puVar5 = (undefined8 *)*plVar4;
    }
    else {
      puVar5 = (undefined8 *)0x0;
    }
    pcVar2 = (code *)*puVar5;
    func_0x000144be9390();
    uVar8 = func_0x000140e7e770();
    if (cStack_38 == (char)iVar7) {
      FUN_1403aec80();
      func_0x0001403954a0();
      FUN_140e7db30();
      pcVar2 = (code *)swi(3);
      uVar8 = (*pcVar2)();
      return uVar8;
    }
    (*pcVar2)(uVar8,param_2,uStack_48);
    iVar6 = iVar7;
    lVar3 = FUN_144102230();
    if (lVar3 != 0) {
      *(undefined8 *)(lVar3 + 0x10) = uStack_58;
      *(undefined4 *)(lVar3 + 0x18) = uStack_50;
      *(undefined8 **)(lVar3 + 8) = (undefined8 *)(lVar3 + 0x10);
      iVar7 = iVar6;
    }
    if (iVar7 == 0) {
      return 1;
    }
    FUN_1403aec80();
    func_0x0001403954a0();
    FUN_140e7db30();
  }
  FUN_140e7db30();
  pcVar2 = (code *)swi(3);
  uVar8 = (*pcVar2)();
  return uVar8;
}

