<#
.SYNOPSIS
    Single entry point for Ghidra work on an Anno executable - PyGhidra session first, headless last.

.DESCRIPTION
    `analyzeHeadless` costs 1-3 minutes per question because every call re-opens the 430 MB PE.
    This wrapper starts PyGhidra once, opens the project once and answers the query in ~8 s.
    Commands that need no JVM at all (grep, corpus --list) never start it.

    Everything runs through  tools\annore\ghidra_cli.py  +  tools\annore\ghidra_session.py.

.EXAMPLE
    .\tools\annore\ghidra.ps1 info

.EXAMPLE
    .\tools\annore\ghidra.ps1 decomp 141c42170 141c398e0

.EXAMPLE
    .\tools\annore\ghidra.ps1 xref 141c42170
    .\tools\annore\ghidra.ps1 xref DisableTMMU FSR_FP16_PATH

.EXAMPLE
    .\tools\annore\ghidra.ps1 grep "pass->vtable\[0x28\]" --context 2

.EXAMPLE
    .\tools\annore\ghidra.ps1 py-query my_scan.py 141c00000 142000000

.EXAMPLE
    .\tools\annore\ghidra.ps1 corpus range 141c00000 142000000

.EXAMPLE
    .\tools\annore\ghidra.ps1 symbolise --copy C:\...\annore\ghproj_anim_sym

.NOTES
    Projects live in %TEMP%\opencode\annore.  `ghproj` is authoritative and is never written:
    PyGhidra opens projects as *transient*, so nothing is ever saved back to .gpr/.rep.
    Environment: ANNO_PROJECT, ANNO_PROGRAM, ANNO_PROJECT_ROOT, ANNO_CORPUS,
    ANNO_GHIDRA_INSTALL_DIR / GHIDRA_INSTALL_DIR.  `--game 1800|117` selects the executable.
#>
[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [string]$Command = "help",

    # `-o file` would otherwise be ambiguous to PowerShell (-OutVariable/-OutBuffer), so it is a
    # declared parameter here and forwarded as --out.
    [Alias('Out')]
    [string]$o,

    [Parameter(ValueFromRemainingArguments = $true)]
    [string[]]$Rest = @()
)

$ErrorActionPreference = 'Stop'

# --------------------------------------------------------------------------- configuration
$Here = $PSScriptRoot
if (-not $Here) { $Here = Split-Path -Parent $MyInvocation.MyCommand.Path }
$Cli = Join-Path $Here 'ghidra_cli.py'

$RepoRoot = Split-Path -Parent (Split-Path -Parent $Here)
$DefaultInstall = Join-Path $RepoRoot 'tools\Ghidra_12.3-DEV_2026-11-24'
$DefaultProjectRoot = Join-Path $env:TEMP 'opencode\annore'

function Test-GhidraInstall([string]$Path) {
    if (-not $Path) { return $false }
    return (Test-Path (Join-Path $Path 'Ghidra')) -and (Test-Path (Join-Path $Path 'support'))
}

$Install = $env:ANNO_GHIDRA_INSTALL_DIR
if (-not (Test-GhidraInstall $Install)) { $Install = $env:GHIDRA_INSTALL_DIR }
if (-not (Test-GhidraInstall $Install)) { $Install = $DefaultInstall }
if (-not (Test-GhidraInstall $Install)) {
    # Installs are named tools\ghidra_<version>_<yyyy-mm-dd> (e.g. ghidra_12.3-DEV_2026-11-24).
    # With no explicit choice, take the newest: highest application.version, then the latest folder date.
    $Install = Get-ChildItem (Join-Path $RepoRoot 'tools') -Directory -Filter 'ghidra_*' -ErrorAction SilentlyContinue |
        Where-Object { Test-GhidraInstall $_.FullName } |
        ForEach-Object {
            $props = Join-Path $_.FullName 'Ghidra\application.properties'
            $ver = ((Get-Content $props | Select-String '^application.version=').Line -replace '^application.version=', '')
            $num = [version](($ver -replace '[^0-9.].*$', '') + '.0.0' -replace '^(\d+\.\d+\.\d+).*', '$1')
            $date = if ($_.Name -match '(\d{4}-\d{2}-\d{2})$') { $Matches[1] } else { $_.LastWriteTime.ToString('yyyy-MM-dd') }
            [pscustomobject]@{ Path = $_.FullName; Num = $num; Date = $date }
        } |
        Sort-Object Num, Date -Descending | Select-Object -First 1 -ExpandProperty Path
}
if (-not (Test-GhidraInstall $Install)) {
    Write-Error "No Ghidra install found (tried ANNO_GHIDRA_INSTALL_DIR, GHIDRA_INSTALL_DIR, $DefaultInstall)."
    exit 2
}

