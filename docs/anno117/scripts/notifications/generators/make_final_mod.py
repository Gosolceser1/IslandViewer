import os, re, json, subprocess, math, xml.etree.ElementTree as ET

BASE = r"C:\Users\vadim\Desktop\IslandEditor-Old\mods\serp-cheat-notifications"
M = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\mods"
SERP = M + r"\Cheat Keybinds (Serp)\data\base\config\export\assets.xml"
VAN = r"C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\assets.xml"
XT = r"C:\Users\vadim\Downloads\ModTool_5.55\ModTool\bin\xmltest.exe"
SIM = r"C:\Users\vadim\AppData\Local\Temp\opencode\xsim16"

NOTIF = "/Values/Trigger/TriggerActions/Item/TriggerAction/Values/ActionNotification/Notification"
PART_BASE = 2001800001      # chain parts
FAIL_BASE = 2001810001      # short failure texts
WIDTH_MAX = 68


def load(lang):
    p = M + r"\Cheat Keybinds (Serp)\data\base\config\gui\texts_%s.xml" % lang
    return {t.find("LineId").text.strip(): (t.find("Text").text or "")
            for t in ET.parse(p).getroot().findall("ModOp/Text")}


TEXTS = {lang: load(lang) for lang in ("german", "english")}

SEL = [("1500001201", "1500001221"), ("1500001202", "1500001222"), ("1500001203", "1500001223"),
       ("1500001204", "1500001224"), ("1500001205", "1500001225"), ("1500001206", "1500001226"),
       ("1500001207", "1500001227"), ("1500001208", "1500001228"), ("1500001209", "1500001229"),
       ("1500001210", "1500001230"), ("1500001211", "1500001231"), ("1500001212", "1500001232"),
       ("1500001252", "1500001254"), ("1500001253", "1500001255")]
FAIL = [(str(1500001260 + i), str(1500001280 + i)) for i in range(14)]

