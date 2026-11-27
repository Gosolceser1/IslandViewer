# Implicit island loads — the exe's naming conventions (2026-11-24)

Game: 1800        Topic: readers
Status: current
Last verified: 2026-11-24

Answer to the loader work item "implicit loads": the engine opens some island files by **naming
convention**, never by a path stored in the data. Each template below is a literal in
`Anno1800.exe`, cited by VA, with the function that builds the path and the shipped shape it
produces. All templates are **UTF-16**; an ASCII scan finds none of them (this is why earlier
`.tmc`/`_gamedata` searches came back empty).

## Proven templates

| template | VA (`.xtext`) | used by | shipped shape (measured with `SequenceCore --find`) |
|---|---|---|---|
| `/_gamedata/` | `0x145150e20` | `FUN_141177b00` (LEA at `0x141177b54`), `FUN_141dd96a0` (`0x141dd9705`) | `<island folder>/_gamedata/<island name>/…` |
| `/gamemapimage.png` | `0x145150df8` | `FUN_141177b00` (LEA at `0x141177bfa`) | `<island folder>/_gamedata/<island name>/gamemapimage.png` |
| `/meshes/` | `0x145201d60` | `FUN_141ddcd00` (`0x141ddcd73`), `FUN_141ddc8f0` (`0x141ddcf86`) | `<island folder>/_gamedata/<island name>/meshes/<level>/…` |
| `%ls%d/%d%s%d.tmc` | `0x145201d38` | `FUN_141ddc8f0` (`0x141ddc98b`), `FUN_141dde0f0`, `FUN_141dde370` | `…/meshes/<level>/<x>x<y>.tmc` |
| `.a7m` / `.a7minfo` | `0x145150d18` / `0x145150d28` | `FUN_1411710e0` (`0x141171137`/`0x141171169`), `FUN_141188cf0` | `<island>.a7m` → `<island>.a7minfo` (the info member) |

Measured examples (all shipped):

```
data/sessions/islands/pool/moderate/moderate_l_01/_gamedata/moderate_l_01/gamemapimage.png
data/sessions/islands/pool/moderate/moderate_l_01/_gamedata/moderate_l_01/meshes/0/0x0.tmc
data/sessions/islands/pool/moderate/moderate_l_01/_gamedata/moderate_l_01/meshes/0/1x0.tmc
data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/_gamedata/moderate_3rdparty06_01/gamemapimage.png
```

## The `_gamedata` builder, decompiled

`FUN_141177b00` (VA `0x141177b00`, 0x1a3 bytes) — decompiled from a source build of the same
`Anno1800.exe`:

```c
FUN_1400883d0(tmp, *(param_1 + 0x40), param_3, param_4, 0);   // base path from the island object
FUN_140088a30(tmp, part, 0);                                   // island name part
FUN_140088700(tmp, part2, 0);                                  // second part
FUN_140051850(buf, &UNK_145150e20);                            // "/_gamedata/" literal
...
FUN_14004e610(out, base, len, param_4, 8);                     // concatenate base + "/_gamedata/"
FUN_14004e7f0(param_2, out);                                   // result -> out
FUN_14004e610(param_2, &UNK_145150df8, 0x11, param_4, 0x10);   // append "/gamemapimage.png" (0x11 = 17 chars)
```

So the gamemap image is `<island folder>/_gamedata/<island name>/gamemapimage.png`; the island name
is taken from the island object (`+0x40` chain), not typed. `0x11` is the length of
`/gamemapimage.png` — the same length-prefix convention as the PHX strings.

## `.tmc` mesh pages

`%ls%d/%d%s%d.tmc` is a wide format string: `%ls` = the directory ending in `/meshes/`, `%d` = mesh
level (the `0` in `meshes/0/`), then `%d%s%d` = `<x>` `x` `<y>`. The separator `%s` is filled with
`x` at runtime; the shipped files all match `<level>/<x>x<y>.tmc`, e.g. `meshes/0/1x0.tmc`.

**Correction (Claude, instructions).** `FUN_141ddc8f0`, listed above as a `.tmc` path user, actually
runs when an island is **destroyed** and releases pages. The page requester is `FUN_141dde030`. The
`/meshes/` template row above still holds (the string is referenced from both sides), but a loader
must follow the requester, not the releaser.

**Whole-level load rule (Claude, verified on the instructions).** At `0x141ddcdf7`–`0x141ddce27` the
level is loaded **whole** when `(int)(NodeSize · 2^L · UnitScale + 0.5) ≥ 128` (`CMP EAX,0x80`), or
when it is the last level; otherwise its pages are streamed and which ones load depends on the
camera. The `0.5` constant is `0x3F000000`. Measured on the population: on `moderate_l_01` levels
7/8/9 load whole and 0–6 stream; 136/136 islands resolved 302 whole-level pages and recorded 948
streamed levels.

The same function family is already recorded in
`docs/anno1800/readers/ANNO1800-ENGINE-FILE-LOADERS-2026-11-24.md` (`.tmc` path builders
`0x141ddc8f0`, `0x141dde030`, `0x141dde330`); this note adds the exact UTF-16 VAs, the `/meshes/`
segment, and the requester/releaser correction.

## Not found

- **`mapimage.png` and `activemapimage.png` have no literal in the exe.** Only `/gamemapimage.png`
  exists (one occurrence, one reference). The files ship next to `gamemapimage.png` under the same
  `_gamedata/<island name>/` folder, so they are almost certainly derived from that path (drop
  `game`, add `active`) or built by a different subsystem. **NOT FOUND in the paths examined**; do
  not encode a rule for them until the derivation is proven. The loader can still find them when the
  data names them, but must not invent the name.

## What the loader can now do

- For each island, the terrain mesh pages are at
  `<island folder>/_gamedata/<island>/meshes/<level>/<x>x<y>.tmc` — enumerated from the archive, no
  reference in the data is required.
- The gamemap image is `<island folder>/_gamedata/<island>/gamemapimage.png`.
- The `.a7minfo` companion is the `.a7m` name with `.a7minfo` substituted.
- `mapimage` / `activemapimage`: leave to explicit references until the derivation is proven.
