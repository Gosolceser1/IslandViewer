import os, re, json, shutil, subprocess, xml.etree.ElementTree as ET
from xml.sax.saxutils import escape

SERP_DIR = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\mods\-Cheat Keybinds (Serp)"
BASE = r"C:\Users\vadim\Desktop\IslandEditor-Old\mods\serp-cheat-keybinds-notifications"
SERP = os.path.join(SERP_DIR, "data", "base", "config", "export", "assets.xml")
GUISRC = os.path.join(SERP_DIR, "data", "base", "config", "gui")
LUA_SRC = os.path.join(SERP_DIR, "data", "cheatkeybinds_serp.lua")
VAN = r"C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\assets.xml"
XT = r"C:\Users\vadim\Downloads\ModTool_5.55\ModTool\bin\xmltest.exe"
SIM = r"C:\Users\vadim\AppData\Local\Temp\opencode\xsim24"
WORK = r"C:\Users\vadim\AppData\Local\Temp\opencode\icons"

NOTIF = "/Values/Trigger/TriggerActions/Item/TriggerAction/Values/ActionNotification/Notification"
ANCHOR = "31973"
PT_TEMPLATE = "Participant Narrative Character (Can Not Own Objects)"
TEXT_DESC = 1500003001        # 30 description texts
TEXT_CONF = 1500003101        # 28 confirmation texts (normal, alternative per cheat)
TRIG_CONF = 1500001601        # 28 confirmation triggers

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

FAILURES = [
    ("1500001213", "1500001243", -1),
    ("1500001214", "1500001244", -1),
    ("1500001260", "1500001280", 1),
    ("1500001261", "1500001281", 2),
    ("1500001262", "1500001282", 10),
    ("1500001263", "1500001283", -1),
    ("1500001264", "1500001284", 5),
    ("1500001265", "1500001285", 6),
    ("1500001266", "1500001286", 7),
    ("1500001267", "1500001287", -1),
    ("1500001268", "1500001288", 8),
    ("1500001269", "1500001289", 11),
    ("1500001270", "1500001290", -1),
    ("1500001271", "1500001291", 12),
    ("1500001272", "1500001292", 13),
    ("1500001273", "1500001293", 2),
]
FAIL_ICON = ("warning", "Warnung")

MARKER = {
    "texts_brazilian.xml": ("Executado.", "Executado (alternativa)."),
    "texts_english.xml": ("Executed.", "Executed (alternative)."),
    "texts_french.xml": ("Exécuté.", "Exécuté (alternative)."),
    "texts_german.xml": ("Ausgeführt.", "Ausgeführt (alternativ)."),
    "texts_italian.xml": ("Eseguito.", "Eseguito (alternativa)."),
    "texts_japanese.xml": ("実行しました。", "実行しました（代替）。"),
    "texts_korean.xml": ("실행되었습니다.", "실행되었습니다(대체)."),
    "texts_polish.xml": ("Wykonano.", "Wykonano (alternatywnie)."),
    "texts_russian.xml": ("Выполнено.", "Выполнено (альтернативно)."),
    "texts_simplified_chinese.xml": ("已执行。", "已执行（替代）。"),
    "texts_spanish.xml": ("Ejecutado.", "Ejecutado (alternativa)."),
    "texts_traditional_chinese.xml": ("已執行。", "已執行（替代）。"),
}


def icon_path(key):
    return "data/ui/cheatnotifications/icons/%s.png" % key


