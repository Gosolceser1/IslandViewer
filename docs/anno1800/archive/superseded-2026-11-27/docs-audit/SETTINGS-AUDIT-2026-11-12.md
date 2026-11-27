# Graphics settings audit — engine applier → shipped bytes → viewer

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-12 (doc)
Supersedes: -        Superseded by: -

Date: 2026-11-12. Scope: every row of the game's Options → Graphics screen that the viewer exposes
or lists, traced from the executable to the instruction that writes the value, cross-referenced
against `engine.ini` and `data/config/engine/enginesettings/default.xml`, then against the viewer's
current behaviour.

Question that produced this audit: the viewer's Rendering menu "feels like placeholders that give no
real effect". The answer is in §3: of the thirteen options the engine's preset carries, the viewer
acts on **six**, and one of the seven it drops (Water) plus four others (Lighting, Shadow, Object,
PostEffects) are exactly the rows that change how the frame *looks*.

Evidence base: `Anno1800.exe`, image base `0x140000000`, sha256
`c323fd6be31bef2cfd30a80cc6585818ba01e99799dc48e47862ab5a150da1e7`, private project
`ghproj_settings` (clone of `ghproj_anim`, per AGENTS.md). Every claim below is an address plus the
instruction at that address; values were decoded with `ghidra.ps1 const` and XOR arithmetic, never by
eye. Anything not established is marked **UNKNOWN** or **INFERRED** with the reason.

Provenance, so each fragment can be weighed: re-disassembled or re-decoded in **this** session —
`0x141c35770`, `0x141c358fb`, `0x141c42600` (apply fan-out), `0x141c35a80`/`0x141c35b60` (thunks),
`0x14f8dd560` (all seven Terrain values + compare size), `0x140a70580`, `0x141e98a02`-`0x141e98a73` (AA),
`0x141e9871c`-`0x141e9874b` (Shader), `0x141d461d0`-`0x141d462a0` (swap-chain desc),
`0x141c90f90`-`0x141c90fc6` and `0x141d147c0`-`0x141d147da` (pixel cull constant),
`0x141e4a36e` (Water SSR gate), `0x141c9dc5e` (Object gate), `0x141d9edb0`-`0x141d9ede7` (PostEffects),
`0x141cc204d`-`0x141cc2057` (Object LOD floor), `0x141da0fe5`-`0x141da107a` (Object formula),
`0x141ec29e2` (water patch grid), the four disp32 scans and the stores-to-globals byte scan.
Carried over from `ENGINE-SETTINGS-APPLY.md` §3-§8 without re-disassembling here (noted where used):
the per-field write sites of the Water, Lighting, Shadow and ViewDistance helpers and the `+0x1b0`
bit consumers; their *values* were independently re-checked against `0x1451e3780` and the `engine.ini`
columns in §2.

---

## 0. Corrections to the existing documents (read this first)

Four claims in the tree are wrong or too strong. They are corrected here and the corrections are
carried into the tables.

### 0.1 `DAT_14550ded8` (540.0) **is** live — "zero byte references" is false

`ENGINE-GRAPHICS-SETTINGS.md` §5.2 and the audit request both say the constant has no references.
It has five:

```
141c90fbe  MULSS XMM6,dword ptr [0x14550ded8]        ; FUN_141c90dc0
141d147d2  MULSS XMM6,dword ptr [0x14550ded8]        ; FUN_141d14520, result stored to [RBX+0x1c]
(+ 3 more: 0x141caa81d, 0x141cbce18, 0x141cbf86a)
```

Why the earlier scan missed them: `ghidra_session.py` `_RIP_OPS` (`8d 8b 89 3b 39 03 01 85 c7 ff 8f
63`) contains no `0x0F` two-byte opcode, so every SSE load (`F3 0F 10 / F2 0F 10 / 0F 28 …`) is
invisible to `refs` and `pe.scan_refs`. A float constant is almost always loaded that way, so "no byte
reference" from that tool cannot support a "dead data" claim for a float.

Scan used here (reproducible): a generic disp32 scan over **every byte of both executable sections**
(the same blob `pe.scan_refs` walks) — for each offset `i`, `int32_le(blob[i..i+4])` is compared with
`target − (va + i + 4)`. Hits: 5 for `0x14550ded8`, 5 for `0x14550d68c` (`tan(fov/2)`), 1 for
`0x1451e3780` (the 13 maxima, `0x141c357b9`) as positive controls.

Consequence: the engine's screen-size cull is `extent·scale / (dist·tan) · 540.0 < minPixels` with a
**fixed 540.0**, not with a live half-height (§5.3). Any claim that the row depends on the back buffer
is wrong; the *viewer* substituted its own half-height, which is a viewer deviation, not parity.

### 0.2 Anti-Aliasing: `AA_SAMPLES` is a field, not "modes[index] + 0x20"

`ENGINE-SETTINGS-GAPS-RE.md` §1b reads the instruction as an addition. It is a load:

```
141e98a68  LEA RCX,[RSI + RSI*0x2]              ; RSI = AA index
141e98a6c  ADD RCX,RCX                          ; RCX = index * 6
141e98a6f  MOV RAX,qword ptr [RBX + 0x40]       ; device mode-array base
141e98a73  MOV EBX,dword ptr [RAX + RCX*0x8 + 0x20]   ; *(base + index*0x30 + 0x20)
```
So the sample count is the dword at `+0x20` of the *index*'th 0x30-byte mode record. The record
stride comes from the array-length test at `0x141e98a14`…`0x141e98a1c` (`(end−base)/0x30`), the same
`/0x30` magic used at `0x141c357fd`.

### 0.3 The viewer's three "not implemented" reasons that name the wrong field

| menu text (`Win32Window.Menus.cs:63-64,56`) | what the engine actually does |
|---|---|
| "Object Quality — per-object LOD switching follows the View Distance tier's LODDistances; the per-tier culling is live under View Distance" | Object is slot `+0x74` → `+0x80` (LOD floor), `+0x88` (percent), `+0x8c` (factor); it writes **none** of the ViewDistance record (§4.4) |
| "Lighting Quality — one shipped light graph" | Lighting is slot `+0x50` → the **SSAO** preset: `NUM_DIRECTIONS/NUM_STEPS/KERNEL_RADIUS/USE_ADAPTIVE_SAMPLING` + three shader defines (§4.2) |
| "Shadow Quality — the consumer of `settings+0x54` is NOT FOUND" | the slot is copied only; the consumer of the **derived block** `+0x104…+0x123` is found: `0x141e9ea00 TEST byte [RAX+0x1b0],0x8` → `CALL 0x141ea0790` / `0x141ea05d0`. What is still missing is the reader of `+0x108`/`+0x120` **inside** the shadow manager (§4.3) |

