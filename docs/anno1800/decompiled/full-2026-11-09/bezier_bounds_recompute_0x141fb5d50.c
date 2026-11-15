/* Anno 1800 0x141fb5d50 bezier_bounds_recompute — CONFIRMED: FLT_MAX / -FLT_MAX init, minss/maxss over the 0x3C-stride points | Binary Ninja HLIL via MCP (all pages) (67 insns); see the doc that cites this file. */
---
tool: "bn_function_decompile"
function: "0x141fb5d50"
arch: "x86_64"
name: "sub_141fb5d50"
platform: "windows-x86_64"
language: "Pseudo C"
offset: 0
limit: 1000
count: 50
total: 50
nextOffset: null
truncated: false
needsUpdate: false
---

````bn-pseudoc
  uint32_t sub_141fb5d50(void* arg1)

{
    uint128_t zmm1 = 0x7f7fffff;
    int32_t var_10 = 0x7f7fffff;
    uint128_t zmm0 = _mm_unpacklo_ps(zmm1, zmm1);
    int32_t i = 0;
    zmm1 = 0xff7fffff;
    *(arg1 + 0x50) = zmm0;
    *(arg1 + 0x58) = 0x7f7fffff;
    *(arg1 + 0x5c) = _mm_unpacklo_ps(zmm1, zmm1);
    int32_t var_10_1 = 0xff7fffff;
    *(arg1 + 0x64) = 0xff7fffff;
    float (* r11)[0x4] = *(arg1 + 8);
    void* rcx_1 = *(arg1 + 0x10) - r11;
    int64_t rax;
    void* rdx;
    rdx = HIGHQ(-0x7777777777777777 * rcx_1);
    rax = LOWQ(-0x7777777777777777 * rcx_1);
    uint32_t result = (rdx + rcx_1) >> 5 >> 0x3f;

    if (rcx_1 / 0x3c > 0)
    {
        float (* r9_1)[0x4] = r11;
        void* rcx_3;

        do
        {
            i += 1;
            zmm0 = __minss_xmmss_memss(*(arg1 + 0x50), *r9_1);
            r9_1 = &(*r9_1)[0xf];
            *(arg1 + 0x50) = zmm0;
            *(arg1 + 0x54) = __minss_xmmss_memss(*(arg1 + 0x54), (*r9_1)[-0xe]);
            *(arg1 + 0x58) = __minss_xmmss_memss(*(arg1 + 0x58), (*r9_1)[-0xd]);
            *(arg1 + 0x5c) = __maxss_xmmss_memss((*r9_1)[-0xf], *(arg1 + 0x5c));
            *(arg1 + 0x60) = __maxss_xmmss_memss((*r9_1)[-0xe], *(arg1 + 0x60));
            *(arg1 + 0x64) = __maxss_xmmss_memss((*r9_1)[-0xd], *(arg1 + 0x64));
            rcx_3 = *(arg1 + 0x10) - r11;
            int64_t rax_2;
            void* rdx_4;
            rdx_4 = HIGHQ(-0x7777777777777777 * rcx_3);
            rax_2 = LOWQ(-0x7777777777777777 * rcx_3);
            result = (rdx_4 + rcx_3) >> 5 >> 0x3f;
        } while (i < rcx_3 / 0x3c);
    }

    return result;
}
````
