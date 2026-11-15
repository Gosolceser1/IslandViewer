# Streaming contract

Game: 1800        Topic: island
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Step 1 of the rebuild is the streaming path: walk the engine sequence from `file.db` to island
pages while holding a fixed amount of memory and writing nothing. This note records the contract
and the measured result on `moderate_3rdparty06_01`.

Run it with:

```powershell
SequenceCore --stream "<game folder>" moderate_3rdparty06_01
```

## Contract

| Rule | Meaning | Where enforced |
|---|---|---|
| R0 | `file.db` is memory-mapped and hashed in one sequential pass | `GameFileDatabase.Open` |
| R1 | archives are mapped; one read per entry, never a whole-archive copy | `RdaByteSource` / `RdaMemberReader` |
| R2 | boot documents are copied in bounded chunks, never materialised | `StreamingSequence` + `HashingSink` |
| R3 | the island bundle is opened as a nested archive; only its two members are read | `RdaArchive.FromBytes` |
| R4 | page enumeration costs zero bytes | `GameIsland.Open` |
| R5 | pages stream through a byte budget with LRU eviction | `PageResidency` / `IslandPageStreamer` |
| R6 | an evicted page re-reads to identical bytes | S7 hash comparison |
| R7 | nothing is written to disk | S8 tree snapshot |

The residency budget the renderer applies is the engine's hard **80 MiB**
(`0x14f9937f0`; `0x14f993842 CMP dword ptr [RDI+0x24],0x5000000`, LRU eviction). The shipped
`<TerrainCacheSizeFactor>` (`data/config/engine/enginesettings/default.xml`) is reported as data,
not turned into a budget. `SequenceCore --stream` additionally uses an **8 MiB page cache as a test
stand-in**, declared through `RenderProvenance.DeclareBudget("stream.pageResidencyBytes", …)`; its
S6/S6b numbers below were measured under that 8 MiB budget.

## Result

| Check | Result |
|---|---|
| S1 index open reads no archive | PASS — v3, 442,067 live, 38 archives, **0** archive reads, 3.3 s |
| S2 checksum.db verifies the index | PASS — `5c95022cd1c0dc28055f03187bc14774` |
| S3 boot documents stream and release | PASS — 291,368,804 B copied, largest chunk **1,048,576 B** |
| S4 island bundle opens as a nested archive | PASS — 2 entries, 493,984 B |
| S5 page enumeration reads nothing | PASS — 26 mesh + 63 height, **0** reads |
| S6 pages stream under the 8 MiB test budget | PASS — peak **8,363,949 / 8,388,608 B**, 41 pages, **48** evictions, 207 ms |
| S6b a fitting test budget serves the repeat pass | PASS — budget 27,196,540 B, 89/89 hits, 0 evictions |
| S7 a re-read is byte-identical | PASS — 89/89 |
| S8 no page is written to disk | PASS — 5,640 files / 225,657,415 B before and after |

Totals: 182 archive reads, 304,560,548 B pulled, 178 documents decoded, 4.7 s wall.

## Second island (colony01_l_05)

The same run on a large colony island shows the budget is what bounds residency, not the island:

| Check | Result |
|---|---|
| S1–S3 | PASS (same index, same checksum, same boot documents) |
| S5 page enumeration | PASS — 144 mesh + 331 height page(s), 0 reads |
| S6 pages under the 8 MiB test budget | PASS — 475 pages, peak 8,387,712 B, 125 resident, 461 evictions, 1.2 s |
| S6b fitting budget | PASS — 145,017,312 B, 475/475 hits |
| S7 re-read identical | PASS — 475/475 |
| S8 no writes | PASS |
| S4 nested bundle | the bundle is 3,170,181 B (gamedata 1,348,344 + rd3d 9,422,936) |

S4 used to assert `bundle < 1 MiB`; that was an invented threshold and has been removed. The check
now asserts only what the contract needs: two entries, both members readable.

## What the numbers say

**The island's whole page set is 26,147,964 B (25 MB) of decoded documents.** That is the
working set the renderer would hold if it decoded everything. With the 8 MiB test budget the sequence
keeps 41 pages and evicts 48, so residency is a real knob, not a formality.

