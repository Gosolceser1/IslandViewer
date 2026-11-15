import os, subprocess, xml.etree.ElementTree as ET

SIM = r"C:\Users\vadim\AppData\Local\Temp\opencode\xsim10"
XT = r"C:\Users\vadim\Downloads\ModTool_5.55\ModTool\bin\xmltest.exe"
os.makedirs(SIM, exist_ok=True)
open(os.path.join(SIM, "in.xml"), "w", encoding="utf-8").write(
    '<TextExport><Texts><Text><LineId>1</LineId><Text>a</Text></Text>'
    '<Text><LineId>2</LineId><Text>b</Text></Text></Texts></TextExport>'
)

CASES = {
    "long_add_texts": '<ModOp Type="add" Path="/TextExport/Texts">'
                      '<Text><LineId>55</LineId><Text>x</Text></Text></ModOp>',
    "long_add_index1": '<ModOp Type="add" Path="/TextExport/Texts[1]">'
                       '<Text><LineId>56</LineId><Text>y</Text></Text></ModOp>',
    "short_add_index1": '<ModOp Add="/TextExport/Texts[1]">'
                        '<Text><LineId>57</LineId><Text>z</Text></Text></ModOp>',
}

for name, op in CASES.items():
    open(os.path.join(SIM, "p.xml"), "w", encoding="utf-8").write("<ModOps>" + op + "</ModOps>")
    r = subprocess.run([XT, "in.xml", "p.xml"], cwd=SIM, capture_output=True, text=True)
    ids = [t.findtext("LineId") for t in ET.parse(os.path.join(SIM, "patched.xml")).getroot().findall("Texts/Text")]
    warn = [l for l in (r.stdout + r.stderr).splitlines() if "error" in l.lower() or "no matching" in l.lower()]
    print("%-18s ids=%s %s" % (name, ids, warn[:1]))
