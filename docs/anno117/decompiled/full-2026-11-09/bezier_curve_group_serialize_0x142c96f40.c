/* Anno 117 0x142c96f40 bezier_curve_group_serialize — CONFIRMED: branches on archive+0x40: ==0 writes the tag, else finds it; both arms call 0x142ca4ab0 | Ghidra 12.3 decompilation, body rebuilt by flow (67 insns); see the doc that cites this file. */

void FUN_142c96f40(undefined8 param_1,undefined8 param_2,undefined8 *param_3,long param_4,
                  undefined8 param_5)

{
  uint uVar1;
  char cVar2;
  int iVar3;
  long *plVar4;
  undefined2 uStack000000000000000c;
  undefined2 uStack000000000000000e;
  undefined8 uStack_28;
  undefined8 uStack_20;
  undefined8 uStack_18;
  undefined8 uStack_8;
  
  uStack_28 = *param_3;
  uStack_20 = param_3[1];
  uStack_18 = param_3[2];
  uStack_8 = param_1;
  if (*(char *)(param_4 + 0x40) == '\0') {
    uStack000000000000000c =
         FUN_14042d0f0(param_5,param_2,&uStack_28,*(undefined8 *)(param_4 + 0x48));
    plVar4 = *(long **)(param_4 + 0x58);
    uVar1 = *(uint *)(param_4 + 0x70);
    uStack000000000000000e = 0;
    if ((ulong)(plVar4[1] - *plVar4) < (ulong)(uVar1 + 8)) {
      FUN_14039b330();
    }
    *(ulong *)((ulong)uVar1 + *plVar4) =
         (ulong)CONCAT22(uStack000000000000000e,uStack000000000000000c) << 0x20;
    *(int *)(param_4 + 0x70) = *(int *)(param_4 + 0x70) + 8;
    *(int *)(param_4 + 0x74) = *(int *)(param_4 + 0x74) + 1;
    *(int *)(param_4 + 0x78) = *(int *)(param_4 + 0x78) + 1;
    FUN_142ca4ab0();
    FUN_1403fbdd0();
  }
  else {
    iVar3 = FUN_14042d550();
    if (iVar3 != -1) {
      cVar2 = FUN_1403fef10();
      if (cVar2 != '\0') {
        FUN_142ca4ab0();
        *(int *)(param_4 + 0x78) = *(int *)(param_4 + 0x78) + -1;
        if (*(long *)(param_4 + 0x88) != *(long *)(param_4 + 0x90)) {
          *(long *)(param_4 + 0x90) = *(long *)(param_4 + 0x90) + -0x10;
          return;
        }
      }
    }
  }
  return;
}

