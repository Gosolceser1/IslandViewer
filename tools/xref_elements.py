"""Cross-reference shipped config element names against the executable.

Method (the project's own rule: data tells you WHERE, the binary tells you WHAT):
  1. collect every XML element name from the shipped config documents (RDA-extracted copies),
  2. search the executable for each name (ASCII and UTF-16LE),
  3. report which names the binary itself contains, with the file offset of the first occurrence.

A name present in the exe is one the engine reads by that exact spelling, so it can be taken to
Ghidra and xref'd to the reader function. A name absent from the exe is either handled by a
different spelling or is data-only (never parsed by name).

Usage:
    python xref_elements.py "<config dir>" "<exe>" [--json out.json]
"""
from __future__ import annotations

import json
import re
import sys
from pathlib import Path

ELEMENT = re.compile(r"<([A-Za-z_][A-Za-z0-9_]*)[ >/]")


def collect_elements(root: Path) -> dict[str, list[str]]:
    """element name -> list of files that declare it (first 3 kept)."""
    found: dict[str, list[str]] = {}
    for path in root.rglob("*.xml"):
        try:
            text = path.read_text(encoding="utf-8", errors="ignore")
        except OSError:
            continue
        for m in ELEMENT.finditer(text):
            name = m.group(1)
            files = found.setdefault(name, [])
            if len(files) < 3 and path.name not in files:
                files.append(path.name)
    return found


def main(argv: list[str]) -> int:
    if len(argv) < 3:
        print(__doc__)
        return 2
    cfg = Path(argv[1])
    exe = Path(argv[2])
    elements = collect_elements(cfg)
    data = exe.read_bytes()
    print(f"element names in config: {len(elements):,}   exe: {len(data)/1e9:.2f} GB")

    present = {}
    for name in sorted(elements):
        a = data.find(name.encode())
        if a >= 0:
            present[name] = {"ascii_offset": a, "files": elements[name]}
            continue
        w = data.find(name.encode("utf-16-le"))
        if w >= 0:
            present[name] = {"utf16_offset": w, "files": elements[name]}

    print(f"present in the exe: {len(present):,} of {len(elements):,}"
          f"  ({100.0*len(present)/max(1,len(elements)):.1f}%)")
    print("\n== sample of names the exe contains (offset, name, declared in)")
    for name, info in list(present.items())[:25]:
        off = info.get("ascii_offset", info.get("utf16_offset"))
        print(f"  {off:>10,}  {name:<34} {', '.join(info['files'])}")
    missing = [n for n in sorted(elements) if n not in present]
    print(f"\n== {len(missing)} name(s) NOT in the exe; first 20:")
    for name in missing[:20]:
        print(f"  {name:<34} {', '.join(elements[name])}")

    if "--json" in argv:
        out = Path(argv[argv.index("--json") + 1])
        out.write_text(json.dumps({"present": present, "missing": missing}, indent=1), encoding="utf-8")
        print(f"\njson -> {out}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv))
