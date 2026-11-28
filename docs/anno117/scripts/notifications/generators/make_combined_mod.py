import os, re, json, shutil, subprocess, xml.etree.ElementTree as ET

SERP_DIR = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\mods\Cheat Keybinds (Serp)"
BASE = r"C:\Users\vadim\Desktop\IslandEditor-Old\mods\serp-cheat-keybinds-notifications"
SERP = os.path.join(SERP_DIR, "data", "base", "config", "export", "assets.xml")
TEXTS = os.path.join(SERP_DIR, "data", "base", "config", "gui", "texts_german.xml")
VAN = r"C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\assets.xml"
XT = r"C:\Users\vadim\Downloads\ModTool_5.55\ModTool\bin\xmltest.exe"
SIM = r"C:\Users\vadim\AppData\Local\Temp\opencode\xsim22"

NOTIF = "/Values/Trigger/TriggerActions/Item/TriggerAction/Values/ActionNotification/Notification"
ANCHOR = "31973"
PT_TEMPLATE = "Participant Narrative Character (Can Not Own Objects)"

CHEATS = [
    ("1500001201", "1500001221", "Muenzen", "38172"),
    ("1500001202", "1500001222", "Alle Gueter", "501934"),
    ("1500001203", "1500001223", "Arbeitskraefte", "38966"),
    ("1500001204", "1500001224", "Bauen ohne Materialpruefung", "500271"),
    ("1500001205", "1500001225", "Ausbauen ohne Voraussetzungen", "29282"),
    ("1500001206", "1500001226", "Fabrik-Fruchtbarkeit", "151458"),
    ("1500001207", "1500001227", "Schiff/Einheit fertigstellen", "501372"),
    ("1500001208", "1500001228", "Monument-Bauphase", "501377"),
    ("1500001209", "1500001229", "Forschung abschliessen/abbrechen", "126203"),
    ("1500001210", "1500001230", "Alle Forschung", "37766"),
    ("1500001211", "1500001231", "Zufaellige Items", "68768"),
    ("1500001212", "1500001232", "Fremdes Objekt/Insel uebernehmen", "501358"),
    ("1500001252", "1500001254", "Kaiserruf", "501355"),
    ("1500001253", "1500001255", "Diplomatie-Cooldowns", "501369"),
]

FAILURES = [("1500001213", "1500001243"), ("1500001214", "1500001244")]
FAILURES += [("15000012%02d" % (60 + i), "15000012%02d" % (80 + i)) for i in range(14)]
FAIL_ICON = ("1500001415", "501362", "Warnung")

van = ET.parse(VAN).getroot()
icons = {}
for a in van.iter("Asset"):
    st = a.find("Values/Standard")
    if st is None:
        continue
    g = (st.findtext("GUID") or "").strip()
    if g:
        icons[g] = (st.findtext("IconFilename") or "").strip()


def icon_path(g):
    p = icons.get(g, "")
    assert p, "icon %s has no IconFilename" % g
    return p


entries = list(CHEATS) + [(None, None, FAIL_ICON[2], FAIL_ICON[1])]

x = ["", "  <!-- ================================================================ -->",
     "  <!-- Character notifications: every cheat notification of this mod is a",
     "       CharacterNotification popup with the full text and the cheat's icon in the",
     "       portrait slot (2D Portrait asset, no 3D character id). No RewardList,",
     "       so there is no '+1' row. -->",
     "  <!-- ================================================================ -->", ""]

x.append("  <!-- ---- icon portraits (2D) ---- -->")
x.append("")
for i, (trig, txt, lab, ic) in enumerate(entries):
    pg = str(1500001401 + i)
    x += ['  <ModOp Type="addNextSibling" GUID="%s">' % ANCHOR,
          "    <Asset>", "      <Template>Portrait</Template>", "      <Values>",
          "        <Standard>",
          "          <GUID>%s</GUID>" % pg,
          "          <Name>Cheat Icon Portrait %02d (%s)</Name>" % (i + 1, lab),
          "          <IconFilename>%s</IconFilename>" % icon_path(ic),
          "        </Standard>",
          "        <Portrait />",
          "        <Object><Variations /></Object>",
          "        <Locked><DefaultLockedState>1</DefaultLockedState><VisibleWhenLocked>1</VisibleWhenLocked></Locked>",
          "        <OwnershipLostReplacement />",
          "      </Values>", "    </Asset>", "  </ModOp>", ""]

