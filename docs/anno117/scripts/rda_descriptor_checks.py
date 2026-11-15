# Targeted follow-up checks for docs/anno117/RDA-DESCRIPTOR-CHAIN.md.
# Read-only on the game install; writes only docs/anno117/audit/rda-descriptor-checks.json.
# Usage: python -I docs\anno117\scripts\rda_descriptor_checks.py

import json
import os
import struct

GAME = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\maindata"
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "audit",
                   "rda-descriptor-checks.json")
HEADER, FIRST_POS, DESC, ENTRY, PATH = 792, 784, 32, 560, 520
MAGIC = b"Resource File V2.2"
DS = struct.Struct("<IIQQQ")
ES = struct.Struct("<qqqq")


def valid_path(buf):
    for i in range(0, PATH, 2):
        if buf[i] == 0 and buf[i + 1] == 0:
            if any(buf[i + 1:]) or any(buf[i + 2:]):
                return None
            try:
                return buf[:i].decode("utf-16-le")
            except UnicodeDecodeError:
                return None
    return None


def candidate_chains(path, size):
    with open(path, "rb") as f:
        hdr = f.read(HEADER)
        first = struct.unpack_from("<Q", hdr, FIRST_POS)[0]
        res = {}
        for cand in (0, 8, 16, 24):
            off = first
            steps = 0
            ok = False
            while True:
                steps += 1
                if steps > size // DESC + 4:
                    break
                if off == size:
                    ok = True
                    break
                if off < HEADER or off > size or off + DESC > size:
                    break
                f.seek(off)
                rec = f.read(DESC)
                flags, count, csize, usize, nxt = DS.unpack(rec)
                if usize != count * ENTRY:
                    break
                off = struct.unpack_from("<Q", rec, cand)[0]
            res[cand] = {"ok": ok, "steps": steps, "end": off}
        return res


def main():
    names = sorted(n for n in os.listdir(GAME) if n.lower().endswith(".rda"))
    out = {
        "header_nonzero_outside_magic_and_0x310": [],
        "last_desc_at_eof": 0,
        "last_desc_not_at_eof": [],
        "csize_eq_usize": 0,
        "csize_ne_usize": [],
        "desc_count_min_max": [None, None],
        "csize_range": [None, None],
        "flag8_total": 0,
        "flag8_ok": 0,
        "flag8_bad": [],
        "empty_total": 0,
        "empty_ok": 0,
        "empty_bad": [],
        "empty_next_plus32": 0,
        "zero_length_entries": [],
        "path_accidents": [],
        "field_equals_dir_start": 0,
        "field_backpointer_any": 0,
        "blocks": 0,
        "entries": 0,
        "next_field_candidates": {},
        "first_entry_roots": {},
    }
    for n in names:
        p = os.path.join(GAME, n)
        size = os.path.getsize(p)
        cand = candidate_chains(p, size)
        for k, v in cand.items():
            acc = out["next_field_candidates"].setdefault(str(k), {"archives_ok": 0, "steps": 0})
            acc["archives_ok"] += 1 if v["ok"] else 0
            acc["steps"] += v["steps"]
        with open(p, "rb") as f:
            hdr = f.read(HEADER)
            nz = [i for i in range(len(MAGIC), FIRST_POS) if hdr[i] != 0]
            if nz:
                out["header_nonzero_outside_magic_and_0x310"].append([n, len(nz), nz[:8]])
            off = struct.unpack_from("<Q", hdr, FIRST_POS)[0]
            prev_end = HEADER
            last_off = None
            while off < size:
                f.seek(off)
                rec = f.read(DESC)
                flags, count, csize, usize, nxt = DS.unpack(rec)
                out["blocks"] += 1
                last_off = off
                # last-descriptor-at-EOF is checked after the loop
                if csize == usize:
                    out["csize_eq_usize"] += 1
                else:
                    out["csize_ne_usize"].append([n, off])
                lo, hi = out["desc_count_min_max"]
                out["desc_count_min_max"] = [count if lo is None else min(lo, count),
                                             count if hi is None else max(hi, count)]
                lo, hi = out["csize_range"]
                out["csize_range"] = [csize if lo is None else min(lo, csize),
                                      csize if hi is None else max(hi, csize)]

                dir_start = off - csize
                f.seek(dir_start)
                data = f.read(csize)

                if flags & 8:
                    out["flag8_total"] += 1
                    ok = (count == 1 and csize == 560 and usize == 560)
                    if ok and data:
                        pos, comp, unc, mt = ES.unpack_from(data, PATH)
                        txt = valid_path(data[:PATH])
                        ok = (pos == 0 and comp == 0 and unc == 0 and mt == 0
                              and txt is not None and txt != "")
                    if ok:
                        out["flag8_ok"] += 1
                    else:
                        out["flag8_bad"].append([n, off])
                if count == 0:
                    out["empty_total"] += 1
                    if csize == 0 and usize == 0:
                        out["empty_ok"] += 1
                    else:
                        out["empty_bad"].append([n, off, csize, usize, nxt - off])
                    if nxt == off + DESC:
                        out["empty_next_plus32"] += 1

                # does any descriptor field equal the directory start, or point backwards
                # into the block region (a back pointer would do that)?
                for su in (0, 8, 16, 24):
                    v = struct.unpack_from("<Q", rec, su)[0]
                    if v == dir_start and dir_start != 0:
                        out["field_equals_dir_start"] += 1
                    if prev_end <= v < off:
                        out["field_backpointer_any"] += 1

                for i in range(count):
                    e = data[i * ENTRY:(i + 1) * ENTRY]
                    out["entries"] += 1
                    pos, comp, unc, mt = ES.unpack_from(e, PATH)
                    if i == 0:
                        txt = valid_path(e[:PATH]) or ""
                        root = "other"
                        for k in ("data/", "shared/", "filebrowsercache/"):
                            if txt.startswith(k):
                                root = k
                                break
                        if txt == "":
                            root = "empty"
                        out["first_entry_roots"][root] = out["first_entry_roots"].get(root, 0) + 1
                    if (flags & 8) == 0 and comp == 0 and unc == 0:
                        txt = valid_path(e[:PATH])
                        out["zero_length_entries"].append([n, txt, pos, mt])

                # path accidents: descriptor u32/u64 values that point at printable
                # UTF-16 with a slash. Collect them for the report.
                for su in (0, 4, 8, 12, 16, 20, 24, 28):
                    v = struct.unpack_from("<I", rec, su)[0]
                    if 0 < v < size:
                        f.seek(v)
                        buf = f.read(260)
                        i = 0
                        printable = True
                        while i + 1 < len(buf):
                            c = buf[i] | (buf[i + 1] << 8)
                            if c == 0:
                                break
                            if c < 0x20 or c > 0x7E:
                                printable = False
                                break
                            i += 2
                        if printable and i >= 4 and b"/" in buf[:i]:
                            out["path_accidents"].append({
                                "archive": n, "desc_off": off, "u32_off": su,
                                "value": v, "text_head": buf[:i][:40].decode("latin-1"),
                            })

                prev_end = off + DESC
                off = nxt

            if last_off == size - DESC:
                out["last_desc_at_eof"] += 1
            else:
                out["last_desc_not_at_eof"].append([n, last_off, size])

    with open(OUT, "w", encoding="utf-8") as fh:
        json.dump(out, fh, indent=1)
    print(json.dumps(out, indent=1))


if __name__ == "__main__":
    main()
