import subprocess, os, math, collections, struct

RD = r"C:\Users\vadim\Desktop\IslandEditor-Old\tools\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe"
GAME = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana"
OUT = r"C:\Users\vadim\AppData\Local\Temp\opencode\scenes"
os.makedirs(OUT, exist_ok=True)

NAMES = ["notificationsscene", "ls_characternotificationscene", "ubisoftnotificationscene",
         "needsunlocknotificationscene", "textpopupscene", "infotipscene"]

files = {}
for n in NAMES:
    dst = os.path.join(OUT, n + ".bin")
    subprocess.run([RD, "read", GAME, "data/ui/studio/generated/" + n, dst],
                   capture_output=True, text=True)
    if os.path.exists(dst):
        files[n] = open(dst, "rb").read()

for n, d in files.items():
    print("%-32s %6d  head %s" % (n, len(d), d[:24].hex()))
    ents = []
    for i in range(0, len(d), 256):
        blk = d[i:i+256]
        c = collections.Counter(blk)
        e = -sum((v/len(blk)) * math.log2(v/len(blk)) for v in c.values())
        ents.append(round(e, 2))
    print("    entropy/256B:", ents[:10])
    # repeated 16-byte blocks?
    blocks = [d[i:i+16] for i in range(0, len(d), 16)]
    dup = len(blocks) - len(set(blocks))
    print("    16B blocks:", len(blocks), "distinct:", len(set(blocks)), "dups:", dup)
