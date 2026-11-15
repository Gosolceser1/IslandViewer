/* Anno 117 0x14227fa80 bezier_subdivide — INFERRED: recursive (calls itself), sqrtf; arg2 is a 0x30-byte cubic segment (four vec3), not a point | Ghidra 12.3 decompilation, body rebuilt by flow (511 insns); see the doc that cites this file. */

void FUN_14227fa80(undefined8 param_1,undefined8 param_2,float *param_3,long param_4,long *param_5,
                  undefined4 param_6)

{
  undefined8 *puVar1;
  undefined1 auVar2 [16];
  long lVar3;
  char cVar4;
  long lVar5;
  float fVar6;
  float fVar7;
  float fVar8;
  float fVar9;
  float fVar10;
  float fVar11;
  undefined8 in_XMM6_Qa;
  float fVar12;
  undefined8 in_XMM7_Qa;
  float fVar13;
  undefined1 auVar14 [64];
  undefined1 auVar15 [64];
  float fVar16;
  undefined1 auVar17 [64];
  float fVar18;
  float fVar19;
  float fStack0000000000000010;
  undefined8 uStack0000000000000018;
  undefined8 uStack0000000000000020;
  undefined4 uStack_148;
  undefined4 uStack_144;
  undefined4 uStack_140;
  float fStack_13c;
  undefined4 uStack_138;
  undefined4 uStack_134;
  float fStack_130;
  float fStack_12c;
  float fStack_128;
  float fStack_124;
  undefined8 uStack_120;
  float fStack_118;
  float fStack_114;
  float fStack_110;
  float fStack_10c;
  float fStack_108;
  float fStack_104;
  float fStack_100;
  undefined8 uStack_fc;
  float fStack_f4;
  undefined8 uStack_f0;
  float fStack_e8;
  float fStack_e4;
  float fStack_e0;
  float fStack_dc;
  float fStack_d8;
  float fStack_d4;
  float fStack_d0;
  undefined8 uStack_cc;
  float fStack_c4;
  undefined8 uStack_38;
  undefined8 uStack_28;
  
  fVar12 = *param_3;
  uStack0000000000000018 = param_2;
  uStack0000000000000020 = param_1;
  uStack_138 = param_6;
  uStack_38 = in_XMM7_Qa;
  if (((fVar12 == param_3[9]) && (param_3[1] == param_3[10])) && (param_3[2] == param_3[0xb])) {
    puVar1 = (undefined8 *)param_5[1];
    lVar3 = (long)puVar1 - *param_5 >> 0x3f;
    if (((((long)puVar1 - *param_5) / 0x18 + lVar3 == lVar3) ||
        (*(float *)((long)puVar1 + -0x14) != fVar12)) ||
       ((*(float *)(puVar1 + -2) != param_3[1] || (*(float *)((long)puVar1 + -0xc) != param_3[2]))))
    {
      fStack_13c = param_3[2];
      uStack_144 = (undefined4)*(undefined8 *)param_3;
      uStack_140 = (undefined4)((ulong)*(undefined8 *)param_3 >> 0x20);
      if (puVar1 == (undefined8 *)param_5[2]) {
        FUN_14051a760(param_5,param_2,puVar1,param_5,&uStack_148);
      }
      else {
        *puVar1 = CONCAT44(uStack_144,uStack_148);
        puVar1[1] = CONCAT44(fStack_13c,uStack_140);
        puVar1[2] = CONCAT44(uStack_134,param_6);
        param_5[1] = param_5[1] + 0x18;
      }
    }
  }
  else {
    fVar18 = param_3[1];
    fVar7 = param_3[10] - fVar18;
    fVar19 = param_3[2];
    fVar8 = param_3[0xb] - fVar19;
    fVar13 = param_3[9] - fVar12;
    fVar6 = fVar7 * fVar7 + fVar13 * fVar13 + fVar8 * fVar8;
    uStack_28 = in_XMM6_Qa;
    if (fVar6 < 0.0) {
      fVar6 = (float)FUN_145242948(fVar6);
    }
    else {
      fVar6 = SQRT(fVar6);
    }
    fVar10 = 1.0;
    fVar11 = 0.0;
    if (fVar6 <= 0.0) {
      fStack_12c = 0.0;
      fVar13 = 0.0;
      fVar6 = 0.0;
    }
    else {
      fVar6 = 1.0 / fVar6;
      fStack_12c = fVar6 * fVar8;
      fVar13 = fVar6 * fVar13;
      fVar6 = fVar6 * fVar7;
    }
    fStack_124 = param_3[6];
    fVar8 = fStack_124 - fVar12;
    fStack0000000000000010 = param_3[7] - fVar18;
    fVar9 = param_3[8] - fVar19;
    fVar7 = fStack0000000000000010 * fStack0000000000000010 + fVar8 * fVar8 + fVar9 * fVar9;
    if (fVar7 < 0.0) {
      fVar7 = (float)FUN_145242948(fVar7);
    }
    else {
      fVar7 = SQRT(fVar7);
    }
    if (fVar7 <= fVar11) {
      fStack_130 = 0.0;
      fStack0000000000000010 = 0.0;
      fStack_128 = 0.0;
    }
    else {
      fVar7 = fVar10 / fVar7;
      fStack_130 = fVar7 * fVar8;
      fStack0000000000000010 = fVar7 * fStack0000000000000010;
      fStack_128 = fVar7 * fVar9;
    }
    fVar8 = param_3[3] - fVar12;
    auVar14 = ZEXT464((uint)fVar8);
    fVar9 = param_3[4] - fVar18;
    auVar15 = ZEXT464((uint)fVar9);
    fVar16 = param_3[5] - fVar19;
    auVar17 = ZEXT464((uint)fVar16);
    fVar7 = fVar9 * fVar9 + fVar8 * fVar8 + fVar16 * fVar16;
    if (fVar7 < 0.0) {
      fVar7 = (float)FUN_145242948(fVar7);
      fVar16 = auVar17._0_4_;
      fVar9 = auVar15._0_4_;
      fVar8 = auVar14._0_4_;
    }
    else {
      fVar7 = SQRT(fVar7);
    }
    if (fVar7 <= fVar11) {
      fVar8 = 0.0;
      fVar9 = 0.0;
      fVar7 = 0.0;
    }
    else {
      fVar7 = fVar10 / fVar7;
      fVar8 = fVar7 * fVar8;
      fVar9 = fVar7 * fVar9;
      fVar7 = fVar7 * fVar16;
    }
    cVar4 = '\0';
    if (((*(float *)(param_4 + 0x28) != fVar11) &&
        (ABS(fVar10 - (fVar6 * fStack0000000000000010 + fVar13 * fStack_130 +
                      fStack_12c * fStack_128)) < *(float *)(param_4 + 0x28))) &&
       (ABS(fVar10 - (fVar9 * fVar6 + fVar8 * fVar13 + fVar7 * fStack_12c)) <
        *(float *)(param_4 + 0x28))) {
      cVar4 = '\x01';
    }
    fVar6 = param_3[4];
    fVar13 = param_3[3];
    fVar7 = param_3[5];
    fVar8 = (fVar18 - fVar6) * (fVar18 - fVar6) + (fVar12 - fVar13) * (fVar12 - fVar13) +
            (fVar19 - fVar7) * (fVar19 - fVar7);
    if (fVar8 < 0.0) {
      fVar8 = (float)FUN_145242948(fVar8);
    }
    else {
      fVar8 = SQRT(fVar8);
    }
    fVar11 = *(float *)(param_4 + 0x24);
    if (fVar11 < fVar8) {
      fVar8 = param_3[7];
      fVar10 = param_3[8];
      fVar9 = fVar13 - param_3[6];
      fVar9 = (fVar6 - fVar8) * (fVar6 - fVar8) + fVar9 * fVar9 +
              (fVar7 - fVar10) * (fVar7 - fVar10);
      if (fVar9 < 0.0) {
        fVar9 = (float)FUN_145242948(fVar9);
        fVar16 = fStack_124;
      }
      else {
        fVar9 = SQRT(fVar9);
        fVar16 = param_3[6];
      }
      if (fVar11 < fVar9) {
        fVar9 = param_3[9];
        fVar10 = (fVar8 - param_3[10]) * (fVar8 - param_3[10]) + (fVar16 - fVar9) * (fVar16 - fVar9)
                 + (fVar10 - param_3[0xb]) * (fVar10 - param_3[0xb]);
        if (fVar10 < 0.0) {
          fVar10 = (float)FUN_145242948(fVar10);
          fVar16 = fStack_124;
        }
        else {
          fVar10 = SQRT(fVar10);
        }
        if ((fVar11 < fVar10) && (cVar4 == '\0')) {
          fStack_118 = param_3[2];
          fStack_114 = (fVar12 + fVar13) * 0.5;
          fStack_110 = (fVar18 + fVar6) * 0.5;
          fStack_d8 = (fVar9 + fVar16) * 0.5;
          fStack_10c = (fVar19 + fVar7) * 0.5;
          fStack_d0 = (param_3[8] + param_3[0xb]) * 0.5;
          fStack_d4 = (fVar8 + param_3[10]) * 0.5;
          fVar12 = (param_3[7] + param_3[4]) * 0.5;
          fVar18 = (fVar16 + fVar13) * 0.5;
          fVar19 = (param_3[8] + param_3[5]) * 0.5;
          fStack_108 = (fStack_114 + fVar18) * 0.5;
          fStack_104 = (fStack_110 + fVar12) * 0.5;
          fStack_e4 = (fStack_d8 + fVar18) * 0.5;
          fStack_dc = (fStack_d0 + fVar19) * 0.5;
          fStack_100 = (fStack_10c + fVar19) * 0.5;
          fStack_e0 = (fStack_d4 + fVar12) * 0.5;
          fStack_f4 = (fStack_dc + fStack_100) * 0.5;
          uStack_120 = *(undefined8 *)param_3;
          auVar2 = vunpcklps_avx(ZEXT416((uint)((fStack_e4 + fStack_108) * 0.5)),
                                 ZEXT416((uint)((fStack_e0 + fStack_104) * 0.5)));
          uStack_cc = *(undefined8 *)(param_3 + 9);
          fStack_c4 = param_3[0xb];
          uStack_fc = auVar2._0_8_;
          uStack_f0 = uStack_fc;
          fStack_e8 = fStack_f4;
          FUN_14227fa80();
          FUN_14227fa80();
          return;
        }
      }
    }
    puVar1 = (undefined8 *)param_5[1];
    lVar5 = 0x2aaaaaaaaaaaaaab;
    lVar3 = (long)puVar1 - *param_5 >> 0x3f;
    if ((((((long)puVar1 - *param_5) / 0x18 + lVar3 == lVar3) ||
         (*(float *)((long)puVar1 + -0x14) != fVar12)) || (*(float *)(puVar1 + -2) != fVar18)) ||
       (*(float *)((long)puVar1 + -0xc) != fVar19)) {
      fStack_13c = param_3[2];
      uStack_144 = (undefined4)*(undefined8 *)param_3;
      uStack_140 = (undefined4)((ulong)*(undefined8 *)param_3 >> 0x20);
      if (puVar1 == (undefined8 *)param_5[2]) {
        FUN_14051a760();
      }
      else {
        *puVar1 = CONCAT44(uStack_144,uStack_148);
        puVar1[1] = CONCAT44(fStack_13c,uStack_140);
        puVar1[2] = CONCAT44(uStack_134,param_6);
        param_5[1] = param_5[1] + 0x18;
      }
    }
    puVar1 = (undefined8 *)param_5[1];
    lVar3 = SUB168(SEXT816(lVar5) * SEXT816((long)puVar1 - *param_5),8);
    if (((lVar3 >> 2 == lVar3 >> 0x3f) || (*(float *)((long)puVar1 + -0x14) != param_3[3])) ||
       ((*(float *)(puVar1 + -2) != param_3[4] || (*(float *)((long)puVar1 + -0xc) != param_3[5]))))
    {
      fStack_13c = param_3[5];
      uStack_144 = (undefined4)*(undefined8 *)(param_3 + 3);
      uStack_140 = (undefined4)((ulong)*(undefined8 *)(param_3 + 3) >> 0x20);
      if (puVar1 == (undefined8 *)param_5[2]) {
        uStack_138 = param_6;
        FUN_14051a760();
      }
      else {
        *puVar1 = CONCAT44(uStack_144,uStack_148);
        puVar1[1] = CONCAT44(fStack_13c,uStack_140);
        puVar1[2] = CONCAT44(uStack_134,param_6);
        param_5[1] = param_5[1] + 0x18;
      }
    }
    puVar1 = (undefined8 *)param_5[1];
    lVar3 = SUB168(SEXT816(lVar5) * SEXT816((long)puVar1 - *param_5),8);
    if (((lVar3 >> 2 == lVar3 >> 0x3f) || (*(float *)((long)puVar1 + -0x14) != param_3[6])) ||
       ((*(float *)(puVar1 + -2) != param_3[7] || (*(float *)((long)puVar1 + -0xc) != param_3[8]))))
    {
      fStack_13c = param_3[8];
      uStack_144 = (undefined4)*(undefined8 *)(param_3 + 6);
      uStack_140 = (undefined4)((ulong)*(undefined8 *)(param_3 + 6) >> 0x20);
      if (puVar1 == (undefined8 *)param_5[2]) {
        uStack_138 = param_6;
        FUN_14051a760();
      }
      else {
        *puVar1 = CONCAT44(uStack_144,uStack_148);
        puVar1[1] = CONCAT44(fStack_13c,uStack_140);
        puVar1[2] = CONCAT44(uStack_134,param_6);
        param_5[1] = param_5[1] + 0x18;
      }
    }
    puVar1 = (undefined8 *)param_5[1];
    lVar3 = SUB168(SEXT816(lVar5) * SEXT816((long)puVar1 - *param_5),8);
    if ((((lVar3 >> 2 == lVar3 >> 0x3f) || (*(float *)((long)puVar1 + -0x14) != param_3[9])) ||
        (*(float *)(puVar1 + -2) != param_3[10])) ||
       (*(float *)((long)puVar1 + -0xc) != param_3[0xb])) {
      fStack_13c = param_3[0xb];
      uStack_144 = (undefined4)*(undefined8 *)(param_3 + 9);
      uStack_140 = (undefined4)((ulong)*(undefined8 *)(param_3 + 9) >> 0x20);
      if (puVar1 == (undefined8 *)param_5[2]) {
        uStack_138 = param_6;
        FUN_14051a760();
      }
      else {
        *puVar1 = CONCAT44(uStack_144,uStack_148);
        puVar1[1] = CONCAT44(fStack_13c,uStack_140);
        puVar1[2] = CONCAT44(uStack_134,param_6);
        param_5[1] = param_5[1] + 0x18;
      }
    }
  }
  return;
}

