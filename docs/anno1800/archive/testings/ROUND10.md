# Round 10 — props, camera, window, culling

Game: 1800        Topic: archive
Status: historical
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

**Props now draw.** `PropScene` walks `PropGrid/FileNames -> .prp -> MeshFileName -> _lod0.rdm` and
resolves each `.prp` diffuse (`<stem>_0.dds`). Verified on `moderate_3rdparty06_01`: 99 descriptors,
99 `.rdm` meshes, 1,848 instances, 99/99 diffuse textures, 93,426 unique vertices / 88,873 triangles
(instance-weighted 1,495,130 / 1,169,108). `--dump-props` prints the chain without rendering.

**Prop pass.** One vertex/index buffer per unique mesh (position f32x3, normal f32x3, uv f32x2 = 32 B),
one SRV heap for the diffuse set, a 48-dword root constant block (view-projection, world, diffuse
colour + `cAlphaRef`, light, ambient/diffuse). `cAlphaRef` is carried in `diffuseColor.w` and used as
the cutout test; `DOUBLE_SIDED` selects a `CullNone` pipeline, otherwise `CullBack`. Each instance is
transformed by `T*R*S` and frustum-culled by its world-space bounding sphere.

**Camera.** `OrbitCamera` now has damped orbit (left drag), view-plane pan (right/middle drag), wheel
zoom, WASD/arrows, Q/E zoom, R reset, and near/far derived from the distance and scene radius.

**Window.** Dark DWM chrome + rounded corners, resizable (`WM_SIZE` -> `ResizeBuffers`), F11
fullscreen, V vsync toggle, and a live `fps / distance / props` title.

**Tint.** The raw multiply is gone. `psTerrain [01]` decodes the tint page as signed chroma
(`Cr = ss(2R-1)`, `Cb = ss(2B-1)`, `Y = G`, `gain = 2*max(Y+0.701Cb, Y-0.172Cr-0.357Cb, Y+0.886Cr, 0)`)
and the viewer applies that gain; `(128,128,128)` is neutral. See `docs/anno1800/island/TINT-COMPOSITION.md`.

**Culling.** Terrain chunks and prop instances are both sphere-tested against the six world-space
frustum planes extracted from the row-vector view-projection matrix. From the default framing the
whole island is visible (1,848 drawn, 0 culled); a closer view culls the off-screen set.
