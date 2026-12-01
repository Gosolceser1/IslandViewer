"""ghidra_session.py - one PyGhidra process, many Ghidra queries.

Why this exists
---------------
`analyzeHeadless` costs 1-3 minutes per question: it re-opens the 430 MB PE, re-creates the
Ghidra project manager and re-runs the script machinery.  Almost all of that is per *process*
work, not per *query* work.  This module starts PyGhidra once, opens the project once, opens the
program once, and then answers as many queries as the caller wants against the same live
`Program` object.  Measured on this machine (see ANNOTOOL.md, "PyGhidra session"):

    pyghidra.start()            4.0 s
    project open                0.2 s
    program open                3.3 s   (ghproj_anim, 272,473 functions)
    decompile one function      0.3 s

so a one-shot `ghidra.ps1 decomp <addr>` is ~8 s instead of ~90 s, and a script that decompiles
50 functions pays the 8 s once.

Read-only guarantee
-------------------
`pyghidra.open_project()` calls `ProjectManager.openProject(locator, restore=false,
isTransient=true)`.  A transient project is never written back to `<name>.gpr` / `<name>.rep`,
so opening `ghproj` (the authoritative project) here cannot damage it.  Modifications made
inside a transaction (`create_function_at`) live in memory only and are discarded on close.
`symbolise` is the one command that needs persistence and it refuses to touch `ghproj`.

Public API
----------
    from ghidra_session import open_session

    with open_session() as s:                    # ghproj_anim / Anno1800.exe by default
        print(s.decompile("14004ddb0")["code"])
        for r in s.xrefs_to("141c42170"):
            print(r["from"], r["type"], r["function"])

Environment overrides: GHIDRA_INSTALL_DIR, ANNO_PROJECT_ROOT, ANNO_PROJECT, ANNO_PROGRAM.
"""

from __future__ import annotations

import contextlib
import os
import re
import sys
import tempfile
import time

#: Derived from this file, not typed in: `tools\annore\ghidra_session.py` ->
#: `<repo>\tools\Ghidra_12.3-DEV_2026-11-24` (the official master build, 12.3-DEV, 2026-11-24).
#: ghidra.ps1:61-62 already locates the install the same way, and `install_dir()` still lets
#: ANNO_GHIDRA_INSTALL_DIR / GHIDRA_INSTALL_DIR win.
_REPO_ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
DEFAULT_INSTALL_DIR = os.path.join(_REPO_ROOT, "tools", "Ghidra_12.3-DEV_2026-11-24")
#: The project root is a scratch tree, so it belongs under the platform temp dir, not under one
#: user's profile. ANNO_PROJECT_ROOT overrides it (project_root()).
DEFAULT_PROJECT_ROOT = os.path.join(tempfile.gettempdir(), "opencode", "annore")
DEFAULT_PROJECT = "ghproj_anim"
DEFAULT_PROJECT_117 = "ghproj_117"
DEFAULT_PROGRAM = "/Anno1800.exe"
DEFAULT_PROGRAM_117 = "/Anno117.exe"

#: Projects that must never be mutated.  `ghproj` is the authoritative analysis (AGENTS.md).
READ_ONLY_PROJECTS = ("ghproj",)

_HEX_RE = re.compile(r"^(?:0[xX])?([0-9a-fA-F]+)(?:\+([0-9a-fA-F]+))?$")


# --------------------------------------------------------------------------- paths / config
def _looks_like_ghidra(path: str) -> bool:
    return bool(path) and os.path.isdir(os.path.join(path, "Ghidra")) and \
        os.path.isdir(os.path.join(path, "support"))


def install_dir() -> str:
    """Locate the Ghidra 12.3 install.

    The machine-wide GHIDRA_INSTALL_DIR may point at an older/deleted distribution (the 12.1.4
    and 12.2 installs were removed on 2026-11-07), so every candidate is validated before use.
    """
    candidates = [
        os.environ.get("ANNO_GHIDRA_INSTALL_DIR"),
        os.environ.get("GHIDRA_INSTALL_DIR"),
        DEFAULT_INSTALL_DIR,
    ]
    for c in candidates:
        if _looks_like_ghidra(c or ""):
            return c
    raise RuntimeError(
        "no usable Ghidra install found; tried: "
        + ", ".join(repr(c) for c in candidates if c)
        + " - set ANNO_GHIDRA_INSTALL_DIR or GHIDRA_INSTALL_DIR"
    )


def project_root() -> str:
    return os.environ.get("ANNO_PROJECT_ROOT") or DEFAULT_PROJECT_ROOT


def game() -> str:
    """The selected game: '117' or '1800'. ANNO_GAME (ghidra.ps1 --game) sets it."""
    value = (os.environ.get("ANNO_GAME") or "1800").strip().lower()
    return "117" if value in ("117", "anno117", "anno 117", "anno 117 - pax romana") else "1800"


def default_project() -> str:
    if os.environ.get("ANNO_PROJECT"):
        return os.environ["ANNO_PROJECT"]
    return DEFAULT_PROJECT_117 if game() == "117" else DEFAULT_PROJECT


def default_program() -> str:
    if os.environ.get("ANNO_PROGRAM"):
        return os.environ["ANNO_PROGRAM"]
    return DEFAULT_PROGRAM_117 if game() == "117" else DEFAULT_PROGRAM


def cache_dir() -> str:
    d = os.path.join(project_root(), "cache")
    os.makedirs(d, exist_ok=True)
    return d


def find_project_name(project_dir: str) -> str:
    """The Ghidra project *name* is the stem of the `.gpr` file inside the directory.

    A directory normally holds one project; when it holds several, prefer the one named after the
    directory, then the one carrying the selected game's number, then the 1800 analysis.
    """
    if not os.path.isdir(project_dir):
        raise FileNotFoundError(f"no Ghidra project directory at {project_dir}")
    names = sorted(f[:-4] for f in os.listdir(project_dir) if f.lower().endswith(".gpr"))
    if not names:
        raise FileNotFoundError(f"no .gpr in {project_dir}")
    folder = os.path.basename(os.path.normpath(project_dir)).lower()
    for n in names:
        if n.lower() == folder:
            return n
    digits = "117" if game() == "117" else "1800"
    for n in names:
        if digits in n:
            return n
    for n in names:
        if n.lower() == "anno1800":
            return n
    return names[0]


def is_read_only_project(project: str) -> bool:
    return os.path.basename(os.path.normpath(project)).lower() in READ_ONLY_PROJECTS


