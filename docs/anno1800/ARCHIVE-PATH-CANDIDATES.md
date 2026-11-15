# Anno 1800 — archive OPEN / DESCRIPTOR-READ candidates (file-only scan)

Game: 1800        Topic: data
Status: current
Last verified: 2026-11-09 (mtime)
Supersedes: -        Superseded by: -

Scope: `C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\Bin\Win64\Anno1800.exe`
(430,808,600 bytes, image base `0x140000000`, entry `0x159a40020`).
Method: read the bytes on disk only. No Binary Ninja, no Ghidra, no debugger, no network.
Executable read-only; the only file written is this document.

Section layout used throughout (PE section table, image base `0x140000000`):

```
.text     RVA 0x00001000  size 0x04ec8000   exec flag set
.xtext    RVA 0x04ec9000  size 0x00f8b400   exec flag NOT set   (strings + vtables live here)
.rdata    RVA 0x05e55000  size 0x0043f600
.sxdata   RVA 0x064d4000  size 0x00000200
.sdata    RVA 0x06808000  size 0x00024800
.text1    RVA 0x0682d000  size 0x131fc600   exec flag set      (protected/obfuscated code)
.data2    RVA 0x19a2a000  size 0x0000e600
.data     RVA 0x19a52000  size 0x00333200
```

## 1. How function starts were established (not guessed)

PE data directory 3 (exception table) = RVA `0x19a52000`, size `0x3330c0` = **279,568 entries × 12 bytes**
of `{Begin RVA, End RVA, UnwindInfo RVA}`. For every VA in this document the covering entry was looked up
and is quoted as `entry#N begin..end`.

Checks made so one cannot mistake something else for a function boundary:

* every quoted VA has **exactly 1** covering entry;
* every covering entry's `UNWIND_INFO` first byte has version = 1 and flags ∈ {0 (no handler), 2 (UHANDLER)};
  **none is 3 (UNW_FLAG_CHAININFO)**, so no quoted `Begin` is a continuation fragment of an earlier function.

Command (inline, exact form used; no file written):

```
python -I -c "
import struct
p=r'C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\Bin\Win64\Anno1800.exe'
blob=open(p,'rb').read()
o=lambda rva: pe.get_offset_from_rva(rva)
n=0x3330c0//12
for i in range(n):
    b,e,u=struct.unpack_from('<III',blob,o(0x19a52000)+i*12)
    if b<=va-0x140000000<e:
        uw=struct.unpack_from('<I',blob,o(u))[0]
        print(i, hex(0x140000000+b), hex(0x140000000+e), 'ver',uw&7,'flags',(uw>>3)&3)
"
```
(`pe` from `pefile`, used only to map RVA→file offset.) It prints exactly one line per VA unless noted.

## 2. Commands used for every number below

```
python -I tools\annore\pe_refs.py "<exe>" 0x1450551a8 0x14504e138 0x145050360 0x14504e0c0 0x144f07c10 0x14504e0d8
python -I tools\annore\pe_vtable.py "<exe>" 0x140076d80 4 8
python -I tools\annore\pe_vtable.py "<exe>" 0x14007e480 4 8
```

String VAs were obtained by scanning the whole file for the ASCII bytes (case-insensitive where asked),
mapping file offset → VA through the section table, and backing up to the preceding `00` to get the string
start. Verified with a second, independent pass that searched for additional reference *forms* the tools do
not decode — non-REX `8D /r` (6-byte `lea`) and `48|4C B8+r imm64` — over **all** sections: **0 extra hits**
for the four archive strings, so the reference tables below are complete for those encodings.

Capstone 5.0.7 (already installed) was used for linear disassembly of individual functions; no other
dependency was installed.

## 3. String references

`pe_refs.py` scans only sections whose PE characteristics mark them executable (`.text`, `.text1` and the
small `.xdata/.edata/.udata/.xtls/.debug$P`). **`.xtext` is not scanned by the tool** — it is flagged
non-executable even though it holds the string blobs and the vtables. A separate sweep of `.xtext`/`.text1`
with the same `REX 8D/8B disp32` decode produced **no additional references** to these strings.

