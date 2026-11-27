# RenderDoc playbook for Anno

Game: 1800        Topic: tools
Status: current
Last verified: 2026-11-11 (mtime)
Supersedes: -        Superseded by: -

Version in use: **1.47.0.0** (`C:\Program Files\RenderDoc\qrenderdoc.exe`, `renderdoccmd.exe`). The
documentation below was read at `https://renderdoc.org/docs/` for **v1.47**, so page and behaviour
match the install. Every RenderDoc statement here is quoted from a named page; every Anno statement
is measured on this install and says where.

Pages read: `getting_started/quick_start`, `how/how_capture_frame`, `window/capture_attach`,
`window/pipeline_state`, `how/how_debug_shader`, `how/how_inspect_pixel`, `python_api/index`,
`python_api/python_module`, `python_api/examples/{pipe_state,history_debug,resource_usage}`,
`behind_scenes/d3d12_support`, `getting_started/tips_tricks`,
`python_api/renderdoc/{replay,shaders}`.

## 1. Why this tool, and what only it can answer

RenderDoc replays a **recorded frame** and shows the state the GPU actually saw: the exact bytes of
every bound texture, the exact contents of every constant block, and (on D3D12) a debugger that
executes the shader one instruction at a time. It is the only tool here that can answer "what value
did the shader read, and what expression produced it" — the shipped files give the inputs and Ghidra
gives the code, but neither gives the *pair* on one draw.

The capture is a **single frame**. "Not in the capture" never means "not in the game"
(`window/capture_attach`, *Ref All Resources*).

## 2. Getting a capture of Anno 1800

Three routes, in the order that has worked here:

| route | how | why it is the one to use |
|---|---|---|
| **A. game loads RenderDoc itself** | `engine.ini` `RenderEngine.LoadRenderDocDLL = true` + `renderdoc.dll` 1.47 in `<game>\Bin\Win64\` | this is what produced our captures; no injection, so it cannot be blocked. Setup and undo in `docs/anno1800/tools/RENDERDOC-CAPTURE.md` |
| **B. Capture Child Processes** | launch the Steam/Ubisoft stub from RenderDoc with *Capture Child Processes* checked | the Ubisoft relaunch (`-uplay_steam_mode`) starts the real process; the option is documented in `window/capture_attach` and the UI switches to the child when the parent exits |
| **C. Launch Application** | point RenderDoc at `Anno1800.exe` directly | only if the relaunch can be defeated |

**Injection is the last resort, not a shortcut.** `how/how_capture_frame`: RenderDoc "can only
inject to processes that have **not initialised or used the target API**", and injection is
"generally unreliable … **strongly recommended** that this is only used as a last resort". A game
sitting on a loaded island has long since created its `ID3D12Device`.

Capture options that matter for Anno (`window/capture_attach`):

- **Capture key** F12 / Print Screen captures the **next** frame **after** the keypress
  (`quick_start`) — not the frame on screen.
- **Ref All Resources** (default *off*): without it, "if 50 of them are never bound … they will not
  be included in the capture file". Turn it on whenever the question is about a resource the frame
  may not bind (e.g. a page the camera misses).
- **Enable API validation** turns on the D3D12 debug layer and stores the messages for the
  *Debug Messages* window. Use it when a resource reads as garbage.
- **Seconds Delay** stalls the process after launch — pointless here (we need a loaded save, not
  early init).
- **Queue Capture of Frame N**: on D3D12 "frame 0 begins at the first `ID3D12Device` that is
  created", so queueing a frame number is only meaningful for scripted, present-per-frame runs.
- **Collect Callstacks** needs symbol resolution later (*Tools → Resolve Symbols*); Anno's exe is
  protected, so expect nothing usable. Not needed for the value questions.

**Size.** One frame of ours is 0.7–2.5 GB (`work\captures\*.rdc`). `behind_scenes/d3d12_support`
explains it: RenderDoc must save "one or more copies of memory allocations" and "compare the whole
allocation at every submit" when a resource is persistently mapped, and warns about allocations of
"1GB and above". Practical rule: one capture per question, extract to JSONL immediately, then rely
on the JSONL.

## 3. The windows, mapped to our questions

| window | what it gives | used for here |
|---|---|---|
| **Texture Viewer** (`quick_start`, `how/how_inspect_pixel`) | exact texel values regardless of channel/range controls; subresource (mip/slice) selection; right-click picks a pixel; the pixel context can launch *History* and the debugger | reading `cNodeHeightMap` mips 0–3 and the granularity pages; confirming a page is not the shipped grid |
| **Event Browser** (`quick_start`) | one row per action, EID, markers, bookmarks (Ctrl-B, Ctrl-1…0), filter field, Ctrl-Left/Right jumps | finding the terrain draw and the dispatch that writes a page |
| **Pipeline State** (`window/pipeline_state`) | every binding per stage **with reflection names** (that is how `cNodeHeightMap` is named at all), exact CB contents; export the whole state to **HTML** | recording a binding set as evidence; the HTML export is the archival form |
| **API Inspector** | every call between actions, parameters, callstacks | seeing the `CopyTextureRegion`/`CreateCommittedResource` that made a resource |
| **Mesh Viewer** | post-VS data, vertex decode, 3D view | the viewer already reads the same data programmatically via `GetPostVSData` |
| **Timeline Bar** | when a resource is read vs written across the frame | fastest visual answer to "who writes this texture" |

Two traps from `window/pipeline_state`:

- Bindings the shader does not use are **hidden by default** (that is the whole point of the
  reflection-driven list). A resource you know is bound can look absent until *Show Unused Items* is
  on. Empty-but-used slots appear with a **red** background.
- The state shown is the state **after** the selected action.

## 4. Shader debugging: what it can and cannot do on Anno's terrain

From `how/how_debug_shader`:

- Supported on **D3D11, D3D12 and Vulkan** only. Anno 1800 is D3D12 — supported.
- **"Geometry and tessellation shaders are not yet debuggable."** This is the line that shapes our
  whole approach: a terrain draw has `Vertex + Hull + Domain + Pixel` (measured —
  `anno1800_frame100367.rdc.draws.jsonl`, `stages` keys), so the **Domain** shader that samples
  `cNodeHeightMap` cannot be stepped.
- Debuggable instead: **compute threads** (enter workgroup and thread index) and **pixel shaders**
  (from a picked pixel, or straight from the draw).
- Controls that matter for a texture question: "**run to the next texture load, gather or sample
  operation, and stop as if a breakpoint had been placed on that instruction**"; run-to-NaN; step
  forward/back (F10/Shift-F10); breakpoints (F9); watch expressions with swizzle and a typecast
  (`,u ,i ,f ,x ,o ,b ,c`).
- HLSL-level debugging needs debug info in the shader. Anno ships stripped `.fxo`, so expect
  **assembly-level** stepping and read the registers.

**Consequence for the height-page question:** stop trying to read the *consumer* (tessellated
terrain). Find the *producer*: a compute dispatch is fully debuggable and its arithmetic is the
formula we are missing.

## 5. Driving it headless: the python API we actually call

Two runtimes (`python_api/index`, `python_api/python_module`):

- **inside the UI** — `qrenderdoc` + `renderdoc` modules; this is what `tools/rd_extract.py` uses:
  its header is `qrenderdoc.exe --python tools/rd_extract.py`, with `RD_CAPTURE`/`RD_SKIP` in the
  environment.
- **standalone** — only `renderdoc`; the module must be built against the exact python version, and
  the caller must bracket everything with `InitialiseReplay(...)` / `ShutdownReplay()`
  (`python_api/renderdoc/replay`). No `qrenderdoc`, therefore no UI-only helpers
  (`GetBlockingController`, `CurPipelineState`).

Calls, with the v1.47 signatures:

```
renderdoc.OpenCaptureFile() -> CaptureFile
cap.OpenFile(filename, "", progress) ; cap.OpenCapture(ReplayOptions(), progress) -> (ResultDetails, ReplayController)
ctrl.GetRootActions() ; ctrl.GetStructuredFile() ; action.GetName(sf)          # walk a.children
ctrl.SetFrameEvent(eventId, force)
ctrl.GetPipelineState() -> PipeState
pipe.GetShaderReflection(ShaderStage.Compute|Hull|Domain|Pixel|Vertex)
pipe.GetConstantBlock(stage, slot, arrayIndex) -> descriptor{resource,byteOffset,byteSize}
refl.constantBlocks[i].variables[j]      -> ShaderConstant{name, byteOffset, type}
ctrl.GetCBufferVariableContents(pipeline, shader, stage, entryPoint, slot, buffer, offset, length)
ctrl.GetBufferData(buff, offset, len)    # raw bytes, the only way to see fields reflection drops
pipe.GetReadOnlyResources(stage, True) ; pipe.GetReadWriteResources(stage, True)
pipe.GetAllUsedDescriptors(True)         # unfiltered descriptor view
ctrl.GetUsage(id) -> List[EventUsage{eventId, usage}]     # find the *writer*, not just the readers
ctrl.DebugPixel(x, y, DebugPixelInputs)  ; ctrl.DebugThread((gx,gy,gz), (tx,ty,tz)) ; ctrl.DebugVertex(vertid, instid, idx, view)
ctrl.ContinueDebug(trace.debugger) -> List[ShaderDebugState] ; ctrl.FreeTrace(trace)
ctrl.DisassembleShader(pipeline, refl, "")   # "" = default target
ctrl.GetTextures() ; ctrl.GetResources() ; ctrl.SaveTexture(TextureSave, path)
ctrl.PixelHistory(texture, x, y, sub, typeCast)          # preMod/postMod/shaderOut, Passed()
ctrl.GetPostVSData(instance, view, MeshDataStage.GSOut)
```

`ShaderDebugState` gives `stepIndex`, `nextInstruction`, `callstack`, `changes` (before/after per
debug variable); `trace.instInfo` maps instructions to source lines and `SourceVariableMapping`
(`python_api/examples/history_debug`). Every trace must be `FreeTrace`d.

**Trap already paid for once** (`work\captures\node-dump-388\nodemap.py`): a D3D12 constant buffer is
a **ring**, so `(resource id, byteOffset)` recurs across events and the same key holds different
values at different events. Key constant-block dumps by `(key, event)`. Keying by key alone made 159
of 388 pages look like they had "several" nodes — that was the ring, not the scene.

## 6. Procedure for the open question: what is `cNodeHeightMap`?

Current state (`docs/audit/ENGINE-NODE-TEXTURES-2026-11-11.md`): the page is 528² `R8_UNORM` with 4
mips of 528/264/132/66, i.e. the same sizes as the shipped `.ctt` grids, and it is **none** of the
encodings tested — not the three Deltas bands, not the Downsampled grid's high byte, not the
absolute normalised height (byte-equal: 0 of 58; shape correlation ≈ 0.4).

1. **Find the writer.** `ctrl.GetUsage(rid)` for each `cNodeHeightMap` resource, print
   `(eventId, usage)`. The writer is the event with `CS_ResourceRW` / a UAV / `ColorAttachment` /
   `CopyDst` / `Clear`. This one list separates "generated by a pass" from "uploaded by a copy".
2. **Dump the producer's constants raw.** At that event take `GetConstantBlock` →
   `{resource, byteOffset, byteSize}`, then `GetBufferData(resource, byteOffset, byteSize)` to a
   `.bin`, plus `refl.constantBlocks[i].variables[j].byteOffset` so every field has its offset. This
   is strictly more than `rd_extract.py` stores (names and values, no offsets, no trailing bytes).
3. **Debug the producing thread.** `DebugThread((0,0,0),(0,0,0))` → `ContinueDebug` to the store
   into the R8 UAV; read the value's expression and the register holding the height. That is the
   formula, in the engine's own arithmetic — no inference.
4. **Cross-check against the 388-page dump** already on disk
   (`anno-editor-trunk\work\captures\node-dump-388`): if the producer's output is
   `(h - min) / (max - min)`, the per-page byte histogram must show full range and min 0 — which it
   does (min 0 on all 58 pages, max 138…255, 26–177 distinct values per page), while the same page's
   absolute height occupies only 5–9 LSB. That is why the encoding has to be page-relative; step 3
   says which page-relative quantity it is.

If step 1 finds **no** writer, the page is produced by a render target bound as UAV/SRV in a pass
`GetUsage` classifies otherwise — open the *Timeline Bar* with that texture selected, which colours
read vs write per action (`quick_start`), and repeat step 2 on that event.

## 7. Rules that keep this safe and honest

- **Never attach a debugger to the running game.** That crashed it once (`RUNTIME-CAPTURE.md`). A
  RenderDoc replay is a separate process replaying recorded commands; it is not the live game.
- **Capture ≠ game.** One frame, and only resources it binds unless *Ref All Resources* is on.
- **D3D12 caveats** (`behind_scenes/d3d12_support`): NodeMask 0 only (one GPU), and captures "may
  not be portable between different systems" — replay on this machine, and lift facts into text.
- **Read values, not names.** Resource names come from the game's own reflection; a name proves
  which slot the engine *calls* it, never what the bytes mean.
- **A .dds needs no capture.** `getting_started/tips_tricks`: RenderDoc opens `.dds`/`.hdr`/`.exr`
  directly in the texture viewer, including compressed formats, arrays and mips — the fastest way to
  eyeball a page from the 388 dump.

## 8. Artifacts on this machine

| what | path |
|---|---|
| RenderDoc 1.47 | `C:\Program Files\RenderDoc\` |
| captures | `C:\Users\vadim\Desktop\anno-editor-trunk\work\captures\*.rdc` (2.48 GB for `anno1800_frame100367`) |
| per-draw extraction | `anno-editor-trunk\tools\rd_extract.py` → `.draws.jsonl`, `.blocks.jsonl`, `.resources.json`, `.extract.log` |
| named node-texture dump | `...\work\captures\node-dump-388\` (388 `.dds`, `dump.log`, `node-map.csv`, scripts) |
| viewer-side height-page dump | `IslandViewer <game> <island> --dump-height-pages <dir>` (`src/IslandEditor.Viewer/Terrain/TerrainHeightPages.Dump.cs`) |
