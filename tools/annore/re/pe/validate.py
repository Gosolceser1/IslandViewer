"""Validate the delivered TSVs against the parsed JSON and re-read the binary independently
for the headline totals.

Usage:
    python validate.py <Anno1800.exe> <pe_map.json>
"""
import json
import os
import re
import struct
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4]
DOC = ROOT / "docs" / "anno1800" / "engine"
EXE = sys.argv[1]
d = json.load(open(sys.argv[2]))

for name, expected, cols in (
        ("engine-exports.tsv", d["exports"]["entries_count"], 4),
        ("engine-imports.tsv", d["imports"]["total"], 5),
        ("engine-delay-imports.tsv", d["delay_imports"]["total"], 5)):
    p = os.path.join(DOC, name)
    lines = open(p, encoding="utf-8").read().splitlines()
    header, rows = lines[0].split("\t"), lines[1:]
    assert len(header) == cols, (name, header)
    bad = [i for i, r in enumerate(rows) if len(r.split("\t")) != cols]
    print(f"{name}: {len(rows)} rows, {len(header)} cols, malformed {len(bad)}")
    assert len(rows) == expected, (name, len(rows), expected)

# exports ordinal sequence 1..374
exp = [l.split("\t") for l in open(os.path.join(DOC, "engine-exports.tsv"), encoding="utf-8").read().splitlines()[1:]]
ords = [int(e[0]) for e in exp]
print("export ordinals", ords[0], "..", ords[-1], "unique", len(set(ords)))
print("export names unique", len({e[1] for e in exp}), "empty", sum(1 for e in exp if not e[1]))

imp = [l.split("\t") for l in open(os.path.join(DOC, "engine-imports.tsv"), encoding="utf-8").read().splitlines()[1:]]
by_name = [r for r in imp if not r[1].startswith("#")]
by_ord = [r for r in imp if r[1].startswith("#")]
print("imports by name", len(by_name), "by ordinal", len(by_ord),
      "empty hints", sum(1 for r in by_name if r[3] == ""),
      "empty ordinal", sum(1 for r in by_ord if r[2] == ""))
dl = [l.split("\t") for l in open(os.path.join(DOC, "engine-delay-imports.tsv"), encoding="utf-8").read().splitlines()[1:]]
print("delay rows", len(dl), "dlls", len({r[0] for r in dl}))

# independent re-read of the headline totals with a different code path
b = open(EXE, "rb").read()
e = struct.unpack_from("<I", b, 0x3C)[0]
opt = e + 24
dd = opt + 112
exp_rva, exp_size = struct.unpack_from("<II", b, dd)
secs = []
nsec = struct.unpack_from("<H", b, e + 6)[0]
for i in range(nsec):
    o = opt + struct.unpack_from("<H", b, e + 20)[0] + i * 40
    vs, va, rs, rp = struct.unpack_from("<IIII", b, o + 8)
    secs.append((va, vs, rs, rp))


def off(rva):
    for va, vs, rs, rp in secs:
        if va <= rva < va + max(vs, rs):
            return rp + rva - va
    raise ValueError(hex(rva))


nfunc, nname = struct.unpack_from("<II", b, off(exp_rva) + 20)
print("independent export counts", nfunc, nname)

print("independent pdata", struct.unpack_from("<I", b, dd + 3 * 8 + 4)[0] // 12)
print("independent delay dir", [hex(x) for x in struct.unpack_from("<II", b, dd + 13 * 8)])
