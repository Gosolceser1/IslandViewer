# Mod loader cross-check — native file reading (2026-11-07)

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Source read (not added to the project): `magicalcookie/anno1800-mod-loader`, branch `develop`, last
push 2023-08-04 — `libs/anno-api/src/random_game_functions.cc` (byte signatures per game update) and
`libs/anno-api/include/anno/rdsdk/file.h` (`IFileInterface` / `CFile`). Applied to our exe read-only
with `tools/annore/modloader_sigs.py` (project `ghproj_power`). The loader is a lead; every row below
was re-derived from our exe.

## Signatures applied to the current exe

| loader name | signature | our exe | status |
|---|---|---|---|
| `READ_FILE_FROM_CONTAINER` | prologue `48 89 5C 24 08 4C 89 44 24 18 … 48 81 EC E0 04 00 00` | **`0x14007f870`** (298 instr) | CONFIRMED: exact prologue, and the GU13 call-site signature calls the same address |
| `READ_INT64_FROM_XML_NODE` | GU15 / GU14 call sites | **`0x140090ab0`** | both signatures agree |
| `TOOL_ONE_DATA_HELPER_RELOAD_DATA` | GU13 prologue | `0x1415f8cb0` | single match |
| `FILE_GET_FILE_SIZE` | GU13 call site | `0x14007f5f0` (2 hits; this one is next to the reader) | likely, not proven |
| `READ_GAME_FILE` | call site `E8 … 48 83 F8 30` | `0x140074c90` | single match |
| `SOME_GLOBAL_STRUCT_TOOL_ONE_HELPER_MAYBE` | GU13 | `0x1462bc268` | single match |
| `SOME_GLOBAL_STRUCTURE_ARCHIVE` | GU12 / GU13 / GU15 | **no match** (object size changed again) | recovered below |

## The archive read path, from our exe

`FUN_14007f290(param_1, CFile* f)` (81 instructions, recovered and decompiled):

```c
archive = *(0x1462bc1b8);                              // the global archive object
path    = f->vtbl[1](f);                               // IFileInterface::GetFilePath
if (path->size != 0 && (f+0x4c & 1) && f+0x58 == 0 && (f+0x48 & 0x1000000) == 0)
    if (FUN_14007f870(archive, path, f + 0x60, f + 0x68, 0)) {   // ReadFileFromContainer
        if (archive+0x10a) log("READ (R): '" + path + "'\r\n");  // strings 0x1450505b0 / 0x145050588
        return 1;
    }
return 0;
```

