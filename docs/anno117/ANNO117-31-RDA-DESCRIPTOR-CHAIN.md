# Anno 117 — the `.rda` 32-byte descriptor chain, validated on all 42 archives

Game: 117        Topic: data
Status: current
Last verified: 2026-11-09 (mtime)
Supersedes: -        Superseded by: -
Offline measurement of the shipped containers in

```
C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\maindata
```

(42 × `.rda`, 200,371,251,318 bytes total, 2026-11-09). Every number below is a fresh walk of
the shipped bytes with a parser written for this task
(`docs\anno117\scripts\rda_descriptor_probe.py`); it does **not** call the project reader, the
1800 documentation or any previous script. The install was opened `rb` only. No archive was written,
extracted or copied. Binary Ninja was not opened; the "one `read 0x20`" fact is taken as given from
[`RE-NAMES.md`](ANNO117-38-RE-NAMES.md) (`rda_read_descriptor 0x14830aa30`), not re-derived here.

Scope: **the descriptor chain only** — where it starts, how the next descriptor is located, how it
ends, and what its 32 bytes mean. The 560-byte directory entry is used as corroboration (it must
parse at the offset the descriptor implies) but its own field labels are
[`01-CONTAINER.md`](ANNO117-01-CONTAINER.md) §4's subject, not re-established here.

---

## 0. Result in one paragraph

A V2.2 archive is a 792-byte header followed by an **interleaved** sequence: block payload, then that
block's directory, then that block's 32-byte descriptor. The header's `u64` at `+0x310` is the offset
of the **first descriptor**. Each descriptor locates the next one through a single `u64` at
**record `+0x18`**, which is strictly greater than its own offset on **24,023/24,023** records. The
chain terminates when that field equals the **file size** — measured on **42/42** archives, where the
final descriptor occupies exactly the last 32 bytes of the file. No sentinel record exists: **0** of
24,023 records are all-zero, and **0** records have `next == 0`, `next == self`, `next < self` or
`next > file size`. The field mapping is `{u32 flags @+0x00, u32 entryCount @+0x04, u64 size @+0x08,
u64 size @+0x10, u64 next @+0x18}`, where `entryCount × 560 == size @+0x08 == size @+0x10` on
**24,023/24,023** records and no other field placement reproduces the chain (**+0/+8/+16: 0/42
archives complete; +24: 42/42**). The two size fields are **equal on every record in the build**, so
which one is "stored" and which is "uncompressed" is **not resolvable from 117 data** (§6).

---

## 1. What was measured, with what

| pass | tool | scope |
|---|---|---|
| descriptor walk + field tests | `docs\anno117\scripts\rda_descriptor_probe.py` | **42/42 archives**, 24,023 records, 489,576 directory entries |
| targeted checks (header, flag 8, empty blocks, last descriptor, name-offset accidents, candidate `next` fields) | `docs\anno117\scripts\rda_descriptor_checks.py` | **42/42 archives**, same 24,023 records |
| aggregation of the two outputs | `docs\anno117\scripts\rda_descriptor_aggregate.py` | 42 archive rows |

Raw outputs (checked in, machine-readable):

- `docs\anno117\audit\rda-descriptor-chain.json` — per-archive walk + population totals
- `docs\anno117\audit\rda-descriptor-chain.csv` — one row per archive
- `docs\anno117\audit\rda-descriptor-checks.json` — the targeted checks
- `docs\anno117\audit\rda-descriptor-aggregate.json` — totals and histograms

The descriptor is read by the game with a single 32-byte read at the position taken from header
`+0x310` (`rda_read_descriptor 0x14830aa30`, [`RE-NAMES.md`](ANNO117-38-RE-NAMES.md) line 17; given). The
walk here uses the same 32-byte stride and does not need that function: the stride is proven
independently in §1.1.

### 1.1 The 32-byte stride is proven by a byte budget that closes to 0

For every archive:

```
bytes(file) = 792 (header)
            + Σ member bytes        (entry +528, over entries in non-tombstone blocks)
            + Σ member padding      (descriptor-implied region length − member bytes)
            + Σ directory bytes     (descriptor +8/+16 size field, read before the descriptor)
            + 32 × descriptors
```

| component | bytes | source |
|---|---:|---|
| member bytes | 199,785,315,023 | 466,329 entries in non-tombstone blocks |
| member padding | 310,971,735 | `dir_start − region_start − Σ member` per block |
| directories | 274,162,560 | `24,023` records' size field (+8/+16, equal); `= entryCount × 560` on all |
| descriptors | 768,736 | `32 × 24,023` |
| headers | 33,264 | `792 × 42` |
| **computed total** | **200,371,251,318** | |
| **sum of 42 file sizes** | **200,371,251,318** | `os.path.getsize` |
| **delta** | **0** | `budget_delta` = 0 on **42/42** archives |

A stride other than 32 (or a size/count field read from the wrong offset) leaves a non-zero delta
on at least one archive. `rda-descriptor-aggregate.json` → `budget_delta_all: []`.

---

## 2. The record, field by field

```
+0x00  u32   flags
+0x04  u32   entryCount
+0x08  u64   size A        \ equal on 24,023/24,023 records
+0x10  u64   size B        /  (labels INFERRED, see §6.1)
+0x18  u64   next descriptor offset
         = 32 bytes
```

Raw records, read at the offsets the chain gives (hex on the left, decoded on the right):

```
config.rda                 size 170,847,848   descriptor @ 170,847,816  (= size − 32)
  00 00 00 00 c2 00 00 00 60 a8 01 00 00 00 00 00
  60 a8 01 00 00 00 00 00 68 ee 2e 0a 00 00 00 00
  flags=0 count=194 sizeA=108,640 sizeB=108,640 next=170,847,848 (== size)
  dir_start = 170,847,816 − 108,640 = 170,739,176 ; 194 × 560 = 108,640

graphics_ui.rda            size 724,844,135   descriptor @ 792 (first), zero-entry block
  00*24  ff 80 00 00 00 00 00 00
  flags=0 count=0 sizeA=0 sizeB=0 next=33,023

file_browse_patterns.rda   size 10,623,840    descriptor @ 10,623,808 (= size − 32)
  00 00 00 00 cf 01 00 00 d0 f4 03 00 00 00 00 00
  d0 f4 03 00 00 00 00 00 60 1b a2 00 00 00 00 00
  flags=0 count=463 sizeA=259,280 sizeB=259,280 next=10,623,840 (== size)
  463 × 560 = 259,280

zz_patchfiles_300.rda      size 18,074,594,108  descriptor @ 792 (first), zero-entry block
  00*24  38 03 00 00 00 00 00 00
  flags=0 count=0 sizeA=0 sizeB=0 next=824
```

Note the zero-entry descriptors (`graphics_ui.rda`, `zz_patchfiles_300.rda`): they are **not**
all-zero records — their `next` is set. That is why a zero record is not a terminator (§3.2).

### 2.1 Which field is the count, and which is the size — measured, not assumed

Test 1 — `entryCount × 560 == size`. Every 4-byte offset was tried as the count and every 8-byte
offset as the size, over all 24,023 records:

| count field | size field | records where `size == count × 560` |
|---|---|---:|
| **+0x04** | **+0x08** | **24,023 / 24,023** |
| **+0x04** | **+0x10** | **24,023 / 24,023** |
| +0x04 | +0x18 (`next`) | 0 / 24,023 |
| +0x00 (flags) | any | 446 / 24,023 (only the 446 zero-entry blocks) |
| +0x08, +0x10, +0x0C, +0x14, +0x1C | any | 446 / 24,023 at best |

So `entryCount` is at **+0x04**, the size fields are **+0x08 and +0x10**, and `+0x18` is never the
size. The full matrix is `field_combo_matches` in `rda-descriptor-chain.json`.

