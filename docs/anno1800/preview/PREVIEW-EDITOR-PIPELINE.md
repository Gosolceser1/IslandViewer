# The editor/render pipeline of `Anno1800IslandEditorPreview`

Game: 1800        Topic: preview
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Audit of the **interactive 3D view** in the shipped reference tool: what it draws, in what order,
to which target, with which shader and which constant, and which of those values is a preview
choice rather than a shipped game value.

**Evidence basis.** Every statement below is read from the shipped bytecode, disassembled with the
repo's dumper:

```
py -3.14 C:\Users\vadim\AppData\Local\Temp\opencode\pydecomp\dump314.py <file.pyc> <out.txt>
```

Dumps live in `C:\Users\vadim\AppData\Local\Temp\opencode\pydecomp\dis\` and are cited as
`<dump file>:<line>` (the dump's own line, not the Python line). Where a Python source line is
given it is the `firstline` / line-column number the disassembler prints next to the instruction,
i.e. `desktoprender.py:682`. The `.pyc` originals are under
`...\PYZ.pyz_extracted\anno2070_to_117\`.

**Scope.** `editor.desktop.desktoprender` (the renderer), `editor.desktop.desktopview` (window,
camera use, overlays, gizmo), `editor.desktop.desktopcamera` (orbit camera + `ground_hit`),
`editor.desktop.desktopshaders` (GLSL), `editor.desktop.desktopgeometry` (terrain/ribbon/lake/pin),
`editor.desktop.desktopmodels` (model library, banner cards), `editor.desktop.desktopeditor` (the
look switches), `editor.editsession` (the document the renderer consumes), `islands.gamelook` (the
game look), `editor.islandeditor` (the shipped data the renderer asks for).

Out of scope: the offline 2D preview writer `islands.islandview.render_all` (covered by
`docs/anno1800/preview/ANNO1800-PREVIEW-DECOMPILED.md`) and the Qt panels (`ui`, `desktopribbon`, `desktopicons`),
which are shell, not pipeline.

**Marking.** *derived* = arithmetic consequence of the bytecode. *inferred* = the bytecode shows the
mechanism but not the intent. Nothing here is a value typed in "because it looks right"; §6
separates the values that have a shipped source from the ones that do not, and §6.8 maps that
separation onto the project's no-hardcoded-content rule — this document is meant to serve as the
literal inventory that rule requires before a port.

---

## 0. One renderer, three looks

`Renderer.render(fbo, size, camera, opts, scale=1.0, overlays=())`
(`desktoprender.dis.txt:7793`, `desktoprender.py:682`, defaults `(1.0, ())` at
`desktoprender.dis.txt:1303-1310`) is the only frame function. It is driven by
`ViewOptions` (`desktoprender.dis.txt:483-557`):

| field | default | meaning |
|---|---|---|
| `layers` | `dict.fromkeys(LAYERS, True)` | per-layer visibility, keys `('objects','markers','props','grass','forest','water')` (`:128-129`, `:560-578`) |
| `shadows` | `True` (`:513-515`) | run `_shadow_pass` |
| `game_terrain` | `False` (`:520-526`) | rebuild the mesh from the island's height pages |
| `game_ground` | `False` (`:527-533`) | `groundMode = 2`, the game's bake |
| `game_light` | `False` (`:534-540`) | the game's sun/sky/grade (`islands.gamelook`) |
| `game_water` | `False` (`:541-547`) | the game's water model |
| `look2070` | `False` (`:548-554`) | Anno 2070's sun/sky/water/finish |

The five switches are the GUI's `LOOKS` list, in this order, with these tooltips
(`desktopeditor.dis.txt:151`):

```
game_terrain  "the ground as the game draws it near the camera: rebuilt from the island's height pages (saved island)"
game_ground   "the ground's colours by the game's bake: each material over the ones before it (saved island)"
game_light    "the game's light and colour grade for a Roman day"
game_water    "the game's water model: absorption over the depth below, scattering, the sky's reflection"
look2070      "islands edited for 2070: drawn as Anno 2070 draws them"
```

`look2070` and `game_light` are mutually exclusive: enabling either clears the other
(`desktopeditor.dis.txt:7241-7267`). `look2070` is enabled only for an island whose
`island['mode'] == '2070'` and which is not a `game` island (`desktopeditor.dis.txt:6915-6936`).

`desktopview.IslandView3D.load` forces **all four** `game_*` options to `False` when
`bool(session.island.get('game')) or session.mode2070` is true
(`desktopview.dis.txt:2624-2660`). So a 2070 island and a "game" island start on the editor's own
terrain/ground/light/water, and the user turns the game looks on by hand.

`desktopview` also passes `scale = min(1.0, 1.5 / devicePixelRatioF())`
(`desktopview.dis.txt:3630-3635`): on a 2× display the scene is rendered at 0.75 of the widget's
device pixels and upscaled by the final pass. That is the "GPU load" knob, and it is a preview
choice.

---

## 1. Frame and pass order

`Renderer.render`, bytecode order (`desktoprender.dis.txt:7802-8596`):

| # | line | action | target |
|---|---|---|---|
| 0 | 688 | `change = self._take_pending()` | — |
| 1 | 691-696 | optional `game_heights` from `editor.game_heights()` (bytes → `<f4` `[w,w]`) | — |
| 2 | 697 | `_update_terrain(change.heights, game_heights)` — rewrites only the changed rows | terrain VBO |
| 3 | 698 | `_sync_batches(change)` | instance VBOs |
| 4 | 699 | `_sync_ground(change, opts)` | ground texture arrays |
| 5 | 700 | `lt = self.light(opts)` | — |
| 6 | 701-702 | `w,h = max(1,int(size[0]*scale)), max(1,int(size[1]*scale))`; `t = _targets(w,h)` | — |
| 7 | 703-705 | `view, eye = camera.view(), camera.eye()`, `view_proj = camera.proj(size[0]/max(1,size[1])) @ view`, `distance = camera.distance` | — |
| 8 | 706 | `shadow = _shadow_pass(target, distance, lt, opts)` if `opts.shadows` | **2048² depth texture** |
| 9 | 707-709 | bind `t['msaa']`, viewport `(0,0,w,h)`, `clear(0,0,0,1, depth=1.0)` | **MSAA f2 colour + depth** |
| 10 | 711 | `disable(DEPTH_TEST)` | |
| 11 | 712-717 | sky: `invViewProj = inv(view_proj)`, `skyMode/zenith/horizon/fallOff`, fullscreen triangle | MSAA |
| 12 | 718-719 | `enable(DEPTH_TEST)`, `disable(CULL_FACE)` | |
| 13 | 721-725 | terrain: `viewProj`, `_set_light(..., lt.get('envGround',1.0))`, `_bind_ground`, `terrain_vao.render()` | MSAA |
| 14 | 727-738 | per batch, per part: opaque parts via `_draw_part`; `WATER_SHADER` parts deferred to `translucent`; `grass` skipped when `distance > GRASS_FAR` | MSAA |
| 15 | 739-746 | `_dots_vao()` placeholders for batches with no parts yet, `POINTS`, `PROGRAM_POINT_SIZE` | MSAA |
| 16 | 748-753 | water: `_water()['bed']` with the `flat` program, then `_draw_water(...)` | MSAA |
| 17 | 754-758 | `BLEND` on, `SRC_ALPHA/ONE_MINUS_SRC_ALPHA`, `depth_mask=False`, draw the deferred translucent parts | MSAA |
| 18 | 759-760 | `depth_mask=True`, `disable(BLEND)` | |
| 19 | 762 | `copy_framebuffer(t['resolve'], t['msaa'])` | **resolve f2 texture** |
| 20 | 763-765 | `fbo.use()`, viewport `(0,0,size)`, `disable(DEPTH_TEST)` | **caller's FBO** |
| 21 | 766-779 | `final`: bind `t['resolved']` to unit 0, `finish/exposure/mood/hasLut/lut`, fullscreen triangle | caller's FBO |
| 22 | 780 | `draw_overlays(view_proj, overlays)` | caller's FBO |

The caller's FBO is the Qt default framebuffer
(`desktopview.dis.txt:3544-3550`: `ctx.detect_framebuffer(self.defaultFramebufferObject())`), so
the final pass and the overlays land on the widget.

Targets, from `_targets` (`desktoprender.dis.txt:7229-7355`):

| key | object | format |
|---|---|---|
| `color` | renderbuffer `(w,h)`, samples = `min(4, ctx.max_samples)` | `'f2'` (half float), multisampled |
| `depth` | renderbuffer `(w,h)` | depth, same sample count |
| `resolved` | texture `(w,h)` | `'f2'`, filter `(9729,9729)` = `GL_LINEAR` |
| `msaa` | framebuffer `[color] + depth` | — |
| `resolve` | framebuffer `[resolved]` | — |

The scene target is **linear half-float**; the final pass does the only gamma encode
(`srgb()` in `FINAL_FS`, `desktopshaders.dis.txt:109`).

There is **no** AO, bloom, FXAA/TAA, DoF or SSR pass. Scan: case-insensitive regex
`ssao|bloom|fxaa|taa|motion|dof|depth_of_field|ssr` over the complete dumps of
`editor__desktop__desktoprender.dis.txt` (11,126 lines), `editor__desktop__desktopshaders.dis.txt`
and `editor__desktop__desktopview.dis.txt` returns **zero** matches. The only anti-aliasing is the
4× MSAA resolve; the only post is `FINAL_FS`.

`CULL_FACE` is disabled at step 12 (`:8085-8090`) and **never re-enabled** anywhere in `render` —
the only other `enable` calls in the function are `DEPTH_TEST` (`:8078-8083`),
`PROGRAM_POINT_SIZE` (`:8302-8307`) and `BLEND` (`:8381-8386`). The scene is therefore drawn with
no back-face culling; `MODEL_FS` flips the normal toward the eye
(`if (dot(n, eye - vWorld) < 0.0) n = -n`, comment: "the mirror turns every winding round").

---

## 2. What is in the scene, and how each part is drawn

### 2.1 Terrain

Geometry is built by `desktopgeometry.terrain_vertices(heights, step, rows=None)`
(`desktopgeometry.dis.txt:107-304`):

* `size = (w-1) * step`; positions are `(size - i*step, h, j*step)` (`:277-296`) — **x mirrored**,
  y up, z along the island's rows.
* normals from `np.gradient(part, step)` → `normalize(stack(dx, 1, -dz))` (`:249-275`).
* indices from `terrain_indices(w)` (`:332`), a fixed `w×w` grid.

The grid is the island's own heightmap: `w = island['width']`, `step = 1/island['samples_per_tile']`
(`editsession.dis.txt:2208-2235`). `IslandEditor.island` normally exports `samples_per_tile = 2`,
and halves the grid to `1` when `(hm.shape[0]-1)//2 > FINE_TERRAIN_MAX` (`= 512`,
`islandeditor.dis.txt:121-127`, `:3536-3551`). So a sample is 0.5 world units (a tile is 1 world
unit) on islands up to 512 tiles, 1.0 above. Heights are the heightmap ints divided by
`HEIGHT_UNITS = 4.0` (`islandgrid.dis.txt:41-46`, `islandeditor.dis.txt:3520`).

