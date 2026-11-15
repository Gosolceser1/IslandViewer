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
    if nt is None or (nt.findtext("Template") or "") != "SideNotification":
        continue
    sn = nt.find("Values/SideNotification")
    if sn is None:
        continue
    body = (nt.findtext("Values/BaseNotification/NotificationText") or "").strip()
    sub = (nt.findtext("Values/NotificationSubtitle/Subtitle") or "").strip()
    rows.append(dict(
        name=(a.findtext("Values/Standard/Name") or "")[:38],
        guid=a.findtext("Values/Standard/GUID"),
        chars=len(texts.get(body, "")),
        sub=len(texts.get(sub, "")),
        warn=(sn.findtext("IsWarning") or "0").strip(),
        tone=(nt.findtext("Values/BaseNotification/NotificationTone") or "-").strip(),
    ))

print("vanilla SideNotification: %d" % len(rows))
for flag in ("warn",):
    on = [r for r in rows if r[flag] == "1"]
    off = [r for r in rows if r[flag] != "1"]
    print("  IsWarning=1: %d  chars %s" % (len(on), sorted(r["chars"] for r in on)))
    print("  IsWarning=0: %d  max chars %d" % (len(off), max(r["chars"] for r in off)))

sub = [r for r in rows if r["sub"]]
print("  with Subtitle: %d, subtitle chars %d..%d, body chars max %d" % (
    len(sub), min(r["sub"] for r in sub), max(r["sub"] for r in sub),
    max(r["chars"] for r in sub)))

print()
print("top 8 longest bodies:")
for r in sorted(rows, key=lambda r: -r["chars"])[:8]:
    print("  %3d chars | sub %3d | warn %s | %-38s | %s" %
          (r["chars"], r["sub"], r["warn"], r["name"], r["tone"]))

