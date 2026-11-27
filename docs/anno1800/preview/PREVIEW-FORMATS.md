# PREVIEW-FORMATS — formats, readers and asset pipeline of `Anno1800IslandEditorPreview`

Game: 1800        Topic: preview
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Audit of the reference converter (`anno2070_to_117`, shipped as `Anno1800IslandEditorPreview.exe`).
Every claim below is cited to a **code object + source line + bytecode opcode**. Nothing is taken from a
docstring alone; docstrings are quoted only when the bytecode next to them confirms the statement.

**Provenance of the evidence.** The reference is a frozen CPython 3.14 `PYZ`; the disassembly used here is
`C:\Users\vadim\AppData\Local\Temp\opencode\pydecomp\dis\*.dis.txt`, produced with
`py -3.14 dump314.py <file.pyc> <out.txt>` from
`reference/Anno1800IslandEditorPreview.exe_extracted\PYZ.pyz_extracted\anno2070_to_117\`. The cited `dis/...:NNN`
line numbers are lines of those dumps; the `module.py:NN` numbers are the `firstline`/line-table entries the
disassembler prints, i.e. the reference's own source lines.

**Direction rule applied.** A function is called a *reader* only where its bytecode reaches a parse/decode
call (`struct.unpack*`, `zlib.decompress*`, `ET.parse`/`fromstring`, `json.loads`, `int.from_bytes`,
`Image.open`, or a `read` on a stream/file). It is called a *writer* where it reaches `struct.pack`,
`ET.tostring`, `write_bytes`, `zlib` compress, `write_v22`/`write_rdm`, or a subprocess that writes a file.
`§6` is the full ledger; `§8` lists the places where the reference is a converter heuristic rather than an
engine fact and must not be copied as engine behaviour.

---

## 0. Module inventory and direction

| module | what it is | direction | evidence |
|---|---|---|---|
| `formats/rda.py` | RDA archive container (V1.1 / V2.0 / V2.2) | **reader** (`RdaArchive`) **+ writer** (`write_v22`, `write_v22_stored`, `write_v20`, `write_v11`) | `dis/formats__rda.dis.txt:1381-1535` (class), `:3350-3609` (writers) |
| `formats/filedb.py` | FileDB binary tree (v1 / v2 / v3) | **reader** (`read`) **+ writer** (`write`) | `dis/formats__filedb.dis.txt:1274`, `:2014` |
| `formats/isd2070.py` | 2070 `.isd`/`.www` tag tree | reader `parse` + writer `serialize` | `dis/formats__isd2070.dis.txt:11` consts `b'<(/?)([A-Za-z0-9_ .]*)>'` |
| `formats/rdmread.py` | `.rdm` mesh/skeleton/animation | **reader** (`read_rdm`) | `dis/formats__rdmread.dis.txt:11` |
| `formats/rdmwrite.py` | `.rdm` | **writer** (`write_rdm`, `write_animation_rdm`) | `dis/formats__rdmwrite.dis.txt:11` |
| `formats/rdmio.py` | RDM header constants at fixed offsets | reader of a 20-byte header (`mesh_blocks`) | `dis/formats__rdmio.dis.txt:11` `b'RDM\x01\x14\x00\x00\x00'` |
| `formats/rdmglb.py` | RDM → binary glTF | reader + glTF writer | `dis/formats__rdmglb.dis.txt:11` |
| `formats/rdp117.py` | 117 baked particles | reader `parse_rdp` + writer `write_rdp` | `dis/formats__rdp117.dis.txt:11` |
| `models/textures.py` | DDS/PNG via **texconv** | **no in-Python DDS decoder**; `dds_info` reads 16 header bytes; `write_solid_dds` writes | `dis/models__textures.dis.txt:1653-1711`, `:1456-1581` |
| `models/texturerefs.py` | 2070 map → 117 map naming + conversion | calls `convert_dds` (texconv) | `dis/models__texturerefs.dis.txt:155-320` |
| `models/cfg2070.py` | 2070 `.cfg` XML | **reader** (`parse_cfg`) | `dis/models__cfg2070.dis.txt:5426` |
| `models/cfg117.py` | 117 `.cfg` XML | **writer only** (`render_cfg`) | `dis/models__cfg117.dis.txt:12` docstring *"written from the converted parts"*, `:7538` `render_cfg` |
| `models/fc117.py` | 117 `.fc` feedback config | **writer** (`convert_fc`) + reader of 2070 `feedbackconfigdata.xml` (`read_groups`) | `dis/models__fc117.dis.txt:2103`, `:6285` |
| `models/ifo117.py` | `.ifo` info file | reader of 2070 `.ifo` (`parse_ifo2070`) + writer (`convert_ifo`) | `dis/models__ifo117.dis.txt:11` |
| `sources/toolone.py` | ToolOne `assets.xml`/`templates.xml`/`properties.xml` | **reader** (`ET.parse`) | `dis/sources__toolone.dis.txt:1396-1430`, `:1820` |
| `sources/assetdb.py` | typed model over those trees | pure transform | `dis/sources__assetdb.dis.txt:5-12` |
| `sources/overlay.py` | 2070 install as the engine mounts it | path-index **reader**; extracts to cache (**writer**) | `dis/sources__overlay.dis.txt:1540-1639`, `:1845-1944` |
| `sources/anno117.py` | installed 117 | **reader** (`Anno117Assets`, `Anno117Files`) | `dis/sources__anno117.dis.txt:12` |
| `infra/buildcache.py` | content-addressed step cache | reader+writer of its own files | `dis/infra__buildcache.dis.txt:1919`, `:2015` |

**There is no `formats/dds.py`.** The shipped `formats/` folder contains exactly
`__init__`, `filedb`, `isd2070`, `rda`, `rdmglb`, `rdmio`, `rdmread`, `rdmwrite`, `rdp117`
(directory listing of `…\anno2070_to_117\formats\`). All DDS work lives in `models/textures.py` and is
delegated to the external `texconv`.

---

## 1. RDA archive reading

### 1.1 Versions and constants (REFERENCE FACT)

`dis/formats__rda.dis.txt:84-100` (module level):

```
FILE_PATH_BYTES = 520     :84  LOAD_CONST 520 / STORE_NAME
FLAG_COMPRESSED = 1       :87  LOAD_SMALL_INT 1
FLAG_ENCRYPTED  = 2       :90  LOAD_SMALL_INT 2
FLAG_CONTIGUOUS = 4       :93  LOAD_SMALL_INT 4
FLAG_DELETED    = 8       :96  LOAD_SMALL_INT 8
INDEX_CACHE_VERSION = 2   :99  LOAD_SMALL_INT 2
```

`dis/formats__rda.dis.txt:135-181`:

| const | `name` | `magic` | `padding` | `uint` | `seed` |
|---|---|---|---|---|---|
| `V2_0` | `'2.0'` | `'Resource File V2.0'.encode('utf-16-le')` (**36 B**) | **1008** | `'I'` | **666666** |
| `V2_2` | `'2.2'` | `b'Resource File V2.2'` (**18 B**) | **766** | `'Q'` | **1908874353** |
| `V1_1` | `'1.1'` | `b'Crypted Resource File V1.1'` (**26 B**) | **230** | `'I'` | **666666** |

`VERSIONS = (V2_0, V2_2)` — `:168-171` (`BUILD_TUPLE 2`). **V1.1 is not in `VERSIONS`**; it is detected
separately (§1.2). `V1_HEADER = 260` (`:173`), `V1_ENTRY = struct.Struct('<256s5I')` → 276 B (`:176-181`).

Derived, not guessed: `first_block_pos = len(magic) + padding` (`dis/…rda:643-661`, `RdaVersion.first_block_pos`
= `len(self.magic) + self.padding`) → **V2.0 = 1044, V2.2 = 784, V1.1 = 256**. The V1.1 number is
corroborated by `_parse_v1`, which reads the entry count at `V1_HEADER - 4` = **256** (`dis/…rda:2530-2541`).

Layouts implied by the structs (`RdaVersion.uint_size/block_header/file_header_tail/file_header_size/blob_info`,
`dis/…rda:598-844`):

| | V2.0 | V2.2 |
|---|---|---|
| `block_header` = `'<II' + uint*3` | 8+12 = **20 B** | 8+24 = **32 B** |
| `file_header_tail` = `'<' + uint*5` | 20 B | 40 B |
| `file_header_size` = 520 + tail | **540 B** | **560 B** |
| `blob_info` = `'<' + uint*2` | 8 B | **16 B** |

The five block-header fields are, in order, `flags, num_files, comp_hdr_size, uncomp_hdr_size, next_block`
— proven by `_write` at `dis/…rda:3762-3777` (`block_header.pack(flags, 1, len(packed_header), len(header), 0)`)
and by `_parse_block` unpacking five values (`:2709-2712`).

### 1.2 Version detection (REFERENCE FACT)

`detect_version` (`dis/formats__rda.dis.txt:872-931`):

```
for v in VERSIONS:  if head.startswith(v.magic): return v        :883-902
return V1_1 if decrypt(head[:len(V1_1.magic)+1], V1_1.seed).startswith(V1_1.magic) else None   :906-931
```

`RdaArchive.version` reads **only the first 64 bytes** (`:1674-1678`, `f.read(64)`) and raises
`': not an RDA archive (unknown magic)'` when nothing matches (`:1695-1702`).

### 1.3 Key stream and decryption (REFERENCE FACT)

`_LCG_MUL = 214013`, `_LCG_INC = 2531011` (`dis/…rda:190-194`). `_keystream_bytes` (`:961-1057`):

```
x = (x * 214013 + 2531011) & 0xFFFFFFFF          :1014-1021
out += ((x >> 16) & 0x7FFF).to_bytes(2, 'little') :1023-1033
```

Note the mask is **`0x7FFF` (15 bits), not `0xFFFF`** — MSVC `rand()` semantics; every 2-byte key word has
its top bit clear. The stream is cached per seed in `_keystreams` (`:972-981`, `:1045-1049`).

`decrypt` (`:1087-1144`) XORs **only the even-length prefix**; a trailing odd byte is left as-is
(`even = len(data) & -2`, `:1098-1103`; `body + data[even:]`, `:1139-1144`).

`_decode(data, flags, seed, expected_size)` (`:1178-1249`) applies, in this order:
`FLAG_ENCRYPTED → decrypt` (`:1189-1199`), then `FLAG_COMPRESSED → zlib.decompressobj().decompress+flush`
(`:1201-1222`), then verifies `len(data) == expected_size` and raises
`'decoded N bytes, expected M'` (`:1224-1246`).

### 1.4 Index walk (REFERENCE FACT)

`_parse_index` (`dis/…rda:2289-2450`):

```
f.seek(v.first_block_pos)                                  :2340-2345
next_block = unpack('<' + v.uint, f.read(v.uint_size))     :2347-2361
file_size  = path.stat().st_size                           :2363-2368
while 0 < next_block < file_size and next_block not in seen:   :2374-2390
    seen.add(next_block)                                   :2393-2397
    for entry in self._parse_block(f, next_block): entries[entry.path] = entry   :2399-2411
    f.seek(next_block); *_, next_block = v.block_header.unpack(f.read(size))      :2416-2435
