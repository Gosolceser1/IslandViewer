# The formats we do not read

Game: 1800        Topic: readers
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Nine extensions, 151,985 shipped files, and — before this walk — no reader in the island renderer
for any of them. This document answers one question per extension: **what is it, which engine
function reads it, and does the island render path need it?**

**Nothing described here is implemented.** No parser, no loader, no class was added for any of
these nine formats. Where a reader *does* already exist (it does for three of them) it is named,
and it lives outside this document's scope. Every statement below is either a hexdump of a real
shipped file or a decompiled instruction with its address.

Method, in the order AGENTS.md requires:

1. grep the corpus (`corpus\named.c`, `corpus\renderer.c`, the `.index.tsv` files) — no JVM;
2. locate the extension literal by a byte scan of `Anno1800.exe`, then find the `lea` that reaches
   it (Ghidra had no reference records for these `.xtext` literals, so the sites were recovered
   from the instruction bytes and confirmed by `disasm`);
3. decompile the owning function in project `ghproj_cfg`;
4. extract one real shipped file per format with `tools\RdaConsole read` and dump its first 64
   bytes, so the magic is evidence and not a guess.

One caveat on tooling, stated up front: project `ghproj_cfg` has only **1,157 defined strings** and
none of these extension literals among them, so Ghidra has no `ReferenceManager` records pointing
at them. Every field name and extension literal below therefore comes from one of two places — the
decompile in `corpus\renderer.c` (project `ghproj_anim`, which does have string data defined) or a
raw byte dump of the `.xtext` address — and each one is quoted with its address so the two agree.

---

## 0. The finding that changes the picture: four of the nine are text

The brief called all nine "binary formats". They are not. Four are **plain text documents** with a
`<Tag>value</>` grammar, and the hexdump proves it:

| ext | first bytes of a real shipped file |
|---|---|
| `.ifo` | `3c 49 6e 66 6f 3e 0d 0a` = `<Info>\r\n` |
| `.fc` | `3c 44 75 6d 6d 79 52 6f 6f 74 3e` = `<DummyRoot>` |
| `.rdp` | `3c 46 72 61 6d 65 43 6f 75 6e 74 3e` = `<FrameCount>` |
| `.a7me` | `3c 41 6e 6e 6f 45 64 69 74 6f 72 4c 65 76 65 6c 3e` = `<AnnoEditorLevel>` |

So the "we read none of them" problem is smaller than it looked: reading them needs the same
`<Tag>` grammar our `.prp` / `.cfg` tokeniser already handles, not a new binary decoder.

### 0.1 One document layer, two encodings

All nine (except the two Wwise audio formats) are documents in the engine's own FileDB/BBDom
layer, which has a **text** and a **binary** encoding behind one interface:

| role | address | proving line |
|---|---|---|
| binary document reader | `FUN_14008c420` `0x14008c420` | reads a 4-byte node id, compares it against `-1` to pop a level (`if (uStackX_8 == -1) { *(int *)(param_1 + 0x8c) += -1; return ...; }`), reads a count (`if (uStackX_18 < 1) { if (uStackX_18 == -1) { *(undefined4 *)(plVar12 + 3) = 0xffffffff; ...`), recurses |
| text document reader | `FUN_14008c860` `0x14008c860` | tokenises `'!'` comments and `'/'` closing tags: `if ((aiStackX_18[0] < 5) \|\| (*pcVar4 != '!')) { ... if (*pcVar4 != '/') goto ...` |
| attribute accessor (read **and** write) | `FUN_1400903e0` `0x1400903e0` | `if (*(char *)(param_1 + 0x91) == '\0')` → write branch (`FUN_14008b120` open node, `FUN_14008b3e0`, `FUN_14008b280` close); else → read branch, walks `param_1+0x20` children and `strcmp`s the name |
| node open / close | `FUN_14008b120` `0x14008b120` / `FUN_14008b280` `0x14008b280` | used as a bracket around every child in the readers below |
| encoding selector | `FUN_141edac80` `0x141edac80` | `if (*(char *)(puVar13 + 9) == '\0') cVar4 = FUN_14008c860(); else { *(undefined4 *)(puVar13 + 0x8c) = 0; cVar4 = FUN_14008c420(puVar13, uVar14); }` |

A document reader is therefore just a list of `FUN_1400903e0(ctx, "FieldName", &field, default)`
calls — and *that* is how every field name in the rest of this document was obtained.

---

## 1. `.ifo` — 10,206 files, 48,972,924 B — **TEXT** — NOT NEEDED

### Magic

`data/cdlc04/graphics/vehicles/airship/airship.ifo` (6,030 B):

