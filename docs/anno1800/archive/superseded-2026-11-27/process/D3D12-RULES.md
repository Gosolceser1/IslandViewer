# D3D12 rules the viewer must obey — digest of the official programming guide

Game: 1800        Topic: process
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Source: every conceptual page under
`https://learn.microsoft.com/en-us/windows/win32/direct3d12/direct3d-12-graphics`
(the 94-page "Direct3D 12 Programming Guide" subtree of the TOC, fetched in full on 2026-11-04),
plus the API reference pages named per rule. This file is the audit checklist: rule, source page,
and the viewer's verdict. Rules the eye-adaptation compute chain (added 2026-11-04) touched are
audited in §2; pre-existing viewer behaviour in §3.

## 1. Rules carried by the guide (page -> rule)

### Work submission
- `recording-command-lists-and-bundles`: allocator type must match command-list type; one allocator
  records at most one command list at a time; resetting an allocator while the GPU still executes its
  lists fails.
- `executing-and-synchronizing-command-lists`: DIRECT accepts everything; COMPUTE/COPY a subset.
  A resource cannot be written from two queues simultaneously; after a writable state it is owned by
  that queue until it transitions to read/COMMON.
- `using-resource-barriers-to-synchronize-resource-states-in-direct3d-12`: UAV barrier = all prior
  UAV read/write accesses complete before any future UAV access to that resource; **not** needed
  between two dispatches that only *read* a UAV; consecutive `ResourceBarrier` calls must agree on
  before/after states.
- `user-mode-heap-synchronization` (multi-engine): queues of different engines run concurrently with
  no ordering guarantee; cross-queue deps need fences; a fence should mark one timeline only
  (monotonic per signaler); CPU may read GPU results only after the fence following the write;
  moving work to a second queue needs per-frame buffer renaming or ring buffering sized to latency.
- `porting-from-direct3d-11-to-direct3d-12`: the app manages CPU and GPU timelines explicitly; the
  next command list starts only after the previous completes on its queue.

### Resource binding
- `descriptors-overview`: descriptors must stay valid until every command list referencing them has
  fully executed; view numeric parameters must be valid for the resource.
- `creating-descriptors`: structured buffer views (non-zero `StructureByteStride`) must set
  `Format = DXGI_FORMAT_UNKNOWN` (both SRV and UAV).
- `descriptor-heaps-overview`: descriptors may not be edited while a submitted command list might
  reference them; samplers cannot share a heap with CBV/SRV/UAV entries.
- `ne-d3d12-d3d12_descriptor_heap_flags` (reference): heaps bound via `SetDescriptorHeaps` must
  carry `D3D12_DESCRIPTOR_HEAP_FLAG_SHADER_VISIBLE`, else debug-layer error.
- `hardware-support`: on Tier1 (all heaps) / Tier2 (CBV+UAV heaps) every descriptor covered by a root
  descriptor-table range must be a valid descriptor; null descriptors are the sanctioned mitigation;
  Tier3 has no such restriction.
- `using-descriptor-tables`: SRV/UAV/CBV may share one table+heap; samplers and RTV/DSV may not.
- `advanced-use-of-descriptor-tables`: unreferenced descriptors inside a table region may be edited;
  recycling populated heap space requires the GPU to have finished with it first.
- `root-signatures-overview` / `using-a-root-signature`: every shader in a PSO must be compatible
  with the PSO's root layout; the root signature set on the command list must match the bound PSO at
  Draw/Dispatch, else undefined behaviour; root descriptors (CBV/SRV/UAV directly) have no size and
  no bounds checking; 2D-texture SRVs cannot be root descriptors.
- `creating-a-root-signature`: descriptor ranges must not overlap in the same space+register class;
  compute visibility is effectively ALL; cost is per slot type regardless of visibility.
- `root-signature-limits`: 64 DWORDs total; tables cost 1 DWORD; root constants 1 per 32-bit value;
  root CBV/SRV/UAV 2 each; the Input Assembler may reduce the budget by one.
- `using-descriptors-directly-in-the-root-signature`: root UAVs cannot carry counters; typed buffers
  (`Buffer<uint>`) cannot be root descriptors.
