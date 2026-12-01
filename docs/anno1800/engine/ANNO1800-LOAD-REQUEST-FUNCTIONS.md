# Anno 1800 load-request functions (callers of sub_141f78490)

Source: Binary Ninja MCP, view_3 (Anno1800.exe), read-only. Call shape:
`sub_141f78490(ctx, path, owner, kind, target, flags, mode)`. Arguments are listed as
(kind, flags, mode) below. Already-decoded callers (textures 0x141ec0ee0, .cfg/.bfg 0x141e59210,
.prp/.brp 0x141e91ed0) are not repeated.

Labels: PROVEN = read in the code; INFERRED = suggested, reason given; UNKNOWN = not determined, what was checked is listed.

## Summary

| function | resource type | extensions | kinds (kind, flags, mode) | label |
| --- | --- | --- | --- | --- |
| 0x1408c39b0 | path taken from an engine object (`+0xc0` of the object returned by sub_142026290) | not visible | (0, 0x60, 0) | UNKNOWN |
| 0x140ca6220 | path built by sub_140ca8960 for a new 0x3f8-byte object | not visible | (0, 0x70, 0) | UNKNOWN |
| 0x141188cf0 | animation | `.a7m` replaced with `.a7minfo` | (arg5^1 = 0/1, 0x70, 0) | PROVEN (ext), INFERRED (anim) |
| 0x1411892f0 | animation-tree/anim set, VMT object | `.a7t` replaced with `.a7tinfo` | ((arg5^1)+2 = 2/3, 0x70, 0) | PROVEN (ext) |
| 0x141c5d760 | re-request of every entry in a map (`*0x1e0`), path at entry+0x60 | not visible | (0, 0x61, 3) | UNKNOWN |
| 0x141db5130 | shader source files found by wildcard | `*.fx` in `data/shaders/fx/`, `*.fxh` in `data/shaders/include/` (pattern from caller) | (0, 0x69, 3) | PROVEN |
| 0x141db5c30 | shader include files found by wildcard | `*.fxh` in `data/shaders/include/` | (0, 0x69, 3) | PROVEN |
| 0x141dbeb20 | path argument arg3 for an NFW/ZKS object | not visible | (0, 0x70, 0) | UNKNOWN |
| 0x141dcfb40 | terrain tile texture/tile data | `.ctt` (`%ls%d/%d%s%d%s`) | (0, 0x70, 1) | PROVEN |
| 0x141dde030 | terrain tile material/mask data | `.tmc` (`%ls%d/%d%s%d.tmc`) | (0, 0x70, 0) | PROVEN |
| 0x141e51500 | path-keyed cached resource (map at `+0x50`, pool of 0xb0 objects) | not visible | (0, 0x60, 0) | UNKNOWN |
| 0x141e55bb0 | engine config XML | `data/config/engine/unit_scales/unit_scales.xml` | (0, 0xd, 3) | PROVEN |
| 0x141e7acc0 | shader effects found by wildcard | `data/shaders/fx/*.fx` | not read (957-line function) | PROVEN (ext), kind not read |
| 0x141e7e190 | path-keyed cached resource, BAAF class (same template as 0x141e51500) | not visible | not read | UNKNOWN |
| 0x141e7ee70 | per-LOD files (LOD 0..4) | name built by sub_141e7ec80 which searches `_lod0.` | (LOD+1, arg3 \| 0x60, 0) | PROVEN (LOD path), type INFERRED mesh |
| 0x141e7f6f0 | queued request popped from a list at `+0xb8/+0xc0` | not visible | (1, 0x60, 0) | UNKNOWN |
| 0x141e7fa10 | path-keyed resource (810 lines, not read past header) | not visible | not read | UNKNOWN |
| 0x141e80440 | path-keyed resource (682 lines, not read past header) | not visible | not read | UNKNOWN |
| 0x141e84d10 | post-effect file by id (path from sub_141e85380) | `.pfx` (INFERRED from 0x141e85590 sharing sub_141e84ef0) | (0, 0xd, 3) | INFERRED |
| 0x141e85590 | post-effects | `data/config/engine/posteffects/*.pfx` | not read past line 70 | PROVEN (ext) |
| 0x141e8ee40 | compute shader | `data\shaders\fx\prop_visibility.fx` (via sub_141e9b9b0) | not read | PROVEN (ext) |
| 0x141e92a90 | per-LOD loop (5 slots, same shape as 0x141e7ee70) | not visible | not read | INFERRED LOD resource |
| 0x141e98f90 | map walk over `arg1[0x30]` | not visible | not read | UNKNOWN |
| 0x141ee47e0 | path-keyed cache (`arg1[0xb]` map) creating render object via sub_141ebdc40 | not visible | not read | UNKNOWN |
| 0x141f312f0 | file by path (arg2), registered by id from sub_141e84ef0 | `.pfx` INFERRED (same id function as 0x141e85590) | (0, 0xd, 3) | INFERRED |
| 0x141f78140 | generic wrapper: forwards (arg4, arg6\|0x60, arg6&1 ? 3 : arg7) | any | (caller's) | PROVEN (wrapper) |
| 0x141fbefc0 | file at arg2+0x48 when state is 1 or 4 | not visible | (0, 0xd, 3) | UNKNOWN |
| 0x14203b760 | path at `rdi+0xb8` of object `+0x15f8` | not visible | (0, 0x70, 0) | UNKNOWN |
| 0x142046dc0 | two paths from an id lookup (`+0x20`, `+0x18` strings of sub_142033a90 result) | not visible | not read | UNKNOWN |
| 0x1420470c0 | creates 0x5768-byte object from path | not visible | not read | UNKNOWN |
| 0x142048260 | re-request of path at `arg1+0xd8` after CRC64 update | not visible | (1, 0x70, 0) | UNKNOWN |
| 0x1421a1c6a | BN mis-split mid-function (848 lines, register args) | not visible | not read | UNKNOWN |
| 0x142533110 | path from sub_142428c60(obj 0x7a1ec +0x128) | not visible | (0, 0x60, 0) | UNKNOWN |
| 0x14277a430 | task/job dispatcher; request not reached in first 50 lines | not visible | not read | UNKNOWN |
| 0x14427ca20 | lower-cased path, cache check at `arg1[8]` | not visible | not read | UNKNOWN |

## Per-function evidence

### 0x1408c39b0
Disasm: request at 0x1408c3ae4 with r9d=0 (kind 0), flags 0x60, mode 0, ctx `data_1462da2d8`. Path = string from sub_140232b70(obj+0xc0), obj from sub_142026290. Guard `[rcx+0x10c] == -1`, `data_1462d67d0`. Callers: 0x1408bff90, 0x1408c0a10. UNKNOWN.

### 0x140ca6220
Allocates 0x3f8 object (sub_140ca6af0), path from sub_140ca8960, request (0, 0x70, 0); counter `arg1[0xa]++`. Caller: 0x140ca6530. UNKNOWN.

### 0x141188cf0
Literals `u".a7m"` and `u".a7minfo"` replaced in the path by sub_1400525b0; request (arg5^1, 0x70, 0) for an object from sub_1411707a0 (0x118 bytes). Synchronous branch (no `arg1[0x20]` or arg4) loads directly via sub_1411710e0. PROVEN ext.

### 0x1411892f0
Loop replaces every `u".a7t"` with `u".a7tinfo"` (sub_140055750 find / sub_140054450 replace). Object 0xc0 bytes, `.?AVVMT` vtable (sub_1411742d0). Async request kind `(arg5^1)+2`, flags 0x70, mode 0. Sync branch reads file with NEU reader (sub_14009c4b0). PROVEN ext.

### 0x141c5d760
Iterates tree at `*0x1e0`, request (0, 0x61, 3) path entry+0x60; owner shown as null by BN (check disasm). Caller 0x141c46150. UNKNOWN.

### 0x141db5130 / 0x141db5c30
Enumerate files with pattern (sub_1400c7800 or sub_14007a6d0), lower-case, look up in map `arg1[8]`; if absent, request (0, 0x69, 3). Callers: 0x141e9b040 passes `u"data/shaders/fx/"` + `u"*.fx"` and `u"data/shaders/include/"` + `u"*.fxh"`/`u".fxh"`; 0x141e97d00 passes `include/` + `*.fxh`. PROVEN.

### 0x141dbeb20
Builds NFW/ZKS object (0x118), stores path arg3, appends to `arg1[0x1c]` vector, request (0, 0x70, 0). Caller 0x141c63b60. UNKNOWN.

### 0x141dcfb40
Format `u"%ls%d/%d%s%d%s"` with `u".ctt"`, base path `arg1[0xe]`; throttled by `arg1[0x1b] <= *0x3e8`; request (0, 0x70, 1). Cache: tile lookup sub_141dcfa70/sub_141dcfae0. PROVEN.

### 0x141dde030
Format `u"%ls%d/%d%s%d.tmc"`, base `arg1[0xc]`; cache sub_141ddced0, create sub_141ddda30; request (0, 0x70, 0); limit `*(rbx+0x3088) < 3`. PROVEN.

### 0x141e51500
Normalise path (lower case, `\\`->`/`), look up map `*0x50`; on miss take pooled 0xb0 object, request (0, 0x60, 0), insert. Refcount `+0x30`. Only caller 0x14f915650 (obfuscated region, compares "Line"). UNKNOWN.

### 0x141e55bb0
`u"data/config/engine/unit_scales/unit_scales.xml"`, request (0, 0xd, 3), target 0. PROVEN.

### 0x141e7acc0
`u"data/shaders/fx/*.fx"` / `u"data/shaders/fx/"` enumeration; request site not reached in the first 90 of 957 lines. PROVEN ext.

### 0x141e7e190
Same normalise+map template as 0x141e51500, returns `.?AVBAAF`. Caller 0x141c8b9f0 (`arg1[8] = sub_141e7e190(arg1, &arg1[3])`). UNKNOWN.

### 0x141e7ee70
For LOD i in [min..max] (<=4): path = sub_141e7ec80(name, i) (searches `u"_lod0."` and substitutes the LOD), request (i+1, arg3|0x60, 0). Callers 0x141e7d990, 0x141e7dfd0, 0x141e7e8f0. Mesh type INFERRED from `_lodN` naming.

### 0x141e7f6f0
Pops entry (0x28 bytes) from vector `+0xb8/+0xc0`, request (1, 0x60, 0). No callers (vtable). UNKNOWN.

### 0x141e84d10 / 0x141e85590 / 0x141f312f0
0x141e85590 enumerates `u"data/config/engine/posteffects/*.pfx"`, creates `.?AVBABN` per file keyed by id sub_141e84ef0. 0x141e84d10 requests path sub_141e85380(id) with (0, 0xd, 3); 0x141f312f0 requests arg2 with (0, 0xd, 3) and registers id sub_141e84ef0(arg2). `.pfx` for the latter two INFERRED.

### 0x141e8ee40
`u"data\\shaders\\fx\\prop_visibility.fx"` with define `PROP_VISIBILITY_THREAD_GROUPS_X`, via sub_141e9b9b0. PROVEN ext.

### 0x141e92a90
Same 5-slot LOD min/max scan as 0x141e7ee70; request site not read. INFERRED.

### 0x141f78140
Wrapper: `sub_141f78490(arg1, path, arg3, arg4, arg5, arg6|0x60, (arg6&1)?3:arg7)`. PROVEN.

### 0x141fbefc0
If `*(arg2+0x68)` is 1 or 4: request path arg2+0x48 (0, 0xd, 3), then vfunc +0x58. UNKNOWN.

### 0x14203b760 / 0x142046dc0 / 0x1420470c0 / 0x142048260
One object family: 0x142046dc0 fills `arg1+0xd8` and `+0xf8` from sub_142039e80/ef0 (strings at +0x20/+0x18 of sub_142033a90 record); 0x142048260 CRC64 (table data_1451fac20) then (1, 0x70, 0) on `arg1+0xd8`; 0x14203b760 (0, 0x70, 0) on `rdi+0xb8`. UNKNOWN type.

### Others
0x141e98f90, 0x141ee47e0, 0x1421a1c6a (BN mis-split), 0x142533110 (0, 0x60, 0; path sub_142428c60 of object 0x7a1ec), 0x14277a430, 0x14427ca20: only headers read; UNKNOWN.