def ensure_started(verbose: bool = False):
    """Start the JVM + Ghidra exactly once per process."""
    import pyghidra

    if not pyghidra.started():
        # Cap the JVM heap (default would be 1/4 of RAM). A 2026-11-07 session reached 88 GB of
        # virtual memory in python.exe and took the machine down; ANNO_JVM_MAX overrides (e.g. 16g).
        from pyghidra.launcher import HeadlessPyGhidraLauncher
        launcher = HeadlessPyGhidraLauncher(verbose=verbose, install_dir=install_dir())
        launcher.add_vmargs(f"-Xmx{os.environ.get('ANNO_JVM_MAX', '8g')}")
        launcher.start()
    return pyghidra


# --------------------------------------------------------------------------- session
def tail_jump_target(code: bytes, va: int, max_instructions: int = 6):
    """The target of a thin thunk: a few straight-line instructions ending in a direct JMP.

    A 6-byte thunk such as `MOV RCX,[RDX]; JMP 0x1443d6124` has no .pdata entry, and a function created
    at it absorbs the jump target, so the decompile shows the target's code as the thunk's body. Returns
    the JMP target, or None when the code returns, calls, branches conditionally, jumps indirectly or
    runs longer than `max_instructions` first (not a thin thunk). None also when capstone is missing.
    """
    try:
        import capstone
    except ImportError:
        return None
    md = capstone.Cs(capstone.CS_ARCH_X86, capstone.CS_MODE_64)
    for n, ins in enumerate(md.disasm(code, va)):
        if n >= max_instructions:
            return None
        m = ins.mnemonic
        if m == "jmp":
            try:
                return int(ins.op_str, 16)  # direct only; "qword ptr [rip + x]" raises -> indirect
            except ValueError:
                return None
        if m in ("ret", "call", "int3", "hlt", "ud2") or m.startswith(("j", "loop")):
            return None
    return None


