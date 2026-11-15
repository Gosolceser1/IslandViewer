import os, re, json, subprocess, xml.etree.ElementTree as ET

BASE = r"C:\Users\vadim\Desktop\IslandEditor-Old\mods\serp-cheat-characternotif"
M = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\mods"
SERP = M + r"\Cheat Keybinds (Serp)\data\base\config\export\assets.xml"
TEXTS = M + r"\Cheat Keybinds (Serp)\data\base\config\gui\texts_german.xml"
VAN = r"C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\assets.xml"
XT = r"C:\Users\vadim\Downloads\ModTool_5.55\ModTool\bin\xmltest.exe"
SIM = r"C:\Users\vadim\AppData\Local\Temp\opencode\xsim21"

NOTIF = "/Values/Trigger/TriggerActions/Item/TriggerAction/Values/ActionNotification/Notification"
ANCHOR = "31973"          # vanilla asset used by Serp's own addNextSibling ModOps
PT_TEMPLATE = "Participant Narrative Character (Can Not Own Objects)"

# trigger, text id, label, icon asset GUID (IconFilename is read from that asset)
CHEATS = [
    ("1500001201", "1500001221", "Muenzen",                       "38172"),
    ("1500001202", "1500001222", "Alle Gueter",                   "501934"),
    ("1500001203", "1500001223", "Arbeitskraefte",                "38966"),
    ("1500001204", "1500001224", "Bauen ohne Materialpruefung",   "500271"),
    ("1500001205", "1500001225", "Ausbauen ohne Voraussetzungen", "29282"),
    ("1500001206", "1500001226", "Fabrik-Fruchtbarkeit",          "151458"),
    ("1500001207", "1500001227", "Schiff/Einheit fertigstellen",  "501372"),
    ("1500001208", "1500001228", "Monument-Bauphase",             "501377"),
    ("1500001209", "1500001229", "Forschung abschliessen/abbrechen", "126203"),
    ("1500001210", "1500001230", "Alle Forschung",                "37766"),
    ("1500001211", "1500001231", "Zufaellige Items",              "68768"),
    ("1500001212", "1500001232", "Fremdes Objekt/Insel uebernehmen", "501358"),
    ("1500001252", "1500001254", "Kaiserruf",                     "501355"),
    ("1500001253", "1500001255", "Diplomatie-Cooldowns",          "501369"),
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
FAIL_ICON = ("1500001415", "501362", "Warnung")   # warning icon for all failure messages

# ---------------------------------------------------------------- icon lookup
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
    assert p, "icon GUID %s has no IconFilename" % g
    return p


# ---------------------------------------------------------------- portraits/participants
# 1500001401..1415 portraits, 1500001451..1465 participants
entries = [(t, x, lab, ic) for t, x, lab, ic in CHEATS]
entries.append((None, None, FAIL_ICON[2], FAIL_ICON[1]))

x = ['<?xml version="1.0" encoding="utf-8"?>', "<ModOps>", "", "  <!--",
     "    serp-cheat-characternotif",
     "",
     "    Every notification of 'Cheat Keybinds (Serp)' becomes a CharacterNotification",
     "    popup showing the complete text.",
     "",
     "    The icon sits where the 3D character portrait used to be, not under the text:",
     "    a 2D portrait asset (Template 'Portrait', Standard/IconFilename = the cheat's",
     "    icon, no OasisCharacterId) referenced by a narrative participant. Vanilla does",
     "    the same with 'Unknown Character Portrait' 38676 - a 2D-only portrait.",
     "    No RewardList, so no '+1' row.",
     "",
     "    New assets: 15 portraits 1500001401-1415, 15 participants 1500001451-1465",
     "    (GUIDs inside the mod range 1,337,471,142-2,147,483,647).",
     "  -->", ""]

x.append("  <!-- ===================== icon portraits (2D) ===================== -->")
x.append("")
for i, (trig, txt, lab, ic) in enumerate(entries):
    pg = str(1500001401 + i)
    path = icon_path(ic)
    x += ['  <ModOp Type="addNextSibling" GUID="%s">' % ANCHOR,
          "    <Asset>",
          "      <Template>Portrait</Template>",
          "      <Values>",
          "        <Standard>",
          "          <GUID>%s</GUID>" % pg,
          "          <Name>Cheat Icon Portrait %02d (%s)</Name>" % (i + 1, lab),
          "          <IconFilename>%s</IconFilename>" % path,
          "        </Standard>",
          "        <Portrait />",
          "        <Object><Variations /></Object>",
          "        <Locked><DefaultLockedState>1</DefaultLockedState><VisibleWhenLocked>1</VisibleWhenLocked></Locked>",
          "        <OwnershipLostReplacement />",
          "      </Values>",
          "    </Asset>",
          "  </ModOp>", ""]

x.append("  <!-- ===================== participants (profile) ===================== -->")
x.append("")
for i, (trig, txt, lab, ic) in enumerate(entries):
    pg = str(1500001401 + i)
    ptg = str(1500001451 + i)
    path = icon_path(ic)
    x += ['  <ModOp Type="addNextSibling" GUID="%s">' % ANCHOR,
          "    <Asset>",
          "      <Template>%s</Template>" % PT_TEMPLATE,
          "      <Values>",
          "        <Standard>",
          "          <GUID>%s</GUID>" % ptg,
          "          <Name>Cheat Icon Participant %02d (%s)</Name>" % (i + 1, lab),
          "          <IconFilename>%s</IconFilename>" % path,
          "        </Standard>",
          "        <Text />",
          "        <Participant>",
          "          <Portrait>%s</Portrait>" % pg,
          "          <CompanyIcon>152645</CompanyIcon>",
          "          <DefaultColor>91314</DefaultColor>",
          "        </Participant>",
          "        <ParticipantMessageObject />",
          "        <Locked />",
          "      </Values>",
          "    </Asset>",
          "  </ModOp>", ""]

x.append("  <!-- ===================== notifications ===================== -->")
x.append("")


def block(trig, profile):
    return ['  <!-- %s -->' % trig,
            '  <ModOp Type="replace" GUID="%s" Path="%s/Template">' % (trig, NOTIF),
            "    <Template>CharacterNotification</Template>",
            "  </ModOp>",
            '  <ModOp Type="replace" GUID="%s" Path="%s/Values/SideNotification">' % (trig, NOTIF),
            "    <CharacterNotification>",
            "      <Profile>%s</Profile>" % profile,
            "      <IsArchivable>0</IsArchivable>",
            "    </CharacterNotification>",
            "  </ModOp>", ""]


for i, (trig, txt, lab, ic) in enumerate(CHEATS):
    x += block(trig, str(1500001451 + i))
for trig, txt in FAILURES:
    x += block(trig, "1500001465")
x += ["</ModOps>", ""]

os.makedirs(os.path.join(BASE, "data", "base", "config", "export"), exist_ok=True)
open(os.path.join(BASE, "data", "base", "config", "export", "assets.xml"), "w",
     encoding="utf-8", newline="\n").write("\n".join(x))

modinfo = {
    "Anno": 8, "Version": "2.0.0", "ModID": "serp-cheat-characternotif-vadim",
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
    "Description": {"English": "Every cheat notification becomes a CharacterNotification popup with the full text and the cheat's icon in the portrait slot (no face, no '+1' row)."},
    "CreatorName": "vadim",
}
open(os.path.join(BASE, "modinfo.json"), "w", encoding="utf-8", newline="\n").write(
    json.dumps(modinfo, ensure_ascii=False, indent=2) + "\n")

# ---------------------------------------------------------------- validation
os.makedirs(SIM, exist_ok=True)
root = ET.Element("AssetList")
grp = ET.SubElement(ET.SubElement(root, "Groups"), "Group")
assets = ET.SubElement(grp, "Assets")
for a in van.iter("Asset"):
    if (a.findtext("Values/Standard/GUID") or "").strip() in {ANCHOR, "2001271"}:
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

bad = 0
print("assets in patched.xml:", len(by_guid))

EXPECT = []
for i, (trig, txt, lab, ic) in enumerate(CHEATS):
    EXPECT.append((trig, txt, lab, ic, 1500001401 + i, 1500001451 + i))
for trig, txt in FAILURES:
    EXPECT.append((trig, txt, "Warnung", FAIL_ICON[1], 1500001415, 1500001465))

for trig, txt, lab, ic, pg, ptg in EXPECT:
    a = by_guid.get(str(pg))
    b = by_guid.get(str(ptg))
    n = by_guid.get(trig)
    errs = []
    if a is None or (a.findtext("Template") or "") != "Portrait":
        errs.append("portrait %s missing/wrong" % pg)
    else:
        if (a.findtext("Values/Standard/IconFilename") or "") != icon_path(ic):
            errs.append("portrait icon path")
        if (a.findtext("Values/Portrait/OasisCharacterId") or "").strip():
            errs.append("portrait has 3D id")
    if b is None or (b.findtext("Template") or "") != PT_TEMPLATE:
        errs.append("participant %s missing/wrong" % ptg)
    else:
        if (b.findtext("Values/Participant/Portrait") or "").strip() != str(pg):
            errs.append("participant portrait link")
        if (b.findtext("Values/Standard/IconFilename") or "") != icon_path(ic):
            errs.append("participant icon path")
    if n is None:
        errs.append("trigger missing")
    else:
        nt = n.find(".//Notification")
        body = nt.findtext("Values/BaseNotification/NotificationText")
        rew = nt.findall("Values/CharacterNotification/RewardList")
        if nt.findtext("Template") != "CharacterNotification":
            errs.append("template")
        if nt.findtext("Values/CharacterNotification/Profile") != str(ptg):
            errs.append("profile")
        if nt.findtext("Values/CharacterNotification/IsArchivable") != "0":
            errs.append("IsArchivable")
        if body != txt:
            errs.append("body %s != %s" % (body, txt))
        if rew:
            errs.append("unexpected RewardList")
    bad += 1 if errs else 0
    print("%s %s %-36s body %3d  icon %-7s -> portrait %s / profile %s%s" % (
        "PASS" if not errs else "FAIL", trig, lab, len(texts.get(txt, "")), ic, pg, ptg,
        "" if not errs else "  << " + ", ".join(errs)))

print("FAILURES:", bad)
