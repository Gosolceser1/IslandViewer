# Anno 1800 — containers: `file.db`, RDA archives, FileDB documents, maindata map

Game: 1800        Topic: containers
Status: current
Last verified: 2026-11-25 (newest source: `readers/ANNO1800-MAINDATA-MAP-2026-11-24.md`, last edit 2026-11-25)
Supersedes: anno1800/archive/testings/AGENT-ARCHIVE.md, anno1800/archive/testings/FILEDBREADER-SCHEMAS.md,        Superseded by: -
  anno1800/ARCHIVE-PATH-CANDIDATES.md, anno1800/audit/ARCHIVE-SCAN-2026-11-07.md,
  anno1800/audit/MODLOADER-SIGNATURES-2026-11-07.md, anno1800/audit/SESSION-MAP-ARCHIVES-2026-11-07.md,
  anno1800/audit/VERIFY-ARCHIVE-SCAN-2026-11-07.md, anno1800/engine/ARCHIVE-ORDER.md,
  anno1800/engine/ENGINE-ARCHIVE-OVERRIDE.md, anno1800/engine/ENGINE-ARCHIVE.md, anno1800/engine/ENGINE-FILE-RULES.md,
  anno1800/engine/ENGINE-SEQUENCE-ARCHIVES.md, anno1800/readers/ANNO1800-ENGINE-FILE-LOADERS-2026-11-24.md,
  anno1800/readers/ANNO1800-MAINDATA-MAP-2026-11-24.md, anno1800/readers/FORMAT-INVENTORY.md,
  anno1800/readers/READER-EXE-TOOLS.md, anno1800/readers/READER-FILEDB.md, anno1800/readers/READER-INVENTORY.md,
  anno1800/reference/testings/APPDATA-FINDINGS.md
Primary elsewhere: `readers/ENGINE-READERS-CATALOG.md` §1 (FileDB primitives), §1a (dialect-A record stream and
  name table), §1b (name-table reader `0x14009bf10`), §2 (RDA header), §2a (member table), §3a (file.db chain),
  §8 (root `gamedata.data` opener `0x14072f230`), §9/§9.1/§9.2/§9.3 (dialect B);
  `readers/MAINDATA-CENSUS-2026-11-27.md` (every shipped family: files, MiB, dialect, engine reader).
  This document links those sections and does not repeat their tables.
Ledger rows: none yet — proposed rows in §Z

Everything here is Anno 1800 (`Bin\Win64\Anno1800.exe`, 430,808,600 bytes, image base `0x140000000`, entry
`0x159a40020`, sha256 in the catalogue header). Labels: **CONFIRMED** = address + instruction, or data counts,
ideally two methods; **INFERRED**; **OPEN**; **NOT FOUND**. Labels were not upgraded while merging.

## 0. Section map

| old doc § | new § |
|---|---|
| ENGINE-ARCHIVE §1 (rda), §4 (compression), §5 (our reader matches) | §2.1–§2.5 |
| ENGINE-ARCHIVE §2 (FileDB V1/V2), §3 (`.a7t` is RDA), §6 (open) | §5, §7, §O |
| AGENT-ARCHIVE A.1–A.6 (rda reader, header, descriptor, entry, decompression, `.a7t`) | §2.1–§2.5, §7.2 |
| AGENT-ARCHIVE B (no rda writer) | §2.6 |
| AGENT-ARCHIVE C.0–C.6 (FileDB entry points, V1, traversal, footers, V2 body, writers) | §5 |
| AGENT-ARCHIVE D (compression table), E (bottom line), UNKNOWN 1–8 | §2.4, §5.8, §O |
| ARCHIVE-PATH-CANDIDATES §1–§2 (method, sections) | §2.7 |
| ARCHIVE-PATH-CANDIDATES §3–§6 (string refs, call edges, stream class + vtable, candidates, rejected) | §2.7 |
| ARCHIVE-PATH-CANDIDATES §7 (answer), §8 (not established) | §2.7, §C, §O |
| ENGINE-SEQUENCE-ARCHIVES §0 (short answer) | §3.1 |
| ENGINE-SEQUENCE-ARCHIVES §1 (callers of mount), §1.3 (the 38-archive loop) | §3.3 |
| ENGINE-SEQUENCE-ARCHIVES §2 (0x38 entry, trie) | §3.4 |
| ENGINE-SEQUENCE-ARCHIVES §3 (VFS_*), §4 (read path, flags, zlib, XOR) | §3.5–§3.6 |
| ENGINE-SEQUENCE-ARCHIVES §5 (resident buffers) | §3.7 |
| ENGINE-SEQUENCE-ARCHIVES §6 (step table, chain), §7 (file.db side), §8 (not found), §9 (consequences) | §3.8, §3.2, §O, §3.9 |
| READER-FILEDB §0 (summary), §1.1–§1.8 (FileDB v3 format, footer, dictionaries, node stream, byte walk, interning, `.a7m` not a doc) | §3.2, §5 |
| READER-FILEDB §2 (BBDom consistent) | §5.9 |
| READER-FILEDB §3 (pseudo-XML grammar), §3.6 (code changes) | §11.1 (cross-subsystem, group 02/03) |
| READER-FILEDB §4 (address index), §5 (verification), §6 (UNKNOWN 1–11) | §12, §5.9, §O |
| ENGINE-ARCHIVE-OVERRIDE §1–§3 | §4 |
| ARCHIVE-ORDER (boot chain, file.db figures, latest-audit, archive-audit, commands, island origins) | §3.1, §4 |
| ENGINE-FILE-RULES §1–§6 (one rule, file classes, field → file, material-set trap, proof table) | §8.4 |
| MODLOADER-SIGNATURES (signatures, read path, CFile, trace flag, comparison, block decode) | §3.5, §3.6, §3.10 |
| SESSION-MAP-ARCHIVES §1–§9 | §7 |
| ARCHIVE-SCAN (headline, `.sp`, four families, `(none)`, members, island folders, managers, binary siblings, limits) | §8.2, §7.1 |
| VERIFY-ARCHIVE-SCAN §1–§4, resolution | §8.3 |
| VERIFY-ARCHIVE-SCAN §5 (prop tasks), §6 (gates) | §11.7 |
| FORMAT-INVENTORY (extension table) | §8.1 (summary; rows kept in the linked file, §N) |
| FORMAT-INVENTORY imageinfos.dat | §8.5 |
| FORMAT-INVENTORY verification `--verify-all` | §8.1 |
| READER-INVENTORY §1–§5 (provenance, formats needed, not read, gaps, docs) | §8.6 |
| READER-EXE-TOOLS §1–§3 | §10 |
| MAINDATA-MAP Level 1–3 | §1, §8.1 |
| MAINDATA-MAP Level 4 / 4b (text census, `.ifo`/`.fc` readers) | §11.2 |
| MAINDATA-MAP Level 5 (`.a7t` contents) | §7.3 |
| MAINDATA-MAP Level 6 (`--read-all`) | §9.4 |
| MAINDATA-MAP Level 7 (`--load`, field types, implicit loads, name rules, terrain pages, PHX, data→exe index, island roots, walls) | §9.5–§9.9, §11 |
| ENGINE-FILE-LOADERS (method, no registry, table, ours vs engine, open) | §9.1–§9.3 |
| FILEDBREADER-SCHEMAS (ctt/tmc/rd3d/gamedata schemas, two height maps) | §11.4 |
| APPDATA-FINDINGS (sweep, editor settings, cached `rd3d.xml`) | §11.5 |
| `readers/READER-CONTAINER-AND-TINT.md` §1–§6 (`.a7m` container: function map, header, blocks, entry, fetch, inflate, nesting) | §2.8 (tint §7 → `ANNO1800-10` §7.1; DDS/DXGI table §7.4 → `ANNO1800-05` §2.4) |

---

## 1. The install: `maindata`, level by level

**CONFIRMED (data, 2026-11-24, our archive reader `SequenceCore --archive-files/--archive/--find` over
`C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\maindata`).**

| entry | role | our reader |
|---|---|---|
| `file.db` | the archive index: 442,067 live records; 5,278 small files resident inside it | `Formats/Archive/GameFileDatabase.cs` |
| `data0..data33.rda` (34) | content archives | `Formats/Archive/RdaArchive.cs`, `RdaFileSystem.cs` |
| `de_de0`, `en_us0`, `fr_fr0`, `ru_ru0` `.rda` | per-language voice audio | same |
| `checksum.db` | install checksums (verifies `file.db`, MD5) | not game content |
| `benchmark.rda` (named by the boot, §3.3) | benchmark archive | — |

Per-archive content (files, GB, top types, top folders) — the generated per-archive inventory, kept compact:

| archive | files | GB | top types | top folder |
|---|---:|---:|---|---|
| data0 | 5640 | 0.21 | .py 2187, .pyc 2151, .json 507, .txt 160, .dectest 143 | data/script/lib (4630); data/script/pydevd (191); data/config/engine (89) |
| en_us0 | 17723 | 1.06 | .wem 17715, .bnk 2 | data/sound/generatedsoundbanks |
| de_de0 | 17735 | 1.1 | .wem 17724, .bnk 2 | same |
| fr_fr0 | 17701 | 1.02 | .wem 17690 | same |
| ru_ru0 | 17693 | 0.98 | .wem 17682 | same |
| data1 | 57000 | 8.57 | .fxo 56832, .fx 89, .fxh 67, .fxb 12 | data/shaders/cache |
| data2 | 42008 | 2.06 | .dds 35622, (none) 6374, .png 11 | data/ui/2kimages (35536); data/ui/studio (6415); data/ui/credits |
| data3 | 65 | 8.47 | .bk2 59, .bik 6 | data/ui/video |
| data4 | 32 | 0.04 | .ttf 15, .txt 12, .ttc 5 | data/fonts, data/blacklists |
| data5 | 213 | 0.02 | .a7t 71, .a7te 71, .a7tinfo 71 | data/sessions/maps |
| data6 | 83487 | 8.5 | .dds 39152, .ctt 29421, .tmc 14157, .png 396, .a7m 132 | data/sessions/islands |
| data7 | 859 | 0.14 | .dds 446, .ctt 260, .tmc 144, .png 3, .a7m 1 | data/sessions/_benchmark |
| data8 | 34177 | 10.8 | .dds 13749, .rdm 8307, .ifo 3897, .cfg 3024, .bfg 2972 | data/graphics/buildings (16166); units (4267); props (4116) |
| data9 | 391 | 0.84 | .wem 180, .json 54, .xml 54, .txt 52, .bnk 51 | data/sound/generatedsoundbanks |
| data10 | 3536 | 0.47 | (none) 1301, .dds 522, .xml 335, .cfg 286, .bfg 272 | data/ui/studio (1617); buildings (608); data/dm/graphics (585) |
| data11 | 12255 | 2.37 | .dds 4801, .ctt 2657, .tmc 1714, (none) 1370, .rdm 645 | data/dlc01/sessions (8483); ui/studio (1582); dlc01/graphics (886) |
| data12 | 7323 | 2.22 | .dds 2022, .xml 1159, (none) 1126, .cfg 717, .bfg 650 | ui/studio (2249); buildings (2118); dlc02/graphics (1161) |
| data13 | 22658 | 5.76 | .dds 8847, .ctt 4803, .tmc 2202, (none) 1742, .rdm 1421 | dlc03/sessions (12885); dlc03/graphics (5733); ui/studio (2063) |
| data14 | 4457 | 0.99 | (none) 1742, .dds 991, .rdm 384, .cfg 316, .ifo 313 | ui/studio (1743); buildings (904); ui/2kimages (560) |
| data15 | 4249 | 0.95 | (none) 1661, .dds 966, .rdm 448, .ifo 302, .cfg 293 | ui/studio (1665); buildings (918); dlc05/graphics (895) |
| data16 | 27478 | 6.29 | .dds 10427, .ctt 4496, .rdm 3026, .tmc 2501, .ifo 1835 | dlc06/graphics (11582); dlc06/sessions (11315); sessions/islands (1602) |
| data17 | 3581 | 1.47 | .dds 1014, .rdm 969, (none) 447, .ifo 321, .cfg 201 | dlc07/graphics (957); cdlc04/graphics (915); ui/studio (447) |
| data18 | 19611 | 1.99 | .dds 16717, .rdm 676, (none) 465, .cfg 369, .bfg 367 | buildings (6381); dlc06/graphics (2490); dlc08/graphics (1739) |
| data19 | 20451 | 1.98 | .dds 14864, (none) 3775, .rdm 756, .bfg 257, .ifo 247 | ui/2kimages (14129); ui/studio (3789); dlc09/graphics (2130) |
| data20 | 1876 | 0.51 | .rdm 727, .dds 594, .ifo 171, .cfg 165, .bfg 163 | cdlc05/graphics (1685); ui/2kimages (111); dlc09/graphics (54) |
| data21 | 16644 | 2.89 | .dds 4265, (none) 3980, .brp 2774, .rdm 1720, .ctt 905 | ui/studio (3989); eoy21/sessions (2368); cdlc06/graphics (2342) |
| data22 | 16115 | 1.89 | .bfg 6657, .dds 2970, .brp 2735, .ctt 997, .tmc 594 | dlc10/scenario02 (3364); buildings (2580); dlc06/graphics (1820) |
| data23 | 1073 | 0.38 | .dds 411, .rdm 340, .ifo 79, .bfg 55, .cfg 55 | cdlc08/graphics (830); ui/2kimages (216); config/gui (13) |
| data24 | 33071 | 5.42 | .ctt 11208, .dds 6703, .bfg 5566, .tmc 5350, (none) 2220 | sessions/islands (11823); dlc11/scenario03 (7487); ui/studio (2229) |
| data25 | 34072 | 5.73 | .dds 14901, .ctt 7392, (none) 5344, .tmc 3404, .rdm 1097 | dlc12/sessions (19434); ui/studio (5350); dlc12/graphics (3854) |
| data26 | 861 | 0.71 | .dds 427, .rdm 173, .ifo 61, .bfg 45, .cfg 45 | cdlc10/graphics (689); ui/2kimages (117) |
| data27 | 6831 | 1.5 | (none) 3218, .dds 1414, .ctt 505, .rdm 365, .cfg 244 | ui/studio (3226); cdlc09/graphics (1163); sessions/islands (766) |
| data28 | 981 | 0.77 | .dds 555, .rdm 177, .ifo 59, .bfg 52, .cfg 52 | cdlc11/graphics (744); ui/2kimages (192) |
| data29 | 2204 | 0.8 | .dds 948, .rdm 451, .ifo 175, .bfg 148, .cfg 147 | cdlc12/graphics (1949); ui/2kimages (190) |
| data30 | 1504 | 0.87 | .dds 1053, .rdm 225, .ifo 52, .bfg 43, .cfg 43 | cdlc13/graphics (1357); ui/2kimages (123) |
| data31 | 1473 | 0.92 | .dds 886, .rdm 342, .ifo 63, .bfg 62, .cfg 62 | cdlc14/graphics (1260); ui/2kimages (139) |
| data32 | 1612 | 0.92 | .dds 698, .rdm 473, .ifo 128, .prp 73, .brp 72 | cdlc15/graphics (1450); ui/2kimages (123) |
| data33 | 1793 | 0.92 | .dds 672, .rdm 511, .ifo 175, .bfg 93, .cfg 93 | cdlc16/graphics (1538); ui/2kimages (216) |

Population totals (**CONFIRMED, data**): 442,067 live files = 436,789 in the 38 `.rda` + 5,278 resident in
`file.db`; uncompressed record bytes 80,587,678,611 (75.1 GiB); the 38 `.rda` occupy 100,006,387,261 B on disk;
`file.db` is 589,185,296 B; 117 distinct extensions. Every family with its dialect and engine reader:
`readers/MAINDATA-CENSUS-2026-11-27.md` (primary).

---

## 2. The RDA archive (`Resource File V2.2`)

Primary: catalogue §2 (header reader, three magic sites, database initialiser) and §2a (0x230-byte member table,
content-based nested detection). This section adds what the catalogue does not hold.

### 2.1 Reader functions

Six of the seven rows are readers; the seventh (`FUN_14007fd40`) is the writer, resolved in §2.1a. Every
instruction quoted below was re-read in `Anno1800.exe.bndb` on 2026-11-29 (evidence §2).

| function | role | evidence | label |
|---|---|---|---|
| `Rda_ReadHeader` `0x140076d80` | reads the 0x318 = 792-byte header into `+0x98`, compares with `"Resource File V2.2"` (`0x145050360`) through `FUN_14004e8b0`, then cursor `+0x400 = *(u64*)(header+0x310)` (object field `+0x3a8`) | catalogue §2; `0x140076d95..0x140076e09` re-read from bytes (§2.7) | CONFIRMED |
| `Rda_NextBlock` `0x140076ea0` | walks 32-byte block descriptors; terminates when cursor == stream size | `0x140076ee2 mov r8d,0x20` / `0x140076eeb call [rax+0x18]` (§2.7) | CONFIRMED |
| `Rda_LoadBlock` `0x140076f80` | seeks to `tell() - 0x20 - csize` (`-0x10` more if block flags & 4), reads, then optional XOR / zlib | vtable slots `+0x28` tell, `+0x20` seek, `+0x18` read | CONFIRMED (layout verified on `data0.rda`) |
| `CArchive_ReadDirectory` `0x14007e480` | 0x230-byte entry records, nested-RDA recursion at `0x14007e8fb`, `PathTrie_Insert` per record | catalogue §2a | CONFIRMED |
| `CArchive_Mount` `0x14007f5f0` / `CArchive_MountEx` `0x14007f870` | lazy "mount if unknown" / read one entry (§3.3, §3.6) | decompiles | CONFIRMED |
| `CFileIO_Open` `0x1400757a0` → `FUN_14007ee90` → `FUN_1400758d0` → `FUN_14007c430` | open a member; `FUN_14007c430(path, flags)` is the raw `CreateFileW`-style open (`DAT_144ec94f0`), optionally file-mapped | decompiles | CONFIRMED path; none of these decompress |
| `FUN_14007fd40` `0x14007fd40` | **the RDA save arm, not an open path**: builds a stream (`FUN_140076290`), opens via `FUN_14007ee90`, and when the target is new/empty memsets 0x318 + `sprintf_s(header, 0x104, "%s", "Resource File V2.2")` + writes 0x318; then appends one block (entry via `FUN_140076a10`, 0x20 descriptor from `+0x3c0`), patches the previous `next`, and terminates the chain at EOF | `0x140080124 lea r9,[rel 0x145050360]` / `0x14008013b call sprintf_s` / `0x140080152 call [rax+0x10]` (write) / `0x140080247 call [rax+0x10]` (0x20 descriptor); caller logs `"WRITE (R): '"` — §2.1a | CONFIRMED (writer) |

The magic `"Resource File"` occurs **once** in the 430 MB image: file offset `0x504F960` = VA `0x145050360` (the
`.rdata` RVA differs from its file offset by `0xA00`). `"Resource File V3"` and `"Resource File V2.0"` occur
**nowhere** (full-file byte scan). This build reads V2.2 only. **CONFIRMED (exhaustive byte scan).**

### 2.1a The write arm — the row that was OPEN, resolved 2026-11-29 in `Anno1800.exe.bndb`

Three older readings of `FUN_14007fd40` disagreed (header writer / open path / located but unread). Read at
instruction level it is the **save arm of the same stream class**, and the caller proves the direction before
any inference: `FUN_14007f3e0` logs `u"WRITE (R): '"` and then calls it (`0x14007f551`). The chain:

| step | function | evidence (address + instruction) | effect |
|---|---|---|---|
| construct | `FUN_140076290` | `0x14007ff01 call sub_140076290` | the archive stream object (vtable `0x145050388`, §2.7) |
| open target | `FUN_14007ee90` | `0x14007ff98 call sub_14007ee90`; `0x14007ffa5 test dword [rbp+0x8],0x10000000` — when that bit is set the function returns 0 **before** writing | open the path for output (the write branch is the `else`) |
| new header | `FUN_14007fd40` | `0x14008013b call sub_14004bc80` (`sprintf_s`), args `rcx`=header buffer, `edx=0x104`, `r8d`=`"%s"` `0x14504e2f0`, `r9d`=`"Resource File V2.2"` `0x145050360` (`0x140080124 lea r9`) | stones the version string into a zeroed 0x318 header |
| write header | `FUN_14007fd40` | `0x140080144 mov r8d,0x318` / `0x140080152 call [rax+0x10]` | writes 0x318 bytes through the vtable write slot |
| block init | `FUN_1400766e0` | `0x1400766fb mov [rcx+0x3c0],r8d` (flags) / `0x140076702 mov [rcx+0x3c4],1` (entryCount = **1**) / `0x14007670c`+`0x140076717` csize = usize = `0x230` / `0x140076779 mov ecx,0x230` (one entry record) | one-entry block: descriptor fields live in the object at `+0x3c0`, exactly the reader's layout |
| entry record | `FUN_140076a10` | `0x140076a6c call sub_140077f20` (`swprintf_s(entry, 0x104, L"%ls", path)`) / `0x140076a97 call sub_140080e20` then `0x140076aa3 mov [rcx+0x220],rax` / `0x140076b04 mov [rax+0x208],rcx` / `0x140076b12 mov [rax+0x210],rbp` / `0x140076b20 mov [rax+0x218],rbp` | fills path, mtime (`+0x220`), offset (`+0x208`), csize (`+0x210`), usize (`+0x218`) |
| payload | `FUN_140076a10` | `0x140076ccd call sub_140166360` (deflate) / `0x140076d21 call sub_14006ba30` (XOR, seed `0x71c71c71`) / `0x140076c29`, `0x140076d3d` `call [rax+0x10]` | optional zlib/XOR then write the member bytes |
| descriptor | `FUN_14007fd40` | `0x14008021d call [rax+0x10]` (8 B) / `0x14008022f`+`0x140080247 call [rax+0x10]` (0x20 B) / `0x140080296 call [rax+0x10]` (8 B) | patches the previous `next`, writes the 0x20 descriptor, then writes its own `next` = EOF |

Write slot: vtable `+0x10` → `0x140074950` → `0x140074960`, which calls `WriteFile` on the handle at `+0x58`
(`0x5e51516`) and logs `u"Error writing to %ls"`. That is the read slot `+0x18`'s counterpart, not a probe.

**Flag mapping.** The writer splits its `arg5` word into `+0x48` (high 16 bits) and `+0x4c` (low 16)
(`0x14007ff86 and eax,0xffff0000` / `0x14007ff91 mov [rbp+0xc],eax`), which is exactly the pair
`CFileIO_Open` sets. Two bits reach the block descriptor: **`0x800000` (bit 23) → zlib** (`sub_14007fd40`
ors block bit 0) and **`0x400000` (bit 22) → XOR** (`arg5 >> 0x15 & 2` is block bit 1). **`0x10000000`
(bit 28)** makes the save return 0 before writing (`0x14007ffa5`). The remaining open-mode bits are consumed
by `FUN_14007ee90`, not by the format.

Consequences (both corrected in place below):

- **§2.6 "no RDA writer" is false as written.** The exe ships a complete *single-block* writer. What it does
  not ship is the *multi-entry* packer: `FUN_1400766e0` hard-codes `entryCount = 1`, while retail blocks hold
  up to 4,848 entries, so retail packing stays external (RdaConsole / SDK tooling).
- **The third magic reference is a write, not a read.** `0x140080124` loads the literal as the `%s`
  argument of the header stamp; only `0x140076df8` (compare) and `0x14007e8fb` (`strncmp`) are reads.
- Reachability: `FUN_14007f3e0` has **138** callers (BN `bn_function_callers`), among them
  `sub_14009c9a0`, the `CInOutBinary::WriteToFile`-shaped blob writer (it opens with `0x14007ee90` and
  writes with `0x5e51516` before the dispatcher). The capability is live plumbing, not dead code.
- **Does the game use it?** Measured on the install on 2026-11-29 (§O): the game has run (it wrote
  `data\sysinfo.txt` on 11-28) and **no `.rda` has changed since the install date 2026-11-08 10:47:24**;
  `mods\` is empty and `logs\` holds two empty files. The shipping game does not write `.rda` in this
  installation — the writer is SDK/tool plumbing here, not a runtime feature.

### 2.2 Header (792 = 0x318 bytes) — verified on `data0.rda` (228,816,703 B)

```
+0x000  char[0x104]  version string, NUL padded -> "Resource File V2.2"
+0x104  ...          reserved, not a field: 0x104 is the version string's capacity (the writer's
                     sprintf_s bound, §2.1a) and the writer memsets the whole 0x318 and stores nothing
                     but the version and +0x310. Zero in all 38 shipped .rda.
+0x310  u64          offset of the FIRST block descriptor
```

`data0.rda[0x310] = 0x09155E5F`, and `data0.rda[0x9155E5F]` is a valid descriptor. On the island bundle
`packages/colony01_d_06/…/colony01_d_06.a7m` (75,399 B): `+0x310` = 15403 (read as a qword, `MOV RAX,[RDI+0x3a8]`),
then a zlib stream at `+0x318`; the block header at 15,403 is `flags=1 (compressed), count=1, compressedSize=44,
uncompressedSize=560 (= 1 × 560), next=75367`. **CONFIRMED (bytes).**

### 2.3 Block descriptor (32 bytes) and the chain

```
+0x00 u32 flags             bit0 = zlib, bit1 = XOR-obfuscated, bit2 = resident block (16-byte
                            sub-header at descriptor-0x10, second payload behind it), bit3 =
                            tombstone (one entry whose offset/size/time are all zero — §2.3a)
