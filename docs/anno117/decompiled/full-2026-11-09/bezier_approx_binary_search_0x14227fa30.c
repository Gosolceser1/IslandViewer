/* Anno 117 0x14227fa30 bezier_approx_binary_search — CONFIRMED: halving search over the 24-byte entries at +0x38 | Ghidra 12.3 decompilation, body rebuilt by flow (25 insns); see the doc that cites this file. */

undefined8 FUN_14227fa30(undefined8 param_1,float param_2)

{
  int iVar1;
  long in_RCX;
  int in_R8D;
  int in_R9D;
  int *in_stack_00000028;
  int *in_stack_00000030;
  
  if (in_R9D != in_R8D + 1) {
    do {
      iVar1 = (in_R8D + in_R9D) / 2;
      if (param_2 <= *(float *)(*(long *)(in_RCX + 0x38) + (long)iVar1 * 0x18)) {
        in_R9D = iVar1;
        iVar1 = in_R8D;
      }
      in_R8D = iVar1;
    } while (in_R9D != in_R8D + 1);
  }
  *in_stack_00000028 = in_R8D;
  *in_stack_00000030 = in_R9D;
  return 1;
}

