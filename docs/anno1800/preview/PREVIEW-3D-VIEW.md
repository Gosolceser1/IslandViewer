# The reference 3D view — full audit of `Anno1800IslandEditorPreview`

Game: 1800        Topic: preview
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Audit of the 3D view of the decompiled reference tool, read from its own bytecode. One section per
question, then what to copy, what **not** to copy, and a comparison table against our viewer.

**No source file and no existing document was modified by this audit.**

---

## 0. What was read, and how to read the citations

| role | module | bytecode dump | size |
|---|---|---|---|
| GLSL sources | `anno2070_to_117\editor\desktop\desktopshaders.py` | `…\pydecomp\dis\editor__desktop__desktopshaders.dis.txt` | 44 KB |
| renderer | `…\editor\desktop\desktoprender.py` | `…\dis\editor__desktop__desktoprender.dis.txt` | 566 KB |
| camera / matrices | `…\editor\desktop\desktopcamera.py` | `…\dis\editor__desktop__desktopcamera.dis.txt` | 84 KB |
| model loading / instancing | `…\editor\desktop\desktopmodels.py` | `…\dis\editor__desktop__desktopmodels.dis.txt` | 152 KB |
| terrain / river / lake geometry | `…\editor\desktop\desktopgeometry.py` | `…\dis\editor__desktop__desktopgeometry.dis.txt` | 67 KB |
| the Qt window, camera input, overlays | `…\editor\desktop\desktopview.py` | `…\dis\editor__desktop__desktopview.dis.txt` | 463 KB |
| ground/height/water data the view asks for | `…\editor\islandeditor.py` | `…\dis\editor__islandeditor.dis.txt` | — |
| edit document the view draws | `…\editor\editsession.py` | `…\dis\editor__editsession.dis.txt` | — |
| "game look" light and water constants | `…\islands\gamelook.py` | `…\dis\islands__gamelook.dis.txt` | — |
| game material maps / ground bake | `…\islands\islandview.py` | `…\dis\islands__islandview.dis.txt` | — |

Citations are **module + code object + the `.py` line numbers the disassembler prints**, e.g.
`desktoprender.py:light` (`:542-589`). Where the exact instruction matters, the opcode and constant are
quoted. Line numbers are the disassembler's, the same convention `docs\anno1800\ANNO1800-25-VIEWER-LITERALS-AUDIT.md` uses.

Two labels are used throughout:

- **REFERENCE FACT** — read directly from an instruction, constant or shader string in the dumps.
- **INFERRED** — a conclusion drawn from those facts (e.g. "therefore the island is drawn twice"). The
  distinction matters because the reference has no documentation of its own.

**Out of scope, deliberately:** `desktopicons.pyc`, `desktoptheme.pyc`, `desktopribbon.pyc` are Qt
chrome — `desktopicons`'s own docstring says *"The ribbon's icons, drawn as vectors on a 64 x 64 grid
(no image files)"* (`desktopicons.py:1`). They contribute nothing to the 3D frame except HUD text
(`IslandView3D.fps_label` / `coord_label`, `desktopview.py:202-207`).

**Not re-verified here:** the reference's *prose* documentation (`docs/rendering/*.md`,
`rendering-2070.md`) is referenced by the shader comments but is not part of the shipped bytecode, so
every claim below rests on the code, never on those comments. Where a comment and the code disagree,
the code is quoted.

---

## 1. What the 3D view actually draws

### 1.1 The frame in one paragraph

One island, drawn into an off-screen **half-float MSAA** target, then resolved and graded into the
window: an analytic **sky** first, then a single **terrain** grid with the ground material blend, then
every model instance, then marker pins/dots, then **water** (a sea quad, a sea-bed quad, river ribbons,
lake polygons), then translucent model parts, then overlays, then one full-screen **finish** pass.
REFERENCE FACT: `Renderer.render` (`desktoprender.py:682-780`) is a straight-line sequence of exactly
those steps.

```
 711  ctx.disable(DEPTH_TEST)
 712  sky = prog['sky']; 713 sky['invViewProj'].write(gl(np.linalg.inv(view_proj)))
 717  fullscreen['sky'].render(vertices=3)                 <- sky
 718  ctx.enable(DEPTH_TEST); 719 ctx.disable(CULL_FACE)
 721  prog = prog['terrain']; 722 viewProj; 723 _set_light(..., envGround)
 724  _bind_ground(prog, opts); 725 terrain_vao.render()   <- the whole island surface
 731  for b in _all_batches(): ... _draw_part(...)          <- every model, opaque
 739  dots = _dots_vao(); ... flat['pointSize'] = ...; dots.render(POINTS)
 748  if opts.layers['water']: _water()['bed'].render(TRIANGLE_STRIP); _draw_water(...)
 754  ctx.enable(BLEND); blend_func = SRC_ALPHA, ONE_MINUS_SRC_ALPHA; depth_mask = False
 757  for b, p, vaos in translucent: _draw_part(...)        <- WATER_SHADER parts, back to front
 759  depth_mask = True; 760 ctx.disable(BLEND)
 762  ctx.copy_framebuffer(t['resolve'], t['msaa'])
 766  fin = prog['final']; ... fullscreen['final'].render(vertices=3)   <- grade + sRGB
 780  draw_overlays(view_proj, overlays)
```

`CULL_FACE` is **disabled for the entire scene** (`:719`) and never re-enabled — see §1.3.

### 1.2 Terrain mesh — one uniform grid, no LOD, no pages

REFERENCE FACT, `desktopgeometry.terrain_vertices` (`:11-25`):

```
 13  w    = heights.shape[0]
 14  size = (w - 1) * step
 22  j, i = np.mgrid[j0:j1, 0:w].astype(np.float32)
 23  normal = np.stack([dx, np.ones_like(dx), -dz], -1)      # dx,dz = np.gradient(part, step)
 24  normal /= np.linalg.norm(normal, axis=-1, keepdims=True)
 25  np.concatenate([np.stack([size - i*step, h, j*step], -1), normal], -1).reshape(-1, 6)
```

- **Position**: `x = size - i*step`, `y = height`, `z = j*step`. The `size - i*step` is the x mirror
  that the whole view uses (view x = island size − x); the scene is built in Anno's left-handed space
  and mirrored once, so model meshes can be used unmodified.
- **Normal**: from `np.gradient` of the *editor's* height array, **not** from shipped mesh normals.
  `normal = (dx, 1, −dz)` normalized — an analytic surface normal, one per vertex.
- **Vertex layout**: `3f 3f` = `pos`, `normal` (`desktoprender.py:_upload_terrain:279`), 24 bytes.
- **Indices**: `terrain_indices(w)` (`:28-30`), two triangles per quad,
  `(a, a+1, a+w)` and `(a+1, a+w+1, a+w)`, `u4`, `index_element_size = 4`.
- **Extent**: `step = 1/samples_per_tile`, `samples_per_tile = 2` for every island whose
  `(width−1)//2 ≤ FINE_TERRAIN_MAX = 512` (`islandeditor.py:33`, `:369-374`). So a 1024-sample island
  is 511 world units across at 0.5-unit spacing, 1024² vertices ≈ 25 MB of VBO.
- **Update**: the buffer is `dynamic=True` and `_update_terrain` rewrites only the changed row band
  (`:295-297`, `terrain_vbo.write(verts.tobytes(), offset=j0*width*24)`), so a brush stroke costs a
  band, not the island.

**There is no LOD, no terrain page, no chunk, and no frustum culling anywhere in the renderer.** The
only geometry reduction is on the *source data*: `islandeditor.py:369-371` halves the height array
(`hm[::2, ::2]`, `per_tile = 1`) when `(w−1)//2 > 512`, which is a data decimation, not a render LOD.
Scan: `cull|CULL|lod|LOD|frustum` across all 13 `editor__desktop__*.dis.txt` (2,636,061 bytes) returns
two hits, both the single `ctx.disable(CULL_FACE)` at `desktoprender.py:719`. **INFERRED:** every object
on the island is submitted every frame; the preview relies on the island being small enough.

### 1.3 Everything is double-sided

`desktoprender.py:719` disables `CULL_FACE` before the terrain and **nothing re-enables it** — the string
`CULL_FACE` occurs exactly once in the whole 2.6 MB of desktop dumps. `MODEL_FS` compensates per
fragment:

```
vec3 n = normalize(vNormal);
if (dot(n, eye - vWorld) < 0.0) n = -n;   // double-sided (the mirror turns every winding round)
```

REFERENCE FACT (`desktopshaders.MODEL_FS`, `:167`). So the reference pays for two-sided rasterisation
and a normal flip because the x mirror reverses the winding of every shipped mesh.

### 1.4 Ground surface — four modes, chosen per frame

`_bind_ground` (`:797-846`) picks `groundMode` from what is loaded:

```
 812  mode = 0
 813  if ready:  mode = 1                 # editor weights + per-material texture arrays
 815  if opts.look2070 and g['alpha2070'] is not None: mode = 3
 817  elif opts.game_ground and g['coverage'] is not None: mode = 2
 819  prog['groundMode'].value = mode
```

| mode | what it blends | base under the blend |
|---|---|---|
| 0 | the baked albedo PNG only (`hasAlbedo`) | a height ramp `mix((0.3,0.25,0.18), (0.16,0.25,0.09), clamp(y/8,0,1))` |
| 1 | the editor's per-material weights, linear | `vec3(0)` |
| 2 | 117's bake: per-material coverage, ordered, over grey | `vec3(0.2)` |
| 3 | 2070's per-chunk layer slots | `vec3(0.05)` |

Detail and code in §5.

### 1.5 Water — a quad, a bed, ribbons and polygons

REFERENCE FACT, `Renderer._water` (`:500-530`):

- **Sea**: one quad, `a = 7*size`, `b = -6*size`, four vertices `(a,0,a) (b,0,a) (a,0,b) (b,0,b)`,
  drawn `TRIANGLE_STRIP`. So the ocean is **bounded**: it reaches 6 island-widths past every edge
  (`−6·size … +7·size` while the island spans `0 … size`), at `y = 0`. (The engine's ocean is unbounded;
  this is a preview substitute.)
