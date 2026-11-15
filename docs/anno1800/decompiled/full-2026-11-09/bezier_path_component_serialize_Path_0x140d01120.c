/* Anno 1800 0x140d01120 bezier_path_component_serialize_Path — CONFIRMED: vtable 0x145123cb0 slot 19; 0x140d011a8 cmp byte [rdx+0x40],0: ==0 WriteBegin("Path")+0x141fb7bc0+WriteEnd, else select-chunk 0x14009c350+0x141fb7bc0; then bounds 0x141fb5d50 + tessellate 0x141fb6420 | Binary Ninja HLIL via MCP (all pages) (530 insns); see the doc that cites this file. */
---
tool: "bn_function_decompile"
function: "0x140d01120"
arch: "x86_64"
name: "sub_140d01120"
platform: "windows-x86_64"
language: "Pseudo C"
offset: 0
limit: 1000
count: 514
total: 514
nextOffset: null
truncated: false
needsUpdate: false
---

````bn-pseudoc
  uint64_t sub_140d01120(void* arg1, void* arg2, void* arg3, uint64_t arg4[0x2] @ zmm2, int128_t arg5 @ zmm6, int128_t arg6 @ zmm7, int128_t arg7 @ zmm8, int128_t arg8 @ zmm9, int128_t arg9 @ zmm10, int128_t arg10 @ zmm11, int128_t arg11 @ zmm12, int128_t arg12 @ zmm13, int128_t arg13 @ zmm14, int128_t arg14 @ zmm15)

