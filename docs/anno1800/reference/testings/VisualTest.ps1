# Visual test: render islands from the sequence reader and record what the viewer itself measured.
#
#   pwsh -File "docs\anno1800\reference\testings\VisualTest.ps1"
#   pwsh -File "docs\anno1800\reference\testings\VisualTest.ps1" -Software
#   pwsh -File "docs\anno1800\reference\testings\VisualTest.ps1" -Reference "docs\anno1800\reference\testings\reference"
#
# WHAT THIS SCRIPT DOES NOT DO
#   It does not decode the PNG. The viewer writes the image through PngWriter (8-bit RGBA, one IDAT,
#   filter 0 per row) and links StbImageSharp, so the viewer owns the image path. A second decoder
#   living in the harness would be a decoder whose disagreements with the renderer are invisible —
#   AGENTS.md records "a hand-written PNG decoder when the engine links stb_image" as a known failure,
#   and this file used to contain one (all five filters, including Paeth).
#
# WHAT IT MEASURES INSTEAD
#   The viewer prints its own metric from the pixels it read back:
#     DX12     1280x720  non-background 918,264/921,600 (99.6%)  41 ms
#     SOFTWARE 1280x720  non-background ...
#   That line is parsed and recorded as a measurement. It is NOT a pass criterion: its "background"
#   is the renderer's clear colour (Dx12Viewer.cs:1985-1992 compares against 140,173,209), so a wrong
#   clear colour would make everything "non-background" and still look healthy. The former thresholds
#   (>20,480 bytes, >1% non-background, +/-8 per channel) were invented numbers with no source and
#   are gone.
#
# WHAT PASSES
#   - the viewer exits 0;
#   - the PNG exists and is non-empty;
#   - the viewer reported a rendered size equal to the requested size;
#   - with -Reference: the PNG is byte-identical (SHA-256) to <Reference>\<island>.png.
#   Without -Reference there is no image criterion at all and the run reports
#   "RenderOmission: no reference image" instead of a PASS on the picture.

[CmdletBinding()]
param(
    [string]$GameFolder = "",
    [string]$Viewer = "",
    [string]$OutputDir = "",
    [string]$ReportPath = "",
    # Test fixture, not game data: three islands chosen to exercise three regions. -Islands overrides.
    # An island this install does not ship is reported SKIPPED, not FAIL.
    [string[]]$Islands = @("moderate_3rdparty06_01", "colony01_l_05", "colony03_a01_01"),
    [string]$Reference = "",
    [int]$Width = 1280,
    [int]$Height = 720,
    [switch]$Software,
    [switch]$NoBuild
)

$ErrorActionPreference = "Stop"
$repo = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot "..\..\..\.."))
$reportPath = if ($ReportPath) { [System.IO.Path]::GetFullPath($ReportPath) } else { Join-Path $PSScriptRoot "VISUAL-TEST.md" }
if (-not $OutputDir) { $OutputDir = Join-Path $PSScriptRoot "visual" }
$OutputDir = [System.IO.Path]::GetFullPath($OutputDir)

# The install location is machine state, so it is resolved, never typed in: ANNO_GAME_DIR, then
# ANNO1800_DIR, then the two standard Steam roots for either game. The old default was one
# machine's absolute Steam path.
if (-not $GameFolder) {
    $candidates = @()
    if ($env:ANNO_GAME_DIR) { $candidates += $env:ANNO_GAME_DIR }
    if ($env:ANNO1800_DIR) { $candidates += $env:ANNO1800_DIR }
    foreach ($base in @($env:ProgramFiles, ${env:ProgramFiles(x86)})) {
        if ($base) {
            $candidates += (Join-Path $base "Steam\steamapps\common\Anno 1800")
            $candidates += (Join-Path $base "Steam\steamapps\common\Anno 117 - Pax Romana")
        }
    }
    foreach ($candidate in $candidates) {
        if ((Test-Path (Join-Path $candidate "maindata\file.db")) -or
            (Test-Path (Join-Path $candidate "maindata\file_h.db"))) { $GameFolder = $candidate; break }
    }
    if (-not $GameFolder) {
        throw ("cannot find an Anno install: no 'maindata\file.db' or 'maindata\file_h.db' under any of " +
            ($candidates -join ", ") + " - set ANNO_GAME_DIR or pass -GameFolder")
    }
}
if (-not (Test-Path (Join-Path $GameFolder "maindata\file.db")) -and
    -not (Test-Path (Join-Path $GameFolder "maindata\file_h.db"))) {
    throw "no maindata\file.db or maindata\file_h.db under '$GameFolder'"
}

