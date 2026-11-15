# READER-FILEDB — the island document reader (`.a7m` / `.a7minfo` / `file.db`) and the prop-config tokeniser (`.prp` / `.cfg`)

Game: 1800        Topic: readers
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Two readers were spec-based or hand-written. This document replaces the speculation with
decompiled code. Every claim below is an address plus the line that proves it, or a byte offset in
a named shipped file.

Project: `ghproj_isl` (disposable copy), program `/Anno1800.exe`, image base `0x140000000`,
Ghidra 12.2. All addresses are virtual addresses.

---

## 0. Summary of what was wrong

| reader | before | after |
|---|---|---|
| `.a7m` / `file.db` FileDB v3 | **spec only** (FileDBReader wiki) + one citation, `rdsdk::CInOutBinary::ReadFromFile` `0x14009c4b0` | **exe-derived.** That citation is *generic file I/O + MD5* and proves nothing about the format (§1.1). The real reader is `FileDb_*` `0x140098ec0…0x14009dca0`; the whole layout is now pinned and byte-verified on two shipped documents (§1). |
| `.prp` / `.cfg` tokeniser | hand-written from the shipped text; two citations | **exe-derived.** The grammar is `FUN_14008eb40` (tokeniser) + `FUN_14008c860` (tree). Two real defects were found and fixed (§3.5). |

**Nothing in this change moves the verified numbers** (§5).

---

## 1. FileDB v3 — the document format

### 1.1 The citation the project had proves nothing about the format

`rdsdk::CInOutBinary::ReadFromFile` @ **`0x14009c4b0`**, decompiled in full (1,250 bytes):

```
uVar3 = FUN_14009deb0(param_2, *(undefined8 *)(param_1 + 0x58), param_3, param_4, 0);
...
uVar4 = FUN_140159d10(&uStack_a8, &puStack_f8, &plStack_118);   // hex-format an MD5
FUN_14006c490(lVar1, &plStackX_8, uVar4, param_4, 1);           // log it
...
*(int *)(param_1 + 0x70) = (int)uVar3;                          // store the size
```

It loads a file into a buffer, computes its MD5, logs it, and stores the size at `this+0x70`.
There is no version read, no dictionary, no node. It is the I/O layer the FileDB loader sits on,
not the FileDB reader. Treating it as the format's evidence was the error.

### 1.2 Where the reader actually is

`boot_load_filedb_and_config` @ **`0x1400e0db0`** is the only caller that matters:

```
FUN_140051850(alStack_a0, &UNK_1450551f8);      // 0x1450551f8 = "maindata/file.db"  (UTF-16)
cVar6 = CFileTree_Load(lVar13, alStack_a0, &uStack_60);        // 0x14007d2a0
...
FUN_140051850(alStack_a0, &UNK_1450551c8);      // 0x1450551c8 = "maindata/checksum.db"
LoadFileWithHash(param_1, &uStack_60, alStack_a0, 1);          // 0x1400e0450 (1-byte thunk here)
```

So `file.db` is read by **`CFileTree_Load` `0x14007d2a0` → `CFileTree_ReadSections`
`0x14007db50`**, and every document-level operation goes through the `FileDb_*` primitives:

| function | address | what it proves |
|---|---|---|
| `FileDb_WriteTag` | **`0x140098f20`** | record header is `u32 size; u16 id; u16 0` — it stores `(ulonglong)uVar4 << 0x20` where `uVar4` is the `ushort` id, i.e. bytes `00 00 00 00 <id lo> <id hi> 00 00` |
| `FileDb_WriteEnd` | **`0x140098ec0`** | end-of-level is an **8-byte zero word** — it stores `(undefined8)0` |
| `FUN_140098930` | **`0x140098930`** | the node-stream walker; gives the exact stride and the id rules (§1.5) |
| `FileDb_SelectChunk` | **`0x14009c350`** | a child's id lives at `node+0x10` → `+4`: `*(short *)(*(longlong *)(uStackX_8 + 0x10) + 4) == param_2` |
| `FileDb_ReadByte` | **`0x14009b810`** | 1-byte typed accessor: `if ((piVar3 != 0) && (*piVar3 == 1)) *param_3 = (char)piVar3[2]` |
| `FileDb_ReadString` | **`0x14009dca0`** | UTF-16 accessor: `FUN_1400516e0(auStack_28, puVar3 + 2, *puVar3 >> 1)` — length is **bytes**, char count is `len/2`, payload at chunk `+8` |
| `FileDb_ReadStringField` | **`0x14009da60`** | the same, looked up by name |
| `FileDb_ParseFooter` | **`0x140099120`** | the 24-byte footer and its sentinel (§1.3) |
| `FUN_1400988b0` | **`0x1400988b0`** | the two dictionaries are created with bases **1** and **0x8000**: `FUN_1400b18b0(uVar3, 1)` and `FUN_1400b18b0(uVar3, 0x8000)` |

