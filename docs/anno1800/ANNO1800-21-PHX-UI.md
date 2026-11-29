# Anno 1800 — PHX (Phoenix UI) resources

Game: 1800        Topic: readers
Status: current
Last verified: 2026-11-24 23:20 CST (newest source)
Supersedes: `anno1800/readers/HANDOFF-PHX-READER-2026-11-24.md`, `anno1800/readers/PHX-CLASS-TABLE-2026-11-24.md`        Superseded by: -
Primary elsewhere: none (census numbers for the other families: `readers/MAINDATA-CENSUS-2026-11-27.md`; unread
families: [`ANNO1800-22-UNREAD-FORMATS-SOUND.md`](ANNO1800-22-UNREAD-FORMATS-SOUND.md))
Ledger rows: none yet — proposed rows in §Z

Exe: `C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\Bin\Win64\Anno1800.exe`, size 430,808,600, sha256
`c323fd6be31bef2cfd30a80cc6585818ba01e99799dc48e47862ab5a150da1e7` (`c323fd6b…`; the image the Ghidra project
`ghproj_anim` holds; Claude's checks used the clone `ghproj_v123`, Ghidra 12.3-DEV). Addresses are VAs, image base
`0x140000000`. Data: all **6,357** files of `data/ui/studio/generated/`, extracted to `%TEMP%\phx\all`
(29,176,028 bytes) — the full shipped population. Single files: `SequenceCore --extract "<game>" <path> <out>`.

## 0. Section map

| old doc § | new § |
|---|---|
| HANDOFF §1 Why this matters (census) | §1 |
| HANDOFF §2 Format identity (tag, kind pool, CRC32 names, samples s01–s04) | §2, §3 |
| HANDOFF §3 Type registry | §8 |
| HANDOFF §4 Loader chain | §7 |
| HANDOFF §5 Wire format (string record, two string forms, extractor, class id at `0x11`, reference grammar, header skeleton, Color hypothesis, method, still open) | §4.4, §6, §9, §O |
| HANDOFF §6 Next steps (status 22:30, ruled-out routes, remaining routes, old §6a) | §10, §O |
| HANDOFF §7 Reproduction, §8 Definitions | §11, §8 |
| HANDOFF Independent check + checks 2–5 (Claude) | folded into §2, §3, §6, §9 (each marked "Claude check") |
| CLASS-TABLE §1 Header parse | §4.1 |
| CLASS-TABLE §2 Kind dispatch | §4.2 |
| CLASS-TABLE §3 Scene loader accepts `SC` only | §7.2 |
| CLASS-TABLE §4, §4.1–§4.4 (class pair, descriptors, TS/FT, vtables, prologue) | §5, §4.4 |
| CLASS-TABLE §5 reference record (population) | §6 |
| CLASS-TABLE §6 Corrections to the handoff | §C |
| CLASS-TABLE §7 Open, §8 Reproduction | §O, §11 |

## 1. Why this matters

`SequenceCore --read-all` (run of 2026-11-24, output kept in `%TEMP%\claude\read-all`) left the **PHX family** as the
largest unexplained group: no extension, all under `data/ui/studio/generated/`, named by GUID (6,348 in that census;
6,357 in the full extraction — §C). The census could only group them by their first four bytes (`Unknown:5048xxxx` =
`PHX` + two letters). They are Phoenix UI resources (widget templates, images, scenes) and the game **does** load
them (§7).

Census of that run, for context: FileDB 95,662 + 695 nested; DDS 160,374; RIFF:WAVE 71,000 (`.wem`); CTT 52,547 (now
named, `_CTT`); RDM 23,790; PseudoXML 24,643 with 291 failures (binary payloads inside `.rdp`); PNG 979; Bink2 90;
Bink 3; WwiseBank 59; Empty 32; PE 22. Still unnamed besides PHX: `Unknown:160D0D0A` 2,151 (`.pyc`, CPython 3.5 magic
3350 = `0x0D16`), `Unknown:00010000` 18 (`.ttf`, sfnt 1.0), `Unknown:7B0D0A20` 855 (`.json`), and small text/py
families.

## 2. Tag and kind pool — CONFIRMED

- A PHX file starts with a **5-byte tag**: `PHX` + a two-letter kind (`PHXWI`, `PHXIM`, `PHXSC`, …). The engine's magic
  test is `PHX` only (§4.1); bytes 3–4 are the kind.
- The kinds are a `char[20][4]` pool at **`0x1454b0230`**: `PHX`, `SC`, `WI`, `IM`, `VI`, `FT`, `TS`, `GO`, `BE`, `LF`,
  `CS`, `FD`, `TA`, `EF`, `EN`, `CP`, `PA`, `LG`, `VS`, `EC`. It **is** read by code — the header parser loads the magic
  from it and the dispatcher compares every entry (§4.1, §4.2; the handoff's "no code reference" is corrected in §C).
- Claude check (22 files, every 300th path of `data/ui/studio/generated`): all start with a 5-byte tag — `PHXWI` ×16,
  `PHXIM` ×2, `PHXSC` ×2, `PHXTS` ×1, `PHXEN` ×1 — and each kind is in the pool (read as bytes).

## 3. Names are CRC-32 — CONFIRMED (exe + data)

- Hash function **`FUN_1442bffd0`** (`0x1442bffd0`): table-driven CRC-32, four tables at `0x1454a1c50`, `0x1454a2050`,
  `0x1454a2450`, `0x1454a2850`; init `0xffffffff`, step `crc >> 8 ^ T[(b ^ crc) & 0xff]`, returns `~crc`. Second table
  entry `0x77073096` at `0x1454a1c54` — the standard reflected CRC-32 table. Equals `zlib.crc32(name)`. It has no
  direct callers (called through a function pointer).
- Data: `crc32("Object") = 0xaf01aeda` (`AF01AEDA`) at `0x26` and `crc32("Asset") = 0xc36e7558` (`C36E7558`) at `0x50`
  in 6,357/6,357 files (first seen in four samples `%TEMP%\phx2\s01..s04.bin`, then 22 of 22, then the population).
- Hits in the four handoff samples (file offset → name):

| sample | tag | CRC hits |
|---|---|---|
| s01 | `PHXIM` | `0x26` Object, `0x50` Asset |
| s02 | `PHXWI` | `0x26` Object, `0x50` Asset, `0xb9` Color, `0x570` Color, `0x665` Color, `0x6d0` Item_Description, `0x7d4` Color, `0x8ed` Color, `0xa59` Color, `0xb8e` ObjectType, `0xc17` Constant, `0xcd9` Maximum, `0xfaf` ClosePopup |
| s03 | `PHXWI` | + `0x1841` FestivalIcon, `0x1b12` HostileTakeover |
| s04 | `PHXWI` | + `0x61c` InfoTipDirection |

  In the 22-file check `Color` had 162 hits; `Constant`, `Maximum`, `FestivalIcon`, `HostileTakeover` also occur.

## 4. Header — CONFIRMED at instruction level

### 4.1 Header parser `FUN_1441034c0(state, buffer, size)`

The only PHX header parser in the image (`refs`: one call, `0x1440d10d8`; one `.pdata` entry, excluded).

```asm
1441034e0  MOVZX ECX,word ptr [RDX]              ; file bytes 0..1
1441034e3  MOVZX EAX,word ptr [0x1454b0230]      ; kind pool "PH"
1441034ea  SUB ECX,EAX
1441034ec  JNZ 0x1441034fb
1441034ee  MOVZX ECX,byte ptr [RDX+0x2]          ; file byte 2
1441034f2  MOVZX EAX,byte ptr [0x1454b0232]      ; kind pool "X"
1441034f9  SUB ECX,EAX
1441034fb  TEST ECX,ECX
1441034fd  SETZ AL
144103500  MOV byte ptr [R9+0x14],AL             ; magic flag in the parse state
144103504  TEST AL,AL
144103506  JZ 0x144103537                        ; no magic -> return, state untouched
144103508  MOV RCX,R9
14410350b  CALL 0x1441037a0                      ; kind dispatch, §4.2
144103510  MOVZX ECX,byte ptr [RDX+0x5]
144103514  MOV byte ptr [R9+0x15],CL             ; state+0x15 = file byte 5
144103518  MOVZX EAX,byte ptr [RDX+0x6]
14410351c  MOV byte ptr [R9+0x16],AL             ; state+0x16 = file byte 6
144103520  MOVZX EAX,byte ptr [RDX+0x7]
144103524  MOV byte ptr [R9+0x17],AL             ; state+0x17 = file byte 7
144103528  LEA RAX,[RDX+0x8]
14410352c  MOV qword ptr [R9],RAX                ; body pointer = buffer + 8
14410352f  LEA EAX,[R8-0x8]
144103533  MOV dword ptr [R9+0x10],EAX           ; body size   = size - 8
```

- Magic is `PHX` only (bytes 0..2), loaded from the pool itself (`0x1454b0230`/`0x1454b0232`).
- Bytes 3 and 4 are the kind; byte 3 is read by the dispatcher as a `u16` at `[RDX+3]`.
- Bytes 5, 6, 7 are three independent header bytes stored into `state+0x15..+0x17` — read one byte at a time, so
  *not* a little-endian count/size. Meaning NOT FOUND (observed values in §O).
- The body starts at **file offset 8** for this parser, not at `0x11`.

### 4.2 Kind dispatch `FUN_1441037a0(state, buffer)` — complete table

Compares the `u16` at `buffer+3` against pool entries; on a match writes `state+0x8` (small kind enum) and `state+0xc`
(the kind's class id). No default: an unmatched kind leaves `state+0x8 = 0x0a`, `state+0xc = 0`, and the caller rejects
it (§7.2).

| kind | pool entry | compare at | state byte | class id | id written at |
|---|---|---|---|---|---|
| `SC` | `0x1454b0234` | `1441037a4` | `0x00` | `0x1795CB2B` | `1441037b1` |
| `WI` | `0x1454b0238` | `1441037b9` | `0x01` | `0xDA06BD6E` | `1441037c6` |
| `IM` | `0x1454b023c` | `1441037ce` | `0x02` | `0x232CEC0D` | `1441037db` |
| `VI` | `0x1454b0240` | `1441037e3` | `0x04` | `0xD6815B4F` | `1441037f0` |
| `FT` | `0x1454b0244` | `1441037f8` | `0x05` | `0xD90A3EEF` | `144103805` |
| `TS` | `0x1454b0248` | `14410380d` | `0x06` | `0xC697C96C` | `14410381a` |
| `GO` | `0x1454b024c` | `144103822` | `0x07` | `0x8F8600A5` | `14410382f` |
| `BE` | `0x1454b0250` | `144103837` | `0x0B` | `0x17AFA8E7` | `144103844` |
| `LF` | `0x1454b0254` | `14410384c` | `0x0C` | `0x6DCD0E65` | `144103859` |
| `CS` | `0x1454b0258` | `144103861` | `0x0E` | `0x2529E5FF` | `14410386e` |
| `EC` | `0x1454b027c` | `144103876` | `0x16` | `0xBD64A1B1` | `144103883` |
| `FD` | `0x1454b025c` | `14410388b` | `0x0F` | `0x5FA8C936` | `144103898` |
| `TA` | `0x1454b0260` | `1441038a0` | `0x0D` | `0x0019DD69` | `1441038ad` |
| `EF` | `0x1454b0264` | `1441038b5` | `0x10` | `0xC0F0995C` | `1441038c2` |
| `EN` | `0x1454b0268` | `1441038ca` | `0x11` | `0xB81B8122` | `1441038d7` |
| `CP` | `0x1454b026c` | `1441038df` | `0x12` | `0x84F12F7B` | `1441038ec` |
| `PA` | `0x1454b0270` | `1441038f4` | `0x13` | `0x6AF47F78` | `144103901` |
| `LG` | `0x1454b0274` | `144103909` | `0x14` | `0xE1523167` | `144103916` |
| `VS` | `0x1454b0278` | `14410391e` | `0x15` | `0x6877C743` | `14410392b` |

The 19 entries are exactly the pool's non-`PHX` entries (`EC` is tested between `CS` and `FD` in code, but its pool slot
is last). Enum values are not dense (`0x03`, `0x08`, `0x09`, `0x0A` unused) — an enum index, not a list index.
Independent data check: the nine distinct reference ids found in a 22-file sample are all in this table (§6).

### 4.3 Header bytes as data (handoff skeleton, samples)

The handoff's sample skeleton: `0x05..0x07` kind-specific (`PHXIM` `09 0b 00`, `PHXWI` `0f 00 01`, `PHXSC` `0f 00 01`);
`0x10` per-file byte (`0x05` IM; `0x12/0x18/0x1b/0x20` WI/SC) "likely a varint size/count" (INFERRED; not read by the
header parser); `0x86` the file's own GUID (seen in `PHXIM`/`PHXWI` samples, not re-checked on the population). The
population layout in §4.4 supersedes the rest.

### 4.4 Fixed prologue — CONFIRMED on 6,357 files

| offset | size | content | check |
|---|---|---|---|
| `0x00` | 3 | `50 48 58` = `PHX` | compared against the pool, §4.1 |
| `0x03` | 2 | kind (`SC`, `WI`, …) | dispatched by `0x1441037a0`, §4.2 |
| `0x05` | 1 | header byte 1 | stored at state+0x15 |
| `0x06` | 1 | header byte 2 | state+0x16 |
| `0x07` | 1 | header byte 3 | state+0x17 |
| `0x08` | 8 | `09 01 CE F4 B1 BA F0 1C` | 6,355/6,357; 2 files carry `08 01 CE F4 B1 BA F0 18` (`0x08`/`0x0F` differ — version nibble pair, INFERRED) |
| `0x10` | 1 | VAR (`0x05` IM; 31 values in SC) | **not read** by the header parser → body |
| `0x11` | 4 | class id (LE u32) | §5 |
| `0x15` | 16 | class GUID | §5 |
| `0x25` | 1 | `0x01` | 6,357/6,357 |
| `0x26` | 4 | `crc32("Object")` = `AF01AEDA` | 6,357/6,357 |
| `0x2A` | 16 | constant GUID `1851137D-2AB2-7B26-C94C-AFB251AD01E4` | 6,357/6,357 |
| `0x3A` | 22 | constant `00 7D 60 96 BB 2E 3E 8D 51 A0 0D 55 86 B0 6F D8 65 77 04 4C DB 00` | 6,357/6,357, **not interpreted** |
| `0x50` | 4 | `crc32("Asset")` = `C36E7558` | 6,357/6,357 |
| `0x54` | 16 | constant GUID `1102605F-4BDF-46C6-7271-EA16B9B73BEC` | 6,357/6,357 |
| `0x64` | 1 | `0x00` | 6,357/6,357 |
| `0x65` | … | kind-specific body | first per-file byte after the prologue |

`0x2A..0x63` is byte-identical in 6,357/6,357 (38 bytes after `Object` + 20 bytes after `Asset`; the handoff had
already found `0x2a..0x4f` constant and not CRC32/FNV-1a 64 of any exe string). A decoder can today identify the file,
reject a non-`PHX` or unknown kind, read class id + GUID and resolve them to a descriptor (§5), and walk references
(§6). It cannot read a property value: the grammar after `0x64` is NOT FOUND, and the negative results (no
property-name CRC table or immediates in the exe, §10) say the stream has to be self-describing.

## 5. Class pair (id, GUID) and class descriptors — CONFIRMED over 6,357 files

Scans: `%TEMP%\phx\check_kind_id.py`, `header_runs.py`, `class_table.py`.

- `u32` at **`0x11`** (little-endian — `struct.unpack_from("<I", data, 0x11)`; file bytes `7b 2f f1 84` → `0x84F12F7B`)
  equals the kind class id of §4.2 in **6,236 / 6,357** files — every file of `WI`(3867/3867), `IM`(1743/1743),
  `SC`(255/255), `EN`(201/201), `BE`(61/61), `CP`(51/51), `VI`(20/20), `EF`(18/18), `LG`(8/8), `TA`(7/7), `LF`(6/6),
  `FD`(2/2), `EC`(1/1), `PA`(1/1). It is the **kind's** class id (same value in every file of a kind), not a per-file id.
- The 16 bytes at **`0x15..0x24`** take only **22 distinct values** over the population (e.g. `c7dc13531c3a1dbf…` in
  3,753 files, `9e83bc18673867a8…` in 1,742, `e4c1ba51a29ca9d4…` in 254): the class's 128-bit GUID.

### 5.1 Static class descriptors in `.rdata`

Matched for 14 kinds plus both `TS`/`FT` second pairs. Layout, verified byte for byte on `SC` at `0x145F26A08`:

```
+0x00  16 bytes   class GUID
+0x10  qword      vtable VA
+0x18  qword      0
+0x20  u32        class id
+0x24  u32        version (0x21 / 0x20 / 0x01 / 0x00)
+0x28  u32        size field — meaning NOT established
+0x2C  u32        alignment (8 for every entry seen)
+0x30  u32        0
+0x34  u32        small count A (0..3)
+0x38  u32        small count B (0..0x4D)
+0x3C  u32 x4     0xFFFFFFFF
+0x4C  u32        0
```

`0x145F26A08`: `E4 C1 BA 51 … 96 F7 81 6D` | `F0 66 F2 45 01 00 00 00` (= `0x145F266F0`) | `00…` | `2B CB 95 17`
(= `0x1795CB2B`) | `20 00 00 00` | `68 01 00 00` (= 360) | `08 00 00 00`. Same pair as at `0x11`/`0x15` in every
`PHXSC` file.

`+0x28` is **not** the C++ object size: `0x144130810` (`WI` slot 0) does `FUN_1443f72a0(0x48,8)` (72 bytes) while the
descriptor says `0x158`; `0x144103a10` (`SC` slot 0) allocates `0x158` while the descriptor says `0x168`. So `0x48` (WI)
and `0x158` (SC) are the CONFIRMED object sizes (allocator call); `+0x28` is another size (serialized? schema?) — NOT
FOUND.

| kind | n | class id | descriptor VA | vtable | ver | size field |
|---|---|---|---|---|---|---|
| WI | 3753 | `0xDA06BD6E` | `0x145F26748` | `0x145F28490` | `0x21` | `0x158` |
| IM | 1742 | `0x232CEC0D` | `0x145F27E18` | `0x145F27D10` | `0x01` | `0x060` |
| SC | 254 | `0x1795CB2B` | `0x145F26A08` | `0x145F266F0` | `0x20` | `0x168` |
| EN | 201 | `0xB81B8122` | `0x145F29358` | `0x145F27D10` | `0x21` | `0x060` |
| TS (asset) | 109 | `0xAFAD631B` | `0x145F2AD78` | `0x145F26580` | `0x21` | `0x0D8` |
| TS@0x65 | 109 | `0xC697C96C` | `0x145F265D8` | `0x145F27D10` | `0x01` | `0x058` |
| BE | 61 | `0x17AFA8E7` | `0x145F28598` | `0x145F27D10` | `0x21` | `0x040` |
| CP | 50 | `0x84F12F7B` | `0x145F28908` | `0x145F2A9B0` | `0x01` | `0x030` |
| VI | 20 | `0xD6815B4F` | `0x145F2B3A8` | `0x145F27D10` | `0x01` | `0x030` |
| EF | 18 | `0xC0F0995C` | `0x145F2B038` | `0x145F2A9B0` | `0x01` | `0x038` |
| LG | 8 | `0xE1523167` | `0x145F2B198` | `0x145F27D10` | `0x01` | `0x030` |
| TA | 7 | `0x0019DD69` | `0x145F27828` | `0x145F27D10` | `0x21` | `0x038` |
| FT (asset) | 6 | `0xF1F64B8D` | `0x145F289B8` | `0x145F2AA60` | `0x21` | `0x058` |
| FT@0x65 | 6 | `0xD90A3EEF` | `0x145F2AAB8` | `0x145F27D10` | `0x01` | `0x038` |
| LF | 6 | `0x6DCD0E65` | `0x145F28208` | `0x145F27D10` | `0x21` | `0x090` |
| FD | 2 | `0x5FA8C936` | `0x145F2AB68` | `0x145F27D10` | `0x21` | `0x030` |
| EC | 1 | `0xBD64A1B1` | `0x145F2ACC8` | `0x145F27D10` | `0x01` | `0x030` |
| PA | 1 | `0x6AF47F78` | `0x145F27618` | `0x145F27D10` | `0x01` | `0x040` |

**Class descriptor layout (CONFIRMED 2026-11-28).** Each row above is a 0x28-byte descriptor:

```c
struct PhxClassDesc {          // e.g. 0x145F265D8 (TS@0x65), 0x145F2AAB8 (FT@0x65), 0x145F26A08 (SC)
    uint8_t  guid[16];         // +0x00  class GUID (32-byte pair at 0x11/0x65)
    void    *vtable;           // +0x10  class vtable (0x145F27D10 for TS/FT/IM/BE/…; 0x145F266F0 for SC)
    uint32_t classId;          // +0x18  numeric class id (0xC697C96C, 0xD90A3EEF, 0x1795CB2B)
    uint32_t size;             // +0x1C  serialized/schema size (0x58, 0x38, 0x168)
    uint32_t align;            // +0x20  alignment (8)
    uint32_t pad;              // +0x24  0
};
```

The `+0x28` value in the older text is a second size, not the C++ allocation size (WI/SC allocation
sizes are `0x48`/`0x158`). The descriptor does **not** carry the property grammar; that remains after
`0x64/0x65`.

**Class-metadata scan (2026-11-28).** The class vtables `0x145F27D10` (TS/FT/IM/BE/…) and `0x145F266F0`
(SC) contain only constructor/destructor slots — 3 and 7 slots respectively — and the class descriptors
carry GUID, vtable, class id, size and alignment but **no field table**. There is no property-name/type
table in the class metadata. The property grammar after `0x64/0x65` is therefore **data-side** (INFERRED),
not a missing exe table; the viewer parses the record structure only.

UNRESOLVED (same numeric id, different GUID, not in the exe — so the GUID is not redundant with the id; reason NOT
FOUND, not "editor-only"): `WI` `a11b96b3…` (101 files) and `a82f13ce…` (13), one `IM` `9242880b…`, one `SC`
`95926d8c…`, one `CP` `6e04229b…`, the odd `TS` `a65789a9…` (id `0xCD6D9D63`).

### 5.2 `PHXTS` / `PHXFT` carry a second pair at `0x65`

For `TS` (110 files) and `FT` (6), `0x11` is not the kind class id:

- at `0x11`: an *asset* class pair — `TS` `0xAFAD631B` + GUID `bb b9 7b 2a …` (109/110), `FT` `0xF1F64B8D` + GUID
  `d7 3a 6f f6 …` (6/6);
- at `0x65`: the *template* class pair — `TS` `0xC697C96C` + GUID `34 4b 61 1c …` (109/110), `FT` `0xD90A3EEF` + GUID
  `ad 34 e3 90 …` (6/6).

Both resolve to descriptors (table above): header class = asset class, body declares the template class. This
explains the handoff's `PHXTS` anomaly (`0xAFAD631B` at `0x11`, referenced `0xC697C96C` at `0x65`). Outlier:
`data/ui/studio/generated/b65340fa-…`, the only `TS` with `0x11 = 0xCD6D9D63`; its `0x65` holds `0x33D396C1` + GUID
`76 20 30 4e …` → descriptor `0x145F280A8`, vtable `0x145F2EA00`, version 0, size `0x28`. Its `0x11` pair is
UNRESOLVED; counted separately, not as a `TS` rule. It is the one failure of `phx_check.py` (6,356/6,357 conformant).

### 5.3 Class vtables — slot 0 is a factory, not a reader

`0x145F27D10` is shared by 12 classes, three slots (`0x144124220`, `0x1440e3848`, `0x1400783c0`); `0x145F266F0` (`SC`)
has five (`0x144103a10`, `0x1440e3848`, `0x1400783c0`, `0x144103d30`, `0x1440e3400`).

- `0x144130810` (`WI` slot 0) — factory: `if (param_2 == 0) param_2 = FUN_1443f72a0(0x48,8);` then `FUN_144130860(param_2)`
  (constructor) and `FUN_1442997a0(obj, param_1)`; returns the object.
- `0x144103a10` (`SC` slot 0) — same shape, `FUN_1443f72a0(0x158,8)`, constructor `FUN_144103a60`.
- `0x144103d30` (`SC` slot 3) — not a byte reader: walks a list at `param_1+0x48`
  (`for (; puVar7 != puVar3 + ((uint)uVar1 & 0xfffffff); puVar7 = puVar7 + 1)`), skips entries with
  `*(int*)(entry+0x30) == 3`, lazily calls `FUN_14410db30` per entry, assigns an index at `entry+0x48`-object `+0x10`
  when it is `-1`, then calls `FUN_144105530` and `FUN_1441310c0` — a post-load index/patch pass.

So the body reader is not a class vtable slot. NOT FOUND.

## 6. Template reference record — CONFIRMED over the population

```
<u8 X> <u8 0x01> <u32 class id LE> <16-byte GUID, little-endian fields>
```

- The GUID is byte-identical to the template file name (`ac53b925-…` → `25 b9 53 ac 7c e5 be 4a …`;
  `uuid.UUID(bytes_le=…)`). The `id` is the **kind class id of the referenced document** (§4.2) — which is why it is
  not CRC32 of any exe string (tested against 1.26 M strings) nor of any name in the file.
- Population scan `tools/annore/phx_refs.py` over 6,357 files (`%TEMP%\phx\refs.tsv`, 61,716 rows):

| result | count |
|---|---|
| references with a template/document class id | 57,664 |
| … resolving to a shipped member | **57,664 (100%)** |
| … whose target id equals the referenced id (at `0x11`, or `0x65` for `TS`/`FT`) | **57,664 (0 mismatches)** |
| … unresolved | **0** |
| references with id `GO` (`0x8F8600A5`) | 4,052 |
| … pointing at a shipped member | **0** |
| files carrying ≥1 reference | 4,343 of 6,357 |
| distinct referenced templates | 5,888 |
| max references in one file | 253 |

- `GO` is the one kind with **no shipped document** (0 files), so a `GO` GUID is a runtime object id, not a template
  name; a decoder reports those as object references, never as broken template references. The earlier scans only
  matched GUIDs against shipped names, so they could not see this split.
- GUID shape: all 57,664 resolved GUIDs are RFC-4122 version 4, variant 10 (byte 7 high nibble `4`, byte 8 top bits
  `10`); the same test rejects 99 byte runs that fit the length pattern but are not GUIDs.

| source | refs | | target kind | refs |
|---|---|---|---|---|
| WI | 58,841 | | PA | 15,602 |
| SC | 2,289 | | IM | 11,265 |
| EN | 226 | | WI | 10,777 |
| TS | 136 | | CP | 9,854 |
| BE | 78 | | TS | 4,395 |
| LG | 66 | | EF | 2,177 |
| LF | 52 | | EN | 1,855 |
| CP | 25 | | BE | 1,442 |
| EC | 3 | | LF/LG/VI/FT/FD/EC | 297 |

`GO` object references by source: WI 3,769, SC 254, BE 24, CP 5. Most referenced template:
`c63efd8b-6a6f-4cfa-8d2c-25d3681d5f49` (a `PHXPA`, id `0x6AF47F78`), 15,602 references.

- The leading `X` byte: `0x01` 21,841, `0x70` 15,890, `0x00` 7,809, then `0x7A`–`0x7F` at 600–800 each (`0x65`/`0x6E`/
  `0x58`/`0xE7` only in `LF` sources). Per-source-kind, not a global enum. **Meaning NOT FOUND.**

History of the evidence (all consistent with the population result):
- Handoff, 10 scenes, 105 references, 6 distinct ids, `X` ∈ {`00`, `01`, `0x70`, `0x7f`, `0x7d`, `0x44`}. Per scene:
  `achievementscene` 3, `activetradescene` 2, `advancedifficultiesscene` 3, `attractivenesspopupscene` 12,
  `browserdebugscene` 5, `camerasequencescene` 9, `campaignnewspaperscene` 8, `campaignnotificationsscene` 55,
  `characternotificationsscene` 2, `chatnotificationscene` 6. Validation 5/6 exact at `0x11`:

| reference id (LE u32) | referenced template | tag | id at file `0x11` (LE u32) |
|---|---|---|---|
| `0x84F12F7B` | `e313a014-…` | `PHXCP` | `0x84F12F7B` ✓ |
| `0xDA06BD6E` | `9ff93f50-…` | `PHXWI` | `0xDA06BD6E` ✓ |
| `0x6AF47F78` | `c63efd8b-…` | `PHXPA` | `0x6AF47F78` ✓ |
| `0x232CEC0D` | `2299d6e8-…` | `PHXIM` | `0x232CEC0D` ✓ |
| `0xC0F0995C` | `3c44e246-…` | `PHXEF` | `0xC0F0995C` ✓ |
| `0xC697C96C` | `ac53b925-…` | `PHXTS` | **`0xAFAD631B`** ✗ (id at `0x65`) |

- Claude, 22 files (7,729 positions tested): 214 hits naming another shipped template, from 17 `PHXWI`, one `PHXTS` and
  the 2 `PHXSC` — references are not scene-only. ids: `6af47f78` ×61, `232cec0d` ×43, `da06bd6e` ×38, `84f12f7b` ×26,
  `c697c96c` ×20, `b81b8122` ×14, `17afa8e7` ×6, `c0f0995c` ×5, `6dcd0e65` ×1 (PA, IM, WI, CP, TS, EN, BE, EF, LF).
  `X` ≈ 20 values (`01` ×79, `70` ×60, `00` ×43, `71`–`7f`, `35`, `42`, `44`, `47`, `4a`, `6c`).
- Claude, the 86 distinct templates referenced from those 22: 75/75 non-`PHXTS` targets carry the id at `0x11`
  (`PHXIM` 29, `PHXWI` 25, `PHXCP` 7, `PHXEN` 5, `PHXBE` 4, `PHXEF` 3, `PHXPA` 1, `PHXLF` 1); 11/11 `PHXTS` targets
  carry it at `0x65`, never at `0x11`.

Practical decoder: walk a file for `<u8><0x01><u32 id><guid16>`, join by GUID, check the target's tag and `0x11` (`0x65`
for `TS`/`FT`). That yields the UI dependency graph without the parser.

## 7. Loader chain

### 7.1 Path templates and the template loader (handoff; not re-checked by Claude except the first template)

Path templates are **UTF-16** (an ASCII-only scan misses them), in `.xtext`:

| template | VA |
|---|---|
| `data/ui/studio/generated/{}` | `0x1454cfbf8` (CONFIRMED by Claude) |
| `data/ui/studio/generated/{}sceneconsole` | `0x1454cfc60` |
| `data/ui/studio/generated/{}scene` | `0x1454cfcb0` |
| `data/ui/studio/images/{}` | `0x1454cfcf8` |
| `data/ui/studio/videos/{}` | `0x1454cfd30` |

- **`FUN_1442356a0`** — path formatter, `switch (kind)`: `1` → `generated/{}` (length `0x1b`), `3` → `images/{}`
  (`0x18`), `5` → `videos/{}` (`0x18`); formats via `FUN_140411a30`.
- **`FUN_1442350f0`** — template loader: resource name from the GUID object (`FUN_140057310`; GUID→text role INFERRED
  from the call) → `FUN_1442356a0(path, kind)` → `'\\'`→`'/'` (`FUN_1400524b0`) → rejects a path ending in `//`, `/\`,
  `\/`, `\\` (two wide chars against a separator table at `0x14505042c`) → creates a stream object (`FUN_144267d80`) →
  **open = vtable `0x145050238` slot `+0x40` = `FUN_1400757a0(stream, path, 1)`** → on success stores the stream
  (refcounted) at `obj+0x10`/`+0x18`. No direct callers; reached only through a vtable slot at `0x1454ca230` (vtable
  `0x1454ca1a0` slot `[18]`).
- **`FUN_14422a0d0`** — scene loader (`halo::CSceneLoader`, `SceneLoader.cpp`): `{}sceneconsole` when a flag is set,
  otherwise `{}scene`; loads through `FUN_1400750c0`; creates objects with vtables `0x1454ba920` / `0x1454ca1a0` (created
  at `0x14422a913`); `FUN_144190f00` attaches a result at `+0x28` into a container at `+0x360`. Log strings
  `Loading scene {}Scene failed. Error code {}` `0x1454c4da0`, `Tried to load scene {} but the file was not found`
  `0x1454c4cc8`. Callers: `FUN_14247a280`, `FUN_14422b450`.
- Stream class vtable **`0x145050238`** slots: `[3] 0x140074c90`, `[4] 0x140075550`, `[5] 0x140075690`,
  `[6] 0x140075720`, `[7] 0x140075c00`, `[8] 0x1400757a0` (open), `[9] 0x140075b10`.
- Shipped scenes: **255 named scenes** (177 `*scene`, 77 `*sceneconsole`, 1 `titlescene_copy`); the GUID files are the
  templates they reference.

### 7.2 Scene path reaches the header parser and accepts `SC` only — CONFIRMED at call sites

```
FUN_14422a0d0  scene-loader request (path built, callbacks built)
  -> FUN_1400750c0(reader, cb1, cb2, job)         ; opens the stream, reads the bytes
     -> cb1 vtable+0x10 = FUN_144231bc0           ; 0x140075278 CALL qword ptr [RAX+0x10]
        -> FUN_14422aa50                          ; passes buffer+size
           -> FUN_1440d1030   0x14422aabb CALL    ; scene state machine
              -> FUN_1441034c0 0x1440d10d8 CALL    ; header parser §4.1
```

```asm
1440d10d8  CALL 0x1441034c0
1440d10dd  CMP byte ptr [RSP+0x64],0x0     ; state+0x14 = magic flag
1440d10e2  JNZ 0x1440d1100
1440d10e4  ... error 0xffffffff            ; not PHX
1440d1100  CMP byte ptr [RSP+0x58],0x0     ; state+0x8 = kind enum
1440d1105  JZ 0x1440d1123                  ; continue only for SC (enum 0)
1440d1107  ... error 0xffffffec            ; any other kind
```

The failure path logs the `0x1454c4da0` string (used at `0x14422ab3b`-`0x14422ab5x`). The scene loader is PHXSC-only by
design; `PHXWI`/`PHXIM` never reach it.

## 8. Type registry (handoff — structure CONFIRMED by that session, not re-checked by Claude)

- Container at **`0x145f25de0`** — a `u32 → pointer` hash map plus a lock/refcount block at `+0x1b0..+0x1bc`.
- Insert **`FUN_144296f00(map, u32 key, void* value)`** — finds the bucket, replaces the value at `+8`, or inserts; key
  `0` = empty. Callers: only static registrars (`0x14410ea70`, `0x1440d49c0`, wrappers `0x144296370/1c0/460/6a0`).
- Lookups **`FUN_144296080(obj, int* key)`** (map at `obj+0x98`) and **`FUN_144296550(obj, int* key)`** (map at
  `obj+0x110`); both return the mapped pointer.
- Registration **`FUN_14410ea70`**: `crc32(name)` (`func_0x1442bffd0`) for class-name strings, registered via
  `FUN_144296370` (name → type) and `FUN_1442961c0` (class). Names: `Template` `0x1450655a8`, `Behaviour` `0x1450dc7a8`,
  `WidgetTemplate` `0x1454b0280`, `CompositeWidgetTemplate` `0x1454b0290`, `TemplateWidgetInstance` `0x1454b0480`,
  `CompositeWidgetInstance` `0x1454b0468`.
- INFERRED: property dispatch is a hash-map lookup by CRC32, not a switch on immediates — the 4-byte LE CRC32 of
  `Item_Description`, `Maximum`, `ObjectType`, `Constant`, `Color`, `NineScaleZ`, `Hitarea`, `InfoTipDirection`,
  `HairlineDiamondWidget`, `WidgetTemplate` has no instruction hits in `.text/.xtext/.text1` (only `Object`/`Asset`
  noise).

## 9. Body wire format

### 9.1 String record — CONFIRMED for identifier strings

```
<u32 crc32(name)> <u8 length> <u8 0x01> <length bytes>
```

Seven records in `%TEMP%\phx2\s02.bin` re-hash their own name:

| offset (CRC) | name | len byte | CRC |
|---|---|---|---|
| `0x590` | `Content_Border` | `0x0e` | `650B6635` |
| `0x6d0` | `Item_Description` | `0x10` | `1C2FECBA` |
| `0x7f4` | `Empty_Item_Description` | `0x16` | `F1189067` |
| `0x9af` | `Item_Detail_Console` | `0x13` | `647CDFC7` |
| `0xb14` | `ItemAreaStoragePopupWrapperConsole` | `0x22` | `52F41C76` |
| `0xbba` | `Constant_09` | `0x0b` | `4CCC5CEC` |
| `0xc17` | `Constant` | `0x08` | `321CB78E` |

Two forms: **named** strings (CRC prefix of themselves) and **value** strings (bare `<len><0x01><bytes>`), e.g. the image
path in `s01.bin` at `0x9a` (`0x35 0x01` + 53 bytes, `data\ui\2kimages\main\assets\deco_round_line_thin.png`). Claude, 22
files: the pattern occurs 317 times — **233** CRC of themselves, **84** not (value strings: `data\ui\2kimages\...`,
`Lorem ipsum`, `NineScale`, preceded by other numbers such as `0x00000001` ×20, `0x80f94439` ×11). A decoder must not
assume every string carries its own CRC.

Empty names: `crc32("") == 0`, so a length-0 record passes for any `00 00 00 00 00 01` run — unverifiable; 1-character
names are near-worthless as evidence. Count named records only.

| sample | tag | size | named records (len ≥ 2) | empty/unverified |
|---|---|---|---|---|
| `s01` | `PHXIM` | 248 B | 0 (its path is a value string) | 0 |
| `s02` | `PHXWI` | 5,251 B | 17 | 18 |
| `s03` | `PHXWI` | 10,469 B | 23 | 21 |
| `s04` | `PHXWI` | 2,215 B | 4 | 5 |

Extractor `tools/annore/phx_strings.py` (named-only by default, `--include-empty` for the unverified):
`python tools\annore\phx_strings.py "%TEMP%\phx2\s02.bin"`. On the 22 samples: 574 records, 233 named (the same 233 as
the independent count), 341 empty.

Method: for every ASCII run ≥ 4 bytes compute `zlib.crc32` and search the file for the LE word (`%TEMP%\phx_self.py`;
variants `%TEMP%\phx_header.py`, `%TEMP%\phx_records.py`).

### 9.2 Non-string records — hypothesis

`Color` (`crc32("Color")` = `A79767ED` at `0x570`, `0x665`, …) reads `<u32 crc> <u8 0x04> <u32 id> <float> <float> <float>
<float> …` — e.g. `0x570`: `04`, id `688BA570`, `0.4f`, `0f`, `1.0f`, … — consistent with "kind 4 = Color" and a
per-object id; **not proven**. A second `Color` word at `0x0b9` is followed by high-entropy bytes. `NineScaleZ` /
`Hitarea` occur in files but not in the exe (editor-only properties or a different naming path — OPEN); a decoder must
be able to skip unknown records by their type tag.

## 10. Routes tested for the record parser (do not repeat)

| route | result |
|---|---|
| `refs` on the kind table `0x1454b0230`, `"WidgetTemplate"` `0x1454b0280`, GUID formatter `0x14549f118` | 0 references outside `.pdata` (the pool **is** read by direct-address instructions, §4.1 — `refs` missed those) |
| `callers` of the template loader `0x1442350f0` / sibling slots | empty — only a vtable slot at `0x1454ca230` (vtable `0x1454ca1a0` slot `[18]`) |
| `callers` of the registry insert `0x144296f00` | only static registrars |
| `callers` of the CRC32 `0x1442bffd0` | none direct — called through a function pointer |
| CRC32 of property names as immediates | 0 hits (§8) |
| 8-byte and 4-byte indexed jump/call tables (`FF 24/14 *`) | 0 dispatchers |
| `phoenix::String/Vector2/Color` type descriptors | their two function pointers are databinding accessors (`FUN_142969d70` etc.), not wire codecs |
| `FUN_140099f60` | float/vector reader (`float*` destination); `FUN_14009da60` is the string reader |
| class vtable slots 0/3 (`0x144130810`, `0x144103a10`, `0x144103d30`) | factory and post-load fixup, not readers (§5.3) |

Remaining routes, in order of expected yield:

a. **The scene manager that owns templates.** Callers of `FUN_14422a0d0` — `FUN_14247a280`, `FUN_14422b450`. One stores
   the loader object created at `0x14422a913` (vtable `0x1454ca1a0`) and later calls slot `[18]` with a GUID — that
   consumer turns a template file into objects.
b. **The load job's descriptor.** `FUN_14006bd90` copies `param_2[7]` (the reader object) into the job at `+0x38`;
   `FUN_1400750c0` then calls `(**(code**)(*reader + 0x10))(reader, stream, …)`. Identify the stack descriptor the scene
   loader builds before `FUN_14006bd90` and follow `+0x38` to the reader class — its `vtable+0x10` is the resource
   reader. (For scenes this is `FUN_144231bc0`, §7.2; for templates not yet.)
c. **Stream getter callers** (old §6a): `FUN_140075720` ← `FUN_14007f3e0`, `FUN_1400a7310`, `FUN_1400766a0`;
   `FUN_140074c90` ← `FUN_140a6d970`, `FUN_140c69180`, `FUN_140f5b9d0`, `FUN_1415f2b90`, …; `FUN_140075b10` ←
   `FUN_140076400`, `FUN_14007e480`, `FUN_14007f870`. The parser reads a u32 and calls `FUN_144296080`/`FUN_144296550`,
   or reads a type byte and dispatches. Also a qword/function-pointer scan for `0x1442350f0` in every block.
d. **Accept an empirical grammar**: infer the numeric records from the population and validate (parse to EOF, no
   trailing bytes, every length consistent) on all shipped PHX files; mark it derived-from-data.
e. **Implemented 2026-11-29 for naming and the name/ref heuristic, not the full grammar:** `PhxReader.IsPhx`
   detects `PHX` + two letters, `PhxReader.Read` returns the 5-byte tag as the document format and extracts the
   `ClassId` at 0x11/0x65, CRC-32 `Name` records and GUID `Template` references; `GameDocumentReader.ReadNonFileDb`
   calls it, so `formats.tsv` reports `PHXWI`/`PHXIM`/… instead of `Unknown:5048xxxx` (`PhxReaderTests`,
   `GameDocumentReaderTests`). The record/tree grammar is still open.

## 11. Reproduction

```powershell
# Ghidra 12.3-DEV + pinned PyGhidra 3.3.0 venv (see tools\ANNO_GHIDRA_UPDATE.md)
Remove-Item Env:ANNO_GHIDRA_INSTALL_DIR,Env:GHIDRA_INSTALL_DIR,Env:ANNO_GHIDRA_PYTHON -ErrorAction SilentlyContinue
tools\annore\ghidra.ps1 info
tools\annore\ghidra.ps1 decomp 1442350f0 --create -o "$env:TEMP\phx\template_loader.c"
tools\annore\ghidra.ps1 vtable 145050238
tools\annore\ghidra.ps1 refs 1454cfbf8          # path template references
tools\annore\ghidra.ps1 callers 1442350f0       # empty: indirect dispatch
tools\annore\ghidra.ps1 disasm 1441034c0 1441035a0
tools\annore\ghidra.ps1 disasm 1441037a0 144103940
tools\annore\ghidra.ps1 hex 145F26A08 48

src\IslandEditor.Sequence\bin\Release\net10.0\SequenceCore.exe --extract `
  "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800" `
  data/ui/studio/generated/00029316-ca02-4c73-86cf-14b01ab03459 "$env:TEMP\phx\s01.bin"

py -3 tools\annore\phx_check.py "$env:TEMP\phx\all"    # 6,356/6,357 conformant; the one failure is §5.2
py -3 tools\annore\phx_refs.py  "$env:TEMP\phx\all"    # 57,664 template refs, 4,052 GO object refs
dotnet run "$env:TEMP\phx\dump\dump.cs" -- "<game>" "data/ui/studio/generated/" "$env:TEMP\phx\all"
py -3 "$env:TEMP\phx\check_kind_id.py" "$env:TEMP\phx\all"   # id@0x11 vs kind table
py -3 "$env:TEMP\phx\header_runs.py"   "$env:TEMP\phx\all" 168
py -3 "$env:TEMP\phx\class_table.py"                        # descriptors in .rdata
```

Temp artifacts (may be wiped): `%TEMP%\phx2\s01..s04.bin`; `%TEMP%\phx\*.c` (`template_loader.c`, `scene_loader.c`,
`load_1400750c0.c`, `factory_144267d80.c`, `init_140074790.c`, `load_slot40.c`, `de_144190f00.c`, `fmt_140411a30.c`);
`%TEMP%\phx_crc.py` (CRC32-vs-exe-string matcher), `%TEMP%\phx_crcimm.py` (immediate scan), `%TEMP%\phx_vt.py`
(qword/vtable scan), `%TEMP%\phx_funcof.py` (`.pdata` function lookup); `%TEMP%\phx\all`, `%TEMP%\phx\dump\dump.cs`,
`check_kind_id.py`, `check_header.py`, `header_map.py`, `header_runs.py`, `class_table.py`, `match_class_guid.py`.

Definitions: **PHX** — the common first three bytes of Phoenix UI resources, not an engine format name. **CRC32** — the
name hash of the Phoenix registry (`FUN_1442bffd0`), key `u32`, `0` = empty. `0x145f25de0` registry container;
`0x145050238` resource/stream class vtable; `0x1454b0230` kind pool (comparison table).

## C. Corrections

| older claim | newer claim | evidence that decided | dates |
|---|---|---|---|
| kind pool `0x1454b0230` "has no code reference — no LEA, no qword slot" — a string pool | read directly by `0x1441034e3` (`MOVZX EAX,word ptr [0x1454b0230]`), `0x1441034f2` (`byte ptr [0x1454b0232]`) and every entry by the dispatcher — a comparison table | instructions §4.1, §4.2 | handoff 21:40 → class table 23:10, 2026-11-24 |
| `0x11..0x14` class id (per template) | the **kind's** class id, same in every file of a kind (6,236/6,357; TS/FT differ, §5.2) | population scan | same |
| `0x15..0x25` opaque per-class constant block | `0x15..0x24` = class GUID (22 distinct values), `0x25` = `0x01` | population scan, descriptors §5.1 | same |
| `PHXTS` anomaly unexplained | asset pair at `0x11`, template pair at `0x65` (also `PHXFT`) | descriptors for both pairs | same |
| `0x10` "likely a varint size/count"; `0x05..0x07` kind-specific bytes | `0x10` not read by the header parser (body); `0x05..0x07` three separate bytes `state+0x15..0x17`, not an integer | `0x144103510..0x144103524` | same |
| two reference ids printed `6ebd06da`, `7b2ff184` (file byte order) | `da06bd6e`, `84f12f7b` (LE u32) | Claude fourth check | 2026-11-24 |
| `X` takes six values | ~20 in 22 files; per-source-kind over the population | population scan §6 | 2026-11-24 |
| references are scene → template | any kind references; `GO` ids are runtime object ids (4,052, 0 shipped) | population scan | 2026-11-24 |
| family size 6,348 (census) | 6,357 files extracted from `data/ui/studio/generated/` | full extraction (29,176,028 B); the census's grouping by `Unknown:5048xxxx` is the older count — difference not explained | 2026-11-24 |

## O. Open

- Header bytes `0x05..0x07` meaning. Observed (`header_map.py`): `0F 00 01` (237 SC, 2359 WI), `0E 00 01` (17 SC,
  1394 WI, 49 CP), `09 0B 00` (1376 IM, 59 WI, 138 EN), `09 0E 00` (107 TS, 169 IM, 38 EN), `0B 00 00` (17 EF, 59 IM),
  `01 14 02` (1 SC). A small (version, flags) tuple is INFERRED.
- Byte `0x10` (31 distinct values in SC) — body, meaning NOT FOUND.
- The record grammar after `0x65` and the type enum (`0x01` string; `0x04` looks like Color) — OPEN. Class object sizes
  (`0x168`/`0x158` descriptor, `0x158`/`0x48` allocated) bound how much a body can describe.
- The body reader function — NOT FOUND (routes §10). Candidates kept by the class-table session: `0x144103a10` /
  `0x144103d30` (now shown to be factory / fixup, §5.3).
- Descriptor `+0x28` size field meaning; header `0x86` own-GUID claim (samples only); UNRESOLVED class GUIDs (§5.1);
  the `b65340fa-…` outlier's `0x11` pair; `X` byte; `NineScaleZ`/`Hitarea`.
- Type registry and loader chain (§7.1, §8) not re-checked by a second method.
- 6,348 vs 6,357 count difference.

## N. Not carried

Nothing dropped on purpose; every number of both sources is in §1–§11. Token spellings of the sources, kept here so
they are searchable: `0x08..0x0f` (= prologue `0x08` row, §4.4), `0x54..` (= `0x54` row), `<crc><len><0x01><bytes>`
(= §9.1 record), member paths `data/ui/studio/generated/<guid>`, `PHXCP/WI/PA/IM/EF` (the five kinds with the id at
`0x11`), `PHXGO` (no shipped document, §6), `phoenix::*` (the engine type table the enum would come from, §O),
loader shorthands `0x14422a0d0` / `0x1442356a0` (§7.1), `%TEMP%\phx\class_table.py` (§11).

## Z. Proposed ledger rows

| item | state | evidence | owner |
|---|---|---|---|
| PHX header parse + kind dispatch (19 kinds → class id) | have | `0x1441034c0`, `0x1441037a0` | DS |
| PHX class descriptors (id, GUID, vtable, version) | have | `.rdata` `0x145F26748…0x145F2B3A8`, 6,357 files | DS |
| PHX template reference graph | have (tool) | `phx_refs.py`, 57,664/57,664 resolved | DS |
| PHX body record parser / property grammar | missing | §10 routes | DS |
| `SequenceCore` PHX family naming in `formats.tsv` | **HAVE** (2026-11-29) — `PhxReader` returns the 5-byte tag (`PHXWI`/`PHXIM`/…) as the format; the record grammar is still open | §10 e | VW |
