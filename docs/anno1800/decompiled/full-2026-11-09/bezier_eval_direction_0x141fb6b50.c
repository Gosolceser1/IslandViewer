/* Anno 1800 0x141fb6b50 bezier_eval_direction — INFERRED: +0x68, sqrt x6, Closed/TangentScale reads; 7 callers | Binary Ninja HLIL via MCP (all pages) (284 insns); see the doc that cites this file. */
---
tool: "bn_function_decompile"
function: "0x141fb6b50"
arch: "x86_64"
name: "sub_141fb6b50"
platform: "windows-x86_64"
language: "Pseudo C"
offset: 0
limit: 1000
count: 273
total: 273
nextOffset: null
truncated: false
needsUpdate: false
---

````bn-pseudoc
  int64_t* sub_141fb6b50(void* arg1, int64_t* arg2, float arg3, int128_t arg4 @ zmm6, int128_t arg5 @ zmm8)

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
        if (rsi_2 <= 0)
        {
        label_141fb6fe8:
            *arg2 = 0;
            result = arg2;
            arg2[1] = 0;
        }
        else
        {
            float zmm11 = arg3 * *(arg1 + 0x68);
            int32_t r9_1 = rsi_2 - 1;
            int32_t rcx;

            if (r9_1 != 1)
            {
                int32_t temp0_1;
                int32_t temp1_1;
                temp0_1 = HIGHD(r9_1);
                temp1_1 = LOWD(r9_1);
                int32_t rax_6 = (temp1_1 - temp0_1) >> 1;
                float temp2_1 = *(rdi + rax_6 * 0x18);
                zmm11 - temp2_1;

                if (zmm11 <= temp2_1)
                    r9_1 = rax_6;

                if (zmm11 <= temp2_1)
                    rax_6 = 0;

                int32_t arg_8;
                void arg_20;
                char rax_7 = sub_141fb7180(arg1, zmm11, rax_6, r9_1, &arg_8, &arg_20);
                rcx = arg_8;

                if (!rax_7)
                    rcx = -1;
            }
            else
                rcx = 0;

            float zmm1_1;

            if (rcx < rsi_2 - 2)
            {
            label_141fb6d7d:
                int64_t rcx_5 = rcx;
                int32_t* rsi_3 = rdi + rcx_5 * 0x18;
                int32_t* rbp_1 = rdi + (rcx_5 + 1) * 0x18;

                if (rcx < rsi_2 - 2)
                    rdi += (rcx + 2) * 0x18;

                float zmm9_1 = rbp_1[3] - rsi_3[3];
                uint64_t zmm13_1 = rbp_1[1];
                uint64_t zmm14_1 = rbp_1[2];
                uint64_t zmm7_2 = zmm13_1;
                zmm7_2 = zmm7_2 - rsi_3[1];
                uint64_t zmm8_1 = zmm14_1;
                zmm8_1 = zmm8_1 - rsi_3[2];
                uint64_t zmm0_2 = zmm7_2;
                zmm0_2 = zmm0_2 * zmm7_2;
                uint64_t zmm2_1 = zmm8_1;
                zmm2_1 = zmm2_1 * zmm8_1;
                zmm2_1 = zmm2_1 + zmm0_2;
                zmm2_1 = zmm2_1 + zmm9_1 * zmm9_1;

                if (0f > zmm2_1)
                    zmm0_2 = sqrtf(zmm2_1);
                else
                    zmm0_2 = _mm_sqrt_ss(0, zmm2_1);

                float zmm10_1 = 1f;
                float zmm6_1 = {0};

                if (zmm0_2 <= zmm6_1)
                {
                    zmm7_2 = {0};
                    zmm8_1 = {0};
                    zmm9_1 = {0};
                }
                else
                {
                    zmm1_1 = zmm10_1 / zmm0_2;
                    zmm7_2 = zmm7_2 * zmm1_1;
                    zmm8_1 = zmm8_1 * zmm1_1;
                    zmm9_1 = zmm9_1 * zmm1_1;
                }

                uint64_t zmm12_1 = *(rdi + 4);
                zmm12_1 = zmm12_1 - zmm13_1;
                zmm13_1 = *(rdi + 8);
                zmm13_1 = zmm13_1 - zmm14_1;
                int32_t var_b4_1 = zmm8_1;
                zmm14_1 = *(rdi + 0xc);
                zmm14_1 = zmm14_1 - rbp_1[3];
                zmm0_2 = zmm12_1;
                zmm0_2 = zmm0_2 * zmm12_1;
                zmm2_1 = zmm13_1;
                zmm2_1 = zmm2_1 * zmm13_1;
                zmm2_1 = zmm2_1 + zmm0_2;
                zmm2_1 = zmm2_1 + zmm14_1 * zmm14_1;

                if (0f > zmm2_1)
                    zmm0_2 = sqrtf(zmm2_1);
                else
                    zmm0_2 = _mm_sqrt_ss(0, zmm2_1);

                float zmm3_1;
                float zmm4_1;

                if (zmm0_2 <= zmm6_1)
                {
                    zmm3_1 = {0};
                    zmm4_1 = {0};
                    zmm1_1 = {0};
                }
                else
                {
                    zmm1_1 = zmm10_1 / zmm0_2;
                    zmm3_1 = zmm1_1 * zmm12_1;
                    zmm4_1 = zmm1_1 * zmm13_1;
                    zmm1_1 = zmm1_1 * zmm14_1;
                }

                zmm2_1 = *rbp_1;
                float zmm5_1 = *rsi_3;
                zmm0_2 = zmm2_1;
                zmm0_2 = zmm0_2 - zmm5_1;

                if (zmm0_2 <= zmm10_1)
                {
                    zmm5_1 - zmm2_1;

                    if (FCMP_UO(zmm5_1, zmm2_1) || !(zmm5_1 == zmm2_1))
                        zmm6_1 = (zmm11 - zmm5_1) / zmm0_2;

                label_141fb6f63:
                    zmm10_1 = zmm10_1 - zmm6_1;
                    zmm7_2 = zmm7_2 * zmm10_1;
                    zmm8_1 = zmm8_1 * zmm10_1;
                    zmm7_2 = zmm7_2 + zmm3_1 * zmm6_1;
                    zmm8_1 = zmm8_1 + zmm4_1 * zmm6_1;
                    *arg2 = zmm7_2;
                    *(arg2 + 4) = zmm8_1;
                    arg2[1] = zmm9_1 * zmm10_1 + zmm1_1 * zmm6_1;
                }
                else
                {
                    zmm0_2 = zmm2_1;
                    zmm0_2 = zmm0_2 - zmm11;

                    if (zmm0_2 <= zmm10_1)
                    {
                        zmm5_1 - zmm2_1;

                        if (FCMP_UO(zmm5_1, zmm2_1) || !(zmm5_1 == zmm2_1))
                        {
                            zmm2_1 = zmm2_1 - zmm10_1;
                            zmm6_1 = zmm11 - zmm2_1;
                        }

                        goto label_141fb6f63;
                    }

                    *arg2 = zmm7_2;
                    arg2[1] = zmm9_1;
                }

                result = arg2;
            }
            else
            {
                float zmm6;
                float zmm7_1;
                float zmm8;

                if (rcx >= rsi_2 - 1)
                {
                    if (rcx >= rsi_2)
                        goto label_141fb6fe8;

                    if (!*(arg1 + 0x2c))
                    {
                        int64_t rax_10 = rcx;
                        int64_t rcx_4 = rax_10 * 3;
                        int64_t rdx_5 = rax_10 * 3;
                        zmm6 = *(rdi + (rcx_4 << 3) + 4) - *(rdi + (rdx_5 << 3) - 0x14);
                        zmm7_1 = *(rdi + (rcx_4 << 3) + 8) - *(rdi + (rdx_5 << 3) - 0x10);
                        zmm8 = *(rdi + (rcx_4 << 3) + 0xc) - *(rdi + (rdx_5 << 3) - 0xc);
                    }
                    else
                    {
                        zmm6 = *(rdi + 0x1c) - *(rdi + 4);
                        zmm7_1 = *(rdi + 0x20) - *(rdi + 8);
                        zmm8 = *(rdi + 0x24) - *(rdi + 0xc);
                    }
                }
                else
                {
                    if (*(arg1 + 0x2c))
                        goto label_141fb6d7d;

                    int64_t rax_9 = rcx;
                    int64_t rcx_3 = rax_9 * 3;
                    int64_t rdx_4 = rax_9 * 3;
                    zmm6 = *(rdi + (rcx_3 << 3) + 0x1c) - *(rdi + (rdx_4 << 3) + 4);
                    zmm7_1 = *(rdi + (rcx_3 << 3) + 0x20) - *(rdi + (rdx_4 << 3) + 8);
                    zmm8 = *(rdi + (rcx_3 << 3) + 0x24) - *(rdi + (rdx_4 << 3) + 0xc);
                }

                float zmm2 = zmm7_1 * zmm7_1 + zmm6 * zmm6 + zmm8 * zmm8;
                float zmm0_1;

                if (0f > zmm2)
                    zmm0_1 = sqrtf(zmm2);
                else
                    zmm0_1 = _mm_sqrt_ss(0, zmm2);

                zmm2 = {0};

                if (zmm0_1 <= 0f)
                {
                    zmm0_1 = {0};
                    zmm1_1 = {0};
                }
                else
                {
                    zmm1_1 = 1f / zmm0_1;
                    zmm2 = zmm1_1 * zmm8;
                    zmm0_1 = zmm1_1 * zmm7_1;
                    zmm1_1 = zmm1_1 * zmm6;
                }

                *arg2 = zmm1_1;
                result = arg2;
                *(arg2 + 4) = zmm0_1;
                arg2[1] = zmm2;
            }
        }

        int128_t zmm7;
        int512_t zmm7_3;
        zmm7_3 = zmm7;
        int512_t zmm6_3;
        zmm6_3 = arg4;
        int512_t zmm8_3;
        zmm8_3 = arg5;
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