class Session:
    """A live Ghidra program plus the helpers the project's workflows need."""

    def __init__(self, program, project=None, project_name=None, project_dir=None,
                 monitor=None, warn=None):
        self.program = program
        self.project = project
        self.project_name = project_name
        self.project_dir = project_dir
        self._warn = warn or (lambda msg: print(msg, file=sys.stderr))
        self._decomp = None
        self._decomp_opts = None
        self._strings = None
        self._decomp_cache = {}
        self._space = program.getAddressFactory().getDefaultAddressSpace()
        if monitor is None:
            from ghidra.util.task import ConsoleTaskMonitor

            monitor = ConsoleTaskMonitor()
        self.monitor = monitor
        self._flat = None
        self._pe = None

    # -- lazy Ghidra sub-objects ---------------------------------------------------------
    @property
    def fm(self):
        return self.program.getFunctionManager()

    @property
    def rm(self):
        return self.program.getReferenceManager()

    @property
    def mem(self):
        return self.program.getMemory()

    @property
    def listing(self):
        return self.program.getListing()

    @property
    def symbols(self):
        return self.program.getSymbolTable()

    @property
    def api(self):
        if self._flat is None:
            from ghidra.program.flatapi import FlatProgramAPI

            self._flat = FlatProgramAPI(self.program)
        return self._flat

    # -- addresses -----------------------------------------------------------------------
    def addr(self, value):
        """Accept Address, int, '14004ddb0', '0x14004ddb0' or '14004ddb0+8'."""
        if value is None:
            return None
        if not isinstance(value, (str, int)):
            return value  # already an Address
        if isinstance(value, int):
            # Do NOT round-trip ints through str(): "5399236640" is a valid *hex* literal too and
            # would silently land on the wrong address.
            if 0 <= value < (1 << 63):
                return self._space.getAddress(value)
            return self._space.getAddress(format(value & 0xFFFFFFFFFFFFFFFF, "x"))
        text = str(value).strip()
        m = _HEX_RE.match(text)
        if not m:
            raise ValueError(f"not an address: {value!r}")
        a = self._space.getAddress(m.group(1).lower())
        if m.group(2):
            a = a.add(int(m.group(2), 16))
        return a

    @staticmethod
    def is_addr_text(value) -> bool:
        return isinstance(value, str) and bool(_HEX_RE.match(value.strip()))

    @staticmethod
    def hex(a) -> str:
        """Print an address the way AnnoTool.java does (no 0x prefix)."""
        if a is None:
            return "-"
        if isinstance(a, int):
            return format(a & 0xFFFFFFFFFFFFFFFF, "x")
        s = str(a)
        return s[2:] if s.lower().startswith("0x") else s

    # -- functions -----------------------------------------------------------------------
    def function_at(self, value, create: bool = False, name: str | None = None):
        a = self.addr(value)
        f = self.fm.getFunctionAt(a) or self.fm.getFunctionContaining(a)
        if f is not None or not create:
            return f
        return self.create_function_at(a, name)

    def create_function_at(self, value, name: str | None = None):
        """Define a function in memory.  Transient project: never saved, never written to disk."""
        a = self.addr(value)
        name = name or f"FUN_{self.hex(a)}"
        txid = self.program.startTransaction("ghidra_session: create function")
        try:
            ok = self.api.createFunction(a, name)
        finally:
            self.program.endTransaction(txid, True)
        if not ok:
            self._warn(f"could not create a function at {self.hex(a)}")
            return None
        self._warn(f"created {name} at {self.hex(a)} (in-memory only; not saved)")
        return self.fm.getFunctionAt(a)

    def func_info(self, value) -> dict:
        a = self.addr(value)
        f = self.fm.getFunctionContaining(a)
        if f is None:
            return {"address": self.hex(a), "function": None}
        callers = []
        for r in self.rm.getReferencesTo(f.getEntryPoint()):
            if not r.getReferenceType().isCall():
                continue
            c = self.fm.getFunctionContaining(r.getFromAddress())
            callers.append({"from": self.hex(r.getFromAddress()),
                            "function": c.getName() if c else "?"})
        return {
            "address": self.hex(a),
            "function": f.getName(),
            "entry": self.hex(f.getEntryPoint()),
            "body": f"{self.hex(f.getBody().getMinAddress())}..{self.hex(f.getBody().getMaxAddress())}",
            "bytes": f.getBody().getNumAddresses(),
            "thunk": bool(f.isThunk()),
            "calling": str(f.getCallingConventionName()),
            "callers": callers,
        }

    def functions_matching(self, pattern: str, limit: int = 200, regex: bool = False,
                           include_fun: bool = False, ignore_case: bool = True):
        """Substring/regex search over function names.  ~2.5 s for all 272k functions."""
        if regex:
            rx = re.compile(pattern, re.IGNORECASE if ignore_case else 0)
            test = rx.search
        elif ignore_case:
            needle = pattern.lower()
            test = lambda n: needle in n.lower()  # noqa: E731
        else:
            needle = pattern
            test = lambda n: needle in n  # noqa: E731

        out = []
        for f in self.fm.getFunctions(True):
            name = f.getName()
            if not include_fun and name.startswith("FUN_"):
                continue
            if not test(name):
                continue
            out.append(f)
            if len(out) >= limit:
                break
        return out

    # -- decompiler ----------------------------------------------------------------------
    def decompiler(self, eliminate_unreachable: bool = True, timeout: int = 60):
        """One DecompInterface for the whole session, disposed by close()."""
        from ghidra.app.decompiler import DecompInterface, DecompileOptions

        if self._decomp is None:
            ifc = DecompInterface()
            ifc.toggleCCode(True)
            ifc.toggleSyntaxTree(False)
            ifc.openProgram(self.program)
            self._decomp = ifc
            self._decomp_opts = DecompileOptions()
        opts = self._decomp_opts
        # AGENTS.md item 7: on .text1 the "eliminate unreachable code" pass makes the
        # decompiler drop blocks it cannot prove reachable; allow turning it off.
        opts.setEliminateUnreachable(bool(eliminate_unreachable))
        opts.setDefaultTimeout(int(timeout))
        self._decomp.setOptions(opts)
        return self._decomp

    def decompile(self, value, timeout: int = 60, create: bool = False,
                  eliminate_unreachable: bool = True, refresh: bool = False,
                  use_cache: bool = True, _thunk_depth: int = 0) -> dict:
        """Decompile the function at / containing `value`.

        Returns {'address', 'name', 'entry', 'body', 'code', 'error', 'cached', 'created'}.
        """
        a = self.addr(value)
        f = self.fm.getFunctionAt(a) or self.fm.getFunctionContaining(a)
        created = False
        resolved = None
        if f is None:
            # Every function in these projects is a 1-byte stub, so an address inside a body has no
            # Ghidra function, and creating one there decompiles from the middle of an instruction
            # stream. The PE exception table names the real start: use it before anything else.
            try:
                hit = self.pdata_entry(a.getOffset())
            except Exception as exc:  # noqa: BLE001 - never worse than before: fall back, say why
                self._warn(f".pdata lookup unavailable ({exc}); decompiling as before")
                hit = None
            if hit is not None and hit[0] != a.getOffset():
                ea = self.addr(hex(hit[0]))
                f = self.fm.getFunctionAt(ea)
                if f is None:
                    # A .pdata BeginAddress is a proven function start, so defining it is safe.
                    f = self.create_function_at(ea)
                    created = f is not None
                resolved = self.hex(ea)
        if f is None and create:
            target = tail_jump_target(self.bytes_at(a, 32), a.getOffset())
            if target is not None and target != a.getOffset() and _thunk_depth < 4:
                # Decompile the jump target as itself, labelled, instead of as this thunk's body.
                hit = self.decompile(hex(target), timeout=timeout, create=create,
                                     eliminate_unreachable=eliminate_unreachable, refresh=refresh,
                                     use_cache=use_cache, _thunk_depth=_thunk_depth + 1)
                hit = dict(hit)
                hit["thunk_from"] = self.hex(a)
                return hit
            f = self.create_function_at(a)
            created = f is not None
        if f is None:
            return {"address": self.hex(a), "name": None, "code": None,
                    "error": "NO FUNCTION", "cached": False, "created": False}

        key = (self.hex(f.getEntryPoint()), bool(eliminate_unreachable))
        if use_cache and not refresh and key in self._decomp_cache:
            hit = dict(self._decomp_cache[key])
            hit["cached"] = True
            return hit

        ifc = self.decompiler(eliminate_unreachable=eliminate_unreachable, timeout=timeout)
        res = ifc.decompileFunction(f, timeout, self.monitor)
        out = {
            "address": self.hex(a),
            "name": f.getName(),
            "entry": key,
            "body": f"{self.hex(f.getBody().getMinAddress())}..{self.hex(f.getBody().getMaxAddress())}",
            "code": None,
            "error": None,
            "cached": False,
            "created": created,
            "resolved_entry": resolved,
        }
        if res is None or not res.decompileCompleted():
            out["error"] = "DECOMP FAILED: " + (res.getErrorMessage() if res else "null")
        else:
            code = res.getDecompiledFunction().getC()
            # Ghidra may hand back CRLF; normalise so every consumer splits on "\n".
            out["code"] = code.replace("\r\n", "\n").replace("\r", "\n")
        if use_cache:
            self._decomp_cache[key] = out
        return out

    # -- cross references ----------------------------------------------------------------
    def xrefs_to(self, value) -> list:
        """Every reference Ghidra knows about (code, data, vtable slot, thunk)."""
        a = self.addr(value)
        out = []
        for r in self.rm.getReferencesTo(a):
            f = self.fm.getFunctionContaining(r.getFromAddress())
            out.append({
                "from": self.hex(r.getFromAddress()),
                "type": str(r.getReferenceType()),
                "is_call": bool(r.getReferenceType().isCall()),
                "is_data": bool(r.getReferenceType().isData()),
                "function": f.getName() if f else "?",
                "function_entry": self.hex(f.getEntryPoint()) if f else "?",
            })
        return out

    def vtable(self, value, max_slots: int = 256) -> list:
        """Read 8-byte function pointers until 0 / unreadable / outside memory."""
        base = self.addr(value)
        out = []
        for i in range(int(max_slots)):
            slot = base.add(i * 8)
            try:
                v = self.mem.getLong(slot)
            except Exception:
                out.append({"index": i, "slot": self.hex(slot), "target": None,
                            "name": None, "note": "read fail"})
                break
            if v == 0:
                out.append({"index": i, "slot": self.hex(slot), "target": "0",
                            "name": None, "note": "end"})
                break
            try:
                t = self.addr(v & 0xFFFFFFFFFFFFFFFF)
            except Exception:
                out.append({"index": i, "slot": self.hex(slot), "target": hex(v),
                            "name": None, "note": "bad address"})
                break
            f = self.fm.getFunctionAt(t)
            name = f.getName() if f else None
            if name is None:
                c = self.fm.getFunctionContaining(t)
                if c is not None:
                    name = f"{c.getName()}+{self.hex(t.subtract(c.getEntryPoint()))}"
            out.append({"index": i, "slot": self.hex(slot), "target": self.hex(t),
                        "name": name, "note": None})
        return out

    def ptr_strings(self, value, count: int = 8) -> list:
        base = self.addr(value)
        out = []
        for i in range(int(count)):
            slot = base.add(i * 8)
            try:
                p = self.mem.getLong(slot)
            except Exception:
                out.append((i, self.hex(slot), None, "read fail"))
                continue
            if p == 0:
                out.append((i, self.hex(slot), None, "0"))
                continue
            try:
                a = self.addr(p & 0xFFFFFFFFFFFFFFFF)
            except Exception:
                out.append((i, self.hex(slot), None, "bad address"))
                continue
            text = None
            try:
                from ghidra.program.model.data import StringDataInstance

                d = self.listing.getDataAt(a)
                if d is not None and d.hasStringValue():
                    text = StringDataInstance.getStringDataInstance(d).getStringValue()
                if text is None:
                    raw = self.bytes_at(a, 256)
                    text = raw.split(b"\x00", 1)[0].decode("latin-1", "replace")
            except Exception as exc:  # pragma: no cover - diagnostic path
                text = f"<{exc}>"
            if text is not None:
                text = "".join(c if 0x20 <= ord(c) < 0x7F else "." for c in text)
            out.append((i, self.hex(slot), self.hex(a), text))
        return out

    # -- strings -------------------------------------------------------------------------
    def _strings_cache_path(self) -> str:
        name = re.sub(r"[^A-Za-z0-9_.-]", "_", self.project or "unknown")
        return os.path.join(cache_dir(), f"strings.{name}.tsv")

    def _fingerprint(self) -> str:
        """Newest mtime of the *program database* files, ignoring Ghidra's open-time bookkeeping.

        Program.getModificationDate() is not exposed to JPype here, and mtimes of `~index.dat` /
        `project.prp` change on every open, so those are excluded: what is left (`db.*.gbf`,
        `00000000.prp`) only changes when the program itself is saved.
        """
        best = 0
        try:
            for root, _dirs, files in os.walk(self.project_dir):
                for fn in files:
                    # Only real program files: Ghidra touches ~index.dat / project.prp on open and
                    # writes tmp*.ps into the .db folder while a program is open.
                    if fn.startswith("~") or fn.startswith("tmp") or fn == "project.prp":
                        continue
                    if not fn.endswith((".gbf", ".prp", ".gpr")):
                        continue
                    try:
                        best = max(best, int(os.path.getmtime(os.path.join(root, fn))))
                    except OSError:
                        pass
        except Exception:
            return "0"
        return str(best)

    def scan_strings(self, progress=None) -> list:
        """Walk every defined data item once and keep the ones Ghidra types as strings.

        ~11 s on ghproj_anim (2,281,106 data items, 67,511 strings).  The result is cached on
        disk because the string table only changes when the project is re-analysed.
        """
        from ghidra.program.model.data import StringDataInstance

        out = []
        it = self.listing.getDefinedData(True)
        n = 0
        while it.hasNext():
            d = it.next()
            n += 1
            if n % 500000 == 0 and progress:
                progress(f"  ... {n} data items, {len(out)} strings")
            try:
                if not d.hasStringValue():
                    continue
                v = StringDataInstance.getStringDataInstance(d).getStringValue()
            except Exception:
                continue
            if not v:
                continue
            out.append((self.hex(d.getAddress()), v))
        return out

    @staticmethod
    def _escape(s: str) -> str:
        return s.replace("\\", "\\\\").replace("\t", "\\t").replace("\n", "\\n").replace("\r", "\\r")

    @staticmethod
    def _unescape(s: str) -> str:
        out = []
        i = 0
        while i < len(s):
            c = s[i]
            if c == "\\" and i + 1 < len(s):
                n = s[i + 1]
                out.append({"t": "\t", "n": "\n", "r": "\r", "\\": "\\"}.get(n, n))
                i += 2
                continue
            out.append(c)
            i += 1
        return "".join(out)

    def strings(self, refresh: bool = False, progress=None) -> list:
        """[(address_string, value)] for every defined string, cached in <root>\\cache."""
        if self._strings is not None and not refresh:
            return self._strings
        path = self._strings_cache_path()
        fp = self._fingerprint()
        if not refresh and os.path.exists(path):
            try:
                with open(path, "r", encoding="utf-8", newline="") as fh:
                    head = fh.readline()
                    if head.startswith(f"#fp\t{fp}\t"):
                        rows = []
                        for line in fh:
                            line = line.rstrip("\n")
                            if not line:
                                continue
                            a, _, v = line.partition("\t")
                            rows.append((a, self._unescape(v)))
                        self._strings = rows
                        return rows
            except Exception:
                pass
        if progress:
            progress("scanning defined strings (first run for this project, ~12 s)")
        rows = self.scan_strings(progress=progress)
        try:
            with open(path, "w", encoding="utf-8", newline="") as fh:
                fh.write(f"#fp\t{fp}\t{len(rows)}\n")
                for a, v in rows:
                    fh.write(f"{a}\t{self._escape(v)}\n")
        except Exception as exc:
            if progress:
                progress(f"  (could not write string cache: {exc})")
        self._strings = rows
        return rows

    def strings_matching(self, terms, limit: int = 400, refresh: bool = False) -> list:
        if isinstance(terms, str):
            terms = [terms]
        needles = [t.lower() for t in terms]
        out = []
        for a, v in self.strings(refresh=refresh):
            low = v.lower()
            if any(t in low for t in needles):
                out.append((a, v))
                if len(out) >= limit:
                    break
        return out

    def string_xrefs(self, terms, limit: int = 400, refresh: bool = False) -> list:
        """[(string_addr, value, [xref dicts])] - the AnnoTool `xref <term>` query."""
        out = []
        for a, v in self.strings_matching(terms, limit=limit, refresh=refresh):
            out.append((a, v, self.xrefs_to(a)))
        return out

    # -- code ----------------------------------------------------------------------------
    @staticmethod
    def _first(it):
        for item in it:
            return item
        return None

    def function_before(self, value):
        """The owning function, by entry order.

        Every project copy in this workspace was imported without analysis: 0 instructions and a
        1-byte body for all 213k functions.  `getFunctionContaining` therefore only matches the
        entry byte itself, so fall back to the nearest function entry at or below the address.
        """
        a = self.addr(value)
        f = self.fm.getFunctionAt(a)
        if f is not None:
            return f
        f = self.fm.getFunctionContaining(a)
        if f is not None and f.getBody().getNumAddresses() > 1:
            return f
        return self._first(self.fm.getFunctions(a, False))

    def function_after(self, func):
        return self._first(self.fm.getFunctions(func.getEntryPoint().add(1), True))

    def function_range(self, value, max_bytes: int = 0x4000):
        """(function, lo, hi) worth disassembling.

        A real body is used as-is.  A 1-byte stub means nothing was ever disassembled, so the range
        is the entry up to the next function entry (capped).  Callers must treat that range as a
        *candidate* extent: the last bytes can belong to padding or the next routine's data.
        """
        f = self.function_before(value)
        if f is None:
            return None
        lo = f.getEntryPoint()
        body = f.getBody()
        hi = body.getMaxAddress().add(1)
        if body.getNumAddresses() <= 1:
            nxt = self.function_after(f)
            hi = nxt.getEntryPoint() if nxt is not None else lo.add(max_bytes)
            if hi.compareTo(lo) <= 0 or hi.subtract(lo) > max_bytes:
                hi = lo.add(max_bytes)
        return f, lo, hi

    def disasm(self, start, end, max_instructions: int = 5000) -> list:
        """Disassemble `start`..`end` and return (address, instruction, function) rows.

        Disassembly mutates the listing and therefore needs a transaction.  The previous version
        called FlatProgramAPI.disassemble outside one; Ghidra threw NoTransactionException, the
        `except Exception` swallowed it and the command printed nothing for every range.  One
        DisassembleCommand restricted to [start, end) decodes the whole range in one pass and, being
        restricted, cannot follow a call/jump out of it and turn a small query into a program sweep.
        """
        s = self.addr(start)
        e = self.addr(end)
        if s.compareTo(e) >= 0:
            raise ValueError("start must be below end")
        from ghidra.app.cmd.disassemble import DisassembleCommand
        from ghidra.program.model.address import AddressSet

        txid = self.program.startTransaction("ghidra_session: disassemble range")
        try:
            cmd = DisassembleCommand(s, AddressSet(s, e.subtract(1)), True)
            cmd.applyTo(self.program, self.monitor)
        except Exception as exc:  # uninitialized / non-executable memory, cancelled monitor
            self._warn(f"disassemble {self.hex(s)}..{self.hex(e)}: {exc}")
        finally:
            self.program.endTransaction(txid, True)

        out = []
        cur = s
        while cur.compareTo(e) < 0 and len(out) < max_instructions:
            ins = self.listing.getInstructionAt(cur)
            if ins is None:
                cur = cur.add(1)
                continue
            f = self.function_before(cur)
            out.append((self.hex(cur), str(ins), f.getName() if f else "?"))
            cur = ins.getMaxAddress().add(1)
        return out

    @property
    def pe(self):
        """The executable as bytes, for questions the (unanalysed) listing cannot answer."""
        if self._pe is None:
            self._pe = _PeImage(self.program.getExecutablePath())
        return self._pe

    def pdata_entry(self, va: int):
        """(entry, chunk_begin, chunk_end) of the function holding `va`, from the PE exception table
        (chained unwind entries followed to the parent), or None - leaf functions that need no unwind
        data have no entry. See tools/annore/pe_unwind.py."""
        if getattr(self, "_pdata", None) is None:
            here = os.path.dirname(os.path.abspath(__file__))
            if here not in sys.path:
                sys.path.insert(0, here)
            import pe_unwind
            self._pdata = pe_unwind.Pe(self.pe.path)
        pe = self._pdata
        hit = pe.entry(pe.rva_of(int(va)))
        if hit is None:
            return None
        entry, (begin, end, _unwind), _chain = hit
        return pe.va_of(entry), pe.va_of(begin), pe.va_of(end)

    def scan_direct_calls(self, value, limit: int = 500) -> list:
        """(site, kind) for every direct `call rel32` / `jmp rel32` to `value`.

        Exact by encoding: E8/E9 with the standard 4-byte displacement.  Indirect calls
        (`call [reg+off]`, `call [rip+off]`) are not resolvable from bytes alone and are not
        reported.
        """
        return self.pe.scan_rel32(self.addr(value).getOffset(), limit=limit)

    def scan_refs(self, value, limit: int = 500) -> list:
        """(site, kind) for every exact byte-encoded reference to `value`.

        Kinds: `call rel32`, `jmp rel32`, `mov r32,imm32`, `mov r64,imm64`, `qword pointer`.
        RIP-relative instructions are not decoded and therefore not reported.
        """
        return self.pe.scan_refs(self.addr(value).getOffset(), limit=limit)

    def section_of(self, value) -> str:
        """`code` or `data` for the memory block containing `value` (not a block-name guess)."""
        blk = self.mem.getBlock(self.addr(value))
        if blk is None:
            return "?"
        return "code" if blk.isExecute() else "data"

    def bytes_at(self, value, length: int = 64) -> bytes:
        a = self.addr(value)
        # Memory.getBytes(Address,int) does not exist; the flat API allocates the byte[] for us.
        data = self.api.getBytes(a, int(length))
        return bytes((b & 0xFF) for b in data)

    def hexdump(self, value, length: int = 64) -> list:
        a = self.addr(value)
        raw = self.bytes_at(a, length)
        lines = []
        for i in range(0, len(raw), 16):
            chunk = raw[i:i + 16]
            hx = " ".join(f"{b:02x}" for b in chunk)
            asc = "".join(chr(b) if 0x20 <= b < 0x7F else "." for b in chunk)
            lines.append(f"{self.hex(a.add(i))}  {hx:<48} {asc}")
        return lines

    # -- cleanup -------------------------------------------------------------------------
    def dispose(self):
        if self._decomp is not None:
            try:
                self._decomp.dispose()
            except Exception:
                pass
            self._decomp = None


