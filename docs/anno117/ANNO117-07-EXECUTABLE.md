# Anno 117 — the executable

Game: 117        Topic: decompiled
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -
Static, read-only survey of `Bin\Win64\Anno117.exe` (396,163,064 B) in
`C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana`, measured 2026-11-07.

**There is no Ghidra project for this binary and none was created.** Nothing in this document is
decompiled. The evidence is exactly two things:

1. the PE header and directory structures, read from the header bytes
   (`tools\annore\pe_inspect.py`, plus a scratch reader in `%TEMP%\opencode\anno117\exe\pe_detail.py`
   that adds sections/data directories/TLS/resources/checksum — `tools\` was not modified);
2. a raw whole-file string scan (`%TEMP%\opencode\anno117\exe\scan_strings.py`), method in §2.

Every offset below is a **file offset** unless it says RVA or VA. Decimal is given for the small
ones and hex for the ones a hex editor needs.

Companion data files:

| file | rows | content |
|---|---:|---|
| [exe-classes.csv](data/exe-classes.csv) | 3,435 | every `namespace::Class::Method`-shaped string: `scope,offset,count` |
| [exe-paths.csv](data/exe-paths.csv) | 433 | every string containing `data/`, `shared/` or `filebrowsercache/`: `path,offset,encoding` |

---

## 1. PE facts

### 1.1 Header

| field | value | where |
|---|---|---|
| size | 396,163,064 B | `GetFileSize` |
| signature | `PE\0\0`, `e_lfanew` at `0x3C` | `+0x3C` |
| optional-header magic | `0x20B` = PE32+ | opt+0 |
| machine | `0x8664` = AMD64 | COFF+0 |
| sections | **14** | COFF+2 |
| `TimeDateStamp` | 1,792,077,446 = **2026-10-15 15:17:26 UTC** | COFF+4 |
| `SizeOfOptionalHeader` | `0xF0` = 240 | COFF+16 |
| `Characteristics` | `0x22` = `EXECUTABLE_IMAGE \| LARGE_ADDRESS_AWARE` | COFF+18 |
| `ImageBase` | `0x140000000` | opt+24 |
| `AddressOfEntryPoint` | RVA `0xC413B60` → VA `0x14C413B60` | opt+16 |
| `SectionAlignment` / `FileAlignment` | `0x1000` / `0x200` | opt+32 |
| `OS` / `Subsystem` version | 6.0 / 6.0 | opt+40, opt+48 |
| `Subsystem` | `2` = `WINDOWS_GUI` | opt+68 |
| `DllCharacteristics` | `0x8160` = `HIGH_ENTROPY_VA \| DYNAMIC_BASE (ASLR) \| NX_COMPAT (DEP) \| TERMINAL_SERVER_AWARE` | opt+70 |
| `CheckSum` field | `0x179DEDDD` (non-zero) | opt+64 |
| certificate table | file offset `0x179CBE00` (396,148,224), size `0x39F8` (14,840), `WIN_CERTIFICATE` revision `0x0200`, type 2 `PKCS_SIGNED_DATA`, **not verified** | dir 4 |

The entry point lands inside `.didata` (RVA `0x7978000 .. 0x176C6888`), the 265 MB read-write-execute
section — the same shape as Anno 1800, whose entry `0x159a40020` lies in `.xtls` and which
`AGENTS.md` records as a protection stub. **INFERRED**: the 117 entry point is a protection stub for
the same reason; nothing here proves it.

### 1.2 Sections

| name | RVA | VA | virtual size | raw ptr | raw size | characteristics |
|---|---|---:|---:|---:|---:|---|
| `.sdata` | `0x1000` | `0x140001000` | 87,732,224 | `0x400` | 87,732,224 | `0x60000020` CODE\|EXECUTE\|READ |
| `.tls$` | `0x53AC000` | `0x1453AC000` | 25,608,192 | `0x53AB400` | 25,608,192 | `0x40000040` INIT_DATA\|READ |
| `.idata` | `0x6C18000` | `0x146C18000` | 9,875,456 | `0x6C17400` | 7,540,736 | `0xC0000040` INIT_DATA\|READ\|WRITE |
| `.bss` | `0x7583000` | `0x147583000` | 3,325,952 | `0x7348400` | 3,325,952 | `0x40000040` |
| `.text1` | `0x78AF000` | `0x1478AF000` | 12,288 | `0x7674400` | 12,288 | `0x40000040` |
| `.code` | `0x78B2000` | `0x1478B2000` | 69,632 | `0x7677400` | 69,632 | `0x40000040` |
| `.debug` | `0x78C3000` | `0x1478C3000` | 741,376 | `0x7688400` | 741,376 | `0x42000040` DISCARDABLE |
| `.didata` | `0x7978000` | `0x147978000` | 265,611,400 | `0x773D400` | 265,611,776 | `0xE0000020` CODE\|EXECUTE\|READ\|WRITE |
| `.xtext` | `0x176C7000` | `0x1576C7000` | 386,543 | `0x1748BE00` | 386,560 | `0x40000020` CODE\|READ |
| `.trace` | `0x17726000` | `0x157726000` | 288 | `0x174EA400` | 512 | `0xC0000020` CODE\|READ\|WRITE |
| `.xdata` | `0x17727000` | `0x157727000` | 34,532 | `0x174EA600` | 34,816 | `0x40000040` |
| `.tls` | `0x17730000` | `0x157730000` | 3,323,100 | `0x174F2E00` | 3,323,392 | `0x40000040` |
| `.udata` | `0x17A5C000` | `0x15A5C0000` | 1,758,056 | `0x1781E400` | 1,758,208 | `0x42000040` DISCARDABLE |
| `.nidata` | `0x17C0A000` | `0x15C0A0000` | 4,096 | `0x179CB800` | 1,536 | `0xC0000000` READ\|WRITE |

**The section names are not a description of their contents.** Each of these is proven by the data
directory that points into it:

| section | what actually lives there | proof |
|---|---|---|
| `.tls` | the **exception table** (`RUNTIME_FUNCTION` array), 3,323,100 B | dir 3 EXCEPTION RVA `0x17730000` = `.tls` RVA |
| `.udata` | the **base relocations**, 1,758,056 B | dir 5 BASERELOC RVA `0x17A5C000` = `.udata` RVA |
| `.nidata` | the **import directory**, 700 B | dir 1 IMPORT RVA `0x17C0A000` = `.nidata` RVA |
| `.code` | the **resource directory** (icons, version, manifest) | dir 2 RESOURCE RVA `0x78B2000` = `.code` RVA |
| `.xdata` | the **export directory** (34,532 of 34,816 B) | dir 0 EXPORT RVA `0x17727040` = `.xdata` RVA |
| `.tls$` | TLS image **and the engine's whole string table** (§2) | dir 9 TLS RVA `0x6394F80`; 3,434/3,435 scopes and 433/433 paths are inside `0x53AB400..0x6C17400` |
| `.didata` | 265 MB RWX blob, contains the entry point | §1.1 |

This is the same trap `AGENTS.md` records for Anno 1800 (`Ghidra labels this binary's exception
table .data`), now applied to more sections. Do not trust the names.

### 1.3 Data directories

| # | name | RVA | size | section |
|---:|---|---:|---:|---|
| 0 | EXPORT | `0x17727040` | 34,352 | `.xdata` |
| 1 | IMPORT | `0x17C0A000` | 700 | `.nidata` |
| 2 | RESOURCE | `0x78B2000` | 69,208 | `.code` |
| 3 | EXCEPTION | `0x17730000` | 3,323,100 | `.tls` |
| 4 | CERTIFICATE | `0x179CBE00` (file offset) | 14,840 | — |
| 5 | BASERELOC | `0x17A5C000` | 1,758,056 | `.udata` |
| 6 | DEBUG | `0x6394D84` | 84 | `.tls$` |
| 9 | TLS | `0x6394F80` | 40 | `.tls$` |
| 10 | LOAD_CONFIG | `0x5497350` | 320 | `.tls$` |
| 12 | IAT | `0x53AC000` | 6,232 | `.tls$` |
| 13 | DELAY_IMPORT | `0x6C06858` | 192 | `.idata` |

Absent (RVA 0, size 0): 7 ARCHITECTURE, 8 GLOBALPTR, 11 BOUND_IMPORT, 14 CLR_RUNTIME,
15 RESERVED. No CLR — native only.

### 1.4 Exports — the module calls itself `Anno117_prot.exe`

| field | value |
|---|---|
| `Name` | **`Anno117_prot.exe`** |
| `NumberOfFunctions` / `NumberOfNames` | 565 / 562 |

The 562 names fall into three groups (counted from the name table, whole export directory):

| group | n | examples |
|---|---:|---|
| Wwise / AK | 386 | `?ExecuteActionOnEvent@SoundEngine@AK@@YA…`, `AK_CommandBuffer_Add`, `??1CAkEmitter@@UEAA@XZ` |
| ANTLR3 | 69 | `ANTLREffectFileLexerNew`, `ANTLREffectFileParserNew`, `ANTLREffectFileParserNewSSD`, `ANTLRMaterialLexerNew`, `ANTLRMaterialParserNew`, `antlr3CommonTokenNew` |
| everything else | 107 | 101 `ctl*` (Intel IGCL: `ctlInit`, `ctlEnumFans`, `ctlOverclockGpuFrequencyOffsetSet`, …), `D3D12SDKPath`, `D3D12SDKVersion`, `NvOptimusEnablement`, `AmdPowerXpressRequestHighPerformance`, `ExportProductMetadata` |

Three consequences, all readable off the export table:

1. **The effect-file and material parsers are ANTLR3 grammars**, and their entry points are exported
   (`ANTLREffectFileLexerNew` / `ANTLREffectFileParserNew` / `ANTLRMaterialLexerNew` /
   `ANTLRMaterialParserNew`, each with an `SSD` variant). `docs/anno117/06-SHADERS.md` should assume
   ANTLR3 grammar-driven parsing of `.fx`/`.fxm`, not a hand-written tokenizer.
2. **`D3D12SDKPath` + `D3D12SDKVersion` are exported**, which is how a D3D12 Agility SDK is located
   and version-negotiated — and `Bin\Win64\D3D12\` is a shipped directory. The exe therefore uses an
   app-local D3D12 runtime, not the system one.
3. **Intel IGCL is statically linked and re-exported** (101 `ctl*` symbols). Anno 1800 exports none.

Anno 1800's export table has 374 names: also 69 ANTLR3 names, no `ctl*`, no D3D12 SDK exports.

The `_prot` suffix plus the `Anno117_prot.pdb` CodeView name (§1.7) is the protection wrapper
naming itself. **INFERRED**: the shipped module is a protected build of an internal module called
`Anno117_prot`; the `_prot` suffix is not a shipped game name.

### 1.5 Imports — 34 descriptors, 789 functions, imphash `64a5560f6c46b3e0cbf17410bc41dd40`

| DLL | n | | DLL | n |
|---|---:|---|---|---:|
| `KERNEL32.dll` | 259 | | `libxess_fg.dll` | 13 |
| `Jolt.dll` | **223** | | `ADVAPI32.dll` | 9 |
| `USER32.dll` | 82 | | `ole32.dll` | 9 |
| `WS2_32.dll` | 42 | | `libxess.dll` | 9 |
| `upc_r2_loader64.dll` | 30 | | `SHELL32.dll` | 7 |
| `ws2_32.dll` | 20 | | `CRYPT32.dll` | 6 |
| `GDI32.dll` | 17 | | `dbghelp.dll` | 6 |
| `libxell.dll` | 6 | | `kernel32.dll` | 6 |
| `WINHTTP.dll` | 6 | | `ntdll.dll` | 5 |
| `amd_fidelityfx_loader_dx12.dll` | 5 | | `advapi32.dll` | 4 |
| `IPHLPAPI.DLL` | 4 | | `bcrypt.dll` | 3 |
| `VERSION.dll` | 3 | | `amd_ags_x64.dll` | 3 |
| `dxgi.dll` | 2 | | `WININET.dll` | 2 |
| `SHLWAPI.dll`, `WINMM.dll`, `COMCTL32.dll`, `GameInput.dll`, `MFReadWrite.dll`, `XINPUT9_1_0.dll`, `shell32.dll`, `Steam64.dll` | 1 each | | | |

Delay imports (dir 13): `bink2w64.dll`, `d3d12.dll`, `dxcompiler.dll`,
`GFSDK_Aftermath_Lib.x64.dll`, `MFPlat.DLL`.

**Two import layers are visible.** Four DLLs appear twice with different casing, and the
lower-case copy imports process-introspection APIs the upper-case one does not:

| lower-case descriptor | functions |
|---|---|
| `kernel32.dll` | `FreeEnvironmentStringsA`, `GetComputerNameW`, `GetEnvironmentStrings`, `GetFileAttributesA`, `GetVolumeInformationW`, `GetWindowsDirectoryW` |
| `advapi32.dll` | `CryptAcquireContextA`, `CryptGetProvParam`, `CryptReleaseContext`, `GetUserNameW` |
| `ntdll.dll` | `NtClose`, `NtCreateSection`, `NtMapViewOfSection`, `NtQuerySystemInformation`, `NtUnmapViewOfSection` |
| `ws2_32.dll` | 20 imports **by ordinal** (`ord1`, `ord2`, `ord3`, `ord4`… `ord116`) |
| `shell32.dll` | `CommandLineToArgvW` |
| `GameInput.dll` | `ord1` |
| `Steam64.dll` | `Test` |

Anno 1800 has no duplicate descriptors. **INFERRED**: the lower-case set belongs to the protection
wrapper (it maps sections, reads volume/computer identity and imports by ordinal to hide names);
nothing in the header says which layer each descriptor comes from.

Renderer/upscaler stack present as *static* imports: `amd_ags_x64`, `amd_fidelityfx_loader_dx12`,
`libxell` (XeLL), `libxess`, `libxess_fg`. DLSS/Streamline (`nvngx_dlss*.dll`, `sl.*.dll`) are
present in `Bin\Win64` but **not** imported — they must be loaded dynamically.

### 1.6 Resources, TLS, load config

Resources — 4 leaves:

| type | path | size | file offset |
|---|---|---:|---|
| 3 `RT_ICON` | `3/1/1031` | 67,624 | `0x7677530` |
| 14 `RT_GROUP_ICON` | `14/101/1031` | 20 | `0x7687D58` |
| 16 `RT_VERSION` | `16/1/1031` | 616 | `0x7687D70` |
| 24 `RT_MANIFEST` | `24/1/1033` | 638 | `0x7687FD8` |

The manifest is the plain default: `requestedExecutionLevel level='asInvoker' uiAccess='false'`,
Common-Controls 6.0 dependency, no DPI or long-path settings.

TLS (dir 9 at `0x6394F80`, raw `0x6394380`):

| field | value |
|---|---|
| `StartAddressOfRawData` | `0x1576C7038` |
| `EndAddressOfRawData` | `0x1576CB978` (47,424 B of TLS image) |
| `AddressOfIndex` | `0x147349844` |
| `AddressOfCallBacks` | `0x1576C7000` — **6 callbacks**: `0x153436C50`, `0x148459780`, `0x14E124740`, `0x144F79DF0`, `0x144F79E68`, `0x14AB16BD0` |
| `SizeOfZeroFill`, `Characteristics` | 0, `0x500000` |

`0x1576C7000` is RVA `0x176C7000` — the first byte of `.xtext`. The TLS callback array therefore
occupies the head of the executable `.xtext` section (Anno 1800's `.xtext` is likewise executable
and holds vtables). A Ghidra pass must treat those six addresses as entry points, not as dead data.

Load config (dir 10, size `0x140`):

| field | value |
|---|---|
| security cookie | `0x146C1BB00` |
| SE handler table / count | 0 / 0 |
| `GuardCFCheckFunctionPointer` | `0x1453AD860` |
| `GuardCFDispatchFunctionPointer` | `0x1453AD870` |
| `GuardCFFunctionTable` / count | 0 / 0 |
| `GuardFlags` | `0x100` = `CF_INSTRUMENTED` **only** |

CFG is instrumented but has no function table, exactly as in Anno 1800 (`GuardFlags 0x100`,
`DllCharacteristics 0x8160`). No `/guard:cf` enforcement, no retpoline record.

### 1.7 Debug directory — the original section names survive

Dir 6 has three entries, all in `.tls$`:

| type | size | file offset | content |
|---:|---:|---|---|
| 2 `CODEVIEW` | 69 | `0x174F2C88` | `RSDS` + GUID + age 4 + **`Anno117_prot.pdb`** |
| 12 `VC_FEATURE` | 20 | `0x67EBB3C` | `00000000 EC110000 4A040000 00000000 B6010000` |
| 13 `POGO` (`GCTL`) | 1,300 | `0x67EBB50` | original linker section list |

The type-13 record enumerates the sections **before** the protector renamed them — a free map of
what the shipped `.sdata`/`.tls$`/`.didata` actually are:

```
.text  .text$di  .text$mn  .text$mn$00  .text$mn$21  .text$x  .text$yd
.idata$5  .00cfg  .CRT$XCA … .CRT$XTZ  .rdata  .rdata$00  .rdata$T  .rdata$r
.rdata$voltmd  .rdata$zzzdbg  .rtc$IAA … .rtc$TZZ  .tls$ZZZ  .xdata  .xdata$x
.didat$2 … .didat$7  .edata  .idata$2 … .idata$6  .data$r  .data$rs  .didat$5
.pdata  _RDATA  .rsrc$01  .rsrc$02
```

(strings at `108,968,812 … 108,970,072`; the first entry `.text` precedes the window shown)

Note `.tls$ZZZ` — the shipped 25.6 MB `.tls$` carries the name of that original linker contribution,
not of a TLS directory. Anno 1800's POGO record is the same shape (`.text$di .text$mn .text$x …`).

### 1.8 RTTI

36,092 strings begin with `.?AV` or `.?AU`, and **every one is obfuscated**: random-length
alphanumeric suffixes, no `@@`, no readable class name — e.g. `.?AVQWdfdahDkbuaxggbyiPLvLonclI`,
`.?AVgwMdRYisYZTATrIWf`, `.?AViyyAomZnpXEhURjbhmw`. This is the Anno 1800 situation (`RTTI — do not
bother`) continuing, with longer random names. RTTI is not a name source for 117 either.

---

## 2. String scan — method and totals

### 2.1 Method

`%TEMP%\opencode\anno117\exe\scan_strings.py`, read-only `mmap`, 64 MiB windows with 4 KiB
overlap, two regexes over the **whole file** (396,163,064 B, every byte visited once):

```
ASCII   [\x20-\x7e]{6,}
UTF-16  (?:[\x20-\x7e]\x00){6,}     (LE, printable + 0x00, >= 6 pairs)
```

A run is counted at the window that contains its first byte, so no run is double-counted.

One correction was needed and applied: a UTF-16 run that directly follows an ASCII string
terminated by a *single* `0x00` can start one byte early and swallow the ASCII string's last
character (`"DiffuseFileName\0" + "data/…"` was being read as `"edata/…"`). The scanner now advances
the start while the preceding byte is printable ASCII. Verified against a hexdump at `90069854`:
the true string starts at `90069856`.

### 2.2 Totals

| measure | Anno117.exe | Anno1800.exe (same scanner) |
|---|---:|---:|
| file bytes | 396,163,064 | 430,808,600 |
| ASCII runs ≥ 6 | 1,120,591 | 1,106,499 |
| UTF-16LE runs ≥ 6 | **1,984** | 3,662 |
| distinct strings | 364,028 | 438,274 |
| total string characters | 14,472,828 | 9,681,439 |
| of which length 6–9 | 929,382 (82.8 %) | — |

82.8 % of the ASCII runs are 6–9 characters of machine code that happens to be printable
(`UVWATAUAVAWH`, `H!<$_H`, `ffffff.`). The **meaningful** text is a small fraction; that is why the
category counts below matter more than the totals.

### 2.3 `namespace::Class::Method` scope strings — `exe-classes.csv`

* **3,435** distinct scope-shaped strings, **3,435 occurrences** — every one appears exactly once
  in the file (`count` column is 1 for all 3,435 rows). Of these, **2,437 start with an engine
  namespace** (`rdgs` 1,004, `halo` 1,169, `rd3d` 160, `rdsdk` 29, `rdui` 20, `rdse` 19, `rdps` 17,
  `rdnet` 12, `rdgc` 7, …) and **998 are library/other** (`Storm` 132, `Result` 40, `AK` 24,
  `Phoenix` 20, `JobLogin` 19, `session` 18, `harbour` 18, `Modio` 15, CRT internals such as
  `__crt_strtox::floating_point_value::as_double`, …). The CSV is the raw set, not a filtered one.
* 3,434 of them sit in `.tls$` (`0x53AB400..0x6C17400`). The one exception is the 6-character
  string `NR::NR` at 386,260,485, inside the protected `.didata` blob — a false positive of the
  shape rule, not an engine name. So the whole log-name surface is one contiguous 25.6 MB block.
* 2,109 have two components (`ns::Name`), 1,326 have three or more (`ns::Class::Method`).
* Aggregating by `ns::Class` gives **2,573 distinct `ns::X` prefixes**, of which **1,986** have an
  upper-case second component (class-shaped). 464 of those prefixes carry ≥ 3-component scopes.

The count is far below Anno 1800's (7,379 scope strings, same scanner). §6 gives the comparison;
the short version is that 117 ships **less than half** the engine log-name surface, and its UI
framework changed name from `rdui`/`phoenix` to `halo`.

**Top 40 `ns::Class` prefixes by number of distinct scopes** (full list in the CSV):

| # | class | scopes | first offset | | # | class | scopes | first offset |
|---:|---|---:|---:|---|---:|---|---:|---:|
| 1 | `rdgs::CAIUnitManager` | 38 | 91,661,208 | | 21 | `rdgs::CPropertyNavalMilitaryAI` | 10 | 91,914,456 |
| 2 | `rdgs::CNavalSquad` | 25 | 91,751,072 | | 22 | `rdgs::CGameSessionManager` | 9 | 91,671,920 |
| 3 | `rdgs::CPropertyItemContainer` | 25 | 91,968,152 | | 23 | `rdgs::CPropertyFactory7` | 9 | 91,962,064 |
| 4 | `rdgs::CGameObject` | 19 | 91,814,792 | | 24 | `rdgs::CMetaPropertyTechHandler` | 9 | 92,032,368 |
| 5 | `rdse::CSoundEngine` | 19 | 92,526,960 | | 25 | `rdgs::CNotificationManager` | 8 | 91,527,624 |
| 6 | `session::MessageType` | 18 | 88,933,560 | | 26 | `rdgs::CAreaPathManager` | 8 | 91,600,248 |
| 7 | `AK::SpatialAudio` | 17 | 88,135,064 | | 27 | `rdgs::CDiplomacyActionHandler` | 8 | 91,734,328 |
| 8 | `rdgs::CPropertyTradeRouteVehicle` | 16 | 91,986,552 | | 28 | `rdgs::CAppLifecycleFlow` | 8 | 91,742,360 |
| 9 | `rdgs::CMapGenerator` | 16 | 92,021,760 | | 29 | `rdgs::CConstructionArea` | 8 | 91,756,864 |
| 10 | `rdgs::CMessageExecutor` | 15 | 92,393,360 | | 30 | `rdgs::CConditionManager` | 8 | 91,839,032 |
| 11 | `rd3d::CRenderInterface` | 13 | 89,947,800 | | 31 | `rdgs::CPropertyPirate` | 8 | 91,916,720 |
| 12 | `rdgs::COnlineManager` | 13 | 91,532,128 | | 32 | `rdgs::CPropertyHealth` | 8 | 91,964,624 |
| 13 | `rdui::CUiWindowManager` | 12 | 89,319,656 | | 33 | `rdgs::CTransporter` | 8 | 92,110,440 |
| 14 | `rdgs::CStorageNode` | 12 | 92,107,256 | | 34 | `rdnet::CSyncController` | 7 | 88,776,448 |
| 15 | `rdgs::CSessionLoaderJob` | 11 | 91,586,472 | | 35 | `rd3d::CRenderEngine` | 7 | 89,942,728 |
| 16 | `rdgs::CMetaPropertyEmperor` | 11 | 92,017,136 | | 36 | `rdps::CSecondaryStoreClient` | 7 | 91,372,032 |
| 17 | `rdgs::CTradeRouteManager` | 10 | 91,659,984 | | 37 | `rdgs::CItemSocketContainer` | 7 | 91,832,120 |
| 18 | `rdgs::CSquadBase<0>` | 10 | 91,761,560 | | 38 | `rdgs::CHarbor` | 7 | 91,944,640 |
| 19 | `rdgs::CSquadBase<1>` | 10 | 91,762,104 | | 39 | `rdgs::CAISavegameRepairHandler` | 7 | 92,250,616 |
| 20 | `rdgs::CPropertyMilitaryAI` | 10 | 91,906,440 | | 40 | `rd3d::CSession` | 6 | 90,086,024 |

Distinct prefixes per namespace (class-shaped): `halo` 1,168, `rdgs` 328, `Storm` 132, `rd3d` 82,
`Phoenix` 20, `rdsdk` 19, `Modio` 15, `CAkAudioMgr` 10, `CAkLEngine` 9,
`CAkStochasticReflectionEngine` 9, `rdps` 9, `AK` 8, `rdui` 6, `rdgc` 5, `rdnet` 5.

`halo::` is a **new UI/scene framework** in 117: 1,169 type names of the shape
`halo::C…SceneObject` / `…SceneData` / `…View` / `…BtnData`, stored **alphabetically** in one block
(89,604,680 … 89,880,080) — i.e. a generated registration table, not call sites. Anno 1800's
equivalents are `rdui::` (3,402 strings) and `phoenix::` (1,988); 117 has 20 and 20.

### 2.4 Strings containing `data/`, `shared/`, `filebrowsercache/` — `exe-paths.csv`

**433** distinct, **433 occurrences**, all in `.tls$`. **278 are UTF-16LE, 155 ASCII** — i.e. the
engine stores most shipped paths wide.

Distribution by prefix (count of distinct strings): `data/shaders` **118**,
`data/base/graphics/engine` 63, `data/cdlc03/graphics/skins` 34, `data/cdlc02/graphics/roman` 29,
`data/cdlc03/graphics/roman` 25, `data/cdlc01/graphics/roman` 18, `data/cdlc01/graphics/celtic` 17,
`data/base/graphics/library` 14, `data/base/config/engine` 10, `data/dlc01/graphics/roman` 9,
`data/base/config/game` 7, `data/base/config/export` 4, `data/dev/graphics/engine` 3.

The 14 rows that are not `data/…`:

| offset | enc | string |
|---:|---|---|
| 88,749,880 | u | `maindata/file_h.db` |
| 88,749,952 | u | `maindata/checksum_h.db` |
| 91,818,592 | u | `maindata/ifo_checksum.db` |
| 88,750,208 | u | `maindata/benchmark.rda` |
| 91,524,656 | u | `maindata/{}{}.rda` |
| 90,060,192 | u | `/_gamedata/` |
| 90,060,248 | u | `/_a6mdata/` |
| 90,067,488 | u | `shared/` |
| 90,067,376 | u | `test_data/base/ambientsettings/` |
| 90,067,536 | u | `test_data/` |
| 91,838,656 | a | `Browse data/clips/` |
| 92,060,448 | a | `{}/metadata/` |
| 92,096,624 | u | `/app0/data/script/modules/*.lua` |
| 92,612,112 | a | `Not all required log categories are enabled in your data/config/game/debug_ini.lua.` |

`mods/.ubi` and the bare `filebrowsercache` do **not** match the `data/`/`shared/`/`filebrowsercache/`
filter; they are in §3 instead.

35 of the most load-bearing `data/` entries:

| offset | enc | string |
|---:|---|---|
| 88,750,312 | u | `data/dev/mods` |
| 88,734,064 | u | `data/base/config/file_browser_patterns.xml` |
| 88,737,680 | u | `data/base/config/export/assets.xml` |
| 91,140,048 | u | `data/base/config/game/asset/assets.xml` |
| 91,140,128 | u | `data/base/config/game/asset/baseassets.xml` |
| 91,139,856 | u | `data/base/config/game/asset/templates.xml` |
| 88,750,048 | u | `data/base/config/export/templates.xml` |
| 88,750,128 | u | `data/base/config/export/properties.xml` |
| 88,737,776 | u | `data/config/gui/texts_german.xml` |
| 88,737,856 | u | `data/config/gui/texts_english.xml` |
| 88,749,600 | u | `data/console` |
| 88,750,512 | u | `data/base/graphics/ui/appicons/anno8.png` |
| 88,749,656 | a | `data/base/config/pc/bloomberg/bloomberg_settings.ini` |
| 90,155,904 | u | `data/base/graphics/engine/feedback/blueprintfill.png` |
| 90,155,072 | u | `data/base/graphics/engine/noise/noise_3d.dds` |
| 90,069,856 | u | `data/base/graphics/engine/default_diffuse.png` |
| 91,846,032 | u | `data/base/graphics/library/wildlife/sheep/sheep_04.cfg` |
| 90,062,192 | u | `data/shaders/fx/terrain_baking.fx` |
| 90,056,352 | u | `data/shaders/fx/terrain_compress.fx` |
| 90,070,240 | u | `data/shaders/fx/terrain.fx` |
| 90,070,176 | u | `data/shaders/fx/terrain_dawn.fx` |
| 90,070,320 | u | `data/shaders/fx/terrain_britannia.fx` |
| 90,183,920 | u | `data/shaders/fx/terrain_shadow_cull.fx` |
| 90,187,520 | u | `data/shaders/include/constants_terrain.fxh` |
| 90,049,376 | u | `data/shaders/include/constants_material.fxh` |
| 90,167,016 | u | `data/shaders/materials/` |
| 90,167,064 | u | `data/shaders/materials/*.fxm` |
| 90,178,880 | u | `data/shaders/` |
| 90,179,008 | u | `data/shaders/cache/` |
| 91,838,656 | a | `Browse data/clips/` |
| 91,838,616 | u | `data/clips` |
| 92,096,376 | a | `data/script/core/core.lua` |
| 92,095,168 | a | `data/script/core/scriptsystem.lua` |
| 91,744,064 | a | `data/script/benchmark/benchmark.lua` |
| 88,738,000 | u | `.cfg.xml` (mod patch suffix) |

(No `mods/` or bare `filebrowsercache` row appears here — neither matches the `data/` filter; both
are in §3.)

All 118 shader paths are in `exe-paths.csv`: **94 `data/shaders/fx/*.fx` files, the glob
`data/shaders/fx/*.fx`, 18 `data/shaders/include/*.fxh`, the glob `data/shaders/materials/*.fxm`,
and 5 directory strings** (`data/shaders/`, `data/shaders/cache/`, `data/shaders/fx/`,
`data/shaders/include/`, `data/shaders/materials/`).

**`.fxo` does not occur anywhere in the file** (0 hits, whole-file ASCII+UTF-16 scan) — 117 names
sources (`.fx`/`.fxh`), not the 1800-era `.fxo` container. Doc 06 owns what that means for shipped
shaders.

Two terrain shader names have no 1800 counterpart worth flagging:
`data/shaders/fx/terrain_britannia.fx` (90,070,320) and `data/shaders/fx/terrain_dawn.fx`
(90,070,176), plus `data/shaders/fx/terrain_shadow_cull.fx` (90,183,920).

### 2.5 Engine namespace prefixes

Distinct strings containing each prefix (whole file):

| prefix | strings | | prefix | strings |
|---|---:|---|---|---:|
| `halo::` | 2,198 | | `rdse::` | 19 |
| `rdgs::` | **1,013** | | `rdps::` | 17 |
| `rd3d::` | **172** | | `rdnet::` | 12 |
| `Storm::` | 132 | | `rdgc::` | **7** |
| `rdsdk::` | **30** | | `rdlf::` | 1 |
| `AK::` | 24 | | `Phoenix::` | 20 |
| `rdui::` | 20 | | | |

(The task asked for `rdsdk::`/`rd3d::`/`rdgc::`/`rdgs::`: 30 / 172 / 7 / 1,013.)

---

## 3. The RDA / FileDB layer

All of these sit in one contiguous block of `.tls$` (88,734,000 … 88,751,000), i.e. the `rdsdk`
file-system unit's own literal pool; all but two (the salt and `mods{}`) are **wide (UTF-16LE)**.
"Nearest preceding scope" is the closest scope-shaped string at a **lower file offset**; it is
adjacency in a string table, **not** a call relationship (marked INFERRED where used that way).

| string | offset (dec / hex) | enc | nearest preceding scope |
|---|---:|---|---|
| `5443083368c9be33b50e3fdb3a8fa287` (salt) | 88,749,712 / `0x54A3690` | a | `rdgc::CGameClient::InitWorkingDirectory` @ 88,749,496 |
| `maindata/file_h.db` | 88,749,880 / `0x54A3738` | u | `rdgc::CGameClient::InitWorkingDirectory` |
| `maindata/checksum_h.db` | 88,749,952 / **`0x54A3780`** | u | `rdgc::CGameClient::InitWorkingDirectory` |
| `maindata/ifo_checksum.db` | 91,818,592 / `0x5790A60` | u | `rdgs::CGUIDVariation::LoadFcFile` @ 91,818,200 |
| `mods/.ubi` | 88,750,288 / `0x54A38D0` | u | `rdgc::CGameClient::InitRDAFileSystem` @ 88,750,000 |
| `mods{}` | 88,750,256 / `0x54A38B0` | a | `rdgc::CGameClient::InitRDAFileSystem` |
| `modinfo.json` | 88,746,632 / `0x54A2A88` | u | `rdsdk::CZipUtils::LogError` @ 88,746,408 |
| `mod-loader.log` | 88,737,096 / `0x54A0548` | a | `rdsdk::CModArchive::Init` @ 88,737,016 |
| `active-profile.txt` | 88,736,864 / `0x54A0460` | u | `rdsdk::CInOutBinary::WriteToFile` @ 88,735,984 |

**Correction to [FORMAT-SURVEY.md](ANNO117-34-FORMAT-SURVEY.md) §4:** that document gives the wide
`maindata/checksum_h.db` string as `0x54A3792`. The string starts at `0x54A3780` (88,749,952);
`0x54A3792` is 18 bytes into it. Byte-verified: at `0x54A3780` the bytes are
`6d 00 61 00 69 00 6e 00 …` (`m\0a\0i\0n\0…`). The salt offset (`0x54A3690`) and the
`file_h.db` offset (`0x54A3738`) in that document are correct.

The layout around the salt, in file order (hexdump-verified for 88,749,696 … 88,750,016; the tail
rows come from the string dump):

```
88,749,696  "settings.ini\0\0\0\0"                      (tail of bloomberg_settings.ini)
88,749,712  "5443083368c9be33b50e3fdb3a8fa287\0"        salt, ASCII, 32 chars
88,749,752  ".\0c\0h\0e\0c\0k\0s\0u\0m\0\0\0"          wide ".checksum"
88,749,776  "File corruption detected\0"
88,749,808  "Please use the verify function from your uplay client to resolve.\0"
88,749,880  "maindata/file_h.db"                        wide, 18 chars
88,749,920  "Loading archive map failed\n\0"
88,749,952  "maindata/checksum_h.db"                    wide, 22 chars
88,750,000  "rdgc::CGameClient::InitRDAFileSystem"
88,750,048  "data/base/config/export/templates.xml"     wide
88,750,128  "data/base/config/export/properties.xml"    wide
88,750,208  "maindata/benchmark.rda"                    wide
88,750,256  "mods{}"                                    ASCII
88,750,288  "mods/.ubi"                                 wide
88,750,312  "data/dev/mods"                             wide
```

So the same function's literal pool contains the index name, the checksum name, the salt, the
"verify from your uplay client" message and the two export XML names. **INFERRED**: the salt is
consumed by the same unit that opens `maindata/checksum_h.db` (`rdgc::CGameClient::InitRDAFileSystem`
is 48 bytes *after* the checksum string, and the checksum string sits between the salt and that
scope).

### 3.1 The mod loader, in the engine's own words

Strings 88,736,752 … 88,739,000 are the `rdsdk::CModArchive` unit's whole log/format vocabulary, in
file order — i.e. a readable specification of what the loader does. Selected, verbatim:

```
88,736,752  "ActiveProfile "                    88,737,016  "rdsdk::CModArchive::Init"
88,736,768  "DisplayName "                      88,737,048  "Failed to create log file: {}"
88,736,784  "profile.txt"        (wide)         88,737,080  "unversioned"
88,736,808  "default"            (wide)         88,737,096  "mod-loader.log"
88,736,824  "active-options.json"(wide)         88,737,112  "Load \"{}\" {}@{} (from \"{}\")"
88,736,864  "active-profile.txt" (wide)         88,737,144  "-- Load {}@{} (from {})"
88,736,904  "Init modloader (see mods/mod-loader.log for mod related logs)"
88,736,968  "active-options.jsonc" (wide)       88,737,168  "{}: is incompatible with {}"
88,737,200  "{}: is missing a dependency {}"    88,737,264  "Activated mods: 0"
88,737,288  "export.bin"         (wide)         88,737,312  "[SubMod]"
88,737,328  "Activated mods: {} (plus {} nested)"  88,737,368  "Enabled mods: {} (plus {} nested)"
88,737,408  "Enabled mod: {} {} ({}@{})"        88,737,440  "Option: {}: {}"
88,737,456  "rdsdk::CModArchive::LoadMods"      88,737,488  "{}: is replaced by {}@{}"
88,737,520  "{} mod options found"              88,737,544  "Patching completed in {:.0f}s"
88,737,576  "FilesChanged: {}"                  88,737,600  "Search mods..."
88,737,616  "Unload all mods"                   88,737,632  " (enabled by default)"
88,737,656  "<game dir>/"                       88,737,752  "Path: \"{}{}\"{}"
88,738,000  ".cfg.xml"           (wide)         88,738,024  "export.bin.xml" (wide)
88,738,056  ".fc.xml"            (wide)         88,738,072  "{}: Can't find file to patch: {}"
88,738,112  "rdsdk::CModArchive::Log"           88,738,136  "ModArchive Log: {}"
88,738,168  "profiles"
88,738,184  "## Download mods at: https://mod.io/g/anno-117-pax-romana"
88,738,248  "EnableNewMods"   88,738,480  "EnableNewMods"   88,738,592  "# EnableNewMods"
88,738,616  " # not installed"
88,738,704  "## Example: \"ActiveProfile default\" will cause the game to read the profile located at \"/profiles/default.txt\""
88,738,936  "active-options.jsonc: {}"
88,737,952  ".include.xml" (wide)
```

Three facts fall out of this block with no inference:

1. **The mod.io game slug is `anno-117-pax-romana`** (88,738,184).
2. The profile is a **text file** `<game>\profiles\<name>.txt` selected by a line `ActiveProfile <name>`
   in `active-profile.txt`, and mod options live in `active-options.jsonc` — 117's loader is the 1800
   loader plus `active-options.jsonc`.
3. `Expected "Anno": 8 in modinfo.json` (88,747,760) — the `modinfo.json` game key is still **8**,
   which matches `InternalName = Anno8.exe`. A 117 mod declares `"Anno": 8`.

`{}/mods/` and `mods/{}/logos/`, `mods/{}/gallery/{}/` (92,047,672 / 92,060,000 / 92,060,096) are
the mod.io client's own paths, not the loader's.

---

## 4. The renderer

**No render order is claimed here.** Strings cannot order passes; they only name them.

| category (this doc's regex) | distinct | note |
|---|---:|---|
| `RT_…` render targets | **54** | `^RT_[A-Za-z0-9_]*$` |
| `cb…` constant buffers | **83** | `^cb[A-Z][A-Za-z0-9_]*$` |
| strings containing `Pass` (< 80 chars) | 176 | mostly false positives (`CPassiveTrade*`) |
| shader/technique strings | 213 | `Shader`, `shader`, `technique`, `fxo` |

### 4.1 Render targets — 54 names, and they are not 1800's

All 54 (each occurs once):

```
RT_BLUR_INTERMEDIATE  RT_DEFAULT  RT_DEFAULT_ALPHA  RT_DEFAULT_COPY  RT_DEFAULT_DEPTH
RT_DEFAULT_DEPTH_COPY RT_DEPTH_AFTER_TRANSPARENT RT_DESATURATE_MASK RT_DOWNSAMPLED_DEPTH
RT_GBUFFER_0_NORMALS  RT_GBUFFER_1_ALBEDO  RT_GBUFFER_2_GLOSS  RT_GBUFFER_3_VELOCITY
RT_GUI  RT_GUI_DEPTH  RT_HDR_SCREEN  RT_IMPOSTOR_COLOR  RT_IMPOSTOR_DEPTH
RT_LOCAL_SHADOW_DEPTH RT_OCEAN_FOAM RT_OUTLINE RT_OUTLINE_DEPTH RT_PARTICLE_DEPTH
RT_PARTICLE_TARGET RT_PARTICLE_VIEWZ RT_PARTICLE_VOLUME RT_PHYSICAL_WAVES RT_POST_INTERMEDIATE
RT_POST_OUT RT_PropDensityMRT_0 RT_PropDensityMRT_1 RT_REFLECTION_MAP_COLOR
RT_REFLECTION_MAP_DEPTH RT_SDR_SCREEN RT_SHADOW_DEBUG RT_SHADOW_DEPTH RT_SKIN_DEPTH
RT_SKIN_DIFF RT_SKIN_PARAMS RT_SKIN_RESULT RT_SKIN_TEMP RT_SMAA_EDGES RT_SMAA_FEEDBACK
RT_SMAA_FEEDBACK_DEPTH RT_SMAA_RESOLUTION RT_SMAA_RESOLUTION_ALPHA RT_SMAA_RESULT
RT_SMAA_RESULT_DEPTH RT_SMAA_SAMPLES0 RT_SMAA_SAMPLES1 RT_SMAA_WEIGHTS RT_VOLUMETRIC_ACCUM
RT_VOLUME_TARGET RT_VOL_SHADOW_TRANSMITTANCE
```

Only **15** of the 54 exist in Anno 1800. 117 adds a **deferred G-buffer**
(`RT_GBUFFER_0_NORMALS … RT_GBUFFER_3_VELOCITY`), a full SMAA chain (10 `RT_SMAA_*` targets), an
HDR/SDR screen pair (`RT_HDR_SCREEN` / `RT_SDR_SCREEN`) and a volumetric set
(`RT_VOLUMETRIC_ACCUM`, `RT_VOLUME_TARGET`, `RT_VOL_SHADOW_TRANSMITTANCE`); it drops 1800's whole
per-domain set (`RT_TERRAIN`, `RT_WATER`, `RT_MODEL`, `RT_PROP`, `RT_SKY`, `RT_CLOTH`, `RT_GHOST`,
`RT_PHOENIX`, `RT_UNDISCOVERED`, `RT_SSAO`, `RT_DECAL`, …). See §6.

### 4.2 Constant buffers

83 `cb*` names. 6 terrain-relevant, all full names in `.tls$`:

```
90,058,744  cbTerrainRenderParams
90,059,056  cbTerrainNodeShadowCulled        <- the "cbTerrainNode"-like name
90,059,792  cbTerrainUpload
90,060,840  cbTerrainBakingCoarseAlbedo
90,061,688  cbTerrainBaking
90,187,608  cbTerrainShadowCull
```

Anno 1800 has `cbTerrainNode` exactly (see
[READER-CBTERRAINNODE.md](../anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md), b1 of the terrain pass);
**117 has no exact `cbTerrainNode`** — its nearest name is `cbTerrainNodeShadowCulled`, plus a
separate `cbTerrainShadowCull`. Whether that is the same 60-byte b1 block under a new name, or a
new block, cannot be answered from strings.

Only **7 of the 83** `cb*` names exist in Anno 1800 as well: `cbMiscWireLines`, `cbPerContext`,
`cbPropTerrainConstants`, `cbPropUpdateDensity`, `cbShadow`, `cbTerrainBaking`,
`cbTerrainRenderParams`.

Other full names: `cbInlandWaterGlobal`, `cbGrassPlacementConstantBuffer`,
`cbGrassRootConstantsRendering`, `cbGradientCircleRootConstant`, `cbLocalShadowModelRoot`,
`cbDrawCallIndex`, `cbDrawCallIndexData`, `cbEnvironmentUpdate`, `cbAnimationCommands`,
`cbAMAYM1`, `cbAtlasPL`, `cbAtmospL`, `cbClouds`, `cbInland`, `cbInlandH`, `cbDeferr`, …

**`cbPerFrame` occurs 0 times in the whole 396,163,064 B file, in both encodings.** Anno 1800 has
it. Whatever 117 calls its per-frame block, it is not `cbPerFrame` (see the truncation note).

**A second, truncated family exists outside the string table.** Names like `cbModelDH`, `cbShadowH`,
`cbShadowL`, `cbTerraiA`, `cbAreaLi`, `cbBlurRaL`, `cbBorderL`, `cbDistanH` are 7–8 characters and
sit at 38,167,802 / 39,410,474 / 39,720,216 — i.e. in `.sdata` (raw `0x400..0x53AB400`), **not** in
`.tls$`. The same buffer appears in both forms (`cbShadow` full at 38,786,138 and
`cbShadowH`/`cbShadowL` short). **INFERRED**: an 8-byte-inline small-string-optimised name table in
the compiled code, so the scan recovers only the first 8 characters there. Nothing here proves the
full name.

### 4.3 Pass and technique names

The `rd3d` render-layer strings that name a pass are **five**, plus **two** technique names:

| string | offset |
|---|---:|
| `rd3d::CEffectFilePass::Create` | 90,098,624 |
| `rd3d::CEffectFilePassFS::CreatePipelineStateObjects` | 90,047,832 |
| `rd3d::CEffectFilePassFS::CreateRaytracingPipelineStateObject` | 90,048,032 |
| `rd3d::CEffectFilePassFS::CreateShaderTableDesc` | 90,048,176 |
| `rd3d::CEffectFilePassFS::CreateVertexBinding` | 90,047,720 |
| `BorderRenderTechnique` / `RenderBorderLineTechnique` | 90,972,120 / 91,129,392 |

plus `StencilPass`, `CCWStencilPass`, `EarlyPass`, `VolumeBlendOpaquePass` as bare words.
`FS` in `CEffectFilePassFS` is a suffix on the whole 117 render layer (`CDevice3DFS`,
`CCommandQueueFS`, `CPSOCreatorFS`, `CShaderCompilerDXC`, …) where 1800 had `…12`/`…11`
(`CDevice3D12`, `CCommandQueue12`, …). **INFERRED**: `FS` denotes the 117 frame-submission/PSO
layer that replaced the numbered D3D11/D3D12 classes; the suffix is not expanded anywhere in the
strings.

`RD_FX_VERSION` appears twice (90,044,096 `// Shader RD_FX_VERSION %u`, 90,050,040). `EffectFilePass
{} - {} - {}: Shader {} (type {}) not valid` and `Couldn't find shader method "{}", referenced in
"{}", technique "{}"!` are the effect-file loader's diagnostics.

---

## 5. Version and identity

### 5.1 `VS_VERSIONINFO` (resource `16/1/1031`, 616 B at `0x7687D70`)

| key | value |
|---|---|
| `CompanyName` | `Ubisoft` |
| `FileDescription` | `Anno 117: Pax Romana` |
| `InternalName` | **`Anno8.exe`** |
| `OriginalFilename` | **`Anno8.exe`** |
| `LegalCopyright` | `Copyright (C) 2023` |
| `ProductName` | `Anno 117: Pax Romana` |
| `Translation` | `0x0400 0x04B0` (en-US, Unicode) |
| `dwSignature` / `dwStrucVersion` | `0xFEEF04BD` / `0x00010000` |
| `dwFileVersionMS` / `LS` | **1,733,841** (`0x1A74D1`) / **313,942** (`0x4CA56`) |
| `dwProductVersionMS` / `LS` | 1,733,841 / 313,942 |
| `dwFileFlags`, `dwFileOS`, `dwFileType` | `0`, `0x40004` (NT/Win32), `1` (APP) |

There is **no `FileVersion` string key** — the four-part version lives only in the fixed block, and
it is the changelist, not a semantic version: `dwFileVersionMS` = 1,733,841 = the `ChangeList` in the
build string below.

### 5.2 Build string

One ASCII build record at **113,556,064** (inside `.idata`):

```
ChangeList:1733841;Version:3.0.1733841_//Anno8/Anno117_v3_0;User:mnz-svc-build;
Branch://Anno8/Anno117_v3_0;Project Name:Anno8;Time:Thu Oct 15 16:50:52 2026;SDK:N/A;
Exec:anno8.exe;MD5:N/A;
```

plus a short form `3.0.1733841.313942 //Anno8/Anno117_v3_0` at 88,749,152, and the build-stamp
pieces `2026-10-15` (88,749,224), `16:26:49` (88,749,200), `[Build:` (88,749,216), `Anno8 `,
` Win64 `, `GoldmasterSteam`, `Retail`, `Steam ` at 88,749,112 … 88,749,192.

`Anno117_v` occurs **4** times in the file (whole-file ASCII scan), all in those build strings.

Timestamps: PE `TimeDateStamp` 2026-10-15 **15:17:26 UTC**; build string 2026-10-15 **16:50:52**
(local). The PE stamp is ~26 minutes *after* the recorded build time. **INFERRED**: the header was
re-stamped by the protect/repack step, so the PE stamp is not the link time.

### 5.3 Name facts that matter to a reader

* the module's internal name is `Anno8.exe` in both `InternalName` and `OriginalFilename`;
* the engine still calls the project `Anno8` (`Project Name:Anno8`, `Exec:anno8.exe`);
* `Expected "Anno": 8 in modinfo.json` — the mod schema's game id is 8, not 117;
* the export module name is `Anno117_prot.exe` and the PDB is `Anno117_prot.pdb`;
* there is **no** `FileVersion` string and **no** `ProductVersion` string in the resource.

---

## 6. Compared with `Anno1800.exe`

1800: `C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\Bin\Win64\Anno1800.exe`,
430,808,600 B, `TimeDateStamp` 2024-11-11 14:50:10, image base `0x140000000`, entry
`0x159A40020` (in `.xtls`), imphash `de3b4e616cc471116e14b0d5f3029bef`, 30 import descriptors /
762 functions, export name `Anno1800.exe` (374 names), `Anno1800.pdb`.

### 6.1 Shape

| | 117 | 1800 |
|---|---|---|
| file bytes | 396,163,064 (−8.0 %) | 430,808,600 |
| sections | **14** | 17 |
| largest section | `.didata` 265,611,776 B (RWX) | `.text1` 320,849,408 B (RWX) |
| code section | `.sdata` 87,732,224 B (RX) | `.text` 82,608,128 B (RX) |
| string table section | `.tls$` 25,608,192 B | `.xtext` 16,302,080 B (+ `.data` 3.35 MB) |
| import descriptors / functions | 34 / 789 | 30 / 762 |
| delay-import DLLs | 5 | 6 (has `libHAPI.dll`) |
| exports | 565 (386 Wwise, 69 ANTLR3, 101 IGCL `ctl*`, 4 D3D12/GPU) | 374 (Wwise + 69 ANTLR3) |
| certificate size | 14,840 B | 10,264 B |
| load-config size | `0x140` | `0x138` |

Both use the same protector shape: an RWX section of hundreds of MB, an entry point inside it, a
CodeView record naming a `_prot`/plain module, and section names that do not describe their
contents. **INFERRED**: same protection family; not proven.

### 6.2 Imports: what 117 dropped and what it added

Dropped (present in 1800, absent in 117): `libcef.dll` (46), `python35.dll` (141), `d3d11.dll`,
`d3dcompiler_47.dll`, `msvcrt.dll`, `ncrypt.dll`, `oleaut32.dll`, `setupapi.dll`, `steam_api64.dll`
(12), `libHAPI.dll` (delay). Anno 1800 also **exports six Python module entry points**
(`PyInit_Anno6`, `PyInit_anno7`, `PyInit_TextSources`, `PyInit_rdmath`, `PyInit_scriptengine`,
`PyInit_uiscenes`); 117 exports **no `PyInit_*`** at all.

Added: `Jolt.dll` (223), `libxess.dll` (9), `libxess_fg.dll` (13), `libxell.dll` (6),
`amd_ags_x64.dll` (3), `amd_fidelityfx_loader_dx12.dll` (5), `GameInput.dll`, `Steam64.dll`,
`WINMM.dll`, and 101 re-exported Intel IGCL `ctl*` symbols (§1.4). `kernel32` imports fall from
262 to 259 + 6 duplicated, `ws2_32` from 47 to 42 + 20 duplicated (§1.5).

**INFERRED**: the 1800 build embedded Chromium (CEF) and Python 3.5 for UI/scripting; 117 has
neither in the exe (the `data/script/...lua` paths and `rdgs::CScriptBindings` remain, so scripting
moved elsewhere or is statically linked). This is not proven by imports alone.

### 6.3 Scope-string overlap (same scanner, same regex, both whole-file)

| measure | 117 | 1800 | shared | only 117 | only 1800 |
|---|---:|---:|---:|---:|---:|
| distinct scope strings | 3,435 | 7,379 | **918** | 2,517 | 6,461 |
| distinct `ns::Class` prefixes | 464 | 541 | **234** | 230 | 307 |
| distinct path strings | 433 | 1,257 | **64** | 369 | 1,193 |

Only **918 of 117's 3,435** scope names exist in 1800 as well, and only **234 of 464** class
prefixes. The class-name overlap is the useful number for porting: **50.4 % of 117's class prefixes
are 1800 class prefixes**, but only **234 / 541 = 43 %** of 1800's.

Namespace-level class counts (117 vs 1800): `rdgs` 332/435, `rd3d` 68/56, `rdsdk` 18/14, `rdgc` 5/3,
`rdse` 1/1, `rdnet` 5/8, `rdps` 9/6, `rdui` 5/2, `phoenix` 0/2, `halo` 1/1 (prefix only — the
1,168 `halo::C…` type names are counted under their own namespace, see §2.3).

### 6.4 What 117 renamed

| 1800 | 117 | evidence |
|---|---|---|
| `rd3d::CDevice3D12`, `CCommandQueue12`, `CCommandContext12`, `CDescriptorHeap12`, `CConstantBuffer12`, `CFence12`, `CTexture12` … (the `…12`/`…11` family) | `rd3d::CDevice3DFS`, `CCommandQueueFS`, `CCommandContextFS`, `CPermanentDescriptorTablePoolFS`, `CStaticResourcePoolFS`, `CPSOCreatorFS` … | `only1800` list has 20 `…12`/`…11` classes, none in 117; `only117` has 17 `…FS` classes |
| `rd3d::CTerrainIsland` | `rd3d::CTerrainManager`, `rd3d::CTerrainMeshClusterTree`, `rd3d::IslandVolatileDataBuffer` | `CTerrainIsland` occurs **0** times in 117 (§8) |
| `rd3d::CMessageQueue` | **not found** in 117's strings | `MessageQueue` occurs 0 times in 117 |
| `rdui` + `phoenix` UI framework | `halo::` scene framework | 1800: 3,402 + 1,988 strings; 117: 20 + 20, and 1,169 `halo::C…` type names |
| `cbPerFrame` | not found | 0 occurrences in 117 |

The `rd3d::CRenderInterface::Process*` command handlers survive almost unchanged — 13 in 117:

```
89,947,800 EndFrame                              89,948,896 ProcessSessionCreateEmptyIsland
89,947,968 ProcessRenderTargetDelete             89,949,000 ProcessSessionDeleteTerrain
89,948,480 BeginFrame                            89,949,096 ProcessSessionCreateTerrain
89,948,696 SuspendRendering                      89,949,192 ProcessSessionDelete
89,948,776 ProcessPhoenixSetRenderBuffers        89,949,264 ProcessSessionCreate
89,949,336 ProcessAmbientUpdateLocalWaterArea    89,949,440 ProcessAmbientDeleteLocalWaterArea
89,949,544 ProcessAmbientCreateLocalWaterArea
```

This is the same opcode-handler surface `docs/anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md` documents for 1800
(`ProcessSessionCreateTerrain` = opcode `0x81` there), plus three new ambient-water handlers.
**INFERRED**: the per-thread command-stream protocol is unchanged in 117; no byte of 117's
dispatcher was read, so this is name-level only.

---

## 7. What the string table tells you about structure

* The whole engine vocabulary is in **one 25.6 MB read-only section** (`.tls$`), and within it the
  names are grouped by unit: 88.13 M `AK::`/Wwise, 88.73 M `rdsdk` file/zip/thread/scheduler,
  88.93 M `session`/`harbour`, 89.32 M `rdui`, 89.60 M `halo` type names, 89.94 M `rd3d` renderer,
  91.45 M `rdgs` gameplay, 92.53 M `rdse` sound.
* Source-file paths are embedded (`D:\Projects\Anno8MS\Source\Components\…`) for at least
  `GameClient\AreaGameJob.cpp`, `RenderEngine\Common\Manager\ShaderManager.cpp`,
  `GameSession\Manager\LanguageManager.cpp`. `D:\Projects\Anno8MS` is the build root — 117 is
  developed in the **same `Anno8MS` source tree** as 1800.
* `filebrowsercache` (88,734,024) is immediately followed by `data/base/config/file_browser_patterns.xml`
  (88,734,064) and the archive-map names `Buffer` / `CArchive` / `ArchiveMap` / `FileMap`
  (88,734,160 … 88,734,200), matching the shipped `file_browse_patterns` archive and the flat
  `ArchiveMap > FileMap` schema of [02-INDEX.md](ANNO117-02-INDEX.md).
* The FileDB attribute names 117's reader must accept are all present as literals in the same
  block: `FileName` (88,736,176), `Position` (88,736,192), `ArchiveFileIndex` (88,736,208),
  `UncompressedSize` (88,736,232), `CompressedSize` (88,736,256), `ModificationTime` (88,736,280),
  `PathMap` (88,736,304), `ResidentBufferIndex` (88,736,312), `BrowsePattern` (88,736,352),
  `BrowserPatterns` (88,736,368), `Pattern` (88,736,384), `SearchSubDirs` (88,736,392).
  Note `ResidentBufferIndex` **is** still a name in 117 — it just is not emitted by 117's records
  (see [02-INDEX.md](ANNO117-02-INDEX.md)); do not infer the schema from this list.

---

## 8. Absence claims — exact scans

All of the following are `mmap.find()` over **every one of the 396,163,064 bytes**, in both the
ASCII form and the UTF-16LE form, counting all occurrences:

| pattern | ASCII | UTF-16LE |
|---|---:|---:|
| `cbPerFrame` | 0 | 0 |
| `CMessageQueue` (and the bare word `MessageQueue`) | 0 | 0 |
| `CTerrainIsland` | 0 | 0 |
| `file.db` (bare) | 0 | 0 |
| `cbPerFrameTerrain` | 0 | 0 |
| `.fxo` | 0 | 0 |
| `5443083368c9be33b50e3fdb3a8fa287` | 1 | 0 |
| `Anno117_v` | 4 | 0 |
| `Anno8.exe` | 0 | 2 (both in the version resource) |

These are **string-absence** results. They do **not** prove the code is absent: a class whose log
strings were compiled out, or which lives in the 265 MB protected blob, leaves no trace in a raw
scan. Everything in §8 is "not found in the string table", never "does not exist".

---

## 9. What a Ghidra pass on `Anno117.exe` would have to answer first

> **Correction, same day, later pass.** The project now exists (`ghproj_117`, 208,553 `.pdata`
> functions, 133,131 raw strings) and the literal pool **is** referenced from real code:
> `maindata/file_h.db` at `0x1454a4338` is loaded by `lea rdx,[rip+…]` at `0x140468ea6`, and
> `FUN_14338a4e0` (the `ifo_checksum.db` check) decompiles to 382 lines. What remains unreliable is
> the **call graph**: some `E8 rel32` targets are patched at load, so `xref`/`callees` are empty and
> a call target read from disk can point outside the image. So item 1 below is a blocker for
> *call-graph* work, not for string-anchored work. Recipe and first results:
> [10-GHIDRA.md](ANNO117-10-GHIDRA.md).

In dependency order — each item blocks the next:

1. **Which bytes are code?** The entry point (`0x14C413B60`) is inside `.didata`, a 265 MB RWX
   section, and `.sdata` (87 MB) is also executable. Auto-analysis on this file will either
   produce millions of false functions or nothing. The first question is the *unpacking* boundary:
   does `.didata` decrypt itself at startup (the 6 TLS callbacks at `0x1576C7000` are the natural
   suspects) and, if so, what is the memory layout after it runs. Without that, "decompile
   `ProcessSessionCreateTerrain`" has no address to start from.
2. **Does the 1800 symbol map transfer?** 918 scope strings are shared and `AGENTS.md` lists 5,121
   renamed functions for 1800 from 9,415 log strings; 117 has 3,435. The first cheap win is a
   `namescan`-style pass on 117's `.tls$` strings, then a BSim/Function-ID match of 117 functions
   against the 1800 project — but only after (1), because a BSim match on packed bytes is noise.
3. **What replaced `rd3d::CTerrainIsland`?** The 1800 island reader (`SerializeBinary`
   `0x141dd6890`, the mesh chain `0x141ddcbe0 → …`) has no 117 name counterpart. `CTerrainManager`,
   `CTerrainMeshClusterTree::LoadMeshCluster` and `IslandVolatileDataBuffer::SerializeTerrainData`
   are the candidate owners; the question to answer first is which one opens `rd3d.data`, and with
   what header.
4. **What is the `FS` layer's contract?** `CEffectFilePassFS::CreatePipelineStateObjects` /
   `CreateShaderTableDesc` / `CreateRaytracingPipelineStateObject` suggest a persistent-PSO +
   ray-tracing submission model. Whether that changes the pass order relative to 1800 cannot be
   answered from strings; the entry is `rd3d::CRenderEngine::DefineRenderPassIO` (89,942,728) and
   `PrepareNextFramePass` (89,943,952).
5. **Which of the two import layers is the wrapper?** Answering it settles whether the imports,
   exports and the POGO record describe the game or the protector (compare `Anno117_prot.pdb`).

Cheapest first probe, in order: (a) run the POGO/`.xtext`/TLS-callback addresses through
`ghidra_power.py recover`, (b) `dumpall named` on an 1800 project to build the BSim corpus,
(c) only then create a 117 project. Nothing in this document depends on that work.

---

## 10. Evidence index

| claim | source |
|---|---|
| all PE header/section/directory/TLS/resource/load-config values | `tools\annore\pe_inspect.py` + `%TEMP%\opencode\anno117\exe\pe_detail.py` on the header bytes |
| export names, `Anno117_prot.exe` | export directory at RVA `0x17727040`, 562 names read |
| delay imports | dir 13 at RVA `0x6C06858`, 5 descriptors |
| `VS_VERSIONINFO` keys/values | resource `16/1/1031` at `0x7687D70`, 616 B, parsed + hexdump-verified |
| build string, `ChangeList:1733841` | ASCII at 113,556,064 |
| PDB name, original section names | debug dir at RVA `0x6394D84`: type 2 `RSDS` at `0x174F2C88`, type 13 `GCTL` at `0x67EBB50` |
| 36,092 obfuscated RTTI strings | string dump, prefix `.?AV`/`.?AU` |
| every scope/path/salt/mod offset | `strings.tsv.gz` from the whole-file scan; hexdump cross-check at `88,749,696` and `90069854` |
| absence of `cbPerFrame` / `CMessageQueue` / `CTerrainIsland` / `file.db` / `.fxo` | `mmap.find()` over 396,163,064 B, both encodings |
| 1800 comparison | identical scan of `Anno1800.exe` (430,808,600 B) + `pe_inspect.py` |
| section↔directory mapping | data-directory RVAs vs section RVAs (§1.2) |

Scratch (not part of the repo): `%TEMP%\opencode\anno117\exe\{scan_strings.py, analyze.py,
pe_detail.py, 117\, 1800\}`. Nothing under the game install was written; `tools\`, `src\` and every
other document were left untouched.

---

## 11. Deliverables, the five findings that matter, and what is still open

### Deliverables

| path | content |
|---|---|
| `docs/anno117/07-EXECUTABLE.md` | this document |
| `docs/anno117/exe-classes.csv` | 3,435 rows: `scope,offset,count` — every `ns::Class::Method`-shaped string |
| `docs/anno117/exe-paths.csv` | 433 rows: `path,offset,encoding` — every `data/`/`shared/`/`filebrowsercache/` string |

### The five findings

1. **The whole name surface is one 25.6 MB block, and it is less than half of 1800's.** 3,434 of
   3,435 scope strings and all 433 paths live in `.tls$` (`0x53AB400..0x6C17400`). 117 has 3,435
   scope strings against 1800's 7,379, and only 918 are shared; only 234 of 464 class prefixes are
   shared. That is the hard ceiling on a `namescan` pass for 117 and the reason BSim/Function-ID
   against an 1800 project is the only way to recover the rest.

2. **The section table lies, and the POGO record still tells the truth.** The exception table is in
   `.tls`, relocations in `.udata`, imports in `.nidata`, the export directory in `.xdata`,
   resources in `.code` — each proven by the data directory RVA. The type-13 `GCTL` record at
   `0x67EBB50` (108,968,784) still lists the original MSVC sections (`.text`, `.text$mn`, `.rdata`,
   `.pdata`, `.rsrc$01`, `.tls$ZZZ`, …). This is the 1800 trap (`Ghidra labels the exception table
   .data`) in a worse form; any analysis that trusts names will be wrong.

3. **The RDA/FileDB layer is the same unit, unchanged, with the same salt.** `maindata/file_h.db`
   (88,749,880), `maindata/checksum_h.db` (88,749,952) and `5443083368c9be33b50e3fdb3a8fa287`
   (88,749,712) sit within 240 bytes of one another in one literal pool (salt → `file_h.db` +168 →
   `checksum_h.db` +240), with `rdgc::CGameClient::InitRDAFileSystem` 48 bytes after the checksum
   string. The mod loader is also the 1800 loader: `modinfo.json`, `mods/mod-loader.log`,
   `active-profile.txt`, `profiles/<name>.txt`, `ActiveProfile <name>`, `EnableNewMods`, and the
   game key is still **`"Anno": 8`**. 117's difference from 1800 is the index **schema**, not the
   code that opens it.

4. **The renderer changed shape, not just names.** 117 adds a deferred G-buffer
   (`RT_GBUFFER_0_NORMALS … RT_GBUFFER_3_VELOCITY`), a 10-target SMAA chain, a volumetric set and an
   HDR/SDR screen pair, and drops 1800's per-domain targets (`RT_TERRAIN`, `RT_WATER`, `RT_MODEL`,
   `RT_PROP`, `RT_SKY`, …). Only 15 of 54 `RT_` names and 7 of 83 `cb*` names are shared;
   `cbPerFrame` is gone entirely, and `cbTerrainNode` is replaced by `cbTerrainNodeShadowCulled`
   plus `cbTerrainShadowCull`. A pass graph ported from 1800 is invalid until re-derived.

5. **The binary is protected, and the 1800 names cannot be used as xref anchors in it.** Entry point
   `0x14C413B60` is inside a 265 MB RWX `.didata`; the export module is `Anno117_prot.exe` and the
   CodeView name is `Anno117_prot.pdb`; two import layers exist (one importing `NtMapViewOfSection`,
   `GetVolumeInformationW`, `CryptGetProvParam`, `ws2_32` by ordinal); 36,092 RTTI names are
   obfuscated. `rd3d::CTerrainIsland` and `rd3d::CMessageQueue` — the 1800 island-reader and
   command-queue anchors — occur **0 times** in 117, so a Ghidra pass cannot start from a string
   xref the way the 1800 work did.

### Unresolved questions

**Blocking (must be answered before any decompilation is meaningful)**

1. Is `.didata` self-decrypting, and what is the memory image after the six TLS callbacks at
   `0x1576C7000` run? Without this there is no code to analyse — §9.1.
2. Which of the two import-descriptor sets belongs to the protection wrapper, and does the POGO
   record describe the pre- or post-protection link?
3. Does auto-analysis even see `.sdata` (87 MB, RX) as code, or is that section also packed?

**Names and structure**

4. Where did `rd3d::CTerrainIsland` go? Is `rd3d::CTerrainManager` (or
   `CTerrainMeshClusterTree::LoadMeshCluster`, or `IslandVolatileDataBuffer::SerializeTerrainData`)
   the owner of `rd3d.data`? String absence proves nothing about the code.
5. What is `rd3d::CMessageQueue` called in 117, if it exists? The `Process*` handlers survive
   (13 of them), so the queue almost certainly does too, unnamed.
6. What does `FS` mean (`CDevice3DFS`, `CCommandQueueFS`, `CPSOCreatorFS`, `CEffectFilePassFS`)?
   Frame submission? A new PSO cache? Not expanded anywhere in the strings.
7. Are the 7–8 character `cb*` names (`cbShadowH`, `cbModelDH`, `cbTerraiA`) truncations of the full
   names, or distinct short names? §4.2 marks the SSO explanation INFERRED.
8. `cbTerrainNodeShadowCulled` vs 1800's `cbTerrainNode` — same 60-byte b1 block renamed, or a new
   block? The shipped `constants_terrain.fxh` layout is the test.
9. Did `halo::` replace `rdui`/`phoenix` entirely, or do those namespaces still exist in code with
   their log strings compiled out? 117 has 40 `rdui::`/`Phoenix::` strings, 1800 has 5,390.

**Data layer**

10. `maindata/{}{}.rda` (91,524,656) — which two values does the engine substitute, and which
    archives does that produce at runtime? Does it include `maindata/benchmark.rda`?
11. `ifo_checksum.db` — only `[IFO] Failed to find ifo checksum in ifo_checksum.db` and
    `ifo_checksum_debug.txt` name it; which code reads it, and what does `3368597954` cover?
    ([FORMAT-SURVEY.md](ANNO117-34-FORMAT-SURVEY.md) §7 still lists this as UNKNOWN.)
12. Why is `file_h.db` 4× smaller than 1800's while the install is 2× larger? Still open from
    FORMAT-SURVEY §7, and the exe does not answer it.
13. Is `ResidentBufferIndex` still written by 117's writer (it is still a literal at 88,736,312),
    even though 117's shipped records do not emit it?

**Renderer, for doc 06**

14. Are the `.fx`/`.fxm` files parsed by the exported ANTLR3 grammars
    (`ANTLREffectFileLexerNew`/`ParserNew`, `ANTLRMaterialLexerNew`/`ParserNew`) at runtime, or only
    at cook time? If runtime, the shipped grammar is the spec for `.fx`.
15. Does `D3D12SDKPath`/`D3D12SDKVersion` mean the shipped `Bin\Win64\D3D12\` Agility SDK is the one
    the game loads (i.e. the viewer's D3D12 version is not the system's)?

**Identity**

16. `LegalCopyright` says 2023 while the build is 2026-10-15 — is the version resource stale, or is
    the copyright year pinned at project start?
17. The PE stamp (15:17:26 UTC) is 26 minutes after the build string (16:50:52 local) — repack, or
    two different clocks? §5.2 marks the repack explanation INFERRED.
