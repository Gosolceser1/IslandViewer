import subprocess, re, collections

RD = r"C:\Users\vadim\Desktop\IslandEditor-Old\tools\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe"
GAME = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana"

out = subprocess.run([RD, "list", GAME, "data/ui", "--all"], capture_output=True, text=True).stdout
paths = []
for line in out.splitlines():
    m = re.search(r"\|\s*([\d,]+)\s*\|\s*(data/ui/\S+)$", line.strip())
    if m:
        paths.append(m.group(2))

print("data/ui entries:", len(paths))
ext = collections.Counter(p.rsplit(".", 1)[-1].lower() if "." in p.rsplit("/", 1)[-1] else "(none)" for p in paths)
print("extensions:", ext.most_common(20))

none = [p for p in paths if "." not in p.rsplit("/", 1)[-1]]
print()
print("extension-less entries (scenes/json ids):", len(none))
for p in none[:12]:
    print("  ", p)
