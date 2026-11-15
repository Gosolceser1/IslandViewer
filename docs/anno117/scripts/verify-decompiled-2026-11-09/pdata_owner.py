# Map call sites to the covering .pdata RUNTIME_FUNCTION and its primary (unchained) begin.
import sys, struct, bisect, re, pefile
pe = pefile.PE(sys.argv[1], fast_load=True)
base = pe.OPTIONAL_HEADER.ImageBase
d = pe.OPTIONAL_HEADER.DATA_DIRECTORY[3]
raw = pe.get_data(d.VirtualAddress, d.Size)
ents = [struct.unpack_from('<III', raw, i) for i in range(0, len(raw) - 11, 12)]
begins = [e[0] for e in ents]
def primary(i):
    # follow UNW_FLAG_CHAININFO (flag 4) back to the parent entry
    b, e, u = ents[i]
    seen = 0
    while seen < 16:
        hdr = pe.get_data(u & ~3, 4)
        flags = hdr[0] >> 3
        if not (flags & 4):
            return b
        cnt = hdr[2]
        off = 4 + ((cnt + 1) & ~1) * 2
        pb, pe_, pu = struct.unpack('<III', pe.get_data((u & ~3) + off, 12))
        b, u = pb, pu
        seen += 1
    return b
for tok in sys.argv[2:]:
    va = int(tok, 16); rva = va - base
    i = bisect.bisect_right(begins, rva) - 1
    if i >= 0 and ents[i][0] <= rva < ents[i][1]:
        print(f"{va:#x}\tentry {ents[i][0]+base:#x}..{ents[i][1]+base:#x}\tfunc {primary(i)+base:#x}")
    else:
        print(f"{va:#x}\tno .pdata cover")
