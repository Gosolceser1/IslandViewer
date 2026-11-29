# Anno 1800 — executable map, RE corpus and tooling

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-24 (newest source: `engine/ENGINE-CONSTANTS.md`); most sources 2026-11-06…08
Supersedes: `anno1800/archive/testings/GHIDRA-WORKFLOW.md`, `anno1800/audit/LIVE-READ-2026-11-06.md`,        Superseded by: -
`anno1800/audit/LIVE-READ-2026-11-07.md`, `anno1800/engine/ENGINE-CALLGRAPH-FULL.md`,
`anno1800/engine/ENGINE-CLASS-HIERARCHY.md`, `anno1800/engine/ENGINE-CONSTANTS.md`,
`anno1800/engine/ENGINE-CORPUS.md`, `anno1800/engine/ENGINE-DATA-VS-CODE.md`,
`anno1800/engine/ENGINE-DEBUGGING.md`, `anno1800/engine/ENGINE-EXE-KNOWLEDGE.md`,
`anno1800/engine/ENGINE-LOGGING.md`, `anno1800/engine/ENGINE-PE-MAP.md`,
`anno1800/engine/ENGINE-PHOENIX-MODULES.md`, `anno1800/engine/ENGINE-PUBLIC-CROSSCHECK.md`,
`anno1800/engine/ENGINE-PYTHON-BRIDGE.md`, `anno1800/engine/ENGINE-PYTHON-DEPTH2.md`,
`anno1800/engine/ENGINE-RTTI-VTABLES.md`, `anno1800/engine/ENGINE-TOOLONE-LIVE-STATE.md`,
`anno1800/process/BUILD.md`, `anno1800/reference/testings/ANNOTOOL.md`, `anno1800/tools/BINJA-MCP-TOOLS.md`,
`anno1800/tools/RENDERDOC-CAPTURE.md`, `anno1800/tools/RENDERDOC-PLAYBOOK.md`, `anno1800/tools/RUNTIME-CAPTURE.md`
Primary elsewhere (generated listings that STAY as files, linked, not pasted):
`engine/ENGINE-TREE.md` (7,325 addresses, the named class tree), `engine/ENGINE-FUNCTION-INVENTORY.md`
(279,568-function inventory + generator source), every `engine/engine-*.tsv` (named in each section);
`AGENTS.md` §"Ghidra projects" / §"Tooling: the Ghidra wrapper" (the binding `ghidra.ps1` summary);
`tools/annore/POWER.md` (deeper `ghidra_power.py` commands).
Ledger rows: none yet — proposed rows in §Z.

Labels: **CONFIRMED** = address + instruction or data counts (ideally two methods); **INFERRED**; **OPEN**;
**NOT FOUND**. The sources' own words "measured"/"parsed"/"decompiled" are kept where they say how a value was
obtained: *measured* = read from the PE bytes, *parsed* = a documented structure walked, *not verified* = bytes
located only. Everything here is **Anno 1800** (`Anno1800.exe`, SHA-256
`c323fd6be31bef2cfd30a80cc6585818ba01e99799dc48e47862ab5a150da1e7`, 430,808,600 B; installed copy at
`C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\Bin\Win64\Anno1800.exe` verified byte-identical on
2026-11-08). Anno 117 remarks are labelled and point to `docs/anno117/`.

## 0. Section map

| old doc § | new § |
|---|---|
| ENGINE-PE-MAP §0 verification, §1 headers, §2 sections, §3 directories, §4 exports, §5 imports, §6 TLS + entry stub, §7 load config, §8 resources, §9 relocations, §10 what names establish, §11 reproduce, App. A exports, App. B Rich, App. C MD5 | §1.1–§1.12 (App. A → `engine-exports.tsv`, VA list in §N) |
| ENGINE-EXE-KNOWLEDGE §1 layout, §1.1 engine name | §1.1, §1.13 |
| ENGINE-EXE-KNOWLEDGE §2 runtimes + translation model | §1.14 |
| ENGINE-EXE-KNOWLEDGE §3 Storm/Phoenix registry | §5 |
| ENGINE-EXE-KNOWLEDGE §4 `.fxo` cache, §5 terrain bake, §6 reader entry points, §9 graphics options | §3.4 (summaries; primary in 06 / 10 / 07 / 17) |
| ENGINE-EXE-KNOWLEDGE §7 named map + call graph, §8 RTTI | §2.1–§2.4 |
| ENGINE-EXE-KNOWLEDGE §10 not established, §11 reproduce | §O, §2.8 |
| ENGINE-TREE (stays) / ENGINE-FUNCTION-INVENTORY (stays) | §2.1 summary + link |
| ENGINE-CALLGRAPH-FULL (all) | §2.2 |
| ENGINE-RTTI-VTABLES (all) | §2.3 |
| ENGINE-CLASS-HIERARCHY (all) | §2.4 |
| ENGINE-CORPUS (all) | §2.5 |
| ENGINE-CONSTANTS §1–§8 | §3.1 |
| ENGINE-DATA-VS-CODE §0–§7 | §3.2 |
| ENGINE-PHOENIX-MODULES | §5 |
| ENGINE-PUBLIC-CROSSCHECK | §4 |
| ENGINE-LOGGING | §6.1 |
| ENGINE-DEBUGGING | §6.2 |
| ENGINE-TOOLONE-LIVE-STATE | §7.1 |
| LIVE-READ-2026-11-06 / -07 | §7.2 / §7.3 |
| ENGINE-PYTHON-BRIDGE / ENGINE-PYTHON-DEPTH2 | §8.1 / §8.2 |
| GHIDRA-WORKFLOW, ANNOTOOL | §9.1, §9.2 |
| BINJA-MCP-TOOLS | §9.3 |
| RENDERDOC-CAPTURE, RENDERDOC-PLAYBOOK, RUNTIME-CAPTURE | §9.4–§9.6 |
| process/BUILD | §9.7 |

---

## 1. Static PE map — measured from the bytes (ENGINE-PE-MAP, 2026-11-08)

Read by a standalone Python script (standard library; optional `capstone` only for the entry stub); `pefile`
used only as an independent cross-check. No Ghidra, no decompiler, no game data.

### 1.1 Identity and cross-check — CONFIRMED (two parsers)

| item | value |
|---|---|
| `e_lfanew` | 0xe0 (224) |
| machine | 0x8664 `IMAGE_FILE_MACHINE_AMD64` |
| image base / entry | 0x140000000 / 0x159a40020 (RVA 0x19a40020, in `.xtls`, a protection stub) |
| subsystem | 2 `IMAGE_SUBSYSTEM_WINDOWS_GUI` |
| linker | 14.22 |
| COFF `TimeDateStamp` | 1731336610 = 2024-11-11 14:50:10 UTC |
| checksum field / recomputed | 0x19ae9c1e / 0x19ae9c1e — match (file read end-to-end) |
| sections / data directories present | 18 / 11 of 16 |

| claim on file | measured | status |
|---|---|---|
| exports 374 | 374 named + 0 unnamed | PASS |
| imports 797 | 762 regular + 35 delay | PASS |
| DLLs 36 | 30 regular + 6 delay, no name in both | PASS |
| `.pdata` entries 279,568 | directory 3,354,816 / 12, remainder 0 | PASS |

`pefile` agrees: 374 exports, 762 imports / 30 DLLs, 35 delay / 6 DLLs, 279,568 `.pdata`, 1,165,488
relocations. 374/374 ordinals covered, 0 unresolved import names, 0 section RVA overlaps. The six `PyInit_*`
export addresses equal the ones in §1.14.

### 1.2 Headers

DOS: `e_magic` `MZ` (0x5a4d), `e_cblp` 144 (0x90), `e_cp` 3, `e_crlc` 0, `e_cparhdr` 4, `e_minalloc` 0,
`e_maxalloc` 65535 (0xffff), `e_ss` 0, `e_sp` 184 (0xb8), `e_csum` 0, `e_ip` 0, `e_cs` 0, `e_lfarlc` 64 (0x40),
`e_ovno` 0, `e_lfanew` 224. Stub 0x40..0xe0 (160 B), text `This program cannot be run in DOS mode.` then the
Rich header (`DanS` at 0x80, key `0xae73f3c7`, 6 entries, 827 objects — §1.12).

COFF: `Machine` 0x8664, `NumberOfSections` 18, `TimeDateStamp` 1731336610, `PointerToSymbolTable` 0,
`NumberOfSymbols` 0, `SizeOfOptionalHeader` 0xf0, `Characteristics` 0x22 = `IMAGE_FILE_EXECUTABLE_IMAGE` +
`IMAGE_FILE_LARGE_ADDRESS_AWARE`; clear: `IMAGE_FILE_RELOCS_STRIPPED`, `IMAGE_FILE_LINE_NUMS_STRIPPED`,
`IMAGE_FILE_LOCAL_SYMS_STRIPPED`, `IMAGE_FILE_AGGRESSIVE_WS_TRIM`, `IMAGE_FILE_BYTES_REVERSED_LO`,
`IMAGE_FILE_32BIT_MACHINE`, `IMAGE_FILE_DEBUG_STRIPPED`, `IMAGE_FILE_REMOVABLE_RUN_FROM_SWAP`,
`IMAGE_FILE_NET_RUN_FROM_SWAP`, `IMAGE_FILE_SYSTEM`, `IMAGE_FILE_DLL`, `IMAGE_FILE_UP_SYSTEM_ONLY`,
`IMAGE_FILE_BYTES_REVERSED_HI`; unknown bits 0x0.

Optional header (PE32+, `Magic` 0x20b): `MajorLinkerVersion`/`MinorLinkerVersion` 14/22; `SizeOfCode`
430,166,528; `SizeOfInitializedData` 6,351,360; `SizeOfUninitializedData` 0; `AddressOfEntryPoint` 0x19a40020;
`BaseOfCode` 0x1000; `ImageBase` 0x140000000; `SectionAlignment` 4,096 (0x1000); `FileAlignment` 512 (0x200);
`MajorOperatingSystemVersion` 6/0; `MajorImageVersion` 0/0; `MajorSubsystemVersion` 6/0; `Win32VersionValue` 0;
`SizeOfImage` 436,555,776 (0x1a055000); `SizeOfHeaders` 1,536 (0x600); `CheckSum` 0x19ae9c1e; `Subsystem` 2;
`DllCharacteristics` 0x8160; `SizeOfStackReserve`/`Commit` and `SizeOfHeapReserve`/`Commit` 1,048,576 / 4,096;
`LoaderFlags` 0; `NumberOfRvaAndSizes` 16.

`DllCharacteristics` 0x8160 set: `IMAGE_DLLCHARACTERISTICS_HIGH_ENTROPY_VA`, `IMAGE_DLLCHARACTERISTICS_DYNAMIC_BASE`,
`IMAGE_DLLCHARACTERISTICS_NX_COMPAT`, `IMAGE_DLLCHARACTERISTICS_TERMINAL_SERVER_AWARE`; clear:
`IMAGE_DLLCHARACTERISTICS_FORCE_INTEGRITY`, `IMAGE_DLLCHARACTERISTICS_NO_ISOLATION`, `IMAGE_DLLCHARACTERISTICS_NO_SEH`,
`IMAGE_DLLCHARACTERISTICS_NO_BIND`, `IMAGE_DLLCHARACTERISTICS_APPCONTAINER`, `IMAGE_DLLCHARACTERISTICS_WDM_DRIVER`,
`IMAGE_DLLCHARACTERISTICS_GUARD_CF` (CFG instrumented but not enabled — §1.9). Unknown bits 0x0.

### 1.3 Sections — CONFIRMED

Entropy over the raw bytes present (`min(SizeOfRawData, 430,808,600 - PointerToRawData)`); MD5 of the same range
(ENGINE-PE-MAP App. C).

| # | name | VA (RVA) | virtual size | raw size | raw offset | chars | entropy | raw MD5 |
|---|---|---|---:|---:|---|---|---:|---|
| 0 | `.text` | 0x1000 | 82,608,128 | 82,608,128 | 0x600 | 0x60000020 CNT_CODE, MEM_EXECUTE, MEM_READ | 6.5366 | `17cddfd5a7f4a3b3ec0f2ff4229a5c2e` |
| 1 | `.xtext` | 0x4ec9000 | 16,302,080 | 16,299,008 | 0x4ec8600 | 0x40000040 CNT_INITIALIZED_DATA, MEM_READ | 5.7000 | `4e73e954396183cefe7be4e77d56c609` |
| 2 | `.rdata` | 0x5e55000 | 6,811,648 | 4,453,888 | 0x5e53a00 | 0xc0000020 CNT_CODE, MEM_READ, MEM_WRITE | 1.9513 | `65cd9fd31636568f4eacbc51d07aa1ee` |
| 3 | `.sxdata` | 0x64d4000 | 3,358,720 | 512 | 0x6293000 | 0x40000020 | 0.0000 | `bf619eac0cdf3f68d496ea9344137e8b` |
| 4 | `.sdata` | 0x6808000 | 151,552 | 149,504 | 0x6293200 | 0x40000020 | 5.4319 | `56e84ad61ab505620b8da2275c205e61` |
| 5 | `.text1` | 0x682d000 | 320,849,349 | 320,849,408 | 0x62b7a00 | 0xe0000020 CNT_CODE, EXECUTE, READ, WRITE | 6.9062 | `fba09413e5e5d6c06c2f9d37cb4aa7a4` |
| 6 | `.data2` | 0x19a2a000 | 58,596 | 58,880 | 0x194b4000 | 0x40000020 | 4.4133 | `1294ee57ea804a1b009bc6e0f1cfd726` |
| 7 | `.xdata` | 0x19a39000 | 277 | 512 | 0x194c2600 | 0x60000020 | 3.9188 | `9eae95fc7fa47e954c2604f009ce16cb` |
| 8 | `.idata` | 0x19a3a000 | 36 | 512 | 0x194c2800 | 0xc0000020 | 1.1827 | `7b14189a3d740b9c97013df0474f5544` |
| 9 | `.debug$P` | 0x19a3b000 | 10,400 | 10,752 | 0x194c2a00 | 0x60000020 | 4.6288 | `4b56885db72c44f3bc7d07afca1dc145` |
| 10 | `.edata` | 0x19a3e000 | 5 | 512 | 0x194c5400 | 0x60000020 | 1.0534 | `e2a51f55de46b78c6898a8768432ca71` |
| 11 | `.udata` | 0x19a3f000 | 634 | 1,024 | 0x194c5600 | 0x60000020 | 5.1833 | `32fa028e23ca3dbbd33254225361c851` |
| 12 | `.xtls` | 0x19a40000 | 97 | 512 | 0x194c5a00 | 0xe0000020 | 2.2904 | `89402219a92eaa707079cda074a6e8a1` |
| 13 | `.reloc` | 0x19a41000 | 11,984 | 12,288 | 0x194c5c00 | 0xc0000020 | 7.6235 | `e195c1a835e823780925b23415d91ec3` |
| 14 | `.impdata` | 0x19a44000 | 53,896 | 54,272 | 0x194c8c00 | 0x40000040 | 5.6892 | `a861bdbb874e5a1421afa9337ca48277` |
| 15 | `.data` | 0x19a52000 | 3,354,816 | 3,355,136 | 0x194d6000 | 0x40000040 | 7.2056 | `663b21c2ae29d6550295e987463a294f` |
| 16 | `.rsrc` | 0x19d86000 | 37,808 | 37,888 | 0x19809200 | 0x40000040 | 7.9223 | `78b8362e2a882d622ae95c56abf1720e` |
| 17 | `.link` | 0x19d90000 | 2,903,680 | 2,904,064 | 0x19812600 | 0x42000040 CNT_INITIALIZED_DATA, MEM_DISCARDABLE, MEM_READ | 6.4423 | `3c38e615fb9294d8e655b743c9b03fb0` |

Observations (no interpretation): `.text1` is 320,849,408 B raw (74.5% of the file), the only large RWX
section; `.text` (82,608,128 B) is the largest read-execute-only section; `.rdata` has `MEM_WRITE` and its virtual
size exceeds raw by 2,357,760 B (loader zero-fill); `.sxdata` has 512 raw bytes of entropy 0.0000 (all zero) and
3,358,208 B of its virtual range not file-backed, and no directory points into it. Section table at 0x1e8 (720 B)
inside the 1,536 B header; every `PointerToRawData` is 512-aligned. Sum of `SizeOfRawData` 430,796,800; last
section raw end 0x19ad7600; file size 430,808,600 (0x19ad9e18); the 10,264 trailing bytes are the Authenticode
blob (§1.6).

`ENGINE-TREE.md` §1 (stays) gives the same sections as page-rounded mapped ranges (e.g. `.text1`
`0x14682d000..0x159a29fff` = 320,851,968 B, `.data` 3,358,720 B); see §C row 1.

### 1.4 Data directories — CONFIRMED

| # | name | RVA | size | file offset | section | parsed as |
|---|---|---|---:|---|---|---|
| 0 | `export` | 0x19a45920 | 24,496 | 0x194ca520 | `.impdata` | IMAGE_EXPORT_DIRECTORY (374 functions/names, 0 forwarders) |
| 1 | `import` | 0x19a4bb3c | 620 | 0x194d073c | `.impdata` | IMAGE_IMPORT_DESCRIPTOR |
| 2 | `resource` | 0x19d86000 | 37,808 | 0x19809200 | `.rsrc` | IMAGE_RESOURCE_DIRECTORY tree (4 leaves, 4 types) |
| 3 | `exception` | 0x19a52000 | 3,354,816 (`0x3330c0`) | 0x194d6000 | `.data` | IMAGE_RUNTIME_FUNCTION_ENTRY ×279568 |
| 4 | `security` | 0x19ad7600 (**file offset**) | 10,264 (`0x2818`) | 0x19ad7600 | file tail | WIN_CERTIFICATE, 1 record, NOT verified |
| 5 | `basereloc` | 0x19d90000 | 2,903,680 | 0x19812600 | `.link` | IMAGE_BASE_RELOCATION |
| 6 | `debug` | 0x550ffa8 | 84 | 0x550f5a8 | `.xtext` | IMAGE_DEBUG_DIRECTORY ×3 |
| 9 | `tls` | 0x5510000 | 40 | 0x550f600 | `.xtext` | IMAGE_TLS_DIRECTORY64 |
| 10 | `load_config` | 0x5044c70 | 312 | 0x5044270 | `.xtext` | IMAGE_LOAD_CONFIG_DIRECTORY64 (`GuardFlags` 0x00000100) |
| 12 | `iat` | 0x19a44000 | 6,336 | 0x194c8c00 | `.impdata` | IAT (covered by import FirstThunk) |
| 13 | `delay_import` | 0x5e48978 | 224 | 0x5e47f78 | `.xtext` | IMG_DELAY_IMPORT_DESCRIPTOR |

Absent (RVA 0, size 0): 7 `architecture`, 8 `globalptr`, 11 `bound_import`, 14 `clr` (no CLR header, no managed
metadata), 15 `reserved`.

The exception directory's RVA and size equal **exactly** `.data`'s VA and `VirtualSize`: the linker merged
`.pdata` into `.data` (ENGINE-FUNCTION-INVENTORY §1). First entry begin 0x1000 / end 0x1094 / unwind 0x583a274;
last begin 0x19a295b0 / end 0x19a295c4 / unwind 0x19a384dc; a 4,096-entry sample had 0 failures (`begin < end`,
unwind in image). Ghidra labels this table `.data` — a block name is not evidence (AGENTS.md §"Identify a table").

### 1.5 Exports — CONFIRMED

`Name` `Anno1800.exe`, `Base` 1, `NumberOfFunctions` = `NumberOfNames` = 374; `AddressOfFunctions` 0x19a45948,
`AddressOfNames` 0x19a45f20, `AddressOfNameOrdinals` 0x19a464f8; `TimeDateStamp` 0xffffffff; version 0.0;
`Characteristics` 0x0; forwarders 0 (all 374 RVAs tested against the directory range); duplicates 0.

| family | count |
|---|---:|
| `@AK@@` (`AK::` audio: `SoundEngine`, `MusicEngine`, `StreamMgr`, `MemoryMgr`, `DynamicSequence`, `AkMixer`) | 274 |
| `antlr3*` | 59 |
| `ANTLR*` (incl. `ANTLREffectFileLexerNew/ParserNew`, `ANTLRMaterialLexerNew/ParserNew`) | 10 |
| `AkTls*` | 4 |
| `PyInit_*` | 6 |
| remainder | 21 |

Remainder verbatim: `??1CAkEmitter@@UEAA@XZ`, `??1CAkGameObject@@UEAA@XZ`, `??1CAkRegisteredObj@@UEAA@XZ`,
`?ApplyGain@AkMixer@@YAXPEAVAkAudioBuffer@@0UAkRamp@@_N@Z`, `?ApplyGainAndInterleave@AkMixer@@YAXPEAVAkAudioBuffer@@0UAkRamp@@_N@Z`,
`?EncodeVector@CAkSpeakerPan@@SAXHPEAM0@Z`, `?GetDecodingMatrixShape@CAkSpeakerPan@@SAXUAkChannelConfig@@AEAKAEAH@Z`,
`?GetObjAndAddref@CAkRegistryMgr@@QEAAPEAVCAkRegisteredObj@@_K@Z`,
`?MixBypassNinNChannels@AkMixer@@YAXPEAVAkAudioBuffer@@0AEAUAkRamp@@PEBM2MGPEAVCAkSrcLpHpFilter@@@Z`,
`?MixChannel@AkMixer@@YAXPEAM0MMK@Z`, `?MixFilterNinNChannels@AkMixer@@YAXPEAVAkAudioBuffer@@0AEAUAkRamp@@PEBM2MGPEAVCAkSrcLpHpFilter@@@Z`,
`?MixNinNChannels@AkMixer@@YAXPEAVAkAudioBuffer@@0AEAUAkRamp@@PEBM2MG@Z`,
`?MixOneInNChannels@AkMixer@@YAXPEIAMPEAVAkAudioBuffer@@UAkChannelConfig@@AEAUAkRamp@@PEBM4MG@Z`,
`?SetRTPCInternal@CAkRTPCMgr@@QEAA?AW4AKRESULT@@KMAEBVAkRTPCKey@@AEAUTransParamsBase@@W4AkValueMeaning@@_N@Z`,
`?SetRTPCInternal@CAkRTPCMgr@@QEAA?AW4AKRESULT@@KMPEAVCAkRegisteredObj@@KAEAUTransParamsBase@@W4AkValueMeaning@@@Z`,
`?g_pAssertHook@@3P6AXPEBD0H@ZEA`, `?g_pRTPCMgr@@3PEAVCAkRTPCMgr@@EA`, `?g_pRegistryMgr@@3PEAVCAkRegistryMgr@@EA`,
`?g_pSwitchMgr@@3PEAVCAkSwitchMgr@@EA`, `fillBufferExt` (0x141fdd9d0), `g_pAKPluginList` (0x1462b8488).
No vendor name appears in the `AK` strings; `libHAPI.dll` is imported separately (not connected here).

Python bridge exports: `PyInit_Anno6` ord 308 RVA 0x15ec250 (0x1415ec250); `PyInit_TextSources` 309 0x120de80
(0x14120de80); `PyInit_anno7` 310 0x15f0b30 (0x1415f0b30); `PyInit_rdmath` 311 0x15f06c0 (0x1415f06c0);
`PyInit_scriptengine` 312 0x15f0e30 (0x1415f0e30); `PyInit_uiscenes` 313 0x295c460 (0x14295c460).