- **Archive global: `[0x1462bc1b8]`** (the loader's `SOME_GLOBAL_STRUCTURE_ARCHIVE`).
- **`CFile` in this build:** data pointer at **`+0x60`**, size at **`+0x68`** (the read writes there);
  OS handle `+0x58`, flags `+0x48` (bit `0x1000000`) and `+0x4c` (bit 0). The loader's `file.h`
  places the buffer at `+0x80` — **outdated** for this build; `+0x48` and `+0x58` agree.
- The archive is read only when no OS handle is open (`+0x58 == 0`) — consistent with loose files
  overriding the archives (mod loader, `PreferLocalFiles`). INFERRED from the conditions.
- **File-access trace:** with `archive+0x10a` set the engine logs `READ (R): '<path>'` for every
  archive read. **Its switch is found:** the archive constructor `FUN_14007c8d0` (84 instr) does
  `*(bool*)(this + 0x10a) = (_DAT_1462bc1b0 != 0)`, and when `this` is the main archive
  (`param_2 == 0`) it registers itself with that object (`FUN_140078a30(g, 2, this, 0, -1, 0)`).
  `[0x1462bc1b0]` is a debug resource tracker: every reference (`refs`, 10 outside `.pdata`) is an
  "if it exists, register object type N" site (`0x14006c137` type 1, `0x14007c9c0` type 2,
  `0x141c436b2` type 3, `0x141e7f34d`, `0x140078215`, `0x1400e5d14`), and the only direct write,
  `0x141f7749c MOV [0x1462bc1b0],RSI`, is the shutdown that destroys it (`call [vtbl]` with 1) and
  clears it. No creator exists in the static code -> **INFERRED: a developer-build tracker whose
  creation is compiled out of the retail exe, so the trace is always off.** `live_state.py` now prints
  `file_trace` (tracker pointer and the archive's `+0x10a`) to confirm this on a running game.
  The global archive itself is created at `0x141f76d97` (`_DAT_1462bc1b8 = FUN_14007c8d0(HeapAllocate(600), 0)`,
  600 bytes).

## What this gives the native-reader work

1. `0x14007f870` is the engine's archive read entry point: the place to compare our RDA reader's
   lookup, block flags and decompression against.
2. `0x140090ab0` is the engine's XML int64 reader (value parsing rules for config XML).
3. The trace flag, once its writer is found, would list every file the game opens for an island.

## Archive reader vs ours — compared (2026-11-07)

`FUN_14007f870` (298 instructions, recovered and decompiled):

```c
entry = FUN_140080f30(path);             // one entry per path from the archive map
// entry: +0x00 archive index, +0x10 data offset, +0x18 size, +0x28 flags, +0x30 resident data
if (*size != 0 && *size != entry.size) return 0;     // caller-supplied size must match
if (entry.flags & 4) { use entry+0x30 (already in memory) ... }
archive = *(*(global + 0x70) + entry.index * 8);     // archives by index
... read + decode via the archive object (FUN_140075830 / FUN_140077110)
// no entry: FUN_14007e480 opens the path another way and retries FUN_14007f870
```

| question | engine | ours (`RdaFileSystem.FromFileDatabase`) | verdict |
|---|---|---|---|
| where a path lives | one map entry per path, archive index inside it | the record of `maindata\file.db` | same table: the engine requires `file.db` to match the archives (an edited `.rda` without a regenerated `file.db` crashes the game, per the RDAExplorer/FileDBGenerator docs) |
| duplicated paths | map keeps one | sorted array, first match | **moot: 442,067 live records, 442,067 distinct paths, 0 duplicates** (`RdaConsole gameindex`, new check); overrides are already resolved as 606,849 *deleted* records |
| archive order | `[archive+0x70][index]` | `ArchiveFiles` order, 38 archives `data0.rda` .. `ru_ru0.rda` | same order |
| resident data | entry flag bit 4 -> `+0x30` buffer | file.db resident records (5,278 in 4 buffers) | same concept; byte-level decode not compared yet |

### Block decode — compared

`FUN_140077110(archive, _, offset, packedSize, size, flags, out)` branches on the entry flags:

| bit | engine | ours |
|---|---|---|
| `8` deleted | return 0 | `IsDeleted` -> skipped (`RdaFileSystem.Merge`, `RdaMemberReader`) |
| `4` resident | `memcpy` from `archive[0x7e] + offset` | `RdaBlockFlags.MemoryResident` resident buffers |
| `1` compressed | `FUN_1400935e0`: requires zlib header `78 01`, inflates with 1 MiB input chunks (`0x100000`), output callback `FUN_140093a90` (bounds-checked memcpy); decrypts on the way when bit 2 is set (input callback `0x140093a00` = `JMP 0x146855a60` into `.text1`, not read) | `RdaStoredBytes.Decode`: decrypt the stored bytes, then `ZLibStream` over the whole block, exact-size check |
| `2` encrypted, stored | `FUN_14006ba80`: `srand(0x71C71C71)`, XOR each u16 (`size >> 1` words) with `rand()`; `srand` `0x1443f7ad8` / `rand` `0x1443f7aac` = `state*0x343FD + 0x269EC3`, `(state >> 16) & 0x7FFF`, thread-local state | `RdaKeyStream.Apply`: same seed, multiplier, increment, shift and mask; `length / 2` words, odd last byte untouched; restarts from the seed per call — **identical** |

What the shipped data actually uses (live `file.db` records, `RdaConsole gameindex`):
441,372 stored (flags none), 695 compressed, **0 encrypted in any combination**. So the one
unreadable piece (whether the compressed+encrypted path restarts the key per 1 MiB chunk) cannot
affect any shipped file. Chunked vs single-pass zlib inflate yields the same bytes; the largest
compressed file, `data/dlc12/sessions/islands/pool/colony01/colony01_c_01/colony01_c_01.a7m|rd3d.data`
(19,622,197 B packed), decodes in every island run.

**Verdict: the archive read path (lookup, override, order, resident, stored, compressed, the XOR key
stream) matches the engine for every record the game ships.**
