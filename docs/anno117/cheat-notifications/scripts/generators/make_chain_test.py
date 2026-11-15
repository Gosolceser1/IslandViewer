import os, re, textwrap, subprocess, json, xml.etree.ElementTree as ET

BASE = r"C:\Users\vadim\Desktop\IslandEditor-Old\mods\serp-chain-test"
M = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\mods"
SERP = M + r"\Cheat Keybinds (Serp)\data\base\config\export\assets.xml"
VAN = r"C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\assets.xml"
XT = r"C:\Users\vadim\Downloads\ModTool_5.55\ModTool\bin\xmltest.exe"
SIM = r"C:\Users\vadim\AppData\Local\Temp\opencode\xsim15"

TRIG = "1500001252"
NOTIF = "/Values/Trigger/TriggerActions/Item/TriggerAction/Values/ActionNotification/Notification"
LINE_BASE = 2001700001
WIDTH = 64


def serp_text(lang, lid):
    p = M + r"\Cheat Keybinds (Serp)\data\base\config\gui\texts_%s.xml" % lang
    for t in ET.parse(p).getroot().findall("ModOp/Text"):
        if t.find("LineId").text.strip() == lid:
            return t.find("Text").text or ""
    return ""


def split(raw):
    out = []
    for para in [p.strip() for p in raw.split("\n") if p.strip()]:
        for sent in re.split(r"(?<=[.!?])\s+", para):
            sent = sent.strip()
            if sent:
                out.extend(textwrap.wrap(sent, WIDTH))
    return out


parts = {"german": split(serp_text("german", "1500001254")),
         "english": split(serp_text("english", "1500001254"))}
print("DE parts:", parts["german"])
print("EN parts:", parts["english"])
assert len(parts["german"]) == len(parts["english"]), parts
assert all(len(x) <= WIDTH for x in parts["german"] + parts["english"]), parts

os.makedirs(os.path.join(BASE, "data", "base", "config", "export"), exist_ok=True)
os.makedirs(os.path.join(BASE, "data", "base", "config", "gui"), exist_ok=True)

x = ['<?xml version="1.0" encoding="utf-8"?>', "<ModOps>", "",
     "  <!--",
     "    serp-chain-test  (cheat #13 only)",
     "",
     "    Shows his full text as 3 consecutive side notifications: part 1 replaces the",
     "    body text, parts 2-3 are extra ActionNotification actions on the same trigger",
     "    (same idea as vanilla NotificationChain, used by 71 assets).",
     "  -->", ""]
x.append('  <ModOp Type="replace" GUID="%s" Path="%s/Values/BaseNotification/NotificationText">' % (TRIG, NOTIF))
x.append("    <NotificationText>%d</NotificationText>" % LINE_BASE)
x.append("  </ModOp>")
x.append("")
for i in range(2, 4):
    x += ['  <ModOp Type="add" GUID="%s" Path="/Values/Trigger/TriggerActions">' % TRIG,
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
          "                  <NotificationText>%d</NotificationText>" % (LINE_BASE + i - 1),
          "                  <NotificationTopic>Progress</NotificationTopic>",
          "                  <NotificationPriority>-1</NotificationPriority>",
          "                  <NotificationBlockingTime>0</NotificationBlockingTime>",
          "                  <IsUnique>1</IsUnique>",
          "                </BaseNotification>", "                <NotificationSubtitle/>",
          "              </Values>", "            </Notification>",
          "          </ActionNotification>", "        </Values>",
          "      </TriggerAction>", "    </Item>", "  </ModOp>", ""]
x += ["</ModOps>", ""]
open(os.path.join(BASE, "data", "base", "config", "export", "assets.xml"), "w",
     encoding="utf-8", newline="\n").write("\n".join(x))

for lang in ("german", "english"):
    t = ['<?xml version="1.0" encoding="utf-8"?>', "<ModOps>", ""]
    for i, p in enumerate(parts[lang]):
        t += ['  <ModOp Type="add" Path="/TextExport/Texts">', "    <Text>",
              "      <LineId>%d</LineId>" % (LINE_BASE + i),
              "      <Text>%s</Text>" % p.replace("&", "&amp;").replace("<", "&lt;"),
              "    </Text>", "  </ModOp>", ""]
    t += ["</ModOps>", ""]
    open(os.path.join(BASE, "data", "base", "config", "gui", "texts_%s.xml" % lang), "w",
         encoding="utf-8", newline="\n").write("\n".join(t))

# validate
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
        acts = a.findall("Values/Trigger/TriggerActions/Item")
        print("\nactions after patch: %d -> %s" %
              (len(acts), [i.findtext(".//BaseNotification/NotificationText") for i in acts]))
