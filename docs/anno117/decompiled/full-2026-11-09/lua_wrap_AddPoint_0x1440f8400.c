/* Anno 117 0x1440f8400 lua_wrap_AddPoint — CONFIRMED: decodes arguments (0x144102080), calls the bound impl, pushes the index (0x140e7aa90) | Ghidra 12.3 decompilation, body rebuilt by flow (114 insns); see the doc that cites this file. */

undefined8 FUN_1440f8400(undefined8 param_1,undefined8 param_2,undefined8 param_3,long param_4)

{
  undefined *puVar1;
  code *pcVar2;
  long lVar3;
  long *plVar4;
  undefined8 *puVar5;
  undefined8 uVar6;
  undefined8 uStack0000000000000018;
  int iStack_68;
  char cStack_38;
  
  uStack0000000000000018 = param_2;
  lVar3 = func_0x000144be8a90(param_1,param_2,0xffffd8ed);
  if ((*(int *)(lVar3 + 0xc) == 8) || (*(int *)(lVar3 + 0xc) == 2)) {
    func_0x000144be8a90();
  }
  puVar1 = *(undefined **)(param_4 + 0x10);
  if (((*(undefined **)(param_4 + 8) <= puVar1) || (puVar1 == &UNK_1458f7328)) ||
     (*(int *)(puVar1 + 0xc) != 0)) {
    lVar3 = FUN_140e7b260();
    if ((lVar3 != 0) && (*(long *)(lVar3 + 8) != 0)) {
      plVar4 = (long *)func_0x000144be8a90();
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
      FUN_144102080();
      if (cStack_38 == '\0') {
        FUN_1403aec80();
        func_0x0001403954a0();
        FUN_140e7db30();
        pcVar2 = (code *)swi(3);
        uVar6 = (*pcVar2)();
        return uVar6;
      }
      (*pcVar2)();
      puVar5 = (undefined8 *)FUN_140e7aa90();
      iStack_68 = (int)*puVar5;
      if (iStack_68 == 0) {
        return 1;
      }
      FUN_1403aec80();
      func_0x0001403954a0();
      FUN_140e7db30();
    }
  }
  FUN_140e7db30();
  pcVar2 = (code *)swi(3);
  uVar6 = (*pcVar2)();
  return uVar6;
}

