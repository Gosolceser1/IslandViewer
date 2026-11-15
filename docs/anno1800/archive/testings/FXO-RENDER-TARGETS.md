# Where `.fxo` declares render targets (and where it does not declare formats)

Game: 1800        Topic: archive
Status: historical
Last verified: 2026-11-03 (mtime)
Supersedes: -        Superseded by: -

Measured on a shipped effect document, not decompiled:

```
--extract <game> "data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_841c580b28ff881fc755537f46559adc_8600c8cb1d41881ec04734a0d6ce92c8.fxo" big.fxo
882,408 B
```

## The declaration

Each technique carries **8** render-target slots:

```
EffectFile/Techniques/None/RenderTargets0   [Type(11), Predefined(11)]
EffectFile/Techniques/None/RenderTargets1   [Type(14)]
…
EffectFile/Techniques/None/RenderTargets7   [Type(14)]
```

Values, read with the fixed `--doc-attrs`:

```
-- node 0  EffectFile/Techniques/None/RenderTargets0  (2 attribute(s))
   Type        len 11   RTT_DEFAULT
   Predefined  len 11   RTT_DEFAULT
-- node 3  EffectFile/Techniques/None/RenderTargets0  (2 attribute(s))
   Type        len 11   RTT_DEFAULT
   Predefined  len 10   RTT_SHADOW
```

So a render target is declared as a **`RTT_*` name string**, in two attributes:

| attribute | content |
|---|---|
| `Type` | the target kind — here the `RTT_*` name itself |
| `Predefined` | the predefined target name, e.g. `RTT_DEFAULT`, `RTT_SHADOW` |

`RTT_*` → index is the `char*[29]` at `0x145f04be0` recovered earlier
(`RTT_BACKBUFFER`=0 … `RTT_UNKNOWN`=28), so the name in the document resolves to the engine's index.

## The format is not here

A full scan of every attribute name in the 882 KB document yields 38 distinct names:

```
BindGlobalDescriptorTable  ByteCode  ByteCodeSize  ContainsGlobalDescTable  Count
Dimension  Name  NextType  None  NumGlobalConstantsCB  NumGlobalConstantsSR
Predefined  Qualifier  RangeCount  RangeIndex  RangeOffset  Ranges  Register
RegisterSpace  ResourceBindFlag  ResourceStates  RootFlags  RootSignatureName
ShaderRegister  Shared  Size  SourceHash  Space  StateBlockName0  TableIndex
TableOffset  TableType  Topology  Type  UniformParameterValues  Value  Values  Visibility
```

**There is no `Format`, `Width`, `Height`, `Sample`, `Mip` or `Clear` attribute anywhere** in the
effect document. `Size` belongs to `Constants/Desc`, not to a render target.

## What this rules out

| hypothesis | verdict |
|---|---|
| formats are in the `.fxo` | **ruled out** — no such attribute exists |
| formats are in a `rendertarget*.xml` config | **ruled out** — no shipped path contains `rendertarget`, `render_target`, `RTT_` or `targets.xml` |
| formats are in a descriptor table in the EXE | **ruled out** by `RD3D-TARGETS.md` (no descriptor table; only readers of the RTT table are parser/serialiser/debug) |

So the remaining place is the **per-pass state setup** — `CEffectFilePass12::SetupRenderTargetFormats`
(`0x141d4c010`) and the pass binder (`0x141cdd150` family). A dedicated agent is on that
(`RD3D-PASSBIND.md`). This note does not claim an answer; it removes three wrong ones.

## Tooling fix that made this readable

`--doc-attrs` used `FileDbDocument.Attributes(path)`, which cannot see repeated element names — and
every item in these documents is named `None`, so it returned `0 attribute(s)` for paths that
`--doc-tree` clearly showed had attributes. It now walks `Nodes()` and matches on `node.Path`, so it
prints every occurrence:

```
-- node 0  EffectFile/Techniques/None/RenderTargets0  (2 attribute(s))
   Type  len 11  RTT_DEFAULT
```

That is why the render-target values were readable at all.

## How to reproduce

```
--extract <game> "<fxo path>" big.fxo
--doc-tree  big.fxo
--doc-attrs big.fxo "EffectFile/Techniques/None/RenderTargets0"
```

## Schema correction (from `RD3D-FXO-SCHEMA.md`)

The decompiled serialiser gives the exact slot layout, and it refines the "no format anywhere"
statement above:

```
RenderTargets slot, 40 bytes (FUN_141f31e80):
  +0x00  Type            serialised through the RTT table (Type=1 -> "RTT_DEFAULT")
  +0x04  Predefined      OR  DynamicColor0..7 (+0x04..+0x20) + DynamicDepth (+0x24)
```

So there **is** a place a pixel format can appear — but only in the **dynamic** branch, where
`DynamicColor0..7` and `DynamicDepth` hold `EFormat` **names** from the 46-entry table at
`0x145f04a70` (1=`D16`, 2=`D24S8`, 3=`D32FS8`, 4=`D32F`, 29=`R32G32B32A32F`, 45=`NULL`).

For a **predefined** target (`Predefined = "RTT_*"`) the slot is a closed 40-byte record with **no**
format, size, mip, sample or clear field — 11 attribute writers total, all accounted for. That is
the case in the 882 KB document examined above, which is why the attribute scan found no `Format`.

Also corrected: `FUN_141e30890` is the **technique** serialiser, not a format lookup, and its
`FUN_14009c2d0` call is only the `Name` string read (`u16` → string table).

Consequence: predefined-target formats must come from the **PSO cache**
(`D3D12_GRAPHICS_PIPELINE_STATE_DESC.RTVFormats[8]` / `DSVFormat`), not from the effect document.
