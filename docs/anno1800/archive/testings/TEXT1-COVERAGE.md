# `.text1` — 320 MB of code, only 10 % analyzed

Game: 1800        Topic: archive
Status: historical
Last verified: 2026-11-03 (mtime)
Supersedes: -        Superseded by: -

Discovered while chasing thunks that jump to `0x14f9xxxxx`. This is the largest unexplored
region in the binary and it changes what "the project is complete" can mean.

## Section map (Ghidra `Blocks.java`)

| block | start | size | R/W/X | functions | body bytes | coverage |
|---|---|---:|---|---:|---:|---:|
| `.text` | `0x140001000` | 82,608,128 | R-X | 217,630 | 77,152,536 | **93.4 %** |
| `.xtext` | `0x144ec9000` | 16,302,080 | R-- | 0 | 0 | 0 % |
| `.rdata` | `0x145e55000` | 6,811,648 | RW- | 0 | 0 | 0 % |
| `.sxdata` | `0x1464d4000` | 3,358,720 | R-- | 0 | 0 | 0 % |
| **`.text1`** | **`0x14682d000`** | **320,851,968** | **RWX** | **54,705** | **32,796,683** | **10.2 %** |
| `.data` | `0x159a52000` | 3,358,720 | R-- | 0 | 0 | 0 % |
| `.link` | `0x159d90000` | 2,904,064 | R-- | 0 | 0 | 0 % |

Total functions in the project: 272,473 — of which **54,705 (20 %) live in `.text1`**.

## Is it really code?

Yes, three independent checks:

1. **Entropy ≈ 6.7** (x86 code range), not ~7.99 as encrypted data would be.
2. **It decompiles to sane C.** `FUN_14f9b28a0` in `.text1`:

```c
lVar2 = DAT_1462bc5e8;                                  // CEngineSettings singleton
uVar1 = *(undefined8 *)(DAT_1462bc5e8 + 0x10c);
*(undefined8 *)(param_1 + 0x1e0) = *(undefined8 *)(DAT_1462bc5e8 + 0x104);
*(undefined8 *)(param_1 + 0x1e8) = uVar1;
uVar1 = *(undefined8 *)(lVar2 + 0x11c);
*(undefined8 *)(param_1 + 0x1f0) = *(undefined8 *)(lVar2 + 0x114);
*(undefined8 *)(param_1 + 0x1f8) = uVar1;
```

3. **Functions are spread uniformly** across all 320 MB — 2,300–5,800 per 16 MiB bucket, with
   the last bucket still holding 591. Not one encrypted blob, not a header plus padding.

Sample of unclaimed gaps (`GapCheck.java`, 6 random addresses outside any function) all
disassembled to plausible x86-64 (`ROR R10D,0x16`, `MOV EDX,0xc2c1b793`, `LEA R9,[RSI+R9*1]`,
`XCHG qword ptr [RSP],RDX; RET`).

## Why coverage is only 10 %

`.text1` is **RWX**, which is not how a normal PE code section is laid out, and Ghidra's
auto-analysis treats non-`.text` blocks conservatively. 54,705 function starts were found but only
32.8 MB of bodies were claimed.

## Correction: `.text1` is mixed, not 288 MB of pure code

An earlier version of this note said the unclaimed 288 MB "could hold 400,000+ additional
functions". That was an overstatement. An opcode-fingerprint test shows `.text1` is a **mix of code
islands and data**:

| sample | `E8` call | `E9` jmp | `48` REX | `FF` | `8B` | `89` | `00` |
|---|---:|---:|---:|---:|---:|---:|---:|
| known fn `0x14f9b28a0` | 0.002 | 0.002 | 0.041 | 0.004 | 0.008 | 0.023 | 0.027 |
| known fn `0x14f97a4b0` | 0.002 | 0.006 | 0.039 | 0.016 | 0.006 | 0.014 | 0.020 |
| gap `0x14aaf3c6d` | 0.004 | 0.000 | **0.131** | **0.059** | 0.016 | 0.023 | 0.031 |
| gap `0x157ed2369` | 0.002 | 0.006 | **0.086** | **0.043** | 0.012 | 0.020 | 0.020 |
| gap `0x15979ba12` | 0.002 | 0.000 | 0.000 | 0.000 | 0.002 | 0.014 | 0.000 |
| reference `.text` | 0.027 | 0.004 | 0.098 | 0.018 | 0.051 | 0.018 | 0.152 |
| reference `.rdata` | 0.000 | 0.006 | 0.000 | 0.000 | 0.000 | 0.000 | 0.447 |

Two gaps look **more** code-like than the sampled functions (`48` 0.13, `FF` 0.06), one looks like
data (all zeros except `89`). So the section interleaves code and data, and the 10 % figure counts
only what Ghidra claimed — not what is actually code.

That makes `.text1` a real but **bounded** opportunity: there are unmapped functions there (all the
`0x14f9xxxxx` thunks land in it and decompile cleanly), but the section is not 288 MB of code.

## Consequence

Everything recovered so far came from `.text` (93.4 % covered) plus the `.text1` fragments that
happened to be reachable from it. Thunks like `0x141e9e9c0 → 0x14f9b28a0`, `0x141d8c330 →
0x14f97a4b0` and `0x14f931440` land in `.text1` and decompile to sane C — they just were not
previously marked as functions.

So the honest status is: **the renderer we have mapped is the part that lives in `.text`**, plus the
reachable `.text1` leaves. A full analysis pass over `.text1` would map the rest, but its cost is
"re-analyze 320 MB of mixed code and data", not "unlock 400,000 functions".

## Reproduce

```
Blocks.java      # section map with permissions
BlockFuncs.java  # functions + body bytes per block
Text1Histo.java  # function-entry histogram across .text1
GapCheck.java    # disassemble random unclaimed addresses
```
