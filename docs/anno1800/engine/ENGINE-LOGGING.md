# Anno 1800 engine logging — `rdsdk::CLogger`, levels, channels, file naming, console

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Read-only reverse engineering of the installed game plus the log files that installation produced.

| Item | Value |
|---|---|
| Executable | `C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\Bin\Win64\Anno1800.exe` |
| Size / image base | 430,808,600 bytes / `0x140000000` |
| Ghidra | 12.2 PUBLIC, project `%TEMP%\opencode\annore\ghproj_anim` (symbol-annotated, 272,536 functions) |
| Corpus greps | `%TEMP%\opencode\annore\corpus\named.c` (5,121 named functions) |
| Real output inspected | `%USERPROFILE%\OneDrive\Documents\Anno 1800\log\Anno1800_LOGFILE_*.log` — 5 sessions, 6,186 lines (the same folder also holds a 3-line `mod-loader.log` written by the mod loader, §9.3) |

Evidence classes used below:

* **A** — disassembly / decompiler at the cited address.
* **B** — bytes read from a file on this machine (the shipped `exe`, or the log files the game wrote).
* **C** — a literal string in the shipped binary (a lead that is *confirmed* when A or B uses it).

Anything not backed by A, B or C is marked **UNKNOWN** or **INFERRED**, and every inferred
statement says why.

---

## 0. Summary — what the engine actually has

There is **one** engine logger that produces the lines a viewer should imitate, and it is small:

```
[18:30:27][18368][   NOTICE] rd3d::COutputWindow::Create: Display 0: 3840 x 2160 resolution
[00:07:23][26568][    ERROR] rdsdk::CLogger::TraceLastError: Failed to open file data/shaders/fx/terrain_tundra.fx failed with error 3: The system cannot find the path specified.
```

`rdsdk::CLogger` lives in `D:\Projects\Anno7\Source\Components\RDSdk\Debugger\Logger.cpp`
(C, `0x14504e338`). Everything else that calls itself a log in this binary is a *different*
subsystem, and mixing them up is the main source of invented log formats:

| System | Where | What it is | Covered |
|---|---|---|---|
| `rdsdk::CLogger` | `Logger.cpp` | the engine log: 8 levels, 64-bit channel mask, one file per run + `OutputDebugStringA` | §1–§8 |
| `rdsdk::EALLog` | `EAL\EALLog.cpp` (`0x14504e080`) | Wwise/EA-monitor adapter that *forwards into* `CLogger` | §5.3 |
| rdnet "Storm" logger | `0x1447a0b60` table, `logmanager` | `file:` / `console:` / `socket:` log *specs*, date- and PID-rotated names | §9.2 |
| spdlog (UBISDK layer) | `0x1450657c0` `trace`/`debug`, `0x145065a40` | vendored spdlog inside `rdps`/`rdnet` | §9.3 |
| `data/console` | `0x142046a60`, `0x1400df2d0` | a **data mount path**, *not* console output | §9.1 |

---

## 1. The line format

### 1.1 The two format strings

A (`0x14006c490`, the only emit function):

| Address | Bytes | Used when |
|---|---|---|
| `0x14504e2c8` | `[{}][{}][{}] {}: {}` (19 chars, length `0x13` at `0x14006c674`) | record has a source line |
| `0x14504e2e0` | `[{}][{}][{}] {}` (15 chars, length `0xf` at `0x14006c961`) | record has **no** source line — `0x14006c593` `CMP dword ptr [RDI+0xb0],0x0` / `0x14006c59a` `JL 0x14006c891` (the 4-field branch) |

Both are brace-style (fmt-library) strings; the engine never uses `printf` syntax for the line
itself. The four/five arguments, in order:

| # | Argument | Source in the emit |
|---|---|---|
| 1 | timestamp | `auStack_88`, filled by `0x14006c585` `CALL 0x1443f4b08` = `strftime(buf, 0x40, "%H:%M:%S", tm)`, with `tm` from `0x14006c553`/`0x14006c566` (`time`/`localtime`) |
| 2 | thread id | `uStack_2d0`, built from `GetCurrentThreadId()` (IAT `0x145e5133c`) by `FUN_14006e2b0` |
| 3 | level label | `(&PTR_s_EMERGENCY_145e64870)[*(int*)(logger+0x98)]` — `0x14006c5c1`, `0x14006c6b1`, `0x14006c8b2`, `0x14006c99d` |
| 4 | source | `*(char**)(logger+0xa0)` — the caller's `module::Class::Method` literal |
| 5 | message | the pre-formatted `std::string` passed as argument 3 |

The emit appends **no newline of its own**. The newline belongs to the message (every engine
message literal ends with `"\n"`, e.g. `"Starting island loading ('{}')\n"` at `0x145201008`).

### 1.2 The format as the shipped game writes it

B — first lines of `Anno1800_LOGFILE_NZXT-B-650-E_2026-11-03-18-30-27.log`:

```
[18:30:27][18368][   NOTICE] rdgc::CGameClient::Run: BuildString: Developer build - for internal use only! ...
[18:30:31][18368][   NOTICE] rd3d::COutputWindow::Create: Display 0: 3840 x 2160 resolution
[18:30:33][18368][   NOTICE] rd3d::CShaderManager::InitDirectories: Effect file root dir: ''
```

```
[HH:MM:SS][<threadId>][<level:9>] <module>::<Class>::<Method>: <message>\n
```

* `HH:MM:SS` — **local** time, no date, no milliseconds (`"%H:%M:%S"`, `0x14504e2b8`). The date
  exists only in the file name (§7). B: the file name's stamp equals the first line's stamp in all
  5 sessions (e.g. `..._2026-11-03-18-30-27.log` → first line `[18:30:27]`).
* `<threadId>` — `GetCurrentThreadId()` in plain decimal, **not** zero-padded and not aligned.
  B: 50 distinct ids in 6,186 lines, e.g. `[18368]`, `[2068]`, `[22052]`.
* `<level:9>` — the severity label, **right-aligned in exactly 9 characters** (§2). The `]` is
  followed by one space.
* `module::Class::Method` — one literal string the call site writes into `logger+0xa0`. The engine
  does not split it; the module prefix is part of the caller's text (§4).
* `<message>` — everything after `": "`, up to and including the message's own newline. Messages may
  contain `: ` themselves (`...::Run: BuildString: Developer build ...`).

B: all 6,186 engine lines match this shape. No line uses the 4-field form
(`[..][..][level] message`), which the binary reserves for records with no source.

### 1.3 Encoding and line endings

* B: no BOM; the files are pure ASCII in every session on this machine (0 bytes ≥ `0x80`).
  The engine writes a narrow `std::string` through `WriteFile`, so bytes go out verbatim —
  **INFERRED**: non-ASCII text would be UTF-8, because the engine converts paths with
  `MultiByteToWideChar(CP_UTF8)` (`0x1400798f6`, `0x1400799df`); no non-ASCII log line was observed
  to prove it.
* B: normal lines end with a single `LF` (`0x0a`), **not** `CRLF` — because the engine adds nothing
  and the message literal ends with `"\n"`. The one exception is `TraceLastError`, which ends
  `CR LF LF` because `FormatMessageA` returns a `"\r\n"`-terminated string that the message format
  then wraps (§8).

---

## 2. Severity levels

### 2.1 The enum and its label table

A — the table at `0x145e64870`, eight pointers, indexed **directly** by the level integer stored at
`logger+0x98` (`0x14006c5c1`, `0x14006c6b1`, `0x14006c8b2`, `0x14006c99d`:
`LEA RDX,[0x145e64870]` + index). Each label is a 9-character, right-aligned string in a 16-byte slot:

| Level | Label (9 chars) | Label bytes | Pointer slot |
|---|---|---|---|
| 0 | `EMERGENCY` | `0x14504e208` | `0x145e64870` |
| 1 | `    ALERT` | `0x14504e218` | `0x145e64878` |
| 2 | ` CRITICAL` | `0x14504e228` | `0x145e64880` |
| 3 | `    ERROR` | `0x14504e238` | `0x145e64888` |
| 4 | `  WARNING` | `0x14504e248` | `0x145e64890` |
| 5 | `   NOTICE` | `0x14504e258` | `0x145e64898` |
| 6 | `     INFO` | `0x14504e268` | `0x145e648a0` |
| 7 | `    DEBUG` | `0x14504e278` | `0x145e648a8` |

There is **no** `TRACE` and no `VERBOSE` in this table (the `trace`/`debug`/`VERBOSE` strings at
`0x1450657c0`, `0x1450945e0`, `0x14549b744` belong to spdlog and to the audio layer — §9.3).

### 2.2 Which levels the engine actually uses

A — every call site sets `*(int*)(logger+0x98)` immediately before calling the emit. In the named
corpus (5,121 functions, 333 emit call sites) only four level numbers ever appear; the counts are
occurrences of `+0x98) = N` and a handful of those are byte/dword stores on *other* objects, so treat
them as indicative:

| Level | Name | Occurrences | Typical owner |
|---|---|---|---|
| 0 | EMERGENCY | 16 | `rdgc::CGameClient::CheckFileIntegrity` (fatal integrity failure) |
| 2 | CRITICAL | 6 | `rdgs::CGUIDVariation::GetFilenames` / `LoadFcFile` |
| 3 | ERROR | 238 | every failure path, `rdsdk::CZipUtils::LogError`, `CLogger::TraceLastError` |
| 5 | NOTICE | 68 | normal operation: `rd3d::CSession::LoadIsland`, `CRenderEngine::BeginFrame`, `CSessionLoaderJob::Execute` |
| 1, 4, 6, 7 | ALERT / WARNING / INFO / DEBUG | **0** | no `+0x98) = 1|4|6|7` anywhere in the corpus |

B — the shipped game's log contains exactly two labels:

| Label | Lines (6,186 total) |
|---|---|
| `   NOTICE` | 3,181 |
| `    ERROR` | 3,005 |

