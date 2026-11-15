# Terrain vertex transform: `.tmc` uint16 → world space

Game: 1800        Topic: island
Status: current
Last verified: 2026-11-05 (mtime)
Supersedes: -        Superseded by: -

This closes the question that was open across several earlier documents. It is answered **in the
shipped shader source**, not in the node-tree reader — the node tree supplies culling bounds, not
the vertex transform.

## The chain, proven

`include/terrain.fxh:540-547`:

```hlsl
float3 positionOS        = UNPACK_POSITION(input.PositionOS.xyz);
...
float3 nonMirroredPosWS  = IslandPositionToWS(positionOS);
float3 positionWS        = IslandPositionToWS(mirroredPosOS);
```

### Step 1 — uint16 → island space

`include/functions_terrain_internal.fxh:8`:

```hlsl
#define UNPACK_POSITION(v) (v * float3(cTrnUnitScale, 1.0/256.0, cTrnUnitScale) + float3(0.0, -128.0, 0.0))
```

| component | formula | range |
|---|---|---|
| x | `v.x * cTrnUnitScale` | `0 .. 65535 * 0.03125 = 2048` |
| y | `v.y * (1/256) - 128` | `-128 .. +127.996` WS |
| z | `v.z * cTrnUnitScale` | `0 .. 2048` |

`cTrnUnitScale` is declared in `include/constants_terrain.fxh` as *"Scale a unit from nuggets space to
world space"*, and its value comes from the island header (`island+0xb0`, the `UnitScale` element —
same field the rd3d reader exposes).

**This answers the uint16 question directly.** XZ scale is `UnitScale` (0.03125 on every island in the
pool). Y is quantised at `1/256` WS with a `-128` bias, i.e. the stored height spans ±128 WS.

### Step 2 — island space → world space

`include/functions_terrain.fxh:605`:

```hlsl
float3 IslandPositionToWS(float3 p)
{
    float3 result;
    result.x = dot(p.xz, cTrnIslandMatrix0.xy) + cTrnIslandMatrix0.z;
    result.z = dot(p.xz, cTrnIslandMatrix1.xy) + cTrnIslandMatrix1.z;
    result.y = p.y;
    return result;
}
```

`cTrnIslandMatrix0` is documented in `constants_terrain.fxh` as `(rotA, rotB, transX)` and
`cTrnIslandMatrix1` as `(rotC, rotD, transZ)` — a 2×2 XZ rotation plus a translation, with Y passed
through untouched.

### Step 3 — mirroring (before step 2)

