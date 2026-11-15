# Anno 1800 — how the engine keeps memory and frame time under control

Game: **Anno 1800**. Date: 2026-11-09. Started at the user's request ("find in the engine how they keep performance
good"). Status per item: CONFIRMED (instruction + data) or LEAD (string or layout only).

## 1. Texture memory manager (TMMU) — on in the shipped config

| fact | evidence | status |
|---|---|---|
| A texture memory manager exists and can be switched off by `engine.ini` `DisableTMMU` | settings serializer `0x140a6f7a0`: `FUN_1400c4110(param_2, "DisableTMMU" 0x1450ff6d0, param_1 + 0x35)` (bool at settings+0x35) | CONFIRMED |
| It is **on** for this user | `Documents\Anno 1800\config\engine.ini`: `"DisableTMMU": false` | CONFIRMED (data) |
| It reports Used Memory, Used Memory (current list only), **Deferred Upgrade Requests**, files loading | report `FUN_141eb52b0` (`0x141eb53e0` "TMMU INFOS"), labels `0x14520c8b0`/`c8e0`/`c938`/`c980`, fields stats+0x36518 (u64 bytes), +0x36538 (u32 bytes), +0x36520 (count), `[0x1462da2d8]+0xa0` | CONFIRMED (report) |
| Textures carry a **Downgraded** state and a mip count | texture table writer `FUN_141ebfbf0` (`0x141ec02d4` "Downgraded", beside "MipMap Levels", "Depth", "BitDepth") | LEAD: the column exists; the downgrade rule is not read yet |
| The stats block is cleared each frame | `FUN_141dc48e0`: `[+0x36518] = 0` (`0x141dc494d`), `[+0x36520] = 0`, `[+0x36538] = 0` | CONFIRMED |

Reading: textures start below full resolution ("downgraded") and are upgraded on request; when memory is short the
upgrade is **deferred**, not forced. Where the counter is incremented is not found: no instruction uses displacement
`0x36520` except the reset, the report copy (`0x141eb0eae/eb4`) and the report read (`0x141eb5510`) — the producer
writes through another base. Open.

## 1b. The TMMU algorithm (decompiled 2026-11-09; names saved in names.json)

Owner: `CTextureManager` (ctor `TextureManagerBaseCtor` `0x141ebaf00`, vtable `0x1452068e0`, singleton
`[0x1462bc750]`); the TMMU state is the sub-object at manager+0x50, enabled by bit 1 of `[0x1462d7748]+0xd0`.

**Budget** — `TMMU_ComputeBudget 0x141dec590` (instructions read):
```
mem  = DXGI_ADAPTER_DESC.DedicatedVideoMemory     ; device+0xc0 holds the desc, slot 0xe8 of CDevice3D12 (0x141d45d70)
                                                   ; copies +0x1d0 (= desc+0x110) to out+0x18
hi   = max( (u32)(mem * 0.3),                      ; 0x141dec61a mulsd [0x14550d950] = 0.3 (f64 decoded)
            (3 - textureLevel) * 512 MiB + 256 MiB ) ; 0x141dec63c sub 3-[settings+0x180], 0x141dec642 shl 0x1d, +0x10000000
lo   = hi * 2 / 3                                  ; 0x141dec65b add rcx,rcx; mul 0xaaaaaaaaaaaaaaab; shr 1
[+0xf8] = hi ; [+0xf0] = lo
```
Texture level 0 (the best) gives a 1,792 MiB floor; a 24 GB card gets hi ≈ 7.2 GB, lo ≈ 4.8 GB.

**Load policy** — `TextureManager_ResolvePath 0x141ec1750`: start at `settings+0x180` and step toward finer levels
until the texture ships that `_N.dds` (one byte per level at texture+0x38..+0x3c). `TextureManager_ResolveDowngradedPath
0x141ec1830` (the TMMU path, when the texture is streamable: flags +0xbc bit 0 set, bit 1 clear, level ≤ 1): resolve the
full level as the upgrade target and load a lower level first, from level 2 down, marking the texture **downgraded**.
`TextureManager_OnTextureQualityChanged 0x141ebc2b0` re-resolves every texture when the quality setting changes.

