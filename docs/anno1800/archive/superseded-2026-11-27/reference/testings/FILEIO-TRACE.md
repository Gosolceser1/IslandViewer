# FILEIO-TRACE — the engine's actual file access order

Game: 1800        Topic: reference
Status: current
Last verified: 2026-11-03 (doc)
Supersedes: -        Superseded by: -

Source: `C:\Users\vadim\AppData\Local\Temp\opencode\annore\load_capture.csv`
(31,601,017,757 bytes, 52,228,139 rows, converted once from `load_capture.etl`; not reconverted).
Parser: `tools\annore\parse_fileio.py`. Full machine-readable output:
`%TEMP%\opencode\annore\load_capture.first_touch.txt` — this delivered copy is the **engine-only**
run (`--pid 0x124C`, 12,264 paths, 30 read paths, one line per first touch with creates/reads/bytes).

Date of capture: 2026-11-03. Engine log written by this run:
`Documents\Anno 1800\log\Anno1800_LOGFILE_NZXT-B-650-E_2026-11-03-18-26-08.log`.

---

## 1. Verdict

- The capture contains **one complete engine start**: PID `0x124C`, image `Anno1800.exe`. Its first
  FileIo event is at **+50.027 s** into the trace and it runs to the end of the capture
  (+282 s), so ~232 s of engine life are covered.
- The engine opens **all 39 `.rda` archives at +4.273 … +4.276 s**, i.e. ~2.4 s after the log file
  is created, in **numeric filename order** `data0 … data33`, then `de_de0`, `en_us0`, `fr_fr0`,
  `ru_ru0`, and `benchmark.rda` last at +4.996 s.
- The archives are **re-opened, not held open**: 181 Create events for 39 archives, with
  `data18.rda` opened **95 times** spread over 120 s. Each open gets its own FILE_OBJECT, reads a
  batch, and closes.
- The archives are **not memory-mapped**. Every archive Read is an unaligned buffered read of
  **16,384 B** (`data3.rda` uses 131,072 B); page-aligned archive reads: **0 of 12,461** on
  `data33.rda`.
- `maindata\file.db` is the opposite: **282/282 page-aligned**, 2 MiB units plus **one single
  589,185,296-byte read** (exactly the file size), total **1,178,374,416 B = 2 × file size**.
- The engine also probes **11,000+ loose asset paths** (`data\...\*.dds`, `*.rdm`, `*.fc`) and
  **they return nothing**: 0 reads for `.rdm` (5,206 paths) and `.fc` (2,077 paths), and a single
  4 KiB read for `.dds` that does not match the file on disk (see §6.3). The assets come from the
  archives.
- **Member names inside `.rda` are not in the trace and are not claimed anywhere below.**

---

## 2. Method, and two corrections to the brief

### 2.1 Row shape

Rows are space-padded and unquoted, and the `User Data` column contains unquoted commas, so
`csv.reader` is unusable. The parser streams lines and cuts a `Create` row at the **opening quote of
the path** before comma-splitting; `Read`/`Close` rows contain no quotes and split safely.

### 2.2 Which pointer is the FileObject

The brief said "in `Create` the first 0x-prefixed 16-hex token is the FileObject" and "in `Read` the
second one". Both are off by one field, because the **`Keyword` column is itself a 16-hex token**
(`0x0000000000000000`) and counts as the first one on every row. The real layout, read off full rows:

```
Create (opcode 64) user data
    IrpPtr, FileObject, IssuingThreadId, Options, Attributes, ShareAccess, "path"
Read (opcode 67) user data
    Offset, IrpPtr, FileObject, FileKey, IssuingThreadId, IoSize, Key, Flags
```

Proof by join, not by inspection: over the whole trace, mapping `Create` user-data pointer **#2** to
the path and testing each `Read` pointer against it gives **1,073,531** exact matches for
`read#2 == create#2`, and **0** for any other pairing. A full raw `Create` row:

```
FileIo, Create, ..., 0xFFFFD40728EC80F8, 0xFFFFD4071960A4E0, 25768, 16777316, 128, 3,
  "\Device\HarddiskVolume3\...\maindata\data18.rda"
```

and the reads on that handle carry `0xFFFFD4071960A4E0` in the third user-data field, with a
**varying** IrpPtr in the second (`0x...C9D8`, `0x...5388`, `0x...B0F8` …).

### 2.3 Which field is the transfer size

