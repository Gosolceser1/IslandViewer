# Anno 117 — the shipped file formats

Game: 117        Topic: data
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -
The census: every extension the install ships, how many files, how many bytes, which archive
carries it, what the first bytes are, and what class of content it is. Nothing here is a plan and
nothing is changed; the reader still refuses 117.

Install: `C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana`, measured 2026-11-07.
Companion machine-readable file: [`formats-117.csv`](data/formats-117.csv) (one row per extension).

Deep dives that belong to other documents are marked and only counted here: `.fxo`/`.fx`/`.fxh`
→ [06-SHADERS.md](ANNO117-06-SHADERS.md); `.a7m` `.a7minfo` `.a7me` `.a7t` `.a7te` `.a7tinfo` `.ctt` `.tmc`
`gamedata.data` `rd3d.data` → [04-ISLANDS.md](ANNO117-04-ISLANDS.md); config schemas → [05-CONFIG.md](ANNO117-05-CONFIG.md).

## 0. What was measured, and how

Two shipped sources, both read `rb`/`mmap.ACCESS_READ`, nothing extracted to disk:

| source | what it gives | size |
|---|---|---|
| `maindata\file_h.db` (FileDB v3) | the live file set: path, archive index, position, compressed and uncompressed size, flags | 148,229,944 B, 452,477 records (429,641 live) |
| the 42 `maindata\*.rda` (RDA V2.2) | where each member physically is, its block flags, and its bytes | 200,371,251,318 B, 489,576 entries |

