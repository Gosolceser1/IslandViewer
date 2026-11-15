import subprocess, os, re, collections

RD = r"C:\Users\vadim\Desktop\IslandEditor-Old\tools\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe"
GAME = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana"

out = subprocess.run([RD, "list", GAME, "studio/generated", "--all"], capture_output=True, text=True).stdout
rows = []
for line in out.splitlines():
    m = re.match(r"^(.*?maindata)\\([^|]+\.rda) \|\s*([\d,]+) \|\s*(\S+)$", line.strip())
    if m:
        rows.append((m.group(2), int(m.group(3).replace(",", "")), m.group(4)))

print("studio scene entries:", len(rows))
per_archive = collections.Counter(r[0] for r in rows)
print("by archive:", per_archive.most_common(6))

# duplicates of the same path across archives
by_path = collections.defaultdict(list)
for arc, size, path in rows:
    by_path[path].append((arc, size))
dups = {p: v for p, v in by_path.items() if len(v) > 1}
print("paths with more than one copy:", len(dups))
for p, v in list(dups.items())[:8]:
    print("  ", p, v)

print()
for name in ("notificationsscene", "ls_characternotificationscene", "textpopupscene", "infotipscene"):
    p = "data/ui/studio/generated/" + name
    print(name, "->", by_path.get(p))
