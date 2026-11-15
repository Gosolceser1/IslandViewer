/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): WRONG: Luau class registrar for "FxPingPong" (same template as 0x1440e8370), not a BezierPath stub. */
  int64_t* sub_1440ea2f0(int64_t* arg1, int64_t arg2, int64_t* arg3, int64_t arg4, int32_t arg5)

{
    int64_t* arg_18 = arg3;
    int64_t* arg_8 = arg1;
    int64_t var_38 = *arg3;
    int32_t rax_1 = arg3[1];
    arg3[1] = 0;
    int32_t var_30 = rax_1;
    int32_t rax_2 = *(arg3 + 0xc);
    *(arg3 + 0xc) = 0;
    int32_t var_2c = rax_2;
    sub_140e7d8d0(arg1, "FxPingPong", &var_38);
    int32_t zmm0[0x4];
    int32_t zmm1[0x4];
    int512_t zmm2;
    zmm0 = sub_140e7d450(arg1, "FxPingPong", 1, arg5);
    arg1[1] += 1;
    int32_t zmm0_1[0x4];
    int32_t zmm1_1[0x4];
    int512_t zmm2_1;
    zmm0_1 = sub_144be98c0(*arg1, sub_140dc4a40, "__tostring", 0, zmm0, zmm1, zmm2, 0);
    char* rsi = *arg1;
    int32_t rbp_2 = (*(rsi + 8) - *(rsi + 0x10)) >> 4;
    int32_t zmm1_2[0x4];
    int512_t zmm2_2;
    zmm1_2 = sub_144be9730(rsi, "__tostring", 0xa, zmm0_1, zmm1_1, zmm2_1);
    char rax_3 = rsi[1];

    if (rax_3 & 4)
    {
        rsi[1] = rax_3 & 0xfb;
        void* rcx_3 = *(rsi + 0x18);
        *(rsi + 0x68) = *(rcx_3 + 0x30);
        *(rcx_3 + 0x30) = rsi;
    }

    int128_t* rax_6 = *(rsi + 8);
    int32_t (* r8_3)[0x4] = &rax_6[-2];

    if (rax_6 > r8_3)
    {
        int128_t* rdx = &rax_6[-1];

        do
        {
            *rax_6 = *rdx;
            rax_6 -= 0x10;
            rdx = &rdx[-1];
        } while (rax_6 > r8_3);
    }

    int32_t zmm0_3[0x4] = **(rsi + 8);
    *r8_3 = zmm0_3;
    sub_144bea080(rsi, rbp_2 - 1, zmm2_2, zmm0_3, zmm1_2);
    int32_t zmm0_4[0x4];
    int32_t zmm1_3[0x4];
    int512_t zmm2_3;
    zmm0_4 = sub_140e7bef0(arg1, "FxPingPong", arg5);
    arg1[1] += 1;
    int32_t zmm0_5[0x4];
    int32_t zmm1_4[0x4];
    int512_t zmm2_4;
    zmm0_5 = sub_144be98c0(*arg1, sub_140dc4a40, "__tostring", 0, zmm0_4, zmm1_3, zmm2_3, 0);
    char* rsi_1 = *arg1;
    int32_t rbp_5 = (*(rsi_1 + 8) - *(rsi_1 + 0x10)) >> 4;
    int32_t zmm1_5[0x4];
    int512_t zmm2_5;
    zmm1_5 = sub_144be9730(rsi_1, "__tostring", 0xa, zmm0_5, zmm1_4, zmm2_4);
    char rax_8 = rsi_1[1];

    if (rax_8 & 4)
    {
        rsi_1[1] = rax_8 & 0xfb;
        void* rcx_8 = *(rsi_1 + 0x18);
        *(rsi_1 + 0x68) = *(rcx_8 + 0x30);
        *(rcx_8 + 0x30) = rsi_1;
    }

    int128_t* rax_11 = *(rsi_1 + 8);
    int32_t (* rcx_9)[0x4] = &rax_11[-2];

    if (rax_11 > rcx_9)
    {
        int128_t* r8_5 = &rax_11[-1];

        do
        {
            *rax_11 = *r8_5;
            rax_11 -= 0x10;
            r8_5 = &r8_5[-1];
        } while (rax_11 > rcx_9);
    }

    int32_t zmm0_7[0x4] = **(rsi_1 + 8);
    *rcx_9 = zmm0_7;
    int32_t zmm0_8[0x4];
    int32_t zmm1_6[0x4];
    int512_t zmm2_6;
    zmm0_8 = sub_144bea080(rsi_1, rbp_5 - 1, zmm2_5, zmm0_7, zmm1_5);
    int32_t zmm1_7[0x4];
    int512_t zmm2_7;
    zmm1_7 = sub_140e7bb40(arg1, "FxPingPong", arg5, zmm0_8, zmm1_6, zmm2_6);
    arg1[1] += 1;
    void* rdx_3 = *arg1;
    char rax_13 = *(rdx_3 + 1);

    if (rax_13 & 4)
    {
        *(rdx_3 + 1) = rax_13 & 0xfb;
        void* rcx_12 = *(rdx_3 + 0x18);
        *(rdx_3 + 0x68) = *(rcx_12 + 0x30);
        *(rcx_12 + 0x30) = rdx_3;
    }

    int128_t* rax_16 = *(rdx_3 + 8);
    *rax_16 = rax_16[-1];
    *(rdx_3 + 8) += 0x10;
    int32_t zmm1_8[0x4];
    int512_t zmm2_8;
    zmm1_8 = sub_140b940a0(*arg1, 0xfffffffe, 0x57a, zmm1_7, zmm2_7);
    void* rdx_4 = *arg1;
    char rax_17 = *(rdx_4 + 1);

    if (rax_17 & 4)
    {
        *(rdx_4 + 1) = rax_17 & 0xfb;
        void* rcx_14 = *(rdx_4 + 0x18);
        *(rdx_4 + 0x68) = *(rcx_14 + 0x30);
        *(rcx_14 + 0x30) = rdx_4;
    }

    int128_t* rax_20 = *(rdx_4 + 8);
    *rax_20 = rax_20[-1];
    *(rdx_4 + 8) += 0x10;
    int32_t zmm0_13[0x4];
    int32_t zmm1_9[0x4];
    zmm0_13 = sub_140b940a0(*arg1, 0xfffffffd, 0x57a, zmm1_8, zmm2_8);
    int32_t zmm0_14[0x4];
    int32_t zmm1_10[0x4];
    zmm0_14 = sub_140b93a00(*arg1, 0xffffd8f0, arg4, zmm0_13, zmm1_9);
    char* rcx_17 = *arg1;
    void* rax_22 = *(rcx_17 + 8) - 0x10;

    if (rax_22 == &data_1458f7328 || *(rax_22 + 0xc))
    {
        int32_t zmm0_15[0x4];
        int32_t zmm1_11[0x4];
        zmm0_15 = sub_140b93a00(rcx_17, 0xffffffff, 0xc1a, zmm0_14, zmm1_10);
        int32_t zmm1_12[0x4];
        int512_t zmm2_9;
        zmm1_12 = sub_140b93a00(*arg1, 0xffffffff, 0xc07, zmm0_15, zmm1_11);
        int32_t zmm1_13[0x4];
        int512_t zmm2_10;
        zmm1_13 = sub_140b940a0(*arg1, 0xfffffffa, 0xdad, zmm1_12, zmm2_9);
        int32_t zmm1_14[0x4];
        int512_t zmm2_11;
        zmm1_14 = sub_140b940a0(*arg1, 0xfffffffc, 0xdad, zmm1_13, zmm2_10);
        int32_t zmm1_15[0x4];
        int512_t zmm2_12;
        zmm1_15 = sub_140b940a0(*arg1, 0xfffffffe, 0xdad, zmm1_14, zmm2_11);
        void* rdx_5 = *arg1;
        char rax_23 = *(rdx_5 + 1);

        if (rax_23 & 4)
        {
            *(rdx_5 + 1) = rax_23 & 0xfb;
            void* rcx_22 = *(rdx_5 + 0x18);
            *(rdx_5 + 0x68) = *(rcx_22 + 0x30);
            *(rcx_22 + 0x30) = rdx_5;
        }

        int128_t* rax_26 = *(rdx_5 + 8);
        *rax_26 = rax_26[-1];
        *(rdx_5 + 8) += 0x10;
        int32_t zmm1_16[0x4];
        int512_t zmm2_13;
        zmm1_16 = sub_140b940a0(*arg1, 0xffffd8f0, 0xa0f0708e, zmm1_15, zmm2_12);
        void* rdx_6 = *arg1;
        char rax_27 = *(rdx_6 + 1);

        if (rax_27 & 4)
        {
            *(rdx_6 + 1) = rax_27 & 0xfb;
            void* rcx_24 = *(rdx_6 + 0x18);
            *(rdx_6 + 0x68) = *(rcx_24 + 0x30);
            *(rcx_24 + 0x30) = rdx_6;
        }

        int128_t* rax_30 = *(rdx_6 + 8);
        *rax_30 = rax_30[-2];
        *(rdx_6 + 8) += 0x10;
        int32_t zmm1_17[0x4];
        int512_t zmm2_14;
        zmm1_17 = sub_140b940a0(*arg1, 0xffffd8f0, 0xa0f0708f, zmm1_16, zmm2_13);
        void* r8_8 = *arg1;
        char rax_31 = *(r8_8 + 1);

        if (rax_31 & 4)
````

        {
            *(r8_8 + 1) = rax_31 & 0xfb;
            void* rcx_26 = *(r8_8 + 0x18);
            *(r8_8 + 0x68) = *(rcx_26 + 0x30);
            *(rcx_26 + 0x30) = r8_8;
        }

        int128_t* rax_34 = *(r8_8 + 8);
        *rax_34 = rax_34[-3];
        *(r8_8 + 8) += 0x10;
        sub_140b940a0(*arg1, 0xffffd8f0, 0xa0f0708c, zmm1_17, zmm2_14);
    }
    else
        *(rcx_17 + 8) = rax_22;

    int32_t rcx_29 = arg3[1] - *(arg3 + 0xc);

    if (rcx_29 > 0)
    {
        int32_t rcx_30 = ~rcx_29;
        void* rax_35 = *arg3;

        if (rcx_30 < 0)
            *(rax_35 + 8) += (rcx_30 + 1) << 4;
        else
        {
            int64_t r9_2 = rcx_30 * 2;
            int64_t r8_9 = *(rax_35 + 0x10);
            void* i = *(rax_35 + 8);

            while (i < r8_9 + (r9_2 << 3))
            {
                *(i + 0xc) = 0;
                *(rax_35 + 8) += 0x10;
                i = *(rax_35 + 8);
                r8_9 = *(rax_35 + 0x10);
            }

            *(rax_35 + 8) = r8_9 + (r9_2 << 3);
        }
    }

    return arg1;
}
````
