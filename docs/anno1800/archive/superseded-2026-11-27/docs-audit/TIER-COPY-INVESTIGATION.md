# Where the active quality tier is copied into `CEngineSettings + 0x90`

Game: Anno 1800. Exe: `C:\Users\vadim\Desktop\anno-editor-trunk\tools\Anno1800.exe` (430,808,600 B,
image base `0x140000000`). Ghidra project: `ghproj_tier` (disposable copy, imported without analysis —
all listings below were produced by `fn_inspect.py`, which recovers and disassembles from a real
function entry inside one transient transaction).

Date: 2026-11-13. Method: call-graph + instruction-level confirmation; every claim carries an
address and the instruction that proves it. Labels are CONFIRMED / INFERRED / NOT FOUND only.

---

## 0. Answer

The copy is `0x14f8db090` (a `.pdata` function, `0x105` bytes), reached through the one-byte-`JMP`
thunk `0x141c35b60`:

```
14f8db099  4C 63 51 78              MOVSXD R10,dword ptr [RCX + 0x78]     ; tier index
14f8db09d  4C 8D 89 90 00 00 00     LEA R9,[RCX + 0x90]                   ; DESTINATION
14f8db0a4  4C 8B 81 98 01 00 00     MOV R8,qword ptr [RCX + 0x198]        ; array begin
14f8db0b2  48 8B 89 A0 01 00 00     MOV RCX,qword ptr [RCX + 0x1a0]       ; array end
14f8db0d2  4C 29 C1                 SUB RCX,R8                            ; byte length
14f8db0df  48 F7 E9                 IMUL RCX                              ; * magic (see §1)
14f8db0fc  48 C1 FA 04              SAR RDX,0x4                           ; /0x58  (68-bit shift)
14f8db120  49 39 D2                 CMP R10,RDX                           ; tier >= count ?
14f8db123  73 46                    JNC 0x14f8db16b                       ; yes -> copy nothing
14f8db125  49 6B C2 58              IMUL RAX,R10,0x58                      ; tier * 0x58
14f8db129  42 0F 10 04 00           MOVUPS XMM0,[RAX + R8]                 ; source record
14f8db12E  41 0F 11 01              MOVUPS [R9],XMM0                       ; -> +0x90
      ... five 16-byte blocks (+0x10,+0x20,+0x30,+0x40) ...
14f8db15E  F2 42 0F 10 4C 00 50     MOVSD XMM1,[RAX + R8 + 0x50]
14f8db165  F2 41 0F 11 49 50        MOVSD [R9 + 0x50],XMM1                 ; -> +0xe0
```

So `+0x90` is **not an independent tier**: it is a `0x58`-byte snapshot of element `[+0x78]` of the
`<QualityLevelN>` array at `+0x198`, refreshed on every settings apply. It is copied
`+0x90 … +0xe7` (record 0x00..0x57).

The function has exactly three call sites (`0x141c3599a`, `0x141c351f7`, `0x141c3502c`); the last
one, in the constructor, is a **no-op** (the tier index is `0x7fffffff` there), so the value seen at
run time comes from the other two. §4 gives the verified caller graph up to
`CRenderEngine_Create` / `ProcessRenderMessage`.

---

## 1. The copy function — `0x14f8db090` — CONFIRMED

Function boundary, from `python -I tools\annore\pe_unwind.py …\Anno1800.exe 0x14f8db090`:

```
.pdata  begin=0xf8db090  end=0xf8db195  size=0x105  unwind=0x19a2d050
        unwind version=1 flags=0x0 prolog=0x9 codes=2
```

`0x14f8db195` is the byte after the `RET`, and the decoded prologue (`40 53` / `48 81 EC 80 00 00 00`
= 9 bytes) matches `prolog=0x9`. The extent is confirmed by flow, not by `.pdata` alone.
There is no `CALL` inside it and no other function entry between `0x14f8db090` and `0x14f8db195`.

### 1.1 Full body as decoded from the entry (`fn_inspect --entry`)

