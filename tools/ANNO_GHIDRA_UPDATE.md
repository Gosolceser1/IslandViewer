# Ghidra update — official master build, installed 2026-11-24

What this machine runs now, how it was built, and the exact steps to rebuild it. This replaces the
retired `tools\ghidra_12.2_PUBLIC` release install with the current official source tree, which
carries the merged PR fixes that the 12.2 release does not.

## Installed

| item | value |
|---|---|
| path | `tools\Ghidra_12.3-DEV_2026-11-24` |
| `application.version` | `12.3` |
| `application.release.name` | `DEV` |
| `application.build.date` | `2026-Nov-24 20:55 CST` (`application.build.date.short=20261124`) |
| native decompiler | `Ghidra\Features\Decompiler\os\win_x86_64\decompile.exe`, 2,852,864 B, built in the same run |
| source | `https://github.com/NationalSecurityAgency/ghidra` branch `master`, snapshot downloaded 2026-11-24 20:38 CST (zip, no `.git`), master HEAD at download `5e553af53de93171516baad443cee0e5a8900268` |
| distribution zip | `build\dist\ghidra_12.3_DEV_20261124.zip`, 566,508,440 B — built, installed, then the source/build tree was removed (rebuild with the commands below) |

`ANNO_GHIDRA_INSTALL_DIR` and `GHIDRA_INSTALL_DIR` (User environment) point at the new path, and so
do the two code defaults:

- `tools\annore\ghidra.ps1` — `$DefaultInstall = <repo>\tools\Ghidra_12.3-DEV_2026-11-24` (the
  wrapper also falls back to the newest `tools\ghidra_*` install when neither env var is valid).
- `tools\annore\ghidra_session.py` — `DEFAULT_INSTALL_DIR` derived from `__file__`, same folder.
- `tools\docs_refs.py` — the install and the retired folder are in `SKIP_DIRS`, so doc scans do not
  walk the vendored tree.

