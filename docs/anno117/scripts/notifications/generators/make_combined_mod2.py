import os, re, json, shutil, subprocess, xml.etree.ElementTree as ET
from xml.sax.saxutils import escape

SERP_DIR = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\mods\-Cheat Keybinds (Serp)"
BASE = r"C:\Users\vadim\Desktop\IslandEditor-Old\mods\serp-cheat-keybinds-notifications"
SERP = os.path.join(SERP_DIR, "data", "base", "config", "export", "assets.xml")
GUISRC = os.path.join(SERP_DIR, "data", "base", "config", "gui")
VAN = r"C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\assets.xml"
XT = r"C:\Users\vadim\Downloads\ModTool_5.55\ModTool\bin\xmltest.exe"
SIM = r"C:\Users\vadim\AppData\Local\Temp\opencode\xsim23"

NOTIF = "/Values/Trigger/TriggerActions/Item/TriggerAction/Values/ActionNotification/Notification"
ANCHOR = "31973"
PT_TEMPLATE = "Participant Narrative Character (Can Not Own Objects)"
NEWTEXT = 1500003001          # 1500003001..1500003030

CHEATS = [
    ("1500001201", "1500001221", "Muenzen", "coins"),
    ("1500001202", "1500001222", "Alle Gueter", "goods"),
    ("1500001203", "1500001223", "Arbeitskraefte", "workforce"),
    ("1500001204", "1500001224", "Bauen ohne Materialpruefung", "build"),
    ("1500001205", "1500001225", "Ausbauen ohne Voraussetzungen", "upgrade"),
    ("1500001206", "1500001226", "Fabrik-Fruchtbarkeit", "fertility"),
    ("1500001207", "1500001227", "Schiff/Einheit fertigstellen", "ship"),
    ("1500001208", "1500001228", "Monument-Bauphase", "monument"),
    ("1500001209", "1500001229", "Forschung abschliessen/abbrechen", "research"),
    ("1500001210", "1500001230", "Alle Forschung", "researchall"),
    ("1500001211", "1500001231", "Zufaellige Items", "items"),
    ("1500001212", "1500001232", "Fremdes Objekt/Insel uebernehmen", "takeover"),
    ("1500001252", "1500001254", "Kaiserruf", "emperor"),
    ("1500001253", "1500001255", "Diplomatie-Cooldowns", "diplomacy"),
]

# trigger, text, profile-participant index (-1 = warning)
FAILURES = [
    ("1500001213", "1500001243", -1),   # requirement missing
    ("1500001214", "1500001244", -1),   # cheat failed, see log
    ("1500001260", "1500001280", 1),    # goods: choose own island
    ("1500001261", "1500001281", 2),    # workforce: choose own island
    ("1500001262", "1500001282", 10),   # items: choose own island
    ("1500001263", "1500001283", -1),   # no object selected
    ("1500001264", "1500001284", 5),    # fertility: choose factory
    ("1500001265", "1500001285", 6),    # recruitment: choose shipyard
    ("1500001266", "1500001286", 7),    # monument: choose monument
    ("1500001267", "1500001287", -1),   # foreign object selected
    ("1500001268", "1500001288", 8),    # research queue empty
    ("1500001269", "1500001289", 11),   # takeover: choose foreign object
    ("1500001270", "1500001290", -1),   # no own player active
    ("1500001271", "1500001291", 12),   # emperor: no emperor active
    ("1500001272", "1500001292", 13),   # diplomacy unavailable
    ("1500001273", "1500001293", 2),    # workforce unavailable
]
FAIL_ICON = ("warning", "Warnung")

van = ET.parse(VAN).getroot()
icons = {}
for a in van.iter("Asset"):
    st = a.find("Values/Standard")
    if st is None:
        continue
    g = (st.findtext("GUID") or "").strip()
    if g:
        icons[g] = (st.findtext("IconFilename") or "").strip()


def icon_path(key):
    return "data/ui/cheatnotifications/icons/%s.png" % key


WORK = r"C:\Users\vadim\AppData\Local\Temp\opencode\icons"   # texconv output of the stock icons


