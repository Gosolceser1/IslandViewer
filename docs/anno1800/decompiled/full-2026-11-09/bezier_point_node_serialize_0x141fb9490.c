/* Anno 1800 0x141fb9490 bezier_point_node_serialize — CONFIRMED: one point node, tag "" (0x14504cb43, written as <None>), both directions on +0x40, body 0x141fb5480 | Binary Ninja HLIL via MCP (all pages) (33 insns); see the doc that cites this file. */
---
tool: "bn_function_decompile"
function: "0x141fb9490"
arch: "x86_64"
name: "sub_141fb9490"
platform: "windows-x86_64"
language: "Pseudo C"
offset: 0
limit: 1000
count: 26
total: 26
nextOffset: null
truncated: false
needsUpdate: false
---

````bn-pseudoc
  int64_t sub_141fb9490(void* arg1, int64_t arg2, int32_t* arg3)

{
    if (!*(arg1 + 0x40))
    {
        rdsdk_FileDB_WriteBegin(arg1, &*(data_14504cb40 + 3));
        sub_141fb5480(arg3, arg1);
        return rdsdk_FileDB_WriteEnd(arg1);
    }

    int64_t result = sub_140099350(arg1, &*(data_14504cb40 + 3));

    if (result)
    {
        sub_141fb5480(arg3, arg1);
        *(arg1 + 0x78) -= 1;
        result = *(arg1 + 0x90);

        if (*(arg1 + 0x88) != result)
            *(arg1 + 0x90) -= 0x10;
    }

    return result;
}
````
