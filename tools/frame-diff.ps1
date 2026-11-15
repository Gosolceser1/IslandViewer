# Compares two PNGs pixel by pixel and reports where they differ, so a frame diff is evidence and
# not an impression. Viewer diagnostic helper only, no game data.
#
#   pwsh tools\frame-diff.ps1 -A before.png -B after.png [-Threshold 1]
param(
	[Parameter(Mandatory = $true)][string]$PathA,
	[Parameter(Mandatory = $true)][string]$PathB,
	[int]$Threshold = 1
)
Add-Type -AssemblyName System.Drawing
function Pixels([string]$path) {
	$bmp = [System.Drawing.Bitmap]::FromFile((Resolve-Path $path))
	$rect = New-Object System.Drawing.Rectangle 0, 0, $bmp.Width, $bmp.Height
	$data = $bmp.LockBits($rect, [System.Drawing.Imaging.ImageLockMode]::ReadOnly, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
	$stride = $data.Stride
	$buf = New-Object byte[] ($stride * $bmp.Height)
	[System.Runtime.InteropServices.Marshal]::Copy($data.Scan0, $buf, 0, $buf.Length)
	$bmp.UnlockBits($data)
	$result = @{ W = $bmp.Width; H = $bmp.Height; Stride = $stride; Buf = $buf }
	$bmp.Dispose()
	return $result
}
$pa = Pixels $PathA
$pb = Pixels $PathB
if ($pa.W -ne $pb.W -or $pa.H -ne $pb.H) { Write-Output "size mismatch $($pa.W)x$($pa.H) vs $($pb.W)x$($pb.H)"; exit 1 }
$differing = 0
$sumAbs = 0L
$maxAbs = 0
$minX = $pa.W; $minY = $pa.H; $maxX = -1; $maxY = -1
for ($y = 0; $y -lt $pa.H; $y++) {
	$rowA = $y * $pa.Stride
	$rowB = $y * $pb.Stride
	for ($x = 0; $x -lt $pa.W; $x++) {
		$atA = $rowA + $x * 4
		$atB = $rowB + $x * 4
		$d = [Math]::Abs($pa.Buf[$atA] - $pb.Buf[$atB]) + [Math]::Abs($pa.Buf[$atA + 1] - $pb.Buf[$atB + 1]) + [Math]::Abs($pa.Buf[$atA + 2] - $pb.Buf[$atB + 2])
		if ($d -gt (3 * $Threshold)) {
			$differing++
			$sumAbs += $d
			if ($d -gt $maxAbs) { $maxAbs = $d }
			if ($x -lt $minX) { $minX = $x }
			if ($x -gt $maxX) { $maxX = $x }
			if ($y -lt $minY) { $minY = $y }
			if ($y -gt $maxY) { $maxY = $y }
		}
	}
}
$n = $pa.W * $pa.H
Write-Output ("{0} vs {1}" -f (Split-Path $PathA -Leaf), (Split-Path $PathB -Leaf))
Write-Output ("  differing (sum |dRGB| > {0}): {1} of {2} px ({3:0.000} %)   mean |dRGB| over them {4:0.00}   max sum |dRGB| {5}" -f (3 * $Threshold), $differing, $n, (100.0 * $differing / $n), $(if ($differing -gt 0) { $sumAbs / $differing } else { 0 }), $maxAbs)
if ($differing -gt 0) { Write-Output ("  bounding box x {0}..{1}  y {2}..{3}" -f $minX, $maxX, $minY, $maxY) }