The old install was deleted on 2026-11-24 (the user's rule: one install, nothing stale). `tools\`
holds exactly one Ghidra install — the 12.3-DEV build — and there is one PyGhidra interpreter, the
Python 3.15 venv above.

## Prerequisites present on this machine

- JDK 25 (`C:\Program Files\Eclipse Adoptium\jdk-25.0.5.8-hotspot`; `JAVA_HOME` set to it for the
  build). `application.java.min=25` — JDK 21 is no longer enough for master.
- Gradle 9.9.1, downloaded by the repo wrapper (`Ghidra\RuntimeScripts\support\gradle`).
- Visual Studio Build Tools 2022 with `cl.exe` 14.44 — needed for `decompile.exe`; without it the
  distribution would have no native decompiler.
- Python: the wrapper runs on a pinned **Python 3.15.2** venv at
  `%LOCALAPPDATA%\IslandEditor\ghidra-py315`, with **PyGhidra 3.3.0** (the version that ships inside
  Ghidra 12.3-DEV, not PyPI's 3.2.0). See the next section for how it was installed and why.
  `Ghidra/application.properties` lists Python 3.15 first in `application.python.supported`, and
  PyGhidra's only version gate is `MINIMUM_GHIDRA_VERSION = "12.0"` (`pyghidra\version.py`), so the
  pair is supported. The older Python 3.12 + PyGhidra 3.2.0 and Python 3.14.7 + PyGhidra 3.3.0
  installs both still work; they are just not what the wrapper picks.

## Python 3.15 + PyGhidra 3.3.0 (the interpreter the wrapper uses)

PyPI's newest `pyghidra` is **3.2.0**; Ghidra's own source tree is at **3.3.0** (change history:
debugger `KeyError` fix, `JAVA_HOME_OVERRIDE` comment handling, resource cleanup, exception
handling). The matching install is therefore offline, from the Ghidra installation itself, exactly as
PyGhidra's README prescribes
(`Ghidra/Features/PyGhidra/src/main/py/README.md`, step 2 "Offline"):

```powershell
$py315 = 'C:\Users\vadim\AppData\Local\Python\pythoncore-3.15-64\python.exe'   # Python 3.15.2
$venv  = "$env:LOCALAPPDATA\IslandEditor\ghidra-py315"
& $py315 -m venv $venv
& "$venv\Scripts\python.exe" -m pip install --no-index `
    -f 'tools\Ghidra_12.3-DEV_2026-11-24\Ghidra\Features\PyGhidra\pypkg\dist' pyghidra
```

Result: `pyghidra 3.3.0`, `Jpype1 1.5.2`, `packaging 25.0`, `typing_extensions 4.16.0`. The
distribution ships JPype wheels only up to `cp313`, so pip built `jpype1-1.5.2-cp315-cp315-win_amd64`
from the sdist with the installed MSVC BuildTools — that is expected, not a fallback gone wrong.

`tools\annore\ghidra.ps1` `Get-Python` now resolves in this order: `$env:ANNO_GHIDRA_PYTHON`, then
the pinned venv, then `python`/`python3`/`py` on PATH. That also removes the old dependency on a PATH
`python` shim, which on this machine pointed at a broken 3.14.

## Build problems this snapshot needs solved (all were needed, in this order)

1. **`ghidra.repos.config`** — `build.gradle:103` throws "Unable to find the local maven repo" when
   neither `dependencies/flatRepo` nor `ghidra.repos.config` exists. Created an empty file with a
   comment. It lists *sibling* Ghidra repositories; blank/`#` lines are skipped.
2. **`dependencies/flatRepo` directory** — the `allprojects { repositories { ... } }` block is inside
   `if (flatRepo.isDirectory())`, so with no `flatRepo` there are no repositories at all and every
   Maven dependency fails ("no repositories are defined"). Created the (initially empty) directory.
3. **`dependencies/Debugger-agent-dbgeng/dbgmodel.tlb`** — `Ghidra\Debug\Debugger-agent-dbgeng\build.gradle:37`
   asserts a prebuilt TLB. Copied `dbgmodel.tlb` (62,336 B) from the 12.2 distribution's
   `Ghidra\Debug\Debugger-agent-dbgeng\pypkg\src\ghidradbg\dbgmodel\tlb\`.
4. **`dependencies/flatRepo/java-sarif-2.1-modified.jar`** and
   **`dependencies/flatRepo/AXMLPrinter2.jar`** — Ghidra's patched SARIF SDK and the Android binary-XML
   printer are not on Maven Central and are resolved from `flatRepo` by name. Copied both from the
   12.2 distribution (`Ghidra\Features\Sarif\lib\`, `Ghidra\Features\FileFormats\lib\`).
5. **Fetch the remaining third-party files** — a source snapshot ships none of them:
   `gradlew.bat -I gradle\support\fetchDependencies.gradle init` (Z3, PyGhidra wheels, Eclipse CDT,
   etc.; `dependencies\downloads` went from empty to 65 files, `flatRepo` to 3). The `init` task
   itself exits 1 afterwards while evaluating `distribution.gradle` (`Project with path ':Doclets'
   could not be found`) — that is a Gradle-`init` ordering artifact; the download step has already
   completed and the later `buildGhidra` run is unaffected.

## Build and install

```powershell
$root="$env:TEMP\ghidra-src\src\ghidra-master"   # master zip extracted here (tree removed after install)
$env:JAVA_HOME='C:\Program Files\Eclipse Adoptium\jdk-25.0.5.8-hotspot'
$env:PATH="$env:JAVA_HOME\bin;$env:PATH"
Set-Location $root
.\gradlew.bat -I gradle\support\fetchDependencies.gradle init   # once, for the dependencies
.\gradlew.bat buildGhidra --console=plain                       # BUILD SUCCESSFUL in 9m 55s, 849 tasks

# install: unpack build\dist\ghidra_12.3_DEV_20261124.zip and move its root folder
tar.exe -xf build\dist\ghidra_12.3_DEV_20261124.zip -C $env:TEMP\ghidra-dist
Move-Item "$env:TEMP\ghidra-dist\ghidra_12.3_DEV" '<repo>\tools\Ghidra_12.3-DEV_2026-11-24'
```

## Verified after install

```
ghidra.ps1 py-query --expr "import sys,pyghidra;print(sys.executable,pyghidra.__version__)"
                         -> ...\ghidra-py315\Scripts\python.exe 3.3.0
ghidra.ps1 info          -> project ghproj_anim, program Anno1800.exe, open=4.2s, verdict OK
ghidra.ps1 decomp 144103a60 --create
                         -> decompiled the Phoenix widget constructor (same C as 12.2 for this function)
```

`info` reports `instructions 0` for this project, which is expected: the projects are imported without
full analysis (see `docs\anno1800\water\ANNO1800-WATER.md` §6), and decompile-on-demand works.

Independent check (user session, same evening): with `pyghidra` 3.3.0 in a temporary Python 3.14.7
venv (since removed), a fresh project copy decompiled `FUN_141ec11f0` exactly as 12.2 had, and the
tool reported no rejection of the 12.3-DEV install. The decompiler binary in this distribution is the
one built at 21:04 during this run (2,852,864 B), not a copy from 12.2.

## No upstream writes

The source is a zip download in `%TEMP%`; there is no `.git`, no remote and no credential in the tree.
Nothing was committed, pushed or opened as a pull request against
`NationalSecurityAgency/ghidra`. Updating again means repeating the commands above on a fresh
snapshot.

## Rollback

No previous install is kept — that is deliberate (one install, one interpreter). To go back, install
the official 12.2 release zip from upstream into `tools\` and point `ANNO_GHIDRA_INSTALL_DIR` at it
(or pass `--install`); the projects are `application.layout.version=3` in both, so no project
conversion is involved. Rebuilding 12.3-DEV from source is the commands above.
