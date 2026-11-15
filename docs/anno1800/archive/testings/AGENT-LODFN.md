# AGENT-LODFN — the exact distance→LOD rule in Anno1800.exe

Game: 1800        Topic: archive
Status: historical
Last verified: 2026-11-06 (mtime)
Supersedes: -        Superseded by: -

Scope: `rd3d` renderer, shipped `data/config/engine/enginesettings/default.xml`, settings singleton
`[0x1462bc5e8]`. All addresses are VAs (image base `0x140000000`). Work done in the disposable
project copy `...\annore\ghproj_cfg`; four functions were created there (`0x141E50380`,
`0x141E4FFF0`, `0x141C352E0`, `0x141EBC2B0`).

**Result: the function is found and decompiled. The test is `dist2 < d[i]2`, scanned from index 0
upward, first match wins; index 5 means "not drawn".**

---

## 1. The function: `FUN_141e50380` (entry `0x141E50380`, body `0x141E50380..0x141E50497`)

Signature after decompilation (`decomp 141e50380`):

```c
int FUN_141e50380(undefined8 ctx, char bAllowCull, float dist2, float objSize, float *fadeOut)
```

`0x141E50384 — MOV R9,[0x1462bc5e8]` loads the `rd3d::CEngineSettings` pointer; every following
access is `[R9+disp]`, i.e. the settings **object**, not the global.

### 1.1 The selection loop (verbatim, `0x141E503AA`–`0x141E503D5`)

```
0x141E50397  MOV EAX,[R9+0x84]      ; forced-LOD override
0x141E5039E  TEST EAX,EAX
0x141E503A0  JNS 0x141E50493        ; >= 0  -> return that value unchanged (epilogue)
0x141E503AA  LEA RAX,[R9+0xD4]      ; &tier.LOD0²   (see §2 for why +0xD4)
0x141E503B1  MOV EBX,0x5            ; count = 5, and 5 is also the "no LOD" value
0x141E503B6  XOR EDX,EDX            ; i = 0
0x141E503B8  MOV R11D,EBX           ; level = 5 (default)
0x141E503BB  XOR ECX,ECX
0x141E503C0  MOVSS XMM0,[RAX]       ; d2[i]
0x141E503C4  COMISS XMM0,XMM2       ; compare d2[i] with dist2
0x141E503C7  JA 0x141E503D9         ; if (d2[i] > dist2) -> break
0x141E503C9  INC EDX                ; i++
0x141E503CB  INC RCX
0x141E503CE  ADD RAX,4              ; next float
0x141E503D2  CMP RCX,RBX            ; i < 5 ?
0x141E503D5  JL 0x141E503C0
0x141E503D7  JMP 0x141E503DC
0x141E503D9  MOV R11D,EDX           ; level = i   (only reached on the break)
```

Ghidra's own rendering of the same loop:

```c
pfVar2 = (float *)(_DAT_1462bc5e8 + 0xd4);
iVar4 = 0; iVar5 = 5;
do {
  if (param_3 < *pfVar2) { iVar5 = iVar4; break; }   /* param_3 = dist2 */
  iVar4++; pfVar2++;
} while (iVar4 < 5);
```

So the rule is

```
level = min{ i in 0..4 : dist2 < d[i]² }        (5 if no i matches)
```

`d[i]²` is read from `settings+0xD4+4*i`; the compared value is the squared distance `XMM2`.

### 1.2 Post-processing (all inside the same function)

```
0x141E503DC  MOV EAX,[R9+0x80]      ; floor
0x141E503E6  CMOVGE EAX,R11D        ; level = max(level, settings+0x80)
0x141E503ED  JNZ 0x141E503F9        ; (only if bAllowCull == 0 do the next two lines run)
0x141E503EF  CMP EAX,EBX            ; level == 5 ?
0x141E503F6  CMOVE EAX,ECX          ; ... then level = 4 (ECX=4)
```

Fade / distance cull (only when `fadeOut != 0 && bAllowCull`):

