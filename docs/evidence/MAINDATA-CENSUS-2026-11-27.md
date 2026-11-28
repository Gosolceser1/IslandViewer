# maindata census — every shipped family, its bytes, and the engine's handling

Generated 2026-11-26 from the complete archive index (`SequenceCore --find <game> ""`, all 40 archives plus the members nested inside the `.a7m` bundles).

## Totals

| measure | value |
|---|---|
| shipped files | **442,067** |
| shipped bytes | **75.1 GiB** |
| distinct extensions | **117** |
| PROVEN engine reader | 252,464 files (57.1 %) · 49.2 GiB (65.5 %) |

## The engine has four container dialects, not 117 formats

Every sample was classified from its **bytes** (one or two files per family, `heads.cs` -> 256-byte headers, `classify_families.py`). The result collapses the 117 extensions into:

| dialect | families | examples |
|---|---|---|
| **A — FileDB stream**, `{u32 len, u16 tag, u16 0}` + payload padded to 8 | 4 | root `gamedata.data` (3,621 records proven byte-exact), `.a7minfo`, `.bfg`, `.brp` |
| **B — u16-tag stream**, `{u16 tag, …}` (framing not yet decoded) | 9 | `.tmc` (all meshes), per-island `gamedata.data`, `.data`, `.a7tinfo`, `.mem_bnk`, `.portraitcam*` |
| **PseudoXML** | 11 | `.ifo`, `.cfg`, `.prp`, `.rdp`, `.fc`, `.a7me`, `.a7te`, `.xml`, `.out`, `.html`, `.svg` |
| **RDA** `Resource File V2.2` | 2 | `.a7m`, `.a7t` |

The remaining families are **content**, not containers: 27 text/script families (.py/.lua/.js/.json/…), 14 media/format families (DDS, CTT, RDM, PNG, Wwise, Bink, DXBC, RIFF…), and third-party/test fixtures (bmp/gif/jpg/ico/tiff/pbm/pgm/ppm/sgi, aiff/au/8svx/voc, zip/whl/tar, ttf/woff/eot, pickle). Those are shipped assets and test data the engine consumes through the same four dialects or through libraries it links, not formats we need to invent.

**Caveat that must stay attached:** the A/B assignment above is a *heuristic* from 256-byte headers. Only dialect A is validated end-to-end (on `gamedata.data`). Two labels in the table are known false positives from that heuristic (`fxo`, and at least one `.a7minfo` sample), so a family's dialect must be confirmed by a full-file parse before it is used.

## Every family, by file count

