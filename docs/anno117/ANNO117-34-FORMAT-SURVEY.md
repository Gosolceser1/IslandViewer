# Anno 117 — shipped format survey

Game: 117        Topic: data
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -
Read-only survey of the installed Anno 117 build. Nothing in this document is a plan; it records
what the shipped files contain and where each number came from. The reader is **not** changed:
`GameFileDatabase` still throws on `file_h.db`, and every tool reports that instead of returning an
empty index.

Install: `C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana`, measured 2026-11-07.

## 1. What the install contains

`maindata` holds 45 files: 42 `.rda` (200,371,251,318 B = 186.61 GiB), the index, and two checksum
files.

| file | bytes | note |
|---|---:|---|
| `file_h.db` | 148,229,944 | the index — **there is no `file.db`** |
| `checksum_h.db` | 32 | ASCII hex, same formula as Anno 1800 |
| `ifo_checksum.db` | 10 | ASCII decimal `3368597954`; **UNKNOWN** what it covers |

The 42 archives are named by content role, not by number:

| family | n | examples |
|---|---:|---|
| graphics | 6 | `graphics_roman`, `graphics_celtic`, `graphics_library`, `graphics_portrait`, `graphics_skins`, `graphics_roman_celtic` |
| dlc | 10 | `dlc01_graphics`, `dlc03_provinces_02`, `cdlc01_graphics` … |
| engine/media | 4 | `shaders`, `ui`, `video`, `sound` |
| patch | 8 | `zz_patchfiles_150` … `zz_patchfiles_300` |
| provinces | 2 | `provinces_roman`, `provinces_celtic` |
| config | 5 | `config`, `shared_configs`, `script`, `infotips`, `file_browse_patterns` |
| locale | 4 | `de_de0`, `en_us0`, `fr_fr0`, `zh_cn0` (1800 ships `ru_ru0` instead) |

There is no `data0.rda`, so `GameInstallEvidence`'s `^data0\.rda$` cannot confirm a 117 install.
`config.rda` is the archive `file_h.db` names first and is the confirming archive used by
`tools/gameroot.py`.

`Bin\Win64\Anno117.exe` is 396,163,064 B. Its `VS_VERSIONINFO` carries `InternalName` /
`OriginalFilename` = `Anno8.exe` and `ProductName` = `Anno 117: Pax Romana`; there is no
`FileVersion` string.

## 2. The container is shared

All 42 archives start with `"Resource File V2.2"` and use the same 792-byte header, 32-byte block
descriptor and 560-byte directory entry as Anno 1800. Every invariant `RdaDirectory` checks holds:

| check | result |
|---|---|
| magic | 42/42 `Resource File V2.2`, first 64 B byte-identical to 1800 `data0.rda` |
| first descriptor at `+0x310` (784) | 42/42; in 8 archives it reads exactly 792 |
| `uncompressed == entryCount × 560` | 24,023/24,023 blocks |
| block chain `next` ends at file length | 42/42 |
| block flags | `0` ×776, `8` ×23,247 (each a one-entry tombstone) |

So `RdaDirectory`, `RdaMemberReader`, `RdaFileSystem.Merge` and `RdaConsole info/read` work on 117
unchanged. Measured: `RdaConsole info` opens all 42, `read` returns
`data/base/config/engine/ambientsettings/amb_celtic_01.xml` verbatim, and 117 keeps 1800's
pseudo-XML (`</>` short close) and ambient element names.

## 3. The index is a different schema

`file_h.db` is FileDB v3 — same footer (`08 00 00 00 FD FF FF FF`), same chunk framing, same
8-byte alignment, same name-bound dictionaries. What changed:

| | Anno 1800 `file.db` | Anno 117 `file_h.db` |
|---|---|---|
| size | 589,185,296 | 148,229,944 |
| tag ids | `FileTree=3, PathMap=4, FileMap=5` | **`FileMap=3, FileTree=4, PathMap=5`** |
| attributes | 11 | **8** (no `ResidentBufferIndex`, `Size`, `Buffer`) |
| attribute ids | `Flags=8003`, `Position=8004` | **`Position=8003`, `CompressedSize=8004`** … |
| tree | `ArchiveMap > FileTree > PathMap* > FileMap` | **`ArchiveMap > FileMap` flat** |
| per-record key | `0x8000` = leaf name (UTF-16) | `0x8000` = **8-byte FNV-1a64 of the path** |
| records | 1,048,916 (436,789 live) | 452,477 (429,641 live, 22,836 deleted) |
| archives | 38 | 42 |

**Ids are document-local, never a fixed enum.** In 117 the first record emits `FileName,
ArchiveFileIndex, Position, CompressedSize, UncompressedSize, ModificationTime` and those get ids
1–6 in that order; `Flags` first appears later and gets 7. In 1800 the first record emits
`FileName, ArchiveFileIndex, Flags` and gets 1,2,3. `0x8003` therefore means `Flags` in 1800 and
`Position` in 117. **Bind by name.**

### The 8-byte key is FNV-1a 64

Proven on the first record of `file_h.db`:

```
path  data/dlc03/provinces/egypt/islands/pool/egypt_island_quadrant_01_x0_y1/.../tintmaps/1/8x13.dds
key   f6 57 d5 90 40 47 af 1d            (8 bytes, little-endian)
fnv1a64(utf8(path)) = 1daf474090d557f6   -> matches the key
fnv1a64(utf16(path)) = 5acb1628298d291a  -> no
fnv1  64(utf8(path)) = 29397ea9be97063c  -> no
```

