# Anno 1800 file types -> engine code map

Anno 1800 only (Anno1800.exe, Ghidra `ghproj_anim`). Built 2026-11-30 by Claude from the game data, not from guesses: every extension the install's 38 archives hold (`work/engine/inventory-1800.tsv`: 34 `dataN.rda` + 4 language `.rda`, indexed by `file.db`), searched in the exe's data sections in ASCII and UTF-16 (`tools/annore/ghidra_scripts/ext_refs.py`), each string's code references attributed to their `.pdata` function. Full rows: `ANNO1800-FILE-TYPE-ENGINE-MAP.tsv` (this folder) and `work/engine/rs/ext-refs-1800.tsv`.

## How to read it

- A function that names an extension is a **lead** (INFERRED role) until decoded: it may be a reader, a resolver, a path builder, a debug/tool path or a crash-report list.
- **Load-request functions** are the 41 callers of the engine's async resource request `sub_141f78490` (43 call sites, PROVEN in Binary Ninja view_3). Each is one resource type's resolver/loader; an extension named inside one of them is the strongest lead.
- No exe string for an extension does **not** mean the engine ignores it: most paths come from game data (asset XML, `.cfg`, island documents) and reach a generic resolver. Those need the data reference chain (next step).
- Short tokens (`.0`, `.1`, `.2`, `.3`, `.g`) match version numbers and format strings as well as files; they are listed, not filtered.

## 1. Every extension in the archives

| ext | files | exe strings | functions naming it | in a load-request function | sample string |
|---|---:|---:|---:|---|---|
| `.dds` | 160,543 | 21 | 15 | - | `data/graphics/effects/sky/daytimes/panorama_noon_diffuse.dds` |
| `.wem` | 70,997 | 1 | 1 | - | `%u.wem` |
| `.fxo` | 56,832 | 2 | 6 | - | `.fxo` |
| `.ctt` | 52,547 | 1 | 3 | `0x141dcfb40` | `.ctt` |
| `.tmc` | 26,339 | 1 | 3 | `0x141dde030` | `%ls%d/%d%s%d.tmc` |
| `.rdm` | 23,856 | 4 | 4 | - | `.rdm` |
| `.ifo` | 10,207 | 1 | 3 | - | `.ifo` |
| `.cfg` | 7,928 | 1044 | 12 | `0x141e59210` | `data/graphics/portraits/narrative/campaign_portrait_01/campaign_portra` |
| `.bfg` | 7,886 | 1 | 2 | `0x141e59210` | `.bfg` |
| `(none)` | 6,953 | 0 | 0 | - | - |
| `.brp` | 3,438 | 1 | 2 | `0x141e91ed0` | `.brp` |
| `.prp` | 3,419 | 4 | 9 | `0x141e91ed0` | `.prp` |
| `.py` | 2,193 | 3 | 0 | - | `Injected by bindings_debug.py` |
| `.pyc` | 2,151 | 0 | 0 | - | - |
| `.fc` | 2,018 | 4 | 5 | - | `.fc` |
| `.xml` | 1,994 | 30 | 22 | `0x141e55bb0`, `0x141e8ee40` | `.xml` |
| `.png` | 994 | 45 | 27 | - | `icon.png` |
| `.json` | 904 | 10 | 23 | - | `activations.json` |
| `.data` | 695 | 5 | 3 | - | `d.data` |
| `.rdp` | 307 | 0 | 0 | - | - |
| `.a7minfo` | 301 | 1 | 2 | `0x141188cf0` | `.a7minfo` |
| `.a7m` | 301 | 1 | 2 | `0x141188cf0` | `.a7m` |
| `.a7me` | 258 | 0 | 0 | - | - |
| `.txt` | 246 | 10 | 7 | - | `data/config/game/vanilla.txt` |
| `.dectest` | 143 | 0 | 0 | - | - |
| `.a7tinfo` | 93 | 1 | 0 | - | `s.a7tinfo` |
| `.a7te` | 93 | 0 | 0 | - | - |
| `.a7t` | 93 | 1 | 8 | `0x1411892f0` | `.a7t` |
| `.bk2` | 92 | 1 | 2 | - | `.bk2` |
| `.fx` | 89 | 74 | 39 | `0x141e7acc0`, `0x141e8ee40` | `.fx` |
| `.fxh` | 67 | 21 | 22 | - | `.fxh` |
| `.bnk` | 59 | 3 | 10 | - | `.bnk` |
| `.js` | 35 | 0 | 0 | - | - |
| `.lua` | 31 | 8 | 10 | - | `data/script/benchmark/benchmark.lua` |
| `.portraitcamleft` | 30 | 0 | 0 | - | - |
| `.ani` | 30 | 1 | 1 | - | `.ani` |
| `.portraitcamright` | 27 | 0 | 0 | - | - |
| `.portraitcam` | 26 | 0 | 0 | - | - |
| `.pem` | 25 | 1 | 0 | - | `/../cert.pem` |
| `.exe` | 21 | 18 | 12 | - | `.exe` |
| `.ttf` | 18 | 0 | 0 | - | - |
| `.css` | 18 | 0 | 0 | - | - |
| `.bin` | 17 | 5 | 5 | - | `/lang.lm.bin` |
| `.html` | 16 | 2 | 0 | - | `/index.html` |
| `.less` | 14 | 0 | 0 | - | - |
| `.gif` | 14 | 2 | 0 | - | `.gif` |
| `.checksum` | 14 | 1 | 1 | - | `.checksum` |
| `.pfx` | 12 | 3 | 2 | `0x141e85590` | `data/config/engine/posteffects/post/default_post_gui.pfx` |
| `.fxb` | 12 | 0 | 0 | - | - |
| `.md` | 9 | 0 | 0 | - | - |
| `.rst` | 8 | 0 | 0 | - | - |
| `.bik` | 8 | 1 | 2 | - | `.bik` |
| `.au` | 8 | 0 | 0 | - | - |
| `.0` | 6 | 104 | 32 | - | `.0` |
| `.zip` | 5 | 8 | 6 | - | `.zip` |
| `.wav` | 5 | 0 | 0 | - | - |
| `.ttc` | 5 | 0 | 0 | - | - |
| `.mem_bnk` | 5 | 0 | 0 | - | - |
| `.aiff` | 5 | 0 | 0 | - | - |
| `.pck` | 4 | 0 | 0 | - | - |
| `.def` | 4 | 0 | 0 | - | - |
| `.bat` | 4 | 2 | 2 | - | `.bat` |
| `.woff2` | 3 | 0 | 0 | - | - |
| `.woff` | 3 | 0 | 0 | - | - |
| `.svg` | 3 | 1 | 0 | - | `.svg` |
| `.map` | 3 | 0 | 0 | - | - |
| `.eot` | 3 | 0 | 0 | - | - |
| `.aifc` | 3 | 0 | 0 | - | - |
| `.whl` | 2 | 0 | 0 | - | - |
| `.vbs` | 2 | 0 | 0 | - | - |
| `.pickle` | 2 | 0 | 0 | - | - |
| `.ini` | 2 | 4 | 4 | - | `engine.ini` |
| `.gitignore` | 2 | 0 | 0 | - | - |
| `.eslintrc` | 2 | 0 | 0 | - | - |
| `.db` | 2 | 2 | 1 | - | `maindata/checksum.db` |
| `.dat` | 2 | 1 | 1 | - | `data/config/engine/imageinfos/imageinfos.dat` |
| `.csv` | 2 | 0 | 0 | - | - |
| `.yml` | 1 | 0 | 0 | - | - |
| `.xbm` | 1 | 0 | 0 | - | - |
| `.webp` | 1 | 0 | 0 | - | - |
| `.voc` | 1 | 0 | 0 | - | - |
| `.types` | 1 | 0 | 0 | - | - |
| `.tmpl` | 1 | 0 | 0 | - | - |
| `.tiff` | 1 | 0 | 0 | - | - |
| `.tar` | 1 | 0 | 0 | - | - |
| `.sp` | 1 | 0 | 0 | - | - |
| `.sndt` | 1 | 0 | 0 | - | - |
| `.sgi` | 1 | 0 | 0 | - | - |
| `.sample` | 1 | 0 | 0 | - | - |
| `.ras` | 1 | 0 | 0 | - | - |
| `.pyw` | 1 | 0 | 0 | - | - |
| `.pypredef` | 1 | 0 | 0 | - | - |
| `.ps1` | 1 | 0 | 0 | - | - |
| `.ppm` | 1 | 0 | 0 | - | - |
| `.portraitcamlef` | 1 | 0 | 0 | - | - |
| `.pgm` | 1 | 0 | 0 | - | - |
| `.pbm` | 1 | 0 | 0 | - | - |
| `.params` | 1 | 1 | 1 | - | `feat.params` |
| `.out` | 1 | 0 | 0 | - | - |
| `.jpg` | 1 | 6 | 3 | - | `icon.jpg` |
| `.ico` | 1 | 0 | 0 | - | - |
| `.icns` | 1 | 0 | 0 | - | - |
| `.hcom` | 1 | 0 | 0 | - | - |
| `.g` | 1 | 11 | 8 | - | `<%s.g%05d>` |
| `.fish` | 1 | 0 | 0 | - | - |
| `.exr` | 1 | 0 | 0 | - | - |
| `.dll` | 1 | 83 | 17 | - | `kernel32.dll` |
| `.dict` | 1 | 1 | 0 | - | `/lang.dict` |
| `.ctypes` | 1 | 0 | 0 | - | - |
| `.csh` | 1 | 0 | 0 | - | - |
| `.crl` | 1 | 1 | 0 | - | `d.crl` |
| `.bmp` | 1 | 1 | 2 | - | `.bmp` |
| `.aif` | 1 | 0 | 0 | - | - |
| `.a6cam` | 1 | 0 | 0 | - | - |
| `.8svx` | 1 | 0 | 0 | - | - |
| `.3` | 1 | 10 | 11 | - | `TLSv1.3` |
| `.2` | 1 | 13 | 8 | - | `TLSv1.2` |
| `.1` | 1 | 24 | 31 | - | `127.0.0.1` |

