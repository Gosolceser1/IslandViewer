#!/usr/bin/env python3
"""Move the Binary Ninja view to an address. No screenshot, no MCP server.

This is the visible half of a synchronised step: the agent reads a function through MCP and calls
this so the same address is on the user's screen at the same time.

    python tools/annore/bn_focus.py 0x14247a280

Keyboard only: Ctrl+Alt+G (the custom "Go to Address..." binding), select-all, address, Enter. It
never moves the mouse and never captures the screen.
"""
import os
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bn_visible as b  # noqa: E402


def focus(address):
    addr = address.lower().replace("0x", "")
    b.ps_keys("%^g")          # Alt+Ctrl+G : custom binding for "Go to Address..."
    time.sleep(1.0)
    b.ps_keys("^a")           # the popup is pre-filled; without this the address appends
    b.ps_keys("0x" + addr)
    time.sleep(0.2)
    b.ps_keys("{ENTER}")
    time.sleep(0.8)
    print(f"view: 0x{addr}")


if __name__ == "__main__":
    if len(sys.argv) < 2:
        raise SystemExit("usage: bn_focus.py <address> [<address> ...]")
    for a in sys.argv[1:]:
        focus(a)