+0x04 u32 entryCount        (entries of 0x230 bytes); bounded <= 10,000,000 (0x989680) by 0x140076f26
+0x08 u64 compressedSize    bounded <= 0xffffffff (0x140076f33)
+0x10 u64 uncompressedSize  bounded <= 0xffffffff (0x140076f3c)
+0x18 u64 nextDescriptorOffset   (== file size terminates the chain)
```

In-memory: `Rda_NextBlock` uses `+0x3c0` (flags) / `+0x3c4` (count) / `+0x3c8` (csize) / `+0x3d0` (usize) /
`+0x3d8` (next). **The block payload sits immediately before its descriptor.** `data0.rda` chain:

```
desc=0x09155E5F flags=0 count=294  csize=164640   usize=164640   next=0x094CAD96
desc=0x094CAD96 flags=0 count=498  csize=278880   usize=278880   next=0x0DA3771F
desc=0x0DA3771F flags=0 count=4848 csize=2714880  usize=2714880  next=0x0DA3773F (=EOF)
```

`294*0x230 = 164,640`, `498*0x230 = 278,880`, `4848*0x230 = 2,714,880` (5,640 entries in all). Block 2 data starts
at `0x0DA3771F - 0x296D00 = 0x0D79EA1F`; block 0 data at `0x09155E5F - 0x28320 = 0x0912DB3F` and holds the UTF-16
path table (`d\0a\0t\0a\0/\0c\0o\0n\0f\0i\0g\0…`). **CONFIRMED (bytes + the field uses in `0x140076ea0`).**
The block-flag space (zlib / XOR / resident / tombstone) is not the `file.db` entry-flag space of §3.6
(compressed / XOR / resident / deleted).

### 2.3a Block flags over the whole population, and what bits 2 and 3 are (2026-11-29)

Walk of all **38** shipped `maindata\*.rda` (header → descriptor chain → entry table; member payloads are not
read): **612,148 blocks, 1,147,414 entry records, 0 deviations**. Flag histogram: `0` = 5,163 blocks,
`4` = 4 blocks, `8` = 606,981 blocks.

- **bit 2 (`4`) = resident block.** The 4 blocks are in `data8.rda` (10,458 entries). The 16-byte sub-header
  sits at descriptor−0x10: `qword0` is both the distance back from the payload start and the byte count read
  (`0x1400770a3 sub rbp,[rdi]`, `0x1400770be mov r8,[rdi]`), `qword8` is the size. The second payload is at
  `payload_start − qword0` and the reader loads it into `+0x3f0` after the main table (`0x140077086`…`0x1400770c4`).
  `RdaDirectory` models it as `RdaResidentBuffer`/`MemoryResident`.
- **bit 3 (`8`) = tombstone.** Every bit-3 block holds exactly one entry whose `+0x208/+0x210/+0x218/+0x220`
  are all zero while the path is intact — a deleted-path record. `data10.rda` is the clean
  example: 51,889 records, 48,353 of them tombstones, leaving the **3,536** live files of §1. Of `data10`'s
  48,353 tombstones, **1** still names a path live in `data0..data9`; the other 48,352 name paths that no
  archive at or below `data9` holds. Bit 3 is `RdaBlockFlags.Deleted` in
  `RdaDirectory.cs:89-106`; the engine inserts the record into the path trie like any other, so the zero
  offset/size is what makes the deletion take effect at lookup.
- **bit 1 (`2`) XOR and bit 0 (`1`) zlib: not set on any of the 612,148 `.rda` blocks** — every entry table
  is stored raw. The reader's XOR/zlib branches are exercised on the `.a7m` bundles instead (§2.5).

### 2.4 Entry record (0x230 = 560 bytes)

```
+0x000  wchar[0x104]  path, UTF-16LE, NUL padded (260 chars)
+0x208  u64           data offset (relative to the archive part base)
+0x210  u64           compressed size
+0x218  u64           uncompressed size
+0x220  u64           modification time (unix seconds; e.g. 1526811513, 1563967118). The writer stores
                     the source file's stat() time here (`0x140076a97 call sub_140080e20` →
                     `0x140076aa3 mov [rcx+0x220],rax`), which proves the ordering.
+0x228  u32           reserved, always zero: the writer memsets the 0x230 record and stores only the
                     path, +0x208, +0x210, +0x218 and +0x220; the reader loads none of it. Zero in all
                     1,147,414 shipped records (38 archives).
+0x22c  u32           reserved, same evidence as +0x228.
```

Entry 0 of `data0.rda` = `data/config/engine/ambientsettings/global/anno_7.xml`, `+0x208 = 792 (0x318)`,
`+0x210 = +0x218 = 2106`, `+0x220 = 1526811513`. `CArchive_ReadDirectory` consumes exactly these:
`uStack_5b8 = base + *(entry+0x208)`, `uStack_5a8 = *(entry+0x218)`, `uStack_5b0 = *(entry+0x210)`,
`uStack_5a0 = *(entry+0x220)`. Nested archives: if `(blockFlags & 0xf) == 0` and `entry+0x208 != 0`, seek there,
read `0x104` bytes and compare with `"Resource File V2.2"` via `FUN_1443f7b00(auStack_148,…,0x104)` (`0x14007e8fb`),
then recurse. Two methods agree on 560 (decompile stride `uVar17 * 0x230`; `rda_a7m_parse.py` and C# `RdaArchive`
on shipped data). **CONFIRMED.**

### 2.5 Compression and obfuscation

| layer | algorithm | evidence | label |
|---|---|---|---|
| block (`flags & 1`) | zlib inflate | `Rda_LoadBlock` → `FUN_140093560` → `FUN_140166520` (0x1bf0-byte `z_stream`, `FUN_1401676c0` init, `FUN_140167a80` loop); strings `"bad zlib header"` `0x1452a2140`, `"zlib corrupt"` `0x1452a2160`, `"ZLib decompression Failed"` `0x144f66340` | CONFIRMED structure |
| entry (`file.db` Flags & 1) | zlib via `FUN_1400935e0` (§3.6): requires header `78 01`, 1 MiB input chunks (`0x100000`), output callback `FUN_140093a90` | decompile | CONFIRMED structure |
| block / entry Flags & 2 | in-place XOR of u16 words with MSVC `rand()` seeded `srand(0x71c71c71)` (= 1908874353) | `FUN_14006ba80`; `srand` `0x1443f7ad8`, `rand` `0x1443f7aac` = `state*0x343FD + 0x269EC3`, `(state >> 16) & 0x7FFF`, thread-local state | CONFIRMED code; 0 shipped records use it (§3.6) |
| block `flags & 4` | resident block: 16-byte sub-header at descriptor−0x10 `(delta, size)`, second payload at `payload_start − delta` | `0x140077086 lea rdi,[rbx+0x3e0]` / `0x140077099 call [rax+0x18]` (read 0x10) / `0x1400770a3 sub rbp,[rdi]` / `0x1400770c4 call [rax+0x18]` | CONFIRMED code; 4 blocks in `data8.rda` (§2.3a) |
| after load | block handed to `FUN_140091830` (0x70-byte object, vtable `PTR__guard_check_icall_145050ad8`, `FUN_144416a40`/`FUN_144416a90`) | call position only | INFERRED memory-stream wrapper |
| FileDB document itself | none — `file.db`, `.a7tinfo` stored raw; `gamedata.data` compression is the enclosing RDA entry | bytes | CONFIRMED |

**No LZ4, Oodle, Snappy or ZSTD** (`"snappy"` `0x144f65448` belongs to an unrelated third-party blob; `lz4`/`oodle`/
`zstd` return no defined string). The C# side matches: `src\IslandEditor.Formats\Archive\RdaDirectory.cs` uses the
magic, `HeaderSize = 792` and 32-byte descriptors with payload before descriptor; `RdaKeyStream.Apply` uses the
same seed, multiplier, increment, shift and mask (`length / 2` words, odd last byte untouched, restarts from the
seed per call); `RdaStoredBytes.Decode` decrypts then runs `ZLibStream` over the whole block with an exact-size check.
Chunked vs single-pass inflate yields the same bytes. **CONFIRMED (code comparison).**

### 2.6 The write arm exists; the multi-entry packer does not

**CONFIRMED (BN, 2026-11-29) — this replaces the former "no RDA writer in the exe".** The magic literal has
exactly three code references and one of them is a **write**: `0x140076df8` compares it (read),
`0x14007e8fb` `strncmp`s a nested probe (read), and `0x140080124` loads it as the `%s` argument of the
`sprintf_s` that stamps a fresh header (§2.1a). The exe therefore ships a complete **single-block** writer:
0x318 header, one 0x230 entry record, payload (optional zlib/XOR), 32-byte descriptor, and the `next`
chain patch. What it does **not** ship is the multi-entry packer: `FUN_1400766e0` hard-codes
`entryCount = 1` (`0x140076702 mov [rcx+0x3c4],1`), while retail blocks hold up to 4,848 entries, so retail
packing stays external (RdaConsole / SDK tooling). The rdsdk surface present: `rdsdk::CZipArchive::Save`
`0x145053038`, `rdsdk::CZipArchive::Open` `0x145053110`, `rdsdk::CZipArchive::ExtractFile` `0x145053170`, `rdsdk::CInOutBinary::WriteToFile` `0x145050e68`,
`rdsdk::CCryptUtils::SignResourceFile` `0x14504e0c0` (source `…\RDSdk\Collection\CryptUtils.cpp`, line `0x260`,
inside `FUN_14006bae0`, the only function referencing `"Can't write to the resource file\n"` `0x14504e138`, at
`0x14006bbbc`/`0x14006bbec`). Signing exists; packing is external (RdaConsole / SDK tooling). `CZipArchive::Open`
`0x144c1b650` (sets `+0x40 = 2`, binds the stream through `(**vtable[+8])()`, calls `FUN_1400cfbb0`) is the path for
zip-shaped containers (7 shipped `.a7s` saves, mod-loader `.zip` overrides), not for RDA (catalogue §7.2).

### 2.7 The archive stream class and the read sequencer (file-only scan, 2026-11-09)

Method (**CONFIRMED bytes, no Ghidra**): function starts from PE data directory 3 (RVA `0x19a52000`, size
`0x3330c0` = 279,568 × 12-byte `RUNTIME_FUNCTION`); every quoted VA has exactly one covering entry with
`UNWIND_INFO` version 1, flags 0 or 2, none chained. Sections: `.text` RVA `0x00001000` size `0x04ec8000`;
`.xtext` RVA `0x04ec9000` size `0x00f8b400` (not marked executable, holds strings + vtables); `.rdata`
`0x05e55000` size `0x0043f600`; `.sxdata` `0x064d4000`; `.sdata` `0x06808000` size `0x00024800`; `.text1`
`0x0682d000` size `0x131fc600` (protected code); `.data2` `0x19a2a000` size `0x0000e600`; `.data` `0x19a52000`
size `0x00333200`. Tools: `tools\annore\pe_refs.py`, `pe_vtable.py`, capstone 5.0.7; a second pass over all
sections for non-REX `8D /r` and `48|4C B8+r imm64` found 0 extra references.

String references: `File corruption detected` `0x1450551a8` (2: `0x1400e0d85` in `0x1400e0450`, `0x142046d9d` in
`0x142046d20`); `Resource File V2.2` (3, above); `Can't write to the resource file\n` (1); `SignResourceFile`
(1, `0x14006bb93`); `ResourceFile` `0x14504e0d8` (0); `Failed to read the file` **not present** (ASCII or UTF-16);
nearest `Failed to read data` `0x144f07c10` (1 ref `0x14464e5c2` in `0x14464e420..0x14464e630`, ARPA language-model
code, e.g. `0x144f2f710`). Other `corrupt` strings (`0x144f168c8`, `0x144f459e8`, `0x144ff04a0`, `0x145097d08`,
`0x1452a1fc8`, `0x14549fe68`, `0x1454acb40`, `0x158ddd480`) are unrelated.

Call edges (E8 rel32): `0x140076d80` ← `0x14007e648` only (no E9 thunk; its RVA `0x40076d80` occurs once, as its
`.pdata` entry, never as a u64); `0x14007e480` ← `0x14007ea7b` (self), `0x14007f6ad`, `0x14007fb5b`, `0x1400e10a6`;
`0x140076ea0` ← `0x14007e65a`, `0x14007ebee`; `0x140076f80` ← `0x14007e674`; `0x140076620` ← `0x14007e5c8`;
`0x140076a10` ← `0x1400801d9` (in `0x14007fd40`); ctor `0x140076290` ← `0x14007e4c1`, `0x14007f8e2`, `0x14007ff01`;
`0x14007fd40` ← `0x14007f551` (in `0x14007f3e0`, the save dispatcher — it logs `u"WRITE (R): '"` before the
call — with **138** callers, e.g. `0x1400813a0`, `0x14009c9a0`, `0x1400a7310`); `0x14006bae0` ← `0x140076429`, `0x14007666b`, `0x14007edf6`, `0x14007fa4f`;
`0x1400e0450` `rdgc::CGameClient::CheckFileIntegrity` ← `0x1400e02d8`, `0x1400e0e99`; `0x142046d20` ← 4
(`0x140a69160`, `0x140a69a80`, `0x142047430`, `0x142048500`); `0x1400813a0` ← `0x1400e0e65`; `0x140080500` ← 39.

Stream class: ctor `0x140076290` stores vtable `0x145050388` (`0x1400762ab`), memsets 0x318 (`0x1400762cf`,
`0x1443d8b60`), copies the header image to `[rbx+0x98]`, zeroes `+0x3c0/+0x3d0/+0x3e0` (`0x140076360..0x14007636e`),
`+0x400` = position 0 (`0x140076383`). Vtable `0x145050388`:

| slot | target | use |
|---|---|---|
| `+0x00` | `0x1400763c0` | — |
| `+0x08` | `0x140056210` | — |
| `+0x10` | `0x140074950` | write(dst, size) → `0x140074960`: `WriteFile` on `+0x58`, logs `u"Error writing to %ls"`; proven by `0x140080152` (0x318) and `0x140080247` (0x20) |
| `+0x18` | `0x140074c90` | read(dst, size) → bytes read (proven by `0x140076d95..0x140076da8`, size 0x318, and `0x140076ee2..0x140076eeb`, size 0x20); also the mod loader's `READ_GAME_FILE` (§3.10) |
| `+0x20` | `0x140076680` | seek(pos, 0) |
| `+0x28` | `0x1400766a0` | tell |
| `+0x30` | `0x1400766c0` | stream end |
| `+0x38` | `0x140075c00` | — |
| `+0x40` | `0x140076620` | predicate: `jmp 0x14684dbd0` (`.text1`, entry#270719): `call 0x1400757a0`, `test [rbx+0x48],0x10000000` (`.text1`, needs independent confirmation) |
| `+0x48` | `0x140076650` | calls `0x14006bae0` (`SignResourceFile`) |

Read sequencer `0x14007e480` (entry#1710, 0xa0f): `0x14007e4c1` ctor → `0x14007e4e1` `0x140075830` (copy stream
state) → `0x14007e5c8` predicate → `0x14007e648` header → `0x14007e65a` first descriptor → `0x14007e674` directory
tables (`0x140076f80`: `call [rax+0x28]` `0x140076fe7`, seek `0x140077016`, reads `0x140077029`/`0x140077099`, buffers
`[rcx+0x3b8]`, `[rbx+0x3f0]`, `[rbx+0x3e0]`, `[rbx+0x410]`, then `0x1400770f2 call 0x140093560`) → nested probe
`0x14007e8bf mov r8d,0x104` / `0x14007e8eb cmp rbx,0x104` / `0x14007e909 call strncmp` (the older Ghidra
`FUN_1443f7b00` is the CRT `strncmp`) → `0x14007edf6` `SignResourceFile`. Direction here **is the read side**:
its callers are the mount paths (`0x14007f6ad`, `0x14007fb5b`, `0x1400e10a6`), and it begins with `Rda_ReadHeader`
(`0x14007e648`), `Rda_NextBlock` (`0x14007e65a`) and `Rda_LoadBlock` (`0x14007e674`); the signing call at the end
is the integrity check, not a write of archive content.

Caller-side: `0x1400e0db0` (entry#3060, 0x521): `0x1400e0e65 call 0x1400813a0` (mount: ctor `0x140074790` at
`0x1400813d2`, joins with `/`, vtable `+0x48`/`+0x18`, `call 0x14007f3e0` at `0x14008170f`) → `0x1400e0e99`
CheckFileIntegrity → `0x1400e0ec0 call 0x1400e01a0` (×3) → `0x1400e105c`/`0x1400e107c` `0x140080500` →
`0x1400e10a6` `0x14007e480`. `0x1400e0db0`'s only caller is `0x1400e12e0` (entry#3061, `0x1400e12e0..0x1400e1784`),
whose only caller is `0x1400de180..0x1400df2cf` (entry#3051, not followed).

Rejected as the archive open path: `0x1400e0450` (0x955, the **integrity check**; refs `5443083368c9be33b50e3fdb3a8fa287`
at `0x1400e0499`, `D:\Projects\Anno7\Source\Components\GameClient\GameClient.cpp` + `CheckFileIntegrity` at
`0x1400e0849/0x1400e0862`); `0x142046d20` (0x91, Ubisoft Connect verify message `0x142046d91`); `0x14006bae0`
(signing, `CryptUtils.cpp` at `0x14006bb7a`); `0x140076a10` (0x36e; calls `0x14006ba30`, `0x140080e20`,
`0x1400778b0`; reached only from `0x14007fd40`).

Tool caveat: `pe_vtable.py` reported `slot for 0x140076d80 at .data VA 0x159a56af4` — that is `.pdata` entry 1599
(`(0x19a56af4 − 0x19a52000) / 12`, triple `{0x140076a10, 0x140076d7e, 0x14583e0c8}`, `0x14583e108` in `+0x08`), not a
vtable; likewise `0x159a57028` for `0x14007e480` (entry#1710). **CONFIRMED.**

### 2.8 The `.a7m` island bundle reader, instruction by instruction (from `readers/READER-CONTAINER-AND-TINT.md` §1–§6)

Source: `readers/READER-CONTAINER-AND-TINT.md` §1–§6 (container half; the tint half is in `ANNO1800-10` §7.1). Same reader
as §2.1–§2.5, re-read on the 5 shipped `packages\*.a7m` files. Facts already in §2.1–§2.7 are not repeated; this adds the
object fields, the instruction lines and the `.a7m` data checks. Labels as in the source (PROVEN there = **CONFIRMED** here).

**Archive-stream object** (ctor `0x140076290`, vtable `0x145050388`, `0x1400762ab LEA RAX,[0x145050388]`) — CONFIRMED:

| offset | meaning | instruction |
|---|---|---|
| `+0x58` | OS file handle, read through `[DAT_144ec9518]` | `FUN_140074c90` (slot `+0x18`), third branch |
| `+0x98` | the `0x318`-byte header | `0x140076d95 LEA RBX,[RCX+0x98]` |
| `+0x3a8` | first block offset = `header+0x310` | `0x140076e5b MOV RAX,[RDI+0x3a8]`; `0x140076e62 MOV [RDI+0x400],RAX` |
| `+0x3b8` | compressed-block scratch pointer | `0x140076f94 LEA RDI,[RCX+0x3b8]` |
| `+0x3c0` | current block header (`0x20` B) | `0x140076edb LEA RDX,[RBX+0x3c0]` |
| `+0x3e0` | `flags&4` sub-header (`0x10` B) | `0x140077086 LEA RDI,[RBX+0x3e0]` |
| `+0x3f0` | second block scratch pointer / in-memory blob | `0x140076fb0 LEA RSI,[RBX+0x3f0]` |
| `+0x400` | walk cursor | `0x140076eb6 MOV RDI,[RBX+0x400]` |
| `+0x410` | decompressed block wrapper `archive+0x410` (`0x140077075 CALL 0x140091830`) | `0x14007706b LEA RCX,[RBX+0x410]` |
| `+0x420` | archive base offset `archive+0x420`, added on every `SEEK_SET` (`origin==0`) | `0x140076391 MOV [RBX+0x420],RDI` (ctor); seek slot `0x140076680` |
| `+0x428` | size override returned by `size()` when `[this+0x50] != 0` | `0x1400766c0` body |

Slot bodies (complement §2.7's table): `+0x18` read `0x140074c90` has three sources — in-memory buffer `+0x80`,
`ReadFile` on `+0x58`, mapped view `+0x60`; `+0x20` seek `0x140076680` = `if (origin==0) pos += [this+0x420]` then
`FUN_140075550`; `+0x28` tell `0x1400766a0` = `FUN_140075690() - [this+0x420]`; `+0x30` size `0x1400766c0` =
`[this+0x428]` if `[this+0x50]` else `FUN_140075720()`; `+0x40` open(path) `0x140076620` → `thunk_FUN_14684dbd0` →
`CFileIO_Open`; `+0x48` close() `0x140076650` ends in `FUN_140075b10` (release). `0x140076680`/`0x1400766c0` had to be
created with `decomp --create` (project gap, not a code gap).

**Header** — `0x140076d9c MOV R8D,0x318`, `0x140076da5 CALL [RAX+0x18]`, `0x140076da8 CMP RAX,0x318`, `0x140076dae JNZ
0x140076e7c` (short read fails); magic `0x140076df8 LEA RDX,[0x145050360]`, `0x140076e04 CALL 0x14004e8b0` (wstring
compare). The raw qwords at `0x145050360` are `0x656372756f736552` / `0x325620656c694620` / `0x0000322e` = the same
string (`ptrstr` mis-read them as pointers). The only header field consumed is `header+0x310`. Shipped check, all 5
`.a7m` in `packages\` — every byte except the 18-byte magic (`0x00..0x11`) and the u64 at `0x310` is zero (CONFIRMED data):

| file | size | non-zero header bytes | `u64 @0x310` |
|---|---|---|---|
| `colony01_d_06.a7m` | 75,399 | 20 | `0x3c2b` (= 15403, §2.2) |
| `colony01_m_06.a7m` | 2,563,156 | 21 | `0x635e8` |
| `colony03_a01_01.a7m` | 1,365,558 | 21 | `0x4668d` |
| `colony03_d_02.a7m` | 20,103 | 20 | `0x21a3` |
| `moderate_3rdparty06_01.a7m` | 493,984 | 21 | `0x22662` |

**Block header and chain** — field reads `0x140077001 TEST byte [RBX+0x3c0],0x4`, `0x14007702c MOV EAX,[RBX+0x3c0]`,
`0x140076f1c MOV ECX,[RBX+0x3c4]` / `0x140076f26 CMP ECX,0x989680`, `0x140076f33`/`0x140076f3c CMP …,0xFFFFFFFF`,
`0x140076eee MOV RAX,[RBX+0x3d8]` / `0x140076efe MOV [RBX+0x400],RAX`. Flag tests: bit 0 `0x14007704b TEST AL,0x1` →
`0x140093560`; bit 1 `0x140077032 TEST AL,0x2` → `0x14006ba80(buf,size)` (the XOR pass of §2.5 — see §C row 21); bit 2
`0x14007707a TEST byte [RBX+0x3c0],0x4`. Termination: `0x140076ebd CALL [RAX+0x30]` size(), `0x140076ec0 CMP RDI,RAX`,
`0x140076ec3 JZ 0x140076f67` (cursor == size → done); after the read `0x140076f0a CALL [RAX+0x30]`, `0x140076f13 CMP
[RBX+0x400],RAX`, `0x140076f1a JA 0x140076f57` (next > size → done). `Rda_NextBlock` returns `archive+0x3c0` while blocks
remain, 0 at the end.

**Payload position** — `0x140076fe4`/`0x140076fe7 CALL [RAX+0x28]` tell() = blockOffset+0x20; `0x140076fea MOV RDX,-0x20`;
`0x140076ff4 SUB RDX,[RBX+0x3c8]`; `0x140076ffb ADD RDX,RAX`; `0x140077008 LEA RBP,[RDX-0x10]` / `0x14007700c CMOVZ
RBP,RDX` (`−0x10` more if `flags&4`); `0x140077016` seek(SEEK_SET); `0x140077029` read(compSize). On-disk order:
`[ sub payload ][ 0x10 sub-header ][ main payload ][ 0x20 block header ]`. The `flags&4` sub-header is `read(0x10)` at
`0x140077099` into `archive+0x3e0`; its first u32 is the sub payload size (`0x14007709c MOV ECX,[RDI]`), read from
`mainPayloadPos − subSize` (`0x1400770a3 SUB RBP,[RDI]` … `0x1400770c4 CALL [RAX+0x18]`). Decompress `0x14007705f CALL
0x140093560 (buffer, compSize, uncompSize)` → `FUN_140166520(dst,&dstLen,src,&srcLen)`, errors via
`rdsdk__CZipUtils__LogError` (zlib `uncompress`). Data check `colony03_d_02.a7m` (2 blocks, CONFIRMED):

```
block @0x21a3 flags=0x1 count=1 compSize=42 uncompSize=560 next=0x4e67 data=0x2179..0x21a3
block @0x4e67 flags=0x1 count=1 compSize=40 uncompSize=560 next=0x4e87 data=0x4e3f..0x4e67
```
both inflate with `zlib.decompress(..., wbits=15)` to exactly 560 B; `data + compSize == blockHeaderOffset`.

**Entry → trie value** (`CArchive_ReadDirectory` `0x14007e480`): stride `0x14007e6bf IMUL R14,RAX,0x230`; name via
`FUN_140051850` at `0x14007e6e2` / `0x14007e771` (`wchar_t[260]`); `0x14007e7de MOV R9,[R14+0x220]`, `0x14007e7e5 MOV
R10D,[RSI]` (block flags), `0x14007e7e8 MOV RDX,[R14+0x210]`, `0x14007e7ef MOV R8,[R14+0x218]`, `0x14007e7fa ADD
RCX,[R14+0x208]`, stores `0x14007e809`/`0x14007e80d`/`0x14007e811`/`0x14007e815`/`0x14007e819` into value
`+0x08/+0x10/+0x18/+0x20/+0x28`, `0x14007e856 LEA RCX,[R13+0x28]` + `0x14007e862 CALL 0x14009f700`. On the 5 `.a7m`
files `entry+0x220` and `entry+0x228` are 0 (§C row 22). Data check `colony03_d_02.a7m` (CONFIRMED):

```
entry 'gamedata.data' off=0x318  +210=7777  +218=58286  +220=0 +228=0
entry 'rd3d.data'     off=0x21c3 +210=11388 +218=270947 +220=0 +228=0
```
`0x318` = end of header; `0x21c3` = `block1Header(0x21a3) + 0x20`; both payloads (`"gamedata.data"`, `"rd3d.data"`)
start `78 01` and inflate to exactly `+0x218` bytes after `+0x210` consumed — `+0x210` stored, `+0x218` decompressed,
two methods.

**Re-verified on shipped members (2026-11-29).** Five `.a7m` members extracted from `data10.rda` and parsed as
nested RDA V2.2: 10 blocks, 10 entries, **0 errors** (`tools\annore\rda_a7m_verify.py`). Worked example
`campaign_moderate_enemy01_01.a7m` (3,047,304 B): descriptor 0 at `0x90900` (`flags=1 count=1 csize=44 usize=560
next=0x2e7f68`) with its entry table at `0x908d4`; member `gamedata.data` at `0x318` (591,292 stored → 2,543,387,
stored bytes `78 01`, ending exactly at the entry table); descriptor 1 at `0x2e7f68` (`csize=42 next=0x2e7f88` = EOF)
with member `rd3d.data` at `0x90920` (2,455,070 → 8,403,390). Both entries have `+0x220 = 0` and
`+0x228 = (0,0)`. The bundle form is therefore **[header][member data][entry table][descriptor]** per block, and the
block's `csize` is the **entry table's** size — not the member's. That is the same single-entry shape the exe's
writer emits (§2.1a).

Trie value (0x38 B, §3.4): `+0x00` u32 archive index (into `CArchive+0x50`, 0x28-byte elements); `+0x08` payload
offset; `+0x10` compressed size; `+0x18` uncompressed size (`uncompSize`); `+0x20` = `entry+0x220`, returned by
`VFS_Size` `0x140080e20` as `*(u64*)(node+0x20)`; `+0x28` block flags (verbatim; `VFS_Exists` tests bit 3,
`CArchive_MountEx` bit 2, `FUN_140077110` bits 0–3); `+0x2c` index in `CArchive+0xb0` (`0x14007e7c7 MOV R11,[R13+0xb8]`
… `0x14007e7d5 SAR R11,0x4`); `+0x30` shared lock/buffer object (`CArchive+0xa8`).

**Trie** — `PathTrie_Insert` `0x14009f700`: `0x14009f7bd ADD CX,0x20` (A..Z → a..z, mirrored in `PathTrie_Find`);
`0x14009f7da CALL 0x1400a03b0` (split directory + leaf); `0x14009fa13 CALL 0x1400a0db0` (map at `trie+0x18`);
`0x14009f9dc` recursion into a directory sub-trie at `node+0x40`; `0x14009f998 CALL 0x1400a0f20` (insert); value copied
unconditionally → last insert wins. `PathTrie_Find` `0x14009fb60` walks the component trie at `trie+8`. `VFS_Stat`
`0x140080910` (lock `CArchive+0xa8`, find, `ArchiveFiles_At(CArchive, *value)`, out pos/size/flags), `VFS_Open`
`0x140080740`, `VFS_Size`, `VFS_Exists` `0x140080500` all search `CArchive+0x28`. CONFIRMED.

**Member read** — slot `+0x18` third branch: `if ([this+0x68] && ![this+0x60] && [this+0x68] <= n) { [this+0x60]=buf;
FUN_14007f290(0,this); [this+0x60]=0; }`. `FUN_14007f290` → `0x14007f2f8 CALL 0x14007f870` (`CArchive_MountEx`): value
from `FUN_140080f30()`; requested size must equal value `+0x18`; builds a stream (`FUN_140076290`); `value+0x28 & 4` clear
→ open the archive file, set → in-memory blob `value+0x30`; then `FUN_140077110` `(stream, ?, offset, &compSize,
&uncompSize, flags, &outBuffer)`:

| branch | condition | action |
|---|---|---|
| invalid | `0x140077148 TEST DIL,0x8` | return 0 |
| in-memory | `0x140077152 TEST DIL,0x4` | `0x140077195 ADD RDX,RBP`, `0x140077198 CALL 0x1443d82b0` = memcpy from `[archive+0x3f0]+offset` |
| stored | `0x1400771ce TEST DIL,0x1` / `JZ 0x140077239` | `0x1400771bb` seek (`SEEK_SET`), `0x140077248` read(compSize), `0x14007725c CALL 0x14006ba80` when `flags&2` |
| compressed | `0x1400771ce` / `JNZ` | `0x140077212 CALL 0x1400935e0` |

`0x1400771c6 CALL 0x1443d6124` allocates when no buffer is passed. CONFIRMED.

**Member inflate is strict** (`0x1400935e0`): `0x140093856 CALL [RAX+0x18]` (read 2 B), `0x140093859 CMP [RBP+0x77],0x78`
/ `0x14009385d JNZ 0x1400938b4`, `0x14009385f CMP [RBP+0x78],0x1` / `0x140093863 JNZ`, `0x140093865 ADD [R12+0x8],-0x6`
(2 header + 4 Adler-32 bytes excluded), `0x140093870 MOV [R12+0x18],0x100000` (1 MiB chunk), `0x14009389a CALL
0x1401667d0`. A member must start `78 01`; `78 9c` / `78 da` / `78 5e` are rejected. All 5 shipped `.a7m` members start
`78 01`. CONFIRMED.

**Nesting** — both mounts call `CArchive_ReadDirectory` and recurse into any entry whose payload starts with the magic:
`14007e87b MOV RBX,[R14+0x208]`, `14007e882 TEST byte [RSI],0xf` (only blocks with no low-4 flag bits), `14007e89c` tell,
`14007e8b4` seek(entry+0x208), `14007e8bf MOV R8D,0x104`, `14007e8d0` read(0x104), `14007e8e8` seek back, `14007e8eb CMP
RBX,0x104`, `14007e8fb LEA RDX,[0x145050360]`, `14007e909 CALL 0x1443f7b00` (memcmp), `14007e910 JNZ 0x14007eb2e`.
Nested member offsets are relative to the nested archive (base `+0x420`), which is why the top-level `.a7m` offsets (`0x318`, `0x21c3`) are file-absolute (base 0). CONFIRMED.

---
## 2.9 The complete algorithm — key stream, read workflow, write workflow (2026-11-29)

**Provenance.** Every address below was read from `tools\Anno1800.exe.bndb` (Binary Ninja `view_1`,
`openItem.databaseBacked: true`, 349,785 functions, `AnalysisState = IdleState`). The raw `Anno1800.exe`
was not used as a source for this section. The reference implementation
`tools\annore\rda_v22_ref.py --selftest` executes exactly this algorithm: key-stream vector, shipped
`data0.rda` (3 blocks / 5,640 entries), and a write→read round-trip in both writer modes.

### 2.9.1 The key stream (the archive's XOR "key schedule")

```
srand(0x71C71C71)                    ; sub_14006ba80 (fixed seed) / sub_14006ba30 (seed argument)
state = 0x71C71C71
for i in 0 .. (size >> 1) - 1:
    state = state * 0x343FD + 0x269EC3        ; 32-bit wrap   0x1443f7ab5..0x1443f7ac2
    word[i] ^= (state >> 16) & 0x7FFF         ; u16, little-endian   0x1443f7ac5..0x1443f7ace
; odd trailing byte untouched; the state restarts on every call, because srand is called inside the helper
```

- `srand` `0x1443f7ad8` stores the seed at `__acrt_getptd()+0x28`; `rand` `0x1443f7aac` reads the same
  thread-local dword, so the stream is per-thread and deterministic.
- `sub_14006ba80(buf,size)` hard-codes the seed; `sub_14006ba30(buf,size,seed)` takes it, and the writer
  passes `0x71C71C71`, so read and write use the same stream.
- First eight words, computed independently in PowerShell from those three constants:
  `0x63B2 0x19F1 0x3921 0x23F7 0x1FB2 0x777C 0x501C 0x2374`. `RdaKeyStreamTests` pins them against the
  C# implementation (3/3 pass), including the odd-byte rule and the per-call restart.
- **No shipped block uses it**: the 612,148 `.rda` blocks of the 38 archives set no flag bit 1, so this
  path is proven by code and by the C# test vector only, not by a shipped ciphertext.

### 2.9.2 Read workflow

```
hdr = read(0, 0x318);  require hdr[0..18] == "Resource File V2.2"      ; Rda_ReadHeader 0x140076d80
cursor = u64(hdr + 0x310)
while cursor != file_size:                                            ; Rda_NextBlock 0x140076ea0
    (flags, count, csize, usize, next) = read(cursor, 0x20)
    require count <= 10_000_000, csize <= 0xFFFFFFFF, usize <= 0xFFFFFFFF   ; 0x140076f26/f33/f3c
    pos = cursor - csize - (flags & 4 ? 0x10 : 0)                     ; Rda_LoadBlock 0x140076f80
    table = read(pos, csize)
    if flags & 2: table = xor_stream(table, 0x71C71C71)               ; 0x140077040
    if flags & 1: table = inflate(table, usize)                       ; 0x14007705f
    for each 0x230 record: path, +0x208 offset, +0x210 csize, +0x218 usize, +0x220 mtime
        -> trie insert (last insert wins)                             ; 0x14007e862
    if flags & 4:                                                     ; resident block
        (delta, rsize) = read(cursor - 0x10, 0x10)
        resident = decode(read(pos - delta, delta))
    if (flags & 0xF) == 0 and entry.offset != 0:
        if read(entry.offset, 0x104) == magic: recurse nested archive ; 0x14007e8eb..0x14007e910
    cursor = next
member = read(entry.offset, entry.csize); xor/zlib as above; expect entry.usize bytes
```

Termination is `cursor == file_size` (`0x140076ec0 CMP RDI,RAX` / `0x140076ec3 JZ`); a `next` past the end
also ends the walk (`0x140076f1a JA`). A tombstone block (bit 3) is parsed like any other and its zero
offset/size is what deletes the path at lookup (§2.3a).

### 2.9.3 Write workflow (one block per member — `FUN_14007fd40`)

```
if target is empty:
    hdr = zeros(0x318); sprintf_s(hdr, 0x104, "%s", "Resource File V2.2"); write(hdr, 0x318)
base = tell()                                                         ; after seek(0, SEEK_END)
payload = deflate(member, level=1) if flags & 1 else member           ; sub_140166360 → sub_140169360(…,0xf)
if flags & 2: payload = xor_stream(payload, 0x71C71C71)               ; sub_14006ba30
entry = zeros(0x230); swprintf_s(entry, 0x104, L"%ls", path)          ; sub_140076a10
entry[0x208] = tell(); entry[0x210] = len(payload); entry[0x218] = len(member)
entry[0x220] = stat(source).mtime
write(payload)
table = deflate(entry, level=1) if flags & 1 else entry               ; sub_1400767f0
write(table)
end = tell()
seek(base - 8); write_u64(end)          ; header+0x310 for block 0, else previous descriptor's next
seek(end); write_desc(flags, 1, len(table), 0x230, next = 0)
seek(end + 0x18); write_u64(end + 0x20) ; the new descriptor's own next = EOF
```

Descriptor flags come from the stream flags: bit 23 `0x800000` → zlib (bit 0), bit 22 `0x400000` → XOR
(bit 1) (§2.1a). A descriptor's `csize`/`usize` are the **entry table's**, not the member's.

### 2.9.4 zlib parameters and one hard constraint

- Both directions use **windowBits 15** (zlib wrapper): the writer's init is
  `sub_140169360(strm, level, …, 0xf)`, the reader's window is `0x8000` (`0x1401676c0` `*(rcx+0x1c) = 0x8000`).
- The writer deflates at **level 1** (`sub_140166360(…, 1)`), which is why compressed member payloads start
  `78 01` (CINFO 7, FLEVEL 0).
- **The engine's member inflate rejects anything but `78 01`**: `0x140093859 CMP [RBP+0x77],0x78` /
  `0x14009385d JNZ`, `0x14009385f CMP [RBP+0x78],0x1` / `0x140093863 JNZ`, then 6 header+Adler bytes are
  skipped and 1 MiB chunks are fed to the inflater. So a member written at any other level would not read
  back in the engine — the write side must use level 1.

### 2.9.5 C# conformance

| step | engine | C# | verdict |
|---|---|---|---|
| key stream | `0x1443f7aac`/`0x1443f7ad8`, `sub_14006ba80` | `RdaKeyStream` | identical constants, u16 LE, odd byte, per-call restart; 3 tests |
| decode order | `0x140077040` XOR → `0x14007705f` zlib | `RdaStoredBytes.Decode` | identical |
| header / chain | `Rda_ReadHeader`, `Rda_NextBlock` | `RdaDirectory.Read` | identical |
| entry fields | `0x14007e7de..0x14007e821` | `ReadEntry` | identical (`+0x220` time, `+0x228` reserved) |
| resident block | `0x140077086..0x1400770c4` | `ReadResidentBuffer` | identical |
| tombstone | block bit 3 | `RdaBlockFlags.Deleted`, `IsDeleted` | identical |
| strictness | no `count*0x230 == usize` check; a `next` past EOF ends the walk | throws on `usize != count*560` and on `cursor != file size` | **stricter than the engine on purpose** (viewer-side validation); 0 shipped files violate it (§2.3a) |

## 3. `maindata/file.db` and the virtual file system

### 3.1 Short answer

`file.db` is the engine's only index. **There is no boot-time "mount all 38 archives" loop that parses archive
directories** (CONFIRMED, decompile of `0x14007db50` + callers of `0x14007f5f0`/`0x14007f870`):

1. `CFileTree_ReadSections` `0x14007db50` reads the `file.db` sections, then opens one file handle (`CFileIO`) per
   `ArchiveFiles` element (`0x14007e3f9..0x14007e437`) without reading any archive header.
2. The `FileTree` data already holds one resolved 0x38-byte entry per virtual path (`ArchiveFileIndex`, `Position`,
   `CompressedSize`, `UncompressedSize`, …) — no scan at lookup time.
3. A path resolves through a case-insensitive component trie (`PathTrie_Find` `0x14009fb60`); `ArchiveFiles_At`
   `0x14007d080` turns the index into the archive.
4. Bytes are read lazily: `CFileIO::Read` `0x140074e00` → `CArchive_MountEx` `0x14007f870` → seek `Position`, read
   `CompressedSize`, then zlib (`Flags & 1`), rand-XOR (`Flags & 2`) or copy from a resident buffer (`Flags & 4`).
5. `CArchive_Mount` `0x14007f5f0` is the "open an RDA that is not in `file.db`" path (loose file / mod / nested RDA).

Boot chain (CONFIRMED by call sites):

```
engine.ini
  -> maindata\file.db          the index: archives + one live record per path
  -> maindata\checksum.db      verifies file.db (MD5)
  -> archives in ArchiveFiles order
  -> assets.xml -> properties.xml -> templates.xml -> engine config
```

`0x1400e0db0` (`boot_load_filedb_and_config` / `boot_load_index_checksum_config`, `.pdata 0xe0db0..0xe12d1`) builds
`maindata/file.db` (`0x1450551f8`, site `0x1400e0e0d`, `CFileTree_Load` call at `0x1400e0e29`), `maindata/checksum.db`
(`0x1450551c8`, site `0x1400e0e7a`), `data/config/export/…` (`0x1450510f0`, `0x145055280`, `0x145055220`) and
`maindata/benchmark.rda` (`0x1450552e0`, site `0x1400e0f1d`); it opens `assets.xml`, `properties.xml` and
`templates.xml` at `0x1400e0ea8` / `0x1400e0ecf` / `0x1400e0ef6`. Full chain decompile: catalogue §3a (primary).

**`checksum.db` layout (CONFIRMED, 2026-11-28).** The shipped `maindata/checksum.db` is **32 ASCII hex
characters** — an MD5 digest in text, no header and no newline: `5c95022cd1c0dc28055f03187bc14774` on this
install. It is **not** `MD5(data0.rda)` (`a1f5a8a7a7f294cf47f7c19a2269aab6`), so the verified object is
`file.db` per the boot chain. Layout closed.

**Formula CONFIRMED (2026-11-28).** The shipped `checksum.db` is a **double MD5 with a salt**:

```
checksum.db = lowercase_hex( md5( lowercase_hex( md5(file.db) ) + "\r\n" + SALT ) )
SALT = 5443083368c9be33b50e3fdb3a8fa287   (32 ASCII hex, Anno1800.exe file offset 0x5054758)
```

Shipped verification on this install: `md5(file.db)` = `4e72cc883480ea26b719089537dd6981`; outer MD5 of
`inner + "\r\n" + salt` = `5c95022cd1c0dc28055f03187bc14774` = the 32-byte `checksum.db` file. Both are
**loose** files under `maindata\` (`checksum.db` is not inside `file.db`); `file.db` is **589,185,296
bytes**. Re-verified 2026-11-28 against the live install (stored 32 B, exact match). The formula and salt come from `GameFileChecksum.cs` (AnnoRDA
`ChecksumDB/Generator.cs`); the salt is located by the engine's wide `checksum.db` marker. Layout and
target are closed; the boot loader is `0x1400e0db0`.

**Exe-side confirmation (2026-11-28).** `FUN_1400e0450` (called by the boot loader at `0x1400e0e7a` with
`maindata/checksum.db`) appends the 32-byte salt at `0x145055158` (`FUN_14004f460(...,0x20)`), runs MD5
(`FUN_144416a40` init, `FUN_144416a90` update, `FUN_1444168e0` final) and compares the result with the
checksum text (`FUN_14004e920`). The salt is therefore used by the engine itself, not only by the viewer.
The order is also visible: `FUN_1400edcf0` builds the string (inner digest + CRLF), then the salt is
appended, then MD5 runs — matching the shipped `inner + "\r\n" + salt` formula.

### 3.2 The document: sections, name tables, footer

`file.db` is a dialect-A FileDB document (§5). **CONFIRMED (bytes, byte walk §5.5).**

- Footer (last 24 bytes, `FileDb_ParseFooter` `0x140099120`):
  `len-24: 96 7b 65 00 | f8 3f 1e 23 | 50 40 1e 23 | 08 00 00 00 | fd ff ff ff` = node count 6,650,774
  (`0x00657b96`), tag-table offset `0x231e3ff8`, attribute-table offset `0x231e4050`, `8`, sentinel `0xFFFFFFFD`
  (layout: §5.3).
- Tag table at `0x231e3ff8` — 6 entries: `06 00 00 00  02 00 03 00 06 00 04 00 05 00 07 00`
  `"ArchiveMap\0FileTree\0ArchiveFiles\0PathMap\0FileMap\0ResidentBuffers\0"`.
- Attribute table at `0x231e4050` — 11 entries: `0b 00 00 00  01 80 02 80 07 80 03 80 04 80 06 80 08 80 05 80 09 80 0a 80 0b 80`
  `"FileName\0ArchiveFileIndex\0ModificationTime\0Flags\0Position\0UncompressedSize\0ResidentBufferIndex\0CompressedSize\0LastArchiveFile\0Size\0Buffer\0"`.
- The engine's own field name **`ArchiveMap`** (10 chars) is built from immediates in `0x14007d2a0`; the same string
  sits in the pool at `0x145050530` with no code reference (catalogue §3a).
- Section read order in `CFileTree_ReadSections` `0x14007db50`: `FileTree` → `ArchiveFiles` → `LastArchiveFile` →
  `ResidentBuffers` (strings `0x145050540`, `0x145050550`, `0x145050560`, `0x145050570`; ASCII
  `FileTree\0ArchiveFiles\0LastArchiveFile\0ResidentBuffers\0`; `FileDb_SelectChunk` at `0x14007de58`;
  `14007ded7 LEA RDX,[0x145050550]`). Section readers: `FUN_140084920` (FileTree, call `0x14007de69`),
  `FUN_1400839c0` (ArchiveFiles, `0x14007decd`), `FileDb_ReadStringField` (LastArchiveFile, `0x14007dfb5`;
  `14007dfab LEA RDX,[0x145050560]` then `CALL 0x14009da60` into the document object at `+0x88`),
  `FUN_140084a20` + `FUN_140085050` (ResidentBuffers, `0x14007e31a`).
- Name interning in `0x14007db50`: inline FNV-1a 64 (`0xcbf29ce484222325`, prime `0x100000001b3`), bucket
  `hash & *(map+0x38)`, buckets at `+0x20` stride 0x10, id `*(ushort*)(entry+0x30)`; the loop occurs twice (the second
  for `"ResidentBuffers"`).

Traversal (CONFIRMED decompile): `FUN_140084920` dispatches — write → `FUN_1400a1c80(doc,"PathMap",…)` then
`FUN_1400a2b00`; read → `FUN_1400a1250` (reads `PathMap`: count = `chunkSize>>1` u16 ids, per id `FUN_14009c2d0`
+ node ctor `FUN_14009f460` + body `FUN_1400a3450`) then `FUN_1400a2100` (same for `FileMap`, body `FUN_1400a34d0`).
`FUN_1400a3450`/`FUN_1400a34d0`: write = `FileDb_WriteTag` + body + `FileDb_WriteEnd`; read = `FUN_140099350` + body +
pop. `FUN_1400a09e0` = one path node (`FileName`, then `ArchiveFileIndex`, `Position`, …). The read branch of
`FUN_140084920` takes the record count from `*(uint*)(*(*(param_1+0x90)-0x10)+0x28) >> 1`, reads the path with
`FileDb_ReadString`, selects the per-file chunk and calls `FUN_14009eb20`, so the per-file fields live in a
**separate chunk per file**.

`FUN_14009eb20` reads one `FileMap` / `ArchiveFile` record (CONFIRMED instructions):

| address | instruction | field → slot |
|---|---|---|
| `14009f377` | `LEA RDX,[0x145050f70]`; `CALL 0x140099720` | `ArchiveFileIndex` → `record+0` |
| `14009f38d` | `LEA RDX,[0x145050fa8]`; `CALL 0x140099680` | `Position` → `record+0x8` |
| `14009f3a3` | `LEA RDX,[0x145050f98]` | → `record+0x10` |
| `14009f3b9` | `LEA RDX,[0x145050fd0]` | → `record+0x18` |
| `14009f3cf` | `LEA RDX,[0x145050fb8]` | → `record+0x20` |

Field set: `FileName`, `ArchiveFileIndex`, `Position`, `CompressedSize`, `UncompressedSize`, `ModificationTime`,
`<name @145050ffc>`, `ResidentBufferIndex`. Callers: `FUN_1400a2b00` (path-map walk) at `1400a2e86`, `1400a3399`;
`FUN_1400a34d0` at `1400a34fc`/`1400a3532`. `FUN_14009eb20` is also the chunk-name/hash helper (FNV-1a over a
formatted name, map at `filedb+0x50`, u16 chunk id at `+0x30`). `ArchiveFileIndex` is an optional attribute omitted
when 0 (`GameFileDatabase` reads a missing index as 0). These records are the same 0x28-byte objects `ArchiveFiles_At`
returns — the VFS entry table and the RDA 0x230-byte entry describe the same object (AGENT-ARCHIVE, INFERRED from the
field list). In the dialect-A walk of `file.db` path-segment names are value chunks with id `0x8000` holding UTF-16
(`"data"`, `"addon01"`, `"config"`, `"game"`):

```
0x000 [size=0  id=0x0002]   0x008 [size=0 id=0x0003]   0x010 [size=0 id=0x0004]
0x018 [size=8  id=0x8000] "data"      0x028 [size=0 id=0x0001]   0x030 [size=0 id=0x0004]
0x038 [size=14 id=0x8000] "addon01"  (14 bytes + 2 pad -> next chunk at 0x050)
0x050 [size=0  id=0x0001]   0x058 [size=0 id=0x0004]   0x060 [size=12 id=0x8000] "config"
```

(walked with `next = 8 + size + pad8(size)`; it reproduces the `data/addon01/config/game/asset/audio_texts/...` tree.)

**Feature status (2026-11-28):** the 0x38-byte entry format and the index (live/tombstone/resident counts,
archive list, MD5) are **HAVE** from the shipped data and the viewer's `GameFileDatabase`; the engine's
per-field decoder function is **not isolated**, but that is a code-path gap, not a format gap.

**Decoder CONFIRMED (2026-11-28).** `FUN_14007e480` (`CArchive_ReadDirectory`) builds the 0x38 entry at
stack base `RBP-8`; the writes match §3.4's "written at" sites exactly:

- `0x14007e806 MOV [RBP-8],EAX` → entry `+0x00` (`ArchiveFileIndex`);
- `0x14007e809 MOV [RBP],RCX` → `+0x08` (`Position`);
- `0x14007e80d MOV [RBP+8],RDX` → `+0x10` (`CompressedSize`);
- `0x14007e811 MOV [RBP+0x10],R8` → `+0x18` (`UncompressedSize`);
- `0x14007e815 MOV [RBP+0x18],R9` → `+0x20` (`ModificationTime`/auxiliary);
- `0x14007e819 MOV [RBP+0x20],R10D` → `+0x28` (`Flags`);
- `0x14007e821 MOV [RBP+0x24],R11D` → `+0x2c`;
- `0x14007e81d MOV [RBP+0x28],RBX` and `0x14007e82c MOV [RBP+0x30],RBX` → `+0x30`/`+0x38`.

The earlier `0x14007db50` section-reader and `0x14007f870` tree-walk are not the entry builder; the entry
is this stack record, consumed after `0x14007e82c`. Measured content (CONFIRMED data, `GameFileDatabase`, `RdaConsole gameindex`): 442,067 live
records, 442,067 distinct paths, **0 duplicates**, 606,849 tombstones (`deleted`), 5,278 memory-resident records in
4 embedded resident buffers, 38 archives, sorted by path, MD5 `4e72cc883480ea26b719089537dd6981`,
`LastArchiveFile` = `maindata/ru_ru0.rda`. The 442,067 records (archive file entries) and the footer's 6,650,774
(document nodes, every path segment is a node) are different quantities.

### 3.3 The archive loop: one `CFileIO` per `ArchiveFiles` record, in index order

```c
// 0x14007db50, trimmed
uVar10 = (*(longlong *)(param_1 + 0x58) - *(longlong *)(param_1 + 0x50)) / 0x28;  // #ArchiveFiles
do {
  uVar6 = FUN_1443d5968(0xa8);                    // operator new(0xa8)         14007e402 MOV ECX,0xa8
  uVar7 = ArchiveFiles_At(param_1, uVar19);       // 0x14007e419 -> &ArchiveFiles[i] (0x28 stride)
  uVar6 = CFileIO_OpenNode(uVar6, uVar7);         // 0x14007e424
  *(undefined8 *)(*plVar5 + uVar19 * 8) = uVar6;  // 0x14007e42d MOV [RCX + R14*8],RAX : vfs->fileio[i]
} while (++uVar19 < uVar10);                      // 14007e434 CMP R14,RSI; JC 0x14007e402
FUN_1400a08b0(lStack_58, lVar12);                 // 0x14007e440 link ResidentBuffers into entries
```

- Count is data-driven: `14007e36e`–`14007e393` `SUB RCX,[R12+0x50]`, magic `0x6666666666666667`, `SAR 4` → stride 40.
- `ArchiveFiles_At` `0x14007d080` is `*(vfs+0x50) + index*0x28` (`0x14007d0c7`; element = a `wstring` plus a byte).
- `CFileIO_OpenNode` `0x14007c870`: ctor `FUN_140074790`, vtable `0x145050690` (`param_1[0x13]`), thread id
  (`_DAT_144ec95a8`), then vtable `+0x40` = `CFileIO_Open` `0x1400757a0` with flags `0x1001` (`0x14007c8b4`), stored at
  `+0x4c` (`0x14007580c`) → `FUN_14007ee90` → `CArchive_Mount` at `0x14007f139` → for a path already in the trie a
  pure dictionary hit returning `entry+0x18`. **No archive header is read for the 38 shipped archives.**
- Order = the order of `ArchiveFiles` records: data0 … data33, de_de0, en_us0, fr_fr0, ru_ru0. No sort, no priority
  table, no second pass.

Who mounts (`ghidra.ps1 callers`, CONFIRMED): `CArchive_Mount` ← `0x14007f139` (`FUN_14007ee90`, path is not a plain
file), `0x14007f6c6` (self, nested RDA), `0x140080876` (`VFS_Open` `0x140080740`); `CArchive_MountEx` ←
`0x14007f2f8` (`FUN_14007f290`), `0x14007fb77` (self). Neither is called from `0x1400e0db0` or `0x14007db50`.
`CArchive_ReadDirectory` has exactly four callers: boot `0x1400e10a6`, `FUN_14007ea7b`, `0x14007f6ad`, `0x14007fb5b`.
The boot call is the `maindata/benchmark.rda` block: boot reads that file, splits on `|` (`0x7c`), and with no `|`
calls `VFS_Exists(path)` (`0x1400e105c`/`0x1400e107c`) then `CArchive_ReadDirectory(vfs, path, 0, out)`; when the
benchmark string is empty the same block walks `vfs+0x50` stride 0x28 (purpose of the `|` split OPEN, branch
`0x1400e0f76..0x1400e1084`). This is the only boot-time directory parse.

`CArchive_Mount` `0x14007f5f0` (lazy mount, CONFIRMED): empty path → `LAB_14007f83a`; `FUN_140080f30()` trie lookup at
`0x14007f620`; hit → `*param_3 = *(entry+0x18)` (`0x14007f62a`, `0x14007f62e`), return 1; miss →
`FUN_140092650(param_2,&name,&path,1)` (open + read the loose file; identity OPEN), `FUN_14007c8d0(tmpArchive,1)`,
`CArchive_ReadDirectory` (`0x14007f6ad`), recurse (`0x14007f6c6`). `CArchive_MountEx` is the same plus metadata
(`0x14007fb5b` read directory, `0x14007fb77` recurse).

### 3.4 The in-memory entry (0x38 bytes) and the path trie

| off | size | field | written at | read at |
|---|---|---|---|---|
| `+0x00` | u32 | `ArchiveFileIndex` (into `ArchiveFiles` / `vfs->fileio`) | `0x14007e806` | `0x14007f914` (MountEx), `0x140080b86` (VFS_Stat) |
| `+0x08` | u64 | `Position` (archive byte offset; offset in the resident block for resident entries) | `0x14007e809` | `0x14007fa10` → Seek |
| `+0x10` | u64 | `CompressedSize` | `0x14007e80d` | `0x14007f8bc` |
| `+0x18` | u64 | `UncompressedSize` | `0x14007e811` | `0x14007f8c4`, `0x14007f62a` |
| `+0x20` | u64 | auxiliary, read only by `VFS_Size`; the packer fills it from `VFS_Size()` of the source — likely `ModificationTime` | `0x14007e815` | `VFS_Size` `0x140080e20` |
| `+0x28` | u32 | `Flags` (1 compressed, 2 encrypted, 4 resident, 8 deleted) | `0x14007e819` | `0x14007f8ea`, `VFS_Exists` |
| `+0x2c` | u32 | nested-archive index / `ResidentBufferIndex` (same slot) | `0x14007e821` | `0x1400a08b0` (`+0x6c` of the node) |
| `+0x30` | ptr | archive lock (`vfs+0xa8`) for RDA entries; resident data pointer for resident entries | `0x14007e81d` | `0x14007f8f0`, `0x1400a08b0` |

Written by `CArchive_ReadDirectory` `0x14007e7de..0x14007e862` (stores relative to `rbp-8`, `lea r8,[rbp-8]` →
`call 0x14009f700`). `+0x18` is a byte count (CONFIRMED two ways): `0x14007f8bc..0x14007f8d8` loads `[RAX+0x10]` /
`[RAX+0x18]`, requires the caller's expected size to equal `+0x18`, passes `&CompressedSize`/`&UncompressedSize`,
`Position` `[RSI+0x8]` and `Flags` `[RSI+0x28]` to `CALL 0x140077110` (`0x14007fa18`; output length at `0x14007fa0c`);
and the RDA writer `0x140076a10` stores `VFS_Size()` into the field copied to `+0x20` while `+0x18` receives the bytes
written. That `+0x20` is `ModificationTime` (and so that `VFS_Size` is really a get-mtime accessor) is **INFERRED**
(§C row 3).

Trie (CONFIRMED): `PathTrie_Insert` `0x14009f700` lowercases `A..Z` (`uVar14-0x41 < 0x1a → +0x20`), creates missing
components and writes the seven qwords unconditionally (**last insert wins**; `FUN_1400a0db0(param_1 + 0x18, …)` map
slot); its only code caller is `0x14007e862` plus its own recursion (`0x14009f98b`, `0x14009f9dc`) — the `file.db`
`FileTree` reader fills the slots directly. `PathTrie_Find` `0x14009fb60` splits on `/` (UTF-16 `2f 00` at
`0x145050418`; `\` `0x14505041a` and `_` `0x14505041c` are the other delimiters the splitter tries), walks a
`std::map`-shaped tree at `trie+0x8` through `node+0x40`, and at the last component searches the map at `trie+0x18`,
returning `node+0x40` (return at `0x14009ff5e`) or 0.

### 3.5 Path → entry: `VFS_*`

| function | behaviour | evidence |
|---|---|---|
| `VFS_Stat` `0x140080910` | `PathTrie_Find(vfs+0x28)` (`0x140080b74`) → `ArchiveFiles_At` (`0x140080b86`) → (archive path, `Position` `+0x08`, `UncompressedSize` `+0x18`, `Flags` `+0x28`); disk fallback `FUN_140080c50` when `*(vfs+200) == 0`; no direct caller (vtable) | decompile |
| `VFS_Exists` `0x140080500` | trie (`0x14008067a`) → `~(Flags >> 3) & 1` (bit 3 = deleted); else `GetFileAttributesW` (`func_0x0001443f9bf8`) unless the archives-only bit (`param_3 >> 0x18 & 1`) | decompile |
| `VFS_Size` `0x140080e20` | trie (`0x140080e9e`) → `entry+0x20` | decompile |
| `FUN_140080f30` | strict lookup for mount/read: mod overlay first (`0x1400822d0` tests `vfs+0x252`; overlay tree `vfs+0x198`, `ModOverlay_Exists/Stat/Open` `0x1400a9b20/0x1400a9dc0/0x1400aa0c0`), then trie (`0x140081230`) requiring not deleted, `CompressedSize != 0`, `UncompressedSize != 0` (`LAB_140081254`) | decompile |
| `VFS_Open` `0x140080740` | overlay stat → `CArchive_Mount` (`0x140080876`) → disk fallback `FUN_1400808c0` (`0x140080892`); one direct caller `0x1400aa027` in `ModOverlay_Open` — a public entry, not a boot edge | decompile |

Overlays are consulted before the trie in `VFS_Exists`, `VFS_Open` and `VFS_Stat`.

### 3.6 Reading the bytes

`CFileIO::Read` `0x140074e00` (direct callers `0x14009df5f`, `0x1400bb2cf`, plus the `CFileIO` vtable): size via
vtable `+0x30`; OS handle `param_1[0xb]` → `ReadFile`; resident data `param_1[0xc]` → `memcpy` (`0x140074e5a`); else
`param_1[0xc] = dst`, `FUN_14007f290(0, this)` (`0x140074ebf`). `FUN_14007f290` (81 instructions): archive =
global `[0x1462bc1b8]` (`_DAT_1462bc1b8`, the VFS singleton every function here loads); requires a path, `(f+0x4c & 1)`,
`f+0x58 == 0` (no OS handle — consistent with loose files overriding archives, mod loader `PreferLocalFiles`;
INFERRED) and `(f+0x48 & 0x1000000) == 0`; then `CArchive_MountEx(archive, path, f+0x60, f+0x68, 0)` (`0x14007f2f8`);
on success logs `READ (R): '<path>'\r\n` (strings `0x1450505b0` / `0x145050588`) when `archive+0x10a` is set.

`CArchive_MountEx` `0x14007f870` (298 instructions; the mod loader's `READ_FILE_FROM_CONTAINER`): entry =
`FUN_140080f30` (`0x14007f8ab`); miss → open as loose RDA, `CArchive_ReadDirectory`, retry; the caller's size must
equal `+0x18`; stream ctor `FUN_140076290`; `Flags & 4` → `entry+0x30` stored at stream `+0x3f0` (`MOV [RBP+0x3a0],RBX`
at `0x14007f905`); else `vfs->fileio[entry+0]` = `*(*(vfs+0x70) + index*8)` attached by `FUN_140075830` (copies handle
`param_1[0xb] = *(param_2+0x58)`, `+0x4c` flags, `param_1[0xf..0x11] = *(param_2+0x78..0x88)`); then
`FUN_140077110(stream, src, Position, &CompressedSize, &UncompressedSize, Flags, &outBuf)` (`0x14007fa18`).

`FUN_140077110` applies the four entry flags in one place (CONFIRMED decompile):

| bit | value | applied at | effect |
|---|---|---|---|
| 0 | `1` | `0x140077212` | `FUN_1400935e0` zlib: global workspace pool `_DAT_1462bc1d0` (0x8000- and 0x100000-byte blocks), `malloc(0x1bf0)` inflate state, `w_size = 0x8000`, `wbits = 0xf`, reads 2 bytes and requires `'x'`, `'\x01'`, length −6 (2 header + 4 adler32), driver `FUN_1401667d0` (input callback `0x140093a00` = `JMP 0x146855a60` into `.text1`, not read; output callback `FUN_140093a90`, bounds-checked memcpy) |
| 1 | `2` | `0x14007725c` → `FUN_14006ba80` | XOR after a successful read/inflate; the bit is also handed to `FUN_1400935e0` (`bStack_2c`), its use there not traced |
| 2 | `4` | `0x14007f8ea` / `0x140077220+` | no I/O: `memcpy(stream[0x7e] + Position, UncompressedSize)` |
| 3 | `8` | `0x140080f30`, `0x140080500` | entry absent/deleted, return 0 |

In the stored branch the read length is `*param_5` (`UncompressedSize`), correct because stored entries have equal
sizes (`0x140076a10` writes them with `flags & 3 == 0`). Seek = vtable `+0x20`, read = `+0x18`. The zlib strings
`incorrect header check` `0x145062410` and `invalid distance too far back` `0x145061b28` have no direct xref, so the
inflater was identified by structure (§O). **What ships** (CONFIRMED data, `RdaConsole gameindex`): 441,372 stored,
695 compressed (the `.a7m|member` records), **0 encrypted in any combination**. The largest compressed record,
`data/dlc12/sessions/islands/pool/colony01/colony01_c_01/colony01_c_01.a7m|rd3d.data` (19,622,197 B packed), decodes
in every island run.

### 3.7 Resident buffers

`ResidentBuffers` (`0x145050570`) is read into the vector at `vfs+0xb0`: hash the name (`FUN_1400b1f40`),
`FileDb_SelectChunk`, count `*(uint*)(*(*(param_2+0x90)-0x10)+0x28)`, resize the 0x10-byte-element vector
(`0x14007e2f5`), `FUN_140084a20` per element (`0x14007e31a`) → `FUN_140085050`: `FUN_1400997c0(…,&DAT_145050510,…)`
reads the u32 size; in read mode (`+0x40`) `malloc(size)`; then `FUN_14009bc00(…,&UNK_145050518,size,data)` (blob
reader: resolve the chunk by tag, check `chunk->type == size`, `memcpy(dest, chunkData+8, size)`). Element =
`{u32 size; u32 pad; void* data}`, payload on the heap. `FUN_140083b40` (call at `0x14007e354`) is the **writer**.
`FUN_1400a08b0` (`0x14007e440`) walks both trie maps and for every `Flags & 4` entry sets
`entry+0x30 = residentVec[entry+0x2c].data` with a bounds check. **CONFIRMED.** Resident records have no archive
location (`ArchiveIndex = -1` in `--latest-audit`); by family: `.ifo` 2910, `.cfg` 1866, `.fc` 497, `.bfg` 5
(= 5,278).

### 3.8 Step table

| # | step | function | evidence |
|---|---|---|---|
| 1 | boot reads index | `0x1400e0db0` | call at `0x1400e0e29` |
| 2 | open + hash | `CFileTree_Load` `0x14007d2a0` → `0x140079700` (open/index), `0x1400982f0` (document ctor), `0x14009c4b0`, `0x140099120` | `14007d2eb` |
| 3 | section dispatch | `0x14007db50` | strings `0x145050540/550/560/570` |
| 4 | fill entries | `FUN_140084920`, `FUN_1400839c0`, `FileDb_ReadStringField`, `FUN_140084a20`+`FUN_140085050` | `0x14007de69`, `0x14007decd`, `0x14007dfb5`, `0x14007e31a` |
| 5 | open archives | loop `0x14007e3f9..0x14007e437` | `0x14007e419`, `0x14007e424` |
| 6–8 | accessor / node / open | `0x14007d080`, `0x14007c870`, `0x1400757a0` | `0x14007d0c7`, `0x14007c8b4`, `0x14007580c` |
| 9 | classify path | `FUN_14007ee90` | `0x14007f139` |
| 10–12 | lazy mount, directory, insert | `0x14007f5f0`, `0x14007e480`, `0x14009f700` | `0x14007f620`, `0x14007e7de..0x14007e862` |
| 13 | resident link | `0x1400a08b0` | `0x14007e440` |
| 14–17 | stat / find / exists / size / open | `0x140080910`, `0x14009fb60`, `0x140080500`, `0x140080e20`, `0x140080740` | `0x140080b74`, `0x14009ff5e`, `0x14008067a`, `0x140080e9e`, `0x140080876`, `0x140080892` |
| 18–20 | read / read entry / flags | `0x140074e00`, `0x14007f290` → `0x14007f870`, `0x140077110` | `0x140074ebf`, `0x14007f2f8`, `0x14007f914`, `0x14007fa18`, `0x140077212`, `0x14007725c` |
| 21 | zlib | `0x1400935e0` | `0x1400939xx` |
| 22 | xor | `0x14006ba80` | `0x14006ba80..0x14006bad2` |

### 3.9 Consequences for the editor

A virtual path needs exactly the trie entry and `ArchiveFiles[ArchiveFileIndex]`; no directory scan for shipped
content. Archive identity is positional (reordering `ArchiveFiles` breaks every entry). `Flags & 4` entries are in no
`.rda`; a reader that ignores resident entries reports them missing. `Flags & 2` is reproducible without key material.
The viewer reads only `<game>\maindata` through `GameFileDatabase.Open` → `RdaFileSystem.FromFileDatabase` (one record
per path, `ArchiveFileIndex` per record); `RdaFileSystem.Build` (direct archive reads) merges in load order with
`dictionary[path] = entry` — the same result. Our `.rda` reader is spec-based by design (depended-on tool, AGENTS.md).

### 3.10 Mod-loader cross-check (lead, re-derived from our exe)

Source: `magicalcookie/anno1800-mod-loader`, branch `develop`, last push 2023-08-04
(`libs/anno-api/src/random_game_functions.cc`, `libs/anno-api/include/anno/rdsdk/file.h`, `IFileInterface` / `CFile`),
applied read-only with `tools/annore/modloader_sigs.py` (project `ghproj_power`):

| loader name | our exe | status |
|---|---|---|
| `READ_FILE_FROM_CONTAINER` | `0x14007f870` | CONFIRMED (exact prologue `48 89 5C 24 08 4C 89 44 24 18 … 48 81 EC E0 04 00 00`; the GU13 call-site signature calls the same address) |
| `READ_INT64_FROM_XML_NODE` | `0x140090ab0` | GU15/GU14 agree (the engine's XML int64 reader) |
| `TOOL_ONE_DATA_HELPER_RELOAD_DATA` | `0x1415f8cb0` | single match |
| `FILE_GET_FILE_SIZE` | `0x14007f5f0` | likely, not proven (2 hits) |
| `READ_GAME_FILE` | `0x140074c90` | single match (call site `E8 … 48 83 F8 30`) |
| `SOME_GLOBAL_STRUCT_TOOL_ONE_HELPER_MAYBE` | `0x1462bc268` | single match |
| `SOME_GLOBAL_STRUCTURE_ARCHIVE` | no match (object size changed again) | recovered: `[0x1462bc1b8]` |

`CFile` in this build: data pointer `+0x60`, size `+0x68`, OS handle `+0x58`, flags `+0x48` (bit `0x1000000`) and
`+0x4c` (bit 0); the loader's `file.h` buffer at `+0x80` is outdated. The global archive is created at `0x141f76d97`
(`_DAT_1462bc1b8 = FUN_14007c8d0(HeapAllocate(600), 0)`, 600 bytes). File-access trace: the archive ctor `FUN_14007c8d0`
(84 instructions) sets `*(bool*)(this+0x10a) = (_DAT_1462bc1b0 != 0)` and registers the main archive with
`FUN_140078a30(g, 2, this, 0, -1, 0)`. `[0x1462bc1b0]` is a debug resource tracker: every reference (10 outside
`.pdata`) is an "if it exists, register type N" site (`0x14006c137` type 1, `0x14007c9c0` type 2, `0x141c436b2` type 3,
`0x141e7f34d`, `0x140078215`, `0x1400e5d14`); the only direct write `0x141f7749c MOV [0x1462bc1b0],RSI` is the shutdown.
**INFERRED: a developer-build tracker whose creation is compiled out of retail, so the trace is always off**;
`live_state.py` prints `file_trace` to confirm on a running game. An edited `.rda` without a regenerated `file.db`
crashes the game (RDAExplorer/FileDBGenerator docs, lead). **Verdict (CONFIRMED by comparison + data): the archive read
path — lookup, override, order, resident, stored, compressed, the XOR key stream — matches the engine for every shipped
record.** Resident decode was compared conceptually only (byte-level not compared).

---

## 4. Archive order and override — which copy of a path is read

**Answer (CONFIRMED instructions + data): not decided at run time.** `file.db` is already a merged index: one record per
path whose `ArchiveFileIndex` names the archive the bytes come from. The newest archive's copy wins because the index was
built that way; `LastArchiveFile` is the name of the last archive in `ArchiveFiles` (`maindata/ru_ru0.rda`), not a
per-file selector. The user-visible patch archives `data22.rda` … `data33.rda` are not loaded by name or date.

```
0..21   data0.rda  … data21.rda
22..33  data22.rda … data33.rda      <- content/patch archives
34..37  de_de0.rda, en_us0.rda, fr_fr0.rda, ru_ru0.rda
```

Engine side: the archive array is built in `ArchiveFiles` order (§3.3) and every record carries `ArchiveFileIndex`
(§3.2). **INFERRED (not traced to the seek):** the accessor indexes the array with `record+0` (the MountEx read of §3.6
shows `vfs->fileio[entry+0]`, which makes it near-certain). **NOT FOUND in the exe:** the offline packer that writes
`file.db` — "later archives overwrite earlier ones" is evidenced by the index contents only.

Measured examples (`GameFileDatabase`):

```
data/config/export/main/asset/assets.xml                                   archive 33  289,292,488 B  offset 0x4add8
data/dlc06/graphics/buildings/storytelling/fortress/rdm/fortress_square_01_02_lod1.rdm  archive 16  9,078 B  offset 0x11c41869e
data/graphics/effects/water/waterfall_01.cfg                               archive 12  6,600 B  offset 0x561247bc
```

The `assets.xml` path ships in 23 archives, growing monotonically: data0 90,951,631 · data10 94,703,756 · data11
100,107,100 · data12 114,210,109 · data13 112,989,788 · data14 113,952,259 · data15 115,031,845 (none of these contains
GUID 120243) · data16 158,926,048 (contains it) · … · data33 **289,292,488**. `file.db` selects archive 33; a direct read
of `data0.rda` sees the stale 90 MB document — why `120243 fortress_platforms_02` looked absent until the data33 copy was
read. A tool that reads an `.rda` by hand instead of through `file.db` can read an older copy; that is an audit bug.

Proof the index points at the newest copy (CONFIRMED data):

- `SequenceCore --latest-audit "<game>"`: `archives 38  checked 436,789  resident skipped 5,278  stale 0  missing 0`.
- `SequenceCore --archive-audit "<game>"` (independent re-merge, last wins): `file.db 442,067 live`, `merged 441,372
  live`, `missing in merge 0`, `virtual .a7m member 695`, `extra in merge 0`, `different location 0`, `resident skipped
  5,278`. The 695 `.a7m|member` records are virtual (`gamedata.data` / `rd3d.data` inside bundle archives, addressed by
  offset); every normal file agrees on archive, offset, stored size, size and flags.
- Island bundles and `_gamedata` pages per archive: data6 91 bundles / 68,802 pages; data11 13 / 8,358; data13 36 /
  12,806; data16 29 / 12,381; data21 16 / 2,032; data22 16 / 2,989; data24 56 / 20,113; data25 26 / 21,362; data27 5 /
  876; data29 1 / 6. **116** of the 301 islands have at least one page in an archive later than their bundle; no shipped
  field marks an archive as base or patch (positional only).
- Island origins (`--island-origin`): `moderate_3rdparty06_01` bundle data21 / pages data11 (no patch);
  `colony03_a01_01` data13/data13; `colony03_d_02` data13/data13; `colony01_m_06` data24/data24 (**patched**; control
  case, bundle and all 417 pages from data24, rendered from that entry).

Commands: `SequenceCore --db-info` (archives in order, per-archive live counts, duplicates), `--latest-audit`,
`--archive-audit`, `--island-origin "<game>" <island>`, `--verify-all` (all 442,067 records end to end). After a Steam
patch the new `file.db` is the only thing that changes; the viewer keeps no cache of old pages.

---
## 5. FileDB documents — dialects A and B

Primary: catalogue §1 (primitives, FNV-1a field ids, code defaults), §1a (dialect-A record stream, 3,621 records
byte-exact on the 685,240-byte root `gamedata.data`), §1b (`0x14009bf10` name table), §9/§9.1/§9.2 (dialect B, 6/6
samples exact). Older names: **V1 = dialect A**, **V2 = dialect B** (ENGINE-ARCHIVE, AGENT-ARCHIVE). The format has
**no magic**; it is recognised by its footer in `FileDb_ParseFooter` `0x140099120`. FileDBReader / `BBDom` /
`TypedDocument` / `FileDB` strings do not exist in the exe (those are the community tools' names).

### 5.1 Document object and entry points (CONFIRMED decompile)

Created by `FUN_1400982f0` (callers `CFileTree_Load`, `FUN_1411710e0`, `FUN_14072f230`, …), destroyed by `FUN_140098580`.
Mode byte `+0x40` (0 write, 1 read), byte buffer `+0x58`, cursor/size `+0x70`, two id/name tables `+0x48` and `+0x50`,
chunk stack `+0x90`. `FUN_1400988b0` creates the two dictionaries with bases **1** and **0x8000**
(`FUN_1400b18b0(…, 1)` / `FUN_1400b18b0(…, 0x8000)`). `rdsdk::CInOutBinary::ReadFromFile` `0x14009c4b0` (1,250 B)
is generic I/O + MD5 (`FUN_14009deb0`, `FUN_140159d10` hex-formats the MD5 via `144416a40/a90/8e0`, `FUN_14006c490` logs
it, size stored at `this+0x70`) — it proves nothing about the format (§C row 1).

| role | address |
|---|---|
| dialect-A chunk walk | `FUN_140098930` (called only from `0x140099120` at `140099240`, `14009932c`) |
| dialect-B tree normalisation | `FUN_140098b30` (no-sentinel branch `LAB_1400991c0`) + LEB128 `FUN_1400b2f00` (1–10 bytes) |
| name-table parsers | `FUN_14009bf10`, `FUN_14009c060` |
| select chunk by id / name | `FileDb_SelectChunk` `0x14009c350` (child id at `node+0x10` → `+4`) / `0x140099350` |
| chunk lookup | `FUN_14009c2d0` → `{u32 size; u16 id; u16 0; payload}` |
| name → id assign / lookup / insert | `FUN_1400b1cc0` / `FUN_1400b1f40` (`0xffffffff` absent) / `0x1400b2b40` |
| typed reads (size-checked) | `FUN_140099a40` bool (size 1), `FileDb_ReadByte` `0x14009b810` (size 1), `FUN_1400997c0` / `0x140099720` (4), `FUN_140099680` (8: `if (*chunk == 8) value = *(u64*)(chunk+8)`), `FileDb_ReadString` `0x14009dca0` / `FileDb_ReadStringField` `0x14009da60` (UTF-16, `*puVar3 >> 1` chars, payload at `+8`) |
| mapinfo / gamedata / MapTemplate | `FUN_1411710e0` (`mapinfo.info` / `*.a7minfo`), `FUN_14072f230` (`"gamedata.data"` `0x1450dda78`, ref `14072f29a`), `FUN_141171990` (`PlayableArea` `0x145150d90`, `GlobalAmbientName` `0x145150dd0`, `HasWater`, `HasTerrain`) |
| writers | `FileDb_WriteTag` `0x140098f20` (`(u64)id << 32`), `FileDb_WriteEnd` `0x140098ec0` (zero u64), `FUN_1400987a0` (`CONCAT24(id,size)`), `FUN_140098810` + `FUN_140099560` (payload + 1..7 pad), `FUN_140098e50` (named field), `FUN_1400a1c80` + `FUN_1400a2b00` (PathMap) |

### 5.2 Dialect A record stream (`file.db`, 139 large island `gamedata.data`)

```
record := u32 size ; u16 id ; u16 0      (8 bytes), value[size] padded to 8
next   = offset + 8 + ((size + 7) & ~7)
id == 0 -> end of level ; 1..0x7FFF -> tag (size 0 in every shipped record) ; 0x8000..0xFFFF -> attribute
```

Walker `FUN_140098930`: `uVar5 = puVar11[1]`, `uVar8 = *puVar11 & 7`, pop `param_1[0x12] -= 0x10` on id 0, link node
(`+0x18` first, `+0x20` last, `+0x28` count), push when `-1 < (short)id`; aborts when
`10000 < (param_1[0x12] - *plVar1 >> 4)` (depth ≤ **10,000**). **Attributes carry no type**: header `+6` is a hard 0
in every record; the reader picks the typed accessor and checks the size (§9.7). CONFIRMED.

### 5.3 Footers (three shapes)

| shape | where | layout | evidence |
|---|---|---|---|
| 24-byte, sentinel `0xFFFFFFFD` (−3) | `file.db`, colony01_d_06 `gamedata` | `-0x18` u32 0 · `-0x14` node count incl. root (`*(param_1+0x10) = max(N,1)`) · `-0x10` tag-table offset · `-0x0C` attribute-table offset · `-0x08` `8` (OPEN) · `-0x04` `-3` | `0x140099120` decompile (`(int)(uStack_28 >> 0x20) != -3`) + bytes |
| 16-byte, `0xFFFFFFFE` (−2) | root `gamedata.data` (moderate_3rdparty06_01) | `[n-16]` record end, `[n-12]` name-table offset, `[n-8]` 8, `[n-4]` −2 (`auVar1._12_4_ == -2`) | catalogue §1a |
| trailing u32 = name-table offset | dialect B (`.a7t` gamedata, `.a7tinfo`, `.tmc`, …) | §9.1 of the catalogue | catalogue §9.1; `colony01_m_01.a7tinfo` len 830, `u32 @ 826 = 0x291` |

Dialect-A table: `u32 count`, `u16 id[count]`, then `count` NUL-terminated single-byte names (`names[i] <-> ids[i]`).
Ids are a permutation (hash-map iteration order); tag and attribute id spaces are disjoint; tag id 1 is the implicit
root (`FileDbDocument.TagId("None") = 1`). There is **no version field and no checksum** in a document (absence
claim with stated scan: the byte walk starts at 0 with the first record). `FileDbDocument.Version` reports BBDom's
wrapper discriminator, not a file value.

### 5.4 Id allocation (write path, CONFIRMED)

`0x141ddecd0` (`"Vertices"` intern): `141ddf0c3 cmp` (miss) → `141ddf0cb mov rax,[rbx_1+0x48]` → `141ddf0d9` ++counter
→ `141ddf0ec call 0x1400b2b40` → `141ddf0f5 movzx …[var_70+0x30]`. Ids are sequential in first-insertion order from
`dict+0x48`; lookup `0x1400b1f40` is used for `"Vertices"` at `0x141ddf263`.

### 5.5 Byte-exact walks (CONFIRMED data)

| document | length | footer nodes | walked (+root) | body end = tag table | max depth | tags | attributes |
|---|---:|---:|---:|---:|---:|---:|---:|
| `maindata/file.db` | 589,185,296 | 6,650,774 | 6,650,773 + 1 | 589,185,016 | 28 | 1,106,453 | 5,544,320 |
| colony01_d_06 `gamedata` | 199,016 | 2,323 | 2,322 + 1 | 197,240 | 9 | 1,019 | 1,303 |

All 1,107,472 tag records have `size == 0`. Island values: `GlobalAmbientName = 0x8002` record at `0x20`:
`30 00 00 00 | 02 80 00 00 | 73 00 6f 00 …` = 48 B UTF-16 `"south_america_caribic_01"`; `FileVersion 0x8001` = 4 B
`08 00 00 00`; `PlayableArea 0x8003` = 16 B `0,0,128,128`; `WorldSize 0x8004` = 8 B `128,128`; `Width/Height
0x8005/0x8006` = 4 B `257`.

### 5.6 Dialect B body (also AGENT-ARCHIVE C.5)

`u16 id`: 0 → pop; `& 0x8000` → attribute with LEB128 length, payload, no padding; else open node. `FUN_140098b30`
re-emits each entry as `[u32 len][u16 id][u16 0] + payload + pad8`, so all accessors work unchanged. Check:
`colony01_m_01.a7tinfo` → `MapTemplate`, `Size = 80 06 00 00 80 06 00 00` (0x680, 0x680), `PlayableArea`
(200,200,1464,1464), `ElementCount = 13` = 13 `TemplateElement` nodes. `.a7t` `gamedata.data` (41,724,553 B): trailing
u32 `0x027CA4EE`, 91 node names (`GameSessionManager`, `SessionSettings`, `TerrainManager`, `HeightMap`, `IslandManager`).
The `0x07` count byte before the node-name group was inferred from a successful decode (now explained by the varint
count of catalogue §1b).

### 5.7 Island ambient by dialect

394 bundles (301 `.a7m` + 93 `.a7t`): 255 read as dialect B, 139 as dialect A, 0 unresolved, 11 ambient documents —
catalogue §9.3 (primary).

### 5.8 Bottom-line conformance tests

`data0.rda` header/chain/entries; `file.db` footer + name tables; `.a7t` = RDA with one `gamedata.data`; that
`gamedata.data`'s name table (91 nodes); `.a7tinfo` dialect-B tree with `ElementCount = 13`. Tools that reproduced them:
`%TEMP%\opencode\annore\rdascan.ps1`, `rdaextract.ps1`, `filedb_v2_parse.ps1` (task-only).

### 5.9 Our reader

`src/IslandEditor.Formats/FileDb/*` delegates the parse to the vendored `AnnoMods.BBDom.dll` (depended-on tool, not
modified). BBDom is consistent with §5 on every point: it round-trips all 301 island bundles byte-identically
(`FileDbDocument.Read` refuses a non-identical re-serialisation), produces the 442,067 `file.db` records, and the 93/176
session numbers hold. Verification run: `SequenceCore.exe --sessions` → `templates 93 elements 176 resolved 176 missing
0`, `island infos 301 source maps 301`; `IslandViewer.exe … moderate_3rdparty06_01 --dump-props` → 99 descriptors,
99 `.rdm`, 1,848 instances, 93,426 unique vertices / 88,873 triangles; instance-weighted 1,495,130 / 1,169,108; diffuse
99 resolved (psd → `<stem>_0.dds`). Built to `C:\Users\vadim\AppData\Local\Temp\opencode\annore\viewer_isl`.

---

## 6. The root `gamedata.data` opener and other document openers

Primary: catalogue §8 (`0x14072f230`, 8 stages). Additional openers: `.a7m` → `.a7minfo` `0x1411710e0` / `0x141188cf0`;
`rd3d.data` (UTF-16 `0x1450763e0`) opened at `0x1411764b6` in `FUN_1411763e0` (also refs `FUN_140288470`); island load
`rd3d::CSession::LoadIsland` `0x141dbeb20` (catalogue §7.1). Which dialect `rd3d.data` uses was not checked byte-wise
in these sources (§O).

---

## 7. Island and session containers

### 7.1 Members (CONFIRMED data, `RdaConsole members`, 394 containers, 0 failed)

Exactly two member names exist: `rd3d.data` 301 (one per island `.a7m`) and `gamedata.data` 394 (301 + 93 `.a7t`).
Islands are found **by content** (`src/IslandEditor.Sequence/IslandContainers.cs`): an RDA container whose members
include `rd3d.data` and `gamedata.data` → **301 island containers** (typed roots had reached 136, then 244).
Island folders derived from `.a7minfo` (`IslandFileAudit.IslandOwner`): **301 `.a7minfo` in 258 folders**; the old
regex `^(?<folder>.*?/(?:pool/[^/]+|_benchmark)/[^/]+)/` covered 243 and counted 81 `sessions/maps/pool` folders as
islands. Missed layouts: `dlc11/scenario03/sessions/islands/pool/<island>`, `sessions/islands/campaign/moderate/chapter01`,
`…/campaign/colony01/chapter03`, `dlc12/scenario04/sessions/islands/colony01/…`. `IslandViewer --list-islands` returns
300 playable + the fixture `data/sessions/_benchmark/islands/benchmark_island/`.

### 7.2 The triples

| | island `Y` | map (session) `X` |
|---|---|---|
| container | `.a7m` RDA: `gamedata.data` + `rd3d.data` | `.a7t` RDA: one zlib `gamedata.data`, **no `rd3d.data`** (92/92 under `maps/`, + benchmark = 93) |
| editor level | `.a7me` XML `<AnnoEditorLevel>` | `.a7te` XML `<AnnoEditorLevel>` (`FileVersion` 3, `Dimensions`, `ChunkSize` 64, chunk list) |
| info | `.a7minfo` dialect B: `MapSource/SourceMap` (→ own `.a7me`), `Version/VersionList`, `ObjectMetaInfo/SlotObjects` (`ObjectId(8)`, `ObjectGuid(4)`, `Position(12)`), `ActiveMapGrid` | `.a7tinfo` dialect B, root `MapTemplate` (`Size(8)`, `PlayableArea(16)`, `ElementCount(4)`, `TemplateElement/Element`) |

Samples: `moderate_ll_01.a7t` 209,537 B → member 47,467,930 B (stored 208,669, off 792); `.a7te` 29,182 B; `.a7tinfo`
1,300 B. `moderate_c_01.a7t` member `pos=792`, `csize=7,886,840`, `usize=41,724,553`; `colony01_m_01.a7t` 139,126 B,
member `csize=138,257`, `usize=31,339,861`. `moderate_c_01.a7te` `<X>1920</X>`, 25,692 B. Island `moderate_l_01`: `.a7m`
3,222,729 B (gamedata 1,852,314 + rd3d 11,038,181), `.a7me` 1,330 B, Dimensions 384, `WorldSize` = 384
(`1649267442048 = 384<<32 | 384`; map `8796093024256 = 2048<<32 | 2048`). `SequenceCore --archive` rejects `.a7te` /
`.a7tinfo` (`InvalidDataException`). The map `gamedata.data` names no island (146 nodes vs 8,449; one UTF-16 string
`Moderate_01_day_night`; `IslandManager` empty; 80 vs 147 ASCII strings; `WorldManager` 12 vs 1,044 nodes;
`SessionSoundManager` 3 vs 7,219); arrays `HeightMap(33570818)`, `WorldManager/Water` and `RiverGrid` `bits(524288)`,
`AreaIDs val(8388608)`, `SpawnAreaPoints` 48 slot ids. Largest: `colony01_l_01_dlc12enlarged.a7t` (53,993,312 B member,
22,069 nodes, 21,906 `AreaIDs`, 97 ASCII strings).

`.a7tinfo` element shapes (93 files, 176 island elements, 176 resolved): **A** `Position(8)`, `MapFilePath(128…146)`
UTF-16, `Rotation90(1)`, `IslandLabel`, `FertilityGuids`, `RandomizeFertilities(1)`, `MineSlotMapping`,
`RandomIslandConfig/value/{Type,Difficulty}` — 26 templates, the session → island link by path (e.g.
`colony01_l_01_dlc12enlarged.a7tinfo` → `data/dlc12/sessions/islands/pool/colony01/colony01_c_01/colony01_c_01.a7m`;
`moderate_c_01.a7tinfo` → `data/dlc01/sessions/islands/pool/moderate_c_01/moderate_c_01.a7m`, `continental_island`);
**B** `Position(8)`, `Size(2)`, `Difficulty`, `Config/Type[id(2)]` — 67, random-map pool, no island path; **C**
`Position(8)`, `Locked(1)`, `Size(2)` — in `_dlc12enlarged` templates. Of the 81 flagged folders 67 are B, 14 A. The
three map families are `NOT RENDER`/session-level; not needed to draw an island.

### 7.3 `.a7t` contents

Top level `GameSessionManager/...`: `SessionSettings` [`GlobalAmbientName`, `PlayableArea`]; `TerrainManager`
[`WorldSize`] / `TerrainManager/HeightMap` [`Width`, `Height`, `HeightMap` 15,870,978 B for moderate_corners_sm_01
(99,462 B compressed, 22,441,369 B)]; `AreaManagerData`, `IslandManager`, `SessionCoastManager`, `SpawnAreaPoints`,
`MinimapManager`; `SessionCameraManager/EditorSavedCameraStates` (`View` From/Up/Direction, `Projection` Flags/NearClip);
gameplay managers. Population: **93/93 templates carry `TerrainManager/HeightMap`, Width × Height × 2 = blob bytes in all
93** (u16 per vertex, no header). Session `WorldSize` (square): 2048 ×42, 1536 ×17, 2560 ×8, 1408 ×6,
2368/1664/1856/2176/2304 ×3, 1600/1920 ×2, 2240 ×1; grid 2·WorldSize+1 (1408 → 2817). The 2048 sessions match the
captured `cWaterInfoCoord` 1/2048; scale and GPU consumer: `water/ANNO1800-WATER.md` §S. Entry point
`rdgs::CSessionLoaderJob::LoadTemplate` `0x14072f8c0`.

**Consumer — CONFIRMED 2026-11-29.** `LoadTemplate` reaches `sub_14116df00` (call site `0x14116e700`) and
`sub_14116ed10` (`0x14116f49e`). They allocate `2·Width·Height` bytes and fill it through `sub_14118c410`,
which resolves `"HeightMap"` (`0x1450763f8`) and copies `count·2` bytes (`sub_140098810` for the streamed
case, `sub_14009c2d0` for the resident one). For procedural sessions the array is then permuted (mode 1:
Fisher–Yates with stride `width`) or mirrored (mode 2). Finally the values are scattered into the session
terrain's 16×16 pages: page index `((y>>4)·pagesX + (x>>4)) << 4` plus `[grid+0x10]`
(`0x14116eb14 shl rax,0x4` / `0x14116eb18 add rax,[rdx+0x10]`), node array at `page+8`
(`0x14116eb1c lea r13,[rax+0x8]`), node index `(y&15)·16 + (x&15)` (`0x14116ebe4 shl r15d,0x4`), written as a
`u16` (`0x14116ebfd mov word [rcx+rdx*2],ax`). So the `.a7t` blob is the session terrain's initial per-node
height array — the same array the terrain builder later consumes.

---

## 8. Families, census, audits

### 8.1 What ships

Primary: `readers/MAINDATA-CENSUS-2026-11-27.md`. The 2026-11-07 extension table (bytes and sample path per extension)
is kept in `readers/FORMAT-INVENTORY.md` (§N). `SequenceCore --verify-all "<game>" <csv>`: `files 442,067 ok 442,067
failed 0 bytes 80,587,678,611` (`%TEMP%\opencode\index-verify-2026-11-07.csv`) — reachability and integrity, not
per-format decode. Level-3 map (type → engine opener → our reader):

| type | files | engine | ours |
|---|---|---|---|
| `.dds` | 160,374 | by full path; `0x141db9090` | `Dds/*`, `Viewer/Assets/DdsTexture.cs`, `GpuTextureDecode.cs` |
| `.wem`/`.bnk` | 70,997 / 59 | Wwise IO hook `0x14401b400` | none |
| `.fxo`/`.fx`/`.fxh`/`.fxb` | 56,832 / 89 / 67 / 12 | `0x141e9b240` family (INFERRED) | `Formats/Effects/FxoDocument.cs`; fxb not read |
| `.ctt` | 52,547 | path `0x141dcfb40` | `Viewer/Terrain/*HeightPages*` |
| `.tmc` | 26,339 | `0x141ddcbe0` | `Formats/FileDb`, `Viewer/Terrain` |
| `.rdm` | 23,790 | `0x144287560` | `Viewer/Assets/RdmMesh*.cs` |
| `.cfg`/`.bfg` | 7,927 / 7,885 | `0x141e59210` .cfg→.bfg (LEA `0x141e59a29`) | `Viewer/ObjectConfig.cs`; `.bfg` `LowPolyData` (`readers/READER-LOWPOLYDATA.md`), binary `PropContainers` (checked on `barrel_pile_small_04`) |
| `.prp`/`.brp` | 3,405 / 3,424 | `0x141e919c0`, `0x141e91ed0` | `PropDescriptor.cs` |
| `.ifo`/`.fc` | 10,206 / 2,017 | `CGUIDVariation::GetFilenames` `0x140ca8960` | referenced only |
| `.rdp` | 307 | not found by extension | `Sequence/WaterfallEffect.cs` |
| `.a7m`/`.a7minfo`/`.a7me` | 301/301/258 | `0x1411710e0` | `Sequence/IslandScene*.cs`, `GameIsland.cs` |
| `.a7t`/`.a7te`/`.a7tinfo` | 93 each | `0x14072f8c0` | validation only |
| `.data` | 695 | `0x14009c4b0` | `Formats/FileDb/FileDbDocument.cs` |
| `.xml`/`.json` | 415 / 864 | mod loader `0x1400a3ac0`, settings `0x1403527c0` | various |
| `.png` | 979 | — | stb_image path |
| `.bk2`/`.bik` | 90 | `0x141ebd920` (INFERRED) | none |
| `.pfx` | 12 | `0x141e85590` (INFERRED) | path only |
| `.ani` | 30 | `0x141d0ccf0` (INFERRED) | none |
| (none) | 6,439 | — | not read |

### 8.2 Archive scan (2026-11-07, CONFIRMED data)

Commands: `SequenceCore --archive-files` (`docs/evidence/1800/audit/ARCHIVE-FILES-2026-11-07.csv`), `--island-files`
(`ISLAND-FILES-2026-11-07.csv`), `--xml-audit` (`XML-AUDIT-ALL-2026-11-07.csv`), `--verify-all`. Headline: 117
extensions, 121 families (`(none)` split by directory), READ 15, NOT RENDER 105, UNKNOWN 1, sample failures 0; no island
folder contains an unread family; every archive except `data0.rda` (5,384 files) has no unclassified family. Gates exit
1 on a new UNKNOWN (`PASS`/`FAIL`). Duplicate paths are invisible at this layer (`--latest-audit` covers them).

- The one UNKNOWN: `data/config/game/2052503.sp` (409 B, `8d 01 00 00 00 00 2f 73 57 2f 84 b1 …`, length prefix
  `0x18d` = 397 = 409 − 12; no `.sp`/`2052503` string among 110,261 raw-scanned exe strings). Stays UNKNOWN by exact path
  and length. **Compression/format tests (2026-11-28):** zlib, raw deflate, LZMA, bzip2, and raw LZ4 were tried at
  offsets 0–19; **none decoded**. The header is `0x18d` (397) + `0x0000` + `0x732f`; the payload is high-entropy
  with a zero tail. It is **not** an unread standard compression and has no traced reader; **NOT FOUND**.
  **2026-11-29 widening of the negative:** it is the only `.sp` in the install; the other files under
  `data/config/game/` are camera XMLs, `meta_background_camera.a6cam` and an all-comment `shortcuts.txt`
  (nothing references the number); the body `[12:]` also fails the RDA XOR keystream (0.51 printable) and
  every single-byte XOR (best 0.84 at key `0x60` is a distribution artefact, `'A'→'!'`); the header words are
  not `crc32`, `adler32` or `fnv1a32` of the body.
- Identified: `.rdp` 307 (54.7 MB, `<FrameCount>141</>` `<FrameTime>33.333332</>` …; 304 under
  `graphics/effects/particles/`, 3 `factory_11/excavator_*`; NOT RENDER, no particle pass); `.a6cam` 1 (6,764 B,
  `meta_background_camera.a6cam`, `02 00 01 80 0A "Sequence 2"`); `.g` 1 (1,994 B, `grammar TCD;`, `tcd.g`); `.bin` 17
  (31.2 MB): 15 × 512 B street masks (`quay.txt.bin` `00 03 00 03 01 00…`), infotips `export.bin` (1.98 MB,
  `04 00 00 00 01 80 00 00`), `lang.lm.bin` speech model (29.2 MB).
- `(none)` by directory: `data/ui/studio/generated/…` 6,357, `data/script/…` 56 (e.g. `fetch_macholib`),
  `data/config/defaultstamp/…` 16, `data/sound/stt/…` 7 (`mdef`), `data/config/http/…` 3.
- Lone binary siblings: `.brp` 3,424 (3,398 with `.prp`, 26 without — `rock_coast_01..03`, `rock_mountain_01..03`,
  `rocks_decoration_11`, `rocks_decoration_jungle_11`, `pebbles_01_64tris`, `sth_stone_01..05`, `rock_anno_union_01`,
  `dead_tree_snow_ground_01`, `tree_dead_stump_snow_01`, `bulb`, `fence_01/_02`, `pot_03/_04`, `umbrella_01`,
  `advertiser_atole`, `orchid_plant_small_01_01/_02_01`; `rock_coast_01.brp` 1,372 B is only `Prop/ProbeGrid`); `.bfg`
  7,885 (7,848 with `.cfg`, 37 without; sampled 2 of 37: `barrel_pile_01` 73 B, `wooden_box` 6,210 B — probe documents;
  `cultural_01_module_06test` 114,610 B and `colony_ship` 95,924 B not sampled). The viewer prints one
  `RenderOmission` for the `rock_coast_01..03` `.brp` fallback (39 events, `colony01_m_06` + `colony01_m_06_river_01`).
  `--island-refs`: 302 unresolved, none a `.brp`/`.bfg`.
- `gamedata.data` managers (`moderate_l_01`, 1,852,314 B): read — `AreaManagerData` (3 nodes; `GameDataTree`,
  `PropModels`), `TerrainManager` (2; `IslandGeometryAudit`), `SessionSettings` (1; `IslandAmbient`); not read —
  `SessionSoundManager` 4,910, `WorldManager` 59 (`StreetMap`, `Water`, `RiverGrid`, `EnvironmentGrid`),
  `AnimalManager` 33, `SpawnAreaPoints` 32, `SessionCameraManager` 20, `IrrigationManager` 4, `RegrowManager`,
  `SelectionManager`, `AreaIDs`. `WorldManager/Water` (land bit grid) unread by decision
  (`docs/anno1800/audit/VIEWER-VS-PREVIEW-AUDIT.md:339`, `PREVIEW-ISLAND-DATA.md:1074`).
- Limits: file-level, not field-level; `READ` = a reader exists for the family (mixed families: 65 of 864 `.json`
  Wwise metadata, 65 `.xml` soundbank documents, CEF `.png`).

### 8.3 Second-pass verification (same day)

Reproduced: 442,067 files / 80,587,678,611 B; 117 extensions; 0 shadowed paths; 301 `.a7minfo` in 258 folders; members
394/301. Findings and their resolution (`src/IslandEditor.Sequence/IslandFileAudit.cs`): A1 `archive -1` label
(`IslandFileAudit.cs:288-290`) → fixed, `archives 38 .rda + 5,278 file(s) resident in file.db`; A2 one-sample `(none)`
reason (`IslandFileAudit.cs:408,435`) → keyed on `(extension, pathClass)`; A3 gate could not fail
(`IslandFileAudit.cs:351,513`) → exit 1 on UNKNOWN; A4 prefix rules per bucket (`IslandFileAudit.cs:237-259`, Readers
consulted first `:229`) → same fix; A5 CSV column order → open; D1–D4 write-up statements → now true / fixed; D5
citation → `docs/anno1800/audit/VIEWER-VS-PREVIEW-AUDIT.md`. OK items: `IslandOwner` `:44-58`, member census `:398-404`,
extension fold `:405`. Literals: public magics (DDS, PNG, RIFX, KB2/BIK, PK, MZ, zlib `78 01/9C/DA`, `<?`/`<!`); FileDB
sniff `version 1..4` labelled `FileDB?`. S1: stale Debug `SequenceCore.dll` (09:06 vs 09:43) — rebuild before trusting.

### 8.4 File classes and which field names which file (2026-11-02, data)

Classes: asset definitions `data/config/export/main/asset/*.xml` 8 (515 MB); game config 2; engine settings 2; ambient
local 89 / global 27; material sets 19; `prop_sets.xml` 1 (62 KB); other engine config 140; island bundles
`pool/**/*.a7m` 127 (214 MB) + DLC 152 (154 MB); under `data/graphics/**` `.cfg` 3,360 (46 MB), `.prp` 1,525, `.rdm`
10,104 (617 MB), `.bfg` 3,315 (87 MB), `.ifo` 4,366 (17 MB); `.tmc` 26,339 (2.5 GB); `.ctt` 52,547 (3.4 GB); `.rdp` 307;
`.dds` 160,374 (37 GB); shaders 57,000; sound 71,259 (5.4 GB). Top folders: `sessions` 85,252, `sound` 71,259,
`shaders` 57,000, `graphics` 50,897, `ui` 43,005, `dlc06` 26,072, `dlc12` 24,888, `dlc03` 20,641.

Field → file: island ambient ← `GlobalAmbientName` (`ambientsettings/local|global/<name>.xml`, catalogue §9.3);
material set ← the island's `Terrain/MaterialSetFileName` (`material_sets/<name>.xml`); props ←
`prop_sets.xml`; camera ← fixed `data/config/game/camera.xml` (boot literal `0x50E0330`); island bundle ←
`data/sessions/islands/pool/<region>/<island>/<island>.a7m`; object parts ← the `.cfg`; terrain pages ← chunk
coordinates; sound ← `data/sound/generatedsoundbanks/windows/<lang>/*.bnk` + `.wem`. **Material-set trap:** of 19 files
most are developer leftovers (`terra_01.xml` Old World, `south_america_01.xml`, `colony02_01.xml`, `arctic_01_test.xml`;
leftovers `andre_wip.xml`, `a_test_01_bjoern.xml`, `a_test_rolf.xml`, `p_test_01.xml`, `splatting_test_01.xml`,
`terra_01_johannes_test.xml`, `terra_01_old.xml`, `terra_01_rolf_test.xml`, `terra_01_grit_test_01.xml`,
`terra_01_campaign_uncle.xml`, `terra_01_reu_michael.xml`, `terra_01_st.xml`, `southamerica_test.xml`,
`colony02_01_storyisland_03.xml`, `colony_02_dlc10_scenario02.xml`) — take the name from the island data, never the list.

### 8.5 `imageinfos.dat`

`data/config/engine/imageinfos/imageinfos.dat`, 305,856 B = 9,558 records × 32 B, no header (decoder
`tools/imageinfos.py`). Owner `rdsdk::CImageInfos` (ctor `FUN_141fccff0`, `GetInfo` `0x141fcdc60`, source
`D:\Projects\Anno7\Source\Components\RDSdk\Utility\ImageInfos.cpp`). Record = 8-byte **FNV-1a 64** key + 24-byte payload
(CONFIRMED from the default record `GetInfo` synthesises: `0x40012`, flags `(…& 0xc0404001) | 0x404001`, format byte
`0x1c`, `&= 0xf0000000`, size `(… & 0xf0000004) | 4` ×2). Data: `+0x08` 1,441 distinct (OPEN), `+0x0C` `0x00404001`,
`+0x10` DXGI 28 or 88, `+0x18`/`+0x1C` byte size (67,108,864 = 4096²·4; 33,554,432; 16,777,216; 9,533/9,558 divisible
by 4). Map: buckets `+0x10`, capacity `+0x18`, count `+0x20`; second table `+0x50`/`+0x68`. Key = UTF-8
(`WideCharToMultiByte(65001)` at `0x5e51272`) of a wide name built by `FUN_14274e1d0` (only caller of wrapper
`FUN_14421f370`) via `FUN_141177b00` from `obj+0x40` (`FUN_1400883d0`, `FUN_140088a30`, `FUN_140088700`), split on
`L"/_gamedata/"`; `FUN_14004ecc0` copy, `FUN_14007af20` length, `FUN_14004e610` find/erase.

**Key composition CONFIRMED (2026-11-28; re-verified 2026-11-29 on two known paths):**
`image_id = FNV-1a64(full shipped path, forward slashes, extension preserved)` — `data/ui/credits/logo_bink.png`
→ `dc6fe969679e8201`, `data/ui/runtimepng/static_session_arctic.png` → `91a2870e74ec078e`. Hashing **all 442,067** shipped paths (`SequenceCore --find "data/"`) with 10
spellings (full/relative/no-extension/basename/backslash/lower/upper) matched **422 of the 9,558 IDs**
exactly — e.g. `data/sessions/islands/pool/colony01/colony01_m_01/_gamedata/.../mapimage.png`,
`data/ui/credits/logo_bink.png`, `data/ui/runtimepng/static_session_arctic.png`. The remaining 9,136 IDs are
not in the archive path list (runtime/generated images or other variants). A fresh re-match (2026-11-28)
reproduces **422 / 9,136**; the unmatched records are **valid metadata** — tag `0x404001`, formats 28
(8,592) and 88 (544), and **non-zero sizes** (no zero placeholders) — so they are genuine records without a
file-backed path, not empty slots. The earlier 0-hit scan was `.dds`-only and missed the `.png`
session-map/UI images.

**`+0x08` stays UNKNOWN (2026-11-29).** The word behaves like a width in its high half for most records
(`size = (f8>>16)·h·4` fits 7,708/9,558; `·2` fits 8,365) but 1,193–1,850 records fit neither, and the low
half is not a height (594 distinct values). The consumer route is closed: `GetInfo 0x141fcdc60` has exactly
one caller, `sub_14421f370`, which is a debug stub (`breakpoint()`). Numbers in
`docs/evidence/ANNO1800-IMAGEINFOS-2026-11-29.md`.

**Payload semantics (2026-11-28).** The record's `+0x18/+0x1C` size is exactly `w*h*4` for format 28
(RGBA8) and `w*h*3` for format 88 on every matched and unmatched record (one 2.0-ratio anomaly). There are
no mips: the size is the base level only. The 422 file-backed and 9,136 file-less IDs obey the same rule, so
the 9,136 are valid **uncompressed-texture metadata** without an archive path, not placeholders. The
`+0x08` packed field yields `w = (v>>4)&0x3fff`, `h = v>>0x12`; `+0x0C` is always `0x00404001`.

### 8.6 Reader provenance (2026-11-07)

`RdaConsole list "<gameFolder>" --all`: 441,373 files, 115 extensions + 6,439 extension-less. Labels exe / spec /
shipped / tool / none. exe: `.dds` `0x141db9090`; `.ctt` `0x141dd11e0`, `GetHeight` `0x141dd8730`, `UploadPages`
`0x141dd41c0`, `Materialize` `0x141dd1b30`; `.tmc` `0x141ddcbe0`, `0x141e14700`, `0x141e280e0`, `0x141ddecd0`, stride
`141ddf2dd`, index `141cf8770`; `.rdm` `FUN_144286700`; `.prp` `0x141f05280`, `0x141ca9ff0`, `0x141cda081`; `.cfg`
`0x141d0a860`; `.png` stb_image (`"bad png sig"`, `"bad IHDR len"`, `"outofmem"`); `.a7m` FileDb + BBDom. spec: `.rda`,
`file.db` (`GameFileDatabase`). shipped: `.fx`/`.fxh`. `.fxo` 56,832 base / 605,409 all archives, tag list (`0x8001` name,
`0x8008` DXBC), 55,104 carry DXBC. Not read: `.wem`, `.ifo`, `.bfg`, `.brp` (`CLowPolyData` `0x141cd9050`), `.py`,
`.fc`, `.rdp`, `.a7me`, `.bk2`, `.bnk`, `.lua`, `.ani`, fonts — `readers/READER-UNREAD-FORMATS.md`. Held verifications:
63/63 `.ctt`, 26/26 `.tmc`; reader audit 300 PASS, 1 FINDING (benchmark fixture lacks `Terrain/MinMeshLevel`,
`HasMeshArray`); world sizes 64/128/192/256/320/384/768 (`audit/ALL-ISLAND-TESTS.md`,
`%TEMP%\opencode\island-material-all.csv`); 40/40 diffuse.

---

## 9. Loader map — file type → engine loader

### 9.1 Method and main finding (2026-11-24)

Raw PE byte scan for `.<ext>\0` ASCII/UTF-16 (scratch `scan2.py`), RIP-relative `LEA` (`48/4C 8D 05..3D`) to each
string, function via `.pdata`; `decomp --create` of `0x140ca8960`, `0x141e59210`, `0x141e914d0`, `0x1411710e0`. **No
central extension registry found** (LEA refs only): each extension feeds a subsystem path builder doing find/replace
(`FUN_140055750` find, `FUN_140054450` replace range, `FUN_1400525b0` replace pair — INFERRED names). E.g.
`0x141e59210` (2397 B) `.cfg` `0x145112640` → `.bfg` `0x145202a98`; `0x1411710e0` `.a7m` `0x145150d18` → `.a7minfo`
`0x145150d28`.

### 9.2 Table

| ext | string | function | role | label |
|---|---|---|---|---|
| .a7m/.a7minfo | `0x145150d18`/`0x145150d28` | `0x1411710e0` (761), `0x141188cf0` (738) | rename + FileDB open + `mapinfo.info`; LEA `0x141171137`, `0x141171169` | CONFIRMED path |
| .a7t/.a7tinfo | `0x1450ffb40` (`.a7tinfo` also `0x1450ffb28`) | `0x14072f8c0` LoadTemplate (3445), `0x141179dc0` `CMapGenerator::GetRandomTemplate`, `0x140263a60`, `0x140a71a50`, `FUN_14117a9b0` | template loader, LEA `0x14072f989` | CONFIRMED owner |
| .cfg/.ifo/.prp/.fc | `0x145112640/800/7f0/7e0` | `0x140ca8960` `GetFilenames` (1080) | companion names, LEA `0x140ca8a12`/`a25`/`a5a`/`c88` | CONFIRMED builder |
| .cfg→.bfg | `0x145202a98` | `0x141e59210` (`test_data/`), `0x141e5ed70` (127) | then `FUN_141f78490` (INFERRED load); LEA `0x141e59a29`, `0x141e5ed93` | CONFIRMED rename |
| .prp→.brp | `0x145202a88` | `0x141e919c0` (127), `0x141e91ed0` (1665) | LEA `0x141e919e3`, `0x141e923c9` | CONFIRMED |
| .rdm | `0x1451f6270`, `%ls_lod%u.rdm` `0x14520b640`, `_fusedprop%02d_lod%d.rdm` `0x1452021b0` | `0x141e914d0`, `0x141e7ec80`, `0x141df2d80` | LOD paths; LEA `0x141e9162f`, `0x141e7edeb`, `0x141df2e43` | CONFIRMED path |
| .ctt | `0x1452018d8` | `0x141dcfb40`, `0x141dd00d0` (writer), `0x141dd1d50` | `%ls%d/%d%s%d%s`; LEA `0x141dcfc40`, `0x141dd1d65` | CONFIRMED path |
| .tmc | `%ls%d/%d%s%d.tmc` `0x145201d38` | `0x141ddc8f0`, `0x141dde030`, `0x141dde330` | LEA `0x141ddc98b` | CONFIRMED path |
| .ifo | `0x145112800` | `0x140cadec0`, `0x141dff5a0` | LEA `0x140cadf22`, `0x141dff638` | INFERRED |
| underwater | `underwater.xml` | `0x141dedaa0` (5701) | `Objects/FileName/Chance/SplatHeightmaps`, LEA `0x141dee77d` | CONFIRMED strings |
| .fxo/.fx/.fxh | `0x14520b868`, `*.fxo` `0x14520bb10`, `.fxh` `0x145051208` | `0x141e9b240`, `0x141e9b580`, `0x141e9c410`, `0x141e9ca70`; `0x141e97d00`, `0x141e99440`, `0x141e9b040` | LEA `0x141e9b2ae`, `0x141e9b5c2` | INFERRED |
| .pfx | `data/config/engine/posteffects/*.pfx` | `0x141e85590` | LEA `0x141e855c7` | INFERRED |
| .wem/.bnk | `%u.wem` `0x1454993a0`, `%u.bnk` | `0x14401b400` `CAkIOHookBlockingImpl::Open` (also `0x14401a610`); `.bnk` `0x1449e9a10..` | LEA `0x14401b6f9`, `0x14401b700` | CONFIRMED |
| .bk2 | `0x14520d980` | `0x141ebd920`, `0x144228d30` | LEA `0x141ebda14` | INFERRED |
| .ani/.png | `0x1451f62d0` | `0x141d0ccf0` (`%ls_%04d.png`) | LEA `0x141d0ce36` | INFERRED |
| .png | `0x14509c348` | `0x1403cc520`, `0x140e38805`, `0x14276b280`, `0x14285c5c0` | UI | INFERRED |
| .xml | `0x1450510b8` | `0x1400a3ac0` (mod loader, `Load {} from {}`, `export.bin`), `0x1403527c0` | LEA `0x1400a485e` | INFERRED |
| .lua | `0x1450c8ff0` | `0x1407633e0`; `0x140f54b20` writer (`CGamePlayRecorder::SaveRecording`) | LEA `0x140f54bcf` | CONFIRMED writer |
| .fc | ASCII `0x1450647cc` | `0x140173e60`, `0x140174260` | LEA `0x140173ffe` | INFERRED |
| .dds | only full paths (`waves_small_xz.dds` in `0x141d16800`) | — | — | NOT FOUND keyed loader |
| .rdp, .data, .a7me, .pem, .fxb, .a6cam, .portraitcam | no bare string | — | — | NOT FOUND in scan |

### 9.3 Ours vs engine

Decoded: .a7m/.a7minfo/.a7me, .cfg, .prp, .brp, .rdm, .fxo, .dds, .png, .ctt, .tmc, .rdp, .a7tinfo, .pfx (profiles).
Engine loads, we list only: .bfg, .ifo, .fc, .a7t, .fxh, .wem/.bnk, .bk2, .ani, .lua, .fxb, .a6cam, .portraitcam, .pem.
OPEN: a per-extension resource factory; `.dds`/`.rdp` loader and `.ifo` parser by extension.

### 9.4 `SequenceCore --read-all` (2026-11-24)

`src/IslandEditor.Sequence/GameDocumentReader.cs`, `MaindataReader.cs`, `ReadAllCommand.cs`, `GameTree.cs`; format from
bytes; writes `formats.tsv`, `extensions.tsv`, `census.tsv`, `failures.tsv`. **442,067 files in 6 min 02 s, 8 failures**
(`%TEMP%\claude\read-all3`): DDS 160,374; FileDB 95,662 + 695 nested; RIFF:WAVE 71,000; CTT 52,547; PseudoXML 24,643;
RDM 23,790; PHX 6,357; Text 2,874; PythonBytecode 2,151; JSON 865; ~1,700 other named; Unknown 123 in 68 magics. The 8
failures: 7 HTML pages (`data/config/http`, `data/config/gui`) + `data/sound/stt/en-us/acoustics/noisedict`. Field
types are open: inferred schemas `IslandEditor.Formats/*.Schemas.*.xml` (359 paths from 93 islands, leads); of 132
island FileDB value paths without a type, 56 have a C# reader (`LowPolyData.cs`, `OcclusionProbeVolume.cs`), 76 none
(camera sequences, `SessionSettings/North|SouthAmbientName`, `Terrain/Levels/*/Nodes/*/MinY|MaxY|HasMesh`,
`Prop/ProbeGrid/Data/*/Irradiance*|SH`, `Objects/*/GroupName|InternalID|ParentID`, `MapTemplate` flags).

### 9.5 `SequenceCore --load` (`GameLoader.cs`, `LoadCommand.cs`)

Writes `references.tsv`, `unresolved.tsv`, `loaded.tsv`, `seeds.tsv`. Rules: Exact; TextureMip0 (`FUN_141ec11f0`,
`"%ls_%u.dds"` `0x14520d238`, index 0 from `FUN_141ebca50` `141ebd3c5 XOR R8D,R8D`); AssetGuid (`assets.xml`
`Asset/Values/Standard/GUID` → `Values/Object/Variations/Item/Filename`, all variations); AssetNoGraphic; NotFound /
GuidNotFound; and since 2026-11-29 the two name-typed ambient loads `AmbientName`
(`SessionSettings/GlobalAmbientName` → `AmbientLocalFile`, the document that carries the session's `<Water>` block)
and `AmbientGlobal` (`<GlobalName>` → `AmbientGlobalFile`). All-island run after the rule: 301/301 `AmbientName`,
301/301 `AmbientGlobal`, 149,503 files, 0 document errors; the one new NOT FOUND is the ambient's
`TempVignettePath` (`data/graphics/effects/vignette/vignette_heat wave.psd`, named by 75 local docs, no
`vignette_heat`/`effects/vignette` path in `file.db` — class 10, not water). Details:
`ANNO1800-13-WATER.md` §E4.6, `docs/evidence/ANNO1800-WATER-LOADER-AMBIENT-2026-11-29.md`. Nested documents: `GameSessionManager/AreaManagerData/None/Data` (FileDB v1) opened when bytes carry a
version sentinel or the sibling `ByteCount` equals the payload (`SizeField="ByteCount"`; test
`NestedV1DocumentOpensOnlyWhenByteCountMatches`). Gates: 136/136 (`data/sessions/islands/`) 64,307 files, refs 71,407
Exact, 83,245 TextureMip0, 110,512 AssetGuid, 5,334 AssetNoGraphic, 24 NotFound (12 names in 7 islands:
`rocks_coast/rock_coast_01..03.prp` with only `.brp`; `heavy_02/rdm/heavy_02_small_kettles.rdm` shipped as
`data/eoy21/.../heavy_02_small_kettles_lod0.rdm`; absent `world_fair_02_{diff,norm,metal}.psd`
(`campaign/buildings/uncle_island/construction_site.cfg`), `data/graphics/ui/placeholder/fishshoal *.cfg`); after
implicit loads 64,739 files, 272 implicit loads; after terrain pages 65,041; all roots 244/244, 115,014 files, 21 names
(81 refs; `%TEMP%\claude\load-all-islands`; `wall_top_trim_01.rdm` only `_lod0`–`_lod2`, `fortress_square_01_02` only
`_lod1`–`_lod4`, `bushes_africa/bushes_dry/bush_dry_small_03.prp` under `bushes/bushes_dry/`, `fireplace_02.cfg` only
`.prp`/`.brp`, `oilfire_anm.psd` nowhere); by content 301/301, 146,311 files, 24 names (`%TEMP%\claude\load-islands-auto`).
The object `guid` is int32 (`guid` 3 sites, `GUID` 41 at the 4-byte reader; `field_types.py`); 0 and −1 skipped.
Counted, not dropped: `relative-names.tsv` (46), `guid-valued-fields.tsv` (146 paths; `Residence7/ConsumptionStates`
holds real GUIDs such as 120016). Caps 1,024 / 2,048 and the 16-byte nested minimum removed.

### 9.6 Implicit loads and name rules

| load | evidence | in loader |
|---|---|---|
| `X.a7m` → `X.a7minfo` | `FUN_1411710e0` | yes |
| `<folder>/_gamedata/<name>/gamemapimage.png` | `FUN_141177b00`, `"/_gamedata/"` `0x145150e20`, `"/gamemapimage.png"` `0x145150df8` | yes |
| `SessionSettings/GlobalAmbientName` → `ambientsettings/local/<name>.xml` | `GamePathTable.AmbientLocalFile`; the ambient reader `FUN_141c70b20` reads the `<Water>` block (water doc §R1) | yes 2026-11-29 |
| ambient `<GlobalName>` → `ambientsettings/global/<name>.xml` | `GamePathTable.AmbientGlobalFile`; 1800 only (the 117 table has no global folder) | yes 2026-11-29 |
| `meshes/<level>/<x>x<y>.tmc` | `FUN_141ddc8f0`, `0x145201d38`; level `[RBX+0x14]` `141ddc966`, x `[RBX+0xc]` `141ddc96d`, y `[RBX+0x10]` `141ddc96a` | page rule §11.3 |
| `mapimage.png`, `activemapimage.png` | no literal | NOT FOUND |

`.prp` → `.brp`: `0x141e919c0` `FUN_1400525b0(str, ".prp", ".brp")` (`".prp"` `0x1451127f0`), unconditional; only caller
`0x141f051c7`; 3,405 `.prp`, 3,398 with `.brp`, 7 `.prp`-only, 26 `.brp`-only. `_lod<N>`: `0x141e7ec80(out,name,lod)`
cuts at `"_lod0."` `0x14520b630`, formats `"%ls_lod%u.rdm"` at `141e7edeb`; `0x141e7e8f0` rewrites `_lod1.`..`_lod4.`;
callers' first `lod` OPEN. DLC roots: `0x142046a60` stores 23 roots (`data/dlc01`–`dlc12`, `data/dm`, `cdlc04/05/06`,
`data/eoy21`, six unread) at `this+0x138`; search code not found; 28 archive roots hold `graphics/`. Templates from
`data/ENGINE-NAME-SITES.tsv`: `{}/rdm/{}_decal_detail{:0>2}_lod{}.rdm` at `0x141dfed15` (range of
`Config/ConfigOptimizer.cpp`, `rd3d::OptimizeFileConfig` `0x141df5250`, `rd3d::OptimizeProps` `0x141df4790`; 1,169
`.rdm`, 1,149 `.prp`, 1,148 `.brp`, 104 `.ifo`; build-time rule INFERRED); `data/ui/studio/generated/{}scene` /
`{}sceneconsole` (`0x1442357a5`, `0x144235805`, call `0x140411a30`; `0x14422a315`/`0x14422a193`; 177 / 77 files).
Session functions: `LoadIsland` `0x141dbeb20`, `DoFinalizeLoading` `0x141dbf970`, `ProcessResource` `0x141dbdec0`,
`SerializeBinary` `0x141dd6890`.

### 9.7 Field types from serializers

59 paths in `docs/anno1800/readers/data/ANNO1800-FIELD-TYPES-EXE.tsv` (embedded as `FieldTypeTable`). Typed readers
check the chunk size first: `CMP dword [RAX],0x4` at `0x140099780`, `0x2` at `0x1400998c1`, `0x1` at `0x140099aa1`,
`0x8` at `0x140238718`, `0x10` at `0x140926e18`. Typing by name is not the engine rule (`Position` is float2, float3
and int64 in different serializers); `tools/annore/field_types.py` is a search aid. Detailed section:
`ANNO1800-07-ISLAND-DOCUMENTS.md`.

### 9.8 Data → exe index

`docs/anno1800/readers/data/ANNO1800-DATA-EXE-INDEX.tsv` (`tools/annore/data_exe_index.py`, pefile + capstone, ~1 min,
426 MB peak): 12,822 names, 12,058 (94 %) at 31,805 sites; unlocated 580 pseudo-XML, 188 JSON, 40 FileDB
(`IsEnlargedTemplate`). Reproduced: `MinY`/`MaxY` → `0x140099860` (`0x141ddeb32`, `0x141ddeb48`), `HasMesh` →
`0x140099a40`, `DiffTexFileName` → `0x14009da60` (`0x141cd5221`), `GUID` → `0x140099720` (`0x14040d54c`),
`InternalID`/`ParentID` → `0x140708c60`, `VoxelSizeRS` → `0x140099ae0`. Most frequent: `0x140090840` (4,449),
`0x14008c250` (3,893), `0x14008b280` (3,317), `0x140090960` (1,173), `0x14008cbc0` (1,003), `0x140099720` (611),
`0x140099a40` (286). Skips printed (784 non-identifiers, 714 short names, 288 unnamed). Fix: one NUL + even offset now
finds `%ls_%u.dds` after `"%d\t\0"`; `--names <exe> <names.tsv> <out.tsv>` gives the containing function. Rebuild:
`python -I tools/annore/data_exe_index.py tools/Anno1800.exe <out.tsv> <census.tsv>...`.

### 9.9 Walls removed (2026-11-24/25)

Island filters `path.EndsWith(".a7m")` replaced in 21 places (`EditorLevelAudit`, `IslandDataAudit`,
`IslandGeometryAudit`, `IslandReferenceAudit`, `IslandScaleAudit`, `IslandWaterAudit`, `IslandWaterSplines`,
`WaterfallEffectAudit`, `LinkageAudit`, `IslandCorpus`, `ManagerCatalog`, `NameCatalog`, `LatestAuditCommand`,
`SceneCapture`, `DefaultSequence`, `StreamingSequence`, `IslandPortValidator`, `FolderIslandSource`, `IslandSelection`,
`IslandCatalog`, vegetation); kept rules: `.a7m` → `.a7minfo`, `ShippedPost` name from `FUN_141177b00`. Mesh-embedded
`.rdm` paths recorded as `RdmEmbedded` (13,142; 6,716 ship, 654 not; `dummy_andy/...`, `dummy/tim/...`, `dummy/david/...`,
`lp/...`; `flower_earth_diff.psd` in `grass_earth_02_lod0.rdm`, `grass_earth_04_lod0.rdm`,
`plant_underwater_moderate_02_lod0.rdm`, `dummy_andy/anno7_stuff/palmtree.psd`, `data/addon01/.../prop_atlas_2k_diff.psd|.jpg`;
`IslandSceneLoader.EmbeddedPaths`; one `RenderOmission` line; `addon01` → `dlc03` retracted as evidence). Further
items belong to other subsystems — §11.6.

---

## 10. Engine readers and tools named by log strings (2026-11-07)

Leads unless confirmed (strings in `.xtext`, `%TEMP%\opencode\annore\inventory\strings.tsv`):
`rdsdk::CInOutBinary::ReadFromFile` `0x145050dd8` (failure log, source `D:\Projects\Anno7\Source\Components\RDSdk\IO\InOutBinary.cpp`
`0x145050e00`, line `0x813`); `CResourceHandler::LoadResourceDirectImpl` `0x1452a1048`; `CEXRLoader::Load` `0x1452a6580`;
`rd3d::CTerrainIsland::SerializeBinary` `0x1452014f8` (confirmed, `readers/READER-RD3D-HEADER.md`);
`rd3d::CSession::LoadIsland` `0x1452010a8`; `halo::CSceneLoader::LoadSceneInternal` `0x1454c4d40`, `0x1454c4de0`;
`rdgs::CGameObjectMapSerializer::LoadBinaryAdd` `0x145112590` (confirmed, `readers/READER-GAMEDATA.md`);
`CGameSessionLoader::LoadGameSessionInternal` `0x1450c5d60`; `CMetaGameObjectManager::SerializeBinary` `0x1450f76b0`;
`CGUIDVariation::LoadFcFile` `0x145112930`; `CGameToolOneDataHelper::LoadScenario` / `LoadScenarioFinalize`
`0x1450ff2a0`, `0x1450ff268`; `CPostSequenceCompiler::ParseDefinesString` `0x14520f618`; `rdnet::CBufferedSerializer::Read`
`0x145057bd0`. In-exe tools: `CToolOneManager` `0x145077d30` (`SetVariable` `0x1450c9c18`, property `0x14516ab80`),
`CToolOneManagerTextSource` `0x145167ee8`, `0x145153148`; `CGameToolOneDataHelper` `0x1450fef18`; `Scenario3_Editor`
`0x14506df50`, `0x14506d79c`; `EditorObject` `0x1450d6218`, `AddToEditorObjectGrid` `0x1452f3258`,
`IncludeEditorObjects` `0x1450feb18`, `EditorSavedCameraStates` `0x1450e0eb8`, `EditorChunkID` `0x14510d938`,
`EditorFlag` `0x14510d948`; `OpenBuildTools` `0x145079580`, `ToggleBuildToolMode` `0x145079de8`;
`CTradeRoutesEditorObject` `0x1453e4e58`, `CSessionTransferEditorObject` `0x145443db8`; `Phoenix::Tools` `0x14504e7d8`.
Engine name: **RD3D** (`Anvil` 0 times in the exe).

---

## 11. Cross-subsystem facts carried from these sources (moved when the owning doc exists)

### 11.1 PseudoXML grammar (→ `ANNO1800-02-PSEUDOXML.md`; catalogue §6.5/§10 primary)

Tokeniser `FUN_14008eb40`: whitespace `{0x09,0x0A,0x0D,0x20}` (`0x100002600U` mask); tag `<`…first `>`; text up to `<`;
`<? … ?>` skipped; `![CDATA[` raw value (`LAB_14008ee40`); `[CDATA` + u32 LE length + payload (`0x14008f00c`–`0x14008f047`,
`0x14008f1a3`–`0x14008f261`, 48/48 payloads in 6 files, 2,324 `.rdp`/`.fc` 0 failures, 0x20000 block refill via
`stream->vtable[0x18]`); comments `!--` (`0x14008ca56` vs open `0x14008c915` / close `0x14008c908`); trailing `/`
arms a pending empty tag (`<Name/>` not equivalent, 0 occurrences). Counters `+0xa8`, `+0x128`, `+0x130`, `+0x134`.
Tree `FUN_14008c860` (called at `0x14008c8b9`): close iff token starts with `/` (`LAB_14008c908`), open
`LAB_14008c911`, last text wins, numbers via `strtod` (`FUN_14008bb90`), iterative, no depth bound (stack grown by
`FUN_140090f10`). Document `FUN_14008a4e0` (0x140 B): `+0x08/+0x10/+0x18` path vector, `+0x20` node, `+0x48` text/binary
(`FUN_14008c420`), `+0x91` read/write, `+0x138` stream; node 0x38 B (`&UNK_145050908`, name, value, length −1, first
child, next sibling, last child), pool `+0xd0`. Accessors `0x14008c250`, `0x14008b280`, `0x140077b40`, `0x140077d90`,
`0x1400903e0`, `0x14008a330`, `0x140090500`. Writer `FUN_141d0b460`: `"</"` `0x145050920`, `">\r\n"` `0x145050924`,
`"</>"` `0x145050930`, `"<"` `0x14504d33c`, `">"` `0x14504d348`, `&gt;` `0x14504d340`, `&amp;` `0x14504d360`. Shipped:
262/262 `.prp` close `</>`, `<Materials>` 262/262, depth 4; `.cfg` 2 of 7,927 (`airship.cfg` 86,544 B, `clipper.cfg`
104,410 B) named close, depth 7. Code fixes: `PropNode.Parse` `tag.StartsWith('/')` (`FailureMarkers.cs:167`);
`PropDescriptor.Read` accepts `<Material>`, `ReadMaterial`.

### 11.2 `.prp` / `.cfg` / `.ifo` / `.fc` readers (→ `ANNO1800-03-CFG-OBJECT-CONFIG.md`)

`.prp` `Prop` serialiser `0x141f05280` (`+0x91`): `Type` `0x145058714` vs 9-entry table `0x1451f17f0` (`SimplePBR, Plant,
Grass, Pebble, Arctic, Decal, Terrain, "Decal Detail", Impostor`, default 9, `+0x18`); `VertexFormat` `0x1451eabd8`
`+0x238`; `MeshFileName` `0x145210458` `+0x48`; `AlwaysVisible` `0x1451eb220`, `Indestructible` `0x145210468`,
`ForceHighResShadow` `0x1452103f8`, `ForceZPrePass` `0x145210410`, `EnableReflection` `0x145210420` (bits 0–4 of
`+0x21`); `Material` `0x1451f5dd8` then `Materials` `0x145173f50`; `Colors` `0x1451ea3dc`, `Count` `0x145070220`
`+0x260`, `Color%d.r/.g/.b` `0x1451ea3d0`/`0x1451e9fa8`/`0x1451e9f98` (w `0x3f800000`). Flags `0x141ca9ff0`: `cOpacity`
`0x1451eabf8` `+0x60`, `DIFFUSE_ENABLED` `0x1451eac70`, `cModelDiffTex` `0x1451ea598`, `HEIGHT_MAP_ENABLED`
`0x1451eac58`, `USE_DISPLACEMENT_MAPPING` `0x1451eac98`, `ALPHA_BLEND_ENABLED` `0x1451eac80`. Loaders `0x141d0a860`
(material set), `0x141edac80` (prop model). Text census: `SequenceCore --xml-census` (`Sequence/XmlCensus.cs`) 23,906
files, 0 failures, 2,177 paths (`readers/data/ANNO1800-TEXT-FORMAT-CENSUS-2026-11-24.tsv`): `.cfg` 808, `.prp` 234,
`.ifo` 144, `.fc` 967, `.a7te` 12, `.a7me` 12. `.ifo` 10,204/10,206 carry `Info/BoundingBox`/`MeshBoundingBox`.
`LoadFcFile` `0x140ca74f0` (refs `0x140ca7861`, `0x140ca7b45`): `FUN_14007ee90` open, `.ifo` → `0x140ca9660` (call
`0x140ca7679`), `.fc` → `0x140cab680` (`0x140ca77ea`), then `0x140cac0e0`, `0x140cab4a0`; other callers of
`0x140ca9660`: `0x140ca6af0` (ctor, vtable `0x14511b430`), `0x140ca7ed0`, `0x140ca8fa0`. `.ifo` parser (`Info`
`0x145096790`, `FUN_1443d8d00`): `BoundingBox` `0x145112900` (`0x140ca98ac`) → `0x140cab8f0` → `+0x358`, sphere
`+0x348`/`+0x354`; `MeshBoundingBox` `0x145112970` (`0x140ca9993`) → `+0x39c`; `DisableFeedbackArea` `0x145112980`
(`FUN_14008be00`); `IntersectBox` `0x145112958` → `+0x68` stride `0x44`; `Dummy` `0x145112968` → `0x140cac150`, `+0x2b0`,
`0x14402c6d0`; blockers `0x1451126e0`…`0x145112790` (`FUN_140cac2e0`); `Sequence` `0x1450dcc00` (`Looped` `0x1451127e8`).
Box (0x44): Position (`0x145050fa8`), Extents (`0x1451129e0`), min/max axis-aligned, Rotation (`0x145102b20`, defaults
`0x145e64e7c..84`), yaw. Second serializer `0x141dff700` (refs `0x141dff730`, `0x141dff743`; caller `0x141e91a40`)
INFERRED exporter. `.fc` `0x140cab680`: `DummyRoot` `0x1451129c0` → `FUN_140cbb400` `+0x2c8`; `SplineData` `0x1451129d0`
→ `FUN_140ce7230` `+0x330`; `FeedbackDefinition` `0x1451129a8` → vtable `0x14549a968` `+0x340`, `0x140cc91f0`
(`hasValue` `0x145112a28`) → `0x14402ca20`: `FeedbackConfigs` `0x14549ab68` (`FUN_1440374b0`), `ValidSequenceIDs`
`0x14549abe8` (`FUN_141c27560`); `ActorNames` NOT FOUND. Post-load `FUN_140cae1c0`, `FUN_140cabe00`, name map `+0x270`;
`shootFront/Left/Right/Turret` `0x1451127c0/d0/a0/b0`, lists at `+0x2d0`. `SequenceData` `0x1410af0c0` (tag
`0x1451440a8`) → `0x14106a1c0`: `CurrentSequenceID` `0x145144078` (−1), `CurrentSequenceSpeed` `0x145144198` (1.0),
`CurrentSequenceStartTime` `0x145144178`, `IdleSequenceID` `0x145144168`, `Dirty`. Getters `0x1423fc340`, `0x1423fc350`,
`0x142839400` ICF-folded; `movss [reg+0x354]` at `0x141e61782`, `0x141ed3959`, `0x1446a1345` unclassified; consumer
UNKNOWN (next: callers of `0x1423fc340` in `0x14286a000..0x142876000`). Project `ghproj_ifo`.

### 11.3 Terrain page requests (→ `ANNO1800-08` / `-09`)

`FUN_141ddcd00` requests every `.tmc` page of level L (`FUN_141dde030(this,x,y,L,force=1)`) when
`(int)((NodeSize << L) * UnitScale + 0.5) >= 0x80` (`0x141ddcdf7 MOV EAX,[R8+0xac]`, `MULSS [R8+0xb0]`, 0.5 at
`0x14550d700`, `0x141ddce1a CMP EAX,0x80`) or L is last (`0x141ddce21`..`0x141ddce27`); separator `"x"` at `0x1452018e4`;
others streamed (`FUN_141de252a`, ≤ 3 in flight). Page grid = `ceil(LevelSizeX / NodesPerMeshCluster)` ×
`ceil(LevelSizeZ / …)` on 6 islands; `FUN_141ddc8f0` runs in the destructor. `NodeSize` 32, `UnitScale` 0.03125 →
levels 7+ whole (moderate_l_01: 7, 8, 9); 302 whole-level pages, 948 streamed levels. Level 0 of `moderate_l_01`
`HasMeshArray` 384×384 bits vs 12×12 pages.

### 11.4 FileDBReader schemas and the two height maps (→ `ANNO1800-07` / `-09`)

Community schemas (`jakobharder.anno-modding-tools-2.3.1\external\FileDBReader\FileFormats\`, 14: `a7tinfo.xml`,
`ctt.xml`, `FcFile.xml`, `FcFile_2070.xml`, `infotip.xml`, `infotip_117.xml`, `internalfiledbtest.xml`,
`Island_Gamedata.xml`, `Island_Gamedata_V2.xml`, `Island_RD3D.xml`, `listtest.xml`, `map_Gamedata.xml`, `rdp.xml`,
`tmc.xml`) — leads. `ctt.xml`: `Downsampled/map` UInt16 (fixed our Int16 bug: page `3x5` of moderate_3rdparty06_01 range
31,535 … 37,847; before `-32768 … 1460`, after `-1906 … 5636`; page `0x3` `-2080 … -7` unchanged), `Data/map` Byte,
`ScaleFactor` Single. `tmc.xml`: `FileName`, `PositionsXZ`, `RotationsY`, `Coverages`, `UsedMaterialBits`, `Indices`,
`Vertices` Int16. `Island_RD3D.xml`: maps Int16 except `Flags` Byte; `MaterialSetFileName` UTF-16 (absent on 98
islands → `terra_01.xml`; 203 name it; `IslandSceneLoader.cs:497-502`, `SequenceVerification.cs:90`); `MaterialIDs2` /
`MaterialAlphas2` Int32; `UnitScale`; `UsingSplitImageHeightMaps`; `AdaptTerrainHeight`. `Island_Gamedata_V2.xml` (5,686
B): `GlobalAmbientName`, `VegetationPropSetName` UTF-8, `HeightMap/HeightMap` UInt16 (132,098 B = 66,049 = 257×257),
`WorldSize`, `PlayableArea`, `AreaManagerData/None/Data` internally compressed (Version 1; 44 managers, `MANAGERS-ALL.md`),
camera sequences (`Sequence/Name`, `AllKeyframes`, `TangentIn`, `TangentOut`, `View/*`, `Projection/NearClip`,
`BreakableFirstLastTangents`, `SameWeightFirstLastTangents`). gamedata `TerrainManager/HeightMap` ≠ rd3d
`Terrain/CoarseHeightMap/map` (66,023 of 66,049 differ; deltas 1025 × 10,800, 1024 × 2,299, 1023 × 1,164, range −2,538 …
+2,048); rd3d is the runtime source (`SerializeBinary` from `island+0x270`).

### 11.5 Cached `rd3d.xml` and %APPDATA% sweep (→ `ANNO1800-07`)

No game data in `%APPDATA%`/`%LOCALAPPDATA%` (our `Anno1800IslandTool\settings.json` 6,936 B, caches, 14 zips ~939 MB,
`anno2070-to-117` 1,955 files 2.56 GB); game log in `%USERPROFILE%\OneDrive\Documents\Anno 1800\log\`. Settings:
`qualityPreset Ultra`, water 2, lighting 3, shadow 4, terrain 2, texture 2, AA 1, smaa 1, shader 2, post 1, vSync 1,
object 4, viewDistance 4, fsr 0, feedback 4. Cached `rd3d.xml` (2,614,890 chars, moderate_3rdparty06_01, our own output —
corroboration only): `GritMapWidth/Height` 256, `PageSize` 512, `MinMeshLevel` 2, `TintPageSize` 512,
`NodesPerMeshCluster` 32, `HeightPageBorderTexels` 8, `NodeSizeWS` 1, 8 `Levels`, `MaterialIDs2` (e.g. 936311777),
`TintsMap` 128², `GritMap2`/`SlushMap` 64² (4 int16), `ActiveMap` 16², `CoarseHeightMap` 257² int16, `WaterInfos` /
`WaterFlow` 64² × 2 int16 (`-1 0`, `-31355 255`), `PropGrid` ~120 `.prp`, ~1,900 instances; no `Deltas`,
`Downsampled`, `QuantBits`, `ScaleFactor`.

### 11.6 Other items from MAINDATA-MAP Level 7

- PHX (→ `ANNO1800-21`): `src/IslandEditor.Sequence/PhxReader.cs`; `PHX` + kind (pool `0x1454b0230`); ids at `0x11`,
  `0x65`; strings `<u32 crc32><u8 len><0x01><text>` (`FUN_1442bffd0`, table `0x1454a1c50`, poly `0xEDB88320`, entry 1
  `0x77073096`); refs `<u8 X><0x01><u32 id><GUID>`; template `0x1454cfbf8`; 6,357 templates, 16 kinds, 57,810 refs,
  57,781 match, 29 mismatches (`PHXWI` → `PHXTS`, `cd6d9d63`); 3,185 self refs; `PHXFT` 6/6, `PHXTS` 11/11; 33,396
  unfollowed GUIDs.
- Engine defaults (→ `ANNO1800-07`): `LowPolyData` `MaxUV` (0,0) from R9 (`0x141cd52ca`–`0x141cd52d0`);
  `OcclusionProbeVolume` zeros as `FUN_141efc0e0` (`0x141cf1a70`, `[RBP-0x49]` `0x141efc130`/`0x141efc134`, XMM3
  `0x141efc15d`); 24 grids without `GridOriginRS`.
- `TERRAIN_BAKED_TEX_SIZE` (→ `ANNO1800-10`): `--fxo-audit` 56,832, 288 variants each of `terrain`, `terrain_arctic`,
  `terrain_africa` = 512; `Viewer/Terrain/ShippedTerrainDefines.cs`, `FxoFamily.ValuesOf`, `NF-TERRAIN-BAKE-SIZE`,
  `ISLAND_SHIPPED_TERRAIN=1`, `..._8bff39b8..._33cd28f1....fxo`.
- `data/...` literals (→ `ANNO1800-25`): 65 in `src/`: 31 exact, 7 prefixes, 27 absent; `blue_noise_32.png`
  `0x14520a9c0` (loaded `0x141e66874`) → `blue_noise_32_0.dds`, `IslandRenderDependencies.BlueNoiseEnginePath`,
  `Core/Games/EngineTextureName`, `EngineWaterTextures.Read`; Anno 117 strings `noise_3d.dds` `0x145595e30`,
  `waves_small_y.dds` `0x145597c60`, `foam01.psd` `0x14559cfa0`, `noise01.png` `0x145595f20`, `noise_tex_3_16.png`
  `0x145595ea0`, 117 format `%ls%d/%ls.dds` `0x14557d860` (see `docs/anno117/`), `GameProfile.Paths.EngineTextures.Noise3D`;
  `water_ocean.fx` no exe string; `GameLoader.EmbeddedPaths` pattern open; tool chrome in `SettingsDump`,
  `IslandFileAudit`.
- Placeholder visibility (→ `ANNO1800-12`): `IslandPlacementAssets.IsDevPlaceholderPath` removed (397 files in
  `data/graphics/ui/placeholder/`: 52 `.cfg`, 52 `.bfg`, 52 `.ifo`, 235 `.dds`, 6 `.rdm`; `herd_goat.cfg` 135 refs,
  `herd_deer.cfg` 128); `source.TryFind`; `Sequence/AssetMeshVisibility.cs`: `constraint_dummy.cfg` GUID 101476
  `S03_Letter1_Spawnpoint` `InitialVisibility 0` (`properties-toolone.xml`), `herd_dolphin.cfg` GUID 1001792 `FishShoal`,
  `OnlyVisibleInEditor 1`; reads in `0x1422b25a0` (`0x1422b2831` string `0x1452e68f0`, `0x1422b2971` `0x1452e6928`, via
  `0x140077d90`, `R9 = 0`); 15 templates, 470 / 73 assets; order INFERRED.
- Game-log `.psd` failures (`data/maps/grass_02_norm.psd`, `water_plane_01_norm.psd`) are wrong-folder references;
  stems ship as `data/cdlc12/graphics/buildings/ornamental/grass_system/maps/grass_02_norm_0.dds`,
  `data/graphics/effects/water/water_plane_01_norm_0.dds`.
- Waterfall emitters (→ water / `ANNO1800-11`): `WaterfallScene` now `position + R * (offset * scale)`; offsets up to
  (0.27, 7.28, 0) (`waterfall_01.cfg`); `colony01_c_01` 230 objects (GUID 100961), tilt 44.6°; error median 0.97 m, p90
  4.0 m, max 20.1 m (object at (306.4, 22.8, 491.9), scale 3.63); knots within 7.1 m (median 1.45 m);
  `docs/evidence/1800/screens-2026-11-25/waterfall-worst-before-after.png`.

### 11.7 Prop tasks and gates from VERIFY-ARCHIVE-SCAN (→ `ANNO1800-12-PROPS-RENDER.md`)

P1 partial: `PropModels.cs:209-221` binds normal only with `NORMAL_ENABLED` (`PropDescriptor.cs:133`), logs
`PropModels.cs:243`; glow `PropDescriptor.cs:127`, `Dx12Viewer.cs:4656-4664`; not done `PlacementGraphic.cs:214`;
`cEmissiveColor` default 0 (`PropDescriptor.cs:128`) vs 2.0 (`model_materials.fxh:277-286`); stale omission
`PropDescriptor.cs:182`. P2 not done (`PropModels.cs:223-236`, `PropModels.cs:577`). P3 `PropUnresolved` not shown. P4 no
`prop_sets` line (`TerrainMaterialColors.cs:795`). `SpawnAreaPoints` only in `GameProfiles.cs:20`. Gates then:
`--scan-placements` 301 islands 0 failed; render gate 299/300 (not re-run); omission compare not run.

---

## 12. Address index (containers)

```
RDA      0x140076d80 header  0x140076ea0 next block  0x140076f80 load block  0x14007e480 directory
         0x14007f5f0 mount   0x14007f870 mount-ex/read  0x14007fd40 3rd magic site  0x145050360 magic
         0x14006ba80 xor  0x140093560/0x140166520 block zlib  0x1400935e0/0x1401667d0 entry zlib
VFS      0x1400e0db0 boot  0x14007d2a0 CFileTree_Load  0x14007db50 ReadSections  0x14007d080 ArchiveFiles_At
         0x14009f700 insert  0x14009fb60 find  0x140080910 stat  0x140080500 exists  0x140080e20 size
         0x140080740 open  0x140080f30 strict lookup  0x140074e00 read  0x14007f290  0x140077110 flags
FileDB   0x1400982f0 ctor  0x14009c4b0 ReadFromFile(+MD5)  0x140099120 footer  0x140098930 A walk
         0x140098b30 B parse  0x1400b2f00 varint  0x14009bf10/0x14009c060 tables  0x1400988b0 dicts
         0x14009c350 select  0x14009c2d0 chunk  0x1400b1cc0/0x1400b1f40/0x1400b2b40 intern/lookup/insert
         0x140098f20/0x140098ec0 writers  0x14072f230 gamedata.data  0x1411710e0 a7minfo
```

---

## C. Corrections

| # | older claim | newer claim (kept) | evidence that decided | dates |
|---|---|---|---|---|
| 1 | `0x14009c4b0` `ReadFromFile` is the FileDB format evidence | it is file I/O + MD5 only; the format readers are `FileDb_*` `0x140098ec0…0x14009dca0` | full decompile of `0x14009c4b0` (READER-FILEDB §1.1) | project cite → 2026-11-08 |
| 2 | AGENT-ARCHIVE: `file.db` footer `0x231e3ff8` = field table, `0x231e4050` = section table; `0x00657b96` and the `8` unexplained | `0x231e3ff8` = tag table (`ArchiveMap…`), `0x231e4050` = attribute table (`FileName…`); `0x00657b96` = node count 6,650,774 (walk reproduces it); `8` = the **v2/v3 footer tag**: the loader tests only the high dword of the u64 at `len-8` for the −3/−2 sentinel (`0x140099160 shr rax,0x20` / `0x140099164 cmp eax,0xfffffffd`; `0x1400991e1 cmp eax,0xfffffffe`), and the low dword is the literal `8` in every shipped document; the C# requires it (`FooterWord`, `DetectVersion`) to tell v2/v3 from v1, whose last u32 is a table offset | bytes of both tables + byte walk + `0x140099120` | 2026-11-06 → 2026-11-29 |
| 3 | ENGINE-BOOT-ORDER §4.3: entry `+0x18` = ModificationTime, `+0x20` = UncompressedSize | `+0x18` = UncompressedSize; `+0x20` likely ModificationTime (INFERRED) | `0x14007f8c4`, `0x14007fa0c`, memcpy length, `0x14007f62a` | 2026-11-07 → 2026-11-08 |
| 4 | MODLOADER: entry `+0x10` = data offset | `+0x08` Position, `+0x10` CompressedSize | `0x14007fa10` Seek(`+0x08`), `0x14007f8bc` | 2026-11-07 → 2026-11-08 |
| 5 | ARCHIVE-PATH-CANDIDATES: `0x14007fd40` "known header writer" (memset 0x318 + magic); AGENT-ARCHIVE: open path + RDA probe; catalogue: located, not read | **WRITER — the save arm**, not an open path: `0x140080124 lea r9,[rel 0x145050360]` feeds `sprintf_s(header, 0x104, "%s", …)` at `0x14008013b`, then `0x140080152 call [rax+0x10]` writes the 0x318 header; caller `0x14007f3e0` logs `u"WRITE (R): '"` before `0x14007f551 call`. A writer therefore does ship, so the old §2.6 "no RDA writer" was wrong; the *multi-entry* packer is still external (`0x140076702 mov [rcx+0x3c4],1`) | `FUN_140076a10` entry stores, `FUN_14007fd40` descriptor writes, caller log string — BN 2026-11-29 | 2026-11-06 / 11-09 / 11-24 → **resolved 2026-11-29** |
| 6 | MAINDATA-CENSUS: dialect B "framing not yet decoded"; `.a7minfo`, `.bfg`, `.brp` as dialect A | dialect B decoded; `.a7minfo` / `.bfg` / `.brp` are dialect B (6/6 exact) | catalogue §9/§9.1 (2026-11-27) | 2026-11-26 → 2026-11-27 |
| 7 | catalogue §1a: `0x140098b30` is the record parser every FileDB document goes through; its `short` read unexplained | dialect A (8-byte framing) is walked by `0x140098930`; `0x140098b30` is the dialect-B (u16 + varint) normaliser — INFERRED resolution of the catalogue's open note | READER-FILEDB §1.5 decompile; AGENT-ARCHIVE C.1/C.5; catalogue §9 | 2026-11-08 / 2026-11-27 |
| 8 | READER-FILEDB/AGENT-ARCHIVE: dialect-A tables read by `0x14009c060` (u32 count); AGENT-ARCHIVE: dialect B table 1 by `0x14009bf10`, table 2 by `0x14009c060`; catalogue §9.1: `0x14009bf10` twice | **both tables of a v2/v3 document go through `0x14009c060`**: the −3 branch is `0x1400991b5 jmp 0x1400991f2` → `0x140099217 call sub_14009c060` (tag) and `0x140099232 call sub_14009c060` (attribute); the −2 branch joins the same label at `0x1400991e6`. `0x14009bf10` is the **v1 fallback** (`0x14009924a cmp edi,0x18` / `0x140099253 mov esi,[rcx+rdx-4]` falls through to `0x140099270` → `0x14009928e`, `0x1400992b8`); the `-1` arm at `0x1400991bb` is unreachable in this function. The earlier "table 1 by `0x14009bf10`" reading was that v1 arm | `0x140099120` disassembly, call sites and jump targets | 2026-11-06 → 2026-11-29 |
| 9 | ENGINE-ARCHIVE/AGENT-ARCHIVE: zlib = `0x140093560` → `0x140166520`; ENGINE-SEQUENCE: `0x1400935e0` → `0x1401667d0` | both kept: block inflate (`Rda_LoadBlock`, `0x1400770f2`) vs entry inflate (`0x140077212`) — two call paths, INFERRED distinct helpers | call sites differ | 2026-11-03/06 → 2026-11-08 |
| 10 | AGENT-ARCHIVE: srand/rand identification inferred | CONFIRMED: `rand` = MSVC LCG `0x343FD`/`0x269EC3` | ENGINE-SEQUENCE §4.6, MODLOADER block-decode table | 2026-11-06 → 2026-11-07 |
| 11 | ARCHIVE-PATH-CANDIDATES §8.2: descriptor field meanings not established | flags / count / csize / usize / next verified on `data0.rda` | AGENT-ARCHIVE A.3 byte chain | 2026-11-09 (scan was file-only) |
| 12 | READER-FILEDB: `0x1400e0450` = `LoadFileWithHash` (1-byte thunk) | `rdgc::CGameClient::CheckFileIntegrity` (0x955 B, reports corruption) | strings at `0x1400e0849/0x1400e0862`, `0x1400e0d85` | 2026-11-08 → 2026-11-09 |
| 13 | ENGINE-FILE-RULES: ambient → `ambientsettings/local/<name>.xml`, 301/301; 279 bundles | 394 bundles → 11 documents in `local|global`; 301 island containers by content | catalogue §9.3; §7.1 | 2026-11-02 → 2026-11-27 |
| 14 | ARCHIVE-SCAN/VERIFY: "39 archives"; NOT RENDER 101; "121 families" absent | 38 `.rda` + 5,278 resident; 117 extensions / 121 families / NOT RENDER 105 after the fix | reruns (§8.3) | 2026-11-07 |
| 15 | SESSION-MAP: `MapTemplate/PlayableArea(16)` = 4 floats (meaning open) | **4 × Int32 = a rectangle `(x0, y0, x1, y1)` in cells** — the engine computes a playable area as `(maxX−minX)·(maxY−minY)`, not as a width·height product: session rect `+0x88..+0x94` (`0x14028a068 sub ebx,[rcx+0x8c]` / `0x14028a074 sub eax,[rcx+0x88]` / `0x14028a07a imul ebx,eax`) and per-region rects `+0x50..+0x5c` (`0x14028a0af sub edx,[r8+0x54]` / `0x14028a0b7 sub ecx,[r8+0x50]` / `0x14028a0bb imul edx,ecx`), both feeding `"PlayableArea / Session Size Ratio"`. The attribute is copied verbatim into the map-template object at `+0x60` (`0x141174910 lea r8,[r14+0x60]`). The `(x,y,w,h)` reading is excluded by the subtractions | `0x140289780` (`sub_140289780`) + `0x1411748d0`; matches `ANNO1800-07` PROVEN `x0 y0 x1 y1` on 71/71 | CONFIRMED 2026-11-29 |
| 16 | MAINDATA-MAP Level 7 gates: 136 islands, then 244 | 301 (content rule) | §7.1 | 2026-11-24 |
| 17 | ENGINE-FILE-LOADERS: `FUN_141ddc8f0` the page requester | requester `FUN_141ddcd00`; `FUN_141ddc8f0` runs in the destructor | MAINDATA-MAP terrain-pages decompile | 2026-11-24 |
| 18 | mesh-embedded `.rdm` paths as `NOT FOUND prop resource` | `RenderOmission` (not established that the engine loads them); `addon01` → `dlc03` retracted | §9.9 | 2026-11-24 |
| 19 | READER-INVENTORY: `.fxo` "deliberately not read" (§3) | `.fxo` read (`FxoDocument.cs`, `--fxo-audit`) | MAINDATA-MAP Level 3, §11.6 | 2026-11-07 → 2026-11-25 |
| 20 | MODLOADER: loader `file.h` buffer `+0x80` | `+0x60` data, `+0x68` size in this build | `0x14007f2f8` args | 2026-11-07 |
| 21 | READER-CONTAINER-AND-TINT §3.1: block flag bit 1 = "verify checksum after decompress" (`0x14006ba80(buf,size)`) | bit 1 = in-place u16 XOR with MSVC `rand()` seeded `0x71c71c71`; same callee `0x14006ba80` | `FUN_14006ba80` decompile + `srand`/`rand` `0x1443f7ad8`/`0x1443f7aac` (§2.5); 0 shipped blocks set it | READER-CONTAINER (undated) → 2026-11-07 |
| 22 | READER-CONTAINER-AND-TINT §4: entry `+0x220` / `+0x228` u64 "0, meaning not established" | `+0x220` = **modification time** — the writer stores the source file's stat time there (`0x140076aa3`); 0 on all 5 `.a7m` because the packer left it 0. `+0x228` = two u32, **reserved and always zero** — the writer memsets the 0x230 record and stores neither, and 0 in all 1,147,414 shipped records | `FUN_140076a10`/`sub_1400766e0` (BN 2026-11-29) + the population walk (§2.4) | **resolved 2026-11-29** |
| 23 | §2.3/§2.5: block `flags & 4` = "16 extra bytes before the payload" | a `0x10` sub-header whose first u32 is the size of a second (sub) payload stored before it | `0x14007709c MOV ECX,[RDI]`, `0x1400770a3 SUB RBP,[RDI]` (§2.8) | — |

## O. Open

- RDA: header `+0x104..+0x30F` (reserved, zero in all 38) and entry `+0x228`/`+0x22c` (reserved, zero in
  1,147,414 records) are closed; `0x14007e480` is the read side and `0x14007fd40` the write side (§2.1a).
  **The runtime question is closed by the install itself**: the game has run (it wrote `data\sysinfo.txt`
  on 2026-11-28) and **no `.rda` under the install has changed since 2026-11-08 10:47:24**, `mods\` is
  empty and `logs\` holds two empty files — so the shipping game does not write `.rda` in this
  installation. What remains open is only the open-mode bits of `arg5` other than
  `0x800000`/`0x400000`/`0x10000000`;
  `FUN_140092650` identity; zlib entry `FUN_1401667d0` (inflateBack vs inflateInit2_; error strings have no xref);
  whether `Flags & 1` entries ever have csize ≠ usize was not sampled (695 compressed exist); `bStack_2c` use inside the
  inflater; compressed+encrypted key restart per 1 MiB chunk (cannot affect shipped data).
- `file.db`: per-field decoder for the 0x38 entry; `+0x20` = ModificationTime; `VFS_Stat` direct caller; trie map types;
  `|` split in boot; 16-byte
  footer layout beyond catalogue §1a; non-zero tag size meaning; non-ASCII name encoding; the offline packer (not in exe).
- FileDB: semantics of tag payloads belong to consumers (the table-reader question is closed, §C 8).
- `.a7te`: chunk IDs vs `Dimensions/ChunkSize` checked on 3 files only; `FertilityGuids` semantics;
  `SlotObjects` slot-type ids; `ActiveMapGrid/bits` 384 B = 3,072 bits vs 2,304 cells (moderate_l_01 48×48);
  `MapSize` declared but absent in 4 sampled `.a7minfo`.
- `rd3d.data` dialect not checked byte-wise in these sources; `.a7te` vs `.a7me` beyond schema equality.
- imageinfos key composition (§8.5); `2052503.sp` UNKNOWN.
- Loader: resource factory per extension; `.prp` → `.brp` caller `0x141f051c7` conditionality; `_lod` callers; DLC-root
  search code; `.tmc` page counts' storage in the exe.

## N. Not carried (on purpose)

| tokens | reason |
|---|---|
| per-extension byte counts, shares and sample paths of the 2026-11-07 extension table (FORMAT-INVENTORY) | generated listing — kept in the linked file `readers/FORMAT-INVENTORY.md`; file counts duplicate `MAINDATA-CENSUS` |
| ad-hoc command lines, scratch scripts and run folders (`rdascan.ps1` etc. beyond those named) | tooling paths, not facts |
| ARCHIVE-PATH-CANDIDATES inline python `.pdata` lookup command | tooling; method stated in §2.7 |
| SESSION-MAP §7 C# regex/accounting snippet and recommendation | superseded by §7.1 (fixed in `IslandFileAudit`) |

## Z. Proposed ledger rows

| item | state | evidence | owner |
|---|---|---|---|
| RDA read path (header, descriptors, entries, zlib, XOR, nested) | have | §2, §3.6; 442,067/442,067 `--verify-all` | DS |
| `file.db` index + override (newest copy) | have | §4 `--latest-audit` stale 0 | DS |
| FileDB dialect A + B readers | have (BBDom + catalogue decoder) | §5, catalogue §9 | DS |
| `file.db` entry per-field decoder in the exe | missing (OPEN) | §O | DS |
| `checksum.db` layout | have | §3.1 (double MD5 + salt); re-verified 2026-11-29 | DS |
| imageinfos `+0x08` word | **UNKNOWN** (key names are done) | §8.5; fits 7,708/9,558 at 4 B/px, 8,365 at 2 B/px; `GetInfo` caller is a debug stub | DS |
| `2052503.sp` | NOT FOUND — measured: 1 file, `u32 397` + 8 B + 397 B body; every standard codec and XOR path fails (2026-11-29) | §8.2 | DS |
| `.a7t` session HeightMap consumer | **have** (consumer found) | §7.3 consumer paragraph; `sub_14116df00`/`sub_14116ed10` → terrain pages | VW |
| per-extension loader for `.dds`/`.rdp`/`.ifo` | missing | §9.3 | DS |

### N.1 Remaining gate tokens, grouped by source (noise / kept in the linked file)

| source | reason | tokens |
|---|---|---|
| `docs/anno1800/archive/testings/AGENT-ARCHIVE.md` | quoted string literals, tool/run paths, search terms and secondary instruction lines — the facts they support are carried in the section named in §0; detail kept in the linked source file | `7887709` `"a7t"` `"bbdom"` `"magic"` `"serialized"` `"typeddocument"` `"v2.0"` `+0/+4/+8/+0x10/+0x18` `0x0001..0x0008` `0x8001..` `0xcbf29ce484222325/0x100000001b3` `144f2e590` `14504e139` `1454f53e8` `c:\users\vadim\appdata\local\temp\opencode\annore\rdascan.ps1` `cfileio_loadandhash` `colony03_singleplayer.a7te` `csize>>1` `flags&2` `fun_140099720` `fun_141179dc0` `fun_1443f7aac` `fun_1443f7aac()` `fun_1443f7ad8(0x71c71c71)` `ghproj_shaders` `inflateinit_` `len-4` `maindata\data0.rda` `…sedsize\0lastarchivefile\0size\0buffer\0` |
| `docs/anno1800/archive/testings/FILEDBREADER-SCHEMAS.md` | quoted string literals, tool/run paths, search terms and secondary instruction lines — the facts they support are carried in the section named in §0; detail kept in the linked source file | `27689` `32767` `allkeyframes/…/value` `compressionversion="1"` `gamesessionmanager/terrainmanager/heightmap` `moderate_*` `short[]` |
| `docs/anno1800/ARCHIVE-PATH-CANDIDATES.md` | per-instruction addresses inside quoted disassembly listings, .pdata function end bounds and RIP displacements — the listed functions and their proving lines are in §2.7; full listings kept in the linked file | `0x14006bcac` `0x1400762b2` `0x1400762da` `0x1400762f0` `0x14007634c` `0x140076367` `0x140076400` `0x140076e94` `0x140076eb0` `0x140076eb6` `0x140076ebd` `0x140076ec0` `0x140076ecc` `0x140076ecf` `0x140076ed5` `0x140076edb` `0x140076eee` `0x140076ef5` `0x140076efe` `0x140076f1c` `0x140076f45` `0x140076f57` `0x140076f67` `0x140076f74` `0x140076f94` `0x140076fb0` `0x14007706b` `0x140077086` `0x14007710c` `0x14007e8cb` `0x14007e8e8` `0x14007e8eb` `0x14007e910` `0x14007ec0b` `0x14007ee8f` `0x1400804f5` `0x1400e0da5` `0x142046db1` `0x14684dbd9` `0x14684dbde` `0x14684dbe2` `0x14684dbeb` `0x14684dbf3` `0x14684dbfb` `0x4fd9561` `0x4fda0d6` `(?i)corrupt` `.xdata/.edata/.udata/.xtls/.debug$p` `0x14006bae0..0x14006bcac` `0x140076400` `0x140076d80..0x140076e94` `0x140076ea0..0x140076f74` `0x140076f80..0x14007710c` `0x14007e480..0x14007ee8f` `0x14007e5c8..0x14007e674` `0x14007e8cb..0x14007e910` `0x14007fd40..0x1400804f5` `0x1400e0450..0x1400e0da5` `0x142046d20..0x142046db1` `0x14684dbd0..0x14684dbfb` `[rax+0x20]` `[rsp+0x20]` `site+5+rel32` `std::string` `this+0x3c0` `this+0x400` `this+0x98` |
| `docs/anno1800/audit/ARCHIVE-SCAN-2026-11-07.md` | quoted string literals, tool/run paths, search terms and secondary instruction lines — the facts they support are carried in the section named in §0; detail kept in the linked source file | `<dosort>0</>` `<lighting>0</>` `<looped>1</>` `<particlecount>24</>` `<selfocclusion>0</>` `data/config/game/meta_background_camera.a6cam` `data/config/gui/` `data/config/street/*.txt.bin` `data/script/lib/ctypes/macholib/fetch_macholib` `data25.rda` `docs/anno1800/preview/preview-island-data.md:1074` `entry.size` `excavator_rubble_falling` `factory_11/excavator_dust_01/_02` `index.files` `sessions/islands/pool/<world>/<island>` `vanilla.txt` `…/<guid>` `…/acoustics/mdef` `…/enbesa/default/marketplace` `…/libs/d3/license` |
| `docs/anno1800/audit/MODLOADER-SIGNATURES-2026-11-07.md` | quoted string literals, tool/run paths, search terms and secondary instruction lines — the facts they support are carried in the section named in §0; detail kept in the linked source file | `[archive+0x70][index]` `fun_14007f870` `isdeleted` `rdablockflags.memoryresident` `rdafilesystem.merge` `rdamemberreader` |
| `docs/anno1800/audit/SESSION-MAP-ARCHIVES-2026-11-07.md` | quoted string literals, tool/run paths, search terms and secondary instruction lines — the facts they support are carried in the section named in §0; detail kept in the linked source file | `1182722` `3171` `6248` `8412` `--doc-attrs` `--doc-tree` `/sessions/maps/` `<x>1920</x><z>1920</z>` `_benchmark/template` `benchmark_session.a7t` `bezierpath` `byisland` `ceil(x*y/8)` `config/difficulty` `data/sessions/_benchmark/template/benchmark_session.a7tinfo` `data/sessions/maps/pool/moderate/moderate_ll_01/` `data/sessions/maps/pool/moderate/moderate_ll_01/moderate_ll_01.a7t\|gamedata.data` `docs/anno1800/audit/island-files-2026-11-07.csv` `gameobjects` `herdareas` `islandfolder` `maps/pool/colony01/*` `maps/pool/moderate/*` `maptemplate/size` `moderate_s_01` `moderate_ss_01` `null` `objectmetainfo/slotobjects/none/value[id(2)]` `sessionlevel` `sessions/**maps**/` `sessions/islands/**` `sessions/islands/pool/...` `sessions/islands/pool/<x>/<y>` `sessions/maps/pool/<x>/<y>` `soundemitter` `streetmap/streetid` `terrainmanager/worldsize` `unread_families` `x*y` `x.a7t` `x.a7te` `x.a7tinfo` `y.a7m` `y.a7me` `y.a7minfo` |
| `docs/anno1800/audit/VERIFY-ARCHIVE-SCAN-2026-11-07.md` | quoted string literals, tool/run paths, search terms and secondary instruction lines — the facts they support are carried in the section named in §0; detail kept in the linked source file | `archive-scan-2026-11-07.md:20` `%temp%\opencode\placements-scan\report.md` `%temp%\opencode\verify\` `(none):ui` `:defaultstamp` `:http` `:script` `:sound` `archive-scan-2026-11-07.md:20` `bin/release` `data/config/game/meta_background_camera.a6cam` `docs/anno1800/audit/archive-scan-2026-11-07.md` `docs/anno1800/audit/handoff-deepseek-2026-11-07.md` `docs/audit/` `gamedatatree.cs` `glow_enabled` `infotips/export.bin` `islandambient.cs` `islandeditor.viewer` `islandpacker` `metallicpath` `models.add` `resident=5,278` `runbyarchive` `src/islandeditor.viewer/bin/debug/net10.0/sequencecore.dll` `survey` `vector3.zero` `x.a7m\|rd3d.data` `…,reader,status,…` `…,status,reader,…` |
| `docs/anno1800/engine/ARCHIVE-ORDER.md` | quoted string literals, tool/run paths, search terms and secondary instruction lines — the facts they support are carried in the section named in §0; detail kept in the linked source file | `--island-audit` `data0..21` `data11.rda` `data13.rda` `data22+` `data24.rda` |
| `docs/anno1800/engine/ENGINE-ARCHIVE-OVERRIDE.md` | quoted string literals, tool/run paths, search terms and secondary instruction lines — the facts they support are carried in the section named in §0; detail kept in the linked source file | `"archivefileindex"` `"archivefiles"` `"lastarchivefile"` `array[index]` `fun_14007db50` |
| `docs/anno1800/engine/ENGINE-ARCHIVE.md` | quoted string literals, tool/run paths, search terms and secondary instruction lines — the facts they support are carried in the section named in §0; detail kept in the linked source file | `0x104..0x30f` `0x1400758d0` `0x14007ee90` `0x1400987a0` `0x140098810` |
| `docs/anno1800/engine/ENGINE-FILE-RULES.md` | quoted string literals, tool/run paths, search terms and secondary instruction lines — the facts they support are carried in the section named in §0; detail kept in the linked source file | `<chunk>.ctt` `<chunk>.tmc` `<part>.bfg` `<part>.ifo` `<part>.prp` `<part>.rdm` `cfileio_loadandhash` `data/**/*.ctt` `data/**/*.dds` `data/**/*.rdp` `data/**/*.tmc` `data/config/engine/**` `data/config/engine/ambientsettings/global/*.xml` `data/config/engine/ambientsettings/local/*.xml` `data/config/engine/ambientsettings/local/<name>.xml` `data/config/engine/enginesettings/*.xml` `data/config/engine/material_sets/` `data/config/engine/material_sets/*.xml` `data/config/engine/material_sets/<name>.xml` `data/config/engine/prop_sets/prop_sets.xml` `data/config/game/*.xml` `data/dlc*/**/*.a7m` `data/graphics/**/*.bfg` `data/graphics/**/*.cfg` `data/graphics/**/*.ifo` `data/graphics/**/*.prp` `data/graphics/**/*.rdm` `data/sessions/islands/pool/**/*.a7m` `data/shaders/**` `data/sound/**` `…a7m\|rd3d.data` |
| `docs/anno1800/engine/ENGINE-SEQUENCE-ARCHIVES.md` | quoted string literals, tool/run paths, search terms and secondary instruction lines — the facts they support are carried in the section named in §0; detail kept in the linked source file | `0x14007f9ee` `0x1400a03b0` `%temp%\opencode\annore\ghproj_ro` `+0x00…+0x30` `--doc` `0x14007e3f9..0x14007e440` `0x14007ee90` `0x140093a90` `0x14009bc00` `archivefiles[entry->archivefileindex]` `cfileio_*` `cfileio_loadandhash` `cfiletree_load("maindata/file.db")` `docs/anno1800/engine/engine-boot-order.md` `engine-boot-order.md` `fun_1400a03b0` `fun_1443f7aac` `fun_1443f7ad8` `maindata\*.rda` `residentvec.size()` `stream+0x3f0` `tools\rdaconsole` `vfs->fileio[entry[0]]` |
| `docs/anno1800/readers/ANNO1800-ENGINE-FILE-LOADERS-2026-11-24.md` | quoted string literals, tool/run paths, search terms and secondary instruction lines — the facts they support are carried in the section named in §0; detail kept in the linked source file | `.<ext>\0\0` `.text/.xtext/.text1` `/../cert.pem` `0x141ddcbe0→…` `data/config/engine/underwater/underwater.xml` `fun_1400525b0(param_2,".cfg",".ifo")` `rdgs::cguidvariation::getfilenames` `rdgs::cmapgenerator::getrandomtemplate` |
| `docs/anno1800/readers/ANNO1800-MAINDATA-MAP-2026-11-24.md` | minor counts / literal names already summarised in §1, §7.3, §9, §11; per-row detail kept in the linked file | `0x14072f29a` `0x3f000000` `"%ls%d/%d%s%d.tmc"` `".a7minfo"` `"data/..."` `*scene` `*sceneconsole` `+0x24` `+0x348/+0x354` `+0x370` `+0xc0` `--doc-attrs` `--doc-tree` `--per-seed` `.../cdlc14/.../water_plane_01_norm.psd` `.../meshes/<level>/<x>x<y>.tmc` `...guid...` `0x3f000000` `<info><boundingbox>` `_decal_detail*` `_gamedata/<island>/meshes/*.tmc` `animalcfgs` `anno1800-island-data-coverage-2026-11-24.md` `crc32("")` `cunderwaterheightmap` `cvtsi2ss` `cvttss2si` `data/[a-za-z0-9_./\-]+` `data/base/graphics/engine/...` `data/dev/graphics/placeholder/` `data/dlc01\|dlc03\|dlc06\|dlc12\|eoy21/sessions/islands/` `data/graphics/effects/noise/blue_noise_32.png` `data/sessions/maps/...` `data/ui/studio/generated/<guid>` `data/ui/studio/videos/{}` `defaultvalues/mesh/initialvisibility` `dlc06/.../wall_top_trim_01.rdm` `docs/anno1800/readers/data/anno1800-text-format-census-2026-11-24.tsv` `docs/anno1800/readers/reader-lowpolydata.md` `docs/anno1800/water/anno1800-water.md` `dummyroot/groups/.../dummies` `engine-implicit-loads-2026-11-24.md` `feedbackcontroller/*` `feedbackdefinition/feedbackconfigs` `fun_14106a1c0` `ghproj_anim` `herd_bear.cfg` `herd_crocodile.cfg` `herd_gorilla.cfg` `images/{}` `info/meshboundingbox` `mapimage*` `mesh/sequencedata/currentsequenceid` `northambientname` `orientation_transform` `phxec` `phxlf` `positionmarker` `prop/meshfilename` `questobject` `rd3d::csession::dofinalizeloading` `rd3d::csession::processresource` `shadertype` `shoot*` `src/islandeditor.sequence/gameloader.cs` `streamedterrainlevel` `test_data/...` `xf..wf` |
| `docs/anno1800/readers/FORMAT-INVENTORY.md` | per-extension byte counts / shares / sample paths of the generated 2026-11-07 table, and imageinfos bucket detail — kept in the linked file readers/FORMAT-INVENTORY.md | `0.00` `0.01` `0.05` `0.06` `0.07` `0.08` `0.19` `0.23` `0.39` `0.52` `1.01` `1.68` `11.42` `13.26` `3.34` `4.49` `48.67` `5.52` `7.09` `1000198965` `100203` `1056` `10687019600` `11002` `1162` `1241` `129226` `1349965932` `1357107` `13926` `156481998` `15949912` `16304` `1648518890` `1656` `168236` `169564` `1706875` `17465765` `181341098` `1816338` `1820802` `19401` `196341` `1967` `19790` `199972` `20009` `207988` `21304` `21357068` `22794` `2316` `24461806` `2486` `2532946` `2605` `2635` `2690519952` `27262390` `287417` `2989056` `30575715` `31199946` `317830958` `323223` `3401298` `3432` `36025072` `3621605639` `3640322` `371410` `38960` `39222297477` `3932` `40662347` `4144` `418614138` `4230310` `435200` `4448675542` `4451447` `48972924` `49954` `54715740` `568273175` `5716799986` `57435` `600929` `61696` `625331` `64914725` `6511` `66772` `67360` `677637951` `68288722` `716813` `756954` `811128586` `83302` `8820` `91389` `9202344272` `92576` `927294` `/icon` `data/blacklists/brazilian.txt` `data/cdlc04/graphics/vehicles/airship/airship.ifo` `data/cdlc04/graphics/vehicles/airship/anim/airships_destruction_01.rdm` `data/cdlc04/graphics/vehicles/airship/maps/airship_damaged_diff_0.dds` `data/cdlc05/graphics/buildings/ornamental/canal/irrigation_channel_ground.fc` `data/cdlc05/graphics/props/decals/dirt_01.brp` `data/cdlc05/graphics/props/decals/dirt_01.prp` `data/cdlc14/graphics/buildings/public/service_07/effects/lightning_loop_v01.rdp` `data/config/defaultstamp/enbesa/default/marketplace` `data/config/engine/animations.db` `data/config/engine/posteffects/post/blur.pfx` `data/config/game/meta_background_camera.a6cam` `data/config/gui/credits_as.html` `data/config/gui/tcd.g` `data/config/http/css/debuginfo.css` `data/config/http/img/favicon.png` `data/config/http/js/d3/anno_d3.js` `data/config/http/less/elements/accordion.less` `data/config/http/libs/d3-sunburst/.eslintrc` `data/config/http/libs/d3-sunburst/.github/funding.yml` `data/config/http/libs/d3-sunburst/.gitignore` `data/config/http/libs/d3-sunburst/examples/visit-sequences.csv` `data/config/http/libs/d3-sunburst/examples/visit-sequences.json` `data/config/http/libs/d3/api.md` `data/config/http/libs/fontawesome/webfonts/fa-brands-400.eot` `data/config/http/libs/fontawesome/webfonts/fa-brands-400.svg` `data/config/http/libs/fontawesome/webfonts/fa-brands-400.ttf` `data/config/http/libs/fontawesome/webfonts/fa-brands-400.woff` `data/config/http/libs/fontawesome/webfonts/fa-brands-400.woff2` `data/config/online/storm.ini` `data/config/portraitcam/aarhant.portraitcamleft` `data/config/portraitcam/aarhant.portraitcamright` `data/config/portraitcam/activetrade_default.portraitcam` `data/config/portraitcam/editor.portraitcamlef` `data/config/street/crossingdecal.txt.bin` `data/dlc01/ui/video/dlc01_movie_01.bk2` `data/dlc06/sessions/islands/membnks/colony02_settlement_01_area_01.mem_bnk` `data/dlc10/scenario02/sessions/maps/scenario_02_colony_01/intro_sequence_01.lua` `data/fonts/31df-udmarugothic-w4.ttc` `data/graphics/ui/cursors/animated/arrows_in.ani` `data/script/__pycache__/feedback.cpython-35.pyc` `data/script/benchmark/__init__.py` `data/script/lib/ctypes/macholib/fetch_macholib.bat` `data/script/lib/ctypes/macholib/readme.ctypes` `data/script/lib/distutils/command/wininst-10.0-amd64.exe` `data/script/lib/distutils/tests/setup.sample` `data/script/lib/email/architecture.rst` `data/script/lib/ensurepip/_bundled/pip-8.1.1-py2.py3-none-any.whl` `data/script/lib/idlelib/config-extensions.def` `data/script/lib/idlelib/icons/folder.gif` `data/script/lib/idlelib/icons/idle.icns` `data/script/lib/idlelib/icons/idle.ico` `data/script/lib/idlelib/idle.pyw` `data/script/lib/lib2to3/grammar3.5.2.final.0.pickle` `data/script/lib/site-packages/pip/_vendor/requests/cacert.pem` `data/script/lib/site-packages/setuptools/script.tmpl` `data/script/lib/test/audiodata/pluck-alaw.aifc` `data/script/lib/test/audiodata/pluck-pcm16.aiff` `data/script/lib/test/audiodata/pluck-pcm16.au` `data/script/lib/test/audiodata/pluck-pcm16.wav` `data/script/lib/test/capath/0e4015b9.0` `data/script/lib/test/cfgparser.1` `data/script/lib/test/cfgparser.2` `data/script/lib/test/cfgparser.3` `data/script/lib/test/check_soundcard.vbs` `data/script/lib/test/decimaltestdata/abs.dectest` `data/script/lib/test/imghdrdata/python.bmp` `data/script/lib/test/imghdrdata/python.exr` `data/script/lib/test/imghdrdata/python.jpg` `data/script/lib/test/imghdrdata/python.pbm` `data/script/lib/test/imghdrdata/python.pgm` `data/script/lib/test/imghdrdata/python.ppm` `data/script/lib/test/imghdrdata/python.ras` `data/script/lib/test/imghdrdata/python.sgi` `data/script/lib/test/imghdrdata/python.tiff` `data/script/lib/test/imghdrdata/python.webp` `data/script/lib/test/imghdrdata/python.xbm` `data/script/lib/test/mime.types` `data/script/lib/test/pstats.pck` `data/script/lib/test/revocation.crl` `data/script/lib/test/sine-1000hz-300ms.aif` `data/script/lib/test/sndhdrdata/sndhdr.8svx` `data/script/lib/test/sndhdrdata/sndhdr.hcom` `data/script/lib/test/sndhdrdata/sndhdr.sndt` `data/script/lib/test/sndhdrdata/sndhdr.voc` `data/script/lib/test/test_importlib/namespace_pkgs/missing_directory.zip` `data/script/lib/test/testtar.tar` `data/script/lib/test/xmltestdata/test.xml.out` `data/script/lib/venv/scripts/nt/activate.ps1` `data/script/lib/venv/scripts/posix/activate.csh` `data/script/lib/venv/scripts/posix/activate.fish` `data/script/predefs/anno6.pypredef` `data/script/pydevd/third_party/wrapped_for_pydev/ctypes/_ctypes.dll` `data/shaders/binaries/fsr_dx11_fp16.fxb` `data/shaders/fx/ambient_ssao.fx` `data/shaders/include/amd_ffx_a.fxh` `data/sound/generatedsoundbanks/windows/de_de/1000198965.wem` `data/sound/generatedsoundbanks/windows/de_de/1648518890.bnk` `data/sound/stt/en-us/acoustics/feat.params` `data/sound/stt/en-us/lang.dict` `data/ui/video/ui_alpha/main_banner/mainbanner_palace_a.bik` `lvar11` `rdsdk::cimageinfos::getinfo` `rdsdk__cimageinfos__getinfo` `std::string` `w*h*4` |
| `docs/anno1800/readers/READER-EXE-TOOLS.md` | quoted string literals, tool/run paths, search terms and secondary instruction lines — the facts they support are carried in the section named in §0; detail kept in the linked source file | `0x14008c860` `0x14008eb40` `@defines` `cheightpage::deserializectt` `docs/anno1800/readers/reader-filedb.md` `docs/anno1800/readers/reader-fxo.md` `docs/anno1800/readers/reader-gamedata.md` `docs/anno1800/readers/reader-inventory.md` `docs/anno1800/readers/reader-rd3d-header.md` `rdgs::cgamesessionloader::loadgamesessioninternal` `rdgs::cgametoolonedatahelper::loadscenario` `rdgs::cmetagameobjectmanager::serializebinary` `rdgs::ctoolonemanager::setvariable` `rdui::csessiontransfereditorobject` `rdui::ctraderouteseditorobject` |
| `docs/anno1800/readers/READER-FILEDB.md` | quoted string literals, tool/run paths, search terms and secondary instruction lines — the facts they support are carried in the section named in §0; detail kept in the linked source file | `0x140051850` `"</>\r\n"` `"archivemap"` `"type"` `'a'` `'c'` `'d'` `'t'` `(undefined8)0` `+0x61` `+0x62` `+0x63` `+0x64` `+0x65` `0x14008c860` `0x14008eb40` `</configtype>` `<config><configtype>main</configtype>` `<name>…</>` `<prop>` `<prop><material>` `align8(size)` `fun_14008c250` `fun_141ca9ff0` `fun_141d0a860` `fun_141f05280` `ghproj_isl` `id[i]` `len-4` `len/2` `name[i]` `nef::vftable` `std::vector` `ustack_38._4_4_` `uvar4` |
| `docs/anno1800/readers/READER-INVENTORY.md` | quoted string literals, tool/run paths, search terms and secondary instruction lines — the facts they support are carried in the section named in §0; detail kept in the linked source file | `0x14008c860` `0x14008eb40` `cheightpage::deserializectt` `coarseheightsampler` `ddsformattables` `ddsheader` `docs/anno1800/audit/all-island-tests.md` `docs/anno1800/readers/reader-dds.md` `docs/anno1800/readers/reader-filedb.md` `docs/anno1800/readers/reader-fxo.md` `docs/anno1800/readers/reader-tmc-mesh.md` `docs/anno1800/readers/reader-tmc.md` `docs/anno1800/readers/reader-unread-formats.md` `double_sided` `fxocatalog` `fxoeffect` `heightpageterrain` `islandpages.cs` `meshpagereader` `nuggetvertexcodec` `stbimagesharp` `system.text.json` `system.xml` `terrain/levels/none/hasmesharray` |
| `docs/anno1800/reference/testings/APPDATA-FINDINGS.md` | quoted string literals, tool/run paths, search terms and secondary instruction lines — the facts they support are carried in the section named in §0; detail kept in the linked source file | `%appdata%\anno1800islandtool\settings.json` `%appdata%\anno1800islandtool\ui-language.txt` `%localappdata%\anno1800islandtool` `%localappdata%\anno2070-to-117\workspace\editor-cache\anno1800` `annoengine` `crenderengine` `src/islandeditor.sequence/islandsceneloader.cs:497-502` |

Member-path tokens containing `|` (kept outside the table): `data/sessions/maps/pool/moderate/moderate_ll_01/moderate_ll_01.a7t|gamedata.data`, `x.a7m|rd3d.data`, `…a7m|rd3d.data`, `data/dlc01|dlc03|dlc06|dlc12|eoy21/sessions/islands/` (island roots before the content rule, §7.1).
