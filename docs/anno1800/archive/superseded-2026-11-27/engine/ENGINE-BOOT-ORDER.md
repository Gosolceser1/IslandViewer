# Anno 1800 engine boot order, `maindata\file.db`, and archive priority

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Read-only reverse engineering of the installed game, performed on:

| Item | Value |
|---|---|
| Executable | `C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\Bin\Win64\Anno1800.exe` |
| Size / timestamp | 430,808,600 bytes / 2026-06-13 16:20:43 |
| PE | x86-64, image base `0x140000000`, 18 sections |
| Data inspected | `maindata\file.db` (589,185,296 bytes), `maindata\*.rda` (38 archives) |
| Ghidra | 12.2 PUBLIC, project `%TEMP%\opencode\annore\ghproj` (full analysis) and `ghproj_ro` (read-only queries) |
| Cross-check tool | `tools\RdaConsole` (commands `archives`, `info`, `list`, `find`, `read`, `extract`, `verify`, `gameindex`) |

Every address below is a virtual address in the executable (`0x140000000` image base) unless it is explicitly a file offset into `file.db`. Decompiled excerpts are Ghidra output; names such as `boot_load_filedb_and_config` were applied by this analysis and are `SourceType.AI` annotations, not evidence.

Evidence classes used in this document:

* **A** — disassembly/decompiler at the cited address.
* **B** — bytes read from the installed file at the cited file offset.
* **C** — independent cross-check with `RdaConsole` against the real archives.

If a claim is not backed by A, B or C it is marked **NOT FOUND**.

Sections 1–12 are the binary-side boot/priority analysis. Sections 13–16 are the parallel `file.db` format and editor-integration work; they are cross-referenced where they settle an item (for example `checksum.db` in section 9.3) and are not used as evidence for the disassembly claims.

---

## 1. Startup chain to the first `maindata` read

### 1.1 What is proven

| Step | Address | Evidence |
|---|---|---|
| PE entry point | `0x159a40020` (section `.xtls`) | PE header `AddressOfEntryPoint`; disassembly is a stub that runs a relocation loop and `jmp 0x159a3f000` |
| Protected entry body | `0x159a3f000` | Disassembly is obfuscated/VM-style code; Ghidra's decompiler reduces it to `LOCK/UNLOCK` and unreachable blocks. **This is not normal compiled C++ and is not analyzable without unpacking.** |
| Game `main` | `0x14004ddb0` | Decompiled: reads `__argc`/`__argv` (`0x1443e9718`, `0x1443e9720`), scans command-line tokens, calls `0x1400de180` at `0x14004de53` |
| Game init | `0x1400de180` | 4,431-byte init; calls `0x1400e12e0` at `0x1400de9cf` |
| Load step | `0x1400e12e0` | Calls boot `0x1400e0db0` at `0x1400e1387` |
| Boot / first file read | `0x1400e0db0` | Builds `maindata/file.db`, calls `0x14007d2a0` at `0x1400e0e29` |

The link from the protected entry (`0x159a3f000`) to `0x14004ddb0` is **NOT FOUND**: `0x14004ddb0` has zero direct `E8` callers in the image and no absolute 8-byte pointer to it was found. It is identified as `main` by its use of `__argc`/`__argv` and its call into the game init function, not by a proven CRT edge.

### 1.2 First read

`0x1400e0db0` is the first game function that names a `maindata` file. The decompiled body starts:

```c
FUN_140051850(alStack_a0, &UNK_1450551f8);          // wstring "maindata/file.db"
cVar6 = FUN_14007d2a0(lVar13, alStack_a0, &uStack_60);
FUN_14004ee50(alStack_a0);
```

* `0x1450551f8` is the UTF-16 string `maindata/file.db` (file offset `0x50547f8`, section `.xtext`).
* The call at `0x1400e0e29` targets `0x14007d2a0`; `0x1400e0e18` is the `FUN_140051850` string build.
* `uStack_60` is a 32-byte buffer that receives the MD5 of the loaded file (see `0x14009c4b0`).

**`maindata/file.db` is read before any `maindata\*.rda` is opened and before any config XML.**

### 1.3 Re-disassembly check (2026-11-08, Capstone over the installed exe)

`sub_1400e0db0` was re-disassembled and every RIP-relative operand resolved, to test the table above.

| check | result |
|---|---|
| function extent | **1,313 bytes**, `0x1400e0db0`–`0x1400e12d1` (`engine-functions.tsv`); `0x1400e12e0` is a **separate** 1,188-byte function, so `0x1400e1387 → 0x1400e0db0` is an ordinary call, not recursion |
| six path constants | all six addresses in §2 decode (UTF-16LE) to exactly the listed paths |
| string-build / read pair | `0x1400e0e0d lea rdx,[0x1450551f8]` → `0x1400e0e18 call 0x140051850` → `0x1400e0e29 call 0x14007d2a0` |

**Do not trust Binary Ninja's inline string hints on this function.** BN annotates `0x145051040` as
`properties.xml` and `0x145052520` as `templates.xml`; the bytes there are `"({}, {}) from {}"` and
binary data. The real operands are `0x145055280` and `0x145055220`, as listed. The encoded `disp32`
is evidence; the annotation is a guess. (Same failure class as `PyInit_TextSources`,
`PyInit_Anno6` and `data_1462bc7b8` recorded in `analysis/README.md`.)

Three calls in the body were **not** in the earlier table and are now recorded:

| site | callee | note |
|---|---|---|
| `0x1400e0e48`, `0x1400e0e54` | `0x140082410` | called twice on `[obj+0x110]` immediately after `file.db` opens |
| `0x1400e0e65` | `0x1400813a0` | conditional on `byte[obj+0x1b0] != 0` |
| `0x1400e105c`, `0x1400e107c` | `0x140080500` (`VFS_Exists`) | inside the benchmark block, testing before mounting |

`0x1400e10a6 call 0x14007e480` is confirmed as the direct `benchmark.rda` mount, matching §5.4.

---

## 2. Ordered reads after `file.db`

The boot function is linear; there is no branch that reorders these reads. The order below is the instruction order in `0x1400e0db0`:

| # | Read | String address | Call site → callee | Notes |
|---|---|---|---|---|
| 1 | `maindata/file.db` | `0x1450551f8` | `0x1400e0e29` → `0x14007d2a0` | First; if it fails the function returns 0 |
| 2 | `maindata/checksum.db` | `0x1450551c8` | `0x1400e0e85` → `0x1400e0450` | Only after `file.db` succeeded |
| 3 | `data/config/export/main/asset/assets.xml` | `0x1450510f0` | `0x1400e0eb3` → `0x1400e01a0` | Loaded through the asset loader |
| 4 | `data/config/export/main/asset/properties.xml` | `0x145055280` | `0x1400e0eda` → `0x1400e01a0` | |
| 5 | `data/config/export/main/asset/templates.xml` | `0x145055220` | `0x1400e0f01` → `0x1400e01a0` | |
| 6 | `maindata/benchmark.rda` | `0x1450552e0` | `0x1400e0f28` → `0x140052fe0`, then `0x140080500` / `0x14007e480` | Optional benchmark path; the string is split on `|` at `0x1400e0f50..0x1400e0fd1` |

The assets/properties/templates order is **assets, properties, templates**. Our `GamePathTable` in `src\IslandEditor.Core\Games\GameProfiles.cs` lists `assets.xml`, `templates.xml`, `properties.xml`; that is a different order and is listed in the comparison table below.

### 2.1 What `file.db` itself is read for

`0x14007d2a0` does not seek to the tree at offset `0x10` directly. It asks the reader for **named sections**, and `0x14007db50` reads them in this order:

| Section name | String address | Section id in the footer | Read by |
|---|---|---|---|
| `ArchiveMap` | `0x145050530` | `2` | `0x14007d2a0` lookup at `0x14007d33b` |
| `FileTree` | `0x145050540` | `3` | `0x14007db50` at `0x14007de8f` |
| `ArchiveFiles` | `0x145050550` | `6` | `0x14007db50` at `0x14007ded7` |
| `LastArchiveFile` | `0x145050560` | `0x8009` (field) | `0x14007db50` at `0x14007dfab` |
| `ResidentBuffers` | `0x145050570` | `7` | `0x14007db50` at `0x14007e000` |

`0x14007db50` then opens every archive listed in `ArchiveFiles`, in vector order, at `0x14007e3f9..0x14007e437`:

```asm
0x14007e402  mov  ecx, 0xa8
0x14007e407  call 0x1443d5968              ; allocate a CFileIO node
0x14007e40c  mov  rbx, rax
0x14007e413  mov  edx, r14d                 ; index
0x14007e416  mov  rcx, r12                  ; vfs / file.db object
0x14007e419  call 0x14007d080               ; ArchiveFiles[index]
0x14007e41e  mov  rdx, rax
0x14007e421  mov  rcx, rbx
0x14007e424  call 0x14007c870               ; open that archive
0x14007e42a  mov  rcx, [r15]
0x14007e42d  mov  [rcx + r14*8], rax
0x14007e431  inc  r14
0x14007e434  cmp  r14, rsi
0x14007e437  jb   0x14007e402
```

`0x14007d080` computes `[vfs+0x50] + index*0x28`, i.e. the `ArchiveFiles` vector has a **0x28-byte stride**. The shipped list is exactly:

```
0  maindata/data0.rda
1  maindata/data1.rda
...
33 maindata/data33.rda
34 maindata/de_de0.rda
35 maindata/en_us0.rda
36 maindata/fr_fr0.rda
37 maindata/ru_ru0.rda
```

This is parsed from `file.db` at file offset `0x1b62cd30` (section id 6) and the last entry `maindata/ru_ru0.rda` is also stored as `LastArchiveFile` (`0x8009`) at `0x1b62d920`.

---

### 2.2 Where the archive names come from

For the boot path, the names are **not** built with a `data%d.rda` format string. They are stored verbatim in `file.db` `ArchiveFiles` as full UTF-16 strings (`maindata/data0.rda` … `maindata/ru_ru0.rda`, section 3.5). `0x14007d080` returns the whole string; `0x14007c870` passes it to `0x1400757a0`, which copies it and calls `0x14007ee90`. There is no index-to-name formatting in that path.

The executable does contain a format-based builder as well:

* UTF-16 `maindata/{}{}.rda` at `0x1450c5e18` (file offset `0x50c5418`).
* `0x140728380(param_1, u16 index)` rejects `index > 10`, reads a 0x40-byte record from a runtime table at `[global+0x518 + index*0x40]` (`0x140232b70`), formats it with `maindata/{}{}.rda` (`0x140411770`), and calls `0x140079700(path, 0x8000000)`.
* Its only caller is `0x140727d80` at `0x140727ec8`. `0x140727d80` also checks `index < 0xb` and a runtime table at `[global+0x524 + index*0x40]`, and is called from five sites (`0x1403f0d58`, `0x1407281db`, `0x140728499`, `0x1407284b8`, `0x14249a777`), none of which is the boot function.

The table contents are runtime-populated (the global is in a zero-initialised section), so the static image cannot prove which names are in it. What is proven is that this builder is a separate, bounded 0..10 path used by the language/selection wrapper, not the 38-entry boot archive list.

