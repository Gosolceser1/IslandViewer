import os, subprocess, xml.etree.ElementTree as ET

SIM = r"C:\Users\vadim\AppData\Local\Temp\opencode\xsim8"
XT = r"C:\Users\vadim\Downloads\ModTool_5.55\ModTool\bin\xmltest.exe"
PATCH = r"C:\Users\vadim\Desktop\IslandEditor-Old\mods\serp-cheat-fulltext\data\base\config\export\assets.xml"
os.makedirs(SIM, exist_ok=True)

open(os.path.join(SIM, "in.xml"), "w", encoding="utf-8").write(
    "<AssetList><Groups><Group><Assets>"
    "<Asset><Template>ShortcutConfig</Template><Values>"
    "<Standard><GUID>2001271</GUID></Standard>"
    "<ShortcutConfig><InputBindings></InputBindings></ShortcutConfig>"
    "</Values></Asset>"
    "</Assets></Group></Groups></AssetList>"
)

r = subprocess.run([XT, "in.xml", PATCH], cwd=SIM, capture_output=True, text=True)
print("exit:", r.returncode)
for l in (r.stdout + r.stderr).splitlines():
    if "error" in l.lower() or "no matching" in l.lower():
        print("  ", l)

root = ET.parse(os.path.join(SIM, "patched.xml")).getroot()
by = {}
for a in root.iter("Asset"):
    g = (a.findtext("Values/Standard/GUID") or "").strip()
    if g:
        by[g] = a

print("total assets:", len(by))
popups = [g for g in by if 2001500001 <= int(g) <= 2001500014]
triggers = [g for g in by if 2001510001 <= int(g) <= 2001510014]
print("TextPopups added:", len(popups))
print("Triggers added:", len(triggers))

sample = by["2001500001"]
print("popup type   :", sample.findtext("Values/TextPopup/Type"))
print("popup page   :", sample.findtext("Values/TextPopup/Pages/Item/Text"))
t = by["2001510001"]
print("trigger cond :", t.findtext("Values/Trigger/TriggerCondition/Template"))
print("trigger action:", t.findtext("Values/Trigger/TriggerActions/Item/TriggerAction/Template"))
print("trigger ref  :", t.findtext("Values/Trigger/TriggerActions/Item/TriggerAction/Values/ActionTriggerTextPopup/TextPopup"))
print("auto register:", t.findtext("Values/TriggerSetup/AutoRegisterTrigger"))

items = by["2001271"].findall("Values/ShortcutConfig/InputBindings/Item")
print("keybind items:", len(items))
for i in items:
    print("  cmd:", i.findtext("Command"), "| text:", i.findtext("Text"),
          "| key:", i.findtext("InputTypes/Modern/KeyType"))
