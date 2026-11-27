# cbScattering producers — instruction-level trace

Target: the four `cbScattering` quantities the viewer had to invent —
`cScatteringStart` (`+0x5c`), `cScatteringFactor` (`+0x60`), `cScatteringIntensity` (`+0x2c`) and
`cScatteringDistanceFalloff` (`+0x50..0x58`) — plus the `cbScattering` block itself.

Executable: `Anno1800.exe`, image base `0x140000000`, sha256
`c323fd6be31bef2cfd30a80cc6585818ba01e99799dc48e47862ab5a150da1e7`.
Project: **`ghproj_tier`** (disposable clone, `--game 1800`). Addresses are nine hex digits.
Every claim below is a decoded instruction from that image, not decompiled C.

Labels: **CONFIRMED** = the instruction was read in this session and the operand chain was followed;
**INFERRED** = arithmetic/offset correspondence that no single instruction proves;
**NOT FOUND** = the scan is named, the byte count is stated, and nothing was invented.

---

## 0. Answer in one paragraph

The 28-dword `cbScattering` source block lives at **`(*0x1462bc638) + 0xd0`** and has exactly **one
writer**: the sky/atmosphere constant-buffer fill **`0x141da2ef0`** (body through `0x141da3537`,
five chained `.pdata` fragments). All four requested dwords are written in the tail of that function
(`0x141da34a3`, `0x141da34ab/b3/bb`, `0x141da34ca`, `0x141da34d3`) from
`*(0x1462bc7d0) + 0x4d60` — the active `CAmbientSettings` (0x4d38 bytes, allocated at
`0x141c5e296`, constructed by `0x141dbaf40`, selected at `0x141c5e36b`) — from the camera singleton
`0x1462bc808`, from a wind/weather singleton `0x1462bc7c8`, and from the render-context flags at
`0x1462d7748+0x304/+0x308`.

`+0x60` is **not** `1 / far plane` and **not** `<SlopeScatteringFactor>`: it is
`1 / (far − start − 5.0)`, or `0` when that denominator is not positive. `+0x5c` is
`trunc(trunc(50·(1−weather)) · SlopeScatteringFactor) + near`, so a shipped
`SlopeScatteringFactor = 1.0` gives **start ≈ 50 world units**, not the 0.069 the graph product
suggests. That is why the shipped value previously "saturated the haze inside one unit" — it was
being plugged into the wrong dword.

---

## 1. The block: where the 28 dwords are, and who writes them

| what | evidence |
|---|---|
| block base | `0x141da2f02  MOV RDI,qword ptr [0x1462bc638]` (fill prologue) then every store is `[RDI+0xd0 … +0x130]`; the block is `0xd0..0x13f` = `0x70` bytes = 28 dwords = 7 registers, matching `include/constants_scattering.fxh:18-33` |
| CB handle | `0x141da34c3  MOV RCX,qword ptr [RDI+0xc8]` / `0x141da34db  CALL 0x141e0d200` — the fill uploads immediately after writing |
| enable flag | `0x141da30bc  CMP byte ptr [RDI+0xc0],0x0` / `JZ 0x141da352c` — the whole fill is skipped when `+0xc0` is 0 |
| the only writers | `scat_scan.py --global 1462bc638 --offs c0,… ,13c` → **4 RIP-relative sites, 4 functions**: `0x141c3e920` (factory/dispatch, 26-case jump table, never touches `+0xd0..`), `0x141da2ef0` (the fill), `0x141dc2670` (the `"Sky (after opaque)"` pass body: `0x141dc2688 MOV RAX,[0x1462bc638]` / `0x141dc2694 MOV R14,[RAX+0x28]` — reads the wrapper, tests `[R14+0x151]`), `0x141e74096` (reads `[RDI+0xd0]`, does not write it). `scat_store.py` over the same span finds **no** other writer. |
| vtable slots | `pe_find_qword.py`: `0x141da2e10` → slot at `0x1451fbeb8` (vtable `0x1451fbdd0` + `0xe8`, slot 29) and `0x141da2ea0` → `0x1451fbee0` (slot 34). `0x141da2ef0` is in **no** vtable; it is called directly (see §1.2). |

