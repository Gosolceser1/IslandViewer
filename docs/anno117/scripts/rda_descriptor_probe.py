# Independent probe of the Anno 117 .rda 32-byte descriptor chain.
# Read-only on the game install; writes only JSON/CSV under docs/anno117/audit/.
# Runs under `python -I` (no site packages used).
#
# Usage:
#   python -I docs\anno117\scripts\rda_descriptor_probe.py [maindata_dir] [out_dir]

import csv
import json
import os
import struct
import sys

GAME_DEFAULT = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\maindata"
OUT_DEFAULT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "audit")

HEADER = 792
FIRST_POS = 784          # 0x310
DESC = 32
ENTRY = 560
PATH = 520
MAGIC = b"Resource File V2.2"
DS = struct.Struct("<IIQQQ")   # hypothesis H1: u32 flags, u32 count, u64 csize, u64 usize, u64 next
ES = struct.Struct("<qqqq")    # entry +520..+552

U32_OFFS = [0, 4, 8, 12, 16, 20, 24, 28]
U64_OFFS = [0, 8, 16, 24]
TS_LO, TS_HI = 1424772280, 1792399084   # observed entry mtime range (01-CONTAINER.md 4.4)


def valid_path(buf):
    """UTF-16LE path inside the 520-byte field: 2-byte aligned NUL, zero tail."""
    if len(buf) < PATH:
        return None
    for i in range(0, PATH, 2):
        if buf[i] == 0 and buf[i + 1] == 0:
            if any(buf[i + 2:]) or any(buf[i + 1:]):
                # a zero word with non-zero bytes after it
                return None
            raw = buf[:i]
            try:
                text = raw.decode("utf-16-le")
            except UnicodeDecodeError:
                return None
            return text
    return None


def plausible_utf16_path_at(f, size, off):
    if off < 0 or off + 4 > size:
        return False
    f.seek(off)
    buf = f.read(260)   # 130 UTF-16 code units is enough for a path probe
    if len(buf) < 4:
        return False
    ok = True
    for i in range(0, len(buf) - 1, 2):
        if buf[i] == 0 and buf[i + 1] == 0:
            break
        c = buf[i] | (buf[i + 1] << 8)
        if c < 0x20 or c > 0x7E:
            ok = False
            break
    else:
        return False
    if not ok or b"/" not in buf[:i]:
        return False
    return True