```
000000  3c 49 6e 66 6f 3e 0d 0a 20 20 3c 42 6f 75 6e 64  |<Info>..  <Bound|
000010  69 6e 67 42 6f 78 3e 0d 0a 20 20 20 20 3c 4e 61  |ingBox>..    <Na|
000020  6d 65 3e 42 6f 75 6e 64 69 6e 67 42 6f 78 3c 2f  |me>BoundingBox</|
000030  4e 61 6d 65 3e 0d 0a 20 20 20 20 3c 50 6f 73 69  |Name>..    <Posi|
```

No magic number. The file *is* XML-shaped text.

### Engine class and address

| what | address | proving line |
|---|---|---|
| path builder (strips the extension, appends `.ifo`) | `FUN_141dff5a0` `0x141dff5a0` | `FUN_14004e610(param_2,&UNK_145112800,4,param_4,0x20);` — `lea rip @ 0x141dff638` resolves to `0x145112800` = UTF-16 `".ifo"` |
| document body | `FUN_141dff700` `0x141dff700` | `FUN_141e0f600(param_2,"BoundingBox",param_1 + 8,param_4,0);` then `"MeshBoundingBox"`, then `"IntersectBox"`, `"Dummy"`, `"Sequence"`, `"Spline"` |
| one bounding-box record | `FUN_141e00980` `0x141e00980` | `FUN_1400903e0(param_2,&DAT_145050ffc,param_1,0);` + `FUN_141e00740(param_2,&UNK_145202ab8,param_1 + 4);` + `..._145202aa8, param_1+0xc` + `..._145202b28, param_1+0x14` |

Resolved literals (byte dump of `.xtext`):

| address | bytes | meaning |
|---|---|---|
| `0x145112800` | `2e 00 69 00 66 00 6f 00` | `".ifo"` (UTF-16) |
| `0x145050ffc` | `"Flags"` | first attribute of a box record |
| `0x145202ab8` | `"BBoxCenter"` | position |
| `0x145202aa8` | `"BBoxXExtents"` | extents |
| `0x145202b28` | `"BBoxZExtents"` | extents |

### Contents

The field set of `FUN_141dff700` matches the shipped file exactly — a tag census of
`airship.ifo` gives `BoundingBox`, `MeshBoundingBox`, `DisableFeedbackArea`, `IntersectBox` ×3,
`Dummy` ×10, `Sequence` ×3 (with `Id`, `Duration`, `Looped`, `Speed`), each box carrying
`Name`/`Position`/`Rotation`/`Extents` as `xf/yf/zf/wf`. So `.ifo` is the **model's part
description**: per-part bounding box, mesh box, hit boxes, animation attachment dummies and named
sequences.

### Island render path

The model loader reaches it through `FUN_141dff5a0`. **No code caller of `FUN_141dff700` was
found** — its only reference record is a `.pdata` entry at `0x159b3b9b8`, so the engine-side call
site is UNKNOWN. What is certain is that nothing in the `.ifo` feeds triangle data: it holds
boxes, dummies and sequence timing.

**Verdict: NOT NEEDED.** We draw props from `.prp` + `.rdm`, which already give the mesh and the
material. `.ifo` would only be worth reading if we wanted per-part selection/hit volumes or dummy
attachment points, and neither is drawn.

---

## 2. `.bfg` — 7,885 files, 317,830,958 B — **BINARY** — NOT NEEDED

### Magic

`data/cdlc04/graphics/vehicles/airship/airship.bfg` (211,176 B):

```
000000  00 00 00 00 02 00 00 00 04 00 00 00 01 80 00 00  |................|
000010  0b 00 00 00 00 00 00 00 04 00 00 00 02 80 00 00  |................|
000020  03 00 00 00 00 00 00 00 30 00 00 00 03 80 00 00  |........0.......|
000030  99 c1 39 bf e4 5a 9c 40 06 81 05 40 4d 4c 9d 3f  |..9..Z.@...@ML.?|
```

**No magic number.** The shape is `[u32 length][u32 tag][payload]` with tags `0x8001`, `0x8002`,
`0x8003`; at `0x2c` a length of `0x30` is followed by 48 bytes of `f32`. The last 16 bytes are a
footer:

```
... f1 16 00 00 | 80 37 03 00 | f8 37 03 00 | 08 00 00 00 | fd ff ff ff
```

i.e. `[0x000016f1][0x00033780][0x000337f8][8][0xfffffffd]` — two offsets into the file, a
constant `8`, and a terminator. The same footer shape appears in `.brp` and `.fxo` with a
different terminator (§3, §7), which is the strongest single piece of evidence that the three
share one container.

### Engine class and address

`.bfg` is derived from a **`.cfg`** path by literal replacement — proven by the instruction, not
by the name:

