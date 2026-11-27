# Anno 1800: virtual path → bytes, after `file.db` is parsed

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Read-only reverse engineering of the installed `Anno1800.exe` (image base `0x140000000`), performed in the
Ghidra project copy `%TEMP%\opencode\annore\ghproj_ro` (no writes to the game folder, no repository code changes).

Scope of this document: **the archive/VFS half of the boot**, i.e. what happens between
`CFileTree_Load("maindata/file.db")` returning and a game subsystem receiving the bytes of a virtual path.

Already-proven facts (not repeated here): boot `0x1400e0db0` (`CFileTree_Load` call at `0x1400e0e29`), `CFileTree_Load` `0x14007d2a0`,
`CFileIO_LoadAndHash` `0x14009c4b0`, `FileDb_ParseFooter` `0x140099120`, `CFileTree_ReadSections` `0x14007db50`.

Evidence classes:

* **A** — disassembly or decompiler output at the cited address (primary).
* **B** — bytes read from the shipped `maindata\file.db` (only where `docs/anno1800/engine/ENGINE-BOOT-ORDER.md` already established them).
* **C** — independent cross-check against the real archives (`tools\RdaConsole`, or `SequenceCore
  --archive` / `--find` / `--doc`, same document).

Anything not backed by A/B/C is listed in §8 **NOT FOUND**.

> Method note. Most of the functions in this area are imported as bare entry-point symbols whose Ghidra
> "body" is a single address, so `ghidra.ps1 decomp` returns an empty body. All decompilations quoted here were
> produced after repairing the body extent (entry → first `INT3` padding / next function entry). This is a
> project-copy change only; the binary is untouched.

---

## 0. Short answer

There is **no boot-time "mount all 38 archives" loop that parses archive directories**.

1. `CFileTree_ReadSections` (`0x14007db50`) reads the four `file.db` sections (`FileTree`, `ArchiveFiles`,
   `LastArchiveFile`, `ResidentBuffers`) and then runs a loop over the `ArchiveFiles` vector. For each element
   it only creates a **file handle object** (`CFileIO`) and stores it in `vfs->fileio[i]`
   (`0x14007e3f9..0x14007e437`). It does **not** read any archive header.
2. The `FileTree` section already contains one resolved 0x38-byte entry per virtual path
   (`ArchiveFileIndex`, `Position`, `CompressedSize`, `UncompressedSize`, …). That entry is what makes a path
   resolvable; there is no scan at lookup time.
3. A path resolves by a **case-insensitive component trie** (`PathTrie_Find` `0x14009fb60`) whose leaf payload
   names the archive index and the byte offset. `ArchiveFiles_At` (`0x14007d080`) turns the index into the
   archive name / file object.
4. Bytes are read lazily on `CFileIO::Read` (`0x140074e00`) → `CArchive_MountEx` (`0x14007f870`), which seeks to
   `Position`, reads `CompressedSize`, then applies zlib (`Flags & 1`), the rand-XOR "encryption" (`Flags & 2`)
   or copies out of a resident buffer (`Flags & 4`).
5. `CArchive_Mount` (`0x14007f5f0`) is **not** a boot mount. It is the "open an RDA that is not in `file.db`"
   path (loose file / mod / nested RDA): if the path is already in the trie it just returns the cached size;
   otherwise it reads the RDA header and directory and inserts every entry into the same trie.

---

## 1. Who calls `CArchive_Mount` / `CArchive_MountEx`

### 1.1 Call sites (A)

`ghidra.ps1 callers` on `0x14007f5f0` and `0x14007f870`:

| Callee | Caller address | Enclosing function | Meaning |
|---|---|---|---|
| `CArchive_Mount` `0x14007f5f0` | `0x14007f139` | `FUN_14007ee90` (`0x14007ee90`) | CFileIO open path, "path is not a plain file" |
| | `0x14007f6c6` | `CArchive_Mount` itself | recursion for a **nested** RDA found in the directory |
| | `0x140080876` | `VFS_Open` (`0x140080740`) | public VFS open (verified in disassembly) |
| `CArchive_MountEx` `0x14007f870` | `0x14007f2f8` | `FUN_14007f290` (`0x14007f290`) | read an entry from its archive |
| | `0x14007fb77` | `CArchive_MountEx` itself | recursion for a nested RDA |

Nothing in `boot_load_index_checksum_config` (`0x1400e0db0`) and nothing in `CFileTree_ReadSections`
(`0x14007db50`) calls either function. The only archive-directory parse reachable from boot is
`CArchive_ReadDirectory` at `0x1400e10a6` (see §1.3).

### 1.2 `CArchive_Mount` is a lazy "mount if unknown" (A)

```c
// 0x14007f5f0  CArchive_Mount(vfs, path, &outSize)
if (*(longlong *)(param_2 + 0x10) == 0) goto LAB_14007f83a;      // empty path
lVar6 = FUN_140080f30();                                         // 0x14007f620: trie lookup
if (lVar6 != 0) {
  uVar1 = *(undefined8 *)(lVar6 + 0x18);                         // 0x14007f62a: entry+0x18
  *param_3 = uVar1;                                              // 0x14007f62e
  return 1;                                                      // already known -> no I/O
}
... FUN_140092650(param_2, &name, &path, 1)                      // open + read the loose file
... FUN_14007c8d0(tmpArchive,1); CArchive_ReadDirectory(tmpArchive, ...)   // 0x14007f6ad
... CArchive_Mount(tmpArchive, &nestedPath, param_3);            // 0x14007f6c6: nested RDA
```

`CArchive_MountEx` (`0x14007f870`) is the same idea plus metadata: `0x14007fb5b` calls
`CArchive_ReadDirectory`, `0x14007fb77` recurses.

