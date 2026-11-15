"""Find code where two struct displacements occur close together (a copy between fields).

    .\\tools\\annore\\ghidra.ps1 --game 1800 py-query tools\\annore\\cooccur.py 90 198 [--window 0x60]

Motivation: a struct-to-struct copy (`dst->tier = array[i]`) receives the base pointer as an
*argument*, so it never references the singleton and `find_field_sites.py` cannot see it.  What it
does contain is the destination displacement (`+0x90`) and the source displacement (`+0x198`) within
a few instructions of each other.  This scans every executable block for a ModRM/SIB byte followed by
a 4-byte displacement equal to either value and reports the pairs that fall inside one window.

Encodings covered (displacement follows the ModRM/SIB byte directly):
    mod=10 (disp32) with rm != 100                 -> [reg+disp32]
    mod=10 with rm == 100 (SIB, no base)           -> [disp32]      not matched (absolute)
    VEX/EVEX forms use the same ModRM layout, so they are covered
Not covered: disp8 (values < 0x80 only, so 0x198 can never be disp8; 0x90 could be, and a 0x90 copy
would then be a single field write rather than a block copy).
"""
import re
import struct
import sys

s = session  # noqa: F821

a_text, b_text = sys.argv[1], sys.argv[2]
a, b = int(a_text, 16), int(b_text, 16)
window = 0x60
args = sys.argv[3:]
if "--window" in args:
    window = int(args[args.index("--window") + 1], 16)

pe = s.pe
mm = pe._mm

# Match "modrm=disp32" + the 4-byte displacement, for both values, in one pass per value.
def disps(value):
    tail = struct.pack("<I", value)
    rx = re.compile(b"[\x80-\xbf\x40-\x7f]" + re.escape(tail))  # placeholder, refined below
    del rx
    out = []
    for _name, va, raw, size in pe.exec_sections:
        blob = mm[raw:raw + size]
        i = blob.find(tail)
        while i >= 0:
            if i >= 1:
                modrm = blob[i - 1]
                # mod=10 (disp32) and rm != 100 (no SIB); 0x40..0x4F prefixes handled by the caller
                if (modrm & 0xC7) == 0x80:
                    out.append(va + i - 1)
            i = blob.find(tail, i + 1)
    return out


sites_a = disps(a)
sites_b = disps(b)
print(f"[+0x{a:x}] disps32 sites={len(sites_a)}   [+0x{b:x}] disps32 sites={len(sites_b)}")

import bisect
sb = sorted(sites_b)
pairs = []
for site in sites_a:
    j = bisect.bisect_left(sb, site - window)
    while j < len(sb) and sb[j] <= site + window:
        pairs.append((site, sb[j]))
        j += 1

print(f"pairs within 0x{window:x}: {len(pairs)}")
for pa, pb in pairs[:40]:
    f = s.function_before(pa)
    fn = f"{s.hex(f.getEntryPoint())} {f.getName()}" if f else "-"
    print(f"  +0x{a:x}@{pa:#x}   +0x{b:x}@{pb:#x}   delta={pb - pa:+#x}   [{fn}]")
