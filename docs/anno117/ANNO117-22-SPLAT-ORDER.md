# Anno 117 exe — splat order, material-set default, header gate

Game: 117        Topic: terrain
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -
Measured 2026-11-07 on `Anno117.exe` (`ghproj_117`). Every row is an address plus the instruction
that proves it; `INFERRED` marks the rows that rest on a neighbouring proof. This closes gaps 12 and
13 of [GAPS.md](ANNO117-32-GAPS.md).

## 1. Splat order — proven

The order is decided in `CTerrainTextureBaker`'s per-chunk function `FUN_1423f2e60`, not in the
material-set loader.

| claim | address | proving line |
|---|---|---|
| `cSplatsBuffer` is only **bound by name**, never filled, in the bake setup: the name is resolved to a shader-variable handle stored at `material+0x38` | `0x1423f243b` → `0x1423f2460` → `0x1423f249e` | `LEA RBX,[0x1455e47c0]` … `CALL 0x1424e7020` (find-by-name) … `MOV [R15+0x38],RAX`; siblings `cHeightTexture`→`+0x20`, `cSpecTexture`→`+0x30`, `cGritBakedNormalTexture`→`+0x40` |
| `TerrainBaking_SplatBuffer` (`0x1455e4c38`) is **never referenced by code** | — | `refs` → 0 references outside `.pdata` (Ghidra + rel32/RIP + qword-slot scan) |
| Material set = `terrain+0x250`; vector `[set+0x20]..[set+0x28]`, stride `0x120`, **walked twice, no sort** | `0x1423f3214`–`0x1423f3283`, `0x1423f3350`–`0x1423f33a3` | `MOV RBP,[RCX+0x250]` / `MOV RBX,[RBP+0x20]` / `MOV RSI,[RBP+0x28]`; loop 1 `CMP dword [RBX+0x64],R13D` (Type==0) + `CMP byte [RBX+0xf0],R13B` (==0) → `CALL 0x1423f3680`; `ADD RBX,0x120`; loop 2 `CMP byte [RBX+0xf0],0x1` → `CALL 0x1423f39d0` |
| Pass 1 = `BAKE_SPLAT %d`, pass 2 = `BAKE_GRIT_SPLAT %d`; `%d` is the material ID at `+0x60` | `0x1423f36a9`/`0x1423f36ad`, `0x1423f39f9`/`0x1423f39fd` | `MOV R8D,[RDX+0x60]` … `LEA RDX,[0x1455e44a0]` / `LEA RDX,[0x1455e44c0]` |
| A material is drawn only when its ID bit is set in the chunk's 32-bit mask | `0x1423f325e`–`0x1423f3264` | `MOV EAX,[RAX+0x50]` / `BT EAX,ECX` / `JNC` (ECX = `[RBX+0x60]`) |
| Byte `+0xf0` is the XML field `GritEnabled` | `0x14242caad`,`0x14242cabc` vs `0x1423f3246` | registration `LEA RAX,[0x1455e69a0]`("GritEnabled") … `LEA R8,[RDI+0x90]`; same struct registers `ID`→`+0x00`, `Type`→`+0x04`; runtime reads ID@`+0x60`, Type@`+0x64`, flag@`+0xf0` (one consistent `+0x60` shift) — **INFERRED** |
| Later draws composite over earlier (same target) | — | blend state not inspected — **INFERRED** |

**Rule:** materials are submitted in **material-set file order**, partitioned into
`Type == 0 && GritEnabled == 0` **first**, then `Type == 0 && GritEnabled == 1`. Every grit material
composites over every non-grit one; within a group, later entries composite over earlier. Materials
with `Type != 0` or a `GritEnabled` value other than 0/1 are drawn in **neither** pass.

1800's order is the same shape (`0x141de6f50`, grit-free first), but it was established independently
here; 117 additionally filters on `Type == 0`.

## 2. Default material set — proven

| claim | address | proving line |
|---|---|---|
| `LoadMaterialSet` = `FUN_1425fb200` | `0x1425fb62f` | log signature string `0x145603590` = `const struct rd3d::MaterialSet *__cdecl rd3d::CTerrainManager::LoadMaterialSet(...)` |
| The loader has **no fallback**: empty name → return null | `0x1425fb236`–`0x1425fb23f` | `MOV R8,[RDX+0x10]` / `TEST R8,R8` / `JZ 0x1425fb7b8` (returns 0) |
| `data/base/graphics/library/environment/material_sets/default_materialset.xml` is seeded as the **default value** of the field key `0x587613a5` = FNV-1a32("MaterialSetFileName") | `0x1423e1e57`–`0x1423e1ed8` | `MOV R8D,0x4c` (76 wchars) / `LEA RDX,[0x1455e7da0]` / `CALL 0x140396970` (assign) / key `LEA RAX,[0x1455e40f0]` / `LEA R8,[RDI+0x230]` / `CALL 0x1403e9650` |
| That call is a **get-with-default**: the default applies only when the document lacks the field | `0x14820dc93`–`0x14820dca7` | `CALL 0x14042d550` (find by key) / `CMP EAX,-1` / `JNZ 0x14820dcbc` (found → read); not-found arm assigns the default |
| The result is the wstring at `terrain+0x230` (length `+0x240`), loaded only if non-empty, stored at `+0x250` | `0x142479d90`–`0x142479da6` | `CMP qword [RBX+0x240],0x0` / `JZ` / `LEA RDX,[RBX+0x230]` / `CALL 0x1425fb200` / `MOV [RBX+0x250],RAX` |
| A region/province-level material-set path | — | `find material_sets` / `find materialset` over the 117 inventory: exactly **one** path literal (the default). **NOT FOUND** |

