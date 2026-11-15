# The engine's island `gamedata.data` reader

Game: 1800        Topic: readers
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Status legend used in this file:

| tag | meaning |
|---|---|
| **PROVEN** | the address is given together with the instruction (or the shipped bytes) that proves it |
| **INFERRED** | follows from proven facts but the exact instruction was not cited |
| **UNKNOWN** | not resolved; the list of what was tried is given in §10 |

All addresses are virtual addresses in `Anno1800.exe` (image base `0x140000000`, Steam build
`430,808,600` bytes). Decompiler names (`FUN_…`, `rdgs__…`) are Ghidra's, not the engine's.

## 0. Reader or writer? — the predicate, and which arm each citation is on

`ghidra.ps1 role` was run on every function named in this document. It returns
`UNKNOWN - no read or write API name found` for all of them except `FUN_14072f230`
(`ROLE: READER`, via `rdsdk__CInOutBinary__ReadFromFile` + `FileDb_ParseFooter`). That is a fact
about this project — the FileDb primitives are unnamed `FUN_…` in it — not about the functions.

So each function here was classified by its **predicate arm** instead. Every FileDb codec below has
two arms selected by one predicate, and the arms have opposite effects: one stores into the archive,
the other loads from it. The predicate is the mode byte at `*(FileDb + 0x40)`:

| branch | gate | what that arm calls |
|---|---|---|
| **write** | `CMP byte ptr [reg+0x40],0` / `JZ` (mode == 0) | `FileDb_WriteTag`, `FUN_140098f20`, `FUN_1400987a0`, `FUN_140099560`, `FileDb_WriteEnd` |
| **read** | `mode != 0` | `FUN_1400b1f40` (name→id), `FileDb_SelectChunk` `0x14009c350`, `FUN_14009c2d0` (element), `FUN_140099350` (next tag), `FileDb_ReadString`, `FUN_14009db90` |

Concrete opposite-arms example, `FUN_141efe3b0` (PropGrid): the write arm reaches
`0x141efe678 CALL 0x140098f20` (open a chunk for writing), while the read arm reaches
`0x141efe52a`…`0x141efe5ec` (FNV-1a64 + tag-map probe) and `FileDb_SelectChunk`.

**The direction is fixed by the caller, not by the codec.** `FileDb_ParseFooter` stores `1` into the
mode byte — `0x1400991f2 MOV byte ptr [RBX+0x40],0x1`, repeated at `0x140099314` — while the
constructor `FUN_1400982f0` (called at `0x14072f2b0`) does not touch it. On the `gamedata.data` path
(`FUN_1400982f0` → `rdsdk::CInOutBinary::ReadFromFile` `0x14072f3fc` → `FileDb_ParseFooter`
`0x14072f47a`, with **no** `WriteToFile` anywhere in that chain) every codec below therefore runs its
**read** arm. Every field table in this document was read from the read arm unless it is labelled
"write path".

Nothing here was called a reader on the strength of a format-string xref alone, and "polymorphic" is
not used as a hedge: the predicate is identified, the arm is named at every citation, and the
direction is established from the caller side.

---

## 1. Headline: the PropGrid is *not* in `gamedata.data`

The task statement says `gamedata.data` "carries the prop grid, nuggets and regions". The binary and
the shipped files say otherwise, and both halves are checkable:

| file | tags it contains | tags it does **not** contain |
|---|---|---|
| `gd_moderate_c_01.data` (island `gamedata.data`, 41,724,553 B) | `GameSessionManager`, `TerrainManager`, `WorldManager`, `SessionSettings`, `AreaManager`, `ObjectGroups`, `GameObjectLabelMap`, `HeightMap`, `block`, … | `PropGrid`, `FileNames`, `Instances`, `MapTemplate`, `TemplateElement`, `ElementCount`, `Nuggets`, `Regions`, `NuggetsMasks`, `ObjectLabels`, `TerrainSettings` |
| `rd3d-moderate.data` (island `rd3d.data`, 1,334,376 B) | `PropGrid`, `FileNames`, `Instances`, `AdaptTerrainHeight`, `Position`, `Rotation`, `Scale`, `GridWidth`, `Levels`, `TintMapLevels`, … | `GameSessionManager`, `TerrainManager`, `ObjectGroups` |

Scan: plain byte search for each ASCII name over the whole of both files (the FileDb tag table stores
single-byte NUL-terminated names — `docs/anno1800/readers/READER-FILEDB.md` §1.4 — so the names are literally in the
file). Counts are 1 or 0, never ambiguous.

**Sample size.** The byte scan covers exactly **one** island pair: `gd_moderate_c_01.data`
(41,724,553 B) and `rd3d-moderate.data` (1,334,376 B) — the only two island data files available in
this workspace. The generalisation to "island `gamedata.data` / `rd3d.data`" rests on two
independent corroborations, not on that single pair: (a) the engine's code split in §1/§7, and
(b) the viewer's manager census over **301** islands (`MANAGERS-ALL.csv`, 44 managers, none of which
is `PropGrid`/`FileNames`/`Instances`). A file-level claim for any island not in that sample is
therefore **INFERRED**, not proven.

The engine agrees:

* **PROVEN** `0x141efe40c` — `MOV RAX,qword ptr [0x145210010]` (`"PropGrid"`) inside
  `FUN_141efe3b0`, whose only two callers are `rd3d::CSession::ProcessResource`
  (`0x141dbe188`) and the page loader `FUN_141dbeeb0` (`0x141dbf903`). The former reads the
  prop grid from the same FileDb it first hands to `rd3d::CTerrainIsland::SerializeBinary`
  (`0x141dbe0d1` → `0x141dd6890`, argument `*(rbx+0xf8)`, FileDb at `rbx+0x20`), i.e. the render-side
  island resource, not `gamedata.data`.
