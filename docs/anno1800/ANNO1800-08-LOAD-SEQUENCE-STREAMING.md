# Anno 1800 — load sequence, command stream and streaming

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-15 (newest source: `audit/TERRAIN-STREAM-2026-11-15.md`; exe facts 2026-11-08)
Supersedes: `anno1800/engine/ANNO1800-RENDER-MESSAGES.md`, `anno1800/engine/ENGINE-BOOT-ORDER.md`,        Superseded by: -
`anno1800/engine/ENGINE-RUNTIME-CHAIN.md`, `anno1800/engine/ENGINE-SEQUENCE-CONFIG.md`,
`anno1800/engine/ENGINE-SEQUENCE-ISLANDS.md`, `anno1800/engine/ENGINE-SESSION-LOADER-JOB.md`,
`anno1800/engine/ENGINE-STREAMING.md`, `anno1800/engine/ENGINE-TERRAIN-MESSAGE-MAP.md`,
`anno1800/island/ISLAND-PIPELINE-MASTER.md`, `anno1800/island/ISLAND-READER-CHAIN.md`,
`anno1800/island/STREAMING.md`, `anno1800/process/SEQUENCE-FIRST.md`,
`anno1800/readers/READER-COMMAND-STREAM.md`, `anno1800/reference/testings/FILEIO-TRACE.md`,
`anno1800/scene/SCENE-CAPTURE-2026-11-12.md`, `audit/TERRAIN-STREAM-2026-11-15.md`
Primary elsewhere: `anno1800/readers/ENGINE-READERS-CATALOG.md` §7 / §7.1 / §7.2 (live, deepseek — the named
loaders and the `0x141dbeb20` island chain); the full opcode table stays a file:
[`engine/ANNO1800-RENDER-MESSAGES.tsv`](engine/ANNO1800-RENDER-MESSAGES.tsv) (339 rows, `opcode name case`).
Linked subsystems: `ANNO1800-01-CONTAINERS-FILEDB.md` (file.db / RDA / archive priority — §1.4 here is the
summary it inherits), `ANNO1800-07-ISLAND-DOCUMENTS.md` (`gamedata.data`/`rd3d.data` fields),
`ANNO1800-09-TERRAIN-PAGES-MESH.md` (`.ctt`, `.tmc`, node tree), `ANNO1800-16-RENDERER-CORE.md` (frame/job threads),
`ANNO1800-20-EXE-MAP-TOOLING.md` (Ghidra/BN/inventory how-to).
Ledger rows: none yet — proposed rows in §Z

Labels: **CONFIRMED** = address + instruction (or shipped-data counts); older sources wrote this as
PROVEN, it is the same class. **INFERRED** = a reading of confirmed instructions with a link missing.
**OPEN** = searched, not settled. **NOT FOUND** = searched exhaustively as stated, absent. Everything is
Anno 1800 (`Anno1800.exe`, image base `0x140000000`, SHA-256 `c323fd6b…da1e7`, 430,808,600 bytes,
2026-06-13 16:20:43, 18 sections) unless a line says otherwise.

---

## 0. Section map

| source | → here |
|---|---|
| `engine/ENGINE-BOOT-ORDER.md` §1–2, §15 | §1.1–1.3 |
| ENGINE-BOOT-ORDER §3–9, §13–14, §16 (file.db, RDA, priority, VFS, mods, checksum, editor) | §1.4 (summary for ANNO1800-01), §1.5, §O |
| ENGINE-BOOT-ORDER §10–11 | §1.6 |
| `engine/ENGINE-SEQUENCE-CONFIG.md` all | §2 |
| `engine/ENGINE-SESSION-LOADER-JOB.md` all | §3.1–3.5, §5.3 |
| `engine/ENGINE-SEQUENCE-ISLANDS.md` §0–1 | §6.1–6.2; §2.1 → §4.4; §2.2–2.5 → §3.2–3.4, §5.3; §2.6–2.9 → §6.3–6.5; §3 → §6.6; §4–5 → §3.4, §6.4; §6 → §6.8, §C; §7 → §6.7 |
| `readers/READER-COMMAND-STREAM.md` §0–6, §8–9 | §4, §5.3; §7 → §C 9–11, §C.1 |
| `engine/ANNO1800-RENDER-MESSAGES.md` | §5.1 + the TSV |
| `engine/ENGINE-TERRAIN-MESSAGE-MAP.md` §1, §4–6 | §5.2; §2–3, §7–9 → §5.4, §C 12–15 |
| `island/ISLAND-PIPELINE-MASTER.md` §1–9, §12 | §6.7; §10 → §3.4, §4; §11 → §C.1 |
| `island/ISLAND-READER-CHAIN.md` | §6.4, §6.7, §C 2–4 |
| `engine/ENGINE-STREAMING.md` §0–1 | §6.3, §7.1–7.4; §2–3 → §7.5; §4 → §7, §Z; §5–7 → §7.4, §O |
| `island/STREAMING.md`, `process/SEQUENCE-FIRST.md`, `audit/TERRAIN-STREAM-2026-11-15.md` | §8 |
| `engine/ENGINE-RUNTIME-CHAIN.md` | §9.1 |
| `reference/testings/FILEIO-TRACE.md` | §9.2 |
| `scene/SCENE-CAPTURE-2026-11-12.md` | §10 |

---

## 1. Engine boot: process entry → `file.db` → asset XML

### 1.1 Startup chain to the first `maindata` read

| step | address | evidence | label |
|---|---|---|---|
| PE entry | `0x159a40020` (section `.xtls`) | `AddressOfEntryPoint`; stub runs a relocation loop and `jmp 0x159a3f000` | CONFIRMED |
| protected entry body | `0x159a3f000` | obfuscated/VM-style code; the decompiler reduces it to `LOCK/UNLOCK` + unreachable blocks | CONFIRMED (not analysable without unpacking) |
| game `main` | `0x14004ddb0` | reads `__argc`/`__argv` (`0x1443e9718`, `0x1443e9720`), scans tokens, calls `0x1400de180` at `0x14004de53` | INFERRED as `main` (no CRT edge: 0 `E8` callers, 0 absolute pointers) |
| game init | `0x1400de180` | 4,431-byte init; calls `0x1400e12e0` at `0x1400de9cf` | CONFIRMED |
| load step | `0x1400e12e0` | separate 1,188-byte function; calls boot `0x1400e0db0` at `0x1400e1387` (ordinary call, not recursion) | CONFIRMED |
| boot / first read | `0x1400e0db0` | 1,313 bytes, `0x1400e0db0`–`0x1400e12d1`; `0x1400e0e0d lea rdx,[0x1450551f8]` → `0x1400e0e18 call 0x140051850` (wstring build) → `0x1400e0e29 call 0x14007d2a0` | CONFIRMED (Capstone re-disassembly 2026-11-08) |

`0x1450551f8` = UTF-16 `maindata/file.db` (file offset `0x50547f8`, `.xtext`). `uStack_60` is a 32-byte
buffer that receives the MD5 of the file (`0x14009c4b0`). **`maindata/file.db` is read before any
`maindata\*.rda` and before any config XML** — CONFIRMED. Names such as `boot_load_filedb_and_config`
are `SourceType.AI` annotations from the analysis, not evidence.

**Do not trust Binary Ninja's inline string hints here**: BN shows `0x145051040` as `properties.xml` and
`0x145052520` as `templates.xml`; those bytes are `"({}, {}) from {}"` and binary data. The real operands
are `0x145055280` and `0x145055220` (the encoded `disp32` is the evidence). Same failure class as
`PyInit_TextSources`, `PyInit_Anno6`, `data_1462bc7b8` (`analysis/README.md`).

### 1.2 Ordered reads in the boot function (linear — no branch reorders them)

| # | read | string | call site → callee |
|---|---|---|---|
| 1 | `maindata/file.db` | `0x1450551f8` | `0x1400e0e29` → `0x14007d2a0` (`CFileTree_Load`); failure → `return 0`, boot aborts |
| 2 | `maindata/checksum.db` | `0x1450551c8` | `0x1400e0e85` → `0x1400e0450` (`LoadFileWithHash`, call `0x1400e0e99`); only after file.db succeeded |
| 3 | `data/config/export/main/asset/assets.xml` | `0x1450510f0` | `0x1400e0eb3` → `0x1400e01a0` (`LoadXmlByPath`, `0x1400e0ec0`) |
| 4 | `data/config/export/main/asset/properties.xml` | `0x145055280` | `0x1400e0eda` → `0x1400e01a0` (`0x1400e0ee7`) |
| 5 | `data/config/export/main/asset/templates.xml` | `0x145055220` | `0x1400e0f01` → `0x1400e01a0` (`0x1400e0f0e`) |
| 6 | `maindata/benchmark.rda` (optional) | `0x1450552e0` | `0x1400e0f28` → `0x140052fe0` (`0x1400e0f35`), split on `|` at `0x1400e0f50..0x1400e0fd1`, then `0x140080500` / `0x14007e480`; direct mount `0x1400e10a6 call 0x14007e480` |

Order: `file.db → checksum.db → assets.xml → properties.xml → templates.xml → benchmark.rda` — the call
order in the binary, CONFIRMED (not a dependency guess). Additional calls in the body: `0x1400e0e48`,
`0x1400e0e54` → `0x140082410` twice on `[obj+0x110]` right after file.db opens; `0x1400e0e65` →
`0x1400813a0` when `byte[obj+0x1b0] != 0`; `0x1400e105c`, `0x1400e107c` → `0x140080500` (`VFS_Exists`) in
the benchmark block. Viewer note: `GamePathTable` (`src\IslandEditor.Core\Games\GameProfiles.cs`) lists
`assets.xml`, `templates.xml`, `properties.xml` — a catalogue order, not the engine's call order.

`CFileTree_Load` `0x14007d2a0`: `FUN_140079700` (probe) → `FUN_1400982f0` (reader ctor) →
`CFileIO_LoadAndHash` `0x14009c4b0` (loads via `0x14009deb0`, MD5 `0x144416a40` init / `0x144416a90`
update / `0x1444168e0` final — the file is hashed **as it is loaded**) → `FileDb_ParseFooter` `0x140099120`
→ lookup of `ArchiveMap` (`0x145050530`) at `0x14007d33b` → `CFileTree_ReadSections` `0x14007db50`.

OPEN after `0x1400e0f35`: `enginesettings`, `ambientsettings`, `material_sets`, `prop_sets`, `camera.xml`
are exe literals read by other functions — §2 traces them. OPEN: what `LoadFileWithHash` does with the
digest (compare/log) — the comparison branch is not read.

### 1.3 `file.db` sections requested, and the archive mount loop

`0x14007db50` requests, in order: `FileTree` (`0x145050540`, id 3, `0x14007de8f`), `ArchiveFiles`
(`0x145050550`, id 6, `0x14007ded7`), `LastArchiveFile` (`0x145050560`, field `0x8009`, `0x14007dfab`),
`ResidentBuffers` (`0x145050570`, id 7, `0x14007e000`); `ArchiveMap` (id 2) is looked up by `0x14007d2a0`.
It then opens every `ArchiveFiles` entry in vector order (`0x14007e3f9..0x14007e437`):

```asm
0x14007e402  mov ecx,0xa8 ; 0x14007e407 call 0x1443d5968   ; allocate a CFileIO node
0x14007e419  call 0x14007d080                               ; ArchiveFiles[index] = [vfs+0x50] + index*0x28
0x14007e424  call 0x14007c870                               ; open that archive
0x14007e42d  mov [rcx+r14*8],rax ; 0x14007e431 inc r14 ; 0x14007e434 cmp r14,rsi ; 0x14007e437 jb 0x14007e402
```

Shipped list (file.db offset `0x1b62cd30`, section 6): `maindata/data0.rda` … `maindata/data33.rda`,
`de_de0`, `en_us0`, `fr_fr0`, `ru_ru0` (38); `LastArchiveFile` repeats `maindata/ru_ru0.rda` at
`0x1b62d920`. The names are stored verbatim (UTF-16) — `0x14007c870` → `0x1400757a0` copies, then
`0x14007ee90`. A separate, bounded builder exists: UTF-16 `maindata/{}{}.rda` `0x1450c5e18` (file offset
`0x50c5418`) in `0x140728380(param_1, u16 index)` (rejects `index > 10`, 0x40-byte record at
`[global+0x518 + index*0x40]` via `0x140232b70`, formats with `0x140411770`, calls
`0x140079700(path, 0x8000000)`); only caller `0x140727d80` at `0x140727ec8` (checks `index < 0xb`,
`[global+0x524 + index*0x40]`; called from `0x1403f0d58`, `0x1407281db`, `0x140728499`, `0x1407284b8`,
`0x14249a777`, none the boot) — the language/selection path, runtime-populated table.

**Direction of `0x14007db50`: polymorphic on `byte [obj+0x40]`** (Binary Ninja Pseudo-C + `E8` callee set,
2026-11-08) — CONFIRMED by the predicate: `== 0` WRITE arm (`0x140098f20` "FileTree" → `0x140084920`
fields → `0x140098ec0` WriteEnd → "ArchiveFiles" → `0x140084980` per 0x28-byte record); else READ arm
(`HashMap_Find(obj+0x48, FNV1a64(name))`, FNV `0xcbf29ce484222325` / `0x100000001b3`, `0x14009c350`
SelectChunk, `0x140084920`, `0x140084a20` per record). The section id is a `uint16` at `entry+0x30` of the
name→id map; `0x140098f20` is `(obj, const char* name)` → `0x1400b1cc0(obj+0x48, name)` then appends
`(id << 32)`. The boot runs the read arm; `0x14007db50` does **not** call `0x14007e480`.

### 1.4 `file.db`, archive priority and the VFS — summary carried for `ANNO1800-01-CONTAINERS-FILEDB.md`

Owner of the container format is ANNO1800-01; these facts exist only in `ENGINE-BOOT-ORDER.md`, so they are
kept here compactly until 01 carries them.

**Container.** BlueByte FileDB **v3** (`08 00 00 00 FD FF FF FF`; v2 = `FE FF FF FF`), 589,185,296 bytes.
Records `u32 length, u32 id` (the 8-byte header is `u32 len, u16 tag, u16 0`), payload padded to 8;
`id <= 0` closes, `id >= 0x8000` attribute, else opens a tag. Footer (last 16 bytes at `0x231e4100`):
`0x231e3ff8` section-table offset, `0x231e4050` field-table offset, `8`, sentinel `0xFFFFFFFD`
(`0x140099120` reads the last `0x18` bytes, also accepts `0xFFFFFFFE`; `0x140098f20` `FileDb_WriteTag` is
the mirror writer). v1 (up to GU 12): `u16 id`, 7-bit lengths, unpadded, dictionary `name\0 + u16 id`,
single `int32` offset at −4; v2/v3: −32 zero 8 B, −24 `u32 0, u32 nodeCount`, −16 tag offset, −12 attribute
offset, −8 magic; dictionaries `u32 count, u16 ids[count]`, NUL names padded to 8. Sources:
RDAExplorer wiki *file.db-format* (v1), FileDBReader wiki *compression version 2 & 3*,
`BBStructureParser_V1.cs` / `_V2.cs` (`ReadNextOperation`, `ReadAttribContent`, `ParseDictionary`),
`Versioning.cs`, `VersionDetector.cs` (`GetOffsetToOffsets` 4 for V1, 16 for V2/V3), xforce
`xml_filedb_reader.cc` (`FileDbWriter::write`, `_write_table`, `_write_remainder`), `AnnoMods.BBDom`
(`third_party\AnnoMods.BBDom.dll`, `IslandEditor.Formats.csproj:31-32`).

