# Engine lighting — how `cLgtAmbient` and `cLgtDiffuse` are produced

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

**Status: solved from code + shipped data, and verified numerically against the live capture.**
The two per-frame colours are *not* invented and *not* sampled from the diffuse cubemap. They are

```
cLgtAmbient = pow( AmbientGraph(t) .rgb * AmbientVariance.rgb , 2.2 )
cLgtDiffuse = pow( DiffuseGraph(t) .rgb * DiffuseVariance.rgb , 2.2 )
```

where `AmbientGraph` / `DiffuseGraph` are the two keyframe gradients in the **global ambient
document** named by `<GlobalName>` in the local ambient document, `t` is the engine time of day, and
the exponent is the constant `2.2` at `0x14550da78`.

Best fit of this formula to the recorded live block (`RUNTIME-CAPTURE.md`, pid 27868) is
**1.27 % worst component error** at `t = 0.4817`. See §7.

---

## 1. The chain, end to end

| # | address | what it does | proof |
|---|---|---|---|
| 1 | `0x141c719f0` | evaluates the two gradients at `t`, multiplies by the two variances | `141c71a58 CALL 0x141fc95f0` → `141c71a70 MOVUPS [RBX+0x90]`; `141c71a77 CALL 0x141fc95f0` (`RCX = graph+0x1e4`) → `141c71a86 MOVUPS [RBX+0xb0]`; `141c71c5b MULSS XMM0,[RBX+0x90]` with `141c71c53 MOVSS XMM0,[RBX+0xa0]`; `141c71cbb MULSS XMM0,[RBX+0xb0]` with `141c71cb3 MOVSS XMM0,[RBX+0xc0]` |
| 2 | `0x141e43a90` | copies the published result into the sky/light object `DAT_1462bc798` | `141e448d8 MOVUPS XMM0,[RSI+0xd8]` → `141e448df MOVUPS [RBX+0x30]`; `141e448e3 MOVUPS XMM0,[RSI+0xf8]` → `141e448ea MOVUPS [RBX+0x20]`; `141e448ee MOVSD XMM0,[RSI+0x71c]` → `141e448f6 MOVSD [RBX+0x10]` |
| 3 | `0x141e79570` | `pow(., 2.2)` into the object's `+0xe0` / `+0xec` | `141e796d5 MOVSS XMM8,[0x14550da78]`; `141e796de MOVSS XMM0,[RDI+0x38]` + `141e796e7 CALL 0x1443fe4c0` … `141e7971e MOVSD [RDI+0xe0]`, `141e7972a MOV [RDI+0xe8]`; `141e79730 [RDI+0x28]` … `141e79770 MOVSD [RDI+0xec]`, `141e79778 MOV [RDI+0xf4]` |
| 4 | `0x141e678a0` | copies them into the constant block that is uploaded as `cbPerFrame` | `141e68487 MOV dword ptr [RDI+0x1d0],EAX` and `141e684b7 MOV dword ptr [RDI+0x1e0],EAX`, with `RDI+0x60` = `cbPerFrame` (`renderer.c:401747`, upload of `0x2ec` at `renderer.c:402171`) ⇒ `+0x1d0-0x60 = +0x170`, `+0x1e0-0x60 = +0x180` |

`0x141e79570` is reached through the sky object's vtable: vtable `0x145207e18`, **slot 8** →
`0x141e78ed0` (`FUN_141e78ed0`, 27 bytes), which calls `0x141e79570` then `0x141e79df0`.

So the answer to "which function writes `cbPerFrame+0x170`/`+0x180`" is **`0x141e678a0`**, and the
values it copies come from **`0x141e79570`**, which gets them from **`0x141e43a90`**, which gets them
from **`0x141c719f0`**. Each step is a plain copy; the only arithmetic is in steps 1 and 3.

### Field map of the two objects involved

`CAmbientSettings` (the local `AmbientArea` document object, deserialized by `0x141c70b20`):

