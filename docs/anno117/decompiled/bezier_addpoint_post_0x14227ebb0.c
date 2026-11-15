/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): WRONG name 'addpoint_post': the tessellator (CalculateApproximation target); rebuilds the 24-byte array at +0x38, writes +0x2c and total length +0x68. */
  uint64_t sub_14227ebb0(void* arg1, char arg2, int64_t* arg3, int32_t arg4[0x4] @ zmm0, int32_t arg5[0x4] @ zmm6, int128_t arg6 @ zmm7, int128_t arg7 @ zmm8)

{
    void* r13 = arg1;
    int32_t r12 = 0;
    int32_t i = 0;
    *(arg1 + 0x68) = 0;
    int64_t r9_1 = *(arg1 + 0x10) - *(arg1 + 8);
    *(arg1 + 0x2c) = arg2;
    int64_t r15_2 = r9_1 / 0x3c;
    int32_t zmm12[0x4];
    int32_t zmm15[0x4];

    if (r15_2 > 0)
    {
        do
        {
            arg4 = sub_14227e690(r13, i);
            i += 1;
        } while (i < r15_2);
    }

    int32_t (* r9_2)[0x4] = *(r13 + 0x40);
    int64_t* r14 = r13 + 0x38;
    int32_t (* r8)[0x4] = *r14;
    int64_t rax_3;
    int64_t rdx_2;
    rdx_2 = HIGHQ(0x2aaaaaaaaaaaaaab * (r9_2 - r8));
    rax_3 = LOWQ(0x2aaaaaaaaaaaaaab * (r9_2 - r8));
    int64_t rdx_3 = rdx_2 >> 2;

    if (rdx_3 != -((rdx_3 >> 0x3f)))
    {
        r14[1] = r8;
        r9_2 = r8;
    }

    int32_t var_a0;
    int32_t arg_10;

    if (r15_2 != 1)
    {
        int32_t zmm0_1[0x4] = *(r13 + 0x24);
        int32_t var_48_1[0x4] = arg5;
        int32_t zmm6[0x4] = __vxorps_xmmdq_xmmdq_xmmdq(arg5, arg5);
        __vcomiss_xmmd_xmmd(zmm0_1[0], zmm6[0]);

        if (r15_2 > 1)
        {
            int32_t r9_3 = r15_2 - 1;
            arg_10 = r9_3;
            int32_t rsi_1 = 0;
            int64_t var_9c;
            int32_t arg_20;

            if (r9_3 > 0)
            {
                double* rdi = nullptr;

                do
                {
                    int64_t rcx_5 = *(r13 + 8);
                    var_a0 = _mm256_cvtsd_f64(__vmovsd_xmmdq_memq(*(rdi + rcx_5))[0]);
                    *(&var_9c + 4) = *(rdi + rcx_5 + 8);
                    float var_94_2 = *(rdi + rcx_5 + 0x18) + *(rdi + rcx_5);
                    float var_90_2 = *(rdi + rcx_5 + 0x1c) + *(rdi + rcx_5 + 4);
                    float var_8c_2 = *(rdi + rcx_5 + 0x20) + *(rdi + rcx_5 + 8);
                    int32_t var_88_1 = (*(rdi + rcx_5 + 0x3c) + *(rdi + rcx_5 + 0x48));
                    float var_84_1 = *(rdi + rcx_5 + 0x4c) + *(rdi + rcx_5 + 0x40);
                    float var_80_1 = *(rdi + rcx_5 + 0x50) + *(rdi + rcx_5 + 0x44);
                    double var_7c_1 =
                        _mm256_cvtsd_f64(__vmovsd_xmmdq_memq(*(rdi + rcx_5 + 0x3c))[0]);
                    int32_t var_74_1 = *(rdi + rcx_5 + 0x44);
                    zmm6 = sub_14227fa80(r13, &var_a0, r14, rsi_1, zmm6, zmm12, zmm15);

                    if (arg3)
                    {
                        int64_t rax_10;
                        int64_t rdx_8;
                        rdx_8 = HIGHQ(0x2aaaaaaaaaaaaaab * (*(r13 + 0x40) - *r14));
                        rax_10 = LOWQ(0x2aaaaaaaaaaaaaab * (*(r13 + 0x40) - *r14));
                        int64_t rdx_9 = rdx_8 >> 2;
                        int32_t* rax_13 = arg3[1];
                        arg_20 = rdx_9 + (rdx_9 >> 0x3f) - 1;

                        if (rax_13 == arg3[2])
                            sub_14041d6c0(arg3, rax_13, &arg_20);
                        else
                        {
                            *rax_13 = rdx_9 + (rdx_9 >> 0x3f) - 1;
                            arg3[1] += 4;
                        }
                    }

                    rsi_1 += 1;
                    rdi += 0x3c;
                } while (rsi_1 < r9_3);

                r12 = 0;
                r9_3 = arg_10;
            }

            if (*(r13 + 0x2c))
            {
                double* rdx_13 = *(r13 + 8);
                int64_t rcx_10 = r15_2 * 0x3c;
                var_a0 = _mm256_cvtsd_f64(__vmovsd_xmmdq_memq(*(rcx_10 + rdx_13 - 0x3c))[0]);
                *(&var_9c + 4) = *(rcx_10 + rdx_13 - 0x34);
                float var_94_3 = *(rcx_10 + rdx_13 - 0x3c) + *(rcx_10 + rdx_13 - 0x24);
                float var_90_3 = *(rcx_10 + rdx_13 - 0x20) + *(rcx_10 + rdx_13 - 0x38);
                float var_8c_3 = *(rcx_10 + rdx_13 - 0x1c) + *(rcx_10 + rdx_13 - 0x34);
                float var_88_2 = *(rdx_13 + 0xc) + *rdx_13;
                float var_84_2 = *(rdx_13 + 4) + rdx_13[2];
                float var_80_2 = rdx_13[1] + *(rdx_13 + 0x14);
                double var_7c_2 = _mm256_cvtsd_f64(__vmovsd_xmmdq_memq(*rdx_13)[0]);
                int32_t var_74_2 = rdx_13[1];
                zmm6 = sub_14227fa80(r13, &var_a0, r14, r9_3, zmm6, zmm12, zmm15);
            }

            int64_t r8_6 = r14[1];
            void* rbx_1 = *r14;
            int32_t i_1 = 0;

            if ((r8_6 - rbx_1) / 0x18 > 0)
            {
                int64_t rsi_2 = 0;

                do
                {
                    int64_t rdi_1 = rsi_2 * 3;

                    if (rsi_2)
                    {
                        int128_t zmm3_3 =
                            *(rbx_1 + (rdi_1 << 3) + 4) - *(rbx_1 + (rdi_1 << 3) - 0x14);
                        int128_t zmm2_3 =
                            *(rbx_1 + (rdi_1 << 3) + 8) - *(rbx_1 + (rdi_1 << 3) - 0x10);
                        int128_t zmm4_3 =
                            *(rbx_1 + (rdi_1 << 3) + 0xc) - *(rbx_1 + (rdi_1 << 3) - 0xc);
                        float zmm1_4[0x4] = zmm3_3 * zmm3_3;
                        zmm0_1 = zmm2_3 * zmm2_3 + zmm1_4[0] + (zmm4_3 * zmm4_3)[0];

                        if (__vxorps_xmmdq_xmmdq_xmmdq(zmm1_4, zmm1_4) > zmm0_1[0])
                            zmm0_1 = sqrtf(zmm0_1[0]);
                        else
                            zmm0_1 = __vsqrtss_xmmdq_xmmdq_xmmd(zmm0_1, zmm0_1[0]);

                        zmm0_1 = zmm0_1 + *(rbx_1 + (rdi_1 << 3) - 0x18);
                    }
                    else
                        zmm0_1 = zmm6;

                    *(rbx_1 + (rdi_1 << 3)) = zmm0_1[0];
                    r8_6 = r14[1];
                    rbx_1 = *r14;
                    i_1 += 1;
                    rsi_2 += 1;
                } while (i_1 < (r8_6 - rbx_1) / 0x18);
            }

            int64_t rcx_17 = *(r13 + 0x10) - *(r13 + 8);
            int32_t r11_1 = 0;
            int64_t rax_23;
            int64_t rdx_21;
            rdx_21 = HIGHQ(-0x7777777777777777 * rcx_17);
            rax_23 = LOWQ(-0x7777777777777777 * rcx_17);
            int32_t zmm5_1[0x4] = zmm6;
            int64_t rdx_23 = (rdx_21 + rcx_17) >> 5;

            if (rdx_23 != -((rdx_23 >> 0x3f)))
            {
                int512_t zmm7;
                zmm7 = 0x3f800000;
                int512_t zmm8;
                zmm8 = 0x3a83126f;
                int64_t rsi_3 = 0;

                while (true)
                {
                    int64_t r15_3 = r12;
                    arg_20 = rsi_3;
                    int32_t rdi_2 = r12;
                    int32_t zmm4_4[0x4] = zmm5_1;
                    int32_t r9_5 = r12;
                    int64_t r10_1 = rsi_3;
                    int64_t rdx_27 = (r8_6 - rbx_1) / 0x18;

                    if (r15_3 < rdx_27)
                    {
                        int32_t (* rcx_20)[0x4] = rbx_1 + rsi_3 * 0x18;

                        while (true)
                        {
                            zmm0_1 = *rcx_20;
                            int32_t temp4_1 = rcx_20[1][0];

                            if (temp4_1 != r11_1)
                            {
                                __vcomiss_xmmd_xmmd(0.00100000005f, zmm0_1[0]);
````

                                r12 = r9_5;
                                rsi_3 = r10_1;

                                if (temp4_1 > r11_1)
                                    zmm4_4 = zmm0_1;
                                else if (r15_3 >= rdx_27)
                                    break;
                            }
                            else
                            {
                                r9_5 += 1;
                                r10_1 += 1;
                                rcx_20 = &(*rcx_20)[6];
                                zmm4_4 = zmm0_1;

                                if (r9_5 < rdx_27)
                                    continue;
                            }

                            int64_t r9_7 = arg_20 * 0x18;

                            do
                            {
                                int32_t (* rax_32)[0x4] = rbx_1 + r9_7;

                                if (*(rbx_1 + r9_7 + 0x10) != r11_1)
                                    break;

                                rdi_2 += 1;
                                r9_7 += 0x18;
                                (*rax_32)[5] = __vminss_xmmdq_xmmdq_xmmd(
                                    __vmaxss_xmmdq_xmmdq_xmmd(zmm6,
                                        ((*rax_32 - zmm5_1[0]) / (zmm4_4 - zmm5_1[0])[0])),
                                    1f)[0];
                                r8_6 = r14[1];
                                rbx_1 = *r14;
                            } while (rdi_2 < (r8_6 - rbx_1) / 0x18);

                            r13 = arg1;
                            break;
                        }
                    }

                    r11_1 += 1;
                    zmm5_1 = zmm4_4;

                    if (r11_1 >= (*(r13 + 0x10) - *(r13 + 8)) / 0x3c)
                        break;
                }

                zmm8 = arg7;
                zmm7 = arg6;
            }
        }
    }
    else
    {
        double* rax_6 = *(r13 + 8);
        int32_t temp0[0x4] = __vxorps_xmmdq_xmmdq_xmmdq(arg4, arg4);
        var_a0 = temp0[0];
        int32_t var_8c_1 = temp0[0];
        int32_t zmm0[0x4] = __vmovsd_xmmdq_memq(*rax_6);
        int32_t rax_7 = rax_6[1];
        double var_9c_1 = _mm256_cvtsd_f64(zmm0[0]);
        int32_t var_94_1 = rax_7;

        if (r9_2 == r14[2])
            sub_14051a760(r14, r9_2, &var_a0);
        else
        {
            zmm0 = var_a0;
            double temp0_3 = __vmovsd_xmmdq_memq(0);
            *r9_2 = zmm0;
            r9_2[1][0] = _mm256_cvtsd_f64(temp0_3);
            r14[1] += 0x18;
        }

        if (arg3)
        {
            int32_t* rdx_6 = arg3[1];
            arg_10 = 0;

            if (rdx_6 == arg3[2])
                sub_14041d6c0(arg3, rdx_6, &arg_10);
            else
            {
                *rdx_6 = 0;
                arg3[1] += 4;
            }
        }
    }
    int64_t rax_38;
    int64_t rdx_35;
    rdx_35 = HIGHQ(0x2aaaaaaaaaaaaaab * (r14[1] - *r14));
    rax_38 = LOWQ(0x2aaaaaaaaaaaaaab * (r14[1] - *r14));
    int64_t rdx_36 = rdx_35 >> 2;
    uint64_t result = rdx_36 >> 0x3f;

    if (rdx_36 != -(result))
    {
        result = *(r13 + 0x40);
        *(r13 + 0x68) = *(result - 0x18);
    }

    return result;
}
````
