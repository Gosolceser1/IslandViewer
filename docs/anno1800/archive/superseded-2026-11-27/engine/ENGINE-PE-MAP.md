# `Anno1800.exe` — static PE map

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Everything below is read from the executable's own bytes. No Ghidra project, no game data and
no decompiler was used. The parser is a standalone Python script (standard library, plus an
optional `capstone` import used only to disassemble the entry stub); `pefile` was used only as
an independent cross-check of the totals (section 0).

| item | value |
|---|---|
| file | `C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\Bin\Win64\Anno1800.exe` |
| size | 430,808,600 B |
| SHA-256 | `c323fd6be31bef2cfd30a80cc6585818ba01e99799dc48e47862ab5a150da1e7` |
| PE signature offset (`e_lfanew`) | 0xe0 |
| machine | 0x8664 `IMAGE_FILE_MACHINE_AMD64` |
| image base | 0x140000000 |
| entry point | 0x159a40020 (RVA 0x19a40020, `.xtls`) |
| subsystem | 2 `IMAGE_SUBSYSTEM_WINDOWS_GUI` |
| linker version | 14.22 |
| COFF timestamp | 1731336610 = 2024-11-11 14:50:10 UTC |
| checksum field / computed | 0x19ae9c1e / 0x19ae9c1e — match |
| sections | 18 |
| data directories present | 11 of 16 |

Status vocabulary used below: **measured** = read from the bytes of this file; **parsed** = a
documented structure was walked; **not verified** = the bytes were located but no validation of
their meaning was performed (the Authenticode signature is the only such item here).

## 0. Verification against the numbers already on file

The earlier notes (`ENGINE-EXE-KNOWLEDGE.md`) record 797 imports over 36 DLLs. Those totals
equal this file's 762 regular + 35 delay-load entries and 30 + 6 DLLs, so the two forms are
kept separate below and the combined figure is verified in the table.

| claim | expected | measured here | status |
|---|---|---|---|
| exports | 374 | 374 (374 named + 0 unnamed) | **PASS** |
| imports | 797 | 762 regular + 35 delay = 797 | **PASS** |
| DLLs | 36 | 30 regular + 6 delay = 36 (no name appears in both lists) | **PASS** |
| `.pdata` RUNTIME_FUNCTION entries | 279,568 | 279,568 (directory size 3,354,816 / 12, remainder 0) | **PASS** |
| data directories present | 11 | 11 | **PASS** |
| sections | 18 | 18 | **PASS** |

Independent cross-checks:

- PE checksum recomputed over the whole file equals the stored field (`0x19ae9c1e`), so the file was read end-to-end, not just header-deep.
- A second parser (`pefile`) reads 374 exports / 762 regular imports over 30 DLLs / 35 delay imports over 6 DLLs / 279,568 `.pdata` entries / 1,165,488 relocations and agrees with every total in this document.
- The six `PyInit_*` export addresses match the values already recorded in `ENGINE-EXE-KNOWLEDGE.md` (section 2).
- Internal consistency: 374/374 export ordinals covered, 0 unresolved import names, 0 section RVA overlaps.

## 1. Headers

### 1.1 DOS header and stub

| field | value |
|---|---|
| `e_magic` | `MZ` (0x5a4d) |
| `e_cblp` | 144 (0x90) |
| `e_cp` | 3 |
| `e_crlc` | 0 |
| `e_cparhdr` | 4 |
| `e_minalloc` | 0 |
| `e_maxalloc` | 65535 (0xffff) |
| `e_ss` | 0 |
| `e_sp` | 184 (0xb8) |
| `e_csum` | 0 |
| `e_ip` | 0 |
| `e_cs` | 0 |
| `e_lfarlc` | 64 (0x40) |
| `e_ovno` | 0 |
| `e_lfanew` | 224 (0xe0) |

The DOS stub occupies 0x40..0xe0 (160 B) and contains the string `This program cannot be run in DOS mode.` followed by the MSVC Rich header.

Rich header: **present**, `DanS` at file offset 0x80, key `0xae73f3c7`, 6 entries, 827 objects (appendix B).

### 1.2 COFF file header

| field | value |
|---|---|
| `Machine` | 0x8664 `IMAGE_FILE_MACHINE_AMD64` |
| `NumberOfSections` | 18 |
| `TimeDateStamp` | 1731336610 = **2024-11-11 14:50:10 UTC** |
| `PointerToSymbolTable` | 0 |
| `NumberOfSymbols` | 0 |
| `SizeOfOptionalHeader` | 0xf0 |
| `Characteristics` | 0x22 |

`Characteristics` decoded (bit 1 = set, bit 0 = clear):

| bit | flag | state |
|---|---|---|
| set | `IMAGE_FILE_EXECUTABLE_IMAGE` | **set** |
| set | `IMAGE_FILE_LARGE_ADDRESS_AWARE` | **set** |
| clear | `IMAGE_FILE_RELOCS_STRIPPED` | clear |
| clear | `IMAGE_FILE_LINE_NUMS_STRIPPED` | clear |
| clear | `IMAGE_FILE_LOCAL_SYMS_STRIPPED` | clear |
| clear | `IMAGE_FILE_AGGRESSIVE_WS_TRIM` | clear |
| clear | `IMAGE_FILE_BYTES_REVERSED_LO` | clear |
| clear | `IMAGE_FILE_32BIT_MACHINE` | clear |
| clear | `IMAGE_FILE_DEBUG_STRIPPED` | clear |
| clear | `IMAGE_FILE_REMOVABLE_RUN_FROM_SWAP` | clear |
| clear | `IMAGE_FILE_NET_RUN_FROM_SWAP` | clear |
| clear | `IMAGE_FILE_SYSTEM` | clear |
| clear | `IMAGE_FILE_DLL` | clear |
| clear | `IMAGE_FILE_UP_SYSTEM_ONLY` | clear |
| clear | `IMAGE_FILE_BYTES_REVERSED_HI` | clear |

Unknown bits outside the decoded mask: 0x0.

### 1.3 Optional header (PE32+)

| field | value |
|---|---|
| `Magic` | 0x20b (PE32+ (0x20b)) |
| `MajorLinkerVersion` / `MinorLinkerVersion` | 14 / 22 |
| `SizeOfCode` | 430,166,528 |
| `SizeOfInitializedData` | 6,351,360 |
| `SizeOfUninitializedData` | 0 |
| `AddressOfEntryPoint` | 0x19a40020 (VA 0x159a40020) |
| `BaseOfCode` | 0x1000 |
| `ImageBase` | 0x140000000 |
| `SectionAlignment` | 4,096 (0x1000) |
| `FileAlignment` | 512 (0x200) |
| `MajorOperatingSystemVersion` / `Minor` | 6 / 0 |
| `MajorImageVersion` / `Minor` | 0 / 0 |
| `MajorSubsystemVersion` / `Minor` | 6 / 0 |
| `Win32VersionValue` | 0 |
| `SizeOfImage` | 436,555,776 (0x1a055000) |
| `SizeOfHeaders` | 1,536 (0x600) |
| `CheckSum` | 0x19ae9c1e (computed 0x19ae9c1e, match) |
| `Subsystem` | 2 `IMAGE_SUBSYSTEM_WINDOWS_GUI` |
| `DllCharacteristics` | 0x8160 |
| `SizeOfStackReserve` / `Commit` | 1,048,576 / 4,096 |
| `SizeOfHeapReserve` / `Commit` | 1,048,576 / 4,096 |
| `LoaderFlags` | 0 |
| `NumberOfRvaAndSizes` | 16 |

`DllCharacteristics` decoded, every flag named:

| flag | value | state |
|---|---|---|
| `IMAGE_DLLCHARACTERISTICS_HIGH_ENTROPY_VA` | | **set** |
| `IMAGE_DLLCHARACTERISTICS_DYNAMIC_BASE` | | **set** |
| `IMAGE_DLLCHARACTERISTICS_NX_COMPAT` | | **set** |
| `IMAGE_DLLCHARACTERISTICS_TERMINAL_SERVER_AWARE` | | **set** |
| `IMAGE_DLLCHARACTERISTICS_FORCE_INTEGRITY` | | clear |
| `IMAGE_DLLCHARACTERISTICS_NO_ISOLATION` | | clear |
| `IMAGE_DLLCHARACTERISTICS_NO_SEH` | | clear |
| `IMAGE_DLLCHARACTERISTICS_NO_BIND` | | clear |
| `IMAGE_DLLCHARACTERISTICS_APPCONTAINER` | | clear |
| `IMAGE_DLLCHARACTERISTICS_WDM_DRIVER` | | clear |
| `IMAGE_DLLCHARACTERISTICS_GUARD_CF` | | clear |

Unknown bits outside the decoded mask: 0x0.

## 2. Sections

Entropy is Shannon entropy over the raw bytes that exist in the file for the section
(`min(SizeOfRawData, 430,808,600 - PointerToRawData)`), so the zero-filled virtual tail does
not dilute it. `chars` is the raw `Characteristics` word.

| # | name | VA | virtual size | raw size | raw offset | chars | decoded characteristics | entropy |
|---|---|---|---|---|---|---|---|---|
| 0 | `.text` | 0x1000 | 82,608,128 | 82,608,128 | 0x600 | 0x60000020 | CNT_CODE, MEM_EXECUTE, MEM_READ | 6.5366 |
| 1 | `.xtext` | 0x4ec9000 | 16,302,080 | 16,299,008 | 0x4ec8600 | 0x40000040 | CNT_INITIALIZED_DATA, MEM_READ | 5.7000 |
| 2 | `.rdata` | 0x5e55000 | 6,811,648 | 4,453,888 | 0x5e53a00 | 0xc0000020 | CNT_CODE, MEM_READ, MEM_WRITE | 1.9513 |
| 3 | `.sxdata` | 0x64d4000 | 3,358,720 | 512 | 0x6293000 | 0x40000020 | CNT_CODE, MEM_READ | 0.0000 |
| 4 | `.sdata` | 0x6808000 | 151,552 | 149,504 | 0x6293200 | 0x40000020 | CNT_CODE, MEM_READ | 5.4319 |
| 5 | `.text1` | 0x682d000 | 320,849,349 | 320,849,408 | 0x62b7a00 | 0xe0000020 | CNT_CODE, MEM_EXECUTE, MEM_READ, MEM_WRITE | 6.9062 |
| 6 | `.data2` | 0x19a2a000 | 58,596 | 58,880 | 0x194b4000 | 0x40000020 | CNT_CODE, MEM_READ | 4.4133 |
| 7 | `.xdata` | 0x19a39000 | 277 | 512 | 0x194c2600 | 0x60000020 | CNT_CODE, MEM_EXECUTE, MEM_READ | 3.9188 |
| 8 | `.idata` | 0x19a3a000 | 36 | 512 | 0x194c2800 | 0xc0000020 | CNT_CODE, MEM_READ, MEM_WRITE | 1.1827 |
| 9 | `.debug$P` | 0x19a3b000 | 10,400 | 10,752 | 0x194c2a00 | 0x60000020 | CNT_CODE, MEM_EXECUTE, MEM_READ | 4.6288 |
| 10 | `.edata` | 0x19a3e000 | 5 | 512 | 0x194c5400 | 0x60000020 | CNT_CODE, MEM_EXECUTE, MEM_READ | 1.0534 |
| 11 | `.udata` | 0x19a3f000 | 634 | 1,024 | 0x194c5600 | 0x60000020 | CNT_CODE, MEM_EXECUTE, MEM_READ | 5.1833 |
| 12 | `.xtls` | 0x19a40000 | 97 | 512 | 0x194c5a00 | 0xe0000020 | CNT_CODE, MEM_EXECUTE, MEM_READ, MEM_WRITE | 2.2904 |
| 13 | `.reloc` | 0x19a41000 | 11,984 | 12,288 | 0x194c5c00 | 0xc0000020 | CNT_CODE, MEM_READ, MEM_WRITE | 7.6235 |
| 14 | `.impdata` | 0x19a44000 | 53,896 | 54,272 | 0x194c8c00 | 0x40000040 | CNT_INITIALIZED_DATA, MEM_READ | 5.6892 |
| 15 | `.data` | 0x19a52000 | 3,354,816 | 3,355,136 | 0x194d6000 | 0x40000040 | CNT_INITIALIZED_DATA, MEM_READ | 7.2056 |
| 16 | `.rsrc` | 0x19d86000 | 37,808 | 37,888 | 0x19809200 | 0x40000040 | CNT_INITIALIZED_DATA, MEM_READ | 7.9223 |
| 17 | `.link` | 0x19d90000 | 2,903,680 | 2,904,064 | 0x19812600 | 0x42000040 | CNT_INITIALIZED_DATA, MEM_DISCARDABLE, MEM_READ | 6.4423 |

Per-section observations that follow from the table, with no interpretation:

- `.text1` is 320,849,408 B (74.5% of the file) with `MEM_EXECUTE|MEM_READ|MEM_WRITE` (`0xe0000020`): the only large read-write-execute section.
- `.text` (82,608,128 B) is the largest read-execute-only code section.
- `.rdata` has `MEM_WRITE` set (0xc0000020) and its virtual size (6,811,648) exceeds its raw size (4,453,888) by 2,357,760 B, which the loader zero-fills.
- `.sxdata` has 512 raw bytes with entropy 0.0000 (a single byte value, i.e. all zero) and a virtual size of 3,358,720, so 3,358,208 B of its virtual range are not backed by file bytes. The data directories do not point into it.
- `PointerToRawData` of every section is file-aligned (512 B) and the section table itself lies at 0x1e8 (720 B) inside the 1,536 B header.

File layout:

| item | value |
|---|---|
| `SizeOfHeaders` | 1,536 |
| first section raw offset | 0x600 |
| sum of `SizeOfRawData` | 430,796,800 |
| last section raw end | 0x19ad7600 |
| file size | 430,808,600 (0x19ad9e18) |
| bytes after the last section | 10,264 |

The 10,264 trailing bytes are the Authenticode blob (section 3.5).

## 3. Data directories

All 16 entries are listed. `present` follows the PE rule that a directory with `Size == 0` is
absent. The `security` entry is special: its `VirtualAddress` is a **file offset**, not an RVA
(PE/COFF specification), and it is labelled accordingly.

