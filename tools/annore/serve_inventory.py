"""Serve the Ghidra inventory (explorer.html) on http://127.0.0.1:8765 for whichever user runs it.

The inventory lives under %TEMP%\\opencode\\annore\\inventory (ghidra_power.py inventory writes it there), so the
folder is found from the environment instead of a typed user path.
"""
import functools
import http.server
import os
import sys

folder = os.path.join(os.environ.get("TEMP", ""), "opencode", "annore", "inventory")
if not os.path.isdir(folder):
    sys.exit(f"no inventory at {folder}: run `ghidra.ps1 inventory` first")
port = int(sys.argv[1]) if len(sys.argv) > 1 else 8765
handler = functools.partial(http.server.SimpleHTTPRequestHandler, directory=folder)
print(f"serving {folder} on http://127.0.0.1:{port}/explorer.html", flush=True)
http.server.ThreadingHTTPServer(("127.0.0.1", port), handler).serve_forever()