Full 374-row table: `engine/engine-exports.tsv` (`ordinal, name, rva, forwarder`; VA = 0x140000000 + rva). Notable
ICF folds visible in it: `?Bytes@WriteBytesCount@AK@@…` → 0x140068c00 (a 3-byte `ret`, AGENTS.md "leads, not
evidence"), `?GetCategoryStats/GetGlobalStats/GetDefaultSettings@StreamMgr…` → 0x14004ee00, three
`Monitor::PostString/PostCode` → 0x1402b0f00; last rows `antlr3dfaspecialStateTransition` 0x140069630,
`antlr3dfaspecialTransition` 0x140068c00, `antlr3read8Bit` 0x141fdc980.

### 1.6 Imports — CONFIRMED

Load-time: 762 entries over 30 DLLs (729 by name, 33 by ordinal). `INT RVA` = `OriginalFirstThunk` (or
`FirstThunk` when zero); `IAT RVA` = first `FirstThunk` slot.

| DLL | entries (name/ord) | INT RVA | IAT RVA | what the name alone establishes |
|---|---|---|---|---|
| `kernel32.dll` | 262 | 0x19a4c090 | 0x19a442e8 | Windows base API |
| `python35.dll` | 141 | 0x19a4cb28 | 0x19a44d80 | Python 3.5 |
| `user32.dll` | 75 | 0x19a4d1c0 | 0x19a45418 | user interface |
| `ws2_32.dll` | 47 (18/29) | 0x19a4d4d8 | 0x19a45730 | Winsock 2 |
| `libcef.dll` | 46 | 0x19a4c8c8 | 0x19a44b20 | Chromium Embedded Framework |
| `upc_r2_loader64.dll` | 37 | 0x19a4d090 | 0x19a452e8 | UPC r2 loader |
| `bcrypt.dll` | 21 | 0x19a4be08 | 0x19a44060 | CNG cryptography |
| `gdi32.dll` | 17 | 0x19a4bfa0 | 0x19a441f8 | GDI |
| `winhttp.dll` | 15 | 0x19a4d440 | 0x19a45698 | HTTP stack |
| `steam_api64.dll` | 12 | 0x19a4d028 | 0x19a45280 | Steam API |
| `advapi32.dll` | 11 | 0x19a4bda8 | 0x19a44000 | registry/security |
| `iphlpapi.dll` | 11 | 0x19a4c030 | 0x19a44288 | IP helper |
| `crypt32.dll` | 9 | 0x19a4bec8 | 0x19a44120 | certificates |
| `ntdll.dll` | 9 | 0x19a4ca78 | 0x19a44cd0 | native API |
| `ole32.dll` | 8 | 0x19a4cac8 | 0x19a44d20 | COM |
| `shell32.dll` | 8 | 0x19a4cfc8 | 0x19a45220 | shell |
| `dbghelp.dll` | 7 | 0x19a4bf48 | 0x19a441a0 | debugging helpers |
| `setupapi.dll` | 5 | 0x19a4cf98 | 0x19a451f0 | device setup |
| `d3dcompiler_47.dll` | 3 | 0x19a4bf28 | 0x19a44180 | shader compiler 47 |
| `version.dll` | 3 | 0x19a4d420 | 0x19a45678 | version API |
| `dxgi.dll` | 2 | 0x19a4bf88 | 0x19a441e0 | DXGI |
| `ncrypt.dll` | 2 | 0x19a4ca60 | 0x19a44cb8 | CNG key storage |
| `oleaut32.dll` | 2 (0/2) | 0x19a4cb10 | 0x19a44d68 | OLE automation |
| `shlwapi.dll` | 2 (1/1) | 0x19a4d010 | 0x19a45268 | shell light-weight |
| `wininet.dll` | 2 | 0x19a4d4c0 | 0x19a45718 | Internet API |
| `comctl32.dll` | 1 (0/1) | 0x19a4beb8 | 0x19a44110 | common controls |
| `d3d11.dll` | 1 | 0x19a4bf18 | 0x19a44170 | Direct3D 11 |
| `mfreadwrite.dll` | 1 | 0x19a4ca40 | 0x19a44c98 | Media Foundation r/w |
| `msvcrt.dll` | 1 | 0x19a4ca50 | 0x19a44ca8 | C runtime |
| `xinput9_1_0.dll` | 1 | 0x19a4d658 | 0x19a458b0 | XInput 9.1.0 |

By-ordinal imports (DLL ordinal → IAT RVA): `comctl32` 345 → 0x19a44110; `oleaut32` 9 → 0x19a44d68, 8 →
0x19a44d70; `shlwapi` 12 → 0x19a45268; `ws2_32` 1, 10, 11, 111, 112, 115, 116, 12, 13, 15, 151, 16, 17, 18, 19, 2,
20, 21, 22, 23, 3, 4, 5, 52, 57, 6, 7, 8, 9 → 0x19a45730 … 0x19a45810 (consecutive 8-byte slots: 0x19a45738,
0x19a45740, 0x19a45748, 0x19a45750, 0x19a45758, 0x19a45760, 0x19a45768, 0x19a45770, 0x19a45778, 0x19a45780,
0x19a45788, 0x19a45790, 0x19a45798, 0x19a457a0, 0x19a457a8, 0x19a457b0, 0x19a457b8, 0x19a457c0, 0x19a457c8,
0x19a457d0, 0x19a457d8, 0x19a457e0, 0x19a457e8, 0x19a457f0, 0x19a457f8, 0x19a45800, 0x19a45808); delay `d3d12`
101 → 0x62944d0. 34 by ordinal in total.

Delay-load: 6 descriptors, 35 entries (34 named, 1 ordinal), thunks outside the IAT range:

| DLL | entries | INT RVA | IAT RVA |
|---|---|---|---|
| `amd_ags_x64.dll` (AMD AGS) | 2 | 0x5e48ab0 | 0x6294418 |
| `bink2w64.dll` (Bink 2) | 19 | 0x5e48ac8 | 0x6294430 |
| `d3d12.dll` | 2 (1/1) | 0x5e48b68 | 0x62944d0 |
| `GFSDK_Aftermath_Lib.x64.dll` | 3 | 0x5e48a58 | 0x62943c0 |
| `libHAPI.dll` (name only) | 3 | 0x5e48b80 | 0x62944e8 |
| `MFPlat.DLL` (Media Foundation) | 6 | 0x5e48a78 | 0x62943e0 |

Completeness: 0 unresolved names, 0 duplicate DLLs, 0 shared regular/delay. Every row with hint:
`engine/engine-imports.tsv` (762) and `engine/engine-delay-imports.tsv` (35) (`rva` = IAT slot RVA; `ordinal` only
for by-ordinal, `hint` only for by-name). IAT directory (6,336 B) spans all 762 regular `FirstThunk` slots.

Absent (import table only, not a statement about static linking): no CLR, no `jvm.dll`, no `vcruntime*`,
`msvcp*`, `ucrtbase*`, `api-ms-win-crt-*` (only `msvcrt.dll` ×1), no DirectX 9/10, OpenGL or Vulkan module.

### 1.7 TLS and entry stub — CONFIRMED (capstone)

`IMAGE_TLS_DIRECTORY64` at RVA 0x5510000: `StartAddressOfRawData` 0x145835a60 (RVA 0x5835a60 `.xtext`),
`EndAddressOfRawData` 0x145837df8 (0x5837df8), `AddressOfIndex` 0x146294fb0 (0x6294fb0 `.rdata`),
`AddressOfCallBacks` 0x159a3a000 (0x19a3a000 `.idata`), `SizeOfZeroFill` 0, `Characteristics` 0x500000; raw TLS
data 9,112 B. Callbacks: 0x159a39000 (`.xdata`, RVA 0x19a39000), 0x1443d6274 (`.text`, 0x43d6274), 0x1443d62ec
(0x43d62ec).

Entry stub 0x159a40020: `lea rsp,[rsp-0x28]` (`488d6424d8`); push rax/rcx/rdx; 0x159a40028 `cmp byte ptr
[rip-0x2f],0` (`803dd1ffffff00`); 0x159a4002f `jne 0x159a40054` (`7523`); 0x159a40031 `lea rax,[rip-0x19a40038]`
(`488d05c8ff5be6`); 0x159a40038 `lea rcx,[rip+0x3e91]` (`488d0d913e0000`); loop 0x159a4003f `mov rdx,[rax]`
(`488b10`) / 0x159a40042 `add rax,0x1000` (`480500100000`) / 0x159a40048 `cmp rax,rcx` (`4839c8`) / 0x159a4004b `jl`
(`7cf2`); 0x159a4004d `mov byte ptr [rip-0x54],1` (`c605acffffff01`); pops at 0x159a40054…0x159a40056; 0x159a40057
`lea rsp,[rsp+0x28]` (`488d642428`); 0x159a4005c `jmp 0x159a3f000` (`e99fefffff`). Behaviour: touches one qword
per 4 KB page from 0x140000000 up to 0x159a43ed0 (= end of `.reloc`, RVA 0x19a43ed0; `.impdata`, `.data`, `.rsrc`,
`.link` lie above), sets byte 0x159a40000 to 1, jumps to `.udata` start 0x159a3f000 (RVA 0x19a3f000). Code 0x41
bytes (0x159a40020..0x159a40060); `.xtls` `VirtualSize` 0x61, preceded by 0x20 bytes of NOP padding; 48 non-zero
raw bytes at 0x1d0..0x1ff lie beyond `VirtualSize` (unmapped). The jump target's behaviour is OPEN.

### 1.8 Load config — CONFIRMED

`Size` 312 (0x138) = directory size. `GuardFlags` 0x100 = `IMAGE_GUARD_CF_INSTRUMENTED` only; clear:
`IMAGE_GUARD_CFW_INSTRUMENTED`, `IMAGE_GUARD_CF_FUNCTION_TABLE_PRESENT`, `IMAGE_GUARD_SECURITY_COOKIE_UNUSED`,
`IMAGE_GUARD_PROTECT_DELAYLOAD_IAT`, `IMAGE_GUARD_DELAYLOAD_IAT_IN_ITS_OWN_SECTION`,
`IMAGE_GUARD_CF_EXPORT_SUPPRESSION_INFO_PRESENT`, `IMAGE_GUARD_CF_ENABLE_EXPORT_SUPPRESSION`,
`IMAGE_GUARD_CF_LONGJUMP_TABLE_PRESENT`, `IMAGE_GUARD_RF_INSTRUMENTED`, `IMAGE_GUARD_RF_ENABLE`,
`IMAGE_GUARD_RF_STRICT`, `IMAGE_GUARD_RETPOLINE_PRESENT`, `IMAGE_GUARD_EH_CONTINUATION_TABLE_PRESENT`,
`IMAGE_GUARD_XFG_ENABLED`, `IMAGE_GUARD_CASTGUARD_PRESENT`, `IMAGE_GUARD_MEMCPY_PRESENT`; stride bits
(`GuardFlags >> 28`) 0.

Non-zero fields: +0x0 `size` 312; +0x58 `security_cookie` 0x145e551e8 (RVA 0x5e551e8 `.rdata`); +0x70
`guard_cf_check_function_pointer` 0x144eca7e8 (RVA 0x4eca7e8 `.xtext`); +0x78 `guard_cf_dispatch_function_pointer`
0x144eca7f8 (0x4eca7f8); +0x90 `guard_flags` 256; +0x118 `guard_xfg_check_function_pointer` 0x144eca7f0; +0x120
`guard_xfg_dispatch_function_pointer` 0x144eca800; +0x128 `guard_xfg_table_dispatch_function_pointer` 0x144eca808;
+0x130 `cast_guard_os_determined_failure_mode` 0x146294fa0 (`.rdata`). +0x138 `guard_memcpy_function_pointer` is
beyond `Size` (absent). Zero (42 of 52): `time_date_stamp`, `major_version`, `minor_version`, `global_flags_clear`,
`global_flags_set`, `critical_section_default_timeout`, `de_commit_free_block_threshold`,
`de_commit_total_free_threshold`, `lock_prefix_table`, `maximum_allocation_size`, `virtual_memory_threshold`,
`process_affinity_mask`, `process_heap_flags`, `csd_version`, `dependent_load_flags`, `edit_list`,
`se_handler_table`, `se_handler_count` (x64 uses `.pdata`), `guard_cf_function_table`, `guard_cf_function_count`
(no CFG function table), `code_integrity_flags`, `code_integrity_catalog`, `code_integrity_catalog_offset`,
`code_integrity_reserved`, `guard_address_taken_iat_entry_table`, `guard_address_taken_iat_entry_count`,
`guard_long_jump_target_table`, `guard_long_jump_target_count`, `dynamic_value_reloc_table`,
`chpe_metadata_pointer`, `guard_rf_failure_routine`, `guard_rf_failure_routine_function_pointer`,
`dynamic_value_reloc_table_offset`, `dynamic_value_reloc_table_section`, `reserved2`,
`guard_rf_verify_stack_pointer_function_pointer`, `hotpatch_table_offset`, `reserved3`,
`enclave_configuration_pointer`, `volatile_metadata_pointer`, `guard_eh_continuation_table`,
`guard_eh_continuation_count`. XFG pointers are non-zero (offsets 280/288/296) although `IMAGE_GUARD_XFG_ENABLED`
is clear.

### 1.9 Security, debug, resources, relocations — CONFIRMED (signature NOT verified)

- **Authenticode**: one `WIN_CERTIFICATE`, length 10,264, revision 2.0, type 2 `WIN_CERT_TYPE_PKCS_SIGNED_DATA`;
  PKCS#7 OID `1.2.840.113549.1.7.2` in the first 4 KB; starts exactly at the last section's end. No chain, hash,
  timestamp or revocation check — **not verified**.
- **Debug** (3 × 28 B, all stamped 2024-11-11 14:50:10 UTC): 0 `IMAGE_DEBUG_TYPE_CODEVIEW` 64 B at 0x19a4b8d0
  (file 0x194d04d0, `.impdata`) = `RSDS`, PDB `Anno1800.pdb`, GUID `7a47a979-96ec-46d8-ab55-1ee177df1125`, age 2 (no
  PDB file exists); 1 `IMAGE_DEBUG_TYPE_VC_FEATURE` 20 B at 0x5835550 (0x5834b50); 2 `IMAGE_DEBUG_TYPE_POGO` 1,220 B
  at 0x5835564 (0x5834b64).
- **Resources** (4 leaves): `RT_ICON` type 3, name 1, lang 1031, 36,270 B, PNG (`89 50 4E 47 0D 0A 1A 0A`, `IHDR`
  256×256, depth 8, colour type 6); `RT_GROUP_ICON` 14, name 101, 1031, 20 B; `RT_VERSION` 16, name 1, 1031, 568 B
  `VS_VERSIONINFO`, file = product version 21.35902.2.34201, strings `VS_VERSION_INFO`, `StringFileInfo`,
  `040004b0`, `CompanyName` `Ubisoft`, `FileDescription` `Anno 1800`, `InternalName` `Anno7.exe`, `LegalCopyright`
  `Copyright (C) 2017`, `OriginalFilename` `Anno7.exe`, `ProductName` `Anno 1800`, `VarFileInfo`, `Translation`;
  `RT_MANIFEST` 24, name 1, lang 1033, 638 B: `requestedExecutionLevel level='asInvoker' uiAccess='false'`,
  dependency `Microsoft.Windows.Common-Controls` version 6.0.0.0, `publicKeyToken='6595b64144ccf1df'`. Pixel data and
  remaining version blocks not decoded.
- **Relocations** (`.link`, `MEM_DISCARDABLE`): 71,588 blocks, 1,165,488 entries: `IMAGE_REL_BASED_DIR64`
  1,129,789 (96.94%), `IMAGE_REL_BASED_ABSOLUTE` 35,699 (3.06%, block padding); no `HIGHLOW`. First block page RVA
  0x4eca000, 258 entries.

### 1.10 What the names establish

Load-time vs delay-load is a table fact: `d3d12.dll`, `GFSDK_Aftermath_Lib.x64.dll`, `libHAPI.dll`,
`bink2w64.dll`, `amd_ags_x64.dll`, `MFPlat.DLL` are delay-loaded; everything else is load-time. The strings do not
prove run-time use.

### 1.11 Reproduce (PE map)

```
python tools\annore\re\pe\pe_map.py <Anno1800.exe> --out <out-dir>      # pe_map.json + engine-exports/imports/delay-imports.tsv
python tools\annore\re\pe\pe_doc.py <Anno1800.exe> <out-dir>
python tools\annore\re\pe\crosscheck.py <Anno1800.exe> <out-dir>\pe_map.json   # needs pefile
```
`ghidra.ps1 pe [exe] [--json]` gives the same hardening facts without Ghidra (AGENTS.md). Limits: signature not
verified; `.pdata` counted and sampled, not validated per function.

### 1.12 Rich header (App. B) — values only, undocumented MSVC metadata

`comp_id >> 16` = product id, `& 0xffff` = build: (257, 27905) ×61; (1, 0) ×762; (0, 0) ×1; (256, 27905) ×1;
(255, 27905) ×1; (258, 27905) ×1; total 827.

### 1.13 What the engine is called

| label | source | applies to |
|---|---|---|
| no official name | Ubisoft Mainz *DevBlog: The Anno Engine*, 2021-11-03 ("Officially, our engine does not even have a name") | Anno 1800 |
| `rd3d` | the binary's namespaces `rd3d::CSession`, `rd3d::CMessageQueue`, `rd3d::CTerrainIsland` | Anno 1800 (only name the exe supplies) |
| RD3D | PCGamingWiki label | Anno 1800 |
| Empire Engine | Ubisoft Mainz marketing 2025-2026 | **Anno 117 only** (`docs/anno117/`) — never for 1800 |

### 1.14 Language runtimes and execution models — CONFIRMED (strings + imports)

| runtime | evidence | role |
|---|---|---|
| C++ / MSVC | 213k Ghidra functions, MSVC RTTI (30,000 descriptors, obfuscated), engine namespaces | the engine |
| C | CRT + zlib, OpenSSL (344 strings), libcurl (6), ANTLR3 (80 forms — the effect grammar) | static libraries |
| Python 3.5 | `python35.dll` (name string `0x145e510e2`, IAT `0x159a503a6`), 141 imports, six `PyInit_*` | game logic; `maindata` ships `data/script/**/*.py` + `*.cpython-35.pyc` |
| Lua 5.3 | `Lua 5.3` string `0x1454aa9a0`; `data/script/benchmark/benchmark.lua`, `data/script/core/json.lua` as text | benchmark + JSON layer |
| JavaScript / V8 via CEF | `libcef` 100, `CEF` 371, `V8` 24 strings; `ChromiumEmbedded` paths | embedded browser UI |

No CLR/.NET, no JVM. Execution model → artifact → RE method: native x86-64 (`Anno1800.exe`) → Ghidra/Capstone;
CPython 3.5 bytecode (`*.cpython-35.pyc`) → `marshal35.py` + `dis35.py`; Lua 5.3 (`*.lua`, text) → read it; DXBC
(`data/shaders/cache/*.fxo`) → `FxoEffect`/`DxbcShader`, source `data/shaders/fx/*.fx`; V8 JIT (CEF resources) →
read the JS. Consequences: a name in a `.pyc` is a bytecode constant, not proof the exe registers it (the benchmark
script names `loadSession`, the binding never does); a `.fxo` is bytecode + compile-time defines (`hash2` = source
bytes, `hash3` = variant; the 18 bytecode-less families are descriptions); a shipped cache can be stale against its
source (hash2 mismatches, stale `.pyc`).

Strings by raw scan: **110,261** = 106,433 ASCII + 3,828 UTF-16LE — a name search must cover both encodings.

---

## 2. Functions, names, call graph, classes, decompiled corpus

### 2.1 Population and names — CONFIRMED (generated listings stay as files)

| population | count | source |
|---|---:|---|
| `.pdata` `RUNTIME_FUNCTION` entries | **279,568** | PE directory 3; one row each in `engine/engine-functions.tsv` (8,456,681 B; address, size, section, named, names, `fan_in`, `fan_out`) |
| split | `.text` 270,709 (77,082,168 function bytes = 93.3% of 82,608,128) / `.text1` 8,859 (4,218,679 B = 1.3% of 320,849,349) | ENGINE-FUNCTION-INVENTORY §6 |
| Ghidra-defined | 213,148 (`207,710` `.text`, `5,438` `.text1`) in `ghproj_claude`; 213,160 (207,722 / 5,438) in `ghproj_corpus`; every stored body 1 byte | §2.5 |
| log-string symbols | **2,866** → **546** classes → **23** namespaces; **2,851** resolve to a `.pdata` function (`engine/engine-tree.tsv`) | ENGINE-TREE §4 |
| named addresses | 3,686 carry 4,575 labels; 449 carry several (max 152 at `0x1400010b0`, §5) | includes exports/stubs, hence > 2,866 |
| reliability | 3,114 functions with exactly one name; 446 `shared(N names)` (registrars / ICF folds) | |

A name means "this function references that log string", not "is that method". Check:
`rd3d::CTerrainIsland::SerializeBinary` → `0x141dd6890` (size 5,075, 2 callers / 39 callees), the address decompiled
in `ANNO1800-07-ISLAND-DOCUMENTS.md`. Listings: `engine/ENGINE-TREE.md`, `engine/ENGINE-FUNCTION-INVENTORY.md`,
`engine/engine-tree-labeled.tsv`.

**`.text1` coverage** (INFERRED reading): `.pdata` describes 4.2 MB of 320,849,349 B; 316.6 MB has no unwind record.
Code, not ciphertext: entropy 6.91 b/B, `E8` 0.22% / `C3` 0.92% (`.text` 1.88% / 0.52%), mid-section prologues
(`48 8d 64 24 f8` `lea rsp,[rsp-8]`, `48 89 04 24` `mov [rsp],rax`). Obfuscation vs VM vs compile flag: OPEN.

### 2.2 Whole-population direct-call graph — CONFIRMED (two independent scanners)

Edge = `E8 rel32` with source inside a `.pdata` body and target exactly a `.pdata` start.

| item | value |
|---|---:|
| `E8` sites (`.text`+`.text1`) | 2,251,851 (1,572,460 inside a body) |
| mapped calls | **1,155,392** (`.text` 1,140,910 / `.text1` 14,482) |
| unique edges | **761,622** (749,470 / 12,152) |
| callers ≥1 | 211,034 (205,509 / 5,525) |
| called ≥1 / never | 105,742 / 173,826 (62.2%); 55,621 with zero in and out |
| unmapped in-section targets | 18,315 (17,578 / 737) |
| `E9` sites / unique edges | 1,040,300 / 16,310 (not merged) |
| named graph `engine/engine-callgraph.tsv` reproduced | **2,557 / 2,557** |

Out-degree: 0 → 68,534; 1-4 → 147,289; 5-16 → 51,355; 17-64 → 11,172; 65-256 → 1,174; 257+ → 44.
Top fan-out: `0x14120dfb0` 4,692; `0x141feb9b0` 1,856; `0x14289b820` 1,469; `0x14295c590` 1,235 (`phoenix::Color`,
shared); `0x142998ed0` 1,188; `0x141ff4d70` 1,033; `0x140323660` 1,026; `0x144257690` 897; `0x14126ea80` 854;
`0x142436370` 835; `0x1417dc170` 746; `0x141250dc0` 655; `0x141072e70` 603; `0x1411b7bd0` 555; `0x142871d40` 518;
`0x1441b0ea0` 483; `0x1417e8900` 476; `0x142869900` 468; `0x140acd770` 468; `0x1448f5e80` 466
(`JobManageConnection::checkMessageAvailability`).
Top fan-in: `0x14004f460` 33,701 (110-byte body); `0x1443e9a48` 31,950; `0x14004f180` 23,240; `0x1440a8750` 23,207;
`0x1443d5968` 21,397; `0x1443d6014` 20,609; `0x1443d5fb4` 20,608; `0x1443d81d4` 19,580; `0x1440aae10` 15,228;
`0x140139810` 14,476; `0x1400f2a10` 14,339; `0x1400f2a70` 14,339 (`cpp_function::cpp_function`); `0x14408af60` 14,251;
`0x1449979e0` 12,397; `0x14004f950` 12,081; `0x1443d5e74` 11,790; `0x1443f7284` 11,758; `0x14004ee50` 10,957;
`0x1443d8d00` 10,766; `0x140a119f0` 10,390. Hubs: `engine/engine-callgraph-hubs.tsv` (top 1,000).

Second scanner (separate code): 1155392 sites / 761622 edges; spot checks equal: `0x1443e9a48` 17,201/2,
`0x1443d5968` 15,167/3, `0x141dd6890` 2/39, `0x1400f2a70` 11,141/25, `0x141c363d0` 0/6. Against the named graph: fan-in
1,403 checked (1,152 equal, 251 higher, 0 lower); fan-out 1,190 (4 equal, 1,186 higher, 0 lower).
Limits: no indirect/vtable calls, no jump table `0x141c53648`; fan-in 0 is not dead code.

### 2.3 RTTI and vtables — CONFIRMED (bytes; 25-row re-reads per table matched)

`TypeDescriptor { void* vftable; void* spare = 0; char name[]; }`; locator x64 `+0 signature = 1, +4 offset, +8
cdOffset, +12 pTypeDescriptor, +16 pClassDescriptor, +20 pSelf` (RVAs); vtable `qword[-1] = locator`. Block in
`.xtext` (16.3 MB, zero `.pdata`), contiguous `[locator][slots…]`. Slot = pointer into `.text`/`.text1` (counting
`.xtext` gives 19+ for `CMessageQueue`).

| item | count |
|---|---:|
| TypeDescriptors | **30,000** = `.?AV` 28,122 + `.?AU` 1,715 + 163 other |
| locators (`pSelf` ok 24,963/24,963) / vtables | **24,963** / **24,963** |
| classes owning a vtable | **22,427** (2,040 with >1, max 9) |
| slots | **240,052** (max **422**) |
| descriptors without vtable | 7,573 |
| vtable followed by next locator | 23,903 (984 not, 76 by zero) |
| vtables with named slot / named slots | 237 / 329 |

Slots: 3 → 5,493; 10 → 5,269; 6 → 3,438; 4 → 2,176; 5 → 1,486; 9 → 1,449; 1 → 1,087; 2 → 936; 15 → 586; 12 → 214;
8 → 192; 11 → 181; 48 → 150; 16 → 140; 7 → 132. Largest: `.?AVBFNI` `0x145340f88` 422; `.?AVBFMN` `0x145341cc0` 422;
`.?AVGDL` `0x14532e620` 348; `.?AVBEMS` `0x14532f108` 348; `.?AVFWT` `0x14532c718` 320; `.?AVBEMK` `0x14532d298` 320;
`.?AVGDZ` `0x145411488` 284; `.?AVBNKJ` `0x145411d70` 284; `.?AVFWJ` `0x145313718` 282; `.?AVBCZH` `0x145313ff0` 282.
Most-reused targets: `0x14004ee00` 36,625 (`_guard_check_icall`, 1-byte `ret 0` outside `.pdata`); `0x1400783c0`
12,391; `0x140068c00` 8,816; `0x1400fb630` 7,268; `0x1443d7da0` 6,200; `0x14004eb10` 4,560; `0x140559d50` 4,227;
`0x1423f1e40` 4,130; `0x140056210` 2,959; `0x14006b010` 2,650; `0x14006abe0` 1,858; `0x140be8710` 1,519.

Cross-check: `0x1451f1a60` (`rd3d::CMessageQueue`) = `.?AVZED`, 11 slots (= Ghidra); `0x1451fb550` 9; `0x1451fa460`
15; `0x145206d78` 18; `0x145207208` is not a start but slot 3 of `0x1452071f0` (28 slots).
Named bridge: `.?AVVIS` `0x145149380` 26/7 slot 17 `0x1410e8fe0` `rdgs::CLogisticNode::ReserveStorageSpace`; `.?AVRSN`
`0x14514bdb0` same; `.?AVSQR` `0x14510a298` 11/6 slot 1 `0x140bac430` `rdgs::CEventRouter::OnSessionEvent`; slot 15
`0x1410efaa0` `rdgs::CLogisticNode::OnPrepareSendTransporter` in `.?AVRSY` `0x1450f4048`, `.?AVSJQ` `0x145106cc0`,
`.?AVVIS` `0x145149258`, `.?AVRSO` `0x14514b960`, `.?AVRSN` `0x14514bc88`, `.?AVSJV` `0x14514bff0` (36/4); `.?AVSJV`
`0x14514c118` 26/4; `.?AVVHU` `0x1451484d8` 52/4 slot 2 `0x14108fdf0` `rdgs::CPropertyMonument::Init`; `.?AVSEV`
`0x145104c80` 32/3 `0x140ab9890` `rdgs::IIncident::OnStop`; `.?AVEAQ` `0x14514b7c0` 6/3 `0x1410fa110`
`rdgs::CTrain::HandleNextWaypoint`; `.?AVZFP` `0x1451f3b70` 31/3 `0x141d44780` `rd3d::CDevice3D12::Create`; `.?AVBAEM`
`0x1452a0610` 21/3 `0x141f640f0` `Settings::GameSettings::SetVersionInfo`. Codes from ≥2 slots (annotation): `ZFP` =
`rd3d::CDevice3D12`, `SQR` = `rdgs::CEventRouter`, `VIS`/`RSN` = `rdgs::CLogisticNode` (`engine/engine-vtable-names.tsv`).
Files: `engine/engine-rtti-types.tsv`, `engine/engine-vtables.tsv`. Names are four-letter codes (`.?AVBZD`, `.?AVNCM`).

### 2.4 Class hierarchy — CONFIRMED

`locator+16 → ClassHierarchyDescriptor { u32 signature=0; u32 attributes; u32 numBaseClasses; u32 baseArrayRva; }`;
`BaseClassDescriptor { u32 tdRva; u32 numContainedBases; i32 mdisp; i32 pdisp; i32 vdisp; u32 attributes; }`;
`base[0]` = self (validated, 22,427 accepted). 38,493 unique edges; 667 roots; 10,808 one base; 10,952 2+; max 17;
2,536 extra base-subobject vtables. Depth 0 → 667, 1 → 16,647, 2 → 3,600, 3 → 935, 4 → 401, 5 → 66, 6 → 24, 7 → 13,
8 → 14, 9 → 10, 10 → 11, 11 → 11, 12 → 12, 13 → 4, 14 → 6, 15 → 6. Largest bases: `BCBW` 4,421; `BCBV` 4,402; `NJF`
3,720; `NCS` 1,913; `FXH` 1,434; `FXI` 1,174; `BAQQ` 928; `BBYG` 712; `NTC` 648; `NTD` 647; `NTB` 621; `OHA` 535.
Depth 15: `BFQV`, `BFQK`, `BFRE`, `BFQR`, `BFRJ`, `BFRC` (chains via `BFQY`/`BFTE`/`BFTM`/`BFTB`/`BFTC`,
`BFQJ`/`BFRA`/`BFRI`/`BFRB`/`BFTH`/`BFTT`, `BFQU`/`BFQX`/`BFQS`, then `BFTJ` → `BFTK` → `BFSZ` → `BFTA` → `BFTF` →
`BFTG` → `BFTD` → `GCS` → `BFJX` → `GCA` → `BBYG` → `FXH`). File `engine/engine-class-hierarchy.tsv`.

### 2.5 Decompiled corpus (`ghproj_corpus`, 2026-11-08) — CONFIRMED counts

All **213,160** Ghidra-defined native functions as C; native only (`.pyc`/`.lua`/`.fxo`/V8 excluded:
`src/IslandEditor.Sequence/IslandReferenceAudit.cs:290`, `IslandReferenceAudit.cs:277`; `FxoEffect`/`DxbcShader` in
`src/IslandEditor.Formats/Effects/`). Project `%TEMP%\opencode\annore\ghproj_corpus` cloned from `ghproj_anim`,
`x86:LE:64:default`, functions/symbols 213,160 / 214,522; `.text` 0x140001000..0x144ec8fff, `.text1`
0x14682d000..0x159a29fff; `.pdata` begins that are Ghidra entries 213,112, not 66,456 (§C row 3); Ghidra functions
without `.pdata` 48. `instructions 0`, stored bodies 1 byte; the decompiler follows flow. Chunk 00 (9,032 functions):
median 35 lines, p10/p25/p75/p90/p99 11/19/80/159/601, largest 14,606 (`FUN_140323660`), 0 blocks ≤6 lines.
Names: 475 non-`FUN_` (194 mangled, 281 plain, e.g. `ProcessRenderMessage` `0x141c46150`, `RecordQueue_Dispatch`
`0x1402aa9b0`), 212,685 `FUN_`; 1,157 defined strings, `scope_strings 0`. Spot check `0x141c42170` (`ExecutePassList`)
= loop `param_2+0x10 .. param_2+0x18`.

Pipeline: `q_funcs.py` → `functions.tsv`; `make_chunks.py` (24 windows of 9,032, last 5,424); `run_chunks.ps1` →
`ghidra.ps1 --project ghproj_corpus dumpall <out>\chunk-NN.c range <frm> <to> --quiet`; `build_index.py` (headers
`// ==== <address>  <name>  (<stored body bytes> bytes)`, address without `0x`, strict UTF-8, CRLF, no BOM).
Chunks (range, C bytes, dump s, failed): 00 0x140001000..0x14039dbdf 21796845 0 0; 01 0x14039dbe0..0x1406c335f
20250516 174 0; 02 0x1406c3360..0x140ab7c0f 24224073 248 1; 03 0x140ab7c10..0x140f2455f 26068151 277 2; 04
0x140f24560..0x14136a31f 25937774 280 0; 05 0x14136a320..0x1417e64ef 27849768 260 1; 06 0x1417e64f0..0x141c8fb0f
29252219 323 1; 07 0x141c8fb10..0x1420b059f 23788669 219 0; 08 0x1420b05a0..0x14241c60f 21336078 151 0; 09
0x14241c610..0x1427cd87f 24714821 191 0; 10 0x1427cd880..0x142a1d39f 12278217 106 0; 11 0x142a1d3a0..0x142cae12f
12128764 96 0; 12 0x142cae130..0x142fc9f1f 17031061 128 1; 13 0x142fc9f20..0x14335d30f 20217386 130 0; 14
0x14335d310..0x143711e2f 20998731 133 0; 15 0x143711e30..0x143ac8f8f 21006496 151 0; 16 0x143ac8f90..0x143e5a5af
20177635 132 0; 17 0x143e5a5b0..0x1441d7c7f 21572756 142 0; 18 0x1441d7c80..0x1444e18ff 18260667 138 0; 19
0x1444e1900..0x14483d5df 18318316 122 0; 20 0x14483d5e0..0x144bf4eaf 21671483 160 0; 21 0x144bf4eb0..0x144d3742f
2842042 32 0; 22 0x144d37430..0x146855a5f 3207084 35 0; 23 0x146855a60..0x159a295b0 6673785 51 0; total 213160
functions, 461603337 B, 3681 s, 6 failed.

Coverage: 213,160 rows, 0 missing; 24/24 windows, 0 retried; 0 consistency problems; bodies 213,155 (213,154 + 1 in
`retry-failed.c`, 420,038 B); named 3,686/3,686 (3,128 symbol rows). No body: `141c46150` `ProcessRenderMessage` (60 s
timeout, 11,715 lines; `--timeout 900` recovers it); deterministic overlap failures `1408f1480`, `140b4e020`
(`0x140b4e4b6`/`0x140b4e4b5`), `140c77050` (`0x140c77606`/`0x140c77605`; bytes `e8 76 b6 71 ff`), `1415377d0`
(`0x14153825e`/`0x14153825d`), `142e20960` (`0x142e210d8`/`0x142e210d7`) — INFERRED computed branch.
Index `engine/engine-corpus-index.tsv` (`address`, `name`, `bytes` = stored size 1, `section`, `chunk`,
`line_in_chunk`, `symbol_count`). Corpus (not committed, 462.0 MB) `%TEMP%\opencode\corpus\all\`: `chunk-NN.c`,
`.c.index.tsv`, `.c.headers.tsv`, `chunk-NN.log` (`DUMPED=… FAILED=…`), `retry-failed.c`, `retry-failed.raw.txt`,
`functions.tsv`, `chunks.json`, `progress.log`, `coverage.txt`, `pdata.txt`, scripts `q_funcs.py`, `make_chunks.py`,
`run_chunks.ps1`, `build_index.py`, `pdata_check.py`, `retry_failed.py`, `q_retry.py`, `doc_table.py`. Dump 13:30:21 →
14:31:45; regenerate ≈61 min, `ANNO_JVM_MAX=4g`. Search: `ghidra.ps1 --corpus-dir "$env:TEMP\opencode\corpus\all"
grep "ProcessSessionCreate" --context 2` (`--limit`, `HITS=… FILES=…`); `grep "141c42170" --file …\chunk-06.c --addr`;
`rg -n --no-heading "SetGraphicsRoot32BitConstants"`; `Select-String -Path docs\anno1800\engine\engine-corpus-index.tsv
-Pattern "^141c42170\t"`. Apply types first (`tools/annore/apply_types.py`).

### 2.6 Reproduce

`ghidra.ps1 inventory`; `tools\annore\re\map_symbols.py`, `callgraph.py`, `full_callgraph.py`, `list_exports.py`,
`rtti_scan.py` (→ `rtti-vtables.tsv`), `rtti_publish.py`, `rtti_hierarchy.py`, `vtable_names.py`, `verify_tables.py`.

---

## 3. Values read from the exe

### 3.1 `tools/annore/engine_constants.py` (2026-11-24) — CONFIRMED bytes, 48/48 PASS

`FUN_141ec2550` loads seven static float tables, calls the water-manager ctor `FUN_141d157b0` at `0x141EC2633`; the
cbuffer fill `FUN_141daaf70` reads them as `sim[0..23]` (`water/ANNO1800-WATER.md`). Slices `data` (u32 at a VA) and
`code` (`mov … imm32`). Run: `& "$env:LOCALAPPDATA\IslandEditor\ghidra-py315\Scripts\python.exe"
tools\annore\engine_constants.py --json engine-constants.json` (`--slice effective`, `--slice defaults`); exit 0 only
when all match; JSON has exe name, **sha256**, image base, `name`, `u32`, `float`, `source`, `slice`.

| name | u32 | value | at |
|---|---|---|---|
| `ocean.patchScale` | `0x45800000` | 4096 | `0x14550F780` |
| `ocean.displacementScale` | `0x3B800000` | 0.00390625 | `0x14550F784` |
| `ocean.choppyScale` | `0x3FB33333` | 1.4 | `0x14550F788` |
| `ocean.perlinSize` | `0x40266666` | 2.6 | `0x14550F78C` |
| `ocean.perlinMovementSpeed` | `0x3E99999A` | 0.3 | `0x14550F7E0` |
| `ocean.perlinAmplitude0..2` | `0x420C0000`/`0x421C0000`/`0x42380000` | 35/39/46 | `0x14550F7E4..EC` |
| `ocean.perlinGradient0..2` | `0x40000000`/`0x400CCCCD`/`0x40266666` | 2/2.2/2.6 | `0x14550F1F0..F8` |
| `ocean.perlinOctave0`/`1`/`2` | `0x3EE66666`/`0x3E6B851F`/`0x3F8B851F` | 0.45/0.23/1.09 | `0x14550F1FC`/`0x14550D610`/`0x14550D894` |
| `ocean.waveSetA.amplitude/length/steepness/speed` | `3EA8F5C3`/`437A0000`/`3F800000`/`447A0000` | 0.33/250/1/1000 | `0x14550F830..3C` |
| `ocean.waveSetA.slot4` | `0x00000000` | 0 int (`mov dword ptr [rbp-9],0`) | `0x141EC25F1` |
| `ocean.waveSetB.amplitude/length/steepness/speed` | `3EB33333`/`44610000`/`3E99999A`/`447A0000` | 0.35/900/0.3/1000 | `0x14550F820..2C` |
| `ocean.waveSetB.slot4` | `0x0000000D` | 13 int (`mov dword ptr [rbp+0x17],0xd`; float would be `0x41500000`) | `0x141EC2603` |

`slot4` meaning NOT FOUND. Defaults slice: ctor stores at `0x141D157F2..0x141D1588C` (`mov dword ptr [rcx+disp], imm`)
— layout check only, overwritten by the caller. Contract: read `<game>\Bin\Win64\Anno1800.exe` read-only; VA → offset
(`.text` raw −0xA00, `.rdata` raw −0x1600); failure → null → `NOT FOUND` + `RenderOmission`; formulas
`cUVScale = 1/(sim[1]*sim[0])`, `cGridLen = 512/sim[0]`, `cTexelLengthX2 = 2*sim[0]/512`. Cannot load: per-frame
(`renderer+0x40`, `cUVBase`, `cLocalEye`), class 9, game data (`AmbientWater.cs`), Anno 117 region values
(`docs/anno117/`). New slice needs an independent check, never expected bits from the same run.

### 3.2 Data vs code ledger (2026-11-08, `tools/annore/re/exe_bytes.py` Capstone re-decode)

Origins: shipped data (`.a7m`/`.a7minfo`/`rd3d.data`, XML, `.cfg`, `.fx`/`.fxh`, `.fxo` defines) / code default (only
when the field is absent; label it) / code constant (cite the address).

Code defaults — CONFIRMED: `MaterialIDBlockSize` 4 `0x141c72ad3 mov r9d, 4`; `MaxMeshLevel` 8 `0x141c72b70 mov r9d,
8`; bake budget `CEngineSettings+0x164` `0x13600000` = 310 MiB `0x141c34f17 mov dword ptr [rdi+0x164], 0x13600000`
(overwritten, live 200 MiB); `+0x168` `0x1e00000` 30 MiB `0x141c34f21` (meaning OPEN); LOD bias `+0x16c` −0.3f
`0xbe99999a` `0x141c34f2b`; chunk budget `+0x170` 5 `0x141c34f35 mov r8d,5` → `0x141c34f3b mov dword ptr [rdi+0x170],
r8d` (now CONFIRMED); bake factor 1.4f `0x3fb33333` `0x141c7210e mov dword ptr [rcx+0x20], 0x3fb33333` (tier record,
doc places at `+0xb0`); `LightBoundToCamera` true, key `0x1450ff688`, field `+0x38`, read `0x140a6f905` `lea
r8,[rdi+0x38]` → `0x1400c4110`.
Ctor `0x141c34cd0` (0x1b8 B) block `0x141c34ef2`–`0x141c34f90`: `+0x154` 8 `0x141c34ef2`, `+0x158` 4 `0x141c34efc`,
`+0x15c` 4 `0x141c34f06` (Lighting tier fields; tier 1 6/2/2, tiers 2–3 8/4/4, `ENGINE-GRAPHICS-SETTINGS.md:260`);
`+0x160` 1 `0x141c34f10`; `+0x174` `0x01010101` `0x141c34f42`, `+0x178` `0x0101` `0x141c34f4c` (`BUMP/NORMAL/PARALLAX/
SELF_SHADOWING`); `+0x17c` 2 `0x141c34f55`; `+0x184` `0x01010101` `0x141c34f60`; `+0x188` `0x0101` `0x141c34f6a`;
`+0x18c` 7 `0x141c34f73`; `+0x190` `0x27100` (160,000) `0x141c34f7d`; `+0x194` `0x0101` `0x141c34f87`; `+0x198` vector
capacity 5 `0x141c34f90`–`0x141c3500e` (ViewDistance 0x58-byte records, `ENGINE-GRAPHICS-SETTINGS.md:263`).
Unnamed meanings OPEN. Primary: `ANNO1800-17-GRAPHICS-SETTINGS.md`.
Code constants: 512 at `0x1451fd3c0` (`0x00000200`) via `0x141da5a2a` → `0x141e09d10`; 0.45f `0x3ee66666` at
`0x14550d6c8` = 0.449999988 (shadow 4→3 partition); 0.5f `0x14550d700`; 240.0f `0x43700000` `0x14550de54`; 4096.0f
ocean (§3.1, §C row 5). Data that looks like code: shadow far 800 `data/shaders/fx/shadow.fx:450`; 512 also a `.fxo`
define; `GRAV_ACCEL` 981, `BRDF_SHADOW_SAMPLES` 6 in `.fxh`. No default: `Terrain/Version` must be 2 (`0x141dd6f79 cmp
r14d, 2` / `0x141dd6f7d jne 0x141dd7c2b`). `terra_01.xml` UTF-16 `0x1451f5710` read `0x141dd6ffb` → `0x141dd7006` →
`0x141dd7020`. Serializer omits default-equal fields (`0x14009db44` → `0x140054040`): 98 of 301 islands lack
`MaterialSetFileName` = the `terra_01.xml` ones. Traps: 310 MiB/1.4f → 1068 slices vs shipped 200 MiB/1.55 → 763
(`LIVE-READ-2026-11-07.md:13`); `ActiveMapRect` unread (C15); `1 = Model` refuted (§4). Reproduce: `exe_bytes.py $exe
0x141c72ad3 0x141c72b70 --disasm 2`, `0x1451fd3c0 --u32`, `0x14550d6c8 0x14550de54 --f32`, `0x140a6f7a0 --disasm 260`.

### 3.3 Graphics option tables — CONFIRMED, primary `ANNO1800-17-GRAPHICS-SETTINGS.md`

Preset enum `0x145e64f08` (Low…Custom); names `0x145f046a0` (13: Water, Lighting, Shadow, Terrain, Texture,
Anti-Aliasing, SMAA, Shader, PostEffects, VSYNC, Object, ViewDistance, FSRUpscaling); max `0x1451e3780`
`2,3,4,2,2,3,1,2,1,1,4,4,5`, aligned with `CEngineSettings+0x4c+4*i` (clamp `[r13+rsi*4+0x51e3780]` at `0x140a706c1`,
dump `0x141cd13c0`, applier `0x141c35770`). `assets.xml` `SettingsMenu` `GraphicSettings` 19 controls: 12/13 map with
max = choices − 1; FSRUpscaling 5/5 OPEN; SMAA no control; Crowds/Feedback ini only. AA max `min(3,
ViewDistanceTierCount − 1)`. Presets from client config `0x140a6f7a0 → 0x140a70580` (`param_2[3]` direction);
sentinel `0x7fffffff` → highest tier; `0x140a6de00`/`0x140a6e4d0` no file write. SSAO `NUM_DIRECTIONS`/`NUM_STEPS`/
`KERNEL_RADIUS`/`USE_ADAPTIVE_SAMPLING` 8/4/4/1 vs 6/2/2/0; Texture `+0x180 = 2 − tier`; PostEffects `+0x184…+0x189`;
`FeedbackQualityLevel`. `engine/engine-settings-apply.tsv`.

### 3.4 Other summaries (primary docs elsewhere)

- `.fxo` (`ANNO1800-06-SHADERS-FXO.md`): hash1 `1322b0adf14ac311be950389d1a13dc9` in 56,832; hash2 MD5 80/89, 55,104
  (96.96%); 1,728 = 18 families × 96 bytecode-less (1,976–30,408 B); hash3 `MD5(stem|variant|GlobalDefines|LocalDefines)`
  on 2,976 / 30 families, 52,128 OPEN; MD5 `0x144416a40`/`0x144416a90`/`0x1444168e0`, producer `0x141e99c20`, name
  `0x141e99d80`; TLV `0x8001`/`0x8002`/`0x8008`/`0x8007`; `FUN_141e9a040`; `FUN_141e97d00`. `engine-shader-families.tsv`,
  `engine-shader-cache.tsv`.
- Bake (`ANNO1800-10-…`): `cBakedDiffTexArray` `0x145201eb0`, `cBakedNormalTexArray` `0x1452019d8`, `cBakedSpecTexArray`
  `0x145201e80`, `cBakedHeightTexArray` `0x145201e98`; RTT names `0x145f04c68`–`0x145f04c78`; `TERRAIN_BAKED_TEX_SIZE`
  `0x145200718` from `RegisterTerrainTechnique` `0x141da5990` (598 instructions); `psBakeSplat` (`cbPerFrame` 752 B,
  `cbTerrainBaking` 256 B), `psBakeGritSplat`, `vsGenerateMip`/`psGenerateMip`, `csCompressBC1`, `csCompressBC4`;
  `terrain_baking.fx:27-51`.
- Readers: FileDB `0x140098ec0…0x14009dca0`, walker `0x140098930`; `0x141dd11e0`, `0x141dd8730`; `.tmc` `0x141ddcbe0 →
  0x141ddbe80 → 0x141e14700 → 0x141e280e0 → 0x141ddecd0` (`0x141e238b0` write side); `.dds` `0x141db9090`; header
  `0x141dd6890`; `rdgs::CSessionLoaderJob::Execute` → `0x14072f8c0` → `FUN_1411762d0` → `0x81`/`0x83`/`0x85`,
  `session+0x2d0`, `CGameSessionLoader` slot 12 `0x1403654e0` → `FUN_1400ca070`; grammar `0x14008eb40`, `0x14008c860`;
  material set `0x141d0a860`. Strings only: `0x145050dd8`, `0x1452a1048`, `0x145053110`, `0x1452010a8`, `0x145112590`,
  `0x145112930` (`rdsdk::CInOutBinary::ReadFromFile`, `…LoadResourceDirectImpl`, `rdsdk::CZipArchive::Open`,
  `rd3d::CSession::LoadIsland`, `…LoadBinaryAdd`, `rdgs::CGUIDVariation::LoadFcFile`). Tools: `CToolOneManager`
  `0x145077d30`, `CGameToolOneDataHelper` `0x1450fef18`, `Scenario3_Editor` `0x14506df50`, `0x1450d6218`, `0x1452f3258`,
  `OpenBuildTools` `0x145079580`.

---

## 4. Public sources cross-check (ENGINE-PUBLIC-CROSSCHECK, 2026-11-08) — secondary sources only

A public claim can only **corroborate** a local value or **raise a question**; the local reading wins. Subject
primaries: `.cfg`/decals/ShaderID → `ANNO1800-03-CFG-OBJECT-CONFIG.md`; water → `water/ANNO1800-WATER.md`; island
documents → `ANNO1800-07-ISLAND-DOCUMENTS.md`; vegetation → `ANNO1800-11-VEGETATION.md`.

Sources: S1 Thomas Poulet, *Anno 1800: Frame Analysis* <https://blog.thomaspoulet.fr/posts/anno-1800-frame-analysis/>
(RenderDoc, 2025-08-16; the only GPU-level observation, unknown build/settings); S2 Ubisoft Mainz *DevBlog: The Anno
Engine* <https://www.anno-union.com/devblog-the-anno-engine/> (2021-11-03); S3 *DevBlog: Fire and Destruction*
<https://www.anno-union.com/devblog-fire-and-destruction-the-job-of-a-technical-artist/> (2026-05-21, **Anno 117**
vertex animation, two animation textures; 1800 ships `data/shaders/fx/model_vertex_anim.fx` — name agreement only);
S4 anno-mods *Modding Guide* <https://anno-mods.github.io/modding-guide/> (`Edit-Island-Meshes`, `Mesh-Height-Maps`,
`particles`, `fc-files-guide`); S5 PCGamingWiki <https://www.pcgamingwiki.com/wiki/Company:Ubisoft_Mainz>; S6 *DevBlog:
Island creation* <https://www.anno-union.com/devblog-island-creation/> (2018-01-25); S7 Scherzinger, GDC 2026
<https://gdcvault.com/play/1035731/All-Rays-Lead-to-Rome> (**Anno 117 only**, `docs/anno117/23-PUBLIC-SOURCES.md`);
S8 **Blender-Anno-1800** addon (`io_annocfg/anno_objects.py`, `io_annocfg/operators.py`,
<https://github.com/anno-mods/Blender-Anno-1800>); S9 Simon Schreibt, *Anno 1800: Shadows of Beauty*
<https://simonschreibt.de/gat/anno-1800-shadows-of-beauty/> (2025-02-12).

Corroborated (same number, two methods):

| # | public claim | local counterpart | verdict |
|---:|---|---|---|
| C1 | terrain node array **763 slices of 512×512** | live `array+0xb2` = 763 on four arrays, `trunc(209,715,200 × 1.55) / 425,984 = 763.08 → 763` (§7.3) | exact; local supplies budget `settings+0x164` 200 MiB and factor `+0xb0` 1.55 (strongest item) |
| C2 | 512² bake, 128² compress | `RENDER-FEATURE-INVENTORY.md` | agrees |
| C3 | `MAX_POINT_LIGHT_COUNT 2048`, `MAX_SPOT_LIGHT_COUNT 1365`, 2/3 `float4` per light | shipped `functions_lighting_base.fxh` (`archive/testings/RD3D-CLASSES.md:404-405`) | exact |
| C4 | clustered forward (`LightClusterBuffer`, `LightIndexTex`) | `NUM_LIGHT_CLUSTERS_X 32`, `_Y 16`, `_Z 16` (`RD3D-CLASSES.md:391-393`); `cLightClusterBuffer` loops | agrees |
| C5 | sky cubemap 64×64, mips 32/16 | `RTT_SKY_CUBEMAP` kind 5 | agrees |
| C6 | material map `R32_UINT` bitfield | `MaterialIDs2`/`MaterialAlphas2` one `R32_UINT` per block, 6 slots × 5 bit, `/31.0` | agrees |
| C7 | scene colour `R16G16B16A16_FLOAT`, 4× MSAA | `g_ColorInput`; "AA is MSAA only" | agrees |
| C8 | forward + depth prepass (depth, normals, stencil) | pass inventory | agrees |
| C9 | two shadow cameras packed vertically in one atlas | one 2048×2048 map, `cShadowPartitionDivision[4]`, 2–3 active by sun angle (1–5 possible) | consistent, not identical |
| C10 | UI is Phoenix | §5 registry; `phoenix_gui` 55 runtime variants | agrees |
| C11 | bake = ground layers then decals | pass list `Terrain (Z Pre-Pass)`, `Decals (Z Pre-Pass)`; ten bake techniques | agrees in order |
| C12 | FFT large + small waves, small 512×512 `XZ`/`Y`, local 2048×2048 | per-cascade FFT, `32×32` stages, indirect draw | agrees on split; 2048/512 not recorded locally |
| C13 | SSAO quarter res, separable blur, async compute | compute chain | agrees |
| C14 | World Machine base, construction/harbour areas, mining slots, vegetation in engine (S6) | `ConstructionArea` field, mining `.cfg`/`.rdm`, prop sets | agrees; strings differ |
| C15 | pan324 `anno1800_seedfinder` reads `.a7minfo` `ActiveMapRect` as `x0, y0, x1, y1` | **301/301 decoded** (`engine-a7minfo-activemaprect.tsv`): interleaved valid on 301, split `x0,x1,z0,z1` invalid on 142; **252/301 (83.7%)** smaller than the map, 49 full; e.g. `moderate_battlesite_01` 256×256, rect `56 64 208 200` → 152×136 at (56,64) | order proven; the audit's `<4i x0,x1,z0,z1>` wrong; the viewer **reads** it (`IslandCatalog.Entry.ActiveMapRect`, printed by `--list-islands` and the session line since 2026-11-29); framing with it is still open |
| C16 | sun relative to camera, shadows left→right, menu toggle (S9) | `RenderEngine.LightBoundToCamera = true`, `+0x38` default 1; `cLgtCamBoundActive`/`cLgtDirectionBound`; live azimuth rule (§7.2) | agrees; S9 gives the reason |

1068 vs 763: ctor `0x13600000`/1.4f → 1068; live 200 MiB/1.55 → 763 (`LIVE-READ-2026-11-07.md:13-16`); the viewer
uses the quotient, never a literal.

Open leads (do not adopt): O1 stencil classes Default `0x00`, Building pad `0x10`, Building water `0x11`, Boat `0x01`,
3D icons `0x88`, Sea `0x04` — check `OP_SETSTENCILREF` near pass table `0x141c389b0` (most useful); O2 ~10–11 layers per
tile vs 6-slot rule; O3 diffuse "most likely BC7" (normals `TerrainCompress.NormalTexBC5` known); O4 ~500 UI
`DrawIndexedInstanced`, nine-slicing, SDF text; O5 `ParticlePerConfigData` (128 types), `ParticlePerConfig`,
`ParticlePerDrawCall` (512 systems), `ParticleBornTex`, `ParticleColor/Position/Rotation/ScaleTex`, `ParticleMovieTex`;
O6 post 7 draws (bloom extract, blur H/V, resolve + tone map + composite, LUT); O7 compute frustum culling +
`ExecuteIndirect` per instance; O8 8K tint + 8K grit (local tint `2048` at WS 64 … `8192` at WS 768); O9 closed → C15.

Not settled publicly: hash1 `1322b0adf14ac311be950389d1a13dc9`; `LocalDefines` (52,128 + all 81 runtime `.fxo`);
function boundaries/vtables/offsets; the 18 bytecode-less families; `.ctt`/`.tmc` semantics
(`reference/decoded/native-islands/tools/` describe shape only).

Priority leads (§5 of the source), in brief:
- **`.cfg` decals / ShaderID** (full trace `ANNO1800-CFG-DECALS.md`): pass 4 `Decals (Z Pre-Pass)` object `0x141c39340`
  → body `0x141ccdf00`; shaders `decal_terrain.fx`, `decal_pbr.fx`, `prop_decal.fx`, `prop_decal_detail.fx`,
  `ENABLE_CLUSTERED_DECALS`; Decal Detail ×240 (`DAT_14550de54`). Population **7,927 `.cfg`, 0 failures, 6,850 with
  `<ShaderID>`, 13 ids**, **156,481,998** bytes (= `FORMAT-INVENTORY.md`); `engine-cfg-shaderid.tsv`. `ShaderID 2`: 165
  in 163 files — glass (`cGlassReflectivity` 0.653 markethall / 0.800 pedestriancrossing) and `Terrain-Baked` decals
  (`cDiffuseOpacity 0.3`, `HEIGHT_MAP_ENABLED`, `NORMAL_ENABLED`, `ARCTIC_SHADING_ENABLED`, `ICE_SNOW_ENABLED`). DECAL
  nodes (2,570 files, 3,573 nodes): `Terrain` 3,497 id 1 via `decal_pbr.fx`; `Terrain-Baked` 67 id 2 into the bake
  (`vsBakeDecal`/`psBakeDecal`); `Vehicle` 7; `Projected` 2. Unmapped id `4` (16 files) →
  `GameObjectShaders.For` null → `UnknownShader`; id `5` (474 files) is mapped to `Cutout` since
  2026-11-29 (evidence: `quay_system_02_element_02_var_02.cfg`'s second MODEL is `<ShaderID>5`,
  `<VertexFormat>P4h`, `CUT_OUT_WATER 1`, no texture keys, `ObjectConfig.cs:23-25`). Viewer
  `GameProfiles.cs:24-36` vs addon: 0 Cloth=Cloth;
  1 Model vs **Decal** (viewer refuted: 3,463/3,503 id-1 use `P3f_N3f_G3f_T2f_T1f_T1f_T1f`); 2 Glass; 4 — / MineCutout;
  5 Cutout / Cutout (viewer mapped 2026-11-29); 6 TextureAtlas vs Destruct (viewer confirmed, `airship.cfg` `TEXTURE_ATLAS_ENABLED=1`); 7 Water/Liquid;
  8 Model/Default (5,627 files); 9 Flipbook; 14, 16, 17 Interface; 18 LowPoly/Mockup. `HARDCODE-CORE.md:71` calls the
  table "project decoding". Guide: `guides/clothes.md:91` id 0 cloth, `guides/rdm_animations.md:340` id 8 model.
  `(ShaderID, VertexFormat)` over **27,588** blocks, 36 pairs (`engine-cfg-shaderid-vertexformat.tsv`): 0 `P3f_N3b,T2f`
  1,258/1,263; 1 unpacked 3,463/3,503; 2 packed 86 + unpacked 67; 4 `P4h` 15/16; 5 `P4h` 472/575; 6
  `P4h_N4b_G4b_B4b_T2h` 602/619; 8 same (+ `_I4b`) 13,957 + 6,461. A correct map keys on the pair.
- **`.rdp`**: guide + `FileDBReader-3.0.3/FileFormats/rdp.xml` agree (`P_Starts`/`P_Ends` `UInt16`, `P_Materials`
  `Byte`, `T_Positions` `Int16` −32767..32767 → −1..1 × Extents, `T_Rotations` 0..255 → 0..360°, `T_Scales` → 0..1 ×
  MaxScale, `T_Colors` **BGRA** (the VSCode `<ColorARGB>` is a re-ordering); ticks `Σ (P_Ends − P_Starts) % FrameCount +
  1`, relative to `<Center>`; `TotalTickCount`); **307 `.rdp`, 54.7 MB**, first bytes `<FrameCount>141</><FrameTime>33.333332</><Looped>1</>`;
  lead until tested on all 307. Primary `ANNO1800-22-UNREAD-FORMATS-SOUND.md`.
- **Rivers**: public nothing; local 536 river paths / 114 islands, 6 lake paths; `WaterInfos`/`WaterFlow`/`RiverGrid`
  301/301; correction: `0x141e42270` is the *Render Inland Waters* pass body (pass 46, consumer; `BeginTerrainTechnique`
  3/4/5 over `[0x1462bc7b0 + (i+2)*0x18]`), not the builder.
- **Two 800s**: ocean patch `cOceanPatchLength` = 4096.0 (`ENGINE-WATER-IMPL.md:167`); shadow `800` `shadow.fx:450`;
  `WaveSize` = 800 in `<Water>` of `data/config/engine/ambientsettings/local/moderate_01.xml` (per-ambient data, at
  `ambientsettings +0x148`, likely wind speed, OPEN). Defect: `TerrainBuilder.Ambient.cs:155` labels
  `water.wave.patchLength` ← `<WaveSize>` and `:157` derives `water.wave.period` = `sqrt(2π·WaveSize/g)`. Anno 117
  `WaveSize 5.02` (`docs/anno117/05-CONFIG.md`) not carried.
- **Ground cover**: `.tmc` `//GroundObjects/None/FileName` → `data/graphics/props/terrain_props/vegetation/grass/flowers/_moderate_0N.prp`
  (`_jungle_0N.prp`); record `{FileName, PositionsXZ, RotationsY, Coverages}`; 502 instances on
  `moderate_3rdparty06_01`; "authored, not procedural" overclaimed — procedural pass OPEN. Two authored channels:
  `rd3d.data` `PropGrid` (`<FileNames>` + `<Instances>` `<Index>`, `<Position>`, `<Rotation>`, `<Scale>`,
  `<AdaptTerrainHeight>`) and `GroundObjects`. Third, procedural-looking: DECAL `DetailTemplateFileName`,
  `DetailDensity`, `DetailAlphaRef`, `DetailColorKey`, `DetailColorTolerance`, `DetailScaleRange`.
- **Island data model (S4, `external/modding-guide-1800`)**: `gamedata.data` `GlobalAmbientName`
  (`south_america_caribic_01`, `DLC03_01`), `VegetationPropSetName` (`Colony`, `Arctic`); `rd3d.data` `GridWidth`,
  `GridHeight`, `MaterialSetFileName`, `TintsMap`, `ActiveMap`, `WaterInfos`, `WaterFlow`, `PropGrid`; material set
  `data/config/engine/material_sets/<region>_01.xml` (`GritDiffuseTexture`, `CliffDiffuseTexture`, `CliffNormalTexture`,
  `SubSurfaceTexture`, `GritTiling 8`, `GritAlphaSharpness 10`, `GritSlope 0.1`; per material `ID`, `Type`, `FileName`,
  `Repetition`, `AlphaSharpness`, `GroundType`, `ObjectFileName`, `GritEnabled`, `GritDirection`, `GritSlopeThreshold
  0.2`); map template `.a7t` + `.a7te` + `.a7tinfo`, `<MapTemplate>` `IslandSize`, `TemplateSize`, `TemplateFilename`,
  `TemplateRegion` (`Colony01`), 66 templates. Ordering contracts: material `<ID>`/list order is the mesh-to-material
  contract; `PropGrid/FileNames` order is the `Instances/Index` contract. `.ifo` dummies: `harbourblock01` (≥5×5, `0..0.49`
  = 5, `0.5..0.99` = 6), `docklandsmodule01` (≥3×3), `slot_station` (river channel start, `BezierPath` /
  `StartPositionDummyName`), `mining_ground`/`mining_mountain` (`WorkAreaPath`), `MeshHeightMap` (building-level), tile
  `|x| = 0.5`.
- **Addon schema (S8)**: `.cfg` containers `Models`, `Clothes`, `Files`, `PropContainers`, `Particles`, `Lights`,
  `Decals`, `Sequences`; DECAL plane sized by `Extents.x/y/z`, placed by `ORIENTATION_TRANSFORM`; `TexCoords` = UV rect;
  example `decal_grass_single_01.prp`, `OnStreets`, `FadeDuration` 1000, `HasDetails`, `DetailMeshEmpty`. `PropGrid`
  instance: `<Index>67</Index>`, `<Position>153,76723 0,1976307 31,871208</Position>`, rotation stored `x,z,y,w` →
  `w,x,y,z` (`0 -0,92359954 -0 0,3833587`), `<Scale>0,6290292 …`, `<Color>`, `AdaptTerrainHeight` absent → `Flags` 1 =
  adapt; comma decimals. `BezierCurve` knots `p`/`i`/`o` (building-level). Addon `CoarseHeightMap` = `data/8192*32`
  ("not sure") — ours (trunc/ceil on 372,736 nodes) is authoritative. Addon `1 = Decal` may mean `prop_decal`.

Next actions recorded 2026-11-08 (held source edits, not docs): fix `TerrainBuilder.Ambient.cs:155`/`:157`; viewer read
of `ActiveMapRect` (measurement done); port `Terrain` decals id 1; `.rdp` decoder on all 307; `GameProfiles.cs` update
(id 1, ids 4/5, id 2 split). Rule: a public observation alone never moves to §C1-list; record the address in the owning doc.

---

## 5. Storm / Phoenix module registry — CONFIRMED (three methods agree 155/155)

| item | value |
|---|---|
| builder | `FUN_1400010b0`, `.pdata` body `0x1400010b0..0x140001f74` (3,780 B), static initialiser |
| records | 155 × 16 B `{ u32 id; u32 pad; char* name }` at `rsp+0x20 … rsp+0x9d0` (frame `push rbp`; `lea rbp,[rsp-0x8d0]`; `sub rsp,0x9d0`; insert passes `lea r8,[rbp+0x8d0]` @ `0x140001f4e`) — **id first, name at +8**, RBP-relative |
| first record | `0x1400010c1 c7 44 24 20 00 00 20 41 mov dword [rsp+0x20], 0x41200000`; `0x1400010c9 48 8d 05 58 d6 04 05 lea rax,[rip+0x504d658]` = `0x14504e728` "Storm"; `0x1400010d0 48 89 44 24 28`; next `0x1400010d5 mov dword ptr [rsp+0x30], 0x41800000` |
| consumer | `FUN_140073db0` inserts each record |
| hash | FNV-1a 64 on the 4 id bytes `h = (h ^ b) * 0x100000001b3`, basis `0xcbf29ce484222325` (`0x140073e00`, prime `0x140073ddb`, pairs `0x140073e0a..0x140073e35`) |

Map fields (instruction-confirmed): `0x1462bd390` max load factor `1.0f` (`movss xmm0,[0x14550d868]` = `0x3f800000` @
`0x140001f25`, stored `0x140001f2d`); `0x1462bd398` sentinel (`new(0x20)` @ `0x140001ee6`, self-links `0x140001eeb`/`0x140001eee`,
stored `0x140001ef2`); `0x1462bd3a0` count (read `0x140073eb3`, guard `count == 0x07ffffffffffffff` @ `0x140073e7d`);
`0x1462bd3a8` buckets (`0x140073e46`); `0x1462bd3c0` mask 7 (`0x140001f0f`; `and` @ `0x140073e3c`); `0x1462bd3c8` count
8 (`0x140001f1a`). Array: `0x14005a420(&0x1462bd3a8, 0x10, sentinel)` @ `0x140001f48` (compare @ `0x14005a43f`,
alloc `n*8` @ `0x14005a469`, sentinel fill @ `0x14005a4d0`); 8 buckets of 16 B `{first, last}` (`0x140073e39 mov
rdx, rbx`; `0x140073e43 add rdx, rdx`; `0x140073e4d mov rax,[rcx+rdx*8+8]`). Insert: key at node `+0x10` (`cmp` @
`0x140073e5b`); duplicate **skipped** (`0x140073e61` → `0x140074008`, `add r14,0x10`); `new(0x20)` @ `0x140073e9e`,
`movups` @ `0x140073eab`; `count++` @ `0x140073f9b` stored `0x140073f9e` after splice `0x140073fa5..0x140073faf`;
rehash `0x140074070` @ `0x140073f1a` when `comiss` @ `0x140073f11` exceeds the factor, `ceilf((count+1)/max_load_factor)`
buckets (`ceilf` = `0x14499c1dc`). Destructor `0x144e738d0` registered @ `0x140001f6f` by `jmp 0x1443d5e74`
(`atexit`): `0x14005a200(&0x1462bd3a8)`, frees nodes, then the sentinel (`0x144e7391a`, `0x20`). INFERRED: an MSVC
`std::unordered_map` (`_Maxloadfactor`, `_List`, `_Mysize`, `_Vec`, `_Mask`, `_Maxidx`). Corpus check:
`chunk-00.c` 651-661, 79957-80188, 80185-80187.

Methods: A decompiler text (`uStack_<n> = 0x<id>` + `puStack_<n> = &UNK_<va>`; the last store uses `uStack_10`, a
parser defect, raw bytes at `0x14504fe98` = `Storm::STORM_EAL_ID_DEBUG_DEFAULT`); B Capstone over the body (RBP-relative,
`[rbp+d]` → `d+0x100`; the earlier RSP-only pass missed 6 of 155); C end-to-end decode reproduces the TSV: 155 ids, 154
names textual, `0x41808000` is a compiler CSE (`[rbp+0x28] = rcx`, reusing `"Phoenix::Graffiti"` of `0x41800800`).
Traps: ten ids print as `__builtin_strncpy` (`0x41202009`, `0x4120200a`, `0x41203009`, `0x4120300a`, `0x4120300d`,
`0x41206009`, `0x4120600a`, `0x41207009`, `0x4120700a`, `0x4120700d`; `"\t  A"` = `09 20 20 41`); BN labels drift one
slot (`-0x668` labelled `var_678`) — the false 148-row "mismatch" withdrawn 2026-11-08.

Composition: Phoenix 21 (root `0x41800000`; `0x41800100` Databinding, `0x41800200` String, `0x41800300` Rendering
(renderer subtree), `0x41800400` Effect, `0x41800600` Widget, `0x41800700` Animation, `0x41800800` Graffiti, `0x41800900`
Scene, `0x41800a00` Tools, `0x41800b00` Event, `0x41800c00` Profile, `0x41800d00` Pool, `0x41800e00` PoolManagement,
`0x41804000` Nest, `0x41808000` Graffiti (again; both survive), `0x4180c000` Atom, `0x41810000` Libtess, `0x41814000`
Client, `0x41818000` PWL, `0x4181c000` UnitTests, `0x41820000` PageAllocation); Storm 132 EAL ids by prefix:
`0x41201000` GENERAL 9, `0x41202000` ENGINE 11, `0x41203000` OBJECT 24, `0x41204000` SESSION 9, `0x41205000` GROUP 1,
`0x41206000` PLAYER 11, `0x41207000` PEER 14, `0x41208000` VOICE 12, `0x41209000` VIDEO 7, `0x4120a000` TRANSPORT 15,
`0x4120b000` BANDWIDTH 1, `0x4120c000` STREAMPACKER 1, `0x4120d000` PUNCH 3, `0x4120e000` RELAY 3, `0x4120f000`
CONTROLLERS 1, `0x41210000` DOTNET 1, `0x41211000` AAS 1, `0x41212000` THREADPOOL 2 (`_BEGIN`, `0x41212200` `_END`),
`0x41213000` SERVERCOMMON 1, `0x41214000` GRO 1, `0x412f8000` TEST/SAMPLE/TOOL/DEBUG 4 (`0x412f80d3`, `0x412f90d4`,
`0x412fa0d5`, `0x412fb0d6`); roots `Storm` `0x41200000` and `Phoenix`. Full table (order, frame_offset, id, name,
string_address, family): `engine/engine-phoenix-registry.tsv`. The id bit shape is an observation, not a decode rule;
"Storm = Ubisoft networking/EAL middleware" rests on group names only. Reproduce: `ghidra.ps1 --project ghproj_fxo
py-query --expr "print(session.decompile('1400010b0')['code'])"` + `phoenix_table.py`; `verify_phoenix_frame.py` +
`render_registry_doc.py`.

---

## 6. Logging and debugging

### 6.1 `rdsdk::CLogger` (ENGINE-LOGGING, 2026-11-07)

Evidence classes: **A** disassembly/decompile at the address; **B** bytes of files on this machine (exe or the game's
own logs); **C** literal string (lead, confirmed when A or B uses it). Inputs: Ghidra 12.2 `ghproj_anim` (272,536
functions), corpus `%TEMP%\opencode\annore\corpus\named.c` (5,121 named functions), real logs
`%USERPROFILE%\OneDrive\Documents\Anno 1800\log\Anno1800_LOGFILE_*.log` — 5 sessions, 6,186 lines.

`rdsdk::CLogger` lives in `D:\Projects\Anno7\Source\Components\RDSdk\Debugger\Logger.cpp` (C, `0x14504e338`). Other
"logs" are different subsystems: `rdsdk::EALLog` (`EAL\EALLog.cpp` `0x14504e080`, forwards into CLogger), the rdnet
"Storm" logger (`0x1447a0b60`, `logmanager`), spdlog in UBISDK (`0x1450657c0`, `0x145065a40`), and `data/console`
(`0x142046a60`, `0x1400df2d0`) which is a **data mount path**.

**Line format — CONFIRMED (A + B).** Single emit `0x14006c490`; format `0x14504e2c8` `[{}][{}][{}] {}: {}` (19 chars,
length `0x13` at `0x14006c674`) when the record has a source line, else `0x14504e2e0` `[{}][{}][{}] {}` (15, `0xf` at
`0x14006c961`; branch `0x14006c593 CMP dword ptr [RDI+0xb0],0x0` / `0x14006c59a JL 0x14006c891`). Dump trap: reading
from `0x14504e2d0` makes the 19-byte literal look like `"[{}] {}: {}"`; dump from `0x14504e2c0`. Arguments: (1) time
`strftime(buf, 0x40, "%H:%M:%S", tm)` (`0x14006c585 CALL 0x1443f4b08`, `tm` from `0x14006c553`/`0x14006c566`, format
`0x14504e2b8`); (2) `GetCurrentThreadId()` (IAT `0x145e5133c`) via `FUN_14006e2b0`, decimal unpadded (50 ids in B, e.g.
`[18368]`, `[2068]`, `[22052]`); (3) level label `(&PTR_s_EMERGENCY_145e64870)[*(int*)(logger+0x98)]` at
`0x14006c5c1`, `0x14006c6b1`, `0x14006c8b2`, `0x14006c99d`, right-aligned in **9** chars (a `.{8}` pattern matches
nothing); (4) source `*(char**)(logger+0xa0)` = the caller's `module::Class::Method`; (5) message (ends with its own
`"\n"`, e.g. `"Starting island loading ('{}')\n"` at `0x145201008`). Shape
`[HH:MM:SS][<threadId>][<level:9>] <module>::<Class>::<Method>: <message>\n`, local time, no date; the file-name stamp
equals the first line's stamp in all 5 sessions. B: all 6,186 lines match, none uses the 4-field form. Encoding: no
BOM, pure ASCII; LF only, except `TraceLastError` (`CR LF LF`); non-ASCII would be UTF-8 — INFERRED from
`MultiByteToWideChar(CP_UTF8)` (`0x1400798f6`, `0x1400799df`). Examples:
`[18:30:27][18368][   NOTICE] rdgc::CGameClient::Run: BuildString: Developer build - for internal use only! ...`,
`[18:30:31][18368][   NOTICE] rd3d::COutputWindow::Create: Display 0: 3840 x 2160 resolution`,
`rd3d::CDevice3D12::CreateDevice: Created DirectX12 device with feature level 12.0 for adapter 'NVIDIA GeForce RTX 4090'`,
`rd3d::CShaderManager::InitDirectories: Effect file root dir: ''`.

