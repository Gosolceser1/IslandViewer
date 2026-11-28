# Shared working tree — agent work ledger (2026-11-27)

One checkout, several agents. This file is the claim board for **source files**. Read it before you edit one, and
add a row when you claim one. Docs are not exclusive; source is, because two agents editing one `.cs` file silently
lose each other's hunks and `git status` does not say who wrote what.

## The rule

- **DeepSeek: docs and decoding only.** No edits under `src/`, `tests/`, `tools/`. Decode results go into
  `docs/anno1800/readers/ENGINE-READERS-CATALOG.md` or the job doc; a code change is described there as a proposal
  (file, function, field list, expected log line) and applied by the lead agent. This is the convention the motion
  job already states: "Claude implements the code" (`DEEPSEEK-DECODE-JOBS-MOTION-2026-11-27.md:5`).
- **Escape hatch:** if a source file genuinely must be touched, claim it here first (file, owner, time, why) in the
  same message that reports the decode. "Names the files he touches" is the minimum; silence is not a claim.
- The lead's agents edit freely inside their claimed files; a claim is released when the change is committed or
  abandoned.
- **Never** `git restore` / `git checkout --` / `git stash` a file you do not own, and never commit another agent's
  work. A clobbered file is recovered from its owner, not from git.

## Claims in flight at 2026-11-27 22:13 CST

Times are the file mtimes, the only authorship evidence `git` gives.

| file | owner | since | work |
|---|---|---:|---|
| `src/IslandEditor.Viewer/Rendering/Dx12Viewer.ShippedSimplePbr.cs` (new) | prop-shader port | 22:09 | `SimplePBR`/`Arctic` on shipped `prop_simple_pbr` — **done, frame-diffed** (91/175 meshes on the shipped path, 0 refused; 0.02 %/0.14 % of pixels, no regression) |
| `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Props.cs` | prop-shader port | 22:09 | prop pass wiring |
| `src/IslandEditor.Viewer/Rendering/PropGrassEffect.cs` | prop-shader port | 22:09 | grass depth pre-pass (`GrassNormalsDepth` → EQUAL) |
| `src/IslandEditor.Viewer/Rendering/Dx12Viewer.ShippedPlants.cs` | prop-shader port | 22:09 | plant pre-pass, shared `ShippedPrePass` |
| `src/IslandEditor.Viewer/Rendering/Dx12Viewer.ShippedDecals.cs` | prop-shader port | 21:50 | decal draw path (DECAL-1) |
| `src/IslandEditor.Viewer/ObjectConfig.cs`, `PropModels*.cs`, `PlacementGraphic.cs` | prop-shader port | 21:45–21:59 | `.cfg`/`.prp` descriptor fields |
| `src/IslandEditor.Sequence/DecalCensusCommand.cs`, `ArchiveProbeCommands.cs`, `Program.cs` | decal census | 21:44–22:05 | `--decal-census` |

**The port is not finished, and the tree is mid-refactor.** It continues with Terrain props (`prop_terrain`), the
`.cfg` MODEL parts on `model_pbr.fx`, and Decal Detail (`prop_decal_detail`). Every file it touches or creates for that
work is claimed by it until it reports — including new `src/IslandEditor.Viewer/Rendering/Shipped*.cs` files not listed
above. **As of 22:16 the on-disk tree did not compile** (`ShippedSimplePbrRequested` is used at
`Dx12Viewer.ShippedSimplePbr.cs:107` and defined nowhere; `FamilyRequested` is defined but unused), so **no gate may be
run against it until the port reports** — the frame diffs above came from the previous build, not from the current file.

Docs: DeepSeek owns the `DEEPSEEK-DECODE-JOBS-*.md` files and the result sections of
`ENGINE-READERS-CATALOG.md` (last written 22:10). The lead may add status headers to a job doc; no one else edits it.

## Message to DeepSeek — read before your next source edit (revised 2026-11-27)

