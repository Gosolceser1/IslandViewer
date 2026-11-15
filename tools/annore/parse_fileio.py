"""Turn the elevated wpr FileIO trace into the engine's actual file access order.

    python parse_fileio.py <trace.csv|trace.etl> [options]

Options:
    --install SUBSTR   only paths containing SUBSTR (case-insensitive); default is the
                       resolved game folder's name (--game-root, ANNO_GAME_DIR, ANNO1800_DIR).
                       With none of those the filter is off and the run prints NOT FOUND.
                       A filter that matches nothing fails instead of writing an empty report.
    --all              no path filter
    --game-root PATH   install root for --verify (default: ANNO_GAME_DIR, else ANNO1800_DIR,
                       else derived from the nearest ancestor of a traced path that contains
                       "maindata")
    --pid LIST         only rows from these PIDs, e.g. --pid 0x124C,0x6DA0
    --no-reads         skip the read-volume table
    --verify           compare summed transfer sizes against files on disk
    --top N            rows in the volume table (default 40)
    --out PATH         output file (default <trace>.first_touch.txt)

The CSV written by `tracerpt` is ~30 GB and its `User Data` column contains unquoted
commas, so `csv.reader` cannot be used.  Rows are streamed and only the three FileIo
row kinds we need are parsed.

Field layout, established from the trace itself (see FILEIO-TRACE.md):

  Create (opcode 64) user data
      IrpPtr, FileObject, IssuingThreadId, Options, Attributes, ShareAccess, Path
      -> FileObject is the second pointer, i.e. cols[-6] before the quoted path.

  Read (opcode 67) user data
      Offset, IrpPtr, FileObject, FileKey, IssuingThreadId, IoSize, Key, Flags
      -> IoSize is cols[-3]; FileObject is cols[-6].

  Join: (PID, FileObject) -> path.  The PID is required.  FILE_OBJECT pointers are
  kernel addresses that get reused, so a bare-pointer join attributes one process's
  reads to a file another process opened (measured on this trace: 172,089 reads
  attributed to a single .rdm that way, versus 2,207 real ones).

What the trace can and cannot show:
  * CAN: which files the engine opens, in what order, how often each is re-opened,
    how many Read events and how many bytes land on each, and the read sizes.
  * CANNOT: member names inside an archive.  Anno keeps `.ctt`/`.tmc`/`.dds`/`.fxo`
    inside `.rda`; a read of `data18.rda` at offset X says nothing about which member
    lives at X.  Create events for loose `data\\...\\x.dds` paths that do not exist on
    disk are failed probe opens, not evidence that the engine read a loose file.
"""

import argparse
import os
import re
import subprocess
import sys

CREATE_PREFIX = b"      FileIo,     Create,"
READ_PREFIX = b"      FileIo,       Read,"
CLOSE_PREFIX = b"      FileIo,      Close,"
HEX16 = re.compile(rb"0x[0-9A-Fa-f]{16}")
DEFAULT_INSTALL = ""  # NOT FOUND: the install folder name is machine state, resolved in main()


def convert(etl):
    """Convert an ETL to CSV with tracerpt.  An existing CSV is never rebuilt."""
    csv_path = os.path.splitext(etl)[0] + ".csv"
    if os.path.exists(csv_path) and os.path.getsize(csv_path) > 0:
        print(f"reusing {csv_path}  ({os.path.getsize(csv_path):,} bytes)")
        return csv_path
    print(f"converting {etl} ...")
    result = subprocess.run(["tracerpt", etl, "-o", csv_path, "-of", "CSV", "-y"],
                            capture_output=True, text=True)
    if result.returncode != 0 or not os.path.exists(csv_path):
        print("tracerpt failed:", result.stdout[-800:], result.stderr[-800:])
        return None
    return csv_path


