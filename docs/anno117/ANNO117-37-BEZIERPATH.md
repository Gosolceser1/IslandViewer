# BezierPath — Anno 117, decompiled

Game: 117        Topic: props
Status: current
Sources: `Anno117.exe` (sha256 `7a95636a…13493e6f`, entry `0x14c413b60`), read in Binary Ninja
Last verified: 2026-11-10 (mtime)
Supersedes: -        Superseded by: -
(`Anno117.exe.bndb`, view `view_1`) and in Ghidra 12.3 (`ghproj_117`), plus the shipped `config.rda` →
`data/base/config/export/*.xml`.

**Revised 2026-11-09** after an instruction-level check of every dump. Evidence for each statement below
is in [decompiled/VERIFICATION-2026-11-09.md](../evidence/ANNO117-DECOMPILED-VERIFICATION-2026-11-09.md). The earlier text
had nine script methods mapped one slot off. It assigned the Fx tween methods to BezierPath, and it
read the embedded Luau VM's table code as BezierPath data. Those claims are corrected here, not kept.

## 1. What the asset is

`assets.xml` holds **52,994** `<Asset>` entries. `<Template>BezierPath</Template>` occurs **once** —
the class definition:

```xml
<Asset>
  <Template>BezierPath</Template>
  <Values>
    <Mesh />
    <Standard>
      <GUID>1001475</GUID>
      <Name>BezierPath</Name>
      <ID>BezierPath</ID>
    </Standard>
    <Object>
      <AssignDefaultProfile>1</AssignDefaultProfile>
    </Object>
    <BezierPath />
  </Values>
</Asset>
```

A self-closing `<BezierPath />` occurs in **11** assets in all, the definition above included:

| template | assets |
|---|---:|
| `WorkAreaSlot` | 4 |
| `Coastline` | 2 |
| `River` | 1 |
| `ThirdpartyIslandFeedbackArea` | 1 |
| `Lake` | 1 |
| `BezierPath` (the definition) | 1 |
| (no `<Template>` element) | 1 |

## 2. Where BezierPath sits in the executable

BezierPath is one class in a **Luau script namespace**, not a standalone binding.

* Anno 117 embeds **Luau**. The exe carries the `luau-debugger` source paths
  (`…\ExternalComponents\Lua\luau-debugger-dc8c3ef\…`), the `LuauCompile*` flags and Luau's
  `attempt to index vector with '%s'`. The VM layout in the code matches Luau: tag at TValue `+0xC`, 4-bit
  node-key tag, vector keys hashed with 73856093/19349663/83492791, pseudo-indices −10000…−10002.
* `0x1440d2f70` registers the namespace **`rdsdk`**: the enums `EasingType` and `FxState`
  (`Pristine`/`Finished`/`Paused`/`Running`) and 17 classes. Each class has its own registrar, all from one
  template: `Fx`, `FxCallback`, `FxCollection`, `FxDelay`, `FxLerp`, `FxLoop`, `FxModify`, `FxPingPong`,
  `FxReverse`, `FxPropertyVector3Base`, `FxPropertyVector3`, `FxPropertyQuaternionBase`,
  `FxPropertyQuaternion`, **`BezierPath`** (registrar `0x1440e8370`), `FxMove3D`, `FxPath3D`, `FxRotate3D`.
  BezierPath sits next to `FxPath3D`, the tween that presumably moves along it (INFERRED from the name only).

### 2.1 BezierPath functions

> **Database symbols (updated 2026-11-09 after verification):** `0x1440e8370` is
> **`rdsdk_register_BezierPath`** (was `bezier_member_read` — wrong) and `0x14a3c40f0` is
> **`bezier_bounds_recompute`** (was `bezier_length_recompute` — wrong: it writes `FLT_MAX`/`−FLT_MAX`
> then `vminss`/`vmaxss` over the point xyz, i.e. a bounding box).
>
> **All 17 `rdsdk` class registrars are now named `rdsdk_register_<Class>`**, each identified by the
> single class-name string it loads (`Fx`, `FxLerp`, `FxLoop`, `FxCollection`, `FxCallback`,
> `FxDelay`, `FxModify`, `FxPingPong`, `FxReverse`, `FxPropertyVector3`, `FxPropertyVector3Base`,
> `FxPropertyQuaternion`, `FxPropertyQuaternionBase`, `BezierPath`, `FxMove3D`, `FxPath3D`,
> `FxRotate3D`). `Fx` (`0x1440ec190`) loads its two-character name through `data_14581aa2c`, which
> Binary Ninja does not render as a string literal.
>
> An earlier note here claimed only `FxPingPong`/`FxCallback` could be named, using a
> "class-name `LEA` + length == strlen" test. **That test was flawed:** `MOV R8D,0xa` occurs twice in
> every registrar and is `strlen("__tostring")`, so those two names passed by coincidence of length.
> The test used now — intersect the loaded strings with the known class names and require exactly one
> match — is coincidence-proof and gave 17/17.

