"""Extract the name->id registry built by FUN_1400010b0 from its decompiled body.

The decompiler lays the entries out as
    uStack_XXX = 0x<id>;
    puStack_YYY = &UNK_<va>;
so consecutive (id, pointer) lines are one entry. Names are read from the executable at the
pointer VA.
"""
import re
import struct
import sys

exe, src, out = sys.argv[1], sys.argv[2], sys.argv[3]
b = open(exe, "rb").read()
BASE = 0x140000000

e = struct.unpack_from("<I", b, 0x3C)[0]
coff = e + 4
nsec = struct.unpack_from("<H", b, coff + 2)[0]
opt = coff + 20
opt_size = struct.unpack_from("<H", b, coff + 16)[0]
table = opt + opt_size
secs = []
for i in range(nsec):
    o = table + i * 40
    name = b[o:o + 8].split(b"\0")[0].decode("ascii", "ignore")
    vsize, va, rawsize, rawptr = struct.unpack_from("<IIII", b, o + 8)
    secs.append((name, va, max(vsize, rawsize), rawptr, rawsize))


def read_cstr(va):
    for _n, sva, vsz, rawptr, rawsize in secs:
        if sva <= va - BASE < sva + vsz:
            off = rawptr + (va - BASE - sva)
            end = b.find(b"\0", off)
            if 0 <= end - off < 512:
                return b[off:end].decode("ascii", "ignore")
    return None


id_re = re.compile(r"^\s*(?:auStack_\w+\[\d+\]|uStack_\w+)\s*=\s*(0x[0-9a-fA-F]+);")
# A name pointer can be written to any stack slot, including the last one (`uStack_10`), so the
# variable prefix must not be restricted to `puStack_`. The `&` distinguishes it from an id.
ptr_re = re.compile(r"^\s*(?:[A-Za-z]*Stack_\w+)(?:\[\d+\])?\s*=\s*&(?:UNK_|DAT_)?([0-9a-fA-F]+);")

entries = []
pending = None
for line in open(src, encoding="utf-8"):
    m = id_re.match(line)
    if m:
        pending = int(m.group(1), 16)
        continue
    m = ptr_re.match(line)
    if m and pending is not None:
        va = int(m.group(1), 16)
        if va < BASE:
            va += BASE
        nm = read_cstr(va)
        if nm:
            entries.append((pending, nm, va))
        pending = None

# dedupe consecutive duplicates
seen, uniq = set(), []
for e in entries:
    if e[:2] in seen:
        continue
    seen.add(e[:2])
    uniq.append(e)

with open(out, "w", encoding="utf-8", newline="\n") as fh:
    fh.write("id\tname\tstring_address\n")
    for i, nm, va in uniq:
        fh.write(f"0x{i:08x}\t{nm}\t0x{va:x}\n")

print("entries", len(uniq))
ph = [e for e in uniq if e[1].startswith("Phoenix::")]
print("phoenix", len(ph))
for i, nm, _va in ph:
    print(f"  0x{i:08x}  {nm}")
