/* Anno 117 0x1440f8720 lua_wrap_CalculateApproximation — CONFIRMED: Luau C wrapper (same pattern) | Ghidra 12.3 decompilation, body rebuilt by flow (37 insns); see the doc that cites this file. */

undefined8
FUN_1440f8720(undefined8 param_1,undefined8 param_2,undefined8 param_3,undefined8 param_4)

{
  long *plVar1;
  code *pcVar2;
  
  func_0x000144be8a90(param_1,param_2,0xffffd8ed);
  plVar1 = (long *)func_0x000144be8a90();
  if (*(int *)((long)plVar1 + 0xc) == 8) {
    pcVar2 = (code *)(*plVar1 + 0x10);
  }
  else if (*(int *)((long)plVar1 + 0xc) == 2) {
    pcVar2 = (code *)*plVar1;
  }
  else {
    pcVar2 = (code *)0x0;
  }
  func_0x000144be9390(pcVar2,param_2,2,param_4);
  FUN_1440fca50();
  (*pcVar2)();
  return 0;
}

