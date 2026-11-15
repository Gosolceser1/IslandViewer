/* Anno 1800 0x141fb7180 bezier_approx_binary_search — INFERRED: search over +0x38 | Binary Ninja HLIL via MCP (all pages) (25 insns); see the doc that cites this file. */
---
tool: "bn_function_decompile"
function: "0x141fb7180"
arch: "x86_64"
name: "sub_141fb7180"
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
  int32_t* sub_141fb7180(void* arg1, float arg2, int32_t arg3, int32_t arg4, int32_t* arg5, int32_t* arg6)

{
    if (arg4 != arg3 + 1)
    {
        int32_t rcx_1;

        do
        {
            int32_t temp0_1;
            int32_t temp1_1;
            temp0_1 = HIGHD(arg3 + arg4);
            temp1_1 = LOWD(arg3 + arg4);
            int32_t rax_3 = (temp1_1 - temp0_1) >> 1;
            rcx_1 = rax_3;
            float temp2_1 = *(*(arg1 + 0x38) + rax_3 * 0x18);
            arg2 - temp2_1;

            if (arg2 <= temp2_1)
                rcx_1 = arg3;

            if (arg2 <= temp2_1)
                arg4 = rax_3;

            arg3 = rcx_1;
        } while (arg4 != rcx_1 + 1);
    }

    *arg5 = arg3;
    int32_t* result = arg6;
    *result = arg4;
    result = 1;
    return result;
}
````
