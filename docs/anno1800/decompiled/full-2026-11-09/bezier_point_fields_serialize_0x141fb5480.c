/* Anno 1800 0x141fb5480 bezier_point_fields_serialize — CONFIRMED: p +0x00, i +0x0C, o +0x18 (vec3 0x14009a690), d +0x24 (0x140099f60), w +0x2C (float, default 0), u0 +0x30 | Binary Ninja HLIL via MCP (all pages) (405 insns); see the doc that cites this file. */
---
tool: "bn_function_decompile"
function: "0x141fb5480"
arch: "x86_64"
name: "sub_141fb5480"
platform: "windows-x86_64"
language: "Pseudo C"
offset: 0
limit: 1000
count: 393
total: 393
nextOffset: null
truncated: false
needsUpdate: false
---

````bn-pseudoc
  void** sub_141fb5480(int32_t* arg1, void* arg2)

{
    int32_t* arg_8 = arg1;
    int32_t* rsi = arg1;
    int32_t var_d8 = 0;
    int512_t zmm6;
    zmm6 = {0};
    int16_t* var_c8 = nullptr;
    int32_t var_c0 = 0;
    sub_14009a690(arg2, &data_1452a185c, arg1, &var_c8);
    var_c8 = nullptr;
    int32_t var_c0_1 = 0;
    sub_14009a690(arg2, "i", &rsi[3], &var_c8);
    var_c8 = nullptr;
    char var_c0_2 = 0;
    uint32_t zmm6_2[0x4] = sub_140099f60(arg2, "d", &rsi[9],
        _mm_unpacklo_ps({0}, sub_14009a690(arg2, "o", &rsi[6], &var_c8)));
    int32_t* r14 = &rsi[0xb];

    if (!*(arg2 + 0x40))
    {
        uint128_t zmm2_1 = *r14;
        uint128_t zmm3_2 = 0x7fffffff;
        uint128_t zmm1_1 = _mm_and_ps(zmm2_1, zmm3_2);
        uint32_t arg_10 = zmm1_1;
        uint128_t zmm0_3 = _mm_and_ps({0}, zmm3_2);
        uint32_t arg_18 = zmm0_3;
        uint32_t* rax_1 = &arg_10;

        if (zmm1_1 <= zmm0_3)
            rax_1 = &arg_18;

        zmm6_2[0] = zmm6_2[0] - zmm2_1;
        int32_t temp0_3 = _mm_and_ps(zmm6_2, zmm3_2);
        zmm0_3 = *rax_1;
        zmm0_3 = zmm0_3 * 1.1920929e-07f;
        zmm0_3 = zmm0_3 + zmm0_3;

        if (!(zmm0_3 >= temp0_3))
        {
            int16_t* rbx_1 = *(arg2 + 0x50);
            var_c8 = rbx_1;
            int64_t var_78_1 = 0;
            int64_t var_70_1 = 0;
            int64_t var_78_2 = 0;
            int64_t var_70_2 = 0xf;
            int16_t var_88_1 = 0;
            int64_t var_78_3 = 1;
            var_88_1 = 0x77;
            int32_t var_d8_1 = 1;
            int64_t var_a8_1 = 0;
            int64_t var_a0_1 = 0;
            uint128_t var_b8 = var_88_1;
            var_a8_1 = var_78_3;
            int64_t var_78_4 = 0;
            int64_t var_70_3 = 0xf;
            var_88_1 = 0;
            int32_t var_d8_2 = 0;
            int64_t var_78_5 = 0;
            int64_t var_70_4 = 0xf;
            var_88_1 = 0;
            int16_t rbx_2;

            if (var_a8_1)
            {
                void* r15_1 = *(rbx_1 + 0x88);
                arg_18 = r15_1;
                void* const var_98;
                char var_90;
                void* const var_68;
                char var_60;
                void** rax_2;
                int32_t rdi_1;

                if (!r15_1)
                {
                    var_68 = nullptr;
                    var_60 = 0;
                    rax_2 = &var_68;
                    rdi_1 = 8;
                    int32_t var_d8_4 = 8;
                    r15_1 = nullptr;
                    arg_18 = 0;
                }
                else
                {
                    var_98 = r15_1;
                    var_90 = 1;
                    sub_1443b9328(r15_1);
                    rax_2 = &var_98;
                    rdi_1 = 4;
                    int32_t var_d8_3 = 4;
                }

                var_88_1 = r15_1;
                char rcx_6 = rax_2[1];
                arg_10 = rcx_6;
                char var_80_1 = rcx_6;
                *rax_2 = nullptr;
                rax_2[1] = 0;

                if (rdi_1 & 8)
                {
                    rdi_1 &= 0xfffffff7;
                    int32_t var_d8_5 = rdi_1;

                    if (var_60)
                        sub_1443b934c(var_68);
                }

                if (rdi_1 & 4)
                {
                    rdi_1 &= 0xfffffffb;
                    int32_t var_d8_6 = rdi_1;

                    if (var_90)
                        sub_1443b934c(var_98);
                }

                uint128_t* r8_5 = &var_b8;
                uint128_t* r9_4 = var_b8;
                int64_t r10_1 = var_a0_1;

                if (r10_1 >= 0x10)
                    r8_5 = r9_4;

                int64_t r14_1 = -0x340d631b7bdddcdb;
                int64_t rdx = -0x340d631b7bdddcdb;
                void* rcx_9 = nullptr;

                if (var_a8_1)
                {
                    do
                    {
                        rdx = (rdx ^ *(rcx_9 + r8_5)) * 0x100000001b3;
                        rcx_9 += 1;
                    } while (rcx_9 < var_a8_1);
                }

                int64_t rax_6 = (*(rbx_1 + 0x38) & rdx) * 2;
                int64_t rcx_10 = *(rbx_1 + 0x20);
                void* rsi_1 = *(rcx_10 + (rax_6 << 3) + 8);
                int64_t rbx_3 = *(rbx_1 + 0x10);

                if (rsi_1 == rbx_3)
                    goto label_141fb57ba;

                var_68 = *(rcx_10 + (rax_6 << 3));

                while (true)
                {
                    void** rdx_3 = rsi_1 + 0x10;
                    int64_t r15_2 = rdx_3[2];

                    if (rdx_3[3] >= 0x10)
                        rdx_3 = *rdx_3;

                    uint128_t* rcx_11 = &var_b8;

                    if (r10_1 >= 0x10)
                        rcx_11 = r9_4;

                    int64_t r8_6 = var_a8_1;

                    if (r15_2 < var_a8_1)
                        r8_6 = r15_2;

                    if (!memcmp(rcx_11, rdx_3, r8_6) && var_a8_1 >= r15_2 && var_a8_1 <= r15_2)
                        break;

                    if (rsi_1 == var_68)
                        goto label_141fb57b2;

                    rsi_1 = *(rsi_1 + 8);
                    r9_4 = var_b8;
                    r10_1 = var_a0_1;
                }

                if (!rsi_1 || rsi_1 == rbx_3)
                {
                label_141fb57b2:
                    r15_1 = arg_18;
                label_141fb57ba:

                    if (arg_10)
                        sub_1443b934c(r15_1);

                    int16_t* r12_2 = var_c8;
                    int16_t* r15_3 = *(r12_2 + 0x88);
                    void** rax_8;
                    int32_t rdi_2;

                    if (!r15_3)
                    {
                        var_98 = nullptr;
                        var_90 = 0;
                        rax_8 = &var_98;
                        rdi_2 = rdi_1 | 0x20;
                        r15_3 = nullptr;
                    }
                    else
                    {
                        var_c8 = r15_3;
                        var_c0_2 = 0;
                        sub_1443b9320(r15_3);
                        var_c0_2 = 1;
                        rax_8 = &var_c8;
                        rdi_2 = rdi_1 | 0x10;
                    }

                    int32_t var_d8_7 = rdi_2;
                    var_88_1 = r15_3;
                    char rcx_15 = rax_8[1];
                    arg_10 = rcx_15;
                    char var_80_2 = rcx_15;
                    *rax_8 = nullptr;
                    rax_8[1] = 0;

                    if (rdi_2 & 0x20)
                    {
                        rdi_2 &= 0xffffffdf;
                        int32_t var_d8_8 = rdi_2;

                        if (var_90)
                            sub_1443b9344(var_98);
                    }

                    if (rdi_2 & 0x10)
                    {
                        int32_t var_d8_9 = rdi_2 & 0xffffffef;

                        if (var_c0_2)
                            sub_1443b9344(var_c8);
                    }

                    uint128_t* rdx_4 = &var_b8;
                    uint128_t* r8_7 = var_b8;
                    int64_t r9_5 = var_a0_1;

                    if (r9_5 >= 0x10)
                        rdx_4 = r8_7;

                    void* rcx_18 = nullptr;

                    if (var_a8_1)
                    {
                        do
                        {
                            r14_1 = (r14_1 ^ *(rcx_18 + rdx_4)) * 0x100000001b3;
                            rcx_18 += 1;
                        } while (rcx_18 < var_a8_1);
                    }

                    int64_t r14_4 = (r14_1 & *(r12_2 + 0x38)) * 2;
                    int64_t rax_10 = *(r12_2 + 0x20);
                    void* rbx_4 = *(rax_10 + (r14_4 << 3) + 8);
                    void* rcx_19 = *(r12_2 + 0x10);

                    if (rbx_4 == rcx_19)
                        rbx_4 = rcx_19;
                    else
                    {
                        int64_t r14_5 = *(rax_10 + (r14_4 << 3));

                        while (true)
                        {
                            void** rdx_5 = rbx_4 + 0x10;
                            int64_t rdi_4 = rdx_5[2];

                            if (rdx_5[3] >= 0x10)
                                rdx_5 = *rdx_5;

                            uint128_t* rcx_20 = &var_b8;

                            if (r9_5 >= 0x10)
                                rcx_20 = r8_7;

                            int64_t r8_8 = var_a8_1;

                            if (rdi_4 < var_a8_1)
                                r8_8 = rdi_4;

                            if (!memcmp(rcx_20, rdx_5, r8_8) && var_a8_1 >= rdi_4
                                    && var_a8_1 <= rdi_4)
                                break;

                            if (rbx_4 == r14_5)
                                goto label_141fb5920;

                            rbx_4 = *(rbx_4 + 8);
                            r8_7 = var_b8;
                            r9_5 = var_a0_1;
                        }

                        if (!rbx_4)
                        {
                        label_141fb5920:
                            rbx_4 = *(r12_2 + 0x10);
                        }
                    }

                    if (rbx_4 == *(r12_2 + 0x10))
                    {
                        int16_t rax_12 = r12_2[0x48];
                        arg_18 = rax_12;
                        r12_2[0x48] = rax_12 + 1;
                        sub_1400b2b40(&r12_2[4], &var_98, &var_b8, &arg_18);
                        rbx_2 = *(var_98 + 0x30);
                    }
                    else
                        rbx_2 = *(rbx_4 + 0x30);

                    if (arg_10)
                        sub_1443b9344(r15_3);
                }
                else
                {
                    rbx_2 = *(rsi_1 + 0x30);

                    if (arg_10)
                        sub_1443b934c(arg_18);
                }

                rsi = arg_8;
            }
            else
                rbx_2 = *rbx_1;

            if (var_a0_1 >= 0x10)
            {
                void* rcx_23 = var_b8;
                void* rax_15 = rcx_23;

                if (var_a0_1 + 1 >= 0x1000)
                {
                    rcx_23 = *(rcx_23 - 8);

                    if (rax_15 - rcx_23 - 8 > 0x1f)
                    {
                        _invalid_parameter_noinfo_noreturn();
                        /* no return */
                    }
                }

                j_j_free(rcx_23);
            }

            int64_t var_a8_2 = 0;
            int64_t var_a0_2 = 0xf;
            var_b8 = 0;
            *(&arg_8 + 4) = rbx_2;
            arg_8 = 4;
            *(&arg_8 + 6) = 0;
            int64_t* rbx_5 = *(arg2 + 0x58);
            uint64_t rdi_5 = *(arg2 + 0x70);
            int64_t r8_10 = *rbx_5;
            uint64_t rdx_10 = rdi_5 + 8;

            if (rdx_10 > rbx_5[1] - r8_10)
            {
                sub_140092240(rbx_5, rdx_10);
                r8_10 = *rbx_5;
            }

            *(rdi_5 + r8_10) = arg_8;
            *(arg2 + 0x70) += 8;
            uint64_t rdi_6 = *(arg2 + 0x70);
            int64_t* rbx_6 = *(arg2 + 0x58);
            int64_t r8_11 = *rbx_6;
            uint64_t rdx_11 = rdi_6 + 4;

            if (rdx_11 > rbx_6[1] - r8_11)
            {
                sub_140092240(rbx_6, rdx_11);
                r8_11 = *rbx_6;
            }

            *(rdi_6 + r8_11) = *r14;
            *(arg2 + 0x70) += 4;
            sub_140099560(arg2, 4);
            *(arg2 + 0x74) += 1;
        }
    }
    else
        sub_140099ae0(arg2, &data_1450509ec[4], r14, {0});

    var_c8 = nullptr;
    int32_t var_c0_3 = 0;
    return sub_14009a690(arg2, "u0", &rsi[0xc], &var_c8);
}
````
