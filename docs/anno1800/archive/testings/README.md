# Archived testings — the uncited 2026-11-02…06 reports

Game: 1800        Topic: archive
Status: historical
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

This folder holds the 30 agent investigation reports that no live doc cites. They were moved out of
`Testings Anno 1800\` (now `docs\reference\testings\`) unchanged, for provenance: the evidence in
them is superseded by the shipped readers, the decompiled function bodies in the cited reports, and
the `docs\` pages that cite those.

## What is in `docs\reference\testings\`

The reports still cited as evidence — by `docs\`, `src\` or each other — live in
`docs\reference\testings\` with their `.txt`/`.png` companions:

- `RD3D-SHADOW-WATER.md`, `RD3D-RTT-DEFINITIONS.md` — `docs\anno1800\engine\ENGINE-WATER.md`
- `TERRAIN-MATERIAL-SET.md` — `docs\anno1800\preview\ANNO1800-PREVIEW-DECOMPILED.md`, `docs\anno1800\audit\HARDCODE-SEQUENCE.md`
- `RD3D-TARGETS.md` — `docs\anno1800\engine\ENGINE-WATER.md`, `docs\anno1800\engine\ENGINE-ATMOSPHERE-IMPL.md`
- `RD3D-PASSBIND.md` — `docs\anno1800\engine\ENGINE-PROP-SHADING.md`, `docs\anno1800\engine\ENGINE-ATMOSPHERE-IMPL.md`
- `AGENT-LIGHT.md` — `docs\anno1800\tools\RUNTIME-CAPTURE.md`
- `APPDATA-FINDINGS.md` — `docs\anno1800\engine\ENGINE-WATER.md`, `docs\audit\DOC-AUDIT-REPORT.md`
- `RD3D-SHADERS.md`
- `RUNTIME-LOG.md` — `docs\anno1800\engine\ENGINE-RENDERER.md`
- `RD3D-RENDER-MAP.md` — `docs\anno1800\engine\ENGINE-RENDERER.md`
- `HEIGHT-PAGE-PROOF.md` — `docs\anno1800\preview\ANNO1800-PREVIEW-DECOMPILED.md`, `docs\anno1800\audit\PROJECT-AUDIT-SEQUENCE.md`
- `AGENT-MATSHADER.md` — `docs\anno1800\engine\ENGINE-PROP-SHADING.md`
- `COVERAGE.md`
- `README.md`
- `RD3D-VTABLES.md` — `docs\anno1800\engine\ENGINE-RENDERER.md`
- `RD3D-DEVICE12.md` — `docs\anno1800\engine\ENGINE-ATMOSPHERE-IMPL.md`
- `RD3D-TEXTURES.md` — `docs\anno1800\island\TINT-COMPOSITION.md`
- `RD3D-FXO-SCHEMA.md`
- `RD3D-PSO-CACHE.md` — `docs\anno1800\engine\ENGINE-PROP-SHADING.md`
- `RD3D-RENDERERS.md`
- `RD3D-SESSION.md`
- `RD3D-SHADERMANAGER.md`
- `FILEIO-TRACE.md`
- `AUDIT-SHADERS.md` — `docs\anno1800\engine\SHADER-DEFINE-TABLE.md`
- `RENDER-IMPROVEMENTS.md` — `docs\anno1800\island\TINT-COMPOSITION.md`
- `AGENT-CODEC.md` — `docs\anno1800\engine\ENGINE-WATER.md`
- `ANNOTOOL.md`
- `VISUAL-TEST.md` — `docs\anno1800\readers\READER-DDS.md`

`RD3D-TERRAIN.md` and its companion `RD3D-TERRAIN-DECOMPILED.txt` also stay. The `.txt` is cited by
three `src` files (`TerrainHeightPages.cs`, `TerrainHeader.cs`, `CoarseHeightSampler.cs`), so it
cannot move without breaking those citations.

## Notes for whoever rewrites the references

- Every `.txt` decompilation companion and every `.png` stayed in `docs\reference\testings\`, including
  the companions of reports moved here (`RD3D-ANIMATION-DECOMPILED.txt`,
  `RD3D-CONFIG-KEYS-DECOMPILED.txt`, `RD3D-TERRAIN-BAKE-DECOMPILED.txt`). A few of the moved
  reports describe their companion as being in the "same directory" — that is now false and stays
  false until either the report or the companion moves.
- `index-verify.md` was moved here; `docs\anno1800\reference\testings\COVERAGE.md` now names it at this new path
  (`docs\anno1800\archive\testings\index-verify.md`), so that reference is updated, not broken.
- `VISUAL-TEST.md` appears both in the set moved here and in the cited set above; it stayed because
  `docs\anno1800\readers\READER-DDS.md` cites it.
