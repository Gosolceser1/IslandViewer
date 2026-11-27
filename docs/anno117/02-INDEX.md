# Anno 117 — `maindata\file_h.db`, in full

Game: 117        Topic: data
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Complete, read-only walk of the shipped index. **Scope: all 452,477 records, no sample.**

| | |
|---|---|
| install | `C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana` |
| file | `maindata\file_h.db` |
| size | **148,229,944 B** = `0x08D5CF38` |
| format | FileDB **v3** (tail `08 00 00 00 FD FF FF FF`) |
| walker | `%TEMP%\opencode\anno117\index\walk_index.py` (scratch, not in the repo) |
| raw output | `%TEMP%\opencode\anno117\index\walk117.json` |
| opened | `rb` + `mmap(ACCESS_READ)`; nothing written under the install |

Every number below is either (a) a value read from a named offset, (b) a count produced by the
walk in §0.1, or (c) marked `INFERRED`. Arithmetic on measured values is labelled as such.

---

## 0. At a glance

| quantity | value | where it comes from |
|---|---:|---|
| file size | 148,229,944 | `os.stat` |
| node stream | `0x0 … 0x08D5CE48` (148,229,704 B) | walk lands exactly on the tag table |
| chunks in the stream | 4,002,565 | 452,526 tags + 3,097,512 attributes + 452,527 ends |
| nodes (tags + attributes) | 3,550,038 | walk |
| footer node count | 3,550,039 | `u32 @ -20` — nodes **+ 1 root**, exact |
| tag dictionary | 6 entries @ `0x08D5CE48` | `u32 @ -16` |
| attribute dictionary | 8 entries @ `0x08D5CEA0` | `u32 @ -12` |
| `FileMap` records | **452,477** | every node carrying `FileName` |
| live records | **429,641** | 452,477 − 22,836 `Flags & 8` |
| tombstone records | **22,836** | `Flags & 8` |
| archives referenced | 42 (index 0 implicit + 1…41 explicit) | §6 |
| total `UncompressedSize` | 173,867,010,399 | sum of the field |
| total `CompressedSize` | 167,910,034,799 | sum of the field |
| max nesting depth | 3 | root → `ArchiveMap` → `FileMap` → `None(1)` → attributes |

### 0.1 The core loop (the whole walker is this)

```python
ATTRIB, BLOCK = 0x8000, 8
align = lambda n: (n + BLOCK - 1) & ~(BLOCK - 1)

stack = [{"id": 0, "attrs": [], "key": None}]     # implicit root
pos = 0
while True:
    length = i32(buf, pos)                        # u32 payload size
    ident  = i32(buf, pos + 4)                    # u16 id in the low half, u16 0 in the high half
    off = pos
    pos += 8
    if ident == 0:                                # END: close one level
        frame = stack.pop()
        if not stack:
            body_end = pos                        # must equal u32 @ -16 (tag table offset)
            break
        close(frame, stack[-1])                   # <-- record / section handling
        continue
    if ident >= ATTRIB:                           # attribute
        payload = buf[pos:pos + length]
        if ident == 0x8000:
            stack[-1]["key"] = payload            # node key (8 B FNV, or a UTF-16 name)
        else:
            stack[-1]["attrs"].append((ident, pos, length))
        pos += align(length) if length else 0
    else:                                         # tag: opens a level
        stack.append({"id": ident, "attrs": [], "key": None})
```

`close()` treats a frame whose attribute set contains the id bound to the name `FileName` as a file
record, and reads its key from the **parent** frame (`FileMap`), because the `0x8000` chunk sits on
the parent, not on the `None(1)` attribute container. Bind every id by **name** from the dictionary —
never by position, never by a constant.

---

## 1. Header and footer

There is **no header**. The document starts at offset 0 with the first chunk (`ArchiveMap`, id 2).
The tail is a **24-byte footer** plus the two dictionaries that precede it.

```
0x08D5CE48  06 00 00 00 | 02 00 03 00 04 00 06 00 05 00 07 00 | "ArchiveMap\0FileMap\0FileTree\0…"
             ^ tag table (81 B)                                        ^ 7 B padding
0x08D5CEA0  08 00 00 00 | 01 80 02 80 05 80 03 80 04 80 07 80 06 80 08 80 | "FileName\0…LastArchiveFile\0"
             ^ attribute table (126 B)                                              ^ 2 B padding
0x08D5CF20  00 00 00 00 | 57 2B 36 00 | 48 CE D5 08 | A0 CE D5 08 | 08 00 00 00 | FD FF FF FF
             -24         | -20        | -16        | -12        | -8         | -4
```

### 1.1 Every footer field

| off | value | hex | proven to be |
|---|---:|---|---|
| `-24` | 0 | `00000000` | **reserved / zero.** First word of the 24-byte footer; never read by `FileDb_ParseFooter` (`docs/anno1800/ANNO1800-01-CONTAINERS-FILEDB.md` §1.3: "`uVar3 & 0xffffffff` is never read"). `0` in 1800's `file.db` too. |
| `-20` | 3,550,039 | `57 2B 36 00` | **node count including the implicit root.** Walk = 3,550,038 nodes; 3,550,038 + 1 = 3,550,039, exact. |
| `-16` | 148,229,704 | `48 CE D5 08` | **tag-table offset.** The node stream starting at 0 ends at exactly this byte (`body_end == 148,229,704`), and a v2-style dictionary parses there: `count = 6`, 6 ids, 6 NUL-terminated names. |
| `-12` | 148,229,792 | `A0 CE D5 08` | **attribute-table offset.** Same test: `count = 8`, 8 ids, 8 names, names end at `0x08D5CF1E`. |
| `-8` | 8 | `08 00 00 00` | **UNKNOWN.** Same value in 1800's `file.db` (probe: `0x00000008`). Not a version (the sentinel at `-4` is), not a size, not a count. See §13 Q3. |
| `-4` | 4,294,967,293 | `FD FF FF FF` | **v3 sentinel `0xFFFFFFFD`.** Same pair as 1800 `file.db`, and the probe's `detect_version` matches `(8, 0xFFFFFFFD)` → v3. |

### 1.2 The "unknown at -28" is not a footer field

The helper `tools/FileDbDiff/filedb_layout_probe.py` prints

```
unknown (u32@-28)    0x65
```

`0x65` = **101** is the four bytes at `0x08D5CF1C`:

```
0x08D5CF18  65 46 69 6C 65 00 00 00 00 00 00 00 | 57 2B 36 00
            "eFile" + NUL          ^ 2 B padding  ^ footer starts here (0x08D5CF20)
```

