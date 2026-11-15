/* Anno 117 0x14a3cee00 bezier_approx_lookup_a — INFERRED: thunk target of 0x14227f8c0; calls 0x14227fa30 | Ghidra 12.3 decompilation, body rebuilt by flow (52 insns); see the doc that cites this file. */

long FUN_14a3cee00(void)

{
  long lVar1;
  char cVar2;
  long in_RCX;
  int iVar3;
  int iVar4;
  long lVar5;
  int in_stack_00000008;
  
  lVar1 = *(long *)(in_RCX + 0x38);
  iVar3 = (int)((*(long *)(in_RCX + 0x40) - lVar1) / 0x18);
  if ((iVar3 == 1) || (iVar3 < 1)) {
    return 0;
  }
  lVar5 = 0;
  iVar4 = 0;
  if (iVar3 != 2) {
    cVar2 = func_0x00014227fa30();
    if (cVar2 == '\0') {
      return lVar5;
    }
    iVar4 = in_stack_00000008;
  }
  return lVar1 + (long)iVar4 * 0x18;
}

