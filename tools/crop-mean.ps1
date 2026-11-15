param([string]$A, [string]$B, [int]$X0, [int]$Y0, [int]$X1, [int]$Y1)
Add-Type -AssemblyName System.Drawing
function CropMean([string]$path) {
	$bmp = [System.Drawing.Bitmap]::FromFile((Resolve-Path $path))
	$r = 0.0; $g = 0.0; $b = 0.0; $n = 0
	for ($y = $Y0; $y -lt $Y1; $y += 2) {
		for ($x = $X0; $x -lt $X1; $x += 2) {
			$c = $bmp.GetPixel($x, $y)
			$r += $c.R; $g += $c.G; $b += $c.B; $n++
		}
	}
	$bmp.Dispose()
	return @{ R = $r / $n; G = $g / $n; B = $b / $n }
}
$ma = CropMean $A
$mb = CropMean $B
"crop $X0,$Y0..$X1,$Y1"
"  per-instance (clusters off): R {0:0.0}  G {1:0.0}  B {2:0.0}" -f $ma.R, $ma.G, $ma.B
"  clusters on:                 R {0:0.0}  G {1:0.0}  B {2:0.0}" -f $mb.R, $mb.G, $mb.B
"  delta:                       R {0:+0.0;-0.0}  G {1:+0.0;-0.0}  B {2:+0.0;-0.0}" -f ($mb.R - $ma.R), ($mb.G - $ma.G), ($mb.B - $ma.B)
