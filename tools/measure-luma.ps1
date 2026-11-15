param([Parameter(Mandatory=$true)][string[]]$Path)
Add-Type -AssemblyName System.Drawing
foreach ($p in $Path) {
  if (-not (Test-Path $p)) { Write-Output "$p : MISSING"; continue }
  $bmp = [System.Drawing.Bitmap]::FromFile((Resolve-Path $p))
  $sum = 0.0; $clipped = 0L; $n = 0L
  # sample every 2nd pixel in both axes (fast, 3840x2160 -> 1920x1080)
  for ($y = 0; $y -lt $bmp.Height; $y += 2) {
    for ($x = 0; $x -lt $bmp.Width; $x += 2) {
      $c = $bmp.GetPixel($x, $y)
      $l = 0.299 * $c.R + 0.587 * $c.G + 0.114 * $c.B
      $sum += $l
      if ($c.R -ge 254 -and $c.G -ge 254 -and $c.B -ge 254) { $clipped++ }
      $n++
    }
  }
  $bmp.Dispose()
  $mean = $sum / $n
  $frac = 100.0 * $clipped / $n
  Write-Output ("{0}`n  mean luma {1:0.00} / 255  ({2:0.0000} normalised)  clipped(all>=254) {3:0.0000} %  samples {4}" -f $p, $mean, ($mean/255.0), $frac, $n)
}
