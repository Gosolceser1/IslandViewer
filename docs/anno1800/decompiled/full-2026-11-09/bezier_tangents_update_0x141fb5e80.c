/* Anno 1800 0x141fb5e80 bezier_tangents_update — CONFIRMED: Closed +0x2c, 0x3C stride, TangentScale +0x20, sqrtss/sqrtf; called only by the tessellator | Binary Ninja HLIL via MCP (all pages) (333 insns); see the doc that cites this file. */
---
tool: "bn_function_decompile"
function: "0x141fb5e80"
arch: "x86_64"
name: "sub_141fb5e80"
platform: "windows-x86_64"
language: "Pseudo C"
offset: 0
limit: 1000
count: 298
total: 298
nextOffset: null
truncated: false
needsUpdate: false
---

````bn-pseudoc
  uint32_t sub_141fb5e80(void* arg1, int32_t arg2)

{
    int64_t rsi = *(arg1 + 8);
    int64_t r8_1 = *(arg1 + 0x10) - rsi;
    int64_t r9 = arg2;
    int64_t rax;
    int64_t rdx;
    rdx = HIGHQ(-0x7777777777777777 * r8_1);
    rax = LOWQ(-0x7777777777777777 * r8_1);
    uint32_t result = (r8_1 + rdx) >> 5 >> 0x3f;
    int32_t r10_2 = r8_1 / 0x3c;

    if (r9 >= 0 && r9 < r10_2)
    {
        int32_t rdx_1 = -1;
        int32_t rcx = -1;

        if (r9 > 0)
        {
            rdx_1 = r9 - 1;

            if (r9 < r10_2 - 1)
                rcx = r9 + 1;
            else
            {
                char rax_3 = *(arg1 + 0x2c);
                int64_t rax_4;
                rax_4 = -(rax_3);
                rcx = -((0xffffffff + 1)) - 1;
            }
        }
        else if (r9 < r10_2 - 1)
        {
            if (*(arg1 + 0x2c))
                rdx_1 = r10_2 - 1;

            rcx = r9 + 1;
        }

        int32_t* rbx_2 = r9 * 0x3c + rsi;

        if (rdx_1 != 0xffffffff)
        {
            int32_t* rdi_2 = rdx_1 * 0x3c + rsi;

            if (rcx == 0xffffffff)
            {
                float zmm6_2[0x4] = *rbx_2;
                int32_t zmm3_2 = *(arg1 + 0x20);
                float zmm4_1 = rbx_2[2];
                float zmm0_2[0x4] = rdi_2[2];
                float zmm2_1[0x4] = *rdi_2;
                zmm0_2[0] = zmm0_2[0] - zmm4_1;
                int64_t zmm5_1 = rbx_2[1];
                zmm2_1[0] = zmm2_1[0] - zmm6_2[0];
                uint64_t zmm1_1 = rdi_2[1];
                zmm1_1 = zmm1_1 - zmm5_1;
                zmm0_2[0] = zmm0_2[0] * zmm3_2;
                zmm2_1[0] = zmm2_1[0] * zmm3_2;
                zmm1_1 = zmm1_1 * zmm3_2;
                *(rbx_2 + 0xc) = _mm_unpacklo_ps(zmm2_1, zmm1_1);
                rbx_2[5] = zmm0_2;
                zmm0_2 = *(arg1 + 0x20);
                zmm6_2[0] = zmm6_2[0] - *rdi_2;
                zmm5_1 = zmm5_1 - rdi_2[1];
                zmm6_2[0] = zmm6_2[0] * zmm0_2[0];
                zmm5_1 = zmm5_1 * zmm0_2[0];
                result = (zmm4_1 - rdi_2[2]) * zmm0_2[0];
                *(rbx_2 + 0x18) = _mm_unpacklo_ps(zmm6_2, zmm5_1);
                rbx_2[8] = result;
            }
            else
            {
                uint128_t result_14 = *rbx_2;
                uint128_t result_10 = rbx_2[1];
                uint128_t result_11 = rbx_2[2];
                float zmm14_1 = *(arg1 + 0x20);
                int32_t* rbp_2 = rcx * 0x3c + rsi;
                float result_4[0x4] = rbp_2[2];
                uint128_t result_2 = *rbp_2;
                result_4[0] = result_4[0] - result_11;
                uint128_t result_6 = rbp_2[1];
                result_2 = result_2 - result_14;
                result_6 = result_6 - result_10;
                result_4[0] = result_4[0] * result_4[0];
                result_6 = result_6 * result_6;
                result_2 = result_2 * result_2;
                result_6 = result_6 + result_2;
                result_6 = result_6 + result_4[0];
                int32_t zmm9_1;

                if (0f > result_6)
                    zmm9_1 = sqrtf(result_6[0]);
                else
                    zmm9_1 = _mm_sqrt_ss(0, result_6);

                uint128_t result_13 = *rdi_2;
                uint128_t result_8 = rdi_2[1];
                result_13 = result_13 - result_14;
                uint128_t result_9 = rdi_2[2];
                result_8 = result_8 - result_10;
                result_9 = result_9 - result_11;
                zmm9_1 = zmm9_1 * zmm14_1;
                result_4 = result_13;
                result_4[0] = result_4[0] * result_13;
                result_6 = result_8;
                result_6 = result_6 * result_8;
                result_2 = result_9;
                result_2 = result_2 * result_9;
                result_6 = result_6 + result_4[0];
                result_6 = result_6 + result_2;
                uint128_t result_3;

                if (0f > result_6)
                {
                    uint128_t result_5;
                    result_5 = sqrtf(result_6[0]);
                    result_3 = result_5;
                }
                else
                    result_3 = _mm_sqrt_ss(0, result_6);

                result_6 = result_14;
                result_3 = result_3 * zmm14_1;
                result_6 = result_6 - *rbp_2;
                result_4 = result_11;
                result_4[0] = result_4[0] - rbp_2[2];
                result_2 = result_10;
                result_2 = result_2 - rbp_2[1];
                result_6 = result_6 + result_13;
                result_4[0] = result_4[0] + result_9;
                result_2 = result_2 + result_8;
                int32_t result_12 = result_4;
                result_4 = result_6;
                result_6 = result_10;
                result_4 = _mm_unpacklo_ps(result_4, result_2);
                result_2 = result_11;
                *(rbx_2 + 0xc) = result_4;
                rbx_2[5] = result_12;
                result_6 = result_6 - rdi_2[1];
                result_4 = rbp_2[1];
                uint128_t zmm3_1 = *rbp_2;
                result_4[0] = result_4[0] - result_10;
                result_2 = result_2 - rdi_2[2];
                zmm3_1 = zmm3_1 - result_14;
                result_14 = result_14 - *rdi_2;
                result_6 = result_6 + result_4[0];
                result_4 = rbp_2[2];
                result_4[0] = result_4[0] - result_11;
                zmm3_1 = zmm3_1 + result_14;
                result_2 = result_2 + result_4[0];
                *(rbx_2 + 0x18) = _mm_unpacklo_ps(zmm3_1, result_6);
                result = result_2;
                rbx_2[8] = result;
                result_9 = rbx_2[4];
                result_14 = rbx_2[3];
                result_4 = result_9;
                result_10 = rbx_2[5];
                result_6 = result_14;
                result_6 = result_6 * result_14;
                result_2 = result_10;
                result_4[0] = result_4[0] * result_9;
                result_2 = result_2 * result_10;
                result_6 = result_6 + result_4[0];
                result_6 = result_6 + result_2;

                if (0f > result_6)
                    result = sqrtf(result_6[0]);
                else
                    result_4 = _mm_sqrt_ss(0, result_6);

                result_8 = 0x3f800000;
                result_13 = {0};

                if (!(result_4[0] <= result_3))
                {
                    if (result_4[0] <= result_13)
                    {
                        result_4 = {0};
                        result_6 = {0};
                        result_2 = {0};
                    }
                    else
                    {
                        result_2 = result_8;
                        result_2 = result_2 / result_4[0];
                        result_4 = result_2;
                        result_6 = result_2;
                        result_4[0] = result_4[0] * result_14;
                        result_6 = result_6 * result_9;
                        result_2 = result_2 * result_10;
                    }

                    result_4[0] = result_4[0] * result_3;
                    result_6 = result_6 * result_3;
                    result_2 = result_2 * result_3;
                    *(rbx_2 + 0xc) = _mm_unpacklo_ps(result_4, result_6);
                    result = result_2;
                    rbx_2[5] = result;
                }

                result_9 = rbx_2[7];
                result_14 = rbx_2[6];
                result_4 = result_9;
                result_3 = rbx_2[8];
                result_6 = result_14;
                result_2 = result_3;
                result_6 = result_6 * result_14;
                result_4[0] = result_4[0] * result_9;
                result_2 = result_2 * result_3;
                result_6 = result_6 + result_4[0];
                result_6 = result_6 + result_2;

                if (0f > result_6)
                    result = sqrtf(result_6[0]);
                else
                    result_4 = _mm_sqrt_ss(0, result_6);

                if (!(result_4[0] <= zmm9_1))
                {
                    if (result_4[0] <= result_13)
                    {
                        result_2 = {0};
                        result_3 = {0};
                    }
                    else
                    {
                        result_8 = result_8 / result_4[0];
                        result_13 = result_8;
                        result_3 = result_3 * result_8;
                        result_2 = result_8;
                        result_13 = result_13 * result_14;
                        result_2 = result_2 * result_9;
                    }

                    result_13 = result_13 * zmm9_1;
                    result_2 = result_2 * zmm9_1;
                    result_3 = result_3 * zmm9_1;
                    *(rbx_2 + 0x18) = _mm_unpacklo_ps(result_13, result_2);
                    result = result_3;
                    rbx_2[8] = result;
                }
            }
        }
        else if (rcx == 0xffffffff)
        {
            int32_t var_a0_8 = 0;
            *(rbx_2 + 0xc) = _mm_unpacklo_ps({0}, 0);
            int64_t zmm0_3 = _mm_unpacklo_ps({0}, 0);
            rbx_2[5] = 0;
            int32_t var_a0_9 = 0;
            result = 0;
            *(rbx_2 + 0x18) = zmm0_3;
            rbx_2[8] = 0;
        }
        else
        {
            uint128_t zmm3_3 = *(arg1 + 0x20);
            uint128_t result_7 = rbx_2[2];
            uint128_t zmm4_2 = *rbx_2;
            float result_1[0x4] = result_7;
            uint64_t zmm5_2 = rbx_2[1];
            float zmm2_2[0x4] = zmm4_2;
            uint64_t zmm1_2 = zmm5_2;
            int32_t* rcx_4 = rcx * 0x3c + rsi;
            result_1[0] = result_1[0] - rcx_4[2];
            zmm1_2 = zmm1_2 - rcx_4[1];
            zmm2_2[0] = zmm2_2[0] - *rcx_4;
            result_1[0] = result_1[0] * zmm3_3;
            zmm1_2 = zmm1_2 * zmm3_3;
            zmm2_2[0] = zmm2_2[0] * zmm3_3;
            *(rbx_2 + 0xc) = _mm_unpacklo_ps(zmm2_2, zmm1_2);
            rbx_2[5] = result_1;
            zmm2_2 = *(arg1 + 0x20);
            result_1 = rcx_4[2];
            zmm3_3 = *rcx_4;
            result_1[0] = result_1[0] - result_7;
            zmm1_2 = rcx_4[1];
            zmm3_3 = zmm3_3 - zmm4_2;
            zmm1_2 = zmm1_2 - zmm5_2;
            result_1[0] = result_1[0] * zmm2_2[0];
            zmm3_3 = zmm3_3 * zmm2_2[0];
            result = result_1;
            zmm1_2 = zmm1_2 * zmm2_2[0];
            *(rbx_2 + 0x18) = _mm_unpacklo_ps(zmm3_3, zmm1_2);
            rbx_2[8] = result;
        }

        int128_t zmm6;
        int512_t zmm6_1;
        zmm6_1 = zmm6;
    }

    return result;
}
````