def walk_archive(path):
    size = os.path.getsize(path)
    res = {
        "name": os.path.basename(path),
        "bytes": size,
        "magic_ok": False,
        "first_desc": None,
        "first_desc_in_range": False,
        "blocks": 0,
        "entries_raw": 0,
        "entries_live": 0,
        "flags_hist": {},
        "empty_blocks": 0,
        "end_kind": None,
        "last_next": None,
        "chain_forward_ok": 0,
        "chain_forward_bad": 0,
        "zero_records": 0,
        "next_eq_off": 0,
        "next_lt_off": 0,
        "next_gt_size": 0,
        "next_eq_size": 0,
        "next_zero": 0,
        "usize_eq_count560_ok": 0,
        "usize_eq_count560_bad": 0,
        "dir_region_ok": 0,
        "dir_region_bad": 0,
        "path_ok": 0,
        "path_bad": 0,
        "zero_tail_bad": 0,
        "region_ok": 0,
        "region_bad": 0,
        "live_ascending_bad": 0,
        "zero_length_entries": 0,
        "member_bytes": 0,
        "dir_bytes": 0,
        "desc_bytes": 0,
        "padding_bytes": 0,
        "budget_total": 0,
        "budget_delta": None,
        "field_combo_matches": {},
        "name_offset_hits": {},
        "timestamp_window_hits": {},
        "first_entry_root_ok": 0,
        "first_entry_root_bad": 0,
        "csize_min": None,
        "csize_max": None,
        "usize_min": None,
        "usize_max": None,
        "next_min": None,
        "next_max": None,
    }

    with open(path, "rb") as f:
        hdr = f.read(HEADER)
        res["magic_ok"] = hdr[:len(MAGIC)] == MAGIC
        first = struct.unpack_from("<Q", hdr, FIRST_POS)[0]
        res["first_desc"] = first
        res["first_desc_in_range"] = HEADER <= first < size

        off = first
        region_start = HEADER
        prev_dir_start = HEADER
        records = []
        guard = 0
        max_records = size // DESC + 4

        while True:
            guard += 1
            if guard > max_records:
                res["end_kind"] = "guard"
                break
            if off == size:
                res["end_kind"] = "next==filesize"
                break
            if off > size:
                res["end_kind"] = "next>filesize"
                break
            if off < HEADER:
                res["end_kind"] = "next<header"
                break
            f.seek(off)
            rec = f.read(DESC)
            if len(rec) != DESC:
                res["end_kind"] = "short_read"
                break
            if rec == b"\x00" * DESC:
                res["zero_records"] += 1

            flags, count, csize, usize, nxt = DS.unpack(rec)
            records.append((off, flags, count, csize, usize, nxt))

            # --- field-mapping test: u32 @cu as count, u64 @su as uncompressed size
            for cu in U32_OFFS:
                cval = struct.unpack_from("<I", rec, cu)[0]
                for su in U64_OFFS:
                    sval = struct.unpack_from("<Q", rec, su)[0]
                    key = f"u32@{cu}/u64@{su}"
                    if sval == cval * ENTRY:
                        res["field_combo_matches"][key] = res["field_combo_matches"].get(key, 0) + 1

            # --- name-offset hypothesis: does any field point at a readable path?
            for cu in U32_OFFS:
                v = struct.unpack_from("<I", rec, cu)[0]
                if 0 < v < size:
                    key = f"u32@{cu}"
                    res["name_offset_hits"].setdefault(key, [0, 0])
                    res["name_offset_hits"][key][0] += 1
                    if plausible_utf16_path_at(f, size, v):
                        res["name_offset_hits"][key][1] += 1
            for su in U64_OFFS:
                v = struct.unpack_from("<Q", rec, su)[0]
                if 0 < v < size:
                    key = f"u64@{su}"
                    res["name_offset_hits"].setdefault(key, [0, 0])
                    res["name_offset_hits"][key][0] += 1
                    if plausible_utf16_path_at(f, size, v):
                        res["name_offset_hits"][key][1] += 1

            # --- timestamp hypothesis
            for label, val in (("flags", flags), ("count", count), ("csize", csize), ("usize", usize), ("next", nxt)):
                if TS_LO <= val <= TS_HI:
                    res["timestamp_window_hits"][label] = res["timestamp_window_hits"].get(label, 0) + 1

            # --- chain bookkeeping
            if nxt > off:
                res["chain_forward_ok"] += 1
            else:
                res["chain_forward_bad"] += 1
            if nxt == off:
                res["next_eq_off"] += 1
            if nxt < off:
                res["next_lt_off"] += 1
            if nxt > size:
                res["next_gt_size"] += 1
            if nxt == size:
                res["next_eq_size"] += 1
            if nxt == 0:
                res["next_zero"] += 1

            res["flags_hist"][str(flags)] = res["flags_hist"].get(str(flags), 0) + 1
            if count == 0:
                res["empty_blocks"] += 1

            if res["csize_min"] is None or csize < res["csize_min"]:
                res["csize_min"] = csize
            if res["csize_max"] is None or csize > res["csize_max"]:
                res["csize_max"] = csize
            if res["usize_min"] is None or usize < res["usize_min"]:
                res["usize_min"] = usize
            if res["usize_max"] is None or usize > res["usize_max"]:
                res["usize_max"] = usize
            if res["next_min"] is None or nxt < res["next_min"]:
                res["next_min"] = nxt
            if res["next_max"] is None or nxt > res["next_max"]:
                res["next_max"] = nxt

            # --- descriptor self-consistency + directory region
            if usize == count * ENTRY:
                res["usize_eq_count560_ok"] += 1
            else:
                res["usize_eq_count560_bad"] += 1

            dir_start = off - csize
            res["desc_bytes"] += DESC
            res["dir_bytes"] += csize
            if dir_start < region_start or csize < 0 or dir_start + csize != off:
                res["dir_region_bad"] += 1
                res["end_kind"] = "dir_region_bad"
                break
            res["dir_region_ok"] += 1

            f.seek(dir_start)
            data = f.read(csize)
            if len(data) != csize:
                res["end_kind"] = "dir_short_read"
                break

            block_member = 0
            live_positions = []
            for i in range(count):
                e = data[i * ENTRY:(i + 1) * ENTRY]
                if len(e) != ENTRY:
                    res["path_bad"] += 1
                    break
                p = valid_path(e[:PATH])
                if p is None:
                    res["path_bad"] += 1
                else:
                    res["path_ok"] += 1
                pos, comp, unc, mt = ES.unpack_from(e, PATH)
                if comp == 0 and unc == 0:
                    res["zero_length_entries"] += 1
                if comp != 0 or unc != 0:
                    res["entries_live"] += 1
                    block_member += comp
                    live_positions.append(pos)
                    if pos != 0 or comp != 0:
                        pass
                    if region_start <= pos and pos + comp <= dir_start:
                        res["region_ok"] += 1
                    else:
                        res["region_bad"] += 1
                else:
                    # tombstone accounting: still a raw entry
                    pass
                res["entries_raw"] += 1
                if i == 0 and p is not None:
                    if p.startswith(("data/", "shared/", "filebrowsercache/")) or p == "":
                        res["first_entry_root_ok"] += 1
                    else:
                        res["first_entry_root_bad"] += 1

            # live positions strictly ascending in directory order
            for a, b in zip(live_positions, live_positions[1:]):
                if b <= a:
                    res["live_ascending_bad"] += 1
                    break

            res["member_bytes"] += block_member
            res["padding_bytes"] += (dir_start - region_start) - block_member

            region_start = off + DESC
            prev_dir_start = dir_start
            off = nxt

        res["blocks"] = len(records)
        res["last_next"] = records[-1][5] if records else None
        res["budget_total"] = (HEADER + res["member_bytes"] + res["padding_bytes"]
                               + res["dir_bytes"] + res["desc_bytes"])
        res["budget_delta"] = size - res["budget_total"]

    res["chain_end_ok"] = (res["end_kind"] == "next==filesize")
    res["last_next_eq_size"] = (res["last_next"] == size)
    return res