The mesh is uploaded once (`_upload_terrain`, `:3091-3181`) into a dynamic VBO and afterwards only
the row range of the changed box is rewritten (`_update_terrain`, `:3297-3319`, byte offset
`j0 * width * 24` = 6 floats/vertex).

Shading is `TERRAIN_FS` (`desktopshaders.dis.txt:38`), whose four `groundMode` arms are:

| `groundMode` | selected when | model |
|---|---|---|
| 0 | no ground data ready | the baked image (`editor.albedo_png()`), else a hardcoded green/brown gradient |
| 1 | editor weights ready (default) | sum of `weights[k] * pow(diffuse[k], 2.2)`, normalised by `sum`, coverage `clamp(sum*4,0,1)` |
| 2 | `opts.game_ground` and ground `coverage` present | 117's bake: each material over the previous, from `vec3(0.2)`, sharpened by `sharp[k]` |
| 3 | `opts.look2070` and ground `alpha2070` present | 2070's chunk layers: per chunk up to 24 slots, `5*(a-1) + 6*coverage`, blended in gamma |

Selection order: `_bind_ground` (`desktoprender.dis.txt:8887-8930`) sets 0, then 1 if `ready`, then
3 if `look2070` and `alpha2070` is not None, then 2 if `game_ground` and `coverage` is not None.

Ground textures: the diffuse and normal arrays are `size × size × materials`, with
`size = min(GROUND_TEXTURE_MAX = 1024, largest diffuse width of the first four materials)`, floor
`256` (`_texture_size`, `:2893-2934`; `texture_array(size,size,len(ids))` at `:4919-4945`). The
**editor's weight array** is a separate `texture_array(n, n, materials)` where `n` is the width of
the editor's ground map (`:4952-4962`), and the weights come in as `uint8 [n,n,materials]`
(`_ground_info`, `:2581-2599`). Both are sampled with `g / islandSize`, so their texel grids are
independent of the island's tile count. Default fill when a material has no texture: diffuse
`(128,128,128)`, normal `(128,128,255)` (`_layer_pixels`, `:2708-2772`). Material
`repetition` defaults to `4.0` and `sharpness` to `1.0` (`_bind_ground`, `:9092`, and
`:9154-9200`).

### 2.2 Water

`_water()` (`:5750-6121`) builds, once:

* a **sea quad** spanning `-6*size … 7*size` on both x and z (`:5773-5803`) — i.e. 6 island-widths
  of sea beyond the island on the −x/−z side and 7 on the +x/+z side;
* a **bed** quad at `y = min(session.base_heights) - 0.5`, coloured `DEEP = (0.004, 0.018, 0.03)`
  (`:6042-6085`, `:164-165`);
* per-spline meshes: rivers via `ribbon(points, widths)`, lakes via `triangulate` (ear clipping)
  at the lake's own `y` (`:5829-5977`).

Two water models:

* **editor water** (`_draw_water_plain`, `:10204-10330`): `WATER_PLAIN_FS` — a flat normal, a Blinn
  term `pow(max(dot(n,h),0),120)*2.0` scaled by `sunColor*0.2`, fresnel `pow(1-dot(n,v),4)`, then
  `mix(c, fogColor, envLight*(0.3+1.6*fres))` as the sky reflection, `alpha = mix(opacity,1,fres*0.5)`.
  Sea colour `srgb_hex(0x1f5f80)` = linear `(0.0097,0.1139,0.2195)`, opacity `0.78`; rivers/lakes
  `srgb_hex(0x357fa3)` = `(0.0316,0.2158,0.3736)`, opacity `0.82` (`:10269-10309`).
* **game water** (`_draw_water_game`, `:10376-10617`): `WATER_GAME_FS`, two passes per surface,
  `pass_ = 0` with blend `(DST_COLOR, ZERO)` (transmittance × what is below) then `pass_ = 1` with
  `(ONE, ONE)` (add the in-scatter and reflection), `depth_mask = False` throughout (`:10491-10541`).
  Sea first, then rivers and lakes. Rivers and lakes go through `_inner_once` (`:11278-11404`): a
  depth-only pass with `color_mask = (F,F,F,F)`, then the colour pass with `depth_func = '=='` and
  `depth_mask = False`, so each pixel gets only the nearest surface — the docstring records why:
  "two see-through surfaces doubled into a light band (2026-10-16)".