Scratch tools live in `%TEMP%\opencode\anno117\formats\` (`census.py`, `detail.py`,
`reconcile.py`, `compare1800.py`, `modal_headers.py`, `build_csv.py`) and are **not** committed.

Sample sizes, stated once and used everywhere below:

- **counts and bytes**: all 452,477 index records and all 489,576 container entries. No sampling.
- **magic**: the **first 4 bytes of every live file** (429,641 reads, decompressed where a block is
  compressed) to measure agreement across the whole population, plus a **32-byte head** read from
  one representative member per extension (the modal one). The CSV's `notes` column gives the
  agreement count (`first 4 B <hex> on n/N files`) and the path the head came from.
- **nested members** (`.data`, `.a7s`): the outer `.a7m`/`.a7t`/`.a8s` is itself an RDA V2.2
  container, so the inner member was read by parsing it — 341 `.data` and 12 `.a7s` members, no
  sampling.
- **pseudo-XML**: all 37,321 text/XML members of the 20 text extensions, no sampling.

The extractor was validated against the editor's own reader: `RdaConsole read` on 5 entries
(`.txt`, `.dds`, `.tmc`, `.xml`, `.a7m`) returned byte-identical output to the scratch reader, with
lengths equal to the index's `UncompressedSize` (`105,935` / `2,097,332` / `11,585,064` / `3,294` /
`2,029,183`).

## 1. The census at a glance

**51 extensions, 429,641 live files, 173,867,010,399 B (161.9 GiB).** That is the total the
index's own `UncompressedSize` sums to, and it is 86.8 % of the 200.37 GB of archive payload
(the rest is directory blocks, deleted members, and members the index no longer lists).

By class:

| class | extensions | files | bytes | share |
|---|---:|---:|---:|---:|
| image | 4 | 126,037 | 109,694,231,119 | 63.09 % |
| video | 1 | 155 | 22,147,452,188 | 12.74 % |
| shader | 5 | 34,926 | 14,316,086,779 | 8.23 % |
| mesh | 3 | 105,754 | 13,593,160,959 | 7.82 % |
| terrain/island | 1 | 341 | 6,589,335,272 | 3.79 % |
| audio | 2 | 69,063 | 2,605,895,750 | 1.50 % |
| terrain | 1 | 50,548 | 2,252,333,799 | 1.30 % |
| config/text | 9 | 34,454 | 1,699,823,421 | 0.98 % |
| container | 3 | 199 | 650,438,675 | 0.37 % |
| unknown | 2 | 4,826 | 123,799,108 | 0.07 % |
| font | 3 | 37 | 89,559,878 | 0.05 % |
| text | 4 | 25 | 50,405,564 | 0.03 % |
| script | 3 | 2,543 | 22,088,203 | 0.01 % |
| cache + unknown | 1 | 464 | 15,204,664 | 0.01 % |
| image/animation | 1 | 36 | 14,166,370 | 0.01 % |
| database | 2 | 2 | 2,448,618 | 0.00 % |
| island metadata | 2 | 196 | 573,144 | 0.00 % |
| config | 4 | 35 | 6,888 | 0.00 % |

Six extensions carry 95.4 % of the bytes: `.dds`, `.bk2`, `.fxo`, `.rdm`, `.data`, `.tmc`.

## 2. How the counts were cross-checked

`tools\FileDbDiff\format_audit.py --profile 117` **reads `file_h.db`**, i.e. its numbers come from
the index, not from the archives. An independent index walk written for this survey (different
code, same file) reproduces it exactly:

| | format_audit.py | this survey |
|---|---:|---:|
| extensions | 51 | 51 |
| live files | 429,641 | 429,641 |
| bytes | 173,867,010,399 | 173,867,010,399 |

Because both are the index, the *independent* check is the container walk. The 42 archives hold
**24,023 blocks** and **489,576 entries** (block flags: `0` ×776, `8` ×23,247 — every `8` block is
a one-entry tombstone). Reconciling index against container, path by path:

| invariant | result |
|---|---|
| live index paths found in a container | 429,288 / 429,641 |
| … of those, container `Position` equals the index `Position` | 429,287 — the 429,288th is the record with no `Position` at all (defect 2 below) |
| live index paths with no container entry | 353 — **all nested** (`|` in the path): 341 `.data` + 12 `.a7s` |
| container paths not named by a live index record | 22,836 — **exactly the 22,836 tombstone (`Flags = 8`) paths**, no more, no less |
| tombstone paths with no container entry | 0 |
| container paths carried by more than one archive | 33,875 |
| live paths carried by more than one archive | 31,984 |

So the index's path set and the container's path set are the same set, partitioned into
429,641 live + 22,836 deleted, with 353 nested members that only exist inside a bundle. That is the
strongest statement available without decoding every member, and it means the census below is not
"what the index claims" — it is what the archives hold.

### Two index defects worth knowing

1. **1,389 live records omit `ArchiveFileIndex`** (and carry no `Flags`). Their attribute set is
   `FileName, Position, CompressedSize, UncompressedSize, ModificationTime` — the same as a normal
   record minus the archive. All 1,389 resolve to a container entry whose `Position` equals theirs,
   so the omission is a writer quirk, not damage. A reader that requires `ArchiveFileIndex` drops
   1,389 real files (0.32 %): 305 `.dds`, 292 `.bfg`, 277 `.cfg`, 273 `.ifo`, 238 `.rdm`, 4 `.fc`.
2. **One live record has no `Position`, no sizes and no archive**: 
   `data/dlc01/provinces/roman/islands/pool/roman_dlc01_island_medium_01/_gamedata/roman_dlc01_island_medium_01/activemapimage.png`.
   It is the single `.png` whose first 4 bytes are empty in the population histogram (§4). Treat its
   size as unknown, not as 0.

### Nothing in the 42 archives is compressed or encrypted

Block flags across all 24,023 blocks are only `0` (776) and `8` (23,247). No block sets
`Compressed = 1`, `Encrypted = 2` or `MemoryResident = 4`. The 341 index records with `Flags = 1`
are the **nested** island members — 196 `|gamedata.data` (145 in `.a7m`, 51 in `.a7t`) and 145
`|rd3d.data` — because the compression lives in the *inner* RDA, which is a different container
(see §5). The engine stores 200.37 GB of outer archive payload raw.

## 3. Top 20

By bytes:

| # | ext | bytes | class |
|---:|---|---:|---|
| 1 | `.dds` | 109,353,406,312 | image |
| 2 | `.bk2` | 22,147,452,188 | video |
| 3 | `.fxo` | 14,311,498,432 | shader |
| 4 | `.rdm` | 9,213,394,023 | mesh |
| 5 | `.data` | 6,589,335,272 | terrain/island |
| 6 | `.tmc` | 4,179,607,192 | mesh |
| 7 | `.wem` | 2,483,523,836 | audio |
| 8 | `.ctt` | 2,252,333,799 | terrain |
| 9 | `.cfg` | 706,038,675 | config/text |
| 10 | `.a7m` | 522,044,942 | container |
| 11 | `.xml` | 356,455,928 | config/text |
| 12 | `.json` | 230,925,691 | config/text |
| 13 | `.ifo` | 208,548,344 | config/text |
| 14 | `.bfg` | 200,159,744 | mesh |
| 15 | `.png` | 147,144,900 | image |
| 16 | `.exr` | 135,448,854 | image |
| 17 | `.(none)` | 123,786,388 | unknown |
| 18 | `.bnk` | 122,371,914 | audio |
| 19 | `.rdp` | 110,667,342 | config/text |
| 20 | `.a7t` | 110,495,645 | container |

By file count:

| # | ext | files | class |
|---:|---|---:|---|
| 1 | `.dds` | 125,561 | image |
| 2 | `.wem` | 69,044 | audio |
| 3 | `.rdm` | 52,488 | mesh |
| 4 | `.ctt` | 50,548 | terrain |
| 5 | `.fxo` | 34,619 | shader |
| 6 | `.tmc` | 33,802 | mesh |
| 7 | `.bfg` | 19,464 | mesh |
| 8 | `.cfg` | 19,439 | config/text |
| 9 | `.ifo` | 12,764 | config/text |
| 10 | `.(none)` | 4,824 | unknown |
| 11 | `.lua` | 2,530 | script |
| 12 | `.fc` | 1,291 | config/text |
| 13 | `.dat` | 464 | cache + unknown |
| 14 | `.png` | 435 | image |
| 15 | `.rdp` | 417 | config/text |
| 16 | `.data` | 341 | terrain/island |
| 17 | `.xml` | 288 | config/text |
| 18 | `.bk2` | 155 | video |
| 19 | `.fxh` | 154 | shader |
| 20 | `.a7m` | 145 | container |

## 4. Every extension

`arch` = number of archives carrying it (the CSV lists their names; `0` means the extension only
ever exists nested inside another member, see §5). Magic is the first 8 bytes of the modal member;
the full 32-byte head and the agreement count are in the CSV.

| ext | files | bytes | arch | magic (8 B) | class |
|---|---:|---:|---:|---|---|
| `.(none)` | 4,824 | 123,786,388 | 8 | `50 48 58 57 49 1c 07 01` `PHXWI...` | unknown |
| `.a7m` | 145 | 522,044,942 | 10 | `52 65 73 6f 75 72 63 65` `Resource` | container |
| `.a7me` | 89 | 92,365 | 3 | `3c 41 6e 6e 6f 45 64 69` `<AnnoEdi` | config/text |
| `.a7minfo` | 145 | 312,568 | 10 | `08 00 00 00 01 80 00 00` | island metadata |
| `.a7s` | 12 | 17,888,608 | 0 | `78 da ed 7d 09 94 65 c7` `x..}..e.` | script |
| `.a7t` | 51 | 110,495,645 | 6 | `52 65 73 6f 75 72 63 65` `Resource` | container |
| `.a7te` | 50 | 1,793,964 | 4 | `3c 41 6e 6e 6f 45 64 69` `<AnnoEdi` | config/text |
| `.a7tinfo` | 51 | 260,576 | 6 | `00 00 00 00 02 00 00 00` | island metadata |
| `.a8s` | 3 | 17,898,088 | 1 | `52 65 73 6f 75 72 63 65` `Resource` | container |
| `.ani` | 36 | 14,166,370 | 3 | `52 49 46 46 9e 31 03 00` `RIFF....` | image/animation |
| `.bat` | 1 | 2,853 | 1 | `40 65 63 68 6f 20 6f 66` `@echo of` | script |
| `.bfg` | 19,464 | 200,159,744 | 22 | `00 00 00 00 02 00 00 00` | mesh |
| `.bin` | 1 | 2,394,704 | 1 | `04 00 00 00 01 80 00 00` | database |
| `.bk2` | 155 | 22,147,452,188 | 3 | `4b 42 32 6e c0 50 ed 02` `KB2n....` | video |
| `.bnk` | 19 | 122,371,914 | 9 | `42 4b 48 44 2c 00 00 00` `BKHD,...` | audio |
| `.cfg` | 19,439 | 706,038,675 | 22 | `3c 43 6f 6e 66 69 67 3e` `<Config>` | config/text |
| `.checksum` | 4 | 128 | 1 | `32 35 37 38 33 37 65 66` `257837ef` | config |
| `.clip` | 2 | 12,720 | 1 | `00 00 00 00 02 00 00 00` | unknown |
| `.ctt` | 50,548 | 2,252,333,799 | 10 | `5f 43 54 54 60 b9 05 00` `_CTT`... | terrain |
| `.dat` | 464 | 15,204,664 | 2 | `00 00 00 00 02 00 00 00` | cache + unknown |
| `.data` | 341 | 6,589,335,272 | 0 | `04 00 00 00 01 80 00 00` | terrain/island |
| `.db` | 1 | 53,914 | 1 | `fd 02 00 00 d8 24 8b 0f` | database |
| `.dds` | 125,561 | 109,353,406,312 | 27 | `44 44 53 20 7c 00 00 00` `DDS |...` | image |
| `.exr` | 27 | 135,448,854 | 2 | `76 2f 31 01 02 00 00 00` `v/1.....` | image |
| `.fc` | 1,291 | 85,282,592 | 17 | `3c 44 75 6d 6d 79 52 6f` `<DummyRo` | config/text |
| `.fx` | 119 | 2,229,761 | 1 | `0d 0a 2f 2f 20 47 6c 6f` `..// Glo` | shader |
| `.fxh` | 154 | 2,272,970 | 1 | `23 69 66 6e 64 65 66 20` `#ifndef ` | shader |
| `.fxm` | 23 | 77,284 | 1 | `6d 61 74 65 72 69 61 6c` `material` | shader |
| `.fxo` | 34,619 | 14,311,498,432 | 1 | `00 00 00 00 02 00 00 00` | shader |
| `.hdr` | 14 | 58,231,053 | 3 | `23 3f 52 41 44 49 41 4e` `#?RADIAN` | image |
| `.ifo` | 12,764 | 208,548,344 | 22 | `3c 49 6e 66 6f 3e 0d 0a` `<Info>..` | config/text |
| `.ini` | 6 | 18,520 | 1 | `7b 0d 0a 20 20 20 20 22` `{...    "` | config/text |
| `.json` | 110 | 230,925,691 | 11 | `7b 0d 0a 20 22 53 6f 75` `{.. "Sou` | config/text |
| `.lua` | 2,530 | 4,196,742 | 1 | `2d 2d 20 47 45 4e 45 52` `-- GENER` | script |
| `.md` | 1 | 55,544 | 1 | `23 23 20 41 6d 64 41 47` `## AmdAG` | text |
| `.otf` | 10 | 1,410,816 | 2 | `4f 54 54 4f 00 0c 00 80` `OTTO....` | font |
| `.p4ignore` | 1 | 22 | 1 | `74 65 78 74 73 5f 6c 6f` `texts_lo` | text |
| `.pfx` | 11 | 8,332 | 1 | `0d 0a 69 6e 70 75 74 20` `..input ` | shader |
| `.png` | 435 | 147,144,900 | 10 | `89 50 4e 47 0d 0a 1a 0a` `.PNG....` | image |
| `.portraitcam` | 29 | 6,496 | 1 | `04 00 00 00 01 80 00 00` | config |
| `.portraitcamleft` | 1 | 132 | 1 | `01 80 04 88 15 bb 3e 02` | config |
| `.portraitcamright` | 1 | 132 | 1 | `01 80 04 88 15 bb 3e 02` | config |
| `.rdm` | 52,488 | 9,213,394,023 | 22 | `52 44 4d 01 14 00 00 00` `RDM.....` | mesh |
| `.rdp` | 417 | 110,667,342 | 11 | `3c 46 72 61 6d 65 43 6f` `<FrameCo` | config/text |
| `.srt` | 1 | 6,484 | 1 | `31 0d 0a 30 30 3a 30 30` `1..00:00` | text |
| `.tmc` | 33,802 | 4,179,607,192 | 10 | `00 00 00 00 02 00 00 00` | mesh |
| `.ttc` | 5 | 24,461,806 | 1 | `74 74 63 66 00 01 00 00` `ttcf....` | font |
| `.ttf` | 22 | 63,687,256 | 1 | `00 01 00 00 00 12 01 00` | font |
| `.txt` | 22 | 50,343,514 | 10 | `45 76 65 6e 74 09 49 44` `Event.ID` | text |
| `.wem` | 69,044 | 2,483,523,836 | 10 | `52 49 46 46 37 af 00 00` `RIFF7...` | audio |
| `.xml` | 288 | 356,455,928 | 14 | `3c 4d 61 74 65 72 69 61` `<Materia` | config/text |

