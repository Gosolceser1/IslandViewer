import xml.etree.ElementTree as ET
import statistics

BASE = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\mods\Cheat Keybinds (Serp)\data\base\config\gui"
VAN = r"C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\texts_german.xml"


def serp(fn):
    out = {}
    for t in ET.parse(BASE + "\\" + fn).getroot().findall("ModOp/Text"):
        out[t.find("LineId").text.strip()] = t.find("Text").text or ""
    return out


de = serp("texts_german.xml")
en = serp("texts_english.xml")
van = {}
for e in ET.parse(VAN).getroot().iter("Text"):
    i, v = e.find("LineId"), e.find("Text")
    if i is not None and v is not None and v.text:
        van[i.text.strip()] = v.text

bodies = [k for k in de if 1500001221 <= int(k) <= 1500001255]
rows = []
for k in sorted(bodies):
    rows.append((len(de.get(k, "")), len(en.get(k, "")), k))

print("body texts (selection notices):", len(rows))
print("DE chars: min %d median %d max %d" % (min(r[0] for r in rows),
                                             statistics.median([r[0] for r in rows]),
                                             max(r[0] for r in rows)))
print("EN chars: min %d median %d max %d" % (min(r[1] for r in rows),
                                             statistics.median([r[1] for r in rows]),
                                             max(r[1] for r in rows)))
print("longer in DE by >20 chars:", sum(1 for r in rows if r[0] - r[1] > 20))

vl = [len(v) for v in van.values() if v]
vl.sort()
print()
print("vanilla text corpus: n=%d, p50=%d, p90=%d, p99=%d, max=%d" % (
    len(vl), vl[len(vl)//2], vl[int(len(vl)*0.9)], vl[int(len(vl)*0.99)], vl[-1]))
over150 = sum(1 for r in rows if r[0] > 150)
print("serp bodies >150 chars:", over150, "of", len(rows))
print()
for r in sorted(rows, reverse=True)[:6]:
    print("  %s  DE %3d / EN %3d  | %s" % (r[2], r[0], r[1], de[r[2]].split("\n")[0][:52]))