The game water's constants come from `_water_look(editor)` → `(editor.water_infos(),
gamelook.water(editor.files))` (`:12385-12412`): the island's rd3d `WaterInfos` map and the
`<Water>` block of `data/base/config/engine/ambientsettings/amb_roman_01.xml`. `_water_kind`
(`:11027-11248`) maps `kind` → `0 ocean, 1 river, 2 lake` and binds that surface's colours,
absorption, shallow/view depths, `fade`, `waveAmp` and `kind`; rivers and lakes use the module
constants `RIVER`/`LAKE` instead of the ocean block (`gamelook.dis.txt:101-145`, `:769-776`). For
the ocean (`w` is `None`) `fade = 0.1` (`:11220-11232`); `waveAmp` is `0.12 / 0.06 / 0.03` for
ocean/river/lake (`:11234-11246`).

`_water_frame` (`:10661-10898`) feeds the depth map (`tHeight` from `_heights_texture`, a single
channel `f4` texture of the current heights), `heightW = heights.shape[0]`, `heightStep =
session.step`, `islandSize = self.size`, `time = now`, the `WaterInfos` map as `tInfo`, `sunDir`,
`sunLight = sunColor * pi` (`:971`), `eye`, and the sky pair. When `lt['finish'] == 1` it reuses
`lt['sky'][1:3]`; otherwise it writes `(0.13,0.33,0.77)` / `(1.26,2.31,2.83)` (`:10856-10896`) —
byte-identical to `gamelook.SKY_ZENITH` / `SKY_HORIZON` (`gamelook.dis.txt:56-60`), i.e. the same
two literals duplicated in two modules.

The depth used by the water shader is `vWorld.y - tHeight(anno)`, with `anno = (islandSize - x, z)`
(`WATER_GAME_FS`, `desktopshaders.dis.txt:103`).

### 2.3 Props, objects, trees, grass, markers — one instanced path

Everything that is a model is a `Batch` keyed `(layer, model)`. The layer comes from the entry kind
(`editsession._layer`, `editsession.dis.txt:2699-2719`):

```
marker        -> 'markers'
object        -> 'objects'
tree          -> 'forest'
anything else -> 'props'
```

`EditSession.finish_loading` moves any `props` batch with more than `GRASS_LIMIT = 200` instances
to the `grass` layer (`editsession.dis.txt:3083-3147`, constant at `:89-90`), "no shadows, hidden
from afar".

`_draw_part` (`desktoprender.dis.txt:9380-9879`) binds one program per part:

* `BANNER_SHADER` (`= 28`, `desktopmodels.dis.txt:59-61`) → program `banner` (`BANNER_VS` +
  `MODEL_FS`);
* otherwise (`WATER_SHADER = 7`, `desktopmodels.dis.txt:62`, or any other id) → program `model`
  (`MODEL_VS` + `MODEL_FS`).

Per part it sets `viewProj`, `view` (banner only), `part` matrix, light (water parts pass
`shadow = None`, `:9457-9468`), `diffuseTex`/`textured`, `normalTex`/`hasNormal`, `tint`,
`emissive`, `kind`, `flip`/`flipTiling`, `uvOffset`, then one instanced `render(instances=b.count)`.

`kind` is `1` for water-shader parts, `2` for banners, `0` otherwise (`:9710-9726`). In
`MODEL_FS` (`desktopshaders.dis.txt:57`):

* cut-out `discard` when `base.a < 0.35` (except `kind == 1`);
* `kind == 2` blends the normal 70/30 toward the eye ("the crown's outside");
* `kind == 1` takes `shade = 1.0` (no shadow), adds `vec3(0.04)`, and outputs
  `alpha = base.a * opacity`;
* normal maps are flipped in y ("Anno's normal maps are DirectX-style (green down)").

Untextured, unmarked, non-banner, non-water parts get `tint = (0.6, 0.6, 0.6)` (`:9596`).
Water parts get `tint = srgb_hex(0xa9d8ee)` unless the diffuse name contains one of
`('white','foam','splash','spray','mist')`, in which case `(1,1,1)`; `opacity` is `0.95` in the
white case and `0.8` otherwise (`:9604-9664`). Banner cards are darkened by
`BANNER_ALBEDO = 0.55` applied to the vertex colours (`desktopmodels.dis.txt:22`, `:2725-2760`).

`uvOffset` scrolls water parts: `speed = max(0.05, p.get('flow') or 0.25)`,
`uvOffset = (0, speed*now % 1)` (`:9826-9853`). Flipbook parts (`p['flipbook']`) pick the cell
`int(now / max(0.01, duration)) % max(1, frames)` (`:9751-9790`).

**Markers** are an editor-only mesh: `pin_mesh()` is a 12-segment cone plus a ball
(`desktopgeometry.dis.txt:1178-1337`): cone radius `0.45` from `y = -0.28` to `1.6`, ball radius
`0.55` at `1.9`. The part is `shader 8`, colour `MARKER_COLORS.get(name, 0xffffff)`, `emissive
0.35`, box `(-0.55, 0, -0.55) … (0.55, 2.45, 0.55)` (`desktoprender.dis.txt:3705-3756`).

**Placeholder dots**: for a batch whose model is still loading (`parts` is `None`), `_dots_vao`
draws a single `POINTS` vertex per instance at `(size - x, y + 0.3, z)` in `(0.95,0.95,0.95)`
(`:4642-4655`), point size `max(2, min(8, 1500/max(distance,1))) * scale`, `alpha 1.0`, `gain 0.8`
(`:8271-8300`).

### 2.4 Grass

Grass is not a separate pass. It is the `grass` layer of instanced models (§2.3), and the only
thing that makes it "grass" is the distance cut: `far_grass = distance > GRASS_FAR` (`= 220.0`,
`:167-168`, `:8148-8151`), which skips every `grass` batch in `render` (`:8181-8194`). The shadow
pass skips `grass` and `markers` unconditionally (`:7531-7550`).

### 2.5 Coast

There is **no coast pass and no coast shader**. The complete shader-name tuple is
`('LIGHT','PERTURB','TERRAIN_VS','TERRAIN_FS','MODEL_VS','MODEL_FS','BANNER_VS','DEPTH_FS',
'PICK_FS','pick_vs','FLAT_VS','FLAT_FS','SKY_VS','SKY_FS','WATER_PLAIN_FS','WATER_VS',
'WATER_GAME_FS','FINAL_VS','FINAL_FS','OVERLAY_VS','OVERLAY_FS')`
(`desktopshaders.dis.txt:11`, stores at `:20-115`). The coastline is the terrain mesh plus the
beach materials in `TERRAIN_FS`, and the sea/land boundary is the water plane against the terrain
depth (`WATER_GAME_FS` `kind == 0` uses the `WaterInfos` beach byte:
`kf = clamp(depthY * (2.0 + min(30.0, 20*info.r*info.r + 20*(1-info.b))), 0, 1)`,
`desktopshaders.dis.txt:103`).

### 2.6 Sky

`SKY_FS` (`desktopshaders.dis.txt:85`) reconstructs the ray from `invViewProj` and takes
`el = asin(d.y)/1.5707963`, then:

| `skyMode` | formula | source |
|---|---|---|
| 0 | three-stop gradient of `(0.239,0.463,0.722) → (0.725,0.827,0.890)` at `v = 0.5 - el/2`, break at `v = 0.47`, then `(0.812,0.867,0.902)` | the editor's web page |
| 1 | `horizon + (zenith-horizon)*pow(1-el, 3.0)` | the game's HDR sky, fall-off fixed at `3.0` |
| 2 | same with `fallOff = LOOK2070['fall_off'] = 9.792` | 2070 |

Drawn as a fullscreen triangle (`SKY_VS`, `gl_VertexID`) with `DEPTH_TEST` off, before the terrain.

### 2.7 Overlays and gizmos

`draw_overlays` (`:11440-11587`) takes `[(mode, vertices)]` with `mode ∈ {lines, points, triangles}`
and vertices `[n,7]` = `pos(3) + rgba(4)`; `OVERLAY_VS`/`OVERLAY_FS` are pass-through. It sets
`pointSize = 9.0` (`:11479-11483`), enables `BLEND` and `PROGRAM_POINT_SIZE`,
`SRC_ALPHA/ONE_MINUS_SRC_ALPHA`, **disables `DEPTH_TEST`**, and draws after the final pass, so
every overlay is on top of the finished frame — no depth occlusion.

The overlay list is built by `IslandView3D.overlays` (`desktopview.dis.txt:4723-4973`), in this
order:

1. brush ring, if `tool in BRUSHES` and `cursor_hit`: 65 samples, radius `brush['radius']`,
   `y = height_at + 0.2`, colour `(1, 0.82, 0.25, 1)` (`:4762-4863`);
2. selection box, if `selected` is shown and `tool == 'select'`: 12 edges of the batch box,
   colour `(1, 0.85, 0.25, 1)` (`:4882-4888`, `_selection_box` `:5160-5215`);
3. water network, if `tool == 'water'` and `session.water_net`: river centre lines, river width
   edges and one point per lake centre (`_water_overlay`, `:5262`);
4. gizmo lines and points (`Gizmo.lines/points`);
5. check results (`_check_overlays`, `:5776`).

`Gizmo` (`desktopview.dis.txt:1070-1744`) is three axes + a ground plane for `translate`, rings for
`rotate`, three axes for `scale`. `COLORS = {0: (0.95,0.30,0.30,1), 1: (0.40,0.90,0.30,1),
2: (0.35,0.55,1.0,1)}`, hot handle `(1, 0.85, 0.25, 1)`, unknown `(1,1,1,1)`
(`:1090-1097`, `:1551-1564`, `:1707-1721`). Handle length is `norm(camera.eye() - center) * 0.15`
(`:6497-6511`), so the gizmo keeps a constant screen size.

Overlay colours, from the bytecode:

| overlay | colour | evidence |
|---|---|---|
| brush ring | `(1, 0.82, 0.25, 1)` | `desktopview.dis.txt:4833-4840` |
| selection box | `(1, 0.85, 0.25, 1)` | `:5187-5192` |
| river centre line | `(0.5, 0.83, 1, 0.9)` | `_water_overlay`, `desktopview.dis.txt:5316-5341` |
| river width edge | `(0.5, 0.83, 1, 0.45)` | `:5358-5385` |
| river selected (points and edges) | `(1, 0.82, 0.25, 1)` | `:5425-5432`, `:5457-5464` |
| lake centre point | `(1, 0.62, 0.11, 1)`, selected `(1, 0.82, 0.25, 1)` | `:5531-5539` |
| check ok | `(0.3, 0.9, 0.3, 0.9)` | `:5779` |
| check bad | `(1, 0.2, 0.2, 1)` | `:5779` |

**Picking** is a separate 1×1 render (`Renderer.pick`, `:11621-12075`): terrain first with
`color_mask = (F,F,F,F)` (depth only), then every instance drawn as `PICK_FS` = its 24-bit instance
number (`color = vec4((id&255), (id>>8)&255, (id>>16)&255, 255)/255`), read back with
`tex.read()`, decoded `r | g<<8 | b<<16`, then looked up in the `(base, batch)` table in reverse
(`:11997-12069`). The pixel's frustum is isolated with a zoom matrix (`:11693-11723`).

---

## 3. Lighting, shadow, ambient, fog, post

### 3.1 `light(opts)` — three presets

`Renderer.light` (`:6255-6679`) returns one dict. It is the single source of every light value.

**2070 look** (`opts.look2070`, `:6293-6421`), from the module constant `LOOK2070`
(`:187-209`):

```python
LOOK2070 = {'sun': (1.507, 1.235, 1.021), 'ambient': (0.612, 0.772, 0.788),
            'elevation': 47.9, 'zenith': (0.246, 0.464, 0.594),
            'horizon': (0.672, 1.301, 1.483), 'fall_off': 9.792,
            'mood': (0.877, 0.867, 0.819, 0.2)}
