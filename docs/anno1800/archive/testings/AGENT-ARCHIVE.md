# Anno 1800 container readers/writers — engine reference

Game: 1800        Topic: archive
Status: historical
Last verified: 2026-11-06 (mtime)
Supersedes: -        Superseded by: -

Target: `Anno1800.exe` (430,808,600 bytes) in Ghidra project `ghproj_shaders`, program `Anno1800.exe`,
image base `0x140000000`. All work done with `-noanalysis -readOnly` (project not modified).
Names such as `Rda_ReadHeader`, `CArchive_ReadDirectory`, `FileDb_*` were **already present as
annotations in the project**; every one of them was re-verified against its decompiled body and
against real bytes on disk before being used here.

Ground truth files used (installed game, `C:\Program Files (x86)\Steam\steamapps\common\Anno 1800`):

* `maindata\data0.rda` (228,816,703 bytes) — header, block chain and 5,640 directory entries decoded.
* `maindata\file.db` (589,185,296 bytes) — FileDB "V1" document, footer and name tables decoded.
* `data11.rda → …/moderate_continental_01.a7t` (7,887,709 bytes) and
  `data10.rda → …/colony01_m_01.a7t` (139,126 bytes) — both are **RDA V2.2 archives** (see A.6).
* `data10.rda → …/colony01_m_01.a7tinfo` (830 bytes) — FileDB "V2" document, tree decoded.

Working extractor/parsers written for this task (not part of the product):
`C:\Users\vadim\AppData\Local\Temp\opencode\annore\rdascan.ps1`, `rdaextract.ps1`, `filedb_v2_parse.ps1`.
They reproduce the engine's layouts below byte-for-byte, which is the strongest evidence in this report.

---

## A. The `.rda` archive container (reader)

### A.1 Entry points

| role | address | evidence |
|---|---|---|
| mount an rda by path (public entry) | `CArchive_Mount` @ `14007f5f0` | decompiled: opens path via `FUN_140092650`, builds temp `CArchive` (`FUN_14007c8d0`), calls `CArchive_ReadDirectory`, then recurses `CArchive_Mount` for nested rda |
| extended mount | `CArchive_MountEx` @ `14007f870` | named in project, same call pattern |
| boot-time mount of `maindata/benchmark.rda` + `file.db` | `boot_load_filedb_and_config` @ `1400e0db0` | string `maindata/file.db` @ `1450551f8`, ref @ `1400e0e0d`; `maindata/checksum.db` @ `1450551c8`; `maindata/benchmark.rda` @ `1450552e0` |
| open path + rda probe | `FUN_14007fd40` | decompiled: builds a stream (`FUN_140076290`), opens via `FUN_14007ee90`, references `"Resource File V2.2"` @ `145050360` at `140080124`; also copies the path out on failure |
| header parse | `Rda_ReadHeader` @ `140076d80` | reads `0x318` (792) bytes at object `+0x98`, compares the first string with `"Resource File V2.2"` (`FUN_14004e8b0`), then sets cursor `+0x400 = *(u64*)(header+0x310)` |
| block-chain walk | `Rda_NextBlock` @ `140076ea0` | reads 32-byte descriptor at cursor, `next = descriptor+0x18`, terminates when cursor == stream size |
| block load / decompress | `Rda_LoadBlock` @ `140076f80` | seeks to `tell() - 0x20 - compressedSize` (`-0x10` more if flags&4), reads, then optional XOR/zlib |
| directory + entry iteration | `CArchive_ReadDirectory` @ `14007e480` | decompiled: nested-archive recursion at `14007e8fb`, entry insert (`PathTrie_Insert`) per 0x230-byte record |
| open one entry by path | `CFileIO_Open` @ `1400757a0` → `FUN_14007ee90` → `FUN_1400758d0` → `FUN_14007c430` | `FUN_1400758d0` calls `FUN_14007c430(path, flags)` which is the raw `CreateFileW`-style open (`DAT_144ec94f0`), then optionally file-maps it |

### A.2 Header layout (792 = 0x318 bytes) — verified on `data0.rda`

