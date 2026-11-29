# Anno 117 — shaders: what ships, how it is stored, what is recoverable

Game: 117        Topic: shaders
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -
Read-only survey. Nothing under the install was written, and no reader in `src/` or `tools/` was
changed: the 1800 `FileDB` reader and `ShaderAudit` were used **as they are** and both work on 117's
compiled effects unchanged (§3.7).

Install: `C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana`, measured 2026-11-07.
Scratch: `%TEMP%\opencode\anno117\shaders\`.

This document extends `README.md`, `FORMAT-SURVEY.md` and `03-FORMATS.md`; the `.fxo` container is
the same FileDB v3 document family already proven in `docs/anno1800/ANNO1800-01-CONTAINERS-FILEDB.md` §1.5, and that
framing is **not** re-derived here — it is cited and then verified byte-for-byte on 117.

---

## 0. Method, sample sizes, reproduction

| claim | how it was measured | sample |
|---|---|---|
| archive size, entry count, stored/plain bytes | `RdaConsole info <game> shaders.rda` | 1/1 archive |
| full entry list, extension histogram, directory tree | own mmap walk of the archive's 4 directory blocks (`rda_dir.py`) | **34,915/34,915 entries** |
| `.fxo` document head, footer, DXBC/DXIL presence, `GlobalDefines` block | own mmap pass over every entry (`full_scan.py`) | **34,619/34,619 `.fxo`** |
| full document walk (dictionaries, tree, techniques, passes, shaders, bytecode parts) | `fxo_scan.py`, validated against the footer | **60/60 `.fxo`** (60 of 34,619 = 0.17 %, stratified by size over the whole range) |
| define table per sample | same walk, plus `ShaderAudit --file --dump` as an independent reader | 60, of which 10 are printed in Appendix A |
| HLSL source | all 296 source files extracted and parsed (`src_analysis.py`) | **296/296** |
| 1800 comparison | `RdaConsole info`/`find`/`read` on the 1800 install, own walker on 5 extracted 1800 `.fxo` | 56,832 census + 5 structural samples |
| engine literals | chunked byte scan of `Anno117.exe`, 396,163,064 B, ASCII **and** UTF-16LE | whole file |
| `graphics_engine.rda` | `RdaConsole info` + own directory walk | 177/177 entries |

Scratch scripts (all read-only, none imported by the product): `rda_dir.py`, `hist.py`,
`extract.py`, `fxo_scan.py`, `scan_all.py`, `full_scan.py`, `src_analysis.py`, `cmp_src.py`,
`groups.py`, `make_csv.py`, `exe_scan.py`, `exe_strings.py`. Raw results: `shaders_dir.tsv`
(34,915 rows), `full_scan.json`, `fxo_scan.json` (60 full walks), `appendix.txt`.

Reproduce the headline numbers:

```powershell
$rda = "tools\RdaConsole\bin\Release\net10.0\RdaConsole.exe"
$g   = "C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana"
& $rda info $g shaders.rda
python -I %TEMP%\opencode\anno117\shaders\rda_dir.py "$g\maindata\shaders.rda" dirs.tsv
python -I %TEMP%\opencode\anno117\shaders\full_scan.py "$g\maindata\shaders.rda" dirs.tsv full.json
$sa  = "tools\ShaderAudit\bin\Release\net10.0\ShaderAudit.exe"
& $sa --file <one extracted .fxo> --dump dump1      # 117 effect read by the 1800 FileDB reader
```

---

## 1. `shaders.rda`

### 1.1 Archive facts

```
shaders.rda       34,915 entries  14,316,078,447 stored  14,316,078,447 plain
```
(`RdaConsole info`, 2026-11-07.)

* File length **14,370,849,780 B**. `stored == plain` for every entry, so **nothing is compressed**:
  an entry's bytes are `[offset, offset+plain)` verbatim.
* Overhead = 14,370,849,780 − 14,316,078,447 = **54,771,333 B**. It is not a header: the 792-byte
  header is followed by a 1,256-byte gap (the first entry starts at **0x800 = 2048**), and **every
  entry offset is a multiple of 2048** (34,915/34,915 entries; 17,438 are also multiples of 4096).
  So the overhead is 4 × 32-byte block descriptors + per-entry 2048-byte alignment padding, not a
  packed directory.
* This is the **only** archive that carries `data/shaders/*`: a full `RdaConsole list <game> "" --all`
  walk of all 42 archives produced 34,915 `data/shaders/` paths and every one of them resolved to
  `maindata\shaders.rda` (§7.3).

### 1.2 Directory: 4 blocks, chain ends at EOF

| # | block offset | flags | entries | stored | `next` |
|---:|---|---:|---:|---:|---:|
| 1 | `0x3584470F8` (14,365,782,264) | 0 | 34,619 | 19,386,640 | `0x358698CAE` |
| 2 | `0x358698CAE` (14,368,214,190) | 0 | 119 | 66,640 | `0x3588FF5BE` |
| 3 | `0x3588FF5BE` (14,370,731,454) | 0 | 154 | 86,240 | `0x35891C3D4` |
| 4 | `0x35891C3D4` (14,370,849,748) | 0 | 23 | 12,880 | `0x35891C3F4` = file length |

The last `next` equals the file length exactly, so the chain terminator is "pointer == EOF" and
block 4's 32-byte descriptor is the last 32 bytes of the file. All four blocks have `flags = 0`
(not compressed, not encrypted, no tombstones).

The four entry counts (34,619 / 119 / 154 / 23) equal the four extension counts in §1.3 exactly.
**INFERRED:** one block per file kind — `.fxo`, `.fx`, `.fxh`, `.fxm`. (Not proven: the walk does not
record which block an entry came from.)

### 1.3 Extension histogram (all 34,915 entries)

| ext | files | plain bytes | share | first byte evidence |
|---|---:|---:|---:|---|
| `.fxo` | 34,619 | 14,311,498,432 | 99.972 % | FileDB v3 effect document (§3) |
| `.fxh` | 154 | 2,272,970 | 0.016 % | UTF-8 HLSL |
| `.fx` | 119 | 2,229,761 | 0.016 % | UTF-8 HLSL |
| `.fxm` | 23 | 77,284 | 0.001 % | UTF-8 material-parameter DSL (§2.4) |
| **total** | **34,915** | **14,316,078,447** | | |

There is **no** `.h`, `.cso`, `.dxil`, `.fxb`, `.spv`, `.pdb` or `.blob` in this archive — or
anywhere in the install. Scan: the engine's own index (`format_audit.py --profile 117`, 429,641 live
records, 51 extensions) lists exactly five shader-adjacent extensions: `.fxo` 34,619,
`.fxh` 154, `.fx`, 119, `.fxm` 23 and `.pfx` 11 (particle definitions, not shaders — §7.2).
The two scans agree file-for-file: `.fxo` 34,619 / 14,311,498,432 B in both.

### 1.4 Path tree under `data/shaders/`

```
data/shaders/cache/windx12/     34,619 .fxo
data/shaders/fx/                   119 .fx
data/shaders/include/              154 .fxh
data/shaders/materials/             23 .fxm
```

One level deeper, every `.fxo` name has the shape

```
<16 hex>_<16 hex>_<16 hex>_<16 hex>.fxo
```

and the first two components are **constant across all 34,619 files**:

| component | distinct values | note |
|---|---:|---|
| c1 | 1 | `0fa819bac1ecb3c2` in 34,619/34,619 |
| c2 | 1 | `a5e40bf2745d8052` in 34,619/34,619 |
| c3 | 114 | effect group; 20 … 15,839 variants each |
| c4 | 34,619 | unique per file |

So the informative part of the path is `c3` (114 values) and `c4` (one per variant). `windx12` names
the DX12 cache; 1800 uses `data/shaders/cache/` with **three 32-hex** components and no subdirectory
(§4).

---

## 2. HLSL source **does** ship — 296 files

The 1800 install is often described as shipping "compiled `.fxo` only". That is wrong for both
games, and the correction matters for any 117 work: **both installs ship the HLSL**.

| | Anno 1800 (`data1.rda`) | Anno 117 (`shaders.rda`) |
|---|---:|---:|
| `.fxo` | 56,832 / 9,202,344,272 B | 34,619 / 14,311,498,432 B |
| `.fx` | 89 / 1,357,107 B | **119 / 2,229,761 B** |
| `.fxh` | 67 / 927,294 B | **154 / 2,272,970 B** |
| `.fxb` | 12 / 92,576 B (`data/shaders/binaries/`) | — |
| `.fxm` | — | **23 / 77,284 B** (`data/shaders/materials/`) |

(1800 numbers: `RdaConsole find <1800> "data/shaders/*"`, 57,000 entries / 9,204,721,249 B; the
`.fxo` count and byte total reproduce the earlier census exactly — 56,832 / 9,202,344,272 — and the
89 + 67 = 156 files / 2,284,401 B reproduce `docs/anno1800/ANNO1800-06-SHADERS-FXO.md` §0.)

All 296 117 source files were extracted and parsed. 2,229,761 + 2,272,970 + 77,284 = 4,580,015 B of
text, i.e. **0.032 %** of the archive by size, against 14.3 GB of compiled bytecode.

### 2.1 The 119 effects, grouped by subsystem

| subsystem | n | effects |
|---|---:|---|
| model (props, buildings, characters) | 27 | `model_culler`, `model_cutout`, `model_data_updater`, `model_decal`, `model_frame_cycle`, `model_glass`, `model_grass`, `model_hair`, `model_icon`, `model_lowpoly`, `model_pbr`, `model_plant`, `model_skin`, `model_street`, `model_tech_artist_01..04`, `model_tech_artist_example`, `model_tree`, `model_tree_experimental`, `model_vat2`, `model_vat3`, `model_volume_cutout`, `model_water`, `prop_generate`, `prop_visibility` |
| post-process / display | 26 | `composite`, `copy`, `desaturation`, `fsr3upscaler`, `gradient_circle`, `misc_cubic2equi`, `outlines`, `overlay`, 16 × `posteffect_*`, `smaa`, `upscaling` |
| water | 9 | `local_water_area`, `model_ocean_decal`, `ocean_simulation`, `water_cluster_flow`, `water_effects`, `water_inland_water`, `water_ocean`, `water_physical_waves`, `water_reflection` |
| ray tracing | 8 | `pathtrace`, `probe_gi`, `raytrace_ao`, `raytrace_ao_denoise`, `raytrace_gi`, `raytrace_mesh_build`, `raytrace_reflections`, `raytrace_test` |
| terrain | 7 | `terrain`, `terrain_baking`, `terrain_britannia`, `terrain_compress`, `terrain_dawn`, `terrain_shadow_cull`, `model_terrain` |
| shadow / light | 4 | `light`, `local_update_mask_blur`, `screen_space_shadows`, `shadow` |
| gui / text | 4 | `gui_font`, `gui_icon`, `imgui`, `phoenix_gui` |
| particles / vfx | 3 | `ghost`, `gpu_particles`, `particle_bindless` |
| sky / atmosphere | 2 | `environment`, `sky` |
| animation / VAT | 2 | `animation`, `spline_data_updater` |
| debug / prototype / misc | 15 | `debug`, `debug_post`, `depth_occlusion`, `distance_cluster`, `distance_cluster_atlas_packer`, `misc`, `misc_arrow`, `prototype_draw_indirect`, `prototype_gpu_performance`, `prototype_mesh_shader`, `prototype_visibility_buffer`, `sb_clear`, `texturefeedback`, `undiscovered`, `undiscovered_compute` |
| lighting / decals / misc core | 12 | `ambient_ssao`, `borderline`, `cloth`, `decal_generate_detail`, `decal_pbr`, `decal_terrain`, `deferred_shading`, `eye_adaptation`, `generate_mips`, `process_mesh`, `skin_blur`, `ssr` |

vs 1800: 59 of the 89 1800 `.fx` names survive (58 of them edited — only 1 of the 59 has the same
byte size), 30 are gone (`prop_plant`, `prop_terrain`, `prop_simple_pbr`, `posteffect_aa_bloom`,
`posteffect_godrays`, `model_impostor`, `underwater*`, `terrain_africa/arctic`, …) and 60 are new
(`raytrace_*`, `pathtrace`, `smaa`, `fsr3upscaler`, `model_vat2/3`, `model_skin`, `ocean_simulation`,
`deferred_shading`, `gpu_particles`, …). The `.fxh` set grew from 67 to 154 (52 shared, 102 new —
mostly AMD FidelityFX FSR3 and ray-tracing headers; 15 1800 headers were dropped, e.g.
`functions_sky.fxh`, `functions_scattering.fxh`, `intrinsics_gl.fxh`).

### 2.2 Source integrity

| measurement | value |
|---|---:|
| `.fx` files declaring at least one `technique` | 114 of 119 |
| `technique` declarations | 612 |
| `pass` declarations | 594 |
| distinct `#define` names across all 296 files | 1,735 |
| distinct `#include` targets | 198 |
| `#include` targets **not** resolvable inside the archive | 5 |

The 5 unresolvable includes are `ffx_a.h` (×6), `ffx_fsr1.h` (×3), `ffx_cas.h` (×2),
`ffx_core_glsl.fxh` (×1) and `../include/intrinsics_gl.fxh` (×1), pulled by **5 files**:
`amd_ffx_a.fxh`, `amd_ffx_cas.fxh`, `amd_ffx_fsr1.fxh`, `ffx_core.fxh` and `test_driver.fxh`. Only the
`.fxh` variants of the FidelityFX headers ship, and `intrinsics_gl.fxh` was dropped in 117. So **the
shipped source set is not fully self-contained**: those 5 files cannot be preprocessed from the
archive alone. Everything else resolves (193 of 198 include targets).

### 2.3 The define table is *not* in the source

The engine's per-variant `#define` table lives in the `.fxo` (§3.6), not in the HLSL:

* 46 distinct names appear in `GlobalDefines` across **all 34,619** `.fxo`;
* **42 of those 46 are `#define`d in none of the 296 shipped source files**;
* the 4 that are — `DISABLE_GLOBAL_ILLUMINATION_PROBES`, `DISABLE_SSAO_SAMPLING`,
  `ENABLE_TERRAFORM`, `SHADER_AA_SAMPLES` — are the ones a header also sets a default for
  (`defines.fxh` / `constants*.fxh`), so their shipped source value is a fallback, not the variant's.

So the value of a define such as `SHADER_AA_SAMPLES=4` or `NUM_BONES_PER_VERTEX=3` exists **only** in
the compiled effect (and in the exe that builds the table, as 1800's
`docs/anno1800/ANNO1800-06-SHADERS-FXO.md` established). Any viewer that needs the resolved define
set must read it from the `.fxo`.

### 2.4 `.fxm` — material parameter declarations (new in 117)

`data/shaders/materials/*.fxm` is UTF-8 text in a small DSL, 198 … 28,692 B. Example,
`model_glass.fxm` (284 B, first lines):

```
material ModelGlass
{
	section Common
	{
		float cGlassReflectivity
		{
			name	= "Reflectivity",
			min		= 0.0,
			max		= 1.0,
			default	= 0.1
		}
	}
}
```

It declares the *material parameter interface* (name, min, max, default) for a material class — it is
not a shader and contains no bytecode. 1800 shipped 12 `.fxb` binaries in `data/shaders/binaries/`
instead; 117 replaced that with 23 text `.fxm`. The exe carries the literals
`data/shaders/materials/` and `data/shaders/materials/*.fxm` (UTF-16, §6.3).

---

## 3. `.fxo` — a FileDB v3 effect document

### 3.1 No magic; the head is a constant record triple

There is **no** magic string and no header. The first bytes are the first three FileDB records:

```
00000000: 00 00 00 00 02 00 00 00     size=0, id=2  -> tag EffectFile
00000008: 00 00 00 00 03 00 00 00     size=0, id=3  -> tag GlobalDefines
00000010: 00 00 00 00 01 00 00 00     size=0, id=1  -> tag None (first define entry)
```

Measured on **34,619/34,619** `.fxo`: the first 24 bytes are
`000000000200000000000000030000000000000001000000` and the last 8 bytes are
`08000000fdffffff`. That pair is the usable sniff test for a 117 `.fxo` (the 1800 file has the same
24-byte head, §4, so it does **not** distinguish the two games).

There is **no version field** either. `READER-FILEDB` §1.3 proves the layout is selected by the
footer sentinel (`0xFFFFFFFD` → the v3 shape, `0xFFFFFFFE` → the 16-byte variant), and 117 carries
`0xFFFFFFFD` in 34,619/34,619 files — the constant `08000000fdffffff` tail is that check. So "which
version is this" is answered by the footer, never by a header word.

### 3.2 Record framing (cited, then verified)

`docs/anno1800/ANNO1800-01-CONTAINERS-FILEDB.md` §1.5 (`FUN_140098930`):

```
record := u32 size ; u16 id ; u16 0 ; value[size] padded up to a multiple of 8
next   = off + 8 + ((size + 7) & ~7)
id == 0            -> end of the current level
id in 1 .. 0x7FFF  -> tag (opens a level)
id in 0x8000..     -> attribute (value is `size` bytes)
```

Verified on 117 at byte level. A define with a 25-character name and a 10-character value:

```
0x7E8  00 00 00 00 01 00 00 00                     tag None (define entry)
0x7F0  1a 00 00 00 01 80 00 00                     attr size=26, id=0x8001 (Name)
0x7F8  49 4e 56 41 4c 49 44 5f 42 49 4e 44 4c 45 53 53 5f 54 45 58 5f 49 4e 44 45 58 00 00
0x818  0a 00 00 00 02 80 00 00                     attr size=10, id=0x8002 (Value)
0x820  34 32 39 34 39 36 37 32 39 35 00 00 00 00 00 00   "4294967295" padded to 16
```

So the value field is **size-prefixed, not fixed-width**. (`tools/shaderprep/fxo_defines.py` reads a
fixed 16-byte value field; that works for every value shipped in 117 — the longest is 10 characters —
but it is a simplification, and a >16-character value would be mis-read.) A define with no value has
no Value record at all: `FUSION12` is a name record immediately followed by `id=0`.

### 3.3 Footer (24 bytes) — identical to 1800

Last 24 bytes of every sampled 117 `.fxo`:

| off | field | 117 value | 1800 value |
|---|---|---|---|
| `-0x18` | reserved | 0 | 0 |
| `-0x14` | node count (tags + attributes + root) | varies | varies |
| `-0x10` | tag-table offset | varies | varies |
| `-0x0C` | attribute-table offset | varies | varies |
| `-0x08` | UNKNOWN (`READER-FILEDB` §1.3) | **8** | 8 |
| `-0x04` | sentinel | `0xFFFFFFFD` | `0xFFFFFFFD` |

For 117 the footer node count is **exactly** `tags + attributes + 1` — 60/60 sampled documents, and
the walk consumes the body byte-for-byte, ending precisely on the tag-table offset. That is a
structural validation, not a "the file opened" check:

```
e.g. 0fa819…_022e0fb8…fxo   tags 951 + attrs 1582 + 1 = 2534 = footer nodeCount
                            walk end = 58176 = footer tagTable
```

For 1800 the same check passes on 2 of 5 samples and is *off* on 3 (footer count higher by 6, 10 and
102 while the walk still ends exactly on the tag table). Cause **UNKNOWN**; it does not affect 117.

### 3.4 The two dictionaries — and why ids must never be hardcoded

The document ends with two dictionaries (`u32 count; u16 id[count]; char name[count][]`). They are
**document-local**: ids are assigned in first-use order, so the same numeric id means different
things in different files.

| | 1800 (1 sample) | 117 (60 samples) |
|---|---:|---:|
| tag names | 15 | **42** (union) |
| attribute names | 13 | **48** (union) |
| dictionary size, most common | 15 / 13 | 42 tags / 44 attrs (58 of 60 files) |
| distinct tag dictionaries among samples | — | **8** (same 42 names, different ids) |
| distinct attribute dictionaries among samples | — | **11** |

Measured id drift across the 60 samples:

| name | ids seen |
|---|---|
| `Name` | `0x8001` in 60/60 |
| `Value` | `0x8002` in 60/60 |
| `Type` | `0x8003` ×49, `0x8004` ×10, `0x8007` ×1 |
| `SourceHash` | `0x8004` ×49, `0x8005` ×8, `0x8006` ×2 |
| `ByteCode` | `0x8006` ×49, `0x8007` ×8, `0x8008` ×2 |

`Name`/`Value` happen to be stable only because they are the first two attributes ever interned.
**Bind by name, never by id** — exactly the rule `README.md` already states for the 117 index, and it
applies to `.fxo` too. `0x8000` is the anonymous/"None" attribute id (used, e.g., for the vertex-layout
name string, §3.5).

Tag names present in 117 and absent in 1800 (all DX12):

`RootSignature`, `RootConstants`, `DescriptorTables`, `Ranges`, `Entries`, `BindlessTables`,
`BindlessDescriptorTableTypes`, `ShaderBinding`, `ShaderDefines`, `Passes`, `StateBlocks`,
`ConstantBuffers`, `ConstantsSRV`, `ConstantsUAV`, `GlobalsSRV`, `GlobalsUAV`, `VertexLayout`,
`UsedVertexLayoutElements`, `Elements`, `RenderTargets0..7`, `States`.

Tag names present in 1800 and absent in 117: the **per-stage** nodes `VertexShader`, `PixelShader`,
`HullShader`, `DomainShader`, `GeometryShader`, `ComputeShader` and their `…Buffers`/`…SRVs`/`…UAVs`
companions, plus `SamplerStateBlocks`. 117 collapsed them into one `Shaders` node with a stage field.

New attribute names in 117 include `ByteCode`, `ByteCodeHash`, `SourceHash` as explicit ids,
`ResourceState`, `Visibility`, `RootSignatureName`, `RootFlags`, `NumDescriptors`, `EntryOffset`,
`ResourceDimension`, `ArraySize`, `GroupID`, `NextType`, `RangeType`, `Topology`,
`UseStaticSamplers`, `UniformParameterValues`, `StateBlockName0..4`, and two leaked C++ member names:
**`m_Type`** and **`m_UseMaterialIndexRootConstant`**.

### 3.5 Tree shape (one sample, all 60 identical in shape)

```
EffectFile
├─ GlobalDefines/<None>[Name, Value]       39…43 defines, in the order the engine adds them
├─ LocalDefines/<None>[Name, Value]        0…N per-variant defines (the effect's own)
├─ GlobalConstantBuffers/<None>/Constants/<None>/Desc/GlobalBinding
├─ LocalConstantBuffers/<None>/Constants/<None>/Desc/GlobalBinding
├─ GlobalResourceConstants/<None>/Desc/GlobalBinding
├─ LocalResourceConstants/<None>/Desc/GlobalBinding
├─ TemplateConstantBuffers/<None>/Constants/<None>/Desc/GlobalBinding
├─ RenderStateBlocks/<None>/States           render/sampler/depth state blocks
├─ Shaders/<None>[Name, Type, SourceHash, ByteCodeHash, ByteCode]    ← the compiled blobs
└─ Techniques/<None>                          exactly one, unnamed, no attributes
   └─ Passes/<None>
      ├─ RootSignature[RootFlags, GlobalTableIndex, UseStaticSamplers]
      │   ├─ RootConstants, DescriptorTables/<None>/<None>/Entries, Ranges
      │   └─ BindlessTables
      ├─ VertexLayout[0x8000 = layout name]   e.g. "P4f_T4f_T4f_T4f_C1c_I1d"
      ├─ UsedVertexLayoutElements/Elements
      ├─ ShaderDefines, Shaders (bindings, no bytecode)
      ├─ StateBlocks, States
      ├─ ConstantBuffers, ConstantsSRV, ConstantsUAV, GlobalsSRV, GlobalsUAV
      └─ RenderTargets0 … RenderTargets7
```

Per-60-sample totals: **1 technique per file** (60/60), **1 … 25 passes** (535 passes total), and
**535 each** of `RootSignature`, `VertexLayout`, `ShaderDefines`, `BindlessTables`,
`DescriptorTables` and `RenderTargets0..7` — i.e. every pass carries its own DX12 root signature,
vertex layout and eight render-target slots.

Two consequences:

* **The technique is anonymous.** In 1800 the technique node carries `Name` ("PlantShadow") and
  `Topology`; in 117 the technique node has **no attributes at all** and `Topology` moved to the
  pass/state level. So a 117 `.fxo` does **not** name its effect or its technique anywhere.
* Only 4 distinct `VertexLayout` name strings occur across the 60 samples (`DebugVtx`,
  `P4f_T4f_T4f_T4f_C1c_I1d`, `DecalVertex`, `P2f`); the actual per-pass element list is under
  `UsedVertexLayoutElements/Elements`.

### 3.6 `GlobalDefines` — parsed in 34,619 of 34,619 files

The block sits immediately after the 24-byte document head, so it can be read without walking the
whole document. Every one of the 34,619 files has it and parses:

| measurement | value |
|---|---:|
| files with a `GlobalDefines` block | **34,619 / 34,619** |
| defines per file (global only) | 39 … 43 |
| distinct global **names** | **46** |
| distinct global `(name, value)` pairs | **48** |
| names present in all 34,619 files | 36 |
| names only some files set | 10 |
| distinct define-name **sequences** | 20 |

Always present in all 34,619 files (36 names): `CAMERA_JITTERED=2`, `CAMERA_MAIN=0`,
`CAMERA_REFLECTION=1`, the 21 `DEBUG_OVERLAY_*` enum values (0 … 31), `DEFAULT_HDR_WHITEPOINT=200`,
`DISABLE_GLOBAL_ILLUMINATION_PROBES`, `ENABLE_TERRAFORM=1`, `FUSION12`,
`INVALID_BINDLESS_TEX_INDEX=4294967295`, `MATERIAL_ALPHA_REF=0.3`, `NUM_OCEAN_BANDS=4`,
`RD_FX_VERSION=0_218`, `RENDERENGINE_LEAN=1`, `SHADER_AA_SAMPLES`, `SHADOW_VOLUME_DAMAGE`,
`VELOCITY_TYPE=float2`.

The 10 that only some files set (count out of 34,619):

| name | files | value |
|---|---:|---|
| `USING_DEFERRED_SHADING` | 17,310 | `1` |
| `USING_FORWARD_SHADING` | 17,309 | `1` |
| `MSAA_ENABLED` | 17,309 | `1` |
| `DISABLE_LSAO_SAMPLING` | 31,157 | — (no value record) |
| `DISABLE_LSSO_SAMPLING` | 31,157 | — |
| `DISABLE_SSAO_SAMPLING` | 10,385 | — |
| `ENABLE_RTGI` | 20,771 | — |
| `ENABLE_SSR` | 10,386 | — |
| `ENABLE_RAYTRACED_REFLECTIONS` | 10,386 | — |
| `ENABLE_LOCAL_SHADOWS` | 13,848 | — |

`USING_DEFERRED_SHADING` and `USING_FORWARD_SHADING` are exactly complementary (17,310 + 17,309 =
34,619), so every file names its shading path. **Ten** of the 46 names have no `Value` record at all
(the `#ifdef`-style switches): the seven `DISABLE_*`/`ENABLE_*` rows above plus
`DISABLE_GLOBAL_ILLUMINATION_PROBES`, `FUSION12` and `SHADOW_VOLUME_DAMAGE`.

Only **one** global define varies in *value* across the population — `SHADER_AA_SAMPLES` is `1` in
22,502 files, `2` in 5,193 and `4` in 6,924. Everything else is a constant string.

`LocalDefines` is the per-variant half and is where the material switches live. Measured on the 60
fully-walked files only: **92 distinct names**, 0 … 32 per file, including `DIFFUSE_ENABLED`,
`NORMAL_ENABLED`, `PARALLAX_MAPPING_ENABLED`, `PUDDLES_ENABLED`, `SELF_SHADOWING_ENABLED`,
`HEIGHT_MAP_ENABLED`, `METALLIC_TEX_ENABLED`, `DOUBLE_SIDED`, `NUM_BONES_PER_VERTEX`,
`MULTI_DYE_CHANNEL_COUNT`, `VERTEX_COLORED_TERRAIN_ADAPTION`, `cUseTerrainTinting`,
`FARM_FIELD_WIND`, `VOLUME_DAMAGE_EFFECT`, `RESPECT_DISPL_MAPPING_FOR_TERRAIN_ADAPTION`,
`DEBUG_TOPOLOGY`, `ENABLE_SPLINE_RENDERING`, `SKINNING_ENABLED` and 34 names ending `_PARAMETERS`
(23 of them `*_MATERIAL_PARAMETERS`). Its population-wide distribution is **not** measured here
(§9) — the head-only pass reads `GlobalDefines` because that block comes first.

Ten full define tables (global then local) are in **Appendix A**.

### 3.7 The 1800 reader parses 117 effects unchanged

`ShaderAudit --file <117 .fxo> --dump <dir>` — which calls `EffectFile.Read` →
`FileDbDocument.Read(…, GameProfiles.Anno1800.FileDb, …)` — decoded a 117 file and dumped
`effect.txt` plus one `.dxbc`/`.asm` per shader:

```
59,248 B  3 shader(s), 13,128 B bytecode, 49 define(s)
  disassembled 3/3 with fxc/dxc
```

An independent reader (`fxo_scan.py`) and the repo's reader agree on the same 60 files: define counts
and shader counts match exactly (60/60), and `dxc -dumpbin` disassembles every blob. The reader works
because it selects `Name`/`Value`/`ByteCode`/`SourceHash` **by name**; a reader that hardcoded the
1800 ids would read garbage (see §3.4).

---

## 4. Anno 1800 vs Anno 117 — same framing, different schema and different bytecode

Byte comparison, 5 × 1800 `.fxo` (1,976 / 125,272 / 158,624 / 882,408 B + one 4,472 B) against the
60 × 117 samples:

| property | Anno 1800 | Anno 117 | same? |
|---|---|---|---|
| first 24 bytes | `000000000200000000000000030000000000000001000000` | identical | **yes**, 5/5 vs 34,619/34,619 |
| last 8 bytes | `08000000fdffffff` | identical | **yes** |
| footer shape | 24 B, sentinel `-3`, reserved 0, unknown 8 | identical | **yes** |
| define encoding | `size,id 0x8001,name` + `size,id 0x8002,value`, pad to 8 | identical | **yes** |
| tag dictionary | 15 names, no DX12 nodes | 42 names incl. root signature / passes / RT0-7 | **no** |
| attribute dictionary | 13 names | 48 names | **no** |
| technique node | `Name` + `Topology` | no attributes; `Topology` per pass | **no** |
| shader node | `Name, Type, SourceHash, ByteCodeSize, ByteCode` (+`NextType` for vs→ps pairs) | `Name, Type, SourceHash, ByteCodeHash, ByteCode` | **no** |
| stage encoding | `Type`: 0 = vs, 4 = ps (sampled) | `Type`: 0 = vs, 3 = gs, 6 = ps, 7 = cs | **no** |
| bytecode container | `DXBC` with parts `RDEF ISGN OSGN SHEX STAT` (fxc, DX11) | `DXBC` with parts `SFI0 ISG1 OSG1 PSV0 STAT ILDN HASH DXIL` (dxc, DX12) | **no** |
| cache path | `data/shaders/cache/<32hex>_<32hex>_<32hex>.fxo` | `data/shaders/cache/windx12/<16hex>_<16hex>_<16hex>_<16hex>.fxo` | **no** |
| size range (whole population) | 1,976 … 882,408 B (median 158,624) | 3,312 … 1,351,672 B (median 471,088) | — |
| files | 56,832 | 34,619 | — |

The `.fxo` in 117 is therefore the **same document family, evolved**: identical framing, footer and
define encoding; a rewritten DX12 node schema; and DXIL instead of DXBC-SHEX. A 1800 reader can open
it (proven, §3.7) but a 1800 *schema* consumer (anything that walks `EffectFile/VertexShader/…`) sees
nothing, because those nodes no longer exist.

---

## 5. DXIL vs DXBC — 420,737 blobs, all DXIL

Bytecode container test on every `.fxo` in the archive (34,619 files, 14,311,498,432 B scanned):

| measurement | value |
|---|---:|
| files containing the `DXBC` container magic `44 58 42 43` | 34,259 |
| files containing neither `DXBC` nor `DXIL` | **360** |
| files containing `DXBC` but no `DXIL` part | **0** |
| `DXBC` occurrences (= shader blobs) | **420,737** |
| `DXIL` occurrences | 1,262,211 = 3 × 420,737 |
| blobs per file | 2 … 64 (mode 13/14) |
| mean blob size | 34,015 B |

So: **no DXBC-SHEX bytecode ships in 117.** Every blob is a standard `DXBC` container whose part
table ends in `DXIL` (parts: `SFI0`, `ISG1`, `OSG1`, `PSV0`, `STAT`, `ILDN`, `HASH`, `DXIL`),
i.e. DXIL compiled by `dxc`. 754/754 blobs in the 60 fully-parsed samples have exactly that part set,
and the 420,737 figure is cross-checked: for all 60 samples the `DXBC` occurrence count equals the
number of `EffectFile/Shaders` nodes exactly (60/60).

The 360 no-bytecode files are **one effect group** (`c3 = 43046152cf266875`), 3,464 … 6,184 B each,
39-43 defines, and no passes at all — a compile target that ships the define/technique shell without
shaders (the `model_tech_artist_*` template family is the obvious candidate, **INFERRED**).

Shader stage, from the `Type` attribute of `EffectFile/Shaders/<None>` (754 blobs, 60 files):
`0` = vertex (352), `3` = geometry (22), `6` = pixel (375), `7` = compute (5). Confirmed against the
blob names (`vs…`/`gs…`/`ps…`/`cs…` prefixes agree with every one of the 754). 76 distinct entry-point
names occur in the sample (`vsModel` 78×, `vsShadow`/`psShadow`/`vsLocalShadow`/`psLocalShadow` 46×,
`vsGhost` 44×, `psModelTransparent` 39×, …). Note `ps = 6`, not 1800's `4` — the enum gained at
least one stage in between (**INFERRED**: a mesh-shader slot, since `prototype_mesh_shader.fx` ships;
not proven).

---

## 6. Effect identity: the path hash chain, and what the exe knows

### 6.1 The `.fxo` does not name itself — but it does name its techniques

No `Name` attribute on `EffectFile` (60/60), and the path carries only hashes. Two things inside the
container are human-readable: the **entry-point names** of its shaders and, **correction
2026-11-28**, the **technique names**.

The earlier statement that a `.fxo` carries "no technique name" is wrong. Each
`EffectFile/Techniques/None` node carries a `Name` attribute, and it is the technique name from the
`.fx` source (`ModelDeferred`, `TerrainDeferred`, `CutOut`, …). Measured on **34,599/34,599 shipped
containers** (`data/shaders/cache/windx12`, 114 `c3` groups, 0 read failures) with the production
reader (`FxoDocument.Read`, `SequenceCore --fxo-identity <117> <csv>`; evidence
[fxo-identity-117-2026-11-28.csv](../evidence/117/fxo-identity-117-2026-11-28.csv)): **34,239
containers carry techniques** and 360 containers in 18 groups are description-only (no technique, the
117 counterpart of 1800's bytecode-less families). Example
(`…_7e72196e0cf6acf3_0000559502982c75.fxo`): `ModelDepthPrepass`, `ModelDeferred`, `ModelForward`,
`ModelTransparent`, `ModelReflection`, `ModelSSR`, `ModelOutline`, `ModelSkin`, `ModelObj2Shadow`,
`ModelLocalShadow`, each with a `p0` pass naming its `VertexShader`/`PixelShader` entry points.

That makes **effect identity recoverable from the shipped data without the name hash**: a group's
technique set plus its shader entry points plus its local-define vocabulary match exactly one shipped
`data/shaders/fx/<effect>.fx` for **83 of 114** groups; 10 groups stay ambiguous and 3 unmatched, and
18 groups are description-only containers with no technique (the 117 counterpart of 1800's 18
bytecode-less families). The ambiguities are real, not a matching defect: `model_tree.fx` and
`model_tree_experimental.fx` include the same two headers and claim the same material defines, and the
`terrain` variants differ only by compile-time defines the container does not carry. Those are
reported as ambiguous by the command rather than resolved by a tie-break.

### 6.1b The 16-hex name fields are not reproducible from the container

The four name fields are 64-bit values (`<c1>_<c2>_<c3>_<c4>`), not 1800's three 128-bit MD5s.
Population measurements over the same 34,599 containers:

| measurement | value |
|---|---|
| distinct `c1` values | **1** (`0fa819bac1ecb3c2`) — a build stamp |
| distinct `c2` values | **1** (`e2581e12708572d9`) — a build stamp |
| `c3` | 114 values; one per effect group (several effects share an identical implementation and are indistinguishable) |
| `c4` unique inside its group | **114/114** groups |
| local-define sets that map to more than one `c4` | **1,242** |

So `c4` is not a function of the stored define text. One container matched `FNV-1a64("debug||<globals>|<locals>")`
exactly (`…_aa572802d8ff27c1_00005d0160c84e2d.fxo`), which is the 1800 `hash3` text template with FNV-1a64
instead of MD5 — but the rule does not reproduce the other families, which is the same limitation
1800 already recorded: the hash consumes the engine's *requested* local vector, and for a container with
non-empty `LocalDefines` that vector is not the one stored in the file (1800: 52,128 such containers,
`docs/anno1800/ANNO1800-06-SHADERS-FXO.md` §3.3). **A factory must therefore index the containers by
reading them, not by recomputing the name.**


### 6.1c The container index the viewer builds, and which build it picks

Because the name cannot be recomputed, the viewer reads the cache once and keeps an index:
`FxoIndex117` (`src/IslandEditor.Formats/Effects/FxoIndex117.cs`) writes
`%TEMP%\IslandEditor\fxo117-index-<file_h.db md5>.tsv` — every container's path, group, global defines,
local defines, entry points and techniques, plus the group→effect match. The layout carries a version
on its first line, so a cache written by an older build is rebuilt instead of being misparsed. Cost on
this install: **34,599 containers in 114 groups read in about 90 s, once per index hash**; a warm cache
is read in under a second. `SequenceCore --fxo-identity` (the evidence table) and the viewer share the
same file, so a reported mapping is the mapping the viewer uses.

`FxoFamily117` then turns a resolved effect into variants. The one decision that is not in the data is
**which global build** to use, and it follows from the frame: the viewer's frame is forward (one colour
target), while 117's engine frame is deferred. The deferred containers compile `psModelDeferred` to
write `GBufferOut` (4 targets), so they cannot be bound here; the forward containers compile
`psModelForward` to `PSOutRTTDefault`, which is the shape this frame has. The rule is therefore:
`USING_FORWARD_SHADING` build, the device's `SHADER_AA_SAMPLES`, then the fewest features the viewer has
no pass for (RTGI, SSR, local shadows, ray-traced reflections) and the most sampling stages off. It is
printed on every use as a **viewer rendering rule**, with the alternatives it was chosen from.

Measured on `model_pbr` (`SequenceCore --fxo-family117 <117> model_pbr`): group
`7e72196e0cf6acf3`, 15,819 containers, **20 global builds** (10 deferred at `SHADER_AA_SAMPLES=1`, 10
forward), 52 local define names. At `SHADER_AA_SAMPLES=1` the rule picks the cost-0 forward build (791
containers; no RTGI/SSR/local shadows/ray-traced reflections, SSAO/LSAO/LSSO sampling off), which yields
**643 variants**. 148 of those local sets map to two containers of the same build — the name hash
consumes a define *order* the file does not store, so the same defines were compiled twice; the first is
kept and the count is printed. `FIND([])` finds nothing because every shipped variant carries at least
one bare material define; a material's computed set is the lookup key, not the empty set.



Tested against 119 shipped `.fx` paths and 273 source files:

| hypothesis | result |
|---|---|
| `c3` = FNV-1a64 of `data/shaders/fx/<name>.fx` | 0 of 119 match |
| `SourceHash` = FNV-1a64 / md5[:8] / sha1[:8] of the source file bytes | 0 of 1,001 stored hashes match |
| `ByteCodeHash` = FNV-1a64 / md5[:8] / sha1[:8] of the `ByteCode` bytes | 0 of 3 tested match |
| `c1`/`c2` = FNV-1a64 of `"windx12"`, `"0_218"`, `"data/shaders/cache"`, `"DXIL"`, … | no match |

So `c1`, `c2`, `SourceHash`, `ByteCodeHash` and `c3` are **UNKNOWN algorithms**. `c3` is nonetheless
useful as an *effect group key*: 114 values for 34,619 variants, with 21 groups of ≥100 variants and
83 of <30 (the largest group, `7e72196e0cf6acf3`, has 15,839 variants — consistent with a
material-parameter matrix over `model_common`-style effects, **INFERRED**).

`c1`/`c2` being constant over all 34,619 files means the cache key is *not* per-effect: **INFERRED**
they are a build/compiler stamp (e.g. engine version + `RD_FX_VERSION=0_218`), but no candidate hash
was found.

### 6.3 What the engine registers (396,163,064 B scan of `Anno117.exe`)

The exe contains **118 distinct UTF-16 `data/shaders…` literals**:

| literal kind | n | note |
|---|---:|---|
| `data/shaders/fx/<effect>.fx` | 93 | the effects the engine names in code |
| `data/shaders/fx/*.fx` | 1 | glob for the same directory |
| `data/shaders/include/<name>.fxh` | 18 | all `constants*.fxh` — the define-bearing headers |
| directory literals | 6 | `data/shaders/`, `…/cache/`, `…/fx/`, `…/include/`, `…/materials/`, `…/materials/*.fxm` |

26 shipped `.fx` have **no** registered path literal: **15 of them are `posteffect_*`** (`posteffect_fsr`
is the only registered one), plus `debug_post`, `imgui`, `misc_cubic2equi`, `overlay`, `probe_gi`, the
four `prototype_*`, `raytrace_ao_denoise` and `raytrace_test`. Separately, the exe holds three *bare*
wide names without a path — `posteffect_fsr.fx`, `posteffect_kuwahara_filter.fx`,
`posteffect_photomode.fx` — and a wide `posteffect.fxh`, a file that **does not ship** (the archive has
`posteffect_blur.fxh` and `posteffect_dof_blur.fxh` instead), i.e. a dangling literal.
The `prototype_*`/`raytrace_test` set is dev/test code (**INFERRED**); where the other 15 post-effect
names are bound is **UNKNOWN** — checked and excluded: the exe's wide literals,
`data/base/config/engine/enginesettings/default.xml` (LOD/view distance only, no shader names) and
every `.xml` under `data/base/config/engine/` (only `ambientsettings/*` + `enginesettings/*` exist).

The exe does **not** contain the string `windx12` (0 ASCII, 0 UTF-16), nor `shaders/cache` as ASCII
(1 UTF-16 occurrence at `0x56005CA`), nor `.fxo` as ASCII (2 UTF-16). So the cache directory name is
composed at run time rather than stored — **INFERRED** from the absence, bounded by a full scan of the
396,163,064-byte image for both encodings.

`DXIL` appears 467× as ASCII in the exe (dxc/DXIL runtime strings) and 0× as UTF-16.

---

## 7. Shader-adjacent data in the other archives

### 7.1 `graphics_engine.rda` — effect **assets**, no pipeline state

```
graphics_engine.rda       177 entries      85,073,690 stored      85,073,690 plain
```

All 177 paths are under `data/base/graphics/engine/` (own directory walk, 177/177):

| ext | files | bytes |
|---|---:|---:|
| `.dds` | 119 | 84,610,016 |
| `.cfg` | 16 | 66,583 |
| `.ifo` | 16 | 20,601 |
| `.bfg` | 16 | 6,904 |
| `.rdm` | 8 | 104,805 |
| `.exr` | 1 | 262,987 |
| `.rdp` | 1 | 1,794 |

It carries the **textures and props for engine effects** — `engine/water/` (`foam01`, `duckweed`,
`waves_small_y`, `particles_spray2/3`), `engine/decals/decal_atlas_01_{diff,norm,metal}_0`,
`engine/sky/moon/{lroc_color_poles_2k,ldem_4_8bit}`, `engine/sky/moon_phases/moon_0`. There is **no**
`.fxo`, `.fx`, `.fxh`, `.fxm`, root signature, pipeline state object or effect manifest in it
(extension census over all 177 entries).

`graphics_engine.rda` is also invisible to `RdaConsole list --all`: its paths collide with the same
`data/base/graphics/engine/...` paths in the graphics archives and the merged `RdaFileSystem` keeps one
entry per path (429,288 listed rows vs 429,641 live index records = 353 shadowed paths). Its directory
had to be read from the archive itself, not from the merged view.

### 7.2 `.pfx` — particle definitions (not shaders)

11 `.pfx` files, all in `config.rda` (scan: all 42 archives via the merged list + the index census).
The exe references them as wide literals `posteffects/*.pfx` and `posteffects/default.pfx`. They are
particle-effect documents consumed by `gpu_particles.fx`/`particle_bindless.fx`; they contain no
shader code.

### 7.3 Everything else

* No archive other than `shaders.rda` contains a `data/shaders/` path (34,915/34,915 resolved to
  `shaders.rda`).
* No `.cso`, `.dxil`, `.h`, `.fxb`, `.spv` or shader-cache binary exists anywhere in the 429,641 live
  index records.

---

## 8. `shaders-117.csv`

34,915 rows, one per entry of `shaders.rda`, sorted by path:

| column | meaning |
|---|---|
| `path` | the archive path, exactly as stored |
| `extension` | lower-case extension |
| `bytes` | plain (uncompressed) size — equals the stored size, nothing is compressed |
| `magic` | `.fxo` → first 8 bytes `0000000002000000` (FileDB record: size 0, id 2 = `EffectFile`); sources → `text` |
| `variant` | `.fxo` → `DXIL` (blob has the `DXIL` part) or `none` (no bytecode); `.fx` → `HLSL effect`; `.fxh` → `HLSL include`; `.fxm` → `material parameters` |
| `has_defines` | `.fxo` → `yes(N)`, N = `GlobalDefines` entries read from the file head (all 34,619 rows); sources → `src(N)`, N = `#define` lines |
| `notes` | `.fxo` → `dxbc=<n>` for every row, plus `parsed: defines=… passes=… techniques=… blobs=…` for the 60 fully-walked files, plus `no bytecode` for the 360 |

Coverage of the CSV, stated plainly: `magic`, `bytes`, `variant` and `has_defines` are measured on
**34,619/34,619** `.fxo`; `passes`/`techniques`/blob detail is measured on **60/34,619** (0.17 %) and
those rows say `head-parsed only` where only the head was read.

---

## 9. What is not established

| question | status |
|---|---|
| what `c1`, `c2`, `c3`, `c4` hash (and therefore which `.fxo` is which effect) | **UNKNOWN** — FNV-1a64 (UTF-8 path and file bytes), md5[:8] (LE and BE), sha1[:8] and a list of literal candidates were all tested, 0 matches (§6.2) |
| what `SourceHash` / `ByteCodeHash` hash | **UNKNOWN** — not the source bytes, not the bytecode bytes |
| where the 15 unregistered `posteffect_*` effects are bound | **UNKNOWN** — not in the exe literals, not in `enginesettings/*.xml` |
| why 1800's footer node count exceeds `tags+attrs+1` in 3 of 5 samples | **UNKNOWN**; 117 is exact (60/60) |
| the `Type` enum's full range (is there a mesh-shader value between 4 and 6?) | **INFERRED** from `prototype_mesh_shader.fx`; not proven |
| whether the 4 directory blocks map 1:1 to the 4 extensions | **INFERRED** from exact count equality |
| how `LocalDefines` vary across the population | measured only on the 60 full walks (92 distinct local names), not on 34,619 |
| whether the 360 bytecode-free `.fxo` are the `model_tech_artist_*` family | **INFERRED** |
| how the engine decides which `.fxo` to load for a draw (the cache-key algorithm) | **UNKNOWN**; would need Ghidra on `Anno117.exe` |
| whether `RD_FX_VERSION=0_218` gates the cache | **UNKNOWN** |

---

## 10. Evidence index

| claim | source |
|---|---|
| 34,915 entries / 14,316,078,447 B / no compression | `RdaConsole info <117> shaders.rda` |
| file length 14,370,849,780 B, 4 blocks, offsets, `next` chain to EOF, every entry 2048-aligned | own header/block walk (`rda_dir.py`) + raw `hex` at `0x310` and the last 32 B |
| extension histogram, path tree | `shaders_dir.tsv` (34,915 rows) |
| `.fxo` head/footer constants 34,619/34,619 | `full_scan.py` (whole archive) |
| `GlobalDefines` in 34,619/34,619, 39…43 defines, 46 names, 20 sequences | `full_scan.py` head parse |
| record framing, define encoding, dictionary contents, tree, techniques/passes | `fxo_scan.py` on 60 files + `dump1\effect.txt` from `ShaderAudit` |
| 420,737 blobs, all DXIL, 360 empty | `full_scan.py` (`DXBC`/`DXIL` counts) cross-checked on 60/60 against parsed shader nodes |
| stage `Type` values | 754 blob names vs `Type` in `fxo_scan.json` |
| 1800 census 56,832 / 9,202,344,272, and 89 + 67 + 12 sources | `RdaConsole info/find <1800> data1.rda`, `find "data/shaders/*"` |
| 1800 framing/DXBC comparison | `fxo1800/s1..s4.fxo`, `a.fxo` walked with the same tool |
| source counts, techniques, passes, includes, defines | `src_analysis.py`, `cmp_src.py` over the 296 extracted files |
| 118 wide `data/shaders` literals, 467 `DXIL`, 0 `windx12` | `exe_scan.py`, `exe_strings.py` over all 396,163,064 B |
| `graphics_engine.rda` 177 entries / extension census | `RdaConsole info` + `ge_dir.tsv` |
| 11 `.pfx` in `config.rda` | merged list over 42 archives + `format_audit.py --profile 117` |

---

## Appendix A — ten define tables, verbatim

Sampled at ranks 0, 6, 12, 18, 24, 30, 36, 42, 48 and 59 of the size-sorted 60-file sample (3,312 B …
1,351,672 B). Each list is the document's defines **in document order**: `GlobalDefines` always comes
first (39 … 43 entries), so everything after those is `LocalDefines`. `NAME=value` means a Value
record was present; a bare `NAME` means the define has no value record.

### 0fa819bac1ecb3c2_a5e40bf2745d8052_4cad09f0d3009088_113630e9f1acc2fc.fxo
3312 B, effect key 4cad09f0d3009088, 0 shader(s), 0 pass(es), 39 define(s)
    CAMERA_JITTERED=2 CAMERA_MAIN=0 CAMERA_REFLECTION=1 DEBUG_OVERLAY_ALBEDO=11 DEBUG_OVERLAY_AMBIENT=22 DEBUG_OVERLAY_AO=17
    DEBUG_OVERLAY_BASE_COLOR_EXTREME=24 DEBUG_OVERLAY_BASE_COLOR_OCCLUDED=25 DEBUG_OVERLAY_BLOOM=27 DEBUG_OVERLAY_DEBUG=31 DEBUG_OVERLAY_GLOSS=12
    DEBUG_OVERLAY_MATERIAL_AO=16 DEBUG_OVERLAY_METAL=13 DEBUG_OVERLAY_NONE=0 DEBUG_OVERLAY_NORMAL=14 DEBUG_OVERLAY_PARTICLE_OVERDRAW=29
    DEBUG_OVERLAY_RAYTRACED_GI=20 DEBUG_OVERLAY_RAYTRACED_REFLECTIONS=21 DEBUG_OVERLAY_REFLECTION_RATE=23 DEBUG_OVERLAY_SELF_SHADOW=15
    DEBUG_OVERLAY_SHADER_PROFILER=9 DEBUG_OVERLAY_SO=18 DEBUG_OVERLAY_SSS=7 DEBUG_OVERLAY_VERTEX_COLORS=8 DEFAULT_HDR_WHITEPOINT=200
    DISABLE_GLOBAL_ILLUMINATION_PROBES ENABLE_LOCAL_SHADOWS ENABLE_SSR ENABLE_TERRAFORM=1 FUSION12 INVALID_BINDLESS_TEX_INDEX=4294967295
    MATERIAL_ALPHA_REF=0.3 NUM_OCEAN_BANDS=4 RD_FX_VERSION=0_218 RENDERENGINE_LEAN=1 SHADER_AA_SAMPLES=1 SHADOW_VOLUME_DAMAGE USING_DEFERRED_SHADING=1
    VELOCITY_TYPE=float2

### 0fa819bac1ecb3c2_a5e40bf2745d8052_aa572802d8ff27c1_7487af017e74f95f.fxo
97784 B, effect key aa572802d8ff27c1, 2 shader(s), 1 pass(es), 45 define(s)
    CAMERA_JITTERED=2 CAMERA_MAIN=0 CAMERA_REFLECTION=1 DEBUG_OVERLAY_ALBEDO=11 DEBUG_OVERLAY_AMBIENT=22 DEBUG_OVERLAY_AO=17
    DEBUG_OVERLAY_BASE_COLOR_EXTREME=24 DEBUG_OVERLAY_BASE_COLOR_OCCLUDED=25 DEBUG_OVERLAY_BLOOM=27 DEBUG_OVERLAY_DEBUG=31 DEBUG_OVERLAY_GLOSS=12
    DEBUG_OVERLAY_MATERIAL_AO=16 DEBUG_OVERLAY_METAL=13 DEBUG_OVERLAY_NONE=0 DEBUG_OVERLAY_NORMAL=14 DEBUG_OVERLAY_PARTICLE_OVERDRAW=29
    DEBUG_OVERLAY_RAYTRACED_GI=20 DEBUG_OVERLAY_RAYTRACED_REFLECTIONS=21 DEBUG_OVERLAY_REFLECTION_RATE=23 DEBUG_OVERLAY_SELF_SHADOW=15
    DEBUG_OVERLAY_SHADER_PROFILER=9 DEBUG_OVERLAY_SO=18 DEBUG_OVERLAY_SSS=7 DEBUG_OVERLAY_VERTEX_COLORS=8 DEFAULT_HDR_WHITEPOINT=200
    DISABLE_GLOBAL_ILLUMINATION_PROBES ENABLE_LOCAL_SHADOWS ENABLE_SSR ENABLE_TERRAFORM=1 FUSION12 INVALID_BINDLESS_TEX_INDEX=4294967295
    MATERIAL_ALPHA_REF=0.3 NUM_OCEAN_BANDS=4 RD_FX_VERSION=0_218 RENDERENGINE_LEAN=1 SHADER_AA_SAMPLES=1 SHADOW_VOLUME_DAMAGE USING_DEFERRED_SHADING=1
    VELOCITY_TYPE=float2 DEBUG_ZENABLE DEBUG_ALPHABLEND DEBUG_LIT DEBUG_NOWATERCLIP DEBUG_INSTANCING_ENABLED DEBUG_TOPOLOGY=LineList

### 0fa819bac1ecb3c2_a5e40bf2745d8052_64fbb9aa2f9d9b66_aa6874fcdfe2f964.fxo
270200 B, effect key 64fbb9aa2f9d9b66, 8 shader(s), 10 pass(es), 62 define(s)
    CAMERA_JITTERED=2 CAMERA_MAIN=0 CAMERA_REFLECTION=1 DEBUG_OVERLAY_ALBEDO=11 DEBUG_OVERLAY_AMBIENT=22 DEBUG_OVERLAY_AO=17
    DEBUG_OVERLAY_BASE_COLOR_EXTREME=24 DEBUG_OVERLAY_BASE_COLOR_OCCLUDED=25 DEBUG_OVERLAY_BLOOM=27 DEBUG_OVERLAY_DEBUG=31 DEBUG_OVERLAY_GLOSS=12
    DEBUG_OVERLAY_MATERIAL_AO=16 DEBUG_OVERLAY_METAL=13 DEBUG_OVERLAY_NONE=0 DEBUG_OVERLAY_NORMAL=14 DEBUG_OVERLAY_PARTICLE_OVERDRAW=29
    DEBUG_OVERLAY_RAYTRACED_GI=20 DEBUG_OVERLAY_RAYTRACED_REFLECTIONS=21 DEBUG_OVERLAY_REFLECTION_RATE=23 DEBUG_OVERLAY_SELF_SHADOW=15
    DEBUG_OVERLAY_SHADER_PROFILER=9 DEBUG_OVERLAY_SO=18 DEBUG_OVERLAY_SSS=7 DEBUG_OVERLAY_VERTEX_COLORS=8 DEFAULT_HDR_WHITEPOINT=200
    DISABLE_GLOBAL_ILLUMINATION_PROBES DISABLE_LSAO_SAMPLING DISABLE_LSSO_SAMPLING DISABLE_SSAO_SAMPLING ENABLE_RAYTRACED_REFLECTIONS ENABLE_RTGI
    ENABLE_TERRAFORM=1 FUSION12 INVALID_BINDLESS_TEX_INDEX=4294967295 MATERIAL_ALPHA_REF=0.3 NUM_OCEAN_BANDS=4 RD_FX_VERSION=0_218 RENDERENGINE_LEAN=1
    SHADER_AA_SAMPLES=1 SHADOW_VOLUME_DAMAGE USING_DEFERRED_SHADING=1 VELOCITY_TYPE=float2 ENABLE_SPLINE_RENDERING NUM_BONES_PER_VERTEX=0
    ENABLE_TERRAIN_TINTING_MATERIAL_PARAMETERS ENABLE_NORMAL_MATERIAL_PARAMETERS ENABLE_OPACITY_MATERIAL_PARAMETERS ENABLE_SHEEN_MATERIAL_PARAMETERS
    ENABLE_UV_TRANSFORM_MATERIAL_PARAMETERS ENABLE_HEIGHT_MAP_MATERIAL_PARAMETERS ENABLE_HEIGHT_MAP_BASED_WETNESS_PARAMETERS
    ENABLE_TERRAIN_ADAPTION_PARAMETERS ENABLE_WORLD_SPACE_TILING_PARAMETERS ENABLE_SPLAT_MAP_PARAMETERS METALLIC_TEX_ENABLED DIFFUSE_ENABLED
    PUDDLES_ENABLED NORMAL_ENABLED PARALLAX_MAPPING_ENABLED SELF_SHADOWING_ENABLED RESPECT_DISPL_MAPPING_FOR_TERRAIN_ADAPTION SPLAT_RED_ENABLED

### 0fa819bac1ecb3c2_a5e40bf2745d8052_96a9334de9ea137e_18fef1fb5b0a9e11.fxo
399512 B, effect key 96a9334de9ea137e, 10 shader(s), 10 pass(es), 62 define(s)
    CAMERA_JITTERED=2 CAMERA_MAIN=0 CAMERA_REFLECTION=1 DEBUG_OVERLAY_ALBEDO=11 DEBUG_OVERLAY_AMBIENT=22 DEBUG_OVERLAY_AO=17
    DEBUG_OVERLAY_BASE_COLOR_EXTREME=24 DEBUG_OVERLAY_BASE_COLOR_OCCLUDED=25 DEBUG_OVERLAY_BLOOM=27 DEBUG_OVERLAY_DEBUG=31 DEBUG_OVERLAY_GLOSS=12
    DEBUG_OVERLAY_MATERIAL_AO=16 DEBUG_OVERLAY_METAL=13 DEBUG_OVERLAY_NONE=0 DEBUG_OVERLAY_NORMAL=14 DEBUG_OVERLAY_PARTICLE_OVERDRAW=29
    DEBUG_OVERLAY_RAYTRACED_GI=20 DEBUG_OVERLAY_RAYTRACED_REFLECTIONS=21 DEBUG_OVERLAY_REFLECTION_RATE=23 DEBUG_OVERLAY_SELF_SHADOW=15
    DEBUG_OVERLAY_SHADER_PROFILER=9 DEBUG_OVERLAY_SO=18 DEBUG_OVERLAY_SSS=7 DEBUG_OVERLAY_VERTEX_COLORS=8 DEFAULT_HDR_WHITEPOINT=200
    DISABLE_GLOBAL_ILLUMINATION_PROBES DISABLE_LSAO_SAMPLING DISABLE_LSSO_SAMPLING ENABLE_RTGI ENABLE_TERRAFORM=1 FUSION12
    INVALID_BINDLESS_TEX_INDEX=4294967295 MATERIAL_ALPHA_REF=0.3 NUM_OCEAN_BANDS=4 RD_FX_VERSION=0_218 RENDERENGINE_LEAN=1 SHADER_AA_SAMPLES=1
    SHADOW_VOLUME_DAMAGE USING_DEFERRED_SHADING=1 VELOCITY_TYPE=float2 VOLUME_DAMAGE_EFFECT NUM_BONES_PER_VERTEX=0
    ENABLE_TERRAIN_TINTING_MATERIAL_PARAMETERS ENABLE_NORMAL_MATERIAL_PARAMETERS ENABLE_OPACITY_MATERIAL_PARAMETERS ENABLE_SHEEN_MATERIAL_PARAMETERS
    ENABLE_UV_TRANSFORM_MATERIAL_PARAMETERS ENABLE_HEIGHT_MAP_MATERIAL_PARAMETERS ENABLE_HEIGHT_MAP_BASED_WETNESS_PARAMETERS
    ENABLE_ALPHA_TEXTURE_PARAMETERS ENABLE_TERRAIN_ADAPTION_PARAMETERS ENABLE_DAMAGE_PARAMETERS ENABLE_WORLD_SPACE_TILING_PARAMETERS
    ENABLE_RENDER_BEFORE_DECALS_MATERIAL_PARAMETERS ENABLE_TEXTURE_ATLAS_PARAMETERS ENABLE_GBUFFER_BLENDING_PARAMETERS DIFFUSE_ENABLED PUDDLES_ENABLED
    NORMAL_ENABLED HEIGHT_MAP_ENABLED PARALLAX_MAPPING_ENABLED SELF_SHADOWING_ENABLED

### 0fa819bac1ecb3c2_a5e40bf2745d8052_7e72196e0cf6acf3_241b2a11bd594093.fxo
458976 B, effect key 7e72196e0cf6acf3, 14 shader(s), 10 pass(es), 66 define(s)
    CAMERA_JITTERED=2 CAMERA_MAIN=0 CAMERA_REFLECTION=1 DEBUG_OVERLAY_ALBEDO=11 DEBUG_OVERLAY_AMBIENT=22 DEBUG_OVERLAY_AO=17
    DEBUG_OVERLAY_BASE_COLOR_EXTREME=24 DEBUG_OVERLAY_BASE_COLOR_OCCLUDED=25 DEBUG_OVERLAY_BLOOM=27 DEBUG_OVERLAY_DEBUG=31 DEBUG_OVERLAY_GLOSS=12
    DEBUG_OVERLAY_MATERIAL_AO=16 DEBUG_OVERLAY_METAL=13 DEBUG_OVERLAY_NONE=0 DEBUG_OVERLAY_NORMAL=14 DEBUG_OVERLAY_PARTICLE_OVERDRAW=29
    DEBUG_OVERLAY_RAYTRACED_GI=20 DEBUG_OVERLAY_RAYTRACED_REFLECTIONS=21 DEBUG_OVERLAY_REFLECTION_RATE=23 DEBUG_OVERLAY_SELF_SHADOW=15
    DEBUG_OVERLAY_SHADER_PROFILER=9 DEBUG_OVERLAY_SO=18 DEBUG_OVERLAY_SSS=7 DEBUG_OVERLAY_VERTEX_COLORS=8 DEFAULT_HDR_WHITEPOINT=200
    DISABLE_GLOBAL_ILLUMINATION_PROBES DISABLE_LSAO_SAMPLING DISABLE_LSSO_SAMPLING ENABLE_TERRAFORM=1 FUSION12 INVALID_BINDLESS_TEX_INDEX=4294967295
    MATERIAL_ALPHA_REF=0.3 NUM_OCEAN_BANDS=4 RD_FX_VERSION=0_218 RENDERENGINE_LEAN=1 SHADER_AA_SAMPLES=1 SHADOW_VOLUME_DAMAGE USING_DEFERRED_SHADING=1
    VELOCITY_TYPE=float2 NUM_BONES_PER_VERTEX=0 ENABLE_HEIGHT_MAP_MATERIAL_PARAMETERS ENABLE_HEIGHT_MAP_BASED_WETNESS_PARAMETERS
    ENABLE_NORMAL_MATERIAL_PARAMETERS ENABLE_WATER_CUTOUT_MATERIAL_PARAMETERS ENABLE_WIND_RIPPLES_MATERIAL_PARAMETERS
    ENABLE_TEXTURE_SCROLLING_MATERIAL_PARAMETERS ENABLE_DYE_MASK_MATERIAL_PARAMETERS ENABLE_SHEEN_MATERIAL_PARAMETERS
    ENABLE_MATERIAL_BLEND_MATERIAL_PARAMETERS ENABLE_UV_TRANSFORM_MATERIAL_PARAMETERS ENABLE_MODEL_GLOW_MATERIAL_PARAMETERS
    ENABLE_NIGHT_GLOW_MATERIAL_PARAMETERS ENABLE_WINDOW_INTERIOR_PARAMETERS ENABLE_TERRAIN_TINTING_MATERIAL_PARAMETERS
    ENABLE_RENDER_BEFORE_DECALS_MATERIAL_PARAMETERS ENABLE_BACKFACE_MATERIAL_PARAMETERS ENABLE_TERRAIN_ADAPTION_PARAMETERS ENABLE_DAMAGE_PARAMETERS
    ENABLE_WORLD_SPACE_TILING_PARAMETERS METALLIC_TEX_ENABLED DIFFUSE_ENABLED PUDDLES_ENABLED NORMAL_ENABLED DYE_MASK_ENABLED MULTI_DYE_CHANNEL_COUNT=1
    PARALLAX_MAPPING_ENABLED

### 0fa819bac1ecb3c2_a5e40bf2745d8052_7e72196e0cf6acf3_b83d119af14e45b2.fxo
471880 B, effect key 7e72196e0cf6acf3, 13 shader(s), 10 pass(es), 71 define(s)
    CAMERA_JITTERED=2 CAMERA_MAIN=0 CAMERA_REFLECTION=1 DEBUG_OVERLAY_ALBEDO=11 DEBUG_OVERLAY_AMBIENT=22 DEBUG_OVERLAY_AO=17
    DEBUG_OVERLAY_BASE_COLOR_EXTREME=24 DEBUG_OVERLAY_BASE_COLOR_OCCLUDED=25 DEBUG_OVERLAY_BLOOM=27 DEBUG_OVERLAY_DEBUG=31 DEBUG_OVERLAY_GLOSS=12
    DEBUG_OVERLAY_MATERIAL_AO=16 DEBUG_OVERLAY_METAL=13 DEBUG_OVERLAY_NONE=0 DEBUG_OVERLAY_NORMAL=14 DEBUG_OVERLAY_PARTICLE_OVERDRAW=29
    DEBUG_OVERLAY_RAYTRACED_GI=20 DEBUG_OVERLAY_RAYTRACED_REFLECTIONS=21 DEBUG_OVERLAY_REFLECTION_RATE=23 DEBUG_OVERLAY_SELF_SHADOW=15
    DEBUG_OVERLAY_SHADER_PROFILER=9 DEBUG_OVERLAY_SO=18 DEBUG_OVERLAY_SSS=7 DEBUG_OVERLAY_VERTEX_COLORS=8 DEFAULT_HDR_WHITEPOINT=200
    DISABLE_GLOBAL_ILLUMINATION_PROBES DISABLE_LSAO_SAMPLING DISABLE_LSSO_SAMPLING DISABLE_SSAO_SAMPLING ENABLE_RTGI ENABLE_TERRAFORM=1 FUSION12
    INVALID_BINDLESS_TEX_INDEX=4294967295 MATERIAL_ALPHA_REF=0.3 MSAA_ENABLED=1 NUM_OCEAN_BANDS=4 RD_FX_VERSION=0_218 RENDERENGINE_LEAN=1
    SHADER_AA_SAMPLES=1 SHADOW_VOLUME_DAMAGE USING_FORWARD_SHADING=1 VELOCITY_TYPE=float2 NUM_BONES_PER_VERTEX=0 ENABLE_HEIGHT_MAP_MATERIAL_PARAMETERS
    ENABLE_HEIGHT_MAP_BASED_WETNESS_PARAMETERS ENABLE_NORMAL_MATERIAL_PARAMETERS ENABLE_WATER_CUTOUT_MATERIAL_PARAMETERS
    ENABLE_WIND_RIPPLES_MATERIAL_PARAMETERS ENABLE_TEXTURE_SCROLLING_MATERIAL_PARAMETERS ENABLE_DYE_MASK_MATERIAL_PARAMETERS
    ENABLE_SHEEN_MATERIAL_PARAMETERS ENABLE_MATERIAL_BLEND_MATERIAL_PARAMETERS ENABLE_UV_TRANSFORM_MATERIAL_PARAMETERS
    ENABLE_MODEL_GLOW_MATERIAL_PARAMETERS ENABLE_NIGHT_GLOW_MATERIAL_PARAMETERS ENABLE_WINDOW_INTERIOR_PARAMETERS
    ENABLE_TERRAIN_TINTING_MATERIAL_PARAMETERS ENABLE_RENDER_BEFORE_DECALS_MATERIAL_PARAMETERS ENABLE_BACKFACE_MATERIAL_PARAMETERS
    ENABLE_TERRAIN_ADAPTION_PARAMETERS ENABLE_DAMAGE_PARAMETERS ENABLE_WORLD_SPACE_TILING_PARAMETERS METALLIC_TEX_ENABLED DIFFUSE_ENABLED PUDDLES_ENABLED
    NORMAL_ENABLED MULTI_DYE_CHANNEL_COUNT=1 HEIGHT_MAP_ENABLED PARALLAX_MAPPING_ENABLED SELF_SHADOWING_ENABLED RESPECT_DISPL_MAPPING_FOR_TERRAIN_ADAPTION

### 0fa819bac1ecb3c2_a5e40bf2745d8052_7e72196e0cf6acf3_471ae55568c85ca4.fxo
484272 B, effect key 7e72196e0cf6acf3, 13 shader(s), 10 pass(es), 71 define(s)
    CAMERA_JITTERED=2 CAMERA_MAIN=0 CAMERA_REFLECTION=1 DEBUG_OVERLAY_ALBEDO=11 DEBUG_OVERLAY_AMBIENT=22 DEBUG_OVERLAY_AO=17
    DEBUG_OVERLAY_BASE_COLOR_EXTREME=24 DEBUG_OVERLAY_BASE_COLOR_OCCLUDED=25 DEBUG_OVERLAY_BLOOM=27 DEBUG_OVERLAY_DEBUG=31 DEBUG_OVERLAY_GLOSS=12
    DEBUG_OVERLAY_MATERIAL_AO=16 DEBUG_OVERLAY_METAL=13 DEBUG_OVERLAY_NONE=0 DEBUG_OVERLAY_NORMAL=14 DEBUG_OVERLAY_PARTICLE_OVERDRAW=29
    DEBUG_OVERLAY_RAYTRACED_GI=20 DEBUG_OVERLAY_RAYTRACED_REFLECTIONS=21 DEBUG_OVERLAY_REFLECTION_RATE=23 DEBUG_OVERLAY_SELF_SHADOW=15
    DEBUG_OVERLAY_SHADER_PROFILER=9 DEBUG_OVERLAY_SO=18 DEBUG_OVERLAY_SSS=7 DEBUG_OVERLAY_VERTEX_COLORS=8 DEFAULT_HDR_WHITEPOINT=200
    DISABLE_GLOBAL_ILLUMINATION_PROBES DISABLE_LSAO_SAMPLING DISABLE_LSSO_SAMPLING ENABLE_LOCAL_SHADOWS ENABLE_RTGI ENABLE_SSR ENABLE_TERRAFORM=1 FUSION12
    INVALID_BINDLESS_TEX_INDEX=4294967295 MATERIAL_ALPHA_REF=0.3 MSAA_ENABLED=1 NUM_OCEAN_BANDS=4 RD_FX_VERSION=0_218 RENDERENGINE_LEAN=1
    SHADER_AA_SAMPLES=4 SHADOW_VOLUME_DAMAGE USING_FORWARD_SHADING=1 VELOCITY_TYPE=float2 NUM_BONES_PER_VERTEX=3 ENABLE_HEIGHT_MAP_MATERIAL_PARAMETERS
    ENABLE_HEIGHT_MAP_BASED_WETNESS_PARAMETERS ENABLE_NORMAL_MATERIAL_PARAMETERS ENABLE_WATER_CUTOUT_MATERIAL_PARAMETERS
    ENABLE_WIND_RIPPLES_MATERIAL_PARAMETERS ENABLE_TEXTURE_SCROLLING_MATERIAL_PARAMETERS ENABLE_DYE_MASK_MATERIAL_PARAMETERS
    ENABLE_SHEEN_MATERIAL_PARAMETERS ENABLE_MATERIAL_BLEND_MATERIAL_PARAMETERS ENABLE_UV_TRANSFORM_MATERIAL_PARAMETERS
    ENABLE_MODEL_GLOW_MATERIAL_PARAMETERS ENABLE_NIGHT_GLOW_MATERIAL_PARAMETERS ENABLE_WINDOW_INTERIOR_PARAMETERS
    ENABLE_TERRAIN_TINTING_MATERIAL_PARAMETERS ENABLE_RENDER_BEFORE_DECALS_MATERIAL_PARAMETERS ENABLE_BACKFACE_MATERIAL_PARAMETERS
    ENABLE_TERRAIN_ADAPTION_PARAMETERS ENABLE_DAMAGE_PARAMETERS ENABLE_WORLD_SPACE_TILING_PARAMETERS METALLIC_TEX_ENABLED DIFFUSE_ENABLED PUDDLES_ENABLED
    NORMAL_ENABLED DYE_MASK_ENABLED MULTI_DYE_ENABLED MULTI_DYE_CHANNEL_COUNT=1 PARALLAX_MAPPING_ENABLED

### 0fa819bac1ecb3c2_a5e40bf2745d8052_7e72196e0cf6acf3_8b966f4ad38438ac.fxo
494752 B, effect key 7e72196e0cf6acf3, 14 shader(s), 10 pass(es), 71 define(s)
    CAMERA_JITTERED=2 CAMERA_MAIN=0 CAMERA_REFLECTION=1 DEBUG_OVERLAY_ALBEDO=11 DEBUG_OVERLAY_AMBIENT=22 DEBUG_OVERLAY_AO=17
    DEBUG_OVERLAY_BASE_COLOR_EXTREME=24 DEBUG_OVERLAY_BASE_COLOR_OCCLUDED=25 DEBUG_OVERLAY_BLOOM=27 DEBUG_OVERLAY_DEBUG=31 DEBUG_OVERLAY_GLOSS=12
    DEBUG_OVERLAY_MATERIAL_AO=16 DEBUG_OVERLAY_METAL=13 DEBUG_OVERLAY_NONE=0 DEBUG_OVERLAY_NORMAL=14 DEBUG_OVERLAY_PARTICLE_OVERDRAW=29
    DEBUG_OVERLAY_RAYTRACED_GI=20 DEBUG_OVERLAY_RAYTRACED_REFLECTIONS=21 DEBUG_OVERLAY_REFLECTION_RATE=23 DEBUG_OVERLAY_SELF_SHADOW=15
    DEBUG_OVERLAY_SHADER_PROFILER=9 DEBUG_OVERLAY_SO=18 DEBUG_OVERLAY_SSS=7 DEBUG_OVERLAY_VERTEX_COLORS=8 DEFAULT_HDR_WHITEPOINT=200
    DISABLE_GLOBAL_ILLUMINATION_PROBES DISABLE_LSAO_SAMPLING DISABLE_LSSO_SAMPLING ENABLE_LOCAL_SHADOWS ENABLE_SSR ENABLE_TERRAFORM=1 FUSION12
    INVALID_BINDLESS_TEX_INDEX=4294967295 MATERIAL_ALPHA_REF=0.3 NUM_OCEAN_BANDS=4 RD_FX_VERSION=0_218 RENDERENGINE_LEAN=1 SHADER_AA_SAMPLES=1
    SHADOW_VOLUME_DAMAGE USING_DEFERRED_SHADING=1 VELOCITY_TYPE=float2 ENABLE_SPLINE_RENDERING NUM_BONES_PER_VERTEX=0 ENABLE_HEIGHT_MAP_MATERIAL_PARAMETERS
    ENABLE_HEIGHT_MAP_BASED_WETNESS_PARAMETERS ENABLE_NORMAL_MATERIAL_PARAMETERS ENABLE_WATER_CUTOUT_MATERIAL_PARAMETERS
    ENABLE_WIND_RIPPLES_MATERIAL_PARAMETERS ENABLE_TEXTURE_SCROLLING_MATERIAL_PARAMETERS ENABLE_DYE_MASK_MATERIAL_PARAMETERS
    ENABLE_SHEEN_MATERIAL_PARAMETERS ENABLE_MATERIAL_BLEND_MATERIAL_PARAMETERS ENABLE_UV_TRANSFORM_MATERIAL_PARAMETERS
    ENABLE_MODEL_GLOW_MATERIAL_PARAMETERS ENABLE_NIGHT_GLOW_MATERIAL_PARAMETERS ENABLE_WINDOW_INTERIOR_PARAMETERS
    ENABLE_TERRAIN_TINTING_MATERIAL_PARAMETERS ENABLE_RENDER_BEFORE_DECALS_MATERIAL_PARAMETERS ENABLE_BACKFACE_MATERIAL_PARAMETERS
    ENABLE_TERRAIN_ADAPTION_PARAMETERS ENABLE_DAMAGE_PARAMETERS ENABLE_WORLD_SPACE_TILING_PARAMETERS METALLIC_TEX_ENABLED DIFFUSE_ENABLED PUDDLES_ENABLED
    NORMAL_ENABLED MULTI_DYE_CHANNEL_COUNT=1 PARALLAX_MAPPING_ENABLED VERTEX_COLORED_TERRAIN_ADAPTION VERTEX_COLORED_LOCAL_PIVOTS ENABLE_UV_TRANSFORM

### 0fa819bac1ecb3c2_a5e40bf2745d8052_917c923c0c8949a1_27bf0318f0e4451f.fxo
504784 B, effect key 917c923c0c8949a1, 14 shader(s), 10 pass(es), 57 define(s)
    CAMERA_JITTERED=2 CAMERA_MAIN=0 CAMERA_REFLECTION=1 DEBUG_OVERLAY_ALBEDO=11 DEBUG_OVERLAY_AMBIENT=22 DEBUG_OVERLAY_AO=17
    DEBUG_OVERLAY_BASE_COLOR_EXTREME=24 DEBUG_OVERLAY_BASE_COLOR_OCCLUDED=25 DEBUG_OVERLAY_BLOOM=27 DEBUG_OVERLAY_DEBUG=31 DEBUG_OVERLAY_GLOSS=12
    DEBUG_OVERLAY_MATERIAL_AO=16 DEBUG_OVERLAY_METAL=13 DEBUG_OVERLAY_NONE=0 DEBUG_OVERLAY_NORMAL=14 DEBUG_OVERLAY_PARTICLE_OVERDRAW=29
    DEBUG_OVERLAY_RAYTRACED_GI=20 DEBUG_OVERLAY_RAYTRACED_REFLECTIONS=21 DEBUG_OVERLAY_REFLECTION_RATE=23 DEBUG_OVERLAY_SELF_SHADOW=15
    DEBUG_OVERLAY_SHADER_PROFILER=9 DEBUG_OVERLAY_SO=18 DEBUG_OVERLAY_SSS=7 DEBUG_OVERLAY_VERTEX_COLORS=8 DEFAULT_HDR_WHITEPOINT=200
    DISABLE_GLOBAL_ILLUMINATION_PROBES ENABLE_LOCAL_SHADOWS ENABLE_SSR ENABLE_TERRAFORM=1 FUSION12 INVALID_BINDLESS_TEX_INDEX=4294967295
    MATERIAL_ALPHA_REF=0.3 NUM_OCEAN_BANDS=4 RD_FX_VERSION=0_218 RENDERENGINE_LEAN=1 SHADER_AA_SAMPLES=1 SHADOW_VOLUME_DAMAGE USING_DEFERRED_SHADING=1
    VELOCITY_TYPE=float2 NUM_BONES_PER_VERTEX=0 ENABLE_NORMAL_MATERIAL_PARAMETERS ENABLE_ALIGN_TO_TERRAIN_NORMAL_MATERIAL_PARAMETERS
    ENABLE_FARM_FIELD_MATERIAL_PARAMETERS ENABLE_BACKFACE_MATERIAL_PARAMETERS ENABLE_SHADOW_ALPHA_REF_MATERIAL_PARAMETERS
    ENABLE_CAM_DEPEND_ALPHA_MATERIAL_PARAMETERS ENABLE_SUN_LIT_SPOT_MATERIAL_PARAMETERS ENABLE_TERRAIN_ADAPTION_PARAMETERS
    ENABLE_TERRAIN_TINTING_MATERIAL_PARAMETERS ENABLE_SHEEN_MATERIAL_PARAMETERS DIFFUSE_ENABLED PUDDLES_ENABLED NORMAL_ENABLED
    VERTEX_COLORED_TERRAIN_ADAPTION VERTEX_COLORED_LOCAL_PIVOTS cUseTerrainTinting FARM_FIELD_WIND

### 0fa819bac1ecb3c2_a5e40bf2745d8052_a52fef47b161e5a9_10b8a8125a247937.fxo
1351672 B, effect key a52fef47b161e5a9, 64 shader(s), 25 pass(es), 45 define(s)
    CAMERA_JITTERED=2 CAMERA_MAIN=0 CAMERA_REFLECTION=1 DEBUG_OVERLAY_ALBEDO=11 DEBUG_OVERLAY_AMBIENT=22 DEBUG_OVERLAY_AO=17
    DEBUG_OVERLAY_BASE_COLOR_EXTREME=24 DEBUG_OVERLAY_BASE_COLOR_OCCLUDED=25 DEBUG_OVERLAY_BLOOM=27 DEBUG_OVERLAY_DEBUG=31 DEBUG_OVERLAY_GLOSS=12
    DEBUG_OVERLAY_MATERIAL_AO=16 DEBUG_OVERLAY_METAL=13 DEBUG_OVERLAY_NONE=0 DEBUG_OVERLAY_NORMAL=14 DEBUG_OVERLAY_PARTICLE_OVERDRAW=29
    DEBUG_OVERLAY_RAYTRACED_GI=20 DEBUG_OVERLAY_RAYTRACED_REFLECTIONS=21 DEBUG_OVERLAY_REFLECTION_RATE=23 DEBUG_OVERLAY_SELF_SHADOW=15
    DEBUG_OVERLAY_SHADER_PROFILER=9 DEBUG_OVERLAY_SO=18 DEBUG_OVERLAY_SSS=7 DEBUG_OVERLAY_VERTEX_COLORS=8 DEFAULT_HDR_WHITEPOINT=200
    DISABLE_GLOBAL_ILLUMINATION_PROBES DISABLE_LSAO_SAMPLING DISABLE_LSSO_SAMPLING ENABLE_LOCAL_SHADOWS ENABLE_RTGI ENABLE_SSR ENABLE_TERRAFORM=1 FUSION12
    INVALID_BINDLESS_TEX_INDEX=4294967295 MATERIAL_ALPHA_REF=0.3 MSAA_ENABLED=1 NUM_OCEAN_BANDS=4 RD_FX_VERSION=0_218 RENDERENGINE_LEAN=1
    SHADER_AA_SAMPLES=4 SHADOW_VOLUME_DAMAGE USING_FORWARD_SHADING=1 VELOCITY_TYPE=float2 SKINNING_ENABLED ENABLE_SPLINE_RENDERING



---

## 11. Deliverables and the five findings that matter

**Deliverables**

| file | content |
|---|---|
| `docs/anno117/06-SHADERS.md` | this document |
| `docs/anno117/shaders-117.csv` | 34,915 rows — one per entry of `shaders.rda`, with per-file `magic`, `variant`, `has_defines` and `notes` |

**1. HLSL source ships — 296 files, and the define table does not.** 119 `.fx` + 154 `.fxh` +
23 `.fxm` (4,580,015 B) are readable text in `shaders.rda`. 42 of the 46 `GlobalDefines` names the
compiled effects carry are `#define`d nowhere in that source, so the resolved per-variant define set
exists only in the `.fxo` (§2.3, §3.6).

**2. The 117 `.fxo` is the 1800 FileDB v3 effect document with a rewritten DX12 schema — and the
1800 reader opens it unchanged.** Identical first 24 bytes, identical 24-byte footer, identical
define-record encoding, byte-verified on 34,619/34,619 (head/footer) and 60/60 (full walk, footer
node count exact). What changed is the schema (42 tags / 48 attributes vs 15 / 13), the technique
node (now anonymous, `Topology` moved to the pass) and the bytecode (DXIL) (§3, §4, §3.7).

**3. Every one of the 420,737 shader blobs is DXIL, and no DXBC-SHEX ships.** 34,259 `.fxo` carry
the `DXBC` container with a `DXIL` part; 0 files carry `SHEX`; 360 files (one effect group) carry no
bytecode at all. Stage enum: 0 = vs, 3 = gs, 6 = ps, 7 = cs — note `ps = 6`, not 1800's `4` (§5).

**4. Attribute ids are document-local — bind by name.** `Name`/`Value` are `0x8001`/`0x8002` in
60/60 only because they are interned first; `Type`, `SourceHash` and `ByteCode` each move between
`0x8003`/`0x8006` and `0x8008` depending on the file, and 11 distinct attribute dictionaries occur in
60 files. This is the same rule the 117 index already forced (§3.4).

**5. The effect identity is not recoverable from the data alone.** The `.fxo` names neither effect nor
technique; the path is a 4-component hash chain whose first two components are constant over all
34,619 files and whose remaining two do not match FNV-1a64, md5 or sha1 of the path, the source or
the bytecode. The exe registers 93 effect paths explicitly and 26 are registered elsewhere or not at
all — so mapping a `.fxo` back to `terrain`/`water`/… needs the engine's cache-key code (§6).

**Unresolved (full list in §9).** The cache-key hashes (`c1`–`c4`, `SourceHash`, `ByteCodeHash`);
where the 15 unregistered `posteffect_*` effects are bound; the full `Type` enum; the population-wide
`LocalDefines` distribution; why 1800's footer node count differs from `tags+attrs+1` in 3 of 5
samples; and how the engine selects an `.fxo` for a draw (needs Ghidra on `Anno117.exe`).
