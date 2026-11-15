"""Binary Ninja GUI bridge: make every agent action visible in the UI.

*** DOES NOT RUN IN BINARY NINJA FREE (measured 2026-11-09) ***
Binary Ninja Free 6.0.10905 ships no Python: `(Get-Process binaryninja).Modules` lists no python
DLL, `C:\\Program Files\\Vector35\\BinaryNinja` contains no python*.dll, and a plugin that writes a
marker file as its first statement never produced the file. No plugin, "Run Script", console,
startup.py or PluginCommand handler can run here. Keep this file for a Python-enabled build
(Personal/Commercial); in Free, use the MCP server (bn_data_xrefs_to/from, bn_function_info,
bn_function_decompile) and tools/annore/bn_visible.py for on-screen navigation.

Run once inside Binary Ninja:  Scripts > Run Script...  ->  this file.

It watches  %TEMP%\\opencode\\bn_jobs\\  for JSON job files, executes each one against the
current BinaryView, navigates the GUI to the address involved, logs every step to the Binary
Ninja log pane, and writes the result to  %TEMP%\\opencode\\bn_jobs\\results\\<id>.txt .

The companion CLI is tools/annore/bn_job.py, which enqueues a job and prints the result.

Design rules:
  * UI calls (navigate) are marshalled to the main thread; analysis calls run on the worker.
  * A job that raises still writes a result, so the caller never hangs.
  * Nothing is inferred: each op reports exactly what Binary Ninja returned.
"""

import json
import os
import queue
import threading
import time
import traceback

import binaryninja as bn

JOBS = os.path.join(os.environ.get("TEMP", "/tmp"), "opencode", "bn_jobs")
INBOX = os.path.join(JOBS, "inbox")
DONE = os.path.join(JOBS, "done")
RESULTS = os.path.join(JOBS, "results")

for d in (INBOX, DONE, RESULTS):
    os.makedirs(d, exist_ok=True)


def log(msg):
    bn.log_info(msg)


def ui(fn):
    """Run fn on Binary Ninja's main thread (required for navigation)."""
    try:
        bn.mainthread.execute_on_main_thread(fn)
        return True
    except Exception as exc:  # older builds may expose it differently
        log(f"bridge: main-thread call failed: {exc}")
        return False


def view():
    return bn.get_current_view()


def containing(bv, address):
    funcs = list(bv.get_functions_containing(address))
    return funcs[0] if funcs else None


def op_goto(bv, job):
    address = int(job["address"], 0)
    ui(lambda: bv.navigate(bv, address) if True else None)
    fn = containing(bv, address)
    if fn is None:
        return f"navigated to 0x{address:x}\nno function contains that address"
    return (f"navigated to 0x{address:x}\n"
            f"containing function: {fn.name}  0x{fn.start:x}-0x{fn.highest_address:x}")


def op_decompile(bv, job):
    address = int(job["address"], 0)
    fn = containing(bv, address)
    if fn is None:
        return f"no function contains 0x{address:x}"
    ui(lambda: bv.navigate(bv, fn.start))
    lines = fn.decompiled_text.splitlines()
    limit = int(job.get("limit", 120))
    log(f"decompile {fn.name} ({len(lines)} lines, showing {min(limit, len(lines))})")
    return f"{fn.name} 0x{fn.start:x}-0x{fn.highest_address:x}\n" + "\n".join(lines[:limit])


def op_disasm(bv, job):
    address = int(job["address"], 0)
    fn = containing(bv, address)
    if fn is None:
        return f"no function contains 0x{address:x}"
    ui(lambda: bv.navigate(bv, fn.start))
    limit = int(job.get("limit", 200))
    out = []
    for block in fn.basic_blocks:
        for line in block.disassembly_text:
            out.append(f"0x{line.address:x}  {line}")
    log(f"disasm {fn.name} ({len(out)} instructions, showing {min(limit, len(out))})")
    return "\n".join(out[:limit])


def op_xrefs(bv, job):
    address = int(job["address"], 0)
    direction = job.get("direction", "to")
    refs = []
    if direction == "to":
        for ref in bv.get_code_refs(address):
            fn = ref.function
            refs.append(f"code 0x{ref.address:x} in {fn.name if fn else '?'} 0x{fn.start:x}" if fn
                        else f"code 0x{ref.address:x}")
        for ref in bv.get_data_refs(address):
            fn = ref.function
            refs.append(f"data 0x{ref.address:x} in {fn.name if fn else '?'} 0x{fn.start:x}" if fn
                        else f"data 0x{ref.address:x}")
    else:
        for ref in bv.get_code_refs_from(address):
            refs.append(f"from 0x{ref:x}")
    log(f"xrefs {direction} 0x{address:x}: {len(refs)}")
    return f"xrefs {direction} 0x{address:x}: {len(refs)}\n" + "\n".join(refs[:200])


def op_symbol_at(bv, job):
    address = int(job["address"], 0)
    syms = bv.get_symbols(address)
    log(f"symbols at 0x{address:x}: {len(syms)}")
    return "\n".join(f"{s.name} ({s.type}) binding={s.binding}" for s in syms) or "(none)"


def op_comment(bv, job):
    address = int(job["address"], 0)
    text = job.get("text", "")
    ui(lambda: bv.set_comment_at(address, text))
    return bv.get_comment_at(address)


def op_strings(bv, job):
    query = job.get("query", "").lower()
    limit = int(job.get("limit", 40))
    hits = []
    for s in bv.get_strings():
        if query in s.value.lower():
            hits.append(f"0x{s.start:x}  {len(s.value):>4}  {s.value[:80]!r}")
            if len(hits) >= limit:
                break
    log(f"strings ~ {query!r}: {len(hits)} shown")
    return "\n".join(hits)


OPS = {
    "goto": op_goto,
    "decompile": op_decompile,
    "disasm": op_disasm,
    "xrefs": op_xrefs,
    "symbol_at": op_symbol_at,
    "comment": op_comment,
    "strings": op_strings,
}


def run_job(path):
    job_id = os.path.basename(path)[:-5]
    try:
        with open(path, "r", encoding="utf-8") as fh:
            job = json.load(fh)
        op = job.get("op")
        log(f"bridge: job {job_id} op={op} args={json.dumps(job)[:160]}")
        bv = view()
        if bv is None:
            result = "no active BinaryView"
        elif op not in OPS:
            result = f"unknown op {op!r}; known: {sorted(OPS)}"
        else:
            result = OPS[op](bv, job)
    except Exception:
        result = "job failed:\n" + traceback.format_exc()

    with open(os.path.join(RESULTS, job_id + ".txt"), "w", encoding="utf-8") as fh:
        fh.write(result or "")
    try:
        os.replace(path, os.path.join(DONE, job_id + ".json"))
    except OSError:
        pass
    log(f"bridge: job {job_id} done ({len(result or '')} chars)")


def worker():
    while True:
        for name in sorted(os.listdir(INBOX)):
            if name.endswith(".json"):
                run_job(os.path.join(INBOX, name))
        time.sleep(0.25)


log("bridge: watching " + INBOX)
threading.Thread(target=worker, name="bn-agent-bridge", daemon=True).start()
log("bridge: ready - enqueue with tools/annore/bn_job.py")