# --------------------------------------------------------------------------- PE byte scan
class _PeImage:
    """The executable read as bytes, for questions the listing cannot answer.

    The project copies in this workspace were imported without analysis (0 instructions, every
    function body 1 byte), so listing-derived xrefs, callers and callees are empty.  The bytes are
    still there.  Everything here matches a byte pattern whose meaning is fixed by the x86-64
    encoding, and every hit is labelled with that pattern - no instruction-boundary guessing.
    """

    def __init__(self, path: str):
        import mmap
        import struct

        path = str(path)
        if path.startswith("/") and len(path) > 2 and path[2] == ":":
            path = path[1:]  # Ghidra reports Windows paths with a leading slash
        self.path = os.path.abspath(path)
        with open(self.path, "rb") as fh:
            self._mm = mmap.mmap(fh.fileno(), 0, access=mmap.ACCESS_READ)
        hdr = self._mm[:0x1000]
        e = struct.unpack_from("<I", hdr, 0x3C)[0]
        nsec = struct.unpack_from("<H", hdr, e + 6)[0]
        opt = e + 24
        magic = struct.unpack_from("<H", hdr, opt)[0]
        self.base = struct.unpack_from("<Q", hdr, opt + (24 if magic == 0x20B else 20))[0]
        so = opt + (240 if magic == 0x20B else 224)
        # Data directory 3 is the PE exception table (.pdata).  Ghidra labels that block ".data"
        # here, so it must be identified by directory, not by name: refs whose *source* is a
        # RUNTIME_FUNCTION entry are not xrefs and must never be reported as evidence.
        dd = opt + (112 if magic == 0x20B else 96)
        exc_rva, exc_size = struct.unpack_from("<II", hdr, dd + 3 * 8)
        self.pdata = ((self.base + exc_rva, self.base + exc_rva + exc_size)
                      if exc_rva and exc_size else None)
        self.exec_sections = []   # (name, va_of_first_byte, file_offset, raw_size)
        self.data_sections = []
        for i in range(nsec):
            o = so + i * 40
            name = hdr[o:o + 8].rstrip(b"\0").decode("ascii", "replace")
            vsize, va, rsize, raw = struct.unpack_from("<IIII", hdr, o + 8)
            flags = struct.unpack_from("<I", hdr, o + 36)[0]
            entry = (name, self.base + va, raw, min(rsize, max(vsize, rsize)))
            if not rsize:
                continue
            if flags & 0x20000000:            # IMAGE_SCN_MEM_EXECUTE
                self.exec_sections.append(entry)
            elif flags & 0x40000000 and raw:  # IMAGE_SCN_MEM_READ
                self.data_sections.append(entry)

    def in_pdata(self, value: int) -> bool:
        """True when `value` is a RUNTIME_FUNCTION entry (PE data directory 3)."""
        return bool(self.pdata) and self.pdata[0] <= value < self.pdata[1]

    def _scan_rel(self, blob, va, opcode: int, target: int):
        import struct

        out = []
        i = blob.find(bytes([opcode]))
        while i >= 0:
            if i + 5 <= len(blob):
                rel = struct.unpack_from("<i", blob, i + 1)[0]
                if (va + i + 5 + rel) & 0xFFFFFFFFFFFFFFFF == target:
                    out.append(va + i)
            i = blob.find(bytes([opcode]), i + 1)
        return out

    def scan_rel32(self, target: int, limit: int = 500) -> list:
        """(site, kind) for direct call/jmp rel32 sites that land exactly on `target`."""
        hits = []
        for name, va, raw, size in self.exec_sections:
            blob = self._mm[raw:raw + size]
            for opcode, kind in ((0xE8, "call rel32"), (0xE9, "jmp rel32")):
                for site in self._scan_rel(blob, va, opcode, target):
                    hits.append((site, kind))
            if len(hits) >= limit:
                break
        return hits[:limit]

    #: Opcodes commonly encoded with a RIP-relative modrm (`mod=00, rm=101`).  The list is only a
    #: prefilter: a hit is reported only when `rip + disp32` equals the requested address exactly.
    _RIP_OPS = rb"\x8d\x8b\x89\x3b\x39\x03\x01\x85\xc7\xff\x8f\x63"
    #: modrm = mod 00, rm 101 with reg 000..111 -> [rip+disp32] for any destination register.
    _RIP_MODRM = rb"\x05\x0d\x15\x1d\x25\x2d\x35\x3d"

    def _scan_rip(self, blob, va, target: int):
        import re
        import struct

        mask = 0xFFFFFFFFFFFFFFFF
        out = []
        rx = re.compile(b"[" + self._RIP_OPS + b"][" + self._RIP_MODRM + b"]")
        for m in rx.finditer(blob):
            i = m.start()
            if i + 6 > len(blob):
                break
            disp = struct.unpack_from("<i", blob, i + 2)[0]
            if (va + i + 6 + disp) & mask == target:
                start = i - 1 if i >= 1 and 0x40 <= blob[i - 1] <= 0x4F else i
                out.append((va + start, f"rip-rel op{blob[i]:02x}"))
        return out

    def scan_refs_many(self, targets) -> dict:
        """{target: [(site, kind)]} for many targets in ONE pass (scan_refs walks the sections once per target).

        Code sections: RIP-relative operands (same prefilter as _scan_rip) and `mov r64, imm64`. Data sections:
        8-byte-aligned absolute pointers. Only exact hits on a wanted target are kept.
        """
        import re
        import struct

        wanted = {t & 0xFFFFFFFFFFFFFFFF for t in targets}
        out = {t: [] for t in wanted}
        mask = 0xFFFFFFFFFFFFFFFF
        rx = re.compile(b"[" + self._RIP_OPS + b"][" + self._RIP_MODRM + b"]")
        for name, va, raw, size in self.exec_sections:
            blob = self._mm[raw:raw + size]
            for m in rx.finditer(blob):
                i = m.start()
                if i + 6 > len(blob):
                    break
                t = (va + i + 6 + struct.unpack_from("<i", blob, i + 2)[0]) & mask
                if t in wanted:
                    start = i - 1 if i >= 1 and 0x40 <= blob[i - 1] <= 0x4F else i
                    out[t].append((va + start, f"rip-rel op{blob[i]:02x}"))
            for m in re.finditer(b"\x48[\xb8-\xbf]", blob):
                i = m.start()
                if i + 10 <= len(blob):
                    t = struct.unpack_from("<Q", blob, i + 2)[0]
                    if t in wanted:
                        out[t].append((va + i, "mov r64,imm64"))
        for name, va, raw, size in self.data_sections:
            blob = self._mm[raw:raw + size]
            for off in range(0, len(blob) - 7, 8):
                t = struct.unpack_from("<Q", blob, off)[0]
                if t in wanted:
                    out[t].append((va + off, "qword pointer"))
        return out

    def scan_refs(self, target: int, limit: int = 500) -> list:
        """(site, kind) for exact byte-encoded references to `target`."""
        import struct

        hits = []
        wide = struct.pack("<Q", target & 0xFFFFFFFFFFFFFFFF)
        narrow = struct.pack("<I", target & 0xFFFFFFFF)
        for name, va, raw, size in self.exec_sections:
            blob = self._mm[raw:raw + size]
            for opcode, kind in ((0xE8, "call rel32"), (0xE9, "jmp rel32")):
                for site in self._scan_rel(blob, va, opcode, target):
                    hits.append((site, kind))
            for site, kind in self._scan_rip(blob, va, target):
                hits.append((site, kind))
            i = blob.find(wide)
            while i >= 0:
                # 48 B8+r imm64  (mov r64, imm64) - a fixed encoding, no boundary guess.
                if i >= 2 and blob[i - 2] == 0x48 and 0xB8 <= blob[i - 1] <= 0xBF:
                    hits.append((va + i - 2, "mov r64,imm64"))
                i = blob.find(wide, i + 1)
            i = blob.find(narrow)
            while i >= 0:
                # B8+r imm32 (mov r32, imm32); REX.W would make it the imm64 case above.
                if i >= 1 and 0xB8 <= blob[i - 1] <= 0xBF and not (
                        i >= 2 and 0x48 <= blob[i - 2] <= 0x4F):
                    hits.append((va + i - 1, "mov r32,imm32"))
                i = blob.find(narrow, i + 1)
            if len(hits) >= limit:
                break
        if len(hits) < limit:
            for name, va, raw, size in self.data_sections:
                blob = self._mm[raw:raw + size]
                i = blob.find(wide)
                while i >= 0 and len(hits) < limit:
                    if i % 8 == 0:
                        hits.append((va + i, "qword pointer"))
                    i = blob.find(wide, i + 1)
        return hits[:limit]