```

Two consequences worth copying exactly:

* **A block pointer of `0` terminates the walk** (the `0 <` half of the guard), and a pointer `>= file_size`
  terminates it too. The reference does not require the last pointer to equal the file size.
* `entries[entry.path] = entry` means **a later block's entry with the same path replaces an earlier one**.

### 1.5 Block parse (REFERENCE FACT)

`_parse_block` (`dis/…rda:2676-2890`):

```
flags, num_files, comp_hdr_size, uncomp_hdr_size, _next = block_header.unpack(...)   :2699-2712
if flags & FLAG_DELETED or num_files == 0: return                                     :2714-2727
headers_start = offset - comp_hdr_size                                                :2735-2737
if flags & FLAG_CONTIGUOUS:                                                           :2739-2743
    f.seek(offset - blob_info.size); blob_comp, blob_size = blob_info.unpack(...)     :2746-2766
    headers_start = offset - blob_info.size - comp_hdr_size                           :2768-2774
    blob_offset   = headers_start - blob_comp                                         :2776-2778
f.seek(headers_start); raw = f.read(comp_hdr_size)                                    :2780-2790
headers = _decode(raw, flags & (FLAG_COMPRESSED|FLAG_ENCRYPTED), v.seed, uncomp_hdr_size)  :2792-2802
rec_size = v.file_header_size                                                         :2804-2806
path = rec[:520].decode('utf-16-le', errors='replace').rstrip('\x00')                 :2848-2860
data_offset, comp_size, size, mtime, _unused = file_header_tail.unpack(rec[520:])     :2862-2875
yield RdaEntry(path, flags, data_offset, comp_size, size, mtime, blob_offset, blob_comp, blob_size)  :2877-2887
```

So the on-disk order for a contiguous block is
**`[compressed blob][blob_info][compressed headers][block header]`**, and `entry.offset` is an offset
**inside the decompressed blob**, not a file offset.

`_write` confirms the writer's side (`dis/…rda:3640-3851`): `[file data][compressed header][block header]`
per block (`:3713-3777`), then the `next_block` field is patched at `off + 2*uint.size` (`:3810-3822`) and the
first-block pointer at `first_block_pos` (`:3828-3845`).

### 1.6 Member read (REFERENCE FACT)

`read_entry` (`dis/…rda:2994-3118`):

```
if entry.contiguous:                                   :3005-3008
    blob = self._blob(entry)                           :3011-3015
    data = blob[entry.offset : entry.offset+entry.size] :3017-3025
    if len(data) != entry.size: RdaError(': blob slice out of range')  :3027-3048
else:
    f.seek(entry.offset); raw = f.read(entry.compressed_size)          :3066-3078
    if len(raw) != entry.compressed_size: RdaError(': truncated data')  :3086-3107
    return _decode(raw, entry.flags, version.seed, entry.size)          :3109-3118
```

`_blob` caches the decoded blob **by `blob_offset`** in `self._blobs` (`:3176-3183`, `:3222-3238`), decoded
with `entry.flags` and `entry.blob_size`.

`read(path)` is a dict lookup plus `FileNotFoundError('<archive name>:<path>')` (`:2937-2966`).
`__contains__`/`__iter__`/`__len__` are plain dict views (`:1856-1913`).

### 1.7 The `.a7m` path (REFERENCE FACT)

An `.a7m` is **not a separate format**: it is an RDA **V2.2** archive. Two independent proofs:

1. `write_v22`'s docstring + code — `dis/formats__rda.dis.txt:3357`:
   *"A V2.2 archive in the layout of 117's island `.a7m` files: one block per file, file data and file
   headers zlib-compressed (flag 1), blocks chained, the last one pointing at the end."* The body calls
   `_write(files, V2_2, FLAG_COMPRESSED, timestamp)` (`:3350-3368`).
2. The 1800 reader: `_members(a7m)` (`dis/othergames__island1800.dis.txt:399-470`) writes the bytes to a
   `NamedTemporaryFile(suffix='.a7m', delete=False)`, opens `RdaArchive(fh.name)`, and builds
   `{e.path: arc.read(e.path) for e in arc}` — i.e. it feeds `.a7m` bytes straight to the RDA V2.2 reader.

Members read from it (`Island1800.__init__`, `dis/othergames__island1800.dis.txt:629-880`):

| member | read by | evidence |
|---|---|---|
| `gamedata.data` | `filedb.read` | `:726-734` |
| `rd3d.data` | `filedb.read` | `:736-744` |
| `<folder><stem>.a7minfo` | `filedb.read(files.read(...))` | `:746-761` |

The island's own path is normalised `\`→`/`, lower-cased (`:643-651`), and its sibling info file is
`folder + name + '.a7minfo'` (`:661-684`). Field reads inside the two FileDB documents:

```
gd.path('GameSessionManager')                       :763-769
rd.path('Terrain').find('CoarseHeightMap').find('width').u32()        :771-790
heightmap = np.frombuffer(map.data, '<i2').reshape(w, w).astype(float32) / 64   :792-812
size   = (w - 1) // 2                               :814-820
texels = MaterialMapWidth.u32() // size             :822-832
land   = read_bits(gm.path('WorldManager/Water'))   :834-848
material_set = Terrain.find('MaterialSetFileName').data.decode('utf-16-le').replace('\\','/')  :850-871
```

**REFERENCE FACT:** `MaterialMapWidth // size` is the texel count per tile (2 for 1800, per the module
docstring `dis/othergames__island1800.dis.txt:12`); the coarse height map is signed 16-bit and divided by
**64**; `MaterialSetFileName` is **UTF-16LE** text stored in a FileDB attribute.

### 1.8 Index cache (see also §5)

`_stamp` = `{'version': INDEX_CACHE_VERSION, 'size': st_size, 'mtime_ns': st_mtime_ns}` (`:1939-1965`).
Path = `<cache_dir>/<archive name>.index.json` (`:1991-2019`). Load compares the stamp and returns `None` on
mismatch, `OSError` or `ValueError` (`:2087-2141`); save writes `{'stamp':…, 'entries':[e.__dict__ …]}` via
`_write_whole` (`:2216-2254`).

