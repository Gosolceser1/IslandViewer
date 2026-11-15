/* Anno 1800 0x141fb4e10 bezier_fn_141fb4e10 — UNVERIFIED: touches +0x20/+0x2c/+0x38/+0x40; NOT Reset (no default stores) | Binary Ninja HLIL via MCP (all pages) (137 insns); see the doc that cites this file. */
---
tool: "bn_function_decompile"
function: "0x141fb4e10"
arch: "x86_64"
name: "sub_141fb4e10"
platform: "windows-x86_64"
language: "Pseudo C"
offset: 0
limit: 1000
count: 72
total: 72
nextOffset: null
truncated: false
needsUpdate: false
---

````bn-pseudoc
  uint64_t sub_141fb4e10(int32_t* arg1, void* arg2)

{
    float zmm6;
    float var_18 = zmm6;
    int32_t r10 = 0;
    int32_t r8 = 0;
    int64_t i = 0;
    float* rdx = arg2 + 4;
    int32_t rcx_3;

    do
    {
        float zmm6_1 = *rdx;
        int32_t rax_1 = 0;
        float zmm3_1 = rdx[-1];
        float zmm4_1 = rdx[1];
        float zmm5_1 = rdx[2];
        rax_1 = *arg1 * zmm3_1 + zmm6_1 * arg1[1] + arg1[2] * zmm4_1 + zmm5_1 > 0f;
        int32_t rcx = rax_1 + 1;

        if (zmm6_1 * arg1[4] + zmm3_1 * arg1[3] + zmm4_1 * arg1[5] + zmm5_1 <= 0f)
            rcx = rax_1;

        int32_t rax_2 = rcx + 1;

        if (zmm6_1 * arg1[7] + zmm3_1 * arg1[6] + zmm4_1 * arg1[8] + zmm5_1 <= 0f)
            rax_2 = rcx;

        int32_t rcx_1 = rax_2 + 1;

        if (zmm6_1 * arg1[0xa] + zmm3_1 * arg1[9] + zmm4_1 * arg1[0xb] + zmm5_1 <= 0f)
            rcx_1 = rax_2;

        int32_t rax_3 = rcx_1 + 1;

        if (zmm6_1 * arg1[0xd] + zmm3_1 * arg1[0xc] + zmm4_1 * arg1[0xe] + zmm5_1 <= 0f)
            rax_3 = rcx_1;

        int32_t rcx_2 = rax_3 + 1;

        if (zmm6_1 * arg1[0x10] + zmm3_1 * arg1[0xf] + zmm4_1 * arg1[0x11] + zmm5_1 <= 0f)
            rcx_2 = rax_3;

        int32_t rax_4 = rcx_2 + 1;

        if (zmm6_1 * arg1[0x13] + zmm3_1 * arg1[0x12] + zmm4_1 * arg1[0x14] + zmm5_1 <= 0f)
            rax_4 = rcx_2;

        int32_t rbx_1 = rax_4 + 1;

        if (zmm6_1 * arg1[0x16] + zmm3_1 * arg1[0x15] + zmm4_1 * arg1[0x17] + zmm5_1 <= 0f)
            rbx_1 = rax_4;

        if (!rbx_1)
            return 0;

        rcx_3 = r8 + 1;

        if (rbx_1 != 8)
            rcx_3 = r8;

        i += 1;
        rdx = &rdx[4];
        r8 = rcx_3;
    } while (i < 6);

    r10 = rcx_3 != 6;
    return r10 + 1;
}
````