if (-not $Viewer) {
    $Viewer = Join-Path $repo "src\IslandEditor.Viewer\bin\x64\Debug\net10.0\IslandViewer.exe"
}

if (-not (Test-Path $Viewer)) {
    if ($NoBuild) {
        throw "viewer not found: $Viewer"
    }
    Write-Host "building viewer..."
    $project = Join-Path $repo "src\IslandEditor.Viewer\IslandEditor.Viewer.csproj"
    & dotnet build $project -c Debug -p:Platform=x64 --nologo -v:q
    if ($LASTEXITCODE -ne 0) { throw "viewer build failed" }
}
if (-not (Test-Path $Viewer)) { throw "viewer not found after build: $Viewer" }

New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null

# Reads the renderer's own line. DX12 reports non-clear and the software rasterizer reports
# non-background. The counts use the current culture's group separator, so they are
# kept as text and only the size is parsed as a number.
$metricPattern = [regex]::new(
    '(?<renderer>DX12|SOFTWARE)\s+(?<w>\d+)x(?<h>\d+)\s+non-(?:background|clear)\s+(?<counts>[^()]+)\((?<pct>[^)]+)\)')

$results = @()
foreach ($island in $Islands) {
    Write-Host "rendering $island..."
    $png = Join-Path $OutputDir "$island.png"
    if (Test-Path $png) { Remove-Item $png -Force }
    $log = "$png.log"
    if (Test-Path $log) { Remove-Item $log -Force }

    $arguments = @($GameFolder, $island, "--screenshot", $png, "--size", "$($Width)x$($Height)")
    if ($Software) { $arguments += "--software" }
    $rawOutput = & $Viewer @arguments 2>&1 | Out-String
    $exit = $LASTEXITCODE
    # The FileDB library prints its own timing lines; keep only the viewer's own output.
    $output = (($rawOutput -split "`r?`n") | Where-Object { $_ -notmatch '^BBDocument loaded' -and $_ -notmatch '^BB Document written' }) -join [Environment]::NewLine

    $skipped = $output -match "NOT FOUND\s+island\s+'$([regex]::Escape($island))'"
    $metric = $metricPattern.Match($output)
    $renderer = if ($metric.Success) { $metric.Groups['renderer'].Value } else { "unknown" }
    $measuredWidth = if ($metric.Success) { [int]$metric.Groups['w'].Value } else { 0 }
    $measuredHeight = if ($metric.Success) { [int]$metric.Groups['h'].Value } else { 0 }
    $counts = if ($metric.Success) { $metric.Groups['counts'].Value.Trim() } else { "" }
    $fraction = if ($metric.Success) { $metric.Groups['pct'].Value.Trim() } else { "" }

    $hresult = ""
    if ($output -match "DX12 UNAVAILABLE\s+hresult=(0x[0-9A-Fa-f]+)") { $hresult = $Matches[1] }
    elseif ($output -match "hresult=(0x[0-9A-Fa-f]+)") { $hresult = $Matches[1] }

    $exists = Test-Path $png
    $bytes = if ($exists) { (Get-Item $png).Length } else { 0 }
    $sizeMatches = $metric.Success -and $measuredWidth -eq $Width -and $measuredHeight -eq $Height

    # Reference comparison: byte-identical, because PngWriter is deterministic (one IDAT, filter 0)
    # and the renderer is deterministic. A per-pixel tolerance would need a decoder, and this script
    # deliberately has none.
    $referencePath = ""
    $referenceState = "no reference image"
    $referenceHash = ""
    $imageHash = ""
    if ($Reference) {
        $candidate = Join-Path $Reference "$island.png"
        if (Test-Path $candidate) {
            $referencePath = $candidate
            $imageHash = if ($exists) { (Get-FileHash -Path $png -Algorithm SHA256).Hash } else { "" }
            $referenceHash = (Get-FileHash -Path $candidate -Algorithm SHA256).Hash
            $referenceState = if ($imageHash -eq $referenceHash) { "identical" } else { "differs" }
        }
        else {
            $referenceState = "reference missing"
        }
    }

    $pass = -not $skipped -and $exit -eq 0 -and $exists -and $bytes -gt 0 -and $sizeMatches
    if ($Reference) { $pass = $pass -and $referenceState -eq "identical" }

    $relativePng = [System.IO.Path]::GetRelativePath($repo, $png).Replace('\', '/')
    $results += [pscustomobject]@{
        Island = $island
        Png = $png
        RelativePng = $relativePng
        Bytes = $bytes
        Counts = $counts
        Fraction = $fraction
        Renderer = $renderer
        SizeMatches = $sizeMatches
        HResult = $hresult
        Exit = $exit
        Skipped = $skipped
        ReferencePath = $referencePath
        ReferenceState = $referenceState
        ImageHash = $imageHash
        ReferenceHash = $referenceHash
        Pass = $pass
        Output = $output.Trim()
    }
    $state = if ($skipped) { "SKIPPED (not in this index)" }
             elseif (-not $pass) { "FAIL" }
             elseif (-not $Reference) { "RENDERED (UNVERIFIED)" }
             else { "PASS (REFERENCE MATCH)" }
    Write-Host ("  {0}: exit {1}, {2:N0} B, non-background {3} ({4}), {5}" -f $island, $exit, $bytes, $counts, $fraction, $state)
}

$outputFailures = @($results | Where-Object {
    -not $_.Skipped -and ($_.Exit -ne 0 -or $_.Bytes -le 0 -or -not $_.SizeMatches)
})
$referenceFailures = @($results | Where-Object { -not $_.Skipped -and $_.ReferenceState -ne "identical" })
$allOutputValid = $outputFailures.Count -eq 0
$allReferenceMatches = $referenceFailures.Count -eq 0
$runFailed = -not $allOutputValid -or ($Reference -and -not $allReferenceMatches)
$runResult = if ($runFailed) { "FAIL" }
             elseif (-not $Reference) { "OUTPUT ONLY (UNVERIFIED)" }
             else { "PASS (REFERENCE MATCH)" }
$renderers = ($results | ForEach-Object { $_.Renderer } | Sort-Object -Unique) -join ", "
$lines = @()
$lines += "# Visual test - island viewer"
$lines += ""
$lines += "- date: $([datetime]::UtcNow.ToString("yyyy-MM-dd HH:mm:ss")) UTC"
$lines += "- game: ``$GameFolder``"
$lines += "- viewer: ``$Viewer``"
$lines += "- renderer: $renderers"
$lines += "- size: $($Width)x$($Height)"
$lines += "- result: $runResult"
$lines += ""
$lines += "The PNG is written by the viewer's own ``PngWriter`` and the ``non-clear/non-background`` column is the"
$lines += "viewer's own measurement of the pixels it read back — this harness does not decode the image."
$lines += "It is a measurement, not a pass criterion: ``clear/background`` there means the renderer's clear"
$lines += "colour, so a wrong clear colour would report almost everything as non-background."
$lines += ""
$lines += "Output checks: viewer exit 0, a non-empty PNG, and the requested size. These do not verify"
$lines += "visual correctness. Only with ``-Reference`` and a byte-identical SHA-256 does a render"
$lines += "receive ``PASS (REFERENCE MATCH)``; without a reference the result is UNVERIFIED."
$lines += ""
$lines += "Island fixture: the default ``-Islands`` list is a test fixture (three regions), not game"
$lines += "data. An island this install does not ship is reported SKIPPED."
$lines += ""
$lines += "Each island is loaded from ``maindata\file.db`` (Anno 117: ``file_h.db``). Its ``rd3d.data`` gives the terrain grid,"
$lines += "the LOD page spans and the ``HasMeshArray`` bits. The terrain uses the finest populated"
$lines += "level as the node grid and fills a node from a coarser level where the finer levels left"
$lines += "it empty, so the page-shaped holes are covered instead of showing the stair-step boundary."
$lines += "The tint atlas is composited from ``tintmaps/<level>/<x>x<y>.dds`` (DDS BC1/BC3/BC4/BC5)"
$lines += "and multiplied into the albedo; a missing page stays white and is reported. The base"
$lines += "albedo is a generic height ramp because the baked diffuse pages are not shipped, so the"
$lines += "visible hue comes from the shipped tint page, not from an island-specific literal. The"
$lines += "sea-level quad takes its colour from the island's ambient document"
$lines += "(``<Water><WaterColorDeep>``), never from a literal. The shader is compiled at run time"
$lines += "with DXC; the fallback rasterizer uses the same mesh, tint, water and camera."
$lines += ""
$lines += "| island | PNG | bytes | non-clear/non-background (viewer's own metric) | size | renderer | reference | result |"
$lines += "|---|---|---:|---:|:---:|---|---|---|"
foreach ($result in $results) {
    $state = if ($result.Skipped) { "SKIPPED" }
             elseif (-not $result.Pass) { "FAIL" }
             elseif (-not $Reference) { "RENDERED (UNVERIFIED)" }
             else { "PASS (REFERENCE MATCH)" }
    $ref = if ($result.ReferencePath) { "$($result.ReferenceState)" } else { "—" }
    $lines += "| $($result.Island) | ``$($result.RelativePng)`` | $("{0:N0}" -f $result.Bytes) | $($result.Counts) ($($result.Fraction)) | $(if ($result.SizeMatches) { "ok" } else { "mismatch" }) | $($result.Renderer) | $ref | $state |"
}
$lines += ""

# Everything this run did not check is printed, so a PASS cannot be read as more than it is.
$lines += "## RenderOmission"
$lines += ""
if (-not $Reference) {
    $lines += "- ``RenderOmission: no reference image`` — no image criterion was applied. The picture was"
    $lines += "  not compared to anything; only the exit code, the file and the reported size were checked."
}
else {
    $missing = $results | Where-Object { $_.ReferenceState -ne "identical" }
    if ($missing) {
        $lines += "- ``RenderOmission: reference`` — $($missing.Count) island(s) were not compared to a"
        $lines += "  reference: $((($missing | ForEach-Object { "$($_.Island) ($($_.ReferenceState))" }) -join ', '))"
    }
    $lines += "- ``RenderOmission: pixel tolerance`` — the comparison is byte-identical, so any difference"
    $lines += "  in driver, GPU or AA makes it fail even when the picture is correct. A per-pixel bound"
    $lines += "  would need a decoder in the harness, which this script deliberately does not have."
}
$lines += "- ``RenderOmission: colour correctness`` — nothing here says the colours are right. The"
$lines += "  viewer prints its own clear-colour/atmosphere/water omissions at run time; they are"
$lines += "  reproduced under ``## Viewer output`` below."
$lines += ""

if ($results | Where-Object { $_.HResult }) {
    $lines += "## DX12 fallback"
    $lines += ""
    foreach ($result in $results | Where-Object { $_.HResult }) {
        $lines += "- $($result.Island): ``DX12 UNAVAILABLE hresult=$($result.HResult)``; rendered with the software rasterizer."
    }
    $lines += ""
}
if ($results | Where-Object { $_.ReferenceState -eq "differs" }) {
    $lines += "## Reference mismatches"
    $lines += ""
    foreach ($result in $results | Where-Object { $_.ReferenceState -eq "differs" }) {
        $lines += "- $($result.Island): rendered ``$($result.ImageHash)`` vs reference ``$($result.ReferenceHash)``"
    }
    $lines += ""
}
if ($results | Where-Object { -not $_.Skipped -and -not $_.Pass }) {
    $lines += "## Failures"
    $lines += ""
    foreach ($result in $results | Where-Object { -not $_.Skipped -and -not $_.Pass }) {
        $reason = if ($result.Exit -ne 0) { "viewer exit $($result.Exit)" }
                  elseif ($result.Bytes -eq 0) { "no PNG written" }
                  elseif (-not $result.SizeMatches) { "reported size differs from $($Width)x$($Height)" }
                  else { "reference $($result.ReferenceState)" }
        $lines += "- $($result.Island): $reason"
    }
    $lines += ""
}
$lines += "## Viewer output"
$lines += ""
foreach ($result in $results) {
    $lines += "### $($result.Island)"
    $lines += ""
    $lines += "``````"
    $lines += $result.Output
    $lines += "``````"
    $lines += ""
}
Set-Content -Path $reportPath -Value ($lines -join [Environment]::NewLine) -Encoding UTF8

Write-Host ""
Write-Host "report: $reportPath"
Write-Host "result: $runResult"
if ($runFailed) { exit 1 }