**Levels — CONFIRMED.** Table `0x145e64870` (stride 8): 0 `EMERGENCY` `0x14504e208`; 1 `    ALERT` `0x14504e218`
(`0x145e64878`); 2 ` CRITICAL` `0x14504e228` (`0x145e64880`); 3 `    ERROR` `0x14504e238` (`0x145e64888`); 4 `  WARNING`
`0x14504e248` (`0x145e64890`); 5 `   NOTICE` `0x14504e258` (`0x145e64898`); 6 `     INFO` `0x14504e268` (`0x145e648a0`);
7 `    DEBUG` `0x14504e278` (`0x145e648a8`). No TRACE/VERBOSE (`0x1450945e0`, `0x14549b744` are spdlog/audio). Used (333
emit sites in the named corpus): 0 ×16 (`rdgc::CGameClient::CheckFileIntegrity`), 2 ×6 (`rdgs::CGUIDVariation::GetFilenames`
/ `LoadFcFile`), 3 ×238, 5 ×68; 1/4/6/7 never. B: NOTICE 3,181, ERROR 3,005. Filter: `0x14006c50e MOV EAX,[RDI+0x94]` /
`0x14006c514 CMP` / `0x14006c51a JLE` — dropped when level > `+0x94`; ctor `0x14006c010` sets 7 (`0x14006c17f`), the
initialiser `0x1400e20d0` sets **6** (`0x1400e227a`). No runtime setter found (scan: all 333 call sites and every
`0x94) = ` write in `named.c`; ~267,000 unnamed functions not scanned); `setLogLevel` `0x14509d5b0` (Python
`net.setLogLevel`, `({str}, {int}) -> None`, registered by `0x14161d9b0`) and `0x145058dc0` belong to rdnet.

