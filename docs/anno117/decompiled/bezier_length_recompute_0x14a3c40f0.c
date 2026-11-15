/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): WRONG name: recomputes the AABB, +0x50 min / +0x5c max (FLT_MAX init, vminss/vmaxss over point xyz); no length. */
  uint32_t sub_14a3c40f0(void* arg1)

{
    __builtin_memcpy(arg1 + 0x50,
        "\xff\xff\x7f\x7f\xff\xff\x7f\x7f\xff\xff\x7f\x7f\xff\xff\x7f\xff\xff\xff\x7f\xff\xff\xff\x7f\xff",
        0x18);
    int32_t i = 0;
    int64_t r10 = *(arg1 + 8);
    int64_t rcx_1 = *(arg1 + 0x10) - r10;
    int64_t rax;
    int64_t rdx;
    rdx = HIGHQ(-0x7777777777777777 * rcx_1);
    rax = LOWQ(-0x7777777777777777 * rcx_1);
    uint32_t result = (rdx + rcx_1) >> 5 >> 0x3f;
    int32_t rdx_3 = rcx_1 / 0x3c;

    if (rdx_3 > 0)
    {
        float zmm3_1 = *(arg1 + 0x5c);
        data_157025491 ^= rdx_3;
        float* r9_1 = nullptr;
        int64_t rcx_3;

        do
        {
            *(arg1 + 0x50) = __vminss_xmmdq_xmmdq_memd(*(arg1 + 0x50), *(r9_1 + r10))[0];
            *(arg1 + 0x54) = __vminss_xmmdq_xmmdq_memd(*(arg1 + 0x54), *(r9_1 + r10 + 4))[0];
            *(arg1 + 0x58) = __vminss_xmmdq_xmmdq_memd(*(arg1 + 0x58), *(r9_1 + r10 + 8))[0];
            zmm3_1 = __vmaxss_xmmdq_xmmdq_xmmd(*(r9_1 + r10), zmm3_1);
            *(arg1 + 0x5c) = zmm3_1;
            *(arg1 + 0x60) = __vmaxss_xmmdq_xmmdq_memd(*(r9_1 + r10 + 4), *(arg1 + 0x60))[0];
            *(arg1 + 0x64) = __vmaxss_xmmdq_xmmdq_memd(*(r9_1 + r10 + 8), *(arg1 + 0x64))[0];
            r9_1 = &r9_1[0xf];
            rcx_3 = *(arg1 + 0x10) - r10;
            int64_t rax_2;
            int64_t rdx_4;
            rdx_4 = HIGHQ(-0x7777777777777777 * rcx_3);
            rax_2 = LOWQ(-0x7777777777777777 * rcx_3);
            i += 1;
            result = (rdx_4 + rcx_3) >> 5 >> 0x3f;
        } while (i < rcx_3 / 0x3c);
    }

    return result;
}
````
