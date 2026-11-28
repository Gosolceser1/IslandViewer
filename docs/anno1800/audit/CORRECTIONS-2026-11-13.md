# Corrections ledger — 2026-11-13

Game: both        Topic: audit
Status: current
Last verified: 2026-11-13 (mtime)
Supersedes: -        Superseded by: -
Purpose: every claim that was corrected stays visible with its evidence and its label, so it cannot
come back. The rules that produced these labels are in `AGENTS.md` §"Decompiling rules". Re-verify
with:

```
python -I tools\annore\pe_unwind.py <exe> <rva>            # .pdata extent + unwind flags
python -I tools\annore\pe_unwind.py <exe> --list <lo> <hi> # every function in a range
ghidra.ps1 --game 1800 stores <func>                      # writer-side field map
ghidra.ps1 --game 1800 py-query tools\annore\fn_inspect.py <addr>   # recover+disassemble, one session
ghidra.ps1 --game 1800 py-query tools\annore\fn_inspect.py --entry --end <A> <addr>   # .pdata start Ghidra merged
ghidra.ps1 --game 1800 py-query tools\annore\find_field_sites.py <global> <off> [--lea]  # every [global+off] site
ghidra.ps1 --game 1800 py-query tools\annore\store_provenance.py <global> <site>...      # 30 instructions before a store
ghidra.ps1 --game 1800 py-query tools\annore\fn_offsets.py <off,off> <func>...            # per-function offset hits
```

Note on addresses: every VA in these images is **nine hex digits** (`0x141c36870`, not `0x141c6870`).
A truncated address looks plausible and resolves to an unmapped region (`section_of` → `?`), which is
how this ledger caught one transcription error of its own.

Labels: **CONFIRMED** (instruction + data agree), **INFERRED**, **NOT FOUND** (scan named),
**CONTRADICTED** (the old reading is disproved).

