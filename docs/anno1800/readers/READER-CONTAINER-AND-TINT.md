# RDA `.a7m` container reader and the tint `.dds` page path

Game: 1800        Topic: readers
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Engine: `Anno1800.exe`, image base `0x140000000`. All addresses are virtual addresses in that image.
Project used: `ghproj_rdr2` (a private copy of `ghproj_anim`).

Every claim below is one of:

* **PROVEN** — an instruction at a stated address performs exactly the stated access, and/or the
  shipped bytes agree.
* **INFERRED** — follows from the code but the individual link was not disassembled.
* **UNKNOWN** — not established; the scans that were run are listed in §10.

Sample sizes are stated with each structural claim.

---

## 0. Summary

| question | answer |
|---|---|
| container header | `0x318` bytes at file offset 0, magic `"Resource File V2.2"` at `+0x00`, first block offset (u64) at `+0x310` |
| block table | singly linked list of `0x20`-byte headers; block data sits **immediately before** its own header |
| directory entry | `0x230` bytes: name `wchar_t[260]` at `+0x00`, then 5 × u64 at `+0x208/0x210/0x218/0x220/0x228` |
| compression | block payloads: zlib (`FUN_140093560` → `FUN_140166520`). member payloads: zlib, and the reader **hard-requires the 2-byte header `78 01`** |
| fetch by name | `PathTrie_Find` (`0x14009fb60`) over a per-directory trie; the node value carries archive index, absolute offset, compressed size, uncompressed size, block flags |
| tint path | `page+0x65 == 0` selects **BC1 DDS**; `!= 0` selects **`.ctt`**. Tint pages use DDS. |
| tint DDS | `DDS `, `DXT1`, 512×512, 1 mip, 128-byte header, payload = raw BC1 blocks with no per-mip padding |
| DDS reader | `FUN_141db9090` — accepts `DXT1/DXT3/DXT5/BC4U/BC5U/DX10(+dxgiFormat)` and uncompressed RGB(A) |

---

## 1. Function map (container side)

| address | role | proven by |
|---|---|---|
| `0x140076290` | constructs the archive-stream object, vtable `0x145050388`, zeroes the `0x318` header area and the block state | `0x1400762ab LEA RAX,[0x145050388]` |
| `0x140076d80` | `Rda_ReadHeader` — reads and validates the 792-byte header | see §2 |
| `0x140076ea0` | `Rda_NextBlock` — walks the block chain | see §3 |
| `0x140076f80` | `Rda_LoadBlock` — reads + inflates one block, exposes its entry array | see §3.3 |
| `0x14007e480` | `CArchive_ReadDirectory` — header → blocks → entries → trie | see §4 |
| `0x14009f700` | `PathTrie_Insert` | see §5 |
| `0x14009fb60` | `PathTrie_Find` | see §5 |
| `0x140080910` | `VFS_Stat` — name → (archive index, offset, sizes, flags) | see §5.2 |
| `0x140080e20` | `VFS_Size` | §5.2 |
| `0x140080500` | `VFS_Exists` | §5.2 |
| `0x14007f5f0` | `CArchive_Mount` (path → mount) | §6 |
| `0x14007f870` | `CArchive_MountEx` (path → mount, returns member size) | §6 |
| `0x14007f290` | stream-open hook: mounts the containing archive on first read | §5.3 |
| `0x140077110` | member read dispatcher: seek, then stored-copy / zlib-inflate / in-memory-copy | §5.3 |
| `0x1400935e0` | streaming zlib inflate for members | §5.4 |
| `0x140093560` | block inflate (`uncompress` wrapper) | §3.3 |
| `0x140166520` | zlib decompression entry, called as `(dst, &dstLen, src, &srcLen)` | §3.3 |

Archive-stream object (constructed by `0x140076290`), vtable `0x145050388`:

| offset | meaning | proven by |
|---|---|---|
| `+0x00` | vptr | `0x1400762ab LEA RAX,[0x145050388]` |
| `+0x58` | OS file handle, read through `[DAT_144ec9518]` | `FUN_140074c90` (slot `+0x18`) third branch |
| `+0x98` | the `0x318`-byte container header | `0x140076d95 LEA RBX,[RCX+0x98]` |
| `+0x3a8` | first block offset, copied from `header+0x310` | `0x140076e5b MOV RAX,[RDI+0x3a8]` |
| `+0x3b8` | compressed-block scratch pointer | `0x140076f94 LEA RDI,[RCX+0x3b8]` |
| `+0x3c0` | current block header (`0x20` bytes) | `0x140076edb LEA RDX,[RBX+0x3c0]` |
| `+0x3e0` | second (`flags&4`) block sub-header, `0x10` bytes | `0x140077086 LEA RDI,[RBX+0x3e0]` |
| `+0x3f0` | second block scratch pointer | `0x140076fb0 LEA RSI,[RBX+0x3f0]` |
| `+0x400` | current block offset (walk cursor) | `0x140076eb6 MOV RDI,[RBX+0x400]` |
| `+0x410` | decompressed block buffer wrapper (shared-ptr object) | `0x14007706b LEA RCX,[RBX+0x410]` |
| `+0x420` | archive base offset — added to every `SEEK_SET` | `0x140076391 MOV qword ptr [RBX+0x420],RDI` (set in the ctor); `0x140076680` adds it when `origin==0` |
| `+0x428` | size override used by `size()` when `+0x50 != 0` | `0x1400766c0` body |

Virtual slots of `0x145050388` used by the reader (all resolved, none guessed):

| slot | address | role | proof |
|---|---|---|---|
| `+0x18` | `0x140074c90` | `read(buf, n)` | returns bytes copied; three sources: in-memory buffer `+0x80`, `ReadFile` on `+0x58`, mapped view `+0x60` |
| `+0x20` | `0x140076680` | `seek(pos, origin)` | `if (origin==0) pos += [this+0x420]` then `FUN_140075550` |
| `+0x28` | `0x1400766a0` | `tell()` | `FUN_140075690() - [this+0x420]` |
| `+0x30` | `0x1400766c0` | `size()` | `[this+0x428]` if `[this+0x50]` else `FUN_140075720()` |
| `+0x40` | `0x140076620` | `open(path)` | `thunk_FUN_14684dbd0` → `CFileIO_Open` |
| `+0x48` | `0x140076650` | `close()` | ends in `FUN_140075b10` (release) |