**Channels.** Emit arg 2 = pointer to a 64-bit mask, tested at `0x14006c4cf MOVUPS XMM1,[RCX+0x28]`,
`0x14006c4e1`–`0x14006c4ec`: enabled = `(include & ch) != 0 && (exclude & ch) == 0`; include `+0x28` =
`0x0FFFFFFFFFFFFFFF` (56 channels, `0x14006c1c6` from the stack literal at `0x14006c1b2`), exclude `+0x30` = 0, never
written → every channel on. Observed bits: 0 `0x1` CheckFileIntegrity; 7 `0x80` `rd3d::CSession::LoadIsland`; 8
`0x100` `rdsdk::CZipUtils::LogError`, `TraceLastError`; 27 `0x8000000` `rdsdk::EalLogOutput` default; 28 `0x10000000`
(AK `0x41600000`); 29 `0x20000000` (`0x41800000`); 30 `0x40000000` (`0x41a00000`); 31 `0x80000000` (`0x40100000` /
`0x42000000`); 32 `0x100000000` (`0x40c00000`). Owners of bits 1–6, 9–26, 33–55 OPEN.

**Record fields.** `+0x98` level, `+0xa0` source (printed), `+0xa8` source path e.g.
`"D:\Projects\Anno7\Source\Components\RenderEngine\Common\Session\Session.cpp"` (not printed), `+0xb0` line e.g.
`0x2ae` = 686 (not printed; only the `< 0` test). The 28 sources in B: `rd3d::CAmdGpuServices::InitLibrary`,
`rd3d::CBinkMovie::Suspend`, `rd3d::CBinkMovie::Wakeup`, `rd3d::CCommandList12::Create`, `rd3d::CDevice3D::Reset`,
`rd3d::CDevice3D12::CreateDevice`, `rd3d::COutputWindow::Create`, `rd3d::CRenderEngine::BeginFrame`,
`rd3d::CRenderInterface::ProcessSessionCreate`, `rd3d::CRenderInterface::ProcessSessionCreateTerrain`,
`rd3d::CSession::DoFinalizeLoading`, `rd3d::CSession::LoadIsland`, `rd3d::CSession::ProcessResource`,
`rd3d::CSessionManager::CreateSession`, `rd3d::CShaderManager::InitDirectories`, `rd3d::CTexture12::CreateViews`,
`rdgc::CGameClient::Run`, `rdgs::CAccountSettings::InitializeTextAndAudioLanguage`,
`rdgs::CMapGenerator::CreateRandomMapInternal`, `rdgs::CSessionLoaderJob::Execute`,
`rdgs::CSessionLoaderJob::PublishSession`, `rdgs::CSessionLoaderJob::StartLoading`,
`rdgs::CTextSourceResolver::BindPythonInterface`, `rdto::CToolOneDataLoader::FinalizeLoad`,
`rdnet::CConnectionTo::OnFailure`, `rdui::CUiCore::SetIsEnabled`, `rdsdk::CLogger::TraceLastError`,
`rdui::SendTelemetryMarker`.

**Sinks** (`+0x40`): bit 0 `0x01` file (`0x14006cc66 TEST AL,0x1`; open `0x14006ccab CALL [RAX+0x40]` mode 2;
`0x14006cd2b CALL [0x144ec9520]` = `WriteFile`); bit 1 `0x02` `OutputDebugStringA` (`0x14006cc1a`; `0x14006cc34 CALL
[0x144ec9490]`, import name `0x145e513be`); bit 2 `0x04` disables per-line flush (`0x14006cd31`; else
`0x14006cd49 FlushViewOfFile` `0x144ec9510`, `0x14006cd5b FlushFileBuffers` `0x144ec9538`); bit 3 `0x08` stdout
(`0x14006cc3d`; `0x14006cc57 LEA RCX,[0x14504e2f0]` `"%s"`, `0x14006cc5e CALL 0x140073a70` → `FUN_1443e9db0(1)` =
`__acrt_iob_func(1)`); bit 5 `0x20` listener (`0x14006cd61`; `FUN_14006d090`, `FUN_14007c1c0`); bit 6 `0x40` never
tested (OPEN). Default `0x14006c16c`–`0x14006c17c`: `0x46`, or `0x66` when archive manager `DAT_1462bc1b0` ≠ null;
initialiser `0x1400e2284 OR …,0x1` → live `0x47`/`0x67` = file + debugger + listener, flush off, stdout off.
Listener `+0x10` set by vtable slot 2 `0x140078520` (`*param_3 == 0x7fffffff`), slot 3 `0x14006c410` toggles bit 5;
`FUN_14006d090` appends a 0x40-byte `{wstring; level; channels}` node to the list `+0xb8`, cap `0x400` = 1024; vectors
`+0xc8` (WARNING) and `+0xe0` (levels 0..3), cap 1000 each. Thread safety: `CRITICAL_SECTION` `+0xf8`
(`InitializeCriticalSection` `0x145e51656`, `TryEnterCriticalSection` `0x145e516a2`, `EnterCriticalSection`
`0x145e5168a`, `LeaveCriticalSection` `0x145e516bc`), TLS recursion counter `+0x158c`; the singleton fields race.
`EalLogOutput` `FUN_14006b020` maps `AK::Monitor::ErrorCode` to a bit, level 3/5, `"[EAL]: {}{}"` / `"{}{}"`
(`0x14504e060`, `0x14504e058`).

**Object** (`0x14006c010`, 0x100 B, vtable `0x14504e700`: `0x14006c2c0` dtor, `0x1400783c0` `return 0`, `0x140078520`,
`0x14006c410`; `0x14504e720` = `_guard_check_icall`, `0x14504e728`+ string data). `+0x48` file wrapper (0x98 B, ctor
`0x140074790`; `+0x4c` bit 1 open, `+0x58` handle, `+0x80` view); `+0x50` folder; `+0x70` path; `+0x90` gave-up flag.
Singleton `DAT_1462bc1a8`, written at `0x141f76bdf` (`FUN_141f769f0`) and `0x141f77334` (`FUN_141f77010`); logging before
construction is a silent no-op. Ctor uses `FUN_1443f16a0(..., "CLogger")`.

**File name — CONFIRMED (A + B).** `0x1400797b0` appends (`0x140079b8e` … `0x140079f74`): folder (`0x140079c0d`), `"/"`
(`0x140079d00`, `0x145050418`), exe stem from `GetModuleFileNameA(NULL, buf, 0x104)` → `MultiByteToWideChar(0xfde9)` →
`FUN_140088a30` (`0x140079d2e`), `"_"` (`0x140079d3d`, `0x145050420`), `"LOGFILE"` (`0x140079d72`), `"_"` +
`GetComputerNameA` (`0x145e51400`; `0x140079d9e`, `0x140079ea6`), `"_"` + `"%04d-%02d-%02d-%02d-%02d-%02d"`
(`0x140079f1e`, `0x140079f34`; `0x14504cbe8`, formatter `0x140050d00`), `"."` (`0x140079f43`, `0x14504e384`), `"log"`
(`0x140079f74`). Fallback stem `L"Unknown"` (`0x145050408`). Example
`Anno1800_LOGFILE_NZXT-B-650-E_2026-11-03-18-30-27.log`. Folder: ctor `0x14006c1a3` `FUN_14004e610(folder, L"Logs",
4)` (`0x14504e290`, pre-init only — **do not quote `Logs` as the shipped folder**); initialiser `0x1400e20d0` (reads
`0x1400e20f7`, `0x1400e2273`): `folder = 0x140a71ad0("Anno 1800") + "log" + "/"`, `path = 0x1400797b0(folder,
"LOGFILE", "log", 1)`; `0x140a71ad0` asks `FUN_1401c73c0() + 0x68` (slot `0x50`) for a wchar[260] path → `<Documents>\Anno
1800\log` (known-folder identity INFERRED). `"LOGFILE"` `0x14504e2a8` is a config key, default `"log"` `0x14504e2a0`;
no shipped config contains it. No rotation; folder created by `FUN_14007a1b0` (`FUN_140079700` exists test); open
failure sets `+0x90`; mode 2 truncate vs append OPEN.

**`TraceLastError`** `0x14006d710` (`Logger.cpp:0x222` = 546, level 3, channel `0x100`): `GetLastError()`
(`0x5e51414`), `FormatMessageA(0x1300, 0, err, 0x400, …)` (`0x144ec94b8`), `sprintf_s(buf, 0x200, "%u: %s")`
(`0x14007c410`), `sprintf_s(text, 0x200, 0x1ff, …)` (`0x1443e7eb4`), `"{} failed with error {}\n"` (`0x14504e2f8`, 24
chars). Example `[00:07:23][26568][    ERROR] rdsdk::CLogger::TraceLastError: Failed to open file
data/shaders/fx/terrain_tundra.fx failed with error 3: The system cannot find the path specified.` B: 15/57/57/59/51
`CR LF LF` per file; 239 of 3,005 ERROR lines.

**Not the engine log.** `FUN_142046a60` builds 23 content roots (`data/dm`, `data/dlc01` … `data/dlc12`, `data/cdlc04`
… `data/cdlc09`, `data/cdlc14`, `data/eoy21`, `data/gamemodes`, `data/console`) at `param_1+0x138`;
`FUN_1400df2d0` pushes `L"data/console"` to `FUN_140738360`. rdnet table `FUN_1447a0b60` (magic static `0x145e5b840`):
`{fnptr, "file:", ".log", "_%4d-%02d-%02d.log", "_%4d-%02d-%02d_%02dh-%02dm-%02ds-%04dms.log", "-%07d.log", "socket:",
"console:"}` (`0x144f45874`…`0x144f45868`; `console:` `0x144f45868`, `file:` `0x144f45870`, patterns `0x144f45888`,
`0x144f458a0`, `0x144f458d0`); also `logmanager` `0x144f45a00`, `Logging`/`StormLoggingSettings` `0x145058d60`,
`0x145058d78`, `EnableDebugLogs` `0x1450585b8`; live pattern OPEN. spdlog `trace`/`debug` `0x1450657c0`/`0x1450657e0`,
`logger with name '` `0x145065810`, `[*** LOG ERROR #%04zu ***] [%s] [%s] {%s}\n`. `mod-loader.log` (154 B, 3 lines,
`[2026-11-03 18:30:42.073] [info] Load mods` …) is foreign. `0x14504e728`… `"Storm"`, `"Phoenix::Rendering"`, … are a
named-logger registry (§5 names), not channels or levels; `0x14504e9c0`/`0x14504eb10` are EAL ids; `0x14507c128`
`"Debug Log"`, `0x14507cb18` `"Enable Logging"`, `0x14507c995` `"Logging Disabled"`, `0x14509a610` `"FlushLogBuffer"`,
`0x14509a650` `"FlushManagementLog"` are the in-game UI log window. INFERRED: `0x140159d10` = `fmt::format`,
`0x1443f4b08` = `strftime`.

**Viewer mapping** (`src\IslandEditor.Viewer\Logging\DebugLog.cs`, held source edits): keep `[HH:mm:ss]`,
`[{threadId}]`, `[{level,9}]`, `": "`, every line to the file before dedupe (the engine writes 2,756
`rd3d::CTexture12::CreateViews` lines, 2,700 byte-identical), one file per run
`<Product>_LOGFILE_<machine>_<yyyy-MM-dd-HH-mm-ss>.log`. Restructure: `LogEntry.Source` = full
`module::Class::Method`, `ModuleName` derived; `LogModule` (rd3d, rdsdk, rdgs, rdui, rdto, rdgc, rdnet) a filter only;
never print file/line; the `Prefixes` attribution is viewer fiction — use a viewer namespace (`islev::CViewer::<Area>`)
or engine names only where the viewer re-implements that function; drop the `UnattributedCount` fallback to
`rd3d::CRenderInterface`. **Fixed 2026-11-29:** the file sink writes `line + "\n"`, not
`WriteLine()` (`src\IslandEditor.Core\Logging\DebugLog.cs`); the `Source`/`Prefixes` attribution
restructure above is still open. Console = `OutputDebugStringA` (`DebugLog.cs:208,421`),
`TeeWriter` is a viewer convenience; `ModuleFilter` is viewer-side (engine uses the `+0x28`/`+0x30` masks). Level
labels in C#: `"EMERGENCY"`, `"    ALERT"`, `" CRITICAL"`, `"    ERROR"`, `"  WARNING"`, `"   NOTICE"`, `"     INFO"`,
`"    DEBUG"`.

### 6.2 `engine.ini` debug switches and failure highlighting (ENGINE-DEBUGGING, 2026-11-07)

`C:\Users\vadim\OneDrive\Documents\Anno 1800\config\engine.ini` (4,699 B, engine-written). `Debugging` block:
`EnableFailureHighlighting` false, `FailureConfigFileName` `data/graphics/effects/failure/failure_config.cfg`,
`FailureTextureFileName` `…/failure_texture.png`, `EnableTestDataHighlighting` false, `TestDataTextureFileName`
`…/test_data_texture.png`, `TestDataConfigFileName` `…/test_data_config.cfg`, `TestDataConfigColor` 4278255615 =
`0xFF00FFFF` (opaque cyan, read as `long`), `EnableFindHardcodedStringMode` false, `GetTextsFromToolOne` false,
`DebugInfoServerPort` 1800, `DebugInfoServerName` `Anno 7`, `PauseCallInThreadDuringLoading` true,
`DisableInputWhenClientIsNotFocused` false (relates to `WM_ACTIVATE`, `ANNO1800-18-CAMERA-WINDOW-INPUT.md`). `Window`:
`ScreenXSize` 3840, `ScreenYSize` 2160, `RefreshRate` 0, `FullscreenType` 2, `NoWindowFrame` false, `Resizeable` true,
`Gamma` 1.0. `Capture`: `Autostart` false, `FixedFPS` 30, `Prefix` `Frame_`, `Format` `bmp`, `VideoCompression` 100,
`ScreenshotFormat` `jpg`. Readers of all Debugging switches: **UNKNOWN**; `DebugInfoServer` **NOT FOUND** in the exe.
`src\IslandEditor.Core\Games\EngineIni.cs` (System.Text.Json, nullable = NOT FOUND); `SequenceCore.exe --engine-ini
[path]` prints e.g. `RenderEngine.QualitySetting = UltraHigh`.

