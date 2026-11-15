"""Full direct-call graph over every .pdata function of Anno1800.exe.

Edges: `E8 rel32` (call) whose source lies inside a .pdata function body and whose target is exactly
a .pdata function start. `E9 rel32` (jmp) is counted separately as a tail-call/thunk edge.

Why vectorised: .text + .text1 hold ~400 MB and several million call sites.
"""
import struct
import sys
from collections import Counter
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[3]
DOCS = ROOT / "docs" / "anno1800" / "engine"
BASE = 0x140000000
exe, out_md, out_hubs = sys.argv[1], sys.argv[2], sys.argv[3]
b = open(exe, "rb").read()

e = struct.unpack_from("<I", b, 0x3C)[0]
coff = e + 4
nsec = struct.unpack_from("<H", b, coff + 2)[0]
opt = coff + 20
opt_size = struct.unpack_from("<H", b, coff + 16)[0]
magic = struct.unpack_from("<H", b, opt)[0]
dd = opt + (0x70 if magic == 0x20B else 0x60)
pdata_rva, pdata_size = struct.unpack_from("<II", b, dd + 3 * 8)
secs = []
table = opt + opt_size
for i in range(nsec):
    o = table + i * 40
    name = b[o:o + 8].split(b"\0")[0].decode("ascii", "ignore")
    vsize, va, rawsize, rawptr = struct.unpack_from("<IIII", b, o + 8)
    secs.append((name, va, max(vsize, rawsize), rawptr, rawsize))


def va_off(va):
    for _n, sva, vsz, rawptr, rawsize in secs:
        if sva <= va - BASE < sva + vsz:
            return rawptr + (va - BASE - sva)
    return None


