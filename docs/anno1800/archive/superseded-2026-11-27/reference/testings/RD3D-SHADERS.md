# rd3d shader / effect-file / post-processing layer — Ghidra dossier

Game: 1800        Topic: reference
Status: current
Last verified: 2026-11-02 (doc)
Supersedes: -        Superseded by: -

Date: 2026-11-02
Binary: `C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\Bin\Win64\Anno1800.exe`
MD5 `0b7edc7a7b1e1ce32ead3745c2cac177`, PE, `x86:LE:64`, image base `0x140000000`
Ghidra 12.2 headless, project `ghproj_shaders` (program `Anno1800.exe`), `-readOnly`, `-noanalysis`
Scripts: `DecompS.java` (decompile + referenced literals), `AsciiFind.java`, `CallScan.java`,
`Trace.java`, `Ctx.java`, `Bytes.java`, `Strings.java`, `PtrTo4.java`

Raw verbatim decompilations: `RD3D-SHADER-DECOMPILED.txt` (62 functions,
`===== FUNCTION AT <addr> =====` blocks, unedited Ghidra C).

Scope: shaders, effect-file passes, render-pass IO, post-processing only. `CDevice3D12`,
`CTerrainIsland`, `CSessionTerrain` and the 26 renderers were **not** decompiled here; they are
referenced only where a call site in the shader layer needs them.

---

## 0. How the names were established

The binary has no usable MSVC RTTI (the 28,122 `.?AV` strings are short IDs such as `.?AVBAB`),
so every class/method name below comes from one of three kinds of evidence, and is labelled
accordingly:

| evidence | meaning | marker |
|---|---|---|
| a logged `"rd3d::Class::Method"` literal referenced by the function | engine's own `__FUNCTION__` tag | **named** |
| `"…\Source\Components\RenderEngine\…\File.cpp"` literal + `line` stored into the log record | translation unit the function was compiled in | **file-attributed** |
| vtable slot / call-graph position / structural role | inferred, no literal | **inferred** |

`AsciiFind` was used to find the literals and their RIP-relative references, `CallScan` for the
direct-`call` callers, `Trace` for the exact instruction stream where the decompiler's variable
merging was ambiguous.

Only **one** logging site exists per translation unit, so the number of *named* methods is small
(14). Everything else is recovered structurally and marked as such.

---

## 1. Function table

`called-from` is the direct `call` site(s) found by `CallScan`, or the vtable that holds the
address (`PtrTo4` + vtable dump).

| address | class::method | called-from | notes |
|---|---|---|---|
| `0x141c3db80` | **`rd3d::CRenderEngine::DefineRenderPassIO`** | `0x141c398e0` ×149 | appends a 0x40-byte render-pass IO record |
| `0x141c3f7b0` | **`rd3d::CRenderEngine::Create`** | `0x141c42600`? (engine bootstrap) | creates renderers → pass table → RT/IO table |
| `0x141c40930` | **`rd3d::CRenderEngine::TestDevice`** | device bootstrap | retries `EssentialsLoaded` with 1 s sleep |
| `0x141c40ce0` | **`rd3d::CRenderEngine::BeginFrame`** | frame loop | walks pass objects, dispatches effect passes |
| `0x141d4ba70` | **`rd3d::CEffectFilePass12::CreateGraphicsPipelineStateObject`** | `0x141d4b620` | PSO cache key = FNV-1a over 5 shader blobs + state |
| `0x141d4d2a0` | **`rd3d::CEffectFilePass12::DebugCheckRenderTargetFormat`** | `0x141d4b4b0` | compares bound RT formats against `EFormat`→DXGI table |
| `0x141d5a0d0` | **`rd3d::CShaderManager12::GetD3DRootSignature`** | `0x141d63cc0` | root-signature hash + cache + `D3D12SerializeRootSignature` |
| `0x141e9a040` | **`rd3d::CShaderManager::InitDirectories`** | `0x141e97d00` | `data/shaders/`, effect root dir, precompiled shader path |
| `0x141eeafe0` | **`rd3d::CPostSequenceCompiler::GetGlobalTexture`** | `0x141ee5940`, `0x141ee5b90` | resolves `g_*` globals; `>g_Result<` ping-pong check |
| `0x141eecb50` | **`rd3d::CPostSequenceCompiler::ParseDefinesString`** | `0x141eebef0` | parses the `"DEFINE=VAL …"` quote of a `shade` call |
| `0x141eed980` | **`rd3d::CPostSequenceCompiler::MarkError`** | 9 sites | error reporting for the sequence compiler |
| `0x141eef780` | **`rd3d::CPostSequenceLexer::MarkError`** | `0x141eee480`, `0x141eef560` | lexer errors |
| `0x141ef21c0` | **`rd3d::CPostSequenceParser::MarkError`** | `0x141ef01d0`, `0x141ef05c0`, `0x141ef0840`, `0x141ef11e0` | parser errors |
| `0x141ef23c0` | **`rd3d::CPostSequenceParser::MarkError`** | `0x141ef1bd0` | second error path (block close) |
| `0x141c37c30` | `CRenderEngine` renderer factory *(file-attributed, RenderEngine.cpp)* | `0x141c3f7b0` | 26 renderer objects, pass id → vtable |
| `0x141c389b0` | `CRenderEngine` render-pass **table** builder *(file-attributed)* | `0x141c3f7b0` | 70 `AddRenderPass(passId, material, cb, name)` calls |
| `0x141c398e0` | `CRenderEngine` **global RT + per-pass IO** declaration *(file-attributed)* | `0x141c3f7b0` | 75 named targets, 149 `DefineRenderPassIO` calls |
| `0x141d4b370` | `CEffectFilePass12` deleting destructor *(inferred, vtable[0])* | vtable `0x1451f3a68` | object size `0x370` |
| `0x141d4b3d0` | `CEffectFilePass12` destructor *(vtable[1])* | vtable | |
| `0x141d4b3f0` | `CEffectFilePass12` thunk → `0x141e2ad90` *(vtable[2])* | vtable | base-class slot |
| `0x141d4b400` | `CEffectFilePass12::Initialize` *(vtable[3])* | vtable | stores owner at +8, releases 6 shader blobs, `CreatePSOs` |
| `0x141d4b480` | `CEffectFilePass12::IsReady` *(vtable[4])* | vtable | all 8 PSO slots non-null and `+0x54` clear |
| `0x141d4b4b0` | `CEffectFilePass12::SetStateBlock` *(vtable[5])* | vtable | picks PSO for state block, binds, `DebugCheckRenderTargetFormat` |
| `0x141d4b5f0` | `CEffectFilePass12` release *(vtable[6])* | vtable | |
| `0x141d291b0` | `CEffectFilePass12` notify *(vtable[7])* | vtable | indirect jump through `+0x328` |
| `0x141e2b030` | `CEffectFilePass12` technique/pass deserializer *(vtable[10])* | vtable | FileDB tags `Name`, `PrecompiledShaderFileName`, `SourceHash`, `StateBlocks`, `StateBlockName0`, `UniformParameterValues`, `NextType` |
| `0x141d4b610` | `CEffectFilePass12` thunk → `0x141d4b620` *(vtable[11])* | vtable | |
| `0x141d4b620` | `CEffectFilePass12::CreatePSOs` *(inferred)* | `0x141d4b400`, thunk | 8 state blocks → 8 PSOs at `+0x330` |
| `0x141d4b880` | `CEffectFilePass12::ReleasePSOs` *(inferred)* | dtor, `0x141d4b3d0` | refcount-- per PSO slot |
| `0x141d4c010` | `CEffectFilePass12::SetupRenderTargetFormats` *(inferred)* | `0x141d4ba70` | writes `NumRenderTargets`, `RTVFormats[8]`, `DSVFormat`, `SampleDesc` |
| `0x141d4c330` | `CEffectFilePass12::SetupRenderState` *(inferred)* | `0x141d4ba70` | defaults + state-id switch 1…0x21 |
| `0x141d4cdc0` | `CEffectFilePass12::GetVertexSemantics` *(inferred)* | `0x141d4d050` | |
| `0x141d4d050` | `CEffectFilePass12::BuildInputLayout` *(inferred)* | `0x141d4ba70` | → `D3D12_INPUT_ELEMENT_DESC` (0x20) array |
| `0x141d51bc0` | PSO cache get-or-create *(inferred)* | `0x141d4b620` | FNV-1a over desc + hashes |
| `0x141d53710` | PSO create *(inferred)* | `0x141d51bc0` | cached-PSO blob, `ID3D12Device::CreateGraphicsPipelineState` (vtbl+0x58) |
| `0x141d53950` | PSO cache invalidate *(inferred)* | `0x141d53710` failure | |
| `0x141d53aa0` | cached-PSO blob loader *(inferred)* | `0x141d53710` | |
| `0x141d63cc0` | root-signature builder *(inferred; ShaderManager12 TU)* | `0x141d5a0d0` caller | effect root-sig decl → `D3D12_ROOT_PARAMETER[0x20]` |
| `0x141e2aed0` | effect-pass base helper *(inferred)* | `0x141d4b4b0` | returns "shader-program usable" flag |
| `0x141e68960` | `CShaderManager` cbuffer resolve `cbPerFrame`/`cbCamera` *(inferred)* | frame setup | name lookup over 3 effect CB vectors |
| `0x141d1d620` | `cbPerContext` cache *(inferred)* | per-context setup | caches at `+0x148`, valid flag `+0x140` |
| `0x141e7bdb0` | `cbMaterial` resolve *(inferred)* | material setup | |
| `0x141e7c1a0` | `cbMaterial`→`bMaterial` alias match *(inferred)* | material setup | prefix map, 0x38-stride table |
| `0x141de41e0` | `cbTerrainRenderParams`/`cbTerrainNode` + terrain textures *(inferred)* | terrain draw | also binds `cBaked*TexArray`, `cNode*Map` |
| `0x141ee93f0` | post-sequence **compile** (statements → passes) *(inferred)* | post-effect setup | `rendertarget`, `input`, MRT-count limits |
| `0x141ee9ef0` | post-sequence block dispatch *(inferred)* | `0x141ee93f0` | `timeQuery`, `setTexture`, `execute`, "Unknown BlockType." |
| `0x141eea1e0` | post-sequence `setTexture` *(inferred)* | `0x141ee9ef0` | emits `cTexture%i` |
| `0x141eea7c0` | post-sequence `new` (render-target creation) *(inferred)* | `0x141ee9ef0` | `RF_*` colour format argument |
| `0x141eebc10` | post-sequence assignment *(inferred)* | `0x141ee9ef0` | only `shade` / `execute` implemented |
| `0x141eebef0` | post-sequence `shade` *(inferred)* | `0x141eebc10` | technique number + defines quote |
| `0x141eec500` | post-sequence `execute` *(inferred)* | `0x141eebc10` | compute dispatch into a target |
| `0x141eee2f0` | post-sequence lvalue → render target *(inferred)* | `0x141eebc10` | |
| `0x141eee480` | post-sequence **lexer** *(inferred)* | sequence compile | directives, `[i]` indices 0…9, quotes |
| `0x141eef560` | post-sequence number lexer *(inferred)* | lexer | |
| `0x141ef01d0` | post-sequence expect-token *(inferred)* | parser | |
| `0x141ef05c0` | post-sequence `if (var)` / `if (!var)` *(inferred)* | parser | |
| `0x141ef0840` | post-sequence rvalue *(inferred)* | parser | |
| `0x141ef11e0` | post-sequence statement / `{ }` block *(inferred)* | parser | |
| `0x141ef1bd0` | post-sequence block close *(inferred)* | parser | "Did not close Block:" |
| `0x141e97d00` | `CShaderManager` init-directories trampoline *(inferred)* | engine init | calls `0x141e9a040` |

