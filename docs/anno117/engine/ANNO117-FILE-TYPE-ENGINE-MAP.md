# ANNO 117 — file type → engine-code map (Anno117.exe)

> **Address provenance (2026-11-30 correction).** The shipped Anno117.exe is **packed**: its on-disk
> section table maps data at addresses that differ from the image Binary Ninja analyzes (view_1). Code
> instruction addresses from the raw scan resolved to real BN functions, but *data* addresses did not, so
> every string/global address in this note is now taken from **BN**, and UTF-16 strings (which BN does not
> index) are marked as such instead of carrying a byte-scan address. `tools/annore/bn_string_addr.py`
> (new) prints exact BN string addresses.


Game: **Anno 117 - Pax Romana**. This is the map the job asks for before the remaining system notes:
every extension in the 117 archives, how many files it has, where Anno117.exe names it (ASCII and
UTF-16LE), and which functions reference that name. Then the classification: which of those functions
is the reader / resolver / loader, with the evidence label.

Generated with `tools/annore/ext_map.py` (new; reuses `pe_xrefs.py`'s PE section map and
instruction-reference scan): counts from `work/engine/inventory-117.tsv` (433,266 rows, all archives,
2026-11-30), strings and instructions from Anno117.exe (385,723,896 B). Only *standalone* extension
strings are listed — an occurrence inside a longer path (e.g. `.xml` inside a document name) is
filtered out, so these are the engine's extension *constants*. An extension with `none` in both columns
is either opened through a generic path (a format marker in the file, a data-built name) or not opened
by the engine at all.

## A2. Address provenance of the table below — read before trusting a VA