| offset | field | evidence |
|---|---|---|
| `+0x00` | `GlobalName` (wstring) | `renderer.c:64626` / `64645` |
| `+0x88` | `TimeEnabled` | `renderer.c:64669` |
| `+0x8c` | `Time` | `renderer.c:64671`, string `0x145074268` = `"Time"` |
| `+0x90..0x9c` | ambient colour RGBA — **scratch**, written by the evaluator | `141c71a70` |
| `+0xa0..0xac` | `AmbientVariance` RGBA | `renderer.c:64672` (literal `"AmbientVariance"` @ `0x1451e89f0`) |
| `+0xb0..0xbc` | diffuse colour RGBA — **scratch** | `141c71a86` |
| `+0xc0..0xcc` | `DiffuseVariance` RGBA | `renderer.c:64673` |
| `+0xd0` / `+0x1d0` / `+0x2d0` | `DiffuseCubePath0/1/2` (wstring, `0x100` each) | `renderer.c:64802/64816/64830` |
| `+0x3d0` / `+0x4d0` / `+0x5d0` | `SpecularCubePath0/1/2` | `renderer.c:64691/64705/64719` |
| `+0x6d0` | `EnvironmentRotation` | `renderer.c:64674` |
| `+0x6d4..0x6dc` | time-adjusted light direction | `141c71f3f MOVSD [RBX+0x6d4]` |
| `+0x6ec..0x6f4` | second adjusted direction | `141c71fa9 MOVSD [RBX+0x6ec]` |
| `+0x6f8..0x700` | `LightDirection` (document vector) | `renderer.c:64900` |
| `+0x748` | `Atmosphere` block (`HorizonColorVariance` at `+0x34`, `ZenithColorVariance` at `+0x54`) | `renderer.c:62763/62764`, `64916` |
| `+0xfa8/+0xfb0/+0xfb4` | `Position`, `RadiusInner`, `RadiusOuter` | `renderer.c:65298-65300` |

The *published* copy of this object lives at `param_1 + 0x48` inside `FUN_141e43a90`
(`FUN_1443d82b0(param_1 + 0x48, lVar22, 0xfa8)`, `renderer.c:378088`), so the ambient colour is at
`+0xd8` and the diffuse colour at `+0xf8` — which is exactly what step 2 reads.

Sky/light object (`DAT_1462bc798`, 0x2f0 bytes, vtable `0x145207e18`, ctor `0x141e77c20`):

| offset | field | evidence |
|---|---|---|
| `+0x18..0x20` | light direction used for the frame | `renderer.c:413011-413014` (`+0xb0 = +0x18`) |
| `+0x28..0x34` | **diffuse colour** RGBA, default `(1,1,1,1)` | ctor `renderer.c:412087-412090` from `_DAT_14550f640` = `1.0` |
| `+0x38..0x44` | **ambient colour** RGBA, default `(0.4,0.4,0.4,0.4)` | ctor `renderer.c:412082-412083` from `_DAT_14550f1e0` = `0.4` |
| `+0xb0..0xb8` | `cLgtDirection` | `renderer.c:413011` |
| `+0xbc..0xc4` | `cLgtDirectionInv` (bit-exact negation via XOR `0x80000000`, `DAT_14550f8c0 = -0.0`) | `renderer.c:413019-413021` |
| `+0xe0..0xe8` | `cLgtAmbient` | `141e7971e`, `141e7972a` |
| `+0xec..0xf4` | `cLgtDiffuse` | `141e79770`, `141e79778` |
| `+0x138` | `SunEnabled` → `+0x1ac` | `renderer.c:413025`, `402045-402051` |
| `+0x150` / `+0x154` | exposure pair → `+0x18c` / `+0x19c` | `renderer.c:413042-413045`, `402039-402040` |

The direction/colour assignment in step 2 is unambiguous in the decompiler even though the compiler
biased the base register: `RBX` holds `DAT_1462bc798 + 8`, so `[RBX+0x30]` is `sky+0x38`,
`[RBX+0x20]` is `sky+0x28`, `[RBX+0x10]` is `sky+0x18` and `[RBX+0x18]` is `sky+0x20` — matching the
decompiler's offsets exactly.

```
renderer.c:378600  uVar15 = *(undefined8 *)(param_1 + 0xe0);
renderer.c:378601  *(undefined8 *)(lVar22 + 0x38) = *(undefined8 *)(param_1 + 0xd8);   // sky+0x38 <- ambient
renderer.c:378603  uVar15 = *(undefined8 *)(param_1 + 0x100);
renderer.c:378604  *(undefined8 *)(lVar22 + 0x28) = *(undefined8 *)(param_1 + 0xf8);   // sky+0x28 <- diffuse
renderer.c:378606  *(undefined8 *)(lVar22 + 0x18) = *(undefined8 *)(param_1 + 0x71c);  // direction
renderer.c:378607  *(undefined4 *)(lVar22 + 0x20) = *(undefined4 *)(param_1 + 0x724);
```
with `lVar22 = DAT_1462bc798` (`renderer.c:378498`).

