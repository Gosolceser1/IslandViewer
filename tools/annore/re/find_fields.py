"""Find functions in a corpus dump that touch several offsets of the same base object.

Usage: python find_fields.py <corpus.c> [+0x2c ...] [--all]
A function is a hit when it contains an access to every requested offset. Prints the function
header and the matching lines.
"""
import re, sys

path = sys.argv[1]
wanted = [a[1:] if a.startswith("+") else a for a in sys.argv[2:]]
src = open(path, encoding="utf-8", errors="replace").read().split("\n")
header = re.compile(r"^// ==== ([0-9a-fA-F]+)\s+(\S+)")
access = re.compile(r"\+\s*(0x[0-9a-fA-F]+)")

current = None
hits = []
for i, line in enumerate(src):
    m = header.match(line)
    if m:
        current = (m.group(1), m.group(2), i, [])
        hits.append(current)
        continue
    if current is None:
        continue
    for a in access.findall(line):
        current[3].append((a, i, line.strip()))

count = 0
for addr, name, line_no, found in hits:
    offsets = {a for a, _, _ in found}
    if all(w in offsets for w in wanted):
        count += 1
        print(f"== {addr} {name} (line {line_no + 1})")
        for a, i, text in found:
            if a in wanted:
                print(f"   {i + 1}: {text[:150]}")
        if count >= 25:
            break
print(f"functions matching {wanted}: {count}{'+' if count >= 25 else ''}")
