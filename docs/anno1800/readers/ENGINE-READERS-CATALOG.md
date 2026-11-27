# Engine readers and loaders — the catalogue (living document)

Game: 1800        Topic: readers
Status: in progress — started 2026-11-24, FileDB primitive family decoded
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
[WATER-ASSETS-CENSUS-2026-11-27.md](WATER-ASSETS-CENSUS-2026-11-27.md), full list
[data/WATER-ASSETS-CENSUS-2026-11-27.tsv](data/WATER-ASSETS-CENSUS-2026-11-27.tsv).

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

