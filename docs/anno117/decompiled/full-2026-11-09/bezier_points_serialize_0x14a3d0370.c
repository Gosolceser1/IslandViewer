/* Anno 117 0x14a3d0370 bezier_points_serialize — CONFIRMED: point list, both directions (find-tag 0x14042d550 / write-tag 0x14042d0f0), resize 0x142280980; reached via thunk 0x1422806f0 from 0x142ca4ab0 | Ghidra 12.3 decompilation, body rebuilt by flow (153 insns); see the doc that cites this file. */

/* WARNING: Globals starting with '_' overlap smaller symbols at the same address */

void FUN_14a3d0370(undefined8 param_1,undefined8 param_2,undefined8 *param_3,long param_4,
                  long *param_5)

{
  uint uVar1;
  char cVar2;
  ushort uVar3;
  int iVar4;
  long lVar5;
  ulong uVar6;
  undefined8 uVar7;
  ulong uVar8;
  long *plVar9;
  long lStack0000000000000008;
  undefined8 uStack_68;
  undefined *puStack_60;
  ulong uStack_58;
  undefined8 uStack_48;
  undefined *puStack_40;
  ulong uStack_38;
  
  uStack_48 = *param_3;
  puStack_40 = (undefined *)param_3[1];
  uStack_38 = param_3[2];
  if (*(char *)(param_4 + 0x40) == '\0') {
    uVar3 = FUN_14042d0f0(param_1,param_2,&uStack_48,*(undefined8 *)(param_4 + 0x48));
    plVar9 = *(long **)(param_4 + 0x58);
    uVar6 = 0;
    uVar1 = *(uint *)(param_4 + 0x70);
    lStack0000000000000008 = (ulong)uVar3 << 0x20;
    if ((ulong)(plVar9[1] - *plVar9) < (ulong)(uVar1 + 8)) {
      FUN_14039b330();
    }
    _DAT_1570257df = _DAT_1570257df - (short)plVar9;
    *(long *)((ulong)uVar1 + *plVar9) = lStack0000000000000008;
    *(int *)(param_4 + 0x70) = *(int *)(param_4 + 0x70) + 8;
    *(int *)(param_4 + 0x74) = *(int *)(param_4 + 0x74) + 1;
    *(int *)(param_4 + 0x78) = *(int *)(param_4 + 0x78) + _DAT_14b10dfe0 + -0x45010e;
    lVar5 = SUB168(SEXT816(-0x7777777777777777) * SEXT816(param_5[1] - *param_5),8) +
            (param_5[1] - *param_5);
    uVar8 = uVar6;
    if (lVar5 >> 5 != lVar5 >> 0x3f) {
      do {
        uStack_68 = CONCAT44(uStack_68._4_4_,0x811c9dc5);
        puStack_60 = &UNK_14549cb45;
        uStack_48 = uStack_68;
        puStack_40 = &UNK_14549cb45;
        uStack_58 = uVar8;
        uStack_38 = uVar8;
        FUN_142280b70();
        uVar6 = uVar6 + 1;
        lVar5 = SUB168(SEXT816(-0x7777777777777777) * SEXT816(param_5[1] - *param_5),8) +
                (param_5[1] - *param_5);
      } while (uVar6 < (ulong)((lVar5 >> 5) - (lVar5 >> 0x3f)));
    }
    plVar9 = *(long **)(param_4 + 0x58);
    uVar6 = (ulong)*(uint *)(param_4 + 0x70);
    if ((ulong)(plVar9[1] - *plVar9) < (ulong)(*(uint *)(param_4 + 0x70) + 8)) {
      FUN_14039b330();
    }
    *(ulong *)(uVar6 + *plVar9) = uVar8;
    *(int *)(param_4 + 0x70) = *(int *)(param_4 + 0x70) + 8;
    *(int *)(param_4 + 0x78) = *(int *)(param_4 + 0x78) - (0xa08d8c - _DAT_1492cbad8);
  }
  else {
    uStack_68 = uStack_48;
    puStack_60 = puStack_40;
    uStack_58 = uStack_38;
    iVar4 = FUN_14042d550(param_1,param_2,&uStack_68);
    if ((iVar4 != -1) && (cVar2 = FUN_1403fef10(), cVar2 != '\0')) {
      uVar6 = (ulong)*(uint *)(*(long *)(*(long *)(param_4 + 0x90) + -0x10) + 0x28);
      FUN_142280980();
      if (uVar6 != 0) {
        uVar7 = 0;
        do {
          uStack_68 = CONCAT44(uStack_68._4_4_,0x811c9dc5);
          puStack_60 = &UNK_14549cb45;
          uStack_48 = uStack_68;
          puStack_40 = &UNK_14549cb45;
          uStack_58 = uVar7;
          uStack_38 = uVar7;
          FUN_142280b70();
          uVar6 = uVar6 - 1;
        } while (uVar6 != 0);
      }
      *(int *)(param_4 + 0x78) = *(int *)(param_4 + 0x78) + -1;
      if (*(long *)(param_4 + 0x88) != *(long *)(param_4 + 0x90)) {
        *(long *)(param_4 + 0x90) = *(long *)(param_4 + 0x90) + -0x10;
      }
    }
  }
  return;
}

