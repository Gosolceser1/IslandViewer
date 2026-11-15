/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): IMPRECISE name: per-point tangent update from neighbours (Closed wrap +0x2c, TangentScale +0x20). */
  uint64_t sub_14227e690(void* arg1, int32_t arg2)

{
    int128_t* rbx = *(arg1 + 8);
    void* r8_1 = *(arg1 + 0x10) - rbx;
    int64_t r9 = arg2;
    int64_t rax;
    int64_t rdx;
    rdx = HIGHQ(-0x7777777777777777 * r8_1);
    rax = LOWQ(-0x7777777777777777 * r8_1);
    uint64_t result = (r8_1 + rdx) >> 5 >> 0x3f;
    int32_t r10_2 = r8_1 / 0x3c;

    if (r9 >= 0 && r9 < r10_2)
    {
        int32_t result_2 = -1;
        int32_t result_1 = -1;

        if (r9 > 0)
        {
            result_2 = r9 - 1;

            if (r9 < r10_2 - 1)
                result_1 = r9 + 1;
            else
            {
                char rax_2 = *(arg1 + 0x2c);
                int64_t rax_3;
                rax_3 = -(rax_2);
                result_1 = -((0xffffffff + 1)) - 1;
            }
        }
        else if (r9 < r10_2 - 1)
        {
            if (*(arg1 + 0x2c))
                result_2 = r10_2 - 1;

            result_1 = r9 + 1;
        }

        int128_t* rdi_1 = r9 * 0x3c;

        if (result_2 != 0xffffffff)
        {
            result = result_2;
            int64_t rsi_1 = result * 0x3c;

            if (result_1 == 0xffffffff)
            {
                float zmm5_2 = *(arg1 + 0x20);
                int128_t zmm6_3 = *(rdi_1 + rbx + 4);
                int128_t zmm7_3 = *(rdi_1 + rbx + 8);
                int128_t zmm8_3 = *(rdi_1 + rbx);
                float zmm4_2 = (*(rbx + rsi_1 + 4) - zmm6_3) * zmm5_2;
                float zmm3_2 = (*(rbx + rsi_1 + 8) - zmm7_3) * zmm5_2;
                *(rdi_1 + rbx + 0xc) = ((*(rbx + rsi_1) - zmm8_3) * zmm5_2);
                *(rdi_1 + rbx + 0x10) = zmm4_2;
                *(rdi_1 + rbx + 0x14) = zmm3_2;
                zmm4_2 = *(arg1 + 0x20);
                zmm3_2 = (zmm6_3 - *(rbx + rsi_1 + 4)) * zmm4_2;
                int128_t zmm2_2 = (zmm7_3 - *(rbx + rsi_1 + 8)) * zmm4_2;
                *(rdi_1 + rbx + 0x18) = ((zmm8_3 - *(rbx + rsi_1)) * zmm4_2);
                *(rdi_1 + rbx + 0x1c) = zmm3_2;
                *(rdi_1 + rbx + 0x20) = zmm2_2;
            }
            else
            {
                int32_t zmm6_1[0x4] = *(rdi_1 + rbx);
                int128_t zmm8_1 = *(arg1 + 0x20);
                int128_t zmm9_1 = *(rdi_1 + rbx + 4);
                int128_t zmm10_1 = *(rdi_1 + rbx + 8);
                result = result_1;
                int64_t rbp_1 = result * 0x3c;
                int32_t zmm1_1[0x4] = *(rbx + rbp_1 + 8);
                int128_t zmm15_1 = *(rbx + rbp_1 + 4);
                int128_t zmm14_1 = *(rbx + rbp_1);
                int32_t zmm0_1[0x4] = zmm15_1 - zmm9_1;
                float arg_10 = zmm1_1[0];
                int32_t zmm2_1[0x4] = zmm14_1 - zmm6_1[0];
                float zmm3_1[0x4] = zmm1_1 - zmm10_1;
                zmm1_1 = zmm0_1 * zmm0_1[0];
                zmm0_1 = zmm2_1 * zmm2_1[0];
                float zmm4_1[0x4] = zmm1_1 + zmm0_1[0] + (zmm3_1 * zmm3_1[0])[0];

                if (__vxorps_xmmdq_xmmdq_xmmdq(zmm0_1, zmm0_1) > zmm4_1[0])
                    result = sqrtf(zmm4_1[0]);
                else
                    zmm0_1 = __vsqrtss_xmmdq_xmmdq_xmmd(zmm4_1, zmm4_1[0]);

                float zmm7_1 = zmm0_1 * zmm8_1;
                int128_t zmm11_1 = *(rbx + rsi_1) - zmm6_1[0];
                int128_t zmm12_1 = *(rbx + rsi_1 + 4) - zmm9_1;
                int128_t zmm13_1 = *(rbx + rsi_1 + 8) - zmm10_1;
                zmm1_1 = zmm11_1 * zmm11_1;
                zmm0_1 = zmm12_1 * zmm12_1 + zmm1_1[0] + (zmm13_1 * zmm13_1)[0];

                if (__vxorps_xmmdq_xmmdq_xmmdq(zmm1_1, zmm1_1) > zmm0_1[0])
                    result = sqrtf(zmm0_1[0]);
                else
                    zmm0_1 = __vsqrtss_xmmdq_xmmdq_xmmd(zmm0_1, zmm0_1[0]);

                zmm8_1 = zmm0_1 * zmm8_1;
                *(rdi_1 + rbx + 0xc) = (zmm6_1 - zmm14_1 + zmm11_1)[0];
                *(rdi_1 + rbx + 0x10) = (zmm9_1 - zmm15_1 + zmm12_1)[0];
                *(rdi_1 + rbx + 0x14) = (zmm10_1 - arg_10 + zmm13_1)[0];
                float zmm5_1 = zmm9_1 - *(rbx + rsi_1 + 4) + (*(rbx + rbp_1 + 4) - zmm9_1)[0];
                zmm4_1 = zmm10_1 - *(rbx + rsi_1 + 8) + (*(rbx + rbp_1 + 8) - zmm10_1)[0];
                *(rdi_1 + rbx + 0x18) =
                    (zmm6_1 - *(rbx + rsi_1) + (*(rbx + rbp_1) - zmm6_1[0])[0])[0];
                *(rdi_1 + rbx + 0x1c) = zmm5_1;
                *(rdi_1 + rbx + 0x20) = zmm4_1[0];
                zmm10_1 = *(rdi_1 + rbx + 0xc);
                zmm12_1 = *(rdi_1 + rbx + 0x10);
                zmm9_1 = *(rdi_1 + rbx + 0x14);
                zmm0_1 = zmm10_1 * zmm10_1;
                zmm2_1 = zmm12_1 * zmm12_1 + zmm0_1[0];
                zmm1_1 = zmm9_1 * zmm9_1;
                zmm3_1 = zmm2_1 + zmm1_1[0];
                zmm0_1 = __vxorps_xmmdq_xmmdq_xmmdq(zmm0_1, zmm0_1);
                zmm0_1 - zmm3_1[0];
                bool cond:0_1 = zmm0_1 <= zmm3_1[0];
                bool cond:1_1 = zmm0_1 <= zmm3_1[0];

                if (zmm0_1 > zmm3_1[0])
                    result = sqrtf(zmm3_1[0]);
                else
                    zmm0_1 = __vsqrtss_xmmdq_xmmdq_xmmd(zmm3_1, zmm3_1[0]);

                __vcomiss_xmmd_xmmd(zmm0_1[0], zmm8_1);
                zmm6_1 = __vxorps_xmmdq_xmmdq_xmmdq(zmm6_1, zmm6_1);

                if (!cond:1_1)
                {
                    __vcomiss_xmmd_xmmd(zmm0_1[0], zmm6_1[0]);

                    if (cond:0_1)
                    {
                        zmm1_1 = __vxorps_xmmdq_xmmdq_xmmdq(zmm1_1, zmm1_1);
                        zmm2_1 = __vxorps_xmmdq_xmmdq_xmmdq(zmm2_1, zmm2_1);
                        zmm3_1 = __vxorps_xmmdq_xmmdq_xmmdq(zmm3_1, zmm3_1);
                    }
                    else
                    {
                        zmm0_1 = 0x3f800000 / zmm0_1[0];
                        zmm1_1 = zmm12_1 * zmm0_1[0];
                        zmm2_1 = zmm9_1 * zmm0_1[0];
                        zmm3_1 = zmm10_1 * zmm0_1[0];
                    }

                    *(rdi_1 + rbx + 0xc) = (zmm3_1 * zmm8_1)[0];
                    *(rdi_1 + rbx + 0x10) = (zmm1_1 * zmm8_1)[0];
                    *(rdi_1 + rbx + 0x14) = (zmm2_1 * zmm8_1)[0];
                }

                zmm9_1 = *(rdi_1 + rbx + 0x18);
                zmm10_1 = *(rdi_1 + rbx + 0x1c);
                zmm8_1 = *(rdi_1 + rbx + 0x20);
                zmm0_1 = zmm9_1 * zmm9_1;
                zmm2_1 = zmm10_1 * zmm10_1 + zmm0_1[0];
                zmm1_1 = zmm8_1 * zmm8_1;
                zmm3_1 = zmm2_1 + zmm1_1[0];
                zmm0_1 = __vxorps_xmmdq_xmmdq_xmmdq(zmm0_1, zmm0_1);
                zmm0_1 - zmm3_1[0];
                bool cond:2_1 = zmm0_1 <= zmm3_1[0];
                bool cond:3_1 = zmm0_1 <= zmm3_1[0];

                if (zmm0_1 > zmm3_1[0])
                    result = sqrtf(zmm3_1[0]);
                else
                    zmm0_1 = __vsqrtss_xmmdq_xmmdq_xmmd(zmm3_1, zmm3_1[0]);

                __vcomiss_xmmd_xmmd(zmm0_1[0], zmm7_1);

                if (!cond:3_1)
                {
                    __vcomiss_xmmd_xmmd(zmm0_1[0], zmm6_1[0]);

                    if (cond:2_1)
                    {
                        zmm2_1 = __vxorps_xmmdq_xmmdq_xmmdq(zmm2_1, zmm2_1);
                        zmm1_1 = __vxorps_xmmdq_xmmdq_xmmdq(zmm1_1, zmm1_1);
                    }
                    else
                    {
                        zmm0_1 = 0x3f800000 / zmm0_1[0];
                        zmm6_1 = zmm0_1 * zmm10_1;
                        zmm2_1 = zmm0_1 * zmm8_1;
                        zmm1_1 = zmm0_1 * zmm9_1;
                    }

                    *(rdi_1 + rbx + 0x18) = (zmm1_1 * zmm7_1)[0];
                    *(rdi_1 + rbx + 0x1c) = (zmm6_1 * zmm7_1)[0];
                    *(rdi_1 + rbx + 0x20) = (zmm2_1 * zmm7_1)[0];
                }
            }
        }
        else if (result_1 == 0xffffffff)
        {
            result = 0;
````

            __builtin_memset(rdi_1 + rbx + 0xc, 0, 0x18);
        }
        else
        {
            float zmm4_3 = *(arg1 + 0x20);
            int128_t zmm6_4 = *(rdi_1 + rbx + 4);
            int128_t zmm7_4 = *(rdi_1 + rbx + 8);
            int128_t zmm8_4 = *(rdi_1 + rbx);
            result = result_1;
            int128_t* rcx_2 = result * 0x3c;
            float zmm3_3 = (zmm6_4 - *(rcx_2 + rbx + 4)) * zmm4_3;
            int128_t zmm2_3 = (zmm7_4 - *(rcx_2 + rbx + 8)) * zmm4_3;
            *(rdi_1 + rbx + 0xc) = ((zmm8_4 - *(rcx_2 + rbx)) * zmm4_3);
            *(rdi_1 + rbx + 0x10) = zmm3_3;
            *(rdi_1 + rbx + 0x14) = zmm2_3;
            float zmm5_3 = *(arg1 + 0x20);
            zmm4_3 = (*(rcx_2 + rbx + 4) - zmm6_4) * zmm5_3;
            zmm3_3 = (*(rcx_2 + rbx + 8) - zmm7_4) * zmm5_3;
            *(rdi_1 + rbx + 0x18) = ((*(rcx_2 + rbx) - zmm8_4) * zmm5_3);
            *(rdi_1 + rbx + 0x1c) = zmm4_3;
            *(rdi_1 + rbx + 0x20) = zmm3_3;
        }

        int128_t zmm6;
        int512_t zmm6_2;
        zmm6_2 = zmm6;
        int128_t zmm7;
        int512_t zmm7_2;
        zmm7_2 = zmm7;
        int128_t zmm8;
        int512_t zmm8_2;
        zmm8_2 = zmm8;
    }

    return result;
}
````