* **PROVEN** `0x1411764b6` — the only code reference to the literal `"rd3d.data"`
  (`0x1450763e0`) is in `FUN_1411763e0`, which mounts `L"rd3d.data"` per island
  (`0x1411763e0+0x6b`: `FUN_1400927b0(path, island+3, L"rd3d.data", 0)`).

So: **`gamedata.data` = simulation manager tree**; **`rd3d.data` = terrain island + prop grid**. The
viewer already does the right thing (§9). Everything in §6 below is therefore about `rd3d.data`, and
it is included because that is where the prop grid actually lives.

---

## 2. The `gamedata.data` envelope

### 2.1 Opening the file

**PROVEN** `0x14072f230` (`FUN_14072f230`) — the only xref of the string `"gamedata.data"`
(`0x1450dda78`, referenced at `0x14072f29a`):

```
0x14072f230  FUN_14072f230(param_1 /*unused*/, param_2 /*bundle path*/, param_3 /*out*/)
0x14072f29a  LEA RDX,[0x1450dda78]                      ; "gamedata.data"
0x14072f2a6  CALL 0x140057310                          ; std::string("gamedata.data")
0x14072f2da  CALL 0x14004e7f0                          ; copy param_2 (the bundle path)
0x14072f2ec  LEA RDX,[0x145050580]                     ; "|"  (bytes 7c 00 00 00)
0x14072f2f7  CALL 0x14004e610                          ; append "|", length 1
0x14072f306  CALL 0x14004e7f0                          ; copy to the working string
0x14072f333  INC R8 / CMP word ptr [RDX+R8*2],0       ; strlen of "gamedata.data"
0x14072f343  CALL 0x14004e610                          ; append it
0x14072f3fc  CALL 0x14009c4b0   rdsdk::CInOutBinary::ReadFromFile
0x14072f47a  CALL 0x140099120   FileDb_ParseFooter
0x14072f496  CALL 0x14088f4e0   ; the root envelope, §2.2
```

`DAT_145050580` is the one-character string `"|"` (bytes `7c 00 00 00`, `0x145050580`). So the
engine's path is literally `<bundle>|gamedata.data` — the same separator the viewer uses
(`island.BundlePath + "|gamedata.data"`). **PROVEN**.

### 2.2 The root envelope (`FileVersion`)

**PROVEN** `0x14088f4e0` (`FUN_14088f4e0`) — `Serialize(FileDb*, out)` of the gamedata root object:

1. Read mode (`*(param_2+0x40) != 0`): look up the tag **`"FileVersion"`**
   (built from immediates `0x73726556656c6946` = `"FileVers"` + `0x6e6f69` = `"ion"`), get its id,
   `0x14088f79c CALL 0x14009c2d0` the record, require type `4` (int32), read the version `iVar4`.
   Write mode builds the same name and calls `FileDb_WriteTag`.
2. If `version < 2`: the whole document is wrapped in a **`"GameManager"`** chunk
   (`0x14088f7ca LEA RDX,[0x145093880]` = `"GameManager"`; read `0x14088f7d9 CALL 0x140099350`,
   write `0x14088f7ed CALL 0x140098f20`).
3. The root document's **name** comes from `vtable[0x108]` of the root object
   (`0x14088fc83 CALL qword ptr [RAX+0x108]`), and its **body** from `vtable[0xa8]`
   (`0x14088fcb1 CALL qword ptr [RAX+0xa8]`).
4. `FileDb_WriteEnd` (`0x14088fcdd`, `0x14088fd0c CALL 0x140098ec0`).

The root object is `*(TLS_app + 0x208)` — `FUN_1400ea2a0` (`0x1400ea2a0`) returns
`plVar1[0x41]` where `plVar1 = *(TLS + 0x1580)`. **PROVEN** (three instructions in `FUN_1400ea2a0`).

`vtable[0xa8]` of that object is the **island root serializer**. Its concrete address is **UNKNOWN**
(§10). What is proven about the tree it reads is in §3.

### 2.3 Field types the FileDb layer expects

A tag record's first `int` is its type code (`FUN_14009c2d0` → `*piVar6`). The accessors used by
every reader in this document and their accepted codes:

| code | accessor | layout | used for |
|---|---|---|---|
| `1` | `FUN_140099a40` (`0x140099a40`) | 1 byte | bool (`AdaptTerrainHeight`) |
| `4` | `FUN_1400997c0` (`0x1400997c0`) | 4 bytes | int32 (`Index`, `ElementCount`, `ElementType`) |
| `0xc` | `FUN_14009a690` (`0x14009a690`) | 3 × float | `Position`, `Scale` |
| `0x10` | `FUN_14009a690` / `FUN_140df5ac0` / `FUN_140df5bf0` | 16 bytes (4 × float) | `Rotation` (quaternion), `Color` |
| `0x18` | `FUN_14009a690` | 3 × int64, each `× 0.00024414062` (1/4096) | quantised 3-vector |

**PROVEN** at `0x14009ad6e CMP ECX,0xc` / `0x14009ad73 CMP ECX,0x18` (`FUN_14009a690`, the 3-vector
and quantised-int64 branches), `0x140099820 CMP dword ptr [RAX],0x4` (`FUN_1400997c0`, int32) and
`0x140099aa1 CMP dword ptr [RAX],0x1` (`FUN_140099a40`, byte/bool).

---

## 3. The document tree inside `gamedata.data`

### 3.1 The proven serializer chain (template variant)

**PROVEN** `0x14072dc00` (`FUN_14072dc00`), called from `rdgs::CSessionLoaderJob::Execute`
(`0x1407323f5`):