```
14f8db090  40 53                     PUSH RBX
14f8db092  48 81 EC 80 00 00 00      SUB RSP,0x80
14f8db099  4C 63 51 78               MOVSXD R10,dword [RCX+0x78]      ; tier index (signed)
14f8db09d  4C 8D 89 90 00 00 00      LEA R9,[RCX+0x90]                ; dst = &record
14f8db0a4  4C 8B 81 98 01 00 00      MOV R8,[RCX+0x198]               ; vector begin
14f8db0ab  48 89 CB                  MOV RBX,RCX                      ; RBX = settings
14f8db0ae  41 0F 10 01               MOVUPS XMM0,[R9]                 ; snapshot of the OLD record
14f8db0b2  48 8B 89 A0 01 00 00      MOV RCX,[RCX+0x1a0]              ; vector end
14f8db0b9  48 8B 05 60 EE DC 02      MOV RAX,[0x1526a9f20]            ; 0x4cfb294dcb0949cf
14f8db0c0  48 BA 6C C2 27 71 A5 8B 70 62   MOV RDX,0x62708ba57127c26c
14f8db0ca  48 31 D0                  XOR RAX,RDX                      ; = 0x2e8ba2e8ba2e8ba3
14f8db0cd  41 0F 10 49 10            MOVUPS XMM1,[R9+0x10]
14f8db0d2  4C 29 C1                  SUB RCX,R8
14f8db0d5  0F 29 44 24 20            MOVAPS [RSP+0x20],XMM0           ; save old +0x00..+0x0f
14f8db0da  41 0F 10 41 20            MOVUPS XMM0,[R9+0x20]
14f8db0df  48 F7 E9                  IMUL RCX                         ; RDX:RAX = magic * length
14f8db0e2  0F 29 4C 24 30            MOVAPS [RSP+0x30],XMM1
14f8db0e7  41 0F 10 49 30            MOVUPS XMM1,[R9+0x30]
14f8db0ec  0F 29 44 24 40            MOVAPS [RSP+0x40],XMM0
14f8db0f1  41 0F 10 41 40            MOVUPS XMM0,[R9+0x40]
14f8db0f6  23 0D 90 FD 3D 09         AND ECX,dword [0x158cbae8c]      ; dead (RCX never read again)
14f8db0fc  48 C1 FA 04               SAR RDX,0x4
14f8db100  48 89 D0                  MOV RAX,RDX
14f8db103  0F 29 4C 24 50            MOVAPS [RSP+0x50],XMM1
14f8db108  F2 41 0F 10 49 50         MOVSD XMM1,[R9+0x50]
14f8db10e  48 C1 E8 3F               SHR RAX,0x3f                     ; sign fixup
14f8db112  48 01 C2                  ADD RDX,RAX                      ; count = len/0x58, toward zero
14f8db115  0F 29 44 24 60            MOVAPS [RSP+0x60],XMM0
14f8db11a  F2 0F 11 4C 24 70         MOVSD [RSP+0x70],XMM1            ; old +0x50..+0x57 saved
14f8db120  49 39 D2                  CMP R10,RDX                      ; unsigned compare
14f8db123  73 46                     JNC 0x14f8db16b                  ; tier >= count -> skip
14f8db125  49 6B C2 58               IMUL RAX,R10,0x58
14f8db129  42 0F 10 04 00            MOVUPS XMM0,[RAX+R8]
14f8db12e  41 0F 11 01               MOVUPS [R9],XMM0
14f8db132  42 0F 10 4C 00 10         MOVUPS XMM1,[RAX+R8+0x10]
14f8db138  41 0F 11 49 10            MOVUPS [R9+0x10],XMM1
14f8db13d  42 0F 10 44 00 20         MOVUPS XMM0,[RAX+R8+0x20]
14f8db143  41 0F 11 41 20            MOVUPS [R9+0x20],XMM0
14f8db148  42 0F 10 4C 00 30         MOVUPS XMM1,[RAX+R8+0x30]
14f8db14e  41 0F 11 49 30            MOVUPS [R9+0x30],XMM1
14f8db153  42 0F 10 44 00 40         MOVUPS XMM0,[RAX+R8+0x40]
14f8db159  41 0F 11 41 40            MOVUPS [R9+0x40],XMM0
14f8db15e  F2 42 0F 10 4C 00 50      MOVSD XMM1,[RAX+R8+0x50]
14f8db165  F2 41 0F 11 49 50         MOVSD [R9+0x50],XMM1
14f8db16b  41 B8 58 00 00 00         MOV R8D,0x58
14f8db171  48 8D 54 24 20            LEA RDX,[RSP+0x20]               ; old record
14f8db176  4C 89 C9                  MOV RCX,R9                      ; new record
14f8db179  E8 82 DB AF F4            CALL 0x1443d8d00                ; memcmp(new, old, 0x58)
14f8db17e  85 C0                     TEST EAX,EAX
14f8db180  74 0A                     JZ 0x14f8db18c
14f8db182  81 8B B0 01 00 00 00 20 00 00   OR dword [RBX+0x1b0],0x2000  ; "record changed"
14f8db18c  48 81 C4 80 00 00 00      ADD RSP,0x80
14f8db193  5B                        POP RBX
14f8db194  C3                        RET
```