Shipped failure assets (`maindata\file.db`, `tools\FileDbDiff\filedb_path_lookup.py --grep effects/failure`, 1,048,916
records): `failure_config.bfg/.cfg/.ifo`, `failure_mesh.rdm`, `failure_texture_0.dds … failure_texture_4.dds`, and the
`test_data_*` mirror (ini names `.png`; five `.dds` slices, array vs mips UNKNOWN). `failure_config.cfg`: `ConfigType`
MAIN, `RenderPropertyFlags` 131968, centre (0, 0.75, 0), extent 0.75 (1.5 box), radius 1.299038 (= 0.75·√3), Mass/Drag 1.0,
`ShaderID` 8, `VertexFormat` `P4h_N4b_G4b_B4b_T2h`, `DIFFUSE_ENABLED` 1, `cModelDiffTex` …`failure_texture.png`,
`cDiffuseColor` 1,1,1, `cGlossinessFactor` 0.5, `cAlphaRef` 0.5, `cOpacity` 1.0, `SCAO_ENABLED` 1,
`cUseLocalEnvironmentBox` 1, `cEnvironmentBoundingBox.w` 4.0, `NORMAL_ENABLED` 0, `METALLIC_TEX_ENABLED` 0, `cMetallic`
0, `cAmbientOcclusion` 1. Viewer `src\IslandEditor.Viewer\Rendering\FailureMarkers.cs` (`--failure-markers` / F4,
default off): mesh 24 verts / 12 tris, `<stem>_0.dds` rule; `PropDescriptor` cannot read the cfg (named `</Config>`
vs `</>`, no `<MeshFileName>`). Verified on `colony01_m_09` (only island with a missing asset in 301): 4 pixels change
(`x 715-719, y 573-575`, magenta `(204,1,231)`), `failure  drew 1 marker(s) of 1`, flag-off control pixel-identical;
prints a `RenderOmission` (engine trigger semantics UNKNOWN). UNKNOWN: which pass renders `ShaderID 8`, which slice is
bound, the marker transform. A sample session (210 lines): NOTICE 191, ERROR 19; modules `rd3d` 164, `rdsdk` 15, `rdui`
15, `rdgs` 11, `rdto` 3, `rdgc` 1, `rdnet` 1. Viewer `DebugLog` file sink
`%LOCALAPPDATA%\IslandEditor\log\IslandViewer_LOGFILE_<machine>_<stamp>.log`, `Threshold` Info, classes
`rd3d::CIslandViewer::Load/Render/Configure/CreateDevice/CreateShaders/LoadTexture/Capture/Input`.

---

## 7. Live state: `CToolOneManager` and the two live reads

### 7.1 `CToolOneManager`, the record stream and `/uset9export` (2026-11-07) — CONFIRMED except §O items

Read-only; every claim re-checked on the bytes (§6 of the source: all PASS). A tooling surface — **nothing for the
renderer to port**.

- **Thunks:** `0x1407c7990` = `e9 7b a2 c1 0e` → `0x1407c7995 + 0x0ec1a27b` = `0x14f3e1c10` (an older note had
  `0x14f3c1c10`, §C); `0x1407c7d90` = `e9 8b ab c1 0e` → `0x1407c7d95 + 0x0ec1ab8b` = `0x14f3e2920`. `.text1`
  routines behind thunks are ordinary x86 — disassemble before calling an address opaque.
- **Accessors:** `GetVariable` `0x140779ee0`, `SetVariable` `0x140779fe0`, `SetVariableOp` `0x14077a250` (op 0/1/2/3 =
  set, `+=`, `*=`, `/=`; `.text1` twin `0x14f3d2820`). Get/Set have no `.pdata` entry (nearest range `0x140779700`)
  but are direct call targets. Bound/store: `0x14077a1fc CMP DI,0x6`; `0x14077a218 CMP RDI,0x7 / JNC 0x14077a244`
  (STL trap `CALL 0x1407cabc0 ; INT3`); `0x14077a21e MOVSS dword ptr [RAX+RDI*0x4],XMM6` → floats.
- **TLS-keyed record:** `func_0x1407c7d90` → `0x14f3e2920`: `MOV RAX,GS:[0x58]`; `0x14f3e292c MOV EDX,[0x149ae9d40]`;
  `0x14f3e2932 XOR EDX,0x4830F5B5` (key index); `0x14f3e293d MOV R9D,[0x149ae9d44]`; `0x14f3e2944 XOR R9D,0x4C241C21`
  (high-water bound); `0x14f3e294e MOVZX R9D,word ptr [RCX+RDX*1]`; `0x14f3e2953 CMP R9W,AX / JA 0x14f3e29d4`;
  `0x14f3e2959`/`0x14f3e295d` vector end/begin; `0x14f3e296a SAR RCX,0x5` (32-byte records; `SHL RAX,0x5` search;
  range `0x14f3e2920..0x14f3e2990`). `manager+0x30` = sorted vector of 32-byte records keyed by a TLS `u16`; Get/Set
  agree only on one thread; **not readable by `ReadProcessMemory`**.
- **Slots** have no names; index per call site: `0x1407981a7` (`0x140798000`) literal 5; `0x140a9b55c` (`0x140a9b520`)
  `vtable[0x50]`, returns `value * 1000.0`; `0x140a9fb72` (`0x140a9f810`) `*(u16*)(this+0x50)` or `vtable[0x40]`,
  `value * 0.01` clamped by `vtable[0xb0]`/`vtable[0xc0]`; `0x140aa4281` (`0x140aa3fc0`). Per-object tuning
  percentages. `CToolOneManagerTextSource.DebugVariable` via `manager+0x118` (`0x1411b1a04 MOVZX EDX,word ptr
  [R10+0x118]`, `0x1411b1a0f CALL 0x140779ee0`); ctor `0x140778f10` zeroes it; no writer in `.text` (searched vtable
  methods, `0x140779700`, the registration, 11 refs of `[0x1462d6dd0]`) → INFERRED pinned to slot 0. Enum table
  `0x1407d0830` (`1407d0839 CMP RAX,0x7`, `1407d083f LEA RCX,[0x1450d8e88]`, `1407d0846`) = `{0, 1, 2, 3, 4, 6, 7}`
  (bytes `0000 0100 0200 0300 0400 0600 0700`) — logging only, not an array bound.
- **Transport** (in-process, per-frame, double-buffered): producer `FUN_1411b1830` (stride `0x60` at `0x1411b186f`;
  `0x1411b187f CMP [RAX+0x8],0xB272115D` = CRC-32("DebugVariable"); `0x1411b188d`/`0x1411b1896` mode 1 = write;
  `0x1411b1952` classSID `0xD097C517` = CRC-32("CToolOneManager"); `0x1411b1959` fieldSID `0x000B4D3F`; `0x1411b199e`
  size prefix); flush `FUN_1409ae7c0` (fn-ptr slot `0x1450f3690`; `+0x68` parity, buffers `+0x58`/`+0x60`,
  `FUN_1402a87a0`, clear `FUN_140092240`); dispatch `FUN_1402aa9b0` (`0x1402ac892 CMP EAX,0xd097c517`, `0x1402ac89d CMP
  [RDX+8],0xb4d3f`, `0x1402ac8aa CALL 0x14152fa40`); decode `FUN_14152fa40` → `SetVariable([0x1462d6dd0]-8,
  *(u16*)([0x1462d6dd0]+0x110), u32)`. Second ingress `0x1402aa510` `rdgs::CAbstractMessageTimer::ExecuteTimeEvents`
  (strings `0x145077080`, `0x145076fa0`, `0x145077120`).
- **`TextSources` is a different system:** `PyInit_TextSources` `0x14120de80` (`PyModule_Create2(def, 0x3f5)`),
  `PyImport_AppendInittab("TextSources", …)` at `0x140f92fa0`, dotted path `0x140f92ec0 → 0x141250dc0`, name →
  `std::wstring` at `[0x1462bc4e8]` stride 0x38; strings `0x145157af8` `"TextSources"`. Only bridge: `FUN_1411b1830`.
