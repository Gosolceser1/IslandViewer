# Crops a rectangle from a PNG and scales it up by an integer factor, so a small feature in a
# 480x270 frame can be inspected. Viewer diagnostic helper, no game data involved.
#
#   pwsh tools\scripts\render\crop-zoom.ps1 in.png out.png x y w h zoom
param(
	[Parameter(Mandatory = $true)][string]$In,
	[Parameter(Mandatory = $true)][string]$Out,
	[Parameter(Mandatory = $true)][int]$X,
	[Parameter(Mandatory = $true)][int]$Y,
	[Parameter(Mandatory = $true)][int]$W,
	[Parameter(Mandatory = $true)][int]$H,
	[int]$Zoom = 4
)
Add-Type -AssemblyName System.Drawing
$src = [System.Drawing.Bitmap]::FromFile((Resolve-Path $In))
$crop = New-Object System.Drawing.Rectangle $X, $Y, $W, $H
$dst = New-Object System.Drawing.Bitmap ($W * $Zoom), ($H * $Zoom)
$g = [System.Drawing.Graphics]::FromImage($dst)
$g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
$g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::Half
$g.DrawImage($src, (New-Object System.Drawing.Rectangle 0, 0, ($W * $Zoom), ($H * $Zoom)), $crop, [System.Drawing.GraphicsUnit]::Pixel)
$g.Dispose()
$dst.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
$dst.Dispose()
$src.Dispose()
Write-Output "$Out"