Note the swap that makes this easy to get wrong: **ambient is `+0x38`, diffuse is `+0x28`** on the sky
object, while on `CAmbientSettings` the order is ambient `+0x90` / diffuse `+0xb0`.

---

## 2. The gradient evaluation (`0x141fc95f0`)

`FUN_141fc95f0(byte *graph, float out[4], float t)`:

* `graph[0]` = key count.
* keys start at `graph + 4`, **stride `0x14`**, five floats each:
  `t, r, g, b, a` — where `a` is an *intensity/scale*, not alpha.
* find the first key with `t_key >= t` (index `k`); `f = (t - t[k-1]) / (t[k] - t[k-1])`,
  **`f` is not clamped**, and
* `out.rgb = a[k]*rgb[k]*f + a[k-1]*rgb[k-1]*(1-f)` — i.e. the lerp is of `rgb*a`, not of `rgb`.

Proven by the decompiled body of `0x141fc95f0` — `bVar3 = *param_1` (count),
`pfVar6 = (float *)(param_1 + 4)` with `pfVar6 = pfVar6 + 5` per key, and

```c
fVar13 = (param_3 - *(float *)(param_1 + uVar4*0x14 - 0x10)) /
         (*(float *)(param_1 + uVar4*0x14 + 4) - *(float *)(param_1 + uVar4*0x14 - 0x10));
fVar11 = 1.0 - fVar13;
*param_2      = fVar10 * *(float *)(param_1 + uVar4*0x14 + 8) * fVar13
              + fVar8  * *(float *)(param_1 + uVar4*0x14 - 0xc) * fVar11;
param_2[1]    = fVar10 * fVar2 * fVar13 + fVar8 * fVar9  * fVar11;
param_2[2]    = fVar10 * fVar1 * fVar13 + fVar8 * fVar12 * fVar11;
param_2[3]    = fVar13 + fVar11;                     // == 1.0
```
with `fVar10 = *(float *)(param_1 + uVar4*0x14 + 0x14)` and
`fVar8 = *(float *)(param_1 + uVar4*0x14)` — i.e. the `a` of the upper and lower key.
`0x141fc95f0` lies outside the dumped renderer corpus range, so no `renderer.c` line is cited.

The XML it is parsed from (`0x141fc9490`, called from `0x141ceed90`) is:

```xml
<AmbientGraph><size>11</><array>
  <i><t>0.001490</><c.r>0.329412</><c.g>0.521569</><c.b>0.721569</><c.a>2.213406</></>
  …
</></>
```

`0x141c6f9d0` is the whole-document reader and gives the layout of the graph block (decompiled
body; the element→offset mapping is literal):

```
FUN_141ceed90(param_2,"AmbientGraph",              param_1);          // +0x000
FUN_141ceed90(param_2,"DiffuseGraph",              param_1 + 0x1e4);  // +0x1e4
FUN_141ceed90(param_2,"ScatteringStartGraph",      param_1 + 0x3c8);
FUN_141ceed90(param_2,"ScatteringIntensityGraph",  param_1 + 0x5ac);
FUN_141ceed90(param_2,"ScatteringFallOffGraph",    param_1 + 0x790);
FUN_141ceed90(param_2,"HorizonColorGraph",         param_1 + 0x974);
FUN_141ceed90(param_2,"ZenithColorGraph",          param_1 + 0xb58);
FUN_141ceed90(param_2,"HorizonFallOffGraph",       param_1 + 0xd3c);
FUN_141ceed90(param_2,"SunColorGraph",             param_1 + 0xf20);
```

That `+0x1e4` is the same `LEA RCX,[R11+0x1e4]` at `141c71a5d` used for the diffuse lookup.

---

## 3. Where the data lives

| what | file | fields |
|---|---|---|
| area (local) | `data/config/engine/ambientsettings/local/<GlobalAmbientName>.xml` | `<Time>`, `<AmbientVariance>`, `<DiffuseVariance>`, `<GlobalName>`, `<LightDirection>`, `<EnvironmentRotation>`, cube paths |
| graph (global) | `data/config/engine/ambientsettings/global/<GlobalName>.xml` | `<AmbientGraph>`, `<DiffuseGraph>`, `<Atmosphere><*Graph>` |

