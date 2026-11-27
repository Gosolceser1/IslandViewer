"""Type every FileDB field name by the engine's own read call (Anno 1800 / Anno 117).

py-query script:
    ghidra.ps1 --project <p> py-query tools\\annore\\field_types.py <names.txt> <out.tsv>

<names.txt>: one field name per line (the leaf names of the FileDB paths the reader found).

How a type is found, per name, from the bytes only (no listing analysis is needed):
  1. find the name as a NUL-terminated ASCII and UTF-16 string in every non-executable block
     (the byte before it must be NUL too, so "Name" is not found inside "FileName");
  2. find every `LEA RDX,[rip+disp]` in the executable blocks whose target is one of those strings
     (the readers take the field name as their second argument);
  3. disassemble forward from each LEA to the first CALL, unless RDX is overwritten first: that callee
     is the typed field reader;
  4. classify each distinct callee by its own body: the first `CMP dword ptr [reg],imm` in its first
     instructions is the payload size it requires (the readers check the chunk size before loading).
     Callees with no such compare are reported by address, not guessed.

Output TSV columns: name, encoding, string, site, callee, callee_size.
This is a SEARCH tool: a name can be read by different readers in different serializers, so its
output says where to look, not what type a field has. Types the reader applies come only from a
traced serializer (docs/anno1800/readers/data/ANNO1800-FIELD-TYPES-EXE.tsv).
A summary per callee (sites, size) is printed. Read-only; nothing is saved.
"""
import re
import struct
import sys
from collections import Counter, defaultdict

s = session  # noqa: F821
names_path, out_path = sys.argv[1], sys.argv[2]
names = [n.strip() for n in open(names_path, encoding="utf-8") if n.strip()]

blocks = [b for b in s.mem.getBlocks() if b.isInitialized()]
code_blocks = [b for b in blocks if b.isExecute()]
data_blocks = [b for b in blocks if not b.isExecute()]
CHUNK = 32 << 20


def block_bytes(b):
    lo, hi = b.getStart().getOffset(), b.getEnd().getOffset() + 1
    pos = lo
    while pos < hi:
        n = min(CHUNK, hi - pos)
        yield pos, bytes(s.bytes_at(pos, n))
        pos += n


# 1. strings
patterns = {}
for n in names:
    a = n.encode("ascii", "ignore")
    if not a:
        continue
    patterns[b"\x00" + a + b"\x00"] = (n, "ascii")
    patterns[b"\x00\x00" + n.encode("utf-16-le") + b"\x00\x00"] = (n, "utf16")
targets = {}
for b in data_blocks:
    for base, data in block_bytes(b):
        for pat, (n, enc) in patterns.items():
            start = 0
            while True:
                i = data.find(pat, start)
                if i < 0:
                    break
                skip = 1 if enc == "ascii" else 2
                targets[base + i + skip] = (n, enc)
                start = i + 1
print(f"{len(targets)} string location(s) for {len(names)} name(s)")

# 2. LEA r64,[rip+disp32]: REX.W(48/4C) 8D modrm(mod=00, rm=101)
lea = re.compile(rb"[\x48\x4c]\x8d[\x05\x0d\x15\x1d\x25\x2d\x35\x3d]", re.S)
sites = []
for b in code_blocks:
    for base, data in block_bytes(b):
        for m in lea.finditer(data):
            i = m.start()
            if i + 7 > len(data):
                continue
            tgt = base + i + 7 + struct.unpack_from("<i", data, i + 3)[0]
            if tgt in targets:
                sites.append((base + i, tgt))
print(f"{len(sites)} LEA site(s)")

# 3. first CALL after each LEA whose destination is RDX: every typed reader takes the field name as
#    its second argument (archive in RCX, name in RDX), e.g. 0x141ddeb32 LEA RDX,[0x145201db0 "MinY"].
rows = []
for site, tgt in sites:
    callee = ""
    listing = s.disasm(hex(site), hex(site + 0x40)) or []
    if not listing or not listing[0][1].upper().replace(" ", "").startswith("LEARDX,"):
        continue
    for addr, text_, _fn in listing[1:]:
        u = text_.upper()
        if re.match(r"(LEA|MOV|XOR|POP)\s+RDX,", u):
            break  # the name argument was overwritten before any call
        if u.startswith("CALL"):
            m = re.search(r"0X([0-9A-F]+)", u)
            callee = m.group(1).lower() if m else u
            break
        if u.startswith(("RET", "JMP")):
            break
    n, enc = targets[tgt]
    rows.append([n, enc, f"{tgt:x}", f"{site:x}", callee])

# 4. size check in each callee body
size_of = {}
cmp_imm = re.compile(r"CMP\s+DWORD PTR \[R\w+\],0X([0-9A-F]+)")
for callee in {r[4] for r in rows if re.fullmatch(r"[0-9a-f]+", r[4] or "")}:
    size = ""
    for addr, text_, _fn in s.disasm("0x" + callee, hex(int(callee, 16) + 0x180), 80) or []:
        m = cmp_imm.search(text_.upper().replace(" PTR", " PTR"))
        if m:
            size = str(int(m.group(1), 16))
            break
    size_of[callee] = size

with open(out_path, "w", encoding="utf-8") as f:
    f.write("name\tencoding\tstring\tsite\tcallee\tcallee_size\n")
    for r in rows:
        f.write("\t".join(r + [size_of.get(r[4], "")]) + "\n")

per = Counter(r[4] for r in rows)
print("callee        sites  size")
for callee, c in per.most_common(40):
    print(f"{callee:>12} {c:6}  {size_of.get(callee, '')}")
typed = defaultdict(set)
for r in rows:
    if size_of.get(r[4]):
        typed[r[0]].add(size_of[r[4]])
print(f"{len(typed)} of {len(names)} name(s) reach a size-checked reader; {sum(1 for v in typed.values() if len(v) > 1)} with more than one size")
print(f"-> {out_path}")
