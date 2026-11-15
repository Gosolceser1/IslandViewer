# Anno 117 — names applied in `Anno117.exe.bndb`

Game: 117        Topic: decompiled
Status: current
Last verified: 2026-11-10 (mtime)
Supersedes: -        Superseded by: -

Every entry is a **user symbol written into the database** (`bn_symbol_define` / `bn_symbol_rename`),
read back with `bn_function_info` / `bn_data_at` after writing.

Valid **only** for the database built from `tools\Anno117.exe`
(sha256 `7A95636A8C8818E3E9BE25D08753CC84CE64221E862F8F54A26AFC4013493E6F`, 396,163,064 bytes,
image `0x140000000`–`0x157c0c970`, entry `0x14c413b60`). Never carry these to another build.

## The container itself

| address | name | evidence |
|---|---|---|
| `0x1482fcdd0` | `rda_header_read` | reads `0x318` bytes through vtable slot `+0x18` — `(*(*arg1 + 0x18))(arg2, &arg1[0x13], 0x318) == 0x318` — then `memcmp(&arg1[0x13], "Resource File V2.2", r8)` with the length forced to `0x12` (18) and the real length required to be exactly `0x12`; on success stores `arg1[0x7d] = arg1[0x75]` and returns the buffer at `arg1[0x13]` (byte `+0x98`), otherwise returns 0 |
| `0x1482f9560` | `rda_header_write` | zeroes `0x318` bytes at `arg1[0x13]`, copies `"Resource File V2.2"` into it, writes `0x318` bytes through vtable slot `+0x10`, then records `arg1[0x7c] = (*vtable+0x28)(arg1) - 8` |
| `0x1403e1340` | `rda_archive_open` | wraps the stream (`sub_140406a70`), computes the size (`sub_1403e0b40`), calls `j_rda_header_read`; returns 0 when the header check fails |
| `0x14830aa30` | `rda_read_descriptor` | loop: seek to `arg1[0x7d]`, `read 0x20` bytes into `arg1[0x78]`, take the next offset from `arg1[0x7b]`, stop at `(*vtable+0x30)(arg1)`; returns the 32-byte descriptor at byte `+0x3C0` |

### The 32-byte descriptor record, as the shipped data defines it

`docs\anno117\RDA-DESCRIPTOR-CHAIN.md` establishes this over **42/42 archives and 24,023 records**:

```
+0x00 u32 flags        only 0 (776) and 8 (23,247) occur
+0x04 u32 entryCount
+0x08 u64 sizeA        == entryCount * 560 == sizeB on 24,023/24,023
+0x10 u64 sizeB
+0x18 u64 next         next > current on 24,023/24,023; chain ends exactly at fileSize (42/42)
```

The binary agrees with the data: `rda_read_descriptor` reads `0x20` bytes into `arg1[0x78]`
(byte `+0x3C0`), and the next position it uses is `arg1[0x7b]` — byte `0x3D8`, i.e. **record +
0x18**, the same field. Independent sample re-checked here: `config.rda` (1 descriptor),
`infotips.rda` (1), `ui.rda` (9) all end exactly at `fileSize`.

Rejected hypotheses are listed in that report: no name-offset field, no timestamp, no sentinel
record, no descriptor count in the header. `sizeA` vs `sizeB` (stored/uncompressed) cannot be
separated on 117 data because they are equal everywhere.

### Why those offsets are consistent, end to end

| step | arithmetic | meaning |
|---|---|---|
| header buffer | `arg1[0x13]` = byte `+0x98` | 792-byte header image inside the object |
| first-block pointer in the header | header `+0x310` | ninth-greatest field per the shipped-data test |
| same pointer inside the object | `0x98 + 0x310 = 0x3A8` = `arg1[0x75]` | the value the reader copies |
| current file position | `arg1[0x7d]` = byte `+0x3E8` | set from `arg1[0x75]` on a successful header read |
| descriptor read | `read 0x20` at that position into `arg1[0x78]` = byte `+0x3C0` | 32-byte entries, matching the documented block descriptor size |

That is the whole open path in four calls, and it matches the 42/42 shipped-data test (magic, zero fill, valid `+0x310` pointer).

**Cross-game check (both databases loaded, 2026-11-09).** Anno 1800's reader
`0x140076d80` — now also named `rda_header_read` in `Anno1800.exe.bndb` — has the *same* structure:

```
(*(*arg1 + 0x18))(arg2, &arg1[0x13], 0x318) == 0x318      identical call, identical size
compare "Resource File V2.2"                              std::string compare instead of memcmp
arg1[0x80] = arg1[0x75]                                   flag at 0x80, not 0x7d
```