Notes that belong to this table:

- `.(none)` — 4,824 files, all under `data/ui/studio/generated/`, no extension, magic `PHX` + two
  letters. 11 distinct: `PHXWI` 3,180, `PHXI*` 958, `PHXE*` 270, `PHXS*` 195, `PHXC*` 74, `PHXF*` 46,
  `PHXB*` 42, `PHXT*` 40, `PHXL*` 11, `PHXV*` 7, `PHXP*` 1. **UNKNOWN — GAP.**
- `.a7s` — a zlib stream (`78 da`) inside an `.a8s`, not an RDA; 12 members named
  `header/meta/data/gamesetup.a7s` across 3 `.a8s`.
- `.bfg` — a FileDB document (same framing as `.tmc`/`.fxo`), 9,824 of 19,464 contain a `Vertices`
  block: building/footprint geometry.
- `.cfg` / `.fc` / `.a7te` / `.a7me` / `.ifo` / `.rdp` — XML text (see §6 for the `</>` split).
- `.ctt` — `_CTT` + u32 + a zlib stream starting `78 01`; 50,548 files, all direct members.
- `.dat` — two different things: 463 `filebrowsercache/*.dat` are FileDB documents listing paths
  (`{u32 0, tag 2}`, attribute `0x8000` = UTF-16 path); `data/base/config/engine/imageinfos.dat`
  (4,840,928 B) starts `e0 ca 11 7a ee 7d 8b c2 02 02 40 01 01 40 40 00` — **UNKNOWN — GAP**.