- **Bed**: the same quad at `y = float(session.base_heights.min()) - 0.5`, coloured
  `DEEP = (0.004, 0.018, 0.03)` (`desktoprender.py:40`), drawn opaque through the `flat` program. This is
  what makes the translucent sea read as water rather than a tinted sheet.
- **Rivers**: `ribbon(pts, sp.get('widths', []))` from the island's `splines` where
  `kind in ('River','Lake')` and `len(points) >= 2` (`:507-518`).
- **Lakes**: ear-clipped polygon (`triangulate`) at the first point's `y` (`:511-516`).
- Points are mirrored on x at build time: `size - p[0]` (`:510`).

Two water shaders:

- **`WATER_PLAIN_FS`** (the default): `lit()` + `shadowAt()` + a Schlick-ish fresnel, colours
  `srgb_hex(0x1F5F80)` opacity 0.78 for the sea, `srgb_hex(0x357FA3)` opacity 0.82 for rivers/lakes
  (`_draw_water_plain:919-921`).
- **`WATER_GAME_FS`** (`opts.game_water`): the two-pass absorption/scatter model, §2.7.

### 1.6 Props and objects — instanced model parts

REFERENCE FACT: the edit session exposes `batches: dict[(layer, model_name)] -> rows`; the renderer
creates one `Batch` per key (`_sync_batches:361-387`) and writes **one 4×4 instance matrix per entry**
(`_write_instances:389-407`, buffer format `16f/i`, divisor 1). A part may hold several GLB primitives,
and each becomes its own VAO (`_batch_parts:351-355`), so the draw count is
(part primitives × batches) — one instanced draw per primitive for every object using that model.

Layers: `LAYERS = ('objects','markers','props','grass','forest','water')` (`desktoprender.py:27`), and
`EditSession`'s own `LAYERS = ('objects','markers','props','grass','forest')` (`editsession.py:30`).
`_layer_on` gates each batch on `opts.layers[key[0]]`.

Per-part draw state (`_draw_part:848-887`): `part` matrix, `viewProj`, `view` (banner only),
`diffuseTex`+`textured`, `normalTex`+`hasNormal`, `tint`, `emissive`, `opacity` (water parts), `kind`
(0 opaque / 1 water part / 2 banner leaf), `flip`+`flipTiling` (flipbook), `uvOffset` (flow), and the
shared light block.

### 1.7 Grass

Grass is **just another model layer**, with one special case:

```
 729  far_grass = distance > GRASS_FAR            # GRASS_FAR = 220.0  (:41)
 732  if b.key[0] == 'grass' and far_grass: continue
```

REFERENCE FACT (`render:729-732`). A fixed 220-world-unit cut, **not** the shipped
`PropFadeDistanceMultiplier` and **not** the engine's per-type fade. There is no grass shader, no
coverage-based density, no wind: a grass tile is an ordinary instanced model part, loaded through the
same `mesh_glb` path as a tree.

### 1.8 Coast

**There is no coast mesh and no coastline geometry.** REFERENCE FACT: the only coastal term in the
renderer is inside `WATER_GAME_FS`, where the ocean's opacity is driven by the island's `WaterInfos`
bytes:

```
vec4 info = hasInfo ? texture(tInfo, anno / islandSize) : vec4(1.0, 0.0, 1.0, 0.0);
kf = clamp(depthY * (2.0 + min(30.0, 20.0*info.r*info.r + 20.0*(1.0 - info.b))), 0.0, 1.0);
```

(`desktopshaders.WATER_GAME_FS`). `info.r` is the WaterInfos depth byte, `info.b` the beach byte;
`tInfo` is `editor.water_infos()` = `rd3d`'s `WaterInfos` → `map` bytes (`islandeditor.py:516-521`).
Everything else about the shore is the terrain grid plus the sea quad intersecting it.

### 1.9 Markers, pins and dots

- Marker batches (`key[0] == 'markers'`) get `pin_mesh()` (`desktopgeometry.py:84`), a colour from
  `MARKER_COLORS` by type name, `emissive = 0.35`, and a hand-written AABB
  `(-0.55, 0, -0.55)..(0.55, 2.45, 0.55)` (`_batch_parts:336-342`).
- A **dot** is drawn for every entry whose batch has **no parts** (model not loaded yet):
  `(size-x, y+0.3, z)` with rgb `(0.95,0.95,0.95)`, `gain = 0.8`, so a 0.76 grey point
  (`_dots_vao:409-424`, `render:739-746`). `pointSize = max(2, min(8, 1500/max(distance,1))) * scale`.

### 1.10 Sky

`SKY_VS`/`SKY_FS` (`desktopshaders.py:260`, `:268`): one full-screen triangle, the ray reconstructed
from `invViewProj`, elevation `el = asin(d.y)/1.5707963`, and three gradients — the editor's 3-stop
page gradient (mode 0), the game's `zenith + (horizon-zenith)·pow(1-el, 3)` (mode 1), 2070's with
`fallOff` (mode 2). Full constants in §2.9.

### 1.11 Overlays

`draw_overlays` (`:1015-1034`) draws `LINES`, `POINTS` and `TRIANGLES` from `(mode, vertices[n,7])`
through `OVERLAY_VS/FS`, with `DEPTH_TEST` **off** and `pointSize = 9.0`. The geometry comes from
`IslandView3D.overlays()` (`desktopview.py:421`): brush ring, water handles, selection box, gizmo axes.
This is the only place the 3D view draws depth-independent 2D-in-3D.

### 1.12 Finish

`FINAL_VS`/`FINAL_FS` (`desktopshaders.py:377-378`): a full-screen pass over the resolved HDR frame,
three selectable grades (§2.10). No bloom, no SSAO, no eye adaptation, no AA beyond the 4× MSAA.

### 1.13 Targets

REFERENCE FACT, `_targets` (`:620-639`): `color` is an `f2` (half-float) **renderbuffer** with
`min(4, ctx.max_samples)` samples, `depth` a depth renderbuffer with the same count, `resolved` an `f2`
texture filtered `(9729, 9729)` = `LINEAR/LINEAR`, `resolve` a 1-attachment framebuffer.

`paintGL` (`desktopview.py:312-331`) renders at
`scale = min(1.0, 1.5/devicePixelRatio)` of the physical widget size and lets the final pass upscale.
**INFERRED:** on a 2× display the scene is drawn at 1.5× CSS pixels, not 2× — a deliberate GPU-load cap.

---

## 2. Shader source and every uniform

### 2.1 Language and programs

**GLSL 330** (`#version 330` on every vertex/fragment source), compiled by **moderngl**.
`desktopshaders.py:1` — *"GLSL 330 sources of the PC application's 3D view (`desktoprender`), ported from
the page's three.js shaders"*. The page's port is why the ambient, tonemap and fog code carries
three.js function names (`shGetIrradianceAt`, `acesThree`).

`Renderer.__init__` (`:122-139`) creates thirteen programs:

| program | vertex | fragment |
|---|---|---|
| `terrain` | `TERRAIN_VS` | `TERRAIN_FS` |
| `model` | `MODEL_VS` | `MODEL_FS` |
| `banner` | `BANNER_VS` | `MODEL_FS` |
| `depth_model` | `MODEL_VS` | `DEPTH_FS` |
| `depth_banner` | `BANNER_VS` | `DEPTH_FS` |
| `pick_model` | `pick_vs(MODEL_VS)` | `PICK_FS` |
| `pick_banner` | `pick_vs(BANNER_VS)` | `PICK_FS` |
| `flat` | `FLAT_VS` | `FLAT_FS` |
| `sky` | `SKY_VS` | `SKY_FS` |
| `water` | `WATER_VS` | `WATER_PLAIN_FS` |
| `water_game` | `WATER_VS` | `WATER_GAME_FS` |
| `final` | `FINAL_VS` | `FINAL_FS` |
| `overlay` | `OVERLAY_VS` | `OVERLAY_FS` |

`pick_vs(base)` is a decorator that prepends `flat out int vId;`/`gl_VertexID` plumbing to a vertex
shader (`desktopshaders.py:239`) so picking reuses the model/banner vertex path.

### 2.2 The shared light block (`LIGHT`, `desktopshaders.py:9`)

Appended to `TERRAIN_FS`, `MODEL_FS`, `WATER_PLAIN_FS`:

```glsl
uniform vec3 sunDir; uniform vec3 sunColor;
uniform int ambientMode; uniform vec3 hemiSky; uniform vec3 hemiGround; uniform float envLight;
uniform vec3 sh[9]; uniform float shFactor; uniform vec3 flatAmbient;
uniform vec3 fogColor; uniform float fogNear; uniform float fogFar; uniform vec3 eye;
uniform bool shadowOn; uniform sampler2DShadow shadowMap; uniform mat4 shadowMatrix;
const float PI = 3.14159265;
```

| uniform | written by | value |
|---|---|---|
| `sunDir` | `_set_light:597` | from `Renderer.light()` §3 |
| `sunColor` | `:598` | §3 |
| `ambientMode` | `:599` | 0 hemi / 1 SH9 / 2 flat |
| `hemiSky`, `hemiGround` | `:600-601` | `srgb_hex(0xDFEFFF)`, `srgb_hex(0x4A4036)` (mode 0 only) |
| `envLight` | `:602` | `lt.get('envLight', 0.0) * env`, where `env` is `1.0` for models/water and `lt.get('envGround', 1.0)` = `0.35` for terrain (`render:723`) |
| `flatAmbient` | `:603` | mode 2 only |
| `sh[9]`, `shFactor` | `:604-606` | mode 1 only |
| `fogColor`, `fogNear`, `fogFar` | `:608-610` | §3.5 |
| `eye` | `:611` | camera position |
| `shadowOn` | `:612` | `shadow is not None` |
| `shadowMatrix` | `:614` | `gl(shadow[1])`, identity when off |
| `shadowMap` | `:616` | unit 7, `self._dummy_shadow` when off |

The three lighting functions, verbatim:

```glsl
vec3 ambientAt(vec3 n) {
    if (ambientMode == 1) {  // the game's sky light, nine coefficients (three.js's shGetIrradianceAt)
        vec3 r = sh[0]*0.886227 + sh[1]*1.023328*n.y + sh[2]*1.023328*n.z + sh[3]*1.023328*n.x
               + sh[4]*0.858086*n.x*n.y + sh[5]*0.858086*n.y*n.z
               + sh[6]*(0.743125*n.z*n.z - 0.247708)
               + sh[7]*0.858086*n.x*n.z + sh[8]*0.429043*(n.x*n.x - n.y*n.y);
        return max(r, 0.0) * shFactor / PI;
    }
    if (ambientMode == 2) return flatAmbient;
    return mix(hemiGround, hemiSky, 0.5 + 0.5*n.y) * 0.6 / PI + vec3(envLight);
}
float shadowAt(vec3 world, vec3 n) {
    if (!shadowOn) return 1.0;
    vec4 s = shadowMatrix * vec4(world + n*0.04, 1.0);
    vec3 p = s.xyz / s.w * 0.5 + 0.5;
    if (p.x < 0.0 || p.x > 1.0 || p.y < 0.0 || p.y > 1.0 || p.z > 1.0) return 1.0;
    float sum = 0.0;
    vec2 texel = 1.0 / vec2(textureSize(shadowMap, 0));
    for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++)
        sum += texture(shadowMap, vec3(p.xy + vec2(i,j)*texel, p.z - 0.0008));
    return sum / 9.0;
}
vec3 lit(vec3 albedo, vec3 n, vec3 world, float shade) {
    float ndl = max(dot(n, sunDir), 0.0);
    return albedo * (ambientAt(n) + sunColor * ndl * shade);
}
vec3 fogged(vec3 c, vec3 world) {
    float d = length(world - eye);
    return mix(c, fogColor, smoothstep(fogNear, fogFar, d));
}
```

**There is no specular, no roughness and no metalness term anywhere in this block**, and — see §2.11 —
none anywhere else in the view either. The lighting model is `albedo * (ambient + sun·N·L·shadow)`.

### 2.3 `TERRAIN_VS` / `TERRAIN_FS` (`desktopshaders.py:60`, `:68`)

Vertex: `viewProj * vec4(pos,1)`, pass-through `vWorld = pos`, `vNormal = normal`. **No** displacement,
no tessellation, no vertex-colour.

Fragment uniforms:

| uniform | set in | value |
|---|---|---|
| `islandSize` | `_bind_ground:807` | `self.size` = `(width−1)//samples_per_tile` |
| `groundMode` | `:819` | 0..3, §1.4 |
| `hasAlbedo`, `albedo` | `:808-810` | unit 0, `editor.albedo_png()` |
| `weights` | `:821` | unit 1, `sampler2DArray`, the editor's weight grid |
| `coverage` | `:822` | unit 2, `sampler2DArray`, 117's bake |
| `diffuse` | `:823` | unit 3, `sampler2DArray`, per material |
| `normals` | `:824` | unit 4, `sampler2DArray`, per material |
| `alpha2070` | `:825` | unit 5, `sampler2DArray` |
| `slots2070` | `:830-832` | unit 6, `usampler2D` |
| `layers` | `:840` | `len(ground_ids)`, or `min(…, coverage.size[2])` in mode 2 |
| `repeat_[32]` | `:841` | per material `repetition`, else **4.0** |
| `rank[32]` | `:842` | material indices sorted by `order` (default = the material id), zero-padded |
| `sharp[32]` | `:843` | per material `sharpness`, else **1.0** |
| `side2070`, `per2070` | `:844-846` | from `editor.ground2070()`, defaults 1 and 16 |

Albedo and normal (the mode-independent part):

```glsl
vec3 n = normalize(vNormal);
vec2 g = vec2(islandSize - vWorld.x, vWorld.z);          // Anno tile space
vec2 gdx = dFdx(g), gdy = dFdy(g);
vec3 base = hasAlbedo ? texture(albedo, g / islandSize).rgb
                      : mix(vec3(0.3,0.25,0.18), vec3(0.16,0.25,0.09), clamp(vWorld.y/8.0, 0.0, 1.0));
vec3 gn = vec3(0.0, 0.0, 1.0);                            // tangent-space normal
...
vec3 t = normalize(vec3(-1.0,0.0,0.0) - n*dot(n, vec3(-1.0,0.0,0.0)));  // +x in Anno's tiles
vec3 b = cross(n, t);
vec3 nn = normalize(t*gn.x + b*gn.y + n*gn.z);
vec3 c = lit(base, nn, vWorld, shadowAt(vWorld, n));
color = vec4(fogged(c, vWorld), 1.0);
```

Notes that matter for parity:

- `vec3 L(vec3 c) { return pow(c, vec3(2.2)); }` — the material **arrays** are uploaded as plain
  `RGBA8`/`RGB8` (`texture_array(..., 4, …)` with no internal format, `_sync_ground:444-445`), so the
  shader undoes sRGB by hand. Model textures instead use a hardware sRGB internal format (§2.5).
- The tangent frame is rebuilt from **screen-space derivatives**, not from a tangent attribute: `t` is
  `Anno +x` projected onto the plane, `b = n × t`. So a normal map's `+x` is Anno's `+x` *in tile space*,
  which after the x mirror is view `−x`.
- `textureGrad(diffuse, uv, gdx/rep, gdy/rep)` is used everywhere so the trilinear mip choice follows
  the **ground-space** footprint rather than the (degenerate) perspective UV derivative.

### 2.4 `MODEL_VS` / `BANNER_VS` / `MODEL_FS` (`:154`, `:202`, `:167`)

```glsl
// MODEL_VS
mat4 model = inst * part;
vec4 w = model * vec4(pos, 1.0);
vWorld = w.xyz; vNormal = mat3(model) * normal; vUv = uv + uvOffset;
gl_Position = viewProj * w;

// BANNER_VS — camera-facing cards
mat4 model = inst * part;
mat3 toWorld = transpose(mat3(view));
w.xyz += toWorld * vec3(corner * length(model[0].xyz), 0.0);
```

`BANNER_VS` is a billboard: each leaf is one card whose `corner` (±1) is pushed along the camera's right
and up axes scaled by the part's **x-axis length**, so the card's size is the part's x scale. That is how
tree crowns are drawn (`editor.banner(path)` → `banner_arrays`, `desktopmodels.py:132-146`).

`MODEL_FS` uniforms: `diffuseTex`+`textured` (unit 0, sRGB internal format), `normalTex`+`hasNormal`
(unit 2), `tint` (vec3), `emissive` (float), `kind` (0/1/2), `opacity`, `flip` (vec4: cell x, cell y,
grid x, grid y), `flipTiling` (vec2).

```glsl
vec2 uv = flip.z > 0.0 ? (fract(vUv*flipTiling) + flip.xy) / flip.zw : vUv;
vec4 base = textured ? texture(diffuseTex, uv) : vec4(0.35, 0.35, 0.35, 1.0);
if (kind != 1 && base.a < 0.35) discard;                 // cut-out leaves and fences
vec3 n = normalize(vNormal);
if (dot(n, eye - vWorld) < 0.0) n = -n;
if (hasNormal) {
    vec3 m = texture(normalTex, vUv).xyz * 2.0 - 1.0;
    m.y = -m.y;                                          // Anno normal maps are DirectX-style
    n = perturb(n, vWorld, vUv, normalize(m));
}
if (kind == 2) n = normalize(n*0.7 + normalize(eye - vWorld)*0.3);   // crown, biased to the eye
vec3 albedo = base.rgb * tint;
vec3 c = lit(albedo, n, vWorld, kind == 1 ? 1.0 : shadowAt(vWorld, n)) + albedo * emissive;
if (kind == 1) c += vec3(0.04);
color = vec4(fogged(c, vWorld), kind == 1 ? base.a * opacity : 1.0);
```

`tint` comes from `_draw_part:866-871`:

```
 866  color = p['color']  if (tex is not None or p.get('marker') or banner or water)  else (0.6, 0.6, 0.6)
 868  if water: white = any(w in (p.get('diffuse') or '').lower()
                             for w in ('white','foam','splash','spray','mist'))
 869        color = (1,1,1) if white else srgb_hex(0xA9D8EE)
 870        opacity = 0.95 if white else 0.8
 871  tint = tuple(float(c) for c in color)
```

So **an untextured, non-marker, non-banner, non-water part is drawn 0.6 grey**, ignoring its configured
colour; a textured part is tinted by its configured colour. Part colours are clamped to 1.5 and banner
colours multiplied by `BANNER_ALBEDO = 0.55` in `ModelLibrary._flatten` (`desktopmodels.py:210-217`,
`:22`).

`perturb` is three.js's derivative tangent frame (`desktopshaders.PERTURB`, `:48`), included only in
`MODEL_FS`.

### 2.5 Texture handling

| texture | upload | internal format | mips | wrap |
|---|---|---|---|---|
| model diffuse | `_gpu_texture(key, srgb=True)` (`:300-316`) | `35907` = `GL_SRGB8_ALPHA8` for 4 components, `35905` = `GL_SRGB8` for 3 | `build_mipmaps()` | repeat |
| model normal | `_gpu_texture(key, srgb=False)` | linear | mips | repeat |
| terrain material arrays | `ctx.texture_array(..., 4 or 3, b''.join(pix))` | none (linear storage of sRGB bytes) | mips | repeat |
| weights | `texture_array(n, n, layers, 1, weights.tobytes())` | R8 | none | **clamp** (`repeat_x = repeat_y = False`) |
| coverage | `texture_array(w, w, m, 1, cov)` | R8 | none | clamp |
| albedo | `ctx.texture((aw, ah), 3, raw, internal_format=35905)` | `GL_SRGB8` | mips | repeat |
| `slots2070` | `ctx.texture((side, side*layers), 1, slots, dtype='u1')` | R8UI | none | `filter = (9728, 9728)` = NEAREST |
| `alpha2070` | `texture_array(side*17, side*17, depth, 1, alpha)` | R8 | none | clamp |
| heights (water) | `ctx.texture(shape, 1, …, dtype='f4')` | R32F | none | clamp |
| `WaterInfos` | `ctx.texture((n,n), 4, raw)` | RGBA8 | none | clamp |
| shadow | `ctx.depth_texture(2048, 2048)`, `compare_func '<='` | depth texture | none | clamp |

