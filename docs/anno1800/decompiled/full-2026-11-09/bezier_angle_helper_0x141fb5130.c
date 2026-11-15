/* Anno 1800 0x141fb5130 bezier_angle_helper — OBSERVED: acos, sqrt x8 | Binary Ninja HLIL via MCP (all pages) (185 insns); see the doc that cites this file. */
---
tool: "bn_function_decompile"
function: "0x141fb5130"
arch: "x86_64"
name: "sub_141fb5130"
platform: "windows-x86_64"
language: "Pseudo C"
offset: 0
limit: 1000
count: 164
total: 164
nextOffset: null
truncated: false
needsUpdate: false
---

````bn-pseudoc
  int64_t sub_141fb5130(int64_t arg1, int64_t arg2, uint32_t arg3[0x4] @ zmm2, double arg4, uint32_t arg5[0x4] @ zmm0, uint32_t arg6[0x4] @ zmm1, double* arg7)

{
    uint128_t zmm5 = 0x7fffffffffffffff;
    uint32_t temp0[0x4] = _mm_and_ps(arg5, zmm5);
    uint32_t zmm6[0x4] = arg6;
    uint32_t zmm7[0x4] = arg3;
    uint128_t zmm2 = 0x3ee4f8b588e368f1;
    double zmm11 = arg5[0];

    if (!(zmm2 <= temp0[0]))
    {
        if (zmm2 <= _mm_and_ps(arg6, zmm5)[0])
        {
            uint32_t zmm0[0x4] = zmm6;
            zmm0[0] = zmm0[0] + zmm6[0];
            zmm7[0] = zmm7[0] / zmm0[0];
            uint32_t zmm1[0x4] = zmm7;
            zmm1[0] = zmm1[0] * zmm7[0];
            zmm1[0] = zmm1[0] - arg4 / zmm6[0];

            if (!(-0x411b074a771c970f[0] > zmm1[0]))
            {
                zmm6 = zmm7 ^ *data_14550f8a0;

                if (!(zmm2 <= zmm1[0]))
                {
                    *arg7 = zmm6;
                    return 1;
                }

                if (0.0 > zmm1[0])
                    zmm0 = sqrt(zmm1[0], arg2, zmm2);
                else
                    zmm0 = _mm_sqrt_sd(0, zmm1[0]);

                int64_t* rax_3 = arg7;
                zmm6[0] = zmm6[0] - zmm0[0];
                zmm1 = zmm0;
                zmm1[0] = zmm1[0] - zmm7[0];
                rax_3[1] = zmm6;
                *rax_3 = zmm1;
                return 2;
            }
        }
        else if (zmm2 <= _mm_and_ps(zmm7, zmm5)[0])
        {
            *arg7 = (arg4 ^ *data_14550f8a0) / zmm7[0];
            return 1;
        }

        return 0;
    }

    zmm6[0] = zmm6[0] / zmm11;
    uint32_t zmm8_1[0x4] = zmm6;
    zmm7[0] = zmm7[0] / zmm11;
    zmm8_1[0] = zmm8_1[0] * zmm6[0];
    uint128_t zmm0_1 = zmm7;
    uint128_t zmm9_1 = zmm6;
    zmm9_1 = zmm9_1 + zmm6[0];
    double zmm10_1 = 3.0;
    zmm0_1 = zmm0_1 * zmm10_1;
    zmm9_1 = zmm9_1 * zmm6[0];
    zmm8_1[0] = zmm8_1[0] - zmm0_1;
    zmm0_1 = zmm6;
    zmm0_1 = zmm0_1 * 9.0;
    zmm9_1 = zmm9_1 * zmm6[0];
    zmm8_1[0] = zmm8_1[0] / 9.0;
    zmm0_1 = zmm0_1 * zmm7[0];
    double zmm1_1[0x2] = zmm8_1;
    zmm1_1[0] = zmm1_1[0] * zmm8_1[0];
    zmm9_1 = zmm9_1 - zmm0_1;
    zmm1_1[0] = zmm1_1[0] * zmm8_1[0];
    zmm9_1 = zmm9_1 + arg4 / zmm11 * 27.0;
    zmm9_1 = zmm9_1 / 54.0;
    zmm2 = zmm9_1;
    zmm2 = zmm2 * zmm9_1;
    zmm2 = zmm2 - zmm1_1[0];

    if (0.0 < zmm2)
    {
        uint32_t temp0_8[0x4] = _mm_and_ps(zmm9_1, zmm5);

        if (0.0 > zmm2)
            arg1 = sqrt(zmm2, arg2, zmm2);
        else
            zmm0_1 = _mm_sqrt_sd(0, zmm2);

        zmm0_1 = zmm0_1 + temp0_8[0];
        int64_t zmm0_11;
        double zmm6_6;
        zmm0_11 = sub_1443fce20(arg1, 0x3fd5555555555555, zmm0_1, zmm6, temp0_8);
        zmm8_1[0] = zmm8_1[0] / zmm0_11;
        int32_t rax_4 = -1;
        zmm8_1[0] = zmm8_1[0] + zmm0_11;

        if (0.0 > zmm9_1)
            rax_4 = 1;

        zmm8_1[0] = zmm8_1[0] * rax_4;
        zmm8_1[0] = zmm8_1[0] - zmm6_6 / zmm10_1;
        *arg7 = zmm8_1;
        return 1;
    }

    if (0.0 > zmm1_1[0])
        arg2 = sqrt(zmm1_1, arg2, zmm2);
    else
        zmm0_1 = _mm_sqrt_sd(0, zmm1_1[0]);

    zmm9_1 = zmm9_1 / zmm0_1;
    int64_t rdx;
    uint128_t zmm0_2;
    uint64_t zmm2_1[0x2];
    int64_t zmm6_1;
    rdx = acos(_mm_max_sd(-0x4010000000000000, _mm_min_sd(0x3ff0000000000000[0], zmm9_1)[0]), arg2,
        zmm2, zmm6);
    zmm9_1 = zmm0_2;

    if (0.0 > zmm8_1[0])
    {
        rdx = sqrt(zmm8_1[0], rdx, zmm2_1[0]);
        zmm7 = zmm0_2;
    }
    else
        zmm7 = _mm_sqrt_sd(0, zmm8_1[0]);

    zmm7[0] = zmm7[0] * -2.0;
    uint128_t zmm0_4 = zmm9_1;
    zmm0_4 = zmm0_4 / zmm10_1;
    int512_t zmm6_2;
    zmm6_2 = zmm6_1 / zmm10_1;
    int64_t rdx_1;
    int64_t zmm0_5;
    uint64_t zmm2_2[0x2];
    int64_t zmm6_3;
    zmm0_5 = sub_14499bc30(zmm0_4, rdx, zmm2_1);
    uint128_t zmm0_6;
    zmm0_6 = zmm0_5 * zmm7[0];
    zmm0_6 = zmm0_6 - zmm6_3;
    *arg7 = zmm0_6;
    zmm0_6 = zmm9_1;
    zmm0_6 = zmm0_6 + 6.2831854820251465;
    zmm0_6 = zmm0_6 / zmm10_1;
    int64_t rdx_2;
    int64_t zmm0_7;
    uint64_t zmm2_3[0x2];
    int64_t zmm6_4;
    zmm0_7 = sub_14499bc30(zmm0_6, rdx_1, zmm2_2);
    zmm9_1 = zmm9_1 + 12.566370964050293;
    uint128_t zmm0_8;
    zmm0_8 = zmm0_7 * zmm7[0];
    zmm9_1 = zmm9_1 / zmm10_1;
    zmm0_8 = zmm0_8 - zmm6_4;
    arg7[1] = zmm0_8;
    double zmm0_9;
    double zmm6_5;
    zmm0_9 = sub_14499bc30(zmm9_1, rdx_2, zmm2_3);
    arg7[2] = zmm0_9 * zmm7[0] - zmm6_5;
    return 3;
}
````
