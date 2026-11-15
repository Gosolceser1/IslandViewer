import subprocess, os

RD = r"C:\Users\vadim\Desktop\IslandEditor-Old\tools\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe"
GAME = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana"
OUT = r"C:\Users\vadim\AppData\Local\Temp\opencode\scenes"
os.makedirs(OUT, exist_ok=True)

PAIRS = [("cursorscene", "cursorsceneconsole"),
         ("daynightscene", "daynightsceneconsole"),
         ("gamepadbuttonpromptscene", "gamepadbuttonpromptsceneconsole"),
         ("ubisoftoverlayscene", "ubisoftoverlaysceneconsole")]

data = {}
for a, b in PAIRS:
    for n in (a, b):
        p = os.path.join(OUT, n + ".bin")
        if not os.path.exists(p):
            subprocess.run([RD, "read", GAME, "data/ui/studio/generated/" + n, p], capture_output=True, text=True)
        if os.path.exists(p):
            data[n] = open(p, "rb").read()

for a, b in PAIRS:
    if a not in data or b not in data:
        print(a, b, "missing")
        continue
    A, B = data[a], data[b]
    print("== %s (%d) vs %s (%d)" % (a, len(A), b, len(B)))
    n = min(len(A), len(B))
    diffs = [i for i in range(n) if A[i] != B[i]]
    print("   differing bytes in common prefix: %d" % len(diffs))
    if diffs:
        lo, hi = diffs[0], diffs[-1]
        print("   first diff 0x%04x, last 0x%04x" % (lo, hi))
        for i in diffs[:12]:
            print("     @0x%04x  %02x -> %02x   ctx A %s | B %s" %
                  (i, A[i], B[i], A[max(0, i-4):i+6].hex(" "), B[max(0, i-4):i+6].hex(" ")))
    # common suffix?
    k = 0
    while k < n and A[len(A)-1-k] == B[len(B)-1-k]:
        k += 1
    print("   common suffix bytes: %d" % k)
    print()
