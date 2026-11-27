# Anno 1800 island preview — decompiled, source-level

Game: 1800        Topic: preview
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

How the reference tool **`Anno1800IslandEditorPreview.exe`** pulls an Anno 1800 island and
produces its preview images. Every claim below is tied to a code object and line of the shipped
bytecode, or to a shipped data file.

**Evidence basis.** The `.pyc` files were disassembled with the repo's Python 3.14 dumper:

```
py -3.14 C:\Users\vadim\AppData\Local\Temp\opencode\pydecomp\dump314.py <file.pyc> <out.txt>
```

The dumps live in `C:\Users\vadim\AppData\Local\Temp\opencode\pydecomp\dis\` and are cited as
`<dump file>:<line>`. Source line numbers quoted as `islandview.py:104` are the `firstline` /
line-column numbers the disassembler prints next to each instruction, i.e. the original source
line. Shipped shader text is from
`C:\Users\vadim\AppData\Local\Temp\opencode\shaders-src\data\shaders\` (the engine's own `.fx`/`.fxh`).

**Scope.** The GUI shell of this build is `launcher.pyc`: `GAMES = ('anno1800',)` and
`sys.exit(run(island, mod, edits, GAMES, smoke))` (`launcher.dis.txt:40-41, 86-104`). The island
object is `othergames.island1800.Island1800`, built by
`A7mViewer.__init__` → `Files(GameFiles(tree))` → `_view(files, source)` →
`Island1800(files, source)` (`editor__a7mviewer.dis.txt:267-283`, `:371-375`). This document covers
that reader and the offline preview writer `islands.islandview.render_all`; the exe's interactive
3D view (`editor.desktop.desktoprender`) is a separate path and is noted only where it changes a
value (§2).

**Marking.** Statements that are arithmetic consequences of the bytecode are marked *derived*;
statements about intent or about a shipped file we did not re-measure are marked *inferred* or
*not measured here*. No value in this document was typed in from plausibility.

---

## 0. Two preview paths in one exe

| path | entry | what it produces |
|---|---|---|
| offline 2D | `islands.islandview.render_all(view, out, res_per_tile=4)` (`islands__islandview.dis.txt:8033`) | `top.png`, `oblique.png`, `lod.png`, `report.txt` |
| interactive 3D | `editor.desktop.desktoprender` frame writer (`editor__desktop__desktoprender.dis.txt:7796`) | a GL frame of the terrain + objects |

`render_all` is module-level API of `islandview`; **no caller of it exists in the shipped
bytecode** — a scan of every module disassembled in `...\pydecomp\dis\` (113 before
`launcher.pyc` was added) for the name `render_all` returns only `islandview.pyc` itself
(definition and docstring). It is the writer the module's docstring
describes (`islandview.dis.txt:12`), driven from a script that is not part of the PYZ. The GUI's
own "preview" is the 3D path. Both read the same `Island1800`, so the island pull (§1–§5) is
common.

`render_all` is **a 2D map preview, not a 3D renderer** — see §7.

---

## 1. `.a7m` → RDA members → `rd3d.data`, `gamedata.data`, `.a7minfo`

### 1.1 `_members(a7m)` — exact behaviour

`othergames/island1800.py:50-57` (`othergames__island1800.dis.txt:400-520`), decompiled exactly:

```python
def _members(a7m: bytes) -> tuple[RdaArchive, dict[str, bytes]]:
    with tempfile.NamedTemporaryFile(suffix='.a7m', delete=False) as fh:
        fh.write(a7m)
    try:
        arc = RdaArchive(fh.name)
        members = {e.path: arc.read(e.path) for e in arc}
    finally:
        os.unlink(fh.name)
    return arc, members
