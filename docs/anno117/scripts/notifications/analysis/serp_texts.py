import re, xml.etree.ElementTree as ET, textwrap

P = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\mods\Cheat Keybinds (Serp)\data\base\config\gui\texts_german.xml"
A = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\mods\Cheat Keybinds (Serp)\data\base\config\export\assets.xml"

texts = {}
for t in ET.parse(P).getroot().findall("ModOp/Text"):
    lid = t.find("LineId").text.strip()
    txt = t.find("Text").text or ""
    texts[lid] = txt

# which LineId each notification trigger uses as body
raw = open(A, encoding="utf-8").read()
pairs = re.findall(
    r"<GUID>(\d+)</GUID>\s*<Name>([^<]*)</Name>.*?<NotificationSideTitle>(\d+)</NotificationSideTitle>.*?<NotificationText>(\d+)</NotificationText>",
    raw, re.S)

print("%-12s %-8s %-6s %-6s %s" % ("trigger", "body id", "chars", "lines", "first line"))
rows = []
for guid, name, title, body in pairs:
    txt = texts.get(body, "")
    explicit = txt.count("\n") + 1
    rows.append((len(txt), guid, name[:34], title, body, explicit, txt.split("\n")[0][:60]))
rows.sort(reverse=True)
for n, guid, name, title, body, explicit, first in rows:
    print("%-12s %-8s %-6d %-6d %s" % (guid, body, n, explicit, first))

print()
print("title used:", sorted({r[3] for r in rows}), "->", texts.get(sorted({r[3] for r in rows})[0], "?")[:60])
print("bodies:", len(rows), "max chars:", max(r[0] for r in rows), "min chars:", min(r[0] for r in rows))
print()
print("wrap estimate at 24 / 32 / 40 chars per line:")
for n, guid, name, title, body, explicit, first in rows[:6]:
    txt = texts.get(body, "")
    est = [len(textwrap.wrap(p, w)) for w in (24, 32, 40)]
    print("  %-8s %3d chars -> lines %s" % (body, n, est))
