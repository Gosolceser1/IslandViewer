import re

V114 = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\mods\Cheat Keybinds (Serp)\data\base\config\export\assets.xml"
OLD = r"C:\Users\vadim\Desktop\IslandEditor-Old\mods\cheat-keybind-display\data\base\config\export\assets.xml"

new = open(V114, encoding="utf-8").read()
old = open(OLD, encoding="utf-8").read()

# active items in v1.14
active = []
for m in re.finditer(r"<Item>(.*?)</Item>", new, re.S):
    body = m.group(1)
    if "<!--" in body:
        continue
    cm = re.search(r"<Command>(.*?)</Command>", body, re.S)
    if cm:
        active.append(cm.group(1).strip())

# commands our patch still looks for
patched = re.findall(r"Item\[Command='([^']+)'\]", old)
hit = [c for c in patched if c in active]
print("v1.14 active keybind commands:", len(active))
print("our patch targets            :", len(patched))
print("still matching               :", len(hit))
print("no longer present            :", len(patched) - len(hit))
for c in hit:
    print("   still there:", c)
