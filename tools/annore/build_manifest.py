"""Build a manifest of the dumped BezierPath functions for both games."""
import os

for game, folder in (("Anno 117", r"docs\anno117\decompiled"), ("Anno 1800", r"docs\anno1800\decompiled")):
    files = sorted(f for f in os.listdir(folder) if f.endswith(".c"))
    rows = []
    total = 0
    for f in files:
        with open(os.path.join(folder, f), encoding="utf-8", errors="replace") as fh:
            n = sum(1 for _ in fh)
        total += n
        rows.append((f, n))
    out = os.path.join(folder, "MANIFEST.md")
    with open(out, "w", encoding="utf-8") as fh:
        fh.write(f"# {game} — BezierPath decompilation manifest\n\n")
        fh.write(f"{len(rows)} files, {total} lines of decompiled code.\n\n")
        fh.write("| file | lines |\n|---|---:|\n")
        for f, n in rows:
            fh.write(f"| `{f}` | {n} |\n")
    print(f"{game}: {len(rows)} files, {total} lines -> {out}")