$ProjectRoot = if ($env:ANNO_PROJECT_ROOT) { $env:ANNO_PROJECT_ROOT } else { $DefaultProjectRoot }
# A previous run of this script exports its resolved ANNO_* values into the caller's environment.
# Those leftovers must not become "explicit" choices on the next run in the same shell.
if ($env:ANNO_FROM_WRAPPER) {
    $env:ANNO_PROJECT = $null
    $env:ANNO_PROGRAM = $null
    $env:ANNO_CORPUS = $null
    $env:ANNO_GAME = $null
}
# The game selects the executable, the default project and the corpus directory. ANNO_GAME (or
# --game) is the selector; an explicit --project/--program/--corpus-dir still wins.
$Game = if ($env:ANNO_GAME) { $env:ANNO_GAME.ToLowerInvariant() } else { '1800' }
$GameFromFlag = $false
$Project = if ($env:ANNO_PROJECT) { $env:ANNO_PROJECT } else { $null }
$Program = if ($env:ANNO_PROGRAM) { $env:ANNO_PROGRAM } else { $null }
$Corpus = if ($env:ANNO_CORPUS) { $env:ANNO_CORPUS } else { $null }
$ProjectExplicit = [bool]$Project
$ProgramExplicit = [bool]$Program
$CorpusExplicit = [bool]$Corpus

# --------------------------------------------------------------------------- global flags
# The command may come before or after the global flags: `ghidra.ps1 --project X decomp 1`
# and `ghidra.ps1 decomp 1 --project X` both work.
$Forward = New-Object System.Collections.Generic.List[string]
$All = New-Object System.Collections.Generic.List[string]
if ($Command -and $Command.Trim()) { $All.Add($Command) }
foreach ($x in $Rest) { $All.Add($x) }

$i = 0
while ($i -lt $All.Count) {
    $a = $All[$i]
    $key = ($a -split '=', 2)[0]
    switch ($key) {
        '--project' {
            if ($a -match '=') { $Project = ($a -split '=', 2)[1] }
            else { $i++; $Project = $All[$i] }
            $ProjectExplicit = $true
        }
        '--program' {
            if ($a -match '=') { $Program = ($a -split '=', 2)[1] }
            else { $i++; $Program = $All[$i] }
            $ProgramExplicit = $true
        }
        '--root' {
            if ($a -match '=') { $ProjectRoot = ($a -split '=', 2)[1] }
            else { $i++; $ProjectRoot = $All[$i] }
        }
        '--corpus-dir' {
            if ($a -match '=') { $Corpus = ($a -split '=', 2)[1] }
            else { $i++; $Corpus = $All[$i] }
            $CorpusExplicit = $true
        }
        '--install' {
            if ($a -match '=') { $Install = ($a -split '=', 2)[1] }
            else { $i++; $Install = $All[$i] }
        }
        '--game' {
            # Selects the executable, the default project and the corpus directory by game, so no
            # caller types an exe or a project name.
            $value = if ($a -match '=') { ($a -split '=', 2)[1] } else { $i++; $All[$i] }
            switch ($value.ToLowerInvariant()) {
                '1800' { $Game = '1800'; $Program = '/Anno1800.exe' }
                '117'  { $Game = '117';  $Program = '/Anno117.exe' }
                default {
                    Write-Error "--game accepts 1800 or 117, not '$value'"
                    exit 2
                }
            }
            $GameFromFlag = $true
            $ProgramExplicit = $true
        }
        default { $Forward.Add($a) }
    }
    $i++
}