(`0x140076680` and `0x1400766c0` are not defined as functions in the project; they were created
in-memory with `decomp --create` to read them. That is a project gap, not a code gap.)

---

## 2. Header — `0x318` (792) bytes at offset 0  — PROVEN

```
0x140076d95  LEA  RBX,[RCX+0x98]     ; destination = archive+0x98
0x140076d9c  MOV  R8D,0x318          ; 792 bytes
0x140076da5  CALL qword ptr [RAX+0x18]   ; vtable+0x18 = read()
0x140076da8  CMP  RAX,0x318
0x140076dae  JNZ  0x140076e7c        ; short read -> fail
```

Magic compare:

```
0x140076df8  LEA  RDX,[0x145050360]  ; "Resource File V2.2"
0x140076e04  CALL 0x14004e8b0        ; wstring compare, 0 == equal
```

`0x145050360` holds the bytes `52 65 73 6f 75 72 63 65 20 46 69 6c 65 20 56 32 2e 32 00 00`
= `"Resource File V2.2"` (dumped from memory; `ptrstr` mis-read it as a pointer array, the raw
qwords `0x656372756f736552` / `0x325620656c694620` / `0x0000322e` decode to the same string).

Field used by the reader:

```
0x140076e5b  MOV  RAX,qword ptr [RDI+0x3a8]   ; = header+0x310
0x140076e62  MOV  qword ptr [RDI+0x400],RAX   ; current block offset
```

So the **only** header field this code consumes is the u64 at `header+0x310` = first block offset.

