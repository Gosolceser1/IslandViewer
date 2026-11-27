# Engine constants: reading values out of `Anno1800.exe` instead of typing them in

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-24 23:35 CST
Exe: `C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\Bin\Win64\Anno1800.exe`,
sha256 `c323fd6be31bef2cfd30a80cc6585818ba01e99799dc48e47862ab5a150da1e7`

## 1. The problem this replaces

Some values the viewer needs are **not in any shipped data file**. The ocean simulation's patch
scale, displacement, perlin amplitudes and its two wave sets are literals inside the exe:
`FUN_141ec2550` loads seven static float tables, passes them to the water-manager constructor
`FUN_141d157b0`, and the cbuffer fill `FUN_141daaf70` reads them back as `sim[0..23]`
(`ANNO1800-WATER-CONSTANTS-TRACE.md` §1-§2). Until now those numbers reached the code by being
written down in a document and, eventually, typed into C#. That is a transcription, not a read:
nothing proves the number still matches the installed build, and a game patch changes it silently.

## 2. The mechanism

`tools/annore/engine_constants.py` reads the values **from the binary** and nothing else. It has
two kinds of slice, and both are verified on every run:

| slice kind | where the value is | what is verified |
|---|---|---|
| `data` | a float u32 in a static table at a VA | the 4 bytes at that VA equal the expected bits |
| `code` | an immediate in a store instruction | the instruction at that VA is that `mov … imm32` and the immediate equals the expected value |

It runs with the pinned interpreter (it needs capstone):

```powershell
& "$env:LOCALAPPDATA\IslandEditor\ghidra-py315\Scripts\python.exe" `
  tools\annore\engine_constants.py --json engine-constants.json
