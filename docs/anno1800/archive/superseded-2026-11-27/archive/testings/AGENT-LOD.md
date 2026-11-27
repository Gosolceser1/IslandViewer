# AGENT-LOD — how `LODDistances` is stored and consumed in Anno1800.exe

Game: 1800        Topic: archive
Status: historical
Last verified: 2026-11-06 (mtime)
Supersedes: -        Superseded by: -

Scope: RD3D renderer, shipped `data/config/engine/enginesettings/default.xml` →
`rd3d::CEngineSettings` (global pointer `DAT_1462bc5e8`). All addresses are VAs in
`Anno1800.exe` (image base 0x140000000), read with `-noanalysis -readOnly`.

---

## 1. The XML loader and the exact field layout — PROVEN

### 1.1 Strings (VA, in `.xtext`, file offset = VA − 0x140000000 − 0x1000 + 0x4EC8600)

| String | VA | file offset |
|---|---|---|
| `LODDistances` | `0x1451E90E8` | `0x51E86E8` |
| `LOD%d` | `0x1451E90DC` | `0x51E86DC` |
| `ViewDistance` | `0x14515FE80` | — |
| `ObjectViewDistance` | `0x1451E9028` | `0x51E8628` |
| `ClusterStartDistance` | `0x1451E9058` | — |
| `ClusterViewDistance` | `0x1451E9040` | — |
| `TerrainCacheSizeFactor` | `0x1451E9088` | — |
| `DClusterCacheSizeFactor` | `0x1451E9070` | — |
| `MinimumObjectSizeInPixels` | `0x1451E90C0` | — |
| `PropFadeDistanceMultiplier` | `0x1451E90A0` | — |
| `QualityLevel%d` | `0x1451E3A80` | — |
| `EngineSettings` | `0x1451E3A60` | — |

Note: none of these are *defined* string data in the Ghidra DB (`xref` by string term
returns 0 for them, `TOTAL_STRINGS=1157`), so `xref` is useless here. They were
located by scanning the on-disk image for the ASCII bytes and mapping file offset → RVA via
the PE section table (`.xtext` VA `0x04EC9000`, raw `0x4EC8600`), then the LEA sites were
found by scanning all executable sections for RIP-relative operands that resolve to those VAs.

### 1.2 Call chain

```
CRenderEngine::Create 0x141C3F7B0
  └─ ReadEngineSettingsXml 0x141C35170                       (parses the file, dispatches groups)
       ├─ 0x141C35A80 -> jmp 0x14F8DA980
       ├─ 0x141C35B60 -> jmp 0x14F8DB090
       ├─ 0x141C35C60 -> jmp 0x14F8DB900
       ├─ 0x141C35DC0 -> jmp 0x14F8DC270
       ├─ 0x141C35EB0 -> jmp 0x14F8DCD00
       └─ 0x141C35FF0 -> jmp 0x14F8DD560
  └─ 0x141C352E0  parses the <EngineSettings> element        ("EngineSettings" @ 0x141C35308)
       └─ per-tier loop 0x141C35339..0x141C354BC              ("QualityLevel%d" @ 0x141C3539D)
            └─ 0x141C72190  parses ONE QualityLevel block    (rcx = tier struct, rdx = XML node)
```

`0x141C72190` is the only code that touches `LODDistances` (LEA at `0x141C72252` and
`0x141C723A1`); the only other reference is `LOD%d` at `0x141C72283`.

### 1.3 The per-quality tier struct (size 0x58) — field map from 0x141C72190

| Offset | XML name | Evidence (LEA of the destination into `r8`) |
|---|---|---|
| +0x00 | `ViewDistance` | `0x141C721B5` (`mov r8,rcx`), `0x141C721B8` |
| +0x04 | ViewDistance² (cache) | `0x141C723E2`–`0x141C723EB` |
| +0x08 | `ObjectViewDistance` | `0x141C721C7` `lea r8,[r15+8]` |
| +0x0C | ObjectViewDistance² | `0x141C723F1`–`0x141C723FB` |
| +0x10 | `ClusterStartDistance` | `0x141C721DA` `lea r8,[r15+0x10]` |
| +0x14 | ClusterStartDistance² | `0x141C72401`–`0x141C7240B` |
| +0x18 | `ClusterViewDistance` | `0x141C721ED` `lea rbx,[r15+0x18]` |
| +0x1C | ClusterViewDistance² | `0x141C72411`–`0x141C72419` |
| +0x20 | `TerrainCacheSizeFactor` | `0x141C72203` `lea r8,[r15+0x20]` |
| +0x24 | `DClusterCacheSizeFactor` | `0x141C72216` `lea r8,[r15+0x24]` |
| +0x28 | `MinimumObjectSizeInPixels` | `0x141C72229` `lea r8,[r15+0x28]` |
| +0x2C | `PropFadeDistanceMultiplier` | `0x141C7223C` `lea r8,[r15+0x2c]` |
| **+0x30** | **`LODDistances/LOD0`** | loop, `0x141C7226B` `lea r14,[r15+0x30]` |
| **+0x34** | **`LOD1`** | `0x141C7238B` `add r14,4` |
| **+0x38** | **`LOD2`** | idem |
| **+0x3C** | **`LOD3`** | idem |
| **+0x40** | **`LOD4`** | idem |
| **+0x44** | **LOD0²** | `0x141C7241F`–`0x141C72429` |
| **+0x48** | **LOD1²** | `0x141C7242F`–`0x141C72439` |
| **+0x4C** | **LOD2²** | `0x141C7243F`–`0x141C72449` |
| **+0x50** | **LOD3²** | `0x141C7244F`–`0x141C72459` |
| **+0x54** | **LOD4²** | `0x141C7245F`–`0x141C72469` |

