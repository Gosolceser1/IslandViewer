"""Hardcode audit (Anno 1800 viewer): every numeric const / static readonly in src/, classified by its cited source.

    python -I tools/hardcode_audit.py [out.tsv]

For each declaration the line itself and up to 6 comment lines above it are searched for evidence:
  EXE      an Anno1800.exe address / function (0x14..., sub_14..., FUN_14..., .rdata)
  SHADER   a shipped shader file:line (*.fx / *.fxh)
  GAMEFILE a game document / data path (.xml, .cfg, .a7m, data/..., ambient, engine.ini, rd3d)
  VIEWER   says "viewer rule", "viewer choice", "INVENTED", "diagnostic", "not a shipped value"
  NONE     no cited source (needs investigation)
Output: TSV (file, line, class, name, value, evidence) and a per-class / per-file summary on stdout.
"""
import os
import re
import sys

ROOT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "src")
DECL = re.compile(r"\b(const|static\s+readonly)\s+(float|int|uint|double|long|short|byte|float\[\]|int\[\]|Vector[234])\s+(\w+)\s*=\s*(.+?);")
EXE = re.compile(r"0x1[45][0-9a-fA-F]{6,7}|\bsub_14|\bFUN_14|\.rdata|Anno1800\.exe")
SHADER = re.compile(r"\w+\.fxh?:\d+|\.fx\b|\.fxh\b|RDEF")
GAMEFILE = re.compile(r"\.xml\b|\.cfg\b|\.a7m|data/|ambient|engine\.ini|rd3d|\.rdp|\.prp|\.ifo|assets\.xml")
VIEWER = re.compile(r"viewer (rule|choice|budget|input rule)|INVENTED|diagnostic|not a shipped value|viewer's own", re.I)


def classify(text):
    if EXE.search(text):
        return "EXE"
    if SHADER.search(text):
        return "SHADER"
    if GAMEFILE.search(text):
        return "GAMEFILE"
    if VIEWER.search(text):
        return "VIEWER"
    return "NONE"


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else None
    rows = []
    for base, _dirs, files in os.walk(ROOT):
        if os.sep + "obj" in base or os.sep + "bin" in base:
            continue
        for name in files:
            if not name.endswith(".cs"):
                continue
            path = os.path.join(base, name)
            with open(path, encoding="utf-8-sig", errors="replace") as handle:
                lines = handle.readlines()
            for i, line in enumerate(lines):
                m = DECL.search(line)
                if not m:
                    continue
                context = [line]
                j = i - 1
                while j >= 0 and i - j <= 6 and lines[j].strip().startswith(("//", "///")):
                    context.append(lines[j])
                    j -= 1
                text = " ".join(context)
                cls = classify(text)
                evidence = ""
                for pattern in (EXE, SHADER, GAMEFILE, VIEWER):
                    hit = pattern.search(text)
                    if hit:
                        evidence = hit.group(0)
                        break
                rows.append((os.path.relpath(path, os.path.dirname(ROOT)).replace("\\", "/"), i + 1, cls, m.group(3), m.group(4).strip()[:80], evidence))
    counts = {}
    for row in rows:
        counts[row[2]] = counts.get(row[2], 0) + 1
    print(f"{len(rows)} numeric constant(s): " + ", ".join(f"{k} {v}" for k, v in sorted(counts.items(), key=lambda kv: -kv[1])))
    per_file = {}
    for row in rows:
        if row[2] in ("NONE", "VIEWER"):
            per_file[row[0]] = per_file.get(row[0], 0) + 1
    print("files with the most NONE/VIEWER constants:")
    for path, count in sorted(per_file.items(), key=lambda kv: -kv[1])[:25]:
        print(f"  {count:4d}  {path}")
    if out:
        with open(out, "w", encoding="utf-8", newline="") as handle:
            handle.write("file\tline\tclass\tname\tvalue\tevidence\n")
            for row in rows:
                handle.write("\t".join(str(part).replace("\t", " ") for part in row) + "\n")
        print(f"written {out}")


if __name__ == "__main__":
    main()