- `.db` — `animations.db`, `fd 02 00 00` (= 765) then 8-byte keys. **Partly UNKNOWN — GAP.**
- `.fxo` — a **FileDB document**, not raw DXIL: `{u32 0, tag 2}` then attribute `0x8001` holding the
  shader name (`CAMERA_JITTERED`). Deep dive: [06-SHADERS.md](ANNO117-06-SHADERS.md).
- `.rdm` — `RDM` + `0x01` + u32 `0x14`; 52,488 files, 22 archives.
- `.wem` — RIFF/WAVE; 69,043 of 69,044 start `RIFF`, one starts `PLUG` (0x504c5547).
- `.png` — 434 start `89 50 4e 47`; the 435th is the zero-size record from §2.
- `.txt` — 22 files, 18 start `Event\tID` (event tables), one is the credits index
  (`i:data/ui/credits/…`), one starts `mnz-svc-build=`.
- `.clip` — a FileDB document of float vectors in `script.rda` (benchmark camera?). **Purpose
  UNKNOWN — GAP.**
- `.portraitcamleft` / `.portraitcamright` — 132 B each, a bare attribute stream (`01 80 04 88` +
  one float), no tag wrapper.

## 5. Containers inside containers

Three extensions are RDA V2.2 containers in their own right, and they are why 353 index paths have no
container entry of their own:

| outer | files | members (name set, all files) |
|---|---:|---|
| `.a7m` | 145 | `gamedata.data` + `rd3d.data` — 145/145 |
| `.a7t` | 51 | `gamedata.data` — 51/51 |
| `.a8s` | 3 | `data.a7s` + `gamesetup.a7s` + `header.a7s` + `meta.a7s` — 3/3 |

Inner member magics, measured on all 341 `.data` and all 12 `.a7s`:

| member | count | first 32 bytes |
|---|---:|---|
| `gamedata.data` | 196 | `04 00 00 00 01 80 00 00 09/0a/08 00 00 00 …` (FileDB document; attribute `0x8001` = 8, 9 or 10) |
| `rd3d.data` | 145 | `00 00 00 00 02 00 00 00 04 00 00 00 01 80 00 00 02 00 00 00 …` (FileDB document) |
| `*.a7s` | 12 | `78 da …` (zlib) |

The inner island RDAs are compressed containers. Parsing all 199 of them: `.a7m` inner blocks are
`Compressed = 1` on 290/290, `.a7t` on 51/51 (341 compressed blocks in total — exactly the 341 index
records with `Flags = 1`), while the three `.a8s` use 12 uncompressed blocks. Example:
`celtic_island_medium_03.a7m` stores `gamedata.data` as 558,243 B for 1,229,944 B. The outer 42
archives never compress (§2).

