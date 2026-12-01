#!/usr/bin/env python3
"""Exact-string addresses from Binary Ninja's authoritative image (Anno117.exe / Anno1800.exe).

The shipped Anno 117 executable is **packed**: its on-disk section table puts data at addresses that
do not match the decrypted image Binary Ninja analyzes. Code instruction addresses in my raw-file scans
did line up with BN, but *data* (string) addresses did not — so every string address in a note must come
from BN, not from a file byte scan.

This helper asks the BN MCP (`bn_string_list`) for a query and prints the addresses of entries whose text
equals the query exactly.

    python tools/annore/bn_string_addr.py "RTT_SKY_CUBEMAP" "%ls%d/%ls.dds" ...
"""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bn_step


def exact_addresses(client, needle):
    out = []
    offset = 0
    while True:
        text = client.call("bn_string_list", {"query": needle, "offset": offset, "limit": 100})
        rows = [line for line in text.splitlines() if line.startswith("| 0x")]
        if not rows:
            break
        for row in rows:
            fields = [field.strip() for field in row.strip("|").split("|")]
            if len(fields) < 5:
                continue
            address, _kind, _length, preview = fields[0], fields[1], fields[2], fields[3]
            if preview == needle:
                out.append(address)
        if "truncated: true" not in text:
            break
        offset += 100
        if offset > 3000:
            break
    return out


def main(argv):
    client = bn_step.BnMcp()
    client.connect()
    for needle in argv:
        addresses = exact_addresses(client, needle)
        print(f"{needle}\t{', '.join(addresses) if addresses else 'NOT FOUND (in BN image)'}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