Also unproven and therefore re-labelled: "the other fields `0x14f8dd560` writes, such as BUMP_ENABLED
and CAVITY_MAP". This audit found the four byte comparisons at `0x141de7580`, `0x141de77da`,
`0x141de7c1e`, `0x141de897c` reading `+0x174` but **no** link to those define names. That sentence
must say *inferred/unknown* or be dropped.

---

## 1. The chain, end to end

```
engine.ini ──0x140a6f7a0──► 6 preset blocks (0x140a70580 per block, clamped to 0x1451e3780)
                              │  13 bytes per preset + FeedbackQualityLevel + Upscaling mode
                              ▼   (the byte→dword widening: UNKNOWN, §8)
        CEngineSettings 0x1462bc5e8  +0x4c … +0x7c   (13 tier dwords)
                              │  CGraphicsSettings_ApplyAndClamp 0x141c35770 + 0x141c358fb
                              │    per-frame via FUN_141c42600 0x141c4263f CALL
                              ▼
   +0x1b0 change bits ──► AA applier  [CRenderEngine vtable +0xd8]   0x141c42663
                     ──► VSync applier[CRenderEngine vtable +0xe0]   0x141c4268c
   +0x60..+0x7c slots ──► six helper bodies (Object/ViewDistance/Lighting/Water/Shadow/Terrain)
   +0x5c / +0x6c      ──► derived inline (texture start level, six post-effect bytes)
```

`CGraphicsSettings_ApplyAndClamp` = `0x141c35770` (90 B: header + clamp) followed by
`0x141c358fb` (378 B: copy, six helper calls, Texture and PostEffects, `+0x1b4 = 1`). Both were
decompiled for this audit; the decompiled body of `0x141c358fb` is where the Texture and PostEffects
arithmetic is visible:

```c
  *(undefined4 *)(unaff_RBX + 0x1b0) = 0x80;        /* bit 0x80: AA changed        */
  if (*(int *)(unaff_RBX + 0x6c) != 0) ...          /* PostEffects = (tier != 0)?   */
  bVar5 = *(int *)(unaff_RBX + 0x6c) != 0;
  *(bool *)(unaff_RBX + 0x184) = bVar5;  … +0x189;   /* six bytes                   */
  iVar3 = *(int *)(unaff_RBX + 0x5c);               /* Texture tier                */
  if (iVar3 == 0) *(undefined4 *)(unaff_RBX + 0x180) = 2;
  else if (iVar3 == 1) *(undefined4 *)(unaff_RBX + 0x180) = 1;
  else if (iVar3 == 2) *(undefined4 *)(unaff_RBX + 0x180) = 0;
```

Slot map (proven by `0x141c35950`-`0x141c35992` copying `[RDI+0xc+4i]` → `[RBX+0x4c+4i]`; the
decompiled body of `0x141c35770` shows all thirteen clamps as `min(input, max[i])`, with the immediates
at `0x141c35850`-`0x141c358e6` in `ENGINE-GRAPHICS-OPTION-TABLES.md` §3.2):

| i | option | `settings+` | max (`0x1451e3780`) | change bit |
|---:|---|---:|---:|---:|
| 0 | Water | `+0x4c` | 2 | `0x2` |
| 1 | Lighting | `+0x50` | 3 | `0x4`, `0x10`, `0x4000` |
| 2 | Shadow | `+0x54` | 4 | `0x8` |
| 3 | Terrain | `+0x58` | 2 | `0x20` |
| 4 | Texture | `+0x5c` | 2 | `0x40` |
| 5 | Anti-Aliasing | `+0x60` | min(3, modeCount−1) | `0x80` |
| 6 | SMAA | `+0x64` | 1 | none |
| 7 | Shader | `+0x68` | 2 | `0x100` |
| 8 | PostEffects | `+0x6c` | 1 | `0x200` |
| 9 | VSYNC | `+0x70` | 1 | `0x400` |
| 10 | Object | `+0x74` | 4 | `0x800` |
| 11 | ViewDistance | `+0x78` | 4 | `0x2000` |
| 12 | FSRUpscaling | `+0x7c` | 5 | `0x8000` |

The six helper bodies, each a 5-byte `E9` thunk called from `0x141c35995`-`0x141c359b7` in the order
Object, ViewDistance, Lighting, Water, Shadow, Terrain (verified: `0x141c35a80: JMP 0x14f8da980`,
`0x141c35b60: JMP 0x14f8db090`):

| thunk | body | option |
|---|---|---|
| `0x141c35a80` | `0x14f8da980` | Object `+0x74` |
| `0x141c35b60` | `0x14f8db090` | ViewDistance `+0x78` |
| `0x141c35c60` | `0x14f8db900` | Lighting `+0x50` |
| `0x141c35dc0` | `0x14f8dc270` | Water `+0x4c` |
| `0x141c35eb0` | `0x14f8dcd00` | Shadow `+0x54` |
| `0x141c35ff0` | `0x14f8dd560` | Terrain `+0x58` |

---

## 2. The shipped bytes that select the rows

`engine.ini` (user state, `C:\Users\vadim\OneDrive\Documents\Anno 1800\config\engine.ini`,
2026-11-12) — `RenderEngine.QualitySetting = "UltraHigh"`, and the six preset blocks are byte-identical
to the columns below:

| key | Low | Medium | High | VeryHigh | **UltraHigh** | Custom |
|---|---:|---:|---:|---:|---:|---:|
| Water | 0 | 1 | 2 | 2 | **2** | 1 |
| Lighting | 0 | 1 | 2 | 2 | **3** | 1 |
| Shadow | 0 | 1 | 2 | 3 | **4** | 1 |
| Terrain | 0 | 1 | 2 | 2 | **2** | 1 |
| Texture | 0 | 1 | 2 | 2 | **2** | 2 |
| Anti-Aliasing | 1 | 1 | 1 | 1 | **1** | 1 |
| SMAA | 1 | 1 | 1 | 1 | **1** | 1 |
| Shader | 0 | 1 | 2 | 2 | **2** | 2 |
| PostEffects | 0 | 1 | 1 | 1 | **1** | 1 |
| VSYNC | 1 | 1 | 1 | 1 | **1** | 1 |
| Object | 0 | 1 | 2 | 3 | **4** | 4 |
| ViewDistance | 0 | 1 | 2 | 3 | **4** | 2 |
| FSRUpscaling | 0 | 0 | 0 | 0 | **0** | 0 |
| FeedbackQualityLevel | 0 | 1 | 2 | 3 | **4** | 4 |

