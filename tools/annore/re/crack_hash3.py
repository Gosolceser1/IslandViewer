"""Try to recover the .fxo hash3 rule from real containers.

Input is the TSV produced by tools/annore/shipped/FxoDump. A candidate is only accepted when it
matches every row of the family, not one sample.

Usage:
    python crack_hash3.py <family.tsv> [source-name]
"""
import hashlib
import sys
from pathlib import Path

lines = [line.rstrip("\n").split("\t") for line in open(sys.argv[1], encoding="utf-8")]
header = lines[0]
idx = {name: i for i, name in enumerate(header)}
rows = []
for p in lines[1:]:
    if len(p) < len(header):
        continue
    name = Path(p[idx["path"]]).name[:-4]
    _h1, h2, h3 = name.split("_")
    defines = [tuple(d.split("=", 1)) for d in p[idx["defines"]].split("\x1f") if "=" in d]
    row = {"h3": h3, "h2": h2, "defines": defines}
    for key, i in idx.items():
        if key not in ("defines", "path"):
            row[key] = p[i]
    rows.append(row)

print(f"rows {len(rows)}  distinct hash3 {len({r['h3'] for r in rows})}")


def digest(data):
    return hashlib.md5(data).hexdigest()


seps = ["", "\n", "\r\n", "\r", ";", ",", " ", "\t", "\0", "|", "\x1e"]
joiners = ["=", " = ", ":", " ", "\t", "=>"]
trailings = ["", "\n", ";", "\0"]

candidates = {}
for sep in seps:
    for joiner in joiners:
        for trailing in trailings:
            def text(r, s=sep, j=joiner, t=trailing):
                body = s.join(f"{k}{j}{v}" for k, v in r["defines"])
                return body + (t if t and body else "")
            candidates[f"text sep={sep!r} join={joiner!r} trail={trailing!r}"] = text
# C-preprocessor spellings
for sep in ("\n", "\r\n", "\0"):
    for spelling in ("#define {k} {v}", "#define {k}={v}", "#define {k}\t{v}"):
        def pre(r, s=sep, f=spelling):
            return s.join(f.format(k=k, v=v) for k, v in r["defines"])
        candidates[f"pre sep={sep!r} {spelling!r}"] = pre
# names only / values only
for sep in seps:
    for trailing in trailings:
        candidates[f"names sep={sep!r} trail={trailing!r}"] = (
            lambda r, s=sep, t=trailing: s.join(k for k, _v in r["defines"]) + t)
        candidates[f"values sep={sep!r} trail={trailing!r}"] = (
            lambda r, s=sep, t=trailing: s.join(v for _k, v in r["defines"]) + t)
# sorted variants
for sep in ("", "\n", ";", "\0"):
    for key_name, key in (("ci", lambda kv: kv[0].lower()), ("rev", lambda kv: kv[0])):
        def sorted_text(r, s=sep, kf=key):
            return s.join(f"{k}={v}" for k, v in sorted(r["defines"], key=kf))
        candidates[f"sorted-{key_name} sep={sep!r}"] = sorted_text
# UTF-16 variants
for sep in ("", "\n", "\r\n", ";", "\0"):
    for joiner in ("=", " = ", ":"):
        def utf16(r, s=sep, j=joiner):
            return s.join(f"{k}{j}{v}" for k, v in r["defines"]).encode("utf-16-le")
        candidates[f"utf16 sep={sep!r} join={joiner!r}"] = utf16

# structural candidates: values are already hex digests in these columns
for column in ("md5_whole", "md5_prefix", "md5_blob0", "md5_blobs", "md5_tail"):
    candidates[column] = (lambda r, c=column: ("raw", r[c]))

source = sys.argv[2] if len(sys.argv) > 2 else None
if source:
    for sep in ("", "\n", "\0", ";"):
        for joiner in ("=", " = ", ":"):
            def prefixed(r, s=sep, j=joiner):
                return source + s.join(f"{k}{j}{v}" for k, v in r["defines"])
            candidates[f"src+text sep={sep!r} join={joiner!r}"] = prefixed
            def prefixed0(r, s=sep, j=joiner):
                return source + "\0" + s.join(f"{k}{j}{v}" for k, v in r["defines"])
            candidates[f"src\\0+text sep={sep!r} join={joiner!r}"] = prefixed0

best = []
for label, fn in candidates.items():
    hits = 0
    for r in rows:
        value = fn(r)
        if isinstance(value, tuple):        # already a digest column
            if value[1] == r["h3"]:
                hits += 1
        else:
            raw = value.encode() if isinstance(value, str) else value
            if digest(raw) == r["h3"]:
                hits += 1
    if hits:
        best.append((hits, label))

best.sort(reverse=True)
print("candidates with any match:")
for hits, label in best[:30]:
    print(f"  {hits}/{len(rows)}  {label}")
if not best:
    print("  none")

print("\nfirst row sample:")
r = rows[0]
print("  h3", r["h3"], "whole", r["md5_whole"], "prefix", r["md5_prefix"])
print("  blob0", r["md5_blob0"], "blobs", r["md5_blobs"], "tail", r["md5_tail"])
print("  defines", r["defines"])
