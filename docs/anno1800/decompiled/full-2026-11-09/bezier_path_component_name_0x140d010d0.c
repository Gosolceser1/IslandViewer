/* Anno 1800 0x140d010d0 bezier_path_component_name — CONFIRMED: vtable 0x145123cb0 slot 8; builds the string "BezierPath" (0x14511c6d8). NOT table-dispatched via 0x159ac1330: that address is its .pdata RUNTIME_FUNCTION | Binary Ninja HLIL via MCP (all pages) (14 insns); see the doc that cites this file. */
---
tool: "bn_function_decompile"
function: "0x140d010d0"
arch: "x86_64"
name: "sub_140d010d0"
platform: "windows-x86_64"
language: "Pseudo C"
offset: 0
limit: 1000
count: 11
total: 11
nextOffset: null
truncated: false
needsUpdate: false
---

````bn-pseudoc
  int128_t* sub_140d010d0(int64_t arg1, int128_t* arg2)

{
    int128_t* arg_10 = arg2;
    int32_t var_18 = 0;
    sub_14004f950(arg2, "BezierPath");
    int32_t var_18_1 = 1;
    return arg2;
}
````