## 2. The 41 load-request functions (callers of `sub_141f78490`) and the extensions they name

| function | extensions named in it | status |
|---|---|---|
| `0x1408c39b0` | - (path comes from its caller / data) | NOT decoded |
| `0x140ca6220` | - (path comes from its caller / data) | NOT decoded |
| `0x141188cf0` | `.a7m`, `.a7minfo` | island MapInfo load (decoded, section 3) |
| `0x1411892f0` | `.a7t` | `.a7t` -> `.a7tinfo` swap (decoded); template element reader NOT decoded |
| `0x141c35170` | - (path comes from its caller / data) | quality index (decoded) |
| `0x141c5d760` | - (path comes from its caller / data) | NOT decoded |
| `0x141db5130` | - (path comes from its caller / data) | NOT decoded |
| `0x141db5c30` | - (path comes from its caller / data) | NOT decoded |
| `0x141dbeb20` | - (path comes from its caller / data) | NOT decoded |
| `0x141dcfb40` | `.ctt` | NOT decoded |
| `0x141dde030` | `.tmc` | NOT decoded |
| `0x141dece80` | - (path comes from its caller / data) | TMMU drain (decoded, ledger) |
| `0x141e51500` | - (path comes from its caller / data) | NOT decoded |
| `0x141e55bb0` | `.xml` | NOT decoded |
| `0x141e59210` | `.bfg`, `.cfg` | .cfg + .bfg resolver (decoded: EngineModelResolver) |
| `0x141e7acc0` | `.fx` | NOT decoded |
| `0x141e7e190` | - (path comes from its caller / data) | NOT decoded |
| `0x141e7ee70` | - (path comes from its caller / data) | NOT decoded |
| `0x141e7f6f0` | - (path comes from its caller / data) | NOT decoded |
| `0x141e7fa10` | - (path comes from its caller / data) | NOT decoded |
| `0x141e80440` | - (path comes from its caller / data) | NOT decoded |
| `0x141e84d10` | - (path comes from its caller / data) | NOT decoded |
| `0x141e85590` | `.pfx` | NOT decoded |
| `0x141e8ee40` | `.fx`, `.xml` | NOT decoded |
| `0x141e91ed0` | `.brp`, `.prp` | .prp + .brp resolver (decoded: EngineModelResolver) |
| `0x141e92a90` | - (path comes from its caller / data) | NOT decoded |
| `0x141e98f90` | - (path comes from its caller / data) | NOT decoded |
| `0x141ebc2b0` | - (path comes from its caller / data) | texture quality re-resolve (decoded) |
| `0x141ec0ee0` | - (path comes from its caller / data) | texture request (decoded: EngineTextureResolver) |
| `0x141ee47e0` | - (path comes from its caller / data) | NOT decoded |
| `0x141f312f0` | - (path comes from its caller / data) | NOT decoded |
| `0x141f78140` | - (path comes from its caller / data) | NOT decoded |
| `0x141fbefc0` | - (path comes from its caller / data) | NOT decoded |
| `0x14203b760` | - (path comes from its caller / data) | NOT decoded |
| `0x142046dc0` | - (path comes from its caller / data) | NOT decoded |
| `0x1420470c0` | - (path comes from its caller / data) | NOT decoded |
| `0x142048260` | - (path comes from its caller / data) | NOT decoded |
| `0x1421a1c6a` | - (path comes from its caller / data) | NOT decoded |
| `0x142533110` | - (path comes from its caller / data) | NOT decoded |
| `0x14277a430` | - (path comes from its caller / data) | NOT decoded |
| `0x14427ca20` | - (path comes from its caller / data) | NOT decoded |

### Load-request functions: summary and per-function evidence

_Merged from `docs/anno1800/engine/ANNO1800-LOAD-REQUEST-FUNCTIONS.md` on 2026-12-01; content unchanged except heading levels._

Source: Binary Ninja MCP, view_3 (Anno1800.exe), read-only. Call shape:
`sub_141f78490(ctx, path, owner, kind, target, flags, mode)`; columns below are (kind, flags, mode).
Already-decoded callers (textures 0x141ec0ee0, .cfg/.bfg 0x141e59210, .prp/.brp 0x141e91ed0) are not repeated.
The full callsite list of sub_141f78490 (43 sites) was taken from bn_function_callers; arguments were read from the
instruction bytes just before each `call` (r9d = kind, `[rsp+0x28]` = flags, `[rsp+0x30]` = mode).