# --------------------------------------------------------------------------- opener
def _looks_like_lock_error(exc: BaseException) -> bool:
    text = str(exc).lower()
    return "lock" in text and ("unable to lock" in text or "lockexception" in text)


def open_project_locked(pyghidra, project_dir: str, project_name: str,
                        attempts: int | None = None, delay: float = 5.0, log=None):
    """pyghidra.open_project with retries.

    Ghidra takes an exclusive `.lock` on the project directory, so a second process opening the
    same project at the same time fails with `LockException`.  Other agents share `ghproj_anim`,
    so wait for the lock instead of dying on it.  ANNO_LOCK_WAIT=<seconds> overrides the budget
    (0 = fail immediately, work in a private copy instead).
    """
    log = log or (lambda msg: print(msg, file=sys.stderr))
    wait = float(os.environ.get("ANNO_LOCK_WAIT", "40") or 0)
    if attempts is None:
        attempts = max(1, int(wait / delay) + 1) if wait > 0 else 1
    last = None
    for attempt in range(attempts):
        try:
            return pyghidra.open_project(project_dir, project_name)
        except Exception as exc:
            if not _looks_like_lock_error(exc):
                raise
            last = exc
            if attempt == 0:
                log(f"project {project_name} is locked by another process; "
                    f"waiting up to {wait:.0f}s "
                    f"(use --project <copy>, or ANNO_LOCK_WAIT=0 to fail fast)")
            time.sleep(delay)
    log(f"gave up on {project_name} after {wait:.0f}s: another agent is probably using it. "
        f"Make your own copy with: ghidra.ps1 clone {project_name} ghproj_<name>, then run with "
        f"--project ghproj_<name> (or raise ANNO_LOCK_WAIT).")
    raise last