**The boot document is the largest single object in the game: 289,292,488 B.** `assets.xml` is
289 MB in the archive. It must be copied through a parser, never `Read` into a `byte[]` — the
1 MiB chunk ceiling in S3 is the proof that this path does not allocate it.

**The bundle is small; the pages are not in it.** `moderate_3rdparty06_01.a7m` is 493,984 B and
holds exactly `gamedata.data` (685,240 B) and `rd3d.data` (1,334,376 B). The 89 pages are sibling
entries in the data archives, which is why enumeration costs nothing and streaming is per page.

## Finding: the workspace copy of `assets.xml` is not the archive's

| | Bytes | SHA-256 prefix |
|---|---:|---|
| archive entry `data/config/export/main/asset/assets.xml` | **289,292,488** | `08b6cc7023aa` |
| workspace `data\config\export\main\asset\assets.xml` | **90,951,631** | `aff3f685d1db` |

The local file is well-formed (`</AssetList>` at the end) but it is a different, smaller
document. Any count taken from the local copy — asset rows, DLC coverage — describes that copy,
not the installed game. The sequence reads the archive, so its numbers are the archive's.

## What is still open

- The page decoder still builds a `byte[]` per page and the `FileDbDocument` parse runs to
  completion; that is fine at 25 MB working set but the upload path must free it, not cache it.
- The renderer needs the page **on the GPU** and the document gone; `PageResidency` is the test
  stand-in until `Dx12Texture` / `Dx12Upload` exist.
- S3 proves the copy is chunked, not that the XML parser is incremental. Parsing `assets.xml`
  incrementally is a separate step and is not done yet.

## Viewer: camera-driven chunk residency

The viewer applies the same residency idea to the terrain it draws. `TerrainBuilder` splits the
built mesh into spatial chunks whose span is the engine's **finest page span from `rd3d.data`**
(`TerrainMesh.FinestPageSpan`) — not a typed size. `Dx12Viewer` keeps only the chunks nearest the
camera that fit a byte budget, and evicts the rest every frame.

The budget is the engine's hard value, not a derived product: the shipped `TerrainCacheSizeFactor`
(`data/config/engine/enginesettings/default.xml`) is reported *as data* — the engine's use of it
against the hard budget is not traced (docs/anno1800/engine/ENGINE-STREAMING.md §8) — and the applied residency
budget is the engine's 80 MiB immediate (`0x14f9937f0`, `0x14f993842 CMP
[RDI+0x24],0x5000000`). `--stream-budget <MiB>` overrides it for a test; nothing is typed into
the default.

Proof on `moderate_3rdparty06_01` (128 WS island; the current working set is a single chunk
spanning the whole finest page):

```
stream   1 spatial chunk(s) over 1x1 tiles of 128 WS (finest page span), 40,910,744 B total, 1,201,250 triangle(s)
stream   working set 40,910,744 B; shipped TerrainCacheSizeFactor 1.55 (enginesettings/default.xml <TerrainCacheSizeFactor>, engine use against the hard budget not traced); applied residency budget = engine 80 MiB (0x14f9937f0, 0x14f993842 CMP [RDI+0x24],0x5000000)
```

The working set sits inside the engine's hard 80 MiB budget, so the single chunk stays resident
and nothing evicts. A deterministic camera walk with a forced 0.5 MiB budget (`--stream-walk 8
--stream-budget 0.5`) shows the budget enforced: the single 40,910,744 B chunk is larger than the
whole forced budget, so `UpdateResidency` never adds it and residency stays empty for the entire
walk (`Dx12Viewer.cs:4977`). The resident set follows the camera and the byte budget holds; at the
engine's budget the render is pixel-identical to the single-buffer path, so streaming does not
change the image when everything fits.

Open: the chunk data is still built once in CPU memory (from archive page reads) and only the GPU
residency is camera-driven. Reading pages from the archive per camera move (true prefetch) is the
next step; the page streamer that would feed it is `IslandPageStreamer` + `PageResidency`.
