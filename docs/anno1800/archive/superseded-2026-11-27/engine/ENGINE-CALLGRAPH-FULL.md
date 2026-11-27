# Full direct-call graph of `Anno1800.exe`

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Every direct `E8 rel32` call whose source is inside a `.pdata` function body and whose target
is exactly a `.pdata` function start. This is the whole-population graph; `engine-callgraph.tsv`
is the named-only subset.

## Counts

| item | value |
|---|---:|
| `.pdata` functions | **279,568** |
| `E8` sites scanned (`.text` + `.text1`) | 2,251,851 |
| mapped calls (source inside a function, target a function start) | **1,155,392** |
| unique call edges | **761,622** |
| functions making at least one call | 211,034 |
| functions called at least once | 105,742 |
| functions never called (direct) | 173,826 |
| `E9` sites scanned (tail jumps) | 1,040,300 |
| unique `E9` edges to a function start | 16,310 |
| named-graph edges reproduced here | **2557 / 2557** |

## Extremes

- largest fan-out: `0x14120dfb0` with **4,692** distinct callees
- largest fan-in: `0x14004f460` with **33,701** distinct callers

## Top fan-out (most distinct callees)

| function | callees | name |
|---|---:|---|
| `0x14120dfb0` | 4,692 |  |
| `0x141feb9b0` | 1,856 |  |
| `0x14289b820` | 1,469 |  |
| `0x14295c590` | 1,235 | phoenix::Color (shared) |
| `0x142998ed0` | 1,188 |  |
| `0x141ff4d70` | 1,033 |  |
| `0x140323660` | 1,026 |  |
| `0x144257690` | 897 |  |
| `0x14126ea80` | 854 |  |
| `0x142436370` | 835 |  |
| `0x1417dc170` | 746 |  |
| `0x141250dc0` | 655 |  |
| `0x141072e70` | 603 |  |
| `0x1411b7bd0` | 555 |  |
| `0x142871d40` | 518 |  |
| `0x1441b0ea0` | 483 |  |
| `0x1417e8900` | 476 |  |
| `0x142869900` | 468 |  |
| `0x140acd770` | 468 |  |
| `0x1448f5e80` | 466 | JobManageConnection::checkMessageAvailability |

## Top fan-in (most distinct callers)

| function | callers | name |
|---|---:|---|
| `0x14004f460` | 33,701 |  |
| `0x1443e9a48` | 31,950 |  |
| `0x14004f180` | 23,240 |  |
| `0x1440a8750` | 23,207 |  |
| `0x1443d5968` | 21,397 |  |
| `0x1443d6014` | 20,609 |  |
| `0x1443d5fb4` | 20,608 |  |
| `0x1443d81d4` | 19,580 |  |
| `0x1440aae10` | 15,228 |  |
| `0x140139810` | 14,476 |  |
| `0x1400f2a10` | 14,339 |  |
| `0x1400f2a70` | 14,339 | cpp_function::cpp_function |
| `0x14408af60` | 14,251 |  |
| `0x1449979e0` | 12,397 |  |
| `0x14004f950` | 12,081 |  |
| `0x1443d5e74` | 11,790 |  |
| `0x1443f7284` | 11,758 |  |
| `0x14004ee50` | 10,957 |  |
| `0x1443d8d00` | 10,766 |  |
| `0x140a119f0` | 10,390 |  |

## Out-degree distribution

| distinct callees | functions |
|---:|---:|
| 0 | 68,534 |
| 1-4 | 147,289 |
| 5-16 | 51,355 |
| 17-64 | 11,172 |
| 65-256 | 1,174 |
| 257+ | 44 |

## Files

- `engine-callgraph-hubs.tsv` - the 1,000 functions with the highest fan-in, with names,
  callers, callees and body size.

## Limits

- Direct calls only. Virtual dispatch, indirect `call reg`, imports and returns are not edges.
- `E8` bytes inside a function body that are data (jump tables, immediates) are excluded by
  requiring the decoded target to be an exact `.pdata` function start; the source must also lie
  inside a function body.
- `E9` tail jumps are reported as a count, not merged into the call graph.
- A function with no incoming direct edge may still be called indirectly, through a vtable, or
  be an entry point.