```
0x141E50403  MOVSS XMM1,[R9+0x9C]   ; ObjectViewDistance²  (embedded tier +0x0C)
0x141E50412  SUBSS XMM0,[0x14550DF94] ; fadeStart = fadeEnd - 9999.0f  (0x461C3C00 = 9999.0)
0x141E5040C  COMISS XMM2,XMM1 ; JBE ...   ; if (dist2 > ObjectViewDistance²) { *fadeOut = 0; return 5; }
0x141E50441  DIVSS XMM2,XMM1              ; t = (dist2-fadeStart)/(fadeEnd-fadeStart)
0x141E5044D  MAXSS XMM0,XMM2 / MINSS XMM0,XMM1
0x141E50455  SUBSS XMM1,XMM0              ; *fadeOut = 1 - clamp(t,0,1)
0x141E50465  UCOMISS XMM1,XMM3 ; 0x141E5046C MOV EAX,EBX  ; if (*fadeOut == 0) return 5;
```

Minimum-size cull (the last check):

```
0x141E50477  CMP EAX,EBX ; JGE 0x141E5048F   ; level < 5 ?
0x141E5047B  TEST R10B,R10B ; JZ 0x141E5048F ; bAllowCull ?
0x141E50480  MOVSS XMM0,[R9+0xB8]            ; MinimumObjectSizeInPixels (embedded tier +0x28)
0x141E50489  COMISS XMM0,XMM4                ; compare with objSize
0x141E5048C  CMOVA EAX,EBX                   ; if (minSize > objSize) level = 5
```

### 1.3 Caller

`0x141DA7036 — CALL 0x141e50380`, and `0x141DA703B — CMP EAX,5 / JGE` (5 = skip the object).
The distance argument is prepared two lines earlier:

```
0x141DA700E  MULSS XMM2,[RAX+0xBC]   ; dist2 *= settings+0xBC  (embedded tier +0x2C = PropFadeDistanceMultiplier)
0x141DA701B  MULSS XMM2,XMM8         ; other branch, same slot
0x141DA7020  MOVZX EDX,[RSI+0x21] / NOT DL / AND DL,1  ; bAllowCull = !(flags & 1)
```

The caller passes `fadeOut = 0` (`0x141DA702A MOV qword [RSP+0x20],0`), so the fade block is skipped
on this path.

---

## 2. Which array is actually read — `settings+0xD4`, not `settings+0x198`

`0x141E503AA — LEA RAX,[R9+0xD4]`.

The settings object contains an **embedded tier struct at `+0x90`** (0x58 bytes), filled by the
constructor:

* `0x141C34DF2 — CALL 0x141C720F0` with `param_1 + 0x90` (`decomp 141c34cd0` prints
  `func_0x000141c720f0(param_1 + 0x12)` on an `undefined8*`, i.e. `+0x90`).
* `0x141C720F0` writes the compiled default tier, whose `+0x30..+0x40` are `20/60/140/200/400` and
  `+0x44..+0x54` are their squares.
* Therefore `settings+0xD4 = 0x90 + 0x44` = **LOD0² of that embedded tier**, and `+0xD8..+0xE4` are
  LOD1²..LOD4². `settings+0x9C = 0x90 + 0x0C` = ObjectViewDistance², `+0xB8 = 0x90 + 0x28` =
  MinimumObjectSizeInPixels, `+0xBC = 0x90 + 0x2C` = PropFadeDistanceMultiplier — exactly the field
  map of the tier struct, and exactly the fields the three checks above use.

The XML-parsed tier vector is a **different** array:

* `FUN_141C352E0` (`decomp 141c352e0`) is the `<EngineSettings>` handler. It computes
  `count = (*(+0x1A0) - *(+0x198)) / 0x58`, caps it at 5, and for each `i` calls
  `FUN_141C72190(vector + i*0x58, node)` with the name `QualityLevel%d`. It writes **only** into the
  vector; it never touches `+0x90`.
* `xref 141c720f0` → exactly one reference, `0x141C34DF2` (the constructor). Nothing re-fills the
  embedded tier.