| # | old claim | status | who is right, and the evidence |
|---|---|---|---|
| 1 | `settings+0xbc` is `ClusterViewDistance` (perf doc R² formula) | **CONFIRMED (old claim wrong)** | `+0xbc` is `PropFadeDistanceMultiplier`; `ClusterViewDistance` is `+0xa8` (linear) with its square at `+0xac`. See §1 |
| 2 | the LOD ladder compares a linear distance and the "10,000" band is 10,000 m | **CONFIRMED (old claim wrong)** | the ladder table holds **squares**; the `10000.0` literal is in the squared domain = 100 m. See §2 |
| 3 | per-frame prop level comes from `settings+0xd4…` alone | **INFERRED** (measured, writer not found) | the pick happens in `AssignTerrainInstanceLodLevels 0x141da6d90` and the effective multiplier measured on two captures is `FOVDistanceScale²`, not the XML's 20. Runtime writer **NOT FOUND** — see §3 |
| 4 | `0x141daa5b0` is a function entry; and separately, that it is "inside `FUN_141daa270`" | **CONTRADICTED** | it is a function start (water-renderer **vtable slot 9**, a `CALL` target) but has **no `.pdata` record**; and it is **not** inside `FUN_141daa270`, whose flow ends at `0x141daa449`. Slots 3, 4 and 9 all live in that `.pdata` gap. See §4 |
| 5 | 117 names taken from the 1800 overlay | **ADOPTED (already fixed)** | `names_overlay_path()` is per game; `names-117.json` does not exist = no 117 names applied. Any pre-split 117 `named.tsv` is void. See §5 |
| 6 | 117 texture budget: -150 MiB and (mem - 8 GiB)/{10,20,40} terms | **CONFIRMED (2026-11-14)**: both terms and the value - the memory is the adapter's DedicatedVideoMemory | immediates confirmed, and DAT_1474f56c8+0x128 is now identified (see §6): 0x142365437 MOV [RDI+0x128],RAX copies DXGI_ADAPTER_DESC+0x10 off a 0x128-stride record. So the term is (VRAM - 8 GiB)/{10,20,40} |
| 7 | `ProcessSessionCreateTerrain`'s only reference `0x14a5ad7dc` is "outside `.pdata`" | **CONTRADICTED** | `.pdata` covers it: `0x14a5ad720..0x14a5ad91d`. The containing function just has no name. See §7 |
| 8 | BezierPath point record: `w` at `+0x24` | **NOT FOUND as stated** | no file named `READERS-117-1800.md` exists; both games' `BEZIERPATH.md` already say `d` `+0x24` (8 B), `w` `+0x2C` (4 B). See §8 |
| 9 | `Grass`/`Pebble` (types 2,3) are faded with `d² · PropFadeDistanceMultiplier` | **CONTRADICTED** | they jump past the multiply (`0x141da7005 JBE 0x141da7020`), so their factor is **1.0**. See §9 |
| 10 | "something rewrites `settings+0xbc` per frame/camera" | **NOT FOUND (no writer)** | all 145 refs to the singleton → 113 functions → 13 `+0xbc` rows → the 4 stores write **other** objects. See §10 |
| 11 | the tier array at `settings+0x198` is copied into `settings+0x90` | **copy PROVEN to run, site NOT FOUND** | live tier `30/60/100/200/1000` + `+0xbc=20` ≠ constructor defaults `20/60/140/200/400` + `0.01`; the only candidates are 3 byte-pair hits in `.text1` (no Ghidra functions there). See §11 |
| 12 | `GetTerrainLodRadius`'s return | **CONFIRMED (formula) / second candidate (role)** | `R = (view[0x100]<<5) / (K · 2 tan(fov·0.5))`; with the live tier it binds only if `K > 216`, and the type mix explains the fit first. See §12 |
| 13 | the waterfall born row is `(material, stagger, lifetime, 1)` (`ENGINE-WATERFALLS` §3.1 before 2026-11-14) | **CONTRADICTED** | `FUN_141ede840` packs the **low byte of `P_Starts`** as the red lane (`bVar2 = *(byte*)(record+0)` at the texel store), and `functions_particle.fxh:292-294` reads `.r * 255` as `born` and `.b * 255` as `lifespan`; the material travels in the scale texel's `w`. `WaterfallTextures.cs` and the doc now write the start frame |
| 14 | the waterfall draw line prints `scene.Emitters.Count` as its instance draws | **CONTRADICTED** | on `campaign_moderate_player01_01` the old line printed `69 instance draw(s)` while only the 25 emitters of the two atlas streams had a resolved texture; the pass's own `_draws.Count` is printed now (`25 of 69`, and `69 of 69` once the movie streams resolve) |
| 15 | four shipped waterfall streams have no atlas and cannot be drawn | **CONTRADICTED** | `waterfall_falling_white_bottom`, `..._bottom_new`, `waterfall_hit_bottom_new` and `..._new_02` declare `MovieTexPath` + `MovieFPS` and no `TexturePath`: they are movie particles (`ENGINE-WATERFALLS` §5.4) and sample `effects_particle_water_02_anim_0.dds` / `_05_anim_0.dds` (3328x256 = 13 frames, 9728x256 = 38 frames, BC7) |

---

## 1. `+0xa8` = ClusterViewDistance, `+0xbc` = PropFadeDistanceMultiplier

**Writer-side evidence** (`stores 141c72190`, `Anno1800.exe`). The serializer recomputes every squared
cache after reading the linear values, and the store pattern fixes which field is which:

```
0x141c723eb  [RCX+0x04] <- RCX[0x00]²
0x141c723fb  [RCX+0x0C] <- RCX[0x08]²
0x141c7240b  [RCX+0x14] <- RCX[0x10]²
0x141c72419  [RCX+0x1C] <- RCX[0x18]²     <- ClusterViewDistance²  (tier+0x18 = settings+0xa8)
0x141c72429  [RCX+0x44] <- RCX[0x30]²
0x141c72439  [RCX+0x48] <- RCX[0x34]²
0x141c72449  [RCX+0x4C] <- RCX[0x38]²
0x141c72459  [RCX+0x50] <- RCX[0x3C]²
0x141c72469  [RCX+0x54] <- RCX[0x40]²     <- the five LOD squares
```

`RCX` is the tier record; the record sits at `CEngineSettings+0x90`, so tier `+0x18` = settings
`+0xa8` and tier `+0x2C` = settings `+0xbc`. The base was pinned independently by slot 10
(`MinimumObjectSizeInPixels`, `+0xb8`) in `docs/anno1800/ANNO1800-17-GRAPHICS-SETTINGS.md` §3,
whose per-name table (`param_1+6` → `+0xa8`, `param_1+0xb` → `+0xbc`) agrees with the store pattern.

