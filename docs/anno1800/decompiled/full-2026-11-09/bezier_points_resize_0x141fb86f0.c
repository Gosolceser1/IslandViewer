/* Anno 1800 0x141fb86f0 bezier_points_resize — INFERRED: resizes the point vector to the child count on read | Binary Ninja HLIL via MCP (all pages) (62 insns); see the doc that cites this file. */
---
tool: "bn_function_decompile"
function: "0x141fb86f0"
arch: "x86_64"
name: "sub_141fb86f0"
platform: "windows-x86_64"
language: "Pseudo C"
offset: 0
limit: 1000
count: 46
total: 46
nextOffset: null
truncated: false
needsUpdate: false
---

````bn-pseudoc
  uint64_t sub_141fb86f0(int64_t* arg1, int64_t arg2)

{
    uint128_t* rsi = arg1[1];
    int64_t r11 = *arg1;
    void* r8_1 = rsi - r11;
    int64_t rax;
    int64_t rdx;
    rdx = HIGHQ(-0x7777777777777777 * r8_1);
    rax = LOWQ(-0x7777777777777777 * r8_1);
    uint64_t rax_2 = (r8_1 + rdx) >> 5 >> 0x3f;
    int64_t r10_2 = r8_1 / 0x3c;

    if (arg2 < r10_2)
    {
        int64_t rax_4 = arg2 * 0x3c + r11;
        arg1[1] = rax_4;
        return rax_4;
    }

    if (arg2 > r10_2)
    {
        int64_t rcx_1 = arg1[2] - r11;
        int64_t rax_5;
        int64_t rdx_1;
        rdx_1 = HIGHQ(-0x7777777777777777 * rcx_1);
        rax_5 = LOWQ(-0x7777777777777777 * rcx_1);
        rax_2 = (rdx_1 + rcx_1) >> 5 >> 0x3f;

        if (arg2 > rcx_1 / 0x3c)
            return sub_141fb9330(arg1, arg2);

        if (arg2 != r10_2)
        {
            void* rbx_1 = (arg2 - r10_2) * 0x3c;
            rax_2 = sub_1443d8b60(rsi, 0, rbx_1);
            rsi += rbx_1;
        }

        arg1[1] = rsi;
    }

    return rax_2;
}
````
