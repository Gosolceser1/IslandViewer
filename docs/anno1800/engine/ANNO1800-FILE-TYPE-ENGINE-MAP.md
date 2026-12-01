# Anno 1800 file types -> engine code map

Anno 1800 only (Anno1800.exe, Ghidra `ghproj_anim`). Built 2026-11-30 by Claude from the game data, not from guesses: every extension the install's 38 archives hold (`work/engine/inventory-1800.tsv`: 34 `dataN.rda` + 4 language `.rda`, indexed by `file.db`), searched in the exe's data sections in ASCII and UTF-16 (`tools/annore/ghidra_scripts/ext_refs.py`), each string's code references attributed to their `.pdata` function. Full rows: `ANNO1800-FILE-TYPE-ENGINE-MAP.tsv` (this folder) and `work/engine/rs/ext-refs-1800.tsv`.

## How to read it

- A function that names an extension is a **lead** (INFERRED role) until decoded: it may be a reader, a resolver, a path builder, a debug/tool path or a crash-report list.
- **Load-request functions** are the 41 callers of the engine's async resource request `sub_141f78490` (43 call sites, PROVEN in Binary Ninja view_3). Each is one resource type's resolver/loader; an extension named inside one of them is the strongest lead.
- No exe string for an extension does **not** mean the engine ignores it: most paths come from game data (asset XML, `.cfg`, island documents) and reach a generic resolver. Those need the data reference chain (next step).
- Short tokens (`.0`, `.1`, `.2`, `.3`, `.g`) match version numbers and format strings as well as files; they are listed, not filtered.

## 1. Every extension in the archives