`0x08D5CF1C` lies **inside the attribute name table**: it is the `'e'` of `"LastArchiveFile"`, its
`00` terminator, and the two padding bytes that align the footer to 8. Read as a `u32` that is
`0x00000065`. It is the tail of a string, not a field.

Why the same line prints `0x0` for Anno 1800: there the attribute names end exactly at `len-28`, so
`u32 @ -28` reads 4 padding zeros. The value was never meaningful; 117's alignment just exposes it.
**Correction to the probe's label, not to its parse** — the footer it actually uses (`-20 … -4`) is
right. (`tools/` is not modified; see §11.)

---

## 2. Dictionaries, and the id rule

### 2.1 Tag table — `0x08D5CE48`, 81 bytes, 6 entries

```
06 00 00 00                                   count = 6
02 00  03 00  04 00  06 00  05 00  07 00      ids, u16 each, in name order
"ArchiveMap\0FileMap\0FileTree\0ArchiveFiles\0PathMap\0ResidentBuffers\0"
```

| position | id | name | first emitted at |
|---:|---:|---|---:|
| 0 | `0x0002` | `ArchiveMap` | `0x00000000` |
| 1 | `0x0003` | `FileMap` | `0x00000008` |
| 2 | `0x0004` | `FileTree` | `0x08D5BDF8` |
| 3 | `0x0006` | `ArchiveFiles` | `0x08D5BE28` |
| 4 | `0x0005` | `PathMap` | `0x08D5BE10` |
| 5 | `0x0007` | `ResidentBuffers` | `0x08D5CE28` |

**The table's order is not the id order** (position 3 is id 6, position 4 is id 5). The id array is a
permutation; `names[i]` pairs with `ids[i]` **positionally**. A reader that computes `id = base + i`
is wrong. (Same fact for 1800 — `docs/anno1800/ANNO1800-01-CONTAINERS-FILEDB.md` §1.4 point 2.)

**Tag id 1 is used 452,519 times in the stream but has no dictionary entry.** It is the implicit
"None"/root tag that separates a node's name (`0x8000`) from its body — `FileDbDocument.TagId("None")
= 1` per `READER-FILEDB.md` §1.4. In 117 it is the attribute container of **every** file record and
of every `ArchiveFiles` entry.

### 2.2 Attribute table — `0x08D5CEA0`, 126 bytes, 8 entries

```
08 00 00 00                                            count = 8
01 80  02 80  05 80  03 80  04 80  07 80  06 80  08 80  ids
"FileName\0ArchiveFileIndex\0UncompressedSize\0Position\0CompressedSize\0Flags\0ModificationTime\0LastArchiveFile\0"
```

| position | id | name | payload length | occurrences | first emitted at |
|---:|---:|---|---:|---:|---:|
| 0 | `0x8001` | `FileName` | 42 … 364 B (UTF-16LE) | 452,477 | `0x00000028` |
| 1 | `0x8002` | `ArchiveFileIndex` | 4 | 451,088 | `0x00000190` |
| 2 | `0x8005` | `UncompressedSize` | 8 | 429,640 | `0x000001C0` |
| 3 | `0x8003` | `Position` | 8 | 429,640 | `0x000001A0` |
| 4 | `0x8004` | `CompressedSize` | 8 | 429,640 | `0x000001B0` |
| 5 | `0x8007` | `Flags` | 4 | 23,177 | `0x00005208` |
| 6 | `0x8006` | `ModificationTime` | 8 | 429,288 | `0x000001D0` |
| 7 | `0x8008` | `LastArchiveFile` | 66 (UTF-16LE, 33 chars) | 1 | `0x08D5CDD8` |

`0x8000` is **not** in either dictionary and appears 452,561 times (see §2.4).

### 2.3 Proof that ids are assigned by first use

Sorting every id by the offset of its **first** occurrence gives exactly ascending id order:

```
tags        id 2 @ 0x00000000   id 3 @ 0x00000008   id 1 @ 0x00000020   id 4 @ 0x08D5BDF8
            id 5 @ 0x08D5BE10   id 6 @ 0x08D5BE28   id 7 @ 0x08D5CE28
attributes  0x8001 @ 0x28   0x8002 @ 0x190  0x8003 @ 0x1A0  0x8004 @ 0x1B0  0x8005 @ 0x1C0
            0x8006 @ 0x1D0  0x8007 @ 0x5208  0x8008 @ 0x08D5CDD8
