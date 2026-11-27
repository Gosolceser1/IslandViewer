# Containers, from the engine's own readers

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-03 (mtime)
Supersedes: -        Superseded by: -

Everything here is read out of `Anno1800.exe` with addresses. This is the reference our own
`IslandEditor.Formats` implementation is checked against — not a description of an external tool.

## 1. `.rda` archive — V2.2 only, read-only

| function | address | role |
|---|---|---|
| `Rda_ReadHeader` | `0x140076d80` | reads the **792-byte (0x318)** header; version string at `+0x000`, `u64 @ +0x310` = first block descriptor |
| `Rda_NextBlock` | `0x140076ea0` | walks **32-byte** descriptors |
| `Rda_LoadBlock` | `0x140076f80` | loads one block |
| `CArchive_ReadDirectory` | `0x14007e480` | reads the **0x230-byte** directory entries |
| `CArchive_Mount` | `0x14007f5f0` | mount point |
| `CFileIO_Open` | `0x1400757a0` → `0x14007ee90` → `0x1400758d0` | open a member |

Block descriptor (32 bytes):

```
u32 flags
u32 entryCount
u64 csize
u64 usize
u64 next      // == file size ends the chain
```

The block payload sits **immediately before** its descriptor: `seek(tell() - 0x20 - csize)`. It is
then optionally XOR-obfuscated (`0x14006ba80`) and/or zlib-inflated (`0x140093560` →
`0x140166520`).

Directory entry (0x230 bytes): UTF-16 path at `+0x000`, `u64 offset @ +0x208`, `csize @ +0x210`,
`usize @ +0x218`, `mtime @ +0x220`. Nested `.rda` members are handled.

**There is no `.rda` writer.** `"Resource File V2.2"` occurs once in the 430 MB image with three
references, all read paths. `"Resource File V3"` and `"Resource File V2.0"` do not exist anywhere.
Only `CZipArchive::Save` and `SignResourceFile` exist, so packing is external.

## 2. FileDB document container — two on-disk variants, one in-memory model

**V1** (used by `file.db`): chunks `[u32 size][u16 id][u16 0]` + payload + pad to 8; the footer ends
with `0xFFFFFFFD` and two name-table offsets. Parsed by `FileDb_ParseFooter` `0x140099120` →
`0x140098930`.

**V2** (used inside `.a7t`, `gamedata.data`, `.a7tinfo`): `u16 id` + LEB128 length + payload; the
footer is a trailing `u32` table offset. Parsed by `0x140098b30` + `0x1400b2f00`.

**Attributes carry no type tag.** The type is implied by payload size, enforced by the readers:
`FUN_140099a40` (1 B bool), `FUN_1400997c0` / `0x140099720` (4 B), `FUN_140099680` (8 B),
`FileDb_ReadStringField` `0x14009da60` (UTF-16).

A writer exists: `FileDb_WriteTag` `0x140098f20`, `FileDb_WriteEnd` `0x140098ec0`, plus
`0x1400987a0` / `0x140098810` / `0x140098e50`.

## 3. Correction that matters for the loader

**`.a7t` files are RDA V2.2 archives**, each containing one zlib-compressed `gamedata.data` entry.
Verified on `moderate_c_01.a7t` and `colony01_m_01.a7t`. `gamedata.data` is then a FileDB V2
document (91 decoded node names, including `TerrainManager`, `HeightMap`, `IslandManager`).

This is why the loader sees an island as a bundle with a `|gamedata.data` member: the `.a7t` is an
archive, not a document.

## 4. Compression

zlib inflate only (`0x140166520`, with the strings `"bad zlib header"` / `"zlib corrupt"`), plus a
seeded-XOR obfuscation path (`0x14006ba80`, not observed on shipped data) and a 16-byte prefix flag.
**No LZ4, Oodle, Snappy or ZSTD.**

## 5. Cross-check: our reader already matches

`src\IslandEditor.Formats\Archive\RdaDirectory.cs` uses the same constants the engine does:

- magic string `"Resource File V2.2"`;
- `HeaderSize = 792` (0x318);
- 32-byte block descriptors, with the block payload located **before** its descriptor.

So the archive reader is not an independent guess that happens to work — it is the engine's layout.
What it does not do is the seeded-XOR path (`0x14006ba80`), which has not been observed on shipped
data.

## 6. Open

- `.rda` header bytes `0x104..0x30F` (the 792-byte header is mostly unread by the paths traced).
- Directory entry fields `+0x228` / `+0x22C`.
- The per-entry inflate wrapper.
- V1 trailer extras beyond the two name-table offsets.
- V2 table-header byte.
- `.a7te` and the `rd3d.data` variant.
