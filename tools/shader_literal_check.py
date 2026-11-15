"""For each uncited viewer literal, find the shipped shader files that contain the same number.

Usage: python -I literal_check.py <literals.tsv> <shipped shader dir> <out.tsv>
A literal is 'shipped' when the same numeric value appears as a token in a shipped .fx/.fxh file
(this is a lead to the ported line, not proof of the context; 'absent' means no shipped shader
contains that number at all).
"""
import csv
import os
import re
import sys
from collections import defaultdict

lit_path, shader_dir, out_path = sys.argv[1:4]
TOKEN = re.compile(r"(?<![\w.])(\d+\.\d*|\.\d+|\d+)(?:[fF])?(?![\w.])")


def norm(text):
    text = text.strip().rstrip("fF").lstrip("-")
    try:
        value = float(text)
    except ValueError:
        return None
    return repr(round(value, 9))


index = defaultdict(set)
for dirpath, _, files in os.walk(shader_dir):
    for name in files:
        if not name.endswith((".fx", ".fxh", ".pfx", ".hlsl", ".hlsli")):
            continue
        rel = os.path.relpath(os.path.join(dirpath, name), shader_dir).replace("\\", "/")
        with open(os.path.join(dirpath, name), encoding="utf-8", errors="replace") as f:
            for line_no, line in enumerate(f, 1):
                for tok in TOKEN.findall(line):
                    key = norm(tok)
                    if key is not None and len(index[key]) < 6:
                        index[key].add(f"{rel}:{line_no}")

rows = list(csv.DictReader(open(lit_path, encoding="utf-8"), delimiter="\t"))
absent = 0
with open(out_path, "w", newline="", encoding="utf-8") as f:
    w = csv.writer(f, delimiter="\t")
    w.writerow(["file", "line", "literal", "shipped", "where", "text"])
    for r in rows:
        key = norm(r["literal"])
        where = sorted(index.get(key, set()))
        shipped = "yes" if where else "absent"
        absent += shipped == "absent"
        w.writerow([r["file"], r["line"], r["literal"], shipped, " ".join(where[:3]), r["text"]])
print("literals", len(rows), "absent from every shipped shader", absent)
