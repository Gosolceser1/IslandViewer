# Per file: compare Binary Ninja dump's called sub_ addresses with direct CALL/JMP targets in the
# Ghidra flow disassembly, and string literals with LEA-string targets. Also check first statement.
import os, re, sys, glob, pefile
D, V, EXE = sys.argv[1], sys.argv[2], sys.argv[3]
pe = pefile.PE(EXE, fast_load=True); base = pe.OPTIONAL_HEADER.ImageBase
def s_at(va):
    try: b = pe.get_data(va - base, 128)
    except Exception: return None
    n = b.find(b'\0')
    if n < 1: return None
    t = b[:n]
    return t.decode() if all(32 <= c < 127 for c in t) else None
for f in sorted(glob.glob(os.path.join(D, '*.c'))):
    a = re.search(r'_0x([0-9a-f]+)\.c$', f).group(1)
    src = open(f, encoding='utf-8', errors='replace').read()
    lines = src.count('\n')
    asm_p = os.path.join(V, f'{a}.flow.asm')
    asm = open(asm_p, encoding='utf-8').read().splitlines() if os.path.exists(asm_p) else []
    hdr = re.search(r'\b(?:j_)?sub_([0-9a-f]+)\s*\(', src)
    named = re.search(r'^\s*\S.*?\b(\w+)\(', src, re.M)
    first_name = hdr.group(1) if hdr else None
    bn_calls = set(int(x, 16) for x in re.findall(r'sub_([0-9a-f]{9})', src)) - {int(a, 16)}
    g_calls = set()
    g_strs = set()
    for l in asm:
        ad, ins = l.split('\t', 1)
        m = re.match(r'(CALL|JMP|J\w+) 0x([0-9a-f]+)$', ins)
        if m and m.group(1) in ('CALL', 'JMP'):
            t = int(m.group(2), 16)
            if m.group(1) == 'CALL' or not (int(asm[0].split('\t')[0], 16) <= t <= int(asm[-1].split('\t')[0], 16)):
                g_calls.add(t)
        for m in re.finditer(r'0x(14[0-9a-f]{7})', ins):
            st = s_at(int(m.group(1), 16))
            if st and len(st) >= 2: g_strs.add(st)
    bn_strs = set(re.findall(r'"((?:[^"\\]|\\.)*)"', src))
    gl = set(int(x, 16) for l in asm for x in re.findall(r'0x(14[0-9a-f]{7})', l.split('\t', 1)[1]))
    only_bn = sorted(x for x in bn_calls if x not in g_calls and x not in gl)
    only_g = sorted(x for x in g_calls if x not in bn_calls)
    s_only_bn = sorted(x for x in bn_strs if x not in g_strs and re.fullmatch(r'[\w ]+', x))
    print(f"{os.path.basename(f)}\tlines={lines}\tasm_insns={len(asm)}\theader_addr={'OK' if first_name == a else first_name}"
          f"\tbn_callees={len(bn_calls)}\tghidra_direct={len(g_calls)}\tbn_not_in_asm={[hex(x) for x in only_bn]}"
          f"\tasm_not_in_bn={[hex(x) for x in only_g][:12]}\tbn_strings={len(bn_strs)}\tstr_not_in_asm={s_only_bn[:8]}")
