# Frame hash for screenshot comparison.
#
# Prints one 12-hex figure per image so two renders can be compared without keeping the PNGs.
# The recipe is fixed: MD5 over the decoded RGB bytes (3 per pixel, top-down, no row padding,
# PNG metadata and alpha excluded), first 12 hex digits, uppercase. Hashing the file instead
# would change when the PNG encoder changes; hashing pixels is what a frame diff means.
#
#   pwsh tools\framehash.ps1 shot.png [shot2.png ...]
param(
	[Parameter(Mandatory = $true, ValueFromRemainingArguments = $true)][string[]]$Path
)
Add-Type -AssemblyName System.Drawing
foreach ($p in $Path) {
	if (-not (Test-Path $p)) { Write-Output "$p : MISSING"; continue }
	$bmp = [System.Drawing.Bitmap]::FromFile((Resolve-Path $p))
	$w = $bmp.Width
	$h = $bmp.Height
	$rect = New-Object System.Drawing.Rectangle 0, 0, $w, $h
	$data = $bmp.LockBits($rect, [System.Drawing.Imaging.ImageLockMode]::ReadOnly, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
	$stride = $data.Stride
	$buf = New-Object byte[] ($stride * $h)
	[System.Runtime.InteropServices.Marshal]::Copy($data.Scan0, $buf, 0, $buf.Length)
	$bmp.UnlockBits($data)
	$bmp.Dispose()
	$rgb = New-Object byte[] ($w * $h * 3)
	$k = 0
	for ($y = 0; $y -lt $h; $y++) {
		$row = $y * $stride
		for ($x = 0; $x -lt $w; $x++) {
			$at = $row + $x * 4
			$rgb[$k] = $buf[$at + 2]
			$rgb[$k + 1] = $buf[$at + 1]
			$rgb[$k + 2] = $buf[$at]
			$k = $k + 3
		}
	}
	$md5 = [System.Security.Cryptography.MD5]::Create()
	$hash = ([BitConverter]::ToString($md5.ComputeHash($rgb)) -replace '-', '').Substring(0, 12)
	Write-Output ("{0}  {1}" -f $hash, $p)
}