| what | address | proving line |
|---|---|---|
| replace `.cfg` → `.bfg` | `FUN_141e5ed70` `0x141e5ed70` | `lea rip @ 0x141e5eda8` → `0x145112640` = UTF-16 `".cfg"`; `lea rip @ 0x141e5ed93` → `0x145202a98` = UTF-16 `".bfg"`; both stored as `{ptr,len=4}` pairs and passed to `FUN_1400525b0(param_1,&puStack_18,&puStack_28,param_4,1)` |
| replace **all** `.cfg` → `.bfg` in a path | `FUN_141e59210` `0x141e59210` | `for (lVar9 = FUN_140055750(ppppuVar15,lStack_1f8,0,&DAT_145112640,4); ...) { FUN_140054450(appppuStack_208,lVar9,4,L".bfg",4); ... }` (corpus `renderer.c:391904`), with `lea rip @ 0x141e59a29` → `0x145202a98` |
| loader | `FUN_141e5edf0` `0x141e5edf0` | 1,649-byte function, reached from `FUN_141e570d0` |

Call chain that is proven by `xrefs_to`:

```
FUN_141e5d7f0 0x141e5d7f0   (+0x2c8)  -> FUN_141e570d0
FUN_141e570d0 0x141e570d0   (+0x15)   -> FUN_141e59210     (build .bfg path, load asset)
FUN_141e570d0                          -> (**(*plVar4 + 8))(plVar4)   virtual call on the loaded object
FUN_141e570d0                          -> FUN_141e571b0, then map insert at param_1+0xc8
```

### Contents

The `.cfg` it mirrors is the model/object config we already parse as text
(`<Config><ConfigType>MAIN</ConfigType><Center.x>…<Models><Config><ConfigType>MODEL…`). The
`.bfg` is the same document in the binary encoding, so it carries the model part tree,
transforms, mass/drag and flags. **Not independently decoded** — no field list is claimed here.

### Island render path

The chain above starts at `FUN_141e5d7f0`, an asset-loading entry point. `.bfg` carries no mesh:
the airship's body and LODs are `.rdm` (`rdm/airships_hull.rdm`, `rdm/airships_lod1..4.rdm`,
`rdm/airships.rdm`), and the `.bfg` sits next to `airship.cfg` (86,544 B) as its 211,176 B binary
form.

**Verdict: NOT NEEDED.** It is the binary twin of a file we already read as text. Reading it would
duplicate `PropDescriptor` for no new geometry.

---

## 3. `.brp` — 3,424 files, 17,465,765 B — **BINARY** — NOT NEEDED

### Magic

`data/cdlc05/graphics/props/decals/dirt_01.brp` (216 B, the whole file):

```
000000  00 00 00 00 02 00 00 00 00 00 00 00 03 00 00 00  |................|
000010  00 00 00 00 04 00 00 00 00 00 00 00 00 00 00 00  |................|
000020  0c 00 00 00 01 80 00 00 01 00 00 00 00 00 00 00  |................|
000030  01 00 00 00 00 00 00 00 0c 00 00 00 02 80 00 00  |................|
```

**No magic number**, same `[length][tag 0x8001…]` shape as `.bfg`. Footer:
`[0x78][0x98][8][0xfffffffe]` — the terminator is `0xfffffffe` here against `0xfffffffd` in
`.bfg`/`.fxo`, which reads as *version 2* against *version 3* of the same container (inferred
from the trailing constant, not traced). The six ASCII runs in the file are at offsets
130/135/140/162/175/186:

```
Prop | Data | ProbeGrid | GridOriginRS | Dimensions | VoxelSizeRS
```

### Engine class and address

`.brp` is derived from a **`.prp`** path:

| what | address | proving line |
|---|---|---|
| replace `.prp` → `.brp` | `FUN_141e919c0` `0x141e919c0` | `lea rip @ 0x141e919f8` → `0x1451127f0` = UTF-16 `".prp"`; `lea rip @ 0x141e919e3` → `0x145202a88` = UTF-16 `".brp"`; `FUN_1400525b0(param_1,&puStack_18,&puStack_28,param_4,1)` |
| loader | `FUN_141e91ed0` `0x141e91ed0` | builds the `.brp` path, then `FUN_141f78490(uVar6,appuStack_180,lVar4,1,lVar20,0x60,0)` requests the asset; on completion `FUN_141e0f390(plVar1,apppuStack_190,appuStack_180)` and `FUN_141ceeaa0(param_1 + 0xb8,appuStack_158,&lStackX_10)` |
| probe-grid map insert | `FUN_141ceeaa0` `0x141ceeaa0` | red-black tree insert keyed by a 64-bit id (`if (*param_3 <= (ulonglong)plStack_28[4]) …`) |
| low-poly distance cluster | `rd3d::CLowPolyData::Add` `0x141cd9050` | named by its own log string `"rd3d::CLowPolyData::Add"` (`corpus\named.c:302539`) and the source path `…\RenderEngine\Common\DistanceCluster\LowPolyData.cpp` (`corpus\named.c:302536`) |

Caller of the loader: `FUN_141ddf610` `0x141ddf610` at `+0x1e7`, which is itself called from
`FUN_141da6d90` `0x141da6d90` at `+0x187`.

### Contents