`0x14006b010` occupies vtable slots [8] and [9] of `CEffectFilePass12` — a shared stub, not
decompiled.

---

## 2. `CRenderEngine::DefineRenderPassIO` — the IO record

`FUN_141c3db80`, body `0x141c3db80..0x141c3dcc5` (326 bytes). Verbatim:

```c
void FUN_141c3db80(longlong param_1,int param_2,int *param_3,undefined4 param_4,undefined4 param_5,
                  undefined4 param_6,undefined8 param_7,undefined8 param_8,undefined4 param_9)
{
  uVar4 = uStack_14;
  if (((ulonglong)(longlong)param_2 <
       (ulonglong)(*(longlong *)(param_1 + 0x350) - *(longlong *)(param_1 + 0x348) >> 3)) &&
     (lVar2 = *(longlong *)(*(longlong *)(param_1 + 0x348) + (longlong)param_2 * 8), lVar2 != 0)) {
    iStack_48 = *param_3;
    iStack_44 = param_3[1];
    iStack_40 = (int)*(longlong *)(param_3 + 2);
    iStack_3c = param_3[3];
    piVar3 = *(int **)(lVar2 + 0xe0);
    for (piVar5 = *(int **)(lVar2 + 0xd8);
        (piVar5 != piVar3 &&
        (((iVar1 = *piVar5, iVar1 != iStack_48 ||
          ((((iVar1 != 0 && (iVar1 != 1)) && (iVar1 != 2)) && ((iVar1 != 3 && (iVar1 != 4)))))) ||
         (*(longlong *)(piVar5 + 2) != *(longlong *)(param_3 + 2))))); piVar5 = piVar5 + 0x10) {
    }
    uStack_34 = param_5;
    uStack_30 = param_6;
    uStack_28 = param_7;
    pcStack_20 = "rd3d::CRenderEngine::DefineRenderPassIO";
    uStack_18 = param_9;
    uStack_14 = uStack_14 & 0xffffff00;
    uStack_10 = 3;
    uStack_c = 3;
    if (piVar3 != *(int **)(lVar2 + 0xe8)) {
      *piVar3 = iStack_48;
      piVar3[1] = iStack_44;
      piVar3[2] = iStack_40;
      piVar3[3] = iStack_3c;
      *(ulonglong *)(piVar3 + 4) = CONCAT44(param_5,param_4);
      *(ulonglong *)(piVar3 + 6) = CONCAT44(uStack_2c,param_6);
      *(undefined8 *)(piVar3 + 8) = param_7;
      *(char **)(piVar3 + 10) = "rd3d::CRenderEngine::DefineRenderPassIO";
      *(ulonglong *)(piVar3 + 0xc) = CONCAT44(uVar4,param_9) & 0xffffff00ffffffff;
      piVar3[0xe] = 3;
      piVar3[0xf] = 3;
      *(longlong *)(lVar2 + 0xe0) = *(longlong *)(lVar2 + 0xe0) + 0x40;
      return;
    }
    uStack_38 = param_4;
    FUN_140c29410((undefined8 *)(lVar2 + 0xd8),piVar3,&iStack_48);
  }
  return;
}
```

Semantics, all from the body above:

* `param_1` = engine object; `param_1+0x348 .. +0x350` is a `vector<RenderPassObject*>` of stride 8.
* `param_2` = **render-pass id**, used as the index into that vector. Out-of-range or null → the
  call is silently dropped.
* Each pass object holds a `vector<IORecord>` at `+0xd8` (begin), `+0xe0` (end/cursor), `+0xe8`
  (capacity). Records are `0x40` bytes.
* **Dedup key** = (`desc[0]` when it is 0…4, the 8 bytes at `desc+8`). If a record with the same key
  exists the new one is not appended.

### 2.1 `IORecord` layout (0x40 bytes)