- **`/uset9export`:** static initialiser `0x140002390` (`0x140002394 LEA RDX,[0x1450554d8]` literal; `0x14000239b`
  object `0x1462bd6d0` in `.rdata`'s zero-init tail — `.rdata` 0x43f600 raw vs 0x67f000 virtual; `0x1400023a2 CALL
  0x14004f950`; dtor `0x144e73ba0`). Handler `CmdLine_UseT9Export` `0x1400e3970` (`.pdata` `0x1400e3970..0x1400e4079`)
  from `FUN_1400e3800` (argv vs 0x38-stride table at `[config+0x18]`); chain `0x1400e399e LEA RDX,[0x1462bd4f0]`,
  `0x1400e39a8 CALL 0x14004e920`, `0x1400e39af JNZ 0x1400e39d9`, `0x1400e402c` → object; effect `0x1400e4040`
  `C6 41 7A 01` `MOV byte ptr [RCX+0x7a],1` (unique). Consumer `FUN_1400df2d0` (`HeapAllocate(0x1608)`): `session+0x1602`
  = 0 if `+0x40 == 0 && [+0x18]+0x7a == 0`, → `FUN_142047740(session+0x15f8, …)`, adjacent (`.pdata`
  `0x142047740..0x1420479f0`) to `rdto::CToolOneDataLoader::FinalizeLoad` `0x1420479f0` → "let the ToolOne data loader
  export".
- **Field id `0x000B4D3F`** — not derivable: class SIDs are CRC-32 of the name (`CToolOneManager` `0xD097C517`,
  `CSessionTradeRouteFolder` `0xCF8D950E`, `CPropertyWarehouse` `0xCE59D973`); fields are not. Negative searches:
  `crc32` and UTF-16 `crc32` over 106,110 unique strings, FNV-1a/FNV-1/djb2/sdbm, ≈50k `cls+sep+name` combinations (17
  names × 7 variants × 4 class forms × 9 separators), the known property names — none; `3F 4D 0B 00` occurs only at
  the two sites. The `81 7a 08` scan (152 sites, 137 values, e.g. `0x143b58260`) is invalid — do not quote. INFERRED:
  assigned at code generation; copy, do not compute.
- Method: PE section table (`.text` 82.6 MB, `.text1` 320.9 MB), `zlib.crc32`, `ghidra.ps1 disasm` on
  `ghproj_master_test`. JS receiver for `annoD3.executeScript` (`0x1452a1a60 "annoD3.executeScript('{}');"`, used at
  `0x141f8a06d`) NOT FOUND; queue `[0x1462d5c50]+0x38` (208 refs, one store `0x1409ae21a`, no `send`/`sendto`/`sendfile`
  reached); TLS key meaning (`+0x1574`, sentinel `0xa9` in `0x14152fa40`) INFERRED.

### 7.2 Live read 2026-11-06/07 — `cbPerFrame`, sun, terrain params (method 10, read-only)

`tools/annore/live_read.py <pid> --scan` + read-only dump of `cbPerFrame` (0x2EC bytes), `OpenProcess(PROCESS_VM_READ |
QUERY_INFORMATION)` + `ReadProcessMemory`; no debugger, no write. pid 21820, base `0x7FF703DD0000`, Old World session;
`cbPerFrame` = `0x20E1909AAC0` (object `0x20E1909AA60` + `0x60`). Primary for lighting: `ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md`.

CONFIRMED equal to the viewer (Moderate_01): view distance / LOD ladder 750 / 30, 60, 100, 200, 600; `CAmbientSettings
+0x6F8` LightDirection (-0.328436, -0.629321, 0.704333); `+0xB54` WaterColorDeep (0.054902, 0.160784, 0.270588);
`+0xB60` WaterColorShallow (0, 0.776471, 0.815686); `+0xB44` ViewDepth 12; `cbPerFrame +0x1A0` cGammaAdjust **1.0**
(measured); `+0x140` cLgtDirectionInv = −`+0x130`, w 1.

Differences (rule not recovered): `cLgtDirection` `+0x130` = (0.117323, -0.625444, 0.771399, w 2.44006) — the shipped
vector turned ~33.6° about +Y (azimuth −24.99° → +8.65°); constant over ~1 min while `+0x000` went 94.56 → 116.26;
`moderate_global_03.xml` has no direction graph; live ambient matches no shipped file. `+0x020` = (0.479167, 1,
0.465278, 0) = `cTimeOfDay` shape, x = 0.447917 (`<Time>`) + 1/32 (INFERRED). `cLgtAmbient` `+0x170` (1.802912,
2.152930, 2.724705) vs viewer (1.531, 1.841, 2.392); `cLgtDiffuse` `+0x180` (3.263201, 2.702676, 1.878974, w 0.63) vs
(3.193, 2.599, 1.756); per-channel ratios 1.18/1.17/1.14 and 1.02/1.04/1.07 (a different sample time, not a scale).

**Sun bound to the camera** (pid 32572): `LightBoundToCamera` **is** the Fix Sun Position switch (correction
2026-11-07: Options showed Off and the game rewrote the ini `false`; reads were taken with it On). Read A
`cLgtDirection` (0.481155, -0.625444, 0.614256), read B (0.581399, -0.625444, -0.520381): azimuth 38.07 → 131.83 =
**+93.76°**, `+0x1F0` −152.73 → −58.97 (+93.76°); `+0x040`, `+0x080` unchanged; `+0x0F0.xy` (253.951, 62.9733) →
(318.027, 85.6609). Elevation clamped (y −0.625444 vs shipped −0.629321). Orbit radius 46.56 WS, target (296.61,
44.31), view azimuth 113.62 / −152.62°; light − view = **−75.55°** in both; light − `+0x1F0` = −169.2° every session;
shipped azimuth −25.00°. Third read: (0.710228, -0.625444, -0.323104), `+0x1F0` rows (0.236197, 0, 0.971705) /
(-0.971705, 0, 0.236197) → rotated (0.4817, -0.6254, 0.6138) = read A: one fixed camera-frame light vector turned by
yaw. Float scan (tol 3e-6) found only unaligned `.text1` noise; `data/config/game/camera.xml` has no light key;
`LightBoundToCamera` strings `0x1450ff688` and `0x145093ac0` (`toggleLightBoundToCamera`).
Static trace 2026-11-08 (`ghproj_anim` clone, corrects "no RIP-relative LEA"): `0x140a6f909` LEA in the ini reader
`0x140a6f7a0` → `FUN_1400c4110(param_2, key, param_1 + 0x38)`; `0x14033dae8`, `0x1415ed7c2` LEA of the toggle; handler
`FUN_1415f7e60` flips `[0x1462bc270+0x38]` and calls `FUN_140427830` → `0x141c585b0` (`E9` → `0x14f8e7db0`, opcode
`0x37` `SCENE_ADD_FLAGS`) or `0x141c58630(DAT_1462d6d58, 2, -1)` (→ `0x14f8e8f60`, `0x38` `SCENE_REMOVE_FLAGS`, scene
−1, flags 2); direct path `0x14f8f66c0`: scene < 0 → `DAT_1462bc7d0+0x28`, flags `scene+0x30` (add value INFERRED 2).
Writers of `[0x1462bc270+0x38]`: `0x1403f1c70`, `0x1413eccd0`, `0x1413ed600`, `0x1415f7e60` (7 candidate readers
from 147 loads). `PackPerFrameConstants` `0x141e678a0` copies `cLgtDirection` from `+0xb0..+0xb8`. Consumer
`0x141e44568` (`.pdata` `0x141e44568..0x141e4493d`): if `*(byte*)(*(DAT_1462bc7d0+0x4d60)+0x30) & 2`, `angle =
atan2(cam) − atan2(light) + *(float*)(RSI+0x750)`, rotates `RSI+0x71c/+0x724` and `RSI+0x734/+0x73c`; `cam` =
`(*(DAT_1462bc808+0x38), *(DAT_1462bc808+0x40))`; `FUN_14499a608` = `atan2` INFERRED. `RSI+0x750` INFERRED =
`<CamYRotOffset2>` (reader `0x141c70b20`: `CamYRotOffset` → `+0x704`, `CamYRotOffset2` → `+0x708`; `+0x48` base →
`0x74c`/`0x750`; parent `UpdateAtmospherePerFrame` `0x141e43a90`, Y factor 0.0, `BlendWeatherIntoAmbient`).
**Does not reconcile** with maindata: 116 ambient documents; `moderate_01.xml` `CamYRotOffset2` 1.134464 = 65.000°
vs 75.55° measured (four documents hold 75.000°); `0x141c55b80` case 4 uses `+0x38..+0x40` as a plane normal through
`pos + d * vector` (`+0x10..+0x18`, `d` `+0x140`) — a forward vector (INFERRED). OPEN; the viewer
(`Dx12Viewer.UpdateCameraBoundLight` empty) uses the shipped vector.

**Instruction confirmation 2026-11-28.** The producer is the parent `0x141e43a90`; the branch runs at
`0x141e44568`:
- `0x141e445bf` writes the normalized light back to `+0x71c/+0x720/+0x724`;
- the two `atan2` calls (`FUN_14499a608`) are `0x141e446b9` and `0x141e446c9`; `0x141e446ce SUBSS` is the
  azimuth difference and `0x141e446d7 ADDSS [RSI+0x74c]` adds the first offset;
- `0x141e446e2`/`0x141e446ed` are cos/sin; the rotated vector is stored at `RSI+0x728/+0x72c/+0x730`
  (`0x141e44769`/`0x141e44771`);
- the second branch (`0x141e44785 TEST [session+0x30],2`, `0x141e4478f ADDSS [RSI+0x750]`) adds the second
  offset when the session flag is set;
- `0x14550f8c0` = `-0.0` (the sign mask used by the rotation).
The viewer can now wire the formula; `UpdateCameraBoundLight()` is still empty and `+0x750`'s live value is
the remaining open input.

**`cbTerrainRenderParams`** (pid 32572): scan of committed regions (`VirtualQueryEx`) for `constants_terrain.fxh:22-39`
(`scratchpad\scan_trn_params.py`); 1,045 instances: `cTrnRenderParams` **(20, 7, 3, 1.5)** in 1,044 (one x = 1);
`cTrnUnitScale` 0.03125; `cSubSurfaceTiling/Distortion/Depth` 16, 1, 0.3; `cTrnHeightPageUVFactor/Offset` 0.969697 (=
64/66), 0.0160985; `cTrnIslandSize` 384×384 in 1,042, 128×128 in 2 → engine-wide. Not in maindata
(`enginesettings/default.xml`, `extended.xml` grepped); writer NOT FOUND.
**Glow** (`constants.fxh:78-130`, anchor `+0x130`): `cUndiscoveredMaxHeight` `+0x11C` 14; `cUndiscoveredColor`
`+0x120` (1.39546 ×3); `cGlowBrightness` `+0x12C` **4.59479** = 2^2.2 = `GammaToLinear(2.0)` (`model_common.fxh:522-523`;
viewer `GameEngineConstants.GlowBrightness`, `functions_lighting_base.fxh:283`); `cNightGlowBrightness` `+0x13C`
2.44006. **AO** register 14 `+0xE0` (`constants.fxh:100-105`): `cSunAO, cAOIntensity, cSOIntensity, cDepthBiasFactor` =
(0.13, 1, 0.75, 1), read by `psProp` as `CB2[0][14].x/.y/.z` (ENGINE-PROP-SHADING §4.5a). Writers NOT FOUND.

### 7.3 Live read 2026-11-07 — terrain bake and scene groups (`tools/annore/live_state.py`)

pid 27548, base `0x7ff68f4d0000`, ASLR delta `0x7ff54f4d0000`, 3840×2160, preset Custom (ViewDistance 4 = UltraHigh);
snapshots `Desktop\anno-fps\live.json`, `live2.json`, `live3.json`. CONFIRMED (live + formula, and S1 §4 C1):

| field | static (ctor) | live | consequence |
|---|---|---|---|
| `CEngineSettings+0x164` | 310 MiB (`0x141c34f17`) | **209,715,200 = 200 MiB** | overwritten; writer NOT FOUND (`.text1` not scanned) |
| `+0xb0` factor | 1.4f (`0x141c7210e`) | **1.55** | = UltraHigh `TerrainCacheSizeFactor` in `enginesettings` |
| slices `array+0xb2` | 1068 | **763** (all four arrays) | `trunc(209,715,200 × 1.55) / 425,984 = 763.08 → 763` |
| `gfx+0x18` / `+0x1c` | documented height / width | **3840 / 2160** | `+0x18` is the width (§C) |

N = budget × quality factor ÷ the 425,984-byte slice set — take both from the tier. Menu: 763 free / 0 used, scene
maps empty; island: 440 used, then **763 used / 0 free** — eviction `EvictTerrainBakeNode` `0x141eb9dc0` active.
`+0x16c` −0.3, `+0x170` 5, `+0x70` Present sync interval 1; camera `+0x13c` FOV 0.5 rad (menu 0.785).
Scene groups: MSVC `std::map` (`_Left/_Parent/_Right` +0x00/+0x08/+0x10, `_Isnil` +0x19, key `island*` +0x20,
`vector<node*>` +0x28/+0x30/+0x38); vectors cleared after use (`ResetTerrainSceneLists`), so stale reads use
`[begin, capacity)` (junk P ≥ 10⁶, visibility `0x198a50a`). Last-frame levels (`live3.json`): group 0 13 islands / 178
nodes (3:19 4:37 5:44 6:50 7:16 8:9, 172 baked); 1 24/63 (0:1 3:4 4:18 5:8 6:12 7:13 8:7, 61); 2 2/219 (3:27 4:108 5:23
6:37 7:12 8:12, 218); 3 26/343 (0:7 3:19 4:135 5:60 6:70 7:32 8:15, 326); 4 1/71 (3:11 4:21 5:16 6:13 7:6 8:4, 71); 5
26/203 (0:1 3:14 4:39 5:45 6:73 7:19 8:11, 199); 6 2/247 (3:31 4:117 5:28 6:40 7:14 8:16, 242). `node+0x10` P median
0.67–0.81, 64–78% at P ≤ 1 (accepted in (0.5, 1]); visibility words `0x2070`, `0x3070`, `0x5000`, `0x6070` = shadow /
main / reflection bits. `--sync N`: three consecutive captures agree 49 / 14 / 98 / 125 / 0 / 66 / 103 = 455 nodes,
levels 2-8. Primary: `ANNO1800-09-TERRAIN-PAGES-MESH.md`, `ANNO1800-10-…`.

---

## 8. The Python 3.5 bridge (C++ → Python)

Three documents describe it: the two merged here and `engine/ENGINE-PYTHON-NAMES.md` (shipped-script cross-check,
the 10 lowercase aliases; not in this group, linked). Tables: `engine/engine-python-api.tsv` (13,285 rows),
`engine/engine-python-depth2.tsv` (1,385 rows), `engine/engine-python-aliases.tsv`, `engine/engine-python-names.tsv`.
Static only; nothing executed.

### 8.1 Module initialisers and the registration surface (ENGINE-PYTHON-BRIDGE, 2026-11-08) — CONFIRMED

Shape of all six `PyInit_*`: `Py_GetVersion()` (`CALL [0x144eca428]`); `strncmp(version, "3.5", 3)` (`0x1443f7b00`);
digit check `CMP CL,0x9`; `HeapAllocate(0x68)` (`0x1443d5968`) `PyModuleDef`, `m_index = -1`, `m_size = -1`, `m_name` at
`[RAX+0x28]`; `PyModule_Create2(def, 0x3f5)` (`CALL [0x144eca438]`, 1013 = CPython 3.5 API); registration body; else
`PyErr_Format(PyExc_ImportError, "Python version mismatch: …")`. Strings in `.xtext`: `0x145157a5c` `"3.5"`, `0x145157a60`
the format, `0x1451576e0` `"Internal error in module::module()"`.

| module | `PyInit_*` | name string | store | `PyModule_Create2` | body (size) | rows | class / method / constant / module | sites |
|---|---|---|---|---|---|---:|---|---:|
| `Anno6` | `0x1415ec250` | `0x1451810f8` | `0x1415ec2c4` | `0x1415ec2db` | `0x1415ec380` (17,153 B) | 362 | 22 / 259 / 81 / – | 367 |
| `TextSources` | `0x14120de80` | `0x145157af8` | `0x14120def4` | `0x14120df0b` | `0x14120dfb0` (273,925 B) | 4,353 | 305 / 4,048 / – / – | 4,385 |
| `anno7` | `0x1415f0b30` | `0x1451814e8` | `0x1415f0ba4` | `0x1415f0bbb` | `0x1415f0c50` (470 B) | 1 | – / – / – / 1 | 1 |
| `rdmath` | `0x1415f06c0` | `0x145180da8` | `0x1415f0734` | `0x1415f074b` | `0x1415f07e0` (839 B) | 14 | 3 / 11 | 16 |
| `scriptengine` | `0x1415f0e30` | `0x145181508` | `0x1415f0ea4` | `0x1415f0ebb` | `0x1415f0f50` (339 B) | 7 | 1 / 6 | 7 |
| `uiscenes` | `0x14295c460` | `0x14535df80` | `0x14295c4d4` | `0x14295c4eb` | `0x14295c590` (14,773 B) | 8,548 | 2,167 / 6,380 / – / 1 | 8,548 |

Totals **13,285**: 13,219 confirmed, 66 inferred, 0 open; 10,704 method, 2,498 class, 81 constant, 2 module. Tool
caveat: Binary Ninja 6.0's export list puts `PyInit_TextSources` at `0x14120ae80` and `PyInit_Anno6` at `0x1415ec258`
(a `stc` / `int3`) — the PE export table is authoritative. `__doc__` (`0x145180d10`) set at `0x1415f0da0` / `0x14295c6f0`:
`0x1451814f0` `"Anno7 python api module"` (`PyUnicode_DecodeUTF8(…, 0x17, "strict")` at `0x1415f0d18`) / `0x14535df20`
`"Anno7 ui model interface classes"`.

**pybind11** (identified by literals): `__pybind11_module_local_v3_msvc__` `0x145056c00` (loaded `0x1400f7177`, stored
`0x1400f7182`); signature `"({%}, {str}) -> None"` `0x14517fc70` (used `0x141620be7`); `"generic_type: type \""`
`0x145056c38`, `"generic_type: cannot initialize type \""` `0x1450573d8`; `implicitly_convertible` via `0x140139660` /
`0x1400ee120`; `function_record` `+0x00` name, `+0x30` dispatcher, `+0x38` target, `+0x59` flags, `+0x68` scope (built
`0x141620ba8..0x141620bc7`; alloc `0x1400f2a10`, init `0x1400f2a70` `cpp_function::initialize_generic`). Idioms: name
from the caller (helpers `0x141610e30`, `0x14128b2d0`, name in RDX, fn in R8); name baked into a thunk (`0x141620b40`,
`0x141611080`).

Method: exact `.pdata` extents (fixed an earlier 16 KiB truncation of `0x1415ec380`); disassembly 3,313 / 40,844 / 121
/ 200 / 80 / 3,567 instructions plus 3,166 first-level callees (137 / 1,818 / 5 / 10 / 9 / 1,191); 29,537 operand
addresses, 10,717 strings; import slots in `.xtext` hold `IMAGE_IMPORT_BY_NAME` RVAs (`0x144eca428 → 0x5e52a8c →
"Py_GetVersion"`; the packer's loader replaces them at startup). Rules: **R1** last `LEA RDX` before a `CALL` with RCX =
scope; **R2** literal stored at `function_record+0` after `CALL 0x1400f2a10` in a callee; **R2c** R3 shape in a callee;
**R3** literal at `[class_record+8]` before `CALL 0x140147040`, then the class initialiser `0x1400f6d70`. Kind from
RCX abstract interpretation; confidence is about kind. Rows deduped per `(kind, name, owner)` (repeats
`GameObject.moveTo` ×3, `GameObject.moveToRadius` ×3, `ALL` ×2). Row example `Anno6 print method 1415ec4e1
0x1450539f4 confirmed` (`LEA RDX,[0x1450539f4]` at `0x1415ec4d3`, `CALL 0x141610e30` at `0x1415ec4e1`).

- **`Anno6`** classes: `Console` `0x14506ccb0`, `Logger` `0x14509463c`, `Game` `0x145052cc0`, `RecordObjRef`
  `0x1451396b0`, `Session` `0x1450be680`, `GameObject` `0x1450d6238`, `UI` `0x145053030`, `Net` `0x1451812c4`, `Render`
  `0x145052d04`, `Utils` `0x145181270`, `GameEvents` `0x145181218`, `SessionLoadedContext` `0x145134a50`,
  `SessionEnteredContext` `0x145134b80`, `CameraSequenceEventIdentifier` `0x14516eaa0`, plus thunk classes `Category`,
  `Severity`, `LogLevel`, `TextDisplayMode`, `Cheat`, `Debug`, `RenderEnableFlagType`, `SessionCameraControl` (12 class
  thunks). Rows: `print` `0x1415ec4e1`; `startScript` `0x1415ec50c` (`0x1450c8fd0`); `addWhiteListFilter` `0x1415ec6d7`;
  `startBuildModule` `0x1415ed5ff` (`0x145093a60`); `onSessionEnter`/`onCameraSequenceEnd` via `0x14161fda0`; 81
  constants (`ALL`, `NONE`, `SYSTEM`, `FILESYSTEM`, `ASSERTS`, `RENDERER`, severities `ALERT` … `VERBOSE`, cheats
  `NO_BUILDCOSTS`, `UNLOCK_ALL`, passes `EFT_TERRAIN`, `EFT_WATER`, cameras `FPS`, `FREE`, `POSTCARD`, debug `None`,
  `Error`, `Warning`, `Debug1`, `Debug2`) from `0x1415ec787` via enum helper `0x1415e92e0` (`PyUnicode_FromString` +
  `PyDict_Contains` + `PyObject_SetAttr`) or `0x14160a9c0` (`PyLong_FromLong`). `Debug.showVariableOptions`
  (`0x1415f004c`), `changeOwnerOfSelected` (`0x1415f0070`): thunk `0x14161fbe0` called at `0x1415f0027` → `def` helper
  `0x1412a0370`.
- **`TextSources`**: generated body, 67 KiB frame (`MOV EAX,0x106b0; CALL 0x1443d6670; SUB RSP,RAX` at `0x14120dfb6`);
  `TextSourceRoots` built at `0x14120e7fb` (`LEA R8,[0x145157b08]`), properties `Account` `0x14120e844`,
  `AccountSettings` `0x14120e8a2`, `Achievements` `0x14120e93d`; `GetAccount` `0x14120e890`; thunk `0x1412838a0` stores
  `+0 = arg2`, `+8 = arg3`. Classes `CAccountManagerTextSource`, `CAccountSettingsTextSource`,
  `CAchievementAssetTextSource`, `CAIConstructionManagerTextSource`, … 292 distinct owners over all members
  (`TextSourceRoots` 251, `COptionsManagerTextSource` 360, `CItemAssetTextSource` 180, `CGameObjectTextSource` 155,
  `CToolOneTextHelperTextSource` 118) — see §C row 9 for the property-only counts of §8.2.
- **`rdmath`**: `Vector2` `0x145180d48` (`__init__`, `x`, `y`), `Vector3` `0x145180d50` (`x`, `y`, `z`, `xy`, `xz`,
  `yz`), `Point` `0x145112a14` (`m_x`, `m_z` only — thunk `0x1415f0a52` has two property calls); `x` at `0x1415f08aa` →
  `CALL 0x141620470`, literal `0x1450509b8`; `add_property` `0x140984870`.
- **`scriptengine`**: `ScriptEngine` `0x1451814a8`: `__init__` `0x14163a9b0` (`0x145056f50`), `debugOutput`
  `0x141620b40` (`0x1451814b8`; `0x1415f101a` call without RDX; `LEA R12` at `0x141620b80`, `MOV [RAX],R12` at
  `0x141620bbc`, `PyObject_SetAttr` at `0x141620cf1` — the R2 case), `isFileExisting` `0x141620d80` (`0x1451814c8`),
  `get_data` `0x141620fc0` (`0x1451814d8`), `set_data` `0x141621200` (`0x145181470`), `get_mtime` `0x141621450`.
- **`uiscenes`**: 2,167 C++-qualified classes (`rdui::CBrowserDebugSceneObject`, `halo::CChoiceButtonBehaviourObject`,
  `phoenix::Vector3`), 6,380 methods; `rdui::CIntroSceneObject` → `Start`, `Stop`, `Finished` via `0x143b77890`;
  `phoenix::Color` → `r`, `g`, `b`; 18 property rows inferred.

Limits: one callee level (except `TextSources`, §8.2); class rows include enums (`py::enum_`); signatures/doc strings
excluded; static file. Scratch pipeline `%TEMP%\opencode\pyapi`: `pdata.py`, `step5_scan.py`, `step8_callees.py`,
`step9_collect.py`, `step10_resolve_all.py`, `extract3.py`, `final.py`; project `ghproj_fxo`
(`C:\Users\vadim\AppData\Local\Temp\opencode\annore\ghproj_fxo`); bodies `%TEMP%\opencode\pyinit\<module>.c`.

**Shipped-script cross-check** (`tools\annore\shipped\ScriptGrep`): 2,185 `.py`, 2 files reference a bridge module, 4
references: `benchmark/test1.py:11` `Anno6.Session.loadSession` (no), `benchmark/test1.py:14`
`Anno6.GameEvents.onSessionLoaded` (yes), `benchmark/test1.py:25` `Anno6.GameEvents.onMenuOpened.append` (no),
`system/stdoutcatcher.py:11` `Anno6.Console.print` (yes). `loadSession` occurs 6× only inside `UnloadSession` /
`ActionUnloadSession`; `onMenuOpened` absent in ASCII and UTF-16. Resolved (ENGINE-PYTHON-NAMES): the `.pyc` holds both,
so the scripts are stale; `Anno6` has 112/112 static-literal registrations; `GameEvents` registers 23 events; 10
lowercase aliases (`console`, `game`, `gameevents`, `session`, `ui`, `net`, `logger`, `render`, `utils`, `debug`) set by
`FUN_1415f1c00` (`engine-python-aliases.tsv`).

### 8.2 Depth 2: `uiscenes` names and `TextSources` owners (ENGINE-PYTHON-DEPTH2, 2026-11-08) — CONFIRMED

Project `ghproj_pydepth` (clone of `ghproj_claude_set`); `refs`, `_PeImage.scan_refs`, hand-parsed `.pdata`, functions
created in memory only.

**`uiscenes`: Python sees the C++-qualified name.** `refs 0x1453cd1b8` → one reference, `0x142c833d0 rip-rel op8d`. ASCII
scan: 4 occurrences of `CBrowserDebugSceneObject` (standalone `0x1453cd1b8`; inside qualified copies at `0x1454869c0`,
`0x145486d90`, `0x145486db8`). `.pdata` #138,696 `0x142c83380..0x142c834d3` (339 B, `RET` `0x142c834d1`) = magic-static
accessor: guard `0x142c83397`/`0x142c83399 CMP [0x14646e8f8]`/`0x142c8339f`; `0x142c833bc CALL 0x1440c20d0`;
`0x142c833c2 MOVUPS XMM0,[0x1462ed360]` (hash `0x20e651f5,0x40d1672e,0xcdb3928c,0x1e05b4d3`) → `0x142c833c9`
`[0x14646e900]`; `0x142c833d7` name → `0x14646e910`; `0x142c833de` typeinfo → `0x14646e918`; `0x142c833e5`/`0x142c833ec`
factory `0x1462ed378` → `0x14646e920`; `0x142c833f3` `[0x14646e928] = 2`; `0x142c83404 CALL 0x1443d5fb4`; `0x142c83409`
return. Descriptor `{u32[4] hash; char* name; void* typeinfo; void* factory; u32 n}` (0x30 B), referenced only at
`0x142c833af`, `0x142c83409`. Caller `0x14289c052` (alias `jmp` `0x142c834e0`) in `.pdata` #121,532
`0x14289b820..0x1428a2807` (28,647 B, 1,764 lines) = scene-object type-registry ctor, 561 × `FUN_142c7fee0()` /
`FUN_1428a2ae0(param_1, desc, create, destroy, &UNK_140b9a050)` (e.g. `FUN_1428bafe0`, `FUN_1428bb010`), a `std::map`
insert on the 16-byte hash (`FUN_1443d8d00(plVar9 + 4, param_2, 0x10)`). Python side (`0x14295c590`):
`0x14295cc8b` record+0 scope; `0x14295cc90 LEA RAX,[0x1454869c0]`; `0x14295cc97` record+8 name; `0x14295cc9c`/`0x14295cca3`
typeinfo `0x1461e56b8`; `0x14295cca8` sizeof 0x48; `0x14295cce2 CALL 0x140147040`; `0x14295ccf0 CALL 0x1400f6d70`;
initialiser `0x1400f6d99`…`0x1400f6da1`, `0x1400f6da5 CALL [0x144eca4f8]` = `PyObject_HasAttrString` (RVA `0x5e50a44`,
hint 600), `0x1400f6dab`/`0x1400f6dae JZ 0x1400f71d1` ("already registered"). `0x140147040` is a 21-byte spill stub
(`48 89 4C 24 08 / 48 89 54 24 10 / 4C 89 44 24 18 / 4C 89 4C 24 20 / C3`); capsule set `0x1400f7182` →
`PyObject_SetAttrString` slot `0x144eca508`. Population: 2,167/2,167 qualified (`rdui` 1,133, `phoenix` 993, `halo` 41).
Sample 11 (every 216th; qualified literal / store / short literal / ref): `halo::CBuildmenuButtonBehaviourObject`
`0x1454868c0` / `143c42fd8` / `0x1454c1768` / `0x1441b90f6` → `[0x1464c20a8]`;
`phoenix::ObservableArray<CCustomizeModeRotation>` `0x145488858` / `143ccf0c2` / none;
`phoenix::ObservableArray<CInfoTip_IconTextGridObject>` `0x14547ff30` / `143b1cf72` / none;
`phoenix::ObservableArray<CObjectMenuPublicServiceObject>` `0x14548e5d0` / `143e49acd` / none;
`phoenix::ObservableArray<CSideNotificationCategoryItem>` `0x145434008` / `14310f3b7` / none;
`rdui::CBrowserDebugSceneObject` `0x1454869c0` / `14295cc97` / `0x1453cd1b8` / `0x142c833d0`;
`rdui::CDocklandsTradeContractObject` `0x145461bb0` / `1436e6f5d` / `0x14538b278` / `0x142acdd99` → `[0x146450858]`;
`rdui::CMPLobbyCoopPlayerBtnsAccessibility` `0x14548ceb0` / `143db01f9` / `0x145445758` / `0x14337166a` → `[0x1464944b0]`;
`rdui::CObjectMenuScenarioRuinsSceneObject` `0x14548eca0` / `143e4e025` / `0x1454188b8` / `0x142f42b97` → `[0x146489468]`;
`rdui::CSecondPartyObject` `0x145442a80` / `1432df7c8` / `0x1453e76f8` / `0x142d4aadc` → `[0x14647c460]`;
`rdui::CWorldCardScenarioBadgesListObject` `0x145309840` / `142433229` / `0x1453fb078` / `0x142dec680` → `[0x146484ba8]`.

**`TextSources` owners: 1,374/1,374 confirmed, 0 reassigned.** Body `0x14120dfb0..0x141250db5` (first `MOV
[RSP+8],RCX`, `RET` `0x141250db4`), 40,844 instructions: `MOV` 17,978, `LEA` 15,129, `CALL` 4,692 (1,818 targets),
`XOR`/`STOSB.REP` 1,374/1,374, `NOP` 292, one prologue/epilogue, **0 branches** — linear simulation is the control
flow. Worked example `TextSourceRoots.Account`: `0x14120e7fb LEA R8,[0x145157b08]`; `0x14120e802 MOV RDX,[RSP+0xd38]`
(loaded at `0x14120e7f0`/`0x14120e7f3`); `0x14120e80a`; `0x14120e812 CALL 0x1412838a0`; slots `0x14120e817`,
`0x14120e81f`, `0x14120e827`, `0x14120e82f`, `0x14120e837`; `0x14120e83f`; `0x14120e844 LEA RDX,[0x145157838]`
"Account"; `0x14120e84b MOV RCX,[RSP+0xd50]`; `0x14120e853 CALL 0x141283980`. Property helpers `0x141283980`,
`0x141283a70`, `0x141283d30` → installer `0x140984870` → `PyObject_SetAttrString` at `0x140984a46`; all return
`param_1`. Chain links 1,631, decompiled 1,631: 1,318 return `param_1`, 313 also have a `swi(3)` trap (e.g.
`0x1412d5210`, `FUN_1400ee190` / `FUN_1443d81d4`), 0 otherwise. Conservative replay invalidating 3,056 unmodelled
writes (1,374 `MOV RDI,RAX`, 1,374 `MOV ECX,0x1`, 305 `MOV RAX,[RAX]`, `PUSH RDI`, `POP RDI`, `MOV EAX,ecx`) still
1,374/1,374. 194 owners = 194 thunk targets (`0x1412e10c0` 127, `0x1412838a0` 111, `0x1412cf480` 79); chain depth
median 14, p90 148, max 356 (`EnableAdvancedButtonMapping`). Top property owners: `COptionsManagerTextSource` 127,
`TextSourceRoots` 111, `CItemAssetTextSource` 79, `CGameObjectTextSource` 75, `CConstructionAreaTextSource` 38,
`CPropertyResidence7TextSource` 31, `CPropertyMonumentTextSource` 31, `COnlineManagerTextSource` 28. 2,979 other rows
(2,674 method + 305 class) not re-derived; 111 classes own only methods.

Sample (property, owner, call, RCX load, thunk call, thunk): `AICheats` `CCheatManagerTextSource` `141217e3c`
`141217e34 [RSP+0x3118]` `141217c2c` `0x1412aec00`; `AddAssemblyOptionsCount` `CItemAssetTextSource` `14122944f`
`141229447 [RSP+0x7050]` `14122802f` `0x1412cf480`; `AllowedInCurrentRegion` `CProductAssetTextSource` `141238508`
`141238500 [RSP+0xa870]` `1412380be` `0x1412eb1c0`; `Amount` `CConditionItemUsedTextSource` `141219fba` `141219fb2
[RSP+0x38a0]` `141219e0e` `0x1412b1230`; `Amount` `CTradeOfferInfoTextSource` `14124b78d` `14124b785 [RSP+0xf120]`
`14124b67b` `0x1413086a0`; `ArcticIllnessInfectionChance` `CPropertyIncidentInfectableTextSource` `14123ba29`
`14123ba21 [RSP+0xb4a8]` `14123b748` `0x1412f1010`; `AsBool` `CInfoTipContextValueTextSource` `1412274ff` `1412274f7
[RSP+0x6a40]` `1412273ed` `0x1412ce290`; `AvatarPortrait` `CMetaPropertyProfileTextSource` `14122d690` `14122d688
[RSP+0x8058]` `14122d57e` `0x1412d9920`; `BuildMode` `CBuildModeManagerTextSource` `141217134` `14121712c
[RSP+0x2e10]` `141217089` `0x1412acd00`; `CharacterGUID` `CNotificationTypeCharacterTextSource` `14122f48a` `14122f482
[RSP+0x8770]` `14122f403` `0x1412de190`; `ConditionKey` `CConditionGoodsInRangeBaseTextSource` `141219282` `14121927a
[RSP+0x35b0]` `14121923e` `0x1412b0ce0`; `ConditionKey` `CConditionQuestDeliveryTextSource` `14121b3b0` `14121b3a8
[RSP+0x3d30]` `14121b36c` `0x1412b2500`; `ConditionKey` `CConditionRecipeResearchCompletedTextSource` `14121d589`
`14121d581 [RSP+0x44b8]` `14121d545` `0x1412b3940`; `Costs` `CRenovatabilityCheckerTextSource` `1412441a5` `14124419d
[RSP+0xd3d8]` `1412440fa` `0x1412fd400`; `CurrentDelta` `CPropertyEcoSystemProviderTextSource` `14123a4a8` `14123a4a0
[RSP+0xaff0]` `14123a464` `0x1412ef160`; `DaytimeString` `CDaytimeManagerTextSource` `14121f79b` `14121f793
[RSP+0x4c58]` `14121f68b` `0x1412b70c0`; `EffectCategoryName` `CNewspaperEffectDescTextSource` `14122ec20` `14122ec18
[RSP+0x8550]` `14122eaa7` `0x1412dc670`; `GetUnlockConditionFluffText` `CRecipeAssetTextSource` `141243b54` `141243b4c
[RSP+0xd220]` `141243974` `0x1412fc670`; `HarshAirEventActive` `CGreenGameJamHelperTextSource` `1412260eb` `1412260e3
[RSP+0x6590]` `1412260a7` `0x1412cbe00`; `HighscoreData` `CMetaPropertyHighscoreTextSource` `14122cae4` `14122cadc
[RSP+0x7dd0]` `14122ca39` `0x1412d8760`; `IsArea` `CTextSourceObjectWrapperTextSource` `141248751` `141248749
[RSP+0xe5c8]` `14124863f` `0x141305090`; `IsMicMuted` `CVoiceChatTextSource` `14124c921` `14124c919 [RSP+0xf628]`
`14124c8dd` `0x141309fa0`; `IsWatered` `CPropertyWateredTextSource` `141242f97` `141242f8f [RSP+0xcf28]` `141242f53`
`0x1412fb660`; `MetaStorage` `CEconomyManagerTextSource` `14122038d` `141220385 [RSP+0x4fb8]` `141220349` `0x1412b81c0`;
`ObjectLists` `CAreaObjectManagerTextSource` `14121544a` `141215442 [RSP+0x27a0]` `1412153d3` `0x1412a9d30`.

TSV `engine-python-depth2.tsv` columns `module name previous_owner resolved_owner status evidence_address`; statuses
`confirmed`, `confirmed_reassigned` (0), `confirmed_qualified` (uiscenes sample). Scripts `%TEMP%\opencode\pyapi\`:
`t1_short.py`, `t1b.py`, `t1c.py` (`t1_sample.json`), `t1d.py`, `t1e.py`, `t1h.py`, `t2_valueset.py`
(`scan_TextSources.reg.json` → `t2_rows.json`, `t2_links.json`), `t2_audit.py` (4,081 `MOV RCX,[RSP+X]`, 610 `LEA
RCX,[RSP+X]`, 1,374 `MOV ECX,imm`, 0 unmodelled), `t2_conservative.py`, `t2_links.py` (`t2_link_returns.json`),
`t2_sample.py`, `t2_tsv.py`; `set ANNO_JVM_MAX=4g`; `ghidra.ps1 --project ghproj_pydepth refs 0x1453cd1b8`, `py-query
…\t2_valueset.py`, `…\t2_links.py`.

---

## 9. Tooling

`AGENTS.md` §"Ghidra projects", §"Tooling: the Ghidra wrapper" and §"Reverse-engineering methods" are binding and
current (Ghidra `tools\Ghidra_12.3-DEV_2026-11-24`, PyGhidra 3.3.0 in `%LOCALAPPDATA%\IslandEditor\ghidra-py315`,
project root `C:\Users\vadim\AppData\Local\Temp\opencode\annore`, `ghproj` authoritative and never written,
`ghproj_anim` the symbol-annotated copy). Deeper commands: `tools/annore/POWER.md`. This part keeps only what those
do not say; where an older source differs, AGENTS.md wins (§C row 3).

### 9.1 Ghidra workflow notes (archive/testings/GHIDRA-WORKFLOW, historical, 2026-11-07)

Docs read from the then-installed 12.2 distribution: `support/analyzeHeadlessREADME.html`,
`MicrosoftCodeAnalyzer/ghidra_scripts/RunRttiAnalyzerScript.java`, `FixUpRttiAnalysisScript.java`,
`Decompiler/ghidra_scripts/RecoverClassesFromRTTIScript.java`, `Base/ghidra_scripts/DemangleAllScript.java`,
`FindUndefinedFunctionsScript.java`, `FindInstructionsNotInsideFunctionScript.java`, `ExportFunctionInfoScript.java`,
`BSim/README.md`, `PyGhidra/README.md`. Capabilities: `analyzeHeadless` (`-import`/`-process`, `-max-cpu <n>`,
`-preScript`/`-postScript`, `-readOnly`, `-noanalysis`, `getScriptArgs()`, `<Script>.properties` + `-propertiesPath`),
RTTI scripts, `DemangleAllScript`, FID/BSim, `DecompInterface`, data types, `PrintFunctionCallTreesScript`, Version
Tracking / `CompareAnalysisScript`, Debugger/P-code, `support/pyghidraRun`, Ghidra Server. Loop: `analyzeHeadless
<projectDir> <projectName> -import <binary> -max-cpu 8 -scriptPath <scripts> -postScript Stats2.java`.
`-analysisTimeoutPerFile` is seconds (`0` = immediate timeout; use e.g. `86400`).
- `ghproj_isl` had 213,155 functions but 258,297 instructions (one-byte placeholders) — the manual find-string →
  create-function → decompile loop was a repair for missing analysis.
- Full `ghproj`: `FUNCTIONS_TOTAL=272473`, `FUNCTIONS_NONEXTERNAL=272338`, `SYMBOLS=342095`, `DEFINED_DATA=2281106`,
  `DEFINED_STRINGS=67511`, `INSTRUCTIONS=37889831`. `Decomp.java` shows e.g. `D3D12CreateDevice(plVar6,0xc000,
  &DAT_1451f5840,…)` (FL 12.0) and `CRenderEngine::Create` choosing `data/config/engine/enginesettings/default.xml` or
  `extended.xml` (`bVar1 & 2`) → `FUN_140051850` → `FUN_141c35170`.
- RTTI: 28,122 `.?AV` short IDs (`.?AVBAB`, `.?AVBAC`, `.?AVBAD`); `RecoverClassesFromRTTIScript`: "This program does not
  contain RTTI."; `MarkAnalyzed` flips the flag only. (The PE-level RTTI scan of §2.3 does recover the structure.)
- Results of the manual repair: `CEngineSettings` vtable `0x1451f1968` (0x1b8 B, ctor `0x141c34cd0`); `CRenderEngine`
  0x410 B, ctor `0x141c376e0`, vtables `0x1451f5638` (device type 0) / `0x1451f3fb8` (type 1), created in
  `CRenderInterface::CreateEngine` `0x141c43a10`, 40 manager slots `+0xf0..+0x230`, 26 renderer slots `+0x230..+0x300`;
  `rd3d` method/message map (128 entries); `CSessionTerrain` textures; `SerializeBinary` fields
  `Deltas/Downsampled/QuantBits/ScaleFactor` (primary `ANNO1800-16-RENDERER-CORE.md`).
- **`anno1800_strings.txt` (`C:\Users\vadim\AppData\Local\Temp\opencode\anno1800_strings.txt`) is incomplete**; byte scans
  (ascii/utf16): `VSYNC` 1/0, `QualitySetting` 2/0, `Anti-Aliasing` 1/0, `SMAA` 2/0, `ViewDistance` 5/1, `ScreenXSize`
  1/0, `FullscreenType` 1/0, `RefreshRate` 1/0, `Gamma` 4/1, `LightBoundToCamera` 2/0, `FSRUpscaling` 1/0,
  `FeedbackQualityLevel` 1/0, `DisableTMMU` 1/0, `EnableAnimationPruning` 1/0, `EnablePropLoading` 1/0, `DeviceType`
  2/0, `PreferLocalFiles` 1/0, `InitFileVersion` 1/0, `DebugInfoServerName` 1/0. Never conclude "not in the binary"
  from it; `IslandBaseTexture` is UTF-16.

### 9.2 `ghidra.ps1` reference detail (reference/testings/ANNOTOOL, 2026-11-07)

Files: `tools\annore\ghidra.ps1` (CLI; shim `%TEMP%\opencode\annore\ghidra.ps1`), `tools\annore\ghidra_session.py`
(`open_session()` + `Session`; `with open_session() as s: s.decompile("14004ddb0")["code"]`), `tools\annore\ghidra_cli.py`.
Measured on `ghproj_anim` (272,473 functions, 342,095 symbols, 2,281,106 data): `pyghidra.start()` 4.0 s, project 0.2 s,
`Program` 3.3 s, one decompile 0.3 s, five 1.7 s, string scan 11.5 s first / 0.2 s cached, name search 2.5 s, `grep`
over `corpus\named.c` (45.6 MB) 0.25 s, 14-query `py-query` demo 14 s wall / 4.1 s in session.
Commands as of that date: `py-query <script.py>` / `--expr`, `decomp` (`--create` memory-only, `--raw` disables
"eliminate unreachable code", `-o FILE`), `xref`, `vtable`, `funcs` (`--regex --limit N --all --callers`), `grep`,
`disasm`, `hex`, `ptrstr`, `info`, `role`, `callees` (`--depth N`), `callers`, `fields`, `const`, `verify`, `dumpall
<out.c> [named|all|range]`, `corpus [named|all|range <f> <t>]` (`--list`), `namescan [--limit N]`, `symbolise [--copy
DIR] [--limit N] [--dry-run]`; global `--project`, `--program`, `--root`, `--corpus-dir`, `--install` (env
`ANNO_PROJECT`, `ANNO_PROGRAM`, `ANNO_PROJECT_ROOT`, `ANNO_CORPUS`, `ANNO_GHIDRA_INSTALL_DIR`). The current command
list (adds `clone`, `entry`, `whereis`, `pe`, `inventory`, `find`, `refs`, `recover`, `callargs`, `stores`, `emu`,
`fsearch`, `searchbytes`, `dossier`, `path`, `rename`, `diff`) is in AGENTS.md; `symbolise` is not listed there.
Verified outputs: `info` → `ghproj_anim`, `x86:LE:64:default compiler=visualstudio:unknown`, imagebase 140000000,
functions 272473, symbols 342095, blocks 20, strings 67506 `scope_strings=9415`; `decomp 141c42170` → body
`141c42170..141c423ce`; `xref 141c42170` → `REF 159b2ba04` (the `.pdata` entry — AGENTS.md) and vtable slots
`1451f18d0`, `1451f3fc8`, `1451f5648`, `REFS=7`; string xref `1450ff6d0 "DisableTMMU"` → `140a6f8d0` in
`FUN_140a6f7a0`, `14520ea70 "FSR_FP16_PATH"` → `141ee3a8d`, `141ee3afc` in `FUN_141ee3930`; `vtable 1451f5638 6` →
`141d1d020`, `14004ee00 _guard_check_icall`, `141c42170` (ExecutePassList, slot 2), `14004ee00`, `140068c00
?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ` (ICF), `141d1d070`; `funcs` → `141c3db80 rd3d__CRenderEngine__DefineRenderPassIO`
326 B callers=149, `141c3f7b0 …__Create` 2856 B, `141c40930 …__TestDevice` 544 B, `141c40ce0 …__BeginFrame` 1491 B.
`grep` memory-maps the corpus and bisects `// ==== 0xADDR name` headers (flags `-i`, `-F`, `--context N`, `--limit N`,
`--functions`, `--file named|renderer|all|<path>`, `--addr <hex>`, `--list`); example hits `main` `14004ddb0` (770 B,
reads `__argc/__argv` `1443e9718`/`1443e9720`, calls game init `1400de180`, reached via `159a40020 -> 159a3f000`);
`grep 1451f5920 --functions` → `141d21240 rd3d__CDevice3D11__Reset`, `141d22760 …SetupSwapChain`, `141d30d90
rd3d__CFrameBuffer11__Create`, `141d44ef0 rd3d__CDevice3D12__Reset`. Corpus then: `named.c` 45.6 MB 10111 functions
(5,121 log-string names + 4,520 `thunk_FUN_*` + 275 mangled + ~195 others), `named.c.headers.tsv`, `named.c.index.tsv`,
`renderer.c` 21.5 MB 8225 functions. `py-query` globals: `session`/`s`, `program`, `currentProgram`, `monitor`,
`addr`/`toAddr`, `decompile`, `xrefs_to`, `vtable`, `strings`, `strings_matching`, `disasm`, `hexdump`, `ptrstr`,
`find_functions`, `func_info`, `getFunctionAt`, `getFunctionContaining`, `getDataAt`, `hexa`, `out`, `err`; demo
`tools\annore\query_demo.py` (e.g. `xrefs_to 1451f5638: 4 refs, first=141c43a8d`, `MOV qword ptr [RSP + 0x8],RCX`).
Read-only: transient open (`ProjectManager.openProject(locator, restore=false, isTransient=true)`); on `ghproj` program
files (`idata\00\~00000000.db\db.*.gbf`, `idata\00\00000000.prp`) unchanged, only `idata\~index.dat`, `idata\~index.bak`,
`versioned\~index.dat`, `versioned\~index.bak`, `project.prp` refreshed (115/115/63/63/164 B); `decomp 141c00000 --create
--project ghproj_ro` → gone on reopen. `corpus range 141c00000 142000000 --limit 3` → `DUMPED=3 FAILED=0`, headers
`141c000d0` (562 B), `141c00310 thunk_FUN_14f8cdcb0` (5 B), `141c00390` (498 B). `symbolise` refuses `ghproj`, copies to
`<project>_sym`: `--dry-run` → `scope_strings=9415 candidates=5121` (e.g. `1443e1174 std__nullptr_t`); on
`ghproj_textures` → `ghproj_symtest` `scope_strings=29 candidates=25`, `RENAMED=25 SKIPPED=0 FAILED=0`; on `ghproj_anim`
`RENAMED=0 SKIPPED=5121`. Gotchas: `Memory.getBytes(Address, int)` absent in 12.2 (use `FlatProgramAPI.getBytes`);
`mem.getLong()` int → `str()` → hex re-parse lands elsewhere (`Session.addr()` uses `AddressSpace.getAddress(long)`);
`ProjectLocator` needs absolute paths; string-table cache `%TEMP%\opencode\annore\cache\strings.<project>.tsv`
(fingerprint excludes `~index.dat`, `project.prp`, `tmp*.ps`); `-o` collides with `-OutVariable`/`-OutBuffer`
(forwarded as `--out`); PowerShell 5.1 execution policy (use `pwsh`); project `.lock` → 40 s retry, `ANNO_LOCK_WAIT`
(`0` fails at once); the stale machine `GHIDRA_INSTALL_DIR` pointed at a deleted 12.1.4 tree.