Labels: PROVEN = read in the code; INFERRED = suggested, reason given; UNKNOWN = not determined, what was checked is listed.

### Summary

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

### Per-function evidence

#### 0x1408c39b0
Call 0x1408c3ae4: r9d=0, flags 0x60, mode 0, ctx `data_1462da2d8`. Path = sub_140232b70(obj+0xc0), obj from sub_142026290. Callers 0x1408bff90 (calls it when `+0x10c == -1`, next to sub_1408c3bc0 for `+0x118`), 0x1408c0a10. Type UNKNOWN.

#### 0x140ca6220
Call 0x140ca62fb (0, 0x70, 0). Allocates 0x3f8 TZI object. Caller 0x140ca6530 enumerates `u"data/graphics/*.cfg"` (sub_1400c79a0) and calls it once per file. Request path comes from sub_140ca8960(result) (not read), so .cfg is INFERRED.

#### 0x141188cf0
`u".a7m"` -> `u".a7minfo"` (sub_1400525b0); call 0x141188e46 (arg5^1, 0x70, 0). The sync branch loads directly via sub_1411710e0.

#### 0x1411892f0
Loop replaces `u".a7t"` with `u".a7tinfo"`; object 0xc0 bytes, VMT vtable; call 0x14118949d ((arg5^1)+2, 0x70, 0).

#### 0x141c5d760
Call 0x141c5d7fc (0, 0x61, 3). Disasm: rbp = global pointer (`mov rbp,[rip+..]` at 0x141c5d77a), map at rbp+0x1e0, owner r8 = rsi = rbp+8 (BN showed null), ctx r14 = another global. Caller 0x141c46150. Type UNKNOWN.

#### 0x141db5130 / 0x141db5c30
Wildcard enumeration, map lookup `arg1[8]`, call 0x141db53b0 / 0x141db5eb0 (0, 0x69, 3). Callers 0x141e9b040 (`data/shaders/fx/` + `*.fx`, `data/shaders/include/` + `*.fxh`) and 0x141e97d00 (`include/` + `*.fxh`).

#### 0x141dbeb20
Call 0x141dbee79 (0, 0x70, 0). Caller 0x141c63b60 only wraps a `char*` arg3 into a string; it does not show the extension. Type UNKNOWN.

#### 0x141dcfb40 / 0x141dde030
`u"%ls%d/%d%s%d%s"` + `u".ctt"`, call 0x141dcfcbe (0, 0x70, 1). `u"%ls%d/%d%s%d.tmc"`, call 0x141dde150 (0, 0x70, 0).

#### 0x141e51500 / 0x141e7e190
Same template: normalise path, map lookup, pooled object, request. Calls 0x141e51a7c and 0x141e7e6aa, both (0, 0x60, 0). Callers 0x14f915650 (obfuscated, compares "Line") and 0x141c8b9f0 (`arg1[8] = sub_141e7e190(arg1, &arg1[3])`). Type UNKNOWN.

#### 0x141e55bb0
`u"data/config/engine/unit_scales/unit_scales.xml"`, call 0x141e55ca6 (0, 0xd, 3).

#### 0x141e7acc0
`u"data/shaders/fx/*.fx"`, call 0x141e7b592 (0, 0x71, 3).

#### 0x141e7ee70 / 0x141e7fa10 / 0x141e7f6f0 / 0x141e92a90
0x141e7ee70: path sub_141e7ec80(name, LOD) replaces `u"_lod0."`; call 0x141e7f039 (LOD+1, arg3|0x60, 0).
0x141e7fa10: pooled 0xf0 objects (pool at +0x70). When arg4==0 and flag +0x110 was set, it queues (path, object) in vector +0xb8/+0xc0. Otherwise call 0x141e800dc (1, arg4|0x60, arg4?3:0). Callers 0x141cb5ff0 (`+0x88 = sub_141e7fa10(0, +0x68, 1, 0)`), 0x141cb6a60, 0x141e80f90.
0x141e7f6f0 pops that queue: call 0x141e7f783 (1, 0x60, 0).
0x141e92a90: same 5-slot LOD scan, call 0x141e92d06 (r9d = ebx+2, flags r12d|0x60, mode r12?3:0).
None of these show an extension. Mesh is INFERRED from `_lodN` only.

#### 0x141e80440
Call 0x141e809ec (2, 0x70, 0). Only caller 0x14f9c75a0 is in the obfuscated region. Type UNKNOWN.

#### 0x141e84d10 / 0x141e85590 / 0x141f312f0
0x141e85590 enumerates `u"data/config/engine/posteffects/*.pfx"`, creates `.?AVBABN` per id (sub_141e84ef0). Call 0x141e8582f (0, 0x60, 0).
0x141e84d10 call 0x141e84e3f (0, 0xd, 3) on sub_141e85380(id). 0x141f312f0 call 0x141f31368 (0, 0xd, 3) and registers sub_141e84ef0(path).
.pfx for these two is INFERRED: they share the id function, and I found no extension in them.

#### 0x141e8ee40
`u"data\\shaders\\fx\\prop_visibility.fx"` (sub_141e9b9b0); call 0x141e8f7e0 (0, 0xd, 3) with ctx `data_` global. That request is not shown to load the .fx.

#### 0x141e98f90
Call 0x141e99299 (1, 0x72, 0). No direct callers (vtable). Type UNKNOWN.

#### 0x141ee47e0
Map `arg1[0xb]` miss → sub_141ebdc40 render object; call 0x141ee4997 (0, 0x60, 0). Caller 0x141e438b0 passes a wide string at record+0xc94 (records 0xfb8 bytes, pool in +0x10..+0x40). Caller 0x141ee4120 not read. Type UNKNOWN.

#### 0x141f78140
Wrapper: `sub_141f78490(arg1, path, arg3, arg4, arg5, arg6|0x60, (arg6&1)?3:arg7)`.

#### 0x141fbefc0
State `+0x68` in {1,4}; call 0x141fbf022 (0, 0xd, 3). No direct callers. Type UNKNOWN.

#### 0x14203b760 / 0x1421a1c6a
Call 0x14203b7d4 (0, 0x70, 0) on rdi+0xb8, rdi = `+0x15f8`. BN lists 0x1421a1c6a as a caller at the same callsite 0x14203b7d4. 0x1421a1c6a has register/stack-only arguments, which shows it is a mis-split block. The real enclosing function is 0x14203b760. Callers 0x1400df2d0 and 0x140a67a90 (not read).

#### 0x142046dc0 / 0x1420470c0 / 0x142048260
One object family (path at +0xd8, second string at +0xf8).
0x142046dc0 fills both strings via sub_142039e80/ef0. These look up an asset by id (vfunc +0x18), then property 0x398 (sub_142033a90), and take the strings at +0x20/+0x18. Call 0x142047084 (3, 0x70, 0).
0x1420470c0: call 0x14204735a (2, 0x70, 2).
0x142048260: CRC64 (table data_1451fac20), call 0x1420484dc (1, 0x70, 0).
Callers of 0x142046dc0: 0x140a69160 (logs "DataUnloadEvent") and 0x142047430 (queue pump).
The file type is not named in the code. "Asset-defined file" is INFERRED from property 0x398.

