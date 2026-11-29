# Anno 1800 — engine-function ledger cross-referenced against the viewer code (2026-11-29)

Game: **Anno 1800** only. Input: the two tracked ledgers committed in `7327351`
(`docs/generated/anno1800-functions-identified.tsv`, `docs/generated/anno1800-functions-engine-unknown.tsv`)
and the five evidence files of that commit (`.gitignore`, `docs/evidence/ENGINE-FUNCTION-INVENTORY.md`,
`tools/annore/bn_bulk_decompile.py`, the journal entry). Question: **which of the "identified" engine
functions does the viewer actually implement, and which gap rows are stale?**

Method: every address in the identified ledger was searched for as a literal in every `.cs`/`.hlsl`/`.hlsli`
under `src/` (670 files, exact 0x-address substring). For rows with no address citation, the *behaviour*
was looked up by concept in the owning subsystem file.

## 1. Address coverage

Sweep repeated on the ledger as it stood at 00:20 (582 rows; the ledger is growing while the analysis
agent keeps closing rows — the 250-row count in §2 was the snapshot at the time the semantic rows were
read).

| ledger | rows | address cited in `src/` | share |
|---|---:|---:|---:|
| `anno1800-functions-identified.tsv` | 582 | **1** (`0x141d12120`) | 0.2 % |
| `anno1800-functions-engine-unknown.tsv` | 708 (at the 00:05 snapshot) | **0** | 0 % |

The one cited function is the 3D bounds accumulator `0x141d12120`, used by
`src/IslandEditor.Viewer/Rendering/ClusterOctree.cs`.

This is not a defect of the ledgers. Of the 582 identified rows, **165 are default overrides**, **102 are
map/hash/binary/linear lookups and searches**, **24 are forwarders or vtable dispatches**, and the rest
are record readers/writers, sorts, bit operations and TLS/clock helpers. The viewer does not run the
engine's C++ object graph; it reads the shipped files and rebuilds the subset the frame needs. An
address that never appears in the viewer is therefore the expected result for an engine-internal helper,
not an unimplemented feature.

## 2. The 51 semantic rows, by concept

| function | label | viewer counterpart |
|---|---|---|
| `0x141d12120` | 3D bounds accumulator | **cited**: `Rendering/ClusterOctree.cs` |
| `0x141d33630`, `0x141d35bc0`, `0x141d336e0`, `0x141d35b30`, `0x141d33780`, `0x141d3adb0`, `0x141d35e80` | terrain page-grid cell lookups (modes 3/4/5, sentinel rows) | `Terrain/TerrainNodeSelection.cs` ports the quadtree selection (`CreateTerrainQuadNode 0x141de21d0`) and `TerrainBuilder.MeshPages.cs` the page placement; the seven low-level accessors are the engine's own grid container, not a ported rule |
| `0x141db2490`, `0x141db3050`, `0x141db3070`, `0x141dba6d0`, `0x141dbae60`, `0x141dbd0c0` | terrain-page container accessors, flag-gated copies, 24-byte lookup | engine container internals; the viewer's page builder owns its own structures (`TerrainBuilder.*`, `TerrainHeightPages.*`). No behaviour to port |
| `0x141ec2970`, `0x141ec53c0` | water-manager readiness predicate, 3-slot ring advance | the viewer ports the FFT chain (`Rendering/ShippedOceanFftChain.cs`) and reads the `<Water>` descriptor; it does not instantiate the engine manager. The ring's effect (history slots) is the engine's frame scheduling, not a shipped value |
| `0x141eccae0`, `0x141ec94d0` | enum remap, forwarder | engine dispatch plumbing; no viewer counterpart |
| `0x141c79890` | frame-slot ring-buffer store | the viewer has its own per-frame upload rings (`Rendering/FrameCap.cs`, `Dx12Viewer.Frame.cs` `_frameIndex`); the engine's four named rings are not the viewer's allocations |
| `0x141d82b70` | per-object flag word from class/distance/options | the viewer's prop cull (`PropCuller`, `Dx12Viewer.Props.cs`) computes visibility from the same inputs but is a different (data-side) rule; not a port of this dword |
| `0x141dcad10` | quad → two-triangle index emitter with selectable diagonal | the viewer generates decal grids (`Terrain/DecalMesh.cs`) and ocean patches (`Water/OceanPatchMesh.cs`) with a fixed diagonal; the engine's selectable diagonal is **not ported** and has no viewer consumer that needs it |
| `0x141cd62b0`, `0x141d4e0d0` | FNV-1a 32-bit hashes (field range, string) | the viewer uses FNV-1a-**64** for shipped names (`Formats/Archive/GameFileDatabase.cs`, `Assets/LowPolyData.cs`); these 32-bit hashes have no viewer consumer |
| `0x141f06d90`, `0x141ed51f0`, `0x141ecd1f0`, `0x141d09710`, `0x141d062b0`, `0x141d06040`, `0x141d09d80`, `0x141d05380`, `0x141d09c50`, `0x141d03bb0`, `0x141d0b910`, `0x141d4daf0`, `0x141d4fe20`, `0x141d2f790` | float4×entry, container resets, typed compares, copies, sorts, epsilon compare, array init, pop, getter, record scans, comparator, map-node op | inlined STL/game-session helpers; no viewer counterpart (recorded as `structure` in the ledger for exactly this reason) |
| `0x141c9c300`, `0x141c9c900`, `0x141c922c0`, `0x141c79620`, `0x141c44830`, `0x141c432d0`, `0x141c434c0` | property-id setters, forwarder, 64-byte record writer, queue byte setter, min/average helpers | engine session/queue plumbing; the viewer posts no engine messages |
| `0x141e90060`, `0x141e940e0`, `0x141e96870` | readiness predicate, flag vector update, global reset | engine object-graph state; no viewer counterpart |
| `0x1403f3f50`, `0x1403f2c50`, `0x1403f4c00` | intrusive-list lookup, two empty default overrides | the `CGameSessionLoader` cluster; the viewer does not run the session object model (the `.cfg` table is its port) |