| # | name | RVA | size | file offset | section | present | structure actually parsed |
|---|---|---|---|---|---|---|---|
| 0 | `export` | 0x19a45920 | 24,496 | 0x194ca520 | `.impdata` | yes | IMAGE_EXPORT_DIRECTORY (374 functions, 374 names, 374 named, 0 unnamed, 0 forwarders) |
| 1 | `import` | 0x19a4bb3c | 620 | 0x194d073c | `.impdata` | yes | IMAGE_IMPORT_DESCRIPTOR |
| 2 | `resource` | 0x19d86000 | 37,808 | 0x19809200 | `.rsrc` | yes | IMAGE_RESOURCE_DIRECTORY tree (4 leaf entries, 4 types) |
| 3 | `exception` | 0x19a52000 | 3,354,816 | 0x194d6000 | `.data` | yes | IMAGE_RUNTIME_FUNCTION_ENTRY x64 12-byte stride -> 279568 entries |
| 4 | `security` | 0x19ad7600 | 10,264 | 0x19ad7600 | `file tail (after last section)` | yes | WIN_CERTIFICATE table at FILE OFFSET 0x19ad7600 (1 certificate record(s)); NOT verified |
| 5 | `basereloc` | 0x19d90000 | 2,903,680 | 0x19812600 | `.link` | yes | IMAGE_BASE_RELOCATION blocks |
| 6 | `debug` | 0x550ffa8 | 84 | 0x550f5a8 | `.xtext` | yes | IMAGE_DEBUG_DIRECTORY (3 entries) |
| 7 | `architecture` | 0x0 | 0 | — | `—` | **no** | absent (reserved, must be zero) |
| 8 | `globalptr` | 0x0 | 0 | — | `—` | **no** | absent |
| 9 | `tls` | 0x5510000 | 40 | 0x550f600 | `.xtext` | yes | IMAGE_TLS_DIRECTORY64 |
| 10 | `load_config` | 0x5044c70 | 312 | 0x5044270 | `.xtext` | yes | IMAGE_LOAD_CONFIG_DIRECTORY64 (Size=312, GuardFlags=0x00000100) |
| 11 | `bound_import` | 0x0 | 0 | — | `—` | **no** | absent |
| 12 | `iat` | 0x19a44000 | 6,336 | 0x194c8c00 | `.impdata` | yes | IAT (a range already covered by import FirstThunk) |
| 13 | `delay_import` | 0x5e48978 | 224 | 0x5e47f78 | `.xtext` | yes | IMG_DELAY_IMPORT_DESCRIPTOR |
| 14 | `clr` | 0x0 | 0 | — | `—` | **no** | absent (no CLR header) |
| 15 | `reserved` | 0x0 | 0 | — | `—` | **no** | reserved (must be zero) |

The eleven present directories are export, import, resource, exception, security, basereloc,
debug, tls, load_config, iat and delay_import. architecture, globalptr, bound_import, clr and
the reserved slot 15 are absent (zero RVA and zero size).

### 3.1 Export directory

- RVA 0x19a45920, size 24,496 B, inside `.impdata`.
- `Name` = `Anno1800.exe`, `Base` = 1, `NumberOfFunctions` = 374, `NumberOfNames` = 374.
- `AddressOfFunctions` 0x19a45948, `AddressOfNames` 0x19a45f20, `AddressOfNameOrdinals` 0x19a464f8.
- `TimeDateStamp` = 0xffffffff, version 0.0, `Characteristics` = 0x0.
- Forwarders: **0**. Every one of the 374 function RVAs was tested against the export-directory range; none points inside it.
- Ordinals run 1..374; every index in 0..373 is named (374/374), duplicate names: 0.

### 3.2 Import directory

- RVA 0x19a4bb3c, size 620 B, inside `.impdata`.
- 30 `IMAGE_IMPORT_DESCRIPTOR`s, 762 thunk entries: 729 by name, 33 by ordinal.
- Delay-load directory at RVA 0x5e48978: 6 descriptors, 35 entries (34 by name, 1 by ordinal).
- Every DLL name and every by-name thunk name resolved to a string (0 unresolved). Full lists: `engine-imports.tsv`, `engine-delay-imports.tsv`.

### 3.3 Resource directory

- RVA 0x19d86000, size 37,808 B, inside `.rsrc`.
- 4 leaf entries under 4 top-level types:

| type | id | entries | bytes | names | languages |
|---|---|---|---|---|---|
| `RT_ICON` | 3 | 1 | 36,270 | 1 | 1031 |
| `RT_GROUP_ICON` | 14 | 1 | 20 | 101 | 1031 |
| `RT_VERSION` | 16 | 1 | 568 | 1 | 1031 |
| `RT_MANIFEST` | 24 | 1 | 638 | 1 | 1033 |

### 3.4 Exception directory (`.pdata`)

- RVA 0x19a52000 (the start of `.data`), size 3,354,816 B.
- 279,568 `IMAGE_RUNTIME_FUNCTION_ENTRY` records at the x64 stride of 12 B; remainder 0 B.
- First: begin 0x1000, end 0x1094, unwind 0x583a274. Last: begin 0x19a295b0, end 0x19a295c4, unwind 0x19a384dc.
- A 4,096-entry sample across the table was checked for `begin < end` and an in-image unwind pointer: 0 failures.

### 3.5 Security directory (Authenticode)

- `VirtualAddress` 0x19ad7600 is a **file offset**; size 10,264 B.
- The blob starts exactly at the end of the last section and accounts for all 10,264 trailing bytes of the file.
- One `WIN_CERTIFICATE`: length 10,264, revision 2.0, type 2 `WIN_CERT_TYPE_PKCS_SIGNED_DATA`; the PKCS#7 signed-data OID (`1.2.840.113549.1.7.2`) is present in the first 4 KB.
- **The signature is NOT verified.** No chain, hash, timestamp or revocation check was done; the record is reported as located bytes only.

### 3.6 Base relocation directory

- RVA 0x19d90000, size 2,903,680 B, inside `.link` (a `MEM_DISCARDABLE` section).
- 71,588 `IMAGE_BASE_RELOCATION` blocks, 1,165,488 16-bit entries (see section 9).

### 3.7 Debug directory

- RVA 0x550ffa8, size 84 B (3 x 28-byte `IMAGE_DEBUG_DIRECTORY`), inside `.xtext`.

| # | type | size | data RVA | data file offset | section | timestamp |
|---|---|---|---|---|---|---|
| 0 | 2 `IMAGE_DEBUG_TYPE_CODEVIEW` | 64 | 0x19a4b8d0 | 0x194d04d0 | `.impdata` | 2024-11-11 14:50:10 UTC |
| 1 | 12 `IMAGE_DEBUG_TYPE_VC_FEATURE` | 20 | 0x5835550 | 0x5834b50 | `.xtext` | 2024-11-11 14:50:10 UTC |
| 2 | 13 `IMAGE_DEBUG_TYPE_POGO` | 1,220 | 0x5835564 | 0x5834b64 | `.xtext` | 2024-11-11 14:50:10 UTC |

Entry 0 is a CodeView `RSDS` record: PDB `Anno1800.pdb`, GUID `7a47a979-96ec-46d8-ab55-1ee177df1125`, age 2.

### 3.8 TLS directory

- RVA 0x5510000, size 40 B, inside `.xtext` (the `IMAGE_TLS_DIRECTORY64` structure itself lives in `.xtext`).

### 3.9 Load-config directory

- RVA 0x5044c70, size 312 B, inside `.xtext`; the structure's own `Size` field is 312 B.

### 3.10 IAT directory

- RVA 0x19a44000, size 6,336 B, inside `.impdata`.
- It spans the regular imports' `FirstThunk` slots; all 762 regular thunks lie inside it. Delay-load thunks are outside this range.

### 3.11 Absent and reserved directories

| # | name | state |
|---|---|---|
| 7 | `architecture` | absent (RVA 0, size 0) |
| 8 | `globalptr` | absent (RVA 0, size 0) |
| 11 | `bound_import` | absent (RVA 0, size 0) |
| 14 | `clr` | absent (RVA 0, size 0) |
| 15 | `reserved` | absent (RVA 0, size 0) |

In particular there is no CLR header, so the image declares no CLR metadata, and no bound
imports and no architecture/global-pointer directories.

## 4. Exports

| item | value |
|---|---|
| DLL name in the export directory | `Anno1800.exe` |
| ordinal base | 1 |
| functions / names | 374 / 374 |
| named / unnamed | 374 / 0 |
| forwarders | 0 |
| duplicate names | 0 |

Composition by name (a name is counted once; these are literal prefix/substring tests on the
export strings):

| family | count |
|---|---|
| names containing `@AK@@` (`AK::` namespace) | 274 |
| names starting `antlr3` | 59 |
| names starting `ANTLR` | 10 |
| names starting `AkTls` | 4 |
| names starting `PyInit_` | 6 |
| remainder | 21 |
| total | 374 |

Remainder names, verbatim:

- `??1CAkEmitter@@UEAA@XZ`
- `??1CAkGameObject@@UEAA@XZ`
- `??1CAkRegisteredObj@@UEAA@XZ`
- `?ApplyGain@AkMixer@@YAXPEAVAkAudioBuffer@@0UAkRamp@@_N@Z`
- `?ApplyGainAndInterleave@AkMixer@@YAXPEAVAkAudioBuffer@@0UAkRamp@@_N@Z`
- `?EncodeVector@CAkSpeakerPan@@SAXHPEAM0@Z`
- `?GetDecodingMatrixShape@CAkSpeakerPan@@SAXUAkChannelConfig@@AEAKAEAH@Z`
- `?GetObjAndAddref@CAkRegistryMgr@@QEAAPEAVCAkRegisteredObj@@_K@Z`
- `?MixBypassNinNChannels@AkMixer@@YAXPEAVAkAudioBuffer@@0AEAUAkRamp@@PEBM2MGPEAVCAkSrcLpHpFilter@@@Z`
- `?MixChannel@AkMixer@@YAXPEAM0MMK@Z`
- `?MixFilterNinNChannels@AkMixer@@YAXPEAVAkAudioBuffer@@0AEAUAkRamp@@PEBM2MGPEAVCAkSrcLpHpFilter@@@Z`
- `?MixNinNChannels@AkMixer@@YAXPEAVAkAudioBuffer@@0AEAUAkRamp@@PEBM2MG@Z`
- `?MixOneInNChannels@AkMixer@@YAXPEIAMPEAVAkAudioBuffer@@UAkChannelConfig@@AEAUAkRamp@@PEBM4MG@Z`
- `?SetRTPCInternal@CAkRTPCMgr@@QEAA?AW4AKRESULT@@KMAEBVAkRTPCKey@@AEAUTransParamsBase@@W4AkValueMeaning@@_N@Z`
- `?SetRTPCInternal@CAkRTPCMgr@@QEAA?AW4AKRESULT@@KMPEAVCAkRegisteredObj@@KAEAUTransParamsBase@@W4AkValueMeaning@@@Z`
- `?g_pAssertHook@@3P6AXPEBD0H@ZEA`
- `?g_pRTPCMgr@@3PEAVCAkRTPCMgr@@EA`
- `?g_pRegistryMgr@@3PEAVCAkRegistryMgr@@EA`
- `?g_pSwitchMgr@@3PEAVCAkSwitchMgr@@EA`
- `fillBufferExt`
- `g_pAKPluginList`

The six Python bridge exports and their addresses (these match the addresses already recorded
in `ENGINE-EXE-KNOWLEDGE.md`):

| name | ordinal | RVA | VA |
|---|---|---|---|
| `PyInit_Anno6` | 308 | 0x15ec250 | 0x1415ec250 |
| `PyInit_TextSources` | 309 | 0x120de80 | 0x14120de80 |
| `PyInit_anno7` | 310 | 0x15f0b30 | 0x1415f0b30 |
| `PyInit_rdmath` | 311 | 0x15f06c0 | 0x1415f06c0 |
| `PyInit_scriptengine` | 312 | 0x15f0e30 | 0x1415f0e30 |
| `PyInit_uiscenes` | 313 | 0x295c460 | 0x14295c460 |

The complete 374-row table is appendix A and `engine-exports.tsv`.

## 5. Imports

### 5.1 Load-time imports

762 entries over 30 DLLs (729 named, 33 by ordinal). `INT RVA` is the `OriginalFirstThunk` (or `FirstThunk` when that is zero); `IAT RVA` is the first `FirstThunk` slot.

| DLL | entries | by name | by ordinal | INT RVA | IAT RVA |
|---|---|---|---|---|---|
| `kernel32.dll` | 262 | 262 | 0 | 0x19a4c090 | 0x19a442e8 |
| `python35.dll` | 141 | 141 | 0 | 0x19a4cb28 | 0x19a44d80 |
| `user32.dll` | 75 | 75 | 0 | 0x19a4d1c0 | 0x19a45418 |
| `ws2_32.dll` | 47 | 18 | 29 | 0x19a4d4d8 | 0x19a45730 |
| `libcef.dll` | 46 | 46 | 0 | 0x19a4c8c8 | 0x19a44b20 |
| `upc_r2_loader64.dll` | 37 | 37 | 0 | 0x19a4d090 | 0x19a452e8 |
| `bcrypt.dll` | 21 | 21 | 0 | 0x19a4be08 | 0x19a44060 |
| `gdi32.dll` | 17 | 17 | 0 | 0x19a4bfa0 | 0x19a441f8 |
| `winhttp.dll` | 15 | 15 | 0 | 0x19a4d440 | 0x19a45698 |
| `steam_api64.dll` | 12 | 12 | 0 | 0x19a4d028 | 0x19a45280 |
| `advapi32.dll` | 11 | 11 | 0 | 0x19a4bda8 | 0x19a44000 |
| `iphlpapi.dll` | 11 | 11 | 0 | 0x19a4c030 | 0x19a44288 |
| `crypt32.dll` | 9 | 9 | 0 | 0x19a4bec8 | 0x19a44120 |
| `ntdll.dll` | 9 | 9 | 0 | 0x19a4ca78 | 0x19a44cd0 |
| `ole32.dll` | 8 | 8 | 0 | 0x19a4cac8 | 0x19a44d20 |
| `shell32.dll` | 8 | 8 | 0 | 0x19a4cfc8 | 0x19a45220 |
| `dbghelp.dll` | 7 | 7 | 0 | 0x19a4bf48 | 0x19a441a0 |
| `setupapi.dll` | 5 | 5 | 0 | 0x19a4cf98 | 0x19a451f0 |
| `d3dcompiler_47.dll` | 3 | 3 | 0 | 0x19a4bf28 | 0x19a44180 |
| `version.dll` | 3 | 3 | 0 | 0x19a4d420 | 0x19a45678 |
| `dxgi.dll` | 2 | 2 | 0 | 0x19a4bf88 | 0x19a441e0 |
| `ncrypt.dll` | 2 | 2 | 0 | 0x19a4ca60 | 0x19a44cb8 |
| `oleaut32.dll` | 2 | 0 | 2 | 0x19a4cb10 | 0x19a44d68 |
| `shlwapi.dll` | 2 | 1 | 1 | 0x19a4d010 | 0x19a45268 |
| `wininet.dll` | 2 | 2 | 0 | 0x19a4d4c0 | 0x19a45718 |
| `comctl32.dll` | 1 | 0 | 1 | 0x19a4beb8 | 0x19a44110 |
| `d3d11.dll` | 1 | 1 | 0 | 0x19a4bf18 | 0x19a44170 |
| `mfreadwrite.dll` | 1 | 1 | 0 | 0x19a4ca40 | 0x19a44c98 |
| `msvcrt.dll` | 1 | 1 | 0 | 0x19a4ca50 | 0x19a44ca8 |
| `xinput9_1_0.dll` | 1 | 1 | 0 | 0x19a4d658 | 0x19a458b0 |
| **total** | **762** | **729** | **33** | | |

The three largest entries (`kernel32.dll` 262, `python35.dll` 141, `user32.dll` 75) match the
counts already on file.

### 5.2 Imports by ordinal