Two facts make this table trustworthy rather than a transcription:

* the **maxima** the engine clamps to are `02 03 04 02 02 03 01 02 01 01 04 04 05` at `0x1451e3780`
  (`0x141c357b9` is the only reference in the image), i.e. exactly the column maxima above — so the
  ini values are legal and the row order is the engine's, not the menu's;
* the same thirteen values appear in the live game read recorded in `ENGINE-ANTIALIASING.md` §live read
  (`[2,3,4,2,2,1,1,2,1,1,4,4,0]`), which is an independent source.

`enginesettings/default.xml` is a different document (the ViewDistance ladder: `QualityLevel0..4`
with `ViewDistance`, `ObjectViewDistance`, `ClusterStartDistance`, `ClusterViewDistance`,
`TerrainCacheSizeFactor`, `MinimumObjectSizeInPixels`, `PropFadeDistanceMultiplier`, `LODDistances`).
It is not a second copy of the preset table and does not carry these thirteen values; the base copy
is the one the viewer reads.

---

## 3. The eight rows the viewer exposes

### 3.1 Graphics Quality (preset)

| | |
|---|---|
| **Engine reader** | `0x140a70370` resolves `QualitySetting` to an index into the six-name table `0x145e64f08` (`0x140a704fc MOV [r14+0x3c],edi`, loop bound `0x140a704f2 CMP EDI,6`) |
| **Engine applier** | `0x140a70580`, called six times from `0x140a6f7a0` (`0x140a6f939`); `0x141c35770` + `0x141c358fb` carries the result into `CEngineSettings` |
| **The one instruction that writes the row** | `0x140a705bb CALL 0x1400c3940` enters element `name[index]` of the preset block, then per key `*(byte*)(table + 0x40 + i*0x18 + j)` ← `*(byte*)FUN_1400adb00(stream, key[j])`, clamped at `if (max[j] <= value) value = max[j]` |
| **Shipped bytes** | the six blocks in §2 |
| **Resolution-dependent?** | no |
| **Viewer today** | **Partial** |

`FUN_140a70580` decompiled (load arm, `(char)param_2[3] != 0`):

```c
  i = 0;
  do {
    lVar2 = *(longlong *)(lVar1 + 0x40);                     /* lVar1 = base + preset*0x18 */
    pcVar13 = *(char **)(i*8 + 0x145f046a0);                 /* the 13 option names        */
    ...  cVar7 = FUN_1400ad8e0(uVar3, pcVar13);              /* element exists?            */
         *(undefined1 *)(lVar2 + i) = *FUN_1400adb00(uVar3, pcVar13);
    bVar8 = *(byte *)(*(longlong *)(lVar1 + 0x40) + i);
    if ((byte)(&UNK_1451e3780)[i*4] <= bVar8) bVar8 = (&UNK_1451e3780)[i*4];
    *(byte *)(*(longlong *)(lVar1 + 0x40) + i) = bVar8;      /* clamp to max[i]            */
    i = i + 1;
  } while (i < 0xd);
```

and the two keys outside the thirteen:

```c
  FUN_1400c5ff0(puVar4, "FeedbackQualityLevel", *(undefined4 *)(param_1 + 0xd0 + param_3*4), ...);
  /* Upscaling: FUN_1400adb00 -> *piVar12, then */
  switch (*piVar12) { case 1: case 2: *(byte*)(lVar1 + 0xc) = 1; break;
                      case 3: case 4: *(byte*)(lVar1 + 0xc) = 2; break;
                      case 5:         *(byte*)(lVar1 + 0xc) = 5; break;
                      default:        *(byte*)(lVar1 + 0xc) = 0; }
```

So the preset is a **fourteen-key bundle** in the engine, and the engine collapses the six
`FSRUpscaling` values into four upscale modes (0, 1, 2, 5) at load time.

Viewer: `GameQualityPreset.From` (`RenderQualityOptions.cs:47-65`) reads `ViewDistance`, `Texture`,
`Terrain`, `Anti-Aliasing`, `Shader`, `VSYNC` and nothing else; `--quality`/the menu restarts the
viewer with those six. **Seven of the thirteen rows (Water, Lighting, Shadow, Object, PostEffects,
FSRUpscaling, plus FeedbackQualityLevel) are dropped**, so choosing UltraHigh changes the cull
distances, texture mips, terrain budget, MSAA and v-sync and leaves lighting, water, shadows and
post-processing exactly as they were. That is the direct cause of the report.

### 3.2 View Distance

| | |
|---|---|
| **Applier** | `0x14f8db090` (thunk `0x141c35b60`), reads `+0x78` at `0x14f8db099`, list base `+0x198`, end `+0x1a0` |
| **Instruction** | `0x14f8db125 IMUL RAX,R10,0x58` / `0x14f8db129 MOVUPS XMM0,[RAX+R8]` … `0x14f8db165 MOVSD [R9+0x50],XMM1` — copies record `tier` (0x58 B) into `+0x90…+0xe7` |
| **Bounds** | `0x14f8db120 CMP R10,RDX` (tier < count); else **nothing is copied** and the previous record stays |
| **Change bit** | `0x2000`, `0x14f8db182`, from a 0x58-byte compare (`0x14f8db16b MOV R8D,0x58`) |
| **Consumers** | `+0x98`/`+0xbc`/`+0xb8` in the prop cull (`0x141e50380`, `0x141da6d90`); `+0xb0` scales Terrain's byte budgets (`0x141eba893`); the LOD ladder `+0xc0…+0xe0` |
| **Resolution-dependent?** | no |
| **Viewer today** | **Real** |

The viewer keeps the same 0x58-byte record semantics (its `EngineQualitySettings` parses the same nine
fields) and uses the three cull fields + the ladder, so this row genuinely works. Two deviations:
it also re-runs terrain LOD selection on a tier change (the engine only changes the record), and it
reads the *base* `default.xml` while the packaged islands ship their own copy (see
`ENGINE-SETTINGS-APPLY.md` §11).

### 3.3 Texture Quality

| | |
|---|---|
| **Applier** | inline in `0x141c358fb` |
| **Instruction** | `iVar3 = *(int *)(RBX + 0x5c)`; `0 → [RBX+0x180] = 2`, `1 → 1`, `2 → 0` (`0x141c359ce`-`0x141c359f5`); flag `0x40` at `0x141c359fd` |
| **Consumer chain** | `0x141ebc2b0` copies `settings+0x180` → `manager+0x48`; `0x141ebc2df` tests bit `0x40` then reads `+0x180`; `0x141ec1750`/`0x141ec1830` open `<stem>_<level>.dds`, stepping one level **finer** while the level is missing |
| **Resolution-dependent?** | no |
| **Viewer today** | **Partial** |

