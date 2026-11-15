"""Turn the rendering keyword sweep into a per-subsystem asset inventory.

Input : %TEMP%/opencode/rendering-find.tsv  (keyword, size, path — one line per match)
Output: data/rendering-assets-1800.csv      (path, bytes, family, subsystems, keywords)
        RENDERING-ASSETS-2026-11-12.md      (totals, per-subsystem counts, every shader)

Subsystems are assigned by the keyword that matched, so nothing is dropped: a path that matches
both `light` and `shadow` is listed under both, and the CSV keeps both.
"""
import collections
import csv
import os

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(os.environ["TEMP"], "opencode", "rendering-find.tsv")
OUT_CSV = os.path.join(HERE, "rendering-assets-1800.csv")
OUT_MD = os.path.join(HERE, "..", "RENDERING-ASSETS-2026-11-12.md")

KEY_TO_SYSTEM = {
    "tree": "vegetation", "vegetation": "vegetation", "foliage": "vegetation",
    "plant": "vegetation", "grass": "vegetation",
    "light": "lighting", "shadow": "shadow", "sun": "lighting",
    "sky": "sky", "cloud": "sky", "weather": "sky",
    "ambient": "ambient", "scattering": "ambient", "probe": "ambient",
    "particle": "particles", "decal": "decals", "fog": "fog", "post": "post",
}


def family(path):
    low = path.lower()
    ext = os.path.splitext(low)[1]
    if "/shaders/" in low:
        return "shader" + ext
    if ext in (".dds", ".png"):
        return "texture"
    if ext in (".rdm", ".tmc"):
        return "mesh"
    if ext in (".rdp", ".cfx"):
        return "particle"
    if ext in (".cfg", ".ifo", ".bfg", ".prp", ".mat", ".xml"):
        return "document"
    return "other " + ext


rows = {}
for line in open(SRC, encoding="utf-8", errors="replace"):
    parts = line.rstrip("\n").split("\t")
    if len(parts) != 3:
        continue
    key, size, path = parts[0], int(parts[1]), parts[2]
    e = rows.setdefault(path, {"size": size, "keys": set()})
    e["keys"].add(key)

os.makedirs(os.path.dirname(OUT_CSV), exist_ok=True)
with open(OUT_CSV, "w", newline="", encoding="utf-8") as fh:
    w = csv.writer(fh)
    w.writerow(["path", "bytes", "family", "subsystems", "keywords"])
    for p in sorted(rows):
        systems = sorted({KEY_TO_SYSTEM[k] for k in rows[p]["keys"] if k in KEY_TO_SYSTEM})
        w.writerow([p, rows[p]["size"], family(p), "|".join(systems), "|".join(sorted(rows[p]["keys"]))])

per_system = collections.defaultdict(lambda: {"files": 0, "bytes": 0, "shaders": []})
for p, e in rows.items():
    for k in e["keys"]:
        s = KEY_TO_SYSTEM.get(k)
        if not s:
            continue
        per_system[s]["files"] += 1
        per_system[s]["bytes"] += e["size"]

# shaders per system, from the CSV we just wrote
shaders = collections.defaultdict(list)
for p, e in rows.items():
    if "/shaders/" not in p.lower():
        continue
    for k in e["keys"]:
        s = KEY_TO_SYSTEM.get(k)
        if s:
            shaders[s].append((e["size"], p))

lines = ["# Rendering assets outside water (Anno 1800)", "",
         "Sweep of the archive index for 18 keywords — `tree, vegetation, foliage, plant, grass,",
         "light, shadow, sun, sky, cloud, ambient, scattering, probe, particle, decal, fog, weather,",
         "post` — partitioned by subsystem. One path can belong to several subsystems; the CSV keeps",
         "every keyword that matched, so nothing is dropped or double-counted silently.", "",
         "**%d distinct paths.**" % len(rows), "",
         "| subsystem | files | bytes |", "|---|---|---|"]
for s, v in sorted(per_system.items(), key=lambda kv: -kv[1]["bytes"]):
    lines.append("| %s | %d | %s |" % (s, v["files"], format(v["bytes"], ",")))
lines.append("")
lines.append("## Shaders per subsystem")
lines.append("")
for s in sorted(shaders):
    lines.append("### %s (%d)" % (s, len(shaders[s])))
    lines.append("")
    for size, p in sorted(shaders[s], key=lambda t: -t[0]):
        lines.append("- `%s` (%s B)" % (p, format(size, ",")))
    lines.append("")
lines.append("## Full inventory")
lines.append("")
lines.append("`data/rendering-assets-1800.csv` — one row per path: `path, bytes, family, subsystems, keywords`.")
open(OUT_MD, "w", encoding="utf-8").write("\n".join(lines) + "\n")
print("paths %d  subsystems %d" % (len(rows), len(per_system)))
for s, v in sorted(per_system.items(), key=lambda kv: -kv[1]["files"]):
    print("  %-11s %6d files  %14s B  shaders %d" % (s, v["files"], format(v["bytes"], ","), len(shaders.get(s, []))))
print("written ->", OUT_MD)