| string (exact bytes in file) | string VA | refs found |
|---|---|---|
| `File corruption detected` | `0x1450551a8` | 2 |
| `Failed to read the file` | **not present** in the file (ASCII or UTF-16) | 0 |
| `Failed to read data` (nearest match) | `0x144f07c10` | 1 |
| `Resource File V2.2` | `0x145050360` | 3 |
| `Can't write to the resource file\n` | `0x14504e138` | 1 |
| `rdsdk::CCryptUtils::SignResourceFile` | `0x14504e0c0` | 1 |
| `ResourceFile` | `0x14504e0d8` | 0 |

Other `(?i)corrupt` strings in the file — `0x144f168c8 'corrupted stream'`, `0x144f459e8
'emulatorcorruptpacket'`, `0x144ff04a0 'the meth_data stack is corrupt'`, `0x145097d08 'The submitted binary
file is corrupted.'`, `0x1452a1fc8 'corrupt'`, `0x1452a2160 'zlib corrupt'`, `0x14549fe68 'Heap corruption'`,
`0x1454acb40 'corrupted'`, `0x158ddd480 'Library dbdata.dll is corrupt!'` — none is archive-path related.
Only `0x1450551a8` is.

### 3.1 Reference table

| target string VA | reference instruction | containing function (`entry#`, range) |
|---|---|---|
| `0x1450551a8` | `lea` @ `0x1400e0d85` | `0x1400e0450..0x1400e0da5` (entry#3059, 0x955) |
| `0x1450551a8` | `lea` @ `0x142046d9d` | `0x142046d20..0x142046db1` (entry#86475, 0x91) |
| `0x14504e138` | `lea` @ `0x14006bbbc` | `0x14006bae0..0x14006bcac` (entry#1408, 0x1cc) |
| `0x14504e0c0` | `lea` @ `0x14006bb93` | `0x14006bae0..0x14006bcac` (entry#1408, 0x1cc) |
| `0x145050360` | `lea` @ `0x140076df8` | `0x140076d80..0x140076e94` (entry#1599, 0x114) — the known header reader |
| `0x145050360` | `lea` @ `0x14007e8fb` | `0x14007e480..0x14007ee8f` (entry#1710, 0xa0f) |
| `0x145050360` | `lea` @ `0x140080124` | `0x14007fd40..0x1400804f5` (entry#1716, 0x7b5) — the known header writer |
| `0x144f07c10` | `lea` @ `0x14464e5c2` | `0x14464e420..0x14464e630` (entry#228779, 0x210) — unrelated subsystem |

`0x140076d80` reads with `lea rdx,[rip+0x4fd9561]`/`call 0x14004e8b0` (`strcmp`-like) against
`[rsp+0x20]` which was filled from `rbx = rcx+0x98` (the 0x318-byte header image) — the magic is not
compared at the `lea` site but through that helper, which is why the string reference sits mid-function.

## 4. Call edges (E8 rel32) — "containing function" is the caller's exception-table entry

Scan: `E8 rel32` over `.text`, `.text1`, `.xtext`; target = `site+5+rel32`; site's function from the
exception table.

| callee | call sites | caller function(s) |
|---|---|---|
| `0x140076d80` **header reader** | 1 — `0x14007e648` | `0x14007e480` only |
| `0x14007e480` | 4 — `0x14007ea7b` (self), `0x14007f6ad`, `0x14007fb5b`, `0x1400e10a6` | `0x14007e480`, `0x14007f5f0`, `0x14007f870`, `0x1400e0db0` |
| `0x140076ea0` **0x20-record read** | 2 — `0x14007e65a`, `0x14007ebee` | `0x14007e480` only |
| `0x140076f80` | 1 — `0x14007e674` | `0x14007e480` only |
| `0x140076620` (vtable `+0x40`) | 1 — `0x14007e5c8` | `0x14007e480` only |
| `0x140076a10` | 1 — `0x1400801d9` | `0x14007fd40` only |
| `0x140076290` (ctor) | 3 — `0x14007e4c1`, `0x14007f8e2`, `0x14007ff01` | `0x14007e480`, `0x14007f870`, `0x14007fd40` |
| `0x14007fd40` **header writer** | 1 — `0x14007f551` | `0x14007f3e0` |
| `0x14006bae0` `SignResourceFile` | 4 — `0x140076429`, `0x14007666b`, `0x14007edf6`, `0x14007fa4f` | `0x140076400`, `0x140076650`, `0x14007e480`, `0x14007f870` |
| `0x1400e0450` `CheckFileIntegrity` | 2 — `0x1400e02d8`, `0x1400e0e99` | `0x1400e01a0`, `0x1400e0db0` |
| `0x142046d20` | 4 | `0x140a69160`, `0x140a69a80`, `0x142047430`, `0x142048500` |
| `0x1400813a0` | 1 — `0x1400e0e65` | `0x1400e0db0` only |
| `0x140080500` | 39 | `0x1400e0db0` (+38 others) |
| `0x14007f3e0` (generic file open) | 137 | e.g. `0x1400813a0`, `0x14007f3e0`→`0x14009c9a0`, `0x1400a7310` |

No `E9 rel32` jmp-thunk to `0x140076d80` exists (scanned, 0 hits). No vtable/table slot holds the reader's
RVA: the RVA `0x40076d80` occurs **once** in the whole file (u32) and **0 times** as a u64.

## 5. The archive stream class (context for the candidates)

`0x140076290` is the constructor: it stores a vtable pointer and zeroes the header image and the record area.

```
0x1400762ab  lea rax,[rip+0x4fda0d6]        ; -> 0x145050388  (vtable, in .xtext)
0x1400762b2  mov qword ptr [rbx], rax       ; this->vtable
0x1400762cf  mov r8d, 0x318
0x1400762da  call 0x1443d8b60               ; memset(tmp,0,0x318)
0x1400762f0..0x14007634c  copies 0x318 bytes to [rbx+0x98]
0x140076360  movups [rbx+0x3c0],xmm0  ; 0x140076367 [rbx+0x3d0]  ; 0x14007636e [rbx+0x3e0]
0x140076383  mov qword ptr [rbx+0x400], rdi ; current position = 0
```

So: `this+0x98` = 0x318-byte file header, `this+0x3c0` = current 0x20-byte record, `this+0x400` = read position.

Vtable `0x145050388` (qwords read from the file; image base 0x140000000 so each entry is stored as
`{u32 rva, u32 1}`):

| slot | target |
|---|---|
| `+0x00` | `0x1400763c0` |
| `+0x08` | `0x140056210` |
| `+0x10` | `0x140074950` |
| `+0x18` | `0x140074c90` — read into `(rdx=dst, r8d=size)`, returns bytes read |
| `+0x20` | `0x140076680` — called as `(this, pos, 0)` before a positioned read |
| `+0x28` | `0x1400766a0` |
| `+0x30` | `0x1400766c0` — returns stream size/end position (compared with positions) |
| `+0x38` | `0x140075c00` |
| `+0x40` | `0x140076620` — predicate, `jmp 0x14684dbd0` |
| `+0x48` | `0x140076650` — calls `0x14006bae0` (`SignResourceFile`) |

Slot `+0x18` is proved by two independent call sites that both pass a destination and a byte count and then
compare the return value with that count: `0x140076d95..0x140076da8` (size `0x318`, compare `0x318`) and
`0x140076ee2..0x140076eeb` (size `0x20`).

## 6. Candidates, ranked by evidence

### 6.1 DESCRIPTOR READ — `0x140076ea0` (entry#1600, `0x140076ea0..0x140076f74`, 0xd4)

Only function in `.text`/`.text1` that performs a 0x20-byte read through the stream's read slot: scanning
both sections for `41 B8 20 00 00 00` (`mov r8d,0x20`, 878 sites) and requiring a `FF 50 18`
(`call [rax+0x18]`) within the following 24 bytes leaves **1** hit — `0x140076ee2`. Other encodings that set
the size in a different register are not covered by that pattern. Full body read from the file:

```
0x140076eb0  mov rax,[rbx]                      ; vtable
0x140076eb6  mov rdi,[rbx+0x400]                ; current position
0x140076ebd  call qword ptr [rax+0x30]          ; stream end
0x140076ec0  cmp rdi, rax / je 0x140076f67      ; exhausted -> return 0
0x140076ecc  xor r8d,r8d
0x140076ecf  mov rdx, rdi
0x140076ed5  call qword ptr [rax+0x20]          ; seek(position)
0x140076edb  lea rdx, [rbx+0x3c0]               ; record buffer
0x140076ee2  mov r8d, 0x20                      ; ---- 0x20-byte record ----
0x140076eeb  call qword ptr [rax+0x18]          ; read(dst, 0x20)
0x140076eee  mov rax,[rbx+0x3d8]                ; next record position = record[+0x18]
0x140076ef5  cmp [rbx+0x400], rax / je 0x140076f57
0x140076efe  mov [rbx+0x400], rax               ; advance
0x140076f1c  mov ecx,[rbx+0x3c4]                ; record[+0x04]
0x140076f26  cmp ecx, 0x989680                  ; bound 10,000,000
0x140076f33  cmp qword ptr [rbx+0x3c8], -1      ; record[+0x08] <= 0xffffffff
0x140076f3c  cmp qword ptr [rbx+0x3d0], -1      ; record[+0x10] <= 0xffffffff
0x140076f45  lea rax,[rbx+0x3c0] / ret          ; returns the record
```

Observed record layout (offsets relative to `this+0x3c0`, total 0x20): `+0x00` (untouched by this
function), `+0x04` u32 compared against `10,000,000`, `+0x08` u64 checked against `0xffffffff`, `+0x10` u64
checked against `0xffffffff`, `+0x18` u64 used as the next record position. Field *meanings* are **not**
established (see §8).

Callers: `0x14007e65a` and `0x14007ebee`, both inside `0x14007e480`. No other caller in the file.

### 6.2 The read entry that sequences header → record — `0x14007e480` (entry#1710, 0xa0f)

Only caller of the header reader `0x140076d80` in the whole file, and the only caller of 6.1.

```
0x14007e4c1  call 0x140076290                  ; construct archive object (ctor, §5)
0x14007e4e1  call 0x140075830                  ; copy stream state
0x14007e5c8  call 0x140076620                  ; vtable+0x40 predicate; test al,al / je fail
0x14007e648  call 0x140076d80                  ; read 0x318-byte header; test rax,rax / je fail
0x14007e65a  call 0x140076ea0                  ; read first 0x20-byte record; result NULL -> 0x14007ec0b
0x14007e674  call 0x140076f80                  ; read directory tables
0x14007e8da  mov r9,[rcx+0x20]                 ; vtable +0x20
0x14007e8e8  call r9                           ; positioned read into [rbp+0x470]
0x14007e8eb  cmp rbx, 0x104                    ; header size 0x104
0x14007e8fb  lea rdx,[0x145050360]             ; "Resource File V2.2"
0x14007e909  call 0x1443f7b00                  ; memcmp/magic compare
0x14007edf6  call 0x14006bae0                  ; reaches the SignResourceFile primitive
```

Same function also contains a second header sequence that compares a 0x104-sized buffer against the magic
(`0x14007e8cb..0x14007e910`), and it calls `SignResourceFile` later at `0x14007edf6`. Whether that is
"build our header, then verify" or "verify an existing header" is **not established** from the bytes; the
function demonstrably reaches both read (`0x140076d80`, `0x140076ea0`) and write/sign
(`0x14006bae0`) primitives, so per project rules it is reported as *direction not established*, not as
"polymorphic". The read branch is the one at `0x14007e5c8..0x14007e674`.

### 6.3 Directory-table read — `0x140076f80` (entry#1601, `0x140076f80..0x14007710c`, 0x18c)

Runs immediately after the first record; positioned calls on the stream: `call [rax+0x28]` @ `0x140076fe7`,
`[rax+0x20]` @ `0x140077016`, `[rax+0x18]` (read) @ `0x140077029` and `0x140077099`; two `0x20` immediates.
Destination buffers: `[rcx+0x3b8]`, `[rbx+0x3f0]`, `[rbx+0x3e0]`, `[rbx+0x410]`. What each buffer holds is
**not established** here (see §8.2).

```
0x140076f94  lea rdi,[rcx+0x3b8]
0x140076fb0  lea rsi,[rbx+0x3f0]
0x140076fe7  call qword ptr [rax+0x28]
0x140077016  call qword ptr [rax+0x20]          ; seek
0x140077029  call qword ptr [rax+0x18]          ; read
0x14007706b  lea rcx,[rbx+0x410]
0x140077086  lea rdi,[rbx+0x3e0]
0x140077099  call qword ptr [rax+0x18]          ; read
0x1400770f2  call 0x140093560
```

### 6.4 "Can this stream be read" predicate — `0x140076620` (no unwind entry; thunk)

```
0x140076620  jmp 0x14684dbd0
```

Target `0x14684dbd0` is `.text1`, entry#270719 (`0x14684dbd0..0x14684dbfb`, 0x2b):

```
0x14684dbd0  push rbx / sub rsp,0x20 / mov rbx,rcx
0x14684dbd9  call 0x1400757a0
0x14684dbde  test al,al / je 0x14684dbf3
0x14684dbe2  test dword ptr [rbx+0x48], 0x10000000
0x14684dbeb  mov al,1 / ret
```

Caveat: this is `.text1`, and per project rules instructions there need independent confirmation before being
treated as authoritative. The `jmp` itself is in `.text` and is exact.

### 6.5 Caller-side open/load sequence — `0x1400e0db0` (entry#3060, 0x521)

```
0x1400e0e65  call 0x1400813a0                  ; mount/prepare stream from path
0x1400e0e99  call 0x1400e0450                  ; rdgc::CGameClient::CheckFileIntegrity
0x1400e0ec0  call 0x1400e01a0  (x3)
0x1400e105c  call 0x140080500                  ; file-level open helper
0x1400e107c  call 0x140080500
0x1400e10a6  call 0x14007e480                  ; -> 6.2
```

No string references inside it (checked with the RIP-relative scan); its only caller is `0x1400e12e0`
(entry#3061, `0x1400e12e0..0x1400e1784`), whose only caller is the entry#3051 function
`0x1400de180..0x1400df2cf` (not followed further).

### 6.6 Mount / directory loader — `0x1400813a0` (entry#1725, 0x769)

Constructs the archive stream (`call 0x140074790` @ `0x1400813d2`), joins path components with `'/'`,
uses vtable `+0x48` and `+0x18`, and calls the generic open helper `0x14007f3e0` @ `0x14008170f`
(137 callers total — not archive-specific by itself). Only caller: `0x1400e0db0`.

### 6.7 Not the archive open path (checked and rejected)

| VA | evidence | why rejected |
|---|---|---|
| `0x1400e0450` (0x955) | refs `File corruption detected` @ `0x1400e0d85`, `5443083368c9be33b50e3fdb3a8fa287` @ `0x1400e0499`, `D:\Projects\Anno7\Source\Components\GameClient\GameClient.cpp` + `rdgc::CGameClient::CheckFileIntegrity` @ `0x1400e0849/0x1400e0862` (and twice more) | it is the **integrity check** that *reports* corruption; it reads no archive header and calls no archive function |
| `0x142046d20` (0x91) | `File corruption detected` @ `0x142046d9d` + `Please use the verify function from your Ubisoft Connect client…` @ `0x142046d91` | client/DRM integrity reporting |
| `0x14006bae0` (0x1cc) | `rdsdk::CCryptUtils::SignResourceFile` @ `0x14006bb93`, `Can't write to the resource file\n` @ `0x14006bbbc`, `…\RDSdk\Collection\CryptUtils.cpp` @ `0x14006bb7a` | writer/signing, not reading |
| `0x14007fd40` (0x7b5) | known header writer; `memset 0x318` + magic @ `0x140080124`; ctor @ `0x14007ff01`, `0x140076a10` @ `0x1400801d9` | write side |
| `0x140076a10` (0x36e) | only caller is `0x14007fd40`; builds a `std::string` then `call 0x140076a10`, which calls `0x14006ba30` (signing area), `0x140080e20`, `0x1400778b0` | reached only from the write path |
| `0x14007f3e0` (137 callers) | `call 0x14007fd40` @ `0x14007f551` | generic file open/save used all over the game |

## 7. Answer, compact

1. **Descriptor read (0x20 records):** `0x140076ea0` — `mov r8d,0x20`, `lea rdx,[rbx+0x3c0]`,
   `call [rax+0x18]`, then bounds `+0x3c4 <= 10,000,000`, `+0x3c8/+0x3d0 <= 0xffffffff`.
2. **Header read (0x318 + magic):** `0x140076d80` (already known, re-confirmed from bytes at
   `0x140076d95..0x140076e09`), and the **only** caller is `0x14007e480`.
3. **Read sequencer (read branch):** `0x14007e480` (`0x14007e5c8` predicate → `0x140076d80` →
   `0x140076ea0` → `0x140076f80`); direction **not established** (§6.2, §8.3).
4. **Best guess for "OPEN" beyond that** (labelled guess, not established): `0x1400e0db0` (check integrity →
   `0x1400813a0` mount → `0x140080500` → `0x14007e480`) or `0x1400813a0` (stream construct + directory).
   Neither contains the header read itself.

## 8. Not established (do not read §6 as completing these)

1. **`Failed to read the file` does not exist in the executable** — 0 occurrences as ASCII and 0 as UTF-16.
   The nearest string is `Failed to read data` @ `0x144f07c10`, referenced once at `0x14464e5c2` inside
   `0x14464e420..0x14464e630`; its neighbouring strings are ARPA / language-model messages
   (`0x144f2f710 'Unexpected end of ARPA file. Failed to read %dth unigram'` etc.), not the `rdsdk`/`rdgc`
   archive strings. Any claim that `Failed to read the file` belongs to the archive reader is unsupported.
2. **The record field meanings.** §6.1 proves offsets, sizes and the two bounds; it does not prove that
   `+0x04` is a count, that `+0x08/+0x10` are offset/length, or what `+0x00` is. No shipped-value comparison
   (e.g. against a real `.rda` header) has been done here.
3. **Which direction `0x14007e480` runs for an `.rda` open.** It contains both the header read and the
   header write + `SignResourceFile` branch; the flag that selects between them was not traced (per AGENTS.md
   this is "reaches both read and write primitives, direction not established", not "polymorphic").
4. **No indirect route to `0x140076d80`.** Its RVA appears once in the file (its own `.pdata` entry) and its
   address never appears as a u64; no `E9` thunk to it exists. Therefore no second path to the header reader
   exists *that is encoded as a direct call or a 32-bit table slot*; a call through a computed pointer is not
   excluded.
5. **`pe_vtable.py` is not a vtable finder here.** For `0x140076d80` it reports
   `slot for 0x140076d80 at .data VA 0x159a56af4  -> 0x140076d80`. That address is inside data directory 3:
   `(0x19a56af4 − 0x19a52000) / 12 = 1599` exactly, and the neighbouring triple is
   `{0x140076a10, 0x140076d7e, 0x14583e0c8}` with `0x14583e108` in the `+0x08` slot — i.e. a
   `RUNTIME_FUNCTION {Begin,End,UnwindInfo}`, not a vtable slot. The same applies to its `0x14007e480`
   output (`0x159a57028`, entry#1710). Tool output must be read as `.pdata`, not as a class slot.
6. **Attribution/names.** All addresses are offsets in this executable. Every RIP-relative string reference
   inside `0x140076ea0`, `0x140076f80`, `0x14007e480`, `0x1400e0db0`, `0x1400e01a0`, `0x14007f5f0`,
   `0x14007f870` was resolved: `0x14007e480` refers to exactly one string (`Resource File V2.2`),
   the others refer to none, so no log/`namespace::Class::Method` string names them. RTTI was **not**
   inspected. The only in-file names used above are quoted verbatim from strings
   (`rdgc::CGameClient::CheckFileIntegrity`, `rdsdk::CCryptUtils::SignResourceFile`).
7. **No runtime verification.** Nothing here was checked against a running game or a read of a real archive's
   bytes; all statements are from the file image on disk.
8. **Coverage limits.** `.text1` (320 MB) was scanned only with the `E8/E9 rel32` and `REX 8D/8B` byte
   patterns, not disassembled wholesale; a call inside `.text1` that is encoded through a register or a
   computed pointer would not appear in §4.