def names_overlay_path() -> str:
    """Persistent names, kept outside the (transient) project.

    <b>Scoped per game.</b> The two executables share the image base but not the code: at
    <c>0x141de21d0</c> Anno1800.exe has <c>MOV [RSP+0x20],R9</c> (the
    <c>CreateTerrainQuadNode</c> prologue) while Anno117.exe has <c>MOV [RDX+0x68],RAX</c>
    (<c>48 89 42 68</c>), an unrelated function. Applying the 1800 overlay to a 117 session
    therefore invents names at addresses that hold different code, and those names then reach
    inventory <c>named.tsv</c> as if they were 117 findings. Anno 1800 keeps <c>names.json</c>
    (the existing 187 entries are 1800 findings, so no migration is needed); Anno 117 gets
    <c>names-117.json</c>, empty until a 117 name is proven there.
    """
    if os.environ.get("ANNO_NAMES"):
        return os.environ["ANNO_NAMES"]
    suffix = "" if game() == "1800" else "-" + game()
    return os.path.join(project_root(), f"names{suffix}.json")


def load_names_overlay() -> dict:
    import json
    path = names_overlay_path()
    if not os.path.exists(path):
        return {}
    with open(path, encoding="utf-8") as fh:
        return json.load(fh)


def save_names_overlay(names: dict) -> None:
    import json
    path = names_overlay_path()
    tmp = path + ".tmp"
    with open(tmp, "w", encoding="utf-8", newline="\n") as fh:
        json.dump(names, fh, indent=1, sort_keys=True)
    os.replace(tmp, path)


