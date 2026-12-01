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

## Mask source (PROVEN writers, INFERRED conclusion)

`tools/annore/ghidra_scripts/field_stores.py 3f88` (every store to `[reg + 0x3F88]` in the exe): 2 stores.

- `0x1400e4620` (startup): sends game command opcode `0xF` with payload `(0x10C1, -1)` through the command stream at
  `[..+0x70]` (`vfunc+0x30(0xF)`, `vfunc+0x38(4, &0x10C1)`, `vfunc+0x38(4, &-1)`, `vfunc+0x40(1)`); with no stream it
  writes `0x10C1` directly.
- `0x14f8f4e15` (obfuscated region, no .pdata): the command's handler - `session = index < 0 ? [0x1462bc7d0]+0x28 :
  list[index]` (entry type byte `& 0x1F == 8`), then `[session + 0x3F88] = mask`.

`0x10C1` = bits 0, 6, 7, 12; **bit 13 (0x2000) is not set**. No other constant mask was found. So in normal play the
underwater builder is disabled (INFERRED: another sender of opcode 0xF with bit 13, e.g. a debug or editor command, is
not ruled out), and `cUnderwaterHeightMap` is never built by the engine. The viewer's labelled neutral therefore
matches the game's input as far as traced; what an unbuilt engine target holds (cleared value) is NOT traced.

## Open

- Other senders of command opcode 0xF (renderer feature mask): not enumerated.
- `G+0x308` writers: none found via the global scan; run `field_stores.py 308` to check `this`-relative stores.