```

No inversion in either space. Attribute ids start at `0x8001`; tag ids start at **2** because **1 is
reserved** as the implicit root / "None" tag (`FileDbDocument.TagId("None") = 1`). Tag 1 is emitted at
`0x00000020` — where the first record's body begins — but it does not take part in the first-use
assignment; from id 2 upward the tag ids are strictly first-use ordered.

The counter-test is what makes this a proof rather than a coincidence: `Flags` is the **6th** name in
the attribute table but has id **7**, because it is the 7th distinct attribute emitted (record **65**,
offset `0x00005208`). `LastArchiveFile` is 8th in both.

**The first 50 records, in document order** (record #, emission order, id each attribute got):

| record | emission order → id |
|---:|---|
| 1–10 | `FileName`→`0x8001`, `ArchiveFileIndex`→`0x8002`, `Position`→`0x8003`, `CompressedSize`→`0x8004`, `UncompressedSize`→`0x8005`, `ModificationTime`→`0x8006` |
| **11** | `FileName`→`0x8001`, `Position`→`0x8003`, `CompressedSize`→`0x8004`, `UncompressedSize`→`0x8005`, `ModificationTime`→`0x8006` — **`ArchiveFileIndex` absent** |
| 12–50 | identical to 1–10 |

So 49 of the first 50 records emit six attributes in the same order, and record 11 emits five. `Flags`
does not appear until record 65.

### 2.4 `0x8000` — two different things under one id

| `0x8000` payload | count | where | meaning |
|---|---:|---|---|
| 8 bytes | 452,477 | one per `FileMap` record, on the record's parent node | the record key = FNV-1a64 (§4) |
| 30 … 68 bytes (UTF-16LE) | 42 | one per `ArchiveFiles` entry | the archive name, e.g. `maindata/config.rda` |
| 1 byte | 42 | second `0x8000` in the **same** `ArchiveFiles` entry | all `0x00`; meaning **UNKNOWN** (§13 Q2) |

A node can therefore carry **two** `0x8000` chunks. Do not model `0x8000` as "the node name" without
handling the second one.

### 2.5 Which records omit which attribute

Bit order of the mask: `FileName(1) ArchiveFileIndex(2) Position(4) CompressedSize(8)
UncompressedSize(16) ModificationTime(32) Flags(64)`.

| mask | records | emitted | reading |
|---:|---:|---|---|
| 63 | 427,898 | all but `Flags` | normal file; `Flags` absent |
| 67 | 22,836 | `FileName`, `ArchiveFileIndex`, `Flags` | **tombstone**, `Flags = 8`; no location at all |
| 61 | 1,389 | `FileName`, `Position`, `CompressedSize`, `UncompressedSize`, `ModificationTime` | normal file in **archive 0**; `ArchiveFileIndex` absent |
| 95 | 341 | `FileName`, `ArchiveFileIndex`, `Position`, `CompressedSize`, `UncompressedSize`, `Flags` | **compressed**, `Flags = 1`; no `ModificationTime` |
| 31 | 12 | `FileName`, `ArchiveFileIndex`, `Position`, `CompressedSize`, `UncompressedSize` | benchmark `.a8s` members; no mtime, no `Flags` |
| 35 | 1 | `FileName`, `ArchiveFileIndex`, `ModificationTime` | **no location at all but a timestamp** |

Only 6 distinct emission orders exist in 452,477 records. What this means for a reader:

1. **`FileName` is the only mandatory attribute** — present in 452,477/452,477.
2. **`Flags` absent must mean 0**, not "unknown". 429,300 records have no `Flags` chunk.
3. **`ArchiveFileIndex` absent must mean 0** (archive 0). 1,389 records. §6.4 proves the target.
4. **A record with `Flags & 8` has no `Position`/`CompressedSize`/`UncompressedSize`/`ModificationTime`
   and must be skipped as deleted** — 22,836 records; do not synthesise offset 0 for them.
5. **`Position` can be absent without `Flags & 8`**: one record (mask 35, §13 Q5). A reader that
   assumes "not a tombstone ⇒ has a location" will read uninitialised memory.
6. **`ModificationTime` can be absent** (353 records = 341 compressed + 12 benchmark).
7. Field **lengths are fixed per attribute** (4 or 8 bytes) except `FileName`/`LastArchiveFile`, which
   are UTF-16LE with a byte length. The type is *not* in the chunk (§1.5 of `READER-FILEDB.md`).

---

## 3. Every record — 452,477, no sample

### 3.1 Field ranges (over the records that carry the field)

| field | n | min | max |
|---|---:|---:|---:|
| `Position` | 429,640 | **792** | **28,074,833,920** |
| `CompressedSize` | 429,640 | 22 | 1,166,713,092 |
| `UncompressedSize` | 429,640 | 22 | 1,166,713,092 |
| `ModificationTime` | 429,288 | **1,424,772,280** | **1,792,399,084** |
| `ArchiveFileIndex` | 451,088 | 1 | 41 |

* `Position` min 792 = the RDA v2.2 header length (`FORMAT-SURVEY.md` §2: 792-byte header), i.e. the
  first byte after the header. Max 28,074,833,920 < `graphics_roman.rda` = 28,078,532,503 B (§6.3).
* `ModificationTime` is a **u64 holding Unix seconds** — 1,424,772,280 = `2015-02-24T10:04:40Z`,
  1,792,399,084 = `2026-10-19T08:38:04Z`. The high 4 bytes are 0 in every one of the 429,288 records
  (a little-endian read of all 8 bytes never exceeds 2³¹). **7,973 distinct values.**
* `CompressedSize`/`UncompressedSize` are 8-byte fields; the largest shipped value is 1.1 GB.

### 3.2 Size relation — `Flags & 1` is "stored compressed"

| test | count |
|---|---:|
| records with both sizes and `CompressedSize == UncompressedSize` | 429,299 |
| records with both sizes and `CompressedSize != UncompressedSize` | **341** |
| records with `Flags & 1` | **341** |
| of those, `CompressedSize < UncompressedSize` | **341 / 341** |

Ratio range of the 341: **0.00488 … 0.54287**. The sets coincide exactly (341 = 341 = 341, and
`Flags` takes only the values 1 and 8 in the whole document), so `Flags & 1` **is** the compression
bit and `CompressedSize` is only meaningful when it is set. The five sampled records are all
`*.a7m|gamedata.data` island data.

### 3.3 `Flags` histogram

| value | records | meaning |
|---:|---:|---|
| *(absent)* | 429,300 | treated as 0 |
| 1 | 341 | compressed |
| 8 | 22,836 | deleted / tombstone |
| 2 | **0** | — |
| 4 | **0** | resident |

`Flags & 4` (memory-resident) is **0 records**, which is why `ResidentBuffers` is empty (§7). `Flags &
2` is **0 records** — no shipped record exercises it, so its meaning is not established for 117
(§13 Q7).

### 3.4 Archive index distribution

| idx | archive | records | Σ UncompressedSize | max(Position+CompressedSize) | ≤ file size |
|---:|---|---:|---:|---:|---|
| 0 | `cdlc01_graphics.rda` | **0 explicit** (1,389 implicit) | 1,645,137,447 | 2,404,297,603 | yes (2,404,430,979) |
| 1 | `cdlc02_graphics.rda` | 3,928 | 1,106,517,266 | 1,553,812,715 | yes |
| 2 | `cdlc03_graphics.rda` | 782 | 2,147,581,752 | 2,275,110,727 | yes |
| 3 | `config.rda` | 194 | 170,717,991 | 170,739,176 | yes |
| 4 | `de_de0.rda` | 14,790 | 590,865,374 | 605,945,833 | yes |
| 5 | `dlc01_graphics.rda` | 1,426 | 2,229,649,952 | 3,380,697,914 | yes |
| 6 | `dlc01_provinces.rda` | 7,731 | 2,245,631,689 | 1,462,134,890 | yes |
| 7 | `dlc02_graphics.rda` | 496 | 657,437,823 | 804,041,681 | yes |
| 8 | `dlc03_graphics_01.rda` | 11,113 | 756,602,620 | 763,495,624 | yes |
| 9 | `dlc03_graphics_02.rda` | 5,377 | 19,616,415,720 | 19,616,628,348 | yes |
| 10 | `dlc03_provinces_01.rda` | 50,194 | 5,724,431,649 | 4,265,672,905 | yes |
| 11 | `dlc03_provinces_02.rda` | 52,878 | 13,791,707,390 | 13,791,727,314 | yes |
| 12 | `en_us0.rda` | 14,791 | 530,654,801 | 545,780,403 | yes |
| 13 | `fr_fr0.rda` | 14,762 | 566,639,426 | 581,782,141 | yes |
| 14 | `graphics_celtic.rda` | 7,549 | 5,742,373,882 | 7,386,226,448 | yes |
| 15 | `graphics_engine.rda` | 146 | 83,147,133 | 85,348,098 | yes |
| 16 | `graphics_library.rda` | 19,917 | 6,978,042,463 | 9,103,618,462 | yes |
| 17 | `graphics_misc.rda` | 38 | 11,319,825 | 11,467,824 | yes |
| 18 | `graphics_portrait.rda` | 738 | 3,919,440,989 | 7,453,473,957 | yes |
| 19 | `graphics_roman_celtic.rda` | 1,881 | 6,281,851,830 | 8,519,440,158 | yes |
| 20 | `graphics_roman.rda` | 17,213 | 18,777,271,820 | 28,074,835,287 | yes |
| 21 | `graphics_skins.rda` | 1,330 | 1,062,425,303 | 1,454,332,374 | yes |
| 22 | `graphics_ui.rda` | 1,569 | 601,557,558 | 724,518,135 | yes |
| 23 | `infotips.rda` | 1 | 2,394,704 | 2,395,512 | yes |
| 24 | `provinces_celtic.rda` | 30,674 | 5,310,437,935 | 4,640,529,528 | yes |
| 25 | `provinces_roman.rda` | 29,259 | 5,575,050,389 | 5,426,565,664 | yes |
| 26 | `script.rda` | 2,547 | 39,996,158 | 23,690,336 | yes |
| 27 | `shaders.rda` | 34,915 | 14,316,078,447 | 14,370,836,868 | yes |
| 28 | `shared_configs.rda` | 28,671 | 2,067,055,130 | 4,877,141,500 | yes |
| 29 | `sound.rda` | 7,597 | 315,679,291 | 858,604,307 | yes |
| 30 | `ui.rda` | 15,616 | 7,437,345,800 | 9,690,589,599 | yes |
| 31 | `video.rda` | 116 | 18,445,119,800 | 18,557,505,876 | yes |
| 32 | `zh_cn0.rda` | 14,760 | 540,847,442 | 555,988,959 | yes |
| 33 | `zz_patchfiles_150.rda` | 5,399 | 1,781,689,352 | 2,686,584,564 | yes |
| 34 | `zz_patchfiles_151.rda` | 46 | 44,451,251 | 39,218,061 | yes |
| 35 | `zz_patchfiles_152.rda` | 74 | 70,222,346 | 39,660,944 | yes |
| 36 | `zz_patchfiles_160.rda` | 2,112 | 514,185,058 | 684,025,111 | yes |
| 37 | `zz_patchfiles_161.rda` | 1,154 | 236,864,521 | 535,862,236 | yes |
| 38 | `zz_patchfiles_200.rda` | 24,571 | 1,805,309,124 | 3,130,178,600 | yes |
| 39 | `zz_patchfiles_210.rda` | 614 | 1,383,542,560 | 481,980,634 | yes |
| 40 | `zz_patchfiles_300.rda` | 23,656 | 18,732,955,652 | 18,073,051,916 | yes |
| 41 | `file_browse_patterns.rda` | 463 | 10,363,736 | 10,364,528 | yes |

Σ over all rows = 173,867,010,399 B (matches §0). "≤ file size" is `os.path.getsize` of the archive
named in `ArchiveFiles` (§6); **42/42 pass, 0 violations**.

Note `Σ UncompressedSize` can exceed the archive's on-disk size (idx 40: 18,732,955,652 vs
18,074,594,108 B). Only 341 records in the whole index are flagged compressed, so §3.2 does **not**
explain this; the cause is **UNKNOWN** (§13 Q11).

---

## 4. The 8-byte `0x8000` key — FNV-1a64, all 452,477

Method: decode `FileName` as UTF-16LE, encode to **UTF-8**, run FNV-1a 64-bit
(offset basis `0xcbf29ce484222325`, prime `0x100000001b3`, mod 2⁶⁴), read the 8-byte key payload as
**little-endian** u64.

| result | records |
|---|---:|
| **match** | **452,477** |
| mismatch | **0** |
| no key | **0** |

**452,477 / 452,477 = 100 %.** No exceptions, no edge cases.

Path character scan (all 452,477 records, per character):

| test | hits |
|---|---:|
| non-ASCII (`ord(ch) > 127`) | **0** |
| uppercase letter | **0** |
| backslash `\` | **0** |
| leading `/` | **0** |
| empty `FileName` | **0** |
| duplicate `FileName` | **0** (452,477 distinct, max multiplicity 1) |

So the case-sensitivity of the hash **cannot be tested on this install** — every shipped path is
lowercase ASCII. `FNV1a64(utf16(path))` and `FNV1a64(utf8(path))` differ (checked on the first record
in `FORMAT-SURVEY.md` §3); the UTF-8 form is the one that matches.

---

## 5. Paths

### 5.1 Roots (first component) — 3 roots

| root | files | Σ UncompressedSize |
|---|---:|---:|
| `data/` | 405,904 | 168,595,992,011 |
| `shared/` | 46,110 | 5,260,654,652 |
| `filebrowsercache/` | 463 | 10,363,736 |

Files: 405,904 + 46,110 + 463 = **452,477**. Bytes: 168,595,992,011 + 5,260,654,652 + 10,363,736 =
**173,867,010,399** (both equal §0).

### 5.2 Depth (number of `/`-separated components, filename included)

| depth | files | | depth | files |
|---:|---:|---|---:|---:|
| 2 | 463 | | 8 | 39,191 |
| 3 | 39 | | 9 | 38,901 |
| 4 | 380 | | 10 | 32,333 |
| 5 | 39,806 | | 11 | 13,268 |
| 6 | 16,554 | | 12 | **114,854** |
| 7 | **96,871** | | 13 | 59,817 |

Depth 2 = the 463 `filebrowsercache/<hash>.dat` entries. Max depth 13.

### 5.3 Extensions — 58 distinct

| ext | files | | ext | files | | ext | files |
|---|---:|---|---|---:|---|---|---:|
| `.dds` | 127,440 | | `.png` | 729 | | `.a7m` | 145 |
| `.wem` | 88,721 | | `.dat` | 464 | | `.a7minfo` | 145 |
| `.rdm` | 52,495 | | `.rdp` | 417 | | `.json` | 142 |
| `.ctt` | 50,576 | | `.data` | 341 | | `.fx` | 121 |
| `.fxo` | 34,619 | | `.xml` | 289 | | `.a7me` | 89 |
| `.tmc` | 33,802 | | `.bk2` | 180 | | `.a7t` | 51 |
| `.bfg` | 19,464 | | `.fxh` | 154 | | `.a7tinfo` | 51 |
| `.cfg` | 19,439 | | *(no extension)* | 4,903 | | `.a7te` | 50 |
| `.ifo` | 12,764 | | `.lua` | 2,540 | | `.ani` | 36 |
| `.fc` | 1,291 | | `.tga` | 760 | | … 29 more | |

Full list of the tail: `.exr` 33, `.portraitcam` 29, `.txt` 24, `.fxm` 23, `.ttf` 22, `.bnk` 20,
`.yaml` 17, `.hdr` 14, `.pfx` 12, `.a7s` 12, `.otf` 10, `.ini` 6, `.ttc` 5, `.md` 4,
`.checksum` 4, `.xmp` 4, `.fbx` 3, `.a8s` 3, `.bat` 2, `.clip` 2, `.py` 2, `.portraitcamleft` 1,
`.portraitcamright` 1, `.db` 1, `.bin` 1, `.srt` 1, `.abc` 1, plus two font files whose names
contain a dot before a UUID (`…/…ttc_01_…-….ttc_01_…`), which the split reads as a 100-char
"extension". The extension split is a *viewer rule*, not a field.

### 5.4 Longest and shortest

```
182  data/dlc03/provinces/egypt/islands/pool/egypt_island_quadrant_01_x0_y1/
     egypt_dlc_03_valley_sectorproject_01/_gamedata/egypt_dlc_03_valley_sectorproject_01/
     materialmaps/3/matalpha.dds
 21  data/script/.mcp.json
