"""List the executable's PE exports (name -> RVA), which is where the Python bridge lives."""
import struct
import sys

exe = sys.argv[1]
b = open(exe, "rb").read()
e = struct.unpack_from("<I", b, 0x3C)[0]
coff = e + 4
nsec = struct.unpack_from("<H", b, coff + 2)[0]
opt = coff + 20
opt_size = struct.unpack_from("<H", b, coff + 16)[0]
magic = struct.unpack_from("<H", b, opt)[0]
dd = opt + (0x70 if magic == 0x20B else 0x60)
exp_rva, exp_size = struct.unpack_from("<II", b, dd)
print("export dir rva", hex(exp_rva), "size", exp_size)

secs = []
table = opt + opt_size
for i in range(nsec):
    o = table + i * 40
    name = b[o:o + 8].split(b"\0")[0].decode("ascii", "ignore")
    vsize, va, rawsize, rawptr = struct.unpack_from("<IIII", b, o + 8)
    secs.append((name, va, max(vsize, rawsize), rawptr, rawsize))


def off(va):
    for _n, sva, vsz, rawptr, rawsize in secs:
        if sva <= va < sva + vsz:
            return rawptr + (va - sva)
    return None


o = off(exp_rva)
nfuncs = struct.unpack_from("<I", b, o + 0x14)[0]
nnames = struct.unpack_from("<I", b, o + 0x18)[0]
funcs_rva = struct.unpack_from("<I", b, o + 0x1C)[0]
names_rva = struct.unpack_from("<I", b, o + 0x20)[0]
ords_rva = struct.unpack_from("<I", b, o + 0x24)[0]
print("names", nnames, "functions", nfuncs)

names_o, funcs_o, ords_o = off(names_rva), off(funcs_rva), off(ords_rva)
out = []
for i in range(nnames):
    name_rva = struct.unpack_from("<I", b, names_o + i * 4)[0]
    no = off(name_rva)
    end = b.find(b"\0", no)
    nm = b[no:end].decode("ascii", "ignore")
    ordinal = struct.unpack_from("<H", b, ords_o + i * 2)[0]
    fn_rva = struct.unpack_from("<I", b, funcs_o + ordinal * 4)[0]
    out.append((nm, fn_rva))

print("first 10 exports:", [(n, hex(0x140000000 + r)) for n, r in out[:10]])
py = [(n, 0x140000000 + r) for n, r in out if n.startswith("PyInit_")]
print("PyInit exports:", [(n, hex(a)) for n, a in py])
open(sys.argv[2], "w", encoding="utf-8", newline="\n").write(
    "name\taddress\n" + "".join(f"{n}\t0x{a:x}\n" for n, a in out))
print("wrote", sys.argv[2], len(out), "exports")
