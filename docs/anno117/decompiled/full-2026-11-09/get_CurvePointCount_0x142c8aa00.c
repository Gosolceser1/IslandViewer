/* Anno 117 0x142c8aa00 get_CurvePointCount — CONFIRMED: (end-begin)/60 via 0x8888888888888889 | Ghidra 12.3 decompilation, body rebuilt by flow (10 insns); see the doc that cites this file. */

long FUN_142c8aa00(void)

{
  long in_RCX;
  long lVar1;
  
  lVar1 = *(long *)(in_RCX + 0x10) - *(long *)(in_RCX + 8);
  lVar1 = SUB168(SEXT816(-0x7777777777777777) * SEXT816(lVar1),8) + lVar1;
  return (lVar1 >> 5) - (lVar1 >> 0x3f);
}

