# Print qword slots starting at VAs (static PE read); mark slots that point into executable sections.
import sys, struct, pefile
pe = pefile.PE(sys.argv[1], fast_load=True)
base = pe.OPTIONAL_HEADER.ImageBase
execs = [(s.VirtualAddress + base, s.VirtualAddress + base + s.Misc_VirtualSize, s.Name.rstrip(b'\0').decode())
         for s in pe.sections if s.Characteristics & 0x20000000]
def sect(va):
    for s in pe.sections:
        if s.VirtualAddress + base <= va < s.VirtualAddress + base + s.Misc_VirtualSize:
            return s.Name.rstrip(b'\0').decode(), bool(s.Characteristics & 0x20000000)
    return '?', False
n = int(sys.argv[2])
for tok in sys.argv[3:]:
    va = int(tok, 16)
    print(f"== {va:#x} in {sect(va)[0]}")
    for i in range(-2, n):
        q = struct.unpack('<Q', pe.get_data(va + 8 * i - base, 8))[0]
        nm, ex = sect(q)
        print(f"  [{i:+d}] {va+8*i:#x}: {q:#x} {'CODE '+nm if ex else nm}")
