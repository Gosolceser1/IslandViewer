import xml.etree.ElementTree as ET
import collections, statistics

A = r"C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\assets.xml"
T = r"C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\texts_german.xml"

texts = {}
for e in ET.parse(T).getroot().iter("Text"):
    i, v = e.find("LineId"), e.find("Text")
    if i is not None and v is not None and v.text:
        texts[i.text.strip()] = v.text

rows = []
for a in ET.parse(A).getroot().iter("Asset"):
    nt = a.find("Values/Notification/NotificationType")
    if nt is None:
        continue
    kind = (nt.findtext("Template") or "").strip()
    if kind not in ("CharacterNotification", "MajorNotification", "MainNotification"):
        continue
    body = (nt.findtext(".//BaseNotification/NotificationText") or "").strip()
    sub = (nt.findtext(".//Subtitle") or "").strip()
    prof = (nt.findtext(".//CharacterNotification/Profile") or "").strip()
    inv = (nt.findtext(".//CharacterNotification/IsInvisible") or "").strip()
    rows.append((kind, len(texts.get(body, "")), len(texts.get(sub, "")), prof, inv,
                 (a.findtext("Values/Standard/Name") or "")[:40]))

for kind in ("CharacterNotification", "MajorNotification", "MainNotification"):
    k = [r for r in rows if r[0] == kind]
    print("== %s: %d" % (kind, len(k)))
    print("   Profile set: %d, IsInvisible set: %d" %
          (sum(1 for r in k if r[3]), sum(1 for r in k if r[4] == "1")))
    body = [r[1] for r in k if r[1]]
    sub = [r[2] for r in k if r[2]]
    if body:
        print("   body chars %d..%d (median %d)" % (min(body), max(body), int(statistics.median(body))))
    if sub:
        print("   subtitle chars %d..%d" % (min(sub), max(sub)))
    for r in sorted(k, key=lambda r: -r[1])[:3]:
        print("     %3d body | %3d sub | profile %-6s | invisible %-3s | %s" % r[1:])
