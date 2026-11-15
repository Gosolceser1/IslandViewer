/* Anno 1800 0x141fb5b10 bezier_reset — CONFIRMED: resize(0) 0x141fb86f0, empties +0x38/+0x40; +0x20=0x3e2aaaab, +0x24=0x3dcccccd, +0x28=0x3a83126f, +0x2c=0, +0x30=0xffff00ff, +0x68=0, +0x50..+0x58=0, +0x5c/+0x60=[0x14550d868]=1.0, +0x64=0x3f800000; 23 callers | Binary Ninja HLIL via MCP (all pages) (40 insns); see the doc that cites this file. */
---
tool: "bn_function_decompile"
function: "0x141fb5b10"
arch: "x86_64"
name: "sub_141fb5b10"
platform: "windows-x86_64"
language: "Pseudo C"
offset: 0
limit: 1000
count: 32
total: 32
nextOffset: null
truncated: false
needsUpdate: false
---

````bn-pseudoc
  int64_t sub_141fb5b10(void* arg1)

{
    sub_141fb86f0(arg1 + 8, 0);
    int64_t rcx_1 = *(arg1 + 0x38);
    int64_t rax;
    int64_t rdx_2;
    rdx_2 = HIGHQ(0x2aaaaaaaaaaaaaab * (*(arg1 + 0x40) - rcx_1));
    rax = LOWQ(0x2aaaaaaaaaaaaaab * (*(arg1 + 0x40) - rcx_1));
    int64_t rdx_3 = rdx_2 >> 2;

    if (rdx_3 != -((rdx_3 >> 0x3f)))
        *(arg1 + 0x40) = rcx_1;

    int32_t var_10 = 0;
    uint128_t zmm1_1 = 0x3f800000;
    *(arg1 + 0x50) = _mm_unpacklo_ps({0}, 0);
    float zmm0_1[0x4] = _mm_unpacklo_ps(zmm1_1, zmm1_1);
    *(arg1 + 0x58) = 0;
    int32_t var_10_1 = 0x3f800000;
    *(arg1 + 0x5c) = zmm0_1;
    *(arg1 + 0x64) = 0x3f800000;
    *(arg1 + 0x20) = 0x3e2aaaab;
    *(arg1 + 0x24) = 0x3dcccccd;
    *(arg1 + 0x28) = 0x3a83126f;
    *(arg1 + 0x68) = 0;
    *(arg1 + 0x2c) = 0;
    *(arg1 + 0x30) = 0xffff00ff;
    return 0x3f800000;
}
````
