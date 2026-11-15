# RenderDoc capture tools

Headless RenderDoc scripts for the game captures (work/CAPTURE-SYSTEM.md).
Every script runs as

    "C:/Program Files/RenderDoc/qrenderdoc.exe" --python tools/capture/<script>.py

with its inputs in `RD_*` environment variables (each script's docstring has
them) and writes into `RD_OUT`. Scripts end with `os._exit(0)`, so the
qrenderdoc process exits on its own.

| script | answers |
|---|---|
| `rd_extract.py` | the whole frame as tables: draws.jsonl, blocks.jsonl, resources.json |
| `rd_frame.py` | pass structure and per-run inputs (INVENTORY-1800.md was built from it) |
| `rd_water.py` | the water passes' inputs |
| `rd_survey.py` | counts: action kinds, API calls, pipelines, shaders |
| `rd_dump_frame.py` | everything a native replay of the frame needs (`native/frame.rs`) |
| `rd_dump_draw.py` | everything one draw needs (`native/replay.rs`) |
| `rd_pixel.py` | why a pixel has its value: pixel history, shader debugger |
| `rd_inspect.py` | `usage`, `calls`, `disasm`, `textures`, `writers` |

RenderDoc API notes: memory `renderdoc-api`; enum orders that differ from
D3D's (comparison functions, blend factors) are translated in
`vendor/gpui-editor-kit/src/native.rs`.