**Per frame** — `TMMU_Update 0x141dec6f0`:
1. drain the thread-safe request queue, handing each texture to `TMMU_RequestUpgrade`;
2. if used (+0xe0) > lo (+0xf0): over four priority lists, downgrade (`0x141ebd840`) textures not used for more than
   +0x108 frames (last use +0xc0, frame number `[0x1462d7748]+1000` stored in +0x10c), and remember the least recently
   used candidate; if used > hi (+0xf8): sort candidates and downgrade until used ≤ hi;
3. upgrades, priority list 3 down to 0, while ≤ 4 are in flight and used + pending (+0x100) < hi; if blocked, downgrade
   the least recently used candidate to make room.

**Upgrade request** — `TMMU_RequestUpgrade 0x141dece80`: accepted only with fewer than 5 in flight and
used + pending + full-level size (`0x141dba420(tex, 2 - level)`) ≤ hi; then pending += size, texture +0xcc |= 4
(upgrading), and a file load is queued on the resource handler `[0x1462da2d8]` (`0x141f78490`). Otherwise the
request is deferred — the "Deferred Upgrade Requests" count in the report.

**The three remaining pieces (decompiled 2026-11-09):**

| piece | answer | evidence |
|---|---|---|
| idle threshold TMMU+0x108 | **150 frames**, a constant | `TextureManagerBaseCtor`: `0x141ebb0d6 mov qword ptr [rsi+0x108], 0x96`, with `rsi` = the TMMU (the same run zeroes +0xe0 used, +0xf0/+0xf8 marks, +0x100 pending at `0x141ebb0e1..0x141ebb0fd`); no other writer in the TMMU/manager code (`0x141dedcab` is a stack slot) |
| streamable flag texture+0xbc | bit 0 **on for every texture** by default, bits 1–3 cleared | texture ctor `0x141db8f8a..0x141db8f95`: `movzx eax,[rbx+0xbc]; and al,0xf1; or al,1; mov [rbx+0xbc],al`. What sets bit 1 (the "keep full" exemption) is NOT FOUND: no other write to +0xbc in the texture, manager or TMMU code |
| list index | texture +0x94 low byte, **0 for every texture** (ctor `0x141db8ee4 xor ecx,ecx` … `0x141db8f29 mov [rbx+0x94],cl`); tracked while +0xb4 < 4, also 0 from the ctor (`0x141db8f70`) | register step `0x141dbaa80..0x141dbab20`: guard bit 0 (and bit 1 when one mip and not downgraded), `cmp byte [rbx+0xb4],4`, used += current size (`0x141dba310`), peak +0xe8 = max, list = TMMU + ((+0x94) + 2)·16 for full-level, ((+0x94) + 6)·16 for downgraded textures, insert `0x141ceeaa0` |

So: the four "full" lists are TMMU+0x20..+0x50 (downgrade candidates), the four "downgraded" lists +0x60..+0x90
(upgrade candidates, walked 3 → 0). With every texture at priority 0, the effective order is: downgrade the least
recently used first (`TMMU_Update` keeps the minimum of +0xc0), and upgrade in the list's own order.

Steady state for a view where every texture is drawn every frame (nothing idle for 150 frames): every streamable
texture is upgraded to its full level while used + pending + its size ≤ hi; the rest stay downgraded.
Still open: what sets flag bit 1, the set's sort key (`0x141ceeaa0`), and the downgrade body `0x141ebd840`.

## 1c. Applied to the viewer (2026-11-09)

