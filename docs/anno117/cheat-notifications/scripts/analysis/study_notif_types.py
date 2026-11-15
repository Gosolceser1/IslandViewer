import xml.etree.ElementTree as ET
import collections, statistics

A = r"C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\assets.xml"
T = r"C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\texts_german.xml"

texts = {}
for t in ET.parse(T).getroot().iter("Text"):
    i, v = t.find("LineId"), t.find("Text")
    if i is not None and v is not None and v.text:
        texts[i.text.strip()] = v.text

root = ET.parse(A).getroot()

# ---------------- notification types ----------------
buckets = collections.defaultdict(list)
for asset in root.iter("Asset"):
    if (asset.findtext("Template") or "") != "Notification":
        continue
    nt = asset.find("Values/Notification/NotificationType")
    if nt is None:
        continue
    kind = (nt.findtext("Template") or "?").strip()
    guid = (asset.findtext("Values/Standard/GUID") or "").strip()
    name = (asset.findtext("Values/Standard/Name") or "").strip()
    body = (nt.findtext(".//BaseNotification/NotificationText") or "").strip()
    txt = texts.get(body, "")
    sn = nt.find(".//SideNotification")
    inf = (sn.findtext("Infotip") if sn is not None else None)
    arch = (sn.findtext("IsArchivable") if sn is not None else None)
    buckets[kind].append((len(txt), guid, name, inf, arch))

print("== notification assets per type ==")
for k, rows in sorted(buckets.items(), key=lambda kv: -len(kv[1])):
    lens = [r[0] for r in rows if r[0]]
    line = "%-22s %3d assets" % (k, len(rows))
    if lens:
        line += " | texts %d, chars min %d / median %d / max %d" % (
            len(lens), min(lens), int(statistics.median(lens)), max(lens))
    print(line)

side = buckets.get("SideNotification", [])
print()
print("== SideNotification: Infotip / IsArchivable usage ==")
print("  explicit Infotip=0 :", sum(1 for r in side if r[3] == "0"))
print("  Infotip inherited :", sum(1 for r in side if r[3] != "0"))
print("  IsArchivable=0    :", sum(1 for r in side if r[4] == "0"))
print("  IsArchivable inherit:", sum(1 for r in side if r[4] != "0"))
long_without_tip = [r for r in side if r[0] > 102 and r[3] == "0"]
print("  >102 chars AND tooltip off:", len(long_without_tip))

# ---------------- TextPopup ----------------
popups = []
for asset in root.iter("Asset"):
    if (asset.findtext("Template") or "") != "TextPopup":
        continue
    tp = asset.find("Values/TextPopup")
    if tp is None:
        continue
    kind = (tp.findtext("Type") or "").strip()
    pages = [p.findtext("Text") for p in tp.findall("Pages/Item")]
    lens = [len(texts.get((p or "").strip(), "")) for p in pages]
    popups.append((kind, len(pages), max(lens) if lens else 0,
                   (asset.findtext("Values/Standard/GUID") or "").strip(),
                   (asset.findtext("Values/Standard/Name") or "").strip(),
                   tp.findtext("SidePanelHeader") is not None))

print()
print("== TextPopup assets ==")
print("  total:", len(popups))
print("  by type:", collections.Counter(p[0] for p in popups).most_common())
print("  pages per popup:", collections.Counter(p[1] for p in popups).most_common())
lens = [p[2] for p in popups if p[2]]
if lens:
    print("  longest page text: %d chars (median %d)" % (max(lens), int(statistics.median(lens))))
for p in sorted(popups, key=lambda t: -t[2])[:5]:
    print("   %5d chars | type %-16s pages %d | %s (%s)" % (p[2], p[0], p[1], p[4][:38], p[3]))