---

## 2. FileDB

### 2.1 Versions and how they are told apart (REFERENCE FACT)

`dis/formats__filedb.dis.txt:40-47`: `MAGIC = -3`, `MAGIC_V2 = -2`, `ALIGN = 8`.

`version(b)` (`:732-780`):

```
if len(b) >= 16:
    magic = unpack_from('<i', b, len(b)-4)[0]
    if magic in (MAGIC, MAGIC_V2): return -magic      # 3 or 2
return 1
```

A **v1 document has no magic**, so v1 is "everything that does not end in −2/−3". This is a heuristic: a v1
file whose last four bytes happened to be `FD FF FF FF` / `FE FF FF FF` would be misread. (See §8.)

### 2.2 Tables and name tables

`_tables` (`:1160-1246`):

```
v1:  off = unpack_from('<I', b, len(b)-4)[0]
     tags, pos = _read_names_v1(b, off); attrs = _read_names_v1(b, pos)[0]
     return (off, tags, attrs)                                    :1171-1206
v2/v3: tags_off, attrs_off, align, _ = unpack_from('<IIIi', b, len(b)-16)   :1208-1222
     if align != 8: ValueError('not a FileDB document (alignment N)')       :1223-1236
     return (tags_off, _read_names(b, tags_off), _read_names(b, attrs_off)) :1238-1246
```

* `_read_names` (v2/v3, `:961-1038`): `uint32 count`, then `count × uint16 id`, then `count` × **UTF-8**
  NUL-terminated names. `pos` starts at `off + 4 + 2*count` (`:995-1002`); each name is
  `b[pos:b.index(b'\x00', pos)].decode('utf-8')` (`:1012-1026`).
* `_read_names_v1` (`:1068-1132`): `varint count`, then per name `name\x00` **UTF-8** followed by a
  **`<H` id**; returns `(names, pos)`.

So **all FileDB strings are UTF-8** — names *and* attribute text unless the consumer says otherwise.
(`MaterialSetFileName` above is the exception: the *consumer* decodes it as UTF-16LE.)

### 2.3 Node stream (REFERENCE FACT)

`read(b)` (`:1274-1465`):

```
end, tag_names, attr_names = _tables(b)
root = Tag(''); stack = [root]; i = 0
while i < end:
    v1:  nid = unpack_from('<H', b, i)[0]; i += 2                     :1326-1339
    else: size, nid = unpack_from('<iI', b, i); i += 8                :1341-1353
    if nid == 0:  stack.pop() or return root if len(stack)==1         :1355-1378
    elif nid < 32768:  t = Tag(tag_names.get(nid, '#<nid>')); parent.children.append(t); stack.append(t)  :1380-1412
    else:  size = _varint(b, i) if v1 else size                       :1414-1423
           parent.children.append(Attrib(attr_names.get(nid, '#<nid>'), b[i:i+size]))                     :1425-1446
           i += size if v1 else _pad(size)                            :1448-1458
```

* **`nid == 0` closes the current node**; `nid < 0x8000` is a *tag* id; `nid >= 0x8000` is an *attribute* id.
* Unknown ids become the literal name `'#<nid>'` (`:1390-1394`, `:1434-1438`) — a diagnostic convention, not
  the engine's.
* **Attribute content is raw bytes and untyped.** The only typed accessor in the module is
  `Attrib.u32` = `struct.unpack_from('<I', self.data)` (`:267-287`). Every int/float/string interpretation
  lives in the *consumer* (`cfg2070`, `island1800`, `islands/*`).
* **Alignment**: in v2/v3 each attribute is padded to 8 bytes (`_pad(n) = ((n+8-1)//8)*8`, `:684-704`); in
  v1 there is no padding (`i += size`).
* **There is no array type.** The array idiom is *repeated child tags of the same name*; `Tag.findall`
  returns them (`:470-516`) and `Tag.find` the first (`:377-403`). `Tag.path('a/b/c')` walks by name
  (`:539-590`).
* `read` wraps `struct.error`/`ValueError`/`IndexError` into
  `ValueError('not a FileDB document: …')` (`:1467-1494`) and `IndexError` in the node loop into
  `ValueError('truncated FileDB node stream at N: …')` (`:1498-1526`).

### 2.4 Writing (REFERENCE FACT — needed to understand the trailer)

`write(root, tag_ids=None, attr_ids=None, version=3)` (`:2014-2253`):

```
version must be 1, 2 or 3                                   :2035-2048
emit every child, then head(0, 0)                           :2135-2159
tags_off = len(out)
v1: name tables (v1 form) + pack('<I', tags_off)             :2166-2195
v2/v3: _name_table(tags) ; attrs_off = len(out) ; _name_table(attrs)  :2197-2216
v3 only: out += pack('<II', 0, nodes+1)                      :2218-2235
out += pack('<IIIi', tags_off, attrs_off, ALIGN, -version)   :2237-2248
```

So a v3 file ends `… [<II 0,nodes+1>] <IIIi tags_off, attrs_off, 8, -3>`; v2 ends with the `<IIIi` trailer
alone; v1 ends with a single `<I tags_off>` after the two v1 name tables. `write` accepts caller-supplied
name ids so an original document can be reproduced byte for byte (`:2021` docstring, `:2050-2092`).

### 2.5 `scan` / `patch` / `dump`

`scan` (`:3121-3286`) returns `Span`s of a document that match a path/value; `patch` (`:3315-3481`) replaces
spans in the raw bytes; `dump` (`:3531-3704`) is a human-readable outline (tags indented, attributes with size
and leading hex bytes, printable text quoted). None of the three is needed for a viewer.

---

## 3. DDS / texture decode

### 3.1 The reference has no DDS decoder (REFERENCE FACT)

`dds_to_png(src, out_dir)` (`dis/models__textures.dis.txt:272-352`) does exactly:

```
texconv = require_tool('texconv')                      :283-286
run_tool(texconv, ['-ft','png','-o',str(out_dir),'-y','-nologo',str(src)])  :296-311
png = out_dir / (src.stem + '.png'); error if not produced                 :313-349
```

`convert_dds`'s docstring states the consequence explicitly (`:2050`): *"The PNG in between holds the stored
values (`dds_to_png` does no gamma step), so an sRGB output keeps them."* **No gamma transform, no resize, no
channel swizzle happens in Python.** Every format question is answered by `texconv`.

### 3.2 What the reference does read from a DDS header (REFERENCE FACT)

`dds_info(data)` (`:1653-1711`) — 4 fields, fixed offsets:

```
height, width = unpack_from('<II', data, 12)          :1664-1672   # DDS_HEADER.dwHeight, dwWidth
mips = max(1, unpack_from('<I', data, 28)[0])         :1674-1686   # dwMipMapCount
dxgi = unpack_from('<I', data, 128)[0] if data[84:88] == b'DX10' else None  :1688-1706
```

`format_problem(original, written)` (`:1921-1964`) compares exactly `(width, height, mips, DXGI format)` and
returns `None` or `"name a -> b, …"`.

### 3.3 Formats

| direction | what | evidence |
|---|---|---|
| decode | **anything `texconv` reads**; the reference never enumerates formats | `:296-311` |
| encode | `BC7_UNORM` / `BC7_UNORM_SRGB` only | `_bc7_settings`, `:439-479` |
| encode | `R8G8B8A8_UNORM` (DXGI 28) for a one-colour texture, no texconv | `:171-177`, `DXGI_R8G8B8A8_UNORM = 28` `:171-172` |
| guard | `bc7_like` refuses an original whose DXGI is not **98** or **99** | `:1739-1779`, `DXGI_BC7=98`, `DXGI_BC7_SRGB=99` `:183-187` |

`_bc7_settings(srgb, srgb_in, mips)` (`:439-479`) returns `('BC7_UNORM_SRGB' if srgb else 'BC7_UNORM',
_mip_args(mips) + (('-srgbi',) if srgb and srgb_in else ()))`. `-srgbi` means *"the PNG already holds stored
sRGB values, keep them"*; without it texconv treats the PNG as linear and gamma-encodes the output
(docstring `:654`: *"120 reads back as 183"*).

### 3.4 Mip handling (REFERENCE FACT)

`MIP_ARGS = ('-m','0','-sepalpha')` (`:115-116`). `_mip_args(mips)` (`:380-407`):

```
if mips: return ('-m', str(mips)) + MIP_ARGS[2:]     # ('-m', N, '-sepalpha')
else:    return MIP_ARGS                             # ('-m','0','-sepalpha') = full chain
```