# Resolve the per-game defaults after the flags: an explicit --program/--project/--corpus-dir or the
# matching ANNO_* variable wins, otherwise the game decides.
if (-not $ProgramExplicit) {
    if ($Game -eq '117') { $Program = '/Anno117.exe' } else { $Program = '/Anno1800.exe' }
}
elseif (-not $GameFromFlag -and -not $env:ANNO_GAME) {
    if ($Program -match '117') { $Game = '117' } else { $Game = '1800' }
}
if (-not $ProjectExplicit) {
    if ($Game -eq '117') { $Project = 'ghproj_117' } else { $Project = 'ghproj_anim' }
}
if (-not $CorpusExplicit) {
    if ($Game -eq '117') { $Corpus = Join-Path $ProjectRoot 'corpus-117' }
    else { $Corpus = Join-Path $ProjectRoot 'corpus' }
}

$cmd = if ($Forward.Count -gt 0) { $Forward[0].ToLowerInvariant() } else { 'help' }
if ($Forward.Count -gt 0) { $Forward.RemoveAt(0) }
if ($o) {
    $Forward.Insert(0, '--out')
    $Forward.Insert(1, $o)
}

$env:ANNO_PROJECT = $Project
$env:ANNO_PROGRAM = $Program
$env:ANNO_PROJECT_ROOT = $ProjectRoot
$env:ANNO_CORPUS = $Corpus
$env:ANNO_GAME = $Game
$env:ANNO_FROM_WRAPPER = '1'
$env:ANNO_GHIDRA_INSTALL_DIR = $Install

# --------------------------------------------------------------------------- python
#: The interpreter that runs PyGhidra. The pinned venv is Python 3.15 + pyghidra 3.3.0
#: (Ghidra 12.3-DEV's own PyGhidra, installed from its pypkg/dist); PyPI only has 3.2.0.
#: A PATH `python` is only a fallback: on this machine the PATH shim was a broken 3.14.
$DefaultPython = Join-Path $env:LOCALAPPDATA 'IslandEditor\ghidra-py315\Scripts\python.exe'

function Get-Python {
    if ($env:ANNO_GHIDRA_PYTHON -and (Test-Path $env:ANNO_GHIDRA_PYTHON)) { return $env:ANNO_GHIDRA_PYTHON }
    if (Test-Path $DefaultPython) { return $DefaultPython }
    $c = Get-Command python -ErrorAction SilentlyContinue
    if ($c) { return $c.Source }
    $c = Get-Command python3 -ErrorAction SilentlyContinue
    if ($c) { return $c.Source }
    $c = Get-Command py -ErrorAction SilentlyContinue
    if ($c) { return $c.Source }
    throw "python not found: install the pinned venv at $DefaultPython or set ANNO_GHIDRA_PYTHON"
}

$Python = Get-Python

$script:PyArgs = $null
$script:UseTool = $false
$script:ToolExit = 0

# --------------------------------------------------------------------------- AnnoTool fallback
function Invoke-AnnoTool {
    param([string[]]$Arguments)
    $headless = Join-Path $Install 'support\analyzeHeadless.bat'
    $projDir = Join-Path $ProjectRoot $Project
    $scripts = Join-Path $ProjectRoot 'scripts'
    $progName = [System.IO.Path]::GetFileName($Program)
    if (-not (Test-Path $headless)) { Write-Error "missing $headless"; $script:ToolExit = 2; return }
    if (-not (Test-Path $projDir)) { Write-Error "missing project $projDir"; $script:ToolExit = 2; return }
    if (-not (Test-Path (Join-Path $scripts 'AnnoTool.java'))) {
        Write-Error "missing AnnoTool.java in $scripts"; $script:ToolExit = 2; return
    }
    $log = Join-Path $ProjectRoot ("ghidra_ps_{0}.log" -f $PID)
    $gpr = Get-ChildItem $projDir -Filter '*.gpr' -ErrorAction SilentlyContinue | Select-Object -First 1
    $projName = if ($gpr) { $gpr.BaseName } else { $Project }
    Write-Host "# headless fallback: $projDir / $progName  (slower than the PyGhidra path)" -ForegroundColor DarkYellow
    $a = @($projDir, $projName, '-process', $progName, '-noanalysis', '-readOnly',
        '-scriptPath', $scripts, '-postScript', 'AnnoTool.java') + $Arguments + @('-log', $log)
    & $headless @a 2>&1 | ForEach-Object {
        $line = "$_"
        if ($line -match 'AnnoTool\.java>\s?(.*)$') {
            ($Matches[1] -replace '\s*\((GhidraScript|HeadlessAnalyzer)\)\s*$', '')
        }
        elseif ($line -match 'ERROR|Exception') { $line }
    }
    $script:ToolExit = $LASTEXITCODE
}

