/* Anno 117 0x142280350 bezier_u0_bracket_fetch — CONFIRMED: segment lookups 0x14227f8c0/0x14227f970, then copies [point+0x30] 8 B + [point+0x38] 4 B of the two bracketing points (imul 0x3c) | Binary Ninja HLIL via MCP (all pages) (232 insns); see the doc that cites this file. */
---
tool: "bn_function_decompile"
function: "0x142280350"
arch: "x86_64"
name: "sub_142280350"
platform: "windows-x86_64"
language: "Pseudo C"
offset: 0
limit: 1000
count: 238
total: 238
nextOffset: null
truncated: false
needsUpdate: false
---

````bn-pseudoc
  int256_t* sub_142280350(void* arg1, float arg2[0x4] @ zmm1, int256_t* arg3, int256_t* arg4, int32_t arg5[0x4] @ zmm6, int128_t arg6 @ zmm7, int32_t* arg7)

{
    int32_t var_28[0x4] = arg5;
    int32_t zmm6[0x4] = __vxorps_xmmdq_xmmdq_xmmdq(arg5, arg5);
    __vcomiss_xmmd_xmmd(arg2[0], zmm6[0]);
    float zmm2[0x4] = arg2;
    int64_t __saved_rdi;
    int256_t zmm0;

    if (&__saved_rdi < 0x50)
    {
        zmm0 = __vmaxss_xmmdq_xmmdq_xmmd(zmm6, arg2[0]);
        zmm2 = __vminss_xmmdq_xmmdq_xmmd(zmm0, 1f);
    }
    else
    {
        __vcomiss_xmmd_xmmd(1f, arg2[0]);

        if (&__saved_rdi < 0x50)
        {
            zmm0 = __vmaxss_xmmdq_xmmdq_xmmd(zmm6, arg2[0]);
            zmm2 = __vminss_xmmdq_xmmdq_xmmd(zmm0, 1f);
        }
    }

    int64_t rax;
    int64_t rdx;
    rdx = HIGHQ(0x2aaaaaaaaaaaaaab * (*(arg1 + 0x40) - *(arg1 + 0x38)));
    rax = LOWQ(0x2aaaaaaaaaaaaaab * (*(arg1 + 0x40) - *(arg1 + 0x38)));
    int64_t rbp_1 = rdx >> 2;
    int32_t rbp_2 = rbp_1 + (rbp_1 >> 0x3f);
    int256_t* result = *(arg1 + 8);

    if (result == *(arg1 + 0x10) || rbp_2 <= 0)
        result = 0;
    else
    {
        if (rbp_2 == 1)
        {
            zmm0 = *result;
            *arg3 = zmm0;
            arg3[1] = result[1];
            zmm0 = __vmovsd_xmmdq_memq(*(result + 0x30));
            *(arg3 + 0x30) = _mm256_cvtsd_f64(zmm0);
            *(arg3 + 0x38) = *(result + 0x38);
            int256_t* rax_4 = *(arg1 + 8);
            zmm0 = *rax_4;
            *arg4 = zmm0;
            arg4[1] = rax_4[1];
            zmm0 = __vmovsd_xmmdq_memq(*(rax_4 + 0x30));
            *(arg4 + 0x30) = _mm256_cvtsd_f64(zmm0);
            *(arg4 + 0x38) = *(rax_4 + 0x38);
            *arg7 = 0;
        }

        int32_t zmm7[0x4] = zmm2 * *(arg1 + 0x68);
        _mm256_zeroupper();
        uint64_t rax_6 = j_sub_14a3cee00(arg1, zmm7[0]);
        int32_t zmm1_1[0x4] = zmm7;
        float (* rax_7)[0x4] = j_sub_14a3cfcb0(arg1, zmm1_1[0]);
        float r8 = 0f;
        float rdx_1 = 0f;
        bool cond:2_1 = rax_6 > 0;
        bool cond:3_1 = rax_6 <= 0;

        if (rax_6)
        {
            cond:2_1 = rax_7 > 0;
            cond:3_1 = rax_7 <= 0;
        }

        float128 zmm3_1;

        if (rax_6 && rax_7)
        {
            zmm0 = *rax_6;
            zmm2 = *rax_7;
            zmm0 - zmm2[0];

            if (FCMP_UO(zmm0, zmm2[0]) || !(zmm0 == zmm2[0]))
            {
                zmm1_1 = zmm7 - zmm0;
                zmm0 = zmm2 - zmm0;
                zmm6 = zmm1_1 / zmm0;
            }

            r8 = *(rax_6 + 0x10);
            rdx_1 = rax_7[1][0];
            zmm3_1 = *(rax_6 + 0x14);
            zmm2 = (*rax_7)[5];
            goto label_1422804e8;
        }

        int32_t* rcx_4 = *(arg1 + 0x38);
        zmm0 = *rcx_4;
        __vcomiss_xmmd_xmmd(zmm0, zmm7[0]);

        if (cond:2_1)
        {
        label_142280655:
            int256_t* rcx_11 = r8 * 0x3c;
            int64_t rax_27 = *(arg1 + 8);
            zmm0 = *(rcx_11 + rax_27);
            *arg3 = zmm0;
            arg3[1] = *(rcx_11 + rax_27 + 0x20);
            zmm0 = __vmovsd_xmmdq_memq(*(rcx_11 + rax_27 + 0x30));
            *(arg3 + 0x30) = _mm256_cvtsd_f64(zmm0);
            *(arg3 + 0x38) = *(rcx_11 + rax_27 + 0x38);
            int256_t* rcx_12 = rdx_1 * 0x3c;
            int64_t rax_30 = *(arg1 + 8);
            zmm0 = *(rcx_12 + rax_30);
            *arg4 = zmm0;
            arg4[1] = *(rcx_12 + rax_30 + 0x20);
            zmm0 = __vmovsd_xmmdq_memq(*(rcx_12 + rax_30 + 0x30));
            *(arg4 + 0x30) = _mm256_cvtsd_f64(zmm0);
            result = *(rcx_12 + rax_30 + 0x38);
            *(arg4 + 0x38) = result;
            result = 1;
            *arg7 = 0;
        }
        else
        {
            int64_t r9 = rbp_2 * 3;
            __vcomiss_xmmd_memd(zmm7[0], rcx_4[r9 * 2 - 6]);

            if (cond:3_1)
                goto label_142280655;

            r8 = rcx_4[r9 * 2 - 2];
            zmm3_1 = rcx_4[r9 * 2 - 1];

            if (*(arg1 + 0x2c))
            {
                rdx_1 = rcx_4[4];
                zmm2 = rcx_4[5];
            label_1422804e8:

                if (r8 != rdx_1)
                    goto label_14228050c;

                goto label_1422804f6;
            }

            rdx_1 = r8;
            zmm2 = zmm3_1;
        label_1422804f6:
            zmm3_1 - zmm2[0];

            if (!FCMP_UO(zmm3_1, zmm2[0]) && zmm3_1 == zmm2[0])
                goto label_142280655;

        label_14228050c:
            zmm0 = __vxorps_xmmdq_xmmdq_xmmdq(zmm0, zmm0);
            zmm0 = zmm0;
            zmm0 = r8;
            zmm1_1 = __vxorps_xmmdq_xmmdq_xmmdq(zmm1_1, zmm1_1);
            zmm1_1[0] = rdx_1;
            float zmm5_1 = zmm0 + zmm3_1;
            int128_t zmm4_1 = zmm1_1 + zmm2[0];

            if (rdx_1 < r8)
            {
            label_142280539:
                int64_t rcx_6 = *(arg1 + 0x10) - *(arg1 + 8);
                zmm0 = __vxorps_xmmdq_xmmdq_xmmdq(zmm0, zmm0);
                int64_t rdx_5 = rcx_6 / 0x3c;

                if (rcx_6 / 0x3c < 0)
                {
                    zmm0 = zmm0;
                    zmm0 = rdx_5 >> 1 | (rdx_5 & 1);
                    zmm0 = zmm0 + zmm0;
                }
                else
                {
                    zmm0 = zmm0;
                    zmm0 = rdx_5;
                }

                zmm0 = zmm0 - 1f;
                zmm4_1 = zmm4_1 + zmm0;
            }
            else if (rdx_1 == r8)
            {
                __vcomiss_xmmd_xmmd(zmm3_1, zmm2[0]);

                if (rdx_1 > r8)
                    goto label_142280539;
            }

            int64_t r10_1 = *(arg1 + 8);
            zmm0 = 0x3f800000 - zmm6[0];
            zmm2 = zmm0 * zmm5_1;
            zmm3_1 = zmm2 + (zmm4_1 * zmm6[0])[0];
            int64_t r8_3 = (*(arg1 + 0x10) - r10_1) / 0x3c;
            float temp0_11[0x4] =
                __vroundss_xmmdq_xmmdq_xmmd_immb(__vxorps_xmmdq_xmmdq_xmmdq(zmm2, zmm2), zmm3_1, 1);
            int32_t r9_1 = temp0_11[0];
            uint32_t temp1_1 = COMBINE(0, r9_1) % r8_3;
            int64_t rdx_10 = 0;
            uint32_t temp1_2 = COMBINE(rdx_10, r9_1 + 1) % r8_3;
            result = COMBINE(rdx_10, r9_1 + 1) / r8_3;

            if (temp1_1 < 0 || temp1_2 < 0)
                result = 0;
            else
            {
                int256_t* rax_22 = temp1_1 * 0x3c;
                zmm0 = *(rax_22 + r10_1);
                *arg3 = zmm0;
                arg3[1] = *(rax_22 + r10_1 + 0x20);
                zmm0 = __vmovsd_xmmdq_memq(*(rax_22 + r10_1 + 0x30));
                *(arg3 + 0x30) = _mm256_cvtsd_f64(zmm0);
                *(arg3 + 0x38) = *(rax_22 + r10_1 + 0x38);
                int256_t* rcx_10 = temp1_2 * 0x3c;
                int64_t rax_25 = *(arg1 + 8);
                zmm0 = *(rcx_10 + rax_25);
                *arg4 = zmm0;
                arg4[1] = *(rcx_10 + rax_25 + 0x20);
                zmm0 = __vmovsd_xmmdq_memq(*(rcx_10 + rax_25 + 0x30));
                *(arg4 + 0x30) = _mm256_cvtsd_f64(zmm0);
                result = *(rcx_10 + rax_25 + 0x38);
                *(arg4 + 0x38) = result;
                result = 1;
                zmm0 = zmm3_1 - temp0_11[0];
                *arg7 = zmm0;
            }
        }
    }

    _mm256_zeroupper();
    int512_t zmm7_1;
    zmm7_1 = arg6;
    return result;
}
````
