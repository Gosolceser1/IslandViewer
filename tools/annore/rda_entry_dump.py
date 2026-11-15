"""Decode one 560-byte member record: UTF-16 path first, then the numeric fields after it."""
import struct

P = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\maindata\config.rda"
OFF = 0xA2EEE48
COUNT = 194
ENTRY = 560


def main():
    with open(P, "rb") as f:
        f.seek(OFF - COUNT * ENTRY)
        block = f.read(COUNT * ENTRY)
    names = []
    for i in range(3):
        rec = block[i * ENTRY:(i + 1) * ENTRY]
        # UTF-16LE string up to the first NUL pair
        end = 0
        while end + 1 < len(rec) and rec[end:end + 2] != b"\x00\x00":
            end += 2
        path = rec[:end].decode("utf-16-le", "replace")
        name_end = end + 2
        print(f"--- entry {i}: path bytes 0..0x{name_end:x} ---")
        print(f"    path = {path}")
        tail = rec[name_end:]
        print(f"    tail len = {len(tail)}, hex head = {tail[:48].hex(' ')}")
        qs = struct.unpack_from("<" + "Q" * (len(tail) // 8), tail, 0)
        print(f"    qwords: {[hex(q) for q in qs[:6]]}")
        ds = struct.unpack_from("<" + "I" * (len(tail) // 4), tail, 0)
        print(f"    dwords: {[hex(d) for d in ds[:8]]}")
        names.append(path)
    print("\nfirst three members of config.rda:")
    for n in names:
        print("  ", n)


if __name__ == "__main__":
    main()