def main():
    game = sys.argv[1] if len(sys.argv) > 1 else GAME_DEFAULT
    out_dir = sys.argv[2] if len(sys.argv) > 2 else OUT_DEFAULT
    out_dir = os.path.abspath(out_dir)
    os.makedirs(out_dir, exist_ok=True)

    names = sorted(n for n in os.listdir(game) if n.lower().endswith(".rda"))
    rows = []
    total = {
        "archives": 0, "blocks": 0, "entries_raw": 0, "entries_live": 0,
        "zero_records": 0, "chain_forward_bad": 0, "chain_end_ok": 0,
        "usize_eq_count560_bad": 0, "path_bad": 0, "region_bad": 0,
        "dir_region_bad": 0, "budget_mismatch": [], "next_lt_off": 0,
        "next_eq_off": 0, "next_gt_size": 0, "next_zero": 0,
        "empty_blocks": 0, "prefix_bad": 0, "ascending_bad_archives": 0,
        "magic_bad": [], "first_desc_bad": [],
        "flag_hist": {}, "combo": {}, "name_hits": {}, "ts_hits": {},
        "budget_sum": 0, "size_sum": 0,
    }

    for n in names:
        r = walk_archive(os.path.join(game, n))
        total["archives"] += 1
        total["blocks"] += r["blocks"]
        total["entries_raw"] += r["entries_raw"]
        total["entries_live"] += r["entries_live"]
        total["zero_records"] += r["zero_records"]
        total["chain_forward_bad"] += r["chain_forward_bad"]
        if r["chain_end_ok"]:
            total["chain_end_ok"] += 1
        total["usize_eq_count560_bad"] += r["usize_eq_count560_bad"]
        total["path_bad"] += r["path_bad"]
        total["region_bad"] += r["region_bad"]
        total["dir_region_bad"] += r["dir_region_bad"]
        total["next_lt_off"] += r["next_lt_off"]
        total["next_eq_off"] += r["next_eq_off"]
        total["next_gt_size"] += r["next_gt_size"]
        total["next_zero"] += r["next_zero"]
        total["empty_blocks"] += r["empty_blocks"]
        total["prefix_bad"] += r["first_entry_root_bad"]
        if r["live_ascending_bad"]:
            total["ascending_bad_archives"] += 1
        if not r["magic_ok"]:
            total["magic_bad"].append(r["name"])
        if not r["first_desc_in_range"]:
            total["first_desc_bad"].append(r["name"])
        if r["budget_delta"] != 0:
            total["budget_mismatch"].append([r["name"], r["budget_delta"]])
        total["budget_sum"] += r["budget_total"]
        total["size_sum"] += r["bytes"]
        for k, v in r["flags_hist"].items():
            total["flag_hist"][k] = total["flag_hist"].get(k, 0) + v
        for k, v in r["field_combo_matches"].items():
            total["combo"][k] = total["combo"].get(k, 0) + v
        for k, v in r["name_offset_hits"].items():
            acc = total["name_hits"].setdefault(k, [0, 0])
            acc[0] += v[0]
            acc[1] += v[1]
        for k, v in r["timestamp_window_hits"].items():
            total["ts_hits"][k] = total["ts_hits"].get(k, 0) + v

        rows.append(r)
        print(f"{r['name']:32s} blocks={r['blocks']:6d} end={r['end_kind']:14s} "
              f"delta={r['budget_delta']} zeros={r['zero_records']}", flush=True)

    total["budget_sum_delta"] = total["size_sum"] - total["budget_sum"]

    with open(os.path.join(out_dir, "rda-descriptor-chain.json"), "w", encoding="utf-8") as fh:
        json.dump({"total": total, "archives": rows}, fh, indent=1)

    cols = ["name", "bytes", "blocks", "entries_raw", "entries_live", "flags_hist",
            "end_kind", "last_next", "chain_end_ok", "zero_records", "usize_eq_count560_bad",
            "dir_region_bad", "path_bad", "region_bad", "budget_delta"]
    with open(os.path.join(out_dir, "rda-descriptor-chain.csv"), "w", newline="", encoding="utf-8") as fh:
        w = csv.writer(fh)
        w.writerow(cols)
        for r in rows:
            w.writerow([json.dumps(r[c]) if isinstance(r[c], dict) else r[c] for c in cols])

    print()
    print(json.dumps(total, indent=1, sort_keys=True))


if __name__ == "__main__":
    main()
