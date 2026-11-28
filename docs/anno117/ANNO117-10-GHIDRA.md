# Anno 117 — Ghidra workbench

Game: 117        Topic: decompiled
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -
The 117 executable is protected, but it is not opaque: the literal pool is referenced from real
code, and the decompiler works on the functions the PE's `.pdata` declares. This document is the
recipe and the first results. It exists because `07-EXECUTABLE.md` §10 said "no code address to
start from" — that was true of a strings-only pass, and is no longer true.

## 1. The project

| | |
|---|---|
| project | `ghproj_117` (`%TEMP%\opencode\annore\ghproj_117`) |
| program | `/Anno117.exe` |
| imported | 2026-11-07, `-noanalysis` (396,163,064 B) |
| functions | 208,553, all stubs (no analysis; they come from `.pdata`) |
| named | 612 |
| strings (raw scan) | 133,131 |
| sections | 15, `sections.tsv` in the inventory |

Created with:

```
analyzeHeadless <projectRoot> ghproj_117 -import <copy of Anno117.exe with no spaces in the path> -noanalysis -overwrite
```

Ghidra writes `<root>\ghproj_117.gpr` + `.rep`; the wrapper opens projects as a *directory*
containing the `.gpr`, so the two were moved into `ghproj_117\` (the layout `ghidra.ps1 clone`
produces). A path with spaces breaks `analyzeHeadless.bat` argument passing, hence the copy under
`%TEMP%\opencode\anno117\exe\`.

The 117 executable hashes `7a95636a8c8818e3e9be25d08753cc84ce64221e862f8f54a26afc4013493e6f`
(SHA-256, as Ghidra computes it over the imported image).

## 2. What works, and what does not

| command | 117 | note |
|---|---|---|
| `info` | yes | 208,553 functions, 0 instructions, 15 blocks |
| `inventory` | yes | writes `inventory-117\` (per-game directory) |
| `find` / grep of `strings.tsv` | yes | 133,131 strings, `.tls$` and `.sdata` |
| `refs <addr>` | yes | finds `LEA`/`MOV` sites by byte scan; `.pdata` hits flagged |
| `hex`, `disasm` | yes | real instructions around a literal |
| `decomp` | yes | on `.pdata` functions; obfuscator-style "unreachable block" warnings |
| `decomp --create` on a literal's site | **no** | `0x140468e60` → `halt_baddata`; the body does not decode even though the `LEA` in it does |
| `xref` / `callers` / `callees` (listing-derived) | no | 0 instructions analysed |
| `decompile` on arbitrary addresses | partial | needs a `.pdata` function or `--create` |
| call targets read from disk | **unreliable** | some `E8 rel32` resolve outside the image — the loader patches them |

The last row is the protection: the `LEA` that names a string is trustworthy (it is a
RIP-relative displacement to a fixed VA), while a `call rel32` may point nowhere on disk. So
**cross-references from data are usable; call-graph walking is not, until the image is dumped
after the TLS callbacks.**

## 3. First results (data ↔ exe)

`tools/annore/xref_literals.py` does the whole table in one PyGhidra session: it reads the raw
string inventory, then scans every executable block for RIP-relative and `rel32` encodings that land
on each literal.

| literal | string VA | code site(s) |
|---|---|---|
| `maindata/file_h.db` | `0x1454a4338` | `0x140468ea6` |
| `maindata/checksum_h.db` | `0x1454a4380` | `0x14046929d` |
| `5443083368c9be33b50e3fdb3a8fa287` (salt) | `0x1454a4290` | `0x1404688b8` |
| `maindata/ifo_checksum.db` | `0x145791660` | `0x14338ab58` |
| `[IFO] Failed to find ifo checksum…` | `0x145791570` | `0x14338b04a` |
| `ifo_checksum_debug.txt` | `0x1457916f0` | `0x14338a5c8` |
| `modinfo.json` | `0x1454a36f0`, `0x1454a3a40`, `0x1454a3ab8`, `0x1454a3af0` | `0x140452755`, `0x140464186`, `0x140462963`, `0x140462a0f` |
| `data/base/config/export/assets.xml` | `0x1454a1390` | `0x14040c502`, `0x1404692db`, `0x142a2f2a9`, `0x142a92572` |
| `cbTerrainNodeShadowCulled` | `0x1455e3d30` | `0x1423f01ef`, `0x1423f024f`, `0x1423f02a1` |
| `cbPerFrame` | — | **absent** in both encodings (confirms 07 §8) |

The same script on Anno 1800 returns the known anchors — `maindata/file.db` at `0x1450551f8`
referenced from `0x1400e0e0d`, `maindata/checksum.db` at `0x1450551c8` from `0x1400e0e7a` — which is
what proves the method rather than the addresses.

Three of the 117 rows are worth reading twice:

- **The index and the checksum are opened by the same small function group** (`0x1404688b8` for the
  salt, `0x140468ea6` for the path, `0x14046929d` for the checksum path, `0x1404692db` for
  `assets.xml`): `0x1404688b8 … 0x1404692db` is one region, i.e. the boot sequence.
- **`assets.xml` has a second reference far away** (`0x142a2f2a9`, `0x142a92572`) — a different
  consumer from the boot loader, consistent with 05-CONFIG finding the asset document split.
- **`cbTerrainNodeShadowCulled` is bound at three nearby sites** (`0x1423f01ef`–`0x1423f02a1`) —
  a constant-buffer bind pattern, and the closest thing to a render-path anchor the protection
  leaves visible.

### 3.1 The index path builder

```
140468ea0  41 b8 12 00 00 00        mov  r8d, 0x12              ; 18 = length of "maindata/file_h.db"
140468ea6  48 8d 15 8b b4 03 05     lea  rdx, [rip+0x0503b48b]  ; -> 0x1454a4338
140468eb1  e8 ba da f2 ff           call <patched at load>
```

`0x1454a4338` holds UTF-16 `maindata/file_h.db` (in `.tls$`). The shape — length in `r8d`, pointer
in `rdx`, destination `[rbp-0x50]` in `rcx` — is a `std::wstring` construction, i.e. the 117 code
that opens the index. This is the same literal the index survey found at file offset 88,749,880.

### 3.2 `ifo_checksum.db` — the function has a name

| literal | VA | referenced from |
|---|---|---|
| `[IFO] Failed to find ifo checksum in ifo_checksum.db` | `0x145791570` | `0x14338b04a` (`FUN_14338a4e0`) |
| `void __cdecl rdgs::CGUIDManager::CheckIfoFileIntegrityImpl(void)` | `0x1457915b0` | `0x14338a3d3` (`FUN_14338a250`) |
| `CheckIfoFileIntegrity` | `0x1457e4a00` | `0x1443e90c8` |
| `rdgs::CGUIDManager::OnIfoFileIntegrityCheckComplete` | `0x1457916b8` | — |
| `maindata/ifo_checksum.db` | `0x145791660` | — |
| `ifo_checksum_debug.txt` | `0x1457916f0` | — |

The exe ships its own `__FUNCSIG__` for the checker, so the function is **named without a symbol
table**: `rdgs::CGUIDManager::CheckIfoFileIntegrityImpl` is `FUN_14338a250`. The message text says
the engine looks a checksum up in `ifo_checksum.db` and fails when it is missing — so the file is a
*lookup table*, not a digest of the index. That narrows [GAPS.md](ANNO117-32-GAPS.md) #1 to "what is the key".

```
14338a3c8  4c 8d 25 b1 75 40 02     lea  r12, [rip+0x024075b1]  ; -> 0x145791980
14338a3cf  4c 89 65 b0              mov  [rbp-0x50], r12
14338a3d3  4c 8d 3d d6 71 40 02     lea  r15, [rip+0x024071d6]  ; -> 0x1457915b0 (the signature)
14338a3da  4c 89 7d b8              mov  [rbp-0x48], r15
```

`FUN_14338a250` decompiles to only 87 lines of C because its `.pdata` extent is a single byte
(`body=14338a250..14338a250`) — the decompiler is reading past the recorded end. It calls
`FUN_144e422d0`, `FUN_14039b330`, `FUN_145243c30`, `FUN_1403b1740`, `FUN_1433b5cb0`,
`FUN_1403af7c0`; those are the next targets once the image is dumped.

### 3.3 Renderer name

`cbTerrainNodeShadowCulled` at `0x1455e3d30` (ASCII, `.tls$`) — the 117 counterpart of 1800's
`cbTerrainNode` that `07-EXECUTABLE.md` §8 identified by name.

## 4. The field-name hash: FNV-1a 32

The 117 reader does not compare field names as strings. Each lookup stores a **32-bit hash, a name
pointer and the name length**, and the hash is **FNV-1a 32 over the ASCII name**:

```
1422f558a  LEA  RAX,[0x1455ca738]              ; "TintPageSize"
1422f5591  MOV  dword [RBP-0x40],0xdf28891e    ; fnv1a32("TintPageSize") = 0xdf28891e
1422f5598  MOV  [RBP-0x38],RAX
1422f559c  MOV  qword [RBP-0x30],0xc            ; 12 = strlen
```

Verified at eight independent sites (`tools/annore/field_hash_check.py`, one session):

| field | FNV-1a32 | immediate at |
|---|---|---|
| `TintPageSize` | `df28891e` | `0x1422f5594` |
| `NodesPerMeshCluster` | `d62b13e2` | `0x1422f55d5` |
| `GritMap2` | `ed1edb3d` | `0x14247a626` |
| `HasMeshArray` | `ec1e5bef` | `0x1423f8928` |
| `MaterialSetFileName` | `587613a5` | `0x1423e1e8b` |
| `CoarseDisplacementMap` | `f9e10c5f` | `0x1423e210c` |
| `PropGrid` | `a2b209f8` | `0x142456770` |
| `ActiveMapGrid` | `115ba4c3` | `0x1438bafd9` |

`TerrainManager` did not match in the ±32/+64 window around its `LEA` (`0x1425f68d0`); its four
strings (`0x1456022a8`, `0x145602400`, `0x145603550`, `0x145603590`) may be registration or log
names rather than field lookups. Not resolved.

### What it unlocks

- A field can be matched to the binary **without its string**: compute `fnv1a32(name)` and search
  the image for the immediate. `TintsMap` and `SlushMap` have **no string at all** in 117, which
  agrees with [04-ISLANDS.md](ANNO117-04-ISLANDS.md) (they are gone from `rd3d.data`); if their hashes also
  do not occur, the reader genuinely dropped them.
- The same rule gives a cheap validator for our field table: every field name the viewer reads
  should have a lookup site whose immediate equals its hash.
- It is **not** the index's FNV-1a **64** (that one hashes the whole path, UTF-8, and is stored
  little-endian in `file_h.db`). Two different FNV widths for two different jobs.

`MapSource`, not `SourceMap`, is the island field that names the `.a7me` (04-ISLANDS): the string
`SourceMap` does not occur in the exe, `MapSource` does. Recorded so the wrong term is not searched
again.

### 4.1 The header reader, decompiled

`FUN_1422f5260` (the function containing the `TintPageSize` site) decompiles to 90 lines and is a
chain of name-keyed lookups. Each `FUN_1403fcbb0` / `FUN_1403fd360` call is preceded by the same
triple — hash, name pointer, length:

| order | hash | name | length | matches `fnv1a32` |
|---|---|---|---:|---|
| 1 | `c68e0c5b` | `GridWidth` @ `0x1455c9710` | 9 | yes |
| 2 | `8708f176` | `GridHeight` @ `0x1455c9700` | 10 | yes |
| 3 | `17103a44` | `NodeSize` @ `0x1454b9968` | 8 | yes |
| 4 | `dc964bc7` | `UnitScale` @ `0x1455ca3e0` | 9 | yes |
| 5 | `df28891e` | `TintPageSize` @ `0x1455ca738` | 12 | yes |
| 6 | `d62b13e2` | `NodesPerMeshCluster` @ `0x1455ca720` | 18 | yes |

That is exactly the header [04-ISLANDS.md](ANNO117-04-ISLANDS.md) measured from the files
(`GridWidth = 32 × MapSize`, `UnitScale 0.03125`, `NodeSize 32`, `TintPageSize 512`,
`NodesPerMeshCluster 32`), so the data and the binary now agree field by field. Six for six, on top
of the eight independent sites above.

The decompiler caveat still applies: `body=1422f5260..1422f5260` (the `.pdata` extent is one byte),
so the C is read past the recorded end and the call targets are not trustworthy. The **hash/name/
length triples are trustworthy** — they are immediates and RIP-relative `LEA`s, both of which decode
correctly on disk.

### 4.2 Which fields the schema still knows

A field whose **string** was stripped can still be recognised by searching the image for its
FNV-1a32 immediate (`field_hash_scan.py`; 396,163,064 B scanned; a 4-byte pattern occurs by chance
about 0.09 times, so the counts matter):

| field | hash | hits | reading |
|---|---|---:|---|
| `Version` | `5dcdd537` | 3 | known |
| `GridWidth` | `c68e0c5b` | 1 | known |
| `GridHeight` | `8708f176` | 1 | known |
| `NodeSize` | `17103a44` | 1 | known |
| `PageSize` | `3a2089b7` | 1 | known |
| `UnitScale` | `dc964bc7` | 1 | known |
| `NodesPerMeshCluster` | `d62b13e2` | 1 | known |
| `MinMeshLevel` | `325c4528` | 1 | known |
| `MaxMeshLevel` | `29375b36` | 1 | known |
| `TintPageSize` | `df28891e` | 1 | known |
| `MaterialSetFileName` | `587613a5` | 1 | known |
| `CoarseDisplacementMap` | `f9e10c5f` | 1 | known |
| `Terrain` | `a7ff0cae` | 2 | known (block) |
| `PropGrid` | `a2b209f8` | 1 | known |
| `HasMeshArray` | `ec1e5bef` | 1 | known |
| `ActiveMapGrid` | `115ba4c3` | 1 | known |
| `GritMap2` | `ed1edb3d` | 2 | known (block) |
| `TintsMap` | `ad05e7b9` | **0** | **not in the schema** |
| `SlushMap` | `5dc6d170` | **0** | **not in the schema** |
| `TintMapWidth` | `5c783dce` | **0** | **not in the schema** |
| `TintMapHeight` | `d59cf541` | **0** | **not in the schema** |
| `TerrainManager` | `80601d1d` | **0** | strings exist, but not as field lookups |
| `MapSource` | `c979954c` | **0** | **UNKNOWN** — 04-ISLANDS says islands name their `.a7me` through it |
| `Gamedata` | `ff81928f` | **0** | a member name, not a field |

This is independent confirmation of [04-ISLANDS.md](ANNO117-04-ISLANDS.md): the four fields it found absent
from 117's `rd3d.data` are absent from the binary's schema as well, so their removal is not a
data-only change.

`MapSource` is the one contradiction: the island documents use it, but its hash is not in the image.
Either that field is read by a different mechanism (a string compare in another parser) or the name
is composed at run time. Not resolved; do not assume the hash rule applies to it.

### 4.3 The prop-descriptor reader

`FUN_142456740` (300-line decomp) is the function that reads an island's prop descriptors. It looks
up two names by the same rule:

```
puStack_f8._0_4_ = 0xa2b209f8;  puStack_f0 = &"PropGrid";   puStack_c8 = 8
auStack_b8._0_4_ = 0x179c9321;  auStack_b8._8_8_ = &"FileNames"
```

`fnv1a32("PropGrid") = a2b209f8` and `fnv1a32("FileNames") = 179c9321`, so this is the same
mechanism, not a coincidence. The decomp also references a name at `0x1455e9ba0` that the raw string
scan does not list; unresolved.

This is the function that would settle [04-ISLANDS.md](ANNO117-04-ISLANDS.md) Q43 ("is 117's `.cfg` prop
descriptor a renamed `.prp`?"), but answering it needs the function typed and its calls resolved —
which the protection prevents. The binary names the subsystem, though: the string
`rdgs::CGUIDVariation::GetFilenames` sits at `0x1457913f0`, the same `__FUNCSIG__` trick that named
`rdgs::CGUIDManager::CheckIfoFileIntegrityImpl`. That is the next address to chase.

## 5. Recipe for the next agent

```powershell
# one-time
.\tools\annore\ghidra.ps1 --game 117 info
.\tools\annore\ghidra.ps1 --game 117 inventory