Section table (`0x231e3ff8`): count 6, ids `2, 3, 6, 4, 5, 7` = `ArchiveMap` (header at `0x00`, empty),
`FileTree` (header `0x08`, 459 MB body `0x10..0x1b62cd30`), `ArchiveFiles` (`0x1b62cd30`), `PathMap`,
`FileMap` (schema names; ids 4/5 are also the directory / child-list tags), `ResidentBuffers`
(`0x1b62d950`). Field table (`0x231e4050`): 11 = `0x8001 FileName`, `0x8002 ArchiveFileIndex` u32,
`0x8003 Flags` u32, `0x8004 Position` u64, `0x8005 CompressedSize` u64, `0x8006 UncompressedSize` u64,
`0x8007 ModificationTime` u64 Unix s, `0x8008 ResidentBufferIndex` u32, `0x8009 LastArchiveFile`,
`0x800A Size` u32, `0x800B Buffer`; `0x8000` = structural `Name`. First bytes at file offset 0:
`len=0 tag=2`, `len=0 tag=3`, `len=0 tag=4` dir "data", `len=8 tag=0x8000` "data" (first string at offset
32), `tag=1`, `tag=4` "addon01" (`len=14`) — `{payloadLength, tagId}` pairs, not child count/flags/id/size
(the brief's assumption was wrong); a list ends with a zero-length `0x0000`.

Grammar (whole-file walk `0x10..0x1b62cd30`): `directory := tag4 Name tag1 tag5 {entry} tag0`; file :=
`Name tag1 FileName [ArchiveFileIndex] [Flags] [Position] [CompressedSize] [UncompressedSize]
[ModificationTime] [ResidentBufferIndex] tag0`. Tag counts: `0x0000` 1,106,447; `0x0001` 1,068,118;
`0x0004`/`0x0005` 19,164 each; `0x8000` 1,068,155; `0x8001` 1,048,916; `0x8002` 1,043,532; `0x8003`
612,822; `0x8004` 442,032; `0x8005`/`0x8006` 442,035; `0x8007` 441,372; `0x8008` 3,412; `0x8009`/`0x800A`/
`0x800B` 1 each. Leaf example at `0x94680`: `english.txt` → `data/blacklists/english.txt`,
`ArchiveFileIndex` 16, `Position` 568314216, sizes 2746, `ModificationTime` 1612286036 (next entry
`french.txt` at `0x94740`). Variants: a `PathMap` node carries two anonymous `0x8000` attributes (never
rebuild paths by concatenation); 17,093 of 1,048,916 records are wrapped in a `FileMap` node; `FileName`
(UTF-16LE, no terminator) is the only authoritative path.

Counts (whole file, `tools\FileDbDiff\filedb_layout_probe.py`): 1,048,916 file records = 1,048,916
distinct `FileName` (**zero duplicate paths**); `Flags = 8` tombstones 606,849; `Flags = 4` resident
5,278; `Flags = 1` 695; no `Flags` 436,094; no `ArchiveFileIndex` 5,384 (= `data0.rda`; no record stores
0); **live 442,067** = 441,372 flat entries + 695 nested `*.a7m|gamedata.data` / `|rd3d.data` records;
node count `u32@-20` 6,650,774 = 6,650,773 nodes + root (`xml_filedb_reader.cc:562` `_node_count = 1`,
written at line 539); walk tags / attributes / terminators 1,106,453 / 5,544,320 / 1,106,454; content end
`0x231E3FF8` exact. **Correction:** the earlier "7,757,227 records" = 6,650,773 nodes + 1,106,454
terminators (§C). Omission rule (AnnoRDA `FileSystemWriter.cs`): every numeric attribute is written only
when non-zero — absent means 0; residency is `Flags & 4` and an absent `ResidentBufferIndex` means buffer 0
(5,278 resident, 3,412 with index, 1,866 = `.cfg` files in buffer 0, the 41 MB `<Config>` blob).
Tombstone: `0x140080500` computes `~(byte)(*(uint*)(entry+0x28) >> 3) & 1` — bit 3 set ⇒ "not
existing" (example `data/addon01/config/game/asset/balancing/balancing.xml`, index 13, `Flags=8`).
Resident bodies (`0x1b62d960`: `len=4 tag=0x800A` = `0x027e15b6`): `0x1b62d970` 41,817,526
`<Config><ConfigType>MAIN`; `0x1de0ef50` 52,332,121 binary `02 00 01 80`; `0x20ff75d8` 18,036,182
`<Info><BoundingBox>`; `0x2212abd8` 17,535,987 `<DummyRoot><hasValue>1`. Lookup example
(`filedb_path_lookup.py`): `assets.xml` → index 33, `Position` 306648, size 289292488, time 1731330697
(2024-11-11); `...ambientsettings/local/3rd_party_jailer.xml` omits the index, `Position 92807`,
size 2724.

**RDA reader.** `0x140076d80` `Rda_ReadHeader` reads **0x318 = 792** bytes, compares `Resource File V2.2`
(`0x145050360`) — viewer `RdaDirectory` `HeaderSize = 792`, `FirstBlockOffsetPosition = 784`,
`BlockHeaderSize = 32`, `EntrySize = 560`, `PathSize = 520`. `0x140076ea0` `Rda_NextBlock` (block header in
the reader at `+0x3c0` flags u32, `+0x3c4` count u32, `+0x3c8` compressed u64, `+0x3d0` uncompressed u64,
`+0x3d8` next u64 — re-read 2026-11-29, `0x140076eee mov rax,[rbx+0x3d8]`), `0x140076f80` `Rda_LoadBlock`
(0x230-byte entries: path `+0x000` 520 B, `+0x208` offset, `+0x210`
compressed, `+0x218` uncompressed, `+0x220` time; shipped archives store uncompressed, `+0x210 == +0x218`,
57,294 entries in `data0.rda`/`data1.rda`). `0x14007e480` parses a directory into resolved 0x38-byte
entries (stores `0x14007e7de..0x14007e821`: `+0x00` index, `+0x08` Position = base + `[r14+0x208]`, `+0x10`
`+0x18` sizes, `+0x20` time, `+0x28` Flags, `+0x2c` nested index, `+0x30` `CArchive*`) and inserts with
`0x14007e85a`/`0x14007e85e` → `0x14007e862 call 0x14009f700` (`PathTrie_Insert`).

**Priority.** `0x14009f700` stores seven qwords into the slot from `0x1400a0db0(param_1+0x18, …)` with no
existence test — **last insert wins**; `0x14009fb60` (`PathTrie_Find`) lowercases (`0x41..0x5a → +0x20`),
splits on `/` (`2f 00` at `0x145050418`), returns `node+8`. Insert call sites: `0x14007e862` + two
self-recursions `0x14009f98b`, `0x14009f9dc` (exhaustive: zero `E9`, zero absolute pointers to
`0x14007e480`). Shipped duplicates already resolve to the highest `dataN`: `data/blacklists/english.txt`
(copies `data4.rda` 16669, `data10.rda` 16642, `data14.rda` 2751, `data16.rda` 2746) → index **16**, Position
**568,314,216**; `data/config/engine/enginesettings/default.xml` (`data0` 2908, `data11` 3822, `data19`
3863) → **19**, **3,800** (`<EngineSettings>\r\n  <ViewDistanc...`). No comparator of archive numbers exists
(searched `0x14009f700`, `0x14007e480`, `0x140080500`/`0x140080910`); the `ArchiveFiles` vector order is the
priority (index 0 `data0.rda` … 37 `ru_ru0.rda`). CONFIRMED.

**VFS open order** — `VFS_Open` `0x140080740` (378 bytes, 6 callees): VFS singleton `0x1462bc1b8` (loaded
once at `0x140080763 mov rsi, qword [0x1462bc1b8]`); gate `0x1400822d0(vfs, path)` (`0x14008076a`); if
`vfs+0x252` (`0x140080780`) the mod overlay `0x1400a9dc0(vfs+0x198, wstring)` (`0x140080808`,
`0x14008080f`; UTF-16 length loop `0x1400807b0`); else/miss `0x14007f5f0(vfs, path, out)`
(`0x140080873`/`0x140080876`); `vfs+0xc8` (`0x14008087e`) disables the disk fallback `0x1400808c0`
(`0x140080892`). So **mod overlay → archive trie → disk**. Same overlay-first shape in `VFS_Exists`
`0x140080500` (`0x1400a9b20`), `VFS_Stat` `0x140080910` (`0x1400aa0c0`, then trie → `0x14007d080`, entry
`+0x08` Position, `+0x18` size, `+0x28` Flags), `VFS_Size` `0x140080e20`. Disk fallback: `0x1443f9bf8` is a
3-byte `jmp 0x1443f8fb0` thunk to the statically linked CRT `_stat64i32` (not imported; imports only
`CreateFileW` / `GetFileAttributesW` / `ReadFile`); `0x1400808c0` is `bool (void*, const std::string&,
int64_t*)` (`1400808c2 sub rsp,0x50` — BN shows 0x30; `1400808c6`/`1400808cd`/`1400808da`/`1400808dd`;
`1400808e5 call 0x1443f9bf8`; `1400808ee movsxd rax, dword [rsp+0x34]`; `1400808f3 mov [rbx],rax`) —
`st_size` is 32-bit and sign-extended, a ≥ 4 GiB loose file would wrap (no shipped file is near).
Trie at `obj+0x28` (`0x14007e862 lea rcx,[r13+0x28]`, `0x140081230 lea rcx,[rsi+0x28]`); lookup callers
`0x14008067a`, `0x140080b74`, `0x140080e9e`, `0x140081230` (in `0x140080f30`), `0x14401bc07`.
`0x14007e480` callers: `0x1400e10a6` (boot, global VFS, benchmark), `0x14007f6ad` (temp, in `0x14007f5f0`),
`0x14007fb5b` (temp, in `0x14007f870`), `0x14007ea7b` (recursion). `0x14007f5f0` is **open-by-path**: hit →
`*out = entry[0x18]`; miss → split, temporary `CArchive` (`0x14007c8d0`, 608 B), `0x14007e480(&tmp, …)`,
recurse, destroy (`0x14007ce60`). Nested separator is `|` (U+007C): `0x140092650(path,&outer,&inner,1)`,
`0x14009269a cmp word ptr [r10], 0x7c` — `maindata/data0.rda|inner/path`. BN Pseudo-C loses the `rsi`
base here (`sub_1400822d0(nullptr, …)` is `0x14008076a mov rcx,rsi`, etc.): **never read a
global-dependent call site from Pseudo-C alone**. `CFileIO` vtable `0x145050238`: `+0x18` read
`0x140074c90`, `+0x20` seek `0x140075550`, `+0x30` length `0x140075720`, `+0x40` open `0x1400757a0`
(stream open, `CreateFileW`-shaped `0xc0000000, 1, 0, 2, 0x8000080`), `+0x48` close `0x140075b10`.

**ModManager** (string file offsets): `ModManager.cpp` path `0x509b050`, `Loading mod {} / {}: {}...`
`0x509b108`, `mods1`/`mods` `0x509b118`/`0x509b11c`, `C:\Projects\Anno7\Game\mods\{}` `0x54d9298`,
`{}: modinfo.json: {}` `0x5050cc0`, fields `ModID`, `CreatorName`, `DeprecateIds`, `ModDependencies`,
`LoadAfterIds`, `ModName/English`, `IncompatibleIds`, `Category/English` (`0x5050d38..0x5050dd8`). The
mod-to-mod sort is OPEN.

**Checksum.** `checksum.db` = `5c95022cd1c0dc28055f03187bc14774` (32 ASCII + padding); MD5(file.db) =
`4e72cc883480ea26b719089537dd6981`, MD5(data0.rda) = `a1f5a8a7a7f294cf47f7c19a2269aab6`; formula
`md5(hex(md5(file.db)) + "\r\n" + salt)`, salt `5443083368c9be33b50e3fdb3a8fa287` at exe file offset
`0x5054758` (same literal block as wide `checksum.db` `0x50547DA` and `file.db` `0x505480A`) — reproduces
`checksum.db` exactly (AnnoRDA `Generator.cs` `STAGE2_SUFFIX_BYTES`). CONFIRMED (data).

**AnnoRDA audit** (`lysannschlegel/AnnoRDA` commit `a53cc5f`, 70 files): adopted — `Generator.cs`,
`FileSystemWriter.cs` omission rules, `FileSystemReader.cs` grammar (`PathMap` = folder with `@String` +
`List`; `FileMap` = one structure per file; `ArchiveFiles`/`ResidentBuffers` = flat `List`s),
`FileSystem.cs` `OverwriteWith` (later archive wins); rejected — `FileSystemTags.cs` ids
(`Position=0x8003 … Flags=0x8007`, wrong for this game; the editor binds by name), v1-only reader/writer
(`TagsSectionReader.FindTagsSection` reads the last 4 bytes), `FileMapContentsState` stores no attributes.

**Editor mapping** (viewer side, not engine facts): `GameBootSequence.Run` ↔ `0x1400e0db0`;
`GameFileDatabase.Open` ↔ `0x14007d2a0` (`HashOf` before `Parse`, one pass over 589 MB; `parse=1,744 ms`);
`GameFileChecksum.Verify` ↔ `0x1400e0450`; `GameBootSequence` steps `Assets` / `Properties` / `Templates` ↔
`0x1400e01a0`; `RdaFileSystem.FromFileDatabase` ↔ `CArchive_Mount` `0x14007f5f0`;
`RdaFileSystemReader.Open` / `Read` ↔ `0x14007c870`; `GameArchiveFiles.Build` (falls back to
`RdaFileSystem.Build`/`Merge` and `GameArchiveSet` `^data(?<order>\d+)\.rda$` + `NaturalOrder` only without
an index; `BuildFromGameIndex` checks `LastArchiveFile`); `RdaFileSystem.TryFind` binary search
`OrdinalIgnoreCase`; `RdaFileSystem.GlobalResidentBuffers`; `FileDbDocument.Read`
(`src\IslandEditor.Formats\FileDb\FileDbDocument.cs:40-69`, round-trip byte check at line 63);
`tools\FileDbDiff\file_db_diff.py`. Largest difference: the viewer has no mod overlay. Measured
(`RdaConsole gameindex`): `file.db v3 live=442,067 deleted=606,849 resident=5,278 buffers=4 archives=38`,
`checksum.db Verified`; reads `3rd_party_jailer.xml` (archive 0, 92,807, 2,724), `data/config/game/camera.xml`
(archive 25, 529,166,871, 6,563), `3rd_party_01.cfg` (resident 0, 5,801), `3rd_party_01.ifo` (resident 2,
1,405); `ResourceProbe` 3/3 models resolved. Command:
`tools\projects\RdaConsole\bin\x64\Debug\net10.0\RdaConsole.exe gameindex "<game folder>" [path...]`.

### 1.5 `.text1`, `.data` = exception directory, `.rdata` globals (from the trie-insert hunt)

- `.text1`: `CODE | EXECUTE | READ | WRITE`, RVA `0x682d000`, virtualSize `0x131fc5c5`, rawSize
  `0x131fc600` at file offset `0x62b7a00` (~320 MB, ~4× `.text` `0x4ec8000`; virtualSize `0x3b` smaller is
  the ordinary last-page case, not a "packer tell"). Entropy (64 KB samples): `.text` 6.06–6.54 bits/byte
  (6–9 % zeros); `.text1` 6.72–6.84 uniform (3.5–6.7 %); `.xtext` 2.58–5.26 (38–69 %) — obfuscated code,
  not encrypted. `0x159733930` (RVA `0x19733930`) interns `"NORMAL"` via `0x144893e90`, uses the obfuscated
  constant `data_149ae98fa ^ 0xd0013e38`, calls `j_sub_1596c4860`: `.text1` is reached through thunks.
- There is **no `.pdata` section**: the exception directory (RVA `0x19a52000`, size `0x3330c0`, 279,568
  `RUNTIME_FUNCTION`s) **is** `.data`; a 4-byte RVA there is a `Begin` field. The binary stores function
  pointers as RVAs (`call qword [data_144ec95d8]` holds `0x5e516a2`); a 4/8-byte RVA scan for
  `0x14007e480`, `0x14007ee90`, `0x14007c870`, `0x14009f700`, `0x1400757a0` hit only `.pdata` `Begin`
  fields (two `0x9f700` hits in `.text1` off instruction boundaries).
- Mutable globals live in `.rdata` (`CODE | READ | WRITE`, virtualSize `0x67f000` > rawSize `0x43f600`,
  ~2.3 MB BSS tail): VFS `0x1462bc1b8` → `.rdata+0x4671b8`, engine `0x1462d7748` → `.rdata+0x482748`,
  active engine `0x1462d7888` → `.rdata+0x482888`, inland water `0x1462bc7b0` → `.rdata+0x4677b0`;
  constants: opcode names `0x1451f0d10` → `.xtext+0x327d10`, vertex formats `0x145f24520` →
  `.rdata+0xcf520`.

### 1.6 Symbol recovery and the first Ghidra analysis (state of 2026-11-08)

794 named IAT entries (`CreateFileW`, `GetFileAttributesW`, `MapViewOfFile`); 28,122 RTTI `.?AV…` records
with randomised names (`.?AVBAB`, `.?AVBAC`, `.?AVBAD`) — zero class names; 34 behavioural names applied
(`NameProven.java`, `SourceType.AI`): `main`, `game_init`, `game_load_step`, `boot_load_filedb_and_config`,
`CFileTree_Load`, `CFileTree_ReadSections`, `CArchive_ReadDirectory`, `CArchive_Mount`, `VFS_Exists`,
`VFS_Stat`, `VFS_Size`, `VFS_Open`, `PathTrie_Insert`, `PathTrie_Find`, `ArchiveFiles_At`,
`CFileIO_OpenNode`, `CFileIO_Open`, `Rda_ReadHeader`, `Rda_NextBlock`, `Rda_LoadBlock`, `ModOverlay_Exists`,
`ModOverlay_Stat`, `ModOverlay_Open`, `LoadXmlByPath`, `LoadFileWithHash`, `CFileIO_LoadAndHash`,
`FileDb_ParseFooter`, `FileDb_SelectChunk`, `FileDb_ReadStringField`, `FileDb_ReadString`,
`FileDb_ReadByte`, `FileDb_WriteTag`, `FileDb_WriteEnd`. Import `-noanalysis` baseline (`Stats.java`,
`ghproj_ro`): 213,148 functions, 214,510 symbols, 19 memory blocks, `x86:LE:64:default`. Full
auto-analysis (`-max-cpu 12`, `-analysisTimeoutPerFile 21600`) hit the 6-hour timeout: 272,473 functions
(272,338 with body), 342,095 symbols, 2,281,106 defined data, 67,511 strings, 37,889,831 instructions;
analyzer seconds: Constant Reference 13,522.370 (62.6 %), Scalar Operand 2,509.316, Switch 2,366.089,
Create Function 1,023.984, Subroutine 755.083, Call-Fixup 428.110, Disassemble Entry 346.066, Reference
301.435, Non-Returning 143.230, Data Reference 131.241, total 21,599. Warnings are unmapped addresses
(`0x05e5xxxx`, `0x20cccccc`, `0x1645c8948`, `0x181575640`). Tooling detail: `ANNO1800-20-EXE-MAP-TOOLING.md`.

---

## 2. Config files after boot — only `enginesettings` has a proven position

Project `ghproj_cfg` (Ghidra 12.2). `RefTo` on the literals returns nothing; readers were found by a
RIP-relative operand scan (`RipScan`) over `.text` `0x140001000..0x144ec8fff`, `.text1`
`0x14682d000..0x159a29fff` (`.xdata`, `.udata`, `.xtls` scanned, no hits), validated on the boot's own
`checksum.db` load at `0x1400e0e7d` (target `0x1450551c8`; that project labels `0x1400e0e18` as
`boot_load_index_checksum_config`). Targets: `0x1451e4ac0`, `0x1451e4a60`, `0x145051220`, `0x1451f5710`,
`0x14520b4f0`, `0x1450e0d30`. The order `enginesettings → ambientsettings → material_sets → prop_sets →
camera` used by `IslandEditor.Sequence.GameBootSequence.cs` is **NOT supported** by a binary call
sequence; only the first element is CONFIRMED.

| position | literal | reader | evidence |
|---|---|---|---|
| **1, CONFIRMED first** | `data/config/engine/enginesettings/default.xml` `0x1451e4ac0` | `LoadEngineSettings` `0x141c3f7b0` → `ReadEngineSettingsXml` `0x141c35170` | `0x141c3f83f LEA RDX,[0x1451e4ac0]`; `0x141c3f858 CALL 0x141c35170`. Path: `game_load_step 0x1400e12e0` → boot `0x1400e1387` → `FUN_1400df2d0` → `0x1400e14b6 CALL [RAX+0x10]` (vtable `0x145054b38` slot 2 = `LoadEngineSettingsDocument` `0x1400e2320`; object built in `main` at `0x14004de60`, passed to `0x1400de180`) → `0x1400e2518` → `CreateEngineSettingsConfig` `0x141c43a10(_DAT_1462d6d58, …)` → `0x141c43ac2` → `0x141c3f7b0`; before the next step `0x1400e153d CALL 0x1400e1800` (command-dispatcher object) |
| 1a, same call site | `…/enginesettings/extended.xml` `0x1451e4a60` | same | `0x141c3f838 LEA RAX,[0x1451e4a60]`; `0x141c3f846 CMOVNZ RDX,RAX` when `(bVar1 & 2) != 0` |
| lazy | `data/config/engine/ambientsettings/` `0x145051220` (a prefix — no single file literal) | `LoadAmbientSettingsDir` `0x141dfc590` (enumerates with `FUN_1400c7800`, loads each with `FUN_141dfcc80` / `FUN_141dfdb50`) | `0x1403c052f LEA` / `0x1403c054d CALL` in `ReloadAmbientSettings` `0x1403bfc40` (callers `0x1403c4348`, `0x140455169`, `0x140455b03`, `0x14050a78c`, `0x14051d0e5`, `0x1405e3d64`); `0x14031d96a` / `0x14031d984` in `SetAmbientSettingsDir` `0x14031d960` = vtable `0x1450c2678` slot 1 |
| lazy | `data/config/engine/material_sets/terra_01.xml` `0x1451f5710` (the fallback/default set) | `0x141dd5f60` (named `LoadMaterialSetTerra01` by that analysis) | `0x141dd66b6 LEA`, `0x141dd66d1 CALL 0x14004e6a0`; caller `0x141c63c20` at `0x141c63ea9`, which is **case `0x84` of `0x141c46150`** (call `0x141c4b8ae`) — i.e. `SESSION_CREATE_EMPTY_ISLAND` → `ProcessSessionCreateEmptyIsland` (§C row 6) |
| 4a, second reader | same literal | `CTerrainIsland::SerializeBinary` `0x141dd6890`, default-material-set arm | `0x141dd6ffb LEA`, `0x141dd7020 CALL 0x14009da60`; called from `0x141dbe0d1` (`FUN_141dbdec0`) and `0x141dbefac` (`FUN_141dbeeb0`) |
| lazy | `data/config/engine/prop_sets/prop_sets.xml` `0x14520b4f0` | `LoadPropSets` `0x141e8ee40` = vtable `0x145206fd8` slot 3 | `0x141e8f777 LEA`, `0x141e8f792 CALL 0x14004e7f0`, `0x141e8f79c CALL 0x14007ae70`; object from `CreatePropSetsConfig` `0x141e8e870`, `case 0xe` of `CreateConfigDocument` `0x141c3dd70` (`0x141c3e175`); no direct caller (`CallScan2` over `.text`/`.text1`) |
| **not a proven read** | `data/config/game/camera.xml` `0x1450e0d30` | `GetCameraConfigPath` `0x1408f1ff0` = vtable `0x1450e8ef8` slot 53 | returns the literal only as a fallback: live path via `FUN_140405750` at `0x1408f2056`, else `0x1408f205d LEA` / `0x1408f2067 CALL 0x140051850`; object from `CreateCameraConfig` `0x1408ef680`, called from `0x1402a4d80` (`ConfigCommandHandler2`) at `0x1402a5088`. No code reading the returned path was found |

**The 0x28 loop in `LoadEngineSettings` is not the orchestrator** (CONFIRMED): it builds 40 sub-documents
via `(*param_1+0x38)(param_1, i)` and then calls each sub-object's slot 2 (`+0x10`); for the prop object
the primary vtable `0x145207908` slot 2 is the stub `0x14006b010`, while `LoadPropSets` is slot 3 of the
secondary vtable `0x145206fd8`. NOT FOUND: one function calling all five readers in sequence; a direct
caller of `0x141e8ee40` or `0x1408f1ff0`; any instruction reading the `camera.xml` path; an order among
ambient / material / prop / camera (they depend on the command stream and vtable dispatch).

---

## 3. Session load, game side — `rdgs::CSessionLoaderJob` drives `FUN_1411762d0`

### 3.1 Construction and submission of the job

- **Job object** — built by `FUN_14072c4c0` (`0x14072c4c0`): vtable `0x1450c5478` (RTTI `.?AVQCA`, 5 slots)
  at `+0`, second vtable `0x1450c54a8` at `+8`, shared state allocated, completion flags `+0x48/+0x49`
  initialised under `LOCK()`. CONFIRMED.
- **Exactly one construction site**: `0x1403605e2 E8 D9 BE 3C 00` → `0x14072c4c0` inside `FUN_140360460`
  (the session-object constructor; allocates `0x90` bytes, stores the job at `session+0x2d0` =
  `param_1[0x5a]`). The other three "callers" a scan reports call the **session** ctor:
  `0x1402a5c15 E8 46 A8 0B 00`, `0x14033cb6a E8 F1 38 02 00`, `0x14052345c E8 FF CF E3 FF` → `0x140360460`.
  The ctor's vtables: `0x1450bcf80` = RTTI `.?AVPVD` (57 slots, slot 11 =
  `rdgs::CMetaGameManager::MetaGameTick` `0x1403655a0`) and `0x1450bd160` slot 0 =
  `rdgs::CGameSessionLoader::LoadGameSessionInternal` `0x140725470` — the job is a member of the **game
  session loader**. CONFIRMED.