`FUN_14009c060` / `FUN_14009bf10` are the two table readers called from `FileDb_ParseFooter`:

```
in_RAX = FUN_14009c060(extraout_XMM0_Qa, *(longlong *)(param_1 + 0x48) + 8, (uStack_48 & 0xffffffff) + param_2);
FUN_14009c060(extraout_XMM0_Qa_00, *(longlong *)(param_1 + 0x50) + 8, (ulonglong)uVar6 + param_2);
```

### 1.3 Footer — the last 24 bytes

`FileDb_ParseFooter` @ `0x140099120`, with `param_3 = file length`:

```
puVar5 = (undefined8 *)((uVar4 - 0x18) + param_2);   // len - 0x18
uVar3   = *puVar5;                                   // u64 @ len-0x18
uStack_48 = puVar5[1];                               // u64 @ len-0x10
uStack_28 = *(ulonglong *)((uVar4 - 8) + param_2);   // u64 @ len-0x08
if ((int)(uStack_28 >> 0x20) != -3) goto <16-byte variant>;
uStack_38._4_4_ = (uint)(uVar3 >> 0x20);             // footer +0x04
...
uStack_30._4_4_ = (uint)(uStack_48 >> 0x20);         // footer +0x0C
uStack_48       = uStack_48 & 0xffffffff;            // footer +0x08
```

| off | type | field | proof |
|---:|---|---|---|
| `-0x18` | u32 | reserved, `0` in both files examined | `uVar3 & 0xffffffff` is never read |
| `-0x14` | u32 | **node count, including the root** | `uStack_38._4_4_` → `*(param_1 + 0x10) = max(N,1)` when `N != 0` |
| `-0x10` | u32 | **tag-table offset** | `FUN_14009c060(…, param_1 + 0x48 + 8, uStack_48 + param_2)` |
| `-0x0C` | u32 | **attribute-table offset** | `FUN_14009c060(…, param_1 + 0x50 + 8, uVar6 + param_2)` |
| `-0x08` | u32 | `8` — **UNKNOWN meaning** (§6.1) | read into `uStack_28`, only its high half is tested |
| `-0x04` | u32 | **sentinel `0xFFFFFFFD`** (`-3`) | `if ((int)(uStack_28 >> 0x20) != -3)` |

A second, 16-byte shape is accepted when the u32 at `len-4` is `0xFFFFFFFE` (`-2`):
`if (auVar1._12_4_ == -2)`.

**There is no version field and no checksum in the document.** A byte-exact walk (§1.6) starts at
offset `0` with the first record, so there is no header at all. `checksum.db` is a *separate file*
loaded by `LoadFileWithHash` at `0x1400e0db0` — it is not part of a FileDB document.

### 1.4 The two dictionaries (this is the "string table")

`u32 count` then `u16 id[count]` then `char name[count][]`, each name NUL-terminated and
single-byte.

`file.db` @ `0x231e3ff8` (tag table) — 6 entries:

```
06 00 00 00  02 00 03 00 06 00 04 00 05 00 07 00
"ArchiveMap\0FileTree\0ArchiveFiles\0PathMap\0FileMap\0ResidentBuffers\0"
```

`file.db` @ `0x231e4050` (attribute table) — 11 entries:

```
0b 00 00 00  01 80 02 80 07 80 03 80 04 80 06 80 08 80 05 80 09 80 0a 80 0b 80
"FileName\0ArchiveFileIndex\0ModificationTime\0Flags\0Position\0UncompressedSize\0
 ResidentBufferIndex\0CompressedSize\0LastArchiveFile\0Size\0Buffer\0"
```

Three facts follow from the bytes:

1. **The two id spaces are disjoint.** Tags are `1 … 0x7FFF`, attributes are `0x8000 … 0xFFFF`.
   `FUN_1400988b0` creates the two maps with bases `1` and `0x8000`. Tag id `1` is never listed —
   it is the implicit root (`FileDbDocument.TagId("None") = 1`).
