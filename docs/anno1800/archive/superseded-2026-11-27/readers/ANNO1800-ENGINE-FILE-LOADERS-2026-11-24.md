# Anno 1800 — engine file-type to loader map (2026-11-24)

Game: **Anno 1800** (`Bin\Win64\Anno1800.exe`, 430,808,600 bytes, image base `0x140000000`).

## Method

1. Raw byte scan of the whole PE for `.<ext>\0` (ASCII) and `.<ext>\0\0` (UTF-16LE) for every
   extension shipped in `maindata` (scan script: scratch `scan2.py`; no `inventory\strings.tsv` exists
   under the project root, so `ghidra.ps1 find` was not usable).
2. For each string, a scan of `.text/.xtext/.text1` for RIP-relative `LEA r64,[rip+disp32]`
   (`48/4C 8D 05..3D`) whose target equals the string; each hit mapped to its function through
   `.pdata` (`RUNTIME_FUNCTION`, data directory 3). This finds LEA refs only, not `MOV`-loaded or
   computed pointers.
3. Per referencing function, every LEA string target was listed (log strings name the owner).
4. `decomp --create` (ghproj_anim) of `0x140ca8960`, `0x141e59210`, `0x141e914d0`, `0x1411710e0`.

## Main finding: no central extension registry was found

No table or switch mapping extensions to resource classes was found in the paths examined. Every
extension string is consumed by a **subsystem-specific path builder** that does string
find/replace on a file name (`FUN_140055750` = find substring, `FUN_140054450` = replace range,
`FUN_1400525b0` = compare/replace pair — names INFERRED from the call shapes in the decomp) and then
opens the derived path. Example, CONFIRMED by decomp + LEA:

```
0x141e59210 (2397 B): for (p = FUN_140055750(name,..,0,&".cfg"@0x145112640,4); p != -1; ...)
                         FUN_140054450(name, p, 4, &".bfg"@0x145202a98, 4);   // .cfg -> .bfg
0x1411710e0: FUN_140055750(name,..,&".a7m"@0x145150d18,4); FUN_140054450(...,&".a7minfo"@0x145150d28,8)
```

Absence is limited to: LEA refs to these exact strings. `.dds`, `.rdp`, `.ifo` content parsing,
`.data` and `.a7me` have no extension-keyed loader in that scan.

## Table