## 6. The `</>` pseudo-XML dialect

**Rule used.** A member counts as pseudo-XML when the decoded bytes contain the exact 4-byte
sequence `</>` (close the currently open element). "Well-formed" means Python's expat
(`xml.etree.ElementTree.fromstring`) accepts the whole document. Both tests were run on **every**
member of each text extension, 37,321 files, 0 read failures.

| extension | files | use `</>` | no `</>` |
|---|---:|---:|---:|
| `.xml` | 288 | **189** | 99 |
| `.ifo` | 12,764 | **237** | 12,527 |
| `.rdp` | 417 | **417** | 0 |
| `.cfg` | 19,439 | 0 | 19,439 |
| `.fc` | 1,291 | 0 | 1,291 |
| `.a7me` | 89 | 0 | 89 |
| `.a7te` | 50 | 0 | 50 |
| `.fxm` `.pfx` `.fx` `.fxh` `.lua` `.json` `.ini` `.txt` `.md` `.srt` `.bat` `.p4ignore` `.checksum` | 2,983 | 0 | 2,983 |

For `.xml` specifically (the question asked):

- 189 / 288 (65.6 %) use `</>`;
- 98 / 288 are well-formed XML;
- 0 are both — the two sets are disjoint, so `</>` always breaks well-formedness;
- 1 is neither: `data/base/config/game/camera.xml` (8,456 B) opens with an `<!--` comment and has
  **two** root elements (`<normal>` and `<simple>`), so expat rejects it even though it uses full
  close tags.

**So the "117 keeps 1800's pseudo-XML" statement needs a qualifier**: the `</>` dialect is used by
most `.xml`, all `.rdp` and a small minority of `.ifo`, but **not at all** by `.cfg`, `.fc`,
`.a7me` or `.a7te`, which use ordinary close tags (`</Config>`, `</Name>`, …).

## 7. The Anno 1800 formats our project already reads

Counts below are **container entries with a non-tombstone block** in each game, so the two columns
are directly comparable. The 1800 index (`file.db`) was not read — out of scope, and its schema
differs. Headers are the modal 32-byte prefix over the whole population of each game.

| format | 117 entries | 1800 entries | 117 first 16 B | 1800 first 16 B | header verdict |
|---|---:|---:|---|---|---|
| `.a7m` | 173 | 384 | `52 65 73 6f 75 72 63 65 20 46 69 6c 65 20 56 32` | same | **identical** `"Resource File V2.2"`; members also identical (`gamedata.data`+`rd3d.data`, 145/145 vs 301/301 distinct paths) |
| `.a7t` | 70 | 245 | `52 65 73 6f 75 72 63 65 20 46 69 6c 65 20 56 32` | same | **identical**; member `gamedata.data` in 51/51 vs 93/93 |
| `.a8s` | 3 | 0 | `52 65 73 6f 75 72 63 65 20 46 69 6c 65 20 56 32` | — | **117-only** (1800 ships no `.a8s`); same container |
| `.a7minfo` | 172 | 349 | `08 00 00 00 01 80 00 00 40 01 00 00 40 01 00 00` | `08 00 00 00 01 80 00 00 80 00 00 00 80 00 00 00` | **same framing**; 117 145/145 distinct paths `08 00 00 00`; 1800 118/301 paths `08 00 00 00`, 170/301 `01 80 …` |
| `.a7tinfo` | 70 | 241 | `00 00 00 00 02 00 00 00 08 00 00 00 01 80 00 00` | `02 00 01 80 08 00 08 00 00 00 08 00 00 02 80 10` | **matches 1800's minority variant**; 117 51/51 paths `00 00 00 00`, 1800 17/93 paths `00 00 00 00` + 76/93 `02 00 01 80` |
| `.a7me` | 89 | 276 | `3c 41 6e 6e 6f 45 64 69 74 6f 72 4c 65 76 65 6c 3e 0d 0a 20 20 3c 46 69 6c 65 56 65 72 73 69 6f 6e 3e 34` | `…<FileVersion>3` | same XML root; **`FileVersion` 4 (89/89) vs 1800 3 (190/258) / 4 (68/258)** |
| `.a7te` | 56 | 95 | `…<FileVersion>4` | `…<FileVersion>3` | same XML root; **`FileVersion` 4 (50/50) vs 1800 3 (77/93) / 4 (16/93)** |
| `.ctt` | 51,125 | 62,984 | `5f 43 54 54 60 b9 05 00 78 01 ed …` | `5f 43 54 54 4d b8 05 00 78 01 ed …` | **same structure** `_CTT` + u32 + zlib; the u32 differs (117 modal 0x0005b960, 1800 modal 0x0005b84d) — INFERRED: an uncompressed-size field |
| `.tmc` | 34,207 | 31,016 | `00 00 00 00 02 00 00 00 04 00 00 00 01 80 00 00` | `02 00 01 80 04 20 00 00 00 02 80 04 20 00 00 00` | **byte-identical to 1800's 9,679-file variant** (1800's other 16,660 start `02 00 01 80`) |
| `.rdm` | 65,536 | 25,177 | `52 44 4d 01 14 00 00 00 00 00 00 00 04 00 00 00` | same | **identical** `RDM\x01`; both header variants (`… 34 00 00 00 58` / `… 30 00 00 00 54`) exist in both games |
| `.prp` | **0** | 3,922 | — | `3c 50 72 6f 70 3e 3c 54 79 70 65 3e` `<Prop><Type>` | **absent from 117** |
| `.cfg` | 23,324 | 10,267 | `3c 43 6f 6e 66 69 67 3e 3c 43 6f 6e 66 69 67 54 79 70 65 3e 4d 41 49 4e` | same | **identical** `<Config><ConfigType>MAIN` |
| `.dds` | 132,685 | 186,637 | `44 44 53 20 7c 00 00 00 07 30 08 00 00 02 00 00` | same | **identical** `DDS ` + DX10 header (0x7c) |
| `rd3d.data` | 0 top-level / 145 nested | 0 / 301 nested | `00 00 00 00 02 00 00 00 04 00 00 00 01 80 00 00` | — | never a top-level member in either game |
| `gamedata.data` | 0 top-level / 196 nested | 0 / 394 nested | `04 00 00 00 01 80 00 00 09 00 00 00 …` | — | never a top-level member in either game |

