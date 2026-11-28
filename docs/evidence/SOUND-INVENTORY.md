# Sound shipped by the game

Game: `C:\Program Files (x86)\Steam\steamapps\common\Anno 1800`

Index: `maindata\file.db` v3, 442,067 live files, 38 archives.

Read-only inventory. Every number below was read through the engine's own index
(`GameFileDatabase` -> `RdaFileSystem.FromFileDatabase` -> `RdaFileSystemReader.ReadPrefix` / `Read`).
No audio is decoded and nothing is extracted to disk.

## 1. What was walked

| set | files | bytes |
|---|---:|---:|
| `.bnk` in the whole index | 59 | 568,273,175 |
| `.wem` in the whole index | 70,997 | 4,448,675,542 |
| everything under `data/sound/` | 71,259 | 5,429,606,497 |

Audio outside `data/sound/`: **0** `.bnk`/`.wem` files (0 means every audio file is under that root).

Extensions under `data/sound` other than `.wem`/`.bnk`:

| extension | files | bytes |
|---|---:|---:|
| `.json` | 65 | 174,358,066 |
| `.xml` | 65 | 158,870,914 |
| `.txt` | 63 | 40,209,427 |
| `(none)` | 7 | 6,609,456 |
| `.params` | 1 | 177 |
| `.dict` | 1 | 3,401,298 |
| `.bin` | 1 | 29,208,442 |

`.bnk` parsed: **59/59**; `.wem` `fmt ` parsed: **70,995/70,997**.

## 2. BNK container (`BKHD` / `DIDX` / `DATA`)

A bank is a flat sequence of chunks, each `tag[4] + size[u32 LE] + payload[size]`.
Chunks are **not** padded: the next tag starts at `chunk offset + 8 + size` exactly.
The first chunk of every bank here is `BKHD` at offset `0x00` (no `RIFF` wrapper in the shipped banks).

| offset | size | field |
|---|---:|---|
| `0x00` | 4 | chunk tag `BKHD` |
| `0x04` | 4 | `BKHD` payload size, u32 LE |
| `0x08` | 4 | bank generator version, u32 LE |
| `0x0C` | 4 | sound bank id, u32 LE |
| `0x10` | 4 | language id, u32 LE (non-zero in every shipped bank; a 32-bit id, not an index) |
| `0x14` | .. | rest of `BKHD`; meaning is version-dependent and is **NOT FOUND** here, bytes are in §2.2 |

`DIDX` payload is an array of 12-byte records:

| offset in record | size | field |
|---|---:|---|
| `+0x00` | 4 | media id, u32 LE (an internal id; it does **not** name the shipped `<id>.wem` files — §4.2) |
| `+0x04` | 4 | media offset, u32 LE, relative to the first byte of the `DATA` payload |
| `+0x08` | 4 | media size, u32 LE |

`DATA` payload begins at `DATA chunk offset + 0x08`; `DIDX` offsets are relative to that byte.

### 2.1 Chunk tags actually present

| tag | banks | total bytes | min size | max size | interpreted | first payload bytes |
|---|---:|---:|---:|---:|---|---|
| `BKHD` | 59 | 1,504 | 20 | 32 | yes |  |
| `HIRC` | 55 | 15,471,372 | 14 | 2,134,897 | **NOT FOUND** | `3D0000000ED2000000407CDD030000000001020304050205` |
| `DIDX` | 52 | 180,792 | 12 | 38,088 | yes |  |
| `DATA` | 52 | 552,589,647 | 16,139 | 117,297,044 | yes |  |
| `INIT` | 2 | 541 | 268 | 273 | **NOT FOUND** | `0C0000000200650013000000416B53696C656E636547656E` |
| `STMG` | 2 | 27,151 | 12,581 | 14,570 | **NOT FOUND** | `000048C20002E803340000009001E914D007000000000000` |
| `ENVS` | 2 | 336 | 168 | 168 | **NOT FOUND** | `000202000000000000000000040000000000C842000080BF` |
| `PLAT` | 2 | 24 | 12 | 12 | **NOT FOUND** | `0800000057696E646F777300` |

`HIRC`, `INIT`, `STMG`, `ENVS` and `PLAT` are listed with their tag, size and first payload bytes
only; their contents are **NOT FOUND** (not parsed here). `DATA` payloads are media bytes, not a chunk list.

### 2.2 `BKHD` payload beyond the first 12 bytes

The layout after the language id changes between bank generator versions, so the bytes are
listed rather than named. `BKHD` payload bytes from `+0x0C` (after the language id), grouped:

| count | versions | tail bytes from payload +0x0C |
|---:|---|---|
| 18 | 0x00000087 | `10000000B20D0000` |
| 13 | 0x00000087 | `10000000B20D000000000000` |
| 13 | 0x00000087 | `10000000B20D00000000000000000000` |
| 11 | 0x00000087 | `10000000B20D0000000000000000000000000000` |
| 2 | 0x00000084, 0x00000086 | `00000000B20D0000000000000000000000000000` |
| 1 | 0x00000084 | `00000000B20D00000000000000000000` |
| 1 | 0x00000084 | `00000000B20D000000000000` |

