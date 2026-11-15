# HARDCODE-FORMATS — literal audit of `IslandEditor.Formats` and `IslandEditor.Dds`

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Scope: every `.cs` file under `src\IslandEditor.Formats\` and `src\IslandEditor.Dds\`
(subfolders included, `obj\` excluded). No other project folder was edited.

Rule applied (AGENTS.md §"No hardcoded content. Read the shipped data."): a literal is allowed
only as (1) a binary-format constant with a citation, (2) a neutral identity for missing data,
printed as `RenderOmission`, or (3) a tool/IO rule derived from the frame, device or file — never a
game value typed in. Grouped rows are stated: an enum table is one row because every entry is a
member of the same published enum; the row names the range and the header it came from.

Verification environment: Anno 1800 install at
`C:\Program Files (x86)\Steam\steamapps\common\Anno 1800`, exe
`Bin\Win64\Anno1800.exe` (430,808,600 B). Exe evidence below is a **file offset** obtained by
mapping the VA through the PE section table (`image base 0x140000000`), so it can be re-checked
without a Ghidra project.

---

## 1. Fixed — literals removed, replaced or de-duplicated

| # | file:line (now) | value before | kind | source / citation | fix | why |
|---:|---|---|---|---|---|---|
| 1 | `FileDb\HeightPageTerrain.cs:186` | `DefaultScaleFactor = 1f` | **game value (wrong)** | Engine `ScaleFactor[3]` at VA `0x1451fd3b0` = `00 00 00 45 / 00 00 80 44 / 00 00 00 44` = 2048/1024/512. Verified at file offset `0x51FC9B0`. `docs/anno1800/readers/READER-CTTPAGE.md` §3.4, §8 item 3 | replaced by `EngineScaleFactors` indexed by band | `1.0` appears nowhere in the engine. It never fired on shipped data, but if it ever did it would silently produce a wrong height field. |
| 2 | `FileDb\HeightPageTerrain.cs:189` | `DefaultQuantBits = 8` | **game value (flat default)** | Engine `QuantBits[3]` at `0x1451fd3c8` = `06 00 00 00 / 07 00 00 00 / 08 00 00 00` = 6/7/8. Verified at file offset `0x51FC9C8`. READER-CTTPAGE §3.4/§3.6 | replaced by `EngineQuantBits` indexed by band | The shipped pages omit band 2's `QuantBits`; the value is band-dependent, not a constant 8. |
| 3 | `FileDb\HeightPageTerrain.cs` (removed) | `1_000_000f` / `1_000_000.0` | **guessed format fallback** | none — the bound was invented ("sane value") | removed; a present 4-byte field is read as `float`, a present 8-byte field as `double`; a present field that is not a positive finite number now throws | Deciding the type from the value is a guess. `ScaleFactor` is `float` in the shipped `ctt` schema and in `CHeightPage::DeserializeCTT 0x141dd11e0`. |
| 4 | `Dds\Program.cs:16` | `ProbeLength = 160` | **arbitrary size** | `dds.h`: `sizeof(DDS_HEADER)` 124 + magic 4, `sizeof(DDS_HEADER_DXT10)` 20 → 148 | uses `DdsHeader.ProbeLength` (148) | 160 was "rounded up" and duplicated a constant that already existed; the comment (128 + 20) did not even equal 160. |
| 5 | `Archive\RdaDirectory.cs` | `792`, `784`, `32`, `560`, `520` typed 17× in the parser | format constants, but repeated instead of using the declared ones | `Rda_ReadHeader 0x140076d80`, `Rda_NextBlock 0x140076ea0`, `CArchive_ReadDirectory 0x14007e480`; `docs/anno1800/engine/ENGINE-ARCHIVE.md` §1 | parser now uses `HeaderSize`, `FirstBlockOffsetPosition`, `BlockHeaderSize`, `EntrySize`, `PathSize` | one definition per format constant; a change cannot update half the parser. |
| 6 | `Archive\RdaDirectory.cs:26-29` | `4`, `8`, `16`, `24` | block-descriptor field offsets | descriptor is `{u32 flags, u32 count, u64 csize, u64 usize, u64 next}` — ENGINE-ARCHIVE §1 | named `BlockEntryCountOffset`, `BlockCompressedSizeOffset`, `BlockUncompressedSizeOffset`, `BlockNextOffset` | same reason; each offset now has its field name. |
| 7 | `Archive\RdaDirectory.cs:32` | `16` (declared, unused) | resident prefix (2 × u64) | block layout, ENGINE-ARCHIVE §1 | `ResidentSizesSize` now used by `ReadResidentBuffer` | the constant existed but the code typed 16 twice. |
| 8 | `Archive\RdaMemberReader.cs:14` | `1048576L` in `CopyTo` | I/O budget | tool rule (streaming copy granularity) | `CopyChunkSize` (named, declared as a budget in the comment) | the constant existed; the literal bypassed it. |
| 9 | `Archive\RdaKeyStream.cs:53-57` | `1908874353`, `214013`, `2531011`, `16`, `0x7FFF` typed again in `Keys` | binary-format constant (PRNG) | `srand(0x71C71C71)` + MSVC `rand()`; `B9 71 1C C7 71` at file offset `0x6B095`; `docs/anno1800/engine/ENGINE-SEQUENCE-ARCHIVES.md` lines 438-452 | `Seed`, `Multiplier`, `Increment`, `ResultShift`, `ResultMask` | the seed was declared and then retyped; one source now. |
| 10 | `Archive\RdaFileSystemIndexFile.cs:15` | `1` in `Write` and `Read` | tool cache format version | this file's own format (not shipped) | `Version` used in both directions | a version bump previously required editing two literals. |
| 11 | `FileDb\FileDbDocument.cs:212,217,268,274,297,298` | `32768`, `1`, `"None"` (7×) | FileDB dictionary base ids | `FUN_1400988b0` creates the dictionaries with bases **1** and **0x8000**; `"None"` is the reserved entry (`docs/anno1800/readers/READER-FILEDB.md` §1.2) | use `FileDbNames.None`, `.NoneTagId`, `.NoneAttributeId` | `FileDbNames` existed but was unused; the ids are now stated once. |
| 12 | `Archive\GameFileDatabase.cs:76,79,89,92` | `8`, `32`, `1 << 20`, `4 MiB` | footer word / minimum size / guard / IO budget | footer `-0x08` is the literal 8 (READER-FILEDB §1.3); 8-byte chunk header + 24-byte footer = 32 | `FooterWord`, `MinimumDocumentSize`, `MaximumDictionaryEntries`, `HashBufferBytes` (budget declared) | each is now named and classed; the dictionary cap is labelled a corruption guard, not content. |
| 13 | `Archive\GameFileDatabase.cs:83-84` | `size - 16`, `size - 12` | v2/v3 footer table offsets | READER-FILEDB §1.3: tag table at `len-0x10`, attribute table at `len-0x0C` | `TagTableOffsetFromEnd`, `AttributeTableOffsetFromEnd` | field names instead of bare offsets. |
| 14 | `Archive\GameFileDatabase.cs:299-302` | `600000`, `8`, `40` list capacities | scale guesses ("enough files/archives") | none | capacities removed; lists grow from the document | no value was read from them, but a fixed 600,000 is exactly the "chosen because it is enough" pattern. |
| 15 | `Archive\GameFileChecksum.cs:64` | `1024 * 1024` in the digest `FileStream` | I/O budget | tool rule | `StreamBufferBytes` (declared) | consistency with the other declared budgets. |
| 16 | `FileDb\FileDbField.cs:64,284` | `stackalloc char[32]`, `40` | formatting buffer / message truncation | tool rules | `ElementChars`, `ShortenLength` | the buffer constant existed unused; 40 was bare. |
| 17 | `FileDb\FileDbSchemaLibrary.cs:18,21,41,56` | duplicated `"IslandEditor.Formats.FileDb.Schemas."`, `16` | embedded-resource prefix / identity length | tool rule | `ResourcePrefix` used everywhere, `IdentityHexLength` | the literal was written twice with the same value. |
| 18 | `FileDb\FileDbXmlConverter.cs:438,450` | `200`, `"Content"` (6×) | report cap / XML root name | tool rule | `ReportedPathLimit`, `RootName` (both existed unused) | constants were declared but bypassed. |
| 19 | `Savegame\SavegameContainer.cs:47,108` | `0x78` | zlib CMF | RFC 1950 §2.2 (CM=8, CINFO=7 → 32 KiB window) | `ZlibCmfDeflate32K` | named and cited. |
| 20 | `Savegame\SavegameContainer.cs:144` | `1`, `0xFFFF` | FileDB node id range | ids 1..0x7FFF are tags, 0x8000.. attributes (comment already said so) | `FileDbNames.NoneTagId`, `ushort.MaxValue` | same ids as the document reader. |

---

## 2. Kept — binary-format constants (with citation)

### 2.1 `Archive\RdaDirectory.cs` — RDA V2.2 container

| file:line | value | format field | source / citation | why it stays |
|---|---|---|---|---|
| `:16` | `"Resource File V2.2"` | header `+0x000` version string | `Rda_ReadHeader 0x140076d80` compares it; `docs/anno1800/engine/ENGINE-ARCHIVE.md` §1 | the only accepted container version; `"Resource File V3"`/`V2.0` do not exist in the image (ENGINE-ARCHIVE §1). |
| `:18` | `784` (`0x310`) | u64 first block descriptor | `Rda_ReadHeader` reads the u64 at `+0x310` | proven offset. |
| `:20` | `792` (`0x318`) | header size | `Rda_ReadHeader` reads `0x318` bytes | proven size. |
| `:24` | `32` | block descriptor stride | `Rda_NextBlock 0x140076ea0` | proven stride. |
| `:32` | `16` | resident prefix (2 × u64) | block layout, ENGINE-ARCHIVE §1 | proven prefix. |
| `:40` | `560` (`0x230`) | directory entry size | `CArchive_ReadDirectory 0x14007e480` | proven stride; `count × 560` is validated against the block's uncompressed size. |
| `:42` | `520` | UTF-16 path field (260 chars) | same | proven field. |
| `:44` | `8` | u64 field width | same | binary width. |
| `:140-147` | `520/528/536/544` | Position / CompressedSize / UncompressedSize / ModificationTime | **measured**: `maindata\data0.rda` (294 entries) and `data1.rda` (57,000 entries) — `+544` is Unix seconds (`1526811513`), `+528 == +536` on all 57,000 entries | see §4 for the documentation discrepancy this measurement found. |

### 2.2 `Archive\RdaKeyStream.cs` — XOR stream

| file:line | value | field | source | why |
|---|---|---|---|---|
| `:14` | `1908874353` (`0x71C71C71`) | `srand` seed | `MOV ECX,0x71C71C71` at file offset `0x6B095` (inside `FUN_14006ba80`); ENGINE-SEQUENCE-ARCHIVES lines 438-452 | deterministic stream seed; verified in the shipped exe. |
| `:16` | `214013` (`0x343FD`) | LCG multiplier | MSVC `rand()`; same doc | library constant. |
| `:18` | `2531011` (`0x269EC3`) | LCG increment | MSVC `rand()` | library constant. |
| `:20` | `16` | result shift | `(state >> 16) & 0x7FFF` | algorithm constant. |
| `:22` | `0x7FFF` | result mask | same | algorithm constant. |

### 2.3 `Archive\GameFileDatabase.cs` — FileDB index

| file:line | value | field | source | why |
|---|---|---|---|---|
| `:41` | `"file.db"` | index file name | engine builds `"maindata/file.db"` from `0x1450551f8` (`boot_load_filedb_and_config 0x1400e0db0`); wide string at file offset `0x50547F8` | shipped name, not a guess. |
| `:70` | `0xFFFFFFFE` | footer sentinel (alternate) | `FileDb_ParseFooter 0x140099120` accepts -2 and -3; READER-FILEDB §1.3 | format constant. |
| `:71` | `0xFFFFFFFD` | footer sentinel | same | format constant. |
| `:76` | `8` | footer word at `len-8` | READER-FILEDB §1.3 (`-0x08`, u32, value `8`); only its high half is tested | format constant, now named. |
| `:79` | `8 + 24` | minimum document | 8-byte chunk header (`FileDb_WriteTag 0x140098f20` stores `(u64)tag << 32`) + 24-byte footer | format constant. |
| `:83-84` | `16`, `12` | v2/v3 table offsets | READER-FILEDB §1.3 | format constant. |
| `:89` | `1 << 20` | dictionary entry cap | corruption guard, not content | keeps a damaged file from allocating. |
| `:92` | `4 MiB` | hash read buffer | IO budget, declared through `RenderProvenance.DeclareBudget` | not a document value. |

### 2.4 `Archive\GameFileChecksum.cs`

| file:line | value | field | source | why |
|---|---|---|---|---|
| `:48` | `"checksum.db"` | checksum file name | engine path string `0x1450551c8`; wide string at file offset `0x50547DA` | shipped name. |
| `:49` | `"file.db"` | hashed file name | `0x1450551f8` | shipped name. |
| `:50` | `"checksum.db"` | wide marker to locate the salt | wide string at `0x50547DA` | search anchor. |
| `:54` | `4096` | max backward scan | budget; measured distance is **130** bytes (`0x50547DA - 0x5054758`) | declared as a budget. |
| `:59` | `32` | salt length | measured: ASCII `5443083368c9be33b50e3fdb3a8fa287` at file offset `0x5054758`, 32 lowercase hex chars | format of the value the engine hashes. |
| `:62` | `4 MiB` | exe scan chunk | IO budget (declared) | tool rule. |
| `:63` | `64` | scan overlap | must be ≥ the 22-byte wide marker | tool rule. |
| `:64` | `1 MiB` | digest read buffer | IO budget (declared) | tool rule. |

### 2.5 `FileDb\FileDbDocument.cs` / `FileDbField.cs`

| file:line | value | field | source | why |
|---|---|---|---|---|
| `FileDbDocument.cs:18,20` | `8`, `12` | RIFF form-type offset / minimum RIFF header | public RIFF layout (`"RIFF"`, u32 size, form type) | only used to reject a `.ani` cursor early. |
| `FileDbDocument.cs:248` | `6`, `-4` | v1 tag-table offset | v1 has no sentinel; last u32 is the table offset (`FileDb_ParseFooter`) | format constant; the `2` floor is documented as a sanity bound. |
| `FileDbField.cs:36,40,45,48` | `1/2/4/8` | value widths | FileDB value types; the engine's typed accessors are `FUN_140099a40` (1 B), `0x1400997c0` (4 B), `0x140099680` (8 B), `FileDb_ReadStringField 0x14009da60` (UTF-16) | binary widths. |

### 2.6 `FileDb\HeightPageTerrain.cs`

| file:line | value | field | source | why |
|---|---|---|---|---|
| `:59` | `32768` | raw zero of a page sample | `docs/anno1800/island/HEIGHT-PAGE.md`; mesh `world = raw/256 − 128` | proven zero point. |
| `:63` | `256f` | raw units per world unit | `DAT_14550d480 = 0x3b800000`; `docs/anno1800/island/HEIGHT-PAGE.md` | proven scale. |
| `:186` | `2048/1024/512` | `ScaleFactor[3]` | VA `0x1451fd3b0`, file offset `0x51FC9B0` | engine value, not a viewer default. |
| `:189` | `6/7/8` | `QuantBits[3]` | VA `0x1451fd3c8`, file offset `0x51FC9C8` | engine value. |
| `:161` | `0..65535` | page sample range | schema `ctt.xml`: `//Downsampled/map` is `UInt16` | storage width. |
| `:241` | `1..16` | QuantBits validity | shift bound for `2^(q-1)` in an `int`; labelled a validity bound | rejects corruption; no game value. |