- **Submit = loader vtable slot 12** `FUN_1403654e0` (190 B): state machine at `job+0x4c`: `0 → 1` start,
  `2 → 3` submit, `0xd → 0xe`, `0xf` finalize; at state 2 it calls `FUN_1400ca070(jobManager, threadSlot,
  job, 0, …)` with `jobManager = *0x1462d6d68` — locks the per-thread worker table (`+0x20 + slot*8`),
  increments the enqueue counter `+0x1330`, hands the job over. Slot 20 `FUN_140365840` (211 B) advances
  `6 → 7 → 8`. The job is submitted by the loader's tick, once per load. CONFIRMED.
- **`Execute` is a job callback**: `rdgs::CSessionLoaderJob::Execute` `0x140731c40` (body 4897 bytes) is
  vtable `0x1450c5478` slot 2 (qword at `0x1450c5488`); a byte scan finds no `E8 rel32` to it outside the
  exception table. It stores the bool result at `param_1+0x48` under `LOCK()/UNLOCK()`
  (`job_140731c40.c` lines 459-461, 476-478, 487-489) — a one-shot completion flag. Session creation is
  **eager when the job runs**, not a per-frame tick. CONFIRMED.

Other named members: `PrepareLoading` `0x140730950`, `FinishLoading` `0x140731270`, `StartSession`
`0x140731980`, `LoadTemplate` `0x14072f8c0`, `PublishSession` `0x14072cb60` ("Finished loading …"),
`StartLoading` `0x14072d3b0` ("add loading job to scheduler"); `rdgs::CAreaLoader::CreateAreaContext`
`0x140aff650` (catalogue §7).

OPEN: the tick cadence — `MetaGameTick` calls slot **50** (`+0x190`, `0x14070a0b0`), not slot 12, so the
caller of slot 12 is not traced; the `Execute` branch predicates that pick between its three
`LoadTemplate` sites.

### 3.2 `Execute`, in instruction order (call sites)

```
0x14073204d  "Executing loading job..."                     (SessionLoaderJob.cpp)
0x140732256  "Loading saved game"          -> FUN_14072d920, FUN_14072dc00
0x14073249f  "Finished loading saved game state with result {}"
0x140732671  "Creating new session {}"     -> FUN_141189e70
0x14073282c  E8 8F D0 FF FF -> LoadTemplate 0x14072f8c0       (direct, arg 0)
0x1407323f5  E8 06 B8 FF FF -> FUN_14072dc00                  (helper; calls LoadTemplate(...,1) at its line 403)
0x1407328a9  E8 72 CD FF FF -> FUN_14072f620                  (helper; calls LoadTemplate(...,0) at its line 124)
0x1407328be  FUN_1411707a0  (island-pool helper)
0x1407328ce  FUN_1411710e0  (session template reader)
0x1407328f3  FUN_1400ea2a0  (render interface singleton) ; 0x140732915 CALL R10 (register session with renderer)
0x140732960  FUN_14072f230  -> gamedata.data
0x140732983  FUN_14072f5c0  -> rd3d.data (tail-jmp 0x140288470)
0x14073299c  FUN_1411708d0
0x140732a46  "New session created with result {}"
0x140732b74  CALL [RDX+0xb0] (post-create hook) ; 0x140732bbf FUN_140732f70
0x140732c79  "Finished creating new session from {}" ; 0x140732e5d "Finished executing loading job..."
```

The helpers: `FUN_14072f620` looks a document up (`FUN_141189e70`), calls `LoadTemplate(..., 0)`, releases
it; `FUN_14072dc00` compares the looked-up `+8`/`+0xc` with the request, calls `FUN_14072db00` when they
differ, then `LoadTemplate(..., 1)` — so arg 4 = `1` is the version-mismatch/reload path (INFERRED from the
comparison; neither helper has a log-string name). A naive caller scan lists all three as callers; only one
is direct.

### 3.3 `gamedata.data` first, then `rd3d.data`

- `FUN_14072f230`: `0x14072f29a LEA RDX,[0x1450dda78]` (`"gamedata.data"`, ASCII, GameSessionManager.cpp
  block) → `0x14072f2a6 FUN_140057310` (path) → `0x14072f2b0 FUN_1400982f0` (FileDB document init) →
  `0x14072f3fc CFileIO_LoadAndHash` → `0x14072f47a FileDb_ParseFooter` → `0x14072f496 FUN_14088f4e0`.
  CONFIRMED: the gameplay document is read **before** the render document. Field detail:
  `ANNO1800-07-ISLAND-DOCUMENTS.md` (catalogue §8 is the live `gamedata.data` path).
- `FUN_14072f5c0` resolves the session-data object through `FUN_1402877a0`, stores the container path at
  `+0x90`, and tail-jumps `0x14072f611 E9 5A 8E B5 FF JMP 0x140288470`.
- `FUN_140288470` (called `CSession::LoadRd3dData` in the source doc; **a property setter, not a reader**
  — §C row 4): stores the path (`FUN_14004eec0(param_1+0x90, …)`), builds `""` (`UNK_14504cd5c`) and
  `"rd3d.data"` (UTF-16 `0x1450763e0`), `FUN_1400927b0(&full, path, &sub, 0)` composes `"<path>|rd3d.data"`
  (→ `FUN_140093E50`; the pipe is made at run time — no `"|rd3d.data"` literal exists), calls
  `0x140288620(param_1, tls, 0x400)`, then `FUN_1400ea2a0`, `0x141c59f70(ri, handle, -1, &full, 0, 0, x)` and
  `0x141c5a060(ri, handle, x)`. `FUN_140288620` is called from both this setter and `FUN_1411762d0`; its
  other calls: `FUN_14028ad10` (decode payload), `CALL [RAX+0x198]`, `FUN_14116dda0`, `FUN_14499c6a4`,
  `FUN_14116fcf0`.

### 3.4 `LoadTemplate` → `FUN_1411762d0` (the proven eager order)

`FUN_1411762d0` has exactly one code reference, `0x140730526 call rel32` inside `LoadTemplate`
`0x14072f8c0` (which first builds a 0x48-byte document object, vtable `UNK_1450c4a28`; the template loader
scans `".a7tinfo"`; template fields `MapFilePath`, ambient names, `.a7m`/`.a7minfo`, strings `0x1450c6230`,
`0x1411710e0`). It is **53 lines, no loop, no switch, no work list** — a straight-line dispatcher:

```
FUN_1402877a0                                     get object
FUN_140288620(obj, ctx, param_1+8, param_1+0xc)   terrain create -> posts 0x81 (3 x u32)
FUN_1411763e0(param_1)                            document list -> posts 0x83 per document
thunk_FUN_14f8ed6a0 (via 0x141c5a060)             posts 0x85 SESSION_FINALIZE_LOADING
```

So a session's terrain is **create → document hand-off → submit (finalize)** — CONFIRMED as a partial
order; the job posts **three messages**: `0x81`, `0x83` (one per document), `0x85`. Wire format: §4;
payloads: §5.3. The remaining open link is upstream: `FUN_1411762d0`'s only caller `FUN_14072f8c0` is
reached from three call sites in the `0x14072xxxx` session/resource layer (§3.2), so eager-vs-streamed
depends on how often `Execute` runs — which §3.1 answers: once per load job.

`param_1` is the map object returned by `rdgs::CMapGenerator::CreateRandomMapInternal` `0x14117a9b0`
(`*(param_1+0x18)`, a 0xc0-byte object built by `FUN_1411742d0`); its `+0x8`/`+0xc` are copied from the
template record (`R12`):

```
14117b5f1 MOV EAX,[R12+0xc] (WorldSizeY) ; 14117b5fa MOV R9D,[R12+0x8] (WorldSizeX)
14117b5ff LEA R8,[0x1451510d0] "World Size: X: %d - Y: %d" ; 14117b608 CALL 0x14118a610
14117b84d CALL 0x1411742d0 (map object ctor) ; 14117b855 MOV RCX,[R12+0x8] ; 14117b85a MOV [RAX+0x8],RCX
```

(logged from `MapGenerator.cpp`, corpus `nt_crmi.txt:426`). That these two words are the `.a7tinfo`
`MapSize` pair is INFERRED: `MapSize` is the only field of the right shape and all seven shipped values
(64/128/192/256/320/384/768) are multiples of 8 as `FUN_141dbe800` demands; the parse step from the
record into the map object is not traced.

Session-template ambient fields (`FUN_141171990`): `HasWater` (`0x1411719c2`), `HasTerrain`,
`GlobalAmbientName`, `NorthAmbientName`, `SouthAmbientName` (strings `0x145150cd8/cc8/dd0/db8/da0`, reads
`0x1411719ff/a31/a63`); `VegetationPropSetName` `0x145150d40` has two READ xrefs in the same function
(`0x141171bc3`, `0x141171f67`) — a `CPropSets` lookup key, `0x141eff7d0` selects the set by name
(`ANNO1800-11-VEGETATION.md`). Ambient is **per session** (map template), water is **per island**
(`WaterInfos`, §6.4) — why an island imported alone has terrain and water but no lighting.

### 3.5 Appendix — `CGameSessionLoader` vtable `0x1450bcf80` (57 slots; bytes from `.pdata`, 0 = not a `.pdata` function)

Roles: slot 11 `MetaGameTick`; 12 job submit; 20 job state advance; 21, 37, 42 build UI (strings
`GameCount`/`GameTotal`; `width`/`400px`/`margin`/`border`/`1px solid #3e3e3e`; `drawPathplannerLayer`);
23 auto-registration names (`AutoRegister%d_%d`, `-1`); 55 game-mode label from `0x1450c3a10`
(`GreenGameJam`, `ElNino`, `MrPostMan`, `GameMode`, `ExportMaster`; `None` with no mode object, `Undefined`
above index 4).

Slot 13 (`+0x68`, `0x1450bcfe8`) is `FUN_140709480`: if byte `+0x250` is set, it calls `vtable[0x188]`
(slot 49, `0x1450bd108` = `FUN_140709f20`) with a stack state. `FUN_140709f20` iterates the **serializer
list** at `+0x30..+0x38`, calls each serializer's `vtable[0x10]` with the stream, then restores the TLS
current object and handles `param_3+0x208`. This is the session callback that drives the island document
serializers (`ANNO1800-07` §O1). The vector `+0x30..+0x38` is the **per-manager serializer list**
(ledger row 79); the entries are not enumerated yet.

**Status (2026-11-28): the list is dynamic.** `FUN_140709f20` iterates the runtime vector
`+0x30..+0x38` and calls each entry's `vtable+0x10`; no static serializer table was found (the known
`TreeMap`/`HerdAreas` methods have no data refs), and the entries are session-registered manager
serializers. The list is therefore **not statically enumerable**; the viewer does not implement it.

The constructor is `FUN_140360460` (vtable store at `0x1403605ec`): it initializes vectors at `+0x2a8`,
`+0x320`, `+0x408` and registers managers through `FUN_1401fe170`; it does **not** fill the `+0x30`
serializer vector. Slot 2 (`+0x10`) `FUN_140709070` forwards to `vtable[0x198]`; slot 13 (`+0x68`)
`FUN_140709480` forwards to `vtable[0x188]`; slot 22 (`+0xb0`) `FUN_140709950` forwards to `vtable[0x190]`.

| slot | address | B | slot | address | B | slot | address | B |
|---:|---|---:|---:|---|---:|---:|---|---:|
| 0 | `0x140360980` | 0 | 19 | `0x1407095f0` | 76 | 38 | `0x140709d70` | 60 |
| 1 | `0x140360c60` | 967 | 20 | `0x140365840` | 211 | 39 | `0x140363140` | 60 |
| 2 | `0x140709070` | 64 | 21 | `0x140363180` | 3682 | 40 | `0x1400783c0` | 0 |
| 3 | `0x140362d00` | 1086 | 22 | `0x140709950` | 60 | 41 | `0x14004ee00` | 0 |
| 4 | `0x140709160` | 69 | 23 | `0x140363ff0` | 666 | 42 | `0x140361240` | 5945 |
| 5 | `0x1403657f0` | 69 | 24 | `0x140709a20` | 60 | 43 | `0x140362980` | 881 |
| 6 | `0x14004ee00` | 0 | 25 | `0x140709a80` | 60 | 44 | `0x140709dd0` | 96 |
| 7 | `0x140709200` | 80 | 26 | `0x140709ae0` | 60 | 45 | `0x140709e30` | 96 |
| 8 | `0x140709280` | 80 | 27 | `0x140709b40` | 60 | 46 | `0x140709eb0` | 76 |
| 9 | `0x14004ee00` | 0 | 28 | `0x140709bb0` | 64 | 47 | `0x140709f00` | 0 |
| 10 | `0x1407092f0` | 69 | 29 | `0x140709c20` | 64 | 48 | `0x140709f10` | 0 |
| 11 | `0x1403655a0` | 581 | 30 | `0x140709c90` | 64 | 49 | `0x140709f20` | 288 |
| 12 | `0x1403654e0` | 190 | 31 | `0x140709d00` | 64 | 50 | `0x14070a0b0` | 211 |
| 13 | `0x140709480` | 76 | 32 | `0x1403f7470` | 0 | 51 | `0x14070a190` | 328 |
| 14 | `0x140709500` | 76 | 33 | `0x14004eb10` | 0 | 52 | `0x14070a2e0` | 299 |
| 15 | `0x140709580` | 76 | 34 | `0x14020bf20` | 0 | 53 | `0x14070a410` | 294 |
| 16–18 | `0x14004ee00` | 0 | 35 | `0x1401c2ba0` | 0 | 54 | `0x1417384f0` | 334 |
| | | | 36 | `0x140709d40` | 0 | 55 | `0x140365920` | 1202 |
| | | | 37 | `0x140364290` | 4684 | 56 | `0x140365de0` | 398 |

Reproduce: `ghidra.ps1 --project ghproj_claude_set py-query --expr "print(session.decompile('140731c40')['code'])"`
(same for `14072f8c0`, `1411762d0`, `14f8ed6a0`); `ghidra.ps1 --project ghproj_claude_set refs 0x140731c40`.

---

## 4. The render command stream — `rd3d::CRenderInterface` + per-thread `rd3d::CMessageQueue`

Project `ghproj_cmdstream` (private copy of `ghproj_anim`), `info` verdict OK, 5,446/5,446 corpus functions
match their recorded size. All rows CONFIRMED unless labelled.

### 4.1 The manager `DAT_1462d6d58` is a `rd3d::CRenderInterface` (0x1e8 bytes)

```
0x140728d40 get-or-create: 0x140728d48 FUN_1443d5968(0x1e8) ; 0x140728d60 CALL 0x141c434e0 (ctor)
                           0x140728d66 MOV [0x1462d6d58],rax   ; the only non-null write to the global
0x141c434e0 ctor: *this = &PTR_FUN_1451f1868 ; this[6] (+0x30) = &PTR_FUN_1451f0c38 (secondary)
                  FUN_1443f16a0(lock, 0x11, "CRenderInterface") ; DAT_1462d7730 = this (alias)
```

`DAT_1462d7730` and `DAT_1462d6d58` are one object (`FUN_141c44be0` takes the first, `FUN_141c44880` the
second). Every opcode handler carries a `rd3d::CRenderInterface::Process*` log string and is entered with
`RCX` = this manager (`0x141c4b671 MOV RCX,RDI` / `0x141c4b674 CALL 0x141c63620`).

| off | meaning | evidence |
|---|---|---|
| `+0x00` / `+0x30` | vtables `PTR_FUN_1451f1868` / `PTR_FUN_1451f0c38` | ctor stores |
| `+0x50` | `CUniqueIDManager` (0xa8 B; lock `"CUniqueIDManager"`, vtable `PTR_FUN_145050d80`, one code slot `0x1400961c0` = dtor, no `vtable+8` create) | `FUN_141c43a10`: `FUN_1400960e0(FUN_1443d5968(0xa8),1)`; `FUN_1400962f0` allocates an id (`+0x90` next id, `+0x10` free count) |
| `+0x70/+0x78/+0x80` | per-thread queue vector, **write side** | `FUN_141c43ef0` stores `array[tid]`; `FUN_141c44880` swaps |
| `+0x88/+0x90/+0x98` | per-thread queue vector, read side | swapped with `+0x70` |
| `+0xa0` / `+0xa8` | index / queue being drained | `FUN_141c45f30` |
| `+0xb0/+0xb8/+0xc0` | per-thread processed counters | `FUN_141c45f30`, `FUN_141c44be0` gates on `== 0` |
| `+0xc8/+0xe0/+0xf8` | three rotating queue buffers | `FUN_141c44880` |
| `+0x110/+0x128` | pair drained by the other reader `FUN_141c53ba0` (3663 B) | `FUN_141c44880`, `FUN_141c44be0` |
| `+0x150/+0x158` | two 0xb0-byte "note" queues, swapped every tick | `FUN_141c43a10`, `FUN_141c44be0` |
| `+0x178/+0x180` | render-session object table | `FUN_141c63620`, `FUN_141c63f10` |
| `+0x190` | per-object type byte (`&0x1f` kind, `0x20` dead) | `FUN_141c63620` |
| `+0x1d2/+0x1d3` | two LOCK-held flags | `FUN_141c44880`, `FUN_141c44be0` |

### 4.2 The queue object (0x88 bytes, seven per thread slot)

`FUN_141c43ef0(manager, slot, flag, arg)` grows seven vectors to `slot+1` and, when `flag == 0`, creates
each with `FUN_1443d5968(0x88)` + `FUN_141c36140(obj, 1, arg)` for `+0x70`, `+0x88`, `+0xc8`, `+0xe0`,
`+0xf8`, `+0x110`, `+0x128` — a direct call, not a factory. Ctor `0x141c36140`: `*this =
&PTR_LAB_1451f1a60`; `+0x08 = 0`; `+0x10` buffer, `+0x18` capacity, `+0x20` cursor = 0; `+0x28 = +0x38 =
0xffffffff`; `+0x40 = FUN_1443d5968(0x88)`; `FUN_14005a190(+0x48, param_3)`. Dtor `0x141c36230` frees
`+0x10` and `+0x40` with size `0x88`. Name: slot 5 `0x141c363d0` logs `"rd3d::CMessageQueue::Resize"`
(corpus `named.c:296034`), source `D:\Projects\Anno7\Source\Components\RenderEngine\Common\MessageQueue.cpp`
(`named.c:296032`); only `0x141c36140` (xrefs `0x141c3615c`, `0x141c36163`) and `0x141c36230` stamp the table.
RTTI `. ?AVZED` (locator `0x1456678b8`, type descriptor `0x1460e12f0`, 11 slots) — `../engine/engine-vtables.tsv`,
`../engine/ENGINE-VTABLE-NAMES.md`.

| slot | off | target | meaning |
|---|---|---|---|
| 0 | `0x00` | `0x141c361f0` | thunk |
| 1 | `0x08` | `0x141c36120` | reset: `+0x28=-1, +0x08=0, +0x20=0, +0x30=0, +0x38=-1` |
| 2 | `0x10` | `0x141c362b0` | free buffer + sub-buffer, call slot 1 |
| 3 | `0x18` | `0x141c36300` | append another queue's payload |
| 4 | `0x20` | `0x141c36360` | append raw bytes + explicit record count |
| 5 | `0x28` | `0x141c363d0` | `Resize(size)` |
| 6 | `0x30` | `0x141c36620` | **begin(opcode)** |
| 7 | `0x38` | `0x141c36680` | **append(size, data)** |
| 8 | `0x40` | `0x141c366e0` | **submit(flag)** |
| 9 | `0x48` | `0x141c36720` | **next(&opcode)** |
| 10 | `0x50` | `0x141c367a0` | **next_arg(&len, &ptr)** |

