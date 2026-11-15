/* Anno 1800 0x141fb8350 bezier_u0_bracket_fetch — CONFIRMED: lookups 0x141fb7000/0x141fb70c0, then copies [point+0x30] 8 B + [point+0x38] 4 B of the bracketing points (imul 0x3c); was listed as 'sampler' | Binary Ninja HLIL via MCP (all pages) (243 insns); see the doc that cites this file. */
---
tool: "bn_function_decompile"
function: "0x141fb8350"
arch: "x86_64"
name: "sub_141fb8350"
platform: "windows-x86_64"
language: "Pseudo C"
offset: 0
limit: 1000
count: 188
total: 188
nextOffset: null
truncated: false
needsUpdate: false
---

````bn-pseudoc
  float (*)[0x4] sub_141fb8350(void* arg1, float arg2[0x4] @ zmm1, float (* arg3)[0x4], float (* arg4)[0x4], uint32_t* arg5)

{
    int32_t zmm3 = {0};
    uint128_t zmm6 = 0x3f800000;
    float zmm2[0x4] = arg2;

    if (arg2[0] < 0f || !(zmm6 >= arg2[0]))
        zmm2 = _mm_min_ss(_mm_max_ss(0, arg2[0])[0], zmm6);

    int64_t rax;
    int64_t rdx;
    rdx = HIGHQ(0x2aaaaaaaaaaaaaab * (*(arg1 + 0x40) - *(arg1 + 0x38)));
    rax = LOWQ(0x2aaaaaaaaaaaaaab * (*(arg1 + 0x40) - *(arg1 + 0x38)));
    int64_t rbp_1 = rdx >> 2;
    int32_t rbp_2 = rbp_1 + (rbp_1 >> 0x3f);
    float (* result)[0x4] = *(arg1 + 8);

    if (result == *(arg1 + 0x10) || rbp_2 <= 0)
        result = 0;
    else
    {
        if (rbp_2 == 1)
        {
            *arg3 = *result;
            arg3[1] = result[1];
            arg3[2] = result[2];
            arg3[3][0] = result[3][0];
            (*arg3)[0xe] = (*result)[0xe];
            float (* rax_4)[0x4] = *(arg1 + 8);
            *arg4 = *rax_4;
            arg4[1] = rax_4[1];
            arg4[2] = rax_4[2];
            arg4[3][0] = rax_4[3][0];
            (*arg4)[0xe] = (*rax_4)[0xe];
            *arg5 = 0;
        }

        zmm2[0] = zmm2[0] * *(arg1 + 0x68);
        uint128_t zmm1_1 = zmm2;
        int32_t* rax_6 = sub_141fb7000(arg1, zmm1_1);
        int32_t* rax_7 = sub_141fb70c0(arg1, zmm1_1);
        int32_t rcx_4 = 0;
        int32_t rdx_1 = 0;
        float zmm0_1[0x4];

        if (rax_6 && rax_7)
        {
            zmm1_1 = *rax_6;
            zmm0_1 = *rax_7;
            zmm1_1 - zmm0_1[0];

            if (FCMP_UO(zmm1_1, zmm0_1[0]) || !(zmm1_1 == zmm0_1[0]))
            {
                zmm0_1[0] = zmm0_1[0] - zmm1_1;
                zmm3 = (zmm2[0] - zmm1_1) / zmm0_1[0];
            }

            rcx_4 = rax_6[4];
            rdx_1 = rax_7[4];
            zmm1_1 = rax_6[5];
            zmm0_1 = rax_7[5];
            goto label_141fb84dd;
        }

        int32_t* r8 = *(arg1 + 0x38);

        if ((*r8)[0] > zmm2[0])
        {
        label_141fb8652:
            float (* rcx_10)[0x4] = rcx_4 * 0x3c;
            int64_t rax_26 = *(arg1 + 8);
            *arg3 = *(rcx_10 + rax_26);
            arg3[1] = *(rcx_10 + rax_26 + 0x10);
            arg3[2] = *(rcx_10 + rax_26 + 0x20);
            arg3[3][0] = *(rcx_10 + rax_26 + 0x30);
            (*arg3)[0xe] = *(rcx_10 + rax_26 + 0x38);
            float (* rcx_11)[0x4] = rdx_1 * 0x3c;
            int64_t rax_29 = *(arg1 + 8);
            *arg4 = *(rcx_11 + rax_29);
            arg4[1] = *(rcx_11 + rax_29 + 0x10);
            arg4[2] = *(rcx_11 + rax_29 + 0x20);
            arg4[3][0] = *(rcx_11 + rax_29 + 0x30);
            result = *(rcx_11 + rax_29 + 0x38);
            (*arg4)[0xe] = result;
            result = 1;
            *arg5 = 0;
        }
        else
        {
            int64_t r9 = rbp_2 * 3;

            if (zmm2[0] <= r8[r9 * 2 - 6])
                goto label_141fb8652;

            rcx_4 = r8[r9 * 2 - 2];
            zmm1_1 = r8[r9 * 2 - 1];

            if (*(arg1 + 0x2c))
            {
                rdx_1 = r8[4];
                zmm0_1 = r8[5];
            label_141fb84dd:

                if (rcx_4 != rdx_1)
                    goto label_141fb8505;

                goto label_141fb84e8;
            }

            rdx_1 = rcx_4;
            zmm0_1 = zmm1_1;
        label_141fb84e8:
            zmm1_1 - zmm0_1[0];

            if (!FCMP_UO(zmm1_1, zmm0_1[0]) && zmm1_1 == zmm0_1[0])
                goto label_141fb8652;

        label_141fb8505:
            uint128_t zmm4_1 = _mm_cvtepi32_ps(rcx_4);
            zmm2 = _mm_cvtepi32_ps(rdx_1);
            zmm4_1 = zmm4_1 + zmm1_1;
            zmm2[0] = zmm2[0] + zmm0_1[0];
            int64_t rbp_3;

            if (rdx_1 < rcx_4 || (rdx_1 == rcx_4 && zmm1_1 > zmm0_1[0]))
            {
                rbp_3 = *(arg1 + 0x10);
                zmm0_1 = {0};
                int64_t rcx_6 = rbp_3 - *(arg1 + 8);
                int64_t rdx_5 = rcx_6 / 0x3c;

                if (rcx_6 / 0x3c < 0)
                {
                    zmm0_1[0] = rdx_5 >> 1 | (rdx_5 & 1);
                    zmm0_1[0] = zmm0_1[0] + zmm0_1[0];
                }
                else
                    zmm0_1[0] = rdx_5;

                zmm0_1[0] = zmm0_1[0] - zmm6;
                zmm2[0] = zmm2[0] + zmm0_1[0];
            }
            else
                rbp_3 = *(arg1 + 0x10);

            zmm6 = zmm6 - zmm3;
            zmm2[0] = zmm2[0] * zmm3;
            zmm6 = zmm6 * zmm4_1;
            zmm6 = zmm6 + zmm2[0];
            float zmm0_2[0x4] = floorf(zmm6[0]);
            int64_t r9_1 = *(arg1 + 8);
            int64_t r8_3 = (rbp_3 - r9_1) / 0x3c;
            int64_t rcx_7 = zmm0_2[0];
            uint32_t temp1_1 = COMBINE(0, rcx_7) % r8_3;
            int64_t rdx_10 = 0;
            uint32_t temp1_2 = COMBINE(rdx_10, rcx_7 + 1) % r8_3;
            result = COMBINE(rdx_10, rcx_7 + 1) / r8_3;

            if (temp1_1 < 0 || temp1_2 < 0)
                result = 0;
            else
            {
                zmm6 = zmm6 - zmm0_2[0];
                float (* rcx_8)[0x4] = temp1_1 * 0x3c;
                *arg3 = *(rcx_8 + r9_1);
                arg3[1] = *(rcx_8 + r9_1 + 0x10);
                arg3[2] = *(rcx_8 + r9_1 + 0x20);
                arg3[3][0] = *(rcx_8 + r9_1 + 0x30);
                (*arg3)[0xe] = *(rcx_8 + r9_1 + 0x38);
                float (* rcx_9)[0x4] = temp1_2 * 0x3c;
                int64_t rax_24 = *(arg1 + 8);
                *arg4 = *(rcx_9 + rax_24);
                arg4[1] = *(rcx_9 + rax_24 + 0x10);
                arg4[2] = *(rcx_9 + rax_24 + 0x20);
                arg4[3][0] = *(rcx_9 + rax_24 + 0x30);
                result = *(rcx_9 + rax_24 + 0x38);
                (*arg4)[0xe] = result;
                result = 1;
                *arg5 = zmm6;
            }
        }
    }

    return result;
}
````