Those bytes are **NOT FOUND**: no field name is claimed for them. The values the report does
use (`version`, `bank id`, `language id`, media count and media bytes) are the ones above plus `DIDX`.

### 2.3 Offset proof

* `BKHD` is the first chunk in **59/59** banks.
* `DIDX` precedes `DATA` in **52/52** banks that have both.
* First `DIDX` media offset is `0` in **52/52** banks with media.
* `max(offset + size)` of `DIDX` fits inside the `DATA` payload in **52/52** banks with media (summed `DIDX` sizes vs `DATA` payload: 552,476,729 vs 552,589,647 bytes).
* `DIDX` payload size is a multiple of 12 in **52/52** banks that have `DIDX`.
* Every `DIDX` record points at a complete RIFF/WAVE stream: **15,066/15,066** records start with `RIFF` at `DATA payload + offset`, and their own `fmt ` is what §4.2 counts.

Worked example:

* `data/sound/generatedsoundbanks/windows/1009614236.bnk`: `DATA` tag at `0xA8`, payload at `0xB0`.
* first `DIDX` record: id `184664242`, offset `0`, size `7085`.
* bytes `0xB0..0x1C5D` therefore hold that media, and they start with `52494646A51B0000` (`RIFF` + size + `WAVE`).

### 2.4 Every bank

`chunks` lists `tag:payload-size` in file order. `media` is the `DIDX` record count;
`media bytes` is the sum of the record sizes; `codecs` is what the embedded RIFF/`fmt ` of each
record says; `DATA` is the payload size of the `DATA` chunk.

