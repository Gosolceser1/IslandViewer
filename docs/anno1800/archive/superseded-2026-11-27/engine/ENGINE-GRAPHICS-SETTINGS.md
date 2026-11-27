# Graphics settings: the menu → engine → renderer chain

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

How the shipped Graphics-settings menu reaches the renderer, and which fields the viewer now
applies. Every step below is an address or a shipped file; nothing here is inferred from
"how a game would do it".

## 1. The menu rows are text tokens, not engine strings

The shipped `SettingsMenu` asset (GUID 500513, `Name`/`ID` = `GraphicSettings`) names each row with
an `IndexTextsource` of the form `[Options <Name>]`. Those tokens live in the localized text
documents, not in the executable — a full-image scan for `[Options ViewDistance]` etc. returns
**0 hits** in `Anno1800.exe`, which is expected and not a gap.

The bare `<Name>` is the engine-side key, and each one exists exactly where the registry expects it.

## 2. The settings registry in the executable

`0x1417dc170` is the script-binding registration for the settings object. It walks a list of
`<Name>`, `Get<Name>`, `Set<Name>` triples and registers each as `property<int>` / `property<bool>`
/ `property<float>` with a function pointer.

Dumped region `0x14515fe00…0x14516000` (file offsets 85,323,900–85,327,000) contains the whole
registry. Graphics rows from the menu map to:

| Menu row (`[Options X]`) | Entries in the menu | Registry names in the exe |
|---|---|---|
| `ViewDistance` | Low/Medium/High/VeryHigh/UltraHigh | `ViewDistance`, `GetViewDistance`, `SetViewDistance` |
| `Object` | 5 | `SetObject`, plus `ObjectViewDistance` |
| `Terrain` | 3 (Low/Medium/High) | `SetTerrain`, plus `TerrainCacheSizeFactor` |
| `Lighting` | 4 | `Lighting`, `GetLighting`, `SetLighting` |
| `Shadow` | 5 | `Shadow`, `GetShadow`, `SetShadow` |
| `Water` | 3 | `Water`, `GetWater`, `SetWater` |
| `Texture` | 3 | `Texture`, `GetTexture`, `SetTexture` |
| `Shader` | 3 | `Shader`, `GetShader`, `SetShader` |
| `Posteffects` | 2 (Low/High) | `Posteffects`, `GetPosteffects`, `SetPosteffects` |
| `AntiAlias` | 4 (Off/2x/4x/8x) | `AntiAlias`, `GetAntiAlias`, `SetAntiAlias` |
| `Feedback` | 5 | `Feedback`, `SetFeedback` |
| `GraphicsQuality` | 5 + Custom | `GraphicsQuality`, `Get/SetGraphicsQuality` |
| `Upscaling` | 5 (Off + FSR 1.0) | `Upscaling`, `Get/SetUpscaling`, `FSRUpscaling` |
| `WindowMode` | 3 | `WindowMode`, `Get/SetWindowMode` |
| `VSync` | — | `VSync`, `Get/SetVSync` |
| `Gamma` | — | `Gamma`, `Get/SetGamma` |
| `FixSunPosition` | — | `FixSunPosition`, `Get/SetFixSunPosition` |

`GetGraphicsQuality` and the other getters are `property<int>`: the value stored per row is a
**tier index**, not a distance. `FUN_1417e3270` is the thin shim for `ViewDistance`'s getter and
forwards to `FUN_1417f7f50(int)`; the setter side forwards to `FUN_1417f6e10(int)`. The index then
selects the `<QualityLevelN>` block.

## 3. Tier index → the nine fields

`FUN_141c72190` is the only reader of the `<QualityLevelN>` element names in the whole 411 MB
image (each name occurs exactly once, all in this function). It writes a `float*` record:

```c
FUN_140090960(param_2, "ViewDistance",               param_1 + 0);    // +0x90
FUN_140090960(param_2, "ObjectViewDistance",         param_1 + 2);    // +0x98
FUN_140090960(param_2, "ClusterStartDistance",       param_1 + 4);    // +0xa0
FUN_140090960(param_2, "ClusterViewDistance",        param_1 + 6);    // +0xa8
FUN_140090960(param_2, "TerrainCacheSizeFactor",     param_1 + 8);    // +0xb0
FUN_140090960(param_2, "DClusterCacheSizeFactor",    param_1 + 9);    // +0xb4
FUN_140090960(param_2, "MinimumObjectSizeInPixels",  param_1 + 10);   // +0xb8
FUN_140090960(param_2, "PropFadeDistanceMultiplier", param_1 + 0xb);  // +0xbc
FUN_14008c250(param_2, "LODDistances", 0) → param_1 + 0xc;            // +0xc0..+0xd0
```