`Prop/ProbeGrid [Dimensions, GridOriginRS, VoxelSizeRS]` plus one `Occlusion` record per probe
voxel, and `Prop/LowPolyData` (a distance-cluster impostor mesh with texture sets and materials).
This is already decoded, with a worked example, in **`docs/anno1800/island/PROP-MODELS.md` §5** — that section is
the reference and is not repeated here.

### Island render path

Render-side, yes: the probe grid feeds `CSessionProbeGrid` and `LowPolyData` is the distance
cluster. But our renderer takes prop geometry from `.prp` + `.rdm`, and `PROP-MODELS.md` §5 shows
a `LowPolyData` block that is a 6-triangle impostor where the `.prp` names a real tree.

**Verdict: NOT NEEDED.** Same reasoning as `.bfg`: binary twin of `.prp`, and the one thing it
adds (baked occlusion probes) is lighting data our bake does not consume.

---

## 4. `.fc` — 2,017 files, 64,914,725 B — **TEXT** — NOT NEEDED

### Magic

`data/cdlc05/graphics/buildings/ornamental/canal/irrigation_channel_ground.fc` (4,929 B):

```
000000  3c 44 75 6d 6d 79 52 6f 6f 74 3e 3c 68 61 73 56  |<DummyRoot><hasV|
000010  61 6c 75 65 3e 31 3c 2f 68 61 73 56 61 6c 75 65  |alue>1</hasValue|
000020  3e 0d 0a 3c 4e 61 6d 65 3e 3c 2f 4e 61 6d 65 3e  |>..<Name></Name>|
000030  0d 0a 3c 47 72 6f 75 70 73 3e 3c 69 3e 3c 68 61  |..<Groups><i><ha|
```

### Engine class and address

| what | address | proving line |
|---|---|---|
| document reader | `FUN_140cab680` `0x140cab680` | `FUN_140cbb400(param_2,&UNK_1451129c0,param_1 + 0x2c8,0);` then, in the read branch, `FUN_14008b120(param_2,&UNK_1451129d0); FUN_140ce7230(param_2,0,param_1 + 0x330); FUN_14008b280(param_2,&UNK_1451129d0);` and the same bracket for `&UNK_1451129a8` around `FUN_140cc91f0(…, param_1 + 0x340)` |
| path-set builder (`.cfg` / `.prp` / `.ifo` / `.fc` together) | `FUN_140ca8960` `0x140ca8960`, `FUN_140cadec0` `0x140cadec0` | `lea rip @ 0x140ca8c88` and `@ 0x140cadf88` → `0x1451127e0` = UTF-16 `".fc"`; the same two functions also reach `0x145112640` (`".cfg"`), `0x1451127f0` (`".prp"`) and `0x145112800` (`".ifo"`) |

Resolved literals:

| address | bytes |
|---|---|
| `0x1451129a8` | `"FeedbackDefinition"` |
| `0x1451129c0` | `"DummyRoot"` |
| `0x1451129d0` | `"SplineData"` |
| `0x1451127e0` | `".fc"` (UTF-16) |

### Contents

`DummyRoot` → `SplineData` and `FeedbackDefinition` (the two child nodes
`FUN_140cab680` brackets), and inside `DummyRoot` a `Groups` tree of named `Dummies` with
`Position` / `Orientation` / `Extents`. A tag census of the shipped file confirms it:
`SplineData` ×2, `FeedbackDefinition` ×2, `DummyRoot` ×2, `Groups` ×4, and dummies such as
`animal_0` at `Position (-0.182953, -0.351562, 0.154986)`.

So `.fc` is the **building's feedback definition**: where animated sub-objects (animals on a
canal, water props) sit and which splines they follow.

### Island render path

Not traced to a draw call. The engine debug strings next to the literal — `".fc file exists<br>\n"`
at `0x145120308` and `".fc file does not exist<br>\n"` at `0x145120380` — are editor/diagnostic
text, not render code.

**Verdict: NOT NEEDED.** Game-logic placement data. Nothing here produces geometry, a texture or
a shader binding.

---

## 5. `.rdp` — 307 files, 54,715,740 B — **TEXT** — NOT NEEDED

### Magic

`data/cdlc14/graphics/buildings/public/service_07/effects/lightning_loop_v01.rdp` (20,205 B):

```
000000  3c 46 72 61 6d 65 43 6f 75 6e 74 3e 31 34 31 3c  |<FrameCount>141<|
000010  2f 3e 0d 0a 3c 46 72 61 6d 65 54 69 6d 65 3e 33  |/>..<FrameTime>3|
000020  33 2e 33 33 33 33 33 32 3c 2f 3e 0d 0a 3c 4c 6f  |3.333332</>..<Lo|
000030  6f 70 65 64 3e 31 3c 2f 3e 0d 0a 3c 50 61 72 74  |oped>1</>..<Part|
```

### Engine class and address

