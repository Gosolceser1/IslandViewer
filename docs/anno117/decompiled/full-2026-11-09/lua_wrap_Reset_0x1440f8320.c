/* Anno 117 0x1440f8320 lua_wrap_Reset — CONFIRMED: Luau C wrapper: member pointer from upvalue 0xffffd8ed, self check, call | Ghidra 12.3 decompilation, body rebuilt by flow (69 insns); see the doc that cites this file. */

/* WARNING: Globals starting with '_' overlap smaller symbols at the same address */

undefined8 FUN_1440f8320(undefined8 param_1,undefined8 param_2,undefined8 param_3,long param_4)

{
  undefined *puVar1;
  code *pcVar2;
  long lVar3;
  long *plVar4;
  undefined8 uVar5;
  
  lVar3 = func_0x000144be8a90(param_1,param_2,0xffffd8ed);
  if ((*(int *)(lVar3 + 0xc) == 8) || (*(int *)(lVar3 + 0xc) == 2)) {
    func_0x000144be8a90(param_1,param_2,0xffffd8ed,param_4);
  }
  puVar1 = *(undefined **)(param_4 + 0x10);
  if (((*(undefined **)(param_4 + 8) <= puVar1) || (puVar1 == &UNK_1458f7328)) ||
     (*(int *)(puVar1 + 0xc) != 0)) {
    lVar3 = FUN_140e7b260(param_1,param_2,1,param_4,0xaa1b57fc,0xaa1b57ff);
    if ((lVar3 != 0) && (*(long *)(lVar3 + 8) != 0)) {
      plVar4 = (long *)func_0x000144be8a90(param_1,param_2,0xffffd8ed,param_4);
      if (*(int *)((long)plVar4 + 0xc) == 8) {
        (**(code **)(*plVar4 + 0x10))();
        return 0;
      }
      if (*(int *)((long)plVar4 + 0xc) == 2) {
        (**(code **)*plVar4)();
        return 0;
      }
      (*_DAT_00000000)();
      return 0;
    }
  }
  FUN_140e7db30(param_1,param_2,&UNK_1457c4ee0,param_4);
  pcVar2 = (code *)swi(3);
  uVar5 = (*pcVar2)();
  return uVar5;
}