`-m 0` is texconv's *full chain*; `-sepalpha` computes alpha-weighted colour mips. `png_to_bc7`'s default
`mips=0` (`:139`) means "full chain" everywhere unless a caller asks otherwise.

`write_solid_dds` (the no-texconv path) writes its own full chain: `mips = size.bit_length()` (`:1470-1473`)
and per level `bytes(rgba) * max(1, size >> m)**2` (`:1584-1620`) — i.e. a `size`→1 chain.

### 3.5 `convert_dds` and the two-level cache (REFERENCE FACT)

`convert_dds(src, dst, srgb=False)` (`:2043-2224`):

```
key = buildcache.digest('dds2bc7', tool_id('texconv'), srgb, src.read_bytes())   :2071-2082
alias = buildcache.get('dds2bc7', key)                                           :2084-2090
if alias and Path(alias).is_file(): copyfile(alias, dst); return dst             :2092-2126
png = dds_to_png(src, tmp)                                                       :2142-2148
png_to_bc7(png, dst, srgb=srgb, srgb_in=srgb)                                    :2150-2155
kept = _cache_file(png, fmt, texconv, mip_args)                                  :2161-2175
if kept.is_file(): buildcache.put('dds2bc7', key, str(kept).encode('utf-8'))      :2177-2196
```

`png_to_bc7` itself caches on `_cache_file(src, fmt, texconv, mip_args)` (`:679-716`, `:862-905`), whose key is
`sha256(src bytes)` extended with `"|{fmt}|{mip_args joined}|{texconv size}|{texconv mtime_ns}"`
(`:536-568`) and stored at `<cache_base>/bc7/<key[:2]>/<key>.dds` (`:575-595`).

**GPU timeout fallback** (`:755-811`): texconv runs with `timeout=GPU_TIMEOUT` (**30.0 s**, `:100-101`); on
`timed_out` the module prints a line, sets the process-wide `_gpu['usable'] = False`, and re-runs the same
arguments with `-nogpu` — for that and every later conversion in the process.

### 3.6 Synthesised maps (REFERENCE FACT — but see §8)

| function | output | evidence |
|---|---|---|
| `synthesize_metal_png(normal_png, dst)` | `RGBA (0,0,0,255)` — RGB 0 = dielectric, A 255 = no AO; size follows the normal map, else `(4,4)` | `:969-1047`, consts `(0,0,0,255)`, `(4,4)` |
| `dye_mask_png(mask_png, dst)` | grey `min(2*g, 255)` replicated to R,G,B, A 255; `None` if no texel takes the colour | `:1097-1206`, `:1151-1184` |
| `painted_share(png, uv_min, uv_max, chroma=0.15)` | share of texels in a UV rect whose `max(rgb)-min(rgb) > chroma` | `:1260-1403`, default `0.15` `:162-169` |

### 3.7 Naming: 117 references `.psd`, disk holds `_0.dds` (REFERENCE FACT)

`models/texturerefs.convert_texture` (`dis/models__texturerefs.dis.txt:155-320`):

```
src = tree.resolve_texture(key2070)                     :183-188
stem = key.rsplit('.', 1)[0]                            :212-219
rel117_ref = ctx.map_path(stem + '.psd')                :221-227
dst        = ctx.out_path(ctx.map_path(stem + '_0.dds')) :229-238
if not dst.exists(): textures.convert_dds(src, dst, srgb=False)   :240-256
```

and `sources/overlay.SourceTree.texture_key` (`dis/sources__overlay.dis.txt:2663-2747`) resolves a reference
by trying, in order: the literal normalised key, then `stem + '_0' + ext`, then `stem + ext`, for each of
`TEXTURE_EXTENSIONS = ('.dds', '.png', '.jpg')` (`:94-95`, `:2704-2737`).

`srgb=False` for world maps; UI textures use `srgb=True, srgb_in=True` (see `convert_dye_mask`/`bc7_like`
callers and the docstring `:654`).

---

## 4. XML / CFG / PRP / RDM / other text formats

### 4.1 ToolOne `assets.xml` / `templates.xml` / `properties.xml` — the real reader

`source/toolone.py` is stdlib `ElementTree` throughout (module docstring `dis/sources__toolone.dis.txt:12`;
`ET.parse` at `:1407-1414`, `:1913-1921`).

`element_to_data(el)` (`:250-342`) — the shape of the data model:

```
no children  → (el.text or '').strip()                    :266-281
children     → dict; a repeated child tag becomes a RepeatedList   :283-339
```

`_asset_from_element(el, group, source)` (`:887-1005`) — the exact fields read:

| field | XPath | evidence |
|---|---|---|
| `template` | `el.findtext('Template').strip()` | `:898-910` |
| `values` | `element_to_data(el.find('Values'))`, `{}` if missing/not a dict | `:912-937` |
| `guid` | `_parse_int(values['Standard']['GUID'])` | `:939-962` |
| `name` | `values['Standard']['Name']`, `''` if not a str | `:964-980` |
| `base_guid` | `_parse_int(el.findtext('BaseAssetGUID') or '')` | `:982-994` |

`load_database(tree)` (`:1820-1930`) — the whole pipeline:

```
ASSET_FILE_PATTERNS = ('data/config/game/assets.xml', 'data/config/dlc_*/assets.xml',
                       'addondata/config/balancing/*_assets.xml')          :12 (module consts)
TEMPLATE_FILE = 'data/config/game/templates.xml'; PROPERTY_FILE = '…/properties.xml'
for pattern: for rel in tree.glob(pattern): db.assets += load_assets_file(tree.resolve(rel), source=rel)
templates from iter_templates(ET.parse(tpath).getroot())
properties from iter_properties(...)
db.reindex(); problems = resolve_inheritance(db); apply_template_defaults(db)
```

**Inheritance rules (REFERENCE FACT):**

`resolve_inheritance` (`:1033-1285`):

```
skip when no base_guid, or guid already resolved                :1130-1147
cycle  → problems += 'inheritance cycle: a -> b -> c'           :1148-1178
base   → problems += 'asset G (name): base B not found'         :1180-1211
resolve(base, chain + (guid,))                                  :1213-1227
own_values = values (first time)                                :1229-1237
values = deep_merge(base.values, own_values)                    :1239-1246
template = own template or base.template                        :1248-1258
name     = own name or base.name                                :1259-1268
```

`deep_merge(base, override)` (`dis/sources__assetdb.dis.txt:591-668`) is the important detail:
**an override of `''` (an empty element = "component present, nothing changed") does not wipe a populated
base value** (`:653-665`: `if override == '' and base not in (None, ''): return base`), and dicts recurse
(`:602-651`).

`apply_template_defaults(db)` (`:1313-1366`): `asset.values = deep_merge(deepcopy(template.properties),
asset.values)` — template values are the defaults, the asset wins. Docstring: *"a missing `MaxHitpoints` is
the template's 300"* (`:1320`).

`AssetDatabase` (`dis/sources__assetdb.dis.txt:1302-1520`): `assets: list[Asset]`, `templates: dict[str,
Template]`, `properties: dict[str, PropertyDef]`, `sources: list[str]`, `problems: list[str]`, and
`_by_guid` built by `reindex()` (`:1484-1520`, `guid is None` skipped).

### 4.2 2070 `.cfg` — `models/cfg2070.parse_cfg` (the only typed CFG reader)

Module docstring (`dis/models__cfg2070.dis.txt:12`): *"A 2070 cfg is an XML tree of `<m_Config>` nodes, each
typed by its `<m_ConfigType>` child (MODEL, MATERIAL, EFFECT, FILE, CLOTH, LIGHT, TERRAINDECAL, SEQUENCE,
INSTANCING_MODEL, INSTANCING_BBCLUSTER and the `*_TRANSFORM` family), fields prefixed `m_` and vectors
flattened as `m_Position.x`."*

`parse_cfg(text, path)` (`:5426-5792`):

```
root = ET.fromstring(text); must be 'm_Config'                     :5437-5461
Cfg(path, center=_vec3(root,'m_Center'), extent=_vec3(root,'m_Extent'),
    radius=_float(root,'m_Radius'), root=root)                     :5469-5492
cfg.models            = [_model_of(m)             for m in _configs(root.find('m_Models'), 'MODEL')]
cfg.models           += [_instancing_model_of(m)  for m in _configs(root.find('m_InstancingModels'),
                                        'INSTANCING_MODEL') if _text(m,'m_InstancingModel')]   :5521-5560
cfg.billboard_clusters= [c for c in clusters if c.billboards]      :5562-5607
cfg.cloths            = [_cloth_of(m) for holder in (root.find('m_Clothes'), models) for m in _configs(holder,'CLOTH')]  :5609-5644
cfg.effects           = [_effect_of(e,i) for i,e in enumerate(_all_configs(root.find('m_Effects'))) if config_type(e)=='EFFECT']  :5646-5685
cfg.files             = [_subfile_of(f)   for f in _configs(root.find('m_Files'), 'FILE')]        :5687-5711
cfg.lights            = [_light_of(li)    for li in _configs(root.find('m_Lights'), 'LIGHT')]     :5713-5737
cfg.decals            = [_decal_of(d)     for d in _configs(root.find('m_TerrainDecals'), 'TERRAINDECAL')]  :5739-5763
cfg.sequences         = [_sequence_of(s)  for s in _configs(root.find('m_Sequences'), 'SEQUENCE')] :5765-5789
```

