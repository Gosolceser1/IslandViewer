# New-chat brief — Anno 1800 PHX (Phoenix UI) reader decode

You are working in `C:\Users\vadim\Desktop\IslandEditor-Old` (Anno 1800 / Anno 117 engine-data
tooling). Read `AGENTS.md`, `docs/process/ENGINEERING-STANDARDS.md` and `docs/RULES.md` first — they
are binding: evidence before claims, a shipped file/shader line or an exe address + instruction for
every value, `NOT FOUND` stays `NOT FOUND`, never invent a plausible number.

## Your job in this chat

Continue the **exe-side decode of the PHX UI resource format** (Phoenix), and keep feeding proven
facts to the C# loader work. **Do not edit** `src/IslandEditor.Sequence/GameDocumentReader.cs`,
`GameLoader.cs`, `LoadCommand.cs`, `MaindataReader.cs` or the loader gates — Claude owns those.
Work in `tools/annore/`, `docs/anno1800/readers/`, and `%TEMP%` scratch dirs.

## Environment (already installed)

- Ghidra: `tools\Ghidra_12.3-DEV_2026-11-24` — official `NationalSecurityAgency/ghidra` master
  build, `application.version=12.3`, `release.name=DEV`, native `decompile.exe` rebuilt.
- PyGhidra 3.3.0 on Python 3.15.2: `%LOCALAPPDATA%\IslandEditor\ghidra-py315`. The wrapper resolves
  it itself; the PATH `python` shim on this machine is broken — do not rely on it.
- Wrapper: `tools\annore\ghidra.ps1` (`info`, `decomp`, `xref`, `refs`, `callers`, `vtable`,
  `dossier`, `disasm`, `const`, `searchbytes`, `emu`, `py-query`). Project `ghproj_anim` is
  `Anno1800.exe` imported **without** analysis; decompile on demand with `--create`.
- Build/install record: `tools\ANNO_GHIDRA_UPDATE.md`.

## Where the work stands

Read `docs/anno1800/readers/HANDOFF-PHX-READER-2026-11-24.md` first — it has the full evidence with
addresses. Summary:

**The corpus.** `data/ui/studio/generated/` holds 6,357 files: 6,102 GUID-named templates and 255
named scenes (177 `*scene`, 77 `*sceneconsole`, `titlescene_copy`). The first five bytes are
`PHX` + a two-letter kind (`PHXSC`, `PHXWI`, `PHXIM`, `PHXCP`, `PHXPA`, `PHXEF`, `PHXTS`, …). The
kind list is a `char[20][4]` pool at VA `0x1454b0230`; no code references it.

**Proven header skeleton.** `0x00` tag; `0x05..0x07` kind-specific; `0x08..0x0f` constant
`09 01 ce f4 b1 ba f0 1c`; `0x10` per-file byte (count/size, unproven); `0x11..0x14` **class id**
(little-endian u32); `0x15..0x25` per-class block; `0x26` `crc32("Object")` = `AF01AEDA`; `0x50`
`crc32("Asset")` = `C36E7558`; own GUID at `0x86`.

**Proven string record.** `<u32 crc32(text)><u8 length><u8 0x01><text>`; the CRC re-verifies against
the text. Value strings (e.g. the image path in a `PHXIM`) use the same `<len><0x01><bytes>` tail
without the CRC prefix. Extractor: `tools/annore/phx_strings.py` — **named-only by default** because
`crc32("") == 0` makes empty names unverifiable (Claude's 22-sample check: 233 named records matched,
341 empty candidates did not).

**Proven template references.** `<u8 X><u8 0x01><u32 id><guid 16 bytes, little-endian fields>`, where
the GUID is byte-identical to the template file name and `id` is the referenced class. Validated on
105 references in 10 scenes here, and by Claude on 214 references in 22 files (including 17 `PHXWI`
and one `PHXTS` — so references are not scene-only). `X` takes ~20 values, meaning unknown.