---

## 3. `maindata\file.db` record layout

### 3.1 The unit is a tagged chunk, not a fixed struct

The file is a stream of 8-byte headers followed by payloads:

```
+0x00  u32  payload byte length
+0x04  u16  tag id
+0x06  u16  reserved (observed 0)
+0x08  payload[length]
       next header = align8(0x08 + length)
```

The first 64 bytes of the real file (file offset 0, **B**):

```
0000  00 00 00 00 02 00 00 00   -> len=0,  tag=0x0002 (ArchiveMap)
0008  00 00 00 00 03 00 00 00   -> len=0,  tag=0x0003 (FileTree)
0010  00 00 00 00 04 00 00 00   -> len=0,  tag=0x0004 (directory node "data")
0018  08 00 00 00 00 80 00 00   -> len=8,  tag=0x8000 (Name)
0020  64 00 61 00 74 00 61 00  "data"
0028  00 00 00 00 01 00 00 00   -> len=0,  tag=0x0001 (separator)
0030  00 00 00 00 04 00 00 00   -> len=0,  tag=0x0004 (subdirectory "addon01")
0038  0e 00 00 00 00 80 00 00   -> len=14, tag=0x8000 (Name)
0040  61 00 64 00 64 00 6f 00 6e 00 30 00 31 00 00 00  "addon01"
```

This corrects the starting assumption in the brief: the u32s before the first string are **not** a child count, flags, archive id and size. They are `{payloadLength, tagId}` pairs. The first string `data` is at offset **32** because the header at `0x18` is `len=8, tag=0x8000`, and the name payload begins at `0x20`. Child counts are not stored; a list ends with a zero-length tag `0x0000`.

### 3.2 Footer and schema tables (the decisive evidence)

The last 16 bytes of `file.db` (file offset `0x231e4100`, **B**) are:

```
f8 3f 1e 23  50 40 1e 23  08 00 00 00  fd ff ff ff
```

which is:

| Offset | Size | Value | Meaning |
|---|---|---|---|
| `0x231e4100` | u32 | `0x231e3ff8` | file offset of the section table |
| `0x231e4104` | u32 | `0x231e4050` | file offset of the field table |
| `0x231e4108` | u32 | `8` | version / count |
| `0x231e410c` | u32 | `0xFFFFFFFD` | footer sentinel |

`0x140099120` (`FileDb_ParseFooter`) reads the last `0x18` bytes, accepts sentinel `0xFFFFFFFD` (and the alternate `0xFFFFFFFE`), and uses the two table offsets. `0x140098f20` (`FileDb_WriteTag`) is the mirror writer: it stores `(u64)tag << 32`, i.e. `u32 length=0, u16 tag, u16 0`.

**Section table at `0x231e3ff8` (B):**

```
06 00 00 00
02 00 03 00 06 00 04 00 05 00 07 00
ArchiveMap\0FileTree\0ArchiveFiles\0PathMap\0FileMap\0ResidentBuffers\0
```

Count = 6, ids in table order = `2, 3, 6, 4, 5, 7`, names in table order:

| Id | Name | Physically present |
|---|---|---|
| 2 | `ArchiveMap` | header at `0x00`, empty |
| 3 | `FileTree` | header at `0x08`; body is the 459 MB path tree starting at `0x10` and ending at `0x1b62cd30` |
| 6 | `ArchiveFiles` | header at `0x1b62cd30` |
| 4 | `PathMap` | schema name (see note) |
| 5 | `FileMap` | schema name (see note) |
| 7 | `ResidentBuffers` | header at `0x1b62d950` |

The id 4/5 entries are **schema names**; in the physical tree the same numeric tags are also used as the directory/child-list markers (section 3.3). The engine requests `FileTree`, not `PathMap`/`FileMap` as top-level sections (section 9.4); the names are used by the editor's reader and by the tree grammar.

**Field table at `0x231e4050` (B):**

```
0b 00 00 00
01 80 02 80 07 80 03 80 04 80 06 80 08 80 05 80 09 80 0a 80 0b 80
FileName\0ArchiveFileIndex\0ModificationTime\0Flags\0Position\0UncompressedSize\0ResidentBufferIndex\0CompressedSize\0LastArchiveFile\0Size\0Buffer\0
```

Count = 11. This is the authoritative tag→name map:

| Tag | Name | Payload |
|---|---|---|
| `0x8000` | (not in this table; `Name`) | UTF-16LE string |
| `0x8001` | `FileName` | UTF-16LE path |
| `0x8002` | `ArchiveFileIndex` | u32 |
| `0x8003` | `Flags` | u32 |
| `0x8004` | `Position` | u64 |
| `0x8005` | `CompressedSize` | u64 |
| `0x8006` | `UncompressedSize` | u64 |
| `0x8007` | `ModificationTime` | u64 (Unix seconds) |
| `0x8008` | `ResidentBufferIndex` | u32 |
| `0x8009` | `LastArchiveFile` | UTF-16LE path |
| `0x800A` | `Size` | u32 |
| `0x800B` | `Buffer` | raw bytes |

The `0x8000` name tag is used for both node names and file names; it is not listed in the field table because it is the tree's structural name tag.

### 3.3 Tree grammar (proven by walking the whole file)

Tags observed while parsing from `0x10` to `0x1b62cd30`:

| Tag | Meaning | Count in this file |
|---|---|---|
| `0x0000` | end of a list / close node | 1,106,447 |
| `0x0001` | separator between a name and its body | 1,068,118 |
| `0x0002` | `ArchiveMap` section header | 1 |
| `0x0003` | `FileTree` section header | 1 |
| `0x0004` | directory node | 19,164 |
| `0x0005` | child-list begin | 19,164 |
| `0x0006` | `ArchiveFiles` section header | 1 |
| `0x0007` | `ResidentBuffers` section header | 1 |
| `0x8000` | `Name` (node/file name) | 1,068,155 |
| `0x8001` | `FileName` (full path) | 1,048,916 |
| `0x8002` | `ArchiveFileIndex` | 1,043,532 |
| `0x8003` | `Flags` | 612,822 |
| `0x8004` | `Position` | 442,032 |
| `0x8005` | `CompressedSize` | 442,035 |
| `0x8006` | `UncompressedSize` | 442,035 |
| `0x8007` | `ModificationTime` | 441,372 |
| `0x8008` | `ResidentBufferIndex` | 3,412 |
| `0x8009` | `LastArchiveFile` | 1 |
| `0x800A` | `Size` (resident buffer size) | 1 |
| `0x800B` | `Buffer` (resident bytes) | 1 |

Grammar as observed:

```
directory := tag4 Name tag1 tag5 { entry } tag0
entry     := (tag4 Name tag1 tag5 { entry } tag0)     // subdirectory
           | (Name tag1 FileName
              [ArchiveFileIndex] [Flags] [Position]
              [CompressedSize] [UncompressedSize]
              [ModificationTime] [ResidentBufferIndex] tag0)   // file
```

This is the common shape. Section 13.5.1 records the two variants that this simplified grammar hides: a `PathMap` node carries **two** anonymous `0x8000` attributes (so the path must not be rebuilt by concatenating segments), and 17,093 of the 1,048,916 file records are wrapped in a `FileMap` node. `FileName` is the authoritative path in all cases.

A complete real leaf (file offset `0x94680`, **B**) is:

```
0x94680  len=22  tag=0x8000  "english.txt"
0x946a0  len=0   tag=0x0001
0x946a8  len=54  tag=0x8001  "data/blacklists/english.txt"
0x946e8  len=4   tag=0x8002  16                 ArchiveFileIndex -> data16.rda
0x946f8  len=8   tag=0x8004  568314216          Position
0x94708  len=8   tag=0x8005  2746               CompressedSize
0x94718  len=8   tag=0x8006  2746               UncompressedSize
0x94728  len=8   tag=0x8007  1612286036         ModificationTime
0x94738  len=0   tag=0x0000                     end of entry
0x94740  len=20  tag=0x8000  "french.txt"       next entry
```

The whole tree contains **1,048,916 file entries** and **1,048,916 distinct `FileName` values** — there are **zero duplicate paths in the shipped `FileTree`**. This is measured by parsing the entire section, not sampled.

### 3.4 Field statistics (whole file)

| Measurement | Count |
|---|---|
| File entries (`FileName` present) | 1,048,916 |
| Distinct `FileName` values | 1,048,916 |
| Entries with `ArchiveFileIndex` | 1,043,532 |
| Entries with `Position` | 442,032 |
| Entries with `CompressedSize` | 442,035 |
| Entries with `UncompressedSize` | 442,035 |
| Entries with `ModificationTime` | 441,372 |
| Entries with `Flags = 8` (deleted/tombstone) | 606,849 |
| Entries with `Flags = 4` (memory-resident) | 5,278 |
| Entries with `Flags = 1` | 695 |
| Entries with no `Flags` tag | 436,094 |
| Entries with no `ArchiveFileIndex` (means 0 = `data0.rda`) | 5,384 |
| **Live records** (total minus `Flags = 8`) | **442,067** |

The omission rules matter: an absent `ArchiveFileIndex` means **0** (`data0.rda`), not "unknown" — the 5,384 records without the tag are the `data0` files (section 13.5.1). An absent `ResidentBufferIndex` means buffer 0. `Flags` bit 2 (`0x4`) marks a **memory-resident** record; bit 3 (`0x8`) marks a **deleted/tombstone** record. This is why the 5,278 `Flags = 4` records exceed the 3,412 records that carry a `ResidentBufferIndex`: the remaining 1,866 are in resident buffer 0.

`Flags` is a bitfield. Bit 3 (`0x8`) is **deleted / not present**; this is proven by `0x140080500`:

```c
lVar9 = FUN_14009fb60(lVar3 + 0x28, param_2);   // path trie
if (lVar9 != 0) {
  uVar7 = (ulonglong)(~(byte)(*(uint *)(lVar9 + 0x28) >> 3) & 1);
  ...
}
```

A file whose `Flags` has bit 3 set is reported as **not existing** by the engine even though the tree node is still present. A real example is `data/addon01/config/game/asset/balancing/balancing.xml`: `ArchiveFileIndex=13`, `Flags=8`, no `Position`, no size. It is a tombstone.

### 3.5 ArchiveFiles records

The `ArchiveFiles` section (id 6, file offset `0x1b62cd30`) contains one record per archive. The name is a `0x8000` string; the section is read into a vector of 0x28-byte elements. The list is exactly the 38 archives in section 2.1. `LastArchiveFile` (`0x8009`) repeats `maindata/ru_ru0.rda`.

### 3.6 ResidentBuffers

The `ResidentBuffers` section (id 7, file offset `0x1b62d950`) is followed by embedded file bodies. At `0x1b62d960`:

```
04 00 00 00 0a 80 00 00   -> len=4, tag=0x800A (Size), payload = 0x027e15b6
b6 15 7e 02 0b 80 00 00   -> len=0x027e15b6, tag=0x800B (Buffer)
3c 43 6f 6e 66 69 67 3e  "<Config>..."
```

