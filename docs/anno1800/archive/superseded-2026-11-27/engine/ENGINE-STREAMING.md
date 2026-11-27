# Engine streaming: island pages, the `.rdm` reader, and the prop draw path

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Read-only reverse engineering of the shipped `Anno1800.exe`
(`C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\Bin\Win64\Anno1800.exe`,
430,808,600 B, image base `0x140000000`). Nothing in `src\` was modified.

Every claim below is an address plus the line that proves it. Where a statement is inferred
it is marked **(inferred)**. Section 7 is the explicit UNKNOWN list.

Method, in the order actually used:

1. Corpus greps (`corpus\named.c`, `renderer.c`) — these found the named `rd3d::` functions but
   not the page or `.rdm` code, which has no log strings.
2. Raw byte scans of the exe: ASCII strings, **UTF-16LE strings** (most engine strings are
   `wchar_t`, which is why `strings` and the ASCII scan miss them), and immediates.
3. PyGhidra session on a private project copy (`ghproj_stream`), used for `xref`, `decomp`,
   `disasm`, `hex`, `vtable`, and `corpus range` dumps.

The break came from the UTF-16 scan: `L"/meshes/"`, `L"%ls%d/%d%s%d.tmc"`, `L".brp"`, `L".ctt"`.
The ASCII scan of the same file finds none of them.

---

## 0. Address index

| address | what it is | how proven |
|---|---|---|
| `0x141dbeb20` | `rd3d::CSession::LoadIsland` — creates and queues the island load | log string, corpus |
| `0x141dbdec0` | `rd3d::CSession::ProcessResource` | log string, corpus |
| `0x141dbf970` | `rd3d::CSession::DoFinalizeLoading` — requests the `.ctt` pages | log string + call sites |
| `0x141f78490` | `LoadResource(path, obj, owner, type, fill, priority, flags)` — submit, may load inline | ends in `rdsdk::CResourceHandler::LoadResourceDirectImpl` |
| `0x141f781d0` | async submit with de-duplication by path + priority | tree search on `param_5` priority |
| `0x141dd7c70` | sets `L"/normalmaps/"`, `L"/tintmaps/"`, then requests all mesh pages | string refs |
| `0x141ddcd00` | request every mesh page of every *required* level | `L"%ls%d/%d%s%d.tmc"` |
| `0x141dde030` | request one `.tmc` page (3-in-flight gate) | path build, owner + page fill record, counter `+0x3088` |
| `0x141ddced0` | page slot lookup `grid[level][y*w + x]` | index arithmetic |
| `0x141ddda30` | page record allocation + `size²` chunk grid | `0x60`-byte chunks |
| `0x141dde190` | release page record (evict primitive) | frees chunks, returns to free list |
| `0x141dcfb40` | request one `.ctt` page (one per 2 ticks) | `L"%ls%d/%d%s%d%s"` + `L".ctt"` |
| `0x141f79ac0` | resource callback owner dispatch | `owner->vtable[+0x28]` at `0x141f79b7e` |
| `0x141ddcbe0` | `.tmc` page completion callback | validates resource, parses FileDB footer |
| `0x141ddbe80` | select `Meshes` from a page FileDB | delegates its `map` data reader |
| `0x141e14700` | read the page's `map` records | FileDB chunk selection and record-count build |
| `0x141ddc310` | cache insert / LRU touch, adds page bytes to the counter | `+0x24 +=` |
| `0x141ddc430` | cache evict: subtract bytes, unlink LRU, free | `+0x24 -=` |
| `0x141ddc1a0` | page byte size (sum of chunk buffers) | vector extents |
| `0x14f9937f0` | **the residency rule**: 80 MiB budget, LRU walk, LOD-aware skip | `.text1` |
| `0x144287560` | **the `.rdm` reader** (byte-wise magic check) | `'R'`,`'D'`,`'M'` compares |
| `0x144287460` | `.rdm` parse entry (copies the buffer, calls the reader) | call + free |
| `0x144288360` | `.rdm` **writer** (proves the container framing) | `*puVar2 = 0x14d4452` |
| `0x141cd8a30` | `.rdm` → mesh: parse, bounds, 0.7 cull, `CLowPolyData::Add` per instance | call sites |
| `0x141cd9050` | `rd3d::CLowPolyData::Add` | named |
| `0x141df4470` | `rd3d::OptimizeProps` — merges props sharing mesh + material | named |
| `0x141e91ed0` | prop load: queues `.prp` (type 0) **and** `.brp` (type 1) | `L".prp"`→`L".brp"` replace |
| `0x141e913d0` | prop job dispatch on `job+0x50` | `0`, `1`, `>1` branches |

---

## 1. Island page streaming

### 1.1 What a page is

The engine builds page paths from two wide format strings. Both are ASCII-invisible:

```
0x145201d38  L"%ls%d/%d%s%d.tmc"      (prefix, level, x, L"x", y)      -> mesh page
0x145201d60  L"/meshes/"                                                -> mesh prefix
0x1452018d8  L"%ls%d/%d%s%d%s"        (…, y, extension)                -> height page
0x1452018e4  L"x"                                                       -> the separator
```

`0x1452018e4` holds `78 00` — the wide literal `L"x"` — so the file name is `<x>x<y>`. With the
`/meshes/` prefix the path is `/meshes/<level>/<x>x<y>.tmc`, which is exactly the shipped
`…/meshes/0/0x0.tmc` recorded in `docs/anno1800/island/ISLAND-PAGES.md`. The `.ctt` variant passes `L".ctt"` as
the last argument, giving `…/normalmaps/<level>/<x>x<y>.ctt`.

A page is a square grid of chunks. The side is read from the island at `+0xe0`, in the demand
path that converts a global cell id into a page coordinate:

```
0x141de21d0:  …/(ulonglong)*(uint *)(lVar22 + 0xe0)    // global cell x -> page x
```

and `0x141ddda30` allocates `size*size` chunk records of `0x60` bytes each
(`uStack_64 = uVar17 * uVar17`, `puVar5 = puVar4 + 9` in the pool replenish = 9 qwords), where
`size` is that same `island + 0xe0` value (`uVar17 = *(uint *)(*(longlong *)(param_1 + 0x40) + 0xe0)`).
The shipped mesh pages declare a 32×32 `map` (`ISLAND-PAGES.md` §2), so `island + 0xe0` is 32 for
those islands **(inferred from that match; the field was not read live)**.

Page record layout, from `0x141ddda30` and `0x141dde190`:

| off | type | meaning | proven by |
|---:|---|---|---|
| `+0x00` | ptr | owning island | `*plVar12 = param_1` |
| `+0x08` | u8 | **pending** flag (1 = requested, not yet parsed) | set in `0x141dde030`, cleared in `0x14f9937f0` |
| `+0x0C` | i32 | page x | `*(int *)((longlong)plVar12 + 0xc) = param_2` |
| `+0x10` | i32 | page y | `*(int *)(plVar12 + 2) = param_3` |
| `+0x14` | u32 | level | `*(uint *)((longlong)plVar12 + 0x14) = param_4` |
| `+0x18` | u32 | chunks in x | `*puVar9 = uVar17` |
| `+0x1C` | u32 | chunks in y | `puVar9[1] = uVar17` |
| `+0x20` | u32 | chunk count (`size²`) | `puVar9[2] = uStack_64` |
| `+0x28` | ptr | chunk array (`0x60` B each) | `puVar9 + 4` |
| `+0x40` | u8 | **in cache** flag | `0x141ddc310` / `0x141ddc430` |

The record is allocated from a free list of `0x48`-byte blocks (`puVar5 = puVar4 + 9`).

### 1.2 Who queues an island

`rd3d::CSession::LoadIsland` @ `0x141dbeb20` does not read a page. It builds one resource
request and hands it to the resource handler:

```c
puVar5 = FUN_1443d5968(0x118);          // request object
*puVar5 = &PTR_FUN_1451fa770;           // its vtable
uStack_78 = FUN_1443d5968(0x6b8);       // island terrain object
uVar4 = FUN_141dd5980(uStack_78, *(longlong *)(param_1 + 0x80));
puVar5[0x1f] = uVar4;
...
FUN_141f78490(DAT_1462da2d8, path, param_1, 0, puVar5, 0x70, 0);   // priority 0x70
```

`FUN_141dd5980` @ `0x141dd5980` constructs the `0x6b8` object and stores the debug name
`"CTerrainMeshClusterTree"` (`FUN_14004f460(puVar1,"CTerrainMeshClusterTree",0x17)`), so the
island's terrain mesh container is a *cluster tree* **(inferred from that name string)**.

The request object is pushed onto the session's vector at `+0xe0`
(`puVar6 = *(undefined8 **)(param_1 + 0xe8); … *(longlong *)(param_1 + 0xe8) += 8;`).
`DoFinalizeLoading` iterates a *different* vector, at `+0xf8 .. +0x100`, whose elements hold the
terrain object at `+0xf8`, and frees it:

```c
lVar2 = *(longlong *)(lVar3 + 0xf8);
FUN_141dd5d20(lVar2); thunk_FUN_1443e9800(lVar2,0x6b8);   // 0x6b8 = the island terrain object
```

`0x141f78490` is the resource handler's `LoadResource`. It either loads inline
(`rdsdk__CResourceHandler__LoadResourceDirectImpl(uVar12, pppuVar10)` at the end of the
function) or takes the queue path; the queued variant is `0x141f781d0`, which searches a tree
keyed by the path and **reuses the queued request when the stored priority is `<=` the new one**,
allocating a second job for the same path otherwise:

```c
if ((*(int *)(puVar8 + 4) == 0) && ((ulonglong)puVar8[5] < param_5)) { … }   // tree walk, 0x141f781d0
...
if (((*(char *)((longlong)puVar3 + 0x19) == '\0') && (*(int *)(puVar3 + 4) == 0)) &&
   ((ulonglong)puVar3[5] <= param_5 && (puVar3 != puVar9))) { lVar7 = puVar3[6]; bVar2 = true; }