- `default-texture-mapping` (UMA): **CBV addresses and sizes must be 256-byte aligned**
  (`D3D12_CONSTANT_BUFFER_DATA_PLACEMENT_ALIGNMENT`); texture copies: row pitch 256, placement 512.
- `indirect-drawing` (reference, ExecuteIndirect validation): CBV address multiple of 256; raw
  SRV/UAV address multiple of 4; structured SRV/UAV address multiple of the structure stride.
- `resource-binding-in-hlsl`: register spaces t/s/u/b; SM5.1 dynamic indexing bounds rules.

### Memory
- `important-changes-from-directx-11-to-directx-12` / `binding-model`: no implicit Map-DISCARD;
  before freeing a resource the GPU must have finished every command list referencing it; fences
  prevent cross-unit overwrites.
- `uploading-resources`: upload resources are for CPU-write-once / GPU-read-once data; reusing
  aliased physical memory needs `ResourceBarrier`.
- `upload-and-readback-of-texture-data`: uploads go through `CopyTextureRegion`/`CopyBufferRegion`;
  readback heaps must be touched through Map/Unmap on every supported system.
- `readback-data-using-heaps`: readback resources must be buffers.
- `fence-based-resource-management`: ring-buffered uploads must be sized for the worst case and
  fenced per frame.
- `memory-aliasing-and-data-inheritance`: aliasing barrier mandatory between uses of shared memory.
- `residency`: no GPU page faulting; the app commits and tracks residency; budgets are advisory,
  reservations not guaranteed when backgrounded.

### Pipeline / raster / misc
- `managing-graphics-pipeline-state-in-direct3d-12`, `pipelines-and-shaders-with-directx-12`: PSO is
  immutable; RTV/DSV read/write intent is part of the PSO.
- `direct3d-12-render-passes`: no nesting, no straddling command lists; certain barriers on the
  currently bound RT are errors.
- `vrs`: MSAA sample count fixed at target allocation.
- `rasterizer-order-views`: ROVs order overlapping PS UAV accesses; PS-only.
- `uav-counters`: structured UAV with counter — stride > 0, format UNKNOWN, no RAW flag, counter
  offset multiple of 4; RAW UAV needs R32_TYPELESS buffer.
- `queries` / `timing` / `predication`: timestamp is End-only; begin-twice illegal; predication
  buffer offsets multiple of 8, not allowed in bundles.
- `swap-chains`: flip-model effects only, buffer count > 1; cap CPU frames in flight with a
  frame-count fence (typically buffers minus one); `ResizeBuffers` required across windowed/
  fullscreen transitions.
- `subresources`: RTVs cover one mip slice; CPU `WriteToSubresource` on textures needs COMMON state
  (buffers exempt).
- `understanding-the-d3d12-debug-layer`, `using-d3d12-debug-layer-gpu-based-validation`, `use-dred`:
  debug layer validates linkage/binding/states; GBV executes shaders to validate; DRED breadcrumbs
  survive device removal but only approximate the failing op.

## 2. Audit of the eye-adaptation compute chain (this change)

