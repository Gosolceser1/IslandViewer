/* Anno 1800 0x140d00fc0 bezier_path_component_ctor — CONFIRMED: component ctor: vtable 0x145123cb0, curve vtable 0x1450fd6d0 at +0x10, Reset (0x140d01008) | Binary Ninja HLIL via MCP (all pages) (24 insns); see the doc that cites this file. */
---
tool: "bn_function_decompile"
function: "0x140d00fc0"
arch: "x86_64"
name: "sub_140d00fc0"
platform: "windows-x86_64"
language: "Pseudo C"
offset: 0
limit: 1000
count: 15
total: 15
nextOffset: null
truncated: false
needsUpdate: false
---

````bn-pseudoc
  struct .?AVOGV::.?AVUFE::VTable** sub_140d00fc0(struct .?AVOGV::.?AVUFE::VTable** arg1)

{
    struct .?AVOGV::.?AVUFE::VTable** arg_8 = arg1;
    arg1[1] = 0;
    *arg1 = &.?AVUFE::`vftable'{for `.?AVOGV'};
    void*** arg_10 = &arg1[2];
    arg1[2] = &.?AVRYJ::`vftable';
    __builtin_memset(&arg1[3], 0, 0x18);
    __builtin_memset(&arg1[9], 0, 0x18);
    sub_141fb5b10(&arg1[2]);
    return arg1;
}
````
