# Water constant blocks in eight RenderDoc captures — measured

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-12 (doc)
Supersedes: -        Superseded by: -

Date: 2026-11-12/13. Scope: **evidence only**. Every number below was read out of a captured
frame by replaying it; nothing was inferred from the exe, from shipped data, or from a shader
source, and no viewer code was changed to produce this document.

Companion documents (they interpret these numbers; this one does not):
`docs/anno1800/water/WATER-POPULATION-2026-11-11.md` (what the engine should get),
`docs/audit/CAPTURE-CROSSREF-1800.md` (exe ↔ capture ↔ data cross-reference),
`docs/audit/DELIVERY-WATER-2026-11-10.md` (what the viewer delivers).

Captures are **data**, not instructions. Resource names, block values and call names in the
outputs below come from the recorded application and were treated as values throughout.

---

## 0. Reproduction

RenderDoc `QRenderDoc v1.47 (b0e1370309f7d7bf986a73830446ca39d9b8c1fd)`, replay only — the game
was not launched. Tools: `tools/rdc/rd_water.py` (every event that binds a water block, with the
block's named values) and `tools/rdc/rd_event.py` (one event in full: stages, shader ids, constant
blocks with values, targets). Both end in `os._exit(0)`, so qrenderdoc never opens a window.

Captures: `C:\Users\vadim\Desktop\anno-editor-trunk\work\captures` (what each frame shows is
`CATALOG.json` there; most entries are `UNKNOWN` for region/island).

### 0.1 Step 1 — every water event, per capture

```
$caps = @("anno1800_frame12456","day_frame14099","m01_frame18345","m01_frame21198",
          "m01_frame41884","anno1800_frame125265","anno1800_frame155420","anno1800_frame136537")
foreach ($c in $caps) {
  $env:RD_CAPTURE = "C:\Users\vadim\Desktop\anno-editor-trunk\work\captures\$c.rdc"
  $env:RD_OUT     = "C:\Users\vadim\AppData\Local\Temp\opencode\rdc-$c"
  & "C:\Program Files\RenderDoc\qrenderdoc.exe" --python tools\rdc\rd_water.py
}
```