So "NOTICE is the engine's info level, ERROR is its failure level" is both the code's behaviour and
the artifact's. `WARNING`/`INFO`/`DEBUG` exist in the enum and in the label table but no code path
in the corpus emits them.

### 2.3 The level filter

A — `0x14006c50e` `MOV EAX,[RDI+0x94]` / `0x14006c514` `CMP dword ptr [RDI+0x98],EAX` /
`0x14006c51a` `JLE` — a record is dropped when its level number is **greater** than the maximum at
`logger+0x94`.

| Set by | Value | Effect |
|---|---|---|
| constructor `0x14006c010` (`0x14006c17f` `MOV dword ptr [RDI+0x94],0x7`) | 7 (DEBUG) | nothing suppressed before init |
| initialiser `0x1400e20d0` (`0x1400e227a` `MOV dword ptr [RAX+0x94],0x6`) | **6 (INFO)** | DEBUG is filtered for the rest of the run |

That is why the shipped log has no DEBUG line even though the label exists: the ceiling is 6 and the
code never asks for 7 anyway.

**UNKNOWN**: no runtime setter for `logger+0x94` was found. The `setLogLevel` bindings at
`0x14509d5b0` (Python `net.setLogLevel`, `({str}, {int}) -> None`, registered by `0x14161d9b0`) and
`net.setLogLevel("` at `0x145058dc0` belong to the rdnet Storm logger, not to `CLogger`. Scan
performed: all 333 `0x14006c490` call sites and every `0x94) = ` write in `corpus\named.c`; the
267,000 unnamed functions were not scanned for that offset.

---

## 3. Channels (the "category" field)

A — the emit's **second argument** is a pointer to a 64-bit channel bitmask, tested against two
masks on the logger (`0x14006c4cf` `MOVUPS XMM1,[RCX+0x28]`, `0x14006c4e1`–`0x14006c4ec`):

```c
include = *(uint64*)(logger + 0x28);   // ctor: 0x0FFFFFFFFFFFFFFF  (bits 0..55)
exclude = *(uint64*)(logger + 0x30);   // ctor: 0
enabled = (include & *channels) != 0 && (exclude & *channels) == 0;
```

* 56 channels exist: `0x14006c1c6` `MOVUPS xmmword ptr [RDI+0x28],XMM0` copies
  `{0x0FFFFFFFFFFFFFFF, 0, 0}` from the stack literal set up at `0x14006c1b2`.
* The exclude mask is zeroed by the constructor and never written again in the corpus.
* Consequence: in the shipped game **every** channel is on. There is no `-logchannel`-style knob in
  the code paths examined.

Observed channel bits (A — the constant stored just before each emit call):

| Bit | Mask | Owner |
|---|---|---|
| 0 | `0x1` | `rdgc::CGameClient::CheckFileIntegrity` (EMERGENCY) |
| 7 | `0x80` | `rd3d::CSession::LoadIsland` |
| 8 | `0x100` | `rdsdk::CZipUtils::LogError`, `rdsdk::CLogger::TraceLastError` |
| 27 | `0x8000000` | `rdsdk::EalLogOutput` default branch |
| 28 | `0x10000000` | EAL: AK error code `0x41600000` |
| 29 | `0x20000000` | EAL: `0x41800000` |
| 30 | `0x40000000` | EAL: `0x41a00000` |
| 31 | `0x80000000` | EAL: `0x40100000` / `0x42000000` |
| 32 | `0x100000000` | EAL: `0x40c00000` |

The bits are per-subsystem flags, not a documented enum: no string table maps bit → name. **UNKNOWN**
which module owns bits 1–6, 9–26, 33–55.

---

## 4. The source field, and the two fields that are never printed

A — each call site writes four things onto the singleton before calling the emit:

| Offset | Type | Written by the call site | Printed? |
|---|---|---|---|
| `+0x98` | `int` | level (0..7) | yes, as the label |
| `+0xa0` | `const char*` | **the whole `module::Class::Method` literal**, e.g. `"rd3d::CSession::LoadIsland"` | yes |
| `+0xa8` | `const char*` | the absolute source path, e.g. `"D:\Projects\Anno7\Source\Components\RenderEngine\Common\Session\Session.cpp"` | **no** |
| `+0xb0` | `int` | the source line number, e.g. `0x2ae` = 686 | **no** |

Proof for `+0xa8`/`+0xb0` not being printed: the only format string that consumes source information
is `0x14504e2c8` (5 slots: time, thread, level, `+0xa0`, message). `+0xa8` and `+0xb0` are read only
for the `+0xb0 < 0` test that selects the 4-field format. B confirms it: no line in the artifact
contains a `.cpp` path or a `:line` suffix.

B — the engine used 28 distinct sources across 5 sessions; this is the vocabulary a viewer should
stay inside:

