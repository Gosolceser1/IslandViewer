"""Inventory of every stand-in marker and every uncited numeric literal in the viewer source.

Writes two TSV files next to this script:
  sites.tsv     marker lines (RenderOmission / NOT FOUND / INFERRED / UNKNOWN / viewer rule)
  literals.tsv  numeric literals on lines without a citation (file:line, 0x address, docs/ path)
Usage: python -I audit_sites.py <viewer src dir> <out dir>
"""
import csv
import os
import re
import sys

src, out = sys.argv[1], sys.argv[2]

OMISSION = [
    ("water displacement", "RO-WATER"), ("mesh page", "RO-MESH-PAGE"), ("ambient field", "RO-AMBIENT-FIELD"),
    ("skinned mesh", "RO-SKINNED"), ("alpha reference", "RO-ALPHAREF"), ("DIFFUSE_ENABLED", "RO-DIFFUSE-ENABLED"),
    ("gloss and glow", "RO-GLOSS-GLOW"), ("metallic", "RO-METALLIC-AO"), ("start-invisible", "RO-START-INVISIBLE"),
    ("placement shading", "RO-PLACEMENT-SHADING"), ("no drawable mesh", "RO-NONDRAWABLE"),
    ("prop terrain height", "RO-PROP-TERRAIN-HEIGHT"), ("placement skinned", "RO-SKINNED"),
    ("placement cloth", "RO-CLOTH"), ("cutout volume", "RO-CUTOUT-VOLUME"), ("non-drawable", "RO-NONDRAWABLE"),
    ("audio", "RO-AUDIO"), ("particle", "RO-PARTICLES"), ("software rasterizer", "RO-SOFTWARE"),
    ("terrain coverage", "RO-TERRAIN-COVERAGE"), ("terrain normals", "RO-TERRAIN-NORMALS"), ("water fft", "RO-WATER-FFT"),
    ("shadow", "RO-SHADOW"), ("bloom", "RO-BLOOM"), ("atmosphere", "RO-ATMOSPHERE"), ("flowers", "RO-FLOWERS"),
    ("cliff", "RO-CLIFF"), ("prop ", "RO-PROP"), ("sky ", "RO-SKY"), ("camera", "RO-CAMERA"), ("post ", "RO-POST"),
    ("placement", "RO-PLACEMENT"), ("terrain", "RO-TERRAIN"), ("tint", "RO-TINT"), ("material", "RO-MATERIAL"),
    ("water", "RO-WATER"),
]
NOTFOUND = [("tint", "NF-TINT"), ("material", "NF-MATERIAL"), ("mesh page", "NF-MESH-PAGE"), ("normal", "NF-NORMAL-PAGE"),
            ("height", "NF-HEIGHT-PAGE"), ("placement", "NF-PLACEMENT")]


def code_for(table, body, fallback):
    low = body.lower()
    topic = re.split(r": | - ", low, maxsplit=1)[0]
    for needle, code in table:
        if needle.lower() in topic:
            return code
    for needle, code in table:
        if needle.lower() in low[:160]:
            return code
    return fallback


MARK = re.compile(r"RenderOmission|NOT FOUND|INFERRED|UNKNOWN|[Vv]iewer rule")
CITE = re.compile(r"0x[0-9a-fA-F]{6,}|\b[\w./-]+\.(?:fxh?|hlsli?|xml|ini|cfg|prp|rdm|a7m\w*|db):\d+|docs/[\w/.-]+\.md|D3D12_[A-Z_]+|DXGI_|PE/COFF|\bspec\b|FUN_[0-9a-f]+")
NUM = re.compile(r"(?<![\w.])(-?\d+\.\d+f?|-?\d+f|\d{3,})(?![\w.])")
SKIP_NUM = {"0f", "1f", "0.0f", "1.0f", "0.5f", "2f", "2.0f", "-1f", "-1.0f", "0.0", "1.0", "100", "1000", "1024", "256", "512", "255", "4096", "2048", "65536", "1048576"}

sites, literals = [], []
for dirpath, _, files in os.walk(src):
    if os.sep + "bin" in dirpath or os.sep + "obj" in dirpath:
        continue
    for name in files:
        if not name.endswith((".cs", ".hlsl")):
            continue
        path = os.path.join(dirpath, name)
        rel = os.path.relpath(path, src).replace("\\", "/")
        lines = open(path, encoding="utf-8", errors="replace").read().splitlines()
        for i, line in enumerate(lines, 1):
            text = line.strip()
            m = MARK.search(text)
            if m:
                kind = m.group(0)
                code = ""
                if kind == "RenderOmission":
                    body = text[text.index("RenderOmission") + len("RenderOmission"):].lstrip(" -:")
                    code = code_for(OMISSION, body, "RO-OTHER")
                elif kind == "NOT FOUND":
                    body = text[text.index("NOT FOUND") + len("NOT FOUND"):].lstrip(" -:")
                    code = code_for(NOTFOUND, body, "NF-OTHER")
                sites.append((rel, i, kind.lower() if kind.lower() == "viewer rule" else kind, code, text[:300]))
            if text.startswith("//") or text.startswith("///") or text.startswith("*") or "Console.WriteLine" in text:
                continue
            context = " ".join(lines[max(0, i - 4):i])  # the line and the three above it
            if CITE.search(context):
                continue
            for n in NUM.findall(text):
                if n in SKIP_NUM or n.rstrip("f") in ("0", "1", "2", "3", "4", "0.5"):
                    continue
                literals.append((rel, i, n, text[:200]))

with open(os.path.join(out, "sites.tsv"), "w", newline="", encoding="utf-8") as f:
    w = csv.writer(f, delimiter="\t")
    w.writerow(["file", "line", "kind", "code", "text"])
    w.writerows(sorted(sites))
with open(os.path.join(out, "literals.tsv"), "w", newline="", encoding="utf-8") as f:
    w = csv.writer(f, delimiter="\t")
    w.writerow(["file", "line", "literal", "text"])
    w.writerows(sorted(literals))

from collections import Counter
print("marker sites", len(sites))
for k, n in Counter(s[2] for s in sites).most_common():
    print(f"  {k:15s} {n}")
print("uncited literals", len(literals), "in", len({l[0] for l in literals}), "files")
for f, n in Counter(l[0] for l in literals).most_common(25):
    print(f"  {n:4d} {f}")
