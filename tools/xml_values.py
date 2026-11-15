"""Dump the values of selected rendering elements from the shipped source XML.

Streams assets.xml once and records, for each requested element name, the distinct inner texts with
their counts and one asset context. This is where the XML tells us what the engine means by a name:
`<MaterialType>SimplePBR</MaterialType>` is a fact, while the name alone is only a lead.

Usage:
    python xml_values.py "<assets.xml>" Name1 Name2 ...
"""
from __future__ import annotations

import re
import sys
from collections import Counter, defaultdict
from pathlib import Path

CHUNK = 8 * 1024 * 1024


def main(argv: list[str]) -> int:
    if len(argv) < 3:
        print(__doc__)
        return 2
    path = Path(argv[1])
    targets = set(argv[2:])
    # <Name ...>value</Name>  (value may be empty / self-closing)
    patterns = {
        name: re.compile(
            rb"<" + re.escape(name.encode()) + rb"(?:\s[^>]*)?>(.*?)</" + re.escape(name.encode()) + rb">",
            re.S,
        )
        for name in targets
    }
    counts: dict[str, Counter] = {name: Counter() for name in targets}
    ctx: dict[str, list[str]] = defaultdict(list)

    with path.open("rb") as fh:
        tail = b""
        while True:
            chunk = fh.read(CHUNK)
            if not chunk:
                break
            buf = tail + chunk
            for name, rx in patterns.items():
                for m in rx.finditer(buf):
                    value = m.group(1).strip()
                    if len(value) > 120:
                        value = value[:120] + b"..."
                    text = value.decode("utf-8", "replace")
                    counts[name][text] += 1
            tail = buf[-512:]

    for name in argv[2:]:
        counter = counts[name]
        print(f"\n================ {name}  ({sum(counter.values()):,} occurrence(s), {len(counter)} distinct)")
        for value, n in counter.most_common(30):
            shown = value if value else "(empty)"
            print(f"  {n:>7,}  {shown}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv))
