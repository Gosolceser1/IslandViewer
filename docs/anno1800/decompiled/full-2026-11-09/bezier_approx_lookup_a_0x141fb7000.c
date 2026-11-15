/* Anno 1800 0x141fb7000 bezier_approx_lookup_a — INFERRED: 24-byte entries, calls 0x141fb7180 | Binary Ninja HLIL via MCP (all pages) (57 insns); see the doc that cites this file. */
---
tool: "bn_function_decompile"
function: "0x141fb7000"
arch: "x86_64"
name: "sub_141fb7000"
platform: "windows-x86_64"
language: "Pseudo C"
offset: 0
limit: 1000
count: 42
total: 42
nextOffset: null
truncated: false
needsUpdate: false
---

````bn-pseudoc
  int64_t sub_141fb7000(void* arg1, float arg2)

{
    int64_t result = *(arg1 + 0x38);
    int64_t rax;
    int64_t rdx_2;
    rdx_2 = HIGHQ(0x2aaaaaaaaaaaaaab * (*(arg1 + 0x40) - result));
    rax = LOWQ(0x2aaaaaaaaaaaaaab * (*(arg1 + 0x40) - result));
    int64_t rdx_3 = rdx_2 >> 2;
    int32_t rdx_4 = rdx_3 + (rdx_3 >> 0x3f);

    if (rdx_4 < 2)
        return 0;

    int32_t r9 = rdx_4 - 1;

    if (r9 == 1)
        return result;

    int32_t temp0;
    int32_t temp1;
    temp0 = HIGHD(r9);
    temp1 = LOWD(r9);
    int32_t rax_7 = (temp1 - temp0) >> 1;
    int64_t rdx_6 = rax_7 * 3;

    if (arg2 <= *(result + (rdx_6 << 3)))
        r9 = rax_7;

    if (arg2 <= *(result + (rdx_6 << 3)))
        rax_7 = 0;

    int32_t arg_8[0x4];
    void arg_18;

    if (!sub_141fb7180(arg1, arg2, rax_7, r9, &arg_8, &arg_18))
        return 0;

    return result + arg_8[0] * 0x18;
}
````