There are four embedded bodies in this file:

| File offset | `Size` (`0x800A`) | First bytes |
|---|---|---|
| `0x1b62d970` | 41,817,526 | `<Config><ConfigType>MAIN...` |
| `0x1de0ef50` | 52,332,121 | binary (`02 00 01 80 ...`) |
| `0x20ff75d8` | 18,036,182 | `<Info><BoundingBox>...` |
| `0x2212abd8` | 17,535,987 | `<DummyRoot><hasValue>1...` |

These are the "resident" files the engine can read without opening an archive. The exact mapping from `ResidentBufferIndex` to a path was not traced to a call site; see NOT FOUND.

---

## 4. The parser call chain

### 4.1 `0x14007d2a0` — open and footer/chunk selection

Decompiled excerpt:

```c
uVar6 = FUN_140079700(param_2, 0);              // path/file probe
if ((char)uVar6 != '\0') {
  FUN_1400982f0(alStack_118);                    // reader ctor
  cVar4 = FUN_14009c4b0(alStack_118, param_2, param_3);  // load + MD5
  if (cVar4 != '\0' && 4 <= uStack_a8 &&
      FUN_140099120(alStack_118, *plStack_c0)) { // footer
    ...
    // look up "ArchiveMap" (0x145050530) in the type map
    ...
  }
}
```

`0x14009c4b0` calls `0x14009deb0` to load the whole file into memory, then hashes it with MD5 (`0x144416a40` init, `0x144416a90` update, `0x1444168e0` final). The 32-byte MD5 is returned to the boot function's `uStack_60`.

### 4.2 `0x14007db50` — section reader and archive mount loop

**Direction RESOLVED: it is polymorphic on `byte [obj+0x40]`** (2026-11-08, Binary Ninja Pseudo-C + the
`E8` callee set). This is the predicate `AGENTS.md` requires before a function may be called a reader
or a writer — one arm loads from the object, the other stores to it:

```c
if (byte[obj+0x40] == 0)   // ---- WRITE arm
    sub_140098f20(obj, "FileTree");      // resolve name -> id, append (id<<32)
    sub_140084920(obj, &fields);         // write fields
    sub_140098ec0(obj);                  // WriteEnd
    sub_140098f20(obj, "ArchiveFiles");
    for (each 0x28-byte record) sub_140084980(obj, n, rec);   // write records
else                       // ---- READ arm
    id = HashMap_Find(obj+0x48, FNV1a64(sectionName));         // 0xcbf29ce484222325, 0x100000001b3
    if (id != -1) sub_14009c350(obj, id);                      // SelectChunk by id
    sub_140084920(obj, &FileTree);                             // read fields
    ... sub_140084a20(obj, cursor, rec) per record             // read ArchiveFiles
```

So the same function **builds** `file.db` when `+0x40 == 0` and **parses** it otherwise. The section id
is a `uint16` at `entry+0x30` of the name→id hash map at `obj+0x48`; `FileTree` = 3, `ArchiveFiles` = 6,
matching the footer table in §3.2. `0x140098f20`'s real signature is `(obj, const char* name)` — it
resolves the name to an id through `0x1400b1cc0(obj+0x48, name)` and only then appends `(id << 32)`,
which is why a reader looks like a callee of it: both arms run the same outer structure.

Consequence for the rest of this document: the §2.1 section reads are the **read arm**, and the boot
call `0x14007d2a0` runs the function in read mode. The write arm exists for the build tooling and is
not exercised by the boot path.

What **is** certain for §9: `0x14007db50` does **not** call `0x14007e480`, so it is not the path that
inserts archive entries into `vfs+0x28`.


It requests the named sections in the order `FileTree`, `ArchiveFiles`, `LastArchiveFile`, `ResidentBuffers`, then runs the archive loop quoted in section 2.1. `0x14007d080` is the `ArchiveFiles[index]` accessor:

```c
// 0x14007d080
lea rcx, [rsi + rsi*4]        // index * 5
mov rax, [rdi + 0x50]         // ArchiveFiles vector base
lea rdi, [rax + rcx*8]        // base + index*0x28
```

### 4.3 `0x14007e480` — RDA directory parse and path insert

This is the function that turns a real RDA directory into path entries. It reads the 0x318-byte RDA header through `0x140076d80`, iterates the block chain through `0x140076ea0`/`0x140076f80`, and for each 0x230-byte entry stores the resolved fields. The decisive store sequence (assembly at `0x14007e7de..0x14007e821`):

```asm
0x14007e7de  mov  r9,  [r14+0x220]        ; ModificationTime
0x14007e7e5  mov  r10d,[rsi]              ; block/entry flags
0x14007e7e8  mov  rdx, [r14+0x210]        ; CompressedSize
0x14007e7ef  mov  r8,  [r14+0x218]        ; UncompressedSize
0x14007e7f6  mov  rcx, [rbp-0x78]
0x14007e7fa  add  rcx, [r14+0x208]        ; Position = base + entry offset
0x14007e801  mov  rax, [rsp+0x58]
0x14007e806  mov  [rbp-8], eax            ; ArchiveFileIndex (u32)
0x14007e809  mov  [rbp+0], rcx            ; Position
0x14007e80d  mov  [rbp+8], rdx            ; CompressedSize
0x14007e811  mov  [rbp+0x10], r8          ; UncompressedSize
0x14007e815  mov  [rbp+0x18], r9          ; ModificationTime
0x14007e819  mov  [rbp+0x20], r10d        ; Flags
0x14007e81d  mov  [rbp+0x28], rbx         ; CArchive pointer
0x14007e821  mov  [rbp+0x24], r11d        ; nested archive index
...
0x14007e85a  lea  r8, [rbp-8]             ; entry base
0x14007e85e  lea  rdx, [rbp-0x60]         ; name
0x14007e862  call 0x14009f700             ; PathTrie_Insert
```

This gives the **in-memory resolved entry** layout, 0x38 bytes:

| Offset | Size | Field | Source |
|---|---|---|---|
| `+0x00` | u32 | `ArchiveFileIndex` (index into `ArchiveFiles`) | `[rsp+0x58]` / `file.db 0x8002` |
| `+0x04` | u32 | padding | — |
| `+0x08` | u64 | `Position` (absolute byte offset in the `.rda`) | `[r14+0x208]` / `file.db 0x8004` |
| `+0x10` | u64 | `CompressedSize` | `[r14+0x210]` / `file.db 0x8005` |
| `+0x18` | u64 | `UncompressedSize` (file size) | `[r14+0x218]` / `file.db 0x8006` |
| `+0x20` | u64 | `ModificationTime` (Unix seconds) | `[r14+0x220]` / `file.db 0x8007` |
| `+0x28` | u32 | `Flags` (bit 3 = deleted) | `[rsi]` / `file.db 0x8003` |
| `+0x2c` | u32 | nested/own archive index | `r11d` |
| `+0x30` | pointer | `CArchive*` | `rbx` |

The 0x230-byte RDA directory entry itself has the path at `+0x000` (520 bytes UTF-16), `Position` at `+0x208`, `CompressedSize` at `+0x210`, `UncompressedSize` at `+0x218`, `ModificationTime` at `+0x220`. Our loader uses the same 560/520 layout (see section 8), measured on `data0.rda`/`data1.rda` (57,294 entries); the shipped archives store uncompressed, so `+0x210 == +0x218` on every entry.

### 4.4 `0x14009f700` — insert is an unconditional overwrite

Decompiled tail:

```c
puVar12 = (undefined8 *)FUN_1400a0db0(param_1 + 0x18, &uStack_c8); // map slot
*puVar12       = plStack_68;   // +0x00
puVar12[1]     = uStack_60;    // +0x08
puVar12[2]     = uStack_58;    // +0x10
puVar12[3]     = uStack_50;    // +0x18
puVar12[4]     = uStack_48;    // +0x20
puVar12[5]     = uStack_40;    // +0x28
puVar12[6]     = uVar4;        // +0x30
```

There is no "already exists" test and no comparison of archive numbers. If the same path is inserted twice, the second seven qwords replace the first. This is the **last-insert-wins** primitive.

`0x14009fb60` is the matching lookup: it lowercases and splits the path on `/` (the delimiter is the UTF-16 `2f 00` at `0x145050418`), walks the component trie at `param_1+8`, and returns `node+8` (the entry) or 0. The insert lowercases in `0x14009f700` with the `0x41..0x5a → +0x20` loop, so the trie is case-insensitive by construction.

---

## 5. Path → archive resolution and duplicate priority

### 5.1 The resolver

`0x140080910` is the path-stat function. Decompiled excerpt:

```c
puVar7 = (undefined4 *)FUN_14009fb60(lVar2 + 0x28, param_2);  // vfs path trie
if (puVar7 != 0) {
  puVar8 = (undefined8 *)FUN_14007d080(lVar2, *puVar7);       // ArchiveFiles[entry[0]]
  ...
  *param_4 = *(undefined8 *)(puVar7 + 2);                     // entry+0x08 = Position
  *param_5 = *(undefined8 *)(puVar7 + 6);                     // entry+0x18 = UncompressedSize
  *(undefined4 *)param_6 = puVar7[10];                        // entry+0x28 = Flags
}
```

`0x140080e20` returns the entry's `UncompressedSize` and falls back to the filesystem size. `0x140080500` returns existence from the same entry, testing `Flags & 8`. There is **no archive scan** in any of these resolvers: the trie entry directly names the archive index and byte position.

### 5.2 The shipped file already resolves duplicates

The archive directories (C) hold the copies below. `file.db` (B) gives the archive index and position.

| Path | Copies in the archive directories | `file.db` `ArchiveFileIndex` | `file.db` `Position` | Cross-check offset |
|---|---|---|---|---|
| `data/blacklists/english.txt` | `data4.rda` (16669), `data10.rda` (16642), `data14.rda` (2751), `data16.rda` (2746) | **16** | **568,314,216** | `data16.rda` offset **568,314,216** |
| `data/config/engine/enginesettings/default.xml` | `data0.rda` (2908), `data11.rda` (3822), `data19.rda` (3863) | **19** | **3,800** | `data19.rda` offset **3,800** |

Reading the raw archive at those positions returns the real file bytes:

* `data16.rda` at 568,314,216: `(?i)\b(w)?h(o|0)re(s|z)?\b\r\n(?i)` (the blacklist text).
* `data19.rda` at 3,800: `<EngineSettings>\r\n  <ViewDistanc...`.

So for every duplicated vanilla path tested, the shipped `FileTree` entry points at the **highest-numbered `dataN`**. The "later dataN wins" rule is therefore already applied when `file.db` is built; the engine does not need a runtime search to pick the winner.

### 5.3 Runtime order also gives last-wins

The runtime mount loop walks `ArchiveFiles` in order `data0, data1, ... data33, de_de0, en_us0, fr_fr0, ru_ru0` (section 2.1), and each archive's directory is inserted with `0x14009f700`, which overwrites. Therefore, for any path that is added at runtime (a new archive, a mod archive, or a re-mount), the **later archive in that vector wins**. The order is not a separate priority table; it is the order of the `ArchiveFiles` records in `file.db`.

