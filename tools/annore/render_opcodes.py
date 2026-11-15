# Dump every render-message opcode: its name (table 0x1451f0d10, one 8-byte char* per opcode) and its
# dispatcher case address (jump table 0x141c53648, one 4-byte RVA per opcode, opcodes 0..0x152,
# CMP EDX,0x152 in ProcessRenderMessage 0x141c46150). Both tables are read as bytes; nothing inferred.
import struct

import os
OUT_PATH = os.environ.get("RENDER_OPCODES_OUT", "render_opcodes.tsv")
api = session.api
IMAGE = 0x140000000
COUNT = 0x153
names_raw = bytes(api.getBytes(toAddr("1451f0d10"), COUNT * 8))
jump_raw = bytes(api.getBytes(toAddr("141c53648"), COUNT * 4))


def cstr(addr):
    raw = bytes(api.getBytes(toAddr("%x" % addr), 96))
    end = raw.find(b"\x00")
    return raw[: end if end >= 0 else len(raw)].decode("ascii", "replace")


rows = []
for op in range(COUNT):
    name_ptr = struct.unpack_from("<Q", names_raw, op * 8)[0]
    case = IMAGE + struct.unpack_from("<I", jump_raw, op * 4)[0]
    name = cstr(name_ptr) if IMAGE <= name_ptr < IMAGE + 0x20000000 else "?"
    rows.append((op, name, case))

with open(OUT_PATH, "w", encoding="utf-8") as f:
    f.write("opcode\tname\tcase\n")
    for op, name, case in rows:
        f.write("0x%03x\t%s\t0x%x\n" % (op, name, case))
print("wrote", len(rows), "opcodes ->", OUT_PATH)