| # | bank | language | file bytes | version | bank id | language id | chunks | media | media bytes | codecs | `DATA` |
|---:|---|---|---:|---|---:|---:|---|---:|---:|---|---:|
| 1 | `data/sound/generatedsoundbanks/windows/1009614236.bnk` | (windows root) | 269,523 | 0x00000087 | 1009614236 | 393239870 | `BKHD:0x14 DIDX:0x84 DATA:0x40D5D HIRC:0xEBE` | 11 | 265,501 | Vorbis (Wwise) x11 | 265,565 |
| 2 | `data/sound/generatedsoundbanks/windows/1037333703.bnk` | (windows root) | 32 | 0x00000087 | 1037333703 | 393239870 | `BKHD:0x18` | 0 | 0 | - | 0 |
| 3 | `data/sound/generatedsoundbanks/windows/13263509.bnk` | (windows root) | 25,479,517 | 0x00000087 | 13263509 | 393239870 | `BKHD:0x1C DIDX:0x1ECC DATA:0x182937E HIRC:0x216D7` | 657 | 25,329,666 | Vorbis (Wwise) x657 | 25,334,654 |
| 4 | `data/sound/generatedsoundbanks/windows/1355168291.bnk` | (windows root) | 49,100 | 0x00000087 | 1355168291 | 393239870 | `BKHD:0x20 INIT:0x10C STMG:0x38EA HIRC:0x84D2 ENVS:0xA8 PLAT:0xC` | 0 | 0 | - | 0 |
| 5 | `data/sound/generatedsoundbanks/windows/1376574290.bnk` | (windows root) | 2,331,465 | 0x00000087 | 1376574290 | 393239870 | `BKHD:0x1C DIDX:0x3FC DATA:0x231F60 HIRC:0x6FB1` | 85 | 2,301,254 | Vorbis (Wwise) x85 | 2,301,792 |
| 6 | `data/sound/generatedsoundbanks/windows/1394120207.bnk` | (windows root) | 169,274 | 0x00000084 | 1394120207 | 393239870 | `BKHD:0x1C DIDX:0xC DATA:0x29274 HIRC:0x27E` | 1 | 168,564 | Vorbis (Wwise) x1 | 168,564 |
| 7 | `data/sound/generatedsoundbanks/windows/1420252963.bnk` | (windows root) | 25,751,588 | 0x00000087 | 1420252963 | 393239870 | `BKHD:0x18 DIDX:0x2880 DATA:0x18635FE HIRC:0x2916E` | 864 | 25,566,182 | Vorbis (Wwise) x864 | 25,572,862 |
| 8 | `data/sound/generatedsoundbanks/windows/1667115064.bnk` | (windows root) | 19,591,513 | 0x00000087 | 1667115064 | 393239870 | `BKHD:0x1C DIDX:0x114C DATA:0x12860B5 HIRC:0x27F1C` | 369 | 19,420,644 | Vorbis (Wwise) x364, PCM (WAVE_FORMAT_EXTENSIBLE) x5 | 19,423,413 |
| 9 | `data/sound/generatedsoundbanks/windows/1757759854.bnk` | (windows root) | 32 | 0x00000087 | 1757759854 | 393239870 | `BKHD:0x18` | 0 | 0 | - | 0 |
| 10 | `data/sound/generatedsoundbanks/windows/1768531102.bnk` | (windows root) | 316,079 | 0x00000087 | 1768531102 | 393239870 | `BKHD:0x20 DIDX:0x138 DATA:0x4C190 HIRC:0xFA7` | 26 | 311,516 | Vorbis (Wwise) x26 | 311,696 |
| 11 | `data/sound/generatedsoundbanks/windows/1797269816.bnk` | (windows root) | 32 | 0x00000087 | 1797269816 | 393239870 | `BKHD:0x18` | 0 | 0 | - | 0 |
| 12 | `data/sound/generatedsoundbanks/windows/1864375938.bnk` | (windows root) | 32 | 0x00000084 | 1864375938 | 393239870 | `BKHD:0x18` | 0 | 0 | - | 0 |
| 13 | `data/sound/generatedsoundbanks/windows/1892297940.bnk` | (windows root) | 4,757,964 | 0x00000087 | 1892297940 | 393239870 | `BKHD:0x18 DIDX:0x9C0 DATA:0x475AD4 HIRC:0x13500` | 208 | 4,674,800 | Vorbis (Wwise) x208 | 4,676,308 |
| 14 | `data/sound/generatedsoundbanks/windows/2216599767.bnk` | (windows root) | 14,831,137 | 0x00000087 | 2216599767 | 393239870 | `BKHD:0x20 DIDX:0x1AB8 DATA:0xDDF24D HIRC:0x440DC` | 570 | 14,541,319 | Vorbis (Wwise) x570 | 14,545,485 |
| 15 | `data/sound/generatedsoundbanks/windows/226190933.bnk` | (windows root) | 1,430,896 | 0x00000087 | 226190933 | 393239870 | `BKHD:0x20 DIDX:0x318 DATA:0x15B21E HIRC:0x1FFA` | 66 | 1,421,238 | Vorbis (Wwise) x66 | 1,421,854 |
| 16 | `data/sound/generatedsoundbanks/windows/2407530107.bnk` | (windows root) | 8,900,230 | 0x00000087 | 2407530107 | 393239870 | `BKHD:0x18 DIDX:0x1020 DATA:0x863FF4 HIRC:0x17E3A` | 344 | 8,795,640 | Vorbis (Wwise) x344 | 8,798,196 |
| 17 | `data/sound/generatedsoundbanks/windows/2424739687.bnk` | (windows root) | 7,840,542 | 0x00000087 | 2424739687 | 393239870 | `BKHD:0x1C DIDX:0xEDC DATA:0x7626B1 HIRC:0x16D55` | 317 | 7,740,751 | Vorbis (Wwise) x317 | 7,743,153 |
| 18 | `data/sound/generatedsoundbanks/windows/2436901765.bnk` | (windows root) | 2,403,071 | 0x00000087 | 2436901765 | 393239870 | `BKHD:0x14 DIDX:0x2F4 DATA:0x247BBE HIRC:0x2C19` | 63 | 2,390,472 | Vorbis (Wwise) x63 | 2,390,974 |
| 19 | `data/sound/generatedsoundbanks/windows/2558193660.bnk` | (windows root) | 9,833,368 | 0x00000087 | 2558193660 | 393239870 | `BKHD:0x18 DIDX:0x240 DATA:0x914DAF HIRC:0x4BB71` | 48 | 9,522,275 | Vorbis (Wwise) x48 | 9,522,607 |
| 20 | `data/sound/generatedsoundbanks/windows/262733697.bnk` | (windows root) | 12,455,155 | 0x00000087 | 262733697 | 393239870 | `BKHD:0x14 DIDX:0x22A4 DATA:0xB95D23 HIRC:0x48CF8` | 739 | 12,142,651 | Vorbis (Wwise) x739 | 12,148,003 |
| 21 | `data/sound/generatedsoundbanks/windows/2651458742.bnk` | (windows root) | 3,072,403 | 0x00000087 | 2651458742 | 393239870 | `BKHD:0x14 DIDX:0x5C4 DATA:0x2E4F0F HIRC:0x8C8C` | 123 | 3,033,974 | Vorbis (Wwise) x123 | 3,034,895 |
| 22 | `data/sound/generatedsoundbanks/windows/2678341623.bnk` | (windows root) | 963,994 | 0x00000087 | 2678341623 | 393239870 | `BKHD:0x14 DIDX:0x264 DATA:0xE58F0 HIRC:0x5A12` | 51 | 939,871 | Vorbis (Wwise) x51 | 940,272 |
| 23 | `data/sound/generatedsoundbanks/windows/2687330899.bnk` | (windows root) | 474,870 | 0x00000086 | 2687330899 | 393239870 | `BKHD:0x20 DIDX:0x168 DATA:0x72B18 HIRC:0x1236` | 30 | 469,583 | Vorbis (Wwise) x30 | 469,784 |
| 24 | `data/sound/generatedsoundbanks/windows/2779986608.bnk` | (windows root) | 12,121,162 | 0x00000087 | 2779986608 | 393239870 | `BKHD:0x20 DIDX:0x11B8 DATA:0xB6BDDE HIRC:0x22474` | 378 | 11,973,159 | Vorbis (Wwise) x378 | 11,976,158 |
| 25 | `data/sound/generatedsoundbanks/windows/2853845331.bnk` | (windows root) | 6,872,336 | 0x00000087 | 2853845331 | 393239870 | `BKHD:0x20 DIDX:0xBB8 DATA:0x67C761 HIRC:0x109B7` | 250 | 6,799,375 | Vorbis (Wwise) x250 | 6,801,249 |
| 26 | `data/sound/generatedsoundbanks/windows/2946791275.bnk` | (windows root) | 7,721,127 | 0x00000087 | 2946791275 | 393239870 | `BKHD:0x1C DIDX:0xFFC DATA:0x747754 HIRC:0x1491B` | 341 | 7,630,216 | Vorbis (Wwise) x341 | 7,632,724 |
| 27 | `data/sound/generatedsoundbanks/windows/2949497804.bnk` | (windows root) | 118,548,078 | 0x00000087 | 2949497804 | 393239870 | `BKHD:0x20 DIDX:0x94C8 DATA:0x6FDCF94 HIRC:0x1281D2` | 3,174 | 117,273,182 | Vorbis (Wwise) x3,169, PCM (WAVE_FORMAT_EXTENSIBLE) x5 | 117,297,044 |
| 28 | `data/sound/generatedsoundbanks/windows/2955962174.bnk` | (windows root) | 3,736,302 | 0x00000087 | 2955962174 | 393239870 | `BKHD:0x14 DIDX:0x4A4 DATA:0x3876AF HIRC:0x8767` | 99 | 3,699,753 | Vorbis (Wwise) x99 | 3,700,399 |
| 29 | `data/sound/generatedsoundbanks/windows/3042338974.bnk` | (windows root) | 3,026,618 | 0x00000087 | 3042338974 | 393239870 | `BKHD:0x14 DIDX:0x684 DATA:0x2D6E48 HIRC:0xB9BA` | 139 | 2,976,231 | Vorbis (Wwise) x139 | 2,977,352 |
| 30 | `data/sound/generatedsoundbanks/windows/3079772663.bnk` | (windows root) | 201,641 | 0x00000087 | 3079772663 | 393239870 | `BKHD:0x20 DIDX:0xA8 DATA:0x2F152 HIRC:0x216F` | 14 | 192,723 | Vorbis (Wwise) x14 | 192,850 |
| 31 | `data/sound/generatedsoundbanks/windows/3095918452.bnk` | (windows root) | 14,911,769 | 0x00000087 | 3095918452 | 393239870 | `BKHD:0x14 DIDX:0x1434 DATA:0xE227C1 HIRC:0x14CF0` | 431 | 14,818,027 | Vorbis (Wwise) x431 | 14,821,313 |
| 32 | `data/sound/generatedsoundbanks/windows/3103783444.bnk` | (windows root) | 1,052,665 | 0x00000087 | 3103783444 | 393239870 | `BKHD:0x20 DIDX:0x258 DATA:0xFE56C HIRC:0x27F5` | 50 | 1,041,343 | Vorbis (Wwise) x50 | 1,041,772 |
| 33 | `data/sound/generatedsoundbanks/windows/3247557723.bnk` | (windows root) | 1,041,383 | 0x00000087 | 3247557723 | 393239870 | `BKHD:0x14 DIDX:0x1D4 DATA:0xFB3E8 HIRC:0x2DF7` | 39 | 1,028,820 | Vorbis (Wwise) x39 | 1,029,096 |
| 34 | `data/sound/generatedsoundbanks/windows/3315413841.bnk` | (windows root) | 47,654,411 | 0x00000087 | 3315413841 | 393239870 | `BKHD:0x18 DIDX:0x2400 DATA:0x2CEEAE4 HIRC:0x816EF` | 768 | 47,109,531 | Vorbis (Wwise) x668, PCM (WAVE_FORMAT_EXTENSIBLE) x100 | 47,114,980 |
| 35 | `data/sound/generatedsoundbanks/windows/3319325792.bnk` | (windows root) | 6,814,080 | 0x00000087 | 3319325792 | 393239870 | `BKHD:0x1C DIDX:0x6FC DATA:0x6790FF HIRC:0x6149` | 149 | 6,786,222 | Vorbis (Wwise) x149 | 6,787,327 |
| 36 | `data/sound/generatedsoundbanks/windows/3357430984.bnk` | (windows root) | 4,330,088 | 0x00000087 | 3357430984 | 393239870 | `BKHD:0x20 DIDX:0x798 DATA:0x418242 HIRC:0x884E` | 162 | 4,292,060 | Vorbis (Wwise) x162 | 4,293,186 |
| 37 | `data/sound/generatedsoundbanks/windows/3376133344.bnk` | (windows root) | 850,521 | 0x00000087 | 3376133344 | 393239870 | `BKHD:0x14 DIDX:0x1D4 DATA:0xCE6AF HIRC:0x11A2` | 39 | 845,191 | Vorbis (Wwise) x39 | 845,487 |
| 38 | `data/sound/generatedsoundbanks/windows/3462419540.bnk` | (windows root) | 10,657,284 | 0x00000087 | 3462419540 | 393239870 | `BKHD:0x18 DIDX:0xD20 DATA:0xA11C59 HIRC:0x17453` | 280 | 10,556,496 | Vorbis (Wwise) x280 | 10,558,553 |
| 39 | `data/sound/generatedsoundbanks/windows/3525234087.bnk` | (windows root) | 1,079,948 | 0x00000087 | 3525234087 | 393239870 | `BKHD:0x14 DIDX:0xE4 DATA:0x106D85 HIRC:0xBEF` | 19 | 1,076,471 | Vorbis (Wwise) x19 | 1,076,613 |
| 40 | `data/sound/generatedsoundbanks/windows/3594730890.bnk` | (windows root) | 3,411,150 | 0x00000087 | 3594730890 | 393239870 | `BKHD:0x14 DIDX:0x774 DATA:0x333AD2 HIRC:0xCA54` | 159 | 3,356,173 | Vorbis (Wwise) x159 | 3,357,394 |
| 41 | `data/sound/generatedsoundbanks/windows/3892061585.bnk` | (windows root) | 3,310,020 | 0x00000087 | 3892061585 | 393239870 | `BKHD:0x1C DIDX:0x90C DATA:0x316460 HIRC:0x1141C` | 193 | 3,235,407 | Vorbis (Wwise) x193 | 3,236,960 |
| 42 | `data/sound/generatedsoundbanks/windows/4094846111.bnk` | (windows root) | 7,389,150 | 0x00000087 | 4094846111 | 393239870 | `BKHD:0x18 DIDX:0x990 DATA:0x6F9584 HIRC:0x12092` | 204 | 7,311,233 | Vorbis (Wwise) x204 | 7,312,772 |
| 43 | `data/sound/generatedsoundbanks/windows/461860370.bnk` | (windows root) | 43,069,769 | 0x00000087 | 461860370 | 393239870 | `BKHD:0x14 DIDX:0x3AA4 DATA:0x28B1EBE HIRC:0x5D7B3` | 1,251 | 42,662,512 | Vorbis (Wwise) x1,251 | 42,671,806 |
| 44 | `data/sound/generatedsoundbanks/windows/497281082.bnk` | (windows root) | 54 | 0x00000087 | 497281082 | 393239870 | `BKHD:0x18 HIRC:0xE` | 0 | 0 | - | 0 |
| 45 | `data/sound/generatedsoundbanks/windows/626315635.bnk` | (windows root) | 85,520,801 | 0x00000087 | 626315635 | 393239870 | `BKHD:0x18 DIDX:0x38D0 DATA:0x5087731 HIRC:0x104168` | 1,212 | 84,431,582 | Vorbis (Wwise) x1,212 | 84,440,881 |
| 46 | `data/sound/generatedsoundbanks/windows/678758580.bnk` | (windows root) | 8,433,457 | 0x00000087 | 678758580 | 393239870 | `BKHD:0x20 DIDX:0x678 DATA:0x80200C HIRC:0x886D` | 138 | 8,395,705 | Vorbis (Wwise) x138 | 8,396,812 |
| 47 | `data/sound/generatedsoundbanks/windows/816404654.bnk` | (windows root) | 6,553,480 | 0x00000087 | 816404654 | 393239870 | `BKHD:0x1C DIDX:0xB4C DATA:0x62C7CF HIRC:0x12C31` | 241 | 6,471,837 | Vorbis (Wwise) x241 | 6,473,679 |
| 48 | `data/sound/generatedsoundbanks/windows/851542904.bnk` | (windows root) | 4,126,257 | 0x00000087 | 851542904 | 393239870 | `BKHD:0x18 DIDX:0x7E0 DATA:0x3E1ADF HIRC:0xD33A` | 168 | 4,068,854 | Vorbis (Wwise) x168 | 4,070,111 |
| 49 | `data/sound/generatedsoundbanks/windows/900779387.bnk` | (windows root) | 8,314,063 | 0x00000087 | 900779387 | 393239870 | `BKHD:0x1C DIDX:0x135C DATA:0x7D5551 HIRC:0x173E6` | 413 | 8,210,777 | Vorbis (Wwise) x413 | 8,213,841 |
| 50 | `data/sound/generatedsoundbanks/windows/93770799.bnk` | (windows root) | 6,263,229 | 0x00000087 | 93770799 | 393239870 | `BKHD:0x14 DIDX:0x714 DATA:0x5ECCBE HIRC:0xBDB7` | 151 | 6,211,726 | Vorbis (Wwise) x151 | 6,212,798 |
| 51 | `data/sound/generatedsoundbanks/windows/de_de/1648518890.bnk` | de_de | 2,391,037 | 0x00000087 | 1648518890 | 707930450 | `BKHD:0x1C DIDX:0x3C DATA:0x3E814 HIRC:0x209371` | 5 | 255,991 | Vorbis (Wwise) x5 | 256,020 |
| 52 | `data/sound/generatedsoundbanks/windows/de_de/4028561937.bnk` | de_de | 209,014 | 0x00000087 | 4028561937 | 707930450 | `BKHD:0x14 DIDX:0x24 DATA:0x3F0B HIRC:0x2F113` | 3 | 16,120 | Vorbis (Wwise) x3 | 16,139 |
| 53 | `data/sound/generatedsoundbanks/windows/en_us/1648518890.bnk` | en_us | 2,374,822 | 0x00000087 | 1648518890 | 2107347003 | `BKHD:0x1C DIDX:0x3C DATA:0x3A8BD HIRC:0x209371` | 5 | 239,788 | Vorbis (Wwise) x5 | 239,805 |
| 54 | `data/sound/generatedsoundbanks/windows/en_us/4028561937.bnk` | en_us | 209,014 | 0x00000087 | 4028561937 | 2107347003 | `BKHD:0x14 DIDX:0x24 DATA:0x3F0B HIRC:0x2F113` | 3 | 16,120 | Vorbis (Wwise) x3 | 16,139 |
| 55 | `data/sound/generatedsoundbanks/windows/fr_fr/1648518890.bnk` | fr_fr | 2,348,785 | 0x00000087 | 1648518890 | 1939382524 | `BKHD:0x1C DIDX:0x3C DATA:0x34308 HIRC:0x209371` | 5 | 213,725 | Vorbis (Wwise) x5 | 213,768 |
| 56 | `data/sound/generatedsoundbanks/windows/fr_fr/4028561937.bnk` | fr_fr | 209,014 | 0x00000087 | 4028561937 | 1939382524 | `BKHD:0x14 DIDX:0x24 DATA:0x3F0B HIRC:0x2F113` | 3 | 16,120 | Vorbis (Wwise) x3 | 16,139 |
| 57 | `data/sound/generatedsoundbanks/windows/init.bnk` | (windows root) | 42,534 | 0x00000084 | 1355168291 | 393239870 | `BKHD:0x20 INIT:0x111 STMG:0x3125 HIRC:0x72EC ENVS:0xA8 PLAT:0xC` | 0 | 0 | - | 0 |
| 58 | `data/sound/generatedsoundbanks/windows/ru_ru/1648518890.bnk` | ru_ru | 2,347,281 | 0x00000087 | 1648518890 | 213039998 | `BKHD:0x1C DIDX:0x3C DATA:0x33D28 HIRC:0x209371` | 5 | 212,238 | Vorbis (Wwise) x5 | 212,264 |
| 59 | `data/sound/generatedsoundbanks/windows/ru_ru/4028561937.bnk` | ru_ru | 209,014 | 0x00000087 | 4028561937 | 213039998 | `BKHD:0x14 DIDX:0x24 DATA:0x3F0B HIRC:0x2F113` | 3 | 16,120 | Vorbis (Wwise) x3 | 16,139 |

