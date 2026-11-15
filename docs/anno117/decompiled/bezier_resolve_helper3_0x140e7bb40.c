/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): UNVERIFIED role: metatable setup using __index/__newindex/__metatable; 'resolve' not shown. */
  char* sub_140e7bb40(int64_t* arg1, char* arg2, int32_t arg3, int32_t arg4[0x4] @ zmm0, int32_t arg5[0x4] @ zmm1, int512_t arg6 @ zmm2)

{
    int32_t zmm0[0x4];
    int32_t zmm1[0x4];
    int512_t zmm2;
    zmm0 = sub_144be9d00(*arg1, 0, 0, arg4, arg5, arg6);
    int32_t zmm1_1[0x4];
    int512_t zmm2_1;
    zmm1_1 = sub_144be9d00(*arg1, 0, 0, zmm0, zmm1, zmm2);
    void* r8 = *arg1;
    char rax = *(r8 + 1);

    if (rax & 4)
    {
        void* rcx_2 = *(r8 + 0x18);
        *(r8 + 1) = rax & 0xfb;
        *(r8 + 0x68) = *(rcx_2 + 0x30);
        *(rcx_2 + 0x30) = r8;
    }

    int128_t* rax_3 = *(r8 + 8);
    *rax_3 = rax_3[-1];
    *(r8 + 8) += 0x10;
    sub_144bea290(*arg1, 0xfffffffd);
    void* rdx = *arg1;
    char rax_4 = *(rdx + 1);

    if (rax_4 & 4)
    {
        void* rcx_4 = *(rdx + 0x18);
        *(rdx + 1) = rax_4 & 0xfb;
        *(rdx + 0x68) = *(rcx_4 + 0x30);
        *(rcx_4 + 0x30) = rdx;
    }

    int128_t* rax_7 = *(rdx + 8);
    int128_t* r8_1 = &rax_7[-2];

    if (rax_7 > r8_1)
    {
        int128_t* rcx_5 = &rax_7[-1];

        do
        {
            *rax_7 = *rcx_5;
            rax_7 -= 0x10;
            rcx_5 = &rcx_5[-1];
        } while (rax_7 > r8_1);
    }

    int32_t zmm0_4[0x4] = **(rdx + 8);
    *r8_1 = zmm0_4;
    int32_t zmm0_5[0x4];
    int32_t zmm1_2[0x4];
    int512_t zmm2_2;
    zmm0_5 = sub_140b941d0(*arg1, 0xfffffffb, arg2, zmm0_4, zmm1_1, zmm2_1);
    void* rcx_7 = *arg1;
    int32_t zmm0_6[0x4] = __vxorps_xmmdq_xmmdq_xmmdq(zmm0_5, zmm0_5);
    zmm0_6[0] = arg3;
    double* rax_9 = *(rcx_7 + 8);
    *rax_9 = _mm256_cvtsd_f64(zmm0_6[0]);
    *(rax_9 + 0xc) = 3;
    *(rcx_7 + 8) += 0x10;
    int32_t zmm0_7[0x4];
    int32_t zmm1_3[0x4];
    int512_t zmm2_3;
    zmm0_7 = sub_140b940a0(*arg1, 0xfffffffe, 0xc2b, zmm1_2, zmm2_2);
    int32_t zmm0_8[0x4];
    int32_t zmm1_4[0x4];
    int512_t zmm2_4;
    zmm0_8 = sub_144be98c0(*arg1, sub_140b924f0, "__index", 0, zmm0_7, zmm1_3, zmm2_3, 0);
    char* rsi_1 = *arg1;
    int32_t rbp_2 = (*(rsi_1 + 8) - *(rsi_1 + 0x10)) >> 4;
    int32_t zmm1_5[0x4];
    int512_t zmm2_5;
    zmm1_5 = sub_144be9730(rsi_1, "__index", 7, zmm0_8, zmm1_4, zmm2_4);
    char rax_10 = rsi_1[1];

    if (rax_10 & 4)
    {
        void* rcx_11 = *(rsi_1 + 0x18);
        rsi_1[1] = rax_10 & 0xfb;
        *(rsi_1 + 0x68) = *(rcx_11 + 0x30);
        *(rcx_11 + 0x30) = rsi_1;
    }

    int128_t* rax_13 = *(rsi_1 + 8);
    int32_t (* r9)[0x4] = &rax_13[-2];

    if (rax_13 > r9)
    {
        int128_t* r8_3 = &rax_13[-1];

        do
        {
            *rax_13 = *r8_3;
            rax_13 -= 0x10;
            r8_3 = &r8_3[-1];
        } while (rax_13 > r9);
    }

    int32_t zmm0_10[0x4] = **(rsi_1 + 8);
    *r9 = zmm0_10;
    int32_t zmm0_11[0x4];
    int32_t zmm1_6[0x4];
    int512_t zmm2_6;
    zmm0_11 = sub_144bea080(rsi_1, rbp_2 - 1, zmm2_5, zmm0_10, zmm1_5);
    int32_t zmm0_12[0x4];
    int32_t zmm1_7[0x4];
    int512_t zmm2_7;
    zmm0_12 = sub_144be98c0(*arg1, sub_140b93b00, "__newindex", 0, zmm0_11, zmm1_6, zmm2_6, 0);
    char* rsi_2 = *arg1;
    int32_t rbp_5 = (*(rsi_2 + 8) - *(rsi_2 + 0x10)) >> 4;
    int32_t zmm1_8[0x4];
    int512_t zmm2_8;
    zmm1_8 = sub_144be9730(rsi_2, "__newindex", 0xa, zmm0_12, zmm1_7, zmm2_7);
    char rax_15 = rsi_2[1];

    if (rax_15 & 4)
    {
        void* rcx_15 = *(rsi_2 + 0x18);
        rsi_2[1] = rax_15 & 0xfb;
        *(rsi_2 + 0x68) = *(rcx_15 + 0x30);
        *(rcx_15 + 0x30) = rsi_2;
    }

    int128_t* rax_18 = *(rsi_2 + 8);
    int32_t (* rcx_16)[0x4] = &rax_18[-2];

    if (rax_18 > rcx_16)
    {
        int128_t* r8_4 = &rax_18[-1];

        do
        {
            *rax_18 = *r8_4;
            rax_18 -= 0x10;
            r8_4 = &r8_4[-1];
        } while (rax_18 > rcx_16);
    }

    int32_t zmm0_14[0x4] = **(rsi_2 + 8);
    *rcx_16 = zmm0_14;
    int32_t zmm0_15[0x4];
    int32_t zmm1_9[0x4];
    int512_t zmm2_9;
    zmm0_15 = sub_144bea080(rsi_2, rbp_5 - 1, zmm2_8, zmm0_14, zmm1_8);
    int32_t zmm1_10[0x4];
    int512_t zmm2_10;
    zmm1_10 = sub_144be9d00(*arg1, 0, 0, zmm0_15, zmm1_9, zmm2_9);
    int32_t zmm0_16[0x4];
    int32_t zmm1_11[0x4];
    int512_t zmm2_11;
    zmm0_16 = sub_140b940a0(*arg1, 0xfffffffe, 0x6e7, zmm1_10, zmm2_10);
    int32_t zmm1_12[0x4];
    int512_t zmm2_12;
    zmm1_12 = sub_144be9d00(*arg1, 0, 0, zmm0_16, zmm1_11, zmm2_11);
    int32_t zmm1_13[0x4];
    int512_t zmm2_13;
    zmm1_13 = sub_140b940a0(*arg1, 0xfffffffe, 0x5e7, zmm1_12, zmm2_12);
    void* r8_5 = *arg1;
    char rax_20 = *(r8_5 + 1);

    if (rax_20 & 4)
    {
        void* rcx_22 = *(r8_5 + 0x18);
        *(r8_5 + 1) = rax_20 & 0xfb;
        *(r8_5 + 0x68) = *(rcx_22 + 0x30);
        *(rcx_22 + 0x30) = r8_5;
    }

    int128_t* rax_23 = *(r8_5 + 8);
    *rax_23 = rax_23[-2];
    *(r8_5 + 8) += 0x10;
    char* result;
    int32_t zmm0_19[0x4];
    int32_t zmm1_14[0x4];
    int512_t zmm2_14;
    result = sub_140b940a0(*arg1, 0xfffffffe, 0xc1a, zmm1_13, zmm2_13);

    if (arg3 & 4)
        return result;

    void* rcx_24 = *arg1;
    int32_t* rax_24 = *(rcx_24 + 8);
    *rax_24 = 0;
    rax_24[3] = 1;
    *(rcx_24 + 8) += 0x10;
    char* rbx_1 = *arg1;
    int32_t rdi_3 = (*(rbx_1 + 8) - *(rbx_1 + 0x10)) >> 4;
    int32_t zmm1_15[0x4];
    int512_t zmm2_15;
    zmm1_15 = sub_144be9730(rbx_1, "__metatable", 0xb, zmm0_19, zmm1_14, zmm2_14);
    char rax_25 = rbx_1[1];

    if (rax_25 & 4)
    {
        void* rcx_26 = *(rbx_1 + 0x18);
````

        rbx_1[1] = rax_25 & 0xfb;
        *(rbx_1 + 0x68) = *(rcx_26 + 0x30);
        *(rcx_26 + 0x30) = rbx_1;
    }

    int128_t* rax_28 = *(rbx_1 + 8);
    int32_t (* rcx_27)[0x4] = &rax_28[-2];

    if (rax_28 > rcx_27)
    {
        int128_t* r8_6 = &rax_28[-1];

        do
        {
            *rax_28 = *r8_6;
            rax_28 -= 0x10;
            r8_6 = &r8_6[-1];
        } while (rax_28 > rcx_27);
    }

    int32_t zmm0_21[0x4] = **(rbx_1 + 8);
    *rcx_27 = zmm0_21;
    return sub_144bea080(rbx_1, rdi_3 - 1, zmm2_15, zmm0_21, zmm1_15);
}
````
