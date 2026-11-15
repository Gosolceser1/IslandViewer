/* Anno 117 0x143c68550 curve_sampler_u0_lerp — CONFIRMED: calls 0x142280350 at 0x143c6892b, lerps u0 (1-t)a+tb at 0x143c68968..0x143c6899d, then direction 0x14227f480, x/z normalise | Ghidra 12.3 decompilation, body rebuilt by flow (736 insns); see the doc that cites this file. */

void FUN_143c68550(undefined8 param_1,undefined8 param_2,long param_3,long param_4)

{
  long ******pppppplVar1;
  uint *puVar2;
  float *pfVar3;
  undefined8 *puVar4;
  code *pcVar5;
  float fVar6;
  undefined8 uVar7;
  char cVar8;
  short sVar9;
  long lVar10;
  long lVar11;
  long lVar12;
  float *pfVar13;
  uint *puVar14;
  uint *puVar15;
  ulong uVar16;
  ushort uVar17;
  ushort uVar18;
  uint uVar19;
  uint uVar20;
  ulong uVar21;
  long in_GS_OFFSET;
  float fVar22;
  float fVar23;
  undefined1 auVar24 [16];
  undefined1 auVar25 [16];
  undefined1 auVar26 [16];
  float fVar27;
  undefined8 in_XMM6_Qa;
  float fVar28;
  undefined8 in_XMM7_Qa;
  undefined1 auVar29 [64];
  undefined1 auVar30 [64];
  undefined1 in_ZMM13 [64];
  undefined1 auVar31 [64];
  float fVar32;
  undefined1 auVar33 [64];
  float fVar34;
  long lStack0000000000000008;
  long lStack0000000000000010;
  uint in_stack_00000018;
  uint *puStack_368;
  float fStack_360;
  float fStack_358;
  long ******pppppplStack_328;
  float fStack_308;
  byte bStack_300;
  float fStack_2b8;
  float fStack_2b4;
  long lStack_290;
  long lStack_288;
  float fStack_230;
  float fStack_228;
  float fStack_220;
  long ******pppppplStack_1e8;
  undefined4 uStack_1e0;
  int iStack_f8;
  undefined1 auStack_c8 [16];
  undefined8 uStack_68;
  undefined8 uStack_58;
  
  auStack_c8 = in_ZMM13._0_16_;
  lStack0000000000000008 = param_4;
  lStack0000000000000010 = param_3;
  uStack_68 = in_XMM7_Qa;
  uStack_58 = in_XMM6_Qa;
  sVar9 = FUN_142eabe60();
  if (sVar9 != 3) {
    lVar12 = **(long **)(in_GS_OFFSET + 0x58);
    if ((*(long *)(lVar12 + 0x1f0) != 0) && (*(long *)(*(long *)(lVar12 + 0x1f0) + 0xf8) != 0)) {
      lVar10 = FUN_142c98000();
      if (lVar10 == 0) {
        func_0x00014038d500();
      }
      else {
        lVar11 = FUN_142c98210();
        if (lVar11 == 0) {
          func_0x00014038d540();
        }
        else {
          if (*(long *)(lVar12 + 0x1f0) == 0) {
            uVar17 = 0;
          }
          else {
            uVar17 = *(ushort *)(*(long *)(lVar12 + 0x1f0) + 8);
          }
          in_stack_00000018 = CONCAT22(in_stack_00000018._2_2_,uVar17);
          pppppplStack_1e8 = (long ******)0x0;
          uStack_1e0 = 0;
          iStack_f8 = 0;
          uVar18 = uVar17;
          FUN_143caebf0();
          if (*(long *)(param_4 + 8) != *(long *)(param_4 + 0x10)) {
            *(long *)(param_4 + 0x10) = *(long *)(param_4 + 8);
          }
          if ((ulong)((*(long *)(param_4 + 0x18) - *(long *)(param_4 + 8)) / 0x14) <
              (ulong)(long)(iStack_f8 * 3)) {
            if (0xccccccccccccccc < (ulong)(long)(iStack_f8 * 3)) {
              FUN_14038eb10();
              pcVar5 = (code *)swi(3);
              (*pcVar5)();
              return;
            }
            FUN_1403967e0();
            FUN_145243590();
            FUN_142344990();
          }
          pppppplStack_328 = (long ******)&pppppplStack_1e8;
          if (0x1e < iStack_f8) {
            pppppplStack_328 = pppppplStack_1e8;
          }
          pppppplVar1 = pppppplStack_328 + iStack_f8;
          if (pppppplStack_328 != pppppplVar1) {
            uVar20 = 0x80000000;
            auVar31 = ZEXT864(0);
            fVar27 = 1.0;
            do {
              lVar12 = (*(code *)(*(*pppppplStack_328)[1])[2])();
              if (lVar12 == 0) {
                fStack_358 = 0.0;
                puStack_368._0_4_ = -NAN;
                fStack_360 = 0.0;
                auVar31 = ZEXT1664(auVar31._0_16_);
                func_0x00014038d500();
              }
              else {
                FUN_143c691d0();
                lVar12 = SUB168(SEXT816(-0x7777777777777777) * SEXT816(lStack_288 - lStack_290),8) +
                         (lStack_288 - lStack_290);
                if (1 < (int)(lVar12 >> 5) - (int)(lVar12 >> 0x3f)) {
                  auVar24 = vroundss_avx(ZEXT416(0),ZEXT416((uint)(fStack_230 / 15.0)),1);
                  for (fVar32 = (fStack_230 / 15.0 - auVar24._0_4_) * 15.0; fVar32 < 24.0;
                      fVar32 = fVar32 + 15.0) {
                  }
                  auVar25 = ZEXT416((uint)((fVar32 * 0.5) / fStack_230));
                  auVar24 = vcmpss_avx(SUB6416(ZEXT464(0x3f000000),0),auVar25,2);
                  auVar24 = vblendvps_avx(auVar25,SUB6416(ZEXT464(0x3effffde),0),auVar24);
                  auVar25 = vmaxss_avx(auVar31._0_16_,ZEXT416((uint)(auVar24._0_4_ - 1e-06)));
                  auVar33 = ZEXT1664(auVar25);
                  fVar32 = auVar25._0_4_;
                  fVar6 = fVar27 - auVar24._0_4_;
                  while (fVar32 < fVar6) {
                    cVar8 = FUN_142280350(fVar6,auVar33._0_8_);
                    auVar25 = auVar31._0_16_;
                    auVar24 = auVar33._0_16_;
                    if (cVar8 == '\0') {
LAB_143c68934:
                      fStack_358 = 0.0;
                      puStack_368._0_4_ = -NAN;
                      fStack_360 = 0.0;
                      auVar33 = ZEXT1664(auVar24);
                      auVar31 = ZEXT1664(auVar25);
                      func_0x00014038d500();
                      fVar32 = auVar33._0_4_;
                    }
                    else {
                      auVar29 = ZEXT464((uint)((fVar27 - fStack_308) * fStack_360 +
                                              fStack_308 * fStack_220));
                      auVar30 = ZEXT464((uint)((fVar27 - fStack_308) * puStack_368._0_4_ +
                                              fStack_308 * fStack_228));
                      pfVar13 = (float *)FUN_14227f480();
                      auVar24 = auVar33._0_16_;
                      auVar25 = auVar31._0_16_;
                      fVar23 = pfVar13[2];
                      fVar28 = *pfVar13;
                      fVar22 = fVar23 * fVar23 + fVar28 * fVar28;
                      if (fVar22 < 0.0) {
                        fVar22 = (float)FUN_145242948();
                        auVar24 = auVar33._0_16_;
                        auVar25 = auVar31._0_16_;
                      }
                      else {
                        fVar22 = SQRT(fVar22);
                      }
                      fVar34 = auVar25._0_4_;
                      if (fVar22 <= fVar34) {
                        auVar31 = ZEXT1664(auVar25);
                        auVar26 = auVar25;
                      }
                      else {
                        auVar31 = ZEXT464((uint)((fVar27 / fVar22) * fVar23));
                        auVar26 = ZEXT416((uint)(fVar28 * (fVar27 / fVar22)));
                      }
                      fVar23 = (float)((uint)auVar26._0_4_ ^ uVar20);
                      if ((auVar26._0_4_ == fVar34) || (auVar31._0_4_ == fVar34))
                      goto LAB_143c68934;
                      uVar19 = 0;
                      auVar33 = ZEXT464(0x3f800000);
                      do {
                        auVar24 = vpcmpeqd_avx(ZEXT416(uVar19),SUB6416(ZEXT464(1),0));
                        auVar24 = vblendvps_avx(auVar33._0_16_,SUB6416(ZEXT464(0xbf800000),0),
                                                auVar24);
                        fVar27 = auVar24._0_4_ * fVar23;
                        fVar28 = auVar31._0_4_ * auVar24._0_4_;
                        lVar12 = *(long *)(lVar11 + 0x238);
                        uVar16 = (ulong)*(int *)(*(long *)(lVar12 + 0x90) + 0x14);
                        if (uVar16 < (ulong)((*(long *)(lVar12 + 0xa0) - *(long *)(lVar12 + 0x98)) /
                                            0x18)) {
                          lVar12 = *(long *)(*(long *)(lVar12 + 0x98) + uVar16 * 0x18);
                        }
                        else {
                          lVar12 = 0;
                        }
                        if (lVar12 == 0) {
LAB_143c68b39:
                          lVar12 = *(long *)(lVar11 + 0x238);
                          uVar16 = (ulong)*(int *)(*(long *)(lVar12 + 0x90) + 0x14);
                          if (uVar16 < (ulong)((*(long *)(lVar12 + 0xa0) - *(long *)(lVar12 + 0x98))
                                              / 0x18)) {
                            lVar12 = *(long *)(*(long *)(lVar12 + 0x98) + uVar16 * 0x18);
                          }
                          else {
                            lVar12 = 0;
                          }
                          if (lVar12 == 0) {
                            fStack_358 = 0.0;
                            puStack_368._0_4_ = -NAN;
                            fStack_360 = 0.0;
                            auVar29 = ZEXT1664(auVar29._0_16_);
                            auVar30 = ZEXT1664(auVar30._0_16_);
                            auVar31 = ZEXT1664(auVar31._0_16_);
                            auVar33 = ZEXT1664(auVar33._0_16_);
                            func_0x00014038d500();
                          }
                          else {
                            cVar8 = func_0x0001404dab00();
                            if (cVar8 != '\0') {
                              fStack_360 = (float)((uint)fVar28 ^ uVar20);
                              puStack_368._0_4_ = fStack_2b8;
                              fStack_358 = (float)((uint)fStack_358 & 0xffffff00);
                              pfVar13 = *(float **)(param_4 + 0x10);
                              if (pfVar13 == *(float **)(param_4 + 0x18)) {
                                FUN_142345950();
                              }
                              else {
                                *pfVar13 = fStack_2b8;
                                pfVar13[1] = fStack_2b4;
                                pfVar13[2] = fStack_360;
                                pfVar13[3] = (float)((uint)fVar27 ^ uVar20);
                                pfVar13[4] = fStack_358;
                                *(long *)(param_4 + 0x10) = *(long *)(param_4 + 0x10) + 0x14;
                              }
                            }
                          }
                        }
                        else {
                          auVar24._0_4_ = auVar29._0_4_ / *(float *)(lVar12 + 0xc);
                          auVar24._4_12_ = auVar29._4_12_;
                          vroundss_avx(ZEXT816(0),auVar24,1);
                          auVar25._0_4_ = auVar30._0_4_ / *(float *)(lVar12 + 0xc);
                          auVar25._4_12_ = auVar30._4_12_;
                          vroundss_avx(ZEXT816(0),auVar25,1);
                          (**(code **)(**(long **)(lVar12 + 0x18) + 0x10))();
                          if ((bStack_300 & 3) == 1) goto LAB_143c68b39;
                        }
                        uVar19 = uVar19 + 1;
                      } while ((int)uVar19 < 2);
                      auVar31 = ZEXT864(0);
                      fVar27 = 1.0;
                    }
                    fVar32 = fVar32 + 15.0 / fStack_230;
                    auVar33 = ZEXT464((uint)fVar32);
                  }
                }
                FUN_14038e9e0();
                FUN_142280ae0();
              }
              pppppplStack_328 = pppppplStack_328 + 1;
            } while (pppppplStack_328 != pppppplVar1);
            uVar18 = uVar17;
          }
          uVar21 = (ulong)(uVar18 >> 6) & 0x7f;
          uVar16 = (uVar21 ^ 0xcbf29ce484222325) * 0x366000002e329 &
                   *(ulong *)(lStack0000000000000010 + 0x30);
          lVar12 = *(long *)(*(long *)(lStack0000000000000010 + 0x18) + 8 + uVar16 * 0x10);
          if (lVar12 == *(long *)(lStack0000000000000010 + 8)) {
LAB_143c68d84:
            lVar12 = 0;
          }
          else {
            sVar9 = *(short *)(lVar12 + 0x10);
            while ((int)uVar21 != (int)sVar9) {
              if (lVar12 == *(long *)(*(long *)(lStack0000000000000010 + 0x18) + uVar16 * 0x10))
              goto LAB_143c68d84;
              lVar12 = *(long *)(lVar12 + 8);
              sVar9 = *(short *)(lVar12 + 0x10);
            }
          }
          if ((lVar12 == 0) || (lVar12 == *(long *)(lStack0000000000000010 + 8))) {
            puStack_368 = (uint *)0x0;
          }
          else {
            puVar15 = (uint *)(lVar12 + 0x18);
            if (0x3c < *(int *)(lVar12 + 0x108)) {
              puVar15 = *(uint **)puVar15;
            }
            puVar2 = puVar15 + *(int *)(lVar12 + 0x108);
            puStack_368 = (uint *)0x0;
            for (; puVar15 != puVar2; puVar15 = puVar15 + 1) {
              uVar20 = *puVar15;
              if ((ulong)((*(long *)(lVar10 + 0x288) - *(long *)(lVar10 + 0x280)) / 0x90) <=
                  (ulong)uVar20) goto LAB_143c6913f;
              FUN_1404d03c0();
              if (((byte)uVar17 & 3) != 1) {
                uVar19 = in_stack_00000018 >> 2 & 0xffffff;
                uVar16 = -(long)puStack_368 >> 3;
                puVar14 = puStack_368;
                while (uVar21 = uVar16, 0 < (long)uVar21) {
                  uVar16 = uVar21 >> 1;
                  if (puVar14[uVar16 * 2] < uVar19) {
                    puVar14 = puVar14 + uVar16 * 2 + 2;
                    uVar16 = uVar21 + (-1 - uVar16);
                  }
                }
                if ((puVar14 == (uint *)0x0) || (uVar19 < *puVar14)) {
                  if (((puVar14 != (uint *)0x0) && (*puVar14 <= uVar19)) ||
                     ((puVar14 != puStack_368 && (uVar19 <= puVar14[-2])))) {
                    uVar16 = -(long)puStack_368 >> 3;
                    puVar14 = puStack_368;
                    while (uVar21 = uVar16, 0 < (long)uVar21) {
                      uVar16 = uVar21 >> 1;
                      if (puVar14[uVar16 * 2] < uVar19) {
                        puVar14 = puVar14 + uVar16 * 2 + 2;
                        uVar16 = uVar21 + (-1 - uVar16);
                      }
                    }
                    if ((puVar14 != (uint *)0x0) && (*puVar14 <= uVar19)) goto LAB_143c68f7b;
                  }
                  puVar14 = (uint *)FUN_140bd0750();
                  puStack_368 = (uint *)0x0;
                }
LAB_143c68f7b:
                puVar14[1] = uVar20;
              }
            }
            pfVar13 = *(float **)(lStack0000000000000008 + 8);
            pfVar3 = *(float **)(lStack0000000000000008 + 0x10);
            if (pfVar13 != pfVar3) {
              lVar12 = -(long)puStack_368;
              do {
                lVar10 = *(long *)(lVar11 + 0x238);
                uVar16 = (ulong)*(int *)(*(long *)(lVar10 + 0x90) + 0x14);
                if (uVar16 < (ulong)((*(long *)(lVar10 + 0xa0) - *(long *)(lVar10 + 0x98)) / 0x18))
                {
                  lVar10 = *(long *)(*(long *)(lVar10 + 0x98) + uVar16 * 0x18);
                }
                else {
                  lVar10 = 0;
                }
                if (lVar10 == 0) {
                  uVar20 = 0x3fffffd;
                }
                else {
                  vroundss_avx(ZEXT816(0),ZEXT416((uint)(pfVar13[1] / *(float *)(lVar10 + 0xc))),1);
                  vroundss_avx(ZEXT816(0),ZEXT416((uint)(*pfVar13 / *(float *)(lVar10 + 0xc))),1);
                  (**(code **)(**(long **)(lVar10 + 0x18) + 0x10))();
                  uVar20 = in_stack_00000018;
                }
                uVar20 = uVar20 >> 2 & 0xffffff;
                uVar16 = lVar12 >> 3;
                puVar15 = puStack_368;
                while (uVar21 = uVar16, 0 < (long)uVar21) {
                  uVar16 = uVar21 >> 1;
                  if (puVar15[uVar16 * 2] < uVar20) {
                    puVar15 = puVar15 + uVar16 * 2 + 2;
                    uVar16 = uVar21 + (-1 - uVar16);
                  }
                }
                if (((puVar15 == (uint *)0x0) || (uVar20 < *puVar15)) || (puVar15 == puVar15 + 2)) {
                  puVar15 = (uint *)0x0;
                }
                if (puVar15 != (uint *)0x0) {
                  if ((ulong)puVar15[1] <
                      (ulong)((*(long *)(lStack0000000000000008 + 0x28) -
                              *(long *)(lStack0000000000000008 + 0x20)) / 0x18)) {
                    lVar10 = *(long *)(lStack0000000000000008 + 0x20) + (ulong)puVar15[1] * 0x18;
                    puVar4 = *(undefined8 **)(lVar10 + 8);
                    if (puVar4 == *(undefined8 **)(lVar10 + 0x10)) {
                      FUN_142345950();
                    }
                    else {
                      uVar7 = *(undefined8 *)(pfVar13 + 2);
                      *puVar4 = *(undefined8 *)pfVar13;
                      puVar4[1] = uVar7;
                      *(float *)(puVar4 + 2) = pfVar13[4];
                      *(long *)(lVar10 + 8) = *(long *)(lVar10 + 8) + 0x14;
                    }
                  }
                }
                pfVar13 = pfVar13 + 5;
              } while (pfVar13 != pfVar3);
            }
          }
LAB_143c6913f:
          if (puStack_368 != (uint *)0x0) {
            FUN_144facd3c();
          }
          if ((0x1e < iStack_f8) && (pppppplStack_1e8 != (long ******)0x0)) {
            func_0x000144f79a40();
          }
        }
      }
    }
  }
  return;
}