```

Output: exit 0 only when every value matched; otherwise each mismatch is printed and the exit code
is 1. The JSON carries the exe name, its **sha256**, the image base, and for every value its
`name`, `u32`, `float`, `source` (the VA it was read from) and `slice`.

## 3. Slice `ocean-simulation-effective` — the values the game runs with

`FUN_141ec2550` builds the three constructor arguments from static tables in `.text`
(`movaps xmm0,[rip+…]` / `movss`), then calls the constructor at `0x141EC2633`. These are the
effective values; the constructor defaults in §4 are overwritten by them.

| name | u32 | value | read at |
|---|---|---|---|
| `ocean.patchScale` | `0x45800000` | 4096 | `0x14550F780` |
| `ocean.displacementScale` | `0x3B800000` | 0.00390625 | `0x14550F784` |
| `ocean.choppyScale` | `0x3FB33333` | 1.4 | `0x14550F788` |
| `ocean.perlinSize` | `0x40266666` | 2.6 | `0x14550F78C` |
| `ocean.perlinMovementSpeed` | `0x3E99999A` | 0.3 | `0x14550F7E0` |
| `ocean.perlinAmplitude0..2` | `0x420C0000` / `0x421C0000` / `0x42380000` | 35 / 39 / 46 | `0x14550F7E4..EC` |
| `ocean.perlinGradient0..2` | `0x40000000` / `0x400CCCCD` / `0x40266666` | 2 / 2.2 / 2.6 | `0x14550F1F0..F8` |
| `ocean.perlinOctave0` | `0x3EE66666` | 0.45 | `0x14550F1FC` |
| `ocean.perlinOctave1` | `0x3E6B851F` | 0.23 | `0x14550D610` |
| `ocean.perlinOctave2` | `0x3F8B851F` | 1.09 | `0x14550D894` |
| `ocean.waveSetA.amplitude/length/steepness/speed` | `3EA8F5C3` / `437A0000` / `3F800000` / `447A0000` | 0.33 / 250 / 1 / 1000 | `0x14550F830..3C` |
| `ocean.waveSetA.slot4` | `0x00000000` | 0 (integer) | `0x141EC25F1` |
| `ocean.waveSetB.amplitude/length/steepness/speed` | `3EB33333` / `44610000` / `3E99999A` / `447A0000` | 0.35 / 900 / 0.3 / 1000 | `0x14550F820..2C` |
| `ocean.waveSetB.slot4` | `0x0000000D` | 13 (integer) | `0x141EC2603` |

The two `slot4` values are the 5th element of each wave set. They arrive as **integer** immediates
(`mov dword ptr [rbp-9],0` / `mov dword ptr [rbp+0x17],0xd`), not as float bits — 13 as a float
would be `0x41500000`. So the field is an integer (count or seed); **its meaning is NOT FOUND**, and
a decoder must not print it as a float phase.

## 4. Slice `ocean-simulation-defaults` — a layout check, not a value source

The constructor itself stores 24 u32 slots at `0x141D157F2..0x141D1588C`
(`mov dword ptr [rcx+disp], imm`), including two `mov qword` stores whose high half is 0. They are
read and checked because they prove the function is the one in the trace, and a build that changes
the structure layout changes them. **They are not what the game runs with** — the caller in §3
overwrites them.

## 5. What a consumer must do (contract for the C# loader)

1. Open `<game>\Bin\Win64\Anno1800.exe` read-only and map it; resolve a VA to a file offset through
   the PE section table (`.text` raw −0xA00, `.rdata` raw −0x1600 for this build).
2. For a `data` entry: read 4 bytes, compare with the expected `u32`, decode as float.
3. For an `imm32` entry: decode the instruction at the VA and take the immediate (or, if the loader
   refuses to decode x86, compare the expected instruction bytes and take the value from the
   manifest — that is weaker, and must then be labelled INFERRED).
4. Any failure — exe absent, sha256 differs, bytes differ, instruction differs — yields **null**,
   which the caller prints as `NOT FOUND` + a `RenderOmission`. Never substitute a default: a wrong
   ocean scale is a wrong frame, not a rounding error.
5. Values are *inputs to formulas*, not the final cbuffer: e.g. `cUVScale = 1/(sim[1]*sim[0])`,
   `cGridLen = 512/sim[0]`, `cTexelLengthX2 = 2*sim[0]/512`. Compute them; do not transcribe them.

## 6. Limits — what this approach cannot load

- **Computed per-frame values.** Anything the engine derives from camera, clock or state (wave
  time `renderer+0x40`, cascade matrices, `cUVBase`, `cLocalEye`) is not a constant and has no VA to
  read. It must be recomputed from the loaded constants and the frame inputs.
- **Engine-generated state (class 9).** The FFT result, reflections and caustics animation are not
  stored anywhere and must not be looked for.
- **Game data.** Ambient `<Water>` fields, textures and terrain are read from the archives, not from
  the exe (`AmbientWater.cs`); do not move those values into this manifest.
- **Region scope (Anno 117).** Constants that are region-dependent belong to the region's ambient
  document, not to this table.

## 7. Adding a slice

A slice needs the same two things the water one had: the store/table address and an independent
check. Record `(name, VA, kind, expected bits)`, cite the document section that established it, and
let the tool fail on mismatch. Do not add a slice whose expected bits came from the same run that
produced the value — that verifies nothing.

## 8. Reproduction

```powershell
& "$env:LOCALAPPDATA\IslandEditor\ghidra-py315\Scripts\python.exe" `
  tools\annore\engine_constants.py --slice effective          # 24 values
& "$env:LOCALAPPDATA\IslandEditor\ghidra-py315\Scripts\python.exe" `
  tools\annore\engine_constants.py --slice defaults           # 24 values, layout check
& "$env:LOCALAPPDATA\IslandEditor\ghidra-py315\Scripts\python.exe" `
  tools\annore\engine_constants.py --json out.json            # both, exit 0
```

Measured 2026-11-24 against the exe above: **48/48 values PASS, 0 failures**.
