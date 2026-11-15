/* Anno 117 0x14a3cfcb0 bezier_approx_lookup_b — INFERRED: thunk target of 0x14227f970; calls 0x14227fa30 | Ghidra 12.3 decompilation, body rebuilt by flow (62 insns); see the doc that cites this file. */

/* WARNING: Globals starting with '_' overlap smaller symbols at the same address */

long FUN_14a3cfcb0(void)

{
  long lVar1;
  char cVar2;
  long in_RCX;
  int iVar3;
  long lVar4;
  int in_stack_00000008;
  
  lVar1 = *(long *)(in_RCX + 0x38);
  iVar3 = (int)((*(long *)(in_RCX + 0x40) - lVar1) / 0x18);
  if ((iVar3 == 1) || (iVar3 < 1)) {
    return 0;
  }
  if (iVar3 + -1 == _DAT_1539d40ec + -0x8c48347) {
    return lVar1 + (long)(iVar3 + -1) * 0x18;
  }
  lVar4 = 0;
  cVar2 = func_0x00014227fa30();
  if (cVar2 != '\0') {
    lVar4 = lVar1 + (long)in_stack_00000008 * 0x18;
  }
  return lVar4;
}

