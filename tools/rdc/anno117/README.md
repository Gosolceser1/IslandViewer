# Anno 117 RenderDoc capture scripts

These scripts capture **real Anno 117 game frames** (not the viewer). They replace the thin
`Anno117.exe` launcher stub with a shim that starts the real binary under RenderDoc, because
RenderDoc must hook the renderer before it creates D3D12.

Full procedure, evidence and troubleshooting: `docs/anno117/tools/RENDERDOC-CAPTURE-117.md`.

| script | purpose |
|---|---|
| `install-capture-shim.ps1` | back up `engine.ini`, disable Streamline for the capture run, rename `Anno117.exe` → `Anno117.real.exe`, compile and install `Anno117Shim.cs` as `Anno117.exe` |
| `launch_capture_session.ps1` | start the game through Steam and wait until `Anno117.real.exe` runs with `renderdoc.dll` loaded |
| `capture_now.ps1 -Label <name>` | send RenderDoc's F12 capture key, rename the capture to `<label>_frameNNN.rdc`, append to `captures-index.jsonl` |
| `restore-game.ps1` | undo the shim, restore `engine.ini`, remove stray `renderdoc.dll` |
| `verify_capture.py` | replay one capture headlessly (via `qrenderdoc --python`) and list its water events |
| `Anno117Shim.cs` | source of the launch shim installed by `install-capture-shim.ps1` |

Capture folder used on this machine:
`C:\Users\vadim\Desktop\IslandEditor-Old-data\anno117-water-captures`.
