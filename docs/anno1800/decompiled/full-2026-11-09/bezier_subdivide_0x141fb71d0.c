/* Anno 1800 0x141fb71d0 bezier_subdivide — INFERRED: recursive (calls itself), sqrtf, 24-byte entries | Binary Ninja HLIL via MCP (all pages) (587 insns); see the doc that cites this file. */
---
tool: "bn_function_decompile"
function: "0x141fb71d0"
arch: "x86_64"
name: "sub_141fb71d0"
platform: "windows-x86_64"
language: "Pseudo C"
offset: 0
limit: 1000
count: 600
total: 600
nextOffset: null
truncated: false
needsUpdate: false
---

````bn-pseudoc
  uint64_t sub_141fb71d0(void* arg1, int32_t* arg2, int64_t* arg3, int32_t arg4)

{
    uint128_t zmm3 = arg2[9];
    uint128_t zmm10 = *arg2;
    zmm10 - zmm3;
    uint64_t result;
    int32_t var_148;

    if (FCMP_UO(zmm10, zmm3) || zmm10 != zmm3)
    {
    label_141fb72f7:
        uint128_t zmm4_1 = arg2[1];
        uint128_t zmm5_1 = arg2[2];
        uint128_t zmm6;
        uint128_t var_28_1 = zmm6;
        uint128_t zmm7_1 = zmm3;
        zmm7_1 = zmm7_1 - zmm10;
        uint128_t zmm11_1 = arg2[0xa];
        zmm11_1 = zmm11_1 - zmm4_1;
        uint128_t zmm12_1 = arg2[0xb];
        uint128_t zmm0_2 = zmm7_1;
        zmm12_1 = zmm12_1 - zmm5_1;
        zmm0_2 = zmm0_2 * zmm7_1;
        uint128_t zmm2_2 = zmm11_1;
        uint32_t arg_10 = zmm4_1;
        zmm2_2 = zmm2_2 * zmm11_1;
        uint128_t zmm1_2 = zmm12_1;
        uint32_t var_130_1 = zmm5_1;
        zmm1_2 = zmm1_2 * zmm12_1;
        zmm2_2 = zmm2_2 + zmm0_2;
        zmm2_2 = zmm2_2 + zmm1_2;

        if (0f > zmm2_2)
        {
            zmm0_2 = sqrtf(zmm2_2);
            zmm4_1 = arg_10;
            zmm5_1 = var_130_1;
        }
        else
            zmm0_2 = _mm_sqrt_ss(0, zmm2_2);

        uint128_t zmm9_1 = 0x3f800000;
        uint128_t zmm6_1 = {0};
        uint32_t var_12c_1;
        uint128_t zmm8_1;
        uint128_t zmm15_1;

        if (zmm0_2 <= zmm6_1)
        {
            var_12c_1 = zmm6_1;
            zmm15_1 = {0};
            zmm8_1 = {0};
        }
        else
        {
            zmm8_1 = zmm9_1;
            zmm8_1 = zmm8_1 / zmm0_2;
            zmm3 = zmm8_1;
            zmm15_1 = zmm8_1;
            zmm3 = zmm3 * zmm11_1;
            zmm15_1 = zmm15_1 * zmm7_1;
            var_12c_1 = zmm3;
            zmm8_1 = zmm8_1 * zmm12_1;
        }

        zmm0_2 = arg2[6];
        uint128_t zmm13_1 = arg2[7];
        zmm12_1 = zmm0_2;
        uint32_t var_128_1 = zmm0_2;
        zmm12_1 = zmm12_1 - zmm10;
        zmm0_2 = arg2[8];
        zmm13_1 = zmm13_1 - zmm4_1;
        uint128_t zmm14_1 = zmm0_2;
        uint32_t var_124_1 = zmm0_2;
        zmm14_1 = zmm14_1 - zmm5_1;
        zmm0_2 = zmm12_1;
        zmm0_2 = zmm0_2 * zmm12_1;
        zmm2_2 = zmm13_1;
        zmm2_2 = zmm2_2 * zmm13_1;
        zmm1_2 = zmm14_1;
        zmm1_2 = zmm1_2 * zmm14_1;
        zmm2_2 = zmm2_2 + zmm0_2;
        zmm2_2 = zmm2_2 + zmm1_2;

        if (0f > zmm2_2)
        {
            zmm0_2 = sqrtf(zmm2_2);
            zmm4_1 = arg_10;
            zmm5_1 = var_130_1;
        }
        else
            zmm0_2 = _mm_sqrt_ss(0, zmm2_2);

        if (zmm0_2 <= zmm6_1)
        {
            arg_10 = zmm6_1;
            zmm11_1 = {0};
            zmm7_1 = {0};
        }
        else
        {
            zmm7_1 = zmm9_1;
            zmm7_1 = zmm7_1 / zmm0_2;
            zmm3 = zmm7_1;
            zmm11_1 = zmm7_1;
            zmm3 = zmm3 * zmm13_1;
            zmm11_1 = zmm11_1 * zmm12_1;
            arg_10 = zmm3;
            zmm7_1 = zmm7_1 * zmm14_1;
        }

        zmm12_1 = arg2[3];
        zmm13_1 = arg2[4];
        zmm12_1 = zmm12_1 - zmm10;
        zmm14_1 = arg2[5];
        zmm13_1 = zmm13_1 - zmm4_1;
        zmm14_1 = zmm14_1 - zmm5_1;
        zmm0_2 = zmm12_1;
        zmm0_2 = zmm0_2 * zmm12_1;
        zmm2_2 = zmm13_1;
        zmm2_2 = zmm2_2 * zmm13_1;
        zmm1_2 = zmm14_1;
        zmm1_2 = zmm1_2 * zmm14_1;
        zmm2_2 = zmm2_2 + zmm0_2;
        zmm2_2 = zmm2_2 + zmm1_2;

        if (0f > zmm2_2)
            zmm0_2 = sqrtf(zmm2_2);
        else
            zmm0_2 = _mm_sqrt_ss(0, zmm2_2);

        if (zmm0_2 <= zmm6_1)
        {
            zmm4_1 = {0};
            zmm2_2 = {0};
            zmm3 = {0};
        }
        else
        {
            zmm3 = zmm9_1;
            zmm3 = zmm3 / zmm0_2;
            zmm4_1 = zmm3;
            zmm2_2 = zmm3;
            zmm4_1 = zmm4_1 * zmm12_1;
            zmm2_2 = zmm2_2 * zmm13_1;
            zmm3 = zmm3 * zmm14_1;
        }

        zmm12_1 = *(arg1 + 0x28);
        char rsi_1 = 0;
        zmm12_1 - zmm6_1;

        if (FCMP_UO(zmm12_1, zmm6_1) || !(zmm12_1 == zmm6_1))
        {
            zmm5_1 = var_12c_1;
            zmm0_2 = zmm9_1;
            zmm1_2 = zmm5_1;
            zmm11_1 = zmm11_1 * zmm15_1;
            zmm1_2 = zmm1_2 * arg_10;
            zmm7_1 = zmm7_1 * zmm8_1;
            zmm1_2 = zmm1_2 + zmm11_1;
            zmm1_2 = zmm1_2 + zmm7_1;
            zmm0_2 = zmm0_2 - zmm1_2;
            zmm1_2 = 0x7fffffff;

            if (!(zmm12_1 <= _mm_and_ps(zmm0_2, zmm1_2)))
            {
                zmm2_2 = zmm2_2 * zmm5_1;
                zmm4_1 = zmm4_1 * zmm15_1;
                zmm3 = zmm3 * zmm8_1;
                zmm2_2 = zmm2_2 + zmm4_1;
                zmm2_2 = zmm2_2 + zmm3;
                zmm9_1 = zmm9_1 - zmm2_2;

                if (!(zmm12_1 <= _mm_and_ps(zmm9_1, zmm1_2)))
                    rsi_1 = 1;
            }
        }

        zmm6_1 = arg2[1];
        zmm1_2 = zmm10;
        zmm11_1 = arg2[3];
        zmm2_2 = zmm6_1;
        zmm12_1 = arg2[4];
        zmm1_2 = zmm1_2 - zmm11_1;
        zmm7_1 = arg2[2];
        zmm2_2 = zmm2_2 - zmm12_1;
        zmm13_1 = arg2[5];
        zmm0_2 = zmm7_1;
        zmm0_2 = zmm0_2 - zmm13_1;
        zmm1_2 = zmm1_2 * zmm1_2;
        zmm2_2 = zmm2_2 * zmm2_2;
        zmm0_2 = zmm0_2 * zmm0_2;
        zmm2_2 = zmm2_2 + zmm1_2;
        zmm2_2 = zmm2_2 + zmm0_2;

        if (0f > zmm2_2)
            zmm0_2 = sqrtf(zmm2_2);
        else
            zmm0_2 = _mm_sqrt_ss(0, zmm2_2);

        zmm8_1 = *(arg1 + 0x24);

        if (zmm8_1 >= zmm0_2)
        {
        label_141fb78b1:
            int128_t* r9_3 = arg3[1];
            int64_t rax_9;
            int64_t rdx_6;
            rdx_6 = HIGHQ(0x2aaaaaaaaaaaaaab * (r9_3 - *arg3));
            rax_9 = LOWQ(0x2aaaaaaaaaaaaaab * (r9_3 - *arg3));
            int64_t rdx_7 = rdx_6 >> 2;

            if (rdx_7 == -((rdx_7 >> 0x3f)))
            {
            label_141fb7907:
                int32_t rax_12 = arg2[2];
                uint64_t var_144_2 = *arg2;
                var_148 = 0;
                int32_t var_13c_2 = rax_12;
                int32_t var_134_2 = 0;

                if (r9_3 == arg3[2])
                    sub_14023b5a0(arg3, r9_3, &var_148);
                else
                {
                    *r9_3 = var_148;
                    r9_3[1] = arg4;
                    arg3[1] += 0x18;
                }

                r9_3 = arg3[1];
            }
            else
            {
                zmm0_2 = *(r9_3 - 0x14);
                zmm0_2 - zmm10;

                if (FCMP_UO(zmm0_2, zmm10) || zmm0_2 != zmm10)
                    goto label_141fb7907;

                zmm0_2 = r9_3[-1];
                zmm0_2 - zmm6_1;

                if (FCMP_UO(zmm0_2, zmm6_1) || zmm0_2 != zmm6_1)
                    goto label_141fb7907;

                zmm0_2 = *(r9_3 - 0xc);
                zmm0_2 - zmm7_1;

                if (FCMP_UO(zmm0_2, zmm7_1) || !(zmm0_2 == zmm7_1))
                    goto label_141fb7907;
            }

            int64_t rax_13;
            int64_t rdx_10;
            rdx_10 = HIGHQ(0x2aaaaaaaaaaaaaab * (r9_3 - *arg3));
            rax_13 = LOWQ(0x2aaaaaaaaaaaaaab * (r9_3 - *arg3));
            int64_t rdx_11 = rdx_10 >> 2;

            if (rdx_11 == -((rdx_11 >> 0x3f)))
            {
            label_141fb79aa:
                int32_t rax_16 = arg2[5];
                uint64_t var_144_3 = *(arg2 + 0xc);
                var_148 = 0;
                int32_t var_13c_3 = rax_16;
                int32_t var_134_3 = 0;

                if (r9_3 == arg3[2])
                    sub_14023b5a0(arg3, r9_3, &var_148);
                else
                {
                    *r9_3 = var_148;
                    r9_3[1] = arg4;
                    arg3[1] += 0x18;
                }

                r9_3 = arg3[1];
            }
            else
            {
                zmm0_2 = *(r9_3 - 0x14);
                float temp5_1 = arg2[3];
                zmm0_2 - temp5_1;

                if (FCMP_UO(zmm0_2, temp5_1) || zmm0_2 != temp5_1)
                    goto label_141fb79aa;

                zmm0_2 = r9_3[-1];
                float temp6_1 = arg2[4];
                zmm0_2 - temp6_1;

                if (FCMP_UO(zmm0_2, temp6_1) || zmm0_2 != temp6_1)
                    goto label_141fb79aa;

                zmm0_2 = *(r9_3 - 0xc);
                float temp9_1 = arg2[5];
                zmm0_2 - temp9_1;

                if (FCMP_UO(zmm0_2, temp9_1) || !(zmm0_2 == temp9_1))
                    goto label_141fb79aa;
            }

            int64_t rax_17;
            int64_t rdx_14;
            rdx_14 = HIGHQ(0x2aaaaaaaaaaaaaab * (r9_3 - *arg3));
            rax_17 = LOWQ(0x2aaaaaaaaaaaaaab * (r9_3 - *arg3));
            int64_t rdx_15 = rdx_14 >> 2;

            if (rdx_15 == -((rdx_15 >> 0x3f)))
            {
            label_141fb7a4d:
                int32_t rax_20 = arg2[8];
                uint64_t var_144_4 = *(arg2 + 0x18);
                var_148 = 0;
                int32_t var_13c_4 = rax_20;
                int32_t var_134_4 = 0;

                if (r9_3 == arg3[2])
                    sub_14023b5a0(arg3, r9_3, &var_148);
                else
                {
                    *r9_3 = var_148;
                    r9_3[1] = arg4;
                    arg3[1] += 0x18;
                }

                r9_3 = arg3[1];
            }
            else
            {
                zmm0_2 = *(r9_3 - 0x14);
                float temp8_1 = arg2[6];
                zmm0_2 - temp8_1;

                if (FCMP_UO(zmm0_2, temp8_1) || zmm0_2 != temp8_1)
                    goto label_141fb7a4d;

                zmm0_2 = r9_3[-1];
                float temp10_1 = arg2[7];
                zmm0_2 - temp10_1;

                if (FCMP_UO(zmm0_2, temp10_1) || zmm0_2 != temp10_1)
                    goto label_141fb7a4d;

                zmm0_2 = *(r9_3 - 0xc);
                float temp13_1 = arg2[8];
                zmm0_2 - temp13_1;

                if (FCMP_UO(zmm0_2, temp13_1) || !(zmm0_2 == temp13_1))
                    goto label_141fb7a4d;
            }

            int64_t rax_21;
            int64_t rdx_18;
            rdx_18 = HIGHQ(0x2aaaaaaaaaaaaaab * (r9_3 - *arg3));
            rax_21 = LOWQ(0x2aaaaaaaaaaaaaab * (r9_3 - *arg3));
            int64_t rdx_19 = rdx_18 >> 2;
            result = rdx_19 >> 0x3f;

            if (rdx_19 == -(result))
            {
            label_141fb7af0:
                result = arg2[0xb];
                uint64_t var_144_5 = *(arg2 + 0x24);
                var_148 = 0;
                int32_t var_13c_5 = result;
                int32_t var_134_5 = 0;

                if (r9_3 == arg3[2])
                    result = sub_14023b5a0(arg3, r9_3, &var_148);
                else
                {
                    *r9_3 = var_148;
                    r9_3[1] = arg4;
                    arg3[1] += 0x18;
                }
            }
            else
            {
                zmm0_2 = *(r9_3 - 0x14);
                float temp12_1 = arg2[9];
                zmm0_2 - temp12_1;

                if (FCMP_UO(zmm0_2, temp12_1) || zmm0_2 != temp12_1)
                    goto label_141fb7af0;

                zmm0_2 = r9_3[-1];
                float temp14_1 = arg2[0xa];
                zmm0_2 - temp14_1;

                if (FCMP_UO(zmm0_2, temp14_1) || zmm0_2 != temp14_1)
                    goto label_141fb7af0;

                zmm0_2 = *(r9_3 - 0xc);
                float temp15_1 = arg2[0xb];
                zmm0_2 - temp15_1;

                if (FCMP_UO(zmm0_2, temp15_1) || !(zmm0_2 == temp15_1))
                    goto label_141fb7af0;
            }
        }
        else
        {
            zmm4_1 = arg2[6];
            zmm0_2 = zmm13_1;
            zmm15_1 = arg2[7];
            zmm1_2 = zmm11_1;
            zmm3 = arg2[8];
            zmm1_2 = zmm1_2 - zmm4_1;
            zmm0_2 = zmm0_2 - zmm3;
            zmm2_2 = zmm12_1;
            zmm2_2 = zmm2_2 - zmm15_1;
            zmm1_2 = zmm1_2 * zmm1_2;
            zmm2_2 = zmm2_2 * zmm2_2;
            zmm0_2 = zmm0_2 * zmm0_2;
            zmm2_2 = zmm2_2 + zmm1_2;
            zmm2_2 = zmm2_2 + zmm0_2;

            if (0f > zmm2_2)
            {
                zmm0_2 = sqrtf(zmm2_2);
                zmm4_1 = var_128_1;
                zmm3 = var_124_1;
            }
            else
                zmm0_2 = _mm_sqrt_ss(0, zmm2_2);

            if (zmm8_1 >= zmm0_2)
                goto label_141fb78b1;

            zmm14_1 = arg2[9];
            zmm0_2 = zmm3;
            zmm0_2 = zmm0_2 - arg2[0xb];
            zmm1_2 = zmm4_1;
            zmm2_2 = zmm15_1;
            zmm2_2 = zmm2_2 - arg2[0xa];
            zmm1_2 = zmm1_2 - zmm14_1;
            zmm0_2 = zmm0_2 * zmm0_2;
            zmm2_2 = zmm2_2 * zmm2_2;
            zmm1_2 = zmm1_2 * zmm1_2;
            zmm2_2 = zmm2_2 + zmm1_2;
            zmm2_2 = zmm2_2 + zmm0_2;

            if (0f > zmm2_2)
            {
                zmm0_2 = sqrtf(zmm2_2);
                zmm4_1 = var_128_1;
            }
            else
                zmm0_2 = _mm_sqrt_ss(0, zmm2_2);

            if (zmm8_1 >= zmm0_2 || rsi_1)
                goto label_141fb78b1;

            zmm9_1 = 0x3f000000;
            zmm1_2 = zmm11_1;
            zmm11_1 = zmm11_1 + zmm4_1;
            zmm3 = zmm12_1;
            zmm5_1 = zmm13_1;
            zmm1_2 = zmm1_2 + zmm10;
            zmm10 = arg2[8];
            zmm12_1 = zmm12_1 + zmm15_1;
            zmm13_1 = zmm13_1 + zmm10;
            zmm8_1 = zmm10;
            zmm8_1 = zmm8_1 + arg2[0xb];
            zmm11_1 = zmm11_1 * zmm9_1;
            zmm3 = zmm3 + zmm6_1;
            zmm6_1 = zmm4_1;
            zmm1_2 = zmm1_2 * zmm9_1;
            zmm12_1 = zmm12_1 * zmm9_1;
            zmm5_1 = zmm5_1 + zmm7_1;
            zmm4_1 = zmm11_1;
            zmm13_1 = zmm13_1 * zmm9_1;
            zmm4_1 = zmm4_1 + zmm1_2;
            zmm3 = zmm3 * zmm9_1;
            zmm2_2 = zmm12_1;
            zmm5_1 = zmm5_1 * zmm9_1;
            zmm8_1 = zmm8_1 * zmm9_1;
            zmm6_1 = zmm6_1 + zmm14_1;
            uint64_t var_114_1 = _mm_unpacklo_ps(zmm1_2, zmm3);
            zmm2_2 = zmm2_2 + zmm3;
            zmm1_2 = zmm13_1;
            zmm4_1 = zmm4_1 * zmm9_1;
            zmm13_1 = zmm13_1 + zmm8_1;
            int64_t var_144;
            *(&var_144 + 4) = zmm5_1;
            zmm1_2 = zmm1_2 + zmm5_1;
            int32_t var_10c_1 = *(&var_144 + 4);
            zmm7_1 = zmm15_1;
            zmm7_1 = zmm7_1 + arg2[0xa];
            zmm6_1 = zmm6_1 * zmm9_1;
            zmm13_1 = zmm13_1 * zmm9_1;
            zmm11_1 = zmm11_1 + zmm6_1;
            zmm7_1 = zmm7_1 * zmm9_1;
            zmm2_2 = zmm2_2 * zmm9_1;
            zmm12_1 = zmm12_1 + zmm7_1;
            uint64_t var_d8_1 = _mm_unpacklo_ps(zmm6_1, zmm7_1);
            uint64_t var_108_1 = _mm_unpacklo_ps(zmm4_1, zmm2_2);
            zmm11_1 = zmm11_1 * zmm9_1;
            zmm12_1 = zmm12_1 * zmm9_1;
            zmm0_2 = zmm11_1;
            zmm1_2 = zmm1_2 * zmm9_1;
            zmm11_1 = zmm11_1 + zmm4_1;
            *(&var_144 + 4) = zmm8_1;
            zmm0_2 = _mm_unpacklo_ps(zmm0_2, zmm12_1);
            zmm12_1 = zmm12_1 + zmm2_2;
            int32_t var_d0_1 = *(&var_144 + 4);
            uint64_t var_e4_1 = zmm0_2;
            *(&var_144 + 4) = zmm1_2;
            int32_t rax_4 = *(&var_144 + 4);
            *(&var_144 + 4) = zmm13_1;
            zmm13_1 = zmm13_1 + zmm1_2;
            int32_t var_100_1 = rax_4;
            zmm11_1 = zmm11_1 * zmm9_1;
            int32_t var_dc_1 = *(&var_144 + 4);
            zmm12_1 = zmm12_1 * zmm9_1;
            zmm13_1 = zmm13_1 * zmm9_1;
            zmm0_2 = _mm_unpacklo_ps(zmm11_1, zmm12_1);
            uint64_t var_f0 = zmm0_2;
            uint64_t var_fc_1 = zmm0_2;
            *(&var_144 + 4) = zmm13_1;
            int32_t rax_6 = *(&var_144 + 4);
            uint64_t var_120 = *arg2;
            int32_t var_e8_1 = rax_6;
            int32_t var_f4_1 = rax_6;
            int32_t var_118_1 = arg2[2];
            int32_t var_c4_1 = arg2[0xb];
            uint64_t var_cc_1 = *(arg2 + 0x24);
            sub_141fb71d0(arg1, &var_120, arg3, arg4);
            result = sub_141fb71d0(arg1, &var_f0, arg3, arg4);
        }
    }
    else
    {
        uint64_t zmm1_1 = arg2[1];
        float temp0_1 = arg2[0xa];
        zmm1_1 - temp0_1;

        if (FCMP_UO(zmm1_1, temp0_1) || zmm1_1 != temp0_1)
            goto label_141fb72f7;

        float zmm2_1 = arg2[2];
        float temp1_1 = arg2[0xb];
        zmm2_1 - temp1_1;

        if (FCMP_UO(zmm2_1, temp1_1) || zmm2_1 != temp1_1)
            goto label_141fb72f7;

        uint128_t* r9 = arg3[1];
        int64_t rax;
        int64_t rdx;
        rdx = HIGHQ(0x2aaaaaaaaaaaaaab * (r9 - *arg3));
        rax = LOWQ(0x2aaaaaaaaaaaaaab * (r9 - *arg3));
        int64_t rdx_1 = rdx >> 2;
        result = rdx_1 >> 0x3f;

        if (rdx_1 == -(result))
        {
        label_141fb729b:
            result = arg2[2];
            uint64_t var_144_1 = *arg2;
            var_148 = 0;
            int32_t var_13c_1 = result;
            int32_t var_134_1 = 0;

            if (r9 == arg3[2])
                return sub_14023b5a0(arg3, r9, &var_148);

            *r9 = var_148;
            r9[1] = arg4;
            arg3[1] += 0x18;
        }
        else
        {
            uint128_t zmm0_1 = *(r9 - 0x14);
            zmm0_1 - zmm10;

            if (FCMP_UO(zmm0_1, zmm10) || zmm0_1 != zmm10)
                goto label_141fb729b;

            zmm0_1 = r9[-1];
            zmm0_1 - zmm1_1;

            if (FCMP_UO(zmm0_1, zmm1_1) || zmm0_1 != zmm1_1)
                goto label_141fb729b;

            zmm0_1 = *(r9 - 0xc);
            zmm0_1 - zmm2_1;

            if (FCMP_UO(zmm0_1, zmm2_1) || !(zmm0_1 == zmm2_1))
                goto label_141fb729b;
        }
    }
    return result;
}
````