| DLL | ordinal | IAT RVA |
|---|---|---|
| `comctl32.dll` | 345 | 0x19a44110 |
| `oleaut32.dll` | 9 | 0x19a44d68 |
| `oleaut32.dll` | 8 | 0x19a44d70 |
| `shlwapi.dll` | 12 | 0x19a45268 |
| `ws2_32.dll` | 1 | 0x19a45730 |
| `ws2_32.dll` | 10 | 0x19a45738 |
| `ws2_32.dll` | 11 | 0x19a45740 |
| `ws2_32.dll` | 111 | 0x19a45748 |
| `ws2_32.dll` | 112 | 0x19a45750 |
| `ws2_32.dll` | 115 | 0x19a45758 |
| `ws2_32.dll` | 116 | 0x19a45760 |
| `ws2_32.dll` | 12 | 0x19a45768 |
| `ws2_32.dll` | 13 | 0x19a45770 |
| `ws2_32.dll` | 15 | 0x19a45778 |
| `ws2_32.dll` | 151 | 0x19a45780 |
| `ws2_32.dll` | 16 | 0x19a45788 |
| `ws2_32.dll` | 17 | 0x19a45790 |
| `ws2_32.dll` | 18 | 0x19a45798 |
| `ws2_32.dll` | 19 | 0x19a457a0 |
| `ws2_32.dll` | 2 | 0x19a457a8 |
| `ws2_32.dll` | 20 | 0x19a457b0 |
| `ws2_32.dll` | 21 | 0x19a457b8 |
| `ws2_32.dll` | 22 | 0x19a457c0 |
| `ws2_32.dll` | 23 | 0x19a457c8 |
| `ws2_32.dll` | 3 | 0x19a457d0 |
| `ws2_32.dll` | 4 | 0x19a457d8 |
| `ws2_32.dll` | 5 | 0x19a457e0 |
| `ws2_32.dll` | 52 | 0x19a457e8 |
| `ws2_32.dll` | 57 | 0x19a457f0 |
| `ws2_32.dll` | 6 | 0x19a457f8 |
| `ws2_32.dll` | 7 | 0x19a45800 |
| `ws2_32.dll` | 8 | 0x19a45808 |
| `ws2_32.dll` | 9 | 0x19a45810 |
| `d3d12.dll` | 101 | 0x62944d0 |

34 entries are imported by ordinal in total; the rest are by name and carry a hint (the TSV has the hint column).

### 5.3 Delay-load imports

35 entries over 6 DLLs (34 named, 1 by ordinal).

| DLL | entries | by name | by ordinal | INT RVA | IAT RVA |
|---|---|---|---|---|---|
| `amd_ags_x64.dll` | 2 | 2 | 0 | 0x5e48ab0 | 0x6294418 |
| `bink2w64.dll` | 19 | 19 | 0 | 0x5e48ac8 | 0x6294430 |
| `d3d12.dll` | 2 | 1 | 1 | 0x5e48b68 | 0x62944d0 |
| `GFSDK_Aftermath_Lib.x64.dll` | 3 | 3 | 0 | 0x5e48a58 | 0x62943c0 |
| `libHAPI.dll` | 3 | 3 | 0 | 0x5e48b80 | 0x62944e8 |
| `MFPlat.DLL` | 6 | 6 | 0 | 0x5e48a78 | 0x62943e0 |
| **total** | **35** | **34** | **1** | | |

### 5.4 Completeness

- DLL name and thunk name strings that did not resolve: 0.
- Duplicate DLL names in the regular table: 0.
- DLL names shared between the regular and delay tables: 0.
- Every row, with hint where one exists: `engine-imports.tsv` (762 rows) and `engine-delay-imports.tsv` (35 rows). In both TSVs the `rva` column is the IAT slot's RVA; `ordinal` is filled only for by-ordinal entries, `hint` only for by-name entries.

## 6. TLS

`IMAGE_TLS_DIRECTORY64` at RVA 0x5510000:

| field | value | RVA | section |
|---|---|---|---|
| `StartAddressOfRawData` | 0x145835a60 | 0x5835a60 | `.xtext` |
| `EndAddressOfRawData` | 0x145837df8 | 0x5837df8 | `.xtext` |
| `AddressOfIndex` | 0x146294fb0 | 0x6294fb0 | `.rdata` |
| `AddressOfCallBacks` | 0x159a3a000 | 0x19a3a000 | `.idata` |
| `SizeOfZeroFill` | 0 | | |
| `Characteristics` | 0x500000 | | |

The raw TLS data spans 9,112 B of `.xtext`.

Callbacks (3), read as a zero-terminated VA array at 0x159a3a000:

| # | VA | RVA | section |
|---|---|---|---|
| 0 | 0x159a39000 | 0x19a39000 | `.xdata` |
| 1 | 0x1443d6274 | 0x43d6274 | `.text` |
| 2 | 0x1443d62ec | 0x43d62ec | `.text` |

Entry point: RVA 0x19a40020, VA 0x159a40020, section **`.xtls`** — the entry point does lie in the TLS-named section `.xtls` (PASS against the known value).

The entry stub itself (capstone, 64-bit), showing what the first instructions do:

| address | bytes | instruction |
|---|---|---|
| 0x159a40020 | `488d6424d8` | `lea rsp, [rsp - 0x28]` |
| 0x159a40025 | `50` | `push rax` |
| 0x159a40026 | `51` | `push rcx` |
| 0x159a40027 | `52` | `push rdx` |
| 0x159a40028 | `803dd1ffffff00` | `cmp byte ptr [rip - 0x2f], 0` |
| 0x159a4002f | `7523` | `jne 0x159a40054` |
| 0x159a40031 | `488d05c8ff5be6` | `lea rax, [rip - 0x19a40038]` |
| 0x159a40038 | `488d0d913e0000` | `lea rcx, [rip + 0x3e91]` |
| 0x159a4003f | `488b10` | `mov rdx, qword ptr [rax]` |
| 0x159a40042 | `480500100000` | `add rax, 0x1000` |
| 0x159a40048 | `4839c8` | `cmp rax, rcx` |
| 0x159a4004b | `7cf2` | `jl 0x159a4003f` |
| 0x159a4004d | `c605acffffff01` | `mov byte ptr [rip - 0x54], 1` |
| 0x159a40054 | `5a` | `pop rdx` |
| 0x159a40055 | `59` | `pop rcx` |
| 0x159a40056 | `58` | `pop rax` |
| 0x159a40057 | `488d642428` | `lea rsp, [rsp + 0x28]` |
| 0x159a4005c | `e99fefffff` | `jmp 0x159a3f000` |

Measured behaviour of the stub: it reads one qword per 4 KB page from 0x140000000 up to
0x159a43ed0 (the loop bound equals the end of `.reloc`, RVA 0x19a43ed0, so `.impdata`, `.data`, `.rsrc` and `.link` lie above the bound), sets the byte at 0x159a40000 to 1, restores the three registers and jumps to `0x159a3f000` (RVA 0x19a3f000, the start of `.udata`). The code occupies 0x41 bytes (0x159a40020..0x159a40060). `.xtls` has `VirtualSize` 0x61 and is preceded by 0x20 bytes of multi-byte NOP padding; of its 512-byte raw block, the 48 non-zero bytes at raw offsets 0x1d0..0x1ff lie beyond `VirtualSize` and are therefore not mapped (not interpreted here). What the target does is outside this document's scope.

## 7. Load config

`Size` = 312 B, directory size 312 B. `GuardFlags` = **0x100**.

`GuardFlags` decoded:

| flag | state |
|---|---|
| `IMAGE_GUARD_CF_INSTRUMENTED` | **set** |
| `IMAGE_GUARD_CFW_INSTRUMENTED` | clear |
| `IMAGE_GUARD_CF_FUNCTION_TABLE_PRESENT` | clear |
| `IMAGE_GUARD_SECURITY_COOKIE_UNUSED` | clear |
| `IMAGE_GUARD_PROTECT_DELAYLOAD_IAT` | clear |
| `IMAGE_GUARD_DELAYLOAD_IAT_IN_ITS_OWN_SECTION` | clear |
| `IMAGE_GUARD_CF_EXPORT_SUPPRESSION_INFO_PRESENT` | clear |
| `IMAGE_GUARD_CF_ENABLE_EXPORT_SUPPRESSION` | clear |
| `IMAGE_GUARD_CF_LONGJUMP_TABLE_PRESENT` | clear |
| `IMAGE_GUARD_RF_INSTRUMENTED` | clear |
| `IMAGE_GUARD_RF_ENABLE` | clear |
| `IMAGE_GUARD_RF_STRICT` | clear |
| `IMAGE_GUARD_RETPOLINE_PRESENT` | clear |
| `IMAGE_GUARD_EH_CONTINUATION_TABLE_PRESENT` | clear |
| `IMAGE_GUARD_XFG_ENABLED` | clear |
| `IMAGE_GUARD_CASTGUARD_PRESENT` | clear |
| `IMAGE_GUARD_MEMCPY_PRESENT` | clear |

Guard-function-table stride bits (`GuardFlags >> 28`): 0; unknown bits: 0x0.

Full field table. `zero/absent` means the value is 0, or the field lies beyond the structure's
declared `Size` and therefore was not read.

| offset | field | value | section of pointer | state |
|---|---|---|---|---|
| 0x0 | `size` | 312 (0x138) | — | value |
| 0x4 | `time_date_stamp` | 0 | — | zero |
| 0x8 | `major_version` | 0 | — | zero |
| 0xa | `minor_version` | 0 | — | zero |
| 0xc | `global_flags_clear` | 0 | — | zero |
| 0x10 | `global_flags_set` | 0 | — | zero |
| 0x14 | `critical_section_default_timeout` | 0 | — | zero |
| 0x18 | `de_commit_free_block_threshold` | 0 | — | zero |
| 0x20 | `de_commit_total_free_threshold` | 0 | — | zero |
| 0x28 | `lock_prefix_table` | 0 | — | zero |
| 0x30 | `maximum_allocation_size` | 0 | — | zero |
| 0x38 | `virtual_memory_threshold` | 0 | — | zero |
| 0x40 | `process_affinity_mask` | 0 | — | zero |
| 0x48 | `process_heap_flags` | 0 | — | zero |
| 0x4c | `csd_version` | 0 | — | zero |
| 0x4e | `dependent_load_flags` | 0 | — | zero |
| 0x50 | `edit_list` | 0 | — | zero |
| 0x58 | `security_cookie` | 0x145e551e8 | `.rdata` | pointer |
| 0x60 | `se_handler_table` | 0 | — | zero |
| 0x68 | `se_handler_count` | 0 | — | zero |
| 0x70 | `guard_cf_check_function_pointer` | 0x144eca7e8 | `.xtext` | pointer |
| 0x78 | `guard_cf_dispatch_function_pointer` | 0x144eca7f8 | `.xtext` | pointer |
| 0x80 | `guard_cf_function_table` | 0 | — | zero |
| 0x88 | `guard_cf_function_count` | 0 | — | zero |
| 0x90 | `guard_flags` | 256 (0x100) | — | value |
| 0x94 | `code_integrity_flags` | 0 | — | zero |
| 0x96 | `code_integrity_catalog` | 0 | — | zero |
| 0x98 | `code_integrity_catalog_offset` | 0 | — | zero |
| 0x9c | `code_integrity_reserved` | 0 | — | zero |
| 0xa0 | `guard_address_taken_iat_entry_table` | 0 | — | zero |
| 0xa8 | `guard_address_taken_iat_entry_count` | 0 | — | zero |
| 0xb0 | `guard_long_jump_target_table` | 0 | — | zero |
| 0xb8 | `guard_long_jump_target_count` | 0 | — | zero |
| 0xc0 | `dynamic_value_reloc_table` | 0 | — | zero |
| 0xc8 | `chpe_metadata_pointer` | 0 | — | zero |
| 0xd0 | `guard_rf_failure_routine` | 0 | — | zero |
| 0xd8 | `guard_rf_failure_routine_function_pointer` | 0 | — | zero |
| 0xe0 | `dynamic_value_reloc_table_offset` | 0 | — | zero |
| 0xe4 | `dynamic_value_reloc_table_section` | 0 | — | zero |
| 0xe6 | `reserved2` | 0 | — | zero |
| 0xe8 | `guard_rf_verify_stack_pointer_function_pointer` | 0 | — | zero |
| 0xf0 | `hotpatch_table_offset` | 0 | — | zero |
| 0xf4 | `reserved3` | 0 | — | zero |
| 0xf8 | `enclave_configuration_pointer` | 0 | — | zero |
| 0x100 | `volatile_metadata_pointer` | 0 | — | zero |
| 0x108 | `guard_eh_continuation_table` | 0 | — | zero |
| 0x110 | `guard_eh_continuation_count` | 0 | — | zero |
| 0x118 | `guard_xfg_check_function_pointer` | 0x144eca7f0 | `.xtext` | pointer |
| 0x120 | `guard_xfg_dispatch_function_pointer` | 0x144eca800 | `.xtext` | pointer |
| 0x128 | `guard_xfg_table_dispatch_function_pointer` | 0x144eca808 | `.xtext` | pointer |
| 0x130 | `cast_guard_os_determined_failure_mode` | 0x146294fa0 | `.rdata` | pointer |
| 0x138 | `guard_memcpy_function_pointer` | — | — | absent (beyond `Size`) |

Facts that matter for CFG:

- `GuardFlags` has `IMAGE_GUARD_CF_INSTRUMENTED` set and `IMAGE_GUARD_CF_FUNCTION_TABLE_PRESENT` clear; `GuardCFFunctionTable` = 0 and `GuardCFFunctionCount` = 0 — there is no CFG function table in this load config.
- `GuardCFCheckFunctionPointer` = 0x144eca7e8 (RVA 0x4eca7e8, `.xtext`); dispatch pointer 0x144eca7f8 (RVA 0x4eca7f8).
- XFG pointers are non-zero at offsets 280/288/296 although `IMAGE_GUARD_XFG_ENABLED` is clear and `Size` 312 does not cover `guard_memcpy_function_pointer` (offset 312).
- Security cookie: 0x145e551e8 (RVA 0x5e551e8, `.rdata`).
- SEH handler table: 0, count 0 — both zero, so there is no `SEHandlerTable` in this image (x64 uses `.pdata` instead).
- Zero-valued fields: 42 of the 52 listed (`guard_memcpy_function_pointer` is not zero but absent: it starts at offset 312 and the declared `Size` is 312). The zero fields include `TimeDateStamp`, `GlobalFlagsClear/Set`, `EditList`, the address-taken IAT table, the long-jump table, the dynamic-value-reloc table and the EH-continuation table.

## 8. Debug directory and resources

Covered in sections 3.7 and 3.3. Additional payload details read from the resource bytes:

- `RT_ICON` (type 3, name 1, language 1031) — 36,270 B starting with the PNG signature `89 50 4E 47 0D 0A 1A 0A`; `IHDR` = 256 x 256, bit depth 8, colour type 6.
- `RT_GROUP_ICON` (type 14, name 101, language 1031) — 20 B.
- `RT_VERSION` (type 16, name 1, language 1031) — 568 B `VS_VERSIONINFO`. `VS_FIXEDFILEINFO` file version and product version are both 21.35902.2.34201.

Strings carried by the version resource, in file order:

| # | string |
|---|---|
| 0 | `VS_VERSION_INFO` |
| 1 | `StringFileInfo` |
| 2 | `040004b0` |
| 3 | `CompanyName` |
| 4 | `Ubisoft` |
| 5 | `FileDescription` |
| 6 | `Anno 1800` |
| 7 | `InternalName` |
| 8 | `Anno7.exe` |
| 9 | `LegalCopyright` |
| 10 | `Copyright (C) 2017` |
| 11 | `OriginalFilename` |
| 12 | `Anno7.exe` |
| 13 | `ProductName` |
| 14 | `Anno 1800` |
| 15 | `VarFileInfo` |
| 16 | `Translation` |

- `RT_MANIFEST` (type 24, name 1, language 1033) — 638 B, verbatim:

```xml
<?xml version='1.0' encoding='UTF-8' standalone='yes'?>
<assembly xmlns='urn:schemas-microsoft-com:asm.v1' manifestVersion='1.0'>
  <trustInfo xmlns="urn:schemas-microsoft-com:asm.v3">
    <security>
      <requestedPrivileges>
        <requestedExecutionLevel level='asInvoker' uiAccess='false' />
      </requestedPrivileges>
    </security>
  </trustInfo>
  <dependency>
    <dependentAssembly>
      <assemblyIdentity type='win32' name='Microsoft.Windows.Common-Controls' version='6.0.0.0' processorArchitecture='*' publicKeyToken='6595b64144ccf1df' language='*' />
    </dependentAssembly>
  </dependency>
</assembly>
```

## 9. Relocations

| item | value |
|---|---|
| directory | RVA 0x19d90000, size 2,903,680 B, `.link` |
| blocks | 71,588 |
| 16-bit entries | 1,165,488 |
| `IMAGE_REL_BASED_DIR64` | 1,129,789 (96.94%) |
| `IMAGE_REL_BASED_ABSOLUTE` | 35,699 (3.06%) |