def apply_names_overlay(s) -> int:
    """Re-apply saved names (`rename`) to this session.

    Projects open transient (nothing is written back), so names recovered in one session would be
    lost. The overlay maps hex address -> {"name", "evidence"}; a function is created where none
    exists. Failures are reported, never silently skipped.
    """
    names = load_names_overlay()
    if not names:
        return 0
    from ghidra.program.model.symbol import SourceType
    applied = 0
    tx = s.program.startTransaction("ghidra_session: names overlay")
    try:
        for addr, rec in names.items():
            try:
                a = s.addr(addr)
                f = s.fm.getFunctionAt(a)
                if f is None:
                    s.api.createFunction(a, rec["name"])
                    f = s.fm.getFunctionAt(a)
                if f is not None:
                    f.setName(rec["name"], SourceType.USER_DEFINED)
                else:
                    s.api.createLabel(a, rec["name"], True)
                applied += 1
            except Exception as exc:
                s._warn(f"names overlay: {addr} {rec.get('name')}: {exc}")
    finally:
        s.program.endTransaction(tx, True)
    return applied


def types_overlay_path() -> str:
    """Persistent structure types and parameter types (`types` command), per game like the names overlay."""
    if os.environ.get("ANNO_TYPES"):
        return os.environ["ANNO_TYPES"]
    suffix = "" if game() == "1800" else "-" + game()
    return os.path.join(project_root(), f"types{suffix}.json")


def load_types_overlay() -> dict:
    import json
    path = types_overlay_path()
    if not os.path.exists(path):
        return {"structs": {}, "params": {}}
    with open(path, encoding="utf-8") as fh:
        data = json.load(fh)
    data.setdefault("structs", {})
    data.setdefault("params", {})
    return data


def save_types_overlay(data: dict) -> None:
    import json
    path = types_overlay_path()
    tmp = path + ".tmp"
    with open(tmp, "w", encoding="utf-8", newline=chr(10)) as fh:
        json.dump(data, fh, indent=1, sort_keys=True)
    os.replace(tmp, path)


_BASE_TYPES = {
    "byte": "ByteDataType", "char": "CharDataType", "bool": "BooleanDataType",
    "short": "ShortDataType", "ushort": "UnsignedShortDataType", "word": "WordDataType",
    "int": "IntegerDataType", "uint": "UnsignedIntegerDataType", "dword": "DWordDataType",
    "longlong": "LongLongDataType", "ulonglong": "UnsignedLongLongDataType", "qword": "QWordDataType",
    "float": "FloatDataType", "double": "DoubleDataType", "pointer": "PointerDataType",
}