An independent pass reproduced it on 5,000/5,000 sampled records. All 452,477 shipped paths are
lowercase, so the hash's case sensitivity is untestable here.

### Entry count is plausible

- 42 `ArchiveFiles` entries == 42 `.rda` on disk, none missing, none extra.
- For all 42 archives `max(Position + CompressedSize) ≤ file size`: 0 violations.
- Path roots: `data/` 405,904, `shared/` 46,110, `filebrowsercache/` 463.
- `Flags`: `8` ×22,836 (deleted), `1` ×341 (compressed), `4` ×0 (resident).

## 4. The checksum is the same formula

```
checksum_h.db        = 7d64bdc36396306b25a8149c6e61a2da
md5(file_h.db)       = 1166739437647760a2cfba312cbc1693
md5(md5hex + "\r\n" + "5443083368c9be33b50e3fdb3a8fa287") = 7d64bdc36396306b25a8149c6e61a2da
```

The salt is the **same 32-character literal** as Anno 1800, at `Anno117.exe:0x54A3690`, 130 bytes
before the wide `maindata/checksum_h.db` string (`0x54A3780`; an earlier pass read `0x54A3792`, which
is 18 bytes into the string — corrected in [07-EXECUTABLE.md](ANNO117-07-EXECUTABLE.md) §6.3); wide
`maindata/file_h.db` sits at `0x54A3738`. `Anno117.exe` contains **0** occurrences of bare wide
`file.db` or `maindata/file.db`,
so `_h` is the engine's naming, not a launcher rename.

## 5. `mods/` is not game data

`mods/` holds 138,367 files / 5,117,452,683 B and accounts for the whole 33× file-count difference
against 1800. Only `mods/.ubi` (8 files) is shipped by Ubisoft; the rest is a user workspace,
including a 122,378-file Asset-Splitter export that contains 117's `assets.xml` split per asset —
useful for format work, but not an install input. The engine does scan `<game>\mods` at startup
(`rdsdk::CModArchive::Init`, `mod-loader.log`), and every folder there is dash-prefixed, which is
why the log reports `Enabled mods: 0`.

## 6. The 117 index read — implemented

Three bounded changes, all inside `GameFileDatabase`, now landed (2026-11-07) and verified:

1. index and checksum names from the profile (`file_h.db`, `checksum_h.db`) — **proven**;
2. every attribute except `FileName` and `LastArchiveFile` optional, and an empty `ResidentBuffers`
   (`id 7 + END`) accepted — **proven** (8 attributes; `Flags` absent in 429,300 records,
   `ArchiveFileIndex` in 1,389);
3. `FileMap` accepted directly under `ArchiveMap`, with the path from `FileName` only and the
   `0x8000` payload treated as an opaque key — **proven** by walking all 452,477 records.

Result: `file_h.db v3 live=429,641 deleted=22,836 resident=0 buffers=0 archives=42`, while Anno 1800
still reports `file.db v3 live=442,067 deleted=606,849 resident=5,278 buffers=4 archives=38`.
The checksum verifies (`checksum_h.db`, same salt), and a member reads end-to-end through the index:
`data/base/config/engine/ambientsettings/amb_celtic_01.xml` → archive 3, offset 351,496, 3,706 B.
Details and the test matrix: [READER-PLAN.md](ANNO117-33-READER-PLAN.md).

### The trap the guard closes

With only (1) and (2), the walk sends every 117 record to `State.Skipped` and returns **42 archives,
a correct `LastArchiveFile`, and 0 files — with no exception**. The reader now throws on
`files.Count == 0` instead, and the negative unit test builds exactly that document.

## 7. What is not established

| question | status |
|---|---|
| `ifo_checksum.db` (`3368597954`) | UNKNOWN — no counterpart in the 1800 reader |
| why `file_h.db` is 4× smaller while the install is 2× larger | UNKNOWN |
| 117's island documents (`.a7m`, `rd3d.data`, `gamedata.data`) | not examined |
| 117's `assets.xml` / template schemas | not examined |
| the 117 engine's own parser (`rdgc::CGameClient::InitRDAFileSystem`) | not decompiled |
| whether `RdaFileSystem`'s case-insensitive path rule holds on 117 | INFERRED shared; 117 paths are all lowercase |
| `Anno117.exe` addresses for the render path | not recovered; `tools/annore/live_read.py` refuses 117 |

## 8. Evidence index

| claim | source |
|---|---|
| 42 `.rda`, sizes, names, `mods/` counts | `Get-ChildItem` of `maindata` and `mods`; RdaConsole `info` |
| container invariants | block walk of 42 files, 24,023 descriptors, 489,576 entries |
| index schema and record shape | full walk of `file_h.db` (452,477 records) with a port of `GameFileDatabase.Parse` |
| FNV-1a64 key | first-record recomputation above + 5,000 sampled records |
| checksum formula and salt | `md5` recomputation and a byte scan of `Anno117.exe` |
| exe identity | PE header parse (`tools/annore/pe_inspect.py`) |
| `file_h.db` names in the engine | wide-string scan of `Anno117.exe` (`maindata/file_h.db`, `maindata/checksum_h.db`) |