| what | address | proving line |
|---|---|---|
| reader | `FUN_141edac80` `0x141edac80` | `bStackX_10 = FUN_1400903e0(puVar13,&UNK_14520e578,param_1 + 4,0);` followed by `FUN_140090960(…,&UNK_1450c5910,param_1 + 8)`, `FUN_140090960(…,&UNK_14520e4a0,param_1 + 0x10)`, `FUN_140077d90(…,&UNK_1451127e8,param_1 + 0xc,0)`, … |
| embedded mesh | `FUN_144287460` `0x144287460` | `if ((((param_3 < 3) \|\| (*param_2 != 'R')) \|\| (param_2[1] != 'D')) \|\| (param_2[2] != 'M')) { … XML path … } else { … lVar11 = FUN_1442872f0(uVar10); cVar4 = FUN_144287460(lVar11,param_2,param_3 & 0xffffffff,0); … }` — a leading `RDM` in the buffer sends it to the `.rdm` mesh reader |

Every field name was read out of `.xtext`:

| address | string | address | string |
|---|---|---|---|
| `0x14520e578` | `FrameCount` | `0x14520e4c0` | `DoSort` |
| `0x1450c5910` | `FrameTime` | `0x14520e4c8` | `Invincible` |
| `0x14520e4a0` | `MaxScale` | `0x14520e078` | `MaxSH` |
| `0x1451127e8` | `Looped` | `0x1451c1460` | `Center` |
| `0x14520e4b0` | `SelfOcclusion` | `0x1451129e0` | `Extents` |
| `0x14515fb68` | `Lighting` | | |

### Contents

A **baked particle/render effect**: `FrameCount` 141, `FrameTime` 33.333332 ms, `Looped` 1,
`ParticleCount` 24, `MaxScale` 0.401433, `SelfOcclusion` / `Lighting` / `DoSort` / `Invincible`
flags, a `Materials` block (with `ViewAligned`, `Additive`, `Refractive`, `LineType`, `MovieFPS`,
`MovieTexPath`, pointing at
`data\graphics\effects\particles\maps\animated\effects_particle_electricity_01_anim.psd`), then
per-tick arrays in `CDATA[...]` blocks: `P_Starts`, `P_Ends`, `P_Materials`, `T_Positions`,
`T_Rotations`, and `TotalTickCount` 1206.

Note: **the string `.rdp` does not occur in the executable at all** — a byte scan of all
430,808,600 bytes gives 0 ASCII and 0 UTF-16LE hits. The format is selected by the asset layer
from the path in the archive index, and `FUN_141edac80` recognises it by *content* (`<FrameCount>`
vs an `RDM` header).

### Island render path

It is render data, but for **particle effects attached to a building**, not for the island
surface or its props. Samples live under `…/effects/` (`lightning_loop_v01.rdp`,
`graphics/effects/letter_a.rdp`).

**Verdict: NOT NEEDED.** Baked particle animation for decorative effects. Our static island scene
has no particle system to drive.

---

## 6. `.a7me` — 258 files, 169,564 B — **TEXT** — NOT NEEDED

### Magic

`data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01.a7me` (382 B, the
whole file):

```
000000  3c 41 6e 6e 6f 45 64 69 74 6f 72 4c 65 76 65 6c  |<AnnoEditorLevel|
000010  3e 0d 0a 20 20 3c 46 69 6c 65 56 65 72 73 69 6f  |>..  <FileVersio|
000020  6e 3e 33 3c 2f 46 69 6c 65 56 65 72 73 69 6f 6e  |n>3</FileVersion|
000030  3e 0d 0a 20 20 3c 44 69 6d 65 6e 73 69 6f 6e 73  |>..  <Dimensions|
```

Full body:

```xml
<AnnoEditorLevel>
  <FileVersion>3</FileVersion>
  <Dimensions><X>128</X><Z>128</Z></Dimensions>
  <ChunkSize><X>64</X><Z>64</Z></ChunkSize>
  <Chunks>
    <Column><Chunk>0x0</Chunk><Chunk>0x1</Chunk></Column>
    <Column><Chunk>1x0</Chunk><Chunk>1x1</Chunk></Column>
  </Chunks>
</AnnoEditorLevel>
```

### Engine class and address

**None found, and the absence is exhaustive.** A byte scan of the whole 430,808,600-byte
executable finds:

| term | ASCII | UTF-16LE |
|---|---:|---:|
| `a7me` | 0 | 0 |
| `.a7me` | 0 | 0 |
| `AnnoEditorLevel` | 0 | 0 |

`Anno1800.exe` never mentions this format by extension or by root tag.

### Contents

An **Anno Editor** level manifest: island dimensions, chunk size, and the list of chunk
coordinates that exist. It is what the editor's level loader needs to know which chunks to
stream; the retail game gets the same information from `.a7m` / `.a7minfo` / `file.db`.

### Island render path

Not reachable — the string is not in the binary.

**Verdict: NOT NEEDED.** Editor tooling artefact. `.a7m` is already the island document we read.