### 5.4 Plain answer to the priority question

* The engine does **not** compare two candidate entries by archive number at lookup time.
* The runtime lookup trie is written only by `0x14009f700`. That primitive has exactly three call sites: one from `0x14007e480` (the archive-directory parser, at `0x14007e862`) and two recursive calls inside `0x14009f700` itself (`0x14009f98b`, `0x14009f9dc`). The `FileTree` parser `0x14007db50` never calls it. So the runtime path map is populated from **archive directories**, and the only ordering available to it is the order in which the archives are opened.
* Archives are opened in `ArchiveFiles` order: `data0`, `data1`, … `data33`, `de_de0`, `en_us0`, `fr_fr0`, `ru_ru0` (section 2.1). The insert is last-wins, so **the later archive wins**.
* The shipped `file.db` `FileTree` independently stores exactly one entry per path, and for duplicated vanilla paths that entry names the highest `dataN` (section 5.2). That is the same answer, encoded at build time.
* There is no separate "priority list" beyond the `ArchiveFiles` vector order. The vector is the order.

So: **the runtime rule is archive open order (last-wins); the shipped `file.db` is a second, build-time encoding of the same winner.** The two agree for every duplicate tested. If a new archive is mounted at runtime, the same insert rule makes it last-wins; loose mod files are checked even earlier, before the trie (section 6).

One link is not directly visible and is marked **NOT FOUND** in section 9: `0x14007db50` does not call `0x14009f700`; the only three call sites of the insert are inside `0x14007e480` (and its recursion). The path entries that `0x140080500`/`0x140080910` read must therefore be produced by the archive-directory parse path (`0x14007e480`), which is reached from the mount loop through `0x14007c870` → `0x1400757a0` → `0x14007ee90` → `0x14007f5f0`. The boot benchmark path proves the function can target the global object: at `0x1400e10a6` it calls `0x14007e480(global_vfs, "maindata/benchmark.rda", ...)` directly. The exact merge from `0x14007f5f0`'s temporary `CArchive` into the global `vfs+0x28` trie was not located; see section 9.

---

## 6. Mods and loose files

The executable contains a full `ModManager`:

| String | Address (file offset) | Meaning |
|---|---|---|
| `D:\Projects\Anno7\Source\Components\GameSession\Manager\ModManager.cpp` | `0x509b050` | Mod manager source path |
| `Loading mod {} / {}: {}...` | `0x509b108` | Progress log |
| `mods1` / `mods` | `0x509b118` / `0x509b11c` | Directory token |
| `C:\Projects\Anno7\Game\mods\{}` | `0x54d9298` | Build-machine mods path |
| `{}: modinfo.json: {}` | `0x5050cc0` | Manifest error |
| `ModID`, `CreatorName`, `DeprecateIds`, `ModDependencies`, `LoadAfterIds`, `ModName/English`, `IncompatibleIds`, `Category/English` | `0x5050d38..0x5050dd8` | `modinfo.json` fields |

### 6.0 `VFS_Open` `0x140080740`, disassembled (2026-11-08)

378 bytes, 6 callees, re-read at instruction level. The priority order and both gates are now explicit:

```c
vfs = *(void**)0x1462bc1b8;                        // 0x140080763 -> 0x1462bc1b8 is the VFS singleton
if (FUN_1400822d0(vfs, path)) { *out = 0; return false; }  // gate 0: predicate takes vfs AND path
if (vfs->byte_0x252) {                              // 0x140080780 — mod overlay enabled
    path -> std::wstring        (UTF-16 length loop at 0x1400807b0)
    ok = FUN_1400a9dc0(&vfs->overlay_0x198, &wstr, out);   // 0x14008080f
    free temp wstring
}
if (!ok) ok = FUN_14007f5f0(vfs, path, out);        // 0x140080876 — archive path, rcx = global VFS
if (vfs->byte_0xc8) return ok;                      // 0x14008087e — gate: filesystem fallback disabled
if (ok) return ok;
ok = FUN_1400808c0(vfs, path, out);                 // 0x140080892 — _stat64i32 fallback
```

| fact | address |
|---|---|
| **VFS singleton** | **`0x1462bc1b8`** (load at `0x140080763`); same global the boot function uses |
| overlay enable | `vfs+0x252` |
| overlay object | `vfs+0x198` |
| **filesystem-fallback disable** | **`vfs+0xc8`** — new, not in the earlier description |
| overlay open | `0x1400a9dc0` (takes a **`std::wstring`**, not the `std::string` passed in) |
| archive open | `0x14007f5f0(vfs, path, out)` |

The `vfs+0xc8` gate is the correction: the disk path is not unconditional — it is
mod overlay → archive → disk, with `+0x252` enabling the first and `+0xc8` disabling the last.

**Partially closed, and one earlier claim of mine was wrong (2026-11-08).** I first wrote that the
trieness was "untraced, not missing" because `VFS_Open` passes the global VFS to `0x14007f5f0`. That
is true of the **read** and false of the **write**. The actual picture, all from `E8` xrefs:

| fact | address |
|---|---|
| trie lives at `obj+0x28` | `0x14007e862 lea rcx,[r13+0x28]`, `0x140081230 lea rcx,[rsi+0x28]` |
| trie **lookup** `0x14009fb60` | called from `0x14008067a`, `0x140080b74`, `0x140080e9e`, **`0x140081230`** (inside `0x140080f30`), `0x14401bc07` |
| trie **insert** `0x14009f700` | `0x14007e862` (inside `0x14007e480`, on `param_1+0x28`) + 2 self-recursions |
| `0x14007e480` callers | `0x1400e10a6` (boot, **global VFS**, `benchmark.rda`), `0x14007f6ad` (temp, inside `0x14007f5f0`), `0x14007fb5b` (temp, inside `0x14007f870`), `0x14007ea7b` (own recursion) |

`0x14007f5f0` is therefore **open-by-path**, not mount: hit → `*out = entry[0x18]`
(`UncompressedSize`); miss → split the path, build a **temporary** `CArchive` (`0x14007c8d0`, 608 B),
`0x14007e480(&tmp, outer, …)`, then **recurse** `0x14007f5f0(&tmp, inner, out)` and destroy the temp.
That recursion is nested-archive support (`dataN.rda/inner/path`), and it leaves nothing behind.

**What is still unproven:** the only insert into the *global* trie that I can show is the boot call for
`maindata/benchmark.rda`. The mount loop `0x14007db50` (2,345 B) does **not** call `0x14007e480`, so
how the 38 `dataN.rda` entries reach `vfs+0x28` remains untraced. Status: **narrowed, still open** —
the primitives and offsets are known, one arrow for the archive list is not.

**The nested-archive separator is `|` (U+007C), not `/`.** `0x140092650(path, &outer, &inner, 1)` scans
for the first pipe: `0x14009269a cmp word ptr [r10], 0x7c`. So a nested path is
`maindata/data0.rda|inner/path`, and `0x14007f5f0`'s recursion resolves the part after the pipe inside
the archive named before it. This is the **general** syntax, not a benchmark quirk: the boot function's
split of `maindata/benchmark.rda` on the same `0x7c` (§2, `0x1400e0f50..0x1400e0fd1`) is the identical
call. Any path with no `|` yields "separator not found" from `0x140092650`, which is what sends
`0x14007f5f0` down the pure-trie branch.

Impact on the viewer: none. The editor reads `file.db`'s `FileTree` directly (`GameFileDatabase`), not
the engine's runtime trie, so this arrow matters only for completeness of the engine model.

**Why the error happened (root cause, 2026-11-08).** Binary Ninja's Pseudo-C view **loses the `rsi`
base** in this function and prints dependent accesses as absolute offsets or `nullptr`:

| BN Pseudo-C prints | the instruction is |
|---|---|
| `sub_1400822d0(nullptr, arg2)` | `0x14008076a mov rcx, rsi` |
| `*(uint8_t*)0x252` | `0x140080780 cmp byte [rsi+0x252], 0` |
| `sub_1400a9dc0(0x198, …)` | `0x140080808 lea rcx, [rsi+0x198]` |
| `sub_14007f5f0(nullptr, arg2, arg3)` | `0x140080873 mov rcx, rsi` |
| `!*(uint8_t*)0xc8` | `0x14008087e cmp byte [rsi+0xc8], 0` |

`rsi` is loaded exactly once (`0x140080763 mov rsi, qword [0x1462bc1b8]`) and never reassigned, so
every `nullptr` above is a lost base, not a null argument. A reader who takes that view at face value
concludes the archive open receives no VFS — which is the false premise this item was built on.
**Never read a global-dependent call site from the Pseudo-C view alone; use the disassembly.**

Every resolve entry point in the VFS has the same overlay-first shape:

* `0x140080500` (`VFS_Exists`): `if (*(char*)(vfs+0x252) != 0) { ... FUN_1400a9b20(vfs+0x198, path) ... }`
* `0x140080910` (`VFS_Stat`): `FUN_1400aa0c0(vfs+0x198, path)` before `0x14009fb60`.
* `0x140080e20` (`VFS_Size`): same pattern.
* `0x140080740` (`VFS_Open`): `FUN_1400a9dc0(vfs+0x198, path)` before `0x14007f5f0` archive mount.

The exe also has a plain **filesystem fallback** for loose files even when the overlay is off:

* `0x140080500` ends with `0x1443f9bf8` → `0x1443f8fb0` when the trie lookup misses. `0x1443f9bf8` is a
  3-byte `jmp 0x1443f8fb0` incremental-linking thunk; `0x1443f8fb0` is the statically linked CRT
  `_stat64i32` (not in the import table — `engine-imports.tsv` has no `stat`, only `CreateFileW` /
  `GetFileAttributesW` / `ReadFile` underneath). It returns 0 on success.
* `0x140080e20` returns `lStack_28` from the same stat buffer when the trie has no size.
* `0x1400808c0` is the size-from-disk fallback, re-read 2026-11-08 at instruction level:

  ```asm
  1400808c2  sub  rsp, 0x50                 ; BN displays "sub rsp, 0x30" — the bytes are 0x50
  1400808c6  cmp  qword [rdx+0x10], 0       ; path.size == 0 -> return false
  1400808cd  cmp  qword [rdx+0x18], 8       ; capacity < 8 -> SSO buffer inline
  1400808da  mov  rax, [rdx]                ; else heap data pointer
  1400808dd  lea  rdx, [rsp+0x20]           ; &st
  1400808e5  call 0x1443f9bf8               ; _stat64i32(path, &st)
  1400808ee  movsxd rax, dword [rsp+0x34]   ; st.st_size  (32-bit, +0x14 in the struct)
  1400808f3  mov  [rbx], rax                ; *outSize = st_size;  rbx = r8 = arg3
  ```

  So the real signature is `bool (void* vfs, const std::string& path, int64_t* outSize)` — arg1 is
  unused, arg2 is a **`std::string`**, not BN's `int64_t*`. `0x140080740` (`VFS_Open`) calls this when
  the archive mount fails.

  **Consequence:** the fallback size comes from `st_size`, which `_stat64i32` stores as a **32-bit**
  field and the code sign-extends with `movsxd`. A loose file of 4 GiB or more would report a wrapped
  size on this path. Nothing in the shipped archives is near that, so it does not affect the game — but
  a tool that reuses this reasoning for large extracted files must not.