A third, independent instruction settles the *consumer* side: the prop fade multiplies the squared
distance by this field —

```
0x141da700e  MULSS XMM2,[RAX+0xbc]      ; dist2 *= settings+0xbc  (= tier+0x2c = PropFadeDistanceMultiplier)
```

(`docs/anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md`, recorded there before this ledger existed and
re-verified by the store pattern above.) Three sources — writer, name table, consumer — agree, so
`+0xbc` is **CONFIRMED** as `PropFadeDistanceMultiplier`.

**Consequence for the perf formula.** `settings[0x9c]` is the square of the field at `+0x98`
(`ObjectViewDistance`), so dividing a *squared* distance by the *linear* multiplier at `+0xbc` is
dimensionally consistent:

```
R² = min(Radius², settings[0x9c] / settings[0xbc]);   // ObjectViewDistance² / PropFadeDistanceMultiplier
```

The old line labelled `+0xbc` "ClusterViewDistance" purely from the order of the XML key strings —
the failure mode rule 4 exists to prevent.

## 2. The LOD ladder is squared, and the fade band is 100 m

Stores `0x141c72429…0x141c72469` above put `LOD0..4` at settings `+0xc0,+0xc4,+0xc8,+0xcc,+0xd0`
and their squares at `+0xd4…+0xe4`.

The consumer side, at instruction level (`fn_inspect 141e50380`, `Anno1800.exe`):

```
141e503aa  LEA RAX,[R9+0xd4]        ; ladder base = settings+0xd4   (R9 = [0x1462bc5e8])
141e503b1  MOV EBX,0x5              ; five entries
141e503c0  MOVSS XMM0,[RAX]         ; XMM0 = LODi²
141e503c4  COMISS XMM0,XMM2
141e503c7  JA  0x141e503d9          ; if LODi² > arg then level = i   (arg is a SQUARED distance)
...
141e50403  MOVSS XMM1,[R9+0x9c]     ; XMM1 = settings+0x9c = ObjectViewDistance²
141e5040c  COMISS XMM2,XMM1         ; d² > OV² ?
141e50412  MOVAPS XMM0,XMM1
141e50416  SUBSS  XMM0,[0x14550df94]   ; f0 = OV² - 10000.0
141e50445  MOVSS  XMM1,[0x14550d868]   ; 1.0
141e50455  SUBSS  XMM1,XMM0            ; fade = 1 - saturate((d²-f0)/(OV²-f0))
```

Both literals decoded with `ghidra.ps1 const`: `0x14550df94` = **10000.0**, `0x14550d868` = **1.0**.
Because every operand in that expression is a squared distance (`OV²` at `+0x9c`, `d²` in XMM2),
the 10,000 is **10,000 m² = 100 m**.

Two consequences that were wrong before:

1. the index is the first `i` with `d² < LODi²`, and **LOD0 is a member of the ladder**, not a
   floor applied afterwards;
2. the fade band is **100 m**, not "a 10,000-unit band".

## 3. The per-frame prop level — measured, not proven

`AssignTerrainInstanceLodLevels 0x141da6d90` is where the per-instance level and the fade are
computed; it feeds `SelectTerrainLodByDistance` and `QueueTerrainMeshUpdateJob`
(`docs/anno1800/engine/PERFORMANCE.md` §… `0x141da6d90`).

- **INFERRED (measured):** on captures `100367` and `125265` the multiplier that reproduces the
  frame is `FOVDistanceScale²` (`cFOV.w²`), not the shipped XML value 20.
- **NOT FOUND:** the runtime **writer** of that multiplier. Searched: the decompiled corpus for
  stores to the multiplier field, and the immediate/`movss` byte patterns in the prop block; the
  XML serializer is the only proven writer of the *shipped* value. A live read of the field after
  load is the reproducible next step (read-only `ReadProcessMemory`, no breakpoints).
- The cull is at `ObjectViewDistance² / multiplier` and the fallback is the finest shipped level;
  both come from `0x141da6d90`'s own instructions, not from the capture.

## 4. `0x141daa5b0` — a vtable slot target with **no `.pdata` record**, and not inside `FUN_141daa270`

```
python -I tools\annore\pe_unwind.py Anno1800.exe 1daa5b0
    no RUNTIME_FUNCTION covers this RVA
python -I tools\annore\pe_unwind.py Anno1800.exe --list 1daa000 1dab000
    0x1daa200..0x1daa267   (record)
    0x1daa270..0x1daa44a   (FUN_141daa270)
    0x1daa600..0x1daa620   (next record)      <- gap 0x1daa44a..0x1daa600
```

