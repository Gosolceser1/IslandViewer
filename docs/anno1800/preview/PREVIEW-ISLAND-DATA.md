# PREVIEW-ISLAND-DATA — the island data path of `Anno1800IslandEditorPreview`

Game: 1800        Topic: preview
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Audit of how the reference tool reads an island, what it derives from the bytes, and which of
its rules a renderer should copy. One file, no source or existing doc was modified.

**Evidence basis.** All bytecode below was disassembled from the shipped PYZ with the repo's
dumper:

```
py -3.14 C:\Users\vadim\AppData\Local\Temp\opencode\pydecomp\dump314.py <file.pyc> <out.txt>
```

Dumps live in `C:\Users\vadim\AppData\Local\Temp\opencode\pydecomp\dis\`. A citation
`othergames__island1800.dis.txt:809-810` is a **dump line range**; the number in the left column of
the dump (`island1800.py:79`) is the **original source line** the compiler recorded. Every claim
names the code object, the source line and the instruction or constant that carries it.

**Marking.** `REFERENCE FACT` = read directly out of the bytecode/shipped data. `INFERRED` = a
conclusion that is not spelled out by a single instruction (reasoning is given). `NOT FOUND` = the
scan described and nothing in it. No value in this document was typed in from plausibility.

---

## 0. Two data paths, and why the module list has both

The tool is a **converter + editor**, and its island code splits into two paths that must not be
mixed:

| path | modules | what it does |
|---|---|---|
| **read an 1800 island** | `othergames/island1800`, `islands/islandview` (+ `formats/filedb`, `formats/rda`, `islands/islandgrid`, `islands/islandedits`) | `.a7m` → `rd3d.data`/`gamedata.data`/`.a7minfo` → heights, material maps, objects, preview PNGs |
| **build a 117 island from 2070 data** | `islands/island117`, `islandterrain`, `islandground`, `islandgrass`, `islandrelief`, `islandcoast`, `islandwater`, `islandslots`, `materialorder`, `gameterrain`, `terrain2070`, `islandedits` | writes heights, `.ctt` pages, LOD meshes, material maps, slots, props |

`Island1800` is an `IslandView` subclass (`othergames__island1800.dis.txt:133-140`,
`LOAD_NAME 24 (IslandView)` / `CALL 3`), so the 1800 reader **reuses** the 117 material/weight/
render methods. Everything in `islandground` … `terrain2070` is the *build* side; the questions
about grit, beach and painted strokes only have answers there, and those answers describe what the
tool **writes into a 117 island**, not what it draws for an 1800 island.

The GUI entry is `editor/a7mviewer.A7mViewer` → `_view` → `Island1800(files, source)`
(`editor__a7mviewer.dis.txt:356-375`); the offline preview writer is
`islandview.render_all` (`islands__islandview.dis.txt:8033`). `render_all` has **no caller** in the
shipped PYZ: grep of every dump in `…\pydecomp\dis\` for `render_all` returns only
`islands__islandview.dis.txt:10,12,138,142,8033,8359` — the module `names`/`consts`, the definition
and its inner `to_img`. It is the writer the module docstring describes, driven from a script that
is not part of the PYZ.

---

## 1. `.a7m` members and document reading

> The container itself — RDA versions, key stream, index walk, block parse, member read — is audited
> in `docs/anno1800/preview/PREVIEW-FORMATS.md` §1. This section covers only what the **island reader** depends
> on: which members it takes, which layout each document is, and what it does with a v1 island.

### 1.1 `.a7m` is an RDA archive, decompressed whole

`_members` — code object `<module>._members`, `island1800.py:50-57`,
`othergames__island1800.dis.txt:399-520`:

| source | dump | instruction |
|---|---|---|
| `NamedTemporaryFile(suffix='.a7m', delete=False)` | 410-423 | `LOAD_CONST 0 ('.a7m')`, `LOAD_CONST 1 (False)`, `CALL_KW 2` |
| `fh.write(a7m)` | 425-429 | `LOAD_ATTR 5 (write)` |
| `RdaArchive(fh.name)` | 439-443 | `LOAD_GLOBAL 7 (RdaArchive)` |
| `{e.path: arc.read(e.path) for e in arc}` | 445-465 | `FOR_ITER` + `LOAD_ATTR 10 (path)` + `MAP_ADD 2` |
| `os.unlink(fh.name)` in `finally` | 467-474, 499-508 | `LOAD_GLOBAL 14 (os)` / `LOAD_ATTR 16 (unlink)` |

REFERENCE FACT: every member of the archive is read into memory before anything is parsed; the
`RdaArchive` object is returned but the temp file is already unlinked, so `self.archive` is a
dangling handle (`island1800.py:70`, dump 694-701) that is never used again.

### 1.2 What is taken out of the bundle

`Island1800.__init__` — `island1800.py:63-86`, dump 629-891. Exact order:

```
65  path          = a7m_path.replace('\\','/').lower()          :643-651
66  name          = Path(path).stem                              :653-659
67  folder        = path.rsplit('/',1)[0] + '/'                  :661-672
68  gamedata_dir  = f'{folder}_gamedata/{name}/'                 :674-684
69  raw_a7m       = files.read(path)                             :686-692
70  archive, members = _members(raw_a7m)                         :694-701
71  versions      = {n: filedb.version(members[n])
                     for n in ('gamedata.data','rd3d.data')}     :703-724
72  gd            = filedb.read(members['gamedata.data'])        :726-734
73  rd            = filedb.read(members['rd3d.data'])            :736-744
74  info          = filedb.read(files.read(
                     folder + name + '.a7minfo'))                :746-761
