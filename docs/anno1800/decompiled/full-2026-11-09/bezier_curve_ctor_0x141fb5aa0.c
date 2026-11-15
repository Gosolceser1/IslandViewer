/* Anno 1800 0x141fb5aa0 bezier_curve_ctor — CONFIRMED: stores vtable 0x1450fd6d0 (.?AVRYJ), zeroes +0x8/+0x10/+0x18/+0x38/+0x40/+0x48, calls Reset 0x141fb5b10 | Binary Ninja HLIL via MCP (all pages) (19 insns); see the doc that cites this file. */
---
tool: "bn_function_decompile"
function: "0x141fb5aa0"
arch: "x86_64"
name: "sub_141fb5aa0"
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
  void*** sub_141fb5aa0(void*** arg1)

{
    void*** arg_8 = arg1;
    *arg1 = &.?AVRYJ::`vftable';
    __builtin_memset(&arg1[1], 0, 0x18);
    __builtin_memset(&arg1[7], 0, 0x18);
    sub_141fb5b10(arg1);
    return arg1;
}
````