Slot 11 (`0x1451f1ab8`) holds `0x145667930`, not code. `0x30/0x38/0x40` are **vtable slot offsets, not
opcodes**. `PTR_FUN_1450548c8` is the base-class destructor table (slot 6 a float→int helper), unchanged.
Layout: `+0x08` record count; `+0x10` buffer; `+0x18` usable capacity (`0x141c3662a CMP [RCX+0x18],8`,
`0x141c3669f CMP EDX,[RCX+0x18]`); `+0x1c` allocated capacity `max(0x1000, 1.25 × requested)`; `+0x20` write
cursor; `+0x24` record start; `+0x2c` ctor flag; `+0x40` sub-buffer (purpose OPEN).

### 4.3 Wire format

```
begin 0x141c36620: 141c3662a CMP [RCX+0x18],8 ; 141c3663d CALL [RAX+0x28] ; 141c36640 MOV EDX,[RBX+0x20]
   141c36649 ADD EDX,8 ; 141c3664c CALL [R8+0x28] ; 141c36650 MOV R8D,[RBX+0x20] ; 141c3665d MOV [RBX+0x24],R8D
   141c36661 MOV [R8+RCX],RDI ; 141c36665 ADD [RBX+0x20],8 ; 141c36669 INC [RBX+0x8]
append 0x141c36680: u32 length, cursor += 4, memcpy (0x1443d82b0), cursor += size
submit 0x141c366e0 (12 instructions, no CALL): 141c366e0 MOV R9D,[RCX+0x24] ; 141c366e4 MOV R11,0x4000000000000000
   141c366ee MOV R10,[RCX+0x10] ; 141c366f2 MOV ECX,[RCX+0x20] ; 141c366f5 MOV R8,[R10+R9] ; 141c366f9 OR R8,R11
   141c366fc TEST DL,DL ; 141c366fe CMOVZ R8,[R10+R9] ; 141c36703 SUB ECX,R9D ; 141c36706 SHL RCX,9
   141c3670a OR R8,RCX ; 141c3670d MOV [R10+R9],R8 ; 141c36711 RET
next 0x141c36720: opcode = h & 0x1ff; cursor += 8; count--; unconsumed -> (bit62 ? set bit63) return 1; else skip h>>9
next_arg 0x141c367a0: len = *(u32*)cursor; ptr = cursor+4; cursor += 4+len
```

Header: bits 0..8 opcode, 9..61 record length incl. header, bit 62 consume-on-dequeue (submit arg ≠ 0), bit 63
consumed. `submit(0)` records replay on a later pass (intent INFERRED). **No D3D12 here**: no
`ID3D12GraphicsCommandList` reference; command lists are built in the `Process*` handlers.

### 4.4 The drain and the dispatcher

`FUN_141c45f30` saves `{+0xa0,+0xa8,+0x140}`, sets queue/slot, `+0x140 = (+0x110)[slot]`, resets the cursor,
uses `FUN_141c36aa0` for the `+0x158` note queue, else loops `next()` → `FUN_141c46150(manager, op)`, restores
the count, `++(+0xb0)[slot]` if `param_4`. Five call sites: `FUN_141c44be0` tick (`0x141c44daf` all
`(+0xf8)[i]`, `0x141c44e13` `+0x158`, `0x141c44eeb` `(+0x88)[0]` or `+0x170`); `FUN_141c57bc0`
(`0x141c57c5d`, `0x141c57c73`); `FUN_141c5c530` (`0x141c5c57f`, `0x141c5c595`). The `+0x110/+0x128` channel
dispatches through `FUN_141c53ba0` (sites `0x141c46070`/`0x141c460da` vs `0x141c44880`).

```
141c4616f CMP EDX,0x152 ; 141c46175 JA 0x141c53638 ; 141c4617b MOV EAX,EDX ; 141c4617d LEA RCX,[0x140000000]
141c46184 MOV EDX,[RCX+RAX*4+0x1c53648] ; 141c4618b ADD RDX,RCX ; 141c4618e JMP RDX
```

Table `0x141c53648`: **4-byte RVAs** (RVA `0x1c4bf6d` occurs once, index 143 = `0x8f`), 0x153 entries. Cases
lie in `0x141c46150..0x141c53647` (+55,876 B). Each case: `next_arg` per word, `MOV RCX,RDI; CALL handler;
MOV AL,1; RET`. Older names for `FUN_141c46150`: `ProcessCommands`, `ProcessRenderMessage`,
`ConfigCommandHandler` (§C). `0x153` is the pre-stored out-parameter (sentinel use OPEN).

| opcode | case | handler | poster (fallback = same handler) |
|---|---|---|---|
| `0x00` | `0x141c46190` | `FUN_141c5c530(manager, slot)` | `FUN_141c57bc0` |
| `0x76` | `0x141c4ae50` | `FUN_141c626a0` | `rdgs::CRegrowManager::CutTree` `0x1408d59c0` (`named.c:73702`) |
| `0x81` | `0x141c4b5cb` | `ProcessSessionCreateTerrain` `0x141c63620` | `FUN_140288620` |
| `0x83` | `0x141c4b6d9` | `ProcessSessionCreateIsland` `0x141c63b60` | `FUN_14f8ebe50` via `0x141c59f70` |
| `0x85` | `0x141c4b8c3` | `FUN_141c63f10` | `thunk_FUN_14f8ed6a0` / `0x141c5a060` |
| `0xf9` / `0xfa` / `0xfb` | `0x141c4fb2a` / `0x141c4fbaf` / `0x141c4fc6c` | `FUN_141c67ff0` / `FUN_141c68080` / `FUN_141c68140` | `FUN_141c5ae40` / `FUN_141c5aef0` / `FUN_141c5afd0` |
| `0x103` | `0x141c4ffdf` | `FUN_141c684a0` | none |

Named session call sites: `0x141c4b566` → `ProcessSessionCreate` `0x141c63200` (logs `Creating session '{}'`
`UNK_1451e5190`, name `UNK_1451e5160`, source `UNK_1451e5050` RenderInterface.cpp, allocates a 0x118-byte
object vtable `0x1452a4d98` via `FUN_141e96c20` (`0x141e96c54`), then `FUN_141c54a60`); `0x141c4b5b6` →
`ProcessSessionDelete` `0x141c63400`; `0x141c4b674` → `0x141c63620` (`0x1451e51f0`, `Creating terrain for session
'{}'` `0x1451e5228`, → `FUN_141dbe800`); `0x141c4b6c4` → `ProcessSessionDeleteTerrain` `0x141c63880`;
`0x141c4b7f3` → `0x141c63b60` (`FUN_140051850(&name, path)`; `FUN_141dbeb20(session, id, &name, a4, a5)`,
`0x141c63bf4`); `0x141c4b8ae` → `ProcessSessionCreateEmptyIsland` `0x141c63c20` (`0x141c63e76` → CreateTerrain,
`0x141c63ea9` → `0x141dd5f60`); `0x141c63ed7` DoFinalizeLoading; `0x141c64019` → `FUN_141dbeeb0`.

### 4.5 Which queue the island loader writes, and when it is drained

1. Slot: `0x14028867b CALL 0x1402a84a0` (`FUN_1402a84a0(ctx,5)`): `ctx+0x20 == 7` → 7; `== 2 && ctx+0x28` →
   `(*(ctx+0x28)+0x4c == 4) ? 9 : 8`; else 5/6 from `ctx+0x524`/`ctx+0x526`. State 4 = create session
   (`FUN_14072c710` case 4) → **slot 9** (state names INFERRED).
2. Commit `FUN_141c44880(m,s)`: swap `(+0x70)↔(+0x88)`, `(+0xc8)↔(+0xf8)`, `(+0xe0)↔(+0xf8)`,
   `(+0x110)↔(+0x128)` with resets, drain `(+0x128)` with `FUN_141c53ba0`. Loader commits slot 9 at
   `0x14072c8ee` / `0x14072c90e` (cases 5 and 8).
3. Flush: `FUN_1400e8640` `0x1400e8906 MOV R8D,0x9` / `0x1400e890c CALL 0x141c57bc0` → `begin(0);
   append(4,&slot); submit(0)` into queue 0, else synchronous drain.
4. Frame `FUN_1400e83b0`: `0x1400e8506`/`0x1400e8512` commit slot 1 → `0x1400e851d CALL 0x1400e8640` →
   `0x1400e8522`/`0x1400e8527` commit slot 0 → `0x1400e8562 CALL 0x141c44be0`.

Chain: post into `(+0x70)[9]` → commit → `(+0x88)[9]` → tick drains `(+0x88)[0]` → opcode 0 payload 9 →
`FUN_141c5c530` → `FUN_141c45f30(m,(+0xf8)[9],9,0)` then `(m,(+0x88)[9],9,1)` → handlers. CONFIRMED except
the frame-timing assumption (INFERRED).

### 4.6 Drain order

FIFO inside one queue (single cursor, `0x141c36620`, `0x141c36720`, `0x141c45f30`). Queues are per thread
slot; across queues: `(+0xf8)[i]` ascending, `+0x158`, `(+0x88)[0]`; a slot flush drains `(+0xf8)[s]` before
`(+0x88)[s]`; bit-63 records skipped. The protocol is engine-wide (gameplay too).

Re-verify: `ghidra.ps1 info --project ghproj_cmdstream --no-strings`; `decomp 141c36140 141c36620 141c36680
141c366e0 141c36720 141c367a0`; `vtable 1451f1a60 12`; `disasm 141c46150 141c461a0`; `hex 141c53648 0x54c`;
`decomp 141c45f30 141c46150 141c63620 141dbe800 141c44880`; `decomp 140288620 1411762d0 14072c710`. Case
bodies `0x141c4b5cb`, `0x141c4b8c3`, `0x141c46190`, `0x141c4ae50` have no function: force with
`DisassembleCommand(start, None, True)`; `q_cmd2.py` in `%TEMP%\opencode\annore` is the working form.

---

## 5. Render messages — 339 opcodes, the session/terrain map, payloads

### 5.1 The full vocabulary (table stays a file)

Names: pointer array `0x1451f0d10` (8-byte `char*`, `0x153`); cases: `0x141c53648` (`case = 0x140000000 +
rva`, `CMP EDX,0x152`). Generated by `tools/annore/render_opcodes.py` (project `ghproj_anim`) into
[`ANNO1800-RENDER-MESSAGES.tsv`](engine/ANNO1800-RENDER-MESSAGES.tsv). Validation 2026-11-08 against the
installed exe: names **339 / 339** equal the strings, 0 mismatches; cases 339 / 339 inside `0x141c46150`;
name pool contiguous `0x1451e5330 .. 0x1451e859d` in opcode order, starting with `MESSAGE_QUEUE_EXECUTE`,
right after the `ProcessSession*` log strings; re-derived cases include `0x0a4 → 0x141c4d4a9` and
`0x081 → 0x141c4b5cb`. Opcodes `0x112` and `0x113` share the name `UNDISCOVERED_INITIALIZE` as shipped.
`0x0e7`..`0x0f2` (`PHOENIX_EXPERIMENTAL_*`) all go to the out-of-range return `0x141c53638`. Water
`0xa0`–`0xa7` (`WATER_*`/`INLANDWATER_*`) are contiguous.

Groups: `OBJECT` 40, `PHOENIX` 39, `TERRAIN` 22, `MISC` 21, `RENDERENGINE` 20, `DEBUG` 18, `GUI` 18,
`AMBIENT` 15, `PROP` 13, `SESSION` 11, `TEXTURE` 10, `CONFIG` 10, `STREET` 9, `ENVIRONMENT` 8, `MOVIE` 7,
`SCENE` 7, `STATISTICS` 7, `BORDERLINE` 5, `POSTEFFECT` 5, `PROPGRID` 4, `WATER` 4, `INLANDWATER` 4,
`CAMERA` 4, `UNDISCOVERED` 4, `BORDER` 4, `GLOBAL` 3, `RENDERTARGET` 3, `VERTEX` 3, `INDEX` 3, `GROUND` 3,
`PHYSICS` 3, `MESSAGE` 2, `EFFECT` 2, `ENGINESETTINGS` 1, `RI` 1, `SKY` 1, `RESOURCELOADER` 1, `ADD` 1,
`MODULAR` 1, `CLEAR` 1, `SPAWN` 1.

Status of opcodes beyond name+case: `0x076 PROP_SET_FLAGS` (regrow/CutTree poster), `0x081` (§5.3),
`0x08f` (§5.4), `0x09b TERRAIN_DISABLE_BAKE_LIMIT_THIS_FRAME` = `MOV byte [[0x1462bc670]+0x1d8],1`
(`141c4ce15`), read by `SelectVisibleTerrainChunks` `0x141da64ce` as the bake-limit bypass (budget `0x270f`).

### 5.2 Session / terrain messages, payload reads and the island field each writes

| op | name | case | reads | handler / worker → field |
|---:|---|---|---:|---|
| `0x7f` | `SESSION_CREATE` | `0x141c4b4f7` | | `0x141c63200` |
| `0x80` | `SESSION_DELETE` | `0x141c4b57b` | | `0x141c63400` |
| `0x81` | `SESSION_CREATE_TERRAIN` | `0x141c4b5cb` | 3 | `0x141c63620` |
| `0x82` | `SESSION_DELETE_TERRAIN` | `0x141c4b689` | | `0x141c63880` |
| `0x83` | `SESSION_LOAD_ISLAND` | `0x141c4b6d9` | | `0x141c63b60` |
| `0x84` | `SESSION_CREATE_EMPTY_ISLAND` | `0x141c4b808` | | `0x141c63c20` |
| `0x85` | `SESSION_FINALIZE_LOADING` | `0x141c4b8c3` | 1 | `0x141c63f10` |
| `0x86`–`0x89` | `SESSION_SAVE` / `SESSION_LOADED` / `SESSION_ACTIVATE` / `SESSION_SET_PLAYABLE_AREA` | `0x141c4b913` / `0x141c4bb0a` / `0x141c4bb92` / `0x141c4bbe2` | | |
| `0x8a` / `0x8b` | `TERRAIN_INTERSECT` / `TERRAIN_RAY_INTERSECT` | `0x141c4bc66` / `0x141c4bd22` | | |
| `0x8c` | `TERRAIN_SET_MATERIAL_SET` | `0x141c4be17` | 2 | `0x141c646c0` → `island+0x2b8`, clears `island+4`, calls `0x141ddb400` |
| `0x8d` | `TERRAIN_SET_SHADING_PARAMS` | `0x141c4be9b` | 1 | `0x141c647c0` |
| `0x8e` | `TERRAIN_REFRESH` | `0x141c4bee6` | 2 | `0x141c64810` → `island+4` |
| `0x8f` | `TERRAIN_SET_NODE_DATA` | `0x141c4bf6d` | 8 | `0x141c648c0` → `0x141dd9c60` |
| `0x90` | `TERRAIN_SET_MATERIAL_DATA` | `0x141c4c14a` | 9 | `0x141c649a0` → `0x141dd8cd0` / `0x141dd9000`, `island+0x480`, results `+0x1b8`/`+0x1c0` |
| `0x91` | `TERRAIN_SET_GRIT_DATA` | `0x141c4c363` | 5 | `0x141c64da0` |
| `0x92` | `TERRAIN_CLEAR_NODE_OBJECTS` | `0x141c4c493` | 4 | `0x141c64f90` → node objects `+0x50` |
| `0x93` | `TERRAIN_ADD_NODE_OBJECTS` | `0x141c4c58b` | 6 | `0x141c650b0` → `0x141dd9e30` |
| `0x94` | `TERRAIN_SET_NORMAL_PAGE_DATA` | `0x141c4c70d` | 6 | `0x141c65170` → `0x141dda370`, `island+0x4c0` normal pages, accessor `0x141dcfa70`, `[rcx+0x28]`/`[rcx+0x38]` |
| `0x95` | `TERRAIN_SET_TINT_PAGE_DATA` | `0x141c4c87a` | 7 | `0x141c65220` → `0x141dda5b0`, `island+0x5a0` |
| `0x96` | `TERRAIN_UPDATE_TINT_BASE_MAP` | `0x141c4ca1f` | 4 | `0x141c652e0` → `island+0x5a0` |
| `0x97` | `TERRAIN_UPDATE_COARSE_HEIGHT_MAP` | `0x141c4cb16` | 4 | `0x141c65380` |
| `0x98` | `TERRAIN_UPDATE_ACTIVE_MAP` | `0x141c4cc0d` | 4 | `0x141c65420` |
| `0x99` | `TERRAIN_NOTIFY_HEIGHT_CHANGE` | `0x141c4cd02` | 2 | `0x141c655c0` |
| `0x9a` | `TERRAIN_SET_ISLAND_FLAGS` | `0x141c4cd87` | 2 | `0x141c65770` → `island+0xf0` |
| `0x9b` | `TERRAIN_DISABLE_BAKE_LIMIT_THIS_FRAME` | `0x141c4ce0e` | 0 | inline, 1 store |
| `0x9c` | `TERRAIN_ENABLE_MESH_CLUSTER_CACHE` | `0x141c4ce2c` | 1 | inline, 3 stores |
| `0x9d` | `TERRAIN_SET_UNEVEN_PREVIEW` | `0x141c4ce86` | 3 | `0x141c65800` → `island+0xa0` enable, `+0xa4`, `+0xa8` |
| `0x9e` | `TERRAIN_VEGETATE_MASK_INITIALIZE` | `0x141c4cf46` | 2 | `0x141c658d0` |
| `0x9f` | `TERRAIN_VEGETATE_MASK_UPDATE` | `0x141c4cfca` | 4 | `0x141c65960` |
| `0xe1` | `PHOENIX_BEGIN_EFFECT_ISLAND_SHADING` | `0x141c4f57e` | | |
| `0x12e` / `0x12f` | `MISC_RENDER_TERRAIN_LINE` / `_INTERPOLATED` | `0x141c520f5` / `0x141c521ab` | | |

Handlers check the object type (`cmp cl,0xc` / `cmp dl,0xc`) and ignore others. The `0x94`/`0x95` and `0x97`
payloads are what a reader must match to the shipped pages (OPEN).

### 5.3 Payloads of the three session-load messages

**`0x81`** (`FUN_140288620`): `14028869f MOV EDX,0x81`; `1402886a7 CALL [RAX+0x30]`; three appends
`1402886ad`/`1402886ba` (&param_3), `1402886c0`/`1402886cd` (&param_4), `1402886d3`/`1402886e0` (&uVar5);
`1402886e6 MOV DL,1`; `1402886eb CALL [RAX+0x40]`; fallback `1402886f0 MOV R9D,EDI` / `1402886f3 MOV R8D,ESI` /
`1402886f6 MOV EDX,EBP` / `1402886fb CALL 0x141c63620`. Words: `param_3 = *(param_1+8)`, `param_4 =
*(param_1+0xc)`, `uVar5 = ctx+0x10` or 0 when `ctx+0x20 == 7`. Case body: `141c4b5cb XOR EBX,EBX`,
`141c4b5cd`, `141c4b5d3`, `141c4b5e6`, `141c4b5f7`/`141c4b624`/`141c4b651 CALL [RAX+0x50]` (stack `0x4f8`,
`0x4fc`, `0x500`, `0x1698`, `0x1690`, `0x1688`), `141c4b601`, `141c4b62e`, `141c4b654`, `141c4b65b MOV R9D`,
`141c4b65e`, `141c4b665 MOV R8D`, `141c4b668`, `141c4b66f MOV EDX`, `141c4b679`, `141c4b688 RET`. Handler
`0x141c63620` (596 B) checks `(+0x190)[c] & 0x1f == 0xc`, calls `FUN_141dbe800(session, w, h)`:
`141dbe816 MOV RSI,RCX`, `141dbe813 MOV R14D,EDX`, `141dbe810 MOV EBP,R8D`; `141dbe8bd`/`141dbe8c0`/`141dbe8c2
TEST AL,7`/`141dbe8c4 JNZ` (w|h multiple of 8); `141dbe967`/`141dbe971 SHR 3`; `141dbe985 CALL 0x141d0ed00`
(cell grid); `141dbea7e`/`141dbea83 MOVSS [RSI+0xd8]` width; `141dbea8e`/`141dbea93 MOVSS [RSI+0xdc]` height.
⇒ **WorldSizeX, WorldSizeY, render-session object id** — 3 × u32 (CONFIRMED). `CSession::CreateTerrain`
`0x141dbe800` also calls `FUN_141eb9230`, `FUN_141efc6c0`.

