# PHX class table and header grammar — what the exe proves

Game: 1800        Topic: readers (Phoenix UI resources)
Status: current, new findings supersede parts of `HANDOFF-PHX-READER-2026-11-24.md` §5
Last verified: 2026-11-24 23:10 CST

Exe: `C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\Bin\Win64\Anno1800.exe`,
size 430,808,600, sha256 `c323fd6be31bef2cfd30a80cc6585818ba01e99799dc48e47862ab5a150da1e7`
(the same image the Ghidra project `ghproj_anim` holds). Addresses are VAs, image base
`0x140000000`. Data: all **6,357** files of `data/ui/studio/generated/`, extracted to
`%TEMP%\phx\all` (29,176,028 bytes) — the full shipped population, not a sample.

This document is evidence only. **Three of the handoff's §5 statements are falsified**; see §5.

---

## 1. Header parse — CONFIRMED at instruction level

`FUN_1441034c0(state, buffer, size)` is the only PHX header parser in the image (`refs`:
one call, `0x1440d10d8`; one `.pdata` entry, excluded).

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
14410350b  CALL 0x1441037a0                      ; kind dispatch, see §2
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

Facts this proves:

- The magic is **`PHX` only** (bytes 0..2). The magic bytes are loaded **from the kind pool
  itself** (`0x1454b0230`/`0x1454b0232`), so the handoff's "the kind pool has no code reference"
  is wrong (§5).
- Bytes **3 and 4 are the kind**; byte 3 is not read here, it is read by the dispatcher as a
  `u16` at `[RDX+3]` (§2).
- Bytes **5, 6, 7 are three independent header bytes** stored into `state+0x15..+0x17`. They are
  *not* a little-endian count/size (they are read one byte at a time into three fields). Their
  meaning is still NOT FOUND; the observed values are in §4.
- The body starts at **file offset 8** for this parser, not at 0x11.

## 2. Kind dispatch — CONFIRMED, complete table

`FUN_1441037a0(state, buffer)` compares the `u16` at `buffer+3` against kind-pool entries and, on
a match, writes two fields: `state+0x8` (a small kind enum) and `state+0xc` (the kind's class id).
There is no default: bytes 3..4 that match no pool entry leave `state+0x8 = 0x0a` and
`state+0xc = 0`, and the caller rejects them (§3).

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

The 19 entries are exactly the pool's non-`PHX` entries (`EC` is tested early, between `CS` and
`FD` in the code, but its pool slot is the last one). The enum values are not dense
(`0x03`, `0x08`, `0x09`, `0x0A` are unused), so the state byte is an enum index, not a list index.

**Cross-check with the shipped data (independent method).** The nine distinct reference ids that
an independent 22-file sample found in template references are all in this table:
`6AF47F78`=PA (x61), `232CEC0D`=IM (x43), `DA06BD6E`=WI (x38), `84F12F7B`=CP (x26),
`C697C96C`=TS (x20), `B81B8122`=EN (x14), `17AFA8E7`=BE (x6), `C0F0995C`=EF (x5),
`6DCD0E65`=LF (x1). So a reference's `u32 id` is the **kind class id of the referenced document**,
which is why it is opaque and not a CRC of anything.

## 3. Scene loader reaches this parser and accepts `SC` only — CONFIRMED at call sites

```
FUN_14422a0d0  scene-loader request (path built, callbacks built)
  -> FUN_1400750c0(reader, cb1, cb2, job)         ; opens the stream, reads the bytes
     -> cb1 vtable+0x10 = FUN_144231bc0           ; 0x140075278 CALL qword ptr [RAX+0x10]
        -> FUN_14422aa50                          ; passes buffer+size
           -> FUN_1440d1030   0x14422aabb CALL    ; scene state machine
              -> FUN_1441034c0 0x1440d10d8 CALL    ; the header parser of §1
```

`FUN_1440d1030` checks the parse state right after the parse:

```asm
1440d10d8  CALL 0x1441034c0
1440d10dd  CMP byte ptr [RSP+0x64],0x0     ; state+0x14 = magic flag
1440d10e2  JNZ 0x1440d1100
1440d10e4  ... error 0xffffffff            ; not PHX
1440d1100  CMP byte ptr [RSP+0x58],0x0     ; state+0x8 = kind enum
1440d1105  JZ 0x1440d1123                  ; continue only for SC (enum 0)
1440d1107  ... error 0xffffffec            ; any other kind
```

The failure path logs `Loading scene {}Scene failed. Error code {}` (string `0x1454c4da0`, used at
`0x14422ab3b`-`0x14422ab5x`). So **the scene loader is PHXSC-only by design**; a `PHXWI`/`PHXIM`
file is not a scene and never reaches this path.

## 4. Every file header carries a (class id, class GUID) pair — CONFIRMED over 6,357 files