## 3. WEM container (`RIFF` / `fmt `)

| offset | size | field |
|---|---:|---|
| `0x00` | 4 | `RIFF` |
| `0x04` | 4 | RIFF size, u32 LE (file size - 8) |
| `0x08` | 4 | `WAVE` |
| `0x0C` | 4 | first chunk tag (`fmt ` in every shipped file) |
| `0x10` | 4 | `fmt ` payload size, u32 LE |
| `0x14` | 2 | `wFormatTag`, u16 LE |
| `0x16` | 2 | `nChannels`, u16 LE |
| `0x18` | 4 | `nSamplesPerSec`, u32 LE |
| `0x1C` | 4 | `nAvgBytesPerSec`, u32 LE |
| `0x20` | 2 | `nBlockAlign`, u16 LE |
| `0x22` | 2 | `wBitsPerSample`, u16 LE |
| `0x24` | 2 | `cbSize`, u16 LE (present when `fmt ` size >= 18) |
| `0x26` | .. | codec-specific extra bytes; **NOT FOUND**, samples in §3.2 |

`fmt ` payload starts at `0x14` in **70,995/70,997** WEMs; the other 2 are the non-RIFF files in §5.
`data` payload starts at `0x14 + 8 + fmtSize + pad`; observed offsets: 0x5E, 0x80, 0xA2, 0xA6, 0xA8, 0xB0 (+29 more).
RIFF size equals `file size - 8` in **70,995/70,997** WEMs.