`fn_inspect 141daa270` disassembles the body and stops at `0x141daa449` (`RET`, then `CALL`+`INT3`
padding), so **`0x141daa5b0` is not inside `FUN_141daa270`** — that part of the note is right.

The rest needs care, and the evidence points the other way from "not a function start":

- `docs/anno1800/ANNO1800-16-RENDERER-CORE.md` / `RD3D-VTABLES.md` record the water
  renderer's **vtable slot 9 = `0x141daa5b0`**, and slots 3 and 4 as `0x141daa450` (Shutdown) and
  `0x141daa570` (ready gate). All three lie in the same `.pdata` gap. A vtable slot is a call
  target, which rule 2 accepts as a function start.
- An x64 **leaf** function that pushes nothing and touches no non-volatile register needs no
  `RUNTIME_FUNCTION`; that is exactly what a group of small renderer methods looks like.

So the defensible statement is:

> `0x141daa5b0` is a function start (water-renderer vtable slot 9; the clock update
> `this+0x40 += (deviceRefresh/…)·…` runs at `0x141daa5da..0x141daa5ef`) that has **no
> `RUNTIME_FUNCTION`**. Its extent must be derived from flow, not from `.pdata`, and it must not be
> cited as "inside `FUN_141daa270`".

Status: **CONTRADICTED** for "inside `FUN_141daa270`"; **CONTRADICTED** for "not a function start"
(a vtable slot makes it one); **CONFIRMED** for "no `.pdata` record".

**Affected documents** now carry the address with this caveat:
`docs/audit/EXE-DATA-CROSSREF-2026-11-12.md` (`cWaveTime` row),
`docs/anno1800/water/ANNO1800-WATER.md` (old WATER-ANIMATION-SPEC-2026-11-12),
`docs/anno1800/ANNO1800-16-RENDERER-CORE.md` (slot 9),
`docs/anno1800/ANNO1800-16-RENDERER-CORE.md` (slot 9).

## 5. Cross-game name leakage — already fixed, checked here

`tools\annore\ghidra_session.py::names_overlay_path()` selects `names.json` for 1800 and
`names-117.json` for 117; `names-117.json` is **absent**, which is the correct state ("empty until a
117 name is proven"). `docs/anno1800/engine/PERFORMANCE.md` §"Trap that was hit" records the
original defect with the byte evidence (`Anno117.exe 0x141de21d0: 48 89 42 68`), and states that a
117 `named.tsv` produced before the split is unusable.

Rule applied: a 117 name may only come from a 117 scope string plus the `LEA` that loads it. Every
117 row in that document's "First 117 anchors" table satisfies this (string address + `LEA` site +
containing function).

## 6. The 117 texture budget — one term unverified

`ENGINE-PERFORMANCE-DECOMPILED.md` §… (`0x1423fd460`, `rd3d::CTextureStreaming::UpdateEngineSettings`):

| term | status |
|---|---|
| `{0x600, 0x28a, 500} × 0x100000` = 1536 / 650 / 500 MiB, index from `DAT_14735b4f0+0x1e8` clamped to 2 | **CONFIRMED** (immediates) |
| `−0x9600000` (150 MiB) when `param_4+0x16dc == 1`; `min(−0xfa00000, level<<0x13)` when `== 2` | **CONFIRMED** (immediates + branch) |
| `(*(u64*)(DAT_1474f56c8 + 0x128) − 0x200000000) / {10,20,40}` when `+0x16db` is set | arithmetic **CONFIRMED**, and the value is now **CONFIRMED (2026-11-14)**: it is the selected adapter's `DXGI_ADAPTER_DESC.DedicatedVideoMemory` | `0x142365437 MOV [RDI+0x128],RAX` with `RAX=[R12+0x10]`, `R12 = R9 + EDX*0x128` (`0x1423653fb IMUL R12,RAX,0x128`) — descriptor layout exactly: `+0` VendorId → `[RDI+0x114]` (vendor switch `0x1002/0x10de/0x8086`), `+4` DeviceId → `+0x118`, `+8` SubSysId → `+0x11c`, `+0x10` = DedicatedVideoMemory → `+0x128`; filled from `GetDesc` (`0x154d28c97 MOV RAX,[RSP+0x150]`). So the term is `(VRAM − 8 GiB)/{10,20,40}` — VRAM, not system memory |