```
0x14072e23a  MOVUPS XMM0,xmmword ptr [0x145076dc8]  ; "GameSessionManager", first 16 bytes
0x14072e241  MOVUPS xmmword ptr [RAX],XMM0
0x14072e244  MOVZX ECX,word ptr [0x145076dd8]       ; "er"
0x14072e24f  MOV byte ptr [RAX+0x12],0              ; NUL  -> size 0x12 (18)
0x14072e583  CALL 0x1400b1cc0                       ; write path: intern the name -> tag id
             (read path: the same 0x12 bytes are FNV-1a64-hashed and walked through the tag map,
              then 0x14072e4d5 CALL 0x14009c350 = FileDb_SelectChunk)
0x14072e674  CALL 0x141174580                       ; <-- the body
```

then **PROVEN** `0x141174580` (`FUN_141174580`):

```
0x141174580  looks up "FileVersion" (0x73726556656c6946 / 0x6e6f69), 0x14117483e CALL 0x14009c2d0
0x141174854  LEA RDX,[0x1450dda38]      ; "MapTemplate"
0x141174864  CALL 0x140099350           ; read path: open the next child tag
             (write path: FileDb_WriteTag with the same literal)
0x14117487d  CALL 0x1411748d0           ; <-- the body
```

then **PROVEN** `0x1411748d0` (`FUN_1411748d0`, `"MapTemplate"` body):

| order | name (literal address) | accessor (call address) | destination |
|---|---|---|---|
| 1 | `"Size"` (`0x145050510`) | `FUN_1402386c0` @ `0x14117490b` | `obj+0x08` |
| 2 | `"PlayableArea"` (`0x145150d90`) | `FUN_140926dc0` @ `0x14117491e` | `obj+0x60` |
| 3 | `"InitialPlayableArea"` (`0x145150ea8`) | `FUN_140926dc0` @ `0x141174931` | `obj+0x70` |
| 4 | `"RandomlyPlacedThirdParties"` (`0x145150e88`) | write: `FUN_14024fc70` @ `0x141174954` (mode byte == 0); read: `FUN_14024f820` @ `0x14117494d` (`0x141174947 CMP byte ptr [R13+0x40],0`) | `obj+0x80` |
| 5 | `"Filename"` — only when `(kind-7) & ~4 == 0`, i.e. kind ∈ {7,0xb} (`0x141174959`…`0x141174964`) | `FileDb_ReadStringField` | `obj+0x10` |
| 6 | `"ElementCount"` — **int32** | FNV lookup + `0x141174c21 CALL 0x14009c2d0`, then `*piVar6==4` | count |
| 7 | `ElementCount ×` `"TemplateElement"` | `0x141175116 CALL 0x141175ac0` (write side is `0x141175169 CALL 0x1411753f0`) | `obj+0x30..0x38` vector |
| 8 | per manager: `0x141175196 CALL qword ptr [RAX+0x30]` | virtual post-load | — |

and **PROVEN** `0x141175ac0` (`FUN_141175ac0`) — one manager:

```
0x141175d96  CALL 0x14009c350  FileDb_SelectChunk   ; read path, after the FNV lookup
0x141175da5  LEA RDX,[0x145150ec8] "TemplateElement" ; 0x141175daf CALL 0x140098f20 (write tag)
             read : build "ElementType" from immediates (0x6d656c45 "Elem", 0x54746e65 "entT",
                    0x657079 "ype"), FNV lookup, then 0x141176086 CALL 0x14009c2d0
0x141176086  CALL 0x14009c2d0                       ; the ElementType record (type 4 = int32)
             switch (ElementType)
              case 0 -> 0x14117619b CALL 0x1411768f0(alloc(0xf8))   ; default manager
              case 1 -> alloc(0x40), vtable PTR_FUN_145152610       ; inline
              case 2 -> alloc(0x18), vtable PTR_FUN_145152650       ; inline
              case 3 -> 0x1411760f6 CALL 0x141176660(alloc(0x90))
              case 4 -> 0x1411760d8 CALL 0x141179560(alloc(0x90))
0x1411761b2  CALL 0x14118c870                       ; read the manager body
```

So the *template* shape is

```
FileVersion : int32
GameSessionManager {
    FileVersion : int32
    MapTemplate {
        "Size" (attribute)
        PlayableArea, InitialPlayableArea, RandomlyPlacedThirdParties : attributes
        Filename : attribute (kinds 7 / 0xb only)
        ElementCount : int32
        TemplateElement {            (repeated ElementCount times)
            ElementType : int32
            <manager fields …>
        }
    }
}
```

### 3.2 What the shipped island `gamedata.data` actually contains

**PROVEN (shipped bytes)** — `gd_moderate_c_01.data` tag table (the name table at the tail of the
file, last ≈5 KB, `≈0x27C9F00…0x27CB288`):

```
… PlannedSettlements  "/"  SessionSettings  GameSessionManager  HeightMap
  SessionRandomManager  AreaManager  block  VarMapData  SessionCoastManager
  Data  … attributes: m_XSize id mode bits SparseEnabled ByteCount val x Direction …
```

and the attribute table at the very end: `… HeightMap 0x8007 PlayableArea 0x8003
GlobalAmbientName 0x8002 FileVersion 0x8001`.

Consequences (all **PROVEN by the bytes**):

* the island file's root chunk **is** `GameSessionManager` (id `3`);
* its children are **manager names used directly as tags** (`TerrainManager`, `WorldManager`,
  `SessionSettings`, `AreaManagerData`, `GameObjectManager`, `ObjectGroups`, …) — there is **no**
  `MapTemplate` / `TemplateElement` / `ElementCount` layer;
* `PlayableArea`, `GlobalAmbientName`, `FileVersion` are **attributes** (`0x8xxx`), not tags.

Therefore the island root serializer (the unresolved `vtable[0xa8]`, §2.2) walks
`GameSessionManager/<ManagerName>/…`, and §3.1 is the *template* variant of the same family. The
manager census in the viewer (`MANAGERS-ALL.csv`, 44 managers over 301 islands) matches this shape.

