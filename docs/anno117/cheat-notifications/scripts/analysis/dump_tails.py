import os

S = r"C:\Users\vadim\AppData\Local\Temp\opencode\scenes"
a = open(os.path.join(S, "notificationsscene.bin"), "rb").read()
b = open(os.path.join(S, "textpopupscene.bin"), "rb").read()
c = open(os.path.join(S, "ls_characternotificationscene.bin"), "rb").read()

print("notificationsscene", len(a), " textpopupscene", len(b), " ls_character", len(c))
print()
for name, d in (("notificationsscene", a), ("textpopupscene", b), ("ls_characternotification", c)):
    print("=== %s tail (from 0x190) ===" % name)
    for off in range(0x190, len(d), 16):
        chunk = d[off:off+16]
        print("  %04x  %-47s  %s" % (off, chunk.hex(" "), "".join(chr(x) if 32 <= x < 127 else "." for x in chunk)))
    print()