So the answer to "does the exe still have a read-from-disk path?" is **yes**: the exe checks the mod overlay, then the archive trie, then the physical filesystem. The mod manager is in the exe; it is not only a loader hook. `modinfo.json` exposes `LoadAfterIds`, `ModDependencies` and `IncompatibleIds`, which is where mod-to-mod order is expressed; the exact sort function was not traced.

---

## 7. RDA open and index code

### 7.1 Header

`0x140076d80` (`Rda_ReadHeader`) reads **0x318 = 792 bytes** at offset 0 and compares the first string with `Resource File V2.2` (`0x145050360`):

```c
lVar3 = (**(code **)(*param_1 + 0x18))(param_1, plVar4, 0x318);
if (lVar3 == 0x318) {
  ...
  iVar2 = FUN_14004e8b0(&uStack_28, &UNK_145050360); // "Resource File V2.2"
  if (iVar2 == 0) { param_1[0x80] = param_1[0x75]; return plVar4; }
}
```

This matches our loader's `RdaDirectory` constants: `HeaderSize = 792`, `FirstBlockOffsetPosition = 784`.

### 7.2 Block chain

`0x140076ea0` (`Rda_NextBlock`) walks the block chain:

```c
lVar3 = param_1[0x80];                    // current block offset
lVar1 = (**(code **)(*param_1 + 0x30))(param_1); // file length
...
(**(code **)(*param_1 + 0x20))(param_1, lVar3, 0); // seek
(**(code **)(*param_1 + 0x18))(param_1, param_1 + 0x78); // read 32-byte block header
lVar3 = param_1[0x7b];                    // next block offset
```

Block header fields (in the reader object):

| Offset | Size | Field |
|---|---|---|
| `+0x3c0` | u32 | block flags |
| `+0x3c4` | u32 | entry count |
| `+0x3c8` | u32 | compressed size |
| `+0x3cc` | u32 | uncompressed size |
| `+0x3d0`/`+0x3d8` | u64 | next block offset |

`0x140076f80` (`Rda_LoadBlock`) loads/decompresses one block, then exposes the entries as 0x230-byte records. `0x14007e480` reads `entry+0x208` (offset), `+0x210` (compressed size), `+0x218` (uncompressed size), `+0x220` (timestamp).

### 7.3 Priority list

There is no global "RDA priority" structure separate from the `ArchiveFiles` vector. The vector order is the priority: index 0 is `data0.rda`, index 37 is `ru_ru0.rda`. The index is stored in every resolved entry at `+0x00`, and `0x14007d080` turns it back into the archive path.

---

## 8. Our loader versus the engine

The loader was reworked while this document was being written: `GameArchiveFiles.Build` now opens `maindata\file.db` first (section 14), and the old glob-and-merge path is only the fallback for an install without an index. The table compares the engine against that current code, and calls out the fallback separately.

| Aspect | Engine (proven) | Current loader (source in this repo) | Difference |
|---|---|---|---|
| Index source | `maindata/file.db` first (`0x14007d2a0`), then the archive directories | `GameFileDatabase.Open` → `RdaFileSystem.FromFileDatabase` (`src\IslandEditor.Formats\Archive\GameFileDatabase.cs`, `RdaFileSystem.cs`); `GameArchiveFiles.Build` falls back to `RdaFileSystem.Build` only when `file.db` is absent | Same source when the index is present; the fallback is still the old directory scan |
| Archive set | 38: `data0..data33`, `de_de0`, `en_us0`, `fr_fr0`, `ru_ru0` (section 2.1) | `database.Archives` from `ArchiveFiles` (38) | Same when the index is present; the fallback's `GameArchiveSet` regex `^data(?<order>\d+)\.rda$` still excludes the four locale archives |
| Archive order | `ArchiveFiles` order, then `LastArchiveFile` | `ArchiveFiles` order; `LastArchiveFile` is read and checked against the last name (`GameArchiveFiles.BuildFromGameIndex`) | Same |
| Duplicate rule | Last insert wins (`0x14009f700`); the shipped `FileTree` already points at the highest `dataN` | `FromFileDatabase` takes the single `FileTree` record per path; the fallback `RdaFileSystem.Merge` is last-wins + `IsDeleted` removal | Same result for vanilla; the runtime and the index agree |
| Deleted entries | Tombstone retained; `Flags & 8` makes `VFS_Exists` false | `GameFileDatabase` counts and skips `Flags & 8` records (`deleted++`), so they are not in `Files` | Same visible result; the loader does not keep the tombstone node |
| Memory-resident entries | `Flags & 4`; `ResidentBufferIndex` absent means buffer 0; bytes come from `file.db` `ResidentBuffers` | `GameFileDatabase` does the same (`Flags & 4`, absent index → 0) and `RdaFileSystem.GlobalResidentBuffers` serves them | Same |
| Path lookup | Component trie at `vfs+0x28`, case-insensitive, split on `/` | Sorted array + binary search, `OrdinalIgnoreCase` (`RdaFileSystem.TryFind`) | Different data structure, same case-insensitive result |
| Mods / loose files | Mod overlay `vfs+0x198` first, then archive trie, then `GetFileAttributesW` | No mod overlay in the archive index path | We do not see `mods/` overrides; this is the largest functional difference |
| `file.db` resident buffers | `ResidentBuffers` section (`0x1b62d950`), four embedded bodies | `GameFileDatabase.ResidentBuffers` / `RdaFileSystem.GlobalResidentBuffers` | Same |
| Config read order | `assets.xml`, `properties.xml`, `templates.xml` | `GamePathTable` lists `assets.xml`, `templates.xml`, `properties.xml` | Order differs; it is a catalogue order, not a dependency order |
| Checksum | `checksum.db` read after `file.db`; `md5(hex(md5(file.db)) + "\r\n" + salt)` | `GameFileChecksum.Verify` reads the salt from `Anno1800.exe` and recomputes the same formula | Same formula; verified on this install (section 14.2) |
| Path case | Lowercases every component before insert/lookup (`0x14009f700` / `0x14009fb60`) | `StringComparer.OrdinalIgnoreCase` | Equivalent for ASCII; not proven for all Unicode |
| `file.db` v1/v2/v3 | v3 in this install; v2/v1 supported by the same reader | `GameFileDatabase` detects v1/v2/v3 and binds by dictionary name, not numeric id | Same, and deliberately name-bound because published id orders differ |

Exact source anchors for the right-hand column:

* `src\IslandEditor.Formats\Archive\GameFileDatabase.cs` — `Open`, `Parse`, `DetectVersion`, `Flags`/`ResidentBufferIndex` handling.
* `src\IslandEditor.Formats\Archive\GameFileChecksum.cs` — `Verify`, `Compute`, `FindSalt`.
* `src\IslandEditor.Formats\Archive\RdaFileSystem.cs` — `FromFileDatabase` (engine index), `Build`/`Merge` (fallback), `TryFind` (binary search).
* `src\IslandEditor.Formats\Archive\RdaDirectory.cs` — `HeaderSize = 792`, `FirstBlockOffsetPosition = 784`, `BlockHeaderSize = 32`, `EntrySize = 560`, `PathSize = 520`.
* `src\IslandEditor.Formats\Archive\RdaFileSystemReader.cs` — per-archive reader and resident buffers.
* `src\IslandEditor.Sequence\GameArchiveFiles.cs` — `Build` chooses `file.db` and falls back to the directory scan.
* `src\IslandEditor.Core\Games\GameArchiveSet.cs` — `^data(?<order>\d+)\.rda$` + `NaturalOrder` (fallback only).
* `src\IslandEditor.Core\Games\GameProfiles.cs` — Anno 1800 `GamePathTable` order and archive regex.

---

## 9. NOT FOUND / unproven

Each item states what was searched.

1. **Protected entry → `main` edge.** `0x159a40020` jumps to `0x159a3f000`; that body is obfuscated/VM code. `0x14004ddb0` has **0** direct `E8` callers in the image and **0** absolute 8-byte pointers in the file. The chain from `0x159a3f000` to `0x14004ddb0` is not proven. Searched: direct-call scan of every executable section, absolute 8-byte pointer scan for `0x14004ddb0`, Ghidra decompile of `0x159a3f000`.