`0x141da2e10` is a sibling method (same class): it walks `[RCX+0x8..0x10]`, tests `[RCX+0xc0]`,
uploads `[RCX+0xc8]`, and **zeroes `[RCX+0x130]`** (`0x141da2e10` … `MOV dword ptr [RSI+0x130],0x0`).
It never references `0x1462bc638` and has **no** `rel32` caller (`scat_callers.py 141da2e10` →
`none`), so it can only affect a differently-owned instance; the singleton's factor is the one the
fill writes. **INFERRED** (no call site proves which object it receives).

### 1.1 The fill function, exactly

```
entry  0x141da2ef0   PUSH RBX/RSI/RDI, SUB RSP,0x120, RDI = [0x1462bc638]
       .pdata 0x1da2ef0..0x1da2f12   (no flags)
body   0x141da2f12 .. 0x141da3537    (fragments 0x1da2f12, 0x1da3077, 0x1da30d0, 0x1da352c)
exit   0x141da352c   ADD RSP,0x120; POP RDI; POP RSI; POP RBX  (matches the prologue)
```

`scat_dump.py 141da2e00 141da3600` decodes **8 `.pdata` fragments / 3,404 bytes / 785 rows** in one
pass; the atmosphere body is the `0x141da30d0..0x141da352c` fragment (0x45c bytes, 187 rows).

Live state register set (all read once, top of the body):

| register | value | instruction |
|---|---|---|
| `RBX` | `*(0x1462bc7d0) + 0x4d60` — active ambient settings | `0x141da30c9 MOV RAX,[0x1462bc7d0]` / `0x141da30eb MOV RBX,[RAX+0x4d60]` |
| `RCX` | `*(0x1462bc808)` — camera | `0x141da3297 MOV RCX,[0x1462bc808]` |
| `RAX` | `*(0x1462bc7c8)` — wind/weather | `0x141da32a1 MOV RAX,[0x1462bc7c8]` |
| `RAX` | `*(0x1462d7748)` — render context | `0x141da332e MOV RAX,[0x1462d7748]` |
| `RDI` | `*(0x1462bc638)` — the `cbScattering` wrapper | `0x141da2f02` |

### 1.2 Who calls the fill — **CONFIRMED**

`scat_callers.py 141da2ef0` → exactly two `rel32` call sites, both immediately after the
`cbPerFrame` fill `0x141e678a0` (`ANNO1800-CBPERFRAME-FILL.md`):

```
0x141d573b3  in 0x141d57320..0x141d573cd
   141d573ae  CALL 0x141e678a0        ; cbPerFrame
   141d573b3  CALL 0x141da2ef0        ; cbScattering
0x141e67157  in 0x141e670d0..0x141e67165
   141e67152  CALL 0x141e678a0
   141e67157  CALL 0x141da2ef0
```

So the atmosphere block is rebuilt on the same path as the per-frame block, and never anywhere else.
(The scan is `E8 rel32` only — an indirect call through a vtable slot is not covered, and
`0x141da2ef0` appears in no data table per `pe_find_qword.py`, so no such caller exists.)
The caller gate before both calls is identical (`[obj+0x151]`, `[+0x40]`, `[+0xa0]` all non-zero,
`[+0x8] = result`), i.e. the fill is unconditional once the frame constant update runs.

---

## 2. `+0x5c` `cScatteringStart` — **CONFIRMED**

**Producer: `0x141da34ca  MOVSS dword ptr [RDI + 0x12c],XMM8`** — and `+0x12c` is `+0x5c` from block
base `0xd0`.

The whole chain, in program order:

| addr | instruction | meaning |
|---|---|---|
| `0x141da32ab` | `MOVSS XMM11,dword ptr [RBX + 0x7f0]` | `S` = state `+0x7f0` |
| `0x141da32d8` | `MOVSS XMM0,dword ptr [RBX + 0xba4]` | rain-side scalar |
| `0x141da32e0` | `ADDSS XMM0,dword ptr [RAX + 0xc]` | `+ *(0x1462bc7c8 + 0xc)` (weather) |
| `0x141da32e5` | `MAXSS XMM2,XMM0` | `max(0, …)` |
| `0x141da32e9` | `MOVSS XMM0,dword ptr [RBX + 0xbac]` | snow-side scalar |
| `0x141da32f1` | `ADDSS XMM0,dword ptr [RAX + 0x8]` | `+ *(0x1462bc7c8 + 0x8)` |
| `0x141da32f6` | `MINSS XMM2,XMM7` | clamp to `1.0` (`XMM7 = [0x14550d868] = 1.0f`) |
| `0x141da32fa/b01` | `MAXSS/MINSS XMM1` | same for the second term |
| `0x141da3305` | `MAXSS XMM2,XMM1` | `clamp = saturate(max(rain+w, snow+w))` |
| `0x141da3309` | `SUBSS XMM0,XMM2` | `XMM0 = 1.0 − clamp` |
| `0x141da330d` | `MULSS XMM0,dword ptr [0x14550dd90]` | `× 50.0f` (`0x42480000`) |
| `0x141da3315` | `CVTTSS2SI EAX,XMM0` | trunc to int32 |
| `0x141da331d` | `CVTDQ2PS XMM0,XMM0` | back to float |
| `0x141da3320` | `MULSS XMM0,XMM11` | `× S` (state `+0x7f0`) |
| `0x141da3325` | `CVTTSS2SI EAX,XMM0` | trunc to int32 again |
| `0x141da3335` | `CVTDQ2PS XMM8,XMM8` | int → float |
| `0x141da3339` | `ADDSS XMM8,dword ptr [RCX + 0x140]` | `+ camera+0x140` |
| `0x141da3342..3358` | `MOV ECX,[0x1462d7748+0x308]` / `NOT` / `SHR 0xa` / `MOV EAX,[…+0x304]` / `SHR 0xa` / `AND CL,AL` / `TEST CL,0x1` | render flag: `(+0x304 bit 10) AND NOT(+0x308 bit 10)` |
| `0x141da335b` | `JNZ 0x141da3361` | if set, keep the computed start |
| `0x141da335d` | `MOVAPS XMM8,XMM3` | else **start = `camera+0x144`** (which makes factor 0, §3) |
| **`0x141da34ca`** | **`MOVSS dword ptr [RDI + 0x12c],XMM8`** | **store `+0x5c`** |

```
start = trunc( trunc(50 · (1 − clamp01(max(state+0xba4 + w_a, state+0xbac + w_b)))) · state+0x7f0 )
        + camera+0x140
start = camera+0x144                      when ((*(0x1462d7748+0x304) >> 10) & 1) == 0
                                             or  ((*(0x1462d7748+0x308) >> 10) & 1) != 0
w_a = *(0x1462bc7c8+0x0c),  w_b = *(0x1462bc7c8+0x08)
```

Notes on the sources:

* `state+0x7f0` — **PROVEN read**, producer **NOT FOUND** (§7). Offset correspondence (§6.1) makes it
  `CAmbientSettings+0x750` = `<Atmosphere><SlopeScatteringFactor>` (**INFERRED**).
* `state+0xba4` / `state+0xbac` — offset correspondence → `+0xb04` `<Rain>` / `+0xb0c` `<Snow>`
  (**INFERRED**); both are 0 in the shipped `south_america_caribic_01.xml`.
* `camera+0x140` / `camera+0x144` — **INFERRED** near/far plane: the camera object
  `*(0x1462bc808)` has eye `+0x10/+0x14/+0x18`, FOV `+0x13c` (`ENGINE-TERRAIN-SCENE-GRAPH.md:214`),
  and the two scalars `+0x140/+0x144` are copied together with the view matrix (`+0x158`) and the
  projection matrix (`+0x218`) by `0x141e47275 MOVSS XMM0,[RAX+0x140]` /
  `0x141e47285 MOVSS XMM0,[RAX+0x144]` into a local frame block; and the fill only makes sense if
  `+0x140` is the near and `+0x144` the far plane (start ∈ [near, far], §3 divides by `far − start`).

## 3. `+0x60` `cScatteringFactor` — **CONFIRMED**

**Producer: `0x141da34d3  MOVSS dword ptr [RDI + 0x130],XMM6`.**