### 9.3 Binary Ninja MCP (tools/BINJA-MCP-TOOLS, 2026-11-10)

Read from the running server's `tools/list`: **75 tools** (`?` = optional). Read-only use per memory note (view_1 =
117, view_3 = 1800; `bn_data_xrefs_*` misses strings). Analysis: `bn_analysis_abort`, `bn_analysis_status`,
`bn_analysis_update`, `bn_analysis_update_and_wait`. Views: `bn_binary_view_get_active`, `bn_binary_view_info`,
`bn_binary_view_list` (?offset, ?limit), `bn_binary_view_set_active` (binaryView), `bn_binary_view_triage`. Calling
conventions: `bn_calling_convention_list`, `bn_calling_convention_set` (function, ?arch, callingConvention). Comments:
`bn_comment_delete`, `bn_comment_get`, `bn_comment_set`. Data: `bn_data_at` (address), `bn_data_variable_define`
(datavar, ?definition, ?source, ?type, ?options, ?includeDirs, ?importDependencies), `bn_data_variable_list` (?offset,
?limit, ?address, ?start, ?end, ?length), `bn_data_variable_undefine`, `bn_data_xrefs_from` / `bn_data_xrefs_to`
(address, ?length, ?offset, ?limit). Lists: `bn_entry_point_list`, `bn_export_list`, `bn_import_list`,
`bn_relocation_list`, `bn_section_list`, `bn_segment_list`, `bn_string_list` (+ ?query, ?previewBytes), `bn_symbol_list`,
`bn_symbol_list_at`, `bn_function_list`, `bn_function_search` (query). Function views (function, ?arch, ?offset,
?limit): `bn_function_basic_blocks`, `bn_function_callees`, `bn_function_callers`, `bn_function_complexity`,
`bn_function_decompile` (Pseudo C), `bn_function_disassembly`, `bn_function_il` (?level, ?ssa, ?form),
`bn_function_info`, `bn_function_prototype_get`, `bn_function_prototype_set`, `bn_function_stack_layout`,
`bn_function_xrefs_from`, `bn_function_xrefs_to`, `bn_variable_list`, `bn_variable_rename`, `bn_variable_set_type`.
Memory: `bn_memory_read` (address, length). Items/projects: `bn_open_item_close` (?save), `bn_open_item_list`,
`bn_open_item_open` (path, ?kind, ?setActive), `bn_open_item_save`, `bn_project_file_list`, `bn_project_file_open`
(?projectFile, ?pathInProject). Sections: `bn_section_create` (section, start, length, ?semantics, ?typeName,
?alignment, ?entrySize, ?linkedSection, ?infoSection, ?infoData, ?skipAnalysisUpdate), `bn_section_delete`,
`bn_section_modify` (?newSection …). Symbols: `bn_symbol_define` (symbol, name, ?type, ?binding, ?namespace, ?ordinal),
`bn_symbol_rename` (newName), `bn_symbol_undefine`. Types: `bn_type_define`, `bn_type_delete`, `bn_type_enum_create`,
`bn_type_enum_modify`, `bn_type_info`, `bn_type_list`, `bn_type_parse`, `bn_type_rename` (type, newType),
`bn_type_search`, `bn_type_struct_create`, `bn_type_struct_modify`, `bn_type_union_create`, `bn_type_union_modify`,
`bn_type_xrefs_from` (?recursive), `bn_type_xrefs_to` (?maxItems). Known BN traps on this exe: wrong `PyInit_*`
export addresses (§8.1) and the Phoenix id/label drift (§5).

### 9.4 RenderDoc capture route (tools/RENDERDOC-CAPTURE, 2026-11-07…24)

