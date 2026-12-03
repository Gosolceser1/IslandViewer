#!/usr/bin/env python3
"""Anno 117 file-type -> engine-code map: extension counts from the inventory plus the executable's
extension strings and the instructions that reference them.

    python tools/annore/ext_map.py <Anno117.exe> work/engine/inventory-117.tsv docs/anno117/engine/ANNO117-FILE-TYPE-ENGINE-MAP.md

Reuses the PE mapping and code-reference scan of pe_xrefs.py. The output table is a starting point:
every row still needs a reader/resolver/loader classification, which the note records as PROVEN /
INFERRED / UNKNOWN."""
import sys
import os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pe_xrefs


def read_inventory(path):
    counts, sizes = {}, {}
    with open(path, "r", encoding="utf-8") as handle:
        header = handle.readline()
        for line in handle:
            fields = line.rstrip("\n").split("\t")
            if len(fields) < 4:
                continue
            extension = fields[1].strip().lower()
            if not extension or not extension.startswith("."):
                continue
            size = int(fields[3]) if fields[3].isdigit() else 0
            counts[extension] = counts.get(extension, 0) + 1
            sizes[extension] = sizes.get(extension, 0) + size
    return counts, sizes


def main(argv):
    exe, inventory, out = argv[0], argv[1], argv[2]
    data = open(exe, "rb").read()
    sections = pe_xrefs.parse_sections(data)
    counts, sizes = read_inventory(inventory)
    extensions = [ext for ext in counts if 2 <= len(ext) <= 12]
    print(f"{len(extensions)} extension(s) in the inventory", file=sys.stderr)
    strings = pe_xrefs.standalone_va_scan(data, sections, extensions)
    targets = {va for values in strings.values() for va in values}
    print(f"{len(targets)} standalone extension string(s) located", file=sys.stderr)
    refs = pe_xrefs.refs_to_targets(data, sections, targets, limit_per_target=6)
    rows = []
    for ext in sorted(extensions, key=lambda e: counts[e], reverse=True):
        values = strings.get(ext, [])
        hits = sorted({insn for va in values for insn in refs.get(va, [])})
        rows.append((ext, counts[ext], sizes[ext], values, hits))
    os.makedirs(os.path.dirname(out) or ".", exist_ok=True)
    with open(out, "w", encoding="utf-8") as handle:
        handle.write("| extension | files | MiB | exe string VAs | referencing instructions |\n")
        handle.write("|---|---:|---:|---|---|\n")
        for ext, count, size, values, hits in rows:
            handle.write(f"| `{ext}` | {count:,} | {size / (1024 * 1024):.1f} | "
                         + (", ".join(f"`{va:#x}`" for va in values[:6]) or "none") + " | "
                         + (", ".join(f"`{insn:#x}`" for insn in hits[:6]) or "none") + " |\n")
    print(f"wrote {out} ({len(rows)} rows)", file=sys.stderr)
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
