import os, re, subprocess, xml.etree.ElementTree as ET

VAN = r"C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\assets.xml"
SERP = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\mods\Cheat Keybinds (Serp)\data\base\config\export\assets.xml"
OURS = r"C:\Users\vadim\Desktop\IslandEditor-Old\mods\serp-notification-infotip\data\base\config\export\assets.xml"
SIM = r"C:\Users\vadim\AppData\Local\Temp\opencode\xsim6"
XT = r"C:\Users\vadim\Downloads\ModTool_5.55\ModTool\bin\xmltest.exe"
os.makedirs(SIM, exist_ok=True)

# slice of vanilla containing the two anchors Serp patches
keep = {"31973", "2001271"}
root = ET.Element("AssetList")
groups = ET.SubElement(root, "Groups")
grp = ET.SubElement(groups, "Group")
assets = ET.SubElement(grp, "Assets")
for asset in ET.parse(VAN).getroot().iter("Asset"):
    g = asset.find("Values/Standard/GUID")
    if g is not None and (g.text or "").strip() in keep:
        assets.append(asset)
ET.ElementTree(root).write(os.path.join(SIM, "in.xml"), encoding="utf-8", xml_declaration=True)
print("slice assets:", [a.findtext("Values/Standard/GUID") for a in root.iter("Asset")])

def inner(p):
    s = open(p, encoding="utf-8").read()
    s = re.sub(r"^\s*<\?xml[^>]*\?>", "", s)
    s = re.sub(r"^\s*<ModOps>", "", s)
    s = re.sub(r"</ModOps>\s*$", "", s)
    return s

open(os.path.join(SIM, "combined.xml"), "w", encoding="utf-8").write(
    "<ModOps>\n" + inner(SERP) + "\n" + inner(OURS) + "\n</ModOps>\n")

r = subprocess.run([XT, "in.xml", "combined.xml"], cwd=SIM, capture_output=True, text=True)
print("xmltest exit:", r.returncode)
errs = [l for l in (r.stdout + r.stderr).splitlines() if "error" in l.lower() or "no matching" in l.lower()]
print("warnings/errors:", len(errs))
for l in errs[:6]:
    print("  ", l)

t = ET.parse(os.path.join(SIM, "patched.xml")).getroot()
by = {}
for a in t.iter("Asset"):
    g = a.findtext("Values/Standard/GUID")
    if g:
        by[g.strip()] = a

print("assets after patch:", len(by))
inf = col = 0
missing = []
for g in [str(x) for x in range(1500001201, 1500001215)] + ["1500001252", "1500001253"] + [str(x) for x in range(1500001260, 1500001274)]:
    a = by.get(g)
    if a is None:
        missing.append(g)
        continue
    sn = a.find("Values/Trigger/TriggerActions/Item/TriggerAction/Values/ActionNotification/Notification/Values/SideNotification")
    if sn is None:
        missing.append(g + " (no SideNotification)")
        continue
    if sn.findtext("Infotip") == "500664":
        inf += 1
    if sn.findtext("IsArchivable") == "1":
        col += 1

print("triggers with Infotip 500664:", inf)
print("triggers with IsArchivable 1:", col)
print("missing/broken:", missing)

sample = by["1500001202"]
print("sample 1500001202:")
print("  title:", sample.findtext(".//SideNotification/NotificationSideTitle"))
print("  text :", sample.findtext(".//BaseNotification/NotificationText"))
print("  infotip:", sample.findtext(".//SideNotification/Infotip"),
      "| archivable:", sample.findtext(".//SideNotification/IsArchivable"),
      "| silent:", sample.findtext(".//SideNotification/IsSilent"))