2. **The id array is a permutation, not sorted.** `01 80 02 80 07 80 03 80 …` — so `name[i]` pairs
   with `id[i]` positionally, and the order is whatever the engine's hash map iterated in. A reader
   that assumes `id[i] == 0x8000 + i` is wrong.
3. **Names are single-byte, not UTF-16.** `"ArchiveMap"` is `41 72 63 68 69 76 65 4d 61 70 00`.
   Values, by contrast, may be UTF-16 (§1.6).

### 1.5 Node stream — stride, ids, terminators

`FUN_140098930` @ `0x140098930` is the whole walk:

```
uVar5 = puVar11[1];                    // u32 @ +4  -> id word
uVar8 = *puVar11 & 7;                  // u32 @ +0  -> size, mod 8
iVar6 = (uVar8 != 0) ? 8 - uVar8 : 0;
puVar9 = (uint *)((ulonglong)(*puVar11 + 8 + iVar6) + (longlong)puVar11);   // next record
...
if ((short)uVar5 == 0) {
    param_1[0x12] = param_1[0x12] + -0x10;          // id 0 -> pop one level
} else {
    ... link the node under the current parent (+0x18 first, +0x20 last, +0x28 count) ...
    if (-1 < (short)uVar5) { <push> }               // id 1..0x7FFF -> a tag, descend
}
```

So:

```
record := u32 size ; u16 id ; u16 0            (8 bytes)
          value[size]  padded up to a multiple of 8
next   = offset + 8 + ((size + 7) & ~7)

id == 0              -> end of the current level
id in 1 .. 0x7FFF    -> tag      (opens a level; size is 0 in every shipped record)
id in 0x8000..0xFFFF -> attribute (value is `size` bytes)
```

The document root is the implicit level 0; its records end with an `id == 0` record.
`FileDb_WriteTag` writes `(ulonglong)id << 0x20` and `FileDb_WriteEnd` writes a zero word — the
same two encodings, from the writer side.

**Attribute types are not encoded.** The header's high `u16` (`+6`) is written as a hard `0` by
`FileDb_WriteTag`, and it is `0` in **every** record of both documents walked (§1.6). There is no
type byte anywhere. The type comes from the external schema XML, and the engine picks a typed
accessor *by name* — `FileDb_ReadByte` for a 1-byte field, `FileDb_ReadString` /
`FileDb_ReadStringField` for UTF-16. **This is the ambiguity the published spec left, and the answer
is that a FileDB v3 document is untyped.**

### 1.6 Byte-exact verification

A walker implementing §1.5 was run over the body (`0 … tagTableOffset`) of two shipped documents.
It must land exactly on the tag table, and its node count must equal footer `-0x14`.

| document | length | footer node count | walked nodes (+root) | body ends at | tag table at | max depth | tags | attributes | non-zero id-word high half |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| `maindata/file.db` | 589,185,296 | 6,650,774 | 6,650,773 (+1 = **6,650,774**) | 589,185,016 | 589,185,016 | 28 | 1,106,453 | 5,544,320 | **0** |
| island `gamedata` (member of `colony01_d_06.a7m`) | 199,016 | 2,323 | 2,322 (+1 = **2,323**) | 197,240 | 197,240 | 9 | 1,019 | 1,303 | **0** |

Both walks consume the body **byte for byte** and reproduce the footer's count exactly. That is the
proof of §1.5.

The island document also demonstrates the value encoding. Its attribute table gives
`GlobalAmbientName = 0x8002`; the record at `0x20` is
`30 00 00 00 | 02 80 00 00 | 73 00 6f 00 75 00 74 00 …` = size 48, id `0x8002`, value
`"south_america_caribic_01"` in UTF-16LE — 24 chars × 2 = 48. Likewise
`FileVersion = 0x8001` → size 4 → `08 00 00 00`; `PlayableArea = 0x8003` → size 16 →
`0,0,128,128`; `WorldSize = 0x8004` → size 8 → `128,128`; `Width/Height = 0x8005/0x8006` →
size 4 → `257`.

> Note the project's "442,067 live records" for `file.db` and the footer's 6,650,774 are different
> quantities: the first counts archive *file entries*, the second counts *document nodes* (every
> path segment is a node).

### 1.7 String interning