So the algorithm is the same in both games — same vtable slot, same buffer offset, same 792-byte
header — while the addresses and the object layout differ. That is exactly why addresses must not be
carried between builds, and it is also why the earlier "cross-game citation" of `0x140076d80` inside
`docs/anno117` was wrong: right function, wrong game.

## Terrain serialisation (named earlier, kept)

| address | name | evidence |
|---|---|---|
| `0x14247a280` | `IslandVolatileDataBuffer_SerializeTerrainData` | its own embedded literal `rd3d::IslandVolatileDataBuffer::SerializeTerrainData`; body references `MaterialIDs2`, `MaterialAlphas2`, `Levels`, `UsedMaterialBits`, `NumUsedMatBitsMips`. It does **not** reference the container magic |
| `0x1424786e0` | `terrain_section_writer` | builds the `"Terrain"` section key, calls the serializer above |
| `0x142477e00` | `terrain_write_commit` | calls `terrain_section_writer`, clears `+0x61`, returns 1 |

## Strings

| address | name | literal |
|---|---|---|
| `0x1454a0f58` | `rda_magic_v22` | `Resource File V2.2` — first 19 bytes of **42/42** shipped `.rda` files |
| `0x1454a34b0` | `rda_str_write_error` | `Can't write to the resource file\n` |
| `0x1454a42d0` | `rda_str_corruption` | `File corruption detected` |
| `0x1454a43b0` | `rdgc_log_InitRDAFileSystem` | `rdgc::CGameClient::InitRDAFileSystem` |

## Pinned cross references

Each address below has a **Pinned Cross References** tab open in the 117 database (`x`, with
`ui.defaultXrefInterface = pinned`), so the references are one click away after reopening:

`0x1482fcdd0` reader · `0x1482f9560` writer · `0x1403e1340` open · `0x14830aa30` descriptor ·
`0x1454a0f58` magic · `0x1454a42d0` corruption message · `0x1454a34b0` write-error message

The database was saved afterwards so the tabs are part of the saved view state.

## How the references were finally obtained

The MCP's `bn_data_xrefs_to` returns **0 rows** in this build even for the RTTI record, and Qt
accessibility is off so the pane cannot be read as text. Ghidra refuses the 117 project
(`VersionException: data created with newer version`). The references were therefore computed from
the **file bytes** by `tools\annore\pe_refs.py`: parse the PE section table, walk the executable
sections, decode `REX 8D/8B modrm disp32`, and compare `next_instruction + disp` against the target.
```
target 0x1454a0f58: 3 references   0x1403e187b, 0x1482f9581, 0x1482fce22
target 0x1454a42d0: 4 references   0x140468dee, 0x142a2e81c, 0x142a302cb, 0x142a30fb0
target 0x1454a34b0: 1 reference    0x14044edeb
```

Two earlier mistakes are worth keeping in mind:

- the references were read from a blurry capture as `0x14247F958` / `0x14247FCF22`; they are actually
  `0x1482F9581` / `0x1482FCE22` (`82`, not `27`), which is why those addresses looked unmapped;
- a pinned cross-reference pane shows the references of the **last selection**, so a stale pane led to
  a wrong "this function stamps the magic" claim that has since been corrected.

### Correction, 2026-11-10 — the limitation is narrower than stated above

Both databases have now been fully analysed in Binary Ninja (117: 332,098 functions / 3.57 M strings;
1800: 358,746 / 3.88 M). Re-measured with that state:

| target | BN `bn_data_xrefs_to` | independent |
|---|---|---|
| `0x141c42170` (1800 function, 3 vtable entries) | **3 rows** | `pe_refs.py` agrees |
| `0x1451e6660` (`"TERRAIN_SET_NODE_DATA"`) | **1 row** (the opcode-name table entry at `0x1451f1188`) | as documented in `READER-COMMAND-STREAM.md` |
| `0x1454a0f58` (117 magic string) | **0 rows** | `pe_refs.py` finds 3 |

The third row is not a stale-pane artefact and not a false positive: the instruction is real,

```
1403e187b: LEA RDX,[0x1454a0f58]    [FUN_1403e1340]      (Ghidra disasm, ghproj_117)
```

So the correct rule is: **BN xrefs work for tables, strings and data once analysis has completed, and
still miss RIP-relative `LEA` into data.** `pe_refs.py` stays mandatory for pointer provenance; a
blanket "BN returns 0" is wrong and hid a working second method.