x.append("  <!-- ---- participants used as notification Profile ---- -->")
x.append("")
for i, (trig, txt, lab, ic) in enumerate(entries):
    pg = str(1500001401 + i)
    ptg = str(1500001451 + i)
    x += ['  <ModOp Type="addNextSibling" GUID="%s">' % ANCHOR,
          "    <Asset>", "      <Template>%s</Template>" % PT_TEMPLATE, "      <Values>",
          "        <Standard>",
          "          <GUID>%s</GUID>" % ptg,
          "          <Name>Cheat Icon Participant %02d (%s)</Name>" % (i + 1, lab),
          "          <IconFilename>%s</IconFilename>" % icon_path(ic),
          "        </Standard>",
          "        <Text />",
          "        <Participant>",
          "          <Portrait>%s</Portrait>" % pg,
          "          <CompanyIcon>152645</CompanyIcon>",
          "          <DefaultColor>91314</DefaultColor>",
          "        </Participant>",
          "        <ParticipantMessageObject />",
          "        <Locked />",
          "      </Values>", "    </Asset>", "  </ModOp>", ""]


def block(trig, profile):
    return ['  <!-- %s -->' % trig,
            '  <ModOp Type="replace" GUID="%s" Path="%s/Template">' % (trig, NOTIF),
            "    <Template>CharacterNotification</Template>", "  </ModOp>",
            '  <ModOp Type="replace" GUID="%s" Path="%s/Values/SideNotification">' % (trig, NOTIF),
            "    <CharacterNotification>",
            "      <Profile>%s</Profile>" % profile,
            "      <IsArchivable>0</IsArchivable>",
            "    </CharacterNotification>", "  </ModOp>", ""]


x.append("  <!-- ---- notifications ---- -->")
x.append("")
for i, (trig, txt, lab, ic) in enumerate(CHEATS):
    x += block(trig, str(1500001451 + i))
for trig, txt in FAILURES:
    x += block(trig, "1500001465")

ours = "\n".join(x)

# ---------------------------------------------------------------- merge with Serp
serp_inner = open(SERP, encoding="utf-8").read()
serp_inner = re.sub(r"^\s*<\?xml[^>]*\?>", "", serp_inner)
serp_inner = re.sub(r"^\s*<ModOps>", "", serp_inner)
serp_inner = re.sub(r"</ModOps>\s*$", "", serp_inner)

combined = ('<?xml version="1.0" encoding="utf-8"?>\n'
            "<ModOps>\n"
            "  <!-- ================================================================ -->\n"
            "  <!-- Part 1: 'Cheat Keybinds (Serp)' 1.14.0 by Serp - unchanged.       -->\n"
            "  <!-- Part 2: character notifications (vadim) - appended below.           -->\n"
            "  <!-- ================================================================ -->\n"
            + serp_inner + "\n" + ours + "\n</ModOps>\n")

# ---------------------------------------------------------------- repo layout
if os.path.isdir(BASE):
    shutil.rmtree(BASE)
for sub in (r"data\base\config\export", r"data\base\config\gui"):
    os.makedirs(os.path.join(BASE, sub), exist_ok=True)

shutil.copy2(os.path.join(SERP_DIR, "data", "cheatkeybinds_serp.lua"),
             os.path.join(BASE, "data", "cheatkeybinds_serp.lua"))
for f in os.listdir(os.path.join(SERP_DIR, "data", "base", "config", "gui")):
    shutil.copy2(os.path.join(SERP_DIR, "data", "base", "config", "gui", f),
                 os.path.join(BASE, "data", "base", "config", "gui", f))
for f in ("Cheat_Keybinds_Serp.png", "ReadMe.txt"):
    shutil.copy2(os.path.join(SERP_DIR, f), os.path.join(BASE, f))

open(os.path.join(BASE, "data", "base", "config", "export", "assets.xml"), "w",
     encoding="utf-8", newline="\n").write(combined)