Population scan of all 6,357 shipped files (`%TEMP%\phx\check_kind_id.py`,
`header_runs.py`, `class_table.py`):

- `u32` at **0x11** equals the kind class id of §2 in **6,236 / 6,357** files — every file of
  `WI`(3867/3867), `IM`(1743/1743), `SC`(255/255), `EN`(201/201), `BE`(61/61), `CP`(51/51),
  `VI`(20/20), `EF`(18/18), `LG`(8/8), `TA`(7/7), `LF`(6/6), `FD`(2/2), `EC`(1/1), `PA`(1/1).
- The **16 bytes at 0x15..0x24** are not per-file data: over all 6,357 files there are only
  **22 distinct 16-byte values** (e.g. `c7dc13531c3a1dbf…` in 3,753 files, `9e83bc18673867a8…`
  in 1,742, `e4c1ba51a29ca9d4…` in 254). It is the class's 128-bit GUID.
- The **byte at 0x25 is `0x01`** in all 6,357 files, then `crc32("Object")` = `AF01AEDA` at 0x26
  and `crc32("Asset")` = `C36E7558` at 0x50 in all 6,357 files.
- `0x08..0x0F` is `09 01 CE F4 B1 BA F0 1C` in 6,355 files; 2 files carry
  `08 01 CE F4 B1 BA F0 18` (`0x08` and `0x0F` differ — a version nibble pair, INFERRED).
- `0x2A..0x63` is byte-identical in all 6,357 files (38 bytes after `Object` + 20 bytes after
  `Asset`), so this whole span is a fixed prologue, not per-file content.

### 4.1 The class descriptors in the exe

The (id, GUID) pair matches a **static class descriptor in `.rdata`** for 14 of the kinds plus both
`TS`/`FT` second pairs. Descriptor layout, verified byte for byte on `SC` at `0x145F26A08`:

```
+0x00  16 bytes   class GUID
+0x10  qword      vtable VA
+0x18  qword      0
+0x20  u32        class id
+0x24  u32        version (0x21 / 0x20 / 0x01 / 0x00)
+0x28  u32        size field — meaning NOT established, see below
+0x2C  u32        alignment (8 for every entry seen)
+0x30  u32        0
+0x34  u32        small count A (0..3)
+0x38  u32        small count B (0..0x4D)
+0x3C  u32 x4     0xFFFFFFFF
+0x4C  u32        0
```

The `+0x28` field is **not** the C++ object size: the class's own factory in slot 0 of the vtable
allocates a different number. `0x144130810` (`WI` slot 0) does `FUN_1443f72a0(0x48,8)` — a 72-byte
object — while `WI`'s descriptor says `0x158`; `0x144103a10` (`SC` slot 0) allocates `0x158` while
`SC`'s descriptor says `0x168`. So `0x48` (WI) and `0x158` (SC) are the **CONFIRMED object sizes**
(from the allocator call), and `+0x28` is some other size (serialized size? schema size? — NOT
FOUND). The table above keeps the descriptor value, labelled by its offset, not by a guessed name.

`0x145F26A08`: `E4 C1 BA 51 … 96 F7 81 6D` | `F0 66 F2 45 01 00 00 00` (= `0x145F266F0`) |
`00…` | `2B CB 95 17` (= `0x1795CB2B`) | `20 00 00 00` | `68 01 00 00` (= 360) | `08 00 00 00`.
The GUID and id are the same pair that sits at `0x11`/`0x15` in every `PHXSC` file.

Full table (`%TEMP%\phx\class_table.py` output; `n` = files whose header carries the pair):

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

Not found in the exe (same numeric id, different 16-byte GUID — so the GUID is not redundant with
the id): `WI` `a11b96b3…` (101 files) and `a82f13ce…` (13), one `IM` `9242880b…`, one `SC`
`95926d8c…`, one `CP` `6e04229b…`, and the odd `TS` `a65789a9…` (id `0xCD6D9D63`). These are
labelled UNRESOLVED, not "editor-only": the exact reason is NOT FOUND.

### 4.2 `PHXTS` / `PHXFT` carry a second pair at 0x65

For `TS` (110 files) and `FT` (6), `0x11` is **not** the kind class id of §2. They store:

- at `0x11`: an *asset* class pair — `TS` `0xAFAD631B` + GUID `bb b9 7b 2a …` (109/110),
  `FT` `0xF1F64B8D` + GUID `d7 3a 6f f6 …` (6/6);
- at `0x65`: the *template* class pair — `TS` `0xC697C96C` + GUID `34 4b 61 1c …` (109/110),
  `FT` `0xD90A3EEF` + GUID `ad 34 e3 90 …` (6/6).

Both second pairs also resolve to class descriptors in the exe (table above). So `PHXTS`/`PHXFT`
are documents whose header class is the *asset* class, and whose body declares the *template*
class. This explains the handoff's `PHXTS` anomaly (`0xC697C96C` at `0x65`) exactly.

