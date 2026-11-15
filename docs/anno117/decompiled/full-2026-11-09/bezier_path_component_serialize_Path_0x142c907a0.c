/* Anno 117 0x142c907a0 bezier_path_component_serialize_Path — CONFIRMED: vtable 0x1457275e8 slot 21; serializes the "Path" group (curve at +0x10), then bounds 0x14227e570 + tessellate 0x14227ebb0 | Ghidra 12.3 decompilation, body rebuilt by flow (374 insns); see the doc that cites this file. */

void FUN_142c907a0(undefined8 param_1,undefined8 param_2,long param_3,long param_4,long param_5)

{
  uint uVar1;
  float *pfVar2;
  code *pcVar3;
  float fVar4;
  float fVar5;
  float fVar6;
  float fVar7;
  float fVar8;
  float fVar9;
  float fVar10;
  undefined1 auVar11 [16];
  long lVar12;
  long lVar13;
  long lVar14;
  long *plVar15;
  long lVar16;
  int iVar17;
  float fVar18;
  float fVar19;
  float fVar20;
  float fVar21;
  float fVar22;
  float fVar23;
  float fVar24;
  float fVar25;
  float fVar26;
  undefined8 in_XMM6_Qa;
  undefined1 auVar27 [64];
  undefined8 in_XMM7_Qa;
  float fVar28;
  float fVar29;
  uint uVar30;
  long lStack0000000000000010;
  undefined8 uStack_198;
  float fStack_190;
  long lStack_160;
  long lStack_150;
  ulong uStack_148;
  undefined8 uStack_138;
  undefined *puStack_130;
  undefined8 uStack_128;
  long lStack_118;
  undefined8 uStack_110;
  float fStack_108;
  char cStack_e4;
  undefined8 uStack_58;
  undefined8 uStack_48;
  
  uStack_198 = CONCAT44(uStack_198._4_4_,0xeb66e456);
  uStack_138 = uStack_198;
  puStack_130 = &UNK_1454dcae8;
  uStack_128 = 4;
  lStack_118 = param_4 + 0x10;
  lVar16 = param_4;
  lStack0000000000000010 = param_3;
  uStack_58 = in_XMM7_Qa;
  uStack_48 = in_XMM6_Qa;
  FUN_142c96f40(param_4,param_2,&uStack_138,param_3,lStack_118);
  if (*(char *)(param_3 + 0x40) == '\0') {
    return;
  }
  if (*(long *)(param_5 + 0x18) == 0) goto LAB_142c90d17;
  fVar29 = *(float *)(*(long *)(param_5 + 0x18) + 0x20) * 0.5;
  auVar27 = ZEXT464((uint)fVar29);
  fVar18 = (float)FUN_14076ff10(fVar29);
  fVar19 = (float)FUN_14076fcb0(auVar27._0_8_);
  fVar28 = 0.0;
  fVar20 = (float)FUN_14076ff10(0);
  fVar21 = (float)FUN_14076fcb0(0);
  fVar22 = (float)FUN_14076ff10(0);
  fVar23 = (float)FUN_14076fcb0(0);
  fVar29 = fVar21 * fVar18 * fVar22 - fVar23 * fVar20 * fVar19;
  uVar30 = 0x80000000;
  fVar5 = -fVar18 * fVar21 * fVar23 - fVar22 * fVar20 * fVar19;
  fVar6 = -fVar19 * fVar21 * fVar22 - fVar23 * fVar20 * fVar18;
  fVar18 = fVar21 * fVar19 * fVar23 - fVar22 * fVar20 * fVar18;
  lVar12 = *(long *)(lVar16 + 0x20) - *(long *)(lVar16 + 0x18);
  lVar12 = SUB168(SEXT816(-0x7777777777777777) * SEXT816(lVar12),8) + lVar12;
  if ((int)(lVar12 >> 5) - (int)(lVar12 >> 0x3f) < 1) goto LAB_142c90d17;
  pfVar2 = *(float **)(param_4 + 0x18);
  uStack_138 = *(undefined8 *)pfVar2;
  puStack_130 = (undefined *)CONCAT44(puStack_130._4_4_,pfVar2[2]);
  plVar15 = *(long **)(lVar16 + 8);
  fVar19 = fVar6;
  fVar20 = fVar29;
  fVar21 = fVar5;
  if ((plVar15[4] == 0) || (lVar12 = (**(code **)(*plVar15 + 0x10))(), lVar12 == 0)) {
    uStack_198 = *(undefined8 *)((long)plVar15 + 0x9c);
    fStack_190 = *(float *)((long)plVar15 + 0xa4);
  }
  else {
    FUN_143756400();
    fStack_190 = 3292.6816;
  }
  *(undefined8 *)pfVar2 = uStack_198;
  pfVar2[2] = fStack_190;
  if ((*(long *)(*(long *)(lVar16 + 8) + 0x20) != 0) &&
     (lVar12 = func_0x0001429f9fb0(), lVar12 != 0)) {
    func_0x000142c983d0();
    if ((lStack_150 == 0) || (FUN_14337f170(), cStack_e4 == '\0')) {
      if (0xf < uStack_148) {
        if (0xfff < uStack_148 + 1) {
          lVar12 = *(long *)(lStack_160 + -8);
          goto joined_r0x000142c90e27;
        }
        goto LAB_142c90a48;
      }
    }
    else {
      *(undefined8 *)pfVar2 = uStack_110;
      pfVar2[2] = fStack_108;
      if (0xf < uStack_148) {
        if (0xfff < uStack_148 + 1) {
          lVar12 = *(long *)(lStack_160 + -8);
joined_r0x000142c90e27:
          if (0x1f < (lStack_160 - lVar12) - 8U) {
            FUN_144f98594();
            pcVar3 = (code *)swi(3);
            (*pcVar3)();
            return;
          }
        }
LAB_142c90a48:
        func_0x000144f79a40();
      }
    }
  }
  uVar1 = *(uint *)(*(long *)(param_5 + 0x18) + 0x20);
  auVar27 = ZEXT464(uVar1);
  fVar23 = (float)FUN_14076ff10(uVar1);
  fVar24 = (float)FUN_14076fcb0(auVar27._0_8_);
  fVar22 = pfVar2[9];
  pfVar2[9] = fVar24 * fVar22 - fVar23 * pfVar2[10];
  pfVar2[10] = fVar24 * pfVar2[10] + fVar23 * fVar22;
  lVar12 = *(long *)(lVar16 + 0x18);
  lVar13 = *(long *)(lVar16 + 0x20) - lVar12;
  lVar13 = SUB168(SEXT816(-0x7777777777777777) * SEXT816(lVar13),8) + lVar13;
  if (1 < (int)(lVar13 >> 5) - (int)(lVar13 >> 0x3f)) {
    fVar20 = (float)((uint)fVar20 ^ uVar30);
    fVar21 = (float)((uint)fVar21 ^ uVar30);
    fVar19 = (float)((uint)fVar19 ^ uVar30);
    fVar22 = fVar21 * fVar21 + fVar20 * fVar20 + fVar19 * fVar19 + fVar18 * fVar18;
    fVar20 = fVar20 / fVar22;
    fVar21 = fVar21 / fVar22;
    fVar19 = fVar19 / fVar22;
    fVar22 = fVar18 / fVar22;
    fVar23 = fVar20 * fVar28;
    fVar24 = fVar21 * fVar28;
    fVar4 = fVar19 * fVar28;
    lVar13 = 0x3c;
    iVar17 = 1;
    do {
      fVar7 = *(float *)(lVar13 + lVar12) - (float)uStack_138;
      fVar8 = *(float *)(lVar13 + 4 + lVar12) - uStack_138._4_4_;
      fVar9 = *(float *)(lVar13 + 8 + lVar12) - puStack_130._0_4_;
      fVar10 = (fVar7 * fVar22 + fVar23 + fVar8 * fVar19) - fVar9 * fVar21;
      fVar25 = (fVar24 - fVar7 * fVar19) + fVar8 * fVar22 + fVar9 * fVar20;
      fVar26 = ((fVar7 * fVar21 + fVar4) - fVar8 * fVar20) + fVar9 * fVar22;
      fVar8 = ((fVar22 * fVar28 - fVar7 * fVar20) - fVar8 * fVar21) - fVar9 * fVar19;
      fVar7 = pfVar2[2];
      auVar11 = vunpcklps_avx(ZEXT416((uint)(((fVar8 * fVar29 + fVar10 * fVar18 + fVar26 * fVar5) -
                                             fVar25 * fVar6) + *pfVar2)),
                              ZEXT416((uint)((fVar25 * fVar18 - fVar26 * fVar29) + fVar8 * fVar5 +
                                             fVar10 * fVar6 + pfVar2[1])));
      *(long *)(lVar13 + lVar12) = auVar11._0_8_;
      *(float *)(lVar13 + 8 + lVar12) =
           ((fVar26 * fVar18 + fVar25 * fVar29) - fVar10 * fVar5) + fVar8 * fVar6 + fVar7;
      uVar30 = *(uint *)(*(long *)(param_5 + 0x18) + 0x20);
      auVar27 = ZEXT464(uVar30);
      fVar25 = (float)FUN_14076ff10(uVar30);
      fVar26 = (float)FUN_14076fcb0(auVar27._0_8_);
      fVar7 = *(float *)(lVar13 + 0x24 + lVar12);
      *(float *)(lVar13 + 0x24 + lVar12) =
           fVar26 * fVar7 - fVar25 * *(float *)(lVar13 + 0x28 + lVar12);
      *(float *)(lVar13 + 0x28 + lVar12) =
           fVar26 * *(float *)(lVar13 + 0x28 + lVar12) + fVar25 * fVar7;
      iVar17 = iVar17 + 1;
      lVar13 = lVar13 + 0x3c;
      lVar12 = *(long *)(lVar16 + 0x18);
      lVar14 = *(long *)(lVar16 + 0x20) - lVar12;
      lVar14 = SUB168(SEXT816(-0x7777777777777777) * SEXT816(lVar14),8) + lVar14;
    } while (iVar17 < (int)(lVar14 >> 5) - (int)(lVar14 >> 0x3f));
    param_3 = lStack0000000000000010;
  }
LAB_142c90d17:
  if (*(char *)(param_3 + 0x40) != '\0') {
    func_0x00014227e570();
    FUN_14227ebb0();
  }
  return;
}

