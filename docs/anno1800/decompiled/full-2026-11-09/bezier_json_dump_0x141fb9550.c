/* Anno 1800 0x141fb9550 bezier_json_dump — OBSERVED: strings "data", "e", "{ \"type\": " | Binary Ninja HLIL via MCP (all pages) (156 insns); see the doc that cites this file. */
---
tool: "bn_function_decompile"
function: "0x141fb9550"
arch: "x86_64"
name: "sub_141fb9550"
platform: "windows-x86_64"
language: "Pseudo C"
offset: 0
limit: 1000
count: 102
total: 102
nextOffset: null
truncated: false
needsUpdate: false
---

````bn-pseudoc
  void*** sub_141fb9550(void*** arg1, int32_t arg2)

{
    void*** arg_8 = arg1;
    int32_t var_98 = 0;
    sub_141f8c5a0(arg1, arg2);
    *arg1 = &.?AVBAHI::`vftable'{for `.?AVRWA'};
    int64_t var_80 = 0;
    int64_t var_78 = 0;
    int64_t var_80_1 = 0;
    int64_t var_78_1 = 0xf;
    char var_90 = 0;
    int64_t var_80_2 = 5;
    __builtin_strncpy(&var_90, "table", 6);
    int32_t var_98_1 = 1;
    int128_t var_60 = {0};
    int128_t var_70 = var_90;
    uint128_t zmm6 = var_80_2;
    uint128_t var_60_1 = zmm6;
    int64_t var_80_3 = 0;
    int64_t var_78_2 = 0xf;
    var_90 = 0;
    int32_t var_98_2 = 0;
    int64_t var_80_4 = 0;
    int64_t var_78_3 = 0xf;
    var_90 = 0;
    char var_50 = 0;
    void var_48;
    sub_14004f950(&var_48, &*(data_14504cb40 + 3));
    sub_14004f460(&var_48, "{ "type": "", 0xb);
    int128_t* rbx = &var_70;
    int64_t rdi = _mm_bsrli_si128(zmm6, 8);

    if (rdi >= 0x10)
        rbx = var_70;

    if (rdi < 0x10 || rbx)
    {
        void* r8_1 = -ffffffffffffffff;

        do
            r8_1 += 1;
         while (*(rbx + r8_1));

        sub_14004f460(&var_48, rbx, r8_1);
        rbx = var_70;
    }

    sub_14004f460(&var_48, &data_14504d3bc, 1);

    if (rdi >= 0x10)
    {
        int128_t* rax_1 = rbx;

        if (rdi + 1 >= 0x1000)
        {
            rbx = *(rbx - 8);

            if (rax_1 - rbx - 8 > 0x1f)
            {
                _invalid_parameter_noinfo_noreturn();
                /* no return */
            }
        }

        j_j_free(rbx);
    }

    int128_t var_60_2 = data_14550e550;
    var_70 = 0;
    int128_t* arg_18 = &var_70;
    int128_t* rax_5 = sub_141fbace0(&var_50, &var_90, 0, sub_14004f950(&var_70, "data"));

    if (&arg1[0x11] != rax_5)
    {
        sub_14004f180(&arg1[0x11]);
        *(arg1 + 0x88) = *rax_5;
        *(arg1 + 0x98) = rax_5[1];
        rax_5[1] = 0;
        *(rax_5 + 0x18) = 0xf;
        *rax_5 = 0;
    }

    int128_t* rax_6 = sub_141fbae10(sub_14004f180(&var_90), &var_70, 0);

    if (&arg1[0x15] != rax_6)
    {
        sub_14004f180(&arg1[0x15]);
        *(arg1 + 0xa8) = *rax_6;
        *(arg1 + 0xb8) = rax_6[1];
        rax_6[1] = 0;
        *(rax_6 + 0x18) = 0xf;
        *rax_6 = 0;
    }

    sub_14004f180(&var_70);
    arg_18 = &var_48;
    sub_14004f180(&var_48);
    return arg1;
}
````
