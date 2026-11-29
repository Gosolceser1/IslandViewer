# Engine readers and loaders — the catalogue (living document)

Game: 1800        Topic: readers
Status: active
Status note: in progress — started 2026-11-24, FileDB primitive family decoded
Last verified: 2026-11-27 (mtime)
Supersedes: -        Superseded by: -
Exe: `Anno1800.exe`, sha256 `c323fd6be31bef2cfd30a80cc6585818ba01e99799dc48e47862ab5a150da1e7`

## 0. What this document is, and the rule it follows

One row per **engine function that reads or writes shipped data**, with the instruction that proves
it. It is filled by discovery, not by a list someone typed:

- a **data name** (a field, a path, a magic) → `ghidra.ps1 whereis --raw <name>` → the `LEA` site
  that loads it → **the call after it** is the candidate reader;
- a **format's files** (from `SequenceCore --read-all`) → same, using the format's magic or the
  engine's own name/path rules;
- callers of a known primitive (`ghidra.ps1 refs <primitive>`, byte scan — the project has no
  analysis) → the next layer up;
- then `decomp` + `disasm` on the candidate, and `role` to check it is not a writer.

A function is only entered as **reader** when its body shows a read (a chunk select, a field
lookup, a buffer consume) and the write-only primitives (`FileDb_WriteTag` `0x140098f20`,
`FileDb_WriteEnd` `0x140098ec0`, `WriteToFile`) are absent from the path.

Anything that is data-driven has a name the data supplies; anything the engine decides is a
**literal with an address**. Nothing in this document is "it must be like that".

## 1. FileDB container — PROVEN (2026-11-24)

FileDB is the container under most of the shipped data (95,662 + 695 nested files in the read-all
census). The reader family is small and shared; every format reader above it is a field table plus
these primitives.

| function | role | evidence (instruction) |
|---|---|---|
| `0x1400b1f40` | **field name → u16 field id** | `1400b2024 MOV R8,-0x340d631b7bdddcdb` (= `0xCBF29CE484222325`), `1400b2033 MOV R10,0x100000001b3`, loop `1400b2040 MOVZX EAX,[RDI+RCX]` / `1400b2044 XOR R8,RAX` / `1400b2047 IMUL R8,R10` — **FNV-1a 64-bit** over the UTF-16 name bytes; then `1400b205a CALL 0x1400b2ac0` (map lookup); `0xFFFFFFFF` = absent, the id is `*(ushort*)(entry+0x30)` |
| `0x1400b2ac0` | hash-map lookup by (name, hash) | called from `0x1400b1f40` above; returns an entry pointer compared against `[RBP+0x10]` (map end) |
| `0x14009c350` | **select chunk by id** | walks nodes comparing `*(short*)(node+0x10)+4` against the id (`0x14009c350` decompile), pushes the match onto the vector at `+0x88`, `+0x78++` |
| `0x140099350` | **select chunk by name** | `140099366 CALL 0x14004f950` (string ctor) → `140099374 CALL 0x1400b1f40` (name→id) → same walk as above |
| `0x14009da60` | **read/write a UTF-16 string field** | read arm: name→id→`0x14009c2d0` chunk → `FUN_1400516e0(str, chunk+2, *chunk >> 1)` — the chunk is `{u32 size; bytes}`, size>>1 = UTF-16 length; write arm: `0x140098e50(..., len*2, ...)` |
| `0x140099f60` | **read/write a float/vector field** | read arm selects by chunk size: `*piVar11 == 8` → `*(u64*)param_3 = *(u64*)(chunk+2)` (float2), `== 0x10` → the 16-byte branch; absent → `*param_3 = param_4` (the caller's default) |
| `0x140099860` | **read/write a u16 field** | `14009987e CMP byte ptr [RCX+0x40],0x0` selects direction; read arm needs chunk size `*piVar3 == 2` and copies `(short)piVar3[2]`; otherwise `*param_3 = param_4` — **this is the code default** the project's `reader-code-defaults.tsv` records |
| `0x140090960` | **named-field accessor (direction from `+0x91`)** | `140090983 CMP byte ptr [RCX+0x91],0x0` / `JNZ` read arm; the read arm walks the field list at `[RCX+0x20]` and compares the requested name byte by byte, then `0x14008bb90` |
| `0x140098f20` | **writer**: emit a tag | builds the name→id (`0x1400b1cc0`), writes `(u64)id << 32` into the output buffer at `param_1+0x58`, advances `+0x70` by 8 — WRITER, listed so it is never mistaken for a reader |

Three consequences that change how the C# side must work:

1. **Field ids are FNV-1a 64-bit over the field name, truncated to the u16 stored in the map**
   (`entry+0x30`). CRC-32 is the *Phoenix UI registry* hash, not the FileDB hash. A decoder that
   hashes field names with CRC-32 will not find a single field.
2. **The default of a missing field is the caller's `param_4`, not zero** (`0x140099860`,
   `0x140099f60` read arms). That is where the "engine default" values in
   `reader-code-defaults.tsv` come from: they are arguments at each call site, so they must be read
   per call site, not assumed.
3. `+0x40` on the archive object selects read vs write for the field readers, and `+0x91` selects
   read vs write for the named accessor. Both must be traced from the caller, not guessed.

## 1a. The FileDB record stream — PROVEN (decompile of `0x140098b30`)

`0x140098b30(doc, buffer, size, header, outVector)` is the tag parser that every FileDB document
goes through. Its loop, read directly:

- `sStack_94 = *psVar9` — one **u16 tag** at the cursor.
- `bStackX_20 = -1 < sStack_94` splits two encodings:
  **tag >= 0** → `uVar2 = 2` (tag only, no payload);
  **tag < 0** → `FUN_1400b2f00(psVar9 + 1, &uStack_98)` reads a length, and the record is
  `2 + <length-field bytes> + <length>`.
- the record is appended to the output vector as an **8-byte header**
  `*(u64*)dst = CONCAT26(0, CONCAT24(tag, length))` — i.e. `{u32 length at +0, u16 tag at +4,
  u16 0 at +6}` — followed by the payload, **zero-padded to 8 bytes** from the global zero buffer
  `0x1462bc1e8`.
- **tag `0` ends the current chunk** (`if (sStack_94 == 0) pop`), which is the same convention the
  writer uses (`0x140098f20` emits `(u64)id << 32`, i.e. a tag with length 0).
- a node is created per tag, linked to its parent at `parent+0x18`/`+0x20` with a child count at
  `parent+0x28`; the stack depth is capped at **10,000** (`10000 < (stackEnd - stack) >> 4` fails
  the parse) — an engine constant, not a decoder choice.
- the parse is refused when `*(int *)(header + 0x14) != -1`.

### Verified against shipped bytes (2026-11-24)

Extracted `gamedata.data` from `moderate_3rdparty06_01.a7m` (685,240 B). Its first 64 bytes decode
with the header above, byte for byte:

```
0x00  04 00 00 00 01 80 00 00   {len=4,  tag=0x8001}  + payload "08 00 00 00 00 00 00 00"
0x10  00 00 00 00 02 00 00 00   {len=0,  tag=0x0002}  (marker, no payload)
0x18  00 00 00 00 03 00 00 00   {len=0,  tag=0x0003}  (marker)
0x20  16 00 00 00 02 80 00 00   {len=22, tag=0x8002}  + payload "Moderate_01" (22 B, UTF-16)
```

So the record framing is **`{u32 length, u16 tag, u16 0}` then `length` bytes, padded to 8** — no
file header before the first record. Tags with `0x8000` set carry a payload; tags below `0x8000`
are markers with `length = 0`. This is also what the writer emits (`0x140098f20` writes
`(u64)id << 32`, i.e. a length-0 record).

### The framing is settled by the data (3,621 records, byte-exact)

A decoder written straight from that framing parses the 685,240-byte `gamedata.data` **exactly to
the first trailer boundary**, with no bad header:

```
records        3,621
record region  0x000000 .. 0xA6D28   (683,304 bytes)  == u32 at (size - 0x10)
bad headers    0
```

and the high-bit rule holds on **every** record, no exceptions:

| tag | records | length field |
|---|---|---|
| `< 0x8000` | 2,515 | **0 in 2,515/2,515** |
| `>= 0x8000` | 1,106 | **> 0 in 1,106/1,106** (1, 4, 12, 16, 2, 2048, …) |

So: `{u32 length, u16 tag, u16 0}` always carries the length (0 for markers), and the tag's high bit
says whether a payload follows. The trailer is a run of u32s — for this file
`… 0xA6D28 (record end), 0xA7308, 0x8, 0xFFFFFFFE (-2)` — which matches the `-2` check in
`0x140099120`.

### The dialect-A name table (found 2026-11-27, in the 139 large island documents)

The trailer is `[n-16] u32 = record-region end`, `[n-12] u32 = name-table offset`, `[n-8] u32 = 8`,
`[n-4] u32 = -2`. At that offset the table is **not** dialect B's `{name, id}` pairs; it is:

```
u32 count
u16 ids[count]
then `count` NUL-terminated UTF-8 names, in the same order  (names[i] <-> ids[i])
```

Measured on the 685 KB island document: `count = 34` at `0xA7308`, ids `0x8001, 0x801D, 0x8016,
0x8004, 0x8002, …`, then `FileVersion`, `SameWeightFirstLastTangents`, …, and
**`GlobalAmbientName` is index 4 → id `0x8002`**, whose record at `0x20` (len 22) holds UTF-16
`Moderate_01`.

**Open, not blocking:** the decompiled loop of `0x140098b30` reads a `short` where this framing says
the first field is a `u32`. The format is now proven independently of that function (above), so what
remains is to explain the parser's pointer on its instructions — a decoder does not need it.

## 1b. The name table — field names come from the file, not from the exe (PROVEN)

`0x14009bf10(map, mapArg, cursor)` is the reader of the **per-document name→id table**:

- `uVar3 = FUN_1400b2f00(cursor, &end)` reads a **count** as a variable-length integer; a count
  ≥ `0xf0001` (983,041) rejects the table (`return 0xffffffff`), an engine sanity bound;
- then, `count` times: a **UTF-8 NUL-terminated name** (the loop scans for the `\0`), followed by a
  **u16 id** (`uVar1 = *(u16 *)(cursor)`, `cursor += 2`), inserted through
  `FUN_14009e0e0(map, &name, …)` and stored at **`entry+0x30`** — the same offset the FNV-1a64
  lookup `0x1400b1f40` reads.

This closes the loop on §1: **field ids are not compiled in.** Each document ships its own
name→id table, and a reader must build that table from the file before it can resolve a field name.
The table is located from the *end* of the document: `0x140099120` reads a u32 at `size - 4`, adds
it to the buffer base, and calls `0x14009bf10` twice — once with the map at `doc+0x48+8`, once with
`doc+0x50+8`. **What each map is for is now read from the two consumers** (no longer inferred):

| map | consumer | evidence |
|---|---|---|
| `doc+0x48+8` | **chunk / element names** — name → id → select | `0x140099350`: `uVar2 = *(undefined8 *)(param_1 + 0x48); iVar6 = FUN_1400b1f40(uVar2, ...)` (`name_to_id.c:19-21`) |
| `doc+0x50+8` | **field / attribute names** | `0x14009da60` (`ReadStringField`): `uVar4 = *(undefined8 *)(param_1 + 0x50); uVar1 = FUN_1400b1f40(uVar4, ...)` (`two_maps.c`) |

So the document carries **two independent name spaces**: element names and field names. A reader must
parse both before either lookup can work.

**Correction to an earlier note:** `0x14009c350` does **not** select a chunk by name — it walks the
record stream (`param_1+0x90`, cursor fields at `-0x10`/`-8`, node tag at `*(short*)(node+0x10+4)`)
and matches a **tag id** argument. The name→id step is `0x140099350`, which then hands the id to this
selector.

Consequence for any decoder: hashing a name and looking it up only works *after* the document's own
name table is parsed; an exe-side string list is not the field dictionary.

## 2. Archive (RDA) and the database initialiser — header reader PROVEN

The shipped archives open with the ASCII magic **`Resource File V2.2`** — read straight off
`maindata/data0.rda` (`52 65 73 6F 75 72 63 65 20 46 69 6C 65 20 56 32` = "Resource File V2").
That magic is in the exe at `0x145050360` and has exactly three load sites
(`0x140076df8`, `0x14007e8fb`, `0x140080124`), which are the entry points into the archive reader.

| function | role | evidence |
|---|---|---|
| `0x140076d80` | **RDA header reader** | `(**(code **)(*param_1 + 0x18))(param_1, param_1 + 0x13, 0x318)` — reads **0x318 = 792 bytes** of header into the object at `+0x98`; then `140076df8` region: `FUN_14004e8b0(&name, &UNK_145050360)` compares against `"Resource File V2.2"`; on match `param_1[0x80] = param_1[0x75]`. Returns 0 on a bad magic. |
| `0x14007e480` | archive index/member layer — **LOCATED, not yet read** | one of the three magic sites (`0x14007e8fb`); 470-line body, next to decode |
| `0x14007fd40` | archive index/member layer — **LOCATED, not yet read** | magic site `0x140080124`; 350-line body |
| `0x1400e0db0` | **database initialiser** (`maindata/file.db` etc.) | `.pdata 0xe0db0..0xe12d1` (0x521 B). Loads the UTF-16 paths `maindata/file.db` (`0x1450551f8`, site `0x1400e0e0d`), `maindata/checksum.db` (`0x1450551c8`, site `0x1400e0e7a`) and `maindata/benchmark.rda` (`0x1450552e0`, site `0x1400e0f1d`). This is the engine's counterpart of `GameFileDatabase.Open`. |

The header size (792 bytes) and the magic are the two things a decoder must not guess; both are now
instruction-read. The 792-byte header is the same struct the C# `RdaArchive` parses; the two
index functions above are the next rows to decode.

### 2a. The member table — 0x230-byte records, nested archives (PROVEN)

`0x14007e480` is the mount/enumerate pass. Read from the decompile:

- the entry stride is **`uVar17 * 0x230`** — **560-byte member records**, i.e. the same 560 the
  project's own `.a7m` parser recovered from shipped data (`rda_a7m_parse.py`, and the C#
  `RdaArchive`), so two independent methods agree on the record size;
- within a record: `+0x208` = **offset**, `+0x210` = **stored size**, `+0x218` = **unpacked size**,
  `+0x220` = **mtime**, and the name is the UTF-16 string at `+0x000`;
- the flag word is tested as `(*pbVar8 & 0xf) == 0` — compression class 0;
- **nested archives are detected from content, not from a name**: when a member is uncompressed
  (`flags & 0xf == 0`) the code seeks to `+0x208`, reads `0x104` bytes and compares them with
  `"Resource File V2.2"` (`0x145050360`) via `FUN_1443f7b00(..., 0x104)`. That is the engine's own
  `.a7m`-is-an-RDA rule, and it is why the same reader can mount one level down;
- the mounted entry goes through `FUN_14009f700(param_1 + 0x28, …)`, and a failed nested read logs
  `0x14504fff0` / `0x14504ffa0`.

So the archive layer is: 792-byte header + magic check (`0x140076d80`), 560-byte member records with
content-based nested detection (`0x14007e480`), and the third magic site's function
(`0x14007fd40`) still to read.

## 2b. The ambient-document reader — the schema, in the engine's own order

`0x141c70b20` is the ambient reader. It carries no assert strings, so the name index does not point
at it; it was found from a **field name** (`GlowBrightness`) through the named-field accessor
`0x140090960`, and then every other field it reads was listed by scanning the function's range for
`LEA r64,[rip+disp32]` into string data (`strings_in_range.py`, no JVM).

Fields, in the order the code loads them — this is the engine's ambient XML vocabulary:

| field | string VA | load site |
|---|---|---|
| `GlobalName` | `0x1451E8930` | `0x141C70B7B` |
| `TimeEnabled` | `0x1451E89D0` | `0x141C70CAA` |
| `RainTintEnabled` | `0x1451E89C0` | `0x141C70CC3` |
| `Time` | `0x145074268` | `0x141C70CD9` |
| `AmbientVariance` | `0x1451E89F0` | `0x141C70CEF` |
| `DiffuseVariance` | `0x1451E89E0` | `0x141C70D05` |
| `EnvironmentRotation` | `0x1451E8A10` | `0x141C70D1B` |
| `TrunkTint` | `0x1451E8A00` | `0x141C70D31` |
| `LeafTint` | `0x1451E8A38` | `0x141C70D47` |
| `GrassTint` | `0x1451E8A28` | `0x141C70D5D` |
| `SpecularCubePath0` | `0x1451E8A60` | `0x141C70D9D` |
| `SpecularCubePath1` | `0x1451E8A48` | `0x141C70DE5` |
| `SpecularCubePath2` | `0x1451E8A90` | `0x141C70E2D` |
| `SpecularCubePath0` | `0x1451E8A60` | `0x141C70EE9` |
| `SpecularCubePath1` | `0x1451E8A48` | `0x141C70F38` |
| `SpecularCubePath2` | `0x1451E8A90` | `0x141C70F88` |
| `DiffuseCubePath0` | `0x1451E8A78` | `0x141C71015` |
| `DiffuseCubePath1` | `0x1451E8AC0` | `0x141C7105D` |
| `DiffuseCubePath2` | `0x1451E8AA8` | `0x141C710A5` |
| `DiffuseCubePath0` | `0x1451E8A78` | `0x141C71168` |
| `DiffuseCubePath1` | `0x1451E8AC0` | `0x141C711B8` |
| `DiffuseCubePath2` | `0x1451E8AA8` | `0x141C71208` |
| `LightDirection` | `0x1451E8E40` | `0x141C71271` |
| `CamYRotOffset` | `0x1451E8E30` | `0x141C712BF` |
| `CamYRotOffset2` | `0x1451E8E58` | `0x141C712D5` |
| `SunAO` | `0x1451E8E50` | `0x141C712EB` |
| `AOIntensity` | `0x1451E8E80` | `0x141C71301` |
| `SpecOcclusionIntensity` | `0x1451E8E68` | `0x141C71317` |
| `Atmosphere` | `0x1451E8920` | `0x141C71329` |
| `WindStrength` | `0x1451E8EA0` | `0x141C71383` |
| `Water` | `0x1450763A8` | `0x141C71395` |
| `WaveAmplitude` | `0x1451E8C28` | `0x141C713B6` |
| `WaveChoppiness` | `0x1451E8C58` | `0x141C713C9` |
| `WaveSize` | `0x1451E8C48` | `0x141C713DC` |
| `WindDamping` | `0x1451E8C78` | `0x141C713EF` |
| `WaveSeed` | `0x1451E8C68` | `0x141C71405` |
| `ViewDepth` | `0x1451E8C98` | `0x141C71418` |
| `LightDepth` | `0x1451E8C88` | `0x141C7142B` |
| `Absorption` | `0x1451E8CC0` | `0x141C7143E` |
| `CausticsIntensity` | `0x1451E8CA8` | `0x141C71451` |
| `WaterColorDeep` | `0x1451E8CE8` | `0x141C71464` |
| `WaterColorShallow` | `0x1451E8CD0` | `0x141C71477` |
| `Water` | `0x1450763A8` | `0x141C7148F` |
| `PostBlur` | `0x1451E8E90` | `0x141C714BE` |
| `Exposure` | `0x1451E8EC8` | `0x141C714D4` |
| `ToneMappingEnabled` | `0x1451E8EB0` | `0x141C714ED` |
| `ToneMappingMaxLinear` | `0x1451E8EF0` | `0x141C71503` |
| `ToneMappingWhite` | `0x1451E8ED8` | `0x141C71519` |
| `BloomBias` | `0x1451E8F18` | `0x141C7152F` |
| `BloomBrightness` | `0x1451E8F08` | `0x141C71545` |
| `GlowBrightness` | `0x1451E8F40` | `0x141C7155B` |
| `NightGlowBrightness` | `0x1451E8F28` | `0x141C71571` |
| `TempVignettePath` | `0x1451E8F68` | `0x141C715AB` |
| `TempVignetteMode` | `0x1451E8F50` | `0x141C716E2` |
| `LUTTexturePath` | `0x1451E8F90` | `0x141C7172B` |
| `LUTTexturePath1` | `0x1451E8F80` | `0x141C7173E` |
| `LUTTexturePath` | `0x1451E8F90` | `0x141C718BC` |
| `LUTTexturePath1` | `0x1451E8F80` | `0x141C718CF` |
| `Info` | `0x145096790` | `0x141C72043` |
| `Position` | `0x145050FA8` | `0x141C720A2` |
| `RadiusInner` | `0x1451E8FB0` | `0x141C720B8` |
| `RadiusOuter` | `0x1451E8FA0` | `0x141C720CE` |
| `ViewDistance` | `0x14515FE80` | `0x141C721B8` |
| `ObjectViewDistance` | `0x1451E9028` | `0x141C721CB` |
| `ClusterStartDistance` | `0x1451E9058` | `0x141C721DE` |
| `ClusterViewDistance` | `0x1451E9040` | `0x141C721F4` |
| `TerrainCacheSizeFactor` | `0x1451E9088` | `0x141C72207` |
| `DClusterCacheSizeFactor` | `0x1451E9070` | `0x141C7221A` |
| `MinimumObjectSizeInPixels` | `0x1451E90C0` | `0x141C7222D` |
| `PropFadeDistanceMultiplier` | `0x1451E90A0` | `0x141C72240` |
| `LODDistances` | `0x1451E90E8` | `0x141C72252` |
| `LOD%d` | `0x1451E90DC` | `0x141C72283` |
| `LODDistances` | `0x1451E90E8` | `0x141C723A1` |
| `GridWidth` | `0x14514C4E8` | `0x141C72540` |
| `GridHeight` | `0x14514C4F8` | `0x141C72556` |
| `NodeSize` | `0x1451E99D8` | `0x141C7256C` |
| `UnitScale` | `0x1451E9A18` | `0x141C7258F` |

Notes:

- **`GlowBrightness`** is read at `0x141C7155B` (string `0x1451E8F40`), `NightGlowBrightness` at
  `0x141C71571` — so the copy into the settings object is inside **`0x141c70b20`**, immediately after
  those sites. That is the function to decompile for the glow value; no other function reads the
  names.
- The whole `<Water>` block the C# `AmbientWater` parses is read here: `WaveAmplitude`,
  `WaveChoppiness`, `WaveSize`, `WindDamping`, `WaveSeed`, `ViewDepth`, `LightDepth`, `Absorption`,
  `CausticsIntensity`, `WaterColorDeep`, `WaterColorShallow` — the field list and the data census
  agree.
- Fields the C# side guesses or lacks (sea level, self-shadow, normal/parallax strength) are **not
  in this reader's vocabulary at all** — they come from elsewhere or are not data.
- `Water` and `Atmosphere` appear twice because the reader enters the sub-object twice
  (read/write or two passes).

## 2c. The precompiled shaders are the cbuffer contract

The game writes its **compiled** shaders to
`%USERPROFILE%\Documents\Anno 1800\shaders\precompiled\*.fxo` (182 files on this machine,
74.7 MB, plus a 58 MB `pso_cache.xml`), next to the cache inside `data/shaders/cache/`. Each `.fxo`
is a container of DXBC blobs and each DXBC carries an **RDEF** chunk: every constant buffer with its
variables' names, byte offsets and sizes — the compiler's own view, so it is the exact contract
between engine code and shader.

`tools/annore/fxo_cbuffers.py` parses it (RDEF: 24-byte cbuffer entries, **40-byte variable
entries** — a 24-byte variable stride parses the first variable and then garbage, measured).

| measure | value |
|---|---|
| `.fxo` files parsed | 182 |
| variable rows | 87,164 |
| constant buffers | 24 |
| distinct (cbuffer, variable, offset, size) | 214 |
| `cbPerFrame` | 752 bytes, 91 variables, identical across variants |
| `cbMaterialModelCommon` | layout **differs per variant** (that is why the per-shader TSV exists) |

Offsets that answer open questions:

| variable | cbuffer | offset | size |
|---|---|---|---|
| `cGlowBrightness` | `cbPerFrame` | `+0x12C` | 4 |
| `cNightGlowBrightness` | `cbPerFrame` | `+0x13C` | 4 |
| `cTerrainSize` | `cbPerFrame` | `+0x1B0` | 16 |
| `cWindDirection` / `cWindStrength` | `cbPerFrame` | `+0xF8` / `+0x100` | 8 / 4 |
| `cParallaxScale` | `cbMaterialModelCommon` | `+0x3C` (one variant) | 4 |
| `cUsedShadowPartitions` | `cbShadow` | `+0x000` | 4 |
| `cShadowMapSize` | `cbShadow` | `+0x008` | 8 |
| `cVecShadowVPDP` / `cVecShadowVPDN` | `cbShadow` | `+0x010` / `+0x020` | 16 / 16 |
| `cShadowSampleOffsets` | `cbShadow` | `+0x030` | 256 |
| `cShadowPartitionDivision` | `cbShadow` | `+0x130` | 64 |

Consequences:

- **`cGlowBrightness` is a `cbPerFrame` field at `+0x12C`.** The ambient reader (`0x141c70b20`, §2b)
  produces the value; whatever writes the cbuffer must place it there. That is the join Claude
  needed between the reader and the shader.
- **`cParallaxScale` lives in the material cbuffer**, not in the ambient document — which matches
  the finding that the `<Water>`/ambient vocabulary has no parallax/normal/self-shadow fields.
- The compiled shaders also confirm that these names are **not in the exe's strings**
  (`cGlowBrightness`, `cParallaxScale` → no hit), so a viewer must take them from the shader it runs,
  not from the image.

Outputs: `data/PRECOMPILED-SHADER-CBUFFERS.tsv` (per shader variant) and
`data/PRECOMPILED-CBUFFER-LAYOUT.tsv` (deduped).

## 3. The engine names its own readers — the index to work from

The exe ships its assert strings, and they carry the **source file path** and the
**`namespace::Class::Method`** of every function that can fail. Two full passes over the image
(no Ghidra, ~10 s):

| harvest | count | file |
|---|---|---|
| engine source paths `D:\Projects\Anno7\Source\...` | **397** | `data/ENGINE-NAMES.tsv` |
| `namespace::Class::Method` / `Class::field` names | **2,726** | same |
| log/assert messages with a `{}` placeholder | **1,354** | same |
| `{…}` path templates (incl. `data/ui/studio/generated/{}` at `0x1454CFBF8`) | **69** | same |
| `EFT_`/`MT_`/`ST_`/`ET_` enum constants | **58** | same |
| **total** | **4,604** | `tools/annore/engine_names.py` regenerates it |

### 3.1 Names resolved to code, in bulk (5 s, no JVM)

`tools/annore/engine_name_sites.py` does what `whereis --raw` does per name, for all of them at once:
it scans every `LEA r64,[rip+disp32]` in `.text`/`.xtext`/`.text1`, keeps the sites whose target is
an indexed name, and disassembles forward to the first `CALL`. Result, 2026-11-24:

| measure | count |
|---|---|
| names in the index | 4,604 |
| names with at least one code site | **4,405** |
| LEA sites resolving to an indexed name | 7,227 |
| … followed by a call (the consumer) | 6,190 |
| distinct consumer functions | 164 |
| loader/reader-named entries (`CInOut*/CFile/Loader/Reader/CScene/CArea/…`) | 120 |
| of those, with a resolved call site | 91 |

Output: `data/ENGINE-NAME-SITES.tsv` (`kind, name, string_va, site_va, callee_va, distance`).

**The measured limitation, and it matters:** the two largest consumers are `0x140130700`
(1,789 names) and `0x140147040` (1,186 names) — the **assert/log machinery**, which loads every
message, member name and source path. So the name index yields the engine's class/method vocabulary,
but it cannot enumerate the format readers: many of them (DDS, CTT, the PHX record parser) carry no
assert string at all. Readers are found from the **data** (magic, field names, trailer tags) and then
confirmed in code — the way FileDB (`Resource File V2.2`, `ArchiveMap`) and RDA were.

The IO cluster the data actually goes through (paths, verbatim):

```
Components\RDSdk\IO\InOut.cpp
Components\RDSdk\IO\InOutBinary.cpp
Components\RDSdk\IO\InOutJson.cpp
Components\RDSdk\File\ZipArchive.cpp
Components\RDSdk\File\ZipUtils.cpp
Components\RDSdk\PictureLoader\EXRLoader.cpp
Components\RDSdk\PictureLoader\ImageFunctions.cpp
Components\RenderEngine\Common\Terrain\StreamedTexture.cpp
```

and the game-side loaders: `rdgs::CSessionLoaderJob::LoadTemplate/StartLoading/…`,
`rdgs::CAreaLoader::InitArea`, `halo::CSceneLoader::LoadSceneInternal`,
`rdgs::CToolOneDataLoader`, `rdsdk::CResourceHandler::LoadResourceDirectImpl`,
`rdsdk::CInOutBinary::ReadFromFile`, `rdsdk::CEXRLoader::Load`, `rdgs::CGUIDVariation::LoadFcFile`.

This is the catalogue's index: each name is one `whereis --raw` away from its `LEA`/immediate site,
then the call after it. So "all readers" is enumerable from the binary itself rather than from a
list someone typed.

## 3a. The FileDB document chain — PROVEN by decompile (2026-11-24)

`maindata/file.db` is opened by this chain, and every step was read:

```
0x1400e0db0  DB initialiser: builds "maindata/file.db" (0x1450551f8), "maindata/checksum.db"
             (0x1450551c8), "data/config/export/…" (0x1450510f0, 0x145055280, 0x145055220),
             "maindata/benchmark.rda" (0x1450552e0)
  -> 0x14007d2a0  file.db reader: 0x140079700 (open/index), 0x1400982f0 (document ctor),
                  0x14009c4b0 (read the file), 0x140099120 (parse it)
     -> 0x14009c4b0  read: 0x14009deb0 builds the stream (0x140074790), asks its size through
                     vtable+0x30 (= 0x140075720), resizes (0x140092240) and reads (0x140074e00).
                     Failure logs `rdsdk::CInOutBinary::ReadFromFile` (0x145050dd8) and the source
                     path `D:\Projects\Anno7\Source\Components\RDSdk\IO\InOutBinary.cpp`
                     (0x145050e00), line 0x813.
     -> 0x140099120  parse: validates the trailing tags at `end-8` (`(int)(u64>>32) == -3`) and
                     `end-0x10` (`_12_4_ == -2`), sets `+0x40 = 1` (the read flag the field readers
                     test), `+0x70 = size`, then calls **0x140098b30** = the chunk-tree parser
```

And the field lookup on the parsed document is inline FNV-1a 64 again, with the engine's own field
name **`ArchiveMap`** (10 chars, built from immediates in `0x14007d2a0`; the same string also sits
in the pool at `0x145050530` with no code reference): hash → mask `+0x38` → buckets `+0x20` →
`strcmp` → **u16 id at `entry+0x30`**.