The document now says so at the claim. Do not restate "mem − 8 GiB" as if the source of `mem` were
known.

## 7. `ProcessSessionCreateTerrain`'s reference in 117 is *inside* a function

```
python -I tools\annore\pe_unwind.py Anno117.exe a5ad7dc
    .pdata begin=0xa5ad720  end=0xa5ad91d  size=0x1fd  unwind=0x690a6cc  TERMINATION
```

So the containing function is `Anno117.exe!0xa5ad720 (0x14a5ad720)` — unnamed, no corpus name, but a
real `.pdata` function, and the string reference at `0x14a5ad7dc` lies at `+0xBC` inside it. The
earlier wording ("outside `.pdata`, containing function unknown") is corrected; what remains open is
only whether `0x14a5ad7dc` is an instruction boundary (it is a `LEA`-style byte-scan hit, so it must
be read in the same session that disassembles `0x14a5ad720`).

## 8. BezierPath point record — no such file, and the offsets already agree

There is **no** `READERS-117-1800.md` in this repository (`glob **/READERS-117-1800*.md` → none).
The two documents that do carry the point record both already state the corrected layout:

| doc | `d` | `w` | evidence |
|---|---|---|---|
| `docs/anno1800/BEZIERPATH.md` §4.1 | `+0x24`, 8 B | `+0x2C`, 4 B | per-field serializer `LEA`s; stride 60 = 0x3C |
| `docs/anno117/BEZIERPATH.md` (§ point table) | `+0x24`, 8 B | `+0x2C`, 4 B | `0x142280b70` → `0x142280f20`, tag strings `d` `0x14549c834`, `w` `0x14549c8e4` |

Both also state that `p/i/o/u0` are 12-byte vec3 at `+0x00/+0x0C/+0x18/+0x30`. So the swap the note
describes is **not present** in these files. If a `READERS-117-1800.md` exists outside this repo, it
needs the table above; nothing here requires an edit beyond this record.

---

## 9. `Grass`/`Pebble` do **not** use the prop multiplier

```
141da6ff3  MOVAPS XMM2,XMM5            ; XMM2 = d²
141da6ff6  CMP dword ptr [RSI+0x18],0x7
141da6ffa  JZ  0x141da7018             ; type 7 -> XMM2 = d² * 240.0 ([0x14550de54] = 0x43700000)
141da6ffc  MOV ECX,dword ptr [RSI+0x1c] ; Prop/Type
141da6fff  LEA EAX,[RCX-2]
141da7002  CMP EAX,0x1
141da7005  JBE 0x141da7020             ; types 2,3 -> skip the multiply (factor = 1.0)
141da700e  MULSS XMM2,dword ptr [RAX+0xbc]
```

Corrected in `docs/anno1800/ANNO1800-11-VEGETATION.md` (its type table had 2,3 in the
multiplier row). Consequence for any fit that mixes prop types: grass and pebble instances carry a
factor of 1.0 while every other type carries `settings+0xbc`, so a single fitted multiplier over a
mixed population is not identifiable.

## 10. No runtime writer of `settings+0xbc` exists — **confirmed live**

**Measured 2026-11-13 on a running session** (`tools\annore\live_dump.py`, read-only
`ReadProcessMemory`, pid 26528):

```
tier (CEngineSettings+0x90), live:
  +0x090 ViewDistance 1250      +0x098 ObjectViewDistance 1000   +0x0a8 ClusterViewDistance 1125
  +0x0bc PropFadeDistanceMultiplier 20                            +0x0b8 MinimumObjectSizeInPixels 6
  LOD0..4 = 30 / 60 / 100 / 200 / 1000   (squares 900/3600/10000/40000/1e6)
  settings+0x80 = 0,  settings+0x84 = -1 (no LOD override)
  camera fov = 0.785398 rad (45 deg)
  OV²/m = 50000  ->  effective distance 223.6 m
```

So the field holds the **shipped XML value 20**, not 0.5 and not the constructor default 0.01.
That matches the static result below, and it means the capture-fit's `0.494`/`0.733` is not this
field: the only lens-dependent term in the expression is `radius²` (§12).