| off | type | written from | meaning |
|---|---|---|---|
| `+0x00` | u32 | `desc[0]` | descriptor word 0 |
| `+0x04` | u32 | `desc[1]` | descriptor word 1 |
| `+0x08` | u32 | `desc[2]` | descriptor word 2 |
| `+0x0c` | u32 | `desc[3]` | descriptor word 3 |
| `+0x10` | u32 | arg 4 (`R9D`) | value set `{0,2,3,4}` — unresolved (see NOT FOUND) |
| `+0x14` | u32 | arg 5 (`[rsp+0x20]`) | value set `{4,5,8,0x15,0x16}` — unresolved |
| `+0x18` | u32 | arg 6 (`[rsp+0x28]`) | slot / MRT index, observed `{0,1,2,4,6}` |
| `+0x1c` | u32 | — | never written (padding) |
| `+0x20` | `char*` | arg 7 | **target name** (the engine's own string) |
| `+0x28` | `char*` | constant | `"rd3d::CRenderEngine::DefineRenderPassIO"` |
| `+0x30` | u32 | arg 9 | source line of the declaration (`0x27f` = 639 for the first call) |
| `+0x34` | u32 | — | masked out (`& 0xffffff00…`) |
| `+0x38` | u32 | constant | `3` |
| `+0x3c` | u32 | constant | `3` |

`desc` is a 16-byte value passed **by pointer** (`R8`). At the call site it is a stack slot copied
from a saved `XMM` register (`MOVDQA [rbp+0xd0], XMM10`), i.e. the four words are assembled once per
target and re-used. Example, `Trace` at the first call (`0x141c3a244`):

```
141c3a23c  MOV dword ptr [RSP + 0x20],0x15     ; arg5
141c3a244  CALL 0x141c3db80                    ; modelMatrices
141c3a251  LEA R14,[0x1451e3db0]  ["clothSimVertexSB"]
141c3a261  MOV dword ptr [RSP + 0x40],0x27f    ; arg9 = line 639
141c3a269  MOV qword ptr [RSP + 0x30],R14      ; arg7 = name
141c3a275  MOV dword ptr [RSP + 0x28],0x1      ; arg6
141c3a27d  LEA EDX,[R12 + 0xb]                 ; arg2 = 0xb
141c3a282  XOR R9D,R9D                         ; arg4 = 0
141c3a285  MOV dword ptr [RSP + 0x20],0x15     ; arg5
```

The four descriptor words themselves could not be resolved (see NOT FOUND §9.2). What is proven is
that **the same (arg4,arg5,arg6) triple is used for different formats** — e.g. `defaultColor` and
`shadowMapDepth` are both declared `(3, 4, 0)` in pass 2 — therefore the format is *not* in those
three arguments.

---

## 3. The render-pass graph

Three functions, called in this order from `CRenderEngine::Create`:

```
FUN_141c3f7b0  CRenderEngine::Create
  FUN_141c37c30   create the 26 renderers (pass id -> vtable)
  FUN_141c389b0   register the 70 render passes, in pipeline order
  FUN_141c398e0   declare the 75 global render targets and the 149 per-pass IO records
```

### 3.1 Pass table — `FUN_141c389b0`

Signature of the registration helper (`FUN_141c3d9f0`), derived from 68 call sites:

```
AddRenderPass(engine, passId, materialId, callback, char const* name)
```

The call order is the frame order. `passId` groups passes into phases; `materialId` selects the
material/renderer that draws them.

| # | passId | material | pass name | callback |
|---:|---:|---:|---|---|
| 1 | `0xe` | 2 | Dynamic vegetation generation | `_guard_check_icall` (none) |
| 2 | `0xb` | 1 | Terrain (Z Pre-Pass) | `0x141c39320` |
| 3 | `0xb` | 3 | Streets (Z Pre-Pass) | `0x141c39330` |
| 4 | `0xb` | 4 | Decals (Z Pre-Pass) | `0x141c39340` |
| 5 | `0xb` | 0 | CutOut (Z Pre-Pass) | `0x141c39350` |
| 6 | `0xb` | 0 | Model (Z Pre-Pass) | `0x141c39360` |
| 7 | `0xb` | 2 | Props (Z Pre-Pass) | `0x141c39370` |
| 8 | `0xd` | 0x18 | SDSM Screen-Space Analysis | `0x141c39380` |
| 9 | `9` | 10 | Wave Particles | `0x141c39390` |
| 10 | `10` | 0 | Model SSR (Z Pre-Pass) | `0x141c393a0` |
| 11 | `10` | 0 | Model SSR | `0x141c393b0` |
| 12 | `10` | 9 | Inland Water SSR | `0x141c393c0` |
| 13 | `0x12` | 8 | Water FFT simulation | `0x141c393d0` |
| 14 | `0x12` | 8 | Physical waves simulation | `0x141c393e0` |
| 15 | `0x12` | 7 | SSAO | `0x141c393f0` |
| 16-22 | `4`,`5`,`6`,`7` | 1,0,5,0x12,0x10,0,2 | Terrain Shadow / CutOut Shadow / Cloth Shadow / Physics Shadow / Ghost Shadows / Model Shadow / Props Shadow — **repeated once per shadow partition (4 partitions)** | `0x141c39400…` |
| 23 | `8` | 0 | Model Reflection | `0x141c394e0` |
| 24 | `8` | 2 | Prop Reflection | `0x141c394f0` |
| 25 | `8` | 1 | Terrain Reflection | `0x141c39500` |
| 26 | `8` | 5 | Cloth Reflection | `0x141c39530` |
| 27 | `8` | 10 | Particle Reflection | `0x141c39540` |
| 28 | `2` | 1 | Terrain | `0x141c39550` |
| 29 | `2` | 4 | Decals before Streets | `0x141c39590` |
| 30 | `2` | 3 | Streets | `0x141c395a0` |
| 31 | `2` | 4 | Decals after Streets | `0x141c395b0` |
| 32 | `2` | 0xf | Debug | `0x141c395c0` |
| 33 | `2` | 0 | Models | `0x141c395e0` |
| 34 | `2` | 2 | Props | `0x141c395f0` |
| 35 | `2` | 5 | Cloth | `0x141c39600` |
| 36 | `2` | 0x19 | Distance Cluster | `0x141c39610` |
| 37 | `2` | 0x16 | Underwater | `0x141c39620` |
| 38 | `2` | 0x12 | Physics | `0x141c39630` |
| 39 | `2` | 0x10 | Opaque Ghost Effects | `0x141c39640` |
| 40 | `2` | 0xb | Sky (after opaque) | `0x141c39680` |
| 41 | `2` | 0 | Transparent Models before Water | `0x141c39690` |
| 42 | `2` | 10 | Early Particles | `0x141c396a0` |
| 43 | `2` | 0x14 | Opaque Arrows (e.g. under-water) | `0x141c396b0` |
| 44 | `2` | 0xc | Copy Default | `0x141c396e0` |
| 45 | `16` | 8 | Ocean water rendering | `0x141c396f0` |
| 46 | `3` | 9 | Render Inland Waters | `0x141c39700` |
| 47 | `3` | 0 | Transparent Models | `0x141c39710` |
| 48 | `3` | 2 | Transparent Props | `0x141c39720` |
| 49 | `3` | 5 | Transparent Cloth | `0x141c39730` |
| 50 | `3` | 0x12 | Transparent Physics | `0x141c39740` |
| 51 | `3` | 0xe | Transparent Light Volumes | `0x141c39750` |
| 52 | `3` | 0xc | Bind ReadOnly Depth | `0x141c39760` |
| 53 | `3` | 8 | Render Water Effects | `0x141c39770` |
| 54 | `3` | 0x15 | Transparent Environment | `0x141c39780` |
| 55 | `3` | 10 | Particles After Transparent | `0x141c39790` |
| 56 | `3` | 0xc | Unbind ReadOnly Depth | `0x141c397a0` |
| 57 | `3` | 0x10 | Ghost Transparent | `0x141c397b0` |
| 58 | `3` | 0x14 | Misc (Arrows etc.) | `0x141c397c0` |
| 59 | `3` | 0xf | Transparent Debug | `0x141c397d0` |
| 60 | `3` | 0x13 | BorderLine | `0x141c39800` |
| 61 | `3` | 0x17 | Undiscovered | `0x141c39810` |
| 62 | `3` | 0xe | Light Lens-Flares | `0x141c39820` |
| 63 | `3` | 0x15 | CloudLayer, Rain & Snow etc. | `0x141c39830` |
| 64 | `1` | 0xc | Post Effects | `0x141c39880` |
| 65 | `1` | 0x11 | Phoenix | `0x141c39890` |
| 66 | `1` | 0xd | ImGui | `0x141c398a0` / `_guard_check_icall` |
| 67 | `1` | 0xd | ImGui (second registration) | — |
| 68 | `1` | 0xc | Post-GUI Post Effects | `0x141c398b0` |
| 69 | `1` | 0x18 | Copy Depth After Transparent | `0x141c398c0` |
| 70 | `1` | 0xe | Copy SSR Source Targets | `0x141c398d0` |

(The 7 shadow passes × 4 partitions = 28 registrations, so the 70 source-level calls expand to
70 + 21 = 91 registered passes.)

### 3.2 Pass-phase ids (derived from the two tables, cross-checked)

The same id space is used by `AddRenderPass` (2nd arg) and `DefineRenderPassIO` (2nd arg):

| id | phase | evidence |
|---:|---|---|
| `1` | post / present | "Post Effects", "Phoenix", "ImGui", "Post-GUI Post Effects", "Copy Depth After Transparent", "Copy SSR Source Targets"; IO = `intermediate0/1`, `postCAS*`, `postSeqMRT0..8`, `finalMRT` |
| `2` | opaque main | "Models", "Props", "Terrain", "Streets", "Sky (after opaque)", "Copy Default"; IO = `defaultColor`, `defaultDepth`, `ssaoZTex1`, `shadowMapDepth` |
| `3` | transparent | "Transparent Models/Props/Cloth/Physics/Environment", "Render Water Effects", "Light Lens-Flares"; IO = `defaultColorCopy`, `defaultDepthCopy`, `ssrMain`, `scattVolume*`, rain particles |
| `4`-`7` | shadow partitions (4×, SDSM) | the `iVar3 = 4 … 7` loop; IO = `shadowInfo`, `shadowMapDepth`, `modelMatrices`, `clothSimVertexSB` |
| `8` | reflection | "Model/Prop/Terrain/Cloth/Particle Reflection"; IO = `waterReflect`, `tmpWaterReflect`, `shadowInfo` |
| `9` | wave particles | "Wave Particles"; IO = `particlePerConfig*`, `physWavesCur/Norm` |
| `0xa` | SSR | "Model SSR (Z Pre-Pass)", "Model SSR", "Inland Water SSR"; IO = `ssrMain`, `ssrBlur0`, `ssrCopy`, `ssrBlurLastFrame`, `ssrBlurCurFrame` |
| `0xb` | Z pre-pass | the six "(Z Pre-Pass)" passes; IO = `defaultDepth`, `defaultNormals`, `modelMatrices`, `clothSimVertexSB` |
| `0xd` | SDSM screen-space analysis | "SDSM Screen-Space Analysis"; IO = `defaultDepth`, `depthAfterTransparent`, `shadowInfo*` |
| `0xe` | vegetation generation | "Dynamic vegetation generation" |
| `0x10` | ocean / water | "Ocean water rendering"; IO = `waveHeights0/1`, `waveHeightsStaging`, `skyCubeMap`, `defaultColorCopy`, `defaultDepthCopy`, `waterReflect` |
| `0x12` | compute dispatch | "Water FFT simulation", "Physical waves simulation", "SSAO"; IO = `fftH0`, `fftOmega`, `fftHt`, `fftTemp`, `fftDxyz`, `fftGradients0/1`, `physWavesNext`, `ssaoViewDepth`, `ssaoQuarter*`, `ssaoZTex0/1` |

### 3.3 Global render targets — `FUN_141c398e0`

75 distinct target names appear as `char*` arguments in this function (in this order):

```
modelMatrices, clothSimVertexSB, defaultDepth, defaultNormals, depthAfterTransparent,
shadowInfoLastFrame, shadowInfoTemp, shadowInfo, particlePerConfigData, particlePerConfig,
particlePerDrawCall, physWavesCur, physWavesNorm, ssrBlurLastFrame, ssrCopy, ssrBlur0, ssrMain,
ssrBlurCurFrame, fftH0, fftOmega, fftHt, fftTemp, fftDxyz, fftLargeWaveDisplCompute,
fftGradients0, fftGradients1, fftLargeWaveDisplRead, physWavesNext, ssaoViewDepth,
ssaoQuarterViewDepth, ssaoQuarterAO, ssaoZTex0, ssaoZTex1, shadowMapDepth,
modelGpuCullInput[i], modelGpuCullInputDrawArgs[i], modelGpuCullOutput[i],
modelGpuCullDrawArgs[i], propGpuCullInput[i], propGpuCullInputDrawArgs[i],
propGpuCullOutput[i], propGpuCullDrawArgs[i], tmpWaterReflect, waterReflect, defaultColor,
defaultColorCopy, defaultDepthCopy, skyCubeMap, waveHeights0, waveHeights1, waveHeightsStaging,
prevSpray, rainLastParticlePos, rainLastParticleVel, scattVolumeDownsampleColor,
scattVolumeDownsampleDepth, scattVolume, rainCurrParticlePos, rainCurrParticleVel, curSpray,
imGuiSelectedTextureInUI, intermediate0, intermediate1, postCASScaledTex, postCASResultTex,
postSeqMRT0 … postSeqMRT8, finalMRT
```

The `[i]` targets are declared inside a loop over the four shadow partitions
(`iVar23 = 4; do { … iVar23++; } while (--n)`), so each of the four passes 4…7 owns its own
`modelGpuCull*` / `propGpuCull*` buffer set.

### 3.4 Per-pass IO table (149 records, source order)

Column meanings: `pass` = render-pass id (see §3.2), `a4`/`a5`/`a6` = the three integer arguments
of `DefineRenderPassIO` (see §2.1; `a5` is *not* the format), `target` = the named global render
target. The 16-byte descriptor that carries the actual format is not decoded (NOT FOUND).

| pass | a4 | a5 | a6 | target |
|---|---|---|---|---|
| 0xb | 0 | 0x15 | 1 | `modelMatrices` |
| 0xb | 0 | 0x15 | 1 | `clothSimVertexSB` |
| 0xb | 3 | 4 | 0 | `defaultDepth` |
| 0xb | 3 | 4 | 0 | `defaultNormals` |
| 0xd | 0 | 0x15 | 0 | `defaultDepth` |
| 0xd | 0 | 0x15 | 2 | `depthAfterTransparent` |
| 0xd | 0 | 0x15 | 2 | `shadowInfoLastFrame` |
| 0xd | 4 | 5 | 0 | `shadowInfoTemp` |
| 0xd | 3 | 5 | 0 | `shadowInfo` |
| 9 | 0 | 0x15 | 1 | `particlePerConfigData` |
| 9 | 0 | 0x15 | 1 | `particlePerConfig` |
| 9 | 0 | 0x15 | 1 | `particlePerDrawCall` |
| 9 | 2 | 4 | 2 | `physWavesCur` |
| 9 | 2 | 4 | 2 | `physWavesNorm` |
| 10 | 0 | 0x15 | 1 | `modelMatrices` |
| 10 | 0 | 0x15 | 1 | `clothSimVertexSB` |
| 10 | 0 | 0x15 | 2 | `ssrBlurLastFrame` |
| 10 | 0 | 0x15 | 2 | `ssrCopy` |
| 10 | 4 | 4 | 0 | `ssrBlur0` |
| 10 | 3 | 4 | 0 | `ssrMain` |
| 10 | 3 | 4 | 4 | `ssrBlurCurFrame` |
| 0x12 | 2 | 8 | 6 | `fftH0` |
| 0x12 | 2 | 8 | 6 | `fftOmega` |
| 0x12 | 2 | 5 | 6 | `fftHt` |
| 0x12 | 2 | 5 | 6 | `fftTemp` |
| 0x12 | 2 | 5 | 6 | `fftDxyz` |
| 0x12 | 3 | 5 | 0 | `fftLargeWaveDisplCompute` |
| 0x12 | 3 | 5 | 0 | `fftGradients0` |
| 0x12 | 3 | 5 | 0 | `fftGradients1` |
| 0x12 | 0 | 0x15 | 2 | `fftLargeWaveDisplRead` |
| 0x12 | 0 | 0x15 | 2 | `physWavesCur` |
| 0x12 | 3 | 5 | 4 | `physWavesNext` |
| 0x12 | 3 | 5 | 4 | `physWavesNorm` |
| 0x12 | 0 | 0x15 | 0 | `defaultDepth` |
| 0x12 | 0 | 0x15 | 0 | `defaultNormals` |
| 0x12 | 4 | 5 | 0 | `ssaoViewDepth` |
| 0x12 | 4 | 5 | 0 | `ssaoQuarterViewDepth` |
| 0x12 | 4 | 5 | 0 | `ssaoQuarterAO` |
| 0x12 | 4 | 5 | 0 | `ssaoZTex0` |
| 0x12 | 3 | 5 | 0 | `ssaoZTex1` |
| 4 | 0 | 0x15 | 1 | `modelMatrices` |
| 4 | 0 | 0x15 | 1 | `clothSimVertexSB` |
| 4 | 0 | 0x15 | 0 | `shadowInfo` |
| 4 | 3 | 4 | 0 | `shadowMapDepth` |
| 5 | 0 | 0x15 | 1 | `modelMatrices` |
| 5 | 0 | 0x15 | 1 | `clothSimVertexSB` |
| 5 | 0 | 0x15 | 0 | `shadowInfo` |
| 5 | 2 | 4 | 0 | `shadowMapDepth` |
| 6 | 0 | 0x15 | 1 | `modelMatrices` |
| 6 | 0 | 0x15 | 1 | `clothSimVertexSB` |
| 6 | 0 | 0x15 | 0 | `shadowInfo` |
| 6 | 2 | 4 | 0 | `shadowMapDepth` |
| 7 | 0 | 0x15 | 1 | `modelMatrices` |
| 7 | 0 | 0x15 | 1 | `clothSimVertexSB` |
| 7 | 0 | 0x15 | 0 | `shadowInfo` |
| 7 | 2 | 4 | 0 | `shadowMapDepth` |
| iVar23 | 4 | 0x16 | 0 | `modelGpuCullInput[i]` |
| iVar23 | 4 | 0x16 | 0 | `modelGpuCullInputDrawArgs[i]` |
| iVar23 | 4 | 5 | 0 | `modelGpuCullOutput[i]` |
| iVar23 | 4 | 5 | 0 | `modelGpuCullDrawArgs[i]` |
| iVar23 | 4 | 0x16 | 0 | `propGpuCullInput[i]` |
| iVar23 | 4 | 0x16 | 0 | `propGpuCullInputDrawArgs[i]` |
| iVar23 | 4 | 5 | 0 | `propGpuCullOutput[i]` |
| iVar23 | 4 | 5 | 0 | `propGpuCullDrawArgs[i]` |
| iVar23 + 7 | 0 | 0x15 | 1 | `modelMatrices` |
| iVar23 + 7 | 0 | 0x15 | 1 | `clothSimVertexSB` |
| iVar23 + 7 | 0 | 0x15 | 1 | `particlePerConfigData` |
| iVar23 + 7 | 0 | 0x15 | 1 | `particlePerConfig` |
| iVar23 + 7 | 0 | 0x15 | 1 | `particlePerDrawCall` |
| iVar23 + 7 | 0 | 0x15 | 0 | `shadowMapDepth` |
| 8 | 0 | 0x15 | 0 | `shadowInfo` |
| 8 | 4 | 4 | 0 | `tmpWaterReflect` |
| 8 | 3 | 4 | 0 | `waterReflect` |
| 2 | 0 | 0x15 | 1 | `modelMatrices` |
| 2 | 0 | 0x15 | 1 | `clothSimVertexSB` |
| 2 | 0 | 0x15 | 0 | `ssaoZTex1` |
| 2 | 0 | 0x15 | 0 | `shadowMapDepth` |
| 2 | 0 | 0x15 | 0 | `shadowInfo` |
| 2 | 0 | 0x15 | 2 | `fftLargeWaveDisplRead` |
| 2 | 2 | 4 | 0 | `defaultDepth` |
| 2 | 3 | 4 | 0 | `defaultColor` |
| 2 | 3 | 0x16 | 0 | `defaultColorCopy` |
| 2 | 3 | 0x16 | 0 | `defaultDepthCopy` |
| 0x10 | 0 | 0x15 | 0 | `defaultColorCopy` |
| 0x10 | 0 | 0x15 | 0 | `defaultDepthCopy` |
| 0x10 | 0 | 0x15 | 0 | `shadowMapDepth` |
| 0x10 | 0 | 0x15 | 0 | `shadowInfo` |
| 0x10 | 0 | 0x15 | 0 | `fftLargeWaveDisplRead` |
| 0x10 | 0 | 0x15 | 0 | `fftLargeWaveDisplCompute` |
| 0x10 | 0 | 0x15 | 0 | `fftGradients0` |
| 0x10 | 0 | 0x15 | 0 | `fftGradients1` |
| 0x10 | 0 | 0x15 | 0 | `physWavesNext` |
| 0x10 | 0 | 0x15 | 0 | `physWavesNorm` |
| 0x10 | 0 | 0x15 | 0 | `waterReflect` |
| 0x10 | 0 | 0x15 | 1 | `skyCubeMap` |
| 0x10 | 4 | 4 | 0 | `waveHeights0` |
| 0x10 | 4 | 4 | 0 | `waveHeights1` |
| 0x10 | 2 | 4 | 0 | `defaultColor` |
| 0x10 | 2 | 4 | 0 | `defaultDepth` |
| 0x10 | 3 | 0x16 | 0 | `waveHeightsStaging` |
| 3 | 0 | 0x15 | 1 | `modelMatrices` |
| 3 | 0 | 0x15 | 1 | `clothSimVertexSB` |
| 3 | 0 | 0x15 | 0 | `ssaoZTex1` |
| 3 | 0 | 0x15 | 0 | `shadowMapDepth` |
| 3 | 0 | 0x15 | 0 | `shadowInfo` |
| 3 | 0 | 0x15 | 2 | `fftLargeWaveDisplRead` |
| 3 | 0 | 0x15 | 0 | `fftGradients0` |
| 3 | 0 | 0x15 | 0 | `fftGradients1` |
| 3 | 0 | 0x15 | 0 | `physWavesNext` |
| 3 | 0 | 0x15 | 0 | `physWavesNorm` |
| 3 | 0 | 0x15 | 1 | `particlePerConfigData` |
| 3 | 0 | 0x15 | 1 | `particlePerConfig` |
| 3 | 0 | 0x15 | 1 | `particlePerDrawCall` |
| 3 | 0 | 0x15 | 0 | `defaultColorCopy` |
| 3 | 0 | 0x15 | 0 | `defaultDepthCopy` |
| 3 | 0 | 0x15 | 0 | `ssrMain` |
| 3 | 0 | 0x15 | 0 | `ssrBlurCurFrame` |
| 3 | 0 | 0x15 | 1 | `skyCubeMap` |
| 3 | 0 | 0x15 | 2 | `prevSpray` |
| 3 | 0 | 0x15 | 2 | `rainLastParticlePos` |
| 3 | 0 | 0x15 | 2 | `rainLastParticleVel` |
| 3 | 0 | 0x15 | 0 | `defaultNormals` |
| 3 | 4 | 4 | 0 | `scattVolumeDownsampleColor` |
| 3 | 4 | 4 | 0 | `scattVolumeDownsampleDepth` |
| 3 | 4 | 4 | 0 | `scattVolume` |
| 3 | 2 | 4 | 0 | `defaultColor` |
| 3 | 2 | 4 | 0 | `defaultDepth` |
| 3 | 3 | 4 | 0 | `rainCurrParticlePos` |
| 3 | 3 | 4 | 0 | `rainCurrParticleVel` |
| 3 | 3 | 4 | 4 | `curSpray` |
| 1 | 0 | 0x15 | 0 | `defaultColor` |
| 1 | 0 | 0x15 | 0 | `defaultDepth` |
| 1 | 0 | 0x15 | 2 | `imGuiSelectedTextureInUI` |
| 1 | 4 | 4 | 0 | `intermediate0` |
| 1 | 4 | 4 | 0 | `intermediate1` |
| 1 | 4 | 5 | 0 | `postCASScaledTex` |
| 1 | 4 | 5 | 0 | `postCASResultTex` |
| 1 | 4 | 4 | 0 | `postSeqMRT0` |
| 1 | 4 | 4 | 0 | `postSeqMRT1` |
| 1 | 4 | 4 | 0 | `postSeqMRT2` |
| 1 | 4 | 4 | 0 | `postSeqMRT3` |
| 1 | 4 | 4 | 0 | `postSeqMRT4` |
| 1 | 4 | 4 | 0 | `postSeqMRT5` |
| 1 | 4 | 4 | 0 | `postSeqMRT6` |
| 1 | 4 | 4 | 0 | `postSeqMRT7` |
| 1 | 4 | 4 | 0 | `postSeqMRT8` |
| 1 | 3 | 0x15 | 4 | `ssrCopy` |
| 1 | 3 | 0x15 | 4 | `depthAfterTransparent` |
| 1 | 3 | 0x16 | 0 | `finalMRT` |

The rows are in source order. Grouped by pass id: 0xb (Z pre-pass) 4, 0xd (SDSM) 5, 9 (wave particles) 5, 0xa (SSR) 6, 0x12 (compute) 20, 4/5/6/7 (shadow partitions) 4 each, iVar23 (cull buffers, one set per partition) 8, iVar23+7 (reflection) 6, 8 (reflection) 4, 2 (opaque) 14, 0x10 (ocean) 20, 3 (transparent) 31, 1 (post) 12.

---

## 4. `CEffectFilePass12` — the effect-file pass

Object size **0x370** (from the deleting destructor `thunk_FUN_1443e9800(param_1, 0x370)`).
vtable **`0x1451f3a68`** (the 12 code slots after the class descriptor at `0x1451f3a60`):

| slot | address | role |
|---:|---|---|
| 0 | `0x141d4b370` | deleting destructor |
| 1 | `0x141d4b3d0` | destructor |
| 2 | `0x141d4b3f0` | thunk → `0x141e2ad90` |
| 3 | `0x141d4b400` | `Initialize` |
| 4 | `0x141d4b480` | `IsReady` |
| 5 | `0x141d4b4b0` | `SetStateBlock` (bind) |
| 6 | `0x141d4b5f0` | release |
| 7 | `0x141d291b0` | notify |
| 8, 9 | `0x14006b010` | shared stub |
| 10 | `0x141e2b030` | technique/pass deserializer |
| 11 | `0x141d4b610` | thunk → `0x141d4b620` |

### 4.1 Object layout (recovered from the methods)

| off | contents |
|---|---|
| `+0x08` | owner / parent effect pointer (`Initialize` stores `param_2`) |
| `+0x10` | technique / pass definition object (FileDB record; `+0x48` = a format-ish enum, `+0x152` = a bool flag) |
| `+0x18` | second half of `CreatePSO`'s cache key |
| `+0x1c8 …` | 8 × `0x20` state-block descriptors (`0x1c8 + i*0x20`), read by `SetStateBlock` |
| `+0x2f8` | shader blob[0] (VS) |
| `+0x300` | shader blob[1] (HS) |
| `+0x308` | shader blob[2] (DS) |
| `+0x310` | shader blob[3] (GS) |
| `+0x318` | shader blob[4] (PS) |
| `+0x320` | shader blob[5] (6th stage slot, released by `Initialize`, not hashed by `CreatePSO`) |
| `+0x328` | auxiliary object (notified via vtbl+0x18 / +0x20) |
| `+0x330 … +0x368` | **8 PSO pointers**, one per state block |
| `+0x54` | "PSO pending / needs rebuild" flag tested by `IsReady` |

Each shader blob object exposes `vtbl+0x18` = `GetBufferPointer()` and `vtbl+0x20` =
`GetBufferSize()` — an `ID3DBlob`-like wrapper.

### 4.2 `CreateGraphicsPipelineStateObject` — `0x141d4ba70`

Pipeline (1427 bytes):

1. If none of `+0x2f8/+0x300/+0x310` is set → return 0 (no shader → no PSO).
2. Zero a `0x1e4`-byte descriptor (`FUN_1443d8b60(buf,0,0x1e4)`).
3. **PSO cache key**: `uVar9 = 0x811c9dc5` (FNV-1a 32-bit), then for each of the five shader
   blobs `+0x2f8, +0x300, +0x308, +0x310, +0x318`:
   `uVar9 = uVar9 * 0x1000193 ^ byte` over the whole blob. Pointer/size pairs are also kept in
   the key struct (`uStack_2b0/uStack_2a8`, `uStack_280/0x278`, `uStack_290/0x288`,
   `uStack_270/0x268`, `uStack_2a0/0x298`).
4. `uStack_7c = (&DAT_1451f4060)[*(int*)(passdef + 0x48) * 4]` — one of `{1,3,4,4,4}` for
   `0x48 = 0…4`.
5. `FUN_141d4c010(&DAT_1451f4060, &desc, stateBlock)` → **render-target formats** (§4.3).
   False → return 0.
6. `FUN_141d4c330(param_1, &desc, stateBlock)` → **render state** (§4.4).
7. `FUN_141d4d050(param_1, &inputLayoutVector)` → **input layout** (§4.5); element count is
   `(end-begin) >> 5`.
8. `FUN_141d51900(shaderManager+0x200, &key, blobPtr, hash, passdef+0x10, pass+0x18, flag)` →
   get-or-create from the PSO cache.
   On failure the pass logs `EffectFilePass12.cpp` line `0x180` and returns 0.

The PSO itself is created by `FUN_141d53710`: `FUN_141d53aa0(0,&blob)` loads a **cached PSO blob
from disk** and sets `desc+0x20/+0x28` (`D3D12_CACHED_PIPELINE_STATE`), then
`ID3D12Device::CreateGraphicsPipelineState` (device vtbl `+0x58`) with IID `0x1451f35d0`.
On failure it clears the cached blob and retries without it; a second failure calls
`FUN_141d53950` (invalidate the cache entry).

### 4.3 `SetupRenderTargetFormats` — `0x141d4c010`

```c
if (*param_3 == 2) {                       // explicit format list
    *(u32*)(desc + 0x264) = (&DAT_1451f5920)[param_3[9]];   // DSVFormat
    *(u32*)(desc + 0x240) = 0;                              // NumRenderTargets
    for (i = 1; i <= 8; i++)                                // RTVFormats[0..7]
        if (param_3[i]) { *(u32*)(desc+0x244+slot*4) = (&DAT_1451f5920)[param_3[i]]; slot++; }
} else if (*param_3 == 1) {                // "use the currently bound framebuffer"
    /* param_3[1]==0 -> default framebuffer: DAT_1462bc5e0+0x10 (count), +0x14 (dsv format)
       param_3[1]!=0 -> global render target #param_3[1] at DAT_1462bc750+0x2a0+i*8,
                        RTV formats from each view's +0x38, DSV from +0x3c,
                        MSAA from DAT_1462bc600+0x318/+0x31c when a view reports +0x34==6 */
}
```

`desc+0x240` = `NumRenderTargets`, `desc+0x244..0x263` = `RTVFormats[8]`,
`desc+0x264` = `DSVFormat`, `desc+0x268/0x26c` = `SampleDesc.Count/Quality` — the
`D3D12_GRAPHICS_PIPELINE_STATE_DESC` block of the engine's (larger) descriptor.
`&DAT_1451f5920` is the `EFormat → DXGI_FORMAT` table (§7).

### 4.4 `SetupRenderState` — `0x141d4c330`

Two phases:

1. **Defaults** — every field is filled from a *default state index* global
   (`DAT_145f248a4 … DAT_145f24924`) through the enum translation table `DAT_1451f39a0`
   (`*(&DAT_1451f39a0 + idx*4)`).
2. **Overrides** — the state-block override list at `param_3+0x28 .. +0x30` is an array of
   `0xC`-byte entries `{ u32 stateId; u32 value; u32 index; }`. Switch on `stateId`:

| stateId | field written (relative to desc) | index used |
|---:|---|---|
| 1 | `+0x1f0` (rasterizer) | — |
| 2 | `+0x1f8` (rasterizer) | — |
| 3 | `+0x1f4` (bool) | — |
| 4 | `+0x1c4` (depth) | — |
| 5 | `+0x1c8` (depth) | — |
| 6 | `+0x80 + i*0x28` (blend enable) | `i < 8` |
| 7 | `+0x7c` | — |
| 8 | `+0x78` | — |
| 9 | `+0x88 + i*0x28` (src blend) | `i < 8` |
| 0xa | `+0x8c + i*0x28` (dest blend) | `i < 8` |
| 0xb | `+0x90 + i*0x28` (blend op) | `i < 8` |
| 0xc | `+0x94 + i*0x28` (src blend alpha) | `i < 8` |
| 0xd | `+0x98 + i*0x28` (dest blend alpha) | `i < 8` |
| 0xe | `+0x9c + i*0x28` (blend op alpha) | `i < 8` |
| 0xf | `+0x1fc` (depth) | — |
| 0x11 | `+0x204` (stencil read mask) | — |
| 0x12 | `+0x208` (stencil write mask) | — |
| 0x13 | `+0x20c` (front-face stencil op) | — |
| 0x14 | `+0x210` (back-face stencil op) | — |
| 0x16 | `+0x200` (byte) | — |
| 0x17 | `+0x201` (byte) | — |
| 0x18 | `+0x214` | — |
| 0x19 | `+0x218` | — |
| 0x1a | `+0x21c` | — |
| 0x1b | `+0x220` | — |
| 0x1c | `+0x1e0` | — |
| 0x1f | `+0x1d8` (raw value, not translated) | — |
| 0x20 | `+0x1d0` (raw value, not translated) | — |
| 0x21 | `+0xa4 + i*0x28` (byte, write mask) | `i < 8` |

`0x28` is the stride of the engine's per-render-target blend block (8 slots at `+0x80`), so this is
the engine's own `BlendState`/`DepthStencilState`/`RasterizerState` aggregate, not
`D3D12_BLEND_DESC` (which is `0x20` per RT). The stateId numbering is the engine's
render-state-block enum, emitted by the effect compiler from `EF_RENDER_STATE_BLOCK` /
`EF_SETSTATEBLOCK`.

### 4.5 `BuildInputLayout` — `0x141d4d050`

```
FUN_141d4cdc0(pass, &vertexDecl)          ; collect the technique's vertex declaration
FUN_141db6a70(&vertexDecl, &semanticVec)  ; resolve to {semanticId, formatId, slot, offset, class}
for each 0x24-byte source element:
   SemanticName      = (&PTR_s_SV_POSITION_1451fd4a0)[semanticId]
   SemanticIndex     = element.word
   Format            = (&DAT_1451f4f30)[formatId]      ; DXGI_FORMAT, direct
   InputSlot         = element[4]
   AlignedByteOffset = element[1]
   InputSlotClass    = (classId != 0)                  ; 0 = PER_VERTEX_DATA, 1 = PER_INSTANCE_DATA
   InstanceDataStepRate = (&DAT_1451f4038)[classId]
   -> append 0x20-byte D3D12_INPUT_ELEMENT_DESC
```

Semantic-name table `PTR_s_SV_POSITION_1451fd4a0` (8 entries, `0x1451ec520…0x1451ec658`):
`SV_POSITION`, `NORMAL`, `TANGENT`, `BINORMAL`, `TEXCOORD`, `BLENDWEIGHT`, `BLENDINDICES`
(one of the 8 slots is unused or a duplicate).

Format table `DAT_1451f4f30` (DXGI values, 19 entries + terminator):

```
R32_FLOAT 41, R32G32_FLOAT 16, R32G32B32_FLOAT 6, R32G32B32A32_FLOAT 2,
R16G16_FLOAT 34, R16G16B16A16_FLOAT 10, R8G8B8A8_UNORM 28, R16G16_SINT 38,
R16G16B16A16_SINT 14, R16G16_UINT 36, R16G16B16A16_UINT 12, R32_SINT 43,
R32G32_SINT 18, R32G32B32_SINT 8, R32G32B32A32_SINT 4, R32_UINT 42,
R32G32_UINT 17, R32G32B32_UINT 7, R32G32B32A32_UINT 3, 0
```

Classification table `DAT_1451f4038` (9 entries): `0,1,2,2,3,3,4,3,3`.

### 4.6 `DebugCheckRenderTargetFormat` — `0x141d4d2a0`

`SetStateBlock` calls this after binding a PSO. It walks the up-to-8 bound render-target views,
reads each view's format index (`view+0x38`, or `view+0x3c` for the depth target) and compares

```c
(&DAT_1451f5920)[actualFormatIndex]  ==  expectedDxgiFormat
```

where `expectedDxgiFormat` was written into the PSO descriptor by `SetupRenderTargetFormats`.
Mismatch → `"Color render target {} not set in technique '{}' for state block {}. Expected {}!"`
(`EffectFilePass12.cpp` lines `0x52` / `0x57`), with `(&PTR_s_UNKNOWN_145f04a70)[fmt]` as the
format name. A missing/incorrect depth format logs the same message on line `0x57`.

### 4.7 Effect-file (`.fxo`) deserialization — `0x141e2b030` (vtable[10])

The FileDB tag literals referenced by this function are exactly the `.fxo` schema:

```
Name, PrecompiledShaderFileName, SourceHash, NextType,
UniformParameterValues, StateBlocks, StateBlockName0
```

This matches the already-extracted corpus (56,832 `.fxo`, 520,608 shader nodes): each pass record
carries a name, a precompiled-shader file name, a source hash, the next-technique link, the uniform
parameter values, and a list of state blocks (`StateBlockName0`, …).

---

## 5. Binding model

### 5.1 The effect-file language *is* the binding model

The engine embeds its own effect-file token names as one string at `0x145210570`
(`Strings ".fxo"` → 0 hits: the extension is not a literal). The token list is:

```
EF_TECHNIQUE EF_PASS EF_RENDER_STATE_BLOCK EF_SETSTATEBLOCK
EF_SETVERTEXSHADER EF_SETHULLSHADER EF_SETDOMAINSHADER EF_SETGEOMETRYSHADER
EF_SETPIXELSHADER EF_SETCOMPUTESHADER
EF_CBUFFER EF_CONSTANT_BUFFER EF_STRUCTURED_BUFFER EF_APPEND_STRUCTURED_BUFFER
EF_RW_STRUCTURED_BUFFER EF_BYTE_ADDRESS_BUFFER EF_RW_BYTE_ADDRESS_BUFFER
EF_TEXTURE1D EF_TEXTURE1DARRAY EF_TEXTURE2D EF_TEXTURE2DARRAY EF_TEXTURE2DMS
EF_TEXTURE2DMSARRAY EF_TEXTURE3D EF_TEXTURECUBE EF_TEXTURECUBEARRAY
EF_RW_TEXTURE1D EF_RW_TEXTURE1DARRAY EF_RW_TEXTURE2D EF_RW_TEXTURE2DARRAY EF_RW_TEXTURE3D
EF_SAMPLER_STATE_BLOCK EF_DESCRIPTOR_TABLE EF_ROOT_CONSTANT EF_ROOT_DESCRIPTOR
EF_ROOTSIG EF_ROOTSIG_FLAGS EF_ROOTSIG_PARAM_CBV EF_ROOTSIG_PARAM_SRV
EF_ROOTSIG_PARAM_UAV EF_ROOTSIG_PARAM_SAMPLER EF_ROOTSIG_PARAM_CONSTANT
EF_ROOTSIG_PARAM_CONSTANT_BITS EF_ROOTSIG_PARAM_DESCTABLE
EF_ROOTSIG_DESCTABLE_NUMDESCS EF_ROOTSIG_REGISTER_SPACE
EF_ROOTSIG_SHADER_VISIBILITY EF_ROOTSIG_STATIC_SAMPLER
EF_REGISTER EF_SHARED_CONTEXT EF_SHARED_GLOBAL EF_GLOBAL_TABLE EF_MATERIAL
EF_UNIFORM EF_CONST EF_EXTERN EF_STATIC EF_STRUCT EF_ENUM EF_SCOPE
EF_OFTEN_CHANGED EF_PASS_FUNC_STATS EF_RAYTRACE_ACCEL_STRUCTURE EF_GROUP_SHARED
EF_IN EF_OUT EF_INOUT EF_RETURN EF_VOID EF_TYPE EF_INT EF_FLOAT EF_STRING EF_ID
EF_UNORM EF_SNORM EF_LANG_CHAR EF_WS EF_COMMENT
EF_ASSIGN EF_COLON EF_COMMA EF_LANGLE EF_RANGLE EF_LBRACKET EF_RBRACKET
EF_LCURLY EF_RCURLY EF_LPAREN EF_RPAREN EF_LSHIFT EF_RSHIFT EF_MINUS EF_PIPE
EF_SEMICOLON
```

Consequence: **there is no hard-coded `b0..bN` / `t0..tN` / `s0..sN` / `u0..uN` map in the
binary.** Register slots are declared per effect (`cbuffer X : register(bN)`,
`texture2d … : register(tN)`, `sampler_state … : register(sN)`, `rootsig { … }`), compiled into
the `.fxo`; only the *resolved* root signature and PSO reach the binary.

### 5.2 Root-signature builder — `0x141d63cc0`

Reads the effect's root-signature declaration vector at `+0x60 .. +0x68` (stride **0x28** per
parameter) and emits the D3D12 structures:

| effect-side field | meaning | D3D12 output |
|---|---|---|
| `entry+0x08` | parameter type `0…4` | `D3D12_ROOT_PARAMETER_TYPE` (`0=DESCRIPTOR_TABLE, 1=32BIT_CONSTANTS, 2=CBV, 3=SRV, 4=UAV`) |
| `entry+0x10` | `NumDescriptorRanges` | |
| `entry+0x18` | pointer to ranges, stride **0x14** | `D3D12_DESCRIPTOR_RANGE[]` |
| `entry+0x20` | register space / visibility | |

* Parameter array stride **0x20** = `sizeof(D3D12_ROOT_PARAMETER)`.
* Root-signature **DWORD cost accounting** is accumulated at `pass+0x5a`:
  descriptor table `+1`, 32-bit constants `+N`, CBV/SRV/UAV `+2` — the standard DX12 root cost.
* Descriptor ranges are de-duplicated into a map keyed by `(rangeType, numDescriptors,
  baseShaderRegister, registerSpace)` and shared between parameters (a `0x30`-stride table node
  holds the range vector).
* Result: `FUN_141d5a0d0(desc, &outRootSig, &hash)`; the signature pointer is stored at `+0x48`,
  the built flag at `+0x40`.
* Static samplers are part of the descriptor (`+0x10` count, `+0x18` pointer, stride `0x34` =
  `sizeof(D3D12_STATIC_SAMPLER_DESC)`).

