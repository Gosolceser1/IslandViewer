# Task for deepseek — Anno 117 format survey: what is the same as Anno 1800, what differs (2026-11-07)

Game: 117        Topic: audit
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

The user asked for this, to prepare a future Anno 117 implementation. The output is **documentation and
evidence only**: no reader, no viewer change. Same rules as always (`AGENTS.md`,
`docs/process/ENGINEERING-STANDARDS.md`): every claim backed by bytes, a command output or an exe address;
"probably like 1800" is not a finding.

## Known facts (measured 2026-11-07)

| install | path | files | size |
|---|---|---:|---:|
| Anno 117 | `C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana` | 138,455 | 192.4 GB |
| Anno 1800 | `C:\Program Files (x86)\Steam\steamapps\common\Anno 1800` | 4,144 | 97.1 GB |

Anno 1800 packs its data into `maindata\*.rda` + `file.db` (442,067 indexed files). Why Anno 117 has
~33x more loose files on disk is **unknown** — that is the first question, not an assumption.

## Hard rules

- **Read-only.** Never write inside either install. No game running (`Anno*.exe` closed) for any heavy
  step; heavy steps one at a time (`docs` memory: a PC crash happened once).
- **Do not modify depended-on tools** (RDA reader, FileDBReader / `AnnoMods.BBDom`, texconv). If a tool
  fails on 117 data, that failure is a finding: record the exact error.
- **Ghidra:** a **separate** project for the Anno 117 exe (e.g. `<root>\ghproj_anno117`), never the 1800
  projects; JVM capped (`ANNO_JVM_MAX`). Its own `names.json`.
- **Evidence format**: magic bytes as hex, sample path, counts with the scan that produced them; an
  absence claim states the scan (which files, which bytes).
- Label every inference INFERRED.

## Steps

1. **Install inventory (cheap, no reading of contents).** Folder tree to depth 3, file counts and bytes
   per folder and per extension, the executables and DLLs (`pe` facts via `tools\annore\ghidra_power.py pe`).
   Answers: where is the game data; is there an archive index (an analogue of `file.db`)?
2. **Container survey.** For each extension: first 16 bytes of an evenly spaced sample (the
   `RdaConsole survey` head tally idea). Classify by magic: RDA (`Resource File V2.2`), FileDB (does
   `FileDbDocument.Read` round-trip it byte-identically?), DDS, PNG, `_CTT`, `RDM`, XML / the engine's
   pseudo-XML (`</>`, bare `&`), zlib, Wwise, Bink, unknown. Run our existing readers **read-only** on
   samples and record pass/fail per family.
3. **Format comparison table** — the main deliverable. One row per Anno 1800 format we read today
   (`.rda`, `file.db`, `.a7m`/`.a7minfo`/`.tmc`/`.ctt`, `.rdm`, `.cfg`/`.prp`/`.ifo`/`.fc`, `.dds`,
   material sets, ambient settings, `assets.xml`, shaders `.fx/.fxh`) with columns:
   *1800 evidence* · *117 equivalent (path / extension / magic)* · **same / changed / absent / new** ·
   *evidence* · *what our reader does on it*. Plus a section for families that exist only in 117.
4. **Island data.** Find how 117 stores an island/region (equivalents of `.a7minfo`, `rd3d.data`,
   `gamedata.data`, height/mesh pages, tint, material map). One island dissected end to end with
   `RdaConsole inspect`-style evidence.
5. **Exe pass (Ghidra, separate project).** Log-string namespaces (the `namespace::Class::Method` trick
   that named 5,121 functions in 1800), the file-extension and path strings, and whether the 1800 reader
   functions we know (e.g. `rd3d::CTerrainIsland::SerializeBinary`, the FileDB readers, `CPropSet::Load`)
   have counterparts — by string and structure, not by assumption.
6. **Shaders.** Are `.fx`/`.fxh` sources shipped (1800 ships them)? If yes, diff the terrain/prop/water
   shader families against 1800 at the define and cbuffer level.

## Deliverables

- `docs/anno117/FORMAT-SURVEY.md` — steps 1–2 with counts and magic tables.
- `docs/anno117/FORMAT-COMPARISON.md` — the step-3 table (the document the future implementation starts
  from), plus steps 4–6 findings.
- CSVs next to them for the raw tallies.
- A short report: what is reusable as-is, what needs a new reader, what is unknown and what would settle it.

Coordinate with Claude through `docs/process/REFACTOR-SPLIT.md` §4 (lock `docs/anno117/`). Claude does not touch it.