Names are interned to a `u16` id and looked up by **FNV-1a 64** over the name bytes.
`CFileTree_ReadSections` @ `0x14007db50` does it twice:

```
uVar9 = 0xcbf29ce484222325;                                   // FNV-1a 64 offset basis
if (uStack_d0 != 0) {
  do {
    uVar9 = (uVar9 ^ *(byte *)(uVar10 + (longlong)puVar8)) * 0x100000001b3;   // FNV prime
    uVar10 = uVar10 + 1;
  } while (uVar10 < uStack_d0);
}
uVar9 = *(ulonglong *)(lVar12 + 0x38) & uVar9;                // bucket = hash & mask
lVar18 = *(longlong *)(*(longlong *)(lVar12 + 0x20) + 8 + uVar9 * 0x10);
...
lStackX_20._0_4_ = (uint)*(ushort *)(lVar18 + 0x30);          // the interned u16 id
```

The same loop appears a second time in the same function for `"ResidentBuffers"`, and
`FileDb_WriteTag` interns through `FUN_1400b1cc0(dict, name)`. So: **id lookup is a hash, the
on-disk table is the id→name map, and ids are stable across a document.**

**Where a new id comes from (2026-11-08).** On the **write** path, a name that is not yet in the
dictionary is assigned the next id from a counter at **`dict + 0x48`**, then inserted. Proof from
`0x141ddecd0` (`"Vertices"` intern, write arm):

```asm
141ddf0c3  cmp  rbx_4, [rbx_1+0x10]      ; name not found in the map
141ddf0cb  mov  rax, [rbx_1+0x48]         ; next id
141ddf0d9  mov  [rbx_1+0x48], rax+1       ; ++counter
141ddf0ec  call 0x1400b2b40               ; insert(map+0x20, name, id)
141ddf0f5  movzx ebx_2, [var_70+0x30]     ; the id just assigned
```

So ids are allocated **sequentially in first-insertion order** from `dict+0x48`, which is why the
shipped documents' ids are dense and start at 1. Note the two distinct helpers: **`0x1400b1f40`**
(lookup used for `"Vertices"` at `0x141ddf263`) and **`0x1400b1cc0`** (the intern used by
`FileDb_WriteTag`); **`0x1400b2b40`** is the insert-on-miss.

### 1.8 The `.a7m` container is not a FileDB document

A shipped `.a7m` starts with `"Resource File V2.2"`. That is the RDA V2.2 header, and
`Rda_ReadHeader` @ **`0x140076d80`** proves the size:

```
lVar3 = (**(code **)(*param_1 + 0x18))(param_1, plVar1, 0x318);   // read 792 bytes
if (lVar3 == 0x318) { ... iVar2 = FUN_14004e8b0(&uStack_28, "Resource File V2.2"); ... }
```

`packages/colony01_d_06/…/colony01_d_06.a7m` (75,399 B):

```
+0x000  char[128]  "Resource File V2.2"
+0x310  u64        15403      <- first-block offset, read as a qword (`MOV RAX,[RDI+0x3a8]`)
+0x318  …          zlib stream
```

and the block header at 15,403 is `flags=1 (compressed), count=1, compressedSize=44,
uncompressedSize=560 (= 1 × 560), next=75367`. The FileDB documents are the *members* of that
archive — which is why the project reads them as `bundlePath + "|rd3d.data"`.

**The container is the archive layer, not the document.** Nothing in §1.3–§1.7 applies to the 792
bytes in front of it.

---

## 2. FileDB — what did *not* need changing

`src/IslandEditor.Formats/FileDb/*` delegates the document parse to the vendored
`AnnoMods.BBDom.dll`, which is a depended-on tool (AGENTS.md). The walk in §1.6 shows BBDom is
**consistent** with the exe on every point this document covers: it round-trips all 301 island
bundles byte-identically (`FileDbDocument.Read` refuses a document that does not re-serialise
identically), it produces the 442,067 `file.db` records, and the 93/176 session numbers hold.
**No code change was made in `src/IslandEditor.Formats/FileDb/`.** The value of §1 is that the
format is now known rather than assumed, so a future BBDom divergence can be judged instead of
guessed.

---

## 3. `.prp` / `.cfg` — the pseudo-XML grammar

### 3.1 The two cited addresses are field readers, not a tokeniser