`config_type(el) = _text(el, 'm_ConfigType')` (`:1154-1169`); `_configs(el, kind)` = the `m_Config` children
of `el` whose type equals `kind`, and `[]` when `el` is `None` (`:1199-1241`).

**Texture slots (REFERENCE FACT)** — `TEXTURE_FIELDS` (`:79-98`):

| slot | 2070 tag |
|---|---|
| `diffuse` | `m_DiffuseTexture` |
| `normal` | `m_NormalTexture` |
| `environment` | `m_EnvironmentTexture` |
| `height` | `m_HeightTexture` |
| `mask` | `m_MaskTexture` |
| `ripples` | `m_RipplesTexture` |

`Material.from_element` (`:2508-2638`) reads `m_Name`, `m_ShaderIndex` (`_int`), `m_VertexFormat`
(`_text`), the six textures via `_text` (empty ones dropped, `:2561-2585`), `FLAG_FIELDS` as
`_text(...) == '1'` keyed by `tag[2:-7].lower()` (`:2587-2610`), and `COLOR_FIELDS` as `_vec4(el, tag,
'rgba')` keyed by `tag[2:-5].lower()` (`:2612-2634`).

`COLOR_FIELDS = ('m_AmbientColor','m_DiffuseColor','m_SpecularColor','m_EmissiveColor')` (`:100-101`),
`FLAG_FIELDS = ('m_DiffuseEnabled','m_NormalEnabled','m_EnvironmentEnabled','m_ParallaxEnabled',
'm_RipplesEnabled')` (`:103-104`), `FILE_KINDS = {MODEL:'mesh', INSTANCING_MODEL:'mesh:instancing',
CLOTH:'mesh:cloth', ANIMATION:'animation', EFFECT:'effect', FILE:'cfg'}` (`:106-125`).

**Defaults** are the third argument of the three accessors, and they are the *only* defaulting rule:

```
_text(el, tag, default='')  : findtext → .strip() if truthy, else default   :605-631
_float(el, tag, default=0.0): float(_text(...)) except ValueError → default :663-707
_int(el, tag, default=0)    : int(_text(...))   except ValueError → default :739-783
```

### 4.3 117 `.cfg` — `models/cfg117` is a writer, not a reader

`dis/models__cfg117.dis.txt:12`: *"Anno 117 model configs (`.cfg`) **written** from the converted parts … The
`*Spec` dataclasses are what the pipeline fills; `render_cfg` writes them."* The module has no `parse_*`
code object at all (`:5-768` CODE index), imports only `Transform` from `cfg2070` (`:37-42`), and its output
functions are `_motion_block`, `_transform_block`, `_material_block`, `_model_block`, `_sequence_block`,
`_cloth_block`, `_file_block`, `_decal_block`, `_light_block`, `_particle_block`, `render_cfg`.

Its 117 texture vocabulary (needed if we ever *read* a 117 cfg) is `_pbr_maps`
(`dis/models__cfg117.dis.txt:5532-5630`):

```
<DIFFUSE_ENABLED>0|1</DIFFUSE_ENABLED>  <cModelDiffTex>…</cModelDiffTex>
<cDiffuseColor.r|g|b>…</>               <NORMAL_ENABLED>…</>  <cModelNormalTex>…</>
```

and the fixed engine values it substitutes are module constants: `MODEL_SHADER_ID=8`, `DECAL_SHADER_ID=1`,
`CUTOUT_SHADER_ID=5`, `PLANT_SHADER_ID=22`, `GLASS_SHADER_ID=6`, `WATER_SHADER_ID=7`,
`BANNER_SHADER_ID=28`, `FRAME_CYCLE_SHADER_ID=9`, `LOD_LEVELS=5`, `GLASS_OPACITY=0.55`,
`LEAF_SHADOW_ALPHA=0.75` (`:44-114`). **These are 117 material values the reference types in; they are
converter constants, not read from a shipped file** — see §8.

### 4.4 `.prp` (1800 prop descriptor)

`othergames/island1800.prop_parts(text)` (`dis/othergames__island1800.dis.txt:1895-2037`) is a **regex
reader over the raw text**, not an XML parse:

```
tags = dict(re.findall(r'<([\w.]+)>([^<]*)</>', text))      :1908-1916
mesh     = tags.get('MeshFileName','').replace('\\','/')     :1918-1927
normal   = path('cPropNormalTex','cModelNormalTex')          :1951-1956
diffuse  = path('cPropDiffuseTex','cModelDiffTex')           :1961-1966
color    = [float(tags.get('cDiffuseColor.'+c, 1.0)) for c in 'rgb']   :1978-2002
part = {shader: 8, flow: 0, flipbook: None, position: [], rotation: [], scale: []}  :2004-2029
```

`path(a, b)` is defined at `:1941-1949` over the same dict. Empty mesh → `{'parts': [], 'files': []}`
(`:1929-1939`).

### 4.5 RDM / RDP / ISD (direction + what they hold)

* `formats/rdmread.read_rdm` — reader, *"both byte orders … a record shorter than the engine's struct reads
  with zeros at the end, a longer one is cut, exactly as the game copies it"* (`dis/formats__rdmread.dis.txt:11`).
  Magic `b'RDM'`, `b'PNGBTCWI'`, `0xFFFFFFFF` in the same const list.
* `formats/rdmwrite.write_rdm` — writer; *"Every block is preceded by `(count, item_size)`; pointers are
  absolute offsets … an absent block is the pointer 0"* (`:11`).
* `formats/rdmio` — reads the 20-byte header `b'RDM\x01\x14\x00\x00\x00'` and mesh block pointers at fixed
  offsets, for in-place patching (`:11`).
* `formats/rdmglb.rdm_to_glb` — reader (`read_rdm`) → glTF; positions as stored (left-handed), unit normals,
  first UV set, indices in file order, **no skin, no materials** (`:11`).
* `formats/rdp117.parse_rdp` / `write_rdp` — tagged text `<Tag>value</>` with `CDATA[<u32 length><bytes>]`
  blobs; the engine *replays* the stored simulation (`:11`).
* `formats/isd2070.parse` / `serialize` — 2070 `.isd`/`.www`; tag regex
  `b'<(/?)([A-Za-z0-9_ .]*)>'`, `CDATA[` + `uint32 length`, keeps whitespace so `serialize` round-trips
  (`:11`).

---

## 5. Caching / build cache

There are **five** distinct caches in the reference. They are independent; a viewer needs at most the first.

| # | cache | key | invalidation | evidence |
|---|---|---|---|---|
| 1 | **RDA index** | `<cache_dir>/<archive name>.index.json` | stamp `{INDEX_CACHE_VERSION=2, st_size, st_mtime_ns}` compared on load | `dis/formats__rda.dis.txt:1939-1965`, `:1991-2019`, `:2087-2100` |
| 2 | **archive extraction** | `<cache_dir>/files/<archive.cache_id>/<normalised path>` | extracted file's `st_size == entry.size` **and** `st_mtime_ns >= archive mtime` | `dis/sources__overlay.dis.txt:1870-1916` |
| 3 | **BC7 of a PNG** | `sha256(png bytes)` + `"\|{fmt}\|{mip_args}\|{texconv size}\|{texconv mtime_ns}"` → `<cache_base>/bc7/<k[:2]>/<k>.dds` | content hash + tool identity, never time | `dis/models__textures.dis.txt:536-595` |
| 4 | **DDS→BC7 alias** | `buildcache.digest('dds2bc7', tool_id('texconv'), srgb, dds bytes)` → text path of (3) | content hash + tool content hash | `dis/models__textures.dis.txt:2071-2096`, `:2177-2196` |
| 5 | **build steps / blobs / trees** | see below | `code_version` + inputs + tool identity | `dis/infra__buildcache.dis.txt` |

### 5.1 `buildcache` mechanics (REFERENCE FACT)

