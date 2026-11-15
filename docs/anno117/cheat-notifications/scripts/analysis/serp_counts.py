import re, xml.etree.ElementTree as ET

A = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\mods\Cheat Keybinds (Serp)\data\base\config\export\assets.xml"
P = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\mods\Cheat Keybinds (Serp)\data\base\config\gui\texts_german.xml"
V = r"C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\assets.xml"

texts = {}
for t in ET.parse(P).getroot().findall("ModOp/Text"):
    texts[t.find("LineId").text.strip()] = t.find("Text").text or ""
raw = open(A, encoding="utf-8").read()
pairs = re.findall(r"<GUID>(\d+)</GUID>.*?<NotificationText>(\d+)</NotificationText>", raw, re.S)
lens = [len(texts.get(b, "")) for _, b in pairs]

for cpl in (24, 32, 45, 60):
    over = sum(1 for n in lens if n > 2 * cpl)
    print("at %2d chars/line: %2d of %d bodies need more than 2 lines" % (cpl, over, len(lens)))

# vanilla: IsArchivable values on SideNotification
van = ET.parse(V).getroot()
vals = {}
for asset in van.iter("Asset"):
    nt = asset.find("Values/Notification/NotificationType")
    if nt is None or (nt.findtext("Template") or "") != "SideNotification":
        continue
    sn = nt.find("Values/SideNotification")
    v = (sn.findtext("IsArchivable") or "inherit").strip() if sn is not None else "inherit"
    vals[v] = vals.get(v, 0) + 1
print("vanilla SideNotification IsArchivable:", vals)

# Serp
sn_vals = {}
for asset in ET.parse(A).getroot().iter("Asset"):
    for sn in asset.iter("SideNotification"):
        v = (sn.findtext("IsArchivable") or "inherit").strip()
        sn_vals[v] = sn_vals.get(v, 0) + 1
print("Serp SideNotification IsArchivable:", sn_vals)