The LOD loop (verbatim shape, `0x141C7224F`–`0x141C72392`):

```
r8d = 0                              ; 0x141C7224F
if (!xml.has("LODDistances")) goto end  ; 0x141C72252 / 0x141C7225C / 0x141C72263
r14 = tier + 0x30                    ; 0x141C7226B
loop:                                ; 0x141C72280
  name = sprintf("LOD%d", i)         ; 0x141C72283 (call 0x1400514D0)
  getFloat(xmlNode, name, &dest=r14) ; 0x141C722ED (call 0x14008BB90)
  i++                                ; 0x141C72389
  r14 += 4                           ; 0x141C7238B
  if (i < 5) goto loop               ; 0x141C7238F / 0x141C72392
```

So **tier stride for LOD is 4 bytes, 5 entries, LOD0 first (lowest address)**.

The squaring block `0x141C723D5`–`0x141C72469` is guarded by
`cmp byte ptr [rdi+0x91],0 / je 0x141C7246F` (`0x141C723D5`), i.e. the squared caches at
+0x04/+0x0C/+0x14/+0x1C and +0x44..+0x54 are only (re)computed for one parser mode. The
existence of these caches proves the engine intends **squared-distance comparisons**
(no `sqrt` at query time) — the query path would otherwise have no reason to keep them.

### 1.4 The tier array inside CEngineSettings — stride 0x58

`0x141C352E0` (the `<EngineSettings>` handler, `rcx` = settings object, `rdx` = XML node):

```
r12d = 5                                        ; 0x141C35339  (hard cap: 5 tiers)
count = ([r13+0x1A0] - [r13+0x198]) / 0x58      ; 0x141C3533F/0x141C35346
                                                ; /0x58 via magic 0x2E8BA2E8BA2E8BA3 @ 0x141C3534D
r12d = min(count, 5)                            ; 0x141C35368/0x141C3536B
for (i = 0; i < r12d; i++) {                    ; 0x141C35390
    tier = [r13+0x198] + i*0x58                 ; 0x141C35390/0x141C35397, i*0x58 @ 0x141C354B8
    node = xml.child(sprintf("QualityLevel%d", i));   ; 0x141C3539D
    sub_141C72190(tier, node);                  ; 0x141C35416
}
```

Therefore:

* **`rd3d::CEngineSettings` + `0x198`** = `std::vector<Tier>::begin`, **+0x1A0** = `end`
  (capacity at +0x1A8), element size **0x58**.
* **`tier_i = [ [DAT_1462bc5e8] + 0x198 ] + i*0x58`**, `i` = QualityLevel index 0..4.
* **LOD j of quality i = `float` at `tier_i + 0x30 + 4*j`**, square at `tier_i + 0x44 + 4*j`.

### 1.5 Built-in defaults — `0x141C720F0`

Called from the constructor `0x141C34CD0` as `func_0x141c720f0(param_1 + 0x12)` (i.e. object
**+0x90**), so the object also carries one *embedded* default tier at `+0x90..+0xE7`:

| Field | Raw | Value |
|---|---|---|
| +0x00 / +0x04 | `0x44480000` / `0x491C4000` | 800.0 / 640000.0 |
| +0x08 / +0x0C | `0x44480000` / `0x491C4000` | 800.0 / 640000.0 |
| +0x10 / +0x14 | `0x43480000` / `0x471C4000` | 200.0 / 40000.0 |
| +0x18 / +0x1C | `0x44480000` / `0x491C4000` | 800.0 / 640000.0 |
| +0x20 / +0x24 | `0x3FB33333` / `0x3F800000` | 1.4 / 1.0 |
| +0x28 / +0x2C | `0x41800000` / `0x3C23D70A` | 16.0 / 0.01 |
| +0x30..+0x40 | `0x41A00000 0x42700000 0x430C0000 0x43480000 0x43C80000` | **20 / 60 / 140 / 200 / 400** |
| +0x44..+0x54 | `0x43C80000 0x45610000 0x46992000 0x471C4000 0x481C4000` | 400 / 3600 / 19600 / 40000 / 160000 |