`Rendering/TextureMemoryBudget.cs` (the budget and accept rule as decompiled, including the 32-bit truncation of
0.3 × DedicatedVideoMemory) and `Rendering/Dx12Viewer.PropTextureBudget.cs` (prop textures uploaded as the shipped BC
blocks with the file's own mips; full level while used + size ≤ hi, else the coarsest shipped level from 2 down).
`engine.ini` `RenderEngine.DisableTMMU` is read (`EngineIni.DisableTmmu`).

Measured (RTX, DedicatedVideoMemory 22,608 MiB → 0.3 × = 6,782 MiB → **2,686 MiB** after the engine's 32-bit cut;
lo 1,791 MiB): colony03_3rdparty09_01 96 prop textures all full, 363 MiB; moderate_3rdparty06_01 197 all full,
509 MiB. Prop stage +3.8 GB → **+1.3 GB**, peak commit 13.4 → **10.0 GB** (Arctic); debug layer clean. Frames change
by 0.6 % / 3.2 % of pixels: the files' own mips are sharper than the viewer's box-filtered chain.
Labelled (`RO-TMMU-ORDER`): accept order is load order and the size is the uploaded bytes, because the list sort key
`0x141ceeaa0` and the size function `0x141dba420` are not decompiled.

## 2. The video memory budget comes from DXGI

The device object (`[0x1462bc600]`) keeps two `DXGI_QUERY_VIDEO_MEMORY_INFO` blocks: local (dedicated) at +0x268 Budget,
+0x270 CurrentUsage, +0x278 AvailableForReservation, +0x280 CurrentReservation; non-local (shared) at +0x288..+0x2a0.
Evidence: `CDevice3D12_BuildInfoString` (`0x141d454df` `mov r8,[rsi+0x268]` …) prints all eight; the memory report
`FUN_141eb4790` prints Video/Shared Memory Budget and Used from +0x268/+0x270 and +0x288/+0x290. The query itself is
the `lea r9,[rbx+0x268]` out-pointer at `0x141d4544b`/`0x141d46598` (callee not yet named). CONFIRMED for the layout;
which system reads the budget to decide downgrades is open.

## 3. Already established elsewhere (for one place to read it)

- **Terrain bake cache**: a byte budget (settings+0x164, 200 MiB live) × the tier's `TerrainCacheSizeFactor` over the
  BC1/BC4 slice set → 763 slices, LRU eviction, ≤ settings+0x170 bakes per frame (5 live), bypassed on screenshot
  frames (ENGINE-TERRAIN-BAKE-ARRAYS.md, TERRAIN-BAKE-PORT.md).
- **Terrain node LOD**: quadtree split by projected error against a pixel scale (`CreateTerrainQuadNode 0x141de21d0`).
- **Node normal pages**: residency budget 0x5000000 (80 MiB), filled nearest the camera.
- **Texture quality**: files open as `<stem>_<level>.dds`, start level = 2 − tier (`0x141c359bc`).
- **Props**: shipped LOD meshes per distance (`LODDistances`, `0x141e50380`), fade by category.
- **All GPU textures stay block-compressed** (BC1/BC4 arrays, `RF_*` ids 0x21–0x2c; ANNO1800-RENDER-FORMAT-IDS.md).
- Other `engine.ini` switches in the same record: `EnableAnimationPruning` (+0x36, false here), `PreloadConfigs`
  (+0x30), `EnablePropLoading` (+0x33), `EnableShaderCache` (+0x31).

## 4. What it means for the viewer's memory

The viewer decodes every shipped BC texture to RGBA8 (4–8× the engine's size) and keeps CPU copies; the engine keeps
the shipped blocks and their mips and starts textures downgraded. Measured on colony03_3rdparty09_01: 3.8 GB before
GPU init, +4.6 GB terrain/material stage, +3.8 GB props. Next viewer steps, in order of size: upload shipped BC blocks
as-is (reader `Assets/RawDds.cs` written, not yet wired), drop CPU copies after upload, and size every pool by the
engine's byte budget (done for the hand bake pool: 2,003 → 325 MiB).

**Terrain material arrays as shipped blocks — tried 2026-11-09, does not apply on real data.**
`Rendering/Dx12Viewer.MaterialArraysBc.cs` builds a BC `Texture2DArray` only when every slice of a map shares one
format and size. On both islands tested it never does: colony03_3rdparty09_01 diffuse BC7 1024² (slice 0) vs 512²
(slice 3), spec 512² vs 1024²; moderate_3rdparty06_01 diffuse BC7 2048² vs 1024². One array cannot hold mixed edges
without resampling, and BC blocks cannot be upsampled, so every map fell back to the RGBA8 path (logged per map:
`albedo   material arrays as shipped blocks: ... RGBA8 (<reason>)`). Memory unchanged (tint stage +4.5 GB). Frames
unchanged within run-to-run noise (the same build differs 0.75 % between two runs on moderate_3rdparty06_01).
The engine keeps **one texture per material** (RD3D-TERRAIN-BAKE.md 7.3), not an array; matching it needs the hand
terrain shader to read a per-material texture table instead of `Texture2DArray` slots 16/17/18/26.

**Applied 2026-11-09: one texture per material map.** `Shaders/Terrain.hlsl` reads `Texture2D materialMaps[128]`
(space1, index map·32 + id, `NonUniformResourceIndex`); the root table gains that range at heap slots 34..161
(`MaterialMapSlot`), and t25 is no longer declared. `CreateMaterialTextures` uploads each shipped file as its own BC
texture with the file's own mips (`UploadRawDdsTexture`); a non-BC file falls back to RGBA8 for that map only. The
`Texture2DArray` path, its common-edge resample and `Dx12Viewer.MaterialArraysBc.cs` are removed.

| island | maps | GPU size | tint stage (private) | peak commit | frame vs before | debug layer |
|---|---|---|---|---|---|---|
| colony03_3rdparty09_01 | 109, all BC (BC1/BC4/BC7, 512–2048) | 168.8 MiB | +4.5 GB → **+1.2 GB** | 11.5 → **6.5 GB** | 0.43 % (deterministic island: 0.000 % run to run) | clean |
| moderate_3rdparty06_01 | 112, all BC | 109.8 MiB | +4.9 GB → **+0.8 GB** | 10.9 → **5.3 GB** | 0.87 % (run-to-run noise 0.75–1.27 %) | clean |

The remaining frame change is expected: each material is now sampled at its shipped size with the file's mips,
instead of upsampled to the largest edge with a box-filtered chain.

**All-island gate (2026-11-09 22:12 → 2026-11-10):** **301/301 PASS** — props load plus one 1280×720 frame with the
D3D12 debug layer per island, every world size (64: 28, 128: 105, 192: 41, 256: 13, 320: 82, 384: 29, 768: 3).
Report: `<scratchpad>\all-permat\islands.csv`. Unresolved references: 300 islands 0, `ggj_l_01` 1 — a shipped
`.cfg` (`data/eoy21/.../mining_01_coal_heap_big.cfg <cModelDiffTex>`) names a `test_data/graphics/dummy/...` texture
that does not ship (dev/test placeholder in the game data, not this change).
Omission codes, newest run per island in this gate vs the earlier 301/301 gate of the same day: the material-map
change adds **no** code. `RO-TMMU-ORDER` is new on 300 islands (the prop TMMU work, labelled in 1c). The other
differences are on 5 islands whose newest run in the earlier window was a different kind of run (shipped-bake diag
runs: `RO-SHIPPED-BAKE-*` on 3; a partial run on `colony02_3rdparty10_01`; `NF-LOADING-ART` vs `CLAMP-exposure` on
`scenario03_d_07`) — INFERRED from the run mix, not a renderer change. Against the older checked-in baseline
`docs/anno1800/audit/OMISSION-BASELINE-2026-11-07-b.json` the compare fails (1,723 new codes), because that baseline
predates this session's shipped-terrain and TMMU work; it needs rebuilding from this run.
The RAM throttle paused the run 6 times (549 s); peak commit 16.8 GB.
