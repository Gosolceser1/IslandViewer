import os, re, json, subprocess, textwrap, xml.etree.ElementTree as ET

SERP = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\mods\Cheat Keybinds (Serp)\data\base\config\export\assets.xml"
VAN = r"C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\assets.xml"
XT = r"C:\Users\vadim\Downloads\ModTool_5.55\ModTool\bin\xmltest.exe"
BASE = r"C:\Users\vadim\Desktop\IslandEditor-Old\mods\serp-cheat-shorttext"
SIM = r"C:\Users\vadim\AppData\Local\Temp\opencode\xsim9"

SELECTION_TRIGGERS = ([str(g) for g in range(1500001201, 1500001213)] + ["1500001252", "1500001253"])
FAILURE_TRIGGERS = [str(g) for g in range(1500001260, 1500001274)]
assert len(SELECTION_TRIGGERS) == 14 and len(FAILURE_TRIGGERS) == 14

CHEATS = [
    ("Münzen: +100.000 (Alt+G: −100.000)", "Coins: +100,000 (Alt+G: −100,000)"),
    ("Alle Güter: +1.000 (Alt+G: −1.000)", "All goods: +1,000 (Alt+G: −1,000)"),
    ("Arbeitskräfte: + (Alt+G: −)", "Workforce: raise (Alt+G: lower)"),
    ("Baukosten ignorieren: Ein/Aus", "Ignore building costs: on/off"),
    ("Ausbau ohne Prüfung: Ein/Aus", "Allow upgrades: on/off"),
    ("Fabrik-Fruchtbarkeit: Ein/Aus", "Factory fertility: on/off"),
    ("Rekrutierung: sofort fertig", "Recruitment: finish now"),
    ("Monument: Bauphase vor", "Monument: advance phase"),
    ("Forschung: fertig (Alt+G: abbrechen)", "Research: finish (Alt+G: cancel)"),
    ("Forschung: alle (Alt+G: reset)", "Research: all (Alt+G: reset)"),
    ("Zufällige Items hinzufügen", "Add random items"),
    ("Besitzer wechseln / Insel übernehmen", "Change owner / take island"),
    ("Kaiserruf: +10 (Alt+G: −10)", "Emperor reputation: +10 (Alt+G: −10)"),
    ("Diplomatie-Cooldowns zurücksetzen", "Reset diplomacy cooldowns"),
]
FAILURES = [
    ("Güter: eigene Insel wählen", "Goods: pick your island"),
    ("Arbeitskräfte: eigene Insel wählen", "Workforce: pick your island"),
    ("Items: eigene Insel wählen", "Items: pick your island"),
    ("Kein Objekt ausgewählt", "No object selected"),
    ("Fabrik auswählen", "Select a factory"),
    ("Eigene Werft auswählen", "Select your shipyard"),
    ("Eigenes Monument auswählen", "Select your monument"),
    ("Eigenes Objekt auswählen", "Select your own object"),
    ("Forschung: Warteschlange leer", "Research queue is empty"),
    ("Übernahme: fremdes Objekt wählen", "Takeover: pick a foreign object"),
    ("Kein eigener Spieler aktiv", "No valid current player"),
    ("Kaiserruf: kein Kaiser aktiv", "No active emperor"),
    ("Diplomatie nicht verfügbar", "Diplomacy not available"),
    ("Arbeitskräfte nicht verfügbar", "Workforce not available"),
]

# 3 lines x ~22 chars measured from the screenshots -> every string must stay <= 2 lines at 22
for de, en in CHEATS + FAILURES:
    assert max(len(textwrap.wrap(de, 22)), len(textwrap.wrap(en, 22))) <= 2, (de, en)

LINE_BASE = 2001600001
pairs = [(SELECTION_TRIGGERS[i], CHEATS[i]) for i in range(14)] + \
        [(FAILURE_TRIGGERS[i], FAILURES[i]) for i in range(14)]

os.makedirs(os.path.join(BASE, "data", "base", "config", "export"), exist_ok=True)
os.makedirs(os.path.join(BASE, "data", "base", "config", "gui"), exist_ok=True)

x = ['<?xml version="1.0" encoding="utf-8"?>', "<ModOps>", "",
     "  <!--",
     "    serp-cheat-shorttext",
     "",
     "    The side-notification toast holds 3 lines of about 22 characters (measured from",
     "    in-game screenshots: \"Kontor/Villa: the whol...\" is one full line). The cheat mod's",
     "    bodies are 62-177 characters, so 3-8 lines, and the rest is replaced by \"...\".",
     "",
     "    This mod replaces only the body text of the 28 notification triggers with strings",
     "    that fit (<= 2 lines at 22 chars), in German and English. It replaces one leaf",
     "    element per trigger (BaseNotification/NotificationText) and changes nothing else:",
     "    icon, title, priority, blocking times, flags and the trigger condition stay as they are.",
     "  -->", ""]

for i, (trigger, (de, en)) in enumerate(pairs):
    lid = LINE_BASE + i
    x.append("  <!-- %s -> %d: %s / %s -->" % (trigger, lid, de, en))
    x.append('  <ModOp Type="replace" GUID="%s"' % trigger)
    x.append('         Path="/Values/Trigger/TriggerActions/Item/TriggerAction/Values/ActionNotification/Notification/Values/BaseNotification/NotificationText">')
    x.append("    <NotificationText>%d</NotificationText>" % lid)
    x.append("  </ModOp>")

x.append("</ModOps>")
x.append("")
open(os.path.join(BASE, "data", "base", "config", "export", "assets.xml"), "w",
     encoding="utf-8", newline="\n").write("\n".join(x))