Static scan (rule 8): 145 RIP-relative references to `0x1462bc5e8` → 113 containing functions → every
instruction with a `+0xbc` operand (13 rows). The four stores each write a different object:

| site | real target | proof |
|---|---|---|
| `0x141c913ff MOV [RBX+0xbc],ECX` | nibble bit-packing into a flag struct | `AND/SHR/OR` at `0x141c9138a..f6`; in `.pdata` function `0x1c9133f`, not `FUN_141c90dc0` |
| `0x141dc4307 MOVSS [RBX+0xbc],XMM8` | camera/viewport struct | same block writes `1/w` at `+0xa8`, `1/h` at `+0xac` |
| `0x141e67d1d MOVSS [RDI+0xbc],XMM14` | `RDI = RCX+0x60`, float run from `[R8+0x4dc8]` | `0x141e678d4 LEA RDI,[RCX+0x60]` |
| `0x141e86909 MOV [RBP+0xbc],0x3f000000` | stack constant block (writes `0.5`, `1.0`, `0x20`) | `RBP` is the frame's block builder |

So the field is written only by the XML deserializer, in place, into the tier array. The capture
discrepancy therefore cannot be a hidden writer; see §12 for the term that does vary per frame.

## 11. The tier array is `settings+0x198`, stride `0x58`, written in place — the `+0x90` copy is open

```
141c35339  MOV R12D,0x5                    ; at most 5 tiers
141c3534d  MOV RAX,0x2e8ba2e8ba2e8ba3      ; magic for /0x58
141c35390  MOV R15,[R13+0x198]             ; array begin (R13 = the settings object)
141c35397  ADD R15,R14                     ; &tiers[i]
141c35413  MOV RCX,R15                     ; record
141c35416  CALL 0x141c72190                ; serializer writes the record in place
141c354b8  ADD R14,0x58                    ; stride
```

Object identity: the settings constructor allocates `0x1b8` (`0x141c3f7ff MOV ECX,0x1b8`), calls the
tier constructor with `this+0x90` (`0x141c34deb LEA RCX,[RDI+0x90]`) and takes `this+0x198`
(`0x141c34f90 LEA R9,[RDI+0x198]`). The parser is a **virtual** method — `FUN_141c35560` is
referenced only from vtable slot `0x1451f1998`.

**NOT FOUND:** the 0x58-byte copy `tiers[i] → settings+0x90`. Scans: all `+0x90` operands in the 113
functions (80 rows, `LEA` included); no `MOVUPS/MOVDQA` run into `+0x90..+0xe0` targets the settings
(the only such runs are stack constant blocks in `FUN_141ec3b70` / `FUN_141e86360`); the settings
methods at `0x141c36870`, `0x141c36c20`, `0x141c36c70`, `0x141c36e00`, `0x141c36eb0`, `0x141c363d0`,
`0x141c36680`, `0x141c366e0`, `0x141c367a0`, `0x141c356d0`, `0x141fbefc0` touch none of
`+0x90/+0x198/+0xbc`; a byte co-occurrence scan for a `+0x90` and a `+0x198` displacement within
0x60 bytes over every executable block returned **3 pairs, all inside `.text1`**
(`0x14a21b560`, `0x14b7f3503`, `0x14edd4bc6`) — a 320 MB executable block where the Ghidra project
has **no functions**, so they cannot be confirmed in place (decoding from a guessed start there yields
garbage, e.g. `RET 0x155e`).

**PROVEN to run, though** — measured live: the constructor writes `20/60/140/200/400` and
`0.01f` (`0x141c72123 MOV dword [RCX+0x2c],0x3c23d70a`), while the running session reads
`30/60/100/200/1000` and `20`. Something rewrote the tier between construction and load, and it is
**not** one of the analysed `.text` functions above. The three `.text1` candidates are the only
leads; confirming one needs either `.text1` analysis (function creation there) or a read-only
before/after read of the tier across a quality-level change.

## 12. `GetTerrainLodRadius` — `K` measured; one input still unresolved

Measured live 2026-11-13 (`live_dump.py`, tier `OV = 1000`, `multiplier = 20`):

```
K inputs: obj 0x176CF7BEC70  [+0x18]=3840  [+0x1c]=2160   settings+0x16c = -0.3   settings+0xb0 = 1.75
K = 0.346561        (= powf(2, -0.3) * 512/1200)
camera fov = 0.65 rad (37.24 deg)      [view+0x100] = 1   <-- inconsistent
```

