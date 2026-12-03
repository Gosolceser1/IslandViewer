# py-query script: which exe code names each game-file extension.
#
#   tools\annore\ghidra.ps1 py-query tools\annore\ghidra_scripts\ext_refs.py <extensions.tsv> <out.tsv> [--game 1800]
#
# <extensions.tsv>: first column = extension with its dot (".dds"), as written by the archive inventory.
# For every extension the raw data sections of the PE are byte-searched for the extension in ASCII and in UTF-16LE
# (the engine's paths are UTF-16; Ghidra's defined-string list misses most of them in unanalysed projects). Each hit is
# widened to the string that contains it (back to the previous NUL / UTF-16 NUL), and every code reference to that
# string's first byte (RIP-relative LEA/MOV and 64-bit pointers, via session.pe.scan_refs) is attributed to its
# .pdata function. Output rows: ext, encoding, string address, string text, referencing site, function entry.
# No cap: every hit is written; the console prints one summary line per extension.
import sys

ext_file, out_file = sys.argv[1], sys.argv[2]
# --substring: every line is a plain search term (e.g. "water"), matched anywhere in a string, exactly as written;
# without it, lines are extensions that must end the token.
substring = "--substring" in sys.argv[3:]
exts = []
for line in open(ext_file, encoding="utf-8"):
    e = line.split("\t")[0].strip()
    if (substring and e) or (e.startswith(".") and len(e) > 1):
        exts.append(e)

pe = session.pe
mm = pe._mm


def string_start(raw, va, pos, wide):
    """Walk back from a hit to the first character of its string; returns (start_offset, text)."""
    step = 2 if wide else 1
    start = pos
    while start - step >= 0:
        ch = raw[start - step:start]
        if (wide and ch == b"\x00\x00") or (not wide and ch == b"\x00"):
            break
        if not wide and not (0x20 <= ch[0] < 0x7f):
            break
        if wide and not (0x20 <= ch[0] < 0x7f and ch[1] == 0):
            break
        start -= step
    end = pos
    while end + step <= len(raw):
        ch = raw[end:end + step]
        if (wide and ch == b"\x00\x00") or (not wide and ch == b"\x00"):
            break
        end += step
    text = raw[start:end].decode("utf-16-le" if wide else "latin-1", errors="replace")
    return start, text


# Pass 1: every string that names an extension.
found = {}   # ext -> {addr: (enc, text)}
for ext in exts:
    needles = [(ext.encode("ascii"), False), (ext.encode("utf-16-le"), True)]
    strings_seen = {}
    for name, va, rawoff, size in pe.data_sections:
        raw = mm[rawoff:rawoff + size]
        for needle, wide in needles:
            i = raw.find(needle)
            while i != -1:
                # The extension must end the token: next char is NUL, quote, space, ';' or end (not ".ddsx").
                nxt = raw[i + len(needle):i + len(needle) + (2 if wide else 1)]
                ok = substring or (not nxt) or nxt[0] in (0, 0x22, 0x20, 0x3b, 0x2c, 0x7c, 0x29, 0x2a, 0x25)
                if ok and (not wide or i % 2 == 0):
                    s0, text = string_start(raw, va, i, wide)
                    strings_seen.setdefault(va + s0, ("utf16" if wide else "ascii", text))
                i = raw.find(needle, i + 1)
    found[ext] = strings_seen
    print(f"{ext}	strings {len(strings_seen)}")

# Pass 2: one sweep of the code/data sections for references to all of those strings.
refs = pe.scan_refs_many({a for d in found.values() for a in d})
rows = []
for ext, strings_seen in found.items():
    funcs = set()
    for addr, (enc, text) in sorted(strings_seen.items()):
        sites = refs.get(addr, [])
        if not sites:
            rows.append((ext, enc, f"{addr:#x}", text, "", ""))
        for site_va, kind in sites:
            hit = session.pdata_entry(site_va)
            fn = f"{hit[0]:#x}" if hit else "no .pdata"
            if hit:
                funcs.add(hit[0])
            rows.append((ext, enc, f"{addr:#x}", text, f"{site_va:#x} {kind}", fn))
    print(f"{ext}	functions {len(funcs)}")

with open(out_file, "w", encoding="utf-8", newline="") as fh:
    fh.write("ext\tencoding\tstring_addr\tstring\tref_site\tfunction\n")
    for r in rows:
        fh.write("\t".join(x.replace("\t", " ").replace("\n", "\\n") for x in r) + "\n")
print(f"rows {len(rows)} -> {out_file}")
