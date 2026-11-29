# tools/annore — script index

Read this before writing a new script here. The folder is flat and large (93 scripts);
most of them are one-off probes kept for reproduction, and the core tool is a small subset.

Every purpose line below is **quoted from the script's own header comment**; `no header comment`
means the file documents nothing, not that it is unused. That is the honest state, not a guess.

Generated 2026-11-24 from the files and from an audit of all 422 markdown files in the repo.
Regenerate the citation columns the same way if you add rows; keep them accurate rather than pretty.


## The core tool (the four-layer wrapper)

`ghidra.ps1` → `ghidra_cli.py` → `ghidra_session.py` → `ghidra_power.py`, all over one PyGhidra
process. Commands, projects and caveats are in `POWER.md` and in `AGENTS.md` §"Tooling: The Ghidra".

- **`data_exe_index.py`** — Data -> exe index: where every name the game data uses appears in the executable (Anno 1800 / 117).
- **`field_types.py`** — Type every FileDB field name by the engine's own read call (Anno 1800 / Anno 117).
- **`ghidra.ps1`** — Single entry point for Ghidra work on an Anno executable - PyGhidra session first, headless last.
- **`ghidra_cli.py`** — ghidra_cli.py - the implementation behind `tools\\annore\\ghidra.ps1`.
- **`ghidra_power.py`** — ghidra_power.py - deeper Ghidra commands for ghidra.ps1, each aimed at a wall hit in practice.
- **`ghidra_session.py`** — ghidra_session.py - one PyGhidra process, many Ghidra queries.
- **`inventory_view.py`** — inventory_view.py - turn `ghidra.ps1 inventory` output into something a person or agent can see.
- **`pe_unwind.py`** — PE exception-directory (.pdata) lookup and UNWIND_INFO decode - no Ghidra, no project lock.
- **`serve_inventory.py`** — Serve the Ghidra inventory (explorer.html) on http://127.0.0.1:8765 for whichever user runs it.

## Everything else, by family


### Binary Ninja UI (keyboard-only driving of the app; not a reverse-engineering tool) (16)

| script | what it does (from its header) | cited by |
|---|---|---|
| `bn_focus.py` | Move the Binary Ninja view to an address. No screenshot, no MCP server. | 1 docs, historical only |
| `bn_goto.ps1` | Move the Binary Ninja GUI to an address (visible channel). | 1 docs, historical only |
| `bn_gui_bridge.py` | Binary Ninja GUI bridge: make every agent action visible in the UI. | 1 docs, historical only |
| `bn_job.py` | Enqueue one visible job for the Binary Ninja GUI bridge and print its result. | 1 docs, historical only |
| `bn_keys.ps1` | Send keystrokes and clicks to the Binary Ninja window. No gate, no MCP server. | 1 docs, **current**: `BINJA-SETTINGS.md` |
| `bn_list_names.py` | no header comment | 1 docs, historical only |
| `bn_relaunch_a11y.ps1` | Relaunch Binary Ninja with QT_ACCESSIBILITY=1 so Qt publishes its widget tree to UI Automation. | — (no doc) |
| `bn_shot.ps1` | Capture exactly the Binary Ninja window to a PNG. No desktop-control lease needed. | 3 docs, **current**: `BINJA-KEYBINDINGS.md` |
| `bn_step.py` | One synchronised step: move the Binary Ninja view to an address, then read it through MCP. | 1 docs, historical only |
| `bn_sync.py` | Synchronised reverse engineering: background read + visible GUI movement in one command. | 1 docs, historical only |
| `bn_tools.py` | Dump the Binary Ninja MCP server's complete tool inventory to Markdown. | 1 docs, historical only |
| `bn_visible.py` | Drive the Binary Ninja GUI visibly, with a screenshot after every step. | 2 docs, **current**: `BINJA-KEYBINDINGS.md` |
| `bn_watch_demo.py` | Watch-in-BN demo: navigate to a function, decompile it, and log it in the UI. | 1 docs, historical only |
| `bn_write_settings.ps1` | Rewrite %APPDATA%\Binary Ninja\settings.json WITHOUT a byte-order mark. | — (no doc) |
| `win_mcp.py` | Talk to the Windows-MCP desktop server (streamable HTTP, default port 8001). | 1 docs, historical only |
| `win_mcp_start.ps1` | Start the Windows-MCP desktop server that gives the agent eyes and hands. | 2 docs, historical only |

### RDA / .a7m archive probes (12)