### 5.3 Root-signature cache — `CShaderManager12::GetD3DRootSignature` (`0x141d5a0d0`)

```c
uVar6 = 0x811c9dc5;                                   // FNV-1a 32
uVar6 = uVar6 * 0x1000193 ^ Flags;                    // desc+0x20
for (each of NumStaticSamplers)  hash 13 uints;       // desc+0x10 / desc+0x18, 0x34 bytes each
for (each of NumParameters) {                         // desc+0x00 / desc+0x08, 0x20 bytes each
    if (ParameterType == D3D12_ROOT_PARAMETER_TYPE_DESCRIPTOR_TABLE) {
        hash NumDescriptorRanges;                     // param+0x18
        hash NumDescriptorRanges * 5 uints;           // param+0x10, 0x14 bytes per range
    } else hash 8 uints;                              // whole 0x20-byte parameter
}
```

* Cache: `unordered_map<hash, entry>` at `CShaderManager12+0x238`, mutex at `+0x220`.
  `entry[0] = valid`, `entry[8] = ID3D12RootSignature*`.
* Miss → `D3D12SerializeRootSignature(desc, D3D12_ROOT_SIGNATURE_VERSION_1, &blob, &errorBlob)`.
  Serialize failure logs `ShaderManager12.cpp` line **0x1cf**; success calls
  `ID3D12Device::CreateRootSignature(nodeMask = 1, blob->GetBufferPointer(),
  blob->GetBufferSize(), IID 0x1451f2e28, &out)` (device at `DAT_1462bc600 + 0x1f8`,
  method at device-vtbl `+0x80`). Creation failure logs `"Root signature creation failed!\n"`
  at line **0x1d9**.