`start = 2 − tier`, and the viewer reproduces that exactly (`TextureQuality.StartLevelOf`), including
the downward walk (`TextureQuality.Resolve`). It applies to terrain material sets, the cliff normal
and shipped terrain bake DDS (`Dx12Viewer.ShippedTerrainBake.cs:519`,
`TerrainMaterialColors.SlopeLayers.cs:31`). It does **not** apply to props: no prop texture path calls
`TextureQuality.Resolve`, and prop memory is governed separately by `PropTextureBudget`. The engine's
tier also drives the texture-manager residency (`+0x50`/`+0xbc` gates and `TextureMemoryBudget`'s
`(3 − level) << 29` floor), which the viewer models only as a budget estimate.

### 3.4 Terrain Quality

| | |
|---|---|
| **Applier** | `0x14f8dd560` (thunk `0x141c35ff0`), reads `+0x58` at `0x14f8dd573` |
| **Instruction** | writes `+0x164`, `+0x168`, `+0x16c`, `+0x170`, `+0x174`, `+0x178`, `+0x17c`; six of the seven come from XOR-obfuscated byte windows in `.text1` |
| **Change bit** | `0x20`, from a 28-byte compare of `+0x164…+0x17f` (`0x14f8dd6c6`, size `0x1526a9fa2 ^ 0x89482428 = 0x1c`) |
| **Resolution-dependent?** | the *budgets* are byte counts (no); the LOD pixel scale the viewer derives from `+0xb0` does use the viewport |
| **Viewer today** | **Partial** |

Decoded values (each `const`-decoded word XOR its key from the instruction; all seven verified):

| field | tier 0 | tier 1 | tier 2 | decoded from |
|---|---:|---:|---:|---|
| `+0x164` u32 | 78 643 200 | 167 772 160 | 209 715 200 | imm `0x4b00000`; `0xc7495641 ^ 0xcd495641`; `0x5fc3a20f ^ 0x5343a20f` |
| `+0x168` u32 | 15 728 640 | 20 971 520 | 26 214 400 | imm `0xf00000`; `0xa20f87c6 ^ 0xa34f87c6`; imm `0x1900000` |
| `+0x16c` float | 0.0 | −0.15 | −0.3 | `0xbe19999a`, `0xbe99999a` |
| `+0x170` u32 | 2 | 3 | 5 | imm 2; `0x348d4ec3 ^ 0x348d4ec0 = 3`; imm 5 |
| `+0x174` u32 | 0 | 256 | `0x01010101` | imm 0; `0x8e8d4936 ^ 0x8e8d4836 = 0x100`; `0x0f159988 ^ 0x0e149889` |
| `+0x178` u16 | 0 | 1 | `0x0101` | imm 0; `0xf6a9 ^ 0xf6a8 = 1`; `0xc3a2 ^ 0xc2a3` |
| `+0x17c` u32 | 0 | 1 | 2 | imm 0; `0x8b4c3c5d ^ 0x8b4c3c5c = 1`; imm 2 |

`+0x174` at tier 2 is `0x01010101` — four independent bytes all 1, not a scalar; `+0x178` at tier 2 is
two bytes (1,1). They are byte gates, which is why the four comparisons at `0x141de7580`,
`0x141de77da`, `0x141de7c1e`, `0x141de897c` test them individually.

Viewer models `+0x164` (× `TerrainCacheSizeFactor`, `Dx12Viewer.Terrain.cs:1168`), `+0x16c`
(`TerrainNodeSelection.PixelScale(..., TerrainQuality.Active.LodBias)`) and `+0x170`. It does **not**
model `+0x168` (the second budget, consumed at `0x141eb98d9`), `+0x174`, `+0x178` or `+0x17c`, and its
no-selection path forces the LOD bias to 0 while keeping the tier-2 budget — a deliberate neutral, but
it means the row does nothing visible unless `--terrain` is passed.

### 3.5 Shader Quality

| | |
|---|---|
| **Reader** | `0x141e98723 MOV EBX,dword ptr [RAX + 0x68]` (`RAX = [0x1462bc5e8]`) inside `BuildShaderDefines` |
| **Instruction** | `0x141e98726 LEA RDX,[0x14520be90]` = `"SHADER_QUALITY"`, `0x141e98737 MOV R8D,EBX`, `0x141e98741 CALL 0x141e997c0` (`_itoa_s(v, buf, 0x32, 10)`), `0x141e9874b CALL 0x14004f180` (emit the define) |
| **Change bit** | `0x100`, `0x141c3590b`, tested at `0x141e9867a` |
| **Resolution-dependent?** | no |
| **Viewer today** | **Partial** |

The value becomes a numeric shader define, so its effect is whatever the shipped `.fx` reads from
`SHADER_QUALITY`. The viewer passes it only where it loads a shipped `.fxo` family
(`Dx12Viewer.ShippedPlants.cs:131-134`: `ActiveShaderQuality = ShaderQualityOverride ??
preset.Shader ?? 2`, matched against the compiled global list). Passes still running hand-written
shaders (water, the fallback terrain path, post) ignore it — so the menu row changes the plant/terrain
shader variant and nothing else, and the menu entry is greyed for that reason (correctly).

### 3.6 Anti-Aliasing