### 3.3 The manager type registry

**PROVEN** `0x1402a4d80` (`FUN_1402a4d80`) — `switch (param_2 /*u16 type*/)` allocating the concrete
manager and **storing its own tag name in the object** (`puVar8[1] = "AreaFetchManager";
puVar8[2] = 0x10;` — name pointer + length). That is why the root can write/read managers by name
without a name→type table.

Names embedded in `0x1402a4d80` (address of the literal → name), i.e. manager types that exist in
this build:

```
0x1450dca50 BlueprintManager          0x1450dcbc0 CameraSequenceManager
0x1450df420 MemorizeManager           0x14507af50 InputManager
0x1450c9118 ShortcutManager           0x1450948b0 GamepadActionManager
0x14507ced8 EnvironmentManager        0x1450ca4a8 UnlockManager
0x1450f8500 ParticipantUnlockManager  0x145075fa0 CSlotManager
0x145093738 GameFileWatchManager      0x1450f7248 FullscreenMovieQueueManager
0x1450f84a0 ParticipantMessageManager 0x1450c8808 PreloadManager
0x1450765f8 WeatherManager            0x1450ca6a8 AreaEconomyDependencyManager
0x1450cb000 AreaFetchManager          0x1450cb920 AreaPathManager
0x1450cb6e0 AreaItemManager           0x1450cb298 AreaIncidentManager
0x1450cb728 AreaLogisticManager       0x1450cb740 AreaNeedUnlockManager
0x1450f4b48 AreaWideNeedsManager      0x1450cb758 AreaMoneyManager
0x1450cbe50 AreaProductDeltaManager   0x1450cbf10 AreaRailwayManager
0x1450f4928 AreaResidenceConsumptionManager  0x1450f4648 AreaRandomManager
0x1450f4860 AreaSaturationTrackerManager     0x1450f4ad8 AreaTransporterManager
0x14507b798 BlacklistManager          0x14507b168 ActionsManager
0x14509c240 NewsManager               0x1450c89e0 RewardsManager
0x1450ca5e0 WebBrowserManager         0x1450ddc10 HighlightManager
0x14509c380 AdManager                 0x1450755f0 SessionParticipantManager
0x145076048 StreetOverlayManager
```

(Other cases of the same switch allocate through constructors that set the name internally, so the
list above is a *lower bound*; the 44-name island census is the upper bound.)

---

## 4. `ObjectGroups` — read from `gamedata.data`

`ObjectGroups` is a real tag of the island file (2 occurrences in `gd_moderate_c_01.data`).

**PROVEN** writer `0x140c2ae20` (`FUN_140c2ae20`):

```
0x140c2ae5b  CALL 0x140098f20                   ; write tag "ObjectGroups" (literal 0x14510d928 @ 0x140c2ae54)
             for each map entry:
               FUN_14004ecc0(tmp, key)                     ; the group name (std::string)
               0x140c2ae8e CALL 0x14009db90(param_1, &DAT_14504cb43, tmp) ; one *unnamed* string element
               0x140c2ae9a CALL 0x140c36140(param_1)       ; the group body
```

**PROVEN** reader `0x140c35060` (`FUN_140c35060`, reached from `0x140c2ae20` when
`*(param_1+0x40) != 0`):

```
0x140c350a8  CALL 0x14004f950                       ; build "ObjectGroups" (literal @ 0x140c3509c)
0x140c350b6  CALL 0x1400b1f40                       ; FNV-1a64 -> tag id
             0x140c350d6 CALL 0x14009c350            ; FileDb_SelectChunk
0x140c350f1  SHR RAX,0x1                            ; count = *(uint*)(current_chunk+0x28) >> 1
             for each: 0x140c3512a CALL 0x14009db90(param_1,"", &key)  ; the name
                       <group body> ; insert into std::map<string, group>
```

The `>> 1` is the proof that each map entry is stored as **two** child records (name + value) — the
count is not the number of names.

Type: **`map<string, ObjectGroup>`**, name = the tag of an anonymous element, body = whatever
`FUN_140c36140` writes. What an `ObjectGroup` body contains was not decompiled — **UNKNOWN** (§10).

---

## 5. `Nuggets`, `Regions`, `NuggetsMasks`, `ObjectLabels`, `TerrainSettings`

These five names are in the task list but are **not** documents of the island `gamedata.data`:

| name | in `Anno1800.exe` | in `gd_moderate_c_01.data` | in `rd3d-moderate.data` | verdict |
|---|---|---|---|---|
| `Nuggets` | only as a substring (`NuggetsVertex` `0x1451e4be0`, `CNuggetsAPIImpl` `0x1451f6060`, `"Passed Nuggets API…"` `0x145498cb0`) and as a **log category** `"NUGGETS"` `0x145094500` | 0 | 0 | not a gamedata document |
| `Regions` | yes, `0x1452d45e0` | 0 | 0 | a FileDb field of *another* document (§5.1) |
| `NuggetsMasks` | 0 hits | 0 | 0 | **not found** |
| `ObjectLabels` | 0 hits | 0 | 0 | **not found** (the engine has `GameObjectLabelMap`, §3.2) |
| `TerrainSettings` | 0 hits | 0 | 0 | **not found** |

Scan: a byte search over all initialised blocks (`SCANNED=403,488,768`) plus a direct byte
scan of the 430,808,600-byte image and of both shipped samples. `NuggetsMasks`, `ObjectLabels` and
`TerrainSettings` do not occur anywhere in the binary, so no engine code can be looking them up.