| addr | instruction | meaning |
|---|---|---|
| `0x141da324e` | `XORPS XMM6,XMM6` | factor := 0 |
| `0x141da32be` | `MOVSS XMM3,dword ptr [RCX + 0x144]` | `far = camera+0x144` |
| `0x141da3361` | `SUBSS XMM3,XMM8` | `far − start` |
| `0x141da3366` | `SUBSS XMM3,dword ptr [0x14550dc14]` | `− 5.0f` (`0x40a00000`) |
| `0x141da336e` | `COMISS XMM3,XMM6` | `d > 0 ?` |
| `0x141da3371` | `JBE 0x141da337a` | if not, factor stays 0 |
| `0x141da3373/76` | `MOVAPS XMM6,XMM7` / `DIVSS XMM6,XMM3` | `1 / d` (`XMM7 = 1.0f`) |
| **`0x141da34d3`** | **`MOVSS dword ptr [RDI + 0x130],XMM6`** | **store `+0x60`** |

```
d      = camera+0x144 − start − 5.0
factor = (d > 0) ? 1/d : 0
```

This settles three earlier readings, all wrong:

* `<SlopeScatteringFactor>` is **not** `+0x60` — it is the multiplier inside `start` (§2).
* `1 / cProjDesc.y` is **not** `+0x60` — the denominator subtracts the start and 5.
* `factor = 0` in a live frame (recorded in `ENGINE-ATMOSPHERE-IMPL.md` §8) is a *branch*, not a
  constant: it is the `start = far` case (`0x141da335d`) or `far − start ≤ 5`.

## 4. `+0x2c` `cScatteringIntensity` — **CONFIRMED**

**Producer: `0x141da34a3  MOVSS dword ptr [RDI + 0xfc],XMM7`** (`+0xfc` = `+0x2c`).

| addr | instruction | meaning |
|---|---|---|
| `0x141da3389` | `MOVSS XMM1,dword ptr [RBX + 0x7fc]` | `I` = state `+0x7fc` |
| `0x141da33a2` | `MULSS XMM11,dword ptr [RDI + 0x138]` | `state+0x7f0 × cbScattering+0x68` |
| `0x141da33c1` | `SUBSS XMM7,XMM11` | `1.0 − that` |
| `0x141da3470` | `MULSS XMM7,XMM1` | `× I` |
| **`0x141da34a3`** | **`MOVSS dword ptr [RDI + 0xfc],XMM7`** | **store `+0x2c`** |

```
intensity = (1 − state+0x7f0 · cbScattering+0x68) · state+0x7fc
```

`+0x138` is **inside the block itself** — `0xd0 + 0x68` — i.e. the fourth dword of register 6
(`+0x130` factor, `+0x134`, `+0x138`, `+0x13c`; the shipped HLSL declares only factor). It is a
spare dword that **nothing writes anywhere in the image**:

* `find_field_sites.py 1462bc638 138` → 4 RIP-relative sites, **3 rows, all reads**
  (`0x141da33a2 MULSS` in the fill; `0x141e746c4`/`0x141e74814 MOVSS` in `0x141e74096`).
* the fill writes every other dword of the block; it never writes the three spare dwords
  `+0x64`, `+0x68`, `+0x6c` (store list in §1: `0xd0,d4,d8,dc,e0,e4,e8,ec,f0,f4,f8,fc,100,104,
  108,10c,110,114,118,11c,120,124,128,12c,130`).

So `intensity` reduces to `state+0x7fc` **if** the block allocation is zeroed (not proven — the
allocator `0x1443d5968` is not a calloc by inspection). Reported as **NOT FOUND** for
`cbScattering+0x68`; the viewer should substitute 0 and print it as an omission.

`state+0x7fc` = `CAmbientSettings+0x75c` by offset correspondence (§6.1) = the *evaluated* graph slot
`P[0x14]` of the evaluator `0x141c6e610` (see §6) = `DiffuseGraph(t) × ScatteringIntensityVariance`.

## 5. `+0x50..0x58` `cScatteringDistanceFalloff` — **CONFIRMED**

**Producers: `0x141da34ab` (`+0x50`), `0x141da34b3` (`+0x54`), `0x141da34bb` (`+0x58`).**