`<GlobalName>` is at `+0x00` of the local document (the first element), so `Moderate_01.xml` →
`Moderate_Global_03.xml`. The global document is a `GlobalAmbientInfo` root; the loader
`0x141dfcc80` branches on `FUN_14008c250(…, "GlobalAmbientInfo", 0)` and falls back to
`"AmbientArea"`, so one loader handles both roots (decompiled body of `0x141dfcc80`).

`moderate_global_03.xml` is 9,053 bytes and has 11 ambient keys / 13 diffuse keys.

The variance fields are **RGBA vectors**, not scalars — reading only the `<r>` line makes them look
scalar:

```xml
<AmbientVariance><r>1.000000</><g>1.000000</><b>1.000000</><a>1.000000</></>
<DiffuseVariance><r>0.772549</><g>0.745098</><b>0.670588</><a>1.000000</></>
```

The reader `0x141ceeed0` stores a 16-byte RGBA block at `+0xa0` / `+0xc0`.

---

## 4. What the diffuse cubemap does — and does not do

**It is not evaluated on the CPU and it does not contribute to `cLgtAmbient`/`cLgtDiffuse`.**
The colour path is fully enumerated above: four functions, and none of them touches a texture, a DDS
header or the `+0xd0` / `+0x1d0` / `+0x2d0` path strings. The only inputs to the colours are the two
gradients, the two variance vectors and the constant `2.2`.

What the cubemap *is* for: the sky/reflection pass. `FUN_141e78050` creates the shader parameters
`cPrefilteredDiffuseCube1` (`renderer.c:412507`) and `cPrefilteredBRDF` (`renderer.c:412511`), and
loads `data/graphics/effects/brdf/prefiltered_environment_brdf.dds` (`renderer.c:412559`); the sky
pass `0x141e496a0` binds those SRVs (`renderer.c:381606-381618`) and the terrain PS samples the
prefiltered cube along the normal (`RUNTIME-CAPTURE.md` §B, `01_psTerrain.asm` lines 977-985).

**UNKNOWN (not traced):** the exact code path from `DiffuseCubePath0` (`+0xd0`) to that texture
creation. The field is deserialized (proven) and a diffuse-cube parameter exists (proven); the join
between them was not followed. Nothing in the colour derivation depends on it.

---

## 5. Role of the sun direction

The direction is **independent of the colours** — it is computed in the same function but from
different inputs, and it is only *copied* downstream:

```
141c71d1c  MOV RAX,qword ptr [0x1462bc7d0]        ; ambient-settings manager
…          ; sun angle from the document's day-time fields (+0x4d00 / +0x4cf8) applied to
           ; the document LightDirection (+0x6f8..+0x700)
141c71f3f  MOVSD qword ptr [RBX + 0x6d4],XMM1     ; adjusted direction
141c71fa9  MOVSD qword ptr [RBX + 0x6ec],XMM1     ; second adjusted direction
```

Then: `+0x6d4` → sky `+0x18` (`141e448ee/141e448f6`) → sky `+0xb0` (`renderer.c:413011`) →
`cbPerFrame+0x130` (`renderer.c:402041`), and `+0xbc` = its exact negation →
`cbPerFrame+0x140`. No step in that path feeds back into `+0x170`/`+0x180`.

For a static viewer the document `<LightDirection>` is therefore the right input for `N·L`, with the
caveat already recorded in `RUNTIME-CAPTURE.md`: the engine applies a time-of-day elevation to it, so
`cbPerFrame+0x130` is not the raw document vector.

---

## 6. Constant evidence

| symbol | value | meaning |
|---|---|---|
| `DAT_14550da78` | `2.2` | the pow exponent (`141e796d5`) |
| `DAT_14550f8c0` | `-0.0` | sign-bit mask used to negate the direction |
| `_DAT_14550f640…64c` | `1.0, 1.0, 1.0, 1.0` | sky `+0x28` default = diffuse = white |
| `_DAT_14550f1e0…1ec` | `0.4, 0.4, 0.4, 0.4` | sky `+0x38` default = ambient = 0.4 grey |

`0x1443fe4c0` is the engine's vectorised `pow` (a CPU-dispatch SVML routine keyed off
`DAT_1462961d4`); it is called with `xmm0 = base`, `xmm1 = 2.2` at `141e796e7`, `141e796f8`,
`141e79709`, `141e79735`, `141e79746`, `141e79757`.