---

## 7. `.fxo` — 56,832 files, 9,202,344,272 B — **BINARY** — NOT NEEDED

### Magic

`data/shaders/cache/1322b0ad…_0149259f…_015af8df….fxo` (4,472 B):

```
000000  00 00 00 00 02 00 00 00 00 00 00 00 03 00 00 00  |................|
000010  00 00 00 00 01 00 00 00 0a 00 00 00 01 80 00 00  |................|
000020  41 41 5f 53 41 4d 50 4c 45 53 00 00 00 00 00 00  |AA_SAMPLES......|
000030  01 00 00 00 02 80 00 00 31 00 00 00 00 00 00 00  |1.......1.......|
```

**No magic number** — the same `[length][tag 0x8001…]` container as `.bfg`/`.brp`, and the same
footer (`[0x0fb8][0x10c8][8][0xfffffffd]`, so version 3). The payload starts with the
`#define` names the variant was compiled with: `AA_SAMPLES`, `DIRECTX11`,
`DISABLE_EYE_ADAPTATION`, `DISABLE_GLOBAL_ILLUMINATION`, `DS_VERSION`, `DX_VERSION`, …

### Engine class and address

| what | address | proving line |
|---|---|---|
| `.fxo` cache indexer (enumerates the cache directory) | `FUN_141e9b580` `0x141e9b580` | `FUN_140051850(&puStack_178,&UNK_14520b868); FUN_14007a6d0(param_1 + 0xe0,&puStack_178,0,&lStack_198,&plStack_150);` — `lea rip @ 0x141e9b5c2` → `0x14520b868` = `".fxo"`, then a map insert per match |
| cache-entry readers | `FUN_141e9c410` `0x141e9c410`, `FUN_141e9ca70` `0x141e9ca70`, `FUN_141e9d350` `0x141e9d350`, `FUN_141e9d6e0` `0x141e9d6e0` | all reach `0x14520b868` (`lea @ 0x141e9c81b`, `@ 0x141e9d021`, `@ 0x141e9d3c6`, `@ 0x141e9d756`) |
| filename shape | `0x14520b868` neighbourhood | the literal is preceded by `L"%hs_%hs_%hs"` — three hashes, matching the shipped `<hash>_<hash>_<hash>.fxo` names |
| directory glob | `0x14520bb12` | UTF-16 `"*.fxo"` |

### Contents

A **FileDB v3 document** with an `EffectFile` root: `GlobalDefines` / `LocalDefines` (the exact
`#define` set), `Shaders` (name, stage, `SourceHash`, `ByteCodeSize`, `ByteCode`), render and
sampler state blocks, constant buffers, `Techniques`/`Passes`, and the DX12 `RootSignature`.
`ByteCode` is ordinary DXBC.

### Island render path

Render-side — it is the compiled shader — but **it is already read**. `docs/anno1800/tools/SHADER-DECODE.md`
records that `tools\ShaderAudit` decodes these containers (62 shaders / 732,848 B of bytecode from
one 882 KB effect, all 62 disassembled with `fxc`). This document adds only the *engine* side:
the cache is indexed by `FUN_141e9b580` and entries are read by the `FUN_141e9c410` cluster.

**Verdict: NOT NEEDED.** We compile the shipped `.fx` / `.fxh` sources with DXC, which is stronger
evidence than consuming compiled blobs, and `ShaderAudit` already covers the case where the blob
is what we want.

---

## 8. `.wem` — 70,997 files, 4,448,675,542 B — **BINARY** — NOT NEEDED

### Magic

`data/sound/generatedsoundbanks/windows/1000087087.wem` (47,098 B):

```
000000  52 49 46 46 f2 b7 00 00 57 41 56 45 66 6d 74 20  |RIFF....WAVEfmt |
000010  42 00 00 00 ff ff 02 00 44 ac 00 00 dd 2d 00 00  |B.......D....-..|
000020  00 00 00 00 30 00 00 00 02 31 00 00 0f b1 02 00  |....0....1......|
000030  cb 00 00 00 74 b7 00 00 00 00 b1 02 28 00 00 00  |....t.......(..|
```

`RIFF` / `WAVE` / `fmt `, with `wFormatTag = 0xffff` — **Wwise Vorbis**, not PCM. That `0xffff`
is what makes a `.wem` a `.wem` rather than a `.wav`.

### Engine class and address

| what | address | proving line |
|---|---|---|
| Wwise stream-name builder | `CAkIOHookBlockingImpl::Open` `0x14401b400` | `pwVar27 = L"%u.bnk"; if (param_4[1] != 0) { pwVar27 = L"%u.wem"; } FUN_14004bbc0(asStack_248 + uVar23,0xf,pwVar27,param_2);` (`corpus\named.c:1149261`) — the bank id is formatted into either extension |
| sound-engine init | `0x1454993d0` region | the `L"%u.wem"` literal at `0x1454993a4` sits directly after `L"%u.bnk"` and `"Current Async loading banks: %zu"`, and before `"rdse::CSoundEngine::Init"` |
| bank loading | `AK::SoundEngine::LoadBank` `0x1449e9c00` and `0x1449e9d00` | named by the SDK's own symbol (`corpus\named.c:1291779`, `:1291857`) |

