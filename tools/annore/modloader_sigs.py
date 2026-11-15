"""Apply the Anno 1800 mod loader's byte signatures (magicalcookie/anno1800-mod-loader,
libs/anno-api/src/random_game_functions.cc) to our exe, read-only.

These signatures are **Anno 1800's**. On another game the script prints NOT FOUND and stops: the
117 loader is a different build and needs its own signature set recovered from `Anno117.exe`
(docs/anno117/08-MODS.md).

py-query script:  ghidra.ps1 --project <p> py-query tools\\annore\\modloader_sigs.py
For each signature: every hit (up to 4), and the address the loader would derive from it -
the call target for `E8 rel32` call-site patterns, the RIP-relative global for the archive
pattern, or the match itself for function-prologue patterns.
"""
import struct
import jpype

s = session  # noqa: F821 - provided by py-query

if "anno1800" not in s.program.getName().lower():
    print(f"NOT FOUND  modloader_sigs.py carries Anno 1800 signatures; program is "
          f"{s.program.getName()} - recover a 117 set first (docs/anno117/08-MODS.md)")
    raise SystemExit(2)

SIGS = [
    ("READ_FILE_FROM_CONTAINER", "prologue", "48 89 5C 24 08 4C 89 44 24 18 55 56 57 41 54 41 55 41 56 41 57 48 8D AC 24 ? ? ? ? 48 81 EC E0 04 00 00"),
    ("READ_FILE_FROM_CONTAINER (GU13)", "call", "E8 ? ? ? ? 0F B6 D8 48 8D 4D B0"),
    ("READ_FILE_FROM_CONTAINER (GU12)", "call", "E8 ? ? ? ? 0F B6 D8 48 8D 4D D0"),
    ("SOME_GLOBAL_STRUCTURE_ARCHIVE (GU15, 0x198)", "global", "48 83 3D ? ? ? ? ? 75 20 B9 98 01 00 00"),
    ("SOME_GLOBAL_STRUCTURE_ARCHIVE (GU13, 0x110)", "global", "48 83 3D ? ? ? ? ? 75 20 B9 10 01 00 00"),
    ("SOME_GLOBAL_STRUCTURE_ARCHIVE (GU12, 0x120)", "global", "48 83 3D ? ? ? ? ? 75 20 B9 20 01 00 00"),
    ("TOOL_ONE_DATA_HELPER_RELOAD_DATA (GU13)", "prologue", "40 55 53 56 57 41 54 41 56 41 57 48 8D 6C 24 ? 48 81 EC ? ? ? ? 48 8D 45 AF"),
    ("FILE_GET_FILE_SIZE (GU13.2)", "call", "E8 ? ? ? ? 84 C0 74 18 4C 89 66 60"),
    ("FILE_GET_FILE_SIZE (GU13)", "call", "E8 ? ? ? ? 0F B6 D8 48 8D 4D 80"),
    ("READ_GAME_FILE", "call", "E8 ? ? ? ? 48 83 F8 30"),
    ("SOME_GLOBAL_STRUCT_TOOL_ONE_HELPER_MAYBE (GU13)", "global7", "C7 45 ? ? ? ? ? 48 8B 35 ? ? ? ? 41 BC ? ? ? ?"),
    ("READ_INT64_FROM_XML_NODE (GU15)", "call", "E8 ? ? ? ? 66 41 83 FC ? 77 0D"),
    ("READ_INT64_FROM_XML_NODE (GU14)", "call", "E8 ? ? ? ? 66 41 83 FC ? 77 0A"),
    ("READ_INT64_FROM_XML_NODE (GU13.2)", "call", "E8 ? ? ? ? 4C 8D 76 40"),
]


def to_java(pattern):
    toks = pattern.split()
    vals = [0 if t == "?" else int(t, 16) for t in toks]
    mask = [0 if t == "?" else 0xFF for t in toks]
    j = lambda xs: jpype.JArray(jpype.JByte)([x - 256 if x > 127 else x for x in xs])
    return j(vals), j(mask), len(toks)


def i32(a):
    return struct.unpack("<i", s.bytes_at(a, 4))[0]


for name, kind, pattern in SIGS:
    vals, mask, n = to_java(pattern)
    hits = []
    start = s.mem.getMinAddress()
    while start is not None and len(hits) < 4:
        h = s.mem.findBytes(start, vals, mask, True, s.monitor)
        if h is None:
            break
        hits.append(h.getOffset())
        start = h.add(1)
    derived = []
    for h in hits:
        if kind == "call":
            derived.append(h + 5 + i32(h + 1))
        elif kind == "global":
            derived.append(h + 3 + i32(h + 3) + 5)          # adjust(3).add_disp().adjust(5)
        elif kind == "global7":
            derived.append(h + 10 + i32(h + 10) + 4)        # adjust(7+3).add_disp().adjust(4)
        else:
            derived.append(h)
    named = []
    for d in derived:
        f = s.fm.getFunctionContaining(s.addr(d)) or s.fm.getFunctionAt(s.addr(d))
        named.append(f"0x{d:x}" + (f" ({f.getName()})" if f is not None and kind != "global" and kind != "global7" else ""))
    print(f"{name:48s} {len(hits)} hit(s)  " + ("; ".join(f"0x{h:x} -> {d}" for h, d in zip(hits, named)) if hits else "-"))
