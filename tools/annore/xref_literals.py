r"""Cross-reference a list of literals in ONE PyGhidra session.

    .\tools\annore\ghidra.ps1 --game 117 py-query tools\annore\xref_literals.py "maindata/file_h.db" ...

Each row is: term, the string's address, and every code site whose RIP-relative or rel32 encoding
lands on it. That is the data-to-exe link that survives the 117 protection: the literal is fixed,
while a function body may not decode.

The addresses come from the raw string inventory (`inventory\strings.tsv`), not from Ghidra's
defined-string table: on an unanalysed program Ghidra has defined only a few hundred strings, while
the raw scan has every one. With no arguments the script uses the survey's key literals.
"""
import os
import sys

DEFAULT_TERMS = [
    "maindata/file_h.db",
    "maindata/checksum_h.db",
    "5443083368c9be33b50e3fdb3a8fa287",
    "maindata/ifo_checksum.db",
    "ifo_checksum",
    "mods/mod-loader.log",
    "modinfo.json",
    "data/base/config/export/assets.xml",
    "cbTerrainNodeShadowCulled",
    "cbPerFrame",
]

s = session  # noqa: F821 - injected by py-query


def offset(value):
    return value.getOffset() if hasattr(value, "getOffset") else int(value)


def inventory_dir():
    root = os.environ.get("ANNO_PROJECT_ROOT") or os.path.join(
        os.environ.get("TEMP", "."), "opencode", "annore")
    game = (os.environ.get("ANNO_GAME") or "1800").strip().lower()
    return os.path.join(root, "inventory-117" if game in ("117", "anno117", "anno 117") else "inventory")


def lookup(term, limit=4):
    hits = []
    path = os.path.join(inventory_dir(), "strings.tsv")
    with open(path, encoding="utf-8") as handle:
        next(handle, None)  # header
        for line in handle:
            parts = line.rstrip("\n").split("\t", 3)
            if len(parts) < 4:
                continue
            if term in parts[3]:
                hits.append(int(parts[0], 16))
                if len(hits) >= limit:
                    break
    return hits


terms = sys.argv[1:] if len(sys.argv) > 1 else DEFAULT_TERMS
print("term\tstring_va\tref_sites")
for term in terms:
    hits = lookup(term)
    if not hits:
        print(f"{term}\tNO STRING\t-")
        continue
    for va in hits:
        refs = s.scan_refs(va, limit=6)
        sites = "; ".join(f"0x{offset(site):x} {kind}" for site, kind in refs) or "-"
        print(f"{term}\t0x{va:x}\t{sites}")