`NUGGETS` as a log category is **PROVEN** at `0x14033f155 CALL 0x140440d90`: the same
`FUN_140440d90(...)` call that registers `"SYSTEM"`, `"FILESYSTEM"`, `"ASSERTS"`, `"RENDERER"`,
`"PATHPLANNER"`, `"TEXTENGINE"`, `"NUGGETS"`, `"SOUNDENGINE"`, … The nugget library itself is
`nu::CNuggetsAPIImpl` (`0x141f6060`, `NuggetsAPIImpl.cpp`) — a render-engine array container, not a
document.

### 5.1 `Regions`

**PROVEN** `0x142182ea0` (`FUN_142182ea0`) reads a **FileDb** (`param_2`) field named `"Regions"`:

```
0x142182ee7  FUN_14008cbc0(param_2, "Regions")     ; literal 0x1452d45e0
0x142182f02  FUN_140077b40(param_2, "Regions", &out)
             -> iterate the returned collection
```

Three more functions reference the same literal (`FUN_142307040`, `FUN_14434c660`,
`FUN_1584cf140`). None of them is a `gamedata.data` reader (no `FileDb_SelectChunk`, and the tag is
absent from the file), so `Regions` belongs to some other FileDb document — **UNKNOWN which**.

---

## 6. The PropGrid (`rd3d.data`) — complete layout

### 6.1 Entry and tag lookups

**PROVEN** `0x141efe3b0` (`FUN_141efe3b0`, body `0x141efe3b0..0x141efed12`):

```
0x141efe40c  MOV RAX,[0x145210010]            ; "PropGrid" (8 bytes, exactly 8 chars)
0x141efe52a  MOV RCX,-0x340d631b7bdddcdb      ; FNV-1a64 offset basis 0xcbf29ce484222325
0x141efe550  MOVZX EAX,[RDX+R8]; XOR RCX,RAX; IMUL RCX,0x100000001b3   ; FNV-1a64
0x141efe564  AND RDX,[R14+0x38]               ; bucket = hash & mask
0x141efe575  … map probe, then *(ushort*)(node+0x30) = tag id
             if (id == 0xffffffff) return 1
0x141efe65b  CALL 0x14009c350                 ; read arm: FileDb_SelectChunk(param_2, id)
0x141efe678  CALL 0x140098f20                 ; write arm: FileDb_WriteTag(param_2,"PropGrid")
```

Then the body (`*(param_2+0x40) != 0`, read mode):

```
0x141efe6e9  LEA RDX,[0x1452103d8] "FileNames" ; FUN_14009ccc0(param_2,"FileNames")  -> tag exists?
0x141efe703  LEA RDX,[0x1452103d8] "FileNames" ; FUN_14118d5b0(param_2,"FileNames", grid+0x18)
0x141efe70f  LEA R8,[RBX+0x48]                 ; the Instances vector
0x141efe716  CALL 0x141f1f460                  ; read "Instances"
0x141efe71b  MOV RAX,[RBX+0x50] ; SUB RAX,[RBX+0x48] ; SAR RAX,6
0x141efe727  ADD dword ptr [R14+0x238],EAX     ; session prop counter += instances
   … else (no "FileNames", legacy) …
0x141efe73b  CALL 0x141f2c2a0                  ; read "Props"   (0x58-stride records)
0x141efe742  CALL 0x141f2c420                  ; write "Props"
0x141efe74e  MOV RAX,0x2e8ba2e8ba2e8ba3 ; IMUL ; SAR 4 ; …  ; count = (end-begin)/0x58
0x141efe769  ADD dword ptr [R14+0x238],EDX
0x141efe770  LEA RCX,[R14+0x220]               ; append the PropGrid object to session+0x220..+0x230
```

### 6.2 The `PropGrid` object (0x60 bytes)

| offset | contents | proof |
|---|---|---|
| `+0x00/+0x08/+0x10` | `vector<Prop>` legacy records, stride **0x58** | `0x141efe74e` reciprocal multiply; `FUN_141f2c2a0`/`FUN_141f2c420` |
| `+0x18/+0x20/+0x28` | `vector<std::string>` **`FileNames`**, stride **0x20** | `0x141efe703` `FUN_14118d5b0(param_2,"FileNames",grid+0x18)` |
| `+0x30/+0x38/+0x40` | third vector — not written or read by this function | — **UNKNOWN** |
| `+0x48/+0x50/+0x58` | `vector<Instance>` **`Instances`**, stride **0x40** | `0x141efe70f` `LEA R8,[RBX+0x48]`, `0x141efe71b` `>>6` |

Allocation is `FUN_1443d5968(0x60)` at `0x141efe689` (`MOV ECX,0x60`) / `0x141efe68e` (`CALL
0x1443d5968`), with the new pointer landing in `RBX` at `0x141efe693`, so the object is exactly 0x60
bytes and the three vectors are the only members.

### 6.3 `FileNames`

**PROVEN** `0x14118d5b0` (`FUN_14118d5b0`) is a generic string-array codec:

* read: `0x14118d621 MOV EBP,dword ptr [RCX+0x28]` (the child count), `FUN_1400c8440(vec,count)`,
  then `count × FileDb_ReadString(param_1)`;
* write: `FileDb_WriteTag()`, `count × FileDb_ReadString()`, then an 8-byte `0`.

Element type: **UTF-16 string**, stride `0x20` (`std::string`, MSVC SSO). The shipped
`rd3d-moderate.data` confirms the encoding (`Rd3d.xml` declares `PropGrid/FileNames/None` as
`Utf16`).

### 6.4 `Instances`

**PROVEN** `0x141f1f460` (`FUN_141f1f460`) reads the array:

```
0x141f1f4a3  CALL 0x1400b1f40 ; FNV-1a64 -> tag id ; FileDb_SelectChunk
0x141f1f4db  MOV EBX,dword ptr [RCX + 0x28]   ; count = the selected chunk's child count
             resize vector to count (stride 0x40)
0x141f1f533  for (i=0;i<count;i++) FUN_141f346e0(param_1)   ; read one element
```