`Read` has four trailing numbers. The first of them is the **IssuingThreadId** — it equals the
`TID` column (`0x80D4` = 32980 in the sample rows). The transfer size is **`cols[-3]`**, proven
against the filesystem:

| path | Σ `cols[-3]` | file size on disk |
|---|---|---|
| `maindata\file.db` | 1,178,374,416 | 589,185,296 (= exactly 2×) |
| `maindata\data33.rda` | 204,117,979 | 988,121,770 (partial read) |
| `Bin\Win64\Anno1800.exe` | 131,072 in 2 reads | 430,808,600 (header only) |

`cols[-3]` also produces the size histogram that matches real buffered I/O (16,384 B × 12,456), while
`cols[-2]` is a constant per file (395520, then 0) and `cols[-1]` is always `0x00000000`.

### 2.4 Why the join must be keyed by `(PID, FileObject)`

FILE_OBJECT values are kernel addresses and get reused. Joining on the pointer alone attributed
**172,089 reads to a single `.rdm`** that the engine only touched once; keyed by `(PID, FileObject)`
the same path has **0 reads**. The PID is the event-header PID (column 10), which is the process that
issued the I/O.

Two further attribution traps were found and removed, both of which silently move bytes between
paths:

- **Do not invalidate handles on `Close`.** A `Close` row carries an IrpPtr too; popping every
  16-hex token in it removes live FileObjects that collide with that IrpPtr and dropped **27,919**
  reads (a third of the engine's total). A read can only run on a live handle, and a reused address
  always arrives with a new `Create` that overwrites the entry.
- **Register every handle, filter only when reporting.** Filtering Creates to the install dir before
  building the map turned 18,740 genuinely unattributable reads into 37,578 and inflated the loose
  `.dds`/`.rdm` paths with megabytes of somebody else's I/O.

---

## 3. Which process is the engine

The `PID` column of `Process` rows is **not** reliable (it is shifted between the `Start` and `End`
templates — the same `UniqueProcessKey` appears under two different PIDs). The engine is identified
from its own file behaviour instead:

| PID | what it does | verdict |
|---|---|---|
| `0x124C` | creates `Documents\Anno 1800\log\Anno1800_LOGFILE_…2026-11-03-18-26-08.log` at +1.846 s after its first create, then `engine.ini`, then every archive | **the engine** |
| `0x6DA0` | already running when capture started (`DCStart`); enumerates Ubisoft `savegames\…\*.save`, opens `data18.rda` once, exits at +40.5 s | previous engine instance |
| `0x5AB0` | starts at +49.9 s, loads 1,397 `SysWOW64` files and 48 Steam files, gone within ~1 s | short-lived helper/32-bit stub |

Engine totals in this window: **1,542,100 FileIo events**, **16,284 Creates** and **29,912 Reads**
under the install dir, **12,264 distinct paths** first-touched.

Read accounting for `0x124C` (84,422 Read events total):

| bucket | reads |
|---|---|
| joined to a path under the install dir | 29,912 |
| joined to a path outside the install dir (Documents, Windows, savegames) | 35,770 |
| no `Create` in the trace — page-aligned paging I/O (18,246 of 18,740) | 18,740 |

---

## 4. The engine's ordered access

Times are seconds after the engine's first Create (absolute trace time +50.03 s). `creates/reads/bytes`
are for the whole capture, not just the first touch.

### 4.1 First 80 paths (of 12,264), exact order

```
 idx     +s  creates     reads          bytes  path
   1  0.000        1         0              0  <inst>\
   2  0.002       14         0              0  <inst>\Bin\Win64\Anno1800.exe
   3  0.005        1         0              0  <inst>\Bin\Win64\bcrypt.dll
   4  0.005        1         0              0  <inst>\Bin\Win64\d3d11.dll
   5  0.005        4         2        131,072  <inst>\Bin\Win64\d3dcompiler_47.dll
   6  0.006        4         2        131,072  <inst>\Bin\Win64\dbghelp.dll
   7  0.006        2         0              0  <inst>\Bin\Win64\dxgi.dll
   8  0.006        1         0              0  <inst>\Bin\Win64\iphlpapi.dll
   9  0.006        4         2        131,072  <inst>\Bin\Win64\libcef.dll
  10  0.006        1         0              0  <inst>\Bin\Win64\mfreadwrite.dll
  11  0.006        1         0              0  <inst>\Bin\Win64\ncrypt.dll
  12  0.007        5         2        131,072  <inst>\Bin\Win64\python35.dll
  13  0.007        5         2        131,072  <inst>\Bin\Win64\steam_api64.dll
  14  0.007        5         2        131,072  <inst>\Bin\Win64\upc_r2_loader64.dll
  15  0.007        1         0              0  <inst>\Bin\Win64\version.dll
  16  0.008        1         0              0  <inst>\Bin\Win64\winhttp.dll
  17  0.008        1         0              0  <inst>\Bin\Win64\wininet.dll
  18  0.008        1         0              0  <inst>\Bin\Win64\xinput9_1_0.dll
  19  0.009        1         0              0  <inst>\Bin\Win64\WINMM.dll
  20  0.010        1         0              0  <inst>\Bin\Win64\PROPSYS.dll
  21  0.010        1         0              0  <inst>\Bin\Win64\UIAutomationCore.DLL
  22  0.010        1         0              0  <inst>\Bin\Win64\OLEACC.dll
  23  0.010        1         0              0  <inst>\Bin\Win64\Secur32.dll
  24  0.010        1         0              0  <inst>\Bin\Win64\USERENV.dll
  25  0.010        1         0              0  <inst>\Bin\Win64\NETAPI32.dll
  26  0.010        1         0              0  <inst>\Bin\Win64\WTSAPI32.dll
  27  0.011        1         0              0  <inst>\Bin\Win64\HID.DLL
  28  0.011        5         2        131,072  <inst>\Bin\Win64\upc_r2_loader64_o.DLL
  29  0.011        5         2        131,072  <inst>\Bin\Win64\chrome_elf.dll
  30  0.011        1         0              0  <inst>\Bin\Win64\DWrite.dll
  31  0.011        1         0              0  <inst>\Bin\Win64\dwmapi.dll
  32  0.012        1         0              0  <inst>\Bin\Win64\UxTheme.dll
  33  0.012        1         2        131,072  <inst>\Bin\Win64\WINSPOOL.DRV
  34  0.012        1         0              0  <inst>\Bin\Win64\USP10.dll
  35  0.012        1         0              0  <inst>\Bin\Win64\urlmon.dll
  36  0.012        1         0              0  <inst>\Bin\Win64\d3d9.dll
  37  0.012        1         0              0  <inst>\Bin\Win64\dxva2.dll
  38  0.013        1         0              0  <inst>\Bin\Win64\wevtapi.dll
  39  0.013        1         0              0  <inst>\Bin\Win64\CRYPTUI.dll
  40  0.013        1         0              0  <inst>\Bin\Win64\credui.dll
  41  0.013        1         0              0  <inst>\Bin\Win64\dhcpcsvc.DLL
  42  0.013        1         0              0  <inst>\Bin\Win64\ESENT.dll
  43  0.013        1         2        131,072  <inst>\Bin\Win64\SspiCli.dll
  44  0.014        1         0              0  <inst>\Bin\Win64\iertutil.dll
  45  0.014        1         0              0  <inst>\Bin\Win64\srvcli.dll
  46  0.014        1         0              0  <inst>\Bin\Win64\netutils.dll
  47  0.014        1         0              0  <inst>\Bin\Win64\DSROLE.DLL
  48  0.015        1         0              0  <inst>\Bin\Win64\WKSCLI.DLL
  49  0.015        1         0              0  <inst>\Bin\Win64\SAMCLI.DLL
  50  0.024        1         0              0  <inst>\Bin\Win64\UMPDC.dll
  51  0.028        1         0              0  <inst>\Bin\Win64\OLEACCRC.DLL
  52  0.029        1         0              0  <inst>\Bin\Win64\CRYPTBASE.DLL
  53  0.031        1         0              0  <inst>\Bin\Win64\NTASN1.dll
  54  0.036        2         3         12,288  <inst>\Bin\Win64\UplayR2Unlocker.jsonc
  55  0.049        1         0              0  <inst>\steamcompat.inf
  56  0.430        1         0              0  <inst>\dtdata.dll
  57  0.987        1         0              0  <inst>\Bin\Win64\CRYPTSP.dll
  58  0.989        1         0              0  <inst>\Bin\Win64\profapi.dll
  59  0.993        4         2        131,072  <inst>\Bin\Win64\dbdata.dll
  60  1.135        1         0              0  <inst>\Bin\Win64\crash_reporter.cfg
  61  1.139        1         0              0  <inst>\Anno1800.exe
  62  1.140        3         2        131,072  <inst>\Bin\Win64\bink2w64.dll
  63  1.423        1         0              0  <inst>\dbghelp.dll
  64  1.425        1         0              0  <inst>\Bin\Win64\symsrv.dll
  65  1.426        1         0              0  <inst>\Anno1800.pdb\
  66  1.428        6         0              0  <inst>\Anno1800.pdb
  67  1.429        3         0              0  <inst>\exe\Anno1800.pdb
  68  1.430        3         0              0  <inst>\symbols\exe\Anno1800.pdb
  69  1.430        1         0              0  <inst>\Bin\Win64\Anno1800.pdb\
  70  1.430        3         0              0  <inst>\Bin\Win64\Anno1800.pdb
  71  1.430        3         0              0  <inst>\Bin\Win64\exe\Anno1800.pdb
  72  1.430        3         0              0  <inst>\Bin\Win64\symbols\exe\Anno1800.pdb
  73  1.431        1         0              0  <inst>\ntdll.pdb\
  74  1.431        6         2        131,072  <inst>\ntdll.pdb
  75  1.431        3         0              0  <inst>\dll\ntdll.pdb
  76  1.431        3         0              0  <inst>\symbols\dll\ntdll.pdb
  77  1.431        1         0              0  <inst>\Bin\Win64\ntdll.pdb\
  78  1.431        3         0              0  <inst>\Bin\Win64\ntdll.pdb
  79  1.431        3         0              0  <inst>\Bin\Win64\dll\ntdll.pdb
  80  1.431        3         0              0  <inst>\Bin\Win64\symbols\dll\ntdll.pdb
```

`<inst>` = `\Device\HarddiskVolume3\Program Files (x86)\Steam\steamapps\common\Anno 1800`.
The remaining 12,184 paths are in `load_capture.first_touch.txt` in the same format.

### 4.2 The content milestones that matter

| time | event |
|---|---|
| +1.423 s | `dbghelp.dll` + `symsrv.dll` load, then a symbol hunt for `*.pdb` (all probes fail, 0 reads) |
| **+1.873 s** | **`maindata\file.db`** — the global index, opened *before* any archive |
| **+4.273 s** | `data0.rda` … `data33.rda` opened, ~0.1 ms apart |
| +4.276 s | `de_de0.rda`, `en_us0.rda`, `fr_fr0.rda`, `ru_ru0.rda` |
| +4.996 s | `benchmark.rda` (separate, 720 ms later) |
| +6.8 s … +10.8 s | loose shader probes `data\shaders\fx\*.fx`, `data\shaders\cache\` (no reads) |
| +98.6 s | `meta.a7s`, `header.a7s`, `gamesetup.a7s`, `data.a7s` in the install root |

All four language archives are opened even though the game runs one language — consistent with
"register every archive, read members on demand".

---

## 5. The `.rda` archives (question 3)

### 5.1 Open order — numeric filename order, one pass

```
data0 data1 data2 data3 data4 data5 data6 data7 data8 data9 data10 data11 data12 data13 data14
data15 data16 data17 data18 data19 data20 data21 data22 data23 data24 data25 data26 data27 data28
data29 data30 data31 data32 data33  de_de0 en_us0 fr_fr0 ru_ru0      (+ benchmark.rda 720 ms later)
```

First touch is +4.273 s for `data0` and +4.276 s for `ru_ru0` — 39 opens in **3 ms**.

### 5.2 Re-open vs one-create-many-reads

**The engine re-opens archives. It does not keep one handle per archive.**

| archive | creates | reads | bytes read | note |
|---|---:|---:|---:|---|
| `data33.rda` | 4 | 12,461 | 204,117,979 | 2 heavy opens (7,298 and 5,228 reads) |
| `data21.rda` | 12 | 5,637 | 92,173,031 | 10 opens clustered at +93.2 s |
| `data3.rda` | 17 | 751 | 91,878,956 | 128 KiB reads |
| `data27.rda` | 4 | 4,419 | 72,318,916 | |
| `data25.rda` | 3 | 2,081 | 34,065,651 | |
| `data18.rda` | **95** | 1,757 | 23,892,982 | 95 opens over 120 s, ~18 reads each |
| `data29.rda` | 2 | 761 | 12,455,155 | |
| `data24.rda` | 2 | 741 | 12,121,162 | |
| `data22.rda` | 2 | 417 | 6,814,080 | |
| `data19.rda` | 2 | 401 | 6,553,480 | |
| `ru_ru0.rda` | 7 | 159 | 2,597,255 | only language archive actually read |
| `data0.rda` | 1 | 10 | 671,744 | |
| `data5.rda` | 1 | 5 | 327,680 | |
| `de_de0`, `en_us0`, `fr_fr0` | 2 each | 0 | 0 | opened, never read |
| other 22 archives | 1 each | 0 | 0 | opened, never read |

Totals: **39 archives, 181 Create events, 29,600 Reads, 559,988,071 bytes.**

Each re-open allocates a **new FILE_OBJECT** — e.g. `data18.rda` opened with `0xFFFFD4071960A4E0`
(+0.0 s), `0xFFFFD4077E112820` (+27.2 s), `0xFFFFD40768338B10` (+39.1 s, 1,206 reads),
`0xFFFFD4076A1B3450` (+39.2 s), `0xFFFFD4076EC1BE20` (+58.3 s) … 95 distinct handles. So it is
genuinely open → read a batch → close → re-open later, not one long-lived handle.

### 5.3 Memory-mapped or `ReadFile`?

Buffered `ReadFile`, with a 16 KiB buffer:

```
data33.rda   reads 12,461  page-aligned 0/12,461  sizes: 16384B x12456, 16332B, 9364B, 474B ...
data21.rda   reads  5,637  page-aligned 0/5,637   sizes: 16384B x5615
data3.rda    reads    751  page-aligned 0/751     sizes: 131072B x690, 44B x16, 4B x16 ...
data18.rda   reads  1,757  page-aligned 0/1,757   sizes: 16384B x1405, 44B x86, 4B x86 ...
```

Offsets are unaligned and sizes are 16 KiB — that is `ReadFile` through the cache. A mapped section
would produce 4 KiB/64 KiB page-aligned faults, which is exactly what `file.db` and the unattributable
paging I/O look like, and exactly what the archives do **not** look like.

`file.db` for contrast:

```
file.db  reads 282  page-aligned 282/282  sizes: 2097152B x280, 589185296B x1, 1986560B x1
```

one 589,185,296-byte read (= the whole file) plus one pass in 2 MiB units — total exactly
**2 × 589,185,296**. So `file.db` is read through a mapped/large-buffer path, the archives are not.

---

## 6. Read volume

### 6.1 Every install path that was actually read (30 paths, complete)

```
     reads          bytes  creates  path (under <inst>)
       282  1,178,374,416        2  maindata\file.db
    12,461    204,117,979        4  maindata\data33.rda
     5,637     92,173,031       12  maindata\data21.rda
       751     91,878,956       17  maindata\data3.rda
     4,419     72,318,916        4  maindata\data27.rda
     2,081     34,065,651        3  maindata\data25.rda
     1,757     23,892,982       95  maindata\data18.rda
       761     12,455,155        2  maindata\data29.rda
       741     12,121,162        2  maindata\data24.rda
       417      6,814,080        2  maindata\data22.rda
       401      6,553,480        2  maindata\data19.rda
       159      2,597,255        7  maindata\ru_ru0.rda
        10        671,744        1  maindata\data0.rda
         5        327,680        1  maindata\data5.rda
         2        131,072        4  Bin\Win64\d3dcompiler_47.dll
         2        131,072        4  Bin\Win64\dbghelp.dll
         2        131,072        4  Bin\Win64\libcef.dll
         2        131,072        5  Bin\Win64\python35.dll
         2        131,072        5  Bin\Win64\steam_api64.dll
         2        131,072        5  Bin\Win64\upc_r2_loader64.dll
         2        131,072        5  Bin\Win64\upc_r2_loader64_o.DLL
         2        131,072        5  Bin\Win64\chrome_elf.dll
         2        131,072        4  Bin\Win64\dbdata.dll
         2        131,072        3  Bin\Win64\bink2w64.dll
         2        131,072        3  Bin\Win64\dbgcore.DLL
         1         65,536        3  Bin\Win64\VCRUNTIME140.dll
         1         45,056        4  Bin\Win64\amd_ags_x64.dll
         3         12,288        2  Bin\Win64\UplayR2Unlocker.jsonc
         2          4,128        1  maindata\checksum.db        <- suspect, §6.3
         1          4,096        1  data\graphics\effects\water\caustics_1.dds   <- suspect, §6.3
```

Install-dir total: **1,739,935,383 bytes** over **29,912 Read events**. The 64 KiB header reads on the
shipped DLLs are image-section prefetch, not engine work.
A further 35,770 reads (on `0x124C`) land on paths outside the install dir — `Documents\Anno 1800`
savegames and logs, Windows — and are excluded by the filter.

### 6.2 Per-extension summary (install dir, whole capture)

```
 files  creates     reads          bytes  ext
     2        3       284 1,178,378,544  .db        file.db read twice
    39      181    29,600   559,988,071  .rda       all archives
    98      164        24     1,552,384  .dll       shipped DLLs, 64 KiB headers
     1        2         3        12,288  .jsonc     UplayR2Unlocker.jsonc
  3896    3,896         1         4,096  .dds       3,896 probes, 1 suspect 4 KiB read
   215      223         0             0  (none)     directories
     2       15         0             0  .exe
     5       76         0             0  .drv
     1        1         0             0  .inf
     5        5         0             0  .cfg
   604    2,076         0             0  .pdb       symbol hunt, all miss
     1        2         0             0  .fx        shader source probe, miss
  5206    6,203         0             0  .rdm       loose-file probe, all miss
  2077    3,321         0             0  .fc        loose-file probe, all miss
    29       29         0             0  .bnk
     4        4         0             0  .txt
    33       33         0             0  .py
```

The `.dds` / `.rdm` / `.fc` / `.pdb` / `.fx` rows are the important negative result: **the engine
probes a loose-file path mirroring the archive layout for each asset it wants** (5,206 distinct
`.rdm`, 3,896 `.dds`, 2,077 `.fc` paths), and on this install **every one of those opens fails**.
None of those bytes are read from disk; the data comes out of the `.rda` archives.

### 6.3 Two rows that are not trustworthy

`maindata\checksum.db` is **32 bytes on disk** but carries a 4,128-byte read, and
`data\graphics\effects\water\caustics_1.dds` **does not exist** but carries a 4,096-byte read. Both
sizes are page-aligned, i.e. they look like paging I/O, and both are the same failure mode as §7.3:
a section fault whose FILE_OBJECT address coincides with a path that *is* in the handle map. They
are 8,224 bytes of 1.74 GB and are marked suspect rather than used. Every `.rda` and `.db` row above
is internally consistent (unaligned 16 KiB buffered reads for archives; a 589,185,296-byte single
read for `file.db`), so the headline numbers do not depend on them.

---

## 7. What this trace cannot show

1. **Member names inside `.rda`.** `.ctt`, `.tmc`, `.dds`, `.fxo`, `.rdm`, `.fc` inside an archive
   never appear as file paths. A read of `data33.rda` at offset X says nothing about which member
   lives at X. Nothing in this report claims otherwise.
2. **No loose asset data either.** The `.dds`/`.rdm`/`.fc`/`.fxo` paths that *do* appear are probe
   opens that return nothing (0 reads for 5,206 `.rdm`, 2,077 `.fc`, 604 `.pdb`, 1 `.fx`), and the
   paths do not exist on disk today — verified with `Test-Path` against the install root. They are
   not evidence of loose-file loading. The single `.dds` and `checksum.db` exceptions are the
   paging-I/O artefacts of §6.3.
3. **18,740 reads (1,959,704,064 B) have no `Create`** in the trace; 18,246 of them are page-aligned,
   i.e. paging I/O on mapped sections (sizes 64 KiB × 12,047, 4 KiB × 1,562, 128 KiB × 1,272,
   1 MiB × 456). They cannot be attributed to a path from this data.
4. **Cached reads produce no I/O.** If a page was already in the standby/cache list, no Read event
   appears. The byte totals are bytes that reached the volume, not bytes the engine consumed.
5. **The window is one process lifetime** (+50 s … +282 s of a 282 s trace). Anything the previous
   instance (`0x6DA0`) read before capture started is invisible; it shows up only as savegame
   enumeration and one `data18.rda` open at +271 ms.
6. **`file.db` content is opaque.** We see it read twice and nothing about what is inside it; the
   member→offset mapping is not in this trace.

---

## 8. Reproduce

```
cd tools\annore
python parse_fileio.py "%TEMP%\opencode\annore\load_capture.csv" --pid 0x124C --verify
python parse_fileio.py "%TEMP%\opencode\annore\load_capture.csv"            # all processes
```

The parser never loads the file: it streams 52 M rows in ~40 s and writes
`load_capture.first_touch.txt` next to the CSV. Passing an `.etl` converts it with `tracerpt`;
passing the existing `.csv` never reconverts.
