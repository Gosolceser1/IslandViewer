import xml.etree.ElementTree as ET
import collections, statistics

VAN = r"C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\assets.xml"
SERP = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\mods\Cheat Keybinds (Serp)\data\base\config\export\assets.xml"
VT = r"C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\texts_german.xml"
ST = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\mods\Cheat Keybinds (Serp)\data\base\config\gui\texts_german.xml"

vtexts = {}
for e in ET.parse(VT).getroot().iter("Text"):
    i, v = e.find("LineId"), e.find("Text")
    if i is not None and v is not None and v.text:
        vtexts[i.text.strip()] = v.text
stexts = {}
for t in ET.parse(ST).getroot().findall("ModOp/Text"):
    stexts[t.find("LineId").text.strip()] = t.find("Text").text or ""


def flag_counts(sn_list, tag):
    c = collections.Counter()
    for sn in sn_list:
        v = sn.findtext(tag)
        c["(inherit)" if v is None else v.strip()] += 1
    return dict(c)


print("== SideNotification flags: vanilla (136) vs Serp (30) ==")
van_sn, serp_sn = [], []
for a in ET.parse(VAN).getroot().iter("Asset"):
    nt = a.find("Values/Notification/NotificationType")
    if nt is not None and (nt.findtext("Template") or "") == "SideNotification":
        van_sn.extend(nt.iter("SideNotification"))
for a in ET.parse(SERP).getroot().iter("Asset"):
    serp_sn.extend(a.iter("SideNotification"))

for tag in ("Infotip", "IsArchivable", "IsSilent", "IsWarning", "HasJumpLocation", "NotificationPriority"):
    print("  %-22s vanilla %-38s serp %s" % (tag, flag_counts(van_sn, tag), flag_counts(serp_sn, tag)))

# priority lives in BaseNotification
vp = collections.Counter()
for a in ET.parse(VAN).getroot().iter("Asset"):
    nt = a.find("Values/Notification/NotificationType")
    if nt is not None and (nt.findtext("Template") or "") == "SideNotification":
        vp[(nt.findtext(".//BaseNotification/NotificationPriority") or "(inherit)").strip()] += 1
sp = collections.Counter()
for a in ET.parse(SERP).getroot().iter("Asset"):
    for bn in a.iter("BaseNotification"):
        if bn.find("NotificationText") is not None:
            sp[(bn.findtext("NotificationPriority") or "(inherit)").strip()] += 1
print("  %-22s vanilla %-38s serp %s" % ("Priority (Base)", dict(vp), dict(sp)))

print()
print("== SideNotification text lengths ==")
vl = []
for a in ET.parse(VAN).getroot().iter("Asset"):
    nt = a.find("Values/Notification/NotificationType")
    if nt is None or (nt.findtext("Template") or "") != "SideNotification":
        continue
    body = (nt.findtext(".//BaseNotification/NotificationText") or "").strip()
    if body in vtexts:
        vl.append(len(vtexts[body]))
sl = []
for a in ET.parse(SERP).getroot().iter("Asset"):
    for bn in a.iter("BaseNotification"):
        body = (bn.findtext("NotificationText") or "").strip()
        if body in stexts:
            sl.append(len(stexts[body]))
print("  vanilla n=%d  %d..%d  median %d" % (len(vl), min(vl), max(vl), statistics.median(vl)))
print("  serp    n=%d  %d..%d  median %d" % (len(sl), min(sl), max(sl), statistics.median(sl)))

print()
print("== Trigger assets: how vanilla fires notifications ==")
cond = collections.Counter()
auto = collections.Counter()
acts = collections.Counter()
for a in ET.parse(VAN).getroot().iter("Asset"):
    if (a.findtext("Template") or "") != "Trigger":
        continue
    for ta in a.iter("TriggerAction"):
        tpl = (ta.findtext("Template") or "").strip()
        if "Notification" not in tpl and "Popup" not in tpl:
            continue
        acts[tpl] += 1
        cond[(ta.getparent().findtext("../TriggerCondition/Template") if hasattr(ta, "getparent") else
              (a.findtext("Values/Trigger/TriggerCondition/Template") or "?"))] += 1
        auto[(a.findtext("Values/TriggerSetup/AutoRegisterTrigger") or "(absent)").strip()] += 1
print("  notification/popup trigger actions:", dict(acts))
print("  AutoRegisterTrigger:", dict(auto))