```

Instruction evidence: `NamedTemporaryFile(suffix='.a7m', delete=False)` (`:410-423`),
`fh.write(a7m)` (`:425-429`), `RdaArchive(fh.name)` (`:439-443`), the dict comprehension
`{e.path: arc.read(e.path) for e in arc}` (`:445-465`), `os.unlink(fh.name)` in the `finally`
(`:467-474`).

Consequences, all visible in those instructions:

* `.a7m` **is** an RDA archive. `RdaArchive` is iterable and yields entries with `.path`
  (`formats__rda.dis.txt:1386` names `__iter__`, `entries`, `read`).
* The dict is keyed by the member's **full path string as stored in the archive**, value = the
  member's bytes. Nothing is filtered — every member is read into memory.
* `arc` is returned *after* the temp file is unlinked, so it is a dangling handle. It is stored as
  `self.archive` (`:700`) and never used again; the `members` dict is what the reader consumes.
* This is a full decompress of the archive into RAM before anything is parsed.

### 1.2 What the reader takes out of it

`Island1800.__init__`, `island1800.py:63-86` (`othergames__island1800.dis.txt:638-881`):

| step | source line | instruction evidence |
|---|---|---|
| `path = a7m_path.replace('\\','/').lower()` | 65 | `:643-651` |
| `name = Path(path).stem` | 66 | `:653-659` |
| `folder = path.rsplit('/',1)[0] + '/'` | 67 | `:661-672` |
| `gamedata_dir = f'{folder}_gamedata/{name}/'` | 68 | `:674-684` |
| `raw_a7m = files.read(path)` | 69 | `:686-692` |
| `archive, members = _members(raw_a7m)` | 70 | `:694-701` |
| `versions = {n: filedb.version(members[n]) for n in ('gamedata.data','rd3d.data')}` | 71 | `:703-724` |
| `gd = filedb.read(members['gamedata.data'])` | 72 | `:726-734` |
| `rd = filedb.read(members['rd3d.data'])` | 73 | `:736-744` |
| `info = filedb.read(files.read(folder + name + '.a7minfo'))` | 74 | `:746-761` |
| `gm = gd.path('GameSessionManager')` | 75 | `:763-769` |
| `t = rd.path('Terrain')` | 76 | `:771-776` |

So the three data sources are **not** the same kind of thing:

* `gamedata.data` and `rd3d.data` are **members inside the `.a7m`** (a FileDB document each).
* `.a7minfo` is a **sibling file**, `<folder><name>.a7minfo`, resolved through `Files` — mod folder
  first, then the game archives (`islandview.py:61-65`, `:631-650`), *not* an `.a7m` member.
* the island's map images live under `<folder>_gamedata/<name>/`, e.g.
  `materialmaps/0/matid.dds` (`islandview.py:159-160`, `:1918-1929`).

`filedb.version(b)` returns 3 or 2 by the magic at the end of the document, else 1
(`formats__filedb.dis.txt:732-779`); `filedb.read(b)` parses any of the three layouts
(`formats__filedb.dis.txt:1274-1281`). `versions` is kept so `IslandFile1800.write` can write each
member back in the layout it was read in (`island1800.py:200-208`), i.e. the reader is
layout-agnostic and the writer is not the subject of this document.

**1800 vs 117 — the structural difference.** `Island1800.material_maps` **overrides**
`IslandView.material_maps`. 117 reads `materialmaps/0/matid.dds` + `matalpha.dds`
(`islandview.py:165`, `:1893-1902`); 1800 reads the arrays from `rd3d.data`
(`island1800.py:88-98`). The override's own docstring says it: *"1800 keeps them in rd3d, 117 in
its DDS files (its rd3d copies are smaller than the map and not what it draws)"*
(`othergames__island1800.dis.txt:923`).

---

## 2. Heights

### 2.1 Render heights — `Terrain/CoarseHeightMap`, int16 ÷ 256

`islandview.py:101-105` (`islands__islandview.dis.txt:1226-1275`). `Island1800` is an `IslandView`
subclass but **reimplements `__init__` without calling `super()`** and repeats the height block
verbatim at `island1800.py:76-80` (`othergames__island1800.dis.txt:771-820`):

```python
t  = rd.path('Terrain')
ch = t.find('CoarseHeightMap')
w  = ch.find('width').u32()
self.hm   = np.frombuffer(ch.find('map').data, '<i2').reshape(w, w).astype(np.float32) / 64
self.size = (w - 1) // 2
self.texels = t.find('MaterialMapWidth').u32() // self.size
```

Instruction proof of the two constants:

* `LOAD_SMALL_INT 64` / `BINARY_OP 11 (/)` — `othergames__island1800.dis.txt:809-810`.
* `LOAD_SMALL_INT 1` / `BINARY_OP 10 (-)` / `LOAD_SMALL_INT 2` / `BINARY_OP 2 (//)` —
  `:815-818`.

`heights()` divides once more:

```python
# island1800.py:100-102
return self.hm / HEIGHT_UNITS
```

with `HEIGHT_UNITS = 4.0` (`islands/islandgrid.py:10`, `islands__islandgrid.dis.txt:45-46`).

Therefore **raw int16 ÷ 64 ÷ 4 = raw ÷ 256 world units** — *derived*, and it is the 117 constant
`RawUnitsPerWorldUnit = 256` the engine uses for its own height encoding
(`docs/anno1800/audit/HARDCODE-AUDIT.md:76`). The height grid is `w × w` samples with `w = 2*size + 1`, rows = z
(`heights()` docstring, `othergames__island1800.dis.txt:1055`).

`size = (w-1)//2` is the island's span in world units: `active_rect` and the size classes are in
the same units (§2.3).

### 2.2 Game heights — `TerrainManager/HeightMap`, int16 ÷ 128

`island1800.py:104-108` (`othergames__island1800.dis.txt:1089-1137`):

```python
hm = self.gm.path('TerrainManager/HeightMap')
w  = hm.find('Width').u32()
return np.frombuffer(hm.find('HeightMap').data, '<i2').reshape(-1, w) \
         .astype(np.float32) / (HEIGHT_SCALE / 2)
```

`HEIGHT_SCALE` is defined in the module header:

```python
HEIGHT_SCALE = 64 * HEIGHT_UNITS          # island1800.py:32-33
```
`LOAD_SMALL_INT 64` / `LOAD_NAME HEIGHT_UNITS` / `BINARY_OP 5 (*)` /
`STORE_NAME HEIGHT_SCALE` (`othergames__island1800.dis.txt:113-116`).

So `HEIGHT_SCALE = 64 × 4.0 = 256` and `HEIGHT_SCALE / 2 = 128`; the bytecode pushes
`HEIGHT_SCALE`, `LOAD_SMALL_INT 2`, `BINARY_OP 11 (/)` and then divides the array by that
(`:1133-1137`).

**Why /128 and not /256:** the game's own `HeightMap` stores its int16 at **128 steps per world
unit**, while `CoarseHeightMap` stores 256 steps per world unit — the code divides each by its own
scale (`/64` then `/HEIGHT_UNITS` for the coarse map; `/HEIGHT_SCALE/2` for the game map). *Derived
from the two expressions:* for the same raw int16, `game_heights` is exactly **2×** `heights`. The
reason the game map is half as fine is *inferred* (it is the runtime's own grid, not the coarse
render grid); what is proven is the divisor.

Note the reshape is `(-1, w)` — the row count is inferred from the byte length, so this array need
not be square, unlike `CoarseHeightMap`.

`game_heights` is **not used by the 2D preview**. It is used by the exe's 3D path: the frame writer
reads `editor.game_heights`, `np.frombuffer(..., '<f4').reshape(width, width)` and hands it to
`_update_terrain(..., game_heights)` (`editor__desktop__desktoprender.dis.txt:7830-7885`). The 2D
renderer uses `heights()` / `hm` only.

### 2.3 `.a7minfo` — active rect and size class

```python
# island1800.py:110-112
tag = self.info.find('ActiveMapRect')
return struct.unpack('<4i', tag.data) if tag is not None else (0, 0, self.size, self.size)
```
(`othergames__island1800.dis.txt:1174-1199`; `'<4i'` is const 1 at `:1170`.)

`size_class()` (`island1800.py:114-117`, `:1241-1264`) unpacks it as `x0, z0, x1, z1` — the four
`STORE_DEREF` targets are `x0, z0, x1, z1` in that order (`:1244-1248`) — and returns the first
class whose bound both spans fit:

```python
SIZE_CLASSES = (('Small', 192), ('Medium', 272), ('Large', 384))   # island1800.py:31
next((n for n, m in SIZE_CLASSES if x1-x0 <= m and z1-z0 <= m), 'Large')
```
(`othergames__island1800.dis.txt:110-111` for the constant, `:1285-1305` for the generator.)

So 192/272/384 are **world units of island span**, the same unit as `size` and `ActiveMapRect`.

---

## 3. Material map — packing, `coverage()`, `weights()`, `albedo()`

### 3.1 Reading and reshaping (`Island1800.material_maps`)

`island1800.py:88-98` (`othergames__island1800.dis.txt:916-1022`):

```python
t = self.rd.path('Terrain')
n = t.find('MaterialMapWidth').u32()
m = n // t.find('MaterialIDBlockSize').u32()
ids, alphas = t.find('MaterialIDs2'), t.find('MaterialAlphas2')
if ids is None or alphas is None \
   or len(ids.data) != 4*m*m or len(alphas.data) != 4*n*n:
    return super().material_maps()          # 117 path: matid.dds / matalpha.dds
return (np.frombuffer(ids.data,   '<u4').reshape(m, m),
        np.frombuffer(alphas.data,'<u4').reshape(n, n))
```

Instruction proof: `m = n // MaterialIDBlockSize` (`:944-951`, `BINARY_OP 2 (//)`), the two length
guards `len(ids.data) != 4*m*m` and `len(alphas.data) != 4*n*n` (`:969-991`), `reshape(m, m)`
(`:1001-1010`) and `reshape(n, n)` (`:1011-1020`).

* `MaterialIDs2` is **one u32 per `MaterialIDBlockSize × MaterialIDBlockSize` block of texels** →
  a `(n/block)²` array.
* `MaterialAlphas2` is **one u32 per texel** → an `n²` array.
* Both are little-endian u32; the guard makes a truncated or wrongly-sized tag fall back to the 117
  DDS maps rather than producing a mis-shaped array.

### 3.2 Six 5-bit slots

`coverage()` (`islandview.py:167-176`, `:1999-2096`):

```python
block = al.shape[0] // ids.shape[0]                  # = MaterialIDBlockSize
up    = np.repeat(np.repeat(ids, block, 0), block, 1) # ids spread over their block
mids  = np.stack([(up    >> (5*s)) & 31        for s in range(6)])   # int ids
alpha = np.stack([((al   >> (5*s)) & 31).astype(np.float32) / 31
                  for s in range(6)])                                 # 0..1
```

Instruction proof: `block = al.shape[0] // ids.shape[0]` (`:2007-2016`), the double `np.repeat`
(`:2018-2030`), the two `range(6)` loops with `LOAD_SMALL_INT 5` / `BINARY_OP 5 (*)` (shift) /
`BINARY_OP 9 (>>)` / `LOAD_SMALL_INT 31` / `BINARY_OP 1 (&)` (`:2032-2058` for ids, `:2060-2092`
for alphas, `/31` at `:2083-2084`).

The bit layout is the engine's, unchanged: `functions_terrain_internal.fxh:54-87` unpacks the same
six 5-bit fields at shifts 0/5/10/15/20/25 and divides the alphas by 31. **The 5-bit split is why
material ids are 0..31**, which is the id range the texture arrays are indexed by (§10).

*derived sizes for a `n = 768`, `block = 2` map* (see §9 for why 768): ids `4·384² = 589,824 B`,
alphas `4·768² = 2,359,296 B`.

### 3.3 `coverage()` vs `weights()`

`coverage()` returns the raw per-slot alpha with **no layering** (its docstring, `:1997`: *"no
layering: the game sums a material's alphas over the slots…"*).

`weights()` (`islandview.py:178-192`, `:2139-2303`) turns the slots into a visible alpha-over:

```python
alpha[0] = 1                                   # :186
wts = np.zeros((6, n, n), np.float32)          # :187
remaining = np.ones((n, n), np.float32)        # :188
for s in range(5, -1, -1):                     # :189
    wts[s] = alpha[s] * remaining              # :190
    remaining -= wts[s]                        # :191
```

Instruction proof: `LOAD_SMALL_INT 1` / `LOAD_FAST alpha` / `LOAD_SMALL_INT 0` / `STORE_SUBSCR` =
`alpha[0] = 1` (`:2249-2252`); `range(5, -1, -1)` = `LOAD_SMALL_INT 5`, two `LOAD_CONST -1`
(`:2275-2279`); `wts[s] = alpha[s]*remaining` (`:2284-2289`); `remaining -= wts[s]`
(`:2291-2295`).

*derived:* slot 5 first, slot 0 last, so `wts[0] = Π(1−α₁…α₅)` and
`wts[s] = α_s·Π_{k>s}(1−α_k)` for s ≥ 1. **Slot 0 is the opaque base**; the higher slots composite
"over" it in descending slot order. This is a slot-order alpha-over, *not* the engine's rule (§10).

### 3.4 `albedo()` — per-material diffuse at `worldXZ / Repetition`

`islandview.py:195-217` (`:2348-2582`):

```python
mids, wts = self.weights()
step  = max(1, self.texels // res_per_tile)        # :198
mids  = mids[:, ::step, ::step]; wts = wts[:, ::step, ::step]
n     = mids.shape[1]
mats  = self.materials()
out   = np.zeros((n, n, 3), np.float32)
yy, xx = np.mgrid[0:n, 0:n].astype(np.float32) / (n / self.size)   # -> tiles == WS
for mid in np.unique(mids):
    m   = mats.get(int(mid))
    tex = self.texture(m['diffuse']) if m and m.get('diffuse') else None
    if tex is None:
        color = np.broadcast_to(np.array((1.0, 0.0, 1.0), np.float32), (n, n, 3))   # magenta
    else:
        rep = max(0.25, m['repetition'])           # :210
        ts  = tex.shape[0]
        u   = ((xx / rep) % 1 * ts).astype(int)    # :212
        v   = ((yy / rep) % 1 * ts).astype(int)    # :213
        color = tex[v, u]                          # :214
    wsum = np.where(mids == mid, wts, 0).sum(axis=0)   # :215
    out += color * wsum[..., None]                     # :216
return np.clip(out, 0, 1)                              # :217
```

Evidence for each constant: `step = max(1, texels//res_per_tile)` (`:2365-2372`), the strided
subsample (`:2374-2398`), `n/(n/size)` normalisation (`:2422-2441`), the magenta sentinel
`(1.0, 0.0, 1.0)` (`:2492-2494`), `max(0.25, repetition)` (`:2505-2510`), `u`/`v` (`:2519-2539`),
`tex[v, u]` (`:2541-2546`), the per-id sum of weights (`:2548-2560`), accumulate
(`:2562-2568`), `clip(0,1)` (`:2575-2582`).

Three things this fixes, and one it does not:

* The colour is the material's **diffuse texture sampled at `worldXZ / repetition`**, wrapped
  (`% 1`), indexed `tex[v, u]`. `xx`/`yy` are in **world units** (the grid is divided by
  `n / self.size`, and `size` is the span in WS), so `<Repetition>` is WS per texture tile.
* A material id with no `materials()` entry, or whose diffuse failed to decode, is painted
  **magenta (1,0,1)** — the tool's explicit "missing texture" sentinel, and the same sentinel our
  viewer uses for an unbound slice (`Dx12Viewer.cs:5427-5429`).
* The output resolution is capped by the **material map**, not by `res_per_tile`: `step` is at least
  1, so `n ≤ MaterialMapWidth`. At 2 texels/WS a 384-WS island yields 768², and
  `render_all(..., res_per_tile=4)` cannot exceed that.
* It does **not** use triplanar projection, normals or the diffuse alpha — it is a flat top-down
  composite (§10).

---

## 4. Material set — `terra_01.xml` and the per-material XMLs

### 4.1 Which set

`Island1800.__init__` (`island1800.py:83-84`, `othergames__island1800.dis.txt:850-871`):

```python
ms = t.find('MaterialSetFileName')
self.material_set = (ms.data.decode('utf-16-le').replace('\\','/') if ms is not None
                     else DEFAULT_MATERIAL_SET)
```
with `DEFAULT_MATERIAL_SET = 'data/config/engine/material_sets/terra_01.xml'`
(`island1800.py:28`, `:104-105`).

This matches the engine: `rd3d::CTerrainIsland::SerializeBinary 0x141dd6890` defaults to the same
path when the field is absent (`docs/anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md:80`, citing
`FileDb_ReadStringField(…, "MaterialSetFileName", …)`). The 117 `IslandView` does **not** have the
None check (`islandview.py:108` decodes unconditionally) — the 1800 reader is the more tolerant
one.

### 4.2 `<Material>` parsing

`IslandView.materials()`, `islandview.py:113-134` (`:1391-1602`):

```python
text = self.files.read(self.material_set).decode('utf-8', 'ignore')
out  = {}
for block in re.findall(r'<Material>(.*?)\r?\n</>', text, re.S):
    mid   = int(re.search(r'<ID>(\d+)</>', block).group(1))
    fname = re.search(r'<FileName>([^<]*)</>', block).group(1).replace('\\','/')
    rep   = float((re.search(r'<Repetition>([^<]*)</>', block) or [0,'4'])[1])
    sharp = float((re.search(r'<AlphaSharpness>([^<]*)</>', block) or [0,'1'])[1])
    out[mid] = {'file': fname, 'repetition': rep, 'sharpness': sharp, 'order': len(out)}
for m in out.values():
    try:
        mat = self.files.read(m['file']).decode('utf-8', 'ignore')
        d   = re.search(r'<DiffuseFileName>([^<]*)</(?:DiffuseFileName)?>', mat)
        m['maps'] = {k: v.replace('\\','/')
                     for k, v in re.findall(r'<(\w+)FileName>([^<]*)</(?:\1FileName)?>', mat)}
        m['diffuse'] = d.group(1).replace('\\','/') if d else None
    except Exception:
        m['maps'] = None; m['diffuse'] = None
```

Instruction evidence: the block regex `'<Material>(.*?)\\r?\\n</>'` with `re.S` (`:1417-1424`), the
`<ID>` `int(...)` (`:1429-1440`), `<FileName>` + `\\`→`/` (`:1442-1455`), `<Repetition>` with the
`'4'` fallback (`:1457-1475`), `<AlphaSharpness>` with the `'1'` fallback (`:1477-1495`),
`'order': len(out)` (`:1497-1510`), then the per-material read and the two regexes
(`:1524-1595`) with the `except Exception` → `maps=None, diffuse=None` (`:1612-1631`).

Details that matter:

* The set is **FileDB XML**, so blocks close with `</>`; the inner tags are `<ID>…</>`,
  `<FileName>…</>`, and the material file's maps close with `</>` or with their own name
  (`</(?:DiffuseFileName)?>`), both accepted.
* `<Repetition>` defaults to **4**, `<AlphaSharpness>` to **1** when the tag is missing. Those are
  the tool's defaults, and they are the only defaults in the whole material path.
* `order` is the **0-based position of the block in the file** — "the order the game lays the
  materials down in" (`:1398`). Duplicate `<ID>`s would overwrite the dict entry but still advance
  `len(out)`; no shipped set does that.
* Every `*FileName` map of the material is collected into `maps`
  (`DiffuseFileName`, `NormalFileName`, `SpecularFileName`, `HeightFileName`, …) — but only
  `diffuse` is used by the preview. `maps` exists for the editor's asset list, not for `albedo()`.
* A material whose `<FileName>` cannot be read (or which has no `<DiffuseFileName>`, e.g. a
  `Type 1` `.prp` vegetation entry) ends up `diffuse=None` → magenta in `albedo()`.

### 4.3 What `terra_01.xml` actually contains

Measured on the shipped file (`data/config/engine/material_sets/terra_01.xml`, 11,606 B) in
`docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md:1-93`: 37 `<Material>` entries, `Type 0` = ground
material XML (28 entries, ids 0…31), `Type 1` = a `.prp` vegetation prop (9 entries, ids 32…41 —
outside the 5-bit range by construction), `<Repetition>` 2…10, and the per-material files are
`moderate/m_beach_01.xml`, `texture_pool/a_hill_12.xml`, … (`TERRAIN-MATERIAL-SET.md:41-79`).

Consequence for the preview: the nine `Type 1` entries parse into `materials()` (they have `<ID>`
and `<FileName>`) but produce `diffuse=None` → magenta, because a `.prp` has no
`<DiffuseFileName>`. They can never appear in `MaterialIDs2` anyway (ids ≥ 32 do not fit 5 bits).

---

## 5. Texture resolution — `.psd` → `_0.dds` → RGB → resize → /255

`IslandView.texture()`, `islandview.py:136-156` (`:1674-1800`):

```python
if psd_path in self._tex_cache: return self._tex_cache[psd_path]
from PIL import Image
from models.textures import dds_to_png
dds_path = re.sub(r'\.(psd|png|tga)$', '_0.dds', psd_path)     # :144
try:
    data = self.files.read(dds_path)                            # :146
except Exception:
    self._tex_cache[psd_path] = None; return None               # :147-149
with tempfile.TemporaryDirectory() as tmp:
    src = Path(tmp) / Path(dds_path).name                       # :151
    src.write_bytes(data)                                       # :152
    img = Image.open(dds_to_png(src, Path(tmp))).convert('RGB').resize((size, size))  # :153
arr = np.asarray(img, dtype=np.float32) / 255                    # :154
self._tex_cache[psd_path] = arr                                 # :155
return arr
```

Instruction evidence: the regex `'\\.(psd|png|tga)$'` → `'_0.dds'` (`:1711-1718`), the `try/except`
around `files.read(dds_path)` returning `None` (`:1720-1727`, `:1802-1818`), `write_bytes`
(`:1751-1755`), `Image.open(dds_to_png(src, Path(tmp))).convert('RGB').resize((size, size))`
(`:1757-1774`), `np.asarray(..., dtype=float32) / 255` (`:1782-1792`), the cache store
(`:1794-1797`).

So:

* The **material XML names a `.psd`** (or `.png`/`.tga`); the shipped texture is the sibling
  `_0.dds` (`m_beach_01_diff.psd` → `m_beach_01_diff_0.dds`). The substitution is a plain
  extension replace, so a `.png` normal map also becomes `..._0.dds`.
* The DDS is decoded by **`models.textures.dds_to_png`**, which shells out to `texconv -ft png -o
  <dir> -y -nologo <src>` and returns `<stem>.png` (`models__textures.dis.txt:283-318`) — the
  engine-independent path this project already uses, not a hand-written DDS decoder.
* The image is forced to **RGB** and resized to `(size, size)` (the `size` argument of
  `texture()`, default 128; `albedo()` calls it with the default). PIL's default resize filter is
  used — no explicit filter is passed. **The preview's ground colour is therefore a 128² resample
  of each 256² shipped diffuse map**, while `lod.png`/`oblique.png` are unrelated to texture size.
* Values are **0..1 floats** (`/255`), which is why `albedo()` can `clip(out, 0, 1)` and
  `render_all` multiplies by 255 once at the end.
* Failure is cached as `None` and becomes the magenta sentinel upstream.

---

## 6. `shaded()` — hill-shade, water tint, coast lines

`islandview.py:219-236` (`:2610-2785`):

```python
alb  = self.albedo(res_per_tile)                        # :220
n    = alb.shape[0]                                     # :221
h    = self._resample(self.hm, n)                       # :222
gz, gx = np.gradient(h, 1.0 / res_per_tile)             # :223
normal = np.dstack([-gx, np.ones_like(h), -gz])         # :224
normal /= np.linalg.norm(normal, axis=2, keepdims=True)# :225
light  = np.array([-0.5, 0.8, -0.35])                   # :226
light /= np.linalg.norm(light)                          # :227
shade  = np.clip(normal @ light, 0, 1) * 0.75 + 0.35    # :228
img    = alb * shade[..., None]                         # :229
depth  = np.clip(-h / 20, 0, 1)                         # :231
water  = np.array([0.1, 0.28, 0.4])                     # :232
under  = h < 0                                          # :233
img[under] = img[under]*(0.65 - 0.55*depth[under]) + water*(0.35 + 0.55*depth[under])   # :234
self._draw_splines(img, n / self.size)                  # :235
return np.clip(img, 0, 1)                               # :236
```

Evidence: `np.gradient(h, 1.0/res_per_tile)` (`:2641-2650`; the unpack target order is
`(gz, gx)`, `:2649-2650`), `dstack([-gx, ones_like(h), -gz])` (`:2652-2666`), the norm along
`axis=2, keepdims=True` (`:2668-2678`), the light vector `(-0.5, 0.8, -0.35)` (`:2680-2687`),
`clip(N·L,0,1)*0.75 + 0.35` (`:2698-2710`), `alb * shade[...,None]` (`:2712-2716`), `-h/20`
(`:2718-2728`), water `(0.1, 0.28, 0.4)` (`:2730-2737`), `under = h < 0` (`:2739-2742`), the mix
(`:2744-2767`).

* The normal is the **height gradient** in world space, `(-∂h/∂x, 1, -∂h/∂z)`, sampled at
  `1/res_per_tile` WS spacing and bilinearly resampled from `hm` to the albedo grid by
  `_resample` (`islandview.py:275-282`, `:3269-3357`: `linspace(0, w-1, n)` → `x0 = clip(int(c),
  0, w-2)`, `t = c - x0`, lerp rows then columns).
* `shade = NdotL*0.75 + 0.35`, clamped before the multiply. It is a single fixed key light; there
  is no sun angle, shadow or ambient term from the game.
* Water is a **depth-graded tint**, not a surface: `depth = clip(-h/20,0,1)` grows from 0 at the
  waterline to 1 at 20 WS below, and the pixel becomes
  `img*(0.65 − 0.55·depth) + (0.1,0.28,0.4)·(0.35 + 0.55·depth)`.
* `_draw_splines(img, n/self.size)` paints the coast/river/lake splines from `gamedata`
  (`islandview.py:238-252`, `:2815-2984`): `River` = polyline in `(40,110,150)` width
  `max(1, mean(widths)·scale)`, `Lake` = polygon fill in the same colour, `CoastLine` = polyline in
  **`(230,40,40)`** width `max(2, int(scale))`. It converts the array to a PIL image, draws, and
  writes the array back (`:2971-2982`).

---

## 7. `render_all()` — the four outputs, and what kind of picture this is

`islandview.py:728-765` (`:8033-8356`):

```python
out.mkdir(parents=True, exist_ok=True)                          # :731
top = view.shaded(res_per_tile)                                 # :732
Image.fromarray((top*255).astype(np.uint8)).save(out/'top.png')  # :733
obl = view.oblique(top)                                         # :734
Image.fromarray((obl*255).astype(np.uint8)).save(out/'oblique.png')  # :735
n = view.size                                                   # :736
def to_img(h):                                                  # :738-740
    g = np.clip(np.nan_to_num(h, nan=-60) + 60, 0, 100) / 100
    return np.dstack([g, g, g])
tiles = [to_img(view._resample(view.hm, n))]                    # :745
levels = view.rd.path('Terrain/Levels').findall('#1')            # :746
for lod in range(2, len(levels)):                                # :747
    lh, cov = view.lod_heights(lod)                              # :748
    img = to_img(lh)                                             # :749
    flags = np.asarray(read_bits(levels[lod].path('HasMeshArray'), dtype=bool))  # :750
    node = n // flags.shape[0]                                   # :751
    has_nodes = np.repeat(np.repeat(flags, node, 0), node, 1)[:n, :n]           # :752
    img[~has_nodes & active] = (1, 0, 1)                         # :753  hole -> magenta
    img[cov & ~active]       = (1, 0, 0)                         # :754  outside -> red
    tiles.append(img)                                            # :755
cols = 4; rows_ = ceil(len(tiles)/cols)                          # :756-757
sheet = np.ones((rows_*(n+8), cols*(n+8), 3))                    # :758
… paste each tile at (r*(n+8), c*(n+8)) …                         # :759-761
Image.fromarray((sheet*255).astype(np.uint8)).save(out/'lod.png')# :762
report = view.check()                                            # :763
(out/'report.txt').write_text('\n'.join(report)+'\n', encoding='utf-8', newline='\n')  # :764
return report                                                    # :765
```

| output | what it is | pixels |
|---|---|---|
| `top.png` | `shaded()` — material-map albedo × hill-shade, water tint, coast lines | `n²` with `n = MaterialMapWidth // step`, `step = max(1, texels//res_per_tile)`; 8-bit RGB |
| `oblique.png` | the same colour array rendered as height columns, south→north | 1600×900 by default |
| `lod.png` | a 4-column sheet: LOD-2+ heightmap greyscale, magenta = hole, red = mesh outside the active rect | `4·(n+8)` wide |
| `report.txt` | `view.check()` lines — the engine traps this tool knows about | text |

`oblique()` (`islandview.py:284-308`, `:3405-3630`) is **not** a mesh renderer: it is a heightfield
column painter. Defaults `(width=1600, height=900, pitch=0.55, height_scale=1.0)`
(`:895-902`). Per heightfield row `z` (drawn from `n-1` down to 0, i.e. front to back), it computes
`base = (height-1) - (n-1-z)·(height - 0.15·height)/n`, `ys = base - h[z,cols]·(width/n)·height_scale·pitch·4`,
and fills the vertical span `[y0, ybuf[x])` with the row's colour, keeping a per-column depth buffer
(`ybuf`, `:3451-3459`, `:3515-3541`, `:3578-3608`). Water pixels are tinted
`c*0.35 + (0.1,0.28,0.4)*0.65` (`:3559-3576`). The sky is `(0.72,0.8,0.88)` (`:3430-3439`).

**This is a 2D map preview, not a 3D renderer.** No mesh, no camera matrix, no projection, no
lighting model beyond `NdotL*0.75+0.35`, no depth buffer in world space, no normal mapping, no
triplanar projection, no shadows. `oblique.png` is a per-column painter's-algorithm view of the
same top-down colour image; it exists so a human can see the relief, not so anything can be
measured from it.

---

## 8. Objects — `AreaManagerData` → `AreaObjectManager/<group>/objects`

`Island1800.objects()`, `island1800.py:119-129` (`:1342-1455`):

```python
out = []
for area in self.gm.path('AreaManagerData').findall('#1'):          # :122
    doc = filedb.read(area.find('Data').data)                       # :123
    for group in OBJECT_GROUPS:                                     # :124
        objs = (doc.path(f'AreaObjectManager/{group}/objects')      # :125
                or doc.path(f'{group}/objects'))
        for o in (objs.children if objs is not None else []):       # :126
            if not isinstance(o, filedb.Tag): continue              # :127
            if o.find('Position') is None: continue                 # :127
            out.append(_object(o, group))                           # :128
return out                                                          # :129
```

with `OBJECT_GROUPS = ('GameObject', 'EditorObject', 'NaturePreset', 'Prop')`
(`island1800.py:29`, `:107-108`).

Evidence: `findall('#1')` on `AreaManagerData` (`:1356-1366`), `filedb.read(area.find('Data').data)`
(`:1368-1377`), the group loop (`:1379-1382`), the two path forms (`:1384-1404`), `children`
(`:1406-1412`), the `isinstance(o, filedb.Tag)` filter (`:1417-1425`), the `Position`-required
filter (`:1426-1432`), the append (`:1434-1441`).

`_object()`, `island1800.py:132-141` (`:1485-1602`):

```python
orient = o.path('Mesh/Orientation')
scale  = o.path('Mesh/Scale')
cfg    = o.path('DynamicVariation/ConfigFilename')
return {
  'group':    group,
  'guid':     o.find('guid').u32() if o.find('guid') is not None else 0,
  'position': list(struct.unpack('<3f', o.find('Position').data)),
  'rotation': list(struct.unpack('<4f', orient.data)) if orient is not None else [0.0,0.0,0.0,1.0],
  'scale':    struct.unpack('<f', scale.data)[0] if scale is not None else 1.0,
  'cfg':      cfg.data.decode('utf-16-le').replace('\\','/') if cfg is not None else '',
  'name':     islandedits.object_name(o),
}
```

Evidence: the three `o.path(...)` lookups (`:1496-1509`), the dict keys and `guid` fallback 0
(`:1511-1528`), `'<3f'` on `Position` (`:1530-1542`), `'<4f'` on `Orientation` with the identity
quaternion fallback (`:1544-1560`), `'<f'` on `Scale` with 1.0 fallback (`:1562-1576`), the
UTF-16 config path (`:1578-1592`), `object_name` (`:1594-1600`).

* Positions are **world units**, 3 × float32, no transform applied.
* Rotations are a **quaternion `(x, y, z, w)`**, identity when the tag is absent.
* `scale` is a **single float**, not a vector.
* `cfg` is the object's model config path (a `.cfg`, or `.prp` for props) as stored in the FileDB,
  UTF-16LE, with separators normalised.
* Objects without a `Position` are skipped; that is the only filter — no area/cull test.

For the preview, `objects()` is *not* drawn by `render_all` (no object pass in §7); it feeds the
editor/3D path. `A7mViewer.objects` maps it through `asset_details`/`asset_models`
(`editor__a7mviewer.dis.txt:471-479`) so each object gets its model from `assets.xml`
(`<GUID>%d</GUID>` → `<Filename>…\.(cfg|prp)</Filename>`, `island1800.py:145-165`).

---

## 9. What this proves for our 3D viewer

1. **The ground is material-map + material diffuse textures, not a whole-island baked atlas.**
   The reference preview's entire ground colour is `MaterialIDs2`/`MaterialAlphas2` (5-bit ids and
   alphas) plus one diffuse texture per material id, sampled at `worldXZ / <Repetition>` (§3.4).
   There is no per-island albedo image anywhere in the `.a7m`: the only map images are the
   material maps under `_gamedata/<stem>/materialmaps/0/` (117) or the `rd3d` tags (1800). A
   whole-island baked albedo invents a resolution the engine never had.
2. **The material map is 2 texels per world unit.** `texels = MaterialMapWidth // size` (§2.1) and
   `size` is the island span in WS (§2.3). On the 117 corpus we measured exactly this: a 128-WS
   island carries a 256² material map (`docs/anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md:33-43`,
   `docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md:95-100`). For `moderate_l_01` (size class **Large =
   384**, `island1800.py:31`) that is a **768 × 768** material map. The tag sizes at block 2 are
   `MaterialIDs2` = 589,824 B and `MaterialAlphas2` = 2,359,296 B (§3.2).
3. **The diffuse maps are 256 × 256 at `<Repetition>` 2…10 WS.** The shipped terrain material
   textures are 256² on the measured islands (`docs/anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md` §3), and
   `terra_01.xml` gives repetitions 2, 3, 4, 6, 8, 10 (`TERRAIN-MATERIAL-SET.md:41-79`).
   So the finest ground detail the engine can show is a 256² texture repeated every 2 WS — i.e.
   **128 texels/WS for the tightest material, 25.6 for the loosest** — while the *coverage* mask
   that selects between them is only 2 texels/WS. The blend between materials is therefore
   deliberately soft; that is the engine's look, not a limitation to fix.
4. **The albedo density of the shipped bake is per node, not per island.** `TERRAIN_BAKED_TEX_SIZE
   = 512` per node, L2 node = 4 WS → 128 texels/WS at the finest shipped level
   (`docs/anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md:51-65`). Any "whole island at N px" target must be checked
   against that, not against the preview PNG's size.
5. **`heights()` (int16/256) is the render height; `game_heights()` (int16/128) is the game's own
   grid.** They differ by exactly 2× for the same raw value (§2.2). Mixing them up shifts every
   height by a factor of two — use `heights()` for the coarse render mesh and `game_heights()` only
   where the game's runtime grid is what is being reproduced.

---

## 10. Reference vs engine vs our viewer

Three different rules produce "the ground", and they must not be confused.

### 10.1 Reference tool — slot-order alpha-over, per-material sum

* `weights()` forces `alpha[0] = 1` and composites **slots 5 → 0** as an alpha-over
  (`islandview.py:186-191`): `wts[0] = Π(1−α₁…α₅)`, `wts[s] = α_s·Π_{k>s}(1−α_k)`. Slot order,
  not material id and not set order, decides what is on top.
* `albedo()` then **sums per material id**: for each unique id it collects
  `wsum = Σ_slots [mid == id] · wts[slot]` and adds `diffuse(id) · wsum`
  (`islandview.py:215-216`). A material appearing in two slots gets the sum of both weights; the
  base slot 0 always contributes.
* No diffuse alpha, no `BlendSplat`, no sharpness (the parsed `<AlphaSharpness>` is stored but
  never used by `albedo()`), no triplanar, no `GritEnabled` ordering.

### 10.2 Shipped engine — per-material-id coverage, two splat passes

`data/shaders/fx/terrain_baking.fx`, `psBakeSplat` (`:285-369`):

```hlsl
uint   materialID  = uint(round(cTrnBakeSplatData.x));                 // :287  one material per draw
float  coverage    = GetMaterialCoverage(materialID, matTexCoord, cTrnMatIDBlockSize);  // :293
clip(coverage - 0.02);                                                 // :298
float3 texCoord    = input.PositionWS / repetition;                    // :317
SampleTextures(diff, height, gloss, norm, texCoord, normalWS, bias, normalize(input.NormalWS)); // :327
float finalAlpha   = BlendSplat(diff.a, coverage, alphaSharpness);     // :361
```

`GetMaterialCoverage` → `GetCoverageFromInfo` **sums the alpha of every slot whose id matches**,
bilinearly over the 2×2 texel block (`functions_terrain_internal.fxh:147-170`):

```hlsl
bool3 isMatIDMask1 = equal(matCovInfo.MatIDs1[i], ToUInt3(materialID));   // :157
float3 alphaMask1  = float3(isMatIDMask1) * matCovInfo.Alphas1[i] * matCovInfo.BilerpFactors[i];
coverage += alphaMask1.x + alphaMask1.y + alphaMask1.z;                   // :163-164
```

`BlendSplat` is `saturate(sharpness*(saturate(diffuseAlpha) - 1) + (sharpness + 1)*coverage)`
(`functions_terrain.fxh:25-32`, mirrored at `Dx12Viewer.cs:303-306`) — the **diffuse texture's own
alpha** gates the layer, which the reference tool never reads.

Order: the engine walks the material-set descriptor vector **twice**, once for `GritEnabled == 0`
(loop entry `0x141de6f50`, test `0x141de6f59`) and once for `GritEnabled == 1`
(`0x141de70be`/`0x141de70ce`) — cited in `docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md:13` and implemented
as `SplatOrder = _orderNoGrit.Concat(_orderGrit)` (`TerrainMaterialColors.cs:369-373, 414`). The
composite is a sequential "over", so that order is part of the result.

So: engine = **coverage summed per material id**, each splat drawn with
`BlendSplat(diff.a, coverage, sharpness)`, in **set order with GritEnabled 0 before 1**.
Reference = **slot order**, base-slot-opaque alpha-over, **no diffuse alpha, no sharpness**.

### 10.3 Our viewer — engine model, per pixel

The viewer no longer bakes a whole-island atlas. `Dx12Viewer.CreateMaterialTextures` uploads the
shipped inputs and the shader evaluates them per pixel:

* `MaterialIDs2` as an `R32_UINT` texture `t14` at `map.BlockWidth × map.BlockHeight`, and
  `MaterialAlphas2` as `t15` at `map.Width × map.Height` (`Dx12Viewer.cs:5394-5395`);
* **`Texture2DArray`s** of material **diffuse / normal / spec**, `t16/t17/t18`
  (`Dx12Viewer.cs:5508-5519`), `sliceCount = maxMaterialId + 1` from the island's own
  `MaterialIDs2`, not the 5-bit ceiling (`:5458-5468`);
* a 32×1 per-material parameter table `t19` (repetition, sharpness, gritEnabled, **set order**)
  (`:5637-5667`), the set's `CliffNormalTexture` `t20`, `GritMap2` coverage `t21`, `GritDiffuse`
  `t22` (`:5438-5447`);
* the comment states the intent: *"This replaces the whole-island CPU atlas: the shader now runs
  the shipped SampleTextures/GetTriPlanarWeights per pixel"* (`Dx12Viewer.cs:5370-5371`).

The per-pixel loop (`Dx12Viewer.cs:460-529`) is the engine's, not the reference's:

1. `GetMaterialCoverageInfo` unpacks the six 5-bit ids/alphas of the 2×2 block and the bilerp
   weights (`:362-393`, port of `functions_terrain_internal.fxh:107-141`);
2. the six ids of the centre texel are **sorted by the set order** read from `t19.w`
   (`:470-504`) — the table is built as `SplatOrder` = GritEnabled 0 then 1
   (`TerrainMaterialColors.cs:414`), so the sort reproduces the engine's two-pass order;
3. for each id: `coverage = GetCoverageFromInfo(id, info)` (sum over matching slots,
   `:395-400`), `if (coverage < 0.02f) continue` (the shipped `clip(coverage - 0.02)`),
   `a = BlendSplat(diff.a, coverage, sharpness)` (`:524`), then `lerp` into albedo/normal/gloss
   and `coverageAlpha = coverageAlpha + a*(1 - coverageAlpha)` (`:525-528`);
4. cliff normal and grit layers on top, exactly as `terrain.fxh` (`:531-582`).

Each array edge is the largest shipped map edge of that slot, with no fixed cap or downscale
(`Dx12Viewer.cs:5433-5457`); the log prints the source edge next to the array edge. An id with no
shipped surface keeps `Repetition = 0` and the shader shows the reference's magenta sentinel
(`Dx12Viewer.cs:5725-5727`), which is the one thing kept from the reference tool on purpose; no
placeholder texels are uploaded for it.

**Net:** coverage decoding, `BlendSplat`, triplanar sampling and the GritEnabled-0-then-1 set order
are the engine's; the reference tool's `weights()`/`albedo()` slot-order sum is a different,
simpler model and is not what we render.

---

## Appendix — evidence index

| claim | file:line | disassembly |
|---|---|---|
| `_members` = temp `.a7m` → `RdaArchive` → `{path: bytes}` | `island1800.py:50-57` | `othergames__island1800.dis.txt:408-520` |
| `gamedata.data`/`rd3d.data` are members; `.a7minfo` is a sibling | `island1800.py:70-74` | `:694-761` |
| `filedb.version` = 3/2/1 by magic | `filedb.py:62-68` | `formats__filedb.dis.txt:732-779` |
| `hm = int16/64`, `size=(w-1)//2` | `island1800.py:79-80` | `othergames__island1800.dis.txt:792-820` |
| `heights = hm/HEIGHT_UNITS`, `HEIGHT_UNITS=4.0` | `island1800.py:102`; `islandgrid.py:10` | `:1059-1063`; `islands__islandgrid.dis.txt:45-46` |
| `game_heights = int16/(HEIGHT_SCALE/2)`, `HEIGHT_SCALE=64*HEIGHT_UNITS` | `island1800.py:32-33,108` | `:113-116, 1115-1137` |
| `texels = MaterialMapWidth // size` | `island1800.py:81` | `:822-832` |
| `MaterialIDs2` → `(n/block)²`, `MaterialAlphas2` → `n²` | `island1800.py:93-98` | `:936-1022` |
| 6 × 5-bit unpack, `/31` | `islandview.py:174-175` | `islands__islandview.dis.txt:2032-2092` |
| `alpha[0]=1`, loop 5→0 | `islandview.py:186-191` | `:2249-2295` |
| `albedo`: `worldXZ/rep`, magenta sentinel, per-id sum | `islandview.py:198-217` | `:2365-2582` |
| `materials()` regexes, defaults 4 / 1, `order=len(out)` | `islandview.py:116-134` | `:1402-1602` |
| `terra_01.xml` contents (37 materials, Type 0/1, repetitions) | shipped file | `docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md:15-93` |
| `.psd`→`_0.dds`, texconv, RGB, resize, /255 | `islandview.py:144-154` | `:1711-1792` |
| `shaded`: gradient normal, light, 0.75/0.35, water | `islandview.py:223-234` | `:2641-2767` |
| `render_all` outputs | `islandview.py:731-765` | `:8051-8356` |
| `objects()` groups + `_object` fields | `island1800.py:119-141` | `:1342-1602` |
| engine: coverage per id, BlendSplat, one material per draw | shipped `terrain_baking.fx:287-361` | — |
| engine: coverage = sum of matching slots | shipped `functions_terrain_internal.fxh:147-170` | — |
| engine: splat order GritEnabled 0 then 1 | `0x141de6f50` / `0x141de70be` | `docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md:13` |
| viewer: per-pixel path, id-derived slice count, shipped array edges, set order | `Dx12Viewer.cs:460-529, 5458-5555, 5720-5760`; `TerrainMaterialColors.cs:414` | — |
