# Static search of the PE file's bytes for ASCII terms (a lead, not evidence of behaviour).
import mmap, sys, re
path = sys.argv[1]
terms = [t.encode() for t in sys.argv[2:]]
with open(path, 'rb') as f:
    mm = mmap.mmap(f.fileno(), 0, access=mmap.ACCESS_READ)
    for t in terms:
        hits = [m.start() for m in re.finditer(re.escape(t), mm)]
        ctx = []
        for h in hits[:6]:
            s = h
            while s > 0 and 32 <= mm[s - 1] < 127 and h - s < 80:
                s -= 1
            e = h
            while e < len(mm) and 32 <= mm[e] < 127 and e - h < 120:
                e += 1
            ctx.append(f"@{h:#x} {mm[s:e].decode('ascii', 'replace')}")
        print(f"{t.decode()!r}: {len(hits)} hits")
        for c in ctx:
            print('   ', c)