```
rd3d::CAmdGpuServices::InitLibrary        rd3d::CSession::LoadIsland
rd3d::CBinkMovie::Suspend                 rd3d::CSession::ProcessResource
rd3d::CBinkMovie::Wakeup                  rd3d::CSessionManager::CreateSession
rd3d::CCommandList12::Create              rd3d::CShaderManager::InitDirectories
rd3d::CDevice3D::Reset                    rd3d::CTexture12::CreateViews
rd3d::CDevice3D12::CreateDevice           rdgc::CGameClient::Run
rd3d::COutputWindow::Create               rdgs::CAccountSettings::InitializeTextAndAudioLanguage
rd3d::CRenderEngine::BeginFrame           rdgs::CMapGenerator::CreateRandomMapInternal
rd3d::CRenderInterface::ProcessSessionCreate          rdgs::CSessionLoaderJob::Execute
rd3d::CRenderInterface::ProcessSessionCreateTerrain   rdgs::CSessionLoaderJob::PublishSession
rd3d::CSession::DoFinalizeLoading                     rdgs::CSessionLoaderJob::StartLoading
rdgs::CTextSourceResolver::BindPythonInterface        rdto::CToolOneDataLoader::FinalizeLoad
rdnet::CConnectionTo::OnFailure                       rdui::CUiCore::SetIsEnabled
rdsdk::CLogger::TraceLastError                        rdui::SendTelemetryMarker
```

---

## 5. Sinks

A — one 32-bit flags word at `logger+0x40` selects the sinks; each bit is tested independently in the
emit, in this order:

| Bit | Mask | Test | Sink | Proof |
|---|---|---|---|---|
| 0 | `0x01` | `0x14006cc66` `TEST AL,0x1` | **file** | `0x14006ccab` `CALL qword ptr [RAX+0x40]` = file->Open(path, 2); `0x14006cd2b` `CALL qword ptr [0x144ec9520]` = `WriteFile(handle, text, len, &written, 0)` |
| 1 | `0x02` | `0x14006cc1a` `TEST AL,0x2` | **debugger** — `OutputDebugStringA(text)` | `0x14006cc34` `CALL qword ptr [0x144ec9490]`; IAT `0x144ec9490` → import-by-name `0x145e513be` = `OutputDebugStringA` |
| 2 | `0x04` | `0x14006cd31` `TEST byte ptr [RDI+0x40],0x4` | *disable* the per-line flush | when clear: `0x14006cd49` `FlushViewOfFile(view,0)` (`0x144ec9510`), `0x14006cd5b` `FlushFileBuffers(handle)` (`0x144ec9538`) |
| 3 | `0x08` | `0x14006cc3d` `TEST AL,0x8` | **stdout** — `vfprintf(stdout, "%s", text)` | `0x14006cc57` `LEA RCX,[0x14504e2f0]` (`"%s"`), `0x14006cc5e` `CALL 0x140073a70`, whose first act is `FUN_1443e9db0(1)` = `__acrt_iob_func(1)` |
| 5 | `0x20` | `0x14006cd61` `TEST byte ptr [RDI+0x40],0x20` | **listener / observer** | `FUN_14006d090(logger, *channels, level, &text)` + `FUN_14007c1c0(*(logger+0x10), …)` |
| 6 | `0x40` | never tested in the emit | **UNKNOWN** | set by default, no reader found |

Default value (A, `0x14006c16c`–`0x14006c17c`: `MOV EAX,0x46` / `MOV EDX,0x66` / `TEST RCX,RCX` /
`CMOVNZ EAX,EDX` / `MOV dword ptr [RDI+0x40],EAX`): `0x46` = `0x40|0x04|0x02`, or `0x66` (adds bit 5)
when the archive manager `DAT_1462bc1b0` is non-null, which it always is in the game. The initialiser
then sets bit 0 (`0x1400e2284` `OR dword ptr [RAX+0x40],0x1`). So in the shipped game the live flags
are `0x47`/`0x67`: **file on, debugger on, listener on, per-line disk flush off, stdout off.**

`WriteFile` is unbuffered at the CRT level, so "flush off" only means "no `FlushFileBuffers`"; the
bytes are in the file immediately (B: the artifact ends at the last second of each session).

### 5.1 The listener and the two ring buffers

* `+0x10` holds the listener object; it is installed by vtable slot 2 (`0x140078520`:
  `if (*param_3 == 0x7fffffff) *(this+0x10) = param_2`). Vtable slot 3 (`0x14006c410`) sets or clears
  bit 5 of `+0x40`, i.e. it enables/disables the listener.
* `FUN_14006d090` appends a 0x40-byte node `{wstring text; int level; uint64 channels}` to a
  `std::list` at `+0xb8`, capped at `0x400` = **1024** nodes (oldest dropped), then calls the
  listener through `FUN_14007c1c0`.
* Two `std::vector<std::wstring>` at `+0xc8` and `+0xe0`, each capped at **1000** entries, collect
  the recent *problems*: level 4 (WARNING) into `+0xc8`, levels 0..3 (EMERGENCY..ERROR) into `+0xe0`.
  These are what an in-game "recent errors" pane would read; they are never written to the file.

### 5.2 Thread safety

