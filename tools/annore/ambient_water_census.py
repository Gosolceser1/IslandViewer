#!/usr/bin/env python
"""Census of the <Water> block across the shipped ambient documents.

The viewer's water values come from an ambient document: the island's `GlobalAmbientName`
selects `data/config/engine/ambientsettings/local/<name>.xml`, and that document carries the
`<Water>` block.  Anno 1800 ambient documents are **PseudoXML**: every close tag is `</>`.
This tool parses that shape and reports, over a whole extracted population:

  - how many documents carry <Water> (and which do not),
  - which fields the block holds, how many documents each appears in, and its value range,
  - which of those fields `AmbientWater.Parse` (src/IslandEditor.Sequence/AmbientWater.cs)
    actually reads — so a shipped field that the loader ignores is visible, not silent.

Usage
    python ambient_water_census.py <dir-with-ambient-xml> [--fields]

Extract the population first (any dump of the archive works); this repo's way:
    dotnet run tools/annore/dump.cs -- "<game>" "data/config/engine/ambientsettings/" <dir>

Measured 2026-11-24 on the shipped 116 documents: 89 local, all with <Water>; 27 global, none.
The 89 carry 11 fields in common (all parsed) and one screenshot document carries an older
19-field schema (not parsed) — see docs/anno1800/engine/WATER-AMBIENT-CENSUS-2026-11-24.md.
"""
import collections
import os
import statistics
import sys

# The element names AmbientWater.Parse reads.  Keep in sync with that file.
PARSED = """WaterColorDeep WaterColorShallow ViewDepth Absorption WaveSize WaveAmplitude
WaveChoppiness WindDamping WindStrength WaveSeed LightDepth CausticsIntensity WindDirection
CoastalWaveFetch CoastalWaveWindSpeed CoastalWaveChoppiness CoastalWaveDirectionality
CoastalWaveOceanDepth OffshoreWaveFetch OffshoreWaveWindSpeed OffshoreWaveChoppiness
OffshoreWaveDirectionality OffshoreWaveOceanDepth OffshoreDistance OffshoreTransitionDist
AbsorptionShallow ScatterColor ScatterStrength ShallowWaterDepth AbsorptionSmoothness
SpraySizeFactor WaveScatterScale0 WaveScatterScale1 AmbientLightFactorOcean""".split()


def parse_pseudo(text):
    """PseudoXML -> node tree. Close tags are `</>`; text belongs to the enclosing node."""
    root = {"tag": "#root", "children": []}
    stack = [root]
    pos = 0
    while True:
        lt = text.find("<", pos)
        if lt < 0:
            break
        gt = text.find(">", lt)
        if gt < 0:
            break
        body = text[lt + 1:gt]
        raw = text[pos:lt].strip()
        if raw:
            stack[-1]["text"] = stack[-1].get("text", "") + raw
        if body == "/":
            if len(stack) > 1:
                node = stack.pop()
                stack[-1]["children"].append(node)
        else:
            stack.append({"tag": body, "children": []})
        pos = gt + 1
    return root


def find(node, tag):
    if node.get("tag") == tag:
        return node
    for child in node.get("children", []):
        hit = find(child, tag)
        if hit is not None:
            return hit
    return None


def main(argv):
    if len(argv) < 2:
        print(__doc__)
        return 2
    root = argv[1]
    show_fields = "--fields" in argv

    scalar = collections.defaultdict(list)
    vector = collections.defaultdict(list)
    files_with = collections.Counter()
    docs = sorted(f for f in os.listdir(root) if f.lower().endswith(".xml"))
    with_water = []
    without = []

    for name in docs:
        text = open(os.path.join(root, name), encoding="utf-8", errors="replace").read()
        water = find(parse_pseudo(text), "Water")
        if water is None:
            without.append(name)
            continue
        with_water.append(name)
        seen = set()
        for child in water["children"]:
            tag = child["tag"]
            if child["children"]:
                comp = {c["tag"]: c.get("text", "") for c in child["children"]}
                try:
                    vector[tag].append(tuple(float(comp.get(k, "0")) for k in ("x", "y", "z")))
                except ValueError:
                    pass
            else:
                try:
                    scalar[tag].append(float(child.get("text", "")))
                except ValueError:
                    pass
            seen.add(tag)
        for tag in seen:
            files_with[tag] += 1

    print(f"documents {len(docs)}   with <Water> {len(with_water)}   without {len(without)}")
    print(f"fields in <Water>: {len(files_with)}\n")
    print(f"{'field':30} {'docs':>5} {'parsed':>7}  range")
    for tag, n in files_with.most_common():
        if tag in scalar and scalar[tag]:
            v = sorted(scalar[tag])
            rng = f"{v[0]:.6g} .. {v[-1]:.6g}  (median {statistics.median(v):.6g})"
        elif tag in vector and vector[tag]:
            comps = list(zip(*vector[tag]))
            rng = f"x {min(comps[0]):.4g}..{max(comps[0]):.4g}  y {min(comps[1]):.4g}..{max(comps[1]):.4g}"
        else:
            rng = ""
        print(f"{tag:30} {n:5d} {'yes' if tag in PARSED else 'NO':>7}  {rng}")

    missing = [f for f in PARSED if f not in files_with]
    extra = [t for t in files_with if t not in PARSED]
    print(f"\nAmbientWater reads {len(PARSED)} names; present here: "
          f"{len([f for f in PARSED if f in files_with])}")
    print(f"  parsed but absent here: {', '.join(missing) or '(none)'}")
    print(f"  shipped but NOT parsed: {', '.join(extra) or '(none)'}")
    if show_fields:
        for tag in extra:
            print(f"\n{tag}:")
            print("  docs:", ", ".join(n for n in with_water if tag in open(os.path.join(root, n), encoding='utf-8', errors='replace').read()) or "-")
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv))