| | |
|---|---|
| **Reader** | `0x141e98a02 MOV ESI,dword ptr [RAX + 0x60]` |
| **Instruction** | `0x141e98a0c TEST ESI,ESI / JZ` (0 = off); `0x141e98a14`-`0x141e98a1c` bound it by the device mode-array length `/0x30`; `0x141e98a3b LEA RDX,[0x14520b8a0]` `"MSAA_ENABLED"` = 1; `0x141e98a73 MOV EBX,[RAX + RCX*8 + 0x20]` = the mode's sample count, emitted as `"AA_SAMPLES"` (`0x141e98a77 LEA RDX,[0x14520b890]`) |
| **Applier** | `0x141c4264d TEST byte [RDX+0x1b0],0x80` → `0x141c4265d MOV EDX,[RDX+0x60]` → `0x141c42663 CALL qword ptr [RAX+0xd8]` on `[0x1462bc5e0]` (the render engine's vtable slot `+0xd8`) |
| **Back buffer** | **not affected**: `0x141d46248 MOV R14D,0x1` / `0x141d4624e MOV qword ptr [RBX+0x220],R14` writes `SampleDesc = {1, 0}` into the 0x30-byte `DXGI_SWAP_CHAIN_DESC1` at `device+0x210` (Flags at `+0x23c` = `0x2`, `0x141d4627e`). `Reset` re-runs it, so the presented buffer is always 1× |
| **Resolution-dependent?** | no |
| **Viewer today** | **Real** (scene MSAA), semantics differ |

The engine's AA is **hardware MSAA on the scene targets** driven by shader defines; the swap chain is
1× by construction. The viewer does the same thing at scene level: multisampled `R16G16B16A16_FLOAT`
colour + `D32` depth at `_msaaSamples`, matching pipeline sample counts, `ResolveSubresource` at
`Dx12Viewer.Frame.cs:622`, and `AA_SAMPLES` in the shipped-global match
(`Dx12Viewer.ShippedPlants.cs:134`). It is not a placeholder.

Two semantic differences worth recording: the viewer takes a **sample count** (`Off/2x/4x/8x`) where the
engine takes an **index into the device's mode list**, and it maps `engine.ini Anti-Aliasing` to
`1 << index` (`Program.Viewer.cs:64`) — the same INFERRED "ascending counts" assumption as before.
With no active value it stays at 1x and prints `RenderOmission msaa` (`Dx12Viewer.cs:207-211`).

### 3.7 Resolution

| | |
|---|---|
| **Engine source** | `engine.ini Window.ScreenXSize/ScreenYSize` (here 3840/2160); the window object's fallback is the desktop client rect (`0x140a6d3fb GetDesktopWindow` → `0x140a6d409 GetClientRect` → `0x140a6d417 MOV [rdi+0xe8],eax`; `0x140a6d425` for `+0xec`) |
| **Engine apply** | `rd3d::CDevice3D::Reset 0x141cd0f40`: `0x141cd0f78 MOV EAX,[RDX+0x64]` (client width) → `0x141cd0f7b MOV [RCX+0x18],EAX`; `0x141cd0f7e`/`0x141cd0f81` for the height |
| **Viewer today** | **Partial** |

See §6 for what a resolution change recomputes and what it does not. Viewer: the Rendering → Resolution
menu is five hard-coded sizes (`Win32Window.Menus.cs:33-40`), applied as a **window client size**
(`SetClientSize`), leaving borderless fullscreen first if needed. The renderer follows
(`WmSize → OnResize → ResizeBuffers + CreateRenderTargets + depth/DSV/SRV + eye-adaptation resize`,
`Dx12Viewer.cs:1076-1099`). It never touches `engine.ini`'s `ScreenXSize`, never enters exclusive
fullscreen, and does not enumerate the display's modes — so it is a window-size control with the right
render-side behaviour, not the engine's resolution row.

### 3.8 V-Sync

| | |
|---|---|
| **Applier** | `0x141c42670 TEST dword [RDX+0x1b0],0x400` → `0x141c42683 CMP dword [RDX+0x70],EBX(0)` / `0x141c42686 SETNZ DL` → `0x141c4268c CALL qword ptr [RAX+0xe0]` (render-engine vtable `+0xe0`) |
| **Instruction that consumes it** | `0x141d45422 MOV RAX,[0x1462bc5e8]` / `0x141d45429 MOV EDX,dword ptr [RAX+0x70]` / `0x141d4542c CALL R9` = `IDXGISwapChain::Present(SyncInterval = settings+0x70, PresentFlags = 0)` |
| **Clamp** | `0x141c358xx` index 9: `if (*(int *)(param_2+6) < 2) iVar6 = *(int *)(param_2+6)`, stored `settings+0x70` → live value 0 or 1 |
| **Resolution-dependent?** | no |
| **Viewer today** | **Real** |

`_vsync = InitialVsync()` reads `GameQualityPreset.Current.VSync` (the `engine.ini` preset value),
prints `v sync on from engine.ini preset …, V toggles`, and `Present(_vsync ? 1u : 0u, …)`
(`Dx12Viewer.Input.cs:146`). The menu item and the settings panel toggle it live. This is the one row
that behaves exactly like the engine's.

---

## 4. The seven rows the viewer lists as "not implemented"

For each: what the engine does (address + line), and why the viewer cannot yet honour it.

### 4.1 Water Quality (`+0x4c`, max 2)

Body `0x14f8dc270` (thunk `0x141c35dc0`), reads `+0x4c` at `0x14f8dc295`. Writes `+0xec` (u16),
`+0xf4` (u16), `+0xf8` (u32: 0 / 1536 / 2048), `+0xfc` (u32: 32 / 64 / 128), `+0xf0` (0.5 / 0.5 /
1.0), and `+0x100` = 16.0 unconditionally; change bit `0x2`.

Consumers (all instruction-checked for this audit where re-derived):

```c
141e4a36e  CMP dword ptr [RAX + 0x4c],0x2      /* Water >= 2 */
141e4a372  JL  0x141e4a379
141e4a374  CALL 0x141e4b9e0                    /* SSR pass setup: posteffect_ssr.fx */
```

* `+0xec`/`+0xed` gate the planar reflection targets (`0x141ec3ba6`, `0x141ec3bb0`), whose size is
  `back buffer × settings+0xf0` (`ENGINE-ANTIALIASING.md` §ocean planar reflection; live read
  `+0xec = 1`, `+0xed = 1`, `+0xf0 = 1.0` at 3840×2160, i.e. full size);
* `+0xf8`/`+0xfc` size the water patch grid (`0x141ec29e2`: `(n+1)²·8` bytes);
* `+0x100` is compared against a computed water extent (`0x141ec7afd COMISS`).

**This is the only quality row whose resources scale with the back buffer** — so it is the one row that
*is* resolution-dependent, through `+0xf0`.

Viewer: ocean only, no SSR (correctly — `water_ocean.fx` never calls the SSR function), and no planar
`RTT_WATER_REFLECTION` pass, no Fresnel, no sky-cube term. The row therefore has nothing to change.

### 4.2 Lighting Quality (`+0x50`, max 3)

Body `0x14f8db900` (thunk `0x141c35c60`), reads `+0x50` at `0x14f8db933`. Tier 1/2/3 write
`+0x154` (NUM_DIRECTIONS) 6/8/8, `+0x158` (NUM_STEPS) 2/4/4, `+0x15c` (KERNEL_RADIUS) 2/4/4,
`+0x160` (USE_ADAPTIVE_SAMPLING) 0/1/1; tier 0 writes **none of the four** (they keep the previous
tier's values). Byte gates `+0xe8`, `+0xea`, `+0x124`, `+0x194` drive `USE_COMPLEX_LIGHTING`,
`DISABLE_SSAO_SAMPLING`, `DISABLE_LSAO_SAMPLING`. The parameter names are in the shipped strings the
consumer pushes (`0x141da3fc7 LEA R8,[0x145200630]` = `"NUM_DIRECTIONS"` …), so this row is the
**SSAO preset**, proven by parameter name rather than by the option's label.

Viewer: no SSAO pass at all, so none of the four numbers or three defines has a consumer. The menu's
reason string is wrong (§0.3).

### 4.3 Shadow Quality (`+0x54`, max 4)

Body `0x14f8dcd00` (thunk `0x141c35eb0`), reads `+0x54` at `0x14f8dcd53`. Every tier writes the whole
block: `+0x108`/`+0x10c` = 2048, 2560, 3072, 4096, 5120; `+0x110` = 6; `+0x114` = 0; `+0x118` = 1;
`+0x119` = 0,0,1,1,1; `+0x11c` = 0.25f; `+0x120` = 2,2,3,3,4. Change bit `0x8`, consumer
`0x141e9ea00` (rebuild the shadow resources).

Viewer: one 2048² depth partition regardless of tier, so every tier renders identically. Field names
("map edge", "count") are INFERRED from shape; no reader of `+0x108`/`+0x120` exists in the scanned
paths — the block travels into `CShadowManager`.

### 4.4 Object Quality (`+0x74`, max 4)

Body `0x14f8da980` (thunk `0x141c35a80`), reads `+0x74` at `0x14f8da98b`. Writes `+0x80` = 2,1,0,0,0
(a LOD-level floor: `0x141cc204d MOV EAX,[R8+0x80]` / `0x141cc2057 CMOVGE EAX,R9D` = `level =
max(level, settings+0x80)`), `+0x88` = 50,60,70,85,100 (percent), `+0x8c` = 3.0,2.5,1.8,1.4,1.0.
Change bit `0x800`. Gate: `0x141c9dc5e CMP dword ptr [RAX + 0x74],0x2`.

The two factors feed one integer at `0x141da107a`:
`trunc(10240 · (1 + 0.15·vdTier²) · (0.5 + 0.01·pct) · (1 + 0.4 / f²))` — note it mixes the
**ViewDistance** tier with the Object factors, which is why the two rows look related but are not
the same field.

Viewer: nothing. The row's whole effect (per-object LOD floor and the object budget integer) is
absent; the viewer applies `ObjectViewDistance` (a *ViewDistance* field) to the prop path, which is
the correct field for ViewDistance and the wrong one for Object.

### 4.5 Post-Processing (`+0x6c`, max 1)

Derived inline by the applier: `bVar5 = (settings+0x6c != 0)` stored to **six bytes**
`+0x184 … +0x189`; change bit `0x200`. Consumer:

```
141d9edb0  MOV RDX,qword ptr [0x1462bc5e8]
141d9edb9  TEST dword ptr [RDX + 0x1b0],0x200
141d9edc5  MOV dword ptr [RCX + 0xf8],EAX        ; 0
141d9edcb  CMP byte ptr [RDX + 0x184],AL
141d9edd1  JNZ 0x141d9edde
141d9edd3  MOV EAX,0x2
141d9edd8  MOV dword ptr [RCX + 0xf8],EAX
141d9edde  CMP byte ptr [RDX + 0x186],0x0
141d9ede7  OR  EAX,0x8
```

So the row is a **feature-bit bundle**: each of the six bytes becomes a bit of a post-effect flag word at
`[RCX+0xf8]`. Tier 0 → bits clear; tier 1 → at least `0x2 | 0x8`. That is enough to model the gate
honestly (read the six bytes, set the bits) without knowing which effect each byte names.

Viewer: tone map, dither, gamma, bloom, eye adaptation and the LUT run unconditionally; the filmic
branch and stencil-gated darkening are not implemented. The row's six-way gate does not exist.

### 4.6 FidelityFX SR / Upscaling (`+0x7c`, max 5)

Slot `+0x7c`; change bit `0x8000`; consumer `0x141e854b0 TEST dword [RAX+0x1b0],0x8000` followed by
resource checks and calls through `[RAX+0x28]`, `[RAX+0x30]`, `[RAX+0x38]` with
`CMP EDI,0x1a` / `CMP EDI,0x28`. The **upscale mode** is not the slot value itself: `0x140a70580`
collapses the six `FSRUpscaling` values into four modes at the preset record's `+0x0c` byte
(0→0, 1/2→1, 3/4→2, 5→5).

Viewer: nothing; `cUpscaleMipBias` stays 0, which matches the game only when the mode is 0 (the shipped
`engine.ini` has 0 on every preset). The upscale pass itself and the meaning of modes 1/2/5 are
**UNKNOWN** — the consumer's calls were not resolved, so no render-scale or sharpness value is
available from the binary yet.

### 4.7 Feedback Quality (`FeedbackQualityLevel`, not one of the thirteen)

Read per preset at `[base + 0xd0 + preset*4]` by `0x140a70580` (`FUN_1400c5ff0` / `FUN_1400aec00`).
It is **not** in the thirteen-name table `0x145f046a0`, has no `CEngineSettings` slot and no change bit.
No consumer was found in this audit; the preset table's base is a runtime object (not the settings
singleton at `0x1462bc5e8`), so the singleton field scan cannot see it. Status: **NOT FOUND in the paths
examined** — scan described: the thirteen-name table read as bytes, the `0x140a70580` decompile, and
the 13 slot writes; not a whole-image search for the runtime object.

**Recommendation: leave this row greyed and say "stored by the engine, effect not found" rather than
"not implemented"** — the engine clearly records it (it is in every preset block of `engine.ini`), which
is a different fact from "the viewer does not implement it".

---

## 5. When the game changes resolution

### 5.1 What happens

```
WM_SIZE / SetWindowPos   (changes the window's client rect only)
  └─ rd3d::CDevice3D::Reset 0x141cd0f40      copies the client rect into the device
       141cd0f78  MOV EAX,[RDX+0x64]   ; window client width
       141cd0f7b  MOV [RCX+0x18],EAX   ; device Width
       141cd0f7e  MOV EAX,[RDX+0x68]
       141cd0f81  MOV [RCX+0x1c],EAX   ; device Height
  └─ rd3d::CDevice3D12::Reset 0x141d44ef0    (vtable +0x20)
       141d44f1a  CALL 0x141cd0f40
       141d44f36  CALL [RAX+0x30]                ; release the descriptor/allocator object at device+0x80
       141d44f3f  CALL [RAX+0x90]                ; 0x141d45b10: release the 2 frame buffers at device+0x2a8
       141d44f48  CALL 0x141d461d0               ; SetupSwapChain (full re-create)
       141d45241  CALL [RAX+0x68]                ; ResizeBuffers(2, w, h, fmt, 0)
       141d45392  CALL [RAX+0x88]                ; 0x141d45900 CreateFrameBuffers
  └─ rd3d::CDevice3D12::SetupSwapChain 0x141d461d0
       141d4621c  MOV EAX,[RBX+0x18] / 141d4621f MOV [RBX+0x210],EAX   ; desc.Width  = device width
       141d46225  MOV EAX,[RBX+0x1c] / 141d46228 MOV [RBX+0x214],EAX   ; desc.Height = device height
       141d46248  MOV R14D,1 / 141d4624e MOV qword [RBX+0x220],R14      ; SampleDesc = {1,0}
```

The trigger is **not** `WM_SIZE`: `Reset` has no direct call site (its only data reference is its own
vtable slot). The dispatch is per frame — `BeginFrame` → `TestDevice` → `FUN_141c40b60` (`141c40c41
CALL qword ptr [RAX+0x20]`) after `IsCurrent()` (vtable `+0x18`) answers 3 — so the device notices the
client-size change on the next frame and rebuilds then (`ENGINE-WINDOW.md` §12, §19.1). That is also
why a resize can be one frame late.

So a resolution change recomputes: the device width/height, the swap chain (release + re-create),
`ResizeBuffers`, the two frame buffers, and every size-dependent render target the device owns. No
format, sample count or buffer count is renegotiated (`SampleDesc{1,0}`, `BufferCount = 2` are re-emitted
as constants).

### 5.2 Do any quality rows change with it? — **no, at any preset including Ultra**

Instruction-level proof rather than inference: every access to the settings singleton is a RIP-relative
disp32 field, so the complete set of sites is enumerable.

* generic disp32 scan of both executable sections for `0x1462bc5e8`: **145 sites** in the whole image;
* sites inside the device module `0x141d40000…0x141d47000`: **one**, `0x141d45425` — the `Present`
  sync-interval read (`141d45429 MOV EDX,[RAX+0x70]`);
* sites inside `Reset` `0x141d44ef0…0x141d453d0`: **none**;
* sites inside `SetupSwapChain` `0x141d461d0…0x141d46700`: **none**.

`Reset` and `SetupSwapChain` therefore read no tier, write no change bit and call no helper. The only
setting a resize touches is v-sync, and only because `Present` reads `+0x70` every frame. UltraHigh
versus Low makes no difference to this: the resize path never looks at `+0x4c…+0x7c` or at `+0x104…+0x1a0`.

Corollary for the viewer: its `OnResize` (same rebuild) is at parity in *structure*; there is nothing
quality-related a resize should recompute, so "Ultra looks the same after a resize" is expected, and a
resolution change must not be used to explain any change in image quality.

### 5.3 Where resolution *does* enter a setting

| value | how it depends on the back buffer |
|---|---|
| Water `+0xf0` (0.5/0.5/1.0) | the planar reflection targets are `back buffer × +0xf0` (`ENGINE-ANTIALIASING.md` §ocean planar reflection) — the only tier value that scales with resolution |
| MinimumObjectSizeInPixels | **not** resolution-dependent in the engine: the test multiplies by the constant `540.0` (`0x141c90fbe`, `0x141d147d2`). The viewer multiplies by `viewportHeight/2` and `tan(fov/2)` (`PropCuller.cs:76-77,146`), which is a viewer rule — at 720p it culls 360/540 = 0.67× the pixel size the engine would use, i.e. ~1.5× more aggressively |
| Terrain `+0x164`/`+0x168` | byte budgets; scaled by `TerrainCacheSizeFactor` (`+0xb0`), not by resolution |
| Shadow `+0x108` | fixed map edges 2048…5120 |
| Texture `+0x180` | a mip level index, not a size |

---

## 6. Viewer status summary (one line per row)

| menu row | viewer status | where the viewer does it | reason |
|---|---|---|---|
| Graphics Quality | **Partial** | `GameQualityPreset.From` + relaunch, `RenderQualityOptions.cs:47` | 6 of 13 rows applied (ViewDistance, Texture, Terrain, AA, Shader, VSync); Water, Lighting, Shadow, Object, PostEffects, FSR, Feedback dropped |
| View Distance | **Real** | `TerrainBuilder.QualityTier`, `EngineQualitySettings`, `PropCuller` | same 0x58-byte record; three cull fields + LOD ladder live |
| Texture Quality | **Partial** | `TextureQuality.Apply/Resolve` | terrain material sets, cliff normal, bake DDS; props unaffected |
| Terrain Quality | **Partial** | `TerrainQuality.Active` | 3 of 7 fields; default path forces LOD bias 0 |
| Shader Quality | **Partial** | `Dx12Viewer.ActiveShaderQuality` | shipped `.fxo` globals only |
| Anti-Aliasing | **Real** | `Dx12Viewer._msaaSamples`, `ChooseMsaaSamples`, `ResolveSubresource` | scene MSAA + resolve; takes a sample count, not the device mode index |
| Resolution | **Partial** | `SetClientSize`, `OnResize` | window sizes are a 5-entry viewer literal; no `engine.ini` size, no exclusive fullscreen |
| V-Sync | **Real** | `InitialVsync`, `Present(1/0)` | engine.ini preset at start, live toggle, same field as the engine |

---

## 7. Ranked list of viewer placeholders to fix

Ranked by pixels affected per unit of evidence already available. Nothing here is implemented in this
audit; the build is owned elsewhere.

1. **Water Quality — the whole ocean.** Evidence is complete for the row (five fields + two byte gates +
   three shader defines, all in §4.1) and the shipped shader path is already cited
   (`water_ocean.fx:338-430`, `water_reflection.fx`). Needed: the planar `RTT_WATER_REFLECTION` pass at
   `back buffer × settings+0xf0`, gated on `+0xec`/`+0xed`, plus the Fresnel and sky-cube terms the
   viewer's `WaterPS` lacks. This is the largest visible gap and the row that most explains "no
   effect": at Ultra the game's sea reflects the island, the viewer's does not.
2. **Lighting Quality — SSAO.** Fully decoded (four numbers by tier + three defines, §4.2). Requires an
   SSAO pass in the viewer; until then the row can only be reported. Note tier 0 does **not** write the
   four fields (stale-value quirk) — a faithful port must keep that.
3. **Shadow Quality.** Values decoded (2048…5120, count 2…4); the derived block's consumer is found
   (`0x141e9ea00`), but the reader of `+0x108`/`+0x120` inside `CShadowManager` is not. Safe first
   increment: drive the viewer's single shadow map edge from `+0x108` and its cascade count from
   `+0x120`, and print that the partition *layout* is not modelled.
4. **Post-Processing gate.** Cheapest real effect: read the six bytes `+0x184…+0x189` and build the same
   flag word at `[+0xf8]` (§4.5). It converts a greyed menu row into a real on/off gate for the effects
   the viewer already runs.
5. **Object Quality.** Values and formula decoded (§4.4). Needs a per-object LOD floor in the prop path;
   the viewer already has `PropLod.Select`, so the floor is a bound on its result.
6. **FidelityFX SR.** Least decoded: the consumer at `0x141e854b0` was not resolved, so render scale and
   sharpness are unknown. Keep greyed; the honest statement is "engine rows exist, pass not decoded".
7. **Feedback Quality.** No consumer found. Keep greyed and reword to "stored by the engine, effect not
   found" (§4.7).

Cross-cutting fixes that come out of this audit, in the same ranking:

* The **Graphics Quality row must not claim the preset was applied** while 7 of its 13 keys are dropped.
  Either apply all 13 (1-6 above) or print, per preset selection, the seven `RenderOmission` rows that
  were skipped. Today the log says `quality engine.ini preset UltraHigh: tier 4, Texture 2, Terrain 2`
  and is silent about the rest.
* **PropCuller's half-height** should be the engine's constant `540.0`, not `viewportHeight/2`, or the
  deviation must be printed. As it stands the screen-size cull is not engine parity at any window size
  other than 1080p (§5.3). The `tan(fov/2)` substitution is a separate, defensible viewer rule.
* **Three menu reason strings are factually wrong** (§0.3): Object, Lighting and Shadow. Fixing the text
  is not cosmetic — it is the only documentation a user sees for a greyed row.

---

## 8. What is still UNKNOWN (with what was tried)

| question | status | what was tried |
|---|---|---|
| how the 13 preset **bytes** become the 13 `settings+0x4c` **dwords** | **UNKNOWN** | `0x140a70580` writes bytes into a runtime preset table (`[base + 0x40 + i*0x18]` is a pointer to 13 bytes); the writer of `settings+0x4c…+0x7c` reached from a preset selection was not found. The applier `0x141c35770` writes those slots only from its caller's 0x40-byte block (`0x141c35950`-`0x141c35992`), and `FUN_141c356d0` re-applies the live block at `settings+0x40` (`FUN_141c42600(uRam_1462d7748, param_1 + 0x40, 0xfffffffd)`). No instruction that copies preset-table bytes into the slots was located |
| AA / VSync applier function identities | **UNKNOWN (site known)** | they are `[CRenderEngine vtable +0xd8]` and `+0xe0` (`0x141c42663`, `0x141c4268c`). `[0x1462bc5e0]` reads as 0 in the shipped image (runtime pointer) and no `MOV [rip+disp],r64` store to it was found by a byte scan of both executable sections, so the vtable base was not resolved statically. A live read-only read of `[0x1462bc5e0]` would give it |
| what `+0x174`/`+0x178` bytes name | **UNKNOWN** | four byte comparisons found (`0x141de7580`, `0x141de77da`, `0x141de7c1e`, `0x141de897c`); no define string is pushed at those sites. The "BUMP_ENABLED / CAVITY_MAP" reading in the viewer's menu text is unproven |
| the FSR upscale pass and modes 1/2/5 | **UNKNOWN** | consumer `0x141e854b0` located and its flag test verified; the calls through `+0x28/+0x30/+0x38` (`CMP EDI,0x1a` / `0x28`) were not resolved to functions |
| FeedbackQualityLevel consumer | **NOT FOUND** | scan stated in §4.7 |
| SMAA `+0x64` consumer | **NOT FOUND** (unchanged) | the earlier whole-`settings` field scan stands; this audit did not re-run it |
| `+0x108`/`+0x10c`/`+0x120` readers inside the shadow manager | **NOT FOUND** | the block's only proven consumer is the rebuild at `0x141e9ea00` |

---

## 9. Reproduction

```powershell
$g = "powershell -ExecutionPolicy Bypass -File tools\annore\ghidra.ps1 --project ghproj_settings"
& $g clone ghproj_anim ghproj_settings            # private copy, no lock contention
& $g decomp 0x141c35770                            # ApplyAndClamp: clamp + header
& $g decomp --create 0x141c358fb                   # 378-byte tail: copy, 6 helpers, Texture, PostEffects
& $g decomp 0x141c42600                            # per-frame applier + AA/VSync fan-out
& $g decomp 0x14f8dd560                            # Terrain writer (+ const/XOR decode below)
& $g decomp 0x140a70580                            # preset block loader (13 keys + Feedback + Upscaling)
& $g const 0x1526a9f82 0x1526a9f8c 0x1526a9f90 0x1526a9f94 0x1526a9f98 0x1526a9f9e 0x1526a9fa2
& $g disasm 0x141e98a02 0x141e98a80                # AA: MSAA_ENABLED / AA_SAMPLES
& $g disasm 0x141e98710 0x141e98760                # Shader: SHADER_QUALITY
& $g disasm 0x141d461d0 0x141d462a0                # SetupSwapChain: SampleDesc{1,0}
& $g disasm 0x141c90f90 0x141c91010                # the pixel cull using DAT_14550ded8
```

XOR decode (all six Terrain obfuscated fields), from `const` output:

```
+0x164 t1 = 0xc7495641 ^ 0xcd495641 = 0x0a000000 = 167,772,160
+0x168 t1 = 0xa20f87c6 ^ 0xa34f87c6 = 0x01400000 =  20,971,520
+0x170 t1 = 0x348d4ec3 ^ 0x348d4ec0 = 3
+0x174 t1 = 0x8e8d4936 ^ 0x8e8d4836 = 0x100
+0x178 t1 = 0xf6a9 ^ 0xf6a8 = 1              (u16)
+0x17c t1 = 0x8b4c3c5d ^ 0x8b4c3c5c = 1
+0x164 t2 = 0x5fc3a20f ^ 0x5343a20f = 0x0c800000 = 209,715,200
+0x174 t2 = 0x0f159988 ^ 0x0e149889 = 0x01010101
+0x178 t2 = 0xc3a2 ^ 0xc2a3 = 0x0101          (u16)
compare size = 0x89482434 ^ 0x89482428 = 0x1c = 28
```

Reference scans used for the decisive statements:

* `0x14550ded8` / `0x14550d68c` / `0x1451e3780` — generic disp32 scan over every byte of both executable
  sections (4-byte window, `target − (va + i + 4)`), 5 / 5 / 1 hits.
* `0x1462bc5e8` — same scan, 145 sites image-wide, 1 in the device module (`0x141d45425`), 0 in
  `Reset`, 0 in `SetupSwapChain`.