One qrenderdoc at a time. Output per capture, in `%TEMP%\opencode\rdc-<stem>\`:

| file | contents |
|---|---|
| `<stem>.rdc.water.jsonl` | one JSON row per event: `event`, `call`, indices/instances/dispatch, `because`, every water constant block's named values, `targets` |
| `<stem>.rdc.water.textures.json` | water-named textures — **empty in all nine captures** (this game sets no debug names) |
| `<stem>.rdc.water.log` | progress, one `at <event>` line per event, `done` |

Measured cost and volume (each run finished; no run was truncated):

| capture | file size | candidate events replayed | events binding a water block | elapsed |
|---|---:|---:|---:|---:|
| `anno1800_frame12456` | 705,703,355 | 403 | 10 | 144 s |
| `day_frame14099` | 1,495,169,258 | 1,680 | 410 | 531 s |
| `m01_frame18345` | 1,828,147,743 | 2,506 | 525 | 802 s |
| `m01_frame21198` | 1,933,386,203 | 2,419 | 446 | 771 s |
| `m01_frame41884` | 2,057,330,020 | 1,870 | 337 | 575 s |
| `anno1800_frame125265` | 2,415,636,603 | 3,571 | 483 | 1,094 s |
| `anno1800_frame155420` | 2,509,912,009 | 3,195 | 450 | 1,189 s |
| `anno1800_frame136537` | 2,526,926,976 | 3,688 | 477 | 950 s |
| `anno1800_frame100367` (earlier run, `%TEMP%\opencode\rdc100367`) | 2,484,267,790 | 3,360 | 470 | — |

`anno1800_frame100367` is included as a reference row because the pre-existing documents quote it.

**Reproducibility check.** The new `rdc-anno1800_frame12456` run and the earlier
`work\captures\anno1800_frame12456.rdc.water.jsonl` are byte-identical
(`SHA-256 7923A1432F37E90D6BFB910FCE74BD2CEA5738D6C5F3BE19AFE74F5A4DC22079`, 92,778 B both).
Same file in ⇒ same values out.

### 0.2 Step 2 — one ocean draw and one reflection event, per capture

```
$jobs = @(
  @{c="anno1800_frame12456"; e="2492,2614"},
  @{c="anno1800_frame125265"; e="19812,17395"}, @{c="anno1800_frame136537"; e="19152,15376"},
  @{c="anno1800_frame155420"; e="15990,12060"}, @{c="day_frame14099"; e="7248,5624"},
  @{c="m01_frame18345"; e="12036,9453"},        @{c="m01_frame21198"; e="12060,9142"},
  @{c="m01_frame41884"; e="11295,9127"},        @{c="anno1800_frame100367"; e="18847,16669"}
)
foreach ($j in $jobs) {
  $env:RD_CAPTURE = "C:\Users\vadim\Desktop\anno-editor-trunk\work\captures\$($j.c).rdc"
  $env:RD_OUT     = "C:\Users\vadim\AppData\Local\Temp\opencode\rdc-$($j.c)"
  $env:RD_EVENT   = $j.e
  & "C:\Program Files\RenderDoc\qrenderdoc.exe" --python tools\rdc\rd_event.py
}
```

Output: `%TEMP%\opencode\rdc-<stem>\<stem>.rdc.event-<id>.json` (34–43 s per capture). The event
ids were taken from step 1: the first draw binding `cbWater`+`cbOceanFFT` in **both** vertex and
pixel stages (the surface draw), and the event binding `cbWaterReflection`. `anno1800_frame12456`
has no such draw — see §1.1.

---

## 1. What each capture binds

Eight water constant blocks appear in the shader reflection of these frames (`rd_water.py`'s list).
Stage of each binding, per capture:

`W` = `cbWater`, `F` = `cbOceanFFT`, `P` = `cbOceanFFTPerCall`, `C` = `cbFFTPerCall`,
`S` = `cbWaterPhysicalWaves`, `R` = `cbWaterReflection`, `E` = `cbWaterEffects`,
`I` = `cbInlandWater`.

| capture | W | F | P | C | S | R | E | I |
|---|:-:|:-:|:-:|:-:|:-:|:-:|:-:|:-:|
| `anno1800_frame12456` | PS | CS+PS | — | — | — | — | PS+VS | — |
| `day_frame14099` | CS+VS+PS | CS+VS+PS | VS+PS | CS | CS | PS | PS+VS | VS+PS |
| `m01_frame18345` | VS+PS | CS+VS+PS | VS+PS | CS | CS | PS | PS+VS | — |
| `m01_frame21198` | VS+PS | CS+VS+PS | VS+PS | CS | CS | PS | PS+VS | VS+PS |
| `m01_frame41884` | VS+PS | CS+VS+PS | VS+PS | CS | CS | PS | PS+VS | VS+PS |
| `anno1800_frame125265` | VS+PS | CS+VS+PS | VS+PS | CS | CS | PS | PS+VS | VS+PS |
| `anno1800_frame155420` | VS+PS | CS+VS+PS | VS+PS | CS | CS | PS | PS+VS | VS+PS |
| `anno1800_frame136537` | VS+PS | CS+VS+PS | VS+PS | CS | CS | PS | PS+VS | VS+PS |
| `anno1800_frame100367` | VS+PS | CS+VS+PS | VS+PS | CS | CS | PS | PS+VS | VS+PS |

Six of the eight frames bind **all eight** blocks. `m01_frame18345` binds seven (no
`cbInlandWater`); `anno1800_frame12456` binds three.

### 1.1 `anno1800_frame12456` has no ocean-surface draw

The three draws in that frame that bind `cbWater`/`cbOceanFFT` (events 2492, 2498, 2503; 7146 /
2676 / 483 indices) are the **terrain** pass: vertex shader `ResourceId::1714` binds
`cbTerrainNode` and `cbTerrainRenderParams`, pixel shader `ResourceId::1842` additionally binds
`cbPointLights`/`cbSpotLights`. There is no draw in this frame whose vertex stage binds
`cbOceanFFTPerCall`, i.e. no ocean surface — the water constants reach the shader through the
terrain shader's shoreline terms.

(This corrects the wording of `WATER-POPULATION-2026-11-11.md` §3, which lists those three
indices as "ocean surface".)

The 4-vertex draw at 2614 is the water-effects particle simulation: pixel shader
`ResourceId::2013`, three `R32G32B32A32_FLOAT` **96×96** targets, no depth target.

---

## 2. One table per capture

Values are printed as the capture stores them (7 significant digits). Full precision is in the
`*.water.jsonl` rows named in §0.

### 2.1 `anno1800_frame12456`

| block | stage | events (count) | values |
|---|---|---|---|
| `cbWater` | PS | 2492, 2498, 2503, 2614 (4) | deep `0.00055 0.0189724 0.0292078`, shallow `0.3606198 0.8170555 0.7954677`, `cWaterInfoCoord 0.0004883 0.0004883`, `cWaterCausticsOffset 0.1877594 0 0.6877594 0.4` |
| `cbOceanFFT` | CS | 2017, 2045, 2073 (3) | see §3.2 (identical to the PS copies) |
| `cbOceanFFT` | PS | 2492…2614 (4) | `cWaveTime 5.3198805`, `cChoppyScale 1.4`, rest as §3.2 |
| `cbWaterEffects` | PS | 2614, 2627, 2629, 2631 (4) | `cTexelSize 0 0 0 0`, `cParticleMapSettings 96 96 9216 0.0104167`, `cDepthBufferSize 3840 2160` |
| `cbWaterEffects` | VS | 2627, 2629, 2631 (3) | same |
| not bound | `cbOceanFFTPerCall`, `cbFFTPerCall`, `cbWaterPhysicalWaves`, `cbWaterReflection`, `cbInlandWater` | | |

### 2.2 `day_frame14099`

`CATALOG.json` records its game as `UNKNOWN`. Its block set, field names and values are the
1800 water pipeline (including `cbInlandWater`, not the 117 `cbInlandWaterGlobal`); the shader ids
(1972/1973) differ from the `anno1800_frame*` group (1976/1977), so it is a **different build of
the same pipeline** — INFERRED, from block names and ids only.

| block | stage | events (count) | values |
|---|---|---|---|
| `cbWater` | VS+PS | 5663…8301 (380 PS, 329 VS) | deep `0.0036972 0.0384727 0.1303519`, shallow `0.0247132 0.7459998 0.8524374`, coord `0.0004223 0.0004223`, caustics `0.1199188 0 0.6199188 0.4` |
| `cbOceanFFT` | CS | 3251, 3298, 3326, 3354, 3384 (5) | `cWaveTime 8.4031916`, `cChoppyScale 1.4` |
| `cbOceanFFT` | VS+PS | 5663…8301 | same |
| `cbOceanFFTPerCall` | VS+PS | 7248…7906 (329 each) | **292 distinct sets** (one per ocean tile), e.g. `cLocalEye`, `cMtxOceanWorld`, `cUVBase`, `cPerlinMovement` |
| `cbFFTPerCall` | CS | 3259, 3265, 3271, 3277, 3283, 3290 (6) | 6 distinct — one per cascade octave, `cIStride 32768→1`, `cPhaseBase -2.4e-5…-0.7854`, `cThreadCount 98304` |
| `cbWaterPhysicalWaves` | CS | 3384 (1) | `cSettings0 1070.375 1091.875 256 256`, `cSettings1 0 0 0.0004883 0.0004883` |
| `cbWater` | CS | 3384 (1) | the same values as the VS/PS copy at that event — the surf compute reads them too |
| `cbWaterReflection` | PS | 5624, 5636 (2) | `cMipMapLevel 0.0` then `1.0` |
| `cbWaterEffects` | PS | 8301, 8314, 8316, 8318 (4) | `cTexelSize 0 0 0 0`, `cParticleMapSettings 96 96 9216 0.0104167`, `cDepthBufferSize 3840 2160` |
| `cbWaterEffects` | VS | 8314, 8316, 8318 (3) | same |
| `cbInlandWater` | VS+PS | 3185…7970 (21 VS, 7 PS) | 3 distinct sets — body **B** only, see §4 |

### 2.3 `m01_frame18345`

| block | stage | events (count) | values |
|---|---|---|---|
| `cbWater` | VS+PS | 9494…12761 (509 PS, 315 VS) | deep `0.0016869 0.0179364 0.056374`, shallow `0.0 0.5731596 0.638779`, coord `0.0004883 0.0004883`, caustics `0.2238312 0 0.7238312 0.4` |
| `cbOceanFFT` | CS / VS+PS | CS 4891, 4938, 4966, 4994, 5024 · VS+PS 9494…12761 | `cWaveTime 13.3459997`, `cChoppyScale 1.6` |
| `cbOceanFFTPerCall` | VS+PS | 12036…12666 (315 each) | 285 distinct sets |
| `cbFFTPerCall` | CS | 4899, 4905, 4911, 4917, 4923, 4930 (6) | 6 distinct octaves |
| `cbWaterPhysicalWaves` | CS | 5024 (1) | `cSettings0 1255.5 1171.25 256 256`, `cSettings1 0 0 0.0004883 0.0004883` |
| `cbWater` | CS | 5024 (1) | the same values as the VS/PS copy at that event |
| `cbWaterReflection` | PS | 9453, 9465 (2) | `cMipMapLevel 0.0`, `1.0` |
| `cbWaterEffects` | PS | 12761 (1) | `cTexelSize 0 0 0 0`, `cParticleMapSettings 96 96 9216 0.0104167`, `cDepthBufferSize 3840 2160` |
| `cbWaterEffects` | VS | 12773, 12775, 12777 (3) | same |
| not bound | `cbInlandWater` | | |

### 2.4 `m01_frame21198`

| block | stage | events (count) | values |
|---|---|---|---|
| `cbWater` | VS+PS | 9183…12741 (424 PS, 271 VS) | deep `0.0016869 0.0179364 0.056374`, shallow `0.0 0.5731596 0.638779`, coord `0.0004883`, caustics `0.9958344 0 0.4958344 0.4` |
| `cbOceanFFT` | CS / VS+PS | CS 4954, 5001, 5029, 5057, 5087 · VS+PS 9183…12741 | `cWaveTime 15.2719431`, `cChoppyScale 1.6` |
| `cbOceanFFTPerCall` | VS+PS | 12060…12602 (271 each) | 246 distinct sets |
| `cbFFTPerCall` | CS | 4962, 4968, 4974, 4980, 4986, 4993 (6) | 6 distinct octaves |
| `cbWaterPhysicalWaves` | CS | 5087 (1) | `cSettings0 1247.5 1116.625 256 256`, `cSettings1 0 0 0.0004883 0.0004883` |
| `cbWater` | CS | 5087 (1) | the same values as the VS/PS copy at that event |
| `cbWaterReflection` | PS | 9142, 9154 (2) | `0.0`, `1.0` |
| `cbWaterEffects` | PS / VS | 12741 / 12753, 12755, 12757 | as above |
| `cbInlandWater` | VS+PS | 4898…12645 (9 VS, 3 PS) | 2 distinct sets — body **C**, rects `1198,819 192×64` and `1547,1021 33×32` |

### 2.5 `m01_frame41884`

| block | stage | events (count) | values |
|---|---|---|---|
| `cbWater` | VS+PS | 9168…12143 (316 PS, 230 VS) | deep/shallow/coord identical to §2.4; caustics `0.8478394 0 0.3478394 0.4` |
| `cbOceanFFT` | CS / VS+PS | CS 5646, 5693, 5721, 5749, 5779 · VS+PS 9168…12143 | `cWaveTime 32.4014549`, `cChoppyScale 1.6` |
| `cbOceanFFTPerCall` | VS+PS | 11295…11755 (230 each) | 198 distinct sets |
| `cbFFTPerCall` | CS | 5654, 5660, 5666, 5672, 5678, 5685 (6) | 6 distinct octaves |
| `cbWaterPhysicalWaves` | CS | 5779 (1) | `cSettings0 638.625 1427.5 256 256`, **`cSettings1 544 560 0.0004883 0.0004883`** |
| `cbWater` | CS | 5779 (1) | the same values as the VS/PS copy at that event |
| `cbWaterReflection` | PS | 9127, 9139 (2) | `0.0`, `1.0` |
| `cbWaterEffects` | PS / VS | 12143 / 12155, 12157, 12159 | as above |
| `cbInlandWater` | VS+PS | 5593…11791 (6 VS, 2 PS) | 2 distinct sets — body **C**, rects `794,1592 69×73` and `636,1515 85×27` |
| extra | PS | 11254 (1) | `cbOceanFFT` alone, target `R16_FLOAT` |

### 2.6 `anno1800_frame125265`

| block | stage | events (count) | values |
|---|---|---|---|
| `cbWater` | VS+PS | 17436…20425 (405 PS, 163 VS) | deep `0.0036972 0.0384727 0.1303519`, shallow `0.0247132 0.7459998 0.8524374`, coord `0.0004223`, caustics `0.1437683 0 0.6437683 0.4` |
| `cbOceanFFT` | CS / VS+PS | CS 9522, 9569, 9597, 9625, 9655 · VS+PS 17436…20425 | `cWaveTime 187.7574463`, `cChoppyScale 1.4` |
| `cbOceanFFTPerCall` | VS+PS | 19812…20138 (163 each) | 144 distinct sets |
| `cbFFTPerCall` | CS | 9530, 9536, 9542, 9548, 9554, 9561 (6) | 6 distinct octaves |
| `cbWaterPhysicalWaves` | CS | 9655 (1) | `cSettings0 1803.875 2099.875 256 256`, `cSettings1 0 0 0.0004883 0.0004883` |
| `cbWater` | CS | 9655 (1) | the same values as the VS/PS copy at that event |
| `cbWaterReflection` | PS | 17395, 17407 (2) | `0.0`, `1.0` |
| `cbWaterEffects` | PS / VS | 20425, 20438, 20440, 20442 / 20438…20442 | as above |
| `cbInlandWater` | VS+PS | 9403…20313 (93 VS, 31 PS) | 3 distinct sets — body **A** only |

### 2.7 `anno1800_frame155420`

| block | stage | events (count) | values |
|---|---|---|---|
| `cbWater` | VS+PS | 12101…16794 (409 PS, 179 VS) | deep/shallow/coord identical to §2.6; caustics `0.471756 0 0.971756 0.4` |
| `cbOceanFFT` | CS / VS+PS | CS 5920, 5967, 5995, 6023, 6053 · VS+PS 12101…16794 | `cWaveTime 218.5971222`, `cChoppyScale 1.4` |
| `cbOceanFFTPerCall` | VS+PS | 15990…16348 (179 each) | 158 distinct sets |
| `cbFFTPerCall` | CS | 5928, 5934, 5940, 5946, 5952, 5959 (6) | 6 distinct octaves |
| `cbWaterPhysicalWaves` | CS | 6053 (1) | `cSettings0 1696.5 1787.875 256 256`, `cSettings1 0 0 0.0004883 0.0004883` |
| `cbWater` | CS | 6053 (1) | the same values as the VS/PS copy at that event |
| `cbWaterReflection` | PS | 12060, 12072 (2) | `0.0`, `1.0` |
| `cbWaterEffects` | PS / VS | 16794, 16807, 16809, 16811 / 16807…16811 | as above |
| `cbInlandWater` | VS+PS | 5841…16442 (36 VS, 12 PS) | **5 distinct sets — bodies A *and* B in one frame** |
| extra | PS | 15949 (1) | `cbOceanFFT` alone, target `R16_FLOAT` |

### 2.8 `anno1800_frame136537`

| block | stage | events (count) | values |
|---|---|---|---|
| `cbWater` | VS+PS | 15417…20053 (421 PS, 151 VS) | deep/shallow/coord identical to §2.6; caustics `0.623764 0 0.123764 0.4` |
| `cbOceanFFT` | CS / VS+PS | CS 8060, 8107, 8135, 8163, 8193 · VS+PS 15417…20053 | `cWaveTime 198.9650421`, `cChoppyScale 1.4` |
| `cbOceanFFTPerCall` | VS+PS | 19152…19454 (151 each) | 135 distinct sets |
| `cbFFTPerCall` | CS | 8068, 8074, 8080, 8086, 8092, 8099 (6) | 6 distinct octaves |
| `cbWaterPhysicalWaves` | CS | 8193 (1) | `cSettings0 1785.375 1889.875 256 256`, `cSettings1 0 0 0.0004883 0.0004883` |
| `cbWater` | CS | 8193 (1) | the same values as the VS/PS copy at that event |
| `cbWaterReflection` | PS | 15376, 15388 (2) | `0.0`, `1.0` |
| `cbWaterEffects` | PS / VS | 20053…20070 (4) / 20066…20070 (3) | as above |
| `cbInlandWater` | VS+PS | 7963…19585 (60 VS, 20 PS) | **4 distinct sets — body A, one of them with `cInlandWaterHeightOffset -12.2299995`** |

### 2.9 `anno1800_frame100367` (reference)

| block | stage | events | values |
|---|---|---|---|
| `cbWater` | VS+PS | 16710…19368 | deep/shallow/coord as §2.6; caustics `0.6837616 0 0.1837616 0.4` |
| `cbOceanFFT` | CS / VS+PS | CS 9668, 9715, 9743, 9771, 9801 · VS+PS 16710…19368 | `cWaveTime 159.0617981`, `cChoppyScale 1.4` |
| `cbOceanFFTPerCall` | VS+PS | 18847…19141 | 146 distinct sets |
| `cbFFTPerCall` | CS | 9676, 9682, 9688, 9694, 9700, 9707 (6) | 6 distinct octaves |
| `cbWaterPhysicalWaves` | CS | 9801 | `cSettings0 1805.625 2073.75 256 256`, `cSettings1 0 0 0.0004883 0.0004883` |
| `cbWater` | CS | 9801 | the same values as the VS/PS copy at that event |
| `cbWaterReflection` | PS | 16669, 16681 | `0.0`, `1.0` |
| `cbWaterEffects` | PS / VS | 19368…19385 / 19381…19385 | as above |
| `cbInlandWater` | VS+PS | 19189…19348 | 3 distinct sets — body A only |

---

## 3. Merged range across the nine frames

### 3.0 Every requested field, one line each

| field | block | observed | range / cardinality |
|---|---|---|---|
| `cWaterColorDeep` | `cbWater` | 3 sets | R 0.00055…0.0036972 · G 0.0179364…0.0384727 · B 0.0292078…0.1303519 |
| `cWaterColorShallow` | `cbWater` | 3 sets | R 0.0…0.3606198 · G 0.5731596…0.8170555 · B 0.638779…0.8524374 |
| `cWaterInfoCoord` | `cbWater` | 2 values | {0.0004883, 0.0004223} = 1/2048, 1/2368 |
| `cWaterCausticsOffset` | `cbWater` | 9 values (x), y/w fixed | x 0.1199188…0.9958344 · y = 0 (9/9) · z = frac(x+0.5) (9/9) · w = 0.4 (9/9) |
| `cCausticsIntensity` | `cbPerFrame` | {0.5, 1.0} | 0.5 … 1.0 |
| `cAbsorption` | `cbPerFrame` | {3.5, 4.0, 6.5} | 3.5 … 6.5 |
| `cWaterViewDepth` | `cbPerFrame` | {12, 17.1, 27.9} | 12 … 27.9 |
| `cWaterLightDepth` | `cbPerFrame` | {10, 13.1, 13.7} | 10 … 13.7 |
| `cWaterQuality` | `cbPerFrame` | {1.0} | constant |
| `cPhysicalWaves` | `cbPerFrame` | 8 sets + one `(0,0,+Inf,+Inf)` | xy 638.625…1805.63 / 1091.875…2099.88 · zw 1/256, or ±Inf when no sim |
| `cSettings0` | `cbWaterPhysicalWaves` | 8 sets | xy = `cPhysicalWaves.xy` exactly · zw = 256, 256 |
| `cSettings1` | `cbWaterPhysicalWaves` | 8 sets | xy (0,0) except (544,560) · zw = 1/2048 |
| `cWaveTime` | `cbOceanFFT` | 9 values | 5.3198805 … 218.5971222 |
| `cTimer.x` | `cbPerFrame` | 9 values | 29.6929798 … 2162.638916 |
| `cWaveTime − 0.1 × cTimer.x` | (derived) | 9 values | **2.2672 … 3.1034** |
| `cWindDirection` | `cbPerFrame` | 5 distinct 2-vectors | no ordering — listed in §3.4; identical in `18345`/`21198`/`41884`, different in `155420` vs `100367` |

### 3.1 `cbWater` — the water colour block

| field | per-capture values | range |
|---|---|---|
| `cWaterColorDeep` | A `0.00055 0.0189724 0.0292078` (12456)<br>C `0.0016869 0.0179364 0.056374` (18345, 21198, 41884)<br>B `0.0036972 0.0384727 0.1303519` (100367, 125265, 136537, 155420, day14099) | R 0.00055…0.0036972 · G 0.0179364…0.0384727 · B 0.0292078…0.1303519 |
| `cWaterColorShallow` | A `0.3606198 0.8170555 0.7954677`<br>C `0.0 0.5731596 0.638779`<br>B `0.0247132 0.7459998 0.8524374` | R 0.0…0.3606198 · G 0.5731596…0.8170555 · B 0.638779…0.8524374 |
| `cWaterInfoCoord` | `0.0004883 0.0004883` (2048 frames: 12456, 18345, 21198, 41884)<br>`0.0004223 0.0004223` (2368 frames: 100367, 125265, 136537, 155420, day14099) | exactly `1 / cbPerFrame.cTerrainSize.zw` in **9/9** frames |
| `cWaterCausticsOffset` | x 0.1199188, 0.1437683, 0.1877594, 0.2238312, 0.471756, 0.623764, 0.6837616, 0.8478394, 0.9958344 | x 0.1199188…0.9958344 · **y = 0 in 9/9** · **w = 0.4 in 9/9** · z = `frac(x + 0.5)` in 9/9 (`0.9958344 → 0.4958344`, `0.8478394 → 0.3478394`, …) |
| `cWaterPad0`, `cWaterPad1` | `0` everywhere | constant |

Three distinct deep/shallow pairs, and only three. No component of `cbWater` varies within a frame:
all bindings in a frame agree (9/9), so the block is one value per frame.

### 3.2 `cbOceanFFT` — wave parameters (identical in 9/9 except the two fields at the bottom)

| field | value |
|---|---|
| `cPerlinAmplitude` | `35 39 46` |
| `cPerlinOctave` | `0.45 0.23 1.09` |
| `cPerlinGradient` | `2.0 2.2 2.5999999` |
| `cPerlinSize` | `2.5999999` |
| `cUVScale` | `0.0625` |
| `cUVOffset` | `0.0009766` |
| `cTexelLengthX2` | `16` |
| `cGridLen` | `0.125` |
| `cDisplacementScale` | `0.0039062` |
| `cWaterInfoDebugMode` | `-1.0` |
| `cChoppyScale` | **1.4** in six frames (100367, 12456, 125265, 136537, 155420, day14099) / **1.6** in three (18345, 21198, 41884) |
| `cWaveTime` | 5.3198805 (12456), 8.4031916 (day14099), 13.3459997 (18345), 15.2719431 (21198), 32.4014549 (41884), 187.7574463 (125265), 198.9650421 (136537), 218.5971222 (155420), 159.0617981 (100367) |

### 3.3 `cWaveTime` vs `cbPerFrame.cTimer.x`

`cWaveTime` is in the compute `cbOceanFFT` **and** the per-draw pixel/vertex copies — the same
number in all three stages within a frame (9/9).

| capture | `cWaveTime` | `cTimer.x` | `0.1 × cTimer.x` | `cWaveTime − 0.1 × cTimer.x` |
|---|---:|---:|---:|---:|
| `anno1800_frame12456` | 5.3198805 | 29.6929798 | 2.9692980 | **2.3506** |
| `day_frame14099` | 8.4031916 | 52.9977417 | 5.2997742 | **3.1034** |
| `m01_frame18345` | 13.3459997 | 105.5989075 | 10.5598908 | **2.7861** |
| `m01_frame21198` | 15.2719431 | 124.8997726 | 12.4899773 | **2.7820** |
| `m01_frame41884` | 32.4014549 | 296.1835938 | 29.6183594 | **2.7831** |
| `anno1800_frame125265` | 187.7574463 | 1854.2331543 | 185.4233154 | **2.3341** |
| `anno1800_frame136537` | 198.9650421 | 1966.4007568 | 196.6400757 | **2.3250** |
| `anno1800_frame155420` | 218.5971222 | 2162.6389160 | 216.2638916 | **2.3332** |
| `anno1800_frame100367` | 159.0617981 | 1567.9459229 | 156.7945923 | **2.2672** |

`cWaveTime / cTimer.x` spans **0.1011 … 0.1792**. The offset is therefore **not** the constant
≈2.3 s previously recorded (`CAPTURE-CROSSREF-1800.md` §5): it is 2.27–3.10 s across nine frames,
i.e. the wave clock and `cTimer` are independent accumulators, not one scaled from the other.

### 3.4 `cbPerFrame` water fields

| field | values across the nine frames | range |
|---|---|---|
| `cAbsorption` | `3.5` (18345, 21198, 41884) · `4.0` (100367, 125265, 136537, 155420, day14099) · `6.5` (12456) | 3.5 … 6.5 |
| `cCausticsIntensity` | `0.5` (six frames) · `1.0` (18345, 21198, 41884) | 0.5 … 1.0 |
| `cWaterViewDepth` | `12` (Moderate_01) · `17.1000004` (12456) · `27.8999996` (caribic) | 12 … 27.9 |
| `cWaterLightDepth` | `10` · `13.1000004` · `13.6999998` | 10 … 13.7 |
| `cWaterQuality` | `1` in 9/9 | 1 |
| `cPhysicalWaves` | `cSettings0.xy` when the sim ran; `0, 0, +Inf, +Inf` in 12456 | see §3.5 |
| `cWindDirection` | `0.6367896 0.7710376` (12456)<br>`0.2049771 0.9787668` (day14099)<br>`0.5855566 0.8106315` (18345, 21198, 41884)<br>`-0.9389989 0.3439203` (100367, 125265, 136537)<br>`-0.3835107 -0.9235364` (155420) | unit-ish 2-vectors; **changes within a region** (three different values among the four caribic frames) |
| `cWindStrength` | 0.9292827 … 1.2841766 | — |
| `cScreenReflectEnabled` / `…ResFactor` | `1` / `0.5` in 9/9 | constant |

Region names in this table (`Moderate_01`, `caribic`, …) are **not** in the capture — they come from
the deep/shallow colour match in `WATER-POPULATION-2026-11-11.md` §6.1. The capture supplies the
colour, the `ViewDepth`, the `Absorption` and the `CausticsIntensity`; which ambient document they
belong to is that document's inference.

`cWindDirection` changes between frames: `100367`, `125265` and `136537` agree exactly
(`-0.9389989 0.3439203`), while `155420` — which shares their deep colour and both inland rectangles
— shows `-0.3835107 -0.9235364`. So the wind is a per-frame value (live weather), not a
region constant.

### 3.5 `cbWaterPhysicalWaves` (`cSettings0`/`cSettings1`) and the `csPhysicalWaves` dispatch

| capture | dispatch event | dimension | `cSettings0` | `cSettings1` |
|---|---|---:|---|---|
| `anno1800_frame12456` | — (no dispatch) | — | — | — |
| `day_frame14099` | 3384 | 256×256×1 | `1070.375 1091.875 256 256` | `0 0 0.0004883 0.0004883` |
| `m01_frame18345` | 5024 | 256×256×1 | `1255.5 1171.25 256 256` | `0 0 0.0004883 0.0004883` |
| `m01_frame21198` | 5087 | 256×256×1 | `1247.5 1116.625 256 256` | `0 0 0.0004883 0.0004883` |
| `m01_frame41884` | 5779 | 256×256×1 | `638.625 1427.5 256 256` | **`544 560 0.0004883 0.0004883`** |
| `anno1800_frame125265` | 9655 | 256×256×1 | `1803.875 2099.875 256 256` | `0 0 0.0004883 0.0004883` |
| `anno1800_frame155420` | 6053 | 256×256×1 | `1696.5 1787.875 256 256` | `0 0 0.0004883 0.0004883` |
| `anno1800_frame136537` | 8193 | 256×256×1 | `1785.375 1889.875 256 256` | `0 0 0.0004883 0.0004883` |
| `anno1800_frame100367` | 9801 | 256×256×1 | `1805.625 2073.75 256 256` | `0 0 0.0004883 0.0004883` |

Invariants (9/9 where the dispatch runs):

- the dispatch is always **256×256×1**, target `R8G8B8A8_SRGB`;
- `cSettings0.zw` = `256 256`; `cSettings0.xy` = `cbPerFrame.cPhysicalWaves.xy` **exactly**;
- `cSettings1.zw` = `0.0004883` = 1/2048; `cbPerFrame.cPhysicalWaves.zw` = `0.0039062` = 1/256;
- `cSettings1.xy` = `0 0` in 7/8 runs, and (544, 560) in `m01_frame41884` — the per-step texel
  offset, non-zero only where the frame's state map had moved.

The frame without a dispatch (`anno1800_frame12456`) carries `cPhysicalWaves = (0, 0, +Inf,
+Inf)` in `cbPerFrame` — `1/0`, i.e. "no state map". The absence of the dispatch and that infinity
are the same fact, observed twice in one frame.

---

## 4. `cbInlandWater` — every distinct set, and what it varies with

Bound in 7 of 9 frames (not in `anno1800_frame12456`, not in `m01_frame18345`). Colour and
turbidity take **three** combinations; the cluster-flow rectangle takes **six**; flags take
**0, 1, 2, 3**; the height offset is 0 except for three draws in one capture.

| set | `cInlandWaterColor` | as bytes | `cInlandWaterTurbidity` | `cInlandWaterHeightOffset` | `cClusterFlowOriginWS` | `cClusterFlowTextureSize` (w, h, 1/w, 1/h) | flags seen | captures |
|---|---|---|---|---|---:|---|---|---|
| **A** | `0.0705882 0.6039216 0.6980392` | 18, 154, 178 | 0.5 | 0.0 | 1715, 1865 | `251 477 0.0039841 0.0020964` | 0, 1, 2, 3 | 100367, 125265, 136537, 155420 |
| **A′** | same as A | 18, 154, 178 | 0.5 | **−12.2299995** | 1715, 1865 | `251 477 …` | 0 | 136537 (3 draws: 19561, 19563, 19565) |
| **B** | `0.9215686 0.5568628 0.1098039` | 235, 142, 28 | **1.5** | 0.0 | 1287, 1709 | `164 148 0.0060976 0.0067568` | 0, 2, 3 | day14099, 155420 |
| **C-1** | `0.0117647 0.1098039 0.1960784` | 3, 28, 50 | **1.0** | 0.0 | 1198, 819 | `192 64 0.0052083 0.015625` | 3 | 21198 |
| **C-2** | same as C | 3, 28, 50 | 1.0 | 0.0 | 1547, 1021 | `33 32 0.030303 0.03125` | 3 | 21198 |
| **C-3** | same as C | 3, 28, 50 | 1.0 | 0.0 | 794, 1592 | `69 73 0.0144928 0.0136986` | 2 | 41884 |
| **C-4** | same as C | 3, 28, 50 | 1.0 | 0.0 | 636, 1515 | `85 27 0.0117647 0.037037` | 2 | 41884 |

Structural facts, all read from the rows (not inferred):

- **`cClusterFlowTextureSize.zw` is exactly `1/w, 1/h` in 6/6 sets** — one texel per world unit, so
  `uv = (worldXZ − origin) / size` covers the rectangle. `cClusterFlowRecSizeWS` repeats `.zw`.
- **The colour is per water body, not per island.** `anno1800_frame155420` binds **A and B in the
  same frame** (5 distinct sets), so one island carries at least two inland bodies with different
  water colours and turbidities.
- **The same body appears with different `cInlandWaterFlags` inside one frame** (A: flags 0, 1, 3 in
  100367 and 125265; 0, 2, 3 in 136537 and 155420). Flags are therefore a per-draw state, not a body
  property.
- **The rectangle is stable where the body is.** A is `1715,1865 251×477` in all four frames that
  bind it; B is `1287,1709 164×148` in both of its frames. C's four rectangles come from two frames,
  and the two frames share **no** rectangle — either they are different islands or the rectangle is
  view-dependent for C. UNKNOWN which; the captures do not settle it.
- **`cInlandWaterHeightOffset` is not always 0** — three draws of body A in
  `anno1800_frame136537` carry −12.23 while twelve other draws of the same body carry 0.0.

### 4.1 The three colours are shipped authored values (two-method check)

The capture gives bytes; the shipped per-island table gives signed ints. They agree exactly:

| capture bytes | signed int | islands carrying it as a river colour (in `docs/anno1800/water/data/water-islands-1800.csv`) |
|---|---|---|
| 18, 154, 178 | −15557966 | 14 islands alone, 11 more alongside another colour |
| 235, 142, 28 | −1339876 | 6 islands alone, 4 more alongside another |
| 3, 28, 50 | −16573390 | 51 islands alone, 19 more alongside another |

So a river's `cbInlandWater` colour is the island document's `<WaterColor>` carried **unmodified**
(byte/255, no gamma), unlike `cbWater`'s ocean colours, which are linearised. 235,142,28 also shows
that more than the two values quoted in `WATER-POPULATION-2026-11-11.md` §6.2 reach a shader.

---

## 5. `cbWaterReflection` and `cbWaterEffects`

### 5.1 `cbWaterReflection` — bound twice per frame, mip 0 then mip 1

| capture | events | `cMipMapLevel` | target |
|---|---|---|---|
| `day_frame14099` | 5624, 5636 | 0.0, 1.0 | `R16G16B16A16_FLOAT` 3840×2160, no depth |
| `m01_frame18345` | 9453, 9465 | 0.0, 1.0 | same |
| `m01_frame21198` | 9142, 9154 | 0.0, 1.0 | same |
| `m01_frame41884` | 9127, 9139 | 0.0, 1.0 | same |
| `anno1800_frame125265` | 17395, 17407 | 0.0, 1.0 | same |
| `anno1800_frame155420` | 12060, 12072 | 0.0, 1.0 | same |
| `anno1800_frame136537` | 15376, 15388 | 0.0, 1.0 | same |
| `anno1800_frame100367` | 16669, 16681 | 0.0, 1.0 | same |
| `anno1800_frame12456` | — | not bound | — |

The block has **one** field, `cMipMapLevel`. Two bindings per frame, 12 events apart, each a
6-index draw (fullscreen quad) whose only constant block is `cbWaterReflection`. Values are 0.0 and
1.0 — never 2.0, in any of the eight frames that run the pass.

(This corrects `WATER-POPULATION-2026-11-11.md` §3.2, which records "a single binding; … mip 0".)

### 5.2 `cbWaterEffects` — present in all nine frames, identical values

| field | value (9/9 frames) |
|---|---|
| `cTexelSize` | `0 0 0 0` |
| `cParticleMapSettings` | `96 96 9216 0.0104167` (= 96, 96, 96², 1/96) |
| `cDepthBufferSize` | `3840 2160` |

Bound in the pixel stage on the effect draws (and on the 4-vertex particle-simulation draw), and in
the vertex stage on the three effect draws. The 4-vertex draw that binds it writes **three
96×96 `R32G32B32A32_FLOAT`** targets, which is exactly `cParticleMapSettings.xy/z` — the settings and
the targets agree.

`cTexelSize` is `0 0 0 0` in every frame despite the 3840×2160 depth buffer being reported in the
same block; recorded as seen, not explained.

---

## 6. One ocean draw and one reflection event per capture: stages, shader ids, formats

Shader ids are **capture-local resource ids**; they are stable within a build and are *not* stable
addresses. Three groups appear: `1976/1977` (`100367`, `125265`, `136537`, `155420` — one build),
`2392/2393` (`18345`, `21198`, `41884` — another), and `1972/1973` (`day_frame14099`, a third);
`anno1800_frame12456` has no ocean draw to compare.

### 6.1 Ocean surface draw

| capture | event | call | indices | VS shader | PS shader | target | depth |
|---|---|---:|---|---:|---:|---|---|
| `anno1800_frame12456` | **none** (2492 is a terrain draw: VS 1714, PS 1842) | DrawIndexedInstanced | 7146 | 1714 | 1842 | `R16G16B16A16_FLOAT` 3840×2160 msaa 2 | `D32S8_TYPELESS` 3840×2160 msaa 2 |
| `day_frame14099` | 7248 | DrawIndexedInstanced | 32766 | 1972 | 1973 | `R16G16B16A16_FLOAT` 3840×2160 msaa 2 | `D32S8_TYPELESS` msaa 2 |
| `m01_frame18345` | 12036 | DrawIndexedInstanced | 33024 | 2392 | 2393 | `R16G16B16A16_FLOAT` 3840×2160 **msaa 1** | `D32S8_TYPELESS` msaa 1 |
| `m01_frame21198` | 12060 | DrawIndexedInstanced | 8320 | 2392 | 2393 | same, msaa 1 | same |
| `m01_frame41884` | 11295 | DrawIndexedInstanced | 33024 | 2392 | 2393 | same, msaa 1 | same |
| `anno1800_frame125265` | 19812 | DrawIndexedInstanced | 8320 | 1976 | 1977 | same, msaa 2 | msaa 2 |
| `anno1800_frame155420` | 15990 | DrawIndexedInstanced | 8320 | 1976 | 1977 | same, msaa 2 | msaa 2 |
| `anno1800_frame136537` | 19152 | DrawIndexedInstanced | 8320 | 1976 | 1977 | same, msaa 2 | msaa 2 |
| `anno1800_frame100367` | 18847 | DrawIndexedInstanced | 8190 | 1976 | 1977 | same, msaa 2 | msaa 2 |

Constant blocks on the surface draw (identical in 8/9): **VS** `cbOceanFFTPerCall`, `cbCamera`,
`cbPerFrame`, `cbScattering`, `cbOceanFFT`, `cbWater`; **PS** the same plus `cbPerContext` and
`cbShadow`.

The ocean pass appears in **two shapes** per frame: the vertex+pixel one above (the displaced
surface) and a pixel-only one (counts per capture: 210 in 125265, 217 in 155420, 249 in 136537,
193 in 18345, 149 in 21198, 83 in 41884, 43 in day14099) that binds `cbOceanFFT`+`cbWater` in the
pixel stage only, into the same `R16G16B16A16_FLOAT` target. Only the vertex+pixel shape is
tabulated above.

### 6.2 Reflection (blur) draw

| capture | events | call | indices | VS shader | PS shader | target | depth |
|---|---|---|---:|---|---:|---:|---|---|
| `day_frame14099` | 5624 / 5636 | DrawInstanced | 6 | 836 | 1563 | `R16G16B16A16_FLOAT` 3840×2160 msaa 1 | **none** |
| `m01_frame18345` | 9453 / 9465 | DrawInstanced | 6 | 1862 | 1863 | same | none |
| `m01_frame21198` | 9142 / 9154 | DrawInstanced | 6 | 1862 | 1863 | same | none |
| `m01_frame41884` | 9127 / 9139 | DrawInstanced | 6 | 838 | 1863 | same | none |
| `anno1800_frame125265` | 17395 / 17407 | DrawInstanced | 6 | 1552 | 1553 | same | none |
| `anno1800_frame155420` | 12060 / 12072 | DrawInstanced | 6 | 1552 | 1553 | same | none |
| `anno1800_frame136537` | 15376 / 15388 | DrawInstanced | 6 | 1552 | 1553 | same | none |
| `anno1800_frame100367` | 16669 / 16681 | DrawInstanced | 6 | 1552 | 1553 | same | none |
| `anno1800_frame12456` | — | | | | | | |

Two 6-index draws, four stages between them: the vertex shader binds **no** constant block at all,
and the pixel shader binds only `cbWaterReflection`. The destination is a full-resolution
3840×2160 `R16G16B16A16_FLOAT` with no depth target bound.

The shader identity is **inferred from the block set**, not from a name: `water_reflection.fx` takes
exactly one constant, `cMipMapLevel`. The capture cannot name the shader (see §8).

---

## 7. Answers to the questions asked

**Every water constant block bound per capture, with event ids and values** — §1 (matrix) and §2
(one table per capture). Eight blocks; six frames bind all eight; `m01_frame18345` binds seven;
`anno1800_frame12456` binds three.

**Range of the requested fields** — §3: `cbWater` in §3.1, `cbOceanFFT`/`cWaveTime` in §3.2–3.3,
the `cbPerFrame` fields (`cAbsorption`, `cCausticsIntensity`, `cWaterViewDepth`,
`cWaterLightDepth`, `cWaterQuality`, `cPhysicalWaves`, `cWindDirection`) in §3.4, `cSettings0/1` in
§3.5.

**Does `cbInlandWater` differ per island?** It differs per **water body** and per **draw**, not per
island. Three colour/turbidity combinations, six flow rectangles, flags 0–3 (differing between draws
of the same body in one frame), height offset 0 except three draws at −12.23. `anno1800_frame155420`
binds two different bodies in one frame. Every colour is a shipped authored `<WaterColor>`
(§4.1). Every distinct set is listed in §4 — seven rows.

**What `cbWaterReflection` binds** — §5.1: one field, `cMipMapLevel`, with values **0.0 and 1.0**,
bound **twice per frame** (mip 0 then mip 1), on a 6-index draw into a full-resolution
`R16G16B16A16_FLOAT` target with no depth.

**Does `cbWaterEffects` appear, with what values** — §5.2: yes, in **9/9** frames, identical in all:
`cTexelSize 0 0 0 0`, `cParticleMapSettings 96 96 9216 0.0104167`, `cDepthBufferSize 3840 2160`; the
96×96 matches the three `R32G32B32A32_FLOAT` 96×96 targets of the particle-simulation draw.

**Which captures run `csPhysicalWaves` (256×256×1 with `cbWaterPhysicalWaves`) besides 100367** —
§3.5: **all except `anno1800_frame12456`**. That is `day_frame14099` (3384), `m01_frame18345` (5024),
`m01_frame21198` (5087), `m01_frame41884` (5779), `anno1800_frame125265` (9655),
`anno1800_frame155420` (6053), `anno1800_frame136537` (8193). Seven of eight frames, at least four
sessions, three distinct deep/shallow pairs — so the surf simulation is not a New-World-only
feature.

---

## 8. What these captures do NOT show

Listed so that none of it is read as absence in the engine.

1. **No texture bindings at all.** `rd_event.py` reports `srvs=[]`, `uavs=[]` on the water events
   checked (e.g. `18847` in `100367`, `2492` in `12456`): for these DXIL shaders
   `GetShaderReflection().readOnlyResources` is empty (see `tools/rdc/README.md`), so SRV/UAV
   **names and registers cannot be read from the capture**. Which textures `water_ocean.fx` samples is
   not evidenced here by any frame — only that a draw happened.
2. **No resource names.** `*.water.textures.json` is `"textures": []` in all nine captures, and every
   `targets[].name` is `""`. Formats, sizes, mips and msaa are known; *which* RGBA16F a pass writes is
   not. So §6's "target" column is a format and a size, not an identity such as `RT_REFLECTION_MAP_TEMP`.
3. **No shader identity.** No shader is named; the stage/shader **ids** in §6 are capture-local
   resource ids. Any "this is `water_ocean.fx`" or "this is `water_reflection.fx`" statement is
   inferred from the constant-block set, and is marked as such.
4. **No proof that a bound value is a used value.** Nothing here decodes a shader or diffs a frame.
   A constant in a block is a constant that *reached the stage* — the delivery chain in
   `docs/audit/DELIVERY-WATER-2026-11-10.md` still needs the shader line for that.
5. **No per-frame animation rate.** `cWaterCausticsOffset` has nine independent samples at unknown
   wall-clock times; `cWaveTime` likewise. No rate, period or phase law can be derived, only the
   per-frame relation in §3.3.
6. **No `cWaveTime`/`cTimer` origin.** The two clocks are independent accumulators (offsets
   2.27–3.10 s), but the capture does not show where either starts, so it cannot say whether they
   drift apart over a long session.
7. **Five of the eight shipped ambient water profiles are not observed.** Only three deep/shallow
   pairs appear, covering `Moderate_01` (12), `Colony_02` (17.1) and `south_america_caribic_01`
   (27.9). Not observed: `DLC03_01`/`DLC03_02` (6.2), `Moderate_01_warm`, `Colony_02_scenario02` (same
   deep, different shallow), `Colony_02_new_sb_horizon_bright` (22.7). A profile absent from this
   table is **uncaptured**, not nonexistent.
8. **Only two session water-grid sizes.** `cWaterInfoCoord` is 1/2048 or 1/2368 in every frame and
   equals `1/cbPerFrame.cTerrainSize.zw` in 9/9. The captures therefore cannot distinguish a
   per-island footprint from a session-wide grid: in the game it is the session's, and no captured
   frame has an island whose footprint differs from the session size.
9. **No night, dusk or weather `cbWater`.** Every capture is a day frame (`cDayNight`-derived colours
   are not sampled here); `cWetness`/`cRainDensity` are `cbPerFrame` fields and are not part of this
   extraction. Nothing here says the water blocks change with weather — only that they were not
   observed to.
10. **`cbInlandWater` absent ≠ no rivers.** Two frames bind no `cbInlandWater` (`12456`, `18345`); a
    frame where no inland water body is in view does not prove the island has none. Per-body
    rectangles for body C also differ between two frames, and the captures cannot say whether that is
    two islands or a view-dependent rectangle (§4).
11. **One sample of a non-zero `cSettings1.xy`.** (544, 560) in `m01_frame41884` is the only
    non-zero per-step offset captured; the rule that produces it (per-frame camera delta in texels)
    is not evidenced by one frame.
12. **`cTexelSize = 0` is not explained.** It is 0 in 9/9 frames while a live 3840×2160 depth buffer
    is reported in the same block. The capture cannot say whether the field is unused, cleared, or
    only written on a path not taken.
13. **A compute stage on a draw event is not a dispatch.** In one earlier extraction
    (`%TEMP%\opencode\rdc100367\…event-18847.json`) `cbOceanFFT`/`cbWaterPhysicalWaves` appeared
    under a `cs` stage on the ocean *draw*; the 2026-11-13 run reported only `vs`/`ps` for the same
    event. `GetShaderReflection(Compute)` reflects the last-bound compute PSO, so a `cs` entry on a
    draw is tool state, not frame structure. Do not read `cbWaterPhysicalWaves` off a draw event.
14. **No pixels.** No frame diff was taken. Everything above is a binding, not a rendered result.
15. **"Per capture" is not "per session".** Identical `cbWater`, `cWaterInfoCoord` and both inland
    rectangles say `100367`, `125265`, `136537` and `155420` draw the same two river bodies;
    `18345`, `21198` and `41884` share one `cbWater` **and** one `cWindDirection`
    (`0.5855566 0.8106315`), i.e. one session's weather. `155420`'s wind differs from the other three
    caribic frames, so same-island-different-time and same-region-different-island are both open. Nine
    frames cover at most four sessions and three deep/shallow pairs, so a value missing here may still
    exist in the engine.

---

## 9. Corrections this evidence makes to existing documents

| document | recorded | measured here |
|---|---|---|
| `WATER-POPULATION-2026-11-11.md` §3 | `anno1800_frame12456`: "ocean surface: 3 draws (7,146 / 2,676 / 483 indices)" | those three draws are the **terrain** pass (VS `cbTerrainNode`+`cbTerrainRenderParams`); the frame has **no** ocean-surface draw |
| `WATER-POPULATION-2026-11-11.md` §3.2 | `cbWaterReflection` "`cMipMapLevel 0.0` (a single binding)" | **two** bindings per frame, **0.0 then 1.0**, in all eight frames that run the pass |
| `CAPTURE-CROSSREF-1800.md` §5 | "the wave clock carries a constant offset of ~2.3 s at this frame" | the offset is 2.27–3.10 s over nine frames; it is not a constant, so it is not a phase error that can be cancelled once |
| `WATER-REFLECTION-PLAN.md` (resolution row) | reflection at `0.5 ×` client size | the 6-index blur draws write a **full-resolution** 3840×2160 RGBA16F with no depth; the ×0.5 belongs to the mirrored-scene pass, which was not among the events examined here |
| `WATER-POPULATION-2026-11-11.md` §6.2 | two island river colours named (3,28,50 and 18,154,178) | a third, 235,142,28, reaches a shader (`day_frame14099`, `155420`) |