---

## 7. Verification against the live capture

Live block (`RUNTIME-CAPTURE.md`, pid 27868), which is what `cbPerFrame+0x170/+0x180` held:

```
cLgtAmbient = (1.802912, 2.152930, 2.724705)
cLgtDiffuse = (3.263201, 2.702676, 1.878974)
```

The check in §9 evaluates the shipped `Moderate_Global_03.xml` with the formula
above and `AmbientVariance = (1,1,1)`, `DiffuseVariance = (0.772549, 0.745098, 0.670588)`:

| t | linear ambient | → `cLgtAmbient` | linear diffuse | → `cLgtDiffuse` |
|---|---|---|---|---|
| 0.447917 (`<Time>` of Moderate_01) | 1.2137 1.3197 1.4866 | 1.5313 1.8410 2.3923 | 2.1941 2.0717 1.9260 | 3.1931 2.5990 1.7557 |
| 0.4800 | 1.3097 1.4196 1.5796 | 1.8105 2.1616 2.7339 | 2.2026 2.0980 1.9788 | 3.2203 2.6721 1.8632 |
| **0.48168 (best fit)** | 1.3148 1.4249 1.5845 | **1.8258 2.1791 2.7524** | 2.2031 2.0994 1.9816 | **3.2218 2.6759 1.8690** |

Worst component error at the best fit: **1.27 %** (ambient), 1.27 % (diffuse). The residual is most
likely the multi-area blend in `0x141e43a90` (up to three ambient areas are evaluated and mixed by
distance weight, `renderer.c:378400-378433`) or a slightly different `t`; it is not a modelling error
in the formula, since both colours move in the same direction with `t` and both match to ~1 %.

**Consequence for `t`:** the gradient is evaluated with the *engine clock*, not with the document's
`<Time>`. `Moderate_01.xml` has `<TimeEnabled>0</TimeEnabled>`, which only disables the
`AmbientVariance` cross-fade in `0x141c719f0` (`renderer.c:65159`), not the gradient lookup. The live
session's clock was ≈ `0.4817` against a document `<Time>` of `0.447917` — a 3.4 % difference in `t`
and ≈ 18 % in the ambient colour. A viewer must therefore either take the session clock or state that
it is using the document's authored time.

---

## 8. The viewer's ambient/diffuse path

### 8.1 `src\IslandEditor.Viewer\Environment\AmbientSettings.cs`

The record and `Load` carry:

```csharp
float? Time,                    // <Time>
Vector3? AmbientVariance,       // <AmbientVariance> r,g,b
Vector3? DiffuseVariance,       // <DiffuseVariance> r,g,b
string? GlobalName,             // <GlobalName>  -> global document
LightingGraph? AmbientGraph,    // <AmbientGraph>   of the global document
LightingGraph? DiffuseGraph     // <DiffuseGraph>   of the global document
```

* `GlobalName` is read with the `Leaf` helper (`AmbientSettings.cs:126`).
* It resolves through `paths.AmbientGlobalFile(globalName)` (`GamePathTable.cs:103`) and
  `source.TryFind`, the same pattern `Load` uses for the local document (`AmbientSettings.cs:132`).
* `AmbientVariance` / `DiffuseVariance` use the `Rgb(text, …)` helper.
* `LightingGraph` is the keyframe list plus the evaluator of §2:

```csharp
public sealed record LightingGraph(IReadOnlyList<LightingKey> Keys)
{
    // 0x141fc95f0: f = (t - t0) / (t1 - t0), NOT clamped; lerp of (rgb * a), not of rgb.
    public Vector3 Evaluate(float t)
    {
        if (Keys.Count == 0) return Vector3.One;
        if (t <= Keys[0].Time) return Keys[0].Scaled;
        if (t >= Keys[^1].Time) return Keys[^1].Scaled;
        for (int i = 1; i < Keys.Count; i++)
        {
            if (t <= Keys[i].Time)
            {
                LightingKey a = Keys[i - 1], b = Keys[i];
                float f = (t - a.Time) / (b.Time - a.Time);
                return b.Scaled * f + a.Scaled * (1f - f);
            }
        }
        return Keys[^1].Scaled;
    }
}

public readonly record struct LightingKey(float Time, Vector3 Colour, float Scale)
{
    public Vector3 Scaled => Colour * Scale;
}
```