po = va_off(pdata_rva + BASE)
rf = np.frombuffer(b, dtype="<u4", count=(pdata_size // 12) * 3, offset=po).reshape(-1, 3)
order = np.argsort(rf[:, 0])
begin_va = rf[order, 0].astype(np.uint64) + np.uint64(BASE)
end_va = rf[order, 1].astype(np.uint64) + np.uint64(BASE)
nfunc = len(begin_va)
print(f".pdata functions: {nfunc:,}")


def scan(opcode):
    all_src = []
    all_dst = []
    total = 0
    for name, sva, vsz, rawptr, rawsize in secs:
        if name not in (".text", ".text1"):
            continue
        seg = np.frombuffer(b, dtype=np.uint8, count=rawsize, offset=rawptr)
        pos = np.nonzero(seg == opcode)[0]
        pos = pos[(pos + 5) <= len(seg)]
        if not len(pos):
            continue
        total += len(pos)
        nb = seg[pos[:, None] + np.arange(1, 5)]
        d = (
            nb[:, 0].astype(np.int64)
            | (nb[:, 1].astype(np.int64) << 8)
            | (nb[:, 2].astype(np.int64) << 16)
            | (nb[:, 3].astype(np.int64) << 24)
        )
        d = np.where(d & 0x80000000, d - 0x100000000, d)
        src = np.uint64(sva + BASE) + pos.astype(np.uint64)
        dst = src + np.uint64(5) + d.astype(np.int64).astype(np.uint64)

        si = np.searchsorted(begin_va, src, side="right") - 1
        si = np.clip(si, 0, nfunc - 1)
        src_ok = (src >= begin_va[si]) & (src < end_va[si])

        di = np.searchsorted(begin_va, dst)
        di = np.clip(di, 0, nfunc - 1)
        dst_ok = begin_va[di] == dst

        ok = src_ok & dst_ok
        all_src.append(si[ok])
        all_dst.append(di[ok])
    return total, np.concatenate(all_src) if all_src else np.array([], dtype=np.int64), np.concatenate(all_dst) if all_dst else np.array([], dtype=np.int64)


call_total, src, dst = scan(0xE8)
jmp_total, jsrc, jdst = scan(0xE9)
print(f"E8 sites: {call_total:,}  mapped calls: {len(src):,}")
print(f"E9 sites: {jmp_total:,}  mapped jumps: {len(jsrc):,}")

key = (src.astype(np.uint64) << np.uint64(32)) | dst.astype(np.uint64)
ukey, counts = np.unique(key, return_counts=True)
us = (ukey >> np.uint64(32)).astype(np.int64)
ud = (ukey & np.uint64(0xFFFFFFFF)).astype(np.int64)
print(f"unique call edges: {len(ukey):,}")

jkey = (jsrc.astype(np.uint64) << np.uint64(32)) | jdst.astype(np.uint64)
ujkey = np.unique(jkey)
print(f"unique tail-jump edges: {len(ujkey):,}")

fan_out = np.bincount(us, weights=counts, minlength=nfunc)
fan_in = np.bincount(ud, weights=counts, minlength=nfunc)
callers = int((fan_out > 0).sum())
callees = int((fan_in > 0).sum())
never = int((fan_in == 0).sum())
print(f"functions with >=1 call: {callers:,}  called at least once: {callees:,}  never called: {never:,}")

# names
names = {}
for line in open(DOCS / "engine-tree.tsv", encoding="utf-8"):
    p = line.rstrip("\n").split("\t")
    if len(p) != 5 or p[0] == "namespace":
        continue
    for f in p[4].split(","):
        if f:
            names.setdefault(int(f, 16), []).append(f"{p[0]}::{p[1]}::{p[2]}" if p[0] else f"{p[1]}::{p[2]}")


def name_of(v):
    ns = names.get(int(v))
    if not ns:
        return ""
    return ns[0] if len(ns) == 1 else ns[0] + " (shared)"


def top(arr, k=20):
    idx = np.argsort(arr)[::-1][:k]
    return [(int(i), int(arr[i])) for i in idx if arr[i] > 0]


# cross-check the named-only graph
named_edges = 0
matched = 0
for line in open(DOCS / "engine-callgraph.tsv", encoding="utf-8"):
    p = line.rstrip("\n").split("\t")
    if len(p) != 5 or p[0] == "caller_address":
        continue
    named_edges += 1
    s = int(p[0], 16) - BASE
    d = int(p[2], 16) - BASE
    si = int(np.searchsorted(begin_va, np.uint64(s + BASE)))
    di = int(np.searchsorted(begin_va, np.uint64(d + BASE)))
    if si < nfunc and di < nfunc and begin_va[si] == s + BASE and begin_va[di] == d + BASE:
        kk = (np.uint64(si) << np.uint64(32)) | np.uint64(di)
        j = int(np.searchsorted(ukey, kk))
        if j < len(ukey) and ukey[j] == kk:
            matched += 1
print(f"named graph edges: {named_edges}  found in full graph: {matched}")

deg_out = Counter((fan_out > 0).astype(int).tolist())
max_out = int(fan_out.max())
max_in = int(fan_in.max())
max_out_i = int(fan_out.argmax())
max_in_i = int(fan_in.argmax())

L = []
L.append("# Full direct-call graph of `Anno1800.exe`")
L.append("")
L.append("Every direct `E8 rel32` call whose source is inside a `.pdata` function body and whose target")
L.append("is exactly a `.pdata` function start. This is the whole-population graph; `engine-callgraph.tsv`")
L.append("is the named-only subset.")
L.append("")
L.append("## Counts")
L.append("")
L.append("| item | value |")
L.append("|---|---:|")
L.append(f"| `.pdata` functions | **{nfunc:,}** |")
L.append(f"| `E8` sites scanned (`.text` + `.text1`) | {call_total:,} |")
L.append(f"| mapped calls (source inside a function, target a function start) | **{len(src):,}** |")
L.append(f"| unique call edges | **{len(ukey):,}** |")
L.append(f"| functions making at least one call | {callers:,} |")
L.append(f"| functions called at least once | {callees:,} |")
L.append(f"| functions never called (direct) | {never:,} |")
L.append(f"| `E9` sites scanned (tail jumps) | {jmp_total:,} |")
L.append(f"| unique `E9` edges to a function start | {len(ujkey):,} |")
L.append(f"| named-graph edges reproduced here | **{matched} / {named_edges}** |")
L.append("")
L.append("## Extremes")
L.append("")
L.append(f"- largest fan-out: `0x{int(begin_va[max_out_i]):x}` with **{max_out:,}** distinct callees"
         + (f" (`{name_of(begin_va[max_out_i])}`)" if name_of(begin_va[max_out_i]) else ""))
L.append(f"- largest fan-in: `0x{int(begin_va[max_in_i]):x}` with **{max_in:,}** distinct callers"
         + (f" (`{name_of(begin_va[max_in_i])}`)" if name_of(begin_va[max_in_i]) else ""))
L.append("")
L.append("## Top fan-out (most distinct callees)")
L.append("")
L.append("| function | callees | name |")
L.append("|---|---:|---|")
for i, n in top(fan_out):
    L.append(f"| `0x{int(begin_va[i]):x}` | {n:,} | {name_of(begin_va[i])} |")
L.append("")
L.append("## Top fan-in (most distinct callers)")
L.append("")
L.append("| function | callers | name |")
L.append("|---|---:|---|")
for i, n in top(fan_in):
    L.append(f"| `0x{int(begin_va[i]):x}` | {n:,} | {name_of(begin_va[i])} |")
L.append("")
L.append("## Out-degree distribution")
L.append("")
L.append("| distinct callees | functions |")
L.append("|---:|---:|")
buckets = Counter()
for v in fan_out:
    if v == 0:
        buckets["0"] += 1
    elif v <= 4:
        buckets["1-4"] += 1
    elif v <= 16:
        buckets["5-16"] += 1
    elif v <= 64:
        buckets["17-64"] += 1
    elif v <= 256:
        buckets["65-256"] += 1
    else:
        buckets["257+"] += 1
for k in ("0", "1-4", "5-16", "17-64", "65-256", "257+"):
    L.append(f"| {k} | {buckets[k]:,} |")
L.append("")
L.append("## Files")
L.append("")
L.append("- `engine-callgraph-hubs.tsv` - the 1,000 functions with the highest fan-in, with names,")
L.append("  callers, callees and body size.")
L.append("")
L.append("## Limits")
L.append("")
L.append("- Direct calls only. Virtual dispatch, indirect `call reg`, imports and returns are not edges.")
L.append("- `E8` bytes inside a function body that are data (jump tables, immediates) are excluded by")
L.append("  requiring the decoded target to be an exact `.pdata` function start; the source must also lie")
L.append("  inside a function body.")
L.append("- `E9` tail jumps are reported as a count, not merged into the call graph.")
L.append("- A function with no incoming direct edge may still be called indirectly, through a vtable, or")
L.append("  be an entry point.")
L.append("")

open(out_md, "w", encoding="utf-8", newline="\n").write("\n".join(L) + "\n")

hub_idx = np.argsort(fan_in)[::-1][:1000]
with open(out_hubs, "w", encoding="utf-8", newline="\n") as fh:
    fh.write("address\tfan_in\tfan_out\tbody_bytes\tname\n")
    for i in hub_idx:
        if fan_in[i] == 0:
            break
        size = int(end_va[i] - begin_va[i])
        fh.write(f"0x{int(begin_va[i]):x}\t{int(fan_in[i])}\t{int(fan_out[i])}\t{size}\t{name_of(begin_va[i])}\n")
print("wrote", out_md, out_hubs)