`anisotropy = 8.0` on every material and albedo texture (`_gpu_texture:313`, `_bind_ground:804`,
`_sync_ground:448`). Material textures are resized to
`min(GROUND_TEXTURE_MAX = 1024, max(256, widths of the first four materials))` square in
`_layer_pixels` (`:247-250`), defaulting the diffuse to `(128,128,128)` and the normal to
`(128,128,255)` when a file is missing — i.e. a **mid-grey, flat normal** fallback, not black.

### 2.6 `WATER_VS` / `WATER_PLAIN_FS` (`:310`, `:291`)

```glsl
// WATER_VS
void main() { vWorld = pos; gl_Position = viewProj * vec4(pos, 1.0); }

// WATER_PLAIN_FS
uniform vec3 waterColor; uniform float opacity;
void main() {
    vec3 n = vec3(0.0, 1.0, 0.0), v = normalize(eye - vWorld);
    vec3 h = normalize(v + sunDir);
    float spec = pow(max(dot(n, h), 0.0), 120.0) * 2.0;
    vec3 c = lit(waterColor, n, vWorld, shadowAt(vWorld, n)) + sunColor * spec * 0.2;
    float fres = pow(1.0 - max(dot(n, v), 0.0), 4.0);
    c = mix(c, fogColor, envLight * (0.3 + 1.6 * fres));   // the sky's reflection
    color = vec4(fogged(c, vWorld), mix(opacity, 1.0, fres * 0.5));
}
```

A flat normal, a Phong-ish `pow(cos,120)` sun glint, and the sky approximated by `fogColor`. No
refraction, no depth-based absorption. `waterColor`/`opacity` are the two literal pairs quoted in §1.5.

### 2.7 `WATER_GAME_FS` (`desktopshaders.py:320`) — the real water model

Uniforms (all set in `_water_frame` / `_water_kind`):

| uniform | source |
|---|---|
| `viewProj`, `eye`, `time`, `islandSize`, `heightStep` | frame |
| `tHeight`, `heightW` | `_heights_texture(heights)` — the ground height texture, unit 3 |
| `tInfo`, `hasInfo` | `WaterInfos` RGBA, unit 4 |
| `sunDir`, `sunLight` | `lt['sunDir']`, `lt['sunColor'] * π` (`_water_frame:971`) |
| `skyZenith`, `skyHorizon` | `lt['sky'][1]`, `lt['sky'][2]` when `finish == 1`, else the literals `(0.13,0.33,0.77)` and `(1.26,2.31,2.83)` (`:973-976`) |
| `colShallow`, `colDeep`, `scatterCol`, `scatterStrength`, `absShallow`, `shallowDepth`, `smoothness`, `viewDepth` | `_water_kind` from the ambient's `<Water>` block |
| `oceanDeep`, `oceanViewDepth` | always the **ocean's** `WaterColorDeep` / `ViewDepth` |
| `fade` | per-kind `Fade`, else **0.1** |
| `waveAmp` | ocean **0.12**, river **0.06**, lake **0.03** (`:995`) |
| `pass_`, `kind` | 0 transmittance / 1 in-scatter; 0 ocean / 1 river / 2 lake |

The body (abridged to the terms that matter):

```glsl
float ground = texture(tHeight, (anno/heightStep + 0.5) / heightW).r;
float depthY = max(vWorld.y - ground, 0.0);
vec2 p = anno * 0.6;
vec2 grad = waveAmp * vec2(cos(p.x*1.3 + time*1.1) + 0.6*cos(p.x*2.9 - p.y*1.7 + time*1.7),
                           cos(p.y*1.1 + time*0.9) + 0.6*cos(p.y*3.1 + p.x*1.3 - time*1.5));
grad *= clamp(1.0 - length(fwidth(p))*1.5, 0.0, 1.0);      // finer than a pixel: flat, no shimmer
vec3 n = normalize(vec3(-grad.x, 1.0, grad.y));
...
vec3 T = exp(-Lin*absIn) * exp(-Lout*absOut);              // Beer-Lambert both ways
vec3 inscatter = D > 0.0 ? (1.0/(2.0*PI)) * sigS * Lout/(sigT*D) * (1.0 - exp(-sigT*D)) * sunLight : 0;
float F = mix(0.0204, 1.0, pow(1.0 - clamp(dot(n,v),0.0,1.0), 3.5));   // Schlick with F0 = 0.0204
vec3 spec = ggx(max(dot(n,h),0.0), 0.08) * 0.25/PI * sunLight * max(dot(n,sunDir),0.0);
if (pass_ == 0) color = vec4(mix(vec3(1.0), (1.0 - F) * T, kf), 1.0);
else            color = vec4(kf * ((1.0 - F)*inscatter + F*(spec + sky)), 1.0);
```

and the blend modes that make the two passes work (`_draw_water_game:945`, `:952`):

```
pass 0:  blend_func = (DST_COLOR, ZERO)   -> framebuffer *= transmittance
pass 1:  blend_func = (ONE, ONE)          -> framebuffer += in-scatter
```

`meanAbs()` integrates the absorption over the two path lengths, with `aS = absShallow * absHue(colShallow)`
and `aD = log(100)/viewDepth * absHue(colDeep)`, where `absHue(c) = normalize(1 - c)`. `ggx()` is the
standard Trowbridge-Reitz NDF. `mix(0.0204, 1.0, …)` is Schlick with **F0 = 0.0204**, the Fresnel
reflectance of water at IOR 1.333 ((1.333−1)/(1.333+1))² = 0.0204 — **INFERRED** (the constant matches to
four decimals; the code does not name an IOR). This is the only place in the whole view with a specular lobe, a
Fresnel term or an environment reflection.

**REFERENCE FACT on where those numbers come from:** `islands.gamelook.water(files)` reads the shipped
ambient XML — `data/base/config/engine/ambientsettings/<ambient>.xml` — and pulls exactly
`OCEAN_KEYS = ('WaterColorDeep','WaterColorShallow','ScatterColor','ScatterStrength','AbsorptionShallow',
'ShallowWaterDepth','AbsorptionSmoothness','ViewDepth')` out of the `<Water>` block with a regex
(`gamelook.py:98-119`). Rivers' and lakes' constants are **module literals** `RIVER` / `LAKE` in
`gamelook.py` (`:12` consts), not read from any file.

### 2.8 `DEPTH_FS` / `PICK_FS` (`:217`, `:227`)

```glsl
// DEPTH_FS
if (textured && texture(diffuseTex, vUv).a < 0.35) discard;  color = vec4(1.0);
// PICK_FS  — the instance's number in 24 bits
int id = base + vId;
color = vec4(float(id & 255), float((id >> 8) & 255), float((id >> 16) & 255), 255.0) / 255.0;
```

Cut-out shadows for leaves/fences, and an **8-bit-per-channel ID buffer** for picking (the comment says
*"an 8-bit target reads back on every driver"*). `Renderer.pick` (`:1037`) renders the scene into a
**1×1** target with the view-projection pre-multiplied by a per-pixel scale/translate
(`zoom[0][0] = −nx·w`, `zoom[1][1] = −ny·h`, `zoom[0][3] = −nx·w`, `zoom[1][3] = −ny·h`,
`:1048-1049`), so picking is one extra scene
draw, not a CPU raycast.

### 2.9 `SKY_VS` / `SKY_FS` (`:260`, `:268`)

```glsl
vec4 a = invViewProj * vec4(vNdc, -1.0, 1.0), b = invViewProj * vec4(vNdc, 1.0, 1.0);
vec3 d = normalize(b.xyz/b.w - a.xyz/a.w);
float el = asin(clamp(d.y, -1.0, 1.0)) / 1.5707963;        // 1 zenith, 0 horizon
if (skyMode == 1) c = el <= 0.0 ? horizon : zenith + (horizon - zenith) * pow(1.0 - el, 3.0);
else if (skyMode == 2) c = el <= 0.0 ? horizon : zenith + (horizon - zenith) * pow(1.0 - el, fallOff);
else {                                                     // the editor's: the page's gradient
    float v = 0.5 - el*0.5;
    c = v < 0.47 ? mix(lin(0.239,0.463,0.722), lin(0.725,0.827,0.890), v/0.47)
      : v < 0.50 ? mix(lin(0.725,0.827,0.890), lin(0.812,0.867,0.902), (v-0.47)/0.03)
      :            lin(0.812,0.867,0.902);
}
```

`lin(c) = pow(c, 2.2)`. Below the horizon the sky is the flat `horizon` colour — there is no ground
fog band, no sun disc, no cloud, no aerial perspective.

### 2.10 `FINAL_VS` / `FINAL_FS` (`:377`, `:378`)

```glsl
uniform sampler2D frame; uniform int finish;   // 0 the editor's (three.js ACES), 1 the game's grade, 2 2070's
uniform sampler3D lut; uniform bool hasLut; uniform float exposure; uniform vec4 mood;
vec3 srgb(vec3 c) { return mix(12.92*c, 1.055*pow(c, vec3(1.0/2.4)) - 0.055, step(0.0031308, c)); }

if (finish == 1) {          // the grade cube, exposure, the shadow lift, the game's ACES
    vec3 l = pq(TO2020 * c * 0.02) * (31.0/32.0) + 0.5/32.0;
    c = max((hasLut ? texture(lut, l).rgb : c) * exposure, 0.0);
    c = acesGame(vec3(lows(c.r), lows(c.g), lows(c.b)));
} else if (finish == 2) {   // clipped at 2, Uncharted 2 white at 2, the mood colour
    vec3 x = min(c, 2.0);
    c = F(x) / F(vec3(2.0));
    c = clamp(mix(c, pow(mood.rgb, vec3(2.2)), dot(c, vec3(1.0/3.0)) * mood.a), 0.0, 1.0);
} else c = acesThree(c);
color = vec4(srgb(c), 1.0);
```