### 2.7 `Savegame\SavegameContainer.cs`

| file:line | value | field | source | why |
|---|---|---|---|---|
| `:37` | `792` | header | same envelope as `.rda` (`Rda_ReadHeader 0x140076d80`) | proven. |
| `:38` | `32` | block descriptor | `Rda_NextBlock 0x140076ea0` | proven. |
| `:39` | `24` | next-header field | descriptor `+24` | proven. |
| `:43` | `1 << 16` | chain guard | loop guard, not content | prevents an unbounded walk. |
| `:47` | `0x78` | zlib CMF | RFC 1950 §2.2 | format constant. |
| `:142` | `12` | minimum payload for the document sniff | 8-byte node header + 4-byte id | format constant. |

### 2.8 `IslandEditor.Dds\DdsHeader.cs` — DDS, `dds.h`

| file:line | value | field | source | why |
|---|---|---|---|---|
| `:21` | `0x20534444` | `DDS_MAGIC` | `dds.h`; the engine tests the same dword at `0x141db90f7` | format magic. |
| `:22` | `124` | `sizeof(DDS_HEADER)` | `dds.h`; engine only requires 0x80 bytes (`0x141db9179`) — the stricter check is documented in the file | format size. |
| `:23` | `32` | `sizeof(DDS_PIXELFORMAT)` | `dds.h` | format size. |
| `:24` | `4 + 124` | header including magic | `dds.h` | format size. |
| `:25` | `20` | `sizeof(DDS_HEADER_DXT10)` | `dds.h` | format size. |
| `:26` | `148` | probe length | sum of the two structures | format size. |
| `:29-41` | `0x00800000`, `0x200`, `0x200000`, `0x1`, `0x2`, `0x4`, `0x40`, `0x200`, `0x20000`, `0x4` | `DDSD_*`, `DDSCAPS2_*`, `DDPF_*`, `D3D10_RESOURCE_MISC_TEXTURECUBE` | `dds.h`/`d3d10.h`; engine tests quoted at `0x141db926b`, `0x141db927c`, `0x141db928a` | format flags. |
| `:109-129,156-159` | `4,8,12,…,140` | `DDS_HEADER`/`DXT10` field offsets | `dds.h` layout; the offset table is reproduced in `docs\anno1800\readers\DDS-READER.md` §1 | struct offsets. |
| `:251,255,259,263` | `0x41`, `0x40`, `32`, `24`, `8` | engine's legacy format tests | `CMP ECX,0x41 / CMP EAX,0x20` at `0x141db9601`, `0x40/0x20` at `0x141db9612`, `0x18` at `0x141db9623`, `0x8` at `0x141db9633` | reproduces the engine exactly. |
| `:134-137,143,160` | `1` | mip/depth/array "0 means 1" | `dds.h` convention; engine does `max(1, value)` at `0x141db92ff` | format convention. |