#### 0x142533110
Asset GUID 0x7a1ec (500204) → sub_14201ed90 → char* at +0x128 → wide path (sub_142428c60). Call 0x1425331d3 (0, 0x60, 0). No direct callers. Type UNKNOWN (asset 500204 not checked against game data).

#### 0x14277a430
Call 0x14277a7da (0, 0x60, 0). No direct callers. Type UNKNOWN.

#### 0x14427ca20
Call 0x14427cef5 (0, 0x70, 0). Caller 0x14427dae0 passes the path at arg1+0x78. Type UNKNOWN.

## 3. Island files (`.a7t`/`.a7tinfo`, `.a7m`/`.a7minfo`, `_gamedata` pages): how the engine picks, loads and places an island

Anno 1800 only (Anno1800.exe, Binary Ninja view_1), decoded 2026-12-01 by Claude. Evidence labels: **PROVEN** (exe code
read, address given), **INFERRED** (what suggests it), **UNKNOWN**, **NOT PRESENT**. Viewer status: **EXACT / CLOSE /
APPROXIMATE / MISSING**. Engine class names come from the exe's own log/profiler strings (`rdgs::CMapGenerator::...`).

### Stage table

| # | Stage | Engine location | Inputs → outputs | Runs | Evidence | Viewer |
|---|---|---|---|---|---|---|
| 1 | Session map template | `.a7t` → `.a7tinfo` swap `0x1411892f0`; MapTemplate assets (`TemplateFilename`, `EnlargedTemplateFilename`, `TemplateRegion`) | session asset → `.a7tinfo` elements (`Position`, `MapFilePath`, `Rotation90`, `IslandLabel`, `RandomIslandConfig`, `MineSlotMapping`, `FertilityGuids`) | session creation | PROVEN (swap); element reading INFERRED from shipped data | CLOSE: `SessionDayTime` reads the templates for roles, placement and region; the viewer opens one island and does not run the generator |
| 2 | Island database: random pool | `sub_141188490` iterates the assets of template id `0x1c7` (RandomIsland) | `RandomIsland/FilePath` (UTF-16; a path holding `\|` is cut there) → exists check `sub_140080500` → config `sub_141179780` → MapInfo load | session creation (waits while the async DB state `+0x118` is not 3) | PROVEN | not run (no session); its fields drive File > Island versions |
| 3 | Pool config from the asset | `sub_141179780` | RandomIsland property (`sub_1423583b0` reader: `+0x10` FilePath, `+0x18` IslandRegion mask, `+0x1c` IslandDifficulty mask, `+0x20` IslandType mask, `+0x24` ThirdPartyParticipant, `+0x28` IslandBaseName, `+0x30` IslandSubRegion, `+0x34` ForcedRotation, `+0x36` AvoidIslandMoving, `+0x38` AllowedGameType, `+0x40` AllowedIslandTemplateLabel) → record `+0x60..+0x78` masks, `+0x80` base name, `+0xa0` template label (`sub_14116fdf0`) | per pool island | PROVEN | EXACT for the base name (below) |
| 4 | **Island base name** | `sub_141179780` | `IslandBaseName` when not empty, else the asset `Standard/Name` (`sub_141ffa5b0` → `+0x18`) cut before the first `"_river"` (`lea rdx` at `0x1411798c2`, find at `0x141179908`, kept only when the position is > 0: `test edi,edi / jle` at `0x14117991a`) | per pool island | PROVEN | EXACT: `SessionDayTime.ReadRandomIsland`, the `"_river"` text read from the exe at run time (`EngineConstant.LeaString`) |
| 5 | Enum tables | `0x14519ced0` IslandRegion (8), `0x1452d0ff0` IslandDifficulty (2), `0x1452d11e8` IslandType (6) | names → bit index | reader | PROVEN: `Meta, Moderate, Colony01, Arctic, Africa, Mod1, Mod2, Mod3` / `Normal, Hard` / `Normal, Starter, Decoration, ThirdParty, PirateIsland, CliffIsland` | shown as shipped text, not re-encoded |
| 6 | MapInfo (`.a7minfo`) load | `sub_141188cf0`: record `0x118` bytes (`sub_1411707a0`); sync `sub_1411710e0` (`.a7m` → `.a7minfo`, `sub_1400525b0`) or async request `sub_141f78490(.., arg5^1, 0x70, 0)` | `.a7m` path → MapInfo record (ActiveMapRect at `+0x50..+0x5c`) | per island | PROVEN | EXACT: `IslandCatalog.Read` uses the same `.a7m` → `.a7minfo` rule |
| 7 | Registration | `sub_141188fe0` | path map `db+0xa0` (insert only when the path is new: a second registration never replaces the first); pools by IslandType bit: Decoration → list `db+0x68`; ThirdParty → map `db+0x80` by participant (`+0x74`); PirateIsland → map `db+0x90` by participant; else → map `db+0x48` by size class `sub_1411713e0` (ActiveMapRect width/height against the 3 entries of asset `0x2f7`) | per island | PROVEN | not run |
| 8 | Template-file islands | `sub_14118a280` (lookup by path, else MapInfo load with base name `"pre_placed"`) | `MapFilePath` → record | session creation | PROVEN | the viewer opens such an island by its own record |
| 9 | Distribution order | `rdgs::CMapGenerator::DistributeIslands` `sub_14117c6f0` | template elements: fixed islands first (participant filter, "Added Island already placed in template"); starter slots beyond the allowed count turn normal; explicit islands `sub_14117d9c0`; random normal slots `sub_14117e400(.., 0)`; slot types 4 and 3 `sub_14117ebd0`; leftovers `sub_14117e400(.., 1)` | session creation | PROVEN (calls and order); slot-type names INFERRED | MISSING (no session generation in the viewer) |
| 10 | Random pick per slot | `sub_14117f590` | pool by slot size; drop candidates whose base name is already placed (set `+0x1438`); keep those matching slot type `+0x6c`, region `+0x60`, sub-region `+0x64`, game type `+0x70`, template label (`+0xa0`, slot label cut after its last `#`); difficulty `+0x68` → main pool, else "other difficulty" pool; already-placed records → "duplicate pool"; pick main, else other-difficulty, else duplicate, uniformly by `GetRandom` `sub_1411804a0` | per slot | PROVEN | MISSING (the viewer lists versions; it does not pick) |
| 11 | Add to slot | `rdgs::CMapGenerator::AddIsland` `sub_1411806f0` | rotation = template `Rotation90` 1..4 → 0..3, else `GetRandom(0,3)`; position from the slot; base name inserted in `+0x1438`, record in `+0x13b8` | per placed island | PROVEN | CLOSE: the session placement (`SessionDayTime.PlacementOf`) is read for fixed elements; rotation setter NOT FOUND for the island matrix |
| 12 | Island bundle | `.a7m` members `gamedata.data`, `rd3d.data` | FileDB documents | island load | PROVEN in earlier work (`GameLoader`) | EXACT path |
| 13 | Terrain pages | `FUN_141177b00`: `<bundle folder>/_gamedata/<bundle name>/`; `.ctt` `0x141dcfb40` (`%ls%d/%d%s%d%s`), `.tmc` `0x141dde030` | page folder → mesh/height pages | streaming | PROVEN | EXACT after 2026-12-01: `GameIsland.OpenCore` uses only this folder (the old all-pack fallback is removed; all 301 shipped islands have their pages there) |
| 14 | Placed objects | island `gamedata.data` placements → `assets.xml`; `Mesh/InitialVisibility`, `Mesh/OnlyVisibleInEditor` (`0x1422b25a0`) | object set of the record | island load | PROVEN | EXACT reader; the island stage (Options > Island stage) chooses what is drawn |
| 15 | Mine slots, fertilities, deco islands | `DistributeFertilitiesV2`, mine-slot randomization ("Island {}: Replace MineSlot Object ID {} with Mine GUID {}"), `DistributeDecorationIslands` | template `MineSlotMapping` / `FertilityGuids` → per-session mines and fertilities | session creation | PROVEN (strings + functions named); internals UNKNOWN | MISSING: the viewer shows the record's own mine slots, not the session's chosen mines |

