import os, json, re, subprocess, xml.etree.ElementTree as ET

BASE = r"C:\Users\vadim\Desktop\IslandEditor-Old\mods\serp-banner-test"
M = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\mods"
SERP = M + r"\Cheat Keybinds (Serp)\data\base\config\export\assets.xml"
SHORT = M + r"\[UI] Serp Cheat Short Text\data\base\config\export\assets.xml"
VAN = r"C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\assets.xml"
XT = r"C:\Users\vadim\Downloads\ModTool_5.55\ModTool\bin\xmltest.exe"
SIM = r"C:\Users\vadim\AppData\Local\Temp\opencode\xsim12"

os.makedirs(os.path.join(BASE, "data", "base", "config", "export"), exist_ok=True)
TRIG = "1500001252"
NOTIF = "/Values/Trigger/TriggerActions/Item/TriggerAction/Values/ActionNotification/Notification"

x = ['<?xml version="1.0" encoding="utf-8"?>', "<ModOps>", "",
     "  <!--",
     "    serp-banner-test  (one trigger, test only)",
     "",
     "    Cheat #13 (Emperor reputation, trigger 1500001252) is rendered as a",
     "    MajorNotification banner instead of the fixed-size SideNotification toast,",
     "    and gets his original 166-character text back, to measure whether the",
     "    larger asset-level surface shows the whole message.",
     "",
     "    Nothing else is touched: 33 other assets of his mod stay byte-identical.",
     "  -->", "",
     '  <ModOp Type="replace" GUID="%s" Path="%s/Template">' % (TRIG, NOTIF),
     "    <Template>MajorNotification</Template>",
     "  </ModOp>",
     "",
     '  <ModOp Type="replace" GUID="%s" Path="%s/Values/SideNotification">' % (TRIG, NOTIF),
     "    <MajorNotification>",
     "      <HeadlineText>1500000000</HeadlineText>",
     "    </MajorNotification>",
     "  </ModOp>",
     "",
     '  <ModOp Type="replace" GUID="%s" Path="%s/Values/BaseNotification/NotificationText">' % (TRIG, NOTIF),
     "    <NotificationText>1500001254</NotificationText>",
     "  </ModOp>",
     "", "</ModOps>", ""]
open(os.path.join(BASE, "data", "base", "config", "export", "assets.xml"), "w",
     encoding="utf-8", newline="\n").write("\n".join(x))

modinfo = {
    "Anno": 8, "Version": "0.1.0", "ModID": "serp-banner-test-vadim",
    "Difficulty": "unchanged",
    "GameSetup": {"RequiresNewGame": False, "SafeToRemove": True, "Multiplayer": True, "Campaign": True},
    "Dependencies": {"Require": ["cheat-keybinds-serp"],
                     "LoadAfter": ["cheat-keybinds-serp", "serp-cheat-shorttext-vadim"]},
    "Category": {"English": "UI"},
    "ModName": {"English": "Serp Banner Test (Emperor)"},
    "Description": {"English": "Test: cheat #13 renders as MajorNotification with its original long text, to check how much of it the banner shows."},
    "CreatorName": "vadim",
}
open(os.path.join(BASE, "modinfo.json"), "w", encoding="utf-8", newline="\n").write(
    json.dumps(modinfo, ensure_ascii=False, indent=2) + "\n")

# ---------------- validation: serp -> short text -> banner test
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


chain = {"a": inner(SERP), "b": inner(SERP) + "\n" + inner(SHORT),
         "c": inner(SERP) + "\n" + inner(SHORT) + "\n" + inner(os.path.join(BASE, "data", "base", "config", "export", "assets.xml"))}
outs = {}
for k, patch in chain.items():
    open(os.path.join(SIM, "p%s.xml" % k), "w", encoding="utf-8").write("<ModOps>\n" + patch + "\n</ModOps>\n")
    subprocess.run([XT, "in.xml", "p%s.xml" % k], cwd=SIM, capture_output=True, text=True)
    os.replace(os.path.join(SIM, "patched.xml"), os.path.join(SIM, "out%s.xml" % k))
    outs[k] = {a.findtext("Values/Standard/GUID").strip(): a
               for a in ET.parse(os.path.join(SIM, "out%s.xml" % k)).getroot().iter("Asset")
               if a.findtext("Values/Standard/GUID")}

n = outs["c"][TRIG].find(".//Notification")
print("template        :", n.findtext("Template"))
print("values children :", [c.tag for c in n.find("Values")])
print("body text id    :", n.findtext("Values/BaseNotification/NotificationText"), "(1500001254 = his long text)")
print("headline        :", n.findtext("Values/MajorNotification/HeadlineText"))
diff = [g for g in outs["b"] if g in outs["c"] and ET.tostring(outs["b"][g]) != ET.tostring(outs["c"][g])]
print("assets changed vs shorttext stage:", diff)
