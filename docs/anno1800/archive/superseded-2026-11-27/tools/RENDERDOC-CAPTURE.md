# Capturing a real game frame with RenderDoc (2026-11-07)

Game: 1800        Topic: tools
Status: current
Last verified: 2026-11-12 (mtime)
Supersedes: -        Superseded by: -

> **Profile location (found 2026-11-12):** `Documents` is redirected to OneDrive, so the config the
> game reads is `C:\Users\vadim\OneDrive\Documents\Anno 1800\config\engine.ini` — and it is **JSON**,
> not INI: the key is `"RenderEngine": { "LoadRenderDocDLL": true }`. Writing a `[RenderEngine]` ini
> at the game root does nothing (measured: the setting stayed false and the DLL was never loaded).
> Backup of the edited file: `engine.ini.bak-2026-11-12`.
>
> How to *use* the tool once a capture exists — windows, capture options, the D3D12/tessellation
> debugging limits, the python calls that find a resource's writer, and the procedure for the open
> height-page question — is in `RENDERDOC-PLAYBOOK.md`. This page is only the Anno launch setup.

## The working route (2026-11-24): launch shim

Measured working on 2026-11-24 (11 Old World captures, register in
`docs/anno1800/water/ANNO1800-WATER.md` §K.E). It is the Anno 117 shim method
(`docs/anno117/tools/RENDERDOC-CAPTURE-117.md` §3) ported to 1800: `Bin\Win64\Anno1800.exe` is
renamed `Anno1800.real.exe` and replaced by a 6 KB shim that runs `renderdoccmd capture
--opt-hook-children` on the real exe. Steam's `/wait -uplay_steam_mode` relaunch goes through the
shim as well, so the rendering process is hooked from creation (`renderdoc.dll` in its modules, the
overlay shows "Capturing D3D12").

```powershell
pwsh -File tools\rdc\anno1800\install-capture-shim.ps1
pwsh -File tools\rdc\anno1800\launch_capture_session.ps1
pwsh -File tools\rdc\anno1800\capture_now.ps1 -Label <region>_<view>          # one F12 capture
pwsh -File tools\rdc\anno1800\capture_zoom_ladder.ps1 -Label <name> -Steps 3  # input-only zoom ladder
pwsh -File tools\rdc\anno1800\restore-game.ps1                               # back to shipped
```

Captures land in `C:\Users\vadim\Desktop\IslandEditor-Old-data\anno1800-water-captures\` as
`<label>_frameNNN.rdc` (`captures-index.jsonl` beside them). Name labels `<region>_<place>_<view>`.
The game holds the GPU lock (`%TEMP%\gpu-replay.lock`) for the whole session. The sections below are
the older routes, kept as the record of what does not work.

## Setup (2026-11-07, superseded by the shim)

| item | value | evidence |
|---|---|---|
| engine switch | `engine.ini` `RenderEngine.LoadRenderDocDLL = true` | key string `0x1450ff6e0`; backup `engine.ini.bak-2026-11-07`, one-line diff |
| DLL | `renderdoc.dll` v1.47 copied to `<game>\Bin\Win64\` | the exe names the bare `renderdoc.dll` (`0x1451f6b20`), so the loader searches the exe folder first; same version as the installed UI |
| launcher | `Desktop\anno-fps\start-renderdoc-capture.ps1` (`-Benchmark` adds `/benchmark`) | Steam app 916440; the Steam → Ubisoft relaunch (`-uplay_steam_mode`) keeps the switches |

INFERRED: that `LoadRenderDocDLL` calls `LoadLibrary("renderdoc.dll")`. The two strings and the
LoadLibrary imports are leads; the reading function was not traced. If RenderDoc cannot attach,
that inference is wrong and the fallback is RenderDoc's own *Launch Application* on
`Anno1800.exe` (which the Ubisoft relaunch may defeat).

To undo: set the key back to `false` (or restore the backup) and delete
`<game>\Bin\Win64\renderdoc.dll`. Steam's "verify files" does not remove an extra DLL.

## What to read from one capture (the open questions)

1. **Baked terrain arrays** (`docs/anno1800/engine/TERRAIN-BAKE-PORT.md` §5, the hard gate): find a terrain draw
   (`DrawTerrainNode` binds `cBakedDiffTexArray` / `cBakedHeightTexArray` / `cBakedSpecTexArray` /
   `cBakedNormalTexArray`). Record each array's width, height, **array size**, mip count and format,
   and whether the four share one size.
2. **`cTrnBakedTexArrayIndex`** in `cbTerrainNode` (b1 space3) for several draws, against which
   mesh page / node the draw covers.
3. **The bake itself**: the `TerrainBakeSplat` draws (MRT x4) — how many per bake, target size,
   and what area of the island one bake covers.
4. **Present**: sync interval and swap-chain flags, the frame-latency waitable (closes subI).
5. Shadow partitions: count and sizes of the shadow depth targets.

Each value read from a capture is a measured value and is cited as `capture <file>.rdc, event N`.

## The `LoadRenderDocDLL` route is dead in this build (measured 2026-11-12)

The config the game reads is the **JSON** `C:\Users\vadim\OneDrive\Documents\Anno 1800\config\engine.ini`
(`Documents` is OneDrive-redirected), key `"RenderEngine": { "LoadRenderDocDLL": true }`. Setting it
and placing `renderdoc.dll` 1.47 in `Bin\Win64` does **not** load RenderDoc, and the binary says why:

| query | result |
|---|---|
| `refs 0x1451f6b20` (`"renderdoc.dll"`) | **2 references, both probes**: `FUN_141d21a80` (`0x141d21aa1`) and `FUN_141d457b0` (`0x141d457e0`) call `GetModuleHandleW` on it and return a tool code (1 `WinPixCaptureExperiment.dll`, **2 `renderdoc.dll`**, 4 `Nvda.Graphics.Interception.dll`/`nvperfapi64.dll`, 5 `shimd3d12_64.dll`) |
| `refs 0x1450ff6e0` (`"LoadRenderDocDLL"`) | **1 reference**, `0x140a6f8bd` inside the settings reader `FUN_140a6f7a0` — it only stores the flag at `+0x34` |

So there is **no `LoadLibraryW("renderdoc.dll")` in the executable**: the flag is recorded and nothing
consumes it to load the DLL. The 2026-11-07 capture therefore went through RenderDoc's own launcher,
not through this flag (or through an older build). Measured live: the settings byte `+0x34` stayed 0
after the flag was set, and `renderdoc.dll` never appeared in the game's module list.

The three launch routes and their walls (all measured):

| route | result |
|---|---|
| `renderdoccmd capture` on `Anno1800.exe` | exe "finished executing" in **1.2 s, exit 0** — hands off to the launcher |
| Steam under `renderdoccmd --opt-hook-children` | Steam starts with `renderdoc.dll` loaded but **0 `steamwebhelper` processes and no window** (two attempts, 2.5 min wait) — it never becomes able to launch the game |
| game loads `renderdoc.dll` itself | impossible in this build (table above) |

Remaining option, not taken: RenderDoc's **global process hook** (`AppInit_DLLs` shim, needs secure
boot off, documented as a last resort and it rewrites a registry key). Everything was reverted after
the test: `engine.ini` restored from `engine.ini.bak-2026-11-12`, `renderdoc.dll` removed from
`Bin\Win64`, Steam restarted unhooked.