* The method ignores its own `this` and uses the global `DAT_1462d7880` — the shader-manager
  singleton.

### 5.4 Constant buffers are resolved **by name**, not by slot

Every recovered cbuffer path is a *string lookup* over the effect's constant-buffer vectors:

| function | name literal | effect vectors searched |
|---|---|---|
| `0x141e68960` | `cbPerFrame`, `cbCamera` | `+0xd8/+0xe0`, `+0xf0/+0xf8`, `+0x108/+0x110` (three stage lists) |
| `0x141d1d620` | `cbPerContext` | generic get-or-create `FUN_141e67170(manager, name, 0,0,out,0)`, cached at `+0x148` |
| `0x141e7bdb0`, `0x141e7c1a0` | `cbMaterial` | 0x38-stride table; `cbMaterial<X>` is matched against `bMaterial<X>` |
| `0x141de41e0` | `cbTerrainRenderParams`, `cbTerrainNode` | plus textures `cTerrainSubSurfaceTex`, `cTerrainVegetateDiffTex`, `cBakedDiff/Height/Spec/NormalTexArray`, `cNodeNormalMap/TintMap/HeightMap/GranularityMap` |

So the runtime binds `cbPerFrame`, `cbCamera`, `cbPerContext`, `cbMaterial*`,
`cbTerrainRenderParams`, `cbTerrainNode` and per-material `cb<Name>` variants; the
`b…`/`t…`/`s…`/`u…` numbers come from the compiled effect. `FUN_14004e920(entry+8, name)` is the
name comparison.

