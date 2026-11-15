/* Anno 117 0x1440f85d0 lua_wrap_DeletePoint — CONFIRMED: Luau C wrapper (same pattern) | Ghidra 12.3 decompilation, body rebuilt by flow (89 insns); see the doc that cites this file. */

undefined8 FUN_1440f85d0(undefined8 param_1,undefined8 param_2,undefined8 param_3,long param_4)

{
  undefined *puVar1;
  long lVar2;
  long *plVar3;
  undefined8 *puVar4;
  undefined8 uVar5;
  code *pcVar6;
  undefined8 uStack0000000000000018;
  char cStack_38;
  
  uStack0000000000000018 = param_2;
  lVar2 = func_0x000144be8a90(param_1,param_2,0xffffd8ed);
  if ((*(int *)(lVar2 + 0xc) == 8) || (*(int *)(lVar2 + 0xc) == 2)) {
    func_0x000144be8a90();
  }
  puVar1 = *(undefined **)(param_4 + 0x10);
  if (((*(undefined **)(param_4 + 8) <= puVar1) || (puVar1 == &UNK_1458f7328)) ||
     (*(int *)(puVar1 + 0xc) != 0)) {
    lVar2 = FUN_140e7b260();
    if ((lVar2 != 0) && (*(long *)(lVar2 + 8) != 0)) {
      plVar3 = (long *)func_0x000144be8a90();
      if (*(int *)((long)plVar3 + 0xc) == 8) {
        puVar4 = (undefined8 *)(*plVar3 + 0x10);
      }
      else if (*(int *)((long)plVar3 + 0xc) == 2) {
        puVar4 = (undefined8 *)*plVar3;
      }
      else {
        puVar4 = (undefined8 *)0x0;
      }
      pcVar6 = (code *)*puVar4;
      func_0x000144be9390();
      func_0x000140e7a840();
      if (cStack_38 != '\0') {
        (*pcVar6)();
        return 0;
      }
      FUN_1403aec80();
      func_0x0001403954a0();
      FUN_140e7db30();
    }
  }
  FUN_140e7db30();
  pcVar6 = (code *)swi(3);
  uVar5 = (*pcVar6)();
  return uVar5;
}