**PROVEN** `0x141f346e0` (`FUN_141f346e0`) wraps each element:

```
0x141f346ee  LEA RDX,[0x14504cb43]        ; the element tag name — a NUL byte, i.e. "" (anonymous)
0x141f34737  write: FUN_140098f20(param_1,"") / 0x141f3470c read: FUN_140099350() then body
```

So `Instances` is an **array of unnamed elements**, and each element is a struct, not a set of
parallel arrays.

**PROVEN** `0x141f366e0` (`FUN_141f366e0`) — the element layout, instruction by instruction:

```
0x141f366f0  LEA RDX,[0x14510382c] "Index"   R8 = record+0x00   R9D = 0xffffffff  -> FUN_1400997c0
0x141f36705  LEA R8,[RBX+0x04]              default = 0,0,0                     -> FUN_14009a690
0x141f3671f  LEA RDX,[0x145050fa8] "Position"
0x141f3672e  LEA R8,[RBX+0x10]              default = (0,0,0,1)                 -> FUN_140df5ac0
0x141f36735  LEA RDX,[0x145102b20] "Rotation"
0x141f36741  LEA R8,[RBX+0x20]              default = 0,0,0                     -> FUN_14009a690
0x141f3675b  LEA RDX,[0x145127b08] "Scale"
0x141f3676a  LEA R8,[RBX+0x2c]              default = (1,1,1,1)                 -> FUN_140df5bf0
0x141f36771  (FUN_140df5bf0 hardcodes "Color": 0x140df5c05 LEA RDX,[0x14511f2f0])
0x141f36776  LEA R8,[RBX+0x3c]  R9D = 0                                        -> FUN_140099a40
0x141f3677d  LEA RDX,[0x1451ea018] "AdaptTerrainHeight"
```

| offset | field | type | default when the tag is absent |
|---|---|---|---|
| `+0x00` | `Index` | int32 (type 4) | `0xffffffff` |
| `+0x04` | `Position` | 3 × float (type 0xc) | `(0,0,0)` |
| `+0x10` | `Rotation` | 4 × float (type 0x10), quaternion | `(0,0,0,1)` |
| `+0x20` | `Scale` | 3 × float (type 0xc) | `(0,0,0)` |
| `+0x2c` | `Color` | 4 × float (type 0x10) | `(1,1,1,1)` |
| `+0x3c` | `AdaptTerrainHeight` | 1 byte (type 1) | `0` |
| `+0x3d..+0x3f` | padding | — | — |

The `Scale` default `(0,0,0)` is what the code does (`0x141f36745 MOV qword [RSP+0x20],0x0` /
`0x141f36753 MOV dword [RSP+0x28],0x0`), not a transcription error — an `Instances` element without a
`Scale` chunk collapses the prop.

### 6.5 How an `Index` maps into `FileNames`

The mapping is written, not read: at save time the engine resolves the prop's mesh descriptor string
to its position in the (sorted) `FileNames` array by binary search.

**PROVEN** in `FUN_141efe3b0`, write path:

```
0x141efea8d  MOV RDX,[RAX+0x30]          ; the prop's mesh/asset object
0x141efea94  TEST RDX,RDX / JZ           ; skip if null
0x141efeaf2  LEA R12,[RDX+0x28]          ; the descriptor std::string (filename) inside it
0x141efeaaa  MOV dword ptr [R13],0xffffffff          ; record+0x00 = -1  (unresolved)
0x141efeab2  MOVSD XMM0,[RAX+0x40]  -> [R13+0x04]    ; Position.xy
0x141efeabd  MOV EAX,[RAX+0x48]     -> [R13+0x0c]    ; Position.z
0x141efeac4  MOVUPS XMM0,[RCX+0x4c] -> [R13+0x10]    ; Rotation (16 B)
0x141efead2  MOVSD XMM0,[RCX+0x5c]  -> [R13+0x20]    ; Scale.xy
0x141efead8  MOV EAX,[RCX+0x64]     -> [R13+0x28]    ; Scale.z
0x141efeadf  MOVUPS XMM0,[RCX+0x68] -> [R13+0x2c]    ; Color (16 B)
0x141efeae8  MOVZX EAX,[RCX+0x78]; AND AL,1 -> [R13+0x3c]  ; AdaptTerrainHeight
0x141efeb04  SUB RDI,RSI ; SAR RDI,0x5               ; count = (end-begin)/0x20 = #FileNames
0x141efeb10  … binary search: MOV RSI,RDI; SHR RSI,1; SHL RBX,0x5; ADD RBX,base
0x141efeb26  CALL 0x140054040                        ; std::string compare
0x141efeb6d  SUB R14,RSI ; SAR R14,0x5
0x141efeb74  MOV dword ptr [R13],R14D                ; Index = (found - base)/0x20
```

So:

* `FileNames` is kept **sorted** (the search is a lower-bound binary search over stride 0x20);
* `Index` = the **element index** into that array, `0xffffffff` when the filename is not present;
* at load time the engine does **not** validate or remap `Index` — `FUN_141f366e0` copies it verbatim
  into the record, and the consumer uses it as an index into `FileNames`.

The `+0x30` pointer of the source prop object points at an object whose `+0x28` is a `std::string`
(the descriptor filename). The prop descriptor reader `FUN_141f05280` (`0x141f05280`) reads
`"MeshFileName"` (`0x145210458`, read at `0x141f0542c` → `FUN_140077c70(param_2,"MeshFileName",
desc+0x48)`) plus `"VertexFormat"`, `"AlwaysVisible"`, `"Indestructible"` — i.e.
`FileNames[i]` → a `.prp`/`.brp` descriptor → `MeshFileName` → the `.rdm` mesh. **PROVEN** for the
`MeshFileName` read; the `FileNames[i]` → descriptor step is **INFERRED** from the string usage and
the viewer's own chain.

