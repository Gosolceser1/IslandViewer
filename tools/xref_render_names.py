"""Cross-reference rendering-related XML element names against an Anno executable.

A name present in the executable is one the engine reads by that exact spelling, so it can be taken
to Ghidra and xref'd. A name absent from a 411 MB image is data-only (schema, UI, localization) and
must not be treated as an engine switch.

Usage:
    python xref_render_names.py <render_xml.json> <exe>
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

EXCLUDE = ("text", "loca", "audio", "title", "label", "tooltip", "hint", "fluff")


def main(argv: list[str]) -> int:
    if len(argv) < 3:
        print(__doc__)
        return 2
    data = json.loads(Path(argv[1]).read_text(encoding="utf-8"))
    names = list(data["all"].keys())
    exe = Path(argv[2]).read_bytes()

    present, absent = [], []
    for name in names:
        low = name.lower()
        if any(x in low for x in EXCLUDE):
            continue
        if exe.find(name.encode()) >= 0 or exe.find(name.encode("utf-16-le")) >= 0:
            present.append(name)
        else:
            absent.append(name)

    total = len(present) + len(absent)
    print(f"non-text element names: {total:,}")
    print(f"  present in the exe: {len(present):,}  ({100.0*len(present)/max(1,total):.1f}%)")
    print(f"  absent:             {len(absent):,}")

    print("\n== absent names, alphabetical (data-only or spelled differently)")
    for name in sorted(absent):
        print(f"  {name}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv))