**`0x83`** (`FUN_1411763e0` → `0x141c59f70` → `0x14f8ebe50`): for every document in `+0x30…+0x38` whose
vtable `+8` returns 0, 3 or 4. The submit masks opcode and sizes: `*(u32*)0x1526a9ffe ^ 0x140b48a7 = 0x83`,
`*(u32*)0x1526aa002 ^ 0x648d4820 = 0x04`, `*(u32*)0x1526aa006 ^ 0x485d0820 = 0x04`. Payload: u32 document id,
UTF-16 path (length `2n+4`), 8, 4, 4 bytes. Fallback `FUN_141c63b60` (`0x14F8EBF1F CALL [RAX+0x40]`,
`0x14F8EBF48 CALL 0x141C63B60` — the only caller of `ProcessSessionCreateIsland`, itself the only caller of
`LoadIsland`).

**`0x85`** (`0x141c5a060` = `E9 3B 36 C9 0D` jmp `0x14f8ed6a0`, 89 bytes `0x14f8ed6a0..0x14f8ed6f9`):
`begin(0x85)`, `append(4, session+0x10 or 0 in state 7)`, `submit(1)`; fallback `FUN_141c63f10`: `0xffffffff`
→ default object `*(0x1462bc740 + 0x10)`; else `(manager+0x178)[i]` with flag `+0x190` bit `0x20` clear and
low five bits `0xc`; writes `*(byte*)(object+0x110) = 1` (finalize mark). CONFIRMED.

### 5.4 `0x8f TERRAIN_SET_NODE_DATA` — consumer CONFIRMED, producer NOT FOUND

Case `0x141c4bf6d`: 8 reads `0x141c4bf99`, `0x141c4bfc6`, `0x141c4bff3`, `0x141c4c020`, `0x141c4c04d`,
`0x141c4c07a`, `0x141c4c0a7`, `0x141c4c0d4` (stack `0x594`…`0x5b0`); `0x141c4c130 mov edx,[rax]` (RAX =
`[rbp+0x17e0]`); `0x141c4c135 call 0x141c648c0` (only real caller; return `0x141c4c13a`). Slots: 1 node index
(u32, `-1` = current, `DAT_1462bc740+0x10` path); 2 node key `x | y<<32` (u64, INFERRED); 3 level index; 4
16-byte vertex records ptr; 5 count; 6 int16 index ptr; 7 count; 8 `float[4]` (minY, maxY, `UsedMaterialBits`
`0x141ddf353`, flags). Handler `.pdata` `1c648c0..1c6499b`: `cmp edx,-1`, `[rcx+0x178]` objects, `[rcx+0x190]`
flags (`test dl,0x20` / `and dl,0x1f` / `cmp dl,0xc`), `0x141c64983 call 0x141dd9c60` (only caller),
`0x141c6498f mov byte [gTerrainScene+0x1d8],1` (`[[0x1462bc670]+0x1d8]`). Worker: `0x141dd9df6 CVTTSS2SI
EAX,[RBP]` → `0x141dd9dfb MOV word [RBX+0x28],AX` (**trunc**); `0x141dd9dff MOVSS XMM0,[RBP+4]` →
`0x141dd9e04 CALL 0x14499c1dc` (`ceilf`, not "round") → `0x141dd9e0e CVTTSS2SI` → `0x141dd9e12 MOV word
[RBX+0x2a],AX`; `node+0x40 = f[2]`; bit 26 of `node+0x2c` from `f[3]&1`; int16 array → `nodeData+0x10`,
16-byte array → `nodeData+0x28` (`param_5 * 0x10`); `node+0x20` bake slice → `RecycleTerrainBakeSlice`
`0x141ddfdd0` when non-zero (`0x141dd9df1`); `EvictTerrainBakeNode` `0x141eb9dc0` recycles the same field,
one caller `0x141de5c1d`. Node record reader `0x141dde390`: MinY/MaxY default `0xfffffc19` (−999), names
`UNK_145201d34`, `UNK_145201d90`, `UNK_145201da0`, `UNK_145201da8`, `UNK_145201db0`. Strings: `cbTerrainNode`
`0x145201a10` (constant buffer — xref `0x141de4a91` in `BindTerrainPassResources`, not a record schema),
`TerrainNodeVB` `0x14520d840` (→ `0x141eb959a` in `FUN_141eb9400`: next-pow2 cached allocator, stride `0x10`,
charges `size * 4`, creates via `[DAT_1462bc810 vtbl+0x98]`), `TerrainNodeIB` `0x14520d850` (→ `0x141eb9758`
in `FUN_141eb9650`). The `0x141c46070`/`0x141c460da` byte-scan "callers" are `CALL 0x141c46150` (falsified;
method 5 overriding method 8).

**Producer census.** No direct `call 0x141c36620` among all **279,568** `.pdata` functions. Pass 1
(2026-11-07, `%TEMP%\opencode\posters3.py`): 550 begin+append sites in 467 functions, 325 with an immediate
opcode, **0** pass `0x8f`; in `0x8a`–`0x9f` only `0x9e` at `0x14f415151` and `0x9f` at `0x1407a6771`.
`MOV EDX,0x8f` appears 28 times, none a queue post (the earlier "2" was wrong; 4 more were mid-instruction).
Pass 2 (2026-11-08): 390 begin+append+submit functions, 513 begin sites, opcodes `1…137` and `158…338`, never
`0x8f`; terrain region `0x141d00000–0x141f7ffff` references `0x1462d6d58` zero times; `mov rdx,0x8f` once in
`.text1` junk; no opcode from memory; 8-append messages only `0xb2`/`0xb7` at `0x141b9c3b0`; forward traces
from `MinYArray`/`MaxYArray` through `0x141dd6890`, `0x141dbdec0`, `0x141dbeeb0`, `0x141dde390`, `0x141ddecd0`
negative. **Conclusion:** `0x8f` is dead in this build or its opcode comes from runtime data. The heights
equal the level arrays either way: the `.rd3d` level reader stores `MinYArray`/`MaxYArray` at the same fields
(`0x141de1889 MOV word [R9+0x28]`, `0x141de18a3 MOV word [R9+0x2a]`) with the same trunc/ceil rule —
INFERRED (method-9 cross-test `MinY = trunc`, `MaxY = ceilf` matched 372,736 nodes of 5 islands).
Checklist rows still open: producer, vertex/index source, `param_3` packing, live confirmation (read
`edx`/`r8`/`r9d` at `0x141c648c0` by `ReadProcessMemory`, never a render-loop breakpoint). Project fact:
`ghproj_anim` reports `analysis none`, `instructions 0` — xref/callers are byte scans; work in a clone
(`ghidra.ps1 clone ghproj_anim ghproj_<name>`).

---

## 6. Session load, render side — from `ProcessSessionCreate` to `.ctt` chunk requests

### 6.1 Why plain xrefs return nothing here

`ghidra.ps1 xref` finds no reference to `Starting island loading` (not UTF-16), `rd3d.data` STR
`1450763e0`, `.a7minfo` `145150d28`, `.a7m` `145150d18`, `.tmc` `145201d50`, `.ctt` `1452018d8`,
`CSessionLoaderJob` `1450c5f4e`: log formats are ASCII, and the `rd3d`/`rdgs` regions (`0x14072xxxx`,
`0x141cxxxx`, `0x141dbxxx`, `0x14f9xxxx`) held 1-byte placeholder functions in `ghproj_isl`. Bodies were
rebuilt by a RIP-relative operand scan (`48/4C/8D|8B|89 … mod=00 rm=101`) plus `E8/E9 rel32` and a forced
linear sweep. Extension literals live in `.xtext` `0x144ec9000..0x145e54fff`; shader names (`cbWater`,
`cbOceanFFT`, `cWaterFlowMap`, `cbInlandWaterClusterFlow`, `InlandWaterFlowMRT`, `PHYSICAL_WAVES_ENABLED`,
`FFT_GRADIENTS_THREAD_GROUPS`) sit in `0x145200b30..0x14520acb6` — technique names, not file selectors.
Most engine strings are `wchar_t`: the UTF-16 scan found `L"/meshes/"`, `L"%ls%d/%d%s%d.tmc"`, `L".brp"`,
`L".ctt"` that ASCII scans miss (method used in `ghproj_stream`).

### 6.2 Object model

`rd3d::CSession`: `+0x80` island manager (`+0x10..+0x18` island vector, first = `**(mgr+0x10)`), `+0x88`
object with a byte at `+0x23c` (medium), `+0x90` terrain object (`FUN_141d193b0`/`FUN_141d19620`/
`FUN_141d19b80`, medium), `+0xe0/+0xe8/+0xf0` in-flight `CSessionLoadIslandJob` vector (high).
`DoFinalizeLoading` iterates a different vector `+0xf8..+0x100` and frees each `0x6b8` terrain object
(`FUN_141dd5d20`, `thunk_FUN_1443e9800(…,0x6b8)`). The `+0x90` string of `FUN_1402877A0`'s object is not
proven to be the same object (kept separate).

### 6.3 `CSession::LoadIsland` `0x141dbeb20` — allocation and enqueue only

Session.cpp line 686 (`0x2ae`), log `UNK_145200f70` / `UNK_1452010a8` (`rd3d::CSession::LoadIsland`), level
5, `"Starting island loading ('{}')"` `0x145201008` (argument `…\<island>.a7m|rd3d.data`):

```c
job = FUN_1443d5968(0x118); *job = &UNK_1451fa770; FUN_1400982f0(job+4); job[1] = session; job[2] = 0;
island = FUN_1443d5968(0x6b8); FUN_141dd5980(island, *(session+0x80)); job[0x1f] = island;
*(int*)island = islandId; island+0x10 = path; job[0x20], job[0x21] = alloc(0x28); job[0x22] = FUN_141efc6c0(alloc(0x2d8));
push_back(session+0xe0, job); FUN_141f78490(DAT_1462da2d8, &path, session, 0, job, 0x70, 0);
```

`CSessionLoadIslandJob` = 0x118 bytes, vtable `0x1451fa770` (`[0]` = deleting dtor `0x141DBEAD0`; other
slots shared with adjacent classes, Execute not named). `FUN_141dd5980` stores
`"CTerrainMeshClusterTree"` (`FUN_14004f460(…,0x17)`) and writes vtable `0x1451fa460` at `+0x148`.
`0x141f78490` (`LoadResource(path, obj, owner, type, fill, priority, flags)`) allocates a `0x58`-byte job,
drives it through `[+0x48](path)` then `[+0x10](job)` (catalogue §7.1), stores type at `job+0x50`, and
either loads inline (`rdsdk::CResourceHandler::LoadResourceDirectImpl` `0x141f78c80`) or queues via
`0x141f781d0`, which dedups by path and **reuses a queued request whose priority is `<=` the new one**
(owner `+0x48`, type `+0x50`, priority `+0x58`). Priorities: **0x70** islands and pages, **0x60** props.
The log shows `LoadIsland` ×N before any `ProcessResource` for this reason.

### 6.4 `ProcessResource` `0x141DBDEC0` and the per-island content writer `0x141DBEEB0`

`ProcessResource` (line 227 `0xe3`): returns unless `resource[0x38]` and `resource[0x40]`; `FileDb_ParseFooter`
`0x140099120(resource+0x20, data[0], size)`; logs `"Serializing island file..."` `0x145200f28`,
`"rd3d::CSession::ProcessResource"` `0x145200fc0`, `"...Finished island serialization"` `0x145200fe0`;
then `0x141dbe0d1 FUN_141dd6890`, `0x141dbe0f2 FUN_141e0dae0`, `0x141dbe10b FUN_141e0db60`, `0x141dbe160
FUN_141efce70`, `0x141dbe188 FUN_141efe3b0` (PropGrid reader, `"PropGrid"` at `0x141efe40c`), `0x141dbe199
FUN_1400993b0` (tag walk). "Serialization" is parse → FileDB tree.

`FUN_141DBEEB0` (`0x141DBEEB0..0x141DBF964`, reached from the command queue at `0x141c64019`): first island
`**(mgr+0x10)`, `FUN_141dd6890(island, &ctx)`; `islandName + "/normalmaps/"` (`0x145201480`) →
`FUN_141dd00d0(island+0x4c0)`; `+ "/tintmaps/"` (`0x145201468`) → `FUN_141dd00d0(island+0x5a0)`; then
`if (flagX || FUN_141ddcf40(island+0x148, name))` FNV-1a lookup `"WaterInfos"` (`0x145201038`, only xref
`0x141dbf09d`; a `.text1` hit `0x14f99d38e` unattributed), `FileDb_SelectChunk`, `FUN_141e259f0`,
`FileDb_WriteEnd`, `"WaterFlow"` (`0x145201028`), `FUN_14004f950`, `FUN_141e261a0`, `FileDb_WriteTag` (after
`0x141dbf865`); path builder `FUN_141dd96a0`. It reaches `FUN_141ddcf40` (a `.tmc` **writer**,
`0x141ddd787 CALL 0x14009c9a0 = rdsdk::CInOutBinary::WriteToFile`) and `FUN_141dd00d0` (a writer, calls
`rdsdk__WriteBC1ImageToDDS`) — so `0x141dbeeb0` is the **page serializer**, not the per-page loader the
reader-chain doc named it (§C row 2). `param_4` gates the mesh part (`if (param_4 == 0 || …)`). Water
selection per island = `WaterInfos` (FNV-1a + bucket walk) next to `WaterFlow`.

### 6.5 `DoFinalizeLoading` `0x141DBF970` and the `.ctt` chunk resolver `0x141DCFB40`

Line 849 (`0x351`), `"rd3d::CSession::DoFinalizeLoading"` `0x145201048`, `"Finalizing session..."`
`0x145201090`, `"Session finalization finished"` `0x145201070`: `FUN_141dcde40(mgr)`, `FUN_141dcd420(mgr,
&DAT_14550fb40)`, when the manager is the global default `FUN_141dce6b0` and per island
`FUN_141dcfb40(island+0x5a0, …, 0, 0, n-1)` (`0x141dbfbbd`) and `FUN_141dcfb40(island+0x4c0, …)`
(`0x141dbfc03`); terrain rebuild `FUN_141d193b0`/`FUN_141d19620`/`FUN_141d19b80`. `0x141dcfb40`:
`chunk = FUN_141dcfa70(this, mip, x, y)`; none → zero; missing and `this+0x65 == 0` →
`FUN_141dd1d50` + `FUN_141ebca50(DAT_1462bc750, …)` (pooled compressed path, strings
`TerrainCompress.PooledCompressedHeightTex` / `StreamedPage.pCompressedHeightTex`, not traced); else build
`"%ls%d/%d%s%d%s"` (`0x1452018a8`) + `".ctt"` and `FUN_141f78490(…, 0x70, 1)`. `.ctt` is requested **per
(mip, x, y) after island serialization**, through the same queue. Which of `+0x4c0`/`+0x5a0` owns height
chunks: the header reader names them `AllNormalMapLevels`→`+0x4c0`, `TintMapLevels`→`+0x5a0`,
`CoarseHeightMap`→`+0x270`; the `0x94`/`0x95` handlers write normal pages to `+0x4c0` and tint to `+0x5a0`.
Chain to the decoder: `FUN_141dbe330 → FUN_141dd7c70 → FUN_141dcfb40 → FUN_141f78490 → FUN_141dcf910 →
0x141dd11e0 (CHeightPage::DeserializeCTT, single caller 0x141dcf9bd) → FUN_141dd1b30` (catalogue §6.2 reader
`0x141dcf910`).

### 6.6 Step table (render side)

| # | step | entry | evidence |
|---|---|---|---|
| 1 | session create | `0x141C63200` | `0x1451e5160`, `0x1451e5190`, `0x141e96c54` |
| 2 | job | `0x140731C40` | `0x1450c6398`, `0x1450c6378` |
| 3 | template | `0x14072F8C0` | `0x1450c6230`, `0x1411710e0` |
| 4 | gamedata | `0x14072F230` | `0x1450dda78`, `0x14072f3fc`, `0x14072f47a` |
| 5 | rd3d.data setter | `0x140288470` via `0x14072F5C0` | `0x1450763e0`, `0x14072f611` |
| 6 | terrain | `0x141C63620` → `0x141DBE800` | `0x1451e51f0`, `0x1402886fb` |
| 8 | island fan-out | `0x14F8EBE50` | `0x14F8EBF48` |
| 9–10 | island command / job | `0x141C63B60` → `0x141DBEB20` | `0x141c63bf4`, `0x1452010a8`, `0x145201008`, `0x141f78490` |
| 11 | island parse | `0x141DBDEC0` | `0x145200f28`, `0x140099120` |
| 12 | island content | `0x141DBEEB0` | `0x145201480`, `0x145201468`, `0x145201038`, `0x145201028` |
| 13–14 | finalize / `.ctt` | `0x141DBF970` / `0x141DCFB40` | `0x145201048`, `0x145201090`, `0x1452018a8`, `0x1452018d8` |
| 15 | ambient | `0x141171990` | `0x145150cd8/cc8/dd0/db8/da0` |

### 6.7 Reader chain and pipeline master — summary (detail in 07 / 09)

- **Container `.a7m`** = RDA `Resource File V2.2` holding `rd3d.data` + `gamedata.data`: header `0x318`,
  u64 first-block offset at `+0x310` (`0x140076d95/6d9c/6da5`, `0x140076e5b`); block `0x20` B at
  `0x140076ee2`; payload stored before its header (`blockOffset − storedSize`), zlib when `flags & 1`
  (`0x140076ffb`); entry `0x230` (`0x14007e6bf`); fetch `VFS_Stat 0x140080910` → `PathTrie_Find
  0x14009fb60`; zlib member must begin `78 01` (`0x140093859/385f`), drops 2 + 4 Adler bytes
  (`0x140093865`). Positive control: `colony03_d_02.a7m` block `@0x21a3` → payload `@0x2179` (42 B) → 560 B
  → `gamedata.data` at `0x318`; `tools/rda_entry.py` reads 51,889 entries of `data10.rda`, 66,422 of
  `data22.rda`.
- **Direction byte `doc+0x40`** (`0x1400997c0`: `1400997dd CMP byte ptr [RCX+0x40],0`, `1400997e1 JZ`,
  `140099825 MOV EDI,[RAX+0x8]` = LOAD, `14009983a CALL 0x140098e50` = STORE); set by the constructor
  path, not `0x1400982f0`: LOAD sites `0x140099120` (`1400991f2`, `140099314`), copy-ctor `FUN_1400983e0`
  (`1400984ac`), boot `1400e0e76`; STORE `FUN_14009d090` (`14009d2e7`), `FUN_141ddcf40` (`141ddd525`)
  (`readers/READER-TMC-DIRECTION.md`). `0x141dd6890`, `0x141de0c00`, `0x141dde390` branch on it.
- **Header** `rd3d::CTerrainIsland::SerializeBinary` `0x141dd6890`, settings at `+0xa4`: GridWidth/Height
  `0x141c7254a`/`0x141c72560`, NodeSize `0x141c72576`, UnitScale `0x141c72599`, MaterialMap W/H
  `0x141c72ab4`/`0x141c72aca`, MaterialIDBlockSize `0x141c72ae3`, PageSize/TintPageSize
  `0x141c72b51`/`0x141c72b96`, Min/MaxMeshLevel `0x141c72b67`/`0x141c72b80`, NodesPerMeshCluster
  `0x141c72bac`, HeightPageBorderTexels `0x141c72bd8`; `Terrain/Version` must be 2 (`0x141dd6f79 CMP R14D,2`
  / `0x141dd6f7d JNZ`); `LevelSizeX/Z` `level+0x18/+0x1c`, `NodeSizeWS` `+0x20`. (`READER-RD3D-HEADER.md`.)
- **Node tree**: 0x30-byte node; `+0x10/+0x18/+0x20` island/cluster/resource; `+0x28/+0x2a` int16 MinY/MaxY
  (bounds only); `+0x2c` packed x 0..10, z 11..21, level 22..25, HasMesh 26 (`0x141dde3ba..3e8`,
  `0x141ddeb68`); origin `(int)(NodeSize*UnitScale) << level` (`0x141efed20`); index `LevelSizeX*z + x`
  (`0x141dd9cd5`); `MinYArray`/`MaxYArray`/`HasMeshArray` are a redundant optional encoding (one island
  measured: absent, heights `0000`, overwritten at `0x141dd9dfb`); node-tree reader `0x141de0c00`.
- **`.ctt`**: `_CTT` + u32 size + zlib (`0x141dcf963`, `0x141dcf96b`, `0x141dcf99e`); FileDBReader fails on
  the wrapper ("bytesize was larger than bytes left to read"); 66×66 on 584/584 pages; 3 bands; QuantBits
  `{6,7,8}` `0x1451fd3c8`; ScaleFactor 2048/1024/512 `0x1451fd3b0`; `page16 = byte << 8` `0x141dd1a65`;
  `cNormalScale = 256.0f/((1<<mip)*UnitScale)`, `256.0f` at `0x14550de70`, UnitScale `island+0xb0`.