- `acesThree` is three.js's ACES fit (`inM`/`outM` matrices, `rrt`, `c *= exposure / 0.6`), with
  `exposure = 1.05` in editor mode (`light():588`).
- `acesGame` is `v = 0.6c; clamp(v(2.51v+0.03)/(v(2.43v+0.59)+0.14), 0, 1)` with a low-end lift
  `lows(c) = c < 0.1 ? 0.1*pow(c/0.1, 0.7) : c`.
- `pq` + `TO2020` is the ST.2084/BT.2020 mapping into the LUT's normalised coordinates. The LUT is a
  `texture3d` whose edge is derived as `round(len(payload)/12)**(1/3)` (`_lut:791`), 32 for the shipped
  `LUT_SIZE = 32`, with `repeat` off on all three axes (`:793`).
- The final encode is the **exact sRGB piecewise curve**, not `pow(1/2.2)`.

### 2.11 What the shaders do **not** have

Exhaustive scan of all 13 `editor__desktop__*.dis.txt` (2,636,061 bytes, 56,429 lines) for
`specular|roughness|metal|gloss` (case-insensitive): **0 hits**. Also absent, by inspection of every
shader string in `desktopshaders.py`: any gloss/roughness map, any emissive map (only a scalar), any
ambient-occlusion term, any light other than the one directional sun, any shadow-caster other than the
single map, any bloom/SSAO/eye-adaptation input, any depth pre-pass, any planar reflection, any
decal/deferred path, and any vertex animation.

**REFERENCE FACT:** the terrain and prop surface model is Lambert + a hemisphere/SH ambient + one
shadowed sun. **INFERRED:** this is why the preview's ground looks flatter than the game's, and it is
the single largest fidelity gap in the reference.

---

## 3. Lighting

### 3.1 Three mutually exclusive looks, chosen by `ViewOptions`

`Renderer.light(opts)` (`:542-589`) returns a dict; the three branches are `look2070`, `game_light`,
and (default) the editor's own look. All three are REFERENCE FACTS.

| key | editor (default) | `game_light` | `look2070` |
|---|---|---|---|
| `sunDir` | `tuple(SUN_EDITOR)` | `(flat.x·cos el, sin el, flat.z·cos el)` | same formula |
| `sunColor` | `srgb_hex(0xFFF0D8) · 2.6/π` | `look['sun_diffuse']` | `lin(LOOK2070['sun']) − lin(LOOK2070['ambient'])` |
| `ambientMode` | 0 | 1 | 2 |
| `hemiSky` / `hemiGround` | `srgb_hex(0xDFEFFF)` / `srgb_hex(0x4A4036)` | — | — |
| `envLight` | 0.4 | — | — |
| `envGround` | 0.35 | — | — |
| `sh[9]` / `shFactor` | — | `look['sky_sh']` (negated for k∈{3,4,7}) / `look['ambient_factor']` | — |
| `flatAmbient` | — | — | `lin(LOOK2070['ambient'])` |
| `sky` | `(0, (0,0,0), (0,0,0), 1.0)` | `(1, sky_zenith, sky_horizon, 3.0)` | `(2, lin(zenith), lin(horizon), 9.792)` |
| `fogColor` | `srgb_hex(0xB9D3E3)` | `look['sky_horizon']` | `lin(LOOK2070['horizon'])` |
| `finish` | 0 (three.js ACES) | 1 (game grade) | 2 (2070) |
| `exposure` | 1.05 | `look['exposure']` | 1.0 |
| `fog` | `(size*1.6, size*4.0)` | not set → `_set_light` recomputes `(size*1.6, size*4.0)` | same |

`SUN_EDITOR = np.array([120.0, 200.0, -80.0]) / norm(...)` (`:42-47`) =
**(0.486664, 0.811107, −0.324443)**, i.e. **54.204° elevation**. `flat` is
`[SUN_EDITOR[0], SUN_EDITOR[2]]` renormalised in 2-D (`:545-546`) = (0.83202, −0.55466), used only by
the two non-editor branches.

`LOOK2070` (`:43-50`) verbatim: `sun (1.507, 1.235, 1.021)`, `ambient (0.612, 0.772, 0.788)`,
`elevation 47.9` (degrees), `zenith (0.246, 0.464, 0.594)`, `horizon (0.672, 1.301, 1.483)`,
`fall_off 9.792`, `mood (0.877, 0.867, 0.819, 0.2)`. Every colour goes through `lin()` = `pow(c, 2.2)`.

### 3.2 The editor-mode colours, decoded

`srgb_hex(c)` (`:54-56`) returns `tuple(((((c >> k) & 255) / 255.0) ** 2.2) for k in (16, 8, 0))` — the
**linear** value of a hex colour (the bytecode applies `/255.0` before the `**2.2`).

| constant | hex | sRGB | linear |
|---|---|---|---|
| `sunColor` | `0xFFF0D8` | (255,240,216) | (1.0000, 0.8751, 0.6941) |
| `hemiSky` | `0xDFEFFF` | (223,239,255) | (0.7445, 0.8671, 1.0000) |
| `hemiGround` | `0x4A4036` | (74,64,54) | (0.0658, 0.0478, 0.0329) |
| `fogColor` | `0xB9D3E3` | (185,211,227) | (0.4936, 0.6592, 0.7742) |
| water-part tint | `0xA9D8EE` | (169,216,238) | (0.4045, 0.6941, 0.8592) |
| sea | `0x1F5F80` | (31,95,128) | (0.0097, 0.1139, 0.2195) |
| river/lake | `0x357FA3` | (53,127,163) | (0.0316, 0.2158, 0.3736) |

After the `· 2.6/π` scale the editor sun is (0.8276, 0.7243, 0.5744). A fully lit up-facing surface in
editor mode therefore receives `albedo · ((0.7445,0.8671,1.0)·0.6/π + 0.4 + sun)` ≈
`albedo · (0.542, 0.566, 0.591 + 0.83·N·L)` — **INFERRED** from `ambientAt`'s mode-0 expression.

### 3.3 Does it use the shipped Anno ambient graphs?

**Partly — and this is the important answer.**

- **Editor mode (the default) does not.** Every number is a literal in `desktoprender.py`
  (§3.2) or in `desktopshaders.py`. Nothing is read from `ambientsettings/*.xml`.
- **`game_light` mode does not either.** `islands/gamelook.py:1` states it outright:
  *"The sun, the sky light (nine spherical-harmonic coefficients), the sky colours and the exposure are
  the Roman daytime values of the spec, section 6, **worked out from the ambient's settings by a model
  of the game's atmosphere: inferred, not measured in game**."* `look()` (`gamelook.py:87-93`) returns
  those module constants verbatim:

  ```
  SUN_ELEVATION  = 58.0                       (:22)
  SUN_DIFFUSE    = (4.45, 4.05, 3.47)         (:23)
  SKY_ZENITH     = (0.13, 0.33, 0.77)         (:24)
  SKY_HORIZON    = (1.26, 2.31, 2.83)         (:25)
  SKY_SH         = ((1.92,2.573,3.579), (-0.847,-0.274,0.776), (0.05,0.082,0.127),
                    (0.018,0.022,0.041), (0.028,0.042,0.069), (0.047,0.072,0.119),
                    (0.18,0.376,0.517), (0.02,0.024,0.036), (0.252,0.538,0.75))   (:26)
  AMBIENT_FACTOR = 0.7                        (:37)
  EXPOSURE       = 0.55                       (:38)
  LUT_SIZE       = 32                         (:19)
  ```

  The one thing it *does* read from the install is the **grade LUT** (`lut_path` / `read_lut`,
  `gamelook.py:185-270`) and, separately, the `<Water>` block. The LUT's own size is not even taken on
  trust: `_lut:791` derives the cube edge as `round(len(payload)/12)**(1/3)`.
- **Across the whole view**, the shipped inputs are the ambient's `<Water>` block, the cube named by
  `<LUTTexturePath>`, and `rd3d`'s `WaterInfos` bytes — all three only in the `game_*` paths. Every
  other light, sky and water number is a literal.

**INFERRED:** the reference's SH9 evaluation (`shGetIrradianceAt`, §2.2) is the *form* of the game's sky
light, but the coefficients are the reference author's Roman-daytime estimate. Treat the formula as
evidence and the numbers as a guess.

### 3.4 Shadow map

REFERENCE FACT, `_shadow_pass` (`:641-677`):

```
 644  tex = ctx.depth_texture(SHADOW_SIZE, SHADOW_SIZE)        # SHADOW_SIZE = 2048  (:39)
 645  tex.compare_func = '<='
 649  reach = min(400.0, max(40.0, distance * 0.9))
 652  lview = look_at(target + sun * reach * 2, target)
 653  matrix = ortho(reach, 1.0, reach * 4) @ lview             # half-extent, near, far
 655  fbo.clear(depth=1.0)
 658  for b in batches: skip if key[0] in ('grass','markers') or not parts or not count
 662    skip WATER_SHADER parts
 676    vaos['depth'].render(instances=b.count)
```

- One 2048² depth map, orthographic, **re-fitted every frame** to the camera's pivot and distance.
- Casters: every opaque and banner model part; **grass and markers never cast**, water-shader parts
  never cast.
- Receivers: terrain, models (not `kind == 1`), plain water — all through `shadowAt`.
- PCF: 3×3, normal offset `n·0.04`, depth bias `−0.0008`, out-of-frustum returns 1.0.
- The terrain does **not** cast (it is not in `self.batches`). **INFERRED:** hills therefore cast no
  shadow on themselves or on the sea; only props do.

### 3.5 Fog

REFERENCE FACT, `_set_light:607`:

```
near, far = lt.get('fog', (self.size * 1.6, self.size * 4.0))
```

then `fogged()` = `mix(c, fogColor, smoothstep(near, far, length(world - eye)))` — **radial** distance
from the eye, linear-smoothstepped, colour = the sky horizon. For a 511-unit island that is
near 818, far 2044 world units, i.e. fog only bites when zoomed far out. There is no height fog, no
fog density, no sun-directional in-scatter.