`FUN_141f05280` @ **`0x141f05280`** is the `.prp` `Prop` (de)serialiser. It branches on
`*(char *)(param_2 + 0x91)` — `0` = write, non-zero = read — and then reads a fixed set of names:

| element | name literal | where it goes |
|---|---|---|
| `Type` | `0x145058714` (inline `"Type"`) | compared against the 9-entry table at **`0x1451f17f0`**; stored as an index at `+0x18`, default `9` |
| `VertexFormat` | **`0x1451eabd8`** | `+0x238` (std::string) |
| `MeshFileName` | **`0x145210458`** | `+0x48` (std::string) |
| `AlwaysVisible` | **`0x1451eb220`** | bit 0 of `+0x21` |
| `Indestructible` | **`0x145210468`** | bit 1 of `+0x21` |
| `ForceHighResShadow` | **`0x1452103f8`** | bit 2 of `+0x21` |
| `ForceZPrePass` | **`0x145210410`** | bit 3 of `+0x21` |
| `EnableReflection` | **`0x145210420`** | bit 4 of `+0x21` |
| `Material` (singular) | **`0x1451f5dd8`** | tried first: `FUN_14008c250(param_2, "Material", 0)` |
| `Materials` (plural) | **`0x145173f50`** | fallback container |
| `Colors` | **`0x1451ea3dc`** | container |
| `Count` | **`0x145070220`** | `+0x260` |
| `Color%d.r` / `.g` / `.b` | **`0x1451ea3d0`** / **`0x1451e9fa8`** / **`0x1451e9f98`** | stride `0x10`, `+0/+4/+8`; `+0xc` is set to `0x3f800000` (w = 1.0) |

`FUN_141ca9ff0` @ **`0x141ca9ff0`** is the material *flag* reader:

| key | name literal | field |
|---|---|---|
| `cOpacity` | **`0x1451eabf8`** | `+0x60` |
| `DIFFUSE_ENABLED` | **`0x1451eac70`** | `+0x61` |
| `cModelDiffTex` | **`0x1451ea598`** | `+0x62` |
| `HEIGHT_MAP_ENABLED` | **`0x1451eac58`** | `+0x63` |
| `USE_DISPLACEMENT_MAPPING` | **`0x1451eac98`** | `+0x64` |
| `ALPHA_BLEND_ENABLED` | **`0x1451eac80`** | bit 0 of `+0x65` |

Both read through one accessor family, so both consume the *same* document object. The grammar is
in that object's builder, not in either function.

### 3.2 The document object

Built by `FUN_14008a4e0` (0x140 bytes). Fields used by the readers:

| off | meaning | proof |
|---:|---|---|
| `+0x08/+0x10/+0x18` | parent-path vector (begin/end/cap) | `FUN_14008c250` push/pop |
| `+0x20` | current node | `*(longlong *)(param_1 + 0x20)` in every accessor |
| `+0x48` | `0` = text tree builder, `1` = binary | `if (*(char *)(puVar13 + 9) == '\0') cVar4 = FUN_14008c860(); else … FUN_14008c420(…)` in `FUN_141d0a860` |
| `+0x91` | read (non-zero) / write (0) | `if (*(char *)(param_2 + 0x91) == '\0')` in `0x141f05280` |
| `+0x138` | byte stream | `(**(code **)(**(longlong **)(param_1 + 0x138) + 0x10))` |

Node = 0x38 bytes, allocated from a pool at `+0xd0`:

| off | field | proof |
|---:|---|---|
| `+0x00` | type descriptor `&UNK_145050908` | `*plVar8 = (longlong)&UNK_145050908` |
| `+0x08` | **name** (char*) | `plVar8[1] = (long long)pcVar4` |
| `+0x10` | **value** (char*) | `param_2[2] = (longlong)pcVar4` |
| `+0x18` | **value length**, `-1` = NUL-terminated | `*(int *)(param_2 + 3) = aiStackX_18[0]` |
| `+0x20` | first child | `if (param_2[4] == 0) param_2[4] = plVar8` |
| `+0x28` | next sibling | `*(longlong **)(param_2[6] + 0x28) = plVar8` |
| `+0x30` | last child | `param_2[6] = plVar8` |

### 3.3 The tokeniser — `FUN_14008eb40` @ `0x14008eb40`