### 1.3 The loop over the 38 `ArchiveFiles` — and what it really does (A)

`CFileTree_ReadSections` reads the sections in this order: `FileTree` → `ArchiveFiles` →
`LastArchiveFile` → `ResidentBuffers` (string constants `0x145050540`, `0x145050550`, `0x145050560`,
`0x145050570`; ASCII `FileTree\0ArchiveFiles\0LastArchiveFile\0ResidentBuffers\0`).

Then, at the end of the function (`0x14007e3f9..0x14007e440`), it opens one `CFileIO` per `ArchiveFiles`
element, **in vector order, index 0 … N-1**:

```c
// 0x14007db50, trimmed
uVar10 = (*(longlong *)(param_1 + 0x58) - *(longlong *)(param_1 + 0x50)) / 0x28;  // #ArchiveFiles
plVar5 = (longlong *)(param_1 + 0x70);                                            // CFileIO* vector
...
if (uVar10 != 0) {
  do {
    uVar6 = FUN_1443d5968(0xa8);                    // operator new(0xa8)
    uVar7 = ArchiveFiles_At(param_1, uVar19);       // 0x14007e419  -> &ArchiveFiles[i]  (0x28 stride)
    uVar6 = CFileIO_OpenNode(uVar6, uVar7);         // 0x14007e424
    *(undefined8 *)(*plVar5 + uVar19 * 8) = uVar6;  // 0x14007e42d  vfs->fileio[i] = node
    uVar19 = uVar19 + 1;
  } while (uVar19 < uVar10);
}
FUN_1400a08b0(lStack_58, lVar12);                   // 0x14007e440  link ResidentBuffers into entries
```

* Count is **data-driven**: `(vfs[0x58] − vfs[0x50]) / 0x28`. On the shipped install that is the 38
  `maindata\*.rda` records of `ArchiveFiles` (B/C: `docs/anno1800/engine/ENGINE-BOOT-ORDER.md` §2.1, §3.5).
* **Order = the order of the `ArchiveFiles` records in `file.db`** (data0, data1, … data33, de_de0, en_us0,
  fr_fr0, ru_ru0). No sorting, no priority table, no second pass.
* `ArchiveFiles_At` `0x14007d080` is literally `*(vfs+0x50) + index*0x28` (0x28-byte element: a `wstring` plus
  a byte).
* `CFileIO_OpenNode` `0x14007c870` allocates the 0xa8-byte object, sets vtable `0x145050690`, records the
  thread id and calls vtable slot `+0x40`, which is `CFileIO_Open` `0x1400757a0` with flags `0x1001`:

```c
// 0x14007c870
FUN_140074790();                                   // CFileIO ctor
param_1[0x13] = (longlong)&UNK_145050690;          // vtable
uVar1 = (*_DAT_144ec95a8)();                       // current thread id
*(undefined4 *)(param_1 + 0x14) = uVar1;
(**(code **)(*param_1 + 0x40))(param_1, param_2, 0x1001);   // -> 0x1400757a0
```

`CFileIO_Open` stores `0x1001` in the open-flags field at `+0x4c` and calls `FUN_14007ee90` (`0x14007ee90`),
which (flag bit 0 set, mod overlay inactive) calls `CArchive_Mount` at `0x14007f139`. For a path that is
already in the trie that call is a pure dictionary hit and returns the size from `entry+0x18`; **no archive
header is read for the 38 shipped archives**.

`CArchive_ReadDirectory` is called from exactly four places: boot `0x1400e10a6`, `FUN_14007ea7b`,
`CArchive_Mount` `0x14007f6ad`, `CArchive_MountEx` `0x14007fb5b`.

The boot call is the `maindata/benchmark.rda` block (`0x1450552e0` = UTF-16 `maindata/benchmark.rda`):
boot reads that file, splits its content on `|` (`0x7c`), and when there is no `|` it does
`VFS_Exists(path)` (`0x1400e105c` / `0x1400e107c`) and then `CArchive_ReadDirectory(vfs, path, 0, out)` at
`0x1400e10a6`. The same block also enumerates the `ArchiveFiles` vector (`vfs+0x50`, stride 0x28) when the
benchmark string is empty. This is the only boot-time archive-directory parse.

---

## 2. The in-memory entry and the path trie

### 2.1 Entry layout, 0x38 bytes (A)

`PathTrie_Find` returns a pointer to a 7-qword payload. The layout is proven from the **consumer** side and
from the RDA directory parser (`CArchive_ReadDirectory` `0x14007e7de..0x14007e862`, stores relative to
`rbp-8`, then `lea r8,[rbp-8]` → `call 0x14009f700`):

