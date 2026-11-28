import os, re, json, subprocess, xml.etree.ElementTree as ET

BASE = r"C:\Users\vadim\Desktop\IslandEditor-Old\mods\serp-cheat-characternotif"
M = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\mods"
SERP = M + r"\Cheat Keybinds (Serp)\data\base\config\export\assets.xml"
TEXTS = M + r"\Cheat Keybinds (Serp)\data\base\config\gui\texts_german.xml"
VAN = r"C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\assets.xml"
XT = r"C:\Users\vadim\Downloads\ModTool_5.55\ModTool\bin\xmltest.exe"
SIM = r"C:\Users\vadim\AppData\Local\Temp\opencode\xsim20"

NOTIF = "/Values/Trigger/TriggerActions/Item/TriggerAction/Values/ActionNotification/Notification"
PROFILE = "42060"     # Profile_MASTER_Humans - Participant with no Portrait (no 3D face)

# trigger GUID, text id, reward icon GUID (None = no reward row), label
CHEATS = [
    ("1500001201", "1500001221", "38172",  "Muenzen"),
    ("1500001202", "1500001222", "501934", "Alle Gueter"),
    ("1500001203", "1500001223", "501374", "Arbeitskraefte"),
    ("1500001204", "1500001224", "501844", "Bauen ohne Materialpruefung"),
    ("1500001205", "1500001225", "501379", "Ausbauen ohne Voraussetzungen"),
    ("1500001206", "1500001226", "151458", "Fabrik-Fruchtbarkeit"),
    ("1500001207", "1500001227", "501372", "Schiff/Einheit fertigstellen"),
    ("1500001208", "1500001228", "501377", "Monument-Bauphase"),
    ("1500001209", "1500001229", "126203", "Forschung abschliessen/abbrechen"),
    ("1500001210", "1500001230", "37766",  "Alle Forschung"),
    ("1500001211", "1500001231", "68768",  "Zufaellige Items"),
    ("1500001212", "1500001232", "501358", "Fremdes Objekt/Insel uebernehmen"),
    ("1500001252", "1500001254", "501355", "Kaiserruf"),
    ("1500001253", "1500001255", "501369", "Diplomatie-Cooldowns"),
]

FAILURES = [
    ("1500001213", "1500001243"),
    ("1500001214", "1500001244"),
    ("1500001260", "1500001280"),
    ("1500001261", "1500001281"),
    ("1500001262", "1500001282"),
    ("1500001263", "1500001283"),
    ("1500001264", "1500001284"),
    ("1500001265", "1500001285"),
    ("1500001266", "1500001286"),
    ("1500001267", "1500001287"),
    ("1500001268", "1500001288"),
    ("1500001269", "1500001289"),
    ("1500001270", "1500001290"),
    ("1500001271", "1500001291"),
    ("1500001272", "1500001292"),
    ("1500001273", "1500001293"),
]

os.makedirs(os.path.join(BASE, "data", "base", "config", "export"), exist_ok=True)


def block(trig, icon):
    out = []
    out.append('  <!-- %s -->' % trig)
    out.append('  <ModOp Type="replace" GUID="%s" Path="%s/Template">' % (trig, NOTIF))
    out.append("    <Template>CharacterNotification</Template>")
    out.append("  </ModOp>")
    out.append('  <ModOp Type="replace" GUID="%s" Path="%s/Values/SideNotification">' % (trig, NOTIF))
    out.append("    <CharacterNotification>")
    out.append("      <Profile>%s</Profile>" % PROFILE)
    out.append("      <IsArchivable>0</IsArchivable>")
    if icon:
        out.append("      <RewardList>")
        out.append("        <Item>")
        out.append("          <IconAsset>%s</IconAsset>" % icon)
        out.append("          <Amount>1</Amount>")
        out.append("        </Item>")
        out.append("      </RewardList>")
    out.append("    </CharacterNotification>")
    out.append("  </ModOp>")
    out.append("")
    return out