Contract: `RCX` = the `CEngineSettings` object; at all three call sites `RCX` holds the singleton
`*(0x1462bc5e8)` (§2). No stack arguments are read: `RCX` is the only parameter.

### 1.2 Element size — CONFIRMED

`0x14f8db125 IMUL RAX,R10,0x58` and the divisor is the `0x58` magic:

* `0x1526a9f20` holds `0x4cfb294dcb0949cf` (read with `ghidra.ps1 hex 1526a9f20 32`:
  bytes `cf 49 09 cb 4d 29 fb 4c`).
* `0x4cfb294dcb0949cf XOR 0x62708ba57127c26c = 0x2e8ba2e8ba2e8ba3`
  = `3353953467947191203` = `ceil(2^68 / 88)` (88 = 0x58). Computed, not eyeballed.
* `SAR RDX,0x4` after a 64×64→128 `IMUL` puts the binary point at 68 bits, and `SHR RAX,0x3f` /
  `ADD RDX,RAX` adds 1 for negative lengths (round toward zero). `count = (end − begin) / 0x58`.
* The same constant appears twice more in this subsystem: `0x141c34fb6 MOV RBX,0x2e8ba2e8ba2e8ba3`
  (constructor vector sizing) and `0x141c3534d` (the tier parser, inherited from the parent's
  trace). Three independent uses of the same stride agree.

`0x14f8db0f6 AND ECX,dword [0x158cbae8c]` is **dead**: `RCX` is not read again before it is
overwritten at `0x14f8db176 MOV RCX,R9`. It does not affect the count (CONFIRMED by reading the
remaining body; it is obfuscation noise of the same kind as the XOR-masked constant).

### 1.3 What is written — CONFIRMED

`LEA R9,[RCX+0x90]` + five `MOVUPS [R9+{0,0x10,0x20,0x30,0x40}]` (0x50 bytes) + `MOVSD [R9+0x50]`
(8 bytes) = **`+0x90 … +0xe7`**, i.e. the whole `0x58`-byte record. Nothing else in the function
writes: the only other store is `OR dword [RBX+0x1b0],0x2000`.

The record's field map is `ENGINE-GRAPHICS-SETTINGS.md` §3 (`FUN_141c72190` element names):
record `+0x00` `ViewDistance`, `+0x08` `ObjectViewDistance`, `+0x10` `ClusterStartDistance`,
`+0x18` `ClusterViewDistance`, `+0x20` `TerrainCacheSizeFactor`, `+0x24` `DClusterCacheSizeFactor`,
`+0x28` `MinimumObjectSizeInPixels`, `+0x2c` `PropFadeDistanceMultiplier`, `+0x30…+0x40`
`LODDistances` — in `CEngineSettings` coordinates those are `+0x90 … +0xd0`, and the live
`+0xbc = 20` / `+0xc0..+0xd0 = 30/60/100/200/1000` values sit inside the copied range.
(Field map: **ADOPTED** from that document; the byte range of the copy is what this session proves.)

### 1.4 The comparison — CONFIRMED

