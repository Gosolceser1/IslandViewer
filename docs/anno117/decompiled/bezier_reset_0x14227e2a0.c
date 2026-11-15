/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): CONFIRMED + wider: BezierPath:Reset clears both vectors and restores ALL defaults (+0x20..+0x30, +0x50..+0x64). */
  int64_t sub_14227e2a0(void* arg1)

{
    sub_142280980(arg1 + 8, 0);
    int64_t rcx_1 = *(arg1 + 0x38);
    int64_t rax;
    int64_t rdx_2;
    rdx_2 = HIGHQ(0x2aaaaaaaaaaaaaab * (*(arg1 + 0x40) - rcx_1));
    rax = LOWQ(0x2aaaaaaaaaaaaaab * (*(arg1 + 0x40) - rcx_1));
    int64_t rdx_3 = rdx_2 >> 2;

    if (rdx_3 != -((rdx_3 >> 0x3f)))
        *(arg1 + 0x40) = rcx_1;

    *(arg1 + 0x20) = 0x3e2aaaab;
    *(arg1 + 0x24) = 0x3dcccccd;
    *(arg1 + 0x28) = 0x3a83126f;
    *(arg1 + 0x50) = 0;
    *(arg1 + 0x58) = 0;
    *(arg1 + 0x5c) = 0x3f800000;
    *(arg1 + 0x60) = 0x3f800000;
    *(arg1 + 0x64) = 0x3f800000;
    *(arg1 + 0x2c) = 0;
    *(arg1 + 0x30) = 0xffff00ff;
    return 0;
}
````
