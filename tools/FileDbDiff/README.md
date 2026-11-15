# FileDbDiff

Read-only inspector for Anno 1800 `maindata\file.db` (FileDB v3) and diff against
the editor's RDA 2.2 index (`RdaFileSystem.Merge`).

The script opens every game file with `rb` / `mmap.ACCESS_READ`. It never writes
to the game folder or anywhere else; output goes to stdout.

## Usage

No install path is required: the scripts resolve the install from `ANNO1800_DIR`, then the two
standard Steam roots, then fail with the list of paths they tried (`gameroot.py`). Pass `--game`
or `--maindata` (`--file` for the two probes) only to override that.

```powershell
python tools\FileDbDiff\file_db_diff.py
python tools\FileDbDiff\file_db_diff.py --game "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800"
python tools\FileDbDiff\file_db_diff.py --json > filedb-report.json
python tools\FileDbDiff\file_db_diff.py --path "data/config/export/main/asset/assets.xml"
python tools\FileDbDiff\file_db_diff.py --verify "data/config/engine/ambientsettings/local/3rd_party_jailer.xml"

python tools\FileDbDiff\filedb_layout_probe.py --list-ids
python tools\FileDbDiff\filedb_path_lookup.py data/config/export/main/asset/assets.xml
python tools\FileDbDiff\filedb_path_lookup.py --grep assets.xml
python tools\FileDbDiff\filedb_path_lookup.py --list-archives
```

- `filedb_layout_probe.py` — proves the container: version, footer offsets, node
  count, dictionary contents, and that the content section ends exactly at the
  tag section.
- `filedb_path_lookup.py` — resolves one virtual path to its owning archive,
  position and sizes; `--grep` lists every `FileName` containing a substring;
  `--list-archives` prints `ArchiveFiles` in mount order.

Options:

- `--maindata` — point directly at `maindata` (takes precedence over `--game`).
- `--data-archives N` — truncate the `dataN.rda` set to the first N. Default: every `dataN.rda`
  that file.db's own `ArchiveFiles` list names, in index order (34 on the current install).
- `--all-archives` — also merge the locale archives listed by `file.db`
  (`de_de0`, `en_us0`, `fr_fr0`, `ru_ru0`).
- `--subtree PATH` — subtree report (default `data/config/engine/ambientsettings/local`).
- `--limit N` — number of sample paths per diff category (default 20).
- `--path PATH` — print the file.db record and merged RDA entry for a path.
- `--verify PATH` — extract the path from its owning RDA and print SHA-256/head.
- `--json` — machine-readable report.

## What it proves

- Footer: FileDB v3 (`08 00 00 00 FD FF FF FF` at EOF-8).
- Tag/attribute dictionaries and record loop: every record is
  `u32 payloadSize, u32 tagId`, attribute payloads padded to 8 bytes.
- All 1,048,916 file records rebuild their `FileName` attribute exactly
  (`path_name_mismatches == 0`).
- Live entries (`Flags & 8 == 0`) reproduce "archive order, last wins":
  owner-diff is 0 for all 441,372 flat RDA entries.
- `Flags & 8` records (606,849) are tombstones; they match the last deleted RDA
  occurrence exactly.
- The only live paths not present in the flat RDA index are:
  - 695 nested container entries (`*.a7m|gamedata.data`, `*.a7m|rd3d.data`, ...),
  - 70,852 locale sound files in the four locale archives.

Exit code is `2` if the data-archive live comparison has extra/owner
differences; otherwise `0`.