- **`.tmc`**: `0x141ddcbe0` → `0x141ddbe80` ("Meshes") → `0x141e14700` → LOAD arm `0x141e280e0`
  (`141e14a09`) → `0x141ddecd0` → `0x141e0ed00` (`GroundObjects`, 0x70 B) → `0x141e1fbe0` → `0x141dea000`.
  `0x141e238b0` is a writer (`141e238f7` `FileDb_WriteTag`, STORE arm `141e14a44`; its "reference"
  `0x159b3d5e4` is `.pdata`, dir3 size `0x3330c0`). Vertex 16 B (`0x141ddf2dd TEST AL,0xf`,
  `0x141ddf2e3 SHR RDX,4`; `terrain.fxh:482-487`); indices u16; `UsedMaterialBits` u32 default
  `0xffffffff`; no bounds in a `.tmc` (0 hits over 4 name tables). Other `.tmc` functions:
  `FUN_141ddc8f0`, `FUN_141dde030`, `FUN_141dde330`. Measured 30,554 vertices / 852 filled blocks: XZ span
  0..4096 (island-absolute, `nodeOrigin + u/65535 × nodeSize` refuted), U 0..65535; Y overwritten by the
  height map (`terrain.fxh:735-755`, `lo + hi` `:735-745`); normal from `.ctt` via `csComputeNormalMap`
  (`terrain_compress.fx:290-308`). Transform: `functions_terrain_internal.fxh:8` `UNPACK_POSITION`,
  `functions_terrain.fxh:605`; CPU twin `0x141dd84f5` (`[0x14550d480]` 1/256, `[0x14550de08]` 128.0),
  `0x141dccb50`; `cTrnUnitScale` = `island+0xb0` (`141de4f3e`). `cbTerrainRenderParams` b0 by
  `FUN_141de4da0` (80 B at `+0x30`, `141de50b9/50bd/50c6/50d8`; matrices `island+0x44..0x58`); `cbTerrainNode`
  b1 producer was UNKNOWN at that date (now ANNO1800-09). Viewer: `NuggetVertexCodec.Stride = 16`, 44-byte
  `Dx12Viewer` vertex.
- **PropGrid** (in `rd3d.data`): 0x40-byte records — Index int32 default `0xffffffff`, Position/Rotation/Scale
  at `+0x04/+0x10/+0x20` (Scale default (0,0,0)), Color `+0x2c` (1,1,1,1), AdaptTerrainHeight `+0x3c`;
  Index = `(found-base)/0x20` over sorted UTF-16 `FileNames` (written, not read).
- **Shipped interpreter schemas** (`reference/decoded/native-islands/tools/IslandFormats-46.182/`):
  `tmc.xml` (`//FileName`, `//PositionsXZ` Single, `//RotationsY`/`//Coverages` Byte, `//UsedMaterialBits`
  Int32, `//Indices`/`//Vertices` Int16), `ctt.xml` (`//Downsampled/map` UInt16, `//Data/map` Byte,
  `//ScaleFactor` Single), `Island_RD3D.xml` (`//*[not(self::Flags)]/map` Int16, `//FileNames/None`
  UTF-16, `//Position`/`//Rotation`/`//Color`/`//Scale` Single lists, `//bits`, `//MaterialSetFileName`,
  `//MaterialIDs2`, `//MaterialAlphas2`, `//UnitScale`, `//UsingSplitImageHeightMaps`,
  `//AllNormalMapLevels/Levels/None/Flags/map`, `//TintMapLevels/Levels/None/Flags/map`,
  `//AdaptTerrainHeight`), `a7minfo.xml` (`//MapSize`, `//ActiveMapGrid/bits`, `//ActiveMapRect`,
  `//None/value/id`, `//None/ObjectId`, `//None/Position`, `//FileTypeName`, `//SourceMap`).
- **`AreaManagerData` → object creation: unresolved.** `FUN_140b65050` selects the chunk; `FUN_14088ec50`
  → `FUN_140afc6d0(this+0x50, …)` → `FUN_140afd9c0` (type key, sorted 16-byte table via `FUN_140afe770`,
  TLS, `FUN_1407b2f70` returns `+0x50` receiver, `0x140afdcf4` calls slot `+0xa8`). Table `0x14510dde0`
  maps `+0xa8` → `FUN_140c0bdd0`, slot 0 → `FUN_140c102a0` (reads `Variation`, `SkinGuid`, `ObjectFolderID`,
  `Position`, calls `FUN_140c0cfe0` CGameObject::Create) — not linked to `FUN_140afd9c0`. The RDM path
  `FUN_141edac80` is particles (`ParticleMeshVB` / `ParticleMeshIB`), not static placements. OPEN.

### 6.8 String searches with no loader xref (ghproj_isl, UTF-16 + ASCII + RIP + E8/E9 scans)

`"material_sets"` NOT FOUND at all; `"waves"` `0x1451e3ea9` only in a shader/technique block;
`"AmbientArea"` `0x145071188`, `0x145071208`, `0x145181326` config strings with no loader xref (ambient uses the
`*AmbientName` strings, `0x145150dd0/db8/da0`); standalone `L".tmc"` `0x145201d50` unreferenced — the path builder is
`L"%ls%d/%d%s%d.tmc"` in `FUN_141dde030` (path print via `0x1400537f0`); `0x141dd96a0` composes
`<dir>/<level>/<x>x<y>`; `cbTerrainNode` b1 carries `cTrnChunkOffsetFlip`, `cTrnChunkLevelParams`,
`cTrnNormalPageParams`, `cTrnTintPageParams`, `cTrnFading`, `cTrnBakedTexArrayIndex` (b0: `cTrnIslandMatrix0/1`,
`cTrnIslandSize` = `GridWidth*UnitScale`).

---

## 7. Island page streaming and residency (engine) — `ghproj_stream`

### 7.1 Page paths and records

`0x145201d38 L"%ls%d/%d%s%d.tmc"` + `0x145201d60 L"/meshes/"` → `/meshes/<level>/<x>x<y>.tmc` (shipped
`…/meshes/0/0x0.tmc`, `island/ISLAND-PAGES.md`); `0x1452018d8 L"%ls%d/%d%s%d%s"` + `L".ctt"` →
`…/normalmaps/<level>/<x>x<y>.ctt`; `0x1452018e4` = `78 00` `L"x"`. Page side = `island+0xe0` (`0x141de21d0`
divides the global cell by it); 32 for the shipped 32×32 `map` (INFERRED). `0x141ddda30` allocates `size²`
chunks of `0x60` B from a free list of `0x48`-byte records (`puVar5 = puVar4 + 9`). Record: `+0x00` island,
`+0x08` pending, `+0x0C` x, `+0x10` y, `+0x14` level, `+0x18`/`+0x1C` chunks x/y, `+0x20` count, `+0x28`
chunk array, `+0x40` in-cache. Functions: `0x141dd7c70` (sets `/normalmaps/` → `+0x530`, `/tintmaps/` →
`+0x610`, calls `0x141ddcd00(+0x148)`), `0x141ddced0` slot lookup `grid[level][y*w + x]`, `0x141dde190`
release, `0x141ddc1a0` page bytes, `0x141ddc310` insert/touch, `0x141ddc430` evict, `0x141f79ac0` callback
dispatch (`owner->vtable[+0x28]` at `0x141f79b7e`).

### 7.2 Load rule and throttles (CONFIRMED)

- Levels (`0x141ddcd00`): level `L` requested iff `(baseRes << L) * scale + 0.5 > 127` (int `island+0xac`,
  float `island+0xb0`), last level always. Names **HAVE** (2026-11-28): `+0xac` **cell size**, `+0xb0`
  **unit scale** (`ANNO1800-09` §11.3, `ANNO1800-10`); producer **HAVE**: `CTerrainIsland::Init`
  `0x141dd5f60` copies descriptor qwords into `+0xa4/+0xac/+0xb4` (`0x141dd5f8d`/`0x141dd5f98`), and
  the serializer has no store there.
- Mesh pages (`0x141dde030`, cache `*(DAT_1462bc758 + 0xc0)`): queue only if forced (`param_5`), cache
  disabled (`+0x20`), or in-flight `+0x3088 < 3` → **max 3 concurrent**; demand caller passes 0.
- Height pages (`0x141dcfb40`): next request not before `*(DAT_1462d7748 + 1000) + 2` stored at `+0xd8` →
  **one `.ctt` every two ticks**; `+0x18 = 1` pending.
- Demand (`0x141de21d0`): `cell+0x2c` → `x = id & 0x7ff`, `y = (id >> 11) & 0x7ff`, `level = (id >> 22) &
  0xf`; requests `(x / side, y / side, level)` when the page is not ready.

### 7.3 Residency rule `0x14f9937f0` (`.text1`)

Cache: bytes `+0x24`, LRU `+0x28`, free list `+0x38`, count `+0x68`, enabled `+0x20`, in-flight `+0x3088`.
Page bytes (`0x141ddc1a0`) = Σ chunks: u16 indices `(+0x20 − +0x10)`, 16-byte vertices `(+0x38 − +0x28) & ~0xf`,
0x70-byte records `(+0x58 − +0x48)/0x70`. Budget immediate `0x14f993842 CMP dword ptr [RDI+0x24],0x5000000` /
`0x14f993849 JLE 0x14f99394f` = 83,886,080 B = **80 MiB**. On job finish: in-flight −1, pending 0, touch
(move to MRU); while over budget walk LRU tail-first, evict the first page whose level fails the load
rule (`< 0x80`, not last level) — exact complement of the load rule; stop when `< 0x5000001`. The
level count `uVar7` comes through an obfuscated multiply (`MOV RBP,[0x1526aa0d8]; MOV R8,0x2e6415376063ed2f;
XOR RBP,R8; IMUL RCX; SAR RDX,4`) — INFERRED as `(island+0x50 − island+0x48)/0x28`. Whether `0x5000000`
is adjustable: OPEN (no config read found at the site). Texture residency (`StreamedPage.pTexture`,
`pHeightTexture`, `pGranularityTex`, `RectCopyStagingTex`, `0x0520cd98…`) not examined.

### 7.4 `.tmc` page completion

`0x141dde030` → `0x141f78490(owner = tree, type 0, page)` → `0x141f79ac0` → vtable `0x1451fa460` slot
`+0x28` (index 5) → `0x141ddcbe0` (tests resource `+0x38`, ready `+0x40`, fill `+0x58`, `FileDb_ParseFooter`,
hands the tree at `0x141ddcc4a`) → `0x141ddbe80` (six-byte `Meshes` key, `FileDb_SelectChunk`, calls at
`0x141ddc140`) → `0x141e14700` (`map` child, key `0x70616d`). File → parsed page CONFIRMED; the terrain draw
consumer is OPEN (probes on `0x141dde030`, `0x141ddced0`, `0x141ddda30`, `0x141ddc8f0` led back into the
module). `LoadTemplate` (3,440 B) calls no page function (`0x141dde030`, `0x141dcfb40`, `0x141ddcd00`).
Corpus dumps: `corpus\range_141dd8000_141de4000.c` (66 functions, the page module),
`corpus\range_144280000_1442a0000.c` (431 functions around `.rdm`).

### 7.5 Props and `.rdm` on the same queue (owner: ANNO1800-04 / ANNO1800-12)

- `.rdm` reader `0x144287560` checks `R`,`D`,`M` byte by byte (so no `0x014D4452` immediate: a 430,808,600-byte
  scan for `52 44 4D 01` hits only the writer `0x1442883c1` and `.text1` `0x0f4ecef1`; RTTI `.?AVRDM`
  `0x14603cbe0`, `.?AVBRDM` `0x1462783c0` unreferenced); header `0x14`, `+0x08 == 0`, `+0x0C == 4` (meaning
  OPEN), first offset `>= 9`; version byte swap via `FUN_144283da0` (`DAT_145f2e1a0`, line 5573); root
  capped `0x34`, `root+0x00` record capped `0x48`; count at payload−8, stride at payload−4; per-block bounds
  check. Root fields → `FUN_144283ab0(obj+0x20)`, `FUN_144288e80` (meta), `FUN_144288f40` (blobToMat),
  `0x38` → `obj+0x90`, `0x40` → `+0xa8`, `0x38` → `+0xc0`, `0x160` → `+0xd8` (skin/metaAnim OPEN). Entry
  `0x144287460` (`FUN_14428a6e0` copy; 8 callers incl. `rd3d::CGhostObject::Init`). Writer `0x144288360`:
  `*puVar2 = 0x14d4452`, `+0x04 = 0x14`, `+0x0C = 4`, count/stride `1`/`0x34` or byte-swapped `0x1000000`/
  `0x34000000`, payload `0x1C`, strides `0x34`/`0x48`/`0x5c`, `FUN_144283fd0(…, &DAT_145f2e940, 1, ver)`.
- Prop mesh loader `0x141cd8a30`: `FUN_14009deb0`, parse, `FUN_14239bd60` bounds, extents × `param_3+0x1c/
  +0x20/+0x24`, cull `0x141cd8bc3 MOVSS XMM0,[0x14550d794]` (`33 33 33 3f` = 0.7f) / `0x141cd8bcb COMISS` /
  `0x141cd8bce JA 0x141cd8c26`, then `rd3d::CLowPolyData::Add` `0x141cd9050` (5,970 B) per meshInfo (98 prop
  meshes, `PROP-MODELS.md` §4.5).
- `0x141e91ed0` queues `.prp` (type 0) and, after rewriting `L".prp"` (`DAT_1451127f0 = 2e 00 70 00 72 00 70
  00`, next to `L".ifo"`) to `L".brp"` (`FUN_140054450`), `.brp` (type 1), both at 0x60 — no preference.
  Dispatch `0x141e913d0` on `job+0x50`: 0 → `FUN_141f04220` + `FUN_141e37950(+0xc8)`; 1 → `FUN_141f044d0`;
  `>1` → `FUN_141f06560`. `.prp` parsed by `FUN_141f05280`; `0x141e919c0` appends `.brp` (`FUN_1400525b0`).
- `rd3d::OptimizeProps` `0x141df4470`: merge key = mesh `+0x38` (equality fallback `FUN_141f07120`) and
  material `+0x78`; ≥2 → `FUN_141df3d90` + `FUN_141cbe7f0`.

---

## 8. Viewer streaming (sequence-first) — viewer facts, not engine facts