modinfo = {
    "Version": "2.0.0",
    "ModID": "serp-cheat-keybinds-notifications-vadim",
    "Anno": 8,
    "Dependencies": {"Optional": ["console-ubi"], "LoadAfter": ["*"],
                     "Deprecate": ["cheat-keybinds-serp",
                                   "serp-cheat-notifications-vadim",
                                   "serp-cheat-shorttext-vadim",
                                   "serp-chain-test-vadim",
                                   "serp-banner-test-vadim",
                                   "serp-characternotif-test-vadim"]},
    "Category": {"English": "Cheat"},
    "ModName": {"English": "Cheat Keybinds (Serp) with Character Notifications"},
    "Description": {"English": "Cheat Keybinds (Serp) 1.14.0 by Serp, with every cheat notification rendered as a CharacterNotification popup: full text in one window, the cheat's icon in the portrait slot, no '+1' row. Single mod - no separate add-on needed."},
    "Difficulty": "cheat",
    "GameSetup": {"RequiresNewGame": False, "SafeToRemove": True, "Multiplayer": True, "Campaign": True},
    "Scripts": {"Modules": ["data/cheatkeybinds_serp.lua"],
                "Init": 'CheatKeybinds_Serp = require("cheatkeybinds_serp")',
                "Load": "CheatKeybinds_Serp.GameLoaded()",
                "Unload": "CheatKeybinds_Serp.GameUnloaded()"},
    "CreatorName": "vadim (base mod by Serp)",
}
open(os.path.join(BASE, "modinfo.json"), "w", encoding="utf-8", newline="\n").write(
    json.dumps(modinfo, ensure_ascii=False, indent=2) + "\n")

# ---------------------------------------------------------------- validation (one file only)
os.makedirs(SIM, exist_ok=True)
root = ET.Element("AssetList")
grp = ET.SubElement(ET.SubElement(root, "Groups"), "Group")
assets = ET.SubElement(grp, "Assets")
for a in van.iter("Asset"):
    if (a.findtext("Values/Standard/GUID") or "").strip() in {ANCHOR, "2001271"}:
        assets.append(a)
ET.ElementTree(root).write(os.path.join(SIM, "in.xml"), encoding="utf-8", xml_declaration=True)
open(os.path.join(SIM, "p.xml"), "w", encoding="utf-8").write(combined)

r = subprocess.run([XT, "in.xml", "p.xml"], cwd=SIM, capture_output=True, text=True)
if not os.path.exists(os.path.join(SIM, "patched.xml")):
    print("xmltest failed:", r.stdout, r.stderr)
    raise SystemExit(1)

texts = {}
for e in ET.parse(TEXTS).getroot().iter("Text"):
    i, v = e.find("LineId"), e.find("Text")
    if i is not None and v is not None and v.text:
        texts[i.text.strip()] = v.text

out = ET.parse(os.path.join(SIM, "patched.xml")).getroot()
by_guid = {}
for a in out.iter("Asset"):
    g = (a.findtext("Values/Standard/GUID") or "").strip()
    if g:
        by_guid[g] = a

print("assets after patch:", len(by_guid))
EXPECT = [(t, x, lab, ic, 1500001401 + i, 1500001451 + i)
          for i, (t, x, lab, ic) in enumerate(CHEATS)]
EXPECT += [(t, x, "Warnung", FAIL_ICON[1], 1500001415, 1500001465) for t, x in FAILURES]

bad = 0
for trig, txt, lab, ic, pg, ptg in EXPECT:
    n = by_guid.get(trig)
    errs = []
    if n is None:
        errs.append("trigger missing")
    else:
        nt = n.find(".//Notification")
        if nt.findtext("Template") != "CharacterNotification":
            errs.append("template %s" % nt.findtext("Template"))
        if nt.findtext("Values/CharacterNotification/Profile") != str(ptg):
            errs.append("profile")
        if nt.findtext("Values/CharacterNotification/IsArchivable") != "0":
            errs.append("IsArchivable")
        if nt.findtext("Values/BaseNotification/NotificationText") != txt:
            errs.append("body")
        if nt.findall("Values/CharacterNotification/RewardList"):
            errs.append("RewardList")
    a = by_guid.get(str(pg))
    if a is None or (a.findtext("Values/Standard/IconFilename") or "") != icon_path(ic):
        errs.append("portrait")
    b = by_guid.get(str(ptg))
    if b is None or (b.findtext("Values/Participant/Portrait") or "").strip() != str(pg):
        errs.append("participant")
    bad += 1 if errs else 0
    print("%s %s %-36s body %3d %s" % ("PASS" if not errs else "FAIL", trig, lab,
                                       len(texts.get(txt, "")), "" if not errs else "<< " + ",".join(errs)))

# the cheat Lua and keybinds must still be there: check a few Serp-specific results
binds = [a for a in out.iter("Asset") if (a.findtext("Values/Standard/GUID") or "").strip() == "2001271"]
print("shortcut config assets:", len(binds))
print("triggers found:", len([g for g in by_guid if g.startswith("15000012") and len(g) == 10]))
print("FAILURES:", bad)