The two unreadable WEMs account for the remaining **2 files / 400,176 bytes** of the §1 total.

### 3.1 Codec tags

| `wFormatTag` | codec | files | bytes | channels | sample rates | avg bytes/s |
|---|---|---:|---:|---|---|---|
| `0xFFFF` | Vorbis (Wwise) | 66,026 | 2,441,326,000 | 1, 2 | 22050, 44100, 48000 | 1,304..14,830 |
| `0xFFFE` | PCM (WAVE_FORMAT_EXTENSIBLE) | 4,969 | 2,006,949,366 | 1, 2 | 22050, 48000 | 44,100..192,000 |

Codec names are the format constants: `0x0001` PCM, `0x0002` Microsoft ADPCM, `0x0011` IMA ADPCM,
`0x0055` MP3, `0xFFFF` Vorbis (Wwise), `0x3041`/`0x3042` Opus (Wwise).

`0xFFFE` is `WAVE_FORMAT_EXTENSIBLE`, but its `fmt ` payload is only 24 bytes and `cbSize` is 6:
the 6 extra bytes are the WAVEFORMATEXTENSIBLE prefix `wValidBitsPerSample` (u16) +
`dwChannelMask` (u32); the 16-byte `SubFormat` GUID is **NOT FOUND** (absent from the chunk).
It is identified as PCM because
`nAvgBytesPerSec == nSamplesPerSec * nChannels * wBitsPerSample / 8` in **4,969/4,969** of them
(channels 1, 2, bits 16).