def texts_xml(rows, comment):
    out = ['<?xml version="1.0" encoding="utf-8"?>', "<ModOps>", "", "  <!-- %s -->" % comment, ""]
    for lid, txt in rows:
        out.append('  <ModOp Type="add" Path="/TextExport/Texts">')
        out.append("    <Text>")
        out.append("      <LineId>%d</LineId>" % lid)
        out.append("      <Text>%s</Text>" % txt.replace("&", "&amp;").replace("<", "&lt;"))
        out.append("    </Text>")
        out.append("  </ModOp>")
        out.append("")
    out.append("</ModOps>")
    out.append("")
    return "\n".join(out)


open(os.path.join(BASE, "data", "base", "config", "gui", "texts_german.xml"), "w",
     encoding="utf-8", newline="\n").write(
    texts_xml([(LINE_BASE + i, pairs[i][1][0]) for i in range(28)], "short German texts"))
open(os.path.join(BASE, "data", "base", "config", "gui", "texts_english.xml"), "w",
     encoding="utf-8", newline="\n").write(
    texts_xml([(LINE_BASE + i, pairs[i][1][1]) for i in range(28)], "short English texts"))

modinfo = {
    "Anno": 8, "Version": "1.0.0", "ModID": "serp-cheat-shorttext-vadim",
    "Difficulty": "unchanged",
    "GameSetup": {"RequiresNewGame": False, "SafeToRemove": True, "Multiplayer": True, "Campaign": True},
    "Dependencies": {"Require": ["cheat-keybinds-serp"], "LoadAfter": ["cheat-keybinds-serp"]},
    "Category": {"English": "UI"},
    "ModName": {"English": "Serp Cheat Short Text"},
    "Description": {"English": "Replaces the 28 notification texts of Cheat Keybinds (Serp) with versions that fit the 3-line toast, in German and English. Only the body text is replaced."},
    "CreatorName": "vadim",
}
open(os.path.join(BASE, "modinfo.json"), "w", encoding="utf-8", newline="\n").write(
    json.dumps(modinfo, ensure_ascii=False, indent=2) + "\n")

# ---------------------------------------------------------------- xmltest
os.makedirs(SIM, exist_ok=True)
keep = {"31973", "2001271"}
root = ET.Element("AssetList")
grp = ET.SubElement(ET.SubElement(root, "Groups"), "Group")
assets = ET.SubElement(grp, "Assets")
for a in ET.parse(VAN).getroot().iter("Asset"):
    if (a.findtext("Values/Standard/GUID") or "").strip() in keep:
        assets.append(a)
ET.ElementTree(root).write(os.path.join(SIM, "in.xml"), encoding="utf-8", xml_declaration=True)


def inner(p):
    s = open(p, encoding="utf-8").read()
    s = re.sub(r"^\s*<\?xml[^>]*\?>", "", s)
    s = re.sub(r"^\s*<ModOps>", "", s)
    s = re.sub(r"</ModOps>\s*$", "", s)
    return s


serp = inner(SERP)
ours = inner(os.path.join(BASE, "data", "base", "config", "export", "assets.xml"))

for name, patch in (("serp_only.xml", serp), ("both.xml", serp + "\n" + ours)):
    open(os.path.join(SIM, name), "w", encoding="utf-8").write("<ModOps>\n" + patch + "\n</ModOps>\n")
    subprocess.run([XT, "in.xml", name], cwd=SIM, capture_output=True, text=True)
    os.replace(os.path.join(SIM, "patched.xml"), os.path.join(SIM, "out_" + name.replace(".xml", "") + ".xml"))

A = {a.findtext("Values/Standard/GUID").strip(): a for a in ET.parse(os.path.join(SIM, "out_serp_only.xml")).getroot().iter("Asset") if a.findtext("Values/Standard/GUID")}
B = {a.findtext("Values/Standard/GUID").strip(): a for a in ET.parse(os.path.join(SIM, "out_both.xml")).getroot().iter("Asset") if a.findtext("Values/Standard/GUID")}

ok_text = ok_rest = 0
problems = []
for i, (trigger, _) in enumerate(pairs):
    a, b = A.get(trigger), B.get(trigger)
    if a is None or b is None:
        problems.append(trigger + " missing")
        continue
    want = str(LINE_BASE + i)
    got = b.findtext(".//BaseNotification/NotificationText")
    if got == want:
        ok_text += 1
    else:
        problems.append("%s text %r != %r" % (trigger, got, want))
    ea = ET.tostring(a.find(".//BaseNotification"))
    eb = ET.tostring(b.find(".//BaseNotification"))
    ea = re.sub(rb"<NotificationText>.*?</NotificationText>", b"<NotificationText/>", ea, flags=re.S)
    eb = re.sub(rb"<NotificationText>.*?</NotificationText>", b"<NotificationText/>", eb, flags=re.S)
    if ea == eb:
        ok_rest += 1
    else:
        problems.append(trigger + " other BaseNotification fields changed")
    if ET.tostring(a.find(".//SideNotification")) != ET.tostring(b.find(".//SideNotification")):
        problems.append(trigger + " SideNotification changed")

print("triggers patched to new text id:", ok_text, "/", len(pairs))
print("BaseNotification otherwise identical:", ok_rest, "/", len(pairs))
print("problems:", problems if problems else "none")

tw = 0
for lang in ("german", "english"):
    t = ET.parse(os.path.join(BASE, "data", "base", "config", "gui", "texts_%s.xml" % lang)).getroot()
    rows = t.findall("ModOp/Text")
    tw += len(rows)
    lens = [len(r.findtext("Text")) for r in rows]
    print("%s texts: %d, chars %d..%d" % (lang, len(rows), min(lens), max(lens)))
print("total text entries:", tw)
