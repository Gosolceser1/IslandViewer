"""Second pass over the mined element index: rendering clues, without the 'Text' false positives.

Reads the JSON produced by mine_render_xml.py (so no 276 MB rescan) and groups names that can only
describe how something is drawn: texture/shader/material/light/LOD/... . Text-ish names are excluded
explicitly, because `tex` is a substring of `Text` and polluted the first pass.
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

GROUPS = {
    "texture files": ("filename", "filepath", "texture", "diffuse", "normal", "spec",
                      "gloss", "height", "emissive", "metallic", "rough"),
    "material / shading": ("material", "shader", "shading", "pbr", "parallax", "aniso",
                           "repetition", "tiling", "blend", "alpha", "mask"),
    "geometry": ("mesh", "model", "lod", "vertex", "geometry", "rdm", "part"),
    "light / atmosphere": ("light", "shadow", "ambient", "fog", "scatter", "sky", "cloud",
                           "sun", "exposure", "gamma", "tone", "bloom", "lut"),
    "terrain / water": ("terrain", "water", "decal", "ground", "tint"),
}

EXCLUDE = ("text", "loca", "audio", "title", "label", "tooltip", "hint", "fluff")


def main(argv: list[str]) -> int:
    if len(argv) < 2:
        print(__doc__)
        return 2
    data = json.loads(Path(argv[1]).read_text(encoding="utf-8"))
    all_names = data["all"]

    def excluded(name: str) -> bool:
        low = name.lower()
        return any(x in low for x in EXCLUDE)

    for group, keys in GROUPS.items():
        rows = [
            (name, info["count"])
            for name, info in all_names.items()
            if not excluded(name) and any(k in name.lower() for k in keys)
        ]
        rows.sort(key=lambda r: -r[1])
        print(f"\n================ {group}  ({len(rows)} names)")
        for name, count in rows[:45]:
            print(f"  {count:>9,}  {name}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv))
