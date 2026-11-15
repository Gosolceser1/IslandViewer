#!/usr/bin/env python3
"""Enqueue one visible job for the Binary Ninja GUI bridge and print its result.

    python tools/annore/bn_job.py goto       0x1454a0f58
    python tools/annore/bn_job.py decompile  0x140076d80 [lines]
    python tools/annore/bn_job.py disasm     0x140076d80 [lines]
    python tools/annore/bn_job.py xrefs      0x1454a0f58 [to|from]
    python tools/annore/bn_job.py symbol_at  0x140076d80
    python tools/annore/bn_job.py strings    "Resource File" [limit]
    python tools/annore/bn_job.py comment    0x140076d80 "text to set"

Run tools/annore/bn_gui_bridge.py inside Binary Ninja once (Scripts > Run Script...). Every job this
script enqueues is executed by that bridge, which navigates the GUI to the address and logs the step,
so the user sees the work instead of reading a transcript.

Exit codes: 0 result printed, 2 the bridge never answered (Binary Ninja closed or script not running).
"""
import json
import os
import sys
import time
import uuid

JOBS = os.path.join(os.environ.get("TEMP", "/tmp"), "opencode", "bn_jobs")
INBOX = os.path.join(JOBS, "inbox")
RESULTS = os.path.join(JOBS, "results")

USAGE = __doc__


def build(argv):
    if not argv:
        raise SystemExit(USAGE)
    op = argv[0].lower()
    job = {"op": op}
    if op == "goto":
        job["address"] = argv[1]
    elif op in ("decompile", "disasm"):
        job["address"] = argv[1]
        if len(argv) > 2:
            job["limit"] = int(argv[2])
    elif op == "xrefs":
        job["address"] = argv[1]
        if len(argv) > 2:
            job["direction"] = argv[2]
    elif op == "symbol_at":
        job["address"] = argv[1]
    elif op == "comment":
        job["address"] = argv[1]
        job["text"] = argv[2]
    elif op == "strings":
        job["query"] = argv[1]
        if len(argv) > 2:
            job["limit"] = int(argv[2])
    else:
        raise SystemExit(f"unknown op {op!r}\n{USAGE}")
    return job


def main(argv):
    job = build(argv)
    os.makedirs(INBOX, exist_ok=True)
    os.makedirs(RESULTS, exist_ok=True)

    job_id = f"{time.strftime('%H%M%S')}-{uuid.uuid4().hex[:8]}"
    job_path = os.path.join(INBOX, job_id + ".json")
    tmp = job_path + ".tmp"
    with open(tmp, "w", encoding="utf-8") as fh:
        json.dump(job, fh)
    os.replace(tmp, job_path)          # atomic: the bridge never sees a half-written job

    deadline = time.time() + 30
    while time.time() < deadline:
        result = os.path.join(RESULTS, job_id + ".txt")
        if os.path.exists(result):
            with open(result, "r", encoding="utf-8") as fh:
                sys.stdout.write(fh.read())
            os.remove(result)
            return 0
        time.sleep(0.1)

    print(f"bridge did not answer within 30 s for job {job_id}.", file=sys.stderr)
    print("Is Binary Ninja running, and is tools/annore/bn_gui_bridge.py loaded "
          "(Scripts > Run Script...)?", file=sys.stderr)
    return 2


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
