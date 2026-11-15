/* Anno 1800 0x140d01020 bezier_path_component_dtor — CONFIRMED: vtable 0x145123cb0 slot 0; resets +0x10 to the curve vtable 0x1450fd6d0, frees 0x80 bytes | Binary Ninja HLIL via MCP (all pages) (29 insns); see the doc that cites this file. */
---
tool: "bn_function_decompile"
function: "0x140d01020"
arch: "x86_64"
name: "sub_140d01020"
platform: "windows-x86_64"
language: "Pseudo C"
offset: 0
limit: 1000
count: 17
total: 17
nextOffset: null
truncated: false
needsUpdate: false
---

````bn-pseudoc
  struct .?AVOGV::.?AVUFE::VTable** sub_140d01020(struct .?AVOGV::.?AVUFE::VTable** arg1, char arg2)

{
    struct .?AVOGV::.?AVUFE::VTable** arg_8 = arg1;
    *arg1 = &.?AVUFE::`vftable'{for `.?AVOGV'};
    void*** arg_18 = &arg1[2];
    arg1[2] = &.?AVRYJ::`vftable';
    sub_1400d6240(&arg1[9]);
    sub_1402b0920(&arg1[3]);

    if (arg2 & 1)
        j_j_free(arg1);

    return arg1;
}
````