x = ['<?xml version="1.0" encoding="utf-8"?>', "<ModOps>", "", "  <!--",
     "    serp-cheat-characternotif",
     "",
     "    Converts every notification of 'Cheat Keybinds (Serp)' from the 3-line",
     "    SideNotification toast to a CharacterNotification popup, so the complete",
     "    description text is shown in one window instead of being split.",
     "",
     "    14 cheat descriptions carry their own game icon in the popup's reward row;",
     "    the 16 failure messages carry no icon.",
     "",
     "    Profile 42060 = 'Profile_MASTER_Humans' (Participant, no Portrait): the popup",
     "    shows no 3D character face.  Body text is Serp's own text id, untouched.",
     "",
     "    Verified against assets.xml: CharacterNotification fields are exactly",
     "    Profile, NotificationTextGroupFemale, NotificationTextFemale, IsInvisible,",
     "    IsArchivable, RewardList - there is no icon field for the portrait slot.",
     "  -->", ""]

for trig, txt, icon, label in CHEATS:
    x += block(trig, icon)
for trig, txt in FAILURES:
    x += block(trig, None)

x += ["</ModOps>", ""]
open(os.path.join(BASE, "data", "base", "config", "export", "assets.xml"), "w",
     encoding="utf-8", newline="\n").write("\n".join(x))

modinfo = {
    "Anno": 8, "Version": "1.0.0", "ModID": "serp-cheat-characternotif-vadim",
    "Difficulty": "unchanged",
    "GameSetup": {"RequiresNewGame": False, "SafeToRemove": True, "Multiplayer": True, "Campaign": True},
    "Dependencies": {"Require": ["cheat-keybinds-serp"], "LoadAfter": ["*"],
                     "Deprecate": ["serp-cheat-notifications-vadim",
                                   "serp-cheat-shorttext-vadim",
                                   "serp-chain-test-vadim",
                                   "serp-banner-test-vadim",
                                   "serp-characternotif-test-vadim"]},
    "Category": {"English": "UI"},
    "ModName": {"English": "Serp Cheat Character Notifications"},
    "Description": {"English": "Every cheat notification becomes a CharacterNotification popup with the full text and a game icon, instead of a split 3-line toast."},
    "CreatorName": "vadim",
}
open(os.path.join(BASE, "modinfo.json"), "w", encoding="utf-8", newline="\n").write(
    json.dumps(modinfo, ensure_ascii=False, indent=2) + "\n")

# ---------------------------------------------------------------- validation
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

texts = {}
for e in ET.parse(TEXTS).getroot().iter("Text"):
    i, v = e.find("LineId"), e.find("Text")
    if i is not None and v is not None and v.text:
        texts[i.text.strip()] = v.text

out = ET.parse(os.path.join(SIM, "patched.xml")).getroot()
seen = {}
for a in out.iter("Asset"):
    g = (a.findtext("Values/Standard/GUID") or "").strip()
    n = a.find(".//Notification")
    if n is None:
        continue
    seen[g] = n

print("patched assets with a Notification:", len(seen))
bad = 0
for trig, txt, icon, label in CHEATS:
    n = seen.get(trig)
    tpl = n.findtext("Template")
    prof = n.findtext("Values/CharacterNotification/Profile")
    rewards = [(i.findtext("IconAsset"), i.findtext("Amount"))
               for i in n.findall("Values/CharacterNotification/RewardList/Item")]
    body = n.findtext("Values/BaseNotification/NotificationText")
    ok = (tpl == "CharacterNotification" and prof == PROFILE and body == txt
          and n.findtext("Values/CharacterNotification/IsArchivable") == "0"
          and rewards == [(icon, "1")])
    bad += 0 if ok else 1
    print("%s %s %-36s body %3d  icon %-7s %s" % (
        "PASS" if ok else "FAIL", trig, label, len(texts.get(body, "")), icon, rewards))
for trig, txt in FAILURES:
    n = seen.get(trig)
    tpl = n.findtext("Template")
    prof = n.findtext("Values/CharacterNotification/Profile")
    body = n.findtext("Values/BaseNotification/NotificationText")
    rewards = n.findall("Values/CharacterNotification/RewardList")
    ok = (tpl == "CharacterNotification" and prof == PROFILE and body == txt
          and n.findtext("Values/CharacterNotification/IsArchivable") == "0"
          and not rewards)
    bad += 0 if ok else 1
    print("%s %s FAILURE body %3d  %s" % ("PASS" if ok else "FAIL", trig, len(texts.get(body, "")), body))
print("FAILURES:", bad)