Post-processing uses a different, positional scheme: `setTexture <n> <source>` compiles to the
constant-buffer member `cTexture%i` (`0x141eea1e0`), i.e. `cTexture0`, `cTexture1`, … .

### 5.5 Shader blob handling / cache

* Shader blobs are `ID3DBlob`-like objects (`GetBufferPointer` = vtbl+0x18,
  `GetBufferSize` = vtbl+0x20) stored per stage at `+0x2f8 … +0x320`.
* Both the root-signature cache (`+0x238`) and the PSO cache (`+0x200`) are FNV-1a-32 keyed
  (`0x811c9dc5` / `0x1000193`) — the same hash the engine uses for effect lookups.
* PSOs are additionally disk-cached: `FUN_141d53aa0` loads a cached blob which is passed as
  `D3D12_CACHED_PIPELINE_STATE`; a stale entry is invalidated by `FUN_141d53950`.
* `CShaderManager::InitDirectories` (`0x141e9a040`) builds `data/shaders/`, verifies it exists,
  stores it at `+0x60`, and logs `"Effect file root dir: '{}'"` and
  `"Using precompiled shader path: '"`. Shader directory literal: `L"data/shaders/"`.

---

## 6. `CPostSequenceCompiler` — how the post chain is compiled and ordered

The post chain is **not** a fixed C++ sequence. It is a small text DSL compiled at load time into
render passes. The compiler/lexer/parser triple is `PostSequenceCompiler.cpp`,
`PostSequenceLexer.cpp`, `PostSequenceParser.cpp`.

### 6.1 The DSL (recovered from the error messages of the parser/compiler)

| construct | evidence (literal) | compiled to |
|---|---|---|
| `new <w> <h> <RF_format> [..6 args]` | `"Function >new< expects at least 3 and at most 6 arguments"`, `"Function >new< expects two floats/constants as first arguments"`, `"Unknown Resource Format"`, `"Function >new< expects a color Format (RF_*) or constant as third argument"`, `"Currently only rendertarget-creation function >new< supported."` | allocates a local render target |
| `shade <dest> <technique> "<DEFINES>"` | `"Using >shade< function for destination >"`, `">shade< call expects technique number (or constant) as second argument."`, `"Third argument of >shade< call should be a defines-quote."`, `">shade< call expects at most 3 arguments."`, `"Currently only index0 is allowed to be written to by >shade<"` | a **graphics** pass: technique → MRT0 of `<dest>` |
| `execute <dest> <input>` | `"Using >execute< function with argument >"`, `">execute< call needs at least one Argument."`, `"Currently only index0 is allowed to be given as input to >execute<"`, `"Currently only index0 is allowed to be written to by >execute<"` | a **compute** pass |
| `setTexture <n> <fileName|rendertarget|g_Input>` | `">setTexture< expects 2 arguments."`, `">setTexture< expects the texture/sampler number as first argument."`, `cTexture%i`, `">setTexture< expects fileName, rendertarget or globals like >g_Input< as second argument. Given: "` | binds slot `n` → `cTexture<n>` in the post CB |
| `timeQuery { … }` | `"timeQuery"`, `"Unknown BlockType."`, `"Closing Block that was never opened: "` | GPU timing block |
| `if (var)` / `if (!var)` | `"Conditions must have form >if (myVar)< or >if (!myVar)<"` | conditional statement block |
| `{ … }` blocks | `"Closed RBrace, that was not opened."`, `"Did not close Block: "`, `"Reached EOF with Unclosed Quote"` | nesting |
| `x[i]` | `"Currently only Indeces of type [i] with i in [0,9] are supported"`, `"Invalid index notation: missing number >[]<"`, `"Reached EOF with Unclosed index notation []"` | MRT index |
| `&directive` | `"Invalid Directive"`, `"Unexpected & at end of file"` | preprocessor-ish directive |
| globals `g_Input`, `g_Result` | `">g_Result< can only be read from when ping-ponging."` (in `GetGlobalTexture`) | ping-pong pair |
| `// comment`, `"quotes"` | `EF_COMMENT`, `EF_LANG_CHAR` | |

Other compiler invariants:

* `"No executable Statements found in sequence"` — a sequence with no `shade`/`execute` is rejected.
* `"You exceeded the maximum local- or the maximum input-MRT count"` — hard cap on local targets
  and on input MRTs.
* `"Assignment Function >… . Compilation of assignments other than >shade< and >execute< are not
  implemented yet."` / `"Compilation of assignments of types other than functions is not
  implemented yet."` / `"Did not implemented compilation of lValues other than Variables yet."`
  — the assignment form is `dest = shade(...)` / `dest = execute(...)`.
* `"Expected Statement, but found something else."`, `"Invalid Statement."`,
  `"Expected RValue, but found something else."`, `"Expected <token> but found something else."`
* `ParseDefinesString` (`0x141eecb50`) validates the defines quote of a `shade` call:
  `"Malformed Defines-List : \"{}\"."`, `"Malformed Defines-List."`.
* `MarkError` (`0x141eed980`) prints `"When compiling sequence"`, `" at Statement "` and the
  file/line of `PostSequenceCompiler.cpp`; the lexer and parser have their own `MarkError`.

### 6.2 Consequence for the bloom / tonemap / SMAA / SSAO / SSR / DOF / motion-blur chain

There is **no C++ function per post effect**. The chain is data: a post sequence (from the game
data) is parsed into statements, each `shade`/`execute` becomes one entry in the post pass list,
and the effect (`.fxo`) selected by the technique number supplies the shaders. The binary side
therefore only contains:

* the DSL compiler (`0x141ee93f0`, `0x141ee9ef0`, `0x141eea1e0`, `0x141eea7c0`, `0x141eebc10`,
  `0x141eebef0`, `0x141eec500`, `0x141eee2f0`),
* the lexer (`0x141eee480`, `0x141eef560`, `0x141eef780`),
* the parser (`0x141ef01d0`, `0x141ef05c0`, `0x141ef0840`, `0x141ef11e0`, `0x141ef1bd0`,
  `0x141ef21c0`, `0x141ef23c0`),
* the globals resolver (`0x141eeafe0`) and its two callers (`0x141ee5940`, `0x141ee5b90`).

The render targets that the post chain can address are the pass-1 IO records
(`intermediate0`, `intermediate1`, `postCASScaledTex`, `postCASResultTex`,
`postSeqMRT0 … postSeqMRT8`, `finalMRT`, `ssrCopy`, `depthAfterTransparent`) plus
`imGuiSelectedTextureInUI`. "Post Effects" and "Post-GUI Post Effects" are two separate passes
registered at ids `1`/`1` (§3.1 items 64 and 68), which is how pre-GUI and post-GUI effects are
separated.

---

## 7. `EFormat` → `DXGI_FORMAT` → name (fully decoded)

Two parallel tables, both referenced from `DebugCheckRenderTargetFormat` and
`SetupRenderTargetFormats`:

* `DAT_1451f5920` — `u32[48]`, engine `EFormat` → `DXGI_FORMAT`
* `PTR_s_UNKNOWN_145f04a70` — `char*[48]`, engine `EFormat` → name (index 0 = `"UNKNOWN"`)

| idx | name | DXGI | idx | name | DXGI |
|---:|---|---:|---:|---|---:|
| 0 | UNKNOWN | 0 | 24 | R32G32_UINT | 17 |
| 1 | D16 | 55 | 25 | R32G32B32F | 6 |
| 2 | D24S8 | 45 | 26 | R32G32B32_UINT | 7 |
| 3 | D32FS8 | 20 | 27 | R16G16B16A16F | 10 |
| 4 | D32F | 40 | 28 | R16G16B16A16_UINT | 12 |
| 5 | R8G8B8X8 | 88 | 29 | R32G32B32A32F | 2 |
| 6 | R8G8B8A8 | 28 | 30 | R32G32B32A32_UINT | 3 |
| 7 | RF_R8G8B8A8_SNORM | 31 | 31 | R10G10B10A2 | 24 |
| 8 | R8G8B8A8_SRGB | 29 | 32 | R11G11B10F | 26 |
| 9 | B8G8R8A8 | 87 | 33 | BC1 | 71 |
| 10 | A8 | 65 | 34 | BC1_SRGB | 72 |
| 11 | R8 | 61 | 35 | BC2 | 74 |
| 12 | R8G8 | 49 | 36 | BC3 | 77 |
| 13 | R8G8B8 | 88 | 37 | BC2_SRGB | 75 |
| 14 | R5G6B5 | 85 | 38 | BC3_SRGB | 78 |
| 15 | R24X8 | 46 | 39 | BC4 | 80 |
| 16 | R8_UINT | 62 | 40 | BC5 | 83 |
| 17 | R16 | 56 | 41 | BC6H_UNSIGNED | 95 |
| 18 | R16F | 54 | 42 | BC6H_SIGNED | 96 |
| 19 | R16_UINT | 57 | 43 | BC7 | 98 |
| 20 | R32F | 41 | 44 | BC7_SRGB | 99 |
| 21 | R32_UINT | 42 | 45 | NULL | 0 |
| 22 | R16G16F | 34 | 46 | RTT_BACKBUFFER | 0 |
| 23 | R32G32F | 16 | 47 | RTT_DEFAULT | 0 |