2. **Exact merge of `FileTree`/`ArchiveFiles` into `vfs+0x28`.** `0x14007db50` does not call `0x14009f700`; the insert has exactly three call sites: `0x14007e862` (inside `0x14007e480`) and the two recursive calls `0x14009f98b`/`0x14009f9dc` inside `0x14009f700` itself. The mount path `0x14007f5f0` parses into a temporary `CArchive` and calls `0x14007ce60` (destructor). The instruction that moves those entries into the global trie was not located. Searched: all callers of `0x14009f700`, `0x14007e480`, `0x14007f5f0`, `0x14007c870`, `0x14007ce60`; decompile of each. The runtime conclusion in section 5.4 relies on the fact that no other insert path exists, not on having seen the final store.

   **Revised 2026-11-08.** The trie at `vfs+0x28` is **read** by `0x14009fb60`, called from
   `0x140080f30` at `0x140081230` (`ENGINE-BOOT-ORDER.md` §6.0 table). It is **written** by
   `0x14009f700`, called only from `0x14007e480` at `0x14007e862` on `param_1+0x28`. Of
   `0x14007e480`'s four callers, exactly one passes the **global VFS** — the boot site
   `0x1400e10a6`, and only for `maindata/benchmark.rda`; the other three pass temporary archive
   objects. The mount loop `0x14007db50` does not call it. So the insert path for the 38
   `dataN.rda` entries is still not traced: **narrowed, still open** — not closed. (An earlier
   revision of this entry claimed it was retracted; that claim was wrong and is withdrawn.)

   The caller set is **exhaustive**, not just `E8`: zero `E9 jmp rel32` and zero absolute 8-byte
   pointers to `0x14007e480` exist in the image. The virtual route was also checked — the mount loop
   opens archives through `0x14007c870` → vtable `0x145050238` slot `0x40` = `0x1400757a0` →
   `0x14007ee90`, which is the **stream** open (`CreateFileW`-shaped `0xc0000000, 1, 0, 2, 0x8000080`),
   and neither of those calls `0x14007e480`. So the global trie insert for the archive list happens
   through none of the paths reachable from the mount loop.

   **RVA-pointer hypothesis tested and falsified.** This binary stores function pointers as
   image-relative RVAs (e.g. `call qword [data_144ec95d8]` holds `0x5e516a2`), so a table holding
   `0x0007e480` would be invisible to an `E8`/`E9`/qword scan. A 4-byte and 8-byte RVA scan was run for
   `0x14007e480`, `0x14007ee90`, `0x14007c870`, `0x14009f700` and `0x1400757a0`. Every hit in `.data`
   is an **aligned `.pdata` entry's `Begin` field** — the documented false positive — verified
   structurally (`{Begin, End, Unwind}`, `End <= next.Begin`, `UnwindInfo.version == 1`, exception
   directory `0x19a52000`/`0x3330c0` = 279,568 entries). Two further hits for `0x9f700` fall in the
   obfuscated `.text1` and are not on verified instruction boundaries. No dispatch table exists.

   Remaining candidates, all unproven: an indirect `call reg` whose pointer is computed rather than
   loaded from a static table; or the insert happening inside the obfuscated `.text1` VM region, which
   static scans do not model.

   **Where that region is (BN PE dump + measurement, 2026-11-08).** `.text1` is
   `CODE | EXECUTE | READ | WRITE`, RVA `0x682d000`, virtualSize `0x131fc5c5`, rawSize `0x131fc600`
   at file offset `0x62b7a00` — about **320 MB, roughly four times `.text` (0x4ec8000)**. (An earlier
   note called the odd virtualSize a "packer tell"; that was wrong — it is `0x3b` **smaller** than
   rawSize, which is the ordinary last-page case.)

   Byte entropy measured over 64 KB samples, which settles whether the region is even analyzable:

   | section | entropy | zero bytes |
   |---|---|---|
   | `.text` | 6.06 – 6.54 bits/byte | 6 – 9 % |
   | **`.text1`** | **6.72 – 6.84 bits/byte, uniform at 0/10/25/50/75/95 %** | 3.5 – 6.7 % |
   | `.xtext` | 2.58 – 5.26 bits/byte | 38 – 69 % |

   `.text1` is **not** encrypted or compressed (that would read ~7.9+). It is code-like and homogeneous
   across the whole 320 MB, which is the signature of obfuscated/VM code and means the region **is**
   analyzable — BN's linear sweep is the right instrument for it. Any insert living there is invisible
   to `E8`/`E9`/RVA scans, which is why this candidate cannot be closed statically.

   **Corroborated 2026-11-08 from semantics, not just entropy:** the semantic-string scan found a
   function at **`0x159733930`** (RVA `0x19733930`, inside `.text1`) that loads the literal `"NORMAL"`
   and passes it to the intern helper `0x144893e90`. A region that builds interned string handles holds
   real code, so `.text1` is not a blob and the "the call may live in `.text1`" hypothesis is live
   rather than hopeless.

   **How `.text1` code behaves (from that function).** It is internally consistent, not opaque
   bytecode: it interns names (`sub_144893e90(&handle, "NORMAL")`), runs its own refcount protocol
   (the obfuscated constant `data_149ae98fa ^ 0xd0013e38`), and calls its own functions through jump
   thunks (`j_sub_1596c4860`, also `.text1`). So `.text1` entries are reached via `j_sub_`/bridge
   trampolines rather than plain `E8` from `.text`, which is exactly why the trie-insert scan could not
   see them — and it means the insert, if it is there, will be found by following `.text1` thunks, not
   by call-xref scans.

   **Two naming corrections established by the same dump**, so they are not repeated wrongly:
   1. There is **no `.pdata` section**. The exception directory (`RVA 0x19a52000`, size `0x3330c0`)
      coincides exactly with **`.data`** (VA `0x19a52000`, virtualSize `0x3330c0`). All 279,568
      `RUNTIME_FUNCTION` entries *are* `.data`; a 4-byte RVA found there is a `Begin` field, never a
      function pointer.
   2. Engine **mutable globals live in `.rdata`, not `.xtext`.** `.rdata` is `CODE | READ | WRITE`
      with virtualSize `0x67f000` > rawSize `0x43f600`, so ~2.3 MB of it is a zero-filled BSS tail.
      Measured: VFS `0x1462bc1b8` → `.rdata+0x4671b8`, engine `0x1462d7748` → `.rdata+0x482748`,
      active engine `0x1462d7888` → `.rdata+0x482888`, inland-water `0x1462bc7b0` → `.rdata+0x4677b0`,
      all uninitialized. Constants are in the initialized part: opcode names `0x1451f0d10` →
      `.xtext+0x327d10`, vertex formats `0x145f24520` → `.rdata+0xcf520`.

3. **`checksum.db` semantics — initially NOT FOUND here, resolved independently in section 14.** This analysis could not identify the comparison code; the file contains `5c95022cd1c0dc28055f03187bc14774` (32 ASCII bytes + zero padding), while MD5 of `file.db` is `4e72cc883480ea26b719089537dd6981` and MD5 of `data0.rda` is `a1f5a8a7a7f294cf47f7c19a2269aab6` (so it is not a plain MD5 of either). Section 14's independent work found the published formula `md5(hex(md5(file.db)) + "\r\n" + salt)` and the salt literal `5443083368c9be33b50e3fdb3a8fa287` at executable file offset `0x5054758`; that formula reproduces `checksum.db` exactly. The engine call site is still `0x1400e0e85` → `0x1400e0450`, and `0x14009c4b0` still supplies the stage-1 MD5 of `file.db`.

4. **`PathMap` / `FileMap` as engine top-level sections.** `0x14007d2a0` and `0x14007db50` request only `ArchiveMap`, `FileTree`, `ArchiveFiles`, `LastArchiveFile`, `ResidentBuffers`. `PathMap` and `FileMap` are dictionary names and node kinds inside `FileTree` (section 13.5.1); no engine code path that requests them as *top-level* sections was found. The editor's new reader (`GameFileDatabase`) does request them by name, which is a loader-side choice, not an engine request.

5. **`ResidentBufferIndex` → path mapping.** The four embedded bodies and their `Size` values are proven (section 3.6); the code that associates a `ResidentBufferIndex` with a `FileName` was not traced.

6. **Mod-to-mod sort.** `LoadAfterIds`, `ModDependencies` and `IncompatibleIds` strings are present and the overlay is checked first, but the comparator/sort function that orders mods was not traced.

7. **A "later dataN wins" comparator.** No code compares two archive numbers for the same path. The behaviour is produced by (a) the shipped `FileTree` pointing at the highest `dataN`, and (b) last-insert-wins in `ArchiveFiles` order. Searched: `0x14009f700` (no comparison), `0x14007e480` (no comparison), `0x140080500`/`0x140080910` (single-entry lookup).

---

## 10. Symbol recovery (what the binary actually gives)

| Source | Result |
|---|---|
| Import thunks | 794 named IAT entries resolved from the PE import and delay-import directories (e.g. `CreateFileW`, `GetFileAttributesW`, `MapViewOfFile`); used to annotate the file-I/O helpers |
| MSVC RTTI | 28,122 `.?AV...` records are present, but the class names are **randomised** (`.?AVBAB`, `.?AVBAC`, `.?AVBAD`, ...). No `CArchive`, `CFileIO`, `CFileTree` or `ModManager` RTTI name exists. Measured zero for class-name recovery. |
| Vtable pattern | `CFileIO` vtable at `0x145050238`: `+0x18 = 0x140074c90` (read), `+0x20 = 0x140075550` (seek), `+0x30 = 0x140075720` (file length), `+0x40 = 0x1400757a0` (open), `+0x48 = 0x140075b10` (close). The open slot is what the `file.db` archive loop calls through `0x14007c870`. |
| Behavioural names | 34 functions were named and commented in the Ghidra project (`NameProven.java`), all `SourceType.AI`: `main`, `game_init`, `game_load_step`, `boot_load_filedb_and_config`, `CFileTree_Load`, `CFileTree_ReadSections`, `CArchive_ReadDirectory`, `CArchive_Mount`, `VFS_Exists`, `VFS_Stat`, `VFS_Size`, `VFS_Open`, `PathTrie_Insert`, `PathTrie_Find`, `ArchiveFiles_At`, `CFileIO_OpenNode`, `CFileIO_Open`, `Rda_ReadHeader`, `Rda_NextBlock`, `Rda_LoadBlock`, `ModOverlay_Exists`, `ModOverlay_Stat`, `ModOverlay_Open`, `LoadXmlByPath`, `LoadFileWithHash`, `CFileIO_LoadAndHash`, `FileDb_ParseFooter`, `FileDb_SelectChunk`, `FileDb_ReadStringField`, `FileDb_ReadString`, `FileDb_ReadByte`, `FileDb_WriteTag`, `FileDb_WriteEnd`. These names are annotations; the addresses are the evidence. |

The RTTI names being random is itself evidence that the executable is protected/obfuscated in the same way as the entry stub (`0x159a3f000`). It is why this document cites addresses and file bytes rather than recovered class names.

## 11. Full Ghidra analysis

The first import was deliberately `-noanalysis` because the image is 430,808,600 bytes and its PE exception directory alone defines **213,148 functions** (baseline measured with `Stats.java` on `ghproj_ro`):

| Metric | Baseline |
|---|---|
| Functions (total) | 213,148 |
| Functions (non-external) | 213,148 |
| Symbols | 214,510 |
| Image base | `0x140000000` |
| Language | `x86:LE:64:default` |
| Memory blocks | 19 |

A full auto-analysis run was then started on the working project `ghproj` with the default analyzer set, `-max-cpu 12`, and `-analysisTimeoutPerFile 21600` (6 hours). It **reached the 6-hour timeout without completing**. Ghidra saved the processed program; the saved state is the plateau documented here.

| Metric | Baseline (import, no analysis) | After 6-hour auto-analysis |
|---|---|---|
| Functions (total) | 213,148 | **272,473** |
| Functions with a body | 213,148 | **272,338** |
| Symbols | 214,510 | **342,095** |
| Defined data | not measured | **2,281,106** |
| Defined strings | not measured | **67,511** |
| Instructions | not measured | **37,889,831** |

Analyzer breakdown from the run's own report (`AutoAnalysisManager`):

| Analyzer | Seconds |
|---|---|
| x86 Constant Reference Analyzer | 13,522.370 |
| Scalar Operand References | 2,509.316 |
| Decompiler Switch Analysis | 2,366.089 |
| Create Function | 1,023.984 |
| Subroutine References | 755.083 |
| Call-Fixup Installer | 428.110 |
| Disassemble Entry Points | 346.066 |
| Reference | 301.435 |
| Data Reference | 131.241 |
| Non-Returning Functions - Discovered | 143.230 |
| **Total** | **21,599** |

The run's warnings are dominated by addresses that are not mapped memory (`0x05e5xxxx`, `0x20cccccc`, `0x1645c8948`, `0x181575640`, ...), produced by the obfuscated/protected regions. `Windows x86 PE Exception Handling` and `Windows x86 PE RTTI Analyzer` completed in under 0.2 s each; the PE exception directory had already supplied the 213,148 baseline functions at import time. The `x86 Constant Reference Analyzer` alone consumed 62.6% of the run and did not finish; this is the documented plateau, not a claim that the program is fully analyzed.

The 34 behavioural names and comments from section 10 were applied to both the read-only query project `ghproj_ro` and the analyzed `ghproj`; the analyzed project also retains the analysis-derived symbols. All names are `SourceType.AI` annotations.

---

## 12. Short answer

