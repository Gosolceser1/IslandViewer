"""Watch-in-BN demo: navigate to a function, decompile it, and log it in the UI.

Run inside Binary Ninja:  Scripts > Run Script...  ->  pick this file.

Binary Ninja's MCP server (binaryninja_ui_mcp) exposes analysis and mutation only: it has no
navigate/focus/jump tool, so nothing it does moves the cursor. A script does, which is why this
file exists. It changes nothing in the database except a comment you can see.

Target: 0x140075240 in tools/Anno117.exe -- the static endpoint-name -> index table
("application" / "applications" / "blocklist" / ...). It is NOT Rda_ReadHeader: the
docs/anno117 citation of 0x140076d80 lands inside this function.
"""

import binaryninja as bn


def navigate(view, address):
    """Move the UI to `address`. BN renamed this API across versions, so try both shapes."""
    for call in (
        lambda: view.navigate(view, address),
        lambda: view.navigate(address),
    ):
        try:
            call()
            return True
        except Exception:
            continue
    return False


def main():
    bv = bn.get_current_view()
    if bv is None:
        bn.log_error("no active Binary View")
        return

    target = 0x140075240
    if not navigate(bv, target):
        bn.log_error("navigate() failed: this Binary Ninja build has neither signature")
        return
    bn.log_info(f"navigated to 0x{target:x}")

    funcs = list(bv.get_functions_containing(target))
    if not funcs:
        bn.log_error(f"no function contains 0x{target:x}")
        return
    fn = funcs[0]
    bn.log_info(f"containing function: {fn.name} 0x{fn.start:x}-0x{fn.highest_address:x}")

    lines = fn.decompiled_text.splitlines()
    bn.log_info(f"decompiled: {len(lines)} lines")
    for line in lines[:24]:
        bn.log_info(line)

    # A comment is the one thing the MCP and a script can both leave behind visibly.
    fn.set_comment(
        "opencode/REA demo: static endpoint-name -> index table. "
        "NOT Rda_ReadHeader -- docs/anno117's 0x140076d80 lands inside this function."
    )
    bn.log_info("comment set on the function header")


main()
