# Size-class render gate — 2026-11-08

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

One headless frame per distinct world size, 320x180, against the installed game. This is the
**size-class gate only** (AGENTS gate 4); it is not the all-island render smoke.

Command per row:

```
IslandViewer "<game>" <stem> --screenshot ws-<size>.png --size 320x180
```

| world size | island | exit | png | not-found | omissions | failed invariants |
|---:|---|---:|---|---:|---:|---:|
| 64 | `moderate_dst_08` | 0 | `size-renders/ws-64.png` | 2 | 47 | **0** |
| 128 | `moderate_3rdparty06_01` | 0 | `size-renders/ws-128.png` | 2 | 62 | **0** |
| 192 | `moderate_dst_01` | 0 | `size-renders/ws-192.png` | 2 | 46 | **0** |
| 256 | `moderate_battlesite_01` | 0 | `size-renders/ws-256.png` | 2 | 53 | **0** |
| 320 | `moderate_strandedsailor_01` | 0 | `size-renders/ws-320.png` | 2 | 54 | **0** |
| 384 | `colony02_l_05` | 0 | `size-renders/ws-384.png` | 1 | 49 | **0** |
| 768 | `moderate_c_01` | 0 | `size-renders/ws-768.png` | 2 | 80 | **0** |

All seven sizes produced a frame with zero failed invariants. The omissions are the labelled
`RenderOmission` set, not silent failures; the counts differ by island content (the 768 WS island
has the most, 80).

Evidence: the seven PNGs in `size-renders/`. The per-run `report.md` files are under
`%LOCALAPPDATA%\IslandEditor\log\runs\<session>\`.

Not covered here: the all-island render smoke (301 frames), the `--dump-props` scene gate, and the
material/placement CSV classification.
