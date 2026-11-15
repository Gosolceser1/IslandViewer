import os, re, json, subprocess, xml.etree.ElementTree as ET

BASE = r"C:\Users\vadim\Desktop\IslandEditor-Old\mods\serp-characternotif-test"
M = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\mods"
SERP = M + r"\Cheat Keybinds (Serp)\data\base\config\export\assets.xml"
VAN = r"C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\assets.xml"
XT = r"C:\Users\vadim\Downloads\ModTool_5.55\ModTool\bin\xmltest.exe"
SIM = r"C:\Users\vadim\AppData\Local\Temp\opencode\xsim17"

TRIG = "1500001252"
NOTIF = "/Values/Trigger/TriggerActions/Item/TriggerAction/Values/ActionNotification/Notification"
PROFILE = "27075"          # Participant Narrative Character - "Advisor 01 (Ben Baalion)"
TEXT = "1500001254"        # his real 114-char text

os.makedirs(os.path.join(BASE, "data", "base", "config", "export"), exist_ok=True)

x = ['<?xml version="1.0" encoding="utf-8"?>', "<ModOps>", "",
     "  <!--",
     "    serp-characternotif-test  (cheat #13 only)",
     "",
     "    Renders the cheat description as a CharacterNotification instead of the 3-line",
     "    toast. Profile 27075 = 'Participant Narrative Character (Can Not Own Objects)'",
     "    - 'Advisor 01 (Ben Baalion)', the narrator used by 51 vanilla character",
     "    notifications whose texts run up to 157 characters.",
     "",
     "    One popup, full text, no splitting. His body text is left untouched.",
     "  -->", "",
     '  <ModOp Type="replace" GUID="%s" Path="%s/Template">' % (TRIG, NOTIF),
     "    <Template>CharacterNotification</Template>",
     "  </ModOp>", "",
     '  <ModOp Type="replace" GUID="%s" Path="%s/Values/SideNotification">' % (TRIG, NOTIF),
     "    <CharacterNotification>",
     "      <Profile>%s</Profile>" % PROFILE,
     "    </CharacterNotification>",
     "  </ModOp>", "",
     '  <ModOp Type="replace" GUID="%s" Path="%s/Values/BaseNotification/NotificationText">' % (TRIG, NOTIF),
     "    <NotificationText>%s</NotificationText>" % TEXT,
     "  </ModOp>", "",
     "</ModOps>", ""]
open(os.path.join(BASE, "data", "base", "config", "export", "assets.xml"), "w",
     encoding="utf-8", newline="\n").write("\n".join(x))

modinfo = {
    "Anno": 8, "Version": "0.1.0", "ModID": "serp-characternotif-test-vadim",
    "Difficulty": "unchanged",
    "GameSetup": {"RequiresNewGame": False, "SafeToRemove": True, "Multiplayer": True, "Campaign": True},
    "Dependencies": {"Require": ["cheat-keybinds-serp"],
                     "LoadAfter": ["*", "serp-cheat-shorttext-vadim", "serp-cheat-notifications-vadim"]},
    "Category": {"English": "UI"},
    "ModName": {"English": "Serp Character Notification Test"},
    "Description": {"English": "Test: cheat #13 as a CharacterNotification (advisor portrait) with its full text, one popup."},
    "CreatorName": "vadim",
}
open(os.path.join(BASE, "modinfo.json"), "w", encoding="utf-8", newline="\n").write(
    json.dumps(modinfo, ensure_ascii=False, indent=2) + "\n")

# ---- validate: serp -> (nothing else) -> ours
os.makedirs(SIM, exist_ok=True)
root = ET.Element("AssetList")
grp = ET.SubElement(ET.SubElement(root, "Groups"), "Group")
assets = ET.SubElement(grp, "Assets")
for a in ET.parse(VAN).getroot().iter("Asset"):
    if (a.findtext("Values/Standard/GUID") or "").strip() in {"31973", "2001271"}:
        assets.append(a)
ET.ElementTree(root).write(os.path.join(SIM, "in.xml"), encoding="utf-8", xml_declaration=True)


def inner(p):
    s = open(p, encoding="utf-8").read()
    s = re.sub(r"^\s*<\?xml[^>]*\?>", "", s)
    s = re.sub(r"^\s*<ModOps>", "", s)
    s = re.sub(r"</ModOps>\s*$", "", s)
    return s


patch = inner(SERP) + "\n" + inner(os.path.join(BASE, "data", "base", "config", "export", "assets.xml"))
open(os.path.join(SIM, "p.xml"), "w", encoding="utf-8").write("<ModOps>\n" + patch + "\n</ModOps>\n")
r = subprocess.run([XT, "in.xml", "p.xml"], cwd=SIM, capture_output=True, text=True)
out = ET.parse(os.path.join(SIM, "patched.xml")).getroot()
for a in out.iter("Asset"):
    if (a.findtext("Values/Standard/GUID") or "").strip() == TRIG:
        n = a.find(".//Notification")
        print("template :", n.findtext("Template"))
        print("values   :", [c.tag for c in n.find("Values")])
        print("profile  :", n.findtext("Values/CharacterNotification/Profile"))
        print("body     :", n.findtext("Values/BaseNotification/NotificationText"))
        print("actions  :", len(a.findall("Values/Trigger/TriggerActions/Item")))
