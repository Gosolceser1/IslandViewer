"""Mine the shipped source XML for rendering-related element names.

assets.xml is 276 MB, so the files are streamed and only tag names are kept. Two outputs:

  * every distinct element name with its occurrence count and the files that declare it,
  * the subset whose name looks rendering-related (material / texture / shader / light / ...).

Usage:
    python mine_render_xml.py "<source_xml dir>" [--json out.json]
"""
from __future__ import annotations

import json
import re
import sys
from collections import Counter, defaultdict
from pathlib import Path

FILES = [
    "assets.xml",
    "datasets.xml",
    "properties.xml",
    "properties-toolone.xml",
    "templates.xml",
    "texts_english.xml",
]

TAG = re.compile(rb"<([A-Za-z_][A-Za-z0-9_.:-]*)")

# Names that can only be about how something is drawn.
KEYWORDS = (
    "material", "texture", "tex", "shader", "effect", "diffuse", "normal", "spec",
    "gloss", "rough", "metal", "emissive", "light", "shadow", "ambient", "decal",
    "render", "pass", "lod", "mesh", "model", "spline", "particle", "terrain",
    "water", "cloud", "sky", "fog", "scatter", "tint", "mask", "alpha", "blend",
    "parallax", "displace", "anim", "uv", "tiling", "repetition", "aniso",
)


def scan(path: Path, counts: Counter, where: dict[str, set[str]]) -> None:
    with path.open("rb") as fh:
        tail = b""
        while True:
            chunk = fh.read(8 * 1024 * 1024)
            if not chunk:
                break
            buf = tail + chunk
            for m in TAG.finditer(buf):
                name = m.group(1).decode("ascii", "ignore")
                counts[name] += 1
                where.setdefault(name, set()).add(path.name)
            tail = buf[-256:]


def main(argv: list[str]) -> int:
    if len(argv) < 2:
        print(__doc__)
        return 2
    root = Path(argv[1])
    counts: Counter = Counter()
    where: dict[str, set[str]] = defaultdict(set)
    for name in FILES:
        path = root / name
        if not path.exists():
            print(f"  missing: {path}")
            continue
        scan(path, counts, where)
        print(f"  scanned {name:<24} distinct so far {len(counts):,}")

    print(f"\n== distinct element names: {len(counts):,}")
    interesting = {
        n: {"count": c, "files": sorted(where[n])}
        for n, c in counts.items()
        if any(k in n.lower() for k in KEYWORDS)
    }
    print(f"== rendering-related names: {len(interesting):,}\n")
    for name, info in sorted(interesting.items(), key=lambda kv: -kv[1]["count"]):
        print(f"  {info['count']:>9,}  {name:<40} {','.join(info['files'])}")

    if "--json" in argv:
        out = Path(argv[argv.index("--json") + 1])
        out.write_text(
            json.dumps(
                {
                    "all": {n: {"count": c, "files": sorted(where[n])} for n, c in counts.items()},
                    "rendering": interesting,
                },
                indent=1,
            ),
            encoding="utf-8",
        )
        print(f"\njson -> {out}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv))