```

→ `sunDir = (flat.x*cos(el), sin(el), flat.z*cos(el))` with
`flat = normalize(SUN_EDITOR.x, 0, SUN_EDITOR.z)` and `el = radians(47.9)`; `sun = pow(LOOK2070['sun'], 2.2)`,
`amb = pow(LOOK2070['ambient'], 2.2)`, `sunColor = sun - amb` per channel (`:551-552`, genexpr at
`:6681-6706`; *derived:* `(2.1257, 1.0251, 0.4548)`), `flatAmbient = amb`; `ambientMode = 2` (flat
ambient); `sky = (2, zenith, horizon, 9.792)`; `fogColor = pow(horizon, 2.2)`; `finish = 2`;
`exposure = 1.0`.

**Game look** (`opts.game_light`, `:6423-6584`), from `islands.gamelook.look()`:

```python
SUN_ELEVATION = 58.0
SUN_DIFFUSE   = (4.45, 4.05, 3.47)
SKY_ZENITH    = (0.13, 0.33, 0.77)
SKY_HORIZON   = (1.26, 2.31, 2.83)
SKY_SH        = ((1.92, 2.573, 3.579), (-0.847, -0.274, 0.776), (0.05, 0.082, 0.127),
                 (0.018, 0.022, 0.041), (0.028, 0.042, 0.069), (0.047, 0.072, 0.119),
                 (0.18, 0.376, 0.517), (0.02, 0.024, 0.036), (0.252, 0.538, 0.75))
