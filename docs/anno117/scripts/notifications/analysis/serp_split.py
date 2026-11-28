import re, xml.etree.ElementTree as ET, textwrap

A = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\mods\Cheat Keybinds (Serp)\data\base\config\export\assets.xml"
P = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\mods\Cheat Keybinds (Serp)\data\base\config\gui\texts_german.xml"

texts = {}
for t in ET.parse(P).getroot().findall("ModOp/Text"):
    texts[t.find("LineId").text.strip()] = t.find("Text").text or ""

raw = open(A, encoding="utf-8").read()
pairs = re.findall(
    r"<GUID>(\d+)</GUID>\s*<Name>([^<]*)</Name>.*?<NotificationSideTitle>(\d+)</NotificationSideTitle>.*?<NotificationText>(\d+)</NotificationText>",
    raw, re.S)

guids = [g for g, _, _, _ in pairs]
print("trigger GUIDs (%d):" % len(guids))
print(guids)

print()
print("first line (name) vs rest (explanation), chars:")
rows = []
for g, name, title, body in pairs:
    txt = texts.get(body, "")
    first, _, rest = txt.partition("\n")
    rows.append((len(txt), g, len(first), len(rest), first, rest))
rows.sort(reverse=True)
for n, g, lf, lr, first, rest in rows[:8]:
    print("  %-11s total %3d | name %2d | rest %3d | %s" % (g, n, lf, lr, first))
print()
print("longest 'rest' part:", max(r[3] for r in rows))
print("bodies whose total > 60 chars:", sum(1 for r in rows if r[0] > 60), "/", len(rows))