| Offset | Size | Field | Written at | Read at |
|---|---|---|---|---|
| `+0x00` | u32 | `ArchiveFileIndex` (index into `ArchiveFiles` / `vfs->fileio`) | `0x14007e806` | `0x14007f914` (MountEx), `0x140080b86` (VFS_Stat) |
| `+0x08` | u64 | `Position` (absolute byte offset in the archive; offset in the resident block) | `0x14007e809` | `0x14007fa10` → `Seek` |
| `+0x10` | u64 | `CompressedSize` (bytes stored in the archive) | `0x14007e80d` | `0x14007f8bc` |
| `+0x18` | u64 | `UncompressedSize` (bytes after inflate) | `0x14007e811` | `0x14007f8c4`, `0x14007f62a` |
| `+0x20` | u64 | auxiliary value, only read by `VFS_Size`; the RDA packer fills it from `VFS_Size()` of the source. Likely `ModificationTime` (see §7) — **not** the size the reader uses | `0x14007e815` | `VFS_Size` `0x140080e20` |
| `+0x28` | u32 | `Flags` (1 compressed, 2 encrypted, 4 resident, 8 deleted) | `0x14007e819` | `0x14007f8ea`, `VFS_Exists` |
| `+0x2c` | u32 | nested-archive index **/** `ResidentBufferIndex` (same slot) | `0x14007e821` | `0x1400a08b0` (`+0x6c` of the node) |
| `+0x30` | ptr | archive lock (`vfs+0xa8`) for RDA entries; **resident data pointer** for resident entries | `0x14007e81d` | `0x14007f8f0`, `0x1400a08b0` |

Two independent confirmations that `+0x18` is a byte count and not a timestamp:

```c
// 0x14007f8bc..0x14007f8d8  (CArchive_MountEx)
MOV RDX,[RAX+0x10]      ; entry+0x10  -> local (input size)
MOV R15,[RAX+0x18]      ; entry+0x18  -> local (output size)
MOV RAX,[R13]           ; *param_4 = size the caller expects
CMP RAX,R15 ; JNZ fail  ; must equal entry+0x18
...
LEA R9,[RBP-0x78]       ; param4 = &[RBP-0x78] = &CompressedSize
LEA RAX,[RBP-0x80]      ; param5 = &[RBP-0x80] = &UncompressedSize
MOV [RSP+0x20],RAX
MOV R8,[RSI+0x8]        ; param3 = Position
MOV EAX,[RSI+0x28]      ; param6 = Flags
CALL 0x140077110        ; 0x14007fa18
```

and `0x140076a10` (the RDA *writer*) stores `VFS_Size()` into the RDA entry field that `CArchive_ReadDirectory`
copies to `entry+0x20`, while `entry+0x18` receives the number of bytes written for the block.

> **Correction.** `docs/anno1800/engine/ENGINE-BOOT-ORDER.md` §4.3 labels `+0x18` as `ModificationTime` and `+0x20` as
> `UncompressedSize`. The read path disproves the first: `+0x18` is passed to `FUN_140077110` as the **output
> length** (`0x14007fa0c`) and used as the `memcpy` length for resident entries, and `CArchive_Mount` returns it
> as the size of the opened file (`0x14007f62a`). `+0x20` is a second 64-bit field that only `VFS_Size` reads;
> the packer copies `VFS_Size()` of the source into it, so it round-trips whatever `VFS_Size` returns. Since the
> `file.db` schema carries both `UncompressedSize` and `ModificationTime` as separate tags, `+0x18` is the
> former and `+0x20` is the most likely home of the latter — which would also mean `VFS_Size` is really a
> get-modification-time accessor. This last step is **not proven** (§8 item 2); what *is* proven is that the
> reader takes its sizes from `+0x10`/`+0x18`, never from `+0x20`.

### 2.2 The trie (A)

`PathTrie_Find` `0x14009fb60`:

* lowercases nothing itself — `PathTrie_Insert` `0x14009f700` lowercases `A..Z` (`uVar14-0x41 < 0x1a → +0x20`),
  so the trie is case-insensitive by construction;
* splits the path on `/` (UTF-16 `2f 00` at `0x145050418`; `\` at `0x14505041a`, `_` at `0x14505041c` are the
  other delimiters tried by the splitter);
* walks a `std::map`-shaped tree at `trie+0x8` for each component, descending through `node+0x40` for the next
  level;
* at the last component searches the map at `trie+0x18` and returns **`node+0x40`** (the entry), or 0.

`PathTrie_Insert` `0x14009f700` creates missing components and then writes the seven qwords of the entry
**unconditionally** (last insert wins):

```c
plStack_68 = *param_3; ... uVar4 = param_3[6];
puVar12 = (undefined8 *)FUN_1400a0db0(param_1 + 0x18, &uStack_c8);   // map slot
*puVar12 = plStack_68; puVar12[1] = ...; puVar12[6] = uVar4;         // +0x00..+0x30
```

The only code caller is `CArchive_ReadDirectory` (`0x14007e862`), plus the two recursive sites inside
`PathTrie_Insert` (`0x14009f98b`, `0x14009f9dc`). **The `file.db` `FileTree` reader does not use
`PathTrie_Insert`** — it fills the same slots directly (§7).

---

## 3. Path → entry: `VFS_*`, `CFileIO_*`, `ArchiveFiles_At`

### 3.1 `VFS_Stat` `0x140080910` — the resolver (A)

```c
// 0x140080910, trimmed
if (param_2[2] != 0) {                       // non-empty path
  puVar7 = (undefined4 *)PathTrie_Find(lVar2 + 0x28, param_2);      // 0x140080b74
  if (puVar7 != 0) {
    puVar8 = (undefined8 *)ArchiveFiles_At(lVar2, *puVar7);         // 0x140080b86
    ... copy archive name into param_3 ...
    *param_4 = *(undefined8 *)(puVar7 + 2);   // entry+0x08 Position
    *param_5 = *(undefined8 *)(puVar7 + 6);   // entry+0x18 UncompressedSize
    *(undefined4 *)param_6 = puVar7[10];      // entry+0x28 Flags
    puVar14 = 1;
  }
}
if ((*(char *)(lVar2 + 200) == '\0') && (puVar14 == 0))
  puVar14 = FUN_140080c50(...);               // disk fallback
```

So a stat result is `(archive path, Position, UncompressedSize, Flags)` — the archive is identified by
`ArchiveFiles[entry->ArchiveFileIndex]`, i.e. `vfs+0x50 + index*0x28`. No archive is scanned.

### 3.2 `VFS_Exists` `0x140080500`, `VFS_Size` `0x140080e20` (A)

```c
// 0x140080500
lVar9 = PathTrie_Find(lVar3 + 0x28, param_2);                       // 0x14008067a
if (lVar9 != 0) uVar7 = ~(*(uint *)(lVar9 + 0x28) >> 3) & 1;        // Flags bit 3 = deleted
...
// 0x140080e20
lVar5 = PathTrie_Find(lVar2 + 0x28, param_2);                       // 0x140080e9e
if (lVar5 != 0) lVar5 = *(longlong *)(lVar5 + 0x20);                // entry+0x20
```

Both fall back to `GetFileAttributesW` (`func_0x0001443f9bf8`) when the trie has no entry, unless the
"archives only" flag bit (`param_3 >> 0x18 & 1`) is set.

### 3.3 `FUN_140080f30` — the strict lookup used by the mount/read path (A)

```c
// 0x140080f30(vfs, path, ...)
... if (mod overlay active) ModOverlay_Exists(vfs+0x198, path) ...
lVar10 = PathTrie_Find(param_1 + 0x28, param_2);                    // 0x140081230
if ((((lVar10 != 0) && ((*(byte *)(lVar10 + 0x28) & 8) == 0)) &&    // not deleted
     (*(longlong *)(lVar10 + 0x10) != 0)) &&                        // CompressedSize != 0
     (*(longlong *)(lVar10 + 0x18) != 0))                           // UncompressedSize != 0
  goto LAB_140081254;                                               // return lVar10
```

`0x1400822d0` at the top is the "mod overlay active" test (`vfs+0x252`), and `vfs+0x198` is the overlay tree
(`ModOverlay_Exists/Stat/Open` at `0x1400a9b20/0x1400a9dc0/0x1400aa0c0`). Overlays are consulted before the
trie in `VFS_Exists`, `VFS_Open` and `VFS_Stat`.

### 3.4 `VFS_Open` `0x140080740` (A)

```c
// 0x140080740, trimmed
if (mod overlay active) { ModOverlay_Stat(...); if (found) goto done; }
bVar3 = CArchive_Mount(lVar2, param_2, param_3, param_4, uVar8);    // 0x140080876
if ((*(char *)(lVar2 + 200) == '\0') && (bVar3 == 0))
  bVar3 = FUN_1400808c0(lVar2, param_2, param_3);                    // 0x140080892 disk fallback
```

`VFS_Open` has exactly one direct caller: `0x1400aa027`, inside `ModOverlay_Open` (`0x1400aa0c0`) — the overlay
falls back to the archive VFS when the mod file is absent. It is therefore a public entry, not a boot edge.
(`VFS_Stat` `0x140080910` still reports no direct caller; it is reached through a vtable.)

---

## 4. Reading the bytes

### 4.1 `CFileIO::Read` `0x140074e00` (A)

Direct callers found: `0x14009df5f` (inside the `FileDb`/`CFileIO` layer) and `0x1400bb2cf`; the function is
also installed in the `CFileIO` vtable, which is how the stream objects created by `CArchive_MountEx` reach it.

```c
// 0x140074e00, trimmed
uVar3 = (**(code **)(*param_1 + 0x30))();          // GetSize (vtable +0x30)
if ((param_2 != 0) && (uVar3 <= param_3) && (param_1[0x10] == 0)) {
  if (param_1[0xb] != 0) {                          // plain OS handle
    ReadFile(*(HANDLE *)param_1[0xb], param_2, uVar3, &read, 0);
    return read;
  }
  if (param_1[0xd] == 0 || param_1[0xc] != 0) {
    if (param_1[0xc] != 0) {                        // resident data already attached
      memcpy(param_2, param_1[0xc], uVar3);         // 0x140074e5a
      return uVar3;
    }
  } else {
    param_1[0xc] = param_2;                         // destination for the archive read
    cVar1 = FUN_14007f290(0, param_1);              // 0x140074ebf
    param_1[0xc] = 0;
    if (cVar1 != '\0') return uVar3;
  }
}
```

### 4.2 `FUN_14007f290` → `CArchive_MountEx` (A)

```c
// 0x14007f290, trimmed
puVar3 = (**(code **)(*param_2 + 8))(param_2);      // path string of the CFileIO
if ((puVar3[2] != 0) && ((*(byte *)((longlong)param_2 + 0x4c) & 1) != 0) &&
    (param_2[0xb] == 0) && ((*(uint *)(param_2 + 9) & 0x1000000) == 0)) {
  cVar2 = CArchive_MountEx(lVar1, puVar3, param_2 + 0xc, param_2 + 0xd, uVar6);   // 0x14007f2f8
```

`lVar1 = _DAT_1462bc1b8` — the **global VFS singleton**. Every VFS function in this document loads the same
global, so `param_1` of `CArchive_MountEx` is effectively the global VFS regardless of the `0` passed in.

### 4.3 `CArchive_MountEx` `0x14007f870` (A)

```c
piVar7 = (int *)FUN_140080f30();                        // 0x14007f8ab: trie entry
if (piVar7 == 0) { ... open as loose RDA, CArchive_ReadDirectory, recurse ... }
uStack_490 = *(undefined8 *)(piVar7 + 4);               // +0x10 CompressedSize
uVar11     = *(ulonglong  *)(piVar7 + 6);               // +0x18 UncompressedSize
if ((*param_4 != 0) && (*param_4 != uVar11)) goto fail; // caller's expected size
uStack_498 = uVar11;
FUN_140076290(apuStack_468);                            // stream/reader ctor
if ((*(byte *)(piVar7 + 10) & 4) != 0) {                // Flags & 4 -> resident
  lVar10 = *(longlong *)(piVar7 + 0xc);                 // +0x30 resident data pointer
  ...
  lStack_78 = lVar10;                                   // stream+0x3f0 = resident base
  goto LAB_14007f9ee;
}
iVar2 = *piVar7;                                        // ArchiveFileIndex
lVar10 = *(longlong *)((longlong)iVar2 * 8 + *(longlong *)(param_1 + 0x70));   // vfs->fileio[i]
... FUN_140075830(stream, lVar10)                       // attach that archive's CFileIO
LAB_14007f9ee:
  cVar4 = FUN_140077110(stream, lVar10, entry+0x08 /*Position*/,
                        &CompressedSize, &UncompressedSize, Flags, &outBuf);    // 0x14007fa18