(`0x141C720F0`–`0x141C7218C`.) The default LOD set (20/60/140/200/400) matches no shipped
quality tier — it is only the pre-XML fallback.

### 1.6 Related state written by `ReadEngineSettingsXml` (0x141C35170)

* `[obj+0x5C]` → `[obj+0x180]` with 0→2, 1→1, 2→0 (`0x141C351A5`–`0x141C351CB`); on change
  `[obj+0x1B0] |= 0x40` (`0x141C351D2`).
* six `bool`s `[obj+0x184]..[obj+0x189]` all = `([obj+0x6C] != 0)` (`0x141C351DE`–`0x141C351FC`);
  on change `[obj+0x1B0] |= 0x200` (`0x141C35208`).

`+0x180` is therefore the *effective quality level index* (the index into the 5-element tier
vector) and `+0x1B0` is the settings dirty-flag word.

---

## 2. The reader / LOD-level selector — UNKNOWN

**No function that maps a distance to a LOD index through these fields could be identified.
This is the honest result; the exact formula is UNKNOWN.**

What was ruled out (all negative, so the next agent does not repeat it):

1. **No indexed access to the tier vector.** The only `[x+0x198]` reads tied to
   `DAT_1462bc5e8` are the loader itself (`0x141C35341`, `0x141C35390`) and the `<EngineSettings>`
   handler. All other `[reg+0x198]` sites found near a `DAT_1462bc5e8` load are different
   classes (e.g. `0x141DE5FDA` walks `[rcx+0x198]` +8 with a bound of 4; `0x141D1BBD2`,
   `0x141DE781D`, `0x141E86AC1`, `0x141EC5EE7` — all false positives).
2. **No loop form.** A SIB-indexed read `[base + idx*4 + 0x30]` / `+0x44` does not exist
   anywhere in `.text/.xtext/.text1` (scanned all 4 byte alignments for disp32 0x30 and 0x44
   with `modrm.rm == 4`; only 2+6 hits, none a LOD array).
3. **Exhaustive unrolled-compare scan.** Every `comiss`/`ucomiss` with a memory operand
   `[reg+disp8]` where `disp8 ∈ {0x30,0x34,0x38,0x3C,0x40}` (unsquared LOD) or
   `{0x44,0x48,0x4C,0x50,0x54}` (squared LOD) was enumerated. Every hit was inspected:
   * `0x141D0FB6C`–`0x141D10215`, `0x141D11001`, `0x141E3E515`, `0x141E3F015`, `0x141D065A2`,
     `0x141FCC6A8`, `0x1449DA5AF` → AABB min/max "grow box" code on an unrelated struct.
   * `0x1440ED73B` → field-by-field equality compare of two settings-like structs
     (0x30..0x54, bools at 0x24..0x26, dword at 0x20) — a "did anything change?" predicate,
     not a distance test.
   * `0x141DD403B` → copies 6 floats `[rax+0x44..0x58]` into a view struct at `[r13+0xE0]`
     (6 entries ⇒ not the 5-entry tier).
   * `0x141E20672`, `0x141E284F0`, `0x141E1778B`, `0x141F35212` → heap/insertion **sorts**
     that use a per-object float key at `+0x44` (comparator: `comiss [a+0x44],[b+0x44]`).
     Same offset, different class — these are render-list/priority sorts.
   * `0x14105E2E9` (disp 0x54) → tile-grid bounds test (`r13+0x50..0x5C` are rect coords).
   * `0x140B912F8`, `0x141DCABEF`, `0x14B0604B3`, `0x14C09A858`, `0x150E37FB6`, `0x1598C1D96`,
     `0x14FAF1F90` (disp 0x44) and `0x14FD5D6D1` (disp 0x54) → unrelated structs, or inside the
     obfuscated/thunk region (`0x14F8xxxx`–`0x14FDxxxx`, e.g. `0x14B705F10`, `0x14FD5D651`
     are self-modifying/obfuscated stubs), where nothing is provable.
4. **Tier-pointer propagation.** The only confirmed consumer of a 0x58-byte tier-shaped struct
   is `0x141C72490` (reads `[rcx]`, `[rcx+4]`, `[rcx+0x10]`, `[rcx+0x14]` and writes a fade
   scale into `[r8+0x1C]`), called from `0x141CA07D1` with `rcx = [[rdi+0x10]+0x20]` — a
   scene-node struct, not the settings tier. No call site passes `&tier[0x30]` or
   `&tier[0x44]` (i.e. no evidence of a `const float* lodDistances` accessor either).
5. `FUN_141c35110` (dtor-like, `0x141C35110`) and the ctor `0x141C34CD0` only clear/initialise;
   the vector is filled exclusively by the XML path.