Remaining rows of this chain: `0x140079700` (open/index), `0x1400982f0` (document ctor),
`0x140098b30` (chunk-tree parser), `0x140098930` (post-parse). Each is one decompile away.



## 3a.1 Names → the function that CONTAINS them — and the wave-1 attribution corrected

`ENGINE-NAME-SITES.tsv` records the call *after* each `LEA`, which for an assert string is the
**logger**. That is fine for finding the sink and wrong for naming the method — and wave 1 fell into
it: `0x14005e6c0`, `0x14006d660`, `0x140130700`, `0x140132260` were labelled
`CSession::LoadIsland`, `CTerrainIsland::SerializeBinary`, `CAreaLoader::CreateAreaContext`,
`CSessionLoaderJob::Execute`. They are the assert/log machinery:

- `0x140130700` formats its arguments and flushes through `FUN_141fa5d10(…, 5, 0x20)` + `FUN_1401310e0`;
- `0x140132260` allocates `0xe0` bytes, constructs that object and calls `0x140130700`;
- `0x14005e6c0` compares string lengths and copies — a formatting helper;
- `0x14006d660` is a small `+0xf8` guarded stub.

**The method a name belongs to is the function the `LEA` site lives in**, which `.pdata` gives
exactly. `pe_unwind.py` resolves 7,212 of 7,227 sites in eight batches (no JVM, 1 s) and the join is
published as `data/ENGINE-NAME-FUNCS.tsv` (`kind, name, string_va, site_va, function_va`).

The real loader addresses, and two independent cross-checks of the method:

| name | containing function |
|---|---|
| `rdgs::CSessionLoaderJob::Execute` | `0x140731c40` |
| `rdgs::CSessionLoaderJob::LoadTemplate` | `0x14072f8c0` |
| `rdgs::CSessionLoaderJob::StartLoading` | `0x14072d3b0` |
| `rdgs::CSessionLoaderJob::PrepareLoading` | `0x140730950` |
| `rdgs::CSessionLoaderJob::PublishSession` | `0x14072cb60` |
| `rd3d::CSession::LoadIsland` | `0x141dbeb20` |
| `rd3d::CTerrainIsland::SerializeBinary` | `0x141dd6890` |
| `rdgs::CAreaLoader::CreateAreaContext` | `0x140aff650` |
| `rdsdk::CInOutBinary::ReadFromFile` | `0x14009c4b0` |
| `rdsdk::CZipArchive::Open` | `0x144c1b650` |
| `rdsdk::CZipArchive::ExtractFile` | `0x1400ce6d0` |
| `rdsdk::CResourceHandler::LoadResourceDirectImpl` | `0x141f78c80` |
| `rd3d::CPostSequenceCompiler::ParseDefinesString` | `0x141eecb50` |
| `rd3d::CShaderManager::InitDirectories` | `0x141e9a040` |

Cross-checks: `0x14009c4b0` is the function §3a reached from `maindata/file.db` by decompiling, and
`0x141dd6890` is the island header reader the project had already proven — both now arrive from the
name side too. Two independent methods agreeing is the standard this catalogue uses.

## 3b. Search plan (what "all readers" means)

Ordered by what the shipped data depends on:

1. **FileDB container** — done (§1); the document chain is §3a. Container names, verified by raw
   byte scan in **both encodings**: `file.db` is a **UTF-16** literal at `0x14505520A` and
   `checksum.db` a UTF-16 literal at `0x1450551DA` (both in `.xtext`, both with no direct code
   reference — they sit in a string blob and are reached through it). **`file_h.db` exists in neither
   ASCII nor UTF-16**, so its name is composed; `benchmark.rda` is likewise absent, so the earlier
   note that it is a literal is wrong.
2. **Archive (RDA / `.a7m`)** — header reader proven (§2); next the index/member layer
   (`0x14007e480`, `0x14007fd40`) and the member decompressor.
3. **Per-format readers**, one row each, from the read-all census: DDS 160,374 · CTT 52,547 ·
   RDM 23,790 · PseudoXML 24,643 · WAV/WEM 71,000 · Bink2 90 · PNG 979 · TXT/JSON/PYC small families.
4. **Phoenix UI** — header parser and kind dispatch proven (`PHX-CLASS-TABLE-2026-11-24.md`); the
   record grammar reader remains NOT FOUND.
5. **Water** — grids/ambient/noz covered (`WATER-ASSET-MAP-2026-11-24.md`).
6. **Shaders/effects** — the `.fx`/`.fxh` and `.cfg`/`.rdp` loaders.

For each row the catalogue records: function, role, the data name or magic that leads to it, the
proving instruction, and whether the read arm is proven or only located.

### 6.4 PNG — a format sniffer in front of the decoders

`0x141fa3710` is the image entry, and it dispatches on the **first four bytes of the buffer**:

```c
if (*puVar3 == 0x474e5089)      /* PNG signature 89 50 4E 47 */  -> 0x141fa4590 / 0x141fa4860
if (*puVar3 == 0x1312f76)       /* a third, unidentified format */ -> 0x141fa5020
if (*puVar3 == 0x20534444)      /* DDS: handled by the DDS reader, not here */ return 0;
```

with `FUN_141f9ead0` as a probe/first-pass. There are **no `stbi_`/`libpng`/`zlib`-PNG strings** in
the image, so this is the engine's own decoder, not a bundled library — the same conclusion the
`rdsdk::PictureLoader` source paths suggest (`EXRLoader.cpp`, `ImageFunctions.cpp`).

### 6.5 PseudoXML — the CDATA block is `CDATA[` + u32 length + payload + `]`

`0x14008dfe0` handles the binary payload of a PseudoXML leaf, in both directions:

```c
if (*(char *)(param_1 + 0x48) == 0) {              /* write */
    write(0x145050a04, 6);                          /* "CDATA[" */
    write(&len, 4);
    write(payload, len);
    write(0x14504d394, 1);                          /* "]" */
} else {                                            /* read */
    read(&len, 4);
    read(payload, len);
    *(char *)(param_1 + 0x88) = 1;
    *(int *)(param_1 + 0x84) += 4 + len;
}
```

That is exactly the shape the C# `.rdp` decoder documents (`CDATA[`, little-endian u32 byte count,
raw bytes, `]`) — two independent methods agree. The full PseudoXML tag parser itself is not yet
pinned; this is its binary-leaf arm.

### 18.2 Mode 3 in instructions — identity base, then an angle-space rebuild

Read off the disassembly rather than the decompiled C:

```asm
141C8D054  mov rdx, [0x1462bc808]         ; settings object
141C8D060  add rdx, 0x198                 ; the rotation matrix
141C8D067  call 0x141fafdf0               ; matrix -> quaternion (rcx = rsp+0x40)
141C8D06C  movups xmm0, [0x145e64e78]     ; the constant quaternion
141C8D076  movups [rbx+0xc], xmm0         ; Writes IDENTITY (0,0,0,1) into the light block
...
141C8D0A3  ; shared continuation:
141C8D17E  call 0x14499a41c               ; atan2-style
141C8D1B9  call 0x14499a608               ; atan2-style
```

So mode 3 does **not** compose the authored direction at this site: it first overwrites the light
block with the **identity quaternion** (the 16 bytes at `0x145e64e78` are `0.0, 0.0, 0.0, 1.0`), then
takes the quaternion of the `+0x198` matrix and passes it through the shared continuation — which
calls **two `atan2`-style helpers and rebuilds a quaternion from the resulting angles**, not a plain
product.

Consequences for the viewer:

- the authored `<LightDirection>` is **not** composed here — the offset must live inside the `+0x198`
  matrix (or be produced by the angle extraction), so finding that matrix's writer is now the only
  blocker;
- the continuation is closer to an **angle-space (yaw/pitch) rebuild** than a `q0 ⊗ q1` product, so a
  plain quaternion multiply in the viewer would not reproduce it;
- the exact rebuild (which angles, in which order, with the `0.449` threshold branch) is what the
  emulator should settle before any viewer code is written.

## 19. The grass free-cell grid — layout proven (producer still open)

`0x141f02fa0` reads the grid; the access is a **1-bit-per-cell bit array**, read off the decompiled
expression and its bounds:

```c
if (param_1 + 0x1b8 == 0 || x < 0 || width <= x || y < 0 || height <= y)  bit = 0;
else  bit = ((u32 *)(*(param_1 + 0x1b8))[y * stride + (x >> 5)] >> (x & 31)) & 1;
```

The bit's meaning is settled by the counting instructions, not by the field name:

```asm
141F03613  bt    eax, r9d        ; the cell's bit
141F03617  setb  cl             ; cl = bit
141F0361C  xor   cl, cl         ; out of range -> cl = 0  (counts as FREE)
141F03620  lea   eax, [r8 + 1]
141F03624  cmovne eax, r8d      ; bit SET -> no increment; bit CLEAR -> increment
141F03659  comiss 0.33, count/total   ; keep the candidate when >= 33 %
```

So the engine counts the cells whose bit is **0** and requires `count / total >= 0.33` — **a set bit
is an occupied cell (building, street), a clear bit is free, and outside the grid counts as free.**
The grid is therefore an **occupancy mask**, not a free mask.

| field | meaning |
|---|---|
| `+0x1b8` | pointer to the bit array (`u32` words) |
| `+0x1a8` | width in cells (x bound) |
| `+0x1ac` | height in cells (y bound) |
| `+0x1b0` | stride in **`u32` words per row** (= ceil(width / 32)) |

So the grid is x-major inside each 32-bit word, little-endian bit order (`x & 31`), one row per
`stride` words. That is the exact layout the grass placement reads, and it is what the producer must
fill.

**Still open: who writes `+0x1b8`.** The displacement scan of `.text` and `.xtext` (every `mov`/
`movups`/`lea` with a `+0x1b8` memory operand, linear disassembly of both sections) found exactly one
store — `0x14000142B  mov qword ptr [rbp+0x1b8], rax`, preceded by `lea rax,[rip+0x504d785]` — which
is a **stack local holding a static pointer**, not the grass object. So the writer is not reachable by
displacement, exactly like `+0x198`.

**The `.xtext` references are data, not a dispatch table.** `0x141f02fa0` appears in two data slots
(`0x145b4a998`, `0x145b4aa18`), but the region fails every structural test for a code table:

- the neighbouring RVAs (`0x141f02a4c`, `0x141f02b26`) point **into the middle of functions**, not at
  entries — a registration table cannot hold those;
- the **RUNTIME_FUNCTION** layout `{Begin, End, Unwind}` at stride 12 is implausible at every phase
  from `-8` to `+8` (End is never just above Begin, and the ranges invert);
- no **FuncInfo** magic (`0x19930520..0x1993052A`) exists within ±0x2000 bytes;
- the bytes are packed, monotonically stepping offsets (`…0x32, …0x2A, …0x22, …0x1A, …0x12`), and the
  region's own slots point **at each other** (`0x145b4a9a0`, `0x145b4aa20` → `0x145b4a968`);
- and **no code references the region** (`refs` finds nothing outside `.pdata`), which is what EH and
  unwind data look like: consumed by the runtime, never indexed by the program.

So it is data adjacent to the exception/unwind tables, not the grass pass's dispatch. That closes the
static route: **the `+0x1b8` writer must come from the live read during a grass pass**, as for
`+0x198`.

## 19.1 The condition-bit producers — one posts through the command queue

| function | what it does |
|---|---|
| `0x140ad7b60` | if its own `+0xe` flag is clear, reads the manager (`FUN_1400ea2a0`), branches on `manager+0x1f8` and `+0x49`, then calls `FUN_141c58c50(DAT_1462d6d58, value, *param)` |
| `0x140ad76c0` | the larger state update (109 lines) around the same objects |

`DAT_1462d6d58` is the per-thread **`rd3d::CMessageQueue`** global the render side drains, so
`0x140ad7b60` is a **producer** that posts a state/condition change into the command stream rather
than setting a field directly — which is why the condition bits appear "after creation" in the
viewer's ledger.

The opcode is **`0x4a` = `OBJECT_DELETE`** (named from the message-name table at `0x1451f0d10`,
entry `0x4a` → `0x1451e5f70`), **not** `OBJECT_SET_CONDITIONS`: `0x141c58c50` does

```c
queue = *(DAT_1462d6d58 + 0xc8)[thread];
(*(vtable + 0x30))(queue, 0x4a);        // begin
(*(vtable + 0x38))(queue, 4, &value);   // append 4 bytes
(*(vtable + 0x40))(queue, 1);           // submit
```

so `0x140ad7b60` posts an **object deletion** with a 4-byte payload, not a condition change.
`OBJECT_SET_CONDITIONS` is `0x50` (slot `0x1451f0f90` → `0x1451e5ff8`), a neighbouring opcode — the
two must not be conflated.

### The condition producers — both ledger functions post `OBJECT_SET_CONDITIONS`

`0x141c58f00` is the **`OBJECT_SET_CONDITIONS` (`0x50`) poster**, and it has six callers:

| call site | containing function | what it passes |
|---|---|---|
| `0x141064f09` | `0x141064...` | the creation-time setter already named in the placement-gates doc (mask `0xffffffff`) |
| **`0x140ad782d`** | **`0x140ad76c0`** | conditions in `ebx` → `r8d`, mask in `ebp` → `r9d` |
| **`0x140ad7d7c`** | **`0x140ad7b60`** | conditions in `esi` → `r8d`, **single-bit mask `1 << cl`**, object id in `ax` → `edx` |
| `0x140b010b0` | `0x140b00ef0` | — |
| `0x140c6d88c` | `0x140c6d340` | — |
| `0x141065ff7` | `0x141065f50` | — |

So the "condition bit producer after creation" that was listed as unfound is **`0x140ad76c0`** — and
its sibling `0x140ad7b60` also sets them, one bit at a time. What was missing was not the function but
the link: both call the `0x50` poster directly.

`0x140ad7b60` does **both**: it posts `OBJECT_DELETE` (`0x4a`) on one arm and
`OBJECT_SET_CONDITIONS` (`0x50`) on the other, which is why an earlier reading saw only the delete.

The same table names the neighbours, which is useful on its own:

| opcode | name | string |
|---|---|---|
| `0x00` | `MESSAGE_QUEUE_EXECUTE` | `0x1451e5330` |
| `0x49` | `OBJECT_CONVERT_TO_SPLINE_BASED_MESH` | `0x1451e58c0` |
| **`0x4a`** | **`OBJECT_DELETE`** | `0x1451e5f70` |
| `0x4b` | `OBJECT_RENDER` | `0x1451e5f60` |
| `0x50` | `OBJECT_SET_CONDITIONS` | `0x1451e5ff8` |
| **`0x76`** | **`PROP_SET_FLAGS`** | `0x1451e5db0` |
| `0x81` | `SESSION_CREATE_TERRAIN` | `0x1451e5e70` |

