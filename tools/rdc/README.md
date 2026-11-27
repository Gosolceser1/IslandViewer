# RenderDoc capture tools (no game required)

The game captures in `C:\Users\vadim\Desktop\anno-editor-trunk\work\captures` are **replayed**, not
re-recorded: RenderDoc 1.47 is installed at `C:\Program Files\RenderDoc`, and every script here opens a
`.rdc` headlessly and answers questions about it. Nothing launches Anno 1800.

Provenance: `rd_dump_draw.py`, `rd_dump_frame.py`, `rd_extract.py`, `rd_frame.py`, `rd_inspect.py`,
`rd_pixel.py`, `rd_survey.py`, `rd_targets.py`, `rd_watch.py`, `rd_water.py` are copied unchanged from
`anno-editor-trunk\tools\capture` (see `README-trunk.md`). These are ours:

| tool | answers |
|---|---|
| `rd_event.py` | one event (or a comma list) in full: every stage's constant blocks **with values**, SRVs/UAVs with register, view format, size, mips, and the render targets |
| `rd_pipeline.py` | the full D3D12 fixed-function state of events (rasterizer incl. cull/front-CCW, blend targets, depth-stencil, RT/depth formats, PSO/root-signature ids, shader entries) |
| `rd_particles.py` | every particle draw (a 6-vertex, N-instance quad draw, `particle.fx:737-784`) with its particle constant blocks and entry points |
| `png_diff.py` | two PNGs: mean/max channel delta and a per-cell changed fraction, for A/B frames |

## Run

```
# every water event with its constant-block values (resumable; minutes for a 2.4 GB capture)
$env:RD_CAPTURE = "<...>\anno1800_frame100367.rdc"; $env:RD_OUT = "$env:TEMP\opencode\rdc100367"
& "C:\Program Files\RenderDoc\qrenderdoc.exe" --python tools\rdc\rd_water.py

# every particle draw (prefilters the action list, so only those events are replayed)
$env:RD_CAPTURE = "<...>\anno1800_frame100367.rdc"; $env:RD_OUT = "$env:TEMP\opencode\rdc-particles-100367"
& "C:\Program Files\RenderDoc\qrenderdoc.exe" --python tools\rdc\rd_particles.py

# one event, complete bindings
$env:RD_EVENT = "9801,18847"
& "C:\Program Files\RenderDoc\qrenderdoc.exe" --python tools\rdc\rd_event.py

# a frame diff
python tools\rdc\png_diff.py on.png off.png 12 8
```

## What a particle draw exposes, and what it does not (frame 100367, 2026-11-13)

`anno1800_frame100367.rdc` contains **396 particle draws**; the selection is exact (6 indices, more
than one instance) and every one carries `Vertex.cbParticleOffsets`,
`Vertex.cbParticleNonEmitterBound`, `Vertex.cbParticleSortingIndices` and `Pixel.cbParticleOffsets`,
into a `R16G16B16A16_FLOAT` scene-colour target.

The per-material table is **not** in the capture: `cParticlePerConfig` /
`ParticleMaterialCropsOrMovieSpeed` (`particle.fx:842`) is bound as an unreflected buffer, and this
game's DXIL shaders report no `readOnlyResources`, so neither its name nor its register is readable
(see the API notes below). The material crops therefore cannot be cross-checked against the capture;
they are read from the `.rdp` (`docs/anno1800/water/ANNO1800-WATER.md` (old ENGINE-WATERFALLS §5.3)).

Scripts end in `os._exit(0)`, so the qrenderdoc process exits without opening its window.

## API notes that cost time

- `ID3D12GraphicsCommandList::SetGraphicsRootUnorderedAccessView` etc. do not appear as used
  descriptors; `pipe.GetAllUsedDescriptors(True)` returns `UsedDescriptor{access, descriptor}` and the
  register comes from `refl.readOnlyResources[access.index].fixedBindNumber`. For the Anno DXIL shaders
  `refl.readOnlyResources` is empty, so SRV/UAV *names and registers* cannot be read from reflection;
  constant blocks (RDEF) do come through, which is why `rd_water.py` is the useful one.
- `GetCBufferVariableContents` needs the stage's pipeline object and entry point; it returns nested
  `ShaderVariable`s whose `value.f32v/u32v/s32v` arrays are what to print.
- A capture's resource *names* are empty for this game (it sets no debug names), so resources are
  identified by size/format and by the usage/event that touches them.
