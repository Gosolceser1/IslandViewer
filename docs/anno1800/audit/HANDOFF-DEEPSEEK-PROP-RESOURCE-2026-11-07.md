# Anno 1800 — brief for deepseek: name the document behind NF-PROP-RESOURCE (2026-11-07)

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

## The error

Every viewer run of `moderate_3rdparty06_01` prints one ERROR:

```
NOT FOUND  prop resource data/graphics/props/earth/flowers_earth/maps/flower_earth_diff.psd is named by the
island's shipped documents and is not present in this data source
```

The baseline `docs/anno1800/audit/OMISSION-BASELINE-2026-11-07.json` has `NF-PROP-RESOURCE` on **255 of 301** islands.

## What is already proven

- The file is absent from the game: `SequenceCore --find "<Anno 1800>" flower_earth` returns nothing, and
  `--find … props/earth/` returns no path at all — there is no `data/graphics/props/earth/` folder in the
  `maindata\file.db` index, neither the `.psd` name nor the `<stem>_0.dds` the viewer would load.
- So the message is a true data fact (the game ships a reference to a file it does not contain), not a reader bug.

## The gap (your file)

`src/IslandEditor.Viewer/PropModels.cs:857-864` prints the path from `scene.PropUnresolved` but not **which
shipped document names it**. A reader of the log cannot tell whether it comes from a `.prp` in the PropGrid,
a `.cfg` placement, a material set `<ObjectFileName>`, or a `prop_sets.xml` entry, so it cannot be checked.

## Asked

1. Carry the referencing document with each unresolved resource (where `PropUnresolved` is filled), and print
   it: `… named by <document path> (<field>) …`. Keep the code `NF-PROP-RESOURCE` and the per-path dedup.
2. State whether the reference reaches a draw: if the `.prp` that names it is drawn, say what the prop renders
   with instead (the existing neutral rule, labelled), so the effect on the picture is visible.
3. Run it over all 301 islands and report the distinct (resource, document) pairs — expected: one resource,
   a small number of documents.

## Rules

Read only from `<game>\maindata`; no new data source. No invented fallback. Report the count tested and the
report path. Build to a scratch folder, not `bin\Release`.
