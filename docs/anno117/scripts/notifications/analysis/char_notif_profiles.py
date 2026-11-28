import xml.etree.ElementTree as ET
import collections, statistics

A = r"C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\assets.xml"
T = r"C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\texts_german.xml"

texts = {}
for e in ET.parse(T).getroot().iter("Text"):
    i, v = e.find("LineId"), e.find("Text")
    if i is not None and v is not None and v.text:
        texts[i.text.strip()] = v.text

root = ET.parse(A).getroot()

# asset index by GUID for name/template
idx = {}
for a in root.iter("Asset"):
    g = (a.findtext("Values/Standard/GUID") or "").strip()
    if g:
        idx[g] = a

profiles = collections.Counter()
rows = []
for a in root.iter("Asset"):
    if (a.findtext("Template") or "") != "Notification":
        continue
    nt = a.find("Values/Notification/NotificationType")
    if nt is None or (nt.findtext("Template") or "") != "CharacterNotification":
        continue
    cn = nt.find("Values/CharacterNotification")
    prof = (cn.findtext("Profile") or "").strip() if cn is not None else ""
    body = (nt.findtext(".//BaseNotification/NotificationText") or "").strip()
    sub = (nt.findtext(".//Subtitle") or "").strip()
    inv = (cn.findtext("IsInvisible") if cn is not None else None)
    profiles[prof] += 1
    rows.append((prof, len(texts.get(body, "")), len(texts.get(sub, "")),
                 (a.findtext("Values/Standard/Name") or "")[:40], inv))

print("CharacterNotification assets:", len(rows))
print("profiles:", profiles.most_common(10))
print("empty profile count:", profiles.get("", 0))
print()
for prof, n, sub, name, inv in sorted(rows, key=lambda r: -r[1])[:8]:
    pa = idx.get(prof)
    pname = pa.findtext("Values/Standard/Name") if pa is not None else "?"
    ptpl = pa.findtext("Template") if pa is not None else "?"
    print("  body %3d  sub %3d  profile %-6s (%-22s %-14s)  %s  invisible=%s" %
          (n, sub, prof, (pname or "?")[:22], ptpl, name, inv))

lens = [r[1] for r in rows if r[1]]
print()
print("body chars: %d..%d median %d" % (min(lens), max(lens), int(statistics.median(lens))))
