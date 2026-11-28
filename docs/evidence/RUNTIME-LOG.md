# Runtime log — what the engine actually did

Game: 1800        Topic: reference
Status: current
Last verified: 2026-11-06 (mtime)
Supersedes: -        Superseded by: -

File: `%USERPROFILE%\OneDrive\Documents\Anno 1800\log\Anno1800_LOGFILE_NZXT-B-650-E_2026-11-03-00-07-14.log`
352,421 B, 3,586 lines, session 2026-11-03 00:07–00:12.

This is the only source of **runtime** truth we have. Everything else is static.

## Device and API — resolves two open questions

```
rd3d::CDevice3D12::CreateDevice: Created DirectX12 device with feature level 12.0
                                 for adapter 'NVIDIA GeForce RTX 4090'
```

So on this install:

* the **DX12 backend runs**, not DX11 — which of the two `CRenderEngine` vtables is DX12 is now
  settled in practice (the DX11 path never executes);
* **feature level 12.0** exactly, matching `D3D12CreateDevice(adapter, 0xC000, …)`.

```
rd3d::COutputWindow::Create: Display 0: 3840 x 2160 resolution
rd3d::COutputWindow::Create: Clamped resolution: 3840 x 2160
rd3d::CDevice3D::Reset: BackBuffer size 3840x2160
```

The "Clamped resolution" line confirms the clamping path in `COutputWindow::Create`
(`0x141d0d6b0`) is live.

## Shader paths — the `.fxo` cache scheme

```
rd3d::CShaderManager::InitDirectories: Effect file root dir: ''
rd3d::CShaderManager::InitDirectories: Using precompiled shader path:
    'C:/Users/vadim/OneDrive/Documents/Anno 1800/shaders/'
```

Two lookups happen, in this order:

1. **user precompiled dir** — `C:/Users/<user>/OneDrive/Documents/Anno 1800/shaders/precompiled/<name>.fxo`
2. **shipped RDA** — `data/shaders/cache/<name>.fxo`

Both use the **same hashed file name**, e.g.

```
1322b0adf14ac311be950389d1a13dc9_697ad087f64eaec9e29e4865759e2382_acc0cdf7b6dc87a1c8da369b3abfdc61.fxo
```

i.e. `<32 hex>_<32 hex>_<32 hex>.fxo` — three hashes (effect / define-set / source, by position).
Missing entries are reported as `Failed to open file … error 2`, which is what fills the log at
00:09:02 and 00:09:22.

When no precompiled entry exists the engine falls back to **`.fx` source**:

```
Failed to open file data/shaders/fx/terrain_tundra.fx failed with error 3
```

That line names one **missing variant**, not a missing source tree. The install ships the HLSL
sources: `data/shaders/fx/` holds 89 `.fx` (e.g. `terrain.fx` 2,809 B, `terrain_africa.fx`,
`terrain_arctic.fx`, `terrain_baking.fx` 42,828 B, `terrain_compress.fx` 23,271 B) and
`data/shaders/include/` holds 67 `.fxh` (e.g. `terrain.fxh` 79,545 B), all in `data1.rda`; the
precompiled cache `data/shaders/cache/` holds 56,832 `.fxo`. `terrain_tundra.fx` is simply one of
the variants that was never shipped - the earlier conclusion "no sources ship" was drawn from that
single failed open and is wrong.

## Runtime-observed classes

Every `namespace::class::method` that actually logged, with counts. This is independent
corroboration of the decompiled map.

| count | class |
|---:|---|
| 2,714 | `rd3d::CTexture12` (`CreateViews`) |
| 640 | `rd3d::CSession` (`LoadIsland` 210, `ProcessResource` 420, `DoFinalizeLoading` 10) |
| 59 | `rdsdk::CLogger` |
| 27 | `rdgs::CSessionLoaderJob` (`Execute` 15, `StartLoading` 6, `PublishSession` 6) |
| 23 | `rd3d::CBinkMovie` |
| 18 | `rd3d::CCommandList12` |
| 11 | `rd3d::CRenderInterface` |
| 7 | `rd3d::CSessionManager` |
| 5 | `rdgs::CMapGenerator` |
| 3 | `rdto::CToolOneDataLoader` |
| 2 | `rd3d::CShaderManager`, `rd3d::COutputWindow`, `rdgs::CAccountSettings` |
| 1 | **`rdgc::CGameClient::Run`**, `rd3d::CDevice3D12`, `rd3d::CDevice3D`, `rd3d::CRenderEngine`,
`rd3d::CAmdGpuServices`, `rdgs::CTextSourceResolver`, `rdnet::CConnectionTo` |

`rdgc::CGameClient::Run` is the **app-level entry point**, confirming the `GameClient.cpp` path
string. So the engine's own vocabulary is: `rdgc::CGameClient` (app), `rdgs::CSessionLoaderJob`
(jobs), `rd3d::CSession`/`CSessionManager` (session), `rd3d::CRenderEngine` (render).

Also live: `rd3d::CRenderEngine::BeginFrame: All managers and renderers finished loading their most
essential resources (all EssentialsLoaded() calls succeeded)` — the `EssentialsLoaded` gate the
static analysis found is real and observable.

## Sessions created

```
Default
Session Worldmap (180039)
SouthAmerica_Session (180025)
SunkenTreasures_Session (110934)
Arctic Session (180045)
African_Session (112132)
Europe_Session (180023)
```

Seven, each through `CRenderInterface::ProcessSessionCreate` → `CSessionManager::CreateSession`, and
terrain through `ProcessSessionCreateTerrain`. The session "type" the static analysis could not name
is a plain int at `CSession+0x40`; the log shows the names come from a string, not an enum.

## Real errors in this session

| error | count | meaning |
|---|---:|---|
| `rd3d::CTexture12::CreateViews: CreateShaderResourceView failed!` | 2 | a texture's SRV could not be created — likely one of the missing assets below |
| `Failed to open file data/shaders/fx/terrain_tundra.fx` | 2 | that variant source is not shipped; the source tree itself is (89 `.fx`, 67 `.fxh`) |
| `Failed to open file data/config/engine/ambientsettings/local/dlc03_01_storm.xml` | 1 | ambient missing |
| `Failed to open file … .prp / .ifo / .bfg / .cfg` under `test_data/` and `data/dev/` | many | dev placeholders not shipped |
| `rd3d::CAmdGpuServices::InitLibrary: Failed initializing AMD GPU Services (return code 6; this is fine for machines with a non-AMD graphics card)` | 1 | expected on NVIDIA |
| `rd3d::CCommandList12::Create: Failed querying ID3D12DebugCommandList1!` | 18 | debug interface absent (not a debug build) |

`CTexture12::CreateViews` is called 2,714 times and fails twice. That is the only render-path error.

## What this log does NOT answer

* Swapchain format index — not logged.
* MSAA sample count — not logged.
* vsync / present sync interval — not logged.
* Per-render-target formats — not logged.
* Pass or render-target names — not logged.

So the target-format question still has to come from the code (`RD3D-PASSBIND.md` / `RD3D-FXO-SCHEMA.md`).
