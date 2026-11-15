# Copy Ghidra decompilations (<addr>.gc) into the repo under verified names, line 1 = evidence header.
import os, sys, json
SRC, DST, GAME, SPEC = sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4]
os.makedirs(DST, exist_ok=True)
spec = json.load(open(SPEC, encoding='utf-8'))
n = 0
for addr, (name, status, note) in spec.items():
    found = None
    for d in SRC.split(';'):
        for ext, tool in (('.gc', 'Ghidra 12.3 decompilation, body rebuilt by flow'),
                          ('.bn.c', 'Binary Ninja HLIL via MCP (all pages)')):
            if os.path.exists(os.path.join(d, addr + ext)):
                found = (os.path.join(d, addr + ext), tool, d, ext)
                break
        if found:
            break
    if not found:
        print("MISSING", addr); continue
    src, tool, d, ext = found
    code = open(src, encoding='utf-8').read()
    asm = os.path.join(d, f"{addr}.flow.asm") if ext == '.gc' else os.path.join(d, f"{addr}.bn.asm")
    ins = sum(1 for l in open(asm, encoding='utf-8') if l.startswith('0x') or '\t' in l) if os.path.exists(asm) else 0
    hdr = (f"/* {GAME} 0x{addr} {name} — {status}: {note} | {tool} ({ins} insns); "
           f"see the doc that cites this file. */\n")
    with open(os.path.join(DST, f"{name}_0x{addr}.c"), 'w', encoding='utf-8', newline='\n') as fh:
        fh.write(hdr + code)
    n += 1
print("saved", n, "->", DST)
