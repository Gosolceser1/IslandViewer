import xml.etree.ElementTree as ET

SERP = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Romana"
SERP = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\mods\Cheat Keybinds (Serp)\data\base\config\export\assets.xml"

root = ET.parse(SERP).getroot()
rows = []
for asset in root.iter("Asset"):
    tpl = asset.findtext("Template")
    if tpl != "Trigger":
        continue
    guid = (asset.findtext("Values/Standard/GUID") or "").strip()
    name = (asset.findtext("Values/Standard/Name") or "").strip()
    for sn in asset.iter("SideNotification"):
        rows.append((guid, name,
                     sn.findtext("Infotip"),
                     sn.findtext("IsArchivable"),
                     sn.findtext("NotificationSideTitle"),
                     asset.findtext(".//BaseNotification/NotificationText")))
rows.sort()
print("triggers with SideNotification:", len(rows))
for r in rows:
    print("  %s | %-45s | infotip=%s arch=%s title=%s body=%s" % r)
print()
print("GUIDS =", [r[0] for r in rows])