```
+0x000  char[0x104]  version string, NUL padded  -> "Resource File V2.2"
+0x104  ...          zero in data0.rda (purpose UNKNOWN)
+0x310  u64          offset of the FIRST block descriptor
```
Evidence: `Rda_ReadHeader` @ `140076d80` reads exactly `0x318` bytes into `+0x98`; the object field
`+0x3a8` (= header + 0x310) is copied to the cursor `+0x400`. `data0.rda[0x310] = 0x09155E5F`
and `data0.rda[0x9155E5F]` is a valid 32-byte descriptor (below).

The engine compares the version with `"Resource File V2.2"` only. A full-file byte scan finds **exactly
one** occurrence of `"Resource File"` — file offset `0x504F960`, which is Ghidra address `145050360`
(the `.rdata` section's RVA differs from its file offset by `0xA00`). Scanning the same 430 MB file for
`"Resource File V3"` and `"Resource File V2.0"` returns **no hits**. This build cannot read or write V3.

### A.3 Block descriptor (32 bytes) — verified on `data0.rda`

```
+0x00 u32 flags             bit0 = zlib, bit1 = XOR-obfuscated, bit2 = 16-byte prefix before data
+0x04 u32 entryCount        (entries of 0x230 bytes)
+0x08 u64 compressedSize
+0x10 u64 uncompressedSize
+0x18 u64 nextDescriptorOffset   (== file size terminates the chain)
```
`data0.rda` chain (walked with the rule above):

```
desc=0x09155E5F flags=0 count=294  csize=164640   usize=164640   next=0x094CAD96
desc=0x094CAD96 flags=0 count=498  csize=278880   usize=278880   next=0x0DA3771F
desc=0x0DA3771F flags=0 count=4848 csize=2714880  usize=2714880  next=0x0DA3773F (=EOF)
```
`294*0x230 = 164,640`, `498*0x230 = 278,880`, `4848*0x230 = 2,714,880` — the descriptor counts and
sizes are self-consistent. `Rda_NextBlock` @ `140076ea0` uses exactly `+0x3c0`(flags)/`+0x3c4`(count)/
`+0x3c8`(csize)/`+0x3d0`(usize)/`+0x3d8`(next) of the in-memory object, i.e. descriptor `+0/+4/+8/+0x10/+0x18`.

**Block data is stored immediately BEFORE its descriptor**:
`Rda_LoadBlock` computes `seek(tell() - 0x20 - csize)` where `tell()` is *after* reading the 32-byte
descriptor (`140076f80`, vtable slots `+0x28` = tell, `+0x20` = seek, `+0x18` = read).
Verified: block 2 data starts at `0x0DA3771F - 0x296D00 = 0x0D79EA1F`; block 0 data at
`0x09155E5F - 0x28320 = 0x0912DB3F` and contains the UTF-16 path table
(`d\0a\0t\0a\0/\0c\0o\0n\0f\0i\0g\0…`).

### A.4 Entry record (0x230 = 560 bytes) — verified on `data0.rda` entry 0

```
+0x000  wchar[0x104]  path, UTF-16LE, NUL padded (260 chars, same size as the magic)
+0x208  u64           data offset in the archive (relative to the archive part base)
+0x210  u64           compressed size
+0x218  u64           uncompressed size
+0x220  u64           modification time (unix seconds; e.g. 1526811513, 1563967118)
+0x228  u32           zero in all entries inspected (purpose UNKNOWN)
+0x22c  u32           zero in all entries inspected (purpose UNKNOWN)
```
Entry 0 of `data0.rda` = `data/config/engine/ambientsettings/global/anno_7.xml`,
`+0x208 = 792 (0x318)`, `+0x210 = +0x218 = 2106`, `+0x220 = 1526811513`.

`CArchive_ReadDirectory` @ `14007e480` consumes exactly these fields:
`uStack_5b8 = base + *(entry+0x208)`, `uStack_5a8 = *(entry+0x218)`,
`uStack_5b0 = *(entry+0x210)`, `uStack_5a0 = *(entry+0x220)`.
A nested-archive case exists: if `(blockFlags & 0xf) == 0` and `entry+0x208 != 0`, it seeks there,
reads `0x104` bytes and, if they equal `"Resource File V2.2"`, recurses into `CArchive_ReadDirectory`
(`14007e8fb` … the `FUN_1443f7b00(auStack_148,"Resource File V2.2",0x104)` compare).

### A.5 Block decompression chain

* `Rda_LoadBlock` @ `140076f80`: after reading the block,
  `if (flags & 2) FUN_14006ba80(buf, csize)` → **XOR de-obfuscation**
  (`FUN_1443f7ad8(0x71c71c71)` is a seed call and `FUN_1443f7aac()` a generator call — the
  srand/rand identification is inferred from that call pattern, not proven; the loop is
  `u16 ^= generator()` over `csize>>1` words). No shipped archive inspected so far uses `flags & 2`,
  so this path is **untested** against real data.
  `if (flags & 1) FUN_140093560(&buf, csize, usize)` → **zlib**
  (`FUN_140166520` allocates a 0x1bf0-byte `z_stream`, calls `inflateInit_`-style `FUN_1401676c0`,
  loops `FUN_140167a80`; strings `"bad zlib header"` @ `1452a2140`, `"zlib corrupt"` @ `1452a2160`).
* `flags & 4`: 16 extra bytes are read before the payload (`Rda_LoadBlock`, second `read(…,0x10)`).
* The block is then handed to `FUN_140091830` (allocates a 0x70-byte object, vtable
  `PTR__guard_check_icall_145050ad8`, `FUN_144416a40`/`FUN_144416a90`) — inferred to be a
  memory-stream wrapper over the loaded block; the inference is from call position, not proven.

### A.6 `.a7t` is itself an RDA archive — verified

`data11.rda → …/moderate_c_01.a7t` starts with `"Resource File V2.2"`, has one block descriptor at
EOF-32 and exactly one entry: `gamedata.data`, `pos=792`, `csize=7,886,840`, `usize=41,724,553`
(zlib). `data10.rda → …/colony01_m_01.a7t` is the same: one entry `gamedata.data`,
`pos=792`, `csize=138,257`, `usize=31,339,861`.
So the island "bundle" = rda wrapper → `gamedata.data` (a FileDB V2 document, part C).
`.a7tinfo` is *not* an rda; it is a bare FileDB V2 document (830 bytes, part C.5).

---

## B. Does the engine ever WRITE `.rda`? — **UNKNOWN / almost certainly no**

Evidence:

* The literal `"Resource File V2.2"` exists **once** in the whole 430 MB binary and has exactly three
  code references, all on read paths: `Rda_ReadHeader` (`140076df8`), `CArchive_ReadDirectory`
  (`14007e8fb`), `FUN_14007fd40` (`140080124`). A writer would need this literal (or a copy of it) to
  emit the header; there is no such site.
* No `"Resource File V3"` / `"V2.0"` byte sequence exists anywhere in the exe.
* The rdsdk surface present in the binary is
  `rdsdk::CZipArchive::Save` @ `145053038`, `rdsdk::CZipArchive::Open` @ `145053110`,
  `rdsdk::CZipArchive::ExtractFile` @ `145053170`, `rdsdk::CInOutBinary::WriteToFile` @ `145050e68`,
  `rdsdk::CCryptUtils::SignResourceFile` @ `14504e0c0` (source path
  `…\RDSdk\Collection\CryptUtils.cpp`, line `0x260`, proven by the string blob inside
  `FUN_14006bae0`, which is the only function referencing `"an't write to the resource file\n"`
  @ `14504e139` at `14006bbec`). Signing exists, but signing is not packing.
* No function in the binary builds a 0x230-byte entry or a 32-byte descriptor on write.

**Bottom line: no rda packer in this executable.** Packaging is done by external tools
(RdaConsole or the SDK's separate tooling). `UNKNOWN` = the exact SDK writer code (not in this exe).

---

## C. The FileDB typed-document container

Two on-disk encodings exist, both produced/consumed by the same in-memory document object
(created by `FUN_1400982f0` @ `1400982f0`, destroyed by `FUN_140098580`). The object has a mode byte
`+0x40` (0 = write, 1 = read), a byte buffer `+0x58`, a write cursor `+0x70`, and two id/name tables
`+0x48` and `+0x50`.

### C.0 String-search result (what the format is *not* called in the binary)

`strings "FileDB"`, `"TypedDocument"`, `"BBDom"`, `"a7t"`, `"Serialized"`, `"Magic"`:

* `FileDB`, `TypedDocument`, `BBDom` — **no matches** (those are FileDBReader's names, not the engine's).
* `"a7t"` — only `.a7tinfo` @ `1450ffb28` (refs `FUN_14117a9b0` @ `14117a9b0`, `FUN_141179dc0` @ `141179dc0`).
* `"Serialized"` — 9 unrelated hits (`"end [%p..%p] serialized %u bytes; %s"` @ `1454f53e8`, …).
* `"Magic"` — only third-party/CRT strings (`"Cannot read BYTEORDER MAGIC NO."` @ `144f2e590`, …).

The format has **no magic**. It is recognised by its footer shape inside `FileDb_ParseFooter`
@ `140099120` (sentinel `0xFFFFFFFD`/`0xFFFFFFFE`, or a trailing u32 table offset).

### C.1 Document entry points

| role | address | evidence |
|---|---|---|
| create document object | `FUN_1400982f0` @ `1400982f0` | called by `CFileTree_Load`, `FUN_1411710e0`, `FUN_14072f230`, … |
| load file + hash (MD5) | `CFileIO_LoadAndHash` @ `14009c4b0` | `CFileTree_Load` @ `14007d2a0` call `14007d2eb`; MD5 via `144416a40/a90/8e0` |
| parse container/footer | `FileDb_ParseFooter` @ `140099120` | two variants, see C.4 |
| V1 chunk walk | `FUN_140098930` @ `140098930` | called only from `FileDb_ParseFooter` (`140099240`, `14009932c`) |
| V2 tree normalisation | `FUN_140098b30` @ `140098b30` | called from the no-sentinel branch of `FileDb_ParseFooter` |
| V2 varint | `FUN_1400b2f00` @ `1400b2f00` | 7-bit little-endian LEB128, 1–10 bytes |
| name-table parsers | `FUN_14009bf10` @ `14009bf10`, `FUN_14009c060` @ `14009c060` | both called from `FileDb_ParseFooter` |
| select chunk by id | `FileDb_SelectChunk` @ `14009c350` | uses the reader's chunk stack `+0x90` |
| look up a chunk by id | `FUN_14009c2d0` @ `14009c2d0` | returns `{u32 size; u16 id; u16 0; payload}` |
| name → id (assign) | `FUN_1400b1cc0` @ `1400b1cc0` | FNV-1a `0xcbf29ce484222325/0x100000001b3`, new id = `++counter` at table `+0x48` |
| name → id (lookup) | `FUN_1400b1f40` @ `1400b1f40` | same hash, returns `0xffffffff` when absent |
| file.db loader | `CFileTree_Load` @ `14007d2a0` → `CFileTree_ReadSections` @ `14007db50` | sections `FileTree`, `ArchiveFiles`, `LastArchiveFile`, `ResidentBuffers` (`145050540`…`145050570`) |
| mapinfo loader | `FUN_1411710e0` @ `1411710e0` | loads `mapinfo.info` / `*.a7minfo`, `FileDb_ParseFooter` |
| gamedata.data loader | `FUN_14072f230` @ `14072f230` | string `"gamedata.data"` @ `1450dda78`, ref @ `14072f29a`; `FileDb_ParseFooter` |
| MapTemplate document read | `FUN_141171990` @ `141171990` | reads `PlayableArea` @ `145150d90`, `GlobalAmbientName` @ `145150dd0`, `HasWater`, `HasTerrain`, … |

### C.2 FileDB V1 on-disk format (chunk stream) — verified on `file.db`

```
chunk:
  +0x00 u32 payloadSize
  +0x04 u16 id
  +0x06 u16 reserved = 0
  +0x08 payload[payloadSize]
        pad to 8-byte alignment (1..7 bytes)
```
Writers that prove the header: `FUN_1400987a0` @ `1400987a0` stores
`(u64)CONCAT24(id, size)` = `[u32 size][u16 id][u16 0]`; `FUN_140098810` @ `140098810` copies the
payload and then `FUN_140099560` @ `140099560` appends the 1..7 pad bytes.
`FileDb_WriteTag` @ `140098f20` writes the same 8-byte header with `size = 0`;
`FileDb_WriteEnd` @ `140098ec0` writes an all-zero 8-byte tag (`id = 0`), i.e. **id 0 closes a node**.

Verified byte walk of `file.db` (first 0x98 bytes):

```
0x000 [size=0  id=0x0002]            section tag
0x008 [size=0  id=0x0003]            section tag
0x010 [size=0  id=0x0004]            section tag
0x018 [size=8  id=0x8000] "data"     node name (UTF-16, 8 bytes, no pad)
0x028 [size=0  id=0x0001]
0x030 [size=0  id=0x0004]
0x038 [size=14 id=0x8000] "addon01"  (14 bytes + 2 pad -> next chunk at 0x050)
0x050 [size=0  id=0x0001]
0x058 [size=0  id=0x0004]
0x060 [size=12 id=0x8000] "config"
...
```
(walked programmatically with `next = 8 + size + pad8(size)`; it stays aligned and reproduces the
`data/addon01/config/game/asset/audio_texts/...` hierarchy of `file.db`).
In **V1** (`file.db`) node names are carried by a chunk with the reserved id `0x8000` whose payload is
the UTF-16 name (`"data"`, `"addon01"`, `"config"`, `"game"` — all id `0x8000` in the walk above),
while section/node ids come from the *node* table (`0x0001..0x0008`, counter starts at 1) and
attribute ids from the *field* table (`0x8001..`, counter starts at 0x8000). Proven by
`FUN_1411710e0` and `FUN_14072f230`, which after parsing create the two tables with
`FUN_1400b18b0(alloc, 1)` and `FUN_1400b18b0(alloc, 0x8000)`.
In **V2** (part C.5) there is no separate name chunk: the node id *is* the name id (0x0001+), and
0x8001+ ids are attributes.

**There is no type tag on an attribute.** The payload length is the only on-disk discriminator; the
reader checks it against the width it expects:

```
FUN_140099a40(doc, name, dst, def)   bool      -> requires chunk size == 1
FUN_1400997c0 / FUN_140099720        u32/f32   -> requires chunk size == 4
FUN_140099680                        u64/f64   -> requires chunk size == 8
FileDb_ReadStringField @14009da60    UTF-16    -> size bytes, chars = size/2
FileDb_ReadString      @14009dca0
```
(`FUN_140099680` literally does `if (*chunk == 8) value = *(u64*)(chunk+8);`
`FUN_1400997c0` does `if (*chunk == 4) …`; `FUN_140099a40` does `if (*chunk == 1) …`.)

### C.3 Node/attribute tree traversal

* `FUN_140084920` @ `140084920` — dispatcher: write → `FUN_1400a1c80(doc,"PathMap",…)` then
  `FUN_1400a2b00`; read → `FUN_1400a1250` then `FUN_1400a2100`.
* `FUN_1400a1250` @ `1400a1250` — reads the `PathMap` chunk (count = `chunkSize>>1` u16 ids), then for
  each id `FUN_14009c2d0` + `FUN_14009f460` (node ctor) + `FUN_1400a3450` (node body).
* `FUN_1400a2100` @ `1400a2100` — same for the `FileMap` chunk, node body `FUN_1400a34d0`.
* `FUN_1400a3450` / `FUN_1400a34d0` — write: `FileDb_WriteTag` + body + `FileDb_WriteEnd`;
  read: `FUN_140099350` (enter chunk) + body + pop.
* `FUN_1400a09e0` @ `1400a09e0` — one path node (`FileName`, then `ArchiveFileIndex`, `Position`,
  `CompressedSize`, `UncompressedSize`, `ModificationTime`, …).
* `FUN_14009eb20` @ `14009eb20` — one `ArchiveFile` record; the exact field set is
  `FileName`, `ArchiveFileIndex`, `Position`, `CompressedSize`, `UncompressedSize`,
  `ModificationTime`, `<name @145050ffc>`, `ResidentBufferIndex`.
  These are the same 0x28-byte records `ArchiveFiles_At` @ `14007d080` returns
  (`vector + index*0x28`), i.e. the VFS entry table and the rda 0x230-byte entry describe the same
  object.

### C.4 Container footer — two variants

**V1 ("sentinel" footer)** — verified on `file.db`. `FileDb_ParseFooter` @ `140099120`, path
`>= 0x18` bytes: reads the last 24 bytes and requires `u32 @ len-4 == 0xFFFFFFFD`
(also accepts a 16-byte form with `0xFFFFFFFE` at `len-4`). Verified on `file.db`:

```
len-24: 96 7b 65 00 | f8 3f 1e 23 | 50 40 1e 23 | 08 00 00 00 | fd ff ff ff
                     ^ field-table  ^ section-table
                     offset 0x231e3ff8   offset 0x231e4050
```
The two u32 offsets point at NUL-terminated ASCII name tables (visible in `file.db` at `0x231e3ff8`
and `0x231e4050`: `…sedSize\0LastArchiveFile\0Size\0Buffer\0`). `FUN_140098930` then walks the chunk
stream from offset 0 (`next = size + 8 + pad`), pushing a node for ids `< 0x8000`, adding a value
chunk for ids `>= 0x8000`, and popping on `id == 0`.

**V2 ("table-offset" footer)** — verified on `gamedata.data` (inside `.a7t`) and `.a7tinfo`. Same
`FileDb_ParseFooter` takes the no-sentinel branch (`LAB_1400991c0`): `u32 @ len-4` is the offset of the
name tables, `FUN_14009bf10` parses the first table at that offset and returns its length,
`FUN_14009c060` parses the second immediately after it, and `FUN_140098b30` then walks the tree.
Verified: `colony01_m_01.a7tinfo`, len 830, `u32 @ 826 = 0x291`, and `0x291` is exactly where the
name table starts. Same for `gamedata.data` (41,724,553 bytes): trailing u32 = `0x027CA4EE`, and a
`name\0 + u16 id` parse there yields 91 coherent node names (`GameSessionManager`, `SessionSettings`,
`TerrainManager`, `HeightMap`, `IslandManager`, …).

### C.5 FileDB V2 body encoding — verified end-to-end

`FUN_140098b30` @ `140098b30` converts the compact on-disk form into the same in-memory chunk list:

```
entry := u16 id
         if id == 0            -> close current node (pop)
         else if id & 0x8000   -> attribute: LEB128 length, then `length` bytes payload (no padding)
         else                  -> open node named by id (push)
```
`FUN_1400b2f00` @ `1400b2f00` is the LEB128 reader (1..10 bytes, 7 bits per byte, terminator < 0x80).
`FUN_140098b30` re-emits each entry as `[u32 len][u16 id][u16 0] + payload + pad8`, which is why all
`FileDb_*` accessors work unchanged on V2 files.

Name table entries are `name\0` + `u16 id` (node ids 0x0001…, attribute ids 0x8001…), preceded by a
small count byte in the table header (the exact header byte layout of the two tables is only partly
proven — see UNKNOWN).

Independent verification: a parser implementing exactly the rule above decodes
`colony01_m_01.a7tinfo` into

```
<MapTemplate>
  Size = [8]  80 06 00 00 80 06 00 00          (0x680, 0x680)
  PlayableArea = [16] c8 00 00 00 c8 00 00 00 b8 05 00 00 b8 05 00 00   (200,200,1464,1464)
  <RandomlyPlacedThirdParties>
    ElementCount = [4] 0d 00 00 00              (=13)
    <TemplateElement> x13 … ElementType/Element{Position,Size}/Difficulty/Config/Type/id
```
`ElementCount = 13` equals the number of `TemplateElement` nodes — a self-consistency check that the
id→name mapping and the varint rule are right.

### C.6 FileDB writers (encoder exists!)

The document object is symmetric; write mode is `*(doc+0x40) == 0`.

| role | address |
|---|---|
| begin chunk (8-byte header, size placeholder) | `FileDb_WriteTag` @ `140098f20` |
| end chunk / node close (8 zero bytes, id 0) | `FileDb_WriteEnd` @ `140098ec0` |
| raw chunk header write | `FUN_1400987a0` @ `1400987a0` |
| payload write + 8-byte pad | `FUN_140098810` @ `140098810`, `FUN_140099560` @ `140099560` |
| named field write (name→id, then payload) | `FUN_140098e50` @ `140098e50` |
| PathMap write | `FUN_1400a1c80` @ `1400a1c80` (+ `FUN_1400a2b00` @ `1400a2b00`) |
| name-table build (name→id) | `FUN_1400b1cc0` @ `1400b1cc0` |

So the engine **can** serialize FileDB documents (this is how `file.db`-style caches/save data are
written); it cannot serialize `.rda`.

---

## D. Compression used inside the containers

| container | algorithm | address / evidence |
|---|---|---|
| `.rda` directory block (`flags & 1`) | zlib (inflate) | `Rda_LoadBlock` @ `140076f80` → `FUN_140093560` @ `140093560` → `FUN_140166520` @ `140166520` (`z_stream` 0x1bf0, `FUN_1401676c0` init, `FUN_140167a80` inflate loop). Strings `"bad zlib header"` @ `1452a2140`, `"zlib corrupt"` @ `1452a2160`, `"ZLib decompression Failed"` @ `144f66340` |
| `.rda` block obfuscation (`flags & 2`) | XOR with a seeded generator (`0x71c71c71`) | `FUN_14006ba80` @ `14006ba80` (seed call `FUN_1443f7ad8(0x71c71c71)`, generator `FUN_1443f7aac`), 16-bit words; **untested on shipped data** (no `flags&2` block found yet) |
| `.rda` block prefix (`flags & 4`) | 16 extra bytes before payload | `Rda_LoadBlock` @ `140076f80` |
| individual rda file entry (csize < usize) | zlib | entry `+0x210`/`+0x218`; proven by extracting `gamedata.data` (7,886,840 → 41,724,553). The wrapper that inflates a *single* entry is not pinned down (see UNKNOWN) |
| FileDB container itself | none | `file.db`, `.a7tinfo` entries are stored raw; `gamedata.data` compression comes from the enclosing rda entry |

No LZ4 / Oodle / Snappy / ZSTD strings exist (`"snappy"` @ `144f65448` belongs to an unrelated
third-party blob; `lz4`/`oodle`/`zstd` return no defined string).

---

## E. Bottom line — what to check `IslandEditor.Formats` against

Yes, the engine is a usable reference. Use these functions, in this order:

**Archive header parse**
1. `Rda_ReadHeader` @ `140076d80` — 0x318-byte header, `+0x310` = first descriptor.
2. `FUN_14007fd40` @ `14007fd40` — open-path wrapper that references the V2.2 literal
   (nested-archive probe at `140080124`).

**Archive entry read**
3. `Rda_NextBlock` @ `140076ea0` — 32-byte descriptor chain, terminator = file size.
4. `Rda_LoadBlock` @ `140076f80` — `data = tell()-0x20-csize (-0x10 if flags&4)`, then XOR/zlib.
5. `FUN_140093560` @ `140093560` + `FUN_140166520` @ `140166520` — zlib block inflate.
6. `FUN_14006ba80` @ `14006ba80` — XOR de-obfuscation.
7. `CArchive_ReadDirectory` @ `14007e480` — 0x230-byte entry records, nested-rda recursion.
8. `CArchive_Mount` @ `14007f5f0` / `CArchive_MountEx` @ `14007f870` — mount semantics (including
   `benchmark.rda` handling in `boot_load_filedb_and_config` @ `1400e0db0`).
9. `CFileIO_Open` @ `1400757a0` → `FUN_14007ee90` @ `14007ee90` → `FUN_1400758d0` @ `1400758d0` —
   path → entry → handle.

**Document node read**
10. `FileDb_ParseFooter` @ `140099120` — both footer variants (sentinel V1, table-offset V2).
11. `FUN_140098930` @ `140098930` — V1 chunk walk (`[u32 size][u16 id][u16 0]`, id 0 = close).
12. `FUN_140098b30` @ `140098b30` + `FUN_1400b2f00` @ `1400b2f00` — V2 tree + LEB128 lengths.
13. `FUN_14009bf10` @ `14009bf10` / `FUN_14009c060` @ `14009c060` — name tables.
14. `FileDb_SelectChunk` @ `14009c350`, `FUN_14009c2d0` @ `14009c2d0` — id → chunk payload.
15. `FUN_140084920` @ `140084920` → `FUN_1400a1250` @ `1400a1250` / `FUN_1400a2100` @ `1400a2100`
    → `FUN_1400a3450` / `FUN_1400a34d0` — PathMap/FileMap node trees.
16. `FUN_14009eb20` @ `14009eb20` — `ArchiveFile` record field list (the schema the reader enforces).

**Attribute type decode**
17. `FUN_140099a40` @ `140099a40` — 1-byte bool.
18. `FUN_1400997c0` @ `1400997c0` / `FUN_140099720` @ `140099720` — 4-byte int/float.
19. `FUN_140099680` @ `140099680` — 8-byte int/double.
20. `FileDb_ReadStringField` @ `14009da60` / `FileDb_ReadString` @ `14009dca0` — UTF-16 strings.

**Encoder reference (if you need to write)**
21. `FileDb_WriteTag` @ `140098f20`, `FileDb_WriteEnd` @ `140098ec0`, `FUN_1400987a0` @ `1400987a0`,
    `FUN_140098810` @ `140098810`, `FUN_140099560` @ `140099560`, `FUN_140098e50` @ `140098e50`,
    `FUN_1400b1cc0` @ `1400b1cc0`.

Concrete conformance tests against the shipped bytes: `data0.rda` header/chain/entries,
`file.db` footer + name tables, `.a7t` = rda with one
`gamedata.data` entry, `gamedata.data` name table (91 nodes), `.a7tinfo` = FileDB V2 tree with
`ElementCount = 13`.

---

## UNKNOWN (explicit)

1. **rda writer / packer** — no code path in this exe writes a `"Resource File V2.2"` header, a
   32-byte block descriptor or a 0x230-byte entry. The string `rdsdk::CCryptUtils::SignResourceFile`
   @ `14504e0c0` is referenced only from `FUN_14006bae0` @ `14006bae0`, which signs; signing is not
   packing. Packing must live in an external SDK tool.
2. **Header bytes `+0x104 … +0x30F`** of the rda header: all zero in `data0.rda`; their meaning is
   not derivable from `Rda_ReadHeader` (which ignores them).
3. **Entry fields `+0x228` / `+0x22c`**: zero in every entry inspected; no reader code found that
   consumes them (they may be the `ArchiveFileIndex` / `ResidentBufferIndex` counterparts).
4. **Per-entry (single file) decompression wrapper**: entry-level zlib is proven to exist
   (`gamedata.data`, csize≪usize) and the inflate core is `FUN_140166520`, but the stream object that
   inflates one rda entry on read was not isolated (the open path is
   `FUN_14007ee90` → `FUN_1400758d0` → `FUN_14007c430`, none of which decompress).
5. **FileDB V1 24-byte trailer semantics**: the sentinel `0xFFFFFFFD` and the two u32 name-table
   offsets are proven; the other fields (`0x00657b96`, the two `8`s in `file.db`) are not explained.
6. **FileDB V2 name-table header byte(s)**: the `0x07` count byte before the node-name group is
   inferred from a successful decode, not from a decompiled table-header reader.
7. **`.a7te`** (extended template, e.g. `colony03_singleplayer.a7te`) was not inspected; whether it
   is an rda wrapper like `.a7t` or a different document is not established.
8. **`rd3d.data`**: string @ `1450763e0` (refs `FUN_1411763e0` @ `1411763e0`, `FUN_140288470`) —
   loaded separately from `.a7t`; whether it is FileDB V1 or V2 was not verified byte-wise.
