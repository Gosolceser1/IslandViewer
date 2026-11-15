import os, re, json, subprocess, xml.etree.ElementTree as ET

BASE = r"C:\Users\vadim\Desktop\IslandEditor-Old\mods\serp-characternotif-test"
M = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\mods"
SERP = M + r"\Cheat Keybinds (Serp)\data\base\config\export\assets.xml"
VAN = r"C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\assets.xml"
XT = r"C:\Users\vadim\Downloads\ModTool_5.55\ModTool\bin\xmltest.exe"
SIM = r"C:\Users\vadim\AppData\Local\Temp\opencode\xsim18"

TRIG = "1500001252"
NOTIF = "/Values/Trigger/TriggerActions/Item/TriggerAction/Values/ActionNotification/Notification"
PROFILE = "27075"
TEXT = "1500001254"
ICON = "501705"   # "Gear Icon"

os.makedirs(os.path.join(BASE, "data", "base", "config", "export"), exist_ok=True)

x = ['<?xml version="1.0" encoding="utf-8"?>', "<ModOps>", "",
     "  <!--",
     "    serp-characternotif-test  (cheat #13)",
     "",
     "    CharacterNotification with the advisor profile (27075) renders the full text.",
     "    Added: RewardList with 'Gear Icon' 501705 - the only icon slot a character",
     "    popup has (CCharacterNotificationPopup.GetCharacterNotificationRewards).",
     "  -->", "",
     '  <ModOp Type="replace" GUID="%s" Path="%s/Template">' % (TRIG, NOTIF),
     "    <Template>CharacterNotification</Template>", "  </ModOp>", "",
     '  <ModOp Type="replace" GUID="%s" Path="%s/Values/SideNotification">' % (TRIG, NOTIF),
     "    <CharacterNotification>",
     "      <Profile>%s</Profile>" % PROFILE,
     "      <RewardList>",
     "        <Item>",
     "          <IconAsset>%s</IconAsset>" % ICON,
     "          <Amount>1</Amount>",
     "        </Item>",
     "      </RewardList>",
     "    </CharacterNotification>",
     "  </ModOp>", "",
     '  <ModOp Type="replace" GUID="%s" Path="%s/Values/BaseNotification/NotificationText">' % (TRIG, NOTIF),
     "    <NotificationText>%s</NotificationText>" % TEXT,
     "  </ModOp>", "",
     "</ModOps>", ""]
open(os.path.join(BASE, "data", "base", "config", "export", "assets.xml"), "w",
     encoding="utf-8", newline="\n").write("\n".join(x))

modinfo = {
    "Anno": 8, "Version": "0.2.0", "ModID": "serp-characternotif-test-vadim",
    "Difficulty": "unchanged",
    "GameSetup": {"RequiresNewGame": False, "SafeToRemove": True, "Multiplayer": True, "Campaign": True},
    "Dependencies": {"Require": ["cheat-keybinds-serp"],
                     "LoadAfter": ["*", "serp-cheat-notifications-vadim", "serp-cheat-shorttext-vadim"]},
    "Category": {"English": "UI"},
    "ModName": {"English": "Serp Character Notification Test"},
    "Description": {"English": "Test: cheat #13 as CharacterNotification with the advisor portrait, full text and a gear icon in the reward row."},
    "CreatorName": "vadim",
}
open(os.path.join(BASE, "modinfo.json"), "w", encoding="utf-8", newline="\n").write(
    json.dumps(modinfo, ensure_ascii=False, indent=2) + "\n")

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
subprocess.run([XT, "in.xml", "p.xml"], cwd=SIM, capture_output=True, text=True)
out = ET.parse(os.path.join(SIM, "patched.xml")).getroot()
for a in out.iter("Asset"):
    if (a.findtext("Values/Standard/GUID") or "").strip() == TRIG:
        n = a.find(".//Notification")
        print("template:", n.findtext("Template"))
        print("profile :", n.findtext("Values/CharacterNotification/Profile"))
        print("rewards :", [(i.findtext("IconAsset"), i.findtext("Amount"))
                            for i in n.findall("Values/CharacterNotification/RewardList/Item")])
        print("body    :", n.findtext("Values/BaseNotification/NotificationText"))
