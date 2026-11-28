# Anno 1800 viewer — work done while you were away (2026-11-27)

Nothing is committed. Build with everything: `%TEMP%\claude\build-user-final\IslandViewer.exe` (0 warnings).
Run it: `"%TEMP%\claude\build-user-final\IslandViewer.exe" "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800" campaign_colony01_prosperity_01`

## Fixed and verified

- **Menu crash (GPU device hung).** Root cause from DRED: the shipped SSR copy pass bound its two descriptor tables to
  the same (wrong) table, so after any resize/fullscreen it read garbage → hang. Plus an unsynchronised descriptor write.
  Fixed in `Dx12Viewer.ShippedInlandSsr.cs`. Palette script: 60/60 menu commands, 25 resizes, 0 device removals, 0 D3D12
  errors. Device loss now reports a FAIL line with DRED breadcrumbs and exits code 5 instead of crashing.
- **Log panel solid blocks.** Premultiplied-alpha mismatch in `Text.hlsl`; confirmed fixed on the real GPU.
- **Log flood.** One line repeated 216,612×; now once per run, plus a test. The per-frame "ocean surface" line too.
- **Frame cap.** Rendering → Frame rate cap (Off/30/60/120/monitor), `--fps-cap`. Surf step rate = fps exactly.
  Default = monitor refresh (engine pacing is V-Sync; labelled viewer rule). Set 60 for game-speed surf.
- **Street piece table (DeepSeek job S1)** decoded from data: all 15 `.txt.bin` regenerate byte for byte from the `.txt`.
  Streets still not drawn — tile→texture/geometry (S3) is unknown.
- **Grass/plant depth pre-pass** (compiled `GrassNormalsDepth`/`PlantNormalsDepth`, then EQUAL colour). Works; the
  distance dissolve needs one engine value (cluster cell size, `0x141eba140`) — on DeepSeek's list.
- **Missing ocean patches** (dry-cull used the navigation mask) — fixed earlier, off by default.
- **"gated" / "UNEVENTERRAIN not drawn"** were inspector label bugs; no geometry was lost. LOD4 "not decoded" = file not shipped.

## Inspector (Object Info) — new, not yet tried by you live
Parts of this placement (drawn/culled/LOD per part, shader, textures), Nearby (click to jump), Placement ledger,
Ground, Particle streams, Asset identity + all assets.xml Values, focus / isolate (debug view) / open .cfg, copy report.

## Open / waiting
- Coast white surf lines: need a game capture of the same island to compare spray (you start the game).
- DeepSeek jobs: motion (`DEEPSEEK-DECODE-JOBS-MOTION-2026-11-27.md`), streets S2–S6, cluster-cell value.
- Plant fade, skeleton/clips + thumbnail in the inspector, all-island gate on today's changes.
- Note for DeepSeek: his "game is D3D11 only" claim is likely wrong (DX12 mode, d3d12 loaded dynamically).