These are Audiokinetic Wwise SDK symbols (`AK::`, `CAk…`), i.e. the sound middleware, wrapped by
the engine's `rdse::CSoundEngine`.

### Contents

Wwise-encoded audio media: a RIFF/WAVE header whose format tag is `0xffff` (Wwise Vorbis),
followed by the encoded frames. One media id per file, named by decimal id.

### Island render path

None. Audio only. `docs/anno1800/readers/SOUND-INVENTORY.md` already parses the `fmt ` chunk of **70,995 of
70,997** `.wem` files.

**Verdict: NOT NEEDED.** Nothing to render.

---

## 9. `.bnk` — 59 files, 568,273,175 B — **BINARY** — NOT NEEDED

### Magic

`data/sound/generatedsoundbanks/windows/1009614236.bnk` (269,523 B):

```
000000  42 4b 48 44 14 00 00 00 87 00 00 00 9c 7d 2d 3c  |BKHD.........}-<|
000010  3e 5d 70 17 10 00 00 00 b2 0d 00 00 44 49 44 58  |>]p.........DIDX|
000020  84 00 00 00 b2 c0 01 0b 00 00 00 00 ad 1b 00 00  |................|
000030  46 e8 95 10 b0 1b 00 00 51 17 00 00 91 fe ef 12  |F.......Q.......|
```

`BKHD` (bank header, length `0x14`, version `0x87`) then `DIDX` (media index, length `0x84`).
Real magic, unlike everything else in this document.

### Engine class and address

Same Wwise path as `.wem`:

| what | address | proving line |
|---|---|---|
| `L"%u.bnk"` | `CAkIOHookBlockingImpl::Open` `0x14401b400` | `pwVar27 = L"%u.bnk";` (`corpus\named.c:1149261`), literal at `0x14549936c` |
| ASCII `.bnk` in code | `0x144a0cd4c` region | `41 c7 04 1f 2e 62 6e 6b` = `mov dword ptr [r15+rbx], 0x6b6e622e` — the four bytes are the literal `".bnk"`, written as an immediate |
| bank load / prepare | `AK::SoundEngine::LoadBank` `0x1449e9c00`, `0x1449e9d00`; `AK::SoundEngine::PrepareBank` `0x1449ebbc0`, `0x1449ebcb0` | named by the SDK symbols (`corpus\named.c:1291779`, `:1291857`, `:1292957`, `:1293033`) |
| diagnostic string | `0x144f79914` | `".bnk"` followed by `"Bus ID %i not found in Init bank."` |

### Contents

A Wwise sound bank: `BKHD` (version, bank id, language id), `DIDX` (media id → offset/length
table), `DATA` (the encoded `.wem` payloads) and `HIRC` (the object graph — events, containers,
switches). `docs/anno1800/readers/SOUND-INVENTORY.md` parses all **59 of 59** banks and reports per-bank chunk
tables and media counts (e.g. `13263509.bnk`: 657 Vorbis media, 25.3 MB).

### Island render path

None. Audio only.

**Verdict: NOT NEEDED.** Nothing to render.

---

## 10. Summary

| ext | count | bytes | encoding | engine reader | contents | verdict |
|---|---:|---:|---|---|---|---|
| `.ifo` | 10,206 | 48,972,924 | **text** `<Info>` | `FUN_141dff700` `0x141dff700` (body), `FUN_141dff5a0` `0x141dff5a0` (path) | part boxes, hit boxes, dummies, sequences | **NOT NEEDED** |
| `.bfg` | 7,885 | 317,830,958 | binary, tag `0x8001…`, footer `…fd` | `FUN_141e5edf0` `0x141e5edf0` (loader), `FUN_141e59210` `0x141e59210` (`.cfg`→`.bfg`) | binary twin of `.cfg` model document | **NOT NEEDED** |
| `.brp` | 3,424 | 17,465,765 | binary, tag `0x8001…`, footer `…fe` | `FUN_141e91ed0` `0x141e91ed0` (loader), `FUN_141e919c0` `0x141e919c0` (`.prp`→`.brp`) | binary twin of `.prp` + probe grid + `LowPolyData` | **NOT NEEDED** |
| `.fc` | 2,017 | 64,914,725 | **text** `<DummyRoot>` | `FUN_140cab680` `0x140cab680` | feedback definition: groups, dummies, spline data | **NOT NEEDED** |
| `.rdp` | 307 | 54,715,740 | **text** `<FrameCount>` | `FUN_141edac80` `0x141edac80` | baked particle effect, per-tick arrays, optional `RDM` mesh | **NOT NEEDED** |
| `.a7me` | 258 | 169,564 | **text** `<AnnoEditorLevel>` | **none in exe** (0 hits) | editor chunk manifest | **NOT NEEDED** |
| `.fxo` | 56,832 | 9,202,344,272 | binary, tag `0x8001…`, footer `…fd` | `FUN_141e9b580` `0x141e9b580` (cache index) + `FUN_141e9c410` cluster | FileDB v3 `EffectFile`: defines, DXBC bytecode, PSO layout | **NOT NEEDED** — already read by `ShaderAudit` |
| `.wem` | 70,997 | 4,448,675,542 | RIFF/WAVE, tag `0xffff` | Wwise `CAkIOHookBlockingImpl::Open` `0x14401b400` | Wwise Vorbis audio | **NOT NEEDED** |
| `.bnk` | 59 | 568,273,175 | `BKHD` | Wwise `AK::SoundEngine::LoadBank` `0x1449e9c00` | Wwise sound bank | **NOT NEEDED** |

