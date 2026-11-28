import os

S = r"C:\Users\vadim\AppData\Local\Temp\opencode\scenes"

def runs(d, minlen=4):
    out = []
    i = 0
    n = len(d)
    while i < n:
        j = i
        while j < n and 32 <= d[j] < 127:
            j += 1
        if j - i >= minlen:
            out.append((i, j - i, d[i:j].decode("ascii")))
        i = max(j, i + 1)
    return out

for name in ("notificationsscene", "textpopupscene", "infotipscene"):
    p = os.path.join(S, name + ".bin")
    d = open(p, "rb").read()
    print("== %s (%d bytes)" % (name, len(d)))
    for off, L, s in runs(d):
        # show 6 bytes of context before, to spot the tag flag
        ctx = d[max(0, off - 3):off].hex(" ")
        print("   %04x  [%s]  %s" % (off, ctx, s))
    print()