{
    void* arg_10 = arg2;
    void* arg_8 = arg1;
    int128_t var_58 = arg5;
    void* r12 = arg3;
    void* r15 = arg2;
    void* rsi = arg1;
    int32_t var_188 = 0;
    void* r14 = rsi + 0x10;
    void* var_130 = r14;
    int32_t i = 1;
    uint64_t var_170;
    char arg_20;
    uint64_t result;

    if (!*(arg2 + 0x40))
    {
        rdsdk_FileDB_WriteBegin(r15, "Path");
        (&bezier_curve_props_parse)(r14, r15);
        result = rdsdk_FileDB_WriteEnd(r15);
    }
    else
    {
        uint64_t rsi_1 = *(arg2 + 0x48);
        var_170 = rsi_1;
        int64_t var_150_1 = 0;
        int64_t var_148_1 = 0;
        int64_t var_150_2 = 0;
        int64_t var_148_2 = 0xf;
        char var_160_1 = 0;
        int64_t var_150_3 = 4;
        result = 0x68746150;
        __builtin_strncpy(&var_160_1, "Path", 5);
        int32_t var_188_1 = 1;
        int64_t var_118_1 = 0;
        int64_t var_110_1 = 0;
        uint128_t var_128 = var_160_1;
        int128_t zmm1_1 = var_150_3;
        var_118_1 = zmm1_1;
        int64_t var_150_4 = 0;
        int64_t var_148_3 = 0xf;
        char var_160_2 = 0;
        int32_t var_188_2 = 0;
        int64_t var_150_5 = 0;
        int64_t var_148_4 = 0xf;
        char var_160_3 = 0;
        char* r13 = var_128;
        int64_t rdi_1 = zmm1_1;
        int64_t var_118_2 = rdi_1;
        uint32_t rbx_1;

        if (rdi_1)
        {
            int64_t r14_1 = *(rsi_1 + 0x88);
            int64_t var_180_1 = r14_1;
            int64_t var_108;
            char var_100;
            int64_t var_f8;
            char var_f0;
            int64_t* rax;
            int32_t rbx_2;

            if (!r14_1)
            {
                var_108 = 0;
                var_100 = 0;
                rax = &var_108;
                rbx_2 = 8;
                int32_t var_188_4 = 8;
                r14_1 = 0;
                var_180_1 = 0;
            }
            else
            {
                var_f8 = r14_1;
                var_f0 = 1;
                sub_1443b9328(r14_1);
                rax = &var_f8;
                rbx_2 = 4;
                int32_t var_188_3 = 4;
            }

            var_160_3 = r14_1;
            char rcx_1 = rax[1];
            arg_20 = rcx_1;
            char var_158_1 = rcx_1;
            *rax = 0;
            rax[1] = 0;

            if (rbx_2 & 8)
            {
                rbx_2 &= 0xfffffff7;
                int32_t var_188_5 = rbx_2;

                if (var_100)
                    sub_1443b934c(var_108);
            }

            if (rbx_2 & 4)
            {
                int32_t var_188_6 = rbx_2 & 0xfffffffb;

                if (var_f0)
                    sub_1443b934c(var_f8);
            }

            char* r8 = &var_128;

            if (var_110_1 >= 0x10)
                r8 = r13;

            int64_t rcx_4 = -0x340d631b7bdddcdb;
            arg2 = nullptr;

            if (rdi_1)
            {
                do
                {
                    rcx_4 = (rcx_4 ^ *(arg2 + r8)) * 0x100000001b3;
                    arg2 += 1;
                } while (arg2 < rdi_1);
            }

            result = (*(rsi_1 + 0x38) & rcx_4) * 2;
            int64_t rcx_6 = *(rsi_1 + 0x20);
            void* rsi_2 = *(rcx_6 + (result << 3) + 8);
            int64_t rbx_5 = *(var_170 + 0x10);

            if (rsi_2 == rbx_5)
            {
            label_140d013bf:
                rbx_1 = -1;
            }
            else
            {
                var_170 = *(rcx_6 + (result << 3));

                while (true)
                {
                    void** rdx = rsi_2 + 0x10;
                    int64_t r14_2 = rdx[2];

                    if (rdx[3] >= 0x10)
                        rdx = *rdx;

                    char* rcx_8 = &var_128;

                    if (var_110_1 >= 0x10)
                        rcx_8 = r13;

                    int64_t r8_1 = rdi_1;

                    if (r14_2 < rdi_1)
                        r8_1 = r14_2;

                    result = memcmp(rcx_8, rdx, r8_1);

                    if (!result && rdi_1 >= r14_2 && rdi_1 <= r14_2)
                        break;

                    if (rsi_2 == var_170)
                    {
                        r14_1 = var_180_1;
                        goto label_140d013bf_1;
                    }

                    rsi_2 = *(rsi_2 + 8);
                }

                r14_1 = var_180_1;

                if (!rsi_2 || rsi_2 == rbx_5)
                {
                label_140d013bf_1:
                    rbx_1 = -1;
                }
                else
                    rbx_1 = *(rsi_2 + 0x30);
            }

            if (arg_20)
                result = sub_1443b934c(r14_1);

            r14 = var_130;
        }
        else
            rbx_1 = *rsi_1;

        if (var_110_1 >= 0x10)
        {
            char* rax_4 = r13;

            if (var_110_1 + 1 >= 0x1000)
            {
                r13 = *(r13 - 8);

                if (rax_4 - r13 - 8 > 0x1f)
                {
                    _invalid_parameter_noinfo_noreturn();
                    /* no return */
                }
            }

            result = j_j_free(r13);
        }

        int64_t var_118_3 = 0;
        int64_t var_110_2 = 0xf;
        var_128 = 0;

        if (rbx_1 != 0xffffffff)
            result = sub_14009c350(r15, rbx_1);

        if (rbx_1 == 0xffffffff || !result)
        {
            r12 = arg3;
            i = 1;
            rsi = arg_8;
        }
        else
        {
            arg2 = (&bezier_curve_props_parse)(r14, r15);
            *(r15 + 0x78) -= 1;
            result = *(r15 + 0x90);
            rsi = arg_8;
            i = 1;
            r12 = arg3;

            if (*(r15 + 0x88) != result)
                *(r15 + 0x90) -= 0x10;
        }
    }

    if (*(r15 + 0x40))
    {
        result = *(r12 + 0x18);

        if (result)
        {
            uint128_t zmm6 = *(result + 0x20);
            zmm6 = zmm6 * 0.5f;
            int64_t rdx_6;
            int128_t zmm0_2;
            uint64_t zmm2[0x2];
            uint64_t zmm6_1[0x2];
            rdx_6 = sub_14499aa00(zmm6, arg2, arg4);
            int64_t rdx_7;
            int128_t zmm0_4;
            uint64_t zmm2_1[0x2];
            zmm0_4 = sub_144999cf0(zmm6_1, rdx_6, zmm2);
            int512_t zmm6_3;
            zmm6_3 = zmm0_4;
            int64_t rdx_8;
            uint64_t zmm0_6;
            uint64_t zmm2_2[0x2];
            rdx_8 = sub_14499aa00({0}, rdx_7, zmm2_1);
            float zmm0_8;
            zmm0_8 = sub_144999cf0({0}, rdx_8, zmm2_2);
            uint64_t zmm2_4 = zmm0_6;
            zmm2_4 = zmm2_4 * arg5;
            uint64_t zmm1_3 = zmm2_4;
            zmm1_3 = zmm1_3 * zmm0_8;
            arg_8 = zmm0_8 * zmm0_2 * zmm0_6 - zmm1_3;
            uint128_t zmm10 = 0x80000000;
            int128_t zmm13 = zmm0_2 ^ zmm10;
            zmm13 = zmm13 * zmm0_8;
            zmm13 = zmm13 * zmm0_8;
            zmm2_4 = zmm2_4 * zmm0_6;
            zmm13 = zmm13 - zmm2_4;
            zmm1_3 = zmm0_6;
            zmm1_3 = zmm1_3 * zmm0_2;
            int128_t zmm14 = arg5 ^ zmm10;
            zmm14 = zmm14 * zmm0_8;
            zmm14 = zmm14 * zmm0_6;
            uint64_t zmm0_9 = zmm1_3;
            zmm0_9 = zmm0_9 * zmm0_8;
            zmm14 = zmm14 - zmm0_9;
            zmm1_3 = zmm1_3 * zmm0_6;
            int64_t* rbx_6 = *(rsi + 0x18);
            void* rcx_17 = *(rsi + 0x20) - rbx_6;
            int64_t rax_7;
            void* rdx_9;
            rdx_9 = HIGHQ(-0x7777777777777777 * rcx_17);
            rax_7 = LOWQ(-0x7777777777777777 * rcx_17);
            result = (rdx_9 + rcx_17) >> 5 >> 0x3f;

            if (rcx_17 / 0x3c > 0)
            {
                uint64_t var_180_2 = *rbx_6;
                int32_t rax_9 = rbx_6[1];
                int64_t* rdi_2 = *(rsi + 8);
                void* rax_11;

                if (rdi_2[3])
                    rax_11 = (*(*rdi_2 + 0x18))(rdi_2, 0x152, 0);

                int32_t rax_12;

                if (!rdi_2[3] || !rax_11)
                {
                    zmm0_9 = rdi_2[8];
                    rax_12 = rdi_2[9];
                }
                else
                {
                    sub_14106c3d0(rax_11, &var_170);
                    zmm0_9 = var_170;
                    int32_t var_168;
                    rax_12 = var_168;
                }

                *rbx_6 = zmm0_9;
                rbx_6[1] = rax_12;
                int64_t rdx_15;
                uint64_t zmm2_5[0x2];
                uint64_t zmm9_1[0x2];
                int128_t zmm10_1;
                uint128_t zmm13_1;
                uint128_t zmm14_1;
                uint128_t zmm15_1;
                rdx_15 = sub_140d01a10(rsi, rbx_6);
                int64_t rdx_16;
                uint128_t zmm0_13;
                uint64_t zmm2_6[0x2];
                uint64_t zmm6_6[0x2];
                rdx_16 = sub_14499aa00(*(*(r12 + 0x18) + 0x20), rdx_15, zmm2_5);
                uint128_t zmm7_2 = zmm0_13;
                uint128_t zmm0_15 = sub_144999cf0(zmm6_6, rdx_16, zmm2_6);
                uint128_t zmm4_1 = zmm0_15;
                zmm4_1 = zmm4_1 * *(rbx_6 + 0x24);
                zmm4_1 = zmm4_1 - zmm7_2 * rbx_6[5];
                uint128_t zmm0_16;
                zmm0_16 = zmm0_15 * rbx_6[5];
                zmm7_2 = zmm7_2 * *(rbx_6 + 0x24);
                zmm0_16 = zmm0_16 + zmm7_2;
                *(rbx_6 + 0x24) = zmm4_1;
                rbx_6[5] = zmm0_16;
                int32_t* rdi_3 = *(rsi + 0x18);
                void* rcx_22 = *(rsi + 0x20) - rdi_3;
                int64_t rax_14;
                void* rdx_17;
                rdx_17 = HIGHQ(-0x7777777777777777 * rcx_22);
                rax_14 = LOWQ(-0x7777777777777777 * rcx_22);
                result = (rdx_17 + rcx_22) >> 5 >> 0x3f;
                int64_t rdx_20 = rcx_22 / 0x3c;

                if (rdx_20 > 1)
                {
                    uint64_t zmm2_8[0x2] = zmm9_1 ^ zmm10_1;
                    arg_20 = zmm2_8;
                    uint128_t zmm3_3 = zmm13_1 ^ zmm10_1;
                    int32_t var_140_1 = zmm3_3;
                    zmm4_1 = zmm14_1 ^ zmm10_1;
                    uint32_t var_13c_1 = zmm4_1;
                    zmm0_16 = zmm2_8;
                    zmm0_16 = zmm0_16 * zmm2_8[0];
                    float zmm12_1 = zmm3_3 * zmm3_3 + zmm0_16 + zmm4_1 * zmm4_1;
                    zmm0_16 = zmm15_1;
                    zmm0_16 = zmm0_16 * zmm15_1;
                    zmm12_1 = zmm12_1 + zmm0_16;
                    int64_t r12_2 = 0x3c;
                    zmm0_16 = rax_9;
                    uint32_t var_138_1 = zmm0_16;
                    float zmm1_5 = *(&var_180_2 + 4);
                    var_170 = zmm1_5;
                    uint128_t zmm5_1 = var_180_2;
                    var_180_2 = zmm5_1;

                    do
                    {
                        uint128_t zmm8_1 = *(rdi_3 + r12_2);
                        zmm8_1 = zmm8_1 - zmm5_1;
                        zmm7_2 = *(rdi_3 + r12_2 + 4);
                        zmm7_2 = zmm7_2 - zmm1_5;
                        zmm5_1 = *(rdi_3 + r12_2 + 8);
                        zmm5_1 = zmm5_1 - zmm0_16;
                        zmm2_8[0] = zmm2_8[0] / zmm12_1;
                        zmm3_3 = zmm3_3 / zmm12_1;
                        zmm4_1 = zmm4_1 / zmm12_1;
                        float zmm10_2 = zmm15_1 / zmm12_1;
                        zmm0_16 = zmm2_8;
                        uint128_t zmm6_7 = {0};
                        zmm0_16 = zmm0_16 * zmm6_7;
                        float zmm11 = zmm8_1 * zmm10_2 + zmm0_16;
                        zmm0_16 = zmm4_1;
                        zmm0_16 = zmm0_16 * zmm7_2;
                        zmm11 = zmm11 + zmm0_16 - zmm5_1 * zmm3_3;
                        zmm0_16 = zmm4_1;
                        zmm0_16 = zmm0_16 * zmm8_1;
                        float zmm9_2 = zmm3_3 * zmm6_7 - zmm0_16 + zmm7_2 * zmm10_2;
                        zmm0_16 = zmm5_1;
                        zmm0_16 = zmm0_16 * zmm2_8[0];
                        zmm9_2 = zmm9_2 + zmm0_16;
                        zmm6_7 = zmm8_1;
                        zmm6_7 = zmm6_7 * zmm3_3;
                        zmm0_16 = zmm4_1;
                        zmm0_16 = zmm0_16 * 0f;
                        zmm6_7 = zmm6_7 + zmm0_16;
                        zmm0_16 = zmm7_2;
                        zmm0_16 = zmm0_16 * zmm2_8[0];
                        zmm6_7 = zmm6_7 - zmm0_16;
                        zmm6_7 = zmm6_7 + zmm5_1 * zmm10_2;
                        zmm8_1 = zmm8_1 * zmm2_8[0];
                        zmm7_2 = zmm7_2 * zmm3_3;
                        zmm4_1 = zmm4_1 * zmm5_1;
                        zmm10_2 = zmm10_2 * 0f - zmm8_1 - zmm7_2 - zmm4_1;
                        zmm4_1 = *(rbx_6 + 4);
                        zmm7_2 = arg_8;
                        zmm5_1 = zmm7_2;
                        zmm5_1 = zmm5_1 * zmm9_2;
                        zmm0_16 = zmm15_1;
                        zmm0_16 = zmm0_16 * zmm6_7;
                        zmm5_1 = zmm5_1 + zmm0_16;
                        zmm5_1 = zmm5_1 - zmm13_1 * zmm11;
                        zmm0_16 = zmm14_1;
                        zmm0_16 = zmm0_16 * zmm10_2;
                        zmm5_1 = zmm5_1 + zmm0_16;
                        zmm5_1 = zmm5_1 + rbx_6[1];
                        zmm2_8 = zmm7_2;
                        zmm2_8[0] = zmm2_8[0] * zmm10_2;
                        zmm0_16 = zmm15_1;
                        zmm0_16 = zmm0_16 * zmm11;
                        zmm2_8[0] = zmm2_8[0] + zmm0_16;
                        zmm2_8[0] = zmm2_8[0] + zmm13_1 * zmm6_7;
                        zmm0_16 = zmm14_1;
                        zmm0_16 = zmm0_16 * zmm9_2;
                        zmm2_8[0] = zmm2_8[0] - zmm0_16;
                        zmm2_8[0] = zmm2_8[0] + *rbx_6;
                        *(rdi_3 + r12_2) = zmm2_8;
                        zmm3_3 = zmm15_1;
                        zmm3_3 = zmm3_3 * zmm9_2;
                        zmm0_16 = zmm7_2;
                        zmm0_16 = zmm0_16 * zmm6_7;
                        zmm3_3 = zmm3_3 - zmm0_16;
                        zmm3_3 = zmm3_3 + zmm13_1 * zmm10_2;
                        zmm0_16 = zmm14_1;
                        zmm0_16 = zmm0_16 * zmm11;
                        zmm3_3 = zmm3_3 + zmm0_16;
                        zmm3_3 = zmm3_3 + zmm4_1;
                        *(rdi_3 + r12_2 + 4) = zmm3_3;
                        *(rdi_3 + r12_2 + 8) = zmm5_1;
                        zmm0_16 = *(*(arg3 + 0x18) + 0x20);
                        int64_t rdx_21;
                        uint128_t zmm0_17;
                        uint64_t zmm2_9[0x2];
                        uint128_t zmm6_8;
                        rdx_21 = sub_14499aa00(zmm0_16, rdx_20, zmm2_8);
                        zmm7_2 = zmm0_17;
                        uint128_t zmm0_19 = sub_144999cf0(zmm6_8, rdx_21, zmm2_9);
                        zmm4_1 = zmm0_19;
                        zmm4_1 = zmm4_1 * *(rdi_3 + r12_2 + 0x24);
                        zmm4_1 = zmm4_1 - zmm7_2 * *(rdi_3 + r12_2 + 0x28);
                        zmm0_16 = zmm0_19 * *(rdi_3 + r12_2 + 0x28);
                        zmm7_2 = zmm7_2 * *(rdi_3 + r12_2 + 0x24);
                        zmm0_16 = zmm0_16 + zmm7_2;
                        *(rdi_3 + r12_2 + 0x24) = zmm4_1;
                        *(rdi_3 + r12_2 + 0x28) = zmm0_16;
                        i += 1;
                        r12_2 += 0x3c;
                        rdi_3 = *(rsi + 0x18);
                        void* rcx_24 = *(rsi + 0x20) - rdi_3;
                        int64_t rax_17;
                        void* rdx_22;
                        rdx_22 = HIGHQ(-0x7777777777777777 * rcx_24);
                        rax_17 = LOWQ(-0x7777777777777777 * rcx_24);
                        result = (rdx_22 + rcx_24) >> 5 >> 0x3f;
                        rdx_20 = rcx_24 / 0x3c;
                        zmm2_8 = arg_20;
                        zmm3_3 = var_140_1;
                        zmm4_1 = var_13c_1;
                        zmm0_16 = var_138_1;
                        zmm1_5 = var_170;
                        zmm5_1 = var_180_2;
                    } while (i < rdx_20);

                    r15 = arg_10;
                    r14 = var_130;
                }
            }
        }

        if (*(r15 + 0x40))
        {
            sub_141fb5d50(r14);
            result = sub_141fb6420(r14, 0);
        }
    }

    int512_t zmm6_9;
    zmm6_9 = var_58;
    int512_t zmm7_4;
    zmm7_4 = arg6;
    int512_t zmm8_3;
    zmm8_3 = arg7;
    int512_t zmm9_4;
    zmm9_4 = arg8;
    int512_t zmm10_4;
    zmm10_4 = arg9;
    int512_t zmm11_1;
    zmm11_1 = arg10;
    int512_t zmm12_2;
    zmm12_2 = arg11;
    int512_t zmm13_2;
    zmm13_2 = arg12;
    int512_t zmm14_2;
    zmm14_2 = arg13;
    int512_t zmm15_2;
    zmm15_2 = arg14;
    return result;
}
````