**151,985 files, 14,723,362,665 B (13.7 GiB), zero readers added, zero needed for the island
render path.**

### Why none of them is needed

| group | formats | reason |
|---|---|---|
| binary twin of a text file we already read | `.bfg`, `.brp` | the extension is produced by a literal replacement of `.cfg` / `.prp` inside the engine (`lea rip @ 0x141e5eda8` → `".cfg"`, `lea rip @ 0x141e919f8` → `".prp"`). Reading them adds no geometry the text file does not already name. |
| placement / logic data | `.ifo`, `.fc`, `.a7me` | boxes, dummies, spline anchors, chunk manifests. No vertices, no textures, no shader bindings. |
| effect / audio / tooling | `.rdp`, `.wem`, `.bnk` | baked particles and Wwise audio; `.a7me` is not even referenced by the retail executable. |
| already covered elsewhere | `.fxo` | `tools\ShaderAudit` decodes it (`docs/anno1800/tools/SHADER-DECODE.md`); we prefer compiling the shipped `.fx` sources. |

### What is *not* claimed

- No field list is claimed for `.bfg`. Its container shape and its derivation from `.cfg` are
  proven; its node tree was not decoded.
- The engine-side **call site** of `.ifo` (`FUN_141dff700`), `.fc` (`FUN_140cab680`),
  `.rdp` (`FUN_141edac80`) and `.fxo` (`FUN_141e9b580`) was **not located**: each has exactly one
  reference record, a `.pdata` entry, and no code `xref`. So "which higher-level system invokes
  it" is UNKNOWN for those four. The call chains *were* located for `.bfg`
  (`FUN_141e5d7f0` → `FUN_141e570d0` → `FUN_141e59210`) and `.brp` (`FUN_141da6d90` →
  `FUN_141ddf610` → `FUN_141e91ed0`).
- The footer fields of the binary container are reported as **observed bytes**, not as a
  documented structure: `[offset A][offset B][8][terminator]`, terminator `0xfffffffe` for `.brp`
  and `0xfffffffd` for `.bfg` / `.fxo`. The interpretation "A/B are trailing-table offsets" is
  *inferred* from their values landing at the start of the name blob in `.brp` (`0x78` = 120,
  where `Prop`/`Data`/`ProbeGrid` begin) and has not been traced through
  `FUN_14008c420`.
- Three of these formats **are** read today, by tools outside this document: `.fxo` by
  `tools\ShaderAudit`, `.bnk` / `.wem` by `tools\SoundAudit` (59/59 and 70,995/70,997), and
  `.brp` by the `--doc-tree` switch in `src\IslandEditor.Sequence` (`docs/anno1800/island/PROP-MODELS.md` §5).
  The "we read none of them" premise in the brief is only true of the *renderer*.

### Absence scans, stated

| claim | scan |
|---|---|
| `.rdp` is never spelled in the executable | ASCII and UTF-16LE search over all 430,808,600 bytes of `Anno1800.exe`: 0 hits each |
| `.a7me` is never read by the retail executable | ASCII and UTF-16LE search for `a7me`, `.a7me` and `AnnoEditorLevel`: 0 hits each |
| the extension literals are reached by `lea` | all `REX 8D /r=101` instructions in `.text` / `.xtext` / `.text1` decoded and their targets compared (see the per-format tables); the scan is self-checked by asserting the known prologue at `FUN_141e919c0` |

### Reusing this

If any of these ever becomes needed, the cheapest route is the one the engine itself uses: the
text ones (`.ifo`, `.fc`, `.rdp`) go through the same `<Tag>` grammar our `.prp` / `.cfg`
tokeniser already handles; the binary ones (`.bfg`, `.brp`, `.fxo`) go through `FUN_14008c420`
`0x14008c420`, whose grammar is the one thing about them this walk did pin down — a 4-byte node
id, `-1` to close a level, a count, then either children or attribute values.