| script | what it does (from its header) | cited by |
|---|---|---|
| `rda_a7m_nested.py` | Parse .a7m island bundles in place: they are RDA members whose contents are themselves an RDA. | 1 docs, historical only |
| `rda_a7m_verify.py` | Extract shipped .a7m bundles from `*.rda` and validate them as nested RDA V2.2 (single-entry zlib blocks, entry tables before their descriptors). | 1 docs, **current**: `01-CONTAINERS-FILEDB.md` |
| `rda_a7m_parse.py` | Parse .a7m island bundles properly. | 3 docs, **current**: `01-CONTAINER.md` |
| `rda_bounds_check.py` | Cross-check the shipped .rda descriptors against the bounds enforced by rda_read_descriptor. | 1 docs, **current**: `01-CONTAINER.md` |
| `rda_entry_dump.py` | Decode one 560-byte member record: UTF-16 path first, then the numeric fields after it. | 1 docs, historical only |
| `rda_entry_layout.py` | Recover the 560-byte member record layout from a shipped archive, using printable paths as anchors. | 1 docs, historical only |
| `rda_hash_test.py` | Test whether the +0x220 u64 in each member record is a hash of the member path. | 1 docs, historical only |
| `rda_members.py` | Enumerate .rda members using the recovered record layout and validate it against the file. | 1 docs, historical only |
| `rda_members_flags.py` | Member enumeration with descriptor flags carried through. | 1 docs, **current**: `01-CONTAINER.md` |
| `rda_members_full.py` | Full-population member enumeration + validation for Anno 117 .rda. | 1 docs, **current**: `01-CONTAINER.md` |
| `rda_verify_layout.py` | Verify the decoded RDA V2.2 layout (header, descriptors, entries, tombstones, resident blocks) against a whole `maindata` population. | 1 docs, **current**: `01-CONTAINERS-FILEDB.md` |
| `rda_v22_ref.py` | Reference implementation of RDA V2.2 (key stream, read, write) with a self-test: key-stream vector, shipped `data0.rda`, write→read round-trip. | 1 docs, **current**: `01-CONTAINERS-FILEDB.md` |

### PE-file probes (no JVM) (5)

| script | what it does (from its header) | cited by |
|---|---|---|
| `pe_find_qword.py` | Report where an 8-byte pointer to a VA appears in a PE file (vtable slot discovery). | 1 docs, historical only |
| `pe_floats.py` | Read little-endian dwords/floats at VAs from a PE file (no Ghidra). | 1 docs, historical only |
| `pe_inspect.py` | pe_inspect.py - read-only PE facts for an Anno executable without Ghidra (mmap, no full-file read). | 5 docs, **current**: `07-EXECUTABLE.md` |
| `pe_refs.py` | Find every RIP-relative reference to a VA inside a PE file, from the bytes on disk. | 3 docs, **current**: `RE-NAMES.md` |
| `pe_vtable.py` | Dump the 32-bit RVA table that contains a given function's slot. | 2 docs, **current**: `ARCHIVE-PATH-CANDIDATES.md` |

### Phoenix UI (PHX*) resources (3)

| script | what it does (from its header) | cited by |
|---|---|---|
| `phx_check.py` | Structural conformance check for a Phoenix UI corpus (PHX*), no game, no Ghidra. | 1 docs, **current**: `PHX-CLASS-TABLE-2026-11-24.md` |
| `phx_refs.py` | Find and validate Phoenix UI template references in a corpus — discovering, not asserting. | 2 docs, **current**: `HANDOFF-PHX-READER-2026-11-24.md` |
| `phx_strings.py` | Extract the CRC-validated named strings from a Phoenix UI resource (PHX*). | 2 docs, **current**: `HANDOFF-PHX-READER-2026-11-24.md` |

### Engine constants read from the exe (no JVM) (3)

| script | what it does (from its header) | cited by |
|---|---|---|
| `engine_constants.py` | Read engine constants out of a shipped Anno executable, with a build guard. | 4 docs, **current**: `ENGINE-CONSTANTS.md` |
| `engine_name_sites.py` | Resolve every name in ENGINE-NAMES.tsv to the code that loads it, in one pass. | 1 docs, historical only |
| `engine_names.py` | Harvest the names the engine carries about itself, into one TSV — repeatable, no typed lists. | 1 docs, historical only |

### Water / ambient documents (1)

| script | what it does (from its header) | cited by |
|---|---|---|
| `ambient_water_census.py` | Census of the <Water> block across the shipped ambient documents. | 1 docs, **current**: `WATER-AMBIENT-CENSUS-2026-11-24.md` |

### Scattering / vegetation probes (one investigation) (4)

