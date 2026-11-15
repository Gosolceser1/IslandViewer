import xml.etree.ElementTree as ET

A = r"C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\assets.xml"
T = r"C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\texts_german.xml"

texts = {}
for e in ET.parse(T).getroot().iter("Text"):
    i, v = e.find("LineId"), e.find("Text")
    if i is not None and v is not None and v.text:
        texts[i.text.strip()] = v.text

root = ET.parse(A).getroot()
n = 0
for a in root.iter("Asset"):
    if (a.findtext("Template") or "") != "Notification":
        continue
    nt = a.find("Values/Notification/NotificationType")
    if nt is None or (nt.findtext("Template") or "") != "MajorNotification":
        continue
    n += 1
    if n > 2:
        break
    print("---", a.findtext("Values/Standard/GUID"), (a.findtext("Values/Standard/Name") or "")[:45])
    vals = nt.find("Values")
    for c in vals:
        print("  group:", c.tag)
        for f in c.iter():
            if f is c or len(f) != 0 or not (f.text or "").strip():
                continue
            v = f.text.strip()
            tx = texts.get(v, "")
            extra = '  ->  "' + tx[:70] + '"' if tx else ""
            print("     %-26s %s%s" % (f.tag, v, extra))

print()
print("MajorNotificationType values:")
try:
    s = open(r"C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\mnt.lua", encoding="utf-8").read()
    print(s)
except FileNotFoundError:
    print("(not extracted)")