| addr | instruction | meaning |
|---|---|---|
| `0x141da337a` | `MOVSS XMM4,dword ptr [RBX + 0x804]` | `F` = state `+0x804` |
| `0x141da3391` | `MAXSS XMM4,dword ptr [0x14550d4bc]` | `max(F, 0.01f)` (`0x3c23d70a`) |
| `0x141da33b5` | `MOVAPS XMM3,XMM4` | |
| `0x141da3402` | `MULSS XMM3,XMM13` | `× 0.9f` (`0x14550d7fc` = `0x3f666666`) |
| `0x141da33d9` | `MULSS XMM2,dword ptr [0x14550d7ac]` | `× 0.75f` (`0x3f400000`) |
| **`0x141da34ab`** | **`MOVSS dword ptr [RDI + 0x120],XMM4`** | **`+0x50` = max(F, 0.01)** |
| **`0x141da34b3`** | **`MOVSS dword ptr [RDI + 0x124],XMM3`** | **`+0x54` = max(F, 0.01) · 0.9** |
| **`0x141da34bb`** | **`MOVSS dword ptr [RDI + 0x128],XMM2`** | **`+0x58` = max(F, 0.01) · 0.75** |

```
distanceFalloff = ( max(state+0x804, 0.01f),  · 0.9f,  · 0.75f )
```

The three constants were read from the image with `pe_floats.py` (not by eye):
`0x14550d4bc = 0.009999999776482582`, `0x14550d7fc = 0.8999999761581421`,
`0x14550d7ac = 0.75`. The other constants used above: `0x14550dd90 = 50.0`,
`0x14550dc14 = 5.0`, `0x14550da78 = 2.2`, `0x14550d868 = 1.0`.

---

## 6. The state object, and which shipped field each offset is

