/* Anno 1800 0x14fb9ea80 bezier_path_props_serialize — CONFIRMED: CreatedInPathEditor -> &arg1[2], TransformOnlyStartPoint -> arg1+0x11, StartPositionDummyName -> arg1[3]; via thunk 0x142076c10 | Binary Ninja HLIL via MCP (all pages) (36 insns); see the doc that cites this file. */
---
tool: "bn_function_decompile"
function: "0x14fb9ea80"
arch: "x86_64"
name: "bezier_path_props_parse"
platform: "windows-x86_64"
language: "Pseudo C"
offset: 0
limit: 1000
count: 22
total: 22
nextOffset: null
truncated: false
needsUpdate: false
---

````bn-pseudoc
  int64_t bezier_path_props_parse(int64_t* arg1, uint64_t arg2)

{
    (*(*arg1 + 0x18))();
    sub_140077d90(arg2, "CreatedInPathEditor", &arg1[2], 0);
    sub_140077d90(arg2, "TransformOnlyStartPoint", arg1 + 0x11, 0);

    if (sub_14008cbc0(arg2, "StartPositionDummyName"))
    {
        int64_t rcx_3 = arg1[3];
        arg1[3] = 0;

        if (rcx_3)
            j_j_free(rcx_3);

        sub_1420a1410(arg2, "StartPositionDummyName", &arg1[3]);
    }

    return 1;
}
````