`0x1443d8d00` is `memcmp`: `.pdata 0x43d8d00..0x43d8dc7`; the tail compares qwords and returns
−1/0/1 through `SBB EAX,EAX / SBB EAX,-0x1` (`0x1443d8dc1`/`0x1443d8dc6`). It is called with
`RCX` = the record **after** the copy, `RDX` = the pre-copy snapshot on the stack, `R8D = 0x58`.
On "different" the function sets bit `0x2000` of `CEngineSettings+0x1b0` (the change-flag dword).
The consumer of `0x2000` is **not traced here** (NOT FOUND in this session's scans).

---

## 2. The three call sites of the thunk `0x141c35b60` — CONFIRMED

`ghidra.ps1 refs 141c35b60` reports exactly three `call rel32` references and nothing else:

```
0x141c3502c  call rel32   (CEngineSettingsCtor)
0x141c351f7  call rel32   (FUN_141c35170)
0x141c3599a  call rel32   (CGraphicsSettings_ApplyAndClamp)
```

The thunk itself is not a `.pdata` entry (no `RUNTIME_FUNCTION` covers RVA `0x1c35b60`) — it is a
bare `E9`:

```
0x141c35b60  E9 2B 55 CA 0D   JMP 0x14f8db090      ; full body is this one jump
```

(decoded from the entry in `fn_inspect`; bytes read from the image; `0x141c35b65 + 0x0dca552b =
0x14f8db090`).

### 2.1 `0x141c3599a` — the runtime apply path (this is the one that runs on a settings change)

`CGraphicsSettings_ApplyAndClamp`, entry `0x141c35770` (`.pdata begin`, prolog `0xf`, matches
`MOV [RSP+0x18],RSI / PUSH RDI / SUB RSP,0x20` at `0x141c35770`), ends `RET` at `0x141c35a74`.
`.pdata` splits the body into three chained entries (`0x1c35770`, `0x1c357ca`, `0x1c358fb`, the
last two carrying `handler=0x1c35770`); flow is continuous across those boundaries — one prologue,
one epilogue — so this is one function whose recorded extents are split by its `__try` regions, not
three functions.

```
141c3577f  48 8B 1D 62 6E 68 04   MOV RBX,[0x1462bc5e8]      ; RBX = CEngineSettings singleton
   ... clamps 13 option ints ([RDI+0xc]..[RDI+0x3c]) and copies them into +0x4c..+0x7c ...
141c35982  8B 47 38               MOV EAX,[RDI+0x38]         ; ViewDistance option slot
141c35985  89 4B 70               MOV [RBX+0x70],ECX         ; VSYNC
141c35988  48 8B CB               MOV RCX,RBX                ; arg = settings
141c3598b  44 89 4B 74            MOV [RBX+0x74],R9D
141c3598f  89 43 78               MOV [RBX+0x78],EAX         ; <-- tier index lands here
141c35992  89 53 7C               MOV [RBX+0x7c],EDX         ; FSR slot (prior doc §9)
141c35995  E8 E6 00 00 00         CALL 0x141c35a80           ; helper 1
141c3599a  E8 C1 01 00 00         CALL 0x141c35b60           ; helper 2 = THE COPY
141c3599f  48 8B CB               MOV RCX,RBX
141c359a2                             CALL 0x141c35c60           ; Lighting
      ... 0x141c35dc0, 0x141c35eb0, 0x141c35ff0 ...
```

`0x141c3598f` writes `+0x78` immediately before the call, so the copy reads the index the applier
just clamped. The clamp is at `0x141c358dc` (`CMP dword [RDI+0x38],EDX` with `EDX=4` from
`0x141c35835`, `CMOVLE`, `MOV [RDI+0x38],EDX`), i.e. `ViewDistance ≤ 4` while the array holds 5
records — **on this path the `JNC` never fires and the copy always executes.** (CONFIRMED: the
series `CMP/CMOVLE/MOV` at `0x141c358dc`–`0x141c358e3` and the vector size 5 from §2.2.)

The six helpers and their targets (`JMP` thunks, read from the entry):

| thunk | body | option slot it reads |
|---|---|---|
| `0x141c35a80` | `0x14f8da980` | — |
| `0x141c35b60` | `0x14f8db090` | `+0x78` (ViewDistance) |
| `0x141c35c60` | `0x14f8db900` | — |
| `0x141c35dc0` | `0x14f8dc270` | — |
| `0x141c35eb0` | `0x14f8dcd00` | — |
| `0x141c35ff0` | `0x14f8dd560` | — |

### 2.2 `0x141c3502c` — `CEngineSettingsCtor` — runs, but copies nothing

Entry `0x141c34cd0` (Ghidra name from the engine's own log string), `RET` at `0x141c35108`.

```
141c34ce1  48 8B F9               MOV RDI,RCX                      ; RDI = this
141c34dbe  C7 47 78 FF FF FF 7F   MOV dword [RDI+0x78],0x7fffffff  ; tier index = INT_MAX
141c34deb  48 8D 8F 90 00 00 00   LEA RCX,[RDI+0x90]
141c34df2  E8 F9 D2 03 00         CALL 0x141c720f0                 ; record DEFAULTS (parent's trace)
141c34f35  41 B8 05 00 00 00      MOV R8D,0x5                      ; resize the vector to 5
141c34f90  4C 8D 8F 98 01 00 00   LEA R9,[RDI+0x198]
141c34f97  49 89 29               MOV [R9],RBP                     ; begin = 0
141c34f9a  49 89 69 08            MOV [R9+0x8],RBP                 ; end   = 0
141c34f9e  49 89 69 10            MOV [R9+0x10],RBP                ; cap   = 0
141c34fa2  48 89 3D 3F 76 68 04   MOV [0x1462bc5e8],RDI            ; publish the singleton
141c34fb6  48 BB A3 8B 2E BA E8 A2 8B 2E   MOV RBX,0x2e8ba2e8ba2e8ba3  ; the /0x58 magic
      ... size/capacity arithmetic, then 0x141cfd7d0 (insert) / 0x141cf6390 (reallocate) ...
141c35024  48 8B CF               MOV RCX,RDI
141c35027  E8 54 0A 00 00         CALL 0x141c35a80
141c3502c  E8 2F 0B 00 00         CALL 0x141c35b60                 ; the copy — no-op here
```

Why it copies nothing (CONFIRMED, all three facts on instructions):

* `+0x78` is `0x7fffffff` at `0x141c34dbe`, and **no store to `[RDI+0x78]` occurs anywhere between
  it and the call** (the only nearby store is the qword `MOV [RDI+0x7c],0x7fffffff` at
  `0x141c34dc5`, which covers `+0x7c…+0x83`).
* The vector is resized to 5 elements (`R8D=5` at `0x141c34f35`, size 0 ≤ 5 at `0x141c34fd7` →
  insert path), so `count = 5`.
* `0x14f8db120 CMP R10,RDX` = `0x7fffffff` vs `5`, unsigned `JNC` taken → the copy block is skipped.
  `memcmp` then runs and may set `0x2000`, which the ctor clears anyway at
  `0x141c350ec MOV dword [RDI+0x1b0],EBP`.

Consequence: after construction `+0x90` still holds the `FUN_141c720f0` defaults (parent's facts:
`+0xbc = 0.01f`, `+0xc0…+0xd0 = 20/60/140/200/400`) — not the shipped values. The shipped values
arrive through §2.3/§2.1.

### 2.3 `0x141c351f7` — `FUN_141c35170` (settings re-read at engine create)

Entry `0x141c35170`, `RET` at `0x141c352de`.

```
141c3517d  48 8B 3D 64 74 68 04   MOV RDI,[0x1462bc5e8]      ; RDI = settings (not a parameter)
      ... two std::string (0x14004e7f0), 0x14007ae70 ...
141c351e1  E8 AA 32 34 00         CALL 0x141f78490           ; RCX=[0x1462da2d8], R8=settings
141c351e6  48 85 C0               TEST RAX,RAX
141c351e9  0F 84 D0 00 00 00      JZ 0x141c352bf             ; nothing found -> return 0
141c351ef  48 8B CF               MOV RCX,RDI
141c351f2  E8 89 08 00 00         CALL 0x141c35a80
141c351f7  E8 64 09 00 00         CALL 0x141c35b60           ; the copy
      ... then the same inline Texture/PostEffects derivation as the applier ...
```

Callers of `0x141c35170` (exact rel32): `0x141c3f858` in `CRenderEngine_Create`, `0x141c43ac2` in
`FUN_141c43a10`.

---

## 3. Where the array at `+0x198` gets its content (context, inherited)

Not re-derived here; taken from the parent session's proven facts and the existing documents:

* `0x141c352e0` walks up to 5 tiers at `[R13+0x198]`, stride `0x58` (`0x141c3534d MOV RAX,
  0x2e8ba2e8ba2e8ba3`, `0x141c354b8 ADD R14,0x58`) and calls `FUN_141c72190` with `RCX = &tiers[i]`
  (`0x141c35413`), writing the array in place. **ADOPTED** (cited, not re-checked).
* `0x141c352e0` has exactly one reference outside `.pdata`: `0x141c35651 call rel32`, inside
  `FUN_141c35560`. **CONFIRMED** (`ghidra.ps1 refs 141c352e0` → 1 code ref + 1 `.pdata` hit).
* `FUN_141c35560` is reached through the settings vtable: `refs 141c35560` → `0x1451f1998`
  "qword pointer + qword slot in .xtext". The vtable installed by the ctor is
  `0x1451f1968` (`0x141c34d60 LEA RAX,[0x1451f1968]; MOV [RDI],RAX`), so that slot is
  `vtable+0x30`. `FUN_141c356d0` calls it: `0x141c3572e CALL qword ptr [RAX+0x30]`. **CONFIRMED.**
  Its body (`0x141c35560..0x141c356cc RET`) is `MOV RDI,RCX` (`0x141c3557a`), a document cursor
  (`0x14008f460`, `0x140090500`), then `0x141c3564e MOV RCX,RDI` / `0x141c35651 CALL 0x141c352e0` —
  i.e. it hands **the settings object** to the tier parser. It writes neither `+0x90` nor `+0x198`
  itself: the only `0x90` displacements in it are stack slots (`0x141c35617 MOV RCX,[RBP+0x90]`,
  `0x141c35627 MOV [RBP-0x20],RAX`), a false positive for any offset-only scan. **CONFIRMED.**
* That is also the reason the earlier exclusion pass found nothing: the vtable method
  `FUN_141c356d0` does not write `+0x90`; it *calls* a path that does (§4).

---

## 4. Verified caller graph — CONFIRMED at every arrow

```
CRenderEngine_Create  0x141c3f9f7  E8 04 2C 00 00
                      0x141c3fa0b  E8 F0 2B 00 00
FUN_1400e8640         0x1400e87ae  E8 4D 9E B5 01
FUN_141c356d0         0x141c35749  E8 B2 CE 00 00   (CEngineSettings setter; this->vtable[0x30]
                                   at 0x141c3572e loads the document into the +0x198 array first)
ProcessRenderMessage  0x141c46521  E8 DA C0 FF FF
        |  (all five are `call rel32` to 0x141c42600 — verified, see §6)
        v
FUN_141c42600   0x141c4260a..0x141c4263b  copies 0x40 bytes of the option set from RDX
        | 0x141c4263f  E8 2C 31 FF FF        CALL 0x141c35770
        v
CGraphicsSettings_ApplyAndClamp 0x141c35770
        | 0x141c3599a  E8 C1 01 00 00        CALL 0x141c35b60
        v
thunk 0x141c35b60  E9 2B 55 CA 0D -> 0x14f8db090
        |  writes the 0x58-byte record into CEngineSettings+0x90
        v
   OR dword [settings+0x1b0],0x2000   (record changed)
```

`0x141c42600` has exactly one caller-side edge to the applier and its own body is a pure
pass-through: `MOVUPS XMM0,[RDX] … MOVAPS [RAX-0x38],XMM1` (0x40 bytes onto the stack) then
`0x141c4263f CALL 0x141c35770`; afterwards it tests `+0x1b0` bit `0x80` (`0x141c4264d`),
calls render-engine slot `[RAX+0xd8]` (`0x141c42663`), tests bit `0x400` (`0x141c42670`) and calls
slot `[RAX+0xe0]` (`0x141c4268c`) — that is how the AA/VSYNC change reaches the device.

**`CGraphicsSettings_ApplyAndClamp` has exactly one direct caller**: `0x141c4263f`
(`ghidra.ps1 refs 141c35770` → one `call rel32`, plus two `.pdata`/unwind data hits at
`0x145affac0`/`0x145affad0` that are `handler` fields, not calls).

---

## 5. Cross-checks

| cross-check | result |
|---|---|
| Live session (parent, read-only) shows `+0xbc = 20`, `+0xc0..+0xd0 = 30/60/100/200/1000` | Both are inside the copied range; constructor defaults for the same slots are `0.01` and `20/60/140/200/400`. Three of the five ladder entries differ, so the record was overwritten after construction — the copy is the only such writer found (§7). **INFERRED** (no new live read: no `Anno1800.exe` process was running while this document was written). |
| Stride `0x58` | `0x14f8db125 IMUL RAX,R10,0x58`; magic at `0x1526a9f20^0x62708ba57127c26c`; also `0x141c34fb6`, `0x141c3534d`. **CONFIRMED**, three sites. |
| Prior document `ENGINE-SETTINGS-APPLY.md` §8 ("Option 11 — ViewDistance, `+0x78`", body `0x14f8db090`, thunk `0x141c35b60`) | Re-read and matched instruction for instruction, including the `14f8db120`/`14f8db125`/`14f8db165` lines. **ADOPTED** (confirmed independently, not copied). |
| Prior document's `14f8db0b9 MOV RAX,[0x1526a9f20] ; 0x2e8ba2e8ba2e8ba3` comment | The memory holds `0x4cfb294dcb0949cf`; `0x2e8ba2e8ba2e8ba3` is the post-XOR value. **CONFLICT**, minor and now corrected in §1.2 (the conclusion — /0x58 — is unaffected). |
| Prior document's guard wording "if `tier >= count` nothing is copied" | Correct, and the compare is **unsigned** (`JNC`), so a negative index also skips. **CONFIRMED**, added detail. |

---

## 6. The `callers` subcommand's byte-scan list is unreliable — CONFIRMED

`ghidra.ps1 callers 141c35770` printed six "callers"; `ghidra.ps1 refs 141c35770` (exact rel32
decode) prints one. Each of the five extra entries was decoded from its bytes:

```
141c46521  E8 DA C0 FF FF   CALL -> 0x141c42600   (not 0x141c35770)
141c3f9f7  E8 04 2C 00 00   CALL -> 0x141c42600
141c3fa0b  E8 F0 2B 00 00   CALL -> 0x141c42600
1400e87ae  E8 4D 9E B5 01   CALL -> 0x141c42600
141c35749  E8 B2 CE 00 00   CALL -> 0x141c42600
```

All five are real call instructions aimed at the *wrapper*; the byte-scan attributed them to the
applier. Use `refs` for caller edges, and decode the bytes before recording a call edge
(the same failure mode as the falsified `.pdata`/registration-table readings in `AGENTS.md`).

---

## 7. Scans run and what they did not find

1. **Lead 1 — the two `+0x84` writers.** Both read in full from their entries.
   * `FUN_141c40ce0` (normal exit is the tail `0x141c41248 JMP 0x141db83c0`; the body ends at
     `INT3 0x141c412b4`): `0x141c40f02 MOV ECX,[RDI+0x3f8]`,
     `0x141c40f0c MOV RAX,[0x1462bc5e8]`, `0x141c40f13 MOV [RAX+0x84],ECX`. It does **not** touch
     `+0x80`, `+0x90…+0xe7` or `+0x198`. (It does read the singleton at `0x141c4110e` and switches
     on `[R14+0x7c]` through the jump table at `0x1c412b8`, i.e. the FSR option — not the tier.)
     **CONFIRMED negative.**
   * `CReleaseEngine_EndFrame` `0x141c412f0`: `0x141c41a0d MOV dword [RAX+0x84],0xffffffff` (the
     override reset). Its `+0x90` hit is `0x141c41502 MOV RBX,[RAX+0x90]` with
     `RAX = [0x1462bc820]` (`0x141c414fb`) — a **different object**, the pointer is then passed to
     `0x141db83c0`. **CONFIRMED negative** (false positive of the offset scan).
2. **Lead 3 — the settings vtable `0x1451f1800..0x1451f1998`.** Not needed as a search: the answer
   came through the applier. The parts of it that matter are proven instead: the installed base is
   `0x1451f1968` (`0x141c34d60`), slot `+0x30` is `FUN_141c35560` (`refs` → `0x1451f1998`), and that
   method reads the document and calls the tier parser (`0x141c35651 CALL 0x141c352e0`) without
   writing `+0x90` (§3).
3. **Lead 2 — the three `cooccur.py` hits (`0x14a21b560`, `0x14b7f3503`, `0x14edd4bc6`).** Not
   examined: the site was found by the call-graph route first, and the scan is *provably blind* to
   it. `cooccur.py` matches with `(modrm & 0xC7) == 0x80`, and `0xC7` keeps **mod and rm but not
   reg**, so the predicate accepts only `mod=10` **with `rm=000`** — i.e. only accesses based on
   `RAX`/`R8`, regardless of the operation. Both instructions here are based on **RCX**:
   `4C 8D 89 90 00 00 00` (ModRM `0x89`: mod=10, reg=001, rm=001) and
   `4C 8B 81 98 01 00 00` (ModRM `0x81`: mod=10, reg=000→R8 via REX.R, rm=001); `0x89 & 0xC7 = 0x81`
   and `0x81 & 0xC7 = 0x81`, both ≠ `0x80`. A method that receives `this` in RCX is exactly the case
   this scan cannot see, so its three hits are **not** an absence proof — and the real site sits at
   `0x14f8db090`, in the same `.text1` block the scan covered.
   (`cooccur.py` should test `(modrm & 0xC0) == 0x80 and (modrm & 0x07) != 4`; not changed here —
   it is a shared tool.)
4. **Other writers of `+0x90…+0xe7`.** Enumerated only along the call graph: the constructor's
   `FUN_141c720f0` (defaults, parent's trace) and this copy. A byte-pattern sweep for
   `MOV [reg+0x90]` over `.text`/`.text1` was **not** run in this session, so "the only writer after
   construction" is INFERRED from the graph plus the live values, not proven by an exhaustive scan.
   The parent's enumeration of the 113 functions that reference `0x1462bc5e8` found no other
   writer (cited as inherited).
5. **Consumer of change-flag `0x2000`.** NOT FOUND in this session (no scan run; the prior document
   cites `0x2000` only as the ViewDistance-record change bit, `ENGINE-SETTINGS-APPLY.md` §8).

---

## 8. Practical consequence for the viewer (INFERRED, from the proven copy)

Reproducing the engine's active record does not require calling the copy; it requires the same
inputs:

```
settings  = *(void**)0x1462bc5e8                      ; CEngineSettings
i         = *(int*)(settings + 0x78)                  ; ViewDistance option, clamped to 0..4
begin     = *(uint64*)(settings + 0x198)
end       = *(uint64*)(settings + 0x1a0)
count     = (int)(end - begin) / 0x58                 ; toward zero
record    = (i < count) ? begin + 0x58*(uint64)i      ; the shipped <QualityLevelN> record
                        : settings + 0x90             ; else the stale snapshot (engine behaviour)
```

`settings + 0x90` is the *last applied* snapshot, so it is correct only if an apply has run since
the array was last written. Both facts follow from the code in §2 (the `JNC` skip and the
`+0x78` write order); they are INFERRED for the runtime state, CONFIRMED for the code paths.

Reproduce with:

```
powershell -NoProfile -ExecutionPolicy Bypass -File tools\annore\ghidra.ps1 --project ghproj_tier --game 1800 `
  py-query tools\annore\fn_inspect.py --entry --bytes 0x200 14f8db090
powershell -NoProfile -ExecutionPolicy Bypass -File tools\annore\ghidra.ps1 --project ghproj_tier --game 1800 `
  py-query tools\annore\fn_inspect.py --calls 141c34cd0 141c35170 141c35770
powershell -NoProfile -ExecutionPolicy Bypass -File tools\annore\ghidra.ps1 --project ghproj_tier --game 1800 refs 141c35b60
powershell -NoProfile -ExecutionPolicy Bypass -File tools\annore\ghidra.ps1 --project ghproj_tier --game 1800 hex 1526a9f20 32
python -I tools\annore\pe_unwind.py C:\Users\vadim\Desktop\anno-editor-trunk\tools\Anno1800.exe 0x14f8db090
```

`fn_inspect` (not `disasm`) is mandatory here: `ghproj_tier` has 0 instructions on import, so a
mid-function `disasm` decodes from a made-up boundary.