The Opus tags `0x3041` and `0x3042` do **not** occur in this install (neither in shipped `.wem` nor in bank media).

### 3.2 `fmt ` bytes after `cbSize` (codec-specific)

| `wFormatTag` | `fmt ` sizes | distinct tails (bytes from `fmt `+0x10) |
|---|---|---|
| `0xFFFF` | 66 | `30000000023100000FB10200CB00000074B700000000B10228000000F30000002301B102EC370000AC3900008FFB7DBB080B`<br>`3000000002310000A1464F00CB0000004472140000009F02F0040000BB05000053019F02EC370000AC3900008FFB7DBB080B`<br>`3000000002310000EDBC5F00CB000000302716000000D301EC050000B70600001E01D301EC370000AC390000D2521FC5080B` |
| `0xFFFE` | 24 | `0600000001410000`<br>`0600180001410000`<br>`0600000002310000` |

The `0xFFFE` tail is the WAVEFORMATEXTENSIBLE prefix named above. The Vorbis tail is **NOT FOUND**:
this report does not name its setup header fields. The bytes are shown so a later reader can match them.

## 4. Aggregates

### 4.1 Banks per language folder

The language is the path segment after the last `windows` folder; no language list is baked in.

| language folder | banks | bank bytes | media entries | media bytes |
|---|---:|---:|---:|---:|
| (windows root) | 51 | 557,975,194 | 15,034 | 551,490,507 |
| de_de | 2 | 2,600,051 | 8 | 272,111 |
| en_us | 2 | 2,583,836 | 8 | 255,908 |
| fr_fr | 2 | 2,557,799 | 8 | 229,845 |
| ru_ru | 2 | 2,556,295 | 8 | 228,358 |