| rule | source | verdict |
|---|---|---|
| CBV 256-byte alignment | default-texture-mapping | **was violated** (64-byte CBV) -> fixed: 256-byte upload buffer, CBV SizeInBytes 256 (`CreateEyeAdaptationResources`) |
| shader-visible heap for `SetDescriptorHeaps` | ne-d3d12-d3d12_descriptor_heap_flags | **was violated** (`DescriptorHeapFlags.None`) -> fixed: `ShaderVisible` on `_eyeHeap` |
| UAV barrier between dispatches on same UAV | using-resource-barriers | **was violated** (clear/merge on merged histogram, per-tile write->read, merge write->exposure read) -> fixed: `UavBarrier` helper (`ID3D12GraphicsCommandList.ResourceBarrierUnorderedAccessView`, Vortice 3.8.3's `D3D12_RESOURCE_UAV_BARRIER` wrapper) called three times between the four dispatches |
| barrier before/after state agreement | using-resource-barriers | compliant: every buffer state lives in a tracked `_…State` field through `Transition` |
| structured view format UNKNOWN + stride | creating-descriptors | compliant: `StructuredView`/`StructuredUav` use `Format.Unknown`, stride 4 |
| UAV buffers need AllowUnorderedAccess | creating-descriptors (UAV creation) | **was violated** (`ResourceFlags.None`) -> fixed on exposure/per-tile/merged buffers |
| descriptors immutable while referenced | descriptor-heaps-overview | compliant: `_eyeHeap` populated once at init, before any submission |
| Tier1/2 tables cover only valid descriptors | hardware-support | compliant: each table range is 1 descriptor and every table points at a populated slot |
| root signature matches PSO at dispatch | using-a-root-signature | compliant: `_eyeRootSignature` set before each of the four dispatches, all PSOs built from it |
| 64-DWORD root budget | root-signature-limits | compliant: CBV 2 + table 1 + table 1 = 4 |
| single-queue ordering, fence before CPU read | user-mode-heap-synchronization | compliant: all dispatches in the frame's one DIRECT-queue command list; `ReadEyeExposureOnce` fences after the copy and waits before `Map`; documented in `RunEyeAdaptation` doc comment |
| upload = CPU-write-once | uploading-resources | compliant: cbHistogram and the 1.0 seed are written once, never remapped |
| readback buffer + Map/Unmap | readback-data-using-heaps / upload-and-readback | compliant: `_exposureReadback` is a readback buffer, mapped only after the fence |
| allocator reset after GPU completion | recording-command-lists | compliant: readback list resets `_allocators[0]` after `WaitForFenceValue` of the submitted frame |

If the chain ever moves to a COMPUTE queue, `user-mode-heap-synchronization` demands queue-to-queue
fences plus per-frame renaming of the histogram/exposure buffers; the doc comment on
`RunEyeAdaptation` records this.

## 3. Pre-existing viewer behaviour (spot-checked against §1)

- Frames in flight: swap chain is flip-model with a per-frame fence wait before reuse
  (`_frameFenceValues`) — matches swap-chains guidance.
- Upload buffers (`CreateUploadBuffer`) are write-once per content (constants rebuilt per frame are
  re-uploaded into fresh space, never rewritten in place while queued).
- Texture uploads use `CopyTextureRegion` with `GetCopyableFootprints` pitches (256/512 alignment
  honoured by the footprint), matching upload-and-readback-of-texture-data.
- `_readback` (screenshot) is a readback buffer mapped after the frame fence.
- Root signatures: terrain 60 dwords + CBV 2 + table 1 = 63 (comment at creation cites the 64 limit);
  post 20 dwords + table 1; prop constants + tables; text constants + table — all within budget.
- Descriptor heaps bound per pass are all `ShaderVisible` (post/prop/text/srv heaps).
- Resource lifetimes: dispose happens after the final fence wait in `Dispose`.

Anything not listed here was not audited; the sweep agent's `docs/anno1800/archive/HARDCODE-SWEEP.md` covers data
values, this file covers API rules.

## 4. Shader literals handed to DXC must be ASCII (observed 2026-11-04)

`CompileShader` passes the C# raw string straight to `DxcCompiler.Compile`. A **non-ASCII character
anywhere inside that literal** makes the source DXC actually parses shorter than the literal, and the
symptom is a phantom error near the end of the source, on a line whose text is valid and complete in
the file:

| non-ASCII characters inside `ShaderSource` | run result |
|---|---|
| 4 (two em dashes, two ellipses, in new comments) | `Terrain.hlsl:385:21: error: use of undeclared identifier 'atmosphereC'` — the source line is `return SceneColour(atmosphereColor);`, so the identifier was cut mid-token |
| 1 (one em dash left) | `Terrain.hlsl:385:38: error: expected '}'` |
| 0 | compiles, 0 errors |

Control: the same text extracted byte for byte from the literal and compiled with the Windows SDK
`dxc.exe` (`-T vs_6_0 -E VSMain`) is clean at every count, so the truncation is in the managed →
native marshalling of the source string, not in the HLSL. The exact mechanism was not isolated.

**Rule: keep every shader literal ASCII** — `-`, `...`, `->` instead of typographic dashes,
ellipses and arrows. Comments outside the literals are unaffected.

