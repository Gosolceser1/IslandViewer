# `DXGI_ERROR_DEVICE_REMOVED` — how the engine handles it (corrected)

Decoded 2026-11-27 against `Anno1800.exe` (sha256 `c323fd6b…5a150da1e7`, image base `0x140000000`) and its shipped modules.

## Correction to the first pass

The engine renders through **both** APIs. The import table only carries the D3D11 entry point, but the D3D12
path is bound at run time, and the shipped modules prove it:

| evidence | address / file |
|---|---|
| `d3d12.dll` loaded dynamically | strings `0x1450035A0`, `0x1451F5AF0` |
| `D3D12SerializeRootSignature` | `0x145E48D06` |
| `D3D12GraphicsCommandList2 (needs Win10 Fall Creators update)!` | `0x1451F8091` |
| `D3D12DebugCommandList1` | `0x1451F80E1` |
| `dxcompiler.dll` (20.1 MB) + `dxil.dll` shipped for DXIL | `Bin/Win64/` |
| `GFSDK_Aftermath_Lib.x64.dll` (1.2 MB) shipped | `Bin/Win64/` |

So the earlier "D3D11 only" statement was wrong, and the device-loss handling is **not** absent — it is
implemented through NVIDIA Aftermath plus the engine's own D3D12 breadcrumb buffer.

## The real chain

```
Present fails
  -> rd3d::CDevice3D::OnPresentFailed            (string 0x1451EC0B0, Device3D.cpp; FUN_141cd1130)
       -> rd3d::CAftermath::CreateCrashReport    (string 0x1451E98B0, Aftermath.cpp; FUN_141c72f00)
            -> GFSDK_Aftermath_GetDeviceStatus
            -> GFSDK_Aftermath_GetData           (per command list / context)
            -> GFSDK_Aftermath_GetPageFaultInformation
            -> BreadcrumbBuffer12::Report        (string 0x1451F7DB7)
       -> writes the crash report and ends the process
```

`FUN_141cd1130` (`OnPresentFailed`) is the only caller of `FUN_141c72f00` (one `call rel32` at
`0x141cd11fa`; the other reference is `.pdata`). So **a failed present is what triggers the report**, and
the report is the engine's entire device-loss response: it diagnoses and exits, it never recreates the
device.

## The vocabulary the engine prints (all literals from `Aftermath.cpp`)

Device status (`GFSDK_Aftermath_DeviceStatus`):

| text | meaning |
|---|---|
| `The GPU is still active, and hasn't gone down.` | status OK |
| `Run out of memory to complete operations.` | out of memory |
| `A long running shader/operation has caused a GPU timeout. Reconfiguring the timeout length might help tease out the problem.` | **TDR / timeout** |
| `An invalid VA access has caused a fault.` | page fault |
| `The device has been reset.` | device reset |
| `The GPU has stopped executing.` | **GPU hung** |
| `An invalid rendering call has percolated through the driver.` | invalid call |
| `Unknown problem - likely using an older driver incompatible with this Aftermath feature.` | unknown |

Per command list / context (`BreadcrumbBuffer12::Report`):

```
\t%s (%s):\n                                              header, name + id
\t\tThis command list has begun execution on the GPU (%s).\n
\t\tThe GPU has not started processing this command list yet.\n
\t\tThis command list has finished execution on the GPU.\n
\t\tThis context has an invalid state which could be caused by an error.\n
```

Page-fault detail: `AppResource: %s`, `Faulting GPU VA: 0x%x`,
`BufferHeap: %d, StaticTextureHeap: %d, RtvDsvTextureHeap: %d, PlacedResource: %d, Destroyed: %d`,
`Format: %d, Size: %d, Width: %d, Height: %d, Depth: %d, Levels: %d`.

Failure paths it also handles: `Failed to get Aftermath device status!`,
`Failed to get Aftermath context data!`, `Failed to get Aftermath page fault information!` — i.e. a report
that cannot be filled still prints why and still ends the run.

## What the viewer must do (game-derived, with DRED standing in for Aftermath)

Aftermath is NVIDIA-only and needs the SDK, but D3D12 ships its own equivalent: **DRED**. The engine's
behaviour maps one-to-one:

1. **Trigger on the failed present/execute**, exactly as `OnPresentFailed` is triggered — not on an
   arbitrary exception in `Dispose`.
2. **Query the reason**: `device.GetDeviceRemovedReason()` and print it with the same classification the
   engine prints (hung / reset / timeout / page fault / out of memory / invalid call / unknown).
3. **Print the breadcrumb list**: the engine uses `BreadcrumbBuffer12`; the D3D12 equivalent is
   `ID3D12DeviceRemovedExtendedData::GetAutoBreadcrumbsOutput` — the last completed and last *begun*
   command list, per pass. Print the pass names in the same shape (`name (id): begun/finished/not started`).
4. **Page fault detail when present**: `GetPageFaultAllocationOutput` gives the resource, the faulting VA
   and the heap — the DRED counterpart of the engine's page-fault block.
5. **Exit after the report**, non-zero, no modal — the engine never recreates the device and neither
   should the viewer.

## The viewer's two bugs against this contract

1. **Shutdown reads a dead device.** `Dx12Viewer.Dispose` runs `if (gpuIdle) { for (slot) _gpu.Retire(slot); }`
   and `GpuTimers.Retire` maps the readback (`GpuTimers.cs:324-352`). `gpuIdle` is a queue-idle test, not a
   device-health test, so on a removed device the map throws inside `Dispose`. Fix: check
   `GetDeviceRemovedReason()` before the retire loop and before `Create`'s `GetTimestampFrequency`; skip the
   readback when it is not `S_OK`; log and continue.
2. **Root cause: resources rebuilt while frames still reference them.** A menu-driven resize/quality/
   borderless change that releases or recreates GPU resources without first waiting on the frame fence
   leaves submitted command lists pointing at freed memory — the hang that removes the device. Fix:
   `WaitForFenceValue` every in-flight frame, drain the retirement queue, then release; a swapchain resize
   must also wait for the last `Present`.
