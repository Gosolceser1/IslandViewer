/* Anno 1800 0x140eb51a0 curve_sampler_u0_lerp — CONFIRMED: calls 0x141fb8350 at 0x140eb551a, three-component lerp 0x140eb5531..0x140eb557a, then direction 0x141fb6b50 at 0x140eb558b | Binary Ninja HLIL via MCP (all pages) (881 insns); see the doc that cites this file. */
---
tool: "bn_function_decompile"
function: "0x140eb51a0"
arch: "x86_64"
name: "sub_140eb51a0"
platform: "windows-x86_64"
language: "Pseudo C"
offset: 0
limit: 1000
count: 884
total: 884
nextOffset: null
truncated: false
needsUpdate: false
---

````bn-pseudoc
  uint64_t sub_140eb51a0(void* arg1, void* arg2, int128_t arg3 @ zmm6, int128_t arg4 @ zmm7, int128_t arg5 @ zmm8, int128_t arg6 @ zmm9, int128_t arg7 @ zmm10, int128_t arg8 @ zmm11, int128_t arg9 @ zmm12, int128_t arg10 @ zmm13, int128_t arg11 @ zmm14, int128_t arg12 @ zmm15)

{
    int128_t var_c8 = arg10;
    int128_t var_d8 = arg11;
    void* r14 = arg2;
    TEB* gsbase;
    int64_t rbx = *gsbase->ThreadLocalStoragePointer;
    uint64_t result = *(0x15a8 + rbx);

    if (result)
    {
        void* rdi_1 = *(result + 0xe8);

        if (rdi_1)
        {
            result = sub_140231b80();
            uint64_t result_3 = result;

            if (result)
            {
                result = sub_140231d70();
                uint64_t result_5 = result;
                uint64_t result_1 = result;

                if (result)
                {
                    void* rcx = *(0x15a8 + rbx);
                    int16_t rbx_1 = 0;

                    if (rcx)
                        rbx_1 = *(rcx + 8);

                    int16_t arg_18 = rbx_1;
                    int64_t* var_1e8 = nullptr;
                    int32_t var_1e0_1 = 0;
                    int32_t var_f8_1 = 0;
                    int64_t var_280_1 = 0;
                    struct .?AVOGA::.?AVUSO::VTable* const var_2b8 =
                        &.?AVUSO::`vftable'{for `.?AVOGA'};
                    float var_2b0_1 = &var_1e8;
                    struct .?AVOGA::.?AVUSO::VTable* const* var_280_2 = &var_2b8;
                    sub_1407ba5a0(rdi_1, 0x182, &var_2b8);

                    if (var_280_2)
                    {
                        (*var_280_2)->vFunc_4(var_280_2, var_280_2 != &var_2b8);
                        int64_t var_280_3 = 0;
                    }

                    int64_t* r12_1 = arg1 + 8;
                    int64_t rdx_2 = *r12_1;
                    r12_1[1] = rdx_2;
                    uint64_t r8_2 = var_f8_1;
                    int64_t r9_1 = r8_2 * 3;
                    int64_t rax_3;
                    int64_t rdx_3;
                    rdx_3 = HIGHQ(0x6666666666666667 * (r12_1[2] - rdx_2));
                    rax_3 = LOWQ(0x6666666666666667 * (r12_1[2] - rdx_2));
                    int64_t rdx_4 = rdx_3 >> 3;

                    if (r9_1 > rdx_4 + (rdx_4 >> 0x3f))
                    {
                        if (r9_1 > 0xccccccccccccccc)
                        {
                        label_140eb5fe7:
                            sub_140056250();
                            /* no return */
                        }

                        sub_140f042f0(r12_1, r9_1);
                        r8_2 = var_f8_1;
                    }

                    int64_t* r13_1 = &var_1e8;

                    if (r8_2 > 0x1e)
                        r13_1 = var_1e8;

                    int64_t* rcx_6 = &var_1e8;

                    if (r8_2 > 0x1e)
                        rcx_6 = var_1e8;

                    void* rdi_2 = &rcx_6[r8_2];
                    void* var_360_1 = rdi_2;
                    float zmm10 = 0.5f;
                    uint32_t* var_398;
                    int32_t* var_390;
                    float i;
                    float var_378;
                    struct .?AVBZD::VTable* var_348;
                    float var_330[0x4];
                    void var_278;
                    uint32_t result_4;
                    float zmm6;
                    uint128_t zmm7;

                    if (r13_1 != rdi_2)
                    {
                        int512_t zmm12;
                        zmm12 = 0x80000000;
                        float zmm9 = 15f;
                        uint128_t zmm8 = 0x3f800000;

                        do
                        {
                            int64_t* rcx_7 = *(*r13_1 + 8);
                            r8_2 = 1;
                            void* rax_9;
                            rax_9 = (*(*rcx_7 + 0x18))(rcx_7, 0x17a, r8_2);

                            if (rax_9)
                            {
                                void** var_258;
                                sub_140a36cd0(&var_258, rax_9 + 0x10);
                                int64_t var_250;
                                int64_t var_248;
                                void var_220;

                                if ((var_248 - var_250) / 0x3c >= 2)
                                {
                                    int32_t var_1f0;
                                    zmm7 = var_1f0;
                                    var_378 = zmm9 / zmm7;
                                    zmm6 = zmm7 / zmm9;
                                    zmm6 = (zmm6 - floorf(zmm6)) * zmm9;
                                    float i_14 = 24f;

                                    if (!(i_14 <= zmm6))
                                    {
                                        do
                                            zmm6 = zmm6 + zmm9;
                                         while (i_14 > zmm6);
                                    }

                                    zmm6 = zmm6 * zmm10 / zmm7;

                                    if (!(zmm6 < zmm10))
                                        zmm6 = 0.499998987f;

                                    result_4 = 0;
                                    i_14 = zmm6 - 9.99999997e-07f;
                                    float i_15 = i_14;
                                    float* rax_13 = &result_4;

                                    if ({0} <= i_14)
                                        rax_13 = &i_15;

                                    uint128_t result_11 = *rax_13;
                                    result_4 = result_11;
                                    i_14 = zmm8 - zmm6;
                                    i = i_14;

                                    if (!(i_14 <= result_11))
                                    {
                                        do
                                        {
                                            uint32_t var_370;
                                            var_398 = &var_370;
                                            char rax_14;
                                            int128_t zmm6_1;
                                            rax_14 = sub_141fb8350(&var_258, result_11, &var_2b8,
                                                &var_330, var_398);

                                            if (rax_14)
                                            {
                                                var_330[2];
                                                var_330[0];
                                                int64_t* rax_15;
                                                uint128_t zmm9_1;
                                                uint64_t zmm10_1;
                                                int128_t zmm12_1;
                                                rax_15 = sub_141fb6b50(&var_258, &var_278,
                                                    result_11, zmm6_1, zmm8);
                                                uint128_t zmm6_3 = rax_15[1];
                                                uint128_t zmm7_2 = *rax_15;
                                                uint128_t zmm1_1 = zmm7_2;
                                                zmm1_1 = zmm1_1 * zmm7_2;
                                                uint128_t zmm0_7 = zmm6_3;
                                                zmm0_7 = zmm0_7 * zmm6_3;
                                                zmm1_1 = zmm1_1 + zmm0_7;

                                                if (0f > zmm1_1)
                                                    zmm0_7 = sqrtf(zmm1_1);
                                                else
                                                    zmm0_7 = _mm_sqrt_ss(0, zmm1_1);

                                                uint128_t zmm11;

                                                if (zmm0_7 <= zmm9_1)
                                                {
                                                    zmm1_1 = zmm9_1;
                                                    zmm11 = zmm9_1;
                                                }
                                                else
                                                {
                                                    zmm1_1 = zmm8;
                                                    zmm1_1 = zmm1_1 / zmm0_7;
                                                    zmm11 = zmm1_1;
                                                    zmm11 = zmm11 * zmm6_3;
                                                    zmm1_1 = zmm1_1 * zmm7_2;
                                                }

                                                zmm0_7 = zmm1_1 ^ zmm12_1;
                                                zmm1_1 - zmm9_1;

                                                if (FCMP_UO(zmm1_1, zmm9_1) || !(zmm1_1 == zmm9_1))
                                                {
                                                    zmm11 - zmm9_1;

                                                    if (FCMP_UO(zmm11, zmm9_1)
                                                        || !(zmm11 == zmm9_1))
                                                    {
                                                        int32_t j = 0;
                                                        float zmm9_2 = zmm10_1 * 0.25f;
                                                        bool cond:7_1 = true;

                                                        do
                                                        {
                                                            uint64_t zmm0_8;

                                                            zmm0_8 = cond:7_1 ? zmm8 : 0xbf800000;

                                                            zmm8 = zmm0_7;
                                                            zmm8 = zmm8 * zmm0_8;
                                                            uint128_t zmm7_3 = zmm11;
                                                            zmm7_3 = zmm7_3 * zmm0_8;
                                                            zmm1_1 = zmm8;
                                                            zmm1_1 = zmm1_1 * zmm9_2;
                                                            zmm1_1 = zmm1_1 + arg10;
                                                            zmm0_8 = zmm7_3;
                                                            zmm0_8 = zmm0_8 * zmm9_2;
                                                            zmm0_8 = zmm0_8 + arg11;
                                                            int32_t var_350 = zmm0_8;
                                                            uint32_t var_34c_1 = zmm1_1;
                                                            zmm0_8 = zmm7_3;
                                                            zmm0_8 = zmm0_8 * zmm10_1;
                                                            zmm0_8 = zmm0_8 + arg11;
                                                            int32_t var_358 = zmm0_8;
                                                            float var_354_1 =
                                                                zmm8 * zmm10_1 + arg10;
                                                            void* rcx_15 = *(result_5 + 0x220);
                                                            int64_t rdx_13 = *(rcx_15 + 0xb0);
                                                            int64_t r8_4 =
                                                                *(*(rcx_15 + 0xa8) + 0x18);
                                                            void* rcx_16;

                                                            if (r8_4
                                                                    < (*(rcx_15 + 0xb8) - rdx_13) >> 3)
                                                                rcx_16 = *(rdx_13 + (r8_4 << 3));

                                                            char rax_21;

                                                            if (
                                                                    r8_4 >= (*(rcx_15 + 0xb8) - rdx_13) >> 3
                                                                    || !rcx_16)
                                                                rax_21 = -3;
                                                            else
                                                            {
                                                                int64_t* r14_1 = *(rcx_16 + 0x18);
                                                                int64_t rsi_1 = *(*r14_1 + 0x10);
                                                                zmm6_3 = *(rcx_16 + 0xc);
                                                                zmm0_8 = arg10;
                                                                zmm0_8 = zmm0_8 / zmm6_3;
                                                                int32_t rdi_3 = floorf(zmm0_8);
                                                                int32_t var_36c;
                                                                rsi_1(r14_1, &var_36c,
                                                                    floorf(arg11 / zmm6_3), rdi_3, var_398,
                                                                    var_390, i);
                                                                rax_21 = var_36c;
                                                                result_5 = result_1;
                                                            }

                                                            if ((rax_21 & 3) == 1)
                                                            {
                                                                zmm0_8 = zmm10_1;
                                                                zmm0_8 = zmm0_8 - zmm9_2;
                                                                int32_t rdx_15 = zmm0_8;

                                                                if (rdx_15 < 2)
                                                                    rdx_15 = 2;

                                                                char var_2d0_1 = 0;
                                                                void* rcx_18 = *(result_5 + 0x220);
                                                                int64_t r8_6 = *(rcx_18 + 0xb0);
                                                                int64_t r9_4 =
                                                                    *(*(rcx_18 + 0xa8) + 0x18);

                                                                if (r9_4
                                                                    < (*(rcx_18 + 0xb8) - r8_6) >> 3)
                                                                {
                                                                    void* rcx_19 = *(r8_6 + (r9_4 << 3));

                                                                    if (rcx_19)
                                                                    {
                                                                        uint64_t var_2d8;
                                                                        uint64_t var_2c8 = var_2d8;
                                                                        int32_t var_2c0_1 = var_2d0_1;
                                                                        var_390 = &var_2c8;
                                                                        var_398 = rdx_15;
                                                                        void* var_2f0;
                                                                        char rax_28;
                                                                        int32_t zmm7_4;
                                                                        int32_t zmm8_1;
                                                                        rax_28 = sub_141be8cb0(rcx_19 + 8,
                                                                            &var_350, &var_358, &var_2f0, zmm7_3,
                                                                            var_398, var_390);

                                                                        if (rax_28)
                                                                        {
                                                                            var_348 = var_2f0;
                                                                            int32_t var_340_1 = zmm7_4 ^ zmm12_1;
                                                                            int32_t var_33c_1 = zmm8_1 ^ zmm12_1;
                                                                            char var_338_1 = 0;
                                                                            int32_t* rdx_17 = r12_1[1];

                                                                            if (rdx_17 == r12_1[2])
                                                                                sub_140f0d8d0(r12_1, rdx_17, &var_348);
                                                                            else
                                                                            {
                                                                                *rdx_17 = var_348;
                                                                                rdx_17[4] = var_338_1;
                                                                                r12_1[1] += 0x14;
                                                                            }
                                                                        }
                                                                    }
                                                                }
                                                            }

                                                            j += 1;
                                                            cond:7_1 = j != 1;
                                                            zmm8 = 0x3f800000;
                                                        } while (j <= 1);

                                                        result_11 = result_4;
                                                    }
                                                }
                                            }

                                            result_11 = result_11 + var_378;
                                            result_4 = result_11;
                                        } while (i > result_11);

                                        zmm10 = 0.5f;
                                        rdi_2 = var_360_1;
                                    }

                                    var_258 = &.?AVRYJ::`vftable';
                                    sub_1400d6240(&var_220);
                                    r8_2 = sub_1402b0920(&var_250);
                                    zmm9 = 15f;
                                }
                                else
                                {
                                    var_258 = &.?AVRYJ::`vftable';
                                    sub_1400d6240(&var_220);
                                    r8_2 = sub_1402b0920(&var_250);
                                }
                            }

                            r13_1 = &r13_1[1];
                        } while (r13_1 != rdi_2);

                        rbx_1 = arg_18;
                        r14 = arg2;
                    }

                    __builtin_memset(&var_330, 0, 0x10);
                    void* r13_2 = nullptr;
                    int64_t var_320_1 = 0;
                    uint32_t rdx_18 = rbx_1 >> 6 & 0x7f;
                    int64_t r8_11 = (*(r14 + 0x30) & ((((rdx_18 ^ 0xcbf29ce484222325)
                        * 0x100000001b3) ^ rdx_18 >> 8) * 0x100000001b3)) * 2;
                    int64_t rcx_29 = *(r14 + 0x18);
                    result = *(rcx_29 + (r8_11 << 3) + 8);
                    uint64_t result_8 = *(r14 + 8);
                    int64_t* i_13;

                    if (result == result_8)
                    {
                    label_140eb5f2f:
                        i_13 = var_330[0];
                    }
                    else
                    {
                        while (rdx_18 != *(result + 0x10))
                        {
                            if (result == *(rcx_29 + (r8_11 << 3)))
                                goto label_140eb5f2f_1;

                            result = *(result + 8);
                        }

                        if (!result)
                            result = result_8;

                        if (result == result_8)
                        {
                        label_140eb5f2f_1:
                            i_13 = var_330[0];
                        }
                        else
                        {
                            int64_t* rdx_19 = result + 0x18;
                            var_378 = rdx_19;
                            int64_t rax_32 = rdx_19[0x14];
                            int64_t* rcx_31;

                            if (rax_32 <= 0x28)
                                rcx_31 = rdx_19;
                            else
                            {
                                rcx_31 = *rdx_19;
                                rdx_19 = rcx_31;
                                var_378 = rcx_31;
                            }

                            result = rcx_31 + (rax_32 << 2);
                            uint64_t result_2 = result;
                            int64_t* result_10 = var_330[2];
                            i_13 = var_330[0];
                            uint128_t zmm0_15;

                            if (rdx_19 == result)
                            {
                            label_140eb5d79:
                                int64_t rbx_4 = r12_1[1];
                                result_4 = rbx_4;
                                uint128_t* r13_4 = *r12_1;

                                if (r13_4 != rbx_4)
                                {
                                    int64_t i_12 = (result_10 - i_13) >> 3;

                                    do
                                    {
                                        void* rcx_47 = *(result_1 + 0x220);
                                        int64_t rdx_30 = *(rcx_47 + 0xb0);
                                        int64_t r8_19 = *(*(rcx_47 + 0xa8) + 0x18);
                                        void* rcx_48;

                                        if (r8_19 < (*(rcx_47 + 0xb8) - rdx_30) >> 3)
                                            rcx_48 = *(rdx_30 + (r8_19 << 3));

                                        int32_t r9_12;

                                        if (r8_19 >= (*(rcx_47 + 0xb8) - rdx_30) >> 3 || !rcx_48)
                                            r9_12 = 0x3ffffffd;
                                        else
                                        {
                                            int64_t* rsi_3 = *(rcx_48 + 0x18);
                                            int64_t rdi_5 = *(*rsi_3 + 0x10);
                                            zmm0_15 = *(r13_4 + 4);
                                            zmm6 = *(rcx_48 + 0xc);
                                            zmm0_15 = zmm0_15 / zmm6;
                                            int32_t rbx_5 = floorf(zmm0_15);
                                            rdi_5(rsi_3, &arg_18, floorf(*r13_4 / zmm6), rbx_5,
                                                var_398, var_390, i);
                                            r9_12 = arg_18;
                                            rbx_4 = result_4;
                                        }

                                        int32_t r9_14 = r9_12 >> 2 & 0xfffffff;
                                        int64_t* result_7 = i_13;
                                        int64_t i_1 = i_12;

                                        if (i_12 > 0)
                                        {
                                            do
                                            {
                                                uint64_t i_9 = i_1 >> 1;
                                                int32_t* rax_64 = &result_7[i_9];

                                                if (*rax_64 >= r9_14)
                                                    i_1 = i_9;
                                                else
                                                {
                                                    result_7 = &rax_64[2];
                                                    i_1 += -1 - i_9;
                                                }
                                            } while (i_1 > 0);
                                        }

                                        if (result_7 != result_10)
                                            result = &result_7[1];

                                        if (result_7 == result_10 || r9_14 < *result_7)
                                            result = result_7;

                                        if (result_7 == result)
                                            result_7 = result_10;

                                        if (result_7 != result_10)
                                        {
                                            int64_t r10_1 = *(arg1 + 0x20);
                                            uint64_t r9_15 = *(result_7 + 4);
                                            int64_t rax_67;
                                            int64_t rdx_32;
                                            rdx_32 = HIGH
                                                Q(0x2aaaaaaaaaaaaaab * (*(arg1 + 0x28) - r10_1));
                                            rax_67 =
                                                LOWQ(0x2aaaaaaaaaaaaaab * (*(arg1 + 0x28) - r10_1));
                                            int64_t rdx_33 = rdx_32 >> 2;
                                            result = rdx_33 >> 0x3f;

                                            if (r9_15 < rdx_33 + result)
                                            {
                                                int64_t* rcx_53 = r10_1 + r9_15 * 0x18;
                                                uint128_t* rdx_35 = rcx_53[1];

                                                if (rdx_35 == rcx_53[2])
                                                    result = sub_140f0d8d0(rcx_53, rdx_35, r13_4);
                                                else
                                                {
                                                    *rdx_35 = *r13_4;
                                                    result = r13_4[1];
                                                    rdx_35[1] = result;
                                                    rcx_53[1] += 0x14;
                                                }
                                            }
                                        }

                                        r13_4 += 0x14;
                                    } while (r13_4 != rbx_4);
                                }
                            }
                            else
                            {
                                while (true)
                                {
                                    uint32_t result_9 = *rdx_19;
                                    result_4 = result_9;
                                    int64_t r9_6 = *(result_3 + 0x258);
                                    uint64_t result_13 = result_9;
                                    int64_t rax_33;
                                    int64_t rdx_20;
                                    rdx_20 =
                                        HIGHQ(0xe38e38e38e38e39 * (*(result_3 + 0x260) - r9_6));
                                    rax_33 = LOWQ(0xe38e38e38e38e39 * (*(result_3 + 0x260) - r9_6));
                                    int64_t rdx_21 = rdx_20 >> 3;
                                    result = rdx_21 >> 0x3f;

                                    if (result_13 >= rdx_21 + result)
                                        break;

                                    uint64_t rax_36 = result_13 * 0x12;
                                    zmm0_15 = _mm_cvtepi32_ps(*(r9_6 + (rax_36 << 3) + 4));
                                    zmm7 = _mm_cvtepi32_ps(*(r9_6 + (rax_36 << 3)));
                                    zmm7 = zmm7 + zmm10;
                                    zmm0_15 = zmm0_15 + zmm10;
                                    void* rcx_35 = *(result_5 + 0x220);
                                    int64_t rdx_23 = *(rcx_35 + 0xb0);
                                    int64_t r8_12 = *(*(rcx_35 + 0xa8) + 0x18);
                                    void* rcx_36;

                                    if (r8_12 < (*(rcx_35 + 0xb8) - rdx_23) >> 3)
                                        rcx_36 = *(rdx_23 + (r8_12 << 3));

                                    int32_t result_6;

                                    if (r8_12 >= (*(rcx_35 + 0xb8) - rdx_23) >> 3 || !rcx_36)
                                        result_6 = 0x3ffffffd;
                                    else
                                    {
                                        int64_t* rsi_2 = *(rcx_36 + 0x18);
                                        int64_t rdi_4 = *(*rsi_2 + 0x10);
                                        zmm6 = *(rcx_36 + 0xc);
                                        zmm0_15 = zmm0_15 / zmm6;
                                        int32_t rbx_3 = floorf(zmm0_15);
                                        zmm7 = zmm7 / zmm6;
                                        rdi_4(rsi_2, &arg_18, floorf(zmm7), rbx_3, var_398,
                                            var_390, i);
                                        result_6 = arg_18;
                                    }

                                    result = result_6;
                                    result &= 3;

                                    if (result != 1)
                                    {
                                        float i_10 = result_6 >> 2 & 0xfffffff;
                                        int64_t* i_3 = i_13;
                                        int64_t i_11 = (result_10 - i_13) >> 3;
                                        int64_t i_2 = i_11;

                                        if (i_11 > 0)
                                        {
                                            do
                                            {
                                                uint64_t i_7 = i_2 >> 1;
                                                int32_t* rax_42 = &i_3[i_7];

                                                if (*rax_42 >= i_10)
                                                    i_2 = i_7;
                                                else
                                                {
                                                    i_3 = &rax_42[2];
                                                    i_2 += -1 - i_7;
                                                }
                                            } while (i_2 > 0);
                                        }

                                        if (i_3 == result_10 || i_10 < *i_3)
                                        {
                                            i = i_10;
                                            int32_t var_384_1 = 0;
                                            int64_t* i_18;
                                            int64_t* result_12;
                                            int64_t r12_4;
                                            int64_t r13_3;

                                            if ((i_3 == result_10 || i_10 < *i_3)
                                                && (i_3 == i_13 || i_3[-1] < i_10))
                                            {
                                                r12_4 = (i_3 - i_13) >> 3;

                                                if (result_10 == r13_2)
                                                {
                                                    if (!i_11)
                                                    {
                                                        r13_3 = 1;
                                                    label_140eb5cc3:
                                                        int64_t* i_20 =
                                                            sub_1443f72a0(r13_3 << 3, 0x10);
                                                        i_18 = i_20;

                                                        if (!i_20)
                                                        {
                                                            sub_1400850b0(&var_278);
                                                            sub_1443d81d4(&var_278,
                                                                &data_145e47880);
                                                            goto label_140eb5fe7;
                                                        }
                                                    }
                                                    else
                                                    {
                                                        r13_3 = i_11 * 2;

                                                        if (r13_3)
                                                            goto label_140eb5cc3;

                                                        i_18 = nullptr;
                                                    }

                                                    i_18[r12_4] = i;
                                                    int64_t* i_17 = i_13;
                                                    int64_t* i_22 = i_18;

                                                    if (i_13 != i_3)
                                                    {
                                                        do
                                                        {
                                                            *i_22 = *i_17;
                                                            i_22 = &i_22[1];
                                                            i_17 = &i_17[1];
                                                        } while (i_17 != i_3);
                                                    }

                                                    result_12 = &i_22[1];

                                                    for (; i_3 != result_10; i_3 = &i_3[1])
                                                    {
                                                        *result_12 = *i_3;
                                                        result_12 = &result_12[1];
                                                    }

                                                    goto label_140eb5d26;
                                                }

                                                if (i_3 != result_10)
                                                {
                                                    int32_t* rcx_43 = &result_10[-1];
                                                    *result_10 = *rcx_43;
                                                    int64_t i_4 = (rcx_43 - i_3) >> 3;

                                                    if (i_4 > 0)
                                                    {
                                                        int32_t* r8_18 = result_10 - rcx_43;

                                                        do
                                                        {
                                                            rcx_43 = &rcx_43[-2];
                                                            *(r8_18 + rcx_43) = *rcx_43;
                                                            *(r8_18 + rcx_43 + 4) = rcx_43[1];
                                                            i_4 -= 1;
                                                        } while (i_4 > 0);
                                                    }

                                                    *i_3 = i_10;
                                                    result_10 = &result_10[1];
                                                    var_330[2] = result_10;
                                                    i_3 = &i_13[r12_4];
                                                }
                                                else
                                                {
                                                label_140eb5c41:
                                                    *result_10 = i;
                                                    result_10 = &result_10[1];
                                                    var_330[2] = result_10;
                                                    i_3 = &i_13[r12_4];
                                                }
                                            }
                                            else
                                            {
                                                i_3 = i_13;
                                                int64_t i_5 = i_11;

                                                if (i_11 > 0)
                                                {
                                                    do
                                                    {
                                                        uint64_t i_8 = i_5 >> 1;
                                                        int32_t* rax_44 = &i_3[i_8];

                                                        if (*rax_44 >= i_10)
                                                            i_5 = i_8;
                                                        else
                                                        {
                                                            i_3 = &rax_44[2];
                                                            i_5 += -1 - i_8;
                                                        }
                                                    } while (i_5 > 0);
                                                }

                                                if (i_3 == result_10 || i_10 < *i_3)
                                                {
                                                    r12_4 = (i_3 - i_13) >> 3;

                                                    if (result_10 == r13_2)
                                                    {
                                                        if (!i_11)
                                                        {
                                                            r13_3 = 1;
                                                        label_140eb5bc5:
                                                            int64_t* i_19 =
                                                                sub_1443f72a0(r13_3 << 3, 0x10);
                                                            i_18 = i_19;

                                                            if (!i_19)
                                                            {
                                                                sub_1400850b0(&var_348);
                                                                sub_1443d81d4(&var_348,
                                                                    &data_145e47880);
                                                                breakpoint();
                                                            }
                                                        }
                                                        else
                                                        {
                                                            r13_3 = i_11 * 2;

                                                            if (r13_3)
                                                                goto label_140eb5bc5;

                                                            i_18 = nullptr;
                                                        }

                                                        i_18[r12_4] = i;
                                                        int64_t* i_16 = i_13;
                                                        int64_t* i_21 = i_18;

                                                        if (i_13 != i_3)
                                                        {
                                                            do
                                                            {
                                                                *i_21 = *i_16;
                                                                i_21 = &i_21[1];
                                                                i_16 = &i_16[1];
                                                            } while (i_16 != i_3);
                                                        }

                                                        result_12 = &i_21[1];

                                                        for (; i_3 != result_10; i_3 = &i_3[1])
                                                        {
                                                            *result_12 = *i_3;
                                                            result_12 = &result_12[1];
                                                        }

                                                    label_140eb5d26:

                                                        if (i_13)
                                                            sub_1443f7284(i_13);

                                                        var_330[0] = i_18;
                                                        i_13 = i_18;
                                                        var_330[2] = result_12;
                                                        r13_2 = &i_18[r13_3];
                                                        void* var_320_2 = r13_2;
                                                        result_10 = result_12;
                                                        i_3 = &i_13[r12_4];
                                                    }
                                                    else
                                                    {
                                                        if (i_3 == result_10)
                                                            goto label_140eb5c41;

                                                        int64_t* rcx_40 = &result_10[-1];
                                                        *result_10 = *rcx_40;
                                                        int64_t i_6 = (rcx_40 - i_3) >> 3;

                                                        if (i_6 > 0)
                                                        {
                                                            int32_t* r8_16 = result_10 - rcx_40;

                                                            do
                                                            {
                                                                rcx_40 = &rcx_40[-1];
                                                                *(r8_16 + rcx_40) = *rcx_40;
                                                                *(r8_16 + rcx_40 + 4) = *(rcx_40 + 4);
                                                                i_6 -= 1;
                                                            } while (i_6 > 0);
                                                        }

                                                        *i_3 = i;
                                                        result_10 = &result_10[1];
                                                        var_330[2] = result_10;
                                                        i_3 = &i_13[r12_4];
                                                    }
                                                }
                                            }
                                        }

                                        result = result_4;
                                        *(i_3 + 4) = result;
                                    }

                                    rdx_19 = var_378 + 4;
                                    var_378 = rdx_19;

                                    if (rdx_19 == result_2)
                                        goto label_140eb5d79;

                                    result_5 = result_1;
                                }
                            }
                        }
                    }

                    if (i_13)
                        result = sub_1443f7284(i_13);

                    if (var_f8_1 > 0x1e)
                    {
                        int64_t* rcx_55 = var_1e8;

                        if (rcx_55)
                        {
                            result = j_j_free(rcx_55);
                            var_1e8 = nullptr;
                            int32_t var_1e0_2 = 0;
                        }
                    }

                    int32_t var_f8_2 = 0;
                }
            }
        }
    }

    int512_t zmm6_4;
    zmm6_4 = arg3;
    int512_t zmm7_6;
    zmm7_6 = arg4;
    int512_t zmm8_3;
    zmm8_3 = arg5;
    int512_t zmm9_3;
    zmm9_3 = arg6;
    int512_t zmm10_2;
    zmm10_2 = arg7;
    int512_t zmm11_2;
    zmm11_2 = arg8;
    int512_t zmm12_2;
    zmm12_2 = arg9;
    int512_t zmm13_1;
    zmm13_1 = var_c8;
    int512_t zmm14_1;
    zmm14_1 = var_d8;
    int512_t zmm15;
    zmm15 = arg12;
    return result;
}
````
