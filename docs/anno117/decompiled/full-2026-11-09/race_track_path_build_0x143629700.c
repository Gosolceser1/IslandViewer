/* Anno 117 0x143629700 race_track_path_build — OBSERVED: references "race_track"; bounds + tessellate | Ghidra 12.3 decompilation, body rebuilt by flow (218 insns); see the doc that cites this file. */

/* WARNING: Removing unreachable block (ram,0x000143629a3c) */
/* WARNING: Removing unreachable block (ram,0x00014362983b) */
/* WARNING: Removing unreachable block (ram,0x000143629a50) */
/* WARNING: Removing unreachable block (ram,0x000143629aa3) */
/* WARNING: Removing unreachable block (ram,0x000143629a65) */

void FUN_143629700(undefined8 param_1,undefined8 param_2)

{
  undefined8 **ppuVar1;
  long lVar2;
  undefined8 ***pppuVar3;
  undefined8 ***pppuVar4;
  float fVar5;
  float fVar6;
  undefined8 in_XMM6_Qa;
  undefined8 in_XMM7_Qa;
  float fVar7;
  undefined8 uStack0000000000000010;
  undefined8 uStack0000000000000018;
  float fStack_5e8;
  float fStack_5e4;
  undefined8 uStack_5b0;
  undefined8 *puStack_5a8;
  undefined8 *puStack_5a0;
  undefined4 uStack_598;
  undefined4 uStack_594;
  undefined4 uStack_590;
  undefined1 uStack_58c;
  undefined4 uStack_588;
  long lStack_580;
  long lStack_578;
  undefined8 uStack_570;
  undefined8 uStack_568;
  undefined8 uStack_560;
  undefined4 uStack_558;
  undefined4 uStack_554;
  undefined4 uStack_550;
  undefined8 uStack_548;
  float fStack_540;
  undefined4 uStack_53c;
  undefined4 uStack_538;
  undefined4 uStack_534;
  undefined4 uStack_530;
  undefined4 uStack_52c;
  undefined4 uStack_528;
  undefined4 uStack_524;
  undefined4 uStack_520;
  undefined4 uStack_51c;
  undefined4 uStack_518;
  undefined4 uStack_514;
  undefined4 uStack_510;
  undefined8 ***pppuStack_508;
  undefined4 uStack_500;
  int iStack_64;
  undefined8 uStack_38;
  undefined8 uStack_28;
  
  uStack_5b0 = 0;
  puStack_5a8 = (undefined8 *)0x0;
  puStack_5a0 = (undefined8 *)0x0;
  lStack_580 = 0;
  lStack_578 = 0;
  uStack_570 = 0;
  uStack0000000000000010 = param_2;
  uStack0000000000000018 = param_1;
  uStack_38 = in_XMM7_Qa;
  uStack_28 = in_XMM6_Qa;
  FUN_142280980(param_1,param_2,0,&uStack_5b0);
  lVar2 = lStack_578 - lStack_580 >> 0x3f;
  if ((lStack_578 - lStack_580) / 0x18 + lVar2 != lVar2) {
    lStack_578 = lStack_580;
  }
  uStack_598 = 0x3e2aaaab;
  uStack_594 = 0x3dcccccd;
  uStack_590 = 0x3a83126f;
  uStack_568 = 0;
  uStack_560 = 0x3f80000000000000;
  uStack_558 = 0x3f800000;
  uStack_554 = 0x3f800000;
  fVar6 = 0.0;
  uStack_550 = 0;
  uStack_58c = 0;
  uStack_588 = 0xffff00ff;
  func_0x00014337f280();
  if (iStack_64 != 0) {
    fStack_5e8 = 0.0;
    fStack_5e4 = 0.0;
    fVar7 = 0.0;
    pppuVar3 = &pppuStack_508;
    if (0x1b < iStack_64) {
      pppuVar3 = pppuStack_508;
    }
    pppuVar4 = (undefined8 ***)((long)iStack_64 * 0x2c + (long)pppuVar3);
    if (pppuVar3 != pppuVar4) {
      do {
        ppuVar1 = *pppuVar3;
        fStack_540 = *(float *)(pppuVar3 + 1);
        uStack_53c = 0;
        uStack_538 = 0;
        uStack_534 = 0;
        uStack_530 = 0;
        uStack_52c = 0;
        uStack_528 = 0;
        uStack_524 = 0;
        uStack_520 = 0;
        uStack_51c = 0;
        uStack_518 = 0;
        uStack_514 = 0;
        uStack_510 = 0;
        uStack_548 = ppuVar1;
        fVar5 = fStack_540;
        if (puStack_5a8 == puStack_5a0) {
          FUN_142280c80();
        }
        else {
          *puStack_5a8 = ppuVar1;
          puStack_5a8[1] = (ulong)(uint)fStack_540;
          puStack_5a8[2] = 0;
          puStack_5a8[3] = 0;
          puStack_5a8[4] = 0;
          puStack_5a8[5] = 0;
          puStack_5a8[6] = 0;
          *(undefined4 *)(puStack_5a8 + 7) = 0;
          puStack_5a8 = (undefined8 *)((long)puStack_5a8 + 0x3c);
        }
        func_0x00014227e570();
        if (((fStack_5e8 == fVar6) && (fStack_5e4 == fVar6)) && (fVar7 == fVar6)) {
          fStack_5e8 = SUB84(ppuVar1,0);
          fStack_5e4 = (float)((ulong)ppuVar1 >> 0x20);
          fVar7 = fVar5;
        }
        pppuVar3 = (undefined8 ***)((long)pppuVar3 + 0x2c);
      } while (pppuVar3 != pppuVar4);
    }
    uStack_548 = (undefined8 **)CONCAT44(fStack_5e4,fStack_5e8);
    uStack_53c = 0;
    uStack_538 = 0;
    uStack_534 = 0;
    uStack_530 = 0;
    uStack_52c = 0;
    uStack_528 = 0;
    uStack_524 = 0;
    uStack_520 = 0;
    uStack_51c = 0;
    uStack_518 = 0;
    uStack_514 = 0;
    uStack_510 = 0;
    fStack_540 = fVar7;
    if (puStack_5a8 == puStack_5a0) {
      FUN_142280c80();
    }
    else {
      *puStack_5a8 = uStack_548;
      puStack_5a8[1] = (ulong)(uint)fVar7;
      puStack_5a8[2] = 0;
      puStack_5a8[3] = 0;
      puStack_5a8[4] = 0;
      puStack_5a8[5] = 0;
      puStack_5a8[6] = 0;
      *(undefined4 *)(puStack_5a8 + 7) = 0;
      puStack_5a8 = (undefined8 *)((long)puStack_5a8 + 0x3c);
    }
    func_0x00014227e570();
    FUN_14227ebb0();
    FUN_143629ac0();
  }
  if ((0x1b < iStack_64) && (pppuStack_508 != (undefined8 ***)0x0)) {
    func_0x000144f79a40();
    pppuStack_508 = (undefined8 ***)0x0;
    uStack_500 = 0;
  }
  iStack_64 = 0;
  FUN_14038e9e0();
  FUN_142280ae0();
  return;
}