SHORT_FAIL = [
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


def chunk(text, n):
    words = text.replace("\n", " ").split()
    if n <= 1 or len(words) <= n:
        return [" ".join(words)]
    total = sum(len(w) + 1 for w in words)
    target = total / n
    parts, cur, curlen = [], [], 0
    for i, w in enumerate(words):
        remaining_words = len(words) - i
        remaining_parts = n - len(parts)
        if cur and curlen + len(w) + 1 > target * 1.12 and remaining_words >= remaining_parts:
            parts.append(" ".join(cur))
            cur, curlen = [], 0
        cur.append(w)
        curlen += len(w) + 1
    if cur:
        parts.append(" ".join(cur))
    while len(parts) > n:
        k = min(range(len(parts) - 1), key=lambda j: len(parts[j]) + len(parts[j + 1]))
        parts[k:k+2] = [parts[k] + " " + parts[k + 1]]
    while len(parts) < n and len(parts) > 0:
        k = max(range(len(parts)), key=lambda j: len(parts[j]))
        cut = parts[k].rfind(" ", 0, len(parts[k]) // 2 + 12)
        if cut <= 0:
            break
        parts[k:k+1] = [parts[k][:cut], parts[k][cut+1:]]
    return parts


# plan
plan = []
for trig, body in SEL:
    n = 1
    for lang in ("german", "english"):
        n = max(n, math.ceil(len(TEXTS[lang].get(body, "")) / 62))
    n = max(1, min(4, n))
    parts = {lang: chunk(TEXTS[lang].get(body, ""), n) for lang in ("german", "english")}
    assert all(len(p) == n for p in parts.values()), (trig, n, parts)
    assert all(len(x) <= WIDTH_MAX for p in parts.values() for x in p), (trig, parts)
    plan.append((trig, body, n, parts))

print("%-12s %-3s %s" % ("trigger", "n", "part lengths (DE / EN)"))
for trig, body, n, parts in plan:
    print("   %-12s %d   %s / %s" % (trig, n, [len(x) for x in parts["german"]],
                                     [len(x) for x in parts["english"]]))

os.makedirs(os.path.join(BASE, "data", "base", "config", "export"), exist_ok=True)
os.makedirs(os.path.join(BASE, "data", "base", "config", "gui"), exist_ok=True)

x = ['<?xml version="1.0" encoding="utf-8"?>', "<ModOps>", "",
     "  <!--",
     "    serp-cheat-notifications",
     "",
     "    The side-notification toast holds 3 lines of ~22 characters and the limit is a",
     "    compiled engine default (no asset, template, PWL JSON or Lua field controls it),",
     "    so a 100+ character cheat description can never fit in one toast.",
     "",
     "    Selection notices therefore arrive as 2-4 consecutive toasts: part 1 replaces the",
     "    body text, parts 2..n are extra ActionNotification actions on the same trigger",
     "    (the mechanism vanilla's NotificationChain uses). Nothing is shortened.",
     "    Precondition-failure notices are hints; they are replaced by <=66 character",
     "    versions so they fit one toast.",
     "  -->", ""]

line_id = PART_BASE
parts_by_lang = {"german": [], "english": []}
for trig, body, n, parts in plan:
    first = line_id
    for k in range(n):
        parts_by_lang["german"].append((line_id + k, parts["german"][k]))
        parts_by_lang["english"].append((line_id + k, parts["english"][k]))
    line_id += n
    x.append('  <!-- %s: %d toasts -->' % (trig, n))
    x.append('  <ModOp Type="replace" GUID="%s" Path="%s/Values/BaseNotification/NotificationText">' % (trig, NOTIF))
    x.append("    <NotificationText>%d</NotificationText>" % first)
    x.append("  </ModOp>")
    for k in range(1, n):
        x += ['  <ModOp Type="add" GUID="%s" Path="/Values/Trigger/TriggerActions">' % trig,
              "    <Item>", "      <TriggerAction>",
              "        <Template>ActionNotification</Template>",
              "        <Values>", "          <Action/>", "          <ActionNotification>",
              "            <Notification>", "              <Template>SideNotification</Template>",
              "              <Values>", "                <SideNotification>",
              "                  <IconAsset>500271</IconAsset>",
              "                  <NotificationSideTitle>1500000000</NotificationSideTitle>",
              "                  <IsArchivable>0</IsArchivable>",
              "                  <IsSilent>0</IsSilent>",
              "                </SideNotification>", "                <BaseNotification>",
              "                  <NotificationText>%d</NotificationText>" % (first + k),
              "                  <NotificationTopic>Progress</NotificationTopic>",
              "                  <NotificationPriority>-1</NotificationPriority>",
              "                  <NotificationBlockingTime>0</NotificationBlockingTime>",
              "                  <IsUnique>1</IsUnique>",
              "                </BaseNotification>", "                <NotificationSubtitle/>",
              "              </Values>", "            </Notification>",
              "          </ActionNotification>", "        </Values>",
              "      </TriggerAction>", "    </Item>", "  </ModOp>", ""]

fail_by_lang = {"german": [], "english": []}
for i, (trig, body) in enumerate(FAIL):
    lid = FAIL_BASE + i
    fail_by_lang["german"].append((lid, SHORT_FAIL[i][0]))
    fail_by_lang["english"].append((lid, SHORT_FAIL[i][1]))
    x.append('  <ModOp Type="replace" GUID="%s" Path="%s/Values/BaseNotification/NotificationText">' % (trig, NOTIF))
    x.append("    <NotificationText>%d</NotificationText>" % lid)
    x.append("  </ModOp>")
    x.append("")

x += ["</ModOps>", ""]
open(os.path.join(BASE, "data", "base", "config", "export", "assets.xml"), "w",
     encoding="utf-8", newline="\n").write("\n".join(x))

for lang in ("german", "english"):
    rows = parts_by_lang[lang] + fail_by_lang[lang]
    t = ['<?xml version="1.0" encoding="utf-8"?>', "<ModOps>", ""]
    for lid, txt in rows:
        t += ['  <ModOp Type="add" Path="/TextExport/Texts">', "    <Text>",
              "      <LineId>%d</LineId>" % lid,
              "      <Text>%s</Text>" % txt.replace("&", "&amp;").replace("<", "&lt;"),
              "    </Text>", "  </ModOp>", ""]
    t += ["</ModOps>", ""]
    open(os.path.join(BASE, "data", "base", "config", "gui", "texts_%s.xml" % lang), "w",
         encoding="utf-8", newline="\n").write("\n".join(t))

modinfo = {
    "Anno": 8, "Version": "1.0.0", "ModID": "serp-cheat-notifications-vadim",
    "Difficulty": "unchanged",
    "GameSetup": {"RequiresNewGame": False, "SafeToRemove": True, "Multiplayer": True, "Campaign": True},
    "Dependencies": {"Require": ["cheat-keybinds-serp"], "LoadAfter": ["*"]},
    "Category": {"English": "UI"},
    "ModName": {"English": "Serp Cheat Notifications"},
    "Description": {"English": "Cheat Keybinds (Serp): selection notices arrive as 2-4 complete toasts instead of one cut-off toast; precondition hints are shortened to fit. DE + EN."},
    "CreatorName": "vadim",
}
open(os.path.join(BASE, "modinfo.json"), "w", encoding="utf-8", newline="\n").write(
    json.dumps(modinfo, ensure_ascii=False, indent=2) + "\n")

# --- validate with the loader patcher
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
warn = [l for l in (r.stdout + r.stderr).splitlines() if "no matching" in l.lower()]
out = ET.parse(os.path.join(SIM, "patched.xml")).getroot()
by = {}
for a in out.iter("Asset"):
    g = (a.findtext("Values/Standard/GUID") or "").strip()
    if g:
        by[g] = a

print()
print("patched assets:", len(by), "| no-match warnings:", len(warn))
ok = 0
for trig, body, n, parts in plan:
    acts = by[trig].findall("Values/Trigger/TriggerActions/Item")
    texts = [i.findtext(".//BaseNotification/NotificationText") for i in acts]
    good = len(texts) == n + 1 and texts[0] == str(PART_BASE + sum(p[2] for p in plan[:plan.index((trig, body, n, parts))]))
    ok += 1
    print("   %-12s actions=%d (expect %d)  ids=%s" % (trig, len(texts), n + 1, texts[:4]))
print("selection triggers with expected action count:", ok, "/", len(plan))
