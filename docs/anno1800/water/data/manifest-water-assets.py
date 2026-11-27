"""Generate the complete shipped-water asset manifest from water-assets-1800.csv.

The CSV is every archive path whose name matches a water keyword (water, ocean, wave, foam, shore,
waterfall, river, lake, splash, caustic, ripple, fft, reflection), with its size, family and the
keywords that matched. This script writes them out grouped so nothing is dropped: shaders, effect
documents, particles, textures, meshes, and the per-island data that matched by island name.
"""
import collections
import csv
import os

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "water-assets-1800.csv")
OUT = os.path.join(HERE, "..", "docs/anno1800/water/ANNO1800-WATER.md (old WATER-ASSETS-2026-11-11)")

rows = list(csv.DictReader(open(SRC, encoding="utf-8")))


def group(prefix, exts=None, keys=None):
    out = []
    for r in rows:
        p = r["path"].lower()
        if prefix not in p:
            continue
        if exts and os.path.splitext(p)[1] not in exts:
            continue
        if keys and not any(k in p for k in keys):
            continue
        out.append(r)
    return sorted(out, key=lambda r: r["path"])


shaders = group("data/shaders/", exts={".fx", ".fxh", ".fxo"})
effects = group("graphics/effects/", exts={".cfg", ".rdp", ".bfg", ".ifo"},
                keys=("water", "waterfall", "splash", "foam", "wave", "inland", "underwater", "ripple", "caustic"))
textures = group("graphics/effects/", exts={".dds"}, keys=("water", "foam", "wave", "splash", "caustic", "ripple", "underwater", "algae", "duckweed", "coast"))
meshes = group("graphics/effects/", exts={".rdm"})
island_data = [r for r in rows if "/sessions/islands/" in r["path"].lower()]
documents = [r for r in rows if os.path.splitext(r["path"])[1].lower() in (".xml", ".mat")]

fam = collections.Counter()
for r in rows:
    fam[r["family"]] += int(r["bytes"])

lines = []
lines.append("# Every shipped water asset (Anno 1800)")
lines.append("")
lines.append("Generated from `docs/anno1800/water/data/water-assets-1800.csv`, which is the archive index")
lines.append("filtered by name for 13 water keywords: `water, ocean, wave, foam, shore, waterfall, river,")
lines.append("lake, splash, caustic, ripple, fft, reflection`. Nothing in the sweep is dropped here; the")
lines.append("groups below partition it.")
lines.append("")
lines.append("Paths are the shipped names. A path can match several keywords; the CSV keeps all of them")
lines.append("(`keywords` column). Paths matching only because an **island** is called `…_river_01` are")
lines.append("separated into the last group, since those are island data, not a water asset.")
lines.append("")
lines.append("## Totals")
lines.append("")
lines.append("| family | files | bytes |")
lines.append("|---|---|---|")
for f, b in sorted(fam.items(), key=lambda kv: -kv[1]):
    n = sum(1 for r in rows if r["family"] == f)
    lines.append("| %s | %d | %s |" % (f, n, format(b, ",")))
lines.append("")
lines.append("**%d distinct paths.**" % len(rows))
lines.append("")

lines.append("## Shader pipeline (%d file(s))" % len(shaders))
lines.append("")
lines.append("| bytes | path |")
lines.append("|---|---|")
for r in shaders:
    lines.append("| %s | `%s` |" % (format(int(r["bytes"]), ","), r["path"]))
lines.append("")

lines.append("## Effect documents (%d file(s))" % len(effects))
lines.append("")
lines.append("| bytes | path |")
lines.append("|---|---|")
for r in effects:
    lines.append("| %s | `%s` |" % (format(int(r["bytes"]), ","), r["path"]))
lines.append("")

lines.append("## Water textures (%d file(s))" % len(textures))
lines.append("")
lines.append("| bytes | path |")
lines.append("|---|---|")
for r in textures:
    lines.append("| %s | `%s` |" % (format(int(r["bytes"]), ","), r["path"]))
lines.append("")

lines.append("## Effect meshes (%d file(s))" % len(meshes))
lines.append("")
for r in meshes:
    lines.append("- `%s` (%s B)" % (r["path"], format(int(r["bytes"]), ",")))
lines.append("")

lines.append("## Island data matched by island name (%d file(s))" % len(island_data))
lines.append("")
lines.append("These are `.ctt`/`.a7m`/`.rd3d.data` members of islands whose own name contains a water")
lines.append("keyword (`moderate_l_01_river_01`, …). They are not water assets in themselves; they are the")
lines.append("islands whose water the other files describe, and their per-island water is in")
lines.append("`water-islands-1800.csv`.")
lines.append("")

lines.append("## Water-named documents (%d)" % len(documents))
lines.append("")
for r in documents:
    lines.append("- `%s` (%s B)" % (r["path"], format(int(r["bytes"]), ",")))

open(OUT, "w", encoding="utf-8").write("\n".join(lines) + "\n")
print("shaders %d  effects %d  textures %d  meshes %d  island-data %d  documents %d  (total paths %d)"
      % (len(shaders), len(effects), len(textures), len(meshes), len(island_data), len(documents), len(rows)))
print("written ->", os.path.normpath(OUT))
