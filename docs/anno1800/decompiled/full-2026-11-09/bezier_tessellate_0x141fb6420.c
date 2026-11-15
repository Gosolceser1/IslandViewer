/* Anno 1800 0x141fb6420 bezier_tessellate — CONFIRMED: 24-byte approximation vector (add [r13+0x40],0x18), sqrt, reads +0x18 and next +0x3c; calls 0x141fb5e80 and 0x141fb71d0 | Binary Ninja HLIL via MCP (all pages) (362 insns); see the doc that cites this file. */
---
tool: "bn_function_decompile"
function: "0x141fb6420"
arch: "x86_64"
name: "sub_141fb6420"
platform: "windows-x86_64"
language: "Pseudo C"
offset: 0
limit: 1000
count: 281
total: 281
nextOffset: null
truncated: false
needsUpdate: false
---

````bn-pseudoc
  uint64_t sub_141fb6420(void* arg1, char arg2)

{
    int64_t r8;
    int64_t arg_18 = r8;
    int32_t rbx = 0;
    *(arg1 + 0x68) = 0;
    int64_t r8_2 = *(arg1 + 0x10) - *(arg1 + 8);
    int32_t arg_8 = 0;
    *(arg1 + 0x2c) = arg2;
    int32_t rsi_2 = r8_2 / 0x3c;
    uint128_t zmm6;
    float zmm7;

    if (rsi_2 > 0)
    {
        do
        {
            zmm6 = sub_141fb5e80(arg1, rbx);
            rbx += 1;
        } while (rbx < rsi_2);
    }

    int128_t* r9_1 = *(arg1 + 0x40);
    int128_t* r8_3 = *(arg1 + 0x38);
    int64_t rax_3;
    int64_t rdx_2;
    rdx_2 = HIGHQ(0x2aaaaaaaaaaaaaab * (r9_1 - r8_3));
    rax_3 = LOWQ(0x2aaaaaaaaaaaaaab * (r9_1 - r8_3));
    int64_t rdx_3 = rdx_2 >> 2;

    if (rdx_3 != -((rdx_3 >> 0x3f)))
    {
        *(arg1 + 0x40) = r8_3;
        r9_1 = r8_3;
    }

    int32_t var_88;

    if (rsi_2 != 1)
    {
        uint128_t var_48_1 = zmm6;
        uint128_t zmm6_1 = {0};

        if (!(*(arg1 + 0x24) <= zmm6_1))
        {
            int32_t i = 0;
            int64_t var_84;
            int64_t var_78;
            uint128_t zmm0_2;

            if (rsi_2 - 1 > 0)
            {
                int32_t* rbx_1 = nullptr;

                do
                {
                    int64_t rcx_4 = *(arg1 + 8);
                    var_88 = *(rbx_1 + rcx_4);
                    *(&var_84 + 4) = *(rbx_1 + rcx_4 + 8);
                    zmm0_2 = *(rbx_1 + rcx_4 + 0x18);
                    zmm0_2 = zmm0_2 + *(rbx_1 + rcx_4);
                    uint32_t var_7c_2 = zmm0_2;
                    var_78 = *(rbx_1 + rcx_4 + 0x1c) + *(rbx_1 + rcx_4 + 4);
                    *(&var_78 + 4) = *(rbx_1 + rcx_4 + 0x20) + *(rbx_1 + rcx_4 + 8);
                    zmm0_2 = *(rbx_1 + rcx_4 + 0x48);
                    zmm0_2 = zmm0_2 + *(rbx_1 + rcx_4 + 0x3c);
                    uint32_t var_70_1 = zmm0_2;
                    float var_68_1 = *(rbx_1 + rcx_4 + 0x50) + *(rbx_1 + rcx_4 + 0x44);
                    float var_6c_1 = *(rbx_1 + rcx_4 + 0x4c) + *(rbx_1 + rcx_4 + 0x40);
                    uint64_t var_64_1 = *(rbx_1 + rcx_4 + 0x3c);
                    int32_t var_5c_1 = *(rbx_1 + rcx_4 + 0x44);
                    zmm6_1 = sub_141fb71d0(arg1, &var_88, arg1 + 0x38, i);
                    i += 1;
                    rbx_1 = &rbx_1[0xf];
                } while (i < rsi_2 - 1);
            }

            if (*(arg1 + 0x2c))
            {
                int32_t* rdx_7 = *(arg1 + 8);
                var_88 = *(rsi_2 * 0x3c + rdx_7 - 0x3c);
                *(&var_84 + 4) = rdx_7[rsi_2 * 0xf - 0xd];
                zmm0_2 = rdx_7[rsi_2 * 0xf - 9];
                zmm0_2 = zmm0_2 + rdx_7[rsi_2 * 0xf - 0xf];
                uint32_t var_7c_3 = zmm0_2;
                var_78 = rdx_7[rsi_2 * 0xf - 8] + rdx_7[rsi_2 * 0xf - 0xe];
                *(&var_78 + 4) = rdx_7[rsi_2 * 0xf - 7] + rdx_7[rsi_2 * 0xf - 0xd];
                zmm0_2 = *rdx_7;
                zmm0_2 = zmm0_2 + rdx_7[3];
                uint32_t var_70_2 = zmm0_2;
                float var_68_2 = rdx_7[5] + rdx_7[2];
                float var_6c_2 = rdx_7[4] + rdx_7[1];
                uint64_t var_64_2 = *rdx_7;
                int32_t var_5c_2 = rdx_7[2];
                zmm6_1 = sub_141fb71d0(arg1, &var_88, arg1 + 0x38, rsi_2 - 1);
            }

            int64_t r10_1 = *(arg1 + 0x40);
            int32_t r8_7 = 0;
            int64_t r9_4 = *(arg1 + 0x38);
            int32_t i_1 = 0;
            uint128_t zmm2_3;

            if ((r10_1 - r9_4) / 0x18 > 0)
            {
                int64_t rsi_3 = r9_4;
                int64_t r14_1 = 0;

                do
                {
                    int64_t rbx_2 = r14_1 * 3;

                    if (r14_1)
                    {
                        zmm0_2 = *(rsi_3 + (rbx_2 << 3) + 0xc);
                        zmm0_2 = zmm0_2 - *(rsi_3 + (rbx_2 << 3) - 0xc);
                        zmm2_3 = *(rsi_3 + (rbx_2 << 3) + 8);
                        zmm2_3 = zmm2_3 - *(rsi_3 + (rbx_2 << 3) - 0x10);
                        float zmm1_4 = *(rsi_3 + (rbx_2 << 3) + 4) - *(rsi_3 + (rbx_2 << 3) - 0x14);
                        zmm0_2 = zmm0_2 * zmm0_2;
                        zmm2_3 = zmm2_3 * zmm2_3;
                        zmm2_3 = zmm2_3 + zmm1_4 * zmm1_4;
                        zmm2_3 = zmm2_3 + zmm0_2;

                        if (0f > zmm2_3)
                            zmm0_2 = sqrtf(zmm2_3);
                        else
                            zmm0_2 = _mm_sqrt_ss(0, zmm2_3);

                        zmm0_2 = zmm0_2 + *(rsi_3 + (rbx_2 << 3) - 0x18);
                    }
                    else
                        zmm0_2 = zmm6_1;

                    *(rsi_3 + (rbx_2 << 3)) = zmm0_2;
                    r10_1 = *(arg1 + 0x40);
                    i_1 += 1;
                    r9_4 = *(arg1 + 0x38);
                    r14_1 += 1;
                } while (i_1 < (r10_1 - r9_4) / 0x18);

                r8_7 = 0;
            }

            int64_t rcx_13 = *(arg1 + 0x10) - *(arg1 + 8);
            uint128_t zmm4_1 = zmm6_1;
            int64_t rax_19;
            int64_t rdx_15;
            rdx_15 = HIGHQ(-0x7777777777777777 * rcx_13);
            rax_19 = LOWQ(-0x7777777777777777 * rcx_13);
            int32_t rsi_4 = 0;
            int64_t rdx_17 = (rdx_15 + rcx_13) >> 5;

            if (rdx_17 != -((rdx_17 >> 0x3f)))
            {
                int64_t rax_22 = 0;
                float var_58_1 = zmm7;
                arg_18 = 0;

                do
                {
                    int64_t r14_2 = rax_22;
                    int32_t r15_2 = r8_7;
                    uint128_t zmm3_3 = zmm4_1;
                    int32_t rbx_3 = r8_7;
                    int64_t r11_1 = r10_1;
                    int64_t i_2 = (r10_1 - r9_4) / 0x18;
                    int64_t rax_26 = r8_7;
                    int64_t r8_8 = r9_4;

                    if (rax_26 < i_2)
                    {
                        int32_t* rcx_16 = r9_4 + arg_18 * 0x18;

                        do
                        {
                            zmm0_2 = *rcx_16;

                            if (rcx_16[4] != rsi_4)
                            {
                                arg_8 = rbx_3;
                                r11_1 = r10_1;
                                arg_18 = r14_2;
                                r8_8 = r9_4;

                                if (0.00100000005f <= zmm0_2)
                                    goto label_141fb68a8;

                                zmm3_3 = zmm0_2;
                                goto label_141fb68c5;
                            }

                            r11_1 = *(arg1 + 0x40);
                            rbx_3 += 1;
                            r8_8 = *(arg1 + 0x38);
                            r14_2 += 1;
                            rcx_16 = &rcx_16[6];
                            zmm3_3 = zmm0_2;
                            r10_1 = r11_1;
                            r9_4 = r8_8;
                        } while (rbx_3 < i_2);

                        goto label_141fb68c5;
                    }

                label_141fb68a8:
                    r10_1 = r11_1;
                    r9_4 = r8_8;

                    if (rax_26 < i_2)
                    {
                    label_141fb68c5:
                        int64_t rbx_5 = rax_22 * 0x18;

                        do
                        {
                            r10_1 = r11_1;
                            r9_4 = r8_8;

                            if (*(rbx_5 + r8_8 + 0x10) != rsi_4)
                                break;

                            zmm2_3 = *(rbx_5 + r8_8);
                            zmm0_2 = zmm3_3;
                            zmm2_3 = zmm2_3 - zmm4_1;
                            zmm0_2 = zmm0_2 - zmm4_1;
                            r15_2 += 1;
                            zmm2_3 = zmm2_3 / zmm0_2;
                            *(rbx_5 + r8_8 + 0x14) =
                                _mm_min_ss(_mm_max_ss(zmm6_1, zmm2_3), 0x3f800000);
                            rbx_5 += 0x18;
                            r10_1 = *(arg1 + 0x40);
                            r9_4 = *(arg1 + 0x38);
                            r11_1 = r10_1;
                            r8_8 = r9_4;
                        } while (r15_2 < (r10_1 - r9_4) / 0x18);
                    }

                    rsi_4 += 1;
                    r8_7 = arg_8;
                    zmm4_1 = zmm3_3;
                    rax_22 = arg_18;
                } while (rsi_4 < (*(arg1 + 0x10) - *(arg1 + 8)) / 0x3c);
            }
        }
    }
    else
    {
        int64_t* rax_6 = *(arg1 + 8);
        var_88 = 0;
        int64_t var_78_1 = 0;
        uint64_t var_84_1 = *rax_6;
        int32_t var_7c_1 = rax_6[1];

        if (r9_1 == *(arg1 + 0x48))
            sub_14023b5a0(arg1 + 0x38, r9_1, &var_88);
        else
        {
            *r9_1 = var_88;
            r9_1[1] = var_78_1;
            *(arg1 + 0x40) += 0x18;
        }
    }
    int64_t rax_35;
    int64_t rdx_28;
    rdx_28 = HIGHQ(0x2aaaaaaaaaaaaaab * (*(arg1 + 0x40) - *(arg1 + 0x38)));
    rax_35 = LOWQ(0x2aaaaaaaaaaaaaab * (*(arg1 + 0x40) - *(arg1 + 0x38)));
    int64_t rdx_29 = rdx_28 >> 2;
    uint64_t result = rdx_29 >> 0x3f;

    if (rdx_29 != -(result))
    {
        result = *(arg1 + 0x40);
        *(arg1 + 0x68) = *(result - 0x18);
    }

    return result;
}
````
