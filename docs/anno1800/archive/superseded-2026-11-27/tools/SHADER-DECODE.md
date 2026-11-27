# Decoding the compiled shaders

Game: 1800        Topic: tools
Status: current
Last verified: 2026-11-02 (mtime)
Supersedes: -        Superseded by: -

Question: is there an existing decoder for Anno 1800's compiled effects, and can we read them as
human text?

Answer: **no Anno-specific decoder exists (as of 2026), but the general DXBC/DXIL tools do, and the
whole pipeline works.** The `.fxo` container is a FileDB v3 document, its shader blobs are ordinary
DXBC, and Microsoft's own tools turn them back into named assembly and HLSL.

## GitHub research

| Search | Result |
|---|---|
| `anno 1800 shader` (repositories) | **0** |
| `anno 2070 shader` (repositories) | **0** |
| `fxo shader` (repositories) | 2, both unrelated (SweetFX Oculus, Ragnarok Online 2 D3D9 `.fxo`) |
| `anno-mods/FileDBReader` → `FileFormats/` | 21 interpreters (`ctt`, `tmc`, `a7tinfo`, `map_Gamedata`, `Island_RD3D`, …), **none for `.fxo`** |
| `anno-mods/asset-extractor` | stops at RDA → XML / DDS / CFG; no shader path |
| `anno-mods/AssetViewer` | RDA reader + asset viewer; no shader decode |

So the Anno community decodes archives, documents, islands, models and maps — not shaders.

What **does** exist is general-purpose, and it is the right tool:

| Tool | What it does | Link |
|---|---|---|
| `fxc.exe /dumpbin` | DXBC (SM 5.x) → assembly + cbuffer layout | Windows SDK (installed here: 10.0.22621 / 10.0.26100) |
| `dxc.exe -dumpbin` | DXIL (SM 6.x) → disassembly | Windows SDK (installed here) |
| **YYadorigi/HLSL-Decompiler** | DXBC / DXIL / SPIR-V → **HLSL**, as a RenderDoc custom tool (`{input} -dxbc` / `-dxil`) | 113 stars |
| `javelinlinV2/HLSLDecompiler` | DXBC → HLSL, fork of the 3Dmigoto decompiler | — |
| `Kalmarv/iridia` | DXBC / DXIL / SM2-3 → naga → WGSL, can run on CPU | — |
| RenderDoc | capture the running game (DX11 or DX12), inspect PSO, bindings and shader text | — |

## The container: `.fxo` is FileDB v3

Read with the editor's own `FileDbDocument` (version 3 is already accepted). The tree:

```
EffectFile
  GlobalDefines/None            [Name, Value]
  LocalDefines/None             [Name]
  Shaders/None                  [Name, Values, Type, Type, NextType,
                                 SourceHash, ByteCodeSize, ByteCode]
  RenderStateBlocks/None        [Name]  + States/None [Type, Value]
  SamplerStateBlocks/None       [Name]  + States/None [Type, Value]
  LocalResourceConstants / GlobalResourceConstants
  LocalConstantBuffers / GlobalConstantBuffers / TemplateConstantBuffers
  Techniques/…                  Passes, VertexShader, PixelShader,
                                RenderTargets0..7, StateBlocks, ConstantBuffers
  RootSignature/…               RootSignatureName, RootFlags, TableType,
                                Ranges, Visibility, Register, Space,
                                ShaderRegister, RegisterSpace, ResourceStates
```

`ByteCode` is a DXBC blob. `SourceHash` links it to the `.fx`/`.fxh` source, `ByteCodeSize` is its
declared length. The define table is the exact `#define` set the variant was compiled with —
including `DIRECTX12` / `DIRECTX11`, so the DX11 and DX12 builds of the same effect are separate
entries.

## Proven output

`ShaderAudit` decoded `data/shaders/cache/1322b0ad…841c580b…8600c8cb….fxo` (882,408 B):

```
shaders    62
bytecode   732,848 B
stages     gs,ps,vs
defines    25
nodes      2,848
```

Defines: `AA_SAMPLES=8`, `DIRECTX12`, `DISABLE_EYE_ADAPTATION=1`, `DS_VERSION=51`,
`DX_VERSION=120`, `FX_VERSION=51`, `GS_VERSION=51`, `HDR_ENABLED`, `HS_VERSION=51`,
`MSAA_ENABLED=1`, `PREZ_NORMAL_RT_ENABLED`, `PS_VERSION=51`, `RD_FX_VERSION=0_131`,
`SHADER_AA_SAMPLES=2`, `SHADER_LEAN=1`, `SHADER_QUALITY=1`, `USE_COMPLEX_LIGHTING`,
`VS_VERSION=51`, `ds_max=ds_5_1`, `gs_max=gs_5_1`, `hs_max=hs_5_1`, `ps_max=ps_5_1`,
`vs_max=vs_5_1`, `SKINNING_ENABLED`, `ADJUST_TO_TERRAIN_HEIGHT`.

Shaders (first ten): `vsGhost`, `psGhostDepth`, `vsGhost`, `psGhostSolid`, `vsGhost`,
`gsGhostLines`, `psGhostLines`, `vsGhost`, `psDiffuseHighlight`, `vsConstructionShadow`.

`fxc /dumpbin` on `vsGhost` gives the buffer layout with real names and offsets:

```
cbuffer cbGhost {
  float4 cGhostParam0[4];   // Offset 0    Size 64 [unused]
  float4 cGhostParam1[4];   // Offset 64   Size 64
  float4 cGhostParam2[4];   // Offset 128  Size 64
  float4 cGhostParam3[4];   // Offset 192  Size 64
}
cbuffer cbCamera {
  float4 cCamPosition;      // Offset 0
  float4x4 cMtxViewProj;    // Offset 336
  …
}
```

All 62 blobs disassembled successfully (62/62) with `fxc`.

## The tool

`tools\ShaderAudit`:

```powershell
# catalogue every live .fxo (56,832 files) — effect, shader count, bytecode, stages, defines
ShaderAudit "<game folder>" --catalog --out docs\SHADER-CATALOG.md

# decode one effect: effect.txt + shaders/NN_name.dxbc + NN_name.asm
ShaderAudit "<game folder>" --dump "data/shaders/cache/<hash>_<hash>_<hash>.fxo" <outDir>
ShaderAudit --file <effect.fxo> --dump <outDir>
```

For HLSL rather than assembly, feed the extracted `.dxbc` to `HLSL-Decompiler -dxbc`, or capture
the running game in RenderDoc and add it as a custom tool. `fxc`/`dxc` stay the ground truth: they
are the compiler's own output, so a decompiler can be checked against them.

## What this unlocks

| Value | Where it comes from |
|---|---|
| constant-buffer names, offsets, sizes | `fxc /dumpbin` (RDEF) |
| which defines a variant was built with | `.fxo` `GlobalDefines` / `LocalDefines` |
| shader stage and entry point | `.fxo` `Shaders/None/Name` |
| DX12 root signature, registers, spaces, resource states | `.fxo` `RootSignature` |
| render / sampler state per pass | `.fxo` `RenderStateBlocks`, `Techniques` |
| exact instructions | `fxc` / `dxc` disassembly |
| HLSL source shape | `HLSL-Decompiler` |

That is the missing piece for `Dx12Shader`: the PSO layout and the cbuffer contract can now be read
from the game instead of guessed.