```
ENV_DISABLE = 'ANNO2070_NO_CACHE'   STEPS_DIR='steps'  BLOBS_DIR='blobs'      :104-119
GROUPS = {'bc7': ('bc7',), 'steps': ('steps','blobs'), 'sources': ('files','index','index117')}  :121-133
root() = cache_base() / 'steps'                                            :498-513
digest(*parts): sha256, each part length-prefixed '<Q'; None → b'\x00none' :541-611
file_digest(path): lru_cache(64) on (path, size, mtime_ns) → file_sha      :643-714
file_sha(path): sha256 over 1 MiB chunks                                   :2577-2634
code_version(*modules): sha256 of every module in the transitive import closure
                        (CRLF→LF normalised), first 20 hex chars            :1082-1234
fingerprint(paths): sha256 over (name, size, mtime_ns) of sorted inputs     :1262-1311
libs_version(): 'PIL=<v>,numpy=<v>,scipy=<v>' (or '=none')                 :1337-1409
_entry(ns, key) = root()/ns/key[:2]/key                                    :1632-1653
write_atomic: mkstemp '.part' in the target dir → write → os.replace       :1683-1797
get(ns,key): enabled() ? read_bytes : None; OSError → miss                 :1919-1983
put(ns,key,data): enabled() ? write_atomic : None; OSError swallowed       :2015-2067
put_tree/get_tree: manifest {rel: (sha, blob path)} as JSON, blobs by sha  :2262-2346, :2399-…
pack/unpack: '<I' count + per file '<II' (name len, data len) + name + data  :1437-1498, :1526-1602
enabled() = os.environ.get('ANNO2070_NO_CACHE','') not in ('', '0')        :410-429
```

`code_version` is the interesting one for a viewer: *an edit to any transitively imported module of this
package invalidates every cached step of that step* (`:1089` docstring; the import closure is built by
`_imports` with `ast.walk` over `Import`/`ImportFrom`, `:744-1017`).

### 5.2 Cache locations

`cache_base()` = `%ANNO2070_CACHE%` if set, else `%LOCALAPPDATA%\anno2070-to-117\cache`
(`dis/sources__overlay.dis.txt:613-663`; env var name `ANNO2070_CACHE` at `:97-98`).
`default_cache_dir(root)` = `cache_base()/<root.name>-<sha1(resolved lower-cased path)[:10]>`
(`:691-734`).

### 5.3 What a viewer should take from this

Only two ideas are format facts rather than build plumbing: **(a)** an archive index keyed by
`(version, size, mtime_ns)` of the `.rda` — cheap and correct; **(b)** a converted-texture cache keyed by
*content hash + tool identity*, never by timestamp. Our viewer has an equivalent index already
(`RdaFileSystemIndexFile`, magic `"RDAFSIDX"`, `Version = 1`).

---

## 6. Reader-vs-writer direction ledger

| function | direction | the call that proves it |
|---|---|---|
| `rda.detect_version` | reader | `head.startswith`, `decrypt` |
| `rda._parse_index` | reader | `struct.unpack('<'+uint)` on a stream, `f.read` |
| `rda._parse_block` | reader | `block_header.unpack(f.read(...))`, `_decode` |
| `rda._parse_v1` | reader | `decrypt(f.read(...))`, `V1_ENTRY.iter_unpack` |
| `rda.read_entry` | reader | `f.read(compressed_size)` → `_decode` |
| `rda._blob` | reader | `f.read(blob_compressed_size)` → `_decode` |
| `rda.write_v22` / `_v22_stored` / `_v20` / `_v11` / `_write` | **writer** | `struct.pack`, `pack_into`, returns `bytes` |
| `filedb.read` | reader | `struct.unpack_from('<iI')`, `_varint` |
| `filedb._tables` / `_read_names` / `_read_names_v1` | reader | `unpack_from`, `b.index(b'\x00')`, `.decode('utf-8')` |
| `filedb.write` | **writer** | `struct.pack('<IIIi', …)`, `_put_varint` |
| `filedb.dump` | reader (presentation) | walks the parsed tree only |
| `textures.dds_to_png` | reader **via subprocess** | `run_tool(texconv, ['-ft','png', …])` |
| `textures.dds_info` | reader (16 header bytes) | `struct.unpack_from('<II', data, 12)` |
| `textures.png_to_bc7` | **writer** | texconv `-f BC7… -ft dds` |
| `textures.write_solid_dds` | **writer** | `struct.pack('<4sII', b'DDS ', …)` + `write_bytes` |
| `textures.convert_dds` | reader→writer | `dds_to_png` then `png_to_bc7` |
| `textures.synthesize_metal_png` / `dye_mask_png` | writer (PIL) | `Image.new/save`, `Image.fromarray` |
| `cfg2070.parse_cfg` | **reader** | `ET.fromstring(text)` |
| `cfg2070._text/_float/_int/_vec3/_vec4` | reader | `el.findtext` |
| `cfg117.render_cfg` + all `_*_block` | **writer** | string building, returns text |
| `fc117.read_groups` | reader | `isd2070.parse(data)`, `findall` |
| `fc117.convert_fc` / `render_*_fc` | **writer** | builds the `.fc` text |
| `ifo117.parse_ifo2070` | reader | `ET.fromstring` |
| `ifo117.convert_ifo` / `render_ifo117` | **writer** | builds the `.ifo` |
| `toolone.load_database` / `load_assets_file` / `iter_templates` / `iter_properties` | reader | `ET.parse(path).getroot()` |
| `toolone.resolve_inheritance` / `apply_template_defaults` / `assetdb.deep_merge` | transform | pure dict/`Asset` mutation |
| `assetdb.AssetDatabase.reindex` | transform | builds `_by_guid` |
| `overlay.SourceTree._build_index` | reader | iterates `archive.rda` entries / `rglob` |
| `overlay.SourceTree.read_bytes` | reader | `archive.rda.read(stored)` / `Path.read_bytes` |
| `overlay.SourceTree._materialize` | **writer** | `archive.rda.extract(stored, dest)` |
| `overlay.SourceTree.texture_key` | reader (index lookup) | `key in self._index` |
| `anno117.Anno117Assets` / `Anno117Files` | reader | `RdaArchive(...)` + `read` |
| `rdmread.read_rdm` | reader | `struct.unpack_from`, both endiannesses |
| `rdmwrite.write_rdm` | **writer** | `struct.pack`, `_Writer` |
| `rdmio.mesh_blocks` | reader | fixed-offset `u32` |
| `rdmglb.rdm_to_glb` | reader→writer | `read_rdm` then a glTF binary writer |
| `rdp117.parse_rdp` | reader | regex + `CDATA[` blob split |
| `rdp117.write_rdp` | **writer** | builds the tagged text |
| `isd2070.parse` | reader | tag regex over bytes |
| `isd2070.serialize` | **writer** | re-emits text |
| `buildcache.get/put/put_tree/get_tree` | reader/writer of its own store | `read_bytes` / `write_atomic` |
| `othergames.island1800.asset_details` | reader **by byte scan** | `assets_xml.find(b'<GUID>%d</GUID>')`, `re.search` |
| `othergames.island1800.prop_parts` | reader **by regex** | `re.findall(r'<([\w.]+)>([^<]*)</>')` |
| `models.meshes`, `models.materials`, `models.billboards`, `models.cloth`, `models.particles117`, `models.videos2070`, `models.particlebake` | **writers** (converted output) | they call `rdmwrite`/`cfg117`/`texturerefs` |

**Two corrections that this audit had to make against the module names** (AGENTS.md "Reader vs writer"):

1. `models/cfg117.py` is **not** a cfg reader despite the name and the `.cfg` in its docstring; it has no
   `parse_*` code object and only writes (`render_cfg`). The reader is `models/cfg2070.py`.
2. `models/textures.py` is **not** a DDS decoder despite "DDS to PNG" in its docstring; `dds_to_png` shells
   out to `texconv` and the module never reads a block-compressed texel itself.

---

## 7. Values and algorithms worth copying (REFERENCE FACT)

Only items below are (a) traceable to a shipped file or to a decode rule the game itself must obey, and
(b) independent of the 2070→117 conversion.

1. **RDA V2.2 geometry.** magic 18 B, `padding = 766` → first block pointer at **784**; `uint = Q`;
   block header **32 B** = `{flags:u32, num_files:u32, comp_hdr:u64, uncomp_hdr:u64, next:u64}`;
   entry **560 B** = `{path:520 UTF-16LE, offset:u64, comp:u64, size:u64, mtime:u64, unused:u64}`;
   `blob_info` **16 B**. Evidence: `dis/formats__rda.dis.txt:148-156`, `:687-844`, `:2676-2890`.
2. **RDA flags.** `1 = zlib-compressed`, `2 = XOR-encrypted`, `4 = one shared blob per block`,
   `8 = deleted block`. Evidence `:84-98`.
