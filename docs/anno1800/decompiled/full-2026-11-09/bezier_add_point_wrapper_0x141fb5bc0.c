/* Anno 1800 0x141fb5bc0 bezier_add_point_wrapper — OBSERVED: calls 0x141fb5c30 | Binary Ninja HLIL via MCP (all pages) (21 insns); see the doc that cites this file. */
---
tool: "bn_function_decompile"
function: "0x141fb5bc0"
arch: "x86_64"
name: "sub_141fb5bc0"
platform: "windows-x86_64"
language: "Pseudo C"
offset: 0
limit: 1000
count: 12
total: 12
nextOffset: null
truncated: false
needsUpdate: false
---

````bn-pseudoc
  uint64_t sub_141fb5bc0(void* arg1, int64_t* arg2, char arg3)

{
    int64_t var_38;
    __builtin_memset(&var_38, 0, 0x24);
    int64_t arg_20 = 0;
    int64_t var_2c;
    int64_t var_20;
    return sub_141fb5c30(arg1, arg2, &var_20, &var_2c, &arg_20, {0}, &var_38, arg3);
}
````