### 4.2 Media per codec

Two independent inventories. `shipped .wem` is the file set the index lists. `bank media` is
the `DIDX` record set; each record points at a complete RIFF/WAVE stream inside `DATA`, whose
own `fmt ` chunk gives its codec, so the two columns are measured, not inferred from ids.

| codec | shipped `.wem` files | shipped bytes | bank media entries | bank media bytes |
|---|---:|---:|---:|---:|
| Vorbis (Wwise) | 66,026 | 2,441,326,000 | 14,956 | 495,167,789 |
| PCM (WAVE_FORMAT_EXTENSIBLE) | 4,969 | 2,006,949,366 | 110 | 57,308,940 |

Bank media with a readable RIFF/`fmt ` header: **15,066/15,066**.

Distinct media ids in `DIDX`: **9,361**; only **42** of them also name a shipped `.wem` file.
The two id spaces are therefore largely disjoint: a `.wem` file name must not be used to resolve a bank media id.

### 4.3 The 20 largest banks

| # | bank | language | file bytes | media | media bytes | chunks |
|---:|---|---|---:|---:|---:|---|
| 1 | `data/sound/generatedsoundbanks/windows/2949497804.bnk` | (windows root) | 118,548,078 | 3,174 | 117,273,182 | `BKHD:0x20 DIDX:0x94C8 DATA:0x6FDCF94 HIRC:0x1281D2` |
| 2 | `data/sound/generatedsoundbanks/windows/626315635.bnk` | (windows root) | 85,520,801 | 1,212 | 84,431,582 | `BKHD:0x18 DIDX:0x38D0 DATA:0x5087731 HIRC:0x104168` |
| 3 | `data/sound/generatedsoundbanks/windows/3315413841.bnk` | (windows root) | 47,654,411 | 768 | 47,109,531 | `BKHD:0x18 DIDX:0x2400 DATA:0x2CEEAE4 HIRC:0x816EF` |
| 4 | `data/sound/generatedsoundbanks/windows/461860370.bnk` | (windows root) | 43,069,769 | 1,251 | 42,662,512 | `BKHD:0x14 DIDX:0x3AA4 DATA:0x28B1EBE HIRC:0x5D7B3` |
| 5 | `data/sound/generatedsoundbanks/windows/1420252963.bnk` | (windows root) | 25,751,588 | 864 | 25,566,182 | `BKHD:0x18 DIDX:0x2880 DATA:0x18635FE HIRC:0x2916E` |
| 6 | `data/sound/generatedsoundbanks/windows/13263509.bnk` | (windows root) | 25,479,517 | 657 | 25,329,666 | `BKHD:0x1C DIDX:0x1ECC DATA:0x182937E HIRC:0x216D7` |
| 7 | `data/sound/generatedsoundbanks/windows/1667115064.bnk` | (windows root) | 19,591,513 | 369 | 19,420,644 | `BKHD:0x1C DIDX:0x114C DATA:0x12860B5 HIRC:0x27F1C` |
| 8 | `data/sound/generatedsoundbanks/windows/3095918452.bnk` | (windows root) | 14,911,769 | 431 | 14,818,027 | `BKHD:0x14 DIDX:0x1434 DATA:0xE227C1 HIRC:0x14CF0` |
| 9 | `data/sound/generatedsoundbanks/windows/2216599767.bnk` | (windows root) | 14,831,137 | 570 | 14,541,319 | `BKHD:0x20 DIDX:0x1AB8 DATA:0xDDF24D HIRC:0x440DC` |
| 10 | `data/sound/generatedsoundbanks/windows/262733697.bnk` | (windows root) | 12,455,155 | 739 | 12,142,651 | `BKHD:0x14 DIDX:0x22A4 DATA:0xB95D23 HIRC:0x48CF8` |
| 11 | `data/sound/generatedsoundbanks/windows/2779986608.bnk` | (windows root) | 12,121,162 | 378 | 11,973,159 | `BKHD:0x20 DIDX:0x11B8 DATA:0xB6BDDE HIRC:0x22474` |
| 12 | `data/sound/generatedsoundbanks/windows/3462419540.bnk` | (windows root) | 10,657,284 | 280 | 10,556,496 | `BKHD:0x18 DIDX:0xD20 DATA:0xA11C59 HIRC:0x17453` |
| 13 | `data/sound/generatedsoundbanks/windows/2558193660.bnk` | (windows root) | 9,833,368 | 48 | 9,522,275 | `BKHD:0x18 DIDX:0x240 DATA:0x914DAF HIRC:0x4BB71` |
| 14 | `data/sound/generatedsoundbanks/windows/2407530107.bnk` | (windows root) | 8,900,230 | 344 | 8,795,640 | `BKHD:0x18 DIDX:0x1020 DATA:0x863FF4 HIRC:0x17E3A` |
| 15 | `data/sound/generatedsoundbanks/windows/678758580.bnk` | (windows root) | 8,433,457 | 138 | 8,395,705 | `BKHD:0x20 DIDX:0x678 DATA:0x80200C HIRC:0x886D` |
| 16 | `data/sound/generatedsoundbanks/windows/900779387.bnk` | (windows root) | 8,314,063 | 413 | 8,210,777 | `BKHD:0x1C DIDX:0x135C DATA:0x7D5551 HIRC:0x173E6` |
| 17 | `data/sound/generatedsoundbanks/windows/2424739687.bnk` | (windows root) | 7,840,542 | 317 | 7,740,751 | `BKHD:0x1C DIDX:0xEDC DATA:0x7626B1 HIRC:0x16D55` |
| 18 | `data/sound/generatedsoundbanks/windows/2946791275.bnk` | (windows root) | 7,721,127 | 341 | 7,630,216 | `BKHD:0x1C DIDX:0xFFC DATA:0x747754 HIRC:0x1491B` |
| 19 | `data/sound/generatedsoundbanks/windows/4094846111.bnk` | (windows root) | 7,389,150 | 204 | 7,311,233 | `BKHD:0x18 DIDX:0x990 DATA:0x6F9584 HIRC:0x12092` |
| 20 | `data/sound/generatedsoundbanks/windows/2853845331.bnk` | (windows root) | 6,872,336 | 250 | 6,799,375 | `BKHD:0x20 DIDX:0xBB8 DATA:0x67C761 HIRC:0x109B7` |