def build_icons(keys):
    """Frame the stock icon art inside a 512x512 transparent canvas (68% content).

    The popup draws the 2D portrait quad larger than the medallion frame, so an
    1:1 icon spills over the frame. Same reason vanilla 2D portraits are painted
    with the subject inside the circle.
    """
    from PIL import Image
    outdir = os.path.join(BASE, "data", "ui", "cheatnotifications", "icons")
    os.makedirs(outdir, exist_ok=True)
    for key in keys:
        src = os.path.join(WORK, key + ".png")
        im = Image.open(src).convert("RGBA")
        bbox = im.getchannel("A").getbbox()
        if bbox:
            im = im.crop(bbox)
        scale = int(512 * 0.68) / max(im.size)
        im = im.resize((max(1, round(im.width * scale)), max(1, round(im.height * scale))), Image.LANCZOS)
        canvas = Image.new("RGBA", (512, 512), (0, 0, 0, 0))
        canvas.paste(im, ((512 - im.width) // 2, (512 - im.height) // 2), im)
        canvas.save(os.path.join(outdir, key + ".png"), "PNG", optimize=True)


entries = [(t, x, lab, ic) for t, x, lab, ic in CHEATS] + [(None, None, FAIL_ICON[1], FAIL_ICON[0])]
TEXTS = [(t, x) for t, x, _, _ in CHEATS] + [(t, x) for t, x, _ in FAILURES]

# ---------------------------------------------------------------- icon assets
x = ["", "  <!-- ================================================================ -->",
     "  <!-- Part 2 (vadim): character notifications.                             -->",
     "  <!-- Every cheat notification becomes a CharacterNotification popup:      -->",
     "  <!-- full text in one window, the cheat's icon in the portrait slot,      -->",
     "  <!-- no '+1' row. The effect line is bold (new text ids 1500003001-30).   -->",
     "  <!-- ================================================================ -->", ""]
x.append("  <!-- icon portraits (2D) -->")
x.append("")
for i, (trig, txt, lab, ic) in enumerate(entries):
    pg = str(1500001401 + i)
    x += ['  <ModOp Type="addNextSibling" GUID="%s">' % ANCHOR,
          "    <Asset>", "      <Template>Portrait</Template>", "      <Values>", "        <Standard>",
          "          <GUID>%s</GUID>" % pg,
          "          <Name>Cheat Icon Portrait %02d (%s)</Name>" % (i + 1, lab),
          "          <IconFilename>%s</IconFilename>" % icon_path(ic),
          "        </Standard>", "        <Portrait />", "        <Object><Variations /></Object>",
          "        <Locked><DefaultLockedState>1</DefaultLockedState><VisibleWhenLocked>1</VisibleWhenLocked></Locked>",
          "        <OwnershipLostReplacement />", "      </Values>", "    </Asset>", "  </ModOp>", ""]

x.append("  <!-- participants used as notification Profile -->")
x.append("")
for i, (trig, txt, lab, ic) in enumerate(entries):
    pg = str(1500001401 + i)
    ptg = str(1500001451 + i)
    x += ['  <ModOp Type="addNextSibling" GUID="%s">' % ANCHOR,
          "    <Asset>", "      <Template>%s</Template>" % PT_TEMPLATE, "      <Values>", "        <Standard>",
          "          <GUID>%s</GUID>" % ptg,
          "          <Name>Cheat Icon Participant %02d (%s)</Name>" % (i + 1, lab),
          "          <IconFilename>%s</IconFilename>" % icon_path(ic),
          "        </Standard>", "        <Text />", "        <Participant>",
          "          <Portrait>%s</Portrait>" % pg,
          "          <CompanyIcon>152645</CompanyIcon>", "          <DefaultColor>91314</DefaultColor>",
          "        </Participant>", "        <ParticipantMessageObject />", "        <Locked />",
          "      </Values>", "    </Asset>", "  </ModOp>", ""]


def block(trig, profile, text):
    return ['  <!-- %s -->' % trig,
            '  <ModOp Type="replace" GUID="%s" Path="%s/Template">' % (trig, NOTIF),
            "    <Template>CharacterNotification</Template>", "  </ModOp>",
            '  <ModOp Type="replace" GUID="%s" Path="%s/Values/SideNotification">' % (trig, NOTIF),
            "    <CharacterNotification>",
            "      <Profile>%s</Profile>" % profile,
            "      <IsArchivable>0</IsArchivable>",
            "    </CharacterNotification>", "  </ModOp>",
            '  <ModOp Type="replace" GUID="%s" Path="%s/Values/BaseNotification/NotificationText">' % (trig, NOTIF),
            "    <NotificationText>%s</NotificationText>" % text, "  </ModOp>", ""]


x.append("  <!-- notifications -->")
x.append("")
for i, (trig, txt, lab, ic) in enumerate(CHEATS):
    x += block(trig, str(1500001451 + i), str(NEWTEXT + i))
for j, (trig, txt, prof) in enumerate(FAILURES):
    prof_g = str(1500001451 + prof) if prof >= 0 else "1500001465"
    x += block(trig, prof_g, str(NEWTEXT + len(CHEATS) + j))
ours = "\n".join(x)

# ---------------------------------------------------------------- merge
serp_inner = open(SERP, encoding="utf-8").read()
serp_inner = re.sub(r"^\s*<\?xml[^>]*\?>", "", serp_inner)
serp_inner = re.sub(r"^\s*<ModOps>", "", serp_inner)
serp_inner = re.sub(r"</ModOps>\s*$", "", serp_inner)
combined = ('<?xml version="1.0" encoding="utf-8"?>\n<ModOps>\n'
            "  <!-- Part 1: 'Cheat Keybinds (Serp)' 1.14.0 by Serp - unchanged. -->\n"
            "  <!-- Part 2: character notifications (vadim) - appended below.      -->\n"
            + serp_inner + "\n" + ours + "\n</ModOps>\n")

# hard XML check: comments must not contain '--' and the document must parse
_bad_comments = [c for c in re.findall(r"<!--(.*?)-->", combined, re.S) if "--" in c]
assert not _bad_comments, _bad_comments
ET.fromstring(combined)

# ---------------------------------------------------------------- texts
def split_bold(text):
    """'effect\\ndetails' -> '<b>effect</b>\\ndetails' (markup is escaped later)."""
    parts = text.split("\n", 1)
    head = parts[0].strip()
    rest = parts[1] if len(parts) > 1 else ""
    return "<b>%s</b>" % head + (("\n" + rest) if rest else "")


text_blocks = {}
for fname in sorted(os.listdir(GUISRC)):
    if not fname.startswith("texts_") or not fname.endswith(".xml"):
        continue
    path = os.path.join(GUISRC, fname)
    src = {e.findtext("LineId"): e.findtext("Text")
           for e in ET.parse(path).getroot().iter("Text")}
    lines = []
    for i, (trig, tid) in enumerate(TEXTS):
        val = src.get(tid)
        assert val, "%s: missing text %s" % (fname, tid)
        assert "\n" in val, "%s: %s has no second line" % (fname, tid)
        lines.append((NEWTEXT + i, split_bold(val)))
    body = ['  <ModOp Add="/TextExport/Texts[1]">']
    for lid, val in lines:
        body.append("    <Text>")
        body.append("      <LineId>%d</LineId>" % lid)
        body.append("      <Text>%s</Text>" % escape(val))
        body.append("    </Text>")
    body.append("  </ModOp>")
    text_blocks[fname] = "\n".join(body)

# ---------------------------------------------------------------- write repo
if os.path.isdir(BASE):
    shutil.rmtree(BASE)
for sub in (r"data\base\config\export", r"data\base\config\gui"):
    os.makedirs(os.path.join(BASE, sub), exist_ok=True)
build_icons([e[3] for e in entries])
shutil.copy2(os.path.join(SERP_DIR, "data", "cheatkeybinds_serp.lua"),
             os.path.join(BASE, "data", "cheatkeybinds_serp.lua"))
for f in ("Cheat_Keybinds_Serp.png", "ReadMe.txt"):
    shutil.copy2(os.path.join(SERP_DIR, f), os.path.join(BASE, f))

for fname, blk in text_blocks.items():
    s = open(os.path.join(GUISRC, fname), encoding="utf-8").read()
    s = re.sub(r"</ModOps>\s*$", blk + "\n</ModOps>\n", s)
    open(os.path.join(BASE, "data", "base", "config", "gui", fname), "w",
         encoding="utf-8", newline="\n").write(s)

open(os.path.join(BASE, "data", "base", "config", "export", "assets.xml"), "w",
     encoding="utf-8", newline="\n").write(combined)

modinfo = {
    "Version": "2.2.0",
    "ModID": "serp-cheat-keybinds-notifications-vadim",
    "Anno": 8,
    "Dependencies": {"Optional": ["console-ubi"], "LoadAfter": ["*"],
                     "Deprecate": ["cheat-keybinds-serp", "serp-cheat-notifications-vadim",
                                   "serp-cheat-shorttext-vadim", "serp-chain-test-vadim",
                                   "serp-banner-test-vadim", "serp-characternotif-test-vadim"]},
    "Category": {"English": "Cheat"},
    "ModName": {"English": "Cheat Keybinds (Serp) with Character Notifications"},
    "Description": {"English": "Cheat Keybinds (Serp) by Serp, with every cheat notification rendered as a CharacterNotification popup: full text in one window, the cheat's icon in the portrait slot, bold effect line, no '+1' row. Single mod."},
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

# ---------------------------------------------------------------- validation
os.makedirs(SIM, exist_ok=True)
root = ET.Element("AssetList")
grp = ET.SubElement(ET.SubElement(root, "Groups"), "Group")
assets = ET.SubElement(grp, "Assets")
for a in van.iter("Asset"):
    if (a.findtext("Values/Standard/GUID") or "").strip() in {ANCHOR, "2001271"}:
        assets.append(a)
ET.ElementTree(root).write(os.path.join(SIM, "in.xml"), encoding="utf-8", xml_declaration=True)
open(os.path.join(SIM, "p.xml"), "w", encoding="utf-8").write(combined)
subprocess.run([XT, "in.xml", "p.xml"], cwd=SIM, capture_output=True, text=True)

out = ET.parse(os.path.join(SIM, "patched.xml")).getroot()
by_guid = {}
for a in out.iter("Asset"):
    g = (a.findtext("Values/Standard/GUID") or "").strip()
    if g:
        by_guid[g] = a

bad = 0
EXP = [(t, x, 1500001401 + i, 1500001451 + i, NEWTEXT + i) for i, (t, x) in enumerate(TEXTS[:len(CHEATS)])]
EXP += [(t, x, 1500001415, (1500001451 + p if p >= 0 else 1500001465), NEWTEXT + len(CHEATS) + j)
        for j, (t, x, p) in enumerate(FAILURES)]
for trig, txt, pg, ptg, nid in EXP:
    n = by_guid.get(trig)
    errs = []
    if n is None:
        errs.append("missing")
    else:
        nt = n.find(".//Notification")
        if nt.findtext("Template") != "CharacterNotification":
            errs.append("tpl")
        if nt.findtext("Values/CharacterNotification/Profile") != str(ptg):
            errs.append("profile")
        if nt.findtext("Values/BaseNotification/NotificationText") != str(nid):
            errs.append("text %s" % nt.findtext("Values/BaseNotification/NotificationText"))
        if nt.findall("Values/CharacterNotification/RewardList"):
            errs.append("reward")
    bad += 1 if errs else 0
    print("%s %s -> profile %s text %s %s" % ("PASS" if not errs else "FAIL", trig, ptg, nid, errs))

print("FAILURES:", bad)

# text output check
for fname in ("texts_english.xml", "texts_german.xml"):
    p = os.path.join(BASE, "data", "base", "config", "gui", fname)
    tx = {e.findtext("LineId"): e.findtext("Text") for e in ET.parse(p).getroot().iter("Text")}
    print(fname, "entries:", len(tx), "| sample:", repr(tx[str(NEWTEXT)][:90]))
