/* Anno 1800 0x141fb69f0 bezier_eval_position — INFERRED: +0x68 length, 24-byte entries, lookups 0x141fb7000/0x141fb70c0; 16 callers | Binary Ninja HLIL via MCP (all pages) (91 insns); see the doc that cites this file. */
---
tool: "bn_function_decompile"
function: "0x141fb69f0"
arch: "x86_64"
name: "sub_141fb69f0"
platform: "windows-x86_64"
language: "Pseudo C"
offset: 0
limit: 1000
count: 74
total: 74
nextOffset: null
truncated: false
needsUpdate: false
---

````bn-pseudoc
  int64_t* sub_141fb69f0(void* arg1, int64_t* arg2, int32_t arg3 @ zmm2)

{
    int32_t* rdi = *(arg1 + 0x38);
    int64_t rax;
    int64_t rdx;
    rdx = HIGHQ(0x2aaaaaaaaaaaaaab * (*(arg1 + 0x40) - rdi));
    rax = LOWQ(0x2aaaaaaaaaaaaaab * (*(arg1 + 0x40) - rdi));
    int32_t zmm5 = {0};
    int32_t temp0_1 = __minss_xmmss_memss(_mm_max_ss(0, arg3), 0x3f800000);
    int64_t rsi_1 = rdx >> 2;
    int32_t rsi_2 = rsi_1 + (rsi_1 >> 0x3f);

    if (rsi_2 == 1)
    {
        int32_t rax_3 = rdi[3];
        *arg2 = *(rdi + 4);
        arg2[1] = rax_3;
    }
    else if (rsi_2 <= 0)
    {
    label_141fb6b28:
        *arg2 = 0;
        arg2[1] = 0;
    }
    else
    {
        int32_t zmm1 = temp0_1 * *(arg1 + 0x68);
        int32_t* rax_4 = sub_141fb7000(arg1, zmm1);
        int32_t* rax_5 = sub_141fb70c0(arg1, zmm1);

        if (rax_4 && rax_5)
        {
            float zmm2 = *rax_4;
            float zmm0_2 = *rax_5;
            zmm2 - zmm0_2;

            if (FCMP_UO(zmm2, zmm0_2) || !(zmm2 == zmm0_2))
                zmm5 = (zmm1 - zmm2) / (zmm0_2 - zmm2);

            zmm2 = (rax_5[2] - rax_4[2]) * zmm5 + rax_4[2];
            float zmm4_1 = (rax_5[3] - rax_4[3]) * zmm5 + rax_4[3];
            *arg2 = (rax_5[1] - rax_4[1]) * zmm5 + rax_4[1];
            *(arg2 + 4) = zmm2;
            arg2[1] = zmm4_1;
        }
        else
        {
            int32_t rax_6;

            if (*rdi <= zmm1)
            {
                int64_t rcx_1 = rsi_2 * 3;

                if (zmm1 <= rdi[rcx_1 * 2 - 6])
                    goto label_141fb6b28;

                rax_6 = rdi[rcx_1 * 2 - 3];
                *arg2 = *(rdi + (rcx_1 << 3) - 0x14);
                arg2[1] = rax_6;
            }
            else
            {
                rax_6 = rdi[3];
                *arg2 = *(rdi + 4);
                arg2[1] = rax_6;
            }
        }
    }

    return arg2;
}
````
