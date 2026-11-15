"""Independent cross-check of pe_map.py using pefile (verification only; the published
parser is stdlib-only).  Read-only.

Usage:
    python crosscheck.py <Anno1800.exe> <pe_map.json>
"""
import json
import sys

import pefile

path = sys.argv[1]
pe = pefile.PE(path, fast_load=False)
d = json.load(open(sys.argv[2]))

print("machine", hex(pe.FILE_HEADER.Machine), "sections", pe.FILE_HEADER.NumberOfSections)
print("timestamp", pe.FILE_HEADER.TimeDateStamp,
      "checksum_field", hex(pe.OPTIONAL_HEADER.CheckSum),
      "pefile_checksum", hex(pe.generate_checksum()))
print("entry", hex(pe.OPTIONAL_HEADER.AddressOfEntryPoint),
      "imagebase", hex(pe.OPTIONAL_HEADER.ImageBase))

exp = [e for e in pe.DIRECTORY_ENTRY_EXPORT.symbols]
print("exports", len(exp), "names", sum(1 for e in exp if e.name),
      "forwarders", sum(1 for e in exp if e.forwarder))
print("export dll name", pe.DIRECTORY_ENTRY_EXPORT.name)

imp = []
for entry in pe.DIRECTORY_ENTRY_IMPORT:
    n = len(entry.imports)
    imp.append((entry.dll.decode(), n))
print("imports", sum(n for _, n in imp), "dlls", len(imp))
print("import top", sorted(imp, key=lambda x: -x[1])[:5])

if hasattr(pe, "DIRECTORY_ENTRY_DELAY_IMPORT"):
    dly = [(e.dll.decode(), len(e.imports)) for e in pe.DIRECTORY_ENTRY_DELAY_IMPORT]
    print("delay", sum(n for _, n in dly), "dlls", len(dly), dly)
else:
    print("delay none")

print("pdata entries", (pe.OPTIONAL_HEADER.DATA_DIRECTORY[3].Size // 12)
      if len(pe.OPTIONAL_HEADER.DATA_DIRECTORY) > 3 else None)
print("reloc blocks/entries",
      len(pe.DIRECTORY_ENTRY_BASERELOC),
      sum(len(b.entries) for b in pe.DIRECTORY_ENTRY_BASERELOC))
tls_callbacks = []
tls = pe.DIRECTORY_ENTRY_TLS.struct
if tls.AddressOfCallBacks:
    rva = tls.AddressOfCallBacks - pe.OPTIONAL_HEADER.ImageBase
    for i in range(16):
        v = pe.get_qword_at_rva(rva + i * 8)
        if not v:
            break
        tls_callbacks.append(v)
print("tls callbacks", [hex(c) for c in tls_callbacks], "raw", hex(tls.StartAddressOfRawData), hex(tls.EndAddressOfRawData))
print("loadcfg guardflags", hex(pe.DIRECTORY_ENTRY_LOAD_CONFIG.struct.GuardFlags),
      "size", pe.DIRECTORY_ENTRY_LOAD_CONFIG.struct.Size)
print("resources", len(pe.DIRECTORY_ENTRY_RESOURCE.entries), "types")
for t in pe.DIRECTORY_ENTRY_RESOURCE.entries:
    print("  ", t.id, t.name, len(t.directory.entries))
print("debug types", [e.struct.Type for e in pe.DIRECTORY_ENTRY_DEBUG])

# compare with our json
ok = True
if len(exp) != d["exports"]["entries_count"]:
    ok = False
    print("MISMATCH exports", len(exp), d["exports"]["entries_count"])
if sum(n for _, n in imp) != d["imports"]["total"]:
    ok = False
    print("MISMATCH imports")
print("CROSSCHECK", "PASS" if ok else "DIFF")