| ext | files | exe strings | functions naming it | in a load-request function | sample string |
|---|---:|---:|---:|---|---|
| `.dds` | 160,543 | 21 | 15 | - | `data/graphics/effects/sky/daytimes/panorama_noon_diffuse.dds` |
| `.wem` | 70,997 | 1 | 1 | - | `%u.wem` |
| `.fxo` | 56,832 | 2 | 6 | - | `.fxo` |
| `.ctt` | 52,547 | 1 | 3 | `0x141dcfb40` | `.ctt` |
| `.tmc` | 26,339 | 1 | 3 | `0x141dde030` | `%ls%d/%d%s%d.tmc` |
| `.rdm` | 23,856 | 4 | 4 | - | `.rdm` |
| `.ifo` | 10,207 | 1 | 3 | - | `.ifo` |
| `.cfg` | 7,928 | 1044 | 12 | `0x141e59210` | `data/graphics/portraits/narrative/campaign_portrait_01/campaign_portra` |
| `.bfg` | 7,886 | 1 | 2 | `0x141e59210` | `.bfg` |
| `(none)` | 6,953 | 0 | 0 | - | - |
| `.brp` | 3,438 | 1 | 2 | `0x141e91ed0` | `.brp` |
| `.prp` | 3,419 | 4 | 9 | `0x141e91ed0` | `.prp` |
| `.py` | 2,193 | 3 | 0 | - | `Injected by bindings_debug.py` |
| `.pyc` | 2,151 | 0 | 0 | - | - |
| `.fc` | 2,018 | 4 | 5 | - | `.fc` |
| `.xml` | 1,994 | 30 | 22 | `0x141e55bb0`, `0x141e8ee40` | `.xml` |
| `.png` | 994 | 45 | 27 | - | `icon.png` |
| `.json` | 904 | 10 | 23 | - | `activations.json` |
| `.data` | 695 | 5 | 3 | - | `d.data` |
| `.rdp` | 307 | 0 | 0 | - | - |
| `.a7minfo` | 301 | 1 | 2 | `0x141188cf0` | `.a7minfo` |
| `.a7m` | 301 | 1 | 2 | `0x141188cf0` | `.a7m` |
| `.a7me` | 258 | 0 | 0 | - | - |
| `.txt` | 246 | 10 | 7 | - | `data/config/game/vanilla.txt` |
| `.dectest` | 143 | 0 | 0 | - | - |
| `.a7tinfo` | 93 | 1 | 0 | - | `s.a7tinfo` |
| `.a7te` | 93 | 0 | 0 | - | - |
| `.a7t` | 93 | 1 | 8 | `0x1411892f0` | `.a7t` |
| `.bk2` | 92 | 1 | 2 | - | `.bk2` |
| `.fx` | 89 | 74 | 39 | `0x141e7acc0`, `0x141e8ee40` | `.fx` |
| `.fxh` | 67 | 21 | 22 | - | `.fxh` |
| `.bnk` | 59 | 3 | 10 | - | `.bnk` |
| `.js` | 35 | 0 | 0 | - | - |
| `.lua` | 31 | 8 | 10 | - | `data/script/benchmark/benchmark.lua` |
| `.portraitcamleft` | 30 | 0 | 0 | - | - |
| `.ani` | 30 | 1 | 1 | - | `.ani` |
| `.portraitcamright` | 27 | 0 | 0 | - | - |
| `.portraitcam` | 26 | 0 | 0 | - | - |
| `.pem` | 25 | 1 | 0 | - | `/../cert.pem` |
| `.exe` | 21 | 18 | 12 | - | `.exe` |
| `.ttf` | 18 | 0 | 0 | - | - |
| `.css` | 18 | 0 | 0 | - | - |
| `.bin` | 17 | 5 | 5 | - | `/lang.lm.bin` |
| `.html` | 16 | 2 | 0 | - | `/index.html` |
| `.less` | 14 | 0 | 0 | - | - |
| `.gif` | 14 | 2 | 0 | - | `.gif` |
| `.checksum` | 14 | 1 | 1 | - | `.checksum` |
| `.pfx` | 12 | 3 | 2 | `0x141e85590` | `data/config/engine/posteffects/post/default_post_gui.pfx` |
| `.fxb` | 12 | 0 | 0 | - | - |
| `.md` | 9 | 0 | 0 | - | - |
| `.rst` | 8 | 0 | 0 | - | - |
| `.bik` | 8 | 1 | 2 | - | `.bik` |
| `.au` | 8 | 0 | 0 | - | - |
| `.0` | 6 | 104 | 32 | - | `.0` |
| `.zip` | 5 | 8 | 6 | - | `.zip` |
| `.wav` | 5 | 0 | 0 | - | - |
| `.ttc` | 5 | 0 | 0 | - | - |
| `.mem_bnk` | 5 | 0 | 0 | - | - |
| `.aiff` | 5 | 0 | 0 | - | - |
| `.pck` | 4 | 0 | 0 | - | - |
| `.def` | 4 | 0 | 0 | - | - |
| `.bat` | 4 | 2 | 2 | - | `.bat` |
| `.woff2` | 3 | 0 | 0 | - | - |
| `.woff` | 3 | 0 | 0 | - | - |
| `.svg` | 3 | 1 | 0 | - | `.svg` |
| `.map` | 3 | 0 | 0 | - | - |
| `.eot` | 3 | 0 | 0 | - | - |
| `.aifc` | 3 | 0 | 0 | - | - |
| `.whl` | 2 | 0 | 0 | - | - |
| `.vbs` | 2 | 0 | 0 | - | - |
| `.pickle` | 2 | 0 | 0 | - | - |
| `.ini` | 2 | 4 | 4 | - | `engine.ini` |
| `.gitignore` | 2 | 0 | 0 | - | - |
| `.eslintrc` | 2 | 0 | 0 | - | - |
| `.db` | 2 | 2 | 1 | - | `maindata/checksum.db` |
| `.dat` | 2 | 1 | 1 | - | `data/config/engine/imageinfos/imageinfos.dat` |
| `.csv` | 2 | 0 | 0 | - | - |
| `.yml` | 1 | 0 | 0 | - | - |
| `.xbm` | 1 | 0 | 0 | - | - |
| `.webp` | 1 | 0 | 0 | - | - |
| `.voc` | 1 | 0 | 0 | - | - |
| `.types` | 1 | 0 | 0 | - | - |
| `.tmpl` | 1 | 0 | 0 | - | - |
| `.tiff` | 1 | 0 | 0 | - | - |
| `.tar` | 1 | 0 | 0 | - | - |
| `.sp` | 1 | 0 | 0 | - | - |
| `.sndt` | 1 | 0 | 0 | - | - |
| `.sgi` | 1 | 0 | 0 | - | - |
| `.sample` | 1 | 0 | 0 | - | - |
| `.ras` | 1 | 0 | 0 | - | - |
| `.pyw` | 1 | 0 | 0 | - | - |
| `.pypredef` | 1 | 0 | 0 | - | - |
| `.ps1` | 1 | 0 | 0 | - | - |
| `.ppm` | 1 | 0 | 0 | - | - |
| `.portraitcamlef` | 1 | 0 | 0 | - | - |
| `.pgm` | 1 | 0 | 0 | - | - |
| `.pbm` | 1 | 0 | 0 | - | - |
| `.params` | 1 | 1 | 1 | - | `feat.params` |
| `.out` | 1 | 0 | 0 | - | - |
| `.jpg` | 1 | 6 | 3 | - | `icon.jpg` |
| `.ico` | 1 | 0 | 0 | - | - |
| `.icns` | 1 | 0 | 0 | - | - |
| `.hcom` | 1 | 0 | 0 | - | - |
| `.g` | 1 | 11 | 8 | - | `<%s.g%05d>` |
| `.fish` | 1 | 0 | 0 | - | - |
| `.exr` | 1 | 0 | 0 | - | - |
| `.dll` | 1 | 83 | 17 | - | `kernel32.dll` |
| `.dict` | 1 | 1 | 0 | - | `/lang.dict` |
| `.ctypes` | 1 | 0 | 0 | - | - |
| `.csh` | 1 | 0 | 0 | - | - |
| `.crl` | 1 | 1 | 0 | - | `d.crl` |
| `.bmp` | 1 | 1 | 2 | - | `.bmp` |
| `.aif` | 1 | 0 | 0 | - | - |
| `.a6cam` | 1 | 0 | 0 | - | - |
| `.8svx` | 1 | 0 | 0 | - | - |
| `.3` | 1 | 10 | 11 | - | `TLSv1.3` |
| `.2` | 1 | 13 | 8 | - | `TLSv1.2` |
| `.1` | 1 | 24 | 31 | - | `127.0.0.1` |