**Rule:** a 117 island that names no `MaterialSetFileName` renders with
`default_materialset.xml` (4 materials, IDs 1, 26, 7, 10). That is a *document default*, not a loader
fallback. A province-level override can only arrive through the same field in the island document.

## 3. Header gate — proven

| claim | address | proving line |
|---|---|---|
| Root element must be `Terrain` (key `0xa7ff0cae`) | `0x1423e1c8e`–`0x1423e1c9c` | `CALL 0x1403ff000` / `TEST AL,AL` / `JZ 0x1423e218f` (fail) |
| `Version` defaults to 2 | `0x1423e1c59` | `MOV dword [RBP+0x7f],0x2` |
| `Version` read as an int (key `0x5dcdd537` = FNV-1a32("Version")) | `0x1423e1ca2`–`0x1423e1cde` | `LEA RAX,[0x1454a0f00]` / `LEA R8,[RBP+0x7f]` / `CALL 0x1403fcbb0` |
| **117 gates on `Version == 2`** on the keyed path | `0x1423e1ce3`–`0x1423e1ced` → `0x1423e218f` | `CMP byte [RBX+0x40],0x0` / `JZ 0x1423e1cf3` (skip) / `CMP dword [RBP+0x7f],0x2` / `JNZ 0x1423e218f`; `0x1423e218f: XOR AL,AL` (return 0) |
| `FUN_1422f5260` is the header **field schema** (21 fields), not the gate | `0x1423e1cfd` | `CALL 0x1422f5260`; the function contains only field registrations, no compare |

So the 117 rule set's rule 0 is **`Terrain/Version == 2`**, enforced at `0x1423e1ce9/0x1423e1ced`;
an absent field takes the default 2 and is accepted.

## 4. Install detection evidence — proven

| claim | address |
|---|---|
| Product name `Anno 117: Pax Romana` | `0x14549e428` (ASCII), `0x14574bd20`, UTF-16 `0x1478c2a60` |
| Registry `HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Ubisoft\Anno 117 - Pax Romana\Language` | `0x145724cf0` |
| Branch `//Anno8/Anno117_v3_0`, build `3.0.1733841.313942` | `0x1454a4060`, `0x1454a70b0`, `0x1454a4218`, `0x1454a4050` |
| `maindata/file_h.db`, `maindata/checksum_h.db`, `maindata/ifo_checksum.db`, `maindata/{}{}.rda` | `0x1454a4338`, `0x1454a4380`, `0x145791660`, `0x145749a30`, `0x1454a4480` |
| Internal names `Anno117_prot.exe`, `Anno117_prot.pdb` | `0x157728668`, `0x15772f6a0` |

`Anno117.exe` is not a literal in the image; the on-disk name is from
[02-INDEX.md](ANNO117-02-INDEX.md) §8.2 (`Bin\Win64\Anno117.exe`, 396,163,064 B). Detection can key on
`Bin\Win64\Anno117.exe` + `maindata\file_h.db` + `maindata\checksum_h.db`.

## 5. Field-name hash — proven

`FUN_1403fe930` at `0x1403fea0c`–`0x1403fea35`: `MOV EDX,0x811c9dc5`; loop
`MOVSX EAX,byte [R8+RCX]` / `XOR EAX,EDX` / `IMUL EDX,EAX,0x1000193` / `INC RCX` / `CMP` / `JC`;
then `MOV [R14+0x10],EDX` and bucket `AND RSI,[R15+0x30]`. The readers use the hashes as immediates
(8/8 match: `Terrain` `0xa7ff0cae`, `Version` `0x5dcdd537`, `MaterialSetFileName` `0x587613a5`,
`ActiveMap` `0x7b90a5ef`, `TintMapLevels` `0xb5beb8e9`, `AllNormalMapLevels` `0xa1cc674c`,
`CoarseHeightMap` `0xa293c857`, `CoarseDisplacementMap` `0xf9e10c5f`). Nuance: the loop sign-extends
(`MOVSX`), which is identical for ASCII names and differs for non-ASCII.

## What was not established

- material `Type` (`+0x64`) meaning, `set+0x21c`, and the `+0x40` flag beyond "keyed vs packed"
  (**INFERRED**);
- the splat blend state (later-draws-over-earlier is **INFERRED**);
- a region/province material-set path — **NOT FOUND** in the binary.