```

Cross-check: the longest `FileName` payload is 364 B = 182 chars × 2, the shortest 42 B = 21 × 2.

### 5.5 Compound paths — 353 contain `|`

```
data/base/provinces/roman/islands/deco/roman_island_deco_06/roman_island_deco_06.a7m|gamedata.data
data/dlc03/provinces/egypt/islands/pool/egypt_island_quadrant_01_x1_y0/…_valley_large_06.a7m|gamedata.data
```

`<container>|<member>` names a member **inside** an `.a7m`/`.a8s`. 353 records, exactly split by mask:
**341** are the `Flags = 1` `…|gamedata.data` records (mask 95), **12** are the `*.a8s|*` benchmark
members (mask 31). The `|` is part of the name and part of the hash input.

---

## 6. `ArchiveFiles`, `LastArchiveFile`, `ArchiveFileIndex`

### 6.1 The section

`ArchiveFiles` (tag id **6**) at `0x08D5BE28 … 0x08D5CDD8` = **4,016 B**, 42 children, all tag 1.
Each child is exactly:

```
tag 1                      8 B
  0x8000  len = 2×chars    UTF-16LE "maindata/<name>.rda"
  0x8000  len = 1          one byte, 0x00 in all 42
  END                      8 B
```

### 6.2 All 42 entries, in document order

| # | name | # | name |
|---:|---|---:|---|
| 0 | `maindata/cdlc01_graphics.rda` | 21 | `maindata/graphics_skins.rda` |
| 1 | `maindata/cdlc02_graphics.rda` | 22 | `maindata/graphics_ui.rda` |
| 2 | `maindata/cdlc03_graphics.rda` | 23 | `maindata/infotips.rda` |
| 3 | `maindata/config.rda` | 24 | `maindata/provinces_celtic.rda` |
| 4 | `maindata/de_de0.rda` | 25 | `maindata/provinces_roman.rda` |
| 5 | `maindata/dlc01_graphics.rda` | 26 | `maindata/script.rda` |
| 6 | `maindata/dlc01_provinces.rda` | 27 | `maindata/shaders.rda` |
| 7 | `maindata/dlc02_graphics.rda` | 28 | `maindata/shared_configs.rda` |
| 8 | `maindata/dlc03_graphics_01.rda` | 29 | `maindata/sound.rda` |
| 9 | `maindata/dlc03_graphics_02.rda` | 30 | `maindata/ui.rda` |
| 10 | `maindata/dlc03_provinces_01.rda` | 31 | `maindata/video.rda` |
| 11 | `maindata/dlc03_provinces_02.rda` | 32 | `maindata/zh_cn0.rda` |
| 12 | `maindata/en_us0.rda` | 33 | `maindata/zz_patchfiles_150.rda` |
| 13 | `maindata/fr_fr0.rda` | 34 | `maindata/zz_patchfiles_151.rda` |
| 14 | `maindata/graphics_celtic.rda` | 35 | `maindata/zz_patchfiles_152.rda` |
| 15 | `maindata/graphics_engine.rda` | 36 | `maindata/zz_patchfiles_160.rda` |
| 16 | `maindata/graphics_library.rda` | 37 | `maindata/zz_patchfiles_161.rda` |
| 17 | `maindata/graphics_misc.rda` | 38 | `maindata/zz_patchfiles_200.rda` |
| 18 | `maindata/graphics_portrait.rda` | 39 | `maindata/zz_patchfiles_210.rda` |
| 19 | `maindata/graphics_roman_celtic.rda` | 40 | `maindata/zz_patchfiles_300.rda` |
| 20 | `maindata/graphics_roman.rda` | 41 | `maindata/file_browse_patterns.rda` |

42/42 names match a file on disk (`os.path.isfile`), and the 42 `.rda` on disk are exactly these —
none missing, none extra.

The order is **not** alphabetical: `graphics_roman_celtic` precedes `graphics_roman`, and
`file_browse_patterns` is **last** although it sorts 5th. The rule that produces the order is
**UNKNOWN** (§13 Q8).

### 6.3 `LastArchiveFile`

| field | value |
|---|---|
| id | `0x8008` |
| offset | `0x08D5CDD8`, payload 66 B, padded to `0x08D5CE28` |
| value | `maindata/file_browse_patterns.rda` |

It **repeats `ArchiveFiles[41]`**, i.e. the last entry. Same shape as 1800 (where it repeats the last
of 38). 1 occurrence in the whole document.

### 6.4 `ArchiveFileIndex` == position in `ArchiveFiles` — proven

Two independent tests over all 452,477 records:

**Bounds test.** For every index `i`, `max(Position + CompressedSize)` over its records must be ≤ the
file size of `ArchiveFiles[i]`. At shift 0: **0 violations out of 42**. At shift −1: 21 violations.
Shift +1: 20. Shift −2: 19. Shift +2: 23. The mapping is uniquely determined.

**Semantic test.** Index 41 is `file_browse_patterns.rda` and holds exactly the 463
`filebrowsercache/*.dat` records — the `filebrowsercache/` root count is 463. Index 4 is `de_de0.rda`
and holds 14,790 `data/sound/...` records; 12/13/32 hold 14,791/14,762/14,760 more `data/sound/...`
records (`en_us0`, `fr_fr0`, `zh_cn0`). Index 26 `script.rda` holds 2,547 `data/script/...` records.

### 6.5 Is every index 0…41 used, and is any out of range?

| question | answer |
|---|---|
| distinct explicit values | **41**: 1 … 41 |
| value 0 present explicitly | **no — 0 occurrences** |
| values > 41 | **0** |
| records with the attribute absent | **1,389** |
| those 1,389 resolve to archive 0 | yes — see below |

Every one of the 1,389 absent-index records has a path under **`data/cdlc01/graphics/…`** (1,389/1,389,
prefix histogram of the absent set has exactly one entry), and their
`max(Position+CompressedSize)` = **2,404,297,603 ≤ 2,404,430,979** = `cdlc01_graphics.rda`. That
archive has **0** explicit records. So archive 0 is referenced **only** by omission.

`INFERRED`, but two independent supports: (a) path prefix and size bound both point at
`cdlc01_graphics.rda`; (b) 1800's reader rule is "absent `ArchiveFileIndex` means 0"
(`docs/anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md` §3.4, "omission rules"). The 117 reader's omission rule was **not** decompiled,
so treat "absent ⇒ 0" as inferred until §13 Q4 is closed. A reader must **not** default to −1 or throw.

---

## 7. `ResidentBuffers`

Section span `0x08D5CE28 … 0x08D5CE38`, **16 bytes**, byte-exact:

```
0x08D5CE28  00 00 00 00  07 00 00 00      tag 7  ResidentBuffers, size 0
0x08D5CE30  00 00 00 00  00 00 00 00      END
```

That is all: **`id 7` + `END`**. Zero children, zero attributes, zero embedded bodies.

Consistent with §3.3: `Flags & 4` (resident) is **0 records**, so nothing can point here. Compare
1800, whose `ResidentBuffers` section carries four embedded bodies. A 117 reader must accept an empty
`ResidentBuffers` and must not require `ResidentBufferIndex`/`Size`/`Buffer` attributes (117 has none
of the three).

---

## 8. `ifo_checksum.db`

### 8.1 The file

```
maindata\ifo_checksum.db   10 bytes
33 33 36 38 35 39 37 39 35 34      "3368597954"
```

ASCII decimal, **no** terminator, **no** newline, no BOM. Value = **3,368,597,954** (`0xC8D3A3C2`).

### 8.2 Scan of `Bin\Win64\Anno117.exe` (396,163,064 B, whole file, chunked `bytes.find`)

| needle | hits |
|---|---:|
| ASCII `3368597954` | **0** |
| UTF-16LE `3368597954` | **0** |
| u32 LE `C2 A3 D3 C8` | **1** @ file offset `0xC9DEB3D` (VA `0xCC1973D`, `.didata`) |
| u64 LE | 0 |

The single u32 hit is **not** a stored constant: it lands mid-instruction inside `.didata`, whose
bytes are code (`48 81 c2 b9 c8 c8 d2 …` reads as x86 prologue/mid-function). Treat it as coincidence;
the value is **not** embedded in the executable as text or as a data word.

### 8.3 What the executable *does* say about it

String scan (ASCII + UTF-16, whole file) found the reader and its log lines:

| string | encoding | VA |
|---|---|---|
| `maindata/ifo_checksum.db` | UTF-16LE | `0x5791672` |
| `[IFO] Failed to find ifo checksum in ifo_checksum.db` | ASCII | `0x57915B0` |
| `[IFO] Local ifo checksum: {} ({} files)` | ASCII | `0x5791570` |
| `ifo checksum: {}` | ASCII | `0x5791595` |
| `void __cdecl rdgs::CGUIDManager::CheckIfoFileIntegrityImpl(void)` | ASCII | `0x57915C8` |
| `rdgs::CGUIDManager::OnIfoFileIntegrityCheckComplete` | ASCII | `0x57916A8` |
| `ifo_checksum_debug.txt` | ASCII | `0x57916F8` |

(VA = section VA + file offset − raw pointer; `.tls$` maps file `0x053AB400` → VA `0x053AC000`.)

Read literally, the strings say: the engine **computes** a "local ifo checksum" over **N files**,
reports `Local ifo checksum: {} ({} files)`, and compares it with what it found in
`maindata/ifo_checksum.db`. The value in the file is therefore an **expected** value, produced at
build time, not stored in the exe. Anno 1800 ships **no** `ifo_checksum.db` (`maindata` there holds
only `file.db` and `checksum.db`), so this check is new in 117.

### 8.4 Status: UNKNOWN — and what would settle it

**UNKNOWN:** which files the checksum covers, and which hash/accumulation produces it. The strings do
not say, and the value is not in the exe, so no amount of string work settles it.

What would settle it (in order):
1. Decompile `rdgs::CGUIDManager::CheckIfoFileIntegrityImpl`. Locate it by the xref to the ASCII
   `"void __cdecl rdgs::CGUIDManager::CheckIfoFileIntegrityImpl(void)"` at VA `0x57915C8` (this is a
   `__FUNCTION__`-style literal inside the function) or by the xref to the wide
   `maindata/ifo_checksum.db` at `0x5791672`. Requires an Anno117.exe Ghidra project — none exists
   yet in `%TEMP%\opencode\annore` (that project holds `Anno1800.exe`).
2. Read the file-enumeration loop (the `*.cfg` and `.fc` glob literals sit in the same string block,
   immediately before the wide `maindata/ifo_checksum.db`) and the accumulator, then reproduce it
   over `maindata`.
3. Reproduce the value offline. Only then may the coverage be *named*.

Do **not** assume it covers `.ifo` files, `file_h.db`, or the `.rda` set: nothing observed supports
any of those.

---

## 9. Structure map

### 9.1 Regions, offset 0 → EOF

```
0x00000000  ┌ ArchiveMap tag (id 2), size 0                             8 B
0x00000008  │ FileMap tag (id 3), size 0
            │   452,477 × { 0x8000 key(8) ; tag 1 { FileName … } END }
0x08D5BDF0  │ FileMap END                                              8 B
0x08D5BDF8  ├ FileTree tag (id 4)                                       48 B
0x08D5BE00  │   FileMap (id 3) empty → END
0x08D5BE10  │   PathMap (id 5) empty → END
0x08D5BE20  │   FileTree END
0x08D5BE28  ├ ArchiveFiles tag (id 6)                                4,016 B
            │   42 × { tag 1 { 0x8000 name(56…66) ; 0x8000 byte(1) } END }
0x08D5CDD0  │   ArchiveFiles END
0x08D5CDD8  ├ 0x8008 LastArchiveFile, 66 B → padded                  80 B
0x08D5CE28  ├ ResidentBuffers tag (id 7), size 0 → END                16 B
0x08D5CE38  ├ ArchiveMap END                                            8 B
0x08D5CE40  └ document root END                                         8 B
0x08D5CE48  ┌ tag dictionary: u32 6 | 6×u16 ids | 65 B of names        81 B
0x08D5CE99  │ 7 B padding
0x08D5CEA0  ├ attribute dictionary: u32 8 + 8×u16 + names            126 B
0x08D5CF1E  │ 2 B padding
0x08D5CF20  └ footer: 0 | 3550039 | 0x08D5CE48 | 0x08D5CEA0 | 8 | 0xFFFFFFFD   24 B
0x08D5CF38    EOF = 148,229,944
```

The `FileTree` and `PathMap` sections exist as **empty stubs**: `FileTree` contains an empty `FileMap`
and an empty `PathMap`. The real tree is the flat `ArchiveMap > FileMap` at offset 8. The stubs are
why `FileTree`/`PathMap` still get ids 4 and 5 even though the file data is flat.

### 9.2 First 40 chunks (stream order, `id 0` = END)

| offset | size | id | kind | | offset | size | id | kind |
|---:|---:|---|---|---|---:|---:|---|---|
| `0x00000000` | 0 | `0x0002` | tag ArchiveMap | | `0x00000360` | 0 | `0x0000` | end |
| `0x00000008` | 0 | `0x0003` | tag FileMap | | `0x00000368` | 8 | `0x8000` | attr key |
| `0x00000010` | 8 | `0x8000` | attr key | | `0x00000378` | 0 | `0x0001` | tag None |
| `0x00000020` | 0 | `0x0001` | tag None | | `0x00000380` | 128 | `0x8001` | FileName |
| `0x00000028` | 348 | `0x8001` | FileName | | `0x00000408` | 4 | `0x8002` | ArchiveFileIndex |
| `0x00000190` | 4 | `0x8002` | ArchiveFileIndex | | `0x00000418` | 8 | `0x8003` | Position |
| `0x000001A0` | 8 | `0x8003` | Position | | `0x00000428` | 8 | `0x8004` | CompressedSize |
| `0x000001B0` | 8 | `0x8004` | CompressedSize | | `0x00000438` | 8 | `0x8005` | UncompressedSize |
| `0x000001C0` | 8 | `0x8005` | UncompressedSize | | `0x00000448` | 8 | `0x8006` | ModificationTime |
| `0x000001D0` | 8 | `0x8006` | ModificationTime | | `0x00000458` | 0 | `0x0000` | end |
| `0x000001E0` | 0 | `0x0000` | end | | `0x00000460` | 8 | `0x8000` | attr key |
| `0x000001E8` | 8 | `0x8000` | attr key | | `0x00000470` | 0 | `0x0001` | tag None |
| `0x000001F8` | 0 | `0x0001` | tag None | | `0x00000478` | 204 | `0x8001` | FileName |
| `0x00000200` | 262 | `0x8001` | FileName | | `0x00000550` | 4 | `0x8002` | ArchiveFileIndex |
| `0x00000310` | 4 | `0x8002` | ArchiveFileIndex | | `0x00000560` | 8 | `0x8003` | Position |
| `0x00000320` | 8 | `0x8003` | Position | | `0x00000570` | 8 | `0x8004` | CompressedSize |
| `0x00000330` | 8 | `0x8004` | CompressedSize | | `0x00000580` | 8 | `0x8005` | UncompressedSize |
| `0x00000340` | 8 | `0x8005` | UncompressedSize | | `0x00000590` | 8 | `0x8006` | ModificationTime |
| `0x00000350` | 8 | `0x8006` | ModificationTime | | `0x000005A0` | 0 | `0x0000` | end |
| | | | | | `0x000005A8` | 8 | `0x8000` | attr key |

### 9.3 Last 20 chunks

| offset | size | id | kind |
|---:|---:|---|---|
| `0x08D5CC78` | 1 | `0x8000` | attr (archive-entry byte) |
| `0x08D5CC88` | 0 | `0x0000` | end (entry) |
| `0x08D5CC90` | 0 | `0x0001` | tag None (entry) |
| `0x08D5CC98` | 60 | `0x8000` | attr (archive name) |
| `0x08D5CCE0` | 1 | `0x8000` | attr (archive-entry byte) |
| `0x08D5CCF0` | 0 | `0x0000` | end |
| `0x08D5CCF8` | 0 | `0x0001` | tag None |
| `0x08D5CD00` | 60 | `0x8000` | attr (archive name) |
| `0x08D5CD48` | 1 | `0x8000` | attr (archive-entry byte) |
| `0x08D5CD58` | 0 | `0x0000` | end |
| `0x08D5CD60` | 0 | `0x0001` | tag None (entry 41) |
| `0x08D5CD68` | 66 | `0x8000` | attr `maindata/file_browse_patterns.rda` |
| `0x08D5CDB8` | 1 | `0x8000` | attr `00` |
| `0x08D5CDC8` | 0 | `0x0000` | end |
| `0x08D5CDD0` | 0 | `0x0000` | end (ArchiveFiles) |
| `0x08D5CDD8` | 66 | `0x8008` | **LastArchiveFile** |
| `0x08D5CE28` | 0 | `0x0007` | tag ResidentBuffers |
| `0x08D5CE30` | 0 | `0x0000` | end (ResidentBuffers) |
| `0x08D5CE38` | 0 | `0x0000` | end (ArchiveMap) |
| `0x08D5CE40` | 0 | `0x0000` | end (document root) → `0x08D5CE48` = tag table |

### 9.4 Invariants the walk satisfies

| invariant | result |
|---|---|
| stream ends exactly at `u32 @ -16` | exact (`0x08D5CE48`) |
| walked nodes + 1 == `u32 @ -20` | exact (3,550,039) |
| every chunk's `size` field `& 7` accounted by 8-byte padding, no gap | every chunk starts at `off + 8 + align(size)`; the last lands exactly on `0x08D5CE48`, so the stream covers `0 … tags_offset` with no hole |
| `id 0` ⇒ size 0 | 452,527/452,527 |
| tag chunk ⇒ size 0 | 452,526/452,526 |
| every `id` in the stream is either 0, 1, `0x8000`, a dictionary tag id, or a dictionary attribute id | yes — `tag_hist` has exactly `{1,2,3,4,5,6,7}`, `attr_hist` exactly `{0x8000…0x8008}`, and both totals equal the walked counts |
| high 16 bits of the id word (`+6`) are 0 in every chunk | yes — a non-zero high half would make `ident` a different value and would appear as an extra key in `tag_hist`/`attr_hist` (none), or would break the `ident == 0` level close (the stream would not land on the tag table). There is no type byte anywhere. |

---

## 10. `index-roots.csv`

`docs/anno117/index-roots.csv` — 483 rows + header, derived from the same walk.

| column | definition |
|---|---|
| `root` | first path component: `data`, `shared`, `filebrowsercache` |
| `prefix` | first **two** components joined by `/` (`data/base`, `shared/dlc03`, `filebrowsercache/<hash>.dat`) |
| `files` | number of records with that prefix |
| `bytes` | Σ `UncompressedSize` of those records |

Totals reconcile: Σ `files` = **452,477**, Σ `bytes` = **173,867,010,399** (both equal §0).
The 463 `filebrowsercache/` rows are one row each because each prefix is a unique `.dat` path.

Top rows:

```csv
root,prefix,files,bytes
data,data/base,121478,67280388752
data,data/dlc03,119562,39889157379
data,data/sound,88807,3077336553
data,data/shaders,34917,14316078447
shared,shared/base,32315,2543617663
data,data/ui,20257,31658933730
shared,shared/dlc03,10760,1734398719
```

---

## 11. Corrections to earlier notes

1. **`FORMAT-SURVEY.md` §3, "records 452,477 (all live)"** — wrong. 452,477 is the *record* count;
   **22,836** of them carry `Flags = 8` (tombstones), so **429,641 are live**. The same table's
   `Flags: 8 ×22,836` line is correct and contradicts "all live".
2. **`filedb_layout_probe.py`, line `unknown (u32@-28)`** — not a footer field. At `-28` sits the tail
   of the attribute name table (`'e'`, `00`, `00`, `00` = `0x65`). The 24-byte footer starts at `-24`.
   The 1800 run printed `0x0` only because that file's name table ends exactly at `len-28`.
3. **Tag ids start at 2, and tag 1 is used 452,519 times without a dictionary entry.** Any 117 reader
   must accept `id 1` (the "None" container) and `0x8000` (the node key / archive name) as structural
   ids that are absent from both dictionaries.
4. **`Flags & 1` is the compression bit** — proven, not inferred: the 341 records with `Flags & 1` are
   exactly the 341 records with `CompressedSize < UncompressedSize`.
5. **`ArchiveFileIndex` absent is not an error and not "unknown"** — it resolves to archive 0
   (`cdlc01_graphics.rda`), 1,389 records, all `data/cdlc01/graphics/…`.
6. **`ResidentBuffers` is empty** and `Flags & 4` is 0 records: a 117 reader must not require the
   `ResidentBufferIndex` / `Size` / `Buffer` attributes at all.

---

## 12. Evidence index

| claim | source |
|---|---|
| footer words `-24 … -4` | `u32` reads at `size-24 … size-4`; hexdump `0x08D5CF20…0x08D5CF38` |
| `-28` is a string tail | hexdump `0x08D5CF18…0x08D5CF20` = `65 46 69 6C 65 00 00 00`; `names_end = 0x08D5CF1E` |
| dictionaries, ids, names | hexdump `0x08D5CE48` (81 B) and `0x08D5CEA0` (126 B) |
| ids by first use | first-occurrence offsets per id, sorted (§2.3) |
| 6 emission orders | mask histogram over 452,477 records; `order_sig` counter |
| every record field | full walk, §0.1 loop, 4,002,565 chunks |
| FNV-1a64 452,477/452,477 | recompute per record from the UTF-8 of `FileName` |
| `ArchiveFiles` 42 entries | raw hex of `0x08D5BE28…0x08D5CDD8` decoded chunk by chunk |
| index↔archive mapping | 42 size bounds + shift test (−2…+2) + per-index path prefixes |
| `ResidentBuffers` bytes | hexdump `0x08D5CE28…0x08D5CE38` |
| `ifo_checksum.db` 10 bytes | file read |
| exe scans | whole-file chunked `bytes.find` for ASCII / UTF-16LE / u32 LE / u64 LE |
| exe strings | `Anno117.exe` `.tls$` raw range, offsets `0x5790995`, `0x5790A72`, `0x5790AF0` |
| path histograms, CSV | the same walk, aggregated in memory |

Reproduce: `python -I walk_index.py "<install>\maindata\file_h.db" walk117.json "<install>\maindata"`
(≈19 s). Cross-check with `python -I tools\FileDbDiff\filedb_layout_probe.py --profile 117
--list-ids`, which must print `node count → exact`, `content ends … → exact`, `FileName records
452,477`, `Flags & 8 tombstones 22,836`.

---

## 13. Open questions

| # | question | what would settle it |
|---|---|---|
| Q1 | Why do `FileTree` and `PathMap` exist as empty stubs? Is the flat `FileMap` a 117 optimisation, or a build flag? | The writer, or the 117 engine's `CFileTree_ReadSections` equivalent (`rdgc::CGameClient::InitRDAFileSystem`), decompiled. |
| Q2 | What is the 1-byte second `0x8000` in every `ArchiveFiles` entry? All 42 are `0x00`, so it cannot be an index. | The `ArchiveFiles` reader in `Anno117.exe`; the 1800 analogue reads 0x28-byte elements (`ENGINE-BOOT-ORDER` §2). |
| Q3 | What does footer `-8 = 8` mean? | The writer. Same value in 1800, never decoded. |
| Q4 | Is "absent `ArchiveFileIndex` ⇒ 0" the 117 engine's rule, or a coincidence of this build? | `FileDb_*`/`CFileTree_*` equivalents in `Anno117.exe`, or a build with a non-zero-index record omitted. |
| Q5 | Why does one record (`data/dlc01/provinces/roman/islands/pool/roman_dlc01_island_medium_01/_gamedata/…/activemapimage.png`, archive 6) carry only `FileName`, `ArchiveFileIndex`, `ModificationTime` — no `Position`/sizes, no `Flags`? | Same: the record writer. Hypothesis (unproven): a runtime-generated file the build knows about but does not ship. |
| Q6 | Why do the 12 `benchmark*.a8s\|*` records omit `ModificationTime` and `Flags`? | The writer. They are the only mask-31 records. |
| Q7 | `Flags & 2` — 0 records; what is it in 117? | The engine's flag consumer. |
| Q8 | What determines `ArchiveFiles` order (not alphabetical, `file_browse_patterns` last)? | The build tool, or the engine's archive-open order. |
| Q9 | What does `ifo_checksum.db` cover, and which hash produces `3368597954`? | §8.4: decompile `rdgs::CGUIDManager::CheckIfoFileIntegrityImpl`. |
| Q10 | Does the engine treat the `0x8000` key as a lookup key at runtime, or only as a write-side index? | `CFileTree_Load` equivalent in `Anno117.exe`. |
| Q11 | Why does Σ `UncompressedSize` exceed the archive's on-disk size for some archives (idx 40: 18,732,955,652 vs 18,074,594,108 B) when only 341 records are flagged compressed? | Per-archive accounting against the RDA block table (`01-CONTAINER`): duplicate storage of the same bytes, or block-level compression the index does not flag. |