### What this means for versions

- A **version** is a pool island that shares the engine base name (stage 4) with another: 42 groups in the shipped
  `assets.xml` (`<island>` + `<island>_river_01`), plus `scenario03_m_01` found only by folder (no RandomIsland asset links it).
- Stage 10 never places two islands with the same base name in one session, so a session holds one version of each
  island. Which one depends on the slot and the game settings (region, type, game type, difficulty, template label),
  then on `GetRandom`.
- **Nothing overwrites**: each version is its own `.a7m`, `.a7minfo` and `_gamedata/<own name>/` page folder; the
  registration (stage 7) keeps the first record for a path; the viewer opens a record by its exact path
  (`IslandCatalog.Find` matches the whole name) and its pages by stage 13 only.
- Template-file islands (all campaign islands) carry the base name `"pre_placed"` and are never chosen at random.

### Open

- Slot type numbering in stage 9 (values 1, 3, 4) against IslandType: INFERRED from the pool routing, not traced to the
  `.a7tinfo` reader.
- The meaning of `arg3+0x0c/0x0e/0x10/0x18` in stage 10 (session settings: region, sub-region, difficulty, game type):
  INFERRED from the bit widths (8, 2, 2, 3) matching the enum tables.
- Rotation matrix setter for the placed island (stage 11): NOT FOUND (see ANNO1800-WATER-ENGINE-MAP.md).

### How the engine organizes islands (2026-12-01, PROVEN unless marked)

- **MapInfo record** (`sub_141170980`, the `.a7minfo` reader; path rule `sub_1411710e0`: every `.a7m` in the path becomes
  `.a7minfo`, and a path without `.a7m` reads `<path>mapinfo.info`): `MapSize` +0x20 (valid only when both > 0),
  `DefaultSessionGUID` +0x28, `ActiveMapGrid` +0x30, `ActiveMapRect` +0x50 (x0, y0, x1, y1), `ObjectMetaInfo` +0xc0,
  `Version` +0x100.
- **Size class** (`sub_1411713e0`): asset 2002538 `MapGenerator/IslandSizes` (shipped Small 192, Medium 272, Large 384,
  MaxWidth/MaxHeight); the first of the three entries whose MaxWidth/MaxHeight hold the ActiveMapRect width (x1 - x0) and
  height (y1 - y0); none, or no asset: class 2. Random pools are keyed by it (`sub_141188fe0`).
- **Viewer** (`SessionDayTime.EngineGroup`, File > Open Island and the picker): pool island = `IslandRegion · size class ·
  IslandType`; template-placed island = the template's `TemplateRegion · template`. A MapTemplate asset without a region
  takes `properties.xml` `DefaultValues/MapTemplate/TemplateRegion` (`Meta`; the prologue and benchmark templates), the
  asset/template/default merge order being INFERRED as for `Mesh/InitialVisibility`. The pack/name-prefix grouping
  (audit VR-10) is removed. On the installed game all 301 records get a group; `scenario03_m_01` is named by no
  RandomIsland asset and no template (its `_river_01` version is the one a scenario template places).
- **Asset inheritance for RandomIsland**: `BaseAssetGUID X` = a new asset starting from X's values (own GUID and Name);
  `ScenarioBaseAssetGUID X` = asset X itself with the stated values replaced, inside that pack only. Example: the eoy21
  pack points asset 140786 (`colony01_d_01`, Colony01 Decoration) at `colony01_dggj_02.a7m`, so that file is a version of
  `colony01_d_01`; `colony01_dggj_03..11` inherit region/type/difficulty from 140786 but keep their own names. The
  reader keeps scenario overrides in a per-pack overlay, so a pack never changes the main game's record.

### Placed objects: graphic, skin, position, orientation (2026-12-01)

- **Graphic file** (`sub_140ca60e0`, PROVEN; callers pass the GUID and a packed skin-index/variation pair, e.g.
  `sub_140b2bc10` with `[obj+0xa0]`): no `Object` property (id `0x159`, getter `sub_14200fb90`) -> another property's
  single filename (`sub_142010d90` +0x18, not decoded); skin index > 0 -> skin GUID = `Object/Skins/SkinList` entry
  (`sub_140ab28d0`: index 0 = own GUID, n = list[n-1]) -> that `Skin` asset's `SkinVariations[variation]`, nothing when the
  variation is not below their count; skin index 0 -> `Object/Variations[variation]` below the count, else
  `[variation % count]`, the variation unsigned 32-bit. The island object reader (`sub_140c102a0`) reads `Variation` (+0x38)
  and turns `SkinGuid` into the 1-based SkinList position (`sub_140ab30a0`; not in the list -> 0 and the default
  variations). Viewer: `IslandAssetIndex.ResolveGraphic` (EXACT for the rule; skin asset records are read with the placed
  GUIDs). Audit VR-11 resolved; the former "SkinGuid selection is not resolved" gap is closed.
- **Object property layout** (`sub_1422fe460` reader, `sub_1422fe370` copy): `Type` +0x10 (7 names at `0x1452c50e8`),
  `Variations` +0x18 (Item/Filename, VectorElement/InheritedIndex), `Skins` -> +0x48 list, then AssignDefaultParticipant,
  DefaultParticipant, AddToObjectGroups, AddToEditorObjectGrid, PlacableInEditor, SelectableInEditor,
  IgnoreForMinimapGeneration, LoadFromDemoSavegame, LoadFromDemoMap.
- **Position**: on island load (`sub_140c102a0`) the object's `Position` goes through the island transform (`sub_14072b8a0`);
  an asset with the `Collectable` property (id `0x17b`, getter `sub_142011d90`, class vtable `0x1452a8cf8`) first has x and z
  set to `floorf(v) + [0x14550d700]` (0.5; `addss` at 0x140c10c16 / 0x140c10c2f). Viewer: applied in
  `IslandPlacementAssets` (constant read from the exe), the property found on the asset's own Values or its template's
  Properties (`AssetMeshVisibility.HasProperty`).
