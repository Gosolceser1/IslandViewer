# Annotate a Ghidra .asm dump (addr \t insn) with the ASCII string at every LEA/MOV immediate target.
import re, sys, pefile
pe = pefile.PE(sys.argv[1], fast_load=True)
base = pe.OPTIONAL_HEADER.ImageBase
def s_at(va):
    try:
        b = pe.get_data(va - base, 64)
    except Exception:
        return None
    n = b.find(b'\0')
    if n <= 0:
        return None
    t = b[:n]
    if all(32 <= c < 127 for c in t) and len(t) >= 2:
        return t.decode()
    return None
lo = int(sys.argv[3], 16) if len(sys.argv) > 3 else 0
hi = int(sys.argv[4], 16) if len(sys.argv) > 4 else 1 << 64
for line in open(sys.argv[2], encoding='utf-8'):
    a, ins = line.rstrip('\n').split('\t', 1)
    if not (lo <= int(a, 16) < hi):
        continue
    note = ''
    for m in re.finditer(r'0x(14[0-9a-f]{7})', ins):
        st = s_at(int(m.group(1), 16))
        if st:
            note += f'   ; "{st}"'
    print(f'{a}\t{ins}{note}')