def build_icons(keys):
    from PIL import Image
    outdir = os.path.join(BASE, "data", "ui", "cheatnotifications", "icons")
    os.makedirs(outdir, exist_ok=True)
    for key in keys:
        im = Image.open(os.path.join(WORK, key + ".png")).convert("RGBA")
        bbox = im.getchannel("A").getbbox()
        if bbox:
            im = im.crop(bbox)
        scale = int(512 * 0.72) / max(im.size)
        im = im.resize((max(1, round(im.width * scale)), max(1, round(im.height * scale))), Image.LANCZOS)
        canvas = Image.new("RGBA", (512, 512), (0, 0, 0, 0))
        canvas.paste(im, ((512 - im.width) // 2, (512 - im.height) // 2), im)
        canvas.save(os.path.join(outdir, key + ".png"), "PNG", optimize=True)


entries = [(t, x, lab, key) for t, x, lab, key in CHEATS] + [(None, None, FAIL_ICON[1], FAIL_ICON[0])]

# ---------------------------------------------------------------- part 2 xml
x = ["", "  <!-- ================================================================ -->",
     "  <!-- Part 2 (vadim): character notifications.                             -->",
     "  <!-- Selection shows the description; execution shows a confirmation.     -->",
     "  <!-- ================================================================ -->", ""]

x.append("  <!-- icon portraits (2D) -->")
x.append("")
for i, (trig, txt, lab, key) in enumerate(entries):
    pg = str(1500001401 + i)
    x += ['  <ModOp Type="addNextSibling" GUID="%s">' % ANCHOR,
          "    <Asset>", "      <Template>Portrait</Template>", "      <Values>", "        <Standard>",
          "          <GUID>%s</GUID>" % pg,
          "          <Name>Cheat Icon Portrait %02d (%s)</Name>" % (i + 1, lab),
          "          <IconFilename>%s</IconFilename>" % icon_path(key),
          "        </Standard>", "        <Portrait />", "        <Object><Variations /></Object>",
          "        <Locked><DefaultLockedState>1</DefaultLockedState><VisibleWhenLocked>1</VisibleWhenLocked></Locked>",
          "        <OwnershipLostReplacement />", "      </Values>", "    </Asset>", "  </ModOp>", ""]

x.append("  <!-- participants used as notification Profile -->")
x.append("")
for i, (trig, txt, lab, key) in enumerate(entries):
    pg = str(1500001401 + i)
    ptg = str(1500001451 + i)
    x += ['  <ModOp Type="addNextSibling" GUID="%s">' % ANCHOR,
          "    <Asset>", "      <Template>%s</Template>" % PT_TEMPLATE, "      <Values>", "        <Standard>",
          "          <GUID>%s</GUID>" % ptg,
          "          <Name>Cheat Icon Participant %02d (%s)</Name>" % (i + 1, lab),
          "          <IconFilename>%s</IconFilename>" % icon_path(key),
          "        </Standard>", "        <Text />", "        <Participant>",
          "          <Portrait>%s</Portrait>" % pg,
          "          <CompanyIcon>152645</CompanyIcon>", "          <DefaultColor>91314</DefaultColor>",
          "        </Participant>", "        <ParticipantMessageObject />", "        <Locked />",
          "      </Values>", "    </Asset>", "  </ModOp>", ""]


def notification_values(profile, text):
    return [
        "              <CharacterNotification>",
        "                <Profile>%s</Profile>" % profile,
        "                <IsArchivable>0</IsArchivable>",
        "              </CharacterNotification>",
        "              <BaseNotification>",
        "                <NotificationText>%s</NotificationText>" % text,
        "                <NotificationTopic>Progress</NotificationTopic>",
        "                <NotificationPriority>-1</NotificationPriority>",
        "                <NotificationBlockingTime>0</NotificationBlockingTime>",
        "                <NotificationGroupBlockingTime>0</NotificationGroupBlockingTime>",
        "                <ReEnterQueueIfInterrupted>0</ReEnterQueueIfInterrupted>",
        "                <NotificationQueueTimeoutOverwrite>0</NotificationQueueTimeoutOverwrite>",
        "                <IsUnique>1</IsUnique>",
        "              </BaseNotification>",
        "              <NotificationSubtitle />",
    ]


x.append("  <!-- execution confirmations (normal / alternative) -->")
x.append("")
for i, (trig, txt, lab, key) in enumerate(CHEATS):
    profile = str(1500001451 + i)
    for d in (0, 1):
        tg = str(TRIG_CONF + 2 * i + d)
        tid = str(TEXT_CONF + 2 * i + d)
        x += ['  <ModOp Type="addNextSibling" GUID="%s">' % ANCHOR,
              "    <Asset>", "      <Template>Trigger</Template>", "      <Values>",
              "        <Standard>",
              "          <GUID>%s</GUID>" % tg,
              "          <Name>Cheat confirmation %d (%s)</Name>" % (i + 1, "normal" if d == 0 else "alternative"),
              "        </Standard>",
              "        <Trigger>",
              "          <TriggerCondition>",
              "            <Template>ConditionAlwaysTrue</Template>",
              "            <Values><Condition /><ConditionAlwaysTrue /></Values>",
              "          </TriggerCondition>",
              "          <TriggerActions><Item><TriggerAction>",
              "            <Template>ActionNotification</Template>",
              "            <Values><Action /><ActionNotification>",
              "              <Notification>",
              "                <Template>CharacterNotification</Template>",
              "                <Values>"] + notification_values(profile, tid) + [
              "              </Values>",
              "              </Notification>",
              "            </ActionNotification></Values>",
              "          </TriggerAction></Item></TriggerActions>",
              "        </Trigger>",
              "        <TriggerSetup><AutoRegisterTrigger>0</AutoRegisterTrigger><UsedBySecondParties>0</UsedBySecondParties></TriggerSetup>",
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


x.append("  <!-- selection descriptions -->")
x.append("")
for i, (trig, txt, lab, key) in enumerate(CHEATS):
    x += block(trig, str(1500001451 + i), str(TEXT_DESC + i))
for j, (trig, txt, prof) in enumerate(FAILURES):
    prof_g = str(1500001451 + prof) if prof >= 0 else "1500001465"
    x += block(trig, prof_g, str(TEXT_DESC + len(CHEATS) + j))
ours = "\n".join(x)

serp_inner = open(SERP, encoding="utf-8").read()
serp_inner = re.sub(r"^\s*<\?xml[^>]*\?>", "", serp_inner)
serp_inner = re.sub(r"^\s*<ModOps>", "", serp_inner)
serp_inner = re.sub(r"</ModOps>\s*$", "", serp_inner)
combined = ('<?xml version="1.0" encoding="utf-8"?>\n<ModOps>\n'
            "  <!-- Part 1: 'Cheat Keybinds (Serp)' 1.14.0 by Serp - unchanged. -->\n"
            "  <!-- Part 2: character notifications (vadim) - appended below.      -->\n"
            + serp_inner + "\n" + ours + "\n</ModOps>\n")

_bad = [c for c in re.findall(r"<!--(.*?)-->", combined, re.S) if "--" in c]
assert not _bad, _bad
ET.fromstring(combined)

# ---------------------------------------------------------------- texts
def bold_first(text):
    # The notification text widget ignores <b> (verified in game 2026-11-14):
    # the effect line renders at the same weight, so keep the plain string.
    return text


def first_line(text):
    return text.split("\n", 1)[0].strip()


text_blocks = {}
for fname in sorted(os.listdir(GUISRC)):
    if not fname.startswith("texts_") or not fname.endswith(".xml"):
        continue
    src = {e.findtext("LineId"): e.findtext("Text")
           for e in ET.parse(os.path.join(GUISRC, fname)).getroot().iter("Text")}
    normal_marker, alt_marker = MARKER[fname]
    lines = []
    for i, (trig, tid, lab, key) in enumerate(CHEATS):
        val = src.get(tid)
        assert val and "\n" in val, "%s: %s" % (fname, tid)
        lines.append((TEXT_DESC + i, bold_first(val)))
        lines.append((TEXT_CONF + 2 * i, "%s\n%s" % (first_line(val), normal_marker)))
        lines.append((TEXT_CONF + 2 * i + 1, "%s\n%s" % (first_line(val), alt_marker)))
    for j, (trig, tid, prof) in enumerate(FAILURES):
        val = src.get(tid)
        assert val and "\n" in val, "%s: %s" % (fname, tid)
        lines.append((TEXT_DESC + len(CHEATS) + j, bold_first(val)))
    body = ['  <ModOp Add="/TextExport/Texts[1]">']
    for lid, val in lines:
        body += ["    <Text>", "      <LineId>%d</LineId>" % lid,
                 "      <Text>%s</Text>" % escape(val), "    </Text>"]
    body.append("  </ModOp>")
    text_blocks[fname] = "\n".join(body)

# ---------------------------------------------------------------- lua patch
lua = open(LUA_SRC, encoding="utf-8").read()
conf_rows = "\n".join("    {%d, %d}," % (TRIG_CONF + 2 * i, TRIG_CONF + 2 * i + 1) for i in range(len(CHEATS)))
anchor = ("    1500001252, 1500001253,\n"
          "  },\n")
assert anchor in lua, "NotificationGUIDs block not found"
lua = lua.replace(anchor, anchor +
                  "  -- Execution confirmations, {normal, alternative} per cheat.\n"
                  "  ConfirmNotificationGUIDs = {\n" + conf_rows + "\n  },\n", 1)
old_call = "    notify(CheatKeybinds_Serp.NotificationGUIDs[index])\n  end"
assert old_call in lua, "success notify not found"
lua = lua.replace(old_call,
                  "    notify(CheatKeybinds_Serp.ConfirmNotificationGUIDs[index][alternative and 2 or 1])\n  end", 1)

# ---------------------------------------------------------------- write repo
if os.path.isdir(BASE):
    shutil.rmtree(BASE)
for sub in (r"data\base\config\export", r"data\base\config\gui"):
    os.makedirs(os.path.join(BASE, sub), exist_ok=True)
build_icons([e[3] for e in entries])
open(os.path.join(BASE, "data", "cheatkeybinds_serp.lua"), "w", encoding="utf-8", newline="\n").write(lua)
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
    "Version": "3.1.0",
    "ModID": "serp-cheat-keybinds-notifications-vadim",
    "Anno": 8,
    "Dependencies": {"Optional": ["console-ubi"], "LoadAfter": ["*"],
                     "Deprecate": ["cheat-keybinds-serp", "serp-cheat-notifications-vadim",
                                   "serp-cheat-shorttext-vadim", "serp-chain-test-vadim",
                                   "serp-banner-test-vadim", "serp-characternotif-test-vadim"]},
    "Category": {"English": "Cheat"},
    "ModName": {"English": "Cheat Keybinds (Serp) with Character Notifications"},
    "Description": {"English": "Cheat Keybinds (Serp) by Serp, with character-notification popups: selection shows the description, execution shows a confirmation (normal/alternative), the cheat's icon sits in the portrait slot, no '+1' row. Single mod."},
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

README = """# Cheat Keybinds (Serp) with Character Notifications

One mod, two parts:

| part | origin | content |
|---|---|---|
| 1 | **Cheat Keybinds (Serp) 1.14.0 by Serp** | his `assets.xml` ModOps, keybinds, Lua, 12 language files |
| 2 | character notifications (vadim) | 15 framed icons, 15 profiles, 28 confirmation triggers, 30 description overrides, 58 texts x 12 languages, one 3-line Lua change |

Part 1 is Serp's `assets.xml` verbatim; part 2 is appended after it in the same file, so the triggers
exist before the notification overrides run - no second mod, no late-phase dependency.

## Selection vs. execution

| key | what happens | popup |
|---|---|---|
| `Alt+C` / `Alt+B` | select previous / next cheat | the cheat's **description** (effect + details) |
| `Alt+V` | execute the selected cheat | **confirmation**: effect + "Executed." |
| `Alt+G` | execute the alternative | **confirmation**: effect + "Executed (alternative)." |
| any failure | cheat refused | the matching failure message with the failed cheat's icon |

Serp fires the same description on selection and on execution; the Lua now calls a separate
confirmation trigger per cheat and direction (`ConfirmNotificationGUIDs`, 28 triggers
`1500001601`-`1628`), while selection still fires the description.

Cheats with a real alternative: coins, goods, workforce, current research, all research, emperor
reputation. The toggles (build costs, upgrades, fertility) and recruitment/monument/items/takeover/
diplomacy-cooldowns have no distinct alternative - `Alt+G` runs the same action and the confirmation
says "(alternative)" because that is the path that ran.

## Icons

The popup draws the 2D portrait quad larger than the medallion frame, so a 1:1 icon spills over the
rim. The mod ships 15 PNGs (`data/ui/cheatnotifications/icons/*.png`), each built from the shipped game
icon: transparent margins cropped, art at 72 % of a 512x512 canvas, centred.

| # | cheat | source art |
|---|---|---|
| 1 | coins | narrative item coin |
| 2 | all goods | All Goods Icon (storage) |
| 3 | workforce | Icon Attribute Population |
| 4 | build without material checks | Construction (tools) |
| 5 | upgrade without requirements | Icon Upgrade (arrow up) |
| 6 | factory fertility | Missing Fertility |
| 7 | complete ship/unit | Noti Ship (penteconter) |
| 8 | monument phase | Noti Monument (colosseum) |
| 9 | current research | Tech Effect Icon (knowledge) |
| 10 | all research | Tech Icon Gate (eureka) |
| 11 | random items | Governor Request Gift |
| 12 | takeover | Noti Hostile Takeover (flag) |
| 13 | emperor reputation | Noti Attractiveness (lyre) |
| 14 | diplomacy cooldowns | Noti Diplomacy (sealed scroll) |
| - | context-free failures | Noti Generic Warning |

## Texts

* Descriptions: ids `1500003001`-`3030`, Serp's own text unchanged.
* Confirmations: ids `1500003101`-`3128` (normal, alternative per cheat), effect line + one marker
  word per language.
* Serp's original texts are untouched; everything is generated for all 12 languages.
* The notification text widget does not render `<b>` (measured in game), so no markup is used.

## Why not a subtitle

`NotificationSubtitle` is a `ScriptId` + `AudioTextPool` field, timed by
`FallbackSubtitleDisplayTimePerChar` (50 ms per character) - built for voiced lines, can disappear on
its own. Details stay in the body text.

## Legacy

The old ModID `cheat-keybinds-serp` is listed under `Deprecate`, so a re-enabled copy of the standalone
mod produces a loader warning instead of double-patching.

Serp's own `ReadMe.txt` is kept unchanged next to this file.
"""
open(os.path.join(BASE, "README.md"), "w", encoding="utf-8", newline="\n").write(README)

# ---------------------------------------------------------------- validation
os.makedirs(SIM, exist_ok=True)
root = ET.Element("AssetList")
grp = ET.SubElement(ET.SubElement(root, "Groups"), "Group")
assets = ET.SubElement(grp, "Assets")
for a in ET.parse(VAN).getroot().iter("Asset"):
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
print("assets after patch:", len(by_guid))
for i, (trig, txt, lab, key) in enumerate(CHEATS):
    n = by_guid.get(trig)
    ok = n is not None and n.findtext(".//Notification/Template") == "CharacterNotification" \
        and n.findtext(".//Notification/Values/CharacterNotification/Profile") == str(1500001451 + i)
    bad += 1 if not ok else 0
    print("%s desc %s -> profile %s" % ("PASS" if ok else "FAIL", trig, 1500001451 + i))
for i, (trig, txt, lab, key) in enumerate(CHEATS):
    for d in (0, 1):
        tg = str(TRIG_CONF + 2 * i + d)
        n = by_guid.get(tg)
        ok = (n is not None
              and n.findtext("Template") == "Trigger"
              and n.findtext(".//Notification/Template") == "CharacterNotification"
              and n.findtext(".//Notification/Values/CharacterNotification/Profile") == str(1500001451 + i)
              and n.findtext(".//Notification/Values/BaseNotification/NotificationText") == str(TEXT_CONF + 2 * i + d))
        bad += 1 if not ok else 0
        if not ok:
            print("FAIL confirm", tg, i, d)
print("confirmation triggers checked:", 2 * len(CHEATS))
print("FAILURES:", bad)

# lua sanity
assert "ConfirmNotificationGUIDs" in lua and "CONFIRM" not in lua
assert lua.count("ConfirmNotificationGUIDs[index]") == 1
# text sanity
for fname in ("texts_english.xml", "texts_german.xml"):
    tx = {e.findtext("LineId"): e.findtext("Text")
          for e in ET.parse(os.path.join(BASE, "data", "base", "config", "gui", fname)).getroot().iter("Text")}
    print(fname, "entries", len(tx), "| conf1:", repr(tx[str(TEXT_CONF)][-40:]))