1. **First read:** `maindata\file.db`, at `0x1400e0e29` → `0x14007d2a0`, before any archive or config XML.
2. **Next reads:** `maindata/checksum.db`, then `data/config/export/main/asset/assets.xml`, `properties.xml`, `templates.xml`, then optional `maindata/benchmark.rda`. Inside `file.db`: `ArchiveMap`, `FileTree`, `ArchiveFiles`, `LastArchiveFile`, `ResidentBuffers`, then the 38 archives in `ArchiveFiles` order.
3. **`file.db` layout:** an 8-byte `{u32 payloadLength, u32 id}` stream, payload padded to 8; the footer names the section and field tables. The footer's section dictionary has **6 names** (`ArchiveMap`, `FileTree`, `ArchiveFiles`, `PathMap`, `FileMap`, `ResidentBuffers`) and the attribute dictionary has **11 names** (`FileName`, `ArchiveFileIndex`, `ModificationTime`, `Flags`, `Position`, `UncompressedSize`, `ResidentBufferIndex`, `CompressedSize`, `LastArchiveFile`, `Size`, `Buffer`). In the physical tree, `0x0004` is a directory node, `0x0005` is its child list, `0x0000` closes a list, `0x0001` separates a name from its body, `0x8000` is a name, and `id >= 0x8000` is an attribute.
4. **Priority:** the shipped `FileTree` already resolves each duplicated path to the highest-numbered `dataN` (verified against `data4/10/14/16` and `data0/11/19`); the runtime also inserts archive entries in `ArchiveFiles` order with unconditional overwrite, so later mounts win. There is no separate comparator.
5. **Contradiction with the brief's assumption:** the u32s before `data` are TLV headers (`length, tag`), not `child count, flags, archive id, size`; the archive id/size/offset are separate tagged fields, and `file.db` has no duplicate path rows to prioritise.

---

## 13. Decoding `file.db`: the published format, verified byte for byte

`maindata\file.db` is a **BlueByte FileDB document**, the same container family as
`gamedata.data`, `rd3d.data`, `export.bin`, `.tmc`, `.ctt` and `.fc`. It is not a
FlatBuffer and not a bespoke archive index. The container is publicly specified and
has a reference implementation, so nothing here has to be inferred from disassembly.

### 13.1 Sources