All 48 rows are internally consistent with the DXGI numbering (`D16_UNORM=55`,
`D24_UNORM_S8_UINT=45`, `D32_FLOAT_S8X24_UINT=20`, `D32_FLOAT=40`, `B8G8R8X8_UNORM=88`,
`R8G8B8A8_UNORM=28`, `R8G8B8A8_SNORM=31`, `R8G8B8A8_UNORM_SRGB=29`, `B8G8R8A8_UNORM=87`,
`A8_UNORM=65`, `R8_UNORM=61`, `R8G8_UNORM=49`, `B5G6R5_UNORM=85`,
`R24_UNORM_X8_TYPELESS=46`, `R8_UINT=62`, `R16_UNORM=56`, `R16_FLOAT=54`, `R16_UINT=57`,
`R32_FLOAT=41`, `R32_UINT=42`, `R16G16_FLOAT=34`, `R32G32_FLOAT=16`, `R32G32_UINT=17`,
`R32G32B32_FLOAT=6`, `R32G32B32_UINT=7`, `R16G16B16A16_FLOAT=10`, `R16G16B16A16_UINT=12`,
`R32G32B32A32_FLOAT=2`, `R32G32B32A32_UINT=3`, `R10G10B10A2_UNORM=24`, `R11G11B10_FLOAT=26`,
`BC1=71`, `BC1_SRGB=72`, `BC2=74`, `BC2_SRGB=75`, `BC3=77`, `BC3_SRGB=78`, `BC4=80`,
`BC5=83`, `BC6H_UF16=95`, `BC6H_SF16=96`, `BC7=98`, `BC7_SRGB=99`).

`DAT_1451f5920` continues past index 47 with unrelated data (a second table starts at index 52:
`1,2,3,4,5,10,11,12,33,34,35,36`), so the `EFormat` enum is exactly **48 values, 0…47**.

---

## 8. Render-state enums

`SetupRenderState` never writes a D3D12 enum directly: it translates an engine enum through
`DAT_1451f39a0` (`u32[192]`, `*(&DAT_1451f39a0 + idx*4)`). The first 48 entries of that table are
the identity/offset sequence

```
0, 1, 1, 2, 3, 4, 5, 6, 7, 8, 1, 2, 3, 4, 5, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11,
16, 17, 18, 19, 2, 3, 1, 1, 3, 7, 8, 6, 3, 2, 1, 3, 2, 4, 0, 21, 85, 0
```

followed by pointer data at index 48+ (the table is shared with other tables in `.xdata`).
So `DAT_1451f39a0` is a **multi-table enum remapper**: the same base pointer serves blend-op,
blend-factor, comparison-func, stencil-op and fill/cull translations. The individual sub-tables
cannot be separated without the effect-side enum declarations, so the per-value names are
NOT FOUND (§9.5).

What *is* established about the state block:

* 8 render-target blend blocks of `0x28` bytes at `+0x80`, plus `+0x78` (independent blend) and
  `+0x7c` (alpha-to-coverage);
* one depth/stencil block at `+0x1c4 … +0x220` (`+0x1c4`, `+0x1c8` = depth compare/enable,
  `+0x1fc` = depth enable, `+0x200` = depth write, `+0x201` = stencil enable, `+0x204`/`+0x208`
  = stencil masks, `+0x20c`/`+0x210` = front/back compare, `+0x214`…`+0x220` = front/back
  fail/depth-fail/pass ops);
* one rasterizer block at `+0x1f0`, `+0x1f4`, `+0x1f8`, `+0x1e0`;
* two raw (untranslated) values at `+0x1d0` and `+0x1d8` (depth bias and slope-scaled depth bias);
* `+0x1c0` is initialised to `0xffffffff` (an "all slices" sentinel);
* the whole block is built from defaults first and then patched by the effect's
  `render_state_block` overrides (stateIds `1…0x21`).

---

## 9. NOT FOUND

Everything below is a negative result with the evidence that ruled it out.

**9.1 Full method list of `CShaderManager12` and `CEffectFilePass12`.**
Only **one** method per class has a logged `"rd3d::Class::Method"` literal
(`GetD3DRootSignature`, `CreateGraphicsPipelineStateObject`, `DebugCheckRenderTargetFormat`).
`AsciiFind "rd3d::CShaderManager"` finds exactly 2 literals in the whole 430 MB image
(`ShaderManager12.cpp` 1 method + `ShaderManager.cpp` 1 method), and
`AsciiFind "ShaderManager12.cpp"` finds exactly **one** logging function
(`FUN_141d5a0d0`). The class has no RTTI and no vtable was located: `PtrTo4` on
`0x141d5a0d0` produced no `.rdata` vtable slot. Therefore the *complete* method set cannot be
enumerated. `CEffectFilePass12` is complete for its **virtual** methods (12 slots, §4) plus the 9
non-virtual methods reached from them; any further non-virtual helpers not called from that
closure are not enumerated.

**9.2 The 16-byte `DefineRenderPassIO` descriptor (and therefore the per-target format).**
`DefineRenderPassIO` copies `desc[0..3]` into the record, and `FUN_141c398e0` assembles the
descriptor in stack slots copied from `XMM` registers (`MOVDQA [rbp+0xd0], XMM10`). The
corresponding initialisation stores found by `Trace` are single `MOV dword ptr [rbp+0xNN],imm`
instructions (`0xd0 = 1`, `0xe0 = 1`, `0x108 = 4`, …) plus `MOV qword ptr [rbp+0xd8], <label>`.
Ghidra renders those label stores as `&LAB_141c3c8xx`, which is the decompiler's jump-table
idiom, not a data pointer — a raw dump of `0x141c3c850` shows `0xCCCCCCCC` filler and code, not
descriptors. The four words could therefore not be attributed to (format, size, mip count, usage).
The format of a pass target is only recoverable at *PSO creation* time (`SetupRenderTargetFormats`,
§4.3), where it comes from the effect's own render-target list, not from this record.

**9.3 The `arg4` / `arg5` enums of `DefineRenderPassIO`.**
`arg4 ∈ {0,2,3,4}`, `arg5 ∈ {4,5,8,0x15,0x16}`, `arg6 ∈ {0,1,2,4,6}`. `arg5` is *not* the
format: `defaultColor` and `shadowMapDepth` are both declared `(3,4,0)` in pass 2 while their
actual formats differ. No consumer of the record was found that switches on `arg4`/`arg5` inside
the shader layer, so the enums are unresolved. The values are tabulated verbatim in §3.4.

**9.4 Actual `b0..bN` / `t0..tN` / `s0..sN` / `u0..uN` assignments.**
Not in the binary — by design (§5.1). The register numbers live in the `.fxo` files
(`EF_REGISTER`, `EF_ROOTSIG_REGISTER_SPACE`), which are already decoded in the project
(56,832 effects); they were not re-extracted here per the task statement. Cross-checking a
sample of `.fxo` reflection against §5.2/§5.3 is the correct next step.

**9.5 Per-value names of the blend / depth / raster enums.**
`DAT_1451f39a0` is a shared 192-dword remap table; its sub-tables could not be delimited from the
binary alone. The numeric mapping is recorded (§8) but the identifiers are unknown.

**9.6 Named functions for individual post effects (bloom, tonemap, SMAA, DOF, motion blur).**
None exist. `AsciiFind` for `"Bloom"`, `"Tonemap"`, `"SMAA"` finds only *engine-settings keys*
(`BloomBrightness`, `BloomBias`, `ToneMappingEnabled`, `Exposure`, `ToneMappingWhite`,
`ToneMappingMaxLinear`, `GlowBrightness`, `NightGlowBrightness`, `SMAA`, `Anti-Aliasing`,
`PostEffects`, `LUTTexturePath`) in the `CEngineSettings` XML table at `0x1451e8f08…0x1451e9118`
— no code references. The effects themselves are `.fxo` techniques driven by the post-sequence DSL
(§6).

**9.7 `CPostSequenceCompiler`'s compile entry point name.**
`0x141ee93f0` is the function that walks the statement list and reports
`"No executable Statements found in sequence"` / `"You exceeded the maximum local- or the maximum
input-MRT count"`, i.e. it is the top-level sequence compiler. It has **no** logged literal, so it
is reported as inferred, not named.

**9.8 `0x141e97d00` and `0x141ee5940` / `0x141ee5b90`.**
Thin wrappers (345 / 187 / 644 bytes) with no literals; they only forward to
`InitDirectories` and `GetGlobalTexture` respectively. Their exact signatures were not recovered
beyond "trampoline".

**9.9 `0x14006b010`** — occupies `CEffectFilePass12` vtable slots 8 and 9; a shared stub
(`purecall`/`_guard_check_icall`-class), not decompiled.

---

## 10. What this proves

1. `CRenderEngine::DefineRenderPassIO` is a **deduplicating append** of a 0x40-byte IO record into
   the pass object selected by pass id, with the target name and the source line kept for debug
   validation. It is called 149 times from one function.
2. The **render-pass graph is fully enumerated**: 70 `AddRenderPass` registrations (91 after the
   4× shadow expansion) in pipeline order, grouped into 12 phases (Z pre-pass, SDSM, shadow
   partitions, reflection, opaque, transparent, ocean, SSR, compute, post, post-GUI), with the
   per-phase input/output target lists.
3. The renderer is a **forward renderer with a Z pre-pass, 4-partition SDSM shadows, SSR, planar
   reflection, water FFT / physical-wave compute, GPU culling buffers, SSAO, scattering volumes, rain
   particles, and a scripted post chain** — the binary contains no fixed post-effect order.
4. `CEffectFilePass12` is a **PSO factory**: 8 state blocks → 8 PSOs, keyed by an FNV-1a hash of
   the five shader blobs, with render-target formats taken from the effect, render state from the
   state block, input layout from the technique's vertex declaration, and a disk PSO cache.
5. The **binding model is name-based**: constant buffers are looked up by string
   (`cbPerFrame`, `cbCamera`, `cbPerContext`, `cbMaterial*`, `cbTerrainRenderParams`,
   `cbTerrainNode`), and the root signature is built from per-effect `rootsig` declarations,
   hashed and cached, then created with `D3D12SerializeRootSignature` +
   `ID3D12Device::CreateRootSignature`. There is no static register map in the executable.
6. The `EFormat` enum is **completely decoded**: 48 values with names and DXGI equivalents (§7).
