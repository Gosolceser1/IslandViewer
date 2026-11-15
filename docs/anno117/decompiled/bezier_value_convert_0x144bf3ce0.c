/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): WRONG name: hash main-position of a key (Murmur mix for numbers, 73856093/19349663/83492791 for vectors); no conversion. */
  int64_t sub_144bf3ce0(void* arg1, double* arg2)

{
    int32_t r8 = *(arg2 + 0xc);

    if (r8 == 1)
        return ((((1 << *(arg1 + 6)) - 1) & *arg2) << 5) + *(arg1 + 0x20);

    if (r8 != 2)
    {
        if (r8 == 3)
        {
            double temp0_3 = _mm256_cvtsd_f64(__vmovsd_xmmdq_memq(*arg2));
            int32_t rdx_8 = temp0_3 >> 0x20 & 0x7fffffff;
            int32_t r9_3 = (rdx_8 >> 0x12 ^ temp0_3) * 0x5bd1e995;
            int32_t r8_7 = (r9_3 >> 0x16 ^ rdx_8) * 0x5bd1e995;
            return ((((1 << *(arg1 + 6)) - 1)
                & ((((r8_7 >> 0x11 ^ r9_3) * 0x5bd1e995) >> 0x13 ^ r8_7) * 0x5bd1e995)) << 5)
                + *(arg1 + 0x20);
        }

        if (r8 == 4)
        {
            int32_t rcx_8 = arg2[1];
            double temp0_1 = _mm256_cvtsd_f64(__vmovsd_xmmdq_memq(*arg2));
            int32_t rdx_4 = *(&temp0_1 + 4);
            int32_t r8_6 = temp0_1;

            if (r8_6 == 0x80000000)
                r8_6 = 0;

            if (rdx_4 == 0x80000000)
                rdx_4 = 0;

            if (rcx_8 == 0x80000000)
                rcx_8 = 0;

            int64_t rax_29 = (((rdx_4 >> 0x11 ^ rdx_4) * 0x127409f)
                ^ ((rcx_8 >> 0x11 ^ rcx_8) * 0x4f9ffb7) ^ ((r8_6 >> 0x11 ^ r8_6) * 0x466f45d))
                & ((1 << *(arg1 + 6)) - 1);
            return (rax_29 << 5) + *(arg1 + 0x20);
        }

        if (r8 == 5)
            return ((((1 << *(arg1 + 6)) - 1) & *(*arg2 + 0x10)) << 5) + *(arg1 + 0x20);
    }

    int32_t rax = (*arg2 >> 0x10 ^ *arg2) * 0x85ebca6b;
    int32_t r8_5 = (rax >> 0xd ^ rax) * 0xc2b2ae35;
    return ((((1 << *(arg1 + 6)) - 1) & (r8_5 >> 0x10 ^ r8_5)) << 5) + *(arg1 + 0x20);
}
````
