# Porting — the render-side rules

Game: 117        Topic: port
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Claude's judgement (2026-11-07), recorded because it decides what a port can even be checked against.
Everything below is his, from the render side; the INFERRED marks are his.

| look rule | belongs to | effect of a cross-region / cross-game port |
|---|---|---|
| **Ambient** — light, sky, fog, colour-grading LUT, water colours | the **session**, not the island (`GlobalAmbientName` on the session template, `docs/anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md` §5) | A moved island takes the lighting of wherever it is placed. An Egyptian island in a moderate session gets moderate light and LUT. It loads; whether it looks right cannot be told from the data. |
| **Material set** — terrain textures | the island (`rd3d Terrain/MaterialSetFileName`) | 117 has no such field. Our loader falls back to the profile default and prints it; what the **engine** does without it is not traced (INFERRED: wrong textures or a load failure). |
| **Material map** — which material ID sits where | the island (`MaterialIDs2` / `MaterialAlphas2`, 5-bit IDs) | IDs index into the material set. With the wrong set every ID points at a different texture: valid data, completely wrong ground. Needs an ID-remapping table between the two games' sets. |
| **Tint** (`TintMapLevels`, tint pages) | the island | 117 does not ship it. Our viewer keeps the neutral tint and prints `NOT FOUND`; the engine's behaviour without it is not traced. |
| **Water** (`WaterInfos` / `WaterFlow`, rivers) | the island | Travels with the island, now readable on all 301 islands. The shading constants come from the session ambient, so the water takes the new region's colour. |
| **Props and vegetation** | the island's placements → each game's `assets.xml` | **The biggest blocker.** 117 GUIDs do not exist in 1800 and vice versa; without a GUID-mapping table every prop is unresolved. |
| **Climate gameplay** (fertilities, heat, arctic needs) | game data | Not a render question; the gameplay docs on the data side cover it. |

## What this means for the verdict

- A port can be **structurally valid** and still **look wrong**, because the lighting and water colour
  come from the session, not the island. Any acceptance test must therefore separate "the data obeys
  the rules" from "the frame looks right".
- Two island-side rules decide whether the ground is even plausible: the **material set** (absent in
  117) and the **material-ID mapping** (must be remapped, not copied). Neither is a field rename.
- The **GUID mapping** is the hard content blocker, ahead of textures: unresolved props are the
  default outcome, not an edge case.

## Practical limits

- Nothing starts until the 300-island gate is done and the four reader steps are in.
- Moving one game's assets into the other is fine for local experiments; **publishing** such a mod
  would redistribute Ubisoft content between games, and stays out of anything public.
