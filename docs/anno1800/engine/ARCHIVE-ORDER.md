# Archive order, patches and the "latest island" question

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

> **Summary of [ENGINE-BOOT-ORDER.md](ENGINE-BOOT-ORDER.md) (2026-11-07).** The linked document is the full proof; keep this as the short version.

Anno 1800 ships 34 data archives (`data0.rda` … `data33.rda`) plus four locale archives, 38
entries in the index. The user-visible patch archives `data22.rda` … `data33.rda` are **not**
loaded by name or by date. The engine reads one index and trusts it.

## The boot chain (proven)

```
engine.ini
  -> maindata\file.db          the index: archives + one live record per path
  -> maindata\checksum.db      verifies file.db (MD5)
  -> archives in ArchiveFiles order
  -> assets.xml -> properties.xml -> templates.xml -> engine config
```

`file.db` holds `ArchiveFiles` as an ordered list. On this install the order is:

```
0..21   data0.rda  … data21.rda
22..33  data22.rda … data33.rda      <- content/patch archives
34..37  de_de0.rda, en_us0.rda, fr_fr0.rda, ru_ru0.rda
last    maindata/ru_ru0.rda
```

The order is positional and must be preserved: a later archive's entry replaces an earlier one
when the index is built. The index is already built by the game, so the editor does **not** re-merge
archives at load time.

## What file.db says

| | |
|---|---:|
| live records | 442,067 |
| distinct paths | 442,067 |
| duplicate paths | **0** |
| tombstones (`deleted`) | 606,849 |
| memory-resident records | 5,278 |
| archives | 38 |
| sorted by path | yes |
| MD5 | `4e72cc883480ea26b719089537dd6981` |

Because every path occurs exactly once, there is no runtime ambiguity. Each record carries an
`ArchiveIndex`; that is the archive the engine reads the bytes from.

## Proof that file.db points at the newest archive

`SequenceCore --latest-audit "<game>"` reads every archive directory, records every live
occurrence of every path, and compares the newest occurrence with the `ArchiveIndex` in file.db:

```
archives 38  checked 436,789  resident skipped 5,278
stale 0  missing 0
```

- **0 stale**: no record points at an older archive when a newer archive contains the same path.
- **0 missing**: every archive-backed record exists in the archive it names.
- 5,278 resident records have `ArchiveIndex = -1` and live in `file.db` itself; they are skipped.

The same run reports which archives hold island bundles and `_gamedata` pages:

```
  6  data6.rda     91 bundle(s)    68,802 gamedata page(s)
 11  data11.rda    13 bundle(s)     8,358 gamedata page(s)
 13  data13.rda    36 bundle(s)    12,806 gamedata page(s)
 16  data16.rda    29 bundle(s)    12,381 gamedata page(s)
 21  data21.rda    16 bundle(s)     2,032 gamedata page(s)
 22  data22.rda    16 bundle(s)     2,989 gamedata page(s)
 24  data24.rda    56 bundle(s)    20,113 gamedata page(s)
 25  data25.rda    26 bundle(s)    21,362 gamedata page(s)
 27  data27.rda     5 bundle(s)       876 gamedata page(s)
 29  data29.rda     1 bundle(s)         6 gamedata page(s)
islands with pages in an archive later than their bundle: 116  (ArchiveFiles order; no shipped field marks base vs patch)
```

So a patched island is patched because its file.db record points into `data22+`; an unpatched island
points into `data0..21`. Both are the newest version the engine itself would read. 116 of the 301
islands have at least one page in an archive later than the one that owns their bundle. No shipped
field marks an archive as base or patch; the relation is positional only (`SequenceCore
--latest-audit` prints it that way).

## Cross-check: directory merge agrees with file.db

`SequenceCore --archive-audit "<game>"` independently re-merges the 38 archive directories in
`ArchiveFiles` order (last wins) and compares every record with file.db:

```
file.db 442,067 live record(s)
merged  441,372 live record(s)
missing in merge 0  virtual .a7m member 695  extra in merge 0
different location 0  resident skipped 5,278
```

The two deliberate differences are structural, not stale data:

- **695 `.a7m|member` records** are virtual: `gamedata.data` / `rd3d.data` are members inside a
  bundle archive. The directory merge lists only the bundle file; file.db addresses the member
  directly by offset. Both resolve to the same bundle bytes.
- **5,278 resident records** live inside `file.db` and have no archive location.

Every normal file agrees on archive, offset, stored size, size and flags.

## What this means for the editor

- `RdaFileSystem.FromFileDatabase` uses `file.db` records directly. It never picks an archive by
  filename, modification time or directory scan.
- The linkage audit, `--island-audit`, `--dump-props` and the viewer all read through that index, so
  every one of them sees the same bytes the engine would load today.
- `--verify-all` reads all 442,067 records end to end; `--latest-audit` proves the choice is newest.
- After a Steam patch the new `file.db` is the only thing that changes; no cache of old pages is
  kept anywhere in the viewer.

## Commands

```powershell
SequenceCore --db-info       "<game>"   # archives in order, per-archive live counts, duplicates
SequenceCore --latest-audit  "<game>"   # stale/missing vs newest archive occurrence
SequenceCore --archive-audit "<game>"   # independent directory merge vs file.db
SequenceCore --island-origin "<game>" <island>  # which archive owns the bundle and every page
```

Example island origins on this install:

| island | bundle | pages | patch? |
|---|---|---|---|
| `moderate_3rdparty06_01` | `data21.rda` | `data11.rda` | no |
| `colony03_a01_01` | `data13.rda` | `data13.rda` | no |
| `colony03_d_02` | `data13.rda` | `data13.rda` | no |
| `colony01_m_06` | `data24.rda` | `data24.rda` | **yes** |

`colony01_m_06` is the control case: its bundle and all 417 pages come from `data24.rda`, and the
viewer renders it from that index entry.