`K` is now closed: `0x141de3b60` computes `K = powf(2.0, settings+0x16c) · (512.0 / min(X, 1200.0))` with
`X = [obj+0x1c]`, scaled by `sqrt(settings+0xb0·2304000 / ([obj+0x1c]·[obj+0x18]))` when the screen
area exceeds `settings+0xb0·2304000` (constants `0x14550e010`=2304000, `0x14550df24`=1200,
`0x14550da48`=2.0, `0x14550ded0`=512; `0x1443fe4c0` is the `powf`). With 3840×2160 the clamp lands
exactly on 1200.

**The radius itself is undecided by one field.** `R = (view[0x100]·32) / (K·2tan(fov/2))`:

| if `[view+0x100]` is | R | R² | min() picks |
|---|---:|---:|---|
| **1** (what the chain returned) | 137 m | 18,774 | **radius** (137 m < 223.6 m) |
| **39** (= ViewDistance 1250 / 32) | 5,334 m | 2.8e7 | `OV²/m` (223.6 m) |

`[view+0x100] = 1` is implausible as a distance and **inconsistent with the tier's own
`ViewDistance = 1250`**, which is `39 × 32` — exactly the `<< 5` scale the code applies. So the
chain `[0x1462bc740]→+8→+0x80→+0x10→[0]` most likely resolved a placeholder/UI view rather than the
active session view in this frame (the game was not rendering an island at the time). Until that
object is identified while a session is actually drawing, both readings stand; the code path and `K`
do not.

One further bound: the function's **fallback** when the view is missing is `0x14550dd50` =
**32.0** (not a value in the thousands), which suggests the function's output scale is tens-to-
hundreds, i.e. closer to the `[view+0x100] = 1` reading (R = 137 m) than to the `39` reading
(R = 5,334 m). If the radius is ~137 m it *does* win the `min()` against 223.6 m, and a fit that
assumes a pure `OV²/m` threshold would report an effective multiplier of
`OV²/R² = 1e6/18,774 = 53`, not `0.494`. **Neither number is mine to assert** — the fit's own model
(distance definition, threshold, OV) is not recorded here — so this stays an explicitly open
comparison rather than a conclusion.

```
141eba193  MOVSS XMM0,[RAX+0x13c]         ; camera FOV, RAX = [0x1462bc808]
141eba19b  MULSS XMM0,[0x14550d700]       ; * 0.5      (const = 0.5f)
141eba1a3  CALL 0x144b9b450               ; tanf(fov/2)
141eba1a8  MOV EAX,[RBX+0x100]            ; view distance  <-- the unresolved field
141eba1b1  SHL EAX,0x5                    ; * 32
141eba1bc  CALL 0x141de3b60               ; GetTerrainLodPixelScale -> K   (now measured: 0.3466)
141eba1c1  ADDSS XMM7,XMM7                ; 2 tan(fov/2)
141eba1c5  MULSS XMM0,XMM7
141eba1ce  DIVSS XMM6,XMM0                ; R
```

## 12b. RenderDoc: what it can and cannot add here

The playbook route that produced the old captures (`engine.ini` `RenderEngine.LoadRenderDocDLL`)
is **measured dead in this build** (`RENDERDOC-CAPTURE.md`), and the config is back to
`"LoadRenderDocDLL": false` with no `renderdoc.dll` in `Bin\Win64`. Injection into the running game
was tried on 2026-11-13 and **refused**, exactly as `how/how_capture_frame` predicts for a process
that has already created its `ID3D12Device`:

```
renderdoccmd inject --PID=26528 -c ...\anno
  Injecting into PID 26528
  Launched as ID 38920        (exit 1, no .rdc written)
```

A capture therefore requires a **relaunch under RenderDoc** (route B/C in the playbook,
*Capture Child Processes* on, then `F12` on a loaded island). Nothing in the capture is needed for
§9/§10 — those are settled — but it *would* settle §12 (`K`, and the per-draw `cbPropCull` /
per-instance LOD). `tools\annore\live_dump.py` reads the same constants out of the live process
without the 0.7–2.5 GB capture, which is why it was used instead.

## 13. The `Bin\Win64` DLLs contain no engine code