| address | role | file |
|---|---|---|
| `0x1440e8370` | Luau class registrar for `"BezierPath"` (same template as `Fx` at `0x1440ec190`) | `bezier_reader_0x1440e8370.c` *(misnamed)* |
| `0x14227e2a0` | `Reset` — clears both vectors, restores all defaults | `bezier_reset_0x14227e2a0.c` |
| `0x142280980` | `resize(n)` of the 0x3C-byte point vector (Reset passes 0) | `bezier_reset_helper_0x142280980.c` |
| `0x142280c80` | grow/reallocate of the point vector (max `0x444444444444444` = UINT64_MAX/60) | `bezier_vector_grow_0x142280c80.c` |
| `0x14227e330` | `AddPoint` — packs the arguments, calls `0x14227e3b0` | `bezier_addpoint_0x14227e330.c` |
| `0x14227e3b0` | `AddPoint` body — appends a 0x3C-byte point, then bounds + tessellate | `bezier_addpoint_impl_0x14227e3b0.c` |
| `0x14227e4c0` | `DeletePoint` | `bezier_func_0x14227e4c0.c` |
| `0x14227e690` | per-point tangent update | `bezier_segment_0x14227e690.c` |
| `0x14227e570` | thunk → `0x14a3c40f0` | `bezier_addpoint_helper_0x14227e570.c` |
| `0x14a3c40f0` | bounding-box recompute (`Minimum`/`Maximum`) | `bezier_length_recompute_0x14a3c40f0.c` *(misnamed)* |
| `0x14227ebb0` | **tessellator**: rebuilds the 24-byte approximation, writes `Closed` and the length | `bezier_addpoint_post_0x14227ebb0.c` *(misnamed)* |
| `0x1440d6400` | `CalculateApproximation` → `XOR R8D,R8D; JMP 0x14227ebb0` | `bezier_calculate_approximation_0x1440d6400.c` (duplicate: `bezier_func_0x1440d6400.c`) |
| `0x14a3c4d40` | `GetApproximationPosition` (bound via the thunk `0x14227f1e0`) | `bezier_get_approximation_position_0x14a3c4d40.c` |
| `0x14227f480` | `GetApproximationDirection` | `bezier_func_0x14227f480.c` |
| `0x143465fe0` | `TangentScale` setter (`VMOVSS [RCX+0x20],XMM1`) | `bezier_func_0x143465fe0.c` |
| `0x145242948` | CRT `sqrtf` error path, called after `VSQRTSS` | `bezier_func_0x145242948.c` |
| `0x142a71730` | asset property parser (`CreatedInPathEditor` …) | `bezier_props_register_0x142a71730.c` |
| `0x142ca4ab0` | `BezierCurve` property parser (§6) | `bezier_curve_0x142ca4ab0.c` |

### 2.2 The script API — read from the binding's instructions

The binding stores the implementation **before** it registers the name. The impl goes into a userdata
(`LEA RCX,[impl]; MOV [RAX],RCX`), then the closure is pushed under that name
(`MOV R8,<name>; CALL 0x144be98c0`). Example, `Reset`: `0x1440d54ed LEA RCX,[0x14227e2a0]` →
`0x1440d550f CALL 0x144be98c0` with `"Reset"`.

| `BezierPath` member | implementation | bound at |
|---|---|---|
| `Reset` | `0x14227e2a0` | `0x1440d54ed` → `0x1440d550f` |
| `AddPoint` | `0x14227e330` | `0x1440d5564` → `0x1440d5586` |
| `DeletePoint` | `0x14227e4c0` | `0x1440d55db` → `0x1440d55fd` |
| `CalculateApproximation` | `0x1440d6400` | `0x1440d5642` → `0x1440d5674` |
| `GetApproximationPosition` | `0x14227f1e0` = `JMP 0x14a3c4d40` | `0x1440d56c9` → `0x1440d56eb` |
| `GetApproximationDirection` | `0x14227f480` | `0x1440d5761` → `0x1440d5783` |
| `Length` (get) | `0x14050eee0` | `0x1440d57d1` |
| `CurvePointCount` / `ApproximationPointCount` (get) | `0x142c8aa00` / `0x142cd47c0` | `0x1440d5865` / `0x1440d587d` |
| `TangentScale` (get / set) | `0x140be9a30` / `0x143465fe0` | `0x1440d589e` / `0x1440d5902` → `0x1440d5928` |
| `Minimum` / `Maximum` (get) | `0x14063e050` / `0x1428b9cd0` | `0x1440d5942` / `0x1440d5958` |
| runtime | `__call`, `__gc` | |

`Play`, `Pause`, `Stop`, `Update`, `Factor`, `Duration`, `EasingType`, `TimeElapsed` and `State` are
**`Fx`** members. `FromValue`, `ToValue`, `SetCallback`, `SetDuration` and `SetEasingType` belong to
**`FxLerp`**, `SetFxToLoop` and `SetLoopCount` to **`FxLoop`**, and `Parallel`, `Chain` and `Add` to
**`FxCollection`**. None of them is a BezierPath method. The dumps of their implementations
(`bezier_func_0x1422a12b0.c` = Fx `Factor` setter, `0x1438b3220` = `Fx:Update`, `0x143b64f7c` = `Fx:Play`,
`0x1440d6210` = Fx `Duration` setter, `0x1440d6220` = Fx `EasingType` setter, `0x142281710` =
`FxCollection:Add`, `0x1440e1c40` = `FxLerp:SetDuration`, `0x1440e1c30` = `FxLerp:SetEasingType`,
`0x144e44180` = `FxLoop:SetFxToLoop`, `0x144e44140` = `FxLoop:SetLoopCount`) stay in `decompiled/` under
their old names; line 1 of each file states the real owner.