**Conclusion of the address pass:** the identified ledger is a map of the engine's *runtime object graph*,
not a list of missing viewer rules. No row in it names a shipped value, shader line or pass the viewer
lacks.

## 3. Stale rows in the gap ledger (verified in this tree)

These rows still say **MISSING / NOT BUILT** but the code implements them; the cross-reference found them
while checking the identified rows' subsystems.

| gap-ledger row | code that implements it |
|---|---|
| `ShaderID` 2 = `model_glass` (98 materials) — "SPECIFIED, NOT BUILT" | `Rendering/Dx12Viewer.ShippedModelGlass.cs` (compiled `model_glass` variant, `sbModelGlassAlpha`), queued at `Rendering/Dx12Viewer.Props.cs:861` and drawn at `Rendering/Dx12Viewer.Frame.cs:964` |
| `prop_decal_detail` family (1,150 `.prp`) "drawn as plain model — MISSING, silent" | `Rendering/Dx12Viewer.ShippedSimplePbr.cs:113` registers `prop_decal_detail` as a wired shipped family (`DecalDetailNormalsDepth` pre-pass + `sbDecalDetail`) |
| `skinned animation` — MISSING | `Rendering/ShippedModelAnimation.cs` (clip resolution + `RdmPose` palette), applied in `Rendering/Dx12Viewer.ShippedModelPbr.cs` (`palette[bone] · world`) |
| `WaterFlow` bind — HAVE in the same table but the delivery row said open | `Passes/WaterPass.cs` `FlowSrvSlot`, bound from `Rendering/Dx12Viewer.ShippedTerrainDraw.cs:257` |
| `cPropTintTex` "MISSING — null SRV" | fourth material SRV in `Rendering/Dx12Viewer.ShippedPlants.cs:324` (missing texture prints `RO-PROP-TINT-UNBOUND`) |
| `prop_generate` GPU pass "MISSING" | `Rendering/Dx12Viewer.ShippedPropGenerate.cs` + `PropModels.Vegetation.cs`; the run log reports the GPU scatter |
| `cCloudTex`, `cGrassViewDistance`, `cPropBlurredVisibilityTex`, DAYNIGHT, exposure/tone | closed as **dead producer / not a gap** in the 2026-11-28 journal; the viewer's neutral values are correct |

## 4. What the cross-reference does *not* say

- It does not say the viewer is complete: the omissions report (`RO-*`/`NF-*`) is the live gap list, and
  it names the passes/values still missing (cloth, SSAO, clustered lights, shadow partitions,
  `cUnderwaterHeightMap`, general `particle.fx`, the terrain bake formats).
- It does not prove a function's purpose: the ledger's `structure` rows are shape-only, and the
  `confirmed` ones are local bodies. Neither is a substitute for the instruction-level evidence in the
  subsystem docs.
- The unknown ledger's 708 rows are unnamed engine `Components/*` functions; they are a reading queue,
  not a code backlog.

## 5. Reproduce

```
rg -l "141d12120" src
# 1 file: Rendering/ClusterOctree.cs

python -I tools/annore/bn_queue_modules.py        # rebuilds the ledgers from the BN export
```

The address sweep is 670 source files × 582 addresses; it ran as an exact substring match in PowerShell
against the working tree of 2026-11-29 00:20. §2's table is the 51 semantic rows of the 250-row snapshot
that the files held at 00:05; later rows are the same helper families (overrides, lookups, forwarders).