| Source | What it gives |
|---|---|
| `lysannschlegel/RDAExplorer` wiki, [file.db-format](https://github.com/lysannschlegel/RDAExplorer/wiki/file.db-format) | **Version 1** grammar: content section, tag section, 7-bit-encoded lengths, `name\0` + `u16 id` dictionary entries |
| `anno-mods/FileDBReader` wiki, [Anno Fileformats: compression version 2 & 3](https://github.com/anno-mods/FileDBReader/wiki/Anno-Fileformats:-compression-version-2-%26-3) | **Version 2 / 3** grammar: footer offsets, 8-byte attribute blocks, `u32` dictionaries, magic bytes, V3 node count |
| `anno-mods/FileDBReader`, `FileDBSerializer/FileDBSerializer/IO/Parsing/Versions/BBStructureParser_V1.cs` / `_V2.cs` | reference reader: `ReadNextOperation`, `ReadAttribContent`, `ParseDictionary` |
| `anno-mods/FileDBReader`, `.../Document/Versioning.cs`, `.../IO/VersionDetector.cs` | magic bytes, `GetOffsetToOffsets` (4 for V1, 16 for V2/V3), 8-byte blocks, version detection from the last 8 bytes |
| `xforce/anno1800-mod-loader`, `libs/xml-operations/src/xml_filedb_reader.cc` | independent C++ reader **and writer** (`FileDbWriter::write`, `_write_table`, `_write_remainder`); the writer is what proves the V3 node-count slot layout |
| `AnnoMods.BBDom` (NuGet) | the same reader as a library; **already vendored here** at `third_party\AnnoMods.BBDom.dll`, referenced by `IslandEditor.Formats.csproj:31-32` |

### 13.2 The format

**Version 1** (Anno 1800 up to GU 12)

| Offset | Field |
|---|---|
| 0 | content section |
| X | tag section |
| -4 | `int32` offset of the tag section |

- record: `u16 id`; if `id >= 0x8000` an attribute follows as `7-bit length` + payload, **unpadded**; if `id == 0` the node closes; otherwise a tag opens.
- dictionary: `7-bit count`, then per entry `name\0` followed by `u16 id`.

**Version 2 / 3** (GU 12 onward; V3 is what ships today)

| Offset | Field | Size |
|---|---|---|
| 0 | content section | variable |
| X | tag dictionary | variable |
| Y | attribute dictionary | variable |
| -32 | unused, all zero | 8 |
| -24 | `u32 0`, `u32 nodeCount` | 8 |
| -16 | `u32` tag-section offset | 4 |
| -12 | `u32` attribute-section offset | 4 |
| -8 | magic | 8 |

- magic V2 = `08 00 00 00 FE FF FF FF`; **V3 = `08 00 00 00 FD FF FF FF`**.
- record: `u32 length`, `u32 id`. `id <= 0` closes a node, `id >= 0x8000` is an attribute whose payload is `length` bytes **padded up to 8**, anything else opens a tag.
- dictionary: `u32 count`, `u16 ids[count]`, then `count` NUL-terminated ASCII names, padded to 8.
- version detection: read the last 8 bytes; V2/V3 match their magic, otherwise V1.

### 13.3 Verified on this install

`tools\FileDbDiff\filedb_layout_probe.py` (read-only `mmap`) walks the shipped file:

| Measurement | Value |
|---|---|
| size | 589,185,296 |
| detected version | **3** (`0x00000008 0xFFFFFFFD`) |
| tag-section offset | `0x231E3FF8` |
| attribute-section offset | `0x231E4050` |
| node count (`u32@-20`) | 6,650,774 |
| walk: tags / attributes / terminators | 1,106,453 / 5,544,320 / 1,106,454 |
| walk: nodes (+root) | 6,650,773 (+1) → footer **exact** |
| content section end | `0x231E3FF8` → tag section **exact** |
| tag dictionary | 6 entries |
| attribute dictionary | 11 entries |
| `FileName` records | **1,048,916** |
| `Flags & 8` tombstones | **606,849** |

Every one of the 1,048,916 file records carries a `FileName`; the tree is unique
per path, which is why "later `dataN` wins" is a property of `ArchiveFileIndex`
(see section 5), not of duplicate rows.

### 13.4 Correction to the record count

Earlier notes in this repository reported "7,757,227 records". That number is the
**node + terminator** total:

```
6,650,773 nodes + 1,106,454 terminators = 7,757,227
```

The document itself has **6,650,773 nodes**; the footer's `nodeCount` is
6,650,774 because the writer counts the root as well
(`xml_filedb_reader.cc:562`, `_node_count = 1`, then
`_write<int32_t>(0, writer._node_count)` at line 539). Terminators are structural
bytes, not records, and must not be counted as such.

### 13.5 Reading a path out of it

1. Parse the content section; keep the top-level tag nodes `ArchiveMap`,
   `FileTree`, `ArchiveFiles` (plus `ResidentBuffers`, and the schema-only
   `PathMap` / `FileMap`, which no runtime reader requests — section 9.4).
2. `ArchiveFiles` holds the 38 archives in mount order (`data0..data33`, then the
   four locale archives). `ArchiveFileIndex` is a 0-based index into it.
3. `FileTree` is the path trie. Each file node carries `FileName`,
   `ArchiveFileIndex`, `Flags`, `Position`, `CompressedSize`,
   `UncompressedSize`, `ModificationTime`.
4. `Flags & 8` marks a tombstone: the path existed in an earlier archive and was
   deleted by a later one.
5. To read the bytes: open `ArchiveFiles[ArchiveFileIndex]`, seek `Position`,
   read `CompressedSize`, inflate to `UncompressedSize` (RDA 2.2 block format).

This is exactly what `tools\FileDbDiff\file_db_diff.py` does when it diffs the
index against `RdaFileSystem.Merge`; the structural probe above only proves the
container, not the merge.

#### 13.5.1 Field encoding, measured on the shipped file

`tools\FileDbDiff\filedb_path_lookup.py` resolves one path in a single streaming
pass (O(depth) memory) and prints its record:

```
$ python tools\FileDbDiff\filedb_path_lookup.py data/config/export/main/asset/assets.xml
FileName            data/config/export/main/asset/assets.xml
ArchiveFileIndex    33
Position            306648
CompressedSize      289292488
UncompressedSize    289292488
ModificationTime    1731330697
```

| Field | Encoding | Note |
|---|---|---|
| `FileName` | UTF-16LE, no terminator in the payload | the **complete** virtual path; the only authoritative name |
| `ArchiveFileIndex` | `u32` | **omitted when the value is 0** — 5,384 records omit it and **no** record stores `0`, so absent means `data0.rda` (confirmed: `...ambientsettings/local/3rd_party_jailer.xml` omits it, and its `Position 92807` / `CompressedSize 2724` is the verified `data0.rda` entry) |
| `Flags` | `u32` | `0x8` = tombstone |
| `Position`, `CompressedSize`, `UncompressedSize` | `u64` | not `u32` |
| `ModificationTime` | `u64` | Unix seconds (`1731330697` = 2024-11-11) |
| `ResidentBufferIndex` | `u32` | index into `ResidentBuffers` |

Two structural details that matter if the tree is walked directly:

- a file record is either an anonymous `None` node carrying the attributes, or a
  `FileMap` node wrapping one (`17,093` of the `1,048,916` records are wrapped);
  the `FileName` attribute is what identifies a record, not the tag kind;
- a `PathMap` node carries **two** anonymous `0x8000` attributes, so the path must
  **not** be rebuilt by concatenating segments. `FileName` is the source of truth;
  the trie is only the engine's lookup accelerator.

### 13.6 What the editor already uses

- **Island documents** (`.a7m` → `gamedata.data`, `rd3d.data`, `.a7minfo`, `.tmc`)
  are decoded by `AnnoMods.BBDom.dll` — the reference implementation from
  `anno-mods/FileDBReader` — through `FileDbDocument.Read`
  (`src\IslandEditor.Formats\FileDb\FileDbDocument.cs:40-69`).
  That path also **re-serialises the document and requires the bytes to match**
  (line 63), which is a hard check that the container was understood, not
  approximated.
- **The master index** `maindata\file.db` is read by the Python tools under
  `tools\FileDbDiff\` (`file_db_diff.py` for the diff, `filedb_layout_probe.py`
  for the container proof). Both open the file read-only and never write to the
  game folder.

---

## 14. The engine's index, wired into the editor

The editor no longer discovers archives by globbing `maindata\*.rda` and merging
their directories. It follows the engine's sequence:

```
maindata\file.db  ->  maindata\checksum.db  ->  the archives in ArchiveFiles order
```

### 14.1 What reads what

| Step | Code | What it does |
|---|---|---|
| 1 | `GameFileDatabase.Open(archiveFolder)` (`IslandEditor.Formats.Archive`) | one streaming pass over `file.db`: version detection, both dictionaries, then the tree. Produces the `ArchiveFiles` list, every live record and the embedded resident buffers |
| 2 | `GameFileChecksum.Verify(archiveFolder, executable)` | reads `checksum.db`, finds the stage-2 salt **inside `Anno1800.exe`**, recomputes and compares |
| 3 | `RdaFileSystem.FromFileDatabase(database)` | builds the same `RdaFileSystem` the rest of the editor consumes, with `Archives` in `ArchiveFiles` order and every entry taken from its record |
| 4 | `GameArchiveFiles.Build` | calls 1–3 when `file.db` exists; only an install without an index falls back to the old directory scan (logged as a warning) |

`GameArchiveFiles` now validates a cached index by re-stamping the archives
instead of comparing a globbed list, so the engine's order is preserved.

### 14.2 Measured on this install

```
file.db v3  live=442,067  deleted=606,849  resident=5,278  buffers=4  archives=38  parse=1,744 ms
LastArchiveFile=maindata/ru_ru0.rda
checksum.db Verified  salt=5443083368c9be33b50e3fdb3a8fa287
                      expected=5c95022cd1c0dc28055f03187bc14774
                      computed=5c95022cd1c0dc28055f03187bc14774
```

442,067 live = the 441,372 flat entries the old merge produced **plus the 695
nested `*.a7m|gamedata.data` / `|rd3d.data` records** that the RDA directories do
not list. 38 archives = `data0..data33` plus `de_de0/en_us0/fr_fr0/ru_ru0`.

Reads through the new path:

| Path | Archive | Offset | Size | Head |
|---|---|---:|---:|---|
| `data/config/engine/ambientsettings/local/3rd_party_jailer.xml` | 0 | 92,807 | 2,724 | `<AmbientArea>…` |
| `data/config/game/camera.xml` | 25 | 529,166,871 | 6,563 | `<!-- Camera configuration file …` |
| `data/graphics/buildings/3rd_party/3rd_party_01/3rd_party_01.cfg` | resident 0 | 0 | 5,801 | `<Config><ConfigType>MAIN</ConfigType>` |
| `data/graphics/buildings/3rd_party/3rd_party_01/3rd_party_01.ifo` | resident 2 | 0 | 1,405 | `<Info><BoundingBox>` |

End-to-end through the editor's own services (`ResourceProbe`, which uses
`GameArchiveFiles` + `GameArchiveResolver`): **3/3 models resolved**, 0 misses,
0 failures, including two `.cfg` files served from resident buffer 0.

### 14.3 Audit of `AnnoRDA` (`lysannschlegel/AnnoRDA`, commit `a53cc5f`)

The zip in `Downloads` is byte-identical to the cloned repository (70 files, only
CRLF/LF differences). What it is worth, and what it is not:

**Correct and adopted**

- `AnnoRDA.ChecksumDB/Generator.cs` — the stage-2 formula. Its
  `STAGE2_SUFFIX_BYTES` is the ASCII `"\r\n5443083368c9be33b50e3fdb3a8fa287"`,
  the same string at file offset `0x5054758` of `Anno1800.exe`, in the same
  literal block as the wide `checksum.db` (`0x50547DA`) and `file.db`
  (`0x505480A`). The editor reads that literal from the executable instead of
  repeating it, and the recomputation reproduces `checksum.db` exactly.
- `FileDB/Writer/FileSystemWriter.cs` — the **omission rules**, which are the
  semantics of the records: `ArchiveFileIndex`, `Position`, `CompressedSize`,
  `UncompressedSize`, `ModificationTime`, `Flags` and `ResidentBufferIndex` are
  written **only when non-zero**. An absent attribute means zero, not "unknown".
- `FileDB/Reader/FileSystemReader.cs` — the tree grammar (`PathMap` = folder with
  `@String` + `List`; `FileMap` = one structure holding `@String` + `List` per
  file; `ArchiveFiles` and `ResidentBuffers` = a flat sequence of `List`s).
- `AnnoRDA/FileSystem.cs` — `OverwriteWith` gives "later archive wins" per file,
  and `FileSystemWriter` records `ArchiveFiles` in the same load order.

**Wrong for this game, and rejected**

- `FileDB/Structs/FileSystemTags.cs` declares
  `Position=0x8003, CompressedSize=0x8004, UncompressedSize=0x8005,
  ModificationTime=0x8006, Flags=0x8007`. The shipped dictionary is
  `0x8003 Flags, 0x8004 Position, 0x8005 CompressedSize, 0x8006 UncompressedSize,
  0x8007 ModificationTime`. The editor binds by **name**, never by id.
- `FileDB/Reader/*` and `FileDB/Writer/*` implement **FileDB v1 only**: 2-byte
  tags, 7-bit lengths, unpadded payloads, and a footer that is a single `u32`
  offset (`TagsSectionReader.FindTagsSection` reads the last 4 bytes). The
  shipped `file.db` is **v3** (`08 00 00 00 FD FF FF FF`, two `u32` offsets, an
  8-byte node count, 8-byte padded payloads). The library cannot open it; the
  editor therefore uses its own v1/v2/v3 walk for the index and
  `AnnoMods.BBDom` for island documents.
- `FileMapContentsState` stores none of the record attributes (`// TODO`), so the
  library reads the tree but cannot resolve a file to an archive and offset.

**One rule the audit forced into the implementation**

`ResidentBufferIndex` is also omitted when it is 0, so **residency must be read
from `Flags & 4`, and an absent index means buffer 0**. The shipped file has
5,278 memory-resident records but only 3,412 carry the index; the other 1,866 are
the `.cfg` files in resident buffer 0 (the 41 MB `<Config>` blob). Reading them
as archive entries would have produced wrong bytes at a plausible offset.

### 14.4 Verification command

```
tools\RdaConsole\bin\x64\Debug\net10.0\RdaConsole.exe gameindex "<game folder>" [path...]
```

prints the document version, record counts, `ArchiveFiles` order, the checksum
result and the resolved record for each path — the same numbers as the table
above.

---

## 15. The boot function, decompiled (call-site evidence)

`0x1400e0db0` — named `boot_load_filedb_and_config` in the Ghidra projects
`annore\ghproj` / `ghproj_ro`; `0x1400e0e29` is the call site of `CFileTree_Load` (`0x1400e0e18` is the string build)
inside it — is the function that reads the data layer. Its decompiled body, in
source order:

```c
cVar5 = CFileTree_Load(...);                                  // 0x1400e0e29
if (cVar5 == '\0') { return 0; }                              // index failure aborts boot

LoadFileWithHash(..., &UNK_1450551c8, ..., 1);                // 0x1400e0e99
LoadXmlByPath(..., &UNK_1450510f0);                           // 0x1400e0ec0
LoadXmlByPath(..., &UNK_145055280);                           // 0x1400e0ee7
LoadXmlByPath(..., &UNK_145055220);                           // 0x1400e0f0e
FUN_140052fe0(..., &UNK_1450552e0);                           // 0x1400e0f35
```

The literals were resolved by reading the UTF-16 strings at those addresses:

| Address | Literal | Read by |
|---|---|---|
| `0x1450551c8` | `maindata/checksum.db` | `LoadFileWithHash` |
| `0x1450510f0` | `data/config/export/main/asset/assets.xml` | `LoadXmlByPath` |
| `0x145055280` | `data/config/export/main/asset/properties.xml` | `LoadXmlByPath` |
| `0x145055220` | `data/config/export/main/asset/templates.xml` | `LoadXmlByPath` |
| `0x1450552e0` | `maindata/benchmark.rda` | `FUN_140052fe0` |

So the order is **not** inferred from dependency any more — it is the call order
in the binary:

```
file.db  ->  checksum.db  ->  assets.xml  ->  properties.xml  ->  templates.xml  ->  benchmark.rda
```

`CFileTree_Load` (`0x14007d2a0`) itself:

```c
FUN_140079700(...);            // open / exists
CFileIO_LoadAndHash(...);      // loads the file and computes its MD5 while reading
FileDb_ParseFooter(...);       // 0x140099120
CFileTree_ReadSections(...);   // 0x14007db50
```

`CFileIO_LoadAndHash` (`0x14009c4b0`) is commented in the project as
"Loads a file (14009deb0) and computes its MD5." That is the missing link between
the two files: the engine hashes `file.db` **as it loads it**, which is why
`checksum.db` can be verified immediately afterwards by `LoadFileWithHash`.

### What this settles

- `file.db` is first, and its failure stops the boot (`return 0`).
- `checksum.db` is second, and it is read by a generic load-and-verify helper,
  not through the file tree.
- `assets.xml` → `properties.xml` → `templates.xml` is the **call order**, not a
  guess from `properties.xml` naming `camera.xml`.
- `benchmark.rda` is read after the three config documents.

### What is still open

- What `LoadFileWithHash` does with the digest (compare, log, or both) — the
  function is decompiled but its comparison branch is not yet read.
- Everything after `0x1400e0f35`: `enginesettings`, `ambientsettings`,
  `material_sets`, `prop_sets`, `camera.xml` are each referenced by an exe
  literal, but they are read from other functions that have not been traced.
- The full auto-analysis of `annore\ghproj` reached its 6-hour timeout without
  completing (section 11: 272,473 functions, 67,511 strings, 37,889,831
  instructions saved; the x86 Constant Reference Analyzer was still running).

---

## 16. Our code, mapped one-to-one onto the decompiled flow

The editor does not have its own idea of the boot; every step has a named
counterpart in the binary.

| Engine (decompiled) | Address | Editor |
|---|---|---|
| `boot_load_filedb_and_config` (call site `0x1400e0e29`) | `0x1400e0db0` | `GameBootSequence.Run` |
| `CFileTree_Load` | `0x14007d2a0` | `GameFileDatabase.Open` |
| `CFileIO_LoadAndHash` | `0x14009c4b0` | `GameFileDatabase.HashOf`, called **before** the parse |
| `FileDb_ParseFooter` | `0x140099120` | `GameFileDatabase.Parse` — version + both dictionaries |
| `CFileTree_ReadSections` | `0x14007db50` | `GameFileDatabase.Parse` — the `ArchiveMap` tree walk |
| `LoadFileWithHash("maindata/checksum.db")` | `0x1400e0450` | `GameFileChecksum.Verify`, fed the MD5 from the open |
| `LoadXmlByPath(assets.xml)` | `0x1400e01a0` | `GameBootSequence` step `Assets` |
| `LoadXmlByPath(properties.xml)` | `0x1400e01a0` | `GameBootSequence` step `Properties` |
| `LoadXmlByPath(templates.xml)` | `0x1400e01a0` | `GameBootSequence` step `Templates` |
| `CArchive_Mount` | `0x14007f5f0` | `RdaFileSystem.FromFileDatabase` (ArchiveFiles order) |
| `CFileIO_OpenNode` / `VFS_Open` | `0x14007c870` | `RdaFileSystemReader.Open` / `Read` |

The order inside `GameFileDatabase.Open` is the engine's order, not a convenient
one:

```csharp
string md5 = HashOf(source);          // CFileIO_LoadAndHash
GameFileDatabase database = Parse(...); // FileDb_ParseFooter, then CFileTree_ReadSections
database.Md5Hex = md5;
```

Measured with `RdaConsole gameindex`: `md5(file.db) = 4e72cc883480ea26b719089537dd6981`
and `checksum.db Verified`, with **one** pass over the 589 MB file instead of the
previous two (the checksum used to re-read it).