3. **RDA key stream.** `x = x*214013 + 2531011 (mod 2^32)`, two key bytes per step =
   `((x >> 16) & 0x7FFF)` little-endian; XOR only the even-length prefix. Evidence `:190-194`, `:1014-1033`,
   `:1098-1103`. Seed for V2.2 is `1908874353`.
4. **RDA ordering rules.** A block pointer of 0 ends the walk; a later entry with the same path replaces an
   earlier one. Evidence `:2374-2390`, `:2407-2411`.
5. **FileDB trailer.** `struct '<IIIi'` at `len-16` = `{tags_off, attrs_off, alignment, −version}`; the
   alignment must be **8**; version 3 adds `<II {0, nodes+1}>` immediately before it; version 1 has **no**
   magic and ends with `<I tags_off>` after two varint-counted name tables. Evidence
   `dis/formats__filedb.dis.txt:40-47`, `:732-780`, `:1160-1246`, `:2218-2248`.
6. **FileDB node record.** v2/v3: `<iI {size, nid}>` (8 B), `nid == 0` closes, `nid < 0x8000` is a tag,
   `nid >= 0x8000` is an attribute whose payload is `size` bytes **padded to 8**; v1: `<H nid>` (2 B) and
   unpadded payloads sized by a varint. Evidence `:1274-1458`.
7. **FileDB strings are UTF-8** (both name tables, NUL-terminated) — except where a *consumer* declares
   otherwise (`MaterialSetFileName` is UTF-16LE, `dis/othergames__island1800.dis.txt:856-867`).
   Evidence `dis/formats__filedb.dis.txt:1019-1026`, `:1102-1119`.
8. **DDS header offsets** we should parse ourselves: width/height at **12**, mip count at **28**, and
   `DXGI format` at **128** when bytes **84..88 == "DX10"**. Evidence
   `dis/models__textures.dis.txt:1664-1706`.
9. **Texture reference resolution order**: literal path → `<stem>_0<ext>` → `<stem><ext>`, over
   `.dds/.png/.jpg`. Evidence `dis/sources__overlay.dis.txt:94-95`, `:2704-2737`.
10. **ToolOne inheritance semantics**: `BaseAssetGUID` chain, `values = deep_merge(base.values,
    own_values)`, `''` in an override does **not** clear a populated base value, and template properties are
    the bottom layer. Evidence `dis/sources__toolone.dis.txt:1033-1285`, `:1313-1366`,
    `dis/sources__assetdb.dis.txt:591-668`.
11. **ToolOne list shape**: a repeated child tag is an array; a leaf is its stripped text. Evidence
    `dis/sources__toolone.dis.txt:250-342`.
12. **2070 `.cfg` structure**: root `m_Config`, typed `m_Config` children under
    `m_Models/m_InstancingModels/m_InstancingBBClusters/m_Clothes/m_Effects/m_Files/m_Lights/m_TerrainDecals/m_Sequences`,
    type in `m_ConfigType`, six texture slots, four colour fields, five enable flags. Evidence
    `dis/models__cfg2070.dis.txt:79-125`, `:5426-5792`, `:2508-2638`.
13. **1800 `.a7m` field names and encodings**: `gamedata.data` → `GameSessionManager`, `rd3d.data` →
    `Terrain/CoarseHeightMap{width:u32, map:int16/64}`, `Terrain/MaterialMapWidth:u32`,
    `Terrain/MaterialSetFileName:utf-16-le`, `WorldManager/Water` bit grid. Evidence
    `dis/othergames__island1800.dis.txt:726-871`.
14. **`.a7m` is RDA V2.2 with one block per file, flag 1.** Evidence `dis/formats__rda.dis.txt:3357`,
    `dis/othergames__island1800.dis.txt:399-470`.
15. **A texture cache must key on content, not time** (`sha256` of the input + tool content hash).
    Evidence `dis/models__textures.dis.txt:536-595`, `:2071-2082`.

---

## 8. Places where the reference is an approximation — do not copy

These are *converter* decisions, not engine behaviour. Copying them as engine values would repeat the
failures AGENTS.md records (fog at 140/360, ambient 0.4507, the `saturate((slope−0.15)·5)` cliff mask).

| # | approximation | why it is not an engine fact | evidence |
|---|---|---|---|
| 1 | **DDS decoding is delegated to `texconv`** | the reference contains no block decoder, so "which formats are supported" is *whatever the installed texconv build reads* — not a statement about the game | `dis/models__textures.dis.txt:272-352` |
| 2 | **`synthesize_metal_png` writes RGB 0 / A 255** | a neutral *placeholder* for a map 2070 does not have; the comment says "dielectric, no ambient occlusion" | `:969-1047` |
| 3 | **`dye_mask_png` = `min(2·g, 255)`** | a 2070→117 channel reinterpretation ("2070's green 0…0.5 is the player colour's share"), not a 117 rule | `:1097-1206`, `:1152-1162` |
| 4 | **`painted_share` chroma threshold 0.15** | a heuristic to decide "is this banner painted"; the number is a converter constant | `:162-169`, `:1388-1403` |
| 5 | **`write_solid_dds` flags 135183 / 4198408, mip chain = `size.bit_length()`** | hand-built DDS header for a one-colour placeholder | `:1475-1546`, `:1584-1620` |
| 6 | **117 shader ids and material constants in `cfg117`** (`MODEL_SHADER_ID=8`, `PLANT_SHADER_ID=22`, `GLASS_OPACITY=0.55`, `LEAF_SHADOW_ALPHA=0.75`, `PLANT_WIND` tuple, `WATER_COLOR`, `WATER_SURFACE_RGBA`) | typed into the converter as the 117 vocabulary; they are *target-game* values, and the module says so ("vanilla materials of the kind with the varying fields substituted") | `dis/models__cfg117.dis.txt:44-114`, `:12` |
| 7 | **`asset_details` scans a 290 MB `assets.xml` with byte `find` + `re.search`** and takes `<Asset>`…`</Asset>` around `<GUID>N</GUID>`, using `rfind('<Asset>')` for the head | not an XML parse: nested/duplicate `<Asset>` blocks, attributes written before the GUID, or a GUID appearing inside another asset's `Values` can all be mis-attributed. The reference does it for speed and says so | `dis/othergames__island1800.dis.txt:1637-1782` |
| 8 | **`prop_parts` parses `.prp` with a flat regex `dict(re.findall(...))`** | a repeated tag silently keeps the *last* value; nested containers collapse | `:1908-1916` |
| 9 | **`filedb.version` guesses v1 from "the last 4 bytes are not −2/−3"** | v1 has no magic; a v1 file ending in `FD FF FF FF`/`FE FF FF FF` would be read as v3 | `dis/formats__filedb.dis.txt:732-780` |
| 10 | **`_parse_index`'s `seen` set** | a loop guard, not a format rule: a genuinely repeated block pointer is silently skipped | `:2370-2397` |
| 11 | **`fc117._approximate`, `cloth` tangent frames, `meshes.drop_back_faces`, `rdmfix.drop_back_faces` (0.36), `rdmfix.open_share` (0.001), `subdivide_flat` (0.01)** | geometry repair heuristics with typed thresholds | `dis/models__fc117.dis.txt:1745`, `dis/models__cloth.dis.txt:11`, `dis/models__rdmfix.dis.txt:11` |
| 12 | **`meshes` lay-on-terrain offsets 0.05 / 0.03, `pipeline._actor` 0.02** | placement fudge factors | `dis/models__meshes.dis.txt:11`, `dis/models__pipeline.dis.txt:11` |
| 13 | **`textures.GPU_TIMEOUT = 30.0` and the `-nogpu` fallback** | build-machine policy | `:100-101`, `:779-811` |

---

## 9. Format / reader table

