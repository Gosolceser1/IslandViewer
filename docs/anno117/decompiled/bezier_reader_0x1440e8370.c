/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): WRONG name: Luau class (usertype) registrar for "BezierPath", same template as 0x1440ec190 "Fx"; reads no asset data. */
  int64_t* sub_1440e8370(int64_t* arg1, int32_t arg2[0x4] @ zmm1, int64_t* arg3, int32_t arg4, int32_t arg5[0x4] @ zmm0, int512_t arg6 @ zmm2)

{
    int64_t* arg_18 = arg3;
    int64_t* arg_8 = arg1;
    int64_t var_48 = *arg3;
    int32_t rax_1 = arg3[1];
    arg3[1] = 0;
    int32_t var_40 = rax_1;
    int32_t rax_2 = *(arg3 + 0xc);
    *(arg3 + 0xc) = 0;
    int32_t var_3c = rax_2;
    sub_140e7d8d0(arg1, "BezierPath", &var_48);
    char* rdi = *arg1;
    int32_t rbp_2 = (*(rdi + 8) - *(rdi + 0x10)) >> 4;
    int32_t zmm0[0x4];
    int32_t zmm1[0x4];
    zmm0 = sub_144be9730(rdi, "BezierPath", 0xa, arg5, arg2, arg6);
    char rax_3 = rdi[1];
    int64_t r8_1 = *(rdi + 8);

    if (rax_3 & 4)
    {
        rdi[1] = rax_3 & 0xfb;
        void* rcx_1 = *(rdi + 0x18);
        *(rdi + 0x68) = *(rcx_1 + 0x30);
        *(rcx_1 + 0x30) = rdi;
        r8_1 = *(rdi + 8);
    }

    int64_t* rax_7;

    if (rbp_2 > 0)
    {
        int64_t* rdx_3 = ((rbp_2 - 1) << 4) + *(rdi + 0x10);
        rax_7 = &data_1458f7328;

        if (rdx_3 < r8_1)
            rax_7 = rdx_3;
    }
    else if (rbp_2 <= 0xffffd8f0)
        rax_7 = sub_144be8a90(rdi, rbp_2);
    else
        rax_7 = (rbp_2 << 4) + r8_1;

    void* rdi_1 = *(rdi + 8);
    int128_t* rax_10;
    int32_t zmm1_1[0x4];
    rax_10 = sub_144bf4de0(*rax_7, rdi_1 - 0x10, zmm0, zmm1);
    *(rdi_1 - 0x10) = *rax_10;
    void* rdx_6 = *arg1;
    void* rax_12 = *(rdx_6 + 8) - 0x10;

    if (rax_12 == &data_1458f7328 || *(rax_12 + 0xc))
    {
        arg1[1] += 1;
        char rax_43 = *(rdx_6 + 1);

        if (rax_43 & 4)
        {
            *(rdx_6 + 1) = rax_43 & 0xfb;
            void* rcx_26 = *(rdx_6 + 0x18);
            *(rdx_6 + 0x68) = *(rcx_26 + 0x30);
            *(rcx_26 + 0x30) = rdx_6;
        }

        int64_t* r8_8 = *(rdx_6 + 8);
        int64_t rax_46 = *(r8_8 - 4);
        int64_t r9_2;

        if (rax_46 == 6)
            r9_2 = *(r8_8[-2] + 0x10);
        else if (rax_46 == 8)
            r9_2 = *(r8_8[-2] + 8);
        else
            r9_2 = *(*(rdx_6 + 0x18) + (rax_46 << 3) + 0xb28);

        if (r9_2)
        {
            *r8_8 = r9_2;
            *(r8_8 + 0xc) = 6;
            *(rdx_6 + 8) += 0x10;
        }

        void* rdx_14 = *arg1;
        char rax_50 = *(rdx_14 + 1);

        if (rax_50 & 4)
        {
            *(rdx_14 + 1) = rax_50 & 0xfb;
            void* rcx_28 = *(rdx_14 + 0x18);
            *(rdx_14 + 0x68) = *(rcx_28 + 0x30);
            *(rcx_28 + 0x30) = rdx_14;
        }

        int128_t* rax_53 = *(rdx_14 + 8);
        int128_t* r8_9 = &rax_53[-2];

        if (rax_53 > r8_9)
        {
            int128_t* rcx_29 = &rax_53[-1];

            do
            {
                *rax_53 = *rcx_29;
                rax_53 -= 0x10;
                rcx_29 = &rcx_29[-1];
            } while (rax_53 > r8_9);
        }

        int32_t zmm0_2[0x4] = **(rdx_14 + 8);
        *r8_9 = zmm0_2;
        void* rax_55 = *arg1;
        *(rax_55 + 8) -= 0x10;
        int32_t zmm1_14[0x4] = sub_140b93a00(*arg1, 0xffffd8f0, 0xaa1b57fc, zmm0_2, zmm1_1);
        void* rdx_15 = *arg1;
        char rax_56 = *(rdx_15 + 1);

        if (rax_56 & 4)
        {
            *(rdx_15 + 1) = rax_56 & 0xfb;
            void* rcx_31 = *(rdx_15 + 0x18);
            *(rdx_15 + 0x68) = *(rcx_31 + 0x30);
            *(rcx_31 + 0x30) = rdx_15;
        }

        int128_t* rax_59 = *(rdx_15 + 8);
        int128_t* r8_10 = &rax_59[-2];

        if (rax_59 > r8_10)
        {
            int128_t* rcx_32 = &rax_59[-1];

            do
            {
                *rax_59 = *rcx_32;
                rax_59 -= 0x10;
                rcx_32 = &rcx_32[-1];
            } while (rax_59 > r8_10);
        }

        int32_t zmm0_23[0x4] = **(rdx_15 + 8);
        *r8_10 = zmm0_23;
        arg1[1] += 1;
        sub_140b93a00(*arg1, 0xffffd8f0, 0xaa1b57ff, zmm0_23, zmm1_14);
        void* rdx_16 = *arg1;
        char rax_61 = *(rdx_16 + 1);

        if (rax_61 & 4)
        {
            *(rdx_16 + 1) = rax_61 & 0xfb;
            void* rcx_34 = *(rdx_16 + 0x18);
            *(rdx_16 + 0x68) = *(rcx_34 + 0x30);
            *(rcx_34 + 0x30) = rdx_16;
        }

        int128_t* rax_64 = *(rdx_16 + 8);
        int128_t* r8_11 = &rax_64[-2];

        if (rax_64 > r8_11)
        {
            int128_t* rcx_35 = &rax_64[-1];

            do
            {
                *rax_64 = *rcx_35;
                rax_64 -= 0x10;
                rcx_35 = &rcx_35[-1];
            } while (rax_64 > r8_11);
        }

        *r8_11 = **(rdx_16 + 8);
        arg1[1] += 1;
    }
    else
    {
        *(rdx_6 + 8) = rax_12;
        int32_t zmm0_3[0x4];
        int32_t zmm1_2[0x4];
        int512_t zmm2;
        zmm0_3 = sub_140e7d450(arg1, "BezierPath", 1, arg4);
        arg1[1] += 1;
        int32_t zmm0_4[0x4];
        int32_t zmm1_3[0x4];
        int512_t zmm2_1;
        zmm0_4 = sub_144be98c0(*arg1, sub_140dc4a40, "__tostring", 0, zmm0_3, zmm1_2, zmm2, 0);
        char* rdi_2 = *arg1;
        int32_t rbp_5 = (*(rdi_2 + 8) - *(rdi_2 + 0x10)) >> 4;
        int32_t zmm1_4[0x4];
        int512_t zmm2_2;
        zmm1_4 = sub_144be9730(rdi_2, "__tostring", 0xa, zmm0_4, zmm1_3, zmm2_1);
        char rax_13 = rdi_2[1];

        if (rax_13 & 4)
        {
            rdi_2[1] = rax_13 & 0xfb;
            void* rcx_7 = *(rdi_2 + 0x18);
            *(rdi_2 + 0x68) = *(rcx_7 + 0x30);
            *(rcx_7 + 0x30) = rdi_2;
````

        }

        int128_t* rax_16 = *(rdi_2 + 8);
        int32_t (* rcx_8)[0x4] = &rax_16[-2];

        if (rax_16 > rcx_8)
        {
            int128_t* rdx_7 = &rax_16[-1];

            do
            {
                *rax_16 = *rdx_7;
                rax_16 -= 0x10;
                rdx_7 = &rdx_7[-1];
            } while (rax_16 > rcx_8);
        }

        int32_t zmm0_6[0x4] = **(rdi_2 + 8);
        *rcx_8 = zmm0_6;
        sub_144bea080(rdi_2, rbp_5 - 1, zmm2_2, zmm0_6, zmm1_4);
        int32_t zmm0_7[0x4];
        int32_t zmm1_5[0x4];
        int512_t zmm2_3;
        zmm0_7 = sub_140e7bef0(arg1, "BezierPath", arg4);
        arg1[1] += 1;
        int32_t zmm0_8[0x4];
        int32_t zmm1_6[0x4];
        int512_t zmm2_4;
        zmm0_8 = sub_144be98c0(*arg1, sub_140dc4a40, "__tostring", 0, zmm0_7, zmm1_5, zmm2_3, 0);
        char* rdi_3 = *arg1;
        int32_t rbp_8 = (*(rdi_3 + 8) - *(rdi_3 + 0x10)) >> 4;
        int32_t zmm1_7[0x4];
        int512_t zmm2_5;
        zmm1_7 = sub_144be9730(rdi_3, "__tostring", 0xa, zmm0_8, zmm1_6, zmm2_4);
        char rax_18 = rdi_3[1];

        if (rax_18 & 4)
        {
            rdi_3[1] = rax_18 & 0xfb;
            void* rcx_13 = *(rdi_3 + 0x18);
            *(rdi_3 + 0x68) = *(rcx_13 + 0x30);
            *(rcx_13 + 0x30) = rdi_3;
        }

        int128_t* rax_21 = *(rdi_3 + 8);
        int32_t (* r9_1)[0x4] = &rax_21[-2];

        if (rax_21 > r9_1)
        {
            int128_t* r8_5 = &rax_21[-1];

            do
            {
                *rax_21 = *r8_5;
                rax_21 -= 0x10;
                r8_5 = &r8_5[-1];
            } while (rax_21 > r9_1);
        }

        int32_t zmm0_10[0x4] = **(rdi_3 + 8);
        *r9_1 = zmm0_10;
        int32_t zmm0_11[0x4];
        int32_t zmm1_8[0x4];
        int512_t zmm2_6;
        zmm0_11 = sub_144bea080(rdi_3, rbp_8 - 1, zmm2_5, zmm0_10, zmm1_7);
        int32_t zmm1_9[0x4];
        int512_t zmm2_7;
        zmm1_9 = sub_140e7bb40(arg1, "BezierPath", arg4, zmm0_11, zmm1_8, zmm2_6);
        arg1[1] += 1;
        void* rdx_10 = *arg1;
        char rax_23 = *(rdx_10 + 1);

        if (rax_23 & 4)
        {
            *(rdx_10 + 1) = rax_23 & 0xfb;
            void* rcx_16 = *(rdx_10 + 0x18);
            *(rdx_10 + 0x68) = *(rcx_16 + 0x30);
            *(rcx_16 + 0x30) = rdx_10;
        }

        int128_t* rax_26 = *(rdx_10 + 8);
        *rax_26 = rax_26[-1];
        *(rdx_10 + 8) += 0x10;
        int32_t zmm1_10[0x4];
        int512_t zmm2_8;
        zmm1_10 = sub_140b940a0(*arg1, 0xfffffffe, 0x57a, zmm1_9, zmm2_7);
        void* rdx_11 = *arg1;
        char rax_27 = *(rdx_11 + 1);

        if (rax_27 & 4)
        {
            *(rdx_11 + 1) = rax_27 & 0xfb;
            void* rcx_18 = *(rdx_11 + 0x18);
            *(rdx_11 + 0x68) = *(rcx_18 + 0x30);
            *(rcx_18 + 0x30) = rdx_11;
        }

        int128_t* rax_30 = *(rdx_11 + 8);
        *rax_30 = rax_30[-1];
        *(rdx_11 + 8) += 0x10;
        int32_t zmm1_11[0x4];
        int512_t zmm2_9;
        zmm1_11 = sub_140b940a0(*arg1, 0xfffffffd, 0x57a, zmm1_10, zmm2_8);
        void* rdx_12 = *arg1;
        char rax_31 = *(rdx_12 + 1);

        if (rax_31 & 4)
        {
            *(rdx_12 + 1) = rax_31 & 0xfb;
            void* rcx_20 = *(rdx_12 + 0x18);
            *(rdx_12 + 0x68) = *(rcx_20 + 0x30);
            *(rcx_20 + 0x30) = rdx_12;
        }

        int128_t* rax_34 = *(rdx_12 + 8);
        *rax_34 = rax_34[-1];
        *(rdx_12 + 8) += 0x10;
        int32_t zmm1_12[0x4];
        int512_t zmm2_10;
        zmm1_12 = sub_140b940a0(*arg1, 0xffffd8f0, 0xaa1b57fe, zmm1_11, zmm2_9);
        void* rdx_13 = *arg1;
        char rax_35 = *(rdx_13 + 1);

        if (rax_35 & 4)
        {
            *(rdx_13 + 1) = rax_35 & 0xfb;
            void* rcx_22 = *(rdx_13 + 0x18);
            *(rdx_13 + 0x68) = *(rcx_22 + 0x30);
            *(rcx_22 + 0x30) = rdx_13;
        }

        int128_t* rax_38 = *(rdx_13 + 8);
        *rax_38 = rax_38[-2];
        *(rdx_13 + 8) += 0x10;
        int32_t zmm1_13[0x4];
        int512_t zmm2_11;
        zmm1_13 = sub_140b940a0(*arg1, 0xffffd8f0, 0xaa1b57ff, zmm1_12, zmm2_10);
        void* r8_7 = *arg1;
        char rax_39 = *(r8_7 + 1);

        if (rax_39 & 4)
        {
            *(r8_7 + 1) = rax_39 & 0xfb;
            void* rcx_24 = *(r8_7 + 0x18);
            *(r8_7 + 0x68) = *(rcx_24 + 0x30);
            *(rcx_24 + 0x30) = r8_7;
        }

        int128_t* rax_42 = *(r8_7 + 8);
        *rax_42 = rax_42[-3];
        *(r8_7 + 8) += 0x10;
        sub_140b940a0(*arg1, 0xffffd8f0, 0xaa1b57fc, zmm1_13, zmm2_11);
    }

    int32_t rax_67 = arg3[1] - *(arg3 + 0xc);

    if (rax_67 > 0)
    {
        int32_t rax_68 = ~rax_67;
        void* rdx_17 = *arg3;

        if (rax_68 < 0)
            *(rdx_17 + 8) += (rax_68 + 1) << 4;
        else
        {
            int64_t r9_4 = rax_68 * 2;
            int64_t r8_12 = *(rdx_17 + 0x10);
            void* i = *(rdx_17 + 8);

            while (i < r8_12 + (r9_4 << 3))
            {
                *(i + 0xc) = 0;
                *(rdx_17 + 8) += 0x10;
                i = *(rdx_17 + 8);
                r8_12 = *(rdx_17 + 0x10);
            }

            *(rdx_17 + 8) = r8_12 + (r9_4 << 3);
        }
    }

    return arg1;
}
````