A — a `CRITICAL_SECTION` at `+0xf8` (a 0x30-byte allocation initialised with
`InitializeCriticalSection`, IAT `0x145e51656`, inside the constructor `0x14006c010`), taken with
`TryEnterCriticalSection` (`0x145e516a2`) / `EnterCriticalSection` (`0x145e5168a`) and released with
`LeaveCriticalSection` (`0x145e516bc`) around every record. A per-thread recursion counter lives in
TLS at `+0x158c` (`*piVar8 = *piVar8 + 1` / `- 1`). Because level/source/message are written on the
*singleton* before the call, two threads logging concurrently can interleave their
`+0x98`/`+0xa0`/`+0xa8`/`+0xb0` fields; the engine accepts that race.

### 5.3 `EalLogOutput` forwards into the same logger

A — `FUN_14006b020` (`EAL\EALLog.cpp`, `0x14504e080`) maps an `AK::Monitor::ErrorCode` to a channel
bit and calls the same emit with level 3 or 5 and the messages `"[EAL]: {}{}"` / `"{}{}"`
(`0x14504e060`, `0x14504e058`), so Wwise audio diagnostics appear as ordinary `CLogger` lines with
source `EalLogOutput` and file `EALLog.cpp`.

---

## 6. The logger object

A — `rdsdk::CLogger` (`0x14006c010`, 0x100 bytes, vtable `0x14504e700`):

| Offset | Field |
|---|---|
| `+0x00` | vtable `0x14504e700` — 4 slots: `0x14006c2c0` dtor, `0x1400783c0` `return 0`, `0x140078520` set listener, `0x14006c410` enable/disable listener |
| `+0x10` | listener object (see §5.1) |
| `+0x28` / `+0x30` | channel include / exclude masks (§3) |
| `+0x40` | sink flags (§5) |
| `+0x48` | file wrapper (0x98 bytes, ctor `0x140074790`); `+0x4c` bit 1 = "open", `+0x58` = Win32 handle, `+0x80` = mapped view |
| `+0x50` | log **folder** (`std::wstring`) — ctor default `L"Logs"`, replaced by the initialiser (§7) |
| `+0x70` | log **file path** (`std::wstring`) — built by `0x1400797b0` (§7) |
| `+0x90` | "file open gave up" flag |
| `+0x94` | maximum level (§2.3) |
| `+0x98` / `+0xa0` / `+0xa8` / `+0xb0` | current record: level / source / file / line (§4) |
| `+0xb8` | `std::list` of recent records, ≤1024 (§5.1) |
| `+0xc8` / `+0xe0` | `std::vector<std::wstring>` of recent warnings / errors, ≤1000 each |
| `+0xf8` | `CRITICAL_SECTION` |

The singleton pointer is `DAT_1462bc1a8`; it is written by `0x141f76bdf` (inside `FUN_141f769f0`)
and by `0x141f77334` (`FUN_141f77010`), both of which call the constructor. Every log call site
starts with `lVar = DAT_1462bc1a8; if (lVar == 0) return;` — logging before the constructor runs is a
silent no-op.

The vtable region after slot 3 is **data**, not more slots: `0x14504e720` holds
`_guard_check_icall` and `0x14504e728` onwards holds string data (`"Storm"`, `"Phoenix::…"` logger
names — a separate named-logger registry, see §9.4).

---

## 7. File name, folder and rotation

### 7.1 The name, proven three ways

A — `0x1400797b0` builds the path by appending, in this order (`0x140079b8e` … `0x140079f74`):

| # | Appended | Proof |
|---|---|---|
| 1 | the folder string (`logger+0x50`) | `0x140079c0d` `out += folder` |
| 2 | `"/"` if the folder does not already end with `/` or `\` | `0x140079d00` (`0x145050418` = `L"/"`, length 1) |
| 3 | the **executable's file stem** (`Anno1800`) | `0x140079d2e`: `GetModuleFileNameA(NULL, buf, 0x104)` → `MultiByteToWideChar(0xfde9)` → `std::filesystem::path` → `FUN_140088a30` (a `path` member; B shows the appended text is exactly `Anno1800`, i.e. the stem) |
| 4 | `"_"` | `0x140079d3d` (`0x145050420` = `"_"`) |
| 5 | `"LOGFILE"` | `0x140079d72` |
| 6 | `"_"` + **computer name** (`GetComputerNameA`, `0x145e51400`) | `0x140079d9e` then `0x140079ea6` |
| 7 | `"_"` + local time `"%04d-%02d-%02d-%02d-%02d-%02d"` | `0x140079f1e`, `0x140079f34`; format string at `0x14504cbe8`, formatted by `0x140050d00` |
| 8 | `"."` | `0x140079f43` (`0x14504e384` = `"."`) |
| 9 | `"log"` (the config key's default, see §7.2) | `0x140079f74` |

B — the shipped game's files match exactly:

```
%USERPROFILE%\OneDrive\Documents\Anno 1800\log\Anno1800_LOGFILE_NZXT-B-650-E_2026-11-03-18-30-27.log
                                              └ stem ┘└ "_" ┘└ key ┘└ "_" ┘└ machine ┘└ "_" ┘└ yyyy-MM-dd-HH-mm-ss ┘└ .log ┘