| rule | proof |
|---|---|
| **Whitespace** = `{0x09, 0x0A, 0x0D, 0x20}` | `while ((*uStack_78 < 0x21 && ((0x100002600U >> (char)*uStack_78 & 0x3fU) & 1) != 0))` — bits 9, 10, 13, 32 |
| **A tag** starts at `<` and runs to the **first** `>` | the tag loop appends until `if (cVar10 == '>')` |
| A tag token's **first byte `/`** means close | the parser tests only that byte (§3.4) |
| **Text** = everything up to the next `<` | the text loop breaks on `if (cVar10 == '<')` |
| **`<? … ?>`** is skipped entirely | `if (*(char *)(iVar3 + lVar5) == '?')` then a scan `while (cVar10 != '<')` |
| **`![CDATA[`** yields a raw value | `iVar14 == 7 && *puVar11 == '!' && …byte7 == '['`; then the `]]>` scan at `LAB_14008ee40`, out-param 4 set to `1` |
| **`[CDATA` + u32 LE length + payload** — a length-prefixed binary value, distinct from `![CDATA[` | In `0x14008eb40`: the token must be `'['`, `'C'`, `'D'`, `'A'`, `'T'`, `'A'` (6 bytes, no trailing `[`), then four bytes are assembled little-endian into the out-param — `*arg2 = b0; *arg2 += b1<<8; *arg2 += b2<<16; *arg2 += (b3<<24)` — and exactly that many bytes are copied out, refilling the 0x20000 block through `stream->vtable[0x18]` as needed. Returns the payload pointer, not a NUL-terminated string. |
| **`!-- … `** is skipped as a comment, producing no node | `0x14008c860`: a `'!'` token whose next two bytes are `--` falls through to the next-token fetch at `0x14008ca56` instead of `0x14008c915` (open) or `0x14008c908` (close) |
| Node layout (**inferred from the stores**, not a struct type): `+0x00` vtable `NEF::vftable`, `+0x08` name ptr, `+0x10` value ptr, `+0x18` value length (`-1` = compute strlen+1), `+0x20` first child, **`+0x28` next sibling**, `+0x30` last child | `rdi[1] = token` (name), `rdi[2] = token`, `rdi[3] = 0xffffffff`, `parent[4] = node` / `parent[6][0x28] = node` / `parent[6] = node` |
| Counters accumulated on the document object | `+0xa8` elements, `+0x128` nodes, `+0x130` name bytes, `+0x134` value bytes |
| Trailing `/` before `>` is stripped and arms a pending empty tag | `if ((1 < iVar14) && (… == '/')) { *(undefined1 *)(param_1 + 9) = 1; iVar14 = iVar14 - 1; }` |

### 3.4 The tree builder — `FUN_14008c860` @ `0x14008c860`

| rule | proof |
|---|---|
| **Close iff the token starts with `/`** — the name after the slash is **never compared** | `LAB_14008c908: if (*pcVar4 != '/') goto LAB_14008c911;` then pop |
| **Open** = push the parent, append a child to the current parent | `LAB_14008c911` block: `if (param_2[4] == 0) param_2[4] = plVar8; else *(longlong **)(param_2[6] + 0x28) = plVar8;` |
| **Text sets the current node's value** (last text run in an element wins) | `param_2[2] = (longlong)pcVar4; *(int *)(param_2 + 3) = aiStackX_18[0];` — assigned on every text token |
| **Comment** `<!-- … -->` is skipped | `if ((aiStackX_18[0] < 5) \|\| (*pcVar4 != '!')) goto <close-or-open>;` then `pcVar4[1] == '-' && pcVar4[2] == '-'` → `goto <next token>` |
| Anything else starting with `!` becomes an **open tag** whose name is the rest | falls through to `LAB_14008c911` |
| A stray close tag with an empty stack falls into the *text* branch | `if (puVar9 != puVar7) { pop }` else falls through to `param_2[2] = pcVar4` |
| **Numbers** are parsed by the CRT `strtod` | `FUN_14008bb90`: `func_0x0001443f3c8c(puVar7); *param_3 = (float)(double)…` |

**Nesting is unbounded in the engine.** `FUN_14008c860` is iterative and its parent stack is a
`std::vector` grown by `FUN_140090f10(&puStack_60, puVar7, &plStackX_20)`; the whole function was
decompiled (140 lines) and contains **no comparison against any depth constant**. The only depth
cap found anywhere in this family is in the *FileDB* walker: `FUN_140098930` aborts when
`10000 < (param_1[0x12] - *plVar1 >> 4)`, i.e. at most **10,000** nested levels, at `0x140098930`.
That cap does not apply to `.prp`/`.cfg`.