Shipped-file check — all 5 `.a7m` files in `packages\`:

| file | size | non-zero header bytes | `u64 @0x310` |
|---|---|---|---|
| `colony01_d_06.a7m` | 75 399 | 20 | `0x3c2b` |
| `colony01_m_06.a7m` | 2 563 156 | 21 | `0x635e8` |
| `colony03_a01_01.a7m` | 1 365 558 | 21 | `0x4668d` |
| `colony03_d_02.a7m` | 20 103 | 20 | `0x21a3` |
| `moderate_3rdparty06_01.a7m` | 493 984 | 21 | `0x22662` |

Every byte of the 792-byte header except the 18-byte magic (`0x00..0x11`) and the u64 at `0x310`
is zero in all five files. The reader never looks at anything else, so **no other header field is
established**. Do not invent version/dir-count fields.

---

## 3. Block table — PROVEN

### 3.1 The `0x20`-byte block header (at `archive+0x3c0` while walking)

```
0x140076edb  LEA  RDX,[RBX+0x3c0]
0x140076ee2  MOV  R8D,0x20          ; read exactly 32 bytes
0x140076eeb  CALL qword ptr [RAX+0x18]
```

| block+ | type | meaning | proof |
|---|---|---|---|
| `+0x00` | u32 | flags | `0x140077001 TEST byte ptr [RBX+0x3c0],0x4`; `0x14007702c MOV EAX,[RBX+0x3c0]` |
| `+0x04` | u32 | entry count (max `0x989680` = 10 000 000) | `0x140076f1c MOV ECX,[RBX+0x3c4]`; `0x140076f26 CMP ECX,0x989680` |
| `+0x08` | u64 | stored (compressed) size, must be < 4 GiB | `0x140076f33 CMP qword ptr [RBX+0x3c8],0xFFFFFFFF` |
| `+0x10` | u64 | uncompressed size, must be < 4 GiB | `0x140076f3c CMP qword ptr [RBX+0x3d0],0xFFFFFFFF` |
| `+0x18` | u64 | next block offset | `0x140076eee MOV RAX,[RBX+0x3d8]`; `0x140076efe MOV [RBX+0x400],RAX` |

Flags bits that are actually tested:

| bit | meaning | proof |
|---|---|---|
| `0x1` | block payload is zlib-compressed | `0x14007704b TEST AL,0x1` → `0x140093560` |
| `0x2` | verify checksum after decompress | `0x140077032 TEST AL,0x2` → `0x14006ba80(buf,size)` |
| `0x4` | block has a second payload + `0x10`-byte sub-header | `0x14007707a TEST byte ptr [RBX+0x3c0],0x4` |

### 3.2 Chain termination

```
0x140076eb6  MOV  RDI,[RBX+0x400]        ; current
0x140076ebd  CALL qword ptr [RAX+0x30]   ; size()
0x140076ec0  CMP  RDI,RAX
0x140076ec3  JZ   0x140076f67            ; current == size -> done, return 0
...
0x140076f0a  CALL qword ptr [RAX+0x30]
0x140076f13  CMP  qword ptr [RBX+0x400],RAX
0x140076f1a  JA   0x140076f57            ; next > size -> done
```

`Rda_NextBlock` returns `archive+0x3c0` (the block header) while entries remain, `0` at the end.

### 3.3 Block payload location and decompression

```
0x140076fe4  MOV  RAX,qword ptr [RBX]
0x140076fe7  CALL qword ptr [RAX+0x28]   ; tell()  == blockOffset + 0x20
0x140076fea  MOV  RDX,-0x20
0x140076ff4  SUB  RDX,qword ptr [RBX+0x3c8]  ; RDX = -0x20 - compressedSize
0x140076ffb  ADD  RDX,RAX                    ; RDX = tell() - 0x20 - compressedSize
0x140077008  LEA  RBP,[RDX-0x10]         ; if flags&4, another -0x10
0x14007700c  CMOVZ RBP,RDX
0x140077016  CALL qword ptr [RAX+0x20]   ; seek(payloadPos, SEEK_SET)
0x140077029  CALL qword ptr [RAX+0x18]   ; read(compressedSize)
```

i.e. **payloadPos = blockHeaderOffset − compressedSize**, and for `flags&4` blocks another `−0x10`,
so the on-disk order is:

```
[ sub payload ][ 0x10 sub-header ][ main payload ][ 0x20 block header ]
```

The `flags&4` sub-header is read separately at `0x140077099` (`read(0x10)` into `archive+0x3e0`); its
first u32 is the sub payload's size (`0x14007709c MOV ECX,[RDI]`), and the sub payload is then read
from `mainPayloadPos − subSize` (`0x1400770a3 SUB RBP,[RDI]` … `0x1400770c4 CALL [RAX+0x18]`).

Decompress: `0x14007705f CALL 0x140093560` with `(buffer, compressedSize, uncompressedSize)`.
`FUN_140093560` allocates `uncompressedSize`, calls `FUN_140166520(dst,&dstLen,src,&srcLen)` and
reports through `rdsdk__CZipUtils__LogError` — a zlib `uncompress`.

Then `0x140077075 CALL 0x140091830` wraps the decompressed buffer in a shared object at
`archive+0x410`; `CArchive_ReadDirectory` indexes it as `entry[i] = base + i*0x230`.

Verified against `colony03_d_02.a7m` (2 blocks):

```
block @0x21a3 flags=0x1 count=1 compSize=42  uncompSize=560 next=0x4e67  data=0x2179..0x21a3
block @0x4e67 flags=0x1 count=1 compSize=40  uncompSize=560 next=0x4e87  data=0x4e3f..0x4e67
```
Both payloads inflate with `zlib.decompress(..., wbits=15)` to exactly `uncompSize` (560) bytes.
`data + compSize == blockHeaderOffset` for both — the "payload precedes its header" rule holds.

---

## 4. Directory entry — `0x230` (560) bytes  — PROVEN

`CArchive_ReadDirectory` `0x14007e480`:

```
0x14007e7de  MOV  R9,qword ptr [R14+0x220]
0x14007e7e5  MOV  R10D,dword ptr [RSI]        ; RSI = block header -> block flags
0x14007e7e8  MOV  RDX,qword ptr [R14+0x210]
0x14007e7ef  MOV  R8,qword ptr [R14+0x218]
0x14007e7fa  ADD  RCX,qword ptr [R14+0x208]   ; RCX = block base position
0x14007e809  MOV  qword ptr [RBP],RCX         ; value+0x08
0x14007e80d  MOV  qword ptr [RBP+0x08],RDX    ; value+0x10
0x14007e811  MOV  qword ptr [RBP+0x10],R8     ; value+0x18
0x14007e815  MOV  qword ptr [RBP+0x18],R9     ; value+0x20
0x14007e819  MOV  dword ptr [RBP+0x20],R10D   ; value+0x28
0x14007e856  LEA  RCX,[R13+0x28]              ; trie at CArchive+0x28
0x14007e862  CALL 0x14009f700                 ; PathTrie_Insert
```

The name is read from entry `+0x00` by `FUN_140051850` (`0x14007e6e2`), i.e. a NUL-terminated
UTF-16 string at the start of the 560-byte record; the stride is proven by
`0x14007e6bf IMUL R14,RAX,0x230`.

| entry+ | type | meaning | evidence |
|---|---|---|---|
| `+0x000` | `wchar_t[260]` | member name | `FUN_140051850(&str, entry)` at `0x14007e771`; `"rd3d.data"` / `"gamedata.data"` read back from the shipped files |
| `+0x208` | u64 | absolute byte offset of the member payload | `ADD RCX,[R14+0x208]` — matches file layout, see below |
| `+0x210` | u64 | **compressed** size (bytes stored) | `MOV RDX,[R14+0x210]` → trie value `+0x10` → `CArchive_MountEx` param_4 |
| `+0x218` | u64 | **uncompressed** size | `MOV R8,[R14+0x218]` → trie value `+0x18` → `VFS_Stat` size out |
| `+0x220` | u64 | 0 in all 5 shipped files | read, meaning not established |
| `+0x228` | u64 | 0 in all 5 shipped files | read, meaning not established |

Cross-check on `colony03_d_02.a7m`:

```
entry 'gamedata.data' off=0x318  +210=7777   +218=58286   +220=0 +228=0
entry 'rd3d.data'     off=0x21c3 +210=11388  +218=270947  +220=0 +228=0
```

`0x318` is exactly the end of the `0x318`-byte header, and `0x21c3` is exactly
`block1Header(0x21a3) + 0x20` — so `+0x208` is the byte immediately after the block header that
introduced the entry. Both payloads start with `78 01` and inflate to exactly `+0x218` bytes at
`+0x210` bytes consumed. **`+0x210` = stored size, `+0x218` = decompressed size** is therefore proven
from data as well as from the code path.

---

## 5. Member fetch by name

### 5.1 The trie — PROVEN

`PathTrie_Insert` `0x14009f700`:

```
0x14009f7bd  ADD  CX,0x20         ; A..Z -> a..z  (in the copy loop)
0x14009f7da  CALL 0x1400a03b0     ; split path into directory + leaf
0x14009fa13  CALL 0x1400a0db0     ; map lookup/create at trie+0x18
0x14009f9dc  CALL 0x14009f700     ; recurse into the sub-trie for a directory
0x14009f998  CALL 0x1400a0f20     ; insert the node into the trie
```

* names are **lower-cased** before insertion and before lookup (`0x14009f7bd` and the mirror in
  `PathTrie_Find`);
* the path is split into directory + leaf, and a directory gets a nested trie at `node+0x40`
  (`0x14009f9dc CALL PathTrie_Insert(puVar11[8], ...)`);
* the stored value is **7 qwords (0x38 bytes)**, copied unconditionally → last insert wins.

`PathTrie_Find` `0x14009fb60` walks the component trie at `trie+8` and returns the value pointer or 0.

Trie value layout (derived from the `MOV` block quoted in §4, and from the consumers):

| value+ | type | meaning | consumer |
|---|---|---|---|
| `+0x00` | u32 | archive index (into `CArchive+0x50`, elements of `0x28`) | `VFS_Stat` `0x140080910` calls `ArchiveFiles_At(CArchive, *value)` |
| `+0x08` | u64 | absolute payload offset | `VFS_Stat` out-param 4; `CArchive_MountEx` seeks here |
| `+0x10` | u64 | compressed size | `CArchive_MountEx` `MOV RDX,[R14+0x210]` path |
| `+0x18` | u64 | uncompressed size | `VFS_Stat` out-param 5; `CArchive_MountEx` compares it with the requested size |
| `+0x20` | u64 | `entry+0x220` | `VFS_Size` `0x140080e20` returns `*(u64*)(node+0x20)` |
| `+0x28` | u32 | **block flags** (verbatim copy of block `+0x00`) | `VFS_Exists` tests bit 3; `CArchive_MountEx` tests bit 2; `FUN_140077110` uses bits 0/1/2/3 |
| `+0x2c` | u32 | index of this archive in `CArchive+0xb0` | `0x14007e7c7 MOV R11,qword ptr [R13+0xb8]` … `0x14007e7d5 SAR R11,0x4` |
| `+0x30` | ptr | shared lock/buffer object | `MOV qword ptr [RBP+0x30],RBX` (`RBX = CArchive+0xa8`) |

### 5.2 The fetch sequence

```
VFS_Stat(0x140080910)                       ; 0x140080910
  lock CArchive+0xa8
  value = PathTrie_Find(CArchive+0x28, name) ; 0x14009fb60
  *outArchivePath = ArchiveFiles_At(CArchive, *(u32*)value)
  *outPos   = *(u64*)(value+0x08)
  *outSize  = *(u64*)(value+0x18)
  *outFlags = *(u32*)(value+0x28)