```

The stamp is the **logger's init second**: in all 5 sessions the file name's stamp equals the first
line's `[HH:MM:SS]` (B).

C — the fallback when `GetModuleFileNameA` fails is the literal `L"Unknown"` (`0x145050408`, length 7,
appended at `0x140079b8e`).

### 7.2 The folder, and the config key

A — two writers of `logger+0x50`:

1. **Constructor** `0x14006c1a3`: `FUN_14004e610(folder, L"Logs", 4)` → `Logs` (relative to the
   process working directory). This is the *pre-init* default, and it is the only place `"Logs"`
   (C, `0x14504e290`) is used.
2. **Initialiser** `0x1400e20d0` (`0x1400e20f7` and `0x1400e2273` are its two reads of the
   singleton; `0x1400e227a` and `0x1400e2284` are the writes below):
   ```
   folder  = 0x140a71ad0("Anno 1800") + "log" + "/"      // 0x1400e21xx
   path    = 0x1400797b0(folder, "LOGFILE", "log", 1)     // §7.1
   maxLevel = 6                                            // 0x1400e227a, §2.3
   flags  |= 1                                             // 0x1400e2284, file sink on
   ```
   `0x140a71ad0` asks a shell interface (`FUN_1401c73c0() + 0x68`, virtual slot `0x50`) for a
   wchar[260] path, appends `"Anno 1800"` with `std::filesystem::path::operator/`, then `"log"`.
   B: that resolves to `<Documents>\Anno 1800\log` on this machine (the shell "Documents" known
   folder, which is redirected to OneDrive here) — **INFERRED**: the known-folder identity comes from
   the artifact's path, not from a string in the binary.

`"LOGFILE"` (C, `0x14504e2a8`) is a **config key**, and `"log"` (C, `0x14504e2a0`) is its default.
No shipped config file on this install contains the key (B: searched every `*.xml/*.ini/*.txt/*.cfg`
outside `data\`), so in practice the default always wins.

### 7.3 Rotation

* A: none. One file per process start, name stamped to the second. The emit never checks a size, a
  date or a file count; there is no `-%07d.log` retry in the `CLogger` path (that pattern belongs to
  the rdnet logger, §9.2).
* A: the file is opened on the first line that survives filtering, through the file wrapper's virtual
  slot `0x40` with mode `2`; the folder is created first with `FUN_14007a1b0(folder)`
  (`CreateDirectory`-all; it returns early when `FUN_140079700` says the directory exists).
  If the open fails, `+0x90` is set and every later line silently skips the file sink.
* **UNKNOWN**: whether mode `2` truncates or appends. Not observable, because each run writes a new
  uniquely-stamped name; all 5 artifact files are one-run-per-file with no cross-run content.

---

## 8. `rdsdk::CLogger::TraceLastError` — the ERROR line

A — `0x14006d710`, source `Logger.cpp:0x222` (546), level 3, channel `0x100`:

```c
err = GetLastError();                                            // 0x5e51414
FormatMessageA(0x1300, 0, err, 0x400, &msg, …);                  // 0x144ec94b8
sprintf_s(buf, 0x200, "%u: %s", err, msg);                       // 0x14007c410
sprintf_s(text, 0x200, 0x1ff, callerFmt, …);                     // 0x1443e7eb4
message = fmt("{} failed with error {}\n", text, buf);           // 0x14504e2f8 (24 chars)
emit(logger, &channel0x100, message);
```

B — what that looks like in the shipped log:

```
[00:07:23][26568][    ERROR] rdsdk::CLogger::TraceLastError: Failed to open file data/shaders/fx/terrain_tundra.fx failed with error 3: The system cannot find the path specified.
```

Note the shape: `<caller's text> failed with error <code>: <FormatMessageA text>`. Because
`FormatMessageA`'s text already ends with `\r\n` and the format adds `"\n"`, every
`TraceLastError` line is followed by an empty line in the file — B: 15/57/57/59/51 such
`CR LF LF` sequences per file, i.e. exactly this path. 239 of the 3,005 ERROR lines in this install
are `TraceLastError`; the rest are direct `ERROR` calls from the renderer and game code.

---

## 9. What is *not* the engine log

### 9.1 `data/console` is a data mount path

A — `FUN_142046a60` (`0x142046a60`) builds a 23-entry `std::vector<std::wstring>` of content roots
and installs it at `param_1+0x138`:

```
data/dm, data/dlc01 … data/dlc12, data/cdlc04 … data/cdlc09, data/cdlc14,
data/eoy21, data/gamemodes, data/console
```

`FUN_1400df2d0` (`0x1400df2d0`) pushes the same single string `L"data/console"` into a vector and
hands it to `FUN_140738360` (the file system's add-search-path). So `data/console` is the folder that
holds the console *content* (UI/text data) and is unrelated to log output. The lead
"`data/console` = console output" is wrong.

### 9.2 The rdnet "Storm" logger

A — the table returned by `FUN_1447a0b60` (magic-static, `0x145e5b840`) is
`{fnptr, "file:", ".log", "_%4d-%02d-%02d.log", "_%4d-%02d-%02d_%02dh-%02dm-%02ds-%04dms.log",
"-%07d.log", "socket:", "console:"}` (C, `0x144f45874`…`0x144f45868`). It is a **log-spec parser** for
rdnet's own logger, which is why `file:`, `console:` and `socket:` sit next to three date/PID file
patterns:

| Pattern | Meaning (from its shape) |
|---|---|
| `_%4d-%02d-%02d.log` | one file per day |
| `_%4d-%02d-%02d_%02dh-%02dm-%02ds-%04dms.log` | one file per run, millisecond-stamped |
| `-%07d.log` | retry/sequence suffix |

This subsystem also owns `logmanager` (`0x144f45a00`), `Logging` / `StormLoggingSettings`
(`0x145058d60`, `0x145058d78`), `net.setLogLevel("` (`0x145058dc0`) and `EnableDebugLogs`
(`0x1450585b8`). **UNKNOWN**: which of the three patterns is the live one, and where rdnet writes —
not decompiled, because it is not the engine log the viewer imitates.

### 9.3 spdlog inside the UBISDK layer, and `mod-loader.log`

C — `trace` / `debug` (`0x1450657c0`, `0x1450657e0`), `logger with name '` (`0x145065810`) and
`[*** LOG ERROR #%04zu ***] [%s] [%s] {%s}\n` (`0x145065a40`) are spdlog's own strings, inside
`rdps`/`rdnet`. Those layers format `[date] [level] message` with millisecond timestamps.

B — the log folder contains a sixth file, `mod-loader.log` (154 bytes, 3 lines), written by the mod
loader in exactly that foreign format:

```
[2026-11-03 18:30:42.073] [info] Load mods
[2026-11-03 18:30:42.074] [info] No active mods available
[2026-11-03 18:30:42.074] [info] Loading complete
```

Those 3 lines are the *only* lines in the folder that do not match the engine format; all 6,186 lines
of the five `Anno1800_LOGFILE_*.log` files match §1.2 (B: 0 mismatches). `mod-loader.log` is a
separate file, not `CLogger` output, and must not be used as a format reference.

### 9.4 Other names that look like log levels but are not

* `0x14504e728`… `"Storm"`, `"Phoenix::Rendering"`, `"Phoenix::Databinding"`, … — a **named-logger
  registry** (hierarchical logger names), not channels and not levels.
* `0x14504e9c0`/`0x14504eb10` `"Storm::STORM_EAL_ID_GENERAL_LOG_THREAD"`, `"…_ENGINE_LOG"` — EAL
  profiler marker ids.
* `0x14507c128` `"Debug Log"`, `0x14507cb18` `"Enable Logging"`, `0x14507c995` `"Logging Disabled"`,
  `0x14509a610` `"FlushLogBuffer"`, `0x14509a650` `"FlushManagementLog"` — the game's **in-game UI**
  debug log window. Not investigated; listed here only so nobody mistakes it for `CLogger`.

---

## 10. Mapping the viewer's `DebugLog` onto this

`src\IslandEditor.Viewer\Logging\DebugLog.cs` already reproduces the shape
(`[HH:mm:ss][tid][{level,9}] Module::Source: text`), the 9-wide field, `GetCurrentThreadId()` and the
`Anno1800_LOGFILE_<machine>_<stamp>.log` name pattern. The remaining differences are listed below,
most-proven first. Nothing here requires a game value: it is all format, all from §1–§8.

### 10.1 Keep exactly as it is

| Item | Why |
|---|---|
| `[HH:mm:ss]` local time, no date, no ms | §1.2; the date is only in the file name |
| `[{threadId}]` plain decimal from `GetCurrentThreadId()` | §1.2 |
| `[{level,9}]` right-aligned in 9 characters | §2.1 — the labels are literally 9 bytes each |
| `: ` between source and message | §1.1, the format string has `"] {}: {}"` |
| file sink receives every line, before dedupe | §7.3 — the engine writes 2,756 `rd3d::CTexture12::CreateViews` lines with the same message (2,700 of them byte-identical, timestamp included); dedupe is panel-only and must stay out of the file |
| one file per run, `<Product>_LOGFILE_<machine>_<yyyy-MM-dd-HH-mm-ss>.log` | §7.1 — the viewer substitutes its own product name and its own folder, which is correct: it is the viewer's file, not the game's |

### 10.2 Rename / restructure

1. **`LogEntry.Source` should hold the complete `module::Class::Method` string**, exactly as the
   engine's `+0xa0` does, and `ModuleName` should be *derived* by splitting on the first `"::"`
   (§4). Today the code stores `Module` + a bare `Source` and prints `$"{ModuleName}::{Source}"`;
   that produces the same text but cannot represent a source without a module prefix, which the
   engine's field allows.
2. **`LogModule` is complete but should not be part of the printed text** — it is a viewer-side
   filter over the first token of `Source`. The seven values match the artifact's seven namespaces
   (rd3d, rdsdk, rdgs, rdui, rdto, rdgc, rdnet) and nothing else appears in 5 sessions.
3. **Do not print `file`/`line`.** The engine records them at `+0xa8`/`+0xb0` and never prints them
   (§4). If the viewer keeps them for a detail pane, they must not reach the formatted line.
4. **The `Prefixes` attribution table is viewer-side fiction and should say so.** It rewrites, e.g., a
   `terrain …` line into `rd3d::CSession: terrain …`, which claims a class that did not emit it.
   Two honest options: (a) attribute viewer-originated lines to a viewer namespace such as
   `islev::CViewer::<Area>` so no line impersonates an engine class, or (b) keep the engine class
   names **only** where the viewer really is re-implementing that engine function (e.g. island
   loading → `rd3d::CSession::LoadIsland`, which is the real emitter of
   `Starting island loading ('{}')`). Either way the `UnattributedCount` fallback to
   `rd3d::CRenderInterface` must go, because `CRenderInterface` never logged an unattributed line in
   the artifact.

### 10.3 The exact line format to write

```csharp
// level label, 9 chars, right-aligned — the engine's own table (§2.1)
static string LevelLabel(LogLevel l) => l switch {
    LogLevel.Emergency => "EMERGENCY", LogLevel.Alert    => "    ALERT",
    LogLevel.Critical  => " CRITICAL", LogLevel.Error    => "    ERROR",
    LogLevel.Warning   => "  WARNING", LogLevel.Notice   => "   NOTICE",
    LogLevel.Info      => "     INFO", _                  => "    DEBUG",
};

// one line, no trailing newline of its own — the message supplies it (§1.1, §1.3)
string line = $"[{time:HH:mm:ss}][{threadId}][{LevelLabel(level),9}] {source}: {text}";
file.Write(line + "\n");            // NOT WriteLine(): the engine's own lines end with LF
```

Two deliberate deviations from the engine, both fine because they are the *viewer's* file, but they
should be named in the code comment: the viewer writes `"\n"` where the engine relies on the message
(it would otherwise emit `CRLF` from `WriteLine`), and it writes to its own folder.

### 10.4 The console sink

The engine's "console" is **`OutputDebugStringA`** (bit 1 of `+0x40`, on by default), and stdout
(bit 3) is **off** by default (§5). The viewer matches that: every formatted line goes to
`OutputDebugStringA` with its own `"\n"` (`DebugLog.cs:208,421`), and `TeeWriter` keeps the allocated
Win32 console as the viewer's extra convenience — the engine's optional stdout sink is
`printf("%s", line)`, i.e. no prefix and no extra newline, which the console already gets.

### 10.5 Filtering by channel

The engine filters on a 64-bit channel mask (§3), with all 56 bits enabled in the shipped game, and
the channel is a per-call constant, not a module name. The viewer's `ModuleFilter` is a coarser
equivalent; that is acceptable, but it should be documented as viewer-side, and if a channel ever
needs to be *silenced* the engine's mechanism is the `+0x28`/`+0x30` mask pair, not a per-line test.

---

## 11. Reproduction checklist for a viewer line

1. `HH:mm:ss`, local, zero-padded — `strftime("%H:%M:%S")`, `0x14504e2b8`.
2. `GetCurrentThreadId()`, decimal, unpadded.
3. Level label from the 8-entry table `0x145e64870`, right-aligned to 9 (`{0,9}`).
4. `source` = the full `module::Class::Method` literal the emitting code would have written to
   `+0xa0`.
5. `": "` then the message, which carries its own `"\n"`.
6. One file per run:
   `<folder>\<Product>_LOGFILE_<ComputerName>_<yyyy-MM-dd-HH-mm-ss>.log`, folder created first,
   file opened on the first surviving line.
7. Mirror the line to `OutputDebugStringA`; stdout is optional and unprefixed (`printf("%s", line)`).
8. No dedupe, no truncation, no file/line in the text, no severity name outside the table.

## 12. UNKNOWN / not proven

* Which sink bit `0x40` means, and whether anything reads it. (It is set by default; the emit never
  tests it.)
* Which module owns channel bits 1–6, 9–26 and 33–55 (no name table exists for the mask).
* Whether the file is opened truncating or appending (`mode 2`), and therefore what happens on a
  same-second second launch.
* Whether `logger+0x94` (max level) can be changed at runtime; no setter found (§2.3 states the scan).
* The identity of the shell interface behind `FUN_1401c73c0()+0x68` (documents folder); the
  *observed* folder is `<Documents>\Anno 1800\log` (B).
* That `0x140159d10` / `0x1443f4b08` are literally `fmt::format` and `strftime` — **INFERRED** from
  the brace-syntax format strings, the argument shapes and the `"%H:%M:%S"` output; the observed
  lines are what matters and they are B.
* The rdnet Storm logger's live file pattern and destination (§9.2), and the in-game UI log (§9.4) —
  deliberately out of scope.

> **Do not quote `"Logs"` as the shipped log folder.** `0x14504e290` is only the constructor's
> pre-init default; the initialiser `0x1400e20d0` replaces it, and the folder the game really writes
> to is `<Documents>\Anno 1800\log` (B). Likewise `_%4d-%02d-%02d.log` and its two siblings are the
> *rdnet* logger's patterns, not `CLogger`'s.