Outside the class but used by the asset:

| address | role | file |
|---|---|---|
| `0x143b3a010` | references **1,058** property names, all of them shipped XML element names ("schema builder" UNVERIFIED) | `asset_schema_0x143b3a010.c` |
| `0x14272c2e0` | the only code reference to `"AssignDefaultProfile"` (`0x14272c8b9`) | `assign_default_profile_0x14272c2e0.c` |

The remaining dumps are Luau VM or binding plumbing, not BezierPath:
* `0x144bf4de0` table get by key; `0x144bf4c90` number-key get; `0x144bf4d70` string-key get;
  `0x144bf3ce0` key hash bucket; `0x144bf5410` key equality;
* `0x144be98c0` push C closure; `0x144be9730` push string; `0x144bea080` table set; `0x144be8a90`
  pseudo-index → value;
* `0x140b93a00`/`0x140b940a0` get/set by light-userdata key; `0x140e7d8d0` stack-reference move;
* `0x140e7d450`/`0x140e7bb40` — Luau **metatable dispatch**: both load `__index`, `__newindex`,
  `__metatable` and the shared key table (`data_14556af00/…af80/…afa8`, `0x145574dd4 = "const "`), so
  they are the get/set metamethod paths, not BezierPath code. `0x140e7bef0` (52 instructions, no
  string literals) is a small helper on the same path; its exact job is still unproven;
* the eight registrars `0x1440ea2f0 … 0x1440ec190` for the Fx classes.

Reproduce a dump:

```
python -I tools\annore\dump_full.py view_1 <address> <outfile>
python -I tools\annore\dump_batch.py view_1 docs\anno117\decompiled <address> ...
```

## 3. The object layout

Field offsets of a BezierPath object, each tied to the instruction that touches it:

| offset | field | evidence |
|---|---|---|
| `+0x08 / +0x10 / +0x18` | point vector (begin / end / capacity), 0x3C-byte points | `0x14227e455 ADD [RDI+0x10],0x3c`; `CMP RDX,[RDI+0x18]` |
| `+0x20` | `TangentScale` (default 1/6) | `Reset 0x14227e2e0`; setter `0x143465fe0` |
| `+0x24` | `SegmentMinimum` (0.1) — read by the tessellator `0x14227ecfc` | `Reset 0x14227e2e9` |
| `+0x28` | `SegmentThreshold` (0.001) — **no read found in the tessellator** | `Reset 0x14227e2f0` |
| `+0x2c` | `Closed` (byte) — written by the tessellator from its argument | `0x14227ec02 MOV [RCX+0x2c],R10B` |
| `+0x30` | `PathColor` (`0xffff00ff`) | `Reset 0x14227e317` |
| `+0x38 / +0x40` | approximation vector, 24-byte entries | `0x2aaaaaaaaaaaaaab`/`SAR 2` (÷24) in Reset and the tessellator |
| `+0x50..+0x58` | `Minimum` = bounds min xyz | `0x14a3c40f0`: init `FLT_MAX`, `vminss` |
| `+0x5c..+0x64` | `Maximum` = bounds max xyz | `0x14a3c40f0`: init `-FLT_MAX`, `vmaxss` |
| `+0x68` | total length (first dword of the last approximation entry) | `0x14227f1c1`/`0x14227f1c4` |

`Reset` (`0x14227e2a0`) restores **all** of these defaults, not only `+0x20`:
`+0x20=0x3e2aaaab`, `+0x24=0x3dcccccd`, `+0x28=0x3a83126f`, `+0x2c=0`, `+0x30=0xffff00ff`,
`+0x50..+0x58=0`, `+0x5c=+0x60=+0x64=1.0`. Before that it calls `resize(0)` on the point vector
(`0x14227e2af`) and empties the approximation vector (`0x14227e2dc`). `Minimum`/`Maximum` are the bounding
box of the control points, recomputed after every `AddPoint`/`DeletePoint` (`0x14227e470`, `0x14227e528`).
They are not a parameter range.

## 4. The 60-byte point record

`AddPoint`'s body `0x14227e3b0` builds the record on the stack and copies it in one go
(`VMOVUPS ymm [RDX]`, `VMOVUPS xmm [RDX+0x20]`, `VMOVSD [RDX+0x30]`, `MOV [RDX+0x38],ECX`):

| offset | size | source (load at) | meaning |
|---|---:|---|---|
| `+0x00` | 12 | arg2: `VMOVSD [RDX]` + `MOV EAX,[RDX+8]` (`0x14227e3c0`/`0x14227e3ba`) | **position** xyz — read as x/y/z by the bounds and the tessellator |
| `+0x0C` | 12 | arg3: `[R8]` + `[R8+8]` | **incoming tangent** — rewritten by `0x14227e690` |
| `+0x18` | 12 | arg4: `[R9]` + `[R9+8]` | **outgoing tangent** — rewritten by `0x14227e690` |
| `+0x24` | 8 | arg5: `VMOVSD [RAX]` only (`0x14227e409`) | two floats; no consumer found |
| `+0x2C` | 4 | arg6: `VMOVSS XMM1,[RSP+0x98]` (`0x14227e3c4`) | one float; no consumer found |
| `+0x30` | 12 | arg7: `VMOVSD [RAX]` + `MOV ECX,[RAX+8]` (`0x14227e421`/`0x14227e425`) | three floats; no consumer found |