One file does not fit (`data/ui/studio/generated/b65340fa-…`, the only `TS` with
`0x11 = 0xCD6D9D63`): its `0x65` holds `0x33D396C1` + GUID `76 20 30 4e …`, which resolves to
descriptor `0x145F280A8`, vtable `0x145F2EA00`, version 0, size `0x28`. Its `0x11` pair is
UNRESOLVED. Count it separately, not as a `TS` rule.

### 4.3 What the class vtables are — slot 0 is a factory, not a reader

`0x145F27D10` is shared by 12 classes and has three slots (`0x144124220`, `0x1440e3848`,
`0x1400783c0`); `0x145F266F0` (`SC`) has five (`0x144103a10`, `0x1440e3848`, `0x1400783c0`,
`0x144103d30`, `0x1440e3400`). Decompiled so far:

- `0x144130810` (`WI` slot 0) — factory: `if (param_2 == 0) param_2 = FUN_1443f72a0(0x48,8);`
  then `FUN_144130860(param_2)` (constructor) and `FUN_1442997a0(obj, param_1)`. Returns the object.
- `0x144103a10` (`SC` slot 0) — the same shape with `FUN_1443f72a0(0x158,8)` and constructor
  `FUN_144103a60`.
- `0x144103d30` (`SC` slot 3) — **not** a byte reader: it walks a list at `param_1+0x48`
  (`for (; puVar7 != puVar3 + ((uint)uVar1 & 0xfffffff); puVar7 = puVar7 + 1)`), skips entries whose
  `*(int*)(entry+0x30) == 3`, lazily calls `FUN_14410db30` per entry, assigns an index at
  `entry+0x48`-object `+0x10` when it is `-1`, then calls `FUN_144105530` and `FUN_1441310c0`.
  That is a post-load index/patch pass, not a parser.

So the body reader is **not** a vtable slot of the class: those are allocation and post-load
fixups. The reader is still NOT FOUND.

### 4.4 Byte layout of the fixed prologue (verified on all 6,357 files)

The header parser of §1 hands the **body at file offset 0x08**. Everything below `0x65` is fixed, apart
from the fields marked VAR: `0x08..0x0F` is constant in 6,355 files (two carry `08 01 CE F4 B1 BA F0 18`),
and **`0x2A..0x63` is byte-identical in 6,357/6,357**.

| offset | size | content | check |
|---|---|---|---|
| `0x00` | 3 | `50 48 58` = `PHX` | compared against the kind pool, §1 |
| `0x03` | 2 | kind (`SC`, `WI`, …) | dispatched by `0x1441037a0`, §2 |
| `0x05` | 1 | header byte 1 | stored at state+0x15 |
| `0x06` | 1 | header byte 2 | state+0x16 |
| `0x07` | 1 | header byte 3 | state+0x17 |
| `0x08` | 8 | `09 01 CE F4 B1 BA F0 1C` | 6,355/6,357 |
| `0x10` | 1 | VAR (`0x05` IM; 31 values in SC) | **not read** by the header parser |
| `0x11` | 4 | class id (LE u32) | §4 |
| `0x15` | 16 | class GUID | §4 |
| `0x25` | 1 | `0x01` | 6,357/6,357 |
| `0x26` | 4 | `crc32("Object")` = `AF01AEDA` | 6,357/6,357 |
| `0x2A` | 16 | constant GUID `1851137D-2AB2-7B26-C94C-AFB251AD01E4` | 6,357/6,357 |
| `0x3A` | 22 | constant `00 7D 60 96 BB 2E 3E 8D 51 A0 0D 55 86 B0 6F D8 65 77 04 4C DB 00` | 6,357/6,357, **not interpreted** |
| `0x50` | 4 | `crc32("Asset")` = `C36E7558` | 6,357/6,357 |
| `0x54` | 16 | constant GUID `1102605F-4BDF-46C6-7271-EA16B9B73BEC` | 6,357/6,357 |
| `0x64` | 1 | `0x00` | 6,357/6,357 |
| `0x65` | … | kind-specific body | first per-file byte after the prologue |

What a decoder can therefore do **today**, with no parser: identify the file, reject a non-`PHX` or
unknown kind, read the class id + class GUID and resolve them to a class descriptor (§4.1), and walk the
template/object references (§5). What it **cannot** do yet is read one property value, because the
grammar after `0x64` is still NOT FOUND — and the two negative results say it cannot be schema-driven
(no property-name CRC table or immediates in the exe) so the stream has to be self-describing.

## 5. The reference record — validated on the whole population

Grammar (from the handoff, unchanged): `<u8 X><u8 0x01><u32 class id LE><16-byte GUID, LE fields>`.
Scanner: `tools/annore/phx_refs.py` over all 6,357 files (`%TEMP%\phx\refs.tsv`, 61,716 rows).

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