**Rule** (`process/SEQUENCE-FIRST.md`): data only through the engine's sequence — paths from `file.db`,
config in engine order, island data from `gamedata.data`/`rd3d.data`/`.tmc`/`.ctt`, shader constants from
`.fx`/`.fxh` `file:line`, exe constants as `exe 0x…`, algorithm constants in code, editor budgets through
`RenderProvenance`; else `NOT FOUND` + `RenderOmission`. Target pipeline `GameBootSequence` (engine.ini →
file.db → checksum.db → assets → properties → templates) → `GameSession` → `GameIsland` → `GameScene` →
Renderer. Kept readers: `GameFileDatabase`/`GameFileChecksum`, `RdaFileSystem`/`RdaFileSystemReader`,
`FileDbDocument`. Migration steps 1–5; gate tools `tools\projects\`, `tools\projects\` →
`audit/HARDCODE-AUDIT.md`, `HARDCODE-AUDIT-TABLES.md`, `PREDEFINED-VALUES.md` (no CI). Carried findings (owned
elsewhere: water → `water/ANNO1800-WATER.md`, DDS → 05, shaders → 06, sound → 22): water blocks = `WaterInfos`
64×64 over 128×128 (2 WU; vanish with `ISLANDEDITOR_WATER_FFT=0`; viewed at distance 137.2, fov 0.873);
streaks = sky reflection (`water_ocean.fx:352-353`, `:366`); colour path `water_ocean.fx:443-450`, `:454`,
`:501-504`, `:517`, foam `functions_water.fxh:199-207`, waves only in `PHYSICAL_WAVES_ENABLED`
(`water_ocean.fx:709-747`, `water_physical_waves.fx:206-253`; no `coast_waves.dds` / `beach_foam_0.dds`);
DDS `0x71` = 113 `A16B16G16R16F`, `0x74` = 116 `A32B32G32R32F`, DXGI `34` `R16G16_FLOAT`, `anno_panorama.dds`
cube, BC7 87,564 / 28.65 GB, DXT1 72,220 / 10.14 GB; rdm4 animation unit 32 B; Wwise 59 `.bnk` / 568 MB,
70,997 `.wem` / 4.4 GB; 56,832 `.fxo` / 9.2 GB; Python 3.5: 2,187 `.py` + 2,151 `.pyc`, 2,078 stdlib, 191
PyCharm, 27 Anno files (`island/CONTENT-LAYERS.md`).

**Streaming contract** (`SequenceCore --stream "<game folder>" moderate_3rdparty06_01`): R0 `GameFileDatabase.Open`
one mapped pass; R1 `RdaByteSource`/`RdaMemberReader`; R2 `StreamingSequence` + `HashingSink`; R3
`RdaArchive.FromBytes`; R4 `GameIsland.Open`; R5 `PageResidency`/`IslandPageStreamer`; R6 S7 hash; R7 S8
snapshot. Budget = engine 80 MiB; `<TerrainCacheSizeFactor>` 1.55 reported as data; 8 MiB test stand-in
(`RenderProvenance.DeclareBudget("stream.pageResidencyBytes", …)`). Results `moderate_3rdparty06_01`: S1 v3
442,067 live, 0 archive reads, 3.3 s; S2 checksum; S3 291,368,804 B copied, largest chunk 1,048,576 B; S4 2
entries 493,984 B (`gamedata.data` 685,240, `rd3d.data` 1,334,376); S5 26 mesh + 63 height, 0 reads; S6 peak
8,363,949 / 8,388,608 B, 41 pages, 48 evictions, 207 ms; S6b 27,196,540 B, 89/89 hits; S7 89/89; S8 5,640 files /
225,657,415 B unchanged; totals 182 reads, 304,560,548 B, 178 documents, 4.7 s; page set 26,147,964 B;
`assets.xml` 289,292,488 B (`08b6cc7023aa`) vs a workspace copy 90,951,631 B (`aff3f685d1db`) — use the
archive. `colony01_l_05`: 144 mesh + 331 height, 475 pages, peak 8,387,712 B, 125 resident, 461 evictions,
1.2 s, S6b 145,017,312 B 475/475; bundle 3,170,181 B (gamedata 1,348,344 + rd3d 9,422,936); the old
`bundle < 1 MiB` assertion was invented and removed. Camera-driven chunk residency: `TerrainBuilder` chunk
span = `TerrainMesh.FinestPageSpan`; `moderate_3rdparty06_01` 1 chunk, 40,910,744 B, 1,201,250 triangles;
`--stream-walk 8 --stream-budget 0.5` keeps residency empty (`Dx12Viewer.cs:4977`); `UpdateResidency`;
`Dx12Viewer.EngineResidencyBudget`.

**Per-page height residency** (2026-11-15, `audit/TERRAIN-STREAM-2026-11-15.md`): `SynthesizeAll()` left the load
path (agreement report now `--height-agreement`); files `Terrain/Terrain.cs`, `TerrainBuilder.MeshPages.cs`
(`DecodePage`, `ResolvePageVertices`, skirt `terrain.fxh:752-755`), `TerrainBuilder.Colors.cs`,
`TerrainBuilder.HeightSources.cs`, `TerrainBuilder.NearPath.cs` (`BuildNearPath` → `ReportTopologyAndCoverage`),
`TerrainHeightPages.Cache.cs` (`Preload`/`Release`/`ReleaseAll`/`ResidentPeak`/`SynthesizedCount`),
`TerrainHeightPages.Sampling.cs` (`TryLocateKey`, `TrySample`, `TryHeight`/`TryNormal`), `App/Options.cs`,
`App/Program.Viewer.cs`; contract `engine/ENGINE-RENDER-CONTRACT.md` §1, plan
`audit/ENGINE-PERFORMANCE-2026-11-13.md` §8, baseline `audit/PERF-BASELINE-2026-11-14.md`. Batch width
`Environment.ProcessorCount` 1..32 (viewer rule; ~20 ms/page, serial was 108 s); peak 16 fields (≤ 17 MiB,
`528²` float) vs 411 MiB / 2,804 MiB before (`SynthesizedCacheLimit` unit mistake). `colony01_c_01` 2,550 of
2,637 synthesized; `moderate_l_01` 481 for 386. Frame bit-identical (fixed camera, `--size 1280x720 --no-props
--no-water`, framing `center (192, 12.478, 200) radius 227.543`): `moderate_l_01`
`4AD15AEB23DD78E75A171892C38D445F189AAEAB437ECADBCC3D4AF6B528FB2A`; `moderate_3rdparty06_01`
`1455E793ADDA57EB6929CA73483F6A9DC1F56E511C6FACEE1B273C4BC07D7650`; `colony01_c_01`
`B320029E31FF45B41B156F09B5A0ECCC79EB291AAD2630EC5840B586B22BA0AB`; Anno 117 `celtic_island_large_01`
`346EEDFBCA08CB412A4D453CDEBE56B6F18C78BF4DF5CA283C0D08C96023629E` (620 pages, 741 syntheses); pre-node-selection
hashes `763C321F…`, `11F41D0B…`, `40F74A6F…` (pairs `cursbase`/`curafter`, `basesrc`, `nowbase`;
`Terrain/TerrainNodeSelection.cs` changed concurrently). Logs: level lines 8/5/9 identical; 38 / 36 omission
lines; `normals 1,675,831/1,675,831`, `31,081/31,275 ... 194`; 21/36 chunks, 83,836,416 B; agreement 4,096
samples mean 0.003 max 0.076 WS at (38, 18). Load/memory (before → after): `moderate_l_01` (199 mesh, 386 height)
`load.terrain` 7,249 → 6,631 ms, heightsources 977 → 399, meshpages 768 → 1,814, colorize 754 → 8, 379–488 ms,
peak 5,682,094,080 → 5,206,794,240 B, post-load 4,779 → 4,249 MiB, heap 3,554 → 3,172; `moderate_3rdparty06_01`
3,473 → 3,236, 169 → 93, 129 → 329, 103 → 10, 84 ms, 67 MiB kept, 73 pages, 4,173,627,392 → 3,784,245,248, 3,610
→ 3,051, 1,979 → 1,619; `colony01_c_01` (775 mesh, 2,637 height) 16,128 → 16,924, 5,092 → 2,182, 1,775 → 6,085,
1,321 → 19, 2,613 ms, 14,653,468,672 → 13,661,204,480, 13,339 → 8,674, 10,646 → 6,036 (−4.6 GiB, 35 %); second
pair 6,281 → 6,713, 3,353 → 3,651, 5,013 → 3,825, 3,547 → 3,095; later run 7.49 GiB peak. Verification: build
0/0 (`-o %TEMP%\terrainstream\buildout`), `--debug-device` 9 × `d3d12:989`, tests 484 passed (477 earlier),
`--dump-height-pages` 63 pages. **Not run: the all-island gate.** Stage 2 (mesh page as unit) not done:
`Program.Viewer.cs:308-315`, `Dx12Viewer.Terrain.cs`, `Dx12Viewer.cs:1145`, `TerrainMesh.RawChunks`,
`ENGINE-RENDER-CONTRACT.md` §1.4–1.6; next steps (a)–(d) in §O.

---

## 9. What the engine log and the file-IO trace show (run-time order)

### 9.1 Engine log (build `Anno7 Steam Goldmaster Win64 Release-Static v18.4.1412158.165273`, 912 lines)

`%USERPROFILE%\Documents\Anno 1800\log\Anno1800_LOGFILE_<machine>_<date>.log`, newest only. Order:
`CGameClient::Run` → `engine.ini` missing ×2 → `COutputWindow::Create` 3840 x 2160 → `CDevice3D11::Create`
(DX11 11.0) → `CShaderManager::InitDirectories` (`0x141e9a040`) → `CSessionManager::CreateSession` `-1:'Default'`
→ `CToolOneDataLoader::FinalizeLoad` `b801069931382ddd` → `CAccountSettings::InitializeTextAndAudioLanguage` →
`UI-Flow` waits → `CRenderEngine::BeginFrame` essentials gate (16:12:16) → `Startup Complete (A)` → at
16:13:23 `ProcessSessionCreate` ×6 + `CSessionLoaderJob::StartLoading` ×6 → `Execute: Creating new session
<path>.a7t` → `CMapGenerator::CreateRandomMapInternal` seed ×5 → `New session created with result true` ×5 →
`ProcessSessionCreateTerrain` ×5 → `CSession::LoadIsland` ×**210** (`.a7m|rd3d.data`) → `ProcessResource` ×210 →
`DoFinalizeLoading` ×5 → `PublishSession` ×6. Threads 26532 (render), 12692 (UI), 29212 (job), pool.
Sessions: Worldmap 180039, SouthAmerica 180025, SunkenTreasures 110934
(`data/dlc01/sessions/maps/sunken_treasures/moderate_continental_01/moderate_c_01.a7t`), Arctic 180045,
African 112132 (`data/dlc06/sessions/maps/land_of_lions/colony02_01/colony02_01.a7t`), Europe 180023
(`data/dlc03/sessions/maps/colony_03_sp/colony_03_sp.a7t`). `moderate_c_01.a7t`: RDA 2.2, 7,841,535 B, one
`gamedata.data` 7,840,666 stored / 41,736,149, FileDB **v1** (79 tags, 46 attributes, vocabulary
`GameSessionManager` … `AreaManagerData`; attributes `FileVersion`, `GlobalAmbientName`, `PlayableArea`,
`WorldSize`, `Width`, `Height`, `HeightMap`, `ByteCount`, `Data`). `CameraSequenceManager` (`Sequence`,
`CamerasAtTime`, `Cam`, `AllKeyframes`, `SequenceAction`, `Asset`) is session data (`.a6cam` = asset form). No
`MaterialSet` in the session: island `Terrain/MaterialSetFileName`, else `DefaultMaterialSetName`
(`src\IslandEditor.Sequence\IslandSceneLoader.cs:164,497-502`). The log names only sessions/terrains/islands.
DX12 run (19:17:50): `engine.ini RenderEngine.DeviceType = "DX12"`, `CDevice3D12::CreateDevice` 12.0 on RTX
4090, `ID3D12DebugCommandList1` ×18 harmless, `CTexture12::CreateViews` failure = skipped draw for missing
texture; `pso_cache.xml` 51,330,911 B (`<CachedPSOs><PSO><Hash><LastUsage><Size><Data>`), 47 `.fxo` /
56,138,623 B, key = three 32-hex hashes
(`1322b0adf14ac311be950389d1a13dc9_2b6c60aaf458c27e47d4b7dbc638fa56_55639e54cdeabecfd049344988886cfb.fxo`);
placeholder `data/dev/graphics/placeholder/placeholder.{ifo,cfg,bfg}` absent. Open per the log: which island
instances a session places (`IslandManager` not decoded), residency policy, object/water/prop parameters.

### 9.2 File-IO trace (ETW, 2026-11-03)

`load_capture.csv` 31,601,017,757 B, 52,228,139 rows (from `load_capture.etl`, parser
`tools\annore\parse_fileio.py`, `--pid 0x124C --verify`, ~40 s), output `load_capture.first_touch.txt`
(12,264 paths, 30 read paths); log `Anno1800_LOGFILE_NZXT-B-650-E_2026-11-03-18-26-08.log`. Engine PID
`0x124C` from its behaviour (first event +50.027 s, to +282 s); `0x6DA0` previous instance (savegames, one
`data18.rda` open, exits +40.5 s, +271 ms); `0x5AB0` helper (1,397 `SysWOW64`, 48 Steam files). Row format:
`Create` (opcode 64) `IrpPtr, FileObject, IssuingThreadId, Options, Attributes, ShareAccess, "path"`; `Read`
(opcode 67) `Offset, IrpPtr, FileObject, FileKey, IssuingThreadId, IoSize, Key, Flags` — the `Keyword` column
`0x0000000000000000` is the first 16-hex token (brief off by one); join `read#2 == create#2` 1,073,531 matches,
0 otherwise (example `0xFFFFD40728EC80F8, 0xFFFFD4071960A4E0, 25768, 16777316, 128, 3`); size is `cols[-3]`
(`0x80D4` = 32980 is the TID; `cols[-2]` 395520 constant); key joins by `(PID, FileObject)` (pointer-only gave
172,089 false reads on one `.rdm`); do not drop on `Close` (lost 27,919); register every handle (18,740 vs
37,578). Totals: 1,542,100 events, 16,284 Creates, 29,912 install reads, 84,422 reads (29,912 + 35,770 outside
+ 18,740 without Create, 18,246 page-aligned, 1,959,704,064 B: 64 KiB × 12,047, 4 KiB × 1,562, 128 KiB × 1,272,
1 MiB × 456). Milestones: +1.423 s `dbghelp`/`symsrv` pdb hunt (604 `.pdb`, 2,076 creates, 0 reads); **+1.873 s
`file.db` before any archive**; +4.273 … +4.276 s all 39 archives in numeric order (3 ms); +4.996 s
`benchmark.rda`; +6.8 … +10.8 s shader probes; +98.6 s `meta.a7s`, `header.a7s`, `gamesetup.a7s`, `data.a7s`.
`file.db`: 282/282 page-aligned (2097152 × 280, one 589185296, one 1986560) = 1,178,374,416 B = 2 × size.
Archives: 181 Creates, 29,600 Reads, 559,988,071 B, buffered unaligned 16,384 B reads (`data3.rda` 131,072;
0 of 12,461 aligned on `data33.rda`) — not mapped, re-opened (`data18.rda` 95 times, handles
`0xFFFFD4071960A4E0`, `0xFFFFD4077E112820`, `0xFFFFD40768338B10` 1,206 reads, `0xFFFFD4076A1B3450`,
`0xFFFFD4076EC1BE20`). Per archive (creates/reads/bytes): data33 4/12,461/204,117,979 (of 988,121,770;
7,298 + 5,228); data21 12/5,637/92,173,031 (+93.2 s; 5615 × 16384); data3 17/751/91,878,956 (690 × 128 KiB);
data27 4/4,419/72,318,916; data25 3/2,081/34,065,651; data18 95/1,757/23,892,982 (1405 × 16384); data29
2/761/12,455,155; data24 2/741/12,121,162; data22 2/417/6,814,080; data19 2/401/6,553,480; ru_ru0
7/159/2,597,255; data0 1/10/671,744; data5 1/5/327,680; others opened, never read. `Anno1800.exe` 131,072 in
2 reads; DLL headers 131,072 (`VCRUNTIME140.dll` 65,536, `amd_ags_x64.dll` 45,056,
`UplayR2Unlocker.jsonc` 12,288); install total 1,739,935,383 B. Loose probes (all miss): 5,206 `.rdm`
(6,203 creates), 3,896 `.dds`, 2,077 `.fc` (3,321), 1 `.fx`, 29 `.bnk`, 33 `.py`; suspect page-aligned
artefacts `checksum.db` 4,128 B and `caustics_1.dds` 4,096 B (8,224 B). Not visible: member names, cached
reads, `file.db` content. The first 80 first-touch paths (DLLs, pdb hunt) stay in `load_capture.first_touch.txt`.

---

## 10. Scene capture (viewer tool) — the island as a graph