`param_1` is the record at `CEngineSettings + 0x90` (`0x141c34cd0` calls
`FUN_141c720f0(param_1 + 0x12)`; `+0x12` in 8-byte units is `+0x90` bytes). Slot 10 =
`+0xb8` is the independently known minimum-object-size field, which is what pins the base.

These nine are the **complete** set: no other element name is read in a quality block.

## 4. The squared caches are recomputed on every load (correction)

An earlier version of this section claimed a "stale-square quirk": that `+0x91` selected a
binary-vs-XML path and that the XML path left `+0x94/+0x9c/+0xa4/+0xac/+0xd4…` at constructor
defaults. **That was wrong and is retracted.**

`+0x91` is a **read-vs-write** flag, not binary-vs-XML. Proven in `FUN_140090960`:

- `+0x91 == 0` → the element *name* is written through the stream (`FUN_14008b120`) and the float is
  formatted as text (`FUN_14008bb90` → `FUN_140050d00`), i.e. **serialisation**.
- `+0x91 != 0` → the matched node's text is parsed with `strtod` (`FUN_1443f3c8c`) into `*param_3`,
  i.e. **deserialisation**.

Loading is a read, so the squaring block in `FUN_141c72190` (`0x141c723e2`–`0x141c72469`) runs on
every load, for all five tiers (inside the loop at `0x141c35339`, call at `0x141c35416`).

Consequences:

1. The renderer's squared slots are **always consistent with the linear slots**; there is no stale
   cache to work around.
2. The viewer's decision to square the parsed linear values itself is **correct** and matches the
   engine.
3. The rd3d/island path never touches `DAT_1462bc5e8` at all — it reads its own block at
   `CTerrainIsland+0xa4`. All 144 references to the singleton were enumerated and none writes the
   squared slots outside `FUN_141c72190`.
4. The constructor `FUN_141c720f0` already writes consistent pairs (800/640000, 200/40000,
   20/400 …), so even an unread record has correct squares.


## 5. The two culls the viewer now applies

Implemented in `Dx12Viewer.DrawProps`, both driven by the parsed document.

### 5.1 ObjectViewDistance, with the type-dependent scale

`renderer.c` 270408–270434 (`0x141da6d90`):

```
d2 = (inst.pos - cam.pos)^2

type 7 "Decal Detail"        -> D2 = d2 * 240                      (270426, DAT_14550de54)
type 2 "Grass", 3 "Pebble"   -> D2 = d2 * PropFadeDistanceMultiplier (270432, +0xbc)
every other type             -> D2 = d2                            (270431)

cull when D2 > ObjectViewDistance^2                                 (270434 -> 0x141e50380)
```

The nine-entry type table is `PTR_DAT_1451f17f0`:
`[0] SimplePBR [1] Plant [2] Grass [3] Pebble [4] Arctic [5] Decal [6] Terrain
[7] Decal Detail [8] Impostor`. Trees are `Plant` (1), so they are **not** scaled by
`PropFadeDistanceMultiplier`.

### 5.2 MinimumObjectSizeInPixels

`renderer.c` 85370–85378 (and the same test at 102289):

```c
fVar19 = max(box.x, box.y, box.z);              // full extents, not half
fVar20 = sqrt(dist2);
if (((fVar19 * fVar21) / (fVar20 * DAT_14550d68c)) * DAT_14550ded8
        < *(float *)(DAT_1462bc5e8 + 0xb8))     // MinimumObjectSizeInPixels
    return 0;                                   // cull
```

Constants, decoded from the image:

| Address | Bytes | Value | Meaning |
|---|---|---|---|
| `DAT_14550d68c` | `6c 89 c9 3e` | **0.39363** | `tan(fov/2)` |
| `DAT_14550ded8` | `00 00 07 44` | **540.0** | half of 1080, the reference back-buffer half-height |

So it is the ordinary pinhole test `extent · scale / (distance · tan(fov/2)) · halfHeight`,
dropped below `MinimumObjectSizeInPixels`. A second, stricter form at 116179 culls to LOD 5 when
`size <= minpx`.

The two constants describe the engine's own camera and back buffer, so the viewer substitutes its
own `tan(FieldOfView/2)` and `height/2` — the test is screen-space, and using a 1080p half-height
on a 720p target would be wrong. The substitution is stated in code.

## 6. Observed result

Package `moderate_3rdparty06_01`, tier `UltraHigh` (`ObjectViewDistance 600`,
`PropFadeDistanceMultiplier 20`, `MinimumObjectSizeInPixels 6`):