Summary: **117 ships 13 of the 14 formats, and 12 of those have a 1800 counterpart that shares its
magic and framing** — the exception being `.a8s`, which 1800 does not ship at all. The only real
divergences are `.prp` (absent from 117) and the `FileVersion` bump 3 → 4 in the two editor XMLs.
The two FileDB documents we read today (`.a7minfo`, `.a7tinfo`) and `.tmc` match variants 1800 also
ships — they are not new layouts, they are the newer of 1800's own two.

## 8. What our code can read today, and what it cannot

`reader_status` in the CSV uses these tokens:

| token | rows | meaning |
|---|---:|---|
| `no reader` | 21 | no code in the repository reads it |
| `text` | 19 | bytes are text; no parser is needed to *read* it, a schema is needed to *interpret* it |
| `deep dive: 04-ISLANDS.md` | 5 | counted here, decoded there |
| `1800 FileDB reader exists, 117 not enabled` | 3 | `FileDbDocument`/`BBDocumentParser` handles the 1800 form; 117 is blocked by the index, not by the document |
| `no 117 reader; 1800 DdsDecoder exists` | 1 | `.dds` — `IslandEditor.Dds` reads 1800 headers |
| `deep dive: 06-SHADERS.md` | 1 | `.fxo` |
| `stb_image (engine library)` | 1 | `.png` |

Counting the CSV's `reader_status` column, all 51 rows: **21 `no reader`**, **19 `text`**,
**5 `deep dive: 04-ISLANDS.md`**, **3 `1800 FileDB reader exists, 117 not enabled`**
(`.a7minfo`, `.a7tinfo`, `.tmc`), **1 `no 117 reader; 1800 DdsDecoder exists`** (`.dds`),
**1 `deep dive: 06-SHADERS.md`** (`.fxo`), **1 `stb_image (engine library)`** (`.png`). Separately,
every non-nested extension's *bytes* are already reachable through `RdaConsole`/`RdaFileSystem` —
that is a container capability, not a format reader, and it is what makes this census possible
without touching the reader.

## 9. Unknowns — the gap list