| format | reference reader | key fields | evidence | our viewer status |
|---|---|---|---|---|
| **RDA V2.2** (`*.rda`, `.a7m`) | `formats/rda.RdaArchive` (`detect_version`, `_parse_index`, `_parse_block`, `read_entry`, `_blob`) | magic 18 B @0, first block ptr `u64` @784, block `{flags:u32,num:u32,comp:u64,uncomp:u64,next:u64}`, entry 560 B (`path[520] utf-16-le`, `offset,comp,size,mtime,unused`), `blob_info {comp,size}`, flags 1/2/4/8, seed 1908874353 | `dis/formats__rda.dis.txt:148-156`, `:872-931`, `:2289-2450`, `:2676-2890`, `:2994-3118` | **implemented and matching** — `RdaDirectory` (784 / 792 / 32 / 560 / 520, flag 4 named `MemoryResident`), `RdaKeyStream` (`(x>>16)&0x7FFF`, seed 1908874353), `RdaMemberReader`. Stricter than the reference: requires `next == length` and throws on `num < 792` instead of stopping |
| **RDA V2.0** (2070) | same code, `V2_0` | magic 36 B utf-16-le, padding 1008 → first block @1044, `uint=I`, entry 540 B, block hdr 20 B, blob_info 8 B, seed **666666** | `:135-146` | **not implemented** — `RdaDirectory` accepts only `"Resource File V2.2"` (`RdaDirectory.cs:12`, `:44`); `RdaKeyStream` hard-codes the V2.2 seed (`RdaKeyStream.cs:9`) |
| **RDA V1.1** (1701) | `_parse_v1` | header 260 B decrypted with 666666, `count:u32` @256, `V1_ENTRY '<256s5I'` (276 B), path latin-1 `\`→`/`, only bit 1 = zlib, data never encrypted | `:158-181`, `:2496-2626` | **not implemented** |
| **FileDB v3** | `formats/filedb.read` | trailer `'<IIIi'` @len−16, extra `'<II'` before it, `<iI {size,nid}>` nodes, attr pad 8 | `dis/formats__filedb.dis.txt:1160-1246`, `:1274-1458`, `:2218-2248` | **implemented** — `GameFileDatabase` (`MagicV3 = 0xFFFFFFFD`, `DetectVersion` on `8 + magic`), `FileDbLayout`, `FileDbAttribute/Node/TreeNode` |
| **FileDB v2** | same | `'<IIIi'` @len−16, no extra pair, pad 8 | `:1160-1246` | **implemented** (`MagicV2 = 0xFFFFFFFE`, `GameFileDatabase.cs:66`) |
| **FileDB v1** | same, `_read_names_v1` | no magic; `tags_off:u32` @len−4; varint counts; `name\0`+`u16 id`; `<H nid>` nodes; **no padding** | `:1068-1132`, `:1171-1206`, `:1326-1339` | **implemented and exercised** — `version == 1` branch, `GameFileDatabase.cs:232`; every shipped `.a7minfo` is v1 and the whole-population reader audit reads all 301 (`SequenceCore --island-audit`, 300 PASS + the fixture finding) |
| **DDS (BC1–BC5, uncompressed)** | `texconv` (no Python decode) | width/height @12, mips @28, DXGI @128 iff `"DX10"` @84 | `dis/models__textures.dis.txt:272-352`, `:1653-1711` | **implemented in-house** — `DdsTexture` decodes BC1/BC2/BC3/BC4/BC5 + 32/24-bit |
| **DDS BC7** (98/99) | `texconv` only | `DXGI_BC7=98`, `DXGI_BC7_SRGB=99`; `bc7_like` refuses anything else | `:183-187`, `:1739-1779` | **decoded through D3D12** — `GpuTextureDecode.cs` decodes the BC7 blocks into RGBA (the CPU `DdsTexture` path has no BC7 case, `DdsTexture.cs:47-58` maps DXGI 70–84 only); BC7 is the largest shipped class, 87,564 files (`docs/anno1800/ANNO1800-05-TEXTURES-DDS-PNG.md`) |
| **PNG → BC7** | `textures.png_to_bc7` (texconv `-f BC7_UNORM[_SRGB]`, `-m N`, `-sepalpha`, `-srgbi`) | fmt from `srgb`; mips 0 = full chain | `:380-407`, `:439-479`, `:647-939` | **not needed** (viewer does not write) |
| **ToolOne `assets.xml`/`templates.xml`/`properties.xml`** | `sources/toolone.load_database` (`ET.parse`) | `Template`, `Values/Standard/{GUID,Name}`, `BaseAssetGUID`; repeated tags = arrays; `deep_merge` with `''`-keeps-base | `dis/sources__toolone.dis.txt:250-342`, `:887-1005`, `:1033-1285`, `:1820-1930` | **partly** — `IslandAssetIndex` reads GUID→variation and `IslandPlacementAssets` follows `<Filename>`; no template/property inheritance, no `deep_merge` semantics |
| **2070 `.cfg`** | `models/cfg2070.parse_cfg` (`ET.fromstring`) | `m_Config` root, `m_ConfigType`, `m_Models/…/m_Sequences`, six `m_*Texture` slots, `m_*Color`, `m_*Enabled` | `dis/models__cfg2070.dis.txt:5426-5792`, `:2508-2638` | **not parsed as a typed model** — our reader walks `.cfg` text with regexes for `<FileName>`/mesh/texture references (`IslandPlacementAssets.ReadGraphic`); no transforms, materials, sequences, or texture slots |
| **117 `.cfg`** | *none* — `cfg117` is a writer | `cModelDiffTex`, `cModelNormalTex`, `cDiffuseColor.r/g/b`, `DIFFUSE_ENABLED`, `NORMAL_ENABLED` | `dis/models__cfg117.dis.txt:12`, `:5532-5630` | n/a (we read 1800/117 `.cfg` only for references) |
| **`.prp`** | `othergames/island1800.prop_parts` (regex) | `MeshFileName`, `cProp*/cModel*NormalTex`, `cProp*/cModel*DiffTex`, `cDiffuseColor.rgb` | `dis/othergames__island1800.dis.txt:1895-2037` | **reference-following only** (`IslandPlacementAssets`), same two tag families |
| **`.rdm`** | `formats/rdmread.read_rdm` | `RDM` magic, both byte orders, per-record truncate/zero-fill | `dis/formats__rdmread.dis.txt:11` | **read directly** — `RdmMesh.cs` decodes the shipped `.rdm`/`.tmc` mesh (`RdmMesh.Read`, `src/IslandEditor.Viewer/Assets/RdmMesh.cs:180`); the reference's GLB export is not used |
| **`.rdp`** | `formats/rdp117.parse_rdp` | `<Tag>value</>`, `CDATA[<u32 len><bytes>]`, per-tick pos/rot/scale/colour | `dis/formats__rdp117.dis.txt:11` | not read |
| **`.isd`/`.www`** (2070) | `formats/isd2070.parse` | tag regex, `CDATA[<u32 len>`, whitespace preserved | `dis/formats__isd2070.dis.txt:11` | not read |
| **`.fc`** | *none* — `fc117` writes | dummies, splines, actors, states, loops | `dis/models__fc117.dis.txt:11` | not read |
| **`.ifo`** | `models/ifo117.parse_ifo2070` | boxes, blockers, dummies, sequences | `dis/models__ifo117.dis.txt:11` | not read |
| **archive index cache** | `rda._load_cached_index` | JSON `{stamp:{version,size,mtime_ns}, entries:[…]}` | `dis/formats__rda.dis.txt:1939-2263` | **equivalent** — `RdaFileSystemIndexFile` (magic `"RDAFSIDX"`, `Version = 1`) |

---

## 10. Absence claims — what was *not* established

* **No `formats/dds.py`** exists in the shipped package; the `formats/` directory holds only
  `__init__, filedb, isd2070, rda, rdmglb, rdmio, rdmread, rdmwrite, rdp117`. Scan: full directory listing of
  `…\anno2070_to_117\formats\`, 9 `.pyc` files.
* **No in-Python block-compressed texel decode** anywhere in the package: searched every `*.dis.txt` for
  `struct.unpack` adjacent to a BCn block table, and for `BC1|BC7|DXT` constants — the only hits are the
  DXGI *numbers* in `textures.py` and `write_solid_dds`. Not found in the code paths examined.
* **No CFG reader for 117**: `models/cfg117.py` has no `parse*` code object (CODE index `:5-768`); the
  reader for the older game is `cfg2070.parse_cfg`.
* **`dds_info` does not read `DDS_PIXELFORMAT` / FourCC** — only `DX10` presence and the DXGI word at 128.
  A legacy-header DDS therefore reports `dxgi = None` and `format_problem` compares only
  width/height/mips.
* **No resize and no gamma arithmetic in Python.** `models/textures.py` contains no `resize`, `thumbnail`,
  or per-texel gamma loop; the only image arithmetic is the three synthesis helpers (§3.6) and `paint_share`.
  Gamma is entirely a texconv flag (`-srgbi`) plus the BC7 format choice.
* The **exact `texconv` version and its format table** are not in the artifact; `tool_id()` hashes the
  executable (`dis/infra__tools.dis.txt:372-389`), so the reference itself treats the tool as opaque.
* **`.a7m` member order / block count** was not sampled from shipped data in this audit (no game install was
  read); the claim is the *layout* (one block per file, flag 1) from `write_v22` and `_members`, not the
  contents of any particular island file. Sample size for the layout claim: one writer, two readers.