Test 2 — the chain itself. Walk from the first descriptor using each candidate `u64` as the next
offset, requiring `size == count × 560` at every step, and count archives that end exactly at EOF:

| candidate "next" field | archives that complete | records visited |
|---|---:|---:|
| `+0x00` (flags/count as u64) | **0 / 42** | 84 total (breaks immediately: value ≫ file size) |
| `+0x08` (size A) | **0 / 42** | 90 total (drops below the 792-byte header) |
| `+0x10` (size B) | **0 / 42** | 90 total |
| **`+0x18`** | **42 / 42** | 24,065 = 24,023 records + 42 EOF checks |

`rda-descriptor-checks.json` → `next_field_candidates`.

### 2.2 flags — only two values exist in the build

| value | records | behaviour |
|---:|---:|---|
| `0` | **776** | normal block; 446 of them have `count == 0` |
| `8` | **23,247** | tombstone; every one has `count == 1`, `sizeA == sizeB == 560`, the four entry `u64` fields zero, and a non-empty UTF-16 path in the entry (**23,247/23,247**) |
| `1`, `2`, `4`, any other | **0** | absent from all 24,023 records |

The flag-8 rule was re-measured here on all 23,247 blocks, not copied: `flag8_ok = 23,247`,
`flag8_bad = []`. The count/field test above already rules out flags as a chain terminator.

### 2.3 Descriptor ranges

| quantity | min | max | where the max is |
|---|---:|---:|---|
| `entryCount` | 0 | 52,875 | `dlc03_provinces_02.rda` descriptor @ 13,821,337,314 |
| `sizeA` / `sizeB` | 0 | 29,610,000 | same record (`52,875 × 560`) |
| `next` | 824 | 28,078,532,503 | `graphics_roman.rda` (last record → file size) |

`csize == usize` on **24,023/24,023** records (`csize_ne_usize: []`).

---

## 3. Chain location and termination

### 3.1 Start

`u64` at header `+0x310` (offset 784). All 42 values are inside `[792, size)` (42/42). In **8**
archives the value is exactly `792`; in **34** it is later — from 42,384 (`graphics_engine.rda`) to
19,619,639,468 (`dlc03_graphics_02.rda`) — and the bytes from 792 to the first descriptor are either
zero padding or an earlier descriptor/payload.

### 3.2 Next descriptor

`next = u64 at record + 0x18`. Measured invariants over all 24,023 records:

| test | result |
|---|---|
| `next > current offset` | **24,023 / 24,023** (strictly forward → no loop, no revisit) |
| `next == current offset` | **0** |
| `next < current offset` | **0** |
| `next == 0` | **0** |
| `next > file size` | **0** |
| `next == file size` (last record only) | **42 records = 1 per archive** |
| records that are all-zero | **0 / 24,023** |

Because the chain is strictly increasing, every descriptor offset is distinct and every archive's
chain is a simple path from the header's start offset to EOF. The walk was guard-limited at
`size / 32` records; no guard ever fired (`end_kind` is `next==filesize` on 42/42).

### 3.3 Termination — the rule, and the alternatives it falsifies

**Rule (holds on 42/42):** after reading the descriptor at `off`, set `off = next`; if
`off == fileSize`, stop. There is no sentinel record — the walk ends at end-of-file, and the last
descriptor is the last 32 bytes of the file.

| check | result |
|---|---|
| chain ended by `next == fileSize` | **42 / 42** |
| last descriptor at `size − 32` | **42 / 42** (`last_desc_not_at_eof: []`) |
| last record's `next == size` | **42 / 42** |
| chain ended by a zero record | **0 / 42** (0 all-zero records exist) |
| chain ended by a flag bit | **0 / 42** (only flags 0 and 8; 23,247 flag-8 blocks are mid-chain) |
| chain length from a header count | impossible: header has **no non-zero byte outside** `[0x00,0x13)` and `[0x310,0x318)` in any of the 42 files |
| chain ended by a backward/self offset | **0 / 42** |