### 6.6 Legacy `Props` records (stride 0x58)

Written/read only when the `FileNames` tag is absent (`0x141efe73b` / `0x141efe742`).

**PROVEN** `0x141f367a0` (`FUN_141f367a0`):

```
0x141f367b0  LEA RDX,[0x14504cd5c] / 0x141f367bc CALL 0x140051850   ; default = empty string
0x141f367ca  LEA RDX,[0x145050f88] "FileName" / 0x141f367d4 CALL 0x14009da60
             -> record+0x00, std::string, 0x20 B
0x141f367f5  LEA R8,[RBX+0x20] / 0x141f367fe "Position" / 0x141f36808 CALL 0x14009a690
0x141f3680d  LEA R8,[RBX+0x2c] / 0x141f36811 "Rotation" / 0x141f3681b CALL 0x140df5ac0
0x141f36831  LEA R8,[RBX+0x3c] / 0x141f3683a "Scale"    / 0x141f36844 CALL 0x14009a690
0x141f36849  LEA R8,[RBX+0x48] / 0x141f3685a JMP 0x140df5bf0       ; "Color", 0x10 B at +0x48
```

`0x20 (string) + 0x0c + 0x10 + 0x0c + 0x10 = 0x58` — consistent with the stride proven at
`0x141efe74e`. This is the pre-`FileNames` form where every prop carries its own filename.

---

## 7. What feeds the renderer

The PropGrid is **already** render-side: it is read by `rd3d::CSession` (`rd3d::CSession::
ProcessResource`, `0x141dbdec0`), not by the simulation. **PROVEN**:

```
0x141dbe0d1  CALL 0x141dd6890   rd3d::CTerrainIsland::SerializeBinary(*(rbx+0xf8), rbx+0x20)
0x141dbe0f2  CALL 0x141e0dae0   (with R8 = *(rbx+0x100))
0x141dbe10b  CALL 0x141e0db60   (with R8 = *(rbx+0x108))
0x141dbe143  MOV RCX,[RBX+0x110] / TEST RCX,RCX / JZ   ; the prop-grid container must exist
0x141dbe160  CALL 0x141efce70                          ; last pre-check
0x141dbe16d  MOV RAX,[0x1462d7748]
0x141dbe174  TEST byte ptr [RAX+0xe4],0x10              ; render feature bit
0x141dbe17b  JZ 0x141dbe195                            ; grid skipped when the bit is clear
0x141dbe17d  LEA RDX,[RBX+0x20]                        ; arg2 = the resource FileDb
0x141dbe181  MOV RCX,[RBX+0x110]                       ; arg1 = the prop-grid container (this)
0x141dbe188  CALL 0x141efe3b0                          ; <-- read PropGrid
```

* `rbx+0x20` is the resource's FileDb, `rbx+0xf8` the `CTerrainIsland`, `rbx+0x110` the
  prop-grid container that `FUN_141efe3b0` fills (`this` = that object; the grids land in
  `this+0x220..+0x230`, `0x141efe770`, and `this+0x238` counts instances, `0x141efe727`).
* The gate `DAT_1462d7748 + 0xe4 & 0x10` means the prop grid is only read when that render feature
  bit is set.

Downstream, the render side consumes the descriptor:

* `FUN_141f05280` (`0x141f05280`) reads `"MeshFileName"` from the prop descriptor (`0x141f0542c`);
* `FUN_141f03c00` (`0x141f03c00`) creates the vertex buffer (`"PropMeshVB"` `0x145210448`);
* `FUN_141f07da0` (`0x141f07da0`) owns `"cbProp"` (`0x1452104f8`), the per-prop constant buffer;
* `FUN_141f087a0` (`0x141f087a0`) is the culling path (`"ENABLE_PROP_SHADOW_GPU_CULLING"`).

Which of those walks `this+0x220` was not traced to the exact instruction — **UNKNOWN** (§10).

By contrast **nothing** in the `gamedata.data` chain (§2, §3) touches the renderer: `FUN_14072f230`
and its callees only produce manager objects; the PropGrid string is never looked up there (the
island file does not contain it, §1).

---

## 8. Viewer comparison

| item | engine (proven) | viewer | difference |
|---|---|---|---|
| which file | `PropGrid` in `rd3d.data` (`0x141efe3b0`, `rd3d::CSession`) | `ReadPropGrid(rd3d)` — `IslandSceneLoader.cs:53,206` | **none** |
| schema | tags `PropGrid` → `FileNames`, `Instances` | `Rd3d.xml:6-12` (`PropGrid/FileNames/None`, `PropGrid/Instances/None/*`) | none |
| `FileNames` | UTF-16 `std::string`, stride 0x20, **sorted** | `Contents(document,"PropGrid/FileNames/None")` → `Decode` (UTF-16) → `Replace('\\','/')` | viewer normalises separators; engine keeps the raw string (used as a hash/lookup key) |
| element model | one struct per element, 0x40 B, fields named `Index/Position/Rotation/Scale/Color/AdaptTerrainHeight` (`0x141f366e0`) | parallel arrays per field name, zipped in `ReadPropGrid` | **same bytes, different traversal** — the viewer's flattening is equivalent because FileDb arrays repeat the same field names per element |
| `Index` | int32, default `0xffffffff`, index into `FileNames` | `PropIndexSize` int32 read, default `-1` (`IslandSceneLoader.cs:25,214`) | none |
| `Position` | 3 floats at +0x04 | 3 floats, `Float3` | none |
| `Rotation` | 4 floats at +0x10, quaternion | 4 floats → `Quaternion(x,y,z,w)` | none |
| `Scale` | 3 floats at +0x20, default **(0,0,0)** | 3 floats, no default applied | viewer invents nothing but also does not model the engine's "absent Scale = 0" collapse |
| `Color` | 4 floats at +0x2c, default **(1,1,1,1)** | 4 floats, default `Vector4.One` | none |
| `AdaptTerrainHeight` | 1 byte at +0x3c, default 0 | `bool`, default false | none |
| legacy `Props` (0x58) | read when `FileNames` absent (`0x141f2c2a0`) | **not read** | viewer would show 0 instances for a legacy document; the one island sample available (`rd3d-moderate.data`) uses `FileNames`, so this is untested against shipped bytes |
| non-finite transforms | engine performs **no** validation — the record is copied verbatim (`0x141efeab2…`) | `IslandPropInstance` doc comment says the renderer must reject non-finite scales | viewer-side safety check, not an engine behaviour |
| `Index` resolution | engine *writes* `Index` by binary search over the sorted `FileNames` (`0x141efeb04…0x141efeb74`); on read it is taken as-is | viewer maps `FileIndex` → `Files[...]` and does not verify bounds | if a document carried an out-of-range `Index`, the engine would index out of bounds; the viewer should keep its bounds check and print a `RenderOmission` |