`ApplyIslandMirroring` (`terrain.fxh:160`) uses `cTrnIslandSize`, `cTrnUnitScale` and
`cTrnChunkOffsetFlip` (`xy` = chunk's terrain-patch offset, `zw` = per-axis flip, `-1` when flipped).
`nonMirroredPosWS` is kept separately because the height lookup uses the unmirrored position.

### Step 4 — the stored Y is then discarded

`terrain.fxh:735-755`:

```hlsl
float lo = SampleTerrainHeightMap(float3(o.NonMirroredPosWS.x, 0.0, o.NonMirroredPosWS.y));
float hi = UnpackTerrainNodeHeightMap(SAMPLETEXTURE2D_LOD(cNodeHeightMap, cLinearWrapSampler, pageTexCoord, 0).r);
o.PositionWS.y = lo + hi;
```

with the shipped comment:

> *the vertices already have an Y offset in their vertex position, but its effectively overwritten
> here by the sampled height; so we have to re-apply it manually here*

```hlsl
bool isSkirtVtx = o.NormalWS.w > 0.0;
if (isSkirtVtx) { o.PositionWS.y -= max((float)(GetChunkLevelSizeFactor() >> 6), 0.25); }
```

So:

* **The final vertex height is `lo + hi`**, the coarse height plus the node page height — not the
  stored `PositionOS.y`. The stored Y only survives as the skirt offset, re-applied manually.
* **The skirt flag is `NormalWS.w > 0.0`** — a 4th normal component, which is the `v`-high byte in the
  16-byte vertex. That confirms the mesh agent's finding independently.
* `GetChunkLevelSizeFactor()` is `1 << GetChunkLevel()`, and `GetChunkLevel()` is
  `cTrnChunkLevelParams & 0xf` (`terrain.fxh:144`).

### Step 5 — to clip space

`o.PositionPS = MUL(float4(o.PositionWS, 1.0), cMtxViewProj);`

## Consequences for the viewer

1. **The 44-byte vertex is wrong in kind.** The file stores 16 bytes; XZ scale is `UnitScale`, Y is
   `1/256` with a `-128` bias, and indices are `uint16`.
2. **Storing Y per vertex is unnecessary.** The engine overwrites it from the height map; a correct
   viewer can do the same and skip the per-vertex height entirely.
3. **`TintUV` should come from the packed u/v in the vertex**, not be recomputed from world XZ.
4. **The skirt flag is `NormalWS.w`**, not a duplicate-XZ heuristic.
5. The node tree (`0x141de0c00`) is still worth decoding, but for **culling bounds and node placement
   (`MinYArray`/`MaxYArray`/`HasMeshArray`)**, not for the vertex transform.

## Empirical confirmation from shipped data

The formula above was checked against real vertices, not only against the shader. A level-2 page
(`moderate_3rdparty06_01/meshes/2/0x0.tmc`) decodes to 852 filled `<Vertices>` blocks / 30,554
vertices. Treating the vertex as 8 × int16 words and taking the first four as uint16:

| component | min | p50 | max | interpretation |
|---|---:|---:|---:|---|
| X | 0 | 1792 | **4096** | island grid coordinate |
| Z | 0 | 2136 | **4096** | island grid coordinate |
| Y | 30679 | 32052 | 37833 | `y/256 − 128` = **−8.2 … +19.8 WS** |
| texcoord U | 0 | 36863 | **65535** | normalised 0..1 |

Conclusions this forces:

1. **`PositionOS.x/z` is an island grid coordinate, not a normalised value.** The range is the grid
   (4096), not 0..65535. `× UnitScale (0.03125)` therefore yields 0..128 WS — the island span. The
   `UNPACK_POSITION` scale is confirmed numerically.
2. **The vertex format for `PositionOS` must be `R16_UINT`, not `R16_UNORM`.** Under `R16_UNORM` the
   shader would receive 0..1 and `× 0.03125` would give 0..0.031 WS, which is nonsense. This is a
   *mixed* layout: `PositionOS` is integer while texcoord `u` **is** normalised (0..65535).
3. **Vertices are island-absolute, so there is no per-node origin added to them.** The hypothesis
   `XZ = nodeOrigin + (u/65535) × nodeSize` is **refuted** by the measured range: a node-relative
   encoding would top out at the node size (4 WS at L2), not at 4096.
4. `cTrnChunkOffsetFlip` (`xy` = chunk terrain-patch offset, `zw` = flip) is therefore about chunk
   placement for texturing/culling, not about moving vertices.

This is also why the seam question is moot: neighbouring nodes cannot disagree at their shared edge,
because both encode absolute island coordinates in the same space.

## Classification

| claim | status |
|---|---|
| `PositionOS.xz * cTrnUnitScale` | **PROVEN** — `functions_terrain_internal.fxh:8`, `terrain.fxh:540` |
| `PositionOS.y * 1/256 - 128` | **PROVEN** — same define |
| island XZ rotation+translation via `cTrnIslandMatrix0/1` | **PROVEN** — `functions_terrain.fxh:605` |
| final Y = coarse height + page height | **PROVEN** — `terrain.fxh:735-745` |
| skirt flag = `NormalWS.w > 0` | **PROVEN** — `terrain.fxh:751` |
| numeric value of `cTrnIslandMatrix0/1` at runtime | **UNKNOWN** — CPU-side producer not traced; it is per-island placement, not a constant |
