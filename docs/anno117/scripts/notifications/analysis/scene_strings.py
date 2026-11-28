import os, re, collections

S = r"C:\Users\vadim\AppData\Local\Temp\opencode\scenes"

def strings_with_len(d, minlen=4):
    out = []
    i = 0
    n = len(d)
    while i < n:
        # candidate: length byte followed by that many printable bytes
        L = d[i]
        if minlen <= L <= 64 and i + 1 + L <= n:
            seg = d[i+1:i+1+L]
            if all(32 <= c < 127 for c in seg):
                out.append((i, L, seg.decode("ascii")))
                i += 1 + L
                continue
        i += 1
    return out

for name in ("notificationsscene", "textpopupscene", "ls_characternotificationscene", "infotipscene"):
    p = os.path.join(S, name + ".bin")
    if not os.path.exists(p):
        continue
    d = open(p, "rb").read()
    ss = strings_with_len(d)
    print("== %s (%d bytes): %d length-prefixed strings" % (name, len(d), len(ss)))
    for off, L, s in ss:
        print("   %04x  len %2d  %s" % (off, L, s))
    print()
