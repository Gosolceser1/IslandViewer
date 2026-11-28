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


def s(node):
    if node is None or (node.text or "").strip() == "":
        return 0
    return len(texts.get(node.text.strip(), ""))


# 1) the "?" bucket: notification assets without an explicit NotificationType/Template
print("== notification assets with no NotificationType template (sample) ==")
n = 0
for asset in root.iter("Asset"):
    if (asset.findtext("Template") or "") != "Notification":
        continue
    nt = asset.find("Values/Notification/NotificationType")
    if nt is None:
        continue
    tpl = nt.findtext("Template")
    if tpl:
        continue
    n += 1
    if n <= 3:
        print("  GUID", asset.findtext("Values/Standard/GUID"),
              "| Name", (asset.findtext("Values/Standard/Name") or "")[:45])
        for grp in nt:
            print("     group:", grp.tag,
                  "| keys:", [c.tag for c in grp][:8])
print("  total without explicit template:", n)

# 2) per-type text surface: which fields carry text and how long the vanilla texts are
print()
print("== text fields used per notification type (vanilla) ==")
per_type = collections.defaultdict(lambda: collections.defaultdict(list))
for asset in root.iter("Asset"):
    if (asset.findtext("Template") or "") != "Notification":
        continue
    nt = asset.find("Values/Notification/NotificationType")
    if nt is None:
        continue
    kind = (nt.findtext("Template") or "(default CharacterNotification)").strip()
    for elem in nt.iter():
        if elem.tag in ("Template", "Notification", "NotificationType", "Values", "Standard"):
            continue
        if len(elem) == 0 and (elem.text or "").strip():
            ln = s(elem)
            if ln:
                per_type[kind][elem.tag].append(ln)

for kind, fields in sorted(per_type.items()):
    print(" ", kind)
    for f, lens in sorted(fields.items(), key=lambda kv: -len(kv[1])):
        if len(lens) < 2:
            continue
        print("    %-34s n=%-3d chars %d..%d (median %d)" %
              (f, len(lens), min(lens), max(lens), int(statistics.median(lens))))

# 3) popups: pages + side panel
print()
print("== popup types: page text budget ==")
for tpl in ("TextPopup", "ExplainerPopup"):
    rows = []
    for asset in root.iter("Asset"):
        if (asset.findtext("Template") or "") != tpl:
            continue
        body = asset.find("Values/" + tpl)
        if body is None:
            continue
        lens = [s(p.find("Text")) for p in body.findall("Pages/Item")]
        fields = {c.tag: s(c) for c in body if len(c) == 0}
        rows.append((max(lens) if lens else 0, asset.findtext("Values/Standard/GUID"),
                     (asset.findtext("Values/Standard/Name") or "")[:40], len(lens), fields))
    rows.sort(reverse=True)
    print(" ", tpl, "assets:", len(rows))
    for r in rows[:4]:
        print("    %5d chars | pages %d | %s (%s) | fields %s" %
              (r[0], r[3], r[2], r[1], {k: v for k, v in r[4].items() if v}))