# find a literal, then the code that uses it
Select-String -Path "$env:TEMP\opencode\annore\inventory-117\strings.tsv" -Pattern 'ifo_checksum'
.\tools\annore\ghidra.ps1 --game 117 refs 0x145791570
.\tools\annore\ghidra.ps1 --game 117 disasm 0x14338b020 0x14338b0a0
.\tools\annore\ghidra.ps1 --game 117 decomp 0x14338a4e0
```

The same commands with `--game 1800` open `ghproj_anim` / `/Anno1800.exe`; in this environment
`ghproj_anim` is empty, so use `--project ghproj_claude` (213,160 functions) until it is rebuilt.
`--project` overrides
either default; `--game` also selects `corpus-117` and `inventory-117`, so a 117 scan never
overwrites the 1800 artifacts.

## 6. What a full pass still needs

1. **Dump the image after the TLS callbacks** (six at `0x1576C7000`) and re-import. Then call
   targets and the call graph become real, and `xref`/`callees` work.
2. **Apply types** from the 1800 project (the 918 shared scope names) before reading decompiled C.
3. **BSim** `ghproj_117` against `ghproj_anim` to name the 208,553 stubs.
4. Then the questions in [GAPS.md](ANNO117-32-GAPS.md) #8–#23 become answerable, including the renderer
   (`cbPerFrame`'s replacement) and the mod-loader predicate.
