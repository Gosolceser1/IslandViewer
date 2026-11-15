/* Anno 117 0x143c68060 u0_sampler_caller — OBSERVED: calls 0x143c68550; reached from 0x14317b290 (vtable 0x145775db0 slot 66) | Binary Ninja HLIL via MCP (all pages) (303 insns); see the doc that cites this file. */
---
tool: "bn_function_decompile"
function: "0x143c68060"
arch: "x86_64"
name: "sub_143c68060"
platform: "windows-x86_64"
language: "Pseudo C"
offset: 0
limit: 1000
count: 268
total: 268
nextOffset: null
truncated: false
needsUpdate: false
---

````bn-pseudoc
  uint64_t sub_143c68060(void* arg1)

{
    int64_t* rbx = *(arg1 + 0x20);
    int64_t rdi = *(arg1 + 0x28);

    if (rbx != rdi)
    {
        do
        {
            sub_1423349b0(rbx);
            rbx = &rbx[3];
        } while (rbx != rdi);

        *(arg1 + 0x28) = *(arg1 + 0x20);
    }

    uint64_t result;
    int32_t zmm1[0x4];
    result = sub_142eabe60();

    if (result != 3)
    {
        result = sub_142c98000();
        uint64_t result_1 = result;

        if (result)
        {
            int32_t zmm0_1[0x4];
            result = sub_140477660();

            if (result)
            {
                int64_t rax_2;
                int64_t rdx_1;
                rdx_1 = HIGHQ(0xe38e38e38e38e39 * (*(result_1 + 0x288) - *(result_1 + 0x280)));
                rax_2 = LOWQ(0xe38e38e38e38e39 * (*(result_1 + 0x288) - *(result_1 + 0x280)));
                int64_t r9_2 = rdx_1 >> 3;
                int64_t r9_3 = r9_2 + (r9_2 >> 0x3f);
                int64_t rbx_1 = *(arg1 + 0x28);
                int64_t r10_1 = *(arg1 + 0x20);
                int64_t rcx_7 = (rbx_1 - r10_1) / 0x18;
                int32_t i_6 = 0;

                if (r9_3 < rcx_7)
                {
                    int64_t* rbp_1 = r10_1 + r9_3 * 0x18;
                    int64_t* rsi_1 = rbp_1;

                    if (rbp_1 != rbx_1)
                    {
                        do
                        {
                            zmm0_1 = sub_1423349b0(rsi_1);
                            rsi_1 = &rsi_1[3];
                        } while (rsi_1 != rbx_1);
                    }

                    *(arg1 + 0x28) = rbp_1;
                }
                else if (r9_3 > rcx_7)
                {
                    int64_t rax_9;
                    int64_t rdx_3;
                    rdx_3 = HIGHQ(0x2aaaaaaaaaaaaaab * (*(arg1 + 0x30) - r10_1));
                    rax_9 = LOWQ(0x2aaaaaaaaaaaaaab * (*(arg1 + 0x30) - r10_1));
                    int64_t rdx_4 = rdx_3 >> 2;

                    if (r9_3 <= rdx_4 + (rdx_4 >> 0x3f))
                    {
                        int64_t i_7 = r9_3 - rcx_7;

                        if (r9_3 != rcx_7)
                        {
                            int64_t i;

                            do
                            {
                                __builtin_memset(rbx_1, 0, 0x18);
                                rbx_1 += 0x18;
                                i = i_7;
                                i_7 -= 1;
                            } while (i != 1);
                        }

                        *(arg1 + 0x28) = rbx_1;
                    }
                    else
                        zmm0_1 = j_sub_15115ecc0(arg1 + 0x20, r9_3);
                }

                int32_t var_68 = __vxorps_xmmdq_xmmdq_xmmdq(zmm0_1, zmm0_1);
                int64_t var_60_1;
                __builtin_memset(&var_60_1, 0, 0x28);
                int64_t* rax_12 = sub_144f79c90(0x110);
                *rax_12 = rax_12;
                rax_12[1] = rax_12;
                int64_t var_38_1 = 7;
                int64_t var_30_1 = 8;
                var_68 = 0x3f800000;
                int64_t** i_5;
                int64_t rcx_10;
                i_5 = sub_144f79c90(0x80);
                int64_t** i_1 = i_5;
                int64_t** i_4;
                int64_t** i_8 = i_4;
                int128_t var_48;
                int64_t r8_5 = (*(&var_48 + 8) - i_8) >> 3;

                if (r8_5)
                    sub_1403b66d0(rcx_10, i_8, r8_5);

                i_4 = i_1;
                void* rax_13 = &i_1[0x10];
                var_48 = rax_13;
                *(&var_48 + 8) = rax_13;

                for (; i_1 != rax_13; i_1 = &i_1[1])
                    *i_1 = rax_12;

                int64_t r8_6 = *(result_1 + 0x280);
                int64_t rax_14;
                int64_t rdx_7;
                rdx_7 = HIGHQ(0xe38e38e38e38e39 * (*(result_1 + 0x288) - r8_6));
                rax_14 = LOWQ(0xe38e38e38e38e39 * (*(result_1 + 0x288) - r8_6));
                int64_t rdx_8 = rdx_7 >> 3;

                if (rdx_8 != -((rdx_8 >> 0x3f)))
                {
                    uint64_t i_2 = 0;
                    int64_t rdx_20;

                    do
                    {
                        uint64_t rax_18 = i_2 * 0x12;
                        int32_t rcx_13 = *(r8_6 + (rax_18 << 3) + 4);
                        int32_t rax_19 = *(r8_6 + (rax_18 << 3));

                        if (rax_19 >= 0 && rcx_13 >= 0 && rax_19 < *(result + 0x98)
                            && rcx_13 < *(result + 0xa0))
                        {
                            int32_t temp3_1;
                            int32_t temp4_1;
                            temp3_1 = HIGHD(rax_19);
                            temp4_1 = LOWD(rax_19);
                            int32_t rdx_11 = temp3_1 & 0xf;
                            int32_t rax_21 = temp4_1 + rdx_11;
                            int32_t temp5_1;
                            int32_t temp6_1;
                            temp5_1 = HIGHD(rcx_13);
                            temp6_1 = LOWD(rcx_13);
                            int32_t rdx_13 = temp5_1 & 0xf;
                            int32_t rax_26 = temp6_1 + rdx_13;
                            int64_t rdx_15 = ((rax_26 >> 4) * *(result + 0x9c) + (rax_21 >> 4)) * 2;
                            int64_t rcx_18 = *(result + 0xa8);
                            int64_t r8_9 = *(rcx_18 + (rdx_15 << 3) + 8);
                            int16_t rax_29;

                            if (r8_9)
                                rax_29 = *(r8_9 + (((((rax_26 & 0xf) - rdx_13) << 4)
                                    + (rax_21 & 0xf) - rdx_11) << 1));
                            else
                                rax_29 = *(rcx_18 + (rdx_15 << 3));

                            if (rax_29)
                            {
                                uint16_t arg_8 = rax_29 >> 6 & 0x7f;
                                void* var_78;
                                void** rax_34;
                                rax_34 = j_sub_151136300(&var_68, &var_78, &arg_8, zmm1);
                                void* rbx_2 = *rax_34;
                                uint64_t rcx_20 = *(rbx_2 + 0x108);

                                if (rcx_20 >= 0x3c)
                                {
                                    if (rcx_20 <= 0x3c || *(rbx_2 + 0x20) <= rcx_20)
                                    {
                                        int32_t temp7_1;
                                        int32_t temp8_1;
                                        temp7_1 = HIGHD((rcx_20 + 1) * 3);
                                        temp8_1 = LOWD((rcx_20 + 1) * 3);
                                        int64_t r14_1 = (temp8_1 - temp7_1) >> 1;
                                        uint64_t rax_41 = 4 * r14_1;

                                        if ((4 * r14_1) >> 0x40 != {0})
                                            rax_41 = -1;

                                        int128_t* rax_42 = j_sub_144f79c90(rax_41);
                                        int64_t rax_43 = *(rbx_2 + 0x108);
                                        int32_t* rsi_3;

                                        if (rax_43 <= 0x3c)
                                            rsi_3 = rbx_2 + 0x18;
                                        else
                                            rsi_3 = *(rbx_2 + 0x18);

                                        zmm1 = sub_145243590(rax_42, rsi_3, rax_43 << 2);
                                        rcx_20 = *(rbx_2 + 0x108);

                                        if (rcx_20 > 0x3c)
                                        {
                                            j_j_free(rsi_3);
                                            rcx_20 = *(rbx_2 + 0x108);
                                        }

                                        *(rbx_2 + 0x18) = rax_42;
                                        *(rbx_2 + 0x20) = r14_1;
                                    }

                                    *(rbx_2 + 0x108) = rcx_20 + 1;
                                    *(*(rbx_2 + 0x18) + (rcx_20 << 2)) = i_6;
                                }
                                else
                                {
                                    *(rbx_2 + 0x108) = rcx_20 + 1;
                                    *(rbx_2 + (rcx_20 << 2) + 0x18) = i_6;
                                }
                            }
                        }

                        i_6 += 1;
                        r8_6 = *(result_1 + 0x280);
                        i_2 = i_6;
                        int64_t rax_46;
                        int64_t rdx_19;
                        rdx_19 = HIGHQ(0xe38e38e38e38e39 * (*(result_1 + 0x288) - r8_6));
                        rax_46 = LOWQ(0xe38e38e38e38e39 * (*(result_1 + 0x288) - r8_6));
                        rdx_20 = rdx_19 >> 3;
                    } while (i_2 < rdx_20 + (rdx_20 >> 0x3f));
                }

                void* rax_49 = sub_140477660();
                TEB* gsbase;
                int64_t rbp_3 = *gsbase->ThreadLocalStoragePointer;
                int64_t r14_2 = *(0x1f0 + rbp_3);
                void* i_3 = *(rax_49 + 0x80);

                for (int64_t rsi_4 = *(rax_49 + 0x88); i_3 != rsi_4; i_3 += 0x10)
                {
                    int64_t rax_50 = *(i_3 + 8);

                    if (rax_50)
                    {
                        *(0x1f0 + rbp_3) = rax_50;
                        int128_t zmm8;
                        int128_t zmm9;
                        int128_t zmm10;
                        int128_t zmm11;
                        int128_t zmm12;
                        int128_t zmm13;
                        int128_t zmm14;
                        int32_t zmm15[0x4];
                        zmm8 = sub_143c68550(arg1, &var_68, zmm8, zmm9, zmm10, zmm11, zmm12, zmm13,
                            zmm14, zmm15);
                    }
                }

                *(0x1f0 + *gsbase->ThreadLocalStoragePointer) = r14_2;
                sub_143cc1f10(sub_1403b6460(&i_4), rax_12);
                return j_j_free(rax_12);
            }
        }
    }

    return result;
}
````
