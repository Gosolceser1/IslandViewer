# WPF hosting: D3D12 through `D3DImage` (`--wpf`)

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

`D3DImage` accepts **only** an `IDirect3DSurface9`. A D3D12 renderer therefore cannot hand it a
resource; the frame has to cross the API boundary. The viewer implements that bridge in
`Rendering/D3DImagePresenter.cs` and hosts it in `Window/WpfViewerHost.cs`.

## Pipeline

```
D3D12 scene target (B8G8R8A8_UNorm)
  → D3D12 shared texture, 2 slots        (D3D12_HEAP_FLAG_SHARED, CreateSharedHandle → NT handle)
  → D3D11 OpenSharedResource1            (one opened texture per slot)
  → D3D11 legacy-shared texture          (MISC_SHARED → a handle D3D9Ex can open)
  → D3D9Ex render-target texture         (A8R8G8B8, opened from that legacy handle)
  → IDirect3DSurface9 → D3DImage.SetBackBuffer
```

Two GPU copies per presented frame. That is the cost of the API gap, not a viewer choice.

## Rules the implementation follows

| rule | why | where |
|---|---|---|
| `B8G8R8A8_UNorm` on DXGI, `A8R8G8B8` on D3D9 | a format mismatch makes WPF convert the surface on the CPU | `D3DImagePresenter.Create` |
| `SetBackBuffer` once | calling it per frame rebuilds WPF's composition wrapper | `Present` (`_backBufferSet`) |
| two shared slots, ping-pong | the renderer fills one while the bridge copies the other | `Slots = 2`, `Shared12(slot)` |
| present one frame behind | the fence for frame N-1 has had a whole frame to complete, so the copy rarely waits | `Dx12Viewer.RunWpf` |
| `Dispatcher.BeginInvoke`, not `Invoke` | the render thread must never block on the UI thread | `Present` |
| `Lock` → `AddDirtyRect` → `Unlock` | the critical section stays on the UI thread and is three calls | `Present` |
| `DeviceContext.Flush()` before the message | WPF must not compose a surface whose copy is still queued | `Present` |
| fixed render size, `BitmapScalingMode.Linear` | resizing the back buffer per window pixel recreates GPU resources | `WpfViewerHost.Run` |
| render thread separate from the WPF dispatcher | input and layout stay responsive | `WpfViewerHost.Run` |
| pacing on `CompositionTarget.Rendering` | do not queue frames the compositor discards | `RunWpf(framePacing)` |

## Measured

`IslandViewer "<game>" moderate_l_14_river_01 --wpf --size 800x450`, RTX 4090:

| build | fps |
|---|---:|
| single shared texture, `Dispatcher.Invoke`, wait on the just-submitted fence | 320 |
| 2-slot ping-pong, `BeginInvoke`, one-frame-behind fence | **548–557** |

The first frame still pays the one-time shadow-map/upload cost (49.8 ms), after which the frame
time is 0.86 ms of GPU work; the rest of the frame is the display bridge.

## Limits that remain

- One presentable surface: `D3DImage` has a single back buffer, so the D3D9 texture is reused. The
  ping-pong covers the D3D12 side only.
- Fixed size. A window resize would rebuild the D3D9 surface and the D3D11 devices; the host keeps
  the shipped size and lets WPF scale.
- No v-sync guarantee. The loop is paced by `CompositionTarget.Rendering`, which on this machine
  fires well above 60 Hz, so frames are produced faster than a monitor refresh. Capping to the
  display rate is not done because WPF exposes no reliable refresh rate here.
- The `--wpf` path is additive: `--screenshot`, `--stream-shots` and `ISLAND_ORBIT_CAPTURE` still
  use the Win32 swap-chain path, which is unchanged.
