# Data vs code in the exe — the render-path ledger

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Every value the viewer needs has exactly one of three origins. This file classifies the ones that
matter for the island render path and gives the instruction that proves the two code cases.

Target: the installed `Anno1800.exe`, SHA-256
`c323fd6be31bef2cfd30a80cc6585818ba01e99799dc48e47862ab5a150da1e7`.
Method: `tools/annore/re/exe_bytes.py` reads the PE section table and disassembles the installed file
with Capstone — **no Ghidra, no doc memory**. Every address below was re-decoded on 2026-11-08.

---

## 0. The three origins, and the rule

| origin | meaning | what the viewer must do |
|---|---|---|
| **shipped data** | a file in `<game>\maindata` states it: XML, `.a7m`/`.a7minfo`/`rd3d.data`, `.cfg`, a `.fx`/`.fxh` constant, the `.fxo` global defines | read it; it is game content |
| **code default** | the exe uses a value **only when the data omits the field** | use it, but say it is an **engine default** and cite the instruction; never present it as content |
| **code constant** | an immediate or global the data never overrides (a format width, a budget, a formula, a fixed scale) | cite the address; it is engine law |

A fourth category — "a number that looked right" — does not exist (`AGENTS.md`, "No hardcoded
content").

---

## 1. Code defaults (used when the field is absent) — verified

| value | default | instruction (verified) | note |
|---|---|---|---|
| `MaterialIDBlockSize` | **4** | `0x141c72ad3  mov r9d, 4` | silent fallback; an island that omits it is read as 4 |
| `MaxMeshLevel` | **8** | `0x141c72b70  mov r9d, 8` | silent fallback |
| bake budget `CEngineSettings+0x164` | **`0x13600000`** = 310 MiB | `0x141c34f17  mov dword ptr [rdi+0x164], 0x13600000` | constructor default; `enginesettings` overwrites it (live 200 MiB) |
| second budget `+0x168` | `0x1e00000` = 30 MiB | `0x141c34f21` | meaning not established |
| LOD bias `+0x16c` | **−0.3f** (`0xbe99999a`) | `0x141c34f2b` | matches the live read `+0x16c` = −0.3 |
| chunk budget `+0x170` | **5** | `0x141c34f35 mov r8d,5` → `0x141c34f3b mov dword ptr [rdi+0x170], r8d` | **confirmed** (was INFERRED); matches the live read `+0x170` = 5 |
| bake factor `+0xb0` region | **1.4f** (`0x3fb33333`) | `0x141c7210e  mov dword ptr [rcx+0x20], 0x3fb33333` | `rcx` is the tier record; the doc places it at `CEngineSettings+0xb0` |
| `LightBoundToCamera` | true | key `0x1450ff688` = `"LightBoundToCamera"`; field `+0x38`; read at **`0x140a6f905`** `lea r8,[rdi+0x38]` → `0x1400c4110` | **address correction:** `RD3D-CONFIG-KEYS.md` cites `0x140a6f90c`, which is mid-instruction; the instruction starts at `0x140a6f905` |

### 1.1 The constructor block, in order

`rd3d::CEngineSettings` is a 0x1b8-byte object built by the constructor at `0x141c34cd0`. The default
block runs `0x141c34ef2`–`0x141c34f90` and is decoded here in full, because several of these fields are
"silent" (the game uses them only when the XML omits the key):

| offset | value | store |
|---|---|---|
| `+0x154` | 8 | `0x141c34ef2` |
| `+0x158` | 4 | `0x141c34efc` |
| `+0x15c` | 4 | `0x141c34f06` |
| `+0x160` | 1 (byte) | `0x141c34f10` |
| `+0x164` | `0x13600000` (310 MiB) | `0x141c34f17` |
| `+0x168` | `0x1e00000` (30 MiB) | `0x141c34f21` |
| `+0x16c` | −0.3f | `0x141c34f2b` |
| `+0x170` | 5 | `0x141c34f35` → `0x141c34f3b` |
| `+0x174` | `0x01010101` (four bytes = 1) | `0x141c34f42` |
| `+0x178` | `0x0101` (two bytes = 1) | `0x141c34f4c` |
| `+0x17c` | 2 (qword) | `0x141c34f55` |
| `+0x184` | `0x01010101` | `0x141c34f60` |
| `+0x188` | `0x0101` | `0x141c34f6a` |
| `+0x18c` | 7 | `0x141c34f73` |
| `+0x190` | `0x27100` (160,000) | `0x141c34f7d` |
| `+0x194` | `0x0101` | `0x141c34f87` |
| `+0x198` | empty vector, **capacity 5 reserved** | `0x141c34f90`–`0x141c3500e` |

What is proven about these:

- `+0x154/+0x158/+0x15c` are the **Lighting tier fields**: tier 1 writes 6/2/2 and tiers 2–3 write 8/4/4
  (`ENGINE-GRAPHICS-SETTINGS.md:260`). The constructor's 8/4/4 is the top-tier set.
- `+0x174/+0x178` are the bytes `RegisterTerrainTechnique` reads as
  `BUMP/NORMAL/PARALLAX/SELF_SHADOWING` (see `ENGINE-SHADER-CACHE-HASH3.md`); all are 1 by default.
- `+0x198` is the quality-level list the ViewDistance helper copies its 0x58-byte record from
  (`ENGINE-GRAPHICS-SETTINGS.md:263`); the `r8d = 5` is the list's initial capacity.
- `+0x160`, `+0x17c`, `+0x184`–`+0x194` are **not named here** — the values are proven, the meanings are
  not. Do not use them as content.

## 2. Code constants (data never overrides) — verified

| value | constant | evidence |
|---|---|---|
| baked terrain texture size | **512** | u32 at `0x1451fd3c0` = `0x00000200`; passed to the define registrar by `0x141da5a2a` → `0x141e09d10` |
| shadow partition sun-angle | **0.45f** (`0x3ee66666`) | `0x14550d6c8` = 0.449999988; the 4→3 partition switch |
| patch neighbour step | **0.5f** | `0x14550d700` = 0.5 |
| Decal Detail distance scale | **240.0f** (`0x43700000`) | `0x14550de54` = 240.0 |
| ocean patch length | **4096.0f** (`0x45800000`) | immediate stored to `sim+0x00` (`ENGINE-WATER-IMPL.md:167`) — not re-probed here |

## 3. Shipped data that looks like a code constant

| value | where it actually lives | consequence |
|---|---|---|
| shadow far plane **800** | **`data/shaders/fx/shadow.fx:450`** (`const float shadowFarPlane = 800.0;`) | it is shipped shader source, i.e. **data**. It is not an exe literal and must not be cited as one |
| `TERRAIN_BAKED_TEX_SIZE` 512 | both the `.fxo` global define **and** the exe global `0x1451fd3c0` | two sources agree; the value is data, the exe just passes it |
| `GRAV_ACCEL` 981 cm/s², `BRDF_SHADOW_SAMPLES` 6 | shipped `.fxh` headers | data |
| 5-bit material IDs, 12-bit height, `.pdata` stride | binary-format constants | allowed literals; cite the reader/shader line |

## 4. Fields with no default (must be rejected, not guessed)

| field | behaviour | instruction |
|---|---|---|
| `Terrain/Version` | **absent → 0 → abort**; must be exactly 2 | `0x141dd6f79  cmp r14d, 2` / `0x141dd6f7d  jne 0x141dd7c2b` |

The engine default for `MaterialSetFileName` is `terra_01.xml` — the UTF-16 literal at `0x1451f5710`,
read at `0x141dd6ffb` → `0x141dd7006` → `0x141dd7020` (`READER-CODE-DEFAULTS.md`). It is a code default,
not the island's data.

**The serializer omits any field equal to its read default** (`0x14009db44` → `0x140054040`, proven for
int/vec3/string). That changes how absence must be read: a missing field means "default", not "missing
value". `MaxMeshLevel` is invisible on every island because it is 8 everywhere, and the 98 of 301
islands without `MaterialSetFileName` are exactly the `terra_01.xml` islands.

## 5. Traps this ledger already exposes

1. **The bake budget default is never what the game runs.** The constructor's 310 MiB / 1.4f gives
   **1068** slices; the shipped `enginesettings` gives 200 MiB / 1.55 → **763**. A viewer that uses the
   constructor default is wrong for every island (`LIVE-READ-2026-11-07.md:13`).
2. **`MaterialIDBlockSize 4` and `MaxMeshLevel 8` are silent.** If the island omits them the engine uses
   these; the viewer may match the engine but must print "engine default" with the address, not treat
   them as island data.
3. **`800` is data, not code** (§3), and **`4096` is code, not `WaveSize`** (§2). Both have been
   mis-attributed once already.
4. **`ActiveMapRect` has no viewer default** — it is data the viewer does not read at all
   (`ENGINE-PUBLIC-CROSSCHECK.md` C15).
5. **`1 = Model` is neither data nor code** — it is the viewer's own mapping, refuted by the vertex
   format (`ENGINE-PUBLIC-CROSSCHECK.md` §5.1).

## 6. Reproduce

```powershell
$exe = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\Bin\Win64\Anno1800.exe"
python tools\annore\re\exe_bytes.py $exe 0x141c72ad3 0x141c72b70 --disasm 2
python tools\annore\re\exe_bytes.py $exe 0x1451fd3c0 --u32
python tools\annore\re\exe_bytes.py $exe 0x14550d6c8 0x14550de54 --f32
python tools\annore\re\exe_bytes.py $exe 0x140a6f7a0 --disasm 260   # find the +0x38 read
```

Each command prints the section and the decoded instruction/value, so a claim can be re-checked without
opening Ghidra.

## 7. Open

- `+0x168` (30 MiB) and the unnamed `+0x160`, `+0x17c`, `+0x184`–`+0x194` meanings. (`mov r8d, 5` is
  resolved: chunk budget `+0x170` and the quality-level list's initial capacity.)
- The default value of every `engine.ini` key read by `FUN_140a6f7a0` (only `LightBoundToCamera` is
  pinned here).
- Which of the 3 remaining `UNPROVEN` game/render literals in `src/` (`PREDEFINED-VALUES.md`) map to a
  code default vs a missing data read.
