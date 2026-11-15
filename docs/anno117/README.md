# Anno 117 — complete reference

Game: 117        Topic: index
Status: current
Last verified: 2026-11-13 (mtime)
Supersedes: -        Superseded by: -

Goal: every shipped thing about Anno 117, A to Z, with the evidence for each statement. Nothing is
planned here and nothing is changed.

**Update 2026-11-13:** the 117 **profile** is now in the viewer
(`src\IslandEditor.Core\Games\GameProfiles.Anno117.cs`), so the tool no longer refuses the install:
`--list-islands "<Anno 117>"` prints all 145 islands (up to 960x960 WS) and Anno 1800 still prints its
300 + benchmark. Opening a 117 island stops at exit 4 with `NOT FOUND renderer ... declares
Deferred117` — the renderer is still a separate, unimplemented path
(`docs/anno117/islands/ANNO117-ISLAND-INVENTORY.md` §8, §9.1).

Install measured: `C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana`
(2026-11-07). `maindata` = 45 files: 42 `.rda` (200,371,251,318 B), `file_h.db` (148,229,944 B),
`checksum_h.db` (32 B), `ifo_checksum.db` (10 B).

## Documents

| file | covers |
|---|---|
| document | state | covers |
|---|---|---|
| [FORMAT-SURVEY.md](FORMAT-SURVEY.md) | current | first pass: install inventory, container check, index schema, checksum, `mods/` |
| [01-CONTAINER.md](01-CONTAINER.md) | current | every archive: header, blocks, entries, flags, tombstones, member decode |
| [02-INDEX.md](02-INDEX.md) | current | `file_h.db` in full: dictionaries, every record, path roots, flags, archive map, `ifo_checksum.db` |
| [03-FORMATS.md](03-FORMATS.md) | current | every file extension shipped, what it is, how it decodes |
| [04-ISLANDS.md](04-ISLANDS.md) | current | the island family: `.a7m`, `.a7minfo`, `.a7me`, `.a7t`, `rd3d.data`, `gamedata.data`, `.ctt`, `.tmc` |
| [05-CONFIG.md](05-CONFIG.md) | current | config, assets, templates, properties, engine settings, ambient graphs |
| [06-SHADERS.md](06-SHADERS.md) | current | `.fxo` / `.fx` / DXIL: what ships, what is recoverable |
| [07-EXECUTABLE.md](07-EXECUTABLE.md) | current | `Anno117.exe`: PE facts, imports, engine class tree, key statics, version |
| [08-MODS.md](08-MODS.md) | current | the mod loader: `mods/`, `modinfo.json`, profiles, load order, engine strings |
| [FORMAT-COMPARISON.md](FORMAT-COMPARISON.md) | current | field-by-field Anno 1800 vs Anno 117 reader assumptions |
| [READER-PLAN.md](READER-PLAN.md) | current | the three index changes, the guard, the test matrix — decision-ready |
| [10-GHIDRA.md](10-GHIDRA.md) | current | the 117 Ghidra project, what works, and the first data-to-exe references |
| [12-GAMEDATA.md](12-GAMEDATA.md) | being written | the `gamedata.data` element/attribute schema, all islands, compared with 1800 |
| [13-PROP-DESCRIPTOR.md](13-PROP-DESCRIPTOR.md) | current | 117 `.cfg` vs 1800 `.prp` — different schema; 117's is 1800's **`.cfg`**, not `.prp` |
| [14-PORT-SCHEMA.md](14-PORT-SCHEMA.md) | being written | port schema matrix: lossless / transformable / unrepresentable |
| [15-PORT-ASSETS.md](15-PORT-ASSETS.md) | being written | how much of a ported island's content exists in the other game |
| [16-PORT-ENGINE.md](16-PORT-ENGINE.md) | current | what each engine requires for a foreign island: registration records, hard gates, structural differences |
| [17-PORT-TOOLING.md](17-PORT-TOOLING.md) | current | our writer re-encodes both games byte-identically — the tooling half is solved |
| [18-PORT-RULES.md](18-PORT-RULES.md) | being written | every island, every rule, LOSS / TRANSFORM / DIRECT across games and regions |
| [19-PORT-PROTOTYPE.md](19-PORT-PROTOTYPE.md) | being written | an actual port attempt, measured, with the blockers named |
| [20-MODLOADER-RULES.md](20-MODLOADER-RULES.md) | current | the loader's rules, and the live proof that 117 patches `.cfg` files |
| [21-PORT-RENDER-RULES.md](21-PORT-RENDER-RULES.md) | current | Claude's render-side judgement: what is session-owned, what a port breaks |
| [22-SPLAT-ORDER-117.md](22-SPLAT-ORDER-117.md) | current | 117 exe: splat order, default material set, header gate, install detection, FNV field hash — each with the address and the proving line |
| [23-PUBLIC-SOURCES.md](23-PUBLIC-SOURCES.md) | current | public sources (GDC 2026 Anno 117 talk, devblogs): what they corroborate locally, what stays open, engine naming |
| [PORT-SURVEY-PLAN.md](PORT-SURVEY-PLAN.md) | queued | the two full-population port surveys (117→1800, 1800→117) and the verdict they feed |
| [GAPS.md](GAPS.md) | current | everything still unknown, with what would settle it |

## Rules for every document

1. **Evidence first.** Every number is a measurement with the file and offset/field it came from, or
   it is marked `INFERRED`. A claim without both is not a finding.
2. **State the sample.** "All 42 archives" or "24/24 sampled" — never "the archives".
3. **Absence needs a scan.** Say which files, which byte patterns, how many bytes, before writing
   "does not exist". Otherwise write "not found in the paths examined".
4. **No invented structure.** If a field's meaning is unknown, write `UNKNOWN` and add it to
   `GAPS.md`; do not name it after what it probably does.
5. **Read-only.** Game files are opened `rb` / `FileAccess.Read`. Nothing under the install is
   written, moved or renamed. Scratch files go to `%TEMP%\opencode\anno117\`.
6. **Do not touch** `tools/`, `src/`, or any doc outside `docs/anno117/`.

## Known-proven facts (do not re-derive; extend)

- Container: 42/42 `"Resource File V2.2"`, 792-byte header, 32-byte block descriptor, 560-byte
  entry, 24,023 blocks, 489,576 raw entries, `flags=8` tombstones ×23,247 with `entryCount == 1`.
- Index: FileDB v3, 6 tags / 8 attributes, flat `ArchiveMap > FileMap`, 452,477 records (429,641 live),
  `0x8000` = FNV-1a64 of the path (UTF-8, little-endian), 42 `ArchiveFiles`.
- Checksum: `md5(md5(file_h.db) + "\r\n" + 5443083368c9be33b50e3fdb3a8fa287)` = `checksum_h.db`.
- Exe: `Anno117.exe` 396,163,064 B, PE32+ AMD64, `InternalName` = `Anno8.exe`.
- Live file count by extension (from `format_audit.py --profile 117`): 51 extensions, 429,641 files.
