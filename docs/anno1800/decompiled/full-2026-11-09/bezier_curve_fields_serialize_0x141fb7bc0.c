/* Anno 1800 0x141fb7bc0 bezier_curve_fields_serialize — CONFIRMED: both directions on archive+0x40 (NOT a parser only); TangentScale +0x20 default [0x14550d5e0]=1/6, SegmentMinimum +0x24 [0x14550d580]=0.1, SegmentThreshold +0x28 [0x14550d460]=0.001, Minimum +0x50, Maximum +0x5c, Closed +0x2c, points (read arm 0x141fb9490 per point, write arm 0x141fb8a00), PathColor +0x30 0xffff00ff; write arm skips a float equal to its default within FLT_EPSILON | Binary Ninja HLIL via MCP (all pages) (493 insns); see the doc that cites this file. */
---
tool: "bn_function_decompile"
function: "0x141fb7bc0"
arch: "x86_64"
name: "bezier_curve_props_parse"
platform: "windows-x86_64"
language: "Pseudo C"
offset: 0
limit: 1000
count: 473
total: 473
nextOffset: null
truncated: false
needsUpdate: false
---

````bn-pseudoc
  int64_t bezier_curve_props_parse(void* arg1, void* arg2)

{
    void* arg_8 = arg1;
    void* r15 = arg1;
    int64_t r14 = 0;
    int32_t var_d8 = 0;
    int32_t* r12 = arg1 + 0x20;
    uint128_t zmm6 = 0x7fffffff;
    uint128_t zmm3 = 0x3e2aaaab;
    void* const var_c8;
    char var_c0;
    uint128_t var_b8;
    uint32_t arg_10;
    uint128_t zmm0_1;
    uint128_t zmm1_1;
    uint128_t zmm2_1;

    if (!*(arg2 + 0x40))
    {
        zmm2_1 = *r12;
        zmm1_1 = _mm_and_ps(zmm2_1, zmm6);
        arg_10 = zmm1_1;
        zmm0_1 = _mm_and_ps(zmm3, zmm6);
        uint32_t arg_18 = zmm0_1;
        uint32_t* rax_1 = &arg_10;

        if (zmm1_1 <= zmm0_1)
            rax_1 = &arg_18;

        zmm3 = zmm3 - zmm2_1;
        zmm3 = _mm_and_ps(zmm3, zmm6);
        zmm0_1 = *rax_1;
        zmm0_1 = zmm0_1 * 1.1920929e-07f;
        zmm0_1 = zmm0_1 + zmm0_1;

        if (!(zmm0_1 >= zmm3))
        {
            int16_t* rbx_1 = *(arg2 + 0x50);
            int64_t var_78_1 = 0;
            int64_t var_70_1 = 0;
            int64_t var_78_2 = 0;
            int64_t var_70_2 = 0xf;
            char var_88_1 = 0;
            int64_t var_78_3 = 0xc;
            var_88_1 = 0x53746e65676e6154;
            int32_t var_80;
            __builtin_strncpy(&var_80, "cale", 5);
            int32_t var_d8_1 = 1;
            int64_t var_a8_1 = 0;
            int64_t var_a0_1 = 0;
            var_b8 = var_88_1;
            var_a8_1 = var_78_3;
            int64_t var_78_4 = 0;
            int64_t var_70_3 = 0xf;
            char var_88_2 = 0;
            int32_t var_d8_2 = 0;
            int64_t var_78_5 = 0;
            int64_t var_70_4 = 0xf;
            char var_88_3 = 0;
            int16_t rbx_2;

            if (var_a8_1)
            {
                void* const r13_1 = *(rbx_1 + 0x88);
                arg_18 = r13_1;
                void* const var_98;
                char var_90;
                void** rax_2;
                int32_t rsi_1;

                if (!r13_1)
                {
                    var_c8 = nullptr;
                    var_c0 = 0;
                    rax_2 = &var_c8;
                    rsi_1 = 8;
                    int32_t var_d8_4 = 8;
                    r13_1 = nullptr;
                    arg_18 = 0;
                }
                else
                {
                    var_98 = r13_1;
                    var_90 = 1;
                    sub_1443b9328(r13_1);
                    rax_2 = &var_98;
                    rsi_1 = 4;
                    int32_t var_d8_3 = 4;
                }

                var_88_3 = r13_1;
                char rcx_2 = rax_2[1];
                arg_10 = rcx_2;
                var_80 = rcx_2;
                *rax_2 = nullptr;
                rax_2[1] = 0;

                if (rsi_1 & 8)
                {
                    rsi_1 &= 0xfffffff7;
                    int32_t var_d8_5 = rsi_1;

                    if (var_c0)
                        sub_1443b934c(var_c8);
                }

                if (rsi_1 & 4)
                {
                    rsi_1 &= 0xfffffffb;
                    int32_t var_d8_6 = rsi_1;

                    if (var_90)
                        sub_1443b934c(var_98);
                }

                uint128_t* r8_2 = &var_b8;
                uint128_t* r10_1 = var_b8;
                int64_t r11_1 = var_a0_1;

                if (r11_1 >= 0x10)
                    r8_2 = r10_1;

                int64_t r12_1 = -0x340d631b7bdddcdb;
                int64_t rcx_5 = -0x340d631b7bdddcdb;
                void* rdx = nullptr;
                int64_t r9_1 = var_a8_1;

                if (r9_1)
                {
                    do
                    {
                        rcx_5 = (rcx_5 ^ *(rdx + r8_2)) * 0x100000001b3;
                        rdx += 1;
                    } while (rdx < r9_1);
                }

                int64_t rcx_8 = (rcx_5 & *(rbx_1 + 0x38)) * 2;
                int64_t rax_4 = *(rbx_1 + 0x20);
                void* r15_1 = *(rax_4 + (rcx_8 << 3) + 8);
                int64_t rbx_3 = *(rbx_1 + 0x10);

                if (r15_1 == rbx_3)
                    goto label_141fb7e8f;

                var_c8 = *(rax_4 + (rcx_8 << 3));

                while (true)
                {
                    void** rdx_2 = r15_1 + 0x10;
                    int64_t r13_2 = rdx_2[2];

                    if (rdx_2[3] >= 0x10)
                        rdx_2 = *rdx_2;

                    uint128_t* rcx_9 = &var_b8;

                    if (r11_1 >= 0x10)
                        rcx_9 = r10_1;

                    int64_t r8_3 = r9_1;

                    if (r13_2 < r9_1)
                        r8_3 = r13_2;

                    r9_1 = var_a8_1;

                    if (!memcmp(rcx_9, rdx_2, r8_3) && r9_1 >= r13_2 && r9_1 <= r13_2)
                        break;

                    if (r15_1 == var_c8)
                        goto label_141fb7e87;

                    r15_1 = *(r15_1 + 8);
                    r10_1 = var_b8;
                    r11_1 = var_a0_1;
                }

                if (!r15_1 || r15_1 == rbx_3)
                {
                label_141fb7e87:
                    r13_1 = arg_18;
                label_141fb7e8f:

                    if (arg_10)
                        sub_1443b934c(r13_1);

                    void* const r13_3 = *(rbx_1 + 0x88);
                    void** rax_6;
                    int32_t rsi_2;

                    if (!r13_3)
                    {
                        var_98 = nullptr;
                        var_90 = 0;
                        rax_6 = &var_98;
                        rsi_2 = rsi_1 | 0x20;
                        r13_3 = nullptr;
                    }
                    else
                    {
                        var_c8 = r13_3;
                        char var_c0_1 = 0;
                        sub_1443b9320(r13_3);
                        var_c0 = 1;
                        rax_6 = &var_c8;
                        rsi_2 = rsi_1 | 0x10;
                    }

                    int32_t var_d8_7 = rsi_2;
                    var_88_3 = r13_3;
                    char rcx_13 = rax_6[1];
                    arg_10 = rcx_13;
                    var_80 = rcx_13;
                    *rax_6 = nullptr;
                    rax_6[1] = 0;

                    if (rsi_2 & 0x20)
                    {
                        rsi_2 &= 0xffffffdf;
                        int32_t var_d8_8 = rsi_2;

                        if (var_90)
                            sub_1443b9344(var_98);
                    }

                    if (rsi_2 & 0x10)
                    {
                        int32_t var_d8_9 = rsi_2 & 0xffffffef;

                        if (var_c0)
                            sub_1443b9344(var_c8);
                    }

                    uint128_t* rdx_4 = &var_b8;
                    uint128_t* r8_4 = var_b8;
                    int64_t r9_2 = var_a0_1;

                    if (r9_2 >= 0x10)
                        rdx_4 = r8_4;

                    void* rcx_16 = nullptr;

                    if (var_a8_1)
                    {
                        do
                        {
                            r12_1 = (r12_1 ^ *(rcx_16 + rdx_4)) * 0x100000001b3;
                            rcx_16 += 1;
                        } while (rcx_16 < var_a8_1);
                    }

                    int64_t r12_4 = (r12_1 & *(rbx_1 + 0x38)) * 2;
                    int64_t rax_8 = *(rbx_1 + 0x20);
                    void* const rbx_4 = *(rax_8 + (r12_4 << 3) + 8);
                    void* const rcx_18 = *(rbx_1 + 0x10);
                    var_c8 = rcx_18;

                    if (rbx_4 == rcx_18)
                        rbx_4 = rcx_18;
                    else
                    {
                        int64_t r12_5 = *(rax_8 + (r12_4 << 3));

                        while (true)
                        {
                            void** rdx_5 = rbx_4 + 0x10;
                            int64_t rsi_4 = rdx_5[2];

                            if (rdx_5[3] >= 0x10)
                                rdx_5 = *rdx_5;

                            uint128_t* rcx_19 = &var_b8;

                            if (r9_2 >= 0x10)
                                rcx_19 = r8_4;

                            int64_t r8_5 = var_a8_1;

                            if (rsi_4 < var_a8_1)
                                r8_5 = rsi_4;

                            if (!memcmp(rcx_19, rdx_5, r8_5) && var_a8_1 >= rsi_4
                                    && var_a8_1 <= rsi_4)
                                break;

                            if (rbx_4 == r12_5)
                                goto label_141fb7fe0;

                            rbx_4 = *(rbx_4 + 8);
                            r8_4 = var_b8;
                            r9_2 = var_a0_1;
                        }

                        if (!rbx_4)
                        {
                        label_141fb7fe0:
                            rbx_4 = var_c8;
                        }
                    }

                    if (rbx_4 == *(rbx_1 + 0x10))
                    {
                        int16_t rax_10 = rbx_1[0x48];
                        arg_18 = rax_10;
                        rbx_1[0x48] = rax_10 + 1;
                        sub_1400b2b40(&rbx_1[4], &var_98, &var_b8, &arg_18);
                        rbx_2 = *(var_98 + 0x30);
                    }
                    else
                        rbx_2 = *(rbx_4 + 0x30);

                    if (arg_10)
                        sub_1443b9344(r13_3);
                }
                else
                {
                    rbx_2 = *(r15_1 + 0x30);

                    if (arg_10)
                        sub_1443b934c(arg_18);
                }

                r15 = arg_8;
            }
            else
                rbx_2 = *rbx_1;

            if (var_a0_1 >= 0x10)
            {
                void* rcx_22 = var_b8;
                void* rax_13 = rcx_22;

                if (var_a0_1 + 1 >= 0x1000)
                {
                    rcx_22 = *(rcx_22 - 8);

                    if (rax_13 - rcx_22 - 8 > 0x1f)
                    {
                        _invalid_parameter_noinfo_noreturn();
                        /* no return */
                    }
                }

                j_j_free(rcx_22);
            }

            int64_t var_a8_2 = 0;
            int64_t var_a0_2 = 0xf;
            var_b8 = 0;
            *(&arg_8 + 4) = rbx_2;
            arg_8 = 4;
            *(&arg_8 + 6) = 0;
            int64_t* rbx_5 = *(arg2 + 0x58);
            uint64_t rsi_5 = *(arg2 + 0x70);
            int64_t r8_7 = *rbx_5;
            uint64_t rdx_11 = rsi_5 + 8;

            if (rdx_11 > rbx_5[1] - r8_7)
            {
                sub_140092240(rbx_5, rdx_11);
                r8_7 = *rbx_5;
            }

            *(rsi_5 + r8_7) = arg_8;
            *(arg2 + 0x70) += 8;
            int32_t* rsi_6 = *(arg2 + 0x70);
            int64_t* rbx_6 = *(arg2 + 0x58);
            int64_t r8_8 = *rbx_6;
            uint64_t rdx_12 = &rsi_6[1];

            if (rdx_12 > rbx_6[1] - r8_8)
            {
                sub_140092240(rbx_6, rdx_12);
                r8_8 = *rbx_6;
            }

            *(rsi_6 + r8_8) = *r12;
            *(arg2 + 0x70) += 4;
            sub_140099560(arg2, 4);
            *(arg2 + 0x74) += 1;
        }
    }
    else
        zmm6 = sub_140099ae0(arg2, "TangentScale", r12, zmm3);

    zmm3 = 0x3dcccccd;

    if (!*(arg2 + 0x40))
    {
        zmm2_1 = *(r15 + 0x24);
        zmm1_1 = _mm_and_ps(zmm2_1, zmm6);
        arg_8 = zmm1_1;
        zmm0_1 = _mm_and_ps(zmm3, zmm6);
        arg_10 = zmm0_1;
        uint32_t* rax_22 = &arg_8;

        if (zmm1_1 <= zmm0_1)
            rax_22 = &arg_10;

        zmm3 = zmm3 - zmm2_1;
        zmm3 = _mm_and_ps(zmm3, zmm6);
        zmm0_1 = *rax_22;
        zmm0_1 = zmm0_1 * 1.1920929e-07f;
        zmm0_1 = zmm0_1 + zmm0_1;

        if (!(zmm0_1 >= zmm3))
        {
            int16_t* rbx_7 = *(arg2 + 0x50);
            sub_14004f950(&var_b8, "SegmentMinimum");
            int16_t rax_23 = sub_1400b1cc0(rbx_7, &var_b8);
            sub_14004f180(&var_b8);
            rdsdk_FileDB_WriteBytes(arg2, rax_23, 4, r15 + 0x24);
            *(arg2 + 0x74) += 1;
        }
    }
    else
        zmm6 = sub_140099ae0(arg2, "SegmentMinimum", r15 + 0x24, zmm3);

    if (!*(arg2 + 0x40))
    {
        zmm1_1 = *(r15 + 0x28);
        zmm2_1 = 0x3a83126f;
        zmm3 = _mm_max_ss(_mm_and_ps(zmm1_1, zmm6), _mm_and_ps(zmm2_1, zmm6));
        zmm3 = zmm3 * 1.1920929e-07f;
        zmm2_1 = zmm2_1 - zmm1_1;
        zmm3 = zmm3 + zmm3;

        if (!(zmm3 >= _mm_and_ps(zmm2_1, zmm6)))
            sub_140098e50(arg2, "SegmentThreshold", 4, r15 + 0x28);
    }
    else
        sub_140099ae0(arg2, "SegmentThreshold", r15 + 0x28, 0x3a83126f);

    var_c8 = nullptr;
    var_c0 = 0;
    sub_14009a690(arg2, "Minimum", r15 + 0x50, &var_c8);
    var_c8 = nullptr;
    var_c0 = 0;
    sub_14009a690(arg2, "Maximum", r15 + 0x5c, &var_c8);
    int64_t rdx_15 = sub_140099a40(arg2, "Closed", r15 + 0x2c, 0);

    if (!*(arg2 + 0x40))
        (&bezier_curve_write)(arg2, rdx_15, r15 + 8);
    else if (sub_140099350(arg2, "BezierCurve"))
    {
        uint64_t i_1 = *(*(*(arg2 + 0x90) - 0x10) + 0x28);
        int64_t rdx_17 = sub_141fb86f0(r15 + 8, i_1);

        if (i_1)
        {
            uint64_t i;

            do
            {
                rdx_17 = sub_141fb9490(arg2, rdx_17, *(r15 + 8) + r14);
                r14 += 0x3c;
                i = i_1;
                i_1 -= 1;
            } while (i != 1);
        }

        *(arg2 + 0x78) -= 1;

        if (*(arg2 + 0x88) != *(arg2 + 0x90))
            *(arg2 + 0x90) -= 0x10;
    }

    /* tailcall */
    return rdsdk_FileDB_ReadU32OrDefault(arg2, "PathColor", r15 + 0x30, 0xffff00ff);
}
````