AMBIENT_FACTOR = 0.7
EXPOSURE       = 0.55
```
(`gamelook.dis.txt:50-69`.)

→ `sunDir` from the same `flat` and `radians(58.0)`, `sunColor = SUN_DIFFUSE` (no gamma
conversion), `ambientMode = 1` (nine SH coefficients), `sh = SKY_SH` with the **only** elements
gamma-corrected being indices `3, 4, 7` (`:6465-6500`, the `(3,4,7)` tuple at `:6466`), `shFactor =
AMBIENT_FACTOR`, `sky = (1, SKY_ZENITH, SKY_HORIZON, 3.0)`, `fogColor = SKY_HORIZON`, `finish = 1`,
`exposure = EXPOSURE`.

**Editor look** (default, `:6586-6667`):

```
sunDir      = tuple(SUN_EDITOR)            = normalize(120, 200, -80) = (0.486664, 0.811107, -0.324443)
sunColor    = srgb_hex(0xfff0d8) * 2.6/π   = (0.8276, 0.7243, 0.5744)   (genexpr :6745-6768)
ambientMode = 0
hemiSky     = srgb_hex(0xdfefff)           = (0.7445, 0.8671, 1.0)
hemiGround  = srgb_hex(0x4a4036)           = (0.0658, 0.0478, 0.0329)
envLight    = 0.4
envGround   = 0.35
sky         = (0, (0,0,0), (0,0,0), 1.0)
fogColor    = srgb_hex(0xb9d3e3)           = (0.4936, 0.6592, 0.7742)
finish      = 0
exposure    = 1.05
fog         = (size*1.6, size*4)
```

`srgb_hex` is `((c>>shift)&255)/255.0 ** 2.2` (`:343-376`) — a plain 2.2 power, not the piecewise
sRGB transfer; `lin` is `float(v) ** 2.2` (`:448-475`). *derived:* the editor sun sits at elevation
`asin(0.811107) = 54.20°` and azimuth `atan2(-0.324443, 0.486664) = -33.69°` in the xz plane.

### 3.2 Ambient model in `LIGHT`

`LIGHT` (`desktopshaders.dis.txt:20`), `ambientAt(n)`:

* `ambientMode == 1`: the nine-coefficient irradiance
  `sh[0]*0.886227 + sh[1]*1.023328*n.y + sh[2]*1.023328*n.z + sh[3]*1.023328*n.x +
  sh[4]*0.858086*n.x*n.y + sh[5]*0.858086*n.y*n.z + sh[6]*(0.743125*n.z*n.z - 0.247708) +
  sh[7]*0.858086*n.x*n.z + sh[8]*0.429043*(n.x*n.x - n.y*n.y)`, then `max(r,0)*shFactor/PI`
  (the comment names it "three.js's shGetIrradianceAt");
* `ambientMode == 2`: `flatAmbient`;
* else: `mix(hemiGround, hemiSky, 0.5+0.5*n.y) * 0.6 / PI + vec3(envLight)`.

`lit(albedo, n, world, shade) = albedo * (ambientAt(n) + sunColor * max(dot(n,sunDir),0) * shade)`.

`_set_light` (`:6807-7104`) writes `sunDir`, `sunColor`, `ambientMode`, `hemiSky`, `hemiGround`,
`envLight = lt.get('envLight', 0.0) * env` (the caller's `env` is `lt.get('envGround', 1.0)` for
the terrain, `1.0` elsewhere), `flatAmbient`, `shFactor`, `sh` (9×`f4`), `fogColor`,
`fogNear/fogFar`, `eye`, `shadowOn = shadow is not None`, `shadowMatrix` (identity when there is no
shadow), and binds the shadow map to unit 7 with sampler value 7.

Fog is `mix(c, fogColor, smoothstep(fogNear, fogFar, length(world - eye)))` (`LIGHT`), and
`fogNear/fogFar` default to `(size*1.6, size*4)` for **all three** looks (`:607-610`, `:6967-6981`)
— the editor look sets the same pair explicitly (`:6657-6664`).

### 3.3 Shadow pass

`_shadow_pass(view_target, distance, lt, opts)` (`:7385-7699`):

* one depth texture `SHADOW_SIZE = 2048`², `compare_func = '<='`, `repeat_x = repeat_y = False`,
  wrapped in a framebuffer once and reused (`:7400-7436`);
* `reach = min(400.0, max(40.0, distance*0.9))` (`:7438-7447`);
* `lview = look_at(target + sunDir*reach*2, target)`, `up` defaults to `(0,1,0)`
  (`:7467-7476`, `desktopcamera.dis.txt:289`);
* `matrix = ortho(half=reach, near=1.0, far=reach*4) @ lview` (`:7478-7487`;
  `ortho` is `diag(1/half, 1/half, -2/(far-near))`, `[2][3] = -(far+near)/(far-near)`,
  `desktopcamera.dis.txt:214-263`);
* draws every batch that is on, is not in `('grass','markers')`, and has parts; `WATER_SHADER`
  parts are skipped; `BANNER_SHADER` parts use `depth_banner`, everything else `depth_model`
  (`:7524-7687`);
* `DEPTH_TEST` on, `BLEND` off, `clear(depth=1.0)`.

The receiver side, `shadowAt(world, n)` in `LIGHT`: normal offset `n*0.04`, 3×3 PCF with
`p.z - 0.0008` bias, and a hard `return 1.0` outside the light frustum — one cascade, no split.
`shadowOn` is false for water-shader parts (`_draw_part` passes `None`), so water is lit but not
shadowed.

### 3.4 Post chain, tone mapping and exposure

One pass, `FINAL_FS` (`desktopshaders.dis.txt:109`), reading the resolved half-float frame and
writing sRGB-encoded 8-bit to the widget's FBO.

| `finish` | name | chain |
|---|---|---|
| 0 | editor | `c *= exposure/0.6`; ACES (Stephen Hill fit: `inM`, `rrt`, `outM`), clamp to `[0,1]`; then `srgb()` |
| 1 | game | `l = pq(TO2020 * c * 0.02)*(31/32) + 0.5/32` (PQ encode of the 2020-matrix colour); sample the grade cube (or pass `c` through when there is no cube); `c = max(that * exposure, 0)`; `lows(c)` per channel (`c < 0.1 ? 0.1*(c/0.1)^0.7 : c`); `acesGame` = Narkowicz ACES on `0.6*c`; then `srgb()` |
| 2 | 2070 | `x = min(c, 2.0)`; `F(x)/F(2)` with the Uncharted-2 curve `A=0.22, B=0.30, C=0.10, D=0.20, E=0.01, G=0.30`; then `clamp(mix(c, pow(mood.rgb,2.2), dot(c,1/3)*mood.a), 0, 1)`; then `srgb()` |

Exposure is `1.05` (editor), `0.55` (`gamelook.EXPOSURE`, game) and `1.0` (2070). *derived:* the
editor's `exposure/0.6` multiplies the linear frame by `1.75`.

The grade cube: `_lut()` (`:8599-8709`) asks `editor.grade_lut()` for `bytes`, builds a
`round((len/12) ** (1/3))`-edge `texture3d` of `f4`, `repeat` off, and returns `None` if the read
failed (then `hasLut` is false and the finish skips the cube — "no cube read yet: ungraded", the
comment in `FINAL_FS`). `editor.grade_lut()` (`islandeditor.dis.txt:4978-5059`) reads the EXR the
ambient names (`gamelook.lut_path` → `<LUTTexturePath>` in
`data/base/config/engine/ambientsettings/amb_roman_01.xml`), decodes it with `gamelook.read_lut`,
and caches the result as `grade_lut|amb_roman_01.bin` in the workspace ("Ubisoft's data: never in
the repository"). The cube is 32³ (`gamelook.dis.txt:47-48`).

---

## 4. Camera modes and fit-to-island

`desktopcamera.OrbitCamera` (`desktopcamera.dis.txt:441-543`):

| field | value | evidence |
|---|---|---|
| `MIN_DISTANCE` | `4.0` | `:461-462` |
| `PAN_NEAR` | `30.0` | `:464-465` |
| `yaw` | `radians(-135)` | `:597-610` |
| `pitch` | `radians(45)` | `:600-610` |
| `fov` | `radians(45)` | `:612-618` |
| `speed` | `1.0` | `:620-622` |

`eye = target + (cos(pitch)*sin(yaw), sin(pitch), cos(pitch)*cos(yaw)) * distance`
(`:661-697`). `view = look_at(eye, target)`.

`proj(aspect)` (`:777-810`): `far = max(4000.0, distance*8)`,
`near = max(0.1, distance/500)`, `perspective(fov, aspect, near, far)`.

`zoom(steps, towards=None)` (`:1081-1194`): `distance = min(5000, max(MIN_DISTANCE,
distance * 0.88 ** (steps*speed)))`; when zooming **in** and `before <= MIN_DISTANCE*1.25` the
pivot is also pushed `2.0` world units toward the eye (`:1127-1152`); when a `towards` point is
given the pivot is drawn toward it by `k = 1 - distance/before` (`:1164-1187`). The wheel feeds
`steps = angleDelta().y()/120` and passes the ground point under the cursor when `steps > 0`
(`desktopview.dis.txt:7470-7500`).

`turn(dx, dy)` and `pan(dx, dy)` are the drag handlers; `0.008` is the turn scale
(`desktopcamera.dis.txt:894`).

**Fit-to-island** is `IslandView3D.load` (`desktopview.dis.txt:2580-2608`):

```python
size = session.size
camera = OrbitCamera((size/2, max(0.0, float(np.median(session.heights))), size/2), size*1.1)
```

i.e. pivot at the island's centre at the **median** terrain height (clamped at 0), distance
`1.1 × island width in tiles`. With the 45° fov that frames the island with the horizon roughly at
the top edge. *derived:* at `size = 200`, `distance = 220`, the vertical half-extent at the pivot
is `2*220*tan(22.5°) = 182.3` world units.

The initial camera before an island is loaded is `OrbitCamera((0,0,0), 300)`
(`desktopview.dis.txt:2254-2259`).

Two other camera moves:

* `focus_on(entries)` (`:4426-4534`) — the "F" key: pivot `= (lo+hi)/2` where
  `lo = min(pts) - r`, `hi = max(pts) + r` and `r` is the batch radius (`_radius`, `:4639-4697`:
  `batch.radius`, else `4.0`, times the entry scale); `distance = max(8.0, norm(hi-lo)*1.2)`.
  It fits the **selection**, not the island.
* `go_to(x, z, distance, turn)` (`:4578-4611`) — the footer's "go to": `camera.look(view_point,
  distance, turn)`, and `look()` fixes the pitch at `atan2(0.6, hypot(0.4, 0.6)) = 39.762°` and the
  yaw at `atan2(0.4,0.6) + radians(yaw_deg) = 33.690° + yaw_deg` (`desktopcamera.dis.txt:1224-1284`).

There are no named camera modes (no top/oblique/perspective presets) and no animated transitions.
The "modes" are the drag states `('orbit', 'pan', 'brush', 'gizmo')`
(`desktopview.dis.txt:6905`, `:6931-6990`): left button orbits (or grabs a gizmo handle), middle
pans, right button paints with a brush tool and otherwise pans, arrows pan by `±40`, wheel zooms
(`:6746-6840`, `:7553-7700`).

`ground_hit` (`desktopcamera.dis.txt:1443-1658`) ray-marches the height grid to place the brush and
the ghost; it is the only place a screen ray meets the terrain.

---

## 5. Selection and editing overlays — what they are, and why they are not game content

The editor's selection and editing feedback is a **separate overlay path** (a `[n,7]` vertex list
drawn by `OVERLAY_VS/FS` after the final pass). It shares no shader, no material and no geometry
with the scene. What the game draws for the same situations is **not established by this
binary** — nothing here reads a game selection/outline resource — so the table records only what
the editor does and where each value comes from.

| editor overlay | mechanism | why it is editor-only |
|---|---|---|
| selection box | 12 world-space edges of the batch AABB, `(1,0.85,0.25,1)`, drawn in the overlay pass with depth test **off** | the box is the editor's own `Batch.box` = `bounds(parts, meshes)`, computed at load (`:3881-3913`); it is not a shipped visual |
| brush ring | 65-segment circle at `height_at + 0.2`, radius from `brush['radius']` | a tool cursor; the radius is the brush's, not a game value |
| gizmo | axes/rings/plane, length `0.15 × eye distance`, colours red/green/blue, hot yellow | an authoring widget |
| water network | river centre lines, river width edges and lake centre points, re-generated from the **edited** splines | a debug view of the editor's own network |
| check marks | green `(0.3,0.9,0.3,0.9)` / red `(1,0.2,0.2,1)` boxes, points and rings from `_check_overlays` | the editor's own validator (`fallcheck`, `slotcheck`) |
| marker pins | cone+ball mesh from `pin_mesh()`, `emissive 0.35`, colour by marker class | the eight classes (`PositionMarker`, `AudioSpots`, `Herd`, `Flock`, `DummySequenceAsset`, `StaticBlockingObject`, `FeedbackGridModifier`, `MapExitBlocker`) are editor annotations, and the pin is geometry the editor builds |
| placeholder dots | one grey point per unloaded instance | a loading state |
| ghost | a one-entry `Batch` with key `('ghost', cfg)` or `('markers', marker)`, drawn through the normal model path | placement preview |

Two consequences worth recording:

1. **Overlays never occlude.** `DEPTH_TEST` is disabled for the whole overlay pass
   (`:11503-11508`), so a brush ring behind a hill is drawn on top of it. That is a deliberate
   editor choice (visibility over correctness), and a viewer that copies it will look wrong in a
   game frame.
2. **The water tool does not draw the edited water into the scene.** `render`'s docstring says so
   explicitly: "The water surfaces are the saved island's: the water tool draws the edited network
   itself" (`desktoprender.dis.txt:7800`). Edited rivers/lakes appear only as overlay lines until
   the island is saved and reloaded.

---

## 6. Every hardcoded constant, and whether it is a preview choice

Verdict key: **preview** = typed in an editor module, no shipped file behind it; **shipped** = read
from the install or the island at run time; **inferred** = typed in *and* the module's own
docstring says it was derived by a model rather than measured.

### 6.1 Renderer (`desktoprender.py` module scope)

| constant | value | line | verdict |
|---|---|---|---|
| `LAYERS` | `('objects','markers','props','grass','forest','water')` | `:27` | preview |
| `MARKER_COLORS` | `PositionMarker 0xff4fa3`, `AudioSpots 0x4fd1ff`, `Herd 0xc58b3a`, `Flock 0x3a7dc5`, `DummySequenceAsset 0xc54fff`, `StaticBlockingObject 0xff5a36`, `FeedbackGridModifier 0xffd23f`, `MapExitBlocker 0x9a9a9a` | `:28-36` | preview |
| `GROUND_TEXTURE_MAX` | `1024` (floor `256`) | `:38`, `_texture_size:256` | preview |
| `SHADOW_SIZE` | `2048` | `:39` | preview |
| `DEEP` | `(0.004, 0.018, 0.03)` — the sea bed under the island | `:40` | preview |
| `GRASS_FAR` | `220.0` world units | `:41` | preview |
| `SUN_EDITOR` | `normalize(120, 200, -80)` = `(0.486664, 0.811107, -0.324443)` | `:42` | preview |
| `LOOK2070` | `sun (1.507,1.235,1.021)`, `ambient (0.612,0.772,0.788)`, `elevation 47.9`, `zenith (0.246,0.464,0.594)`, `horizon (0.672,1.301,1.483)`, `fall_off 9.792`, `mood (0.877,0.867,0.819,0.2)` — used as `sunColor = lin(sun) - lin(ambient)`, `flatAmbient = lin(ambient)` | `:43-50`, `:549-552` | preview — **source not established** (typed literals; nothing in the bytecode reads a 2070 file for them) |
| editor sun colour | `0xfff0d8`, used as `srgb_hex(c) * 2.6/π` | `light:579` | preview |
| editor `2.6/π` | `0.827606` | `light:579` genexpr `:6745-6768` | preview |
| editor hemi sky / ground | `0xdfefff` / `0x4a4036` | `:581-582` | preview |
| `envLight` / `envGround` | `0.4` / `0.35` | `:583-584` | preview |
| editor fog colour | `0xb9d3e3` | `:586` | preview |
| editor exposure | `1.05` | `:588` | preview |
| gamma helper | `pow(c, 2.2)` both ways | `desktoprender.py:56` / `:60` | approximation (not the sRGB curve) |

### 6.2 Frame and targets

| constant | value | line | verdict |
|---|---|---|---|
| MSAA samples | `min(4, ctx.max_samples)` | `:7280-7285` | preview |
| scene colour format | `'f2'`, `resolved` filter `(9729,9729)` | `:7287-7319` | preview |
| scene clear | `(0,0,0,1)`, depth `1.0` | `:7989-8007` | preview |
| empty-view clear (no session) | `(0.55, 0.7, 0.85, 1.0)` | `desktopview:3591-3594` | preview |
| render scale | `min(1.0, 1.5/dpr)` | `desktopview:3630-3635` | preview |
| overlay point size | `9.0` | `:11479-11483` | preview |
| dot point size | `max(2, min(8, 1500/max(distance,1))) * scale` | `:8271-8288` | preview |
| dot alpha / gain | `1.0` / `0.8` | `:8290-8300` | preview |
| dot offset / colour | `+0.3` y, `(0.95,0.95,0.95)` | `:4648-4655` | preview |

### 6.3 Shadow

| constant | value | line | verdict |
|---|---|---|---|
| `reach` | `min(400, max(40, distance*0.9))` | `:7438-7447` | preview |
| light position | `target + sunDir * reach * 2` | `:7467-7476` | preview |
| ortho near / far | `1.0` / `reach*4` | `:7478-7487` | preview |
| compare func | `'<='` | `:7413-7415` | preview |
| receiver bias | normal offset `0.04`, depth bias `0.0008`, 3×3 PCF | `desktopshaders:20` (`LIGHT.shadowAt`) | preview |
| excluded layers | `grass`, `markers`; water-shader parts | `:7531-7568` | preview |

### 6.4 Models and water

| constant | value | line | verdict |
|---|---|---|---|
| `BANNER_SHADER` / `WATER_SHADER` | `28` / `7` | `desktopmodels:59-62` | shipped (model-config shader ids) |
| `BANNER_ALBEDO` | `0.55` | `desktopmodels:65` | preview |
| `MAX_DEPTH` | `4` (nested configs) | `desktopmodels:68` | preview |
| cut-out alpha | `0.35` | `MODEL_FS` `:57` | preview |
| untextured model fallback | `(0.35,0.35,0.35)` in the shader; `(0.6,0.6,0.6)` tint in Python | `MODEL_FS`, `_draw_part:9596` | preview |
| water part tint / opacity | `0xa9d8ee`, `0.95` (white) / `0.8` | `:9643-9664` | preview |
| water part add | `vec3(0.04)`, `shade = 1.0` | `MODEL_FS` | preview |
| banner normal blend | `0.7` toward eye / `0.3` | `MODEL_FS` | preview |
| uv scroll | `max(0.05, flow or 0.25)`, `%1` | `:9826-9853` | preview |
| flipbook min duration | `0.01` s | `:9751-9760` | preview |
| marker shader / emissive | `8` / `0.35` | `:3712-3733` | preview |
| marker box | `(-0.55,0,-0.55) … (0.55,2.45,0.55)` | `:3738-3756` | preview |
| pin cone / ball | radius `0.45`, `y -0.28 … 1.6`, ball `0.55` at `1.9` | `desktopgeometry:1185-1295` | preview |
| sea quad | `-6*size … 7*size` | `:5773-5803` | preview |
| bed height | `min(base_heights) - 0.5` | `:6042-6051` | preview |
| plain sea colour / opacity | `0x1f5f80`, `0.78` | `:10269-10281` | preview |
| plain inner colour / opacity | `0x357fa3`, `0.82` | `:10297-10309` | preview |
| plain water spec | `pow(ndh,120)*2.0`, `*0.2`; fresnel `pow(1-ndv,4)`; sky `envLight*(0.3+1.6*fres)` | `WATER_PLAIN_FS:97` | preview |
| 2070 water `fade` default | `0.1` | `:11220-11232` | preview |
| 2070 water `waveAmp` | ocean `0.12`, river `0.06`, lake `0.03` | `:11234-11246` | preview |
| water sky fallback | `(0.13,0.33,0.77)` / `(1.26,2.31,2.83)` | `:10886-10896` | preview (duplicate of the game-look pair) |
| ground material defaults | `repetition 4.0`, `sharpness 1.0`, normal `(128,128,255)` | `_bind_ground:9092`, `_layer_pixels` | preview |

### 6.5 Camera

| constant | value | line | verdict |
|---|---|---|---|
| fov | `45°` | `desktopcamera:612-618` | preview |
| default yaw / pitch | `-135°` / `45°` | `:597-610` | preview |
| `MIN_DISTANCE` | `4.0` | `:461-462` | preview |
| `PAN_NEAR` | `30.0` | `:464-465` | preview |
| near / far | `max(0.1, distance/500)` / `max(4000, distance*8)` | `:788-808` | preview |
| zoom step / range | `0.88^steps`, `4 … 5000` | `:1096-1112` | preview |
| dolly-in | `+2.0` when `before <= MIN*1.25` | `:1119-1152` | preview |
| turn scale | `0.008` | `:894` | preview |
| arrow pan | `±40` world units per press | `desktopview:7676-7690` | preview |
| island fit | pivot `(size/2, max(0, median(heights)), size/2)`, distance `size*1.1` | `desktopview:2580-2608` | preview (geometry from the island, framing constant) |
| `focus_on` | `max(8.0, norm(hi-lo)*1.2)` | `desktopview:4512-4527` | preview |
| `go_to` pitch | `atan2(0.6, hypot(0.4,0.6)) = 39.762°`; yaw `atan2(0.4,0.6) = 33.690° + turn` | `desktopcamera:1254-1279` | preview |
| gizmo length | `0.15 × norm(eye - center)` | `desktopview:6497-6511` | preview |

### 6.6 Values that *are* shipped

| value | source |
|---|---|
| `heights` (float32, base64), `width`, `samples_per_tile`, `step = 1/spt` | the island file, via `IslandEditor.island` (`islandeditor.dis.txt:365-380`, `editsession.dis.txt:2208-2235`) |
| `base_heights`, `D` (the edit mask) | the island's heightmap (`editsession.dis.txt:2237-2282`) |
| ground `weights` (`uint8 [n,n,materials]`), material `id` list | `editor.ground_weights()` / `editor.ground()` (`desktoprender.dis.txt:2576-2605`) |
| material `repetition`, `order`, `sharpness`, diffuse/normal textures | `editor.materials()` / `session.paint_materials` (`:5520-5633`, `_bind_ground:9057-9128`) |
| `coverage`, `alpha2070`, `slots2070` | the game's / 2070's bake (`:8914-8930`, `:9037-9047`) |
| `WaterInfos` (sea shading map) | rd3d data of the island (`islandeditor.dis.txt:5109-5117`) |
| ocean water constants (`WaterColorDeep`, `WaterColorShallow`, `ScatterColor`, `ScatterStrength`, `AbsorptionShallow`, `ShallowWaterDepth`, `AbsorptionSmoothness`, `ViewDepth`) | `<Water>` block of `data/base/config/engine/ambientsettings/amb_roman_01.xml` (`gamelook.dis.txt:668-776`) |
| grade cube (32³) | EXR named by the ambient's `<LUTTexturePath>` (`gamelook.dis.txt:185-270`, `islandeditor.dis.txt:4978-5059`) |
| model configs (shader id, transforms, nested parts), meshes, textures | `ModelLibrary` → the editor's `rdmglb`/RDM readers (`desktopmodels.dis.txt:1729-3150`) |

### 6.7 Values that are *inferred*, and say so themselves

`islands/gamelook.py` docstring (`gamelook.dis.txt:12`), verbatim:

> The sun, the sky light (nine spherical-harmonic coefficients), the sky colours and the exposure
> are the Roman daytime values of the spec, section 6, worked out from the ambient's settings by a
> model of the game's atmosphere: **inferred, not measured in game**.

`look()` (`gamelook.dis.txt:597-633`) returns those module constants and reads no file. So the
"game light" switch is a **fixed Roman-day preset**, not the island's own ambient. The same docstring
also states the grade cube *is* real Ubisoft data ("a 32x32x32 HDR colour cube the game reads from
an EXR named by the island's ambient").

### 6.8 Using this table under the no-hardcoded-content rule

`AGENTS.md` now allows only three kinds of literal: a binary-format constant (citing the shipped
reader/shader line), a neutral identity for missing data (printed as `RenderOmission`), or a viewer
rendering rule derived from the frame/camera/device. Everything else must be read from the game at
run time. Applied to the reference:

**Mechanism is copyable; values are not.** The reference is a *reference for how* to assemble a
frame, not for what to put in it. Concretely:

| reference behaviour | class under the rule | what a viewer must do instead |
|---|---|---|
| `Repetition` defaults to `4.0` when a material omits it (`_bind_ground:9092`) | the reference's default, not game data | use the material's shipped `Repetition`; if absent print `RenderOmission` and use 1.0 |
| `sharpness` defaults to `1.0` (`:9154-9200`) | same | shipped `AlphaSharpness`; absent → `RenderOmission`, neutral 0 |
| diffuse `(128,128,128)` / normal `(128,128,255)` fill (`_layer_pixels`) | neutral identity | keep as identity, but print `RenderOmission` naming the missing material |
| `GROUND_TEXTURE_MAX = 1024`, floor `256` (`_texture_size`) | a cap on game assets — forbidden | size the array from the material's own diffuse dimensions |
| `SHADOW_SIZE = 2048` | viewer rendering rule | allowed, but label it as the viewer's back-buffer choice |
| `DEEP` sea bed, `-6..7 × size` sea quad | a stand-in for missing water/terrain extent | derive the sea extent from the camera far plane and the shipped water/terrain data |
| `GRASS_FAR = 220`, `GRASS_LIMIT = 200` | a cap + a threshold on game content — forbidden | vegetation data decides density; the viewer may only choose a cull rule and label it |
| `SUN_EDITOR`, `LOOK2070`, the editor hex colours, `exposure 1.05`, `envLight 0.4` | typed look values — forbidden | read the ambient/light settings and the grade cube; absent → `RenderOmission` |
| `gamelook.SUN_*`, `SKY_*`, `EXPOSURE` | **inferred** (the module says so) | may be used only as a labelled fallback, never as the island's light |
| `RIVER`/`LAKE` water constants | transcribed from vanilla objects, not re-measured | read the objects; treat the constants as a labelled fallback |
| camera `fov 45°`, `size*1.1` island fit, `max(8, 1.2×norm)` focus | presentation | a viewer camera rule, labelled; game camera presets must come from data |
| `session.step = 1/samples_per_tile`, `HEIGHT_UNITS = 4.0` | shipped / reader constant | read them; do not retype |

The reference itself breaks the rule in the places marked "preview" above. That is expected — it is
a preview tool, not the engine — and it is the reason this document separates the verdicts instead
of presenting the numbers as a specification.

---

## 7. What our 3D viewer should copy, and what it must not

### Copy (it is either engine law or a shipped value)

1. **The pass skeleton**: shadow depth → single linear half-float scene target → resolve → one
   tonemap/gamma pass → overlays. Half-float scene, gamma only at the end
   (`_targets:7287-7319`, `FINAL_FS`). This is what makes exposure/LUT changes cheap and it is the
   structure every later comparison in this document is expressed in.
2. **The light model as a data-driven preset**, not as shader constants: `sunDir`, `sunColor`,
   `ambientMode`, `hemiSky/hemiGround/envLight` or the nine SH coefficients, `fogColor`,
   `fogNear/fogFar`, `exposure`, `finish` (`_set_light:6807-7104`). Three presets in one dict is a
   good structure; the *values* are what need sourcing.
3. **The nine-coefficient irradiance evaluation** (`ambientAt`, mode 1) with the `shFactor/PI`
   normalisation. `SKY_SH` is the only spherical-harmonic light data in the disassembled PYZ
   modules (`gamelook.dis.txt:62-63`), but `gamelook.py`'s own docstring calls the sun, the sky
   light and the sky colours **inferred, not measured in game** (§6.7), so the evaluation is what
   is copyable and the nine coefficients are not.
4. **The grade cube path**: read `LUTTexturePath` from the ambient XML, decode the EXR, PQ-encode
   the colour before the lookup, `(31/32)` scale plus `0.5/32` offset, then `lows()` and
   Narkowicz ACES (`FINAL_FS`, `gamelook.lut_path/read_lut`). Every constant there traces to
   shipped data or to the spec the editor cites.
5. **Ground modes 1/2/3 as three explicit models** rather than one blend: editor weights, 117's
   rank-ordered bake over `vec3(0.2)`, and 2070's per-chunk slot list. Each is testable against a
   shipped file, and the `groundMode` switch keeps them from contaminating each other.
6. **The water two-pass transmittance/in-scatter split** with `(DST_COLOR, ZERO)` then `(ONE, ONE)`
   (`_draw_water_game:10501-10518`) — that is the only way to get "what is below × T, then add the
   surface light" out of a forward renderer, and it is what the water constants from the ambient
   XML are written for.
7. **`_inner_once`'s depth-equal trick** for stacked translucent surfaces (`:11278-11404`) if we
   ever draw rivers and lakes as separate overlapping sheets.
8. **Instancing keyed by `(layer, model)`** (`Batch`, `_sync_batches`) and per-part VAOs — the
   reference draws thousands of props in a handful of calls; nothing here is per-object.
9. **The camera contract**: `eye = target + spherical(yaw,pitch)*distance`, `near =
   max(0.1, d/500)`, `far = max(4000, 8d)` — i.e. a **depth-proportional** near plane and a far
   plane that tracks the orbit distance. Copy the *relation*; the two constants are presentation
   choices (see §6.5).
10. **The terrain mesh construction**: one `w × w` grid, `x = size - i*step`, `z = j*step`,
    normals from `np.gradient(heights, step)` (`desktopgeometry:249-296`). The `size - x` term is
    the reference's own view mirror (Anno space mirrored once so shipped meshes can be reused) — a
    presentation choice that also forces `CULL_FACE` off — not an engine rule; the grid and the
    analytic height-field normal are the reusable part.
11. **`WaterInfos`-driven shallow-water fade** (`kind == 0` arm of `WATER_GAME_FS`) — it uses
    shipped per-cell bytes rather than a depth heuristic.

### Do not copy (editor-only)

1. **The editor look's values**: `SUN_EDITOR`, `0xfff0d8`, `0xdfefff`, `0x4a4036`, `envLight 0.4`,
   `envGround 0.35`, `0xb9d3e3`, `exposure 1.05`, and the three-stop sky gradient. They are the web
   page's look, ported (`desktopshaders` docstring: "ported from the page's three.js shaders"), not
   a shipped value.
2. **`LOOK2070`** — typed literals with no established source (§6.1).
3. **The `finish == 0` ACES-with-`exposure/0.6` path** — a three.js convenience; nothing in the
   reference ties it to the game's grade.
4. **`DEEP` as the sea bed** and the `-6..7 × size` sea quad: a flat dark plate under the island so
   the plain water has something to darken against. A sea floor is terrain/water data, not a
   constant.
5. **The plain water model** (`WATER_PLAIN_FS`): flat normal, Blinn `pow(120)`, `+0.04`,
   `envLight*(0.3+1.6*fres)` — a stand-in for the absorption/scattering model the reference uses
   when `game_water` is on.
6. **Overlay semantics**: depth-test-off overlays, `pointSize 9.0`, brush ring, gizmo, selection
   box, check marks, marker pins, placeholder dots, ghost batch. None of it is game content, and
   depth-test-off overlays would corrupt a game frame.
7. **`MARKER_COLORS`** — the eight marker classes are editor annotations.
8. **The `game_*` forcing in `IslandView3D.load`** (`:2624-2660`) — a UI default, not a render rule.
9. **`scale = min(1.0, 1.5/dpr)`** — a preview-only resolution cut; a viewer must render at native
   resolution.
10. **`GRASS_FAR = 220` and `GRASS_LIMIT = 200`** — editor LOD/classification policy. Both are
   constants with no shipped source; grass density in a game frame has to come from vegetation
   data, not from a distance threshold and a count.
11. **`focus_on`'s `max(8, 1.2×norm)` and the `size*1.1` island fit** — presentation choices.
12. **The single 2048² cascade fitted to camera distance** (`reach = 0.9×distance`). Copy the
    *shape* (one ortho fitted to the view), not the constant: a real shadow reach comes from
    shipped shadow settings, which this binary does not read.

---

## 8. Where the reference is only an approximation

Ordered by how likely it is to mislead a viewer implementation.

1. **The "game light" is not the island's light.** `gamelook.look()` returns fixed Roman-day
   constants; its own docstring calls them inferred. Any frame rendered with `game_light` is a
   *plausible* Roman noon, not the ambient the island names.
2. **`LOOK2070` has no traceable source.** Five of its seven entries are colours, plus an elevation
   and a fall-off, and none of them appears anywhere else in the dumps.
3. **Gamma.** Both `srgb_hex` and `lin` use `pow(c, 2.2)`, and `TERRAIN_FS`'s `L()` uses
   `pow(c, 2.2)`, while `FINAL_FS` encodes with the piecewise sRGB curve. The decode and the encode
   therefore do not match exactly; the error is small but it is there.
4. **No ambient occlusion, no bloom, no AA beyond 4× MSAA, no SSR.** Our engine notes record all four
   in the game (`docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md`); measured against those, a reference frame will read
   as "missing a stage", not as wrong.
5. **Shadows**: one 2048² ortho cascade, `reach` tied to camera distance, PCF 3×3, water unshadowed,
   grass and markers excluded. At island scale this is a coarse approximation of a cascaded shadow
   map.
6. **Fog** is a `smoothstep` on eye distance with `near = 1.6×size`, `far = 4×size` for all three
   looks — no height fog, no aerial perspective, no per-look tuning.
7. **The editor water is a single quad** with a fake fresnel and a `+0.04` lift; the "reflection" is
   `fogColor` scaled by `envLight`, i.e. the sky is the fog colour.
8. **`_water_frame`'s `sunLight = sunColor * pi`** (`:971`) — a Lambert normalisation the shader
   then divides by `2π` again for the in-scatter term; it is consistent inside the shader but it is
   not a game constant.
9. **The 2070 ground** blends in gamma values and then `pow(2.2)` at the end
   (`TERRAIN_FS` mode 3) — deliberate ("raw gamma values (rendering-2070 2.2)") but it means mode 3
   and mode 2 are not comparable pixel for pixel.
10. **The river/lake water constants** (`RIVER`, `LAKE`) are typed in `gamelook.py` with the comment
    "from vanilla's objects"; they were not re-measured from the shipped object files in this audit.
11. **`_lut` tolerates a failed read**: `hasLut` false → the finish skips the cube and grades
    without it ("no cube read yet: ungraded"). A frame can therefore be produced with the grade
    silently absent.
12. **Markers, pins, dots and the ghost are geometry the editor builds** — `pin_mesh()` and the
    placeholder dots have no shipped counterpart, so there is no data to compare them against.

---

## 9. Pass table

| pass | target | shader | constants | evidence |
|---|---|---|---|---|
| shadow (optional) | 2048² depth texture, `compare_func '<='` | `depth_model` (`MODEL_VS`+`DEPTH_FS`), `depth_banner` (`BANNER_VS`+`DEPTH_FS`) | `SHADOW_SIZE 2048`; `reach = min(400, max(40, d*0.9))`; light at `target + sunDir*reach*2`; `ortho(reach, 1.0, reach*4)`; skips `grass`/`markers`/water parts | `desktoprender.dis.txt:7385-7699` |
| sky | MSAA f2 | `sky` (`SKY_VS`+`SKY_FS`), fullscreen triangle, `DEPTH_TEST` off | mode 0 gradient `0.239,0.463,0.722 → 0.725,0.827,0.890 @0.47 → 0.812,0.867,0.902`; mode 1 `pow(1-el,3)`; mode 2 `pow(1-el,9.792)` | `:8016-8076`; `desktopshaders.dis.txt:82-85` |
| terrain | MSAA f2 | `terrain` (`TERRAIN_VS`+`TERRAIN_FS`) | `groundMode 0/1/2/3`; `islandSize`; `repeat_[32]` (default 4.0); `rank[32]`; `sharp[32]` (default 1.0); `L(c)=pow(c,2.2)`; coverage `clamp(sum*4,0,1)`; 117 bake base `vec3(0.2)`; 2070 `5*(a-1)+6*cov` | `:8085-8133`, `:8737-9331`; `desktopshaders.dis.txt:26,38` |
| opaque parts (objects, props, forest, grass, markers, ghost) | MSAA f2 | `model` (`MODEL_VS`+`MODEL_FS`) or `banner` (`BANNER_VS`+`MODEL_FS`) | cut-out `0.35`; tint default `(0.6,0.6,0.6)`; marker shader `8`, emissive `0.35`, box `±0.55 / 2.45`; banner albedo `0.55`; `GRASS_FAR 220` | `:8156-8240`, `:9380-9879`; `desktopmodels.dis.txt:59-65` |
| placeholder dots | MSAA f2 | `flat` (`FLAT_VS`+`FLAT_FS`), `POINTS` | `+0.3` y, `(0.95,0.95,0.95)`, `pointSize = max(2,min(8,1500/d)) * scale`, `alpha 1.0`, `gain 0.8` | `:4584-4715`, `:8245-8314` |
| sea bed | MSAA f2 | `flat` | `DEEP (0.004,0.018,0.03)`, quad `-6..7 × size`, `y = min(base_heights)-0.5` | `:5750-6121`, `:8342-8368` |
| water (editor) | MSAA f2, blend `SRC_ALPHA/ONE_MINUS_SRC_ALPHA`, `depth_mask False` | `water` (`WATER_VS`+`WATER_PLAIN_FS`) | sea `0x1f5f80 @0.78`; inner `0x357fa3 @0.82`; spec `pow(120)*2*0.2`; fresnel `^4`; sky `envLight*(0.3+1.6f)` | `:10070-10330`, `:8370-8379` |
| water (game) | MSAA f2, `(DST_COLOR,ZERO)` then `(ONE,ONE)`, `depth_mask False` | `water_game` (`WATER_VS`+`WATER_GAME_FS`) | per-surface constants from the ambient XML (ocean) or `RIVER`/`LAKE`; `fade 0.1` for the ocean; `waveAmp .12/.06/.03`; `sunLight = sunColor*π` | `:10376-10898`, `:11027-11248` |
| translucent water-shader parts | MSAA f2, blend on, `depth_mask False` | `model` | water tint `0xa9d8ee`, opacity `0.95`/`0.8`, `+0.04`, `shade 1.0`, uv scroll `max(0.05, flow or 0.25)` | `:8428-8440`, `:9599-9853` |
| resolve | f2 texture `(w,h)`, `GL_LINEAR` | — | `min(4, max_samples)` MSAA | `:7229-7355`, `:8441-8450` |
| final / tonemap | caller's FBO, viewport `size`, `DEPTH_TEST` off | `final` (`FINAL_VS`+`FINAL_FS`) | `finish 0/1/2`; `exposure 1.05 / 0.55 / 1.0`; `exposure/0.6` for finish 0; PQ `0.02`, `31/32`, `0.5/32`; `lows()` `0.1`, `0.7`; Narkowicz `0.6, 2.51, 0.03, 2.43, 0.59, 0.14`; U2 `0.22,0.30,0.10,0.20,0.01,0.30`, clip `2.0`; mood `(0.877,0.867,0.819,0.2)`; sRGB encode | `:8469-8587`; `desktopshaders.dis.txt:109` |
| overlays | caller's FBO, `BLEND` on, `DEPTH_TEST` off | `overlay` (`OVERLAY_VS`+`OVERLAY_FS`) | `pointSize 9.0`; brush `(1,.82,.25,1)`; box `(1,.85,.25,1)`; gizmo RGB + hot `(1,.85,.25,1)`; checks green/red | `:11440-11587`; `desktopview.dis.txt:4723-4973` |
| pick (on demand) | 1×1 texture + depth | `terrain` (depth only), `pick_model`/`pick_banner` | `color_mask (F,F,F,F)` for terrain; id decoded as `r \| g<<8 \| b<<16`; zoom matrix | `:11621-12075` |