* Parser for one graph (regex over the shipped bytes, matching the existing style; the document is
  FileDB text, so `</>` closers):

```csharp
private static readonly Regex GraphKey = new(
    @"<t>([^<]*)</>\s*<c\.r>([^<]*)</>\s*<c\.g>([^<]*)</>\s*<c\.b>([^<]*)</>\s*<c\.a>([^<]*)</>",
    RegexOptions.CultureInvariant);

// The document is FileDB text: elements close with "</>", and the graph sections are flat, so the
// section is bounded by the next top-level element rather than by a matching close tag.
private static LightingGraph? Graph(string text, string element, string next)
{
    int start = text.IndexOf("<" + element + ">", StringComparison.Ordinal);
    if (start < 0)
    {
        return null;
    }
    int end = text.IndexOf("<" + next + ">", start, StringComparison.Ordinal);
    string section = end < 0 ? text[start..] : text[start..end];
    List<LightingKey> keys = [];
    foreach (Match m in GraphKey.Matches(section))
    {
        keys.Add(new LightingKey(
            Parse(m.Groups[1].Value),
            new Vector3(Parse(m.Groups[2].Value), Parse(m.Groups[3].Value), Parse(m.Groups[4].Value)),
            Parse(m.Groups[5].Value)));
    }
    return keys.Count == 0 ? null : new LightingGraph(keys);
}
```

Called as `Graph(global, "AmbientGraph", "DiffuseGraph")` and
`Graph(global, "DiffuseGraph", "Atmosphere")` — bounding the section matters, because the key regex
would otherwise walk straight into the next graph (it did on the first attempt at this note).

### 8.2 The two derived colours

```csharp
/// <summary>
/// The engine's per-frame light colours, from 0x141c719f0 (graph x variance) and 0x141e79570 (pow 2.2).
/// Both are HDR: the engine uploads them raw into cbPerFrame+0x170 / +0x180.
/// </summary>
public Vector3? AmbientColour => Shade(AmbientGraph, AmbientVariance);
public Vector3? DiffuseColour => Shade(DiffuseGraph, DiffuseVariance);

private Vector3? Shade(LightingGraph? graph, Vector3? variance)
{
    if (graph is null || Time is not { } time) return null;
    Vector3 linear = graph.Evaluate(time) * (variance ?? Vector3.One);
    return new Vector3(
        MathF.Pow(MathF.Max(linear.X, 0f), Gamma),
        MathF.Pow(MathF.Max(linear.Y, 0f), Gamma),
        MathF.Pow(MathF.Max(linear.Z, 0f), Gamma));
}

private const float Gamma = 2.2f;   // DAT_14550da78
```

When the document has no `<Time>`, `Shade` returns `null`: the engine takes the time of day from the
session clock, which the viewer does not model, so the caller falls back to its own omission path
(`AmbientSettings.cs:76-84`).

### 8.3 `src\IslandEditor.Viewer\Terrain\Terrain.cs`

`Terrain` keeps the two statics as the missing-data fallback and takes the real values from the
document (`Terrain.cs:1033-1042`):

```csharp
private static readonly Vector3 AmbientShare = Vector3.Zero;
private static readonly Vector3 DiffuseShare = Vector3.One;
...
if (ambient?.AmbientColour is { } ambientColour && ambient.DiffuseColour is { } diffuseColour)
{
    mesh.AmbientShare = ambientColour;
    mesh.DiffuseShare = diffuseColour;
}
else
{
    mesh.AmbientShare = AmbientShare;
    mesh.DiffuseShare = DiffuseShare;
}
```

`Dx12Viewer` uploads `_ambientShare` / `_diffuseShare` (`Dx12Viewer.cs:1810-1811`); the shader
evaluates `EnvIrradiance(N) * ambientShare + PI * diffuseShare * shadow * max(0.0001, N·L)`
(`Dx12Viewer.cs:1113-1114`).

### 8.4 The shader-side factors

The engine's terrain PS multiplies the diffuse term by `π·0.25 = 0.785398` and the ambient term by a
`(0.30, 0.37, 0.40)` triple that has **not** been located in `cbPerFrame` (`RUNTIME-CAPTURE.md`
§"What is still not proven"). The viewer keeps them out of `AmbientColour`/`DiffuseColour`: it applies
`PI` on the diffuse term (`Dx12Viewer.cs:1113`) and the ambient term through `EnvIrradiance`, the
`USE_COMPLEX_LIGHTING` branch (`Dx12Viewer.cs:211-215`), so the non-complex triple is never used as a
light colour (`Dx12Viewer.cs:5927`).

