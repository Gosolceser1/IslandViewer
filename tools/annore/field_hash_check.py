r"""Check the FNV-1a32 field-name hypothesis at each code site.

    .\tools\annore\ghidra.ps1 --game 117 py-query tools\annore\field_hash_check.py TintPageSize:1422f558a ...

The 117 reader stores a 32-bit hash, a name pointer and the name length next to each field lookup.
If the hash is FNV-1a32 over the ASCII name, the immediate is within a short window of the LEA.
The window is symmetric because the compiler may emit the LEA before or after the immediate store.
"""
import sys

s = session  # noqa: F401 - injected by py-query


def fnv1a32(text: str) -> int:
    value = 0x811C9DC5
    for byte in text.encode("ascii"):
        value = ((value ^ byte) * 0x01000193) & 0xFFFFFFFF
    return value


print("field\thash\tresult")
for spec in sys.argv[1:]:
    name, _, site = spec.partition(":")
    if not site:
        continue
    address = int(site, 16)
    expected = fnv1a32(name)
    little = expected.to_bytes(4, "little")
    start = address - 32
    window = s.bytes_at(start, 96)
    index = window.find(little)
    if index < 0:
        print(f"{name}\t{expected:08x}\tnot in -32..+64")
    else:
        print(f"{name}\t{expected:08x}\tfound at 0x{start + index:x}")