def resolve_type(s, text: str, structs: dict):
    """'float', 'uint', 'float[3]', 'RiverPoint1800', 'RiverPoint1800 *' -> a Ghidra DataType (structs from `structs`)."""
    import ghidra.program.model.data as gd
    t = text.strip()
    if t.endswith("*"):
        inner = t[:-1].strip()
        return gd.PointerDataType(resolve_type(s, inner, structs) if inner else gd.VoidDataType.dataType)
    if t.endswith("]") and "[" in t:
        base, count = t[:-1].split("[", 1)
        elem = resolve_type(s, base, structs)
        return gd.ArrayDataType(elem, int(count, 0), elem.getLength())
    if t in _BASE_TYPES:
        return getattr(gd, _BASE_TYPES[t]).dataType
    if t == "void":
        return gd.VoidDataType.dataType
    if t in structs:
        return build_struct(s, t, structs)
    raise ValueError(f"unknown type '{t}' (base types: {', '.join(sorted(_BASE_TYPES))}, or a struct from the overlay)")


def build_struct(s, name: str, structs: dict):
    """The overlay struct as a Ghidra StructureDataType under /anno, fields at their exact offsets, gaps undefined."""
    import ghidra.program.model.data as gd
    spec = structs[name]
    dtm = s.program.getDataTypeManager()
    cat = gd.CategoryPath("/anno")
    st = gd.StructureDataType(cat, name, int(spec["size"]), dtm)
    for field in spec.get("fields", []):
        off, ftype, fname = int(field[0], 0) if isinstance(field[0], str) else int(field[0]), field[1], field[2]
        comment = field[3] if len(field) > 3 else None
        dt = resolve_type(s, ftype, structs)
        st.replaceAtOffset(off, dt, dt.getLength(), fname, comment)
    if spec.get("evidence"):
        st.setDescription(spec["evidence"])
    return dtm.addDataType(st, gd.DataTypeConflictHandler.REPLACE_HANDLER)


def apply_types_overlay(s) -> int:
    """Create every overlay struct and retype the recorded function parameters in this (transient) session.

    A parameter is retyped through the decompiler's own parameter list (committed to the function first), so the
    decompiled C then reads `pt->width` instead of `pfVar4[2]`. Failures are reported, never silently skipped.
    """
    data = load_types_overlay()
    if not data["structs"] and not data["params"]:
        return 0
    from ghidra.program.model.symbol import SourceType
    applied = 0
    tx = s.program.startTransaction("ghidra_session: types overlay")
    try:
        for name in data["structs"]:
            try:
                build_struct(s, name, data["structs"])
                applied += 1
            except Exception as exc:  # noqa: BLE001 - report and continue
                s._warn(f"types overlay: struct {name}: {exc}")
        for key, rec in data["params"].items():
            try:
                addr, index = key.split(":")
                f = s.fm.getFunctionAt(s.addr(addr)) or s.create_function_at(s.addr(addr))
                if f is None:
                    raise ValueError("no function")
                if f.getParameterCount() <= int(index):
                    from ghidra.app.decompiler import DecompInterface, DecompileOptions
                    from ghidra.program.model.pcode import HighFunctionDBUtil
                    ifc = DecompInterface(); opts = DecompileOptions(); opts.setEliminateUnreachable(False)
                    ifc.setOptions(opts); ifc.openProgram(s.program)
                    try:
                        res = ifc.decompileFunction(f, 120, s.monitor)
                        if res is not None and res.decompileCompleted():
                            # Ghidra 12.3 signature: (HighFunction, useDataTypes, ReturnCommitOption, SourceType).
                            HighFunctionDBUtil.commitParamsToDatabase(res.getHighFunction(), True,
                                                                      HighFunctionDBUtil.ReturnCommitOption.NO_COMMIT,
                                                                      SourceType.USER_DEFINED)
                    finally:
                        ifc.dispose()
                param = f.getParameter(int(index))
                if param is None:
                    raise ValueError(f"function has {f.getParameterCount()} parameter(s)")
                param.setDataType(resolve_type(s, rec["type"], data["structs"]), SourceType.USER_DEFINED)
                if rec.get("name"):
                    param.setName(rec["name"], SourceType.USER_DEFINED)
                applied += 1
            except Exception as exc:  # noqa: BLE001
                s._warn(f"types overlay: param {key} {rec.get('type')}: {exc}")
    finally:
        s.program.endTransaction(tx, True)
    return applied


@contextlib.contextmanager
def open_session(project: str | None = None, program: str | None = None,
                 root: str | None = None, install: str | None = None,
                 verbose: bool = False):
    """Open the project + program once and yield a Session.

        with open_session() as s:
            s.decompile("14004ddb0")
    """
    pyghidra = ensure_started(verbose=verbose)
    root = root or project_root()
    project = project or default_project()
    program = program or default_program()

    project_dir = os.path.abspath(
        project if os.path.isdir(project) else os.path.join(root, project))
    if not os.path.isdir(project_dir) and os.path.isfile(os.path.join(root, project + ".gpr")):
        # Loose layout: <root>\<project>.gpr + .rep (e.g. ghproj_117 created with analyzeHeadless <root> ghproj_117).
        project_dir = os.path.abspath(root)
        project_name = project
    else:
        project_name = find_project_name(project_dir)

    t0 = time.time()
    proj = open_project_locked(pyghidra, project_dir, project_name)
    try:
        try:
            with pyghidra.program_context(proj, program) as prog:
                s = Session(prog, project=os.path.basename(os.path.normpath(project_dir)),
                            project_name=project_name, project_dir=project_dir)
                s.open_seconds = time.time() - t0
                apply_names_overlay(s)
                apply_types_overlay(s)
                try:
                    yield s
                finally:
                    s.dispose()
        except FileNotFoundError as exc:
            # A project can be empty (ghproj_anim is, in some environments): say which project was
            # opened and what it actually holds, instead of only the missing program name.
            raise FileNotFoundError(
                f"{exc} - project '{project_name}' at {project_dir}; "
                f"programs: {', '.join(_program_paths(proj)) or '(none)'}"
            ) from exc
    finally:
        proj.close()


def _program_paths(project) -> list[str]:
    """Every program path inside an open Ghidra project (for the error message above)."""
    try:
        return [f.getPathname() for f in project.getRootFolder().getFiles()]
    except Exception:
        return []


def main(argv=None):
    """Tiny self-test: python ghidra_session.py <addr> [addr...]"""
    argv = list(sys.argv[1:] if argv is None else argv)
    if not argv:
        print(__doc__)
        return 0
    with open_session() as s:
        print(f"# project={s.project_name} dir={s.project_dir} open={s.open_seconds:.1f}s")
        print(f"# functions={s.fm.getFunctionCount()} symbols={s.symbols.getNumSymbols()}")
        for a in argv:
            r = s.decompile(a)
            if r["code"] is None:
                print(f"== {r['address']}  {r['error']}")
                continue
            print(f"===== FUNCTION AT {r['entry']} =====")
            print(f"name={r['name']} body={r['body']}")
            for ln in r["code"].split("\n"):
                print("| " + ln)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