### 3.6 Tone mapping, exposure, gamma — summary

| mode | curve | exposure | encode |
|---|---|---|---|
| editor | three.js ACES (`inM`/`rrt`/`outM`, `c *= exposure/0.6`) | 1.05 | exact sRGB |
| game | `pq(TO2020·c·0.02)` → 32³ LUT → `lows()` → `acesGame` | `look['exposure']` | exact sRGB |
| 2070 | Uncharted-2 `F(x)/F(2)` after `min(c,2)` → mood mix | — | exact sRGB |

No eye adaptation, no auto-exposure, no bloom, no vignette, no chromatic aberration, no AA other than
the 4× MSAA.

---

## 4. Camera

### 4.1 Projection

`perspective(fov_y, aspect, near, far)` (`desktopcamera.py:12-21`) is the standard GL matrix:
`f = 1/tan(fov_y/2)`, `m[0][0] = f/aspect`, `m[1][1] = f`, `m[2][2] = (far+near)/(near−far)`,
`m[2][3] = 2·far·near/(near−far)`, `m[3][2] = −1` — right-handed, looking down **−z**. The array is
built row-major and `gl(m)` transposes it before upload (`:45-47`, *"A row-major matrix as GLSL reads it
(column-major)"*), so GLSL sees the standard column-major form.

`OrbitCamera.proj` (`:70-72`):

```
far  = max(4000.0, distance * 8)
near = max(0.1, distance / 500)
return perspective(fov, aspect, near, far)
```

`aspect` is `w/h` of the **render target**, computed in `render:704` from the un-scaled `size`, so the
projection is correct even when the scene is rendered at reduced resolution.

### 4.2 Orbit model

| field | default | evidence |
|---|---|---|
| `yaw` | **−135°** | `__init__:58` `radians(-135)` |
| `pitch` | **45°** | `:58` `radians(45)` |
| `fov` | **45°** (vertical) | `:59` `radians(45)`; `IslandView3D.fov = 45.0` (`desktopview.py:201`) |
| `distance` | constructor arg; `300` in the bare widget, `size*1.1` after `load` | `desktopview.py:184`, `:229` |
| `speed` | 1.0 | `:60` |
| `MIN_DISTANCE` | **4.0** | `:53` |
| `PAN_NEAR` | **30.0** | `:54` |
| pitch clamp | **3° … 88°** | `turn:79` |
| `turn` sensitivity | 0.008 rad/px = **0.458°/px**; `yaw -= dx·0.008`, `pitch += dy·0.008` | `:77-79` |
| `pan` | `k = speed·distance·0.0015·max(1, PAN_NEAR/max(distance·0.001,1))**0.5`; `target -= (right·dx + ahead·dy)·k` | `:81-85` |
| `zoom` | `distance = clamp(distance·0.88**(steps·speed), MIN_DISTANCE, 5000)`; when already `≤ MIN_DISTANCE·1.25` it instead creeps the pivot forward by `2.0` units; otherwise `target += (towards−target)·(1 − new/old)` (dolly to cursor) | `:87-96` |

`eye` (`:62-65`):

```
offset = (cos(pitch)·sin(yaw), sin(pitch), cos(pitch)·cos(yaw))
eye    = target + offset * distance
```

### 4.3 Fit-to-island

REFERENCE FACT, `IslandView3D.load` (`desktopview.py:228-230`):

```
camera = OrbitCamera((size/2, max(0.0, float(np.median(session.heights))), size/2), size * 1.1)
```

So: pivot at the island's **centre**, at the **median** terrain height (not the mean, not the max);
distance **1.1 × the island's world size**; yaw −135°, pitch 45°, fov 45°.

`focus_on(entries)` (`:399-408`) re-frames on a selection:
`target = (min+max)/2` of the entries' positions expanded by `_radius(e)` (the batch's bounding radius,
`4.0` when unknown, times the entry scale), and
`distance = max(8.0, |hi − lo|) * 1.2`.

`go_to(x, z, distance, turn)` (`:410-412`) → `OrbitCamera.look(point, distance, yaw_deg)`, which sets
`pitch = atan2(0.6, hypot(0.4, 0.6))` = **39.762°** and `yaw = atan2(0.4, 0.6) + radians(yaw_deg)` =
**33.690° + yaw_deg** (`:98-102`).

**INFERRED limits of this fit:** it is a pure `distance ∝ size` rule with no FOV, aspect or
bounding-sphere term, so on a narrow (portrait) viewport the island's corners leave the frame, and on a
very wide one the island sits small. There is also no `distance` clamp against `far`: at
`distance = size·1.1`, `far = max(4000, 8·distance)` is always ≥ the island, so nothing clips.

### 4.4 Rays and ground hits

`OrbitCamera.ray(x, y, w, h)` (`:104-112`): invert `matrix(w/max(1,h))`, unproject `(nx, ny, −1, 1)` and
`(nx, ny, 1, 1)`, divide by `w`, return `(origin, normalize(b − a))`, with
`nx = 2x/w − 1`, `ny = 1 − 2y/h` (top-left origin). `ground_hit` (`:115-…`) marches that ray against
the editor's height grid with a local `h_at` sampler — the CPU counterpart of the water shader's
`tHeight` lookup.

---

## 5. Material sampling — what the ground actually reads

**Short answer: neither MaterialIDs2/MaterialAlphas2 directly nor a baked atlas by default.** The
default path samples the *editor's own per-material weight grid* plus a *per-material diffuse/normal
texture array*; the game's material maps are used only in the optional `game_ground` mode, and only
after a CPU reduction to one coverage value per material.

### 5.1 Mode 1 — the editor's weights (default)

`_sync_ground:456`:

```
_weights_tex = ctx.texture_array((n, n, len(s.ground_ids)), 1, s.weights.tobytes())
_weights_tex.repeat_x = _weights_tex.repeat_y = False
```

`n = s.weights.shape[1]`, and `s.weights` is the edit session's paint state: one **uint8 weight per
material per height sample**, `[layer][z][x]`. It is uploaded whole on the first frame and then
patched per brush rectangle (`:460-461`, `texture_array.write(block, viewport=(x0, z0, 0, w, h, layers))`).

`TERRAIN_FS` mode 1:

```glsl
vec3 c = vec3(0.0), m = vec3(0.0); float sum = 0.0;
for (int k = 0; k < 32; k++) {
    if (k >= layers) break;
    float w = texture(weights, vec3(g / islandSize, float(k))).r;
    if (w < 0.004) continue;
    float rep = repeat_[k];
    vec3 uv = vec3(g / rep, float(k));
    c += w * L(textureGrad(diffuse, uv, gdx/rep, gdy/rep).rgb);
    m += w * (textureGrad(normals, uv, gdx/rep, gdy/rep).xyz * 2.0 - 1.0);
    sum += w;
}
if (sum > 0.0) {
    float cover = clamp(sum * 4.0, 0.0, 1.0);
    base = mix(base, c / sum, cover);
    gn = normalize(mix(vec3(0.0,0.0,1.0), m / sum, cover));
}
```

Note the two ad-hoc terms: the `0.004` cut-off and `cover = clamp(sum*4, 0, 1)`. The latter is
**INFERRED** to be a stand-in for "the brush has not covered this texel yet", and it makes a
half-painted texel a blend with the albedo/brown-green fallback.

### 5.2 Mode 2 — 117's bake (`game_ground`)

The data is built on the CPU, in `IslandEditor.ground_coverage` (`islandeditor.py:455-469`), from the
game's material maps:

```
462  mids, alpha = self.view.coverage()
467  c = np.where(mids == m['id'], alpha, 0).sum(axis=0)[:width*step, :width*step]
468  layers.append(np.clip(c.reshape(width, step, width, step).mean(axis=(1, 3)), 0, 1))
```

and `IslandView.coverage` (`islandview.py:167-176`) is the 6-slot, 5-bit unpack of
`materialmaps/0/matid.dds` + `matalpha.dds` (`material_maps`, `:158-165`):

```
174  up    = np.repeat(np.repeat(ids, block, 0), block, 1)            # block = alphas.rows // ids.rows
174  mids  = np.stack([(up >> (5*s)) & 31 for s in range(6)])          # material id per slot
175  alpha = np.stack([((al >> (5*s)) & 31).astype(float32) / 31 for s in range(6)])
```

So **MaterialIDs2/MaterialAlphas2 are read, but reduced to one float per material per texel**, box-
filtered down to the height-grid resolution, and uploaded as a `sampler2DArray` (`coverage`). The
shader then applies the game's layering rule:

```glsl
vec3 c = vec3(0.2), m = vec3(0.0,0.0,1.0);
for (int r = 0; r < 32; r++) {
    if (r >= layers) break;
    int k = rank[r];
    float cv = texture(coverage, vec3(g / islandSize, float(k))).r;
    if (cv < 0.001) continue;
    float rep = repeat_[k];
    vec3 uv = vec3(g / rep, float(k));
    vec4 d = textureGrad(diffuse, uv, gdx/rep, gdy/rep);
    float s = sharp[k];
    float f = clamp(s * (clamp(d.a, 0.0, 1.0) - 1.0) + (s + 1.0) * cv, 0.0, 1.0);
    float a = f * f * (3.0 - 2.0 * f);
    c = mix(c, L(d.rgb), a);
    m = mix(m, textureGrad(normals, uv, gdx/rep, gdy/rep).xyz * 2.0 - 1.0, a);
}
base = c; gn = normalize(m);
```

`rank` is the material order (`mats[i].get('order', i)`, sorted), `sharp` the material's `sharpness`
(default 1.0). `f` is `clamp(s·(d.a−1) + (s+1)·cv, 0, 1)` — the coverage term with the diffuse **alpha
as a detail mask** — and `f·f·(3−2f)` is `smoothstep(f)`, applied before the mix. **INFERRED:** the
`(d.a − 1)` term is what makes a material with a soft alpha edge (a blend/dirt texture) recede where its
own mask is low, i.e. it is the reference's reading of the game's "alpha is a mask, not opacity" rule.