### 2.9 `IslandEditor.Dds\DdsFormatTables.cs`

| file:line | value | field | source | why |
|---|---|---|---|---|
| `:16-135` | `0..118` | `DXGI_FORMAT` | `dxgiformat.h` (Windows SDK), enum members copied verbatim | published enum; names are the members. |
| `:144-199` | `0..199` | `D3DFORMAT` numeric members | `d3d9types.h`; compressed/YUV members are `MAKEFOURCC` and are matched as strings | published enum. |
| `:206-220` | 14 FourCC strings | `dwFourCC` | `dds.h` + `d3d9types.h` FourCC members + vendor `ATI1/BC4U/ATI2/BC5U` | published vocabulary. |
| `:225-239` | block descriptions | report text | same headers | documentation text only. |
| `:244-249` | `0..4` | `D3D10_RESOURCE_DIMENSION` | `d3d10.h` | published enum. |
| `:284-325` | engine enum per DXGI | `EngineAcceptsDxgi` | `0x141db9090` DX10 switch; case addresses listed per row | engine behaviour, address per row. |
| `:335-379` | 45 dwords | `EngineFormatToDxgi` | `DAT_1451f5920`; **re-checked today**: 45 dwords at file offset `0x51F4F20` are `0,55,45,20,40,88,28,31,29,87,65,61,49,88,85,46,62,56,54,57,41,42,34,16,17,6,7,10,12,2,3,24,26,71,72,74,75,77,78,80,83,95,96,98,99` — identical to the array | engine table, verified byte-for-byte. |

