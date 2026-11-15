# Read-only Binary Ninja MCP helper. Usage: python bnq.py <view> <tool> '<json args>' [...more tool/json pairs]
# Sets the view, runs the calls, then restores the view that was active before (other sessions share it).
import sys, json
sys.path.insert(0, r"C:\Users\vadim\Desktop\IslandEditor-Old\tools\annore")
from bn_step import BnMcp
m = BnMcp(); m.connect()
prev = None
for line in m.call('bn_binary_view_list', {}).splitlines():
    cells = [c.strip() for c in line.split('|')]
    if len(cells) > 7 and cells[7] == 'true' and cells[1].startswith('view_'):
        prev = cells[1]
view = sys.argv[1]
m.call('bn_binary_view_set_active', {'binaryView': view})
try:
    args = sys.argv[2:]
    for i in range(0, len(args), 2):
        print(f"##### {args[i]} {args[i+1]}")
        print(m.call(args[i], json.loads(args[i + 1])))
finally:
    if prev and prev != view:
        m.call('bn_binary_view_set_active', {'binaryView': prev})