### 5.3 Mode 3 — 2070's chunk layers (`look2070`)

`editor.ground2070()` returns `(info, alpha)` with `info = {'side', 'layers', 'slots', 'per'}`; the
shader indexes a `usampler2D slots2070` at `(chunk.x*24 + k, chunk.y)` and blends up to 24 layers per
17×17-texel chunk with

```glsl
float a = k == 0 ? 1.0 : 5.0*(d.a - 1.0) + 6.0*texture(alpha2070, vec3(covUV, float(k))).r;
```

That `5·(d.a−1) + 6·coverage` is a fit, not an engine formula — the shader comment calls it *"raw gamma
values (rendering-2070 2.2)"*.

### 5.4 Mode 0 — the baked atlas

`editor.albedo_png()` (`islandeditor.py:476-…`) is a PNG produced by `IslandView.albedo(res_per_tile)`
(`islandview.py:195-217`): a top-down CPU bake of the ground from the game's material maps and the
material textures, at `max(1, min(8, ALBEDO_MAX // max(1, size)))` pixels per tile with
`ALBEDO_MAX = 2048` (`islandeditor.py:34`, `:482`). It is uploaded as `GL_SRGB8` and sampled with
`texture(albedo, g/islandSize)`. **REFERENCE FACT:** this is the only "baked atlas" in the view, and it
is used as the *fallback / first-frame* image, not as the steady-state surface.

### 5.5 Models

