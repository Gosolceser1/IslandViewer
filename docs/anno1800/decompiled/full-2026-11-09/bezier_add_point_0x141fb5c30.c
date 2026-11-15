/* Anno 1800 0x141fb5c30 bezier_add_point — CONFIRMED: 0x141fb5ce4 add qword [rcx+0x10],0x3c; then bounds 0x141fb5d50 and tessellate 0x141fb6420 | Binary Ninja HLIL via MCP (all pages) (65 insns); see the doc that cites this file. */
---
tool: "bn_function_decompile"
function: "0x141fb5c30"
arch: "x86_64"
name: "sub_141fb5c30"
platform: "windows-x86_64"
language: "Pseudo C"
offset: 0
limit: 1000
count: 36
total: 36
nextOffset: null
truncated: false
needsUpdate: false
---

````bn-pseudoc
  uint64_t sub_141fb5c30(void* arg1, int64_t* arg2, int64_t* arg3, int64_t* arg4, int64_t* arg5, int32_t arg6, int64_t* arg7, char arg8)

{
    int32_t* rdx = *(arg1 + 0x10);
    int32_t var_40 = arg2[1];
    int32_t var_34 = arg3[1];
    int32_t rax_2 = arg4[1];
    uint64_t var_48 = *arg2;
    uint64_t var_3c = *arg3;
    uint64_t var_30 = *arg4;
    uint64_t var_24 = *arg5;
    uint32_t var_1c = arg6;
    int32_t rax_5 = arg7[1];
    uint64_t var_18 = *arg7;

    if (rdx == *(arg1 + 0x18))
        sub_141fb87d0(arg1 + 8, rdx, &var_48);
    else
    {
        *rdx = var_48;
        *(rdx + 0x10) = *(&var_3c + 4);
        *(rdx + 0x20) = rax_2;
        *(rdx + 0x30) = var_18;
        rdx[0xe] = rax_5;
        *(arg1 + 0x10) += 0x3c;
    }

    sub_141fb5d50(arg1);

    if (arg8)
        sub_141fb6420(arg1, 0);

    return (*(arg1 + 0x10) - *(arg1 + 8)) / 0x3c - 1;
}
````