...
*(longlong **)(lVar7 + 0x48) = param_3;   // owner
*(undefined4 *)(lVar7 + 0x50) = 0;        // type
*(ulonglong *)(lVar7 + 0x58) = param_5;   // priority
```

Priorities observed: **0x70** for island pages and the island itself, **0x60** for props.

### 1.3 The mesh-page request path

`0x141dd7c70` sets the two path prefixes and then asks for the mesh pages of the island:

```c
FUN_14007b620(appppuStack_50, uVar3, L"/normalmaps/");  ...  *(param_1 + 0x530) = …
FUN_14007b620(appppuStack_50, uVar3, L"/tintmaps/");    ...  *(param_1 + 0x610) = …
FUN_141ddcd00(param_1 + 0x148, param_2);
```

`0x141ddcd00` writes `L"/meshes/"` into the prefix at `+0x60`, then loops levels × pages and
calls the single-page request. The level filter is the engine's LOD rule:

```c
if ((uVar14 < uVar12) &&
   ((0x7f < (uint)(longlong)((float)(uint)(*(int *)(*(longlong *)(param_1 + 0x40) + 0xac) <<
                                ((byte)uVar14 & 0x1f)) *
                         *(float *)(*(longlong *)(param_1 + 0x40) + 0xb0) + 0.5) ||
    (uVar14 == uVar12 - 1)))) {
      ... FUN_141dde030(param_1, uVar10, uVar12, uVar14, 1);
```

i.e. **level `L` is requested iff `(baseRes << L) * scale + 0.5 > 127`, and the last level is
always requested.** `baseRes` is the `int` at island `+0xac`, `scale` the `float` at `+0xb0`.
Both are data, not constants; their meaning beyond "resolution and scale" is not established
(see UNKNOWN 2).

`0x141dde030` is the gate. It refuses to queue when too many pages are already in flight:

```c
lVar1 = *(longlong *)(DAT_1462bc758 + 0xc0);            // the page cache
if (((param_5 != '\0') || (*(char *)(lVar1 + 0x20) == '\0')) || (*(int *)(lVar1 + 0x3088) < 3)) {
    ...
    *(int *)(lVar1 + 0x3088) = *(int *)(lVar1 + 0x3088) + 1;   // in-flight++
    FUN_1400537f0(auStack_38, L"%ls%d/%d%s%d.tmc", prefix, param_4, x, &L"x", y);
    FUN_141f78490(DAT_1462da2d8, path, param_1, 0, page, 0x70, param_3 & 0xffffff00);
}
```

So the mesh stream is **depth-limited to 3 concurrent page loads** (unless `param_5`, the
"forced" flag, is set — which is what `0x141ddcd00` passes as `1`). A demand-driven caller
passes `0` and is subject to the limit; see 1.5.

### 1.4 The height-page (`.ctt`) request path

`0x141dcfb40` requests one `.ctt` page, and it is rate-limited by the frame counter, not by
depth:

```c
else if (*(uint *)(param_1 + 0xd8) <= *(uint *)(DAT_1462d7748 + 1000)) {
    ...
    FUN_1400537f0(auStack_68, L"%ls%d/%d%s%d%s", prefix, param_5, x, &L"x", y, L".ctt");
    *(undefined1 *)(lVar3 + 0x18) = 1;                       // pending
    FUN_141f78490(DAT_1462da2d8, path, param_1, 0, page, 0x70, 1);
    *(int *)(param_1 + 0xd8) = *(uint *)(DAT_1462d7748 + 1000) + 2;   // next not before tick+2
}
```

`DAT_1462d7748 + 1000` is a tick counter; `+0xd8` holds the earliest tick at which the next
`.ctt` may be asked for, so the engine issues **at most one height page every two ticks**.

`DoFinalizeLoading` kicks the whole height set off: it calls `0x141dcfb40` twice, once for each
of the two per-level arrays inside the terrain object (stride `0x50`, at `+0x4c0` and `+0x5a0`
of the `0x6b8` object):

```c
FUN_141dcfb40(lVar3 + 0x5a0, &uStack_68, 0, 0, (count) - 1);   // 0x141dbfbbd
FUN_141dcfb40(lVar3 + 0x4c0, &uStack_68, 0, 0, (count) - 1);   // 0x141dbfc03
```

The wide strings in the same island region name the two families `AllNormalMapLevels` and
`TintMapLevels` (0x05200580… cluster), which matches two per-level arrays **(inferred; the
link from those element names to `+0x4c0`/`+0x5a0` is not proven)**.

### 1.5 Residency and eviction — the actual rule

The cache object is `*(DAT_1462bc758 + 0xc0)`. It has a byte counter at `+0x24`, an LRU list at
`+0x28`, a free list at `+0x38`, a count at `+0x68`, an "enabled" flag at `+0x20` and the
in-flight counter at `+0x3088`.

Insert / touch (`0x141ddc310`):

```c
FUN_141ddc1a0(param_2, &acc);                    // page byte size
*(int *)(param_1 + 0x24) = *(int *)(param_1 + 0x24) + acc0 + acc1 + acc2 + acc3 + acc4;
...
*(longlong *)(param_1 + 0x68) += 1;              // count++
*(undefined1 *)(param_2 + 0x40) = 1;             // in cache
```

and if the page was already cached it first unlinks its LRU node and re-inserts it at the head,
i.e. **touch = move to MRU**.

The page size (`0x141ddc1a0`) is the sum of the chunk buffer bytes, per chunk of the page:

```c
lVar7 += (*(longlong *)(lVar5 + 0x20) - *(longlong *)(lVar5 + 0x10) >> 1) * 2;   // u16 indices
lVar8 += (*(longlong *)(lVar5 + 0x38) - *(longlong *)(lVar5 + 0x28) & ~0xf);     // 16-B stride
lVar6 += ((*(longlong *)(lVar5 + 0x58) - *(longlong *)(lVar5 + 0x48)) / 0x70) * 0x70;  // 0x70-B records
```

The **budget** is a hard immediate, not a config read in this path:

```
0x14f993842:  CMP dword ptr [RDI + 0x24],0x5000000
0x14f993849:  JLE 0x14f99394f
```

`0x5000000` = 83,886,080 B = **80 MiB**. The whole rule, from `0x14f9937f0`:

```c
cache = *(longlong *)(DAT_1462bc758 + 0xc0);
*(int *)(cache + 0x3088) += -1;                          // a page job finished
if ((job != 0) && (*(char *)(job + 0x40) != 0) && ((page = *(longlong *)(job + 0x58)) != 0)) {
    *(char *)(page + 8) = 0;                             // pending = 0
    FUN_141ddc310(cache, page);                          // touch, add bytes
    if ((*(char *)(cache + 0x20) != 0) && (0x5000000 < *(int *)(cache + 0x24))) {
        // walk the LRU list, tail first; plVar4 = the page, lVar5 = *plVar4 = its island
        uVar7 = levelCount;                              // (island+0x50 - island+0x48) / 0x28 (inferred)
        uVar2 = *(uint *)(plVar4 + 0x14);                // page level
        if ((uVar7 <= uVar2) ||
           (((uint)(longlong)((float)(uint)(*(int *)(*(longlong *)(lVar5 + 0x40) + 0xac) <<
                            ((byte)uVar2 & 0x1f)) * *(float *)(*(longlong *)(lVar5 + 0x40) + 0xb0)
                            + 0.5) < 0x80 && (uVar2 != uVar7 - 1)))) break;   // -> evict this entry
        // otherwise: skip it and keep walking towards the MRU end
    }
    FUN_141ddc430(cache, plVar4);                        // subtract bytes, unlink LRU, free node
    FUN_141dde190(*plVar4, plVar4);                      // release the page record and its chunks
    if (*(int *)(cache + 0x24) < 0x5000001) return 1;
}
```

So the policy is: **LRU eviction against an 80 MiB budget, and the pages that survive are the
ones the LOD rule requires** — a page whose level fails `(baseRes << level) * scale + 0.5 >= 128`
(and is not the last level) is the one that gets evicted. That is the exact complement of the
load rule in 1.3.

Caveat on `uVar7`: the decompiler reaches it through an obfuscated multiply
(`MOV RBP,[0x1526aa0d8]; MOV R8,0x2e6415376063ed2f; XOR RBP,R8; … IMUL RCX; SAR RDX,4`), so the
multiplier is materialised through a global and cannot be read statically. The divide constant
`0x28` is the level-array stride used everywhere else in this module (`0x141ddcd00`,
`0x141dde190`, `0x141ddced0`), so `uVar7` is the level count — but that step is **inferred**, and
if the multiplier is not 1 the rule is "evict pages at or above a level derived from that
product" rather than an exact index compare.

Eviction of one page, from `0x141ddc430`:

```c
FUN_141ddc1a0(param_2, &acc);
*(int *)(param_1 + 0x24) = *(int *)(param_1 + 0x24) - (acc0 + acc1 + acc2 + acc3 + acc4);
... unlink the LRU node, push to the free list, *(undefined1 *)(param_2 + 0x40) = 0;
```

and `0x141dde190` unlinks the page from its level grid
(`*(undefined8 *)(grid + (y * *piVar1 + x) * 8) = 0`), clears every chunk's back-pointer
(`*(undefined8 *)(*plVar7 + 0x18) = 0`) and returns the record to the pool.

The demand side is in `0x141de21d0`: for each drawn terrain cell it decodes
`cell+0x2c` as `x = id & 0x7ff`, `y = (id >> 11) & 0x7ff`, `level = (id >> 22) & 0xf`
and requests the page that contains the cell only when that cell's page is not ready:

```c
FUN_141dde030(island + 0x148,
              (uVar40 & 0x7ff) / *(uint *)(lVar22 + 0xe0),
              (uVar40 >> 0xb & 0x7ff) / *(uint *)(lVar22 + 0xe0),
              uVar40 >> 0x16 & 0xf, 0);
```

That is the only place the packed cell id is unpacked, and it confirms the page/level encoding
independently of the file naming.

### 1.6 `.tmc` page completion and FileDB reader

The `.tmc` page request does have a resolved engine reader; it is not one monolithic function.
The callback handoff is:

```text
0x141dde030  request one page
  builds L"%ls%d/%d%s%d.tmc" and calls 0x141f78490(owner, type=0, pageRecord, ...)
0x141f79ac0  resource callback dispatch
  loads owner from request +0x48; CALL [owner->vtable +0x28] at 0x141f79b7e
vtable 0x1451fa460, slot +0x28 (index 5) -> 0x141ddcbe0
0x141ddcbe0  validates the loaded buffer, calls FileDb_ParseFooter, then 0x141ddbe80
0x141ddbe80  selects the "Meshes" FileDB chunk, then calls 0x141e14700
0x141e14700  selects its "map" child and reads the page/map records
```

The owner is the mesh-cluster-tree subobject: `FUN_141dd5980` stores the
`"CTerrainMeshClusterTree"` diagnostic name and writes vtable `0x1451fa460` at the object's
`+0x148` location. `FUN_141dde030` passes that tree as the request owner and the page record
returned by `FUN_141ddced0` as the fill object. The vtable mapping is from `vtable 0x1451fa460`,
not a guessed slot label.

The callback fields are confirmed by instructions in `FUN_141ddcbe0`: it tests the resource
pointer at callback argument `+0x38`, tests its ready byte at `+0x40`, reads the result/fill object
at `+0x58`, and passes the resource bytes and declared size to `FileDb_ParseFooter` (`0x140099120`).
The resulting FileDB tree is handed to `FUN_141ddbe80` at `0x141ddcc4a`. That function constructs
the six-byte `Meshes` key, hashes and finds it, calls `FileDb_SelectChunk`, then calls
`FUN_141e14700` at `0x141ddc140`. `FUN_141e14700` reads the `map` child (the little-endian key is
`0x70616d`), walks its records, and sets the in-memory record count from the map dimensions.

This closes the **`.tmc` file → parsed page-record** path. It does **not** yet identify the later
terrain draw consumer of those page records, or prove the page's individual vertex/index buffers
reach GPU submission. Keep that separate from the already-proven prop `.rdm` loader in §2.4.

---

## 2. The `.rdm` reader

### 2.1 Why the first three searches failed

The brief's plan was to find the reader by its magic immediate. That does not work, and the
reason is worth recording:

* a raw scan of all 430,808,600 bytes for `52 44 4D 01` (`u32 0x014D4452`) gives **exactly two**
  hits: `0x1442883c1` (code, the writer) and `0x0f4ecef1` (inside the obfuscated `.text1`
  instruction stream, coincidental);
* a scan for the ASCII bytes `RDM` gives those two plus the orphan RTTI descriptors
  `.?AVRDM` (`0x14603cbe0`) and `.?AVBRDM` (`0x1462783c0`), and neither descriptor is
  referenced by any 32-bit RVA or 64-bit pointer in the file (0 hits), so RTTI is useless here
  as `AGENTS.md` warns;
* the reader compares the magic **one byte at a time**, so no 32-bit immediate exists.

### 2.2 The writer proves the framing

`FUN_144288360` @ `0x144288360` writes the container. The first four stores are the header:

```c
thunk_FUN_1468481f0(param_2, 0x14);
puVar2 = (undefined4 *)*param_2;
*puVar2 = 0x14d4452;                  // 'R','D','M',0x01
*(undefined8 *)(puVar2 + 1) = 0x14;   // +0x04 = 0x14, +0x08 = 0
puVar2[3] = 4;                        // +0x0C = 4
...
uVar4 = 0x1000000;                    // byte-swapped 1
if ((char)param_2[3] == *(char *)((longlong)param_2 + 0x19)) uVar4 = 1;
*(undefined4 *)((longlong)iVar8 + *param_2) = uVar4;        // +0x14 = count
uVar4 = 0x34000000;                   // byte-swapped 0x34
if (...) uVar4 = 0x34;
*(undefined4 *)((longlong)iVar8 + 4 + *param_2) = uVar4;    // +0x18 = stride 0x34
puVar2[4] = uVar9;                                          // +0x10 = 0x1C, first payload
```

So the writer emits `count`/`stride` as a pair at `0x14`/`0x18` with the payload at `0x1C`,
and it has an explicit **endianness switch** keyed on the version byte (it writes `1`/`0x34`
native and the byte-swapped forms otherwise). That is the same framing `PROP-MODELS.md` §4.1
decoded from bytes, now confirmed by the code that produces it.

The same function then writes blocks with strides `0x34` (root), `0x48`, `0x5c` (92 = the
`meta` stride of §4.3), and calls `FUN_144283fd0(payload, count, &DAT_145f2e940, 1, version)`.

### 2.3 The reader

`FUN_144287560` @ `0x144287560` — `ParseRdm(obj, buffer, size, name)`. Header validation:

```c
if ((uint)((int)param_2[1] - (int)*param_2) < 0x14) return 0;        // 20-byte header
uStack_f8 = *puVar4;      // +0x00 magic, +0x04
uStack_f0 = puVar4[1];    // +0x08, +0x0C
uStack_e8 = (uint)puVar4[2];                                          // +0x10
FUN_144283da0(&uStack_f8, &DAT_145f2e1a0, uStack_f8 >> 0x18, 1);      // swap by version byte
cVar6 = uStack_f8._3_1_;                                              // version
if ((char)uStack_f8 != 'R') return 0;
if (uStack_f8._1_1_ != 'D') return 0;
if (uStack_f8._2_1_ != 'M') return 0;
if (uStack_f8._4_4_ != 0x14) return 0;        // header size
if ((int)uStack_f0 != 0) return 0;            // +0x08 must be 0
if (uStack_f0._4_4_ != 4) return 0;           // +0x0C must be 4
if (uStack_e8 < 9) return 0;                  // first payload offset
if ((ulonglong)(param_2[1] - lVar12) <= (ulonglong)uStack_e8) return 0;
```

Then it copies the root record, capped at **0x34 = 52 bytes**, which is why the shipped root
stride is 48 *or* 52:

```c
uVar17 = 0x34;
if ((int)uVar9 < 0x34) uVar17 = uVar9;        // uVar9 = *(u32 *)(buffer + firstOffset - 4) = stride
FUN_1443d82b0(&uStack_130, lVar11, uVar17);   // memcpy of the root record
```

and walks the root fields `+0x04, +0x08, +0x0C, +0x10, +0x14, +0x18`, taking each block's
**count from `payload - 8`** and, where it needs the element size, the **stride from
`payload - 4`**:

```c
uVar9 = *(uint *)((ulonglong)(uStack_130._4_4_ - 8) + *param_2);   // count at offset-8
...
uVar9 = *(uint *)((ulonglong)((uint)uStack_130 - 4) + lVar11);    // stride at offset-4
uVar17 = 0x48;  if ((int)uVar9 < 0x48) uVar17 = uVar9;             // block at root+0x00, cap 0x48
```

Every read is bounds-checked against the buffer size before it happens
(`(param_2[1] - *param_2) <= offset` → treat as 0), so a truncated file yields an empty block
rather than a crash.

What each root field produces (all counts taken from the block header, so an empty block is
simply zero iterations):

| root field | per element | goes to |
|---|---|---|
| `+0x00` | one record copied with a `0x48` cap | `FUN_144283ab0(obj + 0x20, …)` |
| `+0x04` | `FUN_144288e80` (one `meta` record) | parser-owned |
| `+0x08` | `FUN_144288f40` (one `blobToMat` record) | parser-owned |
| `+0x0C` | `0x38`-byte record | vector at `obj + 0x90` |
| `+0x10` | `0x40`-byte record | vector at `obj + 0xa8` |
| `+0x14` | `0x38`-byte record | vector at `obj + 0xc0` |
| `+0x18` | `0x160`-byte record | vector at `obj + 0xd8` |

Which of these is `skin` / `metaAnim` (the `+0x14` and `+0x18` fields) is not established; see
UNKNOWN 4.

`FUN_144287460` @ `0x144287460` is the entry the rest of the engine uses: it copies the caller's
bytes into a local buffer (`FUN_14428a6e0(&vec, 0, bytes, bytes+size)`), calls `0x144287560`,
and frees. Its eight callers include `rd3d::CGhostObject::Init` and `0x141cd8a30`.

### 2.4 `.rdm` → GPU mesh

`FUN_141cd8a30` @ `0x141cd8a30` is the prop mesh loader:

```c
lVar2 = FUN_14009deb0(param_2, &lStack_158);         // read the file named by the wide string
cVar1 = FUN_144287460(&rdmObj, buf, size, name);     // parse
cVar1 = FUN_14239bd60(&rdmObj, &boundsMin, &boundsMax);
...
fVar12 = ((float)uStack_168 - fStack_140) * *(float *)(param_3 + 0x1c);   // extents * scale
fVar11 = (uStack_168._4_4_ - fStack_13c) * *(float *)(param_3 + 0x20);
fVar10 = (fStack_160 - fStack_138) * *(float *)(param_3 + 0x24);
...
if (0.7 <= fVar10 * fVar8) goto add;
... (skip)
add:
  for (iVar4 = 0; iVar4 < (lStack_c0 - lStack_c8) >> 3; iVar4++)      // one per meshInfo record
      rd3d::CLowPolyData__Add(param_1, &rdmObj, iVar4, param_3, param_4, param_5);
```

The `0.7` is a real immediate compare, not a decompiler guess:

```
0x141cd8bc3:  MOVSS XMM0,dword ptr [0x14550d794]
0x141cd8bcb:  COMISS XMM0,XMM1        ; XMM1 = max(extents) * min(extents)
0x141cd8bce:  JA 0x141cd8c26          ; 0.7 > product  ->  do not add the mesh
0x14550d794:  33 33 33 3f              ; 0x3F333333 = 0.7f
```

So a mesh is skipped when its projected extent product falls below `0.7` of the scale factors at
`param_3+0x1c/+0x20/+0x24` — a screen-size cull that runs **before** any buffer is created.

`rd3d::CLowPolyData::Add` @ `0x141cd9050` is called once per `meshInfo` record, i.e. per mesh
instance, which is exactly the "exactly one instance, start 0, whole buffer, material 0" shape
`PROP-MODELS.md` §4.5 measured on all 98 prop meshes.

---

## 3. The prop draw path, and `.prp` vs `.brp`

### 3.1 Both are queued, always

`FUN_141e91ed0` @ `0x141e91ed0` builds the prop name, then **replaces every occurrence of
`L".prp"` with `L".brp"`** and submits the two as different job *types* on the same fill
object, at the same priority:

```c
FUN_141f78490(jobMgr, name, owner, 0, propJob, 0x60, 0);            // type 0 -> .prp
for (lVar12 = find(name, L".prp"); lVar12 != -1; lVar12 = find(name, L".prp", lVar12 + 4))
    FUN_140054450(name, lVar12, 4, L".brp", 4);                     // rewrite in place
FUN_141f78490(jobMgr, name, owner, 1, propJob, 0x60, 0);            // type 1 -> .brp
```

The pattern is `DAT_1451127f0 = 2e 00 70 00 72 00 70 00` = `L".prp"`, and the neighbouring
literal is `L".ifo"`. `0x141f78490` stores the type at `job + 0x50`
(`*(undefined4 *)(pppuVar10 + 10) = param_4;`), and `0x141e913d0` dispatches on it:

```c
uVar2 = *(uint *)(param_2 + 0x50);
if (uVar2 == 0)      { FUN_141f04220(plVar3, uVar6); ... FUN_141e37950(param_1 + 0xc8, plVar3, …); }
else if (uVar2 == 1) { FUN_141f044d0(*(longlong *)(param_2 + 0x58), uVar6); }
else if (1 < uVar2)  { FUN_141f06560(*(longlong *)(param_2 + 0x58), uVar2 - 2, uVar6, param_2 + 0x10); }
```

So there is **no preference and no fallback**: a prop always gets both its `.prp` (descriptor:
`MeshFileName`, `VertexFormat`, `Colors`, `<Materials>` — parsed by `FUN_141f05280` per
`PROP-MODELS.md` §3.3) and its `.brp` (binary: probe grid + distance cluster). The `.prp` is
queued first, but both are in flight at priority `0x60`, so completion order is the scheduler's.

`0x141e919c0` is the trivial helper that appends `L".brp"` to a name
(`pwStack_28 = L".brp"; uStack_20 = 4; FUN_1400525b0(param_1, …)`), used by the callers that
already know the base name.

### 3.2 What the instance draw does with a shared mesh

`rd3d::OptimizeProps` @ `0x141df4470` merges prop instances that share **both** the mesh and the
material:

```c
if ((lVar1 != 0) && (*(int *)(lVar2 + 0x78) == *(int *)(lVar1 + 0x78))) {     // same material id
    if ((*(longlong *)(lVar2 + 0x38) != 0) && (*(longlong *)(lVar1 + 0x38) != 0)) {
        if (*(longlong *)(lVar2 + 0x38) != *(longlong *)(lVar1 + 0x38)) {    // different mesh ptr
            cVar3 = FUN_141f07120();                                         // mesh equality test
            if (cVar3 == '\0') goto next;
        }
        ... push lVar1 onto the merge list
```

`+0x38` is the mesh pointer and `+0x78` the material id; more than one candidate
(`(plVar6 - plStack_148) >> 3 >= 2`) triggers a merge through `FUN_141df3d90` (pick a
representative) and `FUN_141cbe7f0` (merge). That is the engine's own batching rule: **group by
mesh pointer (with a value-equality fallback) and material id, then draw once.**

---

## 4. What this means for the viewer

1. **Two different throttles, not one.** Mesh pages: at most **3** in flight
   (`+0x3088 < 3`, `0x141dde030`). Height pages: at most **one per two ticks**
   (`+0xd8 = tick + 2`, `0x141dcfb40`). Our `PageResidency` currently has a single budget knob;
   the engine's ordering is depth for `.tmc` and time for `.ctt`. If we want to reproduce the
   engine's fill order, the height stream must be the slow one.
2. **The level set is a rule, not a constant.** `(baseRes << level) * scale + 0.5 > 127`, plus
   the last level always. Both inputs are island data (`+0xac` int, `+0xb0` float). Any viewer
   that hardcodes "load levels 0..2" is guessing; read the two fields, or emit a
   `RenderOmission`.
3. **The budget is 80 MiB of page payload**, counted as the sum of the chunk vertex/index/record
   buffers (`0x141ddc1a0`), with LRU order and an LOD-aware skip. The viewer applies that same
   80 MiB (`Dx12Viewer.EngineResidencyBudget`, `--stream-budget` overrides it for tests), and the
   *accounting* must match the engine's: count the chunk buffers, not the file bytes, or the numbers
   will not be comparable.
4. **Eviction is level-aware.** The engine evicts the pages the LOD rule does *not* require and
   keeps the ones it does. A plain LRU (ours) will evict a required page under pressure where
   the engine would not.
5. **`.rdm` framing is now proven twice** — by bytes (`PROP-MODELS.md` §4) and by the writer at
   `0x144288360`. The reader additionally enforces: header `0x14`, `+0x08 == 0`, `+0x0C == 4`,
   first payload offset `>= 9`, the `root+0x00` record capped at `0x48`, the root record capped at
   `0x34`, count at `payload-8`, stride at `payload-4`, and a per-block bounds check. Our reader
   should reject exactly these and no more.
6. **`+0x0C == 4` is a hard requirement** in the engine's reader, so a file with any other value
   is invalid to the engine even though our parser may not care. Its *meaning* is unknown
   (UNKNOWN 3).
7. **The magic check is per byte and version 1 means native little-endian.** Files with version
   byte 0 are byte-swapped by the engine (`0x144287560` line 5573). Our reader should refuse
   anything but version 1 or implement the swap; silently reading a big-endian file would
   produce plausible garbage.
8. **Props load `.prp` and `.brp` together.** Any claim that the engine "prefers" one is wrong.
   `.prp` carries the material/colour/`MeshFileName`; `.brp` carries the placement structure.
   A viewer that only reads `.prp` loses the `.brp` cluster, and one that only reads `.brp`
   loses the materials.
9. **Batching key is (mesh pointer, material id)** — `0x141df4470`. Our viewer should merge
   instances the same way to match draw counts.
10. **A 0.7 projected-size cull runs before buffer creation** (`0x141cd8a30`). If we skip small
    props, we are matching the engine; if we skip them at a different threshold, screenshots
    will differ.

---

## 5. Not modified

`src\` was not touched. `tools\annore\*`, the RDA reader, FileDBReader/`AnnoMods.BBDom` and
texconv were not modified. All Ghidra work ran on a disposable copy (`ghproj_stream`, made with
`robocopy` from `ghproj_anim`); the authoritative `ghproj` was never opened. No debugger was
attached to the running game.

---

## 6. Corpus dumps produced

| file | contents |
|---|---|
| `corpus\range_144280000_1442a0000.c` | 431 functions around the `.rdm` writer/reader |
| `corpus\range_141dd8000_141de4000.c` | 66 functions: the whole page streaming module |

---

## 7. UNKNOWN — what was tried and what is still open

1. **The `.tmc` parser is resolved; its GPU draw consumer is not.** The page callback chain is
   documented in §1.6. Still unknown: which function consumes the parsed page record/chunks for
   terrain draw submission, and whether all page geometry fields are uploaded as-is or transformed
   first. The earlier `xref` probes on `0x141dde030`, `0x141ddced0`, `0x141ddda30`, and
   `0x141ddc8f0` did not reach that draw consumer; they led back into the page module or `.text1`.
2. **`island+0xac` (int) and `island+0xb0` (float) are unnamed.** They are the two inputs of the
   LOD rule, but no shipped element name could be tied to them. The island document's element
   names are visible as wide strings (`AllNormalMapLevels`, `TintMapLevels`, `CoarseHeightMap`,
   `TintMapLevels`, `GritMap`, `SlushMap`, `ActiveMap`, `MaterialSetFileName`, …) and none could
   be matched to these two fields with evidence.
3. **The meaning of header field `+0x0C = 4` is unknown.** Both the writer (`puVar2[3] = 4`) and
   the reader (`if (uStack_f0._4_4_ != 4) return 0;`) treat it as mandatory; nothing else in the
   reader consumes it. It is not a block count — the writer emits more than four blocks.
4. **The mapping of the six non-zero root fields to the reader's structures is only partial.**
   The table in §2.3 gives the *offsets and element sizes* the reader uses, but which of
   `+0x14` / `+0x18` is `skin` and which is `metaAnim`, and what the `0x160`-byte records at
   `obj+0xd8` contain, was not established.
5. **`.brp` internals are not decoded.** Known: it is job type 1, parsed by `FUN_141f044d0`, and
   the file is named by rewriting `L".prp"`→`L".brp"`. Its record layout was not examined.
6. **No material binding was found in the draw call.** `CLowPolyData::Add` is 5,970 bytes and was
   not read in full; the only material fact proven here is `OptimizeProps`' key at `+0x78`. The
   `.rdm` material records remain "exporter leftovers" per `PROP-MODELS.md` §4.5; this work did
   not contradict or confirm what the engine does with them.
7. **The pooled/compressed `.ctt` path is not decompiled.** `0x141dcfb40` has a first branch
   (`*(char *)(param_1 + 0x65) == 0`) that calls `FUN_141dd1d50` and then
   `FUN_141ebca50(DAT_1462bc750, …)` instead of building a path; the wide strings
   `TerrainCompress.PooledCompressedHeightTex` / `StreamedPage.pCompressedHeightTex` suggest a
   pre-compressed texture pool, but the branch was not traced.
8. **Whether `0x5000000` is adjustable was not traced.** It appears only as the immediate in the
   compare at `0x14f993842`. No console variable or config read feeding `cache+0x24`'s limit was
   found; the search was limited to the compare site and its function.
9. **Texture residency is out of scope.** `StreamedPage.pTexture`, `pHeightTexture`,
   `pGranularityTex` and `RectCopyStagingTex` exist as resource names (0x0520cd98…), but no
   residency code for them was examined.
10. **`rdgs::CSessionLoaderJob::LoadTemplate` @ `0x14072f8c0` is not the island page path.** Its
    body (3,440 B) calls `rdgs::CMapGenerator::CreateRandomMapInternal` and contains no call to
    `0x141dde030`, `0x141dcfb40` or `0x141ddcd00` (checked over the decompiled body). It builds
    the *game session* from its template; the render-side island load is
    `rd3d::CSession::LoadIsland` @ `0x141dbeb20`.
