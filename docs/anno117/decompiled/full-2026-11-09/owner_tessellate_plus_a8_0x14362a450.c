/* Anno 117 0x14362a450 owner_tessellate_plus_a8 — OBSERVED: tessellates the curve at (*(this+0x88))+0xa8 | Ghidra 12.3 decompilation, body rebuilt by flow (11 insns); see the doc that cites this file. */

undefined1 FUN_14362a450(undefined8 param_1,undefined8 param_2,undefined8 param_3,long param_4)

{
  if (*(long *)(param_4 + 0x88) != 0) {
    FUN_14227ebb0(param_1,param_2,0,*(long *)(param_4 + 0x88) + 0xa8,0);
  }
  return 1;
}

