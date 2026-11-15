/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): UNVERIFIED role: builds the optional "const "-prefixed type name and the metatable; 'resolve' not shown. */
  char* sub_140e7d450(int64_t* arg1, char* arg2, char arg3, int32_t arg4)

{
    char* const rdx = &data_14549cb45;

    if (arg3)
        rdx = "const ";

    int128_t var_88;
    __builtin_memset(&var_88, 0, 0x20);
    void* rdi = -ffffffffffffffff;
    char* r8 = -ffffffffffffffff;

    do
        r8 = &r8[1];
     while (*(rdx + r8));

    sub_1403958f0(&var_88, rdx, r8);
    void* r8_1 = -ffffffffffffffff;

    do
        r8_1 += 1;
     while (*(arg2 + r8_1));

    int64_t* rax;
    int32_t zmm1[0x4];
    int512_t zmm2;
    rax = sub_1403ae0b0(&var_88, arg2, r8_1);
    int256_t zmm0_1 = *rax;
    int32_t var_48[0x4] = zmm0_1;
    int256_t var_68 = zmm0_1;
    *rax = 0;
    rax[2] = 0;
    rax[3] = 0xf;
    int128_t var_78;
    int64_t rdx_2 = *(&var_78 + 8);

    if (rdx_2 > 0xf)
    {
        void* rcx_2 = var_88;
        void* rax_1 = rcx_2;

        if (rdx_2 + 1 >= 0x1000)
        {
            rcx_2 = *(rcx_2 - 8);

            if (rax_1 - rcx_2 - 8 > 0x1f)
            {
                _mm256_zeroupper();
                _invoke_watson(nullptr, nullptr, nullptr, 0, 0);
                /* no return */
            }
        }

        _mm256_zeroupper();
        j_j_free(rcx_2);
    }

    zmm0_1 = *data_14638de00;
    int128_t var_78_1 = zmm0_1;
    var_88 = 0;
    char* rcx_3 = *arg1;
    _mm256_zeroupper();
    int32_t zmm1_1[0x4];
    int512_t zmm2_1;
    zmm1_1 = sub_144be9d00(rcx_3, 0, 0, zmm0_1, zmm1, zmm2);
    void* rdx_5 = *arg1;
    char rax_4 = *(rdx_5 + 1);

    if (rax_4 & 4)
    {
        *(rdx_5 + 1) = rax_4 & 0xfb;
        void* rcx_4 = *(rdx_5 + 0x18);
        *(rdx_5 + 0x68) = *(rcx_4 + 0x30);
        *(rcx_4 + 0x30) = rdx_5;
    }

    int128_t* rax_7 = *(rdx_5 + 8);
    *rax_7 = rax_7[-1];
    *(rdx_5 + 8) += 0x10;
    int32_t zmm0_5[0x4] = sub_144bea290(*arg1, 0xfffffffe);
    void* rcx_6 = *arg1;
    double* rax_8 = *(rcx_6 + 8);
    int32_t zmm0_6[0x4] = __vxorps_xmmdq_xmmdq_xmmdq(zmm0_5, zmm0_5);
    zmm0_6[0] = arg4;
    *rax_8 = _mm256_cvtsd_f64(zmm0_6[0]);
    *(rax_8 + 0xc) = 3;
    *(rcx_6 + 8) += 0x10;
    int32_t zmm1_2[0x4];
    int512_t zmm2_2;
    zmm1_2 = sub_140b940a0(*arg1, 0xfffffffe, 0xc2b, zmm1_1, zmm2_1);
    int256_t* rdx_6 = &var_68;
    int256_t* rsi_1 = var_48[0];
    int32_t zmm0_8[0x4] = _mm256_extractf128_ps(var_48, 1);
    int64_t r15 = __vpextrq_gpr64q_xmmdq_immb(zmm0_8, 1);

    if (r15 > 0xf)
        rdx_6 = rsi_1;

    char* rcx_8 = *arg1;

    if (rdx_6)
    {
        do
            rdi += 1;
         while (*(rdx_6 + rdi));

        _mm256_zeroupper();
        zmm1_2 = sub_144be9730(rcx_8, rdx_6, rdi, zmm0_8, zmm1_2, zmm2_2);
        r15 = *(&var_68 + 0x18);
        rsi_1 = var_68;
    }
    else
    {
        *(*(rcx_8 + 8) + 0xc) = 0;
        *(rcx_8 + 8) += 0x10;
    }

    char* rcx_9 = *arg1;
    _mm256_zeroupper();
    int32_t zmm0_9[0x4];
    int32_t zmm1_3[0x4];
    int512_t zmm2_3;
    zmm0_9 = sub_140b940a0(rcx_9, 0xfffffffe, 0x71, zmm1_2, zmm2_2);
    int32_t zmm0_10[0x4];
    int32_t zmm1_4[0x4];
    int512_t zmm2_4;
    zmm0_10 = sub_144be98c0(*arg1, sub_140e7c1a0, "__index", 0, zmm0_9, zmm1_3, zmm2_3, 0);
    char* rdi_1 = *arg1;
    int32_t rbp_2 = (*(rdi_1 + 8) - *(rdi_1 + 0x10)) >> 4;
    int32_t zmm1_5[0x4];
    int512_t zmm2_5;
    zmm1_5 = sub_144be9730(rdi_1, "__index", 7, zmm0_10, zmm1_4, zmm2_4);
    char rax_10 = rdi_1[1];

    if (rax_10 & 4)
    {
        rdi_1[1] = rax_10 & 0xfb;
        void* rcx_12 = *(rdi_1 + 0x18);
        *(rdi_1 + 0x68) = *(rcx_12 + 0x30);
        *(rcx_12 + 0x30) = rdi_1;
    }

    int128_t* rax_13 = *(rdi_1 + 8);
    int32_t (* rcx_13)[0x4] = &rax_13[-2];

    if (rax_13 > rcx_13)
    {
        int128_t* r8_3 = &rax_13[-1];

        do
        {
            *rax_13 = *r8_3;
            rax_13 -= 0x10;
            r8_3 = &r8_3[-1];
        } while (rax_13 > rcx_13);
    }

    int32_t zmm0_12[0x4] = **(rdi_1 + 8);
    *rcx_13 = zmm0_12;
    int32_t zmm0_13[0x4];
    int32_t zmm1_6[0x4];
    int512_t zmm2_6;
    zmm0_13 = sub_144bea080(rdi_1, rbp_2 - 1, zmm2_5, zmm0_12, zmm1_5);
    int32_t zmm0_14[0x4];
    int32_t zmm1_7[0x4];
    int512_t zmm2_7;
    zmm0_14 = sub_144be98c0(*arg1, sub_140e7cdd0, "__newindex", 0, zmm0_13, zmm1_6, zmm2_6, 0);
    char* rdi_2 = *arg1;
    int32_t rbp_5 = (*(rdi_2 + 8) - *(rdi_2 + 0x10)) >> 4;
    int32_t zmm1_8[0x4];
    int512_t zmm2_8;
    zmm1_8 = sub_144be9730(rdi_2, "__newindex", 0xa, zmm0_14, zmm1_7, zmm2_7);
    char rax_15 = rdi_2[1];

    if (rax_15 & 4)
    {
        rdi_2[1] = rax_15 & 0xfb;
        void* rcx_17 = *(rdi_2 + 0x18);
        *(rdi_2 + 0x68) = *(rcx_17 + 0x30);
        *(rcx_17 + 0x30) = rdi_2;
    }

    int128_t* rax_18 = *(rdi_2 + 8);
    int32_t (* r9)[0x4] = &rax_18[-2];

    if (rax_18 > r9)
    {
        int128_t* r8_4 = &rax_18[-1];

        do
        {
            *rax_18 = *r8_4;
            rax_18 -= 0x10;
            r8_4 = &r8_4[-1];
        } while (rax_18 > r9);
    }

    int32_t zmm0_16[0x4] = **(rdi_2 + 8);
````

    *r9 = zmm0_16;
    int32_t zmm0_17[0x4];
    int32_t zmm1_9[0x4];
    int512_t zmm2_9;
    zmm0_17 = sub_144bea080(rdi_2, rbp_5 - 1, zmm2_8, zmm0_16, zmm1_8);
    int32_t zmm1_10[0x4];
    int512_t zmm2_10;
    zmm1_10 = sub_144be9d00(*arg1, 0, 0, zmm0_17, zmm1_9, zmm2_9);
    char* result;
    int32_t zmm0_18[0x4];
    int32_t zmm1_11[0x4];
    int512_t zmm2_11;
    result = sub_140b940a0(*arg1, 0xfffffffe, 0x6e7, zmm1_10, zmm2_10);

    if (!(arg4 & 4))
    {
        void* rcx_21 = *arg1;
        int32_t* rax_20 = *(rcx_21 + 8);
        *rax_20 = 0;
        rax_20[3] = 1;
        *(rcx_21 + 8) += 0x10;
        char* rbx_1 = *arg1;
        int32_t rdi_5 = (*(rbx_1 + 8) - *(rbx_1 + 0x10)) >> 4;
        int32_t zmm1_12[0x4];
        int512_t zmm2_12;
        zmm1_12 = sub_144be9730(rbx_1, "__metatable", 0xb, zmm0_18, zmm1_11, zmm2_11);
        char rax_21 = rbx_1[1];

        if (rax_21 & 4)
        {
            rbx_1[1] = rax_21 & 0xfb;
            void* rcx_23 = *(rbx_1 + 0x18);
            *(rbx_1 + 0x68) = *(rcx_23 + 0x30);
            *(rcx_23 + 0x30) = rbx_1;
        }

        int128_t* rax_24 = *(rbx_1 + 8);
        int32_t (* rcx_24)[0x4] = &rax_24[-2];

        if (rax_24 > rcx_24)
        {
            int128_t* r8_5 = &rax_24[-1];

            do
            {
                *rax_24 = *r8_5;
                rax_24 -= 0x10;
                r8_5 = &r8_5[-1];
            } while (rax_24 > rcx_24);
        }

        int32_t zmm0_20[0x4] = **(rbx_1 + 8);
        *rcx_24 = zmm0_20;
        result = sub_144bea080(rbx_1, rdi_5 - 1, zmm2_12, zmm0_20, zmm1_12);
    }

    if (r15 <= 0xf)
        return result;

    int256_t* rax_26 = rsi_1;

    if (r15 + 1 >= 0x1000)
    {
        rsi_1 = *(rsi_1 - 8);

        if (rax_26 - rsi_1 - 8 > 0x1f)
        {
            _invoke_watson(nullptr, nullptr, nullptr, 0, 0);
            /* no return */
        }
    }

    return j_j_free(rsi_1);
}
````