| # | unknown | what would settle it |
|---|---|---|
| 1 | `.(none)` — 4,824 `data/ui/studio/generated/*` files, `PHX`+2 letters, 11 variants | the engine string that opens them (`Anno117.exe` scan) or the UI studio tool's format |
| 2 | `imageinfos.dat` — `e0 ca 11 7a …`, 4.8 MB, one file | an engine xref on the 4-byte magic |
| 3 | `animations.db` — 765 8-byte keys + payload | decode the table; `data/base/config/engine/animations.db` |
| 4 | `.clip` — FileDB document of float vectors, 2 files | what references it (benchmark only?) |
| 5 | `.db`/`.bin`/`.dat` FileDB documents — no schema in the repository | a schema per document kind |
| 6 | `ifo_checksum.db` = `3368597954` | see [FORMAT-SURVEY.md](ANNO117-34-FORMAT-SURVEY.md) §7; still open |
| 7 | why 1,389 index records omit `ArchiveFileIndex` | the engine's index writer (`Anno117.exe`), not data |
| 8 | `.ctt`'s u32 after `_CTT` | deep dive: 04-ISLANDS.md |
| 9 | the `.a7minfo`/`.a7tinfo` two-variant split in 1800 vs one variant in 117 | 04-ISLANDS.md + the 1800 index |
| 10 | whether any member fails to decompress — **not** established for the whole population | a full `RdaConsole verify` over 200 GB was not run; only the 24,023 directory blocks, all 288 `.xml`, all 341 `.data`, all 12 `.a7s` and 5 spot entries were decoded |

## 10. Evidence index

| claim | source |
|---|---|
| 51 extensions / 429,641 files / 173,867,010,399 B | `format_audit.py --profile 117` and an independent `file_h.db` walk (`census.py`), identical |
| 452,477 records, 22,836 `Flags = 8`, 1,389 without `ArchiveFileIndex`, 1 without `Position` | full `file_h.db` walk, attribute-name histogram |
| 24,023 blocks, 489,576 entries, flags `{0: 776, 8: 23,247}` | block-chain walk of all 42 archives |
| 429,288 live paths matched with equal `Position`; 353 nested; 22,836 container-only == tombstone set | path-set reconciliation of index vs containers |
| per-extension counts, bytes, archive membership | index + container walk (`census.json`) |
| magic, 32-byte heads, agreement counts | first 4 B of all 429,641 live files; 32 B from the modal member (`detail.json`, `inner_heads.json`) |
| nested member magics | 341 `.data` + 12 `.a7s` read out of the parsed inner RDAs |
| extractor equals the editor's reader | `RdaConsole read` on 5 entries, byte-identical, lengths equal to `UncompressedSize` |
| `</>` census, 37,321 files | byte scan + expat on every text member (`reconcile.json`) |
| 1800 comparison | same container walk over `Anno 1800\maindata` (`compare_counts.json`, `modal_headers.json`) |

## 11. Open questions

1. **`.(none)` is 124 MB of unexplained UI data.** It is 4,824 files — the 10th most numerous
   extension — and nothing in the repository can name the format.
2. **`.prp` is gone and `.bfg` moved the other way.** 1800 ships 3,419 `.prp` (4,240,567 B) and
   7,886 `.bfg` (287,283,250 B); 117 ships **no** `.prp` and 19,464 `.bfg` (200,159,744 B) — 2.5×
   the file count at 70 % of the bytes. Whether `.bfg` absorbed the `.prp` role is INFERRED and
   unproven; 04-ISLANDS.md has to settle what reads them. (Distinct non-tombstone paths, last
   occurrence per path, both games.)
3. **117's scripting is Lua; 1800's is not.** 117 ships 2,530 `.lua` (4,196,742 B, all in
   `script.rda`) plus 3 `.a8s` bundles holding 12 zlib `.a7s`; 1800 ships 32 `.lua` (22,558 B) and
   **no** `.a8s` or `.a7s` member in any archive. Where 1800 keeps the script bodies that 117 keeps
   in Lua was not established — the 1800 side was walked only for the formats in §7 plus these.
4. **The `</>` dialect is not universal in 117**, contrary to the blanket statement in
   FORMAT-SURVEY §2. `.cfg` (19,439 files) uses full close tags only. Any shared XML reader must
   accept both forms per extension, not globally.
5. **Nothing proves every one of the 489,576 members decodes.** The directory metadata does (all
   24,023 blocks parsed with `uncompressed == entryCount × 560` and the chain ending at EOF), but a
   content-level `verify` over 200 GB has not been run.