```

`VFS_Open` `0x140080740`, `VFS_Size` `0x140080e20`, `VFS_Exists` `0x140080500` are the sibling
entry points; each of them calls `PathTrie_Find(lVar + 0x28, name)` on the same `CArchive+0x28`
trie.

### 5.3 Reading the member

`0x140074c90` (vtable `+0x18`, `read`) has three sources. The third branch is the container path:

```
0x140074c90  if ([this+0x68] != 0 && [this+0x60] == 0) {
                if ([this+0x68] <= n) {
                    [this+0x60] = buf;
                    c = FUN_14007f290(0, this);   // mount + read whole member
                    [this+0x60] = 0;
                    ...
```

`FUN_14007f290` `0x14007f290` → `CArchive_MountEx(0x14007f870, path, destBuffer, &size)`
(`0x14007f2f8 CALL 0x14007f870`), which:

```
piVar6 = FUN_140080f30()                     ; the trie value
uStack_490 = *(u64*)(piVar6+4)               ; value+0x10 = entry+0x210  (compressed size)
uVar11     = *(u64*)(piVar6+6)               ; value+0x18 = entry+0x218  (uncompressed size)
if (*param_4 != 0 && *param_4 != uVar11) fail
FUN_140076290(stream)                        ; build an archive stream
if ((*(byte*)(piVar6+10) & 4) == 0) {        ; value+0x28 = block flags, bit 2
     ... open the file handle for archive *piVar6 ...
} else { lVar9 = *(longlong*)(piVar6+0xc); } ; value+0x30 = in-memory blob
cVar3 = FUN_140077110(stream)                ; read + decompress
*param_4 = uVar11
```

`FUN_140077110` `0x140077110` is the actual member reader. Its arguments are
`(stream, ?, offset, &compSize, &uncompSize, flags, &outBuffer)`:

| branch | condition | action |
|---|---|---|
| invalid | `0x140077148 TEST DIL,0x8` | return 0 |
| in-memory | `0x140077152 TEST DIL,0x4` | `0x140077195 ADD RDX,RBP` (offset) + `0x140077198 CALL 0x1443d82b0` — `memcpy(out, [archive+0x3f0] + offset, uncompSize)` |
| stored | `0x1400771ce TEST DIL,0x1` / `JZ 0x140077239` | `0x1400771bb CALL [RAX+0x20]` = `seek(offset, SEEK_SET)`; `0x140077248 CALL [RAX+0x18]` = `read(compSize)`; `0x14007725c CALL 0x14006ba80` checksum when `flags&2` |
| compressed | `0x1400771ce` / `JNZ` | `0x140077212 CALL 0x1400935e0` — streaming inflate |

`0x1400771c6 CALL 0x1443d6124` is the allocator used when the caller passed no buffer.

### 5.4 The member inflate — PROVEN, and it is strict

`FUN_1400935e0` `0x1400935e0`:

```
0x140093856  CALL qword ptr [RAX+0x18]   ; read 2 bytes through the stream vtable
0x140093859  CMP  byte ptr [RBP+0x77],0x78
0x14009385d  JNZ  0x1400938b4            ; must be 0x78
0x14009385f  CMP  byte ptr [RBP+0x78],0x1
0x140093863  JNZ  0x1400938b4            ; must be 0x01
0x140093865  ADD  dword ptr [R12+0x8],-0x6   ; compressedLen -= 6 (2 header + 4 Adler-32)
0x140093870  MOV  dword ptr [R12+0x18],0x100000  ; 1 MiB output chunk
0x14009389a  CALL 0x1401667d0            ; inflate loop
```

Consequences:

* a compressed member **must** start with the exact two bytes `78 01`. `78 9c`, `78 da`, `78 5e`
  are all rejected. All 5 shipped `.a7m` files start their members with `78 01`.
* the last 4 bytes are treated as the Adler-32 trailer and excluded from the input length.
* output is produced in 1 MiB chunks.

---

## 6. Mounting and nesting

* `CArchive_Mount` `0x14007f5f0` and `CArchive_MountEx` `0x14007f870` both:
  `CArchive_ReadDirectory(tmpArchive, path, …)` → recurse with the same function for any entry whose
  payload itself begins with `"Resource File V2.2"`.
* The recursion test (`CArchive_ReadDirectory`):
  ```
  14007e87b  MOV  RBX,qword ptr [R14+0x208]   ; candidate nested-archive offset
  14007e882  TEST byte ptr [RSI],0xf          ; RSI = block header -> low 4 flag bits
  14007e89c  CALL qword ptr [RAX+0x28]        ; tell()  -> saved
  14007e8b4  CALL R9                          ; seek(entry+0x208, SEEK_SET)
  14007e8bf  MOV  R8D,0x104
  14007e8d0  CALL R9                          ; read(0x104 bytes into RBP+0x470)
  14007e8e8  CALL R9                          ; seek(saved, SEEK_SET)
  14007e8eb  CMP  RBX,0x104                   ; must be a full 260-byte read
  14007e8fb  LEA  RDX,[0x145050360]           ; "Resource File V2.2"
  14007e909  CALL 0x1443f7b00                 ; memcmp
  14007e910  JNZ  0x14007eb2e                 ; not a nested archive
  ```
  So a nested RDA is detected by a `0x104`-byte prefix compare at the member offset, and only for
  blocks whose flag word has **no** low-4 bits set.
* Nested archives are handled by `archive+0x420` (base offset): the `seek` slot `0x140076680` adds it
  for `SEEK_SET`, the `tell` slot `0x1400766a0` subtracts it. Member offsets in a nested archive are
  therefore relative to the nested archive start, which is why the shipped top-level `.a7m` entry
  offsets (`0x318`, `0x21c3`) are file-absolute (base = 0).

---

## 7. Tint `.dds` path

### 7.1 Where tint pages live

`FUN_141dd7c70` `0x141dd7c70` (island setup) stores the two base paths:

```
page+0x530 = "<path>/normalmaps/"     ; 0x141dd7d0d LEA RDX,[0x145201480] "/normalmaps/"
page+0x610 = "<path>/tintmaps/"       ; 0x141dd7d71 LEA RDX,[0x145201468] "/tintmaps/"
FUN_141ddcd00(page+0x148, path)       ; mesh pages
```

The two page containers are laid out `0xe0` bytes apart (`0x4c0` normal, `0x5a0` tint), and their
base-path wstrings sit at `+0x70` (`0x4c0+0x70 = 0x530`, `0x5a0+0x70 = 0x610`); the wstring is
ptr `+0x70`, size `+0x80`, capacity `+0x88`.

Page-container fields used below:

| offset | meaning | proof |
|---|---|---|
| `+0x65` | **format flag**: `0` → DDS/BC1, non-zero → `.ctt` | `0x141dd0206 CMP byte ptr [R13+0x65],0x0` in `FUN_141dd00d0`; same byte tested in `FUN_141dcfb40` |
| `+0x70` | base path wstring | `FUN_141dcfb40` `LEA RDI,[param_1+0x70]` |
| `+0xb8`/`+0xc0` | vector of `0x50`-byte page records | `FUN_141dd00d0` `lVar3 = [+0xc0] - [+0xb8]; /0x50` |
| `+0xd8` | load-throttle tick | `FUN_141dcfb40` |

### 7.2 The predicate: what differs for tint

`FUN_141dd00d0` `0x141dd00d0` (writer) and `FUN_141dcfb40` `0x141dcfb40` (reader) branch on the
**same** `page+0x65` byte and nothing else:

```
writer 0x141dd00d0:
  0x141dd0206  CMP byte ptr [R13+0x65],0x0     ; 0 -> DDS branch
  0x141dd027a  CMP qword ptr [RBX+0x38],0x0    ; per-tile DDS image list
  0x141dd02d0  CALL 0x141dd1de0                ; collect the mips
  0x141dd0309  CALL 0x141fccaf0                ; rdsdk__WriteBC1ImageToDDS
  0x141dd020d  CMP qword ptr [RBX+0x50],0x0    ; per-tile CTT data
  0x141dd0265  CALL 0x141dd2540                ; .ctt writer

reader 0x141dcfb40:
  if (*(char*)(page+0x65) == 0) { FUN_141dd1d50(path, ...)          // ".dds"
                                  FUN_141ebca50(loader, path, &desc, 0, ...) -> element+0x38 }
  else                         { path = "...x%d.ctt";
                                  FUN_141f78490(...)                 -> element+0x40 }
```

So *normal* map containers have `+0x65 != 0` (they ship `.ctt`) and *tint* containers have
`+0x65 == 0` (they ship `.dds`). This is proven by the shipped output across **every** package:

| directory | `.dds` | `.ctt` |
|---|---|---|
| `**\normalmaps\**` | 0 | 584 |
| `**\tintmaps\**` | 741 | 0 |

> Note on direction. `FUN_141dbeeb0` and `FUN_141dd00d0` are **writers** (they end in
> `rdsdk__CInOutBinary__WriteToFile` / `rdsdk__WriteBC1ImageToDDS`), so they define the on-disk
> format but do not read it. `FUN_141dcfb40` is the reader-side page accessor. The context note
> calling `FUN_141dbeeb0` a "loader" is wrong; it is the island **serializer**.

### 7.3 The DDS header the engine writes — PROVEN byte for byte

`rdsdk__WriteBC1ImageToDDS` `0x141fccaf0`. The header is built at `RBP+0x30` and written with one
`WriteFile`-class call:

```
0x141fcce2b  MOV  dword ptr [RBP+0x30],0x20534444      ; "DDS "
0x141fcce32  MOV  dword ptr [RBP+0x34],0x7c            ; dwSize 124
0x141fcce39  MOV  dword ptr [RBP+0x38],0x83007         ; dwFlags
0x141fcce40  MOV  EAX,[RSI+0x4]                        ; desc->hBlocks
0x141fcce43  SHL  EAX,0x2
0x141fcce46  MOV  dword ptr [RBP+0x3c],EAX             ; dwHeight
0x141fcce49  MOV  EAX,[RSI]                            ; desc->wBlocks
0x141fcce4b  LEA  EAX,[RAX*0x4]
0x141fcce52  MOV  dword ptr [RBP+0x40],EAX             ; dwWidth
0x141fcce55  ADD  EAX,0x3
0x141fcce58  SHR  EAX,0x2
0x141fcce60  CMP  EAX,EBX                              ; max(1, wBlocks)
0x141fcce65  LEA  EAX,[RBX*0x8]
0x141fcce6c  MOV  dword ptr [RBP+0x44],EAX             ; dwPitchOrLinearSize
0x141fcce6f  MOV  dword ptr [RBP+0x48],R15D            ; dwDepth = 0
0x141fcce73  MOV  dword ptr [RBP+0x4c],EDI             ; dwMipMapCount = param_3
0x141fcce76  MOV  dword ptr [RBP+0x7c],0x20            ; ddspf.dwSize
0x141fcce7d  MOV  dword ptr [RBP+0x80],0x4             ; ddspf.dwFlags = DDPF_FOURCC
0x141fcce87  MOV  dword ptr [RBP+0x84],0x31545844      ; ddspf.dwFourCC = "DXT1"
0x141fcce91  MOV  qword ptr [RBP+0x9c],0x4001000       ; dwCaps=0x04001000, dwCaps2=0
0x141fcceb8  MOV  R8D,0x80                             ; write 128 bytes
0x141fccebe  LEA  RDX,[RBP+0x30]
```

`EDI` is `param_3` (`0x141fccb0b MOV EDI,R8D`), i.e. **the number of image descriptors passed in** —
the mip count is not hard-coded.

Resulting header (values observed in the shipped files, 741/741 identical):

| offset | field | value |
|---|---|---|
| `0x00` | magic | `44 44 53 20` `"DDS "` |
| `0x04` | dwSize | 124 |
| `0x08` | dwFlags | `0x00083007` = bits `0x1, 0x2, 0x4, 0x1000, 0x2000, 0x80000` (note `0x2000`, which is **not** a documented `DDSD_` flag) |
| `0x0C` | dwHeight | 512 |
| `0x10` | dwWidth | 512 |
| `0x14` | dwPitchOrLinearSize | 1024 — this is the **row pitch** (`wBlocks*8`), not the surface size, even though `DDSD_LINEARSIZE` is set |
| `0x18` | dwDepth | 0 |
| `0x1C` | dwMipMapCount | 1 |
| `0x20..0x4B` | reserved1[11] | 0 |
| `0x4C` | ddspf.dwSize | 32 |
| `0x50` | ddspf.dwFlags | 4 (`DDPF_FOURCC`) |
| `0x54` | ddspf.dwFourCC | `"DXT1"` |
| `0x58..0x6B` | bit count + masks | 0 |
| `0x6C` | dwCaps | `0x04001000` (`DDSCAPS_TEXTURE` `0x1000` plus an engine bit `0x04000000`) |
| `0x70..0x7F` | dwCaps2/3/4, reserved2 | 0 |

Payload: after the header write, `FUN_141fccaf0` loops over the descriptor array and writes
`desc[i].sizeBytes` bytes from `desc[i].dataPtr` per mip, in order. The loop pointer advances by
4 dwords before each write and by 10 dwords per iteration, so the descriptor is `0x28` bytes:
`+0x00` wBlocks, `+0x04` hBlocks, `+0x08` sizeBytes/8, `+0x10` data pointer.

Shipped sample — **741** tint `.dds` files under `packages\**\tintmaps\`:
**1 distinct 128-byte header, every file exactly 131 200 bytes** (= 128 + 512·512/2).
So: BC1, 512×512, 1 mip, no DX10 extension, no per-mip padding.

### 7.4 The DDS reader — `FUN_141db9090`

`FUN_141db9090` `0x141db9090` is the engine's DDS header parser. It has **zero** direct callers; it is
slot `+0x70` of the vtable at `0x1451fa970` (`0x1451fa9e0 -> 0x141db9090`, dumped with `ptrstr`), and
the virtual it calls as its last act is slot `+0x80` of the same vtable
(`0x1451fa9f0 -> 0x141db9af0`), matching the decompiled `(**(code**)(*param_1 + 0x80))`. The exact
chain from the tint page loader to that vtable was **not** established (INFERRED).
What the function does is proven:

```
FUN_141db9090 (pseudocode):
            if (*(int*)*param_2 != 0x20534444) { ... try the non-DDS path ... }
            if (size < 0x80) return 1;
            reads the header as 8-byte pairs from the buffer
            uVar17 = *(u64*)(hdr+0x50)      ; ddspf.dwFlags | ddspf.dwFourCC<<32
            fourCC = uVar17 >> 32
```

Accepted fourCC values (the switch is on `fourCC`, i.e. bytes `0x54..0x57`):

| fourCC | value | internal format enum |
|---|---|---|
| `"DXT1"` | `0x31545844` | `0x21` |
| `"DXT3"` | `0x33545844` | `0x23` |
| `"DXT5"` | `0x35545844` | `0x25` |
| `"BC4U"` | `0x55344342` | `0x27` |
| `"BC5U"` | `0x55354342` | `0x28` |
| `"DX10"` | `0x30315844` | sub-switch on `DDS_HEADER_DXT10.dxgiFormat` at `0x80`, below |
| *(none — `dwFlags & 4 == 0`)* | | uncompressed path, below |

Uncompressed path (`ddspf.dwFlags` has no `DDPF_FOURCC`):

| `ddspf.dwFlags` | `dwRGBBitCount` | enum |
|---|---|---|
| `0x41` (`DDPF_RGB` + `DDPF_ALPHAPIXELS`) | 32 | `6` |
| `0x40` (`DDPF_RGB`) | 32 | `5` |
| `0x40` | 24 | `0xd` |
| any | 8 | `0xb` |

DX10 sub-switch on `dxgiFormat` (`DDS_HEADER_DXT10` at file offset `0x80`). Numeric values are
**PROVEN**; the DXGI names are **INFERRED** from the public `d3d12.h` enum, except the ones marked
"anchored", which are pinned by sharing an internal enum with a fourCC above:

| dxgiFormat | enum | note |
|---|---|---|
| `0x47` (71) | `0x21` | **anchored** — same enum as `"DXT1"` → BC1 |
| `0x48` (72) | `0x22` | sRGB twin of the above |
| `0x4a` (74) | `0x23` | **anchored** — same enum as `"DXT3"` → BC2 |
| `0x4b` (75) | `0x24` | |
| `0x4d` (77) | `0x25` | **anchored** — same enum as `"DXT5"` → BC3 |
| `0x4e` (78) | `0x26` | |
| `0x50` (80) | `0x27` | **anchored** — same enum as `"BC4U"` |
| `0x53` (83) | `0x28` | **anchored** — same enum as `"BC5U"` |
| `0x5f` (95) | `0x29` | BC6H unsigned |
| `0x60` (96) | `0x2a` | BC6H signed |
| `0x62` (98) | `0x2b` | BC7 |
| `0x63` (99) | `0x2c` | BC7 sRGB |
| `0x02` | `0x1d` | 4×32-bit float |
| `0x03` | `0x1e` | 4×32-bit uint |
| `0x06` | `0x19` | 3×32-bit float |
| `0x07` | `0x1a` | 3×32-bit uint |
| `0x0a` | `0x1b` | 4×16-bit float |
| `0x0c` | `0x1c` | 4×16-bit uint |
| `0x10` | `0x17` | 2×32-bit float |
| `0x11` | `0x18` | 2×32-bit uint |
| `0x14` | `0x03` | |
| `0x18` | `0x1f` | |
| `0x1a` | `0x20` | |
| `0x1c` | `0x06` | |
| `0x1d` | `0x08` | |
| `0x22` | `0x16` | |
| `0x28` | `0x04` | 32-bit float |
| `0x29` | `0x14` | 32-bit uint |
| `0x2a` | `0x15` | 32-bit int |
| `0x2d` | `0x02` | depth |
| `0x2e` | `0x0f` | depth/stencil |
| `0x31` | `0x0c` | 2×8-bit uint |
| `0x36` | `0x12` | 16-bit depth |
| `0x37` | `0x01` | 16-bit unorm |
| `0x38` | `0x11` | 16-bit uint |
| `0x39` | `0x13` | 16-bit snorm |
| `0x3d` | `0x0b` | 8-bit uint |
| `0x41` | `0x0a` | |
| `0x55` | `0x0e` | 16-bit packed |
| `0x57` | `0x09` | BGRA8 |
| `0x58` | `0x0d`, or `0x05` if `dwRGBBitCount == 0x20` | BGRX8 |
| anything else | `0` | rejected / unknown |

Texture kind (`uStack_3c`, an index into the table at `0x1451ec120`):

* DX10 path: `resourceDimension` (`0x84`) `2` → 0 or 1, `3` → 2 or 3, `4` → 4; then
  `miscFlag & 4` (cube) → 5. `1 < arraySize` selects the "array" variant.
* non-DX10 path: default 2; `dwCaps2 & 0x200000` (volume) → 4; `dwCaps2 & 0x200` (cube) → 5.

Output of the parser (the struct the texture factory receives):

| out+ | meaning |
|---|---|
| `+0x00` | pointer to pixel data (`buffer + 0x80`, or `buffer + 0x94` with DX10) |
| `+0x08` | remaining byte count |
| `+0x0C` | `table[kind]` from `0x1451ec120` |
| `+0x10` | 2 (DDS source tag) |
| `+0x14` | internal format enum from the tables above |
| `+0x18` | `(ushort)dwWidth` in the low 16 bits, `dwHeight` in the high 16 bits |
| `+0x1C`/`+0x20` | packed mip/depth fields |
| `+0x24` | low 10 bits = mip count, rest taken from the loader object's `+0x98` (`uVar9 ^ ((mip ^ uVar9) & 0x3ff)`) |
| `+0x28` | the loader object's `+0x9c` field (not `dwCaps` — `*(uint*)(param_2+5) = *(uint*)(param_1+0x9c)`) |

then `uVar6 = (**(code **)(*param_1 + 0x80))(param_1, param_2);` — a virtual on the loader object.

### 7.5 Where the tint texture is created

```
page accessor 0x141dcfb40
   -> 0x141dd1d50  builds "<base><page>/<x>x<y>.dds"        (L"%ls%d/%d%s%d%s", ext ".dds" / ".ctt")
   -> 0x141ebca50  "load picture" request; result stored at element+0x38
```

`0x141ebca50` is a large texture-manager entry point (its callee set contains `VFS_Exists`,
`0x141ec11f0`, `0x141e37a40`, …). The D3D12 resource itself is created by
`rd3d::CCommandContext12::CreateTexture` `0x141d3f8c0`, which fills a resource-descriptor struct at
`RSP+0x80` (`{1, 0, 1, 1}` plus the format/dimension arguments) and calls the device wrapper
`(**(code **)(**(longlong **)(DAT_1462bc600 + 0x1f8) + 0xd8))(...)` at `0x141d3f9xx`.

The hop `0x141ebca50 → 0x141db9090` was **not** traced (see §10).

### 7.6 Mip handling

* Writer: `dwMipMapCount = param_3` = number of `0x28`-byte descriptors passed by
  `FUN_141dd00d0`, computed as `(end - begin) / 0x28` at `0x141dd02df..0x141dd02fa`
  (`0x141dd02e2 MOV RAX,0x6666666666666667` / `IMUL RCX` / `SAR RDX,0x4` = divide by 40) and
  passed in `R8D` at `0x141dd02ff`. One descriptor per mip, written back-to-back with no padding.
* Tint pages ship exactly one descriptor → `dwMipMapCount = 1`, payload = 131 072 bytes.
* Reader: the low 10 bits of the info struct's `+0x24` field are set from `dwMipMapCount` (header
  `0x1C`) and handed to the texture factory; no mip-count validation and no mip-level reconstruction
  was found in `FUN_141db9090`.

### 7.7 Conversion

None. The tint path stores raw BC1 blocks and reads them back as BC1 (`"DXT1"` → enum `0x21`).
There is no decode-to-RGBA8, no channel swizzle and no gamma step anywhere in
`FUN_141dd00d0` / `rdsdk__WriteBC1ImageToDDS` / `FUN_141db9090`.

For contrast, the *normal* map path is completely different: `.ctt` with the `"_CTT"` magic
(`0x5454435f`) and a zlib payload, read by `FUN_141dcf910` `0x141dcf910`
(`FUN_140166520` inflate, then `FUN_141dd11e0` decodes the image). That is why the same function
`FUN_141dd00d0` produces two different file types from two different containers.

---

## 8. Data-vs-code consistency table

| claim | code evidence | data evidence |
|---|---|---|
| header `0x318`, magic at 0, block offset at `0x310` | `0x140076d95`, `0x140076d9c`, `0x140076e5b` | 5/5 `.a7m`, only those bytes non-zero |
| block header `0x20`, payload before header | `0x140076ee2`, `0x140076ff4` | 2 blocks in `colony03_d_02.a7m`, both `data+compSize == headerOffset` |
| entry `0x230`, name at 0, off/comp/uncomp at `0x208/0x210/0x218` | `0x14007e7fa..0x14007e862` | 2 entries, offsets `0x318` / `0x21c3`, both inflate to `+0x218` from `+0x210` |
| block payload = zlib | `0x14007705f` → `0x140093560` → `0x140166520` | both payloads inflate with `wbits=15` |
| member payload = zlib, header must be `78 01` | `0x140093859`, `0x14009385f` | every member of every `.a7m` starts `78 01` |
| tint = BC1 512×512 1 mip | `0x141fcce39..0x141fcce91` | 741/741 files, 1 distinct header, all 131 200 bytes |

---

## 9. What this means for a viewer implementation

* Open the `.a7m` as an RDA: read `0x318` bytes, check `"Resource File V2.2"`, take the u64 at
  `0x310`, walk `0x20`-byte block headers, read each payload at `headerOffset - compSize`
  (extra `-0x10` when `flags&4`), inflate when `flags&1`.
* Directory records are `0x230` bytes; member name is UTF-16 at `+0`, payload at `+0x208`,
  stored size `+0x210`, plain size `+0x218`.
* Member payloads must be inflated with a **zlib** wrapper (`wbits=15`), and the engine's own reader
  only accepts the `78 01` header — accept at least that, ideally any valid zlib stream.
* Tint page files are plain BC1 DDS. Do not look for a DX10 header, do not assume the payload is
  per-mip padded, and do not trust `dwPitchOrLinearSize` (the engine writes a row pitch of 1024).
* Do **not** derive anything from `dwCaps2`/`dwCaps` beyond "texture, not cube, not volume" — the
  engine writes `0x04001000` in `dwCaps`, which includes a non-standard bit.

---

## 10. UNKNOWN / not established

1. **The chain from the tint page accessor to the DDS parser.**
   `FUN_141dcfb40` (`0x141dcfb40`) calls `FUN_141ebca50` (`0x141ebca50`) with the `.dds` path.
   `FUN_141db9090` (`0x141db9090`) has **zero** direct callers — 4 data references only
   (`0x1451f2098`, `0x1451f4468`, `0x1451fa9e0`, `0x159b39aec`), of which `0x1451fa9e0` is slot
   `+0x70` of the vtable at `0x1451fa970`. The *owning class* of that vtable and the path from
   `0x141ebca50` into it were not established. Tried: `callers --depth 2/3` on `0x141db9090`
   (empty), `xref` on `0x141db9090` (4 data refs), `callees --depth 2` on `0x141ebca50` (no DDS
   parser in the tree), `ptrstr 0x1451fa970` (slot table dumped).
   So the loader→parser link is INFERRED from the matching accepted-format set and the `+0x80`
   virtual call, not proven.
2. **`entry+0x220` and `entry+0x228`.** Both are read (`0x14007e7de`, and the `+0x228` slot) and both
   are 0 in all 5 shipped `.a7m` files. No consumer was found that distinguishes them from a size
   field. `VFS_Size` returns `entry+0x220` as "size", which would be wrong here — do not rely on it.
3. **Header fields other than the magic and `+0x310`.** All other bytes are zero in 5/5 files and no
   code reads them, so their meaning is not established.
4. **Whether the engine ever inflates a `.a7m` member through `FUN_1400935e0` on the island path.**
   The function is proven to be the member inflater (`flags & 1` branch of `FUN_140077110`), but the
   island-load path itself was not stepped through call by call.
5. **`rdsdk::CImageInfos::GetInfo` `0x141fcdc60` / `0x141fcd480`.** These are a *second* set of DDS
   header readers in `RDSdk\PictureLoader\ImageFunctions.cpp` (both contain `"DDS "`, `"DXT1"`,
   `"DXT5"`, `"DX10"` immediates). They were located by a byte scan but not decompiled in this pass.
   `0x141fcd480` is almost certainly the same accept-list as §7.4; treat it as UNVERIFIED.
   (Cross-reference: `docs\anno1800\readers\READER-DDS.md` already documents `0x141db9090` in more detail, including
   the per-case jump-table addresses `0x141db93c8..`. It agrees with the fourCC/DXGI tables here;
   where the two disagree, the instruction dump wins.)

Scans performed for the absence claim in §7.4 ("reached only through vtable slots"):

* byte scan of every initialised memory block for `"DDS "` (8 hits), `"DXT1"` (3), `"DXT5"` (2),
  `"DX10"` (6), `".dds"` (1), `".ctt"` (0), `"Resource File V2.2"` (1) — a byte search over all
  blocks of `Anno1800.exe`, 272 536 functions.
* `callers` walk on `0x141db9090`, `0x141dcf910`, `0x140166520` (2 levels).
* `xref` on `0x141db9090`, `0x141fcd480`.

## 11. Sample sizes

| claim | n |
|---|---|
| `.a7m` header / block / entry layout | 5 files in `packages\`, 2 fully parsed byte-by-byte (`colony03_d_02`, `colony01_m_06`) |
| tint `.dds` header uniformity | 741 files, 1 distinct header, 1 distinct size |
| normalmap `.ctt` / tint `.dds` split | all packages: 584 `.ctt` under `normalmaps\`, 741 `.dds` under `tintmaps\`, zero crossovers |
| shipped `.dds` fourCC population | 3 942 files: `DX10`×2 255 (all `dxgiFormat` 98), `DXT1`×1 310, `BC4U`×367, `DXT5`×5, uncompressed×5 |
| zlib member header `78 01` | every member of all 5 `.a7m` files |