## 5. NOT FOUND

### WEMs without a readable `fmt `

| reason | files | bytes | first path |
|---|---:|---:|---|
| not RIFF/WAVE (0x00: 000402000008000080BB000002310000) | 2 | 400,176 | `data/sound/generatedsoundbanks/windows/1051291759.wem` |

Raw first bytes of the unreadable WEMs (hex):

* `data/sound/generatedsoundbanks/windows/1051291759.wem` (187,056 bytes): `000402000008000080BB0000023100003B0000006891B53FD952EBC139000000`
* `data/sound/generatedsoundbanks/windows/13000250.wem` (213,120 bytes): `000402000008000080BB0000023100002600000028EA473FD93FF6C126000000`

Field-level unknowns (bytes shown in the sections above):

* `BKHD` bytes from payload `+0x0C` on: §2.2.
* codec-private `fmt ` bytes after `cbSize`: §3.2.
* chunk tags other than `BKHD`/`DIDX`/`DATA`: §2.1 (tag, size and first payload bytes only).
* the two `.wem` files that are not RIFF/WAVE: their first bytes are above.

## 6. Reproduce

```
dotnet build tools\projects\SoundAudit\SoundAudit.csproj -c Debug -p:Platform=x64 -p:BaseOutputPath=<temp>\ --nologo -v:q
SoundAudit.exe "<game folder>" --out docs\anno1800\readers\SOUND-INVENTORY.md
```

Diagnostics: `--probe` prints chunk lists, `BKHD` bytes and `fmt ` tails; `--dump <index path> <hex offset> <length>`
prints hex from any indexed file; `--find <index path> <ascii>` reports byte offsets of a string.

