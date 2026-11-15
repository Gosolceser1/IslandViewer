import subprocess, re, os, json, collections

RD = r"C:\Users\vadim\Desktop\IslandEditor-Old\tools\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe"
GAME = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana"
OUT = r"C:\Users\vadim\AppData\Local\Temp\opencode\pwl\all"
os.makedirs(OUT, exist_ok=True)

out = subprocess.run([RD, "list", GAME, "data/ui", "--all"], capture_output=True, text=True).stdout
paths = []
for line in out.splitlines():
    m = re.search(r"\|\s*[\d,]+\s*\|\s*(data/ui/\S+\.json)\s*$", line)
    if m:
        paths.append(m.group(1))
print("json to extract:", len(paths))

ok = 0
for p in paths:
    dst = os.path.join(OUT, p.replace("/", "_"))
    if not os.path.exists(dst):
        subprocess.run([RD, "read", GAME, p, dst], capture_output=True, text=True)
    if os.path.exists(dst):
        ok += 1
print("extracted:", ok)

# grep the whole PWL library for the text-layout vocabulary
KEYS = ["MaxLine", "LineCount", "TextPlane", "Overflow", "Sizing", "TextSizingFactor", "Ellipsis", "DefaultValue"]
hits = collections.defaultdict(list)
for f in sorted(os.listdir(OUT)):
    s = open(os.path.join(OUT, f), encoding="utf-8", errors="replace").read()
    for k in KEYS:
        if k in s:
            hits[k].append(f)
for k in KEYS:
    print("%-18s %d file(s): %s" % (k, len(hits[k]), ", ".join(hits[k][:4])))