## 2. The 41 load-request functions (callers of `sub_141f78490`) and the extensions they name

| function | extensions named in it | status |
|---|---|---|
| `0x1408c39b0` | - (path comes from its caller / data) | NOT decoded |
| `0x140ca6220` | - (path comes from its caller / data) | NOT decoded |
| `0x141188cf0` | `.a7m`, `.a7minfo` | NOT decoded |
| `0x1411892f0` | `.a7t` | NOT decoded |
| `0x141c35170` | - (path comes from its caller / data) | quality index (decoded) |
| `0x141c5d760` | - (path comes from its caller / data) | NOT decoded |
| `0x141db5130` | - (path comes from its caller / data) | NOT decoded |
| `0x141db5c30` | - (path comes from its caller / data) | NOT decoded |
| `0x141dbeb20` | - (path comes from its caller / data) | NOT decoded |
| `0x141dcfb40` | `.ctt` | NOT decoded |
| `0x141dde030` | `.tmc` | NOT decoded |
| `0x141dece80` | - (path comes from its caller / data) | TMMU drain (decoded, ledger) |
| `0x141e51500` | - (path comes from its caller / data) | NOT decoded |
| `0x141e55bb0` | `.xml` | NOT decoded |
| `0x141e59210` | `.bfg`, `.cfg` | .cfg + .bfg resolver (decoded: EngineModelResolver) |
| `0x141e7acc0` | `.fx` | NOT decoded |
| `0x141e7e190` | - (path comes from its caller / data) | NOT decoded |
| `0x141e7ee70` | - (path comes from its caller / data) | NOT decoded |
| `0x141e7f6f0` | - (path comes from its caller / data) | NOT decoded |
| `0x141e7fa10` | - (path comes from its caller / data) | NOT decoded |
| `0x141e80440` | - (path comes from its caller / data) | NOT decoded |
| `0x141e84d10` | - (path comes from its caller / data) | NOT decoded |
| `0x141e85590` | `.pfx` | NOT decoded |
| `0x141e8ee40` | `.fx`, `.xml` | NOT decoded |
| `0x141e91ed0` | `.brp`, `.prp` | .prp + .brp resolver (decoded: EngineModelResolver) |
| `0x141e92a90` | - (path comes from its caller / data) | NOT decoded |
| `0x141e98f90` | - (path comes from its caller / data) | NOT decoded |
| `0x141ebc2b0` | - (path comes from its caller / data) | texture quality re-resolve (decoded) |
| `0x141ec0ee0` | - (path comes from its caller / data) | texture request (decoded: EngineTextureResolver) |
| `0x141ee47e0` | - (path comes from its caller / data) | NOT decoded |
| `0x141f312f0` | - (path comes from its caller / data) | NOT decoded |
| `0x141f78140` | - (path comes from its caller / data) | NOT decoded |
| `0x141fbefc0` | - (path comes from its caller / data) | NOT decoded |
| `0x14203b760` | - (path comes from its caller / data) | NOT decoded |
| `0x142046dc0` | - (path comes from its caller / data) | NOT decoded |
| `0x1420470c0` | - (path comes from its caller / data) | NOT decoded |
| `0x142048260` | - (path comes from its caller / data) | NOT decoded |
| `0x1421a1c6a` | - (path comes from its caller / data) | NOT decoded |
| `0x142533110` | - (path comes from its caller / data) | NOT decoded |
| `0x14277a430` | - (path comes from its caller / data) | NOT decoded |
| `0x14427ca20` | - (path comes from its caller / data) | NOT decoded |

## 3. Decode order (from this map)

1. The 35 load-request functions marked NOT decoded: decompile each, record the resource type it loads (its extension, name rule, companion requests, fallback), most-files first.
2. Extensions with many files but no load-request link (`.wem`, `.ctt`, `.tmc`, `.rdm`, `.fc`, `.rdp`, `.data`): follow their referencing functions to the loader.
3. Data reference chain: which shipped document names each file, read by which engine reader.
4. Callers of the archive open path, to catch files no string or document names.

