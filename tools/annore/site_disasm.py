r"""Disassemble around a list of addresses in one session.

    .\tools\annore\ghidra.ps1 --game 117 py-query tools\annore\site_disasm.py 1422f558a 1423f892c

The 117 program has no analysis, so `disasm` force-decodes the requested window. The window starts
before the address so the surrounding instruction flow is visible.
"""
import sys

s = session  # noqa: F821 - injected by py-query

for text in sys.argv[1:]:
    value = int(text, 16)
    start = value - 24
    end = value + 40
    print(f"== 0x{value:x}")
    for address, instruction, function in s.disasm(start, end, max_instructions=40):
        print(f"  {address}  {instruction}   [{function or '-'}]")
