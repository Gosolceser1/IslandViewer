# Anno 1800 — engine render-format ids (`RF_*`)

Game: **Anno 1800**. Date: 2026-11-09. Status: **CONFIRMED** (instructions + independent cross-checks).

## Source

`0x141eeb3a0..0x141eebc10` (bounds from `.pdata`) builds a `std::map<string, id>`: for each name it loads the
string (`LEA RDX,[rip+…]`), inserts it, and stores an immediate into the returned slot (`MOV dword ptr [RAX],imm`).
Extracted by disassembling the whole function and pairing each `RF_*` load with the next store
(scratch script `rf_table.py`, capstone over the shipped exe). 44 pairs, ids 1..0x2c, contiguous, none repeated.

| id | dec | name | load / store |
|---|---|---|---|
| `0x1` | 1 | `RF_D16` | `0x141eeb3ef` / `0x141eeb409` |
| `0x2` | 2 | `RF_D24S8` | `0x141eeb418` / `0x141eeb432` |
| `0x3` | 3 | `RF_D32FS8` | `0x141eeb441` / `0x141eeb45b` |
| `0x4` | 4 | `RF_D32F` | `0x141eeb46a` / `0x141eeb484` |
| `0x5` | 5 | `RF_R8G8B8X8` | `0x141eeb493` / `0x141eeb4ad` |
| `0x6` | 6 | `RF_R8G8B8A8` | `0x141eeb4bc` / `0x141eeb4d6` |
| `0x7` | 7 | `RF_R8G8B8A8_SNORM` | `0x141eeb4e5` / `0x141eeb4ff` |
| `0x8` | 8 | `RF_R8G8B8A8_SRGB` | `0x141eeb50e` / `0x141eeb528` |
| `0x9` | 9 | `RF_B8G8R8A8` | `0x141eeb537` / `0x141eeb551` |
| `0xa` | 10 | `RF_A8` | `0x141eeb560` / `0x141eeb57a` |
| `0xb` | 11 | `RF_R8` | `0x141eeb589` / `0x141eeb5a3` |
| `0xc` | 12 | `RF_R8G8` | `0x141eeb5b2` / `0x141eeb5cc` |
| `0xd` | 13 | `RF_R8G8B8` | `0x141eeb5db` / `0x141eeb5f5` |
| `0xe` | 14 | `RF_R5G6B5` | `0x141eeb604` / `0x141eeb61e` |
| `0xf` | 15 | `RF_R24X8` | `0x141eeb62d` / `0x141eeb647` |
| `0x10` | 16 | `RF_R8_UINT` | `0x141eeb656` / `0x141eeb670` |
| `0x11` | 17 | `RF_R16` | `0x141eeb67f` / `0x141eeb699` |
| `0x12` | 18 | `RF_R16F` | `0x141eeb6a8` / `0x141eeb6c2` |
| `0x13` | 19 | `RF_R16_UINT` | `0x141eeb6d1` / `0x141eeb6eb` |
| `0x14` | 20 | `RF_R32F` | `0x141eeb6fa` / `0x141eeb714` |
| `0x15` | 21 | `RF_R32_UINT` | `0x141eeb723` / `0x141eeb73d` |
| `0x16` | 22 | `RF_R16G16F` | `0x141eeb74c` / `0x141eeb766` |
| `0x17` | 23 | `RF_R32G32F` | `0x141eeb775` / `0x141eeb78f` |
| `0x18` | 24 | `RF_R32G32_UINT` | `0x141eeb79e` / `0x141eeb7b8` |
| `0x19` | 25 | `RF_R32G32B32F` | `0x141eeb7c7` / `0x141eeb7e1` |
| `0x1a` | 26 | `RF_R32G32B32_UINT` | `0x141eeb7f0` / `0x141eeb80a` |
| `0x1b` | 27 | `RF_R16G16B16A16F` | `0x141eeb819` / `0x141eeb833` |
| `0x1c` | 28 | `RF_R16G16B16A16_UINT` | `0x141eeb842` / `0x141eeb85c` |
| `0x1d` | 29 | `RF_R32G32B32A32F` | `0x141eeb86b` / `0x141eeb885` |
| `0x1e` | 30 | `RF_R32G32B32A32_UINT` | `0x141eeb894` / `0x141eeb8ae` |
| `0x1f` | 31 | `RF_R10G10B10A2` | `0x141eeb8bd` / `0x141eeb8d7` |
| `0x20` | 32 | `RF_R11G11B10F` | `0x141eeb8e6` / `0x141eeb900` |
| `0x21` | 33 | `RF_BC1` | `0x141eeb90f` / `0x141eeb929` |
| `0x22` | 34 | `RF_BC1_SRGB` | `0x141eeb938` / `0x141eeb952` |
| `0x23` | 35 | `RF_BC2` | `0x141eeb961` / `0x141eeb97b` |
| `0x24` | 36 | `RF_BC2_SRGB` | `0x141eeb98a` / `0x141eeb9a4` |
| `0x25` | 37 | `RF_BC3` | `0x141eeb9b3` / `0x141eeb9cd` |
| `0x26` | 38 | `RF_BC3_SRGB` | `0x141eeb9dc` / `0x141eeb9f6` |
| `0x27` | 39 | `RF_BC4` | `0x141eeba05` / `0x141eeba1f` |
| `0x28` | 40 | `RF_BC5` | `0x141eeba2e` / `0x141eeba48` |
| `0x29` | 41 | `RF_BC6H_UNSIGNED` | `0x141eeba57` / `0x141eeba71` |
| `0x2a` | 42 | `RF_BC6H_SIGNED` | `0x141eeba80` / `0x141eeba9a` |
| `0x2b` | 43 | `RF_BC7` | `0x141eebaa9` / `0x141eebac3` |
| `0x2c` | 44 | `RF_BC7_SRGB` | `0x141eebad2` / `0x141eebaec` |

## Independent checks (each agrees)

| id | where it was seen before | name here |
|---|---|---|
| 6 | water info texture (`0x141d193b0`, `141d19444`) — ANNO1800-WATER-WEATHER-PLAN.md | `RF_R8G8B8A8` |
| 0x15 | material ID / alpha textures (RD3D-TERRAIN-BAKE.md §7.4), uploaded as R32_UINT | `RF_R32_UINT` |
| 0x1c | bake compress target, `uint4` written by csCompressBC1/BC4 | `RF_R16G16B16A16_UINT` |
| 0x21 / 0x27 | baked arrays; terrain_compress compresses diffuse/normal/spec with BC1 and height with BC4 | `RF_BC1` / `RF_BC4` |

## Consequences

- Terrain bake targets (CreateTerrainBakingTargetGroups `0x141de8af0`): Diff0/Normal0 = 6 `RF_R8G8B8A8`,
  Height0 = 0xb `RF_R8`, Gloss0 = 0xc `RF_R8G8` — the viewer's `ShippedBakeFormats` (UNORM: the _SRGB/_SNORM/_UINT
  variants are separate ids).
- SSAO resources (ENGINE-AA-SSAO-BLOOM.md §2.6): 0x12 = `RF_R16F`, 0x16 = `RF_R16G16F`, 0x0b = `RF_R8`.
- The name → DXGI step (e.g. `RF_R8` → `DXGI_FORMAT_R8_UNORM`) is the name itself; the engine's own
  RF → DXGI switch was not read, so a non-obvious mapping (e.g. `RF_R24X8`, `RF_R8G8B8`) is still unproven.
