/* Anno 117 0x142c90750 bezier_path_component_name_thunk — CONFIRMED: vtable 0x1457275e8 slot 10 -> JMP 0x14d888d20 = std::string("BezierPath") | Binary Ninja HLIL via MCP (all pages) (1 insns); see the doc that cites this file. */
---
tool: "bn_function_decompile"
function: "0x142c90750"
arch: "x86_64"
name: "j_sub_14d888d20"
platform: "windows-x86_64"
language: "Pseudo C"
offset: 0
limit: 1000
count: 8
total: 8
nextOffset: null
truncated: false
needsUpdate: false
---

````bn-pseudoc
  int128_t* j_sub_14d888d20(int64_t arg1, int128_t* arg2)

{
    /* tailcall */
    return sub_14d888d20(arg1, arg2);
}
````
