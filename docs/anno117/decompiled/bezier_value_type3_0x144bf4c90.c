/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): WRONG meaning: tag 3 = NUMBER; get by integer key (array part key-1 < +8, else hash). */
  void* sub_144bf4c90(void* arg1, int32_t arg2, int32_t arg3[0x4] @ zmm1)

{
    if (arg2 - 1 < *(arg1 + 8))
        return ((arg2 - 1) << 4) + *(arg1 + 0x18);

    int64_t r10 = *(arg1 + 0x20);

    if (r10 != &data_1458f7308)
    {
        int32_t zmm1[0x4] = __vxorps_xmmdq_xmmdq_xmmdq(arg3, arg3);
        zmm1[0] = arg2;
        double temp0_2 = _mm256_cvtsd_f64(zmm1[0]);
        int32_t rdx_2 = temp0_2 >> 0x20 & 0x7fffffff;
        int32_t r8_1 = (rdx_2 >> 0x12 ^ temp0_2) * 0x5bd1e995;
        int32_t rdx_3 = (r8_1 >> 0x16 ^ rdx_2) * 0x5bd1e995;
        void* result = ((((1 << *(arg1 + 6)) - 1)
            & ((((rdx_3 >> 0x11 ^ r8_1) * 0x5bd1e995) >> 0x13 ^ rdx_3) * 0x5bd1e995)) << 5) + r10;

        while (true)
        {
            int64_t rcx_9 = *(result + 0x1c);

            if ((rcx_9 & 0xf) == 3)
            {
                float128 zmm0_1 = __vmovsd_xmmdq_memq(*(result + 0x10));
                zmm0_1 - zmm1[0];

                if (!FCMP_UO(zmm0_1, zmm1[0]) && zmm0_1 == zmm1[0])
                    return result;
            }

            if (!(rcx_9 & 0xfffffff0))
                break;

            result += rcx_9 >> 4 << 5;
        }
    }

    return &data_1458f7328;
}
````