### 2.10 `IslandEditor.Dds\Program.cs`

| file:line | value | field | source | why |
|---|---|---|---|---|
| `:20` | `"maindata"` | install subfolder | engine builds `"maindata/file.db"` from `0x1450551f8`; READER-FILEDB §1.2 | shipped layout; the tool also accepts a folder that already is `maindata`. |
| `:23` | `20000` | progress interval | console output rule | not game data. |
| `:255` | `50` | per-file failure lines in the report | report cap; the count is always printed | not game data. |
| `:329` | `1024^3` | GiB conversion | unit conversion | not game data. |

---

## 3. Values deliberately **not** invented

| place | situation | behaviour |
|---|---|---|
| `HeightPageTerrainDecoder.Decode` | a band has no `ScaleFactor`/`QuantBits` **and** the band index is outside the 3-entry engine table | the level is dropped and an entry is added to `HeightPageTerrain.Omissions` (`RenderOmission`); `Describe()` prints it. No coefficient is guessed. |
| `HeightPageTerrainDecoder.ReadScaleFactor` | a present field is not a positive finite number, or has an unsupported width | `InvalidOperationException` — a corrupt document is reported, not patched with a default. |
| `DdsHeader.Classify` | DXGI/FourCC/mask vocabulary cannot name the format | returns `"NOT FOUND"` with the header bytes; no layout is guessed from the block size. |
| `DdsHeader.Classify` | non-contiguous mask, or mask total > `dwRGBBitCount` | `NOT FOUND`, not a partially correct name. |

