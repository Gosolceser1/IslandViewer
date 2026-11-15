/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): CONFIRMED: BezierPath:GetApproximationDirection (0x1440d5761). */
  int64_t* sub_14227f480(void* arg1, int64_t* arg2, int128_t arg3 @ zmm2, int32_t arg4[0x4] @ zmm5, int32_t arg5[0x4] @ zmm6, int128_t arg6 @ zmm7)

{
    void* rdi = *(arg1 + 0x38);
    int64_t rax;
    int64_t rdx;
    rdx = HIGHQ(0x2aaaaaaaaaaaaaab * (*(arg1 + 0x40) - rdi));
    rax = LOWQ(0x2aaaaaaaaaaaaaab * (*(arg1 + 0x40) - rdi));
    int64_t rsi_1 = rdx >> 2;
    int32_t rsi_2 = rsi_1 + (rsi_1 >> 0x3f);
    int64_t* result;

    if (rsi_2 != 1)
    {
        int32_t var_28_1[0x4] = arg5;
        int32_t zmm8[0x4];
        int32_t var_48_1[0x4] = zmm8;

        if (rsi_2 <= 0)
        {
        label_14227f8a6:
            *arg2 = 0;
            result = arg2;
            arg2[1] = 0;
        }
        else
        {
            int32_t zmm8_1[0x4] = arg3 * *(arg1 + 0x68);
            int32_t rdx_1;

            if (rsi_2 != 2)
            {
                int32_t temp1_1;
                int32_t temp2_1;
                temp1_1 = HIGHD(rsi_2 - 1);
                temp2_1 = LOWD(rsi_2 - 1);
                int32_t rax_5 = temp2_1 - temp1_1;
                int64_t r9_1 = rax_5 >> 1;
                __vcomiss_xmmd_memd(zmm8_1[0], *(rdi + r9_1 * 0x18));
                int32_t r8_2;

                if (!(rax_5 >> 1) || rax_5 & 1)
                    r8_2 = 0;
                else
                {
                    r8_2 = r9_1;
                    r9_1 = rsi_2 - 1;
                }

                int32_t arg_8;
                void arg_20;
                char rax_7 = sub_14227fa30(arg1, zmm8_1[0], r8_2, r9_1, &arg_8, &arg_20);
                rdx_1 = arg_8;

                if (!rax_7)
                    rdx_1 = -1;
            }
            else
                rdx_1 = 0;

            int32_t zmm1_1[0x4];

            if (rdx_1 < rsi_2 - 2)
            {
            label_14227f67e:
                float128* rsi_3 = rdi + rdx_1 * 0x18;

                if (rdx_1 < rsi_2 - 2)
                    rdi += (rdx_1 + 2) * 0x18;

                int32_t zmm12_1[0x4] = *(rsi_3 + 0x1c);
                int128_t zmm13_1 = rsi_3[2];
                float zmm9_1[0x4] = zmm12_1 - *(rsi_3 + 4);
                float zmm10_1[0x4] = zmm13_1 - *(rsi_3 + 8);
                int128_t zmm14_1 = *(rsi_3 + 0x24);
                int32_t zmm11_1[0x4] = zmm14_1 - *(rsi_3 + 0xc);
                int32_t zmm0_5[0x4] = zmm9_1 * zmm9_1[0];
                float zmm3_2[0x4] = zmm10_1 * zmm10_1[0] + zmm0_5[0] + (zmm11_1 * zmm11_1[0])[0];
                int32_t temp0_6[0x4] = __vxorps_xmmdq_xmmdq_xmmdq(zmm0_5, zmm0_5);
                temp0_6 - zmm3_2[0];

                if (temp0_6 > zmm3_2[0])
                    zmm0_5 = sqrtf(zmm3_2[0]);
                else
                    zmm0_5 = __vsqrtss_xmmdq_xmmdq_xmmd(zmm3_2, zmm3_2[0]);

                int512_t zmm7_1;
                zmm7_1 = 0x3f800000;
                float zmm6_1 = __vxorps_xmmdq_xmmdq_xmmdq(arg5, arg5);
                __vcomiss_xmmd_xmmd(zmm0_5[0], zmm6_1);

                if (temp0_6 <= zmm3_2[0])
                {
                    zmm9_1 = __vxorps_xmmdq_xmmdq_xmmdq(zmm9_1, zmm9_1);
                    zmm10_1 = __vxorps_xmmdq_xmmdq_xmmdq(zmm10_1, zmm10_1);
                    zmm11_1 = __vxorps_xmmdq_xmmdq_xmmdq(zmm11_1, zmm11_1);
                }
                else
                {
                    zmm0_5 = 0x3f800000 / zmm0_5[0];
                    zmm9_1 = zmm0_5 * zmm9_1[0];
                    zmm10_1 = zmm0_5 * zmm10_1[0];
                    zmm11_1 = zmm0_5 * zmm11_1[0];
                }

                zmm12_1 = *(rdi + 4) - zmm12_1[0];
                zmm14_1 = *(rdi + 0xc) - zmm14_1;
                zmm13_1 = *(rdi + 8) - zmm13_1;
                zmm0_5 = zmm12_1 * zmm12_1[0];
                zmm3_2 = zmm13_1 * zmm13_1 + zmm0_5[0] + (zmm14_1 * zmm14_1)[0];
                int32_t temp0_12[0x4] = __vxorps_xmmdq_xmmdq_xmmdq(zmm0_5, zmm0_5);
                temp0_12 - zmm3_2[0];
                bool cond:1_1 = temp0_12 <= zmm3_2[0];
                bool cond:3_1 = temp0_12 <= zmm3_2[0];
                bool cond:4_1 = temp0_12 <= zmm3_2[0];

                if (temp0_12 > zmm3_2[0])
                    zmm0_5 = sqrtf(zmm3_2[0]);
                else
                    zmm0_5 = __vsqrtss_xmmdq_xmmdq_xmmd(zmm3_2, zmm3_2[0]);

                __vcomiss_xmmd_xmmd(zmm0_5[0], zmm6_1);
                int32_t zmm5[0x4];

                if (cond:1_1)
                {
                    zmm3_2 = __vxorps_xmmdq_xmmdq_xmmdq(zmm3_2, zmm3_2);
                    zmm5 = __vxorps_xmmdq_xmmdq_xmmdq(arg4, arg4);
                    zmm12_1 = __vxorps_xmmdq_xmmdq_xmmdq(zmm12_1, zmm12_1);
                }
                else
                {
                    zmm0_5 = 0x3f800000 / zmm0_5[0];
                    zmm3_2 = zmm0_5 * zmm12_1[0];
                    zmm12_1 = zmm0_5 * zmm14_1;
                    zmm5 = zmm0_5 * zmm13_1;
                }

                float128 zmm2_1 = *rsi_3;
                zmm1_1 = *(rsi_3 + 0x18);
                int128_t zmm4_1 = zmm1_1 - zmm2_1;
                __vcomiss_xmmd_xmmd(zmm4_1, 1f);

                if (cond:4_1)
                {
                    zmm2_1 - zmm1_1[0];

                    if (FCMP_UO(zmm2_1, zmm1_1[0]) || !(zmm2_1 == zmm1_1[0]))
                        zmm6_1 = (zmm8_1 - zmm2_1) / zmm4_1;

                label_14227f819:
                    zmm4_1 = 0x3f800000 - zmm6_1;
                    *arg2 = (zmm3_2 * zmm6_1 + (zmm4_1 * zmm9_1[0])[0])[0];
                    *(arg2 + 4) = (zmm5 * zmm6_1 + (zmm4_1 * zmm10_1[0])[0])[0];
                    arg2[1] = (zmm12_1 * zmm6_1 + (zmm4_1 * zmm11_1[0])[0])[0];
                }
                else
                {
                    __vcomiss_xmmd_xmmd((zmm1_1 - zmm8_1[0])[0], 1f);

                    if (cond:3_1)
                    {
                        zmm2_1 - zmm1_1[0];

                        if (FCMP_UO(zmm2_1, zmm1_1[0]) || !(zmm2_1 == zmm1_1[0]))
                            zmm6_1 = zmm8_1 - (zmm1_1 - 1f)[0];

                        goto label_14227f819;
                    }

                    *arg2 = _mm256_cvtsd_f64(__vunpcklps_xmmdq_xmmdq_xmmdq(zmm9_1, zmm10_1)[0]);
                    arg2[1] = zmm11_1[0];
                }

                result = arg2;
            }
            else
            {
                int32_t zmm6[0x4];
                int128_t zmm7;

                if (rdx_1 >= rsi_2 - 1)
                {
                    if (rdx_1 >= rsi_2)
                        goto label_14227f8a6;

                    if (!*(arg1 + 0x2c))
                    {
                        int64_t rcx_3 = rdx_1 * 3;
                        zmm6 = *(rdi + (rcx_3 << 3) + 4) - *(rdi + (rcx_3 << 3) - 0x14);
                        zmm8_1 = *(rdi + (rcx_3 << 3) + 0xc) - *(rdi + (rcx_3 << 3) - 0xc);
                        zmm7 = *(rdi + (rcx_3 << 3) + 8) - *(rdi + (rcx_3 << 3) - 0x10);
                    }
                    else
                    {
                        zmm6 = *(rdi + 0x1c) - *(rdi + 4);
                        zmm8_1 = *(rdi + 0x24) - *(rdi + 0xc);
                        zmm7 = *(rdi + 0x20) - *(rdi + 8);
                    }
````

                }
                else
                {
                    if (*(arg1 + 0x2c))
                        goto label_14227f67e;

                    int64_t rcx_2 = rdx_1 * 3;
                    zmm6 = *(rdi + (rcx_2 << 3) + 0x1c) - *(rdi + (rcx_2 << 3) + 4);
                    zmm8_1 = *(rdi + (rcx_2 << 3) + 0x24) - *(rdi + (rcx_2 << 3) + 0xc);
                    zmm7 = *(rdi + (rcx_2 << 3) + 0x20) - *(rdi + (rcx_2 << 3) + 8);
                }

                int32_t zmm0_4[0x4] = zmm6 * zmm6[0];
                int32_t zmm2[0x4] = zmm7 * zmm7 + zmm0_4[0];
                zmm1_1 = zmm8_1 * zmm8_1[0];
                float zmm3_1[0x4] = zmm2 + zmm1_1[0];
                int32_t temp0_1[0x4] = __vxorps_xmmdq_xmmdq_xmmdq(zmm0_4, zmm0_4);
                temp0_1 - zmm3_1[0];
                bool cond:2_1 = temp0_1 <= zmm3_1[0];

                if (temp0_1 > zmm3_1[0])
                    zmm0_4 = sqrtf(zmm3_1[0]);
                else
                    zmm0_4 = __vsqrtss_xmmdq_xmmdq_xmmd(zmm3_1, zmm3_1[0]);

                zmm1_1 = __vxorps_xmmdq_xmmdq_xmmdq(zmm1_1, zmm1_1);
                __vcomiss_xmmd_xmmd(zmm0_4[0], zmm1_1[0]);

                if (cond:2_1)
                {
                    zmm2 = __vxorps_xmmdq_xmmdq_xmmdq(zmm2, zmm2);
                    zmm3_1 = __vxorps_xmmdq_xmmdq_xmmdq(zmm3_1, zmm3_1);
                }
                else
                {
                    zmm0_4 = 0x3f800000 / zmm0_4[0];
                    zmm1_1 = zmm8_1 * zmm0_4[0];
                    zmm2 = zmm7 * zmm0_4[0];
                    zmm3_1 = zmm6 * zmm0_4[0];
                }

                *arg2 = zmm3_1[0];
                *(arg2 + 4) = zmm2[0];
                arg2[1] = zmm1_1[0];
                result = arg2;
            }
        }

        int512_t zmm7_2;
        zmm7_2 = arg6;
        int512_t zmm6_3;
        zmm6_3 = var_28_1;
    }
    else
    {
        *arg2 = 0;
        result = arg2;
        arg2[1] = 0;
    }

    return result;
}
````
