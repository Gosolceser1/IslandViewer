"""Read the live water manager's wave descriptor, read-only (no debugger, no writes).

    python -I tools\\annore\\live_water_desc.py

Compares the three places the same 20-byte descriptor can live, so one run answers whether the
ambient document is applied to the manager at run time:

    manager+0x140   descriptor built by FUN_141c6ea30 (defaults {0.5, 1.0, 850, 0.3, 13, ...})
    manager+0x4680  sim pointer; sim+0x38 set A and sim+0x4c set B (the sync writes B from the
                    manager every frame, 0x141d17630)
    ambient+0xb30   the document descriptor (<Water> fields; FUN_141c6ea30 builds it, sub_141c70b20
                    overwrites it from the XML)

Evidence for the chains: DEBUGLOG / ANNO1800-13-WATER.md §E7.8; the ambient object is the one
live_read.py already resolves (`*(*(0x1462bc7d0)+0x4d60)+0x1048`).
"""
import os
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import live_read as lr  # noqa: E402

MANAGER = 0x1462BC748          # water manager singleton
SIM_OFFSET = 0x4680            # sim object inside the manager
AMBIENT_STATIC = 0x1462BC7D0   # ambient manager; +0x4d60 -> area, +0x1048 -> CAmbientSettings
AMBIENT_AREA = 0x4D60
AMBIENT_BASE = 0x1048
DESC = 0xB30                   # CAmbientSettings + 0xb30 = water descriptor (WaveAmplitude)


def floats(handle, address, count):
    data = lr.read(handle, address, count * 4)
    if not data or len(data) < count * 4:
        return None
    return struct.unpack("<%df" % count, data[: count * 4])


def show(label, values, count):
    if values is None:
        print("%-16s unreadable" % label)
        return
    print("%-16s %s" % (label, "  ".join("+%02x %-10.6g" % (i * 4, v) for i, v in enumerate(values[:count]))))


def main():
    pid = lr.find_anno_pid()
    if pid is None:
        return lr.fail("Anno1800.exe is not running")
    handle = lr.open_process(pid)
    base = lr.module_base(pid)
    if base is None:
        return lr.fail("Anno1800.exe module base not found")
    manager = lr.global_ptr(handle, base, MANAGER)
    if not manager:
        return lr.fail("water manager pointer [0x1462bc748] is null (no session loaded)")
    print("pid %d  module base 0x%x  water manager 0x%x" % (pid, base, manager))

    show("manager+0x140", floats(handle, manager + 0x140, 10), 10)

    sim = lr.read_u64(handle, manager + SIM_OFFSET)
    print("%-16s 0x%x" % ("manager+0x4680", sim) if sim else "%-16s null" % "manager+0x4680")
    if sim:
        s = floats(handle, sim, 25)
        if s:
            show("sim+0x00", s[:14], 14)
            show("sim+0x38 (A)", s[14:19], 5)
            show("sim+0x4c (B)", s[19:24], 5)
        else:
            print("sim                 unreadable")

    area = lr.global_ptr(handle, base, AMBIENT_STATIC)
    if area:
        settings = lr.read_u64(handle, area + AMBIENT_AREA)
        if settings:
            show("ambient+0xb30", floats(handle, settings + AMBIENT_BASE + DESC, 10), 10)
        else:
            print("%-16s null" % "ambient area")
    else:
        print("%-16s null" % "ambient static")

    print()
    print("descriptor layout from FUN_141c6ea30: +0 amplitude +4 choppiness +8 wind +c damping +10 seed")
    print("expected defaults: manager {0.5, 1.0, 850, 0.3, 13}   sim literals {0.35, 900, 0.3, 1000, 13} (B)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