**The class id decides what the GUID is.** Every reference whose id is one of the document/template
classes resolves to a file. Every reference with id `GO` resolves to nothing — and `PHXGO` is the one
kind with **no shipped document at all** (0 files in the corpus census). So a `GO` GUID is a runtime
object id, not a template name; a decoder must report those as object references, never as broken
template references. The earlier scans (105 refs in 10 scenes, 214 in 22 files) only looked for GUIDs
that matched a shipped name, so they could not see this split.

GUID shape confirms the grammar independently: all 57,664 resolved GUIDs are RFC-4122 **version 4,
variant 10** (byte 7 high nibble `4`, byte 8 top bits `10`); the same test rejects 99 byte runs that
fit the length pattern but are not GUIDs.

References by source and target kind:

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

`GO` object references by source: WI 3,769, SC 254, BE 24, CP 5. The most referenced template is
`c63efd8b-6a6f-4cfa-8d2c-25d3681d5f49` (a `PHXPA`, id `0x6AF47F78`) with 15,602 references.

The leading `X` byte: `0x01` 21,841, `0x70` 15,890, `0x00` 7,809, then `0x7A`–`0x7F` at 600–800 each
(and `0x65`/`0x6E`/`0x58`/`0xE7` only in `LF` sources). **Meaning: NOT FOUND.** It is per-source-kind,
not a global enum, which is why the handoff saw "~20 values".

## 6. Corrections to `HANDOFF-PHX-READER-2026-11-24.md`

1. **"the kind pool … has no code reference — no LEA, no qword slot"** — false. The pool is read
   directly by `0x1441034e3` (`MOVZX EAX,word ptr [0x1454b0230]`), `0x1441034f2`
   (`byte ptr [0x1454b0232]`), and each kind entry by the dispatcher of §2. The pool is a
   comparison table, not just a string pool.
2. **"`0x11..0x14` class id"** — correct, but it is the **kind's** class id, not a per-template
   class id: every file of a kind carries the same value. The per-file identity is elsewhere.
3. **"`0x15..0x25` per-class constant block"** — it is a per-class block, but the first 16 bytes
   are the class **GUID** (22 distinct values over the population), not opaque bytes.
4. The handoff's `PHXTS` note is now explained (§4.2): the file has two class pairs.

## 7. Open

- Meaning of header bytes `0x05..0x07`. Observed per-kind values (population, `header_map.py`):
  `0F 00 01` (237 SC, 2359 WI), `0E 00 01` (17 SC, 1394 WI, 49 CP), `09 0B 00` (1376 IM, 59 WI,
  138 EN), `09 0E 00` (107 TS, 169 IM, 38 EN), `0B 00 00` (17 EF, 59 IM), `01 14 02` (1 SC).
  The parser stores them as three separate bytes, so a multi-byte integer reading is wrong; a
  small (version, flags) tuple is INFERRED, not proven.
- Byte `0x10` (31 distinct values in SC) — not read by `FUN_1441034c0`, so it belongs to the body.
- The record grammar after `0x65` — still open. The class sizes above (`0x168` SC, `0x158` WI,…)
  are the object sizes the engine allocates, which bounds how much data a body can describe.
- `0x144103a10` / `0x144103d30` (`SC` vtable slots 0 and 3) — candidate body readers.

## 8. Reproduction

```powershell
py -3 tools\annore\phx_check.py "$env:TEMP\phx\all"    # 6,356/6,357 conformant; the one failure is §4.2
py -3 tools\annore\phx_refs.py  "$env:TEMP\phx\all"    # 57,664 template refs, 4,052 GO object refs
# full corpus (6357 files, 29,176,028 B) -- file-based .NET app over the project's Formats library
dotnet run "$env:TEMP\phx\dump\dump.cs" -- "<game>" "data/ui/studio/generated/" "$env:TEMP\phx\all"

py -3 "$env:TEMP\phx\check_kind_id.py" "$env:TEMP\phx\all"   # id@0x11 vs kind table
py -3 "$env:TEMP\phx\header_runs.py"   "$env:TEMP\phx\all" 168
py -3 "$env:TEMP\phx\class_table.py"                        # descriptors in .rdata

tools\annore\ghidra.ps1 disasm 1441034c0 1441035a0
tools\annore\ghidra.ps1 disasm 1441037a0 144103940
tools\annore\ghidra.ps1 hex 145F26A08 48
```

Scratch artifacts: `%TEMP%\phx\all` (corpus), `%TEMP%\phx\dump\dump.cs` (extractor),
`%TEMP%\phx\check_kind_id.py`, `check_header.py`, `header_map.py`, `header_runs.py`,
`class_table.py`, `match_class_guid.py`; decompiled C in `%TEMP%\phx\*.c`.
