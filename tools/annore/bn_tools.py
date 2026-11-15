"""Dump the Binary Ninja MCP server's complete tool inventory to Markdown.

The docs say the tool list "may change as the MCP server develops", so the only authoritative source
is the running server. This does the MCP handshake (initialize + notifications/initialized) and then
tools/list, including each tool's input schema, so the inventory can be checked in and cited.

Usage: python tools/annore/bn_tools.py [out.md]
"""

import json
import sys

sys.path.insert(0, r"C:\Users\vadim\Desktop\IslandEditor-Old\tools\annore")
from bn_step import BnMcp  # noqa: E402


def schema_summary(schema):
    if not isinstance(schema, dict):
        return ""
    props = schema.get("properties") or {}
    required = set(schema.get("required") or [])
    parts = []
    for name, spec in props.items():
        kind = spec.get("type", "?")
        if isinstance(kind, list):
            kind = "|".join(kind)
        mark = "" if name in required else "?"
        parts.append("%s%s:%s" % (mark, name, kind))
    return ", ".join(parts)


def main():
    out_path = sys.argv[1] if len(sys.argv) > 1 else None
    client = BnMcp()
    client.connect()

    tools = []
    cursor = None
    while True:
        params = {"cursor": cursor} if cursor else {}
        body = client._decode(client._post({
            "jsonrpc": "2.0", "id": 99, "method": "tools/list", "params": params}))
        if "error" in body:
            raise SystemExit("tools/list error: %s" % body["error"])
        result = body.get("result", {})
        tools.extend(result.get("tools", []))
        cursor = result.get("nextCursor")
        if not cursor:
            break

    tools.sort(key=lambda t: t.get("name", ""))
    lines = ["# Binary Ninja MCP tool inventory", "",
             "Read from the running server (`tools/list`), not from the docs. Total: %d tools." % len(tools),
             "", "`?` marks an optional input; unmarked inputs are required.",
             "", "| tool | inputs | description |", "|---|---|---|"]
    for tool in tools:
        name = tool.get("name", "")
        desc = " ".join((tool.get("description") or "").split())
        if len(desc) > 220:
            desc = desc[:217] + "..."
        desc = desc.replace("|", "\\|")
        lines.append("| `%s` | %s | %s |" % (name, schema_summary(tool.get("inputSchema")), desc))

    text = "\n".join(lines) + "\n"
    if out_path:
        with open(out_path, "w", encoding="utf-8") as handle:
            handle.write(text)
        print("wrote %d tools -> %s" % (len(tools), out_path))
    else:
        print(text)


main()