def split_create(line):
    """(pid, fileobject, path, clock) for a FileIo Create row.

    The path is the last quoted string and may itself contain commas, so the row is
    cut at its opening quote and only the prefix is comma-split.
    """
    s = line.rstrip(b"\r\n")
    close_q = s.rfind(b'"')
    if close_q < 0:
        return None
    open_q = s.rfind(b'"', 0, close_q)
    if open_q < 0:
        return None
    path = s[open_q + 1:close_q].decode("latin-1")
    cols = s[:open_q].split(b",")
    if len(cols) < 18:
        return None
    pid = cols[9].strip().decode("latin-1")
    try:
        clock = int(cols[16])
    except ValueError:
        clock = 0
    fileobj = cols[-6].strip().decode("latin-1")
    if not fileobj.startswith("0x"):
        ptrs = HEX16.findall(s[:open_q])
        if len(ptrs) < 2:
            return None
        fileobj = ptrs[-1].decode("latin-1")
    return pid, fileobj, path, clock


def split_read(line):
    """(pid, offset, fileobject, size) for a FileIo Read row."""
    cols = line.rstrip(b"\r\n").split(b",")
    if len(cols) < 20:
        return None
    try:
        return (cols[9].strip().decode("latin-1"),
                int(cols[-8]),
                cols[-6].strip().decode("latin-1"),
                int(cols[-3]))
    except (ValueError, IndexError):
        return None


def pid_key(text):
    try:
        return int(text, 16)
    except ValueError:
        return -1


def extension(path):
    base = path.replace("\\", "/").rsplit("/", 1)[-1]
    if "." not in base:
        return "(none)"
    return "." + base.rsplit(".", 1)[-1].lower()


def game_root(args, paths):
    """Locate the install root for --verify, without typing one machine's Steam path in.

    Order: --game-root, then ANNO_GAME_DIR, then ANNO1800_DIR, then derived from the trace itself —
    the nearest ancestor of a traced path that contains `maindata`, which is the same test the C#
    tools use to accept a folder. Returns "" when nothing matches; the caller prints NOT FOUND
    rather than guessing.
    """
    explicit = (
        getattr(args, "game_root", None)
        or os.environ.get("ANNO_GAME_DIR")
        or os.environ.get("ANNO1800_DIR")
    )
    if explicit:
        return os.path.abspath(explicit)
    for path in paths:
        d = os.path.dirname(path)
        while d and os.path.dirname(d) != d:
            if os.path.isdir(os.path.join(d, "maindata")):
                return d
            d = os.path.dirname(d)
    return ""


