import os, re, collections

ROOT = r"C:\Users\vadim\AppData\Local\Temp\opencode\anno117-script-all"
KW = ["notification", "registertrigger", "textpopup", "showsnotification"]

files = []
for dirpath, _, names in os.walk(ROOT):
    for n in names:
        if n.endswith(".lua"):
            files.append(os.path.join(dirpath, n))

print("lua files scanned:", len(files))

hit_files = []
for p in files:
    try:
        s = open(p, encoding="utf-8", errors="replace").read()
    except Exception:
        continue
    low = s.lower()
    if any(k in low for k in KW):
        rel = os.path.relpath(p, ROOT).replace("\\", "/")
        hits = sum(low.count(k) for k in KW)
        hit_files.append((rel, hits, s.count("\n") + 1))

gen = [h for h in hit_files if "/types/generated/" in h[0]]
other = [h for h in hit_files if "/types/generated/" not in h[0]]

print("files mentioning notifications:", len(hit_files), "(generated:", len(gen), ", other:", len(other), ")")
print()
print("== non-generated files ==")
for rel, hits, lines in sorted(other, key=lambda t: -t[1]):
    print("  %-55s hits %4d  lines %d" % (rel, hits, lines))

print()
print("== generated files (top 20) ==")
for rel, hits, lines in sorted(gen, key=lambda t: -t[1])[:20]:
    print("  %-70s hits %3d" % (rel, hits))