75  gm            = gd.path('GameSessionManager')                :763-769
76  t             = rd.path('Terrain')                           :771-776
```

Three different sources, and they are **not** interchangeable:

* `gamedata.data` and `rd3d.data` are **members of the `.a7m`** (each a FileDB document).
* `.a7minfo` is a **sibling file** `<folder><stem>.a7minfo` resolved through `Files`, i.e. the mod
  folder first and then the game archives — never an archive member (dump 746-761).
* the per-island map images (`materialmaps/0/*.dds`, `normalmaps/<lvl>/*.ctt`, `meshes/<lvl>/*.tmc`)
  are siblings under `<folder>_gamedata/<stem>/` (dump 674-684 for the prefix;
  `islands__islandview.dis.txt:1905-1929` for `materialmaps/0/`).

`Files.read` is a per-path **override**, not a merge — code object `<module>.Files.read`,
`islandview.py:61-65`, `islands__islandview.dis.txt:611-651`: `key in self._mod_index` →
`_mod_index[key].read_bytes()`, else `self.game.read(key)`. A mod file wins entirely; nothing is
combined. `Files.where` (`:522-583`) classifies the same way for the checker.

### 1.3 The three FileDB layouts

`filedb` is the only document reader; `Island1800` never parses bytes itself. Version comes from
the **last four bytes**:

`<module>.version` — `filedb.py:62-68`, `formats__filedb.dis.txt:732-779`:

```
64  if len(b) >= 16:
65      magic = struct.unpack_from('<i', b, len(b)-4)[0]
66      if magic in (MAGIC, MAGIC_V2):
67          return -magic
68  return 1
```

with `MAGIC = -3` (`:40-41`, `LOAD_CONST 42 (-3)`), `MAGIC_V2 = -2` (`:43-44`) and `ALIGN = 8`
(`:46-47`). So **v3** = magic `-3`, **v2** = magic `-2`, **v1** = no magic at all (a document
shorter than 16 bytes, or whose last int32 is neither).

`<module>._tables` — `filedb.py:114-123`, dump 1160-1246 — locates the name tables:

| version | footer | read |
|---|---|---|
| v1 | `u32` offset at `len-4` | two v1 name tables from that offset |
| v2 / v3 | `<IIIi` at `len-16` = `(tags_off, attrs_off, align, magic)` | `align != 8` → `ValueError('not a FileDB document (alignment …)')` (dump 1223-1236) |

Name tables differ too:

* v2/v3: `<module>._read_names`, `filedb.py:91-100`, dump 961-1038 — `u32 count`, then
  `count × u16` ids, then NUL-terminated UTF-8 names in id order.
* v1: `<module>._read_names_v1`, `filedb.py:103-111`, dump 1068-1132 — varint count, then
  `name\0` + `u16 id` each (`pos += 3` after the name, dump 1121-1124).

The node stream, `<module>.read` — `filedb.py:126-159`, dump 1274-1465:

```
139/140  v1 : nid = <H            ; i += 2
142/143  v2+: size, nid = <iI     ; i += 8
144      nid == 0            -> close the current tag (pop), or return root
148      nid < 32768         -> new Tag(tag_names.get(nid, '#'+nid))
153/154  else (v1)           -> size = varint(b, i)
155      Attrib(attr_names.get(nid, '#'+nid), b[i:i+size])
156      i += size            (v1)   |  i += _pad(size)  (v2/v3)
```

`_pad(n) = ((n + 7) // 8) * 8` (`filedb.py:58-59`, dump 684-704). **The only structural difference
between v2 and v3 is that v3 pads every attribute body to 8 bytes.** That is the whole reason the
reader needs the version: get it wrong and every node after the first unaligned attribute is
garbage. `versions` is kept only so the *writer* can re-emit each member in its own layout
(`island1800.py:200-208`), not because the reader branches on it.

### 1.4 What the 1800 reader does with a v1 island

`Island1800` reads `Terrain/CoarseHeightMap`, `MaterialMapWidth`, `MaterialIDs2`,
`MaterialAlphas2`, `MaterialSetFileName` through `Tag.find`/`Tag.path`, which are layout-agnostic
(`filedb.Tag.find`, `filedb.py:28-44`, dump 290-445). There is no `if version == 3` anywhere in
`island1800.py` or `islandview.py` (grep of both dumps for `version` returns only
`othergames__island1800.dis.txt:703-724`). REFERENCE FACT: the reader is layout-agnostic by
construction; only the writer is not.

---

## 2. Heights — every source, every divisor

There are **four** height sources in the tool, with **three** different divisors and one bias. They
are not interchangeable.

### 2.1 `rd3d Terrain/CoarseHeightMap` — int16 ÷ 256 (the render height)

`IslandView.__init__` `islandview.py:103-106` (`islands__islandview.dis.txt:1233-1287`), repeated
verbatim in `Island1800.__init__` `island1800.py:77-81` (`othergames__island1800.dis.txt:778-832`)
because `Island1800` overrides `__init__` without calling `super()`:

```
103  w  = Terrain/CoarseHeightMap/width.u32()
104  hm = np.frombuffer(.../map.data, '<i2').reshape(w, w).astype(np.float32) / 64
105  size = (w - 1) // 2
106  texels = Terrain/MaterialMapWidth.u32() // size
```

Instruction proof: `LOAD_SMALL_INT 64` / `BINARY_OP 11 (/)` at `islands__islandview.dis.txt:1264-1265`
and `othergames__island1800.dis.txt:809-810`; `LOAD_SMALL_INT 1` / `-` / `LOAD_SMALL_INT 2` / `//`
at `:1270-1273` / `:815-818`.

`heights()` divides once more — `island1800.py:100-102` (`:1048-1063`):
`return self.hm / HEIGHT_UNITS`, with `HEIGHT_UNITS = 4.0`
(`islands/islandgrid.py:10`, `islands__islandgrid.dis.txt:45-46`).

**raw ÷ 64 ÷ 4 = raw ÷ 256 world units.** The grid is `w × w` with `w = 2·size + 1`, rows = z
(`heights()` docstring, `:1055`).

### 2.2 `gamedata TerrainManager/HeightMap` — int16 ÷ 128 (the game's own grid)

`island1800.py:104-108`, `othergames__island1800.dis.txt:1089-1137`:

```
106  hm = gm.path('TerrainManager/HeightMap')
107  w  = hm.find('Width').u32()
108  return np.frombuffer(hm.find('HeightMap').data, '<i2')
           .reshape(-1, w).astype(np.float32) / (HEIGHT_SCALE / 2)
```

`HEIGHT_SCALE = 64 * HEIGHT_UNITS` (`island1800.py:32-33`, dump 113-116: `LOAD_SMALL_INT 64` /
`LOAD_NAME 21 (HEIGHT_UNITS)` / `BINARY_OP 5 (*)`), so the divisor is `64·4/2 = 128`
(dump 1133-1137: `LOAD_GLOBAL 20 (HEIGHT_SCALE)` / `LOAD_SMALL_INT 2` / `/` / `/`).

REFERENCE FACT (derived from the two expressions): for the same raw int16,
`game_heights = 2 × heights`. The reshape is `(-1, w)`, so this grid need not be square.

### 2.3 The 117 side confirms the same three numbers

The builder stores its heights in **one unit** and writes it with two scales — `TerrainMixin.apply_heights`,
`islandterrain.py:320-336`, `islands__islandterrain.dis.txt:2751-2886`:

```
329  set_i16(hmn.find('HeightMap'),        vals, 32)     # stored ×32  (reader ÷32)
330  set_i16(rd.path('Terrain/CoarseHeightMap').find('map'), vals, 64)   # stored ×64 (reader ÷64)
```

and `set_i16` (`islandterrain.py:266-270`, dump 2142-2192) is
`raw = clamp(round(v * scale), -32768, 32767)`, while `map_height(h) = h * HEIGHT_UNITS`
(`islandgrid.py:20-22`, dump 129-143).

Put together (REFERENCE FACT, arithmetic only):

| quantity | unit | stored as |
|---|---|---|
| builder height `u` | `world × 4` (`map_height`) | in memory |
| `TerrainManager/HeightMap` | `u × 32 = world × 128` | int16 |
| `Terrain/CoarseHeightMap/map` | `u × 64 = world × 256` | int16 |

So `HEIGHT_UNITS = 4.0` is **not** a scale from world to raw; it is world → the builder's
intermediate unit, and the two writers supply 32 and 64.

### 2.4 `.ctt` height pages — `(u16 − 32768) ÷ 256`, then quantised deltas

The page file is a `_CTT` container: `zlib.decompress(data[8:])` → FileDB
(`<module>.rebuild_page`, `gameterrain.py:28-43`, `islands__gameterrain.dis.txt:125-299`).

```
32  ds = doc.path('HeightMap/Downsampled')
33  f  = (np.frombuffer(ds.find('map').data,'<u2').reshape(w,w) - 32768) / 256
34  for delta in sorted(doc.path('HeightMap/Deltas').findall('#1'), key=width):
37      width  = delta.path('Data').find('width').u32()
38      bits   = QuantBits.u32() if QuantBits is not None else 8
39      scale  = struct.unpack('<f', delta.find('ScaleFactor').data)[0]
40      half   = 2 ** (bits - 1)
41      codes  = uint8 reshape(width, width)
42      f      = page_up2(f) + (codes - half) * 256 / (scale * half)
```

Instruction proof: `LOAD_CONST 6 (32768)` / `-` / `LOAD_CONST 7 (256)` / `/`
(`:180-184`); `LOAD_SMALL_INT 8` default (`:236`); `2 ** (bits-1)` (`:253-258`);
`page_up2(f)` then `(codes-half)*256/(scale*half)` then `+` (`:280-291`).

`page_up2` (`islandterrain.py:144-157`, `islands__islandterrain.dis.txt:1112-1213`) is a separable
2× upsample with a **4-tap mirrored kernel**, two parities
(`islandterrain.py:138`, dump 114-115):

```
((-2,-0.0234375), (-1, 0.2265625), (0, 0.8671875), (1,-0.0703125))
((-1,-0.0703125), (0, 0.8671875), (1, 0.2265625), (2,-0.0234375))
```

i.e. `−3/128, 29/128, 111/128, −9/128`, weights summing to 1.

**Page-band geometry** (`<module>.near_heights`, `gameterrain.py:57-93`,
`islands__gameterrain.dis.txt:490-869`, constants at `:62-72`):

```
PAGE_TEXELS = 528      # 512 page + 2 × 8 border
PAGE_BORDER = 8
PAGE_TILES  = 16       # tiles covered by a level-0 page
PAGE_RANGE  = 1.0      # world units the rebuilt page may deviate from the coarse map
```

```
74  tiles  = PAGE_TILES * 2**level
75  x0, z0 = nx * tiles, nz * tiles
80  texel  = tiles / (PAGE_TEXELS - 2*PAGE_BORDER)      # = tiles / 512
81  centres = x0 + (arange(PAGE_TEXELS) - PAGE_BORDER + 0.5) * texel
83  residual = clip(page - coarse(hm, cx, cz), -PAGE_RANGE, +PAGE_RANGE)
92  height   = coarse + bilinear(residual, u, v)
```

So one page texel is `2**level · (16/512)` tiles, and the final height is **the coarse map plus the
page's clamped difference**, never the page alone. `near_heights` is only used by the *editor's
game view* and by `page_deviation` (the checker), not by `shaded()`/`render_all`.

### 2.5 `.tmc` LOD meshes — `(u16 − 32768) ÷ 64`, x/z ÷ 32

`<module>.IslandView.lod_heights`, `islandview.py:317-356`,
`islands__islandview.dis.txt:3731-4317`. Vertices are `<HHH` (three u16, 16 bytes per vertex):

```
333  pts = [struct.unpack_from('<HHH', v, j*16) for j in range(len(v)//16)]
334  wx  = pts[:,0] / 32
335  wz  = pts[:,2] / 32
336  wy  = (pts[:,1] - 32768) / 64
```

(`:3900-3957`; the three `LOAD_SMALL_INT 32/32/32768/64` are at 3939-3957.) Triangles are
rasterised by barycentric coordinates at **pixel centres** (`mgrid + 0.5`, `:4120-4142`) with
`l1,l2,l3 >= -0.0001` (`:4213-4224`), into a `size × size` tile grid.

### 2.6 `.a7minfo ActiveMapRect` and the size class

`island1800.py:110-117`, dump 1163-1309:

```
111  tag = self.info.find('ActiveMapRect')
112  return struct.unpack('<4i', tag.data) if tag is not None else (0,0,self.size,self.size)
116  x0, z0, x1, z1 = self.active_rect()
117  next((n for n, m in SIZE_CLASSES if x1-x0 <= m and z1-z0 <= m), 'Large')
```

with `SIZE_CLASSES = (('Small',192), ('Medium',272), ('Large',384))`
(`island1800.py:31`, dump 110-111). The four `STORE_DEREF` targets are `x0, z0, x1, z1`
(`:1244-1248`), i.e. the rect is `(minX, minZ, maxX, maxZ)` in world units — the same unit as
`size`.

---

## 3. Material map

### 3.1 Shapes and block size

`Island1800.material_maps` — `island1800.py:88-98`, `othergames__island1800.dis.txt:916-1022`:

```
93  n = Terrain/MaterialMapWidth.u32()
94  m = n // Terrain/MaterialIDBlockSize.u32()
95  ids, alphas = Terrain/MaterialIDs2, Terrain/MaterialAlphas2
96  if ids is None or alphas is None \
       or len(ids.data) != 4*m*m or len(alphas.data) != 4*n*n:
97      return super().material_maps()
98  return (np.frombuffer(ids.data,'<u4').reshape(m,m),
           np.frombuffer(alphas.data,'<u4').reshape(n,n))
```

Proof: `m = n // …` (`:944-951`, `BINARY_OP 2 (//)`), the two length guards (`:969-991`),
`reshape(m, m)` (`:1001-1010`), `reshape(n, n)` (`:1011-1020`).

* `MaterialIDs2` = one **u32 per `MaterialIDBlockSize × MaterialIDBlockSize` block of texels**
  → `(n/block)²` array.
* `MaterialAlphas2` = one **u32 per texel** → `n²` array.
* Both little-endian u32. The guard is a shape check, not a fallback that can succeed: see §9.2.

`texels = MaterialMapWidth // size` (§2.1) is the map's texels per **world unit**. INFERRED (not
measured — no 1800 island was available): for an 1800 island whose `MaterialMapWidth` is twice its
span this is **2 texels/WS**, the same density the 117 corpus shows (`docs/anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md`).
The code does not assert 2; it divides by the island's own span.

The **117** path reads the same two arrays out of DDS containers instead —
`<module>.IslandView.material_maps.load`, `islandview.py:159-163`,
`islands__islandview.dis.txt:1905-1964`:

```
160  d = files.read(f'{gamedata_dir}materialmaps/0/{name}')     # matid.dds / matalpha.dds
161  header = 148 if d[84:88] == b'DX10' else 128
162  w = int.from_bytes(d[16:20], 'little')
163  return np.frombuffer(d[header:], '<u4').reshape(-1, w)
```

REFERENCE FACT: these `.dds` files are **not images**. The header is skipped and the payload is
reinterpreted as u32 words, one per "texel". (The DDS header itself is audited in
`docs/anno1800/preview/PREVIEW-FORMATS.md` §3.2; here only the offset and the payload type matter.) The writer
proves the same from the other side:
`replace_dds_pixels` (`islandterrain.py:292-300`, `islands__islandterrain.dis.txt:2394-2468`) keeps
the original header (148/128, `consts` `'Same header (DX10, R16G16_UNORM), new 4-byte-per-texel
pixels'`) and demands `len(raw) == len(dds) - header` (`:2432-2460`) — exactly 4 bytes per texel.
Decoding them with texconv is both wrong and unnecessary.

### 3.2 Six 5-bit slots

`<module>.IslandView.coverage`, `islandview.py:167-176`, `islands__islandview.dis.txt:1990-2096`:

```
172  block = al.shape[0] // ids.shape[0]
173  up    = np.repeat(np.repeat(ids, block, 0), block, 1)
174  mids  = np.stack([(up   >> (5*s)) & 31          for s in range(6)])
175  alpha = np.stack([((al >> (5*s)) & 31).astype(np.float32) / 31 for s in range(6)])
```

Proof: `BINARY_OP 2 (//)` (`:2015`); the two `np.repeat` (`:2018-2030`); per-slot
`LOAD_SMALL_INT 5` / `*` / `>>` / `LOAD_SMALL_INT 31` / `&` (`:2045-2050` for ids,
`:2073-2078` for alphas) and `/ 31` (`:2083-2084`).

Bit layout, REFERENCE FACT: slot `s` occupies bits `5s … 5s+4` of the same u32; ids are `0..31`,
alphas are `0..31` → `0..1` by `/31`. The **block size is data-driven** (`al.shape[0] // ids.shape[0]`
here, `MaterialIDBlockSize` in the 1800 reader) — never assume 2.

### 3.3 `coverage()` vs `weights()` vs `albedo()`

**`coverage()`** returns the raw per-slot alpha with no layering. Its docstring
(`:1997`) says it: *"no layering: the game sums a material's alphas over the slots and lays the
materials down in the set's order"*.

**`weights()`** — `islandview.py:178-192`, dump 2139-2303 — turns the six slots into a visible
alpha-over **in slot order**:

```
186  alpha[0] = 1
187  wts = np.zeros((6, n, n), np.float32)
188  remaining = np.ones((n, n), np.float32)
189  for s in range(5, -1, -1):
190      wts[s] = alpha[s] * remaining
191      remaining -= wts[s]
```

Proof: `LOAD_SMALL_INT 1` / `alpha` / `LOAD_SMALL_INT 0` / `STORE_SUBSCR` (`:2249-2252`);
`range(5,-1,-1)` (`:2275-2279`); the two ops (`:2284-2295`).

REFERENCE FACT (derived): slot 0 is forced opaque; `wts[0] = Π(1−α₁…α₅)`,
`wts[s] = α_s·Π_{k>s}(1−α_k)`. **Slot order, not material id and not set order**, decides what is
on top.

**`albedo()`** — `islandview.py:195-217`, dump 2348-2582:

```
197  mids, wts = self.weights()
198  step = max(1, self.texels // res_per_tile)
199  mids = mids[:, ::step, ::step]; wts = wts[:, ::step, ::step]
200  n = mids.shape[1]
203  yy, xx = np.mgrid[0:n,0:n].astype(np.float32) / (n / self.size)     # world units
204  for mid in np.unique(mids):
206      tex = self.texture(m['diffuse']) if m and m.get('diffuse') else None
207      if tex is None:
208          color = broadcast_to((1.0, 0.0, 1.0), (n,n,3))                # magenta
210      else:
210          rep = max(0.25, m['repetition'])
211          ts  = tex.shape[0]
212          u   = ((xx / rep) % 1 * ts).astype(int)
213          v   = ((yy / rep) % 1 * ts).astype(int)
214          color = tex[v, u]
215      wsum = np.where(mids == mid, wts, 0).sum(axis=0)
216      out += color * wsum[..., None]
217  return np.clip(out, 0, 1)
```

Proof: `max(1, texels//res_per_tile)` (`:2365-2372`); the strided slice (`:2374-2398`);
`n / self.size` (`:2436-2439`); magenta `(1.0,0.0,1.0)` (`:2492-2494`); `max(0.25, …)`
(`:2505-2510`); `u` (`:2519-2528`) and `v` (`:2530-2539`); `tex[v,u]` (`:2541-2546`);
the per-id weight sum (`:2548-2560`); accumulate (`:2562-2568`); `clip(0,1)` (`:2575-2582`).

The **UV/repetition math**, stated exactly:

* `xx`, `yy` are **world units** — the pixel grid is `n / size` pixels per world unit, and `size` is
  the island span in WS (§2.1).
* `u = frac(worldX / repetition) · texSize`, `v = frac(worldZ / repetition) · texSize`, sampled
  with `tex[v, u]` (row = z, column = x, no flip).
* `repetition` is **world units per texture tile**, floored at `0.25` (`max(0.25, …)`).
* the output resolution is capped by the material map: `step ≥ 1`, so `n ≤ MaterialMapWidth`.
* `albedo()` does **not** use the diffuse alpha, the normal, sharpness, triplanar or grit — it is a
  flat top-down composite.

### 3.4 The same packing from the writer's side (proof of the bit order)

`GroundMixin.encode_materials` — `islandground.py:358-418`, `islands__islandground.dis.txt:2894-3344`:

```
378  order   = np.argsort(-bw, axis=0)[:6]           # strongest six materials per block
389  ids    |= (slot_id & 31) << (5*s)                # :3043-3057
416  q       = rint(opac[s] * 31)                    # :3297-3309
417  alphas |= q << (5*s)                            # :3311-3318
```

and `apply_materials` (`islandground.py:420-468`, dump 3405-3730) writes
`materialmaps/<lod>/matid.dds` + `matalpha.dds` for `lod = 0..3` with
`tpt = (MaterialMapWidth // size) >> lod` (dump 3456-3467), then — **at `lod == 3` only** —
writes the `rd3d` copies (`:3526-3549`). REFERENCE FACT: the `rd3d` `MaterialIDs2`/`MaterialAlphas2`
of a **converted 117** island are the *coarsest* level; the DDS files carry the detail. (This is
also what the 1800 override's docstring says in the other direction: *"1800 keeps them in rd3d, 117
in its DDS files (its rd3d copies are smaller than the map and not what it draws)"*,
`othergames__island1800.dis.txt:923`.)

---

## 4. Material set

### 4.1 Which set, and the default

`Island1800.__init__`, `island1800.py:83-84`, dump 850-871:

```
83  ms = t.find('MaterialSetFileName')
84  self.material_set = (ms.data.decode('utf-16-le').replace('\\','/') if ms is not None
                         else DEFAULT_MATERIAL_SET)
```

`DEFAULT_MATERIAL_SET = 'data/config/engine/material_sets/terra_01.xml'`
(`island1800.py:28`, dump 104-105). The 117 base class does **not** have the `None` guard — it
decodes unconditionally (`islandview.py:108`, dump 1305-1318, `LOAD_ATTR 56 (data)` right after
`find`). REFERENCE FACT: the 1800 reader is the tolerant one; an 1800 island with no
`MaterialSetFileName` gets `terra_01.xml`, a 117 island with none raises.

### 4.2 Parsing (`materials()`)

`<module>.IslandView.materials`, `islandview.py:113-134`, `islands__islandview.dis.txt:1391-1645`:

```
116  text = files.read(material_set).decode('utf-8','ignore')
118  for block in re.findall(r'<Material>(.*?)\r?\n</>', text, re.S):
119      mid   = int(re.search(r'<ID>(\d+)</>', block).group(1))
120      fname = re.search(r'<FileName>([^<]*)</>', block).group(1).replace('\\','/')
121      rep   = float((re.search(r'<Repetition>([^<]*)</>', block) or [0,'4'])[1])
122      sharp = float((re.search(r'<AlphaSharpness>([^<]*)</>', block) or [0,'1'])[1])
123      out[mid] = {'file':fname, 'repetition':rep, 'sharpness':sharp, 'order':len(out)}
124  for m in out.values():
126      mat = files.read(m['file']).decode('utf-8','ignore')
127      d   = re.search(r'<DiffuseFileName>([^<]*)</(?:DiffuseFileName)?>', mat)
129      m['maps'] = {k: v.replace('\\','/')
                     for k,v in re.findall(r'<(\w+)FileName>([^<]*)</(?:\1FileName)?>', mat)}
131      m['diffuse'] = d.group(1).replace('\\','/') if d else None
132      except Exception: m['maps']=None; m['diffuse']=None
```

Proof: block regex + `re.S` (`:1417-1424`); `<ID>`/`int` (`:1429-1440`); `<FileName>` + `\\`→`/`
(`:1442-1455`); `<Repetition>` with `'4'` (`:1457-1475`); `<AlphaSharpness>` with `'1'`
(`:1477-1495`); `'order': len(out)` (`:1497-1510`); per-material read and the two regexes
(`:1524-1595`); `except Exception` → `maps=None, diffuse=None` (`:1612-1630`).

Per-material fields, REFERENCE FACT:

| field | source | default | used by |
|---|---|---|---|
| `file` | `<FileName>` | — (required) | read to find `diffuse`/`maps` |
| `repetition` | `<Repetition>` | **4** | `albedo()` UV scale (§3.3) |
| `sharpness` | `<AlphaSharpness>` | **1** | parsed, **never used** by the preview |
| `order` | position of the block | `len(out)` | parsed, **never used** by the preview |
| `maps` | every `<*FileName>` | `None` on read failure | editor asset list only |
| `diffuse` | `<DiffuseFileName>` | `None` | `albedo()`; `None` → magenta |

The set is **FileDB XML**: blocks close with `</>`, and the inner map tags may close with `</>` or
with their own name (`</(?:DiffuseFileName)?>`), both accepted (dump 1540, 1548).

`<Repetition>` 4 and `<AlphaSharpness>` 1 are the only defaults in the whole material path.

### 4.3 Texture resolution and the magenta sentinel

`<module>.IslandView.texture`, `islandview.py:136-156`, dump 1674-1848:

```
138  if psd_path in self._tex_cache: return self._tex_cache[psd_path]
142  from models.textures import dds_to_png
144  dds_path = re.sub(r'\.(psd|png|tga)$', '_0.dds', psd_path)
146  data = self.files.read(dds_path)                       # except -> cache None, return None
151  src = Path(tmp)/Path(dds_path).name; src.write_bytes(data)
153  img = Image.open(dds_to_png(src, Path(tmp))).convert('RGB').resize((size, size))
154  arr = np.asarray(img, dtype=np.float32) / 255
155  self._tex_cache[psd_path] = arr
```

Proof: the `re.sub` pattern and replacement (`:1711-1718`); the `try/except` returning `None`
(`:1720-1727`, `:1802-1818`); `write_bytes` (`:1751-1755`); `convert('RGB').resize((size,size))`
(`:1757-1774`); `/255` (`:1782-1792`); cache (`:1794-1797`).

REFERENCE FACT:

* the material XML names a **`.psd`** (or `.png`/`.tga`); the shipped texture is the sibling
  `_0.dds` — a plain extension substitution, so a `.png` normal map also becomes `..._0.dds`.
* the DDS is decoded by **`models.textures.dds_to_png`** (texconv), not by a hand-written decoder.
* every map is forced to **RGB** and resized to `(size, size)`; `size` defaults to **128**
  (class default tuple `(128,)`, `islands__islandview.dis.txt:800`), and `albedo()` calls it with
  no argument.
* values are `0..1` floats, which is why `albedo()` can `clip(out, 0, 1)` and `render_all`
  multiplies by 255 once.
* a material id with **no `materials()` entry, or whose diffuse failed to decode, is painted
  magenta `(1,0,1)`** (`albedo()` `:2492-2494`) — the tool's explicit "missing texture" sentinel.

The reference therefore renders every material at **128²**, regardless of the shipped size. The
2070 converter does not resize at all: `_render_texture` (`terrain2070.py:141-…`,
`islands__terrain2070.dis.txt:1312-…)` decodes the source, writes `_diff.png`, and re-encodes with
`png_to_bc7` (`:1416-1424`) — there is no `resize` call in the function (NOT FOUND in
`_render_texture`, dump 1312-1821). REFERENCE FACT: 2070's 512² DXT5 maps stay 512².

---

## 5. Ground composite — every layer, in order

**This section describes the builder (`islandground`), not `shaded()`.** For an 1800 island the
preview's ground is only §3.3 (`albedo()`) plus §5.6's shading; the layers below are what the tool
*creates* for a 117 island and are the only place grit/beach/painted strokes exist.

### 5.1 The order, as called

`<module>.GroundMixin.material_weights`, `islandground.py:327-356`,
`islands__islandground.dis.txt:2626-2851`:

```
335  mats  = sorted(set(material_of.values()))
337  weights, remaining = self._composite_chunks(texels_per_tile, material_of, index)
342  covered = clip(1 - remaining, 0, 1)
343  base    = clip(1 - covered / BASE_COVER, 0, 1)                 # BASE_COVER = 0.6
344  weights *= where(covered > 0.001, (1 - base) / max(covered,1e-6), 0)
345  sea = material_of.get(BASE_TEXTURE)                            # BASE_TEXTURE = 0
346  if sea is not None: weights[sea] += base
349  if MATERIAL_BLEED > 0 and MATERIAL_BLEED_STRENGTH > 0 and not self.straight:
350      bleed_materials(weights, mats, [classes.get(m,'soil') for m in mats], texels_per_tile)
351  if MATERIAL_BLEND > 0: blend_materials(weights, texels_per_tile)
353  if self.paint:
354      mats, weights = painted_layers(weights, mats, self.paint)
355      weights = paint_strokes(weights, mats, self.paint, texels_per_tile)
356  return mats, weights
```

Proof: `clip(1-remaining)` (`:2680-2688`); `clip(1 - covered/0.6)` (`:2690-2700`);
the `covered > 0.001` renormalisation (`:2702-2723`); `sea`/`+= base` (`:2725-2745`);
the bleed condition (`:2751-2794`); the blend call (`:2796-2805`); paint (`:2807-2827`).

Constants (`islandground.py:13-42`, dump 59-108):

| constant | value | dump |
|---|---|---|
| `BASE_TEXTURE` | `0` | 59-60 |
| `BASE_COVER` | `0.6` | 62-63 |
| `MATERIAL_BLEED` | `6.0` | 65-66 |
| `MATERIAL_BLEED_STRENGTH` | `0.45` | 68-69 |
| `BLEED_ORDER` | `('rock','grass','soil','sand')` | 99-100 |
| `BLEED_REACH` | `{'grass': 12.0, 'sand': 12.0}` | 102-105 |
| `MATERIAL_BLEND` | `0.5` | 107-108 |
| `BEACH_GENTLE`, `BEACH_STEEP` | `0.3`, `0.8` | 261-266 |
| `BEACH_LAND`, `BEACH_SEA`, `BEACH_FADE` | `4.0`, `4.0`, `4.0` | 267-273 |

(`BEACH_*`: the dump pushes `0.3` then `0.8`, `SWAP 2`, then stores `BEACH_GENTLE` /
`BEACH_STEEP` — so `BEACH_GENTLE = 0.3`, `BEACH_STEEP = 0.8`, which is what the formula at
`:199` and the docstring require: 1 on flat ground, 0 on a steep shore.)

`BLEED_INTO` (`:71-97`, `BUILD_MAP 5`) reads as
`{'grass': {'sand','grass','soil'}, 'rock': {'grass','sand'}, 'sand': {'sand','rock'},
'soil': {'soil','sand'}, 'water': set()}`.

### 5.2 Per-chunk layer order (2070 → 117)

`<module>.GroundMixin._composite_chunks`, `islandground.py:292-325`, dump 2280-2590. Its docstring
states the rule: *"The 2070 layers composited per 16×16-tile chunk, each chunk in its own layer
order over a full-coverage base (a merged island-wide order cannot express chunks that disagree: a
beach paints grass over sand, a river bed sand over grass). Layer i keeps a_i of what the layers
above it leave, through 2070's paint curve."*

```
303  for cx, cz, per, layers in self.isl.texture_chunks():
311      gx = (arange(sx0,x1) - x0 + 0.5) / texels_per_tile * (w-1) / per
318      a_ = bilinear(grid/255, gx, gz)
320      if k and idx in curves: a_ = interp(a_, linspace(0,1,256), curves[idx])
321      take = a_ * sub
322      weights[mat][...] += take
323      sub -= take
324  remaining[...] = sub
```

REFERENCE FACT: layers are walked **reversed** (bottom-up, `:314` `reversed(list(enumerate(layers)))`)
and composited as `take = a·sub; sub -= take`, i.e. a top-down alpha-over per chunk, with the
16×16-tile chunk as the unit of ordering.

### 5.3 Bleed, blend

`bleed_materials` (`islandground.py:234-275`, dump 1701-2079) spreads a family's material into its
`BLEED_INTO` neighbours over `BLEED_REACH` tiles at `MATERIAL_BLEED_STRENGTH`, in `BLEED_ORDER`;
`blend_materials` (`:276-287`, dump 2105-2172) applies `MATERIAL_BLEND = 0.5`. Both are
tool-specific heuristics, not engine rules (§9.3).

### 5.4 Beach — the only slope term in the tool

`<module>.beach_map`, `islandground.py:191-206`, dump 1281-1395:

```
198  slope  = maximum_filter(hypot(*np.gradient(h, cell)), 3)
199  gentle = clip((BEACH_STEEP - slope) / (BEACH_STEEP - BEACH_GENTLE), 0, 1)
200  land   = h > 0
201  to_sea = distance_transform_edt(land) * cell
202  to_land= distance_transform_edt(~land) * cell
203  reach  = where(land, to_sea, to_land)
204  limit  = where(land, BEACH_LAND, BEACH_SEA)          # both 4.0
205  band   = clip(1 - (reach - limit) / BEACH_FADE, 0, 1)
206  return rint(255 * gentle * band).astype(uint8)
```

Proof: `maximum_filter(...,3)` (`:1304-1317`); the slope ramp (`:1319-1331`);
`h > 0` (`:1333-1336`); the two EDTs (`:1338-1353`); `reach` (`:1355-1360`); `limit`
(`:1362-1368`); `band` (`:1370-1381`); `rint(255*gentle*band)` (`:1383-1395`).

REFERENCE FACT: with `BEACH_GENTLE=0.3`, `BEACH_STEEP=0.8`, this is
`gentle = saturate((0.8 − slope)/0.5)` — **1 on flat, 0 on steep** — times a 4-tile distance band,
written as one byte per cell. **There is no cliff mask anywhere in the tool** (§9.1).

### 5.5 Water depth, shore mask, grit

* `WaterInfos` (rd3d, `width² × 4` bytes), `<module>.WaterMixin.apply_water_maps`,
  `islandwater.py:178-218`, `islands__islandwater.dis.txt:2020-2407`:

```
191  cell  = size / w
194  depth = -hm[ix_(c,c)] / HEIGHT_UNITS
196  b0    = where(land, 0, 255 * clip(depth / WATER_DEPTH_FULL, 0, 1) ** 1.5)
198  info[...,0] = rint(b0)                       # depth code
199  info[...,1] = 255                            # coast waves
200  info[...,2] = beach_map(-depth, cell)        # beach byte
        info[...,3] stays 0                         # np.zeros(w,w,4): painted foam, none
204  for poly in self._lake_polygons(): ... info[iz,ix,2] = 0    # lakes: duckweed, no beach
214  dist = distance_transform_edt(~land) * cell
216  flow[...,0] = flow[...,1] = 127
217  flow[...,2] = rint(255 * clip(dist / SHORE_MASK_FULL, 0, 1) ** 2)
```

with `WATER_DEPTH_FULL = 5.2` (`islandwater.py:24`, dump 95-96) and `SHORE_MASK_FULL = 12.0`
(`islandwater.py:25`, dump 98-99). Proof: `depth/WATER_DEPTH_FULL` and `** 1.5` (`:2114-2123`);
`255` (`:2149-2152`); `beach_map(-depth, cell)` (`:2154-2161`); lake zeroing (`:2292-2298`);
the flow bytes (`:2361-2391`).

* Grit is **cleared**, never generated: `GroundMixin.clear_grit`, `islandground.py:474-486`,
  dump 3809-3864 — `Terrain/GritMap2/map.data` replaced with zeros of the same length
  (`:3845-3852`), with the docstring explaining why: *"A converted island inherits a full one,
  which lays 117's grass over 2070's ground."*

### 5.6 The preview's own composite (`shaded()`)

`islandview.py:219-236`, `islands__islandview.dis.txt:2610-2785`:

```
220  alb = self.albedo(res_per_tile)
222  h   = self._resample(self.hm, n)
223  gz, gx = np.gradient(h, 1.0 / res_per_tile)
224  normal = dstack([-gx, ones_like(h), -gz]); normal /= norm(...,axis=2,keepdims=True)
226  light  = (-0.5, 0.8, -0.35) / norm(...)
228  shade  = clip(normal @ light, 0, 1) * 0.75 + 0.35
229  img    = alb * shade[..., None]
231  depth  = clip(-h / 20, 0, 1)
232  water  = (0.1, 0.28, 0.4)
233  under  = h < 0
234  img[under] = img[under]*(0.65 - 0.55*depth[under]) + water*(0.35 + 0.55*depth[under])
235  self._draw_splines(img, n / self.size)
236  return clip(img, 0, 1)
```

Proof: `gradient(h, 1.0/res_per_tile)` with unpack order `(gz, gx)` (`:2641-2650`); the normal
(`:2652-2678`); light (`:2680-2687`); `*0.75 + 0.35` (`:2698-2710`); `-h/20` (`:2718-2728`);
water colour (`:2730-2737`); `h < 0` (`:2739-2742`); the mix (`:2744-2767`); `_draw_splines(img,
n/size)` (`:2769-2776`).

Layer order for the offline preview, REFERENCE FACT:

1. `albedo()` — material diffuse at `worldXZ/repetition`, weighted by the slot alpha-over;
2. hill shade — single fixed key light, `NdotL·0.75 + 0.35`;
3. water tint where `h < 0`, graded by `clip(−h/20,0,1)` toward `(0.1,0.28,0.4)`;
4. vector overlays — `_draw_splines` paints rivers/lakes `(40,110,150)` and coast lines
   `(230,40,40)` (§7.3).

No grit, no cliff normal, no beach byte, no painted strokes, no diffuse alpha, no triplanar.

---

## 6. Objects and props

### 6.1 Groups and the area walk

`<module>.Island1800.objects`, `island1800.py:119-129`, `othergames__island1800.dis.txt:1342-1455`:

```
122  for area in self.gm.path('AreaManagerData').findall('#1'):
123      doc = filedb.read(area.find('Data').data)
124      for group in OBJECT_GROUPS:
125          objs = doc.path(f'AreaObjectManager/{group}/objects') or doc.path(f'{group}/objects')
126          for o in (objs.children if objs is not None else []):
127              if not isinstance(o, filedb.Tag): continue
127              if o.find('Position') is None: continue
128              out.append(_object(o, group))
```

`OBJECT_GROUPS = ('GameObject','EditorObject','NaturePreset','Prop')` (`island1800.py:29`,
dump 107-108).

Proof: `findall('#1')` (`:1356-1366`); `filedb.read(area.find('Data').data)` (`:1368-1377`);
the group loop (`:1379-1382`); the two path forms (`:1384-1404`); `children` (`:1406-1412`);
the `isinstance(..., filedb.Tag)` filter (`:1417-1425`); the `Position` filter (`:1426-1432`);
the append (`:1434-1441`).

REFERENCE FACT: **all four groups** are read, one `AreaManagerData` entry at a time; there is no
area/cull/active test and no de-duplication. Objects without `Position` are skipped — that is the
only filter.

### 6.2 Per-object fields

`<module>._object`, `island1800.py:132-141`, dump 1485-1602:

```python
{
 'group':    group,
 'guid':     o.find('guid').u32() if o.find('guid') is not None else 0,
 'position': list(struct.unpack('<3f', o.find('Position').data)),
 'rotation': list(struct.unpack('<4f', orient.data)) if orient is not None else [0,0,0,1],
 'scale':    struct.unpack('<f', scale.data)[0] if scale is not None else 1.0,
 'cfg':      cfg.data.decode('utf-16-le').replace('\\','/') if cfg is not None else '',
 'name':     islandedits.object_name(o),
}
# orient = o.path('Mesh/Orientation'); scale = o.path('Mesh/Scale')
# cfg    = o.path('DynamicVariation/ConfigFilename')
```

Proof: the three `path` lookups (`:1496-1509`); the dict keys and `guid` fallback 0
(`:1511-1528`); `'<3f'` on `Position` (`:1530-1542`); `'<4f'` on `Orientation` with the identity
fallback (`:1544-1560`); `'<f'` on `Scale` with 1.0 (`:1562-1576`); UTF-16 cfg with separators
normalised (`:1578-1592`); `object_name` (`:1594-1600`).

REFERENCE FACT:

* positions are **world units**, three float32, no transform applied;
* rotations are a **quaternion `(x,y,z,w)`**, identity when the tag is absent;
* `scale` is a **single float**, not a vector;
* `cfg` is the model config path (`.cfg`, or `.prp` for a prop) as UTF-16LE, separators normalised.

### 6.3 Terrain-height adaptation

The 1800 reader **does not adapt objects to the terrain**: `_object` copies the stored `Position.y`
verbatim (`:1530-1542`), and nothing in `objects()` samples a height. REFERENCE FACT (absence):
grep of `othergames__island1800.dis.txt` for `heights`/`hm` outside `__init__`/`heights`/
`game_heights` finds no use in `objects()`.

Height adaptation exists only on the **build** side, and only for what the tool itself places:

* grass/props: `scatter` samples the ground under each candidate and rejects it if on the wrong
  side of the waterline — `islandgrass.py:156-164`, `islands__islandgrass.dis.txt:1107-1184`:
  `ys = sample(heights, cx+pad_x, cz+pad_z)/HEIGHT_UNITS`, then
  `if under: if y > -0.05: continue` / `else: if y <= 0.05: continue`.
  Positions get `pad_x/pad_z` (`:1141-1159`), yaw is uniform `2π` (`:1084-1093`), scale uniform in
  `GRASS_SCALE = (0.7, 1.5)` (`:91-92`, `:1095-1105`), and the quaternion is
  `(0, sin(yaw/2), 0, cos(yaw/2))` (`:1223-1252`).
* slot models: `_placed_surface` (`islandslots.py:343-360`, dump 2610-2743) places the model's
  triangles at `(o.x + pad_x, o.y, o.z + pad_z)`, turned by `slot_turn`, and `fill_slots`
  (`islandslots.py:361-…`) raises the ground to `SLOT_FILL_SINK` under the model's lowest surface
  within half a tile.

`scatter`'s budget, REFERENCE FACT: `PROPS_PER_TILE = 3.0`, `MAX_PROPS = 60000`
(`islandgrass.py:30-31`, dump 94-98), `want = int(min(alpha.sum()*3.0, 60000 - len(rows)))`
(`:934-948`), `n = int(min(want/mean*1.1, 4*60000))` (`:1021-1033`), then rejection by density
(`:1051-1077`). `UNDERWATER_LAYERS = (104,)` (`:100-101`) is the one layer that may sit below the
waterline.

### 6.4 Props (`.prp`)

`<module>.prop_parts`, `island1800.py:173-…`, dump 1895-2049: a `.prp` is flattened with
`re.findall(r'<([\w.]+)>([^<]*)</>', text)` (`:1908-1916`) into a dict, then
`MeshFileName` (`:1918-1927`) and the normal/diffuse tags `cPropNormalTex`/`cModelNormalTex`,
`cPropDiffuseTex`/`cModelDiffTex` (`:1951-…`). A `.prp` with no `MeshFileName` returns
`{'parts': [], 'files': []}` (`:1929-1939`).

`A7mViewer.objects` marks `EDITABLE = ('GameObject','EditorObject')` for hand edits
(`editor__a7mviewer.dis.txt:108`) — the other two groups are drawn but not editable.

---

## 7. Water and coast

### 7.1 How the *preview* decides water: `h < 0`, nothing else

`shaded()` uses only the height field (§5.6, `:2739-2742`). The `gamedata WorldManager/Water` bit
grid **is** read — `Island1800.__init__:82`, dump 834-848:

```
82  self.land = np.asarray(read_bits(gm.path('WorldManager/Water')), dtype=bool)
```

— but `self.land` is used **only** by the checker functions, not by `shaded()`/`albedo()`:
`page_deviation` (`islands__islandview.dis.txt:6105-6222`), `check_coast_area` (`:7046-7056`),
`check_herds` (`:7275`), `check_rivers` (`:7693`, `:7812`). Grep of
`islands__islandview.dis.txt` for `land` returns exactly those sites plus the attribute store.

REFERENCE FACT: the bit is **land**, despite the tag name — `check_coast_area` counts
`(~land & (island_area == AREA_ISLAND))` as *water* tiles (`:7046-7056`), and
`AREA_ISLAND = 8193` (`islandgrid.py:14`, dump 48-49). So a set bit means land. (INFERRED: the tag
is named `Water` because it answers "is this tile water?" by the opposite convention; the code's
use is unambiguous.)

### 7.2 Shallow/deep colour

The reference preview has **one** water colour, `(0.1, 0.28, 0.4)`, blended by depth
`clip(−h/20,0,1)` (`:231-234`). It does not read `WaterColorShallow`/`WaterColorDeep`, `ViewDepth`
or any ambient document. NOT FOUND: grep of `islands__islandview.dis.txt` and
`othergames__island1800.dis.txt` for `Shallow|Deep|ViewDepth|Ambient` returns nothing.

The tool's **interactive 3D view** is a different path and does use them: `islands/gamelook`
declares `OCEAN_KEYS = ('WaterColorDeep','WaterColorShallow','ScatterColor','ScatterStrength',
'AbsorptionShallow','ShallowWaterDepth','AbsorptionSmoothness','ViewDepth')`
(`gamelook.py:98`, `islands__gamelook.dis.txt:95-96`) with hard-coded fallbacks
`ColorShallow (0.847,0.839,0.796)`, `ColorDeep (0.365,0.522,0.831)`, `ViewDepth 8.0`
(`:101-114`), and `desktoprender` reads `WaterInfos` for its shader
(`editor__desktop__desktoprender.dis.txt:12392`). Those fallbacks are the *tool's*, not shipped
data — see §9.4.

What the tool *writes* for a converted island is the engine's sea-shading **data**, not a colour:
`WaterInfos` byte 0 = `255·saturate(depth/5.2)^1.5` (0 on land), byte 1 = 255, byte 2 = the beach
byte, byte 3 = 0; `WaterFlow` byte 2 = `255·saturate(dist/12)^2` (§5.5). REFERENCE FACT: the
engine's own shallow/deep ramp lives in the water shader reading those bytes, which is why the tool
writes codes and not RGB.

### 7.3 Coastline

Two separate things:

**`shaded()` overlays** — `_draw_splines`, `islandview.py:238-252`, dump 2815-2985: it converts the
image to PIL, draws each `splines()` entry, and writes it back:

| kind | draw | colour | width |
|---|---|---|---|
| `River` | `line` | `(40,110,150)` | `max(1, int(mean(widths)·scale))` |
| `Lake` | `polygon` fill | `(40,110,150)` | — |
| `CoastLine` | `line` | `(230,40,40)` | `max(2, int(scale))` |

Proof: the kind tests and colours (`:2894-2966`); `mean(widths)` and `max(1, int(...))`
(`:2900-2928`); `polygon` (`:2937-2944`); `max(2, int(scale))` (`:2953-2965`).

`splines()` — `islandview.py:254-273`, dump 2998-3198 — reads `gamedata AreaManagerData → Data →
AreaObjectManager/EditorObject/objects` (or `EditorObject/objects`), picks the first of
`('River','Lake','CoastLine')` that the object has as a child tag (`:3077-3088`, genexpr
`:3201-3239`), then `BezierPath/Path/BezierCurve` children with a `p` tag (three float32) and an
optional `w` float (`:3127-3174`). REFERENCE FACT: a spline is a **polyline in world units**, with
per-knot widths; the preview draws it flat at `y = 0` (it never uses the point's y).

**`coast_splines()`** — the build side, `islandcoast.py:78-107`,
`islands__islandcoast.dis.txt:775-1088` — turns 2070 `CoastBuildingLines/Points` into `CoastLine`
splines with the knots at `COAST_WATER_LEVEL = 0.45` (`islandcoast.py:12`, dump 47-48) and the
normal flipped to the water side by sampling `_is_land` at ±2/±4/±6 tiles (`:978-1024`, genexprs
`:1110-1203`). `COAST_BAND = 3`, `COAST_WATER_REACH = 24`, `COAST_SHIFT = (-2,3)`,
`RIVER_GRID_COAST = 6.0`, `COAST_PROFILE = (0.38,0.49,0.5,0.5)`, `COAST_RAMP = 2.0`,
`COAST_FLAT = (0.45,0.85)` (dump 47-73).

### 7.4 Rivers and lakes

`WaterMixin.splines` (`islandwater.py:221-226`, dump 2452-2543) returns
`[Spline('River', pts, widths=…, speeds=river_speeds(pts, falls))]` +
`[Spline('Lake', poly, y=level)]` + `coast_splines()`. `_lake_polygons`/`_carve_lakes`
(`islandwater.py:1404-1996`) carve 2070 lake outlines into basins with `LAKE_DEPTH = 0.4`
(`islandwater.py:19`, dump 89-90) and `LAKE_RIM = 0.1` (`islandwater.py:20`, dump 92-93).

---

## 8. What our viewer should copy (REFERENCE FACT unless marked)

1. **`.a7m` is an RDA; `gamedata.data`/`rd3d.data` are members; `.a7minfo` is a sibling.** Do not
   look for `.a7minfo` inside the archive (§1.2).
2. **FileDB v1/v2/v3 differ only by footer + node-header width + attribute padding.** v1 has no
   magic and a u16 node id + varint attribute size; v2 has `-2` + `<iI`; v3 has `-3` + `<iI` +
   8-byte attribute padding. Reading the version from the last int32 is enough; nothing else in
   the reader needs it (§1.3).
3. **The three height divisors**: coarse `raw/256`, game `raw/128`, LOD mesh `(u16−32768)/64`
   with x/z `/32`, page `(u16−32768)/256` + deltas. A single "height scale" cannot serve all four
   (§2).
4. **`MaterialIDs2`/`MaterialAlphas2` are typed u32 arrays, not images**, and the 117 `.dds` files
   are containers with a 128/148-byte header in front of the same u32 payload. Skip the header,
   reshape, done — no texconv (§3.1).
5. **Six 5-bit fields per u32, block size read from `MaterialIDBlockSize`** (never hard-coded),
   alphas `/31`, ids `0..31` (§3.2).
6. **`MaterialIDs2` block covers `block²` texels**; `MaterialAlphas2` is per texel; the arrays are
   `(n/block)²` and `n²` and the reader validates the byte lengths before trusting them (§3.1).
7. **UV = `frac(worldXZ / Repetition) × textureSize`, row = z, no flip**, with
   `Repetition` floored at 0.25 and defaulting to 4 (§3.3, §4.2).
8. **The magenta `(1,0,1)` sentinel** for a material id with no diffuse — the one presentation
   rule worth keeping, because it makes a data hole visible instead of plausible (§4.3).
9. **`WorldManager/Water` is a land bit grid** with `AreaIDs == 8193` marking the island area —
   the correct source for "is this tile land", independent of height (§7.1).
10. **`WaterInfos`/`WaterFlow` byte semantics**: `[depth code, 255, beach, 0]` and
    `[127,127,shore]`; the depth ramp is `saturate(depth/5.2)^1.5`, the shore ramp
    `saturate(dist/12)^2` (§5.5, §7.2).
11. **`beach = saturate((0.8 − slope)/0.5) × saturate(1 − (dist − 4)/4)`** with
    `slope = max-filtered |∇h|`, `dist` = EDT to the waterline — a byte, not a colour (§5.4).
12. **`clear_grit` is a real engine constraint**: `Terrain/GritMap2` is a full-coverage detail
    layer, so a converted island must zero it or 117's grass detail covers the new ground (§5.5).
13. **Objects: all four groups, world-space position, quaternion `(x,y,z,w)`, scalar scale,
    UTF-16 cfg path, `guid` as u32.** No terrain snapping is stored — the y in `Position` is
    already the height (§6.2).

## 9. Where the reference is only an approximation — do not copy

### 9.1 There is no cliff rule at all

Grep of every dump for `cliff` returns: the `COAST_FLAT` docstring ("not cliffs"),
`riverbanks`' bank-flatten guard, `materialorder`'s family word list, `objects2070`'s prose, and
`WaterInfos`' "no cliff foam" comment — **no cliff mask, no slope threshold, no rock blend**. The
only slope term is `beach_map`'s `gentle`, and it is a beach byte (§5.4). Any cliff mask
(`saturate((slope − 0.15)·5)` or otherwise) is invented. Our viewer's cliff layer comes from the
shipped `CliffNormalTexture` + `BlendSplat` (`Dx12Viewer.cs:563`), which is the engine's, and is
correct precisely because it is not this.

### 9.2 The 1800 material-map fallback cannot work

`Island1800.material_maps` falls back to `super().material_maps()` — the **117** path, which reads
`_gamedata/<stem>/materialmaps/0/matid.dds` (`island1800.py:96-97` → `islandview.py:159-165`).
An 1800 island does not ship those files, so the fallback raises `FileNotFoundError` from
`Files.read` rather than degrading. INFERRED (from the two code paths; no guard exists between
them). Treat the guard as a *length sanity check*, not as a working fallback.

### 9.3 Slot-order alpha-over is not the engine's compositing

`weights()` composites **slots 5→0** with `alpha[0]=1` (§3.3), and `albedo()` then **sums per
material id**. The shipped engine composites **per material id in material-set list order** with
`BlendSplat(diffuseAlpha, coverage, sharpness)` and `clip(coverage−0.02)`
(`terrain_baking.fx:287-361`, `functions_terrain_internal.fxh:147-170`; our viewer implements it at
`Dx12Viewer.cs:468-529`). The reference's model:

* ignores the diffuse texture's **alpha** (the engine's layer gate);
* ignores `<AlphaSharpness>` (parsed, never used — §4.2);
* ignores the set's **list order** (it uses slot order);
* has no `clip(coverage − 0.02)` cut-off, so a 1/31 alpha still contributes colour.

Copy it only if the goal is to reproduce *this preview*, never to reproduce the game.

### 9.4 The preview's lighting and water are not the game's

`shade = clip(N·L,0,1)·0.75 + 0.35` with a fixed `L = (−0.5,0.8,−0.35)` and a single water colour
`(0.1,0.28,0.4)` graded by `−h/20` (§5.6). There is no sun direction, no ambient document, no
`WaterColorShallow`/`Deep`, no `ViewDepth`, no specular, no shadow, no triplanar. The constants
0.75/0.35/0.1/0.28/0.4/20 are the *tool's*, with no shipped file behind them. Our viewer's light
direction comes from the session's ambient document and its water from `<Water>` settings
(`AmbientSettings.cs:24-26,155-156`); those are the ones to keep.

### 9.5 128² textures

`texture()` resizes every map to 128² (§4.3) and `albedo()` then indexes `tex[v,u]` with
nearest-texel integer coordinates — no bilinear filtering, no mip. That is fine for a thumbnail and
wrong for a renderer: the shipped maps are 256²/512²/1024² and the engine samples them with a
sampler. Our viewer keeps the shipped edge: the array edge is the largest shipped edge in the set,
every slice is resampled to that common edge because a `Texture2DArray` needs one size, and the log
prints `<source>-><target>` per map kind (`Dx12Viewer.cs:5433-5457`, `:5481-5483`, `:5554-5555`). No
cap, no frame-density downscale.

### 9.6 The builder's heuristics are conversion policy, not engine rules

`BASE_COVER = 0.6`, `MATERIAL_BLEED = 6.0` / strength `0.45`, `MATERIAL_BLEND = 0.5`, the
`BLEED_INTO` family sets, `BEACH_LAND/SEA/FADE = 4.0`, `WATER_DEPTH_FULL = 5.2`,
`SHORE_MASK_FULL = 12.0`, `PROPS_PER_TILE = 3.0`, `GRASS_SCALE = (0.7,1.5)`, `MAX_PROPS = 60000`,
`COAST_PROFILE = (0.38,0.49,0.5,0.5)`, `COAST_WATER_LEVEL = 0.45` — every one of these is a number
the converter chose. They produce a *plausible converted island*; none is read from a shipped file.
Copying them into a renderer would be the "game value typed in because it looks right" failure
`AGENTS.md` forbids.

### 9.7 Sampling discipline on this audit

Every structural claim above was read from the **one** shipped build of the tool (the PYZ in
`reference/Anno1800IslandEditorPreview.exe_extracted`). No Anno 1800 install was available, so no 1800
`rd3d.data` was measured: the shapes `(n/block)²` and `n²`, the `block`-texel coverage and the
`2 texels/WS` implication are **code facts**, not measurements of a shipped island. The 117 side
was cross-checked against the writer, which is independent evidence for the packing (§3.4).

---

## 10. Table — layer, reference rule, evidence, our viewer status

| layer | reference rule | evidence | our viewer status |
|---|---|---|---|
| `.a7m` container | RDA archive; every member read to RAM; `gamedata.data`+`rd3d.data` are members, `.a7minfo` is a sibling | `_members` `island1800.py:50-57` — `othergames__island1800.dis.txt:399-520`; `__init__:63-86` — `:629-891` | **implemented** (`IslandCatalog`/`IslandDump` treat `.a7m` as the container, `.a7minfo` as the sibling; `docs/anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md`) |
| FileDB layouts | v3 magic `-3`, v2 `-2`, v1 none; v1 u16 node id + varint size, v2/v3 `<iI>`; v3 pads attribute bodies to 8 | `version` `filedb.py:62-68` — `formats__filedb.dis.txt:732-779`; `_tables:114-123` — `:1160-1246`; `read:126-159` — `:1274-1465`; `_pad:58-59` — `:684-704` | **implemented** (`GameProfiles.Anno1800` declares FileDB 1,2,3; schema `Anno1800Island.Rd3d.xml`) |
| coarse height | `CoarseHeightMap` int16 **÷256** world units; `size=(w−1)//2`; rows = z | `island1800.py:77-80` — `:778-820`; `heights()` `:100-102` — `:1048-1063`; `HEIGHT_UNITS=4.0` `islandgrid.py:10` — `:45-46` | **implemented** — `CoarseHeightSampler` (raw/256), `Terrain.cs:154` |
| game height | `TerrainManager/HeightMap` int16 **÷128**; `(−1, w)` reshape | `island1800.py:104-108` — `:1089-1137`; `HEIGHT_SCALE=64·HEIGHT_UNITS` `:32-33` — `:113-116` | **audit only** — `IslandGeometryAudit.cs:322-326` compares sizes, not rendered |
| page bands | 528 texels (512 + 2×8), 16 tiles at L0, `texel = tiles/512`; height = coarse + `clip(page−coarse, ±1)` | `gameterrain.py:22-25` — `:62-72`; `near_heights:57-93` — `:490-869` | **implemented** — `TerrainHeightPages.cs` (528×528, border 8, bilinear, finest-level selection) |
| page deltas | `(u16−32768)/256` then per band `f = page_up2(f) + (code−half)·256/(scale·half)`, 4-tap `−3/128, 29/128, 111/128, −9/128` | `rebuild_page` `gameterrain.py:28-43` — `:125-299`; `PAGE_TAPS` `islandterrain.py:138` — `:114-115`; `page_up2:144-157` — `:1112-1213` | **partial** — `TerrainHeightPages` sums the bands and upsamples **bilinearly** (`HEIGHT-PAGE.md` "Retraction"), not with the 4-tap kernel |
| LOD `.tmc` heights | `<HHH>`: x/32, z/32, `(y−32768)/64`; barycentric at pixel centres, `≥−0.0001` | `lod_heights` `islandview.py:317-356` — `:3731-4317` (`:3936-3957`, `:4120-4142`) | **implemented** — `.tmc` mesh reader (`RdmMesh`/`Terrain` `MeshPage`) |
| material map shapes | `ids` = `(n/block)²` u32, `alphas` = `n²` u32, both length-checked | `island1800.py:88-98` — `:916-1022` | **implemented** — `TerrainMaterialMap`, `IslandSceneLoader.cs:170-171` |
| 117 material map storage | `.dds` = 128/148-byte header + raw u32 payload (4 B/texel) | `material_maps.load` `islandview.py:159-163` — `:1905-1964`; `replace_dds_pixels` `islandterrain.py:292-300` — `:2394-2468` | **implemented** (rd3d raster; `MaterialMapStorageKind.Rd3dRaster`) |
| 6×5-bit packing | slot `s` = bits `5s…5s+4`; ids `&31`; alphas `/31` | `coverage` `islandview.py:172-175` — `:2007-2092`; writer `encode_materials` `islandground.py:389-417` — `:3043-3318` | **implemented** — `Dx12Viewer.cs:362-400` (`GetMaterialCoverageInfo`) |
| coverage vs weights | `coverage()` = raw per-slot; `weights()` = slot-5→0 alpha-over with `alpha[0]=1` | `coverage` `:1990-2096`; `weights` `islandview.py:186-191` — `:2249-2295` | **not used** — viewer uses engine `GetCoverageFromInfo` (sum per id), not slot order |
| material albedo | `diffuse(frac(worldXZ/rep)·texSize)`, per-id weight sum, `clip(0,1)` | `albedo` `islandview.py:197-217` — `:2348-2582` | **implemented (engine path)** — per-pixel `SampleTextures`, repetition from `t19` |
| material set | `terra_01.xml` default; `<Material>` blocks, `<ID>/<FileName>/<Repetition>=4/<AlphaSharpness>=1`, `order=len(out)` | `island1800.py:83-84,28` — `:850-871,104-105`; `materials()` `islandview.py:113-134` — `:1391-1645` | **implemented** — `TerrainMaterialColors` reads the set's `Repetition`/`AlphaSharpness`/grit |
| texture resolution | `.psd`→`_0.dds`, RGB, resize **128²**, `/255` | `texture()` `islandview.py:136-156` — `:1674-1848`; default `(128,)` — `:800` | **not copied** — shipped DDS edge kept; slices resampled to the array's common (largest shipped) edge, `source->target` printed (`Dx12Viewer.cs:5433-5457`, `:5554`) |
| magenta sentinel | id with no diffuse → `(1,0,1)` | `albedo` `:2492-2494` | **implemented** — `Terrain.cs:1560,1619,1650` (vertex colour for a material id with no resolved surface) |
| hill shade | `clip(N·L,0,1)·0.75 + 0.35`, fixed `L=(−0.5,0.8,−0.35)` | `shaded` `islandview.py:223-229` — `:2641-2716` | **not copied** — viewer uses the session's light direction (`AmbientSettings`) |
| water (preview) | `h<0`, `clip(−h/20,0,1)`, colour `(0.1,0.28,0.4)` | `shaded` `:231-234` — `:2718-2767` | **not copied** — engine water surface, shipped `<Water>` colours + `ViewDepth` (`Dx12Viewer.cs:715-751`) |
| land/water grid | `WorldManager/Water` bit = **land**; `AreaIDs==8193` = island area; preview does **not** use it | `island1800.py:82` — `:834-848`; `check_coast_area` — `:7046-7056`; `AREA_ISLAND=8193` `islandgrid.py:14` — `:48-49` | **absent** — `WorldManager/Water/bits` is in the schema (`…Anno1800Island.GameData.xml:106-108`) but no C# reader consumes it; water is decided by geometry/sea level |
| beach byte | `saturate((0.8−slope)/0.5)·saturate(1−(dist−4)/4)`, `slope = maxfilter(abs(grad h))` | `beach_map` `islandground.py:198-206` — `:1281-1395` | **absent** |
| sea shading bytes | `WaterInfos=[depth,255,beach,0]`; `WaterFlow=[127,127,shore]`; `saturate(d/5.2)^1.5`, `saturate(dist/12)^2` | `apply_water_maps` `islandwater.py:191-217` — `:2020-2407` | **absent** — no map is read; only `GameEngineConstants.cs:31` mentions `WaterFlow` (a comment about river speeds) |
| grit | **cleared** (`Terrain/GritMap2` zeroed), never generated | `clear_grit` `islandground.py:474-486` — `:3809-3864` | **implemented** — shipped `GritMap2` as coverage `t21` + `GritDiffuse` `t22` |
| cliff | no rule exists; the engine's `CliffNormalTexture` + `BlendSplat` is the only cliff | grep `cliff` (12 hits, all prose/guards) — §9.1 | **implemented (engine)** — `CliffNormalTexture` `t20`, `Dx12Viewer.cs:563` |
| painted strokes | soft round brush along points, `cover` max-ed, `weights *= 1−cover`, `weights[k] += cover` | `stroke_cover` `islandground.py:123-148` — `:684-1013`; `paint_strokes:99-120` — `:513-644` | **absent** (no 1800 equivalent — it is a converter feature) |
| layer order (build) | per 16×16-tile chunk, reversed, `take=a·sub; sub−=take`; then sea base, bleed, blend, paint | `_composite_chunks` `islandground.py:292-325` — `:2280-2590`; `material_weights:327-356` — `:2626-2851` | **n/a** — viewer renders one stored map, it does not build one |
| coast lines | `CoastLine` polyline, red `(230,40,40)`, width `max(2,int(scale))`; build side knots at `y=0.45`, normals flipped seaward | `_draw_splines` `islandview.py:238-252` — `:2815-2985`; `splines():254-273` — `:2998-3198`; `coast_splines` `islandcoast.py:78-107` — `:775-1088` | **absent** |
| objects | 4 groups from `AreaManagerData`; `guid/position(3f)/rotation(4f)/scale(1f)/cfg(utf-16)/name` | `objects()` `island1800.py:119-129` — `:1342-1455`; `_object:132-141` — `:1485-1602` | **implemented** — `PropModels`/`ObjectConfig` (117 `.cfg`/`.prp`) |
| object height adaptation | none stored — `Position.y` is already the height; only the builder snaps (grass, slots) | §6.3 (`_object` `:1530-1542`; `scatter` `:1107-1184`) | **implemented as stored** — props placed at `Position` |
| grass scatter | density layer → `want=min(Σα·3, 60000)`, rejection sample, yaw `U(0,2π)`, scale `U(0.7,1.5)` | `scatter` `islandgrass.py:93-178` — `:732-1345` | **n/a** — viewer draws stored `PropGrid` instances, does not scatter |
| props | `.prp` flattened by `<tag>value</>`; `MeshFileName`, `cProp*`/`cModel*` maps | `prop_parts` `island1800.py:173-…` — `:1895-2049` | **implemented** — `.prp` reader in `PropModels` |

**Legend.** *implemented* = our viewer does the same thing; *implemented (engine)* = our viewer
does what the shipped engine does, which is not what the reference tool does; *partial* = same
input, different reconstruction; *absent* = not read/rendered at all; *not used* = the reference
computes it but the engine path replaces it; *not copied* = deliberately different; *n/a* = a
build-time rule with no render-time counterpart.