def relative_to_root(path, root):
    """Strip `root` from a traced path, case-insensitively.

    The old code split on the literal "Anno 1800\\", so a differently named install folder made
    every row read 'disk ?' while the table still looked like a successful run. Returns None when
    the path is not under the root, which the caller reports as an unresolved row.
    """
    if not root:
        return None
    p = os.path.normpath(path)
    r = os.path.normpath(root)
    if os.path.normcase(p).startswith(os.path.normcase(r) + os.sep):
        return p[len(r) + 1:]
    return None


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("trace")
    ap.add_argument("--install", default=DEFAULT_INSTALL or None,
                    help="substring every traced path must contain (default: the resolved game "
                         "folder's name; with neither, no filter and the run says so)")
    ap.add_argument("--all", action="store_true")
    ap.add_argument("--game-root", default=None,
                    help="install root for --verify (default: ANNO_GAME_DIR, else ANNO1800_DIR, else "
                         "derived from the trace)")
    ap.add_argument("--pid", default="")
    ap.add_argument("--no-reads", action="store_true")
    ap.add_argument("--verify", action="store_true")
    ap.add_argument("--top", type=int, default=40)
    ap.add_argument("--out")
    args = ap.parse_args()

    if not os.path.exists(args.trace):
        print(f"NOT FOUND  {args.trace}")
        return 1
    csv_path = args.trace if args.trace.lower().endswith(".csv") else convert(args.trace)
    if csv_path is None:
        return 1

    install = args.install
    if install is None and not args.all:
        # No typed-in install name: use the resolved game folder's name when one is known.
        root = (
            args.game_root
            or os.environ.get("ANNO_GAME_DIR")
            or os.environ.get("ANNO1800_DIR")
            or ""
        )
        install = os.path.basename(os.path.normpath(root)) if root else ""
        if not install:
            print("NOT FOUND  no --install, --game-root, ANNO_GAME_DIR or ANNO1800_DIR: "
                  "the path filter is off (pass --install <folder name> or --all)")
    needle = None if args.all else (install.lower() or None)
    pids = {pid_key(p.strip()) for p in args.pid.split(",") if p.strip()} or None

    order = []
    handle_to_path = {}
    stat = {}            # path -> [creates, reads, bytes, first_row, last_row]
    clocks = {}
    read_sizes = {}
    align = {}
    cand = {}
    per_pid = {}         # pid -> [creates, reads]
    row = 0
    joined = unjoined = outside = 0
    first_clock = last_clock = None

    with open(csv_path, "rb", buffering=1 << 22) as stream:
        for line in stream:
            row += 1
            if line.startswith(CREATE_PREFIX):
                parsed = split_create(line)
                if parsed is None:
                    continue
                pid, fileobj, path, clock = parsed
                if pids and pid_key(pid) not in pids:
                    continue
                # Register every handle, even for paths outside the filter: a Read is
                # only joinable if its Create was seen, and dropping those Creates turned
                # 18,740 unattributable reads into 37,578.
                handle_to_path[(pid, fileobj)] = path
                if needle is not None and needle not in path.lower():
                    continue
                per_pid.setdefault(pid, [0, 0])[0] += 1
                entry = stat.get(path)
                if entry is None:
                    stat[path] = [1, 0, 0, row, row]
                    clocks[path] = clock
                    order.append(path)
                else:
                    entry[0] += 1
            elif line.startswith(READ_PREFIX):
                parsed = split_read(line)
                if parsed is None:
                    continue
                pid, offset, fileobj, size = parsed
                if pids and pid_key(pid) not in pids:
                    continue
                path = handle_to_path.get((pid, fileobj))
                if path is None:
                    unjoined += 1
                    continue
                if needle is not None and needle not in path.lower():
                    outside += 1
                    continue
                joined += 1
                per_pid.setdefault(pid, [0, 0])[1] += 1
                entry = stat.get(path)
                if entry is None:            # handle opened before the trace began
                    entry = stat[path] = [0, 0, 0, row, row]
                    clocks[path] = 0
                    order.append(path)
                entry[1] += 1
                entry[2] += size
                entry[4] = row
                hist = read_sizes.setdefault(path, {})
                hist[size] = hist.get(size, 0) + 1
                a = align.setdefault(path, [0, 0])
                a[1] += 1
                if offset % 4096 == 0:
                    a[0] += 1
                c = cand.setdefault(path, [0, 0])
                c[1] += size
            elif line.startswith(CLOSE_PREFIX):
                # Close user data: IrpPtr, FileObject, FileKey, IssuingThreadId.
                # FileObject is cols[-3].  Invalidating on Close is safe because
                # IRP_MJ_CLOSE fires only after the last reference is gone, so no Read
                # can follow for that handle.  Do NOT pop every 16-hex token in the row:
                # an IrpPtr can equal a live FILE_OBJECT and that silently dropped 27,919
                # reads before this was fixed.
                cols = line.rstrip(b"\r\n").split(b",")
                if len(cols) < 20:
                    continue
                pid = cols[9].strip().decode("latin-1")
                handle_to_path.pop((pid, cols[-3].strip().decode("latin-1")), None)

    print(f"rows {row:,}   distinct paths {len(order):,}   "
          f"reads joined {joined:,}   outside filter {outside:,}   reads without a Create {unjoined:,}")

    # A filter that matches nothing used to produce a full, empty-looking report and exit 0, which
    # reads as "the engine opened no file" rather than "the filter is wrong for this install".
    if needle is not None and not order:
        print(f"ERROR: no traced path contains {install!r}; {row:,} rows scanned. "
              f"Pass --install with this install's folder name, or --all.", file=sys.stderr)
        return 1

    out = args.out or (os.path.splitext(csv_path)[0] + ".first_touch.txt")
    lines = []
    w = lines.append
    w("# FileIO first-touch order and read volume")
    w(f"# source: {csv_path}")
    w(f"# filter: {'all paths' if needle is None else 'path contains ' + install!r}"
      f"{'' if not pids else '  pids=' + ','.join(hex(p) for p in sorted(pids))}")
    w(f"# rows scanned: {row:,}   distinct paths: {len(order):,}")
    w(f"# read events joined to a path: {joined:,}   outside filter: {outside:,}   no Create: {unjoined:,}")
    w("")

    w("## creates per PID (which processes touched the filtered paths)")
    w("#   pid         creates      reads")
    for pid, c in sorted(per_pid.items(), key=lambda kv: -kv[1][0]):
        w(f"  {pid:<12s} {c[0]:9d} {c[1]:10d}")
    w("")

    w("## first-touch order")
    w("#  idx     +s  creates     reads          bytes  path")
    base = min((c for c in clocks.values() if c), default=0)
    for i, path in enumerate(order, 1):
        e = stat[path]
        sec = (clocks.get(path, 0) - base) / 1e7 if clocks.get(path) else 0.0
        w(f"{i:6d} {sec:7.3f} {e[0]:8d} {e[1]:9d} {e[2]:13,d}  {path}")
    w("")

    w("## read volume by path (sorted by bytes)")
    w("#       reads          bytes  creates  path")
    for path, e in sorted(stat.items(), key=lambda kv: -kv[1][2]):
        if e[1]:
            w(f"{e[1]:12d} {e[2]:14,d} {e[0]:8d}  {path}")
    w("")

    w("## per-extension summary")
    ext = {}
    for path, e in stat.items():
        k = ext.setdefault(extension(path), [0, 0, 0, 0])
        k[0] += 1
        k[1] += e[0]
        k[2] += e[1]
        k[3] += e[2]
    w("#  files  creates     reads          bytes  ext")
    for name, k in sorted(ext.items(), key=lambda kv: -kv[1][3]):
        w(f"{k[0]:7d} {k[1]:8d} {k[2]:9d} {k[3]:13,d}  {name}")
    w("")

    w("## read sizes (IoSize) and offset alignment, top 25 by bytes")
    w("# a page-aligned offset with a 4 KiB/64 KiB size means paging I/O on a mapped")
    w("# section; unaligned offsets mean buffered ReadFile")
    for path, e in sorted(stat.items(), key=lambda kv: -kv[1][2])[:25]:
        hist = read_sizes.get(path, {})
        top = sorted(hist.items(), key=lambda kv: -kv[1])[:6]
        a = align.get(path, [0, 0])
        w(f"{path}")
        w(f"    reads {e[1]:,}  bytes {e[2]:,}  page-aligned {a[0]:,}/{a[1]:,}  sizes: "
          + ", ".join(f"{s}B x{c}" for s, c in top))
    w("")

    if args.verify:
        w("## verify: summed IoSize vs file size on disk")
        w("# path | reads | sum(IoSize) | disk bytes")
        root = game_root(args, order)
        w(f"# game root: {root or 'NOT FOUND'}")
        unresolved = 0
        rows = sorted(stat.items(), key=lambda kv: -kv[1][2])[:args.top]
        for path, e in rows:
            rel = relative_to_root(path, root)
            disk = "?"
            if rel is not None:
                try:
                    disk = f"{os.path.getsize(os.path.join(root, rel)):,}"
                except OSError:
                    pass
            if disk == "?":
                unresolved += 1
            w(f"{path}")
            w(f"    reads {e[1]:,}  sum(IoSize) {e[2]:,}  disk {disk}")
        w(f"# unresolved rows: {unresolved} of {len(rows)} "
          f"('?' = the path is not under the root, or the file is not on disk)")
        w("")

    with open(out, "w", encoding="utf-8") as handle:
        handle.write("\n".join(lines) + "\n")
    print(f"wrote {out}  ({os.path.getsize(out):,} bytes)")

    print("\n=== creates per PID")
    for pid, c in sorted(per_pid.items(), key=lambda kv: -kv[1][0])[:10]:
        print(f"  {pid:<12s} creates {c[0]:8d}  reads {c[1]:8d}")
    print(f"\n=== first 80 paths in first-touch order (of {len(order)})")
    for i, path in enumerate(order[:80], 1):
        print(f"{i:5d}  {path}")
    print("\n=== per-extension summary")
    for name, k in sorted(ext.items(), key=lambda kv: -kv[1][3])[:20]:
        print(f"  {k[0]:6d} files {k[2]:9d} reads {k[3]:14,d} bytes  {name}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