* `xref 141c72190` → `0x141C35416` (the tier loop above), `0x141CF6A13` and `0x141CF6A33`
  (`FUN_141CF6A00`, a single-tier variant, called from the same loop at `0x141C352E0` with
  `vector + i*0x58`).

Consequence, and it is important: **the LOD selector reads the compiled defaults, and no code in
`.text` copies the parsed vector into `+0x90`.** See the UNKNOWN list (§5) — this is the one open
point, and it is the only reason the shipped XML values might still be authoritative.

---

## 3. Answers to the four questions

| Question | Answer | Proof |
|---|---|---|
| `dist2 >= d[i]²` (switch) or `dist2 < d[i]²` (start)? | **`dist2 < d[i]²`** — break on the first index whose squared distance is *above* the object's squared distance. `d[i]` is therefore the distance at which the engine leaves LOD *i* (a switch distance); LOD *i* is used for `d[i-1] <= dist < d[i]`. | `0x141E503C4 COMISS XMM0,XMM2` + `0x141E503C7 JA`; decompiled `if (param_3 < *pfVar2)` |
| Scan from 0 upward or 4 downward? | **From 0 upward**, first match wins, so the index grows monotonically with distance. | `0x141E503B6 XOR EDX,EDX` … `0x141E503C9 INC EDX` … `0x141E503D5 JL` |
| Index at distance 0 for Low = `0/0/40/110/375`? | **2.** `d2[0]=0`, `d2[1]=0` are not `> 0`, `d2[2]=1600 > 0` → break at i = 2. Low therefore never uses LOD0 or LOD1: it starts at LOD2. | rule above applied to `0x141E503C0..0x141E503D5` |
| Index at distance 0 for the compiled defaults `20/60/140/200/400` (what the code actually reads today) | **0** (`400 > 0` at i = 0). | `0x141E503AA` + `0x141C720F0` defaults |

Value 5 is not a mesh LOD: it means "do not draw". It is produced by (a) the loop falling through,
(b) `dist2 > ObjectViewDistance²`, (c) `*fadeOut == 0`, (d) `objSize < MinimumObjectSizeInPixels`.
When `bAllowCull == 0` the fall-through 5 is turned into 4 (`0x141E503F6 CMOVE EAX,ECX`).

`settings+0x80` (floor) and `settings+0x84` (forced level, `-1` = automatic) are engine-settings
fields outside the tier; `0x141C41A0D` writes `0xFFFFFFFF` to `+0x84` and `0x141C40F13` writes a
caller-supplied value there. *Inferred* from those writes: `+0x84` is a debug/benchmark LOD override,
`+0x80` a minimum-level clamp. The instructions that consume them are cited above; their writers were
not traced further.

---

## 4. Task 1 — the 41 undefined `[0x1462bc5e8]` reader sites

All 41 `NOFUNC` sites from `xrefd 1462bc5e8` were disassembled (`disn <ref> 48`, 21 + 20 sites).
**None of them reads the tier vector (`+0x198`/`+0x1A0`) and none reads a tier LOD field
(`+0x30..+0x54`).** They read scalar settings fields of the same object, for example:

```
0x141E50384  MOV R9,[0x1462bc5e8]   then  LEA RAX,[R9+0xD4]   <-- the LOD selector (§1)
0x141C4264D  TEST byte [RDX+0x1B0],0x80        ; dirty bit 0x80
0x141C42670  TEST dword [RDX+0x1B0],0x400       ; dirty bit 0x400
0x141C40F13  MOV [RAX+0x84],ECX                ; forced LOD level
0x141C41A0D  MOV [RAX+0x84],0xFFFFFFFF         ; forced LOD = auto
0x141D1375F  MOVSS XMM0,[RDX+0xA4] / [RDX+0xAC]  ; ClusterStartDistance²/ClusterViewDistance² (fade test)
0x141D1471C  MOVSS XMM3,[RAX+0x9C]             ; ObjectViewDistance²
0x141DA6DBF  MOVSS XMM6,[RAX+0x9C] / DIVSS [RAX+0xBC]
0x141DE3B82  MOVSS XMM1,[RBX+0xB0]             ; TerrainCacheSizeFactor (embedded +0x20)
0x141DA64D5  MOV EDX,[RAX+0x170]
0x141EE3207  MOV ECX,[RAX+0x7C] ; jump table on 0..5
```