**Working route (2026-11-24): launch shim** — 11 Old World captures (`water/ANNO1800-WATER.md` §K.E), ported from the
Anno 117 method (`docs/anno117/tools/RENDERDOC-CAPTURE-117.md` §3): `Bin\Win64\Anno1800.exe` → `Anno1800.real.exe`, a
6 KB shim runs `renderdoccmd capture --opt-hook-children`; Steam's `/wait -uplay_steam_mode` relaunch passes through it
(overlay "Capturing D3D12").
```
pwsh -File tools\rdc\anno1800\install-capture-shim.ps1
pwsh -File tools\rdc\anno1800\launch_capture_session.ps1
pwsh -File tools\rdc\anno1800\capture_now.ps1 -Label <region>_<view>
pwsh -File tools\rdc\anno1800\capture_zoom_ladder.ps1 -Label <name> -Steps 3
pwsh -File tools\rdc\anno1800\restore-game.ps1
```
Captures: `C:\Users\vadim\Desktop\IslandEditor-Old-data\anno1800-water-captures\<label>_frameNNN.rdc` +
`captures-index.jsonl`; labels `<region>_<place>_<view>`; the session holds `%TEMP%\gpu-replay.lock` (AGENTS.md "One GPU
job at a time").
**Dead routes (measured).** Profile is the OneDrive-redirected **JSON** `C:\Users\vadim\OneDrive\Documents\Anno
1800\config\engine.ini`, key `"RenderEngine": { "LoadRenderDocDLL": true }` (an INI at the game root does nothing;
backups `engine.ini.bak-2026-11-07`, `engine.ini.bak-2026-11-12`). 2026-11-07 setup: key string `0x1450ff6e0`,
`renderdoc.dll` v1.47 in `<game>\Bin\Win64\` (bare name `0x1451f6b20`), launcher `Desktop\anno-fps\start-renderdoc-capture.ps1`
(`-Benchmark` → `/benchmark`), Steam app 916440. 2026-11-12 binary check: `refs 0x1451f6b20` → 2 probes, `FUN_141d21a80`
(`0x141d21aa1`) and `FUN_141d457b0` (`0x141d457e0`) call `GetModuleHandleW` and return a tool code (1
`WinPixCaptureExperiment.dll`, 2 `renderdoc.dll`, 4 `Nvda.Graphics.Interception.dll`/`nvperfapi64.dll`, 5
`shimd3d12_64.dll`); `refs 0x1450ff6e0` → 1, `0x140a6f8bd` in `FUN_140a6f7a0`, stores the flag at `+0x34` — **no
`LoadLibraryW("renderdoc.dll")`**; live `+0x34` stayed 0. `renderdoccmd capture` exits in 1.2 s (hands off); Steam
under `--opt-hook-children` gives 0 `steamwebhelper`, no window (two attempts, 2.5 min); `AppInit_DLLs` global hook
not taken. Undo: key false, delete the DLL (Steam verify does not remove it).
Questions for a capture: baked arrays (`DrawTerrainNode` binds `cBakedDiffTexArray`/`cBakedHeightTexArray`/
`cBakedSpecTexArray`/`cBakedNormalTexArray`: size, array size, mips, format), `cTrnBakedTexArrayIndex` in
`cbTerrainNode` (b1 space3), `TerrainBakeSplat` (MRT ×4) counts and area, Present sync interval/flags/latency waitable,
shadow targets (`engine/TERRAIN-BAKE-PORT.md` §5). Cite values as `capture <file>.rdc, event N`.

### 9.5 RenderDoc playbook (tools/RENDERDOC-PLAYBOOK, 2026-11-11)

RenderDoc **1.47.0.0** (`C:\Program Files\RenderDoc\qrenderdoc.exe`, `renderdoccmd.exe`), docs <https://renderdoc.org/docs/>
v1.47: `getting_started/quick_start`, `how/how_capture_frame`, `window/capture_attach`, `window/pipeline_state`,
`how/how_debug_shader`, `how/how_inspect_pixel`, `python_api/index`, `python_api/python_module`,
`python_api/examples/{pipe_state,history_debug,resource_usage}`, `behind_scenes/d3d12_support`,
`getting_started/tips_tricks`, `python_api/renderdoc/{replay,shaders}`. Only RenderDoc gives the value + expression pair
on one draw; a capture is one frame ("not in the capture" ≠ "not in the game").
Routes as written on 11-11: A game loads the DLL (later proven dead, §9.4/§C row 4), B *Capture Child Processes*, C
*Launch Application*; injection is a last resort (only into processes that have not used the API). Options: F12/Print
Screen captures the **next** frame; *Ref All Resources* (default off) for unbound resources; *Enable API validation*;
*Seconds Delay* pointless; *Queue Capture of Frame N* counts from the first `ID3D12Device`; *Collect Callstacks* useless
(protected exe). Size 0.7–2.5 GB per frame (`work\captures\*.rdc`; persistent maps copied, warnings at "1GB and above")
→ one capture per question, extract to JSONL. Windows: Texture Viewer (texel values, mip/slice, pixel → History /
debugger), Event Browser (EIDs, bookmarks Ctrl-B, Ctrl-1…0), Pipeline State (reflection names, CB contents, HTML export;
unused bindings hidden — *Show Unused Items*, red = empty-but-used, state **after** the action), API Inspector, Mesh
Viewer, Timeline Bar. Shader debug: D3D11/12/Vulkan; **"Geometry and tessellation shaders are not yet debuggable"** —
terrain is Vertex + Hull + Domain + Pixel (`anno1800_frame100367.rdc.draws.jsonl` `stages`), so debug the producing
compute dispatch or pixel shaders; run-to-sample, run-to-NaN, F10/Shift-F10, F9, watch casts `,u ,i ,f ,x ,o ,b ,c`;
stripped `.fxo` → assembly stepping. Python: inside the UI (`qrenderdoc.exe --python tools/rd_extract.py`, env
`RD_CAPTURE`/`RD_SKIP`) or standalone (`InitialiseReplay`/`ShutdownReplay`, no `GetBlockingController`/`CurPipelineState`).
Calls: `renderdoc.OpenCaptureFile()`, `cap.OpenFile`, `cap.OpenCapture(ReplayOptions(), progress)`, `ctrl.GetRootActions()`,
`ctrl.GetStructuredFile()`, `action.GetName(sf)`, `ctrl.SetFrameEvent`, `ctrl.GetPipelineState()`,
`pipe.GetShaderReflection(ShaderStage.…)`, `pipe.GetConstantBlock`, `ShaderConstant{name, byteOffset, type}`,
`ctrl.GetCBufferVariableContents`, `ctrl.GetBufferData`, `pipe.GetReadOnlyResources`, `pipe.GetReadWriteResources`,
`pipe.GetAllUsedDescriptors(True)`, `ctrl.GetUsage(id)` (find the writer), `ctrl.DebugPixel`, `ctrl.DebugThread`,
`ctrl.DebugVertex`, `ctrl.ContinueDebug`, `ctrl.FreeTrace`, `ctrl.DisassembleShader`, `ctrl.GetTextures`,
`ctrl.GetResources`, `ctrl.SaveTexture`, `ctrl.PixelHistory`, `ctrl.GetPostVSData(…, MeshDataStage.GSOut)`;
`ShaderDebugState` (`stepIndex`, `nextInstruction`, `callstack`, `changes`), `trace.instInfo`, `SourceVariableMapping`.
**Trap:** D3D12 CBs are a ring — key dumps by `(key, event)` (keying by key alone made 159 of 388 pages look
multi-node, `work\captures\node-dump-388\nodemap.py`).
`cNodeHeightMap` procedure (`docs/audit/ENGINE-NODE-TEXTURES-2026-11-11.md`; 528² `R8_UNORM`, mips 528/264/132/66, none of
the tested encodings, byte-equal 0 of 58, correlation ≈ 0.4): (1) `GetUsage` → writer (`CS_ResourceRW`/UAV/
`ColorAttachment`/`CopyDst`/`Clear`); (2) raw producer constants via `GetConstantBlock` + `GetBufferData` with offsets;
(3) `DebugThread((0,0,0),(0,0,0))` to the R8 store; (4) cross-check the 388-page dump
(`anno-editor-trunk\work\captures\node-dump-388`: min 0 on all 58 pages, max 138…255, 26–177 values; absolute height
spans 5–9 LSB → page-relative encoding). No writer → Timeline Bar. Rules: never attach a debugger to the game; NodeMask 0
only, captures not portable; read values not names; `.dds` opens directly. Artifacts: captures
`C:\Users\vadim\Desktop\anno-editor-trunk\work\captures\*.rdc` (2.48 GB `anno1800_frame100367`), `anno-editor-trunk\tools\rd_extract.py`
→ `.draws.jsonl`, `.blocks.jsonl`, `.resources.json`, `.extract.log`; `node-dump-388\` (388 `.dds`, `dump.log`,
`node-map.csv`); `IslandViewer <game> <island> --dump-height-pages <dir>` (`src/IslandEditor.Viewer/Terrain/TerrainHeightPages.Dump.cs`).
Primary for results: `ANNO1800-09-TERRAIN-PAGES-MESH.md`.

### 9.6 Runtime capture and the live reader (tools/RUNTIME-CAPTURE, 2026-11-03…11)

Questions: `cLgtAmbient`/`cLgtDiffuse` values and the tint composition (structure from
`reference/testings/AGENT-LIGHT.md`: `ambient + diffuse·max(N·S,0)·π·0.25`). Install check (2026-11-03): RenderDoc then not
installed (later 1.47, §9.5); no Denuvo; DRM `Bin\Win64\steam_api64.dll`, `Bin\Win64\UplayR2Unlocker.jsonc`; D3D12 FL
12.0, RTX 4090. Procedure then: Launch Application → F12; read the terrain draw (PS binds two `Texture2DArray` `t14`,
`t15`; `TerrainDefault` technique 0), `cbPerFrame` (748 B) lighting, `cNodeTintMap` (`t1`) / `cTerrainTintTex` (`t11`)
statistics and `_SRGB` (`BC1_UNORM_SRGB` hypothesis), `TerrainBakeSplat` blend state (`AGENT-MATSHADER.md` §8), the
terrain PS vs `l_terrain.fx`. Fallback: Ghidra 12.1+ `Debugger-agent-x64dbg` (`python3 -m pip install --no-index -f
Debugger-rmi-trace\pypkg\dist -f Debugger-agent-x64dbg\pypkg\dist x64dbg_automate protobuf`, `local-x64dbg`, hardware
breakpoint on `settings+0xD4` for the `+0x90` vs `+0x198` question); `ret-sync` / `Gx64Sync` lighter.

**First live session (pid 30468, breakpoint — the method that crashed the game once; superseded by the reader):** upload
at `0x141e68674` (`mov r8d,2ECh` / `mov rdx,rdi` / `call [rax+48h]`), 748 B from RDI: `+0x120` 1.3955 ×3; `+0x130`
`cLgtDirection` (0.1927, -0.6118, 0.7672) (time-of-day adjusted, `FUN_141c719f0`); `+0x140` negation; `+0x170` (2.4519,
2.7706, 2.9152) blue; `+0x180` (3.7558, 2.6097, 1.0455) warm. `01_psTerrain.asm` (`cbPerFrame` = `CB3`): lines 977-985
reflection cube (T26/T27) × albedo × `CB3[0][23]` (= `+0x170` ambient/sky); 1004 `mul r8.xyz, r3.zzzz, CB3[0][24]` (AO
from `cOcclusionProbeTex`, `+0x180` diffuse/sun); 1021-1022 `dp3 r4.w, r0.xyzx, -CB3[0][19]` (N·L, `+0x130`); 1046-1048
`×0.25`; `0.7·(1−N·S)²` normal blend 1005-1010 — CONFIRMED (shader + two sessions). HDR > 1, not pasted raw. Not
located: the `(0.30, 0.37, 0.40)` non-complex `EnvIrradiance` branch (`functions_pbr_lighting.fxh:356-360`;
`USE_COMPLEX_LIGHTING` for terrain, `engine/TERRAIN-DEFINES-RE.md`); writer of `+0x170..+0x188` NOT FOUND.

**Live reader `tools/annore/live_read.py`** (`OpenProcess` + `ReadProcessMemory` + `VirtualQueryEx` + `EnumProcessModules`;
no debugger): `python tools\annore\live_read.py` (auto pid, statics), `… 27868`, `--no-scan`, `--scan`, `--full-scan`
(remove the 2 GB budget). Exit 0 values / 1 no session. Static chains: `CEngineSettings` = `*(0x1462bc5e8)`
(`FUN_141e678a0` reads it and `+0x4c`; tier `+0x90`, LOD0..4 `+0x30..0x40`); `cbPerFrame` = `*(0x1462bc5f8) + 0x60`
(`case 6` of `FUN_141d37919` allocates `0x390`; `FUN_141e678a0` uploads `0x2ec`; owner INFERRED from
`FUN_141d57320` / `FUN_141d57630` walking `+0x378..0x388`); `CAmbientSettings` = `*(*(0x1462bc7d0) + 0x4d60) + 0x1048`
(`FUN_141e95bc0` → `FUN_141e43a90(*(param_1 + 0x4d60) + 0x58, …)` → `FUN_141c719f0(param_1 + 0xff0)` reads
`+0x6f8/+0x6fc/+0x700`). Output 2026-11-03 pid 27868 (base `0x7FF7109B0000`): `CEngineSettings` `0x14F3DC42F90` view 750,
LOD 30/60/100/200/600; `CAmbientSettings` `0x14F3E9C5DE0` doc Moderate_01 (4 docs share the direction), wave amp 0.25,
chop 1.6, size 800, damping 0.5, seed 13, viewdepth 12; deep (0.054902, 0.160784, 0.270588), shallow (0, 0.776471,
0.815686) vs doc (0, 0.77, 0.82), max delta 0.006471; `cbPerFrame` `0x14F3E193E90` (object `0x14F3E193E30`):
`+0x130` (0.163367, -0.625444, 0.762976, 2.44006), `+0x140` inverse w 1, `+0x170` (1.802912, 2.152930, 2.724705, 0),
`+0x180` (3.263201, 2.702676, 1.878974, 0.63). Settled: `+0x6F8` is the document vector (`moderate_01.xml`
`<TimeEnabled>0</TimeEnabled>`); `FUN_141c719f0` writes adjusted vectors to `+0x6d4`/`+0x6ec`, never `+0x6f8`;
`cbPerFrame +0x130` is copied from `DAT_1462bc798 + 0xb0` (§C row 13); shallow water off by 0.006471 so colour is not an
anchor; anchor `(0.25 at +0xB30, 12.0 at +0xB44)` matched 23 areas (`0x14` gap = `WaveAmplitude`, `WaveChoppiness`,
`WaveSize`, `WindDamping`, `WaveSeed`; one with `|light| = 0`); `+0x18C` 0.63 = `<Exposure>0.630000` (INFERRED exposure).
Signature correction: direction w = scale 2.44006 (`DAT_1462bc798 + 0x154`), inverse w = flag (`+0x1AC`, `fVar42`) →
implemented "unit triple at `p`, exact negation at `p+0x10`, `1.0f` at `p+0xC` or `p+0x1C`"; region test 2.67 MB → `strict
0, relaxed 1`, one hit. Failure modes: `NO SESSION  Anno1800.exe is not running`; `… module not found in pid N`;
`DAT_1462bc5e8 is null (engine not initialised)`; `CAmbientSettings not resolved`; `cbPerFrame not found by signature
within the N GB budget; try --full-scan` (stubbing `find_anno_pid`). A full walk (17.6 GB of ~19 GB, 214 s) coincided with
a WER `AppHangTransient` and exit — budget 2 GB default; 0.25 GB scan 0.5 s.
**File-level order (ETW):** `wpr -start FileIO -filemode` (~7.7 GB) → `wpr -stop load_capture.etl` → `tracerpt
load_capture.etl -o load_capture.csv -of CSV -y` (~29 GB, ~14 min) → `python tools\annore\parse_fileio.py <etl>`; regex
parsing (Create: last quoted path + first 16-hex FileObject; Read: second 16-hex token). Limit: `.ctt`, `.tmc`, `.dds`,
`.fxo` live inside `.rda` → only the archive schedule is visible (primary `ANNO1800-08-LOAD-SEQUENCE-STREAMING.md`).
Tint composition: `UncompressTintColor` (`functions_terrain.fxh:95-126`).

### 9.7 Build (process/BUILD, 2026-11-08)

Projects: `src\IslandEditor.Core\` (GameInstall, GameProfiles, GamePathTable, models, localization),
`src\IslandEditor.Formats\` (RDA 2.2, FileDB, file.db index, checksum), `src\IslandEditor.Dds\`,
`src\IslandEditor.Sequence\` (SequenceCore), `src\IslandEditor.Viewer\` (IslandViewer, DX12); `third_party\`
(AnnoMods.BBDom, Vortice/DXC, D3D12 Agility SDK — tracked build inputs, see `third_party/README.md`); `tools\`
(RdaConsole, DdsAudit, FileDbDiff, RDA-Reader-Tools/texconv, annore). One solution builds everything:
`dotnet build IslandEditor.slnx -c Release` from the repository root.
`dotnet build src\IslandEditor.Sequence\IslandEditor.Sequence.csproj -c Debug`; `… src\IslandEditor.Viewer\IslandEditor.Viewer.csproj
-c Debug` (build to a scratch `-o` when another run uses `bin`). The viewer reads only `<game>\maindata`
(`GameFileDatabase.Open` → `RdaFileSystem` → `ArchiveGameDataSource`; `--package` refused). `$viewer =
"src\IslandEditor.Viewer\bin\Debug\net10.0-windows\IslandViewer.dll"`: `--list-islands $game`, `$game moderate_l_01
--screenshot frame.png --size 1280x720` (verification shots 3840x2400 per memory note), `--dump-props`; options `--size WxH`,
`--no-props`, `--no-tint`, `--no-water`, `--level <n>`, `--yaw/--pitch/--distance/--target`, `--stream-budget`,
`--stream-walk`, `--stream-shots`, `--trace-reader`, `--probe`, `--software`. `$core =
"src\IslandEditor.Sequence\bin\Debug\net10.0\SequenceCore.dll"`: `dotnet $core "<game folder>" [islandName]` prints
`file.db`, `checksum.db`, archive order (`ArchiveFiles`), boot documents (`assets.xml`, `properties.xml`, `templates.xml`),
`gamedata.data`/`rd3d.data`, the rd3d header (`FileDbSchema`), island names, bundle/page set, the 10-step verification.
Tests `dotnet test tests\IslandEditor.Tests -c Release` (xUnit, no install needed). Gates: `--island-audit $game
island-audit-all.csv`, per-island `--dump-props`, `--screenshot <png> --size 64x64`; results
`docs\anno1800\audit\ALL-ISLAND-TESTS.md`. Tools: `tools\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe info "<game>"`,
`dotnet tools\DdsAudit\bin\Debug\net10.0\DdsAudit.dll "<game>" --out report.md`, `tools\FileDbDiff\filedb_layout_probe.py`
/ `filedb_path_lookup.py`, `format_audit.py --out docs\anno1800\readers\FORMAT-INVENTORY.md`,
`tools\RDA-Reader-Tools\texconv.exe`, `tools\annore\ghidra.ps1 info`.

---

## C. Corrections

| # | older claim | newer / better-evidenced claim | evidence that decided | dates |
|---:|---|---|---|---|
| 1 | section sizes `.text1` 320,851,968, `.data` 3,358,720, `.data2` 61,440 (EXE-KNOWLEDGE §1, ENGINE-TREE §1) | those are page-rounded mapped ranges; exact `VirtualSize` `.text1` 320,849,349 (raw 320,849,408), `.data` 3,354,816 (raw 3,355,136), `.data2` 58,596 | PE section table, two parsers (§1.3) | 11-08 vs 11-08 |
| 2 | Ghidra inventory 213,148 functions (`ghproj_claude`) / 213,160 (`ghproj_corpus`) / 213,155 (`ghproj_isl`) / 272,473 (`ghproj`, `ghproj_anim`) / 272,536 (LOGGING) | different projects and analysis states, not different binaries; `.pdata` = 279,568 is the binary fact | each source names its project | 11-03…08 |
| 3 | Ghidra 12.2 PUBLIC `tools\ghidra_12.2_PUBLIC` (ANNOTOOL, GHIDRA-WORKFLOW, LOGGING) | 12.3-DEV build 2026-11-24, 12.2 deleted | AGENTS.md §"Ghidra projects" | 11-03 → 11-24 |
| 4 | RenderDoc route A "game loads RenderDoc itself … produced our captures" (PLAYBOOK) | `LoadRenderDocDLL` only stores `+0x34`; no LoadLibrary; working route is the launch shim | `refs 0x1450ff6e0` → `0x140a6f8bd`; `refs 0x1451f6b20` → 2 `GetModuleHandleW` probes; live `+0x34` = 0 (§9.4) | 11-11 → 11-12 → 11-24 |
| 5 | ocean patch length 4096 is an "immediate stored to `sim+0x00`" (DATA-VS-CODE, `ENGINE-WATER-IMPL.md:167`) | the effective 4096 is read by `FUN_141ec2550` from the static table `0x14550F780`; the ctor's immediates (`0x141D157F2..`) are overwritten defaults | `engine_constants.py` 48/48 PASS (§3.1) | 11-08 → 11-24 |
| 6 | `.tmc` mesh chain `0x141ddcbe0 → 0x141ddbe80 → 0x141e238b0 → 0x141ddecd0` (AGENTS.md) | `0x141e238b0` is the write-side iterator; read path `0x141ddcbe0 → 0x141ddbe80 → 0x141e14700 → 0x141e280e0 → 0x141ddecd0` | EXE-KNOWLEDGE §6 (decompiled, readers docs) — AGENTS.md not edited (merge rule); primary `ANNO1800-09` | 11-08 |
| 7 | `LightBoundToCamera` read at `0x140a6f90c` (`RD3D-CONFIG-KEYS.md`) | `0x140a6f90c` is mid-instruction; `0x140a6f905 lea r8,[rdi+0x38]` (field) and `0x140a6f909` LEA of the key string | Capstone re-decode (§3.2), static trace (§7.2) | 11-08 |
| 8 | "no 8-byte pointer and no RIP-relative LEA to `LightBoundToCamera`" | LEAs at `0x140a6f909`, `0x14033dae8`, `0x1415ed7c2` | `ghproj_anim` clone trace (§7.2) | 11-07 → 11-08 |
| 9 | `TextSources` "292 distinct owners, `TextSourceRoots` 251, `COptionsManagerTextSource` 360 …" (BRIDGE) | 194 owners of the 1,374 **property** rows (`COptionsManagerTextSource` 127, `TextSourceRoots` 111); BRIDGE counts all members — different populations, both kept | value-set pass (§8.2) | 11-08 |
| 10 | strings after the CLogger vtable "are the log channels" (DEBUGGING §3) | a named-logger registry (Storm/Phoenix names, = §5 table names), not channels or levels; channels are a 64-bit mask | LOGGING §3/§9.4 (mask at `+0x28`/`+0x30`) | 11-07 |
| 11 | "`%H:%M:%S` at `0x144f4b08`" (DEBUGGING) | string at `0x14504e2b8`; `0x1443f4b08` is the `strftime` call target | LOGGING §1.1 (`0x14006c585 CALL 0x1443f4b08`) | 11-07 |
| 12 | "INFO and DEBUG pass the gate" with `+0x94 = 6` (DEBUGGING) | a record is dropped when level > `+0x94`; with 6, DEBUG (7) is filtered | `0x14006c514 CMP` / `0x14006c51a JLE` (LOGGING §2.3) | 11-07 |
| 13 | the game recomputed `CAmbientSettings +0x6F8` for the time of day | `+0x6F8` stays the document vector; `FUN_141c719f0` writes `+0x6d4`/`+0x6ec`; `+0x130` comes from `DAT_1462bc798 + 0xb0` | live reader pid 27868 + decompile (§9.6) | 11-03 |
| 14 | `cbPerFrame` signature "(a,b,c,1.0) then (-a,-b,-c,1.0)" | direction w = 2.44006 scale; only the inverse w is a flag | live block, `strict 0, relaxed 1` (§9.6) | 11-03 |
| 15 | CToolOneManager thunk target `0x14f3c1c10` | `0x14f3e1c10` (`e9 7b a2 c1 0e`) | byte re-check (§7.1) | 11-07 |
| 16 | `.text1` addresses are opaque | thunk-backed `.text1` routines are ordinary x86 (`0x14f3e2920`) | disassembly (§7.1) | 11-07 |
| 17 | `gfx+0x18` = height, `+0x1c` = width | `+0x18` width 3840, `+0x1c` height 2160 | live read (§7.3) | 11-07 |
| 18 | bake array 1068 slices / 310 MiB / 1.4f (ctor) | live 763 / 200 MiB / 1.55 | live read + formula + S1 capture (§7.3, §4 C1) | 11-07 |
| 19 | "Fix Sun Position is off" | `LightBoundToCamera` is that switch; reads were with it On | Options screen + ini rewrite (§7.2) | 11-06 → 11-07 |
| 20 | "800 is the shadow far plane, no third number" | two unrelated 800s: `shadow.fx:450` and `WaveSize` in `moderate_01.xml`; patch length 4096 | §4 two-800s | 11-08 |
| 21 | `ShaderID 2` = "terrain decals" | only the 67 `Terrain-Baked` nodes; drawn `Terrain` decals (3,497) are id 1 | full DECAL count over 7,927 files (§4) | 11-08 |
| 22 | `0x141e42270` builds rivers | it is the *Render Inland Waters* pass body (consumer) | §4 rivers | 11-08 |
| 23 | ground cover "authored, not procedural" | authored list proven; a procedural pass is OPEN | §4 ground cover | 11-08 |
| 24 | Phoenix registry 148-row "mismatch" | label drift in BN (`var_678`), withdrawn; 155/155 | instruction layout (§5) | 11-08 |
| 25 | audit field order `<4i x0,x1,z0,z1>` for `ActiveMapRect` | interleaved `x0, y0, x1, y1` valid 301/301 | `engine-a7minfo-activemaprect.tsv` (§4 C15) | 11-08 |
| 26 | `0x145207208` is a vtable start | slot 3 of `0x1452071f0` | RTTI table (§2.3) | 11-08 |
| 27 | Phoenix machine checks "shifted by one", 6 of 155 missing | stores are RBP-relative, id first | Capstone (§5) | 11-08 |

## O. Open

| item | what was tried | label |
|---|---|---|
| `.pdata` nesting: CORPUS says 66,456 begins lie strictly inside another entry (`pdata_check.py`); INVENTORY says 0 nested and 0 duplicate; AGENTS.md says funclets/chained entries (279,568 vs 272,473 functions) | both scripts read the same table; not re-run in this merge (no tooling runs). Decide by one pass over sorted `.pdata` testing `Begin_i < Begin_j < End_i` for all pairs, not only neighbours | **OPEN (contradiction)** |
| caller/cadence of `CGameSessionLoader` slot 12 (`MetaGameTick` `0x1403655a0` calls slot 50 `+0x190`) | ENGINE-SESSION-LOADER-JOB | OPEN |
| `.fxo` hash1 input; `LocalDefines` for 52,128 containers; engine `vsBaking`/`hsBaking`/`dsBaking` names | cache scans | OPEN |
| FSRUpscaling max 5 vs 5 choices | table + menu | OPEN |
| `+0x168`, `+0x160`, `+0x17c`, `+0x184`–`+0x194` meanings; default of every `engine.ini` key of `FUN_140a6f7a0`; 3 `UNPROVEN` literals in `src/` (`PREDEFINED-VALUES.md`) | ctor decode | OPEN |
| ocean `waveSet*.slot4` meaning | integer immediates only | NOT FOUND |
| entry stub jump target `0x159a3f000` behaviour | out of PE-map scope | OPEN |
| `.text1` uncovered 316.6 MB: obfuscation vs VM vs flag | entropy/opcode density | OPEN |
| writers of the 200 MiB budget, `+0x170..+0x188` lighting, `cTrnRenderParams`, glow, AO constants | live reads; `.text1` not scanned | NOT FOUND |
| sun camera offset −75.55° vs `CamYRotOffset2` 65° | consumer `0x141e44568` decoded; needs a live read of `+0x750` and the camera vector | OPEN |
| CLogger: sink bit `0x40`; channel owners 1–6, 9–26, 33–55; file mode 2 truncate/append; runtime setter of `+0x94`; shell interface `FUN_1401c73c0()+0x68`; rdnet live pattern | scans stated in §6.1 | OPEN |
| `engine.ini` Debugging readers; `DebugInfoServer` | string search | UNKNOWN / NOT FOUND |
| failure marker pass, texture slice, transform | viewer mode only | UNKNOWN |
| CToolOneManager: field-id derivation, `manager+0x118` writer, off-process shipping, `annoD3.executeScript` receiver, TLS key meaning | §7.1 negative record | OPEN / NOT FOUND |
| O1–O8 public leads (stencil classes etc.) | §4 | OPEN |
| `.rdp` decoder on all 307; procedural scatter; river surface builder (producer of `[0x1462bc7b0 + (i+2)*0x18]`) | §4 | OPEN |
| Python: final `PyObject_SetAttrString` after `0x140147040` not statically visible; non-`TextSources` depth-2 | §8 | OPEN (verdict unaffected) |

## Z. Proposed ledger rows

| item | state | evidence | owner |
|---|---|---|---|
| exe constants loaded from bytes (ocean sim) | have (tool) / missing (C# loader) | `engine_constants.py` 48/48 (§3.1) | VW |
| `ActiveMapRect` read + framing | missing | 252/301 smaller rect (§4 C15) | VW |
| `ShaderID` map keyed on (id, vertex format); ids 4/5 | **PARTIAL** (2026-11-29): ids 4 and 5 both map to `Cutout` (evidence: `river_mine_pump_building.cfg` id 4 `P4h` + `CUT_OUT_TERRAIN`/`CUT_OUT_WATER`; `quay_system_02_element_02_var_02.cfg` id 5 `P4h` + `CUT_OUT_WATER`; `GameObjectShadersTests`); vertex-format keying still missing | 27,588 blocks (§4) | VW |
| `WaveSize` labels `TerrainBuilder.Ambient.cs:155`/`:157` | defect | §4 two 800s | VW |
| bake slice count from tier (budget × factor ÷ 425,984) | have (rule) | §7.3 | VW |
| camera-bound sun (`0x141e44568`) | missing, blocked on live read | §7.2 | VW |
| `.rdp` reader | missing | 307 files (§4) | DS |
| `.pdata` nesting re-check | missing | §O row 1 | DS |
| viewer `DebugLog` attribution fixes | missing | §6.1 | VW |

## N. Not carried

Tokens the gate flags that are not repeated verbatim, grouped by source and reason. Generated tables that stay as
files (`engine-exports.tsv`, `engine-imports.tsv`, `engine-phoenix-registry.tsv`, ENGINE-TREE, ENGINE-FUNCTION-INVENTORY)
were passed to the gate with `--also`. Reason codes: **VA** = ENGINE-PE-MAP App. A VA column, which is
0x140000000 + the `rva` column of `engine-exports.tsv` (§1.5); **STUB** = per-instruction addresses of the entry stub
summarised in §1.7; **PATH** = cross-reference to an old doc / scratch path / tool doc page — the subject is
carried under the new doc names or the tool section; **FORM** = the same fact is carried in §1–§9 in another
spelling (without `0x`/`FUN_` prefix, rounded, sign, a quoted vs bare string, a field written as `base+off`);
**LABEL** = a code identifier or placeholder used only as wording (`std::list`, `Py*`, `<TAB>`, `…`).

- `GHIDRA-WORKFLOW.md`:
  - PATH: `docs\anno1800\process\build.md`, `ghidra/features/base/ghidra_scripts/demangleallscript.java`, `ghidra/features/base/ghidra_scripts/exportfunctioninfoscript.java`, `ghidra/features/base/ghidra_scripts/findinstructionsnotinsidefunctionscript.java`, `ghidra/features/base/ghidra_scripts/findundefinedfunctionsscript.java`, `ghidra/features/bsim/readme.md`, `ghidra/features/decompiler/ghidra_scripts/recoverclassesfromrttiscript.java`, `ghidra/features/microsoftcodeanalyzer/ghidra_scripts/runrttianalyzerscript.java`, `ghidra/features/pyghidra/readme.md`
  - FORM/LABEL: `after=true`, `askxxx()`, `before=false`, `enableheadlessanalysis(true)`
- `LIVE-READ-2026-11-06.md`:
  - PATH: `*(dat_1462bc808+0x38/+0x40)`
  - FORM/LABEL: `-152.62`, `-152.73`, `-24.99`, `-25.00`, `-58.97`, `-75.55`, `0.055`, `0.161`, `0.271`, `50.55`, `<lightdirection>`, `<lightdirection>.y`, `clgtdirection.y`, `enablegeneratedconfigs`, `rsi+0x48`
- `LIVE-READ-2026-11-07.md`:
  - FORM/LABEL: `cenginesettings+0xb0`
- `ENGINE-CLASS-HIERARCHY.md`:
  - FORM/LABEL: `class_code`
- `ENGINE-CONSTANTS.md`:
  - PATH: `anno1800-water-constants-trace.md`
  - FORM/LABEL: `ocean-simulation-defaults`, `ocean-simulation-effective`, `ocean.perlinoctave1`, `ocean.perlinoctave2`
- `ENGINE-CORPUS.md`:
  - PATH: `%temp%\opencode\corpus\all\chunk-nn.c`, `<temp>\opencode\corpus\all\coverage.txt`, `docs/anno1800/engine/engine-corpus-index.tsv`, `…\chunk-nn.c.headers.tsv`, `…\chunk-nn.c.index.tsv`, `…\chunk-nn.log`, `…\chunks.json`, `…\coverage.txt`, `…\functions.tsv`, `…\pdata.txt`, `…\progress.log`, `…\q_funcs.py`, `…\retry-failed.c`, `…\retry-failed.raw.txt`
  - FORM/LABEL: `0x1408f1480`, `0x140b4e020`, `0x140c77050`, `0x142e20960`, `?loadbank@soundengine@ak@@…`, `__except`, `__finally`, `address<tab>name<tab>stored_bytes`, `chunk-<chunk>.c`, `chunk-nn.c.headers.tsv`, `chunk-nn.c.index.tsv`, `decompileinterface`, `decompileinterface.decompilefunction`, `errors="strict"`, `fun_1408f1480`, `fun_140b4e020`, `fun_140c77050`, `fun_1415377d0`, `fun_142e20960`, `fun_<addr>`, `fun_<address>`, `line<tab>header`, `nonascii_header_lines`, `s.hex`, `session.hex`, `undefined8`
- `ENGINE-DATA-VS-CODE.md`:
  - PATH: `+0x154/+0x158/+0x15c`, `+0x174/+0x178`, `bump/normal/parallax/self_shadowing`, `engine-shader-cache-hash3.md`, `reader-code-defaults.md`
  - FORM/LABEL: `"lightboundtocamera"`, `cenginesettings+0xb0`, `rd3d::cenginesettings`
- `ENGINE-DEBUGGING.md`:
  - PATH: `debugging/failureconfigfilename`, `docs/anno1800/engine/engine-window.md`
  - FORM/LABEL: `0x14006c4f0`, `0xaarrggbb`, `<cmodeldifftex>`, `<filename>`, `anno1800_logfile_<machine>_<yyyy-mm-dd-hh-mm-ss>.log`, `failure_texture_0..4.dds`, `fun_14006c490`, `l"logfile"`, `logger+0x40`, `propdescriptor.cs`, `test_data_mesh.rdm`, `test_data_texture_*`
- `ENGINE-EXE-KNOWLEDGE.md`:
  - PATH: `../readers/`, `../readers/reader-exe-tools.md`, `../readers/reader-fxo.md`, `annore/inventory/*`, `data/script/**/*.cpython-35.pyc`, `data/script/**/*.lua`, `data/shaders/cache/<hash1>_<hash2>_<hash3>.fxo`, `engine-graphics-option-tables.md`, `engine-session-loader-job.md`, `engine-settings-apply.md`, `engine-shader-cache-hash3.md`, `engine-shader-cache-key.md`, `engine-shader-families.md`, `engine-vtable-names.md`
  - FORM/LABEL: `8.46`, `+0x4c…+0x80`, `.?av…`, `0x140073db0`, `0x4180n00`, `[locator][slots…][locator][slots…]`, `[settings+4*i+0x4c]`, `cenginesettingsctor`, `cgraphicssettings_applyandclamp`, `cmovge`, `fun_140a70580`, `name=`, `pustack_10`, `rdgs::cgameobjectmapserializer::loadbinaryadd`, `rdsdk::cresourcehandler::loadresourcedirectimpl`, `rsp+0x20..rsp+0x9d0`, `rtt_terrain_bake`, `rtt_terrain_bake_compress`, `rtt_terrain_grit_bake`, `vs_max`
- `ENGINE-LOGGING.md`:
  - PATH: `"\r\n"`, `%temp%\opencode\annore\ghproj_anim`, `*.xml/*.ini/*.txt/*.cfg`, `<folder>\<product>_logfile_<computername>_<yyyy-mm-dd-hh-mm-ss>.log`, `\r\n`, `l"/"`, `std::filesystem::path::operator/`
  - FORM/LABEL: `"phoenix::databinding"`, `"phoenix::…"`, `"rd3d::csession::loadisland"`, `"storm::storm_eal_id_general_log_thread"`, `"…_engine_log"`, `$"{modulename}::{source}"`, `-logchannel`, `..._2026-11-03-18-30-27.log`, `0x0a`, `0x40|0x04|0x02`, `:line`, `anno1800_logfile_<machine>_<stamp>.log`, `austack_88`, `flushfilebuffers(handle)`, `flushviewoffile(view,0)`, `fun_14007a1b0(folder)`, `logger+0x40`, `logger+0x50`, `logger+0x94`, `net.setloglevel("`, `outputdebugstringa(text)`, `std::filesystem::path`, `std::list`, `std::string`, `std::vector<std::wstring>`, `strftime("%h:%m:%s")`, `ustack_2d0`
- `ENGINE-PE-MAP.md`:
  - VA: 0x1403a1ae0, 0x140401a50, 0x140a4d050, 0x140b42b20, 0x140b98090, 0x141f37270, 0x141f37280, 0x141f411a0, 0x141f411b0, 0x141f59ab0, 0x141f59ac0, 0x141f5c270, 0x141f5c280, 0x141fdc540, 0x141fdca60, 0x141fdca70, 0x141fdca80, 0x141fdcaa0, 0x141fdcac0, 0x141fdcc80, 0x141fdcd70, 0x141fddbc0, 0x141fde1f0, 0x141fdeba0, 0x141fdf040, 0x141fdf080, 0x141fdf0e0, 0x141fdf150, 0x141fdf190, 0x141fdf200, 0x141fdf290, 0x141fdf2e0, 0x141fdf350, 0x141fdfa10, 0x141fdff30, 0x141fe07c0, 0x141fe0900, 0x141fe0940, 0x141fe0b00, 0x141fe0d10, 0x141fe1950, 0x141fe1ed0, 0x141fe2500, 0x141fe2630, 0x141fe3a40, 0x141fe3ad0, 0x141fe3bf0, 0x141fe3c60, 0x141fe3ce0, 0x141fe4620, 0x141fe4660, 0x141fe5e00, 0x141fe6430, 0x141fe7c70, 0x141fe7d80, 0x141fe7df0, 0x141fe97b0, 0x141fe99a0, 0x144066330, 0x1449b9fb0, 0x1449ba1c0, 0x1449ba1d0, 0x1449ba210, 0x1449ba220, 0x1449ba230, 0x1449ba250, 0x1449ba260, 0x1449ba270, 0x1449ba280, 0x1449bec60, 0x1449bec70, 0x1449bec90, 0x1449bfb00, 0x1449e6d70, 0x1449e6e10, 0x1449e6e90, 0x1449e7020, 0x1449e7380, 0x1449e73f0, 0x1449e7410, 0x1449e7430, 0x1449e7450, 0x1449e7470, 0x1449e7560, 0x1449e7630, 0x1449e80f0, 0x1449e81e0, 0x1449e8220, 0x1449e8260, 0x1449e8330, 0x1449e8360, 0x1449e86c0, 0x1449e8780, 0x1449e87b0, 0x1449e87e0, 0x1449e87f0, 0x1449e89c0, 0x1449e8a30, 0x1449e8a40, 0x1449e8b30, 0x1449e8c70, 0x1449e8d40, 0x1449e8e10, 0x1449e8e90, 0x1449e8f80, 0x1449e90d0, 0x1449e9130, 0x1449e91a0, 0x1449e9210, 0x1449e9290, 0x1449e9330, 0x1449e9450, 0x1449e94b0, 0x1449e94f0, 0x1449e9550, 0x1449e9680, 0x1449e98a0, 0x1449e98b0, 0x1449e9980, 0x1449e9a10, 0x1449e9b20, 0x1449e9c00, 0x1449e9d00, 0x1449e9de0, 0x1449e9ee0, 0x1449e9fe0, 0x1449ea0e0, 0x1449ea1e0, 0x1449ea3f0, 0x1449ea440, 0x1449ea560, 0x1449ea5f0, 0x1449ea6e0, 0x1449ea710, 0x1449ea740, 0x1449ea7d0, 0x1449ea860, 0x1449eaaa0, 0x1449eab70, 0x1449eae20, 0x1449eb160, 0x1449eb1c0, 0x1449eb230, 0x1449eb810, 0x1449eb8c0, 0x1449eb9b0, 0x1449ebaa0, 0x1449ebbc0, 0x1449ebcb0, 0x1449ebdd0, 0x1449ebe50, 0x1449ebe80, 0x1449ec050, 0x1449ec1e0, 0x1449ec3b0, 0x1449ec6a0, 0x1449ec740, 0x1449ec780, 0x1449ec960, 0x1449ecb70, 0x1449ecd50, 0x1449ed0d0, 0x1449ed0e0, 0x1449ed110, 0x1449ed170, 0x1449ed1a0, 0x1449ed240, 0x1449ed420, 0x1449ed490, 0x1449ed500, 0x1449ed580, 0x1449ed5d0, 0x1449ed5e0, 0x1449ed740, 0x1449ed790, 0x1449ed850, 0x1449ed8b0, 0x1449ed910, 0x1449ed9f0, 0x1449edb20, 0x1449edc50, 0x1449edce0, 0x1449edd70, 0x1449ede00, 0x1449edef0, 0x1449ee000, 0x1449ee040, 0x1449ee080, 0x1449ee0c0, 0x1449ee150, 0x1449ee280, 0x1449ee2f0, 0x1449ee320, 0x1449ee380, 0x1449ee3f0, 0x1449ee460, 0x1449ee5e0, 0x1449ee780, 0x1449eea70, 0x1449eeae0, 0x1449eeb20, 0x1449eeb60, 0x1449eeda0, 0x1449eedb0, 0x1449ef050, 0x1449ef0d0, 0x1449ef1b0, 0x1449ef1e0, 0x1449ef240, 0x1449ef270, 0x1449ef2d0, 0x1449ef350, 0x1449ef3d0, 0x1449ef6c0, 0x1449ef6e0, 0x1449ef9d0, 0x1449efa70, 0x1449efad0, 0x1449efb30, 0x1449efb50, 0x1449efd00, 0x1449efd30, 0x1449efda0, 0x1449efe10, 0x1449efe90, 0x1449efef0, 0x1449f0040, 0x1449f0080, 0x1449f00f0, 0x1449f01f0, 0x1449f02d0, 0x1449f0320, 0x1449f0370, 0x1449f03e0, 0x1449f0440, 0x1449f04a0, 0x1449f0710, 0x1449f07c0, 0x1449f0850, 0x1449f08c0, 0x1449f0ae0, 0x1449f0ba0, 0x1449f0c20, 0x1449f0c40, 0x1449f1050, 0x1449f1130, 0x1449f11d0, 0x1449f11f0, 0x1449f12d0, 0x1449f12f0, 0x1449f13d0, 0x1449f1480, 0x1449f1560, 0x1449f1580, 0x1449f15a0, 0x1449f15f0, 0x1449f1610, 0x1449f1680, 0x1449f17b0, 0x1449f1890, 0x1449f26e0, 0x1449f26f0, 0x1449f2700, 0x144a219f0, 0x144a220e0, 0x144a2cbe0, 0x144a2cc00, 0x144a2cc20, 0x144a2cc50, 0x144a2cc60, 0x144a2cdf0, 0x144a2ce00, 0x144a2ce20, 0x144a2cea0, 0x144a2cf00, 0x144a2cf40, 0x144a2cff0, 0x144a2d010, 0x144a2d030, 0x144a2d050, 0x144a2d060, 0x144a2d190, 0x144a2d1a0, 0x144a2d1d0, 0x144a365b0, 0x144a369d0, 0x144a44d80, 0x144a44dd0, 0x144a45040, 0x144a45610, 0x144a45760, 0x144a457c0, 0x144a45f20, 0x144a46920, 0x144a50de0, 0x144a50df0, 0x144a50fd0, 0x144a51070, 0x144a51080, 0x144a51250, 0x144a51270, 0x144a570b0, 0x144a572f0, 0x144a7f770, 0x144a83b90, 0x144a9a580, 0x144a9af90, 0x144a9e9a0, 0x144a9ec20, 0x144a9f480, 0x144a9f930, 0x144a9fa10, 0x144a9fc90, 0x144a9fcf0, 0x144aa0040, 0x144aa00e0, 0x144aa01e0, 0x145e5cc80, 0x1462b8258, 0x1462b8290, 0x1462b82e0, 0x1462b8300, 0x1462b8ea8, 0x14fa43250, 0x14fa44540, 0x14fa494f0, 0x14fa4a160, 0x14fa4a8f0, 0x14fa4b100, 0x14fa4c090, 0x14fa4ca60, 0x14fa546b0, 0x14fa54fb0, 0x14fa56e30, 0x14fa57d80, 0x159781d30, 0x1597f65c0, 0x15980d3f0, 0x15980e7d0, 0x15999ad70
  - STUB: 0x159a40025, 0x159a40026, 0x159a40027, 0x159a40055
  - PATH: `globalflagsclear/set`, `zero/absent`
  - FORM/LABEL: `3.10`, `3.11`, `editlist`, `guardcfcheckfunctionpointer`, `guardcffunctioncount`, `guardcffunctiontable`, `mem_execute|mem_read|mem_write`, `sehandlertable`, `virtualaddress`, `vs_fixedfileinfo`
- `ENGINE-PHOENIX-MODULES.md`:
  - PATH: `%temp%\opencode\corpus\all\chunk-00.c`, `movzx/xor/imul`
  - FORM/LABEL: `(end-begin)>>3`, `0x140073db0`, `0x4120n00m`, `0x4180n00m`, `[rax+8]=rax`, `[rax]=rax`, `pustack_10`
- `ENGINE-PUBLIC-CROSSCHECK.md`:
  - PATH: `05-making-a-new-session/readme.md`, `<bezierpath><path><beziercurve><i><p/><i/><o/></i>…`, `anno1800-117-port-transform-spec.md`, `anno1800-material-block-rules.md`, `anno1800-viewer-standin-audit-2026-11-07.md`, `anno1800-water-constants-trace.md`, `anno1800-water-weather-plan.md`, `archive-scan-2026-11-07.md`, `archive/cursor-troubleshoot.md`, `archive/testings/engine-settings.md`, `archive/testings/filedbreader-schemas.md`, `archive/testings/names.md`, `audit/rda-data-*.md`, `crenderengine.md`, `data/*/graphics/landscape/terrain/decals/**`, `docs/anno1800/audit/live-read-2026-11-07.md:13`, `documentation/ifo-file.md`, `engine-*.md`, `engine-aa-ssao-bloom.md`, `engine-pass-inventory.md`, `engine-post-constants.md`, `engine-priority.md`, `engine-renderer.md`, `engine-shader-cache-key.md`, `engine-shadow-pass.md`, `engine-shadows.md`, `engine-terrain-bake-arrays.md`, `engine-terrain-surface.md`, `engine-vegetation.md`, `engine-water.md`, `ground-objects.md`, `hier0nimus-tutorials/07-skinning-island/readme.md`, `island/ground-objects.md`, `island/object-config.md`, `island/water-audit.md`, `p/i/o/w`, `reader-unread-formats.md`, `reference/testings/terrain-material-set.md`, `terrain-bake.md`, `transformer/config[configtype='orientation_transform']`
  - FORM/LABEL: `2.00`, `.fc`, `<decals>`, `<extents>`, `<maxscale>`, `<type>`, `coarseheightsampler`, `coastline`, `dxgi_format`, `mainfile`, `model_shaders_by_id`, `p3f_…`, `prop_grass.fx`, `prop_sets.xml`, `shadowpass.cs`, `x1−x0`, `y1−y0`
- `ENGINE-PYTHON-BRIDGE.md`:
  - PATH: `camera-sequences.md`, `content-layers.md`
  - FORM/LABEL: `"anno6"`, `"anno7"`, `"print"`, `"rdmath"`, `"scriptengine"`, `"uiscenes"`, `"x"`, `[0x…]`, `__name__`, `anno6.gameevents.oncamerasequenceend`, `anno6.print`, `disassemblecommand`, `fun_142c83380`, `pdata.tsv`, `py*`, `py::class_`, `pymoduledef.m_name`, `textsourceroots.getaccount`, `textsources.textsourceroots.…`, `{begin,end}`
- `ENGINE-PYTHON-DEPTH2.md`:
  - PATH: `rcx/rdx/r8/r9/r10/r11`
  - FORM/LABEL: `0x1400f6db4`, `0x142c83416`, `2166`, `*param_1`, `0x14646e900+0x10`, `createfunction`, `descriptor+0x10`, `fun_14289b820`, `fun_142c83380`, `observablearray<...>`, `phoenix::observablearray<...>`, `py*`, `type_record`
- `ENGINE-RTTI-VTABLES.md`:
  - PATH: `engine-vtable-names.md`
  - FORM/LABEL: `[locator][slots...][locator][slots...]`, `class_code`
- `ENGINE-TOOLONE-LIVE-STATE.md`:
  - PATH: `"/uset9export"`, `docs/reader-*.md`
  - FORM/LABEL: `0x1400023a7`, `*(u16*)(param_1+0x23)`, `.rd3d`, `crc32(s)`, `crc32(s.encode("utf-16-le"))`, `textsources.textsourceroots.…`, `this+0x58`, `vtable[0x40](this)`, `vtable[0x50](this)`
- `ANNOTOOL.md`:
  - PATH: `..\..\archive\testings\ghidra-workflow.md`, `c:\users\vadim\desktop\islandeditor-old\tools\annore\ghidra.ps1`, `function/body/thunk/calling/caller/callers=`
  - FORM/LABEL: `0x14004ddb0`, `0x141c00000`, `0x141c000d0`, `0x141c00390`, `0x141d1d020`, `0x141d1d070`, `0x1443e9718`, `named.c:650`, `named.c:685`, `1232`, `2330`, `2641`, `2652`, `3518`, `*.prp`, `1451f*`, `<name>.gpr`, `<name>.rep`, `<out>.headers.tsv`, `<out>.index.tsv`, `abspath`, `addr<tab>name<tab>bytes`, `anno_lock_wait=0`, `anno_lock_wait=<seconds>`, `ghproj_*`, `line<tab>header`, `named.c:`, `phoenix__databinding`, `program.getlisting()`, `pyghidra.open_project()`
- `RENDERDOC-CAPTURE.md`:
  - PATH: `<game>\bin\win64\renderdoc.dll`, `docs/anno1800/engine/terrain-bake-port.md`, `docs/anno1800/water/anno1800-water.md`
  - FORM/LABEL: `[renderengine]`, `loadlibrary("renderdoc.dll")`
- `RENDERDOC-PLAYBOOK.md`:
  - PATH: `...\work\captures\node-dump-388\`, `docs/anno1800/tools/renderdoc-capture.md`, `python_api/examples/history_debug`, `python_api/renderdoc/replay`
  - FORM/LABEL: `.exr`, `.hdr`, `copytextureregion`, `createcommittedresource`, `ctrl.getusage(rid)`, `initialisereplay(...)`, `refl.constantblocks[i].variables[j].byteoffset`, `shutdownreplay()`
- `RUNTIME-CAPTURE.md`:
  - PATH: `docs/anno1800/engine/terrain-defines-re.md`, `docs\anno1800\reference\testings\agent-light.md`
  - FORM/LABEL: `-0.163367`, `-0.1927`, `-0.762976`, `-0.7672`, `0.000000`, `1.000000`, `1047`, `<lightdirection>`, `cbperframe+0x130`, `csv.reader`, `dat_1462bc5f8`, `fun_141e678a0(param_1)`, `terrain.colorize`