- **Direction**: read with default 0 and rotated by the island transform (`sub_14072bc00`), stored at object +0x4c.
- **Mesh component** (`sub_141067810`, load branch): `Scale` default 1.0; `Orientation`, when stated, is read into +0x30 and
  rotated by the island transform (`sub_14072bc40`). With no `Orientation` the component keeps its constructor value: the
  Mesh constructor `sub_1410640a0` copies the 16 bytes at `0x145e64e78` (identity 0, 0, 0, 1) into +0x30 and sets Scale
  +0x40 = 1.0. The render description `sub_1410663d0` takes position from the owner object (+0x40/+0x48), rotation from
  mesh +0x30 and scale from mesh +0x40; `Direction` does not enter the mesh rotation. Viewer: the missing-Orientation
  fallback is that constructor value read from the exe (instruction checked at 0x141064142); the former yaw-from-Direction
  rule is removed (audit AP-14). No other writer of mesh +0x30 was found on the load path (INFERRED complete).

### Campaign islands: versions and stages (2026-12-01)

_Merged from `docs/evidence/ANNO1800-CAMPAIGN-STAGES-2026-11-29.md` (that file had only this correction; the original 2026-11-29 note was removed in commit 1d7a117 and is wrong where this section disagrees)._

**No campaign island ships a second stage; the stages are inside each record.**

Checked against the shipped data (map templates decoded with `SequenceCore --archive-cat` + `--doc-text` /
`--doc-save-all`, island records with `--dump-island`, asset fields from `assets.xml`).

**The burnt island is not a later stage of Izabel's island.** `campaign_chapter03_colony01.a7tinfo` places both at
once, at different positions: `Campaign_SA_IzabelIsland` (pool `colony01_3rdparty05_01`) at **(832,752)** and
`Campaign_SA_IzabelBurntIsland` (`campaign_colony01_burnt_island_01`) at **(608,872)**. Section 2's "two stages of
the same story island" is wrong: they are two islands on the same map.

**Every campaign folder holds one island file.** The shipped index has 301 `.a7m` files in 258 folders; the 43
folders with two files are all `<island>` + `<island>_river_01` pool islands (42 linked by the asset field
`RandomIsland/IslandBaseName`, plus `scenario03_m_01`). No campaign island has a sibling file, and no campaign island
has a `RandomIsland` asset.

**Why the campaign islands look like "after the war".** That is how they are authored for the chapter start:

| island | objects | hidden at start (`Mesh/InitialVisibility 0`) | authored war look |
|---|---:|---|---|
| `campaign_moderate_player01_01` | 466 | 95: 24 interactive ruins (`CQO_Ruins*`), 41 collectables, `CO_Tunnel_Entrance01`, 28 mining work-area slots | each ruin placed twice at the same spot and variation: `CQO_RuinsA` (hidden, interactive) + `CQO_RuinsA_Fake` (shown); both use `data/graphics/campaign/buildings/destruction/destruction_0*.cfg`; 842 `tree_dead_ground_01` props |
| `campaign_moderate_enemy01_01` | 4,748 | 33: rioters, refugees + rowboats, `CQO_FamilyMausoleum`, 22 slots | 807 `burned_trees/*` props |
| `campaign_colony01_burnt_island_01` | 324 | 0 | 368 `burned_trees/*` props |
| `campaign_colony01_atoll_01` | 219 | 6 hostages (`CQO_Jornalero_Hostages*`) | — |
| `campaign_colony01_prosperity_01` | 260 | 18: refugees, 14 slots | — |
| `campaign_colony01_la_isla_01` | 218 | 12 slots | — |
| `campaign_moderate_pyrphorians01` | 47 | 0 | — |
| `campaign_colony01_prologue` / `_deco` | 426 / 22 | 0 / 0 | — |

Props (`rd3d.data` `PropGrid`: Index, Position, Rotation, Scale, Color, AdaptTerrainHeight, Flags) carry no
visibility or stage field, so burnt trees and dead trees are part of every stage. The quest pieces are the only
staged content: a quest shows them with `ActionSetObjectVisibility` (for example selecting `CQO_RuinsA` shows
GUIDs 101353 and 101709 after 12 s).

**Viewer:** every placement is now resolved; `Options > Island stage` (`--stage everything|quest|start`) chooses
whether the objects the game hides are drawn (default `quest`: quest objects drawn, editor-only objects such as the
`CampaignBuildBlocker` placeholder cubes hidden; `everything` hides nothing). `File > Island versions` lists
the files `IslandBaseName` links to the open island (base / river).

### Terrain: rd3d header, mesh levels and what the viewer reads (2026-12-01, BN view of Anno1800.exe)

**rd3d `Terrain` header** - `rd3d::CTerrainIsland::SerializeBinary` `sub_141dd6890` calls `sub_141c72510(island+0xa4)`,
which reads, in order (struct offset = island offset - 0xa4; default in brackets):

| island | field | | island | field |
|---|---|---|---|---|
| +0xa4 | GridWidth | | +0xd0 | PageSize |
| +0xa8 | GridHeight | | +0xd4 | TintPageSize |
| +0xac | NodeSize | | +0xd8 | MinMeshLevel |
| +0xb0 | UnitScale (float) | | +0xdc | MaxMeshLevel [8] |
| +0xb4/+0xb8 | MaterialMapWidth/Height | | +0xe0 | NodesPerMeshCluster |
| +0xbc | MaterialIDBlockSize [4] | | +0xe4 | UsingSplitImageHeightMaps (bool) |
| +0xc0/+0xc4 | TintMapWidth/Height | | +0xe8 | HeightPageBorderTexels |
| +0xc8/+0xcc | GritMapWidth/Height | | +0xf0 | Flags |

Then the same function reads MaterialSetFileName (default `data/config/engine/material_sets/terra_01.xml`),
MaterialIDs2, MaterialAlphas2, TintsMap, GritMap2, SlushMap, ActiveMap, Tints, GritMap, AllNormalMapLevels,
TintMapLevels, CoarseHeightMap (generated by ray-casting when absent). Constructor defaults: `sub_141dd5980`.

**Finest mesh level** - `CreateTerrainQuadNode` `sub_141de21d0` (0x141de2237..0x141de2253):
`min = (sub_141eb74d0() && island+0xe4 UsingSplitImageHeightMaps) ? 0 : island+0xd8 MinMeshLevel`, `max = island+0xdc`.
`sub_141eb74d0` = CEngineSettings `[0x1462bc5e8]+0x179` != 0 and bit 2 of terrain-scene `[0x1462bc758]+0xb8` clear.
`+0x179` is written by the Terrain option applier `0x14f8dd560` (byte 1 of the `+0x178` word: tier 2 = 0x101,
tier 1 = 1, tier 0 = 0), so only the top Terrain tier lowers the floor to 0. The writer of `+0xb8` bit 2 is NOT FOUND
(the one byte-scan hit, `and byte [rbx+0xb8], 0xfb` at 0x144315457, is in an unrelated parser).