`*(0x1462bc7d0)+0x4d60` is the **active ambient settings**; the singleton itself holds a
`CAmbientSettings*` vector at `+0x10/+0x18` (`0x141c5e2f6 MOV RDX,[RSI+0x18]` /
`0x141c5e300 MOV qword ptr [RDX],RBX`). `0x141c5e270` allocates `0x4d38`
bytes (`MOV ECX,0x4d38` / `CALL 0x1443d5968`) and constructs `CAmbientSettings` with
`0x141dbaf40` (vtable `0x1451fa690` at `+0`, four `0xfa8`-byte sub-objects at `+0xa0/+0x1048/
+0x1ff0/+0x2f98`); `0x141c5e340` selects it:
`0x141c5e35e CMP qword ptr [R8+0x4d60],RAX` … `0x141c5e36b MOV qword ptr [R8+0x4d60],RCX` with
`0x141c5e367 LEA RCX,[R8+0x28]` (the manager's embedded default).

**PROVEN offsets of the `<Atmosphere>` sub-object** (parser `0x141c6e030`, `LEA R8,[R14+off]` +
`CALL 0x140090960`, keys resolved by `LEA RDX,[0x…]`; read in `scat_atmp.txt`):

| object offset | `<Atmosphere>` offset | key |
|---|---|---|
| `+0x750` | `+0x08` | `SlopeScatteringFactor` |
| `+0x758` | `+0x10` | `ScatteringStartVariance` |
| `+0x760` | `+0x18` | `ScatteringIntensityVariance` |
| `+0x768` | `+0x20` | `ScatteringFallOffVariance` |
| `+0x77c` | `+0x34` | `HorizonColorVariance` |
| `+0x79c` | `+0x54` | `ZenithColorVariance` |
| `+0x7b0` | `+0x68` | `HorizonFallOffVariance` |
| `+0x7b4` | `+0x6c` | `SunEnabled` (bool) |
| `+0xb04` | `+0x3bc` | `Rain` |
| `+0xb0c` | `+0x3c4` | `Snow` |

**PROVEN evaluator** `0x141c6e610` (bodies `0x141c6e642`, `0x141c6e71e`, `0x141c6e90e`; `R11` =
destination, `RBX = [R11]` = `CGlobalAmbientInfo`): it evaluates the graphs into the gaps *between*
the variance fields and multiplies each slot by the field 4 bytes after it:

```
P = destination (the <Atmosphere> block)
P[0x0c]  = AmbientGraph(t).a           × P[0x10]  (ScatteringStartVariance)
P[0x14]  = DiffuseGraph(t).a           × P[0x18]  (ScatteringIntensityVariance)
P[0x1c]  = ScatteringStartGraph(t).a   × P[0x20]  (ScatteringFallOffVariance)
P[0x24..] = ScatteringIntensityGraph(t) × P[0x34..] (HorizonColorVariance)
P[0x44..] = ScatteringFallOffGraph(t)   × P[0x54..] (ZenithColorVariance)
P[0x64]  = HorizonColorGraph(t).a       × P[0x68]  (HorizonFallOffVariance)
P[0x70..] = ZenithColorGraph(t)        (no multiplier: `0x141c6e9d0 … 0x141c6ea06 MOVUPS [R11+0x70],XMM0`)
```

*(multiply sites: `0x141c6e72a`, `0x141c6e749`, `0x141c6e795`, `0x141c6e7c3..`, `0x141c6e85a..`,
`0x141c6e8db`; the same block is rewritten by the weather blend `0x141e74096` each frame.)*

### 6.1 State offset → atmosphere offset: **+0xa0**, INFERRED

Every field the fill reads is exactly `0xa0` above a field of the `<Atmosphere>` block:

| fill reads (state) | = atmosphere + | shipped key / slot | used as |
|---|---|---|---|
| `+0x7f0` | `+0x08` | `SlopeScatteringFactor` | start scale (§2) |
| `+0x7fc` | `+0x14` | `DiffuseGraph × ScatteringIntensityVariance` | intensity (§4) |
| `+0x804` | `+0x1c` | `ScatteringStartGraph × ScatteringFallOffVariance` | distance falloff (§5) |
| `+0x80c..0x814` | `+0x24..0x2c` | `ScatteringIntensityGraph × HorizonColorVariance` | horizon colour |
| `+0x82c..0x834` | `+0x44..0x4c` | `ScatteringFallOffGraph × ZenithColorVariance` | zenith colour |
| `+0x84c` | `+0x64` | `HorizonColorGraph × HorizonFallOffVariance` | horizon falloff |
| `+0x854` (byte test `0x141da323b CMP byte ptr [RBX+0x854],0x0`) | `+0x6c` | **`SunEnabled`** | sun-disc gate |
| `+0x858..0x860` | `+0x70..0x78` | `ZenithColorGraph` (no multiplier) | sun colour |
| `+0x868 / 0x86c / 0x870` | `+0x80/0x84/0x88` | no XML key exists | sun disc inner/outer/exponent |
| `+0xba4` | `+0x3bc` | **`Rain`** | weather clamp |
| `+0xbac` | `+0x3c4` | **`Snow`** | weather clamp |

Why this is **INFERRED** and not CONFIRMED: no instruction transfers these fields — the write into
the runtime object is missing (§7). What makes the correspondence credible is that it is a *single*
constant for eight independent fields, and that three of them are structurally distinctive: a
**bool** read with `CMP byte` (`SunEnabled`), the only two fields the shipped files set to 0 for this
island (`Rain`/`Snow`), and the one field that has **no** XML key and no graph (`+0x868/0x86c/0x870`,
the sun disc), which the parser table also lists as keyless.

Honest caveat, stated so nobody "fixes" it blindly: under this mapping the shader's *horizon colour*
comes from the **ScatteringIntensityGraph** slot and its *sun colour* from the **ZenithColorGraph**
slot — i.e. the engine's slot semantics are shifted by one graph relative to the HLSL names, exactly
the shift `ENGINE-ATMOSPHERE.md` §3.3 already flagged for the variance pairing (there proven: each
graph multiplies the *next* variance). Both observations are the same single-slot shift. The colour
assignment is therefore **not** independently confirmed.

---

## 7. What is NOT FOUND, with the scans

**`state+0x7f0`, `state+0x7fc`, `state+0x804` have no instruction-level producer in the image.**

1. `scat_scan.py --global 1462bc7d0 --offs 7f0,7fc,804,4d60 --max 220` — every RIP-relative
   reference to the ambient-settings manager (**224 sites, 206 functions**) disassembled from its
   `.pdata` begin: **0 rows** mention `+ 0x7f0]`, `+ 0x7fc]` or `+ 0x804]`.
2. `scat_store.py 7f0 7fc 804` — **694,102 stores** decoded over every executable section
   (`.text` 0x4ec8000 + `.xtext` 0xf8b400 + `.text1` 0x131fc600 = **419,756,544 bytes**) with the
   *byte-span* rule (`MOVSS` 4 B, `MOVSD`/`MOVLPS` 8 B, `MOVUPS`/`MOVDQU`/`MOVDQA`/`MOVUPD` 16 B,
   `MOV imm32` 4 B, SIB forms included). Overlapping sites: 13 (`+0x7f0`), 12 (`+0x7fc`),
   9 (`+0x804`) — and they belong to two *other* structures:
   * `0x141ea5510` (`this` from `RCX`, `MOV R15,RCX`) writes a 4-entry table at stride `0x50`
     (`[R15+0x744]`, `[+0x794]`, `[+0x7e4]`, `[+0x834]`) with plane-like float4s and `-1.0`
     (`0xbf800000`) padding — `0x141ea5b8f..0x141ea5cc9`;
   * `0x141e74096` writes `[RBX+0x7e8]`/`[RBX+0x7ec]` while blending weather into an
     atmosphere-shaped object (`0x141e74622 MOVSS dword ptr [RBX+0x7e8],XMM2`).
   Compatible? **No**: the fill reads `+0x80c..0x814` as a *colour* and applies `pow(·, 2.2)` — the
   three `powf`-shaped calls `0x141da3136`, `0x141da314f`, `0x141da3165 CALL 0x1443fe4c0` with
   `XMM1 = 2.2` from `0x14550da78`, feeding `+0x10`/`+0x14`/`+0x18` — while `0x141ea5510` writes
   `[R15+0x80c]` as the **integer 0** and `[R15+0x810]` as `−x` (`XORPS` with `0x80000000`); the
   fill also tests `byte [RBX+0x854]` while that function stores a float2 at `+0x854`.
3. `--disp 7fc --require 7f0,804` — functions that contain all three displacements in one body:
   only the fill itself and `0x141ea58f1` (the light writer above).
4. `--disp 7fc --require 7f0,804,80c,82c,84c,858,868,870,ba4,bac` — only the fill.

So the runtime object is filled by a path that uses **no direct displacement store**: an interior
base (`p = obj + k`, fields at small displacements), a `rep movs`/`memcpy` of the whole block, or an
indexed loop. That producer is **NOT FOUND**. Blocks scanned: `.text`, `.xtext`, `.text1` (all
`IMAGE_SCN_MEM_EXECUTE` sections, 419,756,544 bytes); patterns: the 11 store encodings listed above,
plus the exact displacement `0x000007f0` (`480` candidate hits in `.text`, `11` in `.xtext`) and
`0x000007fc` (`46` / `5`), each resolved through `.pdata`.

`cbScattering+0x68` (read as `[RDI+0x138]`) is likewise **NOT FOUND**: no store anywhere in the
image overlaps it, and the fill writes every other dword of the block (§4).

---

## 8. Values for `south_america_caribic_01`

Shipped data (`data/config/engine/ambientsettings/local/south_america_caribic_01.xml`):
`GlobalName = south_america_caribic`, **`TimeEnabled = 0`**, `Time = 0.447917`,
`SlopeScatteringFactor = 1.0`, `ScatteringStartVariance = 0.23`,
`ScatteringIntensityVariance = 0.6`, `ScatteringFallOffVariance = 2.0`,
`HorizonColorVariance = 1.2` grey, `ZenithColorVariance = 0.588235`,
`HorizonFallOffVariance = 1.0`, `SunEnabled = 1`, `Rain = Snow = Wetness = 0`.

Graphs (`global/south_america_caribic.xml`) evaluated at `t = 0.447917` with
`ambient_graph_eval.py` (the `0x141fc97e0`/`0x141fc95f0` semantics — scalar graphs by key alpha,
float4 graphs by alpha-premultiplied rgb):

```
AmbientGraph              a = 2.245734
DiffuseGraph              a = 2.334548
ScatteringStartGraph      a = 0.301061   (rgb 0.627451 grey)
ScatteringIntensityGraph  a = 1.840495   (rgb 0.627451 grey)
ScatteringFallOffGraph    a = 0.983205   (rgb 0.627451 grey)
HorizonColorGraph         a = 1.341573   rgb*a = (0.8676, 1.1107, 1.2451)
ZenithColorGraph          a = 1.495519   rgb*a = (0.1944, 0.6914, 0.9433)
HorizonFallOffGraph       a = 8.728827
SunColorGraph             a = 2.400000   rgb*a = (2.1647, 2.0612, 1.6000)
```

Derived dwords (binary pairing, per §6; weather 0, so `clamp = 0`):

| dword | value |
|---|---|
| `+0x2c` intensity | `DiffuseGraph.a × 0.6 = 2.334548 × 0.6 =` **1.400729** (× `(1 − 0·0)` = unchanged) |
| `+0x50` | `max(0.301061 × 2.0, 0.01)` = **0.602122** |
| `+0x54` | `0.602122 × 0.9` = **0.541910** |
| `+0x58` | `0.602122 × 0.75` = **0.451592** |
| `+0x5c` start | `trunc(trunc(50 × 1) × 1.0) + near = near + 50` world units |
| `+0x60` factor | `1 / (far − near − 55)` when `far − near > 55`, else 0 |

For the by-name pairing the doc prefers (unverified against the binary), the same island gives
`intensity = 1.840495 × 0.6 = 1.104297` and `falloff base = 0.983205 × 2.0 = 1.966410`
→ `(1.966410, 1.769769, 1.474808)`. The *binary* does the first column; shipping the by-name column
needs a frame A/B, which is exactly what the two readings differ in.

`near` and `far` are the viewer's own `cProjDesc.x`/`.y` (INFERRED camera fields, §2). With
`near = 1`, `far = 2000`: start = 51, factor = 1/1944 = 5.14e-4, so
`scatteringDepth = saturate((dist − 51) · 5.14e-4) · 1.400729` and
`inscatter ∝ saturate(·)^(0.602122, 0.541910, 0.451592)` per channel.

**Why the ported `ApplyScattering` was a no-op:** with `start = 0.069` (the graph product),
`factor = 1/far` and `intensity` taken from the graph alpha (0.6 instead of 1.4), the water surface
reached `saturate(·)` far too late and then exponentiated with the wrong per-channel curve, so the
extinction stayed ≈ 1 over the visible range. The three numbers above are the shipped ones.

---

## 9. Viewer action items (all traceable to §2–§6)

1. `cbScattering+0x5c` = `near + trunc(trunc(50·(1−clamp))·SlopeScatteringFactor)`; clamp from
   `<Rain>`/`<Snow>` (+ the two wind/weather scalars, not traced).
2. `cbScattering+0x60` = `1/(far − start − 5)` — stop uploading `1/far`; report nothing as an
   omission here any more, except `cbScattering+0x68` (never written) which stays an omission.
3. `cbScattering+0x2c` = the state `+0x7fc` slot (DiffuseGraph × ScatteringIntensityVariance);
   `+0x50..0x58` = `max(ScatteringStartGraph × ScatteringFallOffVariance, 0.01)·(1, 0.9, 0.75)`.
4. `cbScattering+0x68` must be 0 and printed as `RenderOmission` (`RO-ATMOSPHERE-CB68`).
5. The colours keep their current by-name mapping until an A/B settles §6.1; the *scalars* above are
   independent of that question.

---

## 10. Reproduce

```
powershell -NoProfile -ExecutionPolicy Bypass -File tools\annore\ghidra.ps1 --project ghproj_tier `
  --game 1800 py-query tools\annore\scat_dump.py   141da2e00 141da3600 --bytes
powershell … py-query tools\annore\scat_scan.py   --global 1462bc638 --offs c0,c8,d0,…,130,138,13c
powershell … py-query tools\annore\scat_scan.py   --global 1462bc7d0 --offs 7f0,7fc,804,4d60 --max 220
powershell … py-query tools\annore\scat_store.py  7f0 7fc 804
powershell … py-query tools\annore\scat_store.py  80c 814 82c 834 84c 858 860 868 86c 870
powershell … py-query tools\annore\find_field_sites.py 1462bc638 138
powershell … py-query tools\annore\scat_callers.py 141da2ef0 141da2e10
python -I tools\annore\pe_unwind.py "<game>\Bin\Win64\Anno1800.exe" 141da2ef0 141da2f12 141da30d0
python -I tools\annore\pe_floats.py "<exe>" 14550d4bc 14550d7fc 14550d7ac 14550dd90 14550dc14
python -I tools\annore\ambient_graph_eval.py <global.xml> 0.447917
```

New one-off tools written for this trace (read-only, no project writes):
`scat_dump.py` (`.pdata`-fragment dumper), `scat_scan.py` (global refs / displacement candidates,
`--require` intersection), `scat_store.py` (span-based store scan), `scat_callers.py` (rel32 callers
with argument setup), `pe_floats.py`, `ambient_graph_eval.py`.