Asked to run the same analysis on the games' DLLs. Scanned every file in both `Bin\Win64` folders
(ASCII + UTF-16LE, `tools\annore\bin_scan.py`, 40 MB cap) for the engine markers
`ClusterViewDistance`, `PropFadeDistanceMultiplier`, `QualityLevel`, `LODDistances`,
`TerrainMeshClusterTree`, `CTextureStreaming`, `UpdateEngineSettings`, `rd3d::`:

| folder | hits |
|---|---|
| Anno 1800 `Bin\Win64` | **0** across all modules (`libcef.dll` 183 MB and the exe skipped by the size cap; `libcef` is Chromium and contains no Anno strings) |
| Anno 117 `Bin\Win64` | **1**: `Jolt.dll` → `JobSystemThreadPool` (its own export, already analysed) |

The modules present are third-party only: `libcef`/`chrome_elf`/`python35` (UI browser), `dxcompiler`/
`dxil`/`d3dcompiler_47`, `GFSDK_Aftermath`, `upc_r2_loader64` (Ubisoft), Steamworks, `bink2w64`,
`sl.*` + `nvngx_*` + `libxess*` + `amd_fidelityfx*` (DLSS/XeSS/FSR/Streamline), `Jolt.dll`.

**Consequence:** the engine — and therefore the `CEngineSettings` writer of §11 — exists **only** in
`Anno1800.exe` / `Anno117.exe`. No DLL can be the missing copy site, so the `.text1` lead in §11 stands.

---

## Tooling caveat found while checking §2 — `.pdata` ends are not function ends here

`Anno1800.exe` declares `0x1e50380..0x1e503a6` (38 B) for `SelectTerrainLodByDistance`, yet the
function's flow runs past that: `0x141e503a6 MOV [RSP],RBX` is its second basic block and the body
continues to `0x141e50493+`. The same truncation shows up around `0x1daa44a` (§4). So in these
protected images:

- `.pdata` **begin** is a reliable function start (rule 2 stands);
- `.pdata` **end** is a hint only — the recorded `EndAddress` can fall inside the body.

Consequence: `pe_unwind.py` answers "is this a function start?" well, and "how long is the function?"
badly. Extents must come from flow (`fn_inspect.py`, which decodes from the entry and stops at the
next entry or the first non-instruction), which is also why a `.pdata` gap does not by itself prove a
region contains no function.

**Correction 2026-11-24 (Anno 1800) - the ends are not truncated; the function is chained.** The
entries after `0x1e50380` carry `UNW_FLAG_CHAININFO` (0x4): `0x1e503a6..0x1e5042e` and
`0x1e50493..0x1e50498` each chain to `0x1e50380` (`pe_unwind.py 141e503a6 141e50493`: `ENTRY 0x1e50380`,
`chained: 0x1e503a6 -> 0x1e50380`). The flow past `0x1e503a6` is the same function's next chunk, and
every chunk's `EndAddress` is right. The earlier `pe_unwind.py` read flag 0x4 as an exception handler
and could not show this; it now follows chains (66,456 of 279,568 entries are chunks, every one of
them followed by a valid parent RUNTIME_FUNCTION). So:

- a `.pdata` begin is a function start **only if its entry is not chained** - `RULES.md` rule 2 is
  amended to say so;
- a function's extent is the union of its chain's chunks (`pe_unwind.py --list` prints `chunk-of=`);
  flow-based extents (`fn_inspect.py`) remain the cross-check.

---

## Open items created by this ledger

| item | next check |
|---|---|
| §3 / §12 the lens term vs the multiplier in the capture fit | substitute each capture's `ObjectViewDistance`, `view[0x100]`, `K` and `fov` into `min(OV²/m, R²)` and compare with the measured threshold; needs capture constants, not code |
| §4 whether `0x141daa5b0` is a `.pdata`-less function or mid-region code | `fn_inspect 141daa5b0` (same session) + read the water-renderer vtable slot 9 bytes |
| ~~§6 the identity of `DAT_1474f56c8+0x128`~~ | **closed 2026-11-14** - it is `DXGI_ADAPTER_DESC.DedicatedVideoMemory` (§6); no further work |
| §7 whether the string ref is an instruction boundary | `fn_inspect 14a5ad720`, look for the `LEA` at `+0xBC` |
| §11 the `tiers[i] → settings+0x90` copy | disassemble the whole settings vtable from `0x1451f18xx`; or find a caller of the tier constructor `FUN_141c720f0` other than `0x141c34df2` |
