/* Anno 117 0x1440e0ef0 lua_bind_Closed_property — CONFIRMED: registers the "Closed" property (LEA 0x14552f2ec) on the BezierPath class | Ghidra 12.3 decompilation, body rebuilt by flow (103 insns); see the doc that cites this file. */

long * FUN_1440e0ef0(void)

{
  long lVar1;
  long *plVar2;
  undefined8 *puVar3;
  long lVar4;
  long *in_RCX;
  
  lVar1 = *in_RCX;
  if (*(ulong *)(*(long *)(lVar1 + 0x18) + 0x40) <= *(ulong *)(*(long *)(lVar1 + 0x18) + 0x48)) {
    FUN_144bf38e0();
  }
  if ((*(byte *)(lVar1 + 1) & 4) != 0) {
    *(byte *)(lVar1 + 1) = *(byte *)(lVar1 + 1) & 0xfb;
    *(undefined8 *)(lVar1 + 0x68) = *(undefined8 *)(*(long *)(lVar1 + 0x18) + 0x30);
    *(long *)(*(long *)(lVar1 + 0x18) + 0x30) = lVar1;
  }
  lVar4 = FUN_144bf2560();
  *(code **)(lVar4 + 0x18) = _guard_check_icall;
  plVar2 = *(long **)(lVar1 + 8);
  *plVar2 = lVar4;
  *(undefined4 *)((long)plVar2 + 0xc) = 8;
  *(long *)(lVar1 + 8) = *(long *)(lVar1 + 8) + 0x10;
  *(undefined **)(lVar4 + 0x10) = &UNK_142c8aa30;
  FUN_144be98c0();
  lVar1 = *in_RCX;
  if ((*(byte *)(lVar1 + 1) & 4) != 0) {
    *(byte *)(lVar1 + 1) = *(byte *)(lVar1 + 1) & 0xfb;
    *(undefined8 *)(lVar1 + 0x68) = *(undefined8 *)(*(long *)(lVar1 + 0x18) + 0x30);
    *(long *)(*(long *)(lVar1 + 0x18) + 0x30) = lVar1;
  }
  puVar3 = *(undefined8 **)(lVar1 + 8);
  *puVar3 = puVar3[-2];
  puVar3[1] = puVar3[-1];
  *(long *)(lVar1 + 8) = *(long *)(lVar1 + 8) + 0x10;
  FUN_140e7de80();
  FUN_140e7de80();
  lVar1 = *in_RCX;
  if (*(ulong *)(*(long *)(lVar1 + 0x18) + 0x40) <= *(ulong *)(*(long *)(lVar1 + 0x18) + 0x48)) {
    FUN_144bf38e0();
  }
  if ((*(byte *)(lVar1 + 1) & 4) != 0) {
    *(byte *)(lVar1 + 1) = *(byte *)(lVar1 + 1) & 0xfb;
    *(undefined8 *)(lVar1 + 0x68) = *(undefined8 *)(*(long *)(lVar1 + 0x18) + 0x30);
    *(long *)(*(long *)(lVar1 + 0x18) + 0x30) = lVar1;
  }
  lVar4 = FUN_144bf2560();
  *(code **)(lVar4 + 0x18) = _guard_check_icall;
  plVar2 = *(long **)(lVar1 + 8);
  *plVar2 = lVar4;
  *(undefined4 *)((long)plVar2 + 0xc) = 8;
  *(long *)(lVar1 + 8) = *(long *)(lVar1 + 8) + 0x10;
  *(undefined **)(lVar4 + 0x10) = &UNK_1440b8630;
  FUN_144be98c0();
  FUN_140e7dd80();
  return in_RCX;
}

