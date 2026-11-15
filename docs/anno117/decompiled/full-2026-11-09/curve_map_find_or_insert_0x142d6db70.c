/* Anno 117 0x142d6db70 curve_map_find_or_insert — OBSERVED: unordered_map keyed by a 4-byte id (FNV-1a-64), node holds a curve | Ghidra 12.3 decompilation, body rebuilt by flow (188 insns); see the doc that cites this file. */

undefined8 *
FUN_142d6db70(undefined8 param_1,undefined8 param_2,undefined8 *param_3,float *param_4,byte *param_5
             )

{
  float *pfVar1;
  int iVar2;
  undefined8 *puVar3;
  long lVar4;
  undefined8 *puVar5;
  code *pcVar6;
  undefined8 *puVar7;
  ulong uVar8;
  undefined8 *puVar9;
  undefined1 auVar10 [16];
  float fVar11;
  undefined1 auVar12 [12];
  undefined8 uStack0000000000000020;
  
  uVar8 = (((((ulong)*param_5 ^ 0xcbf29ce484222325) * 0x100000001b3 ^ (ulong)param_5[1]) *
            0x100000001b3 ^ (ulong)param_5[2]) * 0x100000001b3 ^ (ulong)param_5[3]) * 0x100000001b3;
  puVar7 = *(undefined8 **)(*(long *)(param_4 + 6) + 8 + (uVar8 & *(ulong *)(param_4 + 0xc)) * 0x10)
  ;
  pfVar1 = param_4 + 2;
  puVar9 = *(undefined8 **)pfVar1;
  if (puVar7 != puVar9) {
    iVar2 = *(int *)(puVar7 + 2);
    puVar9 = puVar7;
    while( true ) {
      if (*(int *)param_5 == iVar2) {
        *param_3 = puVar9;
        *(undefined1 *)(param_3 + 1) = 0;
        return param_3;
      }
      if (puVar9 == *(undefined8 **)
                     (*(long *)(param_4 + 6) + (uVar8 & *(ulong *)(param_4 + 0xc)) * 0x10)) break;
      puVar9 = (undefined8 *)puVar9[1];
      iVar2 = *(int *)(puVar9 + 2);
    }
  }
  uStack0000000000000020 = param_2;
  if (*(long *)(param_4 + 4) == 0x1e1e1e1e1e1e1e1) {
    FUN_144f7adf4();
    pcVar6 = (code *)swi(3);
    puVar7 = (undefined8 *)(*pcVar6)();
    return puVar7;
  }
  puVar7 = (undefined8 *)FUN_144f79c90();
  *(undefined4 *)(puVar7 + 2) = *(undefined4 *)param_5;
  puVar7[3] = &UNK_1455c2520;
  puVar7[4] = 0;
  puVar7[5] = 0;
  puVar7[6] = 0;
  puVar7[10] = 0;
  puVar7[0xb] = 0;
  puVar7[0xc] = 0;
  FUN_14227e2a0();
  auVar12 = SUB1612(ZEXT816(0),4);
  if ((long)(*(long *)(param_4 + 4) + 1U) < 0) {
    auVar12 = (undefined1  [12])0x0;
  }
  fVar11 = (float)(*(long *)(param_4 + 4) + 1U);
  if (*param_4 < fVar11 / (float)*(ulong *)(param_4 + 0xe)) {
    auVar10._0_4_ = fVar11 / *param_4;
    auVar10._4_12_ = auVar12;
    vroundss_avx(ZEXT816(0),auVar10,2);
    FUN_1403f98d0();
    puVar3 = *(undefined8 **)
              (*(long *)(param_4 + 6) + 8 + (*(ulong *)(param_4 + 0xc) & uVar8) * 0x10);
    puVar9 = *(undefined8 **)pfVar1;
    if (puVar3 != puVar9) {
      iVar2 = *(int *)(puVar3 + 2);
      puVar9 = puVar3;
      while (*(int *)(puVar7 + 2) != iVar2) {
        if (puVar9 == *(undefined8 **)
                       (*(long *)(param_4 + 6) + (*(ulong *)(param_4 + 0xc) & uVar8) * 0x10))
        goto LAB_142d6ddc1;
        puVar9 = (undefined8 *)puVar9[1];
        iVar2 = *(int *)(puVar9 + 2);
      }
      puVar9 = (undefined8 *)*puVar9;
    }
  }
LAB_142d6ddc1:
  puVar3 = (undefined8 *)puVar9[1];
  *(long *)(param_4 + 4) = *(long *)(param_4 + 4) + 1;
  *puVar7 = puVar9;
  puVar7[1] = puVar3;
  *puVar3 = puVar7;
  puVar9[1] = puVar7;
  uVar8 = *(ulong *)(param_4 + 0xc) & uVar8;
  lVar4 = *(long *)(param_4 + 6);
  puVar5 = *(undefined8 **)(lVar4 + uVar8 * 0x10);
  if (puVar5 == *(undefined8 **)pfVar1) {
    *(undefined8 **)(lVar4 + uVar8 * 0x10) = puVar7;
  }
  else {
    if (puVar5 == puVar9) {
      *(undefined8 **)(lVar4 + uVar8 * 0x10) = puVar7;
      goto LAB_142d6de11;
    }
    if (*(undefined8 **)(lVar4 + 8 + uVar8 * 0x10) != puVar3) goto LAB_142d6de11;
  }
  *(undefined8 **)(lVar4 + 8 + uVar8 * 0x10) = puVar7;
LAB_142d6de11:
  *param_3 = puVar7;
  *(undefined1 *)(param_3 + 1) = 1;
  return param_3;
}