`SequenceCore --scene-capture <game> <island> <out.json>` (`src/IslandEditor.Sequence/SceneCapture.cs`; sweep
`work\scenes-capture.py` → `anno-editor-trunk\work\scenes\*.json` + `scene-capture-report.csv`). River
population 2026-11-12: 114/114 islands (data 67, dlc06 16, dlc12 13, scenario03 8, dlc03 4, dlc01 2,
scenario02 2, eoy21 1, scenario04 1), 291,584,915 B; splines 536 River, 271 CoastLine, 4 Lake, 1,663 without
water child (2,474); knots 24,482 (0 malformed); placements 72,367; waterfalls 3,105 visual + 1,646 audio =
4,751 (install 4,765); 2,677 repeated GUIDs; 296 water splines without `WaterColor` (21 rivers). GUID
`1001608` owns 5 rivers, `1003910` 3 coastlines → spline = `(guid, sub-path index)`. `guid 100961` →
`waterfall [VisualObject]` → `data/graphics/effects/water/waterfall_02_bttm.cfg` ("variation 2 selects entry
2/4"; `configFilename` null on all 184 placements — link only via `assets.xml`); widths `1.80 / 2.62 / 10.0
/ 8.16`; transform `281.9416 -3.3408377 281.9267`, direction `5.3399725`, scale `1.5139713`, quaternion
`0.0098518925 -0.45429546 -0.004557641 -0.8907853`; grids `WaterInfos 192×192 (4 B/cell)`, `WaterFlow`,
`WorldWater`/`RiverGrid` `384×384 (0.125 B/cell)`; waterfall count 0 vs 21 reconciled by resolution. Census
(135 scenes, 74,772 placements): `ParticipantID` 100 %, `Mesh` 57,095 (76.4 %), `ObjectFolderID` 51,658
(69.1 %, 191 folders; 51,659 / 51,659 match), `AmbientMoodProvider` 14,549 (19.5 %); 196 node names over 40
scenes. Validation: GUID/position/orientation 72,367/72,367 (direction 61,236, scale 34,135), config paths
65,378/65,378, splines 2,474/2,474, waterfalls 3,105/3,105; shapes `(dir, ori, scale)` 32,147, `(dir, ori)`
29,089, `(ori)` 9,686, `(ori, scale)` 1,988; `moderate_l_03` GUID `1001608` empty box ±`3.4028235E+38`;
`moderate_l_03_river_01` box without knots. Unknowns: spline closure (no attribute in `BezierPath` /
`BezierCurve` / `TangentScale`), knot `u0` (`1 2.8995419 1`), rotation semantics, `.rdp` reader. Code audit:
`SceneCapture.cs`, `IslandWaterSplines.cs`, `TerrainHeightPages.Dump.cs` (`Math.Round(…, 6)`, `.Take(50)`,
`.Take(20)`, `* 255`, `>> 8`, `csSynthesize`) — no game literal; types `IslandScene`, `IslandWater`,
`AreaObjectPlacement`, `GameDataTree`, `IslandAssetIndex`, `AmbientWater`; `WATER-ANIMATION-SPEC` rule.
Next: all 301 islands. Example run: `moderate_l_01_river_01`.

---

## C. Corrections

| # | older claim | newer claim | evidence that decided | dates |
|---|---|---|---|---|
| 1 | `0x30/0x38/0x40` are opcodes | vtable slot offsets of `rd3d::CMessageQueue` (`0x141c36620/680/6e0`) | vtable dump `0x1451f1a60` | AGENTS early → 2026-11-08 |
| 2 | `FUN_141dbeeb0` = per-page island loader; `+0x4c0` = height pages (ISLAND-READER-CHAIN) | page **serializer** reaching writers (`FUN_141ddcf40` → `WriteToFile` `0x141ddd787`, `FUN_141dd00d0` → `WriteBC1ImageToDDS`); `+0x4c0` = `AllNormalMapLevels`/normal pages, `+0x5a0` tint | callee set + `0x94`/`0x95` workers `0x141dda370`/`0x141dda5b0` | 2026-11-07 → 2026-11-08 |
| 3 | `.tmc` read via `0x141e238b0` ("map") | `0x141e238b0` is a writer; LOAD arm is `0x141e280e0` | `141e238f7` WriteTag; `141e14a09` vs `141e14a44` | 2026-11-07 |
| 4 | `FUN_1411763e0` / `FUN_140288470` = `rd3d.data` header readers (`CSession::LoadRd3dData`) | document-list walker posting `0x83`; property setter. Reader = `0x141dd6890` | `0x141dd6f79` version check; `0x14f8ebe50` posting | 2026-11-07 |
| 5 | `0x14F8EBE50` "FileDB accessor reading hashed keys" (`XOR 0x140b48a7`) | the `0x83` poster; the XOR constants unmask opcode `0x83` and append sizes | `0x1526a9ffe ^ 0x140b48a7 = 0x83` | 2026-11-07 → 2026-11-08 |
| 6 | `0x141c46150` "ConfigCommandHandler", case `0x84` = `CreateMaterialSet` `0x141c63c20` | it is the render-message dispatcher; `0x84` = `SESSION_CREATE_EMPTY_ISLAND` → `ProcessSessionCreateEmptyIsland`, which loads `terra_01.xml` as default | name table `0x1451f0d10`, corpus name | 2026-11-08 |
| 7 | "exact command IDs of `FUN_141C46150` not recovered — payload fields, not an enum" | 339 opcodes, 4-byte RVA jump table `0x141c53648` | 339/339 validation | 2026-11-07 → 2026-11-08 |
| 8 | `FUN_1411763E0` "has no E8/E9 caller, reached virtually" | called directly from `FUN_1411762d0` | AGENTS proven order / straight-line body | 2026-11-07 |
| 9 | `0x81` payload 5 × u32 | 3 × u32 (WorldSizeX, WorldSizeY, session id) | appends `0x1402886ba/cd/e0`, reads `0x141c4b5f7/624/651` | 2026-11-08 |
| 10 | `FUN_141d2c9c0` 0x68-byte pool = command-object pool; `manager+0x50` factory | unrelated pool (2 DATA refs `0x159b341ac` (.pdata) and `0x1451f4b28`, 0 code refs, `callers --depth 2` empty); queue is 0x88 B direct-constructed; `+0x50` = `CUniqueIDManager` | `FUN_141c43ef0`, `FUN_141c43a10` | 2026-11-08 |
| 11 | `PTR_FUN_1450548c8` = command item vtable | base-class dtor table; slot 6 float→int helper | vtable dump | 2026-11-08 |
| 12 | "`0x8f` appears as an immediate in only two instructions" | `MOV EDX,0x8f` 28 hits, none a post (+4 mid-instruction) | `searchbytes` + disasm | 2026-11-07 |
| 13 | `0x141c46070`/`0x141c460da` call `0x141c648c0` | both `CALL 0x141c46150` | disassembly | 2026-11-07 |
| 14 | `0x14499c1dc` "round" | `ceilf` | instruction read | 2026-11-07 |
| 15 | `0x8f` handler: `island+0x178` node pointers / `island+0x190` flags (TERRAIN-MESSAGE-MAP) | RCX is the `CRenderInterface`; `+0x178/+0x190` are its render-object table and type bytes (type `0xc`) | `0x141c4b671 MOV RCX,RDI`; READER-COMMAND-STREAM §1 | 2026-11-08 (kept INFERRED for 0x8f) |
| 16 | file.db "7,757,227 records" | 6,650,773 nodes + 1,106,454 terminators | full walk | 2026-11-08 |
| 17 | file.db u32s = child count/flags/archive id/size | `{payloadLength, tagId}` TLV headers | bytes at offset 0 | 2026-11-08 |
| 18 | trie insert for 38 archives "retracted"/closed | still OPEN (narrowed) | caller set exhaustive, RVA scan | 2026-11-08 |
| 19 | archive open gets no VFS (BN Pseudo-C `nullptr`) | `rsi` = VFS `0x1462bc1b8` | `0x140080763`, `0x140080873` | 2026-11-08 |
| 20 | disk path unconditional | gated by `vfs+0xc8` | `0x14008087e` | 2026-11-08 |
| 21 | `.text1` odd virtualSize = packer tell | ordinary last page (`0x3b` smaller) | PE dump | 2026-11-08 |
| 22 | BN hints `0x145051040` properties / `0x145052520` templates | `0x145055280` / `0x145055220` | `disp32` | 2026-11-08 |
| 23 | `0x141dd6890` purely a reader | reaches both directions; branch on `doc+0x40` (role MIXED → find the predicate) | `0x1400997c0` | 2026-11-07 |
| 24 | `GameBootSequence` config order is the engine's | only `enginesettings` first is proven | §2 | 2026-11-08 |
| 25 | `_CTT` pages truncated; vertex XZ node-relative | inflate cleanly; island-absolute 0..4096 | data | 2026-11-07 |
| 26 | S4 `bundle < 1 MiB` | invented threshold, removed | `colony01_l_05` 3,170,181 B | 2026-11-07 |

### C.1 Falsified hypotheses — do not re-try (AGENTS "Island load order")

1. "`0x141c63620` is a vtable slot, so a dispatcher exists" — its DATA ref is the PE exception table,
   `RUNTIME_FUNCTION` **#74,578 of 279,568** (table RVA `0x19a52000`). `0x141c63620` itself is code: the entry of
   `ProcessSessionCreateTerrain` (596 B), called from `0x141c4b674` and `FUN_140288620`'s fallback.
2. "`0x159b2c7d4` is a message registration array" — same table, `{Begin, End, UnwindInfo}`; `0x11 & 7 == 1`
   (UNWIND_INFO version 1) falsified both readings.
3. "`FUN_1411762d0` is a scheduler hub" — 53-line straight-line dispatcher, no loop/switch/list (§3.4); it is
   driven by `CSessionLoaderJob::Execute` → `LoadTemplate`.
4. `PTR_FUN_1450548c8` as command item vtable; 5. `FUN_141d2c9c0` as command pool (§C 10–11). The
   entry-count-vs-function-count comparison is not a usable check (279,568 entries vs 272,473 functions).

---

## O. Open

| item | tried | would settle it |
|---|---|---|
| protected entry `0x159a3f000` → `main` `0x14004ddb0` | direct-call scan, absolute-pointer scan, decompile | unpacking / `.text1` thunk trace |
| global trie insert of the 38 archives | all callers of `0x14009f700`, `0x14007e480`, `0x14007f5f0`, `0x14007c870`, `0x14007ce60`; RVA scans | follow `.text1` thunks (`j_sub_`) |
| `LoadFileWithHash` comparison; `ResidentBufferIndex` → path; mod sort | decompile only | read the branch / comparator |
| order among ambient / material / prop / camera; who reads `camera.xml` | RipScan, CallScan2 | trace the config command stream |
| caller of loader slot 12 (cadence); `Execute` branch predicates | `MetaGameTick` calls slot 50 | xref the vtable slot `0x1450bcf80+0x60` |
| `0x8f` producer; vertex/index source; `param_3` packing | two poster censuses (550 / 513 sites) | `emu` on a candidate or live read at `0x141c648c0` |
| `0x94`/`0x95`/`0x97` payload ↔ shipped pages | read counts only | decode workers vs `.ctt`/tint bytes |
| `CMessageQueue+0x40` sub-buffer; bit-62 intent; `0x153` sentinel; frame timing of the slot-9 flush | ctor/dtor only | live `ReadProcessMemory` of `param_2` + count in `FUN_141c45f30` |
| `FUN_141d2c9c0` pool class | xref, callers, vtable neighbourhood of `0x1451f4b28` | find the ctor stamping that table |
| `CSessionLoadIslandJob` Execute slot | vtable `0x1451fa770` shared slots | `refs` on the slots |
| `MapSize` → map object parse | — | trace `.a7tinfo` record into `0x1411742d0` |
| `island+0xac/+0xb0` names; `0x5000000` adjustable; pooled `.ctt` branch; terrain draw consumer of pages | listed in §7 | data cross-test; trace `FUN_141ebca50` |
| `AreaManagerData` → GameObject | §6.7 | resolve the selected entry's receiver |
| viewer Stage 2: (a) build only chunks `TerrainNodeSelection.Select` accepts, per-chunk buffers; (b) packed-byte accounting vs `0x5000000`; (c) LOD-aware eviction `trunc((baseRes << level)·scale + 0.5) >= 128`; (d) PNG hash + level counts gate; all-island gate not run | — | implement, then `SequenceCore --island-audit` etc. |
| scene capture over 301 islands | 114 done | run it |

---

## N. Not carried

| tokens | reason |
|---|---|
| FILEIO-TRACE §4.1 first-80-path listing (DLL names `bcrypt.dll` … `symbols\dll\ntdll.pdb`, per-row times) and the per-handle IrpPtr samples (`0x...C9D8`, `0x...5388`, `0x...B0F8`) | generated listing; the file `load_capture.first_touch.txt` holds it; milestones kept in §9.2 |
| 339-row opcode table of ANNO1800-RENDER-MESSAGES | stays as `engine/ANNO1800-RENDER-MESSAGES.tsv` (linked, `--also`) |
| tool/project paths (`ghproj_isl`, `ghproj_cfg`, `ghproj_stream`, `ghproj_claude_set`, `RipScan`, `CallScan2`, `VtableInfo`, `robocopy`) | tooling, see ANNO1800-20 |
| ENGINE-BOOT-ORDER §8 per-aspect loader comparison table and source anchors (`RdaFileSystemReader.cs`, `GameArchiveSet.cs`, …) | viewer-side; summarised in §1.4 "Editor mapping" |

### N.1 Remaining gate tokens, by source (dropped on purpose)

| source | reason | tokens |
|---|---|---|
| ANNO1800-RENDER-MESSAGES.md | notation / path-spelling variants or old doc links of facts carried in §1–§10 (renamed docs → new names) | `docs/anno1800/readers/reader-command-stream.md` |
| ENGINE-BOOT-ORDER.md | per-instruction addresses inside the quoted mount-loop/store sequences, file-offset leaf rows, source-file/repo paths and viewer anchors; facts summarised in §1.3–§1.4 (owner ANNO1800-01) | `0x14004ee50` `0x14007e40c` `0x14007e413` `0x14007e416` `0x14007e41e` `0x14007e421` `0x14007e42a` `0x14007e7e5` `0x14007e7e8` `0x14007e7ef` `0x14007e7f6` `0x14007e7fa` `0x14007e801` `0x14007e806` `0x14007e809` `0x14007e80d` `0x14007e811` `0x14007e815` `0x14007e819` `0x14007e81d` `0x231e4104` `0x231e4108` `0x231e410c` `0x7e480` `0x946a0` `0x946a8` `0x946e8` `0x946f8` `0x94708` `0x94718` `0x94728` `0x94738` `!*(uint8_t*)0xc8` `"\r\n5443083368c9be33b50e3fdb3a8fa287"` `%temp%\opencode\annore\ghproj` `(?i)\b(w)?h(o\|0)re(s\|z)?\b\r\n(?i)` `*(uint8_t*)0x252` `.../document/versioning.cs` `.../io/versiondetector.cs` `.?av...` `0x0006` `0x0007` `0x0007e480` `0x231e4104` `0x231e4108` `0x231e410c` `<ambientarea>…` `<config><configtype>main...` `<config><configtype>main</configtype>` `<dummyroot><hasvalue>1...` `<info><boundingbox>...` `[r14+0x210]` `[r14+0x218]` `[r14+0x220]` `[rsi]` `[rsp+0x58]` `agents.md` `anno-mods/filedbreader` `annorda.checksumdb/generator.cs` `annorda/filesystem.cs` `annore\ghproj` `archivefileindex=13` `archivefiles[archivefileindex]` `autoanalysismanager` `d:\projects\anno7\source\components\gamesession\manager\modmanager.cpp` `data%d.rda` `data/config/engine/ambientsettings/local/3rd_party_jailer.xml` `data/graphics/buildings/3rd_party/3rd_party_01/3rd_party_01.cfg` `data/graphics/buildings/3rd_party/3rd_party_01/3rd_party_01.ifo` `data0..data33` `data0/11/19` `data11.rda` `data19.rda` `data4/10/14/16` `database.archives` `datan.rda` `datan.rda/inner/path` `de_de0/en_us0/fr_fr0/ru_ru0` `deleted++` `detectversion` `downloads` `engine-functions.tsv` `engine-imports.tsv` `entry+0x208` `export.bin` `filedb/reader/*` `filedb/reader/filesystemreader.cs` `filedb/structs/filesystemtags.cs` `filedb/writer/*` `filedb/writer/filesystemwriter.cs` `filedbserializer/filedbserializer/io/parsing/versions/bbstructureparser_v1.cs` `findsalt` `fun_140052fe0` `gamearchivefiles.buildfromgameindex` `gamearchiveresolver` `gamefiledatabase.hashof` `gamefiledatabase.open(archivefolder)` `gamefiledatabase.parse` `gamefiledatabase.residentbuffers` `isdeleted` `islandeditor.formats.archive` `libs/xml-operations/src/xml_filedb_reader.cc` `loadfilewithhash("maindata/checksum.db")` `loadxmlbypath(assets.xml)` `loadxmlbypath(properties.xml)` `loadxmlbypath(templates.xml)` `lstack_28` `lysannschlegel/rdaexplorer` `maindata\file.db` `mods/` `param_1+0x28` `r11d` `rdafilesystem.cs` `rdafilesystem.fromfiledatabase(database)` `rdafilesystem.merge` `src\islandeditor.core\games\gamearchiveset.cs` `src\islandeditor.formats\archive\gamefilechecksum.cs` `src\islandeditor.formats\archive\gamefiledatabase.cs` `src\islandeditor.formats\archive\rdadirectory.cs` `src\islandeditor.formats\archive\rdafilesystem.cs` `src\islandeditor.formats\archive\rdafilesystemreader.cs` `src\islandeditor.sequence\gamearchivefiles.cs` `std::wstring` `stringcomparer.ordinalignorecase` `sub_1400e0db0` `tools\filedbdiff\filedb_path_lookup.py` `vfs+0x28` `xforce/anno1800-mod-loader` |
| ENGINE-RUNTIME-CHAIN.md | notation / path-spelling variants or old doc links of facts carried in §1–§10 (renamed docs → new names) | `.a7m\\|rd3d.data` `config/engine/ambientsettings/local/` `crenderinterface::processsessioncreate` `dx12texture` `epilepsy` `intro` `isgn` `islandsceneloader.cs:164,497-502` `osgn` `psv0` `sceneloading` `textlanguage` |
| ENGINE-SEQUENCE-CONFIG.md | notation / path-spelling variants or old doc links of facts carried in §1–§10 (renamed docs → new names) | `%temp%\opencode\annore\ghproj_cfg` `data/config/engine/enginesettings/extended.xml` `std::wstring` |
| ENGINE-SEQUENCE-ISLANDS.md | notation / path-spelling variants or old doc links of facts carried in §1–§10 (renamed docs → new names) | `"vegetationpropsetname"` `0x140xxxxxx` `0x141c4b566/674/7f3` `<path>\\|rd3d.data` `cisland` `cisland+0x10` `crenderinterface::processcommands` `crenderinterface::processsessioncreate` `crenderinterface::processsessioncreateisland` `crenderinterface::processsessioncreateterrain` `docs/anno1800/engine/engine-vegetation.md` `fun_141d0ed00` `fun_141d193b0/fun_141d19620/fun_141d19b80` `fun_141dbf970` `rd3d::csession::loadrd3ddata` `…\renderengine\common\session\session.cpp` `…\temp\opencode\annore\ghproj_isl` |
| ENGINE-SESSION-LOADER-JOB.md | notation / path-spelling variants or old doc links of facts carried in §1–§10 (renamed docs → new names) | `+0x30/+0x38/+0x40` `../readers/reader-command-stream.md` `0x14072dc00` `0x14072f620` `2*n+4` `begin(0x81)` `func_0x141c5a060` `manager+0x190` |
| ENGINE-STREAMING.md | notation / path-spelling variants or old doc links of facts carried in §1–§10 (renamed docs → new names) | `0x14007b620` `0x1468481f0` `0x3f333333` `0x5200580` `0xffffff00` `'d'` `'m'` `'r'` `0x141dd5980` `<materials>` `agents.md` `cache+0x24` `corpus\named.c` `docs/anno1800/island/island-pages.md` `fun_14004f460(puvar1,"cterrainmeshclustertree",0x17)` `fun_141cd8a30` `fun_141ddbe80` `fun_141ddcbe0` `fun_141ddced0` `fun_141e14700` `fun_141e91ed0` `fun_144287460` `fun_144287560` `fun_144288360` `gritmap` `l"/normalmaps/"` `l"/tintmaps/"` `meshfilename` `obj+0xd8` `param_3+0x1c/+0x20/+0x24` `payload-4` `payload-8` `renderer.c` `size*size` `slushmap` `tools\annore\*` |
| ENGINE-TERRAIN-MESSAGE-MAP.md | notation variants of the §5.4 slot map (stack slots, param_N names, checklist wording) | `0x1402886a7` `0x141c4c148` `&0x20` `(uint)param_2` `*ptr` `*slot1` `*slot2` `*slot3` `+i*4` `0x1402886a7` `0x141eb9400` `0x141eb9650` `0x594…0x5b0` `0x598` `0x59c` `0x5a4` `0x5a8` `0x5ac` `0x87` `[ctx+0xa8]` `[rsp+0x20..0x40]` `[rsp+0x20]` `[rsp+0x40]` `begin(0x8f)` `cmessagequeue::begin` `cvtsi2ss` `docs/process/anno1800-anno117-re-methodology.md` `drainrendermessagequeue` `f[0]` `f[0]→node+0x28` `f[1]` `f[1]→node+0x2a` `f[2]→node+0x40` `minss/maxss` `next_pow2(param_2)` `node+0x18+0x10` `node+0x18+0x28` `node+0x28` `node+0x28/+0x2a` `node+0x2a` `param_2>>0x20` `param_2…param_9` `param_4/param_5` `param_5/7` `param_6` `param_6/param_7` `param_7` `param_8` `param_9` `plvar4[4]` `recycleterrainbakeslice()` `strings.tsv` `unk_14520d840` |
| ISLAND-PIPELINE-MASTER.md | notation / path-spelling variants or old doc links of facts carried in §1–§10 (renamed docs → new names) | `0x14009982c` `0..0x152` `boxmax` `boxmin` `cterrainisland+0xa4` `decoded-islands-study.md` `deltas` `docs/anno1800/readers/reader-command-stream.md` `docs/anno1800/readers/reader-tmc-direction.md` `engine-graphics-settings.md` `islandpositiontows` `level+0x20` `mulss` `normalws.xyz` `positionos.xyz` `reader-container-and-tint.md` `reader-cttpage.md` `reader-gamedata.md` `reader-node-tree.md` `reader-tmc-mesh.md` `sessionobjectid` `subss` `tangentws.xyz` `terrain-vertex-transform.md` `vtable+0x38` `vtable+0x40` `wchar_t[260]` |
| ISLAND-READER-CHAIN.md | notation / path-spelling variants or old doc links of facts carried in §1–§10 (renamed docs → new names) | `terrain.fxh:735-745` `(end-begin)/0x60` `0x1411763e0` `0x141dd00d0` `0x141ddcf40` `boxmax` `boxmin` `cterrainisland+0xa4` `docs/anno1800/readers/reader-rd3d-header.md` `docs/anno1800/readers/reader-tmc-mesh.md` `level+0x20` `positionos.y` `rd3d::crenderinterface::processsessioncreateemptyisland` `rd3d::crenderinterface::processsessioncreateterrain` `terrain.fxh:735-745` |
| STREAMING.md | notation / path-spelling variants or old doc links of facts carried in §1–§10 (renamed docs → new names) | `</assetlist>` `byte[]` `data\config\export\main\asset\assets.xml` `dx12texture` `dx12upload` |
| SEQUENCE-FIRST.md | water/DDS/shader carry-over details owned by water/ANNO1800-WATER.md, 05, 06; doc-path spellings | `0.01` `0.27` `0.85` `water_ocean.fx:366` `water_ocean.fx:454` `water_ocean.fx:517` `aksoundengine64.dll` `cskyrendertarget` `cwatercolordeep` `docs/anno1800/audit/hardcode-audit-tables.md` `docs/anno1800/audit/hardcode-audit.md` `docs/anno1800/audit/predefined-values.md` `docs/anno1800/island/content-layers.md` `docs/anno1800/island/streaming.md` `dwfourcc` `getmaterialcoverage` `getwaterfakelightingcolor` `maindata\file.db` `native-islands\…\decoded` `predefs` `sampleskyreflection` `src/**.cs` `water_ocean.fx:366` `water_ocean.fx:454` `water_ocean.fx:517` `…bicubic` |
| READER-COMMAND-STREAM.md | notation / path-spelling variants or old doc links of facts carried in §1–§10 (renamed docs → new names) | `0x1402886cd` `0x1402886e0` `0x141c4b624` `0x141c4b651` `0x159a52000` `0x159d850c0` `0x19d850c0` `(*(manager+0x70))[0]` `(*(manager+0x70))[uvar3]` `(+0x110)/(+0x128)` `(+0x178)[c]` `(+0x70)[slot]` `(+0x88)[i]` `+0x58/+0x60/+0x68` `+0x88[slot]` `+0xf8[slot]` `0..0x152` `0x1402886cd` `0x1402886e0` `0x141c36620+` `0x141c4b624` `0x141c4b651` `0x141c5c530` `0x159a52000..0x159d850c0` `0x19a52000..0x19d850c0` `agents.md` `buf[cursor]` `count++` `fun_1400962f0(idmgr)` `fun_141c36230` `fun_141c434e0` `fun_141c44880(dat_1462d6d58,9)` `getfunctioncontaining` `param_1[2]` `param_1[8]` `param_4!=0` `rd3d::cmessagequeue::resize(size)` `rd3d::crenderinterface::processsessioncreateterrain` `renderengine/common/messagequeue.cpp` `sessionobjectid` |
| FILEIO-TRACE.md | first-80-path timing column, per-file path spellings and parser tooling; listing lives in load_capture.first_touch.txt, totals in §9.2 | `0.000` `0.002` `0.005` `0.006` `0.007` `0.008` `0.010` `0.011` `0.012` `0.013` `0.014` `0.015` `0.024` `0.028` `0.029` `0.031` `0.036` `0.049` `0.430` `0.987` `0.989` `0.993` `1.135` `1.139` `1.140` `1.425` `1.426` `1.428` `1.429` `1.430` `1.431` `1.74` `1.846` `50.03` `11000` `1178378544` `12184` `12456` `1552384` `%temp%\opencode\annore\load_capture.first_touch.txt` `*.fc` `*.pdb` `*.rdm` `<inst>` `bin\win64\anno1800.exe` `c:\users\vadim\appdata\local\temp\opencode\annore\load_capture.csv` `cols[-1]` `csv.reader` `data19.rda` `data21.rda` `data24.rda` `data25.rda` `data27.rda` `data29.rda` `data5.rda` `data\...\*.dds` `data\graphics\effects\water\caustics_1.dds` `data\shaders\cache\` `data\shaders\fx\*.fx` `dbghelp.dll` `dcstart` `de_de0.rda` `en_us0.rda` `fr_fr0.rda` `maindata\checksum.db` `maindata\data33.rda` `maindata\file.db` `savegames\…\*.save` `symsrv.dll` `test-path` `tracerpt` `uniqueprocesskey` |
| SCENE-CAPTURE-2026-11-12.md | notation / path-spelling variants or old doc links of facts carried in §1–§10 (renamed docs → new names) | `,6:n0` `bytespercell` `grids[].bytespercell` `islandgeometryaudit` `maximum` `questids` `r8_unorm` `raw.*` `sequencedata` `watercolorargb` `waterfalls.resolved` `waterfalls.visual` |
| TERRAIN-STREAM-2026-11-15.md | GiB restatements of the byte numbers in §8, stage names, viewer class/flag names | `0.53` `0.56` `1.19` `12.72` `13.65` `3.49` `3.52` `3.83` `3.89` `4.36` `4.85` `5.29` `5.50` `--dump-props` `_nodebounds` `checkfeaturesupport` `checkfeaturesupport1` `compare-object` `docs/anno1800/engine/engine-render-contract.md` `docs/audit/engine-performance-2026-11-13.md` `docs/audit/perf-baseline-2026-11-14.md` `float[]` `heightagreementreport` `init.start` `int.maxvalue` `island_frame_bench` `privatememorysize64` `rendering/clusters/**` `s.vertices/indices` `src/islandeditor.viewer/terrain/terrain.cs` `terrain.build()` `terrain.colorize` `terrain.heightsources` `terrain.meshpages` `terrainheightpages.synthesizeall()` `terrainmesh.min/max` `workingset64` |

Tokens with a pipe (table-unsafe), same reasons: `(?i)\b(w)?h(o|0)re(s|z)?\b\r\n(?i)` (blacklist bytes at data16 568,314,216 — §1.4), `.a7m\|rd3d.data`, `<path>\|rd3d.data` (log/escaped spellings of `<path>|rd3d.data`, §3.3).

(?i)` (blacklist bytes at data16 568,314,216 — §1.4), `.a7m\|rd3d.data`, `<path>\|rd3d.data` (log/escaped spellings of `<path>|rd3d.data`, §3.3).

---

## Z. Proposed ledger rows

| item | state | evidence | owner |
|---|---|---|---|
| render command stream decoded (queue, drain, 339 opcodes) | have | §4–§5 | DS |
| `0x8f` producer | missing (NOT FOUND) | §5.4 | DS |
| engine page residency rule (80 MiB, LOD-aware LRU, 3 in flight, 1 `.ctt`/2 ticks) in the viewer | missing (viewer uses nearest-first) | §7.3, §8 | VW |
| mesh page as viewer streaming unit (Stage 2) | missing | §8 | VW |
| mod overlay in the viewer VFS | missing | §1.4 | VW |
| config order after `enginesettings` | missing (OPEN) | §2 | DS |