| script | what it does (from its header) | cited by |
|---|---|---|
| `scat_callers.py` | List direct `call rel32` sites to an address, with the instructions that set up RCX/RDX. | 1 docs, historical only |
| `scat_dump.py` | Dump every .pdata fragment inside an address range, fragment by fragment. | 1 docs, historical only |
| `scat_scan.py` | Locate the functions that touch a struct field, two independent ways. | 1 docs, historical only |
| `scat_store.py` | Every memory store in the image whose destination span overlaps a struct field. | 1 docs, historical only |

### Bezier-path investigation (6)

| script | what it does (from its header) | cited by |
|---|---|---|
| `anno1800_bezier_assets.py` | Extract the BezierPath template block from an Anno 1800 data pack. | 1 docs, historical only |
| `bezier_coverage.py` | Coverage audit: which callees of the core BezierPath functions are not dumped? | 2 docs, **current**: `LAYOUT-PLAN.md` |
| `count_bezier_props.py` | Locate CreatedInPathEditor / TransformOnlyStartPoint / bezierpathstart per member of config.rda. | 1 docs, historical only |
| `extract_bezier_assets.py` | Extract the assets that contain a non-empty <BezierPath> element, plus a <Points> sample. | 1 docs, historical only |
| `find_bezier_members.py` | Find the members of config.rda whose text contains a non-empty <BezierPath> element. | 1 docs, historical only |
| `search_bezier_data.py` | Search shipped archives for serialised BezierPath content (element with children, not self-closing). | 1 docs, historical only |

### Live process reads (read-only, running game) (3)

| script | what it does (from its header) | cited by |
|---|---|---|
| `live_dump.py` | Read CEngineSettings + the camera/view chain from a live Anno 1800, read-only. | 3 docs, **current**: `PERFORMANCE.md` |
| `live_read.py` | Read Anno 1800 live render settings without attaching a debugger. | 11 docs, **current**: `FORMAT-SURVEY.md` |
| `live_state.py` | Read-only snapshot of the running game's terrain/render state (Anno1800.exe). | 9 docs, **current**: `LIVE-READ-2026-11-07.md` |

### Corpus / block dumpers (3)

| script | what it does (from its header) | cited by |
|---|---|---|
| `dump_batch.py` | Batch-dump the complete decompilation of a list of functions, with a manifest. | 1 docs, **current**: `BEZIERPATH.md` |
| `dump_block.py` | Recover + decompile every function in an address block into one grepable file. | 1 docs, historical only |
| `dump_full.py` | Dump a function's complete decompilation (paginated) to a file. | 1 docs, **current**: `BEZIERPATH.md` |
| `bn_range_corpus.py` | Export Pseudo C / HLIL / MLIL / LLIL for every Binary Ninja function in an address range into one grep-able, resumable corpus file. | — (new 2026-11-29) |

### rdsdk naming passes (3)

| script | what it does (from its header) | cited by |
|---|---|---|
| `name_rdsdk_all.py` | Name the 17 rdsdk class registrars. | 1 docs, historical only |
| `name_rdsdk_registrars.py` | Name the rdsdk class registrars from the class-name LEA they load, and fix two wrong names. | 1 docs, historical only |
| `name_rdsdk_registrars2.py` | Match each rdsdk registrar to its class name by requiring len(name) == the r8d immediate. | 1 docs, historical only |

### Field-name → reader probes (4)

| script | what it does (from its header) | cited by |
|---|---|---|
| `field_hash_check.py` | Check the FNV-1a32 field-name hypothesis at each code site. | 1 docs, **current**: `10-GHIDRA.md` |
| `field_readers.py` | Find the code that reads given fields of an object held in a global pointer. | 2 docs, **current**: `ENGINE-ANTIALIASING.md` |
| `find_field_sites.py` | Find every site in an image that touches `[<global> + <offset>]`. | 4 docs, **current**: `ANNO117-FRAME-AND-LOD.md` |
| `scan_field.py` | List instructions in an address range that access [reg+<off>] for the given offsets. | 1 docs, historical only |

### Code-site helpers (2)

| script | what it does (from its header) | cited by |
|---|---|---|
| `site_context.py` | Print the instructions after each given address, with string targets of LEA/MOV annotated. | 1 docs, **current**: `ENGINE-ANTIALIASING.md` |
| `site_disasm.py` | Disassemble around a list of addresses in one session. | 1 docs, historical only |

### Function-boundary helpers (2)