### 3.5 Shipped data, measured

| set | count | close form | max depth | comments | self-closing |
|---|---:|---|---:|---:|---:|
| `.prp`, the 262 extracted on disk (of 3,405 shipped) | 262 | `</>` in **262/262**; `<Materials>` in **262/262**, direct `<Prop><Material>` in **0** | **4** (`Prop > Materials > Material > field`) | 0 | 0 |
| `.cfg`, 2 sampled of 7,927 shipped (`airship.cfg` 86,544 B, `clipper.cfg` 104,410 B) | 2 | **named**: `<Config><ConfigType>MAIN</ConfigType>` | **7** | 0 | 0 |

Line endings are CRLF, and the engine's own writer emits them: `FUN_141d0b460` contains the literal
`"</>\r\n"` and writes `"</"` (**`0x145050920`**), `">\r\n"` (**`0x145050924`**), `"</>"`
(**`0x145050930`**), `"<"` (**`0x14504d33c`**), `">"` (**`0x14504d348`**), plus the XML entity
escapes `&gt;` (**`0x14504d340`**) and `&amp;` (**`0x14504d360`**).

### 3.6 Code changes (both proven by the above)

**1. `PropNode.Parse` — close-tag rule.** It tested `tag == "/"`, which is right for `.prp` and
wrong for `.cfg`: a `.cfg` close tag is `</ConfigType>`, so every `.cfg` element was left open and
each leaf became a child of the previous one. `FailureMarkers.cs:167` documents that symptom
("PropNode.Parse chains each leaf under the previous one"). Changed to `tag.StartsWith('/')`,
which is exactly the engine's test at `LAB_14008c908` (`if (*pcVar4 != '/')`).

**2. `PropDescriptor.Read` — accept `<Material>` under `<Prop>`.** `0x141f05280` tries the singular
form first (`0x1451f5dd8`) and only then `Materials` (`0x145173f50`). The reader handled only the
plural form, so a singular-form `.prp` would have produced **zero** materials. Both forms are now
accepted; the per-material mapping was extracted to `ReadMaterial` so the two paths cannot drift.
No shipped `.prp` uses the singular form (0/262), so this is a completeness fix with no behaviour
change on shipped data.

`AnnoMods.BBDom`, the RDA reader and texconv were not touched.

---

## 4. Address index

```
FileDB
  0x14009c4b0  rdsdk::CInOutBinary::ReadFromFile   file -> buffer + MD5. NOT the format.
  0x1400e0db0  boot_load_filedb_and_config         loads maindata/file.db, checksum.db
  0x14007d2a0  CFileTree_Load
  0x14007db50  CFileTree_ReadSections              FNV-1a-64 name -> u16 id
  0x140099120  FileDb_ParseFooter                  24-byte footer, sentinel 0xFFFFFFFD
  0x140098930  FUN_140098930                       node walker: stride 8+align8(size), id rules
  0x140098f20  FileDb_WriteTag                     header = u32 size; u16 id; u16 0
  0x140098ec0  FileDb_WriteEnd                     terminator = zero u64
  0x1400988b0  FUN_1400988b0                       two dicts, bases 1 and 0x8000
  0x14009c350  FileDb_SelectChunk                  child id at node+0x10 -> +4
  0x14009b810  FileDb_ReadByte                     1-byte accessor
  0x14009dca0  FileDb_ReadString                   UTF-16, *puVar3 >> 1 chars
  0x14009da60  FileDb_ReadStringField              UTF-16 by name
  0x14009c060 / 0x14009bf10  table readers called from FileDb_ParseFooter
  0x140076d80  Rda_ReadHeader                      "Resource File V2.2", 0x318 = 792 bytes
  0x1450551f8  "maindata/file.db"   0x1450551c8  "maindata/checksum.db"

prop / cfg
  0x141f05280  .prp Prop serialiser         0x141ca9ff0  material flag reader
  0x14008a4e0  document ctor                0x14008c860  tree builder (pseudo-XML)
  0x14008eb40  tokeniser                    0x14008c420  tree builder (binary variant)
  0x14008c250  descend into child by name   0x14008b280  leave child
  0x140077b40  string field                 0x140077d90  bool field
  0x1400903e0  int field                    0x14008bb90  float field (strtod)
  0x14008a330  node value (string or hex)   0x140090500  root node
  0x141d0a860  .cfg material-set loader     0x141d0b460  .cfg loader (writes "</>\r\n")
  0x141edac80  prop-model / .rdm loader
  0x1451f17f0  9-entry Type table           0x1451f5dd8  "Material"   0x145173f50  "Materials"
```