The header check is a full scan of bytes `0x13..0x30F` in all 42 files
(`header_nonzero_outside_magic_and_0x310: []`), so there is no descriptor count or sentinel offset
hidden in the header.

A zero-entry descriptor is a normal link, not a terminator: 446 of them exist, and their `next` is
always `> off` (`+32` in 291 cases, larger in the other 155 — a zero-entry block is followed by the
next block's payload+directory). This is why "zero record stops the walk" fails: the record that
would look "empty" still carries its `next`.

---

## 4. The 1800-paper hypotheses, tested against 117 data

The 1800 container documentation was used **only as a list of candidate field meanings**
(`docs\anno1800\ANNO1800-01-CONTAINERS-FILEDB.md` §1, `docs\anno1800\ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md`
§3.1; same struct as `RdaDirectory.cs:22-29`). Every candidate was tested against the 117 bytes.

| # | hypothesis | test | result |
|---|---|---|---|
| 1 | record is 32 bytes, `{u32 flags, u32 count, u64 stored, u64 uncompressed, u64 next}` | 24,023 records + byte budget | **passes** (§1.1, §2.1) |
| 2 | next descriptor at `+0x18` | candidate-field chain walk | **passes**: +24 42/42; +0/+8/+16 0/42 |
| 3 | chain ends when offset reaches file size | 42 walks + last-descriptor position | **passes**: 42/42, last record at `size−32` |
| 4 | a field is a **name offset** (RDA-v1 style name table) | every `u32`/`u64` field tested as an offset into the file, then checked for a printable UTF-16 path containing `/` | **falsified**: 194,486 in-range field instances, 4 readable-looking hits (2 byte positions) in **1** record, all explained as the size value landing inside payload (§4.1) |
| 5 | a descriptor field is a **timestamp** | each field tested against the observed entry-mtime window 1,424,772,280 … 1,792,399,084 | **falsified**: `flags`/`count`/sizeA/sizeB hits **0**; `next` hits 22/24,023 (coincidence) |
| 6 | `stored != uncompressed` somewhere | compare the two size fields | **falsified for this build**: equal on 24,023/24,023 |
| 7 | a flag bit means compressed / encrypted / resident | flag histogram over 24,023 records | **not exercised**: bits 1, 2 and 4 are **never set**; only 0 and 8 occur |
| 8 | sizes "sum plausibly" | per-archive byte identity | **passes**: delta 0 on 42/42, total delta 0 |

### 4.1 The one "readable string" hit, and why it is not a name pointer

`file_browse_patterns.rda`, descriptor at `10,623,808`: `sizeA = sizeB = 259,280`. That value is
forced by `entryCount = 463` (`463 × 560`), and it happens to point into a member payload whose
bytes are UTF-16 text (`/cache/windx12/0fa81…`). The same 8 bytes are hit twice because `+0x08` and
`+0x10` are equal. So:

- field instances tested: `24,023 × 12 = 288,276` (8 × u32, 4 × u64 per record);
- field values landing inside `[1, size)`: **194,486**;
- values where a printable UTF-16 string with `/` can be read: **4 instances = 2 byte positions**,
  in **1 of 24,023** records, and the value is already explained by `entryCount × 560`.

Per-field counts (`rda-descriptor-chain.json` → `name_hits`, `[in_range, readable]`):

| field | u32 | u64 |
|---|---|---|
| `+0x00` | 23,247 / 0 | 2,621 / 0 |
| `+0x04` | 23,577 / 0 | — |
| `+0x08` | 23,577 / 1 | 23,577 / 1 |
| `+0x0C` | 0 / 0 | — |
| `+0x10` | 23,577 / 1 | 23,577 / 1 |
| `+0x14` | 0 / 0 | — |
| `+0x18` | 23,995 / 0 | 23,981 / 0 |
| `+0x1C` | 2,757 / 0 | — |

There is no name-offset field in a 117 descriptor: paths live inline in the 560-byte directory
entries, and **489,576/489,576** entries parsed as valid NUL-terminated UTF-16 with a zero tail.

---

## 5. Corroboration from the entry side (why the descriptor decode is not self-confirming)

The descriptor's `count`/`size` fields are only meaningful if the directory they describe really
parses at `descriptorOffset − size`. Independent checks:

| check | result |
|---|---|
| directory payload parses as exactly `count` × 560-byte entries | **24,023 / 24,023** blocks (`path_bad = 0`, 489,576 entries) |
| every entry's path field is a 2-byte-aligned NUL-terminated zero-tailed UTF-16 string | **489,576 / 489,576** |
| every sized entry's `[+520, +520 + +528)` lies inside `[previous descriptor end, this directory start)` and positions ascend in directory order | **466,328 / 466,328** sized entries (`region_bad = 0`, `ascending_bad_archives = 0`) |
| first entry of every non-empty block starts with a known root (`data/`, `shared/`, `filebrowsercache/`) | **23,577 / 23,577** non-empty blocks (`data/` 23,553, `shared/` 23, `filebrowsercache/` 1; 0 empty, 0 other) |
| zero-length entries in non-tombstone blocks | **1** — `dlc01_provinces.rda`, `…/roman_dlc01_island_medium_01/activemapimage.png`, position 0, stored 0, mtime 1,782,237,658 |
| entries in non-tombstone blocks | 466,329 (= 489,576 − 23,247 tombstone entries) |
| `+0x08` size equals `entryCount × 560` for non-empty blocks | 23,577 / 23,577 |

The one zero-length member explains why "entries with non-zero size" is 466,328 while "entries in
live blocks" is 466,329 — the same off-by-one that
[`01-CONTAINER.md`](ANNO117-01-CONTAINER.md) §4.3 describes. It is a data fact, not a parse failure.

---

## 6. Unknown / unproven

### 6.1 Which size field is "stored" and which is "uncompressed"

`+0x08` and `+0x10` are **equal on 24,023/24,023** records, for every archive. The 117 bytes
therefore cannot distinguish them; the assignment `+0x08 = stored`, `+0x10 = uncompressed` is
**INFERRED** from the 1800 struct and from `RdaDirectory.cs`, not measured. Any 117 consumer that
reads both must accept that either label is unproven; a consumer that needs "the stored size" is
safe only because they are equal here.

### 6.2 Flag bit meanings

Only `0` and `8` occur. The 117 project reader calls bit `2` "encrypted"
(`src\IslandEditor.Formats\Archive\RdaBlockFlags.cs`) while the 1800 documentation calls 1800's bit
`2` "verify checksum after decompress" (`READER-CONTAINER-AND-TINT.md:156`). **Neither is testable
on 117 shipped data**, because no 117 block sets bit 1, 2 or 4. Do not carry either mapping into
117 code as a measurement; it is a compatibility assumption until a block with that bit is found.

### 6.3 The 446 zero-entry descriptors

Measured: `entryCount == 0`, `sizeA == sizeB == 0` on **446/446**. Their `next` advances by exactly
32 on 291, and by a larger amount (592 … 3,670,237,828) on 155. Purpose is **UNKNOWN**; "reserved
slot for a later patch" remains **INFERRED**. They are not terminator records (§3.3).

### 6.4 Descriptor `next` semantics at the byte level

The chain proves `next` is the offset of the next descriptor. Whether the writer also treats it as
"end of this block's region" cannot be decided from reading only; the two coincide because the next
descriptor immediately follows the next block's directory. Nothing here establishes the writer's
intent.

### 6.5 What was not attempted

- No binary work: the single `read 0x20` and the cursor update are taken from
  [`RE-NAMES.md`](ANNO117-38-RE-NAMES.md) and [`01-CONTAINER.md`](ANNO117-01-CONTAINER.md) §2, not re-derived.
- No member extraction and no decompression test: the descriptor walk needs neither, and
  `01-CONTAINER.md` §5 already covers stored-vs-deflated with 247 extracted members. Here the
  compressed/uncompressed question is settled only at the directory level (equality on all
  records; flags 1/2 absent).
- The 560-byte entry layout (offsets 520/528/536/544, the reserved last 8 bytes) was used, not
  re-derived; §5 checks only that it parses consistently at the descriptor-implied offset.
- Archive load order and the merged view are out of scope.

---

## 7. Per-archive summary

All 42 archives: chain ended at `next == fileSize`, last descriptor at `size − 32`, delta 0,
0 zero records, 0 field violations.

Distribution of blocks (descriptors) per archive:

| blocks | archives |
|---:|---:|
| 1 | 7 |
| 2 | 7 |
| 4 | 2 |
| 6 | 2 |
| 9 | 1 |
| 10 | 1 |
| 11 | 10 |
| 12 | 3 |
| 16 | 1 |
| 62 | 2 |
| 65 | 1 |
| 84 | 1 |
| 101 | 1 |
| 251 | 1 |
| 2,698 | 1 |
| 20,478 | 1 |

Extremes: fewest `config.rda`, `dlc01_provinces.rda`, `dlc03_graphics_02.rda`,
`file_browse_patterns.rda`, `infotips.rda`, `provinces_celtic.rda`, `provinces_roman.rda` at 1
descriptor each; most `zz_patchfiles_200.rda` at 20,478. First descriptor at 792 in 8 archives,
later in 34.

Totals: **42 archives, 24,023 descriptors, 489,576 entries, 466,329 entries in non-tombstone
blocks, 23,247 tombstones, 446 zero-entry descriptors, 42/42 clean terminations.**

The 42 individual rows (blocks, raw/live entries, flag histogram, end condition, last `next`,
bad-count counters, budget delta) are in `docs\anno117\audit\rda-descriptor-chain.csv`; the
per-archive JSON has the same data plus the field-test counters.

---

## 8. Reproducing every number

All commands run from the repository root, with the game installed at its Steam path. Scripts are
checked in under `docs\anno117\scripts\` and write only to `docs\anno117\audit\`. Nothing outside
`docs\` is created or modified.

```powershell
cd C:\Users\vadim\Desktop\IslandEditor-Old

# full walk of all 42 archives: chain, fields, entries, budget
python -I docs\anno117\scripts\rda_descriptor_probe.py
#   -> docs\anno117\audit\rda-descriptor-chain.json
#   -> docs\anno117\audit\rda-descriptor-chain.csv
#   prints one line per archive + the population totals

# targeted checks: header bytes, flag-8 rule, empty blocks, last descriptor,
# candidate 'next' fields, name-offset accidents
python -I docs\anno117\scripts\rda_descriptor_checks.py
#   -> docs\anno117\audit\rda-descriptor-checks.json

# histograms and totals over the walk
python -I docs\anno117\scripts\rda_descriptor_aggregate.py
#   -> docs\anno117\audit\rda-descriptor-aggregate.json
```

Which command produces which number:

| number | produced by |
|---|---|
| 42 archives, 200,371,251,318 bytes | `rda_descriptor_probe.py` (`total.archives`, `total.size_sum`; also `Get-ChildItem` on `maindata\*.rda`) |
| 24,023 descriptors, 42/42 `next==filesize` | `rda_descriptor_probe.py` (`total.blocks`, `total.chain_end_ok`) |
| flags `{0:776, 8:23,247}`, 446 empty | `rda_descriptor_probe.py` (`total.flag_hist`, `total.empty_blocks`) |
| `size == count×560` 24,023/24,023 | `rda_descriptor_probe.py` (`total.usize_eq_count560_bad = 0`) |
| `+0x18` is the only working `next` (42/42 vs 0/42×3) | `rda_descriptor_checks.py` (`next_field_candidates`) |
| 0 all-zero records, 0 self/backward/overrun links | `rda_descriptor_probe.py` (`total.zero_records`, `next_eq_off`, `next_lt_off`, `next_gt_size`, `next_zero`) |
| last descriptor at `size−32` 42/42 | `rda_descriptor_checks.py` (`last_desc_at_eof = 42`) |
| no header field outside magic/`+0x310` | `rda_descriptor_checks.py` (`header_nonzero_outside_magic_and_0x310 = []`) |
| 194,486 in-range / 4 readable field instances | `rda_descriptor_probe.py` (`total.name_hits`) + `rda_descriptor_checks.py` (`path_accidents`) |
| timestamp-window hits (only `next`, 22) | `rda_descriptor_probe.py` (`total.ts_hits`) |
| 489,576 paths OK, 466,328 region/ascending OK, 1 zero-length | `rda_descriptor_probe.py` (`path_bad = 0`, `region_bad = 0`, `zero_length_entries`) |
| first-entry roots 23,553 `data/`, 23 `shared/`, 1 `filebrowsercache/` | `rda_descriptor_checks.py` (`first_entry_roots`) |
| flag-8 rule 23,247/23,247 | `rda_descriptor_checks.py` (`flag8_ok = 23247`, `flag8_bad = []`) |
| budget delta 0 on 42/42 | `rda_descriptor_probe.py` (`budget_delta` per archive; `total.budget_mismatch = []`, `total.budget_sum_delta = 0`) |
| blocks-per-archive histogram, extremes | `rda_descriptor_aggregate.py` (`blocks_hist`) |

---

## 9. Evidence index (claim → source)

| claim | evidence |
|---|---|
| 32-byte descriptors, 24,023 of them, chain = physical order | 42 walks; `next > off` 24,023/24,023; budget delta 0 on 42/42 |
| `entryCount @+0x04`, sizes `@+0x08/+0x10`, `next @+0x18` | 32-combination field test (24,023 records) + candidate-chain test (42/42 vs 0/42) |
| terminator = `next == fileSize`, no sentinel | 42/42 `end_kind`; 42/42 last descriptor at `size−32`; 0 all-zero records; 0 zero/self/backward/overrun links |
| no descriptor count in the header | bytes `0x13..0x30F` zero in 42/42 (full scan) |
| flags 0/8 only; 8 = one-entry tombstone | 24,023-record histogram; 23,247/23,247 tombstone rule |
| no name offsets | 288,276 field instances tested; 4 readable hits in 1 record, value forced by `count×560` |
| no descriptor timestamp | timestamp-window test: flags/count/sizes 0 hits; `next` 22/24,023 (coincidence) |
| directory parses at `descriptorOffset − size` | 24,023/24,023 blocks; 489,576/489,576 valid paths; 466,328/466,328 positions in region and ascending |
| sizes stored == uncompressed in this build | 24,023/24,023 equal; flag bits 1/2 never set |

---

## 10. Relationship to the earlier documents

- [`01-CONTAINER.md`](ANNO117-01-CONTAINER.md) §3 states the same stride, chain rule and flag histogram.
  This document reproduces those numbers with an independent parser (§1, §7) and adds the
  discriminating field tests (§2.1), the candidate-chain falsification (§2.1 test 2), the
  name-offset/timestamp negative tests (§4) and the last-descriptor-at-EOF check (§3.3). No
  contradiction was found; the two entry counts differ only by the single zero-length member
  (§5).
- [`RE-NAMES.md`](ANNO117-38-RE-NAMES.md) and the `rda_read_descriptor 0x14830aa30` line are the binary-side
  statement of the same 32-byte read. They are cited, not re-derived (offline task).
- The 1800 documents are correct as a description of the shared struct; the one thing they cannot
  settle for 117 is the stored/uncompressed labelling and the flag-bit meanings (§6.1, §6.2).
