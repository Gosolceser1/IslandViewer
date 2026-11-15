/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): CONFIRMED: BezierPath:GetApproximationPosition, bound as 0x14227f1e0 = JMP 0x14a3c4d40. */
  double* sub_14a3c4d40(void* arg1, double* arg2, float arg3, char arg4, int32_t arg5[0x4] @ zmm6, int32_t arg6[0x4] @ zmm9)

{
    float (* rdi)[0x4] = *(arg1 + 0x38);
    int64_t rax;
    int64_t rdx;
    rdx = HIGHQ(0x2aaaaaaaaaaaaaab * (*(arg1 + 0x40) - rdi));
    rax = LOWQ(0x2aaaaaaaaaaaaaab * (*(arg1 + 0x40) - rdi));
    int32_t var_28[0x4] = arg5;
    int64_t rbp_1 = rdx >> 2;
    int32_t temp0[0x4] = __vxorps_xmmdq_xmmdq_xmmdq(arg5, arg5);
    int32_t rbp_2 = rbp_1 + (rbp_1 >> 0x3f);
    float temp0_2[0x4] = __vminss_xmmdq_xmmdq_xmmd(__vmaxss_xmmdq_xmmdq_xmmd(temp0, arg3), 1f);

    if (rbp_2 != 1)
    {
        float zmm8[0x4];
        float var_48_1[0x4] = zmm8;

        if (rbp_2 <= 0)
        {
        label_14a3c4fa5:
            *arg2 = 0.0;
            arg2[1] = 0f;
        }
        else
        {
            float zmm8_1[0x4] = temp0_2 * *(arg1 + 0x68);
            uint64_t rax_5 = j_sub_14a3cee00(arg1, zmm8_1[0]);
            int128_t* rax_6;
            int16_t r11_1;
            rax_6 = j_sub_14a3cfcb0(arg1, zmm8_1[0]);
            data_147e7c007 -= r11_1;
            bool cond:1_1 = rax_5 <= 0;
            bool cond:2_1 = rax_5 <= 0;

            if (rax_5)
            {
                cond:1_1 = rax_6 <= 0;
                cond:2_1 = rax_6 <= 0;
            }

            float zmm0[0x4];

            if (!rax_5 || !rax_6)
            {
                __vcomiss_xmmd_xmmd((*rdi)[0], zmm8_1[0]);
                float rax_7;

                if (cond:1_1)
                {
                    int64_t rax_9 = rbp_2 * 3;
                    __vcomiss_xmmd_memd(zmm8_1[0], (*rdi)[rax_9 * 2 - 6]);

                    if (cond:2_1)
                        goto label_14a3c4fa5;

                    zmm0 = __vmovsd_xmmdq_memq(*(rdi + (rax_9 << 3) - 0x14));
                    rax_7 = (*rdi)[rax_9 * 2 - 3];
                    *arg2 = _mm256_cvtsd_f64(zmm0[0]);
                    arg2[1] = rax_7;
                }
                else
                {
                    zmm0 = __vmovsd_xmmdq_memq(*(rdi + 4));
                    rax_7 = (*rdi)[3];
                    *arg2 = _mm256_cvtsd_f64(zmm0[0]);
                    arg2[1] = rax_7;
                }
            }
            else
            {
                int128_t zmm2 = *rax_6;
                zmm0 = *rax_5;
                zmm0 - zmm2;
                int32_t var_58_1 = arg6[0];
                int32_t zmm9 = __vxorps_xmmdq_xmmdq_xmmdq(arg6, arg6);

                if (FCMP_UO(zmm0, zmm2) || !(zmm0 == zmm2))
                    zmm9 = (zmm8_1 - zmm0[0]) / (zmm2 - zmm0[0])[0];

                zmm8_1 = (*(rax_6 + 4) - *(rax_5 + 4)) * zmm9 + *(rax_5 + 4);
                int128_t zmm3_1 = (*(rax_6 + 8) - *(rax_5 + 8)) * zmm9 + *(rax_5 + 8);
                int128_t zmm4_1 = (*(rax_6 + 0xc) - *(rax_5 + 0xc)) * zmm9 + *(rax_5 + 0xc);

                if (!arg4)
                    goto label_14a3c4f5d;

                zmm0 = *(arg1 + 0x5c);
                __vcomiss_xmmd_xmmd(zmm0[0], temp0[0]);

                if (arg4 <= 0)
                    zmm8_1 = 0x3f800000;
                else
                    zmm8_1 = zmm8_1 / zmm0[0];

                zmm0 = *(arg1 + 0x60);
                __vcomiss_xmmd_xmmd(zmm0[0], temp0[0]);

                if (arg4 <= 0)
                    zmm3_1 = 0x3f800000;
                else
                    zmm3_1 = zmm3_1 / zmm0[0];

                zmm0 = *(arg1 + 0x64);
                __vcomiss_xmmd_xmmd(zmm0[0], temp0[0]);

                if (arg4 <= 0)
                {
                    zmm4_1 = 0x3f800000;
                label_14a3c4f5d:
                    *arg2 = zmm8_1[0];
                    *(arg2 + 4) = zmm3_1;
                    arg2[1] = zmm4_1;
                }
                else
                {
                    *arg2 = zmm8_1[0];
                    *(arg2 + 4) = zmm3_1;
                    arg2[1] = (zmm4_1 / zmm0[0]);
                }
            }
        }
    }
    else
    {
        float rax_3 = (*rdi)[3];
        double var_68_1 = _mm256_cvtsd_f64(__vmovsd_xmmdq_memq(*(rdi + 4))[0]);

        if (!arg4)
        {
            *arg2 = _mm256_cvtsd_f64(__vmovsd_xmmdq_memq(var_68_1)[0]);
            arg2[1] = rax_3;
        }
        else
        {
            float zmm1[0x4] = *(arg1 + 0x5c);
            __vcomiss_xmmd_xmmd(zmm1[0], temp0[0]);

            if (arg4 <= 0)
                var_68_1 = 0x3f800000;
            else
                var_68_1 = (var_68_1 / zmm1[0])[0];

            zmm1 = *(arg1 + 0x60);
            __vcomiss_xmmd_xmmd(zmm1[0], temp0[0]);

            if (arg4 <= 0)
                *(&var_68_1 + 4) = 0x3f800000;
            else
                *(&var_68_1 + 4) = (*(&var_68_1 + 4) / zmm1[0])[0];

            zmm1 = *(arg1 + 0x64);
            __vcomiss_xmmd_xmmd(zmm1[0], temp0[0]);

            if (arg4 <= 0)
            {
                *arg2 = _mm256_cvtsd_f64(__vmovsd_xmmdq_memq(var_68_1)[0]);
                arg2[1] = 1f;
            }
            else
            {
                *arg2 = _mm256_cvtsd_f64(__vmovsd_xmmdq_memq(var_68_1)[0]);
                arg2[1] = (rax_3 / zmm1[0])[0];
            }
        }
    }

    return arg2;
}
````
