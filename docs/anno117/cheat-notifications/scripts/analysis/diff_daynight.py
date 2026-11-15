import os, difflib

S = r"C:\Users\vadim\AppData\Local\Temp\opencode\scenes"
A = open(os.path.join(S, "daynightscene.bin"), "rb").read()
B = open(os.path.join(S, "daynightsceneconsole.bin"), "rb").read()

sm = difflib.SequenceMatcher(a=A, b=B, autojunk=False)
print("similarity ratio: %.4f" % sm.ratio())
print()
for tag, i1, i2, j1, j2 in sm.get_opcodes():
    if tag == "equal":
        continue
    print("%-8s A[0x%04x:0x%04x] (%d)  B[0x%04x:0x%04x] (%d)" % (tag, i1, i2, i2 - i1, j1, j2, j2 - j1))
    print("     A: %s" % A[max(0, i1-8):min(len(A), i2+8)].hex(" "))
    print("     B: %s" % B[max(0, j1-8):min(len(B), j2+8)].hex(" "))