```

`FUN_140075830` `0x140075830` copies the source `CFileIO`'s handle/flags/offset fields into the stream object
(`param_1[0xb] = *(param_2+0x58)`, `+0x4c = flags`, `param_1[0xf..0x11] = *(param_2+0x78..0x88)`).

### 4.4 `FUN_140077110` `0x140077110` — the flag dispatcher (A)

```c
// 0x140077110(stream, srcFileIO, Position, *inSize, *outSize, Flags, **outBuf)
if ((param_6 & 8) == 0) {                                 // 8 = deleted -> nothing
  if ((param_6 & 4) == 0) {                               // not resident
    if (param_3 != 0 && *param_4 != 0 && *param_5 != 0) {
      (**(code **)(*param_1 + 0x20))(param_1, param_3, 0);        // Seek(Position, SEEK_SET)
      if (*param_7 == 0) *param_7 = malloc(*param_5);             // output buffer
      if ((param_6 & 1) == 0) {                                   // not compressed
        uVar3 = *param_5;
        uVar4 = (**(code **)(*param_1 + 0x18))(param_1, *param_7, uVar3);   // Read
        if (uVar4 == uVar3) {
          if ((param_6 & 2) == 0) return 1;                        // plain copy
          FUN_14006ba80(*param_7, uVar3);                          // 0x14007725c decrypt
          return 1;
        }
      } else {                                                     // compressed
        uStack_30 = (undefined4)*param_4;   // input  = CompressedSize
        uStack_40 = (uint)*param_5;         // output = UncompressedSize
        bStack_2c = (byte)(param_6 >> 1) & 1;  // "encrypted" bit is passed to the inflater
        cVar1 = FUN_1400935e0(&plStack_38, &lStack_48);            // 0x140077212 zlib
        if (cVar1 != '\0') return 1;
      }
    }
  } else {                                                    // Flags & 4: resident
    lVar2 = param_1[0x7e];                                    // stream+0x3f0 = resident base
    if ((lVar2 != 0) && (uVar3 = *param_5, uVar3 != 0)) {
      lVar5 = *param_7; if (lVar5 == 0) { *param_7 = malloc(*param_5); lVar5 = *param_7; }
      memcpy(lVar5, lVar2 + param_3, uVar3);                   // residentBase + Position
      return 1;
    }
  }
}
return 0;
```

So the four `Flags` bits are applied in exactly one place, in this order:

| Bit | Value | Applied at | Effect |
|---|---|---|---|
| 0 | `1` | `0x140077212` (`param_6 & 1`) | zlib inflate of `CompressedSize` bytes into `UncompressedSize` bytes |
| 1 | `2` | `0x14007725c` → `FUN_14006ba80` | in-place XOR of the result with a PRNG keystream |
| 2 | `4` | `0x14007f8ea` (MountEx) / `0x140077220+` | no file I/O; `memcpy` from the resident buffer |
| 3 | `8` | `0x140080f30`, `0x140080500` | entry treated as absent/deleted |

Note: in the non-compressed branch the read length is `*param_5` (`UncompressedSize`); that is only correct
because stored entries have `CompressedSize == UncompressedSize` (true for everything `CArchive_ReadDirectory`
writes with `flags & 3 == 0`, `0x140076a10`).

### 4.5 The zlib helper `FUN_1400935e0` (A)

```c
lVar9 = _DAT_1462bc1d0;                        // global zlib workspace pool
... pop 0x8000-byte and 0x100000-byte blocks from the pool ...
lVar9 = malloc(0x1bf0);                        // 0x1bf0 = sizeof(inflate_state) for a 32K window
*(undefined4 *)(lVar9 + 0x1c) = 0x8000;        // w_size   = 32768
*(undefined4 *)(lVar9 + 0x30) = 0xf;           // wbits    = 15
*(undefined8 *)(lVar9 + 0x34) = 0x8000;        // window
uVar7 = FUN_1401667d0(&state, &UNK_140093a00, param_1, FUN_140093a90, param_2);
...
(**(code **)(*(longlong *)*param_1 + 0x18))(*param_1, &hdr, 2);   // read 2 bytes
if (((char)hdr == 'x') && (hdr._1_1_ == '\x01')) {                // 0x78 0x01 = zlib CMF/FLG
  *(int *)(param_1 + 1) = *(int *)(param_1 + 1) + -6;             // 2 header + 4 adler32
  ... FUN_1401667d0(...) ...                                       // inflate driver
```

`0x78 0x01` is the zlib header for deflate / 32K window / fastest; the state size and `windowBits = 15`
identify the inflate path. The strings `incorrect header check` (`0x145062410`) and
`invalid distance too far back` (`0x145061b28`) exist in the image as ASCII but have **no direct xref**, so the
zlib code was identified by structure, not by those strings (§8).

### 4.6 The "encryption" helper `FUN_14006ba80` (A)

```c
FUN_1443f7ad8(0x71c71c71);                       // srand(1908874353)
uVar3 = 0;
if (param_2 >> 1 != 0) {
  do {
    uVar2 = FUN_1443f7aac();                     // rand()
    puVar1 = (ushort *)(param_1 + uVar3 * 2);
    *puVar1 = *puVar1 ^ uVar2;                   // 16-bit XOR
    uVar3 = uVar3 + 1;
  } while (uVar3 < param_2 >> 1);
}
```

`FUN_1443f7aac` is the MSVC `rand()` LCG (`state = state*0x343FD + 0x269EC3; return (state>>16)&0x7fff`) and
`FUN_1443f7ad8` is `srand`. So `Flags & 2` is **not** a cipher: it is an in-place XOR of the buffer with a
deterministic `rand()` stream seeded with `0x71c71c71`, applied after the read/inflate.

---

## 5. Resident buffers

### 5.1 Reading the section (A)

`CFileTree_ReadSections` reads `ResidentBuffers` (`0x145050570`) into the vector at `vfs+0xb0`
(`lStack_c0 = param_1 + 0xb0`). The read branch is:

```c
// 0x14007db50, ResidentBuffers read branch, trimmed
lVar17 = *(longlong *)(param_2 + 0x48);
... hash "ResidentBuffers" (FUN_1400b1f40) ...
if (uVar13 != 0xffffffff) {
  cVar3 = FileDb_SelectChunk(param_2, uVar13 & 0xffff);
  if (cVar3 != '\0') {
    uVar10 = (ulonglong)*(uint *)(*(longlong *)(*(longlong *)(param_2 + 0x90) + -0x10) + 0x28); // count
    func_0x0001400824b0(lStack_c0, uVar10);        // 0x14007e2f5: resize the 0x10-byte-element vector
    for (; uVar10 != 0; uVar10 = uVar10 - 1)
      FUN_140084a20(param_2);                      // 0x14007e31a: read one element
  }
}
```

One element is decoded by `FUN_140084a20` → `FUN_140085050`:

```c
// 0x140085050(element), trimmed
FUN_1400997c0(param_1, &DAT_145050510, param_2, 0);   // read u32 -> element+0x00 (byte size)
if (*(char *)(param_1 + 0x40) != '\0') {               // read mode
  if (*param_2 == 0) return;
  uVar1 = func_0x0001443d6124(*param_2);               // malloc(size)
  *(undefined8 *)(param_2 + 2) = uVar1;                // element+0x08 = buffer
}
if (*param_2 != 0)
  FUN_14009bc00(param_1, &UNK_145050518, *param_2, *(undefined8 *)(param_2 + 2));  // read blob
```

`FUN_14009bc00` `0x14009bc00` is the blob reader: it resolves the chunk by tag, checks `chunk->type == size`,
and `memcpy(dest, chunkData+8, size)`. So an element is `{ u32 size; u32 pad; void* data; }` (0x10 bytes) and
the payload lives on the heap, not in `file.db`'s mapping.

(`FUN_140083b40`, called at `0x14007e354`, is the **writer** of this section — the inverse of the code above.)

### 5.2 Wiring `ResidentBufferIndex` into the trie (A)

Immediately after the `ArchiveFiles` loop, `CFileTree_ReadSections` calls `FUN_1400a08b0(trie, &residentVec)`
at `0x14007e440`. That function walks both maps of the trie (`trie+0x8`, `trie+0x18`) and, for every entry
with `Flags & 4`:

```c
// 0x1400a08b0, trimmed  (plVar4 = tree node, entry = node+0x40)
if ((*(byte *)(plVar4 + 0xd) & 4) != 0) {                          // entry+0x28 Flags & 4
  if (*(uint *)((longlong)plVar4 + 0x6c) < (uint)(param_2[1] - *param_2 >> 4)) {   // entry+0x2c index
    plVar4[0xe] = *(longlong *)(*param_2 + 8 + (ulonglong)*(uint *)((longlong)plVar4 + 0x6c) * 0x10);
  }                                                                 // entry+0x30 = element->data
}
```

i.e. `entry+0x30 = residentVec[entry+0x2c].data`, with a bounds check against `residentVec.size()`.

### 5.3 Using it (A)

`CArchive_MountEx` sees `Flags & 4`, stores `entry+0x30` into the stream at `+0x3f0`
(`MOV [RBP+0x3a0],RBX` at `0x14007f905`, where `RBP+0x3a0` is `stream+0x3f0`), and `FUN_140077110` copies
`stream+0x3f0 + Position` for `UncompressedSize` bytes into the caller's buffer. `Position` is therefore an
**offset inside the resident block**, not a file offset, for resident entries. No `Seek`/`Read` happens.

---

## 6. Step table

| # | Step | Function @ entry | What it does | Evidence line |
|---|---|---|---|---|
| 1 | boot reads index | `boot_load_index_checksum_config` `0x1400e0db0` | `CFileTree_Load("maindata/file.db")`, aborts on failure | call at `0x1400e0e29` |
| 2 | open + hash | `CFileTree_Load` `0x14007d2a0` | open, load whole file, MD5, footer | calls `0x140079700`, `0x14009c4b0`, `0x140099120` |
| 3 | section dispatch | `CFileTree_ReadSections` `0x14007db50` | `FileTree` → `ArchiveFiles` → `LastArchiveFile` → `ResidentBuffers` | strings `0x145050540/550/560/570`; `FileDb_SelectChunk` at `0x14007de58` |
| 4 | build trie (file.db) | `FUN_140084920` (FileTree), `FUN_1400839c0` (ArchiveFiles), `FileDb_ReadStringField` (LastArchiveFile), `FUN_140084a20`+`FUN_140085050` (ResidentBuffers) | fills the 0x38-byte entries and the resident vector | calls at `0x14007de69`, `0x14007decd`, `0x14007dfb5`, `0x14007e31a` |
| 5 | open archives | loop `0x14007e3f9..0x14007e437` | one `CFileIO` per `ArchiveFiles[i]`, **index order** | `0x14007e419`, `0x14007e424` |
| 6 | archive accessor | `ArchiveFiles_At` `0x14007d080` | `*(vfs+0x50) + i*0x28` | `0x14007d0c7` |
| 7 | create node | `CFileIO_OpenNode` `0x14007c870` | `new(0xa8)`, vtable, `CFileIO_Open(path, 0x1001)` | `0x14007c8b4` |
| 8 | open | `CFileIO_Open` `0x1400757a0` | stores flags `0x1001`, calls `FUN_14007ee90` | `0x14007580c` |
| 9 | classify path | `FUN_14007ee90` `0x14007ee90` | mod overlay → `CArchive_Mount` → disk | `0x14007f139` |
| 10 | lazy mount | `CArchive_Mount` `0x14007f5f0` | trie hit → return `entry+0x18`; else parse RDA and insert | `0x14007f620`, `0x14007f62a`, `0x14007f6ad`, `0x14007f6c6` |
| 11 | RDA directory | `CArchive_ReadDirectory` `0x14007e480` | `Resource File V2.2` header, 0x230-byte entries | `0x14007e7de..0x14007e862` |
| 12 | trie insert | `PathTrie_Insert` `0x14009f700` | writes 7 qwords, last wins | `0x14007e862` |
| 13 | resident link | `FUN_1400a08b0` `0x1400a08b0` | `entry+0x30 = residentVec[entry+0x2c].data` | `0x14007e440` |
| 14 | resolve | `VFS_Stat` `0x140080910` | `PathTrie_Find` + `ArchiveFiles_At` → path/position/size/flags | `0x140080b74`, `0x140080b86` |
| 15 | lookup | `PathTrie_Find` `0x14009fb60` | lowercased component trie, returns `node+0x40` | return at `0x14009ff5e` |
| 16 | exists/size | `VFS_Exists` `0x140080500`, `VFS_Size` `0x140080e20` | `Flags & 8`, `entry+0x20` | `0x14008067a`, `0x140080e9e` |
| 17 | open | `VFS_Open` `0x140080740` | overlay → `CArchive_Mount` → disk fallback | `0x140080876`, `0x140080892` |
| 18 | read | `CFileIO::Read` `0x140074e00` | handle read / resident memcpy / archive read | `0x140074ebf` |
| 19 | read entry | `FUN_14007f290` `0x14007f290` → `CArchive_MountEx` `0x14007f870` | pick `vfs->fileio[entry[0]]`, seek, read | `0x14007f2f8`, `0x14007f914`, `0x14007fa18` |
| 20 | flags | `FUN_140077110` `0x140077110` | seek/read, inflate, decrypt, resident copy | `0x140077212`, `0x14007725c` |
| 21 | zlib | `FUN_1400935e0` `0x1400935e0` | `0x1bf0` inflate state, `78 01` header check | `0x1400939xx` |
| 22 | xor | `FUN_14006ba80` `0x14006ba80` | `srand(0x71c71c71)` + 16-bit `rand()` XOR | `0x14006ba80..0x14006bad2` |

### Call chain, condensed

```
boot 0x1400e0db0
 └─ CFileTree_Load 0x14007d2a0
     ├─ CFileIO_LoadAndHash 0x14009c4b0            (load + MD5)
     ├─ FileDb_ParseFooter 0x140099120
     └─ CFileTree_ReadSections 0x14007db50
         ├─ FUN_140084920  (FileTree chunk  -> 0x38-byte entries)
         ├─ FUN_1400839c0  (ArchiveFiles chunk -> vector @vfs+0x50)
         ├─ FileDb_ReadStringField (LastArchiveFile)
         ├─ FUN_140084a20 + FUN_140085050  (ResidentBuffers -> vector @vfs+0xb0)
         ├─ for i in 0..N-1:                          <-- the "38 archives" loop
         │    ArchiveFiles_At(vfs,i) -> CFileIO_OpenNode -> CFileIO_Open 0x1400757a0
         │       └─ FUN_14007ee90 0x14007ee90
         │           └─ CArchive_Mount 0x14007f5f0
         │               ├─ FUN_140080f30 -> PathTrie_Find   (hit: return entry+0x18)
         │               └─ (miss) CArchive_ReadDirectory 0x14007e480 -> PathTrie_Insert 0x14009f700
         └─ FUN_1400a08b0 (link resident buffers)

runtime read of a virtual path
 CFileIO::Read 0x140074e00
  └─ FUN_14007f290 0x14007f290
      └─ CArchive_MountEx 0x14007f870
          ├─ FUN_140080f30 -> PathTrie_Find 0x14009fb60      (entry)
          ├─ resident?  entry+0x30 -> stream+0x3f0
          ├─ else        vfs->fileio[entry+0] -> FUN_140075830 (attach)
          └─ FUN_140077110 0x140077110
              ├─ Seek(Position), Read(CompressedSize)
              ├─ Flags&1 -> FUN_1400935e0 (zlib inflate)
              ├─ Flags&2 -> FUN_14006ba80 (rand XOR)
              └─ Flags&4 -> memcpy(residentBase + Position, UncompressedSize)
```

---

## 7. The `file.db` side of the entry (partially proven)

`FUN_140084920` is the `FileTree` section reader/writer. In the read branch it iterates the section's map and
for each node:

```c
// 0x140084920, read branch, trimmed
uStack_f8 = *(uint *)(*(longlong *)(*(longlong *)(param_1 + 0x90) + -0x10) + 0x28) >> 1;  // record count
...
FileDb_ReadString(param_1);                       // the path
... FileDb_SelectChunk(param_1, (uint)*puStack_1e0) ...     // per-file chunk
FUN_14009eb20(plVar2, param_1);                   // decode the chunk into the node
```

so the `FileTree` chunk is a list of `(path, chunk-id)` pairs and the per-file fields live in a **separate
chunk per file**. `FUN_14009eb20` is the chunk-name/hash helper (`FNV-1a` over a formatted name, map at
`filedb+0x50`, returns the `ushort` chunk id at `+0x30`); the field-level decode that writes the seven qwords
was **not isolated** (see §8).

The proven part is the *semantics* of the slots, because the same slots are consumed by
`CArchive_MountEx`, `VFS_Stat`, `VFS_Exists`, `VFS_Size` and `FUN_1400a08b0` (§2.1, §4, §5). For the `file.db`
source specifically, `+0x18` must receive `UncompressedSize` (the read path uses it as the output length, so
any other value would break every read), and `+0x20` is the only remaining slot for `ModificationTime`. That
assignment — and therefore the true meaning of `VFS_Size` — is **inferred, not proven** (§8 item 2).

---

## 8. NOT FOUND / unproven

| # | Claim not proven | What was searched |
|---|---|---|
| 1 | The exact per-field decoder that turns a `FileTree` per-file chunk into the 7-qword entry (`+0x00…+0x30`). | `ghidra.ps1 callers 0x14009f700` (only `0x14007e862`, `0x14009f98b`, `0x14009f9dc`); decompiled `FUN_140084920` (whole), `FUN_14009eb20`, `FUN_14009c2d0`, `FUN_14009bc00`. The decode happens through `FUN_14009eb20`/`FileDb_SelectChunk`, whose argument registers the decompiler drops. |
| 2 | Which `file.db` tag fills `entry+0x18` vs `entry+0x20` (`0x8006`/`0x8007`), and whether `VFS_Size` returns a size or a modification time. | `ENGINE-BOOT-ORDER.md` §4.3 says `+0x18 = ModificationTime`, `+0x20 = UncompressedSize`; the read path (`0x14007f8c4`, `0x14007fa0c`, `memcpy` length, `CArchive_Mount` return value) proves `+0x18` is the byte count the reader uses, so that label is wrong. The record decoder itself was not isolated (§8 item 1), so the `+0x20` assignment stays inferred. |
| 3 | Identity of `FUN_140092650` (opens the loose path in `CArchive_Mount` / `CArchive_MountEx`). | Decompiled callers only; not decompiled itself. It takes `(path, &name, &path2, 1)` and returns bool. |
| 4 | Identity of the zlib entry `FUN_1401667d0` (inflateBack vs inflateInit2_). | Matched structurally (`0x1bf0` state, `windowBits 15`, `78 01` header, callback `0x140093a90`). The zlib error strings `0x145062410` / `0x145061b28` have **no direct xref** (`ghidra.ps1 xref` on each), so the inflate symbol could not be named from strings. |
| 5 | Whether `CompressedSize` is ever different from `UncompressedSize` for `Flags & 1` entries in the shipped data. | Not measured; the code path exists (`FUN_1400935e0`) but no sample entry was inspected. |
| 6 | Semantics of the `'|'` split in boot (`0x1400e0f76..0x1400e1084`) and why boot enumerates `ArchiveFiles` there. | Decompiled boot `0x1400e0db0`; the branch that runs when the benchmark string is empty walks `vfs+0x50` stride `0x28`. Purpose not established. |
| 7 | Direct caller of `VFS_Stat` `0x140080910`. | `ghidra.ps1 callers 0x140080910` → `(none)`, even after the body was repaired; reached through a vtable. (`VFS_Open` does have one direct caller: `0x1400aa027` in `ModOverlay_Open`.) |
| 8 | Identity of the two maps at `trie+0x8` / `trie+0x18` and of `FUN_1400a03b0` (path splitter) / `FUN_1400a0db0` (map slot). | Decompiled `PathTrie_Find` / `PathTrie_Insert` / `FUN_1400a08b0`; behaviour proven, types not named. |
| 9 | Whether `FUN_14006ba80` is the only decryption applied (e.g. no pre-XOR before inflate). | `FUN_140077110` shows the XOR only after a successful read/inflate; `bStack_2c` (the `Flags & 2` bit) is also handed to `FUN_1400935e0`, and that parameter's use inside the inflater was not traced. |

---

## 9. Practical consequences for the editor

* A virtual path needs exactly two things from `file.db`: the trie entry (`ArchiveFileIndex`, `Position`,
  `CompressedSize`, `UncompressedSize`, `Flags`) and `ArchiveFiles[ArchiveFileIndex]` (the archive file name).
  No archive directory scan is needed for shipped content.
* Archive identity is positional: `vfs->fileio[i]` is created in `ArchiveFiles` order, so index `i` always
  means `ArchiveFiles[i]`. Reordering that vector would break every entry.
* `Flags & 4` entries are **not** in any `.rda`; their bytes come from `ResidentBuffers` and `Position` is an
  offset inside that buffer. A reader that ignores resident entries will report the file as missing.
* `Flags & 2` is a `rand()`-XOR with a constant seed, applied to the buffer after read/inflate. It is
  reproducible outside the game without any key material.



