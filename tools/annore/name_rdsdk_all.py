"""Name the 17 rdsdk class registrars.

Test: collect the distinct strings a registrar loads, intersect with the set of class names, and
require exactly one match. Unlike the earlier length test this cannot pass by coincidence, because
strlen("__tostring")==10 is not used at all.
"""
import re
import sys

sys.path.insert(0, r"C:\Users\vadim\Desktop\IslandEditor-Old\tools\annore")
from bn_step import BnMcp

CLASSES = {"Fx", "FxLerp", "FxLoop", "FxCollection", "FxCallback", "FxDelay", "FxModify",
           "FxPingPong", "FxReverse", "FxPropertyVector3", "FxPropertyVector3Base",
           "FxPropertyQuaternion", "FxPropertyQuaternionBase", "BezierPath", "FxMove3D",
           "FxPath3D", "FxRotate3D"}

REGISTRARS = [
    "0x1440ec190", "0x1440e9e90", "0x1440ebd30", "0x1440eb8d0", "0x1440eb470", "0x1440eb010",
    "0x1440eabb0", "0x1440ea750", "0x1440ea2f0", "0x1440e9870", "0x1440e9410", "0x1440e8df0",
    "0x1440e8990", "0x1440e8370", "0x1440e7f10", "0x1440e7ab0", "0x1440e7650",
]

m = BnMcp()
m.connect()
m.call("bn_binary_view_set_active", {"binaryView": "view_1"})

named = 0
for addr in REGISTRARS:
    txt = m.call("bn_function_disassembly", {"function": addr, "limit": 600})
    strings = set(re.findall(r'\{"([A-Za-z][A-Za-z0-9_]*)"\}', txt))
    hits = strings & CLASSES
    status = "OK" if len(hits) == 1 else f"AMBIGUOUS {sorted(hits)}"
    print(f"{addr}  class-name hits={sorted(hits)}  all={sorted(strings)[:6]}  {status}")
    if len(hits) == 1:
        name = f"rdsdk_register_{hits.pop()}"
        try:
            m.call("bn_symbol_define", {"symbol": addr, "name": name})
            named += 1
        except Exception as exc:
            print(f"   define failed: {str(exc)[:80]}")
print(f"\nnamed {named}/{len(REGISTRARS)}")