---

## 5. Verification

Built to a fresh directory:
`dotnet build src\IslandEditor.Viewer\IslandEditor.Viewer.csproj -c Debug -p:Platform=x64 -o
C:\Users\vadim\AppData\Local\Temp\opencode\annore\viewer_isl` — 0 errors.

```
SequenceCore.exe --sessions "<Anno 1800>"
  templates 93  elements 176  resolved 176  missing 0  malformed 0  unreadable 0
  island infos 301  source maps 301  missing 0

IslandViewer.exe "<Anno 1800>" moderate_3rdparty06_01 --dump-props
  props    99 prop file(s), 99 descriptor(s), 99 .rdm mesh(es), 1,848 instance(s)
  props    93,426 unique vertices / 88,873 triangles; instance-weighted 1,495,130 / 1,169,108
  props    diffuse 99 resolved, 0 missing (psd -> <stem>_0.dds)
  props    99 model(s), 1,848 instance(s), 93,426 unique vertices, 88,873 unique triangles
```

**No movement in any required number.** Both runs are identical to the pre-change baseline.

---

## 6. UNKNOWN — what this document does *not* prove

1. **Footer `-0x08` = `8`.** Constant `8` in both documents examined. `FileDb_ParseFooter` reads it
   into `uStack_28` and only tests its high half for the `-3` sentinel, so its meaning is not
   established. It is **not** substituted anywhere in our code.
2. **The 16-byte footer variant.** `FileDb_ParseFooter` accepts a shape whose u32 at `len-4` is
   `0xFFFFFFFE`. Not found in either document examined, so its field layout is unknown.
3. **`FUN_14009c060` / `FUN_14009bf10` were not decompiled line by line.** The dictionary layout in
   §1.4 is read off the bytes of `file.db` and of the island `gamedata`, and it is consistent with
   the two offsets `FileDb_ParseFooter` hands those functions — but the readers themselves were not
   proven instruction by instruction.
4. **Name encoding beyond ASCII.** Every observed name is ASCII. Whether the engine treats them as
   UTF-8 or Latin-1 is unknown; a non-ASCII name has not been observed.
5. **Non-zero `size` on a tag record.** All 1,107,472 tag records walked had `size == 0`. The walker
   `FUN_140098930` would skip `align8(size)` bytes regardless, so what a non-zero tag size *means*
   is unknown.
6. **`checksum.db`.** Loaded by `LoadFileWithHash` (`0x1400e0450` is a 1-byte thunk in this project;
   the real body was not decompiled). Its layout is unknown. The project's checksum check passes, but
   that is a shipped-data result, not an exe-derived one.
7. **The 792-byte `.a7m` header beyond `+784`.** `+784` is the first-block offset (`RdaDirectory`
   reads it as an i64). The remaining header bytes are zero in every island bundle examined; their
   meaning is unknown.
8. **No version field exists inside a FileDB v3 document.** This is an absence claim with a stated
   scan: the byte-exact walk of §1.6 starts at offset `0` and consumes the body to the tag table with
   no header, on both documents. `FileDbDocument.Version` therefore reports BBDom's *wrapper*
   discriminator, not a value from the file. Whether BBDom's "version 1 = compressed" wrapper exists
   in the engine was not found — the engine's own per-file compression is the RDA block layer.
9. **`.cfg` depth is sampled, not exhaustive.** 2 of 7,927 files. The engine imposes no bound (§3.4),
   so there is no bound to report; the observed maximum is 7.
10. **The `Type` enum name→index mapping** is the table order at `0x1451f17f0`
    (`SimplePBR, Plant, Grass, Pebble, Arctic, Decal, Terrain, "Decal Detail", Impostor`). Which
    `.prp` uses which index was not counted.
11. **Self-closing `<Name/>`.** The engine's tokeniser arms a pending empty tag and the tree builder
    has no case for it, so `<Name/>` is *not* equivalent to `<Name>…</>`. Zero occurrences were found
    in `.prp` (0/262) and in the two `.cfg` sampled, so the engine's actual behaviour on one is
    inferred from the code path, not observed.
