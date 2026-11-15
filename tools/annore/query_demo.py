r"""Example `ghidra.ps1 py-query` script: many queries, one program open.

    .\tools\annore\ghidra.ps1 py-query tools\annore\query_demo.py

The globals below (session, program, toAddr, decompile, xrefs_to, vtable, strings_matching,
find_functions, ...) are injected by ghidra_cli.cmd_run; see tools\annore\ghidra_session.py.
"""
import time

t0 = time.time()
print("session:", session.project, "functions:", session.fm.getFunctionCount())

# 1. decompile a batch of render-engine functions (each is ~0.3 s, not ~90 s)
addrs = ["141c3db80", "141c3f7b0", "141c40930", "141c40ce0", "141c42170"]
t = time.time()
for a in addrs:
    r = session.decompile(a)
    print(f"  decomp {a} -> {r['name']} {len(r['code'] or '')} chars"
          f"{' (cached)' if r['cached'] else ''}")
print(f"# 5 decompiles in {time.time() - t:.1f}s")

# 2. xrefs to a vtable and to the address the notes call ExecutePassList
for target in ("1451f5638", "141c42170"):
    refs = xrefs_to(target)
    print(f"  xrefs_to {target}: {len(refs)} refs, first={refs[0]['from'] if refs else '-'}")

# 3. dump a vtable and resolve its slots to functions
for s in vtable("1451f5638", 6):
    print(f"  slot[{s['index']}] -> {s['target']} {s['name']}")

# 4. search the string table (cached on disk after the first run)
t = time.time()
hits = strings_matching(["DisableTMMU", "FSR_FP16_PATH"])
print(f"# string search: {len(hits)} hits in {time.time() - t:.1f}s")
for a, v in hits:
    print(f"  {a}  {v}")

# 5. name search
print(f"  find_functions('CRenderEngine') -> {len(find_functions('CRenderEngine', limit=10))}")

# 6. the raw Ghidra API is still there when no helper covers the question
ins = program.getListing().getInstructionAt(toAddr("141c42170"))
print("  instruction at 141c42170:", ins)

print(f"# total {time.time() - t0:.1f}s in one process")