> DeepSeek — work through `docs/anno1800/audit/DEEPSEEK-DECODE-QUEUE-2026-11-27.md` in order, starting with DECAL-2.
> First send the list of files your uncommitted grass patch touches. Docs and decoding only, no edits under `src/`,
> `tests/`, `tools/` — the prop-shader port is editing those files right now. Results go in the catalogue as address +
> instruction + data cross-check; describe code changes and the code session applies them. If the patch overlaps
> `ShippedSimplePbr.cs`, `Dx12Viewer.Props.cs`, `PropGrassEffect.cs` or `ShippedPlants.cs`, name them so we split by hunk
> instead of overwriting.

Those four files and the rest of the prop-shader port's work are the claims in the table above. One agent per file
until the claim is released.

## Active job: DECAL-2 (approved 2026-11-27 22:13)

DECAL-2 in `DEEPSEEK-DECODE-JOBS-DECALS-2026-11-27.md` is the approved next decode: the per-decal instance row
(`cbDecal.cDecalInstanceData`, 4 float4 per decal) that sets decal colour and fade. It is what makes the decals just
wired into the viewer look right, so it goes first; DECAL-3/4/5 wait.

Deliverable — answer exactly these, each with an address plus the instruction that proves it, and a cross-check on
the shipped data (name the island and `.cfg`):

1. The CPU producer that writes the block (the `cbDecal` root-CBV upload in the decal renderer, `Renderer<0x04>`),
   and its store sites.
2. Row 0, lane by lane — `r` colour (`UnpackColor(r)*2`, `functions.fxh:184-196`), `g` alpha, `b` ClampTexCoord,
   `a` HeightMapFade (`decal_pbr.fx:131-144`): for each, a per-decal field (which `.cfg`/placement field), a constant
   (address of the literal), or a fade computed from `FadeDuration`/distance — and if computed, the formula and its
   inputs.
3. Rows 1–3: is the world matrix `S(2*Extents.x, ?, 2*Extents.z) * R * T`, and what is the y scale? `Extents` as
   half size is INFERRED from one mesh today (`ANNO1800-03-CFG-OBJECT-CONFIG.md` §6.5).

Until this is answered the viewer keeps `RO-DECAL decal.instance` (neutral grey 0.5 → colour 1, alpha 1, clamp 0,
fade 1) and types nothing in. Report the result in the catalogue section, then stop — DECAL-3 is a separate job.

**Implementation dependency, found before the answer lands (2026-11-27).** The answer cannot be wired by editing
`Dx12Viewer.ShippedDecals.cs` alone. The viewer's `.cfg` DECAL reader carries almost nothing that row 0 can name:
`ObjectConfig` parses only `Extents.x`/`Extents.z` ([ObjectConfig.cs:623](src/IslandEditor.Viewer/ObjectConfig.cs#L623))
and `ObjectDecal` exposes only the material list, transform and `ExtentX/ExtentZ`
([PlacementGraphic.cs:280](src/IslandEditor.Viewer/PlacementGraphic.cs#L280)). `FadeDuration`, `OnStreets`, `TexCoords`
and the detail fields are parsed by the census command only (`DecalCensusCommand.cs` — that is where the 3,573 counts
come from), so the parse exists but not on the viewer's path. Whatever fields row 0 names must therefore also be added
to `ObjectConfig`/`ObjectDecal`.

`ObjectConfig.cs`, `PlacementGraphic.cs` and `ShippedDecals.cs` are claimed by the prop-shader port until it reports.
Planned wire-up once the claim is released and the decode is in: (1) extend `ObjectDecal`/`ObjectConfig`/
`PlacementGraphic` with the fields row 0 names; (2) fill row 0 in `ShippedDecals.cs` from them; (3) delete the
`RO-DECAL decal.instance` omission. Two agents must not edit these files in parallel; if the decode lands first, the
code waits.