`ModelLibrary._flatten` (`desktopmodels.py:205-232`) resolves a model config into parts through
`editor.model(cfg)` and reads each part's `diffuse`, `normal`, `color`, `flow`, `flipbook`,
`position/rotation/scale`, recursing into `files` up to `MAX_DEPTH = 4`. Meshes come from
`editor.mesh_glb(path)` (the editor's own GLB export of the RDM) or `editor.banner(path)`; textures from
`editor.texture_png(path, normal=…)`. There is **no** specular, roughness, metalness, emissive-map or
opacity-map lookup — a part is diffuse + normal + a scalar `emissive` + a vec3 `tint`.

---

## 6. What the reference does differently and we should copy

Each item is marked **REFERENCE FACT** (the behaviour is proven) or **INFERRED** (the benefit is a
judgement).

1. **Two-pass water as a transmittance multiply plus an additive in-scatter**
   (**REFERENCE FACT**). `WATER_GAME_FS` returns `(1−F)·T` in pass 0 with blend
   `(DST_COLOR, ZERO)` and `(1−F)·inscatter + F·(spec + sky)` in pass 1 with `(ONE, ONE)`. This is a
   clean, order-independent way to get absorption without sorting, and it needs no depth pre-pass. Our
   water is a single blended quad with a shallow→deep lerp (`Dx12Viewer.cs:732-737`, `water_ocean.fx:443`).
   **INFERRED:** adopting the two-pass structure (and the `meanAbs` integral) would take our water from
   "tinted glass" to the engine's look while staying within `water_ocean.fx`'s documented model.

2. **Absorption expressed as `log(100)/ViewDepth · normalize(1 − colour)`**
   (**REFERENCE FACT**, `WATER_GAME_FS`: `aD = log(100.0)/viewDepth * absHue(colDeep)`,
   `absHue(c) = normalize(1 − c)`). The `log(100)` is not a free tuning number: it makes
   `exp(−ViewDepth · aD) = 0.01`, i.e. it *defines* the shipped `<ViewDepth>` as "the distance at which
   99 % of the deep colour has been absorbed". So the pair
   `<WaterColorDeep>` + `<ViewDepth>` becomes a physically-scaled extinction coefficient with no extra
   constant — exactly the kind of derivation our `Water.cs` currently lacks. **INFERRED:** worth
   copying as the definition of "how fast the deep colour is reached".

3. **The `WaterInfos` map as a coastal input — the data, not the formula**
   (**REFERENCE FACT**): the ocean's opacity is driven by the shipped `WaterInfos` `depth` (`.r`) and
   `beach` (`.b`) bytes, `kf = clamp(depthY · (2 + min(30, 20·info.r² + 20·(1−info.b))), 0, 1)`. The
   *inputs* are shipped data and we read `WaterInfos` nowhere in our water path, so wiring it is a real
   gap. The *formula* is the reference's own fit (2, 20, 30, 20 are its numbers) — see §7 item 16.
   **INFERRED:** take the data, derive the falloff from `water_ocean.fx`, not from this expression.

4. **Analytic wave normal with an `fwidth` anti-shimmer clamp**
   (**REFERENCE FACT**): `grad *= clamp(1 − length(fwidth(p))·1.5, 0, 1)` flattens the normal where the
   wave frequency is below one pixel. That is a one-line, correct solution to the classic "water
   sparkles at distance" artefact. **INFERRED:** copy verbatim; it costs nothing.

5. **`textureGrad` with ground-space derivatives for tiled terrain textures**
   (**REFERENCE FACT**): every `diffuse`/`normals` fetch in `TERRAIN_FS` passes `gdx/rep, gdy/rep`,
   derived from the *tile-space* coordinate, not the perspective UV. This removes the anisotropic
   over-blur at grazing angles that plain `texture()` produces on a tiled ground. **INFERRED:** if our
   terrain splat ever uses hardware mips, this is the correct derivative to feed it.

6. **Height-derived terrain normals**
   (**REFERENCE FACT**): `normal = normalize(gradient(heights, step) → (dx, 1, −dz))`. Our
   `TerrainNormals.cs` computes normals from the built triangles; the reference's form is the exact
   analytic surface normal of the height field at each sample and is trivially reproducible.
   **INFERRED:** useful as a cross-check oracle when validating `TerrainNormals.cs`, not as a
   replacement.

7. **`alpha = 0.35` cut-out for both colour and shadow**
   (**REFERENCE FACT**): the same threshold in `MODEL_FS` (`if (kind != 1 && base.a < 0.35) discard`) and
   `DEPTH_FS` (`if (textured && texture(...).a < 0.35) discard`), so a leaf casts exactly the shadow its
   visible silhouette implies. **INFERRED:** if our prop pass uses a different alpha-test value for
   colour and shadow, this is the value the reference converged on.

8. **`m.y = -m.y` on every shipped normal map**
   (**REFERENCE FACT**, `MODEL_FS`: *"Anno's normal maps are DirectX-style (green down)"*). A single
   line, and a common source of inverted lighting. **INFERRED:** worth asserting in our DDS/normal
   path rather than per-shader.

9. **A 24-bit instance-ID pick buffer with a 1×1 narrowed projection**
   (**REFERENCE FACT**, `PICK_FS` + `Renderer.pick:1037-1049`). Picking costs one scene draw into a
   single pixel, works for every instanced part, and needs no per-object CPU bounds test. We have no
   picking at all. **INFERRED:** the right technique if we ever add object selection, and cheaper than
   ray-vs-mesh.

10. **Incremental terrain upload**
    (**REFERENCE FACT**, `_update_terrain:295-297`: only the changed row band is rewritten, at
    `offset = j0·width·24`). **INFERRED:** if our height edits re-upload the whole page today, this is
    the pattern to copy.

---

## 7. Where the reference is only a preview approximation — do **not** copy

The rule this section enforces: **the reference's defaults are the reference's behaviour, not game
data.** Under the project's "no hardcoded content" rule a value that describes the island, its
materials or its look must come from the shipped data at run time; the only permitted literals are a
binary-format constant, a neutral identity for missing data (printed as `RenderOmission`), or a viewer
rendering rule derived from the frame. Everything below is one of the reference's *content* numbers, so
copying it into our viewer would be a defect even where it looks right.

1. **Its light constants.** Editor mode is a hand-picked sun/sky/fog set (`0xFFF0D8·2.6/π`, hemi
   `0xDFEFFF`/`0x4A4036`, `envLight 0.4`, fog `1.6·size … 4·size`). `game_light` mode is worse for our
   purposes: `gamelook.py:1` says its sun, SH9, sky and exposure are **inferred**, not measured. Our
   viewer reads the shipped ambient (`AmbientSettings.cs`). **Copying either branch would replace
   shipped data with a guess — the exact failure `AGENTS.md` forbids.**

2. **The SH9 coefficients.** The *evaluation* (§2.2) is a legitimate formula; the nine numbers in
   `gamelook.py` are a Roman-daytime estimate. Use the formula, never the constants.

3. **The 0.2 / 0.05 / 0.3-0.25-0.18 ground bases.** `vec3(0.2)` (mode 2), `vec3(0.05)` (mode 3),
   `mix((0.3,0.25,0.18),(0.16,0.25,0.09), y/8)` (mode 0) and `vec3(0.35)` for an untextured model are
   invented. They exist so the blend has something under it before the first material lands.

4. **`cover = clamp(sum·4, 0, 1)` and the `0.004` / `0.001` cut-offs** in modes 1 and 2. These are
   tuning numbers, not engine rules; the game sums alphas over slots and lays materials down in the
   set's order.

5. **`sharpness` defaulting to 1.0 and `repetition` defaulting to 4.0** (`_bind_ground:836`, `:839`).
   If a material set omits the field, the reference invents a value. Ours must print `RenderOmission`
   and use the neutral 1.0, as `AGENTS.md` requires.

6. **`GRASS_FAR = 220`** (`desktoprender.py:41`) and the "grass is just a model" model. The shipped
   `PropFadeDistanceMultiplier` and the per-type fade (`docs/anno1800/ANNO1800-11-VEGETATION.md` §3.1, used by
   `EngineQualitySettings.cs`) are the engine's rule; 220 is a preview cut.

7. **No LOD, no pages, no frustum culling, `CULL_FACE` off, everything submitted every frame.** A
   1024² terrain VBO and every instance drawn unconditionally is fine for one island on a desktop GPU
   and wrong for us. Our chunked/streamed terrain (`Terrain.cs:29`) is the engine's structure.

8. **The single ortho shadow map fitted to `clamp(0.9·distance, 40, 400)`, with terrain not casting.**
   The engine's map is partitioned (1–4 screen-space partitions, `docs/anno1800/ANNO1800-15-SHADOWS.md`); our
   `ShadowPass.cs` already implements the engine's 1-partition case with traced constants. The
   reference's `reach` heuristic and its "terrain casts nothing" are preview compromises.

9. **The water's rivers/lakes constants.** `gamelook.RIVER` / `LAKE` are module literals in the
   reference, not shipped data. Only the ocean's `<Water>` block is read from the install.

10. **The sky.** Three analytic gradients with a flat below-horizon colour. No sun disc, no aerial
    perspective, no cloud, no atmosphere. Ours (`SkyPass.cs`, `SkyAtmosphere.cs`) is derived from the
    shipped atmosphere.

11. **The finish.** Three hardcoded grades, no bloom, no SSAO, no eye adaptation, MSAA-only AA, and a
    LUT path that is *optional* (`hasLut ? texture(lut,l) : c` — "no cube read yet: ungraded"). Our
    post chain is the engine's `posteffect_aa_bloom.fx` + eye adaptation.

12. **The camera fit.** `distance = size·1.1`, `target = (size/2, median height, size/2)`, fixed 45°
    FOV and 45° pitch, with no aspect or bounding-sphere term. This is a *viewer rendering rule* (a
    preview fit), not shipped content — and it is weaker than ours: `Camera.cs Frame`/`FitDistance`
    already fits the measured island bounds to both the vertical and horizontal half-FOV, and
    `ViewerApp` then applies the shipped `camera.xml` preset. Do not replace it.

13. **The x mirror.** The whole view is built mirrored (`x = size − x`) and therefore needs
    `CULL_FACE` off, a per-fragment normal flip and `m.y = −m.y` bookkeeping. That is a presentation
    choice for matching the page's 2D map, not an engine behaviour. **Do not mirror geometry to adopt
    any of the above.**

14. **The GLB detour.** Model meshes are read from the editor's own `mesh_glb()` export and textures
    from PIL-decoded PNGs. We read RDM/`.tmc` and DDS directly (`RdmMesh.cs`, `DdsTexture.cs`); routing
    through an export step would add a lossy stage for no gain.

15. **Explicitly missing in the reference**, by its own docstring (`desktopmodels.py:1`): *"Not yet:
    animation (the parts stand still), particle effects."* No skeletal animation, no flipbook beyond
    water parts, no particles, no decals, no wind.

16. **The `WaterInfos` coastal-fade expression.** `2 + min(30, 20·r² + 20·(1−b))` is a four-literal
    fit. `WaterInfos` itself is shipped data worth reading (§6 item 3), but the mapping from its bytes
    to an opacity must come from `water_ocean.fx`, not from this expression.

---

### Footnote: one arithmetic wrinkle worth knowing

`EditSession.size = (w − 1) // spt` is **integer** division (`editsession.py:182`) while
`terrain_vertices` spans `(w − 1) * step` = `(w − 1)/spt` exactly (`desktopgeometry.py:14`). For a
1024-sample island (`spt = 2`) that is `511` versus `511.5` world units, so the `islandSize` uniform
used for every ground UV is half a unit short of the geometry it is mapped onto. **REFERENCE FACT**
(both expressions quoted); **INFERRED:** the far edge's ground UV lands at 1.00098 and clamps, which is
invisible in practice but is a real inconsistency in the reference, not a value to reproduce.

---

## 8. Comparison table

| feature | reference behaviour | evidence | our viewer status |
|---|---|---|---|
| terrain mesh | one `width²` grid, `pos+normal`, `size−i·step` x-mirror, normals from `np.gradient` | `desktopgeometry.py:11-25`; `_upload_terrain:275-282` | chunked/streamed VB + IB, residency by camera (`Terrain.cs:29-45`) — **ours is the engine's structure** |
| terrain LOD / pages | **none**; only a source decimation `hm[::2]` when `(w−1)//2 > 512` | `islandeditor.py:33,369-371`; scan: 0 hits for `lod\|frustum` in the 13 desktop dumps | height pages + chunk residency (`TerrainHeightPages.cs`, `Terrain.cs`) |
| ground composition | 4 modes: weights / 117 bake / 2070 slots / albedo PNG | `_bind_ground:812-819`; `TERRAIN_FS` | per-pixel `MaterialIDs2`/`MaterialAlphas2` + engine `terrain_baking.fx` blend (`Dx12Viewer.cs:374-529`) |
| material sampling | **CPU-reduced** coverage per material, then `sampler2DArray`; MaterialIDs2 only in mode 2 | `islandeditor.py:455-469`; `islandview.py:158-176` | direct 6×5-bit unpack per pixel — **ours is higher fidelity** |
| material textures | `sampler2DArray`, resized ≤1024², `pow(2.2)` by hand, `textureGrad` | `_layer_pixels:247-250`; `_sync_ground:444-449` | DDS decode at the shipped edge; slices resampled to the array's common (largest shipped) edge, engine sampler (`TerrainMaterialColors.cs`, `Dx12Viewer.cs:5433-5457`) |
| specular / gloss | **absent everywhere** (0 hits for `specular\|roughness\|gloss` in 2.6 MB of dumps) | §2.11 | engine PBR: prefiltered cube + specular (`Dx12Viewer.cs:208-209,689-691`) |
| lighting | Lambert + hemi/SH ambient + one shadowed sun; three looks | `LIGHT` (`desktopshaders.py:9`); `light():542-589` | shipped ambient + engine lighting (`AmbientSettings.cs`, `Dx12Viewer.cs:646-647`) |
| sun direction | editor `normalize(120,200,−80)`, 54.204° elevation | `desktoprender.py:42-47` | shipped ambient (`AmbientSettings.cs`) |
| ambient source | editor constants; `game_light` = **inferred** Roman values | `desktoprender.py:578-589`; `gamelook.py:1` | shipped `ambientsettings/*.xml` |
| shadow map | one 2048² ortho, re-fitted per frame, `reach=clamp(0.9·d,40,400)`, 3×3 PCF, terrain never casts | `_shadow_pass:641-677` | one 2048² partition, engine-derived constants (`ShadowPass.cs:13-25`) |
| fog | radial `smoothstep(1.6·size, 4·size)`, colour = sky horizon | `_set_light:607`; `fogged()` | engine fog from the shipped ambient, `RenderOmission` when absent (`Dx12Viewer.cs:65`) |
| tonemap / exposure | 3 hardcoded finishes (three.js ACES / LUT+ACES / U2), exposure 1.05 or LUT-driven | `FINAL_FS`; `light():588` | engine `ToneMappingLite` + LUT + exposure + eye adaptation (`Dx12Viewer.cs:1075-1312`) |
| gamma | exact sRGB piecewise curve in `FINAL_FS` | `FINAL_FS: srgb()` | engine `GammaAdjust`/`LinearToGamma` |
| bloom / SSAO / AA | none / none / 4× MSAA only | `_targets:626-630`; `FINAL_FS` has one input | bloom chain + eye adaptation (`Dx12Viewer.cs:1082+`); AA per `docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md` |
| camera projection | 45° vertical FOV, near `max(0.1,d/500)`, far `max(4000,8d)` | `desktopcamera.py:70-72` | shipped `camera.xml` presets (`EngineCameraPreset.cs`) |
| camera fit | `target=(size/2, median height, size/2)`, `distance=1.1·size`, pitch 45°, yaw −135° — no aspect term | `desktopview.py:228-230`; `desktopcamera.py:58-59` | aspect-aware bounding-sphere fit of the measured island (`Camera.cs Frame`/`FitDistance`, vertical **and** horizontal half-FOV); preset supplies FOV/pitch |
| water | sea quad `−6·size … 7·size`, bed quad at `min(base)−0.5`, river ribbons, ear-clipped lakes | `_water:500-530` | one sea quad, seabed from the depth buffer, `water_ocean.fx:443` lerp (`Dx12Viewer.cs:732-737`) |
| water shading | plain: flat normal + `pow(cos,120)` glint; game: two-pass Beer-Lambert + GGX + Fresnel + sky reflect | `WATER_PLAIN_FS`; `WATER_GAME_FS` | single blended pass, no absorption/scatter/Fresnel (documented gap) |
| water constants | ocean from the shipped `<Water>` block; **rivers/lakes are literals** | `gamelook.py:98-119`, `:12` | `<WaterColorShallow>`, `<WaterColorDeep>`, `<ViewDepth>` from the ambient (`Water.cs:44-46`) |
| coast | no geometry; `WaterInfos` depth/beach bytes drive the ocean fade | `WATER_GAME_FS: kind==0` | not read in the water path |
| props | one instance matrix per entry, one draw per (part, batch); GLB from the editor | `_write_instances:389-407`; `desktopmodels.py:247-259` | RDM/`.tmc` direct (`RdmMesh.cs`, `PropModels.cs`) |
| grass | a model layer, culled at a fixed 220 world units | `render:729-732`; `desktoprender.py:41` | `.tmc` `GroundObjects`, coverage not applied (`Program.cs:247`), shipped fade multiplier |
| vegetation cards | `BANNER_VS` billboards, `corner · length(model[0])`, normal 30% toward the eye | `desktopshaders.py:202`; `MODEL_FS: kind==2` | prop models as meshes (`PropModels.cs`) |
| sky | full-screen triangle, 3 analytic gradients, flat below horizon | `SKY_VS/FS` (`:260`,`:268`) | shipped atmosphere (`SkyPass.cs`, `SkyAtmosphere.cs`) |
| animation / particles | **absent**, stated in the module docstring | `desktopmodels.py:1` | not implemented either (same gap) |
| picking | 24-bit instance-ID buffer, 1×1 narrowed projection | `PICK_FS`; `Renderer.pick:1037-1049` | terrain only: double-click unprojects a ray and takes the nearest triangle (Möller–Trumbore, `Dx12Viewer.OnDoubleClick`); no instance-ID buffer, so no object picking |
| draw scheduling | on demand: repaint only when `changed` or `animated` | `desktopview.py:_tick:291-293` | continuous frame loop (`ViewerApp.cs`) |
