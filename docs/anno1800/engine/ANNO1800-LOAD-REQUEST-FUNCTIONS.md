# Anno 1800 load-request functions (callers of sub_141f78490)

Source: Binary Ninja MCP, view_3 (Anno1800.exe), read-only. Call shape:
`sub_141f78490(ctx, path, owner, kind, target, flags, mode)`; columns below are (kind, flags, mode).
Already-decoded callers (textures 0x141ec0ee0, .cfg/.bfg 0x141e59210, .prp/.brp 0x141e91ed0) are not repeated.
The full callsite list of sub_141f78490 (43 sites) was taken from bn_function_callers; arguments were read from the
instruction bytes just before each `call` (r9d = kind, `[rsp+0x28]` = flags, `[rsp+0x30]` = mode).

Labels: PROVEN = read in the code; INFERRED = suggested, reason given; UNKNOWN = not determined, what was checked is listed.

## Summary

| function | resource type | extensions | kind, flags, mode | label |
| --- | --- | --- | --- | --- |
| 0x1408c39b0 | path from object returned by sub_142026290 (+0xc0) | - | 0, 0x60, 0 | UNKNOWN type |
| 0x140ca6220 | graphics config (TZI object); caller enumerates `data/graphics/*.cfg` | .cfg | 0, 0x70, 0 | INFERRED (path built by sub_140ca8960, not read) |
| 0x141188cf0 | animation | .a7m -> .a7minfo | arg5^1 (0/1), 0x70, 0 | PROVEN |
| 0x1411892f0 | anim tree/set (VMT) | .a7t -> .a7tinfo | (arg5^1)+2 (2/3), 0x70, 0 | PROVEN |
| 0x141c5d760 | re-request of every entry of a global manager's map (+0x1e0), path entry+0x60 | - | 0, 0x61, 3 | UNKNOWN type |
| 0x141db5130 | shader sources by wildcard | *.fx, *.fxh | 0, 0x69, 3 | PROVEN |
| 0x141db5c30 | shader includes by wildcard | *.fxh | 0, 0x69, 3 | PROVEN |
| 0x141dbeb20 | path passed through from sub_141c63b60 (NFW/ZKS object) | - | 0, 0x70, 0 | UNKNOWN type |
| 0x141dcfb40 | terrain tile | .ctt | 0, 0x70, 1 | PROVEN |
| 0x141dde030 | terrain tile | .tmc | 0, 0x70, 0 | PROVEN |
| 0x141e51500 | path-keyed cache (map, pooled 0xb0 objects) | - | 0, 0x60, 0 | UNKNOWN type |
| 0x141e55bb0 | config XML | unit_scales.xml | 0, 0xd, 3 | PROVEN |
| 0x141e7acc0 | shader effects | data/shaders/fx/*.fx | 0, 0x71, 3 | PROVEN |
| 0x141e7e190 | path-keyed cache, BAAF class | - | 0, 0x60, 0 | UNKNOWN type |
| 0x141e7ee70 | per-LOD file (LOD 0..4) | `_lod0.` -> `_lodN.` | LOD+1, arg3\|0x60, 0 | PROVEN path; mesh INFERRED |
| 0x141e7f6f0 | deferred queue flush of 0x141e7fa10 (queue +0xb8/+0xc0, flag +0x110) | - | 1, 0x60, 0 | UNKNOWN type |
| 0x141e7fa10 | path-keyed cache, pooled 0xf0 objects; same manager as 0x141e7ee70/0x141e7f6f0 | - | 1, arg4\|0x60, arg4?3:0 | UNKNOWN type |
| 0x141e80440 | path-keyed cache | - | 2, 0x70, 0 | UNKNOWN type |
| 0x141e84d10 | post-effect by id | .pfx | 0, 0xd, 3 | INFERRED |
| 0x141e85590 | post-effects | data/config/engine/posteffects/*.pfx | 0, 0x60, 0 | PROVEN |
| 0x141e8ee40 | compute shader | prop_visibility.fx | 0, 0xd, 3 | PROVEN (ext) |
| 0x141e92a90 | per-LOD loop (5 slots) | - | LOD+2, arg3\|0x60, arg3?3:0 | INFERRED LOD resource |
| 0x141e98f90 | map walk over arg1[0x30] (virtual, no callers) | - | 1, 0x72, 0 | UNKNOWN type |
| 0x141ee47e0 | path-keyed cache (arg1[0xb]) creating render object (sub_141ebdc40) | - | 0, 0x60, 0 | UNKNOWN type |
| 0x141f312f0 | file by path, registered by post-effect id | .pfx | 0, 0xd, 3 | INFERRED |
| 0x141f78140 | generic wrapper | any | caller's kind, arg6\|0x60, arg6&1?3:arg7 | PROVEN |
| 0x141fbefc0 | file at arg2+0x48 (virtual, no callers) | - | 0, 0xd, 3 | UNKNOWN type |
| 0x14203b760 | path at object+0xb8, object at +0x15f8 | - | 0, 0x70, 0 | UNKNOWN type |
| 0x142046dc0 | two paths from asset property 0x398 (strings +0x20, +0x18) | - | 3, 0x70, 0 | INFERRED asset-defined file |
| 0x1420470c0 | creates 0x5768-byte object from path | - | 2, 0x70, 2 | UNKNOWN type |
| 0x142048260 | re-request of path at +0xd8 after CRC64 update | - | 1, 0x70, 0 | UNKNOWN type |
| 0x1421a1c6a | not a real function: its callsite is 0x14203b7d4, inside 0x14203b760 | - | (see 0x14203b760) | PROVEN mis-split |
| 0x142533110 | path from asset GUID 0x7a1ec (500204), char* at +0x128 | - | 0, 0x60, 0 | UNKNOWN type |
| 0x14277a430 | job dispatcher (virtual, no callers) | - | 0, 0x60, 0 | UNKNOWN type |
| 0x14427ca20 | lower-cased path with cache check | - | 0, 0x70, 0 | UNKNOWN type |

## Per-function evidence

### 0x1408c39b0
Call 0x1408c3ae4: r9d=0, flags 0x60, mode 0, ctx `data_1462da2d8`. Path = sub_140232b70(obj+0xc0), obj from sub_142026290. Callers 0x1408bff90 (calls it when `+0x10c == -1`, next to sub_1408c3bc0 for `+0x118`), 0x1408c0a10. Type UNKNOWN.

### 0x140ca6220
Call 0x140ca62fb (0, 0x70, 0). Allocates 0x3f8 TZI object. Caller 0x140ca6530 enumerates `u"data/graphics/*.cfg"` (sub_1400c79a0) and calls it once per file. Request path comes from sub_140ca8960(result) (not read), so .cfg is INFERRED.

### 0x141188cf0
`u".a7m"` -> `u".a7minfo"` (sub_1400525b0); call 0x141188e46 (arg5^1, 0x70, 0). The sync branch loads directly via sub_1411710e0.

### 0x1411892f0
Loop replaces `u".a7t"` with `u".a7tinfo"`; object 0xc0 bytes, VMT vtable; call 0x14118949d ((arg5^1)+2, 0x70, 0).

### 0x141c5d760
Call 0x141c5d7fc (0, 0x61, 3). Disasm: rbp = global pointer (`mov rbp,[rip+..]` at 0x141c5d77a), map at rbp+0x1e0, owner r8 = rsi = rbp+8 (BN showed null), ctx r14 = another global. Caller 0x141c46150. Type UNKNOWN.

### 0x141db5130 / 0x141db5c30
Wildcard enumeration, map lookup `arg1[8]`, call 0x141db53b0 / 0x141db5eb0 (0, 0x69, 3). Callers 0x141e9b040 (`data/shaders/fx/` + `*.fx`, `data/shaders/include/` + `*.fxh`) and 0x141e97d00 (`include/` + `*.fxh`).

### 0x141dbeb20
Call 0x141dbee79 (0, 0x70, 0). Caller 0x141c63b60 only wraps a `char*` arg3 into a string; it does not show the extension. Type UNKNOWN.

### 0x141dcfb40 / 0x141dde030
`u"%ls%d/%d%s%d%s"` + `u".ctt"`, call 0x141dcfcbe (0, 0x70, 1). `u"%ls%d/%d%s%d.tmc"`, call 0x141dde150 (0, 0x70, 0).

### 0x141e51500 / 0x141e7e190
Same template: normalise path, map lookup, pooled object, request. Calls 0x141e51a7c and 0x141e7e6aa, both (0, 0x60, 0). Callers 0x14f915650 (obfuscated, compares "Line") and 0x141c8b9f0 (`arg1[8] = sub_141e7e190(arg1, &arg1[3])`). Type UNKNOWN.

### 0x141e55bb0
`u"data/config/engine/unit_scales/unit_scales.xml"`, call 0x141e55ca6 (0, 0xd, 3).

### 0x141e7acc0
`u"data/shaders/fx/*.fx"`, call 0x141e7b592 (0, 0x71, 3).

### 0x141e7ee70 / 0x141e7fa10 / 0x141e7f6f0 / 0x141e92a90
0x141e7ee70: path sub_141e7ec80(name, LOD) replaces `u"_lod0."`; call 0x141e7f039 (LOD+1, arg3|0x60, 0).
0x141e7fa10: pooled 0xf0 objects (pool at +0x70). When arg4==0 and flag +0x110 was set, it queues (path, object) in vector +0xb8/+0xc0. Otherwise call 0x141e800dc (1, arg4|0x60, arg4?3:0). Callers 0x141cb5ff0 (`+0x88 = sub_141e7fa10(0, +0x68, 1, 0)`), 0x141cb6a60, 0x141e80f90.
0x141e7f6f0 pops that queue: call 0x141e7f783 (1, 0x60, 0).
0x141e92a90: same 5-slot LOD scan, call 0x141e92d06 (r9d = ebx+2, flags r12d|0x60, mode r12?3:0).
None of these show an extension. Mesh is INFERRED from `_lodN` only.

### 0x141e80440
Call 0x141e809ec (2, 0x70, 0). Only caller 0x14f9c75a0 is in the obfuscated region. Type UNKNOWN.

### 0x141e84d10 / 0x141e85590 / 0x141f312f0
0x141e85590 enumerates `u"data/config/engine/posteffects/*.pfx"`, creates `.?AVBABN` per id (sub_141e84ef0). Call 0x141e8582f (0, 0x60, 0).
0x141e84d10 call 0x141e84e3f (0, 0xd, 3) on sub_141e85380(id). 0x141f312f0 call 0x141f31368 (0, 0xd, 3) and registers sub_141e84ef0(path).
.pfx for these two is INFERRED: they share the id function, and I found no extension in them.

### 0x141e8ee40
`u"data\\shaders\\fx\\prop_visibility.fx"` (sub_141e9b9b0); call 0x141e8f7e0 (0, 0xd, 3) with ctx `data_` global. That request is not shown to load the .fx.

### 0x141e98f90
Call 0x141e99299 (1, 0x72, 0). No direct callers (vtable). Type UNKNOWN.

### 0x141ee47e0
Map `arg1[0xb]` miss → sub_141ebdc40 render object; call 0x141ee4997 (0, 0x60, 0). Caller 0x141e438b0 passes a wide string at record+0xc94 (records 0xfb8 bytes, pool in +0x10..+0x40). Caller 0x141ee4120 not read. Type UNKNOWN.

### 0x141f78140
Wrapper: `sub_141f78490(arg1, path, arg3, arg4, arg5, arg6|0x60, (arg6&1)?3:arg7)`.

### 0x141fbefc0
State `+0x68` in {1,4}; call 0x141fbf022 (0, 0xd, 3). No direct callers. Type UNKNOWN.

### 0x14203b760 / 0x1421a1c6a
Call 0x14203b7d4 (0, 0x70, 0) on rdi+0xb8, rdi = `+0x15f8`. BN lists 0x1421a1c6a as a caller at the same callsite 0x14203b7d4. 0x1421a1c6a has register/stack-only arguments, which shows it is a mis-split block. The real enclosing function is 0x14203b760. Callers 0x1400df2d0 and 0x140a67a90 (not read).

### 0x142046dc0 / 0x1420470c0 / 0x142048260
One object family (path at +0xd8, second string at +0xf8).
0x142046dc0 fills both strings via sub_142039e80/ef0. These look up an asset by id (vfunc +0x18), then property 0x398 (sub_142033a90), and take the strings at +0x20/+0x18. Call 0x142047084 (3, 0x70, 0).
0x1420470c0: call 0x14204735a (2, 0x70, 2).
0x142048260: CRC64 (table data_1451fac20), call 0x1420484dc (1, 0x70, 0).
Callers of 0x142046dc0: 0x140a69160 (logs "DataUnloadEvent") and 0x142047430 (queue pump).
The file type is not named in the code. "Asset-defined file" is INFERRED from property 0x398.

### 0x142533110
Asset GUID 0x7a1ec (500204) → sub_14201ed90 → char* at +0x128 → wide path (sub_142428c60). Call 0x1425331d3 (0, 0x60, 0). No direct callers. Type UNKNOWN (asset 500204 not checked against game data).

### 0x14277a430
Call 0x14277a7da (0, 0x60, 0). No direct callers. Type UNKNOWN.

### 0x14427ca20
Call 0x14427cef5 (0, 0x70, 0). Caller 0x14427dae0 passes the path at arg1+0x78. Type UNKNOWN.
