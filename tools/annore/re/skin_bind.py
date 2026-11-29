import os

outdir = r"C:\Users\vadim\AppData\Local\Temp\animprobe\re"
os.makedirs(outdir, exist_ok=True)
addrs = [
    "0x144284320",  # RDM skin joint record reader (called per 84-byte joint from ParseRdm's skin arm)
    "0x1423aab60",  # link pool (already dumped, re-dump for the record)
]
for a in addrs:
    try:
        hit = session.decompile(a, create=True)
    except Exception as exc:
        print(a, "EXC", exc)
        continue
    name = hit.get("name") or "nofn"
    code = hit.get("code") or ("ERROR: " + str(hit.get("error")))
    path = os.path.join(outdir, f"{a}_{name}.c")
    with open(path, "w", encoding="utf-8") as fh:
        fh.write(code)
    print(a, name, hit.get("entry"), hit.get("error"), len(code))
