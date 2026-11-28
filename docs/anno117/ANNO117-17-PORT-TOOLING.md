# Porting an island between Anno 1800 and Anno 117 — tooling

Game: 117        Topic: port
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -
Question: **can the project's own writer decode and re-encode both games' island documents
losslessly?** If not, a port is not even mechanically possible. Measured 2026-11-07 with the Release
`RdaConsole` (which links the depended-on `FileDbReader` / `AnnoMods.BBDom`; neither was modified).

## Result: both games, byte-identical

`RdaConsole filedb-roundtrip <game> <path>` decodes to XML, re-encodes, and compares the bytes.

| game | document | size | XML | result |
|---|---|---:|---:|---|
| 1800 | `moderate_l_01.a7minfo` | 3,171 B | 12,661 chars | **byte-identical**, 0 structural changes |
| 1800 | `moderate_l_01.a7m` → `rd3d.data` | 11,038,181 B | 23,523,277 chars | **byte-identical** |
| 1800 | `meshes/0/0x0.tmc` | 21,622 B | 168,053 chars | **byte-identical** |
| 117 | `celtic_island_3rdparty_pirate_01.a7minfo` | 1,504 B | 1,965 chars | **byte-identical** |
| 117 | `celtic_island_3rdparty_pirate_01.a7m` → `rd3d.data` | 5,398,440 B | 11,401,628 chars | **byte-identical** |
| 117 | `meshes/0/1x3.tmc` | 65,736 B | 175,205 chars | **byte-identical** |
| 117 | `normalmaps/0/9x17.ctt` | 22,855 B → 375,136 B after CTT | 1,142,090 chars | decodes; the CTT container is unwrapped before the FileDB decode |

Commands:

```
RdaConsole filedb-roundtrip "<1800>" "data/sessions/islands/pool/moderate/moderate_l_01/moderate_l_01.a7m"
RdaConsole filedb-roundtrip "<117>"  "data/base/provinces/celtic/islands/3rdparty/celtic_island_3rdparty_pirate_01/celtic_island_3rdparty_pirate_01.a7m"
RdaConsole filedb "<117>" ".../normalmaps/0/9x17.ctt"
```

## What this proves

- The FileDB layer is **format-complete for both games**: same framing, same dictionary binding, and
  the writer preserves every element it read — including the fields only one game has (117's
  `MaterialSetFileName`, `MaxMeshLevel`, `CoarseDisplacementMap`; 1800's `TintMapWidth`,
  `TintMapHeight`, `TintsMap`, `SlushMap`). A converter can therefore emit either schema without
  losing bytes it does not understand.
- A **document transform is mechanically possible**: nothing in the container or the writer blocks it.

## What this does not prove

- That the **target engine accepts** the result. A byte-identical re-encode of a 117 island is still a
  117 island; whether 1800 loads it depends on the schema mapping
  ([14-PORT-SCHEMA.md](ANNO117-14-PORT-SCHEMA.md)) and on the assets it references
  ([15-PORT-ASSETS.md](ANNO117-15-PORT-ASSETS.md)).
- That the **content** exists in the target game. Byte equality says nothing about whether
  `data/base/graphics/props/x.cfg` has an 1800 counterpart.
- That the **engine's own validation** passes — `MapSize` vs `GridWidth × UnitScale`, the mesh-level
  ladder, tint pages, and the registration that makes an island visible
  ([16-PORT-ENGINE.md](ANNO117-16-PORT-ENGINE.md)).

## Consequence for a converter

The tooling is the easy half. A converter would be: decode (done) → rewrite the schema to the target
([14](ANNO117-14-PORT-SCHEMA.md)) → rewrite or drop every asset reference that has no counterpart
([15](ANNO117-15-PORT-ASSETS.md)) → emit into a mod with the target's registration
([16](ANNO117-16-PORT-ENGINE.md)). Steps 2–4 are where a port succeeds or fails; step 1 is solved.