---

## 4. Documentation defect found while measuring (not a code change)

`docs\anno1800\engine\ENGINE-BOOT-ORDER.md` §8 says the RDA directory entry is
`Position +0x208, CompressedSize +0x210, ModificationTime +0x218, UncompressedSize +0x220`.

Measured on `maindata\data0.rda` (294 entries) and `maindata\data1.rda` (57,000 entries):

- `+0x210 == +0x218` on all 57,000 entries of `data1.rda`;
- `+0x220` is `1526811513` for the first `data0.rda` entry, i.e. a Unix timestamp (2018-05-20).

So the order is `Position, CompressedSize, UncompressedSize, ModificationTime`, which is the order
`RdaDirectory.ReadEntry` has always used. The code was **not** changed; the doc line should be
corrected. Sample size: 57,294 entries across two archives.

---

## 5. Verification runs

1. `dotnet build src\IslandEditor.Formats\IslandEditor.Formats.csproj -p:BaseOutputPath=…\build-fmt\`
   → **0 warnings, 0 errors**.
2. `dotnet build src\IslandEditor.Dds\IslandEditor.Dds.csproj -p:BaseOutputPath=…\build-dds\`
   → **0 warnings, 0 errors**.
3. `DdsAudit.exe "<game>" --out docs/anno1800/audit/DDS-INVENTORY.md` against the real install, **all**
   shipped `.dds`: `file.db v3: 442,067 live files, 38 archives`; **160,374** `.dds`,
   **39,222,297,477 B**, **0 unreadable** — `docs/anno1800/audit/DDS-INVENTORY.md` lists every format and
   the reader that decodes it. This exercises
   `GameFileDatabase` (footer, dictionary, archive list), `RdaDirectory` (all constants),
   `RdaMemberReader` and `DdsHeader` over every archive in the index.
4. `SequenceCore.exe --height-page` on three shipped `.ctt` pages extracted from the live index
   (`moderate_3rdparty06_01` `0x2`/`0x3`, `colony02_3rdparty10_01` `10x10`). All three decode to
   `528×528` finest, `66×66` downsampled, and bands
   `2048/q6`, `1024/q7`, `512/q8` — the engine table values. Band 2's `QuantBits` is absent from
   the document and now comes from `0x1451fd3c8` instead of the old flat `8`.
5. Exe re-checks quoted above: `0x6B095` (seed), `0x5054758`/`0x50547DA` (salt/marker),
   `0x51FC9B0`/`0x51FC9C8` (height bands), `0x51F4F20` (engine format table).

---

## 6. Top 15 — removed or proved

**Removed / replaced (7):**

1. `DefaultScaleFactor = 1f` — not an engine value; replaced by `{2048,1024,512}` at `0x1451fd3b0`.
2. flat `DefaultQuantBits = 8` — replaced by `{6,7,8}` at `0x1451fd3c8` (band-dependent).
3. the `1_000_000` "is it a float or an int" heuristic — deleted; type comes from the format.
4. `Program.ProbeLength = 160` — replaced by the `dds.h`-derived `DdsHeader.ProbeLength` (148).
5. `GameFileDatabase` list capacities `600000/40/8` — deleted (scale guesses with no source).
6. seven bare FileDB id literals (`1`, `32768`, `"None"`) — routed through `FileDbNames`.
7. seventeen bare RDA layout numbers + the PRNG seed/multiplier/increment typed twice — routed
   through their declared constants.

**Proved must stay (8):**

8. `"Resource File V2.2"`, `792`, `784`, `32`, `560`, `520` — `Rda_ReadHeader 0x140076d80` /
   `Rda_NextBlock 0x140076ea0` / `CArchive_ReadDirectory 0x14007e480`.
9. entry fields `+520/+528/+536/+544` — measured on 57,294 shipped entries (`+544` = Unix mtime).
10. `0x71C71C71`, `0x343FD`, `0x269EC3`, `>>16`, `&0x7FFF` — `MOV ECX` at file `0x6B095`, MSVC
    `rand()`.
11. `0xFFFFFFFE/0xFFFFFFFD`, footer word `8`, table offsets `16/12`, minimum `32` — FileDB footer,
    READER-FILEDB §1.3.
12. `checksum.db` / `file.db` / salt length `32` — engine path strings at `0x50547DA`/`0x50547F8`,
    salt at `0x5054758`.
13. `32768`, `256f` — `DAT_14550d480 = 0x3b800000`, `docs/anno1800/island/HEIGHT-PAGE.md`.
14. DDS `0x20534444`, `124`, `32`, `20`, `148`, all `DDSD_*`/`DDPF_*`/`DDSCAPS2_*` flags — `dds.h`,
    engine tests quoted at `0x141db90f7..0x141db9633`.
15. DDS format tables (DXGI 0..118, D3DFORMAT 20..199, 14 FourCC, resource dimensions, the 45-entry
    `DAT_1451f5920` map) — published headers, and the engine map re-dumped byte-identical from file
    offset `0x51F4F20`.

---

## 7. Open

- `HeightPageTerrain.Omissions` is populated and printed by
  `HeightPageTerrainDecoder.Describe`, but no consumer in another project prints it yet
  (`IslandEditor.Viewer\TerrainHeightPages.cs`, `IslandEditor.Sequence`). Wiring it into the viewer's
  `RenderOmission` report is a follow-up outside this folder.
- `DdsHeader` still reads the `DDS_HEADER` fields through numeric offsets (`bytes[76..]`, …). They
  are the published `dds.h` struct offsets and are reproduced in `docs\anno1800\readers\DDS-READER.md` §1, so they
  are cited, but they are not named constants. Naming all 20 would be churn without a behavioural
  change; left as is.
- `GameFileDatabase` resolves `ArchiveFiles` names by taking the file name and combining it with the
  folder that holds `file.db`. That is a path rule (the document stores `maindata/…` names while the
  caller passes `…\maindata`), documented at the call site; `ArchiveNames` keeps the stored names.
- `FileDbSchema.Parse` matches the element names of **our own embedded schema XML** (`Field`,
  `Document`, `XmlName`, `Path`, `Type`, `List`, `SizeField`). Those are the schema file grammar,
  not game values.
