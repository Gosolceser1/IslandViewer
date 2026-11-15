/* Anno 1800 0x141fb8a00 bezier_points_write — CONFIRMED: write arm of the point list (reached only when archive+0x40 == 0 from 0x141fb7bc0 at 0x141fb8306); WriteBegin("BezierCurve") then 0x141fb5480 per point | Binary Ninja HLIL via MCP (all pages) (584 insns); see the doc that cites this file. */
---
tool: "bn_function_decompile"
function: "0x141fb8a00"
arch: "x86_64"
name: "bezier_curve_write"
platform: "windows-x86_64"
language: "Pseudo C"
offset: 0
limit: 1000
count: 636
total: 636
nextOffset: null
truncated: false
needsUpdate: false
---

````bn-pseudoc
  int64_t bezier_curve_write(void* arg1, int64_t arg2, int64_t* arg3)

{
    char r9;
    char arg_20 = r9;
    int64_t arg_10 = arg2;
    int64_t* r15 = arg3;
    void* rsi = arg1;
    int32_t rdi = 0;
    int32_t var_1d8 = 0;
    rdsdk_FileDB_WriteBegin(arg1, "BezierCurve");
    int64_t r8 = 0;
    int64_t var_130 = 0;
    int64_t r10 = *r15;
    int64_t r9_2 = r15[1] - r10;
    int64_t rax;
    int64_t rdx;
    rdx = HIGHQ(-0x7777777777777777 * r9_2);
    rax = LOWQ(-0x7777777777777777 * r9_2);
    int64_t rdx_2 = (rdx + r9_2) >> 5;

    if (rdx_2 != -((rdx_2 >> 0x3f)))
    {
        while (true)
        {
            int32_t* r14_2 = r8 * 0x3c + r10;
            int16_t* rbx_1 = *(rsi + 0x48);
            int16_t* var_1c0_1 = rbx_1;

            if (!*(rsi + 0x40))
            {
                int64_t var_160_1 = 0;
                int64_t var_158_1 = 0;
                int64_t var_160_2 = 0;
                int64_t var_158_2 = 0xf;
                char var_170_1 = 0;
                int64_t var_160_3 = 0;
                rdi |= 0x10;
                int32_t var_1d8_7 = rdi;
                int64_t var_1a8_1 = 0;
                int64_t var_1a0_1 = 0;
                int128_t var_1b8 = 0;
                var_1a8_1 = var_160_3;
                int64_t var_160_4 = 0;
                int64_t var_158_3 = 0xf;
                char var_170_3 = 0;

                if (rdi & 0x20)
                {
                    rdi &= 0xffffffdf;
                    int32_t var_1d8_8 = rdi;
                    char var_a8;
                    int64_t var_90;

                    if (var_90 >= 0x10)
                    {
                        void* rcx_14 = var_a8;
                        void* rax_15 = rcx_14;

                        if (var_90 + 1 >= 0x1000)
                        {
                            rcx_14 = *(rcx_14 - 8);

                            if (rax_15 - rcx_14 - 8 > 0x1f)
                            {
                                _invalid_parameter_noinfo_noreturn();
                                /* no return */
                            }
                        }

                        j_j_free(rcx_14);
                    }

                    int64_t var_98_1 = 0;
                    var_90 = 0xf;
                    var_a8 = 0;
                }

                if (rdi & 0x10)
                {
                    rdi &= 0xffffffef;
                    int32_t var_1d8_9 = rdi;
                    int64_t var_160_5 = 0;
                    int64_t var_158_4 = 0xf;
                    char var_170_4 = 0;
                }

                int16_t rbx_3;

                if (var_1a8_1)
                {
                    int64_t r12_3 = *(rbx_1 + 0x88);
                    int64_t var_f8;
                    char var_f0;
                    int64_t var_e8;
                    char var_e0;
                    int64_t* rax_18;

                    if (!r12_3)
                    {
                        var_f8 = 0;
                        var_f0 = 0;
                        rax_18 = &var_f8;
                        rdi |= 0x80;
                        r12_3 = 0;
                    }
                    else
                    {
                        var_e8 = r12_3;
                        var_e0 = 1;
                        sub_1443b9328(r12_3);
                        rax_18 = &var_e8;
                        rdi |= 0x40;
                    }

                    int32_t var_1d8_10 = rdi;
                    int64_t var_78_1 = r12_3;
                    char rcx_16 = rax_18[1];
                    char var_70_1 = rcx_16;
                    *rax_18 = 0;
                    rax_18[1] = 0;

                    if (rdi < 0)
                    {
                        rdi &= 0xffffff7f;
                        int32_t var_1d8_11 = rdi;

                        if (var_f0)
                            sub_1443b934c(var_f8);
                    }

                    if (rdi & 0x40)
                    {
                        rdi &= 0xffffffbf;
                        int32_t var_1d8_12 = rdi;

                        if (var_e0)
                            sub_1443b934c(var_e8);
                    }

                    int128_t* r8_3 = &var_1b8;
                    int128_t* r9_4 = var_1b8;
                    int64_t r10_1 = var_1a0_1;

                    if (r10_1 >= 0x10)
                        r8_3 = r9_4;

                    int64_t rcx_19 = -0x340d631b7bdddcdb;
                    void* rdx_17 = nullptr;

                    if (var_1a8_1)
                    {
                        do
                        {
                            rcx_19 = (rcx_19 ^ *(rdx_17 + r8_3)) * 0x100000001b3;
                            rdx_17 += 1;
                        } while (rdx_17 < var_1a8_1);

                        rbx_1 = var_1c0_1;
                    }

                    int64_t rcx_22 = (rcx_19 & *(rbx_1 + 0x38)) * 2;
                    int64_t rax_20 = *(rbx_1 + 0x20);
                    void* rsi_2 = *(rax_20 + (rcx_22 << 3) + 8);
                    int64_t rbx_4 = *(rbx_1 + 0x10);

                    if (rsi_2 == rbx_4)
                    {
                    label_141fb9043:

                        if (rcx_16)
                            sub_1443b934c(r12_3);

                        int16_t* rsi_3 = var_1c0_1;
                        int64_t r12_4 = *(rsi_3 + 0x88);
                        int64_t var_128;
                        char var_120;
                        int64_t var_d8;
                        char var_d0;
                        int64_t* rax_22;

                        if (!r12_4)
                        {
                            var_d8 = 0;
                            var_d0 = 0;
                            rax_22 = &var_d8;
                            rdi |= 0x200;
                            r12_4 = 0;
                        }
                        else
                        {
                            var_128 = r12_4;
                            char var_120_1 = 0;
                            sub_1443b9320(r12_4);
                            var_120 = 1;
                            rax_22 = &var_128;
                            rdi |= 0x100;
                        }

                        int32_t var_1d8_13 = rdi;
                        int64_t var_68_1 = r12_4;
                        char rcx_27 = rax_22[1];
                        char var_60_1 = rcx_27;
                        *rax_22 = 0;
                        rax_22[1] = 0;

                        if (TEST_BITD(rdi, 9))
                        {
                            rdi &= 0xfffffdff;
                            int32_t var_1d8_14 = rdi;

                            if (var_d0)
                                sub_1443b9344(var_d8);
                        }

                        if (TEST_BITD(rdi, 8))
                        {
                            rdi &= 0xfffffeff;
                            int32_t var_1d8_15 = rdi;

                            if (var_120)
                                sub_1443b9344(var_128);
                        }

                        int128_t* r8_5 = &var_1b8;
                        int128_t* r13_3 = var_1b8;
                        int64_t r9_5 = var_1a0_1;

                        if (r9_5 >= 0x10)
                            r8_5 = r13_3;

                        int64_t rdx_19 = -0x340d631b7bdddcdb;
                        int64_t rcx_30 = 0;

                        if (var_1a8_1)
                        {
                            do
                            {
                                rdx_19 = (rdx_19 ^ *(r8_5 + rcx_30)) * 0x100000001b3;
                                rcx_30 += 1;
                            } while (rcx_30 < var_1a8_1);

                            rsi_3 = var_1c0_1;
                        }

                        int64_t rcx_33 = (*(rsi_3 + 0x38) & rdx_19) * 2;
                        int64_t rax_24 = *(rsi_3 + 0x20);
                        void* rbx_5 = *(rax_24 + (rcx_33 << 3) + 8);
                        void* rdx_21 = *(rsi_3 + 0x10);

                        if (rbx_5 == rdx_21)
                        {
                        label_141fb91c3:
                            rbx_5 = rdx_21;
                        }
                        else
                        {
                            int64_t r15_3 = *(rax_24 + (rcx_33 << 3));

                            while (true)
                            {
                                void** rdx_22 = rbx_5 + 0x10;
                                int64_t rsi_4 = rdx_22[2];

                                if (rdx_22[3] >= 0x10)
                                    rdx_22 = *rdx_22;

                                int128_t* rcx_34 = &var_1b8;

                                if (r9_5 >= 0x10)
                                    rcx_34 = r13_3;

                                int64_t r8_6 = var_1a8_1;

                                if (rsi_4 < var_1a8_1)
                                    r8_6 = rsi_4;

                                if (!memcmp(rcx_34, rdx_22, r8_6) && var_1a8_1 >= rsi_4
                                        && var_1a8_1 <= rsi_4)
                                    break;

                                if (rbx_5 == r15_3)
                                    goto label_141fb91c3_1;

                                rbx_5 = *(rbx_5 + 8);
                                r9_5 = var_1a0_1;
                            }

                            if (!rbx_5)
                            {
                            label_141fb91c3_1:
                                rbx_5 = rdx_21;
                            }
                        }

                        if (rbx_5 == *(var_1c0_1 + 0x10))
                        {
                            int16_t rax_26 = var_1c0_1[0x48];
                            arg_10 = rax_26;
                            var_1c0_1[0x48] = rax_26 + 1;
                            void* var_58;
                            sub_1400b2b40(&var_1c0_1[4], &var_58, &var_1b8, &arg_10);
                            rbx_3 = *(var_58 + 0x30);
                        }
                        else
                            rbx_3 = *(rbx_5 + 0x30);

                        if (rcx_27)
                            sub_1443b9344(r12_4);
                    }
                    else
                    {
                        int64_t r13_2 = *(rax_20 + (rcx_22 << 3));

                        while (true)
                        {
                            void** rdx_18 = rsi_2 + 0x10;
                            int64_t r14_5 = rdx_18[2];

                            if (rdx_18[3] >= 0x10)
                                rdx_18 = *rdx_18;

                            int128_t* rcx_23 = &var_1b8;

                            if (r10_1 >= 0x10)
                                rcx_23 = r9_4;

                            int64_t r8_4 = var_1a8_1;

                            if (r14_5 < var_1a8_1)
                                r8_4 = r14_5;

                            if (!memcmp(rcx_23, rdx_18, r8_4) && var_1a8_1 >= r14_5
                                    && var_1a8_1 <= r14_5)
                                break;

                            if (rsi_2 == r13_2)
                                goto label_141fb9043;

                            rsi_2 = *(rsi_2 + 8);
                            r9_4 = var_1b8;
                            r10_1 = var_1a0_1;
                        }

                        if (!rsi_2 || rsi_2 == rbx_4)
                            goto label_141fb9043;

                        rbx_3 = *(rsi_2 + 0x30);

                        if (rcx_16)
                            sub_1443b934c(r12_3);
                    }

                    rsi = arg1;
                    r15 = arg3;
                }
                else
                    rbx_3 = *rbx_1;

                if (var_1a0_1 >= 0x10)
                {
                    void* rcx_37 = var_1b8;
                    void* rax_29 = rcx_37;

                    if (var_1a0_1 + 1 >= 0x1000)
                    {
                        rcx_37 = *(rcx_37 - 8);

                        if (rax_29 - rcx_37 - 8 > 0x1f)
                        {
                            _invalid_parameter_noinfo_noreturn();
                            /* no return */
                        }
                    }

                    j_j_free(rcx_37);
                }

                int64_t var_1a8_2 = 0;
                int64_t var_1a0_2 = 0xf;
                var_1b8 = 0;
                sub_1400987a0(rsi, rbx_3, 0);
                *(rsi + 0x74) += 1;
                *(rsi + 0x78) += 1;
                sub_141fb5480(r14_2, rsi);
                rdsdk_FileDB_WriteEnd(rsi);
            }
            else
            {
                int64_t var_180_1 = 0;
                int64_t var_178_1 = 0;
                int64_t var_180_2 = 0;
                int64_t var_178_2 = 0xf;
                char var_190_1 = 0;
                int64_t var_180_3 = 0;
                rdi |= 1;
                int32_t var_1d8_1 = rdi;
                int64_t var_140_1 = 0;
                int64_t var_138_1 = 0;
                int128_t var_150 = 0;
                var_140_1 = var_180_3;
                int64_t var_180_4 = 0;
                int64_t var_178_3 = 0xf;
                char var_190_3 = 0;

                if (rdi & 2)
                {
                    rdi &= 0xfffffffd;
                    int32_t var_1d8_2 = rdi;
                    char var_c8;
                    int64_t var_b0;

                    if (var_b0 >= 0x10)
                    {
                        void* rcx = var_c8;
                        void* rax_3 = rcx;

                        if (var_b0 + 1 >= 0x1000)
                        {
                            rcx = *(rcx - 8);

                            if (rax_3 - rcx - 8 > 0x1f)
                            {
                                _invalid_parameter_noinfo_noreturn();
                                /* no return */
                            }
                        }

                        j_j_free(rcx);
                    }

                    int64_t var_b8_1 = 0;
                    var_b0 = 0xf;
                    var_c8 = 0;
                }

                if (rdi & 1)
                {
                    rdi &= 0xfffffffe;
                    int32_t var_1d8_3 = rdi;
                    int64_t var_180_5 = 0;
                    int64_t var_178_4 = 0xf;
                    char var_190_4 = 0;
                }

                char* r13_1 = var_150;
                uint32_t r12_1;

                if (var_140_1)
                {
                    r12_1 = -1;
                    int32_t var_1c8_1 = 0xffffffff;
                    int64_t r14_3 = *(rbx_1 + 0x88);
                    int64_t var_1d0_1 = r14_3;
                    int64_t var_118;
                    char var_110;
                    int64_t var_108;
                    char var_100;
                    int64_t* rax_6;

                    if (!r14_3)
                    {
                        var_118 = 0;
                        var_110 = 0;
                        rax_6 = &var_118;
                        rdi |= 8;
                        r14_3 = 0;
                        var_1d0_1 = 0;
                    }
                    else
                    {
                        var_108 = r14_3;
                        var_100 = 1;
                        sub_1443b9328(r14_3);
                        rax_6 = &var_108;
                        rdi |= 4;
                    }

                    int32_t var_1d8_4 = rdi;
                    int64_t var_88_1 = r14_3;
                    char rcx_2 = rax_6[1];
                    char var_80_1 = rcx_2;
                    *rax_6 = 0;
                    rax_6[1] = 0;

                    if (rdi & 8)
                    {
                        rdi &= 0xfffffff7;
                        int32_t var_1d8_5 = rdi;

                        if (var_110)
                            sub_1443b934c(var_118);
                    }

                    if (rdi & 4)
                    {
                        rdi &= 0xfffffffb;
                        int32_t var_1d8_6 = rdi;

                        if (var_100)
                            sub_1443b934c(var_108);
                    }

                    char* r8_1 = &var_150;
                    int64_t r9_3 = var_138_1;

                    if (r9_3 >= 0x10)
                        r8_1 = r13_1;

                    int64_t rdx_6 = -0x340d631b7bdddcdb;
                    void* rcx_5 = nullptr;

                    if (var_140_1)
                    {
                        do
                        {
                            rdx_6 = (rdx_6 ^ *(rcx_5 + r8_1)) * 0x100000001b3;
                            rcx_5 += 1;
                        } while (rcx_5 < var_140_1);

                        rbx_1 = var_1c0_1;
                    }

                    int64_t rcx_8 = (*(rbx_1 + 0x38) & rdx_6) * 2;
                    int64_t rax_8 = *(rbx_1 + 0x20);
                    void* rsi_1 = *(rax_8 + (rcx_8 << 3) + 8);
                    int64_t rbx_2 = *(rbx_1 + 0x10);

                    if (rsi_1 != rbx_2)
                    {
                        int64_t r12_2 = *(rax_8 + (rcx_8 << 3));

                        while (true)
                        {
                            void** rdx_8 = rsi_1 + 0x10;
                            int64_t r14_4 = rdx_8[2];

                            if (rdx_8[3] >= 0x10)
                                rdx_8 = *rdx_8;

                            char* rcx_9 = &var_150;

                            if (r9_3 >= 0x10)
                                rcx_9 = r13_1;

                            int64_t r8_2 = var_140_1;

                            if (r14_4 < var_140_1)
                                r8_2 = r14_4;

                            if (!memcmp(rcx_9, rdx_8, r8_2) && var_140_1 >= r14_4
                                && var_140_1 <= r14_4)
                            {
                                r14_3 = var_1d0_1;

                                if (rsi_1 && rsi_1 != rbx_2)
                                {
                                    r12_1 = *(rsi_1 + 0x30);
                                    break;
                                }
                            }
                            else if (rsi_1 == r12_2)
                                r14_3 = var_1d0_1;
                            else
                            {
                                rsi_1 = *(rsi_1 + 8);
                                r9_3 = var_138_1;
                                continue;
                            }

                            r12_1 = -1;
                            break;
                        }
                    }

                    if (rcx_2)
                        sub_1443b934c(r14_3);

                    rsi = arg1;
                }
                else
                    r12_1 = *rbx_1;

                if (var_138_1 >= 0x10)
                {
                    char* rax_10 = r13_1;

                    if (var_138_1 + 1 >= 0x1000)
                    {
                        r13_1 = *(r13_1 - 8);

                        if (rax_10 - r13_1 - 8 > 0x1f)
                        {
                            _invalid_parameter_noinfo_noreturn();
                            /* no return */
                        }
                    }

                    j_j_free(r13_1);
                }

                int64_t var_140_2 = 0;
                int64_t var_138_2 = 0xf;
                var_150 = 0;
                char rax_13;

                if (r12_1 != 0xffffffff)
                    rax_13 = sub_14009c350(rsi, r12_1);

                if (r12_1 == 0xffffffff || !rax_13)
                    r15 = arg3;
                else
                {
                    sub_141fb5480(r14_2, rsi);
                    *(rsi + 0x78) -= 1;
                    r15 = arg3;

                    if (*(rsi + 0x88) != *(rsi + 0x90))
                        *(rsi + 0x90) -= 0x10;
                }
            }

            r8 = var_130 + 1;
            var_130 = r8;
            r10 = *r15;

            if (r8 >= (r15[1] - r10) / 0x3c)
                break;
        }
    }

    /* tailcall */
    return rdsdk_FileDB_WriteEnd(rsi);
}
````