| ext | string | referencing function (bytes) | role | evidence | status |
|---|---|---|---|---|---|
| .a7m / .a7minfo | `0x145150d18` / `0x145150d28` W | `0x1411710e0` (761), `0x141188cf0` (738) | .a7m → .a7minfo rename, then FileDB open (`FUN_14009c4b0`) + `mapinfo.info` | LEA `0x141171137`, `0x141171169`; decomp lines above | CONFIRMED (path); loader body INFERRED |
| .a7t / .a7tinfo | `0x1450ffb40` W | `0x14072f8c0` `rdgs::CSessionLoaderJob::LoadTemplate` (3445); `0x141179dc0` `rdgs::CMapGenerator::GetRandomTemplate`; `0x140263a60`; `0x140a71a50` | template loader | LEA `0x14072f989`; log string in function | CONFIRMED (owner via log string) |
| .cfg/.ifo/.prp/.fc | `0x145112640/800/7f0/7e0` | `0x140ca8960` `rdgs::CGUIDVariation::GetFilenames` (1080) | companion-name builder (.cfg→.ifo, .prp→.ifo, .fc) | LEA `0x140ca8a12`/`a25`/`a5a`/`c88`; decomp `FUN_1400525b0(param_2,".cfg",".ifo")` | CONFIRMED path builder, not a loader |
| .cfg → .bfg | `0x145202a98` | `0x141e59210` (recursive, `test_data/`), `0x141e5ed70` (127) | binary-cfg substitution, then `FUN_141f78490` (load, INFERRED) | LEA `0x141e59a29`, `0x141e5ed93` | CONFIRMED rename; loader INFERRED |
| .prp → .brp | `0x145202a88` | `0x141e919c0` (127), `0x141e91ed0` (1665) | binary-prp substitution | LEA `0x141e919e3`, `0x141e923c9` | CONFIRMED rename |
| .rdm | `0x1451f6270`, `%ls_lod%u.rdm` `0x14520b640`, `_fusedprop%02d_lod%d.rdm` `0x1452021b0` | `0x141e914d0` (.prp/.rdm `_lod%d`), `0x141e7ec80`, `0x141df2d80` | LOD path builders | LEA `0x141e9162f`, `0x141e7edeb`, `0x141df2e43` | CONFIRMED path; decoder not traced |
| .ctt | `0x1452018d8` | `0x141dcfb40`, `0x141dd00d0` (**writer**, AGENTS.md), `0x141dd1d50` | page path `%ls%d/%d%s%d%s` (+ .dds) | LEA `0x141dcfc40`, `0x141dd1d65` | CONFIRMED path; reader `0x141dd11e0` per AGENTS.md |
| .tmc | `%ls%d/%d%s%d.tmc` `0x145201d38` | `0x141ddc8f0`, `0x141dde030`, `0x141dde330` | mesh page path | LEA `0x141ddc98b`; reader chain `0x141ddcbe0→…` (AGENTS.md) | CONFIRMED path |
| .ifo | `0x145112800` | `0x140cadec0`, `0x141dff5a0` | path builder | LEA `0x140cadf22`, `0x141dff638` | INFERRED |
| .cfg/.prp (underwater) | — | `0x141dedaa0` (5701) reads `data/config/engine/underwater/underwater.xml` `Objects/FileName/Chance/SplatHeightmaps` | XML-driven | LEA `0x141dee77d` | CONFIRMED strings |
| .fxo / .fx / .fxh | `0x14520b868`, `*.fxo` `0x14520bb10`, `.fxh` `0x145051208` | `0x141e9b240`, `0x141e9b580`, `0x141e9c410`, `0x141e9ca70`; `0x141e97d00`, `0x141e99440`, `0x141e9b040` | shader cache enumerate/load, include resolver | LEA `0x141e9b2ae`, `0x141e9b5c2` | INFERRED |
| .pfx | `data/config/engine/posteffects/*.pfx` | `0x141e85590` | post-effect enumerator | LEA `0x141e855c7` | INFERRED |
| .wem / .bnk | `%u.wem` `0x1454993a0`, `%u.bnk` | `0x14401b400` `CAkIOHookBlockingImpl::Open` (Wwise IO hook); `.bnk` also `0x1449e9a10..` | sound IO | LEA `0x14401b6f9`, `0x14401b700` | CONFIRMED (log string) |
| .bk2 | `0x14520d980` | `0x141ebd920`, `0x144228d30` (.bik/.bk2) | Bink video | LEA `0x141ebda14` | INFERRED |
| .ani / .png | `0x1451f62d0` | `0x141d0ccf0` (.cur/.ani/.png, `%ls_%04d.png`) | cursor loader | LEA `0x141d0ce36` | INFERRED |
| .png | `0x14509c348` | `0x1403cc520`, `0x140e38805`, `0x14276b280`, `0x14285c5c0` | various UI | LEA | INFERRED |
| .xml | `0x1450510b8` | `0x1400a3ac0` (mod loader: `Load {} from {}`, `export.bin`), `0x1403527c0` (GameSettings) | mod/settings | LEA `0x1400a485e` | INFERRED |
| .lua | `0x1450c8ff0` | `0x1407633e0`; `0x140f54b20` = **writer** (`CGamePlayRecorder::SaveRecording`) | script | LEA `0x140f54bcf` | CONFIRMED writer for 0x140f54b20 |
| .fc | ASCII `0x1450647cc` | `0x140173e60`, `0x140174260` (`export.bin`) | INFERRED asset export | LEA `0x140173ffe` | INFERRED |
| .dds | only inside full paths (e.g. `waves_small_xz.dds` in `0x141d16800` OceanSimulator) | — | generic texture loader not keyed by extension | — | NOT FOUND |
| .rdp, .data, .a7me, .pem(only `/../cert.pem`), .fxb, .a6cam, .portraitcam | no bare string | — | — | — | NOT FOUND in scan |

## Our readers versus the engine

Counted by C# files under `src/` that contain the extension in a literal. Files that only appear in
`IslandEditor.Sequence/IslandFileAudit.cs` are listed by the audit, not decoded.

- Decoded (reader in src): .a7m/.a7minfo/.a7me, .cfg, .prp, .brp, .rdm, .fxo (`Formats/Effects`),
  .dds, .png, .ctt, .tmc, .rdp, .a7tinfo, .pfx (profiles only).
- **Engine loads, we only list or do not decode:** .bfg (binary .cfg the engine prefers), .ifo,
  .fc, .a7t, .fxh (one consumer), .wem/.bnk, .bk2, .ani, .lua, .fxb, .a6cam, .portraitcam, .pem.
- Partial: .a7t/.a7tinfo (validation only); .pfx (path only).

## Not found / open

- A resource-manager class with a per-extension factory: not found by LEA scan; next step is the
  callee of the `.bfg`/`.brp` substitution (`FUN_141f78490`) and FileDB open `FUN_14009c4b0`
  (`role` not yet run on either).
- `.dds` loader, `.rdp` loader, `.ifo` parser: not found in the paths examined.