```
cull     drew 2,619 of 3,492 instance(s); culled 873
         (frustum 564, ObjectViewDistance 0, MinimumObjectSizeInPixels 309)
```

`ObjectViewDistance` culls 0 because `600` exceeds the island's extent at the maximum zoom; that is
the shipped value doing nothing, not a missing feature. The screen-size cull removes 309 sub-6-pixel
instances.

## 7. Which shipped copy supplies the numbers

The nine fields appear in two places in `maindata`:

| Archive | Offset | Contents |
|---|---|---|
| `data0.rda` (`packages/*` copy) | 234,927–235,779 | `QualityLevel0` = `ViewDistance 300`, `ObjectViewDistance 300`, … |
| `data11.rda` | 18,188–19,120 | the cluster fields (`ClusterStartDistance 180`, `ClusterViewDistance 400`, `DClusterCacheSizeFactor 1.0`) |

The base `enginesettings/default.xml` carries six of the nine; the `packages/*` copies carry all
nine. The viewer logs `?` for a field the document it loaded does not contain rather than printing
a default as if it were shipped.

The base copy — the one the viewer loads — has `QualityLevel0` = `ViewDistance 450`,
`ObjectViewDistance 375`, `ClusterViewDistance 400` (read from
`data/config/engine/enginesettings/default.xml`, 3,863 B, 2026-11-08). The 300 above is the
`packages/*` copy in `data0.rda`. They are two shipped copies; the viewer's 375 is correct for the
base and is not a contradiction.

## 8. Texture quality → which `_N.dds` is loaded (traced 2026-11-07)

The `Texture` menu row is tier 0..2 (Low/Medium/High). It does **not** resample anything: it selects
which file of the material's `_0 … _4` mip ladder is opened.

**Tier → start level.** `CGraphicsSettings_ApplyAndClamp` at `0x141c359bc`:

```
141c359bc  MOV EDX,dword ptr [RBX + 0x5c]        ; the Texture tier (0..2)
141c359bf  MOV EAX,dword ptr [RBX + 0x180]       ; old value, for the change test
141c359c5  TEST EDX,EDX / JZ 141c359eb           ; tier 0 -> [RBX+0x180] = 2
141c359c9  SUB EDX,0x1 / JZ 141c359df            ; tier 1 -> [RBX+0x180] = 1
141c359ce  CMP EDX,0x1 / JNZ 141c359f5           ; tier 2 -> [RBX+0x180] = 0
141c359f5  CMP dword ptr [RBX+0x180],EAX
141c359fd  OR  dword ptr [RBX+0x1b0],0x40        ; setting changed
```

So `start = 2 − tier`: **High → `_0`, Medium → `_1`, Low → `_2`**.

**Level → file, with fallback.** `FUN_141ec1830` (`0x141ec1810`):

```c
uVar9 = *(uint *)(DAT_1462bc5e8 + 0x180);          // CEngineSettings, the start level above
while (-1 < (int)uVar9) {
    cVar8 = uVar9 < 5 ? *(char *)(param_2 + 0x38 + uVar9) : 0;   // the asset's per-level "exists" byte
    if (cVar8 != 0) {
        FUN_141ec11f0(out, path, uVar9);           // builds "<stem>_<level>.dds"
        break;
    }
    uVar9 = uVar9 - 1;                             // one level finer
}
```

`FUN_141ec11f0` is the name builder: it strips the extension and formats `%ls_%u.dds`
(`0x14520d238`). `FUN_141ec1750` runs the same loop from `param_1+0x48`. **Correction (2026-11-08):**
that is a field of the texture manager (`DAT_1462bc750`), not per-asset as this document used to say:
`FUN_141ebc2b0` writes `*(manager+0x48) = *(settings+0x180)`, so both routes start at the same level.
`FUN_141ec1830` is taken only when `manager+0x50 != 0`, the texture has flag 1 and not flag 2 (`+0xbc`,
or `+0x9c` in `FUN_141ec0ee0`) and `settings+0x180 <= 1`; both loops also require
`*(DAT_1462d7748+0xd0) & 1`, and the meaning of that bit, of `+0x50` and of the two texture flags is
UNKNOWN.

Consequences, which the shipped files confirm:

| tier | `settings+0x180` | file opened | `m_beach_01_diff` | `d_grass_08_diff` |
|---|---:|---|---:|---:|
| High (2) | 0 | `_0` | 1024² | 2048² |
| Medium (1) | 1 | `_1` (else `_0`) | 512² | 1024² |
| Low (0) | 2 | `_2` (else `_1`, `_0`) | 256² | 512² |