So the earlier "36 of 44 readers are undefined" obstacle was a red herring: the LOD consumer was
among them all along (`0x141E50384`), but it never mentions `+0x198` or `+0x30..+0x54` — it reads
`+0xD4` off the same base register, which is why every scan for tier-relative offsets missed it.

Note on the earlier exhaustive scans (still valid, and now explained): there is no unrolled 5-way
`comiss` ladder anywhere in `.text` (all 171 `comiss/ucomiss [reg+disp8]` sites with
`disp8 ∈ 0x30..0x54` were enumerated and grouped; none is 5 consecutive offsets in the rd3d cluster),
no indexed `comiss` loop over floats in rd3d (27 `0F 2F 04` sites in the whole image, none in
`0x141C0000..0x14200000`), and no `imul ...,0x58` in rd3d. The real code is a **loop over a pointer
(`LEA RAX,[R9+0xD4]`, `ADD RAX,4`)** — the one shape those scans could not see.

---

## 5. UNKNOWN list

1. **UNKNOWN — whether the parsed XML `LODDistances` ever reach `settings+0xD4`.**
   Proven: the selector reads `+0xD4` (`0x141E503AA`); `+0x90` is initialised only by the constructor
   (`0x141C34DF2` → `0x141C720F0`, sole xref); the `<EngineSettings>` handler writes only the vector
   (`0x141C35341`/`0x141C35390`, `decomp 141c352e0`).
   Missing evidence: a copy `vector[q] → settings+0x90`, or any read of `[0x1462bc5e8]+0x198` outside
   the loader. Not found in `.text`; the six `<EngineSettings>` group handlers are `jmp` thunks into
   `.text1` (`0x141C35A80→0x14F8DA980`, `0x141C35B60→0x14F8DB090`, `0x141C35C60→0x14F8DB900`,
   `0x141C35DC0→0x14F8DC270`, `0x141C35EB0→0x14F8DCD00`, `0x141C35FF0→0x14F8DD560`) and were **not**
   decompiled, so a copy there is not excluded.
   If no such copy exists, the shipped `LODDistances` values have no effect on LOD selection and the
   compiled defaults `20/60/140/200/400` are what the engine uses at every quality level.
2. **UNKNOWN — the exact meaning of `settings+0x80` (floor) and `+0x84` (forced level).** Their
   consumers are proven (§1.1/§1.2); their writers (`0x141C40F13`, `0x141C41A0D`) were not traced to
   a UI/quality path.
3. **UNKNOWN — which field selects the quality tier at runtime.** `+0x180` is a 3-valued inverted
   enum (`0→2, 1→1, 2→0`, `0x141C351A5..0x141C351CB`), not a 0..4 tier index, and it is copied to
   `[renderer+0x48]` (`0x141EBC305`) — it does not index the vector.
4. **Not investigated:** the 5 `comiss`-free paths in `.text1` that reference `0x1462bc5e8`
   (`0x14F967050`, `0x14F9B28A0` plus the three data-only refs); both disassembled stubs are plain
   field getters (`[settings+0x180] → [rcx+0x48]`, `[settings+0x104..0x114] → [rcx+0x1E0]`).

---

## 6. Reproduction

```
ghidra.ps1 decomp 141e50380 --create     # --create defines the missing function
ghidra.ps1 disasm 141e50384 141e504f4    # loop + clamp (0x170 bytes)
ghidra.ps1 disasm 141e50477 141e50499    # minimum-size cull (0x22 bytes)
ghidra.ps1 decomp 141c34cd0              # ctor: +0x90 default tier, vector resize(5)
ghidra.ps1 decomp 141c352e0              # <EngineSettings>: QualityLevel%d -> vector[i]
ghidra.ps1 xref 141c720f0                # sole caller: the ctor
```