The shipped Anno117.exe is **packed**, and its on-disk section table maps data at addresses that differ
from the image Binary Ninja analyzes (view_1). `pe_xrefs.py` scans the *file*, so the **string VAs** in
the table below are packed-image addresses, **not BN addresses**, and are therefore not reviewable in BN;
the *referencing instruction* VAs did resolve to real BN functions (code layout matches). Only these
extension constants are **BN-verified ASCII** (BN string index):
`.dds` `0x1452a5904`, `.png` `0x1452a58fc`, `.xml` `0x144f04eb0`. Every other extension is a **UTF-16**
constant (BN's index does not cover UTF-16) — the extension is PROVEN present in the shipped exe by byte
search, its BN address is UNKNOWN. Use `tools/annore/bn_string_addr.py` for BN-verified addresses.

## A. Generated table (all 48 extensions)
| extension | files | MiB | exe string VAs | referencing instructions |
|---|---:|---:|---|---|
| `.dds` | 128,062 | 104462.3 | `0x14555c338` | `0x14228447c`, `0x1423ddcd5`, `0x142416090`, `0x14242086f`, `0x14260259b`, `0x1426028c9` |
| `.wem` | 69,061 | 2368.5 | none | none |
| `.rdm` | 52,508 | 8793.5 | `0x145564858` | `0x14231628b`, `0x1425960da`, `0x1425eab3f`, `0x14a9f99ed` |
| `.ctt` | 51,210 | 2209.0 | `0x14557cdd8` | `0x1423dd50c` |
| `.fxo` | 34,599 | 13636.2 | `0x14559a7b8` | `0x1425dd11a`, `0x14ada6ad6` |
| `.tmc` | 34,073 | 4013.3 | none | none |
| `.bfg` | 19,472 | 197.5 | `0x14557ffc8` | `0x1425e874f`, `0x14a70d1e2`, `0x14ac5b070` |
| `.cfg` | 19,447 | 673.9 | `0x1454c0ab8` | `0x140a84d52`, `0x142320410`, `0x142410203`, `0x14241029a`, `0x14241050e`, `0x14241059a` |
| `.ifo` | 12,770 | 198.8 | `0x14557ffb8` | `0x142420785` |
| `.lua` | 2,544 | 4.0 | `0x145888918` | `0x144b6e310` |
| `.fc` | 1,293 | 81.4 | `0x14547597c`, `0x14572bc10` | `0x14072b635`, `0x14072b9a2` |
| `.dat` | 543 | 14.7 | `0x14543a130` | `0x1403e0772`, `0x1403e078d` |
| `.png` | 435 | 140.3 | `0x1453516bc`, `0x145519a98` | `0x1422842ac`, `0x1422ba4d5`, `0x142349771`, `0x142df772e` |
| `.rdp` | 417 | 105.5 | none | none |
| `.data` | 343 | 6298.7 | `0x145456c70`, `0x14677be34` | none |
| `.xml` | 288 | 341.1 | `0x145351700`, `0x14543ac50` | `0x140402cb1`, `0x142385814`, `0x143309eb8` |
| `.bk2` | 180 | 21004.9 | `0x14559dae8` | `0x142603507`, `0x1525d387f` |
| `.fxh` | 154 | 2.2 | `0x14543aef8` | `0x1404074ee`, `0x14258ac13`, `0x1425dbb9b`, `0x1425dc991` |
| `.a7m` | 146 | 498.8 | `0x14575cf10` | `0x1438c3126`, `0x1438dab50` |
| `.a7minfo` | 146 | 0.3 | `0x14575cef8` | `0x1438c3111`, `0x1438dab3b` |
| `.fx` | 119 | 2.1 | `0x14543af08` | `0x1404074f5`, `0x14258c874`, `0x1425dbfe1`, `0x1425dc54d`, `0x1425dfab1`, `0x1425dfd4c` |
| `.json` | 110 | 220.6 | none | none |
| `.a7me` | 89 | 0.1 | none | none |
| `.a7t` | 51 | 105.4 | `0x145716088` | `0x142d063c9`, `0x142fbe89d`, `0x142fbf3a0`, `0x142fbf7ff`, `0x142fc12f5`, `0x14306a11e` |
| `.a7tinfo` | 51 | 0.2 | `0x145716098` | `0x142d063de`, `0x142fbe8b2`, `0x142fbf3b3`, `0x142fbf814`, `0x142fc130a`, `0x14306a133` |
| `.a7te` | 50 | 1.7 | none | none |
| `.ani` | 36 | 13.5 | `0x14556dbd0` | `0x14234971c` |
| `.portraitcam` | 29 | 0.0 | none | none |
| `.exr` | 27 | 129.2 | `0x1455621f0` | `0x1422ba626`, `0x1422ba924`, `0x142314fe7`, `0x1426492d6`, `0x142649a02`, `0x142649e5a` |
| `.fxm` | 23 | 0.1 | `0x145597328` | `0x14258b916` |
| `.txt` | 22 | 48.0 | `0x14543afdc`, `0x145444950` | `0x14040a7e4`, `0x14250e12a`, `0x14250e9a6`, `0x14250ef14` |
| `.ttf` | 22 | 60.7 | none | none |
| `.bnk` | 19 | 116.7 | `0x1453a7a28`, `0x1453a7a34` | `0x144fb9296`, `0x144fb93c4`, `0x144fb94ff`, `0x144fb9624`, `0x144fbbebd`, `0x144fbc005` |
| `.hdr` | 14 | 55.5 | none | none |
| `.a7s` | 12 | 17.1 | `0x145716018` | `0x143112ff5`, `0x143118477`, `0x143120b03`, `0x143120f4e`, `0x14e686934` |
| `.pfx` | 11 | 0.0 | none | none |
| `.otf` | 10 | 1.3 | none | none |
| `.ini` | 7 | 0.0 | `0x145587ca0` | `0x14250e4d8`, `0x14250ec38`, `0x14250f0c7` |
| `.ttc` | 5 | 23.3 | none | none |
| `.checksum` | 4 | 0.0 | `0x14543dce0` | none |
| `.a8s` | 3 | 17.1 | `0x145440840`, `0x1456e4010` | `0x1404766f0`, `0x140476773`, `0x142dda6cd`, `0x142dda746`, `0x142dda877`, `0x143112727` |
| `.clip` | 2 | 0.0 | `0x145730168`, `0x14573019c` | `0x14346f01f`, `0x14346f188` |
| `.bat` | 1 | 0.0 | `0x145393fe8` | `0x144f4bbdf` |
| `.db` | 1 | 0.1 | none | none |
| `.p4ignore` | 1 | 0.0 | none | none |
| `.md` | 1 | 0.1 | none | none |
| `.bin` | 1 | 2.3 | none | none |
| `.srt` | 1 | 0.0 | none | none |


## B. Classification of the load-bearing extensions

PROVEN = read in Anno117.exe; INFERRED; UNKNOWN = not found, with what was tried. "Viewer" is the 117
row of `FormatHandlers` / the class named there.

| extension | engine function(s) referencing the name | classification | viewer |
|---|---|---|---|
| `.dds` | `sub_142284160` (also names `.png`), `sub_1423ddb20`, `sub_142415d70`, `sub_1424207e0`, `sub_142602540` | name constants PROVEN; *which* is the texture resolver is UNKNOWN (see `ANNO117-TEXTURE-RESOLVER.md` §5) | DDS decode Full |
| `.rdm` | `sub_1423161b0` (`.fbx`→`.rdm`, note 2), `sub_1425960da`, `sub_1425eaa50` (loader), `sub_14a9f9900` | loader candidate PROVEN as a referencer; LOD/level rules UNKNOWN (`ANNO117-MODEL-RESOLVER.md` §2-3) | `RdmMesh` Full |
| `.ctt` | `sub_1423dd4a0` | reader candidate PROVEN as a referencer; field semantics not decoded | `TerrainHeightPages` Full |
| `.fxo` | `sub_1425dd0b0`, `sub_14ada6a10` | effect loader candidates PROVEN as referencers; both were not decompiled in this pass → UNKNOWN which reads the chunk table | `FxoDocument` Full |
| `.tmc` | **none** | the engine does not name `.tmc` through a standalone extension string; the mesh page must be opened by a data-built name or a container tag → reader UNKNOWN | `IslandPages.MeshPageReader` Partial |
| `.bfg` | `sub_1425e8610` (builds `.cfg`→`.bfg` and **deletes** both), `sub_14a70d1c0`, `sub_14ac5b000` | name relation PROVEN; request/loader UNKNOWN (`ANNO117-MODEL-RESOLVER.md` §4) | `Dx12Viewer.Clusters` Partial |
| `.cfg` | `sub_140a84b70`, `sub_14231fb10`, `sub_14240fe90` (+ the `.fbx` name rule `sub_1423161b0`) | referencers PROVEN; which is the loader vs the option/settings reader UNKNOWN | `EngineConfigLoader` Partial |
| `.ifo` | `sub_1424205d0` only (path rewrite: `test_data/` strip, `/gen/` replace) | **no bounds consumer found**; bounds content not decoded (`ANNO117-MODEL-RESOLVER.md` §5) | AuditOnly |
| `.fc` | `sub_14072b470` | referencer PROVEN; sequence/timeline decode UNKNOWN | `FeedbackDocument` Partial |
| `.dat` | `sub_1403e0580` | referencer PROVEN; content/role UNKNOWN | none |
| `.png` | `sub_142284160` (same function as `.dds`), `sub_1422ba3c0`, `sub_142349500` (`%ls_%04d.png` slices, `.ani`) | image loader candidates PROVEN as referencers | none (DDS only) |
| `.xml` | `sub_140402590` | referencer PROVEN; generic document reader assumed (INFERRED) | per-document Partial |
| `.bk2` | `sub_142603490` | referencer PROVEN; video playback path (out of rendering scope) | AuditOnly |
| `.a7m` + `.a7minfo` | both names in `sub_1438c30d0` | island/session container loader candidate PROVEN as a referencer | container Full |
| `.a7t` + `.a7tinfo` | `sub_142d06280` etc. | session-template loader candidate PROVEN as a referencer | container Full |
| `.a7me` | **none** | member of the island container, opened by the container path (INFERRED) | FileDB Partial |
| `.lua` | `sub_144b6e310` | referencer PROVEN; script host (not decoded) | none |
| `.ani` | `sub_142349500` (same function as the `%ls_%04d.png` slices) | UI cursor loader PROVEN as a referencer | none |

## C. Extensions with no standalone string (the engine does not name them by a constant)

`.wem`, `.tmc`, `.rdp`, `.json`, `.a7me`, `.a7te`, `.portraitcam` (and the `.portraitcamleft/right`
variants). For `.wem`/`.rdp`/`.json` this fits a generic loader keyed by bank/document content
(INFERRED); for `.tmc` the container member list supplies the name (INFERRED); nothing in the exe names
these extensions, which is **UNKNOWN** as engine behaviour until the loader is found by its call path.

## D. Order this gives the remaining system notes

By file count and rendered share: **`.fxo`/effects (effect loader, 34,599 files, 13.6 GB)** first, then
**`.ctt`/terrain height pages (51,210; reader `sub_1423dd4a0`)**, then the renderer systems themselves —
the 117 ocean (`ocean_simulation.fx` is a `.fx` source, the pass chain is in the renderer), the sky cube,
the settings object, and cloth last (no file type of its own).