So the record holds four 3-float vectors, one 2-float value and one scalar (12+12+12+8+4+12 = 60). An
earlier draft called it "five 3-float triples", which would be 64 bytes. The tessellator reads only
`+0x00..+0x23` of each point: position, then position + outgoing tangent, then the next point's position
+ incoming tangent, then the next position. That is a cubic Bézier per segment, read from its
`[base+0x4/0x8/0x18/0x1c/0x20]` and `[base+0x3c..+0x50]` loads.

### Tangents — `0x14227e690`

Read from Ghidra's decompilation. The instructions agree: four `VSQRTSS`, two `VDIVSS` normalisations,
`+0x20` loads and `+0x2c` tests. With *prev*/*next* being the neighbour indices (they wrap when
`Closed` is set) and `s = TangentScale`:

| neighbours | incoming `+0x0C` | outgoing `+0x18` |
|---|---|---|
| none | 0 | 0 |
| next only | `(cur − next)·s` | `(next − cur)·s` |
| prev only | `(prev − cur)·s` | `(cur − prev)·s` |
| both | `prev − next`, length clamped to `s·|prev − cur|` | `next − prev`, length clamped to `s·|next − cur|` |

`DeletePoint` calls it twice, for the neighbours of the removed point. The tessellator calls it at
`0x14227ec26`.

This is why the asset's `<BezierPath />` element is empty: paths are **built at runtime by script
calls** (or by the editor), not stored as coordinates in the asset.

## 5. Tessellation

`CalculateApproximation(closed)` → `0x1440d6400` → `0x14227ebb0` with `R8 = 0`. The tessellator:

* stores its argument as `Closed` (`+0x2c`) and resets the approximation;
* walks the 0x3C-stride points and rebuilds the 24-byte entries at `+0x38`;
* measures with `VSQRTSS` (`0x14227ef81`), falling back to `sqrtf` `0x145242948` for negative input;
* compares against **0.001 loaded from the global `[0x14638bfbc]`** (`0x14227f018`), not from the object's
  `SegmentThreshold` field. It reads `SegmentMinimum` from the object (`[R13+0x24]`, `0x14227ecfc`);
* writes the cumulative length of the last entry to `+0x68`.

`AddPoint` and `DeletePoint` re-run it after every edit.

## 6. `BezierCurve` — the curve parameters

`0x142ca4ab0` reads a `BezierCurve` property group. Each property is passed as name, **FNV-1a-32 hash of
the name** (8 of 8, e.g. `"TangentScale"` → `0x126529b8` at `0x142ca4adb`), target and default:

| property | object offset | default (loaded from) | value |
|---|---|---|---|
| `TangentScale` | `+0x20` | `[0x14638c190]` = `0x3e2aaaab` | **1/6** |
| `SegmentMinimum` | `+0x24` | `[0x14638c10c]` = `0x3dcccccd` | **0.1** |
| `SegmentThreshold` | `+0x28` | `[0x14638bfbc]` = `0x3a83126f` | **0.001** |
| `Minimum` | `+0x50` | (vector parser `0x1403fd8e0`) | bounds min |
| `Maximum` | `+0x5c` | (vector parser `0x1403fd8e0`) | bounds max |
| `Closed` | `+0x2c` | — | bool |
| `BezierCurve` (points) | `+0x08` | (`0x1422806f0`) | the point vector |
| `PathColor` | `+0x30` | `R9D = 0xffff00ff` | magenta (debug colour) |

1/6 is the cubic-Bézier tangent scale for a Catmull-Rom-style curve. In the five shipped export XMLs only
`PathColor` (24×), `Minimum` and `Maximum` occur as element names; `TangentScale`, `SegmentMinimum`,
`SegmentThreshold`, `Closed` and `BezierCurve` do not occur there.

## 7. `AssignDefaultProfile` — the only code site

`0x14272c2e0` holds the one code reference to `"AssignDefaultProfile"` (`refs` → `0x14272c8b9`). It
compares an inline identifier:

```
0x14272c66b  MOV RCX,0x6574697265686e49     ; "Inherite"
0x14272c67a  CMP dword ptr [RAX+0x8],0x646e4964 ; "dInd"
0x14272c683  CMP word ptr [RAX+0xc],0x7865      ; "ex"   -> "InheritedIndex" (length 0xe)
```

The function reads that field, calls into the profile tables (`sub_14279e5e0`, `sub_1427a9fd0`,
`sub_1427c0690`) and writes the resolved index. So `AssignDefaultProfile = 1` is the "take the
inherited/default profile index" case — INFERRED for the render-vs-simulation question.

## 8. Cross-check against shipped data

```xml
<!-- data/base/config/export/properties.xml  and  properties-meta.xml -->
<BezierPath>
  <CreatedInPathEditor>1</CreatedInPathEditor>
</BezierPath>

<!-- data/base/config/export/templates.xml -->
<BezierPath>
  <StartPositionDummyName>bezierpathstart</StartPositionDummyName>
</BezierPath>
```

**Executable — `0x142a71730`, the group parser:**

| literal | length passed | target |
|---|---|---|
| `"CreatedInPathEditor"` | `0x13` = 19 = `strlen` | `[RBX+0x10]` |
| `"TransformOnlyStartPoint"` | `0x17` = 23 = `strlen` | `[RBX+0x11]` |
| `"StartPositionDummyName"` | `0x16` = 22 = `strlen` | `[RBX+0x18]` (heap string, freed first by `0x144f79a40`) |

Counts in the export XMLs: `CreatedInPathEditor` **2** (properties.xml, properties-meta.xml),
`StartPositionDummyName` **1** and `bezierpathstart` **1** (templates.xml), `TransformOnlyStartPoint`
**0**. An earlier draft gave `CreatedInPathEditor` 5 and `TransformOnlyStartPoint` 1 "in `config.rda`".
Those figures are **UNVERIFIED**, because only the export folder was searched. So the parser knows one
property, `TransformOnlyStartPoint`, that the shipped export data does not use.

`templates.xml` explains the empty `<BezierPath />`: the only template-level value is the *name of a dummy
object* (`bezierpathstart`) used as the path's start anchor. The points are added at runtime.

## 9. Coverage

`docs\anno117\decompiled\` holds **55 files / 12,226 lines**; `MANIFEST.md` lists them. About half are
BezierPath (§2.1). The rest are Fx methods, the eight Fx class registrars and Luau VM helpers, kept because
the binding calls them. Every BezierPath member's implementation from §2.2 is dumped, except the getters
`0x14050eee0`, `0x142c8aa00`, `0x142cd47c0`, `0x140be9a30`, `0x14063e050`, `0x1428b9cd0`. Engine/script
infrastructure (`0x144bea630`, `0x144be9d00`, `0x145243590` memmove, `0x144f79a40` allocator, …) is
deliberately not dumped.

## 10. Not established

- the **meaning** of the point-record fields `+0x24` (8 bytes), `+0x2C` (float) and `+0x30` (3 floats).
  Their **tags** are now read from 117's own point serializer `0x142280f20` (§12.2): `d`, `w`, `u0`;
- whether anything reads the object's `SegmentThreshold` field `+0x28` (the tessellator uses a global 0.001);
- whether `AssignDefaultProfile` selects a render profile or a simulation profile;
- the roles of `0x140e7d450`, `0x140e7bef0`, `0x140e7bb40` (class/metatable setup plumbing).

### 10.1 Closed since the hand-off (2026-11-09)

| item | result |
|---|---|
| the six bound getters | **read, all six match the hand-off** — `0x14050eee0` returns `+0x68` (Length); `0x142c8aa00` = `(end−begin)/0x3C` (CurvePointCount); `0x142cd47c0` = `(+0x40−+0x38)/0x18` (ApproximationPointCount); `0x140be9a30` returns `+0x20` (TangentScale get); `0x14063e050` returns `+0x50`; `0x1428b9cd0` returns `+0x5C` (Minimum/Maximum) |
| `config.rda`-wide counts | **measured per member**: `CreatedInPathEditor` ×5 (3 in `export/properties-meta.xml`, 2 in `export/properties.xml`), `TransformOnlyStartPoint` ×1 (`properties-meta.xml`), `bezierpathstart` ×1, `StartPositionDummyName` ×3 (1 meta + 2 `templates.xml`) — the earlier "5 / 1" figures were right, and are now attributable rather than a bare byte count |
| who might read point `+0x24`/`+0x2C`/`+0x30` | the five consumers of the sample API were checked: `0x142d3d900`, `0x1439d2e20`, `0x143c68550`, `0x150fc2a60` and the binding. Only `0x150fc2a60` reads a `+0x24` float, and that is the **object's** `SegmentMinimum`, not a point field. **No reader of the point's extra bytes was found** — they remain write-only in this build |
| roles of `0x140e7d450`, `0x140e7bb40` | **identified from their literals**: `__index`, `__newindex`, `__metatable` and the shared key table → Luau metatable get/set dispatch, not BezierPath code. `0x140e7bef0` stays unproven (no literals) |

## 11. Finish-line status
| question | answer |
|---|---|
| what is a BezierPath? | a scriptable curve object in the Luau `rdsdk` namespace: `Reset`/`AddPoint`/`DeletePoint`, approximation, `TangentScale`, bounds. Playback (`Play`, easing, loops) belongs to the separate `Fx` classes |
| how are points stored? | 60-byte records: position, incoming tangent, outgoing tangent (3 floats each), then 8 + 4 + 12 bytes with no consumer found |
| how are tangents made? | `0x14227e690`: ends use the neighbour difference × `TangentScale`; interior points use `±(next − prev)`, clamped to `TangentScale ×` the chord length; recomputed on every edit |
| how is it tessellated? | cubic segments from position + tangents, flattened into 24-byte entries at `+0x38`; `SegmentMinimum` from the object, 0.001 from a global; `Closed` at `+0x2c`; total length at `+0x68` |
| how is it stored on disk? | the *asset* `<BezierPath/>` is empty, but **placed objects on islands store the curve**: `gamedata.data` holds `<BezierPath><Path><Minimum/><Maximum/><BezierCurve><None><p/><i/><o/></None>…` (§12.3). Fields equal to their default are not written (§12.2) |
| what differs from Anno 1800? | see the table in `docs/anno1800/BEZIERPATH.md` §9; each side was established in its own binary on 2026-11-09. The serialization (tags, offsets, defaults, default-skip) matches. 117 adds FNV-1a name hashes and the Luau `rdsdk.BezierPath` script class; 1800 names the switch `AssignDefaultParticipant` |

## 12. C++ side, serialization and shipped island data (added 2026-11-09)

Dumps with an evidence line on line 1: `decompiled/full-2026-11-09/` (34 functions, Ghidra 12.3 or
Binary Ninja via MCP `view_1`).

### 12.1 The C++ types

* **BezierCurve**: vtable `0x1455c2520` with one slot, the destructor `0x14227e220`. The next qword is a
  data pointer, the start of a different table. Every owner's constructor installs this vtable and
  calls `Reset`:

  | owner | curve at | constructor |
  |---|---|---|
  | BezierPath property component (vtable `0x1457275e8`) | `+0x10` | `0x14d885cc0` |
  | `make_shared<BezierCurve>` (counts 1/1) | — | `0x140e86880` (used by `0x140e84dd0` to build a two-point curve) |
  | vtable `0x14578b5c0` | `+0x18` | `0x1433c3b00` |
  | vtable `0x1457d36c0` | `+0xa8` | `0x1436645b0` (tessellated by `0x14362a450`) |

* **BezierPath property component**, vtable `0x1457275e8`:
  - slot 0 = destructor `0x142c906f0`;
  - slot 10 = `JMP 0x14d888d20`, which returns `std::string("BezierPath")`;
  - slot 21 = `0x142c907a0`, the `"Path"` serializer;
  - slot 22 = `mov eax,0x1bd` (a type id, INFERRED).
* C++ callers of the curve functions outside the binding, roles UNVERIFIED unless noted:
  - `0x142c907a0` (`"Path"`);
  - `0x143629700` (`"race_track"`);
  - `0x142d6db70` (an `unordered_map` keyed by a 4-byte id, FNV-1a-64);
  - `0x142281e90`, `0x142d38d10`, `0x142d3d480`, `0x142d3d900`, `0x14346d480`, `0x143470770`,
    `0x1439d2b90`, `0x1439d2e20`, `0x143c68550`, `0x143cee590`, `0x150fc2a60`
    (from `refs` on `0x14227ebb0`, `0x14227f1e0`, `0x14227f480`, `0x14227e570`; `.pdata` owners).
* The Lua wrappers `0x1440f8320` (Reset), `0x1440f8400` (AddPoint), `0x1440f85d0`, `0x1440f8720`,
  `0x1440f87a0`, `0x1440f89a0` and `0x1440f8fc0` all take the member pointer from upvalue `0xffffd8ed`
  (−10003). `AddPoint` decodes its arguments in `0x144102080`. The binder `0x1440e0ef0` also exposes a
  **`Closed`** property (`LEA 0x14552f2ec`), which §2.2 did not list.

### 12.2 Serialization — one function per level, both directions

| level | function | evidence |
|---|---|---|
| `"Path"` group | `0x142c907a0` → `0x142c96f40` | `0x142c96f40` branches on **`archive+0x40`**: `== 0` writes the tag (`0x14042d0f0`), else finds it (`0x14042d550`); both arms call `0x142ca4ab0`. Afterwards `0x142c907a0` runs bounds `0x14227e570` and tessellate `0x14227ebb0` |
| curve fields | `0x142ca4ab0` | §6; so this is a **two-way serializer**, not a parser only |
| point list | `0x1422806f0` = `JMP 0x14a3d0370` | find-tag / write-tag both present, then `resize` `0x142280980` |
| one point | `0x142280b70` → `0x142280f20` | tags `p` (`0x1454a2ddc`) `+0x00`, `i` `+0x0C`, `o` `+0x18` (vec3 `0x1403fd8e0`), `d` (`0x14549c834`) `+0x24` (`0x1403fd630`), `w` (`0x14549c8e4`) `+0x2C` (float `0x1403fd360`, default 0), `u0` (`0x1455c24d0`) `+0x30` |
| float helper | `0x1403fd360` | `0x1403fd36a cmp byte [rcx+0x40],0`. The write arm returns **without writing** (`jae 0x1403fd493`) when `|v − d| ≤ 2·FLT_EPSILON·max(|v|,|d|)` (mask `[0x14638ff60]=0x7fffffff`, `[0x14638bf74]=0x34000000`) |

### 12.3 Shipped island data — the serialized curve

`RdaConsole filedb` on `roman_island_medium_01.a7m` decodes `gamedata.data`. A `WorkAreaSlot`
instance (`guid 26668`, "Workareaslot Mountain") stores:

```xml
<BezierPath><Path>
  <Minimum>206.5 6.2668624 73.5</Minimum>
  <Maximum>208.88182 6.791659 73.52529</Maximum>
  <BezierCurve>
    <None><p>208.88182 6.5960474 73.52529</p><i>0.39697012 0.08746608 0.0042152405</i><o>-0.39697012 -0.08746608 -0.0042152405</o></None>
    <None><p>206.5 6.071251 73.5</p><i>0.39697012 0.08746608 0.0042152405</i><o>-0.39697012 -0.08746608 -0.0042152405</o></None>
  </BezierCurve>
</Path></BezierPath>
```

Two independent confirmations from this one object:

* **Tangent rule.** `(208.88182 − 206.5)/6 = 0.39697`, `(6.5960474 − 6.071251)/6 = 0.087466` and
  `(73.52529 − 73.5)/6 = 0.0042148` match `i`/`o` of both end points with `TangentScale = 1/6`. These
  are exactly the "next only" and "prev only" rows of §4.
* **Default skip.** No `TangentScale`, `SegmentMinimum`, `SegmentThreshold`, `Closed`, `PathColor`, `d`,
  `w` or `u0` tag is written.

The stored `Minimum`/`Maximum` equal the bounds of the `p` values in x and z, but not in y. The load path
recomputes them anyway (`0x142c907a0` → `0x14227e570`), so the stored y is probably stale (INFERRED).

Byte census of every `.a7m` member (173 bundle copies, 346 members, the project's
`tools/annore/rda_a7m_parse.py` imported unmodified): `BezierPath`/`BezierCurve`/`Minimum`/`Maximum`
occur in the `gamedata.data` of **142** bundles, `Path` in 142. `TangentScale`, `SegmentMinimum`,
`SegmentThreshold`, `PathColor` and `Closed` occur in **0**.

**Per-object decode of every island** (`bez_census.py`: `RdaConsole filedb` on all 145 `.a7m`, one
`<guid>…<BezierPath>` object at a time):

| measure | result |
|---|---|
| islands / islands with curves | 145 / **115** |
| BezierPath objects | **1,739**, with **12,967** points (`<None>` nodes) |
| points per curve (counting points that have `p`+`i`+`o`, 12,565) | 0: 224 curves, 1: 0, 2: 959, 3–20: 415, 21–99: 133, ≥100: 8 (max 469). The other 402 points have `p` but no `i`/`o`, consistent with zero tangents being skipped on write |
| tags inside | `p` 12,967; `i`/`o` 12,565; `w` 3,725; `u0` 3,721; `d` 1,296; `Path`/`Minimum`/`Maximum`/`BezierCurve` 1,739 each |
| tangent rule (§4, end points exact, interior by direction) | **12,539 match, 26 do not** — all 26 are two-point curves whose stored `i`/`o` do not fit their stored `p` (positions moved after the tangents were written; the load path recomputes them: tessellate → `0x14227e690`) |
| stored `Minimum`/`Maximum` = bounds of `p` | x/z 1,405 yes / 110 no; y 1,363 yes / 152 no (recomputed on load by `0x14227e570`) |

Owners, by asset GUID looked up in `assets.xml`:

| GUID | template / name | curves |
|---|---|---:|
| 150582 | `WorkAreaSlot` "Slot Egyptian Mountain Workarea" | 431 |
| 26668 | `WorkAreaSlot` "Workareaslot Mountain" | 275 |
| 27877 | `WorkAreaSlot` "Workareaslot Roman River" | 238 |
| 1003910 | `Coastline` | 232 |
| 26676 | `WorkAreaSlot` "Workareaslot Celtic Mountain" | 196 |
| 1001608 | `River` | 151 |
| 1001607 | `Lake` | 115 |
| 81438 | `ThirdpartyIslandFeedbackArea` | 50 |
| 32617 | `Coastline` "Coastline_StartCoast" | 27 |
| 1001475 | `BezierPath` | 24 |

The point fields `d`, `w` and `u0` do carry non-default values (OBSERVED in `roman_island_medium_01`):

| tag | sample values | looks like |
|---|---|---|
| `d` | `0 -1`, `0.70710677 0.70710677` | a unit 2-D vector |
| `w` | 0.79–4.31 | a positive scalar |
| `u0` | `1 5.831764 1`, `1 2.9690 3.9408` | a 3-vector |

**Which owners carry them** (per-object decode of five curve-rich islands: `roman_island_medium_01`,
`roman_island_extralarge_01`, `celtic_island_large_01`, `egypt_dlc_03_valley_medium_01`,
`roman_island_large_02`; `owner_tags.py`):

| tag | owners | values |
|---|---|---|
| `w`, `u0` | **only `River`** (GUID 1001608: 14 of 14 curves) | `w` 0.79–21.1 (419 samples); each `u0` component in 0–8 |
| `d` | **only `Coastline`** (1003910: 11 of 11; `Coastline_StartCoast` 32617: 3 of 3) | always unit length (85 samples, \|d\| = 1.0000), e.g. `1 0`, `-1 0`, `0.70710677 0.70710677` |
| none of the three | `WorkAreaSlot` (26668, 27877, 26676, 150582), `Lake` (1001607) | — |

**Code that reads them.** Searched: the whole curve block `0x14227dfb0`–`0x142281ffc` (62 functions,
`bn_function_list` range), the 23 C++ consumers of §12.1 and the `u0` chain below.

* **`u0` — CONFIRMED consumer.**
  - `0x142280350` finds the segment for a parameter (`0x14227f8c0` → `0x14a3cee00`,
    `0x14227f970` → `0x14a3cfcb0`). It then copies `[point+0x30]` (8 bytes) and `[point+0x38]`
    (4 bytes) of the two bracketing points, indexed with `imul rax,rax,0x3c` (`0x1422805e6`…`0x1422806b1`).
  - Its only caller, the sampler `0x143c68550` (call `0x143c6892b`), **lerps** them as `(1−t)·a + t·b`
    per component (`0x143c68968`–`0x143c6899d`). It then calls the direction evaluator `0x14227f480`
    and normalises only x/z (`0x143c689b3`–`0x143c689d2`), a horizontal heading.
  - Chain upwards: `0x143c68060` → `0x14317b290`, slot 66 of vtable `0x145775db0`, whose class name is
    obfuscated.
  - So `u0` is a per-point 3-vector interpolated linearly along the river. What it represents is not
    established.
* **Second search, by the divide-by-60.** Any loop that indexes the point vector divides by 60, which the
  compiler emits as `mov r64, 0x8888888888888889`. Ghidra `searchbytes "?? ?? 89 88 88 88 88 88 88 88"`
  over all of `Anno117.exe` gives **187 hits in 159 functions** (`.pdata` owners). All 159 were dumped from
  BN and filtered for point-indexed 8-byte reads of `+0x24` or float reads of `+0x2c`. Four candidates
  passed (`0x143c691d0`, `0x143b55d50`, `0x143e0a790`, `0x1439ce800`); none uses the point layout. Their
  `+0x2c` is a byte (`movzx eax, byte [rbp+0x2c]`), or the stride is `0xf0`. A reader that walks the vector
  with a pointer step (`add reg,0x3c`) is not covered by this search.
* **Who writes `d`/`w`/`u0`.** The C++ consumer `0x14346d480` adds points through the thunk `0x14227e330`
  (`0x14346dca8`, `0x14346dd45`), which passes zeros for the extras. The only other caller of the
  implementation `0x14227e3b0` is `0x140e84080` (six calls), next to the Luau binding code. So the shipped
  values come from scripts or the editor (INFERRED).
* **`d`, `w` — NOT FOUND** in the searched code. `GetApproximationPosition` `0x14a3c4d40` and
  `GetApproximationDirection` `0x14227f480` read the 24-byte approximation entries and
  `Maximum` (`+0x5c..+0x64`), not the point extras. `0x14227fa80`'s `+0x24`/`+0x2c` reads belong to a
  0x30-byte cubic-segment struct (four vec3), not to the point record. Their consumers presumably sit in
  the river/coastline code (INFERRED from the owners above).

## 13. Reference implementation (added 2026-11-10)

| file | role |
|---|---|
| `src/IslandEditor.Core/Paths/BezierPath.cs` | the reference implementation: `BezierPoint` (60-byte record) and `BezierPath` |
| `tests/IslandEditor.Tests/BezierPathTests.cs` | 12 tests pinning the proven behaviour |

Implemented from sections 3, 4 and 12: `Reset`, `AddPoint` (returns the index), `DeletePoint`, the
four-case `RecomputeTangents` with closed wrapping, `RecomputeBounds` (control-point box), `GetSegment`,
`Evaluate`, `EvaluateDirection` and `Length`. Every default is the engine's bit pattern
(0x3e2aaaab, 0x3dcccccd, 0x3a83126f, 0xffff00ff), asserted bit-for-bit in the tests.

**Validated against shipped data.** `ReproducesTheStoredTangentsOfAShippedIslandCurve` takes the two`p` positions of the section 12.3 WorkAreaSlot curve, recomputes the tangents, and matches the stored
`i`/`o` to 1e-5 — so the tangent rule is checked against the game's own numbers, not only against the
decompiler.

**A bug the tests caught.** My first version had the "prev only" case mirrored
(`in = (cur - prev)·s` instead of `(prev - cur)·s`). The straight-line length test failed at 10.6
instead of 10, because the last point's tangent then pointed away from the curve. Fixed, and the two
tests that encoded the rule were corrected with it.

**Deliberately not implemented:** the engine's flattening loop (`SegmentMinimum` + the global 0.001),
the `Path`/`BezierCurve` serializer (section 12.2), and the meaning of `d` / `w` / `u0` (section 12.3).
`Length` uses a documented reference sampling density and says so in its comment.

Test status: 12/12 for this file. The full suite is 398/399; the single failure is
`ShaderSourcesTests.EmbeddedShaderLoadsWithEntryPoints("Terrain.hlsl")`, a pre-existing mismatch —
`Terrain.hlsl` was edited 2026-11-09 21:58 and the test (dated 11-07) still expects six entry points.
It is unrelated to BezierPath and was left untouched.

### 13.1 The edit path, now provable from `callers` (2026-11-10)

Anno 117 was fully analysed in Binary Ninja (332,098 functions), which allowed `bn_function_callers`
for the first time. `0x14227e690` (the tangent update) has exactly **three** call sites, from **two**
functions:

```
0x14227e545, 0x14227e54f  <- 0x14227e4c0  DeletePoint   (direct, twice)
0x14227ec26              <- 0x14227ebb0  tessellator   (indirect, at approximation build)
```

**`AddPoint` is not a caller.** Its implementation `0x14227e3b0` calls, in order:

```
0x14227e465  sub_142280c80     grow/reallocate the point vector (UINT64_MAX/60 cap, section 2)
0x14227e470  sub_14a3c40f0     bounds recompute (Minimum/Maximum, section 3)
0x14227e487  sub_14227ebb0     tessellator -> tangent update at 0x14227ec26
```

So the engine's tangents are recomputed **transitively**, whenever an approximation is built, and
`DeletePoint` additionally recomputes directly. The reference implementation's eager
`RecomputeTangents()` inside `AddPoint` produces the same state by a different path — the observable
result (tangents and bounds after an append) is identical, which is what the shipped-curve test
checks. Recorded because "every edit recomputes" was an over-statement: it is *every approximation
build*, plus `DeletePoint`.
