/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): WRONG scope: registers the whole rdsdk Luau namespace (EasingType, FxState, Fx, FxCallback ... FxRotate3D and BezierPath), not a BezierPath-only binding and not a caller. BN symbol "AK::TempAlloc::DumpTempAllocsToFile" = 0x140399e40, a bare RET 0 (folded no-op destructor), WRONG name. */
  int64_t sub_1440d2f70(char* arg1, char arg2 @ 0x10, char arg3 @ 0x18, char arg4 @ 0x20)

{
    void var_78;
    int64_t* rax;
    int32_t zmm0[0x4];
    int32_t zmm1[0x4];
    int512_t zmm2;
    rax = j_sub_1496d96d0(&var_78, arg1);
    void var_88;
    int64_t* rax_1;
    int32_t zmm0_1[0x4];
    int32_t zmm1_1[0x4];
    int512_t zmm2_1;
    rax_1 = sub_140b94710(rax, &var_88, "rdsdk", 4, zmm0, zmm1, zmm2);
    char* var_ba0;
    int32_t zmm0_2[0x4];
    int32_t zmm1_2[0x4];
    int512_t zmm2_2;
    zmm0_2 = sub_140b94710(rax_1, &var_ba0, "EasingType", 4, zmm0_1, zmm1_1, zmm2_1);
    sub_140b94790(&var_88);
    sub_140b94790(&var_78);
    int64_t i = 0;
    int128_t zmm6_1 = *data_14638de00;

    do
    {
        char* rdi_1;

        if (i > 0x19)
            rdi_1 = "Undefined";
        else
            rdi_1 = (&data_14579c800)[i];

        int32_t var_3f0;
        int32_t zmm0_3[0x4];
        int32_t zmm1_3[0x4];
        int512_t zmm2_3;
        zmm0_3 = sub_141058800(&var_3f0, var_ba0, i, zmm0_2, zmm1_2, zmm2_2);
        int32_t r8_2 = var_3f0;

        if (r8_2)
        {
            int64_t* var_3e8;
            char var_308;
            (*(*var_3e8 + 0x10))(var_3e8, &var_308, r8_2);
            int64_t var_2f0;

            if (var_2f0 > 0xf)
            {
                void* rcx_7 = var_308;
                void* rax_4 = rcx_7;

                if (var_2f0 + 1 >= 0x1000)
                {
                    rcx_7 = *(rcx_7 - 8);

                    if (rax_4 - rcx_7 - 8 > 0x1f)
                    {
                        _invoke_watson(nullptr, nullptr, nullptr, 0, 0);
                        /* no return */
                    }
                }

                zmm0_3 = j_j_free(rcx_7);
            }

            int128_t var_2f8_1 = zmm6_1;
            var_308 = 0;
        }

        zmm0_2 = sub_140b941d0(var_ba0, 0xfffffffe, rdi_1, zmm0_3, zmm1_3, zmm2_3);
        i += 1;
    } while (i < 0x1a);

    int32_t var_b98;
    int32_t rax_7 = var_b98;

    if (rax_7 != 1)
    {
        char* rax_9 = var_ba0;
        *(rax_9 + 8) -= 0x10;
        rax_7 -= 1;
    }

    int32_t var_b94_1 = 0;
    int32_t var_b98_2 = 0;
    char* rdx_8 = var_ba0;

    if (rax_7 != 1)
    {
        *(rdx_8 + 8) -= 0x10;
        rax_7 -= 1;
    }

    int32_t var_b94;
    int32_t rax_10 = rax_7 - var_b94;

    if (rax_10 > 0)
    {
        int32_t rax_11 = ~rax_10;

        if (rax_11 < 0)
            *(rdx_8 + 8) += (rax_11 + 1) << 4;
        else
        {
            int64_t r9_2 = rax_11 * 2;
            int64_t r8_4 = *(rdx_8 + 0x10);
            void* i_1 = *(rdx_8 + 8);

            while (i_1 < r8_4 + (r9_2 << 3))
            {
                *(i_1 + 0xc) = 0;
                *(rdx_8 + 8) += 0x10;
                i_1 = *(rdx_8 + 8);
                r8_4 = *(rdx_8 + 0x10);
            }

            *(rdx_8 + 8) = r8_4 + (r9_2 << 3);
        }
    }

    void* var_598;
    int64_t* rax_16;
    int32_t zmm0_4[0x4];
    int32_t zmm1_4[0x4];
    int512_t zmm2_4;
    int128_t zmm6_2;
    rax_16 = j_sub_1496d96d0(&var_598, arg1);
    int64_t var_7e0 = *rax_16;
    int32_t rcx_14 = rax_16[1];
    rax_16[1] = 0;
    int32_t var_7d8 = rcx_14;
    int32_t rcx_15 = *(rax_16 + 0xc);
    *(rax_16 + 0xc) = 0;
    int32_t var_7d4 = rcx_15;
    void* var_998;
    int32_t zmm0_5[0x4];
    int32_t zmm1_5[0x4];
    int512_t zmm2_5;
    zmm0_5 = sub_140b942b0(&var_998, "rdsdk", &var_7e0, 4, zmm0_4, zmm1_4, zmm2_4);
    void* var_7d0 = var_998;
    int32_t var_990_1 = 0;
    int32_t var_990;
    int32_t var_7c8 = var_990;
    int32_t var_98c_1 = 0;
    int32_t var_98c;
    int32_t var_7c4 = var_98c;
    char* var_bc8;
    int32_t zmm0_6[0x4] = sub_140b942b0(&var_bc8, "FxState", &var_7d0, 4, zmm0_5, zmm1_5, zmm2_5);
    int32_t var_3e0;
    int32_t zmm0_7[0x4];
    int32_t zmm1_6[0x4];
    int512_t zmm2_6;
    zmm0_7 = sub_140e7aa90(&var_3e0, var_bc8, 0, zmm0_6);
    int32_t r8_7 = var_3e0;

    if (r8_7)
    {
        int64_t* var_3d8;
        char var_2e8;
        (*(*var_3d8 + 0x10))(var_3d8, &var_2e8, r8_7);
        int64_t var_2d0;

        if (var_2d0 > 0xf)
        {
            void* rcx_20 = var_2e8;
            void* rax_21 = rcx_20;

            if (var_2d0 + 1 >= 0x1000)
            {
                rcx_20 = *(rcx_20 - 8);

                if (rax_21 - rcx_20 - 8 > 0x1f)
                {
                    _invoke_watson(nullptr, nullptr, nullptr, 0, 0);
                    /* no return */
                }
            }

            zmm0_7 = j_j_free(rcx_20);
        }

        int128_t var_2d8_1 = zmm6_2;
        var_2e8 = 0;
    }

    char* rbx = var_bc8;
    int32_t rdi_4 = (*(rbx + 8) - *(rbx + 0x10)) >> 4;
    int32_t zmm1_7[0x4];
    int512_t zmm2_7;
    zmm1_7 = sub_144be9730(rbx, "Pristine", 8, zmm0_7, zmm1_6, zmm2_6);
    char rax_24 = rbx[1];

    if (rax_24 & 4)
    {
        rbx[1] = rax_24 & 0xfb;
        void* rcx_22 = *(rbx + 0x18);
        *(rbx + 0x68) = *(rcx_22 + 0x30);
````

        *(rcx_22 + 0x30) = rbx;
    }

    int128_t* rax_27 = *(rbx + 8);
    int32_t (* rdx_15)[0x4] = &rax_27[-2];

    if (rax_27 > rdx_15)
    {
        int128_t* rcx_23 = &rax_27[-1];

        do
        {
            *rax_27 = *rcx_23;
            rax_27 -= 0x10;
            rcx_23 = &rcx_23[-1];
        } while (rax_27 > rdx_15);
    }

    int32_t zmm0_9[0x4] = **(rbx + 8);
    *rdx_15 = zmm0_9;
    int32_t zmm0_10[0x4] = sub_144bea080(rbx, rdi_4 - 1, zmm2_7, zmm0_9, zmm1_7);
    int32_t var_3d0;
    int32_t zmm0_11[0x4];
    int32_t zmm1_8[0x4];
    int512_t zmm2_8;
    zmm0_11 = sub_140e7aa90(&var_3d0, var_bc8, 1, zmm0_10);
    int32_t r8_8 = var_3d0;

    if (r8_8)
    {
        int64_t* var_3c8;
        char var_2c8;
        (*(*var_3c8 + 0x10))(var_3c8, &var_2c8, r8_8);
        int64_t var_2b0;

        if (var_2b0 > 0xf)
        {
            void* rcx_27 = var_2c8;
            void* rax_30 = rcx_27;

            if (var_2b0 + 1 >= 0x1000)
            {
                rcx_27 = *(rcx_27 - 8);

                if (rax_30 - rcx_27 - 8 > 0x1f)
                {
                    _invoke_watson(nullptr, nullptr, nullptr, 0, 0);
                    /* no return */
                }
            }

            zmm0_11 = j_j_free(rcx_27);
        }

        int128_t var_2b8_1 = zmm6_2;
        var_2c8 = 0;
    }

    char* rbx_1 = var_bc8;
    int32_t rdi_7 = (*(rbx_1 + 8) - *(rbx_1 + 0x10)) >> 4;
    int32_t zmm1_9[0x4];
    int512_t zmm2_9;
    zmm1_9 = sub_144be9730(rbx_1, "Finished", 8, zmm0_11, zmm1_8, zmm2_8);
    char rax_33 = rbx_1[1];

    if (rax_33 & 4)
    {
        rbx_1[1] = rax_33 & 0xfb;
        void* rcx_29 = *(rbx_1 + 0x18);
        *(rbx_1 + 0x68) = *(rcx_29 + 0x30);
        *(rcx_29 + 0x30) = rbx_1;
    }

    int128_t* rax_36 = *(rbx_1 + 8);
    int32_t (* rdx_22)[0x4] = &rax_36[-2];

    if (rax_36 > rdx_22)
    {
        int128_t* rcx_30 = &rax_36[-1];

        do
        {
            *rax_36 = *rcx_30;
            rax_36 -= 0x10;
            rcx_30 = &rcx_30[-1];
        } while (rax_36 > rdx_22);
    }

    int32_t zmm0_13[0x4] = **(rbx_1 + 8);
    *rdx_22 = zmm0_13;
    int32_t zmm0_14[0x4] = sub_144bea080(rbx_1, rdi_7 - 1, zmm2_9, zmm0_13, zmm1_9);
    int32_t var_3c0;
    int32_t zmm0_15[0x4];
    int32_t zmm1_10[0x4];
    int512_t zmm2_10;
    zmm0_15 = sub_140e7aa90(&var_3c0, var_bc8, 2, zmm0_14);
    int32_t r8_9 = var_3c0;

    if (r8_9)
    {
        int64_t* var_3b8;
        char var_2a8;
        (*(*var_3b8 + 0x10))(var_3b8, &var_2a8, r8_9);
        int64_t var_290;

        if (var_290 > 0xf)
        {
            void* rcx_34 = var_2a8;
            void* rax_39 = rcx_34;

            if (var_290 + 1 >= 0x1000)
            {
                rcx_34 = *(rcx_34 - 8);

                if (rax_39 - rcx_34 - 8 > 0x1f)
                {
                    _invoke_watson(nullptr, nullptr, nullptr, 0, 0);
                    /* no return */
                }
            }

            zmm0_15 = j_j_free(rcx_34);
        }

        int128_t var_298_1 = zmm6_2;
        var_2a8 = 0;
    }

    char* rbx_2 = var_bc8;
    int32_t rdi_10 = (*(rbx_2 + 8) - *(rbx_2 + 0x10)) >> 4;
    int32_t zmm1_11[0x4];
    int512_t zmm2_11;
    zmm1_11 = sub_144be9730(rbx_2, "Paused", 6, zmm0_15, zmm1_10, zmm2_10);
    char rax_42 = rbx_2[1];

    if (rax_42 & 4)
    {
        rbx_2[1] = rax_42 & 0xfb;
        void* rcx_36 = *(rbx_2 + 0x18);
        *(rbx_2 + 0x68) = *(rcx_36 + 0x30);
        *(rcx_36 + 0x30) = rbx_2;
    }

    int128_t* rax_45 = *(rbx_2 + 8);
    int32_t (* rdx_29)[0x4] = &rax_45[-2];

    if (rax_45 > rdx_29)
    {
        int128_t* rcx_37 = &rax_45[-1];

        do
        {
            *rax_45 = *rcx_37;
            rax_45 -= 0x10;
            rcx_37 = &rcx_37[-1];
        } while (rax_45 > rdx_29);
    }

    int32_t zmm0_17[0x4] = **(rbx_2 + 8);
    *rdx_29 = zmm0_17;
    int32_t zmm0_18[0x4] = sub_144bea080(rbx_2, rdi_10 - 1, zmm2_11, zmm0_17, zmm1_11);
    int32_t var_3b0;
    int32_t zmm0_19[0x4];
    int32_t zmm1_12[0x4];
    int512_t zmm2_12;
    zmm0_19 = sub_140e7aa90(&var_3b0, var_bc8, 3, zmm0_18);
    int32_t r8_10 = var_3b0;

    if (r8_10)
    {
        int64_t* var_3a8;
        char var_328;
        (*(*var_3a8 + 0x10))(var_3a8, &var_328, r8_10);
        int64_t var_310;

        if (var_310 > 0xf)
        {
            void* rcx_41 = var_328;
            void* rax_48 = rcx_41;

            if (var_310 + 1 >= 0x1000)
            {
                rcx_41 = *(rcx_41 - 8);

                if (rax_48 - rcx_41 - 8 > 0x1f)
                {
                    _invoke_watson(nullptr, nullptr, nullptr, 0, 0);
                    /* no return */
                }
            }

            zmm0_19 = j_j_free(rcx_41);
        }

        int128_t var_318_1 = zmm6_2;
        var_328 = 0;
    }

    char* rbx_3 = var_bc8;
    int32_t rdi_13 = (*(rbx_3 + 8) - *(rbx_3 + 0x10)) >> 4;
````

    int32_t zmm1_13[0x4];
    int512_t zmm2_13;
    zmm1_13 = sub_144be9730(rbx_3, "Running", 7, zmm0_19, zmm1_12, zmm2_12);
    char rax_51 = rbx_3[1];

    if (rax_51 & 4)
    {
        rbx_3[1] = rax_51 & 0xfb;
        void* rcx_43 = *(rbx_3 + 0x18);
        *(rbx_3 + 0x68) = *(rcx_43 + 0x30);
        *(rcx_43 + 0x30) = rbx_3;
    }

    int128_t* rax_54 = *(rbx_3 + 8);
    int32_t (* rdx_36)[0x4] = &rax_54[-2];

    if (rax_54 > rdx_36)
    {
        int128_t* rcx_44 = &rax_54[-1];

        do
        {
            *rax_54 = *rcx_44;
            rax_54 -= 0x10;
            rcx_44 = &rcx_44[-1];
        } while (rax_54 > rdx_36);
    }

    int32_t zmm0_21[0x4] = **(rbx_3 + 8);
    *rdx_36 = zmm0_21;
    sub_144bea080(rbx_3, rdi_13 - 1, zmm2_13, zmm0_21, zmm1_13);
    int32_t var_bc0;
    int32_t rdx_38;

    if (var_bc0 != 1)
    {
        char* rax_58 = var_bc8;
        *(rax_58 + 8) -= 0x10;
        rdx_38 = var_bc0 - 1;
    }
    else
        rdx_38 = var_bc0;

    int32_t var_bbc_1 = 0;
    int32_t var_bc0_2 = 0;
    char* rcx_46 = var_bc8;

    if (rdx_38 != 1)
    {
        *(rcx_46 + 8) -= 0x10;
        rdx_38 -= 1;
    }

    int32_t var_bbc;
    int32_t rdx_39 = rdx_38 - var_bbc;

    if (rdx_39 > 0)
        sub_144be8e60(rcx_46, ~rdx_39);

    int32_t rdx_42 = var_bc0_2 - var_bbc_1;

    if (rdx_42 > 0)
        sub_144be8e60(var_bc8, ~rdx_42);

    int32_t rdx_45 = var_990_1 - var_98c_1;

    if (rdx_45 > 0)
        sub_144be8e60(var_998, ~rdx_45);

    int32_t var_590;
    int32_t var_58c;
    int32_t rdx_48 = var_590 - var_58c;

    if (rdx_48 > 0)
        sub_144be8e60(var_598, ~rdx_48);

    void var_68;
    int64_t* rax_60;
    int32_t zmm0_22[0x4];
    int32_t zmm1_14[0x4];
    int512_t zmm2_14;
    rax_60 = j_sub_1496d96d0(&var_68, arg1);
    int64_t var_7c0 = *rax_60;
    int32_t rcx_52 = rax_60[1];
    rax_60[1] = 0;
    int32_t var_7b8 = rcx_52;
    int32_t rcx_53 = *(rax_60 + 0xc);
    *(rax_60 + 0xc) = 0;
    int32_t var_7b4 = rcx_53;
    int64_t var_968;
    int32_t zmm0_23[0x4];
    int32_t zmm1_15[0x4];
    int512_t zmm2_15;
    zmm0_23 = sub_140b942b0(&var_968, "rdsdk", &var_7c0, 4, zmm0_22, zmm1_14, zmm2_14);
    int64_t var_7b0 = var_968;
    int32_t var_960_1 = 0;
    int32_t var_960;
    int32_t var_7a8 = var_960;
    int32_t var_95c_1 = 0;
    int32_t var_95c;
    int32_t var_7a4 = var_95c;
    void var_f0;
    int32_t zmm0_24[0x4];
    int32_t zmm1_16[0x4];
    int512_t zmm2_16;
    zmm0_24 = sub_1440ec190(&var_f0, zmm1_15, &var_7b0, 4, zmm0_23, zmm2_15);
    int64_t* rax_64;
    int32_t zmm0_25[0x4];
    int32_t zmm1_17[0x4];
    int512_t zmm2_17;
    rax_64 = sub_1440dfdb0(&var_f0, "Play", sub_143b64f7c, zmm0_24, zmm1_16, zmm2_16);
    int64_t* rax_65;
    int32_t zmm0_26[0x4];
    int32_t zmm1_18[0x4];
    int512_t zmm2_18;
    rax_65 = sub_1440dfdb0(rax_64, "Pause", sub_1422a1280, zmm0_25, zmm1_17, zmm2_17);
    char* rbx_4 = *rax_65;
    void* rdx_51 = *(rbx_4 + 0x18);

    if (*(rdx_51 + 0x48) >= *(rdx_51 + 0x40))
        zmm0_26 = sub_144bf38e0(rbx_4, zmm1_18, zmm2_18, zmm0_26);

    char rax_66 = rbx_4[1];

    if (rax_66 & 4)
    {
        rbx_4[1] = rax_66 & 0xfb;
        void* rcx_60 = *(rbx_4 + 0x18);
        *(rbx_4 + 0x68) = *(rcx_60 + 0x30);
        *(rcx_60 + 0x30) = rbx_4;
    }

    char* rax_69 = sub_144bf2560(rbx_4, 0x10, 0x80);
    *(rax_69 + 0x18) = AK::TempAlloc::DumpTempAllocsToFile;
    char** rdx_52 = *(rbx_4 + 8);
    *rdx_52 = rax_69;
    *(rdx_52 + 0xc) = 8;
    *(rbx_4 + 8) += 0x10;
    *(rax_69 + 0x10) = sub_1422a1290;
    int32_t zmm0_27[0x4];
    int32_t zmm1_19[0x4];
    int512_t zmm2_19;
    zmm0_27 = sub_144be98c0(rbx_4, sub_1440f69a0, "Stop", 1, zmm0_26, zmm1_18, zmm2_18, 0);
    char* rbx_5 = *rax_65;
    int32_t rdi_16 = (*(rbx_5 + 8) - *(rbx_5 + 0x10)) >> 4;
    void* r8_13 = -ffffffffffffffff;

    do
        r8_13 += 1;
     while (*("Stop" + r8_13));

    int32_t zmm1_20[0x4];
    int512_t zmm2_20;
    zmm1_20 = sub_144be9730(rbx_5, "Stop", r8_13, zmm0_27, zmm1_19, zmm2_19);
    char rax_70 = rbx_5[1];

    if (rax_70 & 4)
    {
        rbx_5[1] = rax_70 & 0xfb;
        void* rcx_64 = *(rbx_5 + 0x18);
        *(rbx_5 + 0x68) = *(rcx_64 + 0x30);
        *(rcx_64 + 0x30) = rbx_5;
    }

    int128_t* rax_73 = *(rbx_5 + 8);
    int32_t (* rcx_65)[0x4] = &rax_73[-2];

    if (rax_73 > rcx_65)
    {
        int128_t* r8_14 = &rax_73[-1];

        do
        {
            *rax_73 = *r8_14;
            rax_73 -= 0x10;
            r8_14 = &r8_14[-1];
        } while (rax_73 > rcx_65);
    }

    int32_t zmm0_29[0x4] = **(rbx_5 + 8);
    *rcx_65 = zmm0_29;
    int32_t zmm0_30[0x4];
    int32_t zmm1_21[0x4];
    int512_t zmm2_21;
    zmm0_30 = sub_144bea080(rbx_5, rdi_16 - 2, zmm2_20, zmm0_29, zmm1_20);
    char* rbx_6 = *rax_65;
    int64_t (** rax_75)(int64_t* arg1);
    int32_t zmm0_31[0x4];
    int32_t zmm1_22[0x4];
    int512_t zmm2_22;
    rax_75 = sub_1440f6a80(rbx_6, zmm1_21, zmm2_21, zmm0_30);
    *rax_75 = sub_1438b3220;
    int32_t zmm0_32[0x4];
    int32_t zmm1_23[0x4];
    int512_t zmm2_23;
    zmm0_32 = sub_144be98c0(rbx_6, sub_1440f6b00, "Update", 1, zmm0_31, zmm1_22, zmm2_22, 0);
    int32_t zmm0_33[0x4];
    int32_t zmm1_24[0x4];
    int512_t zmm2_24;
    zmm0_33 = sub_140b941d0(*rax_65, 0xfffffffd, "Update", zmm0_32, zmm1_23, zmm2_23);
````

    int32_t zmm1_25[0x4] =
        sub_1440e4200(*rax_65, sub_1422a12a0, "Factor", zmm0_33, zmm1_24, zmm2_24);
    sub_144be9000(*rax_65, 0xffffffff);
    int32_t zmm1_26[0x4] = sub_140e7de80(*rax_65, "Factor", 0xfffffffc, zmm1_25);
    int32_t zmm0_34[0x4];
    int32_t zmm1_27[0x4];
    int512_t zmm2_25;
    zmm0_34 = sub_140e7de80(*rax_65, "Factor", 0xfffffffc, zmm1_26);
    char* rbx_7 = *rax_65;
    int64_t (** rax_76)(int64_t* arg1, uint64_t arg2[0x2] @ zmm1, int32_t arg3[0x4] @ zmm0);
    int32_t zmm0_35[0x4];
    int32_t zmm1_28[0x4];
    int512_t zmm2_26;
    rax_76 = sub_1440f6a80(rbx_7, zmm1_27, zmm2_25, zmm0_34);
    *rax_76 = sub_1422a12b0;
    int32_t zmm1_29[0x4] =
        sub_144be98c0(rbx_7, sub_1440f6b00, "Factor", 1, zmm0_35, zmm1_28, zmm2_26, 0);
    int32_t zmm0_36[0x4];
    int32_t zmm1_30[0x4];
    int512_t zmm2_27;
    zmm0_36 = sub_140e7dd80(*rax_65, "Factor", 0xfffffffd, zmm1_29);
    int32_t zmm1_31[0x4] =
        sub_1440e4200(*rax_65, sub_1422a1250, "Duration", zmm0_36, zmm1_30, zmm2_27);
    sub_144be9000(*rax_65, 0xffffffff);
    int32_t zmm1_32[0x4] = sub_140e7de80(*rax_65, "Duration", 0xfffffffc, zmm1_31);
    int32_t zmm0_37[0x4];
    int32_t zmm1_33[0x4];
    int512_t zmm2_28;
    zmm0_37 = sub_140e7de80(*rax_65, "Duration", 0xfffffffc, zmm1_32);
    char* rcx_81 = *rax_65;
    int64_t (** rax_77)(void* arg1, int32_t arg2 @ zmm1) = *(rcx_81 + 8);
    *rax_77 = sub_1440d6210;
    rax_77[1] = 0;
    *(rax_77 + 0xc) = 2;
    *(rcx_81 + 8) += 0x10;
    int32_t zmm1_34[0x4] =
        sub_144be98c0(rcx_81, sub_1440f6d60, "Duration", 1, zmm0_37, zmm1_33, zmm2_28, 0);
    int32_t zmm0_38[0x4];
    int32_t zmm1_35[0x4];
    int512_t zmm2_29;
    zmm0_38 = sub_140e7dd80(*rax_65, "Duration", 0xfffffffd, zmm1_34);
    char* rbx_8 = *rax_65;
    int32_t (** rax_78)(AK::WriteBytesBuffer* this);
    int32_t zmm0_39[0x4];
    int32_t zmm1_36[0x4];
    int512_t zmm2_30;
    rax_78 =
        sub_144bea630(rbx_8, 8, AK::TempAlloc::DumpTempAllocsToFile, zmm0_38, zmm1_35, zmm2_29);
    *rax_78 = AK::WriteBytesBuffer::GetPos;
    int32_t zmm1_37[0x4] =
        sub_144be98c0(rbx_8, sub_1440f6e20, "EasingType", 1, zmm0_39, zmm1_36, zmm2_30, 0);
    sub_144be9000(*rax_65, 0xffffffff);
    int32_t zmm1_38[0x4] = sub_140e7de80(*rax_65, "EasingType", 0xfffffffc, zmm1_37);
    int32_t zmm0_40[0x4];
    int32_t zmm1_39[0x4];
    int512_t zmm2_31;
    zmm0_40 = sub_140e7de80(*rax_65, "EasingType", 0xfffffffc, zmm1_38);
    char* rcx_88 = *rax_65;
    int64_t (** rax_79)(void* arg1, int32_t arg2) = *(rcx_88 + 8);
    *rax_79 = sub_1440d6220;
    rax_79[1] = 0;
    *(rax_79 + 0xc) = 2;
    *(rcx_88 + 8) += 0x10;
    int32_t zmm1_40[0x4] =
        sub_144be98c0(rcx_88, sub_1440f6f40, "EasingType", 1, zmm0_40, zmm1_39, zmm2_31, 0);
    int32_t zmm0_41[0x4];
    int32_t zmm1_41[0x4];
    int512_t zmm2_32;
    zmm0_41 = sub_140e7dd80(*rax_65, "EasingType", 0xfffffffd, zmm1_40);
    int32_t zmm1_42[0x4] =
        sub_1440e4200(*rax_65, sub_1422a13b0, "TimeElapsed", zmm0_41, zmm1_41, zmm2_32);
    sub_144be9000(*rax_65, 0xffffffff);
    int32_t zmm1_43[0x4] = sub_140e7de80(*rax_65, "TimeElapsed", 0xfffffffc, zmm1_42);
    int32_t zmm0_42[0x4];
    int32_t zmm1_44[0x4];
    int512_t zmm2_33;
    zmm0_42 = sub_140e7de80(*rax_65, "TimeElapsed", 0xfffffffc, zmm1_43);
    char* rbx_9 = *rax_65;
    int32_t zmm0_43[0x4];
    int32_t zmm1_45[0x4];
    int512_t zmm2_34;
    zmm0_43 = sub_144be9730(rbx_9, "TimeElapsed", 0xb, zmm0_42, zmm1_44, zmm2_33);
    int32_t zmm1_46[0x4] =
        sub_144be98c0(rbx_9, sub_140e7dc80, "TimeElapsed", 1, zmm0_43, zmm1_45, zmm2_34, 0);
    int32_t zmm0_44[0x4];
    int32_t zmm1_47[0x4];
    int512_t zmm2_35;
    zmm0_44 = sub_140e7dd80(*rax_65, "TimeElapsed", 0xfffffffd, zmm1_46);
    char* rbx_10 = *rax_65;
    int32_t (** rax_80)(AK::ReadBytesSkip* this);
    int32_t zmm0_45[0x4];
    int32_t zmm1_48[0x4];
    int512_t zmm2_36;
    rax_80 =
        sub_144bea630(rbx_10, 8, AK::TempAlloc::DumpTempAllocsToFile, zmm0_44, zmm1_47, zmm2_35);
    *rax_80 = AK::ReadBytesSkip::Count;
    int32_t zmm1_49[0x4] =
        sub_144be98c0(rbx_10, sub_1440f6e20, "State", 1, zmm0_45, zmm1_48, zmm2_36, 0);
    sub_144be9000(*rax_65, 0xffffffff);
    int32_t zmm1_50[0x4] = sub_140e7de80(*rax_65, "State", 0xfffffffc, zmm1_49);
    int32_t zmm0_46[0x4];
    int32_t zmm1_51[0x4];
    int512_t zmm2_37;
    zmm0_46 = sub_140e7de80(*rax_65, "State", 0xfffffffc, zmm1_50);
    char* rbx_11 = *rax_65;
    int32_t zmm0_47[0x4];
    int32_t zmm1_52[0x4];
    int512_t zmm2_38;
    zmm0_47 = sub_144be9730(rbx_11, "State", 5, zmm0_46, zmm1_51, zmm2_37);
    int32_t zmm1_53[0x4] =
        sub_144be98c0(rbx_11, sub_140e7dc80, "State", 1, zmm0_47, zmm1_52, zmm2_38, 0);
    sub_140e7dd80(*rax_65, "State", 0xfffffffd, zmm1_53);
    rax_65[1] -= 3;
    void* rax_81 = *rax_65;
    *(rax_81 + 8) -= 0x30;
    int64_t var_4e0 = *rax_65;
    int32_t rax_83 = rax_65[1];
    rax_65[1] = 0;
    int32_t var_4d8 = rax_83;
    int32_t rax_84 = *(rax_65 + 0xc);
    *(rax_65 + 0xc) = 0;
    int32_t var_4d4 = rax_84;
    int64_t var_4d0 = rax_65[2];
    void* var_a08;
    sub_140e7d970(&var_a08, &var_4e0);
    void* rcx_106 = var_a08;
    int32_t var_a00;
    int32_t rdx_55 = var_a00;
    int32_t var_a00_1 = 0;
    int32_t var_9fc_1 = 0;

    if (rdx_55 != 1)
    {
        rdx_55 -= 1;
        *(rcx_106 + 8) -= 0x10;
    }

    int32_t var_9fc;
    int32_t rdx_56 = rdx_55 - var_9fc;

    if (rdx_56 > 0)
        sub_144be8e60(rcx_106, ~rdx_56);

    sub_140b94790(&var_a08);
    sub_140b94790(&var_f0);
    sub_140b94790(&var_968);
    sub_140b94790(&var_68);
    void var_288;
    int64_t* rax_87;
    int32_t zmm0_48[0x4];
    int32_t zmm1_54[0x4];
    int512_t zmm2_39;
    rax_87 = j_sub_1496d96d0(&var_288, arg1);
    int64_t var_7a0 = *rax_87;
    int32_t rcx_113 = rax_87[1];
    rax_87[1] = 0;
    int32_t var_798 = rcx_113;
    int32_t rcx_114 = *(rax_87 + 0xc);
    *(rax_87 + 0xc) = 0;
    int32_t var_794 = rcx_114;
    int64_t var_958;
    int64_t rdx_59 = sub_140b942b0(&var_958, "rdsdk", &var_7a0, 4, zmm0_48, zmm1_54, zmm2_39);
    int64_t var_790 = var_958;
    int32_t var_950_1 = 0;
    int32_t var_950;
    int32_t var_788 = var_950;
    int32_t var_94c_1 = 0;
    int32_t var_94c;
    int32_t var_784 = var_94c;
    char* var_a50;
    int32_t zmm0_49[0x4];
    int32_t zmm1_55[0x4];
    int512_t zmm2_40;
    zmm0_49 = sub_1440ebd30(&var_a50, rdx_59, &var_790, 0x8e4fffb4, 4);
    char* rax_91;
    int32_t zmm0_50[0x4];
    int32_t zmm1_56[0x4];
    int512_t zmm2_41;
    rax_91 =
        sub_144bea630(var_a50, 1, AK::TempAlloc::DumpTempAllocsToFile, zmm0_49, zmm1_55, zmm2_40);
    *rax_91 = arg2;
    int64_t var_a40;
    int32_t zmm0_51[0x4];
    int32_t zmm1_57[0x4];
    int512_t zmm2_42;
    zmm0_51 = sub_144be98c0(var_a50, sub_1440e42b0, var_a40, 1, zmm0_50, zmm1_56, zmm2_41, 0);
    char* rdi_17 = var_a50;
    int32_t rbx_14 = (*(rdi_17 + 8) - *(rdi_17 + 0x10)) >> 4;
    int32_t zmm1_58[0x4];
    int512_t zmm2_43;
    zmm1_58 = sub_144be9730(rdi_17, "__call", 6, zmm0_51, zmm1_57, zmm2_42);
    sub_144bea080(rdi_17, rbx_14 - 1, zmm2_43, sub_144be8f50(rdi_17, 0xfffffffe), zmm1_58);
    int32_t var_a48;
    int32_t var_a48_1 = var_a48 - 3;
    char* rax_92 = var_a50;
    *(rax_92 + 8) -= 0x30;
    char* var_4f8 = var_a50;
    int32_t var_a48_2 = 0;
    int32_t var_4f0 = var_a48_1;
    int32_t var_a44_1 = 0;
````

    int32_t var_a44;
    int32_t var_4ec = var_a44;
    int64_t var_4e8 = var_a40;
    void* var_ac0;
    sub_140e7d970(&var_ac0, &var_4f8);
    void* rcx_124 = var_ac0;
    int32_t var_ab8;
    int32_t rdx_62 = var_ab8;
    int32_t var_ab8_1 = 0;
    int32_t var_ab4_1 = 0;

    if (rdx_62 != 1)
    {
        rdx_62 -= 1;
        *(rcx_124 + 8) -= 0x10;
    }

    int32_t var_ab4;
    int32_t rdx_63 = rdx_62 - var_ab4;

    if (rdx_63 > 0)
        sub_144be8e60(rcx_124, ~rdx_63);

    sub_140b94790(&var_ac0);
    sub_140b94790(&var_a50);
    sub_140b94790(&var_958);
    sub_140b94790(&var_288);
    void var_278;
    int64_t* rax_98;
    int32_t zmm0_53[0x4];
    int32_t zmm1_59[0x4];
    int512_t zmm2_44;
    rax_98 = j_sub_1496d96d0(&var_278, arg1);
    int64_t var_780 = *rax_98;
    int32_t rcx_131 = rax_98[1];
    rax_98[1] = 0;
    int32_t var_778 = rcx_131;
    int32_t rcx_132 = *(rax_98 + 0xc);
    *(rax_98 + 0xc) = 0;
    int32_t var_774 = rcx_132;
    int64_t var_948;
    int64_t rdx_66 = sub_140b942b0(&var_948, "rdsdk", &var_780, 4, zmm0_53, zmm1_59, zmm2_44);
    int64_t var_770 = var_948;
    int32_t var_940_1 = 0;
    int32_t var_940;
    int32_t var_768 = var_940;
    int32_t var_93c_1 = 0;
    int32_t var_93c;
    int32_t var_764 = var_93c;
    char* var_588;
    int32_t zmm0_54[0x4];
    int32_t zmm1_60[0x4];
    int512_t zmm2_45;
    zmm0_54 = sub_1440eb8d0(&var_588, rdx_66, &var_770, 0x8e4fffb4, 4);
    int64_t var_578;
    int32_t zmm0_55[0x4];
    int32_t zmm1_61[0x4];
    int512_t zmm2_46;
    zmm0_55 = sub_144be98c0(var_588, sub_1440e4340, var_578, 0, zmm0_54, zmm1_60, zmm2_45, 0);
    int32_t zmm0_56[0x4];
    int32_t zmm1_62[0x4];
    int512_t zmm2_47;
    zmm0_56 = sub_140b941d0(var_588, 0xfffffffe, "__call", zmm0_55, zmm1_61, zmm2_46);
    int64_t* rax_102;
    int32_t zmm0_57[0x4];
    int32_t zmm1_63[0x4];
    int512_t zmm2_48;
    rax_102 = sub_1440dfeb0(&var_588, "Parallel", sub_1422816b0, zmm0_56, zmm1_62, zmm2_47);
    int64_t* rax_103;
    int32_t zmm0_58[0x4];
    int32_t zmm1_64[0x4];
    int512_t zmm2_49;
    rax_103 = sub_1440dfeb0(rax_102, "Chain", sub_142281650, zmm0_57, zmm1_63, zmm2_48);
    char* rbx_15 = *rax_103;
    void* (** rax_104)(void* arg1, int64_t* arg2, int32_t arg3[0x4] @ zmm0,
        int32_t arg4[0x4] @ zmm1);
    int32_t zmm0_59[0x4];
    int32_t zmm1_65[0x4];
    int512_t zmm2_50;
    rax_104 =
        sub_144bea630(rbx_15, 8, AK::TempAlloc::DumpTempAllocsToFile, zmm0_58, zmm1_64, zmm2_49);
    *rax_104 = sub_142281710;
    int32_t zmm0_60[0x4];
    int32_t zmm1_66[0x4];
    int512_t zmm2_51;
    zmm0_60 =
        sub_144be98c0(rbx_15, sub_1440f7130, &data_1454dcaf0, 1, zmm0_59, zmm1_65, zmm2_50, 0);
    sub_140b941d0(*rax_103, 0xfffffffd, "Add", zmm0_60, zmm1_66, zmm2_51);
    rax_103[1] -= 3;
    void* rax_105 = *rax_103;
    *(rax_105 + 8) -= 0x30;
    int64_t var_528 = *rax_103;
    int32_t rax_107 = rax_103[1];
    rax_103[1] = 0;
    int32_t var_520 = rax_107;
    int32_t rax_108 = *(rax_103 + 0xc);
    *(rax_103 + 0xc) = 0;
    int32_t var_51c = rax_108;
    int64_t var_518 = rax_103[2];
    void* var_ab0;
    sub_140e7d970(&var_ab0, &var_528);
    void* rcx_143 = var_ab0;
    int32_t var_aa8;
    int32_t rdx_68 = var_aa8;
    int32_t var_aa8_1 = 0;
    int32_t var_aa4_1 = 0;

    if (rdx_68 != 1)
    {
        rdx_68 -= 1;
        *(rcx_143 + 8) -= 0x10;
    }

    int32_t var_aa4;
    int32_t rdx_69 = rdx_68 - var_aa4;

    if (rdx_69 > 0)
        sub_144be8e60(rcx_143, ~rdx_69);

    sub_140b94790(&var_ab0);
    sub_140b94790(&var_588);
    sub_140b94790(&var_948);
    sub_140b94790(&var_278);
    void var_268;
    int64_t* rax_111;
    int32_t zmm0_61[0x4];
    int32_t zmm1_67[0x4];
    int512_t zmm2_52;
    rax_111 = j_sub_1496d96d0(&var_268, arg1);
    int64_t var_760 = *rax_111;
    int32_t rcx_150 = rax_111[1];
    rax_111[1] = 0;
    int32_t var_758 = rcx_150;
    int32_t rcx_151 = *(rax_111 + 0xc);
    *(rax_111 + 0xc) = 0;
    int32_t var_754 = rcx_151;
    int64_t var_938;
    int64_t rdx_72 = sub_140b942b0(&var_938, "rdsdk", &var_760, 4, zmm0_61, zmm1_67, zmm2_52);
    int64_t var_750 = var_938;
    int32_t var_930_1 = 0;
    int32_t var_930;
    int32_t var_748 = var_930;
    int32_t var_92c_1 = 0;
    int32_t var_92c;
    int32_t var_744 = var_92c;
    char* var_9b0;
    int32_t zmm0_62[0x4];
    int32_t zmm1_68[0x4];
    int512_t zmm2_53;
    zmm0_62 = sub_1440eb470(&var_9b0, rdx_72, &var_750, 0x8e4fffb4, 4);
    int64_t var_9a0;
    int32_t zmm0_63[0x4];
    int32_t zmm1_69[0x4];
    int512_t zmm2_54;
    zmm0_63 = sub_144be98c0(var_9b0, sub_1440e4510, var_9a0, 0, zmm0_62, zmm1_68, zmm2_53, 0);
    sub_140b941d0(var_9b0, 0xfffffffe, "__call", zmm0_63, zmm1_69, zmm2_54);
    int32_t var_9a8;
    int32_t var_9a8_1 = var_9a8 - 3;
    char* rax_115 = var_9b0;
    *(rax_115 + 8) -= 0x30;
    char* var_540 = var_9b0;
    int32_t var_9a8_2 = 0;
    int32_t var_538 = var_9a8_1;
    int32_t var_9a4_1 = 0;
    int32_t var_9a4;
    int32_t var_534 = var_9a4;
    int64_t var_530 = var_9a0;
    void* var_aa0;
    sub_140e7d970(&var_aa0, &var_540);
    void* rcx_157 = var_aa0;
    int32_t var_a98;
    int32_t rdx_74 = var_a98;
    int32_t var_a98_1 = 0;
    int32_t var_a94_1 = 0;

    if (rdx_74 != 1)
    {
        rdx_74 -= 1;
        *(rcx_157 + 8) -= 0x10;
    }

    int32_t var_a94;
    int32_t rdx_75 = rdx_74 - var_a94;

    if (rdx_75 > 0)
        sub_144be8e60(rcx_157, ~rdx_75);

    sub_140b94790(&var_aa0);
    sub_140b94790(&var_9b0);
    sub_140b94790(&var_938);
    sub_140b94790(&var_268);
    void var_108;
    int64_t* rax_121;
    int32_t zmm0_64[0x4];
    int32_t zmm1_70[0x4];
    int512_t zmm2_55;
    rax_121 = j_sub_1496d96d0(&var_108, arg1);
    int64_t var_740 = *rax_121;
    int32_t rcx_164 = rax_121[1];
    rax_121[1] = 0;
````

    int32_t var_738 = rcx_164;
    int32_t rcx_165 = *(rax_121 + 0xc);
    *(rax_121 + 0xc) = 0;
    int32_t var_734 = rcx_165;
    int64_t var_928;
    int64_t rdx_78 = sub_140b942b0(&var_928, "rdsdk", &var_740, 4, zmm0_64, zmm1_70, zmm2_55);
    int64_t var_730 = var_928;
    int32_t var_920_1 = 0;
    int32_t var_920;
    int32_t var_728 = var_920;
    int32_t var_91c_1 = 0;
    int32_t var_91c;
    int32_t var_724 = var_91c;
    char* var_7f8;
    int32_t zmm0_65[0x4];
    int32_t zmm1_71[0x4];
    int512_t zmm2_56;
    zmm0_65 = sub_1440eb010(&var_7f8, rdx_78, &var_730, 0x8e4fffb4, 4);
    int32_t zmm0_66[0x4];
    int32_t zmm1_72[0x4];
    int512_t zmm2_57;
    zmm0_66 = sub_144be9d00(var_7f8, 2, 0, zmm0_65, zmm1_71, zmm2_56);
    int32_t var_b08 = 1;
    int64_t* var_3a0 = &var_7f8;
    int32_t* var_398 = &var_b08;
    int32_t zmm0_67[0x4];
    int32_t zmm1_73[0x4];
    int512_t zmm2_58;
    zmm0_67 = sub_1440dffb0(&var_3a0, zmm1_72, zmm2_57, zmm0_66);
    int64_t* var_390 = &var_7f8;
    int32_t* var_388 = &var_b08;
    int32_t zmm0_68[0x4];
    int32_t zmm1_74[0x4];
    int512_t zmm2_59;
    zmm0_68 = sub_1440e0130(&var_390, zmm1_73, zmm2_58, zmm0_67);
    int64_t var_7e8;
    int32_t zmm0_69[0x4];
    int32_t zmm1_75[0x4];
    int512_t zmm2_60;
    zmm0_69 = sub_144be98c0(var_7f8, sub_1438dc410, var_7e8, 1, zmm0_68, zmm1_74, zmm2_59, 0);
    int32_t zmm0_70[0x4];
    int32_t zmm1_76[0x4];
    int512_t zmm2_61;
    zmm0_70 = sub_140b941d0(var_7f8, 0xfffffffe, "__call", zmm0_69, zmm1_75, zmm2_60);
    int64_t* rax_125;
    int32_t zmm0_71[0x4];
    int32_t zmm1_77[0x4];
    int512_t zmm2_62;
    rax_125 = sub_1440e02b0(&var_7f8, "FromValue", sub_1440e1cf0, zmm0_70, zmm1_76, zmm2_61);
    int64_t* rax_126;
    int32_t zmm0_72[0x4];
    int32_t zmm1_78[0x4];
    int512_t zmm2_63;
    rax_126 = sub_1440e02b0(rax_125, "ToValue", sub_1440e1ce0, zmm0_71, zmm1_77, zmm2_62);
    char* rbx_16 = *rax_126;
    int32_t zmm0_73[0x4];
    int32_t zmm1_79[0x4];
    int512_t zmm2_64;
    zmm0_73 =
        sub_144bea630(rbx_16, 1, AK::TempAlloc::DumpTempAllocsToFile, zmm0_72, zmm1_78, zmm2_63);
    int32_t zmm0_74[0x4];
    int32_t zmm1_80[0x4];
    int512_t zmm2_65;
    zmm0_74 = sub_144be98c0(rbx_16, sub_1440f7690, "SetCallback", 1, zmm0_73, zmm1_79, zmm2_64, 0);
    int32_t zmm0_75[0x4];
    int32_t zmm1_81[0x4];
    int512_t zmm2_66;
    zmm0_75 = sub_140b941d0(*rax_126, 0xfffffffd, "SetCallback", zmm0_74, zmm1_80, zmm2_65);
    char* rbx_17 = *rax_126;
    void* (** rax_127)(void* arg1, int32_t arg2 @ zmm1);
    int32_t zmm0_76[0x4];
    int32_t zmm1_82[0x4];
    int512_t zmm2_67;
    rax_127 =
        sub_144bea630(rbx_17, 8, AK::TempAlloc::DumpTempAllocsToFile, zmm0_75, zmm1_81, zmm2_66);
    *rax_127 = sub_1440e1c40;
    int32_t zmm0_77[0x4];
    int32_t zmm1_83[0x4];
    int512_t zmm2_68;
    zmm0_77 = sub_144be98c0(rbx_17, sub_1440f76e0, "SetDuration", 1, zmm0_76, zmm1_82, zmm2_67, 0);
    int32_t zmm0_78[0x4];
    int32_t zmm1_84[0x4];
    int512_t zmm2_69;
    zmm0_78 = sub_140b941d0(*rax_126, 0xfffffffd, "SetDuration", zmm0_77, zmm1_83, zmm2_68);
    char* rbx_18 = *rax_126;
    void* (** rax_128)(void* arg1, int32_t arg2);
    int32_t zmm0_79[0x4];
    int32_t zmm1_85[0x4];
    int512_t zmm2_70;
    rax_128 =
        sub_144bea630(rbx_18, 8, AK::TempAlloc::DumpTempAllocsToFile, zmm0_78, zmm1_84, zmm2_69);
    *rax_128 = sub_1440e1c30;
    int32_t zmm0_80[0x4];
    int32_t zmm1_86[0x4];
    int512_t zmm2_71;
    zmm0_80 =
        sub_144be98c0(rbx_18, sub_1440f78b0, "SetEasingType", 1, zmm0_79, zmm1_85, zmm2_70, 0);
    sub_140b941d0(*rax_126, 0xfffffffd, "SetEasingType", zmm0_80, zmm1_86, zmm2_71);
    rax_126[1] -= 3;
    void* rax_129 = *rax_126;
    *(rax_129 + 8) -= 0x30;
    int64_t var_510 = *rax_126;
    int32_t rax_131 = rax_126[1];
    rax_126[1] = 0;
    int32_t var_508 = rax_131;
    int32_t rax_132 = *(rax_126 + 0xc);
    *(rax_126 + 0xc) = 0;
    int32_t var_504 = rax_132;
    int64_t var_500 = rax_126[2];
    void* var_a90;
    sub_140e7d970(&var_a90, &var_510);
    void* rcx_185 = var_a90;
    int32_t var_a88;
    int32_t rdx_80 = var_a88;
    int32_t var_a88_1 = 0;
    int32_t var_a84_1 = 0;

    if (rdx_80 != 1)
    {
        rdx_80 -= 1;
        *(rcx_185 + 8) -= 0x10;
    }

    int32_t var_a84;
    int32_t rdx_81 = rdx_80 - var_a84;

    if (rdx_81 > 0)
        sub_144be8e60(rcx_185, ~rdx_81);

    sub_140b94790(&var_a90);
    sub_140b94790(&var_7f8);
    sub_140b94790(&var_928);
    sub_140b94790(&var_108);
    void var_118;
    int64_t* rax_135;
    int32_t zmm0_81[0x4];
    int32_t zmm1_87[0x4];
    int512_t zmm2_72;
    rax_135 = j_sub_1496d96d0(&var_118, arg1);
    int64_t var_720 = *rax_135;
    int32_t rcx_192 = rax_135[1];
    rax_135[1] = 0;
    int32_t var_718 = rcx_192;
    int32_t rcx_193 = *(rax_135 + 0xc);
    *(rax_135 + 0xc) = 0;
    int32_t var_714 = rcx_193;
    int64_t var_918;
    int64_t rdx_84 = sub_140b942b0(&var_918, "rdsdk", &var_720, 4, zmm0_81, zmm1_87, zmm2_72);
    int64_t var_710 = var_918;
    int32_t var_910_1 = 0;
    int32_t var_910;
    int32_t var_708 = var_910;
    int32_t var_90c_1 = 0;
    int32_t var_90c;
    int32_t var_704 = var_90c;
    char* var_b20;
    int32_t zmm0_82[0x4];
    int32_t zmm1_88[0x4];
    int512_t zmm2_73;
    zmm0_82 = sub_1440eabb0(&var_b20, rdx_84, &var_710, 0x8e4fffb4, 4);
    int64_t var_b10;
    int32_t zmm0_83[0x4];
    int32_t zmm1_89[0x4];
    int512_t zmm2_74;
    zmm0_83 = sub_144be98c0(var_b20, sub_1440e4a20, var_b10, 0, zmm0_82, zmm1_88, zmm2_73, 0);
    int32_t zmm0_84[0x4];
    int32_t zmm1_90[0x4];
    int512_t zmm2_75;
    zmm0_84 = sub_140b941d0(var_b20, 0xfffffffe, "__call", zmm0_83, zmm1_89, zmm2_74);
    char* rbx_19 = var_b20;
    void* (** rax_139)(void* arg1, int64_t* arg2, int32_t arg3[0x4] @ zmm0);
    int32_t zmm0_85[0x4];
    int32_t zmm1_91[0x4];
    int512_t zmm2_76;
    rax_139 =
        sub_144bea630(rbx_19, 8, AK::TempAlloc::DumpTempAllocsToFile, zmm0_84, zmm1_90, zmm2_75);
    *rax_139 = sub_144e44180;
    int32_t zmm0_86[0x4];
    int32_t zmm1_92[0x4];
    int512_t zmm2_77;
    zmm0_86 = sub_144be98c0(rbx_19, sub_1440f7a40, "SetFxToLoop", 1, zmm0_85, zmm1_91, zmm2_76, 0);
    int32_t zmm0_87[0x4];
    int32_t zmm1_93[0x4];
    int512_t zmm2_78;
    zmm0_87 = sub_140b941d0(var_b20, 0xfffffffd, "SetFxToLoop", zmm0_86, zmm1_92, zmm2_77);
    char* rbx_20 = var_b20;
    void* (** rax_140)(void* arg1, int32_t arg2, int32_t arg3[0x4] @ zmm0);
    int32_t zmm0_88[0x4];
    int32_t zmm1_94[0x4];
    int512_t zmm2_79;
    rax_140 =
        sub_144bea630(rbx_20, 8, AK::TempAlloc::DumpTempAllocsToFile, zmm0_87, zmm1_93, zmm2_78);
    *rax_140 = sub_144e44140;
    int32_t zmm0_89[0x4];
    int32_t zmm1_95[0x4];
    int512_t zmm2_80;
    zmm0_89 = sub_144be98c0(rbx_20, sub_1440f7bd0, "SetLoopCount", 1, zmm0_88, zmm1_94, zmm2_79, 0);
    sub_140b941d0(var_b20, 0xfffffffd, "SetLoopCount", zmm0_89, zmm1_95, zmm2_80);
    int32_t var_b18;
    int32_t var_b18_1 = var_b18 - 3;
````

    char* rax_141 = var_b20;
    *(rax_141 + 8) -= 0x30;
    char* var_558 = var_b20;
    int32_t var_b18_2 = 0;
    int32_t var_550 = var_b18_1;
    int32_t var_b14_1 = 0;
    int32_t var_b14;
    int32_t var_54c = var_b14;
    int64_t var_548 = var_b10;
    void* var_a38;
    sub_140e7d970(&var_a38, &var_558);
    void* rcx_205 = var_a38;
    int32_t var_a30;
    int32_t rdx_86 = var_a30;
    int32_t var_a30_1 = 0;
    int32_t var_a2c_1 = 0;

    if (rdx_86 != 1)
    {
        rdx_86 -= 1;
        *(rcx_205 + 8) -= 0x10;
    }

    int32_t var_a2c;
    int32_t rdx_87 = rdx_86 - var_a2c;

    if (rdx_87 > 0)
        sub_144be8e60(rcx_205, ~rdx_87);

    sub_140b94790(&var_a38);
    sub_140b94790(&var_b20);
    sub_140b94790(&var_918);
    sub_140b94790(&var_118);
    void var_128;
    int64_t* rax_147;
    int32_t zmm0_90[0x4];
    int32_t zmm1_96[0x4];
    int512_t zmm2_81;
    rax_147 = j_sub_1496d96d0(&var_128, arg1);
    int64_t var_700 = *rax_147;
    int32_t rcx_212 = rax_147[1];
    rax_147[1] = 0;
    int32_t var_6f8 = rcx_212;
    int32_t rcx_213 = *(rax_147 + 0xc);
    *(rax_147 + 0xc) = 0;
    int32_t var_6f4 = rcx_213;
    int64_t var_908;
    int64_t rdx_90 = sub_140b942b0(&var_908, "rdsdk", &var_700, 4, zmm0_90, zmm1_96, zmm2_81);
    int64_t var_6f0 = var_908;
    int32_t var_900_1 = 0;
    int32_t var_900;
    int32_t var_6e8 = var_900;
    int32_t var_8fc_1 = 0;
    int32_t var_8fc;
    int32_t var_6e4 = var_8fc;
    char* var_9c8;
    int32_t zmm0_91[0x4];
    int32_t zmm1_97[0x4];
    int512_t zmm2_82;
    zmm0_91 = sub_1440ea750(&var_9c8, rdx_90, &var_6f0, 0x8e4fffb4, 4);
    int64_t var_9b8;
    int32_t zmm0_92[0x4];
    int32_t zmm1_98[0x4];
    int512_t zmm2_83;
    zmm0_92 = sub_144be98c0(var_9c8, sub_1440e4be0, var_9b8, 0, zmm0_91, zmm1_97, zmm2_82, 0);
    sub_140b941d0(var_9c8, 0xfffffffe, "__call", zmm0_92, zmm1_98, zmm2_83);
    int32_t var_9c0;
    int32_t var_9c0_1 = var_9c0 - 3;
    char* rax_151 = var_9c8;
    *(rax_151 + 8) -= 0x30;
    char* var_570 = var_9c8;
    int32_t var_9c0_2 = 0;
    int32_t var_568 = var_9c0_1;
    int32_t var_9bc_1 = 0;
    int32_t var_9bc;
    int32_t var_564 = var_9bc;
    int64_t var_560 = var_9b8;
    void* var_a28;
    sub_140e7d970(&var_a28, &var_570);
    void* rcx_219 = var_a28;
    int32_t var_a20;
    int32_t rdx_92 = var_a20;
    int32_t var_a20_1 = 0;
    int32_t var_a1c_1 = 0;

    if (rdx_92 != 1)
    {
        rdx_92 -= 1;
        *(rcx_219 + 8) -= 0x10;
    }

    int32_t var_a1c;
    int32_t rdx_93 = rdx_92 - var_a1c;

    if (rdx_93 > 0)
        sub_144be8e60(rcx_219, ~rdx_93);

    sub_140b94790(&var_a28);
    sub_140b94790(&var_9c8);
    sub_140b94790(&var_908);
    sub_140b94790(&var_128);
    void var_138;
    int64_t* rax_157;
    int32_t zmm0_93[0x4];
    int32_t zmm1_99[0x4];
    int512_t zmm2_84;
    rax_157 = j_sub_1496d96d0(&var_138, arg1);
    int64_t var_6e0 = *rax_157;
    int32_t rcx_226 = rax_157[1];
    rax_157[1] = 0;
    int32_t var_6d8 = rcx_226;
    int32_t rcx_227 = *(rax_157 + 0xc);
    *(rax_157 + 0xc) = 0;
    int32_t var_6d4 = rcx_227;
    int64_t var_8f8;
    int64_t rdx_96 = sub_140b942b0(&var_8f8, "rdsdk", &var_6e0, 4, zmm0_93, zmm1_99, zmm2_84);
    int64_t var_6d0 = var_8f8;
    int32_t var_8f0_1 = 0;
    int32_t var_8f0;
    int32_t var_6c8 = var_8f0;
    int32_t var_8ec_1 = 0;
    int32_t var_8ec;
    int32_t var_6c4 = var_8ec;
    char* var_9e0;
    int32_t zmm0_94[0x4];
    int32_t zmm1_100[0x4];
    int512_t zmm2_85;
    zmm0_94 = sub_1440ea2f0(&var_9e0, rdx_96, &var_6d0, 0x8e4fffb4, 4);
    int64_t var_9d0;
    int32_t zmm0_95[0x4];
    int32_t zmm1_101[0x4];
    int512_t zmm2_86;
    zmm0_95 = sub_144be98c0(var_9e0, sub_1440e4e60, var_9d0, 0, zmm0_94, zmm1_100, zmm2_85, 0);
    sub_140b941d0(var_9e0, 0xfffffffe, "__call", zmm0_95, zmm1_101, zmm2_86);
    int32_t var_9d8;
    int32_t var_9d8_1 = var_9d8 - 3;
    char* rax_161 = var_9e0;
    *(rax_161 + 8) -= 0x30;
    char* var_408 = var_9e0;
    int32_t var_9d8_2 = 0;
    int32_t var_400 = var_9d8_1;
    int32_t var_9d4_1 = 0;
    int32_t var_9d4;
    int32_t var_3fc = var_9d4;
    int64_t var_3f8 = var_9d0;
    void* var_a18;
    sub_140e7d970(&var_a18, &var_408);
    void* rcx_233 = var_a18;
    int32_t var_a10;
    int32_t rdx_98 = var_a10;
    int32_t var_a10_1 = 0;
    int32_t var_a0c_1 = 0;

    if (rdx_98 != 1)
    {
        rdx_98 -= 1;
        *(rcx_233 + 8) -= 0x10;
    }

    int32_t var_a0c;
    int32_t rdx_99 = rdx_98 - var_a0c;

    if (rdx_99 > 0)
        sub_144be8e60(rcx_233, ~rdx_99);

    sub_140b94790(&var_a18);
    sub_140b94790(&var_9e0);
    sub_140b94790(&var_8f8);
    sub_140b94790(&var_138);
    void var_148;
    int64_t* rax_167;
    int32_t zmm0_96[0x4];
    int32_t zmm1_102[0x4];
    int512_t zmm2_87;
    rax_167 = j_sub_1496d96d0(&var_148, arg1);
    int64_t var_6c0 = *rax_167;
    int32_t rcx_240 = rax_167[1];
    rax_167[1] = 0;
    int32_t var_6b8 = rcx_240;
    int32_t rcx_241 = *(rax_167 + 0xc);
    *(rax_167 + 0xc) = 0;
    int32_t var_6b4 = rcx_241;
    int64_t var_8d8;
    int64_t rdx_102 = sub_140b942b0(&var_8d8, "rdsdk", &var_6c0, 4, zmm0_96, zmm1_102, zmm2_87);
    int64_t var_6b0 = var_8d8;
    int32_t var_8d0_1 = 0;
    int32_t var_8d0;
    int32_t var_6a8 = var_8d0;
    int32_t var_8cc_1 = 0;
    int32_t var_8cc;
    int32_t var_6a4 = var_8cc;
    char* var_9f8;
    int32_t zmm0_97[0x4];
    int32_t zmm1_103[0x4];
    int512_t zmm2_88;
    zmm0_97 = sub_1440e9e90(&var_9f8, rdx_102, &var_6b0, 0x8e4fffb4, 4);
    int64_t var_9e8;
    int32_t zmm0_98[0x4];
    int32_t zmm1_104[0x4];
    int512_t zmm2_89;
````

    zmm0_98 = sub_144be98c0(var_9f8, sub_1440e5060, var_9e8, 0, zmm0_97, zmm1_103, zmm2_88, 0);
    sub_140b941d0(var_9f8, 0xfffffffe, "__call", zmm0_98, zmm1_104, zmm2_89);
    int32_t var_9f0;
    int32_t var_9f0_1 = var_9f0 - 3;
    char* rax_171 = var_9f8;
    *(rax_171 + 8) -= 0x30;
    char* var_420 = var_9f8;
    int32_t var_9f0_2 = 0;
    int32_t var_418 = var_9f0_1;
    int32_t var_9ec_1 = 0;
    int32_t var_9ec;
    int32_t var_414 = var_9ec;
    int64_t var_410 = var_9e8;
    void* var_ad0;
    sub_140e7d970(&var_ad0, &var_420);
    void* rax_176 = var_ad0;
    int32_t var_ac8_1 = 0;
    void* var_8e8 = rax_176;
    int32_t var_ac8;

    if (var_ac8 != 1)
    {
        *(rax_176 + 8) -= 0x10;
        int32_t var_8e0_1 = var_ac8 - 1;
    }
    else
        int32_t var_8e0 = var_ac8;

    int32_t var_ac4;
    int32_t var_8dc = var_ac4;
    int32_t var_ac4_1 = 0;
    sub_140b94790(&var_8e8);
    sub_140b94790(&var_ad0);
    sub_140b94790(&var_9f8);
    sub_140b94790(&var_8d8);
    sub_140b94790(&var_148);
    void var_178;
    int64_t* rax_178;
    int32_t zmm0_99[0x4];
    int32_t zmm1_105[0x4];
    int512_t zmm2_90;
    rax_178 = j_sub_1496d96d0(&var_178, arg1);
    int64_t var_6a0 = *rax_178;
    int32_t rcx_256 = rax_178[1];
    rax_178[1] = 0;
    int32_t var_698 = rcx_256;
    int32_t rcx_257 = *(rax_178 + 0xc);
    *(rax_178 + 0xc) = 0;
    int32_t var_694 = rcx_257;
    int64_t var_8a8;
    int32_t zmm0_100[0x4];
    int32_t zmm1_106[0x4];
    int512_t zmm2_91;
    zmm0_100 = sub_140b942b0(&var_8a8, "rdsdk", &var_6a0, 4, zmm0_99, zmm1_105, zmm2_90);
    int64_t var_690 = var_8a8;
    int32_t var_8a0_1 = 0;
    int32_t var_8a0;
    int32_t var_688 = var_8a0;
    int32_t var_89c_1 = 0;
    int32_t var_89c;
    int32_t var_684 = var_89c;
    void var_d8;
    int512_t zmm2_92 = sub_1440e9870(&var_d8, zmm1_106, &var_690, 4, zmm0_100, zmm2_91);
    int64_t (* var_988)(int64_t* arg1) = sub_1438b3220;
    int32_t var_980 = 0;
    int64_t (* var_978)(int64_t* arg1) = sub_143b64f7c;
    int32_t var_970 = 0;
    int32_t zmm0_102[0x4] = var_988;
    int32_t var_158[0x4] = zmm0_102;
    int32_t zmm1_108[0x4] = var_978;
    int32_t var_168[0x4] = zmm1_108;
    int64_t* rax_182 = sub_1440e03b0(&var_d8, zmm1_108, &var_168, &var_158, zmm0_102, zmm2_92);
    rax_182[1] -= 3;
    void* rcx_261 = *rax_182;
    *(rcx_261 + 8) -= 0x30;
    int64_t var_438 = *rax_182;
    int32_t rcx_263 = rax_182[1];
    rax_182[1] = 0;
    int32_t var_430 = rcx_263;
    int32_t rcx_264 = *(rax_182 + 0xc);
    *(rax_182 + 0xc) = 0;
    int32_t var_42c = rcx_264;
    int64_t var_428 = rax_182[2];
    int64_t var_8b8;
    int64_t rdx_106 = sub_140e7d970(&var_8b8, &var_438);
    int64_t var_680 = var_8b8;
    int32_t var_8b0_1 = 0;
    int32_t var_8b0;
    int32_t var_678 = var_8b0;
    int32_t var_8ac_1 = 0;
    int32_t var_8ac;
    int32_t var_674 = var_8ac;
    char* var_ae8;
    int32_t zmm0_103[0x4];
    int32_t zmm1_109[0x4];
    int512_t zmm2_93;
    zmm0_103 = sub_1440e9410(&var_ae8, rdx_106, &var_680, 0x312f4ba3, 4);
    int32_t zmm0_104[0x4];
    int32_t zmm1_110[0x4];
    int512_t zmm2_94;
    zmm0_104 = sub_144be9d00(var_ae8, 2, 0, zmm0_103, zmm1_109, zmm2_93);
    int32_t var_b28 = 1;
    int64_t* var_380 = &var_ae8;
    int32_t* var_378 = &var_b28;
    int32_t zmm0_105[0x4];
    int32_t zmm1_111[0x4];
    int512_t zmm2_95;
    zmm0_105 = sub_1440e0590(&var_380, zmm1_110, zmm2_94, zmm0_104);
    int64_t* var_370 = &var_ae8;
    int32_t* var_368 = &var_b28;
    int32_t zmm0_106[0x4];
    int32_t zmm1_112[0x4];
    int512_t zmm2_96;
    zmm0_106 = sub_1440e0710(&var_370, zmm1_111, zmm2_95, zmm0_105);
    int64_t var_ad8;
    int32_t zmm0_107[0x4];
    int32_t zmm1_113[0x4];
    int512_t zmm2_97;
    zmm0_107 = sub_144be98c0(var_ae8, sub_1438dc410, var_ad8, 1, zmm0_106, zmm1_112, zmm2_96, 0);
    sub_140b941d0(var_ae8, 0xfffffffe, "__call", zmm0_107, zmm1_113, zmm2_97);
    int32_t var_ae0;
    int32_t var_ae0_1 = var_ae0 - 3;
    char* rax_187 = var_ae8;
    *(rax_187 + 8) -= 0x30;
    char* var_450 = var_ae8;
    int32_t var_ae0_2 = 0;
    int32_t var_448 = var_ae0_1;
    int32_t var_adc_1 = 0;
    int32_t var_adc;
    int32_t var_444 = var_adc;
    int64_t var_440 = var_ad8;
    void* var_b70;
    sub_140e7d970(&var_b70, &var_450);
    int32_t var_b68;
    void* var_8c8;

    if (var_b68 != 1)
    {
        void* rax_195 = var_b70;
        *(rax_195 + 8) -= 0x10;
        var_8c8 = var_b70;
        int32_t var_8c0_1 = var_b68 - 1;
    }
    else
    {
        var_8c8 = var_b70;
        int32_t var_8c0 = 1;
    }

    int32_t var_b64;
    int32_t var_8bc = var_b64;
    int32_t var_b64_1 = 0;
    int32_t var_b68_2 = 0;
    sub_140b94790(&var_8c8);
    sub_140b94790(&var_b70);
    sub_140b94790(&var_ae8);
    sub_140b94790(&var_8b8);
    sub_140b94790(&var_d8);
    sub_140b94790(&var_8a8);
    sub_140b94790(&var_178);
    void var_198;
    int64_t* rax_199;
    int32_t zmm0_108[0x4];
    int32_t zmm1_114[0x4];
    int512_t zmm2_98;
    rax_199 = j_sub_1496d96d0(&var_198, arg1);
    int64_t var_670 = *rax_199;
    int32_t rcx_282 = rax_199[1];
    rax_199[1] = 0;
    int32_t var_668 = rcx_282;
    int32_t rcx_283 = *(rax_199 + 0xc);
    *(rax_199 + 0xc) = 0;
    int32_t var_664 = rcx_283;
    int64_t var_878;
    int32_t zmm0_109[0x4];
    int32_t zmm1_115[0x4];
    int512_t zmm2_99;
    zmm0_109 = sub_140b942b0(&var_878, "rdsdk", &var_670, 4, zmm0_108, zmm1_114, zmm2_98);
    int64_t var_660 = var_878;
    int32_t var_870_1 = 0;
    int32_t var_870;
    int32_t var_658 = var_870;
    int32_t var_86c_1 = 0;
    int32_t var_86c;
    int32_t var_654 = var_86c;
    void var_c0;
    int512_t zmm2_100 = sub_1440e8df0(&var_c0, zmm1_115, &var_660, 4, zmm0_109, zmm2_99);
    int64_t (* var_b48)(int64_t* arg1) = sub_1438b3220;
    int32_t var_b40 = 0;
    int64_t (* var_5b8)(int64_t* arg1) = sub_143b64f7c;
    int32_t var_5b0 = 0;
    int32_t zmm0_111[0x4] = var_b48;
    int32_t var_188[0x4] = zmm0_111;
    int32_t zmm1_117[0x4] = var_5b8;
    var_5b8 = zmm1_117;
    int64_t* rax_203 = sub_1440e0890(&var_c0, zmm1_117, &var_5b8, &var_188, zmm0_111, zmm2_100);
    rax_203[1] -= 3;
    void* rcx_287 = *rax_203;
    *(rcx_287 + 8) -= 0x30;
    int64_t var_468 = *rax_203;
````

    int32_t rcx_289 = rax_203[1];
    rax_203[1] = 0;
    int32_t var_460 = rcx_289;
    int32_t rcx_290 = *(rax_203 + 0xc);
    *(rax_203 + 0xc) = 0;
    int32_t var_45c = rcx_290;
    int64_t var_458 = rax_203[2];
    int64_t var_888;
    int64_t rdx_110 = sub_140e7d970(&var_888, &var_468);
    int64_t var_650 = var_888;
    int32_t var_880_1 = 0;
    int32_t var_880;
    int32_t var_648 = var_880;
    int32_t var_87c_1 = 0;
    int32_t var_87c;
    int32_t var_644 = var_87c;
    char* var_b00;
    int32_t zmm0_112[0x4];
    int32_t zmm1_118[0x4];
    int512_t zmm2_101;
    zmm0_112 = sub_1440e8990(&var_b00, rdx_110, &var_650, 0x4429af91, 4);
    int32_t zmm0_113[0x4];
    int32_t zmm1_119[0x4];
    int512_t zmm2_102;
    zmm0_113 = sub_144be9d00(var_b00, 2, 0, zmm0_112, zmm1_118, zmm2_101);
    int32_t var_b24 = 1;
    int64_t* var_360 = &var_b00;
    int32_t* var_358 = &var_b24;
    int32_t zmm0_114[0x4];
    int32_t zmm1_120[0x4];
    int512_t zmm2_103;
    zmm0_114 = sub_1440e0a70(&var_360, zmm1_119, zmm2_102, zmm0_113);
    int64_t* var_350 = &var_b00;
    int32_t* var_348 = &var_b24;
    int32_t zmm0_115[0x4];
    int32_t zmm1_121[0x4];
    int512_t zmm2_104;
    zmm0_115 = sub_1440e0bf0(&var_350, zmm1_120, zmm2_103, zmm0_114);
    int64_t var_af0;
    int32_t zmm0_116[0x4];
    int32_t zmm1_122[0x4];
    int512_t zmm2_105;
    zmm0_116 = sub_144be98c0(var_b00, sub_1438dc410, var_af0, 1, zmm0_115, zmm1_121, zmm2_104, 0);
    sub_140b941d0(var_b00, 0xfffffffe, "__call", zmm0_116, zmm1_122, zmm2_105);
    int32_t var_af8;
    int32_t var_af8_1 = var_af8 - 3;
    char* rax_208 = var_b00;
    *(rax_208 + 8) -= 0x30;
    char* var_480 = var_b00;
    int32_t var_af8_2 = 0;
    int32_t var_478 = var_af8_1;
    int32_t var_af4_1 = 0;
    int32_t var_af4;
    int32_t var_474 = var_af4;
    int64_t var_470 = var_af0;
    void* var_b90;
    sub_140e7d970(&var_b90, &var_480);
    int32_t var_b88;
    void* var_898;

    if (var_b88 != 1)
    {
        void* rax_216 = var_b90;
        *(rax_216 + 8) -= 0x10;
        var_898 = var_b90;
        int32_t var_890_1 = var_b88 - 1;
    }
    else
    {
        var_898 = var_b90;
        int32_t var_890 = 1;
    }

    int32_t var_b84;
    int32_t var_88c = var_b84;
    int32_t var_b84_1 = 0;
    int32_t var_b88_2 = 0;
    sub_140b94790(&var_898);
    sub_140b94790(&var_b90);
    sub_140b94790(&var_b00);
    sub_140b94790(&var_888);
    sub_140b94790(&var_c0);
    sub_140b94790(&var_878);
    sub_140b94790(&var_198);
    void var_1a8;
    int64_t* rax_220;
    int32_t zmm0_117[0x4];
    int32_t zmm1_123[0x4];
    int512_t zmm2_106;
    rax_220 = j_sub_1496d96d0(&var_1a8, arg1);
    int64_t var_640 = *rax_220;
    int32_t rcx_308 = rax_220[1];
    rax_220[1] = 0;
    int32_t var_638 = rcx_308;
    int32_t rcx_309 = *(rax_220 + 0xc);
    *(rax_220 + 0xc) = 0;
    int32_t var_634 = rcx_309;
    int64_t var_858;
    int32_t zmm0_118[0x4];
    int32_t zmm1_124[0x4];
    int512_t zmm2_107;
    zmm0_118 = sub_140b942b0(&var_858, "rdsdk", &var_640, 4, zmm0_117, zmm1_123, zmm2_106);
    int64_t var_630 = var_858;
    int32_t var_850_1 = 0;
    int32_t var_850;
    int32_t var_628 = var_850;
    int32_t var_84c_1 = 0;
    int32_t var_84c;
    int32_t var_624 = var_84c;
    char* var_bb8;
    int32_t zmm0_119[0x4];
    int32_t zmm1_125[0x4];
    int512_t zmm2_108;
    zmm0_119 = sub_1440e8370(&var_bb8, zmm1_124, &var_630, 4, zmm0_118, zmm2_107);
    int64_t var_ba8;
    int32_t zmm0_120[0x4];
    int32_t zmm1_126[0x4];
    int512_t zmm2_109;
    zmm0_120 = sub_144be98c0(var_bb8, sub_1440e56e0, var_ba8, 0, zmm0_119, zmm1_125, zmm2_108, 0);
    int32_t zmm0_121[0x4];
    int32_t zmm1_127[0x4];
    int512_t zmm2_110;
    zmm0_121 = sub_140b941d0(var_bb8, 0xfffffffe, "__call", zmm0_120, zmm1_126, zmm2_109);

    if (!sub_140397160("__gc", 4, "Reset", 5))
    {
        char* rbx_21 = var_bb8;
        int64_t (** rax_225)(void* arg1);
        int32_t zmm0_122[0x4];
        int32_t zmm1_128[0x4];
        int512_t zmm2_111;
        rax_225 = sub_144bea630(rbx_21, 8, AK::TempAlloc::DumpTempAllocsToFile, zmm0_121, zmm1_127,
            zmm2_110);
        *rax_225 = sub_14227e2a0;
        int32_t zmm0_123[0x4];
        int32_t zmm1_129[0x4];
        int512_t zmm2_112;
        zmm0_123 =
            sub_144be98c0(rbx_21, sub_1440f8320, "Reset", 1, zmm0_122, zmm1_128, zmm2_111, 0);
        zmm0_121 = sub_140b941d0(var_bb8, 0xfffffffd, "Reset", zmm0_123, zmm1_129, zmm2_112);
    }

    char* rbx_22 = var_bb8;

    if (!sub_140397160("__gc", 4, "AddPoint", 8))
    {
        uint64_t (** rax_227)(void* arg1, double* arg2, char arg3, int32_t arg4[0x4] @ zmm0);
        int32_t zmm0_124[0x4];
        int32_t zmm1_130[0x4];
        int512_t zmm2_113;
        rax_227 = sub_144bea630(rbx_22, 8, AK::TempAlloc::DumpTempAllocsToFile, zmm0_121, zmm1_127,
            zmm2_110);
        *rax_227 = sub_14227e330;
        int32_t zmm0_125[0x4];
        int32_t zmm1_131[0x4];
        int512_t zmm2_114;
        zmm0_125 =
            sub_144be98c0(rbx_22, sub_1440f8400, "AddPoint", 1, zmm0_124, zmm1_130, zmm2_113, 0);
        zmm0_121 = sub_140b941d0(var_bb8, 0xfffffffd, "AddPoint", zmm0_125, zmm1_131, zmm2_114);
        rbx_22 = var_bb8;
    }

    if (!sub_140397160("__gc", 4, "DeletePoint", 0xb))
    {
        void (** rax_229)(void* arg1, int32_t arg2, char arg3);
        int32_t zmm0_126[0x4];
        int32_t zmm1_132[0x4];
        int512_t zmm2_115;
        rax_229 = sub_144bea630(rbx_22, 8, AK::TempAlloc::DumpTempAllocsToFile, zmm0_121, zmm1_127,
            zmm2_110);
        *rax_229 = sub_14227e4c0;
        int32_t zmm0_127[0x4];
        int32_t zmm1_133[0x4];
        int512_t zmm2_116;
        zmm0_127 =
            sub_144be98c0(rbx_22, sub_1440f85d0, "DeletePoint", 1, zmm0_126, zmm1_132, zmm2_115, 0);
        zmm0_121 = sub_140b941d0(var_bb8, 0xfffffffd, "DeletePoint", zmm0_127, zmm1_133, zmm2_116);
        rbx_22 = var_bb8;
    }

    if (!sub_140397160("__gc", 4, "CalculateApproximation", 0x16))
    {
        int64_t (** rax_231)(void* arg1, char arg2, int32_t arg3[0x4] @ zmm0) = *(rbx_22 + 8);
        *rax_231 = sub_1440d6400;
        rax_231[1] = 0;
        *(rax_231 + 0xc) = 2;
        *(rbx_22 + 8) += 0x10;
        int32_t zmm0_128[0x4];
        int32_t zmm1_134[0x4];
        int512_t zmm2_117;
        zmm0_128 = sub_144be98c0(rbx_22, sub_1440f8720, "CalculateApproximation", 1, zmm0_121,
            zmm1_127, zmm2_110, 0);
        zmm0_121 = sub_140b941d0(var_bb8, 0xfffffffd, "CalculateApproximation", zmm0_128, zmm1_134,
            zmm2_117);
        rbx_22 = var_bb8;
    }

    if (!sub_140397160("__gc", 4, "GetApproximationPosition", 0x18))
    {
        double* (** rax_233)(void* arg1, double* arg2, float arg3, char arg4,
````

            int32_t arg5[0x4] @ zmm6, int32_t arg6[0x4] @ zmm9);
        int32_t zmm0_129[0x4];
        int32_t zmm1_135[0x4];
        int512_t zmm2_118;
        rax_233 = sub_144bea630(rbx_22, 8, AK::TempAlloc::DumpTempAllocsToFile, zmm0_121, zmm1_127,
            zmm2_110);
        *rax_233 = j_sub_14a3c4d40;
        int32_t zmm1_136[0x4];
        int512_t zmm2_119;
        zmm1_136 = sub_144be98c0(rbx_22, sub_1440f87a0, "GetApproximationPosition", 1, zmm0_129,
            zmm1_135, zmm2_118, 0);
        int32_t zmm0_130[0x4] = sub_144be9000(var_bb8, 0xffffffff);
        int32_t zmm0_131[0x4];
        int32_t zmm1_137[0x4];
        int512_t zmm2_120;
        zmm0_131 = sub_140b941d0(var_bb8, 0xfffffffc, "GetApproximationPosition", zmm0_130,
            zmm1_136, zmm2_119);
        zmm0_121 = sub_140b941d0(var_bb8, 0xfffffffc, "GetApproximationPosition", zmm0_131,
            zmm1_137, zmm2_120);
        rbx_22 = var_bb8;
    }

    if (!sub_140397160("__gc", 4, "GetApproximationDirection", 0x19))
    {
        int64_t* (** rax_235)(void* arg1, int64_t* arg2, int128_t arg3 @ zmm2,
            int32_t arg4[0x4] @ zmm5, int32_t arg5[0x4] @ zmm6, int128_t arg6 @ zmm7);
        int32_t zmm0_132[0x4];
        int32_t zmm1_138[0x4];
        int512_t zmm2_121;
        rax_235 = sub_144bea630(rbx_22, 8, AK::TempAlloc::DumpTempAllocsToFile, zmm0_121, zmm1_127,
            zmm2_110);
        *rax_235 = sub_14227f480;
        int32_t zmm1_139[0x4];
        int512_t zmm2_122;
        zmm1_139 = sub_144be98c0(rbx_22, sub_1440f89a0, "GetApproximationDirection", 1, zmm0_132,
            zmm1_138, zmm2_121, 0);
        int32_t zmm0_133[0x4] = sub_144be9000(var_bb8, 0xffffffff);
        int32_t zmm0_134[0x4];
        int32_t zmm1_140[0x4];
        int512_t zmm2_123;
        zmm0_134 = sub_140b941d0(var_bb8, 0xfffffffc, "GetApproximationDirection", zmm0_133,
            zmm1_139, zmm2_122);
        zmm0_121 = sub_140b941d0(var_bb8, 0xfffffffc, "GetApproximationDirection", zmm0_134,
            zmm1_140, zmm2_123);
        rbx_22 = var_bb8;
    }

    int32_t zmm1_141[0x4] =
        sub_1440e58b0(rbx_22, sub_14050eee0, "Length", zmm0_121, zmm1_127, zmm2_110);
    sub_144be9000(var_bb8, 0xffffffff);
    int32_t zmm1_142[0x4] = sub_140e7de80(var_bb8, "Length", 0xfffffffc, zmm1_141);
    int32_t zmm0_135[0x4];
    int32_t zmm1_143[0x4];
    int512_t zmm2_124;
    zmm0_135 = sub_140e7de80(var_bb8, "Length", 0xfffffffc, zmm1_142);
    char* rbx_23 = var_bb8;
    int32_t zmm0_136[0x4];
    int32_t zmm1_144[0x4];
    int512_t zmm2_125;
    zmm0_136 = sub_144be9730(rbx_23, "Length", 6, zmm0_135, zmm1_143, zmm2_124);
    int32_t zmm1_145[0x4] =
        sub_144be98c0(rbx_23, sub_140e7dc80, "Length", 1, zmm0_136, zmm1_144, zmm2_125, 0);
    int32_t zmm0_137[0x4];
    int32_t zmm1_146[0x4];
    int512_t zmm2_126;
    zmm0_137 = sub_140e7dd80(var_bb8, "Length", 0xfffffffd, zmm1_145);
    int64_t* rax_236;
    int32_t zmm0_138[0x4];
    int32_t zmm1_147[0x4];
    int512_t zmm2_127;
    rax_236 =
        sub_1440e0d70(&var_bb8, "CurvePointCount", sub_142c8aa00, zmm0_137, zmm1_146, zmm2_126);
    int64_t* rax_237;
    int32_t zmm0_139[0x4];
    int32_t zmm1_148[0x4];
    int512_t zmm2_128;
    rax_237 = sub_1440e0d70(rax_236, "ApproximationPointCount", sub_142cd47c0, zmm0_138, zmm1_147,
        zmm2_127);
    int64_t* rax_238;
    int32_t zmm0_140[0x4];
    int32_t zmm1_149[0x4];
    int512_t zmm2_129;
    rax_238 = sub_1440e0ef0(rax_237, zmm1_148, zmm2_128, zmm0_139);
    int32_t zmm1_150[0x4] =
        sub_1440e58b0(*rax_238, sub_140be9a30, "TangentScale", zmm0_140, zmm1_149, zmm2_129);
    sub_144be9000(*rax_238, 0xffffffff);
    int32_t zmm1_151[0x4] = sub_140e7de80(*rax_238, "TangentScale", 0xfffffffc, zmm1_150);
    int32_t zmm0_141[0x4];
    int32_t zmm1_152[0x4];
    int512_t zmm2_130;
    zmm0_141 = sub_140e7de80(*rax_238, "TangentScale", 0xfffffffc, zmm1_151);
    char* rbx_24 = *rax_238;
    int64_t (** rax_239)(void* arg1, int32_t arg2 @ zmm1);
    int32_t zmm0_142[0x4];
    int32_t zmm1_153[0x4];
    int512_t zmm2_131;
    rax_239 =
        sub_144bea630(rbx_24, 8, AK::TempAlloc::DumpTempAllocsToFile, zmm0_141, zmm1_152, zmm2_130);
    *rax_239 = sub_143465fe0;
    int32_t zmm1_154[0x4] =
        sub_144be98c0(rbx_24, sub_1440f8fc0, "TangentScale", 1, zmm0_142, zmm1_153, zmm2_131, 0);
    int32_t zmm0_143[0x4];
    int32_t zmm1_155[0x4];
    int512_t zmm2_132;
    zmm0_143 = sub_140e7dd80(*rax_238, "TangentScale", 0xfffffffd, zmm1_154);
    int64_t* rax_240;
    int32_t zmm0_144[0x4];
    int32_t zmm1_156[0x4];
    int512_t zmm2_133;
    rax_240 = sub_1440e10b0(rax_238, "Minimum", sub_14063e050, zmm0_143, zmm1_155, zmm2_132);
    int64_t* rax_241 =
        sub_1440e10b0(rax_240, "Maximum", sub_1428b9cd0, zmm0_144, zmm1_156, zmm2_133);
    rax_241[1] -= 3;
    void* rcx_354 = *rax_241;
    *(rcx_354 + 8) -= 0x30;
    int64_t var_498 = *rax_241;
    int32_t rcx_356 = rax_241[1];
    rax_241[1] = 0;
    int32_t var_490 = rcx_356;
    int32_t rcx_357 = *(rax_241 + 0xc);
    *(rax_241 + 0xc) = 0;
    int32_t var_48c = rcx_357;
    int64_t var_488 = rax_241[2];
    void* var_b60;
    sub_140e7d970(&var_b60, &var_498);
    int32_t var_b58;
    void* var_868;

    if (var_b58 != 1)
    {
        void* rax_246 = var_b60;
        *(rax_246 + 8) -= 0x10;
        var_868 = var_b60;
        int32_t var_860_1 = var_b58 - 1;
    }
    else
    {
        var_868 = var_b60;
        int32_t var_860 = 1;
    }

    int32_t var_b54;
    int32_t var_85c = var_b54;
    int32_t var_b54_1 = 0;
    int32_t var_b58_2 = 0;
    sub_140b94790(&var_868);
    sub_140b94790(&var_b60);
    sub_140b94790(&var_bb8);
    sub_140b94790(&var_858);
    sub_140b94790(&var_1a8);
    void var_1c0;
    int64_t* rax_250;
    int32_t zmm0_145[0x4];
    int32_t zmm1_157[0x4];
    int512_t zmm2_134;
    rax_250 = j_sub_1496d96d0(&var_1c0, arg1);
    int64_t var_620 = *rax_250;
    int32_t rcx_366 = rax_250[1];
    rax_250[1] = 0;
    int32_t var_618 = rcx_366;
    int32_t rcx_367 = *(rax_250 + 0xc);
    *(rax_250 + 0xc) = 0;
    int32_t var_614 = rcx_367;
    int64_t var_838;
    int64_t rdx_115 = sub_140b942b0(&var_838, "rdsdk", &var_620, 4, zmm0_145, zmm1_157, zmm2_134);
    int64_t var_610 = var_838;
    int32_t var_830_1 = 0;
    int32_t var_830;
    int32_t var_608 = var_830;
    int32_t var_82c_1 = 0;
    int32_t var_82c;
    int32_t var_604 = var_82c;
    char* var_a68;
    int32_t zmm0_146[0x4];
    int32_t zmm1_158[0x4];
    int512_t zmm2_135;
    zmm0_146 = sub_1440e7f10(&var_a68, rdx_115, &var_610, 0x8e4fffb4, 4);
    char* rax_254;
    int32_t zmm0_147[0x4];
    int32_t zmm1_159[0x4];
    int512_t zmm2_136;
    rax_254 = sub_144bea630(var_a68, 1, AK::TempAlloc::DumpTempAllocsToFile, zmm0_146, zmm1_158,
        zmm2_135);
    *rax_254 = arg3;
    int64_t var_a58;
    int32_t zmm0_148[0x4];
    int32_t zmm1_160[0x4];
    int512_t zmm2_137;
    zmm0_148 = sub_144be98c0(var_a68, sub_1440e5960, var_a58, 1, zmm0_147, zmm1_159, zmm2_136, 0);
    sub_140b941d0(var_a68, 0xfffffffe, "__call", zmm0_148, zmm1_160, zmm2_137);
    int32_t var_a60;
    int32_t var_a60_1 = var_a60 - 3;
    char* rax_255 = var_a68;
    *(rax_255 + 8) -= 0x30;
    char* var_4b0 = var_a68;
    int32_t var_a60_2 = 0;
    int32_t var_4a8 = var_a60_1;
    int32_t var_a5c_1 = 0;
    int32_t var_a5c;
    int32_t var_4a4 = var_a5c;
````

    int64_t var_4a0 = var_a58;
    void* var_b38;
    sub_140e7d970(&var_b38, &var_4b0);
    int32_t var_b30;
    void* var_848;

    if (var_b30 != 1)
    {
        void* rax_263 = var_b38;
        *(rax_263 + 8) -= 0x10;
        var_848 = var_b38;
        int32_t var_840_1 = var_b30 - 1;
    }
    else
    {
        var_848 = var_b38;
        int32_t var_840 = 1;
    }

    int32_t var_b2c;
    int32_t var_83c = var_b2c;
    int32_t var_b2c_1 = 0;
    int32_t var_b30_2 = 0;
    sub_140b94790(&var_848);
    sub_140b94790(&var_b38);
    sub_140b94790(&var_a68);
    sub_140b94790(&var_838);
    sub_140b94790(&var_1c0);
    void var_1d0;
    int64_t* rax_267;
    int32_t zmm0_149[0x4];
    int32_t zmm1_161[0x4];
    int512_t zmm2_138;
    rax_267 = j_sub_1496d96d0(&var_1d0, arg1);
    int64_t var_600 = *rax_267;
    int32_t rcx_382 = rax_267[1];
    rax_267[1] = 0;
    int32_t var_5f8 = rcx_382;
    int32_t rcx_383 = *(rax_267 + 0xc);
    *(rax_267 + 0xc) = 0;
    int32_t var_5f4 = rcx_383;
    int64_t var_818;
    int64_t rdx_118 = sub_140b942b0(&var_818, "rdsdk", &var_600, 4, zmm0_149, zmm1_161, zmm2_138);
    int64_t var_5f0 = var_818;
    int32_t var_810_1 = 0;
    int32_t var_810;
    int32_t var_5e8 = var_810;
    int32_t var_80c_1 = 0;
    int32_t var_80c;
    int32_t var_5e4 = var_80c;
    char* var_a80;
    int32_t zmm0_150[0x4];
    int32_t zmm1_162[0x4];
    int512_t zmm2_139;
    zmm0_150 = sub_1440e7ab0(&var_a80, rdx_118, &var_5f0, 0x8e4fffb4, 4);
    char* rax_271;
    int32_t zmm0_151[0x4];
    int32_t zmm1_163[0x4];
    int512_t zmm2_140;
    rax_271 = sub_144bea630(var_a80, 1, AK::TempAlloc::DumpTempAllocsToFile, zmm0_150, zmm1_162,
        zmm2_139);
    *rax_271 = arg4;
    int64_t var_a70;
    int32_t zmm0_152[0x4];
    int32_t zmm1_164[0x4];
    int512_t zmm2_141;
    zmm0_152 = sub_144be98c0(var_a80, sub_1440e59f0, var_a70, 1, zmm0_151, zmm1_163, zmm2_140, 0);
    sub_140b941d0(var_a80, 0xfffffffe, "__call", zmm0_152, zmm1_164, zmm2_141);
    int32_t var_a78;
    int32_t var_a78_1 = var_a78 - 3;
    char* rax_272 = var_a80;
    *(rax_272 + 8) -= 0x30;
    char* var_4c8 = var_a80;
    int32_t var_a78_2 = 0;
    int32_t var_4c0 = var_a78_1;
    int32_t var_a74_1 = 0;
    int32_t var_a74;
    int32_t var_4bc = var_a74;
    int64_t var_4b8 = var_a70;
    void* var_b80;
    sub_140e7d970(&var_b80, &var_4c8);
    int32_t var_b78;
    void* var_828;

    if (var_b78 != 1)
    {
        void* rax_280 = var_b80;
        *(rax_280 + 8) -= 0x10;
        var_828 = var_b80;
        int32_t var_820_1 = var_b78 - 1;
    }
    else
    {
        var_828 = var_b80;
        int32_t var_820 = 1;
    }

    int32_t var_b74;
    int32_t var_81c = var_b74;
    int32_t var_b74_1 = 0;
    int32_t var_b78_2 = 0;
    sub_140b94790(&var_828);
    sub_140b94790(&var_b80);
    sub_140b94790(&var_a80);
    sub_140b94790(&var_818);
    sub_140b94790(&var_1d0);
    void var_1f0;
    int64_t* rax_284;
    int32_t zmm0_153[0x4];
    int32_t zmm1_165[0x4];
    int512_t zmm2_142;
    rax_284 = j_sub_1496d96d0(&var_1f0, arg1);
    int64_t var_5e0 = *rax_284;
    int32_t rcx_398 = rax_284[1];
    rax_284[1] = 0;
    int32_t var_5d8 = rcx_398;
    int32_t rcx_399 = *(rax_284 + 0xc);
    *(rax_284 + 0xc) = 0;
    int32_t var_5d4 = rcx_399;
    int64_t var_808;
    int64_t rdx_121 = sub_140b942b0(&var_808, "rdsdk", &var_5e0, 4, zmm0_153, zmm1_165, zmm2_142);
    int64_t var_5d0 = var_808;
    int32_t var_800_1 = 0;
    int32_t var_800;
    int32_t var_5c8 = var_800;
    int32_t var_7fc_1 = 0;
    int32_t var_7fc;
    int32_t var_5c4 = var_7fc;
    void var_a8;
    int32_t zmm0_154[0x4];
    int32_t zmm1_166[0x4];
    int512_t zmm2_143;
    zmm0_154 = sub_1440e7650(&var_a8, rdx_121, &var_5d0, 0x8e4fffb4, 4);
    void var_bf8;
    void var_1e0;
    void var_58;
    sub_140b94810(
        sub_1440e1b80(sub_1440e1230(&var_a8, zmm1_166, zmm2_143, zmm0_154, var_bf8), &var_1e0),
        &var_58);
    sub_140b94790(&var_58);
    sub_140b94790(&var_1e0);
    sub_140b94790(&var_a8);
    sub_140b94790(&var_808);
    sub_140b94790(&var_1f0);
    int64_t* rax_290;
    int32_t zmm0_155[0x4];
    int32_t zmm1_167[0x4];
    int512_t zmm2_144;
    rax_290 = j_sub_1496d96d0(&var_988, arg1);
    int64_t* rax_291;
    int64_t r8_60;
    rax_291 = sub_140b94710(rax_290, &var_978, "rdsdk", 4, zmm0_155, zmm1_167, zmm2_144);
    void* var_340;
    int64_t* rax_292;
    int32_t zmm0_156[0x4];
    int32_t zmm1_168[0x4];
    int512_t zmm2_145;
    rax_292 = sub_1440e1370(rax_291, &var_340, r8_60, 4);
    void* var_5a8;
    void var_200;
    sub_140b94810(sub_1440e1b80(sub_1440e13c0(rax_292, zmm1_168, zmm2_145, zmm0_156), &var_5a8),
        &var_200);
    sub_140b94790(&var_200);
    int32_t var_5a0;
    int32_t var_59c;
    int32_t rax_296 = var_5a0 - var_59c;

    if (rax_296 > 0)
    {
        int32_t rax_297 = ~rax_296;
        void* rdx_131 = var_5a8;

        if (rax_297 < 0)
            *(rdx_131 + 8) += (rax_297 + 1) << 4;
        else
        {
            int64_t r9_6 = rax_297 * 2;
            int64_t r8_61 = *(rdx_131 + 0x10);
            void* i_2 = *(rdx_131 + 8);

            while (i_2 < r8_61 + (r9_6 << 3))
            {
                *(i_2 + 0xc) = 0;
                *(rdx_131 + 8) += 0x10;
                i_2 = *(rdx_131 + 8);
                r8_61 = *(rdx_131 + 0x10);
            }

            *(rdx_131 + 8) = r8_61 + (r9_6 << 3);
        }
    }

    int32_t var_338;
    int32_t var_334;
    int32_t rax_303 = var_338 - var_334;

    if (rax_303 > 0)
    {
        int32_t rax_304 = ~rax_303;
        void* rdx_132 = var_340;
````

        if (rax_304 < 0)
            *(rdx_132 + 8) += (rax_304 + 1) << 4;
        else
        {
            int64_t r9_8 = rax_304 * 2;
            int64_t r8_62 = *(rdx_132 + 0x10);
            void* i_3 = *(rdx_132 + 8);

            while (i_3 < r8_62 + (r9_8 << 3))
            {
                *(i_3 + 0xc) = 0;
                *(rdx_132 + 8) += 0x10;
                i_3 = *(rdx_132 + 8);
                r8_62 = *(rdx_132 + 0x10);
            }

            *(rdx_132 + 8) = r8_62 + (r9_8 << 3);
        }
    }

    int32_t var_96c;
    int32_t rax_310 = var_970 - var_96c;

    if (rax_310 > 0)
    {
        int32_t rax_311 = ~rax_310;
        int64_t (* rdx_133)(int64_t* arg1) = var_978;

        if (rax_311 < 0)
            *(rdx_133 + 8) += (rax_311 + 1) << 4;
        else
        {
            int64_t r9_10 = rax_311 * 2;
            int64_t r8_63 = *(rdx_133 + 0x10);
            void* i_4 = *(rdx_133 + 8);

            while (i_4 < r8_63 + (r9_10 << 3))
            {
                *(i_4 + 0xc) = 0;
                *(rdx_133 + 8) += 0x10;
                i_4 = *(rdx_133 + 8);
                r8_63 = *(rdx_133 + 0x10);
            }

            *(rdx_133 + 8) = r8_63 + (r9_10 << 3);
        }
    }

    int32_t var_97c;
    int64_t result = var_980 - var_97c;

    if (result > 0)
    {
        int32_t rax_317 = ~result;
        int64_t (* rdx_134)(int64_t* arg1) = var_988;

        if (rax_317 < 0)
        {
            result = rax_317 + 1;
            *(rdx_134 + 8) += result << 4;
        }
        else
        {
            int64_t r9_12 = rax_317 * 2;
            int64_t r8_64 = *(rdx_134 + 0x10);
            void* i_5 = *(rdx_134 + 8);

            while (i_5 < r8_64 + (r9_12 << 3))
            {
                *(i_5 + 0xc) = 0;
                *(rdx_134 + 8) += 0x10;
                i_5 = *(rdx_134 + 8);
                r8_64 = *(rdx_134 + 0x10);
            }

            result = r8_64 + (r9_12 << 3);
            *(rdx_134 + 8) = result;
        }
    }

    int32_t rdx_136 = var_b98_2 - var_b94_1;

    if (rdx_136 <= 0)
        return result;

    return sub_144be8e60(var_ba0, ~rdx_136);
}
````