Nothing in the viewer needs to change for `gamedata.data`: it already reads the manager tree
(`GameDataTree.cs`, root `GameSessionManager/`) and the prop grid from `rd3d`. What the viewer does
**not** have, and the engine does, is the legacy `Props` (0x58) fallback and the engine's exact
field defaults.

---

## 9. Summary of proven addresses

| address | what it proves |
|---|---|
| `0x14072f230` | opens `<bundle>|gamedata.data`, `CInOutBinary::ReadFromFile`, `FileDb_ParseFooter` |
| `0x14088f4e0` | `FileVersion` (int32), optional `GameManager` for v<2, root name `vtable[0x108]`, body `vtable[0xa8]` |
| `0x1400ea2a0` | the gamedata root object is `*(TLS_app + 0x208)` |
| `0x14072e23a` | `"GameSessionManager"` built from `0x145076dc8` |
| `0x14072dc00` | root wrapper: `GameSessionManager` → `FUN_141174580` |
| `0x141174580` | `FileVersion` + `"MapTemplate"` (`0x1450dda38`) |
| `0x1411748d0` | `PlayableArea`, `InitialPlayableArea`, `RandomlyPlacedThirdParties`, `Filename`, `ElementCount` |
| `0x141175ac0` | `TemplateElement` + `ElementType` (int32), types 0..4 → manager classes |
| `0x14118c870` | per-manager body read |
| `0x1402a4d80` | manager type → class + embedded name string |
| `0x140c2ae20` / `0x140c35060` | `ObjectGroups` entry (write arm inline, `0x140c2ae5b`) / read arm (`map<string,…>`, count `>>1` at `0x140c350f1`) |
| `0x141efe3b0` | `PropGrid` (`0x145210010`), `FileNames` (`0x1452103d8`), `Instances` (`0x1452103e8`), `Props`, instance packing |
| `0x14118d5b0` | string-array codec (`FileNames`) |
| `0x141f1f460` | `Instances` array read, stride 0x40, child count from chunk `+0x28` |
| `0x141f346e0` | per-element wrapper, element tag = `""` (`0x14504cb43`) |
| `0x141f366e0` | element fields and offsets: `Index`+0x00, `Position`+0x04, `Rotation`+0x10, `Scale`+0x20, `Color`+0x2c, `AdaptTerrainHeight`+0x3c |
| `0x141efeb04`…`0x141efeb74` | `Index` = binary-search position in sorted `FileNames` (stride 0x20) |
| `0x141f367a0` | legacy `Props` element: `FileName`+0x00, `Position`+0x20, `Rotation`+0x2c, `Scale`+0x3c, `Color`+0x48 |
| `0x141dbe188` | `rd3d::CSession::ProcessResource` calls the PropGrid reader (render side) |
| `0x141f05280` | prop descriptor → `MeshFileName` |

---

## 10. UNKNOWN, and what was tried

1. **The island root serializer (`vtable[0xa8]` of `*(TLS_app+0x208)`).**
   Tried: decompiled `FUN_14088f4e0` (caller); xref of `"GameSessionManager"` (only
   `FUN_14072dc00`, `FUN_14097ae20`, `FUN_1402a4d80`; the latter two are a script VM and the manager
   factory); tried to dump the vtable at the only data xref of `FUN_14072dc00`
   (`0x159a92fec`) — that table is stored as **4-byte RVAs**, not 8-byte pointers, so the dump is
   ambiguous and was not used as evidence. The class of the object at `app+0x208` was not found.
2. **`PropGrid+0x30/+0x38/+0x40`** — a third vector in the 0x60-byte object. Neither
   `FUN_141efe3b0` nor `FUN_141f1f460` touches it. Not resolved.
3. **The `ObjectGroup` body** (`FUN_140c36140`) — the writer was not decompiled, so the field list of
   one group is unknown. `ObjectGroups` itself, its map keying and its `count>>1` layout are proven.
4. **Which document `Regions` belongs to** (`FUN_142182ea0`, `FUN_142307040`, `FUN_14434c660`,
   `FUN_1584cf140`) — the reader is proven, the owning file is not.
5. **The PropGrid consumer** — the vector at `session+0x220` is filled at `0x141efe770`; the draw
   path that walks it was not located to an instruction (only the descriptor/mesh/CB functions
   `FUN_141f05280`, `FUN_141f03c00`, `FUN_141f07da0` were identified by their strings).
6. **`NuggetsMasks`, `ObjectLabels`, `TerrainSettings`** — no occurrence in the binary or in either
   shipped sample. Reported as *not found*, not as *do not exist*: the scan was a literal ASCII
   search of the whole image (403,488,768 bytes of initialised blocks) and of both data files; a
   name built from immediates in code would not be caught by an ASCII search, but the corresponding
   tag would then also be absent from the data files, which it is.