The fallback only ever walks **down** to `_0`; `_3` and `_4` are never chosen by this setting. They
are the smaller mips the exporter splits out, reachable only through the per-asset start level.

The viewer models this in `TextureQuality` (`--texture`, Rendering > Texture Quality, the settings
panel) for terrain materials, the cliff normal and props. The active tier is user state, not in
`maindata`, so with no selection the viewer stays at High (`_0`) and prints that as its default.
The per-level "exists" byte is replaced by "the file is in the game index" (inferred equivalent).

## 8b. Per-tier tables in the apply step (Anno 1800, traced 2026-11-08)

`0x141c358fb` copies the tier inputs to `settings+0x4c..+0x5c` and calls six helpers (each an `E9` thunk
into `.text1`). Some literals are stored XORed with a key; the values below were read from the binary and
un-XORed. Option names are from `ENGINE-GRAPHICS-OPTION-TABLES.md` §4.2 (slot `i` = `+0x4c + 4*i`, proven by
the ini reader, the text dump `0x141cd13c0` and the applier); each helper's tier branches match that
slot's maximum. **What each written field does in the renderer is not traced**, so column 3 describes only
the value's shape.

| helper (body) | option (slot) | writes | tier 0 → highest |
|---|---|---|---|
| `0x14f8dcd00` | Shadow (`+0x54`) | `+0x108`/`+0x10c` edge | 2048, 2560, 3072, 4096, 5120 |
| | | `+0x120` count | 2, 2, 3, 3, 4 |
| `0x14f8dd560` | Terrain (`+0x58`) | `+0x164` / `+0x168` byte sizes | 78,643,200 / 15,728,640; 167,772,160 / 20,971,520; 209,715,200 / 26,214,400 |
| | | `+0x16c` float | 0, -0.15, -0.3 |
| `0x14f8dc270` | Water (`+0x4c`) | `+0xf8` size | 0, 1536, 2048 |
| | | `+0xfc` count | 32, 64, 128 |
| `0x14f8db900` | Lighting (`+0x50`) | tier 0 off; `+0x154/+0x158/+0x15c` | tier 1: 6, 2, 2; tiers 2-3: 8, 4, 4 |
| `0x14f8da980` | Object (`+0x74`) | `+0x88` percent | 50, 60, 70, 85, 100 |
| | | `+0x8c` float | 3.0, 2.5, 1.8, 1.4, 1.0 |
| `0x14f8db090` | ViewDistance (`+0x78`) | copies the 0x58-byte `QualityLevelN` record from the list at `+0x198` | the XML tiers of §3 |

## 9. Adjust Gamma → `cGammaAdjust` (Anno 1800, traced 2026-11-08, one branch still open)

`PackPerFrameConstants` `0x141e678a0`, project `ghproj_anim` clone:

```
141e6835a  JNZ 0x141e68376                 ; [RSI+0x388] != 0 skips the division
141e68363  MOVSS XMM0,[RAX+0x34]           ; RAX = [0x1462bc5e0], the device object
141e68368  SUBSS XMM0,XMM15                ; - 1.0
141e6836d  ADDSS XMM0,XMM9                 ; + 2.2
141e68372  DIVSS XMM1,XMM0                 ; XMM1 starts at 1.0 (decompiled: auVar42 = 0x3f800000)
141e68376  MOVSS [RDI+0x19c],XMM1
141e68388  MULSS XMM1,XMM9                 ; the [RSI+0x388] == 0 path: * 2.2
141e6838f  MOVAPS XMM1,XMM15               ; the other path: 1.0
```

**Confirmed (instructions):** with `[RSI+0x388] == 0`, `cGammaAdjust = 2.2 / ((device+0x34 − 1) + 2.2)`;
otherwise 1.0. At `device+0x34 = 1` both paths give 1.0, matching the live read
(`docs/anno1800/audit/LIVE-READ-2026-11-06.md`), so that read cannot tell them apart.

**Hypothesis, not recorded as confirmed:** that `device+0x34` is the menu's Gamma value, and which
path the final post pass runs. The menu registry names `GetGamma` (`0x1417e2a30`, a getter calling
`FUN_1417f2030`) and `SetGamma`; the opcode name `RENDERENGINE_SET_GAMMA` is entry `0x12` of the table
at `0x1451f0d10`. The setter→`+0x34` chain was not followed, and the slider's range was not found.
**Needed:** a live read at a non-default in-game gamma. The viewer keeps `cGammaAdjust = 1` until then.