Only type 10 (`DIR64`) and type 0 (`ABSOLUTE`, the linker's block padding) occur; there are no
32-bit `HIGHLOW` or other relocation types, which is what an x64 image requires. The first
block starts at page RVA 0x4eca000 with 258 entries.

## 10. What the import and export names establish

This section states only what the strings in the file prove. It does not claim that a feature
is used at run time, and it does not add knowledge from outside this file.

### 10.1 Imported modules

| module | entries | what the module name alone establishes |
|---|---|---|
| `kernel32.dll` | 262 | Windows base API |
| `python35.dll` | 141 | Python 3.5 (the version is in the file name) |
| `user32.dll` | 75 | Windows user interface |
| `ws2_32.dll` | 47 | Windows Winsock 2 |
| `libcef.dll` | 46 | Chromium Embedded Framework |
| `upc_r2_loader64.dll` | 37 | UPC r2 loader |
| `bcrypt.dll` | 21 | Windows CNG cryptography |
| `bink2w64.dll` | 19 | Bink 2, 64-bit (delay-loaded) |
| `gdi32.dll` | 17 | Windows GDI |
| `winhttp.dll` | 15 | Windows HTTP stack |
| `steam_api64.dll` | 12 | Steam API, 64-bit |
| `advapi32.dll` | 11 | Windows registry/security API |
| `iphlpapi.dll` | 11 | Windows IP helper API |
| `crypt32.dll` | 9 | Windows certificate/crypto API |
| `ntdll.dll` | 9 | Windows native API |
| `ole32.dll` | 8 | Windows COM |
| `shell32.dll` | 8 | Windows shell |
| `dbghelp.dll` | 7 | Windows debugging helpers |
| `MFPlat.DLL` | 6 | Media Foundation platform (delay-loaded) |
| `setupapi.dll` | 5 | Windows device setup |
| `d3dcompiler_47.dll` | 3 | Direct3D shader compiler 47 |
| `GFSDK_Aftermath_Lib.x64.dll` | 3 | GFSDK Aftermath library (delay-loaded) |
| `libHAPI.dll` | 3 | module name only (delay-loaded) |
| `version.dll` | 3 | Windows version API |
| `amd_ags_x64.dll` | 2 | AMD AGS library (delay-loaded) |
| `d3d12.dll` | 2 | Direct3D 12 (delay-loaded) |
| `dxgi.dll` | 2 | DirectX Graphics Infrastructure |
| `ncrypt.dll` | 2 | Windows CNG key storage |
| `oleaut32.dll` | 2 | Windows OLE automation |
| `shlwapi.dll` | 2 | Windows shell light-weight API |
| `wininet.dll` | 2 | Windows Internet API |
| `comctl32.dll` | 1 | Windows common controls |
| `d3d11.dll` | 1 | Direct3D 11 |
| `mfreadwrite.dll` | 1 | Media Foundation read/write |
| `msvcrt.dll` | 1 | Microsoft C runtime |
| `xinput9_1_0.dll` | 1 | XInput 9.1.0 |

Load-time versus delay-load is a fact of the table: `d3d12.dll`, `GFSDK_Aftermath_Lib.x64.dll`, `libHAPI.dll`, `bink2w64.dll`, `amd_ags_x64.dll` and `MFPlat.DLL` are in the delay-load directory; every other module is a load-time import.

### 10.2 Runtimes and libraries evidenced by exports

- `AK::` audio namespace: 274 export names contain `@AK@@`, plus 4 `AkTls*` functions and `g_pAKPluginList`. The names are `SoundEngine`, `MusicEngine`, `StreamMgr`, `MemoryMgr`, `DynamicSequence`, `AkMixer`; the strings say `AK` and no vendor name appears in them. `libHAPI.dll` is imported separately; this document does not connect the two beyond noting both.
- ANTLR3: 59 `antlr3*` exports and 10 `ANTLR*` exports, including `ANTLREffectFileLexerNew/ParserNew` and `ANTLRMaterialLexerNew/ParserNew`.
- CPython: 6 `PyInit_*` module initialisers (section 4).

### 10.3 What is absent

- No CLR header (data directory 14 is empty), so the image declares no managed metadata.
- No JVM import: no `jvm.dll` appears in either import table.
- No `vcruntime*`, `msvcp*`, `ucrtbase*` or `api-ms-win-crt-*` module appears; the only
  CRT-named import module is `msvcrt.dll` with 1 entry. This is a statement about the import
  table only, not about how the C runtime was linked.
- No DirectX 9/10, OpenGL or Vulkan module appears.

## 11. Reproduce

```
python tools\annore\re\pe\pe_map.py <Anno1800.exe> --out <out-dir>
python tools\annore\re\pe\pe_doc.py <Anno1800.exe> <out-dir>
```

The script uses the standard library; `capstone` is imported only for the entry-stub
disassembly and may be absent. It writes:

- `pe_map.json` — every parsed structure, including all sections, directories, export entries,
  import entries and load-config fields;
- `engine-exports.tsv`, `engine-imports.tsv`, `engine-delay-imports.tsv`.

The independent cross-check (not part of the deliverable, requires `pefile`):

```
python tools\annore\re\pe\crosscheck.py <Anno1800.exe> <out-dir>\pe_map.json
```

Limitations stated explicitly:

- The Authenticode signature is **not verified** (section 3.5).
- Resource payloads: sizes, type/name/language ids, the PNG header, `VS_FIXEDFILEINFO`, the
  version strings and the manifest are reported; pixel data and the remaining
  `VS_VERSIONINFO` blocks were not decoded.
- `.pdata` records are counted and sampled, not individually validated against every function.
- Nothing here is derived from Ghidra, from a decompiler or from game data.

## Appendix A — all exports

| ordinal | name | RVA | VA | forwarder |
|---|---|---|---|---|
| 1 | `??0ReadBytesMem@AK@@QEAA@PEBXJ@Z` | 0x4a2cbe0 | 0x144a2cbe0 | — |
| 2 | `??0ReadBytesMem@AK@@QEAA@XZ` | 0x4a2cc00 | 0x144a2cc00 | — |
| 3 | `??0ReadBytesSkip@AK@@QEAA@PEBXJ@Z` | 0x4a2cff0 | 0x144a2cff0 | — |
| 4 | `??0ReadBytesSkip@AK@@QEAA@XZ` | 0x4a2d010 | 0x144a2d010 | — |
| 5 | `??0WriteBytesCount@AK@@QEAA@XZ` | 0x4a2d030 | 0x144a2d030 | — |
| 6 | `??0WriteBytesMem@AK@@QEAA@XZ` | 0x4a2cc20 | 0x144a2cc20 | — |
| 7 | `??1CAkEmitter@@UEAA@XZ` | 0x4a570b0 | 0x144a570b0 | — |
| 8 | `??1CAkGameObject@@UEAA@XZ` | 0x4a83b90 | 0x144a83b90 | — |
| 9 | `??1CAkRegisteredObj@@UEAA@XZ` | 0x4a572f0 | 0x144a572f0 | — |
| 10 | `??1ReadBytesMem@AK@@UEAA@XZ` | 0x4a2cc50 | 0x144a2cc50 | — |
| 11 | `??1ReadBytesSkip@AK@@UEAA@XZ` | 0x4a2d050 | 0x144a2d050 | — |
| 12 | `??1WriteBytesCount@AK@@UEAA@XZ` | 0x4a2d060 | 0x144a2d060 | — |
| 13 | `??1WriteBytesMem@AK@@UEAA@XZ` | 0x4a2cc60 | 0x144a2cc60 | — |
| 14 | `?AddDefaultListener@SoundEngine@AK@@YA?AW4AKRESULT@@_K@Z` | 0x49e6d70 | 0x1449e6d70 | — |
| 15 | `?AddLanguageChangeObserver@StreamMgr@AK@@YA?AW4AKRESULT@@P6AXQEB_WPEAX@Z1@Z` | 0x4a9e9a0 | 0x144a9e9a0 | — |
| 16 | `?AddListener@SoundEngine@AK@@YA?AW4AKRESULT@@_K0@Z` | 0x49e6e10 | 0x1449e6e10 | — |
| 17 | `?AddOutput@SoundEngine@AK@@YA?AW4AKRESULT@@AEBUAkOutputSettings@@PEA_KPEB_KK@Z` | 0x49e6e90 | 0x1449e6e90 | — |
| 18 | `?AddOutputCaptureMarker@SoundEngine@AK@@YA?AW4AKRESULT@@PEBD@Z` | 0x49e7020 | 0x1449e7020 | — |
| 19 | `?ApplyGain@AkMixer@@YAXPEAVAkAudioBuffer@@0UAkRamp@@_N@Z` | 0x4a50de0 | 0x144a50de0 | — |
| 20 | `?ApplyGainAndInterleave@AkMixer@@YAXPEAVAkAudioBuffer@@0UAkRamp@@_N@Z` | 0x4a50df0 | 0x144a50df0 | — |
| 21 | `?Attach@ReadBytesMem@AK@@QEAAXPEBXJ@Z` | 0x4a2cdf0 | 0x144a2cdf0 | — |
| 22 | `?Attach@ReadBytesSkip@AK@@QEAAXPEBXJ@Z` | 0x4a2cdf0 | 0x144a2cdf0 | — |
| 23 | `?Break@DynamicSequence@SoundEngine@AK@@YA?AW4AKRESULT@@K@Z` | 0x49e7380 | 0x1449e7380 | — |
| 24 | `?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ` | 0x68c00 | 0x140068c00 | — |
| 25 | `?Bytes@WriteBytesMem@AK@@UEBAPEAEXZ` | 0x4eb10 | 0x14004eb10 | — |
| 26 | `?CancelBankCallbackCookie@SoundEngine@AK@@YAXPEAX@Z` | 0x49e73f0 | 0x1449e73f0 | — |
| 27 | `?CancelEventCallback@SoundEngine@AK@@YAXK@Z` | 0x49e7410 | 0x1449e7410 | — |
| 28 | `?CancelEventCallbackCookie@SoundEngine@AK@@YAXPEAX@Z` | 0x49e7430 | 0x1449e7430 | — |
| 29 | `?CancelEventCallbackGameObject@SoundEngine@AK@@YAX_K@Z` | 0x49e7450 | 0x1449e7450 | — |
| 30 | `?Clear@WriteBytesCount@AK@@UEAAXXZ` | 0x4a2d190 | 0x144a2d190 | — |
| 31 | `?Clear@WriteBytesMem@AK@@UEAAXXZ` | 0xb98090 | 0x140b98090 | — |
| 32 | `?ClearBanks@SoundEngine@AK@@YA?AW4AKRESULT@@XZ` | 0x49e7470 | 0x1449e7470 | — |
| 33 | `?ClearPreparedEvents@SoundEngine@AK@@YA?AW4AKRESULT@@XZ` | 0x49e7560 | 0x1449e7560 | — |
| 34 | `?Close@DynamicSequence@SoundEngine@AK@@YA?AW4AKRESULT@@K@Z` | 0x49e7630 | 0x1449e7630 | — |
| 35 | `?Count@ReadBytesSkip@AK@@QEAAJXZ` | 0x3a1ae0 | 0x1403a1ae0 | — |
| 36 | `?Count@WriteBytesCount@AK@@UEBAJXZ` | 0xb42b20 | 0x140b42b20 | — |
| 37 | `?Count@WriteBytesMem@AK@@UEBAJXZ` | 0x3a1ae0 | 0x1403a1ae0 | — |
| 38 | `?Create@StreamMgr@AK@@YAPEAVIAkStreamMgr@2@AEBUAkStreamMgrSettings@@@Z` | 0x4a9ec20 | 0x144a9ec20 | — |
| 39 | `?CreateDevice@StreamMgr@AK@@YAKAEBUAkDeviceSettings@@PEAVIAkLowLevelIOHook@12@@Z` | 0x4a9f480 | 0x144a9f480 | — |
| 40 | `?DecodeBank@SoundEngine@AK@@YA?AW4AKRESULT@@PEBXKJAEAPEAXAEAK@Z` | 0x49e7bd0 | 0x1449e7bd0 | — |
| 41 | `?DestroyDevice@StreamMgr@AK@@YA?AW4AKRESULT@@K@Z` | 0x4a9f930 | 0x144a9f930 | — |
| 42 | `?Detach@WriteBytesCount@AK@@UEAAPEAEXZ` | 0x68c00 | 0x140068c00 | — |
| 43 | `?Detach@WriteBytesMem@AK@@UEAAPEAEXZ` | 0x4a2ce00 | 0x144a2ce00 | — |
| 44 | `?EncodeVector@CAkSpeakerPan@@SAXHPEAM0@Z` | 0x4a365b0 | 0x144a365b0 | — |
| 45 | `?ExecuteActionOnEvent@SoundEngine@AK@@YA?AW4AKRESULT@@KW4AkActionOnEventType@12@_KJW4AkCurveInterpolation@@K@Z` | 0x49e80f0 | 0x1449e80f0 | — |
| 46 | `?ExecuteActionOnEvent@SoundEngine@AK@@YA?AW4AKRESULT@@PEBDW4AkActionOnEventType@12@_KJW4AkCurveInterpolation@@K@Z` | 0x49e81e0 | 0x1449e81e0 | — |
| 47 | `?ExecuteActionOnEvent@SoundEngine@AK@@YA?AW4AKRESULT@@PEB_WW4AkActionOnEventType@12@_KJW4AkCurveInterpolation@@K@Z` | 0x49e8220 | 0x1449e8220 | — |
| 48 | `?ExecuteActionOnPlayingID@SoundEngine@AK@@YAXW4AkActionOnEventType@12@KJW4AkCurveInterpolation@@@Z` | 0x49e8260 | 0x1449e8260 | — |
| 49 | `?Falign@MemoryMgr@AK@@YAXJPEAX@Z` | 0x49ba220 | 0x1449ba220 | — |
| 50 | `?FlushAllCaches@StreamMgr@AK@@YAXXZ` | 0x4a9fa10 | 0x144a9fa10 | — |
| 51 | `?Free@MemoryMgr@AK@@YAXJPEAX@Z` | 0x49ba230 | 0x1449ba230 | — |
| 52 | `?GetAudioSettings@SoundEngine@AK@@YA?AW4AKRESULT@@AEAUAkAudioSettings@@@Z` | 0x49e8330 | 0x1449e8330 | — |
| 53 | `?GetBackgroundMusicMute@SoundEngine@AK@@YA_NXZ` | 0x49e8360 | 0x1449e8360 | — |
| 54 | `?GetBufferStatusForPinnedEvent@SoundEngine@AK@@YA?AW4AKRESULT@@KAEAMAEA_N@Z` | 0x49e86c0 | 0x1449e86c0 | — |
| 55 | `?GetBufferStatusForPinnedEvent@SoundEngine@AK@@YA?AW4AKRESULT@@PEBDAEAMAEA_N@Z` | 0x49e8780 | 0x1449e8780 | — |
| 56 | `?GetBufferStatusForPinnedEvent@SoundEngine@AK@@YA?AW4AKRESULT@@PEB_WAEAMAEA_N@Z` | 0x49e87b0 | 0x1449e87b0 | — |
| 57 | `?GetBufferTick@SoundEngine@AK@@YAKXZ` | 0x49e87e0 | 0x1449e87e0 | — |
| 58 | `?GetCategoryStats@MemoryMgr@AK@@YAXJAEAUCategoryStats@12@@Z` | 0x4ee00 | 0x14004ee00 | — |
| 59 | `?GetContainerHistory@SoundEngine@AK@@YA?AW4AKRESULT@@PEAVIWriteBytes@2@@Z` | 0x49e87f0 | 0x1449e87f0 | — |
| 60 | `?GetCurrentLanguage@StreamMgr@AK@@YAPEB_WXZ` | 0x4a9fc90 | 0x144a9fc90 | — |
| 61 | `?GetDecodingMatrixShape@CAkSpeakerPan@@SAXUAkChannelConfig@@AEAKAEAH@Z` | 0x4a369d0 | 0x144a369d0 | — |
| 62 | `?GetDefaultDeviceSettings@StreamMgr@AK@@YAXAEAUAkDeviceSettings@@@Z` | 0x1999ad70 | 0x15999ad70 | — |
| 63 | `?GetDefaultInitSettings@MusicEngine@AK@@YAXAEAUAkMusicSettings@@@Z` | 0x49bec60 | 0x1449bec60 | — |
| 64 | `?GetDefaultInitSettings@SoundEngine@AK@@YAXAEAUAkInitSettings@@@Z` | 0x49e89c0 | 0x1449e89c0 | — |
| 65 | `?GetDefaultPlatformInitSettings@SoundEngine@AK@@YAXAEAUAkPlatformInitSettings@@@Z` | 0x49e8a30 | 0x1449e8a30 | — |
| 66 | `?GetDefaultSettings@MemoryMgr@AK@@YAXAEAUAkMemSettings@@@Z` | 0x19781d30 | 0x159781d30 | — |
| 67 | `?GetDefaultSettings@StreamMgr@AK@@YAXAEAUAkStreamMgrSettings@@@Z` | 0x4ee00 | 0x14004ee00 | — |
| 68 | `?GetDeviceID@AK@@YAKPEAUIMMDevice@@@Z` | 0x4a44d80 | 0x144a44d80 | — |
| 69 | `?GetDeviceIDFromName@AK@@YAKPEA_W@Z` | 0x4a44dd0 | 0x144a44dd0 | — |
| 70 | `?GetDeviceList@SoundEngine@AK@@YA?AW4AKRESULT@@KAEAKPEAUAkDeviceDescription@@@Z` | 0x49e8a40 | 0x1449e8a40 | — |
| 71 | `?GetDeviceList@SoundEngine@AK@@YA?AW4AKRESULT@@KKAEAKPEAUAkDeviceDescription@@@Z` | 0x49e8b30 | 0x1449e8b30 | — |
| 72 | `?GetDeviceSpatialAudioSupport@SoundEngine@AK@@YA?AW4AKRESULT@@K@Z` | 0x4a45040 | 0x144a45040 | — |
| 73 | `?GetDialogueEventCustomPropertyValue@DynamicDialogue@SoundEngine@AK@@YA?AW4AKRESULT@@KKAEAJ@Z` | 0x49e8c70 | 0x1449e8c70 | — |
| 74 | `?GetDialogueEventCustomPropertyValue@DynamicDialogue@SoundEngine@AK@@YA?AW4AKRESULT@@KKAEAM@Z` | 0x49e8d40 | 0x1449e8d40 | — |
| 75 | `?GetDirectSoundInstance@AK@@YAPEAUIDirectSound8@@XZ` | 0x4a9a580 | 0x144a9a580 | — |
| 76 | `?GetFileLocationResolver@StreamMgr@AK@@YAPEAVIAkFileLocationResolver@12@XZ` | 0x4a9fcf0 | 0x144a9fcf0 | — |
| 77 | `?GetGlobalPluginContext@SoundEngine@AK@@YAPEAVIAkGlobalPluginContext@2@XZ` | 0x49e8e10 | 0x1449e8e10 | — |
| 78 | `?GetGlobalStats@MemoryMgr@AK@@YAXAEAUGlobalStats@12@@Z` | 0x4ee00 | 0x14004ee00 | — |
| 79 | `?GetIDFromString@SoundEngine@AK@@YAKPEBD@Z` | 0x49e8e90 | 0x1449e8e90 | — |
| 80 | `?GetIDFromString@SoundEngine@AK@@YAKPEB_W@Z` | 0x49e8f80 | 0x1449e8f80 | — |
| 81 | `?GetObjAndAddref@CAkRegistryMgr@@QEAAPEAVCAkRegisteredObj@@_K@Z` | 0x4a46920 | 0x144a46920 | — |
| 82 | `?GetOutputID@SoundEngine@AK@@YA_KKK@Z` | 0x49e90d0 | 0x1449e90d0 | — |
| 83 | `?GetOutputID@SoundEngine@AK@@YA_KPEBDK@Z` | 0x49e9130 | 0x1449e9130 | — |
| 84 | `?GetOutputID@SoundEngine@AK@@YA_KPEB_WK@Z` | 0x49e91a0 | 0x1449e91a0 | — |
| 85 | `?GetPanningRule@SoundEngine@AK@@YA?AW4AKRESULT@@AEAW4AkPanningRule@@_K@Z` | 0x49e9210 | 0x1449e9210 | — |
| 86 | `?GetPauseTimes@DynamicSequence@SoundEngine@AK@@YA?AW4AKRESULT@@KAEAK0@Z` | 0x49e9290 | 0x1449e9290 | — |
| 87 | `?GetPlayingItem@DynamicSequence@SoundEngine@AK@@YA?AW4AKRESULT@@KAEAKAEAPEAX@Z` | 0x49e9330 | 0x1449e9330 | — |
| 88 | `?GetPlayingSegmentInfo@MusicEngine@AK@@YA?AW4AKRESULT@@KAEAUAkSegmentInfo@@_N@Z` | 0x49bec70 | 0x1449bec70 | — |
| 89 | `?GetSourcePlayPosition@SoundEngine@AK@@YA?AW4AKRESULT@@KPEAJ_N@Z` | 0x49e9450 | 0x1449e9450 | — |
| 90 | `?GetSourcePlayPositions@SoundEngine@AK@@YA?AW4AKRESULT@@KPEAUAkSourcePosition@@PEAK_N@Z` | 0x49e94b0 | 0x1449e94b0 | — |
| 91 | `?GetSourceStreamBuffering@SoundEngine@AK@@YA?AW4AKRESULT@@KAEAJAEA_N@Z` | 0x49e94f0 | 0x1449e94f0 | — |
| 92 | `?GetSpeakerAngles@SoundEngine@AK@@YA?AW4AKRESULT@@PEAMAEAKAEAM_K@Z` | 0x49e9550 | 0x1449e9550 | — |
| 93 | `?GetSpeakerConfiguration@SoundEngine@AK@@YA?AUAkChannelConfig@@_K@Z` | 0x197f65c0 | 0x1597f65c0 | — |
| 94 | `?GetTimeStamp@Monitor@AK@@YAJXZ` | 0x68c00 | 0x140068c00 | — |
| 95 | `?GetWindowsDevice@AK@@YA_NJAEAKPEAPEAUIMMDevice@@W4AkAudioDeviceState@@@Z` | 0x4a45610 | 0x144a45610 | — |
| 96 | `?GetWindowsDeviceCount@AK@@YAKW4AkAudioDeviceState@@@Z` | 0x4a45760 | 0x144a45760 | — |
| 97 | `?GetWindowsDeviceName@AK@@YAPEB_WJAEAKW4AkAudioDeviceState@@@Z` | 0x4a457c0 | 0x144a457c0 | — |
| 98 | `?GetWwiseXAudio2Interface@AK@@YAPEAUIUnknown@@XZ` | 0x4a9af90 | 0x144a9af90 | — |
| 99 | `?Init@MemoryMgr@AK@@YA?AW4AKRESULT@@PEAUAkMemSettings@@@Z` | 0x49b9fb0 | 0x1449b9fb0 | — |
| 100 | `?Init@MusicEngine@AK@@YA?AW4AKRESULT@@PEAUAkMusicSettings@@@Z` | 0x49bec90 | 0x1449bec90 | — |
| 101 | `?Init@SoundEngine@AK@@YA?AW4AKRESULT@@PEAUAkInitSettings@@PEAUAkPlatformInitSettings@@@Z` | 0x49e9680 | 0x1449e9680 | — |
| 102 | `?InitForThread@MemoryMgr@AK@@YAXXZ` | 0x49ba1c0 | 0x1449ba1c0 | — |
| 103 | `?Instance@AkRuntimeEnvironmentMgr@AK@@SAPEAV12@XZ` | 0x4a7f770 | 0x144a7f770 | — |
| 104 | `?IsInitialized@MemoryMgr@AK@@YA_NXZ` | 0x49ba250 | 0x1449ba250 | — |
| 105 | `?IsInitialized@SoundEngine@AK@@YA_NXZ` | 0x49e98a0 | 0x1449e98a0 | — |
| 106 | `?LoadBank@SoundEngine@AK@@YA?AW4AKRESULT@@K@Z` | 0x49e98b0 | 0x1449e98b0 | — |
| 107 | `?LoadBank@SoundEngine@AK@@YA?AW4AKRESULT@@KP6AXKPEBXW43@PEAX@Z2@Z` | 0x49e9980 | 0x1449e9980 | — |
| 108 | `?LoadBank@SoundEngine@AK@@YA?AW4AKRESULT@@PEBDAEAK@Z` | 0x49e9a10 | 0x1449e9a10 | — |
| 109 | `?LoadBank@SoundEngine@AK@@YA?AW4AKRESULT@@PEBDP6AXKPEBXW43@PEAX@Z3AEAK@Z` | 0x49e9b20 | 0x1449e9b20 | — |
| 110 | `?LoadBank@SoundEngine@AK@@YA?AW4AKRESULT@@PEB_WAEAK@Z` | 0x49e9c00 | 0x1449e9c00 | — |
| 111 | `?LoadBank@SoundEngine@AK@@YA?AW4AKRESULT@@PEB_WP6AXKPEBXW43@PEAX@Z3AEAK@Z` | 0x49e9d00 | 0x1449e9d00 | — |
| 112 | `?LoadBankMemoryCopy@SoundEngine@AK@@YA?AW4AKRESULT@@PEBXKAEAK@Z` | 0x49e9de0 | 0x1449e9de0 | — |
| 113 | `?LoadBankMemoryCopy@SoundEngine@AK@@YA?AW4AKRESULT@@PEBXKP6AXK0W43@PEAX@Z2AEAK@Z` | 0x49e9ee0 | 0x1449e9ee0 | — |
| 114 | `?LoadBankMemoryView@SoundEngine@AK@@YA?AW4AKRESULT@@PEBXKAEAK@Z` | 0x49e9fe0 | 0x1449e9fe0 | — |
| 115 | `?LoadBankMemoryView@SoundEngine@AK@@YA?AW4AKRESULT@@PEBXKP6AXK0W43@PEAX@Z2AEAK@Z` | 0x49ea0e0 | 0x1449ea0e0 | — |
| 116 | `?LockPlaylist@DynamicSequence@SoundEngine@AK@@YAPEAVPlaylist@123@K@Z` | 0x49ea1e0 | 0x1449ea1e0 | — |
| 117 | `?Malign@MemoryMgr@AK@@YAPEAXJ_KK@Z` | 0x49ba260 | 0x1449ba260 | — |
| 118 | `?Malloc@MemoryMgr@AK@@YAPEAXJ_K@Z` | 0x49ba270 | 0x1449ba270 | — |
| 119 | `?MixBypassNinNChannels@AkMixer@@YAXPEAVAkAudioBuffer@@0AEAUAkRamp@@PEBM2MGPEAVCAkSrcLpHpFilter@@@Z` | 0x4a50fd0 | 0x144a50fd0 | — |
| 120 | `?MixChannel@AkMixer@@YAXPEAM0MMK@Z` | 0x4a51070 | 0x144a51070 | — |
| 121 | `?MixFilterNinNChannels@AkMixer@@YAXPEAVAkAudioBuffer@@0AEAUAkRamp@@PEBM2MGPEAVCAkSrcLpHpFilter@@@Z` | 0x4a51080 | 0x144a51080 | — |
| 122 | `?MixNinNChannels@AkMixer@@YAXPEAVAkAudioBuffer@@0AEAUAkRamp@@PEBM2MG@Z` | 0x4a51250 | 0x144a51250 | — |
| 123 | `?MixOneInNChannels@AkMixer@@YAXPEIAMPEAVAkAudioBuffer@@UAkChannelConfig@@AEAUAkRamp@@PEBM4MG@Z` | 0x4a51270 | 0x144a51270 | — |
| 124 | `?MuteBackgroundMusic@SoundEngine@AK@@YAX_N@Z` | 0x49ea3f0 | 0x1449ea3f0 | — |
| 125 | `?Open@DynamicSequence@SoundEngine@AK@@YAK_KKP6AXW4AkCallbackType@@PEAUAkCallbackInfo@@@ZPEAXW4DynamicSequenceType@123@@Z` | 0x49ea440 | 0x1449ea440 | — |
| 126 | `?Pause@DynamicSequence@SoundEngine@AK@@YA?AW4AKRESULT@@KJW4AkCurveInterpolation@@@Z` | 0x49ea560 | 0x1449ea560 | — |
| 127 | `?PinEventInStreamCache@SoundEngine@AK@@YA?AW4AKRESULT@@KDD@Z` | 0x49ea5f0 | 0x1449ea5f0 | — |
| 128 | `?PinEventInStreamCache@SoundEngine@AK@@YA?AW4AKRESULT@@PEBDDD@Z` | 0x49ea6e0 | 0x1449ea6e0 | — |
| 129 | `?PinEventInStreamCache@SoundEngine@AK@@YA?AW4AKRESULT@@PEB_WDD@Z` | 0x49ea710 | 0x1449ea710 | — |
| 130 | `?Play@DynamicSequence@SoundEngine@AK@@YA?AW4AKRESULT@@KJW4AkCurveInterpolation@@@Z` | 0x49ea740 | 0x1449ea740 | — |
| 131 | `?PlaySourcePlugin@SoundEngine@AK@@YAKKK_K@Z` | 0x49ea7d0 | 0x1449ea7d0 | — |
| 132 | `?PostCode@Monitor@AK@@YA?AW4AKRESULT@@W4ErrorCode@12@W4ErrorLevel@12@K_KK_N@Z` | 0x2b0f00 | 0x1402b0f00 | — |
| 133 | `?PostEvent@SoundEngine@AK@@YAKK_KKP6AXW4AkCallbackType@@PEAUAkCallbackInfo@@@ZPEAXKPEAUAkExternalSourceInfo@@K@Z` | 0x49ea860 | 0x1449ea860 | — |
| 134 | `?PostEvent@SoundEngine@AK@@YAKPEBD_KKP6AXW4AkCallbackType@@PEAUAkCallbackInfo@@@ZPEAXKPEAUAkExternalSourceInfo@@K@Z` | 0x49eaaa0 | 0x1449eaaa0 | — |
| 135 | `?PostEvent@SoundEngine@AK@@YAKPEB_W_KKP6AXW4AkCallbackType@@PEAUAkCallbackInfo@@@ZPEAXKPEAUAkExternalSourceInfo@@K@Z` | 0x49eab70 | 0x1449eab70 | — |
| 136 | `?PostMIDIOnEvent@SoundEngine@AK@@YA?AW4AKRESULT@@K_KPEAUAkMIDIPost@@G@Z` | 0x49eae20 | 0x1449eae20 | — |
| 137 | `?PostString@Monitor@AK@@YA?AW4AKRESULT@@PEBDW4ErrorLevel@12@K_KK_N@Z` | 0x2b0f00 | 0x1402b0f00 | — |
| 138 | `?PostString@Monitor@AK@@YA?AW4AKRESULT@@PEB_WW4ErrorLevel@12@K_KK_N@Z` | 0x2b0f00 | 0x1402b0f00 | — |
| 139 | `?PostTrigger@SoundEngine@AK@@YA?AW4AKRESULT@@K_K@Z` | 0x49eb160 | 0x1449eb160 | — |
| 140 | `?PostTrigger@SoundEngine@AK@@YA?AW4AKRESULT@@PEBD_K@Z` | 0x49eb1c0 | 0x1449eb1c0 | — |
| 141 | `?PostTrigger@SoundEngine@AK@@YA?AW4AKRESULT@@PEB_W_K@Z` | 0x49eb230 | 0x1449eb230 | — |
| 142 | `?PrepareBank@SoundEngine@AK@@YA?AW4AKRESULT@@W4PreparationType@12@KP6AXKPEBXW43@PEAX@Z3W4AkBankContent@12@@Z` | 0x49eb810 | 0x1449eb810 | — |
| 143 | `?PrepareBank@SoundEngine@AK@@YA?AW4AKRESULT@@W4PreparationType@12@KW4AkBankContent@12@@Z` | 0x49eb8c0 | 0x1449eb8c0 | — |
| 144 | `?PrepareBank@SoundEngine@AK@@YA?AW4AKRESULT@@W4PreparationType@12@PEBDP6AXKPEBXW43@PEAX@Z4W4AkBankContent@12@@Z` | 0x49eb9b0 | 0x1449eb9b0 | — |
| 145 | `?PrepareBank@SoundEngine@AK@@YA?AW4AKRESULT@@W4PreparationType@12@PEBDW4AkBankContent@12@@Z` | 0x49ebaa0 | 0x1449ebaa0 | — |
| 146 | `?PrepareBank@SoundEngine@AK@@YA?AW4AKRESULT@@W4PreparationType@12@PEB_WP6AXKPEBXW43@PEAX@Z4W4AkBankContent@12@@Z` | 0x49ebbc0 | 0x1449ebbc0 | — |
| 147 | `?PrepareBank@SoundEngine@AK@@YA?AW4AKRESULT@@W4PreparationType@12@PEB_WW4AkBankContent@12@@Z` | 0x49ebcb0 | 0x1449ebcb0 | — |
| 148 | `?PrepareEvent@SoundEngine@AK@@YA?AW4AKRESULT@@W4PreparationType@12@PEAKK@Z` | 0x49ebdd0 | 0x1449ebdd0 | — |
| 149 | `?PrepareEvent@SoundEngine@AK@@YA?AW4AKRESULT@@W4PreparationType@12@PEAKKP6AXKPEBXW43@PEAX@Z4@Z` | 0x49ebe50 | 0x1449ebe50 | — |
| 150 | `?PrepareEvent@SoundEngine@AK@@YA?AW4AKRESULT@@W4PreparationType@12@PEAPEBDK@Z` | 0x49ebe80 | 0x1449ebe80 | — |
| 151 | `?PrepareEvent@SoundEngine@AK@@YA?AW4AKRESULT@@W4PreparationType@12@PEAPEBDKP6AXKPEBXW43@PEAX@Z4@Z` | 0x49ec050 | 0x1449ec050 | — |
| 152 | `?PrepareEvent@SoundEngine@AK@@YA?AW4AKRESULT@@W4PreparationType@12@PEAPEB_WK@Z` | 0x49ec1e0 | 0x1449ec1e0 | — |
| 153 | `?PrepareEvent@SoundEngine@AK@@YA?AW4AKRESULT@@W4PreparationType@12@PEAPEB_WKP6AXKPEBXW43@PEAX@Z4@Z` | 0x49ec3b0 | 0x1449ec3b0 | — |
| 154 | `?PrepareGameSyncs@SoundEngine@AK@@YA?AW4AKRESULT@@W4PreparationType@12@W4AkGroupType@@KPEAKK@Z` | 0x49ec6a0 | 0x1449ec6a0 | — |
| 155 | `?PrepareGameSyncs@SoundEngine@AK@@YA?AW4AKRESULT@@W4PreparationType@12@W4AkGroupType@@KPEAKKP6AXKPEBXW43@PEAX@Z5@Z` | 0x49ec740 | 0x1449ec740 | — |
| 156 | `?PrepareGameSyncs@SoundEngine@AK@@YA?AW4AKRESULT@@W4PreparationType@12@W4AkGroupType@@PEBDPEAPEBDK@Z` | 0x49ec780 | 0x1449ec780 | — |
| 157 | `?PrepareGameSyncs@SoundEngine@AK@@YA?AW4AKRESULT@@W4PreparationType@12@W4AkGroupType@@PEBDPEAPEBDKP6AXKPEBXW43@PEAX@Z6@Z` | 0x49ec960 | 0x1449ec960 | — |
| 158 | `?PrepareGameSyncs@SoundEngine@AK@@YA?AW4AKRESULT@@W4PreparationType@12@W4AkGroupType@@PEB_WPEAPEB_WK@Z` | 0x49ecb70 | 0x1449ecb70 | — |
| 159 | `?PrepareGameSyncs@SoundEngine@AK@@YA?AW4AKRESULT@@W4PreparationType@12@W4AkGroupType@@PEB_WPEAPEB_WKP6AXKPEBXW43@PEAX@Z6@Z` | 0x49ecd50 | 0x1449ecd50 | — |
| 160 | `?ReadBytes@ReadBytesMem@AK@@UEAA_NPEAXJAEAJ@Z` | 0x4a2ce20 | 0x144a2ce20 | — |
| 161 | `?ReadBytes@ReadBytesSkip@AK@@UEAA_NPEAXJAEAJ@Z` | 0x4a2d1a0 | 0x144a2d1a0 | — |
| 162 | `?Realloc@MemoryMgr@AK@@YAPEAXJPEAX_K@Z` | 0x49ba280 | 0x1449ba280 | — |
| 163 | `?RegisterAudioDeviceStatusCallback@SoundEngine@AK@@YA?AW4AKRESULT@@P6AXPEAVIAkGlobalPluginContext@2@KKW4AkAudioDeviceEvent@2@W43@@Z@Z` | 0x49ed0d0 | 0x1449ed0d0 | — |
| 164 | `?RegisterBusMeteringCallback@SoundEngine@AK@@YA?AW4AKRESULT@@KP6AXPEAVIAkMetering@2@UAkChannelConfig@@W4AkMeteringFlags@@@Z2@Z` | 0x49ed0e0 | 0x1449ed0e0 | — |
| 165 | `?RegisterBusVolumeCallback@SoundEngine@AK@@YA?AW4AKRESULT@@KP6AXPEAUAkSpeakerVolumeMatrixCallbackInfo@@@Z@Z` | 0x49ed110 | 0x1449ed110 | — |
| 166 | `?RegisterCodec@SoundEngine@AK@@YA?AW4AKRESULT@@KKP6APEAVIAkSoftwareCodec@@PEAX@Z1@Z` | 0x49ed170 | 0x1449ed170 | — |
| 167 | `?RegisterGameObj@SoundEngine@AK@@YA?AW4AKRESULT@@_K@Z` | 0x49ed1a0 | 0x1449ed1a0 | — |
| 168 | `?RegisterGameObj@SoundEngine@AK@@YA?AW4AKRESULT@@_KPEBD@Z` | 0x49ed1a0 | 0x1449ed1a0 | — |
| 169 | `?RegisterGlobalCallback@SoundEngine@AK@@YA?AW4AKRESULT@@P6AXPEAVIAkGlobalPluginContext@2@W4AkGlobalCallbackLocation@@PEAX@ZK2W4AkPluginType@@KK@Z` | 0x49ed240 | 0x1449ed240 | — |
| 170 | `?RegisterPlugin@SoundEngine@AK@@YA?AW4AKRESULT@@W4AkPluginType@@KKP6APEAVIAkPlugin@2@PEAVIAkPluginMemAlloc@2@@ZP6APEAVIAkPluginParam@2@1@ZP6A?AW43@AEAKPEAUAkDeviceDescription@@@Z@Z` | 0x49ed420 | 0x1449ed420 | — |
| 171 | `?RegisterPluginDLL@SoundEngine@AK@@YA?AW4AKRESULT@@PEB_W0@Z` | 0x4a45f20 | 0x144a45f20 | — |
| 172 | `?RegisterResourceMonitorCallback@SoundEngine@AK@@YA?AW4AKRESULT@@P6AXPEBUAkResourceMonitorDataSummary@@@Z@Z` | 0x401a50 | 0x140401a50 | — |
| 173 | `?RemoveDefaultListener@SoundEngine@AK@@YA?AW4AKRESULT@@_K@Z` | 0x49ed490 | 0x1449ed490 | — |
| 174 | `?RemoveLanguageChangeObserver@StreamMgr@AK@@YAXPEAX@Z` | 0x4aa0040 | 0x144aa0040 | — |
| 175 | `?RemoveListener@SoundEngine@AK@@YA?AW4AKRESULT@@_K0@Z` | 0x49ed500 | 0x1449ed500 | — |
| 176 | `?RemoveOutput@SoundEngine@AK@@YA?AW4AKRESULT@@_K@Z` | 0x49ed580 | 0x1449ed580 | — |
| 177 | `?RenderAudio@SoundEngine@AK@@YA?AW4AKRESULT@@_N@Z` | 0x49ed5d0 | 0x1449ed5d0 | — |
| 178 | `?ReplaceOutput@SoundEngine@AK@@YA?AW4AKRESULT@@AEBUAkOutputSettings@@_KPEA_K@Z` | 0x49ed5e0 | 0x1449ed5e0 | — |
| 179 | `?Reserve@WriteBytesCount@AK@@UEAA_NJ@Z` | 0x783c0 | 0x1400783c0 | — |
| 180 | `?Reserve@WriteBytesMem@AK@@UEAA_NJ@Z` | 0x4a2cea0 | 0x144a2cea0 | — |
| 181 | `?ResetListenersToDefault@SoundEngine@AK@@YA?AW4AKRESULT@@_K@Z` | 0x49ed740 | 0x1449ed740 | — |
| 182 | `?ResetRTPCValue@SoundEngine@AK@@YA?AW4AKRESULT@@K_KJW4AkCurveInterpolation@@_N@Z` | 0x49ed790 | 0x1449ed790 | — |
| 183 | `?ResetRTPCValue@SoundEngine@AK@@YA?AW4AKRESULT@@PEBD_KJW4AkCurveInterpolation@@_N@Z` | 0x49ed850 | 0x1449ed850 | — |
| 184 | `?ResetRTPCValue@SoundEngine@AK@@YA?AW4AKRESULT@@PEB_W_KJW4AkCurveInterpolation@@_N@Z` | 0x49ed8b0 | 0x1449ed8b0 | — |
| 185 | `?ResolveDialogueEvent@DynamicDialogue@SoundEngine@AK@@YAKKPEAKKKP6A_NKKPEAX@Z1@Z` | 0x49ed910 | 0x1449ed910 | — |
| 186 | `?ResolveDialogueEvent@DynamicDialogue@SoundEngine@AK@@YAKPEBDPEAPEBDKKP6A_NKKPEAX@Z2@Z` | 0x49ed9f0 | 0x1449ed9f0 | — |
| 187 | `?ResolveDialogueEvent@DynamicDialogue@SoundEngine@AK@@YAKPEB_WPEAPEB_WKKP6A_NKKPEAX@Z2@Z` | 0x49edb20 | 0x1449edb20 | — |
| 188 | `?Resume@DynamicSequence@SoundEngine@AK@@YA?AW4AKRESULT@@KJW4AkCurveInterpolation@@@Z` | 0x49edc50 | 0x1449edc50 | — |
| 189 | `?Seek@DynamicSequence@SoundEngine@AK@@YA?AW4AKRESULT@@KJ_N@Z` | 0x49edce0 | 0x1449edce0 | — |
| 190 | `?Seek@DynamicSequence@SoundEngine@AK@@YA?AW4AKRESULT@@KM_N@Z` | 0x49edd70 | 0x1449edd70 | — |
| 191 | `?SeekOnEvent@SoundEngine@AK@@YA?AW4AKRESULT@@K_KJ_NK@Z` | 0x49ede00 | 0x1449ede00 | — |
| 192 | `?SeekOnEvent@SoundEngine@AK@@YA?AW4AKRESULT@@K_KM_NK@Z` | 0x49edef0 | 0x1449edef0 | — |
| 193 | `?SeekOnEvent@SoundEngine@AK@@YA?AW4AKRESULT@@PEBD_KJ_NK@Z` | 0x49ee000 | 0x1449ee000 | — |
| 194 | `?SeekOnEvent@SoundEngine@AK@@YA?AW4AKRESULT@@PEBD_KM_NK@Z` | 0x49ee040 | 0x1449ee040 | — |
| 195 | `?SeekOnEvent@SoundEngine@AK@@YA?AW4AKRESULT@@PEB_W_KJ_NK@Z` | 0x49ee080 | 0x1449ee080 | — |
| 196 | `?SeekOnEvent@SoundEngine@AK@@YA?AW4AKRESULT@@PEB_W_KM_NK@Z` | 0x49ee0c0 | 0x1449ee0c0 | — |
| 197 | `?SendPluginCustomGameData@SoundEngine@AK@@YA?AW4AKRESULT@@K_KW4AkPluginType@@KKPEBXK@Z` | 0x49ee150 | 0x1449ee150 | — |
| 198 | `?SetActorMixerEffect@SoundEngine@AK@@YA?AW4AKRESULT@@KKK@Z` | 0x49ee280 | 0x1449ee280 | — |
| 199 | `?SetBankLoadIOSettings@SoundEngine@AK@@YA?AW4AKRESULT@@MD@Z` | 0x49ee2f0 | 0x1449ee2f0 | — |
| 200 | `?SetBusConfig@SoundEngine@AK@@YA?AW4AKRESULT@@KUAkChannelConfig@@@Z` | 0x49ee320 | 0x1449ee320 | — |
| 201 | `?SetBusConfig@SoundEngine@AK@@YA?AW4AKRESULT@@PEBDUAkChannelConfig@@@Z` | 0x49ee380 | 0x1449ee380 | — |
| 202 | `?SetBusConfig@SoundEngine@AK@@YA?AW4AKRESULT@@PEB_WUAkChannelConfig@@@Z` | 0x49ee3f0 | 0x1449ee3f0 | — |
| 203 | `?SetBusDevice@SoundEngine@AK@@YA?AW4AKRESULT@@KK@Z` | 0x49ee460 | 0x1449ee460 | — |
| 204 | `?SetBusDevice@SoundEngine@AK@@YA?AW4AKRESULT@@PEBD0@Z` | 0x49ee5e0 | 0x1449ee5e0 | — |
| 205 | `?SetBusDevice@SoundEngine@AK@@YA?AW4AKRESULT@@PEB_W0@Z` | 0x49ee780 | 0x1449ee780 | — |
| 206 | `?SetBusEffect@SoundEngine@AK@@YA?AW4AKRESULT@@KKK@Z` | 0x49eea70 | 0x1449eea70 | — |
| 207 | `?SetBusEffect@SoundEngine@AK@@YA?AW4AKRESULT@@PEBDKK@Z` | 0x49eeae0 | 0x1449eeae0 | — |
| 208 | `?SetBusEffect@SoundEngine@AK@@YA?AW4AKRESULT@@PEB_WKK@Z` | 0x49eeb20 | 0x1449eeb20 | — |
| 209 | `?SetContainerHistory@SoundEngine@AK@@YA?AW4AKRESULT@@PEAVIReadBytes@2@@Z` | 0x49eeb60 | 0x1449eeb60 | — |
| 210 | `?SetCount@WriteBytesCount@AK@@UEAAXJ@Z` | 0xa4d050 | 0x140a4d050 | — |
| 211 | `?SetCount@WriteBytesMem@AK@@UEAAXJ@Z` | 0x4066330 | 0x144066330 | — |
| 212 | `?SetCurrentLanguage@StreamMgr@AK@@YA?AW4AKRESULT@@PEB_W@Z` | 0x4aa00e0 | 0x144aa00e0 | — |
| 213 | `?SetDefaultListeners@SoundEngine@AK@@YA?AW4AKRESULT@@PEB_KK@Z` | 0x49eeda0 | 0x1449eeda0 | — |
| 214 | `?SetFileLocationResolver@StreamMgr@AK@@YAXPEAVIAkFileLocationResolver@12@@Z` | 0x4aa01e0 | 0x144aa01e0 | — |
| 215 | `?SetGameObjectAuxSendValues@SoundEngine@AK@@YA?AW4AKRESULT@@_KPEAUAkAuxSendValue@@K@Z` | 0x49eedb0 | 0x1449eedb0 | — |
| 216 | `?SetGameObjectOutputBusVolume@SoundEngine@AK@@YA?AW4AKRESULT@@_K0M@Z` | 0x49ef050 | 0x1449ef050 | — |
| 217 | `?SetListenerSpatialization@SoundEngine@AK@@YA?AW4AKRESULT@@_K_NUAkChannelConfig@@PEAM@Z` | 0x49ef0d0 | 0x1449ef0d0 | — |
| 218 | `?SetListeners@SoundEngine@AK@@YA?AW4AKRESULT@@_KPEB_KK@Z` | 0x49ef1b0 | 0x1449ef1b0 | — |
| 219 | `?SetLocalOutput@Monitor@AK@@YA?AW4AKRESULT@@KP6AXW4ErrorCode@12@PEB_WW4ErrorLevel@12@K_K@Z@Z` | 0x2b0f00 | 0x1402b0f00 | — |
| 220 | `?SetMaxNumVoicesLimit@SoundEngine@AK@@YA?AW4AKRESULT@@G@Z` | 0x49ef1e0 | 0x1449ef1e0 | — |
| 221 | `?SetMedia@SoundEngine@AK@@YA?AW4AKRESULT@@PEAUAkSourceSettings@@K@Z` | 0x49ef240 | 0x1449ef240 | — |
| 222 | `?SetMemPool@WriteBytesMem@AK@@QEAAXJ@Z` | 0x4a2cf00 | 0x144a2cf00 | — |
| 223 | `?SetMixer@SoundEngine@AK@@YA?AW4AKRESULT@@KK@Z` | 0x49ef270 | 0x1449ef270 | — |
| 224 | `?SetMixer@SoundEngine@AK@@YA?AW4AKRESULT@@PEBDK@Z` | 0x49ef2d0 | 0x1449ef2d0 | — |
| 225 | `?SetMixer@SoundEngine@AK@@YA?AW4AKRESULT@@PEB_WK@Z` | 0x49ef350 | 0x1449ef350 | — |
| 226 | `?SetMultipleObstructionAndOcclusion@SoundEngine@AK@@YA?AW4AKRESULT@@_K0PEAUAkObstructionOcclusionValues@@K@Z` | 0x49ef3d0 | 0x1449ef3d0 | — |
| 227 | `?SetMultiplePositions@SoundEngine@AK@@YA?AW4AKRESULT@@_KPEBUAkChannelEmitter@@GW4MultiPositionType@12@@Z` | 0x49ef6c0 | 0x1449ef6c0 | — |
| 228 | `?SetMultiplePositions@SoundEngine@AK@@YA?AW4AKRESULT@@_KPEBVAkTransform@@GW4MultiPositionType@12@@Z` | 0x49ef6e0 | 0x1449ef6e0 | — |
| 229 | `?SetObjectObstructionAndOcclusion@SoundEngine@AK@@YA?AW4AKRESULT@@_K0MM@Z` | 0x49ef9d0 | 0x1449ef9d0 | — |
| 230 | `?SetOutputVolume@SoundEngine@AK@@YA?AW4AKRESULT@@_KM@Z` | 0x49efa70 | 0x1449efa70 | — |
| 231 | `?SetPanningRule@SoundEngine@AK@@YA?AW4AKRESULT@@W4AkPanningRule@@_K@Z` | 0x49efad0 | 0x1449efad0 | — |
| 232 | `?SetPosition@SoundEngine@AK@@YA?AW4AKRESULT@@_KAEBVAkTransform@@@Z` | 0x49efb30 | 0x1449efb30 | — |
| 233 | `?SetPositionInternal@SoundEngine@AK@@YA?AW4AKRESULT@@_KAEBVAkTransform@@@Z` | 0x49efb50 | 0x1449efb50 | — |
| 234 | `?SetRTPCInternal@CAkRTPCMgr@@QEAA?AW4AKRESULT@@KMAEBVAkRTPCKey@@AEAUTransParamsBase@@W4AkValueMeaning@@_N@Z` | 0x4a219f0 | 0x144a219f0 | — |
| 235 | `?SetRTPCInternal@CAkRTPCMgr@@QEAA?AW4AKRESULT@@KMPEAVCAkRegisteredObj@@KAEAUTransParamsBase@@W4AkValueMeaning@@@Z` | 0x4a220e0 | 0x144a220e0 | — |
| 236 | `?SetRTPCValue@SoundEngine@AK@@YA?AW4AKRESULT@@KM_KJW4AkCurveInterpolation@@_N@Z` | 0x49efd00 | 0x1449efd00 | — |
| 237 | `?SetRTPCValue@SoundEngine@AK@@YA?AW4AKRESULT@@PEBDM_KJW4AkCurveInterpolation@@_N@Z` | 0x49efd30 | 0x1449efd30 | — |
| 238 | `?SetRTPCValue@SoundEngine@AK@@YA?AW4AKRESULT@@PEB_WM_KJW4AkCurveInterpolation@@_N@Z` | 0x49efda0 | 0x1449efda0 | — |
| 239 | `?SetRTPCValueByPlayingID@SoundEngine@AK@@YA?AW4AKRESULT@@KMKJW4AkCurveInterpolation@@_N@Z` | 0x49efe10 | 0x1449efe10 | — |
| 240 | `?SetRTPCValueByPlayingID@SoundEngine@AK@@YA?AW4AKRESULT@@PEBDMKJW4AkCurveInterpolation@@_N@Z` | 0x49efe90 | 0x1449efe90 | — |
| 241 | `?SetRTPCValueByPlayingID@SoundEngine@AK@@YA?AW4AKRESULT@@PEB_WMKJW4AkCurveInterpolation@@_N@Z` | 0x49efef0 | 0x1449efef0 | — |
| 242 | `?SetRandomSeed@SoundEngine@AK@@YAXK@Z` | 0x49f0040 | 0x1449f0040 | — |
| 243 | `?SetScalingFactor@SoundEngine@AK@@YA?AW4AKRESULT@@_KM@Z` | 0x49f0080 | 0x1449f0080 | — |
| 244 | `?SetSpeakerAngles@SoundEngine@AK@@YA?AW4AKRESULT@@PEBMKM_K@Z` | 0x49f00f0 | 0x1449f00f0 | — |
| 245 | `?SetState@SoundEngine@AK@@YA?AW4AKRESULT@@KK@Z` | 0x49f01f0 | 0x1449f01f0 | — |
| 246 | `?SetState@SoundEngine@AK@@YA?AW4AKRESULT@@PEBD0@Z` | 0x49f02d0 | 0x1449f02d0 | — |
| 247 | `?SetState@SoundEngine@AK@@YA?AW4AKRESULT@@PEB_W0@Z` | 0x49f0320 | 0x1449f0320 | — |
| 248 | `?SetSwitch@SoundEngine@AK@@YA?AW4AKRESULT@@KK_K@Z` | 0x49f0370 | 0x1449f0370 | — |
| 249 | `?SetSwitch@SoundEngine@AK@@YA?AW4AKRESULT@@PEBD0_K@Z` | 0x49f03e0 | 0x1449f03e0 | — |
| 250 | `?SetSwitch@SoundEngine@AK@@YA?AW4AKRESULT@@PEB_W0_K@Z` | 0x49f0440 | 0x1449f0440 | — |
| 251 | `?SetVolumeThreshold@SoundEngine@AK@@YA?AW4AKRESULT@@M@Z` | 0x49f04a0 | 0x1449f04a0 | — |
| 252 | `?Size@WriteBytesMem@AK@@QEBAJXZ` | 0xb42b20 | 0x140b42b20 | — |
| 253 | `?StartOutputCapture@SoundEngine@AK@@YA?AW4AKRESULT@@PEB_W@Z` | 0x49f0710 | 0x1449f0710 | — |
| 254 | `?StartProfileThreadUsage@MemoryMgr@AK@@YAXXZ` | 0x4ee00 | 0x14004ee00 | — |
| 255 | `?StartProfilerCapture@SoundEngine@AK@@YA?AW4AKRESULT@@PEB_W@Z` | 0x2b0f00 | 0x1402b0f00 | — |
| 256 | `?Stop@DynamicSequence@SoundEngine@AK@@YA?AW4AKRESULT@@KJW4AkCurveInterpolation@@@Z` | 0x49f07c0 | 0x1449f07c0 | — |
| 257 | `?StopAll@SoundEngine@AK@@YAX_K@Z` | 0x49f0850 | 0x1449f0850 | — |
| 258 | `?StopMIDIOnEvent@SoundEngine@AK@@YA?AW4AKRESULT@@K_K@Z` | 0x49f08c0 | 0x1449f08c0 | — |
| 259 | `?StopOutputCapture@SoundEngine@AK@@YA?AW4AKRESULT@@XZ` | 0x49f0ae0 | 0x1449f0ae0 | — |
| 260 | `?StopPlayingID@SoundEngine@AK@@YAXKJW4AkCurveInterpolation@@@Z` | 0x1980d3f0 | 0x15980d3f0 | — |
| 261 | `?StopProfileThreadUsage@MemoryMgr@AK@@YA_KXZ` | 0x68c00 | 0x140068c00 | — |
| 262 | `?StopProfilerCapture@SoundEngine@AK@@YA?AW4AKRESULT@@XZ` | 0x2b0f00 | 0x1402b0f00 | — |
| 263 | `?StopSourcePlugin@SoundEngine@AK@@YA?AW4AKRESULT@@KKK@Z` | 0x49f0ba0 | 0x1449f0ba0 | — |
| 264 | `?Suspend@SoundEngine@AK@@YA?AW4AKRESULT@@_N@Z` | 0x49f0c20 | 0x1449f0c20 | — |
| 265 | `?Term@MemoryMgr@AK@@YAXXZ` | 0x49ba1d0 | 0x1449ba1d0 | — |
| 266 | `?Term@MusicEngine@AK@@YAXXZ` | 0x49bfb00 | 0x1449bfb00 | — |
| 267 | `?Term@SoundEngine@AK@@YAXXZ` | 0x49f0c40 | 0x1449f0c40 | — |
| 268 | `?TermForThread@MemoryMgr@AK@@YAXXZ` | 0x49ba210 | 0x1449ba210 | — |
| 269 | `?UnloadBank@SoundEngine@AK@@YA?AW4AKRESULT@@KPEBX@Z` | 0x49f1050 | 0x1449f1050 | — |
| 270 | `?UnloadBank@SoundEngine@AK@@YA?AW4AKRESULT@@KPEBXP6AXK0W43@PEAX@Z2@Z` | 0x49f1130 | 0x1449f1130 | — |
| 271 | `?UnloadBank@SoundEngine@AK@@YA?AW4AKRESULT@@PEBDPEBX@Z` | 0x49f11d0 | 0x1449f11d0 | — |
| 272 | `?UnloadBank@SoundEngine@AK@@YA?AW4AKRESULT@@PEBDPEBXP6AXK1W43@PEAX@Z3@Z` | 0x49f11f0 | 0x1449f11f0 | — |
| 273 | `?UnloadBank@SoundEngine@AK@@YA?AW4AKRESULT@@PEB_WPEBX@Z` | 0x49f12d0 | 0x1449f12d0 | — |
| 274 | `?UnloadBank@SoundEngine@AK@@YA?AW4AKRESULT@@PEB_WPEBXP6AXK1W43@PEAX@Z3@Z` | 0x49f12f0 | 0x1449f12f0 | — |
| 275 | `?UnlockPlaylist@DynamicSequence@SoundEngine@AK@@YA?AW4AKRESULT@@K@Z` | 0x49f13d0 | 0x1449f13d0 | — |
| 276 | `?UnpinEventInStreamCache@SoundEngine@AK@@YA?AW4AKRESULT@@K@Z` | 0x49f1480 | 0x1449f1480 | — |
| 277 | `?UnpinEventInStreamCache@SoundEngine@AK@@YA?AW4AKRESULT@@PEBD@Z` | 0x49f1560 | 0x1449f1560 | — |
| 278 | `?UnpinEventInStreamCache@SoundEngine@AK@@YA?AW4AKRESULT@@PEB_W@Z` | 0x49f1580 | 0x1449f1580 | — |
| 279 | `?UnregisterAllGameObj@SoundEngine@AK@@YA?AW4AKRESULT@@XZ` | 0x49f15a0 | 0x1449f15a0 | — |
| 280 | `?UnregisterAudioDeviceStatusCallback@SoundEngine@AK@@YA?AW4AKRESULT@@XZ` | 0x49f15f0 | 0x1449f15f0 | — |
| 281 | `?UnregisterGameObj@SoundEngine@AK@@YA?AW4AKRESULT@@_K@Z` | 0x49f1610 | 0x1449f1610 | — |
| 282 | `?UnregisterGlobalCallback@SoundEngine@AK@@YA?AW4AKRESULT@@P6AXPEAVIAkGlobalPluginContext@2@W4AkGlobalCallbackLocation@@PEAX@ZK@Z` | 0x49f1680 | 0x1449f1680 | — |
| 283 | `?UnregisterResourceMonitorCallback@SoundEngine@AK@@YA?AW4AKRESULT@@P6AXPEBUAkResourceMonitorDataSummary@@@Z@Z` | 0x401a50 | 0x140401a50 | — |
| 284 | `?UnsetMedia@SoundEngine@AK@@YA?AW4AKRESULT@@PEAUAkSourceSettings@@K@Z` | 0x49f17b0 | 0x1449f17b0 | — |
| 285 | `?WakeupFromSuspend@SoundEngine@AK@@YA?AW4AKRESULT@@XZ` | 0x49f1890 | 0x1449f1890 | — |
| 286 | `?WriteBytes@WriteBytesCount@AK@@UEAA_NPEBXJAEAJ@Z` | 0x4a2d1d0 | 0x144a2d1d0 | — |
| 287 | `?WriteBytes@WriteBytesMem@AK@@UEAA_NPEBXJAEAJ@Z` | 0x4a2cf40 | 0x144a2cf40 | — |
| 288 | `?g_PlayingID@SoundEngine@AK@@3JC` | 0x62b8290 | 0x1462b8290 | — |
| 289 | `?g_pAssertHook@@3P6AXPEBD0H@ZEA` | 0x5e5cc80 | 0x145e5cc80 | — |
| 290 | `?g_pRTPCMgr@@3PEAVCAkRTPCMgr@@EA` | 0x62b82e0 | 0x1462b82e0 | — |
| 291 | `?g_pRegistryMgr@@3PEAVCAkRegistryMgr@@EA` | 0x62b8258 | 0x1462b8258 | — |
| 292 | `?g_pSwitchMgr@@3PEAVCAkSwitchMgr@@EA` | 0x62b8300 | 0x1462b8300 | — |
| 293 | `?m_pStreamMgr@IAkStreamMgr@AK@@1PEAV12@EA` | 0x62b8ea8 | 0x1462b8ea8 | — |
| 294 | `ANTLR3_TREE_ADAPTORDebugNew` | 0x1fdfa10 | 0x141fdfa10 | — |
| 295 | `ANTLR3_TREE_ADAPTORNew` | 0xfa494f0 | 0x14fa494f0 | — |
| 296 | `ANTLREffectFileLexerNew` | 0x1f37270 | 0x141f37270 | — |
| 297 | `ANTLREffectFileLexerNewSSD` | 0x1f37280 | 0x141f37280 | — |
| 298 | `ANTLREffectFileParserNew` | 0x1f411a0 | 0x141f411a0 | — |
| 299 | `ANTLREffectFileParserNewSSD` | 0x1f411b0 | 0x141f411b0 | — |
| 300 | `ANTLRMaterialLexerNew` | 0x1f59ab0 | 0x141f59ab0 | — |
| 301 | `ANTLRMaterialLexerNewSSD` | 0x1f59ac0 | 0x141f59ac0 | — |
| 302 | `ANTLRMaterialParserNew` | 0x1f5c270 | 0x141f5c270 | — |
| 303 | `ANTLRMaterialParserNewSSD` | 0x1f5c280 | 0x141f5c280 | — |
| 304 | `AkTlsAllocateSlot` | 0x1980e7d0 | 0x15980e7d0 | — |
| 305 | `AkTlsFreeSlot` | 0x49f26e0 | 0x1449f26e0 | — |
| 306 | `AkTlsGetValue` | 0x49f26f0 | 0x1449f26f0 | — |
| 307 | `AkTlsSetValue` | 0x49f2700 | 0x1449f2700 | — |
| 308 | `PyInit_Anno6` | 0x15ec250 | 0x1415ec250 | — |
| 309 | `PyInit_TextSources` | 0x120de80 | 0x14120de80 | — |
| 310 | `PyInit_anno7` | 0x15f0b30 | 0x1415f0b30 | — |
| 311 | `PyInit_rdmath` | 0x15f06c0 | 0x1415f06c0 | — |
| 312 | `PyInit_scriptengine` | 0x15f0e30 | 0x1415f0e30 | — |
| 313 | `PyInit_uiscenes` | 0x295c460 | 0x14295c460 | — |
| 314 | `antlr3ArboretumNew` | 0xfa56e30 | 0x14fa56e30 | — |
| 315 | `antlr3BaseRecognizerNew` | 0xfa4ca60 | 0x14fa4ca60 | — |
| 316 | `antlr3BaseTreeAdaptorInit` | 0xfa54fb0 | 0x14fa54fb0 | — |
| 317 | `antlr3BaseTreeNew` | 0x1fe99a0 | 0x141fe99a0 | — |
| 318 | `antlr3BitsetCopy` | 0x1fe3ad0 | 0x141fe3ad0 | — |
| 319 | `antlr3BitsetList` | 0x1fe3bf0 | 0x141fe3bf0 | — |
| 320 | `antlr3BitsetLoad` | 0x1fe3c60 | 0x141fe3c60 | — |
| 321 | `antlr3BitsetNew` | 0x1fe3970 | 0x141fe3970 | — |
| 322 | `antlr3BitsetOf` | 0x1fe3ce0 | 0x141fe3ce0 | — |
| 323 | `antlr3BitsetSetAPI` | 0x1fe3a40 | 0x141fe3a40 | — |
| 324 | `antlr3CommonTokenDebugStreamSourceNew` | 0x1fdcc80 | 0x141fdcc80 | — |
| 325 | `antlr3CommonTokenNew` | 0x1fe5e00 | 0x141fe5e00 | — |
| 326 | `antlr3CommonTokenStreamNew` | 0xfa44540 | 0x14fa44540 | — |
| 327 | `antlr3CommonTokenStreamSourceNew` | 0x1fdcd70 | 0x141fdcd70 | — |
| 328 | `antlr3CommonTreeNew` | 0x1fe7d80 | 0x141fe7d80 | — |
| 329 | `antlr3CommonTreeNewFromToken` | 0x1fe7df0 | 0x141fe7df0 | — |
| 330 | `antlr3EnumNew` | 0x1fe07c0 | 0x141fe07c0 | — |
| 331 | `antlr3ExceptionNew` | 0x1fe97b0 | 0x141fe97b0 | — |
| 332 | `antlr3Fclose` | 0x1fdca70 | 0x141fdca70 | — |
| 333 | `antlr3FileStreamNew` | 0x1fdc540 | 0x141fdc540 | — |
| 334 | `antlr3Fopen` | 0x1fdca60 | 0x141fdca60 | — |
| 335 | `antlr3Fread` | 0x1fdcaa0 | 0x141fdcaa0 | — |
| 336 | `antlr3Fsize` | 0x1fdca80 | 0x141fdca80 | — |
| 337 | `antlr3Hash` | 0x1fe0900 | 0x141fe0900 | — |
| 338 | `antlr3HashTableNew` | 0x1fdff30 | 0x141fdff30 | — |
| 339 | `antlr3IntStreamNew` | 0xfa4c090 | 0x14fa4c090 | — |
| 340 | `antlr3IntTrieNew` | 0x1fe1950 | 0x141fe1950 | — |
| 341 | `antlr3LexerNew` | 0x1fddbc0 | 0x141fddbc0 | — |
| 342 | `antlr3LexerNewStream` | 0x1fde1f0 | 0x141fde1f0 | — |
| 343 | `antlr3ListNew` | 0x1fe0940 | 0x141fe0940 | — |
| 344 | `antlr3MTExceptionNew` | 0x1fe4620 | 0x141fe4620 | — |
| 345 | `antlr3ParserNew` | 0xfa4b100 | 0x14fa4b100 | — |
| 346 | `antlr3ParserNewStream` | 0x1fe2630 | 0x141fe2630 | — |
| 347 | `antlr3ParserNewStreamDbg` | 0x1fe2500 | 0x141fe2500 | — |
| 348 | `antlr3RecognitionExceptionNew` | 0x1fe4660 | 0x141fe4660 | — |
| 349 | `antlr3RewriteRuleNODEStreamNewAE` | 0x1fdf290 | 0x141fdf290 | — |
| 350 | `antlr3RewriteRuleNODEStreamNewAEE` | 0x1fdf2e0 | 0x141fdf2e0 | — |
| 351 | `antlr3RewriteRuleNODEStreamNewAEV` | 0x1fdf350 | 0x141fdf350 | — |
| 352 | `antlr3RewriteRuleSubtreeStreamNewAE` | 0x1fdf150 | 0x141fdf150 | — |
| 353 | `antlr3RewriteRuleSubtreeStreamNewAEE` | 0x1fdf190 | 0x141fdf190 | — |
| 354 | `antlr3RewriteRuleSubtreeStreamNewAEV` | 0x1fdf200 | 0x141fdf200 | — |
| 355 | `antlr3RewriteRuleTOKENStreamNewAE` | 0x1fdf040 | 0x141fdf040 | — |
| 356 | `antlr3RewriteRuleTOKENStreamNewAEE` | 0x1fdf080 | 0x141fdf080 | — |
| 357 | `antlr3RewriteRuleTOKENStreamNewAEV` | 0x1fdf0e0 | 0x141fdf0e0 | — |
| 358 | `antlr3SetCTAPI` | 0x1fe7c70 | 0x141fe7c70 | — |
| 359 | `antlr3SetTokenAPI` | 0x1fe6430 | 0x141fe6430 | — |
| 360 | `antlr3SetVectorApi` | 0x1fe0d10 | 0x141fe0d10 | — |
| 361 | `antlr3StackNew` | 0x1fe0b00 | 0x141fe0b00 | — |
| 362 | `antlr3StringFactoryNew` | 0xfa57d80 | 0x14fa57d80 | — |
| 363 | `antlr3StringStreamNew` | 0xfa43250 | 0x14fa43250 | — |
| 364 | `antlr3TokenFactoryNew` | 0xfa546b0 | 0x14fa546b0 | — |
| 365 | `antlr3TokenStreamNew` | 0x1fdcac0 | 0x141fdcac0 | — |
| 366 | `antlr3TopoNew` | 0x1fe1ed0 | 0x141fe1ed0 | — |
| 367 | `antlr3VectorFactoryNew` | 0xfa4a8f0 | 0x14fa4a8f0 | — |
| 368 | `antlr3VectorNew` | 0xfa4a160 | 0x14fa4a160 | — |
| 369 | `antlr3dfapredict` | 0x1fdeba0 | 0x141fdeba0 | — |
| 370 | `antlr3dfaspecialStateTransition` | 0x69630 | 0x140069630 | — |
| 371 | `antlr3dfaspecialTransition` | 0x68c00 | 0x140068c00 | — |
| 372 | `antlr3read8Bit` | 0x1fdc980 | 0x141fdc980 | — |
| 373 | `fillBufferExt` | 0x1fdd9d0 | 0x141fdd9d0 | — |
| 374 | `g_pAKPluginList` | 0x62b8488 | 0x1462b8488 | — |

## Appendix B — Rich header

The Rich header is undocumented MSVC metadata. It is listed here as decrypted values, with no
further interpretation. `comp_id >> 16` is the tool/product id, `comp_id & 0xffff` the build.

`DanS` at 0x80, XOR key `0xae73f3c7`, 6 entries, 827 objects.

| # | product id | build | count |
|---|---|---|---|
| 0 | 257 | 27905 | 61 |
| 1 | 1 | 0 | 762 |
| 2 | 0 | 0 | 1 |
| 3 | 256 | 27905 | 1 |
| 4 | 255 | 27905 | 1 |
| 5 | 258 | 27905 | 1 |

| | | **total** | **827** |

## Appendix C — per-section raw MD5

MD5 of the raw bytes present in the file for each section (same range as the entropy).

| # | section | raw bytes | MD5 |
|---|---|---|---|
| 0 | `.text` | 82,608,128 | `17cddfd5a7f4a3b3ec0f2ff4229a5c2e` |
| 1 | `.xtext` | 16,299,008 | `4e73e954396183cefe7be4e77d56c609` |
| 2 | `.rdata` | 4,453,888 | `65cd9fd31636568f4eacbc51d07aa1ee` |
| 3 | `.sxdata` | 512 | `bf619eac0cdf3f68d496ea9344137e8b` |
| 4 | `.sdata` | 149,504 | `56e84ad61ab505620b8da2275c205e61` |
| 5 | `.text1` | 320,849,408 | `fba09413e5e5d6c06c2f9d37cb4aa7a4` |
| 6 | `.data2` | 58,880 | `1294ee57ea804a1b009bc6e0f1cfd726` |
| 7 | `.xdata` | 512 | `9eae95fc7fa47e954c2604f009ce16cb` |
| 8 | `.idata` | 512 | `7b14189a3d740b9c97013df0474f5544` |
| 9 | `.debug$P` | 10,752 | `4b56885db72c44f3bc7d07afca1dc145` |
| 10 | `.edata` | 512 | `e2a51f55de46b78c6898a8768432ca71` |
| 11 | `.udata` | 1,024 | `32fa028e23ca3dbbd33254225361c851` |
| 12 | `.xtls` | 512 | `89402219a92eaa707079cda074a6e8a1` |
| 13 | `.reloc` | 12,288 | `e195c1a835e823780925b23415d91ec3` |
| 14 | `.impdata` | 54,272 | `a861bdbb874e5a1421afa9337ca48277` |
| 15 | `.data` | 3,355,136 | `663b21c2ae29d6550295e987463a294f` |
| 16 | `.rsrc` | 37,888 | `78b8362e2a882d622ae95c56abf1720e` |
| 17 | `.link` | 2,904,064 | `3c38e615fb9294d8e655b743c9b03fb0` |
