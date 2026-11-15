# Read-only: dump full BN pseudo-C + disassembly (all pages) + info + callers/callees for functions.
# Usage: python bndump.py <view> <outdir> addr [addr...]; restores the previously active view.
import sys, os, re
sys.path.insert(0, r"C:\Users\vadim\Desktop\IslandEditor-Old\tools\annore")
from bn_step import BnMcp
m = BnMcp(); m.connect()
prev = None
for line in m.call('bn_binary_view_list', {}).splitlines():
    c = [x.strip() for x in line.split('|')]
    if len(c) > 7 and c[7] == 'true' and c[1].startswith('view_'):
        prev = c[1]
view, out = sys.argv[1], sys.argv[2]
os.makedirs(out, exist_ok=True)
def pages(tool, args):
    off, parts = 0, []
    while True:
        a = dict(args); a.update(offset=off, limit=1000)
        t = m.call(tool, a)
        parts.append(t)
        mm = re.search(r'^nextOffset:\s*(\S+)', t, re.M)
        if not mm or mm.group(1) in ('null', ''):
            break
        off = int(mm.group(1))
    return '\n'.join(parts)
m.call('bn_binary_view_set_active', {'binaryView': view})
try:
    for a in sys.argv[3:]:
        a = a.lower()
        info = m.call('bn_function_info', {'function': a})
        dec = pages('bn_function_decompile', {'function': a})
        dis = pages('bn_function_disassembly', {'function': a})
        cal = pages('bn_function_callers', {'function': a})
        cee = pages('bn_function_callees', {'function': a})
        base = os.path.join(out, a.replace('0x', ''))
        open(base + '.bn.c', 'w', encoding='utf-8').write(dec)
        open(base + '.bn.asm', 'w', encoding='utf-8').write(dis)
        open(base + '.bn.xref', 'w', encoding='utf-8').write(info + '\n' + cal + '\n' + cee)
        nm = re.search(r'\| Name \| (\S+)', info); hi = re.search(r'\| Highest Address \| (\S+)', info)
        print(a, nm.group(1) if nm else '?', 'hi', hi.group(1) if hi else '?', 'declines', dec.count('\n'), 'asmlines', dis.count('\n'))
finally:
    if prev and prev != view:
        m.call('bn_binary_view_set_active', {'binaryView': prev})