Known Ghidra limitation that blocks the "decompile everything" route: most `DAT_1462bc5e8`
readers are **not** inside defined `Function` objects (`decomp` → `NO FUNCTION` for
`0x141C408F6`, `0x141D1246B`, `0x141EB74DD`, … 36 of 44 addresses). Only 2 functions in that
set decompile. So the reader may exist in the un-analysed part of `.text`.

### 2.1 What the structure nevertheless proves about the comparison

* The engine precomputes `d[i]²` into `+0x44+4*i` at load time ⇒ the query compares a
  **squared** distance against `tier+0x44..0x54` (equivalently `dist >= d[i]` after `sqrt`).
  This is an inference from the data structure (a pure `sqrt`-based query would make the
  cache dead data), not from an observed comparison.
* **Order is ascending**: LOD0 = `+0x30` is the smallest of the five in every shipped tier
  (Low 0/0/40/110/375, Medium 0/20/40/130/425, High 20/40/70/150/450,
  VeryHigh 20/50/90/180/525, UltraHigh 30/60/100/200/600). Index 0 is therefore the
  **nearest** level and index 4 the **farthest**, in storage order.
* `>=` vs `<`: **UNKNOWN**. Either
  `level = max{ i : dist² >= d[i]² }` (a "start distance", level i used from d[i] on) or
  `level = min{ i : dist² <  d[i]² }` (a "switch distance", level i used until d[i]) is
  consistent with the layout; no code was found to decide it.

### 2.2 The Low tier (d[0] = d[1] = 0) — conditional answer

Because the squares are computed by `x*x` (`0x141C7241F`–`0x141C72469`), Low gives
`d[0]² = d[1]² = 0.0f`. Consequences, per candidate formula:

* `max{ i : dist² >= d[i]² }`: at `dist = 0` the condition holds for i = 0 **and** i = 1, so
  the maximum selects **level 1**; index 0 can only be selected when the predicate is strict
  (`dist² > d[i]²`) *and* dist > 0, or when the scan starts at i = 1.
* `min{ i : dist² < d[i]² }`: at `dist = 0` neither i = 0 nor i = 1 matches (0 < 0 is false),
  so **level 2** (d = 40) is selected — the Low tier never uses LOD0 or LOD1 for distance
  selection, i.e. the duplicate zero effectively means "LOD0/LOD1 unused at this tier".

Which of these actually happens is **UNKNOWN** (depends on the missing reader).

### 2.3 Switch distance vs start distance — UNKNOWN

Both readings fit the ascending array. Note only that the XML key is the neutral
`LODDistances` and that all five shipped tiers are strictly ascending except for the
Low 0/0 duplicate, so no tier encodes a non-monotonic scheme.

---

## 3. Explicit UNKNOWN list

1. `UNKNOWN` — address of the function(s) that turn a distance into a LOD index.
2. `UNKNOWN` — whether the test is `dist² >= d[i]²` (switch) or `dist² < d[i]²` (start).
3. `UNKNOWN` — whether the scan returns the *last* or the *first* matching index
   (i.e. whether `level` grows with distance).
4. `UNKNOWN` — the concrete level chosen for the Low tier at distance 0 (both plausible
   outcomes are spelled out in §2.2; the code that would settle it was not found).
5. `UNKNOWN` — whether the renderer reads the vector element directly
   (`[settings+0x198] + i*0x58 + 0x30`) or a *copy* of the active tier
   (candidate locations: the embedded default tier at `settings+0x90`, or a renderer-side
   copy). No copy loop from vector → `+0x90` was found either.
6. `UNKNOWN` — meaning of the guard `[xmlNode+0x91]` that gates the squaring block
   (`0x141C723D5`): whether it means "distances are already squared" or a parse mode.
7. `UNKNOWN` — semantics of the six booleans at `settings+0x184..0x189` (from `+0x6C`)
   and of dirty bits `0x40` / `0x200` in `settings+0x1B0`; they are the natural hook for the
   missing "apply settings" consumer.

## 4. Suggested next steps (cheap, not yet done)

* Run the game once and set a **hardware read breakpoint** on `[DAT_1462bc5e8]+0x198`'s
  element (`tier+0x30` / `tier+0x44`) — this settles §3.1–§3.4 in one hit and is immune to
  the obfuscated `.text1` region.
* Or: create the missing functions in a *writable* copy of the project for the 36
  `NO FUNCTION` sites that reference `DAT_1462bc5e8` and decompile them.
* Or: find the consumer of dirty bit `0x40` in `[settings+0x1B0]` (pattern
  `test byte ptr [reg+0x1B0], 0x40` / `mov eax,[reg+0x1B0]; test al,0x40`) — the settings
  apply path, which should then index `[settings+0x198]` with `[settings+0x180]`.
