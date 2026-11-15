"""Find the code that reads given fields of an object held in a global pointer.

py-query script:  ghidra.ps1 --project <p> py-query tools\\annore\\field_readers.py <global> <off> [<off>...]
Scans .text for RIP-relative loads of <global> (`MOV reg,[rip+disp]`, opcode 8B), then follows the
loaded register through the next instructions and prints every memory access `[reg+<off>]`
before the register is overwritten. Read-only; nothing is saved.
"""
import re
import struct
import sys

s = session  # noqa: F821
glob = int(sys.argv[1], 16)
offsets = {int(o, 16) for o in sys.argv[2:]}
text = [b for b in s.mem.getBlocks() if b.getName() == ".text"][0]
lo, hi = text.getStart().getOffset(), text.getEnd().getOffset()

# Raw scan of .text in chunks for REX.W 8B /r with RIP-relative modrm (mod=00, rm=101).
sites = []
CHUNK = 16 << 20
pos = lo
while pos < hi:
    n = min(CHUNK + 7, hi - pos)
    data = bytes(s.bytes_at(pos, n))
    for m in re.finditer(rb"[\x48\x4c]\x8b[\x05\x0d\x15\x1d\x25\x2d\x35\x3d]", data):
        i = m.start()
        if i + 7 > len(data):
            continue
        disp = struct.unpack("<i", data[i + 3:i + 7])[0]
        if pos + i + 7 + disp == glob:
            sites.append(pos + i)
    pos += CHUNK
print(f"{len(sites)} load(s) of 0x{glob:x} in .text")

REG = r"(R[A-Z0-9]+|E[A-Z]{2})"
hits = 0
for site in sites:
    rows = s.disasm(hex(site), hex(site + 0x90))
    if not rows:
        continue
    m = re.match(r"MOV\s+(\w+),", rows[0][1].upper())
    if not m:
        continue
    reg = m.group(1)
    for addr, text_, fn in rows[1:]:
        u = text_.upper().replace(" ", "")
        for off in offsets:
            if re.search(rf"\[{reg}\+0X{off:X}\]", u):
                f = s.fm.getFunctionContaining(s.addr(addr))
                print(f"  0x{addr}  +0x{off:x}  {text_}   (load 0x{site:x}, {f.getName() if f else 'no function'})")
                hits += 1
        if re.match(rf"(MOV|LEA|XOR|POP)\w*{reg},", u):
            break  # register overwritten
print(f"{hits} access(es)")
