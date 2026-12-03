# ANNO 117 — cloth (Anno117.exe + the 117 archive)

> **Address provenance (2026-11-30 correction).** The shipped Anno117.exe is **packed**: its on-disk
> section table maps data at addresses that differ from the image Binary Ninja analyzes (view_1). Code
> instruction addresses from the raw scan resolved to real BN functions, but *data* addresses did not, so
> every string/global address in this note is now taken from **BN**, and UTF-16 strings (which BN does not
> index) are marked as such instead of carrying a byte-scan address. `tools/annore/bn_string_addr.py`
> (new) prints exact BN string addresses.


Game: **Anno 117 - Pax Romana**. Anno 117 only. Labels: **PROVEN**, **INFERRED**, **UNKNOWN**.

## 1. The effect — PROVEN (shipped `data/shaders/fx/cloth.fx`, 39,220 B)

117 ships one cloth effect with **seven techniques**:

| technique | pixel entry | target family |
|---|---|---|
| `ClothDeferred` | `psClothDeferred` | GBuffer (deferred) |
| `ClothForward` | `psClothForward` | `RTT_DEFAULT` |
| `ClothForwardPreZ` | `psClothForwardPreZ` | `PSOutForwardPreZ` |
| `ClothTransparent` | `psClothTransparent` | `RTT_DEFAULT` |
| `ClothReflection` | `psClothReflection` | reflection target |
| `ClothShadow` | `psClothShadow` | shadow target |
| `ClothLine` | `psClothLine` | `RTT_DEFAULT` (geometry-shader line path) |

Source head defines: `BRDF_SHADOW`, `DISABLE_SSAO_SAMPLING` (and a commented
`DISABLE_CLUSTERED_SHADING`); vertex data layout `VERTEXDATA_LAYOUT T2h_T2h`.

## 2. The cloth inputs — PROVEN from the shader

```
uint4    clothConstant  = cClothConstant[instanceID];      // per instance
float4x4 currWorldMtx   = cCurrClothWorldMtx[instanceID];  // this frame
float4x4 lastWorldMtx   = cLastClothWorldMtx[instanceID];  // previous frame (motion vectors)
uint     vtxDataOffset  = GetVertexDataOffset(clothConstant) + vertexID;
ClothSimVertex vtx      = cClothSimVertices[vtxDataOffset];
```

`GetVertexDataOffset` is PROVEN as `clothConstant.w & ((1 << 19) - 1)` — a **19-bit vertex-data offset**
(bits 0..18 of the constant's `w` lane). `GetObjectColor` reads the same `uint4`; how the other 13 bits of
`w` (and the `x/y/z` lanes) are packed is **UNKNOWN** in this pass — the shader's own comment points at
`CClothConfig::ApplyRenderProperties()` and its "big ASCII-pictured comment about the packing", but that
class/method name does not appear in the 117 executable's string table (stripped), so the packing must
come from the code, not the name.

`ClothSimVertex` fields used (PROVEN by the unpack calls): `Position` (float3), `Normal` and `Tangent`
packed uints (unpacked with `UnpackFloat3FromUint`). The structure's **stride/padding** is not stated in
the shader — UNKNOWN; the 1800 `cClothSimVertex` layout is not reused.

Two matrix arrays (current + last) are the 117 difference from 1800's single `cClothWorldMtx`: the cloth
pass writes motion vectors.

Ripples (`#ifdef RIPPLES_ENABLED`): `cClothRippleTex` sampled twice at `input.RippleCoord.xy/zw`, and
`cClothRipple.z` is the commented-out parallax factor.

## 3. What Anno117.exe says — PROVEN strings, references UNKNOWN

| name | VA | code refs |
|---|---|---|
| `cClothSimVertices` (ASCII) | BN `0x1451e9ee0` | none |
| `ClothSimVertex` (ASCII) | not in BN's index; the byte-scan addresses are withdrawn | none |
| `CClothConfig`, `ApplyRenderProperties`, `cClothConstant` | — | **not present in the string table** |

The effect parameter names are resolved through the effect's own RDEF/parameter list at bind time (the
same pattern as the water effects), so a missing string xref is not evidence of absence of the binding —
it is evidence that the *name string* is not the route. The cloth **sim step** (who fills
`cClothSimVertices`, the constant `uint4` and the two matrix arrays) is **UNKNOWN**: no producer was
found by name, and the next attempt must find it from the effect's buffer creation (a structured buffer
of `ClothSimVertex`) or from the packing arithmetic (`& 0x7FFFF`, the 19-bit shift).

## 4. Viewer status

- The viewer's cloth path (`Dx12Viewer.ShippedCloth.cs`) is the **Anno 1800** one: one `cClothWorldMtx`,
  transposed for the 1800 cbuffer (commit `e58827f`). 117 needs `cCurrClothWorldMtx` +
  `cLastClothWorldMtx` arrays and the `cClothSimVertices` structured buffer, neither of which the viewer
  has → 117 cloth is **MISSING**.
- The run reports `RO-CLOTH` (5 occurrences on `moderate_3rdparty06_01`); the 117 run reports through the
  same family because the 1800 path is applied to 117 data.

## 5. UNKNOWN (tried)

- the cloth simulation producer (CPU step? compute shader? neither `cloth_sim`-like shader nor a
  `ClothSimVertex`-named function was found);
- `ClothSimVertex` stride and the padding between Position/Normal/Tangent;
- the full packing of `cClothConstant[instanceID]` (only bits 0..18 of `w` are proven);
- the writers of `cCurrClothWorldMtx`/`cLastClothWorldMtx` (the last-frame copy is presumably a
  per-frame swap; the copy site was not found);
- the `RIPPLES_ENABLED` variant's ripple texture source.

## 6. Next steps

1. Find the structured-buffer creation for `ClothSimVertex` (scan for a buffer descriptor whose stride is
   the vertex size; the shader's unpack implies 4-byte Position? no — Position is float3, so a candidate
   stride is 20 or 24 B, not assumed here).
2. Find the cloth constant writer by the 19-bit packing arithmetic (`and ..., 0x7FFFF` near a `uint4`
   store), then read `CClothConfig`-style fields from it.
3. Find the per-frame matrix swap (the writer of the two arrays) and whether the sim runs on the CPU or a
   compute pass.