**Proven class ids at `0x11`** (decode with `struct.unpack_from("<I", data, 0x11)`):
`0x84F12F7B` PHXCP, `0xDA06BD6E` PHXWI, `0x6AF47F78` PHXPA, `0x232CEC0D` PHXIM, `0xC0F0995C` PHXEF.
`PHXTS` is the exception: `0x11` = `0xAFAD631B`, while the referenced id `0xC697C96C` sits at `0x65`.
The ids are not CRC32/FNV-1a of any of 1.26 M exe strings, nor of in-file names — treat them as
opaque type ids.

**Loader chain (proven).** UTF-16 path templates `data/ui/studio/generated/{}` VA `0x1454cfbf8`,
`…{}scene` `0x1454cfcb0`, `…{}sceneconsole` `0x1454cfc60`, `images/{}`, `videos/{}`;
`FUN_1442356a0` formats the path; `FUN_1442350f0` (vtable `0x1454ca1a0` slot `[18]`) opens the
stream via `FUN_1400757a0`; `halo::CSceneLoader::LoadSceneInternal` (`SceneLoader.cpp`, log strings
`0x1454c4da0` / `0x1454c4cc8`) drives the scene load.

## Still open (the hard part)

The **numeric/structural record grammar** (property values) and the parser function. Routes already
tested and ruled out — do not repeat:

- `refs` on the kind pool `0x1454b0230`, `"WidgetTemplate"` `0x1454b0280`, GUID formatter
  `0x14549f118` → 0 references outside `.pdata`.
- `callers` of the template loader `0x1442350f0` → empty (only the vtable slot `0x1454ca230`).
- `callers` of the registry insert `0x144296f00` → static registrars only (`0x14410ea70`,
  `0x1440d49c0`).
- `callers` of the CRC32 `0x1442bffd0` → none direct (called through a pointer).
- Property-name CRCs as immediates in code → 0 hits.
- 8-byte and 4-byte indexed jump/call tables (`FF 24/14 *`) → 0 dispatchers.
- `phoenix::String/Vector2/Color` type descriptors → their function pointers are databinding
  accessors (`FUN_142969d70` etc.), not wire codecs.
- `FUN_140099f60` = float/vector reader; `FUN_14009da60` = `FileDb_ReadStringField`.

## Next steps, in order

1. **Route B — the reader descriptor.** In the scene loader `FUN_14422a0d0`, `FUN_14006bd90` copies
   `param_2[7]` (the reader object) into the load job at `+0x38`; `FUN_1400750c0` then calls
   `(**(code**)(*reader + 0x10))(reader, stream, …)`. Resolve the stack descriptor built before
   `FUN_14006bd90` and follow `+0x38` to the reader class — its `vtable+0x10` is the PHX parser.
2. **PHXTS anomaly.** Map `0x15..0x25` across kinds: it may hold two ids (template class vs asset
   class), which would explain why `PHXTS` carries the referenced id at `0x65`.
3. **Fallback.** Extend the empirical decoder (string layer + references already proven) and validate
   structurally over all shipped PHX files before any C# implementation.

## Files to read

- `docs/anno1800/readers/HANDOFF-PHX-READER-2026-11-24.md` — the PHX evidence, status and ruled-out list.
- `docs/anno1800/readers/ENGINE-IMPLICIT-LOADS-2026-11-24.md` — `_gamedata/`, `gamemapimage`, `.tmc`
  templates, the requester/releaser correction (`FUN_141dde030` requests, `FUN_141ddc8f0` releases)
  and the whole-level rule `(int)(NodeSize·2^L·UnitScale + 0.5) ≥ 128`.
- `docs/anno1800/readers/ENGINE-REFERENCE-FIELDS-2026-11-24.md` — which fields are file references
  (`*FileName`, `cPropDiffuseTex`/`cModelDiffTex` with their `*_ENABLED` gates; `guid` is
  schema+size int32, not exe-proven).
- `docs/anno1800/readers/ANNO1800-MAINDATA-MAP-2026-11-24.md` — Level 7 is the loader's current state.
- `tools/annore/phx_strings.py` — the validated string extractor.