# --------------------------------------------------------------------------- dispatch
switch ($cmd) {
    'help' {
        Write-Host @"
ghidra.ps1 - Ghidra/PyGhidra entry point for Anno 1800 / Anno 117 (--game selects the exe)

  py-query <script.py> [args]   run a script inside ONE open PyGhidra session (default path)
  py-query --expr "<python>"    one-liner against the same session, e.g.
                                --expr "print(session.decompile('14004ddb0')['name'])"
  decomp <addr...>              decompile; an address inside a body decompiles its .pdata entry;
                                --create defines a function at an address with no .pdata entry (memory only)
  xref <addr|term...>           xrefs to an address, or refs to defined strings matching terms
  field-writers <G> <off,..> [--reads]  stores (and reads) of [G]+offset via the global's load sites
  vtable <addr> [max]           function pointers until 0
  funcs <addr|pattern>          function info for an address, or a name search (--regex --limit)
  grep <pattern>                grep the decompiled corpus; prints the containing header
  disasm <start> [<end>|<len>]  force-disassemble a range, <len> bytes, or (one address) its .pdata chunk
  hex <addr> [len]              hex + ASCII dump
  const <addr...>               decode a literal as float32/int32/uint32/uint16/float64
  role <addr...>                classify a function READER / WRITER / MIXED from its call tree
  callees <addr> [--depth N]    walk the call graph downward
  callers <addr> [--depth N]    walk the call graph upward
  fields <addr...>              extract *(type*)(base + 0xNN) field accesses as a table
  verify <addr...>              disassemble whole functions to check a decompiled claim
  ptrstr <addr> [count]         array of char* -> strings
  info                          project / program summary
  corpus [named|all|range <f> <t>]   dumpall wrapper (add --list to inspect existing dumps)
  namescan                      print scope-string -> function names (no writes)
  symbolise [--copy DIR]        namescan + nameapply into a writable project copy
  tool <AnnoTool args...>       headless AnnoTool.java fallback (slow, 1-3 min)
  pe [exe] [--json]             PE facts: hardening flags, load config/CFG, certificate, imports, imphash (no Ghidra)
  searchbytes "48 8B ?? 05" [--start A] [--end A] [--limit N]   byte pattern with ?? wildcards
  dossier <func> [--no-c]       recover + callers (bytes) + callees + strings/data + C, in one call
  decomptree <func> [--depth N] [--max N] [--out f.c]  the function and every callee, N levels, into one C file
  types struct|param|--list     persistent struct + parameter types, re-applied in every session
  path <from> <to> [--depth N] [--budget N]   bounded call path over recovered direct calls
  rename <addr> <name> "<evidence>" | --list | --remove <addr>   persistent names overlay (names.json)
  diff <a> <b>                  compare two functions, addresses and FUN_ names normalised
  find <term> [--regex] [--in strings,named,...]  instant search over the inventory (no Ghidra start;
                                needs `inventory` to have been run)
  whereis <name...>             data -> exe index: string, LEA sites, call after each (no Ghidra start)
  whereis --raw <text...>       any exe string containing the text (paths, log text), same sites (no Ghidra start)
  whereis --func <addr...>      every string a function loads, in order, with the next call (no Ghidra start)
  entry <addr...>               real function start from .pdata, chained chunks followed (no Ghidra start)
  inventory [dir]               map the whole exe for agents (sections, PE dirs, imports,
                                functions incl. stub flag, named, raw-scanned strings)
  recover <addr...>             disassemble by flow + rebuild a 1-byte stub body, list its references
  refs <addr...>                all references: Ghidra + rel32/RIP/imm + qword slots in every
                                section (vtables in .xtext); .pdata entries flagged, not counted
  callargs <func> [callee]      call-site arguments: P-code expressions + raw RCX/RDX/R8/R9/XMM0-3
  stores <func>                 every memory store as [base + off] <- value (P-code)
  emu <func> [REG=val] [--max N]  P-code emulation to return; prints RAX and XMM0 (float)
  fsearch <value> [tol]         aligned float32/float64 constants in initialized memory
  clone <src> <dst>             private copy of a project (skips .lock files, renames .gpr/.rep
                                to <dst>) for when another agent holds the lock; then --project <dst>

global flags: --project NAME  --program /Path  --game 1800|117  --root DIR  --corpus-dir DIR  --install DIR
current:      project=$Project  program=$Program  root=$ProjectRoot
              ghidra=$Install
"@
        exit 0
    }
    'py-query' {
        if ($Forward.Count -lt 1) { Write-Error "usage: ghidra.ps1 py-query <script.py> [args...]"; exit 2 }
        $PyArgs = @('run') + $Forward.ToArray()
    }
    'py' { $PyArgs = @('run') + $Forward.ToArray() }
    'pe' {
        # PE header facts (hardening, load config, certificate, imports, imphash); no JVM. The pinned
        # interpreter, not a PATH python: pefile is installed in the venv only.
        & $Python -I (Join-Path $PSScriptRoot 'pe_inspect.py') @($Forward.ToArray())
        exit $LASTEXITCODE
    }
    'find' {
        # Instant search over the inventory files; no JVM, no project lock.
        & $Python -I (Join-Path $PSScriptRoot 'inventory_view.py') find @($Forward.ToArray())
        exit $LASTEXITCODE
    }
    'entry' {
        # Function boundaries from the PE exception table: the real start of the function holding an
        # address (chained unwind entries followed). No JVM.
        if ($Forward.Count -lt 1) { Write-Error "usage: ghidra.ps1 entry <addr...>"; exit 2 }
        $exe = Join-Path (Join-Path $RepoRoot 'tools') ([System.IO.Path]::GetFileName($Program))
        & $Python -I (Join-Path $PSScriptRoot 'pe_unwind.py') $exe @($Forward.ToArray())
        exit $LASTEXITCODE
    }
    'whereis' {
        # Data -> exe index: where a name the game data uses is loaded in the exe, and the call after it.
        # Built by data_exe_index.py from the read-all census; no JVM.
        if ($Forward.Count -lt 1) { Write-Error "usage: ghidra.ps1 whereis <name...> | whereis --raw <text...>"; exit 2 }
        if ($Forward[0] -eq '--func') {
            # Every string a function loads, in order, with the register and the next call: for a
            # serializer, its field list and the reader per field. Scans the exe file; no JVM.
            $exe = Join-Path (Join-Path $RepoRoot 'tools') ([System.IO.Path]::GetFileName($Program))
            & $Python -I (Join-Path $PSScriptRoot 'data_exe_index.py') --func $exe @($Forward.ToArray() | Select-Object -Skip 1)
            exit $LASTEXITCODE
        }
        if ($Forward[0] -eq '--raw') {
            # Any string in the exe containing the text (engine paths, format strings, log text), with
            # the LEA sites that load it and the call after each. Scans the exe file; no JVM.
            $exe = Join-Path (Join-Path $RepoRoot 'tools') ([System.IO.Path]::GetFileName($Program))
            & $Python -I (Join-Path $PSScriptRoot 'data_exe_index.py') --find $exe @($Forward.ToArray() | Select-Object -Skip 1)
            exit $LASTEXITCODE
        }
        $index = Join-Path $RepoRoot ("docs\anno$Game\readers\data\ANNO$Game-DATA-EXE-INDEX.tsv")
        if (-not (Test-Path $index)) {
            Write-Error "no index for Anno $Game at $index; build it with tools\annore\data_exe_index.py"
            exit 2
        }
        $rc = 0
        foreach ($name in $Forward) {
            $rows = Select-String -Path $index -Pattern ('^' + [regex]::Escape($name) + "`t") -CaseSensitive
            if (-not $rows) { Write-Host "$name  not in the index (no data name, or no string in the exe)"; $rc = 1; continue }
            foreach ($r in $rows) {
                $c = $r.Line -split "`t"
                Write-Host ("{0}  [{1}]  {2} string at 0x{3}  {4} site(s), {5} with the name in RDX" -f $c[0], $c[1], $c[2], $c[3], $c[4], $c[5])
                if ($c.Count -gt 6 -and $c[6]) { foreach ($e in ($c[6] -split ' ')) { Write-Host "    $e" } }
            }
        }
        exit $rc
    }
    'decomp' { $PyArgs = @('decomp') + $Forward.ToArray() }
    'xref' { $PyArgs = @('xref') + $Forward.ToArray() }
    'field-writers' { $PyArgs = @('field-writers') + $Forward.ToArray() }
    'vtable' { $PyArgs = @('vtable') + $Forward.ToArray() }
    'funcs' { $PyArgs = @('funcs') + $Forward.ToArray() }
    'grep' { $PyArgs = @('grep') + $Forward.ToArray() }
    'disasm' { $PyArgs = @('disasm') + $Forward.ToArray() }
    'hex' { $PyArgs = @('hex') + $Forward.ToArray() }
    'const' { $PyArgs = @('const') + $Forward.ToArray() }
    'role' { $PyArgs = @('role') + $Forward.ToArray() }
    'callees' { $PyArgs = @('callees') + $Forward.ToArray() }
    'callers' { $PyArgs = @('callers') + $Forward.ToArray() }
    'fields' { $PyArgs = @('fields') + $Forward.ToArray() }
    'verify' { $PyArgs = @('verify') + $Forward.ToArray() }
    'ptrstr' { $PyArgs = @('ptrstr') + $Forward.ToArray() }
    'info' { $PyArgs = @('info') + $Forward.ToArray() }
    'corpus' { $PyArgs = @('corpus') + $Forward.ToArray() }
    'namescan' { $PyArgs = @('namescan') + $Forward.ToArray() }
    { $_ -in 'symbolise', 'symbolize' } { $PyArgs = @('symbolise') + $Forward.ToArray() }
    'dumpall' { $PyArgs = @('dumpall') + $Forward.ToArray() }
    { $_ -in 'searchbytes', 'dossier', 'path', 'rename', 'diff', 'inventory', 'recover', 'refs', 'callargs', 'stores', 'emu', 'fsearch', 'types', 'decomptree' } { $PyArgs = @($cmd) + $Forward.ToArray() }
    'tool' {
        if ($Forward.Count -lt 1) { Write-Error "usage: ghidra.ps1 tool <AnnoTool args...>"; exit 2 }
        $UseTool = $true
    }
    'clone' {
        # A Ghidra project is <root>\<name>\<name>.gpr + <name>.rep. A plain folder copy keeps the
        # source name inside and the copied .lock files, so it neither opens under the new name nor
        # unlocks. This copies without locks and renames the pair. No JVM is started.
        if ($Forward.Count -lt 2) { Write-Error "usage: ghidra.ps1 clone <src project> <dst project>"; exit 2 }
        $src = $Forward[0]; $dst = $Forward[1]
        $srcDir = Join-Path $ProjectRoot $src; $dstDir = Join-Path $ProjectRoot $dst
        if (-not (Test-Path (Join-Path $srcDir "$src.gpr"))) { Write-Error "no project $src in $ProjectRoot"; exit 2 }
        if (Test-Path $dstDir) { Write-Error "$dstDir already exists; pick another name or delete it"; exit 2 }
        robocopy $srcDir $dstDir /E /XF *.lock *.lock~ /NFL /NDL /NJH /NJS /NP | Out-Null
        if ($LASTEXITCODE -ge 8) { Write-Error "robocopy failed ($LASTEXITCODE)"; exit 1 }
        Get-ChildItem $dstDir -Recurse -File -Filter '*.lock*' | Remove-Item -Force -ErrorAction SilentlyContinue
        Rename-Item (Join-Path $dstDir "$src.gpr") "$dst.gpr"
        Rename-Item (Join-Path $dstDir "$src.rep") "$dst.rep"
        Write-Host "cloned $src -> $dst in $ProjectRoot; use: ghidra.ps1 --project $dst <command>"
        exit 0
    }
    default {
        Write-Host "unknown command: $Command" -ForegroundColor Red
        Write-Host "run: ghidra.ps1 help" -ForegroundColor Yellow
        Write-Host "(AnnoTool subcommands need the slow path: ghidra.ps1 tool $Command ...)" -ForegroundColor DarkGray
        exit 2
    }
}

# Run once, outside the switch, so the child process' stdout stays on the pipeline.
if ($UseTool) {
    Invoke-AnnoTool $Forward.ToArray()
    exit $script:ToolExit
}
if ($null -ne $PyArgs) {
    & $Python $Cli @PyArgs
    exit $LASTEXITCODE
}
exit 0
