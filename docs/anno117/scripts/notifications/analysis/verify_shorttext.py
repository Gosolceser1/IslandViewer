import os, subprocess, xml.etree.ElementTree as ET

BASE = r"C:\Users\vadim\Desktop\IslandEditor-Old\mods\serp-cheat-shorttext"
SIM = r"C:\Users\vadim\AppData\Local\Temp\opencode\xsim10"
XT = r"C:\Users\vadim\Downloads\ModTool_5.55\ModTool\bin\xmltest.exe"
os.makedirs(SIM, exist_ok=True)

# 1) collisions of the new LineIds with shipped texts and with the cheat mod's texts
new_ids = [str(2001600001 + i) for i in range(28)]
van = open(r"C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\texts_german.xml", encoding="utf-8").read()
serp = open(r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\mods\Cheat Keybinds (Serp)\data\base\config\gui\texts_german.xml", encoding="utf-8").read()
print("collision with vanilla texts:", [i for i in new_ids if ">" + i + "<" in van])
print("collision with cheat mod texts:", [i for i in new_ids if ">" + i + "<" in serp])

# 2) well-formedness
for f in ("data/base/config/export/assets.xml", "data/base/config/gui/texts_german.xml",
          "data/base/config/gui/texts_english.xml"):
    ET.parse(os.path.join(BASE, f))
    print("xml ok:", f)

# 3) text ModOp path: add 28 texts to a document that already has two
open(os.path.join(SIM, "in.xml"), "w", encoding="utf-8").write(
    '<TextExport><Texts><Text><LineId>1</LineId><Text>a</Text></Text>'
    '<Text><LineId>2</LineId><Text>b</Text></Text></Texts></TextExport>'
)
subprocess.run([XT, "in.xml", os.path.join(BASE, "data", "base", "config", "gui", "texts_german.xml")],
               cwd=SIM, capture_output=True, text=True)
root = ET.parse(os.path.join(SIM, "patched.xml")).getroot()
texts = root.findall("Texts/Text")
print("texts after patch:", len(texts), "| first ids:",
      [t.findtext("LineId") for t in texts[:4]])
ids = [t.findtext("LineId") for t in texts]
print("all 28 added:", all(i in ids for i in new_ids))
print("original two kept:", ids.count("1"), ids.count("2"))