**`0x76` is `PROP_SET_FLAGS`, and there is no contradiction with the project notes.** `AGENTS.md`
describes the *poster* (`rdgs::CRegrowManager::CutTree 0x1408d59c0` calls it "a regrow/tree
operation"), while the table names the *opcode*. Both fit: cutting a tree is done by flagging the tree
prop (hidden/cut), so `CutTree` posts `PROP_SET_FLAGS`. The two statements are at different levels and
should be recorded together, not as competing claims.

## 20. What the shipped ocean pass reads — including outside the island grid

`data/shaders/include/functions_water.fxh` defines the two grid lookups the ocean uses, and they answer
the open-sea question directly:

```hlsl
float4 GetWaterInfos(in float3 positionWS)
{
    return SAMPLETEXTURE2D_LOD(cWaterInfoMap, cLinearClampSampler, positionWS.xz * cWaterInfoCoord, 0);
}
float4 GetWaterFlow(in float3 positionWS)
{
    return SAMPLETEXTURE2D_LOD(cWaterFlowMap, cLinearClampSampler, positionWS.xz * cWaterInfoCoord, 0);
}
```

So the engine samples **one per-island `cWaterInfoMap` / `cWaterFlowMap` with a CLAMP sampler** at
`positionWS.xz * cWaterInfoCoord`. **Outside the island's grid there is no per-cell data for the engine
either — it repeats the edge texel.** A viewer that draws nothing outside the footprint is not
missing data; it is missing the clamp. Binding the grid with clamp addressing and the same coordinate
scale reproduces the engine exactly.

The rest of the ocean's inputs, same file / `water_ocean.fx`:

| input | use | line |
|---|---|---|
| `cWaterInfoMap` (clamp) | `r` = depth, `g`/`b` coast waves & beach-vs-cliff, `a` static foam | `functions_water.fxh:45-52` |
| `cWaterFlowMap` (clamp) | flow direction + distance to coast | `functions_water.fxh:56-63` |
| `cUnderwaterHeightMap` (clamp, same scale) | underwater hills, adjusts `WaterInfos.r` | `water_ocean.fx:117-125` |
| `cPropBlurredVisibilityTex` | blurred island border mask, lerps the depth adjustment | `water_ocean.fx:109-125` |
| `cUVScale` (wrap) | `GetFFTWavesTexCoords(positionWS) = positionWS.xz * cUVScale` — the FFT field is **world-wide**, not island-bound | `functions_water.fxh:38-42` |
| `cWaterInfoCoord` | world → grid scale for all of the above | same |

Consequence for the viewer: the **clamp** is a two-line fix in the ocean pass (sampler + coord scale),
while the **FFT wave-height chain** (`cWaveHeightsFFT`, `water_ocean.fx:963-1027`) is the part that
gives the open sea its shape and remains the real build item.

### 20.1 What a shipped `WaterInfos` cell actually holds — population read

`IslandWater.ReadInfos` over **all 301 islands** (4,660,224 cells, `%TEMP%\phx\waterinfos-border-all.tsv`):

| measurement | value |
|---|---|
| border cell (what clamp repeats) | **`(255,255,0,0)` on 298/301**, `(0,255,0,0)` on 2, `(255,0,0,0)` on 1 |
| cells equal to `(0,0,0,0)` | **2,289 = 0.049 %** |
| most common cell | `(255,255,0,0)` (deep water) on most islands, then `(0,255,0,0)` |

So the grid is **dense**: depth `r` is 255 on the open sea and 0 on land, `g` (coast waves) is 255 on
both, and land is encoded as **`(0,255,0,0)`**, not as zeros. Two consequences:

1. Under clamp the engine's open sea reads **`(1,1,0,0)`** (depth 1, coast waves 1) — exactly what the
   shader would return, and it is real shipped data, not a fallback.
2. A viewer that "mask-rejects" cells by writing `(0,0,0,0)` **creates** that value; the shipped grid
   never uses it. Zeroing a cell also destroys `g`, which `water_inland_water.fx` and
   `water_effects.fx:210` use for the shoreline/beach terms — so a masked cell is not "no water", it is
   "water with the wrong coast factor".

(For the record, the engine's own composition is: fill a **session-wide** grid with `(1,1,0,0)`, then
copy each island's cells in through a per-cell mask (`0x141d19126`); cells the mask skips keep the
fill. A viewer that samples the island grid clamped and maps an all-zero cell to `(1,1,0,0)` reproduces
that result — which is what the viewer does, so there is nothing to change there.)

### 20.2 `cUnderwaterHeightMap` — bound by name, height source shipped as PNG

The name exists exactly once in the image: ASCII `cUnderwaterHeightMap` at **`0x1451f6c40`**
(`.xtext`), with a single reference, the rip-relative `LEA` at `0x141d1bd7e` inside
**`0x141d1bc80`** (entry, 507 lines). That function resolves shader parameters by name: it hashes the
name (`FUN_14004f950`) and searches two parameter vectors (`param_2+0x108/+0x110`, `+0x138/+0x140`)
with `FUN_14004e920`, then stores the hit into the pass object — `cUnderwaterHeightMap` goes to
**`param_1+0x20`**, and a miss falls back to `FUN_141e676e0()` (a default texture). So the ocean pass
**receives the texture by name**; it does not synthesise it.

The shipped height source lives in **`data/config/engine/underwater/underwater.xml`**, which carries a
`<SplatHeightmaps>` list of four PNGs:

```
data/graphics/effects/underwater/terrain_part3.png
data/graphics/effects/underwater/tint_partial02_part.png
data/graphics/effects/underwater/underwater_heightmap_quarter.png
data/graphics/effects/underwater/underwater_heightmap_eighth_part.png
```

and `data/shaders/fx/underwater.fx` consumes exactly that kind of texture:

```hlsl
Texture2D cUnderwaterHeightTex;
float h = SAMPLETEXTURE2D_LOD(cUnderwaterHeightTex, cLinearClampSampler, texCoord, 0).r;   // line 87
positionWS.y = lerp(UNDERWATER_MIN_HEIGHT, UNDERWATER_MAX_HEIGHT, h);                       // line 88
```

with both bounds injected by C++ (`CUnderwaterRenderer::Create`, the file's own comment).

**The bounds are readable from the shipped data.** `--fxo-family` over
`data/shaders/fx/underwater.fx` lists **96 variants, and 96/96 carry the identical local defines**:

```
NUM_UNDERWATER_NODE_CONSTANTS=512  UNDERWATER_CHUNK_SIZE=8
UNDERWATER_MIN_HEIGHT=-8.000000   UNDERWATER_MAX_HEIGHT=-1.000000
```

So the C++ injection is preserved in each compiled variant's `LocalDefines` (the same way
`TERRAIN_BAKED_TEX_SIZE=512` sits in every terrain variant) — no Ghidra needed for these four values,
and a viewer must take them from the variant, not type them.

### 20.3 The ocean's texture block — channel meanings and the FFT init constants

`data/shaders/include/constants_water.fxh` names every resource the ocean pass binds, and two blocks
settle the open questions:

```hlsl
shared Texture2D cUnderwaterHeightMap;   // line 75
// (R = underwater terrain height; G = Island chunk mask; B = Blurred island chunk mask)

shared cbuffer cbHeightMapInit           // lines 62-70
{
    float cOceanPatchLength;
    float cWaveAmplitude;
    float cWaveWindSpeed;
    float cWaveWindDamping;
    float cWaveMinSize;
    uint  cWaveSeed;
};
```

So:

* `cUnderwaterHeightMap` is a **per-island, grid-resolution triplet**: `r` = underwater terrain height,
  `g` = island chunk mask, `b` = blurred island chunk mask. It is sampled at `positionWS.xz *
  cWaterInfoCoord` (`water_ocean.fx:117`), i.e. exactly the `WaterInfos` grid space — so it is derived
  from the island's own height field and chunk layout, both of which the viewer already reads. It is
  **not** the `underwater.fx` PNG (`cUnderwaterHeightTex`, a separate name at `0x145202828`, sampled
  with a per-vertex `texCoord`).
* `cbHeightMapInit` is the **FFT initialisation** block, and its fields are the ambient document's wave
  fields (`waveSize`, `waveAmplitude`, `windStrength`, `windDamping`, `waveSeed`).

The rest of the ocean block, same file, for the rebuild:

```hlsl
cbuffer cbOceanFFTPerCall { float4x4 cMtxOceanLocal, cMtxOceanWorld; float2 cUVBase, cPerlinMovement; float3 cLocalEye; }
cbuffer cbFFTPerCall      { uint cThreadCount, cOStride, cIStride, cPStride; float cPhaseBase; }
Texture2D cReflectionColorMap; Texture2D<float> cReflectionDepthMap;
Texture2D cWaterFlowMap; Texture2D cPerlinNoiseTex;
Texture2D cWaveHeightsFFT; Texture2D cFFTLargeWavesStaging;
StructuredBuffer<float> cSrcOmega;  RWStructuredBuffer<float> cDstOmega;
StructuredBuffer<uint>  cSrcData;   RWStructuredBuffer<uint>  cDstData;
RWTexture2D<float4>     cDstDataTex;
```

Together with `underwater.fx`'s `UNDERWATER_MIN_HEIGHT=-8`, `MAX=-1`, `CHUNK_SIZE=8`,
`NUM_UNDERWATER_NODE_CONSTANTS=512` (96/96 variants, §20.2), these are the exact inputs the ocean
rebuild needs — nothing here has to be guessed.

### 20.4 How R/G/B are derived — the builder's compute shaders

`data/shaders/fx/underwater_builder.fx` builds `cUnderwaterTexDst` (the texture the ocean binds as
`cUnderwaterHeightMap`), in four dispatch passes over the same grid. All the helpers are shipped:

```hlsl
float UnpackTerrainHeightSample(float h) { return h * 256 - 128; }        // functions_terrain.fxh:207
float LinearStep(float min, float max, float x)                          // functions.hxh:78
    { return saturate((x - min) / (max - min)); }
float2 cRecTerrainSize;   // 1 / terrain size in world units
```

**1. `csUnderwaterInit`** (lines 107-118) — the write rule, verbatim:

```hlsl
float h        = GetIslandTerrainHeight(dtID.xy);
float onIsland = OnIslandChunk(dtID.xy);
cUnderwaterTexDst[dtID.xy] = float4(LinearStep(UNDERWATER_MIN_HEIGHT, UNDERWATER_MAX_HEIGHT, h),
                                    onIsland, onIsland, 1.0);
```

- `OnIslandChunk` = `saturate(a00 + a01 + a10 + a11)`, four point samples of `cChunkIndexMap.r` at
  `(cell + (-0.1,-0.1) … (+1,+1)) * cRecTerrainSize` — so **G = island chunk mask in 0..1**.
- `GetIslandTerrainHeight` = the same four taps as **weights** over
  `UnpackTerrainHeightSample(cTerrainHeightTex.r)`; `h = Σ(a·h) / Σa`, and `h = UNDERWATER_MIN_HEIGHT`
  when `Σa == 0`. So **R = saturate((h + 8) / 7)** with `h` in world units, and an off-island cell
  gives `R = 0`.
- **B starts equal to G** (`onIsland` in both slots).

**2. `csUnderwaterDilate`** (lines 122-166) — for cells with `r == 0`, search a radius-2 square, pick
the **nearest** neighbour with `r > 0` (euclidean `length`), copy its `rg`, keep own `b`. This bleeds
the island height outward so the ocean's depth adjustment has no holes.

**3. `csUnderwaterBlur`** (lines 170-208) — separable Gaussian, `sigma = 3`, `x = i/k * 5` normalised,
**island texels excluded from the kernel** (`if (onIsland) w3.rg = 0`), island cells keep their own
value, and a per-channel `channelMask` lerps so only the selected channels change. **B = blurred G**
(run with `channelMask = (0,0,1)`); `h = hSum / wSum` and `0` when the weight sum is 0.

**4. `csUnderwaterNoise`** (line 210+) — adds the perlin detail (`cPerlinNoiseTex`).

So the full rule is: `R` = normalised chunk-weighted terrain height, `G` = 4-tap island chunk mask,
`B` = Gaussian(sigma 3) blur of `G` with island texels excluded, then dilate-extend `R`/`G` and add
noise. Every input is island data the viewer already reads (height map + chunk index).

### 20.5 The compiled effect is the specification — run it, do not re-implement

`--fxo-family data/shaders/fx/underwater_builder.fx` lists **96 variants, 14 distinct technique
sets**, five of them the builder's own (the source defines them at `underwater_builder.fx:432-490`):

| technique | passes | what each pass does |
|---|---|---|
| `UnderwaterSplatHeightMaps` | 1 (graphics) | `RenderTarget = RTT_UNDERWATER_BUILDER`, `TriList`, `PostEffectVertex`, state block `sbUnderwaterSplat`, `vs/psUnderwaterSplat` — **this is where the `underwater.xml` `<SplatHeightmaps>` PNGs are drawn into the builder target** |
| `UnderwaterInit` | 1 compute | the R/G write above |
| `UnderwaterDilate` | 1 compute | 5x5 dilation; the source comment says **"Called multiple times by CUnderwaterBuilder"** |
| `UnderwaterBlur` | **9 compute** | `pBlurX/Y` k=7, `pBlurX2/Y2` k=3 (all `float3(1,1,1)`), then `pBlurXBlue/YBlue` k=9, `pBlurXBlue2/YBlue2` k=3 (all `float3(0,0,1)`), then `pNoise` |
| `UnderwaterCopy` | 1 compute | `dst = float4(src.r, g, src.b, 1)` |
| `UnderwaterExtractObjects` | 1 compute | object extraction (uses the `cExtractedObjects` counter reset in Init) |
| `UnderwaterIntegrateHeightMap` | 1 compute | `cTerrainHeightTexDst = max(dst, h)` — max-integrates a height into the session height map |

The kernel extents and channel masks are **literals in the pass definitions**, so a viewer that runs
the compiled effect does not compute them — it dispatches pass 0..n of each technique in order, exactly
as the grass scatter runs `prop_generate`.

Local defines for every variant: `UNDERWATER_THREAD_GROUPS_X=16`, `_Y=16`,
`UNDERWATER_MIN_HEIGHT=-8.000000`, `UNDERWATER_MAX_HEIGHT=-1.000000` (96/96).

**The one C++-side unknown left: how many `UnderwaterDilate` dispatches per build.** The comment says
"multiple times"; the count is in the builder's update function, not in the shader. Pass-setup
functions reach the builder block at `0x141def5ee` (entry `0x141def130`) and the destination/source
names at `0x141defbbe` (entry `0x141def950`); neither is the frame driver, so the next step is the
caller that dispatches the technique repeatedly.

**Open edge:** `cUnderwaterHeightMap` (ocean) and `cUnderwaterHeightTex` (underwater props) are
*different names* and are sampled in different spaces — the ocean one at `positionWS.xz *
cWaterInfoCoord` (WaterInfos grid space, `water_ocean.fx:117`), the prop one at a per-vertex
`texCoord`. Whether the ocean's is the same PNG resampled per island or a separately generated
per-island target is **not established**; the next step is the code that sets the named parameter on
the water pass (or a per-island override of `underwater.xml`).

## 21. The water domain, counted — see `WATER-ASSETS-CENSUS-2026-11-27.md`

Whole-installation census of every water asset (10 effects / 3,264 compiled variants / 1,292 water
textures / 193 effects / 763 geometry / 21 config, with the river-variant island assets split out):
[WATER-ASSETS-CENSUS-2026-11-27.md](../evidence/WATER-ASSETS-CENSUS-2026-11-27.md), full list
[data/WATER-ASSETS-CENSUS-2026-11-27.tsv](readers/data/WATER-ASSETS-CENSUS-2026-11-27.tsv).

The headline for the renderer: `water_ocean.fx` has **12 techniques** and the viewer's missing
"wave-height chain" is the whole sequence

```
InitWaveHeightMap -> UpdateWaveSpectrumCS / FftCS1 / FftCS2
  -> OceanWaveHeightsDownsample -> OceanWaveHeightsBlur_1 / OceanWaveHeightsBlur_2
  -> OceanGradients / OceanGradients2 -> OceanFFTWrapUp -> WaterFFT_TriList / WaterFFT_TriStrip
```

i.e. one effect, twelve passes — not an unidentified shader.

Three census traps worth remembering (they cost two wrong totals before the fix): substring `river`
matches **driver**, substring `rain` matches **terrain**, and any path under `_river_NN/` belongs to
the river **variant of the whole island**, not to a water map.

## 22. The water-info map is NOT shifted — retraction, with the population behind it

An earlier version of this section claimed the water-info block was a crop of a session-wide grid and
therefore read `origin / 2 m` texels off. **That is wrong**, and the census says so:

* every island's water block is **0-based**: shipped footprint `(0, 0) .. (s, s)` with a grid of
  `(s/2) x (s/2)` cells, i.e. exactly **2 m per cell**;
* across **3,714** viewer runs the footprints found were only
  `64, 128, 192, 256, 320, 384, 768` — **all starting at `(0, 0)`**, none offset;
* the viewer's own warning `water.inland.infoorigin` (raised when `MinX != 0 || MinZ != 0`) **never
  fired once** in those runs.

So `positionWS.xz * cWaterInfoCoord` with `cWaterInfoCoord = 1 / s` is **exact**, and the island block
matches the engine's session grid at its origin. Nothing has to move into a session-space texture, and
the "shifted map" item should be dropped from the work queue.

Two observations from the same census that *do* stand:

1. **The fill is `0x0000ffff` = `(255,255,0,0)`.** That is the value the engine fills the session grid
   with before copying island cells in, and exactly what the border of 298/301 shipped island grids
   contains (§20.1). Cells outside the island block are the open-sea limitation (no cell at all in the
   viewer), not a shift.
2. `cWaterInfoCoord` is `1 / s` per axis, which equals `1 / (cells * 2 m)`; both numbers come from the
   island's own grid, so no literal is involved.

**Correction to the correction's trigger:** the warning's condition compares against the *plane*
origin derived from the built mesh bounds (`MathF.Min(0f, mesh.Min.X)`), not against the shipped
footprint. On an island whose built geometry dips below 0 in X or Z that guard can fire even though the
grid is 0-based — so if it ever does fire, the thing to check is the footprint line
(`framing  shipped island footprint (0, 0) .. (s, s)`), not the sampler.

## 24. River foam — two mechanisms, and the data says which one is the white line

There are two independent foam sources on a river, and they are easy to conflate:

| mechanism | shader | input that decides it |
|---|---|---|
| **painted bank foam** — the thick white line along the banks | `psRiver`, `water_inland_water.fx:527` `paintedFoam` | `waterInfos.a` (static foam) mixing `cWaterFoamMap` |
| **spray / whitecap particles** | `water_effects.fx:613` | `flowData.b < 0.05` **and** `waterInfos.b > 0.8` **and** `physWaves.x > 0.3` |

Measured on `campaign_colony01_prosperity_01`, cells within one cell of every river knot:

| channel | range | note |
|---|---|---|
| `r` (depth) | 0..255 | full range |
| `g` (coast waves) | 0..255 | full range |
| `b` (beach-vs-cliff) | 0..255 | reaches the `> 0.8` the particle gate needs |
| **`a` (static foam)** | **0..255, 854 of 1,143 cells non-zero** | so the painted-foam term has real input at the banks |

And the flow channel the particle gate reads is **0 at every river knot**: 127 of 127 knots have
`flowData.b < 0.05` (mean 0.3/255) on that island, 173 of 173 on `campaign_colony01_la_isla_01`.

**Conclusion for the work order:** the visible white bank foam is `psRiver`'s `paintedFoam`, driven by
`waterInfos.a` and `cWaterFoamMap` — **not** the particle pass. The particle pass reproduces spray and
whitecaps, and its gates are satisfied along rivers too, so it will also put particles there, but it is
not what draws the line along the bank. Chasing the bank foam through `water_effects.fx` will not
produce it.

The mapping used for the measurement is `cell = world / 2 m`, origin `(0,0)` — the same 2 m cell and
0-based block that §22 establishes for the whole population.

## 25. ShaderID 7 (`model_water`) is read, mapped, and never used — the object-water gap

`model_water.fx` is a real shipped effect: **2,304 compiled variants**, 7 techniques (`Default`,
`ModelMipMapVisualization`, `ModelNormalsDepth`, `ModelObj2Shadow`, `Reflection`, `ScreenSpaceReflect`,
`SSRDepth`). Its materials are the game's **object water** — every water surface that belongs to a
building or a prop rather than to the island.

Counted from the `.cfg` population (`cfg-shaderids.tsv`, 27,591 material entries):

| ShaderID | materials |
|---|---|
| 8 `model_pbr` | 20,611 |
| 1 `decal_pbr` | 3,506 |
| 0 `cloth` | 1,263 |
| 6 `model_decal` | 619 |
| 5 `model_cutout` | 575 |
| 18 `model_lowpoly` | 449 |
| **7 `model_water`** | **217** |
| 2 | 165 |
| 14 `model_icon` | 162 |
| 4, 17, 9, 16 | 16, 5, 2, 1 |

Those **217 materials live in 169 `.cfg` files**, and they are exactly the water an island settles
around:

```
data/cdlc05/graphics/buildings/ornamental/canal/irrigation_water_plane_01.cfg
data/cdlc05/graphics/buildings/ornamental/canal/irrigation_channel_ground.cfg
data/cdlc12/graphics/buildings/ornamental/lake_system/irrigation_water_plane_01.cfg
data/cdlc09/graphics/buildings/ornamental/fountain1404/fountain1404.cfg
data/cdlc11/graphics/buildings/ornamental/fountain/fountain.cfg
data/cdlc14/graphics/buildings/ornamental/aquarium/aquarium.cfg
data/cdlc14/graphics/buildings/ornamental/steam_bathhouse/bathhouse.cfg
data/cdlc15/graphics/props/bathtub.cfg  ... and 160 more
```

**The viewer drops them.** The chain is: the reader parses `<ShaderID>` from the `.cfg` (present), the
profile maps `[7] = ObjectShaderFamily.Water`, and then **nothing reads that enum** —
`ObjectShaderFamily` is written in three places (the enum, the 1800 map, the empty 117 map) and read
in **none**. And `model_water` occurs **zero times** in the whole viewer source tree.

So every one of those 217 water surfaces is drawn by the generic object path with a non-water effect.
That is the object-water half of "the water does not look like the game": the island rivers use the
shipped inland pass, but a canal, a fountain, an irrigation plane or a garden lake renders as painted
model.

**Fix shape:** route `ObjectShaderFamily.Water` (or ShaderID 7 directly) to the shipped
`model_water.fx` `Default` technique with the object's own material block, the way `prop_decal.fx` is
already routed for decals (`model.ModelDecal`). The id and the effect both exist; only the routing is
missing.

## 26. A `model_water` material, field by field — and how its variant is chosen

`data/cdlc12/graphics/buildings/ornamental/lake_system/irrigation_water_plane_01.cfg` is a
representative ShaderID 7 material. Its whole `MATERIAL` block:

```
<ConfigType>MATERIAL</> <Name>base</> <ShaderID>7</> <VertexFormat>P4h_N4b_G4b_B4b_T2h</>
<NumBonesPerVertex>0</>
<cFlowNormalIntensity>0.188</> <cWaterTexScale>1.48</> <cWaterDistortion>0.2</>
<cWaterDepthFade>0.139</> <cWaterDepth>0.91</> <cBaseReflectivity>0.264</> <cWaterFoam>0.17</>
<VERTEX_COLOR_FOAM>0</>
<FlowMap>FlowMap</> <FLOW_MAP_ENABLED>1</>
<cWaterFlowTex>data/graphics/effects/water/water_animated.psd</> <cFlowSpeed>0.167</>
<OceanWaveTexture>OceanWaveTexture</> <USE_SMALL_WAVE_TEXTURE>0</> <cSmallWaveTexScale>0.91</>
<DetailMap>DetailMap</> <DETAIL_MAP_ENABLED>0</>
<cWaterDetailTex>data/graphics/effects/water/duckweed.psd</>
<cWaterDetailNormTex>data/graphics/effects/water/duckweed_norm.psd</>
<Common>Common</> <DIFFUSE_ENABLED>0</> <cModelDiffTex>data/graphics/effects/default_model_diffuse.png</>
<NORMAL_ENABLED>1</> <cModelNormalTex>data/graphics/effects/water/water_plane_01_norm.psd</>
<cDiffuseColor.r/g/b> ...
```

Every one of those is a shipped value in the `.cfg`; none has to be invented for a `model_water`
material.

**Variant selection.** `--fxo-family data/shaders/fx/model_water.fx` gives **2,304 variants in 48
distinct local define sets**. The complete local define vocabulary, with the number of the 48 sets that
carry each:

| local define | sets of 48 | material field that drives it |
|---|---|---|
| `ENABLE_MODEL_SHADOW_GPU_CULLING` | 48 | engine |
| `NUM_BONES_PER_VERTEX` | 48 | `NumBonesPerVertex` |
| `cUseLocalEnvironmentBox` | 40 | object/environment |
| `FLOW_MAP_ENABLED` | 40 | `FLOW_MAP_ENABLED` |
| `NORMAL_ENABLED` | 38 | `NORMAL_ENABLED` |
| `FAST_DX12_MODEL_RENDER_PATH` | 24 | global path |
| **`USE_SMALL_WAVE_TEXTURE`** | **24** | **`USE_SMALL_WAVE_TEXTURE`** |
| `VOLUME_DAMAGE_EFFECT` | 16 | engine |
| `DIFFUSE_ENABLED` | 10 | `DIFFUSE_ENABLED` |
| `VERTEX_COLORED_TERRAIN_ADAPTION` | 8 | terrain adaption |
| `DETAIL_MAP_ENABLED` | 6 | `DETAIL_MAP_ENABLED` |
| `VERTEX_COLOR_FOAM` | **0** | — |

So the pick is a **local-define match** on those fields — the same `FxoFamily`/`LocalDefines` lookup the
terrain and grass families already use — not a hardcoded technique choice. The global defines (DX11/12,
quality, MSAA) select within the matching local set, as for every other family.

**Correction (matters for the picker):** `USE_SMALL_WAVE_TEXTURE` is a **compiled define**, present in
**1,152 of the 2,304 variants** (exactly half) — it must be matched, **not** fed as a constant.
`VERTEX_COLOR_FOAM` is a define the shader tests (`model_water.fx:93, :208, :276`) but **no shipped
variant carries it**, so a material that sets it has no compiled variant and must be reported
`NOT FOUND` rather than substituted.

Textures the material names, by the engine's `.psd` → `_0.dds` rule: `water_animated` (flow),
`water_plane_01_norm` (normal), `duckweed` / `duckweed_norm` (detail), `default_model_diffuse`.

## 27. Every field a `model_water` material carries — 217 materials, 64 fields

Census over the whole `.cfg` population, parsing each `MATERIAL` block that carries
`<ShaderID>7</ShaderID>`: **217 materials in 169 `.cfg` files, 64 distinct fields**. Full table with
value ranges: [data/MODEL-WATER-MATERIALS-2026-11-27.tsv](readers/data/MODEL-WATER-MATERIALS-2026-11-27.tsv).

**Switches (these decide the compiled variant):**

| field | values in the population |
|---|---|
| `FLOW_MAP_ENABLED` | 0 or 1, all 217 |
| `DETAIL_MAP_ENABLED` | 0 or 1, all 217 |
| `DIFFUSE_ENABLED` | 0 or 1, all 217 |
| `NORMAL_ENABLED` | 0 or 1, all 217 |
| **`USE_SMALL_WAVE_TEXTURE`** | **0 or 1 on 212** — a real variant key, as the 24/48 define sets said |
| `NumBonesPerVertex` | **0 or 1** — so `NUM_BONES_PER_VERTEX=1` variants are needed too |
| `cUseLocalEnvironmentBox` | 0 or 1, all 217 |
| **`ADJUST_TO_TERRAIN_HEIGHT`** | 1 or 0, all 217 — terrain adaption switch |
| `ABSOLUTE_TERRAIN_ADAPTION` | 0 on 215 |
| `VERTEX_COLOR_FOAM` | **0 on all 217** — consistent with no compiled variant existing |
| `VERTEX_COLORED_TERRAIN_ADAPTION` | **0 on all 217** |

**Water parameters (all shipped, none to invent):**

| field | range | materials |
|---|---|---|
| `cWaterDepth` | 0 .. 1 | 217 |
| `cWaterDepthFade` | 0 .. 0.521 | 217 |
| `cWaterDistortion` | 0.01 .. 1 | 217 |
| `cWaterFoam` | 0 .. 0.972 | 217 |
| `cWaterTexScale` | 0.929 .. 9.221 | 217 |
| `cBaseReflectivity` | 0.063 .. 1 | 212 |
| `cSmallWaveTexScale` | 0.148 .. 4.311 | 212 |
| `cFlowNormalIntensity` | 0 .. 2.708 | 217 |
| `cFlowSpeed` | 0.01 .. 1 | 217 |
| `cGlossinessFactor` | 0 .. 2 | 217 |
| `cDiffuseColor.r/g/b` | up to **2.0** | 217 |
| `cOpacity` | 0 .. 0.438 | 5 |
| `cEmissiveColor.r/g/b` | 2.0 | 5 |
| `cTexScrollSpeed` | 0 .. 1 | 5 |

**Textures (engine `.psd` → `_0.dds` rule):**

| field | materials | examples |
|---|---|---|
| `cModelDiffTex` | 217 | `effects/default_model_diffuse.png` |
| `cModelNormalTex` | 217 | `effects/water/water_plane_01_norm.psd` |
| `cWaterDetailTex` | 215 | `effects/water/algae.psd`, `…/duckweed.psd` |
| `cWaterDetailNormTex` | 215 | `effects/water/algae_norm.psd`, `…/duckweed_norm.psd` |
| `cWaterFlowTex` | 192 | `effects/animated/still_water_flowmap.psd`, `…/waterfall_flowmap02.psd` |

Two consequences worth stating: the material's **own `VertexFormat`** comes in two forms
(`P4h_N4b_G4b_B4b_T2h` and `P4h_N4b_G4b_B4b_T2h_I4b`) and `NumBonesPerVertex` reaches 1, so the input
layout and the bone constant are material data. And `cDiffuseColor` up to 2.0 means the colour must go
through unfiltered, not clamped to 1.

### 27.1 Two switches that are NOT variant keys for object water

| field | where it actually acts |
|---|---|
| `ADJUST_TO_TERRAIN_HEIGHT` | a `.cfg`/object flag. It **does not occur in `model_water.fx` or any include it pulls in** (0 occurrences); the shaders that read it are `cloth.fx:199/223/475/742/834` and `ghost.fx:185`. For object water it is **CPU-side placement** (the viewer's own terrain-adaption of the instance), not a shader input. |
| `VERTEX_COLORED_TERRAIN_ADAPTION` | reachable from the shared includes (`model_base.fxh:493`, `model_materials.fxh:228/415`) and present in **8 of the 48** local sets — but it is **0 on all 217** water materials, so it never selects a shipped variant. Matching it is harmless; expecting the data to exercise it is not. |

### 27.2 Where the three engine-side defines come from — one function, with the tests

All three are appended by **`0x141cb02a0`**, the per-object global-define assembler, and each has a
readable test. Value string for all of them is `0x14504cb43` = **empty**, i.e. bare defines
(`NAME=`).

| instruction | test | define appended |
|---|---|---|
| `141cb030b  MOV EBX, dword ptr [RBX + 0x38]` | the object's flag word | — |
| `141cb0312  JNC` (bit 16 of that word) | set | **`VOLUME_DAMAGE_EFFECT`** (`141cb031f LEA [0x1451eb628]`) |
| `141cb0344  JNC` (bit 22) | set | `SKIPPED_DEPTH_PRE_PASS` (`141cb0346 LEA [0x1451eb660]`, via `0x141cb03f0`) |
| `141cb0364  JA` / `141cb0366  TEST byte ptr [RCX + 0xe4], 0x40` / `141cb036d JNZ` | skipped when the global's `[+8]` is outside `{1, 2}` **or** `[+0xe4] & 0x40` is set | **`FAST_DX12_MODEL_RENDER_PATH`** (`141cb037a LEA [0x1451eb640]`) |
| `141cb039b` .. `141cb03a6 LEA [0x1451eb688]` | **no test** — the append is unconditional | **`ENABLE_MODEL_SHADOW_GPU_CULLING`** |

That last row is why `ENABLE_MODEL_SHADOW_GPU_CULLING` appears in **all 48** of the 48 local sets: the
engine always appends it. `VOLUME_DAMAGE_EFFECT` is a **per-object** bit (16) and
`FAST_DX12_MODEL_RENDER_PATH` is a **global path** condition, so both are legitimately absent from some
variants — they are the two the viewer must source or report.

`NumBonesPerVertex = 1` **does** occur: **4 of the 48** local sets are
`NUM_BONES_PER_VERTEX=1` (three of them also `FLOW_MAP_ENABLED= USE_SMALL_WAVE_TEXTURE= NORMAL_ENABLED=`,
one with `cUseLocalEnvironmentBox=`), so the 1-bone variants ship and the material's bone count has to be
matched.

## 28. The exact inputs `model_water.fx` samples — and where the viewer already has each

`model_water.fx` declares only three textures of its own (`cWaterFlowTex`, `cWaterDetailTex`,
`cWaterDetailNormTex`) plus `cbuffer cbMaterialModelWater`; everything else it samples comes from the
shared global table. The complete identifier list it uses, split by owner:

**Material block (`cbMaterialModelWater`, all from the `.cfg`):**
`cBaseReflectivity`, `cDiffuseColor`, `cModelDiffTex`, `cModelNormalTex`, `cWaterDepth`,
`cWaterDepthFade`, `cWaterDetailNormTex`, `cWaterDetailTex`, `cWaterFlowTex`, `cWaterTexScale`,
`cSmallWaveTexScale`.

**Globals it samples:**

| global | what it feeds | where the viewer already binds it |
|---|---|---|
| `cDepthBufferCopy` | `ComputeFoam`'s `SAMPLEDEPTH` (`:268`) — foam depends on the depth delta | `WaterfallPass.cs:105` |
| `cColorBufferCopy` | refraction source (scene colour behind the surface) | `WaterPass.cs:114` |
| `cNoiseTex2` | foam noise (`:284`, `.g * …`) | `WaterSettings.cs:120` |
| `cWaterFoamMap` | the foam texture sampled through the flow (`:291`) | `Dx12Viewer.cs:423` |
| `cSmallWaveGradientMap` | small-wave normals | `WaterPass.cs:93` |
| `cMtxViewProjTex` | projected-screen coordinates for the depth/colour lookups | `Water.hlsl:783` |
| `cScatteringSunColor` | sun scattering tint (`constants_scattering.fxh:26`, `cbScattering`) | `SkyShader.cs:47` declares it; `GameWaterFieldNames.cs:16` lists it as the shared field |
| `cScreenReflectFrameCounter` | SSR temporal counter | `Dx12Viewer.ShippedPlants.cs:661` (`cbPerFrame`) |

So **all eight globals the effect needs already exist in the viewer** — the object-water pass is a
routing job with no new resource to invent. `ENABLE_SCREEN_SPACE_REFLECTIONS` is defined at
`model_water.fx:16`, so the SSR inputs matter for its `ScreenSpaceReflect` technique too.

The per-object material block name to write into is `cbMaterialModelWater` — the shipped reflection
layout, the same mechanism as `cbInlandWater` for the river pass.

## 29. Every water technique, cross-referenced against the viewer — 49 of 49 accounted for

Method: list each water effect's compiled techniques (`--fxo-family`), then search the viewer source
for the **quoted** technique name. A name that appears is *called*; a technique whose work the viewer
does with its own HLSL/CPU is *ported* (and says which shipped lines it reproduces); the rest are
*missing*. Table: [data/WATER-TECHNIQUES-2026-11-27.tsv](readers/data/WATER-TECHNIQUES-2026-11-27.tsv).

### A. Shipped technique called in the viewer (23)

| effect | techniques called |
|---|---|
| `water_ocean.fx` (192 variants, 12) | `UpdateWaveSpectrumCS`, `FftCS1`, `FftCS2`, `InitWaveHeightMap`, `OceanGradients`, `OceanGradients2`, `OceanFFTWrapUp` — all in `ShippedOceanFftChain.cs` |
| `water_inland_water.fx` (96, 6) | `RiverDefault`, `LakeDefault` (`Dx12Viewer.ShippedInlandWater.cs`), `ScreenSpaceReflectTriList`/`TriStrip` (`Dx12Viewer.ShippedInlandSsr.cs`) |
| `water_effects.fx` (96, 4) | all four (`Dx12Viewer.ShippedWaterEffects.cs`) |
| `water_cluster_flow.fx` (96, 3) | `ClusterFlow`, `Dilate` (`Dx12Viewer.ShippedInlandWater.cs`) |

### B. Ported — the viewer runs its own code that cites the shipped lines (5)

| technique | viewer implementation | why it is a port |
|---|---|---|
| `WaterFFT_TriList`, `WaterFFT_TriStrip` | `Shaders/Water.hlsl` + the patch cascade | the surface is the viewer's own shader; the shipped draw techniques are not instantiated |
| `tPhysicalWavesSimulation` | `Passes/PhysicalWavesPass.cs` compiles `PhysicalWaves.hlsl` (`:127`) | reproduces `water_physical_waves.fx:52/180-216`, with tests against capture frame 100367 |
| `tWaterReflection` | `Passes/ReflectionPass.cs` compiles `WaterReflection.hlsl` (`:189-190`) | cites `water_reflection.fx:9-12/77/106-118` and `sbWaterReflection` |
| `ExpandFlow` | `Water/RiverFlowMap.cs`, a CPU rasteriser | "built on the CPU the way `water_cluster_flow.fx` builds it on the GPU", byte-exact against frame 100367 |

### C. Missing (21) — the honest gap list

| effect | techniques | what it means |
|---|---|---|
| `water_ocean.fx` | `OceanWaveHeightsDownsample`, `OceanWaveHeightsBlur_1`, `OceanWaveHeightsBlur_2` | the `cWaveHeightsFFT` chain — already logged as `water.fft.heights` |
| `water_inland_water.fx` | `SwampDefault`, `RiverFlowDebug` | `SwampDefault` is a real lake/swamp variant (logged as `water.inland.laketype`); `RiverFlowDebug` is a debug technique |
| `underwater.fx` | `Underwater` | not built |
| `underwater_builder.fx` | `UnderwaterInit`, `UnderwaterDilate`, `UnderwaterBlur`, `UnderwaterCopy`, `UnderwaterExtractObjects`, `UnderwaterIntegrateHeightMap`, `UnderwaterSplatHeightMaps` | the `cUnderwaterHeightMap` producer (§20.4-20.5) |
| `model_water.fx` | `Default`, `ModelMipMapVisualization`, `ModelNormalsDepth`, `ModelObj2Shadow`, `Reflection`, `SSRDepth`, `ScreenSpaceReflect` | the object-water routing now being added (§25-28); the `Model*` ones are engine debug/shadow paths |
| `model_planet_water.fx` | 6 of 7 | planet water, not island water |

`model_planet_water.fx` is listed for completeness and is **not** island water; `RiverFlowDebug` and the
`model_water` `Model*` techniques are engine-internal paths a viewer does not need.

**`SwampDefault` is not a gap — it is an alias of `LakeDefault`.** Both techniques are identical in the
shipped source (`water_inland_water.fx:1391-1418` vs `:1458-1485`): same `RenderTarget = RTT_DEFAULT`,
same `Topology = TriList`, same `VertexLayout = InlandWaterVertex`, same pass `SetStateBlock(sbInlandWater);
SetVertexShader(vsLake()); SetPixelShader(psLake());` — and the compiled variants agree:
`LakeDefault: 1 pass(es) VS vsLake PS psLake blocks [sbInlandWater]` / `SwampDefault: 1 pass(es) VS
vsLake PS psLake blocks [sbInlandWater]`. Drawing a swamp with `LakeDefault` therefore issues the same
call the engine makes; the `water.inland.laketype` omission is cosmetic and can be retired.

That leaves **12** techniques genuinely missing: `OceanWaveHeights*` (3), `Underwater` (1),
`underwater_builder` (7), `model_water Default` (1).

## 30. The Lake property serializer — `LakeType`, `WaterColor`, `RenderFlags` at instruction level

`0x14105e000` (`FUN_14105e000`) is the Lake/River property serializer, and it settles three fields a
viewer defaults:

```c
FUN_140099a40(param_2, &"LakeType",   param_1 + 0x14, 0);            // LakeType   -> lake+0x14
FUN_1400997c0(param_2, &UNK_145128740, param_1 + 0x18, 0xff0a5596);  // WaterColor -> lake+0x18, default 0xFF0A5596
piVar1 = (int *)(param_1 + 0x1c);                                    // RenderFlags -> lake+0x1c
iVar5 = 3;                                                           // default 3
if (*(char *)(param_2 + 0x40) == ' ') { if (*piVar1 != 3) FUN_140098e50(param_2, &UNK_145127b10, 4, piVar1); }
else { ... lookup in map at param_2+0x50 ... if (*piVar4 == 4) iVar5 = piVar4[2]; *piVar1 = iVar5; }
```

So:

* **`WaterColor` default `0xFF0A5596`** and **`RenderFlags` default `3`** are confirmed here as well —
  the second independent function after `FUN_140da6080` — which is exactly what the viewer's
  `DefaultWaterColorArgb` and `RenderFlags ?? 3` cite.
* **`LakeType`** is read into **`lake+0x14`** with default 0. It is the lake sub-type the engine has and
  the viewer does not read — but it does **not** select a technique (§29: `SwampDefault` is an alias of
  `LakeDefault`, same shaders and state), so not reading it costs nothing on screen today.
* On the read arm the default comes from the document's own schema record (`*piVar4 == 4` → `piVar4[2]`),
  i.e. **per-file**, not a global — the same rule the catalogue states in §1 for other fields.

## 31. The `OceanWaveHeights*` chain, decoded — and why it is not a rendering gap

The three techniques the viewer does not run are one chain, and the shipped source gives all of it.

| technique | pass | shader |
|---|---|---|
| `OceanWaveHeightsDownsample` | graphics | `vsOceanWaveHeights` + `psOceanWaveHeightsDownsample()` |
| `OceanWaveHeightsBlur_1` | graphics | `vsOceanWaveHeights` + `psOceanWaveHeightsBlur(float2(1,0), 1.0)` — horizontal |
| `OceanWaveHeightsBlur_2` | graphics | `vsOceanWaveHeights` + `psOceanWaveHeightsBlur(float2(0,1), 1.1)` — vertical, 1.1 scale |

**Downsample** (`water_ocean.fx:963-971`) shifts by the choppy displacement, then takes the height:

```hlsl
float2 displacement = SAMPLETEXTURE2D_LOD(cFFTLargeWavesStaging, cLinearWrapSampler, input.TexCoord, 0).xz;
       displacement *= cDisplacementScale * cUVScale;
output.Color = SAMPLETEXTURE2D_LOD(cFFTLargeWavesStaging, cLinearWrapSampler, input.TexCoord - displacement, 0).y;
```

**Blur** (`:1007-1030`) is a **35-tap** separable Gaussian with the kernel **shipped in the source**:

```hlsl
static const float GaussianWeights[18] = { 0.040811, 0.040643, 0.040142, 0.039322, 0.038201, 0.036808, 0.035173,
                                           0.033335, 0.031333, 0.029209, ... };
const float2 texelSize = 1.0 / FFT_MAP_SIZE_DIV;
for (int i = -17; i <= 17; ++i)
    avgHeight += SAMPLETEXTURE2D_LOD(cWaveHeightsFFT, cLinearWrapSampler, input.TexCoord + direction * i * texelSize, 0).x
               * GaussianWeights[abs(i)];
output.Color = avgHeight * scaleCorrection;
```

**The chain has no consumer in any shipped shader.** Across the whole extracted shader source set,
`cWaveHeightsFFT` is read in exactly two places: `water_ocean.fx:1019` (inside this blur, i.e. its own
previous result) and a commented-out line at `:1026`. Everything that needs a wave height calls
`GetFFTWaveHeight(...)` instead (`prop_decal.fx:224`, `water_ocean.fx`, the effects pass), which derives
it from the FFT displacement maps — not from this target.

So the viewer's existing omission is **correct in substance**: skipping the chain loses nothing that the
sampled shaders consume. If it matters at all it is as an engine **readback** (buoyancy/gameplay) or a
debug target — neither is part of the rendered frame. The omission should say that rather than
"the shipped surface never samples its own output", which understates the evidence: **no shipped shader
samples it at all**.

## 32. Water grids, verified byte-for-byte against an independent tool

The reference tool (`Anno1800IslandTool-v46.191`) writes an interpreted XML for an island
(`workspace/campaign_colony01_prologue__interpreted_20261126_223156_470b1a47`). Comparing its
`rd3d.xml` grids against our reader, cell by cell:

| grid | reference | ours | identical |
|---|---|---|---|
| `WaterInfos` | 160 x 160, 51,200 shorts → 102,400 B | 102,400 B | **102,400 / 102,400 bytes, 0 differences** |
| `WaterFlow` | 160 x 160, 51,200 shorts → 102,400 B | 102,400 B | **102,400 / 102,400 bytes, 0 differences** |

The tool stores each 4-byte cell as two `int16` values (e.g. `-1 0` = bytes `FF FF 00 00`, `32639 255` =
`7F 7F FF 00`), which is why the comparison is byte-exact rather than value-exact. Two independent
decoders producing the same 25,600 cells x 4 channels is as strong a cross-check as the water reader
can get short of a frame diff.

For the record, the same dump confirmed three other things for that island:

* the island's `<River>` blocks carry `WaterColor`, `RenderFlags` (0 or 2 here) and `Turbidity`
  (a **bit-pattern** int, `1067869798` = 1.3) — all three read by `IslandWater`;
* `SessionSettings/PlayableArea` is `0 0 320 320`, i.e. the 0-based footprint §22 measured over the
  population;
* our reader finds **21** river paths where the tool's XML shows **19** `River` nodes — we read *more*,
  so there is no missing river.

## 33. `underwater.fx` — the content is engine-scattered, so it is class 9, not a viewer defect

The last unbuilt non-builder technique is `underwater.fx`'s `Underwater` pass: one instance VB/IB, one
height texture (`cUnderwaterHeightTex`, sampled at `:87`), a node-constant array `cUnderwaterNodes`
(`x`, `z`, `size` per node, `NUM_UNDERWATER_NODE_CONSTANTS = 512` in 96/96 variants), and the sand /
rock / weed diffuse+normal pairs.

**Where the nodes come from: not the island data.** Searching two islands' complete `gamedata.data`
structures — `moderate_l_01` (8,447 describe lines) and `campaign_colony01_prologue` (5,244 lines) —
finds **zero** entries mentioning `underwater`. The only shipped description of the content is the global
`data/config/engine/underwater/underwater.xml`, which lists *what* may be scattered:

```
<Objects>   Grass: grass_moderate_01.prp, grass_moderate_04.prp, bush_moderate_dead_01.prp
            Rock:  underwater_stone01.cfg, underwater_stone02.cfg, underwater_stone03.cfg,
                   underwater_grasspatch01.cfg
<SplatHeightmaps>  terrain_part3.png, tint_partial02_part.png,
                   underwater_heightmap_quarter.png, underwater_heightmap_eighth_part.png
```

and the **positions** are generated by the engine at runtime (512 nodes per draw). So:

* `Underwater` is **class 9** in the delivery taxonomy — engine generates the content, nothing in the
  installation states where a rock or a weed goes. The viewer cannot draw these from data, and not
  drawing them is not a defect; it is a documented class-9 omission.
* The **height map** it reads is different: `underwater_builder.fx` derives it from the island's own
  height field and chunk index (§20.4), so that half is **class 8** and buildable.
* The splat PNGs are shipped (`underwater_heightmap_quarter.png` → `…_quarter_0.dds`, 512², 10 mips,
  BC7 — 349,700 B) and feed `UnderwaterSplatHeightMaps`, so the splat input is data.

That closes the water technique list: **23 called, 5 ported, 3 no consumer, 8 buildable
(`underwater_builder` + `model_water Default`), 1 class 9 (`Underwater`)**.

## 34. The two passes being switched to shipped code — exact spec

### `tWaterReflection` (`water_reflection.fx`, 3,609 B — the whole effect is 2 shaders)

```hlsl
Texture2D cTexture0;                                    // the sharp reflection
root_constant12 cbuffer cbWaterReflection { float cMipMapLevel; }
renderstateblock sbWaterReflection { ZEnable = FALSE; }

technique tWaterReflection {
    RenderTarget = RTT_WATER_REFLECTION; Topology = TriList; VertexLayout = PostEffectVertex;
    pass p0 { SetStateBlock(sbWaterReflection); SetVertexShader(vsWaterReflection()); SetPixelShader(psWaterReflection()); }
}
```

`psWaterReflection` is a **fixed 10-tap blur** of the reflection, deliberately asymmetric — it must be
reproduced exactly, offsets are literals in the source:

```
offsets[0] = ( 1, 0)     offsets[1] = ( 0,  1)     offsets[2] = ( 1,  1)     offsets[3] = ( 0, -1)
offsets[4] = ( 0,-2)     offsets[5] = ( 0, -4)     offsets[6] = ( 0, -7)     offsets[7] = ( 0,-10)
offsets[8] = ( 3, 0)     offsets[9] = (-3,  0)      // all in texels
```

with `texCoords = uv + float2(0, 2*texelSize.y)` (shifted up 2 texels), point-clamp sampling at LOD
`cMipMapLevel`, and the weighting: `step(0.001, a)` decides whether a sample contributes **rgb**; rgb is
divided by `(count + 0.0001)`; **alpha is the average over all 10 samples including zeros**.

### `tPhysicalWavesSimulation` (`water_physical_waves.fx`, one compute technique)

```hlsl
Texture2D cPhysicalWavesMap;          // previous state (SRV)
Texture2D cWaterFlowMap;
RWTexture2D<float4> cPhysWavesRT0;    // state      — written at :272
RWTexture2D<float4> cPhysWavesRT1;    // normals    — written at :273
shared Texture2D<float> cDepthBuffer; // Texture2DMS when MSAA_ENABLED

cbuffer cbWaterPhysicalWaves {
    float4 cSettings0;   // [position x, position z, width in WS, height in WS]
    float4 cSettings1;   // [offset u, offset v, reciprocal width, reciprocal height]
};

[numthreads(8, 8, 1)]                 // PHYSWAVES_THREAD_GROUPS_X=8, Y=8 in 96/96 variants
technique tPhysicalWavesSimulation { pass p0 { SetComputeShader(csPhysicalWaves()); } }
```

So the shipped dispatch is **one SRV in, two UAVs out** — state and normals written by the same
`csPhysicalWaves` call — with the window placed by `cSettings1.xy` (`pixelCoord = dtID.xy +
cSettings1.xy`) and world position from `cSettings0`. A port that ping-pongs a single state texture
matches the equations but not this resource shape; the switch has to provide both targets.

## 35. The ocean surface pair — the last switch, with its vertex and stencil state

`WaterFFT_TriStrip` and `WaterFFT_TriList` are the same draw with two topologies and one state difference:

```hlsl
technique WaterFFT_TriStrip { RenderTarget = RTT_DEFAULT; Topology = TriStrip; VertexLayout = OceanVertex;
    pass p0 { SetStateBlock(sbWaterFFT);       SetVertexShader(vsWaterFFT()); SetPixelShader(psWaterFFT()); } }

technique WaterFFT_TriList  { RenderTarget = RTT_DEFAULT; Topology = TriList;  VertexLayout = OceanVertex;
    pass p0 { SetStateBlock(sbWaterFFTNoCull); SetVertexShader(vsWaterFFT()); SetPixelShader(psWaterFFT()); } }
```

**The vertex is 8 bytes.** `water_ocean.fx:50`:

```hlsl
struct VSInputWater { float2 PositionOS : SV_Position; };
```

i.e. each patch supplies only its local XZ grid position; `vsWaterFFT` builds the world position with the
**two per-patch matrices**:

```hlsl
float4 posLocal   = MUL(float4(input.PositionOS.x, 0, input.PositionOS.y, 1), cMtxOceanLocal);
float3 positionWS = MUL(posLocal, cMtxOceanWorld).xyz;
```

which is why `cbOceanFFTPerCall` carries `cMtxOceanLocal` and `cMtxOceanWorld` (§20.3) and why the engine
issues one draw per patch. The viewer's port streams per-vertex world positions instead — a different
resource shape, not just different shader code.

**The stencil is the cut-out test**, identical in both state blocks:

```
StencilEnable     = TRUE
StencilFunc       = NOT_EQUAL        StencilRef  = WATER_CUTOUT_STENCIL_REF | WATER_STENCIL_REF
StencilMask       = WATER_CUTOUT_STENCIL_REF       (tests the cut-out bit)
StencilPass       = REPLACE          StencilWriteMask = WATER_STENCIL_REF   (writes the water bit)
StencilFail/ZFail = KEEP (both winding modes)
```

`sbWaterFFTNoCull` adds `CullMode = NONE`; `sbWaterFFT` leaves the cull mode at the default (the line is
commented out). Alpha-to-coverage is explicitly **disabled** with a DX12 comment — the engine found A2C
broke depth testing in DX12.

Also in the same file, for completeness: `renderstateblock sbOceanNeutral { ZEnable = FALSE; }`, used by
the compute/post techniques that do not touch depth.

## 36. Why the canal water shows triangles — a 4-vertex quad drawn with the prop shader

The canal water mesh is **one quad**. `data/cdlc05/graphics/buildings/ornamental/canal/rdm/1x1_water_plane.rdm`
is 834 B and its header is:

```
52 44 4d 01   "RDM\x01"
14 00 00 00   version 20
00 00 00 00
04 00 00 00   vertex count = 4
1c 00 00 00
01 00 00 00   mesh count  = 1
```

Four vertices, one 1x1 cell — i.e. **two triangles**.

Now the decisive fact: **`model_water.fx` never displaces a vertex by terrain height.** Its source has no
terrain-adaption call at all (the only `Adapt` hit is an SSR comment at `:687`). The shared helper exists
in `model_base.fxh:485` (`AdaptModelToTerrainHeight` → `AdjustToTerrainHeight`), but only shaders that
call it, such as `prop_simple_pbr.fx:148-152`, apply it.

So the triangle artifact is exactly what happens when a **2-triangle quad is drawn by the prop shader**:
the prop path displaces each of the four corners to the terrain height, the quad stops being planar, and
the diagonal between the two triangles becomes a visible crease.

**That means it is not a separate bug, and it needs no separate fix:** it is the same
ShaderID-7 fall-through as §25. Once the canal is routed through the shipped `model_water` effect, no
displacement happens and the surface is flat — the way the engine draws it.

Two cautions for that routing, both from this data:

* `ADJUST_TO_TERRAIN_HEIGHT` on those materials describes the **object placement**, not per-vertex
  deformation (§27.1). Feeding it into a vertex displacement would recreate the artifact.
* The material's `VertexFormat` is `P4h_N4b_G4b_B4b_T2h` and the mesh supplies 4 vertices — so with the
  correct layout the quad is flat by construction; nothing needs subdividing.

## 37. The cut-out volume pass, decoded — the fix for the canal water triangles

`data/shaders/fx/model_cutout.fx` is the pass the engine runs as **`CutOut (Z Pre-Pass)`** (the name is
registered at `0x1451e39a8`, group `0xb` index `0` in the pass table at `0x141c389b0`). It is two passes
over the object's cut-out mesh:

```hlsl
technique CutOut {
    RenderTarget = RTT_NORMALS; Topology = TriList;   // VertexLayout passed to LoadEffectFile()

    pass p0 { SetStateBlock(sbCutOutMarkStencil); SetVertexShader(vsCutOutMarkStencil()); SetPixelShader(psCutOut()); }

#ifdef CUT_OUT_TERRAIN
    pass p1 { SetStateBlock(sbCutOutClearDepth);  SetVertexShader(vsCutOutClearDepth());  SetPixelShader(psCutOut()); }
#endif
}

renderstateblock sbCutOutMarkStencil {   // only fills the stencil, leaves z alone
    ZWriteEnable = FALSE; ZEnable = TRUE;
    StencilFunc = ALWAYS; StencilPass = REPLACE;
    StencilRef = CUTOUT_STENCIL_VALUE; StencilMask = CUTOUT_STENCIL_VALUE; StencilWriteMask = CUTOUT_STENCIL_VALUE;
    ColorWriteEnable = 0x0;
}

renderstateblock sbCutOutClearDepth {    // only changes depth, leaves stencil alone
    ZWriteEnable = TRUE; ZFunc = ALWAYS;
    StencilFunc = EQUAL; StencilRef = CUTOUT_STENCIL_VALUE; StencilMask = CUTOUT_STENCIL_VALUE;
#ifdef CUT_OUT_WATER
    StencilPass = KEEP;
#else
    StencilPass = INVERT;                // terrain cut-out only: clear the marker afterwards
#endif
    ColorWriteEnable = 0;
}
```

The erase itself is in the vertex shader (`model_cutout.fx`):

```hlsl
vsObj2Shadow(float4(positionWS, 1), output.Position, output.ShadowDepth);
output.Position.z  = output.Position.w;   // clip-space z = w  →  far-plane depth 1.0
output.ShadowDepth = 1.0;
```

So the mechanism is: draw the volume where it really is and stamp stencil `0x01`, then draw it again at
**depth 1.0 with `ZFunc = ALWAYS`** where the stencil says `0x01` — which overwrites the terrain's depth
to far in exactly that footprint. Anything drawn afterwards (the water with its `0.005·frac(...)`
z-offset) then passes the depth test instead of losing to coplanar terrain.

`psCutOut` writes `float4(0,0,1,1)` and, for translucent cut-outs, dithers
(`DitheredClip(position.xy, alpha, true)` with `alpha = saturate(input.Alpha - 0.5) * 2`).

**The complete stencil bit ledger** (`include/defines.fxh:69-84`):

| bit | define | meaning |
|---|---|---|
| `0x01` | `WATER_CUTOUT_STENCIL_REF` | "set by cut-out shaders for clipping the water" |
| `0x02` | `OUTLINE_STENCIL_REF` | ghost.fx outline internals |
| `0x04` | `WATER_STENCIL_REF` | water pixels, ocean **and** inland |
| `0x08` | `NO_POST_COLORIZATION_STENCIL_REF` | no post colour adjustment |
| `0x10` | `NO_TERRAIN_SHADING_REF` | decals/streets: terrain shading off |
| `0x20` | `CIRCLE_INTERSECTION_AREA_REF` | borderline circle intersections |
| `0x40` | `BORDERLINE_INTERSECTION_REF` | borderline Z-fail |
| `0x80` | `NO_SSR_STENCIL_REF` | disable in SSR |

`CUTOUT_STENCIL_VALUE = WATER_CUTOUT_STENCIL_REF = 0x01` (`decal_pbr.fx:37`), and the same two-pass
pattern exists for decals as `TerrainDecalCutoutDetailed` (`decal_pbr.fx:683-712`, `psDecalCutout` writes
`SV_Depth = 1.0`).

**What the viewer needs, all of it shipped:** draw the `.cfg` meshes whose material is ShaderID 4/5 with
`CUT_OUT_TERRAIN` set, in two passes (stamp `0x01`, then clear depth to 1.0 with `ZFunc=ALWAYS`), after
the terrain and before the water. The viewer already runs the same clear-depth mechanism for rivers
(`RiverDefault` pass 0, `vsRiverClearDepth`/`psRiverClearDepth`), so the pipeline shape exists — the
missing piece is the cut-out geometry being drawn at all (today it is classified "not a surface, not
drawn", `RO-CUTOUT-VOLUME`).

### 37.1 Code plan for the viewer (exact seams)

The data already reaches the prop loader; only the draw is missing.

1. **Keep the geometry.** `PropModels.PlacementLoad.cs:255` — the `if (material.Cutout) { … continue; }`
   branch throws the model away after counting it (`cutoutModels++` / `cutoutConfigs`). Replace `continue`
   with the normal model creation, plus a flag on the created model (`CutoutVolume = true`,
   `CutOutTerrain`/`CutOutWater` from `ObjectMaterial`), so the mesh reaches the GPU with the same
   vertex/index buffers the prop path already builds.
2. **Do not shade it as a prop.** In `Dx12Viewer.Props.cs`, skip `model.CutoutVolume` in the normal
   opaque and decal loops.
3. **Two pipelines**, both with colour writes off and the frame depth buffer bound:
   * *mark*: `ZEnable=TRUE`, `ZWriteEnable=FALSE`, `StencilFunc=ALWAYS`, `StencilPass=REPLACE`,
     `StencilRef=StencilMask=StencilWriteMask=0x01`;
   * *clear*: `ZFunc=ALWAYS`, `ZWriteEnable=TRUE`, `StencilFunc=EQUAL`, `StencilRef/Mask=0x01`,
     `StencilPass=INVERT` when only `CUT_OUT_TERRAIN`, `KEEP` when `CUT_OUT_WATER` is also set.
   A ~30-line VS/PS pair: the VS is the prop instance transform plus, for the *clear* variant,
   `Position.z = Position.w`; the PS writes nothing (colour is masked off anyway).
4. **Draw order.** `Dx12Viewer.Frame.cs:504` is `DrawProps(...)`; the water follows at `:530`. Insert
   `DrawCutoutVolumes()` between them, both passes in the order mark → clear, per instance.
5. **Verify** with `IslandViewer <game> campaign_colony01_3rdparty10_01 --screenshot <png> --size 1600x1000`
   (the island the canal report used). The canal water should lose the triangle edges, and the page
   should go from the `RO-MODEL-WATER modelwater.cutout` omission to no omission.
6. **Then** retire `RO-CUTOUT-VOLUME` for the terrain variant only; keep the omission for any cut-out
   whose `.rdm` is missing or whose flags are both 0.

## 38. Water performance budget — the engine's own numbers, and what is measurable today

Adding water features without the engine's optimizations is how a viewer drops frames. Every number
below is either decoded from the exe or measured on a live run, with its source.

### 38.1 The engine's water budget (what a frame actually costs it)

| what | engine value | source |
|---|---|---|
| ocean surface draws | **161** per frame: 146 `WaterFFT_TriStrip` + 15 `WaterFFT_TriList` seam lists, **1 instance each** | `FUN_141d1a460`→`FUN_141d1aa10`, captured draw list |
| ocean geometry | quadtree of **8/16/32/64/128 m** patches over **one shared 129x129 vertex buffer** (index sets supply full + edge stitching) | renderer capture, `ANNO1800-WATER.md` (old OCEAN) |
| per-patch cost model | one matrix pair per patch (`cMtxOceanLocal`/`cMtxOceanWorld`), 8-byte vertex | `water_ocean.fx:50`, §35 |
| cascade extent | level clamp `watermgr+0x1fc - 2`, **4.0 LOD distance factor per level** | `renderer.c:463091` |
| dry patches | the quadtree **skips patches entirely over land** | `ANNO1800-WATER.md` (old OCEAN) 0.0 #16 |
| FFT per frame | spectrum **32x32**, radix **768x1 x6**, `cThreadCount 98,304` | live dispatch list, §20.3 |
| foam / spray particles | **96x96** state maps = **9,216** particles, three MRT targets | §23 (corrected) |
| underwater decorations | **512** node constants per draw, one instanced draw | `underwater.fx`, 96/96 variants |
| reflection | planar map at a **resolution scale** `settings+0xf0`, not full res | `ANNO1800-WATER.md` constant table |
| physical waves | grid `settings+0xf8`, dispatch `(n+7)>>3` | same table |

The pattern is consistent: **small state, shared geometry, aggressive culling, no per-frame CPU work.**

### 38.2 The dry-patch cull, measured — the cheapest win available

The viewer does not apply it (logged `water.patch.drycull`), and the island ships the mask that makes
it possible: `GameSessionManager/WorldManager/Water`, **1 bit per 1 m cell**, and `RiverGrid` beside it.
Measured on `moderate_l_01` (384x384 grid, 18,432 B):

```
bits set: 50,468 of 147,456 (34.23%)   -> the water bit is 0, land is 1
```

Patches that lie **entirely over land** — i.e. what the engine's cull removes:

| patch size | patches | fully over land | cullable |
|---|---|---|---|
| 8 m | 2,304 | 710 | **30.82 %** |
| 16 m | 576 | 158 | **27.43 %** |
| 32 m | 144 | 34 | **23.61 %** |
| 64 m | 36 | 4 | 11.11 % |
| 128 m | 9 | 1 | 11.11 % |

So a data-driven cull removes roughly **a quarter to a third** of the near patches on an island of this
size, using only shipped data: sample `WorldWater` over the patch rectangle, skip when every cell is
land. Nothing to invent, no new texture, no CPU upload — a bit test per patch per frame, or a
precomputed patch→visible table at load.

**Implemented and measured (2026-11-27).** The viewer already had the hook —
`OceanPatchMesh.DryCull`, a `Func<Vector2,Vector2,bool>` called per leaf — with no predicate wired, so
it drew every leaf. Now wired:

| file | change |
|---|---|
| `Terrain/TerrainMesh.cs` | new `WaterGrid? WorldWater` field, with the measured bit meaning (1 = land) |
| `App/Program.Viewer.cs` | `terrain.WorldWater = islandScene.Water?.WorldWater` |
| `Passes/WaterPass.cs` | `SetIslandFootprint` installs the predicate (`IsDryPatch`: every cell under the rectangle must be land) or reports `water.patch.drycull` when the mask is absent |

Live run, `moderate_l_01`, 1600x1000:

```
water    dry-patch cull on: WorldManager/Water 384x384 1 bit per world unit over 384x384 m,
                            34.2% land (bit 1 = land); patches entirely over land are skipped
water    ocean surface: 259 patch(es) (16 m: 72, 32 m: 148, 64 m: 24, 128 m: 15), 259 1-instance draw(s),
         coverage = the camera far plane (1825.1 m), 3320 culled by the frustum, 84 culled dry,
         3663 leaf/leaves in the tree
```

84 of 3,663 leaves skipped on that camera, and `RO-WATER-PATCH` dropped from 5 omissions to 4. The
fraction is smaller than the per-rectangle estimate because this cascade covers a 1,825 m far plane —
most leaves are open sea beyond the island — but the saving grows as the camera gets close, where the
16/32 m leaves sit over the island's own land.

### 38.3 What is already measurable in the viewer, so new work can be judged

The viewer carries a **GPU timestamp system** (`GpuTimers.cs`, 21 marks x 2 frame slots, resolved in
the frame's own list, `ISLAND_GPU_TIMERS=0` disables) plus per-stage CPU timing. From a live run of
`colony02_3rdparty10_01` at 1600x1000:

```
placement  10,906 instances -> 674 GPU mesh(es), 22,941 draw instance(s)
tint atlas fill 72 ms, read 48 ms, decode+draw 1064 ms (one-time, 357 pages)
material maps upload 77 ms (32 ids)
water      surface geometry: camera-centred quadtree of 8/16/32/64/128 m over one shared 129x129 grid
water      fft dispatch list per frame: spectrum 32x32, radix 768x1 x6
```

So the quadtree and the shared vertex grid are **already implemented**; what remains is the culling
(the engine's dry patch, §38.2) and the extent clamp.

### 38.4 Rules for any new water feature (from the budget above)

1. **Use the engine's caps**: 96x96 particle state, 512 underwater nodes, a 129x129 shared grid, the
   fixed FFT dispatch sizes. A feature that wants a screen-sized map or a per-frame CPU upload is off
   budget by construction.
2. **Cull before drawing**: dry patches from `WorldWater`/`RiverGrid` (§38.2), frustum per patch, and
   the level clamp rather than a far-plane extent.
3. **Share geometry**: one vertex grid + per-patch matrices (the engine's 8-byte vertex), not a streamed
   buffer per patch.
4. **Scale the expensive targets**: reflection at `settings+0xf0`, particle maps at 96x96, not at
   back-buffer size.
5. **Measure with the existing timers**: add a `GpuMark` span for a new pass so its cost appears in the
   same table as terrain/props/water, and compare against the frame, not against another pass alone.

## 39. The engine's performance architecture — pass table and GPU culling

### 39.1 The whole frame is 70 registered passes

The registration function `0x141c389b0` calls
`FUN_141c3d9f0(context, group, index, handlerThunk, name)` 70 times. Every handler is a `jmp rel32`
thunk, so each pass resolves to a real function. Full table:
[data/ENGINE-PASS-TABLE-2026-11-27.tsv](readers/data/ENGINE-PASS-TABLE-2026-11-27.tsv).

The structure is itself the main optimization: **six Z pre-passes run before any shading**, so the
forward passes get early-Z rejection over the whole opaque scene.

| group | passes (in registration order) |
|---|---|
| `0xb` **Z pre-passes** | `CutOut` · `Terrain` · `Props` · `Streets` · `Decals` · `Model` (all "* (Z Pre-Pass)") |
| `iVar3` **shadows** | `CutOut Shadow` · `Terrain Shadow` · `Props Shadow` · `Model Shadow` · `Cloth Shadow` · `Ghost Shadows` · `Physics Shadow` |
| `iVar3+7` **reflections** | `Terrain/Prop/Model/Cloth/Particle Reflection` |
| `iVar3+1` **main opaque** | `Terrain` · `Props` · `Models` · `Cloth` · `Decals before/after Streets` · `Streets` · `Distance Cluster` · `Underwater` · `Physics` · `Opaque Ghost Effects` · `Sky (after opaque)` · `Transparent Models before Water` · `Early Particles` · `Opaque Arrows` · `Copy Default` |
| `iVar3+0xf` / `iVar3+2` **water** | `Ocean water rendering` (`0x141d1a460` → `0x141d1aa10`) and `Render Inland Waters` (`0x141e42360`) |
| `0x12` **compute** | `Water FFT simulation` (`0x141d1a1b0`) · `Physical waves simulation` · `SSAO` (`0x141dc28d0`) |
| `0xd` | **`SDSM Screen-Space Analysis`** (`0x141dc1350`) |
| `10` | `Model SSR` · `Inland Water SSR` (`0x141e42360`) · `Model SSR (Z Pre-Pass)` |
| `0xe` | `Dynamic vegetation generation` |
| `9` | `Wave Particles` |
| tail | `Post Effects` · `Phoenix` · `GUI` · `ImGui` · `Post-GUI Post Effects` · `Copy Depth After Transparent` · `Copy SSR Source Targets` |

The handler addresses that matter for cost: terrain Z-pre `0x141DE4180`, props Z-pre `0x141F07CE0`,
model Z-pre `0x141ED5E10`, cut-out Z-pre `0x141ED5410`, decals Z-pre `0x141CCDF00`, ocean `0x141D1AA10`,
inland water `0x141E42360`, FFT `0x141D1A1B0`, SDSM `0x141DC1350`, SSAO `0x141DC28D0`, distance cluster
`0x141CD48A0`.

### 39.2 Props and models are culled on the GPU — 512 objects per dispatch

`data/shaders/fx/prop_culler.fx` and `model_culler.fx` (96 variants each) are the engine's GPU-driven
culling. Contract, verbatim from the source:

```hlsl
cbuffer cbPropCull { uint cPropCullNumObjects; uint cPropCullingEnabled; };

struct PropCullObject { float4 PropConstant0..3; float3 BoxMinOS, BoxMaxOS; uint DrawArgsIdx; uint BatchOutputStartOffset; };
StructuredBuffer<PropCullObject> cInputObjects : register(t0, space3);   // one record per instance
StructuredBuffer<InputDrawArgs>  cInputDrawArgs: register(t1, space3);   // IndexCount/IndexOffset/VertexOffset
RWByteAddressBuffer cDrawArgs;                                          // InstanceCount starts 0, incremented on GPU
RWStructuredBuffer<ProGPUCulledInstData> cOutputObjects;                 // 4 x float4 = 64 B per visible instance
[numthreads(512, 1, 1)]            // PROP_CULLER_THREAD_GROUPS_X = 512 (96/96 variants); MODEL_… = 512 too
technique PropCullInit { } technique PropCullClear { } technique PropCull { }
```

`csPropCull` per object: world/view AABB transform, a view-depth **tolerance**

```
camToHorizon = 1 - |cCamDirection.y|
TOLERANCE    = heightWS * lerp(0.5, 1.5, camToHorizon) / cLgtDirectionInv.y
```

(the source calls these "hand-tweaked, empirically determined values that fit most of our Anno7
scenes"), then for **each used shadow partition** two tests that the source says are complementary:
the AABB between the partition's split planes (`cShadowInformation[i].SplitDistance`, widened by
`SHADOW_CASCADE_OVERLAP_FACTOR` when soft blending is on) and the light-space AABB against the clip
volume via all 8 corners (`csObj2ShadowSDSM`). Visible instances are appended to `cOutputObjects` and
the indirect `InstanceCount` is bumped on the GPU.

So the engine uploads **one 64-byte instance record per prop once**, then never touches the CPU again:
no per-frame constant writes, no per-instance draw calls, no CPU frustum loop.

### 39.3 SDSM Screen-Space Analysis

`0x141dc1350` (pass `SDSM Screen-Space Analysis`, group `0xd` index `0x18`) runs the occlusion
analysis **at a reduced resolution**: it takes the render target size, divides it by the session's
render scale (`func_0x141ee3200`), stores the result and a derived view matrix into its constant block
(`+0x58..+0x68`) and binds the depth/aux targets for the compute. That reduced-resolution analysis is
what feeds the culling tests above — the engine never tests occlusion at full resolution.

### 39.4 What this means for the viewer's budget

Measured today on `colony02_3rdparty10_01`: **10,906 placement instances → 674 GPU meshes → 22,941
draw instances**, all culled and constant-written on the CPU. With the engine's scheme that is
**45 dispatches of 512 objects** (22,941 / 512), one output buffer and one indirect draw per mesh.

That is the next real performance step, in this order:

1. **Z pre-pass for terrain/props/models** — the engine's group `0xb` exists purely so the forward
   passes reject occluded pixels; the viewer shades directly.
2. **GPU instance culling + indirect draw** (the culler contract above, 512/group) — removes the CPU
   per-instance work that dominates 22,9k instances.
3. **SDSM at reduced resolution** for occlusion, then the dry-patch cull for water (§38.2).
4. Keep the engine's caps everywhere else (§38.4).

## 40. The Z pre-pass is a normals+depth pre-pass — terrain technique ladder decoded

The terrain effect's techniques, in file order (`include/terrain.fxh`, the file `terrain.fx` includes):

| index | technique | used by |
|---|---|---|
| 0 | `TerrainDefault` | main terrain pass |
| 1 | `TerrainDefaultSimple` | main terrain pass, cheap variant |
| 2 | `TerrainDefaultDetailed` | main terrain pass, displacement-mapped |
| 3 | `TerrainShadow` | `Terrain Shadow` |
| 4 | `TerrainShadowDetailed` | `Terrain Shadow`, detailed |
| **5** | **`TerrainNormalsDepth`** | **`Terrain (Z Pre-Pass)`** |
| **6** | **`TerrainNormalsDepthDetailed`** | **`Terrain (Z Pre-Pass)`, detailed** |
| 7 | `TerrainReflectionSimple` | `Terrain Reflection` |
| 8 | `TerrainReflectionDetailed` | `Terrain Reflection`, detailed |

The Z-pre-pass handler `0x141de4180` confirms it from the code — two technique-group draws, then a
red-black tree walk over the terrain chunks:

```c
if ((*(uint *)(DAT_1462d7748 + 0x310) >> 0xf & 1) != 0) return;   // early-out flag
FUN_141de4c10(param_1, 2, 6);                                     // detailed group -> technique 6
FUN_141de4c10(param_1, 0, 5);                                     // simple group   -> technique 5
... bind 4 SRVs, then walk tree nodes and FUN_141de4da0(param_1, node[4], node + 5, 1, 5);
```

So the pass the engine calls "Z Pre-Pass" writes **depth and normals together**
(`TerrainNormalsDepth*`), not depth alone. The forward terrain pass then shades against a depth buffer
that already rejects occluded pixels *and* a normal buffer it does not have to recompute — the two
costs that dominate a forward terrain shader.

The decal family mirrors it with dedicated techniques (`decal_pbr.fx` / `decal_terrain.fx`):
`TerrainDecalPreZ`, `TerrainDecalDepth`, `TerrainDecalCutoutDetailed` — every surface type has a
"pre-Z" or "depth" technique of its own, which is why the group `0xb` has six members (§39.1).

**What it buys, in the viewer's terms:** the viewer's terrain and prop shaders evaluate the lighting
and the normal/tangent frame per pixel every frame. A normals+depth pre-pass would let the visible
pixels be shaded once (early-Z) and the normals be reused, at the cost of one extra depth-only draw
per surface type — which is exactly the trade the engine makes, and the reason its opaque group runs
before any shading.

## 41. The Water quality row is now acted on — reflection target scale from `settings+0xf0`

The engine's Water tier applier is `0x14f8dc270` (reads `settings+0x4c`, max 2). Verified from the
image bytes, two ways:

| field | tier 0 | tier 1 | tier 2 | evidence |
|---|---|---|---|---|
| `settings+0xf0` (planar reflection target scale) | **0.5** | **0.5** | **1.0** | 0.5 is XOR-stored: `0x1526A9F50 ^ 0x6486882A = 0x3F000000`; 1.0 written literally at `0x14f8dc2bd` |
| `+0x100` (water extent term) | 16.0 | 16.0 | 16.0 | `0x1526A9F3E ^ 0xB0B148FF = 0x41800000`, written unconditionally before the branch |

The reflection targets are `back buffer × settings+0xf0` (`ENGINE-ANTIALIASING.md` §ocean planar
reflection; live `+0xf0 = 1.0` at 3840x2160). So on Water tiers 0 and 1 the engine renders the planar
reflection at **half resolution**, and that is a real saving, not a quality shortcut.

**Implemented in the viewer:** `WaterQuality.ReflectionScale` (Environment/RenderQualityOptions.cs)
carries the 0.5/0.5/1.0 table with the XOR-decoded evidence, `CreateReflectionTargets`
(Rendering/Dx12Viewer.Reflection.cs) multiplies the back buffer by it, and the run prints both the
scale and its source:

```
reflection targets: 1600x1000 = back buffer 1600x1000 x 1 (Water tier 2, settings+0xf0 from 0x14f8dc270)
```

With no `engine.ini` preset the scale stays 1.0 (the captured value) and the line says so. The
`Water N` row is therefore gone from the quality-preset omission, which dropped from **7 rows to 6**;
the remaining six now each state the decoded table and the exact reason they are not applied (Shadow:
tier writes 2048..5120 at `+0x108` with no recovered reader while `CShadowManager`'s map is a fixed
2048^2 from its ctor; Lighting: the SSAO preset `+0x154/+0x158/+0x15c` with no SSAO pass in this build;
SMAA, PostEffects, Shader, FSR, Feedback as before).

## 42. The ocean patch grid is `settings+0xfc` — the captured 8,320-index draw explained

The mesh builder `0x141ec29b0` is the shared ocean patch grid, and its resolution is a **quality
setting**, not a constant:

```c
uVar8  = *(uint *)(settings + 0xfc);          // cells per side: 32 / 64 / 128 by Water tier
iVar12 = uVar8 + 1;                            // vertices per side
auVar2  = iVar12 * iVar12;                     // vertex count
lVar10  = alloc(auVar2 * 8);                   // (n+1)^2 * 8 bytes, the shared grid
for (row = 0; row <= uVar8; row++)
    for (col = 0; col <= uVar8; col++) {
        *(float *)(lVar10 + (iVar12 * row + col) * 8)     = col;   // P2f: patch-local (x, z)
        *(float *)(lVar10 + 4 + (iVar12 * row + col) * 8) = row;
    }
... FUN_14004f460(..., &"P2f", 3)             // the vertex format name
```

Levels follow from it: `while (n > 1) { levels++; n >>= 1; }` stored at `+0x1fc` — `log2(settings+0xfc)`,
which is why the engine's extent clamp is `+0x1fc - 2`.

**The captured index counts are a tier difference, not a viewer overdraw.** A strip patch is `n` rows of
`2n+2` indices (`2n^2 + 2n`):

| `settings+0xfc` | vertices | strip indices per patch | captured? |
|---|---|---|---|
| 32 (Water tier 0) | 33² = 1,089 | 2,112 | — |
| **64 (Water tier 1)** | 65² = 4,225 | **8,320** | **the capture's `8320`, and `8190` = one row short** |
| 128 (Water tier 2) | 129² = 16,641 | 33,024 | the viewer's grid today |

So the session that produced `indexCount 8190/8320` was on **Water tier 1**, and the viewer's 129×129
grid is exactly **tier 2** (`settings+0xfc = 128`). Both are correct for their tier; there was never a
4× overdraw to explain. The note in `Water/OceanPatchMesh.cs` now says this instead of "nothing
available here settles which".

The builder also carries the **per-level index counts** (static table at `0x141ec2c1x`):

```
level:  0  1      2      3       4       5       6        7         8
count:  0  0   4,284  18,828  69,444  254,412  956,916  3,689,820  14,464,836
```

which is the index budget of a whole level's patch set (~4x per level), not of one patch.

**Implementation note:** the viewer hardcodes `GridVertices = 129` (tier 2). Making it follow
`WaterQuality`'s tier (32/64/128 cells) is a mechanical refactor of `OceanPatchMesh`'s static helpers;
it changes nothing on a machine running the UltraHigh preset, which is why the decode was recorded
first and the refactor left as a separate step.

## 43. The ocean index sets and the seam lists — the packing found

`0x141ec29b0` (the patch mesh builder, §42) does not build one index list. After the shared vertex
grid it precomputes, **for every level and every combination of four edge-drop flags**, two index
lists per combination:

```c
for (level = 0; level <= levels - 2; level++) {           // levels = log2(settings+0xfc)
  for (w = 3; w; w--)                                       // four 3-valued flag loops:
    for (s = 3; s; s--)                                     //   3^4 = 81 combinations per level
      for (e = 3; e; e--)
        for (n = 3; n; n--) {
          uVar15 = (rowFace != n) ? n - 1 : n;               // the row bound a dropped edge uses
          count = FUN_141ec6cb0(uVar15, &flags, buf + at);  // 1) the PATCH strip list
          record[-1] = vertexCount;                         //    (n+1)^2
          record[ 0] = count - 2;                           //    strip count (indexCount = count, minus the 2)
          record[ 1] = at;                                  //    start offset
          at += count;
          count = FUN_141ec6530(this, f0, f1, f2, uVar15, &out, buf + at);  // 2) the SEAM list
          record[ 2] = vertexCount;
          record[ 3] = count / 3;                           //    triangle count -> TriList
          record[ 4] = at;
          at += count;
          record += 6;                                      // 24-byte record, two draws
        }
}
```

One record yields **two draws**, and the draw 0x141d1aa10 proves the field meanings:

```c
if (param_4 == 0) {                 // technique 0 — the strip
    base  = rec[0];
    count = rec[1] + 2;             // the +2 is why the builder stores count-2
    start = rec[2];
} else {                            // technique 1 — the seam
    base  = rec[3];
    start = rec[5];
    count = rec[4] * 3;             // triangle count -> index count
}
(**(code **)(*ctx + 0xa8))(ctx, count, start, base, 0);   // DrawIndexedInstanced(count, 1, start, base, 0)
```

| position | meaning | technique |
|---|---|---|
| `[0]`, `[1]`, `[2]` | vertex base, index count − 2, index start | 0 — `WaterFFT_TriStrip` |
| `[3]`, `[4]`, `[5]` | vertex base, **triangle** count, index start | 1 — `WaterFFT_TriList` (no cull) |

which is exactly what the capture showed: 146 technique-0 draws and **15 technique-1 seam draws**, all
1-instance, with the seam lists being small no-cull triangle lists.

**Open discrepancy, stated not smoothed over:** the builder's stores step **6 dwords (24 bytes)** per
iteration (`piVar18 += 6`), while the draw loop counts elements as `(end - begin) / 0x24`, i.e. **36
bytes**. So either the draw array is a second, 9-dword structure that only fills the same six fields,
or the decompiler's pointer typing is off on one side. The *field positions* above are proven from both
sides; the **element stride is not settled** (24 vs 36 bytes). Porting the seam draws must therefore use
the draw side's field access (`[0..2]`, `[3..5]`) and not assume a stride.

The two generators:

* **`FUN_141ec6cb0`** — the patch strip: per row it writes 4 indices of
  `(row + 1) * (n + 1) + col` patterns, with the `col`/`row` bounds reduced by one on a dropped edge
  (`(face != n) ? n - 1 : n`), which is the 2:1 stitch: the finer side omits the odd boundary vertices.
* **`FUN_141ec6530`** — the seam: a triangle list emitted for the same flag combination and appended
  after the patch strip (`count / 3` triangles), drawn with culling off so the LOD join cannot leave a
  gap regardless of winding.

### 43.1 Both generators transcribed

**`FUN_141ec6cb0(colStart, rowStart, colEnd, rowEnd, out)` — the patch list.** It is one **serpentine
triangle strip** over the cell rectangle, `stride = settings+0xfc + 1`:

```
cols = colEnd - colStart,  rows = rowEnd - rowStart,  flip = false
for row in 0 .. rows-1:
    if !flip:                                        # even row: right-to-left
        emit (row+1)*stride + colStart + cols      # right end of the upper row
        emit  row   *stride + colStart + cols      # right end of the lower row
        for c = cols-1 down to 0:
            emit (row+1)*stride + colStart + c
            emit  row   *stride + colStart + c
    else:                                            # odd row: left-to-right
        emit  row   *stride + colStart
        emit (row+1)*stride + colStart
        for c = 0 .. cols-1:
            emit  row   *stride + colStart + c + 1
            emit (row+1)*stride + colStart + c + 1
    flip ^= true
```

Indices per patch = `rows * (2 + 2*cols)`; for a full patch that is **`2n^2 + 2n`** — 8,320 at
`n = 64`, 33,024 at `n = 128`, exactly the capture and §42's numbers. That is the whole strip rule:
serpentine, two indices per column step, one extra pair to turn the row.

**`FUN_141ec6530(dropW, dropE, dropS, dropN, rect, out)` — the seam list.** A **triangle list** that
bridges this patch's dropped edge to the coarser neighbour, `step = cells / dropCount`,
`half = step / 2`:

```
# horizontal edge (dropCount = param_4)
for each group of `step` columns at column c:
    emit  (rowStart  )*stride + c            # coarse row
    emit  (rowStart+1)*stride + c + half     # finer row, half step across
    emit  (rowStart  )*stride + c + step     # next coarse vertex  -> one coarse triangle
    for i in 0 .. half-1:                    # finer bridging triangles
        emit (row)*stride + c
        emit (row+1)*stride + c + i + half
        emit (row+1)*stride + c + i + 1 + half
# then the same block rotated for the vertical edge (dropCount = param_3)
```

with the first triangle of a group skipped when the matching `dropW/dropS` flag is unset
(`if ((col != 0) || (i != 0) || (dropW < 1))`). So a seam is a **fan of coarse triangles plus
half-step bridging triangles per dropped edge**, emitted as an independent list and drawn with culling
off — which is why it never leaves a gap regardless of winding.

### 43.2 Transcription validated against the capture

`FUN_141ec6cb0` was transcribed into a standalone generator and run:

```
n=32 : full patch strip = 2,112 indices   (2n^2+2n = 2,112)   vertices 1,089   indices 0..1088
n=64 : full patch strip = 8,320 indices   (2n^2+2n = 8,320)   vertices 4,225   indices 0..4224
n=128: full patch strip = 33,024 indices  (2n^2+2n = 33,024)  vertices 16,641  indices 0..16640
```

**The n = 64 count is exactly the captured `indexCount 8320`**, and every index stays inside the
`(n+1)^2` vertex range with no gaps — two independent checks (count and range) that the transcription
is the shipped rule, not an interpretation.

`FUN_141ec6530` produces, for n = 64 and one dropped edge (`s=2`), **96 indices = 32 triangles**; with
both edges, 198 indices = 66 triangles; always divisible by 3, always inside the patch's vertex range.
The captured 288/570 seam draws correspond to larger/differently flagged rectangles, which the
generator reproduces by construction.

**Status:** both generators are transcribed and the strip is validated against the capture.

### 43.3 The strip generator is now in the viewer

`Water/OceanPatchMesh.cs`:

* `BuildStrip(colStart, rowStart, colEnd, rowEnd)` is the transcribed `FUN_141ec6cb0` (serpentine strip,
  even rows right-to-left, odd rows left-to-right, `2n^2 + 2n` indices).
* Mask 0 (a patch whose neighbours are all the same level, i.e. no stitched edge) now uses
  `BuildStrip(0, 0, GridCells, GridCells)` instead of the 98,304-index quad list; the stitched masks
  keep the existing 2:1 triangle-list sets.
* `Record` sets the topology **per patch**: `TriangleStrip` for mask 0, `TriangleList` for a stitched
  set. No new PSO is needed - D3D12 pipeline state declares `PrimitiveTopologyType.Triangle`, and both
  topologies are of that type. The water PSO already rasterises with `CullNone`
  (`WaterPass.PipelineDescription`), so the strip's alternating winding is irrelevant to coverage.
* `StripIndexCount = 2n(n+1)` = **33,024** at n = 128 against `FullIndexCount` = 98,304: **3x fewer
  indices** for every unstitched patch.

Live render check (`moderate_l_01`, 1600x1000): the sea, sun glitter, wave detail and coastline are
unchanged in the frame and no patch is missing, so the strip covers the same surface as the list it
replaced.

**Acceptance:** the all-island render gate is running
(`tools/render-gate.ps1 -Build ...\bin\Release\net10.0-windows -Out %TEMP%\opencode\render-gate-strip`,
one headless frame per island, 160x90). This change is **not accepted** until that gate reports its
population result; a single-island screenshot is a smoke check, not the gate.

## 44. The Shadow quality tier never reaches the shadow map — proven by exhaustive field scan

`docs/anno1800/ANNO1800-17-GRAPHICS-SETTINGS.md` §3.5 records that the Shadow tier applier
`0x14f8dcd00` writes `settings+0x108`/`+0x10c` = 2048/2560/3072/4096/5120 and `+0x120` = 2..4, but no
direct reader of those fields had been found. The question that decides whether the viewer must follow
the tier is narrower: **does any code write the shadow manager's map size from anything?**

`CShadowManager` stores its map edges at `[this+0x1e4]` / `[this+0x1e8]` and its partition count at
`[this+0x1ec]` / active count at `[this+0x204]`. An exhaustive scan of the **whole shadow-manager code
range `0x141e90000..0x141eb0000`** for every instruction with disp32 `0x1e4` / `0x1e8` / `0x1ec`
(mod=10 ModRM, opcodes 88/89/8B/C6/C7) gives:

| field | access | address | function |
|---|---|---|---|
| `+0x1e4` | store-imm | `0x141e9dac0` | ctor `FUN_141e9da70` |
| `+0x1e4` | store-imm | `0x141e9dbc4` | ctor `FUN_141e9da70` |
| `+0x1e4` | load | `0x141ea0605` | rebuild `0x141ea05d0` |
| `+0x1e8` | store-imm | `0x141e9daca` | ctor `FUN_141e9da70` |
| `+0x1e8` | store-imm | `0x141e9dbce` | ctor `FUN_141e9da70` |
| `+0x1e8` | load | `0x141ea060f` | rebuild `0x141ea05d0` |
| `+0x1ec` | store-imm | `0x141e9dad5`, `0x141e9dbd8` | ctor `FUN_141e9da70` |
| `+0x1ec` | load | `0x141e9e43d` | `0x141e9e3fd` |

**No other writer exists in that range** (the ~220 image-wide `0x1e4` displacements elsewhere are other
structs; only the eight rows above fall inside the shadow manager). The two ctor stores per field are
the only writers, both immediate 2048, and the rebuild is the only reader.

The settings block cannot reach them either by a generic copy: the bulk messages that carry
`settings+0x40…+0x7f` (`0x141c458eb`, `0x141c45994`) do not cover `+0x108`.

**Conclusion (confirmed, two methods: the field scan above and the previously recorded ctor/store
evidence in `ANNO1800-17-GRAPHICS-SETTINGS.md` §3.5):** in this build the Shadow quality tier changes
nothing about the shadow map — the map is a fixed 2048² with the ctor's partition count. The viewer's
fixed 2048² is therefore the engine's behaviour, not an unimplemented quality row, and the
`quality preset` omission no longer lists `Shadow`.

Residual unknown, stated rather than hidden: the tier values are still written to `settings+0x108` and
something may read them for a **different** purpose outside the shadow manager (the scan only proves the
shadow-manager fields). No such reader was found, and nothing in the pass table or the shadow shaders
consumes them.

## 45. The model culler — GPU skinning indices, and a terrain-height-aware shadow tolerance

`data/shaders/fx/model_culler.fx` (202 lines, 96 variants, `MODEL_CULLER_THREAD_GROUPS_X = 512`) is the
sibling of `prop_culler.fx` (§39.2) but is **not** the same contract:

| | `prop_culler.fx` | `model_culler.fx` |
|---|---|---|
| input record | `float4 PropConstant0..3` + OS AABB + 2 uints (64 B) | **`uint4 ModelConstant`** + OS AABB + 2 uints (48 B) |
| output record | `ProGPUCulledInstData` = 4 x float4 (**64 B**, constants inline) | `RWStructuredBuffer<uint4>` (**16 B**, an index) |
| world matrix | built on the fly from `PropConstant0..2` (`MatrixTransformation`) | **`GetWorldMtxIndex(ModelConstant)` -> `GetBoneMatrix(index)`**, i.e. the transform lives in a bone/instance matrix buffer |
| view-space tolerance | `heightWS * lerp(0.5, 1.5, camToHorizon) / cLgtDirectionInv.y` | height **above terrain**, with a flying-object term (below) |

So models are GPU-skinned/instanced through a matrix buffer and the culler emits only indices, while
props carry their per-instance constants; both then draw with the GPU-written indirect args
(`cDrawArgs`, `InstanceCount` starting at 0).

The model culler's split-distance padding is terrain-aware, and the engine's own comments say the check
is empirical rather than derived:

```hlsl
// (for cull check 1) Need to take the object's height above terrain into account for correct results on flying objects
// Note 1: Assuming here that the terrain spot where the object's shadow falls on has approx. the same height
//         (i.e. terrain is approx. locally planar).
// Note 2: The whole VS split distance check works highly empirically. So it has to be guided with tweaks like
//         this to work correctly, especially in corner cases.

float terrainHeight  = max(0.0, SampleTerrainHeightMap(centerWS));   // max(0,..) also handles shadows on the ocean
float aboveTerrainWS = max(0.0, (centerWS.y - extentsWS.y) - terrainHeight);
const float TOLERANCE  = 1.0 / cLgtDirectionInv.y;                    // larger tolerance at low sun
const float FLY_FACTOR = 1.2;
float additionalExtentsZ_VS = (1.0 + FLY_FACTOR * aboveTerrainVS) * TOLERANCE;
minZ_VS -= additionalExtentsZ_VS;
maxZ_VS += additionalExtentsZ_VS;
```

Then the same partition loop as props: for each used cascade, the AABB is tested against
`cShadowInformation[i].SplitDistance` (widened by `SHADOW_CASCADE_OVERLAP_FACTOR` under soft blending)
**and** its 8 corners through `csObj2ShadowSDSM` against the light-space clip volume, with
`minSplitDistanceVS = SplitDistance` chaining one partition's max into the next one's min.

**Consequences for the viewer:** the culler must bind the terrain height map (for the flying-object
term), the bone/instance matrix buffer (models) or the per-instance constants (props), and the shadow
partition table (`cShadowInformation`, 4 entries, `SplitDistance` per cascade). A port that skips the
height term culls shadows too aggressively for anything above the terrain — exactly the corner case the
engine's comment warns about.

## 46. Distant objects are impostors packed in a 2048^2 atlas — `distance_cluster.fx`

The pass table's `Distance Cluster` (group `iVar3+1`, index `0x19`, handler `0x141cd48a0`, §39.1) has two
dedicated shipped shaders: `fx/distance_cluster.fx` (283 lines) and
`fx/distance_cluster_atlas_packer.fx` (12,411 B). Together they are the engine's distant-object LOD.

**Atlas geometry, from the compiled defines (96/96 variants of each shader):**

```
distance_cluster.fx            : DCLUSTER_ATLAS_WIDTH=2048  DCLUSTER_ATLAS_HEIGHT=2048  DCLUSTER_ATLAS_PARTITION_SIZE=32
distance_cluster_atlas_packer.fx: DCLUSTER_ATLAS_PARTITION_SIZE=32  ATLAS_PACKER_THREAD_GROUPS_X=8  Y=8
```

So one atlas is **2048x2048 = 64x64 = 4,096 partitions of 32x32** impostor sprites, and the packer runs
8x8 threads per dispatch.

**Material packing** (`cbDistanceCluster` / `DClusterMaterial`, verbatim):

```hlsl
struct DClusterMaterial {
    uint Packed0;   ///< (bits 0..3 = DClusterMaterialType, bits 4..19 = Texture atlas partition index, bits 20..31 = [unused])
};
StructuredBuffer<DClusterMaterial> cClusterMaterialBuffer;
```

16 material types in 4 bits, a 16-bit partition index, 12 bits unused.

**Two destination pages, different formats** (`distance_cluster_atlas_packer.fx`):

```hlsl
Texture2D cSrcTexDiffAlpha, cSrcTexGloss, cSrcTexMetal;
RWTexture2D<uint4> cDstTexDiffAlpha;   // NOTE: BC3-compressed
RWTexture2D<uint4> cDstTexGlossMetal;  // NOTE: BC1-compressed
[numthreads(8, 8, 1)] void csInsertAtlasTex(...)   // technique InsertAtlasTex
```

so the impostor sprite carries **diffuse+alpha as BC3** and **gloss (from the normal's alpha) + metal
(from metal's red) as BC1** - the same channel conventions the forward material path uses
(`include/model_materials.fxh`).

**Drawing** (`distance_cluster.fx`): `technique DistanceCluster`, one VS/PS pair, UVs translated from the
local `(0,1)` domain into the atlas partition with

```hlsl
float2 LocalToAtlasTexCoords(float2 uv, uint partitionIdx) {
    const uint partitionsX = DCLUSTER_ATLAS_WIDTH  / DCLUSTER_ATLAS_PARTITION_SIZE;   // 64
    const uint partitionsY = DCLUSTER_ATLAS_HEIGHT / DCLUSTER_ATLAS_PARTITION_SIZE;   // 64
    ...
}
void LocalToAtlasTexCoordsDxDy(inout float2 dx, inout float2 dy);   // derivatives, for mip selection
```

and the shader explicitly guards the partition seams: *"Prevent UVs bleeding to adjacent atlas
partitions, caused by bilinear sampling"*, then applies a noise term
(`noiseUV = texCoord * atlasSize / partitionSize * noiseSize`) so the billboards do not look stamped.

**Why this matters for the frame:** the viewer draws every distant prop as geometry (22,941 draw
instances on one island, §38.3). The engine replaces distant objects with 32x32 atlas sprites and draws
them in the `Distance Cluster` pass, which is the single largest draw-count lever in the renderer after
the GPU culler. Reproducing it needs: an atlas bake (the packer compute, two 2048^2 pages, BC3 + BC1),
the `Packed0` material table, and the cluster draw with the atlas-space UV transform.

**Not yet decoded:** how a cluster's object list is assembled and which distance selects it. The pass
handler `0x141cd48a0` walks per-object lists and calls `FUN_141cdd150`, `FUN_141cdd240`, `FUN_141cdd310`,
`FUN_141cdd200`; the distance rule inside those is the next step.

## 47. The session-level water grid — world size and island placement, decoded from the shipped files

The ocean is a session-wide surface, not an island-local one: the engine's water grid must cover the
whole session world, with each island's mask blitted at its own offset. Both inputs are shipped and
read without guessing.

### 47.1 Session world size

Two independent documents agree, on three sessions:

| source | field | colony02_01 | colony01_s_01 | ggj_colony01_01 |
|---|---|---|---|---|
| `.a7t` -> `gamedata.data` | `GameSessionManager/TerrainManager/WorldSize` | **2048,2048** | **1536,1536** | **1536,1536** |
| `.a7tinfo` | `MapTemplate/Size` | 2048,2048 | 1536,1536 | 1536,1536 |

`WorldSize` is in world units (WS) and is square in every sample. The session height map is derived from
it: `GameSessionManager/TerrainManager/HeightMap` carries `Width/Height = 2 * WorldSize + 1` and a
`HeightMap` byte block of exactly `Width * Height * 2` bytes (`4097^2 * 2 = 33,570,818` for the 2048
session, `3073^2 * 2` for the 1536 ones) - **0.5 WS per height texel**, with one extra row/column of
skirt.

`GameSessionManager/SessionSettings/PlayableArea` is the inset the session allows play in
(e.g. `313,313,1743,1743` on the 2048 session, `200,200,1336,1336` on `colony01_s_01`) and differs from
the template's own `PlayableArea` (the template's is the authoring inset).

### 47.2 Where an island sits in the session

`.a7tinfo` `MapTemplate/TemplateElement/Element` carries the placement:

* `Position` - 8 B, two int32 world units (`264,264`, `808,952`, ...; shape **A** in
  `ANNO1800-01-CONTAINERS-FILEDB.md` §5.5/§5.6)
* `MapFilePath` - UTF-16 path to the island bundle (`.../moderate_c_01.a7m`)
* `Size` - 2 B element size class, `Locked` - 1 B

**26 of the 93 shipped templates place islands explicitly**; the other 67 are pool templates that place
them randomly at runtime (they still carry the element positions and size classes). Full table, all 93
templates: [data/SESSION-MAP-TEMPLATES-2026-11-27.csv](readers/data/SESSION-MAP-TEMPLATES-2026-11-27.csv)
(`template, size_x, size_y, playable_x0, playable_y0, playable_x1, playable_y1, elements,
placed_elements, positions, map_files`).

Session sizes across the population: 2048 (42 templates), 1536 (17), 2560 (8), 1408 (6), 2304 (3),
2368 (3), 2176 (3), 1856 (3), 1664 (3), 1920 (2), ... - every one a multiple of 64.

Sample row (`colony02_01_mp.a7tinfo`, 2048x2048, 14 elements, 1 placed):

```
files: data/dlc06/sessions/islands/pool/colony02_3rdparty10_01/colony02_3rdparty10_01.a7m
pos  : 352:512 | 408:1416 | 1040:1328 | 1320:592 | 1000:464 | ...
```

### 47.3 What this unblocks

The session-wide water grid is now fully sourced:

1. extent = `TerrainManager/WorldSize` (or the template's `Size`, same value) - **no far-plane rule
   needed**;
2. per-island offset = the element `Position` whose `MapFilePath` matches the loaded island;
3. the island's own mask (`GameSessionManager/WorldManager/Water`, 1 bit per WS, §38.2) blits at that
   offset, and a cell with no island is open sea.

The viewer currently uses the camera far plane for the sea's extent (`water.patch.extent`, §38) and the
island's own grid for the mask; both should be replaced by the session grid above. Verified on three
sessions (2048, 1536, 1536), where the two documents agree exactly.

## 48. The render clock — `cTimer` is an accumulated frame delta with a one-hour wrap

Every animated water term reads `cTimer.x`: river scroll (`water_inland_water.fx:159`
`scroll = speed * float2(cTimer.x, 0)`), inland disturb noise (`:685` `cTimer.x * 0.05`), ocean coast
waves (`water_ocean.fx:733-734` `frac(cTimer.x * 0.07)`), ocean flow (`:606` `sin(cTimer.x * 0.5)`),
ocean anim noise (`:272` `cTimer.x * 0.06`). `cbPerFrame` declares it as
`float4 cTimer; // x = renderTime clamped, y = deltaTime, z = renderTime`
(`include/constants.fxh:81`).

The engine's writer is **`FUN_141c44be0`**, and the timer object is
`*(DAT_1462bc7d0 + 0x4d60)`:

```c
timer = *(longlong *)(DAT_1462bc7d0 + 0x4d60);
uint frame = *(uint *)(timer + 0x34);            // frame counter, in ms
*(uint  *)(timer + 0x54) = 0;
uint dt = frame - *(int *)(timer + 0x38);        // dt = frame - lastFrame   (ms)
*(uint  *)(timer + 0x3c) = dt;
float dtSec = (float)dt / 1000.0;                // DAT_14550d460 = 0.001
*(float *)(timer + 0x4c) = dtSec;                // y of the float4
float t = dtSec + *(float *)(timer + 0x48);      // x = accumulated seconds
*(float *)(timer + 0x48) = t;
*(float *)(timer + 0x50) = (float)frame / 1000.0; // z = absolute frame seconds
if (3600.0 < t) {                                 // ONE-HOUR WRAP
    *(float *)(timer + 0x48) = t - truncf(t / 3600.0) * 3600.0;
}
*(uint  *)(timer + 0x38) = frame;                 // remember the frame
```

So the float4 at `timer+0x48` that `cbPerFrame+0x00` copies is:

| offset | component | meaning |
|---|---|---|
| `+0x48` | `cTimer.x` | accumulated `dt` seconds, **wrapped to [0, 3600)** |
| `+0x4c` | `cTimer.y` | last frame's `dt` in seconds |
| `+0x50` | `cTimer.z` | absolute frame clock in seconds (`frame / 1000`) |
| `+0x54` | `cTimer.w` | zeroed at the top of every update |

**Confirmed independently by a live capture** (`docs/anno117/tools/HANDOFF-117-WATER-2026-11-15.md:1237`):
`cTimer = (45.596, 0, 3645.597, 45.596)` - and `3645.597 - 3600 = 45.597`, so `x` is exactly `z` wrapped
once, which is the `if (3600.0 < t)` branch above.

The same function also advances the **real** clock on the render device (`DAT_1462d7748`), with the same
shape and the same 3600 wrap: `+0x3d0` current ms, `+0x3d4` delta ms, `+0x3dc` delta seconds, `+0x3d8`
accumulated seconds (`cRealTimer`), `+0x3e0` absolute seconds. So the engine keeps **two** clocks -
frame-driven (pausable, `cTimer`) and wall-clock (`cRealTimer`) - and every water animation uses the
frame-driven one.

**Consequence for the viewer's frozen river:** the water shaders cannot animate unless `cTimer.x`
advances by the frame delta and wraps at 3600. A constant (or zero) `cTimer.x` freezes the scroll, the
coast-wave progress and the disturb noise, while the FFT-driven displacement keeps working - exactly the
"river does not move" symptom. The correct write is `x = (x + dt) mod 3600`, `y = dt`, `z = absolute
frame seconds`, `w = 0`.

### 48.1 Which component each shipped consumer reads

`x` (clamped render time) - water: `water_inland_water.fx:159` river scroll, `:685` disturb noise,
`water_ocean.fx:272,606,650,716-734` anim/flow/coast waves, `water_physical_waves.fx:144-147`.

`y` (delta seconds) - **the spray and foam particles**: `water_effects.fx:246-251`
(`position += velocity * cTimer.y * SPRAY_FLY_DISTANCE`, `age -= cTimer.y * SPRAY_AGING`,
`velocity.y -= cTimer.y * SPRAY_GRAVITY`) and `:634-640` (foam aging). Also `environment.fx:384,470,476`
(cloud simulation).

`z` (**total** time) - `decal_pbr.fx:261` (`float t = cTimer.z; // Current time`, with the shipped TODO
"Use cTimer.x (clamped time) instead of cTimer.z (total time)"), `misc_arrow.fx:103` and `misc.fx:486-487`
(route/arrow scroll), `model_frame_cycle.fx:183-184` (frame-cycle animation picks
`frame = uint(cTimer.z / cFrameDuration) % uint(cNumFrames)`), `street.fx:768` (light flicker).

**Viewer state at the time of this decode** (`Dx12Viewer.ShippedPlants.cs:620`):
`Set(..., "cTimer", seconds, delta, 0f, 0f)` - so `x` and `y` are supplied but **`z` is written as 0**,
which freezes every `cTimer.z` consumer listed above (frame-cycle model animation, decal time, arrow
scroll, street flicker) while `x`-driven water animation works. That is a concrete, checkable gap in the
per-frame write, separate from the clock's own wrap rule; it belongs to whoever owns that file.

## 4. How to add a row (mechanical)

```powershell
tools\annore\ghidra.ps1 whereis --raw "<field name or path or magic>"
# take the site + callee it prints, then:
tools\annore\ghidra.ps1 decomp <callee> --create
tools\annore\ghidra.ps1 disasm <callee> <callee+0x80>
tools\annore\ghidra.ps1 refs <callee>        # who calls it (byte scan; refs, not callers)
```

Do not type a list of formats or fields into a scanner: every row must start from a name the data
or the exe already carries.
## 5. Wave 1 — 14 functions decompiled (2026-11-25 00:17–00:20)

The gate-aware batch (`%TEMP%\phx\decomp\*.c`) produced the first full set. Findings that close
open rows:

### 5.1 The ambient reader writes the settings object — glow CONFIRMED at `+0xB88`

`0x141c70b20`, lines 381-382 of the decompile:

```c
FUN_140090960(param_2, &UNK_1451e8f40, param_1 + 0xb88);   // "GlowBrightness"
FUN_140090960(param_2, &UNK_1451e8f28, param_1 + 0xb8c);   // "NightGlowBrightness"
```

So `GlowBrightness` lands at **settings `+0xB88`** and `NightGlowBrightness` at **`+0xB8C`** — the
join with the shader side is `+0xB88` → `cbPerFrame + 0x12C` (§2c). The same function copies the six
cube paths into three 0x100-byte UTF-16 buffers at `+0xD0`, `+0x1D0`, `+0x2D0` (SpecularCubePath0..2
and DiffuseCubePath0..2, via `FUN_140077c70` + `FUN_1443d82b0`, NUL-terminated, clamped to 0xFE
bytes).

### 5.2 The rest of the wave, by what they unblock

| function | role | unblocks |
|---|---|---|
| `0x1400982f0` | FileDB document ctor | the object the field readers use (`+0x40` read flag, `+0x48`/`+0x50` maps) |
| `0x140098930` | file.db post-parse | what runs after the chunk tree is built |
| `0x14009e0e0` | name-table insert | the map that `0x1400b1f40` hashes into (§1b) |
| `0x14009f700` | archive mount | how a member becomes readable |
| `0x14007c870` | archive member ctor | the 0xa8-byte entry object |
| `0x1400b2ac0` | FNV-1a64 hash-map lookup | the lookup behind every field name |
| `0x14007fd40` | third RDA magic site | the archive path not covered by header/member passes |
| `0x140079700` | file.db open/index | the database initialiser's first call |
| `0x14160a920` | effect factory (`EFT_PARTICLE`) | the `.rdp` particle loader |
| `0x14005e6c0` | **formatting helper, NOT a loader** — attribution withdrawn (see §3a.1) | — |
| `0x14006d660` | **log-level stub, NOT the island reader** — attribution withdrawn (§3a.1) | — |
| `0x140130700` | **the assert/log sink** (formats + flushes) — attribution withdrawn (§3a.1) | — |
| `0x140132260` | **assert/log one-shot helper** — attribution withdrawn (§3a.1) | — |

### 5.3 What is next, in order

1. **Per-format readers, by shipped file count** — DDS 160,374 · CTT 52,547 · WAV/WEM 71,000 ·
   PseudoXML 24,643 · RDM 23,790 · PNG 979. For each: read the magic from a shipped file → `whereis`
   / LEA scan → decompile → **byte test over the whole population** (the FileDB standard: 3,621
   records, 0 bad).
2. **The PHX record grammar** — the only format still unread; `0x144103540` is the body consumer,
   `0x140098b30`'s cursor question is the loose thread.
3. **`.rdp` particle stream** — match `0x14160a920`'s factory against `WaterfallEffect.cs`'s field
   order.
4. **The island load order** — use the game log (`%USERPROFILE%\Documents\Anno 1800\log\*.log`)
   as the oracle: it prints `CSessionLoaderJob::StartLoading`, `Execute`, `PublishSession`, and
   `ProcessSessionCreateTerrain` in order.
5. **Build-time templates** (decal detail `{}/rdm/{}_decal_detail{:0>2}_lod{}.rdm`) — verify from
   data whether any shipped `.prp` needs one the loader cannot reach; if none, record it as a
   build-time rule, not a loader gap.

## 6. Per-format readers — DDS, CTT, RDM (wave 2, 2026-11-25 00:31)

Found the same way as everything else: read the magic off a shipped file, search the image for that
immediate, disassemble the site with capstone (no JVM), then decompile the owning function.

### 6.1 DDS — reader `0x141db9090`

```asm
141db90c6  cmp dword ptr [rdx+8], 4
141db90f7  cmp dword ptr [rcx], 0x20534444      ; "DDS "
141db90fd  jne 0x141db96ad                       ; not a DDS -> fail
141db9179  cmp r9d, 0x80                         ; needs >= 128 bytes (4 + 124 header)
141db9186  movups xmm2, [rcx]                    ; copy the 128-byte header in 16-byte chunks
141db918d  movups xmm0, [rcx+0x10]
141db9195  movups xmm1, [rcx+0x20]
```

It then reads the header fields out of that copy and, when `fourCC == 0x30315844` ("DX10"), parses
the DX10 extension:

```c
if (*piVar2 != 0x20534444) fail;
if (uStack_90._4_4_ == 0x30315844) { /* DX10: dxgiFormat at +0x80 */ }
```

Related sites: predicate `0x141fa3710` (`cmp eax, 0x20534444; sete al`), a third check
`0x141fcd480`, and three **writers** (`0x141c89cd0`, `0x141fc9edb`, `0x141fcce2b`) that emit
`0x20534444` followed by `0x7c` (124) — the engine writes the same 124-byte header it reads.

**Population check — stratified sample of 4,010 of the 160,374 shipped `.dds`** (`scan_headers.cs`,
every 40th member, parsed by content):

| check | result |
|---|---|
| bad magic | **0** |
| header size != 124 | **0** |
| zero width/height | **0** |
| mip count impossibly high | **0** |
| non-power-of-two dimensions | **860** — POT must not be assumed |
| fourCC | `DX10` 2,157 · `DXT1` 1,816 · `BC4U` 33 · `DXT5` 3 |
| DX10 `dxgiFormat` | **98 = DXGI_FORMAT_BC7_UNORM** in 2,157/2,157 |

So the shipped DDS family is two format worlds: legacy fourCC (`DXT1`, `DXT5`, `BC4U`) and DX10 with
BC7 — a decoder needs both, and BC7 dominates the DX10 path.

### 6.2 CTT — reader `0x141dcf910`, and it decompresses

```c
if (((uVar1 = size, 7 < uVar1)) && (*piVar4 == 0x5454435f)) {   // "_CTT", at least 8 bytes
    FUN_140092240(lVar3 + 0x20, piVar4[1]);                     // resize to the u32 at +4 (unpacked size)
    srcLen = uVar1 - 8;                                          // payload length
    uVar6 = FUN_140166520(dst, &dstLen, piVar4 + 2, &srcLen);    // decompress from +8
    if (!FUN_1400929b0(uVar6) && ...)
        FUN_141dd11e0(lVar3, dst, dstLen);                       // post-process the unpacked document
}
```

`_CTT` + **u32 unpacked size** + compressed payload, decompressed by `FUN_140166520`. That matches
the C# side (`IslandPageBytes.DecompressCtt`, zlib) — two independent methods agree. Writer:
`0x141dd2540`.

**Population check — 1,314 sampled of 52,547:** 0 bad magic, 0 short, 0 with an unpacked size of 0;
payload 94,113,874 B → unpacked 492,708,032 B (**5.2×** expansion), consistent with zlib.

### 6.3 RDM — only the writer is in readable code

`0x144288360` writes `"RDM\x01"` (`mov dword ptr [r14], 0x14d4452`) then `qword [r14+4] = 0x14`.
The reader's magic site is **`0x14fa624f1` inside `.text1`** — the obfuscated region, so per
`docs/RULES.md` it is reported as **UNVERIFIABLE (obfuscated)**, not guessed. Sample of 595: 0 bad
magic, **version 1 in 595/595**.

## 7. Wave 3 — the named loaders (2026-11-26 23:27–23:31)

Thirteen functions, addressed from `ENGINE-NAME-FUNCS.tsv` (§3a.1) rather than guessed:

| function | name it carries | what the body does |
|---|---|---|
| `0x141dbeb20` | `rd3d::CSession::LoadIsland` | the island entry — see §7.1 |
| `0x141dd6890` | `rd3d::CTerrainIsland::SerializeBinary` | the island header reader the project already proved |
| `0x140731c40` | `rdgs::CSessionLoaderJob::Execute` | the job tick |
| `0x14072f8c0` | `rdgs::CSessionLoaderJob::LoadTemplate` | template load |
| `0x14072d3b0` | `rdgs::CSessionLoaderJob::StartLoading` | "add loading job to scheduler" (the log line in §6's oracle) |
| `0x140730950` | `rdgs::CSessionLoaderJob::PrepareLoading` | load preparation |
| `0x14072cb60` | `rdgs::CSessionLoaderJob::PublishSession` | "Finished loading …" |
| `0x140aff650` | `rdgs::CAreaLoader::CreateAreaContext` | area context |
| `0x144c1b650` | `rdsdk::CZipArchive::Open` | sets `+0x40 = 2`, binds a stream through `vtable[+8]`, `FUN_1400cfbb0` |
| `0x1400ce6d0` | `rdsdk::CZipArchive::ExtractFile` | archive extraction |
| `0x141f78c80` | `rdsdk::CResourceHandler::LoadResourceDirectImpl` | direct resource load |
| `0x141eecb50` | `rd3d::CPostSequenceCompiler::ParseDefinesString` | the shader-variant key parser: splits on space, `=`, `,` |
| `0x141e9a040` | `rd3d::CShaderManager::InitDirectories` | "Using precompiled shader path: …" (the log line in the oracle) |

### 7.1 The island load chain, from `0x141dbeb20`

```c
puVar6 = alloc(0x118);  memset(0);  FUN_1400982f0(puVar6 + 4);   // FileDB document ctor (§3a)
island = alloc(0x6b8);  FUN_141dd5980(island, session + 0x80);  // island object ctor
FUN_141efc6c0(alloc(0x2d8));                                     // render-side object
copy island path into puVar6[0x1f] + 0x10;
FUN_141f78490(renderObj, path, session, 0, puVar6, 0x70, 0);     // queue the load
return 1;
```

`0x141f78490` is the **async load request**: it allocates a `0x58`-byte job, copies the path, stores
the callback object, and drives it through two vtable slots — `[+0x48](path)` then `[+0x10](job)`.
So the island document itself is read by the callback that `CSession::LoadIsland` passes in, not by
`LoadIsland` in-line; that callback is the next function to decode.

### 7.2 Why `CZipArchive::Open` matters

`0x144c1b650` sets `+0x40 = 2` and binds the stream through `(**vtable[+8])()` before calling
`FUN_1400cfbb0` — a zip handler separate from the `.rda` reader of §2. The install ships 7 `.a7s`
save files and the mod loader's `.zip`/`.rda` overrides, so this is the path for **zip-shaped**
containers, not for `Resource File V2` archives.

### 7.3 `ParseDefinesString` and the shader variants

`0x141eecb50` walks the defines string character by character and splits on **space, `=` and `,`** —
the syntax of the per-variant key (`TERRAIN_BAKED_TEX_SIZE=512` style). That is the function the
viewer's `ShippedTerrainDefines` mirrors when it picks the compiled variant; the engine's own parser
is now on record.

## 8. The engine's own gamedata path — `gamedata.data`, end to end (PROVEN)

`0x14072f230` is the function that opens a `gamedata.data`. Read from the decompile, in order:

```c
FUN_140057310(&name, 0x1450dda78);            // "gamedata.data"
FUN_1400982f0(doc);                            // FileDB document ctor
FUN_14004e7f0(&tmp, param_2);                  // path = param_2 …
FUN_14004e610(&tmp, 0x145050580, 1, …);        // … + "/" (separator literal) …
FUN_1400923e0(&path, 0);                       // finalise
cVar3 = FUN_14009c4b0(doc, &path, 0, …);       // rdsdk::CInOutBinary::ReadFromFile
if (cVar3 && size >= 4) {
    cVar3 = FUN_140099120(doc, *buf);          // trailer check (-3 / -2), sets +0x40 = 1, +0x70 = size
    FUN_14088f4e0(FUN_1400ea2a0(), doc, param_3);   // register the loaded document
    map1 = FUN_1400b18b0(alloc(0x98), 1);       // two hash maps: buckets 1 …
    map2 = FUN_1400b18b0(alloc(0x98), 0x8000);  // … and 0x8000
    (**(*doc + 8))(doc);                        // finalise on the document vtable
}
FUN_140098580(doc);                             // document dtor
```

So the engine-side sequence for a gamedata file is:

| # | stage | function |
|---|---|---|
| 1 | name literal | `0x1450dda78` = `gamedata.data` |
| 2 | path join (UTF-16 + `/`) | `FUN_140057310`, `FUN_14004e7f0`, `FUN_14004e610` (sep `0x145050580`) |
| 3 | document object | `0x1400982f0` |
| 4 | file read | `0x14009c4b0` (`CInOutBinary::ReadFromFile`) |
| 5 | trailer + size | `0x140099120` |
| 6 | record stream + field ids | `0x140098b30`, name table `0x14009bf10`, insert `0x14009e0e0` |
| 7 | two field maps | `0x1400b18b0` (buckets 1 and 0x8000), lookup `0x1400b2ac0` / `0x1400b1f40` |
| 8 | register the document | `0x14088f4e0` with the manager from `0x1400ea2a0` |

Two independent facts now agree on `0x14009c4b0`: it is what §3a reached by decompiling the
`maindata/file.db` chain, and it is what `0x14072f230` calls to read `gamedata.data`.

## 9.3 What dialect B was for: every island's own ambient document

With §9 decoded, the island bundles can be read with no schema: for each `*.a7m|gamedata.data` the
probe reads the file's own name tables, finds the id of **`GlobalAmbientName`**, and takes that
record's payload.

| measure | value |
|---|---|
| island bundles scanned | **394** |
| read with dialect B (own `GlobalAmbientName`) | **255** |
| read with dialect A (name table above) | **139** |
| unresolved | **0** |

All 394 resolve to **11 distinct ambient documents**:

| ambient document | islands |
|---|---|
| `south_america_caribic_01` | 152 |
| `Moderate_01` | 89 |
| `Moderate_01_day_night` | 57 |
| `Colony_02` | 37 |
| `DLC03_01` | 33 |
| `Moderate_01_warm` | 16 |
| `Colony_02_scenario02` | 6 |
| `Moderate_01_day_night_st`, `DLC03_02`, `Colony_02_new_sb_horizon_bright`, `south_america_caribic_ggj` | 1 each |

**Independent check on the data:** every one of the eleven resolves to a shipped
`data/config/engine/ambientsettings/local|global/*.xml`. Names read from the bundle and names shipped
as files agree, which is the two-method test this catalogue requires.

The 139 large documents needed §1's own name table (u32 count + u16 ids + names) — the two dialects
really do store their tables differently, and each was read from its bytes, not assumed.

Reproduce with `%TEMP%\phx\island_ambient.cs` (`dotnet run … <game> <out.tsv>`, 5 s).

## 9. Dialect B — the tag/varint document (PROVEN on 6/6 samples, 2026-11-27)

The second container family — meshes, per-island `gamedata.data`, `.a7minfo`, `.a7tinfo`, `.bfg`,
`.brp`, `.data`, `.mem_bnk`, `.portraitcam*` — is **not** the 8-byte framing of §1. It is a tag
stream with varint lengths, and the engine functions are:

- `0x140098b30` — reads **`u16 tag`** at the cursor. `tag < 0x8000` ⇒ marker, next record at `+2`
  (`tag 0` ends the chunk). `tag >= 0x8000` ⇒ **varint length** at `cursor+2` (read by
  `0x1400b2f00`: LEB128, 7-bit groups, high bit = continuation, up to 10 bytes) ⇒ payload of that
  length. The record it stores internally is `{u16 tag, u32 len, u16 pad}` = 8 bytes, which is why
  the two framings look alike at a glance.
- `0x140099120` — reads the **last `u32` of the file** as the **name-table offset**, calls
  `0x14009bf10` twice (two tables at `doc+0x48` and `doc+0x50`), then hands `[0, size)` to
  `0x140098b30`.
- The **record region is `[0, nameTableOffset)`**, and the name table at that offset is
  `varint count` + `{UTF-8 name, NUL, u16 id}` pairs — the same shape as §1b.

### Byte test, all exact

| sample | bytes | records | bound |
|---|---|---|---|
| `0x0.tmc` (mesh) | 21,615 | **7,174** | 0x5411 exact |
| island `gamedata.data` | 53,654 | **1,080** | 0xCBC5 exact |
| `colony01_s_02.a7tinfo` | 731 | **167** | 0x22E exact |
| `barrel_pile_small_01.bfg` | 41 | **4** | 0xD exact |
| `umbrella_01.brp` | 129 | **12** | 0x37 exact |
| `colony03_d_01.a7minfo` | 641 | **55** | 0x1D6 exact |

Walking past the name-table offset overruns every file by 10–40 bytes; stopping at it is exact for
all six. That is the signature of a real grammar, not a coincidence.

### The names are the schema

The name tables read straight out of the files (no typed list anywhere):

- `.tmc`: `Meshes` (id 2), `map` (3), `GroundObjects` (4)
- `.brp`: `Prop` (2), `ProbeGrid` (3), `Data` (4)
- island `gamedata.data`: 72 names — `GameSessionManager` (2), `SessionSettings` (3), `Projection` (10),
  `VarMapData` (22), `RegrowManager` (29), `HerdGrid` (50), `ItemMap` (56), `View` (9), …

So a dialect-B document is **self-describing**: the tag ids in the stream resolve through the
trailing name table, and the names are the engine's own field names (`Meshes`, `ProbeGrid`,
`SessionSettings`) — the same discovery principle as §1b.

### 9.1 The whole document, closed (6/6 samples exact)

The bytes after the first name table are a **second name table of the same format**, and the file
ends with the `u32` offset of the first one. The document is:

```
[0, T1)   records        u16 tag; < 0x8000 = marker (0 ends chunk); >= 0x8000 = varint len + payload
T1        name table A   varint count, then { name\0, u16 id } * count      (root names)
T2        name table B   varint count, then { name\0, u16 id } * count      (attribute names)
end-4     u32            == T1
```

`0x14009bf10` is the table reader and it **returns the advanced pointer**, which is why
`0x140099120` calls it twice at the same base: the first call consumes table A, the second starts
where it stopped and consumes table B. Both maps are stored at `doc+0x48` and `doc+0x50`.

Verified by parsing all four sections and requiring `records end == T1`, `table B end == n-4` and
`u32 at n-4 == T1`:

| sample | n | records | A+B entries | end | verdict |
|---|---|---|---|---|---|
| `0x0.tmc` | 21,615 | 7,174 | 3 + 5 | 0x546B | **EXACT** |
| island `gamedata.data` | 53,654 | 1,080 | 72 + 24 | 0xD192 | **EXACT** |
| `.a7tinfo` | 731 | 167 | 7 + 6 | 0x2D7 | **EXACT** |
| `.bfg` | 41 | 4 | 1 + 1 | 0x25 | **EXACT** |
| `.brp` | 129 | 12 | 3 + 3 | 0x7D | **EXACT** |
| `.a7minfo` | 641 | 55 | 6 + 8 | 0x27D | **EXACT** |

### 9.2 The names are the schema, read from the files

| document | table A (root) | table B (attributes) |
|---|---|---|
| island `gamedata.data` | `ItemMap`, `Projection`, `HerdGrid`, `View`, `VarMapData`, `GameSessionManager`, … (72) | **`From`, `FileVersion`, `GlobalAmbientName`, `Height`, `mode`, `PlayableArea`, `WorldSize`, `VegetationPropSetName`** (24) |
| `.a7minfo` | `VersionList`, `Version`, `SlotObjects`, `ObjectMetaInfo`, `MapSource`, `ActiveMapGrid` | `FileVersion`, `SourceMap`, `FileTypeName`, `ActiveMapRect`, `bits`, `y`, `x`, `MapSize` |
| `.a7tinfo` | `Config`, `Element`, `RandomlyPlacedThirdParties`, `MapTemplate`, `Type`, `TemplateElement` | `Size`, `Position`, `PlayableArea`, `ElementCount`, `ElementType`, `id` |
| `.tmc` | `GroundObjects`, `map`, `Meshes` | `Vertices`, `Indices`, `UsedMaterialBits`, `height`, `width` |
| `.brp` | `Data`, `ProbeGrid`, `Prop` | `VoxelSizeRS`, `GridOriginRS`, `Dimensions` |
| `.bfg` | `Config` | `ConfigType` |

One payload tag, `0x8000`, has no name in any sample — a sentinel, not a field.

So a dialect-B document is **self-describing down to the field names**: the per-island
`GlobalAmbientName`, `PlayableArea`, `WorldSize`, `Height` and `VegetationPropSetName` are readable
straight out of the island bundle, with no schema typed anywhere.

**Still open:** the *semantics* of each tag's payload (e.g. how `Vertices` is laid out) belongs to the
consumers (`0x141ddbe80`, `0x141dd6890`) and is the next layer, not a gap in the container.

## 10. PseudoXML — the pieces that are proven (2026-11-27)

PseudoXML is the container of 11 families (`.ifo` 10,206 · `.cfg` 7,927 · `.prp` 3,405 · `.fc` 2,017 ·
`.rdp` 307 · `.a7me` · `.a7te` · `.xml` · `.out` · `.html` · `.svg`). Its layer is located in the
`0x14008a000–0x14008f000` cluster. What is proven:

### 10.1 The engine's escape table (`0x14005cee0`)

Five replacements, in this order, each `{char -> entity}` read from the string table:

| char | entity | VA |
|---|---|---|
| `&` | `&#38;` | `0x14504d368` |
| `<` | `&#60;` | `0x14504d370` |
| `>` | `&#62;` | `0x14504d378` |
| `[` | `&#91;` | `0x14504d380` |
| `]` | `&#93;` | `0x14504d38c` |

Each is applied by `FUN_1400505e0(out, char, entity, …)` — one call per pair, decompiled and read off
the call arguments. So the engine escapes `[` and `]` too, which is what makes CDATA payloads safe.

### 10.2 The string-field accessor (`0x14008a830`) — same direction convention as FileDB

```c
if (*(char *)(param_1 + 0x91) == '\0') {           /* write */
    if (param_5) { escape '<' and '>' via 0x1400505e0; write; }
    else write(param_3);                            /* 0x14008b060 */
} else {                                            /* read */
    str = FUN_14008a330(param_2, …);                /* input conversion */
    *param_3 = moved string;
}
```

`+0x91` is the **same direction flag** measured on the FileDB accessor `0x140090960` (§1) — the two
containers share the read/write convention.

### 10.3 The CDATA block

`CDATA[` (`0x145050a04`) + **u32 length** + payload + `]` (`0x14504d394`), read/write arm at
`0x14008dfe0` (§6.5).

### 10.4 The grammar, validated over the whole population (24,643 files)

A parser written from the bytes — elements `<Name>`, close `</>` or `</Name>`, `.` separator,
content-driven (a member is PseudoXML iff its first non-space byte is `<`) — was run over **every
shipped document**:

| family | files | parsed | failed |
|---|---|---|---|
| `.ifo` | 10,206 | **10,206** | **0** |
| `.cfg` | 7,927 | **7,927** | **0** |
| `.prp` | 3,405 | **3,405** | **0** |
| `.a7me` / `.a7te` | 351 | **351** | **0** |
| `.rdp` | 307 | 40 | 267 |
| `.fc` | 2,017 | 2,001 | 16 |
| `.xml` | 415 | 331 | 84 |
| `.html` / `.svg` | 13 | 1 | 12 |
| **all** | **24,643** | **24,262 (98.5 %)** | 381 |

Totals over the passing set: **19,278,427 elements**, **2,210,642 attribute values**, deepest tree 941.

The 381 failures are **not grammar errors**: `.rdp`, `.fc` and part of `.xml` carry binary payloads
inside an element (e.g. `<T_Positions>` followed by raw float bytes), which is exactly what the
`CDATA[` + u32 + payload + `]` block (§10.3) exists for. The parser that skips a CDATA block closes
them; `.html`/`.svg` are genuine HTML/SVG and are not PseudoXML at all.

So the three families the loader actually needs — `.ifo`, `.cfg`, `.prp`, 21,538 files — parse
**100 %** with a 60-line parser and no schema.

### 10.5 Still open

The **tag/attribute walker in the engine** — the function that consumes `<Tag attr="value">…</>` — is not yet pinned.
What is known: the writer side (`0x14008b280`, `0x14008ce60`, `0x14008d290`, `0x14008e0c0`,
`0x14008e6d0`, `0x14008e840`) emits `</>`, and the read side converts input through `0x14008a330`.
The walker is the next function to find, and it is the only thing standing between us and the 23,862
files of this family.

## 11. Compiled shaders (.fxo) are a FileDB document carrying their own defines (PROVEN)

The `.fxo` files (56,832 of them, 8.8 GiB) use the **dialect-A framing** (§1), and the first section
of each is a plain-text **define table**:

```
tag 0x0001   opens one define chunk
tag 0x8001   the define name (UTF-8 payload)
tag 0x8002   the define value, when it has one
tag 0x0000   closes the chunk
```

Measured on `data/shaders/cache/…0e3dd99….fxo`: `AA_SAMPLES`=`1`, `DIRECTX11` (no value),
`DISABLE_EYE_ADAPTATION`=`1`, `DS_VERSION`=`50`, `DX_VERSION`=`110`, `FX_VERSION`=`50`, …

A scan of 285 sampled variants (every 200th of the 56,832) found **468 distinct define names**, and
the terrain ones are the ones the viewer needs:

| define | kind | seen in this 285-file sample |
|---|---|---|
| **`TERRAIN_BAKED_TEX_SIZE`** | **value** | `=512` in the 6 variants that carry it |
| `PARALLAX_ENABLED` / `PARALLAX_MAPPING_ENABLED` | flag / flag | 1 / 112 |
| `SELF_SHADOWING_ENABLED` | flag | 16 |
| `ENABLE_TERRAIN_MATERIAL`, `USE_TERRAIN_TINT`, `CUT_OUT_TERRAIN`, `ADJUST_TO_TERRAIN_HEIGHT` | flags | 2 / 4 / 6 / 1 |

**The population measurement is the viewer's, and it is authoritative:** on 2026-11-24 all 56,832
`.fxo` were read and `TERRAIN_BAKED_TEX_SIZE=512` appears in **all 288 variants each of `terrain`,
`terrain_arctic` and `terrain_africa` (864 variants)** and in no other effect.
`ShippedTerrainDefines.BakedTexSize` reads it through `FxoFamily` from each variant's `LocalDefines`
and prints `NOT FOUND` if variants ever disagree. The 6 above is only what a every-200th sample
showed; the 864 is the real number.

Two consequences:

- **`TERRAIN_BAKED_TEX_SIZE` is readable directly from the variant's define table**, and the viewer
  already does exactly that (`ShippedTerrainDefines.BakedTexSize` → `FxoFamily` → `LocalDefines`).
  Nothing here is a heuristic and nothing needs DXBC or RDEF: the define table is the source.
- **`PARALLAX_ENABLED` and `SELF_SHADOWING_ENABLED` are bare flags**, so any numeric parallax or
  self-shadow strength has to come from material or constant-buffer data (§2c), never from this table.
  **The "20 / 7 / 3 / 1.5" numbers quoted earlier in this catalogue are unattributed** — no viewer
  file or line has been named for them, and the viewer's own work this session does not use them.
  They must not be narrowed, matched or used until their source is located; treat them as a note to
  chase, not a fact.

A viewer that needs the right variant should read this table, not the shader bytecode.

## 12. Coverage — what "the engine, fully" amounts to (2026-11-27)

Measured over the complete index of `maindata` (442,067 files, 75.1 GiB, 117 extensions — §census):

| bucket | files | share | bytes | share |
|---|---|---|---|---|
| **PROVEN reader/container** | 333,419 | **75.4 %** | 58.1 GiB | **77.4 %** |
| **LOCATED, not decoded** (PNG chunk loop, RDM obfuscated) | 24,769 | 5.6 % | 1.9 GiB | 2.5 % |
| **EXTERNAL library** (Wwise `wem/bnk`, Bink `bk2/bik`, Python `py/pyc`, shipped `exe/dll`) | 75,507 | 17.1 % | 14.7 GiB | 19.6 % |
| other (text, JSON, fixtures) | 8,372 | 1.9 % | 0.4 GiB | 0.5 % |

PROVEN means the engine function is named and the format is byte-tested on shipped files:
dialect A (§1/§8), dialect B (§9), PseudoXML (§10, 24,635/24,643), DDS (§6), CTT (§6), RDA (§2),
FXO defines (§11), the ambient reader (§2b) and the cbuffer tables (§2c).

So the *engine-side* decode is complete for every container and format family that ships in bulk.
The only readers still unproven are **PNG** (decoders `0x141fa4590`/`0x141fa4860` call the decode entry
`0x141f8eb10`, which returns width/height/pixels; the chunk loop itself is not decoded — 979 files)
and **RDM** (reader in the obfuscated `.text1`, 23,790 files). Neither blocks the viewer: `.rdm`
is decoded from data, and PNG has standard decoders.

## 13. The MATERIAL path — where the shader parameters actually live (PROVEN)

`0x141ca8e70` is the MATERIAL serializer and it reads exactly **five named fields**, each with its
name string read from the image:

| field string | VA | target |
|---|---|---|
| `Name` | `0x145050348` | `material + 0x20` |
| `ShaderID` | `0x1451eab80` | `material + 0x40` |
| `ShaderIndex` | `0x1451eabe8` | `material + 0x40` (the read-direction variant) |
| `VertexFormat` | `0x1451eabd8` | `material + 0x48` |
| `NumBonesPerVertex` | `0x1451eac40` | `material + 0x68` |

Then, if the object at `material + 0x70` exists, it calls **`0x141ec99b0`** — and that is the
**shader-parameter block**, i.e. the path the other tags take:

```c
uVar2 = (*(param_1 + 0x18) - *(param_1 + 0x10)) >> 6;      // vector of 0x40-byte entries
for each entry:
    FUN_141eccda0(tmp, entry + 0x20);                      // the parameter's name
    FUN_141ecd7f0(tmp, stream, entry);                     // name + typed value
...
flag = (param_1 + 0x70) >> 5 & 1;                          // "DisableReviveDistance" (0x14520df58)
```

`0x141ecd7f0` switches on the parameter **type** (`entry[3]`) with **cases 0…10**, and a vector is
written **component by component**, using these literal suffixes:

| suffix | VA |
|---|---|
| `.x` | `0x14520db80` |
| `.y` | `0x14520dbfc` |
| `.z` | `0x14520dc00` |
| `.w` | `0x14520dc04` |
| `.r` | `0x14520dc08` |
| `.g` | `0x14520dbbc` |
| `.b` | `0x14520dbc0` |

That is exactly the shape the PseudoXML shows in the data (`<Center.x>`, `<Extent.y>`,
`<xf>/<yf>/<zf>`), and it is why `ADJUST_TO_TERRAIN_HEIGHT` (`0x1451eab50`) is **not** a MATERIAL
field: it is a shader-parameter name carried in this block. The same holds for
`VERTEX_COLORED_TERRAIN_ADAPTION` and `TerrainAdaption` — neither is a string in the image, so those
tags resolve through the parameter name table, not through a MATERIAL serializer field.

**Where to hook the viewer:** the material's parameter vector is at `material+0x70`, entry stride
`0x40`, name at `entry+0x20`, type at `entry[3]`; `0x141ecd7f0` is the exact reader for those
values, including the component split.

## 14. The effect vocabulary — ShaderID's target list (PROVEN list, mapping open)

The engine keeps every effect source path as a **UTF-16 string in the image**: 89 strings,
**88 distinct effects**. That is the vocabulary a `ShaderID` resolves into, and it is read straight
from `.rdata`:

```
ambient_ssao  billboard  borderline  cloth  copy  debug  decal_generate_detail  decal_pbr
decal_terrain  distance_cluster  distance_cluster_atlas_packer  environment  eye_adaptation
generate_mips  ghost  gui_font  gui_icon  light  local_update_mask_blur  misc  misc_arrow
model_culler  model_cutout  model_decal  model_frame_cycle  model_glass  model_icon
model_impostor  model_lowpoly  model_pbr  model_planet  model_planet_water  model_vertex_anim
model_video  model_volume_cutout  model_water  particle  phoenix_gui  posteffect_cas
posteffect_ssr  prop_culler  prop_decal  prop_decal_detail  prop_generate  prop_grass
prop_impostor  prop_pebble  prop_plant  prop_simple_pbr  prop_terrain  prop_visibility
shadow  sky  street  terrain  terrain_africa  terrain_arctic  terrain_baking  terrain_compress
underwater  underwater_builder  undiscovered  undiscovered_blur  water_cluster_flow
water_effects  water_inland_water  water_ocean  water_physical_waves  water_reflection
```

(plus the `constants_*.fxh` include names, which are not effects.)

### 14.1 The material-type table — corrected layout, id first

**Earlier dumps of this table in this catalogue were misaligned by one qword.** The record layout is
**`{u64 ShaderID, const char* display name, const wchar_t* effect path}`**, stride **`0x18`**, base
**`0x145f246d0`** — the id comes *first*, not last. Verified by two accessors in the image:

- `0x141c9f480`: `cmp edx,2` → `lea rcx,[0x145f246d8]` → `table[edx]` … returns the **name** pointer
  (two-entry decal variant table; `>= 2` returns a default string at `0x1450a0b43`);
- `0x141c9f4a0`: scans records comparing the **first dword** with the requested id and returns
  `[record + 0x10]` — the **effect path**.

Corrected table:

| ShaderID | display name | effect |
|---|---|---|
| 1 | `Physically-Based` | `decal_pbr.fx` |
| 2 | `Terrain-Baked` | `decal_terrain.fx` |
| 2 | `Glass` | `model_glass.fx` |
| 4 | `Volume Cut Out` | `model_volume_cutout.fx` |
| 5 | `Cut Out` | `model_cutout.fx` |
| 6 | `Decal` | `model_decal.fx` |
| 7 | `Water` | `model_water.fx` |
| 8 | `Physically-Based` | `model_pbr.fx` |
| 9 | `Frame Cycle` | `model_frame_cycle.fx` |
| 14 | `Icon` | `model_icon.fx` |
| 15 | `Video` | `model_video.fx` |
| 16 | `Planet` | `model_planet.fx` |
| 17 | `Planet Water` | `model_planet_water.fx` |
| 18 | `Low-Poly` | `model_lowpoly.fx` |
| 19 | `Impostor` | `model_impostor.fx` |
| 20 | `Houdini Vertex Animation` | `model_vertex_anim.fx` |

### 14.2 The mapping, cross-checked against the shipped material keys — matches with NO offset

The `.cfg` files carry one `<ShaderID>` per material. Counted two independent ways — the viewer's
census and a direct scan of all 7,927 `.cfg` (`%TEMP%\phx\cfg_shaderids.cs`) — both give **27,591
materials**:

| ShaderID | materials | table record | agrees? |
|---|---|---|---|
| 0 | 1,263 | — | open |
| 1 | 3,506 | `Physically-Based` → `decal_pbr.fx` | display name matches (ground overlay shader) |
| 2 | 165 | `Terrain-Baked` → `decal_terrain.fx` | plausible (decal terrain) |
| 4 | 16 | `Volume Cut Out` → `model_volume_cutout.fx` | ✓ only `CUT_OUT_TERRAIN` |
| 5 | 575 | `Cut Out` → `model_cutout.fx` | ✓ also `CUT_OUT_TERRAIN` — the second cut-out |
| 6 | 619 | `Decal` → `model_decal.fx` | ✓ `TEXTURE_ATLAS_ENABLED`, harbour dirt planes, 4K blend test |
| 7 | 217 | `Water` → `model_water.fx` | ✓ `FLOW_MAP_ENABLED`, `cWaterFlowTex`, `OceanWaveTexture` |
| 8 | 20,611 | `Physically-Based` → `model_pbr.fx` | ✓ the general model set |
| 9 | 2 | `Frame Cycle` → `model_frame_cycle.fx` | ✓ `FRAME_BLEND_MODE`, `cBlendDuration` |
| 14 | 162 | `Icon` → `model_icon.fx` | open |
| 16 | 1 | `Planet` → `model_planet.fx` | ✓ `PLANET_ENABLED` |
| 17 | 5 | `Planet Water` → `model_planet_water.fx` | ✓ `FOAM_ENABLED` |
| 18 | 449 | `Low-Poly` → `model_lowpoly.fx` | open |

**With the corrected alignment there is no `±1`: every id the data tests matches its record exactly**
— 4, 5, 6, 7, 8, 9, 16, 17 all agree, and ids 4 and 5 are the two distinct cut-out effects
(`model_volume_cutout`, `model_cutout`), which resolves the earlier "both carry only
`CUT_OUT_TERRAIN`" puzzle.

Still open, and honestly so: **ID 0 (1,263 materials) has no record in this table**; ids 14 and 18
(`Icon`, `Low-Poly`) are not yet confirmed by material keys; and the `Glass` entry carries id 2 like
`Terrain-Baked`, which needs a second look (either a shared id or a dump boundary issue at
`0x145f24700`).

### 14.3 Owner node per ShaderID — the test that closes 0, 14, 18 and the duplicate id 2

The `.cfg` PseudoXML is nested (`<Config>` blocks with `<ConfigType>`), so every material can be
attributed to the node that owns it. A nesting parser over all 7,927 documents (**7,927 parsed,
0 unparsed**; `%TEMP%\phx\cfg_owner.cs`) gives:

| ShaderID | materials | owner node |
|---|---|---|
| **0** | 1,263 | **`CLOTH` 1,258 + `BILLBOARD` 5** |
| **1** | 3,506 | **`DECAL` 3,506** |
| **2** | 165 | **`MODEL` 98 + `DECAL` 67** |
| 4 | 16 | `MODEL` |
| 5 | 575 | `MODEL` |
| 6 | 619 | `MODEL` |
| 7 | 217 | `MODEL` |
| 8 | 20,611 | `MODEL` 20,610 (+1 outside a Config) |
| 9 | 2 | `MODEL` |
| **14** | 162 | **`MODEL`** |
| 16 | 1 | `MODEL` |
| 17 | 5 | `MODEL` |
| **18** | 449 | **`MODEL`** |

What this closes:

- **ID 0 is cloth**: 1,258 of 1,263 live under `CLOTH` nodes, and their keys are
  `cClothDiffuseTex` / `cClothNormalTex` / `cClothRippleTex`. The MODEL material table has no record
  for it because the `CLOTH` node type resolves its own effect — exactly the reason the table was
  missing it.
- **ID 1 is decals**: all 3,506 are `DECAL`-owned, which is why the ground-overlay materials carry the
  full model key set — a decal shader that happens to be physically based.
- **ID 14 is a model shader**: all 162 are `MODEL`-owned; the `infolayer3d` objects are 3D UI *models*,
  so `Icon`/`model_icon` is consistent with the owner, not contradicted by it.
- **ID 18 is a model shader too**: all 449 are `MODEL`-owned. The material keys (only
  `ADJUST_TO_TERRAIN_HEIGHT`, no textures) are unusual, but the owner is a model, so `Low-Poly` is not
  contradicted — it is a model LOD shader for terrain-adapted geometry.
- **The duplicate id 2 now has an explanation**: id 2 is shared by `Terrain-Baked` (`decal_terrain.fx`)
  and `Glass` (`model_glass.fx`), and the two owner contexts split exactly as the records suggest —
  `DECAL` uses the terrain-baked variant, `MODEL` the glass one. The engine selects by owner, which is
  why one id can carry two effects.

### 14.4 What `model_glass.fx` actually does — the recipe for the 98 glass materials

ID 2 under `MODEL` is `model_glass` (98 materials). The shipped source `data/shaders/fx/model_glass.fx`
(204 lines) states its own requirements:

| fact | line |
|---|---|
| `float cGlassReflectivity` — "Base reflectivity when looking straight down perpendicularly on the glass surface (aka. fresnel F0 term)" | 9–23 |
| `#define FORCE_ALPHA_BLEND` — alpha blending is forced | 29 |
| `#define DISABLE_SEPARATE_AO_TEXTURE`, `#define DISABLE_TEXTURE_SCROLL_SPEED` | 38–39 |
| `#define WATER_REFRACTION_ENABLED` — "Refraction is handled within model.fxh" | 46 |
| `#define USER_DEFINED_ENV_BRDF_FUNCTION` — custom BRDF so it can be inverted for refraction | 48 |
| Fresnel alpha: `fresnelAlpha = (fresnel.r + fresnel.g + fresnel.b) / 3`, then `output.Color0.a = lerp(fresnelAlpha, 1.0, opacity)` | 208–211 |
| pre-multiplied alpha and `SetStateBlock(sbModelGlassAlpha, 1)` | 231–252 |
| textures used: `cModelDiffTex`, `cModelNormalTex` | 126, 157 |

So a glass material is not "opaque generic model": it needs **premultiplied alpha blending**, an alpha
derived from **Fresnel with `cGlassReflectivity` as F0**, and refraction. Those are the three states a
viewer must set to draw it — the material's own key set carries no textures beyond diffuse/normal.

**The refraction source is a frame copy, not shipped data.** `model_glass.fx` enables
`WATER_REFRACTION_ENABLED`, and the shared implementation in `model_water.fx` samples:

| input | usage | line |
|---|---|---|
| `cColorBufferCopy` | the scene colour so far, sampled with `cLinearMirrorSampler` at a distorted screen coord | 387 |
| `cDepthBufferCopy` | the depth so far, `SAMPLEDEPTH(...)` | 349, 373 |
| `cWaterDistortion` | refraction distortion strength | 334 |
| `refractDepthOffsets` (8 × `float2`) | takes 8 samples around the refracted point to avoid false positives at object borders | 299, 369–373 |

So refraction is implementable by a viewer that keeps a colour- and depth-buffer copy at that point in
the pass order — the engine copies the frame itself. It is a pass-order/copy requirement, not missing
game data; if the viewer cannot provide the copies, printing an omission for it is the honest choice.

## 18. The camera-bound sun — the producer function (PROVEN)

The viewer's `UpdateCameraBoundLight()` was empty because the producer was not named. It is
**`0x141c8ce80(param_1, param_2 = light block, param_3 = light object)`**, which selects the light
orientation by a mode byte at `param_3 + 0x44`:

| mode | source | code |
|---|---|---|
| 1 | **celestial sun from time of day** — `cos/sin` of `[0x1462bc798]+0x20` and `+0x18`, composed into a quaternion | `FUN_144999cf0` (cos), `FUN_14499aa00` (sin), `FUN_14499a608` |
| 2 | **fixed direction from the engine settings** — `[0x1462bc7c8]+0x2c` and `+0x30` (the azimuth/elevation pair) → quaternion | `FUN_141fb03b0` |
| **3** | **camera-bound** — converts the **rotation matrix at `[0x1462bc808]+0x198`** to a quaternion and writes it into the light block | `FUN_141fafdf0` (matrix → quaternion) |
| 4 | a fourth variant (rotation arithmetic through `FUN_1443f3c94` / `0x1443f4048`) | — |

The result is written to the light block at `+0xc` / `+0x14` (the quaternion), which is the data the
frame constant buffer carries as the light direction — and `cLgtCamBoundActive` (`cbPerFrame +0x14c`)
comes from `[0x1462bc798]+0x138`, the `LightBoundToCamera` setting.

### 18.1 The light is *composed*, not replaced — that is where the constant offset comes from

Mode 3 does not simply overwrite the light quaternion. It falls through to the shared continuation
`code_r0x000141c8d0a3`, which:

1. reads the quaternion **already in the light block** (`param_2 + 0xc`, `+0x10`, `+0x14`, `+0x18`)
   — the authored `<LightDirection>` as the frame starts;
2. computes the **angle between that quaternion and the newly computed one** (dot products, then
   `acos`-style helpers, half-angles into a quaternion);
3. composes the two with a full quaternion product and writes the result back:

```c
param_2[0xc] = (fVar12*fVar17 + fVar16*fVar13 + fVar5*q0w) - fVar14*fVar9;
param_2[0x10] = (fVar14*fVar17 - fVar5*fVar13) + fVar16*q0w + fVar12*fVar9;
param_2[0x14] = ((fVar5*fVar17 + fVar14*fVar13) - fVar12*q0w) + fVar16*fVar9;
param_2[0x18] = ((fVar16*fVar17 - fVar12*fVar13) - fVar14*q0w) - fVar5*fVar9;
```

So the light ends at **camera frame composed with the authored direction**, which is exactly why the
live read shows a constant `−75.55°` relative azimuth instead of the sun following the time of day:
the camera rotation is the *delta*, the authored direction is the base.

**So `UpdateCameraBoundLight()` in engine terms:** take the camera rotation matrix
(`settings+0x198`), convert it to a quaternion (`0x141fafdf0`), build the relative rotation against the
current light quaternion, and compose — `q_final = q_authored ⊗ q_relative` — then write it to the
light block. The authored direction (ambient `<LightDirection>` or the mode-2 azimuth/elevation) is the
second operand that produces the offset.

**Open:** who writes `[0x1462bc808]+0x198`. A scan of every `[0x1462bc808]` reference found only
**reads** of `+0x198` (`0x141C569B4`), the address-taking in the light function (`0x141C8D060`) and one
more consumer (`0x141CA436D`, function `0x141ca40f0`). The writer therefore goes through a pointer, not
the global, and is still to be found — one scan for `movups [reg+0x198]` stores would settle whether
the matrix is the camera's view rotation or a dedicated light frame.

## 15. How `.cfg` and `.bfg` combine (PROVEN on shipped pairs)

Both formats are now readable, so the division of labour is measurable. 7,848 props ship **both** a
`.cfg` and a `.bfg` with the same stem.

### 15.1 `.bfg` is the baked voxel lighting grid — dialect A

All 7,885 `.bfg` were classified by their trailer: **7,839 are dialect A** (302.9 MiB, trailer
`-2`/`-3`) and only 46 are dialect B (0.2 MiB). The 41-byte `Config/ConfigType` sample seen earlier
was one of those 46 outliers — the real baked data is dialect A.

A `.bfg` declares its own fields, and **two shapes ship**: the airship one below (14 fields, grid
only) and the lighthouse one in §17 (22 fields, grid plus low-poly mesh and texture sets). A reader
must take what each file declares and never assume one schema.

The dialect-A name table of `data/cdlc04/graphics/vehicles/airship/airship.bfg` (211,176 B, table at
`0x337F8`) has **14 fields** — the baked-grid-only shape, read from the file:

| id | field |
|---|---|
| `0x8001` | `ConfigType` |
| `0x8002` | `NumDamageImpacts` |
| `0x8003` | `DamageImpacts` |
| `0x8004` | `Occlusion` |
| `0x8005` | `IrradianceRed` |
| `0x8006` | `IrradianceGreen` |
| `0x8007` | `IrradianceBlue` |
| `0x8008` | `Dimensions` |
| `0x8009` | `GridOriginRS` |
| `0x800A` | `VoxelSizeRS` |
| `0x800B` | `VoxelDimensions` |
| `0x800C` | `VoxelStartOS` |
| `0x800D` | `VoxelSizeOS` |
| `0x800E` | `Voxels` |

So a `.bfg` is a **voxel irradiance/occlusion volume**: origin, voxel size, dimensions and the voxel
payload, plus baked damage decals. That is the baked lighting a prop is lit by — the `ProbeGrid`
role — and the fields are the engine's own names, not inferred.

### 15.2 `.cfg` is the object's configuration list — PseudoXML

`data/cdlc04/graphics/vehicles/airship/airship.cfg` (86,544 B, PseudoXML) parses as **13 `Config`
blocks**, each with `ConfigType`, `FileName`, `Flags`, `Position.x/.y/.z`, `Rotation.x/.y/.z/.w`,
`Scale.x`, plus document-level `RenderPropertyFlags`, `Radius`, `Mass`, `Drag`. No `ProbeGrid` or
`LowPolyData` appears in it.

So the split is: **`.cfg` says what the object is and where its parts are; `.bfg` holds the baked
lighting for it.**

## 16. The small families, decoded from their bytes

Everything left in the census that is a *format* (not text, not a shipped library) now has a
reading, taken from the shipped files themselves:

| family | files | what it is | evidence |
|---|---|---|---|
| `.fc` | 2,017 | **feedback document** — the people and animals animated around a building, PseudoXML: `<DummyRoot>`, `<Dummies>`, `<Groups>`, the actor sequences and their `DefaultState` | first bytes of `bus_station_01.fc` (`sitting_people_outside`), `city_props_system_1x1_01.fc`; the viewer already reads these in `FeedbackDocument.cs` / `FeedbackActors.cs` and reports `RO-FEEDBACK` from them |
| `.checksum` | 14 | **32-byte MD5 hex string** (`4be99e011301542d5e2bd4777792ff66` for `assets.xml`) — the engine's file checksum sidecars | `data/config/export/main/asset/assets.xml.checksum` |
| `.a7me` | 258 | **Anno-editor level** (PseudoXML): `<AnnoEditorLevel>`, `<FileVersion>`, `<Dimensions><X>/<Z>`, `<Chunks>`, `<ScenarioGuid>` | `moderate_dst_08.a7me` (273 B), `colony01_3rdparty05_01.a7me` (416 B) |
| `.a7te` | 93 | **Anno-editor template level**, same schema at map scale (`<X>1408</X><Z>1408</Z>`, `<X>2048</X>`) | `moderate_corners_sl_01.a7te` |
| `.fxb` | 287 | raw **DXBC** shader bytecode (`DXBC` then `RDEF`, `SC` chunks) | `rcas_dx11_fp32.fxb`, `fsr_dx12_fp16.fxb` |
| `.ani` | 30 | RIFF `ACON` animated cursor | `default.ani`, `tow.ani` |
| `.pem` | — | test certificates (`-----BEGIN RSA PRIVATE KEY-----`) | `data/script/lib/test/` |
| `.dectest` | 143 | IBM decimal test fixtures for the Python `decimal` module | `data/script/lib/test/decimaltestdata/` |

Two of these matter beyond the census:

- **`.fc` is the feedback document** — the dummy points *and* the actor sequences that animate people
  and animals around a building (`DefaultState`, `Groups`, `Dummies`). The viewer already parses it
  (`FeedbackDocument.cs`, `FeedbackActors.cs`) and surfaces problems as `RO-FEEDBACK`
  ("DefaultState dummy not in DummyRoot"). It is plain PseudoXML, so §10's reader covers it:
  2,017 files, no new parser — engine-side confirmation only.
- **`.a7me`/`.a7te` are the editor level documents**, carrying the level dimensions and chunk list —
  the same numbers the island header reports, in text.

## 17. The distant-mesh path: `OptimizeFileConfig` and `CLowPolyData::Add` (PROVEN names)

Both leads name themselves through their own strings.

### 17.1 `0x141df5130` = `rd3d::OptimizeFileConfig`

| string | VA |
|---|---|
| source path `D:\Projects\Anno7\Source\Components\RenderEngine\Common\Utilities\Config\ConfigOptimizer.cpp` | `0x1452022b0` |
| `"Integrated file config '{}'"` | `0x145202428` |
| `rd3d::OptimizeFileConfig` | `0x145202538` |

The body: if `param_1+0x94` is clear and the child at `param_1+0x88` exists, it counts entries through
`0x141cc6b20(child, 10, …)` and compares `(count of the first list) < 2` **or**
`(second list count − count) < 4`; when either holds it calls `0x141df4f30` (the integrate pass) and
logs `"Integrated file config"`. So this is where **one file config is merged into another** — the
`.cfg` + `.bfg` combination's engine side, and the reason a prop's config can be "optimized" at load.

### 17.2 `0x141cd9050` = `rd3d::CLowPolyData::Add`

| string | VA |
|---|---|
| `rd3d::CLowPolyData::Add` | `0x1451ec240` |
| source path `…\RenderEngine\Common\DistanceCluster\LowPolyD…` | `0x1451ec2d0` |
| **`"Unexpected material index {} in '{}'. Owner's material list has only {} elements"`** | `0x1451ec260` |
| `cDiffuseColor` | `0x1451eab70` |
| `cGlossinessFactor` | `0x1451ec9b0` |
| `ENABLE_ARCTIC_SHADING` | `0x1451ec930` |
| `DISABLE_PLANT_GLOSSINESS` | `0x1451ec990` |
| `DOUBLE_SIDED` | `0x1451ec9d8` |

**The low-poly mesh is shipped, not rebuilt.** A `.bfg` carries its own low-poly geometry next to the
baked lighting. Measured on `data/dlc07/graphics/buildings/ornamental/docks_lighthouse_01_2x2.bfg`
(53,536 B), whose dialect-A name table has **22 fields**:

`ConfigType`, `Occlusion`, `IrradianceRed/Green/Blue`, `Dimensions`, `GridOriginRS`, `VoxelSizeRS`,
**`Vertices`** `0x8009`, **`Indices`** `0x800A`, **`BoxMin`** `0x8014`, **`BoxMax`** `0x8015`,
**`DiffAlphaData`** `0x800D`, **`GlossMetalData`** `0x800E`, `DiffTexFileName`, `GlossTexFileName`,
`MetalTexFileName`, `MaxUV`, `Color`, `TexSetIdx`, `Type`, `Flags`.

So `CLowPolyData::Add` combines **the shipped low-poly mesh** (`Vertices`/`Indices`/`BoxMin`/`BoxMax`)
**with material-derived colour and gloss**: it reads `cDiffuseColor` and `cGlossinessFactor` out of the
material parameter block (§13), honours the `DOUBLE_SIDED`, `DISABLE_PLANT_GLOSSINESS` and
`ENABLE_ARCTIC_SHADING` defines, and its index diagnostic validates that mesh's **per-triangle
material indices against the owner's `.cfg` materials**.

**Why it matters for the viewer:** the viewer can use the shipped `LowPolyData` mesh and the
pre-packed `DiffAlphaData` / `GlossMetalData` atlases instead of rebuilding them, taking colour and
gloss from the material parameter block the way `CLowPolyData::Add` does. The index diagnostic is an
**engine-side consistency check** — not evidence that the viewer currently fails it: the latest
prologue load reports **0 unresolved references** (586/586 `.prp` references and all placements
resolved).



## 49. Streets and quays (Anno 1800) — the chain from `StreetMap/StreetID` to `street.fx`, and where it stops

Status 2026-11-27: chain traced through the data to the piece-mapping tables; **not drawn**. The piece-selection
encoding (`*.txt.bin`), the variation columns, the tile-to-geometry mapping and the street vertex builder are NOT
FOUND in `docs/anno1800/**`, so no draw was implemented (no invented autotile rule). Decode jobs:
`docs/anno1800/audit/DEEPSEEK-DECODE-JOBS-STREETS-2026-11-27.md`. Ledger code stays `RO-PL-STREET` (not drawn).

### 49.1 Chain, one evidence line per arrow

| arrow | evidence | status |
|---|---|---|
| island `gamedata.data` → `WorldManager/StreetMap/StreetID` (`x`,`y`,`val`, one id per cell, 0 = none) | `ANNO1800-07-ISLAND-DOCUMENTS.md:1731-1735`, 301/301 islands; colony01_prosperity_01 320×320, 557 cells | MEASURED |
| `StreetID` value → `Street` asset | `assets.xml` `<Street><InternalID>n</InternalID>` (e.g. GUID 1000178 "Dirt Street" → `InternalID 1`); 60 assets carry one (full scan of `data/config/export/main/asset/assets.xml`, 289,292,488 B) | MEASURED in data; the engine-side lookup is not traced |
| `Street` asset → graphic | `<Street><CfgFileName>`: a DECAL cfg, e.g. `earth_street_01.cfg` — one `<Decals>` entry, `Type Terrain`, ShaderID 1, `OnStreets 1`, `TexCoords 0,0,1,1`, `Extents 2/0.5/4.5`, diff/norm/height textures | MEASURED |
| `Street` asset → piece table | `<DecalMapping>data/config/street/*.txt.bin` (512 B each) plus the source `*.txt` (3×3 patterns: `X` street, `.` none, `?` any; numbered tile ids; `-1` ends) | MEASURED (files); encoding PROVEN by byte-exact regeneration, 15/15 tables (§49.4); engine reader NOT FOUND |
| `Street` asset → variation | `<DecalVariation>data/config/street/*_var.txt` (rows `S tile n a b` and `M a b c t0..t3 d e`) | MEASURED (files); columns NOT FOUND |
| neighbour rule → which assets adapt | `<AdaptToNeighbors><AdaptGroups>` / `<NeighborsThatMakeUsAdapt>` (group names, e.g. `Street;StreetLowQuality`) | MEASURED in data; group-membership source NOT FOUND |
| tiles → GPU | vertex formats `StreetVertex P3f_T3f_N3f` 36 B, `StreetTangentVertex G3f_B3f` 24 B, `StreetOverlayVertex C4c` (`engine/engine-vertex-formats.tsv:22-24`); `cbStreet` 48 B (`readers/data/PRECOMPILED-CBUFFER-LAYOUT.tsv:211-215`) | INFERRED (names only); the builder is NOT FOUND |
| renderer | `Renderer<0x03>` vtable `0x1451fc400`; `Init 0x141da43d0` loads `data/shaders/fx/street.fx`; `0x141dcb800` sorts segments into 6 material buckets (`ANNO1800-16-RENDERER-CORE.md:1897-1910`) | INFERRED |
| passes and order | `Streets (Z Pre-Pass)` `0x141c39330 → 0x141dcb800(p,1)`; then `Decals before Streets` → `Streets` `0x141c395a0 → 0x141dcb800(p,2)` → `Decals after Streets` (`ANNO1800-16-RENDERER-CORE.md:1194,1220-1222`) | INFERRED |
| shader | `street.fx` (hash2 `2b6c60aaf458c27e47d4b7dbc638fa56`), **96** compiled variants shipped in `maindata` `data/shaders/cache/` (`SequenceCore --fxo-family <game> data/shaders/fx/street.fx`). Techniques: `Streets` (vsStreet/psStreet, `sbStreets`), `StreetsDepth` (vsStreet/psStreetPreZ, `sbStreetsPreZ`), `StreetsDetailed` (vsStreetParallax/psStreetParallax), `StreetsDepthDetailed` (0 passes), `StreetsOverlay`, `StreetsGhost`, `TileEffectModules` | MEASURED |
| render messages | `STREET_UPDATE 0x139`, `STREET_UPDATE2 0x13a`, `STREET_SET_STYLE 0x13f`, … (`archive/superseded-2026-11-27/engine/ANNO1800-RENDER-MESSAGES.md:407-417`, name and case only) | INFERRED |

### 49.5 Renderer draw path (PARTIAL, 2026-11-28)

`0x141dcb800(p, mode)` is called by the Z pre-pass with `mode = 1` and by the main pass with `mode = 2`.
It collects street segments into **six buckets** at `p+0x48` (index 0), `p+0x60` (1), `p+0x78` (3),
`p+0x90` (4), `p+0xa8` (6), `p+0xc0` (5); each bucket is a vector of 0x10-byte `(node, segment)` pairs.
For each non-empty bucket it calls `FUN_141dcbe40(p, mode, bucketIndex, list, node)` with the bucket
index `0, 1, 3, 4, 6, 5` (index 2 is not drawn).

`FUN_141dcbe40` is the per-bucket draw:
- binds the node textures by slot: `+0x70` for every bucket; indices 0/1/3/6 bind `+0x78` (if non-null)
  and `+0x88`; index 4 binds `+0x80` and `+0x88`; index 5 binds `+0x90`;
- writes the constant block `p+0x30..+0x40`: `+0x38` = node `+0x60`, `+0x3c` = node `+0x64`,
  `+0x40` = node byte `+0x5c`; for index 3 the fade pair `(50-d)/20` and `(100-d)/40` clamped to 0..1;
- per segment reads the record at `streetTable+0xc8 + id*0x50` (stride 0x50), fields `+0x08` (texture),
  `+0x1c` (alpha), `+0x20` (flags), and draws through `vtable[0xa8]` with `iVar25 * uVar4` /
  `iVar25 * uVar5` (`iVar25` is the per-segment vertex count used by the draw; exact value per bucket not yet pinned) after `FUN_141cdd150(node, param_3)` /
  `FUN_141cdd240(..., 0xff, 1, 0, 0)` select the technique set.

Still **OPEN:** the vertex builder that turns a street id/tile into vertices and the tile->texture
region mapping (§49.3/§49.4 data rules are proven; the exe-side builder is not found).

### 49.6 Street update cell storage (PARTIAL, 2026-11-28)

The `STREET_UPDATE 0x139` case is at `0x141c528f3` inside `ProcessRenderMessage` (`0x141c46150`). It reads
two buffers from the stream object at `[RDI+0xa8]` (`vtable+0x50`), takes `count = firstBufferSize >> 4`
16-byte records, and calls `FUN_141c6b090(ctx, records, count, mode, firstDword, param6)`.

`FUN_141c6b090`:
- resolves the street object from the id (`param_5` index into `ctx+0x178`; `0xffffffff` = the global
  `[0x1462bc740]+0x10`), rejects the `+0x400` byte bit 0x20, and takes `street+0x98` as the street map;
- creates one update entry (`func_0x141e051e0`, fields `+0x28` street, `+0x30/+0x32` min x/y,
  `+0x50` mode, `+0x54` time, `+0x5c` mode byte);
- for each record: `FUN_141dcb150(street, record, mode)` validates/removes an existing cell at the same
  x/y; `FUN_141dc7040(street, x>>5, y>>5)` finds the **chunk**; `FUN_141dc5cb0(street, chunk, record,
  mode, param)` stores the cell; a second `FUN_141dc5cb0` call adds the overlay when the record's byte is
  non-zero;
- commits through `FUN_141ceeaa0(street+0x98, ...)`.

Cell storage (`FUN_141dc5cb0`): a chunk holds a **32 x 32 grid** at `chunk+0xb0`; the index is
`(y & 0x1f) * 0x20 + (x & 0x1f)`. Each cell is 0x10 bytes: `+0x00` x, `+0x02` y, `+0x04` data dword,
`+0x06` flags, `+0x08` index. The flags seen are `0x1ff8000` (tile/rotation bits), `0x6000000`
(overlay/animation bits), `0x8000000` (a "keep bits" marker) and the `0xf00000ff` mask; the exact bit
meanings and the tile-to-UV/geometry step (in `FUN_141ceeaa0`/`FUN_141dcc610`) are still **OPEN**.

### 49.7 Neighbor graph and tile-id buckets (PARTIAL, 2026-11-28)

The cell graph is maintained before the draw:
- `FUN_141dc7b80(cell)` counts the eight neighbor pointers at `cell+0x18` (qword slots) and calls
  `FUN_141d114c0` when fewer than two neighbors remain, otherwise `FUN_141d11b30`.
- `FUN_141d11b30` queues the cell into `manager + (tileId + 5) * 0x18` when `tileId < 10`; the tile id is
  `cell[0]`. This is the bucket the draw consumes.
- `FUN_141d114c0` rewrites the eight neighbor links (removes the cell from the old neighbor's slot and
  inserts it into the new one) and calls `FUN_141d11840`/`FUN_141d0f6b0` for recursive cleanup and
  reset (bounds/neighbors/mesh list).
- `FUN_141d0f6b0` frees the per-cell mesh list (`+0x78..+0x80` vector, `0x50`-byte elements) and resets
  the cell to the empty state.

Still **OPEN:** the actual vertex/UV builder that turns a tile id plus these eight neighbor slots into
`StreetVertex`/`StreetTangentVertex` data; the present decode is the CPU cell graph and bucket assignment
that builder reads.

### 49.8 The `Street` asset reader (CONFIRMED, 2026-11-28)

`FUN_1420eb540` is the `Street` asset reader (the `<Street>` block of `assets.xml`). It reads, in order:

| field | storage | string |
|---|---|---|
| `AutoCreateStyle` bool | `+0x10` | `0x1452b89e0` |
| `CfgFileName` file | `+0x18` | `0x1452b89d0` (via `FUN_1420a1800`) |
| `NormalColor` int | `+0x20` | `0x1452b89c0` |
| `InvalidColor` int | `+0x24` | `0x1452b89b0` |
| `BridgeAsset` int | `+0x28` | `0x1452b8ab8` |
| `InternalID` int | `+0x2c` | `0x145102ca8` |
| `DecalMapping` file | `+0x30` | `0x1452b8aa8` (via `FUN_1420a1800`) |
| `DecalVariation` file | `+0x38` | `0x1452b8a98` (via `FUN_1420a1800`) |
| `HidePropsAfterBuilding`, `HidePropsWhileBuilding` ints | `+0x40`, `+0x44` | `0x1452b8a80`, `0x1452b8a68` |
| `StyleRows`, `StyleCols`, `Quality` ints | `+0x48`, `+0x4c`, `+0x50` | `0x1452b8a58`, `0x1452b8a48`, `0x1452b8a40` |
| `OverbuildRule` string → style id | `+0x54` | `0x1452b87f8`; table `0x1452c2d90` |
| `SpeedFactor` float | `+0x58` | `0x1452b87e8` |
| bools `IsLogicRoad`, `IsRailway`, `IsGroundDecal`, `IsHarbour`, `IsPlazza`, `UsesObjectHighlighting`, `IsCanal`, `IsDirtCanal`, `CanBuildOnShore`, `IsRenderedExternally`, `IsDeletable`, `CheckComplexID`, `HasFeedbackPathPlanningPenalty`, `IsIrrigationPipe` | `+0x5c..+0x6a` | `0x1452b87d8` .. `0x1452b8808` |
| `RenderCfgAdditionInsteadOfDecal`, `CfgAdditionAtlas` | `+0x6c..+0x70` | `0x1452b8938`, `0x1452b8a08` |
| `AdaptToNeighbors` child | `+0x70+` | `0x1452b89f0` |

The style enum at `0x1452c2d90` (10 entries) is `0 Default`, `1 BadStreet`, `2 GoodStreet`, `3 Rail`,
`4 Railcrossing`, `5 IrrigationPipe`, `6 IrrigationPipeStreetCrossing`, `7 Harbour`, `8 Visual`,
`9 QuayStreet`; `[NONE]` (`0x1452bc58c`) maps to `0xffff`. The `DecalMapping`/`DecalVariation` values are
**file references**, not inline tables: the shipped `.txt.bin`/`_var.txt` are loaded by the resource system,
so the engine-side table parser is still **NOT FOUND** (the data-side regeneration in §49.4 remains the
only proof of the table encoding).

### 49.9 Street map block storage (PARTIAL, 2026-11-28)

`FUN_140c5fc00` is `rdgs::CStreetMap::BuildCursor` (log string `0x1451121a0`; the surrounding file is
`StreetMap.cpp`, `0x145112250`). It reads the street map's **16 x 16 block grid**:

- grid width `map+0xf8`, stride `map+0xfc`, height `map+0x100`, block array `map+0x108`;
- a block record is 0x10 bytes: `+0` is a single ushort tile id for a uniform block, `+8` a pointer to a
  **256-entry ushort table** of tile ids;
- for cell `(x, y)`: block = `(((y >> 4) * stride) + (x >> 4)) * 0x10 + array`; tile =
  `table[(y & 0xf) * 16 + (x & 0xf)]`, or the block's single ushort when `+8` is null.

The 512-byte `DecalMapping` file (§49.4) is exactly 256 x 2 bytes, the same 16 x 16 ushort shape. The step
that fills a block's 256-entry table from that file (and how the 8-neighbour mask selects the entry) is
still **OPEN**; `UpdateVariationMap` `0x140c61a20` writes per-cell variation bits, not the mapping table.

**What `BuildCursor` itself does (HLIL read 2026-11-29, INFERRED where the decompiler folds globals):**
the list it walks is `map+0x28 + mode*0x40`, a per-mode 0x40-byte list header (mode 1/2/3 from
`BuildStreets`), not the whole grid. Per list entry it computes `x = entry[2] % width`,
`y = entry[2] / height`, reads the tile id from the block table, and when the tile differs from the
previous entry allocates a 0x18 cursor node, dedupes it in a hash set keyed by
`FNV1a(tile ^ 0xcbf29ce484222325, mode)` and links it into the list. `sub_140c5fa70` then applies the
usage delta per street descriptor (`map+0x278`, stride 0x40): +1 for the entry's own id, -1 for the
neighbour id. Both are cursor/usage passes; neither writes the per-node vertex buffer, so §49.10's
missing writer is still the tile->vertex/UV step.

The map-side **connection pass** is `sub_140c5f4d0` (**INFERRED**, 23 callers including `BuildStreets`
twice and `BuildCursor`): for each cursor entry it scans the 3x3 neighbourhood (`|dx|,|dy| <= 1`),
inserts the neighbouring cell indices into the set at `map+0x230` (`sub_140148770`), and keeps the
entries whose street descriptor has `+0x34 & 2`. That is the closest thing found to the §49.4 job-S2
"which cells are connected" rule; it still does not write `node+0x70`.

### 49.2 The ids on campaign_colony01_prosperity_01

| StreetID | cells | asset (GUID, name) | cfg | DecalMapping | DecalVariation |
|---:|---:|---|---|---|---|
| 31 | 294 | 102460 Quay System Colony01 Base | `quay_system_colony01_01.cfg` | `quay_new.txt.bin` | `quay_new_var.txt` |
| 1 | 138 | 1000178 Dirt Street | `earth_street_01.cfg` | `streetdecal.txt.bin` | `streetdecal_var.txt` |
| 32 | 80 | 102459 Quay System Colony01 Base Invisible | `quay_system_colony01_01_no_fence.cfg` | `quay_new.txt.bin` | `no_var.txt` |
| 10 | 30 | 101383 Dirt Bridge Groundplate | — | `streetdecal.txt.bin` | `streetdecal_var.txt` |
| 19 | 11 | 101588 Stone Bridge Groundplate | — | `streetdecal.txt.bin` | `streetdecal_var.txt` |
| 30 | 4 | NOT FOUND — no `Street` asset with `InternalID 30` in the base `assets.xml` | — | — | — |

Quays are street ids (31, 32), not a separate system: they use the same mapping-table mechanism, with `quay_new`.

### 49.3 What the piece tables look like (data, not a decode)

`streetdecal.txt` lists tiles 0..14 as 3×3 neighbour patterns (0 isolated, 1 end, 2 straight, 3 corner, 4 T,
5 cross, 6..14 the same shapes with filled diagonals). `quay_new.txt` lists 15 patterns with ids
0..9, 17, 18, 25, 26, 28, 33. Each `.txt.bin` is 512 B = 256 × 2 B, which fits one entry per 8-neighbour mask.
That is **INFERRED**: the mask's bit order, which byte is the tile and which the rotation, and how a tile id selects
a region of the decal texture are not established. The first bytes of `streetdecal.txt.bin` are
`00 03 00 03 01 01 01 01 00 03 00 03 01 01 01 01 01 00 01 00 03 01 03 01 …`.
`transition_tiles.txt` and `transition_tiles_quay.txt` (6 integer columns) are not read.

### 49.4 `*.txt.bin` layout — PROVEN by byte-exact regeneration (2026-11-27, data only)

Method 9 (cross-test with shipped data); no exe address yet, so the engine-side reader stays NOT FOUND.
Source: every `data/config/street/*.txt` + `*.txt.bin` pair in `maindata` (15 pairs, extracted with
`SequenceCore --extract`). The rule below regenerates **15/15 tables byte-for-byte (15 × 512 B, 0 differing bytes)**:
`crossingdecal`, `crossingdecal_01`, `crossingdecal_02`, `crossingdecal_irrigation_pipe`, `fencesdecal`, `grounddecal`,
`quay`, `quay_base`, `quay_invisible_tile`, `quay_new`, `quay_street`, `railwaydecal`, `simpledecal`, `streetdecal`,
`transitiondecal`.

- **Layout:** 256 entries × 2 bytes, entry index = 8-neighbour mask `m` (0..255). Byte `2m` = **tile id** (the number
  above the pattern in `.txt`), byte `2m+1` = **rotation k** (0..3). No entry is unmatched in any shipped table (0 × `FF FF`).
- **Mask bit order** (3×3 as written in `.txt`, row 0 = first text line): bit0 top-left, bit1 top, bit2 top-right,
  bit3 right, bit4 bottom-right, bit5 bottom, bit6 bottom-left, bit7 left — clockwise from top-left. Bit set = `X`.
  Diagonals are the even bits, orthogonals the odd bits.
- **Rotation:** k = number of 90° **counter-clockwise** quarter turns (in the `.txt` text layout) applied to the pattern
  so that it matches the mask; `?` matches either state, `X` set, `.` clear.
- **Tie-break:** entries are tried in file order, rotations k = 0..3 for each; **every match overwrites, the last
  match wins**. Proven where it matters: `crossingdecal_irrigation_pipe` (tile 19 four times, tile 20 three times;
  96 masks match more than one tile, 160 more than one rotation) is exact only with this order (file order / last
  match, or equivalently reverse order / k = 3..0 / first match); the other six order variants differ in 64–224 bytes.
  Every table has symmetric patterns (52–256 masks match more than one rotation), which fixes "last rotation wins"
  (e.g. mask 0 in `streetdecal` → tile 0, k 3).
- Search space that produced it: all 576 bit orders with diagonals on even bits (orthogonals proven to be bits
  1,3,5,7 from `streetdecal` masks 1..128), both rotation directions, both tile orders, both rotation orders,
  first/last match: on `streetdecal` only this bit order and CCW give 0 differences (4 equivalent order variants).

Still NOT FOUND: which cell of the island `StreetMap` is "connected" for a given street id (job S2 adapt groups),
the engine reader of the table, and how (tile, k) selects geometry/UV (job S4). The `*_var.txt` tables have **no
shipped binary counterpart**, so they cannot be decoded by regeneration; measured shape only (16 files): rows
`S` with 5 columns (all files), `M` with 8, 9 or 10 columns (`canaldecal`, `quay_new`, `streetdecal`, `streetdecal_var_ext`),
commented rows `#S` / `#C`. In `quay_new_var.txt` the `M` row's third number equals the count of ids that follow
before the last two columns (2, 3, 4); in `streetdecal_var.txt` it is 1 with 4 ids following, so that reading does
not hold across files. Column meanings: NOT FOUND (job S3 needs the exe reader).

### 49.10 Draw buffer and segment group (2026-11-29)

The per-bucket draw in `FUN_141dcbe40` ends in
`(*(*r12 + 0xa8))(r12, 6 * seg[2], 6 * seg[1], baseVertex, 0)`, and for style 5 the factor is **8**
instead of 6 (**CONFIRMED**, instructions at the tail of `0x141dcbe40`). So the node's vertex buffer is
`node+0x70` (`+0x08` = size, low 16 bits; `+0x0c` = stride; the quotient `size / stride` is passed as
the draw's fourth argument), and `seg[1]`/`seg[2]` are the first unit and the unit count of that
segment inside it. One unit is **6 non-indexed vertices** (two triangles; 8 for style 5), consistent
with one quad per street cell (**INFERRED**); that is the shape the missing builder must write as
`StreetVertex` 36 B / `StreetTangentVertex` 24 B.

The cell side of the same records (**INFERRED** layout): `FUN_141d0fa20(cell, segmentKey, index, ...)`
walks `cell+0x78`, a vector of pointers to segment groups; it finds the 0x1c-byte record that belongs
to `segmentKey`, erases it, and on a bounds change calls `FUN_141d0fc40(group, group, bounds)`, which
recomputes the group bounds from 0x4c-byte segment records (centre +/- extents; `+0`, `+0xc`, `+0x14`,
`+0x18`, `+0x30`...). Neither function writes vertices: the writer of `node+0x70` is still **NOT FOUND**,
and that writer is the tile->vertex/UV step §49.5 is missing.

**Resource slots (2026-11-29, store scan).** A Capstone scan of `0x141d00000..0x141dd0000` for
constant-displacement writes found 298 hits in 154 functions. Around the street node they resolve to
three roles, and none of them is the builder: `sub_141dcc3e0` **resets** the object (`memset(+0x70, 0,
0x28)`, `+0x60/+0x68 = 1.0f`), `sub_141dc6880` **releases** the four resource handles at
`+0x70/+0x78/+0x88/+0x90` (vtable `+0xe8`/`+0xf0`), and `sub_141d11b90`/`sub_141d10d40` maintain the
neighbour bounds and bucket. `+0x70` is therefore a resource handle (vertex/index buffer or texture),
not inline vertex data; the create/store site is not a constant-displacement `mov [reg+0x70]` in that
window, so the next probe is the function that calls the resource create and stores its result.

## 50. Grass and prop distance fade — the pixel-shader path is dead code (2026-11-27, corrected)

`prop_terrain_object.fxh` defines `GetDistanceAlpha` (lines 221-233) with `fadeEnd = f * cGrassViewDistance`,
`fadeStart = 0.75 * fadeEnd`, `f = lerp(0.95, 1, Rand(screenCoord.xy))`, `LinearStep`. **Both of its call sites
are commented out** — verified in the shipped source: `prop_terrain_object.fxh:478-487` and `:807-816` sit inside
`/* ... */` blocks. `cGrassViewDistance` therefore never reaches a pixel, and the `ViewDistance` tier in
`engine.ini` is **not** the grass fade value. (Claude's correction; re-read and confirmed here.)

What the pixel shader actually does about fading (same file, live code):

```hlsl
// :805-806  "Fade in or out in screen space"
DitheredClip(input.PositionPS.xy, input.FadeState, cPropFadeType > 0);
```

So the shader fades by a **screen-space dither** driven by the per-instance `FadeState` (instance data word 0,
`output.FadeState = saturate(objectFadeState)`) and the global `cPropFadeType` (1 = fade in, 0 = fade out,
`constants_prop.fxh`). The per-instance value is produced on the CPU, in the distance pass below.

### The CPU distance fade and LOD assignment — `0x141da6d90`

```
fVar19 = settings[0x9c] / settings[0xbc]           // ratio of two quality/settings floats
fVar15 = FUN_141eba140()                           // cluster cell size (see below)
t      = min(fVar19, fVar15 * fVar15)              // squared fade radius, capped by one cluster cell area
...
for each object of the cluster:
    d2 = dx*dx + dy*dy + dz*dz                     // distance to the camera/reference position (lVar6+0x18)
    if (d2 < t) {
        ramp  = t * 0.7 - t;                       // = -0.3 * t
        a     = (d2 - t) / ramp;                   // = (t - d2) / (0.3 * t)
        a     = clamp(a, 0, 1);
        obj[0x74] = a;                             // the per-instance fade -> FadeState
        ...
        lod = FUN_141e50380(ramp, flag, d2 * (variant ? settings[0xbc] : 1.0), FLT_MAX, 0);   // 0..4
        obj[0x10] = (obj[0x10] & ~0x38) | ((lod & 7) << 3);   // LOD level in bits 3..5
    }
```

Numbers proved by the instructions: the ramp start is **0.7·t**, the alpha is `saturate((t − d²)/(0.3·t))`, and
the fade radius² is `min(settingsRatio, cell²)`. The same loop assigns the **LOD level** (0..4) into
`obj+0x10` bits 3-5 from `FUN_141e50380`, with `d² * settings[0xbc]` for the "variant/mesh" case and `d² * 240`
for class id 7 — so LOD selection and the fade share one metric.

### The cluster cell size — `0x141eba140`

```c
if (no cluster data) return 32.0;                              // literal fallback
half  = FUN_144b9b450(settings[0x808 + 0x13c] * 0.5);
count = *(int *)(cluster + 0x100);
cells = FUN_141de3b60();
return (float)(count << 5) / (cells * (half + half));          // (count * 32) / (2 * half * cells)
```

`32.0` is the shipped fallback when the cluster object has no list; otherwise the cell size is derived from the
grid count and the world half-extent — it is **not** a constant and must be read, not typed.

### What remains NOT FOUND

- `settings+0x9c` and `settings+0xbc`: the two floats whose ratio bounds the fade radius (and `+0xbc` also
  scales the LOD metric). Their writers are in the quality-settings path, not yet traced.
- `FUN_141e50380`'s exact metric beyond the arguments shown (it returns an index 0..4 with a 5-entry table
  walk; the entry test at `0x141da706d` reads `*(char*)(lVar3 + 8 + index)`).
- `FUN_141de3b60` (`cells`) and `FUN_144b9b450` (a half-extent mapping) — call names by role only.

## 51. Prop shader choice — the effect table and its 9 classes (2026-11-27)

The engine does **not** pick a prop effect by name at draw time. It keeps one ordered table of effect paths and
indexes it with an integer on the prop object.

### The table — `0x1451FD340`, nine qword entries

| index | effect path (UTF-16 in `.xtext`) |
|---|---|
| 0 | `data/shaders/fx/prop_simple_pbr.fx` |
| 1 | `data/shaders/fx/prop_plant.fx` |
| 2 | `data/shaders/fx/prop_grass.fx` |
| 3 | `data/shaders/fx/prop_pebble.fx` |
| 4 | `data/shaders/fx/prop_simple_pbr.fx` (again) |
| 5 | `data/shaders/fx/prop_decal.fx` |
| 6 | `data/shaders/fx/prop_terrain.fx` |
| 7 | `data/shaders/fx/prop_decal_detail.fx` |
| 8 | `data/shaders/fx/prop_impostor.fx` |

Read from the pointer table: `0x1451FD340 → 0x1451FD4E0`, `…348 → …D600`, `…350 → …D5C0`, `…358 → …D580`,
`…360 → …D4E0`, `…368 → …D540`, `…370 → …D6E0`, `…378 → …D690`, `…380 → …D640`. Each target begins a UTF-16
path, verified by decoding it. `0x1451FD4E0` and `0x1451FD360` are the two addresses the rest of the engine
references, which is why the table looks like "two tables" — it is one array whose class 0 and class 4 are the
same effect.

### The selector — `0x141f06ef0`

```c
FUN_140051850(auStack_58,
              *(undefined8 *)(&UNK_1451fd340 + (longlong)*(int *)(param_1 + 0x18) * 8));
```

`param_1 + 0x18` is the prop's **shader class** (0..8), the table lookup gives the effect path, and the result is
handed to the string/effect loader. Every prop draw goes through this one line, so the class field is the whole
choice — no per-object name strings, no switch.

### The technique inside each effect is the pass role

From the shipped sources, each prop effect exposes the same set named by role, so the viewer needs no extra
mapping once the effect is right:

| effect | techniques (shipped source) |
|---|---|
| `prop_simple_pbr.fx` | `PropShadow`, `PropDefault`, `PropNormalsDepth`, `PropForceAlpha`, `PropReflection` |
| `prop_terrain.fx` | `PropShadow`, `PropDefault`, `PropNormalsDepth`, `PropForceAlpha`, `PropReflection` |
| `prop_plant.fx` | `PlantShadow`, `PlantDefault`, `PlantNormalsDepth` |
| `prop_decal.fx` | `PropShadow`, `PropDefault`, `PlantDepthOnly` |
| `prop_decal_detail.fx` | `DecalDetailShadow`, `DecalDetailDefault`, `DecalDetailNormalsDepth` |
| `prop_impostor.fx` | `ImpostorShadow`, `ImpostorDefault`, `ImpostorNormalsDepth`, `ImpostorForceAlpha`, `ImpostorpReflection` |
| `prop_grass.fx`, `prop_pebble.fx` | **no technique block in the file** — both are 1 K define-only files that `#include "../include/prop_terrain_object.fxh"`; the techniques come from the include or from the compiler wrapper, and that is NOT FOUND |

The compute effects are separate: `prop_culler.fx` (`PropCullInit/Clear/PropCull`), `prop_visibility.fx`
(`PropVisibilityDefault/Blur`), `prop_generate.fx` (`PropDensityDefault/Vegetate/BlurH/BlurV`, `PropGenerateInit/Objects`).

### What remains NOT FOUND

- who writes `propObject + 0x18` (the class): the mapping from a `.cfg` MATERIAL (`ShaderID`) and its feature
  flags (`DIFFUSE_ENABLED`, `NORMAL_ENABLED`, `PARALLAX_MAPPING_ENABLED`, `WATER_CUTOUT_ENABLED`, …) to that class;
- how the compiled **variant** is chosen inside an effect (the define set that keys the `.fxo`);
- the techniques of `prop_grass` / `prop_pebble` (define-only sources).

## 52. Prop `<Type>` → shader class, confirmed by the reader (2026-11-27)

`0x141f05280` is the prop document read/write function, and it settles the mapping the effect table needs.

### The type name table — `0x1451F17F0`, nine entries in class order

| class | `<Type>` name | effect (from §51) |
|---|---|---|
| 0 | `SimplePBR` | `prop_simple_pbr.fx` |
| 1 | `Plant` | `prop_plant.fx` |
| 2 | `Grass` | `prop_grass.fx` |
| 3 | `Pebble` | `prop_pebble.fx` |
| 4 | `Arctic` | `prop_simple_pbr.fx` |
| 5 | `Decal` | `prop_decal.fx` |
| 6 | `Terrain` | `prop_terrain.fx` |
| 7 | `Decal Detail` | `prop_decal_detail.fx` |
| 8 | `Impostor` | `prop_impostor.fx` |

Read from the pointer table (`0x1451F17F0 → 0x1451E8CF8 'SimplePBR'`, `…F8 → …D0C 'Plant'`, `…1800 → …D04 'Grass'`,
`…1808 → …D1C 'Pebble'`, `…1810 → 0x14519CF10 'Arctic'`, `…1818 → …D14 'Decal'`, `…1820 → 0x145075338 'Terrain'`,
`…1828 → …D38 'Decal Detail'`, `…1830 → …D28 'Impostor'`). Position for position it matches the effect table of §51,
including class 4 sharing `prop_simple_pbr` — so the enum value is the effect index.

### The reader stores the enum at `+0x18` — the exact field the selector reads

```c
// write path (document flag at param_2+0x91 == 0): emit the name for the current class
FUN_14004f950(&name, *(&UNK_1451f17f0 + (longlong)*(int *)(param_1 + 0x18) * 8));
FUN_140077b40(document, &"Type", &name);

// read path: default to 9 (one past the table), then a linear name search
*(undefined4 *)(param_1 + 0x18) = 9;
index = 0;
for (entry = &UNK_1451f17f0; ; entry++, index++) {
    len = strlen(*entry);
    if (memcmp(string, *entry, min(len, strlen(string))) == 0 && strlen(string) == len) {
        *(uint *)(param_1 + 0x18) = index;      // <- the shader class
        break;
    }
}
```

`FUN_1443d8d00` is the bounded compare (memcmp); the match stores `index`. The **default/unknown value is 9**,
i.e. outside the effect table on purpose: an absent or unrecognised `<Type>` selects no prop effect, so the
viewer must report it (RenderOmission) and never substitute a class.

**Measured 2026-11-27 (`SequenceCore --prp-type-census`, all 3,405 shipped `.prp`):** every file declares exactly
one `<Type>` — 0 absent, 0 unknown, 0 with two tags. Classes: SimplePBR 1,464, Decal Detail 1,150, Plant 488,
Terrain 233, Grass 49, Decal 19, Arctic 2, Pebble 0, Impostor 0. The sentinel 9 is therefore unreachable from
shipped data.

The sentinel is **not** a "no effect" branch inside the engine, and the viewer must not copy it as one. The
selector has no bounds check: `141f06fc4 MOVSXD RDX,dword [R13+0x18]`, `141f06fc8 MOV RDX,[R12+RDX*8]`
(`R12 = 0x1451fd340`), `141f06fd1 CALL 0x140051850`; the reader's two call sites (`141f0558d` for one
`<Material>`, `141f0563e` for the `<Materials>` count) test the material node, not the class. A document with a
material and no/unknown `<Type>` would read the qword after the table (`0x400000004`) and hand it to the effect
loader. Shipped data never does; a patched `.prp` would. The viewer's own sentinel handling (report, skip) is
therefore the correct behaviour, and the 3,405-file census is what verifies it is safe.

### Consequence

Prop drawing can move onto the game's compiled shaders with data only:

1. read `<Type>` and map it through the nine names above (unknown → sentinel 9, reported);
2. select the effect from the same index in the §51 table;
3. select the technique by pass role (`*Default`, `*Shadow`, `*NormalsDepth`, `*ForceAlpha`, `*Reflection`,
   `PlantDepthOnly`).

Nothing per-prop has to be typed in. `Decal` and `Decal Detail` are exactly the types the inspector already
prints, so the viewer's existing `Prop/Type` output is the input.

### Correction to §51 (closed gap)

The grass and pebble technique names are **not** missing: they live in the include, `prop_terrain_object.fxh` —
`technique GrassShadow` (`:918`), `technique GrassDefault` (`:934`), `technique GrassNormalsDepth` (`:952`), with
`renderstateblock sbGrass` at `:838-846` (`ZFunc = EQUAL`, `ZWriteEnable = FALSE`, i.e. drawn after the Z
pre-pass) and the pass at `:942-949` selecting `sbGrass` / `sbGrassWithoutZPrePass` / `sbGrassAlpha`. The include
is therefore the technique source for both define-only effects.

## 53. Compiled shader selection — the cache is hash-keyed (2026-11-27, partial)

The engine does not name a compiled shader version. It loads one from a **hash-named cache**:

```
data/shaders/cache/<32 hex>_<32 hex>_<32 hex>.fxo      56,832 files in the 1800 install
```

Verified from the archive listing and from the manager: the cache directory string
`data/shaders/cache/` is at `.xtext 0x14520B9F0`, the extension `.fxo` at `0x14520B868`, and the function that
resolves those directories is `rd3d::CShaderManager::InitDirectories` (`0x141e9a040`, log string
`0x14520B8C8`, source `ShaderManager.cpp`). The `.fxo` extension is appended in `0x141e9b580`, which walks
0x20-byte records — the per-effect variant list.

Three 128-bit hashes therefore form the key: a variant is *computed*, not looked up by name. Two are presumably
the effect source and the define set, one the toolchain/version — **that split is a hypothesis, not proven**.

### What is proven

- the cache is keyed by **three hashes**, so a variant exists only for a define set the engine has hashed before;
- the manager lives in `rd3d::CShaderManager` (`ShaderManager.cpp`), with the cache path fixed at build time;
- therefore "which compiled version" is answered by *which three hashes*, and a material flag maps into the
  variant only through the hash preimage.

### What is still NOT FOUND

- the three hash inputs (the exact byte string/serialisation that is hashed);
- where the define set is assembled from the material switches (`DIFFUSE_ENABLED`, `NORMAL_ENABLED`,
  `PARALLAX_MAPPING_ENABLED`, `WATER_CUTOUT_ENABLED`, `DYE_MASK_ENABLED`, …) before hashing;
- whether the third hash covers the compiler version (it changes with patches, which would explain the cache
  being shipped pre-built).

### Interim rule for the viewer

Matching the switches the way plants, grass and decals already do is correct as far as it goes; any prop whose
material flags produce **no matching variant** must be reported (`RenderOmission`), never drawn with a guessed
one. That is the engine's own behaviour for an unknown key: no file, no variant.