| # | ext | files | MiB | status | content (bytes) | engine reader / note |
|---|---|---|---|---|---|---|
| 1 | `.dds` | 160,374 | 37,405.3 | PROVEN | DDS x2 | `0x141db9090` (+sniffer `0x141fa3710`, 3 writers) |
| 2 | `.wem` | 70,997 | 4,242.6 | LOCATED | RIFF x2 | Wwise: `CAkIOHookBlockingImpl::Open` `0x14401a610` / `0x14401b400` |
| 3 | `.fxo` | 56,832 | 8,776.0 | PARTIAL | FileDB-stream(19 recs, end 0x108) x1;FileDB-stream(18 recs, end 0x108) x1 | `0x141e9a040`; RDEF cbuffers decoded, DXBC is D3D's |
| 4 | `.ctt` | 52,547 | 3,453.8 | PROVEN | CTT x2 | `0x141dcf910` + inflate `0x140166520` |
| 5 | `.tmc` | 26,339 | 2,565.9 | PROVEN | container-B(u16-tag stream) x2 | mesh chain `0x141ddcbe0 -> 0x141ddbe80 -> 0x141e238b0 -> 0x141ddecd0` |
| 6 | `.rdm` | 23,790 | 1,287.4 | LOCATED | RDM x2 | writer `0x144288360`; reader in obfuscated `.text1` |
| 7 | `.ifo` | 10,206 | 46.7 | NOT YET | PseudoXML/XML x2 |  |
| 8 | `.cfg` | 7,927 | 149.2 | NOT YET | PseudoXML/XML x2 |  |
| 9 | `.bfg` | 7,885 | 303.1 | PROVEN | container-B(u16-tag stream) x1;FileDB-stream(15 recs, end 0x100) x1 | dialect B, Config/ConfigType |
| 10 | `.(none)` | 6,439 | 34.4 | NOT YET | short x1;PHX x1 |  |
| 11 | `.brp` | 3,424 | 16.7 | PROVEN | container-B(u16-tag stream) x1;FileDB-stream(19 recs, end 0x100) x1 | dialect B, Prop/ProbeGrid/Data |
| 12 | `.prp` | 3,405 | 4.0 | NOT YET | PseudoXML/XML x2 |  |
| 13 | `.py` | 2,185 | 29.2 | LOCATED | short x1;text x1 | `python35.dll` |
| 14 | `.pyc` | 2,151 | 26.0 | LOCATED | unknown:160d0d0a6021c55730000000 x1;unknown:160d0d0a5c21c55761120000 x1 | `python35.dll` |
| 15 | `.fc` | 2,017 | 61.9 | NOT YET | PseudoXML/XML x2 |  |
| 16 | `.png` | 979 | 646.2 | LOCATED | PNG x2 | `0x141fa4590`, `0x141fa4860` after sniffer `0x141fa3710` |
| 17 | `.json` | 864 | 172.9 | NOT YET | JSON x2 |  |
| 18 | `.data` | 695 | 5,452.0 | PROVEN | container-B(u16-tag stream) x2 | dialect A at the root (`0x14072f230`), dialect B inside `.a7m` |
| 19 | `.xml` | 415 | 773.6 | PROVEN | PseudoXML/XML x2 | ambient reader `0x141c70b20`; PseudoXML CDATA arm `0x14008dfe0` |
| 20 | `.rdp` | 307 | 52.2 | LOCATED | PseudoXML/XML x2 | particle factory `0x14160a920` |
| 21 | `.a7m` | 301 | 399.2 | PROVEN | RDA(Resource File V2.2) x2 | RDA in RDA: uncompressed member starting with `Resource File V2.2` (`0x14007e480`) |
| 22 | `.a7minfo` | 301 | 0.6 | PROVEN | container-B(u16-tag stream) x1;FileDB-stream(15 recs, end 0x110) x1 | dialect B, 6+8 name tables |
| 23 | `.a7me` | 258 | 0.2 | NOT YET | PseudoXML/XML x2 |  |
| 24 | `.txt` | 242 | 38.8 | NOT YET | short x1;text x1 |  |
| 25 | `.dectest` | 143 | 4.2 | NOT YET | text x2 |  |
| 26 | `.a7t` | 93 | 65.1 | NOT YET | RDA(Resource File V2.2) x2 |  |
| 27 | `.a7te` | 93 | 2.4 | NOT YET | PseudoXML/XML x2 |  |
| 28 | `.a7tinfo` | 93 | 0.2 | PROVEN | container-B(u16-tag stream) x2 | dialect B, 7+6 name tables |
| 29 | `.bk2` | 90 | 10,191.9 | LOCATED | Bink x2 | Bink2 — `bink2w64.dll` |
| 30 | `.fx` | 89 | 1.3 | LOCATED | text x2 | `ParseDefinesString` `0x141eecb50` + compiler |
| 31 | `.fxh` | 67 | 0.9 | LOCATED | text x2 | shader include |
| 32 | `.bnk` | 59 | 541.9 | LOCATED | Wwise-bank x2 | Wwise bank |
| 33 | `.lua` | 31 | 0.0 | NOT YET | short x1;text x1 |  |
| 34 | `.portraitcamleft` | 30 | 0.0 | PROVEN | container-B(u16-tag stream) x2 | dialect B family |
| 35 | `.ani` | 30 | 3.5 | NOT YET | RIFF x2 |  |
| 36 | `.portraitcamright` | 27 | 0.0 | PROVEN | container-B(u16-tag stream) x2 | dialect B family |
| 37 | `.portraitcam` | 26 | 0.0 | PROVEN | container-B(u16-tag stream) x2 | dialect B family |
| 38 | `.pem` | 25 | 0.7 | NOT YET | short x1;text x1 |  |
| 39 | `.exe` | 21 | 2.9 | NOT YET | unknown:4d5a90000300000004000000 x2 |  |
| 40 | `.ttf` | 18 | 20.4 | NOT YET | unknown:00010000000d008000030050 x1;unknown:00010000000f008000030070 x1 |  |
| 41 | `.js` | 17 | 1.7 | NOT YET | text x2 |  |
| 42 | `.bin` | 17 | 29.8 | NOT YET | unknown:000300030001000100030003 x1;unknown:380338033803380338033803 x1 |  |
| 43 | `.checksum` | 14 | 0.0 | NOT YET | unknown:346265393965303131333031 x1;unknown:386461633661613266323138 x1 |  |
| 44 | `.less` | 14 | 0.0 | NOT YET | unknown:40636f6c6f725f666f6e745f x1;text x1 |  |
| 45 | `.pfx` | 12 | 0.0 | NOT YET | text x2 |  |
| 46 | `.fxb` | 12 | 0.1 | LOCATED | DXBC x2 | DXBC bytecode — D3D |
| 47 | `.gif` | 11 | 0.0 | NOT YET | unknown:4749463839610b000b0091ff x1;unknown:47494638396110001000f664 x1 |  |
| 48 | `.html` | 10 | 0.7 | NOT YET | PseudoXML/XML x2 |  |
| 49 | `.css` | 8 | 0.1 | NOT YET | unknown:2f2a0d0a2020202043535320 x1;text x1 |  |
| 50 | `.rst` | 8 | 0.1 | NOT YET | text x2 |  |
| 51 | `.au` | 8 | 0.1 | NOT YET | unknown:2e736e640000002c00000014 x1;unknown:2e736e640000001800004d82 x1 |  |
| 52 | `.0` | 6 | 0.0 | NOT YET | text x2 |  |
| 53 | `.md` | 5 | 0.3 | NOT YET | text x2 |  |
| 54 | `.mem_bnk` | 5 | 0.2 | PROVEN | container-B(u16-tag stream) x2 | dialect B family |
| 55 | `.ttc` | 5 | 23.3 | NOT YET | unknown:747463660001000000000003 x2 |  |
| 56 | `.aiff` | 5 | 0.1 | NOT YET | unknown:464f524d0000006441494646 x1;unknown:464f524d000034ba41494646 x1 |  |
| 57 | `.wav` | 5 | 0.1 | NOT YET | RIFF x2 |  |
| 58 | `.zip` | 5 | 0.0 | NOT YET | ZIP x2 |  |
| 59 | `.bat` | 4 | 0.0 | NOT YET | unknown:73766e206578706f7274202d x1;text x1 |  |
| 60 | `.def` | 4 | 0.0 | NOT YET | text x2 |  |
| 61 | `.pck` | 4 | 0.1 | NOT YET | text x2 |  |
| 62 | `.eot` | 3 | 0.4 | NOT YET | unknown:f2840000c883000001000200 x1 |  |
| 63 | `.svg` | 3 | 1.7 | NOT YET | PseudoXML/XML x1 |  |
| 64 | `.woff` | 3 | 0.2 | NOT YET | unknown:774f46460001000000003f94 x1 |  |
| 65 | `.woff2` | 3 | 0.2 | NOT YET | unknown:774f463200010000000033dc x1 |  |
| 66 | `.aifc` | 3 | 0.0 | NOT YET | unknown:464f524d0000006241494643 x1 |  |
| 67 | `.bik` | 3 | 15.2 | LOCATED | Bink x1 | Bink |
| 68 | `.db` | 2 | 0.0 | NOT YET | unknown:0006156100000002000010e1 x1 |  |
| 69 | `.ini` | 2 | 0.0 | NOT YET | JSON x1 |  |
| 70 | `.whl` | 2 | 1.6 | NOT YET | ZIP x1 |  |
| 71 | `.pickle` | 2 | 0.0 | NOT YET | unknown:80027d71002858080000006b x1 |  |
| 72 | `.vbs` | 2 | 0.0 | NOT YET | unknown:27456d707479205642532066 x1 |  |
| 73 | `.dat` | 1 | 0.3 | NOT YET | unknown:afd15856898ef615e218f803 x1 |  |
| 74 | `.sp` | 1 | 0.0 | NOT YET | unknown:8d01000000002f73572f84b1 x1 |  |
| 75 | `.a6cam` | 1 | 0.0 | PROVEN | container-B(u16-tag stream) x1 | dialect B family |
| 76 | `.g` | 1 | 0.0 | NOT YET | text x1 |  |
| 77 | `.eslintrc` | 1 | 0.0 | NOT YET | JSON x1 |  |
| 78 | `.yml` | 1 | 0.0 | NOT YET | unknown:6769746875623a205b6d6f6a x1 |  |
| 79 | `.gitignore` | 1 | 0.0 | NOT YET | unknown:6e6f64655f6d6f64756c6573 x1 |  |
| 80 | `.csv` | 1 | 0.6 | NOT YET | text x1 |  |
| 81 | `.portraitcamlef` | 1 | 0.0 | PROVEN | container-B(u16-tag stream) x1 | dialect B family |
| 82 | `.ctypes` | 1 | 0.0 | NOT YET | text x1 |  |
| 83 | `.sample` | 1 | 0.0 | NOT YET | text x1 |  |
| 84 | `.icns` | 1 | 0.1 | NOT YET | unknown:69636e730000e05b69637323 x1 |  |
| 85 | `.ico` | 1 | 0.0 | NOT YET | unknown:000001000700202010000100 x1 |  |
| 86 | `.pyw` | 1 | 0.0 | NOT YET | text x1 |  |
| 87 | `.tmpl` | 1 | 0.0 | NOT YET | text x1 |  |
| 88 | `.1` | 1 | 0.0 | NOT YET | JSON x1 |  |
| 89 | `.2` | 1 | 0.0 | NOT YET | text x1 |  |
| 90 | `.3` | 1 | 0.0 | NOT YET | text x1 |  |
| 91 | `.bmp` | 1 | 0.0 | NOT YET | unknown:424d8a040000000000008a00 x1 |  |
| 92 | `.exr` | 1 | 0.0 | NOT YET | unknown:762f3101020000006368616e x1 |  |
| 93 | `.jpg` | 1 | 0.0 | NOT YET | unknown:ffd8ffe000104a4649460001 x1 |  |
| 94 | `.pbm` | 1 | 0.0 | NOT YET | unknown:50340a31362031360afb7ff1 x1 |  |
| 95 | `.pgm` | 1 | 0.0 | NOT YET | unknown:50350a31362031360a323535 x1 |  |
| 96 | `.ppm` | 1 | 0.0 | NOT YET | unknown:50360a31362031360a323535 x1 |  |
| 97 | `.ras` | 1 | 0.0 | NOT YET | unknown:59a66a950000001000000010 x1 |  |
| 98 | `.sgi` | 1 | 0.0 | NOT YET | unknown:01da01010003001000100004 x1 |  |
| 99 | `.tiff` | 1 | 0.0 | NOT YET | unknown:49492a000804000000000000 x1 |  |
| 100 | `.webp` | 1 | 0.0 | NOT YET | RIFF x1 |  |
| 101 | `.xbm` | 1 | 0.0 | NOT YET | text x1 |  |
| 102 | `.types` | 1 | 0.0 | NOT YET | text x1 |  |
| 103 | `.crl` | 1 | 0.0 | NOT YET | text x1 |  |
| 104 | `.aif` | 1 | 0.1 | NOT YET | unknown:464f524d0000f0f841494646 x1 |  |
| 105 | `.8svx` | 1 | 0.0 | NOT YET | unknown:464f524d0000006638535658 x1 |  |
| 106 | `.hcom` | 1 | 0.0 | NOT YET | unknown:000141000000000000000000 x1 |  |
| 107 | `.sndt` | 1 | 0.0 | NOT YET | unknown:534f554e441a000005000000 x1 |  |
| 108 | `.voc` | 1 | 0.0 | NOT YET | unknown:437265617469766520566f69 x1 |  |
| 109 | `.tar` | 1 | 0.4 | NOT YET | unknown:75737461722f636f6e747479 x1 |  |
| 110 | `.out` | 1 | 0.0 | NOT YET | PseudoXML/XML x1 |  |
| 111 | `.ps1` | 1 | 0.0 | NOT YET | text x1 |  |
| 112 | `.csh` | 1 | 0.0 | NOT YET | text x1 |  |
| 113 | `.fish` | 1 | 0.0 | NOT YET | text x1 |  |
| 114 | `.pypredef` | 1 | 0.0 | NOT YET | text x1 |  |
| 115 | `.dll` | 1 | 0.3 | NOT YET | unknown:4d5a90000300000004000000 x1 |  |
| 116 | `.params` | 1 | 0.0 | NOT YET | text x1 |  |
| 117 | `.dict` | 1 | 3.2 | NOT YET | text x1 |  |
