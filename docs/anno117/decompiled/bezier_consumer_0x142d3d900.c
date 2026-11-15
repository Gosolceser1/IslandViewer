
  int128_t* sub_142d3d900(void* arg1, int128_t* arg2, int32_t arg3, int32_t arg4, int128_t arg5 @ zmm7, float arg6[0x4] @ zmm15, int32_t arg7)

{
    void* rax_1 = sub_142d3d7a0(arg1, arg3, arg4);

    if (rax_1)
    {
        int32_t zmm6[0x4];
        int32_t var_18_1[0x4] = zmm6;
        float var_128;
        int64_t* rax_2;
        int32_t zmm2_2[0x4];
        int32_t zmm3_1[0x4];
        int32_t zmm4_1[0x4];
        int32_t zmm5[0x4];
        int32_t zmm5_1[0x4];
        int32_t zmm7[0x4];
        int32_t zmm9_1[0x4];
        int32_t zmm11_1[0x4];
        float zmm12_1[0x4];
        float zmm13_1[0x4];
        float zmm14_1[0x4];
        rax_2 = sub_14227f480(rax_1, &var_128, arg7, zmm5, zmm6, arg5);
        int32_t zmm7_1[0x4] = __vxorps_xmmdq_xmmdq_xmmdq(zmm7, zmm7);
        int32_t zmm6_2[0x4] = __vmovsd_xmmdq_memq(*rax_2);
        float zmm8_1[0x4] = rax_2[1];
        float zmm1_1[0x4] = zmm6_2 * zmm6_2[0] + zmm7_1[0];
        float zmm0_2[0x4] = zmm1_1 + (zmm8_1 * zmm8_1[0])[0];
        zmm1_1 = __vxorps_xmmdq_xmmdq_xmmdq(zmm1_1, zmm1_1);
        zmm1_1 - zmm0_2[0];
        bool cond:1_1 = zmm1_1 <= zmm0_2[0];
        bool cond:3_1 = zmm1_1 <= zmm0_2[0];
        double var_110_1 = _mm256_cvtsd_f64(zmm6_2[0]);

        if (zmm1_1 > zmm0_2[0])
            zmm0_2 = sqrtf(zmm0_2[0]);
        else
            zmm0_2 = __vsqrtss_xmmdq_xmmdq_xmmd(zmm0_2, zmm0_2[0]);

        __vcomiss_xmmd_xmmd(zmm0_2[0], zmm7_1[0]);
        float var_78_1[0x4] = zmm12_1;
        float var_88_1[0x4] = zmm13_1;
        float var_98_1[0x4] = zmm14_1;
        float var_a8_1[0x4] = arg6;
        float zmm2_3[0x4];
        float zmm3_2[0x4];
        float zmm4_2[0x4];
        int32_t zmm5_2[0x4];
        int32_t zmm9_2[0x4];
        int32_t zmm11_2[0x4];
        float zmm12_2[0x4];
        float zmm13_2[0x4];
        float zmm14_2[0x4];
        float zmm15[0x4];

        if (cond:1_1)
        {
            zmm1_1 = __vxorps_xmmdq_xmmdq_xmmdq(zmm1_1, zmm1_1);
            zmm9_2 = __vxorps_xmmdq_xmmdq_xmmdq(zmm9_1, zmm9_1);
            zmm2_3 = __vxorps_xmmdq_xmmdq_xmmdq(zmm2_2, zmm2_2);
            zmm11_2 = __vxorps_xmmdq_xmmdq_xmmdq(zmm11_1, zmm11_1);
            zmm5_2 = __vxorps_xmmdq_xmmdq_xmmdq(zmm5_1, zmm5_1);
            zmm12_2 = __vxorps_xmmdq_xmmdq_xmmdq(zmm12_1, zmm12_1);
            zmm3_2 = __vxorps_xmmdq_xmmdq_xmmdq(zmm3_1, zmm3_1);
            zmm13_2 = __vxorps_xmmdq_xmmdq_xmmdq(zmm13_1, zmm13_1);
            zmm6_2 = __vxorps_xmmdq_xmmdq_xmmdq(zmm6_2, zmm6_2);
            zmm14_2 = __vxorps_xmmdq_xmmdq_xmmdq(zmm14_1, zmm14_1);
            zmm4_2 = __vxorps_xmmdq_xmmdq_xmmdq(zmm4_1, zmm4_1);
            zmm15 = __vxorps_xmmdq_xmmdq_xmmdq(arg6, arg6);
            zmm8_1 = __vxorps_xmmdq_xmmdq_xmmdq(zmm8_1, zmm8_1);
        }
        else
        {
            zmm0_2 = 0x3f800000 / zmm0_2[0];
            zmm1_1 = zmm0_2 * zmm6_2[0];
            zmm2_3 = zmm0_2 * zmm8_1[0];
            zmm9_2 = zmm0_2 * zmm7_1[0];
            zmm11_2 = zmm9_2;
            zmm5_2 = zmm9_2;
            zmm12_2 = zmm2_3;
            zmm3_2 = zmm2_3;
            zmm13_2 = zmm2_3;
            zmm6_2 = zmm2_3;
            zmm14_2 = zmm1_1;
            zmm4_2 = zmm1_1;
            zmm15 = zmm1_1;
            zmm8_1 = zmm1_1;
        }

        double var_110_2 = _mm256_cvtsd_f64(__vunpcklps_xmmdq_xmmdq_xmmdq(zmm1_1, zmm9_2)[0]);
        zmm0_2 = *(rax_1 + 0x68);
        __vcomiss_xmmd_xmmd(zmm0_2[0], 0.100000001f);
        float var_120;

        if (!cond:3_1)
        {
            zmm6_2 = 0x3dcccccd / zmm0_2[0];
            int32_t zmm6_3[0x4];
            float zmm7_2[0x4];
            float zmm8_2;
            int32_t zmm9_3[0x4];
            zmm6_3 = j_bezier_get_approximation_position(rax_1, &var_128,
                __vminss_xmmdq_xmmdq_xmmd(__vmaxss_xmmdq_xmmdq_xmmd(zmm7_1, (arg7 - zmm6_2[0])[0]),
                    1f)[0],
                0, zmm6_2, zmm9_2);
            double var_100;
            zmm7_1 = j_bezier_get_approximation_position(rax_1, &var_100,
                __vminss_xmmdq_xmmdq_xmmd(__vmaxss_xmmdq_xmmdq_xmmd(zmm7_2, (zmm6_3 + zmm8_2)[0]),
                    1f),
                0, zmm6_3, zmm9_3);
            float zmm9_5[0x4] = var_100 - var_128;
            int32_t var_f8;
            float zmm2_7[0x4] = var_f8 - var_120;
            float var_118_1 = zmm2_7[0];
            __vcomiss_xmmd_memd((zmm9_5 * zmm9_5[0] + zmm7_1[0] + (zmm2_7 * zmm2_7[0])[0])[0],
                9.99999997e-07f);
            zmm5_2 = zmm11_2;
            zmm3_2 = zmm12_2;
            zmm6_2 = zmm13_2;
            zmm4_2 = zmm14_2;
            zmm8_1 = zmm15;
        }

        int32_t var_e8 = var_110_2;
        int32_t var_e4_1 = *(&var_110_2 + 4);
        int128_t zmm2_8 = zmm5_2 * zmm7_1[0];
        int32_t var_c8_1 = (zmm2_8 - zmm3_2[0]);
        int128_t var_d8_1 = data_14638dcc0;
        float var_e0_1 = zmm2_3[0];
        int128_t var_b8_1 = data_14638f530;
        int32_t var_dc_1 = zmm7_1[0];
        int32_t var_c4_1 = (zmm6_2 * zmm7_1[0] - (zmm4_2 * zmm7_1[0]));
        int32_t var_c0_1 = (zmm8_1 - zmm2_8);
        int32_t var_bc_1 = zmm7_1[0];
        float zmm7_3;
        int128_t zmm10_2;
        zmm7_3 = sub_142274d90(&var_128, &var_e8, zmm7_1);
        int32_t var_124;
        int32_t zmm6_6[0x4] = var_124;
        int128_t zmm8_5 = var_128;
        int128_t zmm9_7 = var_120;
        int32_t var_11c;
        int128_t zmm11_4 = var_11c;
        int32_t zmm1_6[0x4] = zmm9_7 * zmm9_7;
        float zmm0_9[0x4] =
            zmm6_6 * zmm6_6[0] + (zmm8_5 * zmm8_5)[0] + zmm1_6[0] + (zmm11_4 * zmm11_4)[0];
        zmm1_6 = __vxorps_xmmdq_xmmdq_xmmdq(zmm1_6, zmm1_6);
        zmm1_6 - zmm0_9[0];
        bool cond:4_1 = zmm1_6 <= zmm0_9[0];

        if (zmm1_6 > zmm0_9[0])
            zmm0_9 = sqrtf(zmm0_9[0]);
        else
            zmm0_9 = __vsqrtss_xmmdq_xmmdq_xmmd(zmm0_9, zmm0_9[0]);

        __vcomiss_xmmd_xmmd(zmm0_9[0], zmm7_3);
        int512_t zmm7_4;
        zmm7_4 = arg5;
        float zmm2_10[0x4];
        float zmm3_5[0x4];
        float zmm4_5[0x4];

        if (cond:4_1)
        {
            zmm1_6 = __vxorps_xmmdq_xmmdq_xmmdq(zmm1_6, zmm1_6);
            zmm2_10 = zmm1_6;
            zmm3_5 = zmm1_6;
            zmm4_5 = zmm1_6;
        }
        else
        {
            zmm0_9 = zmm10_2 / zmm0_9[0];
            zmm1_6 = zmm0_9 * zmm8_5;
            zmm4_5 = zmm0_9 * zmm6_6[0];
            zmm3_5 = zmm0_9 * zmm9_7;
            zmm2_10 = zmm0_9 * zmm11_4;
        }

        *arg2 = __vinsertps_xmmdq_xmmdq_xmmdq_immb(
            __vinsertps_xmmdq_xmmdq_xmmdq_immb(
                __vinsertps_xmmdq_xmmdq_xmmdq_immb(zmm1_6, zmm4_5, 0x10), zmm3_5, 0x20),
            zmm2_10, 0x30);
    }
    else
        *arg2 = *data_146c4ed60;

    return arg2;
}
````