**Terrain passes** - colour `sub_141c39550`: bucket 2 -> technique 2 `TerrainDefaultDetailed` (Patch4, hsTerrain /
dsTerrain, fractional_odd up to 5, displaced by `cNodeHeightMap` = the `.ctt` page), bucket 0 -> 0 `TerrainDefault`,
bucket 1 -> 1 `TerrainDefaultSimple`; pre-pass `sub_141de4180` (skipped when `[0x1462d7748]+0x310` bit 15):
bucket 2 -> 6 `TerrainNormalsDepthDetailed`, buckets 0/1 -> 5 `TerrainNormalsDepth`; reflection `sub_141c39500`:
3 -> 7, 4 -> 8; shadow `sub_141c39400`. Which nodes go to bucket 2 is decided inside `sub_141de21d0` - NOT FOUND yet.

**Mesh pages on `ggj_l_01`** (meshes/0..9 = 144, 36, 9, 4, 1, 1, 1, 1, 1, 1 pages): levels 0 and 1 carry no geometry
(`Meshes/map/None` Vertices(0)/Indices(0) in every chunk) but do carry `GroundObjects` (one object per entry: ID,
FileName, PositionsXZ, RotationsY, Coverages - e.g. level-0 page 3x9 has 136, all underwater_plant_06/07); level 2 is
the first with geometry (4 WS nodes) and fewer ground objects (page 1x1: 27 batches). Level 9 is empty.

**Page sets (normal island +0x4c0, tint +0x5a0)** - configured by `sub_14f991d50` / `sub_14f9930f0` through
`sub_141dceec0`: +0x48 GridWidth, +0x4c GridHeight, +0x50 NodeSize, +0x58 UnitScale, +0x5c page size (PageSize /
TintPageSize), +0x60 format 0x21 (BC1), +0x65 = load `.ctt` (normal set with UsingSplitImageHeightMaps) instead of
`.dds`, +0x68 border (normal) / 0; folders island +0x530 `/normalmaps/`, +0x610 `/tintmaps/` (`sub_141dd7c70`).
Level entries (0x50 B, +0xb8) = {width, height, ...}: w0 = GridWidth / page size, then `(w+1)>>1` until 0
(24/12/6/3/2/1 on a 384 WS island). `BaseTextureData` (`sub_141dd0700` -> +0x90) is BC1 width x height blocks.
Lookup `sub_141dcfe00(set, out, node, ...)`: need = ceil(max(GridW, GridH) / NodeSize / 2^L) for node level L; the first
level with width <= need is requested (`sub_141dcfb40`, .dds via `sub_141ebca50` or .ctt via `sub_141f78490`); an absent
page walks to the next coarser level; with none, `sub_141dcf890` returns the set's +0xd0 texture (INFERRED: built from
BaseTextureData) or the 1x1 coarsest page. Session switch `sub_141e97340` preloads both sets' coarsest page.
Node draw `sub_141de4da0`: cbTerrainNode +0xf0..+0xfc = tint page offset/scale/ready, texture node +0xa0; TintPageSize <= 1
disables the streamed tint. `Terrain/TintsMap` (BC1, TintMapWidth/4 blocks per row) is uploaded whole by `sub_141ddac20`
- staged in the terrain scene's `[0x1462bc758]+0x1c8` texture and region-copied into the island's own texture at island
+0x4a8 (vtable +0x138); its shader name `cTerrainTintTex` is INFERRED. On `ggj_l_01`: TintsMap is one repeated block
(`1084ef7b00000000`, the neutral tint), tint BaseTextureData is real (99,247 distinct blocks), normal BaseTextureData
is all zero.

**Map images** - the game builds only `<bundle>/_gamedata/<name>/gamemapimage.png` (`sub_141177b00`), for the UI
(`sub_142696c10`, `sub_14274e1d0`, `sub_1427ea7c0`); the exe names neither `mapimage` nor `activemapimage` (editor
output). The viewer reads all of them in full and parses their headers (`IslandSceneLoader.ReadAllMapImages`).
Mesh levels 0/1/2 carry the same 1,222 ground-object positions (1,373 / 711 / 407 entries: finer nodes re-batch them).

**Viewer (2026-12-01):** reads all three rasters in full (`TerrainIslandRasters`); binds TintsMap as cTerrainTintTex for
props and plants; builds one tint atlas per shipped tint level (that level + coarser fill + tint base fallback) and binds
per terrain node the atlas of its engine tint level (`EngineTintPageLevel`, node L<=4 -> 0, 5 -> 1, 6 -> 2, 7 -> 3,
8 -> 4, 9 -> 5 on `ggj_l_01`); decodes mesh levels below the built floor in full and checks their ground objects
against the built level; applies the engine floor (top Terrain tier + UsingSplitImageHeightMaps -> 0, else
MinMeshLevel; terrain-scene +0xb8 bit 2 taken as clear, placeholder) and MaxMeshLevel (exe default 8, 0x141c72b70).

**Viewer read audit (run of 2026-12-01, trace.tsv)** - read in full: rd3d.data, gamedata.data, .a7m/.a7me/.a7minfo,
every `.ctt` (307/106/33/9/4/1), every `.tmc` geometry level 2..9, tint level 0 (440/440); opened only for a geometry
check: `.tmc` levels 0/1 (their ground objects are NOT read - the viewer takes ground objects from its finest geometry
level only); partly read: tint levels 1..5 (28/126, 7/35, 1/9, 0/4, 0/1 - the viewer draws level 0 everywhere);
never read: `mapimage*`, `gamemapimage*`, `activemapimage*` (.png/.dds; UI map images, no 3D consumer traced).

## 4. Model LOD streaming (`.rdm` levels)

_Merged from `docs/anno1800/engine/ANNO1800-MODEL-LOD-STREAMING.md` on 2026-12-01; content unchanged except heading levels._

Anno 1800 only (Anno1800.exe, Binary Ninja view_3), decoded 2026-11-30 by Claude. From the file-type map
(`ANNO1800-FILE-TYPE-ENGINE-MAP.md`): `.rdm` = 23,856 files; the per-LOD request function is `0x141e7ee70`.

### The streamer `0x141e7ee70(manager, model, flags)` (PROVEN)

- The model object has 5 LOD slots at `model+0x30`, `0xA0` bytes each, and one "level exists" byte per level at
  `model+8+i`. It sets `model+0x350 = 4`, `model+0x351 = 0x100` on entry.
- Range: walking i = 4 down to 0, it tracks the finest (`ebx`) and coarsest (`r14d`) existing level and stops once
  `i <= [CEngineSettings+0x80]` (`mov rax,[0x1462bc5e8]; movsxd r8,[rax+0x80]`) and a level was found. So every existing
  level from the coarsest down to the settings floor is loaded; nothing finer than the floor.
- Levels outside the range are released (`sub_141ed3c50`, slot flag `|= 1`). Each level inside it that is not loaded yet
  is requested: path from `sub_141e7ec80(model->vfunc+8(), level)` (the `_lod0.` -> `_lodN.` rule), then
  `sub_141f78490(0, path, manager+8, kind = level + 1, slot, flags | 0x60, mode)`.

### The floor: the Object option (PROVEN)

