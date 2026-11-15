import re
import sys

path = sys.argv[1] if len(sys.argv) > 1 else r"docs\anno1800\tools\BINJA-MCP-TOOLS.md"
names = []
for line in open(path, encoding="utf-8"):
    if line.startswith("| "):
        cells = [c.strip() for c in line.split("|")]
        if len(cells) > 2 and cells[1].startswith("`"):
            names.append(cells[1].strip("`"))
print(len(names), "tools")
for i in range(0, len(names), 3):
    print("  ".join("%-34s" % n for n in names[i:i + 3]))