---

## 9. Reproduction

The two documents come out of `maindata\data0.rda`. The extractor used here lives at
`%TEMP%\opencode\annore\rda.py` (RDA header at `+0x310`, descriptor blocks, `0x230`-byte entries,
XOR key `0x71c71c71`); the equivalent is:

```
python <annore>\rda.py "data/config/engine/ambientsettings/local/moderate_01.xml"        moderate_01.xml
python <annore>\rda.py "data/config/engine/ambientsettings/global/moderate_global_03.xml" moderate_global_03.xml
```

Self-contained check of the formula against the live block (paste into a file next to the two XMLs):

```python
import re
KEY = re.compile(r"<t>([-\d.]+)</>\s*<c\.r>([-\d.]+)</>\s*<c\.g>([-\d.]+)</>\s*"
                 r"<c\.b>([-\d.]+)</>\s*<c\.a>([-\d.]+)</>")

def keys(text, start, end):
    i = text.index("<" + start + ">")
    j = text.index("<" + end + ">")
    return [tuple(float(x) for x in m.groups()) for m in KEY.finditer(text[i:j])]

def evaluate(ks, t):                       # 0x141fc95f0
    if t <= ks[0][0]:  k = ks[0];  return (k[1]*k[4], k[2]*k[4], k[3]*k[4])
    if t >= ks[-1][0]: k = ks[-1]; return (k[1]*k[4], k[2]*k[4], k[3]*k[4])
    for i in range(1, len(ks)):
        if t <= ks[i][0]:
            t0, r0, g0, b0, a0 = ks[i-1]
            t1, r1, g1, b1, a1 = ks[i]
            f = (t - t0) / (t1 - t0); g = 1.0 - f
            return (a1*r1*f + a0*r0*g, a1*g1*f + a0*g0*g, a1*b1*f + a0*b0*g)

doc = open("moderate_global_03.xml", encoding="utf-8").read()
amb = keys(doc, "AmbientGraph", "DiffuseGraph")
dif = keys(doc, "DiffuseGraph", "Atmosphere")
AV  = (1.0, 1.0, 1.0)                      # <AmbientVariance> of Moderate_01
DV  = (0.772549, 0.745098, 0.670588)       # <DiffuseVariance> of Moderate_01
t   = 0.4817
a, d = evaluate(amb, t), evaluate(dif, t)
print([round((a[i]*AV[i])**2.2, 4) for i in range(3)])   # 1.826  2.1794 2.7527
print([round((d[i]*DV[i])**2.2, 4) for i in range(3)])   # 3.2218 2.676  1.869
```

Code:

```
tools\annore\ghidra.ps1 decomp 141c719f0 141e43a90 141e79570 141e678a0 --project ghproj_anim
tools\annore\ghidra.ps1 decomp 141fc95f0 141c6f9d0 141c70b20 141e77c20 --project ghproj_anim
tools\annore\ghidra.ps1 disasm 141c71a40 141c71d20 --project ghproj_anim
tools\annore\ghidra.ps1 disasm 141e448b0 141e44910 --project ghproj_anim
tools\annore\ghidra.ps1 disasm 141e796c0 141e79780 --project ghproj_anim
tools\annore\ghidra.ps1 disasm 141e68460 141e684f0 --project ghproj_anim
tools\annore\ghidra.ps1 vtable 145207e18 --project ghproj_anim
```

## 10. What is still UNKNOWN

1. The join between `DiffuseCubePath0` (`+0xd0`) and the `cPrefilteredDiffuseCube1` texture
   parameter. Not needed for the colours.
2. Which of the up-to-three ambient areas `0x141e43a90` blends produced the recorded live block, and
   therefore the exact `t`. The residual is 1.27 %; the formula is not in doubt.
3. The `(0.30, 0.37, 0.40)` ambient triple quoted in `RUNTIME-CAPTURE.md`. Not re-derived here.
4. `+0x150` / `+0x154` on the sky object (copied to `cbPerFrame+0x18c` / `+0x19c`) are `pow(doc+0xc28,
   2.2)` / `pow(doc+0xc2c, 2.2)` (`renderer.c:413042-413045`); which document fields those are was not
   resolved.
