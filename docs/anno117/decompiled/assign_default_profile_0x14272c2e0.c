/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): CONFIRMED: only code ref to "AssignDefaultProfile" (0x14272c8b9); compares "InheritedIndex". */
  uint64_t sub_14272c2e0(int64_t* arg1, char* arg2)

{
    (*(*arg1 + 0x18))();
    void* rax_1 = sub_14272caf0(arg1);
    void* rbx = rax_1;
    int128_t var_148 = {0};
    int64_t var_138 = 0;
    int64_t var_130 = 0xf;
    var_148 = 0;
    char const* const var_178 = "Type";
    int64_t var_170 = 4;
    sub_140407250(arg2, &var_178, &var_148);
    int128_t* rax_2 = &var_148;

    if (var_130 > 0xf)
        rax_2 = var_148;

    var_178 = rax_2;
    int64_t var_170_1 = var_138;
    arg1[2] = sub_1427c0690(&var_178, arg1[2]);
    var_178 = "Variations";
    int64_t var_170_2 = 0xa;

    if (sub_140431520(arg2, &var_178))
        sub_14279e5e0(&arg1[3]);

    var_178 = "Variations";
    int64_t var_170_3 = 0xa;
    char const* const var_188;

    if (sub_140430b10(arg2, &var_178, 0))
    {
        void** rsi_1 = &arg2[8];
        void* i = *(*rsi_1 + 0x28);
        var_188 = nullptr;
        int64_t var_180_1 = 0;

        if (i)
        {
            int512_t zmm7_1;
            zmm7_1 = data_14638db70;

            do
            {
                void* i_1 = i;
                i = *(i + 0x30);
                int128_t zmm6_1 = *(i_1 + 8);
                void** rdx_4 = *(arg2 + 0x18);

                if (rdx_4 == *(arg2 + 0x20))
                    sub_1403fb110(&arg2[0x10], rdx_4, rsi_1);
                else
                {
                    *rdx_4 = *rsi_1;
                    *(arg2 + 0x18) += 8;
                }

                *rsi_1 = i_1;
                char const* const var_128 = "Item";
                int64_t var_120_1 = 4;
                int128_t var_168 = zmm6_1;
                int32_t rax_9 = sub_140464260(&var_168, &var_128);
                int32_t rax_10;

                if (rax_9)
                {
                    char const* const var_118 = "Item ";
                    int64_t var_110_1 = 5;
                    var_168 = zmm6_1;
                    rax_10 = sub_140464260(&var_168, &var_118);
                }

                if (!rax_9 || !rax_10)
                {
                    int32_t r14_1 = -1;
                    int32_t arg_8 = 0xffffffff;
                    char const* const var_108 = "VectorElement";
                    int64_t var_100_1 = 0xd;
                    char rax_11;
                    int128_t zmm7_2;
                    rax_11 = sub_140430b10(arg2, &var_108, 0);

                    if (rax_11)
                    {
                        char const* const var_d8_1 = "InheritedIndex";
                        int64_t var_d0_1 = 0xe;

                        if (arg2[0x91])
                        {
                            void* rdx_13 = *rsi_1;

                            if (rdx_13)
                            {
                                for (void* j = *(rdx_13 + 0x28); j; j = *(j + 0x30))
                                {
                                    int64_t* rax_15 = *(j + 8);

                                    if (*(j + 0x10) == 0xe && *rax_15 == 0x6574697265686e49
                                        && rax_15[1] == 0x646e4964 && *(rax_15 + 0xc) == 0x7865)
                                    {
                                        void* rbx_2 = *rsi_1;
                                        *rsi_1 = j;
                                        sub_140430340(arg2, j, &arg_8);
                                        *rsi_1 = rbx_2;
                                        r14_1 = arg_8;
                                        break;
                                    }
                                }
                            }
                        }
                        else
                        {
                            char const* const var_f8 = "InheritedIndex";
                            int64_t var_f0_1 = 0xe;
                            j_sub_1483e7b50(arg2, &var_f8);
                            struct .?AVakSSkjzqrTTnRQaa::VTable* const var_c8_1 =
                                &.?AVakSSkjzqrTTnRQaa::`vftable';
                            char const* const var_c0_1 = "InheritedIndex";
                            int128_t var_b8_1 = zmm7_2;
                            int32_t var_a8_1 = 0xffffffff;
                            int64_t var_a0;
                            __builtin_memset(&var_a0, 0, 0x18);

                            if (!arg2[0x91])
                            {
                                var_168 = 0;
                                *(&var_168 + 8) = 0;
                                var_168 = 0x2d;
                                int128_t __saved_zmm7;
                                int128_t* r9_2 = &__saved_zmm7;
                                uint32_t j_2 = 1;
                                uint32_t j_1;

                                do
                                {
                                    r9_2 -= 1;
                                    j_1 = j_2 / 0xa;
                                    *r9_2 = j_2 - j_1 * 0xa + 0x30;
                                    j_2 = j_1;
                                } while (j_1);
                                void* rbx_1 = &__saved_zmm7 - r9_2;

                                if (rbx_1 <= 0xb)
                                {
                                    sub_145243590((&var_168 + 1), r9_2, rbx_1);
                                    char* rax_13 = (&var_168 + 1) + rbx_1;
                                    var_178 = rax_13;
                                    var_170_3 = 0;
                                    int128_t var_158_1 = var_178;
                                    int128_t* var_e8 = &var_168;
                                    int64_t var_e0_1 = rax_13 - &var_168;
                                    sub_14042fcf0(arg2, &var_e8);
                                }
                                else
                                {
                                    var_178 = (&var_168 + 0xc);
                                    var_170_3 = 0x84;
                                }
                            }
                            else
                            {
                                void* var_88;
                                sub_14043e1e0(&var_88, nullptr, 0, &arg_8);
                                r14_1 = arg_8;
                            }

                            var_168 = var_d8_1;
                            j_sub_1483e8c90(arg2, &var_168);
                        }

                        if (arg2[0x91])
                        {
                            void* rcx_19 = *(arg2 + 0x18);

                            if (*(arg2 + 0x10) != rcx_19)
                            {
                                *rsi_1 = *(rcx_19 - 8);
                                *(arg2 + 0x18) = rcx_19 - 8;
                            }
                        }
                        else
                        {
                            var_188 = "VectorElement";
                            int64_t var_180_2 = 0xd;
                            j_sub_1483e8c90(arg2, &var_188);
                        }
                    }

                    int64_t* r8_5;

                    if (!rax_11 || r14_1 == 0xffffffff || !rax_1)
                    {
                        TEB* gsbase;

                        if (data_14753b7a0 > *(0x10 + *gsbase->ThreadLocalStoragePointer))
                        {
                            sub_144f79d74(&data_14753b7a0);
````

                            if (data_14753b7a0 == 0xffffffff)
                            {
                                data_14753b7a8 = 0;
                                atexit(sub_1453790c0);
                                sub_144f79d08(&data_14753b7a0);
                            }
                        }

                        r8_5 = &data_14753b7a8;
                    }
                    else
                    {
                        int64_t rcx_21 = *(rax_1 + 0x18);
                        int64_t rdx_15 = r14_1;

                        if (rdx_15 >= (*(rax_1 + 0x20) - rcx_21) >> 3)
                        {
                            sub_14272b6a0();
                            r8_5 = &data_14753b7a8;
                        }
                        else
                            r8_5 = rcx_21 + (rdx_15 << 3);
                    }

                    int64_t* rax_24 = arg1[4];

                    if (rax_24 == arg1[5])
                        sub_1427a9fd0(&arg1[3], rax_24, r8_5);
                    else
                    {
                        arg_8 = rax_24;
                        *rax_24 = 0;
                        sub_140bc9140(rax_24, r8_5);
                        arg1[4] += 8;
                    }

                    sub_14272b620(arg1[4] - 8, arg2);
                }

                void* rcx_26 = *(arg2 + 0x18);

                if (*(arg2 + 0x10) != rcx_26)
                {
                    *rsi_1 = *(rcx_26 - 8);
                    *(arg2 + 0x18) = rcx_26 - 8;
                }
            } while (i);

            rsi_1 = &arg2[8];
            rbx = rax_1;
        }

        if (arg2[0x91])
        {
            void* rax_26 = *(arg2 + 0x18);

            if (*(arg2 + 0x10) != rax_26)
            {
                *rsi_1 = *(rax_26 - 8);
                *(arg2 + 0x18) = rax_26 - 8;
            }
        }
        else
        {
            var_188 = "Variations";
            int64_t var_180_3 = 0xa;
            j_sub_1483e8c90(arg2, &var_188);
        }
    }

    int64_t* rbx_3;

    if (!rbx)
    {
        sub_14272bdf0();
        rbx_3 = &data_14753b7c0;
    }
    else
        rbx_3 = rbx + 0x30;

    sub_14272bd80(&arg1[6], rbx_3);
    var_188 = "Skins";
    int64_t var_180_4 = 5;

    if (sub_140430b10(arg2, &var_188, 0))
    {
        sub_14272b780(&arg1[6], arg2, rbx_3);

        if (arg2[0x91])
        {
            void* rax_29 = *(arg2 + 0x18);

            if (*(arg2 + 0x10) != rax_29)
            {
                *(arg2 + 8) = *(rax_29 - 8);
                *(arg2 + 0x18) = rax_29 - 8;
            }
        }
        else
        {
            var_188 = "Skins";
            int64_t var_180_5 = 5;
            j_sub_1483e8c90(arg2, &var_188);
        }
    }

    var_188 = "AssignDefaultProfile";
    int64_t var_180_6 = 0x14;
    sub_140405620(arg2, &var_188, &arg1[0xd], 0);
    var_188 = "DefaultProfile";
    int64_t var_180_7 = 0xe;
    sub_140407380(arg2, &var_188, arg1 + 0x6c, 0);
    var_188 = "AddToObjectGroups";
    int64_t var_180_8 = 0x11;
    sub_140405620(arg2, &var_188, &arg1[0xe], 0);
    var_188 = "AddToEditorObjectGrid";
    int64_t var_180_9 = 0x15;
    sub_140405620(arg2, &var_188, arg1 + 0x71, 0);
    var_188 = "PlacableInEditor";
    int64_t var_180_10 = 0x10;
    sub_140405620(arg2, &var_188, arg1 + 0x72, 0);
    var_188 = "SelectableInEditor";
    int64_t var_180_11 = 0x12;
    sub_140405620(arg2, &var_188, arg1 + 0x73, 0);
    var_188 = "IgnoreForMinimapGeneration";
    int64_t var_180_12 = 0x1a;
    sub_140405620(arg2, &var_188, arg1 + 0x74, 0);
    var_188 = "LoadFromDemoSavegame";
    int64_t var_180_13 = 0x14;
    sub_140405620(arg2, &var_188, arg1 + 0x75, 0);
    var_188 = "LoadFromDemoMap";
    int64_t var_180_14 = 0xf;
    uint64_t result = sub_140405620(arg2, &var_188, arg1 + 0x76, 0);

    if (var_130 > 0xf)
    {
        void* rcx_44 = var_148;
        void* rax_31 = rcx_44;

        if (var_130 + 1 >= 0x1000)
        {
            rcx_44 = *(rcx_44 - 8);

            if (rax_31 - rcx_44 - 8 > 0x1f)
            {
                _invoke_watson(nullptr, nullptr, nullptr, 0, 0);
                /* no return */
            }
        }

        result = j_j_free(rcx_44);
    }

    result = 1;
    return result;
}
````