| script | what it does (from its header) | cited by |
|---|---|---|
| `fn_inspect.py` | Recover and inspect a function body in ONE transaction, from its entry point. | 9 docs, **current**: `PERFORMANCE.md` |
| `fn_offsets.py` | Scan a list of functions for accesses to given structure offsets. | 1 docs, **current**: `CORRECTIONS-2026-11-13.md` |

### General helpers (no family prefix) (20)

| script | what it does (from its header) | cited by |
|---|---|---|
| `ambient_graph_eval.py` | Evaluate the shipped ambient graph documents the way the engine does. | 2 docs, historical only |
| `apply_types.py` | apply_types.py -- create and apply the confirmed Anno 1800 render data types with PyGhidra. | 4 docs, **current**: `GAPS.md` |
| `atmosphere_eval.py` | Evaluate Anno 1800 ambient graphs at a time of day, exactly as 0x141fc95f0 / 0x141fc97e0 do. | 3 docs, **current**: `PROJECT-AUDIT-TOOLS.md` |
| `auto_test.py` | Bounded auto-analysis test. | 1 docs, historical only |
| `bin_scan.py` | Which module in a folder contains given ASCII/UTF-16 strings? | 1 docs, **current**: `CORRECTIONS-2026-11-13.md` |
| `build_manifest.py` | Build a manifest of the dumped BezierPath functions for both games. | 5 docs, **current**: `LAYOUT-PLAN.md` |
| `check_stored_tangents.py` | Validate the Anno 117 tangent rule against the tangents Anno 1800 actually shipped. | 1 docs, historical only |
| `cooccur.py` | Find code where two struct displacements occur close together (a copy between fields). | 2 docs, historical only |
| `extract_shaders.py` | Extract every shipped shader source (`.fx` and `.fxh`) from both games. | 3 docs, **current**: `STORAGE-CLEANUP-2026-11-15.md` |
| `fxo_cbuffers.py` | Dump the constant-buffer layout of precompiled shaders (`.fxo`) — what the C# side must fill. | 1 docs, historical only |
| `iat_callsites.py` | Cross-reference IAT reference sites (from ptr_range.py) with the import inventory. | 1 docs, **current**: `ANNO117-JOLT-LIFECYCLE.md` |
| `identify_luau_helpers.py` | Identify the three binding-plumbing helpers by the strings and metatable keys they load. | 1 docs, historical only |
| `inspect_bndb_settings.py` | Read-only inspection of a Binary Ninja database's stored settings. | 1 docs, historical only |
| `modloader_sigs.py` | Apply the Anno 1800 mod loader's byte signatures (magicalcookie/anno1800-mod-loader, libs/anno-api/src/random_game_functions.cc) to our exe, … | 2 docs, **current**: `MODLOADER-SIGNATURES-2026-11-07.md` |
| `parse_fileio.py` | Turn the elevated wpr FileIO trace into the engine's actual file access order. | 4 docs, **current**: `PROJECT-AUDIT-TOOLS.md` |
| `ptr_range.py` | Find every code/data site whose encoded pointer falls inside a 64 KiB address RANGE. | 1 docs, **current**: `ANNO117-JOLT-LIFECYCLE.md` |
| `query_demo.py` | Example `ghidra.ps1 py-query` script: many queries, one program open. | 2 docs, **current**: `PROJECT-AUDIT-TOOLS.md` |
| `render_opcodes.py` | Dump every render-message opcode: its name (table 0x1451f0d10, one 8-byte char* per opcode) and its dispatcher case address (jump table 0x141c53648, … | 2 docs, **current**: `HANDOFF-NEXT-CHAT-2026-11-07.md` |
| `store_provenance.py` | Print the instructions leading up to a store site, with loads of a global marked. | 1 docs, **current**: `CORRECTIONS-2026-11-13.md` |
| `xref_literals.py` | Cross-reference a list of literals in ONE PyGhidra session. | 3 docs, **current**: `10-GHIDRA.md` |

## Subdirectories

- `re/` — 19 scripts plus its own `re/README.md`; a separate toolkit, not indexed here.
- `shipped/` — small C# probe projects with their own `shipped/README.md`; the `bin/` and `obj/`
  trees inside them are build output, not sources.
- `__pycache__/` — not tracked (`.gitignore` line 65); nothing to do.

## Before you add a script

1. Search this file for the job. Two agents independently wrote a `.pdata` lookup on 2026-11-24;
   the second one was thrown away.
2. If an existing script is close, extend it instead of adding a sibling.
3. Add your row here in the same change, with the purpose quoted from the script's header.
4. Probes that will never be rerun belong in a topic prefix (`scat_`, `bn_`) or in `re/`, not in a
   new top-level name.