`CEngineSettings` (`[0x1462bc5e8]`, ctor `0x141c34cd0`) `+0x74` is option index 10 of the name table `0x145f046a0`,
the string `"Object"` (0x1450ea090). Its applier `0x14f8da980` writes:

| Object option | +0x80 finest streamed LOD | +0x88 | +0x8c |
|---|---|---|---|
| 0 | 2 (`0x1526a9f1c ^ 0x3149df8b`) | 50 | 3.0 |
| 1 | 1 (`0x1526a9f14 ^ 0xd3c14929`) | 60 (`0x1526a9f18 ^ 0x4d57412c`) | 2.5 |
| 2 | 0 | 70 (`0x1526a9f10 ^ 0xffac0f0e`) | 1.8 |
| 3 | 0 | 85 (`0x1526a9f0c ^ 0xffffffaa`) | 1.4 |
| other | 0 | 100 | 1.0 |

With no engine.ini preset the ctor leaves the option at `0x7fffffff`, so the default branch applies (floor 0).
The consumers of +0x88 and +0x8c are NOT traced.

### Viewer

`Dx12Viewer.Props.cs`: the distance rule (`0x141e50380`, ladder at settings+0xD4) picks a level, then it is clamped to
`ObjectQuality.FinestStreamedLevel` (this floor) before `PropLod.NearestShipped`. Status CLOSE: the clamp is the
engine's; which loaded level the draw takes when the distance level is not loaded yet (streaming latency) is not modelled.

## 5. Prop document loaders (`.prp` / `.brp`)

_Merged from `docs/anno1800/engine/ANNO1800-PROP-DOCUMENT-LOADERS.md` on 2026-12-01; content unchanged except heading levels._

Anno 1800 only (Anno1800.exe, Binary Ninja view_3 + Ghidra `ghproj_anim`), decoded 2026-11-30 by Claude.

### Request (PROVEN)

- `0x141ddf610` walks the prop entries (stride 0x70) and calls the prop resolver `0x141e91ed0` with each entry's file
  name at `+8`, whatever its extension.
- `0x141e91ed0`: normalises the path, looks it up in the map at `+0xa8`; on a miss takes a prop object from the pool
  `sub_141f1cbd0(arg1+0x50)` (init `sub_141f06470`), then requests into that one object:
  - kind 0: the name as declared (`sub_141f78490(…, kind 0, obj, 0x60, 0)`);
  - kind 1: a copy with every `.prp` replaced by `.brp` (`u".prp"` 0x1451127f0 -> `u".brp"` 0x145202a88), same flags.
  A name that is already `.brp` is requested twice as `.brp` (nothing to replace).

### Parsers (PROVEN)

| function | input | reads | evidence |
|---|---|---|---|
| `0x141f04220` -> `0x141f05280` | text document | root `Prop`, then `MeshFileName` (0x145210458), materials, ... | the mode flag is set to 0 right before `if (flag) 0x14008c420 else 0x14008c860`, so it always takes the text parser; no `Prop` root -> `obj+0x20 |= 1`, returns 0 |
| `0x141f044d0` -> `0x141f05d00` | binary FileDB | `ProbeGrid` (0x1451ebc38), `LowPolyData` (0x1451ebc88) | the only code referencing both tags besides `0x141cc6140` (and `0x141cf1df0` for ProbeGrid) |
| `0x141f04df0` | - | writes a `Prop` document (serializer, editor/export side) | calls both parsers' counterparts; emits `Prop`, `</>\r\n` |

Shipped data: `tree_moderate_06_var1.prp` is text (`<Prop><Type>Plant</><MeshFileName>…_lod0.rdm</>…`);
`tree_moderate_06_var1.brp` is FileDB with only `Prop/ProbeGrid` (12 occlusion cells) and `Prop/LowPolyData`
(240 B vertices, 36 B indices, texture set, material).

### Consequence for a prop declared as `.brp` (INFERRED)

`moderate_3rdparty06_01`'s PropGrid declares `tree_moderate_06_var1.brp`. Kind 0 hands the binary `.brp` to the text
loader: no `Prop` root is found by the text tokenizer `0x14008c860` (it shows no binary detection in its first 50
lines), the object gets error bit `+0x20`, and no `MeshFileName` is read, so **no display mesh**. Kind 1 parses the
same `.brp` as FileDB: probes and the distance low-poly model only. INFERRED because the tokenizer's handling of binary
input was not followed to its end; the next check is a frame of that island in the game.

The viewer matches this today: the 6 instances are not drawn and are reported (`RO-PROP-DESCRIPTOR-RULE`); the former
viewer rule that opened the same-stem `.prp` was removed (commit `6f1ea83`). Not modelled: the `LowPolyData` distance
model for such a prop.

## 6. Decode order (from this map)

1. The 35 load-request functions marked NOT decoded: decompile each, record the resource type it loads (its extension, name rule, companion requests, fallback), most-files first.
2. Extensions with many files but no load-request link (`.wem`, `.ctt`, `.tmc`, `.rdm`, `.fc`, `.rdp`, `.data`): follow their referencing functions to the loader.
3. Data reference chain: which shipped document names each file, read by which engine reader.
4. Callers of the archive open path, to catch files no string or document names.

### Reader backlog (from the scene dependency audit)

_Merged from `work/engine/ANNO1800-READER-BACKLOG.md` on 2026-12-01; content unchanged except heading levels._

Source: run `b1eb7c0e` (campaign_colony01_prosperity_01), `dependencies.tsv` in the run folder - every file every
placed object / particle config declares, judged by the run's full trace (direct archive reads traced since a8dd2e1;
inspector/audit reads excluded since 2130f19). 1,126 declared files.

| Verdict | Count | Group | Next step |
|---|---|---|---|
| NEVER REQUESTED .rdm | 234 | alternative animation clips of units/buildings (foreman idle/talk/walk, resident cheer/buy/dance, crane work) | animation selection decode (agent, docs/anno1800/engine/ANNO1800-ANIMATION-SELECTION.md) - then mark clips the current state does not need as "not needed in this state" |
| NOT LOADED .psd | 11 | `*_mask.psd` night-glow / dye masks: ShaderID 8 parts with NIGHT_GLOW_ENABLED find "no shipped variant" and fall back to the generic prop shader | find why the model_pbr variant lookup misses that define set |
| NEVER REQUESTED .psd | 12 | `*_height.psd` parallax height maps (HEIGHT_MAP_ENABLED / PARALLAX) | parallax path not implemented |
| NOT LOADED .rdm | 11 | harbor crane / building work+idle clips, 1x1 ground decal mesh | animation decode; ground decal: placement path |
| NEVER REQUESTED .rdm (props) | 2 | bucket_potato_01_lod0.rdm (4 objects), decal_grass_single_01.rdm (24) | trace why their .prp is never instanced |
| NEVER REQUESTED .rdp | 4 | riot_torch, firefighter spray - gameplay-state effects | expected in a still scene |
| NOT LOADED .prp | 2 | - | check |
| FAILED .psd | 1 | - | check |

Other open items found this session:
- Object Info window keeps the process alive after the main window closes (thread is IsBackground = true; cause not found).
- ObjectConfigInspector ANIMATION note says "pose composition blocked on inverse-bind" - stale (model_pbr plays clips).
