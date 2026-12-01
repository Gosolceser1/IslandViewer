# Anno 1800 underwater builder: when the engine runs it

Anno 1800 only (Anno1800.exe, Binary Ninja view_3 + Ghidra `field-writers`), decoded 2026-11-30 by Claude.
Consumer: `vsWaterFFT` samples `cUnderwaterHeightMap` (water_ocean.fx:115-126), the builder's destination.

## Object (PROVEN)

- Manager factory `0x141d1d0b0` (ids 0..0x26) falls through to the pass factory `0x141c3dd70`; case 33 builds the
  underwater builder: vtable `0x145206678` at +0, vtable `0x1451fa278` at +8.
- `0x1451fa278` slot 1 = `0x141def130`: the effect-loaded callback (looks up `cUnderwaterTexDst`, `cUnderwaterTexSrc`,
  ... in `underwater_builder.fx`). Not a dispatch.
- `0x145206678`: `0x141ec1df0`, `0x141da71d0`, `0x141ec1e50`, `0x141ec1e70`, `0x141e9e380` (ready test: effect +0x151 and
  +0x18 set), `0x141ec1e80` (debug view: draws the target at (10,10) 384x384 when obj+0x1E0 bit 0 is set).

## Enable gate (PROVEN)

`0x141da71d0`: `((~G[+0x308]) >> 13) & (G[+0x304] >> 13) & 1` with `G = [0x1462d7748]`.
`G+0x304` is written only by `0x141e965f0` and `0x141e65f90` (field-writers scan, 3 stores), both copying
`session+0x3F88` when the active session `G+0x4D60` is switched. So the builder runs only when the active session's
render-feature mask has bit 13 set and `G+0x308` does not mask it.

## Open

- Who writes `session+0x3F88` (a `this`-relative store in the session object; not reachable by the global scan) and
  which session data sets bit 13: NOT traced. Until it is, `cUnderwaterHeightMap` stays the labelled neutral.
- `G+0x308` writers: none found by the scan (0 stores via the global).
